using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    internal enum HallLook
    {
        // Since 0.13.0 every value is drawn as Norse: the leather look was VALtimaOnline's UO art, removed on the owner's verdict.
        // Auto and Leather are kept so a config file that names them still loads.
        Auto,
        Norse,
        Leather
    }

    // The Hall of Arms panel inside the inventory screen. Its sockets ARE the inventory grid's own cells for the slot rows: each cell's
    // object is moved into its socket, so Valheim's own clicking, dragging, splitting, tooltips and right-click work there unchanged
    // (the grid finds a cell by its index in its own list, never by where it sits).
    //
    // Hierarchy, and what F10 sees (the walker skips anything whose name starts with "VikingOS"):
    //   root/Hall of Arms                                   the whole panel (movable, scalable)
    //     Hall of Arms - UO Body                            one container per arrangement, so F10 offsets are kept per arrangement
    //       Socket Helm, Socket Neck, ...                   each socket (named by SlotDef.Label, the English identifier, in every language)
    //       Figure, Plaque, Main Hand, Off Hand, Rune Stones, Stats
    //       VikingOS hall window chrome                     the Close button and the footer: on only while the panel is on its own (P)
    // Positions come from SlotMap once, when the arrangement or the set of slots changes (the container is rebuilt, so the layout
    // engine takes fresh baselines); every frame after that the layout engine owns them like any other element.
    //
    // The Compact arrangement is another panel altogether, under its own name, so F10 keeps the two apart:
    //   root/Hall of Arms Compact                           sockets only, at the bag's cell size, hung on the bag (see CompactSpot)
    //     Hall of Arms - Compact
    //       Socket Helm, ..., Rune Stones
    // The Preview arrangement (the default since 0.12.0) is that same panel with the live figure in a plain frame at its right.
    // It has no fixed size (as wide as its columns), no figure, plaque, hands, stats or title, and its pages open in a box outside it.
    internal static class HallOfArmsPanel
    {
        private const string PanelName = "Hall of Arms";
        private const string CompactPanelName = "Hall of Arms Compact";

        // What an object is renamed to on its way out, so nothing finds it by its old path in the frame it has left to live. The
        // layout engine's walker skips every name that starts with "VikingOS".
        private const string RetiredName = "VikingOS hall (retired)";

        private static RectTransform _panel;

        // Which of the two panels _panel is, and, for Compact, the plan (slots, look, the bag's cell size) it was sized and hung for.
        private static bool _compact;
        private static string _panelFor;

        // True from Retire until the next Build: the frame in which there is no panel. See Retire.
        private static bool _between;

        private static RectTransform _arrangement;
        private static RectTransform _spare;
        private static Image _bg;
        private static readonly List<Image> _knots = new List<Image>();
        private static TextMeshProUGUI _name, _subtitle, _stats, _satchelLabel, _pouchLabel;
        private static RawImage _preview;
        private static RectTransform _doll;
        private static Image _dollGlow;
        private static Hand _main, _off;
        private static string _builtFor;
        private static int _unplacedLogged = -1;
        private static TMP_FontAsset _font;
        private static Material _fontMaterial;
        private static readonly CharacterPreview _camera = new CharacterPreview();
        private static RectTransform _pageHost;

        // For the pages (HallPage): the game's font, and where a page opens (OpenPageHost, further down).
        internal static TMP_FontAsset Font => _font;
        internal static Material FontMaterial => _fontMaterial;
        internal static bool Leather => Look() == HallLook.Leather;

        // For UI.PanelFrame, which frames the bag and tells the share box where it may dock. Read only: nothing here moves or
        // builds anything.
        //   ShownPanel     the panel as it stands inside the inventory right now; null while it is hidden, away, or on its own (P).
        //   ShownCompact   which of the two panels that is.
        //   ShownPage      Compact only: the box of an open page, which hangs outside the panel (OpenPageHost); null otherwise.
        //   BetweenPanels  the one frame in which a panel has been taken away and its replacement is not built yet (Retire).
        internal static RectTransform ShownPanel =>
            _panel != null && !_standalone && _panel.gameObject.activeInHierarchy ? _panel : null;
        internal static bool ShownCompact => _compact;
        internal static RectTransform ShownPage =>
            _compact && !_standalone && _pageHost != null && _pageHost.childCount > 0 && _pageHost.gameObject.activeInHierarchy ? _pageHost : null;
        internal static bool BetweenPanels => _between;

        private sealed class Socket
        {
            public SlotDef Def;
            public RectTransform Root;
            public RectTransform Cell;     // where the grid's element goes
            public CanvasGroup Group;
            public Image Outline;
            public Image Glow;
            public Image Icon;        // the item, drawn by us when the panel is on its own (P); the grid's cell draws it in the inventory
            public float Size;        // the width the grid's cell is fitted to; 0 in Compact, where the cell keeps the size it has in the bag
            public string Hint;       // what goes in the slot, in words: the hover text (SlotHints)
        }

        private sealed class Hand
        {
            public RectTransform Root;
            public Image Icon;
            public Image Glow;
            public bool Left;
        }

        private static readonly Dictionary<string, Socket> _sockets = new Dictionary<string, Socket>(StringComparer.Ordinal);

        // Grid elements we moved: where they came from, so they can go back.
        private sealed class Moved
        {
            public Transform Parent;
            public Vector2 AnchorMin, AnchorMax, Pivot, Anchored;
            public Vector3 Scale;
        }

        private static readonly Dictionary<InventoryElement, Moved> _moved = new Dictionary<InventoryElement, Moved>();

        // ---- lifetime ------------------------------------------------------------------------------------------------------------

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        [HarmonyPostfix]
        private static void InventoryGui_Awake_Postfix(InventoryGui __instance)
        {
            // A new scene: the old objects died with the old InventoryGui.
            _panel = null;
            _standalone = false;
            _tooltipPrefab = null;
            _arrangement = null;
            _sockets.Clear();
            _moved.Clear();
            _knots.Clear();
            _builtFor = null;
            _panelFor = null;
            _plan = null;
            _underBag = false;
            _gutterFrames = 0;
            _between = false;
            _bagBoxes.Clear();
            _otherBoxes.Clear();
            _boxesAt = -1f;
            _driftFrames = 0;
            _redocks = 0;
            _prewarmStep = 0;
            _worldSince = -1f;
            Outlines.Clear();   // a new scene can bring another ObjectDB; the outlines are found again, a slice at a time (Outlines.Warm)
        }

        // The grid sizes its scroll content to the whole inventory, rows included; the rows' cells live in our sockets, so the bag's
        // panel would otherwise scroll into empty space. Kept up through the one frame between two panels (_between) as well: the
        // bag's first cell is what the Compact panel is hung level with, and it must not shift for a frame because the panel is away.
        [HarmonyPatch(typeof(InventoryGrid), "UpdateGui")]
        [HarmonyPostfix]
        private static void InventoryGrid_UpdateGui_Postfix(InventoryGrid __instance)
        {
            try
            {
                if ((_panel == null && !_between) || _standalone || InventoryGui.instance == null || __instance != InventoryGui.instance.m_playerGrid) return;
                if (!ArmsEngine.Governs(__instance.GetInventory(), out ArmsEngine.Box box)) return;
                __instance.m_gridRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, box.BagRows * __instance.m_elementSpace);
                HintEmptyCells(__instance, box);
            }
            catch (Exception)
            {
                // cosmetic only
            }
        }

        // The hover text of an EMPTY slot: its name and what goes there ("Helm: Your helmet goes here."). The well under each cell has
        // carried that tooltip since 0.11.0, but the grid's own cell lies over the well and takes the pointer, so nobody ever saw it
        // (owner, 2026-12-06: "runes are nice and all, but sometimes is hard to figure what should go where"). The words go on the
        // cell's own tooltip instead. Vanilla blanks an empty cell's tooltip every time it redraws the grid (InventoryGrid.UpdateGui),
        // so they are put back here, in the postfix of that very call: the cell is never left without them for the pointer to find.
        // A cell with an item in it keeps the item's own tooltip.
        private static void HintEmptyCells(InventoryGrid grid, ArmsEngine.Box box)
        {
            Inventory inv = grid.GetInventory();
            if (inv == null || _sockets.Count == 0) return;
            int width = inv.GetWidth();
            foreach (Socket s in _sockets.Values)
            {
                if (!box.Cells.TryGet(s.Def.Key, out int cell)) continue;
                Vector2i pos = box.PosOf(cell);
                if (inv.GetItemAt(pos.x, pos.y) != null) continue;
                InventoryElement element = grid.GetElement(pos.x, pos.y, width);
                if (element == null || element.m_tooltip == null) continue;
                element.m_tooltip.m_topic = s.Def.DisplayLabel;   // the name in the player's language (Label is the English identifier)
                element.m_tooltip.m_text = s.Hint ?? "";
            }
        }

        private static bool Wanted =>
            ArmsEngine.Wanted && ArmsEngine.PlayerBox != null && ArmsEngine.CurrentPlayer == Player.m_localPlayer
            && Configuration.ConfigManager.hallOfArmsPanel != null && Configuration.ConfigManager.hallOfArmsPanel.Value;

        // Called from Plugin.LateUpdate, after the layout engine.
        public static void LateUpdate()
        {
            try
            {
                InventoryGui gui = InventoryGui.instance;
                if (gui == null) return;

                // The outlines of empty sockets are found here, a slice of ObjectDB a frame, from the first frame in a world, so the first
                // opening of the inventory finds them ready (0.13.0, the hitch: they used to be found on the opening frames themselves).
                if (Wanted && Player.m_localPlayer != null) Outlines.Warm();

                if (!Wanted)
                {
                    _between = false;
                    if (_panel != null && _panel.gameObject.activeSelf) Hide(gui);
                    return;
                }

                // The Compact panel and the figure panel are two objects (another size, another place, another name): one built for
                // the other kind goes, and the next frame builds the right one.
                ArmsPreset preset = Configuration.ConfigManager.hallOfArmsArrangement?.Value ?? ArmsPreset.UoBody;
                if (_panel != null && _compact != IsCompact(preset))
                {
                    Retire(gui);
                    return;
                }

                if (_panel == null) Build(gui, preset);
                if (_panel == null) return;
                if (!_panel.gameObject.activeSelf) _panel.gameObject.SetActive(true);

                Player p = Player.m_localPlayer;
                bool alone = HallOfArmsWindow.Open;
                if (alone != _standalone) SetStandalone(gui, alone);

                if (!alone && !InventoryGui.IsVisible())
                {
                    _redocks = 0;
                    _shownSince = -1f;
                    _surveyedSettled = false;
                    Prewarm(gui, p, preset);
                    return;
                }
                if (_shownSince < 0f)
                {
                    _shownSince = Time.unscaledTime;
                    // THE OPENING FRAME IS NOT A SURVEY FRAME (0.13.0, the hitch): the half-second timer has always run out while the
                    // inventory was shut, so it used to fire on the very frame it opened. The plan from the last opening stands until
                    // the opening has settled (OpenSettled), when it is surveyed once anyway; a change to the slots still marks it dirty.
                    _nextSurvey = Time.unscaledTime + SurveyEvery;
                }

                long prof = FrameProfiler.Mark();
                if (!RebuildIfChanged(gui, CurrentPlan(gui, preset))) return;
                FrameProfiler.Lap(FrameProfiler.Section.HallSurvey, ref prof);
                if (!alone)
                {
                    if (_compact && Redock(gui))
                    {
                        Diagnostics.Trace(() => $"Hall of Arms panel redocked (frame {Time.frameCount}, redock {_redocks})");
                        return;
                    }
                    FrameProfiler.Lap(FrameProfiler.Section.HallRedock, ref prof);
                    KeepBelowDialogs(gui);
                    AdoptCells(gui, p);
                    FrameProfiler.Lap(FrameProfiler.Section.HallAdopt, ref prof);
                }
                Refresh(gui, p);
                FrameProfiler.Lap(FrameProfiler.Section.HallRefresh, ref prof);
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms panel failed this frame (non-fatal). " + ex);
            }
        }

        private static bool _standalone;

        // THE FIRST OPENING, MADE READY WHILE THE INVENTORY IS SHUT (0.13.0, the hitch: run 20261213-142818 put VikingOS's share of
        // the first opening after world entry at 45.73 ms, HallSurvey 18.53 - which includes building the arrangement in
        // RebuildIfChanged - and HallRefresh 17.54, the first refresh of every new socket, text and icon). Once per world, after the
        // player has been in it PrewarmAfter seconds: one shut frame surveys and builds the arrangement, the next refreshes it, so
        // the opening finds both done. What can only be measured against the OPEN bag (Compact's gutter and figure width) is still
        // measured when the opening settles, as before; a guess made while shut that turns out wrong is rebuilt then, and the client
        // rig counts that as a retire.
        private const float PrewarmAfter = 2f;
        private static int _prewarmStep;          // 0 not yet, 1 built, 2 refreshed (done for this world)
        private static float _worldSince = -1f;

        private static void Prewarm(InventoryGui gui, Player p, ArmsPreset preset)
        {
            if (_prewarmStep >= 2 || p == null || _panel == null) return;
            if (_worldSince < 0f) { _worldSince = Time.unscaledTime; return; }
            if (Time.unscaledTime - _worldSince < PrewarmAfter) return;

            long prof = FrameProfiler.Mark();
            if (_prewarmStep == 0)
            {
                if (RebuildIfChanged(gui, CurrentPlan(gui, preset))) _prewarmStep = 1;   // false: a retire or a half-built panel, tried again next frame
                FrameProfiler.Lap(FrameProfiler.Section.HallSurvey, ref prof);
                Diagnostics.Trace(() => "Hall of Arms panel: arrangement built ahead, the inventory shut");
                return;
            }
            Refresh(gui, p);
            FrameProfiler.Lap(FrameProfiler.Section.HallRefresh, ref prof);
            _prewarmStep = 2;
        }

        // THE PLAN IS NOT SURVEYED EVERY FRAME (0.13.0, the hitch's second cost). Survey allocates (two lists, a joined signature, the
        // look key) and measures the bag; run every frame the inventory was open it showed as 5 gen-2 collections in 20 open/close
        // cycles against the game's own 2 (client runs 20261213-105304 and -111706). The plan only changes when the slots change
        // (ArmsEngine.Changed), the arrangement changes, the opening has just settled, or the bag's surroundings move - so it is
        // surveyed then, and otherwise every SurveyEvery seconds.
        private const float SurveyEvery = 0.5f;
        private static float _nextSurvey;
        private static bool _surveyDirty = true, _surveyedSettled, _subscribed;

        private static Plan CurrentPlan(InventoryGui gui, ArmsPreset preset)
        {
            if (!_subscribed)
            {
                _subscribed = true;
                ArmsEngine.Changed += () => _surveyDirty = true;
            }
            bool settled = OpenSettled(gui);
            if (_plan == null || _plan.Preset != preset || _surveyDirty || Time.unscaledTime >= _nextSurvey || (settled && !_surveyedSettled))
            {
                _surveyDirty = false;
                _nextSurvey = Time.unscaledTime + SurveyEvery;
                if (settled) _surveyedSettled = true;
                return Survey(gui, preset);
            }
            return _plan;
        }

        // The two arrangements that hang on the bag at its own cell size.
        private static bool IsCompact(ArmsPreset preset) => preset == ArmsPreset.Compact || preset == ArmsPreset.Preview;

        // ---- the window's own chrome (menus schema v2 rule 6) ---------------------------------------------------------------------
        //
        // On its own (P) the panel is a window, and a window shows how it closes: a Close button and a one-line footer, in a box that
        // hangs just under the panel's bottom edge (above its top edge when the screen has no room below). It is a child of the
        // arrangement container, so it is rebuilt with it (a new look, a new set of slots, a new language) and follows the panel when
        // the layout engine moves or scales it; it is switched on only while the panel is standalone. It lies outside every box SlotMap
        // lays out (the panel's size is untouched; the layout test compares exact boxes) and every object in it is named "VikingOS ...",
        // so the layout engine's walker skips it.
        private const float ChromeMinW = 190f, ChromeH = 62f, ChromeGap = 6f;
        private static RectTransform _chrome;
        private static bool _chromeUp;   // True while it hangs above the panel's top edge instead of below the bottom one.

        // For a test driver: the chrome, while it is on screen (the panel is standalone); null otherwise. Its children are
        // "VikingOS hall window chrome bg", "VikingOS button hall window close" (with the text "Close") and "VikingOS hall window footer".
        internal static RectTransform WindowChrome => _chrome != null && _chrome.gameObject.activeInHierarchy ? _chrome : null;

        private static void BuildWindowChrome(RectTransform host)
        {
            bool leather = Look() == HallLook.Leather;
            float w = Mathf.Max(ChromeMinW, _panel.sizeDelta.x);

            _chrome = NewRect("VikingOS hall window chrome", host);
            _chrome.anchorMin = _chrome.anchorMax = new Vector2(0.5f, 0f);
            _chrome.pivot = new Vector2(0.5f, 1f);
            _chrome.anchoredPosition = new Vector2(0f, -ChromeGap);
            _chrome.sizeDelta = new Vector2(w, ChromeH);
            _chromeUp = false;

            Image bg = NewImage("VikingOS hall window chrome bg", _chrome, leather ? null : NorseArt.Slim(), true);
            bg.type = Image.Type.Sliced;
            Stretch(bg.rectTransform);
            if (leather) bg.color = new Color(0.91f, 0.85f, 0.7f, 0.97f);

            // The same stone buttons the pages use; the word sizes itself down to its button in a longer language.
            Button close = HallPage.Button(_chrome, (w - 88f) / 2f, 8f, 88f, 24f, VosText.L("vos_ui_close"), HallOfArmsWindow.Close, "hall window close");
            Tooltip(close.gameObject, VosText.L("vos_ui_close"), VosText.L("vos_ui_close_tip"));

            TextMeshProUGUI footer = HallPage.Text(_chrome, 8f, 38f, w - 16f, 18f, 12f, TextAlignmentOptions.Center, HallPage.Ink(false),
                VosText.L("vos_hall_footer", HallOfArmsWindow.KeyName()));
            footer.gameObject.name = "VikingOS hall window footer";
            HallPage.Fit(footer, wrap: true);

            _chrome.gameObject.SetActive(_standalone);
        }

        // Below the panel's bottom edge, or above its top edge when the screen ends first. Looked at every frame the panel is
        // standalone (it may have been moved), and the box is only touched when the side changes.
        private static void PlaceChrome()
        {
            if (_chrome == null || _panel == null || !(_panel.parent is RectTransform parent)) return;
            Rect screen = parent.rect, box = RectIn(parent, _panel);
            float need = (ChromeGap + ChromeH) * Mathf.Max(0.01f, Mathf.Abs(_panel.localScale.x));
            bool below = box.yMin - need >= screen.yMin + ScreenMargin;
            bool above = box.yMax + need <= screen.yMax - ScreenMargin;
            bool up = !below && above;
            if (up == _chromeUp) return;

            _chromeUp = up;
            _chrome.anchorMin = _chrome.anchorMax = new Vector2(0.5f, up ? 1f : 0f);
            _chrome.pivot = new Vector2(0.5f, up ? 0f : 1f);
            _chrome.anchoredPosition = new Vector2(0f, up ? ChromeGap : -ChromeGap);
        }

        // The dialogs that open over the inventory (Skills, Trophies, Achievements, the Compendium, item variants, the split box) are
        // children of the same inventory root as this panel, each with its own full-screen darkening layer. The panel is built long
        // after them, so as the LAST child it was drawn on top of every one: the Hall of Arms stayed lit over an open Skills page, as
        // if the inventory were stuck open (0.11.3 report). It now sits just under the first of them in the draw order, which is
        // still above the bag, the chest, the info and the crafting panels. Looked at every frame (a handful of index reads): Unity
        // gives no event for a sibling being added, and another mod may hang a dialog of its own here later.
        private static void KeepBelowDialogs(InventoryGui gui)
        {
            Transform root = gui.m_inventoryRoot;
            if (root == null || _panel == null || _panel.parent != root) return;

            int first = int.MaxValue;
            Under(root, gui.m_skillsDialog, ref first);
            Under(root, gui.m_textsDialog, ref first);
            Under(root, gui.m_variantDialog, ref first);
            Under(root, gui.m_splitDialog, ref first);
            Under(root, gui.m_achievementsPanel, ref first);
            Under(root, gui.m_trophiesPanel != null ? gui.m_trophiesPanel.transform : null, ref first);

            // A Compact panel with a gutter (see MeasureGutter) reaches back over the bag's wood, and the bag's roundels stand on its
            // oak: the roundels are children of the bag, so the panel is drawn BEFORE the bag (just under it, and above everything
            // that is before it today: the full-screen backdrop, the drop button), and the bag, roundels and all, is drawn over the
            // gutter. Nothing of the bag lies over the columns (they start right of the roundels), and the panels after the bag
            // (chest, info, crafting) are the ones CompactSpot keeps clear of the columns. The rule only ever moves the panel DOWN,
            // like the dialogs' rule below (the lower of the two wins), so the two cannot fight; it moves it back to the top only
            // when it stops applying (_underBag): while a page is open, because the page hangs outside the panel and, from under the
            // bag, would be drawn beneath the crafting and info panels it may lie over; and in the window (P).
            int bag = BranchIndex(root, gui.m_player);
            bool pageOpen = _pageHost != null && _pageHost.childCount > 0;
            bool underBag = _compact && !_standalone && _plan != null && _plan.Map.Gutter > 0f && bag >= 0 && !pageOpen;
            if (!underBag && _underBag)
            {
                _underBag = false;
                _panel.SetAsLastSibling();
            }
            if (underBag)
            {
                _underBag = true;
                first = Mathf.Min(first, bag);
            }

            if (first != int.MaxValue && _panel.GetSiblingIndex() > first) _panel.SetSiblingIndex(first);
        }

        // Whether the panel sits under the bag in the draw order (KeepBelowDialogs).
        private static bool _underBag;

        // The index, among root's children, of the child that holds this rect; -1 when it is not under root (or is the panel).
        private static int BranchIndex(Transform root, Component member)
        {
            Transform t = member != null ? member.transform : null;
            while (t != null && t.parent != root) t = t.parent;
            return t == null || t == _panel ? -1 : t.GetSiblingIndex();
        }

        // The index, among root's children, of the child that holds this dialog (the dialog itself when it hangs directly off root).
        private static void Under(Transform root, Component dialog, ref int first)
        {
            Transform t = dialog != null ? dialog.transform : null;
            while (t != null && t.parent != root) t = t.parent;
            if (t == null || t == _panel) return;
            first = Mathf.Min(first, t.GetSiblingIndex());
        }

        // On its own (P): lifted onto the window's canvas, the grid's cells handed back, our own icons on. Back in the inventory: the
        // reverse. The panel keeps its anchored position, so it opens where the player put it.
        private static void SetStandalone(InventoryGui gui, bool alone)
        {
            _standalone = alone;
            _underBag = false;   // a new parent: the order among the inventory's children no longer applies
            ReturnCells(gui);
            Transform parent = alone ? HallOfArmsWindow.CanvasTransform : gui.m_inventoryRoot;
            if (parent != null && _panel.parent != parent) _panel.SetParent(parent, false);
            foreach (Socket s in _sockets.Values) if (s.Icon != null) s.Icon.enabled = false;
            if (_chrome != null) _chrome.gameObject.SetActive(alone);   // the Close button and the footer: only while the panel is a window
        }

        private static void Hide(InventoryGui gui)
        {
            ReturnCells(gui);
            _panel.gameObject.SetActive(false);
        }

        // Takes the whole panel away; the next frame builds it again (LateUpdate: no panel, so Build). A full frame apart on purpose.
        // The layout engine (F10) keys an element by its path and keeps the position it measured for the object it last found there
        // (its baseline); it measures afresh only once it has seen the path EMPTY, or found a different object there and watched it
        // hold still for a few frames. And in those few frames it still writes "old baseline + the player's offset" to whatever the
        // path resolves to. A new panel put at the same path in the same frame would therefore be moved to the old panel's place plus
        // the offset, be measured THERE, and then get the offset a second time. With the path empty for one engine pass (the engine
        // runs before this class each frame) the old measurement is dropped, the new panel is measured where Build put it, and the
        // player's saved offset is applied to that once. Only a panel or a socket moved in F10 is affected, but it must not jump.
        private static void Retire(InventoryGui gui)
        {
            // The hitch measurement (FrameProfiler): a teardown is a suspect for the inventory's open/close hitch, so its frame is logged.
            Diagnostics.Trace(() => $"Hall of Arms panel retired (frame {Time.frameCount}, inventory {(InventoryGui.IsVisible() ? "open" : "closed")})");
            Retires++;
            ReturnCells(gui);
            HallPage.Close();
            if (_panel != null)
            {
                _panel.name = RetiredName;
                UnityEngine.Object.Destroy(_panel.gameObject);
            }
            _panel = null;
            _arrangement = null;
            _spare = null;
            _bg = null;
            _pageHost = null;
            _preview = null;
            _dollGlow = null;
            _eye = null;
            _sockets.Clear();
            _knots.Clear();
            _builtFor = null;
            _panelFor = null;
            _underBag = false;
            _driftFrames = 0;
            _standalone = false;   // the new panel is built inside the inventory; LateUpdate lifts it out again if P is still open
            _between = true;
        }

        // The same for the arrangement container alone (the figure panel itself stays): its sockets come back under the same paths,
        // so they too are built a frame after the old ones left.
        private static void RetireArrangement(InventoryGui gui)
        {
            Diagnostics.Trace(() => $"Hall of Arms arrangement retired (frame {Time.frameCount}, inventory {(InventoryGui.IsVisible() ? "open" : "closed")})");
            ReturnCells(gui);
            HallPage.Close();
            _arrangement.name = RetiredName;
            UnityEngine.Object.Destroy(_arrangement.gameObject);
            _arrangement = null;
            _pageHost = null;
            _preview = null;
            _dollGlow = null;
            _eye = null;
            _sockets.Clear();
            _builtFor = null;
        }

        // ---- building --------------------------------------------------------------------------------------------------------------

        // What the panel is to show, worked out from the settings, the slots and (for Compact) the bag's cells. The layout itself is
        // only computed when one of those changes.
        private sealed class Plan
        {
            public ArmsPreset Preset;
            public List<SlotDef> Defs;
            public SlotMap.Result Map;
            public string Signature;
            public string BaseSignature;   // the signature without the gutter: what the gutter is measured against
            public float Gutter;           // Compact only, a whole number of units (see MeasureGutter)
            public float Figure;           // Preview only: the width of the figure's frame, one of SlotMap.FigureWidths, or 0
        }

        private static Plan _plan;

        // The gutter wanted but not yet in the plan, and for how many frames in a row it has been wanted (Survey).
        private static float _gutterSeen, _figureSeen;
        private static int _gutterFrames;

        // For a test driver: the width of the Preview arrangement's figure frame (0 when there is none).
        internal static float FigureWidth => _compact && _plan != null ? _plan.Figure : 0f;

        // For a test driver: the empty oak the shown Compact panel has to the left of its sockets (0 when there is none), and
        // whether it is drawn under the bag (see KeepBelowDialogs).
        internal static float Gutter => _compact && _plan != null ? _plan.Map.Gutter : 0f;
        internal static bool UnderBag => _underBag;

        // Survey is asked every frame the inventory is open. settle is true when a panel is about to be built from the answer, which
        // takes the measured gutter at once; otherwise a gutter that differs from the plan's must hold for DriftFrames frames in a row
        // before the plan changes (the inventory slides open, an F10 drag of the bag passes through every place), so one change is
        // one rebuild and a gutter that jitters never rebuilds at all.
        private static Plan Survey(InventoryGui gui, ArmsPreset preset, bool settle = false)
        {
            ArmsEngine.Box box = ArmsEngine.PlayerBox;

            var slots = new List<SlotMap.SlotIn>();
            var defs = new List<SlotDef>();
            foreach (SlotDef def in SlotRegistry.All)
            {
                if (!SlotRegistry.IsAvailable(def) || !box.Cells.TryGet(def.Key, out _)) continue;
                slots.Add(new SlotMap.SlotIn(def.Key, def.Anatomy, def.Kind));
                defs.Add(def);
            }
            // The language is part of the signature (9L): the panel's words are built once (the labels, the hover texts, the rune
            // stones, the window's footer), so a language change is a new plan and the panel is rebuilt once, the way a new look is.
            // The rune row is part of the plan too: the journal stone shows only while the quest mod's journal is there (0.13.0).
            string signature = preset + "|" + string.Join(",", slots.ConvertAll(s => s.Key)) + "|" + ApplyLookKey() + "|" + VosText.Language
                               + "|r" + RuneStonesKey();

            // Compact is cut to the bag's own cells: the distance from one to the next, and the width of one.
            float pitch = SlotMap.BagPitch, cell = SlotMap.BagCell;
            if (IsCompact(preset))
            {
                BagCells(gui, out pitch, out cell);
                signature += "|" + pitch.ToString("0.##", CultureInfo.InvariantCulture) + "/" + cell.ToString("0.##", CultureInfo.InvariantCulture);
            }

            // Compact's left gutter, measured against the bag. The panel's height, its first row and its width without the gutter do
            // not depend on it, so the plan already built answers for them, and a layout with no gutter is made only when there is none.
            string baseSignature = signature;
            float gutter = 0f, figure = 0f;
            if (IsCompact(preset))
            {
                bool known = _plan != null && _plan.BaseSignature == baseSignature;
                // The window (P) has no bag: the panel keeps the shape it was built with. And while the inventory is still opening the
                // bag stands at an early pose (see OpenSettleFloor): a gutter or figure width measured there is not the one it settles
                // to, and a plan built from it retired the panel (3 of the 6 rebuilds left in 20 openings after the redock fix, client
                // run 20261213-095722). So the built shape is kept until the opening has settled.
                if (known && (_standalone || !OpenSettled(gui)))
                {
                    gutter = _plan.Gutter;
                    figure = _plan.Figure;
                }
                else
                {
                    SlotMap.Result bare = known ? _plan.Map : SlotMap.Layout(preset, slots, pitch, cell);
                    float columns = bare.PanelW - bare.Gutter - (known && _plan.Figure > 0f ? _plan.Figure + SlotMap.FigureGap : 0f);
                    gutter = MeasureGutter(gui, gui.m_inventoryRoot as RectTransform, bare.CellTop, bare.PanelH, columns);
                    if (preset == ArmsPreset.Preview) figure = MeasureFigure(gui, gui.m_inventoryRoot as RectTransform, bare.CellTop, bare.PanelH, columns);
                    if (known && !settle && (gutter != _plan.Gutter || figure != _plan.Figure))
                    {
                        if (gutter == _gutterSeen && figure == _figureSeen) _gutterFrames++;
                        else
                        {
                            _gutterSeen = gutter;
                            _figureSeen = figure;
                            _gutterFrames = 1;
                        }
                        if (_gutterFrames < DriftFrames)
                        {
                            gutter = _plan.Gutter;
                            figure = _plan.Figure;
                        }
                    }
                    else _gutterFrames = 0;
                }
                signature += "|g" + gutter.ToString("0", CultureInfo.InvariantCulture) + "|f" + figure.ToString("0", CultureInfo.InvariantCulture);
            }

            if (_plan == null || _plan.Signature != signature)
            {
                _gutterFrames = 0;
                _plan = new Plan { Preset = preset, Signature = signature, BaseSignature = baseSignature, Gutter = gutter, Figure = figure, Map = SlotMap.Layout(preset, slots, pitch, cell, gutter, figure) };
            }
            _plan.Defs = defs;   // a slot registered again under the same key is a new object with the same place
            return _plan;
        }

        // The bag grid's own measures, in its own units: the panel is built at scale 1 beside it, so they are the panel's units too.
        private static void BagCells(InventoryGui gui, out float pitch, out float cell)
        {
            pitch = SlotMap.BagPitch;
            cell = SlotMap.BagCell;
            InventoryGrid grid = gui.m_playerGrid;
            if (grid == null) return;
            if (grid.m_elementSpace > 1f) pitch = grid.m_elementSpace;
            RectTransform prefab = grid.m_elementPrefab != null ? grid.m_elementPrefab.transform as RectTransform : null;
            float width = prefab != null ? prefab.rect.width * Mathf.Abs(prefab.localScale.x) : 0f;
            cell = width > 1f && width <= pitch ? width : pitch * SlotMap.BagCell / SlotMap.BagPitch;
        }

        private static void Build(InventoryGui gui, ArmsPreset preset)
        {
            Transform root = gui.m_inventoryRoot;
            if (root == null) return;
            Sweep(root, PanelName);
            Sweep(root, CompactPanelName);

            if (gui.m_containerName != null)
            {
                _font = gui.m_containerName.font;
                _fontMaterial = gui.m_containerName.fontSharedMaterial;
            }

            _compact = IsCompact(preset);
            _between = false;

            // The size and the default spot, set here, before the layout engine first sees the panel: F10 moves are offsets from this.
            Vector2 size;
            Placement spot;
            if (_compact)
            {
                // As wide as its columns, at the bag's own scale ("Panel Scale" is for the figure arrangements), hung on the bag.
                Plan plan = Survey(gui, preset, settle: true);
                size =new Vector2(plan.Map.PanelW, plan.Map.PanelH);
                spot = CompactSpot(gui, root as RectTransform, plan.Map, out _);
                _panelFor = plan.Signature;
            }
            else
            {
                size = new Vector2(SlotMap.Width, SlotMap.Height);
                spot = ClearSpot(gui, root as RectTransform, Configuration.ConfigManager.hallOfArmsScale?.Value ?? 0.85f, size.x, size.y);
                _panelFor = null;
            }

            _underBag = false;   // a new panel is the last child; KeepBelowDialogs puts it under the bag
            _panel = NewRect(_compact ? CompactPanelName : PanelName, root);
            _panel.anchorMin = _panel.anchorMax = spot.Anchor;
            _panel.pivot = spot.Pivot;
            _panel.sizeDelta = size;
            _panel.anchoredPosition = spot.Position;
            _panel.localScale = new Vector3(spot.Scale, spot.Scale, 1f);
            _placed = spot;
            _driftFrames = 0;

            // The background catches clicks, so an item released over the panel is never dropped into the world (vanilla drops on the
            // invisible full-screen button behind the panels).
            _bg = NewImage("VikingOS hall background", _panel, null, true);
            Stretch(_bg.rectTransform);
            _bg.type = Image.Type.Sliced;

            _knots.Clear();
            if (!_compact)
            {
                for (int i = 0; i < 4; i++)
                {
                    // Corner knots, mirrored into each corner around their own centre.
                    Image k = NewImage("VikingOS hall knot", _panel, NorseArt.Knot(), false);
                    RectTransform rt = k.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(48f, 48f);
                    rt.anchoredPosition = new Vector2(i % 2 == 0 ? 32f : SlotMap.Width - 32f, -(i < 2 ? 32f : SlotMap.Height - 32f));
                    rt.localScale = new Vector3(i % 2 == 0 ? 1f : -1f, i < 2 ? 1f : -1f, 1f);
                    _knots.Add(k);
                }
            }

            _spare = NewRect("VikingOS hall spare cells", _panel);
            _spare.gameObject.SetActive(false);

            ApplyLook();
            _builtFor = null;
        }

        // A panel of ours left under the inventory by an earlier build (a plugin reload): gone before a new one takes its name.
        private static void Sweep(Transform root, string name)
        {
            Transform existing = root.Find(name);
            if (existing == null) return;
            existing.name = RetiredName;
            UnityEngine.Object.Destroy(existing.gameObject);
        }

        // The arrangement container and everything in it, for the current plan. False when there is nothing to draw this frame:
        // what was there has just been taken away, and its replacement is built on the next frame (see Retire).
        private static bool RebuildIfChanged(InventoryGui gui, Plan plan)
        {
            if (plan.Signature == _builtFor && _arrangement != null) return true;

            // In Compact the panel's own size and place come from the plan (how many columns, how big a cell), so a new plan is a new
            // panel. A figure panel stays, and only what is on it is replaced.
            if (_compact && plan.Signature != _panelFor)
            {
                Retire(gui);
                return false;
            }
            if (_arrangement != null)
            {
                RetireArrangement(gui);
                return false;
            }

            _sockets.Clear();
            ApplyLook();

            ArmsPreset preset = plan.Preset;
            SlotMap.Result map = plan.Map;
            _arrangement = NewRect($"{PanelName} - {PresetName(preset)}", _panel);
            Stretch(_arrangement);
            BuildWindowChrome(_arrangement);   // first in the container, so a page (the last child) is drawn over it

            foreach (SlotDef def in plan.Defs)
            {
                if (!map.Sockets.TryGetValue(def.Key, out SlotMap.Box b)) continue;
                _sockets[def.Key] = NewSocket(def, b, !map.Figure);
            }
            int unplaced = plan.Defs.Count - _sockets.Count;
            if (unplaced != _unplacedLogged)
            {
                _unplacedLogged = unplaced;
                if (unplaced > 0) Log.LogWarning($"Hall of Arms: {unplaced} slot(s) have no room on the {PresetName(preset)} panel; their items stay safe in their cells but have no socket. Try the Compact arrangement, which has a socket for every slot.");
            }
            foreach (string problem in SlotMap.Problems(map)) Log.LogWarning("Hall of Arms layout: " + problem);

            HallPage.Close();
            if (map.Figure)
            {
                BuildFigure(map.Doll);
                _pageHost = NewRect("VikingOS page host", _arrangement);
                Place(_pageHost, map.Doll.X - 6f, map.Doll.Y - 4f, map.Doll.W + 12f, map.Doll.H + 8f);
                BuildPlaque(map.Plaque);
                _main = BuildHand("Main Hand", map.MainHand, 'ᛏ', left: false);
                _off = BuildHand("Off Hand", map.OffHand, 'ᛉ', left: true);
                BuildRunes(map.Runes, row: false);

                _stats = NewText("Stats", _arrangement, 15f, TextAlignmentOptions.TopRight, NorseArt.Bone);
                _statsArmor = int.MinValue;   // a new text: the sentence is written on the next refresh, whatever the numbers
                if (map.Stats.W > 0f) Place(_stats.rectTransform, map.Stats.X, map.Stats.Y, map.Stats.W, map.Stats.H);
                else _stats.gameObject.SetActive(false);

                _satchelLabel = NewText("VikingOS hall satchel label", _arrangement, 13f, TextAlignmentOptions.Left, NorseArt.Bone * 0.8f);
                _satchelLabel.text = VosText.L("vos_hall_satchel");
                _satchelLabel.characterSpacing = 6f;
                Place(_satchelLabel.rectTransform, 22f, Math.Max(0f, map.SatchelLabelY - 8f), 76f, 18f);
                _satchelLabel.gameObject.SetActive(map.SatchelLabelY >= 0f);
                _pouchLabel = NewText("VikingOS hall pouch label", _arrangement, 13f, TextAlignmentOptions.Left, NorseArt.Bone * 0.8f);
                _pouchLabel.text = VosText.L("vos_hall_pouch");
                _pouchLabel.characterSpacing = 6f;
                Place(_pouchLabel.rectTransform, 22f, map.PouchLabelY - 8f, 76f, 18f);
            }
            else
            {
                // Compact: the sockets and one row of small rune stones. A page has no figure to open over, so its box hangs outside
                // the panel; OpenPageHost picks the side each time a page opens (the panel may have been moved since).
                BuildRunes(map.Runes, row: true);
                if (map.Doll.W > 0f) BuildPreview(map.Doll);
                _pageHost = NewRect("VikingOS page host", _arrangement);
                Place(_pageHost, map.PanelW + FlyoutGap, 0f, SlotMap.PageW, SlotMap.PageH);
            }

            _builtFor = plan.Signature;
            // The outlines are NOT cleared here (0.13.0, the hitch): they depend on the slot and ObjectDB only, not on the panel, and
            // finding them again after every rebuild put the whole ObjectDB walk on the frames the inventory opened.

            // New objects for F10: the layout engine walks again next frame (saved positions are kept, keyed by path).
            Layout.LayoutEngine.RediscoverSoon();
            return true;
        }

        private static Socket NewSocket(SlotDef def, SlotMap.Box b, bool compact)
        {
            var s = new Socket { Def = def, Size = compact ? 0f : b.W };
            s.Hint = SlotHints.For(def, def.Kind == SlotKind.Quick ? QuickKeyLabel(def) : null);
            s.Root = NewRect("Socket " + def.Label, _arrangement);
            Place(s.Root, b.X, b.Y, b.W, b.H);
            s.Group = s.Root.gameObject.AddComponent<CanvasGroup>();

            Image well = NewImage("VikingOS well", s.Root, Look() == HallLook.Leather ? null : NorseArt.Socket(), true);
            well.type = Image.Type.Sliced;
            if (Look() == HallLook.Leather) well.color = new Color(0.08f, 0.05f, 0.03f, 0.85f);
            Stretch(well.rectTransform);
            well.gameObject.AddComponent<SocketHandler>().Key = def.Key;

            s.Outline = NewImage("VikingOS outline", s.Root, null, false);
            s.Outline.color = new Color(1f, 1f, 1f, 0.16f);
            s.Outline.preserveAspect = true;
            Inset(s.Outline.rectTransform, b.W * 0.2f);

            s.Icon = NewImage("VikingOS icon", s.Root, null, false);
            s.Icon.preserveAspect = true;
            Inset(s.Icon.rectTransform, b.W * 0.12f);
            s.Icon.enabled = false;

            s.Cell = NewRect("VikingOS cell", s.Root);
            Stretch(s.Cell);

            if (!string.IsNullOrEmpty(def.Rune) && def.Rune.Length == 1)
            {
                Image rune = NewImage("VikingOS rune", s.Root, NorseArt.Rune(def.Rune[0], 32), false);
                Place(rune.rectTransform, 2f, 1f, b.W * 0.3f, b.W * 0.3f);
            }
            if (def.Kind == SlotKind.Quick)
            {
                // Its key. In Compact it goes where the bag writes its own hotbar numbers, the top-left corner (a quick slot has no
                // rune there), clear of the stack count the full-size cell shows along its bottom edge.
                TextMeshProUGUI key = NewText("VikingOS key", s.Root, 12f, compact ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.BottomRight, NorseArt.Gold);
                key.text = QuickKeyLabel(def);
                if (compact) Place(key.rectTransform, 5f, 3f, b.W - 10f, 14f);
                else Place(key.rectTransform, 2f, b.H - 16f, b.W - 4f, 14f);
            }

            s.Glow = NewImage("VikingOS glow", s.Root, NorseArt.Glow(), false);
            s.Glow.type = Image.Type.Sliced;
            s.Glow.color = NorseArt.Gold;
            Place(s.Glow.rectTransform, -10f, -10f, b.W + 20f, b.H + 20f);
            s.Glow.enabled = false;

            if (def.Key == "helm") BuildEye(s.Root, b);

            // Hover tells what the slot is (and whose).
            Tooltip(well.gameObject, def.DisplayLabel, s.Hint);   // the object above is named by Label (English); the heading is read by a player
            return s;
        }

        // The helm's one-click vanity toggle: a small eye on its socket, under the rune. Lit while the helmet shows, struck through and
        // dim while it is hidden. The socket's middle stays the grid's own cell, so clicking and dragging the helmet work as ever.
        private static Image _eye;
        private static UITooltip _eyeTip;

        private static void BuildEye(RectTransform socket, SlotMap.Box b)
        {
            const float size = 20f;
            Image stone = NewImage("VikingOS helm eye", socket, NorseArt.White(), true);
            stone.color = new Color(0.05f, 0.04f, 0.03f, 0.72f);
            Place(stone.rectTransform, 3f, b.H * 0.36f, size, size);
            _eye = NewImage("VikingOS helm eye glyph", stone.rectTransform, NorseArt.Glyph(RuneStrokes.EyeOpen, 32), false);
            Inset(_eye.rectTransform, 2f);
            Button button = stone.gameObject.AddComponent<Button>();
            button.targetGraphic = stone;
            button.onClick.AddListener(Wardrobe.ToggleHelm);
            Tooltip(stone.gameObject, VosText.L("vos_hall_helm_hide"), VosText.L("vos_hall_helm_hide_tip"));
            _eyeTip = stone.GetComponent<UITooltip>();
            stone.gameObject.SetActive(false);   // Refresh shows it while there is a helmet to hide
        }

        private static void RefreshEye(ItemDrop.ItemData helmet)
        {
            if (_eye == null) return;
            GameObject stone = _eye.transform.parent.gameObject;
            bool hidden = Wardrobe.HelmHidden, show = helmet != null || hidden;
            if (stone.activeSelf != show) stone.SetActive(show);
            if (!show) return;
            _eye.sprite = NorseArt.Glyph(hidden ? RuneStrokes.EyeShut : RuneStrokes.EyeOpen, 32);
            _eye.color = hidden ? new Color(0.62f, 0.56f, 0.48f, 1f) : NorseArt.Gold;
            if (_eyeTip != null) _eyeTip.m_topic = VosText.L(hidden ? "vos_hall_helm_show" : "vos_hall_helm_hide");
        }

        // The figure of the Preview arrangement: the live player in a plain frame, with no doorway, plaque or hands. Drag to turn it,
        // drop an item on it to wear or wield it, as on the other figures.
        private static void BuildPreview(SlotMap.Box b)
        {
            _doll = NewRect("Figure", _arrangement);
            Place(_doll, b.X, b.Y, b.W, b.H);
            bool leather = Look() == HallLook.Leather;
            Image frame = NewImage("VikingOS preview frame", _doll, leather ? null : NorseArt.Socket(), true);
            frame.type = Image.Type.Sliced;
            if (leather) frame.color = new Color(0.08f, 0.05f, 0.03f, 0.85f);
            Stretch(frame.rectTransform);
            _preview = NewRawImage("VikingOS preview", frame.rectTransform);
            Inset(_preview.rectTransform, 4f);

            _dollGlow = NewImage("VikingOS doll glow", _doll, NorseArt.Glow(), false);
            _dollGlow.type = Image.Type.Sliced;
            _dollGlow.color = new Color(NorseArt.Gold.r, NorseArt.Gold.g, NorseArt.Gold.b, 0.6f);
            Place(_dollGlow.rectTransform, -6f, -6f, b.W + 12f, b.H + 12f);
            _dollGlow.enabled = false;

            frame.gameObject.AddComponent<DollHandler>();
        }

        private static void BuildFigure(SlotMap.Box b)
        {
            _doll = NewRect("Figure", _arrangement);
            Place(_doll, b.X, b.Y, b.W, b.H);

            Image mask = NewImage("VikingOS doorway mask", _doll, NorseArt.DoorwayMask(), true);
            Stretch(mask.rectTransform);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            mask.color = Look() == HallLook.Leather ? new Color(0.93f, 0.88f, 0.76f, 1f) : new Color(0.09f, 0.07f, 0.05f, 1f);

            _preview = NewRawImage("VikingOS preview", mask.rectTransform);
            Stretch(_preview.rectTransform);

            Image frame = NewImage("VikingOS doorway", _doll, NorseArt.Doorway(), false);
            Stretch(frame.rectTransform);

            _dollGlow = NewImage("VikingOS doll glow", _doll, NorseArt.Glow(), false);
            _dollGlow.type = Image.Type.Sliced;
            _dollGlow.color = new Color(NorseArt.Gold.r, NorseArt.Gold.g, NorseArt.Gold.b, 0.6f);
            Place(_dollGlow.rectTransform, -12f, -12f, b.W + 24f, b.H + 24f);
            _dollGlow.enabled = false;

            mask.gameObject.AddComponent<DollHandler>();
        }

        private static void BuildPlaque(SlotMap.Box b)
        {
            RectTransform plaque = NewRect("Plaque", _arrangement);
            Place(plaque, b.X, b.Y, b.W, b.H);
            Image stone = NewImage("VikingOS plaque stone", plaque, Look() == HallLook.Leather ? null : NorseArt.Runestone(), false);
            if (Look() == HallLook.Leather) stone.color = new Color(0.91f, 0.85f, 0.7f, 1f);
            Stretch(stone.rectTransform);
            Color ink = Look() == HallLook.Leather ? new Color(0.23f, 0.16f, 0.09f) : NorseArt.StoneInk;
            _name = NewText("VikingOS plaque name", plaque, 19f, TextAlignmentOptions.Center, ink);
            Place(_name.rectTransform, 6f, b.H * 0.22f, b.W - 12f, b.H * 0.4f);
            _name.enableAutoSizing = true;
            _name.fontSizeMin = 10f;
            _name.fontSizeMax = 20f;
            _subtitle = NewText("VikingOS plaque title", plaque, 12f, TextAlignmentOptions.Center, ink);
            _subtitle.fontStyle = FontStyles.Italic;
            Place(_subtitle.rectTransform, 6f, b.H * 0.6f, b.W - 12f, b.H * 0.3f);
        }

        private static Hand BuildHand(string name, SlotMap.Box b, char rune, bool left)
        {
            var h = new Hand { Left = left };
            h.Root = NewRect(name, _arrangement);
            Place(h.Root, b.X, b.Y, b.W, b.H);
            Image well = NewImage("VikingOS well", h.Root, NorseArt.Socket(), true);
            well.type = Image.Type.Sliced;
            Stretch(well.rectTransform);
            h.Icon = NewImage("VikingOS hand icon", h.Root, null, false);
            h.Icon.preserveAspect = true;
            Inset(h.Icon.rectTransform, b.W * 0.14f);
            Image r = NewImage("VikingOS rune", h.Root, NorseArt.Rune(rune, 32), false);
            Place(r.rectTransform, 2f, 1f, b.W * 0.3f, b.W * 0.3f);
            h.Glow = NewImage("VikingOS glow", h.Root, NorseArt.Glow(), false);
            h.Glow.type = Image.Type.Sliced;
            h.Glow.color = NorseArt.Gold;
            Place(h.Glow.rectTransform, -10f, -10f, b.W + 20f, b.H + 20f);
            h.Glow.enabled = false;
            HandHandler handler = well.gameObject.AddComponent<HandHandler>();
            handler.Left = left;
            Tooltip(well.gameObject, VosText.L(left ? "vos_hall_hand_off" : "vos_hall_hand_main"), VosText.L("vos_hall_hand_tip"));
            return h;
        }

        // The five rune stones: a column of full stones beside the figure, or (Compact) one row of small ones, glyph only, centred
        // in the box and narrowed when the panel is a single column wide.
        // The stones on the row, in order: the quest mod's journal (only while its journal is there: 0.13.0, the journal is that mod's),
        // then VikingOS's four. Stones other mods register (VikingRunes) follow, up to SlotMap.RuneRowSize places.
        private static readonly List<(char rune, string name, RuneAction action, VikingRunes.Entry other)> _stones =
            new List<(char, string, RuneAction, VikingRunes.Entry)>();

        private static List<(char rune, string name, RuneAction action, VikingRunes.Entry other)> RuneStones()
        {
            _stones.Clear();
            if (Quests.QuestApiReader.JournalAvailable) _stones.Add(('ᛚ', "Journal", RuneAction.Journal, null));
            _stones.Add(('ᚲ', "Skills", RuneAction.Skills, null));
            _stones.Add(('ᛊ', "Stats", RuneAction.Stats, null));
            _stones.Add(('ᚹ', "Wardrobe", RuneAction.Wardrobe, null));
            _stones.Add(('ᛚ', "Loadouts", RuneAction.Loadouts, null));
            // Other mods' stones (VikingRunes), shown and not switched off, in the places that are left.
            foreach (VikingRunes.Entry e in VikingRunes.Entries)
                if (e.Visible && !e.Off && _stones.Count < SlotMap.RuneRowSize) _stones.Add((e.Glyph, e.Key, RuneAction.Journal, e));
            return _stones;
        }

        // What decides the row, for the plan's signature: a change rebuilds the arrangement once.
        private static string RuneStonesKey() => (Quests.QuestApiReader.JournalAvailable ? "J" : "-") + VikingRunes.Version;

        private static void BuildRunes(SlotMap.Box b, bool row)
        {
            RectTransform column = NewRect("Rune Stones", _arrangement);
            Place(column, b.X, b.Y, b.W, b.H);
            const float gap = 4f;
            int places = SlotMap.RuneRowSize;
            float w = row ? Mathf.Min(26f, (b.W - (places - 1) * gap) / places) : 40f, h = row ? b.H : 48f;
            float glyphSize = row ? Mathf.Min(18f, w - 4f) : 24f;
            float first = row ? (b.W - (places * w + (places - 1) * gap)) / 2f : 0f;
            // name is the English name the object is called by (never translated); what a player reads comes from RuneActions (9L).
            var stones = RuneStones();
            for (int i = 0; i < stones.Count && i < places; i++)
            {
                var (rune, name, action, other) = stones[i];
                Image stone = NewImage("VikingOS rune stone " + name, column, NorseArt.ButtonStone(), true);
                if (row) Place(stone.rectTransform, first + i * (w + gap), 0f, w, h);
                else Place(stone.rectTransform, 0f, i * 54f, w, h);
                Image glyph = NewImage("VikingOS glyph", stone.rectTransform, NorseArt.Rune(rune, 32), false);
                Place(glyph.rectTransform, (w - glyphSize) / 2f, row ? (h - glyphSize) / 2f + 2f : 10f, glyphSize, glyphSize);
                if (!row)
                {
                    TextMeshProUGUI k = NewText("VikingOS key", stone.rectTransform, 10f, TextAlignmentOptions.Bottom, NorseArt.StoneInk);
                    k.text = other != null ? (string.IsNullOrEmpty(other.Label) ? "" : other.Label.Substring(0, 1).ToUpperInvariant()) : RuneActions.KeyLetter(action);
                    Place(k.rectTransform, 0f, 34f, 40f, 12f);
                }
                Button button = stone.gameObject.AddComponent<Button>();
                button.targetGraphic = stone;
                if (other != null)
                {
                    // Another mod's stone: its own words (already in the player's language) and its callback, in VikingOS's try/catch.
                    VikingRunes.Entry entry = other;
                    button.onClick.AddListener(() => VikingRunes.Click(entry));
                    Tooltip(stone.gameObject, other.Label, other.Tip);
                    continue;
                }
                RuneAction captured = action;
                button.onClick.AddListener(() => RuneActions.Run(captured));
                Tooltip(stone.gameObject, RuneActions.Label(action), RuneActions.Describe(action));
            }
        }

        // ---- the cells ---------------------------------------------------------------------------------------------------------------

        // Moves each slot cell's grid element into its socket, and every other element of the rows out of sight. Re-run every frame:
        // cheap when nothing changed, and the grid rebuilds its elements whenever the inventory changes size.
        private static void AdoptCells(InventoryGui gui, Player p)
        {
            InventoryGrid grid = gui.m_playerGrid;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            if (grid == null || box == null) return;
            int width = p.GetInventory().GetWidth();

            for (int cell = 0; cell < box.Cells.Count; cell++)
            {
                Vector2i pos = box.PosOf(cell);
                InventoryElement element = grid.GetElement(pos.x, pos.y, width);
                if (element == null) continue;
                string key = box.Cells.KeyAt(cell);
                if (key != null && _sockets.TryGetValue(key, out Socket socket)) Adopt(element, socket.Cell, socket.Size);
                else Adopt(element, _spare, 0f);
            }
        }

        private static void Adopt(InventoryElement element, RectTransform holder, float size)
        {
            RectTransform rt = element.transform as RectTransform;
            if (rt == null || rt.parent == holder) return;
            if (!_moved.ContainsKey(element))
            {
                _moved[element] = new Moved { Parent = rt.parent, AnchorMin = rt.anchorMin, AnchorMax = rt.anchorMax, Pivot = rt.pivot, Anchored = rt.anchoredPosition, Scale = rt.localScale };
            }
            rt.SetParent(holder, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            // Fitted to a figure arrangement's socket, a little inside its rim. With no size to fit (a Compact socket, which is cut
            // to the bag's cells, or the spare holder) the cell keeps the scale it has in the bag: the item is drawn as large as there.
            float native = Mathf.Max(1f, rt.rect.width);
            float k = size / native * 0.94f;
            rt.localScale = size > 0f ? new Vector3(k, k, 1f) : _moved[element].Scale;
        }

        private static void ReturnCells(InventoryGui gui)
        {
            foreach (var kv in _moved)
            {
                if (kv.Key == null) continue;
                RectTransform rt = kv.Key.transform as RectTransform;
                Moved m = kv.Value;
                if (rt == null || m.Parent == null) continue;
                rt.SetParent(m.Parent, false);
                rt.anchorMin = m.AnchorMin;
                rt.anchorMax = m.AnchorMax;
                rt.pivot = m.Pivot;
                rt.anchoredPosition = m.Anchored;
                rt.localScale = m.Scale;
            }
            _moved.Clear();
        }

        // ---- per frame -------------------------------------------------------------------------------------------------------------

        private static void Refresh(InventoryGui gui, Player p)
        {
            Inventory inv = p.GetInventory();
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            ItemDrop.ItemData dragging = gui.m_dragGo != null ? gui.m_dragItem : null;
            bool glowOn = Configuration.ConfigManager.hallOfArmsGlow?.Value ?? true;
            bool outlinesOn = Configuration.ConfigManager.hallOfArmsOutlines?.Value ?? true;
            bool anyFits = false;
            long prof = FrameProfiler.Mark();   // the parts of Refresh, each its own detail section (the first opening's cost, named)

            foreach (Socket s in _sockets.Values)
            {
                box.Cells.TryGet(s.Def.Key, out int cell);
                Vector2i pos = box.PosOf(cell);
                ItemDrop.ItemData item = inv.GetItemAt(pos.x, pos.y);

                if (s.Def.Key == "helm") RefreshEye(item);

                Sprite outline = item == null && outlinesOn ? Outlines.For(s.Def) : null;
                s.Outline.sprite = outline;
                s.Outline.enabled = outline != null;

                if (_standalone)
                {
                    Sprite icon = item?.GetIcon();
                    s.Icon.sprite = icon;
                    s.Icon.enabled = icon != null;
                }

                if (dragging != null && glowOn)
                {
                    bool fits = SlotRegistry.CanHold(s.Def, dragging);
                    s.Glow.enabled = fits && s.Def.Kind != SlotKind.Quick;
                    s.Group.alpha = fits ? 1f : 0.42f;
                    if (fits && s.Def.Kind != SlotKind.Quick) anyFits = true;
                }
                else
                {
                    s.Glow.enabled = false;
                    s.Group.alpha = 1f;
                }
            }

            FrameProfiler.Lap(FrameProfiler.Section.RefreshSockets, ref prof);
            if (!_compact) RefreshFigure(p, inv, dragging, glowOn);
            FrameProfiler.Lap(FrameProfiler.Section.RefreshFigure, ref prof);
            if (_preview != null) RefreshDoll(p, dragging, glowOn, anyFits);
            FrameProfiler.Lap(FrameProfiler.Section.RefreshDoll, ref prof);

            if (_standalone) PlaceChrome();
            HallPage.Refresh();
            _pageHost.SetAsLastSibling();
            FrameProfiler.Lap(FrameProfiler.Section.RefreshPage, ref prof);
        }

        private static bool Wieldable(ItemDrop.ItemData item) =>
            item != null && item.IsEquipable() && SlotRegistry.HomeOf(item) == null && item.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Ammo;

        // The live figure and its glow, wherever there is one.
        // THE FIGURE IS RENDERED AT MOST EVERY OTHER FRAME (0.13.0, the hitch: the render, about 3.3 ms, was VikingOS's whole worst
        // frame in the open-inventory cycles, run 20261213-161917). It stays alive - a render every second frame - and anything it
        // shows that changes is drawn at once, on its own frame and the next (the game's equipment models update a frame after the
        // item does): the worn items (eight slots, by reference), the drag glow, and the figure's size.
        private const int DollEvery = 2;
        private static int _dollLastFrame = -10, _dollForceFrames, _dollW, _dollH;
        private static bool _dollGlowWas;
        private static readonly ItemDrop.ItemData[] _dollWorn = new ItemDrop.ItemData[8];

        // For the client rig (phase I): renders done, and the frame of the last change seen and whether it was drawn on that frame.
        internal static int DollRenders { get; private set; }
        internal static int DollLastChangeFrame { get; private set; } = -1;
        internal static bool DollChangeDrawnAtOnce { get; private set; }

        private static bool DollWornChanged(Player p)
        {
            bool changed = false;
            changed |= Swap(0, p.m_rightItem); changed |= Swap(1, p.m_leftItem); changed |= Swap(2, p.m_chestItem); changed |= Swap(3, p.m_legItem);
            changed |= Swap(4, p.m_helmetItem); changed |= Swap(5, p.m_shoulderItem); changed |= Swap(6, p.m_utilityItem); changed |= Swap(7, p.m_trinketItem);
            return changed;
        }

        private static bool Swap(int i, ItemDrop.ItemData item)
        {
            if (ReferenceEquals(_dollWorn[i], item)) return false;
            _dollWorn[i] = item;
            return true;
        }

        private const int DollOpenDelay = 3;
        private static int _dollRefreshFrame = -10, _dollShownFrame = -10;

        private static void RefreshDoll(Player p, ItemDrop.ItemData dragging, bool glowOn, bool anyFits)
        {
            bool glow = dragging != null && glowOn && (anyFits || Wieldable(dragging));
            _dollGlow.enabled = glow;
            RectTransform doll = _preview.rectTransform;
            int w = Mathf.RoundToInt(doll.rect.width * 1.5f), h = Mathf.RoundToInt(doll.rect.height * 1.5f);

            bool changed = DollWornChanged(p) | glow != _dollGlowWas | w != _dollW | h != _dollH;
            _dollGlowWas = glow; _dollW = w; _dollH = h;
            int frame = Time.frameCount;
            if (changed) { _dollForceFrames = 2; DollLastChangeFrame = frame; DollChangeDrawnAtOnce = false; }

            // A fresh showing (the panel was not refreshed on the frame before) that finds the prewarm's figure at the same size shows that
            // figure for its first frames and films the new one DollOpenDelay frames later (0.13.0, D3.7: the figure's render on the opening
            // frame took 14.01 ms where the prewarm's had taken 1.87 and every later one about 1, run 20261213-235933). A gear change still
            // draws on its own frame.
            if (frame - _dollRefreshFrame > 1) _dollShownFrame = frame;
            _dollRefreshFrame = frame;
            if (!changed && _camera.Texture != null && frame - _dollShownFrame < DollOpenDelay) return;

            bool due = _dollForceFrames > 0 || frame - _dollLastFrame >= DollEvery;
            if (!due) return;
            if (_dollForceFrames > 0) _dollForceFrames--;
            if (frame == _dollLastFrame) return;   // Refresh can run twice in a frame (the shut-frame prewarm): one render a frame

            _camera.Render(p, w, h);
            _preview.texture = _camera.Texture;
            _dollLastFrame = frame;
            DollRenders++;
            if (DollLastChangeFrame == frame) DollChangeDrawnAtOnce = true;
        }

        // The figure arrangements' own pieces: the hands, the plaque, the stats strip.
        private static void RefreshFigure(Player p, Inventory inv, ItemDrop.ItemData dragging, bool glowOn)
        {
            bool wieldable = Wieldable(dragging);
            RefreshHand(_main, p.m_rightItem ?? p.m_hiddenRightItem, dragging, glowOn && wieldable && !IsLeftHanded(dragging));
            RefreshHand(_off, p.m_leftItem ?? p.m_hiddenLeftItem, dragging, glowOn && wieldable && IsLeftHanded(dragging));

            string name = p.GetPlayerName();
            _name.text = name;
            _subtitle.text = "";   // a title under the name came from VALtimaOnline (removed in 0.13.0, the owner's verdict)

            if (_stats.gameObject.activeSelf)
            {
                // The sentence is made again only when one of its four numbers or the language changes (0.13.0, the hitch: it was
                // formatted every frame the inventory was open, five strings a frame for the collector).
                int armor = Mathf.RoundToInt(p.GetBodyArmor()), weight = Mathf.RoundToInt(inv.GetTotalWeight()),
                    carry = Mathf.RoundToInt(p.GetMaxCarryWeight()), move = Mathf.RoundToInt(p.GetEquipmentMovementModifier() * 100f);
                if (armor != _statsArmor || weight != _statsWeight || carry != _statsCarry || move != _statsMove || _statsLanguage != VosText.Language)
                {
                    _statsArmor = armor; _statsWeight = weight; _statsCarry = carry; _statsMove = move; _statsLanguage = VosText.Language;
                    // The numbers are values, put into the sentence as words ($1..$4) so a language can set its own order.
                    _stats.text = VosText.L("vos_hall_strip", armor.ToString(), weight.ToString(), carry.ToString(), (move >= 0 ? "+" : "") + move + "%");
                }
            }
        }

        private static int _statsArmor = int.MinValue, _statsWeight, _statsCarry, _statsMove;
        private static string _statsLanguage;

        private static bool IsLeftHanded(ItemDrop.ItemData item) =>
            item != null && (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield || item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow
                             || item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Torch || item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft);

        private static void RefreshHand(Hand h, ItemDrop.ItemData held, ItemDrop.ItemData dragging, bool glow)
        {
            Sprite icon = held != null ? held.GetIcon() : null;
            h.Icon.sprite = icon;
            h.Icon.enabled = icon != null;
            h.Glow.enabled = dragging != null && glow;
        }

        // ---- dressing the doll -----------------------------------------------------------------------------------------------------

        // An item carried onto the figure goes to its slot (through vanilla's own drop on that cell), or, for a weapon, into the hand.
        internal static void DressWithCarried()
        {
            InventoryGui gui = InventoryGui.instance;
            Player p = Player.m_localPlayer;
            if (gui == null || p == null || gui.m_dragGo == null || gui.m_dragItem == null) return;
            if (!(Configuration.ConfigManager.hallOfArmsDressOnDrop?.Value ?? true)) return;
            ItemDrop.ItemData item = gui.m_dragItem;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;

            // Its gear slot, or the holder the engine picks for it: with several holders for one kind of item (the arrow slots), the
            // one that already holds that stack and has room, else the first empty one.
            SlotDef home = SlotRegistry.HomeOf(item) ?? ArmsEngine.HolderFor(p.GetInventory(), box, item);
            if (home != null && box != null && box.Cells.TryGet(home.Key, out int cell))
            {
                Vector2i pos = box.PosOf(cell);
                ItemDrop.ItemData occupant = p.GetInventory().GetItemAt(pos.x, pos.y);
                gui.OnSelectedItem(gui.m_playerGrid, occupant, pos, InventoryGrid.Modifier.Select);
                return;
            }

            // A weapon, shield, tool or torch: take it up, if it is in your own inventory.
            if (item.IsEquipable() && p.GetInventory().ContainsItem(item))
            {
                gui.SetupDragItem(null, null, 1);
                p.EquipItem(item);
                return;
            }
            p.Message(MessageHud.MessageType.Center, VosText.L("vos_hall_msg_nothing_takes", Localization.instance.Localize(item.m_shared.m_name)));
        }

        internal static void TurnFigure(float delta) => _camera.Yaw += delta;

        internal static void ClickHand(bool left)
        {
            InventoryGui gui = InventoryGui.instance;
            Player p = Player.m_localPlayer;
            if (gui == null || p == null) return;
            if (gui.m_dragGo != null && gui.m_dragItem != null)
            {
                DressWithCarried();
                return;
            }
            ItemDrop.ItemData held = left ? p.m_leftItem : p.m_rightItem;
            if (held != null) p.UnequipItem(held);
        }

        // ---- the default spot ------------------------------------------------------------------------------------------------------

        // Where a panel stands before the player has moved it. Chosen at Build, before the layout engine first measures the panel:
        // an F10 move is an offset from this.
        private struct Placement
        {
            public Vector2 Anchor, Pivot, Position;
            public float Scale;
        }

        private static Placement _placed;

        // The figure panel: centred in the gap between the inventory and the crafting panel, which vanilla puts on the right. Shrunk
        // to fit a narrow gap; with no gap at all (another mod moved the panels), the right-hand default stays and F10 moves it. Also
        // where the Compact panel goes when it cannot be hung on the bag.
        private static Placement ClearSpot(InventoryGui gui, RectTransform root, float scale, float width, float height)
        {
            var spot = new Placement { Anchor = new Vector2(1f, 0.5f), Pivot = new Vector2(1f, 0.5f), Position = new Vector2(-30f, 20f), Scale = scale };
            if (root == null || gui.m_player == null || gui.m_crafting == null) return spot;
            Rect player = RectIn(root, gui.m_player), craft = RectIn(root, gui.m_crafting);
            float gap = craft.xMin - player.xMax - 24f;
            if (gap < width * 0.5f) return spot;
            Rect r = root.rect;
            spot.Scale = Mathf.Min(scale, gap / width, (r.height - 40f) / height);
            spot.Anchor = spot.Pivot = new Vector2(0.5f, 0.5f);
            spot.Position = new Vector2((player.xMax + craft.xMin) / 2f - r.center.x, -20f);
            return spot;
        }

        // Between the bag's edge and the panel hung on it; the least the panel keeps from the screen's edge; between the panel and
        // a page hanging off it.
        private const float DockGap = 6f, ScreenMargin = 8f, FlyoutGap = 6f;

        // The Compact panel hangs on the bag: its rows level with the bag's rows, its left edge DockGap right of everything the bag
        // draws at that height. "Everything" is the bag's wooden panel AND the armour and weight roundels, which vanilla hangs off
        // that panel's right edge, beside the grid: the bag's own RectTransform bounds neither (see PanelTheme, "where the panel
        // BOXES are"), so the edge is read from the background images PanelTheme recognises. When that spot is not free (the
        // crafting or the info panel reaches into it, or it leaves the screen) the same is tried on the bag's left, and after that
        // the panel goes where the figure panel would (ClearSpot).
        //
        // measured is false when the bag could not be found to hang on (hidden, or not drawn by anything recognisable): the answer is
        // then only a place to stand, not one to move an already hung panel to (Redock).
        private static Placement CompactSpot(InventoryGui gui, RectTransform root, SlotMap.Result map, out bool measured)
        {
            measured = false;
            float w = map.PanelW, h = map.PanelH;
            if (root == null || gui.m_player == null) return ClearSpot(gui, root, 1f, w, h);

            ScanBoxes(gui);
            Rect screen = root.rect;
            if (!BagEdges(gui, root, map.CellTop, h, out float top, out float bottom, out float left, out _, out float right)) return ClearSpot(gui, root, 1f, w, h);
            measured = true;

            // The gutter (the plan's own, see MeasureGutter) is oak the panel carries to the left of its columns, back over the bag's
            // wood, so the columns stand where they always stood, DockGap right of everything the bag draws: only that part is tested
            // for room. If the right is no longer free, the plan is out of date (Redock builds it again with no gutter), and the
            // answers below are for the panel without it.
            float gutter = map.Gutter, columnsW = w - gutter;
            float x = right + DockGap;
            if (Free(root, screen, new Rect(x, bottom, columnsW, h)))
            {
                x -= gutter;
            }
            else
            {
                x = left - DockGap - columnsW;
                if (!Free(root, screen, new Rect(x, bottom, columnsW, h))) return ClearSpot(gui, root, 1f, columnsW, h);
            }

            // Held by its top-left corner, measured from the middle of the inventory root.
            return new Placement { Anchor = new Vector2(0.5f, 0.5f), Pivot = new Vector2(0f, 1f), Position = new Vector2(x, top) - screen.center, Scale = 1f };
        }

        // The panel's vertical span (level with the bag's first row, and wholly on the screen) and what the bag draws beside it:
        // left and right are the outermost edges of every shown box of the bag in that span (the roundels included), wood is the
        // right edge of the biggest of them, which is the bag's own wooden panel. False when the bag's boxes cannot be told.
        // When the roundels cannot be told from the wood (the biggest box is one of them, or nothing else is recognised) wood comes
        // out at or beyond right, and MeasureGutter then answers 0: the panel hangs where it always hung.
        private static bool BagEdges(InventoryGui gui, RectTransform root, float cellTop, float h, out float top, out float bottom, out float left, out float wood, out float right)
        {
            Rect screen = root.rect;
            top = BagTop(gui, root) + cellTop;
            top = Mathf.Max(Mathf.Min(top, screen.yMax - ScreenMargin), screen.yMin + ScreenMargin + h);
            bottom = top - h;

            left = float.MaxValue;
            right = float.MinValue;
            wood = float.MinValue;
            float biggest = -1f;
            foreach (RectTransform box in _bagBoxes)
            {
                if (box == null || !Shown(box, root)) continue;
                Rect b = RectIn(root, box);
                if (b.yMax <= bottom || b.yMin >= top) continue;   // above or below the panel: not beside it
                left = Mathf.Min(left, b.xMin);
                right = Mathf.Max(right, b.xMax);
                float area = b.width * b.height;
                if (area > biggest)
                {
                    biggest = area;
                    wood = b.xMax;
                }
            }
            return left <= right && IsFinite(top) && IsFinite(left) && IsFinite(right) && IsFinite(wood);
        }

        // The least the roundels must stand out beyond the bag's wood to be worth a gutter, and how far under the bag's own rim the
        // panel reaches, so no seam of the world shows between the two.
        private const float RoundelMin = 2f, WoodOverlap = 2f;

        // How much oak the Compact panel carries to the left of its columns, in whole units: from the bag's wood to where its
        // columns start (DockGap right of the roundels), plus WoodOverlap. 0 where the panel is not hung on the bag's right (no bag
        // to be told, no roundels beyond the wood, or no room for the columns there, so it goes left or where ClearSpot says), and
        // then the panel is exactly what it was before the gutter. Whole units, so float noise from the bag's boxes cannot change
        // the plan's signature.
        private static float MeasureGutter(InventoryGui gui, RectTransform root, float cellTop, float h, float columnsW)
        {
            if (root == null || gui.m_player == null) return 0f;
            ScanBoxes(gui);
            if (!BagEdges(gui, root, cellTop, h, out _, out float bottom, out _, out float wood, out float right)) return 0f;
            if (right - wood < RoundelMin) return 0f;
            if (!Free(root, root.rect, new Rect(right + DockGap, bottom, columnsW, h))) return 0f;
            return Mathf.Ceil(right + DockGap - wood) + WoodOverlap;
        }

        // Preview: the widest figure frame that leaves the whole panel clear of the crafting and info panels, right of the bag, else left
        // of it. The slots come first: 0 (no figure, exactly Compact) where not even the narrowest fits beside them, and the widest while
        // the bag cannot be measured yet (the first build, with the inventory shut; Redock then settles it).
        private static float MeasureFigure(InventoryGui gui, RectTransform root, float cellTop, float h, float columnsW)
        {
            if (root == null || gui.m_player == null) return SlotMap.FigureWidths[0];
            ScanBoxes(gui);
            if (!BagEdges(gui, root, cellTop, h, out _, out float bottom, out float left, out _, out float right)) return SlotMap.FigureWidths[0];
            foreach (float figure in SlotMap.FigureWidths)
            {
                float w = columnsW + SlotMap.FigureGap + figure;
                if (Free(root, root.rect, new Rect(right + DockGap, bottom, w, h))) return figure;
            }
            if (Free(root, root.rect, new Rect(right + DockGap, bottom, columnsW, h))) return 0f;
            foreach (float figure in SlotMap.FigureWidths)
            {
                float w = columnsW + SlotMap.FigureGap + figure;
                if (Free(root, root.rect, new Rect(left - DockGap - w, bottom, w, h))) return figure;
            }
            return 0f;
        }

        private static bool Free(RectTransform root, Rect screen, Rect spot)
        {
            if (spot.xMin < screen.xMin + ScreenMargin || spot.xMax > screen.xMax - ScreenMargin) return false;
            foreach (RectTransform box in _otherBoxes)
            {
                if (box == null || !Shown(box, root)) continue;
                if (RectIn(root, box).Overlaps(spot)) return false;
            }
            return true;
        }

        // Whether a box is one the open inventory draws: switched on, and so is everything between it and the inventory root. The
        // root itself is not asked, so the answer is the same while the inventory is shut (the panel is first built then).
        private static bool Shown(Transform box, Transform root)
        {
            for (Transform t = box; t != null && t != root; t = t.parent)
            {
                if (!t.gameObject.activeSelf) return false;
            }
            return true;
        }

        // The top edge of the bag's first row of cells: the first cell itself once the grid has made its cells (it does on the first
        // opening), the grid's own box until then. The first cell is a bag cell, never one of ours, unless the bag has no rows at all.
        private static float BagTop(InventoryGui gui, RectTransform root)
        {
            InventoryGrid grid = gui.m_playerGrid;
            if (grid == null) return RectIn(root, gui.m_player).yMax;
            InventoryElement first = grid.m_elements.Count > 0 ? grid.m_elements[0] : null;
            RectTransform cell = first != null && !_moved.ContainsKey(first) ? first.transform as RectTransform : null;
            if (cell != null) return RectIn(root, cell).yMax;
            RectTransform view = grid.transform as RectTransform;
            return RectIn(root, view != null ? view : gui.m_player).yMax;
        }

        // What is drawn where: the bag's boxes (its panel and the roundels on its edge), and the boxes the panel must not cover (the
        // crafting and the info panel; the chest opens under the bag and is left out, or the panel would move every time one is
        // opened). Found by walking every Image under those panels, so the lists are kept and only walked again once a second;
        // where each box IS is read fresh every time.
        private static readonly List<RectTransform> _bagBoxes = new List<RectTransform>();
        private static readonly List<RectTransform> _otherBoxes = new List<RectTransform>();
        private static float _boxesAt = -1f;
        private const float BoxesEvery = 5f;

        private static void ScanBoxes(InventoryGui gui)
        {
            // Walking every Image under the bag, the crafting and the info panel (inactive ones included) allocates an array of all of
            // them: done when first needed, once on each opening after it has settled (the crafting list may hold other recipes), and
            // every BoxesEvery seconds while it stays open - not every second as before 0.13.0.
            bool settledThisOpening = _shownSince >= 0f && _boxesAt >= _shownSince + OpenSettleFloor;
            if (_boxesAt >= 0f && (_shownSince < 0f || settledThisOpening) && Time.unscaledTime - _boxesAt < BoxesEvery) return;
            if (_boxesAt >= 0f && _shownSince >= 0f && Time.unscaledTime - _shownSince < OpenSettleFloor) return;   // not mid-slide
            _boxesAt = Time.unscaledTime;
            _bagBoxes.Clear();
            _otherBoxes.Clear();
            Boxes(gui.m_player, _bagBoxes);
            Boxes(gui.m_crafting, _otherBoxes);
            Boxes(gui.m_info, _otherBoxes);
        }

        private static void Boxes(RectTransform panel, List<RectTransform> into)
        {
            if (panel == null) return;
            int before = into.Count;
            foreach (Image image in panel.GetComponentsInChildren<Image>(true))
            {
                if (UI.PanelTheme.IsPanelBackground(image)) into.Add(image.rectTransform);
            }
            if (into.Count == before) into.Add(panel);   // nothing recognised (another mod draws it): its own box is the best there is
        }

        // How long the spot the Compact panel should hang at must hold still before the panel is moved to it (the inventory slides
        // open, and an F10 drag of the bag passes through every place on the way), and the least time between two moves.
        private const int DriftFrames = 5;
        private const float RedockPause = 0.5f;
        private const int MaxRedocks = 8;

        private static Placement _drift;
        private static int _driftFrames, _redocks;
        private static float _redockedAt = -10f;

        // THE INVENTORY HITCH (0.13.0, measured: client runs 20261213-085156 and -093526). The inventory slides open (its Animator, bool
        // "visible", InventoryGui.Show), and for its first frames the bag stands still at an early pose: the spot measured there held for
        // DriftFrames, the panel was retired and rebuilt there (about 10 to 14 ms that frame, and 4 to 6 ms of measuring the next), and
        // rebuilt AGAIN half a second later at the settled spot - twice on every opening (40 rebuilds in 20 openings), because each opening
        // starts from the early pose again. So the spot is not measured until the opening has SETTLED: the Animator has finished its
        // transition and its state has played through (OpenAnimationDone), and the spot then holds for DriftFrames as before. By then it is
        // where it was last time, Same(now, _placed) holds, and nothing is rebuilt. A spot that really changed (F10, another mod, a new
        // resolution) is still followed once the opening has settled. OpenSettleFloor and OpenSettleCap bound it on a machine whose Animator
        // reports oddly: never before the floor, always by the cap.
        private const float OpenSettleFloor = 0.15f, OpenSettleCap = 2f;
        private static float _shownSince = -1f;

        // For the client rig (phase I): how many times the panel was retired and how many of those were redocks, since the game started.
        // Counted whatever the logging level, so a run with logging off can still say "0 rebuilds in 20 openings".
        internal static int Retires { get; private set; }
        internal static int Redocks { get; private set; }

        private static bool OpenAnimationDone(InventoryGui gui)
        {
            Animator a = gui.m_animator;
            if (a == null || !a.isActiveAndEnabled) return true;
            if (a.IsInTransition(0)) return false;
            return a.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f;
        }

        private static bool OpenSettled(InventoryGui gui)
        {
            if (_shownSince < 0f) return false;
            float open = Time.unscaledTime - _shownSince;
            if (open < OpenSettleFloor) return false;
            return open >= OpenSettleCap || OpenAnimationDone(gui);
        }

        // Keeps the Compact panel on the bag after it was built: the bag moved (F10, another mod, a new resolution), the spot was
        // first measured while the inventory was shut or still sliding in, or the crafting panel now leaves room where it did not.
        // The panel cannot simply be moved: the layout engine has measured it where it stands and holds the player's offset against
        // that, so it is taken away and built again at the new spot (Retire), and the player's F10 offset carries over to the new
        // default. True when it was retired this frame. Never more than MaxRedocks times in one opening of the inventory: if the
        // spot will not settle, the panel stays where it is rather than blink.
        private static bool Redock(InventoryGui gui)
        {
            RectTransform root = gui.m_inventoryRoot as RectTransform;
            if (root == null || _plan == null || _redocks >= MaxRedocks || UI.PanelTheme.ActiveOverlay(gui) != null) return false;

            // Still opening: what the bag says now is not where it will stand (see OpenSettleFloor).
            if (!OpenSettled(gui))
            {
                _driftFrames = 0;
                return false;
            }

            Placement now = CompactSpot(gui, root, _plan.Map, out bool measured);
            if (!measured || Same(now, _placed))
            {
                _driftFrames = 0;
                return false;
            }
            if (_driftFrames > 0 && Same(now, _drift)) _driftFrames++;
            else
            {
                _drift = now;
                _driftFrames = 1;
            }
            if (_driftFrames < DriftFrames || Time.unscaledTime - _redockedAt < RedockPause) return false;

            _redockedAt = Time.unscaledTime;
            _redocks++;
            Redocks++;
            if (_redocks == MaxRedocks) Log.LogWarning("Hall of Arms: the bag's place kept changing, so the Compact panel stays where it is until the inventory is opened again.");
            Retire(gui);
            return true;
        }

        private static bool Same(Placement a, Placement b) =>
            a.Anchor == b.Anchor && a.Pivot == b.Pivot && (a.Position - b.Position).sqrMagnitude < 0.25f && Mathf.Abs(a.Scale - b.Scale) < 0.001f;

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        // For HallPage: the box a page opens in. Over the figure in the figure arrangements. Compact has no figure: the box hangs
        // off the panel, to its right with the tops level, or where the screen ends there, below it, or to its left. Chosen each
        // time a page opens, from where the panel stands then.
        internal static RectTransform OpenPageHost()
        {
            if (_pageHost == null || !_compact || _panel == null) return _pageHost;

            float gap = FlyoutGap, pw = SlotMap.PageW, ph = SlotMap.PageH;
            float x = _panel.rect.width + gap, y = 0f;
            if (_panel.parent is RectTransform parent)
            {
                // The parent is the inventory root, or the window's canvas (P): either way the screen, in the units the panel is in.
                Rect screen = parent.rect, panel = RectIn(parent, _panel);
                float k = Mathf.Max(0.01f, Mathf.Abs(_panel.localScale.x));   // the page is drawn at the panel's scale
                bool right = panel.xMax + (gap + pw) * k <= screen.xMax - ScreenMargin;
                bool below = panel.yMin - (gap + ph) * k >= screen.yMin + ScreenMargin;
                bool left = panel.xMin - (gap + pw) * k >= screen.xMin + ScreenMargin;
                if (!right && below)
                {
                    x = 0f;
                    y = _panel.rect.height + gap;
                }
                else
                {
                    if (!right && left) x = -(gap + pw);
                    // Beside the panel: slid up as far as it takes to keep the page's foot on the screen.
                    float under = screen.yMin + ScreenMargin - (panel.yMax - ph * k);
                    if (under > 0f) y = -under / k;
                }
            }
            Place(_pageHost, x, y, pw, ph);
            return _pageHost;
        }

        private static readonly Vector3[] _corners = new Vector3[4];

        // A rect's box in root's own space (the units its children are placed in).
        private static Rect RectIn(RectTransform root, RectTransform rt)
        {
            rt.GetWorldCorners(_corners);
            Vector3 a = root.InverseTransformPoint(_corners[0]), b = root.InverseTransformPoint(_corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        // ---- look ------------------------------------------------------------------------------------------------------------------

        private static HallLook Look()
        {
            // The leather look drew VALtimaOnline's UO art, removed in 0.13.0 (the owner's verdict): every setting is the Norse oak now.
            // Auto and Leather stay in the enum so a saved config that names them still loads (read as Norse).
            return HallLook.Norse;
        }

        private static string ApplyLookKey() => Look().ToString();

        private static void ApplyLook()
        {
            if (_bg == null) return;
            bool leather = Look() == HallLook.Leather;
            _bg.sprite = _compact ? NorseArt.Slim() : NorseArt.Panel();
            _bg.type = Image.Type.Sliced;
            _bg.color = Color.white;   // built as a clear click-catcher (no sprite yet): the frame needs its colour back
            foreach (Image k in _knots) k.enabled = !leather;
        }

        private static string PresetName(ArmsPreset p) => p == ArmsPreset.UoBody ? "UO Body" : p.ToString();

        private static string QuickKeyLabel(SlotDef def)
        {
            int i = def.Key == "quick1" ? 0 : def.Key == "quick2" ? 1 : 2;
            var keys = Configuration.ConfigManager.hallOfArmsQuickKeys;
            if (keys == null || keys[i] == null) return "";
            KeyboardShortcut k = keys[i].Value;
            string main = k.MainKey.ToString();
            foreach (KeyCode m in k.Modifiers) if (m == KeyCode.LeftAlt || m == KeyCode.RightAlt) return "Alt " + main;
            return main;
        }

        // ---- the outlines of empty sockets: the icon of a typical item, found once in ObjectDB -------------------------------------

        private static class Outlines
        {
            private static readonly Dictionary<string, Sprite> _found = new Dictionary<string, Sprite>(StringComparer.Ordinal);

            // 0.13.0, the hitch: the lookup used to run inside Refresh, two slots a frame, each walking the WHOLE ObjectDB and cloning
            // every item's data until one fitted; and the cache was emptied on every panel build, so it ran again on the frames the
            // inventory opened (run 20261213-133751: HallRefresh 24.29 ms in VikingOS's worst frame, and the allocation behind the
            // extra full collections). Now Refresh only reads the cache, and Warm does the walk a slice at a time on every frame in a
            // world, open or shut: at most ItemsPerFrame items and SliceMs milliseconds a frame, resuming where it stopped.
            private const int ItemsPerFrame = 48;
            private const double SliceMs = 0.5;
            private static readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
            private static string _key;          // the slot being looked for, or null
            private static int _cursor;          // where in ObjectDB.m_items its walk has got to
            private static int _dbCount = -1;    // ObjectDB's item count when the cache was filled: another count starts again

            public static void Clear()
            {
                _found.Clear();
                _key = null;
                _cursor = 0;
                _dbCount = -1;
            }

            public static Sprite For(SlotDef def)
            {
                if (def.Kind == SlotKind.Quick) return null;
                return _found.TryGetValue(def.Key, out Sprite s) ? s : null;
            }

            public static void Warm()
            {
                ObjectDB db = ObjectDB.instance;
                if (db == null || db.m_items == null || db.m_items.Count == 0) return;
                if (_dbCount != db.m_items.Count) { Clear(); _dbCount = db.m_items.Count; }   // items registered late (other mods): look again
                if (_key == null && !NextKey()) return;

                _clock.Restart();
                SlotDef def = FindDef(_key);
                for (int n = 0; n < ItemsPerFrame && _clock.Elapsed.TotalMilliseconds < SliceMs; n++)
                {
                    if (def == null || _cursor >= db.m_items.Count)
                    {
                        _found[_key] = null;   // nothing in ObjectDB fits this slot: no outline
                        if (!NextKey()) return;
                        def = FindDef(_key);
                        continue;
                    }
                    GameObject prefab = db.m_items[_cursor++];
                    ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                    if (drop == null) continue;
                    ItemDrop.ItemData data = drop.m_itemData.Clone();
                    data.m_dropPrefab = prefab;
                    bool fits;
                    try { fits = SlotRegistry.CanHold(def, data); }
                    catch { fits = false; }
                    if (!fits) continue;
                    Sprite s = data.GetIcon();
                    if (s == null) continue;
                    _found[_key] = s;
                    if (!NextKey()) return;
                    def = FindDef(_key);
                }
            }

            // The next slot with no answer yet; false when every slot has one. Index loops: no enumerator to allocate each frame.
            private static bool NextKey()
            {
                _cursor = 0;
                IReadOnlyList<SlotDef> all = SlotRegistry.All;
                for (int i = 0; i < all.Count; i++)
                {
                    SlotDef d = all[i];
                    if (d.Kind == SlotKind.Quick || _found.ContainsKey(d.Key)) continue;
                    _key = d.Key;
                    return true;
                }
                _key = null;
                return false;
            }

            private static SlotDef FindDef(string key)
            {
                IReadOnlyList<SlotDef> all = SlotRegistry.All;
                for (int i = 0; i < all.Count; i++) if (string.Equals(all[i].Key, key, StringComparison.Ordinal)) return all[i];
                return null;
            }
        }

        // ---- clicks on a socket when the panel is on its own ---------------------------------------------------------------------------

        // In the inventory the grid's own cell sits on top of the well and takes the click; this only answers on the window (P).
        internal static void ClickSocket(string key, bool right)
        {
            if (!_standalone)
            {
                // In the inventory: a click on the rim around the cell, while carrying an item, is a drop on that cell.
                InventoryGui gui = InventoryGui.instance;
                ArmsEngine.Box b = ArmsEngine.PlayerBox;
                Player me = Player.m_localPlayer;
                if (right || gui == null || me == null || b == null || gui.m_dragGo == null || !b.Cells.TryGet(key, out int c)) return;
                Vector2i at = b.PosOf(c);
                gui.OnSelectedItem(gui.m_playerGrid, me.GetInventory().GetItemAt(at.x, at.y), at, InventoryGrid.Modifier.Select);
                return;
            }
            Player p = Player.m_localPlayer;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            SlotDef def = SlotRegistry.Get(key);
            if (p == null || box == null || def == null || !box.Cells.TryGet(key, out int cell)) return;
            Vector2i pos = box.PosOf(cell);
            ItemDrop.ItemData item = p.GetInventory().GetItemAt(pos.x, pos.y);
            if (item == null) return;

            if (def.Kind == SlotKind.Quick && !right)
            {
                p.UseItem(p.GetInventory(), item, fromInventoryGui: false);
                return;
            }
            if (def.Kind == SlotKind.Gear && p.IsItemEquiped(item))
            {
                p.UnequipItem(item);   // the keeper then moves it to the bag
                return;
            }
            if (def.Kind == SlotKind.Holder && right)
            {
                // What a right-click on it in the bag does: arrows become the ammunition in use, and stay in their slot.
                p.UseItem(p.GetInventory(), item, true);
                return;
            }
            if (!ArmsEngine.MoveToBag(p.GetInventory(), item))
                p.Message(MessageHud.MessageType.Center, VosText.L("vos_hall_msg_bag_full"));
        }

        // A hover text, using the game's own tooltip (its prefab is borrowed from a vanilla tooltip in the inventory screen).
        private static GameObject _tooltipPrefab;

        internal static void Tooltip(GameObject on, string topic, string text)
        {
            if (_tooltipPrefab == null && InventoryGui.instance != null)
            {
                foreach (UITooltip t in InventoryGui.instance.GetComponentsInChildren<UITooltip>(true))
                {
                    if (t.m_tooltipPrefab != null) { _tooltipPrefab = t.m_tooltipPrefab; break; }
                }
            }
            if (_tooltipPrefab == null) return;
            UITooltip tip = on.AddComponent<UITooltip>();
            tip.m_tooltipPrefab = _tooltipPrefab;
            tip.m_topic = topic;
            tip.m_text = text;
        }

        // ---- small builders ----------------------------------------------------------------------------------------------------------

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, bool raycast)
        {
            RectTransform rt = NewRect(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = raycast;
            if (sprite == null && raycast) img.color = new Color(0f, 0f, 0f, 0f);
            return img;
        }

        private static RawImage NewRawImage(string name, Transform parent)
        {
            RectTransform rt = NewRect(name, parent);
            RawImage img = rt.gameObject.AddComponent<RawImage>();
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI NewText(string name, Transform parent, float size, TextAlignmentOptions align, Color color)
        {
            RectTransform rt = NewRect(name, parent);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null) t.font = _font;
            if (_fontMaterial != null) t.fontSharedMaterial = _fontMaterial;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.richText = true;
            return t;
        }

        // Top-left origin, y down, in panel units.
        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void Inset(RectTransform rt, float by)
        {
            Stretch(rt);
            rt.offsetMin = new Vector2(by, by);
            rt.offsetMax = new Vector2(-by, -by);
        }

        // ---- input on the figure and the hands -------------------------------------------------------------------------------------

        private sealed class DollHandler : MonoBehaviour, IPointerDownHandler, IDropHandler, IDragHandler
        {
            public void OnPointerDown(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left) DressWithCarried();
            }

            public void OnDrop(PointerEventData e) => DressWithCarried();

            public void OnDrag(PointerEventData e)
            {
                if (InventoryGui.instance != null && InventoryGui.instance.m_dragGo != null) return;
                TurnFigure(-e.delta.x * 0.6f);
            }
        }

        private sealed class SocketHandler : MonoBehaviour, IPointerDownHandler
        {
            public string Key;

            public void OnPointerDown(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left) ClickSocket(Key, false);
                else if (e.button == PointerEventData.InputButton.Right) ClickSocket(Key, true);
            }
        }

        private sealed class HandHandler : MonoBehaviour, IPointerDownHandler, IDropHandler
        {
            public bool Left;

            public void OnPointerDown(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left) ClickHand(Left);
            }

            public void OnDrop(PointerEventData e) => DressWithCarried();
        }
    }
}
