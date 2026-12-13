using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // A SHOUT THAT DOES NOT PUT YOU ON EVERYONE'S MAP (0.13.0, the owner's "very important").
    //
    // Where the pin comes from, in the 1.0.32 decompile (libs-Tools\Decompiled_1.0.32\assembly_valheim):
    //   Chat.SendText (Chat.cs:478-491)          the SENDER writes its own Player.GetHeadPoint() into the shout;
    //   ZRoutedRpc.RPC_RoutedRPC/RouteRPC (:175-187, :140-173) the server forwards the parameter block unchanged;
    //   Chat.OnNewChatMessage (Chat.cs:311-313)  each RECEIVER draws a floating text at that position;
    //   Minimap.UpdateShoutPins (:1569-1599)     the map's Shout pin is that floating text's m_position;
    //   Minimap.UpdatePins / IsPointVisible (:1622, :1772-1780) a pin outside the map image is not drawn.
    // So hiding has to happen at the SENDER: a receiver-side switch would hide nothing from a player without VikingOS. One
    // fixed point far off the map (OffMapPoint) hides the pin on every client, vanilla ones included, and the floating text
    // sits kilometres beyond the edge of the world where no camera is.
    //
    // WHO DECIDES (hard rules 3 and 4). Hiding changes what OTHER players see, so it is the server's to allow: "Allow Hidden
    // Shouts" is server-owned (ServerSync). An honest client reads the synced value and stops hiding when it is off; the
    // SERVER does not rely on that - with it off, every shout passing through it whose position is off the map gets the
    // sender's real position written back (ServerPatch below), so a client that ignores the rule still pins.
    //
    // The limit, said in the README: this hides the position a SHOUT carries. A player who shares their position on the map
    // (vanilla's "visible to others", ZNetPeer.m_publicRefPos) is still shown by that, and so is anything else that reads
    // where a player stands.
    internal static class HiddenShout
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.HiddenShout");

        // Far past the map on both axes. The map image spans about +/-12 km (Minimap m_textureSize 2048 x m_pixelSize 12, centred
        // on the world origin), so this lands at roughly -3.5 in map UV - outside every view of the map, at any zoom.
        public static readonly Vector3 OffMapPoint = new Vector3(-100000f, 0f, -100000f);

        // The world is 10.5 km in radius; anything past 15 km from the centre is not a place a player can stand.
        private const float OffMapRadius = 15000f;

        // What the server writes back on top of the feet when "Allow Hidden Shouts" is off: about where GetHeadPoint is.
        private const float HeadHeight = 1.8f;

        private const string ChatMessageRpc = "ChatMessage";
        private const string ItemShareRpcName = "VikingOS_ChatItem";
        private const string GifShareRpcName = "VikingOS_ChatGif";
        private static readonly int ChatMessageHash = ChatMessageRpc.GetStableHashCode();
        private static readonly int ItemShareHash = ItemShareRpcName.GetStableHashCode();
        private static readonly int GifShareHash = GifShareRpcName.GetStableHashCode();

        private const int ShoutType = (int)Talker.Type.Shout;

        public static bool IsOffMap(Vector3 p) => p.x * p.x + p.z * p.z > OffMapRadius * OffMapRadius;

        // The server's word, synced. Null-safe because the patches can run before the config is bound.
        public static bool AllowedByServer =>
            Configuration.ConfigManager.allowHiddenShouts == null || Configuration.ConfigManager.allowHiddenShouts.Value;

        // The player's own wish (local), honoured only while the server allows it and VikingOS chat is on.
        public static bool Wanted =>
            Configuration.ConfigManager.hideShoutPosition != null && Configuration.ConfigManager.hideShoutPosition.Value;

        public static bool Active => Wanted && AllowedByServer && ChatFeatures.Enabled;

        private static bool IsCarrier(string methodName) =>
            methodName == ChatMessageRpc || methodName == ItemShareRpcName || methodName == GifShareRpcName;

        private static bool IsCarrier(int hash) => hash == ChatMessageHash || hash == ItemShareHash || hash == GifShareHash;

        // ---- what the server saw last (read by the two-player rig, tools/vos-autotest/src/Multiplayer.cs) ----------------

        public static Vector3 LastServerSeen { get; private set; }
        public static Vector3 LastServerSent { get; private set; }
        public static string LastServerAction { get; private set; } = "none";
        public static int ServerShoutsSeen { get; private set; }
        public static int ServerRestored { get; private set; }

        // How many outgoing shout packets this machine has sent with OffMapPoint (one per recipient; read by the client rig).
        public static int SenderHidden { get; private set; }

        // ---- the sender --------------------------------------------------------------------------------------------------

        // Every carrier of a shout's position goes through this one overload: Chat.SendText (vanilla shout, and Always Shout,
        // which only changes the type before it), ItemShareRpc.Send (:146) and GifShareRpc (:139) all call
        // InvokeRoutedRPC(long, string, params object[]), which is a one-line forward to this (ZRoutedRpc.cs:120).
        [HarmonyPatch]
        internal static class SenderPatch
        {
            [HarmonyPatch(typeof(ZRoutedRpc), nameof(ZRoutedRpc.InvokeRoutedRPC),
                new[] { typeof(long), typeof(ZDOID), typeof(string), typeof(object[]) })]
            [HarmonyPrefix]
            private static void InvokeRoutedRPC_Prefix(string methodName, object[] parameters)
            {
                try
                {
                    if (!IsCarrier(methodName)) return;
                    if (parameters == null || parameters.Length < 2) return;
                    if (!(parameters[0] is Vector3) || !(parameters[1] is int type) || type != ShoutType) return;

                    // A server's own messages (the outbox) carry OffMapPoint already; a server has no player to hide.
                    if (ZNet.instance != null && ZNet.instance.IsDedicated()) return;
                    if (!Active) return;

                    parameters[0] = OffMapPoint;
                    SenderHidden++;
                }
                catch (Exception ex)
                {
                    Log.LogError($"hiding a shout's position failed (non-fatal, the shout goes out with the real position). Reason: {ex.Message}");
                }
            }
        }

        // ---- the server ------------------------------------------------------------------------------------------------

        // Both points a routed message from a client passes on the server: HandleRoutedRPC for one addressed to everybody or to
        // the server (ZRoutedRpc.cs:179-182) and RouteRPC for one passed on to another peer (:183-186). Both run before the
        // message leaves, both take the decoded RoutedRPCData. The rewrite is idempotent (a rewritten position is on the map),
        // so a message seen by both is changed once.
        [HarmonyPatch]
        internal static class ServerPatch
        {
            [HarmonyPatch(typeof(ZRoutedRpc), "HandleRoutedRPC")]
            [HarmonyPrefix]
            private static void HandleRoutedRPC_Prefix(ZRoutedRpc.RoutedRPCData data) => Enforce(data);

            [HarmonyPatch(typeof(ZRoutedRpc), "RouteRPC")]
            [HarmonyPrefix]
            private static void RouteRPC_Prefix(ZRoutedRpc.RoutedRPCData rpcData) => Enforce(rpcData);
        }

        private static void Enforce(ZRoutedRpc.RoutedRPCData data)
        {
            try
            {
                if (data == null || data.m_parameters == null || !IsCarrier(data.m_methodHash)) return;
                if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
                if (data.m_senderPeerID == ZDOMan.GetSessionID()) return;   // the server's own lines (outbox) are its own business

                if (!TryReadHead(data.m_parameters, out Vector3 pos, out int type) || type != ShoutType) return;

                // One shout to everybody passes the server twice (HandleRoutedRPC, then RouteRPC, ZRoutedRpc.cs:179-186): counted
                // and decided once per message (two-player run 20261213-090459 read the second sighting as the result).
                if (!FirstSighting(data.m_msgID)) return;

                ServerShoutsSeen++;
                LastServerSeen = pos;

                bool allowed = AllowedByServer && Configuration.ConfigManager.chatEnabled != null && Configuration.ConfigManager.chatEnabled.Value;
                if (allowed || !IsOffMap(pos))
                {
                    LastServerSent = pos;
                    LastServerAction = IsOffMap(pos) ? "kept hidden" : "real";
                    return;
                }

                if (!TryRealPosition(data.m_senderPeerID, out Vector3 real))
                {
                    // No idea where the sender stands (left already?). Kept as it is rather than invented.
                    LastServerSent = pos;
                    LastServerAction = "hidden, sender not found";
                    return;
                }

                data.m_parameters = WithPosition(data.m_parameters, real);
                ServerRestored++;
                LastServerSent = real;
                LastServerAction = "restored";
                Diagnostics.Trace(() => $"hidden shout from {data.m_senderPeerID:x} put back at {real} (Allow Hidden Shouts is off)");
            }
            catch (Exception ex)
            {
                Log.LogError($"checking a shout's position on the server failed (non-fatal). Reason: {ex.Message}");
            }
        }

        // The message ids already handled, oldest first, at most SeenCapacity of them: a bounded memory, because one message is seen
        // at most twice and within the same server frame.
        private const int SeenCapacity = 64;
        private static readonly Queue<long> _seenOrder = new Queue<long>();
        private static readonly HashSet<long> _seen = new HashSet<long>();

        private static bool FirstSighting(long msgId)
        {
            if (_seen.Contains(msgId)) return false;
            _seen.Add(msgId);
            _seenOrder.Enqueue(msgId);
            while (_seenOrder.Count > SeenCapacity) _seen.Remove(_seenOrder.Dequeue());
            return true;
        }

        // The sender's player as the server holds it: the character ZDO from the player list, else the peer's reference
        // position (ZNet.RPC_ServerSyncedPlayerData, ZNet.cs:1621-1627).
        private static bool TryRealPosition(long peerId, out Vector3 real)
        {
            real = Vector3.zero;

            foreach (ZNet.PlayerInfo pi in ZNet.instance.GetPlayerList())
            {
                if (pi.m_characterID.UserID != peerId) continue;
                ZDO zdo = ZDOMan.instance?.GetZDO(pi.m_characterID);
                if (zdo != null)
                {
                    real = zdo.GetPosition() + Vector3.up * HeadHeight;
                    return true;
                }
            }

            ZNetPeer peer = ZNet.instance.GetPeer(peerId);
            if (peer != null && peer.m_refPos != Vector3.zero)
            {
                real = peer.m_refPos + Vector3.up * HeadHeight;
                return true;
            }

            return false;
        }

        // The block has no type tags (ZRpc.Serialize): the first twelve bytes are the Vector3 (ZPackage.Write(Vector3) =
        // three floats, ZPackage.cs:168-173), the next four the channel. Read with the position saved and restored.
        public static bool TryReadHead(ZPackage p, out Vector3 pos, out int type)
        {
            pos = Vector3.zero;
            type = -1;
            int at = p.GetPos();
            try
            {
                if (p.Size() < 16) return false;
                p.SetPos(0);
                pos = p.ReadVector3();
                type = p.ReadInt();
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                p.SetPos(at);
            }
        }

        // A copy of the block with the first twelve bytes replaced, written by ZPackage itself so the byte layout is the game's.
        private static ZPackage WithPosition(ZPackage p, Vector3 pos)
        {
            byte[] bytes = p.GetArray();
            var head = new ZPackage();
            head.Write(pos);
            byte[] headBytes = head.GetArray();
            Buffer.BlockCopy(headBytes, 0, bytes, 0, headBytes.Length);

            var copy = new ZPackage(bytes);
            copy.SetPos(0);
            return copy;
        }

        // ---- receivers with VikingOS -----------------------------------------------------------------------------------

        // An off-map shout draws no floating text (and so, through Minimap.UpdateShoutPins, no pin and no compass mark): the
        // line still goes to the chat log. The compass also skips any off-map pin (UI/CompassPins.cs).
        [HarmonyPatch]
        internal static class ReceiverPatch
        {
            [HarmonyPatch(typeof(Chat), "AddInworldText",
                new[] { typeof(GameObject), typeof(long), typeof(Vector3), typeof(Talker.Type), typeof(UserInfo), typeof(string) })]
            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static bool AddInworldText_SkipOffMap(Vector3 position, Talker.Type type)
            {
                return !(type == Talker.Type.Shout && IsOffMap(position));
            }
        }
    }
}
