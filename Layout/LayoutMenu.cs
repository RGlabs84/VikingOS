using System.Collections.Generic;
using UnityEngine;
using BarrkUI.Configuration;
using SharedUI;

namespace BarrkUI.Layout
{
    // The VikingOS layout menu, built to the same pattern as TortalPortal's portal window: gilt frame,
    // a search row across the top, an inset scrolling list, a details pane, and a footer of hints.
    //
    // WHY A MENU AS WELL AS THE OVERLAY. Direct manipulation is the right tool for "put that over there"
    // and the wrong one for everything else. There are several hundred adjustable elements; finding one
    // by pointing at it means knowing where it already is, which is no help when it is behind something,
    // currently hidden, or the thing you want to move is a 4-pixel icon. And a mouse cannot express
    // "exactly 12 units left". The list answers those: search by name, see everything you have changed in
    // one place, and type numbers.
    //
    // Both drive the same LayoutEngine, so neither is a second implementation of anything.
    internal static class LayoutMenu
    {
        // Every IMGUI control this menu names starts with ControlPrefix, and HasTextFocus below decides
        // "is the player typing in our menu" purely by testing for it - so the prefix, the search field
        // and the numeric fields all have to agree. One constant rather than three literals, which is
        // what let the 0.6.0 rename move them without silently breaking the edit-mode key guard.
        private const string ControlPrefix = "VikingOS.";
        private const string SearchFieldName = ControlPrefix + "LayoutSearch";
        private const string PresetFieldName = ControlPrefix + "PresetName";
        private const int MaxRows = 160;      // filtered rows drawn before we ask for a narrower search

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

        // Called by the EDITOR when the player clicks an element in the world: the details pane follows
        // the click, and nothing else happens - the mouse is already on the thing, so it needs no pin,
        // no outline and no halo to be found.
        public static void Select(LayoutTarget target)
        {
            if (_selected == target) return;

            _selected = target;
            _fieldText.Clear();
            _fieldOwnerId = target?.Id;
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
            Select(target);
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
            Select(null);
            LayoutEditor.ClearMenuSelection();
        }

        public static void Reset()
        {
            _selected = null;
            _search = string.Empty;
            _changedOnly = false;
            _scroll = Vector2.zero;
            _fieldText.Clear();

            // Re-read the folder rather than trusting the cached list: the player may have dropped a preset
            // in by hand, or copied one from somebody else, since the last time the menu was open.
            LayoutPresets.Refresh();
            _presetMessage = null;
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

        // ---- window frame ----------------------------------------------------------------------------
        //
        // Draggable and collapsible, following Fatty's FeastLedgerGui: a GUI.Window for the drag, a toggle
        // in the title band, and a DragWindow region that deliberately EXCLUDES that toggle so the two
        // never fight over the same click. Rolled up it becomes a title pill you can still drag.
        //
        // The position is written to config only once the mouse is released - see CommitPositionIfSettled.
        // Writing it during the drag would rewrite the whole .cfg every frame, which is the bug this
        // workspace found shipped in Fatty itself on 2026-08-04.

        private static readonly int GuiWindowId = "VikingOS_LayoutMenu".GetStableHashCode();

        private const float ToggleButtonWidth = 30f;

        private static Rect _rect;
        private static Vector2 _committedPos = new Vector2(float.NaN, float.NaN);
        private static bool _rectInitialised;

        public static Rect CurrentRect => _rect;

        private static bool Open
        {
            get => ConfigManager.layoutMenuOpen == null || ConfigManager.layoutMenuOpen.Value;
            set { if (ConfigManager.layoutMenuOpen != null) ConfigManager.layoutMenuOpen.Value = value; }
        }

        private static Vector2 ExpandedSize()
        {
            float margin = GiltFrameTheme.S(24f);

            // Never narrower than the collapsed pill, which is sized to its title: at a large UI font on a
            // small screen the 45%-of-width cap can come in under what the title needs, and Title clips
            // rather than wraps.
            return new Vector2(
                Mathf.Max(CollapsedSize().x, Mathf.Min(GiltFrameTheme.S(560f), Screen.width * 0.45f)),
                Mathf.Min(GiltFrameTheme.S(880f), Screen.height - margin * 2f));
        }

        // The version is read from the plugin rather than typed here, so it cannot drift from what is
        // actually running - which matters when someone reports a bug from a screenshot.
        private static string TitleText => "Viking OS v" + Plugin.PluginVersion;

        private static Vector2 CollapsedSize()
        {
            // Measured, not guessed. GiltFrameTheme.Title has wordWrap off and TextClipping.Clip, so a
            // window too narrow for its title does not wrap or overflow - it silently cuts the text off,
            // which is exactly how the title ended up unreadable twice already. The font also grows with
            // UIFontSizeDelta, so no fixed width is safe.
            float titleW = GiltFrameTheme.Title.CalcSize(new GUIContent(TitleText)).x;

            return new Vector2(
                GiltFrameTheme.Band * 2f + 14f + titleW + GiltFrameTheme.S(ToggleButtonWidth) + 22f,
                GiltFrameTheme.Band * 2f + GiltFrameTheme.TitleHeight - 8f);
        }

        public static void Draw()
        {
            Vector2 size = Open ? ExpandedSize() : CollapsedSize();

            if (!_rectInitialised)
            {
                _rectInitialised = true;
                _rect = new Rect(ConfigManager.layoutMenuX.Value, ConfigManager.layoutMenuY.Value, size.x, size.y);
            }

            _rect.width = size.x;
            _rect.height = size.y;

            _rect = GUI.Window(GuiWindowId, _rect, DrawWindow, GUIContent.none, GUIStyle.none);

            ClampToScreen();
            CommitPositionIfSettled();

            // After the window has drawn, so the focus IMGUI reports is this frame's.
            SampleTextFocus();
        }

        // A window dragged mostly off screen, or left behind by a resolution change, has to come back or it
        // is unreachable - and unlike a vanilla element this one is the thing you would use to fix it.
        //
        // ⚠️ A minimised or mid-resize screen can report 0 for a frame, and clamping against it is worse
        // than skipping it: hand Mathf.Clamp min > max and it does not settle, it ALTERNATES between the
        // two bounds on successive calls - so the exact-equality gate in CommitPositionIfSettled can never
        // match and the whole .cfg is serialised on every OnGUI pass. Found in Fatty 2026-08-14
        // (CHECK-ON-THIS.md §3); the Mathf.Max keeps the y bounds ordered at every real screen size too.
        private static void ClampToScreen()
        {
            if (Screen.width < 1 || Screen.height < 1) return;   // minimised: nothing real to clamp to

            float margin = GiltFrameTheme.S(28f);

            _rect.x = Mathf.Clamp(_rect.x, -_rect.width + margin, Screen.width - margin);
            _rect.y = Mathf.Clamp(_rect.y, 0f, Mathf.Max(0f, Screen.height - margin));
        }

        private static void CommitPositionIfSettled()
        {
            if (Input.GetMouseButton(0)) return;                            // still dragging
            if (_committedPos.x == _rect.x && _committedPos.y == _rect.y) return;

            _committedPos = new Vector2(_rect.x, _rect.y);
            ConfigManager.layoutMenuX.Value = _rect.x;
            ConfigManager.layoutMenuY.Value = _rect.y;
        }

        private static void DrawWindow(int id)
        {
            float w = _rect.width;
            float h = _rect.height;
            var win = new Rect(0f, 0f, w, h);

            GiltFrameTheme.DrawPanelFill(win);
            Skin.ValtimaTrim.DrawFrame(win);

            float toggleW = GiltFrameTheme.S(ToggleButtonWidth);

            // Drawn piece by piece rather than through DrawWindow(): that helper centres the title across
            // the FULL width, which would run it underneath the collapse button.
            var titleRect = new Rect(GiltFrameTheme.Band + 14f, GiltFrameTheme.Band + 8f,
                w - GiltFrameTheme.Band * 2f - 14f - toggleW - 10f, GiltFrameTheme.TitleHeight - 20f);

            GiltFrameTheme.DrawShadowed(titleRect, TitleText, GiltFrameTheme.Title);

            if (GUI.Button(new Rect(w - GiltFrameTheme.Band - toggleW - 6f, GiltFrameTheme.Band + 10f,
                    toggleW, GiltFrameTheme.TitleHeight - 20f),
                Open ? "▼" : "▲", GiltFrameTheme.Button))
            {
                Open = !Open;
            }

            // The drag region is the title band minus the toggle, so dragging always moves and the button
            // always toggles.
            GUI.DragWindow(new Rect(0f, 0f, w - GiltFrameTheme.Band - toggleW - 10f,
                GiltFrameTheme.Band + GiltFrameTheme.TitleHeight));

            if (!Open) return;

            GiltFrameTheme.DrawRule(new Rect(GiltFrameTheme.Band + GiltFrameTheme.Pad,
                GiltFrameTheme.Band + GiltFrameTheme.TitleHeight - 12f,
                w - 2f * (GiltFrameTheme.Band + GiltFrameTheme.Pad), 1f));

            DrawContents(win);
        }

        // ---- contents --------------------------------------------------------------------------------

        private static void DrawContents(Rect win)
        {
            Rect body = GiltFrameTheme.Body(win);
            float rowH = GiltFrameTheme.S(26f);
            float gap = GiltFrameTheme.S(8f);

            float y = body.y;

            // ---- search row --------------------------------------------------------------------------
            float labelW = GiltFrameTheme.S(56f);
            float toggleW = GiltFrameTheme.S(112f);

            GUI.Label(new Rect(body.x, y, labelW, rowH), "Search", GiltFrameTheme.Header);

            GUI.SetNextControlName(SearchFieldName);
            _search = GUI.TextField(
                new Rect(body.x + labelW, y, body.width - labelW - toggleW - gap, rowH),
                _search ?? string.Empty, 40, GiltFrameTheme.Field);

            bool changedOnly = GUI.Toggle(
                new Rect(body.xMax - toggleW, y, toggleW, rowH), _changedOnly, "  Changed only", GiltFrameTheme.Note);

            if (changedOnly != _changedOnly)
            {
                _changedOnly = changedOnly;
                _scroll = Vector2.zero;
            }

            y += rowH + gap;

            // ---- preset row --------------------------------------------------------------------------
            y = DrawPresetRow(new Rect(body.x, y, body.width, rowH), rowH, gap);

            // ---- frame row ---------------------------------------------------------------------------
            y = DrawFrameRow(new Rect(body.x, y, body.width, rowH), rowH, gap);

            // ---- element list ------------------------------------------------------------------------
            //
            // The notice is measured and its height reserved BEFORE the list is sized, rather than being
            // drawn over the details pane afterwards. Drawing it without reserving room is what made the
            // "not on screen" message land on top of the element name and its path: IMGUI has no z-order
            // and no collision detection, so two rects at the same y just both draw.
            string notice = Notice();
            float noticeH = notice == null
                ? 0f
                : GiltFrameTheme.Note.CalcHeight(new GUIContent(notice), body.width) + gap;

            float detailsH = DetailsHeight(rowH, gap) + noticeH;
            float listH = Mathf.Max(GiltFrameTheme.S(120f), body.height - (y - body.y) - detailsH - gap);
            var listRect = new Rect(body.x, y, body.width, listH);

            GiltFrameTheme.DrawInset(listRect);
            DrawList(listRect, rowH);

            y += listH + gap;

            // ---- details -----------------------------------------------------------------------------
            DrawDetails(new Rect(body.x, y, body.width, detailsH), rowH, gap, notice, noticeH);

            // ---- footer ------------------------------------------------------------------------------
            // The footer is the only documentation edit mode has, so it names the two modifiers as well as
            // the gestures: without that, "Ctrl reaches the piece inside a panel" is a setting description
            // nobody reads and a behaviour that looks like the editor refusing to select anything small.
            bool sections = ConfigManager.layoutSectionMode == null || ConfigManager.layoutSectionMode.Value;

            GiltFrameTheme.DrawShadowed(GiltFrameTheme.FooterLine(win),
                (sections
                    ? "Drag moves the whole panel  ·  Shift+drag the piece inside it"
                    : "Drag moves a piece  ·  Shift+drag the whole panel  ·  red borders too")
                + $"  ·  gold corners resize  ·  Ctrl drags freehand  ·  click empty space to deselect  ·  {ConfigManager.layoutEditorKey.Value} closes",
                GiltFrameTheme.Footer);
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

        private static readonly string[] FrameBlurbs =
        {
            "polished rails, acanthus corners",
            "chiselled band, cut bind-runes",
            "braided strands, beast heads",
            "riveted straps, shield boss"
        };

        private static float DrawFrameRow(Rect area, float rowH, float gap)
        {
            if (ConfigManager.frameStyle == null) return area.y;

            float labelW = GiltFrameTheme.S(56f);
            float arrowW = GiltFrameTheme.S(26f);
            float small = GiltFrameTheme.S(4f);

            GUI.Label(new Rect(area.x, area.y, labelW, rowH), "Frame", GiltFrameTheme.Header);

            float x = area.x + labelW;

            int index = System.Array.IndexOf(FrameStyles, ConfigManager.frameStyle.Value);
            if (index < 0) index = 0;

            if (GUI.Button(new Rect(x, area.y, arrowW, rowH), "◀", GiltFrameTheme.Button))
            {
                Step(index, -1);
            }
            x += arrowW + small;

            // The name and what it looks like, because "Ironbound" is a word and not a picture. Written into
            // the button itself so the whole plate is the target rather than a label beside a small arrow.
            float nameW = area.xMax - x - arrowW - small;
            string label = $"{FrameStyles[index]}  -  {FrameBlurbs[index]}";

            if (GUI.Button(new Rect(x, area.y, nameW, rowH), label, GiltFrameTheme.Button))
            {
                Step(index, 1);   // clicking the plate walks forward, so the common case is one target
            }
            x += nameW + small;

            if (GUI.Button(new Rect(x, area.y, arrowW, rowH), "▶", GiltFrameTheme.Button))
            {
                Step(index, 1);
            }

            return area.y + rowH + gap;
        }

        // Wraps both ways, so the list has no ends to get stuck against. Written to config on the click,
        // which is safe here in a way it is not during a drag: this is one discrete act, not sixty a second.
        private static void Step(int index, int by)
        {
            int next = ((index + by) % FrameStyles.Length + FrameStyles.Length) % FrameStyles.Length;
            ConfigManager.frameStyle.Value = FrameStyles[next];
        }

        // Returns the y the next section starts at, because the row is one line tall or two depending on
        // whether there is a message to show, and the list below has to be sized around whichever it is.
        private static float DrawPresetRow(Rect area, float rowH, float gap)
        {
            float y = area.y;

            float labelW = GiltFrameTheme.S(56f);
            float arrowW = GiltFrameTheme.S(26f);
            float buttonW = GiltFrameTheme.S(64f);
            float small = GiltFrameTheme.S(4f);

            GUI.Label(new Rect(area.x, y, labelW, rowH), "Preset", GiltFrameTheme.Header);

            float x = area.x + labelW;

            // The arrows walk the saved list. Disabled with nothing saved, rather than hidden, so the
            // control keeps its shape and the row does not reflow the first time a preset is written.
            IReadOnlyList<string> names = LayoutPresets.Names;

            GUI.enabled = names.Count > 0;

            if (GUI.Button(new Rect(x, y, arrowW, rowH), "◀", GiltFrameTheme.Button)) CyclePreset(-1);
            x += arrowW + small;

            float fieldW = area.xMax - x - arrowW - small - (buttonW + small) * 4f;

            GUI.enabled = true;

            GUI.SetNextControlName(PresetFieldName);
            string typed = GUI.TextField(new Rect(x, y, fieldW, rowH), _presetName ?? string.Empty, 48, GiltFrameTheme.Field);

            // Typing breaks the link to the cycler's position: the name in the box is no longer "the preset
            // the arrows are pointing at", so the next ◀ or ▶ starts from the top rather than from wherever
            // the arrows happened to be before the edit.
            if (typed != _presetName)
            {
                _presetName = typed;
                _presetIndex = -1;
            }

            x += fieldW + small;

            GUI.enabled = names.Count > 0;
            if (GUI.Button(new Rect(x, y, arrowW, rowH), "▶", GiltFrameTheme.Button)) CyclePreset(1);
            x += arrowW + small;
            GUI.enabled = true;

            bool named = !string.IsNullOrWhiteSpace(_presetName);
            bool exists = named && LayoutPresets.Exists(_presetName);

            // Save doubles as overwrite, and says so rather than refusing - the name is right there in the
            // box, and a player who typed an existing name meant that one.
            GUI.enabled = named;
            if (GUI.Button(new Rect(x, y, buttonW, rowH), exists ? "Update" : "Save", GiltFrameTheme.Button))
            {
                Say(LayoutPresets.Save(_presetName, out string saved), saved);
            }
            x += buttonW + small;

            // Load is the destructive one - it resets every element the preset does not name - so it is
            // Primary-styled to read as the deliberate action, and LayoutStore.Backup() underneath it makes
            // an accidental click undoable by renaming one file. Same bargain as "Reset all".
            GUI.enabled = exists;
            if (GUI.Button(new Rect(x, y, buttonW, rowH), "Load", GiltFrameTheme.Primary))
            {
                Say(LayoutPresets.Load(_presetName, out string loaded), loaded);

                // The details pane's number boxes are holding the OUTGOING layout's values as text.
                _fieldText.Clear();
            }
            x += buttonW + small;

            if (GUI.Button(new Rect(x, y, buttonW, rowH), "Delete", GiltFrameTheme.Button))
            {
                Say(LayoutPresets.Delete(_presetName, out string deleted), deleted);
                _presetIndex = -1;
            }
            x += buttonW + small;

            // The way back to the shipped screen, and it lives on the PRESET row rather than beside "Reset
            // all" for two reasons: that row needs an element selected before it is drawn at all, and this
            // is a preset in every sense that matters - if a preset called "Default" exists it is what this
            // button applies. Says which of the two it used, because "Default arrangement" meaning the
            // built-in one and meaning your own saved screen are worth telling apart.
            GUI.enabled = true;
            if (GUI.Button(new Rect(x, y, buttonW, rowH), "Default", GiltFrameTheme.Button))
            {
                bool own = LayoutDefaults.OverridePresetPresent();
                LayoutDefaults.Reapply();
                _fieldText.Clear();

                Say(true, own
                    ? $"Applying your saved \"{LayoutDefaults.OverridePresetName}\" preset."
                    : "Applying the shipped arrangement. Save a preset named \"Default\" to use your own instead.");
            }

            GUI.enabled = true;

            y += rowH + gap;

            // The message line, while it lasts.
            if (_presetMessage != null && Time.unscaledTime < _presetMessageUntil)
            {
                float h = GiltFrameTheme.Note.CalcHeight(new GUIContent(_presetMessage), area.width);
                GUI.Label(new Rect(area.x, y, area.width, h), _presetMessage, GiltFrameTheme.Note);
                y += h + gap;
            }

            return y;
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

            _presetName = names[_presetIndex];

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

        private static float DetailsHeight(float rowH, float gap)
        {
            // Name, four property rows, and a button row.
            return rowH * 6f + gap * 5f;
        }

        // Selection can outlive a world change, and the element it named may simply not be there any more -
        // or be one of the many that only exist while their panel is open. Saying so is worth a row,
        // because otherwise the fields look broken rather than inapplicable.
        private static string Notice()
        {
            if (_selected == null) return null;
            if (LayoutEngine.TryGetScreenRect(_selected, out _, out _)) return null;

            return $"{_selected.Label} is not on screen right now. Open the panel it belongs to and it will come back - your settings for it are kept either way.";
        }

        private static void DrawList(Rect area, float rowH)
        {
            BuildFiltered();

            var inner = new Rect(area.x + 4f, area.y + 4f, area.width - 8f, area.height - 8f);
            GUILayout.BeginArea(inner);
            _scroll = GUILayout.BeginScrollView(_scroll);

            if (_filtered.Count == 0)
            {
                GUILayout.Label(_changedOnly
                        ? "Nothing changed yet. Move something, or clear the filter."
                        : "Nothing matches that search.",
                    GiltFrameTheme.Note);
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

                if (GUILayout.Button(prefix + target.Label + suffix, style, GUILayout.Height(rowH)))
                {
                    SelectFromList(target);
                }
            }

            if (_filtered.Count > shown)
            {
                GUILayout.Label($"...and {_filtered.Count - shown} more. Narrow the search.", GiltFrameTheme.Note);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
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
                    // Matched against the id as well as the label, so a path fragment typed out of the
                    // dump or out of layout.json finds its element.
                    bool hit = target.Label.ToLowerInvariant().Contains(needle)
                               || target.Id.ToLowerInvariant().Contains(needle);
                    if (!hit) continue;
                }

                _filtered.Add(target);
            }
        }

        private static void DrawDetails(Rect area, float rowH, float gap, string notice, float noticeH)
        {
            if (_selected == null)
            {
                GUI.Label(area, "Pick an element from the list, or click one in the world.", GiltFrameTheme.Note);
                return;
            }

            float y = area.y;

            // Deselect and Whole panel sit on the NAME row rather than in the button row below, which is
            // already three wide: two more columns there would squeeze "Reset all 137" until the theme's
            // clipping ate it, and this is the more discoverable place for both anyway - right beside the
            // thing they act on.
            float deselectW = GiltFrameTheme.S(96f);
            float sectionW = GiltFrameTheme.S(112f);

            // ⚠️ THE PANEL BUTTON IS THE LIST'S HALF OF "grab whole sections".
            //
            // In the world, clicking inside a panel picks the whole panel up (Grab Whole Sections, on by
            // default). Through the SEARCH BOX there is no such gesture: you type "health", get the label
            // inside the health panel, and drag one number away from the bar it belongs to. This promotes
            // whatever is selected to the outermost panel it is part of, which is the same answer the
            // world gives - one definition of "section", reached two ways.
            LayoutTarget section = LayoutEditor.SectionOf(_selected);
            bool canPromote = section != null && section != _selected;

            GiltFrameTheme.DrawShadowed(
                new Rect(area.x, y, area.width - deselectW - sectionW - gap * 2f, rowH),
                _selected.Label, GiltFrameTheme.Header);

            GUI.enabled = canPromote;
            if (GUI.Button(new Rect(area.xMax - deselectW - sectionW - gap, y, sectionW, rowH),
                    canPromote ? "▣ " + Shorten(section.Label, 12) : "▣ Whole panel", GiltFrameTheme.Button))
            {
                SelectFromList(section);
                GUI.enabled = true;
                return;
            }
            GUI.enabled = true;

            if (GUI.Button(new Rect(area.xMax - deselectW, y, deselectW, rowH), "Deselect", GiltFrameTheme.Button))
            {
                Deselect();
                return;
            }

            y += rowH;

            if (notice != null)
            {
                GUI.Label(new Rect(area.x, y, area.width, noticeH - gap), notice, GiltFrameTheme.Note);
                y += noticeH;
            }

            GUI.Label(new Rect(area.x, y, area.width, rowH), _selected.Id, GiltFrameTheme.Note);
            y += rowH + gap;

            Vector2 offset = LayoutEngine.GetOffset(_selected);
            Vector2 size = LayoutEngine.GetSize(_selected);
            float scale = LayoutEngine.GetScale(_selected);
            float rotation = LayoutEngine.GetRotation(_selected);

            float half = (area.width - gap) * 0.5f;

            float nx = Field(new Rect(area.x, y, half, rowH), "X", offset.x, "x");
            float ny = Field(new Rect(area.x + half + gap, y, half, rowH), "Y", offset.y, "y");
            y += rowH + gap;

            float nw = Field(new Rect(area.x, y, half, rowH), "W", size.x, "w");
            float nh = Field(new Rect(area.x + half + gap, y, half, rowH), "H", size.y, "h");
            y += rowH + gap;

            float ns = Field(new Rect(area.x, y, half, rowH), "Scale", scale, "s");
            float nr = Field(new Rect(area.x + half + gap, y, half, rowH), "Turn", rotation, "r");
            y += rowH + gap;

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
            float third = (area.width - gap * 2f) / 3f;

            GUI.enabled = LayoutEngine.IsCustomised(_selected);
            if (GUI.Button(new Rect(area.x, y, third, rowH), "Reset this", GiltFrameTheme.Button))
            {
                LayoutEngine.Reset(_selected);
                _fieldText.Clear();
                Commit();
            }
            GUI.enabled = true;

            if (GUI.Button(new Rect(area.x + third + gap, y, third, rowH), "Turn 90°", GiltFrameTheme.Button))
            {
                LayoutEngine.SetRotation(_selected, rotation + 90f);
                _fieldText.Clear();
                Commit();
            }

            int changed = LayoutEngine.CustomisedCount;
            GUI.enabled = changed > 0;
            if (GUI.Button(new Rect(area.xMax - third, y, third, rowH), $"Reset all {changed}", GiltFrameTheme.Button))
            {
                LayoutEngine.ResetAll();
                _fieldText.Clear();
            }
            GUI.enabled = true;
        }

        // A labelled number field that only writes back a value it can actually parse.
        //
        // The text lives in _fieldText while it is being edited so that intermediate states - "-", "1.",
        // an empty box mid-retype - are left alone instead of being read as a number. Anything unparseable
        // simply returns the current value, so the element does not move until the text means something.
        private static float Field(Rect rect, string label, float current, string key)
        {
            float labelW = GiltFrameTheme.S(46f);

            GUI.Label(new Rect(rect.x, rect.y, labelW, rect.height), label, GiltFrameTheme.Key);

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

            GUI.SetNextControlName(ControlPrefix + "Field." + fieldKey);
            string edited = GUI.TextField(
                new Rect(rect.x + labelW, rect.y, rect.width - labelW, rect.height), text, 10, GiltFrameTheme.Field);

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
