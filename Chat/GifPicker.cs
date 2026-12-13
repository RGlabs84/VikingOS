using System;
using System.Collections.Generic;
using BepInEx.Logging;
using SharedUI;
using TMPro;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // GIF search, Discord-style: type /gif and some words (or press the GIF button), a panel of results
    // opens above the chat, click one and it goes to chat.
    //
    // THE SEARCH BOX IS THE CHAT INPUT. EmojiPicker's header explains why there is no second text field: IMGUI
    // and uGUI keep separate focus, so a field beside the chat input is a machine for double-typed letters.
    // So the words after "/gif " are the query, the panel reads them off the chat input as they are typed,
    // and a pause of half a second runs the search. Enter sends the first result when there is one.
    //
    // THE FIELD IN THE PANEL IS THAT INPUT'S MIRROR. KLIPY requires its search input to carry "Search KLIPY"
    // as the default placeholder text, and the real input is the chat's, which has no placeholder to give.
    // So the panel draws a search field of its own: the words typed after "/gif " when there are any, and
    // "Search KLIPY" in dim italics when there are none. It takes no input itself; a press on it is a press
    // on VikingOS chrome, which already hands focus back to the chat input (TrackChromeClick).
    //
    // THE PANEL IS "OPEN", NOT "WHILE THE INPUT IS FOCUSED". Pressing the mouse on a result is, to the game, a
    // click that drops the chat input's focus (Chat.Update, the same blanket rule the emoji grid is built
    // around) - and that happens BEFORE the IMGUI click event reaches the tile. A panel that drew only while
    // the input was focused would vanish on the very frame the click arrived, and the click would land on
    // nothing. So, like the emoji grid, it is open until dismissed (Escape, the x, clicking away, sending),
    // it claims the cursor and the game's input while it is up, and a watchdog closes it if it ever stops
    // being drawn.
    //
    // MENUS SCHEMA V2 (0.11.4). Registered with VosWindows as "VikingOS.GifPicker": the claim on the cursor and the
    // game's input is the registry's, for as long as the panel is open (it used to be HoldFocus / ReleaseFocus here); the
    // mouse wheel does not zoom the camera while it is up (the grid scrolls by IMGUI's own wheel event, which the
    // registry leaves alone); it closes for the pause menu and the map; and Esc is the registry's, which calls Dismiss
    // (not Close) so the panel stays shut until the chat text changes, exactly as the old Esc handling did. It stays with
    // the inventory open (withInventory) because the chat strip is used next to the bag. No parent: the strip is not a
    // registered window, so opening the emoji grid or the player list closes this panel (the registry's rule 10).
    // Typing is untouched: the words are typed into the vanilla chat input, whose text focus is vanilla's own - this
    // panel never set text focus of its own, so there is none to keep.
    internal static class GifPicker
    {
        public const string RegistryId = "VikingOS.GifPicker";

        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.GifPicker");

        static GifPicker()
        {
            UI.VosWindows.Register(RegistryId, () => _open, Dismiss, modal: true, withInventory: true, group: "chat picker");   // a picker works beside whatever window is open: it only closes the other pickers
        }

        private const string Command = "/gif";
        private const float DebounceSeconds = 0.55f;
        private const float HoverSeconds = 0.30f;
        private const float NoticeSeconds = 3f;

        private static bool _open;
        private static string _dismissedText;     // chat text when the player shut the panel; it stays shut until that changes
        private static string _typed = string.Empty;
        private static float _typedAt;
        private static string _asked;             // the query a search was last started for; null = none since opening
        private static string _restoreText;       // chat text to put back next frame (after Enter cleared it)

        private static Vector2 _scroll;
        private static Rect _panelRect;
        private static int _lastDrawnFrame = -1;

        private static GifResult _hovered;
        private static float _hoverSince;

        private static string _notice;
        private static float _noticeUntil;

        public static bool IsOpen => _open;

        // Read by ChatOverhaulWindow.OverOwnChrome - a click here must count as a click on VikingOS chrome, or
        // the game's blanket defocus closes the chat window this panel is docked to.
        public static Rect PanelRect => _open ? _panelRect : default;

        // ---- opening and closing --------------------------------------------------------------------

        // The strip's GIF button.
        public static void Toggle()
        {
            if (_open)
            {
                Dismiss();
                return;
            }

            if (!GifSearch.AllowedByServer)
            {
                Say(VosText.L("vos_chat_gif_server_off"));
                return;
            }

            ChatOverhaulWindow.PrefillChatInput(Command + " ");
            Open();
        }

        private static void Open()
        {
            if (!GifSearch.AllowedByServer) return;

            _open = true;
            _lastDrawnFrame = Time.frameCount;     // the watchdog's clock starts now, not at the first paint
            _asked = null;
            _dismissedText = null;
            _scroll = Vector2.zero;
            _hovered = null;
            _typed = TypedQuery();
            _typedAt = Time.unscaledTime - DebounceSeconds;   // search at once: opening is a deliberate act
            UI.VosWindows.Opening(RegistryId);                // rule 10: the emoji grid and the player list close
        }

        public static void Close()
        {
            _open = false;
            _panelRect = default;
            _hovered = null;
            _asked = null;
            GifSearch.Reset();
        }

        // Escape, the x, clicking away: shut, and stay shut until the text in the chat input changes - or the
        // panel would reopen on the next frame, because the input still says "/gif cat". This is also what the
        // registry calls (Esc, the pause menu, the map, another list opening), for the same reason.
        private static void Dismiss()
        {
            _dismissedText = ChatText();
            Close();
        }

        // From Plugin.Update, outside the chat gate: a panel that holds the cursor and the keyboard while
        // drawing nothing locks the player out of their own game, and every reason that can happen is a
        // reason Draw stopped being reached - so it cannot be policed from Draw. The registry only claims for
        // a panel that is open, so closing it here is all it takes to give the cursor and the keyboard back.
        public static void Watchdog()
        {
            if (_open && Time.frameCount - _lastDrawnFrame > 2) Close();
        }

        // ---- per-frame state (Update) ---------------------------------------------------------------

        public static void Tick()
        {
            try
            {
                Chat chat = Chat.instance;
                if (chat == null || chat.m_input == null) return;

                if (_restoreText != null) Restore(chat);

                bool focused = chat.m_input.isFocused;
                string text = chat.m_input.text ?? string.Empty;
                bool gifLine = IsGifLine(text, out string rest);

                if (_dismissedText != null && focused && text != _dismissedText) _dismissedText = null;

                // Typing "/gif" by hand opens the panel just as the button does.
                if (!_open && focused && gifLine && _dismissedText == null && GifSearch.AllowedByServer) Open();

                if (!_open) return;

                // They typed something else (deleted the command, started a message): the panel's job is over.
                if (focused && !gifLine)
                {
                    Close();
                    return;
                }

                if (focused)
                {
                    string query = GifKlipy.CleanQuery(rest);
                    if (query != _typed)
                    {
                        _typed = query;
                        _typedAt = Time.unscaledTime;
                    }
                }

                RunSearchWhenSettled();
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Tick)} failed (non-fatal, GIF panel closed). Reason: {ex}");
                Close();
            }
        }

        private static void RunSearchWhenSettled()
        {
            if (!GifSearch.Configured) return;

            bool first = _asked == null;
            bool changed = _typed != _asked && Time.unscaledTime - _typedAt >= DebounceSeconds;

            if (first || changed) Ask(_typed);
        }

        private static void Ask(string query)
        {
            _asked = query;
            _scroll = Vector2.zero;
            _hovered = null;
            GifSearch.Begin(query);
        }

        private static void Restore(Chat chat)
        {
            string text = _restoreText;
            _restoreText = null;

            chat.m_input.text = text;
            chat.m_input.caretPosition = text.Length;
            ChatWindowFix.RefocusInput();
        }

        // ---- the /gif command (Enter) ---------------------------------------------------------------

        // Always true: a line that starts with /gif is ours, whatever happens. Enter with results for these
        // words sends the first; Enter with nothing yet runs the search now and puts the text back so the
        // player can see what came up and pick - rather than losing what they typed.
        public static bool OnEnter(string rest)
        {
            try
            {
                string typed = Command + " " + (rest ?? string.Empty);
                string query = GifKlipy.CleanQuery(rest);

                if (!GifSearch.AllowedByServer)
                {
                    Say(VosText.L("vos_chat_gif_server_off"));
                    return true;
                }

                if (!_open) Open();

                if (GifSearch.Configured && query.Length > 0
                    && GifSearch.State == GifSearch.Phase.Ready && GifSearch.ResultsQuery == query && GifSearch.Results.Count > 0)
                {
                    if (!SendResult(GifSearch.Results[0])) _restoreText = typed;
                    return true;
                }

                if (GifSearch.Configured && query.Length > 0 && _asked != query) Ask(query);

                _restoreText = typed;
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(OnEnter)} failed (non-fatal). Reason: {ex}");
            }

            return true;
        }

        // ---- sending --------------------------------------------------------------------------------

        private static bool SendResult(GifResult result)
        {
            Talker.Type type = Configuration.ConfigManager.alwaysShout != null && Configuration.ConfigManager.alwaysShout.Value
                ? Talker.Type.Shout
                : Talker.Type.Normal;

            if (!GifShareRpc.Send(result, type, out string refusal))
            {
                Notice(refusal);
                return false;
            }

            GifSearch.NotifyShared(result, GifSearch.ResultsQuery);
            ClearChatInput();
            Close();
            return true;
        }

        private static void ClearChatInput()
        {
            Chat chat = Chat.instance;
            if (chat == null || chat.m_input == null) return;

            chat.m_input.text = string.Empty;
            chat.m_hideTimer = 0f;
            _restoreText = null;
        }

        private static void Notice(string text)
        {
            _notice = text;
            _noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        // A line in the chat log itself, for the cases where the panel is not there to say it.
        private static void Say(string text)
        {
            Chat chat = Chat.instance;
            if (chat == null) return;

            chat.AddString(text);
            chat.m_hideTimer = 0f;
        }

        // ---- reading the chat input -----------------------------------------------------------------

        private static string ChatText()
        {
            Chat chat = Chat.instance;
            return chat != null && chat.m_input != null ? chat.m_input.text ?? string.Empty : string.Empty;
        }

        private static string TypedQuery()
        {
            return IsGifLine(ChatText(), out string rest) ? GifKlipy.CleanQuery(rest) : string.Empty;
        }

        // "/gif" alone, or "/gif" and a space and anything. "/gifs" is somebody else's word.
        public static bool IsGifLine(string text, out string rest)
        {
            rest = string.Empty;

            if (text == null || text.Length < Command.Length) return false;
            if (string.Compare(text, 0, Command, 0, Command.Length, StringComparison.OrdinalIgnoreCase) != 0) return false;
            if (text.Length > Command.Length && text[Command.Length] != ' ') return false;

            rest = text.Length > Command.Length + 1 ? text.Substring(Command.Length + 1) : string.Empty;
            return true;
        }

        // ---- drawing (OnGUI) ------------------------------------------------------------------------

        // `anchor` is the chat window's shared frame; the panel sits above it, or below it when there is no
        // room above.
        public static void Draw(Rect anchor)
        {
            if (!_open)
            {
                _panelRect = default;
                return;
            }

            try
            {
                Rect previous = _panelRect;

                // The cursor and input claim is the registry's (see RegistryId); this tells the watchdog the panel
                // is being drawn. Esc is the registry's too, so there is no Esc handling here any more.
                _lastDrawnFrame = Time.frameCount;

                Event e = Event.current;

                // Clicking away dismisses - but not a click on the chat box itself, which is the player
                // returning to the input to keep typing, nor on any other VikingOS chrome.
                if (e != null && e.type == EventType.MouseDown && e.button == 0
                    && !previous.Contains(e.mousePosition)
                    && !ChatOverhaulWindow.OverOwnChrome(e.mousePosition)
                    && !OverChatBox(e.mousePosition))
                {
                    Dismiss();
                    e.Use();
                    return;
                }

                DrawPanel(anchor);
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Draw)} failed (non-fatal, GIF panel closed). Reason: {ex}");
                Close();
            }
        }

        private static bool OverChatBox(Vector2 mouse)
        {
            return ChatWindowFix.TryGetChatGuiRect(out Rect chat) && chat.Contains(mouse);
        }

        private static void DrawPanel(Rect anchor)
        {
            ChatUi.BeginTip();   // rule 7 (amended): this panel's tip only
            float rowH = GiltFrameTheme.S(22f);
            float fieldH = GiltFrameTheme.S(26f);

            // Menus schema v2 rule 5: never taller or wider than the screen; the grid inside is what gives (it scrolls).
            float w = Mathf.Min(Mathf.Clamp(anchor.width, GiltFrameTheme.S(420f), GiltFrameTheme.S(760f)), Screen.width - 16f);
            float h = Mathf.Min(GiltFrameTheme.S(390f) + fieldH + 4f, Screen.height - 16f);     // the search field's row, so the grid keeps its size

            float y = anchor.y - h - 8f;
            if (y < 0f) y = anchor.yMax + 8f;

            var panel = new Rect(
                Mathf.Clamp(anchor.x, 0f, Mathf.Max(0f, Screen.width - w)),
                Mathf.Clamp(y, 0f, Mathf.Max(0f, Screen.height - h)),
                w, h);
            _panelRect = panel;

            GiltFrameTheme.DrawPanelFill(panel);
            GiltFrameTheme.DrawFrame(panel);

            Rect body = GiltFrameTheme.Body(panel);

            ChatUi.FitShadowed(new Rect(body.x, body.y, body.width - rowH - 4f, rowH), Title(), GiltFrameTheme.Header);

            if (ChatUi.CloseButton(new Rect(body.xMax - rowH, body.y, rowH, rowH)))
            {
                Dismiss();
                return;
            }

            // The footer's height follows its words: a status or error line in a longer language wraps onto more
            // lines (up to three) instead of being cut off, and the grid gives up the room.
            string left = FooterText();
            string credit = VosText.L("vos_chat_gif_powered", GifKlipy.Credit);
            float creditW = Mathf.Clamp(NoteRight().CalcSize(new GUIContent(credit)).x + 8f, GiltFrameTheme.S(120f), body.width * 0.4f);
            float footerH = Mathf.Clamp(GiltFrameTheme.Note.CalcHeight(new GUIContent(left), body.width - creditW),
                GiltFrameTheme.S(20f), GiltFrameTheme.S(60f));
            DrawFooter(new Rect(body.x, body.yMax - footerH, body.width, footerH), left, credit, creditW);

            float top = body.y + rowH + 4f;
            DrawSearchField(new Rect(body.x, top, body.width, fieldH));
            top += fieldH + 4f;

            var gridArea = new Rect(body.x, top, body.width, Mathf.Max(8f, body.yMax - footerH - 6f - top));
            GiltFrameTheme.DrawInset(gridArea);

            GifResult clicked = null;

            if (!GifSearch.Configured)
            {
                DrawSetup(gridArea);
            }
            else
            {
                clicked = DrawGrid(gridArea);

                // After the grid, and outside its scroll view, so it is drawn over everything and is not clipped.
                // Only for a tile the pointer has rested on: a popup that followed every pass of the pointer
                // across the grid would be a strobe.
                if (_hovered != null && Time.unscaledTime - _hoverSince >= HoverSeconds)
                {
                    MediaPopup.DrawNearPointer(GifMedia.Request(_hovered.PreviewUrl, true), 280f);
                }
            }

            // The Esc hint in the band the frame keeps for it, then the tooltip over everything the panel drew.
            ChatUi.PickerFooter(GiltFrameTheme.FooterLine(panel));
            ChatUi.DrawTip(panel);

            // Last, and outside the loop that found it: sending closes the panel and clears the results, and
            // doing that mid-loop would pull the list from under the draw.
            if (clicked != null) SendResult(clicked);
        }

        private static string Title()
        {
            if (!GifSearch.Configured) return VosText.L("vos_chat_gif_title");

            switch (GifSearch.State)
            {
                case GifSearch.Phase.Loading:
                    return VosText.L("vos_chat_gif_title_loading");
                case GifSearch.Phase.Ready:
                    return string.IsNullOrEmpty(GifSearch.ResultsQuery)
                        ? VosText.L("vos_chat_gif_title_trending")
                        : VosText.L("vos_chat_gif_title_for", GifSearch.ResultsQuery.ToUpperInvariant());
                default:
                    return VosText.L("vos_chat_gif_title");
            }
        }

        private static GUIStyle _placeholder;
        private static GUIStyle _placeholderSource;

        // The theme's text-field look with the text dimmed and italic. Rebuilt when the theme rebuilds its
        // styles (a scale or colour change replaces the objects), which is what the reference check is for.
        private static GUIStyle Placeholder()
        {
            if (_placeholder != null && ReferenceEquals(_placeholderSource, GiltFrameTheme.Field)) return _placeholder;

            _placeholderSource = GiltFrameTheme.Field;
            _placeholder = new GUIStyle(GiltFrameTheme.Field) { fontStyle = FontStyle.Italic };
            _placeholder.normal.textColor = GiltFrameTheme.Muted;
            return _placeholder;
        }

        // The mirror of the chat input (see the note at the top of the file). Always shown, key or no key: the
        // placeholder is the field's own default text, and the setup message below explains why it is idle.
        // One label each way, because the field style draws its own background and drawing it twice would
        // darken the box.
        //
        // "Search KLIPY" is the one string in this file that is NOT a 9L key, and must never become one: it is the default
        // placeholder text KLIPY's attribution terms require, word for word, in every language (GifKlipy.SearchPlaceholder).
        // The tooltip on the field is a key, and says that it mirrors the chat input (a player's first guess is to click it).
        private static void DrawSearchField(Rect r)
        {
            string tip = VosText.L("vos_chat_gif_field_tip");
            if (string.IsNullOrEmpty(_typed)) GUI.Label(r, new GUIContent(GifKlipy.SearchPlaceholder, tip), Placeholder());
            else GUI.Label(r, new GUIContent(_typed, tip), GiltFrameTheme.Field);
        }

        private static GUIStyle _noteRight;
        private static GUIStyle _noteRightSource;

        private static GUIStyle NoteRight()
        {
            if (_noteRight != null && ReferenceEquals(_noteRightSource, GiltFrameTheme.Note)) return _noteRight;

            _noteRightSource = GiltFrameTheme.Note;
            _noteRight = new GUIStyle(GiltFrameTheme.Note) { alignment = TextAnchor.MiddleRight };
            return _noteRight;
        }

        // What the footer's left side says now: a notice, the hovered GIF's title, the search's state or error, or the hint.
        private static string FooterText()
        {
            if (_notice != null && Time.unscaledTime < _noticeUntil) return _notice;
            if (_hovered != null) return _hovered.Title;
            if (GifSearch.State == GifSearch.Phase.Error) return GifSearch.Error;
            if (GifSearch.State == GifSearch.Phase.Loading) return VosText.L("vos_chat_gif_searching");
            if (GifSearch.State == GifSearch.Phase.Ready && GifSearch.Results.Count == 0) return VosText.L("vos_chat_gif_none");
            return VosText.L("vos_chat_gif_hint");
        }

        private static void DrawFooter(Rect r, string left, string credit, float creditW)
        {
            // The attribution is a requirement of the service, not decoration.
            GiltFrameTheme.DrawShadowed(new Rect(r.x, r.y, r.width - creditW, r.height), left, GiltFrameTheme.Note);
            ChatUi.FitShadowed(new Rect(r.xMax - creditW, r.y, creditW, r.height), credit, NoteRight());
        }

        private static GUIStyle _wrap;
        private static GUIStyle _wrapSource;

        private static GUIStyle Wrapped()
        {
            if (_wrap != null && ReferenceEquals(_wrapSource, GiltFrameTheme.Value)) return _wrap;

            _wrapSource = GiltFrameTheme.Value;
            _wrap = new GUIStyle(GiltFrameTheme.Value) { wordWrap = true, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Overflow };
            return _wrap;
        }

        // What the panel says when there is no API key: the whole of the setup, in the panel, so nobody has to
        // find a README to learn why a button does nothing.
        private static void DrawSetup(Rect area)
        {
            var inner = new Rect(area.x + 12f, area.y + 10f, area.width - 24f, area.height - 20f);

            // The words are one key (the config names inside it, "GIF Search API Key" and the menu path, stay English: they
            // are what the settings screen shows). It is shrunk to fit above the button when a language runs long.
            float buttonH = GiltFrameTheme.S(28f);
            var textBox = new Rect(inner.x, inner.y, inner.width, Mathf.Max(8f, inner.height - buttonH - 6f));
            ChatUi.FitBlock(textBox, VosText.L("vos_chat_gif_setup"), Wrapped());

            // The one step that is a website, one click away. Opens the player's browser, and only when asked.
            const string site = "partner.klipy.com";
            var open = new GUIContent(VosText.L("vos_chat_gif_open_site", site), VosText.L("vos_chat_gif_open_site_tip", site));
            float buttonW = Mathf.Min(inner.width, Mathf.Max(GiltFrameTheme.S(240f), GiltFrameTheme.Button.CalcSize(open).x + 16f));
            if (GUI.Button(new Rect(inner.x, inner.yMax - buttonH, buttonW, buttonH), open, GiltFrameTheme.Button))
            {
                Application.OpenURL("https://" + site);
            }
        }

        // The grid of thumbnails. Virtualised like the emoji grid - only rows in view are drawn, and only
        // their pictures are asked for - and returns the tile that was clicked this pass, if any.
        private static GifResult DrawGrid(Rect area)
        {
            List<GifResult> results = GifSearch.Results;

            float cell = GiltFrameTheme.S(96f);
            float gap = 4f;
            float step = cell + gap;

            var inner = new Rect(area.x + 4f, area.y + 4f, area.width - 8f, area.height - 8f);
            int cols = Mathf.Max(1, Mathf.FloorToInt((inner.width - 14f) / step));
            int tiles = results.Count + (GifSearch.HasNext ? 1 : 0);
            int rows = Mathf.Max(1, (tiles + cols - 1) / cols);

            Vector2 outerMouse = Event.current.mousePosition;
            bool pointerInside = inner.Contains(outerMouse);

            var content = new Rect(0f, 0f, inner.width - 14f, rows * step);
            _scroll = GUI.BeginScrollView(inner, _scroll, content);

            Vector2 mouse = Event.current.mousePosition;
            int firstRow = Mathf.Max(0, Mathf.FloorToInt(_scroll.y / step));
            int lastRow = Mathf.Min(rows - 1, Mathf.CeilToInt((_scroll.y + inner.height) / step));

            GifResult found = null;
            GifResult clicked = null;
            bool more = false;

            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    int i = row * cols + col;
                    if (i >= tiles) break;

                    var box = new Rect(col * step, row * step, cell, cell);
                    bool hover = pointerInside && box.Contains(mouse);
                    bool press = hover && Event.current.type == EventType.MouseDown && Event.current.button == 0;

                    GiltFrameTheme.DrawFill(box, new Color(0f, 0f, 0f, 0.35f));

                    if (i >= results.Count)
                    {
                        // The tile after the last result: the next page.
                        if (hover) GiltFrameTheme.DrawFill(box, GiltFrameTheme.Metal(0.25f));
                        bool loading = GifSearch.State == GifSearch.Phase.Loading;
                        GUI.Label(box, new GUIContent(loading ? "..." : VosText.L("vos_chat_gif_more"), loading ? string.Empty : VosText.L("vos_chat_gif_more_tip")), CenterLabel());
                        if (press) { more = true; Event.current.Use(); }
                        continue;
                    }

                    GifResult result = results[i];
                    GifAsset thumb = GifMedia.Request(result.ThumbUrl, false);

                    if (thumb.State == GifAssetState.Ready && thumb.Current != null)
                    {
                        GUI.DrawTexture(Fit(box, thumb.Width, thumb.Height), thumb.Current, ScaleMode.StretchToFill, true);
                    }

                    if (hover)
                    {
                        found = result;
                        GiltFrameTheme.DrawFill(box, GiltFrameTheme.Metal(0.20f));
                        GiltFrameTheme.DrawOutline(box, GiltFrameTheme.Gold, 1f);
                    }

                    if (press)
                    {
                        clicked = result;
                        Event.current.Use();
                    }
                }
            }

            GUI.EndScrollView();

            // The tile under the pointer, tracked across passes so the hover delay measures one resting
            // position, not one pass.
            if (found != _hovered)
            {
                _hovered = found;
                _hoverSince = Time.unscaledTime;

                if (found != null) GifMedia.Request(found.PreviewUrl, true);   // start loading before it is wanted
            }

            if (more) GifSearch.More();

            return clicked;
        }

        private static GUIStyle _center;
        private static GUIStyle _centerSource;

        private static GUIStyle CenterLabel()
        {
            if (_center != null && ReferenceEquals(_centerSource, GiltFrameTheme.Note)) return _center;

            _centerSource = GiltFrameTheme.Note;
            _center = new GUIStyle(GiltFrameTheme.Note) { alignment = TextAnchor.MiddleCenter };
            return _center;
        }

        // The picture inside a square tile, keeping its shape.
        private static Rect Fit(Rect box, int w, int h)
        {
            if (w <= 0 || h <= 0) return box;

            float aspect = w / (float)h;
            float dw = box.width;
            float dh = box.height;

            if (aspect > 1f) dh = box.height / aspect;
            else if (aspect < 1f) dw = box.width * aspect;

            return new Rect(box.x + (box.width - dw) * 0.5f, box.y + (box.height - dh) * 0.5f, dw, dh);
        }
    }
}
