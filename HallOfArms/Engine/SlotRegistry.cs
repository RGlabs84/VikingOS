using System;
using System.Collections.Generic;

namespace BarrkUI.HallOfArms
{
    internal sealed class SlotDef
    {
        public string Key;          // stable id, saved in the player's slot layout; never renamed once released
        // The slot's stable ENGLISH name: an identifier since 9L (0.11.4), never what a player reads. It names the socket's GameObject
        // ("Socket Helm", which the in-game test driver and the layout engine's saved F10 positions find it by), it is what VikingSlots
        // reports as "label", and it is what the log says. A player reads DisplayLabel.
        public string Label;
        // The 9L key of the slot's name in VikingOS's own dictionary ("vos_hall_slot_helm"), with the $1.. words it takes (the number of
        // "Arrows 2"). Null for a slot another mod registers through VikingSlots: its Label is that mod's own text, shown as given.
        public string LabelKey;
        public object[] LabelWords;
        // What the player reads: the slot's name in their language, or Label when the slot has no key.
        public string DisplayLabel => !string.IsNullOrEmpty(LabelKey) ? VosText.L(LabelKey, LabelWords) : Label;
        public string Rune;         // the Elder Futhark rune cut into the socket
        public Anatomy Anatomy;
        public SlotKind Kind;
        public string Owner;        // null for VikingOS's own slots; otherwise the adapter or the mod that registered it
        // This used to default to -1 for "no preference", but a negative number means "counted from the end", so every slot with no preference
        // (every slot a mod registers through VikingSlots) asked for the LAST cell, quick1's, and won it by sorting ahead of the quick slots.
        public const int NoPreference = int.MinValue;
        public int PreferredCell = NoPreference;   // 0 or more: that cell; -1, -2, -3: counted from the end (the quick slots); NoPreference: the first free general cell

        // The cell to hand SlotCells.Assign for a map of `cellCount` cells: -1 for "no preference" (Assign then takes the first free
        // general cell, as it does for a preference that is taken or out of range). The one place this is worked out.
        public int PreferredCellFor(int cellCount)
        {
            if (PreferredCell == NoPreference) return -1;
            return PreferredCell < 0 ? cellCount + PreferredCell : PreferredCell;
        }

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
            AddBuiltIn("helm", "Helm", "vos_hall_slot_helm", "ᚺ", Anatomy.Head, 0, ItemDrop.ItemData.ItemType.Helmet);
            AddBuiltIn("chest", "Chest", "vos_hall_slot_chest", "ᛒ", Anatomy.Chest, 1, ItemDrop.ItemData.ItemType.Chest);
            AddBuiltIn("legs", "Legs", "vos_hall_slot_legs", "ᛚ", Anatomy.Legs, 2, ItemDrop.ItemData.ItemType.Legs);
            AddBuiltIn("cape", "Cape", "vos_hall_slot_cape", "ᚲ", Anatomy.Back, 3, ItemDrop.ItemData.ItemType.Shoulder);
            AddBuiltIn("utility", "Utility", "vos_hall_slot_utility", "ᛗ", Anatomy.Belt, 4, ItemDrop.ItemData.ItemType.Utility);
            AddBuiltIn("trinket", "Trinket", "vos_hall_slot_trinket", "ᛃ", Anatomy.Trinket, 5, ItemDrop.ItemData.ItemType.Trinket);

            for (int i = 0; i < SlotCells.QuickCount; i++)
            {
                Register(new SlotDef
                {
                    Key = "quick" + (i + 1),
                    Label = "Quick " + (i + 1),
                    LabelKey = "vos_hall_slot_quick",
                    LabelWords = new object[] { i + 1 },
                    Anatomy = Anatomy.Pouch,
                    Kind = SlotKind.Quick,
                    PreferredCell = -(i + 1),   // counted from the end: ArmsEngine turns it into a real cell for the row width
                    Accepts = _ => true
                });
            }
        }

        private static void AddBuiltIn(string key, string label, string labelKey, string rune, Anatomy anatomy, int cell, ItemDrop.ItemData.ItemType type)
        {
            Register(new SlotDef
            {
                Key = key,
                Label = label,
                LabelKey = labelKey,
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
            _slots.Sort(ByPriority);
            Revision++;
        }

        private static int ByPriority(SlotDef a, SlotDef b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : string.CompareOrdinal(a.Key, b.Key);

        // The registry's order with one more slot slipped in, WITHOUT registering it: the self-test uses this to see where a slot
        // would land, so the player's registry (and the Revision the engine watches) is never touched.
        public static List<SlotDef> OrderedWith(SlotDef extra)
        {
            var list = new List<SlotDef>(_slots);
            if (extra != null)
            {
                list.RemoveAll(s => s.Key == extra.Key);
                list.Add(extra);
            }
            list.Sort(ByPriority);
            return list;
        }

        // Gives every slot in the list a cell: the slots that name a cell first (in the list's order), then the ones with no
        // preference. In one pass a no-preference slot that sorts early (a mod's slot, priority 20) took the first free cell, which is
        // cell 0, the helm's, before the helm was asked (found by the client autotest, 2026-12-06). Saved cells still win inside
        // SlotCells.Assign. onNoRoom is told each slot that got no cell.
        public static void AssignAll(SlotCells cells, IEnumerable<SlotDef> slots, Action<SlotDef> onNoRoom = null)
        {
            var list = new List<SlotDef>(slots);
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (SlotDef def in list)
                {
                    if ((def.PreferredCell == SlotDef.NoPreference) != (pass == 1)) continue;
                    if (cells.Assign(def.Key, def.PreferredCellFor(cells.Count)) < 0) onNoRoom?.Invoke(def);
                }
            }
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
