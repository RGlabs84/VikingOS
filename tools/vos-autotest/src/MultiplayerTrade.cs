// VOSAutoTest, two parties, phase T: a TRADE with a second party (the owner's ruling, 2026-12-13: "we have a 2p rig, test trade").
//
// THE PARTNER. A second client is not possible on one Steam account, so the dedicated server plays it (Autotester Standard v2.2 section 5,
// point 9): it puts a stand-in player character in the world (copied from ShadowsOfMidgard's tools/som-autotest/src/Multiplayer.cs: a
// Player ZDO the server owns, SetPrefab, s_playerID, s_playerName) and lists it in the player list it sends (a postfix on the server's
// ZNet.UpdatePlayerList). A ZDO the server creates carries the server's own session id (ZDOID.UserID), which is also the server's routed
// id, so the client's trade code finds its partner live in the peer list (TradeRpc.PartnerInPeerList) and addresses it as a peer.
//
// WHAT IS REAL. The client's whole side: the invite, its offer and its ready flag over the wire, the settlement that takes the goods out
// of its own inventory and deposits them in the SERVER's escrow (RpcDeposit, over the wire, to the dedicated server's TradeEscrow, which
// writes trades.json), the delivery back over the wire, the client's TradeInbox and its acknowledgement. The server's side of the escrow:
// matching, delivering, collecting.
// WHAT THE DRIVER DOES FOR THE PARTNER (it has no input, inventory or UI): answers the invite, sends its offer and its ready flag, answers
// the heartbeat, deposits its own goods (TradeEscrow.Accept, which is what RPC_Deposit does) and acknowledges the client's goods
// (TradeEscrow.Collect, which is what RPC_Ack does). NOT ASSESSED by name: the partner's own input, its window, and a second human.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BarrkUI.Trading;
using BarrkUI.UI;
using HarmonyLib;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        // ------------------------------------------------------------------------------------------ server role: the partner
        const long StandInPlayerId = 770077002L;   // the stand-in's player id: nobody's character
        const string PartnerName = "SecondPlayer";
        static ZDO standIn;
        static long tradeClient;
        static readonly List<TradeItem> partnerOffer = new List<TradeItem>();
        static string partnerReceived = "nothing";
        static int partnerOffersSeen;

        static void InstallPartnerPatches()
        {
            var h = new Harmony("wubarrk.vosautotest.partner");
            h.Patch(AccessTools.Method(typeof(ZNet), "UpdatePlayerList"), postfix: new HarmonyMethod(typeof(AutoTest), nameof(ListStandIn)));
            h.Patch(AccessTools.Method(typeof(TradeRpc), "RPC_Invite"), prefix: new HarmonyMethod(typeof(AutoTest), nameof(PartnerInvite)));
            h.Patch(AccessTools.Method(typeof(TradeRpc), "RPC_Offer"), prefix: new HarmonyMethod(typeof(AutoTest), nameof(PartnerOffer)));
            h.Patch(AccessTools.Method(typeof(TradeRpc), "RPC_Ping"), prefix: new HarmonyMethod(typeof(AutoTest), nameof(PartnerPing)));
            h.Patch(AccessTools.Method(typeof(TradeRpc), "RPC_Deposit"), postfix: new HarmonyMethod(typeof(AutoTest), nameof(PartnerDeposit)));
        }

        static void ListStandIn(ZNet __instance)
        {
            if (standIn == null || !standIn.IsValid()) return;
            // every user-info string set, the way UpdatePlayerList fills a peer's (1.0.32 ZNet.cs:2488-2521): this entry is added AFTER it filled
            // the others, and WritePlayerInfo writes each string with ZPackage.Write, which throws on null - so a bare entry stopped EVERY
            // player-list send while the stand-in existed (the chain's step 9, run 20261213-222656: ArgumentNullException at
            // ZNet.WritePlayerInfo every 2 s, and the client never saw its partner)
            var info = new ZNet.PlayerInfo { m_name = PartnerName, m_characterID = standIn.m_uid };
            info.m_userInfo.m_id = Splatform.PlatformUserID.None;
            info.m_userInfo.m_displayName = PartnerName;
            info.m_userInfo.m_serverAssignedDisplayName = PartnerName;
            info.m_userInfo.m_playfabId = "";
            __instance.m_players.Add(info);
        }

        static bool PartnerInvite(long sender, string fromName)
        {
            if (ZNet.instance == null || !ZNet.instance.IsDedicated()) return true;
            tradeClient = sender;
            partnerOffersSeen = 0;
            Log($"partner: invited by {fromName} ({sender}); accepting");
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, "VikingOS_TradeReply", PartnerName, 1);
            return false;
        }

        // Every offer from the client is answered with the partner's (unchanged) offer, ready exactly when the client is: so the partner
        // confirms what the client confirmed, and its own offer never changes (a change would clear the client's ready flag).
        static bool PartnerOffer(long sender, ZPackage payload, int ready)
        {
            if (ZNet.instance == null || !ZNet.instance.IsDedicated() || sender != tradeClient) return true;
            partnerOffersSeen++;
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, "VikingOS_TradeOffer", TradeItem.Write(partnerOffer), ready);
            return false;
        }

        static bool PartnerPing(long sender)
        {
            if (ZNet.instance == null || !ZNet.instance.IsDedicated() || sender != tradeClient) return true;
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, "VikingOS_TradePing");
            return false;
        }

        // After the client's REAL deposit is in the server's escrow: the partner's half, by the same calls RPC_Deposit and RPC_Ack make.
        static void PartnerDeposit(long sender, long partner, string partyName, ZPackage payload)
        {
            try
            {
                long me = ZDOMan.GetSessionID();
                if (ZNet.instance == null || !ZNet.instance.IsDedicated() || sender != tradeClient || partner != me) return;
                var theirs = TradeEscrow.ForTesting.Find(sender);
                partnerReceived = theirs == null ? "no deposit found" : string.Join(", ", TradeEscrow.ItemsOf(theirs).Select(i => i.PrefabName + " x" + i.Stack));
                bool accepted = TradeEscrow.Accept(me, sender, PartnerName, partnerOffer.ToList());
                Traverse.Create(typeof(TradeRpc)).Method("DeliverIfMatched", new[] { typeof(long) }).GetValue(me);
                TradeEscrow.Collect(me, sender);   // the partner "acknowledges" the client's goods (its own delivery came back to the server)
                Log($"partner: client deposited [{partnerReceived}]; partner deposit accepted {accepted}; escrow now {TradeEscrow.Count}");
            }
            catch (Exception e) { Log("partner: deposit side threw " + e); }
        }

        static string ServerTradeCommand(string cmd, long sender)
        {
            string[] w = cmd.Split(' ');
            switch (w[0])
            {
                case "standin":
                {
                    var at = new Vector3(float.Parse(w[1], IC), float.Parse(w[2], IC), float.Parse(w[3], IC));
                    if (standIn != null && standIn.IsValid()) ZDOMan.instance.DestroyZDO(standIn);
                    int playerPrefab = "Player".GetStableHashCode();
                    standIn = ZDOMan.instance.CreateNewZDO(at, playerPrefab);
                    standIn.Persistent = false;
                    standIn.Type = ZDO.ObjectType.Default;
                    standIn.Distant = false;
                    standIn.SetPrefab(playerPrefab);
                    standIn.SetRotation(Quaternion.Euler(0f, 270f, 0f));
                    standIn.Set(ZDOVars.s_playerID, StandInPlayerId);
                    standIn.Set(ZDOVars.s_playerName, PartnerName);
                    partnerOffer.Clear();
                    GameObject flintPrefab = ObjectDB.instance.GetItemPrefab("Flint");
                    ItemDrop.ItemData flint = flintPrefab.GetComponent<ItemDrop>().m_itemData.Clone();
                    flint.m_stack = 2;
                    // the drop prefab is what names an item on the wire (TradeItem.From reads m_dropPrefab.name): a prefab's own ItemData has none,
                    // an item in a real inventory always does (step 9's run 20261213-224123: the partner's offer arrived as "" x2, and the
                    // client cancelled: '"" does not exist on your client')
                    flint.m_dropPrefab = flintPrefab;
                    partnerOffer.Add(TradeItem.From(flint, 2));
                    return $"standin: uid {standIn.m_uid.UserID} server {ZDOMan.GetSessionID()} offer Flint x2";
                }
                case "standin-remove":
                {
                    bool had = standIn != null && standIn.IsValid();
                    if (had) ZDOMan.instance.DestroyZDO(standIn);
                    standIn = null;
                    return "standin-remove: " + (had ? "removed" : "none");
                }
                case "trade":
                    return $"trade: escrow {TradeEscrow.Count} received [{partnerReceived}] offers {partnerOffersSeen} file {System.IO.File.Exists(TradeEscrow.FilePath)}";
                case "gate":
                    return $"gate: dropped {BarrkUI.ChatOverhaul.ChatSenderGate.Dropped} last-claim {BarrkUI.ChatOverhaul.ChatSenderGate.LastDroppedClaim} last-from {BarrkUI.ChatOverhaul.ChatSenderGate.LastDroppedFrom} verified {BarrkUI.ChatOverhaul.ChatSenderGate.PeekVerified} restored {BarrkUI.ChatOverhaul.HiddenShout.ServerRestored}";
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------ client role
        static int CountOf(string prefab) => Player.m_localPlayer.GetInventory().GetAllItems().Where(i => i.m_dropPrefab != null && i.m_dropPrefab.name == prefab).Sum(i => i.m_stack);

        // A routed packet written by hand with a sender id of our choosing: what a modified client can send (ZRoutedRpc.RPC_RoutedRPC never
        // checks it; libs-Tools ROUTED-RPC-SENDER-AND-COMPANION-LINK-FACTS.md section 1).
        static void SendForged(long claimedSender, long target, string method, params object[] args)
        {
            var data = new ZRoutedRpc.RoutedRPCData
            {
                m_msgID = DateTime.UtcNow.Ticks,
                m_senderPeerID = claimedSender,
                m_targetPeerID = target,
                m_targetZDO = ZDOID.None,
                m_methodHash = method.GetStableHashCode(),
            };
            ZRpc.Serialize(args, ref data.m_parameters);
            data.m_parameters.SetPos(0);
            var wire = new ZPackage();
            data.Serialize(wire);
            ZNet.instance.GetServerPeer().m_rpc.Invoke("RoutedRPC", wire);
        }

        static int GateDropped(string reply) => Field(reply, "dropped");

        IEnumerator MpTrade()
        {
            Player p = Player.m_localPlayer;
            long server = ZNet.instance.GetServerPeer().m_uid;
            Vector3 at = p.transform.position + p.transform.forward * 3f;
            yield return Ask(string.Format(IC, "standin {0:0.00} {1:0.00} {2:0.00}", at.x, at.y, at.z));
            Check(mpReply.StartsWith("standin: uid " + server), "the server puts a stand-in second player in the world, under its own routed id", mpReply);

            yield return WaitFor(() => ZNet.instance.GetPlayerList().Any(pi => pi.m_name == PartnerName && pi.m_characterID.UserID == server), 20f);
            Check(waitOk, "the stand-in is in this client's player list (so the trade code sees a live partner)",
                string.Join(", ", ZNet.instance.GetPlayerList().Select(pi => pi.m_name + ":" + pi.m_characterID.UserID)));
            if (!waitOk) { yield return Ask("standin-remove"); yield break; }

            Inventory inv = p.GetInventory();
            ItemDrop.ItemData resin = Make("Resin", 5);
            inv.AddItem(resin);
            int resinBefore = CountOf("Resin"), flintBefore = CountOf("Flint");

            Try(() => TradeRpc.Invite(PartnerName, server), "inviting the stand-in to trade");
            yield return WaitFor(() => TradeRpc.State == TradeRpc.Phase.Open, 15f);
            Check(waitOk, "the invite crosses the server and the partner's answer comes back: the trade is open", $"state {TradeRpc.State}");
            if (!waitOk) { Try(() => TradeRpc.Cancel(), "calling the trade off"); yield return Ask("standin-remove"); yield break; }

            yield return WaitFor(() => TradeRpc.TheirOffer.Count == 1, 10f);
            Check(waitOk && TradeRpc.TheirOffer[0].PrefabName == "Flint", "the partner's offer arrives over the wire", string.Join(", ", TradeRpc.TheirOffer.Select(i => i.PrefabName + " x" + i.Stack)));

            Check(TradeWindow.IsOpen && VosWindows.IsOpen(TradeWindow.WindowId), "the trade window is open and registered while the trade is live (menus schema)", $"open {TradeWindow.IsOpen}");
            if (TradeWindow.IsOpen) Check(GuiOnScreen(TradeWindow.Window.Rect), "the live trade window is on the screen and no taller than it (rules 4, 5)", G(TradeWindow.Window.Rect));
            yield return Shot("T1-trade-live");

            Try(() => TradeRpc.AddToOffer(inv.GetAllItems().First(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "Resin")), "putting the resin on the table");
            yield return Sec(1.5f);
            Try(() => TradeRpc.SetReady(true), "confirming");
            yield return WaitFor(() => TradeRpc.State == TradeRpc.Phase.Idle, 30f);
            Check(waitOk, "both confirmed: the goods go to the server's escrow and the swap comes back; the trade ends", $"state {TradeRpc.State}, status {TradeRpc.Status}");
            yield return Sec(2f);

            int resinAfter = CountOf("Resin"), flintAfter = CountOf("Flint");
            Check(resinAfter == resinBefore - 5 && flintAfter == flintBefore + 2, "the client's goods left and the partner's arrived, exactly",
                $"resin {resinBefore} -> {resinAfter}, flint {flintBefore} -> {flintAfter}");
            yield return Ask("trade");
            int escrowBeforeForgery = Field(mpReply, "escrow");
            Check(mpReply.Contains("received [Resin x5]"), "the server's escrow received exactly what the client offered", mpReply);
            Check(Field(mpReply, "escrow") == 0, "the server's escrow is empty: both sides acknowledged", mpReply);

            // The server decides who is acting: a trade acknowledgement and a deposit claiming ANOTHER sender are dropped by the server.
            yield return Ask("gate");
            int before = GateDropped(mpReply);
            Try(() => SendForged(424242L, server, "VikingOS_TradeAck", 777L), "sending an acknowledgement that claims another player");
            Try(() => SendForged(424242L, server, "VikingOS_TradeDeposit", 777L, "Forger",
                TradeItem.Write(new List<TradeItem> { TradeItem.From(Make("Flint", 1), 1) })), "sending a deposit that claims another player");
            Try(() => SendForged(server, ZRoutedRpc.Everybody, "ChatMessage", BarrkUI.ChatOverhaul.HiddenShout.OffMapPoint, (int)Talker.Type.Shout, UserInfo.GetLocalUser(), "vos forged server line"), "sending a chat line that claims to be the server");
            yield return Sec(2f);
            yield return Ask("gate");
            Check(GateDropped(mpReply) == before + 3, "the server drops all three packets that claim a sender they did not come from (an ack, a deposit, a 'server' chat line)", $"{mpReply} (before {before})");
            yield return Ask("trade");
            Check(Field(mpReply, "escrow") == escrowBeforeForgery, "the forged deposit never reached the escrow", mpReply);
            Check(!Chat.instance.m_chatBuffer.Any(l => l.IndexOf("forged server line", StringComparison.OrdinalIgnoreCase) >= 0), "the forged 'server' line never reaches the chat log", Chat.instance.m_chatBuffer.LastOrDefault());

            yield return Ask("standin-remove");
            Result("INFO", "not shown by this rig", "the partner's own input, window and inventory (the server stands in for them), and a second human: NOT ASSESSED");
        }
    }
}
