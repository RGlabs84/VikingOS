using System;
using System.Collections.Generic;
using SharedUI;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // "Which player?" - asked by the Whisper button and by the Trade button, so it is one control rather
    // than two that drift.
    //
    // WHY A PICKER AND NOT JUST TYPING A NAME. Valheim player names contain spaces and are chosen by their
    // owners, which means they contain whatever their owners felt like typing. Asking someone to spell one
    // exactly, from memory, before anything happens is how a feature gets used once. The typed form still
    // exists (/w works, and always will), but the button hands over a list of who is actually there.
    //
    // ANCHORED, NEVER FREE-FLOATING. It opens against the chat strip's rect, above or below depending on
    // which way there is room, for the same reason the emoji picker does: it belongs to the window that
    // opened it, and a second draggable panel is a second thing to tidy up.
    //
    // MENUS SCHEMA V2 (0.11.4). Registered with VosWindows as "VikingOS.PlayerPicker": modal (the cursor and the game's
    // input are the registry's while it is open, and the mouse wheel does not zoom the camera), closed on Esc, for the pause
    // menu and for the map, and withInventory because the chat strip is used next to the bag. No parent: the strip is not a
    // registered window, so opening the emoji grid or the GIF list closes this one (the registry's rule 10). It has a small
    // x like the other two pickers, a one-line Esc hint, a tooltip on the x, and is never taller than the screen.
    internal static class PlayerPicker
    {
        public const string RegistryId = "VikingOS.PlayerPicker";

        private const int MaxRows = 12;

        private static bool _open;
        private static string _titleKey = string.Empty;   // a 9L key ("vos_chat_picker_whisper"), looked up every draw
        private static Action<string, long> _onPick;
        private static Vector2 _scroll;
        private static Rect _rect;
        private static int _lastDrawnFrame = -1;

        static PlayerPicker()
        {
            UI.VosWindows.Register(RegistryId, () => _open, Close, modal: true, withInventory: true, group: "chat picker");   // a picker works beside whatever window is open: it only closes the other pickers
        }

        // Read by ChatOverhaulWindow.OverOwnChrome. A click that lands here must be recognised as landing on
        // VikingOS chrome, or Chat.Update's "any left mouse down defocuses the input" (34306-34311) closes
        // the chat window this picker is anchored to - the same defect that made the emoji button close its
        // own window before 0.6.1.
        public static Rect PanelRect => _open ? _rect : new Rect(0f, 0f, 0f, 0f);
        public static bool IsOpen => _open;

        /// <param name="titleKey">The 9L key of the list's title ("vos_chat_picker_whisper").</param>
        public static void Open(string titleKey, Action<string, long> onPick)
        {
            _open = true;
            _titleKey = titleKey ?? string.Empty;
            _onPick = onPick;
            _scroll = Vector2.zero;
            _lastDrawnFrame = Time.frameCount;   // the watchdog's clock starts now, not at the first paint
            UI.VosWindows.Opening(RegistryId);   // rule 10: the emoji grid and the GIF list close
        }

        public static void Close()
        {
            _open = false;
            _onPick = null;
            _rect = new Rect(0f, 0f, 0f, 0f);
        }

        // From ChatOverhaulWindow.PumpInputClaim (Update, outside the chat gate): the registry holds the cursor and
        // the game's input for as long as this list is open, and the list is drawn only through the chat strip - which
        // is not drawn at all when the server has switched VikingOS chat off, or before the chat box has been seen.
        // A list that is open and not being drawn would lock the player out of their own game with nothing on screen,
        // so it closes itself when two frames pass without a draw (the emoji grid and the GIF list do the same).
        public static void Watchdog()
        {
            if (_open && Time.frameCount - _lastDrawnFrame > 2) Close();
        }

        // Toggling with a DIFFERENT title reopens rather than closing: pressing Trade while the Whisper list
        // is up means "now show me the trade list", not "put that away".
        public static void Toggle(string titleKey, Action<string, long> onPick)
        {
            if (_open && string.Equals(_titleKey, titleKey, StringComparison.Ordinal))
            {
                Close();
                return;
            }

            Open(titleKey, onPick);
        }

        public static void Draw(Rect anchor)
        {
            if (!_open) return;
            // NO ChatUi.BeginTip() here, on purpose: this panel is drawn between the chat strip's buttons and the strip's own tip
            // (ChatOverhaulWindow.DrawDocked), so clearing here would wipe a strip tip before it was drawn. DrawDocked clears first.

            _lastDrawnFrame = Time.frameCount;

            List<KeyValuePair<string, long>> players = new List<KeyValuePair<string, long>>(WhisperRpc.OnlinePlayers());

            float rowH = GiltFrameTheme.S(34f);
            float pad = GiltFrameTheme.Band + 8f;
            float headerH = GiltFrameTheme.S(26f);
            float footerH = GiltFrameTheme.S(18f);

            int rows = Mathf.Clamp(players.Count, 1, MaxRows);
            float listH = rows * (rowH + 3f) + 8f;
            float h = pad * 2f + headerH + GiltFrameTheme.S(6f) + listH + GiltFrameTheme.S(4f) + footerH;

            // Menus schema v2 rule 5: never taller than the screen. The list is the part that gives (it scrolls).
            float over = h - (Screen.height - 16f);
            if (over > 0f)
            {
                float shorter = Mathf.Max(rowH + 8f, listH - over);
                h -= listH - shorter;
                listH = shorter;
            }

            // WIDE ENOUGH FOR A NAME, not merely as wide as whatever opened it. It used to take the anchor's
            // width, which is the 180-wide button column - so every name longer than about twelve characters
            // was clipped in the one control whose entire job is telling you who is there. Now a floor of
            // 320 and never wider than a third of the screen, so it stays a picker rather than a panel.
            float w = Mathf.Clamp(anchor.width, GiltFrameTheme.S(320f), Mathf.Max(GiltFrameTheme.S(320f), Screen.width * 0.34f));
            w = Mathf.Min(w, Screen.width - 16f);   // rule 5 for the width too

            // Above the strip when there is room, below when there is not - a chat window docked near the
            // top of the screen has no room above it, and a picker drawn off screen cannot be clicked.
            float y = anchor.y - h - GiltFrameTheme.S(6f);
            if (y < 0f) y = anchor.yMax + GiltFrameTheme.S(6f);

            float x = Mathf.Clamp(anchor.x, 0f, Mathf.Max(0f, Screen.width - w));
            _rect = new Rect(x, Mathf.Clamp(y, 0f, Mathf.Max(0f, Screen.height - h)), w, h);
            Rect panel = _rect;   // a pick closes the list (and zeroes _rect) before the footer below is drawn

            GiltFrameTheme.DrawPanelFill(panel);
            GiltFrameTheme.DrawFrame(panel);

            float ix = panel.x + pad;
            float iy = panel.y + pad;
            float iw = panel.width - pad * 2f;

            // The count is on the header because the commonest question this control gets asked is not "who"
            // but "is it even seeing anyone" - and a list that is short because the server is quiet looks
            // exactly like a list that is short because it is broken.
            string title = VosText.L(_titleKey);
            string header = players.Count > 0 ? VosText.L("vos_chat_players_header", title, players.Count) : title;
            ChatUi.FitShadowed(new Rect(ix, iy, iw - headerH - 4f, headerH), header, GiltFrameTheme.Header);

            // Close: the same small x the emoji grid and the GIF list have, and Esc (the registry's) does the same.
            if (ChatUi.CloseButton(new Rect(ix + iw - headerH, iy, headerH, headerH)))
            {
                Close();
                return;
            }

            iy += headerH + GiltFrameTheme.S(6f);

            if (players.Count == 0)
            {
                // The single-player case is not an error and should not read as one. It is also the case a
                // solo tester hits first, so it says what would make the list appear.
                GUI.Label(new Rect(ix, iy, iw, listH), VosText.L("vos_chat_players_none"), GiltFrameTheme.Note);
            }
            else
            {
                GUILayout.BeginArea(new Rect(ix, iy, iw, listH));
                _scroll = GUILayout.BeginScrollView(_scroll);

                for (int i = 0; i < players.Count; i++)
                {
                    if (!GUILayout.Button(players[i].Key, GiltFrameTheme.Row, GUILayout.Height(rowH))) continue;

                    // Captured before the callback runs: the callback may reopen this picker with a different
                    // list, and reading the loop variable afterwards would then be reading someone else's row.
                    KeyValuePair<string, long> picked = players[i];
                    Action<string, long> handler = _onPick;

                    Close();
                    handler?.Invoke(picked.Key, picked.Value);
                    break;
                }

                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }

            // Last: the Esc hint under the list, and the tooltip over everything drawn.
            ChatUi.PickerFooter(new Rect(ix, panel.yMax - pad - footerH, iw, footerH));
            ChatUi.DrawTip(panel);
        }
    }
}
