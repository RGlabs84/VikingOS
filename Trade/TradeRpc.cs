using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.Trading
{
    // Player-to-player trading: the wire, and the client-side state machine that drives the window.
    //
    // THE SHAPE, and why the two halves are split the way they are.
    //
    //   NEGOTIATION is peer to peer. Invite, accept, offer, ready, cancel - none of it moves an item, so
    //   none of it needs an authority. Two clients talking directly is the simplest thing that works, and a
    //   dropped packet during negotiation costs nothing but a re-click.
    //
    //   SETTLEMENT goes through the server. The instant an item actually leaves an inventory it has to
    //   exist somewhere that is not the client that might crash next, which is TradeEscrow's whole job and
    //   whole justification. See that file for why a direct swap cannot be made safe.
    //
    // OFFERS ARE SENT WHOLE, NEVER AS DELTAS. "I added a sword" is a message that has to arrive exactly
    // once, in order, or the two screens disagree about what is being traded - and two screens disagreeing
    // about that is the entire class of trade scam. "Here is my offer, all of it" is idempotent: a repeat is
    // harmless, a loss is corrected by the next one, and there is no ordering to get wrong.
    //
    // ANY CHANGE CLEARS BOTH READY FLAGS. The oldest trick in the genre is to wait until your partner has
    // confirmed and then swap what you are offering. Both sides re-confirm after any edit, so what you
    // agreed to is what you saw.
    //
    // NOTHING IS TRUSTED FROM THE PARTNER except what they claim to be offering, and that claim is only
    // ever used to DRAW their side of the window. What they actually hand over is what the server received
    // from them; the window and the settlement are separate facts, and only the second one moves anything.
    internal static class TradeRpc
    {
        // WIRE IDENTITY. Both halves of a connection must agree; ConfigManager's ModRequired/
        // MinimumRequiredVersion pair guarantees they do - see WhisperRpc's note on the version wall.
        private const string RpcInvite = "VikingOS_TradeInvite";
        private const string RpcReply = "VikingOS_TradeReply";
        private const string RpcOffer = "VikingOS_TradeOffer";
        private const string RpcCancel = "VikingOS_TradeCancel";
        private const string RpcDeposit = "VikingOS_TradeDeposit";
        private const string RpcDeliver = "VikingOS_TradeDeliver";
        private const string RpcAck = "VikingOS_TradeAck";
        private const string RpcClaim = "VikingOS_TradeClaim";
        private const string RpcPing = "VikingOS_TradePing";

        // Heartbeat tuning. Two seconds between pings and six of silence before the partner is written off:
        // three missed beats, which is enough that an ordinary lag spike does not end a trade, and short
        // enough that a real drop is caught long before anyone can confirm against a partner who is gone.
        private const float PingInterval = 2f;
        private const float PingTimeout = 6f;

        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Trade");

        // ---- client session state ----------------------------------------------------------------------

        internal enum Phase
        {
            Idle,
            Inviting,     // we asked, waiting for an answer
            Invited,      // they asked, waiting for us to answer
            Open,         // both in, editing offers
            Settling      // items handed to the server, waiting for the swap to land
        }

        public static Phase State { get; private set; } = Phase.Idle;

        public static long PartnerId { get; private set; }
        public static string PartnerName { get; private set; } = string.Empty;

        // What we are offering, in two parallel forms: the payload the partner and the server see, and the
        // live inventory references we will actually remove at settlement. Kept side by side rather than
        // resolved later because "the sword in slot 3" stops being a stable address the moment the player
        // moves anything.
        internal static readonly List<TradeItem> MyOffer = new List<TradeItem>();
        internal static readonly List<ItemDrop.ItemData> MyOfferSources = new List<ItemDrop.ItemData>();

        internal static readonly List<TradeItem> TheirOffer = new List<TradeItem>();

        public static bool MyReady { get; private set; }
        public static bool TheirReady { get; private set; }

        public static string Status { get; private set; } = string.Empty;

        // Guards the one-shot settlement, which must not run twice: the both-ready condition is checked
        // every frame and stays true right up until the state changes.
        private static bool _settled;

        // What the partner last sent us, as a cheap comparable string. Used only to answer "did their offer
        // actually change", which is what decides whether our own confirmation is torn up.
        private static string _theirSignature = string.Empty;

        // Heartbeat state. _lastHeard is stamped by anything that arrives from the partner, not only by
        // pings - an offer is proof of life too, and better proof.
        private static float _lastHeard;
        private static float _nextPing;

        public static bool Busy => State != Phase.Idle;

        // ---- registration ------------------------------------------------------------------------------

        // Registered from ZNet.Awake rather than Chat.Awake, and that difference matters. Chat is a client
        // MonoBehaviour that a dedicated server never instantiates, so a Chat.Awake hook - which is where
        // ItemShareRpc and WhisperRpc correctly live, both being client-to-client - would leave the SERVER
        // with no handler for the deposit and acknowledgement RPCs, which are the two this design cannot do
        // without. ZNet.Awake runs on both halves and is where ZRoutedRpc.instance is constructed (66897),
        // so it is live by the time a postfix sees it.
        [HarmonyPatch]
        internal static class RegisterPatch
        {
            [HarmonyPatch(typeof(ZNet), "Awake")]
            [HarmonyPostfix]
            private static void ZNet_Awake_Postfix()
            {
                try
                {
                    if (ZRoutedRpc.instance == null)
                    {
                        Diagnostics.Health("Trading", false,
                            "ZNet.Awake ran with no ZRoutedRpc, so trade RPCs could not be registered. Trading is disabled for this session.");
                        return;
                    }

                    ZRoutedRpc.instance.Register<string>(RpcInvite, RPC_Invite);
                    ZRoutedRpc.instance.Register<string, int>(RpcReply, RPC_Reply);
                    ZRoutedRpc.instance.Register<ZPackage, int>(RpcOffer, RPC_Offer);
                    ZRoutedRpc.instance.Register<string>(RpcCancel, RPC_Cancel);

                    ZRoutedRpc.instance.Register<long, string, ZPackage>(RpcDeposit, RPC_Deposit);
                    ZRoutedRpc.instance.Register<string, long, string, ZPackage>(RpcDeliver, RPC_Deliver);
                    ZRoutedRpc.instance.Register<long>(RpcAck, RPC_Ack);
                    ZRoutedRpc.instance.Register(RpcClaim, RPC_Claim);
                    ZRoutedRpc.instance.Register(RpcPing, RPC_Ping);

                    Diagnostics.Health("Trading", true, "trade RPCs registered for this session");
                }
                catch (Exception ex)
                {
                    Diagnostics.Health("Trading", false,
                        $"registering the trade RPCs threw, so trading is disabled for this session. Reason: {ex.Message}");
                    Log.LogError(ex.ToString());
                }
            }
        }

        // ---- lifecycle ---------------------------------------------------------------------------------

        public static void ResetSession()
        {
            Reset("vos_trade_left_world");
        }

        // 9L: the status is a KEY (and its words), composed and shown on this client, so plain VosText.L.
        private static void Reset(string key, params object[] words)
        {
            State = Phase.Idle;
            PartnerId = 0L;
            PartnerName = string.Empty;
            MyOffer.Clear();
            MyOfferSources.Clear();
            TheirOffer.Clear();
            MyReady = false;
            TheirReady = false;
            _settled = false;
            _theirSignature = string.Empty;
            _lastHeard = 0f;
            _nextPing = 0f;

            if (!string.IsNullOrEmpty(key)) Status = VosText.L(key, words);
        }

        // Stamped by every inbound message from the partner. Called from a fresh trade too, so the timeout
        // is measured from the moment the trade began rather than from an uninitialised zero - without it a
        // brand new trade is instantly six seconds stale and cancels itself on the first tick.
        private static void HeardFromPartner()
        {
            _lastHeard = Time.unscaledTime;
        }

        // Asked for as soon as there is a player to give things to. Anything the server is holding for us -
        // a completed trade we disconnected during, or a refund from one that timed out - arrives now. This
        // is the ONLY path by which escrow releases anything, which is what makes it impossible to be paid
        // twice for the same trade.
        public static void ClaimPending()
        {
            try
            {
                if (ZRoutedRpc.instance == null || ZNet.instance == null) return;

                ZRoutedRpc.instance.InvokeRoutedRPC(RpcClaim);
                Diagnostics.Trace(() => "trade: asked the server for anything held in escrow for us.");
            }
            catch (Exception ex)
            {
                Log.LogError($"could not ask the server for pending trade items. Reason: {ex}");
            }
        }

        // ---- starting a trade --------------------------------------------------------------------------

        public static void Invite(string name, long uid)
        {
            if (Busy)
            {
                Say("vos_trade_already");
                return;
            }

            if (uid == 0L || ZRoutedRpc.instance == null || Player.m_localPlayer == null) return;

            Reset(null);
            State = Phase.Inviting;
            PartnerId = uid;
            PartnerName = name ?? string.Empty;
            HeardFromPartner();     // start the clock now, or the first tick writes them off instantly

            ZRoutedRpc.instance.InvokeRoutedRPC(uid, RpcInvite, Player.m_localPlayer.GetPlayerName());
            Say("vos_trade_asked", PartnerName);
        }

        public static void AcceptInvite()
        {
            if (State != Phase.Invited) return;

            State = Phase.Open;
            ZRoutedRpc.instance.InvokeRoutedRPC(PartnerId, RpcReply, Player.m_localPlayer.GetPlayerName(), 1);
            Say("vos_trade_trading_with", PartnerName);
            SendMyState();
        }

        public static void DeclineInvite()
        {
            if (State != Phase.Invited) return;

            ZRoutedRpc.instance.InvokeRoutedRPC(PartnerId, RpcReply, Player.m_localPlayer.GetPlayerName(), 0);
            Reset("vos_trade_declined");
        }

        // Sent to the partner as well as applied locally, so their window closes too rather than hanging on
        // a trade that no longer exists on this end.
        //
        // THE TRADE WINDOW'S CLOSE IS THIS METHOD (TradeWindow.CloseAndCancel): the Close button, Esc, a vanilla menu
        // or the map coming up, and rule 12 (death, a cutscene) all end here. It is safe to reach more than once: the first
        // call leaves the state Idle and every later one returns on the first line, so the partner is told once and nothing
        // is left half-done.
        //
        // 9L: the reason is a KEY of a vos_wire_trade_why_* sentence (and its words). It travels to the partner as the
        // ENGLISH sentence, because it is composed here and shown on their machine (their client turns it back into their
        // language, RPC_Cancel); it is shown here in this player's language. Same text, one key, two languages.
        public static void Cancel(string reasonKey = null, params object[] words)
        {
            if (State == Phase.Idle) return;

            // Deliberately refused once the goods are with the server. There is nothing left to cancel at
            // that point - the items are out of both inventories, and the only thing that resolves the
            // situation is escrow, which will either complete the swap or hand everything back.
            if (State == Phase.Settling)
            {
                Say("vos_trade_too_late");
                return;
            }

            if (PartnerId != 0L && ZRoutedRpc.instance != null)
            {
                string wire = string.IsNullOrEmpty(reasonKey) ? VosText.En("vos_wire_trade_why_cancelled") : VosText.En(reasonKey, words);
                ZRoutedRpc.instance.InvokeRoutedRPC(PartnerId, RpcCancel, wire);
            }

            if (string.IsNullOrEmpty(reasonKey)) Reset("vos_trade_cancelled");
            else Reset("vos_trade_cancelled_why", VosText.L(reasonKey, words));
        }

        // ---- editing the offer -------------------------------------------------------------------------

        public static void AddToOffer(ItemDrop.ItemData item)
        {
            if (State != Phase.Open || item?.m_shared == null) return;

            if (item.m_dropPrefab == null)
            {
                Say("vos_trade_no_prefab");
                return;
            }

            if (MyOffer.Count >= 16)
            {
                Say("vos_trade_full");
                return;
            }

            if (MyOfferSources.Contains(item))
            {
                Say("vos_trade_already_on_table");
                return;
            }

            MyOffer.Add(TradeItem.From(item, item.m_stack));
            MyOfferSources.Add(item);

            // Editing tears up BOTH confirmations - see the class header. Ours is cleared here; theirs is
            // cleared on their end when they see the offer that follows.
            MyReady = false;
            TheirReady = false;

            SendMyState();
        }

        public static void RemoveFromOffer(int index)
        {
            if (State != Phase.Open) return;
            if (index < 0 || index >= MyOffer.Count) return;

            MyOffer.RemoveAt(index);
            MyOfferSources.RemoveAt(index);

            MyReady = false;
            TheirReady = false;

            SendMyState();
        }

        public static void SetReady(bool ready)
        {
            if (State != Phase.Open) return;

            MyReady = ready;
            SendMyState();
        }

        private static void SendMyState()
        {
            if (PartnerId == 0L || ZRoutedRpc.instance == null) return;

            ZRoutedRpc.instance.InvokeRoutedRPC(PartnerId, RpcOffer, TradeItem.Write(MyOffer), MyReady ? 1 : 0);
        }

        // ---- the per-frame check -----------------------------------------------------------------------

        // Both sides confirmed and nothing has changed since: this is the point of no return. Driven from
        // Update rather than from the RPC handler so it runs exactly once, on a frame, regardless of which
        // of the two confirmations arrived last.
        public static void Tick()
        {
            TradeEscrow.Tick();

            if (State == Phase.Idle) return;

            PumpHeartbeat();

            if (State != Phase.Open || _settled) return;
            if (!MyReady || !TheirReady) return;

            Settle();
        }

        // ---- the heartbeat -----------------------------------------------------------------------------

        // WHY A TRADE NEEDS ONE AT ALL. Every disconnect this design handles well is handled by the escrow,
        // and the escrow only starts once goods have moved. Before that point a partner who has dropped is
        // invisible: their client stops answering and ours goes on showing their name, their offer and
        // their tick, indefinitely. Nothing is lost, but the surviving player is left confirming against a
        // ghost - and the one thing that must never happen is a settlement whose other half is not there,
        // because that is the one path that takes items out of an inventory and hands them to a timeout.
        //
        // Catching the drop HERE, seconds before anyone can confirm, is strictly better than catching it in
        // escrow ninety seconds later: nothing has left either inventory, so there is nothing to refund,
        // nothing to redeliver and nothing to explain.
        //
        // TWO SIGNALS, because they fail differently. The peer list is authoritative and immediate for a
        // real disconnect - the server maintains it - but a client that is frozen, mid-crash or on a dead
        // connection can sit in it for a long time. The heartbeat catches exactly that case. Either one
        // going quiet is enough.
        private static void PumpHeartbeat()
        {
            float now = Time.unscaledTime;

            if (now >= _nextPing)
            {
                _nextPing = now + PingInterval;

                if (PartnerId != 0L && ZRoutedRpc.instance != null)
                {
                    ZRoutedRpc.instance.InvokeRoutedRPC(PartnerId, RpcPing);
                }
            }

            if (PartnerIsLive()) return;

            // Settling is left strictly alone. The goods are with the server by then and the escrow is the
            // only thing that can resolve it - tearing down local state here would just hide a trade that
            // is still going to complete or refund itself.
            if (State == Phase.Settling) return;

            Reset("vos_trade_disconnected", PartnerName);
            Diagnostics.Trace(() => "trade: partner went quiet before settlement; cancelled with nothing moved.");
        }

        private static bool PartnerIsLive()
        {
            if (PartnerId == 0L) return false;

            // Invited/Inviting included deliberately: an invite sent to someone who drops before answering
            // should stop waiting rather than sit on screen until the player notices.
            if (_lastHeard > 0f && Time.unscaledTime - _lastHeard > PingTimeout) return false;

            return PartnerInPeerList();
        }

        private static bool PartnerInPeerList()
        {
            if (ZNet.instance == null) return false;

            foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList())
            {
                if (info.m_characterID != ZDOID.None && info.m_characterID.UserID == PartnerId) return true;
            }

            return false;
        }

        private static void RPC_Ping(long sender)
        {
            if (State == Phase.Idle || sender != PartnerId) return;

            HeardFromPartner();
        }

        private static void Settle()
        {
            _settled = true;

            // THE LAST CHECK BEFORE ANYTHING MOVES, and the reason the heartbeat exists.
            //
            // Both confirmations can be standing while the partner's client is already gone - they confirm,
            // then drop in the moment before this runs. Settling into that costs the player their items for
            // ninety seconds until the escrow times out and hands them back, which works but is a bad
            // minute for somebody who did nothing wrong. Refusing here costs nothing at all: no goods have
            // left either inventory, so there is nothing to unwind.
            if (!PartnerIsLive())
            {
                _settled = false;
                Reset("vos_trade_dropped", PartnerName);
                return;
            }

            Player player = Player.m_localPlayer;
            Inventory inventory = player != null ? player.GetInventory() : null;

            if (inventory == null)
            {
                Cancel("vos_wire_trade_why_no_inventory");
                return;
            }

            // CHECKED BEFORE ANYTHING IS REMOVED. Every one of these is a reason to abandon the trade with
            // both inventories untouched, which is only possible while they still are.
            foreach (ItemDrop.ItemData source in MyOfferSources)
            {
                if (!inventory.ContainsItem(source))
                {
                    _settled = false;
                    Cancel("vos_wire_trade_why_item_gone");
                    return;
                }
            }

            var incoming = new List<ItemDrop.ItemData>(TheirOffer.Count);

            foreach (TradeItem offered in TheirOffer)
            {
                ItemDrop.ItemData rebuilt = offered.Rebuild();

                if (rebuilt == null)
                {
                    // Their mod list has an item ours does not. Refusing here is the only honest answer -
                    // completing would mean accepting something this client cannot represent, and the item
                    // would be destroyed rather than received.
                    _settled = false;
                    Cancel("vos_wire_trade_why_missing_item", offered.PrefabName);
                    return;
                }

                incoming.Add(rebuilt);
            }

            // Room is checked against what we are about to receive AND after mentally removing what we are
            // about to give, which is why the check runs before the removal but counts the freed slots. A
            // trade of one sword for one sword must not fail on a full inventory.
            if (!HasRoomFor(inventory, incoming, MyOfferSources.Count))
            {
                _settled = false;
                Cancel("vos_wire_trade_why_no_room");
                return;
            }

            // Past this line the trade is happening. Items leave the inventory and go to the server.
            //
            // UNEQUIPPED FIRST, AND IN THIS ORDER, because an equipped item can be put on the table and
            // Inventory.RemoveItem does not touch equipment state - it removes from a list. Leave it out and
            // the player goes on wielding, wearing and swinging something they no longer own, because
            // Humanoid still holds the reference in m_rightItem/m_leftItem/the armour slots. It is not a
            // duplication (the inventory IS the save, so it is genuinely gone on next login) but it is a
            // phantom for the rest of the session, and every equip-driven system is then reading a stale
            // reference.
            //
            // These are exactly the two calls vanilla makes, in the order it makes them, immediately before
            // an item leaves an inventory by being dropped - Humanoid.DropItem, decompile 13559. Both are
            // safe on an item that was not equipped: UnequipItem returns early on !IsItemEquiped.
            foreach (ItemDrop.ItemData source in MyOfferSources)
            {
                player.RemoveEquipAction(source);
                player.UnequipItem(source, false);

                inventory.RemoveItem(source);
            }

            State = Phase.Settling;
            Say("vos_trade_swapping");

            ZRoutedRpc.instance.InvokeRoutedRPC(RpcDeposit, PartnerId, player.GetPlayerName(), TradeItem.Write(MyOffer));
        }

        // Slot arithmetic rather than a CanAddItem loop, and DELIBERATELY PESSIMISTIC.
        //
        // CanAddItem is the wrong question twice over. It answers about the inventory as it stands, and the
        // giving half has not happened yet - so a one-sword-for-one-sword trade would fail on a full pack.
        // And it already counts empty slots into its own answer (`FindFreeStackSpace(...) + emptySlots *
        // maxStackSize >= stack`, decompile 56828), so asking it per item and treating a `true` as "this one
        // is free" silently lets several items lay claim to the same empty slot.
        //
        // So every incoming item is charged the slots it would need on its OWN, with no credit for merging
        // into a stack already in the pack. That can refuse a trade that would in fact have fitted, which is
        // the error worth making: the cost of being wrong the other way is items on the ground at settlement
        // time, when there is no longer anything to cancel. RPC_Deliver's drop-at-your-feet fallback exists
        // for the residual case and should never fire because of this.
        private static bool HasRoomFor(Inventory inventory, List<ItemDrop.ItemData> incoming, int slotsBeingFreed)
        {
            int free = inventory.GetEmptySlots() + slotsBeingFreed;

            foreach (ItemDrop.ItemData item in incoming)
            {
                int perSlot = Mathf.Max(1, item.m_shared.m_maxStackSize);
                free -= Mathf.CeilToInt(item.m_stack / (float)perSlot);
            }

            return free >= 0;
        }

        // ---- client handlers ---------------------------------------------------------------------------

        private static void RPC_Invite(long sender, string fromName)
        {
            try
            {
                if (Player.m_localPlayer == null) return;

                string name = Sanitise(fromName);

                if (Busy)
                {
                    // Answered rather than ignored, so the other player gets a "no" instead of silence.
                    ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcReply, Player.m_localPlayer.GetPlayerName(), 0);
                    return;
                }

                Reset(null);
                State = Phase.Invited;
                PartnerId = sender;
                PartnerName = name;
                HeardFromPartner();
                Say("vos_trade_wants", name);
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Invite)} failed. Reason: {ex}");
            }
        }

        private static void RPC_Reply(long sender, string fromName, int accepted)
        {
            try
            {
                if (State != Phase.Inviting || sender != PartnerId) return;

                HeardFromPartner();

                if (accepted == 0)
                {
                    Reset("vos_trade_they_declined", Sanitise(fromName));
                    return;
                }

                State = Phase.Open;
                Say("vos_trade_trading_with", PartnerName);
                SendMyState();
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Reply)} failed. Reason: {ex}");
            }
        }

        private static void RPC_Offer(long sender, ZPackage payload, int ready)
        {
            try
            {
                if (State != Phase.Open || sender != PartnerId) return;

                HeardFromPartner();

                List<TradeItem> items = TradeItem.Read(payload);
                if (items == null)
                {
                    Cancel("vos_wire_trade_why_unreadable");
                    return;
                }

                string signature = Signature(items);
                bool changed = signature != _theirSignature;

                _theirSignature = signature;
                TheirOffer.Clear();
                TheirOffer.AddRange(items);
                TheirReady = ready != 0;

                // Their offer moved, so anything we had confirmed was confirmed against something else.
                // The re-send that follows carries our UNCHANGED items, so their end sees no change and
                // does not clear again - which is what stops this bouncing between the two clients.
                if (changed && MyReady)
                {
                    MyReady = false;
                    Say("vos_trade_they_changed");
                    SendMyState();
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Offer)} failed. Reason: {ex}");
            }
        }

        private static void RPC_Cancel(long sender, string reason)
        {
            try
            {
                if (State == Phase.Idle || sender != PartnerId) return;

                // Ignored once we are settling: the goods are already with the server, and the swap is now
                // the server's to finish or refund. A late cancel from the partner cannot undo that.
                if (State == Phase.Settling) return;

                // The reason is the partner's English sentence (composed on their machine): shown in this player's language.
                Reset("vos_trade_partner_cancelled", PartnerName, ReasonFromWire(reason));
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Cancel)} failed. Reason: {ex}");
            }
        }

        // The goods arriving. Everything here is all-or-nothing on purpose: a partial add followed by no
        // acknowledgement would be paid out again on the next claim, and the difference between "some of it
        // twice" and "all of it once" is an item duplication bug.
        private static void RPC_Deliver(long sender, string deliveryId, long fromUid, string fromName, ZPackage payload)
        {
            try
            {
                Player player = Player.m_localPlayer;
                Inventory inventory = player != null ? player.GetInventory() : null;
                if (inventory == null) return;

                // ALREADY PAID. Escrow redelivers anything it has not seen acknowledged, which is the
                // correct behaviour and the reason a lost acknowledgement cannot cost anyone their goods -
                // but it means the second copy of a delivery is a normal event, not an anomaly. Answer it
                // by re-acknowledging and adding nothing.
                if (TradeInbox.AlreadyApplied(deliveryId))
                {
                    Diagnostics.Trace(() => $"trade: delivery \"{deliveryId}\" was already applied; re-acknowledging without adding anything.");
                    ZRoutedRpc.instance.InvokeRoutedRPC(RpcAck, fromUid);

                    if (State == Phase.Settling) Reset("vos_trade_complete");
                    return;
                }

                List<TradeItem> items = TradeItem.Read(payload);
                if (items == null)
                {
                    // NOT acknowledged, so the server keeps holding it. Better a stuck trade an admin can
                    // see in trades.json than a silent deletion.
                    Log.LogError("trade: a delivery from the server could not be read. It has NOT been acknowledged and remains in escrow.");
                    Say("vos_trade_damaged");
                    return;
                }

                var rebuilt = new List<ItemDrop.ItemData>(items.Count);

                foreach (TradeItem item in items)
                {
                    ItemDrop.ItemData one = item.Rebuild();
                    if (one != null)
                    {
                        rebuilt.Add(one);
                        continue;
                    }

                    Log.LogError($"trade: cannot rebuild \"{item.PrefabName}\" on this client, so the whole delivery is left in escrow.");
                    Say("vos_trade_missing_held", item.PrefabName);
                    return;
                }

                foreach (ItemDrop.ItemData one in rebuilt)
                {
                    if (inventory.AddItem(one)) continue;

                    // Out of room after all - dropped at the player's feet rather than lost. This is the
                    // last line of defence; Settle checked for room before any of this started.
                    ItemDrop.DropItem(one, one.m_stack, player.transform.position + player.transform.forward, Quaternion.identity);
                }

                // BEFORE the acknowledgement and immediately after the items land. This is a synchronous
                // file write in the same call stack as the AddItem calls above, deliberately: everything
                // between those two points is a window in which dying would let this delivery be applied a
                // second time on the next claim, so the window is kept to the write itself.
                TradeInbox.MarkApplied(deliveryId);

                long me = ZNet.instance != null ? ZNet.instance.LocalPlayerCharacterID.UserID : 0L;

                // Composed and shown on this client: plain VosText. The count picks the _one / _many wording; the trace stays English.
                int count = rebuilt.Count;
                string giver = Sanitise(fromName);
                if (fromUid == me)
                    SayText(VosText.Count("vos_trade_returned", count),
                        VosText.En(count == 1 ? "vos_trade_returned_one" : "vos_trade_returned_many", count));
                else
                    SayText(VosText.Count("vos_trade_received", count, giver),
                        VosText.En(count == 1 ? "vos_trade_received_one" : "vos_trade_received_many", count, giver));

                // Only now. The acknowledgement is what lets escrow let go, so it is sent after the items
                // are demonstrably in an inventory (or on the ground in front of us), never before.
                //
                // The depositor's uid comes off the WIRE rather than from PartnerId, because a delivery is
                // not necessarily part of the trade this client currently remembers: a claim after a
                // reconnect arrives with PartnerId back at zero, and a refund is addressed from the player
                // to themselves. Inferring the target here was a live item-duplication bug - the ack would
                // name the wrong escrow record, close nothing, and the goods would be paid out again on the
                // next claim.
                ZRoutedRpc.instance.InvokeRoutedRPC(RpcAck, fromUid);

                if (State == Phase.Settling) Reset("vos_trade_complete");
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Deliver)} failed - the delivery was NOT acknowledged and stays in escrow. Reason: {ex}");
            }
        }

        // ---- server handlers ---------------------------------------------------------------------------

        private static void RPC_Deposit(long sender, long partner, string partyName, ZPackage payload)
        {
            try
            {
                if (ZNet.instance == null || !ZNet.instance.IsServer()) return;

                List<TradeItem> items = TradeItem.Read(payload);

                if (items == null || !TradeEscrow.Accept(sender, partner, partyName, items))
                {
                    // Handed straight back, as the very bytes that arrived. The server does not need to
                    // understand a payload to return it, and the client that wrote it can certainly read
                    // it - so even an unparseable deposit gets its items home.
                    // fromUid is the depositor themselves, so their acknowledgement names a record that does
                    // not exist and closes nothing - which is exactly right for a payload that never
                    // entered escrow in the first place.
                    // An EMPTY delivery id, which the ledger ignores outright. A refusal echo is a one-shot
                    // that never entered escrow, so there is nothing to redeliver and therefore nothing to
                    // recognise a repeat of - and burning a remembered id on it would evict a real one.
                    Log.LogWarning($"trade: refusing a deposit from {sender:x}; echoing it back untouched.");
                    payload.SetPos(0);
                    ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcDeliver, string.Empty, sender, partyName ?? string.Empty, payload);
                    return;
                }

                DeliverIfMatched(sender);
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Deposit)} failed for sender={sender}. Reason: {ex}");
            }
        }

        private static void DeliverIfMatched(long party)
        {
            if (!TradeEscrow.TryMatch(party, out TradeEscrow.Deposit forParty, out TradeEscrow.Deposit forPartner)) return;

            long partner = TradeEscrow.PartyOf(forParty);

            Send(party, forParty);
            Send(partner, forPartner);
        }

        private static void Send(long to, TradeEscrow.Deposit deposit)
        {
            if (deposit == null || to == 0L) return;

            ZRoutedRpc.instance.InvokeRoutedRPC(to, RpcDeliver, TradeEscrow.IdOf(deposit),
                TradeEscrow.PartyOf(deposit), TradeEscrow.NameOf(deposit), TradeItem.Write(TradeEscrow.ItemsOf(deposit)));

            TradeEscrow.MarkSent(deposit);

            Log.LogInfo($"trade: sent {TradeEscrow.ItemsOf(deposit).Count} item(s) from {TradeEscrow.NameOf(deposit)} to {to:x}.");
        }

        private static void RPC_Ack(long sender, long partner)
        {
            try
            {
                if (ZNet.instance == null || !ZNet.instance.IsServer()) return;

                TradeEscrow.Collect(sender, partner);
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Ack)} failed for sender={sender}. Reason: {ex}");
            }
        }

        private static void RPC_Claim(long sender)
        {
            try
            {
                if (ZNet.instance == null || !ZNet.instance.IsServer()) return;

                List<TradeEscrow.Deposit> pending = TradeEscrow.PendingFor(sender);
                if (pending.Count == 0) return;

                Log.LogInfo($"trade: {sender:x} reconnected with {pending.Count} delivery(ies) waiting.");

                foreach (TradeEscrow.Deposit deposit in pending) Send(sender, deposit);
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Claim)} failed for sender={sender}. Reason: {ex}");
            }
        }

        // ---- odds and ends -----------------------------------------------------------------------------

        // The offer as one comparable string. Only ever tested for equality, so the format does not matter
        // beyond covering every field that changes what is being handed over.
        private static string Signature(List<TradeItem> items)
        {
            if (items == null || items.Count == 0) return string.Empty;

            var sb = new System.Text.StringBuilder();

            foreach (TradeItem item in items)
            {
                sb.Append(item.PrefabName).Append('|')
                  .Append(item.Stack).Append('|')
                  .Append(item.Quality).Append('|')
                  .Append(item.Variant).Append('|')
                  .Append(item.Durability.ToString("0.##")).Append(';');
            }

            return sb.ToString();
        }

        // Names and reasons off the wire are drawn straight into an IMGUI window. Angle brackets are the
        // whole attack surface - the same treatment WhisperRpc gives them, for the same reason.
        private static string Sanitise(string value)
        {
            if (string.IsNullOrEmpty(value)) return VosText.L("vos_trade_someone");

            string cleaned = value.Replace('<', ' ').Replace('>', ' ').Trim();
            if (cleaned.Length > 40) cleaned = cleaned.Substring(0, 40);

            return cleaned.Length == 0 ? VosText.L("vos_trade_someone") : cleaned;
        }

        // A cancel reason off the wire, ready to show. The partner's client composed it in ENGLISH (Cancel above): a sentence this
        // build knows is shown in this player's language, anything else (an older or modified client) as sent, cleaned like a name.
        // Angle brackets go before the match, and the length is capped before it, so the match cannot be handed markup or a
        // megabyte; a recognised sentence is NOT cut to Sanitise's 40 characters, which would cut the translation mid-word.
        private static string ReasonFromWire(string raw)
        {
            string text = (raw ?? string.Empty).Replace('<', ' ').Replace('>', ' ').Trim();
            if (text.Length > 200) text = text.Substring(0, 200);

            string shown = VosText.FromWire(text);
            return string.Equals(shown, text, StringComparison.Ordinal) ? Sanitise(text) : shown;
        }

        // The status line and the English trace of it. The key's words are composed and shown on this client (VosText.L); the trace
        // is a developer log line and stays English.
        private static void Say(string key, params object[] words)
        {
            Status = VosText.L(key, words);
            string english = VosText.En(key, words);
            Diagnostics.Trace(() => "trade: " + english);
        }

        // For a line whose key was picked by a count (VosText.Count): the player's text and its English twin for the trace.
        private static void SayText(string text, string english)
        {
            Status = text ?? string.Empty;
            Diagnostics.Trace(() => "trade: " + english);
        }

        // ---- test hook ---------------------------------------------------------------------------------
        //
        // The ONE entry point vikingos_tradetest needs that the ordinary path cannot hand it, and it is
        // deliberately the last line of Settle rather than anything of its own.
        //
        // Everything else the harness drives - the match, the delivery, the acknowledgement, the claim, the
        // refund sweep - it reaches through the real RPCs, because in single player there is no second
        // process to route to and none is needed: ZRoutedRpc hands a server-addressed call straight to
        // HandleRoutedRPC in the same call stack when the target is itself (decompile 70934), and a listen
        // server IS itself. So RPC_Deposit, TryMatch, Send, RPC_Deliver, TradeInbox and RPC_Ack all run for
        // real, on real items, exactly as they would between two machines.
        //
        // Not exposed as "make RpcDeposit internal": the point is that the harness sends the same call
        // Settle sends, not that it gets to compose its own.
        internal static class ForTesting
        {
            public static void SendDeposit(long partner, string partyName, List<TradeItem> items)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(RpcDeposit, partner, partyName, TradeItem.Write(items));
            }

            // A trade session with nobody on the other end, so a test driver can open the trade window and press its buttons: no RPC
            // is sent and nothing moves. `phase` is Invited, Inviting or Open. Give the LOCAL player's own user id as the partner
            // (ZNet.instance.LocalPlayerCharacterID.UserID): the peer list then holds it, and the heartbeat's pings to oneself keep
            // the session alive - any other id is "gone" at the next Tick and the session is called off, which is what a real
            // partner dropping does. Close it with TradeWindow.CloseAndCancel().
            public static void Begin(Phase phase, string partnerName, long partnerId)
            {
                Reset(null);
                State = phase;
                PartnerId = partnerId;
                PartnerName = partnerName ?? string.Empty;
                HeardFromPartner();
            }
        }
    }
}
