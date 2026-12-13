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
    //
    // AND A NAME TYPED IN FULL NEEDS NO CLICK AT ALL. Reported 2026-09-01: *"typing displays it in the
    // emoji section but unless you click it it will only print the text"* - the player types :smile, sees
    // the smile in the strip, presses Enter, and ":smile" goes out as five letters because the renderer
    // only expands CLOSED tokens (EmoteRenderer.TokenRegex wants both colons). So an exact name closes
    // itself: on the space that follows it (CompleteOnSpace, live from Draw) and on send
    // (CloseTypedShortcodes, from ChatCommands.InputTextPatch). Exact names only - ":smi" could be
    // :smile:, :smiley: or :smile_cat:, and guessing would put the wrong picture in someone's mouth.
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
        //
        // 0.11.4 (menus schema v2): the claim is now the registry's. VosWindows holds the cursor and the game's
        // input under this id every Update for as long as IsOpen says the grid is up (the same Update-side timing
        // the old claim was moved to in 0.9.4), keeps the mouse wheel from the camera, closes the grid for the
        // pause menu and the map, and closes it on Esc. It stays with the inventory open (withInventory): the
        // chat strip is used next to the bag, which is where the items being shared come from. The grid belongs
        // to the chat strip, which is not a registered window, so it has no parent: opening the GIF list or the
        // player list closes it (the registry's rule 10), which is what is wanted of two lists over one chat box.
        public const string RegistryId = "VikingOS.EmojiPicker";

        static EmojiPicker()
        {
            UI.VosWindows.Register(RegistryId, () => _browseOpen, CloseBrowse, modal: true, withInventory: true, group: "chat picker");   // a picker works beside whatever window is open: it only closes the other pickers
        }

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
            if (!_browseOpen) return;

            _lastDrawnFrame = Time.frameCount;
            UI.VosWindows.Opening(RegistryId);   // rule 10: the GIF list and the player list close
        }

        // Every path that can stop the grid being on screen ends here - closing it, leaving the world
        // (ChatOverhaulWindow.ResetSession), the watchdog, or the registry (Esc, the pause menu, the map).
        // Nothing is held on the grid's behalf any more: the registry's claim is derived from IsOpen, so it
        // ends on the registry's next Update. (Until 0.11.4 this released its own cursor and input tokens; a
        // claim that outlives its window locks the player out of their own game with no visible cause, which
        // is why the claim now follows the flag instead of being set and released by hand.)
        public static void CloseBrowse()
        {
            _browseOpen = false;
            _panelRect = default;
        }

        // ⚠️ THE CLAIM HAS TO BE MADE FROM Update, AND UNTIL 0.9.4 IT WAS ONLY EVER MADE FROM OnGUI.
        //
        // Reported as mouse trapping "very specific to using the mouse with the emoji menu", and it is the
        // 0.9.2 edit-mode bug arriving one door along: freeing the CURSOR is not the same as taking the
        // INPUT, and a claim that is one frame late is a claim that was not there for the click.
        //
        // Unity runs every Update before any OnGUI. Chat.Update (decompile 34306-34311) drops the input's
        // focus on ANY Mouse0 down while focused - SetSelectedGameObject(null) and m_input.SetActive(false),
        // in Update, in the same frame as the press. So on the frame the grid is opened, Player.TakeInput
        // (17774) has already asked Chat.HasFocus(), already been told no, and already read a held left
        // mouse button as an attack, BEFORE OnGUI ran and set the token. e.Use() cannot reach it: IMGUI
        // events and ZInput are two independent readings of the same physical button.
        //
        // So the claim is made from Update. Since 0.11.4 it is VosWindows.Tick's (Plugin.Update, before the
        // watchdog below), asserted every frame the grid is open - the same Update-side timing, the same
        // BlocksGameInput rather than HasTextFocus (nobody is TYPING at a grid of pictures, and text focus is
        // what stands a rebound letter hotkey down; see the note on UIFocus.SetBlocksGameInput), and
        // ToggleBrowse still stamps the watchdog's clock on open so the very next Update carries it.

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
            if (!_browseOpen) return;

            // Closing is all it has to do: the registry only claims for a grid that is open, so a grid that
            // is not being drawn stops holding the cursor and the keyboard as soon as this clears the flag.
            if (Time.frameCount - _lastDrawnFrame > 2) CloseBrowse();
        }

        // ---- drawing ---------------------------------------------------------------------------------

        // `anchor` is the shared chat frame in GUI coordinates; the picker sits directly above it.
        public static void Draw(Rect anchor, bool chatFocused)
        {
            try
            {
                // Kept before the clear: this is where the grid was last frame, and both tests below need
                // it. Asking OverOwnChrome after _panelRect had been zeroed would have it answer "no, the
                // pointer is not on the picker" about a click landing in the middle of the picker.
                Rect previous = _panelRect;

                _panelRect = default;

                if (_browseOpen)
                {
                    // The grid's cursor and input claim is the registry's (see RegistryId); this only tells the
                    // watchdog that the grid is being drawn. The autocomplete strip deliberately claims
                    // nothing: it only ever appears while the chat input is focused, and vanilla's own chat
                    // focus is already stopping gameplay input for exactly as long as that is true.
                    //
                    // Esc is the registry's too (it closes the newest window and keeps the pause menu from
                    // opening on the same press): the grid has no Esc handling of its own any more.
                    _lastDrawnFrame = Time.frameCount;

                    Event e = Event.current;

                    // ⚠️ CLICKING AWAY HAS TO DISMISS IT, AND UNTIL 0.9.4 NOTHING DID.
                    //
                    // The only ways out were Escape, the × and the ☺ button - so a grid opened by accident,
                    // or opened and then forgotten, sat there holding the pointer with the obvious gesture
                    // for getting rid of it doing nothing at all. That reads as being stuck, and it is half
                    // of what "mouse trapping with the emoji menu" describes; the standing input claim this
                    // version adds would have made it worse on its own, because now the click it ignores is
                    // a click the game does not get either.
                    //
                    // OverOwnChrome, not just the panel rect, and that distinction is the whole of it: the
                    // ☺ button is OUR chrome, and treating a press on it as "clicked away" would close the
                    // grid here and let the button re-open it in the same pass, which is a toggle that
                    // never toggles. Every other VikingOS surface is excluded for the same reason - the
                    // strip, the player picker and the trade window are all places you can click while
                    // meaning to keep the grid.
                    if (e != null && e.type == EventType.MouseDown && e.button == 0
                        && !previous.Contains(e.mousePosition)
                        && !ChatOverhaulWindow.OverOwnChrome(e.mousePosition))
                    {
                        CloseBrowse();
                        e.Use();
                        return;
                    }

                    DrawBrowse(anchor);
                    return;
                }

                if (chatFocused)
                {
                    // Repaint only: one pass per frame is plenty, and the text it rewrites is the text
                    // DrawAutocomplete is about to read, so the strip drops the moment the token closes.
                    if (Event.current != null && Event.current.type == EventType.Repaint) CompleteOnSpace();
                    DrawAutocomplete(anchor);
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Draw)} failed (non-fatal, picker hidden this frame). Reason: {ex}");
            }
        }

        private static void DrawBrowse(Rect anchor)
        {
            ChatUi.BeginTip();   // rule 7 (amended): this panel's tip only
            IReadOnlyList<EmoteRenderer.Preview> previews = EmoteRenderer.Previews;

            // ⚠️ CLOSED, NOT SKIPPED. A bare `return` here was the one hole the watchdog cannot see: Draw
            // has already stamped _lastDrawnFrame and taken the cursor and the game's input by the time
            // this line is reached, so an empty library left the grid "open" forever - pointer freed, game
            // deaf, nothing whatsoever on screen, and the watchdog satisfied because the clock is being
            // stamped every frame by the very pass that draws nothing. A grid with no emoji in it is not a
            // window; there is nothing to keep open.
            if (previews.Count == 0)
            {
                CloseBrowse();
                return;
            }

            // Menus schema v2 rule 5: never taller or wider than the screen (the grid inside scrolls).
            float w = Mathf.Min(Mathf.Clamp(anchor.width, GiltFrameTheme.S(340f), GiltFrameTheme.S(640f)), Screen.width - 16f);
            float h = Mathf.Min(GiltFrameTheme.S(300f), Screen.height - 16f);
            var panel = ClampToScreen(new Rect(anchor.x, anchor.y - h - 8f, w, h));
            _panelRect = panel;

            GiltFrameTheme.DrawPanelFill(panel);
            GiltFrameTheme.DrawFrame(panel);

            Rect body = GiltFrameTheme.Body(panel);

            // Header row: count and a close button.
            float rowH = GiltFrameTheme.S(22f);
            ChatUi.FitShadowed(new Rect(body.x, body.y, body.width - rowH - 4f, rowH),
                VosText.L("vos_chat_emoji_header", previews.Count), GiltFrameTheme.Header);

            // CloseBrowse, not a bare `_browseOpen = false`. Setting the flag alone left the panel rect
            // standing for the rest of the pass - and that rect is what ChatOverhaulWindow.OverOwnChrome
            // hit-tests, so the frame you closed the grid on still counted a click anywhere in the space it
            // had occupied as a click on VikingOS chrome.
            if (ChatUi.CloseButton(new Rect(body.xMax - rowH, body.y, rowH, rowH)))
            {
                CloseBrowse();
                return;
            }

            // Footer: the hovered emote's token, so the grid teaches its own names.
            float footerH = GiltFrameTheme.S(20f);
            string footer = _hoveredName == null
                ? VosText.L("vos_chat_emoji_hint")
                : _hoveredAnimated ? VosText.L("vos_chat_emoji_named_animated", _hoveredName) : $":{_hoveredName}:";
            ChatUi.FitShadowed(new Rect(body.x, body.yMax - footerH, body.width, footerH), footer, GiltFrameTheme.Note);

            var gridArea = new Rect(body.x, body.y + rowH + 4f, body.width, body.height - rowH - footerH - 10f);
            GiltFrameTheme.DrawInset(gridArea);

            DrawGrid(gridArea, previews);

            // Last: the Esc hint in the band the frame keeps for it, and the tooltip over everything the grid drew.
            ChatUi.PickerFooter(GiltFrameTheme.FooterLine(panel));
            ChatUi.DrawTip(panel);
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

        // The token fragment the player is mid-typing: text after the last ':' when that tail is 1-48
        // token characters (EmoteNames). ":fire: hello" has no fragment (the tail contains a space); ":fi" does.
        private static string CurrentFragment()
        {
            Chat chat = Chat.instance;
            if (chat == null || chat.m_input == null) return null;

            string text = chat.m_input.text;
            if (string.IsNullOrEmpty(text)) return null;

            int colon = text.LastIndexOf(':');
            if (colon < 0) return null;

            string tail = text.Substring(colon + 1);
            return EmoteNames.IsName(tail, 1) ? tail : null;
        }

        // ---- typed-in-full completion ---------------------------------------------------------------

        // A colon, an emote name, and then anything that is not a name character or another colon. The
        // lookahead is what keeps an already-closed ":smile:" untouched: its name is followed by ':'.
        private static readonly System.Text.RegularExpressions.Regex OpenTokenRegex = EmoteNames.Open;

        private static bool CompletionOn =>
            Configuration.ConfigManager.chatCompleteEmoji == null || Configuration.ConfigManager.chatCompleteEmoji.Value;

        // Closes every unclosed shortcode whose name is EXACTLY an emote the renderer has: ":smile hi
        // :wink" -> ":smile: hi :wink:". Names nobody offers are left as typed, so "12:30" and "re:fire"
        // stay what they were unless "30" or "fire" is an emote - and :fire: is, which is the Discord
        // behaviour too. Returns the input unchanged (same instance) when there is nothing to do, so a
        // caller can test with ReferenceEquals instead of comparing strings.
        public static string CloseTypedShortcodes(string text)
        {
            if (!CompletionOn) return text;
            if (string.IsNullOrEmpty(text) || text.IndexOf(':') < 0) return text;
            if (EmoteRenderer.Count == 0) return text;

            bool changed = false;
            string result = OpenTokenRegex.Replace(text, m =>
            {
                if (!EmoteRenderer.IsReady(m.Groups[1].Value)) return m.Value;
                changed = true;
                return m.Value + ":";
            });

            return changed ? result : text;
        }

        // The live half: the moment a space lands after a full name, close it, so the player watches
        // ":smile" become ":smile: " as they type and never has to think about the second colon. Only
        // the tail is looked at, and only when it ends in exactly one space - the caret is at the end
        // and a token elsewhere in the line is the send-time pass's business. Called from Draw while the
        // chat input is focused; idempotent, because once closed the tail ends in ": " and no longer
        // matches.
        private static string _lastSeenInput;

        private static void CompleteOnSpace()
        {
            if (!CompletionOn) return;

            Chat chat = Chat.instance;
            if (chat == null || chat.m_input == null) return;

            string text = chat.m_input.text;
            if (ReferenceEquals(text, _lastSeenInput)) return;   // nothing typed since last look
            _lastSeenInput = text;

            if (string.IsNullOrEmpty(text) || text.Length < 4 || text[text.Length - 1] != ' ') return;
            if (text[text.Length - 2] == ' ') return;   // ":smile  " - the first space already had its look

            int colon = text.LastIndexOf(':', text.Length - 2);
            if (colon < 0) return;

            string name = text.Substring(colon + 1, text.Length - 2 - colon);
            // Two characters or more: ":x" and ":o" are faces people type on purpose, and are not closed behind their backs.
            if (!EmoteNames.IsName(name, 2) || !EmoteRenderer.IsReady(name)) return;

            try
            {
                string result = text.Substring(0, text.Length - 1) + ": ";
                chat.m_input.text = result;
                _lastSeenInput = result;

                // The field is still focused - this is not the picker's deselect - so only the caret needs
                // putting back at the end, after the text it now trails.
                if (chat.m_input is TMP_InputField input)
                {
                    input.caretPosition = result.Length;
                    input.stringPosition = result.Length;
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"closing a typed emoji failed (non-fatal). Reason: {ex}");
            }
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
