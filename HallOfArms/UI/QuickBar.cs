using System;
using System.Collections.Generic;
using HarmonyLib;
using SharedUI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // The two Hall of Arms bars on the HUD, built by one builder:
    //   - the pouch ("Hall of Arms Pouch"): the three quick slots with their keys, so a mead is a glance and a key away;
    //   - the quiver ("Hall of Arms Quiver"): one cell per open arrow slot (the setting "Arrow Slots", 0 to 4), each with the stack's
    //     icon and count, and a gold rim on the stack the bow is using.
    // Both are built under the HUD's own root when the HUD wakes, so the layout engine finds them like any HUD element and F10 can
    // move and scale them. Shown only while Hall of Arms holds rows for the player; the quiver also hides while no arrow slot is open.
    //
    // DRAGGED DIRECTLY, the way the clock and the compass are (UI/HudWidgets.cs): whenever the game shows a pointer (inventory open,
    // chat focused...), press on a bar, drag, release. No edit mode. The bar moves as a whole, snaps to the same guides, and the move
    // lands in the SAME place F10 keeps it: the layout engine's offset for "hudroot/<bar name>" in layout.json. So a saved offset
    // still applies, F10 and the direct drag never disagree, and a reset in F10 still resets. While F10 is open the editor does the
    // dragging and this stands down.
    //
    // The bars are uGUI and the drag is read in OnGUI, and those are two independent readings of the same button: using the IMGUI
    // event tells uGUI and the game nothing. So a press starts a drag only where it would do nothing anywhere else (see CanGrab), and
    // nothing the bar is made of is ever a raycast target outside the one question PressIsFree asks: uGUI sees exactly what it saw
    // before this file could drag anything.
    internal static class QuickBar
    {
        public const string PouchName = "Hall of Arms Pouch";
        public const string QuiverName = "Hall of Arms Quiver";

        // UIFocus is a registry shared between mods through libs-Tools, so the id carries the mod's name (as ChatOverhaulWindow's does).
        private const string FocusId = "VikingOS_HallOfArmsBars";

        private const float Cell = 46f, Gap = 6f;

        private sealed class Bar
        {
            public readonly string Name;          // the object's name under the HUD root, and with it the layout id
            public readonly string CellName;
            public readonly int Max;
            public readonly bool Keys;            // the pouch prints each slot's key; the quiver marks the stack in use instead
            public readonly Vector2 Home;         // where it sits until the player moves it (top-left anchor, canvas units)

            public string Id;                     // "hudroot/<Name>": what layout.json and the engine know it by
            public RectTransform Root;
            public readonly RectTransform[] Cells;
            public readonly Image[] Wells, Icons, Marks;
            public readonly TextMeshProUGUI[] Counts, KeyTexts;
            public readonly int[] Stacks;         // the count each cell is showing, so the text is only rewritten when it changes
            public int Open;                      // cells showing now

            public Layout.LayoutTarget Target;    // see TargetOf
            public int TargetIndex;

            public Bar(string name, string cellName, int max, bool keys, Vector2 home)
            {
                Name = name;
                CellName = cellName;
                Max = max;
                Keys = keys;
                Home = home;
                Cells = new RectTransform[max];
                Wells = new Image[max];
                Icons = new Image[max];
                Marks = new Image[max];
                Counts = new TextMeshProUGUI[max];
                KeyTexts = new TextMeshProUGUI[max];
                Stacks = new int[max];
            }
        }

        // The pouch is where it has always been. The quiver starts beside it on the same line, a gap to its right: under the hotbar,
        // clear of it and of the pouch, and it grows to the right from there as slots are opened.
        private static readonly Bar Pouch = new Bar(PouchName, "VikingOS pouch ", SlotCells.QuickCount, true, new Vector2(24f, -150f));
        private static readonly Bar Quiver = new Bar(QuiverName, "VikingOS quiver ", ArrowSlots.Max, false,
            new Vector2(24f + WidthOf(SlotCells.QuickCount) + 18f, -150f));
        private static readonly Bar[] Bars = { Pouch, Quiver };

        // The arrow slots' keys, filled on first use (ArrowIn) and not here: asking ArrowSlots for one registers the slots, and that
        // is the engine's to do in its own time, not this class's on the first frame of the main menu.
        private static readonly string[] ArrowKeys = new string[ArrowSlots.Max];

        private static float WidthOf(int cells) => Mathf.Max(1, cells) * (Cell + Gap) - Gap;

        [HarmonyPatch(typeof(Hud), "Awake")]
        [HarmonyPostfix]
        private static void Hud_Awake_Postfix(Hud __instance)
        {
            try
            {
                Build(__instance);
            }
            catch (Exception ex)
            {
                Log.LogWarning("Hall of Arms: could not build the pouch and quiver bars (non-fatal). " + ex.Message);
            }
        }

        private static void Build(Hud hud)
        {
            Transform root = hud.m_rootObject != null ? hud.m_rootObject.transform : null;
            if (root == null) return;
            TMP_Text sample = hud.m_hoverName;

            foreach (Bar bar in Bars) BuildBar(bar, root, sample);
        }

        private static void BuildBar(Bar bar, Transform root, TMP_Text sample)
        {
            bar.Root = NewRect(bar.Name, root);
            bar.Id = root.name + "/" + bar.Name;
            bar.Target = null;
            bar.Open = bar.Max;
            bar.Root.anchorMin = bar.Root.anchorMax = new Vector2(0f, 1f);
            bar.Root.pivot = new Vector2(0f, 1f);
            bar.Root.anchoredPosition = bar.Home;
            bar.Root.sizeDelta = new Vector2(WidthOf(bar.Max), Cell);

            for (int i = 0; i < bar.Max; i++)
            {
                RectTransform cell = NewRect(bar.CellName + (i + 1), bar.Root);
                cell.anchorMin = cell.anchorMax = new Vector2(0f, 1f);
                cell.pivot = new Vector2(0f, 1f);
                cell.anchoredPosition = new Vector2(i * (Cell + Gap), 0f);
                cell.sizeDelta = new Vector2(Cell, Cell);
                Image well = cell.gameObject.AddComponent<Image>();
                well.sprite = NorseArt.Socket();
                well.type = Image.Type.Sliced;
                well.raycastTarget = false;
                bar.Cells[i] = cell;
                bar.Wells[i] = well;

                // The rim of the stack in use: the panel's own drag glow in gold, under the icon so it frames it and does not wash it.
                bar.Marks[i] = null;
                if (!bar.Keys)
                {
                    RectTransform mr = NewRect("VikingOS in use", cell);
                    mr.anchorMin = Vector2.zero;
                    mr.anchorMax = Vector2.one;
                    mr.offsetMin = new Vector2(-2f, -2f);
                    mr.offsetMax = new Vector2(2f, 2f);
                    Image mark = mr.gameObject.AddComponent<Image>();
                    mark.sprite = NorseArt.Glow();
                    mark.type = Image.Type.Sliced;
                    mark.color = NorseArt.Gold;
                    mark.raycastTarget = false;
                    mark.enabled = false;
                    bar.Marks[i] = mark;
                }

                RectTransform ir = NewRect("VikingOS icon", cell);
                ir.anchorMin = Vector2.zero;
                ir.anchorMax = Vector2.one;
                ir.offsetMin = new Vector2(7f, 7f);
                ir.offsetMax = new Vector2(-7f, -7f);
                bar.Icons[i] = ir.gameObject.AddComponent<Image>();
                bar.Icons[i].preserveAspect = true;
                bar.Icons[i].raycastTarget = false;

                bar.Counts[i] = Text(cell, sample, 13f, TextAlignmentOptions.BottomRight, Color.white, new Vector2(2f, 1f));
                bar.KeyTexts[i] = bar.Keys ? Text(cell, sample, 11f, TextAlignmentOptions.TopLeft, NorseArt.Gold, new Vector2(4f, 2f)) : null;
                if (bar.Keys) _keysDirty = true;   // new labels: their names are written on the next refresh
                bar.Stacks[i] = int.MinValue;
            }
            bar.Root.gameObject.SetActive(false);
        }

        // From Plugin.LateUpdate, after the layout engine has written this frame's positions.
        public static void LateUpdate()
        {
            Player p = Player.m_localPlayer;
            bool show = p != null && ArmsEngine.CurrentPlayer == p && ArmsEngine.PlayerBox != null && !p.IsDead()
                        && (Configuration.ConfigManager.hallOfArmsPanel?.Value ?? true);

            if (Pouch.Root != null) RefreshPouch(show);
            if (Quiver.Root != null) RefreshQuiver(show, p);

            PumpClaim();
        }

        private static void RefreshPouch(bool show)
        {
            Bar bar = Pouch;
            if (bar.Root.gameObject.activeSelf != show) bar.Root.gameObject.SetActive(show);
            if (!show) return;

            var keys = Configuration.ConfigManager.hallOfArmsQuickKeys;
            if (_keyTexts == null || _keyTexts.Length != bar.Max) { _keyTexts = new string[bar.Max]; _keysDirty = true; }
            if (!_keysWatched && keys != null)
            {
                // The key names are made again only when a key setting changes (0.13.0, D3.6: Short made two strings and an enumerator per
                // slot on every frame, about 340 bytes a frame for the collector in the client rig's cycles).
                _keysWatched = true;
                foreach (var k in keys) if (k != null) k.SettingChanged += (_, __) => _keysDirty = true;
            }
            if (_keysDirty)
            {
                _keysDirty = false;
                for (int i = 0; i < bar.Max; i++)
                {
                    _keyTexts[i] = keys != null && i < keys.Length && keys[i] != null ? Short(keys[i].Value) : "";
                    if (bar.KeyTexts[i] != null) bar.KeyTexts[i].text = _keyTexts[i];
                }
            }
            for (int i = 0; i < bar.Max; i++) ShowItem(bar, i, QuickSlots.ItemIn(i));
        }

        private static string[] _keyTexts;
        private static bool _keysDirty = true, _keysWatched;

        private static void RefreshQuiver(bool show, Player p)
        {
            Bar bar = Quiver;
            int open = show ? Mathf.Clamp(ArrowSlots.Count, 0, bar.Max) : 0;
            bool visible = open > 0;
            if (bar.Root.gameObject.activeSelf != visible) bar.Root.gameObject.SetActive(visible);
            if (!visible) return;

            if (bar.Open != open)
            {
                bar.Open = open;
                for (int i = 0; i < bar.Max; i++) bar.Cells[i].gameObject.SetActive(i < open);
            }

            // The box is as wide as the cells showing. Checked every frame, not only when the count changes: the engine measured the
            // box at whatever count was open then, and a reset in F10 writes that measured size back. A box resize made in F10 (the
            // engine's size channel) is added on top, as it is for any element. The position never needs this: the bar hangs from its
            // top-left corner, so it grows to the right and its place is the same at every count.
            Vector2 size = new Vector2(WidthOf(open), Cell);
            Layout.LayoutTarget target = TargetOf(bar);
            if (target != null) size += Layout.LayoutEngine.GetSize(target);
            size = new Vector2(Mathf.Max(size.x, 12f), Mathf.Max(size.y, 12f));
            if (bar.Root.sizeDelta != size) bar.Root.sizeDelta = size;

            // Vanilla's own answer to "which arrows is the bow using" (Humanoid.m_ammoItem: set by a right-click, or by the first shot).
            ItemDrop.ItemData inUse = p.GetAmmoItem();
            for (int i = 0; i < open; i++)
            {
                ItemDrop.ItemData item = ArrowIn(i);
                ShowItem(bar, i, item);
                bool marked = item != null && item == inUse;
                if (bar.Marks[i].enabled != marked) bar.Marks[i].enabled = marked;
            }
        }

        private static void ShowItem(Bar bar, int i, ItemDrop.ItemData item)
        {
            Sprite icon = item?.GetIcon();
            bar.Icons[i].sprite = icon;
            bar.Icons[i].enabled = icon != null;

            int stack = item != null && item.m_shared.m_maxStackSize > 1 ? item.m_stack : -1;
            if (bar.Stacks[i] == stack) return;
            bar.Stacks[i] = stack;
            bar.Counts[i].text = stack >= 0 ? stack.ToString() : "";
        }

        // What sits in an arrow slot: found the way QuickSlots.ItemIn finds a quick slot's item.
        private static ItemDrop.ItemData ArrowIn(int index)
        {
            Player p = ArmsEngine.CurrentPlayer;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            if (p == null || box == null) return null;

            string key = ArrowKeys[index] ?? (ArrowKeys[index] = ArrowSlots.KeyOf(index));
            if (!box.Cells.TryGet(key, out int cell)) return null;
            Vector2i pos = box.PosOf(cell);
            return p.GetInventory().GetItemAt(pos.x, pos.y);
        }

        private static string Short(BepInEx.Configuration.KeyboardShortcut k)
        {
            foreach (KeyCode m in k.Modifiers) if (m == KeyCode.LeftAlt || m == KeyCode.RightAlt) return "Alt " + k.MainKey;
            return k.MainKey.ToString();
        }

        // ---- the engine's handle on a bar ------------------------------------------------------------------------------------------

        // The layout target for a bar: the same object the F10 editor drags. Kept with its index and checked by reference, because a
        // re-discovery (the Hall of Arms panel building on the first inventory open, Element Depth changing) replaces every target, and
        // LayoutSnap leaves the dragged element out of its guides by reference: a stale one would make the bar snap to itself.
        private static Layout.LayoutTarget TargetOf(Bar bar)
        {
            IReadOnlyList<Layout.LayoutTarget> all = Layout.LayoutEngine.Targets;
            if (bar.Target != null && bar.TargetIndex < all.Count && ReferenceEquals(all[bar.TargetIndex], bar.Target)) return bar.Target;

            bar.Target = null;
            if (bar.Id == null) return null;
            for (int i = 0; i < all.Count; i++)
            {
                if (!string.Equals(all[i].Id, bar.Id, StringComparison.Ordinal)) continue;
                bar.Target = all[i];
                bar.TargetIndex = i;
                break;
            }
            return bar.Target;
        }

        // Where a bar is on screen, in IMGUI coordinates (top-left origin), and what one screen pixel is worth in the engine's units.
        // False while the bar is hidden, not yet discovered, or parked off screen with the rest of the HUD.
        private static bool TryGetGuiRect(Bar bar, out Rect gui, out Vector2 unitsPerPixel)
        {
            gui = default;
            unitsPerPixel = Vector2.one;
            if (bar.Root == null || !bar.Root.gameObject.activeInHierarchy) return false;

            Layout.LayoutTarget target = TargetOf(bar);
            if (target == null || !Layout.LayoutEngine.TryGetScreenRect(target, out Rect box, out unitsPerPixel)) return false;

            gui = new Rect(box.x, Screen.height - box.yMax, box.width, box.height);
            return true;
        }

        // ---- dragging a bar with the mouse ------------------------------------------------------------------------------------------

        private static Bar _drag;                          // the bar a drag owns, or null
        private static Layout.LayoutTarget _dragTarget;
        private static Vector2 _dragStartMouse;
        private static Rect _dragStartRect;                // its GUI rect when the drag began
        private static Vector2 _dragStartOffset;           // its engine offset when the drag began
        private static Vector2 _dragUnits;
        private static bool _dragMoved;
        private static int _dragUpFrames;                  // frames the button has been up with the drag still open (see PumpClaim)

        private static bool _claimed;                      // our BlocksGameInput token
        private static int _hoverFrame = -100;             // the last frame the pointer rested on a bar while the player was typing
        private static int _pumpFrame;                     // the last frame PumpClaim ran
        private static bool _warned;

        private static readonly List<RaycastResult> _hits = new List<RaycastResult>();

        // From Plugin.OnGUI, straight after the HUD widgets: a widget lying over a bar takes the press first (it is IMGUI and drawn
        // above everything uGUI), and its e.Use() is what keeps two drags from starting on one press.
        public static void OnGUI()
        {
            try
            {
                Event e = Event.current;
                if (e == null) return;

                // PumpClaim has not run for several frames (something upstream in LateUpdate is failing): a claim nothing renews
                // must not stand, because a standing one is a player who cannot act with nothing on screen to say why.
                if ((_claimed || _drag != null) && Time.frameCount - _pumpFrame > 2) Abort();

                if (_drag != null) PumpDrag(e);

                // The conditions HudWidgets grabs under: a pointer the player can aim, and a HUD that is on screen. The editor is the
                // one addition: with F10 open the bars are its elements like any other, and it does the dragging.
                if (!Cursor.visible || Layout.LayoutEditor.Active || Hud.instance == null || Hud.IsUserHidden()) return;

                bool press = _drag == null && e.type == EventType.MouseDown && e.button == 0;
                bool paint = e.type == EventType.Repaint;
                if (!press && !paint) return;

                bool themed = false;
                for (int i = 0; i < Bars.Length; i++)
                {
                    Bar bar = Bars[i];
                    if (!TryGetGuiRect(bar, out Rect r, out _)) continue;

                    if (press && r.Contains(e.mousePosition) && CanGrab(bar, e.mousePosition) && Begin(bar, e.mousePosition))
                    {
                        Hold(true);
                        e.Use();
                        press = false;
                    }

                    if (!paint) continue;

                    // The cue HudWidgets gives (DrawShell): a faint outline while the bar can be grabbed, so the grab bounds are
                    // discoverable, and nothing at all in ordinary play. Brighter on the bar being dragged.
                    if (!themed)
                    {
                        Configuration.ConfigManager.ApplyTheme();
                        themed = true;
                    }
                    GiltFrameTheme.DrawOutline(r, GiltFrameTheme.Metal(bar == _drag ? 0.85f : 0.35f), 1f);
                }

                // Drawn here for the reason HudWidgets draws its own: the editor is not running, so nothing else would show the guide
                // the bar just landed on.
                if (paint && _drag != null) Layout.LayoutSnap.DrawGuides();
            }
            catch (Exception ex)
            {
                Abort();
                if (!_warned)
                {
                    _warned = true;
                    Log.LogWarning("Hall of Arms: dragging the pouch and quiver bars failed (non-fatal, they stay where they are). " + ex);
                }
            }
        }

        // A press on a bar starts a drag only where it would do nothing anywhere else.
        private static bool CanGrab(Bar bar, Vector2 mouse)
        {
            // No baseline yet (the bar has only just appeared): the engine would have nothing to add an offset to.
            Layout.LayoutTarget target = TargetOf(bar);
            if (target == null || !Layout.LayoutEngine.IsMeasured(target)) return false;

            // The chat strip, the pickers, the trade and quest windows: IMGUI, drawn after this and so above the bars. Their press.
            if (ChatOverhaul.ChatOverhaulWindow.OverOwnChrome(mouse)) return false;

            // An item is being carried: this click is vanilla's, to put it down or to drop it.
            InventoryGui gui = InventoryGui.instance;
            if (gui != null && gui.m_dragGo != null) return false;

            return PressIsFree(bar, mouse);
        }

        // Asks uGUI what this press lands on, with the bar's own wells counted for the length of the one question (they are never
        // raycast targets otherwise). Two things must hold:
        //   - nothing is drawn over the bar at this point (the inventory panel, the Hall window): a press there is aimed at what
        //     the player sees, not at a bar underneath it;
        //   - what uGUI will give the press to does nothing with it. The bar's graphics are not targets, so the press goes to
        //     whatever lies behind: an inventory cell or a button there would act on it as well, and then the click is theirs
        //     alone and no drag starts. That is what keeps a bar drag from also picking up an item.
        // The one thing let through is the inventory screen's backdrop (InventoryGui.m_dropButton): it covers the whole screen
        // while the inventory is open, it is invisible, and all it does with a click is drop the carried item, of which there is
        // none (CanGrab).
        private static bool PressIsFree(Bar bar, Vector2 mouse)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return true;

            var pointer = new PointerEventData(es) { position = new Vector2(mouse.x, Screen.height - mouse.y) };

            Probe(bar, true);
            try
            {
                es.RaycastAll(pointer, _hits);
            }
            finally
            {
                Probe(bar, false);
            }

            InventoryGui gui = InventoryGui.instance;
            Transform backdrop = gui != null && gui.m_dropButton != null ? gui.m_dropButton.transform : null;

            bool reachedBar = false;
            GameObject taker = null;        // what uGUI gives the press to: the first thing hit that is not the bar
            bool free = true;

            for (int i = 0; i < _hits.Count; i++)
            {
                GameObject go = _hits[i].gameObject;
                if (go == null) continue;

                if (go.transform.IsChildOf(bar.Root))
                {
                    reachedBar = true;
                    if (taker != null) break;
                    continue;
                }

                // In front of the bar, and not the backdrop: the bar is covered here. (In a gap between two cells the bar itself is
                // never hit, so anything behind a gap reads as covering it and that press is refused: the safe side.)
                if (!reachedBar && !(backdrop != null && go.transform.IsChildOf(backdrop)))
                {
                    free = false;
                    break;
                }

                if (taker == null) taker = go;
                if (reachedBar) break;
            }
            _hits.Clear();

            if (!free) return false;
            if (taker == null) return true;

            GameObject handler = ExecuteEvents.GetEventHandler<IPointerDownHandler>(taker);
            if (handler == null) handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(taker);
            if (handler == null) handler = ExecuteEvents.GetEventHandler<IBeginDragHandler>(taker);
            if (handler == null) handler = ExecuteEvents.GetEventHandler<IDragHandler>(taker);
            if (handler == null) return true;

            return backdrop != null && handler.transform.IsChildOf(backdrop);
        }

        private static void Probe(Bar bar, bool on)
        {
            for (int i = 0; i < bar.Max; i++)
            {
                if (bar.Wells[i] != null) bar.Wells[i].raycastTarget = on;
            }
        }

        // Begin, Move and End are the whole drag; the mouse (PumpDrag) and the test hook (TestDrag) both go through them.
        private static bool Begin(Bar bar, Vector2 mouse)
        {
            Layout.LayoutTarget target = TargetOf(bar);
            if (target == null || !Layout.LayoutEngine.IsMeasured(target)) return false;
            if (!TryGetGuiRect(bar, out Rect rect, out Vector2 unitsPerPixel)) return false;

            _drag = bar;
            _dragTarget = target;
            _dragStartMouse = mouse;
            _dragStartRect = rect;
            _dragStartOffset = Layout.LayoutEngine.GetOffset(target);
            _dragUnits = unitsPerPixel;
            _dragMoved = false;
            _dragUpFrames = 0;

            // Guides are gathered once, from where things are now, with the bar itself left out (LayoutSnap's header says why).
            Layout.LayoutSnap.Build(target, null);
            return true;
        }

        private static void Move(Vector2 mouse, bool snap)
        {
            if (_drag == null) return;

            // The object was rebuilt under the drag and the engine has not measured the new one: nothing is written until it has.
            if (!Layout.LayoutEngine.IsMeasured(_dragTarget)) return;

            // Travel is measured from where the drag STARTED, never frame to frame, so a snap correction is not fed back into the
            // next frame's input (the rule LayoutSnap and the editor's own drag follow).
            Vector2 travel = mouse - _dragStartMouse;

            Layout.LayoutSnap.Clear();
            if (snap)
            {
                travel += Layout.LayoutSnap.ForBox(new Rect(_dragStartRect.x + travel.x, _dragStartRect.y + travel.y,
                    _dragStartRect.width, _dragStartRect.height));
            }

            // Snap first, then keep it on screen, as the HUD widgets do: the screen edges are guides too, so the two agree there.
            float x = Mathf.Clamp(_dragStartRect.x + travel.x, 0f, Mathf.Max(0f, Screen.width - _dragStartRect.width));
            float y = Mathf.Clamp(_dragStartRect.y + travel.y, 0f, Mathf.Max(0f, Screen.height - _dragStartRect.height));
            travel = new Vector2(x - _dragStartRect.x, y - _dragStartRect.y);

            // The engine's own offset channel, the one F10 writes: x straight through, y turned over (GUI space grows downward,
            // anchoredPosition upward). The engine puts the bar there on its next pass.
            Vector2 wanted = _dragStartOffset + new Vector2(travel.x * _dragUnits.x, -travel.y * _dragUnits.y);
            Vector2 step = wanted - Layout.LayoutEngine.GetOffset(_dragTarget);
            if (step == Vector2.zero) return;

            Layout.LayoutEngine.Nudge(_dragTarget, step);
            _dragMoved = true;
        }

        private static void End()
        {
            bool moved = _dragMoved;
            _drag = null;
            _dragTarget = null;
            _dragMoved = false;
            _dragUpFrames = 0;

            Layout.LayoutSnap.Clear();
            Hold(false);

            // Only now does anything reach layout.json, and only if the bar moved: a press and release in place saves nothing.
            if (moved) Layout.LayoutEngine.Commit();
        }

        private static void PumpDrag(Event e)
        {
            // The pointer went back to the camera, or F10 opened over the drag: the bar stays where it had got to.
            if (!Cursor.visible || Layout.LayoutEditor.Active)
            {
                End();
                return;
            }

            if (e.type == EventType.MouseDrag && e.button == 0)
            {
                Move(e.mousePosition, Layout.LayoutSnap.Wanted(e));
                e.Use();
            }
            else if (e.button == 0 && (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp))
            {
                // rawType as well: a release another handler used first is still the end of this drag.
                bool ours = e.type == EventType.MouseUp;
                End();
                if (ours) e.Use();
            }
        }

        // ---- standing the game down for the length of a drag -----------------------------------------------------------------------

        // While a drag is open the pointer stays free and the game does not read the mouse (UIFocus's header: using the IMGUI event
        // tells the game nothing). With the inventory open vanilla already does both; the case this is for is a drag begun while
        // TYPING IN CHAT, where the press itself ends the chat's focus (Chat.Update) and with it the free pointer and the cover.
        private static void Hold(bool on)
        {
            UIFocus.SetWantsCursor(FocusId, on);
            SetClaim(on);
        }

        private static void SetClaim(bool on)
        {
            if (_claimed == on) return;
            _claimed = on;
            UIFocus.SetBlocksGameInput(FocusId, on);
        }

        private static void Abort()
        {
            _drag = null;
            _dragTarget = null;
            _dragMoved = false;
            _dragUpFrames = 0;
            _hoverFrame = -100;
            _claimed = false;
            UIFocus.SetWantsCursor(FocusId, false);
            UIFocus.SetBlocksGameInput(FocusId, false);
        }

        // Once a frame, from LateUpdate. Every claim made here is recomputed from scratch each time it runs, so nothing latches.
        private static void PumpClaim()
        {
            try
            {
                _pumpFrame = Time.frameCount;

                if (_drag != null)
                {
                    // A drag is closed by a MouseUp that OnGUI might never be shown, so it is bounded here by the button itself. Three
                    // frames of slack, because the button reads as up from the start of the frame whose OnGUI delivers the MouseUp.
                    bool gone = _drag.Root == null || !_drag.Root.gameObject.activeInHierarchy;
                    _dragUpFrames = Input.GetMouseButton(0) ? 0 : _dragUpFrames + 1;
                    if (gone || _dragUpFrames >= 3) End();
                }

                // Raised on HOVER and from here, not on the press from OnGUI, which is a frame too late (UIFocus, gotcha 3): the game
                // has read the button as an attack before any OnGUI sees it. Only while the player is typing in chat: that is the
                // one time a free pointer and a live game meet on one press (the press ends the chat's focus). With the inventory or
                // any other screen up, vanilla is already standing the game down and there is nothing to add. One frame of grace
                // carries the claim across the frame of the press itself, where the chat has just let go.
                bool hovering = Cursor.visible && !Layout.LayoutEditor.Active && ChatTyping() && OverABar(GuiMouse());
                if (hovering) _hoverFrame = Time.frameCount;

                SetClaim(_drag != null || Time.frameCount - _hoverFrame <= 1);
                UIFocus.SetWantsCursor(FocusId, _drag != null);
            }
            catch (Exception ex)
            {
                // Never leave a token standing on a failure.
                Abort();
                if (!_warned)
                {
                    _warned = true;
                    Log.LogWarning("Hall of Arms: the bars' input claim failed (non-fatal, released). " + ex);
                }
            }
        }

        // Vanilla's own Chat.HasFocus, spelt out: UIFocus postfixes that method to answer true while anyone holds a claim, ours
        // included, so asking it here would be asking ourselves. (The same lines, for the same reason, as LayoutEditor's.)
        private static bool ChatTyping()
        {
            Chat chat = Chat.instance;
            return chat != null
                   && chat.m_chatWindow != null
                   && chat.m_chatWindow.gameObject.activeInHierarchy
                   && chat.m_input != null
                   && chat.m_input.isFocused;
        }

        private static bool OverABar(Vector2 mouse)
        {
            for (int i = 0; i < Bars.Length; i++)
            {
                if (TryGetGuiRect(Bars[i], out Rect r, out _) && r.Contains(mouse)) return true;
            }
            return false;
        }

        private static Vector2 GuiMouse()
        {
            // Input.mousePosition is bottom-left origin; IMGUI rects are top-left origin.
            Vector3 p = Input.mousePosition;
            return new Vector2(p.x, Screen.height - p.y);
        }

        // ---- for the test driver ------------------------------------------------------------------------------------------------------

        private static Bar Find(string barName)
        {
            if (string.IsNullOrEmpty(barName)) return null;
            foreach (Bar bar in Bars)
            {
                if (bar.Name == barName || bar.Id == barName) return bar;
            }
            return null;
        }

        // Drags a bar by a number of screen pixels (x to the right, y DOWN, as a mouse drag reads in OnGUI) through the same Begin,
        // Move and End a real drag uses, in one call: the offset is in the engine and committed to layout.json when this returns, and
        // the RectTransform follows on the engine's next LateUpdate. No real mouse is involved, so CanGrab (pointer free, nothing
        // covering the bar) is not asked: TestCanGrab asks it. False when the bar is hidden, not yet measured by the engine, or a
        // drag is already open. The travel is kept on screen like a real drag's, so a delta past a screen edge comes up short.
        // Without `snap` the bar lands exactly `pixels` away; with it, guides within the snap distance pull it as they would the mouse.
        internal static bool TestDrag(string barName, Vector2 pixels, bool snap = false)
        {
            Bar bar = Find(barName);
            if (bar == null || _drag != null) return false;
            if (!TryGetGuiRect(bar, out Rect r, out _)) return false;
            if (!Begin(bar, r.center)) return false;

            Move(r.center + pixels, snap && Layout.LayoutSnap.Wanted(null));
            End();
            return true;
        }

        // Whether a left press in the middle of the bar's first cell would start a drag right now: every condition OnGUI applies.
        internal static bool TestCanGrab(string barName)
        {
            Bar bar = Find(barName);
            if (bar == null || _drag != null) return false;
            if (!Cursor.visible || Layout.LayoutEditor.Active || Hud.instance == null || Hud.IsUserHidden()) return false;
            if (!TryGetGuiRect(bar, out Rect r, out _)) return false;

            return CanGrab(bar, new Vector2(r.x + r.height * 0.5f, r.center.y));
        }

        // The bar's rect on screen in IMGUI coordinates (top-left origin), as the drag sees it. False while it is hidden.
        internal static bool TestRect(string barName, out Rect gui)
        {
            gui = default;
            Bar bar = Find(barName);
            return bar != null && TryGetGuiRect(bar, out gui, out _);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static TextMeshProUGUI Text(Transform parent, TMP_Text sample, float size, TextAlignmentOptions align, Color color, Vector2 inset)
        {
            RectTransform rt = NewRect("VikingOS text", parent);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = inset;
            rt.offsetMax = -inset;
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (sample != null) { t.font = sample.font; t.fontSharedMaterial = sample.fontSharedMaterial; }
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }
    }
}
