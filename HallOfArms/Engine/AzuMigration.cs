using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BarrkUI.HallOfArms
{
    // A character that wore its gear under AzuExtendedPlayerInventory comes to Hall of Arms with that gear sitting in AzuEPI's rows after
    // the bag. The first time Hall of Arms sees such a character, this moves each of those items to its place: worn gear to its slot,
    // quick-slot items to the same quick slot, anything else to the bag. It reads only the player's own save (AzuLayoutText); every move
    // is within the same inventory (the item object is kept), nothing is created, and nothing is dropped.
    internal static class AzuMigration
    {
        internal const string AzuKey = "AzuEPI.SlotLayout";
        internal const string DoneKey = "VikingOS.FromAzuEPI";

        // Moves the items and reports each move through `say`. Returns how many items it placed.
        public static int Migrate(Inventory inv, ArmsEngine.Box box, string azuText, Action<string> say)
        {
            if (!AzuLayoutText.TryParse(azuText, out AzuLayoutText azu)) return 0;
            int width = inv.GetWidth();

            // Lift every item in AzuEPI's rows (and any bag item that would sit inside our rows, if our bag is the smaller one) off the
            // grid first, so every target cell is free to be judged.
            var lifted = new List<(ItemDrop.ItemData item, string key, Vector2i was)>();
            foreach (ItemDrop.ItemData item in inv.GetAllItems().ToList())
            {
                Vector2i pos = item.m_gridPos;
                if (pos.y >= azu.BagRows)
                {
                    int index = (pos.y - azu.BagRows) * width + pos.x;
                    lifted.Add((item, azu.KeyAt(index), pos));
                }
                else if (pos.y >= box.BagRows)
                {
                    lifted.Add((item, null, pos));
                }
            }
            if (lifted.Count == 0) return 0;
            foreach (var l in lifted) l.item.m_gridPos = new Vector2i(-1, -1);

            int placed = 0;
            foreach (var (item, key, was) in lifted)
            {
                string name = Localization.instance != null ? Localization.instance.Localize(item.m_shared.m_name) : item.m_shared.m_name;
                if (TryTarget(inv, box, item, key, out Vector2i target, out string where))
                {
                    item.m_gridPos = target;
                    placed++;
                    say?.Invoke($"{name}: {where}");
                }
                else
                {
                    // Nowhere free at all: back where it was. It may now share a cell with another item; it is still in the inventory,
                    // and the keeper moves it as soon as there is room.
                    item.m_gridPos = was;
                    say?.Invoke($"{name}: no free cell anywhere, left where AzuEPI had it");
                }
            }
            inv.Changed();
            return placed;
        }

        private static bool TryTarget(Inventory inv, ArmsEngine.Box box, ItemDrop.ItemData item, string key, out Vector2i target, out string where)
        {
            // A quick-slot item goes to the same quick slot.
            int quick = AzuLayoutText.QuickIndex(key);
            if (quick >= 0 && quick < SlotCells.QuickCount && FreeSlotCell(inv, box, "quick" + (quick + 1), out target))
            {
                where = $"quick slot {quick + 1}";
                return true;
            }

            // Gear to its home slot; a holder item (a spellbook) to its holder.
            SlotDef home = SlotRegistry.HomeOf(item) ?? SlotRegistry.All.FirstOrDefault(d => d.Kind == SlotKind.Holder && SlotRegistry.CanHold(d, item));
            if (home != null && FreeSlotCell(inv, box, home.Key, out target))
            {
                where = home.Label;
                return true;
            }

            target = ArmsEngine.FindBagCell(inv, box, inv.TopFirst(item));
            if (target.x >= 0)
            {
                where = "the bag";
                return true;
            }

            // The bag is full: any empty cell of our rows. The keeper sends it to the bag when there is room.
            for (int cell = 0; cell < box.Cells.Count; cell++)
            {
                Vector2i pos = box.PosOf(cell);
                if (inv.GetItemAt(pos.x, pos.y) == null)
                {
                    target = pos;
                    where = "a spare Hall of Arms cell (the bag is full)";
                    return true;
                }
            }
            where = null;
            return false;
        }

        private static bool FreeSlotCell(Inventory inv, ArmsEngine.Box box, string slotKey, out Vector2i pos)
        {
            pos = new Vector2i(-1, -1);
            if (!box.Cells.TryGet(slotKey, out int cell)) return false;
            pos = box.PosOf(cell);
            return inv.GetItemAt(pos.x, pos.y) == null;
        }
    }
}
