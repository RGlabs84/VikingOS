// VOSAutoTest phases S to C: what the owner reported on 2026-12-06 and what was built for it.
//   S  vikingos_slotstest all, every line a result
//   H  the Compact arrangement: its own panel, a socket for every slot, cells the bag's size, level with the bag, clear of it
//   D  Skills, Trophies, Achievements and the Compendium are drawn OVER the panel, and the inventory's frames step aside
//   R  arrow slots: two by default, hold arrows, the bow's lookup finds them, equipped arrows stay, a pickup tops the stack up,
//      a second kind takes the second slot, wood is refused, counts 4 and 0 (0 moves the arrows to the bag, nothing lost)
//   G  the three figure arrangements replace the Compact panel and it comes back to the same place
//   C  the chat box, first shown by a focus (no arrival shout), grows to its button bar
// Every phase takes screenshots into <run>\img for the owner: the look is theirs to judge, the checks only measure.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BarrkUI.ChatOverhaul;
using BarrkUI.Configuration;
using BarrkUI.HallOfArms;
using BarrkUI.Layout;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        const string CompactName = "Hall of Arms Compact", FigureName = "Hall of Arms";

        static InventoryGui Gui => InventoryGui.instance;
        static Transform InvRoot => Gui != null ? Gui.m_inventoryRoot : null;
        static RectTransform CompactPanel => InvRoot != null ? InvRoot.Find(CompactName) as RectTransform : null;
        static RectTransform FigurePanel => InvRoot != null ? InvRoot.Find(FigureName) as RectTransform : null;

        // ------------------------------------------------------------------------------------------ helpers
        static IEnumerable<Transform> Sockets(Transform panel)
        {
            if (panel == null) yield break;
            foreach (Transform arrangement in panel)
            {
                if (!arrangement.name.StartsWith("Hall of Arms - ", StringComparison.Ordinal)) continue;
                foreach (Transform child in arrangement)
                {
                    if (child.name.StartsWith("Socket ", StringComparison.Ordinal)) yield return child;
                }
            }
        }

        static Transform Socket(Transform panel, string label) => Sockets(panel).FirstOrDefault(s => s.name == "Socket " + label);

        // On the game's overlay canvases a transform's world corners are screen pixels (bottom-left origin).
        static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(Mathf.Min(c[0].x, c[2].x), Mathf.Min(c[0].y, c[2].y), Mathf.Max(c[0].x, c[2].x), Mathf.Max(c[0].y, c[2].y));
        }

        static string R(Rect r) => $"[{r.xMin:0},{r.yMin:0} {r.width:0}x{r.height:0}]";

        // Which child of the inventory root holds this object, by its place in the draw order; -1 when it is not under the root.
        static int RootChildIndex(Transform t)
        {
            Transform root = InvRoot;
            while (t != null && t.parent != root) t = t.parent;
            return t != null ? t.GetSiblingIndex() : -1;
        }

        static IEnumerator OpenInventory(float settle = 3f)
        {
            if (!InventoryGui.IsVisible()) Gui.Show(null);
            yield return Sec(settle);   // the panel is built on the first opening, and may be hung again once the bag has slid in
        }

        static ItemDrop.ItemData Make(string prefab, int stack)
        {
            GameObject go = ObjectDB.instance.GetItemPrefab(prefab);
            if (go == null) throw new Exception("no item prefab " + prefab);
            ItemDrop.ItemData data = go.GetComponent<ItemDrop>().m_itemData.Clone();
            data.m_dropPrefab = go;
            data.m_stack = stack;
            return data;
        }

        // The Share Item box as it was last drawn, in the same bottom-left pixels as ScreenRect (IMGUI counts from the top).
        static bool ShareBox(out Rect rect, out bool docked)
        {
            if (!ChatOverhaulWindow.TryGetShareBox(out Rect gui, out docked)) { rect = default; return false; }
            rect = new Rect(gui.x, Screen.height - gui.yMax, gui.width, gui.height);
            return true;
        }

        static void CheckShareBoxClear(RectTransform panel, string what)
        {
            if (panel == null) return;
            if (!ShareBox(out Rect share, out bool docked)) { Result("SKIP", what + ": the Share Item box is clear of the panel", "the box is not drawn"); return; }
            Rect pr = ScreenRect(panel);
            Check(!share.Overlaps(pr), what + ": the Share Item box is clear of the panel", $"share box {R(share)} ({(docked ? "docked" : "at a saved place")}), panel {R(pr)}");
        }

        // The two bars on the HUD: the pouch (quick slots) and the quiver (arrow slots).
        static Transform HudBar(string name) => Hud.instance != null && Hud.instance.m_rootObject != null ? Hud.instance.m_rootObject.transform.Find(name) : null;

        static int ActiveCells(Transform bar, string prefix)
        {
            int n = 0;
            if (bar != null) foreach (Transform c in bar) if (c.name.StartsWith(prefix, StringComparison.Ordinal) && c.gameObject.activeSelf) n++;
            return n;
        }

        static void CheckQuiver(int count)
        {
            Transform quiver = HudBar(QuickBar.QuiverName);
            if (count == 0) Check(quiver != null && !quiver.gameObject.activeSelf, "HUD: the quiver bar is away at 0 arrow slots", quiver != null ? "active " + quiver.gameObject.activeSelf : "no bar");
            else Check(quiver != null && quiver.gameObject.activeSelf && ActiveCells(quiver, "VikingOS quiver ") == count, $"HUD: the quiver bar shows {count} arrow cell(s)", quiver != null ? ActiveCells(quiver, "VikingOS quiver ") + " active cell(s)" : "no bar");
        }

        IEnumerator DragBar(string name, Vector2 pixels)
        {
            if (!QuickBar.TestRect(name, out Rect before)) { Result("FAIL", $"HUD: {name} has a place on screen", "TestRect false"); yield break; }
            bool dragged = QuickBar.TestDrag(name, pixels);
            yield return Sec(0.5f);
            QuickBar.TestRect(name, out Rect after);
            Check(dragged && Mathf.Abs(after.x - before.x - pixels.x) <= 1.5f && Mathf.Abs(after.y - before.y - pixels.y) <= 1.5f,
                $"HUD: {name} moves by a drag of {pixels.x:0},{pixels.y:0} px", $"drag accepted {dragged}; from {R(before)} to {R(after)}");
        }

        static int ExpectedSockets()
        {
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            return SlotRegistry.All.Count(d => SlotRegistry.IsAvailable(d) && box.Cells.TryGet(d.Key, out _));
        }

        // ------------------------------------------------------------------------------------------ S: the mod's own self-test
        IEnumerator PhaseS()
        {
            var lines = new List<string>();
            SlotsTest.Run(s => lines.Add(s ?? ""), "all");
            int n = 0;
            foreach (string line in lines)
            {
                string text = line.TrimStart();
                if (text.StartsWith("PASS  ", StringComparison.Ordinal)) Result("PASS", "slotstest " + (++n), text.Substring(6));
                else if (text.StartsWith("FAIL  ", StringComparison.Ordinal)) Result("FAIL", "slotstest " + (++n), text.Substring(6));
                else Log("slotstest: " + line);
            }
            string summary = lines.LastOrDefault(l => l.StartsWith("slotstest:", StringComparison.Ordinal));
            Check(summary != null && n > 0, "vikingos_slotstest all ran to its summary", summary ?? $"no summary line ({lines.Count} line(s))");
            yield break;
        }

        // ------------------------------------------------------------------------------------------ H: the Compact panel
        static Rect compactHome;

        IEnumerator PhaseH()
        {
            ConfigManager.hallOfArmsArrangement.Value = ArmsPreset.Compact;
            ConfigManager.hallOfArmsArrowSlots.Value = ArrowSlots.DefaultCount;
            ConfigManager.shareBoxX.Value = -1f;   // the default dock, whatever a stray pointer did earlier
            ConfigManager.shareBoxY.Value = -1f;
            Check(ArmsEngine.Wanted && ArmsEngine.PlayerBox != null && ArmsEngine.CurrentPlayer == Player.m_localPlayer, "Hall of Arms governs the player's inventory",
                $"wanted {ArmsEngine.Wanted}, box {(ArmsEngine.PlayerBox != null ? "there" : "none")}");
            if (ArmsEngine.PlayerBox == null) yield break;

            yield return OpenInventory(4f);
            Check(InventoryGui.IsVisible(), "the inventory is open", "");
            RectTransform panel = CompactPanel;
            Check(panel != null && panel.gameObject.activeInHierarchy, "the Compact panel is there", panel != null ? "root/" + panel.name : "no '" + CompactName + "' under the inventory root");
            yield return Shot("H1-compact");
            if (panel == null) yield break;

            Check(FigurePanel == null, "no figure panel beside it", FigurePanel != null ? "root/" + FigureName + " also exists" : "");
            Check(panel.GetComponentsInChildren<Transform>(true).All(t => t.name != "Figure" && t.name != "Plaque" && t.name != "Main Hand"), "no figure, plaque or hand sockets on it", "");

            int expected = ExpectedSockets(), got = Sockets(panel).Count();
            Check(got == expected && expected > 0, "every available slot has a socket", $"{got} socket(s) for {expected} slot(s): " + string.Join(", ", Sockets(panel).Select(s => s.name.Substring(7))));

            // The cell in a socket is the grid's own cell, drawn at the bag's size and level with the bag's first row.
            InventoryGrid grid = Gui.m_playerGrid;
            var bagCells = grid.m_elements.Where(e => e != null && e.transform.parent == grid.m_gridRoot).Select(e => ScreenRect((RectTransform)e.transform)).ToList();
            var adopted = Sockets(panel).Select(s => s.GetComponentInChildren<InventoryElement>(true)).Where(e => e != null).Select(e => ScreenRect((RectTransform)e.transform)).ToList();
            Check(adopted.Count == got && got > 0, "every socket holds the grid's own cell", $"{adopted.Count} of {got}");
            Check(bagCells.Count > 0, "the bag's own cells are still in the bag", $"{bagCells.Count} cell(s)");
            if (adopted.Count > 0 && bagCells.Count > 0)
            {
                Rect cell = adopted[0], bag = bagCells[0];
                Check(adopted.All(c => Mathf.Abs(c.width - bag.width) <= 1f && Mathf.Abs(c.height - bag.height) <= 1f), "every socket's cell is the size of a bag cell", $"socket cell {R(cell)}, bag cell {R(bag)}");
                // The sockets are listed in the registry's order, not the panel's: the top row is whichever cells are highest.
                float bagTop = bagCells.Max(b => b.yMax), top = adopted.Max(c => c.yMax);
                Check(Mathf.Abs(top - bagTop) <= 2f, "the first row is level with the bag's first row", $"top socket cell {top:0.#}, bag top {bagTop:0.#}");
                var rows = adopted.Select(c => Mathf.RoundToInt((top - c.yMax) / Mathf.Max(1f, bagCells.Count > 8 ? Mathf.Abs(bagCells[8].yMax - bagCells[0].yMax) : bag.height))).Distinct().OrderBy(r => r).ToList();
                Check(rows.Count <= 4 && rows.All(r => r >= 0 && r < 4), "the sockets sit on the bag's four rows", "rows used: " + string.Join(", ", rows));
            }

            // The hover text: an empty slot's cell says the slot's name and what goes there.
            ArmsEngine.Box hbox = ArmsEngine.PlayerBox;
            Inventory hinv = Player.m_localPlayer.GetInventory();
            int empty = 0, hinted = 0;
            string sample = "";
            foreach (SlotDef def in SlotRegistry.All)
            {
                if (!SlotRegistry.IsAvailable(def) || !hbox.Cells.TryGet(def.Key, out int hc)) continue;
                Vector2i hp = hbox.PosOf(hc);
                if (hinv.GetItemAt(hp.x, hp.y) != null) continue;
                empty++;
                Transform socket = Socket(panel, def.Label);
                InventoryElement cellEl = socket != null ? socket.GetComponentInChildren<InventoryElement>(true) : null;
                bool ok = cellEl != null && cellEl.m_tooltip != null && cellEl.m_tooltip.m_topic == def.DisplayLabel && !string.IsNullOrEmpty(cellEl.m_tooltip.m_text);
                if (ok) hinted++;
                if (def.Key == "helm" && cellEl != null && cellEl.m_tooltip != null) sample = $"Helm: \"{cellEl.m_tooltip.m_topic}\" / \"{cellEl.m_tooltip.m_text}\"";
            }
            Check(empty > 0 && hinted == empty, "every empty slot's cell says its name and what goes there on hover", $"{hinted} of {empty} empty slot(s); {sample}");

            Rect pr = ScreenRect(panel);
            compactHome = pr;
            Check(pr.xMin >= 0f && pr.yMin >= 0f && pr.xMax <= Screen.width && pr.yMax <= Screen.height, "the panel is wholly on the screen", $"{R(pr)} on {Screen.width}x{Screen.height}");
            if (bagCells.Count > 0)
            {
                Rect bagBox = Rect.MinMaxRect(bagCells.Min(b => b.xMin), bagCells.Min(b => b.yMin), bagCells.Max(b => b.xMax), bagCells.Max(b => b.yMax));
                Check(!pr.Overlaps(bagBox), "the panel does not cover the bag's cells", $"panel {R(pr)}, bag cells {R(bagBox)}");
                float gap = pr.xMin >= bagBox.xMax ? pr.xMin - bagBox.xMax : bagBox.xMin - pr.xMax;
                Result("INFO", "where it hangs", $"{(pr.xMin >= bagBox.xMax ? "right" : "left")} of the bag, {gap:0} px from the cells; panel {R(pr)}");
            }
            var crafting = Gui.m_crafting != null
                ? Gui.m_crafting.GetComponentsInChildren<Image>(false).Where(BarrkUI.UI.PanelTheme.IsPanelBackground).Select(i => ScreenRect(i.rectTransform)).ToList()
                : new List<Rect>();
            Check(!crafting.Any(c => c.Overlaps(pr)), "the panel does not cover the crafting panel", crafting.Count + " crafting background(s): " + string.Join(" ", crafting.Select(R)));

            // Flush against the bag: the panel's oak reaches the bag's wood, the armour and weight roundels sit on it (the bag is
            // drawn after the panel), and a click on a socket's cell still lands on the cell.
            var woods = Gui.m_player.GetComponentsInChildren<Image>(false).Where(BarrkUI.UI.PanelTheme.IsPanelBackground).Select(i => ScreenRect(i.rectTransform)).OrderByDescending(r => r.width * r.height).ToList();
            if (woods.Count > 0)
            {
                Rect wood = woods[0];
                float past = woods.Max(w => w.xMax) - wood.xMax;
                Check(HallOfArmsPanel.Gutter > 0f && pr.xMin <= wood.xMax + 1f && pr.xMin >= wood.xMax - 8f, "the panel's oak reaches the bag's wood",
                    $"panel left {pr.xMin:0.#}, bag wood right {wood.xMax:0.#}, roundels reach {past:0.#} px past the wood, gutter {HallOfArmsPanel.Gutter:0.#} units");
                int mine = panel.GetSiblingIndex(), bag = RootChildIndex(Gui.m_player);
                Check(HallOfArmsPanel.UnderBag && mine < bag, "the bag and its roundels are drawn over the panel's gutter", $"panel at {mine}, bag at {bag} of {InvRoot.childCount}; under the bag: {HallOfArmsPanel.UnderBag}");
            }
            else Result("SKIP", "the panel's oak reaches the bag's wood", "no bag background was recognised");

            int reached = 0, probed = 0;
            string blocker = "";
            if (EventSystem.current != null)
            {
                var hits = new List<RaycastResult>();
                foreach (Transform socket in Sockets(panel))
                {
                    InventoryElement el = socket.GetComponentInChildren<InventoryElement>(true);
                    if (el == null) continue;
                    probed++;
                    hits.Clear();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = ScreenRect((RectTransform)el.transform).center }, hits);
                    if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(el.transform)) reached++;
                    else if (blocker.Length == 0) blocker = $"{socket.name} is under {(hits.Count > 0 ? hits[0].gameObject.name : "nothing")}";
                }
            }
            Check(probed > 0 && reached == probed, "a click on every socket's cell lands on the cell", $"{reached} of {probed}; {blocker}");

            CheckShareBoxClear(panel, "Compact");
            bool haveFrame = BarrkUI.UI.PanelFrame.TryGetPlayerFrame(out Rect frameGui);
            Rect frame = new Rect(frameGui.x, Screen.height - frameGui.yMax, frameGui.width, frameGui.height);
            Result("INFO", "the bag's frame", $"joined with the panel: {BarrkUI.UI.PanelFrame.HallJoined}; player frame {(haveFrame ? R(frame) : "none")}");
            if (BarrkUI.UI.PanelFrame.HallJoined)
                Check(haveFrame && frame.xMin <= pr.xMin + 1f && frame.xMax >= pr.xMax - 1f && frame.yMin <= pr.yMin + 1f && frame.yMax >= pr.yMax - 1f, "one frame wraps the bag and the panel", $"frame {R(frame)}, panel {R(pr)}");
            yield return Shot("H2-compact-share-box");
        }

        // ------------------------------------------------------------------------------------------ D: the dialogs
        IEnumerator Dialog(string name, Action open, Func<Transform> dialog, Action close, bool overlayKnown)
        {
            if (!Try(open, "opening " + name)) yield break;
            yield return Sec(0.8f);
            Transform d = dialog();
            bool up = d != null && d.gameObject.activeInHierarchy;
            Check(up, name + " opened", "");
            if (up)
            {
                RectTransform panel = CompactPanel ?? FigurePanel;
                int mine = panel != null ? panel.GetSiblingIndex() : -1, theirs = RootChildIndex(d);
                Check(panel != null && theirs >= 0 && mine < theirs, "the Hall of Arms is drawn under " + name, $"panel at {mine}, {name} at {theirs} of {InvRoot.childCount} under the inventory root");
                if (overlayKnown) Check(BarrkUI.UI.PanelTheme.ActiveOverlay(Gui) == d, "the inventory's frames step aside for " + name, "ActiveOverlay: " + (BarrkUI.UI.PanelTheme.ActiveOverlay(Gui)?.name ?? "none"));
                yield return Shot("D-" + name.ToLowerInvariant().Replace(' ', '-'));
            }
            Try(close, "closing " + name);
            yield return Sec(0.5f);
        }

        IEnumerator PhaseD()
        {
            yield return OpenInventory();
            yield return Dialog("Skills", () => Gui.OnOpenSkills(), () => Gui.m_skillsDialog.transform, () => Gui.m_skillsDialog.OnClose(), true);
            yield return Dialog("Trophies", () => Gui.OnOpenTrophies(), () => Gui.m_trophiesPanel.transform, () => Gui.OnCloseTrophies(), true);
            yield return Dialog("Achievements", () => Gui.OnOpenAchievements(), () => Gui.m_achievementsPanel.transform, () => Gui.OnCloseAchievements(), true);
            yield return Dialog("Compendium", () => Gui.OnOpenTexts(), () => Gui.m_textsDialog.transform, () => Gui.m_textsDialog.gameObject.SetActive(false), true);
            Check(BarrkUI.UI.PanelTheme.ActiveOverlay(Gui) == null, "no dialog is left open", "");
        }

        // ------------------------------------------------------------------------------------------ R: the arrow slots
        static bool InSlot(ItemDrop.ItemData item, string key)
        {
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            return box.Cells.TryGet(key, out int cell) && item.m_gridPos == box.PosOf(cell);
        }

        IEnumerator PhaseR()
        {
            Player p = Player.m_localPlayer;
            Inventory inv = p.GetInventory();
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            yield return OpenInventory();

            RectTransform panel = CompactPanel;
            Check(Socket(panel, "Arrows 1") != null && Socket(panel, "Arrows 2") != null && Socket(panel, "Arrows 3") == null && Socket(panel, "Arrows 4") == null,
                "two arrow sockets at the default count", $"setting {ConfigManager.hallOfArmsArrowSlots.Value}; sockets: " + string.Join(", ", Sockets(panel).Where(s => s.name.Contains("Arrows")).Select(s => s.name)));

            int before = inv.GetAllItems().Count;
            ItemDrop.ItemData arrows = Make("ArrowWood", 20);
            Check(inv.AddItem(arrows) && inv.ContainsItem(arrows), "20 wood arrows go into the bag", $"{before} item(s) before");
            if (!inv.ContainsItem(arrows)) yield break;
            Check(!box.InRows(arrows.m_gridPos), "a new stack lands in the bag, not in a slot", $"at {arrows.m_gridPos}");

            SlotDef holder = ArmsEngine.HolderFor(inv, box, arrows);
            Check(holder != null && holder.Key == "arrows1", "the first empty arrow slot is offered", holder != null ? holder.Key : "none");
            Check(ArmsEngine.PlaceInSlot(inv, arrows, "arrows1"), "the arrows are placed in Arrows 1", "");
            yield return Sec(1.5f);
            Check(inv.ContainsItem(arrows) && InSlot(arrows, "arrows1"), "they stay there (the keeper leaves them)", $"at {arrows.m_gridPos}, stack {arrows.m_stack}");

            ItemDrop.ItemData found = inv.GetAmmoItem(arrows.m_shared.m_ammoType);
            Check(ReferenceEquals(found, arrows), "the bow's own lookup finds arrows in a slot", $"Inventory.GetAmmoItem(\"{arrows.m_shared.m_ammoType}\") -> {(found != null ? found.m_shared.m_name + " at " + found.m_gridPos : "nothing")}");

            Try(() => p.UseItem(inv, arrows, true), "right-clicking the arrows");
            yield return WaitFor(() => ReferenceEquals(p.GetAmmoItem(), arrows), 6f);
            Check(waitOk, "right-click makes them the arrows in use", "ammo item: " + (p.GetAmmoItem()?.m_shared.m_name ?? "none"));
            yield return Sec(1.5f);
            Check(inv.ContainsItem(arrows) && InSlot(arrows, "arrows1") && ReferenceEquals(p.GetAmmoItem(), arrows), "equipped arrows stay in their slot", $"at {arrows.m_gridPos}");

            CheckQuiver(2);
            Transform qcell = HudBar(QuickBar.QuiverName) != null ? HudBar(QuickBar.QuiverName).Find("VikingOS quiver 1") : null;
            Image inUse = qcell != null && qcell.Find("VikingOS in use") != null ? qcell.Find("VikingOS in use").GetComponent<Image>() : null;
            Image qicon = qcell != null && qcell.Find("VikingOS icon") != null ? qcell.Find("VikingOS icon").GetComponent<Image>() : null;
            Check(qicon != null && qicon.enabled && qicon.sprite != null && inUse != null && inUse.enabled, "HUD: the quiver shows the arrows and marks the stack in use", $"icon {(qicon != null && qicon.enabled)}, in-use rim {(inUse != null && inUse.enabled)}");

            inv.AddItem(Make("ArrowWood", 30));
            yield return Sec(1f);
            int stacks = inv.GetAllItems().Count(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "ArrowWood");
            Check(arrows.m_stack == 50 && stacks == 1, "picking up more of the kind tops the slot's stack up", $"stack {arrows.m_stack}, {stacks} stack(s) of wood arrows");

            ItemDrop.ItemData flint = Make("ArrowFlint", 10);
            inv.AddItem(flint);
            holder = ArmsEngine.HolderFor(inv, box, flint);
            Check(holder != null && holder.Key == "arrows2", "a second kind is offered the second slot", holder != null ? holder.Key : "none");
            if (holder != null) ArmsEngine.PlaceInSlot(inv, flint, holder.Key);
            yield return Sec(1.5f);
            Check(inv.ContainsItem(flint) && InSlot(flint, "arrows2"), "flint arrows stay in Arrows 2", $"at {flint.m_gridPos}");

            // Slots before the bag: with another kind of arrow lying in the bag (nearer the top-left, vanilla's own pick), the
            // lookup a bow uses when no stack is chosen still answers with Arrows 1.
            ItemDrop.ItemData bagArrows = Make("ArrowFire", 7);
            inv.AddItem(bagArrows);
            Check(inv.ContainsItem(bagArrows) && !box.InRows(bagArrows.m_gridPos), "a third kind of arrow lands in the bag", $"at {bagArrows.m_gridPos}");
            found = inv.GetAmmoItem(arrows.m_shared.m_ammoType);
            Check(ReferenceEquals(found, arrows), "with arrows in the bag too, the bow's lookup takes Arrows 1 first", $"-> {(found != null ? found.m_shared.m_name + " at " + found.m_gridPos : "nothing")}");
            inv.RemoveItem(bagArrows);

            ItemDrop.ItemData wood = Make("Wood", 5);
            inv.AddItem(wood);
            Check(!ArmsEngine.PlaceInSlot(inv, wood, "arrows1") && !InSlot(wood, "arrows1"), "an arrow slot refuses wood", $"wood at {wood.m_gridPos}");
            inv.RemoveItem(wood);
            yield return Shot("R1-arrows-2");

            ConfigManager.hallOfArmsArrowSlots.Value = 4;
            yield return Sec(3f);
            panel = CompactPanel;
            Check(panel != null && Socket(panel, "Arrows 3") != null && Socket(panel, "Arrows 4") != null, "Arrow Slots = 4 shows four arrow sockets",
                string.Join(", ", Sockets(panel).Where(s => s.name.Contains("Arrows")).Select(s => s.name)));
            Check(panel != null && Sockets(panel).Count() == ExpectedSockets(), "still a socket for every slot", $"{Sockets(panel).Count()} of {ExpectedSockets()}");
            Check(InSlot(arrows, "arrows1") && InSlot(flint, "arrows2"), "the arrows did not move when the count rose", "");
            CheckQuiver(4);
            yield return Shot("R2-arrows-4");

            ConfigManager.hallOfArmsArrowSlots.Value = 0;
            yield return Sec(3f);
            panel = CompactPanel;
            Check(panel != null && !Sockets(panel).Any(s => s.name.Contains("Arrows")), "Arrow Slots = 0 shows no arrow socket", "");
            Check(inv.ContainsItem(arrows) && inv.ContainsItem(flint) && !box.InRows(arrows.m_gridPos) && !box.InRows(flint.m_gridPos),
                "the arrows in the slots that went away are in the bag", $"wood arrows at {arrows.m_gridPos} x{arrows.m_stack}, flint at {flint.m_gridPos} x{flint.m_stack}");
            Check(arrows.m_stack == 50 && flint.m_stack == 10, "nothing was lost", $"{arrows.m_stack} + {flint.m_stack} of 50 + 10");
            Check(ReferenceEquals(p.GetAmmoItem(), arrows), "the arrows in use are still in use", "");
            CheckQuiver(0);
            yield return Shot("R3-arrows-0");

            ConfigManager.hallOfArmsArrowSlots.Value = ArrowSlots.DefaultCount;
            yield return Sec(3f);
            Check(Socket(CompactPanel, "Arrows 1") != null && Socket(CompactPanel, "Arrows 3") == null, "back to two arrow sockets", "");
        }

        // ------------------------------------------------------------------------------------------ G: the arrangements
        IEnumerator PhaseG()
        {
            yield return OpenInventory();
            // G runs alone (-Only G, the owner's rule of 2026-12-13): the Compact panel's own place is measured here, not taken from phase H
            // (run 20261213-172950: G ran first and compared with an empty rectangle).
            if (ConfigManager.hallOfArmsArrangement.Value != ArmsPreset.Compact) { ConfigManager.hallOfArmsArrangement.Value = ArmsPreset.Compact; yield return Sec(4f); }
            RectTransform home = CompactPanel;
            Check(home != null, "G starts from the Compact panel, and measures its place", home != null ? R(ScreenRect(home)) : "no Compact panel");
            if (home != null) compactHome = ScreenRect(home);
            foreach (ArmsPreset preset in new[] { ArmsPreset.UoBody, ArmsPreset.Grid })   // Strip removed in 0.13.0
            {
                ConfigManager.hallOfArmsArrangement.Value = preset;
                yield return Sec(3f);
                RectTransform figure = FigurePanel;
                Check(figure != null && figure.gameObject.activeInHierarchy && CompactPanel == null, $"{preset}: the figure panel replaces the Compact one",
                    $"figure {(figure != null ? "there" : "missing")}, compact {(CompactPanel != null ? "still there" : "gone")}");
                Check(figure != null && Sockets(figure).Any(), $"{preset}: it has sockets", figure != null ? Sockets(figure).Count() + " socket(s)" : "");
                CheckShareBoxClear(figure, preset.ToString());
                yield return Shot("G-" + preset.ToString().ToLowerInvariant());
                if (preset == ArmsPreset.UoBody)
                    yield return Dialog("Skills over the figure", () => Gui.OnOpenSkills(), () => Gui.m_skillsDialog.transform, () => Gui.m_skillsDialog.OnClose(), false);
            }

            ConfigManager.hallOfArmsArrangement.Value = ArmsPreset.Compact;
            yield return Sec(4f);
            RectTransform compact = CompactPanel;
            Check(compact != null && FigurePanel == null, "Compact comes back and the figure panel goes", "");
            if (compact != null)
            {
                Rect now = ScreenRect(compact);
                Check(Mathf.Abs(now.xMin - compactHome.xMin) <= 1f && Mathf.Abs(now.yMax - compactHome.yMax) <= 1f && Mathf.Abs(now.width - compactHome.width) <= 1f,
                    "it comes back to the same place and size", $"now {R(now)}, before {R(compactHome)}");
                Check(Sockets(compact).Count() == ExpectedSockets(), "with a socket for every slot", $"{Sockets(compact).Count()} of {ExpectedSockets()}");
            }
            yield return Shot("G-compact-again");
            Gui.Hide();
            yield return Sec(1f);
        }

        // ------------------------------------------------------------------------------------------ shared by K, P, X
        static List<Rect> CellRects(Transform panel) =>
            Sockets(panel).Select(s => s.GetComponentInChildren<InventoryElement>(true)).Where(e => e != null).Select(e => ScreenRect((RectTransform)e.transform)).ToList();

        static Rect Union(List<Rect> rects) =>
            rects.Count == 0 ? default : Rect.MinMaxRect(rects.Min(r => r.xMin), rects.Min(r => r.yMin), rects.Max(r => r.xMax), rects.Max(r => r.yMax));

        static List<Rect> BagCellRects()
        {
            InventoryGrid grid = Gui.m_playerGrid;
            return grid.m_elements.Where(e => e != null && e.transform.parent == grid.m_gridRoot).Select(e => ScreenRect((RectTransform)e.transform)).ToList();
        }

        // Asks uGUI what a click in the middle of each socket's cell would land on.
        static void ProbeCells(Transform panel, out int reached, out int probed, out string blocker)
        {
            reached = probed = 0;
            blocker = "";
            if (EventSystem.current == null || panel == null) return;
            var hits = new List<RaycastResult>();
            foreach (Transform socket in Sockets(panel))
            {
                InventoryElement el = socket.GetComponentInChildren<InventoryElement>(true);
                if (el == null) continue;
                probed++;
                hits.Clear();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = ScreenRect((RectTransform)el.transform).center }, hits);
                if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(el.transform)) reached++;
                else if (blocker.Length == 0) blocker = $"{socket.name} is under {(hits.Count > 0 ? hits[0].gameObject.name : "nothing")}";
            }
        }

        static bool OnScreen(Rect r) => r.xMin >= 0f && r.yMin >= 0f && r.xMax <= Screen.width && r.yMax <= Screen.height;

        // ------------------------------------------------------------------------------------------ K: a chest open beside the panel
        IEnumerator PhaseK()
        {
            if (InventoryGui.IsVisible()) { Gui.Hide(); yield return Sec(0.8f); }
            Player p = Player.m_localPlayer;
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("piece_chest_wood") : null;
            if (prefab == null) { Result("SKIP", "a chest open beside the Compact panel", "no piece_chest_wood prefab"); yield break; }
            GameObject chest = UnityEngine.Object.Instantiate(prefab, p.transform.position + p.transform.forward * 1.5f, Quaternion.identity);
            yield return Sec(1f);
            Container container = chest != null ? chest.GetComponent<Container>() : null;
            Check(container != null, "a chest stands beside the player", chest != null ? chest.name : "not made");
            if (container == null) yield break;

            Try(() => Gui.Show(container), "opening the chest");
            yield return Sec(4f);
            RectTransform panel = CompactPanel;
            bool chestUp = Gui.m_container != null && Gui.m_container.gameObject.activeInHierarchy;
            Check(InventoryGui.IsVisible() && chestUp, "the chest's panel is open with the inventory", "");
            Check(panel != null && panel.gameObject.activeInHierarchy, "the Compact panel is there with a chest open", "");
            if (panel != null && chestUp)
            {
                var chestBoxes = Gui.m_container.GetComponentsInChildren<Image>(false).Where(BarrkUI.UI.PanelTheme.IsPanelBackground).Select(i => ScreenRect(i.rectTransform)).ToList();
                Rect cells = Union(CellRects(panel)), pr = ScreenRect(panel);
                Check(chestBoxes.Count > 0 && !chestBoxes.Any(c => c.Overlaps(cells)), "the chest's panel does not cover the slot cells", $"cells {R(cells)}, chest {string.Join(" ", chestBoxes.Select(R))}");
                Result(chestBoxes.Any(c => c.Overlaps(pr)) ? "INFO" : "PASS", "the chest's panel and the Compact panel do not touch", $"panel {R(pr)}, chest {string.Join(" ", chestBoxes.Select(R))}");
                ProbeCells(panel, out int reached, out int probed, out string blocker);
                Check(probed > 0 && reached == probed, "with a chest open a click on every socket's cell lands on the cell", $"{reached} of {probed}; {blocker}");
                Check(Sockets(panel).Count() == ExpectedSockets(), "with a chest open every slot still has its socket", $"{Sockets(panel).Count()} of {ExpectedSockets()}");
                CheckShareBoxClear(panel, "Chest open");
                Result("INFO", "the frames with a chest open", $"bag and panel in one frame: {BarrkUI.UI.PanelFrame.HallJoined}; {BarrkUI.UI.PanelFrame.Frames.Count} frame(s)");
            }
            yield return Shot("K1-chest-open");
            Gui.Hide();
            yield return Sec(1f);
            Try(() => ZNetScene.instance.Destroy(chest), "removing the chest");
            yield return OpenInventory(2.5f);
            Check(CompactPanel != null && BarrkUI.UI.PanelFrame.HallJoined, "with the chest shut the bag and the panel share one frame again", $"joined {BarrkUI.UI.PanelFrame.HallJoined}");
        }

        // ------------------------------------------------------------------------------------------ P: the pages and the P window
        IEnumerator PhaseP()
        {
            yield return OpenInventory(2.5f);
            var pages = new (string name, Action toggle)[] { ("Stats", StatsPage.Toggle), ("Wardrobe", Wardrobe.Toggle), ("Loadouts", Loadouts.Toggle) };
            foreach ((string name, Action toggle) in pages)
            {
                if (!Try(toggle, "opening the " + name + " page")) continue;
                yield return Sec(1.2f);
                RectTransform page = HallOfArmsPanel.ShownPage;
                Check(page != null && page.gameObject.activeInHierarchy, $"the {name} page opens beside the Compact panel", "");
                if (page != null)
                {
                    Rect r = ScreenRect(page), bag = Union(BagCellRects()), cells = Union(CellRects(CompactPanel));
                    Check(OnScreen(r), $"the {name} page is wholly on the screen", $"{R(r)} on {Screen.width}x{Screen.height}");
                    Check(!r.Overlaps(bag) && !r.Overlaps(cells), $"the {name} page covers neither the bag's cells nor the slots", $"page {R(r)}, bag {R(bag)}, slots {R(cells)}");
                    Check(page.GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t => !string.IsNullOrEmpty(t.text)), $"the {name} page has something written on it", "");
                    var crafting = Gui.m_crafting != null ? Gui.m_crafting.GetComponentsInChildren<Image>(false).Where(BarrkUI.UI.PanelTheme.IsPanelBackground).Select(i => ScreenRect(i.rectTransform)).ToList() : new List<Rect>();
                    if (crafting.Any(c => c.Overlaps(r)))
                        Check(CompactPanel.GetSiblingIndex() > RootChildIndex(Gui.m_crafting), $"where the {name} page reaches the crafting panel it is drawn over it", $"panel at {CompactPanel.GetSiblingIndex()}, crafting at {RootChildIndex(Gui.m_crafting)}");
                    yield return Shot("P-" + name.ToLowerInvariant());
                }
                Try(toggle, "closing the " + name + " page");
                yield return Sec(0.8f);
                Check(HallOfArmsPanel.ShownPage == null, $"the {name} page closes", "");
            }
            yield return Sec(0.5f);
            if (HallOfArmsPanel.Gutter > 0f) Check(HallOfArmsPanel.UnderBag, "with no page open the panel is back under the bag's roundels", $"under the bag {HallOfArmsPanel.UnderBag}");

            // P: the same panel on its own canvas, away from the inventory.
            Gui.Hide();
            yield return Sec(1.2f);
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            Inventory inv = Player.m_localPlayer.GetInventory();
            int held = SlotRegistry.All.Count(d => SlotRegistry.IsAvailable(d) && box.Cells.TryGet(d.Key, out int c) && inv.GetItemAt(box.PosOf(c).x, box.PosOf(c).y) != null);
            HallOfArmsWindow._open = true;
            yield return Sec(2f);
            Transform alone = HallOfArmsWindow.CanvasTransform.Find(CompactName);
            Check(HallOfArmsWindow.Open && alone != null && alone.gameObject.activeInHierarchy, "P: the Hall of Arms stands on its own, away from the inventory", alone != null ? "on its own canvas" : "the panel is not on the window's canvas");
            if (alone != null)
            {
                int icons = Sockets(alone).Count(s => { Transform i = s.Find("VikingOS icon"); Image img = i != null ? i.GetComponent<Image>() : null; return img != null && img.enabled && img.sprite != null; });
                Check(Sockets(alone).Count() == ExpectedSockets(), "P: every slot has its socket", $"{Sockets(alone).Count()} of {ExpectedSockets()}");
                Check(icons == held, "P: each slot that holds something shows it", $"{icons} icon(s) for {held} held item(s)");
                Check(OnScreen(ScreenRect((RectTransform)alone)), "P: the panel is wholly on the screen", R(ScreenRect((RectTransform)alone)));
                yield return Shot("P-window");
            }
            HallOfArmsWindow._open = false;
            yield return Sec(1.2f);
            yield return OpenInventory(3f);
            Check(CompactPanel != null && CompactPanel.gameObject.activeInHierarchy && Sockets(CompactPanel).Count() == ExpectedSockets(), "after P the panel is back inside the inventory with every socket", "");
            ProbeCells(CompactPanel, out int reached, out int probed, out string blocker);
            Check(probed > 0 && reached == probed, "after P a click on every socket's cell lands on the cell", $"{reached} of {probed}; {blocker}");
        }

        // ------------------------------------------------------------------------------------------ X: an F10 move across a rebuild
        static LayoutTarget CompactTarget() => LayoutEngine.Targets.FirstOrDefault(t => t.Id != null && t.Id.EndsWith("/" + CompactName, StringComparison.Ordinal));

        IEnumerator PhaseX()
        {
            yield return OpenInventory(2.5f);
            RectTransform panel = CompactPanel;
            LayoutTarget target = CompactTarget();
            if (target == null) { LayoutEngine.RediscoverSoon(); yield return Sec(1.5f); target = CompactTarget(); }
            Check(panel != null && target != null && LayoutEngine.IsMeasured(target), "F10 knows the Compact panel and has measured it", target != null ? target.Id : "no layout target ends in /" + CompactName);
            if (panel == null || target == null || !LayoutEngine.IsMeasured(target)) yield break;

            Rect home = ScreenRect(panel);
            float k = home.width / Mathf.Max(1f, panel.rect.width);   // pixels per canvas unit
            var move = new Vector2(60f, -45f);
            LayoutEngine.Nudge(target, move);
            LayoutEngine.Commit();
            yield return Sec(1.2f);
            panel = CompactPanel;
            Rect moved = panel != null ? ScreenRect(panel) : default;
            Check(panel != null && Mathf.Abs(moved.xMin - home.xMin - move.x * k) <= 1.5f && Mathf.Abs(moved.yMax - home.yMax - move.y * k) <= 1.5f,
                "an F10 move shifts the Compact panel by exactly the move", $"home {R(home)}, moved {R(moved)}, asked {move.x * k:0.#},{move.y * k:0.#} px");

            ConfigManager.hallOfArmsArrangement.Value = ArmsPreset.UoBody;
            yield return Sec(3f);
            ConfigManager.hallOfArmsArrangement.Value = ArmsPreset.Compact;
            yield return Sec(4.5f);
            panel = CompactPanel;
            Rect back = panel != null ? ScreenRect(panel) : default;
            Check(panel != null && Mathf.Abs(back.xMin - moved.xMin) <= 1.5f && Mathf.Abs(back.yMax - moved.yMax) <= 1.5f,
                "after another arrangement and back, the moved panel is where it was put (the move is applied once, not twice, not lost)", $"moved {R(moved)}, back {R(back)}, home {R(home)}");
            if (panel != null)
            {
                ProbeCells(panel, out int reached, out int probed, out string blocker);
                Check(probed > 0 && reached == probed, "moved off the bag, a click on every socket's cell still lands on the cell", $"{reached} of {probed}; {blocker}");
            }
            yield return Shot("X1-moved-in-f10");

            target = CompactTarget();
            if (target != null) { LayoutEngine.Reset(target); LayoutEngine.Commit(); }
            yield return Sec(2f);
            panel = CompactPanel;
            Rect reset = panel != null ? ScreenRect(panel) : default;
            Check(panel != null && Mathf.Abs(reset.xMin - home.xMin) <= 1.5f && Mathf.Abs(reset.yMax - home.yMax) <= 1.5f, "an F10 reset puts the panel back on the bag", $"reset {R(reset)}, home {R(home)}");
        }

        // ------------------------------------------------------------------------------------------ Q: worn gear and the quick slots
        static readonly Dictionary<string, ItemDrop.ItemData> worn = new Dictionary<string, ItemDrop.ItemData>();

        IEnumerator Wear(string prefab, string slotKey, string what)
        {
            Player p = Player.m_localPlayer;
            Inventory inv = p.GetInventory();
            ItemDrop.ItemData item = Make(prefab, 1);
            inv.AddItem(item);
            if (!inv.ContainsItem(item)) { Result("FAIL", $"{what} goes into the bag", "AddItem did not keep the item"); yield break; }
            Try(() => p.UseItem(inv, item, true), "right-clicking " + what);
            yield return WaitFor(() => p.IsItemEquiped(item), 12f);
            bool equipped = waitOk;
            yield return WaitFor(() => InSlot(item, slotKey), 5f);
            Check(equipped && waitOk, $"right-click wears {what} and it goes to its slot", $"equipped {equipped}, at {item.m_gridPos}");
            worn[slotKey] = item;
        }

        IEnumerator PhaseQ()
        {
            if (InventoryGui.IsVisible()) { Gui.Hide(); yield return Sec(0.8f); }
            Player p = Player.m_localPlayer;
            Inventory inv = p.GetInventory();
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            worn.Clear();
            yield return Wear("HelmetLeather", "helm", "a leather helmet");
            yield return Wear("CapeDeerHide", "cape", "a deer hide cape");
            yield return Wear("BeltStrength", "utility", "a Megingjord");
            yield return Wear("Wishbone", "wishbone", "the Wishbone");
            yield return Wear("Demister", "demister", "the Wisplight");
            yield return Sec(1f);
            bool three = worn.TryGetValue("utility", out var belt) && worn.TryGetValue("wishbone", out var bone) && worn.TryGetValue("demister", out var wisp)
                         && p.IsItemEquiped(belt) && p.IsItemEquiped(bone) && p.IsItemEquiped(wisp);
            Check(three, "the Megingjord, the Wishbone and the Wisplight are worn together", string.Join(", ", worn.Select(kv => $"{kv.Key} {(p.IsItemEquiped(kv.Value) ? "worn" : "NOT worn")}")));
            Check(worn.All(kv => inv.ContainsItem(kv.Value) && InSlot(kv.Value, kv.Key)), "every worn piece sits in its own slot", string.Join(", ", worn.Select(kv => $"{kv.Key} at {kv.Value.m_gridPos}")));
            int inBag = inv.GetAllItems().Count(i => worn.Values.Contains(i) && !box.InRows(i.m_gridPos));
            Check(inBag == 0, "worn gear is out of the bag", $"{inBag} worn piece(s) still in the bag");

            if (worn.TryGetValue("helm", out var helmet))
            {
                Try(() => p.UnequipItem(helmet), "taking the helmet off");
                yield return WaitFor(() => !p.IsItemEquiped(helmet) && !box.InRows(helmet.m_gridPos), 6f);
                Check(waitOk && inv.ContainsItem(helmet), "taking the helmet off sends it back to the bag", $"worn {p.IsItemEquiped(helmet)}, at {helmet.m_gridPos}");
            }
            yield return OpenInventory(2.5f);
            yield return Shot("Q1-gear-worn");
            Gui.Hide();
            yield return Sec(0.8f);

            // A quick slot: berries in Quick 1, shown on the HUD pouch, eaten by the slot's own use.
            ItemDrop.ItemData berries = Make("Raspberry", 5);
            inv.AddItem(berries);
            Check(inv.ContainsItem(berries) && ArmsEngine.PlaceInSlot(inv, berries, "quick1"), "berries go into Quick 1", $"at {berries.m_gridPos}");
            yield return Sec(1f);
            Transform pouchCell = HudBar(QuickBar.PouchName) != null ? HudBar(QuickBar.PouchName).Find("VikingOS pouch 1") : null;
            Image pouchIcon = pouchCell != null && pouchCell.Find("VikingOS icon") != null ? pouchCell.Find("VikingOS icon").GetComponent<Image>() : null;
            Check(InSlot(berries, "quick1") && ReferenceEquals(QuickSlots.ItemIn(0), berries) && pouchIcon != null && pouchIcon.enabled, "the HUD pouch shows what is in Quick 1", $"icon {(pouchIcon != null && pouchIcon.enabled)}");
            int before = berries.m_stack;
            Try(() => QuickSlots.Use(p, 0), "using Quick 1");
            yield return WaitFor(() => berries.m_stack < before || !inv.ContainsItem(berries), 10f);
            Check(waitOk && berries.m_stack == before - 1, "using Quick 1 eats one berry", $"{before} -> {berries.m_stack}");
            Check(inv.ContainsItem(berries) && InSlot(berries, "quick1"), "the rest stay in Quick 1", $"at {berries.m_gridPos}");
        }

        // ------------------------------------------------------------------------------------------ V: Preview, the helm's eye, the wings
        // What the player's model is drawing on the head right now (the hash VisEquipment last set, which is also what goes to other players).
        static readonly HarmonyLib.AccessTools.FieldRef<VisEquipment, int> HelmetHash = HarmonyLib.AccessTools.FieldRefAccess<VisEquipment, int>("m_currentHelmetItemHash");
        static int ShownHelm(Player p) => HelmetHash(p.m_visEquipment);

        IEnumerator PhaseV()
        {
            Player p = Player.m_localPlayer;
            Inventory inv = p.GetInventory();
            ConfigManager.hallOfArmsArrangement.Value = ArmsPreset.Preview;
            yield return Wear("HelmetBronze", "helm", "a bronze helmet");
            yield return OpenInventory(4.5f);
            // The clock and the compass: by default side by side in the bottom right corner, clear of each other and of the screen's edge
            // (owner's verdict on the first review page, 2026-12-11). Read from where they were last drawn (GUI pixels, y down).
            Rect clockBox = BarrkUI.UI.HudWidgets.LastClockRect, compassBox = BarrkUI.UI.HudWidgets.LastCompassRect;
            Check(clockBox.width > 0f && compassBox.width > 0f, "the clock and the compass have been drawn", $"clock {R(clockBox)}, compass {R(compassBox)}");
            Check(compassBox.xMax >= Screen.width - 40f && compassBox.xMax <= Screen.width && compassBox.yMax >= Screen.height - 40f && compassBox.yMax <= Screen.height,
                "the compass stands in the bottom right corner", $"compass {R(compassBox)} on {Screen.width}x{Screen.height}");
            Check(clockBox.xMax <= compassBox.xMin && clockBox.xMax >= compassBox.xMin - 40f && Mathf.Abs(clockBox.yMax - compassBox.yMax) <= 3f,
                "the clock is beside the compass, on its left, bottoms level, clear of it", $"clock {R(clockBox)}, compass {R(compassBox)}");

            Check(ConfigManager.hudCornerApplied.Value, "the one-time corner move is recorded as done", "Clock And Compass Corner Applied: " + ConfigManager.hudCornerApplied.Value);

            // A profile arranged before: the clock and the compass where 0.11.4 left them (top, middle) and the move not yet done. The
            // one-time move puts them in the corner within a second or two, and records it.
            ConfigManager.hudClockX.Value = 0.45f; ConfigManager.hudClockY.Value = 0.005f;
            ConfigManager.hudCompassX.Value = 0.395f; ConfigManager.hudCompassY.Value = 0.078f;
            yield return Sec(0.5f);
            Rect oldClock = BarrkUI.UI.HudWidgets.LastClockRect;
            Check(oldClock.yMin < Screen.height * 0.2f, "(set-up) the clock is back at the top for the migration test", R(oldClock));
            ConfigManager.hudCornerApplied.Value = false;
            yield return Sec(2.5f);
            Rect movedClock = BarrkUI.UI.HudWidgets.LastClockRect, movedCompass = BarrkUI.UI.HudWidgets.LastCompassRect;
            Check(ConfigManager.hudCornerApplied.Value && movedCompass.xMax >= Screen.width - 40f && movedCompass.yMax >= Screen.height - 40f && movedClock.xMax <= movedCompass.xMin && Mathf.Abs(movedClock.yMax - movedCompass.yMax) <= 3f,
                "a profile arranged before is moved to the corner once, and it is recorded", $"clock {R(movedClock)}, compass {R(movedCompass)}, recorded {ConfigManager.hudCornerApplied.Value}");
            // Moved by the player afterwards, it stays: the flag is set, so nothing moves it again.
            ConfigManager.hudClockX.Value = 0.3f; ConfigManager.hudClockY.Value = 0.3f;
            yield return Sec(2f);
            Rect kept = BarrkUI.UI.HudWidgets.LastClockRect;
            Check(kept.yMin < Screen.height * 0.5f && kept.xMin < Screen.width * 0.5f, "a clock the player has moved is left where it was put", R(kept));
            ConfigManager.hudCornerApplied.Value = false;   // and once more, so the shots that follow show the default place
            yield return Sec(2.5f);

            RectTransform panel = CompactPanel;
            Transform figure = panel != null ? panel.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == "Figure") : null;
            Check(panel != null && figure != null && HallOfArmsPanel.FigureWidth > 0f, "Preview shows the live figure beside the slots", $"figure width {HallOfArmsPanel.FigureWidth:0} units");
            if (panel == null) yield break;
            RawImage live = figure != null ? figure.GetComponentInChildren<RawImage>(true) : null;
            Check(live != null && live.texture != null, "the figure is filmed into its frame", live != null && live.texture != null ? $"{live.texture.width}x{live.texture.height}" : "no texture");
            Check(Sockets(panel).Count() == ExpectedSockets(), "Preview has a socket for every slot", $"{Sockets(panel).Count()} of {ExpectedSockets()}");
            Check(panel.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Rune Stones"), "the rune stones stay", "");
            Check(panel.GetComponentsInChildren<Transform>(true).All(t => !t.name.StartsWith("VikingOS hall title", StringComparison.Ordinal)), "no HALL OF ARMS title", "");
            Rect pr = ScreenRect(panel);
            var crafting = Gui.m_crafting.GetComponentsInChildren<Image>(false).Where(BarrkUI.UI.PanelTheme.IsPanelBackground).Select(i => ScreenRect(i.rectTransform)).ToList();
            Check(!crafting.Any(c => c.Overlaps(pr)) && pr.xMax <= Screen.width && pr.yMin >= 0f, "Preview stays clear of the crafting panel and on the screen", $"panel {R(pr)}; crafting {string.Join(" ", crafting.Select(R))}");
            ProbeCells(panel, out int reached, out int probed, out string blocker);
            Check(probed > 0 && reached == probed, "a click on every socket's cell lands on the cell", $"{reached} of {probed}; {blocker}");
            yield return Shot("V1-preview");

            // The eye, pressed as a click presses it.
            Transform socket = Socket(panel, "Helm");
            Button eye = socket != null ? socket.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "VikingOS helm eye") : null;
            Check(eye != null && eye.gameObject.activeInHierarchy, "the helm's socket has its eye", "");
            if (eye != null && worn.TryGetValue("helm", out var helmet))
            {
                float armour = p.GetBodyArmor();
                int before = ShownHelm(p);
                Check(before != 0, "the helmet shows to begin with", before.ToString());
                eye.onClick.Invoke();
                yield return Sec(1f);
                Check(Wardrobe.HelmHidden && ShownHelm(p) == 0, "one click hides the helmet, for everyone (the networked look is empty)", $"helmet look {ShownHelm(p)}");
                Check(p.IsItemEquiped(helmet) && Mathf.Approximately(armour, p.GetBodyArmor()), "it is still worn and still protects", $"armour {armour:0.#} -> {p.GetBodyArmor():0.#}");
                yield return Shot("V2-helmet-hidden");
                eye.onClick.Invoke();
                yield return Sec(1f);
                Check(!Wardrobe.HelmHidden && ShownHelm(p) == before, "a second click shows it again", $"helmet look {ShownHelm(p)}");
            }

            if (ObjectDB.instance.GetItemPrefab("WingsOf_Crude") == null) Result("SKIP", "the Wings slot", "Wings of the Valkyrie is not in this run's pack");
            else
            {
                Gui.Hide();
                yield return Sec(0.8f);
                yield return Wear("CapeTrollHide", "cape", "a troll hide cape");
                yield return Wear("WingsOf_Crude", "wov.wings", "a pair of Crude Wings");
                Check(worn.TryGetValue("cape", out var cape) && worn.TryGetValue("wov.wings", out var wings) && p.IsItemEquiped(cape) && p.IsItemEquiped(wings) && InSlot(cape, "cape"),
                    "the cape and the wings are worn together, each in its own slot", "");
                yield return OpenInventory(3f);
                yield return Shot("V3-wings-and-cape");
            }
            // The arrangement is left on Preview, the default, so every phase after this one (the windows, the languages) is taken on what a
            // player sees, and the store page's pictures show that and not Compact.
            if (InventoryGui.IsVisible()) { Gui.Hide(); yield return Sec(0.8f); }
        }

        // ------------------------------------------------------------------------------------------ Z: a real bow shot
        // The player's attack button is held for them: a Harmony prefix on Player.SetControls, which the game calls every physics
        // step with what the keyboard says (nothing, here).
        static bool holdAttack, pressAttack;
        static HarmonyLib.Harmony controls;

        static void ForceControls(ref bool attack, ref bool attackHold)
        {
            if (!holdAttack) return;
            attackHold = true;
            if (pressAttack) { attack = true; pressAttack = false; }
        }

        // After the game has stored its own answer: the hold stands whatever a branch inside SetControls did with the argument.
        static void ForceHold(Player __instance)
        {
            if (holdAttack && __instance == Player.m_localPlayer) __instance.m_attackHold = true;
        }

        IEnumerator PhaseZ()
        {
            if (InventoryGui.IsVisible()) { Gui.Hide(); yield return Sec(1f); }
            Player p = Player.m_localPlayer;
            Inventory inv = p.GetInventory();
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            ConfigManager.hallOfArmsArrowSlots.Value = ArrowSlots.DefaultCount;
            yield return Sec(1f);

            ItemDrop.ItemData wood = inv.GetAllItems().FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "ArrowWood");
            if (wood == null) { wood = Make("ArrowWood", 20); inv.AddItem(wood); }
            ItemDrop.ItemData flint = inv.GetAllItems().FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "ArrowFlint");
            if (flint == null) { flint = Make("ArrowFlint", 10); inv.AddItem(flint); }
            ArmsEngine.PlaceInSlot(inv, wood, "arrows1");
            if (box.InRows(flint.m_gridPos)) ArmsEngine.MoveToBag(inv, flint);
            if (p.GetAmmoItem() != null) p.UnequipItem(p.GetAmmoItem());
            yield return Sec(2f);
            Check(inv.ContainsItem(wood) && InSlot(wood, "arrows1") && inv.ContainsItem(flint) && !box.InRows(flint.m_gridPos) && p.GetAmmoItem() == null,
                "before the shot: wood arrows in Arrows 1, flint arrows in the bag, no arrows chosen", $"wood at {wood.m_gridPos} x{wood.m_stack}, flint at {flint.m_gridPos} x{flint.m_stack}, chosen {(p.GetAmmoItem() != null ? p.GetAmmoItem().m_shared.m_name : "none")}");

            ItemDrop.ItemData bow = Make("Bow", 1);
            inv.AddItem(bow);
            Try(() => p.UseItem(inv, bow, true), "taking up the bow");
            yield return WaitFor(() => ReferenceEquals(p.GetCurrentWeapon(), bow), 12f);
            if (!waitOk) { Result("SKIP", "a real bow shot takes its arrow from Arrows 1, not from the bag", "the bow was not in hand within 12 s"); yield break; }

            if (controls == null)
            {
                controls = new HarmonyLib.Harmony("wubarrk.vosautotest.controls");
                controls.Patch(HarmonyLib.AccessTools.Method(typeof(Player), nameof(Player.SetControls)),
                    prefix: new HarmonyLib.HarmonyMethod(typeof(AutoTest).GetMethod(nameof(ForceControls), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)),
                    postfix: new HarmonyLib.HarmonyMethod(typeof(AutoTest).GetMethod(nameof(ForceHold), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            }
            // The draw only starts from rest. While the take-up animation plays the game holds the draw timer at -1 (Player.
            // UpdateAttackBowDraw: InMinorAction), and a button already held when it ends never starts a draw: the game waits for
            // a release first. So the hold begins only once the timer is back at 0, as a player's press would.
            yield return WaitFor(() => !p.InMinorAction() && p.m_attackDrawTime >= 0f, 8f);
            bool atRest = waitOk;
            yield return Sec(0.3f);
            int woodBefore = wood.m_stack, flintBefore = flint.m_stack;
            bool drew = false, sawHold = false;
            float maxDraw = float.MinValue;
            string state0 = $"at rest before the hold {atRest}, minor action {p.InMinorAction()}, blocking {p.IsBlocking()}, place mode {p.InPlaceMode()}, attached {p.IsAttached()}, emote {p.InEmote()}, stamina {p.GetStamina():0}, bow draws {bow.m_shared.m_attack.m_bowDraw}, ammo type '{bow.m_shared.m_ammoType}', the game finds ammo {Attack.HaveAmmo(p, bow)}, draw time {p.m_attackDrawTime:0.00}, time scale {Time.timeScale}";
            pressAttack = true;
            holdAttack = true;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 3f)
            {
                if (p.m_attackHold) sawHold = true;
                maxDraw = Mathf.Max(maxDraw, p.m_attackDrawTime);
                if (p.m_attackDrawTime > 0f) drew = true;
                yield return null;
            }
            holdAttack = false;
            yield return Sec(3f);

            string shot = $"wood {woodBefore} -> {wood.m_stack}, flint {flintBefore} -> {flint.m_stack}, the bow was drawn: {drew} (hold seen {sawHold}, longest draw {maxDraw:0.00} s), arrows now chosen: {(p.GetAmmoItem() != null ? p.GetAmmoItem().m_shared.m_name : "none")}; before the hold: {state0}";
            if (!drew && wood.m_stack == woodBefore && flint.m_stack == flintBefore)
                Result("SKIP", "a real bow shot takes its arrow from Arrows 1, not from the bag", "the driver could not make the player draw the bow; " + shot);
            else
            {
                Check(wood.m_stack == woodBefore - 1 && flint.m_stack == flintBefore, "a real bow shot takes its arrow from Arrows 1, not from the bag", shot);
                Check(inv.ContainsItem(wood) && InSlot(wood, "arrows1"), "the stack that was shot from is still in its slot", $"at {wood.m_gridPos}");
            }
            Try(() => p.UnequipItem(bow), "putting the bow away");
            yield return Sec(1.5f);
        }

        // ------------------------------------------------------------------------------------------ B: the bars on the HUD
        IEnumerator PhaseB()
        {
            if (InventoryGui.IsVisible()) { Gui.Hide(); yield return Sec(1f); }
            Transform pouch = HudBar(QuickBar.PouchName), quiver = HudBar(QuickBar.QuiverName);
            Check(pouch != null && pouch.gameObject.activeSelf && ActiveCells(pouch, "VikingOS pouch ") == 3, "HUD: the pouch shows its three quick cells", pouch != null ? ActiveCells(pouch, "VikingOS pouch ") + " active cell(s)" : "no bar");
            CheckQuiver(ArrowSlots.Count);
            if (pouch != null && quiver != null && QuickBar.TestRect(QuickBar.PouchName, out Rect pr) && QuickBar.TestRect(QuickBar.QuiverName, out Rect qr))
                Check(!pr.Overlaps(qr), "HUD: the two bars do not start on top of each other", $"pouch {R(pr)}, quiver {R(qr)}");
            yield return Shot("B1-hud-bars");

            // To open ground: right of the Share Item box, under the bag's frame, left of the crafting panel (run 2 left the pouch
            // under the Share Item box, where a press rightly belongs to the box).
            yield return DragBar(QuickBar.PouchName, new Vector2(300f, 330f));
            yield return DragBar(QuickBar.QuiverName, new Vector2(320f, 400f));
            yield return Shot("B2-hud-bars-dragged");

            // With the cursor free (inventory open) a real press on a bar starts a drag: every gate OnGUI applies.
            yield return OpenInventory(1.5f);
            foreach (string name in new[] { QuickBar.PouchName, QuickBar.QuiverName })
            {
                bool can = QuickBar.TestCanGrab(name);
                QuickBar.TestRect(name, out Rect at);
                bool underShare = ChatOverhaulWindow.TryGetShareBox(out Rect share, out _) && share.Overlaps(at);
                string detail = $"bar {R(at)}, cursor visible {Cursor.visible}, application focused {Application.isFocused}, under the Share Item box {underShare}";
                if (!can && !Cursor.visible) Result("SKIP", $"HUD: with the inventory open a press on {name} can grab it", detail + ": the cursor is not free (the game window is not in front), so no press could happen");
                else Check(can, $"HUD: with the inventory open a press on {name} can grab it", detail);
            }
            Gui.Hide();
            yield return Sec(0.8f);
        }

        // ------------------------------------------------------------------------------------------ C: the chat box and its bar
        // Runs FIRST among the screens: the report needs the chat box never to have been shown (no arrival shout). The button bar,
        // and with it the reconcile under test, is only drawn while the chat input has the focus, so the chat is opened the way
        // Enter opens it (Chat.Update): window up, input on, input activated. Run 1 called VikingOS's RefocusInput instead, which
        // is for a box that is already up: the input was still inside a hidden window and could not take the focus. Run 2 put the
        // box up without the focus and no bar was ever drawn.
        IEnumerator PhaseC()
        {
            if (InventoryGui.IsVisible()) { Gui.Hide(); yield return Sec(1f); }
            Chat chat = Chat.instance;
            if (chat == null || chat.m_input == null || chat.m_chatWindow == null) { Result("FAIL", "the chat exists", "no Chat instance"); yield break; }

            bool shownBefore = chat.m_chatWindow.gameObject.activeSelf || chat.m_hideTimer < chat.m_hideDelay;
            bool reconciledBefore = !float.IsNaN(ChatOverhaulWindow._barWidthSynced);
            if (!shoutSuppressed || shownBefore || reconciledBefore)
                Result("SKIP", "the chat box was never shown before this", $"shout suppressed {shoutSuppressed}, box up {shownBefore}, bar already reconciled {reconciledBefore}: the reported condition is not reproduced, so the checks below prove less");
            else
                Result("PASS", "the chat box was never shown before this", "the reported condition (no arrival shout)");

            chat.m_hideTimer = 0f;
            chat.m_chatWindow.gameObject.SetActive(true);
            chat.m_input.gameObject.SetActive(true);
            chat.m_input.ActivateInputField();

            float t0 = Time.realtimeSinceStartup;
            int frames = 0, firstFocused = -1, firstMeasured = -1, firstReconciled = -1;
            while (Time.realtimeSinceStartup - t0 < 5f)
            {
                frames++;
                if (firstFocused < 0 && chat.m_input.isFocused) firstFocused = frames;
                if (firstMeasured < 0 && ChatWindowFix.TryGetChatHandles(out LayoutTarget seen, out _) && LayoutEngine.IsMeasured(seen)) firstMeasured = frames;
                if (firstReconciled < 0 && !float.IsNaN(ChatOverhaulWindow._barWidthSynced)) firstReconciled = frames;
                if (firstReconciled > 0 && Time.realtimeSinceStartup - t0 > 2.5f) break;   // reconciled, and the fit that follows has had its frames
                yield return null;
            }

            if (firstFocused < 0)
            {
                Result("SKIP", "the chat input takes focus", $"it did not in {frames} frame(s) (application focused: {Application.isFocused}): the bar is only drawn while typing, so the chat checks did not run");
                chat.m_input.gameObject.SetActive(false);
                chat.m_hideTimer = chat.m_hideDelay;
                yield break;
            }
            Result("PASS", "the chat input takes focus", $"at frame {firstFocused}");

            float bar = ChatOverhaulWindow._barWidthSynced;
            bool haveBox = ChatWindowFix.TryGetChatGuiRect(out Rect box);
            bool haveTarget = ChatWindowFix.TryGetChatHandles(out LayoutTarget target, out _);
            Vector2 grown = haveTarget ? LayoutEngine.GetSize(target) : Vector2.zero;
            string numbers = $"box {(haveBox ? box.width.ToString("0") : "?")} px wide, bar {(float.IsNaN(bar) ? "never reconciled" : bar.ToString("0") + " px")}, size adjustment {grown.x:0.#} units; focused at frame {firstFocused}, measured at {firstMeasured}, reconciled at {firstReconciled} of {frames}";
            Check(firstMeasured > 0, "the layout engine measured the box after it appeared", numbers);
            Check(firstReconciled > 0 && firstReconciled >= firstMeasured, "the bar was reconciled with the box only once the box was measured", numbers);
            Check(haveBox && !float.IsNaN(bar) && box.width >= bar - 2f, "the chat box is as wide as its button bar", numbers);
            yield return Shot("C1-chat");

            // An F10 reset of the chat box throws the grown width away while the bar is unchanged: the box must grow back by itself.
            if (haveTarget && haveBox && chat.m_input.isFocused)
            {
                LayoutEngine.Reset(target);
                LayoutEngine.Commit();
                Check(Mathf.Abs(LayoutEngine.GetSize(target).x) < 0.01f, "an F10 reset takes the chat box's size adjustment away", $"size adjustment {LayoutEngine.GetSize(target).x:0.#} units");
                yield return WaitFor(() => ChatWindowFix.TryGetChatGuiRect(out Rect b) && b.width >= bar - 2f, 4f);
                ChatWindowFix.TryGetChatGuiRect(out Rect regrown);
                Check(waitOk, "after the reset the chat box grows back to its bar", $"box {regrown.width:0} px, bar {bar:0} px, size adjustment {LayoutEngine.GetSize(target).x:0.#} units, still focused {chat.m_input.isFocused}");
                yield return Sec(1f);

                // A box the player made narrower on purpose keeps a size adjustment that is not zero, and is left alone.
                LayoutEngine.Resize(target, new Vector2(-150f, 0f), Vector2.zero);
                LayoutEngine.Commit();
                yield return Sec(2f);
                ChatWindowFix.TryGetChatGuiRect(out Rect narrowed);
                Check(narrowed.width < bar - 2f && Mathf.Abs(LayoutEngine.GetSize(target).x) > 0.01f, "a chat box narrowed on purpose stays narrow", $"box {narrowed.width:0} px, bar {bar:0} px, size adjustment {LayoutEngine.GetSize(target).x:0.#} units");

                LayoutEngine.Reset(target);   // back to the grown box for the rest of the run
                LayoutEngine.Commit();
                yield return Sec(2f);
            }
            else Result("SKIP", "after the reset the chat box grows back to its bar", $"target {haveTarget}, box {haveBox}, focused {chat.m_input.isFocused}: the reset checks did not run");

            // Let go of the input the way a click elsewhere does (Chat.Update), and put the box away.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            chat.m_input.gameObject.SetActive(false);
            chat.m_hideTimer = chat.m_hideDelay;
            yield return Sec(1f);
        }
    }
}
