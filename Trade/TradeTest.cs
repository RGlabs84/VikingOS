using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx.Logging;
using UnityEngine;

namespace BarrkUI.Trading
{
    // vikingos_tradetest - the solo self-test for the one feature in this mod that can destroy a player's
    // gear.
    //
    // WHY IT EXISTS. Trading is the only thing VikingOS does that MOVES an item, and it was written with no
    // test path at all: there is one player and there has never been a second client. Every "multiplayer
    // pass" this project has run was one player plus a script writing to the server's outbox, and that trick
    // does not stretch to cover a trade. It fakes a MESSAGE, because chat is a broadcast RPC. A trade needs
    // a PEER: an entry in GetPlayerList, a uid to route to, an Inventory to remove from and add to, and a
    // client running the trade state machine. A dedicated server has no Player and no Inventory and cannot
    // be the other half of a trade.
    //
    // BUT THE DANGEROUS HALF IS TESTABLE SOLO, and that is the fact this whole file rests on: single player
    // is already a listen server. ZNet.IsServer() is true, ZRoutedRpc exists, and a server-addressed call is
    // handed straight to HandleRoutedRPC in the same call stack rather than routed anywhere at all
    // (decompile 70934) - because when you are the server, the server peer is you. So the entire settlement
    // path already runs end to end on one machine:
    //
    //     inventory -> RPC_Deposit -> TradeEscrow -> trades.json -> RPC_Deliver -> TradeInbox -> RPC_Ack
    //
    // Everything that can destroy or duplicate an item is on that line, and every step of it below is the
    // REAL one, running on REAL items out of the player's own inventory. Nothing here reimplements any of
    // it - a harness that reimplements the thing it is testing tests the reimplementation.
    //
    // WHAT THE HARNESS DOES ON THE PARTNER'S BEHALF, stated plainly because it is the honest limit of this
    // test. Exactly two things, and both are single calls into the real code rather than substitutes for it:
    //
    //   1. the partner's DEPOSIT      - TradeEscrow.Accept, which is precisely what RPC_Deposit does after
    //                                   it has read the payload;
    //   2. the partner's ACK          - TradeEscrow.Collect, which is precisely and entirely what RPC_Ack
    //                                   does.
    //
    // WHAT IT CANNOT PROVE, and what still needs two real clients: the negotiation wire, offers crossing
    // between two machines, confirmations clearing each other, and a heartbeat over a real connection.
    // Those are the half of trading that cannot lose anything, which is why this harness covers the other
    // half first.
    //
    // NON-DESTRUCTIVE BY CONSTRUCTION. The synthetic partner's offer is a copy of the player's own, sent
    // back through the wire - so a successful swap ends with the inventory exactly as it started, and THE
    // INVENTORY IS THE ORACLE. Anything the wire, the disk or the rebuild quietly loses shows up as a
    // difference in the player's own pack, field by field, without needing a table of expected values.
    //
    // IF A RUN FAILS PART WAY THROUGH, nothing is lost: the items are in escrow, which is the entire point
    // of escrow. 'vikingos_tradetest status' shows them and 'vikingos_tradetest claim' - or simply logging
    // back in, which claims automatically - brings them home.
    internal static class TradeTest
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.TradeTest");

        // The synthetic partner's uid. Any non-zero value that is not our own works - escrow only ever uses
        // it as a dictionary key and a routing target, and routing to a peer that does not exist is a no-op
        // in ZRoutedRpc.RouteRPC (it looks the peer up, finds nothing and returns). Deliberately a constant
        // rather than a random number so a record left behind by a failed run is instantly recognisable as
        // this harness's and not a real player's.
        private const long PartnerUid = 0x5649_4B49_4E47_0001L;      // "VIKING" + 1
        private const string PartnerName = "Test Partner";

        // TradeItem.Read refuses a payload claiming more than this, so the whole-inventory framing pass in
        // 'roundtrip' stops here rather than reporting a failure that is actually a deliberate limit.
        private const int MaxItemsPerPayload = 64;

        // ---- the command -------------------------------------------------------------------------------

        public static void Run(Terminal.ConsoleEventArgs args)
        {
            var report = new TestReport(args.Context);

            string sub = args.Args.Length > 1 ? args.Args[1].ToLowerInvariant() : string.Empty;
            int count = ParseCount(args, 2);

            if (sub.Length == 0 || sub == "help" || sub == "?")
            {
                Usage(report);
                return;
            }

            if (sub == "status")
            {
                Status(report);
                return;
            }

            // Only the three tests that MOVE anything need a clear escrow to start from. 'roundtrip' moves
            // nothing and 'claim' exists precisely to be run when escrow is not empty, so neither may be
            // locked out by a record left behind by an earlier failure - those are the two you would most
            // want to run at exactly that moment.
            bool moves = sub == "swap" || sub == "dupe" || sub == "refund";

            string blocked;

            if (!Ready(moves, out blocked))
            {
                report.Line("vikingos_tradetest: " + blocked);
                return;
            }

            try
            {
                switch (sub)
                {
                    case "roundtrip": RoundTrip(report); break;
                    case "swap": Swap(report, count, false); break;
                    case "dupe": Swap(report, count, true); break;
                    case "refund": Refund(report, count); break;
                    case "claim": Claim(report); break;
                    default:
                        report.Line($"vikingos_tradetest: no such test '{sub}'.");
                        Usage(report);
                        return;
                }
            }
            catch (Exception ex)
            {
                // A throw part way through a moving test is the case the recovery line exists for: the
                // items are either in the inventory or in escrow, and never in neither.
                report.Fail("the test threw: " + ex.Message);
                report.Line("  Nothing is lost. Run 'vikingos_tradetest status' to see what escrow is holding,");
                report.Line("  then 'vikingos_tradetest claim' (or just relog) to bring it home.");
                Log.LogError(ex.ToString());
            }

            report.Summary();
        }

        private static void Usage(TestReport report)
        {
            report.Line("vikingos_tradetest - drives the REAL trade settlement path against a synthetic partner.");
            report.Line("  roundtrip     every item you are carrying through capture -> wire -> read -> rebuild.");
            report.Line("                Moves nothing. Catches lossy serialisation eating another mod's data.");
            report.Line("  swap [n]      a whole trade: deposit both sides, match, deliver, acknowledge.");
            report.Line("                Your n items come back to you, so your pack is the expected result.");
            report.Line("  dupe [n]      a swap, then the same delivery re-sent. Nothing may arrive twice.");
            report.Line("  refund [n]    a deposit nobody counters, aged past the timeout, swept and claimed.");
            report.Line("  status        what escrow and the delivery ledger currently hold.");
            report.Line("  claim         ask the server for anything it is holding for you (recovery).");
            report.Line("Single player / listen server only - it must be able to be both halves at once.");
        }

        private static int ParseCount(Terminal.ConsoleEventArgs args, int index)
        {
            int count;
            if (args.Args.Length <= index || !int.TryParse(args.Args[index], out count)) return 1;

            // 16 is AddToOffer's own cap on how much one trade will carry.
            return Mathf.Clamp(count, 1, 16);
        }

        // `needsEmptyEscrow` is true only for the tests that move something. See the note at the call site.
        private static bool Ready(bool needsEmptyEscrow, out string reason)
        {
            reason = string.Empty;

            if (!SessionState.IsLive || Player.m_localPlayer == null)
            {
                reason = $"not in a world yet ({SessionState.Describe()}).";
                return false;
            }

            if (ZNet.instance == null || ZRoutedRpc.instance == null)
            {
                reason = "there is no network session, so there is no server half to talk to.";
                return false;
            }

            // THE GUARD THAT MATTERS. This harness deposits into escrow and acknowledges on a partner's
            // behalf, both of which are the SERVER's job. On a client connected to somebody else's server
            // those calls would run against a local escrow that is not the authority - meaningless at best,
            // and confusing to whoever reads the resulting trades.json. It has to be the same machine.
            if (!ZNet.instance.IsServer())
            {
                reason = "this is a client on somebody else's server. The self-test has to BE the server " +
                         "(single player, or your own listen server) because it plays both halves.";
                return false;
            }

            if (TradeRpc.Busy)
            {
                reason = $"you are in a real trade right now ({TradeRpc.State}). Finish or cancel it first.";
                return false;
            }

            // ForTesting.All() rather than TradeEscrow.Count, and the difference is not cosmetic: Count reads
            // the dictionary WITHOUT forcing the load, so on a session where nothing has touched escrow yet
            // it answers 0 whatever trades.json actually holds. All() calls EnsureLoaded first, so this
            // guard is asked of the real state rather than of an empty cache.
            int held = TradeEscrow.ForTesting.All().Count;

            if (needsEmptyEscrow && held > 0)
            {
                reason = $"escrow is already holding {held} deposit(s). Run 'vikingos_tradetest status' to see " +
                         $"what, and 'vikingos_tradetest claim' to bring anything owed to you home first.";
                return false;
            }

            return true;
        }

        // ---- roundtrip ---------------------------------------------------------------------------------

        // Moves nothing and risks nothing, and catches the failure that costs the most for the least noise:
        // a field that TradeItem does not carry is not a wrong number on a card, it is an enchant or another
        // mod's per-item state evaporating out of somebody's inventory at the moment a trade completes.
        //
        // Two passes, because they fail differently. One item at a time isolates WHICH item and which field;
        // the whole inventory in one package tests the count-prefixed framing, which is the thing that
        // breaks when a field is added to the writer and forgotten in the reader.
        private static void RoundTrip(TestReport report)
        {
            Inventory inventory = Player.m_localPlayer.GetInventory();
            var items = new List<ItemDrop.ItemData>(inventory.GetAllItems());

            report.Line($"roundtrip: {items.Count} item(s) in your inventory.");

            int checkedItems = 0;
            int skipped = 0;

            foreach (ItemDrop.ItemData item in items)
            {
                if (item?.m_shared == null) continue;

                if (item.m_dropPrefab == null)
                {
                    // AddToOffer refuses these too, and says so. Not a failure of the wire.
                    report.Line($"  skip  {Describe(item)} - no drop prefab, so a trade could not identify it.");
                    skipped++;
                    continue;
                }

                checkedItems++;

                // Per item, so one item that throws is one reported failure rather than the end of the
                // sweep. A diagnostic that stops at the first bad item tells you about that item and hides
                // however many others are just as bad.
                try
                {
                    TradeItem captured = TradeItem.From(item, item.m_stack);
                    List<TradeItem> read = TradeItem.Read(TradeItem.Write(new List<TradeItem> { captured }));

                    if (read == null || read.Count != 1)
                    {
                        report.Fail($"{Describe(item)} - the payload could not be read back off the wire.");
                        continue;
                    }

                    ItemDrop.ItemData rebuilt = read[0].Rebuild();

                    if (rebuilt == null)
                    {
                        report.Fail($"{Describe(item)} - Rebuild returned nothing, so this item could not be received.");
                        continue;
                    }

                    var problems = new List<string>();
                    CompareFields(item, rebuilt, problems);

                    if (problems.Count == 0) continue;

                    report.Fail($"{Describe(item)} does not survive the round trip:");
                    foreach (string problem in problems) report.Line("        " + problem);
                }
                catch (Exception ex)
                {
                    report.Fail($"{Describe(item)} threw on the way round: {ex.Message}");
                    Log.LogError(ex.ToString());
                }
            }

            report.Line($"  {checkedItems} item(s) checked, {skipped} skipped.");

            // ---- the framing pass ----

            var payload = new List<TradeItem>();
            foreach (ItemDrop.ItemData item in items)
            {
                if (item?.m_shared == null || item.m_dropPrefab == null) continue;
                if (payload.Count >= MaxItemsPerPayload) break;
                payload.Add(TradeItem.From(item, item.m_stack));
            }

            if (payload.Count == 0)
            {
                report.Line("  nothing tradeable to test the multi-item framing with.");
                return;
            }

            if (checkedItems > MaxItemsPerPayload)
            {
                report.Line($"  framing pass covers the first {MaxItemsPerPayload} - TradeItem.Read refuses more, " +
                            $"deliberately, and an offer is capped at 16 anyway.");
            }

            List<TradeItem> framed = TradeItem.Read(TradeItem.Write(payload));

            if (framed == null)
            {
                report.Fail($"a {payload.Count}-item payload could not be read back at all.");
                return;
            }

            report.Check(framed.Count == payload.Count,
                $"a {payload.Count}-item payload comes back with {framed.Count} item(s)");

            int framingProblems = 0;

            for (int i = 0; i < Math.Min(framed.Count, payload.Count); i++)
            {
                string sent = KeyOf(payload[i]);
                string got = KeyOf(framed[i]);
                if (sent == got) continue;

                framingProblems++;
                report.Line($"  item {i} changed in a multi-item payload:");
                report.Line("        sent " + sent);
                report.Line("        got  " + got);
            }

            report.Check(framingProblems == 0, "every item survives being sent alongside the others");
        }

        // ---- swap, and the dupe test built on it -------------------------------------------------------

        // THE ONE THAT MATTERS. Both halves deposited, matched, delivered, acknowledged, and the escrow
        // record closed - all of it the real code, all of it in one call stack, on real items.
        //
        // `alsoTestDupe` continues past a completed swap into the exact scenario the multiplayer sheet
        // describes in words: a delivery that the receiver has already applied is reopened and re-sent. That
        // is not a hypothetical - it is what a lost acknowledgement, a server restart between ack and save,
        // or a normal logoff each look like from escrow's side. If items appear twice here, the receiver's
        // ledger is not working and nothing else in this feature should ship.
        private static void Swap(TestReport report, int count, bool alsoTestDupe)
        {
            try
            {
                RunSwap(report, count, alsoTestDupe);
            }
            finally
            {
                // A completed swap clears both records, so reaching here with the partner's still open means
                // something above went wrong or threw. It is dropped rather than left to block every later
                // run, and it is the ONE deposit in this system that may be dropped: its items are copies
                // that never left anyone's inventory, so nothing anywhere is short of them. A real deposit
                // is somebody's property and is never discarded - it is refunded through the sweep.
                if (TradeEscrow.ForTesting.Find(PartnerUid) != null)
                {
                    TradeEscrow.Withdraw(PartnerUid);
                    report.Line("  the harness's synthetic deposit was still in escrow and has been discarded " +
                                "(its items were copies - nothing real was in it).");
                }
            }
        }

        private static void RunSwap(TestReport report, int count, bool alsoTestDupe)
        {
            Player player = Player.m_localPlayer;
            Inventory inventory = player.GetInventory();
            long me = ZNet.GetUID();

            if (me == PartnerUid)
            {
                report.Fail("your session uid collided with the harness's synthetic partner. Rejoin the world.");
                return;
            }

            string note;
            List<ItemDrop.ItemData> picked = Pick(inventory, count, out note);

            if (picked.Count == 0)
            {
                report.Line("swap: nothing in your inventory can be traded (everything is equipped, or has no drop prefab).");
                return;
            }

            if (note.Length > 0) report.Line("  " + note);
            if (picked.Count < count) report.Line($"  asked for {count}, only {picked.Count} could be traded.");

            report.Line($"swap: putting up {picked.Count} item(s):");
            foreach (ItemDrop.ItemData item in picked) report.Line("        " + Describe(item));

            Dictionary<string, int> before = Signature(inventory);

            // Captured exactly as AddToOffer captures it - the whole stack, by the same call.
            var mine = new List<TradeItem>();
            foreach (ItemDrop.ItemData item in picked) mine.Add(TradeItem.From(item, item.m_stack));

            // The partner offers back what we offered, and it goes through Write/Read on the way so it is a
            // genuinely separate list that has been over the wire - not an alias of ours. This is what makes
            // the inventory its own expected result.
            List<TradeItem> theirs = TradeItem.Read(TradeItem.Write(mine));

            if (theirs == null)
            {
                report.Fail("the partner's offer could not be read off the wire, so the swap was not started. Nothing moved.");
                return;
            }

            // 1. THE PARTNER DEPOSITS FIRST. One call, and it is the same one RPC_Deposit makes.
            if (!TradeEscrow.Accept(PartnerUid, me, PartnerName, theirs))
            {
                report.Fail("escrow refused the partner's deposit, so the swap was not started. Nothing moved.");
                return;
            }

            TradeEscrow.Deposit theirRecord = TradeEscrow.ForTesting.Find(PartnerUid);
            string deliveryId = TradeEscrow.IdOf(theirRecord);

            report.Check(!string.IsNullOrEmpty(deliveryId), $"the partner's deposit was minted an id ({deliveryId})");
            report.Check(!TradeInbox.AlreadyApplied(deliveryId), "that id is one your ledger has never seen");

            // 2. OUR SIDE LEAVES THE INVENTORY, in the same order and by the same call Settle uses. From
            //    here until the delivery lands the items exist only in escrow, which is exactly the window
            //    the whole design is built around.
            foreach (ItemDrop.ItemData item in picked) inventory.RemoveItem(item);

            // 3. THE REAL DEPOSIT. Everything after this line happens inside this call: RPC_Deposit takes
            //    our goods in, TryMatch finds both halves, Send delivers ours to the partner and theirs to
            //    us, RPC_Deliver rebuilds and adds them, TradeInbox records the delivery, and RPC_Ack closes
            //    escrow's record. In single player none of it is routed anywhere - it is all one call stack.
            TradeRpc.ForTesting.SendDeposit(PartnerUid, player.GetPlayerName(), mine);

            TradeEscrow.Deposit myRecord = TradeEscrow.ForTesting.Find(me);

            if (myRecord == null)
            {
                report.Fail("escrow never took our deposit in - RPC_Deposit refused it.");
                RestoreIfMissing(report, inventory, before, mine);
            }
            else
            {
                report.Check(TradeEscrow.ForTesting.IsSent(myRecord), "our goods were handed on to the partner");
                report.Check(!TradeEscrow.ForTesting.IsCollected(myRecord),
                    "our deposit is still held, because the synthetic partner has not acknowledged yet");
            }

            report.Check(TradeEscrow.ForTesting.IsCollected(theirRecord),
                "the partner's deposit was acknowledged by us and escrow closed it");
            report.Check(TradeInbox.AlreadyApplied(deliveryId),
                $"the delivery ledger now remembers {deliveryId}");
            report.Check(FileMentions(TradeInbox.FilePath, deliveryId),
                "trade-inbox.json on disk holds that id - it survived, which is the whole point of it");

            // ---- the dupe pass ----
            if (alsoTestDupe)
            {
                Dictionary<string, int> midway = Signature(inventory);

                report.Line("dupe: reopening the delivery you were already paid, and asking for it again.");
                report.Line("      (the same edit the multiplayer sheet describes: set 'collected' back to false)");

                TradeEscrow.ForTesting.Uncollect(theirRecord);

                report.Check(!TradeEscrow.ForTesting.IsCollected(theirRecord), "the record is open again");

                // The REAL claim path - the same one a client runs on its first frame in a world.
                TradeRpc.ClaimPending();

                Dictionary<string, int> afterRedelivery = Signature(inventory);
                List<string> duped = Diff(midway, afterRedelivery);

                report.Check(duped.Count == 0, "NOTHING ARRIVED A SECOND TIME");

                foreach (string line in duped) report.Line("        " + line);

                report.Check(TradeEscrow.ForTesting.IsCollected(theirRecord),
                    "the redelivery was acknowledged without adding anything, so escrow closed it again");
                report.Line("      (with 'vikingos_debug on' the log also says: was already applied)");
            }

            // 4. THE PARTNER ACKNOWLEDGES. The second and last thing this harness does on their behalf, and
            //    it is exactly and entirely the body of RPC_Ack. With both sides acknowledged the trade is
            //    over and escrow is holding nothing.
            TradeEscrow.Collect(PartnerUid, me);

            report.Check(TradeEscrow.Count == 0, "escrow is empty");
            report.Check(EscrowFileIsEmpty(), "trades.json on disk holds no deposits");

            Dictionary<string, int> after = Signature(inventory);
            List<string> differences = Diff(before, after);

            report.Check(differences.Count == 0,
                "your inventory is EXACTLY as it was - every field survived capture, wire, disk, rebuild and add");

            foreach (string line in differences) report.Line("        " + line);
        }

        // ---- refund ------------------------------------------------------------------------------------

        // A deposit whose counterpart never turns up. The sweep re-addresses it to its owner rather than
        // pushing it back at them, so the return travels the same claim path as everything else - which is
        // the part worth testing, because it is the path a disconnected player's goods come home by.
        private static void Refund(TestReport report, int count)
        {
            Player player = Player.m_localPlayer;
            Inventory inventory = player.GetInventory();
            long me = ZNet.GetUID();

            string note;
            List<ItemDrop.ItemData> picked = Pick(inventory, count, out note);

            if (picked.Count == 0)
            {
                report.Line("refund: nothing in your inventory can be traded.");
                return;
            }

            if (note.Length > 0) report.Line("  " + note);
            if (picked.Count < count) report.Line($"  asked for {count}, only {picked.Count} could be traded.");

            report.Line($"refund: depositing {picked.Count} item(s) that nobody will counter:");
            foreach (ItemDrop.ItemData item in picked) report.Line("        " + Describe(item));

            Dictionary<string, int> before = Signature(inventory);

            var mine = new List<TradeItem>();
            foreach (ItemDrop.ItemData item in picked) mine.Add(TradeItem.From(item, item.m_stack));

            foreach (ItemDrop.ItemData item in picked) inventory.RemoveItem(item);

            TradeRpc.ForTesting.SendDeposit(PartnerUid, player.GetPlayerName(), mine);

            TradeEscrow.Deposit record = TradeEscrow.ForTesting.Find(me);

            if (record == null)
            {
                report.Fail("escrow never took the deposit in - RPC_Deposit refused it.");
                RestoreIfMissing(report, inventory, before, mine);
                return;
            }

            string deliveryId = TradeEscrow.IdOf(record);

            report.Check(Diff(before, Signature(inventory)).Count > 0, "the items have left your inventory");
            report.Check(!TradeEscrow.ForTesting.IsSent(record), "nothing was delivered - there is no counterpart to match");

            double timeout = TradeEscrow.ForTesting.UnmatchedTimeout;
            report.Line($"  ageing the record past the {timeout:F0}s unmatched timeout and running the sweep.");

            TradeEscrow.ForTesting.Backdate(record, timeout + 5.0);
            TradeEscrow.ForTesting.ForceTick();

            report.Check(TradeEscrow.ForTesting.PartnerOf(record) == me,
                "the sweep re-addressed the deposit to you, so it is now a normal pending delivery");

            // The real claim path, same as a client's first frame in a world.
            TradeRpc.ClaimPending();

            report.Check(TradeInbox.AlreadyApplied(deliveryId), $"the delivery ledger remembers {deliveryId}");
            report.Check(TradeEscrow.Count == 0, "escrow is empty");
            report.Check(EscrowFileIsEmpty(), "trades.json on disk holds no deposits");

            List<string> differences = Diff(before, Signature(inventory));

            report.Check(differences.Count == 0, "your inventory is EXACTLY as it was before the deposit");

            foreach (string line in differences) report.Line("        " + line);
        }

        // ---- claim and status --------------------------------------------------------------------------

        private static void Claim(TestReport report)
        {
            Inventory inventory = Player.m_localPlayer.GetInventory();
            Dictionary<string, int> before = Signature(inventory);

            report.Line($"claim: escrow is holding {TradeEscrow.Count} deposit(s) before the ask.");

            TradeRpc.ClaimPending();

            List<string> arrived = Diff(before, Signature(inventory));

            if (arrived.Count == 0)
            {
                report.Line("  nothing arrived. Either escrow held nothing for you, or your ledger says you " +
                            "have already been paid for what it holds.");
            }
            else
            {
                foreach (string line in arrived) report.Line("        " + line);
            }

            report.Line($"  escrow is holding {TradeEscrow.Count} deposit(s) now.");
        }

        private static void Status(TestReport report)
        {
            long me = ZNet.instance != null ? ZNet.GetUID() : 0L;

            report.Line($"you are {me:x}; the harness's synthetic partner is {PartnerUid:x} ({PartnerName}).");
            report.Line($"escrow  : {TradeEscrow.FilePath}");

            List<TradeEscrow.Deposit> deposits = TradeEscrow.ForTesting.All();

            if (deposits.Count == 0)
            {
                report.Line("          holding nothing.");
            }

            foreach (TradeEscrow.Deposit deposit in deposits)
            {
                report.Line($"          {TradeEscrow.IdOf(deposit)}");
                report.Line($"            from {TradeEscrow.PartyOf(deposit):x} ({TradeEscrow.NameOf(deposit)}) " +
                            $"to {TradeEscrow.ForTesting.PartnerOf(deposit):x}" +
                            (TradeEscrow.IsRefund(deposit) ? "  [refund, on its way home]" : string.Empty));
                report.Line($"            {TradeEscrow.ForTesting.ItemCountOf(deposit)} item(s), " +
                            $"{(TradeEscrow.ForTesting.IsSent(deposit) ? "sent" : "not sent")}, " +
                            $"{(TradeEscrow.ForTesting.IsCollected(deposit) ? "acknowledged" : "NOT acknowledged")}, " +
                            $"age {TradeEscrow.ForTesting.AgeSeconds(deposit):F0}s");

                List<TradeItem> items = TradeEscrow.ItemsOf(deposit);
                if (items == null) continue;

                foreach (TradeItem item in items) report.Line("              " + item.DisplayName());
            }

            report.Line($"ledger  : {TradeInbox.FilePath}");
            report.Line($"          {CountLedgerEntries()} delivery(ies) remembered on disk.");
        }

        // ---- picking what to trade ---------------------------------------------------------------------

        // Equipped items are skipped: removing one from the inventory without unequipping it leaves the
        // player wearing something that is no longer there, which is a real thing worth knowing about but
        // is NOT what this harness is measuring - it would just show up as noise on every run.
        //
        // Non-stackables are preferred, and that is not fussiness. Vanilla's Inventory.AddItem merges a
        // stackable into any existing stack of the same name/quality/world level by incrementing its count
        // (decompile 56841), which discards the arriving item's own durability and custom data for the
        // merged units. That is vanilla's behaviour on every pickup, not something trading does - so
        // trading gear rather than wood keeps the report about the wire instead of about AddItem.
        private static List<ItemDrop.ItemData> Pick(Inventory inventory, int count, out string note)
        {
            note = string.Empty;

            var gear = new List<ItemDrop.ItemData>();
            var stackable = new List<ItemDrop.ItemData>();

            foreach (ItemDrop.ItemData item in new List<ItemDrop.ItemData>(inventory.GetAllItems()))
            {
                if (item?.m_shared == null || item.m_dropPrefab == null) continue;
                if (item.m_equipped) continue;

                if (item.m_shared.m_maxStackSize <= 1) gear.Add(item);
                else stackable.Add(item);
            }

            var picked = new List<ItemDrop.ItemData>();

            foreach (ItemDrop.ItemData item in gear)
            {
                if (picked.Count >= count) break;
                picked.Add(item);
            }

            if (picked.Count < count && stackable.Count > 0)
            {
                foreach (ItemDrop.ItemData item in stackable)
                {
                    if (picked.Count >= count) break;
                    picked.Add(item);
                }

                note = "using stackable items - if one of them merges into a stack you already hold, vanilla's " +
                       "AddItem keeps the stack it merged INTO, and a difference below may be that rather than " +
                       "the trade. Carry a few pieces of gear to test cleanly.";
            }

            return picked;
        }

        // A last-resort safety net for the TESTER'S OWN GEAR, and not part of what is being measured.
        //
        // Between the removal and escrow accepting the deposit there is a window in which the items exist
        // only in a local list. RPC_Deposit's refusal path closes it by echoing the payload straight back,
        // and that echo is all-or-nothing - so if the deposit did not land AND the items are not back, they
        // are nowhere, and this puts them back.
        //
        // It reports the failure FIRST and the recovery second, and says which happened. A harness that
        // silently repaired the thing it was measuring would be worse than no harness at all.
        private static void RestoreIfMissing(TestReport report, Inventory inventory, Dictionary<string, int> before,
            List<TradeItem> payload)
        {
            bool missing = false;

            foreach (string line in Diff(before, Signature(inventory)))
            {
                if (line.StartsWith("LOST", StringComparison.Ordinal)) missing = true;
            }

            if (!missing)
            {
                report.Line("  your items are back in your inventory - the refused deposit was echoed straight back.");
                return;
            }

            int restored = 0;

            foreach (TradeItem item in payload)
            {
                ItemDrop.ItemData rebuilt = item.Rebuild();
                if (rebuilt == null) continue;
                if (inventory.AddItem(rebuilt)) restored++;
            }

            report.Line($"  the harness has put {restored} of {payload.Count} item(s) back into your inventory by " +
                        $"hand. Check them over before trading anything for real.");
        }

        // ---- the oracle --------------------------------------------------------------------------------

        // The whole inventory as a multiset: every field that describes an item folded into one key, mapped
        // to the total number of units carried under it. Slot positions and stack splits deliberately do not
        // appear - AddItem is free to put things back wherever it likes and to merge stacks, and neither is
        // a change to what the player owns. Anything else changing IS.
        private static Dictionary<string, int> Signature(Inventory inventory)
        {
            var map = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (ItemDrop.ItemData item in inventory.GetAllItems())
            {
                if (item?.m_shared == null) continue;

                string key = KeyOf(item);
                int already;
                map.TryGetValue(key, out already);
                map[key] = already + Mathf.Max(1, item.m_stack);
            }

            return map;
        }

        private static List<string> Diff(Dictionary<string, int> before, Dictionary<string, int> after)
        {
            var differences = new List<string>();

            foreach (KeyValuePair<string, int> pair in before)
            {
                int now;
                after.TryGetValue(pair.Key, out now);

                if (now == pair.Value) continue;

                differences.Add(now < pair.Value
                    ? $"LOST {pair.Value - now} of  {pair.Key}"
                    : $"GAINED {now - pair.Value} of  {pair.Key}");
            }

            foreach (KeyValuePair<string, int> pair in after)
            {
                if (before.ContainsKey(pair.Key)) continue;
                differences.Add($"APPEARED {pair.Value} of  {pair.Key}");
            }

            return differences;
        }

        // Every field TradeItem carries, in the order it carries them, so a difference reads as a diff of
        // the payload rather than as a riddle.
        private static string KeyOf(ItemDrop.ItemData item)
        {
            return Key(item.m_dropPrefab != null ? item.m_dropPrefab.name : "(no prefab)",
                item.m_quality, item.m_variant, item.m_durability, item.m_crafterID,
                item.m_crafterName, item.m_worldLevel, item.m_pickedUp, item.m_customData);
        }

        private static string KeyOf(TradeItem item)
        {
            return Key(item.PrefabName, item.Quality, item.Variant, item.Durability, item.CrafterID,
                item.CrafterName, item.WorldLevel, item.PickedUp, item.CustomData) + $" x{item.Stack}";
        }

        private static string Key(string prefab, int quality, int variant, float durability, long crafterId,
            string crafterName, int worldLevel, bool pickedUp, Dictionary<string, string> custom)
        {
            var sb = new StringBuilder();

            // "R" round-trips a float exactly. The value crosses the wire as raw bytes, so an exact
            // comparison is the right one and cannot produce a false failure.
            sb.Append(prefab)
              .Append(" q").Append(quality)
              .Append(" v").Append(variant)
              .Append(" d").Append(durability.ToString("R", CultureInfo.InvariantCulture))
              .Append(" by").Append(crafterId).Append(':').Append(crafterName ?? string.Empty)
              .Append(" w").Append(worldLevel)
              .Append(pickedUp ? " picked" : string.Empty);

            if (custom == null || custom.Count == 0) return sb.ToString();

            // Sorted, because a dictionary's order is not part of what it means and two identical items must
            // not produce two different keys.
            var keys = new List<string>(custom.Keys);
            keys.Sort(StringComparer.Ordinal);

            sb.Append(" {");
            foreach (string key in keys) sb.Append(key).Append('=').Append(custom[key]).Append(';');
            sb.Append('}');

            return sb.ToString();
        }

        private static void CompareFields(ItemDrop.ItemData original, ItemDrop.ItemData rebuilt, List<string> problems)
        {
            string sentPrefab = original.m_dropPrefab != null ? original.m_dropPrefab.name : string.Empty;
            string gotPrefab = rebuilt.m_dropPrefab != null ? rebuilt.m_dropPrefab.name : string.Empty;

            if (sentPrefab != gotPrefab) problems.Add($"prefab: {sentPrefab} -> {gotPrefab}");
            if (original.m_stack != rebuilt.m_stack) problems.Add($"stack: {original.m_stack} -> {rebuilt.m_stack}");
            if (original.m_quality != rebuilt.m_quality) problems.Add($"quality: {original.m_quality} -> {rebuilt.m_quality}");
            if (original.m_durability != rebuilt.m_durability) problems.Add($"durability: {original.m_durability:R} -> {rebuilt.m_durability:R}");
            if (original.m_crafterID != rebuilt.m_crafterID) problems.Add($"crafter id: {original.m_crafterID} -> {rebuilt.m_crafterID}");
            if ((original.m_crafterName ?? string.Empty) != (rebuilt.m_crafterName ?? string.Empty))
                problems.Add($"crafter name: \"{original.m_crafterName}\" -> \"{rebuilt.m_crafterName}\"");
            if (original.m_worldLevel != rebuilt.m_worldLevel) problems.Add($"world level: {original.m_worldLevel} -> {rebuilt.m_worldLevel}");
            if (original.m_pickedUp != rebuilt.m_pickedUp) problems.Add($"picked up: {original.m_pickedUp} -> {rebuilt.m_pickedUp}");

            if (original.m_variant != rebuilt.m_variant)
            {
                // Rebuild clamps the variant to the prefab's icon count on purpose, so this one is reported
                // with its likely cause attached rather than as a bare mismatch.
                int icons = rebuilt.m_shared?.m_icons?.Length ?? 0;
                problems.Add($"variant: {original.m_variant} -> {rebuilt.m_variant} " +
                             $"(Rebuild clamps to the prefab's {icons} icon(s) - a difference here means this " +
                             $"item's variant is outside that range and would change appearance on arrival)");
            }

            CompareCustomData(original.m_customData, rebuilt.m_customData, problems);
        }

        // The field an ad-hoc payload always forgets, and the one every other mod hangs its per-item state
        // on. Compared both ways: a key that arrived and should not have is as wrong as one that vanished.
        private static void CompareCustomData(Dictionary<string, string> sent, Dictionary<string, string> got, List<string> problems)
        {
            if (sent == null || sent.Count == 0)
            {
                if (got != null && got.Count > 0) problems.Add($"custom data: nothing sent, {got.Count} key(s) arrived");
                return;
            }

            if (got == null)
            {
                problems.Add($"custom data: {sent.Count} key(s) sent, the dictionary itself is missing");
                return;
            }

            foreach (KeyValuePair<string, string> pair in sent)
            {
                string value;
                if (!got.TryGetValue(pair.Key, out value))
                {
                    problems.Add($"custom data: \"{pair.Key}\" was LOST - another mod's per-item state would be destroyed by a trade");
                    continue;
                }

                if (value != pair.Value) problems.Add($"custom data: \"{pair.Key}\" changed, \"{pair.Value}\" -> \"{value}\"");
            }

            foreach (KeyValuePair<string, string> pair in got)
            {
                if (!sent.ContainsKey(pair.Key)) problems.Add($"custom data: \"{pair.Key}\" appeared from nowhere");
            }
        }

        // ---- reading what actually reached the disk -----------------------------------------------------
        //
        // Both files are checked on DISK rather than in memory, because surviving the process dying is the
        // entire reason either of them exists. An in-memory assertion would pass on a build whose Save()
        // silently threw.

        private static bool FileMentions(string path, string needle)
        {
            try
            {
                return File.Exists(path) && !string.IsNullOrEmpty(needle) && File.ReadAllText(path).Contains(needle);
            }
            catch (Exception ex)
            {
                Log.LogWarning($"could not read {path}: {ex.Message}");
                return false;
            }
        }

        private static bool EscrowFileIsEmpty()
        {
            try
            {
                if (!File.Exists(TradeEscrow.FilePath)) return true;

                // Deliberately a text test rather than a deserialise: it answers "is there a record in the
                // file" without depending on the very serialiser under test agreeing that there is not.
                string json = File.ReadAllText(TradeEscrow.FilePath);
                int deposits = json.IndexOf("\"deposits\"", StringComparison.OrdinalIgnoreCase);

                return deposits < 0 || json.IndexOf("\"id\"", deposits, StringComparison.OrdinalIgnoreCase) < 0;
            }
            catch (Exception ex)
            {
                Log.LogWarning($"could not read {TradeEscrow.FilePath}: {ex.Message}");
                return false;
            }
        }

        // Parsed with the same library that wrote it rather than counted by looking for quotes, so the
        // number is the number and not an estimate that a formatting change would quietly break.
        private static int CountLedgerEntries()
        {
            try
            {
                if (!File.Exists(TradeInbox.FilePath)) return 0;

                var applied = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(TradeInbox.FilePath))["applied"]
                    as Newtonsoft.Json.Linq.JArray;

                return applied?.Count ?? 0;
            }
            catch (Exception ex)
            {
                Log.LogWarning($"could not read {TradeInbox.FilePath}: {ex.Message}");
                return -1;
            }
        }

        private static string Describe(ItemDrop.ItemData item)
        {
            string name = item.m_shared != null && Localization.instance != null
                ? Localization.instance.Localize(item.m_shared.m_name)
                : (item.m_dropPrefab != null ? item.m_dropPrefab.name : "?");

            string quality = item.m_quality > 1 ? $" *{item.m_quality}" : string.Empty;
            string stack = item.m_stack > 1 ? $" x{item.m_stack}" : string.Empty;

            return name + quality + stack;
        }

    }
}
