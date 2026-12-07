using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BarrkUI.HallOfArms
{
    // vikingos_slotstest [status|cells|nopref|guards|migrate|arrows|all]. 'status' reads only. 'cells' runs the pure cell map. 'nopref'
    // checks that a slot with no preferred cell leaves the quick slots their cells (pure, nothing registered). 'guards',
    // 'migrate' and 'arrows' work on THROWAWAY inventories made for the test (never the player's), governed exactly like the
    // player's, and count every item before and after. 'arrows' tries the arrow slots at every count without touching the setting.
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
                case "arrows": Arrows(); break;
                case "nopref": NoPreference(); break;
                case "all": Cells(); NoPreference(); Guards(); Migrate(); Arrows(); break;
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
            _say($"Arrow slots: {ArrowSlots.Count} of {ArrowSlots.Max} (setting 'Arrow Slots').");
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

        // ---- a slot with no preferred cell (what a mod registers through VikingSlots) ---------------------------------------------

        // The slot is never put in the player's registry: it is slipped into a copy of the registry's order (SlotRegistry.OrderedWith)
        // and assigned on a throwaway cell map, the same call ArmsEngine.EnsureAssignments makes. Nothing to clean up afterwards.
        private static void NoPreference()
        {
            var api = new SlotDef { Key = "test.nopref", Label = "Test", Kind = SlotKind.Holder, Priority = 20, Accepts = _ => false };   // as VikingSlots.RegisterSlot makes it
            Check(api.PreferredCell == SlotDef.NoPreference && api.PreferredCellFor(24) == -1, "a slot that sets no cell has no preference");

            var cells = new SlotCells(8);
            SlotRegistry.AssignAll(cells, SlotRegistry.OrderedWith(api));   // what EnsureAssignments does

            bool quick = true;
            for (int i = 0; i < SlotCells.QuickCount; i++)
            {
                quick &= cells.TryGet("quick" + (i + 1), out int q) && q == cells.Count - (i + 1);
            }
            Check(quick, $"with a no-preference slot registered first, quick1..3 still take the last three cells ({cells.Count - 1}, {cells.Count - 2}, {cells.Count - 3})");
            Check(cells.TryGet(api.Key, out int cell) && cell < cells.FirstQuickCell, $"the no-preference slot took a general cell, not a quick one (cell {cell})");

            bool explicitOk = true;
            foreach (SlotDef def in SlotRegistry.All)
            {
                if (def.PreferredCell < 0) continue;
                explicitOk &= !cells.TryGet(def.Key, out int c) || c == def.PreferredCell;
            }
            Check(explicitOk, "every slot with an explicit cell still has exactly that cell");

            // A character saved with the old bug: the API slot already sits in the last cell. Saved cells win, so it stays there.
            var saved = SlotCells.Parse(api.Key + "=" + (cells.Count - 1), 8);
            SlotRegistry.AssignAll(saved, SlotRegistry.OrderedWith(api));
            Check(saved.TryGet(api.Key, out int kept) && kept == saved.Count - 1, "a saved layout keeps the slot in the cell it already had");
            Check(SlotRegistry.Get(api.Key) == null, "the player's registry is unchanged (the test slot was never registered)");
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

        // ---- the arrow slots, on a throwaway inventory ------------------------------------------------------------------------------

        private static void Arrows()
        {
            if (ObjectDB.instance == null || Player.m_localPlayer == null) { _say("arrows: NOT ASSESSED, needs a world (ObjectDB)."); return; }

            ArrowSlots.EnsureRegistered();
            int? countBefore = ArrowSlots.TestCount;
            Inventory inv = null;
            try
            {
                // The setting as the player has it: that many slots are open, the rest registered but closed.
                ArrowSlots.TestCount = null;
                int setting = ArrowSlots.Count, open = 0, known = 0;
                for (int i = 0; i < ArrowSlots.Max; i++)
                {
                    SlotDef def = SlotRegistry.Get(ArrowSlots.KeyOf(i));
                    if (def == null) continue;
                    known++;
                    if (SlotRegistry.IsAvailable(def)) open++;
                }
                Check(known == ArrowSlots.Max && open == setting, $"the setting says {setting} arrow slot(s): {open} open of {known} registered");

                // From here the count is the test's own; the player's setting is not touched.
                ArrowSlots.TestCount = 2;
                inv = NewBox(out ArmsEngine.Box box);
                SlotDef a1 = SlotRegistry.Get("arrows1"), a2 = SlotRegistry.Get("arrows2"), a3 = SlotRegistry.Get("arrows3"), a4 = SlotRegistry.Get("arrows4");
                bool c1 = box.Cells.TryGet("arrows1", out int cell1), c2 = box.Cells.TryGet("arrows2", out int cell2);
                bool c3 = box.Cells.TryGet("arrows3", out int cell3), c4 = box.Cells.TryGet("arrows4", out int cell4);
                bool distinct = new HashSet<int> { cell1, cell2, cell3, cell4 }.Count == 4;
                bool general = cell1 < box.Cells.FirstQuickCell && cell2 < box.Cells.FirstQuickCell && cell3 < box.Cells.FirstQuickCell && cell4 < box.Cells.FirstQuickCell;
                Check(c1 && c2 && c3 && c4 && distinct && general, $"all four arrow slots have a cell of their own, none a quick cell ({cell1}, {cell2}, {cell3}, {cell4})");
                if (!(c1 && c2 && c3 && c4 && distinct)) return;
                Check(SlotRegistry.IsAvailable(a1) && SlotRegistry.IsAvailable(a2) && !SlotRegistry.IsAvailable(a3) && !SlotRegistry.IsAvailable(a4), "at 2, Arrows 1 and 2 are open and 3 and 4 are closed");

                ItemDrop.ItemData woodArrow = Make("ArrowWood", 20), wood = Make("Wood", 10);
                // Five short of a full stack at most, so the five picked up below fit whatever a stack-size mod has made of arrows.
                woodArrow.m_stack = Mathf.Max(1, Mathf.Min(20, woodArrow.m_shared.m_maxStackSize - 5));
                int toppedUp = woodArrow.m_stack + 5;
                Check(SlotRegistry.CanHold(a1, woodArrow) && SlotRegistry.CanHold(a2, woodArrow), "an arrow slot holds arrows");
                Check(!SlotRegistry.CanHold(a1, wood) && !SlotRegistry.CanHold(a1, Make("HelmetLeather", 1)), "an arrow slot refuses wood and a helmet");
                Check(!SlotRegistry.CanHold(a3, woodArrow), "a closed arrow slot holds nothing");
                Check(SlotRegistry.HomeOf(woodArrow) == null, "arrows have no gear slot, so the keeper never moves them for being equipped");

                // A stack placed in Arrows 1 (the way a drop onto that cell would put it).
                Vector2i pos1 = box.PosOf(cell1), pos2 = box.PosOf(cell2);
                inv.AddItem(woodArrow, pos1);
                Check(ReferenceEquals(inv.GetItemAt(pos1.x, pos1.y), woodArrow) && ArmsEngine.StrayReason(box, woodArrow, out _) == null, "a stack of arrows sits in Arrows 1 and the keeper leaves it there");
                Check(ArmsEngine.HolderFor(inv, box, Make("ArrowWood", 5)) == a1, "more of the same arrows are sent to the slot that holds them");
                Check(ArmsEngine.HolderFor(inv, box, Make("ArrowFlint", 5)) == a2, "another kind of arrow is sent to the empty slot");

                // Picking up: the same kind tops up the slot's stack, a new kind goes to the bag though Arrows 2 is empty.
                inv.AddItem(Make("ArrowWood", 5));
                Check(woodArrow.m_stack == toppedUp && Count(inv, "ArrowWood") == toppedUp, $"picked-up arrows of the same kind topped up the stack in the slot ({toppedUp})");
                inv.AddItem(Make("ArrowBronze", 5));
                Check(inv.GetItemAt(pos2.x, pos2.y) == null && inv.GetAllItems().Any(i => i.m_dropPrefab?.name == "ArrowBronze" && i.m_gridPos.y < box.BagRows), "a new kind of arrow went to the bag, not into the empty slot");

                // Take-all from a 'tombstone': arrows saved in Arrows 2 go back there, wood aimed at an arrow slot goes to the bag.
                var src = new Inventory("hoa-test-src", null, 8, box.BagRows + SlotCells.Rows);
                src.AddItem(Make("ArrowFlint", 10), pos2);
                src.AddItem(wood, pos1);
                int before = Total(src) + Total(inv);
                inv.MoveAll(src);
                ItemDrop.ItemData flint = inv.GetItemAt(pos2.x, pos2.y);
                Check(flint != null && flint.m_dropPrefab?.name == "ArrowFlint" && flint.m_stack == 10, "take-all puts arrows back in their arrow slot");
                Check(ReferenceEquals(inv.GetItemAt(pos1.x, pos1.y), woodArrow) && inv.GetAllItems().Any(i => i.m_dropPrefab?.name == "Wood" && i.m_gridPos.y < box.BagRows), "wood aimed at an arrow slot went to the bag instead");
                Check(Total(src) + Total(inv) == before && src.NrOfItems() == 0, $"take-all moved every item and lost none ({before} items)");
                if (flint == null) return;

                // Lowering the count with arrows in the slot that goes away: the slot keeps its cell, the stack moves to the bag.
                int total = Total(inv), stacks = inv.NrOfItems();
                ArrowSlots.TestCount = 1;
                bool kept = box.Cells.TryGet("arrows2", out int cell2Now) && cell2Now == cell2;
                Check(!SlotRegistry.IsAvailable(a2) && kept && ReferenceEquals(inv.GetItemAt(pos2.x, pos2.y), flint), "lowered to 1: Arrows 2 is closed, keeps its cell, and its arrows are still in the inventory");
                Check(!SlotRegistry.CanHold(a2, flint) && ArmsEngine.StrayReason(box, flint, out _) != null, "the closed slot takes nothing more, and the keeper wants its arrows in the bag");
                int moved = ArmsEngine.SweepStrays(inv, out int left);
                Check(moved == 1 && left == 0 && flint.m_gridPos.y < box.BagRows && inv.GetItemAt(pos2.x, pos2.y) == null, "the keeper moved those arrows to the bag");
                Check(ReferenceEquals(inv.GetItemAt(pos1.x, pos1.y), woodArrow) && woodArrow.m_stack == toppedUp, "the arrows in Arrows 1 were not touched");
                Check(Total(inv) == total && inv.NrOfItems() == stacks, $"lowering the count lost nothing ({stacks} stacks, {total} items)");

                // The same with a full bag: the stack stays where it is, and the slot comes back with it when the count is raised.
                ArrowSlots.TestCount = 2;
                Check(ArmsEngine.PlaceInSlot(inv, flint, "arrows2") && ReferenceEquals(inv.GetItemAt(pos2.x, pos2.y), flint), "raised to 2: Arrows 2 is back at the same cell and takes its arrows again");
                int filled = 0;
                while (filled < 64 && ArmsEngine.BagFreeCells(inv, box) > 0 && inv.AddItem(Make("Stone", int.MaxValue))) filled++;   // full stacks, one cell each
                total = Total(inv);
                stacks = inv.NrOfItems();
                ArrowSlots.TestCount = 1;
                moved = ArmsEngine.SweepStrays(inv, out left);
                Check(ArmsEngine.BagFreeCells(inv, box) == 0 && moved == 0 && left == 1 && ReferenceEquals(inv.GetItemAt(pos2.x, pos2.y), flint), "with a full bag the arrows stay in the closed slot's cell");
                Check(Total(inv) == total && inv.NrOfItems() == stacks && flint.m_stack == 10, $"lowering the count with a full bag lost nothing ({stacks} stacks, {total} items)");
                ArrowSlots.TestCount = 2;
                Check(SlotRegistry.IsAvailable(a2) && SlotRegistry.CanHold(a2, flint) && ArmsEngine.StrayReason(box, flint, out _) == null, "raised to 2 again: the slot is back with its arrows in it");

                ArrowSlots.TestCount = 0;
                Check(!SlotRegistry.IsAvailable(a1) && !SlotRegistry.IsAvailable(a2) && !SlotRegistry.IsAvailable(a3) && !SlotRegistry.IsAvailable(a4) && !SlotRegistry.CanHold(a1, Make("ArrowWood", 1)), "0 turns the arrow slots off");
                ArrowSlots.TestCount = ArrowSlots.Max;
                Check(SlotRegistry.IsAvailable(a3) && SlotRegistry.IsAvailable(a4) && SlotRegistry.CanHold(a4, Make("ArrowWood", 1)), "4 opens all four");

                bool overlap = inv.GetAllItems().GroupBy(i => i.m_gridPos.x * 100 + i.m_gridPos.y).Any(g => g.Count() > 1);
                Check(!overlap, "no two items share a cell");

                ArrowsFirst();
            }
            finally
            {
                ArrowSlots.TestCount = countBefore;
                if (inv != null) ArmsEngine.ForgetTest(inv);
            }
        }

        // The bow shoots from the arrow slots first (the GetAmmoItem postfix), on a fresh throwaway inventory. Stacks are placed by cell,
        // so nothing merges; the ammo type comes from the item itself.
        private static void ArrowsFirst()
        {
            Inventory inv = NewBox(out ArmsEngine.Box box);
            try
            {
                if (!box.Cells.TryGet("arrows1", out int cell1) || !box.Cells.TryGet("arrows2", out int cell2)) { Check(false, "ammo order: the arrow slots have no cells"); return; }
                Vector2i pos1 = box.PosOf(cell1), pos2 = box.PosOf(cell2);
                ItemDrop.ItemData bagStack = Make("ArrowBronze", 10), slot1 = Make("ArrowWood", 10), slot2 = Make("ArrowFlint", 10);
                string ammo = slot1.m_shared.m_ammoType;
                inv.AddItem(bagStack, new Vector2i(0, 0));
                inv.AddItem(slot1, pos1);
                inv.AddItem(slot2, pos2);
                Check(slot1.m_gridPos == pos1 && slot2.m_gridPos == pos2 && bagStack.m_gridPos.y < box.BagRows, "ammo order: one stack in the bag, one in Arrows 1, one in Arrows 2");

                ArrowSlots.TestCount = 2;
                Check(ReferenceEquals(inv.GetAmmoItem(ammo), slot1), "ammo order: with arrows in the bag and in Arrows 1, the bow takes Arrows 1's stack");
                inv.RemoveItem(slot1);
                Check(ReferenceEquals(inv.GetAmmoItem(ammo), slot2), "ammo order: with Arrows 1 empty, the bow takes Arrows 2's stack before the bag's");
                inv.AddItem(slot1, pos1);
                Check(ReferenceEquals(inv.GetAmmoItem(ammo), slot1), "ammo order: with stacks in Arrows 1 and Arrows 2, Arrows 1's comes first");
                Check(ReferenceEquals(inv.GetAmmoItem(ammo, "ArrowBronze"), bagStack), "ammo order: a kind only the bag holds is taken from the bag");
                Check(ReferenceEquals(inv.GetAmmoItem(ammo, "ArrowFlint"), slot2), "ammo order: a kind only Arrows 2 holds is taken from Arrows 2");

                ArrowSlots.TestCount = 1;
                Check(ReferenceEquals(inv.GetAmmoItem(ammo), slot1), "ammo order: with one slot open, Arrows 1's stack still comes first");

                ArrowSlots.TestCount = 0;
                Check(ReferenceEquals(inv.GetAmmoItem(ammo), bagStack), "ammo order: with the arrow slots closed, the answer is the bag's stack (vanilla's)");

                ArrowSlots.TestCount = 2;
                inv.RemoveItem(slot1);
                inv.RemoveItem(slot2);
                Check(ReferenceEquals(inv.GetAmmoItem(ammo), bagStack), "ammo order: with the arrow slots empty, the answer is the bag's stack (vanilla's)");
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
            SlotRegistry.AssignAll(cells, SlotRegistry.All);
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
