using UnityEngine;

namespace BarrkUI.HallOfArms
{
    // The arrow slots: up to four cells that hold ammunition (arrows, bolts, whatever the game types as Ammo or AmmoNonEquipable), so
    // it stays out of the bag. How many there are is the setting "10 - Hall of Arms / Arrow Slots" (0 to 4, 2 unless changed).
    //
    // They are holders: nothing is worn by being there, and the bow does not care where its arrows sit.
    //   - Shooting: vanilla finds ammunition by walking the whole inventory (Inventory.GetAmmoItem), and a slot cell is a cell of the
    //     player's own inventory, so arrows in a slot are shot like any others. With no ammunition chosen, vanilla takes the stack
    //     nearest the top-left of the grid, and the bag comes before the slot rows, so a postfix on GetAmmoItem (ArmsPatches) puts the
    //     slots first: the bow takes from Arrows 1, then Arrows 2, and so on, and only then from the bag.
    //   - Choosing: right-click a stack and vanilla makes it the ammunition in use (Humanoid.EquipItem sets m_ammoItem). It stays in
    //     its slot: the keeper never moves what is in a holder for being equipped, and an arrow has no gear slot to be sent to.
    //   - Picking up: more of a kind that is already in a slot tops that stack up (vanilla's AddItem fills stacks first, wherever
    //     they are). A new stack goes to the bag, as everything picked up does.
    //
    // All four slots are always registered and keep their cells; the setting only says how many are available. Lowering it while
    // arrows sit in a slot that goes away works the way turning off the Wishbone and Demister slots does: the keeper moves the stack
    // to the bag (or leaves it where it is while the bag is full, still in the inventory and still shot from), and raising the
    // setting again brings the same slot back at the same cell.
    internal static class ArrowSlots
    {
        public const int Max = 4;
        public const int DefaultCount = 2;

        // The self-test's stand-in for the setting, so it can try every count without touching the player's config. Null outside it.
        internal static int? TestCount;

        static ArrowSlots()
        {
            for (int i = 0; i < Max; i++)
            {
                int index = i;
                SlotRegistry.Register(new SlotDef
                {
                    Key = KeyOf(i),                 // arrows1 .. arrows4: saved with the character, never renamed
                    Label = "Arrows " + (i + 1),    // told apart like the quick slots: the panel names each socket by its label
                    LabelKey = "vos_hall_slot_arrows",   // what a player reads (9L): "Arrows $1"
                    LabelWords = new object[] { i + 1 },
                    Rune = "ᚦ",                     // Thurisaz, the thorn: the sharp point
                    Anatomy = Anatomy.Quiver,
                    Kind = SlotKind.Holder,
                    PreferredCell = 12 + i,         // the cells after the built-in and adapter slots (0-11); taken ones fall to the first free
                    Priority = 60,
                    Accepts = IsAmmo,
                    Available = () => index < Count
                });
            }
        }

        // Touching the class registers the four slots. Called from ArmsEngine.Apply, VikingSlots.RegisterSlot and the self-test.
        public static void EnsureRegistered() { }

        // Made once per index (0.13.0, D3.6: a new string on every call; GetAmmoItem's postfix asks for each slot every time).
        private static readonly string[] _keys = new string[Max];
        public static string KeyOf(int index) => index >= 0 && index < Max ? (_keys[index] ?? (_keys[index] = "arrows" + (index + 1))) : "arrows" + (index + 1);

        // How many arrow slots exist right now.
        public static int Count
        {
            get
            {
                if (TestCount.HasValue) return Mathf.Clamp(TestCount.Value, 0, Max);
                var setting = Configuration.ConfigManager.hallOfArmsArrowSlots;
                return Mathf.Clamp(setting != null ? setting.Value : DefaultCount, 0, Max);
            }
        }

        public static bool IsAmmo(ItemDrop.ItemData item) =>
            item != null && item.m_shared != null
            && (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Ammo || item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.AmmoNonEquipable);
    }
}
