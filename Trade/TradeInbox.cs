using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;
using Newtonsoft.Json;

namespace BarrkUI.Trading
{
    // "Have I already been paid for this?" - the client's own record of every delivery it has applied.
    //
    // WHY THIS HAS TO EXIST. Escrow only lets go of goods when the receiving client acknowledges them, and
    // it redelivers anything unacknowledged on the next claim. That is deliberately AT-LEAST-ONCE: given a
    // choice between "might arrive twice" and "might never arrive", a trade system has to pick the first,
    // because a duplicate is an economy problem and a loss is somebody's evening.
    //
    // But at-least-once without a receiver-side ledger means the duplicate actually happens. Three ordinary
    // events produce one:
    //
    //   - the acknowledgement packet is lost while the connection is dying;
    //   - the server is killed between receiving the acknowledgement and writing trades.json;
    //   - the client is killed after the items land but before the acknowledgement goes out.
    //
    // In every one of those the goods are in an inventory AND the escrow record is still open, so the next
    // claim pays out again. This file is what turns the second payment into a no-op: the delivery is
    // recognised by its id, the items are not added, and the acknowledgement is simply re-sent so escrow
    // finally closes.
    //
    // WHY IT IS A FILE AND NOT A FIELD. The whole point is to survive the process dying, which is the event
    // that creates the problem in the first place.
    //
    // WHY THIS MATTERS MORE THAN IT LOOKS. The obvious answer to a duplicate is "restore a backup", and on
    // a server running ServerCharacters - which most do - the character lives on the server and rolling one
    // back means an admin, a downtime window and every other player's progress since. A dupe that cannot be
    // cheaply undone has to be prevented rather than corrected.
    //
    // WHAT IS STILL NOT AIRTIGHT, stated plainly: adding items to an inventory and recording that you did
    // are two operations and cannot be made one. If the process dies between AddItem returning and this
    // file being written, the next claim still duplicates. That window is a few milliseconds of file write
    // inside a single call stack, and it no longer includes any of the three realistic cases above - a lost
    // packet, a server restart, or a player who logs off normally minutes later are all now covered.
    internal static class TradeInbox
    {
        // Ids are small and deliveries are rare, but this file is never allowed to grow without bound - it
        // is loaded on every world entry. The oldest entries are dropped first; an escrow record old enough
        // to fall off the end of 500 deliveries has long since been acknowledged and deleted.
        private const int MaxRemembered = 500;

        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.TradeInbox");

        [Serializable]
        private sealed class InboxFile
        {
            [JsonProperty("version")] public int Version = 1;

            // A list rather than a set, because the ORDER is what makes pruning possible - and because a
            // player who opens this file should be able to read their trade history in it.
            [JsonProperty("applied")] public List<string> Applied = new List<string>();
        }

        private static readonly List<string> _applied = new List<string>();
        private static readonly HashSet<string> _index = new HashSet<string>(StringComparer.Ordinal);
        private static bool _loaded;

        // Per CLIENT, not per world: a delivery id is unique across servers by construction (see
        // TradeEscrow.Deposit.Id), so one ledger covers every world this installation plays on. That also
        // means it keeps working when a player rejoins a server after playing elsewhere in between.
        public static string FilePath => ModPaths.InConfigDir("trade-inbox.json");

        public static bool AlreadyApplied(string deliveryId)
        {
            if (string.IsNullOrEmpty(deliveryId)) return false;

            EnsureLoaded();
            return _index.Contains(deliveryId);
        }

        // Written to disk IMMEDIATELY, synchronously, before the caller acknowledges anything. A deferred or
        // batched write would reopen exactly the window this class exists to close.
        public static void MarkApplied(string deliveryId)
        {
            if (string.IsNullOrEmpty(deliveryId)) return;

            EnsureLoaded();

            if (!_index.Add(deliveryId)) return;

            _applied.Add(deliveryId);

            while (_applied.Count > MaxRemembered)
            {
                _index.Remove(_applied[0]);
                _applied.RemoveAt(0);
            }

            Save();
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            try
            {
                if (!File.Exists(FilePath)) return;

                InboxFile file = JsonConvert.DeserializeObject<InboxFile>(File.ReadAllText(FilePath));
                if (file?.Applied == null) return;

                foreach (string id in file.Applied)
                {
                    if (string.IsNullOrEmpty(id) || !_index.Add(id)) continue;
                    _applied.Add(id);
                }

                Diagnostics.Trace(() => $"trade inbox: {_applied.Count} past delivery(ies) remembered.");
            }
            catch (Exception ex)
            {
                // UNLOADED rather than empty. An empty ledger silently answers "no, you have not been paid"
                // to every question, which would turn a corrupt file into the duplication bug this exists to
                // prevent. Left as not-loaded so the next attempt retries, and left on disk untouched.
                _loaded = false;

                Diagnostics.Health("Trade inbox", false,
                    $"trade-inbox.json could not be read. Until it can, a redelivered trade could be applied twice - " +
                    $"the file has been left untouched. Reason: {ex.Message}");
                Log.LogError(ex.ToString());
            }
        }

        private static void Save()
        {
            try
            {
                var file = new InboxFile();
                file.Applied.AddRange(_applied);

                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(file, Formatting.Indented));
            }
            catch (Exception ex)
            {
                // Loud, because the consequence is silent and arrives later: without this record a
                // redelivery of the same trade will be applied a second time.
                Log.LogError($"COULD NOT WRITE {FilePath}. If this trade is redelivered it may be applied twice. Reason: {ex}");
            }
        }
    }
}
