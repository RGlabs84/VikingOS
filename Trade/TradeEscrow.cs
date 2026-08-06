using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;
using Newtonsoft.Json;
using UnityEngine;

namespace BarrkUI.Trading
{
    // The server's half of a trade: it holds both sides' goods while the swap happens.
    //
    // WHY AN ESCROW AND NOT A DIRECT SWAP. Valheim has no server-authoritative inventory - a player's items
    // live in their own ZDO, owned by their client - so there is no shared copy for two clients to swap
    // against, and a genuinely atomic exchange is not available. The best a direct client-to-client swap can
    // do is "I remove mine, you remove yours, we send", and between those two steps sits a window in which
    // a disconnect, a crash or an alt-F4 destroys real gear. That window is not theoretical; it is the
    // normal way a trade ends when someone's connection drops.
    //
    // So the item is never in flight and never in nobody's hands. It goes:
    //
    //     client removes it  ->  server holds it  ->  other client receives it  ->  server lets go
    //
    // At every instant it exists in exactly one place, and the place it exists is a process that is not the
    // one that just crashed. A deposit that is never collected is refunded; a deposit that was collected but
    // never acknowledged is redelivered when its owner comes back.
    //
    // WHAT THIS COSTS: trade only works on a server running VikingOS. That is a real limitation and it is
    // the deliberate half of the trade-off - the alternative designs are all ones where somebody eventually
    // loses a Frostner.
    //
    // WRITTEN TO DISK ON EVERY CHANGE. An escrow that only lived in memory would turn a server restart into
    // exactly the item-loss event the whole design exists to prevent.
    internal static class TradeEscrow
    {
        // How long a lone deposit waits for its counterpart before it is handed back. Long enough to cover a
        // slow client finishing its own commit, short enough that a player who watched their partner
        // disconnect is not left staring at an empty inventory.
        private const double UnmatchedTimeoutSeconds = 90.0;

        // A MATCHED deposit has no timeout at all, deliberately. Once both sides have paid, what is held
        // here is somebody's property, and property does not expire because its owner has not logged in
        // lately. Tick only ever looks at UNMATCHED records.
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.TradeEscrow");

        // Internal rather than private: TryMatch and PendingFor hand these out to the RPC layer, which is
        // the only other code allowed to touch escrow at all.
        [Serializable]
        internal sealed class Deposit
        {
            // The delivery's durable name, minted once when the goods are taken in and carried on every
            // delivery of them. This is what makes a redelivery recognisable as a REPEAT rather than as a
            // second payment - see TradeInbox. It has to survive a server restart, so it is part of the
            // record rather than something generated per send.
            //
            // Three parts because two are not enough: the depositor, a counter that persists with the file,
            // and the creation time. The counter alone repeats after a restart if the file is lost; the
            // depositor alone repeats every trade; the ticks alone can collide within a session. Together
            // they are also unique ACROSS servers, which matters because the client's ledger is one file
            // covering every world it has ever played on.
            [JsonProperty("id")] public string Id = string.Empty;

            [JsonProperty("party")] public long Party;              // whose goods these are
            [JsonProperty("partner")] public long Partner;          // who they are going to
            [JsonProperty("partyName")] public string PartyName = string.Empty;
            [JsonProperty("items")] public List<TradeItem> Items = new List<TradeItem>();
            [JsonProperty("at")] public long DepositedAtUtcTicks;

            // Set once the PARTNER has confirmed the goods are in their inventory. Until then this record
            // is the only copy that exists anywhere, which is why it is written to disk before it is sent.
            [JsonProperty("collected")] public bool Collected;

            // Set when the payload has been handed to the partner but not yet acknowledged. Distinct from
            // Collected so a redelivery after a crash can tell "sent, outcome unknown" from "confirmed".
            [JsonProperty("sent")] public bool Sent;
        }

        [Serializable]
        private sealed class EscrowFile
        {
            [JsonProperty("version")] public int Version = 1;

            // Persisted so delivery ids keep climbing across restarts rather than starting again at one and
            // reissuing names that a client's ledger has already seen and would therefore refuse.
            [JsonProperty("sequence")] public long Sequence;

            [JsonProperty("deposits")] public List<Deposit> Deposits = new List<Deposit>();
        }

        private static long _sequence;

        // Keyed by depositor: a player can only be in one trade at a time, which the client enforces and
        // Accept re-checks here.
        private static readonly Dictionary<long, Deposit> _deposits = new Dictionary<long, Deposit>();
        private static bool _loaded;
        private static float _nextTick;

        public static string FilePath => ModPaths.InConfigDir("trades.json");

        public static int Count => _deposits.Count;

        // ---- taking goods in ---------------------------------------------------------------------------

        // Returns false when the deposit is refused, in which case the CALLER must refund immediately - the
        // client has already removed these items from its inventory by the time this is called, so a
        // refusal that does nothing is a deletion.
        public static bool Accept(long party, long partner, string partyName, List<TradeItem> items)
        {
            EnsureLoaded();

            if (party == 0L || partner == 0L || party == partner) return false;
            if (items == null) return false;

            // A second deposit from someone who already has one open means their client got into a state
            // this one cannot reason about. Refused rather than overwritten: overwriting would silently
            // destroy whatever the first deposit was holding.
            if (_deposits.ContainsKey(party))
            {
                Log.LogWarning($"trade: refused a second deposit from {party:x} - one is already open. The client will be refunded.");
                return false;
            }

            long now = DateTime.UtcNow.Ticks;

            _deposits[party] = new Deposit
            {
                Id = $"{party:x}-{++_sequence:x}-{now:x}",
                Party = party,
                Partner = partner,
                PartyName = partyName ?? string.Empty,
                Items = items,
                DepositedAtUtcTicks = now
            };

            // Written BEFORE anything is sent anywhere. If the process dies on the very next line, the goods
            // are on disk and recoverable; if it died before this, the client still holds them.
            Save();

            Log.LogInfo($"trade: holding {items.Count} item(s) from {partyName} ({party:x}) for {partner:x}.");
            return true;
        }

        // ---- handing goods out -------------------------------------------------------------------------

        // Both sides present and neither collected yet: this is the moment the swap actually happens. The
        // returned pair is what each partner should be sent; null means the trade is not ready.
        public static bool TryMatch(long party, out Deposit forParty, out Deposit forPartner)
        {
            forParty = null;
            forPartner = null;

            if (!_deposits.TryGetValue(party, out Deposit mine)) return false;
            if (!_deposits.TryGetValue(mine.Partner, out Deposit theirs)) return false;
            if (theirs.Partner != party) return false;             // they think they are trading with someone else

            forParty = theirs;      // what `party` receives
            forPartner = mine;      // what the partner receives
            return true;
        }

        // Everything currently held FOR this player - what a rejoining client asks for. Deliberately
        // includes payloads already marked Sent: "sent" only means it left here, not that it arrived, and a
        // client that crashed mid-delivery has to be able to ask again.
        public static List<Deposit> PendingFor(long party)
        {
            EnsureLoaded();

            var pending = new List<Deposit>();

            foreach (Deposit deposit in _deposits.Values)
            {
                if (deposit.Partner != party || deposit.Collected) continue;

                // Only deliverable once the OTHER side has actually paid. Without this check a player whose
                // partner never deposited could claim goods that were never matched.
                if (!_deposits.ContainsKey(deposit.Partner)) continue;

                pending.Add(deposit);
            }

            return pending;
        }

        public static void MarkSent(Deposit deposit)
        {
            if (deposit == null) return;

            deposit.Sent = true;
            Save();
        }

        // The partner has confirmed the goods are in their inventory. Only now is it safe to let go.
        public static void Collect(long party, long partner)
        {
            EnsureLoaded();

            // `party` is acknowledging what `partner` deposited, so it is the PARTNER's record that closes.
            if (!_deposits.TryGetValue(partner, out Deposit deposit)) return;
            if (deposit.Partner != party) return;

            deposit.Collected = true;

            // Both halves confirmed - the trade is over and neither record is holding anything.
            if (_deposits.TryGetValue(party, out Deposit mine) && mine.Collected && mine.Partner == partner)
            {
                _deposits.Remove(party);
                _deposits.Remove(partner);
                Log.LogInfo($"trade: completed between {party:x} and {partner:x}; escrow released.");
            }

            Save();
        }

        // ---- giving goods back -------------------------------------------------------------------------

        public static List<TradeItem> Withdraw(long party)
        {
            EnsureLoaded();

            if (!_deposits.TryGetValue(party, out Deposit deposit)) return null;

            _deposits.Remove(party);
            Save();

            return deposit.Items;
        }

        // ---- the sweep ---------------------------------------------------------------------------------

        // Run from Plugin.Update on the server. Cheap and infrequent: the only thing it can discover is a
        // deposit whose partner never turned up, which is a per-minute question, not a per-frame one.
        public static void Tick()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
            if (Time.unscaledTime < _nextTick) return;

            _nextTick = Time.unscaledTime + 5f;

            EnsureLoaded();
            if (_deposits.Count == 0) return;

            DateTime now = DateTime.UtcNow;
            List<long> refund = null;

            foreach (KeyValuePair<long, Deposit> pair in _deposits)
            {
                Deposit deposit = pair.Value;

                // Matched - the other side has paid, so this is somebody's property now and waits however
                // long it takes for them to come and get it.
                if (_deposits.ContainsKey(deposit.Partner)) continue;

                double waiting = (now - new DateTime(deposit.DepositedAtUtcTicks)).TotalSeconds;
                if (waiting < UnmatchedTimeoutSeconds) continue;

                (refund ?? (refund = new List<long>())).Add(pair.Key);
            }

            if (refund == null) return;

            foreach (long party in refund)
            {
                Deposit deposit = _deposits[party];

                // A refund is not PUSHED back at the player, it is re-addressed to them and left here.
                //
                // Pushing would mean an RPC whose delivery nobody confirms, aimed at a player who - in the
                // overwhelmingly common case, since a partner who never deposited usually means a
                // disconnect - is not there to receive it. That is precisely the shape of failure this
                // whole class exists to avoid. Turning it into a normal pending delivery instead means it
                // travels the SAME path as everything else here: the client claims it on its next world
                // entry, and escrow does not let go until the client acknowledges.
                //
                // Self-addressed: party and partner are the same player, which no live trade can produce,
                // so PendingFor's "is there a matching counter-deposit" test passes trivially and the
                // record is deliverable immediately.
                deposit.Partner = party;
                deposit.Sent = false;
                deposit.DepositedAtUtcTicks = DateTime.UtcNow.Ticks;

                Log.LogInfo($"trade: {deposit.PartyName} ({party:x}) waited {UnmatchedTimeoutSeconds:F0}s with no " +
                            $"counter-deposit. {deposit.Items.Count} item(s) are being returned - held here until they claim them.");
            }

            Save();
        }

        // True when the record is a refund on its way home rather than half of a live trade.
        public static bool IsRefund(Deposit deposit) => deposit != null && deposit.Party == deposit.Partner;

        // ---- disk --------------------------------------------------------------------------------------

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            try
            {
                if (!File.Exists(FilePath)) return;

                EscrowFile file = JsonConvert.DeserializeObject<EscrowFile>(File.ReadAllText(FilePath));
                if (file?.Deposits == null) return;

                _sequence = file.Sequence;

                foreach (Deposit deposit in file.Deposits)
                {
                    if (deposit == null || deposit.Party == 0L) continue;

                    // A record written by 0.8.0's first build has no id. Minted here rather than left blank,
                    // because an empty id would make every such delivery look like the same one to a
                    // client's ledger - the second would be refused as a duplicate of the first.
                    if (string.IsNullOrEmpty(deposit.Id))
                    {
                        deposit.Id = $"{deposit.Party:x}-legacy-{deposit.DepositedAtUtcTicks:x}";
                    }

                    if (_sequence < 1L) _sequence = 1L;

                    _deposits[deposit.Party] = deposit;
                }

                if (_deposits.Count > 0)
                {
                    Log.LogInfo($"trade: recovered {_deposits.Count} deposit(s) still in escrow from a previous session.");
                }
            }
            catch (Exception ex)
            {
                // Deliberately loud and deliberately non-destructive. Every record in this file is somebody's
                // property; if it cannot be read the file is LEFT ALONE so it can be recovered by hand,
                // rather than being overwritten by the first save of the new session.
                _loaded = false;
                Diagnostics.Health("Trade escrow", false,
                    $"trades.json could not be read, so items held in escrow are NOT recoverable this session and " +
                    $"the file has been left untouched for manual recovery. Reason: {ex.Message}");
                Log.LogError(ex.ToString());
            }
        }

        private static void Save()
        {
            try
            {
                var file = new EscrowFile { Sequence = _sequence };
                file.Deposits.AddRange(_deposits.Values);

                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(file, Formatting.Indented));
            }
            catch (Exception ex)
            {
                // There is no recovering from this in code - the goods are in memory and the disk has
                // refused them. Say so at error level so the admin sees it before a restart turns it into
                // a loss.
                Log.LogError($"trade: COULD NOT WRITE {FilePath}. Items currently in escrow will be LOST if this " +
                             $"server restarts before the trades complete. Reason: {ex}");
            }
        }

        // ---- read-only accessors for the RPC layer -----------------------------------------------------

        public static string IdOf(Deposit deposit) => deposit?.Id ?? string.Empty;
        public static List<TradeItem> ItemsOf(Deposit deposit) => deposit?.Items;
        public static string NameOf(Deposit deposit) => deposit?.PartyName ?? string.Empty;
        public static long PartyOf(Deposit deposit) => deposit?.Party ?? 0L;

        // ---- test hooks --------------------------------------------------------------------------------
        //
        // EVERYTHING IN HERE EXISTS FOR vikingos_tradetest AND NOTHING ELSE CALLS IT. Deliberately one named
        // nested class rather than a handful of loosened access modifiers, so "what is allowed to reach into
        // escrow's internals, and why" has a single answer and a single grep.
        //
        // None of it reimplements escrow. There are exactly three things a self-test cannot reach through
        // the ordinary path, and they are the three mutating hooks here:
        //
        //   - a record cannot be aged ninety seconds by a console command that waits ninety seconds;
        //   - the sweep is rate-limited to once per five seconds and a test has to be able to run it now;
        //   - the redelivery test needs the same edit the multiplayer sheet describes in words ("set that
        //     record's collected back to false"), which on a live server is a text editor and a restart.
        //
        // The read-only members exist so the harness can ASSERT on escrow's state rather than infer it from
        // what it hoped happened.
        internal static class ForTesting
        {
            public static Deposit Find(long party)
            {
                EnsureLoaded();
                return _deposits.TryGetValue(party, out Deposit deposit) ? deposit : null;
            }

            // A copy of the values, not the live dictionary: a caller iterating this must not be able to be
            // broken by an escrow change, and must not be able to change escrow by writing to what it got.
            public static List<Deposit> All()
            {
                EnsureLoaded();
                return new List<Deposit>(_deposits.Values);
            }

            public static bool IsCollected(Deposit deposit) => deposit != null && deposit.Collected;
            public static bool IsSent(Deposit deposit) => deposit != null && deposit.Sent;
            public static long PartnerOf(Deposit deposit) => deposit?.Partner ?? 0L;
            public static int ItemCountOf(Deposit deposit) => deposit?.Items?.Count ?? 0;

            public static double AgeSeconds(Deposit deposit)
            {
                return deposit == null ? 0.0 : (DateTime.UtcNow - new DateTime(deposit.DepositedAtUtcTicks)).TotalSeconds;
            }

            public static void Backdate(Deposit deposit, double seconds)
            {
                if (deposit == null) return;

                deposit.DepositedAtUtcTicks = DateTime.UtcNow.AddSeconds(-seconds).Ticks;
                Save();
            }

            // Reopens a delivery the receiver has already applied and acknowledged, so escrow offers it
            // again. Sent is cleared with it because the pair describes one thing - "this has not been
            // handed over yet" - and leaving a Sent-but-uncollected record would be a state a real restart
            // can produce but this test is not trying to produce.
            public static void Uncollect(Deposit deposit)
            {
                if (deposit == null) return;

                deposit.Collected = false;
                deposit.Sent = false;
                Save();
            }

            public static void ForceTick()
            {
                _nextTick = 0f;
                Tick();
            }

            public static double UnmatchedTimeout => UnmatchedTimeoutSeconds;
        }
    }
}
