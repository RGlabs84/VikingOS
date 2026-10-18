using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BarrkUI.HallOfArms
{
    // vikingos_slotstest [status|cells|guards]. 'status' reads only. 'cells' runs the pure cell map. 'guards' works on THROWAWAY
    // inventories made for the test (never the player's), governed exactly like the player's, and counts every item before and after.
    internal static class SlotsTest
    {
        private static int _pass, _fail;
        private static Action<string> _say;

        public static void Run(Action<string> say, string mode)
        {
            _say = say;
            _pass = _fail = 0;
            switch ((mode ?? "status").ToLowerInvariant())
            {
                case "cells": Cells(); break;
                case "guards": Guards(); break;
                case "migrate": Migrate(); break;
                case "all": Cells(); Guards(); Migrate(); break;
                default: Status(); return;
            }
            say($"slotstest: {_pass} passed, {_fail} failed.");
        }

        private static void Check(bool ok, string what)
        {
            if (ok) _pass++; else _fail++;
            _say((ok ? "PASS  " : "FAIL  ") + what);
        }

        // ---- status --------------------------------------------------------------------------------------------------------------

        private static void Status()
        {
            _say($"Hall of Arms: setting {Configuration.ConfigManager.hallOfArmsEngine?.Value}, AzuEPI {(ArmsEngine.AzuEpiInstalled ? "installed (VikingOS only skins it)" : "not installed")}, wanted {ArmsEngine.Wanted}.");
            Player p = Player.m_localPlayer;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            if (p == null || box == null || ArmsEngine.CurrentPlayer != p)
            {
                _say("Not applied to a player right now.");
                return;
            }
            Inventory inv = p.GetInventory();
            _say($"Bag {box.BagRows} rows, slot rows {box.BagRows}-{box.BagRows + SlotCells.Rows - 1}, inventory height {inv.GetHeight()}, bag free cells {ArmsEngine.BagFreeCells(inv, box)}.");
            foreach (SlotDef def in SlotRegistry.All)
            {
                if (!box.Cells.TryGet(def.Key, out int cell)) { _say($"  {def.Key,-10} no cell"); continue; }
                Vector2i pos = box.PosOf(cell);
                ItemDrop.ItemData item = inv.GetItemAt(pos.x, pos.y);
                string what = item == null ? "empty" : $"{Localization.instance.Localize(item.m_shared.m_name)}{(p.IsItemEquiped(item) ? " (worn)" : "")}";
                _say($"  {def.Key,-10} cell {cell,2} ({pos.x},{pos.y}) {(SlotRegistry.IsAvailable(def) ? "" : "[unavailable] ")}{def.Owner ?? "VikingOS"}: {what}");
            }
        }

        // ---- the pure cell map ---------------------------------------------------------------------------------------------------

        private static void Cells()
        {
            var c = new SlotCells(8);
            Check(c.Count == 24 && c.FirstQuickCell == 21, "an 8-wide map has 24 cells, quick cells from 21");
            Check(c.Assign("helm", 0) == 0, "a preferred free cell is given");
            Check(c.Assign("helm", 5) == 0, "a slot keeps its cell");
            Check(c.Assign("other", 0) == 1, "a taken preference falls to the first free general cell");
            Check(c.Assign("q1", 21) == 21, "a quick slot gets its quick cell");
            Check(c.Assign("anon", -1) == 2, "no preference: first free general cell");
            string text = c.Format();
            var back = SlotCells.Parse(text, 8);
            Check(back.Format() == text, $"format and parse agree ({text})");
            var damaged = SlotCells.Parse("helm=0;helm=3;x=99;y=abc;=4;z=0;w=4", 8);
            Check(damaged.Format() == "helm=0;w=4", "damaged entries are skipped, not thrown");
            Check(c.Release("anon") && c.KeyAt(2) == null && c.Assign("new", -1) == 2, "a released cell is reused");

            var full = new SlotCells(1);   // 3 cells, the last 3 are quick, so no general cell at all
            Check(full.Assign("g", -1) == -1, "no free general cell gives -1");
        }

        // ---- the guards on throwaway inventories ---------------------------------------------------------------------------------

        private static void Guards()
        {
            if (ObjectDB.instance == null || Player.m_localPlayer == null) { _say("guards: needs a world (ObjectDB)."); return; }

            Inventory inv = NewBox(out ArmsEngine.Box box);
            Inventory src = null;
            try
            {
                SlotDef helm = SlotRegistry.Get("helm"), chest = SlotRegistry.Get("chest"), quick = SlotRegistry.Get("quick1");
                ItemDrop.ItemData helmet = Make("HelmetLeather", 1), wood = Make("Wood", 1);
                Check(SlotRegistry.CanHold(helm, helmet), "the helm slot holds a helmet");
                Check(!SlotRegistry.CanHold(chest, helmet), "the chest slot refuses a helmet");
                Check(!SlotRegistry.CanHold(helm, wood), "a gear slot refuses wood");
                Check(SlotRegistry.CanHold(quick, wood), "a quick slot holds anything");

                // A berry stack in the first quick cell, placed directly (the way a drop onto that cell would).
                box.Cells.TryGet("quick1", out int q1);
                Vector2i q1Pos = box.PosOf(q1);
                inv.AddItem(Make("Raspberry", 5), q1Pos);

                // Fill the bag with wood through vanilla's AddItem: nothing may land in the rows.
                int added = 0;
                while (added < 64 && inv.AddItem(Make("Wood", 50))) added++;
                bool noneInRows = inv.GetAllItems().All(i => i.m_dropPrefab?.name != "Wood" || i.m_gridPos.y < box.BagRows);
                Check(added == box.BagRows * 8 && noneInRows, $"vanilla AddItem filled the bag ({added} stacks) and none landed in the rows");
                Check(!inv.HaveEmptySlot() && inv.GetEmptySlots() == 0, "a full bag reports no empty slot, though the rows have empty cells");
                Check(!inv.CanAddItem(Make("Stone", 1)), "a full bag cannot take stone");
                Check(inv.CanAddItem(Make("Raspberry", 3)), "berries still fit: the quick slot's stack has room");
                int berriesBefore = Count(inv, "Raspberry");
                inv.AddItem(Make("Raspberry", 3));
                Check(Count(inv, "Raspberry") == berriesBefore + 3 && inv.GetItemAt(q1Pos.x, q1Pos.y)?.m_stack == 8, "picked-up berries stacked onto the quick slot");

                // MoveAll from a 'tombstone' shaped like the player's inventory: the helmet goes back to its slot cell, the wood
                // aimed at a slot cell does not land there.
                Inventory dst = NewBox(out ArmsEngine.Box dstBox);
                src = new Inventory("hoa-test-src", null, 8, dstBox.BagRows + SlotCells.Rows);
                dstBox.Cells.TryGet("helm", out int helmCell);
                dstBox.Cells.TryGet("chest", out int chestCell);
                src.AddItem(Make("HelmetLeather", 1), dstBox.PosOf(helmCell));
                src.AddItem(Make("Wood", 20), dstBox.PosOf(chestCell));
                src.AddItem(Make("Stone", 10), new Vector2i(0, 0));
                int before = Total(src) + Total(dst);
                dst.MoveAll(src);
                ItemDrop.ItemData backHelm = dst.GetItemAt(dstBox.PosOf(helmCell).x, dstBox.PosOf(helmCell).y);
                ItemDrop.ItemData inChest = dst.GetItemAt(dstBox.PosOf(chestCell).x, dstBox.PosOf(chestCell).y);
                Check(backHelm != null && backHelm.m_dropPrefab?.name == "HelmetLeather", "take-all puts a helmet back in its slot cell");
                Check(inChest == null && dst.GetAllItems().Any(i => i.m_dropPrefab?.name == "Wood" && i.m_gridPos.y < dstBox.BagRows), "wood aimed at the chest cell went to the bag instead");
                Check(Total(src) + Total(dst) == before && src.NrOfItems() == 0, $"take-all moved every item and lost none ({before} items)");
                ArmsEngine.ForgetTest(dst);
            }
            finally
            {
                ArmsEngine.ForgetTest(inv);
            }
        }

        // ---- migration from AzuEPI's rows, on a throwaway inventory ----------------------------------------------------------------

        private static void Migrate()
        {
            if (ObjectDB.instance == null || Player.m_localPlayer == null) { _say("migrate: needs a world (ObjectDB)."); return; }
            Inventory inv = NewBox(out ArmsEngine.Box box);
            try
            {
                // AzuEPI's record for a 4-row bag: eight equipment slots, then three quick slots.
                const string azu = "4\n$azu_epi_helmet\n$azu_epi_chest\n$azu_epi_legs\n$azu_epi_shoulder\n$azu_epi_utility\n$item_wishbone\n$item_demister\n$azu_epi_trinket\nquick:0\nquick:1\nquick:2";
                inv.AddItem(Make("HelmetLeather", 1), new Vector2i(0, 4));        // AzuEPI helmet cell
                inv.AddItem(Make("ArmorLeatherChest", 1), new Vector2i(1, 4));    // AzuEPI chest cell
                inv.AddItem(Make("Wood", 30), new Vector2i(3, 4));                // nonsense in AzuEPI's cape cell
                inv.AddItem(Make("Wishbone", 1), new Vector2i(5, 4));             // AzuEPI wishbone cell
                inv.AddItem(Make("MeadHealthMinor", 4), new Vector2i(0, 5));      // AzuEPI quick:0
                inv.AddItem(Make("Stone", 10), new Vector2i(2, 1));               // a bag item, untouched
                int before = Total(inv), count = inv.NrOfItems();

                var lines = new List<string>();
                int placed = AzuMigration.Migrate(inv, box, azu, lines.Add);
                foreach (string line in lines) _say("      " + line);

                Check(At(inv, box, "helm")?.m_dropPrefab?.name == "HelmetLeather", "the helmet went to Helm");
                Check(At(inv, box, "chest")?.m_dropPrefab?.name == "ArmorLeatherChest", "the tunic went to Chest");
                SlotDef wish = SlotRegistry.Get("wishbone");
                bool wishOn = wish != null && SlotRegistry.IsAvailable(wish);
                Check(wishOn ? At(inv, box, "wishbone")?.m_dropPrefab?.name == "Wishbone" : At(inv, box, "utility")?.m_dropPrefab?.name == "Wishbone",
                    wishOn ? "the Wishbone went to its own slot" : "the Wishbone went to Utility (its own slot is off)");
                Check(At(inv, box, "quick1")?.m_dropPrefab?.name == "MeadHealthMinor", "the mead went to quick slot 1");
                Check(inv.GetAllItems().Any(i => i.m_dropPrefab?.name == "Wood" && i.m_gridPos.y < box.BagRows), "the wood went to the bag");
                Check(inv.GetItemAt(2, 1)?.m_dropPrefab?.name == "Stone", "a bag item was not touched");
                Check(Total(inv) == before && inv.NrOfItems() == count && placed == 5, $"nothing lost or made ({count} items, {before} in stacks, {placed} placed)");
                bool overlap = inv.GetAllItems().GroupBy(i => i.m_gridPos.x * 100 + i.m_gridPos.y).Any(g => g.Count() > 1);
                Check(!overlap, "no two items share a cell");
            }
            finally
            {
                ArmsEngine.ForgetTest(inv);
            }
        }

        private static ItemDrop.ItemData At(Inventory inv, ArmsEngine.Box box, string slot)
        {
            if (!box.Cells.TryGet(slot, out int cell)) return null;
            Vector2i pos = box.PosOf(cell);
            return inv.GetItemAt(pos.x, pos.y);
        }

        private static Inventory NewBox(out ArmsEngine.Box box)
        {
            var inv = new Inventory("hoa-test", null, 8, 4 + SlotCells.Rows);
            var cells = new SlotCells(8);
            foreach (SlotDef def in SlotRegistry.All)
            {
                cells.Assign(def.Key, def.PreferredCell < 0 ? cells.Count + def.PreferredCell : def.PreferredCell);
            }
            box = new ArmsEngine.Box { BagRows = 4, Cells = cells };
            ArmsEngine.RegisterTest(inv, box);
            return inv;
        }

        private static ItemDrop.ItemData Make(string prefabName, int stack)
        {
            GameObject prefab = ObjectDB.instance.GetItemPrefab(prefabName);
            if (prefab == null) throw new InvalidOperationException("no prefab " + prefabName);
            ItemDrop.ItemData item = prefab.GetComponent<ItemDrop>().m_itemData.Clone();
            item.m_dropPrefab = prefab;
            item.m_stack = Mathf.Min(stack, item.m_shared.m_maxStackSize);
            return item;
        }

        private static int Count(Inventory inv, string prefab) => inv.GetAllItems().Where(i => i.m_dropPrefab?.name == prefab).Sum(i => i.m_stack);

        private static int Total(Inventory inv) => inv.GetAllItems().Sum(i => i.m_stack);

        // ---- vikingos_slots_unpack -----------------------------------------------------------------------------------------------

        public static void Unpack(Action<string> say)
        {
            // Off first: while the setting is Auto the keeper would give the rows straight back on the next frame.
            Configuration.ConfigManager.hallOfArmsEngine.Value = ArmsEngineMode.Off;
            Player p = Player.m_localPlayer;
            if (p == null || ArmsEngine.CurrentPlayer != p) { say("Hall of Arms is now Off and holds no rows for you."); return; }
            if (ArmsEngine.Unpack(p, out int stuck))
            {
                say("Hall of Arms is now Off: its rows are emptied into your bag and your gear stays worn. Set '10 - Hall of Arms / Slots' back to Auto to turn it on again.");
            }
            else
            {
                say($"Hall of Arms is now Off, but {stuck} item(s) are still in its rows because the bag is full. Make room; they move by themselves.");
            }
        }
    }
}
