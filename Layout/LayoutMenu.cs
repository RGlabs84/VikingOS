using System.Collections.Generic;
using UnityEngine;
using BarrkUI.Configuration;
using BarrkUI.UI;
using SharedUI;

namespace BarrkUI.Layout
{
    // The VikingOS layout menu (F10): a search row across the top, the presets and the frame picker, an inset scrolling list, a
    // details pane, and a footer of hints.
    //
    // WHY A MENU AS WELL AS THE OVERLAY. Direct manipulation is the right tool for "put that over there"
    // and the wrong one for everything else. There are several hundred adjustable elements; finding one
    // by pointing at it means knowing where it already is, which is no help when it is behind something,
    // currently hidden, or the thing you want to move is a 4-pixel icon. And a mouse cannot express
    // "exactly 12 units left". The list answers those: search by name, see everything you have changed in
    // one place, and type numbers.
    //
    // Both drive the same LayoutEngine, so neither is a second implementation of anything.
    //
    // 0.11.4 (menus schema v2 + 9L): the menu is a VosWindow (UI/VosWindow.cs), registered with the VosWindows registry as
    // "VikingOS.LayoutMenu". The window class now does what this file used to do by hand - the frame and title, dragging by any
    // empty part, remembering and clamping the place, the Close button and the footer, the floating tooltips - and the registry
    // does the cursor, the game's input, the wheel, Esc and the vanilla-menu close. What stays here is the CONTENT, now laid out
    // with GUILayout so that a button is as wide as its words (German and Russian run about a third longer than English).
    //
    // EVERY WAY OF CLOSING IT IS THE SAME WAY OUT. Closing the window IS leaving edit mode (the window is the editor's face), so
    // the Close button, Esc, the pause menu, the editor key, the player dying and a cutscene all end in LayoutEditor.SetActive(false):
    // the one exit path, which commits whatever the editor had pending, lets go of the text focus and closes this window.
    internal static class LayoutMenu
    {
        public const string WindowId = "VikingOS.LayoutMenu";

        // Every IMGUI control this menu names starts with ControlPrefix, and HasTextFocus below decides
        // "is the player typing in our menu" purely by testing for it - so the prefix, the search field
        // and the numeric fields all have to agree. One constant rather than three literals, which is
        // what let the 0.6.0 rename move them without silently breaking the edit-mode key guard.
        private const string ControlPrefix = "VikingOS.";
        private const string SearchFieldName = ControlPrefix + "LayoutSearch";
        private const string PresetFieldName = ControlPrefix + "PresetName";
        private const int MaxRows = 160;      // filtered rows drawn before we ask for a narrower search
        private const float RollButtonWidth = 36f;

        // ---- presets ---------------------------------------------------------------------------------
        //
        // One text field doing two jobs: it is the name a Save writes to, and it is what the ◀ ▶ arrows
        // write into as they walk the saved list. So picking an existing preset and then editing the name
        // is "save a copy", with no separate mode and no second field.
        //
        // IMGUI has no dropdown, and building one means an overlay that has to out-draw the list beneath it
        // and swallow clicks that miss - a fair amount of machinery for a control that is usually cycling
        // between two or three entries. The arrows are the honest version.
        private static string _presetName = string.Empty;
        private static int _presetIndex = -1;

        // The outcome of the last Save/Load/Delete. These operations touch the disk and can fail for real
        // reasons - a name with a slash in it, a read-only folder - and a button that silently does nothing
        // is indistinguishable from one that is broken.
        private static string _presetMessage;
        private static float _presetMessageUntil;

        private static Vector2 _scroll;
        private static string _search = string.Empty;
        private static bool _changedOnly;
        private static LayoutTarget _selected;

        // Edited as text rather than parsed live, so a half-typed "-" or "1." does not get read as a
        // number and snap the element somewhere silly between keystrokes. Committed on Enter or focus loss.
        private static readonly Dictionary<string, string> _fieldText = new Dictionary<string, string>();
        private static string _fieldOwnerId;

        private static readonly List<LayoutTarget> _filtered = new List<LayoutTarget>();
        private static int _filteredOnFrame = -1;

        public static LayoutTarget Selected => _selected;

        // ---- what the controls were built for (menus schema v2, rule 11) ---------------------------------
        //
        // GUILayout needs the same controls in every pass of a frame: the Layout pass counts them, the passes after it draw and
        // click against that count. Four things in this menu add or remove controls - which element is selected (the details pane
        // is a different shape with none), the "not on screen" notice, the line that reports a Save or Load, and the rolled-up
        // state - and each is asked for from the middle of a pass: by a click in this window, or by the editor, which selects the
        // element under the mouse in the OnGUI that is about to draw this window. So each is only REQUESTED when it happens and
        // taken up at the next Layout pass, BEFORE anything is laid out (LatchAtLayout, from Draw).
        //
        // That is what VosWindow.Queue would do, with one difference that matters here: the rolled-up state also decides the
        // status line and the footer, which Draw is handed BEFORE it runs a queue. A queued flip would leave those one pass behind
        // the body, and the control count of that pass would not match the next. So the roll-up is applied here, the same way.
        private static LayoutTarget _pendingSelect;
        private static bool _hasPendingSelect;
        private static bool _rollPending;
        private static string _shownMessage;
        private static string _shownNotice;

        // Called by the EDITOR when the player clicks an element in the world: the details pane follows
        // the click, and nothing else happens - the mouse is already on the thing, so it needs no pin,
        // no outline and no halo to be found.
        public static void Select(LayoutTarget target)
        {
            LayoutTarget current = _hasPendingSelect ? _pendingSelect : _selected;
            if (current == target) return;

            _pendingSelect = target;
            _hasPendingSelect = true;
        }

        // Called when a row in the LIST is clicked, which is the opposite situation: the player is asking
        // about an element they cannot point at. So this also selects it in the world - the editor pins
        // it, outlines it, gives it the grips and the arrow keys, and pulses a halo round it for a few
        // seconds so it can be found on screen.
        //
        // The pin is asserted even when the row was already selected: clicking it again is how you ask
        // "where is it?" a second time.
        private static void SelectFromList(LayoutTarget target)
        {
            _pendingSelect = target;
            _hasPendingSelect = true;
            LayoutEditor.OnMenuSelected(target);
        }

        // The way back out. A selection made from the list is a PIN in the editor - it outranks hover, it
        // owns the arrow keys and the corner grips, and it survives until something replaces it - so
        // without this there is no way to say "none of them", and the keys keep steering an element you
        // have stopped looking at. The tester's words: "there is no unselect method".
        //
        // The same thing happens by clicking bare screen in the world; both end up in
        // LayoutEditor.ClearMenuSelection so there is one definition of nothing-selected.
        private static void Deselect()
        {
            _pendingSelect = null;
            _hasPendingSelect = true;
            LayoutEditor.ClearMenuSelection();
        }

        public static void Reset()
        {
            _selected = null;
            _pendingSelect = null;
            _hasPendingSelect = false;
            _search = string.Empty;
            _changedOnly = false;
            _scroll = Vector2.zero;
            _fieldText.Clear();

            // Re-read the folder rather than trusting the cached list: the player may have dropped a preset
            // in by hand, or copied one from somebody else, since the last time the menu was open.
            LayoutPresets.Refresh();
            _presetMessage = null;
            _shownMessage = null;
            _shownNotice = null;
        }

        // At the Layout pass - the first of a frame - the requests above are taken up and the lines that come and go are decided
        // once; the passes after it draw exactly what was counted.
        private static void LatchAtLayout()
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.Layout) return;

            if (_rollPending)
            {
                _rollPending = false;
                Expanded = !Expanded;
            }

            if (_hasPendingSelect)
            {
                _selected = _pendingSelect;
                _fieldText.Clear();
                _fieldOwnerId = _selected?.Id;
                _hasPendingSelect = false;
                _pendingSelect = null;
            }

            _shownMessage = _presetMessage != null && Time.unscaledTime < _presetMessageUntil ? _presetMessage : null;
            _shownNotice = Notice();
        }

        // True while one of this menu's text fields holds the keyboard. The editor's own single-key
        // shortcuts - arrows, [ and ], + and - - must all stand down while it is, or typing "-12" into the
        // X field also rotates and shrinks whatever the mouse happens to be over. So must VALHEIM's, via
        // SharedUI.UIFocus, which postfixes Chat.HasFocus() - the flag Minimap.Update (47165),
        // Player.TakeInput and every other vanilla hotkey gate consults.
        //
        // SAMPLED IN OnGUI, CACHED, AND READ FROM ANYWHERE. GUI.GetNameOfFocusedControl() is only
        // meaningful inside an IMGUI pass; called from Update it does not report the focused control, so
        // the original property answered "no" to everything asking from Update - which is exactly where
        // the vanilla hotkey gates live. Typing a word with an M in it into the search box opened the map.
        private static bool _hasTextFocus;

        public static bool HasTextFocus => _hasTextFocus;

        // Called at the END of the menu's own OnGUI, when the focus state is real.
        private static void SampleTextFocus()
        {
            string focused = GUI.GetNameOfFocusedControl();
            _hasTextFocus = !string.IsNullOrEmpty(focused)
                            && focused.StartsWith(ControlPrefix, System.StringComparison.Ordinal);

            // Announced from here as well as from LayoutEditor.Tick, so the very first frame of focus is
            // already covered rather than leaking one frame of keystrokes into the game.
            UIFocus.SetHasTextFocus(LayoutEditor.WindowId, _hasTextFocus);
        }

        // The menu is only drawn while edit mode is up, so nothing samples the focus once it closes -
        // which would otherwise leave the flag stuck on and the keyboard dead.
        public static void ForgetTextFocus()
        {
            _hasTextFocus = false;
        }

        // ---- the window -----------------------------------------------------------------------------
        //
        // Menus schema v2 (libs-Tools/IMPLEMENTATIONS/MENUS-SCHEMA-V2.md): a VosWindow, so it is dragged by any empty part, kept on
        // the screen, never taller than it, closed by its own Close button and by Esc, and its place is saved ONCE when the mouse
        // is let go (ConfigManager.layoutMenuX / Y, pixels, 24 by default) - not on every dragged frame, which rewrites the whole
        // .cfg (the bug this workspace found shipped in Fatty on 2026-08-04).
        //
        // It rolls up to a title, a button and Close: Expanded is the config entry, and the size is a FUNCTION of it, so the window
        // is asked for its size again on every draw.
        private static readonly VosWindow _window =
            new VosWindow(WindowId, DesignSize, () => ConfigManager.layoutMenuX, () => ConfigManager.layoutMenuY);

        private static bool _registered;
        private static bool _wantOpen;

        // Called once, from LayoutEditor's static constructor, so the registry knows the window before the first F10.
        public static void EnsureRegistered()
        {
            if (_registered) return;
            _registered = true;

            // withInventory and withMap are TRUE, and they are the one place in VikingOS where that is the point: this is the window
            // that arranges the game's own screens, and the inventory and the map are among them. It stays up over both so that the
            // player can open them and move them with the menu beside them. The pause menu still closes it (the registry's rule 9
            // has no exception for that), and so does every other VikingOS window that opens (rule 10).
            //
            // Closing is leaving edit mode: see CloseFromRegistry.
            VosWindows.Register(WindowId, () => _window.IsOpen || _wantOpen, CloseFromRegistry,
                modal: true, withInventory: true, withMap: true);
        }

        // The registry's way of closing it (Esc, the pause menu, another window opening). Leaving edit mode is how this window
        // closes: SetActive(false) commits what the editor holds and ends in CloseWindow below.
        private static void CloseFromRegistry()
        {
            if (LayoutEditor.Active) LayoutEditor.SetActive(false);
            else CloseWindow();
        }

        // From LayoutEditor.SetActive(true). The window itself opens at the next draw, in OnGUI: its size is measured with the
        // theme's styles, which only exist after the first draw of a theme.
        public static void Open()
        {
            EnsureRegistered();
            _wantOpen = true;
        }

        // From LayoutEditor.SetActive(false), the one way out of edit mode.
        public static void CloseWindow()
        {
            _wantOpen = false;
            _window.Close();
        }

        public static bool IsWindowOpen => _window.IsOpen;

        // Where the window is, for the editor: a click that lands on it is the window's, not the world's.
        public static Rect CurrentRect => _window.Rect;

        private static bool Expanded
        {
            get => ConfigManager.layoutMenuOpen == null || ConfigManager.layoutMenuOpen.Value;
            set { if (ConfigManager.layoutMenuOpen != null) ConfigManager.layoutMenuOpen.Value = value; }
        }

        private static Vector2 DesignSize() => Expanded ? ExpandedSize() : CollapsedSize();

        private static Vector2 ExpandedSize()
        {
            float margin = GiltFrameTheme.S(24f);

            // Never narrower than the rolled-up window, which is sized to its title: at a large UI font on a
            // small screen the 45%-of-width cap can come in under what the title needs, and Title clips
            // rather than wraps.
            return new Vector2(
                Mathf.Max(CollapsedSize().x, Mathf.Min(GiltFrameTheme.S(560f), Screen.width * 0.45f)),
                Mathf.Min(GiltFrameTheme.S(880f), Screen.height - margin * 2f));
        }

        // The version is read from the plugin rather than typed here, so it cannot drift from what is
        // actually running - which matters when someone reports a bug from a screenshot.
        private static string TitleText => VosText.L("vos_layout_title", Plugin.PluginVersion);

        private static Vector2 CollapsedSize()
        {
            // Measured, not guessed. GiltFrameTheme.Title has wordWrap off and TextClipping.Clip, so a
            // window too narrow for its title does not wrap or overflow - it silently cuts the text off,
            // which is exactly how the title ended up unreadable twice already. The font also grows with
            // UIFontSizeDelta, so no fixed width is safe. The same for the button row: Close is as wide as its words.
            float titleW = GiltFrameTheme.Title.CalcSize(new GUIContent(TitleText)).x;
            float closeW = Mathf.Max(GiltFrameTheme.S(140f), GiltFrameTheme.Button.CalcSize(new GUIContent(VosText.L("vos_ui_close"))).x + 16f);
            float rowW = 2f * (GiltFrameTheme.Band + GiltFrameTheme.Pad) + GiltFrameTheme.S(RollButtonWidth) + closeW + GiltFrameTheme.S(12f);

            float rowH = GiltFrameTheme.Button.CalcSize(new GUIContent("Xg")).y + GiltFrameTheme.S(14f);

            return new Vector2(
                Mathf.Max(GiltFrameTheme.Band * 2f + 28f + titleW + 12f, rowW),
                GiltFrameTheme.Band * 2f + GiltFrameTheme.TitleHeight + GiltFrameTheme.FooterHeight + rowH);
        }

        public static void Draw()
        {
            LatchAtLayout();

            // Opens here rather than from SetActive, which runs in Update: see Open.
            if (_wantOpen && !_window.IsOpen)
            {
                _wantOpen = false;
                _window.Open();
            }

            bool expanded = Expanded;

            // Close is read AFTER Draw returns (the window's rule 10b); LayoutEditor.SetActive(false) is the one way out of edit mode.
            bool closeClicked = _window.Draw(
                TitleText,
                DrawHeader,
                DrawBody,
                expanded ? HintText() : null,
                DrawButtons,
                "vos_ui_close",
                expanded ? "vos_layout_footer" : "vos_layout_footer_small");

            // After the window has drawn, so the focus IMGUI reports is this frame's.
            SampleTextFocus();

            if (closeClicked) LayoutEditor.SetActive(false);
        }

        // The editor's own usage lines, in the status line under the list. They were the footer: the footer is now the window's.
        // The edit-mode key is the player's own (it can be rebound), so it is a word in the sentence.
        private static string HintText()
        {
            bool sections = ConfigManager.layoutSectionMode == null || ConfigManager.layoutSectionMode.Value;
            return VosText.L(sections ? "vos_layout_hint_whole" : "vos_layout_hint_piece", ConfigManager.layoutEditorKey.Value);
        }

        // ---- the bottom row ---------------------------------------------------------------------------

        private static void DrawButtons()
        {
            bool expanded = Expanded;

            GUIContent roll = VosWindow.Tip(expanded ? "▼" : "▲", L(expanded ? "vos_layout_rollup_tip" : "vos_layout_rolldown_tip"));
            if (GUILayout.Button(roll, GiltFrameTheme.Button, GUILayout.Width(GiltFrameTheme.S(RollButtonWidth))))
            {
                // Rule 11: this adds and removes every control above it, so it is only requested here and done at the next Layout
                // pass (LatchAtLayout), never inside the callback.
                _rollPending = true;
            }
        }

        // ---- the header: search, presets, frame ----------------------------------------------------------

        private static float RowH => GiltFrameTheme.S(26f);
        private static float Gap => GiltFrameTheme.S(8f);

        private static string L(string key, params object[] words) => VosText.L(key, words);

        private static void DrawHeader()
        {
            if (!Expanded) return;

            // One label column for the three rows, as wide as the widest of the three words in this language.
            GUIStyle header = GiltFrameTheme.Header;
            float labelW = GiltFrameTheme.S(56f);
            labelW = Mathf.Max(labelW, header.CalcSize(new GUIContent(L("vos_layout_search"))).x + 6f);
            labelW = Mathf.Max(labelW, header.CalcSize(new GUIContent(L("vos_layout_preset"))).x + 6f);
            labelW = Mathf.Max(labelW, header.CalcSize(new GUIContent(L("vos_layout_frame"))).x + 6f);
            labelW = Mathf.Ceil(labelW);

            DrawSearchRow(labelW);
            GUILayout.Space(Gap);
            DrawPresetRows(labelW);
            DrawFrameRow(labelW);
            GUILayout.Space(Gap);
        }

        private static void DrawSearchRow(float labelW)
        {
            GUILayout.BeginHorizontal();

            GUILayout.Label(VosWindow.Tip(L("vos_layout_search"), L("vos_layout_search_tip")), GiltFrameTheme.Header,
                GUILayout.Width(labelW), GUILayout.Height(RowH));

            GUI.SetNextControlName(SearchFieldName);
            _search = GUILayout.TextField(_search ?? string.Empty, 40, GiltFrameTheme.Field,
                GUILayout.ExpandWidth(true), GUILayout.MinWidth(GiltFrameTheme.S(60f)), GUILayout.Height(RowH));

            GUILayout.Space(Gap);

            GUIContent changedContent = VosWindow.Tip("  " + L("vos_layout_changed_only"), L("vos_layout_changed_only_tip"));
            bool changedOnly = GUILayout.Toggle(_changedOnly, changedContent, GiltFrameTheme.Note,
                GUILayout.Width(Mathf.Ceil(GiltFrameTheme.Note.CalcSize(changedContent).x) + GiltFrameTheme.S(24f)), GUILayout.Height(RowH));

            if (changedOnly != _changedOnly)
            {
                _changedOnly = changedOnly;
                _scroll = Vector2.zero;
            }

            GUILayout.EndHorizontal();
        }

        // A button as wide as its words (with the window's own slack), sharing the row with the others that are.
        private static bool FlexButton(GUIContent content, GUIStyle style)
        {
            return GUILayout.Button(content, style, GUILayout.MinWidth(FlexMinW(content, style)), GUILayout.ExpandWidth(true), GUILayout.Height(RowH));
        }

        private static float FlexMinW(GUIContent content, GUIStyle style) => Mathf.Ceil(style.CalcSize(content).x) + 8f;

        // Two rows: the name with its arrows, then the four things to do with it. Four words and two arrows will not share one row
        // with a name box once the words are German.
        private static void DrawPresetRows(float labelW)
        {
            float arrowW = GiltFrameTheme.S(26f);
            float small = GiltFrameTheme.S(4f);

            // The arrows walk the saved list. Disabled with nothing saved, rather than hidden, so the
            // control keeps its shape and the row does not reflow the first time a preset is written.
            IReadOnlyList<string> names = LayoutPresets.Names;

            GUILayout.BeginHorizontal();

            GUILayout.Label(VosWindow.Tip(L("vos_layout_preset"), L("vos_layout_preset_tip")), GiltFrameTheme.Header,
                GUILayout.Width(labelW), GUILayout.Height(RowH));

            GUI.enabled = names.Count > 0;
            if (GUILayout.Button(VosWindow.Tip("◀", L("vos_layout_preset_prev_tip")), GiltFrameTheme.Button, GUILayout.Width(arrowW), GUILayout.Height(RowH)))
                CyclePreset(-1);
            GUI.enabled = true;

            GUILayout.Space(small);

            GUI.SetNextControlName(PresetFieldName);
            string typed = GUILayout.TextField(_presetName ?? string.Empty, LayoutPresets.MaxNameLength, GiltFrameTheme.Field,
                GUILayout.ExpandWidth(true), GUILayout.MinWidth(GiltFrameTheme.S(60f)), GUILayout.Height(RowH));

            // Typing breaks the link to the cycler's position: the name in the box is no longer "the preset
            // the arrows are pointing at", so the next ◀ or ▶ starts from the top rather than from wherever
            // the arrows happened to be before the edit.
            if (typed != _presetName)
            {
                _presetName = typed;
                _presetIndex = -1;
            }

            GUILayout.Space(small);

            GUI.enabled = names.Count > 0;
            if (GUILayout.Button(VosWindow.Tip("▶", L("vos_layout_preset_next_tip")), GiltFrameTheme.Button, GUILayout.Width(arrowW), GUILayout.Height(RowH)))
                CyclePreset(1);
            GUI.enabled = true;

            GUILayout.EndHorizontal();
            GUILayout.Space(small);

            bool named = !string.IsNullOrWhiteSpace(_presetName);
            // A demo's shown name ("Example: Modded Server") and its file name are the same preset (ShippedLayout.FileOf).
            string file = ShippedLayout.FileOf(_presetName);
            bool exists = named && LayoutPresets.Exists(file);

            // What was clicked is only noted while the row is open and acted on once it is closed: these touch the disk and the
            // whole layout, and a fault in them must not leave a GUILayout group open.
            bool doSave = false, doLoad = false, doDelete = false, doDefault = false;

            // Save doubles as overwrite, and says so rather than refusing - the name is right there in the
            // box, and a player who typed an existing name meant that one.
            GUIContent saveContent = exists
                ? VosWindow.Tip(L("vos_layout_update"), L("vos_layout_update_tip"))
                : VosWindow.Tip(L("vos_layout_save"), L("vos_layout_save_tip"));
            GUIContent loadContent = VosWindow.Tip(L("vos_layout_load"), L("vos_layout_load_tip"));
            GUIContent deleteContent = VosWindow.Tip(L("vos_layout_delete"), L("vos_layout_delete_tip"));
            GUIContent defaultContent = VosWindow.Tip(L("vos_layout_default"), L("vos_layout_default_tip", LayoutDefaults.OverridePresetName));

            // Four words share the row only while they fit it. In a language whose words run long (Russian's "По умолчанию" was
            // cut short at 1280 wide, 2026-12-07) the row becomes two rows of two, so no word is ever clipped: a player's own
            // translation file can be any length.
            float need = FlexMinW(saveContent, GiltFrameTheme.Button) + FlexMinW(loadContent, GiltFrameTheme.Primary)
                         + FlexMinW(deleteContent, GiltFrameTheme.Button) + FlexMinW(defaultContent, GiltFrameTheme.Button)
                         + 3f * small + 3f * Mathf.Max(GiltFrameTheme.Button.margin.left, GiltFrameTheme.Button.margin.right);
            float avail = _window.Rect.width - 2f * (GiltFrameTheme.Band + GiltFrameTheme.Pad);
            bool twoRows = need > avail;

            GUILayout.BeginHorizontal();

            GUI.enabled = named;
            if (FlexButton(saveContent, GiltFrameTheme.Button)) doSave = true;
            GUILayout.Space(small);

            // Load is the destructive one - it resets every element the preset does not name - so it is
            // Primary-styled to read as the deliberate action, and LayoutStore.Backup() underneath it makes
            // an accidental click undoable by renaming one file. Same bargain as "Reset all".
            GUI.enabled = exists;
            if (FlexButton(loadContent, GiltFrameTheme.Primary)) doLoad = true;
            if (twoRows)
            {
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                GUILayout.Space(small);
                GUILayout.BeginHorizontal();
                GUI.enabled = exists;
            }
            else
            {
                GUILayout.Space(small);
            }

            if (FlexButton(deleteContent, GiltFrameTheme.Button)) doDelete = true;
            GUILayout.Space(small);

            // The way back to the shipped screen, and it lives on the PRESET row rather than beside "Reset
            // all" for two reasons: that row needs an element selected before it is drawn at all, and this
            // is a preset in every sense that matters - if a preset called "Default" exists it is what this
            // button applies. Says which of the two it used, because "Default arrangement" meaning the
            // built-in one and meaning your own saved screen are worth telling apart.
            GUI.enabled = true;
            if (FlexButton(defaultContent, GiltFrameTheme.Button)) doDefault = true;

            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (doSave)
            {
                Say(LayoutPresets.Save(file, out string saved), saved);
            }

            if (doLoad)
            {
                Say(LayoutPresets.Load(file, out string loaded), loaded);

                // The details pane's number boxes are holding the OUTGOING layout's values as text.
                _fieldText.Clear();
            }

            if (doDelete)
            {
                Say(LayoutPresets.Delete(file, out string deleted), deleted);
                _presetIndex = -1;
            }

            if (doDefault)
            {
                bool own = LayoutDefaults.OverridePresetPresent();
                LayoutDefaults.Reapply();
                _fieldText.Clear();

                Say(true, own
                    ? L("vos_layout_default_own", LayoutDefaults.OverridePresetName)
                    : L("vos_layout_default_shipped", LayoutDefaults.OverridePresetName));
            }

            // The message line, while it lasts. Decided at the Layout pass (LatchAtLayout), so the controls stay the same count.
            if (_shownMessage != null)
            {
                GUILayout.Space(small);
                GUILayout.Label(_shownMessage, GiltFrameTheme.Note);
            }

            GUILayout.Space(Gap);
        }

        // Walks the saved list and writes the name into the field. Wraps at both ends, and starts from the
        // top when the field holds something the list does not - which is the state after any typing.
        private static void CyclePreset(int direction)
        {
            IReadOnlyList<string> names = LayoutPresets.Names;
            if (names.Count == 0) return;

            if (_presetIndex < 0 || _presetIndex >= names.Count)
            {
                _presetIndex = direction > 0 ? 0 : names.Count - 1;
            }
            else
            {
                _presetIndex = (_presetIndex + direction + names.Count) % names.Count;
            }

            _presetName = ShippedLayout.ShownAs(names[_presetIndex]);

            // Cycling is a pointing gesture, not typing - hand the keyboard back so the next arrow press
            // is not swallowed by the text field the player never asked to be in.
            GUI.FocusControl(null);
        }

        private static void Say(bool ok, string message)
        {
            _presetMessage = message;

            // A failure is worth reading twice; a success is a receipt. Both clear themselves, because a
            // stale line about a preset saved five minutes ago is worse than no line at all.
            _presetMessageUntil = Time.unscaledTime + (ok ? 5f : 10f);
        }

        // ---- the frame picker --------------------------------------------------------------------------
        //
        // IN THE MENU AS WELL AS IN THE CONFIG, because a frame is the one setting whose whole value is
        // seeing it. Reading "Serpent" in a list of twenty entries tells you nothing; clicking through four
        // of them while the window you are clicking in wears each one tells you everything, and the window
        // repaints in the new carving on the very next frame.
        //
        // Same arrows-and-a-name idiom as the preset row directly above it, on purpose: they are the same
        // gesture (step through a short list of named things), so they should not be two different controls.
        private static readonly FrameStyle[] FrameStyles =
        {
            FrameStyle.Gilt, FrameStyle.Runic, FrameStyle.Serpent, FrameStyle.Ironbound
        };

        // The words for each style, in the order above: its name and what it looks like.
        private static readonly string[] FrameNameKeys =
        {
            "vos_layout_frame_gilt", "vos_layout_frame_runic", "vos_layout_frame_serpent", "vos_layout_frame_ironbound"
        };

        private static readonly string[] FrameBlurbKeys =
        {
            "vos_layout_frame_gilt_blurb", "vos_layout_frame_runic_blurb", "vos_layout_frame_serpent_blurb", "vos_layout_frame_ironbound_blurb"
        };

        private static void DrawFrameRow(float labelW)
        {
            if (ConfigManager.frameStyle == null) return;

            float arrowW = GiltFrameTheme.S(26f);
            float small = GiltFrameTheme.S(4f);

            int index = System.Array.IndexOf(FrameStyles, ConfigManager.frameStyle.Value);
            if (index < 0) index = 0;

            // The name and what it looks like, because "Ironbound" is a word and not a picture. Written into
            // the button itself so the whole plate is the target rather than a label beside a small arrow. It wraps: the blurb
            // is the longest line in the menu once it is translated.
            string plate = L("vos_layout_frame_plate", L(FrameNameKeys[index]), L(FrameBlurbKeys[index]));
            GUIContent plateContent = VosWindow.Tip(plate, L("vos_layout_frame_plate_tip"));

            float plateW = Mathf.Max(GiltFrameTheme.S(80f),
                _window.Rect.width - 2f * (GiltFrameTheme.Band + GiltFrameTheme.Pad) - labelW - 2f * (arrowW + small));
            float plateH = Mathf.Max(RowH, PlateStyle().CalcHeight(plateContent, plateW));

            GUILayout.BeginHorizontal();

            GUILayout.Label(VosWindow.Tip(L("vos_layout_frame"), L("vos_layout_frame_tip")), GiltFrameTheme.Header,
                GUILayout.Width(labelW), GUILayout.Height(RowH));

            if (GUILayout.Button(VosWindow.Tip("◀", L("vos_layout_frame_prev_tip")), GiltFrameTheme.Button, GUILayout.Width(arrowW), GUILayout.Height(plateH)))
            {
                Step(index, -1);
            }
            GUILayout.Space(small);

            if (GUILayout.Button(plateContent, PlateStyle(), GUILayout.ExpandWidth(true), GUILayout.MinWidth(0f), GUILayout.Height(plateH)))
            {
                Step(index, 1);   // clicking the plate walks forward, so the common case is one target
            }
            GUILayout.Space(small);

            if (GUILayout.Button(VosWindow.Tip("▶", L("vos_layout_frame_next_tip")), GiltFrameTheme.Button, GUILayout.Width(arrowW), GUILayout.Height(plateH)))
            {
                Step(index, 1);
            }

            GUILayout.EndHorizontal();
        }

        // Wraps both ways, so the list has no ends to get stuck against. Written to config on the click,
        // which is safe here in a way it is not during a drag: this is one discrete act, not sixty a second.
        private static void Step(int index, int by)
        {
            int next = ((index + by) % FrameStyles.Length + FrameStyles.Length) % FrameStyles.Length;
            ConfigManager.frameStyle.Value = FrameStyles[next];
        }

        // ---- styles of our own, rebuilt when the theme rebuilds its own ---------------------------------------

        private static GUIStyle _plate, _plateSource;
        private static GUIStyle _idLine, _idLineSource;
        private static GUIStyle _inset;

        private static GUIStyle PlateStyle()
        {
            if (_plate == null || !ReferenceEquals(_plateSource, GiltFrameTheme.Button))
            {
                _plateSource = GiltFrameTheme.Button;
                _plate = new GUIStyle(GiltFrameTheme.Button) { wordWrap = true };
            }
            return _plate;
        }

        // The element's path is one long word with no spaces: wrapped it would be cut in the middle, so it is a clipped line.
        private static GUIStyle IdLineStyle()
        {
            if (_idLine == null || !ReferenceEquals(_idLineSource, GiltFrameTheme.Note))
            {
                _idLineSource = GiltFrameTheme.Note;
                _idLine = new GUIStyle(GiltFrameTheme.Note) { wordWrap = false, clipping = TextClipping.Clip };
            }
            return _idLine;
        }

        // The list's well: a dark panel under the rows, the same 45% black the inset of the other panels is.
        private static GUIStyle InsetStyle()
        {
            if (_inset == null || _inset.normal.background == null)
            {
                var tex = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                tex.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.45f));
                tex.Apply();
                _inset = new GUIStyle { padding = new RectOffset(4, 4, 4, 4), normal = { background = tex } };
            }
            return _inset;
        }

        // ---- the body: the list, then the details --------------------------------------------------------

        private static void DrawBody()
        {
            if (!Expanded) return;

            DrawList();
            GUILayout.Space(Gap);
            DrawDetails();
        }

        // Selection can outlive a world change, and the element it named may simply not be there any more -
        // or be one of the many that only exist while their panel is open. Saying so is worth a row,
        // because otherwise the fields look broken rather than inapplicable.
        private static string Notice()
        {
            if (_selected == null) return null;
            if (LayoutEngine.TryGetScreenRect(_selected, out _, out _)) return null;

            return L("vos_layout_not_on_screen", DisplayName(_selected));
        }

        // The element's name for the player. Its Label (and its Id, the key everything is saved under) stay English: the console
        // command and the log find an element by Label. A name the game gave it that we have no friendly word for shows as the
        // game's own.
        public static string DisplayName(LayoutTarget target)
        {
            if (target == null) return string.Empty;
            if (target.Leaf != null && ElementKeys.TryGetValue(target.Leaf, out string key)) return VosText.L(key);
            return target.Label;
        }

        // One key for each name LayoutDiscovery gives a friendly label (LayoutTarget.cs, FriendlyNames), looked up by the object's own name.
        private static readonly Dictionary<string, string> ElementKeys = new Dictionary<string, string>
        {
            { "healthpanel", "vos_layout_el_healthpanel" },
            { "staminapanel", "vos_layout_el_staminapanel" },
            { "eitrpanel", "vos_layout_el_eitrpanel" },
            { "adrenalinepanel", "vos_layout_el_adrenalinepanel" },
            { "StatusEffects", "vos_layout_el_statuseffects" },
            { "HotKeyBar", "vos_layout_el_hotkeybar" },
            { "MiniMap", "vos_layout_el_minimap" },
            { "small", "vos_layout_el_small" },
            { "large", "vos_layout_el_large" },
            { "crosshair", "vos_layout_el_crosshair" },
            { "GuardianPower", "vos_layout_el_guardianpower" },
            { "EventBar", "vos_layout_el_eventbar" },
            { "action_progress", "vos_layout_el_action_progress" },
            { "BuildHud", "vos_layout_el_buildhud" },
            { "ShipHud", "vos_layout_el_shiphud" },
            { "MountHud", "vos_layout_el_mounthud" },
            { "Player", "vos_layout_el_player" },
            { "Crafting", "vos_layout_el_crafting" },
            { "Info", "vos_layout_el_info" },
            { "Container", "vos_layout_el_container" },
            { "root", "vos_layout_el_root" }
        };

        // The list is long by nature (several hundred elements), so it keeps a scroll view of its own: it takes the room the header
        // and the details leave, and at least 120 design pixels. Its rows are GUILayout buttons.
        private static void DrawList()
        {
            BuildFiltered();

            float rowH = RowH;

            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, InsetStyle(),
                GUILayout.ExpandHeight(true), GUILayout.MinHeight(GiltFrameTheme.S(120f)));

            if (_filtered.Count == 0)
            {
                GUILayout.Label(_changedOnly ? L("vos_layout_nothing_changed") : L("vos_layout_nothing_matches"), GiltFrameTheme.Note);
            }

            int shown = Mathf.Min(_filtered.Count, MaxRows);

            for (int i = 0; i < shown; i++)
            {
                LayoutTarget target = _filtered[i];
                bool isSelected = target == _selected;
                bool isChanged = LayoutEngine.IsCustomised(target);

                // The group marker matches the overlay's red border, so an entry here and a box out there
                // are recognisably the same thing.
                string prefix = target.IsGroup ? "▣ " : "· ";
                string suffix = isChanged ? "   ●" : string.Empty;

                GUIStyle style = isSelected ? GiltFrameTheme.Primary
                    : isChanged ? GiltFrameTheme.Value
                    : GiltFrameTheme.Row;

                if (GUILayout.Button(prefix + DisplayName(target) + suffix, style, GUILayout.Height(rowH)))
                {
                    SelectFromList(target);
                }
            }

            if (_filtered.Count > shown)
            {
                GUILayout.Label(L("vos_layout_more", _filtered.Count - shown), GiltFrameTheme.Note);
            }

            GUILayout.EndScrollView();

            // The well's edge. Drawn over the scroll view's rect once it has closed; only a repaint draws anything.
            Rect well = GUILayoutUtility.GetLastRect();
            GiltFrameTheme.DrawOutline(well, new Color(GiltFrameTheme.Gold.r, GiltFrameTheme.Gold.g, GiltFrameTheme.Gold.b, 0.32f), 1f);
        }

        private static void BuildFiltered()
        {
            // Once per frame: OnGUI runs several times and this walks every element.
            if (_filteredOnFrame == Time.frameCount) return;
            _filteredOnFrame = Time.frameCount;

            _filtered.Clear();

            string needle = string.IsNullOrEmpty(_search) ? null : _search.ToLowerInvariant();

            foreach (LayoutTarget target in LayoutEngine.Targets)
            {
                if (_changedOnly && !LayoutEngine.IsCustomised(target)) continue;

                if (needle != null)
                {
                    // Matched against the name the player sees, the English name and the id, so a path fragment typed
                    // out of the dump or out of layout.json finds its element - and so does the English name the
                    // guides and the forum use, whatever language the game is in.
                    bool hit = DisplayName(target).ToLowerInvariant().Contains(needle)
                               || target.Label.ToLowerInvariant().Contains(needle)
                               || target.Id.ToLowerInvariant().Contains(needle);
                    if (!hit) continue;
                }

                _filtered.Add(target);
            }
        }

        private static void DrawDetails()
        {
            if (_selected == null)
            {
                GUILayout.Label(L("vos_layout_pick"), GiltFrameTheme.Note);
                return;
            }

            float rowH = RowH;
            float gap = Gap;

            // One label column for the six number boxes, as wide as the widest word.
            float labelW = GiltFrameTheme.S(46f);
            foreach (string word in new[] { "X", "Y", "W", "H", L("vos_layout_scale"), L("vos_layout_turn") })
                labelW = Mathf.Max(labelW, GiltFrameTheme.Key.CalcSize(new GUIContent(word)).x + 6f);
            labelW = Mathf.Ceil(labelW);

            // ⚠️ THE PANEL BUTTON IS THE LIST'S HALF OF "grab whole sections".
            //
            // In the world, clicking inside a panel picks the whole panel up (Grab Whole Sections, on by
            // default). Through the SEARCH BOX there is no such gesture: you type "health", get the label
            // inside the health panel, and drag one number away from the bar it belongs to. This promotes
            // whatever is selected to the outermost panel it is part of, which is the same answer the
            // world gives - one definition of "section", reached two ways.
            //
            // Deselect and Whole panel sit on the NAME row, right beside the thing they act on.
            LayoutTarget section = LayoutEditor.SectionOf(_selected);
            bool canPromote = section != null && section != _selected;

            GUILayout.BeginHorizontal();

            ShadowLabel(DisplayName(_selected), GiltFrameTheme.Header,
                GUILayout.ExpandWidth(true), GUILayout.MinWidth(GiltFrameTheme.S(40f)), GUILayout.Height(rowH));

            GUIContent promote = VosWindow.Tip(
                "▣ " + (canPromote ? Shorten(DisplayName(section), 12) : L("vos_layout_whole_panel")),
                L("vos_layout_whole_panel_tip"));
            GUI.enabled = canPromote;
            if (GUILayout.Button(promote, GiltFrameTheme.Button,
                    GUILayout.Width(Mathf.Max(GiltFrameTheme.S(112f), GiltFrameTheme.Button.CalcSize(promote).x + 8f)), GUILayout.Height(rowH)))
            {
                SelectFromList(section);
            }
            GUI.enabled = true;

            GUILayout.Space(gap);

            GUIContent deselect = VosWindow.Tip(L("vos_layout_deselect"), L("vos_layout_deselect_tip"));
            if (GUILayout.Button(deselect, GiltFrameTheme.Button,
                    GUILayout.Width(Mathf.Max(GiltFrameTheme.S(96f), GiltFrameTheme.Button.CalcSize(deselect).x + 8f)), GUILayout.Height(rowH)))
            {
                Deselect();
            }

            GUILayout.EndHorizontal();

            if (_shownNotice != null)
            {
                GUILayout.Label(_shownNotice, GiltFrameTheme.Note);
            }

            GUILayout.Label(_selected.Id, IdLineStyle(), GUILayout.ExpandWidth(true), GUILayout.MinWidth(0f), GUILayout.Height(rowH));
            GUILayout.Space(gap);

            Vector2 offset = LayoutEngine.GetOffset(_selected);
            Vector2 size = LayoutEngine.GetSize(_selected);
            float scale = LayoutEngine.GetScale(_selected);
            float rotation = LayoutEngine.GetRotation(_selected);

            GUILayout.BeginHorizontal();
            float nx = Field("X", L("vos_layout_x_tip"), offset.x, "x", labelW);
            GUILayout.Space(gap);
            float ny = Field("Y", L("vos_layout_y_tip"), offset.y, "y", labelW);
            GUILayout.EndHorizontal();
            GUILayout.Space(gap);

            GUILayout.BeginHorizontal();
            float nw = Field("W", L("vos_layout_w_tip"), size.x, "w", labelW);
            GUILayout.Space(gap);
            float nh = Field("H", L("vos_layout_h_tip"), size.y, "h", labelW);
            GUILayout.EndHorizontal();
            GUILayout.Space(gap);

            GUILayout.BeginHorizontal();
            float ns = Field(L("vos_layout_scale"), L("vos_layout_scale_tip"), scale, "s", labelW);
            GUILayout.Space(gap);
            float nr = Field(L("vos_layout_turn"), L("vos_layout_turn_tip"), rotation, "r", labelW);
            GUILayout.EndHorizontal();
            GUILayout.Space(gap);

            if (nx != offset.x || ny != offset.y)
            {
                LayoutEngine.Nudge(_selected, new Vector2(nx - offset.x, ny - offset.y));
                Commit();
            }

            if (nw != size.x || nh != size.y)
            {
                // Straight through Resize with no anchor compensation: a typed number is an absolute
                // intent, not a corner being dragged, so there is no corner to hold still.
                LayoutEngine.Resize(_selected, new Vector2(nw - size.x, nh - size.y), Vector2.zero);
                Commit();
            }

            if (ns != scale)
            {
                LayoutEngine.SetScale(_selected, ns);
                Commit();
            }

            if (nr != rotation)
            {
                LayoutEngine.SetRotation(_selected, nr);
                Commit();
            }

            // ---- buttons -----------------------------------------------------------------------------
            // Noted while the row is open, acted on once it is closed (see the preset row).
            bool doResetThis = false, doTurn = false, doResetAll = false;

            GUILayout.BeginHorizontal();

            GUI.enabled = LayoutEngine.IsCustomised(_selected);
            if (FlexButton(VosWindow.Tip(L("vos_layout_reset_this"), L("vos_layout_reset_this_tip")), GiltFrameTheme.Button)) doResetThis = true;
            GUI.enabled = true;

            GUILayout.Space(gap);

            if (FlexButton(VosWindow.Tip(L("vos_layout_turn90"), L("vos_layout_turn90_tip")), GiltFrameTheme.Button)) doTurn = true;

            GUILayout.Space(gap);

            int changed = LayoutEngine.CustomisedCount;
            GUI.enabled = changed > 0;
            if (FlexButton(VosWindow.Tip(L("vos_layout_reset_all", changed), L("vos_layout_reset_all_tip")), GiltFrameTheme.Button)) doResetAll = true;
            GUI.enabled = true;

            GUILayout.EndHorizontal();

            if (doResetThis)
            {
                LayoutEngine.Reset(_selected);
                _fieldText.Clear();
                Commit();
            }

            if (doTurn)
            {
                LayoutEngine.SetRotation(_selected, rotation + 90f);
                _fieldText.Clear();
                Commit();
            }

            if (doResetAll)
            {
                LayoutEngine.ResetAll();
                _fieldText.Clear();
            }
        }

        // A label in the shadowed Header look, laid out as a GUILayout control.
        private static void ShadowLabel(string text, GUIStyle style, params GUILayoutOption[] options)
        {
            Rect r = GUILayoutUtility.GetRect(new GUIContent(text), style, options);
            GiltFrameTheme.DrawShadowed(r, text, style);
        }

        // A labelled number field that only writes back a value it can actually parse. It fills the half of the row it is given.
        //
        // The text lives in _fieldText while it is being edited so that intermediate states - "-", "1.",
        // an empty box mid-retype - are left alone instead of being read as a number. Anything unparseable
        // simply returns the current value, so the element does not move until the text means something.
        private static float Field(string label, string tip, float current, string key, float labelW)
        {
            // A change made anywhere else - dragging in the world, the arrow keys - has to show up here, so
            // the stored text is dropped whenever it no longer agrees with the engine.
            string fieldKey = key;
            if (_fieldOwnerId != _selected.Id)
            {
                _fieldText.Clear();
                _fieldOwnerId = _selected.Id;
            }

            if (!_fieldText.TryGetValue(fieldKey, out string text))
            {
                text = current.ToString("0.##");
            }
            else if (!float.TryParse(text, out float parsed) || !Mathf.Approximately(parsed, current))
            {
                // Only re-sync when the engine's value moved away from what this box says. Without that
                // check, typing would be undone every frame by the field rewriting itself.
                if (float.TryParse(text, out float shown) && !Mathf.Approximately(shown, current))
                {
                    text = current.ToString("0.##");
                }
            }

            GUILayout.BeginHorizontal(GUILayout.ExpandWidth(true));

            GUILayout.Label(VosWindow.Tip(label, tip), GiltFrameTheme.Key, GUILayout.Width(labelW), GUILayout.Height(RowH));

            GUI.SetNextControlName(ControlPrefix + "Field." + fieldKey);
            string edited = GUILayout.TextField(text, 10, GiltFrameTheme.Field,
                GUILayout.ExpandWidth(true), GUILayout.MinWidth(GiltFrameTheme.S(40f)), GUILayout.Height(RowH));

            GUILayout.EndHorizontal();

            _fieldText[fieldKey] = edited;

            return float.TryParse(edited, out float value) ? value : current;
        }

        // The theme's Button style clips rather than wraps, so a long panel name is cut off mid-glyph.
        // Ellipsised here instead, the same way the chat strip shortens a player name into its column.
        private static string Shorten(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Length <= max ? value : value.Substring(0, max - 1) + "…";
        }

        private static void Commit()
        {
            LayoutEngine.Commit();
        }
    }
}
