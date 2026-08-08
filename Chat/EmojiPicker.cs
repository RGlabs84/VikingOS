using System;
using System.Collections.Generic;
using BepInEx.Logging;
using SharedUI;
using TMPro;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // The smartphone half of the emoji library: a browsable grid and live :typing: autocomplete. A vast
    // library nobody can browse is a trivia quiz.
    //
    // TWO MODES, ONE DESIGN DECISION BETWEEN THEM. The obvious picker has its own search box - and its
    // own search box is exactly the problem, because IMGUI and uGUI focus are separate worlds: keys typed
    // into an IMGUI field would ALSO land in the uGUI chat input, and vice versa, so a second text field
    // next to the chat input is a machine for double-typed letters. So there is no second field:
    //
    //   - AUTOCOMPLETE reads the CHAT INPUT itself. Type ":fi" and a strip of matching emoji appears
    //     above the chat; click one and the fragment becomes :fire:. One text field, one focus, the
    //     filter is what you were typing anyway.
    //   - BROWSE (the ☺ button in the docked strip) is a scrollable grid of everything, no filter,
    //     virtualised so drawing two thousand cells costs a few dozen GUI calls.
    //
    // Clicking any cell inserts the token into the chat input and refocuses it, so the flow never leaves
    // the keyboard for more than the one click.
    internal static class EmojiPicker
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.EmojiPicker");

        // ⚠️ THE BROWSE GRID MUST ANNOUNCE ITSELF TO UIFocus, AND FOR SEVEN MONTHS IT DID NOT.
        //
        // Reported by the first second tester (2026-08-07): "Bad developer, bad!", "Giddy up horsey",
        // "Had to t-bag myself at least once" - keystrokes aimed at the picker were mounting his horse and
        // crouching him, and "chat sorta sticks when using the emoji interface, have to toggle it off".
        //
        // Every other VikingOS window registers a token here; this one never did. Valheim decides whether to
        // take gameplay input from Player.TakeInput(), which consults Chat.HasFocus(), which UIFocus
        // postfixes - so a window that does not claim focus is a window the game happily types through. It
        // went unnoticed because the grid is normally opened FROM a focused chat box, and vanilla's own chat
        // focus was covering for us; the moment the tester clicked the grid (a uGUI deselect - see Insert
        // below, which exists because of that exact deselect) the cover was gone and the keys went to the
        // game.
        //
        // Claimed for as long as the grid is up, not just while something is typed into it: the grid IS the
        // interaction, and the whole time it is on screen the player's keyboard belongs to it.
        public const string WindowId = "VikingOS_EmojiPicker";

        private static bool _browseOpen;
        private static Vector2 _scroll;
        private static string _hoveredName;
        private static bool _hoveredAnimated;

        public static bool BrowseOpen => _browseOpen;

        // Where the picker (browse grid or autocomplete strip) drew last, or an empty rect when it drew
        // nothing. ChatOverhaulWindow hit-tests against it to recognise a click as landing on VikingOS's
        // own chrome - see the chat-focus note there.
        private static Rect _panelRect;
        public static Rect PanelRect => _panelRect;

        // ⚠️ OPENING THE GRID MUST STAMP THE WATCHDOG, AND FORGETTING TO IS WHAT BROKE THE ☺ BUTTON.
        //
        // Reported as *"emojis work but the emoji button in chat is broken and does nothing"*, and it was
        // doing nothing in the most literal way available: the grid opened and the watchdog shot it before
        // it had ever been given a frame to draw in.
        //
        // Unity runs Update before OnGUI. The button is an IMGUI control, so the click lands in OnGUI of
        // frame N and sets _browseOpen - but _lastDrawnFrame is still -1, because nothing has drawn yet.
        // Update of frame N+1 then asks "has this drawn in the last two frames", gets N+1 minus -1, and
        // closes it. Every click, forever, with no log line and nothing on screen.
        //
        // The watchdog itself is right and stays: a grid holding the keyboard while drawing nothing locks
        // the player out of their own game. It just has to start its clock when the grid opens rather than
        // when it first paints, which are two different moments and only one of them is under its control.
        public static void ToggleBrowse()
        {
            _browseOpen = !_browseOpen;
            if (_browseOpen) _lastDrawnFrame = Time.frameCount;
        }

        public static void CloseBrowse()
        {
            _browseOpen = false;
            _panelRect = default;
            ReleaseFocus();
        }

        // Both tokens dropped together, from every path that can stop the grid being on screen - closing it,
        // leaving the world (ChatOverhaulWindow.ResetSession), or Draw deciding not to draw. A claim that
        // outlives its window is worse than never claiming at all: it locks the player out of their own game
        // with no visible cause.
        private static void ReleaseFocus()
        {
            UIFocus.SetWantsCursor(WindowId, false);
            UIFocus.SetHasTextFocus(WindowId, false);
        }

        // ---- the watchdog ----------------------------------------------------------------------------

        private static int _lastDrawnFrame = -1;

        // ⚠️ THE ONE FAILURE THIS FEATURE CAN CAUSE, AND WHY IT IS POLICED FROM Update RATHER THAN OnGUI.
        //
        // Draw is reached through ChatOverhaulWindow, which returns early on several conditions - most
        // notably `if (!_addonKnown) return;`, meaning the chat box has not been seen this session. The grid
        // stays _browseOpen across that (the strip's own "in use" test counts BrowseOpen, so nothing closes
        // it), so the picker can hold a focus claim while drawing nothing at all. The player would be left
        // unable to move, with no window on screen to explain why and no way to dismiss it.
        //
        // A claim is therefore only good for the frames the grid actually paints. This runs from Plugin.
        // Update, which has no chat gates at all, so it is reached even when every drawing path is not.
        // Two frames of grace rather than one: OnGUI can run several times per Update (Layout and Repaint
        // are separate events) but is not guaranteed to have run between two consecutive Updates.
        public static void Watchdog()
        {
            if (!_browseOpen)
            {
                ReleaseFocus();
                return;
            }

            if (Time.frameCount - _lastDrawnFrame > 2) CloseBrowse();
        }

        // ---- drawing ---------------------------------------------------------------------------------

        // `anchor` is the shared chat frame in GUI coordinates; the picker sits directly above it.
        public static void Draw(Rect anchor, bool chatFocused)
        {
            try
            {
                _panelRect = default;

                if (_browseOpen)
                {
                    // Claimed BEFORE the grid draws, so the very first frame it is up is already a frame the
                    // game is not reading the keyboard on. The autocomplete strip deliberately claims
                    // nothing: it only ever appears while the chat input is focused, and vanilla's own chat
                    // focus is already stopping gameplay input for exactly as long as that is true.
                    UIFocus.SetWantsCursor(WindowId, true);
                    UIFocus.SetHasTextFocus(WindowId, true);
                    _lastDrawnFrame = Time.frameCount;

                    // Escape closes the grid instead of opening the game menu. Consumed, so the keypress that
                    // dismissed the picker does not also reach whatever is behind it - and handled here
                    // rather than in Update because the picker is IMGUI and this is where its events live.
                    Event e = Event.current;
                    if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                    {
                        CloseBrowse();
                        e.Use();
                        return;
                    }

                    DrawBrowse(anchor);
                    return;
                }

                ReleaseFocus();

                if (chatFocused) DrawAutocomplete(anchor);
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Draw)} failed (non-fatal, picker hidden this frame). Reason: {ex}");
            }
        }

        private static void DrawBrowse(Rect anchor)
        {
            IReadOnlyList<EmoteRenderer.Preview> previews = EmoteRenderer.Previews;
            if (previews.Count == 0) return;

            float w = Mathf.Clamp(anchor.width, GiltFrameTheme.S(340f), GiltFrameTheme.S(640f));
            float h = GiltFrameTheme.S(300f);
            var panel = ClampToScreen(new Rect(anchor.x, anchor.y - h - 8f, w, h));
            _panelRect = panel;

            GiltFrameTheme.DrawPanelFill(panel);
            GiltFrameTheme.DrawFrame(panel);

            Rect body = GiltFrameTheme.Body(panel);

            // Header row: count and a close button.
            float rowH = GiltFrameTheme.S(22f);
            GiltFrameTheme.DrawShadowed(new Rect(body.x, body.y, body.width - rowH - 4f, rowH),
                $"{previews.Count} EMOJI - CLICK TO CHAT ONE", GiltFrameTheme.Header);

            if (GUI.Button(new Rect(body.xMax - rowH, body.y, rowH, rowH), "×", GiltFrameTheme.Button))
            {
                _browseOpen = false;
            }

            // Footer: the hovered emote's token, so the grid teaches its own names.
            float footerH = GiltFrameTheme.S(20f);
            string footer = _hoveredName == null
                ? "type  :name:  in chat by hand, or click"
                : $":{_hoveredName}:{(_hoveredAnimated ? "   (animated)" : "")}";
            GiltFrameTheme.DrawShadowed(new Rect(body.x, body.yMax - footerH, body.width, footerH), footer, GiltFrameTheme.Note);

            var gridArea = new Rect(body.x, body.y + rowH + 4f, body.width, body.height - rowH - footerH - 10f);
            GiltFrameTheme.DrawInset(gridArea);

            DrawGrid(gridArea, previews);
        }

        // Virtualised: with ~2,000 previews only the rows inside the viewport are drawn - a few dozen
        // cells - so the browse panel costs the same whether the library holds fifty emoji or five
        // thousand.
        private static void DrawGrid(Rect area, IReadOnlyList<EmoteRenderer.Preview> previews)
        {
            float cell = GiltFrameTheme.S(34f);
            float pad = 3f;
            float step = cell + pad;

            var inner = new Rect(area.x + 4f, area.y + 4f, area.width - 8f, area.height - 8f);
            int cols = Mathf.Max(1, Mathf.FloorToInt((inner.width - 14f) / step));   // -14: scrollbar gutter
            int rows = (previews.Count + cols - 1) / cols;

            var content = new Rect(0f, 0f, inner.width - 14f, rows * step);
            _scroll = GUI.BeginScrollView(inner, _scroll, content);

            _hoveredName = null;

            int firstRow = Mathf.Max(0, Mathf.FloorToInt(_scroll.y / step));
            int lastRow = Mathf.Min(rows - 1, Mathf.CeilToInt((_scroll.y + inner.height) / step));

            Vector2 mouse = Event.current.mousePosition;

            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    int i = row * cols + col;
                    if (i >= previews.Count) break;

                    EmoteRenderer.Preview p = previews[i];
                    var box = new Rect(col * step, row * step, cell, cell);
                    bool hover = box.Contains(mouse);

                    if (hover)
                    {
                        _hoveredName = p.Name;
                        _hoveredAnimated = p.Animated;
                        GiltFrameTheme.DrawFill(box, GiltFrameTheme.Metal(0.25f));
                    }

                    DrawPreview(box, p);

                    if (hover && Event.current.type == EventType.MouseDown && Event.current.button == 0)
                    {
                        Insert(p.Name);
                        Event.current.Use();
                    }
                }
            }

            GUI.EndScrollView();
        }

        // Aspect-preserving draw inside a square cell - wide emotes letterbox in the PREVIEW only; in
        // chat they render at their real width.
        private static void DrawPreview(Rect box, EmoteRenderer.Preview p)
        {
            if (p.Tex == null) return;

            float w = box.width;
            float h = box.height;

            if (p.WidthOverHeight > 1f) h = box.height / p.WidthOverHeight;
            else if (p.WidthOverHeight < 1f) w = box.width * p.WidthOverHeight;

            var draw = new Rect(box.x + (box.width - w) * 0.5f, box.y + (box.height - h) * 0.5f, w, h);
            GUI.DrawTextureWithTexCoords(draw, p.Tex, p.Uv);
        }

        // ---- autocomplete ----------------------------------------------------------------------------

        private const int MaxSuggestions = 14;
        private static readonly List<EmoteRenderer.Preview> _matches = new List<EmoteRenderer.Preview>();

        private static void DrawAutocomplete(Rect anchor)
        {
            string fragment = CurrentFragment();
            if (fragment == null) return;

            _matches.Clear();

            IReadOnlyList<EmoteRenderer.Preview> previews = EmoteRenderer.Previews;

            // Prefix matches first - they are what the player is most likely mid-typing - then
            // substring matches to fill out the row.
            for (int pass = 0; pass < 2 && _matches.Count < MaxSuggestions; pass++)
            {
                for (int i = 0; i < previews.Count && _matches.Count < MaxSuggestions; i++)
                {
                    EmoteRenderer.Preview p = previews[i];
                    bool hit = pass == 0
                        ? p.Name.StartsWith(fragment, StringComparison.OrdinalIgnoreCase)
                        : p.Name.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) > 0;
                    if (hit && !_matches.Contains(p)) _matches.Add(p);
                }
            }

            if (_matches.Count == 0) return;

            float cell = GiltFrameTheme.S(30f);
            float pad = 3f;
            float w = Mathf.Min(anchor.width, _matches.Count * (cell + pad) + 10f);
            float h = cell + GiltFrameTheme.S(24f);
            var panel = ClampToScreen(new Rect(anchor.x, anchor.y - h - 6f, Mathf.Max(w, GiltFrameTheme.S(160f)), h));
            _panelRect = panel;

            GiltFrameTheme.DrawPanelFill(panel);
            GiltFrameTheme.DrawOutline(panel, GiltFrameTheme.Gold, 1f);

            _hoveredName = null;
            Vector2 mouse = Event.current.mousePosition;

            float x = panel.x + 5f;
            foreach (EmoteRenderer.Preview p in _matches)
            {
                var box = new Rect(x, panel.y + 4f, cell, cell);
                bool hover = box.Contains(mouse);

                if (hover)
                {
                    _hoveredName = p.Name;
                    GiltFrameTheme.DrawFill(box, GiltFrameTheme.Metal(0.25f));
                }

                DrawPreview(box, p);

                if (hover && Event.current.type == EventType.MouseDown && Event.current.button == 0)
                {
                    Insert(p.Name);
                    Event.current.Use();
                }

                x += cell + pad;
            }

            string label = _hoveredName != null ? $":{_hoveredName}:" : $":{fragment}...";
            GiltFrameTheme.DrawShadowed(
                new Rect(panel.x + 5f, panel.yMax - GiltFrameTheme.S(20f), panel.width - 10f, GiltFrameTheme.S(18f)),
                label, GiltFrameTheme.Note);
        }

        // The token fragment the player is mid-typing: text after the last ':' when that tail is 1-24
        // token characters. ":fire: hello" has no fragment (the tail contains a space); ":fi" does.
        private static string CurrentFragment()
        {
            Chat chat = Chat.instance;
            if (chat == null || chat.m_input == null) return null;

            string text = chat.m_input.text;
            if (string.IsNullOrEmpty(text)) return null;

            int colon = text.LastIndexOf(':');
            if (colon < 0) return null;

            string tail = text.Substring(colon + 1);
            if (tail.Length < 1 || tail.Length > 24) return null;

            foreach (char c in tail)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok) return null;
            }

            return tail;
        }

        // ---- insertion -------------------------------------------------------------------------------

        private static void Insert(string name)
        {
            try
            {
                Chat chat = Chat.instance;
                if (chat == null || chat.m_input == null) return;

                string text = chat.m_input.text ?? "";
                int colon = text.LastIndexOf(':');

                // Mid-typed fragment gets completed; anything else gets the token appended.
                bool replacingFragment = colon >= 0 && CurrentFragment() != null;
                string result = (replacingFragment ? text.Substring(0, colon) : text) + ":" + name + ": ";

                chat.m_input.text = result;

                // Clicking the picker was a uGUI deselect - the input lost focus the moment the mouse
                // went down. Hand it straight back so the flow reads as "clicked an emoji, kept typing".
                if (chat.m_input is TMP_InputField input)
                {
                    input.ActivateInputField();
                    input.caretPosition = result.Length;
                    input.stringPosition = result.Length;
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"inserting an emoji failed (non-fatal). Reason: {ex}");
            }
        }

        private static Rect ClampToScreen(Rect r)
        {
            r.x = Mathf.Clamp(r.x, 0f, Mathf.Max(0f, Screen.width - r.width));
            r.y = Mathf.Clamp(r.y, 0f, Mathf.Max(0f, Screen.height - r.height));
            return r;
        }
    }
}
