using System;
using System.Collections.Generic;

namespace BarrkUI.HallOfArms
{
    internal sealed class SlotDef
    {
        public string Key;          // stable id, saved in the player's slot layout; never renamed once released
        public string Label;        // what the player reads
        public string Rune;         // the Elder Futhark rune cut into the socket
        public Anatomy Anatomy;
        public SlotKind Kind;
        public string Owner;        // null for VikingOS's own slots; otherwise the adapter or the mod that registered it
        public int PreferredCell = -1;

        // Lower goes first when deciding an item's home slot. Slots for one mod's own items (rings, backpacks, quivers, a spellbook)
        // must win over the generic type slots, because those items often share a vanilla type (a ring is a Utility item).
        public int Priority = 100;

        public Func<ItemDrop.ItemData, bool> Accepts;

        // False while the slot should not exist (its mod is missing, or the mod's own setting turned its slot off). A slot that is
        // not available has no socket and is home to nothing; its cell keeps its owner (SlotCells) so the slot returns to the same place.
        public Func<bool> Available = () => true;

        public override string ToString() => Key;
    }

    // Every slot Hall of Arms knows. The built-in ones are here; the mod adapters and the VikingSlots API add theirs at runtime.
    internal static class SlotRegistry
    {
        private static readonly List<SlotDef> _slots = new List<SlotDef>();
        private static readonly Dictionary<string, SlotDef> _byKey = new Dictionary<string, SlotDef>(StringComparer.Ordinal);

        // Bumped on every change, so readers can cache "the slots I last saw".
        public static int Revision { get; private set; }

        public static IReadOnlyList<SlotDef> All => _slots;

        static SlotRegistry()
        {
            // The first row: vanilla's own equipment slots. Wishbone and Demister join in CP3; until then they are Utility items and
            // live in the Utility slot as in vanilla.
            AddBuiltIn("helm", "Helm", "ᚺ", Anatomy.Head, 0, ItemDrop.ItemData.ItemType.Helmet);
            AddBuiltIn("chest", "Chest", "ᛒ", Anatomy.Chest, 1, ItemDrop.ItemData.ItemType.Chest);
            AddBuiltIn("legs", "Legs", "ᛚ", Anatomy.Legs, 2, ItemDrop.ItemData.ItemType.Legs);
            AddBuiltIn("cape", "Cape", "ᚲ", Anatomy.Back, 3, ItemDrop.ItemData.ItemType.Shoulder);
            AddBuiltIn("utility", "Utility", "ᛗ", Anatomy.Belt, 4, ItemDrop.ItemData.ItemType.Utility);
            AddBuiltIn("trinket", "Trinket", "ᛃ", Anatomy.Trinket, 5, ItemDrop.ItemData.ItemType.Trinket);

            for (int i = 0; i < SlotCells.QuickCount; i++)
            {
                Register(new SlotDef
                {
                    Key = "quick" + (i + 1),
                    Label = "Quick " + (i + 1),
                    Anatomy = Anatomy.Pouch,
                    Kind = SlotKind.Quick,
                    PreferredCell = -(i + 1),   // counted from the end: ArmsEngine turns it into a real cell for the row width
                    Accepts = _ => true
                });
            }
        }

        private static void AddBuiltIn(string key, string label, string rune, Anatomy anatomy, int cell, ItemDrop.ItemData.ItemType type)
        {
            Register(new SlotDef
            {
                Key = key,
                Label = label,
                Rune = rune,
                Anatomy = anatomy,
                Kind = SlotKind.Gear,
                PreferredCell = cell,
                Priority = 1000,
                Accepts = item => item != null && item.m_shared != null && item.m_shared.m_itemType == type
            });
        }

        // Adds a slot, or replaces the one with the same key (an adapter re-binding after its mod reloaded).
        public static void Register(SlotDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.Key) || def.Accepts == null) throw new ArgumentException("A slot needs a key and an Accepts test.");
            if (def.Key.IndexOf(';') >= 0 || def.Key.IndexOf('=') >= 0) throw new ArgumentException("A slot key may not contain ';' or '='.");

            if (_byKey.TryGetValue(def.Key, out SlotDef old)) _slots.Remove(old);
            _byKey[def.Key] = def;
            _slots.Add(def);
            _slots.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : string.CompareOrdinal(a.Key, b.Key));
            Revision++;
        }

        public static SlotDef Get(string key) => key != null && _byKey.TryGetValue(key, out SlotDef def) ? def : null;

        public static bool IsAvailable(SlotDef def)
        {
            if (def == null) return false;
            try { return def.Available(); }
            catch { return false; }
        }

        // The one gear slot an item belongs in, or null (weapons, tools, food, materials: they live in the bag). Exactly one: the first
        // available gear slot, in priority order, that accepts it.
        public static SlotDef HomeOf(ItemDrop.ItemData item)
        {
            if (item == null) return null;
            foreach (SlotDef def in _slots)
            {
                if (def.Kind != SlotKind.Gear || !IsAvailable(def)) continue;
                bool ok;
                try { ok = def.Accepts(item); }
                catch { ok = false; }
                if (ok) return def;
            }
            return null;
        }

        // Whether this slot may hold this item. A gear slot holds only items whose home it is; a holder only what it accepts; a quick
        // slot anything.
        public static bool CanHold(SlotDef def, ItemDrop.ItemData item)
        {
            if (def == null || item == null || !IsAvailable(def)) return false;
            switch (def.Kind)
            {
                case SlotKind.Quick: return true;
                case SlotKind.Holder:
                    try { return def.Accepts(item); }
                    catch { return false; }
                default: return HomeOf(item) == def;
            }
        }
    }
}
