using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // The game-side hooks for the Hall of Arms rows. Every patch does nothing unless ArmsEngine governs the inventory in question
    // (Hall of Arms on, AzuEPI absent, the local player's inventory or a self-test box), so with the engine off they are pass-throughs.
    // Client only (Plugin.UiPatchTypes): a dedicated server has no local player.
    internal static class ArmsPatches
    {
        // ---- the rows' height ----------------------------------------------------------------------------------------------------

        // At load, before vanilla re-equips the saved gear: give the inventory its rows, so the gear saved in them is inside the grid.
        [HarmonyPatch(typeof(Player), "EquipInventoryItems")]
        [HarmonyPrefix]
        private static void EquipInventoryItems_Prefix(Player __instance)
        {
            try
            {
                if (__instance == Player.m_localPlayer && ArmsEngine.Wanted) ArmsEngine.Apply(__instance);
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: could not add the slot rows at load (non-fatal). " + ex);
            }
        }

        // Vanilla's inventory upgrades set the bag's height. With Hall of Arms on, the rows follow the bag, so this replaces vanilla's
        // five lines with the same five plus the rows. It returns to vanilla (true) whenever Hall of Arms is not applied to this player.
        [HarmonyPatch(typeof(Player), nameof(Player.SetInventorySize))]
        [HarmonyPrefix]
        private static bool SetInventorySize_Prefix(Player __instance, int rows)
        {
            try
            {
                if (__instance != Player.m_localPlayer || !ArmsEngine.Wanted) return true;
                if (ArmsEngine.CurrentPlayer != __instance) ArmsEngine.Apply(__instance);
                if (ArmsEngine.CurrentPlayer != __instance) return true;

                rows = Mathf.Clamp(rows, 0, 9);
                ArmsEngine.ResizeBag(__instance, rows);
                __instance.AddUniqueKeyValue("invrows", rows.ToString());
                if (InventoryGui.instance != null) InventoryGui.instance.SetInventorySize(rows);
                __instance.DropInvalidItems();
                return false;
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: could not size the bag (vanilla sizing used instead). " + ex);
                return true;
            }
        }

        // Last line of defence before vanilla throws items on the ground for being outside the grid.
        //  - Hall of Arms on: make sure the rows are counted, and move anything past them into free bag cells.
        //  - Hall of Arms off, but this character used it (its layout key is there) and AzuEPI is not installed: rescue what was in the
        //    old rows into free bag cells too. What does not fit is dropped by vanilla, as it always would be.
        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.DropInvalidItems))]
        [HarmonyPrefix]
        private static void DropInvalidItems_Prefix(Humanoid __instance)
        {
            try
            {
                if (!(__instance is Player p) || p != Player.m_localPlayer) return;
                Inventory inv = p.GetInventory();

                if (ArmsEngine.Wanted && ArmsEngine.CurrentPlayer == p && ArmsEngine.PlayerBox != null)
                {
                    ArmsEngine.Box box = ArmsEngine.PlayerBox;
                    if (inv.GetHeight() < box.BagRows + SlotCells.Rows) inv.SetHeight(box.BagRows + SlotCells.Rows);
                    Rescue(inv, box.BagRows, box.BagRows + SlotCells.Rows);
                }
                else if (!ArmsEngine.AzuEpiInstalled && p.m_customData.ContainsKey(ArmsEngine.LayoutKey))
                {
                    Rescue(inv, inv.GetHeight(), inv.GetHeight());
                }
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: the rescue before DropInvalidItems failed (vanilla runs as usual). " + ex);
            }
        }

        // Items at or past `limit` move to free cells above `bagRows`, top first. Returns how many moved.
        private static int Rescue(Inventory inv, int bagRows, int limit)
        {
            int moved = 0, width = inv.GetWidth();
            foreach (ItemDrop.ItemData item in inv.GetAllItems().ToArray())
            {
                Vector2i pos = item.m_gridPos;
                if (pos.x >= 0 && pos.x < width && pos.y >= 0 && pos.y < limit) continue;
                Vector2i free = FreeCellAbove(inv, bagRows);
                if (free.x < 0) break;
                item.m_gridPos = free;
                moved++;
            }
            if (moved > 0)
            {
                inv.Changed();
                Log.LogInfo($"Hall of Arms: moved {moved} item(s) from outside the grid into the bag instead of letting them drop.");
            }
            return moved;
        }

        private static Vector2i FreeCellAbove(Inventory inv, int rows)
        {
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < inv.GetWidth(); x++)
                    if (inv.GetItemAt(x, y) == null) return new Vector2i(x, y);
            return new Vector2i(-1, -1);
        }

        // ---- nothing lands in the rows by accident --------------------------------------------------------------------------------

        // Picking up, crafting, buying: vanilla's search for an empty cell sees the bag only.
        [HarmonyPatch(typeof(Inventory), "FindEmptySlot")]
        [HarmonyPrefix]
        private static bool FindEmptySlot_Prefix(Inventory __instance, bool topFirst, ref Vector2i __result)
        {
            if (!ArmsEngine.Governs(__instance, out ArmsEngine.Box box)) return true;
            __result = ArmsEngine.FindBagCell(__instance, box, topFirst);
            return false;
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.HaveEmptySlot))]
        [HarmonyPostfix]
        private static void HaveEmptySlot_Postfix(Inventory __instance, ref bool __result)
        {
            if (ArmsEngine.Governs(__instance, out ArmsEngine.Box box)) __result = ArmsEngine.BagFreeCells(__instance, box) > 0;
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.GetEmptySlots))]
        [HarmonyPostfix]
        private static void GetEmptySlots_Postfix(Inventory __instance, ref int __result)
        {
            if (ArmsEngine.Governs(__instance, out ArmsEngine.Box box)) __result = ArmsEngine.BagFreeCells(__instance, box);
        }

        // "Is there room for this?" counts free stack space anywhere (a quick slot's stack takes more of the same, as vanilla's AddItem
        // would put it there) plus the bag's empty cells, never the rows' empty cells.
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.CanAddItem), new[] { typeof(ItemDrop.ItemData), typeof(int) })]
        [HarmonyPostfix]
        private static void CanAddItem_Postfix(Inventory __instance, ItemDrop.ItemData item, int stack, ref bool __result)
        {
            if (item == null || !ArmsEngine.Governs(__instance, out ArmsEngine.Box box)) return;
            if (stack <= 0) stack = item.m_stack;
            int room = __instance.FindFreeStackSpace(item.m_shared.m_name, item.m_worldLevel)
                       + ArmsEngine.BagFreeCells(__instance, box) * item.m_shared.m_maxStackSize;
            __result = room >= stack;
        }

        // MoveAll (take-all from a chest or a tombstone) first tries each item's own position. Into the rows that is allowed only when
        // the cell would hold it, which is how a tombstone puts your gear back on; anything else falls through to vanilla's second pass,
        // which searches the bag. Refusing here is safe: MoveAll removes an item from the source only after it was added.
        [ThreadStatic] private static Inventory _moveAllInto;

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.MoveAll))]
        [HarmonyPrefix]
        private static void MoveAll_Prefix(Inventory __instance) => _moveAllInto = __instance;

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.MoveAll))]
        [HarmonyFinalizer]
        private static void MoveAll_Finalizer() => _moveAllInto = null;

        [HarmonyPatch(typeof(Inventory), "AddItem", new[] { typeof(ItemDrop.ItemData), typeof(int), typeof(int), typeof(int), typeof(bool) })]
        [HarmonyPrefix]
        private static bool AddItemAt_Prefix(Inventory __instance, ItemDrop.ItemData item, int x, int y, ref bool __result)
        {
            if (!ReferenceEquals(_moveAllInto, __instance) || !ArmsEngine.Governs(__instance, out ArmsEngine.Box box)) return true;
            int cell = box.CellAt(new Vector2i(x, y));
            if (cell < 0 && !box.InRows(new Vector2i(x, y))) return true;
            if (cell >= 0 && SlotRegistry.CanHold(box.SlotAt(cell), item)) return true;
            __result = false;
            return false;
        }

        // A drag-and-drop onto a slot cell: refused whole, before anything moves, when the cell would not hold the item, or when it is
        // a swap and the item coming back out could not go where the dragged one came from. (Vanilla's swap removes the dragged item
        // first, so refusing any later would lose it.)
        [HarmonyPatch(typeof(InventoryGrid), nameof(InventoryGrid.DropItem))]
        [HarmonyPrefix]
        private static bool GridDropItem_Prefix(InventoryGrid __instance, Inventory fromInventory, ItemDrop.ItemData item, Vector2i pos, ref bool __result)
        {
            try
            {
                Inventory target = __instance.GetInventory();
                if (item == null) return true;

                if (ArmsEngine.Governs(target, out ArmsEngine.Box box) && box.InRows(pos))
                {
                    int cell = box.CellAt(pos);
                    SlotDef def = cell >= 0 ? box.SlotAt(cell) : null;
                    if (!SlotRegistry.CanHold(def, item)) return Refuse(def, item, ref __result);
                }

                ItemDrop.ItemData occupant = target.GetItemAt(pos.x, pos.y);
                if (occupant != null && occupant != item && ArmsEngine.Governs(fromInventory, out ArmsEngine.Box fromBox) && fromBox.InRows(item.m_gridPos))
                {
                    int fromCell = fromBox.CellAt(item.m_gridPos);
                    SlotDef fromDef = fromCell >= 0 ? fromBox.SlotAt(fromCell) : null;
                    bool merges = occupant.m_shared.m_name == item.m_shared.m_name && occupant.m_shared.m_maxStackSize > 1;
                    if (!merges && !SlotRegistry.CanHold(fromDef, occupant)) return Refuse(fromDef, occupant, ref __result);
                }
                return true;
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: the drop check failed (the drop goes ahead as vanilla). " + ex);
                return true;
            }
        }

        private static bool Refuse(SlotDef def, ItemDrop.ItemData item, ref bool result)
        {
            result = false;
            // A message to the local player only: plain VosText, the item's name localized first and handed over as a word.
            string name = Localization.instance.Localize(item.m_shared.m_name);
            Player.m_localPlayer?.Message(MessageHud.MessageType.Center,
                def != null ? VosText.L("vos_hall_msg_no_slot", name, def.DisplayLabel) : VosText.L("vos_hall_msg_no_cell", name));
            return false;
        }

        // Dragging a worn item out of its slot takes it off. Vanilla re-equips a dragged item wherever it lands; for an item leaving a
        // gear cell for anywhere but another gear cell, this takes it off again.
        private struct DragOut
        {
            public bool Active;
            public InventoryGrid Grid;
            public Vector2i Pos;
        }

        [HarmonyPatch(typeof(InventoryGui), "OnSelectedItem")]
        [HarmonyPrefix]
        private static void OnSelectedItem_Prefix(InventoryGui __instance, InventoryGrid grid, Vector2i pos, out DragOut __state)
        {
            __state = default;
            try
            {
                Player p = Player.m_localPlayer;
                if (p == null || __instance.m_dragGo == null || __instance.m_dragItem == null) return;
                if (!ReferenceEquals(__instance.m_dragInventory, p.GetInventory())) return;
                if (!ArmsEngine.Governs(p.GetInventory(), out ArmsEngine.Box box)) return;
                int cell = box.CellAt(__instance.m_dragItem.m_gridPos);
                SlotDef def = cell >= 0 ? box.SlotAt(cell) : null;
                if (def == null || def.Kind != SlotKind.Gear || !p.IsItemEquiped(__instance.m_dragItem)) return;
                __state = new DragOut { Active = true, Grid = grid, Pos = pos };
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: drag check failed (non-fatal). " + ex);
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "OnSelectedItem")]
        [HarmonyPostfix]
        private static void OnSelectedItem_Postfix(DragOut __state)
        {
            if (!__state.Active) return;
            try
            {
                Player p = Player.m_localPlayer;
                Inventory landedIn = __state.Grid.GetInventory();
                ItemDrop.ItemData landed = landedIn.GetItemAt(__state.Pos.x, __state.Pos.y);
                if (p == null || landed == null || !p.IsItemEquiped(landed)) return;

                if (ArmsEngine.Governs(landedIn, out ArmsEngine.Box box))
                {
                    int cell = box.CellAt(__state.Pos);
                    SlotDef def = cell >= 0 ? box.SlotAt(cell) : null;
                    if (def != null && def.Kind == SlotKind.Gear) return;
                }
                p.UnequipItem(landed, triggerEquipEffects: true);
                ArmsEngine.MarkDirty();
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: could not take off the dragged item (non-fatal). " + ex);
            }
        }

        // ---- ammunition ----------------------------------------------------------------------------------------------------------

        // Vanilla's GetAmmoItem returns the matching stack nearest the top-left of the grid, and the bag comes before the slot rows, so
        // arrows in the bag would be shot before the ones in the arrow slots. This answers with the first open arrow slot (Arrows 1, then
        // 2, ...) that holds a stack vanilla itself would accept (same tests as vanilla: Ammo, AmmoNonEquipable or Consumable, the same
        // ammo type, and the prefab name when one is asked for); with none, vanilla's answer stands. Only inventories Hall of Arms governs.
        // This is only reached when no equipped ammunition serves, so a stack chosen by right-click still wins.
        // A turret being loaded from the player's inventory (Turret) asks the same way, so it also takes from the arrow slots first. Accepted.
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.GetAmmoItem))]
        [HarmonyPostfix]
        private static void GetAmmoItem_Postfix(Inventory __instance, string ammoName, string matchPrefabName, ref ItemDrop.ItemData __result)
        {
            try
            {
                if (!ArmsEngine.Governs(__instance, out ArmsEngine.Box box) || box == null || box.Cells == null) return;
                int open = ArrowSlots.Count;
                for (int i = 0; i < open; i++)
                {
                    if (!box.Cells.TryGet(ArrowSlots.KeyOf(i), out int cell)) continue;
                    Vector2i pos = box.PosOf(cell);
                    ItemDrop.ItemData item = __instance.GetItemAt(pos.x, pos.y);
                    if (item == null || item.m_shared == null) continue;
                    ItemDrop.ItemData.ItemType type = item.m_shared.m_itemType;
                    if (type != ItemDrop.ItemData.ItemType.Ammo && type != ItemDrop.ItemData.ItemType.AmmoNonEquipable && type != ItemDrop.ItemData.ItemType.Consumable) continue;
                    if (item.m_shared.m_ammoType != ammoName) continue;
                    if (matchPrefabName != null && (item.m_dropPrefab == null || item.m_dropPrefab.name != matchPrefabName)) continue;
                    __result = item;   // the first open slot with a match; the same stack if vanilla already chose it
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: could not prefer the arrow slots for ammunition (vanilla's choice used). " + ex);
            }
        }

        // ---- telling the keeper something changed --------------------------------------------------------------------------------

        [HarmonyPatch(typeof(Inventory), "Changed")]
        [HarmonyPostfix]
        private static void InventoryChanged_Postfix(Inventory __instance)
        {
            if (ArmsEngine.Governs(__instance, out _)) ArmsEngine.MarkDirty();
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipItem))]
        [HarmonyPostfix]
        private static void EquipItem_Postfix(Humanoid __instance, bool __result)
        {
            if (__result && __instance == Player.m_localPlayer) ArmsEngine.MarkDirty();
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UnequipItem))]
        [HarmonyPostfix]
        private static void UnequipItem_Postfix(Humanoid __instance)
        {
            if (__instance == Player.m_localPlayer) ArmsEngine.MarkDirty();
        }
    }
}
