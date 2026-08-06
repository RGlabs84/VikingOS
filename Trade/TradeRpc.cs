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
                    ZRoutedRpc.instance.Register<long, string, ZPackage>(RpcDeliver, RPC_Deliver);
                    ZRoutedRpc.instance.Register<long>(RpcAck, RPC_Ack);
                    ZRoutedRpc.instance.Register(RpcClaim, RPC_Claim);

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
            Reset("left the world");
        }

        private static void Reset(string reason)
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

            if (!string.IsNullOrEmpty(reason)) Status = reason;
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
                Say("You are already in a trade.");
                return;
            }

            if (uid == 0L || ZRoutedRpc.instance == null || Player.m_localPlayer == null) return;

            Reset(null);
            State = Phase.Inviting;
            PartnerId = uid;
            PartnerName = name ?? string.Empty;

            ZRoutedRpc.instance.InvokeRoutedRPC(uid, RpcInvite, Player.m_localPlayer.GetPlayerName());
            Say($"Asked {PartnerName} to trade...");
        }

        public static void AcceptInvite()
        {
            if (State != Phase.Invited) return;

            State = Phase.Open;
            ZRoutedRpc.instance.InvokeRoutedRPC(PartnerId, RpcReply, Player.m_localPlayer.GetPlayerName(), 1);
            Say($"Trading with {PartnerName}.");
            SendMyState();
        }

        public static void DeclineInvite()
        {
            if (State != Phase.Invited) return;

            ZRoutedRpc.instance.InvokeRoutedRPC(PartnerId, RpcReply, Player.m_localPlayer.GetPlayerName(), 0);
            Reset("Declined.");
        }

        // Sent to the partner as well as applied locally, so their window closes too rather than hanging on
        // a trade that no longer exists on this end.
        public static void Cancel(string reason)
        {
            if (State == Phase.Idle) return;

            // Deliberately refused once the goods are with the server. There is nothing left to cancel at
            // that point - the items are out of both inventories, and the only thing that resolves the
            // situation is escrow, which will either complete the swap or hand everything back.
            if (State == Phase.Settling)
            {
                Say("Too late to cancel - the server has both sides and is completing the swap.");
                return;
            }

            if (PartnerId != 0L && ZRoutedRpc.instance != null)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(PartnerId, RpcCancel, reason ?? "cancelled");
            }

            Reset(string.IsNullOrEmpty(reason) ? "Trade cancelled." : "Trade cancelled: " + reason);
        }

        // ---- editing the offer -------------------------------------------------------------------------

        public static void AddToOffer(ItemDrop.ItemData item)
        {
            if (State != Phase.Open || item?.m_shared == null) return;

            if (item.m_dropPrefab == null)
            {
                Say("That item cannot be traded - it has no prefab to identify it by.");
                return;
            }

            if (MyOffer.Count >= 16)
            {
                Say("That is as much as one trade will carry.");
                return;
            }

            if (MyOfferSources.Contains(item))
            {
                Say("That one is already on the table.");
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

            if (State != Phase.Open || _settled) return;
            if (!MyReady || !TheirReady) return;

            Settle();
        }

        private static void Settle()
        {
            _settled = true;

            Player player = Player.m_localPlayer;
            Inventory inventory = player != null ? player.GetInventory() : null;

            if (inventory == null)
            {
                Cancel("no inventory");
                return;
            }

            // CHECKED BEFORE ANYTHING IS REMOVED. Every one of these is a reason to abandon the trade with
            // both inventories untouched, which is only possible while they still are.
            foreach (ItemDrop.ItemData source in MyOfferSources)
            {
                if (!inventory.ContainsItem(source))
                {
                    _settled = false;
                    Cancel("one of your items is no longer in your inventory");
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
                    Cancel($"\"{offered.PrefabName}\" does not exist on your client - you may be missing a mod they have");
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
                Cancel("your inventory has no room for what they are offering");
                return;
            }

            // Past this line the trade is happening. Items leave the inventory and go to the server.
            foreach (ItemDrop.ItemData source in MyOfferSources)
            {
                inventory.RemoveItem(source);
            }

            State = Phase.Settling;
            Say("Both confirmed - the server is completing the swap.");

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
                Say($"{name} wants to trade.");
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

                if (accepted == 0)
                {
                    Reset($"{Sanitise(fromName)} declined.");
                    return;
                }

                State = Phase.Open;
                Say($"Trading with {PartnerName}.");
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

                List<TradeItem> items = TradeItem.Read(payload);
                if (items == null)
                {
                    Cancel("their offer could not be read");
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
                    Say("They changed their offer - confirm again.");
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

                Reset($"{PartnerName} cancelled: {Sanitise(reason)}");
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Cancel)} failed. Reason: {ex}");
            }
        }

        // The goods arriving. Everything here is all-or-nothing on purpose: a partial add followed by no
        // acknowledgement would be paid out again on the next claim, and the difference between "some of it
        // twice" and "all of it once" is an item duplication bug.
        private static void RPC_Deliver(long sender, long fromUid, string fromName, ZPackage payload)
        {
            try
            {
                Player player = Player.m_localPlayer;
                Inventory inventory = player != null ? player.GetInventory() : null;
                if (inventory == null) return;

                List<TradeItem> items = TradeItem.Read(payload);
                if (items == null)
                {
                    // NOT acknowledged, so the server keeps holding it. Better a stuck trade an admin can
                    // see in trades.json than a silent deletion.
                    Log.LogError("trade: a delivery from the server could not be read. It has NOT been acknowledged and remains in escrow.");
                    Say("A trade delivery arrived damaged and was left with the server. Report this.");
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
                    Say($"A trade contained \"{item.PrefabName}\", which does not exist on your client. It is still held by the server.");
                    return;
                }

                foreach (ItemDrop.ItemData one in rebuilt)
                {
                    if (inventory.AddItem(one)) continue;

                    // Out of room after all - dropped at the player's feet rather than lost. This is the
                    // last line of defence; Settle checked for room before any of this started.
                    ItemDrop.DropItem(one, one.m_stack, player.transform.position + player.transform.forward, Quaternion.identity);
                }

                long me = ZNet.instance != null ? ZNet.instance.LocalPlayerCharacterID.UserID : 0L;

                Say(fromUid == me
                    ? $"Returned to you: {rebuilt.Count} item(s) from a trade that did not complete."
                    : $"Received {rebuilt.Count} item(s) from {Sanitise(fromName)}.");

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

                if (State == Phase.Settling) Reset("Trade complete.");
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
                    Log.LogWarning($"trade: refusing a deposit from {sender:x}; echoing it back untouched.");
                    payload.SetPos(0);
                    ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcDeliver, sender, partyName ?? string.Empty, payload);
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

            ZRoutedRpc.instance.InvokeRoutedRPC(to, RpcDeliver,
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
            if (string.IsNullOrEmpty(value)) return "someone";

            string cleaned = value.Replace('<', ' ').Replace('>', ' ').Trim();
            if (cleaned.Length > 40) cleaned = cleaned.Substring(0, 40);

            return cleaned.Length == 0 ? "someone" : cleaned;
        }

        private static void Say(string text)
        {
            Status = text ?? string.Empty;
            Diagnostics.Trace(() => "trade: " + Status);
        }
    }
}
