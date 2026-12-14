using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // ON THE SERVER: A VIKINGOS OR CHAT PACKET MUST COME FROM THE PEER IT SAYS IT COMES FROM (0.13.0).
    //
    // A routed RPC's sender id (RoutedRPCData.m_senderPeerID) is whatever the client wrote: ZRoutedRpc.RPC_RoutedRPC(ZRpc rpc, ZPackage
    // pkg) deserializes the packet and never compares that id with the connection it came in on (libs-Tools\ROUTED-RPC-SENDER-AND-
    // COMPANION-LINK-FACTS.md section 1; ZRoutedRpc.cs:175-187). Things of ours that lean on that id:
    //   - HiddenShout.Enforce puts back the position of the peer the packet claims (a forged id would pin ANOTHER player);
    //   - ServerLines shows an unattributed line on a client only when the packet claims the server (a forged id would let any client
    //     speak as the server);
    //   - the trade escrow acts for the claimed sender in RPC_Deposit, RPC_Ack and RPC_Claim (Trade/TradeRpc.cs:759-841): a forged Ack
    //     could close another player's record before their goods reached them;
    //   - whispers, trade offers and shares tell the receiver who sent them by that id.
    // So the server drops, for "ChatMessage" and every routed RPC VikingOS registers (VikingOS_*), a packet whose claimed sender is not
    // the connection's own uid. Other mods' and vanilla's traffic is not touched. An honest
    // client always writes its own session id, which is the uid it gave in RPC_PeerInfo (ZNetPeer.m_uid): no false positives for
    // vanilla clients (same fact sheet). Dropped, never kicked (a false positive costs one line of chat); logged once a minute per peer.
    //
    // Copied from Wonderland's Subsystems\Security\RoutedRpcGate.cs, narrowed to chat: the header is peeked (five fixed-size reads, the
    // read position restored), a start-up self-test checks the peek against the game's own RoutedRPCData serialization, and if that
    // fails, or anything throws, every packet goes to vanilla untouched.
    internal static class ChatSenderGate
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ChatSenderGate");

        private static readonly int ChatMessageHash = "ChatMessage".GetStableHashCode();

        // Every routed RPC VikingOS registers (grep "VikingOS_" for the names); a new one must be added here.
        private static readonly HashSet<int> Guarded = new HashSet<int>
        {
            "ChatMessage".GetStableHashCode(),
            "VikingOS_ChatItem".GetStableHashCode(), "VikingOS_ChatGif".GetStableHashCode(), "VikingOS_Whisper".GetStableHashCode(),
            "VikingOS_TradeInvite".GetStableHashCode(), "VikingOS_TradeReply".GetStableHashCode(), "VikingOS_TradeOffer".GetStableHashCode(),
            "VikingOS_TradeCancel".GetStableHashCode(), "VikingOS_TradeDeposit".GetStableHashCode(), "VikingOS_TradeDeliver".GetStableHashCode(),
            "VikingOS_TradeAck".GetStableHashCode(), "VikingOS_TradeClaim".GetStableHashCode(), "VikingOS_TradePing".GetStableHashCode(),
            // the nearby-chests bag (Chests/NearbyClient.cs): the server judges a chest for the CLAIMED sender's character
            "VikingOS_NearbyList".GetStableHashCode(), "VikingOS_NearbyListed".GetStableHashCode(),
            "VikingOS_NearbyGrant".GetStableHashCode(), "VikingOS_NearbyGranted".GetStableHashCode(),
            // the server's emote library (libs-Tools SharedNet/BlobLibrary, rpcPrefix "VikingOS_Emote"): its reload is admin-only by sender
            "VikingOS_Emote_Fetch".GetStableHashCode(), "VikingOS_Emote_Chunk".GetStableHashCode(),
            "VikingOS_Emote_Reload".GetStableHashCode(), "VikingOS_Emote_Reloaded".GetStableHashCode(),
        };

        private const float LogIntervalSeconds = 60f;
        private static readonly Dictionary<long, float> _lastLogAt = new Dictionary<long, float>();
        private static readonly Dictionary<long, int> _droppedSinceLog = new Dictionary<long, int>();

        private static bool _peekVerified;
        private static bool _faulted;

        public static bool PeekVerified => _peekVerified;

        // For the two-player rig (Multiplayer.cs phase N).
        public static int Dropped { get; private set; }
        public static long LastDroppedClaim { get; private set; }
        public static long LastDroppedFrom { get; private set; }

        private static bool IsGuarded(int hash) => Guarded.Contains(hash);

        public static void RunSelfTest() => _peekVerified = SelfTest();

        private static bool SelfTest()
        {
            try
            {
                const long sender = 0x1122334455667788L;
                var data = new ZRoutedRpc.RoutedRPCData
                {
                    m_msgID = 99L,
                    m_senderPeerID = sender,
                    m_targetPeerID = 4242L,
                    m_targetZDO = ZDOID.None,
                    m_methodHash = ChatMessageHash,
                };
                ZRpc.Serialize(new object[] { Vector3.one, 2, "text" }, ref data.m_parameters);
                data.m_parameters.SetPos(0);
                var wire = new ZPackage();
                data.Serialize(wire);
                wire.SetPos(0);

                if (!TryPeekHeader(wire, out long claimed, out int hash) || claimed != sender || hash != ChatMessageHash || wire.GetPos() != 0)
                {
                    Log.LogError($"self-test FAILED: the header peek read sender {claimed:X} hash {hash:X}. The chat sender check is OFF.");
                    return false;
                }
                Diagnostics.Health("Chat sender check", true, "self-test passed: the header layout matches the game's own RoutedRPCData");
                return true;
            }
            catch (Exception ex)
            {
                Log.LogError($"self-test FAILED with {ex.GetType().Name}: {ex.Message}. The chat sender check is OFF.");
                return false;
            }
        }

        private static bool TryPeekHeader(ZPackage pkg, out long claimedSender, out int methodHash)
        {
            int pos = pkg.GetPos();
            try
            {
                pkg.ReadLong();                 // m_msgID
                claimedSender = pkg.ReadLong(); // m_senderPeerID
                pkg.ReadLong();                 // m_targetPeerID
                pkg.ReadZDOID();                // m_targetZDO
                methodHash = pkg.ReadInt();     // m_methodHash
                return true;
            }
            catch (Exception)
            {
                claimedSender = 0L;
                methodHash = 0;
                return false;
            }
            finally
            {
                pkg.SetPos(pos);
            }
        }

        // The pure decision, apart from the patch so it reads plainly: true = hand the packet to vanilla, false = drop it.
        internal static bool Allow(long connectionUid, long claimed, int hash) => !IsGuarded(hash) || claimed == connectionUid;

        [HarmonyPatch]
        internal static class GatePatch
        {
            [HarmonyPatch(typeof(ZRoutedRpc), "RPC_RoutedRPC")]
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(ZRpc rpc, ZPackage pkg)
            {
                try
                {
                    ZNet znet = ZNet.instance;
                    if (!_peekVerified || znet == null || !znet.IsServer() || rpc == null || pkg == null) return true;

                    ZNetPeer peer = znet.GetPeer(rpc);
                    if (peer == null || !TryPeekHeader(pkg, out long claimed, out int hash)) return true;
                    if (Allow(peer.m_uid, claimed, hash)) return true;

                    Dropped++;
                    LastDroppedClaim = claimed;
                    LastDroppedFrom = peer.m_uid;
                    Note(peer, claimed, hash);
                    return false;
                }
                catch (Exception ex)
                {
                    if (!_faulted)
                    {
                        _faulted = true;
                        Log.LogError($"{ex.GetType().Name}: {ex.Message} - passing the packet to vanilla (further faults are not logged).");
                    }
                    return true;
                }
            }
        }

        private static void Note(ZNetPeer peer, long claimed, int hash)
        {
            long key = peer.m_uid;
            _droppedSinceLog[key] = (_droppedSinceLog.TryGetValue(key, out int n) ? n : 0) + 1;
            float now = Time.realtimeSinceStartup;
            if (_lastLogAt.TryGetValue(key, out float last) && now - last < LogIntervalSeconds) return;
            _lastLogAt[key] = now;
            int count = _droppedSinceLog[key];
            _droppedSinceLog[key] = 0;
            Log.LogWarning($"a VikingOS/chat packet (0x{hash:X8}) from {peer.m_playerName ?? "?"} claims sender {claimed} but came on connection {peer.m_uid}: dropped" +
                (count > 1 ? $" ({count} such packets since the last report)" : string.Empty));
        }
    }
}
