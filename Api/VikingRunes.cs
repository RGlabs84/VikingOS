using System;
using System.Collections.Generic;

namespace BarrkUI
{
    // A rune stone of another mod's own on the Hall of Arms rune row (0.13.0). Found by reflection through VikingOS's plugin GUID
    // (wubarrk.VikingOS), never compiled against: primitives and System delegates only. ApiVersion 1; additive changes keep it.
    //
    //   bool ok = VikingRunes.RegisterRune("MyMod", "mymod.ledger", "Ledger", "Open my mod's ledger", "ᚠ", () => MyLedger.Toggle());
    //
    // The row has SlotMap.RuneRowSize (6) places: VikingOS's four, the quest mod's journal while its API offers one, and the rest free
    // (Capacity: 2 without the quest mod's journal, 1 with it). A registration past Capacity is refused, never squeezed in.
    // label and tip arrive already in the player's language (the caller's own words): VikingOS's 9L checker has nothing to check there.
    public static class VikingRunes
    {
        public const int ApiVersion = 1;

        // VikingOS's own stones on the row (Skills, Stats, Wardrobe, Loadouts).
        internal const int OwnStones = 4;

        internal sealed class Entry
        {
            public string Owner, Key, Label, Tip;
            public char Glyph;
            public Action OnClick;
            public bool Visible = true;
            public int Faults;
            public bool Off;
        }

        private static readonly List<Entry> _entries = new List<Entry>();

        // Bumped on every change, so the Hall of Arms rebuilds its row ONCE (never per frame, never per opening).
        internal static int Version { get; private set; }
        internal static IReadOnlyList<Entry> Entries => _entries;

        // Free places on the row right now.
        public static int Capacity =>
            Math.Max(0, HallOfArms.SlotMap.RuneRowSize - OwnStones - (Quests.QuestApiReader.JournalAvailable ? 1 : 0));

        public static bool RegisterRune(string owner, string key, string label, string tip, string rune, Action onClick)
        {
            try
            {
                if (!ValidKey(key)) throw new ArgumentException("the key must be 1-48 characters without ';' or '='");
                if (onClick == null) throw new ArgumentException("no onClick");
                owner = string.IsNullOrEmpty(owner) ? "another mod" : owner;

                Entry e = _entries.Find(x => x.Key == key);
                if (e != null && e.Owner != owner)
                {
                    Plugin.Log.LogWarning($"VikingRunes: '{key}' is {e.Owner}'s; {owner} cannot register it (refused).");
                    return false;
                }
                if (e == null && _entries.Count >= Capacity)
                {
                    Plugin.Log.LogWarning($"VikingRunes: the rune row has no free place for {owner}'s '{key}' (capacity {Capacity}; refused).");
                    return false;
                }
                if (e == null) { e = new Entry { Key = key, Owner = owner }; _entries.Add(e); }
                e.Label = string.IsNullOrEmpty(label) ? key : label;
                e.Tip = tip ?? "";
                e.Glyph = Glyph(rune, key);
                e.OnClick = onClick;
                e.Off = false;
                e.Faults = 0;
                Version++;
                Plugin.Log.LogInfo($"VikingRunes: {owner} registered '{key}'.");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"VikingRunes: RegisterRune('{key}') from {owner} refused: {ex.Message}");
                return false;
            }
        }

        public static bool SetRuneVisible(string key, bool visible)
        {
            Entry e = _entries.Find(x => x.Key == key);
            if (e == null) return false;
            if (e.Visible != visible) { e.Visible = visible; Version++; }
            return true;
        }

        public static bool UnregisterRune(string key)
        {
            int i = _entries.FindIndex(x => x.Key == key);
            if (i < 0) return false;
            _entries.RemoveAt(i);
            Version++;
            return true;
        }

        // The stone's button: the caller's callback in VikingOS's own try/catch. Three throws in a session switch the stone off.
        internal static void Click(Entry e)
        {
            if (e == null || e.Off) return;
            try { e.OnClick(); }
            catch (Exception ex)
            {
                e.Faults++;
                Plugin.Log.LogWarning($"VikingRunes: {e.Owner}'s '{e.Key}' threw on click ({e.Faults} of 3): {ex.Message}");
                if (e.Faults >= 3) { e.Off = true; Version++; Plugin.Log.LogWarning($"VikingRunes: '{e.Key}' switched off for this session after 3 faults."); }
            }
        }

        internal static bool ValidKey(string key) =>
            !string.IsNullOrEmpty(key) && key.Length <= 48 && key.IndexOf(';') < 0 && key.IndexOf('=') < 0;

        // The first character must be an Elder Futhark rune (U+16A0 to U+16F8, what VikingOS's rune art draws); anything else is ᛟ.
        private static char Glyph(string rune, string key)
        {
            if (!string.IsNullOrEmpty(rune) && rune[0] >= 'ᚠ' && rune[0] <= 'ᛸ') return rune[0];
            Plugin.Log.LogWarning($"VikingRunes: '{key}' gave no Elder Futhark rune (U+16A0..U+16F8); it is drawn as ᛟ.");
            return 'ᛟ';
        }
    }
}
