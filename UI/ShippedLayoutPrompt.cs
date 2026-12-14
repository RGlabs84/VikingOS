using System;
using System.Collections.Generic;
using System.Linq;
using BarrkUI.Configuration;
using BarrkUI.Layout;
using SharedUI;
using UnityEngine;

namespace BarrkUI.UI
{
    // "Keep your current layout, or try <name>?" - one question at a time for each shipped layout this profile is offered,
    // asked at the main menu.
    //
    // THE MAIN MENU IS THE RIGHT MOMENT FOR THIS. The cursor is already free and there is no Player whose input needs guarding,
    // so nothing the player is doing can be interrupted by it. A layout applied from here is config writes plus
    // LayoutEngine.ApplyAll, the same path the F10 preset row takes; a profile that has not yet measured its screen waits for
    // its first world instead (ShippedLayout.Try).
    //
    // CONSENT IS THE WHOLE DESIGN. A layout mod moving somebody's screen unasked is a bug report however good the arrangement
    // is, so the shipped screen arrives as a question. Answering "try it" saves the current screen as a preset FIRST - the
    // visible way back, one click in the preset row. Answering "keep" records the answer and touches nothing.
    //
    // 0.11.4 (menus schema v2 + 9L): the question is a VosWindow, "VikingOS.LayoutPrompt", registered with the VosWindows registry
    // as a modal window. It is a one-time prompt, so it has no saved place (both entries are null: it opens centred and writes
    // nothing). Its body scrolls where the screen is too short for the words, which used to be a window taller than the screen.
    //
    // WHAT THE REGISTRY DOES AT THE MAIN MENU (read from VosWindows.Tick, not yet seen in the game). Rule 9 asks Menu.instance,
    // Minimap.instance and InventoryGui.IsVisible(), none of which exists in the start scene (each answers "not open"), so it
    // never closes the prompt for a vanilla menu. Esc is read by ZInput, which the start scene's own menus use, so it closes the
    // newest window - this one - and the Menu.Show patch it keeps is never reached with no Menu. The cursor and input claims
    // go on Chat.HasFocus and GameCamera.UpdateMouseCapture, which are not called there. So it can be registered modal.
    // One thing it cannot do: the start scene's own buttons are uGUI, answered by the EventSystem, and no IMGUI window stops a
    // click reaching them (as before).
    internal static class ShippedLayoutPrompt
    {
        public const string WindowId = "VikingOS.LayoutPrompt";

        // The layout whose question is on screen, and the line a Try left behind until Done is pressed.
        private static ShippedLayout _asking;
        private static string _result;
        private static bool _faultLogged;

        // An answer clicked in the window (rule 11). It changes the buttons, the status line and the word on Close, which Draw is
        // handed before it could run a queue of its own - so it is not queued there but taken up here, at the next Layout pass,
        // before anything is laid out. The effect is the same one rule 11 asks for: never inside the callback.
        private static Action _pending;

        // Layouts whose Try failed this visit, or that the player put off with Not now / Esc. They are not asked again until the
        // player leaves the menu and comes back.
        private static readonly HashSet<ShippedLayout> _skipThisVisit = new HashSet<ShippedLayout>();

        // No saved place: the entries are null, so the window opens centred and saves nothing.
        private static readonly VosWindow Window = new VosWindow(WindowId, DesignSize, () => null, () => null);

        static ShippedLayoutPrompt()
        {
            VosWindows.Register(WindowId, () => Window.IsOpen, Dismiss, modal: true);
        }

        // For the test driver: whether the question is on screen, and where.
        public static bool IsOpen => Window.IsOpen;
        public static Rect WindowRect => Window.Rect;

        // Drawn from Plugin.OnGUI. A fault here is logged once and must never reach the main menu itself.
        public static void Draw()
        {
            try
            {
                DrawPrompt();
            }
            catch (Exception ex)
            {
                if (_faultLogged) return;
                _faultLogged = true;
                Plugin.Log.LogWarning($"the layout prompt could not be drawn (non-fatal, the menu is unaffected). Reason: {ex.Message}");
            }
        }

        private static void DrawPrompt()
        {
            // The singleton only exists in the start scene. Leaving it forgets any unfinished answer, so the next visit to the
            // menu starts clean instead of repeating a stale result. Rule 12: what the question is about is gone, so it closes.
            if (FejdStartup.instance == null)
            {
                _asking = null;
                _result = null;
                _pending = null;
                _skipThisVisit.Clear();
                Window.Close();
                return;
            }

            Event layoutEvent = Event.current;
            if (_pending != null && layoutEvent != null && layoutEvent.type == EventType.Layout)
            {
                Action answer = _pending;
                _pending = null;
                answer();
            }

            // Every client passes this point, so the preset row lists each shipped layout even for players who never take the
            // offer. Revision-gated, so once a layout is extracted this is a few comparisons.
            foreach (ShippedLayout layout in ShippedLayout.All) layout.EnsureExtracted();

            if (_asking == null)
            {
                _asking = ShippedLayout.All.FirstOrDefault(l => l.Pending && !_skipThisVisit.Contains(l));
                if (_asking == null)
                {
                    Window.Close();
                    return;
                }
            }

            DrawWindow(_asking);
        }

        // Its own method, so DrawPrompt holds no closure: the lambdas below capture `asking`, and C# makes their closure when the scope
        // that declares it is entered, which in DrawPrompt was its first line, on every frame of play where it returns at once (0.13.0,
        // D3.6: 31.9 bytes a call in the client rig's phase AL, run 20261214-053210, while each of the early return's steps read 0).
        private static void DrawWindow(ShippedLayout asking)
        {
            ConfigManager.ApplyTheme();

            // Opened here rather than from Update: its size is measured with the theme's styles.
            if (!Window.IsOpen) Window.Open();

            bool answered = _result != null;

            // Close is "Not now" while the question stands (it comes back next visit) and "Done" once the answer has been read.
            bool closed = Window.Draw(
                VosText.L("vos_layout_prompt_title"),
                null,
                () => DrawBody(asking),
                answered ? null : VosText.L("vos_layout_prompt_ask_again"),
                answered ? (Action)null : () => DrawAnswers(asking),
                answered ? "vos_layout_prompt_done" : "vos_layout_prompt_not_now");

            if (closed) Dismiss();
        }

        // Not now, Esc and Done all end here. An unanswered question is put off until the next visit to the menu; an answer that
        // has been read is finished with.
        private static void Dismiss()
        {
            _pending = null;

            if (_result != null)
            {
                _result = null;
                _asking = null;
            }
            else if (_asking != null)
            {
                _skipThisVisit.Add(_asking);
                _asking = null;
            }

            Window.Close();
        }

        private static string CurrentText(ShippedLayout asking) =>
            _result ?? (asking.Question + "\n\n" + VosText.L("vos_layout_prompt_saves", asking.SavedAs));

        private static void DrawBody(ShippedLayout asking)
        {
            GUILayout.Label(CurrentText(asking), GiltFrameTheme.Note);
        }

        private static void DrawAnswers(ShippedLayout asking)
        {
            GUIContent keep = VosWindow.Tip(VosText.L("vos_layout_prompt_keep"), VosText.L("vos_layout_prompt_keep_tip"));
            GUIContent tryIt = VosWindow.Tip(asking.TryLabel, VosText.L("vos_layout_prompt_try_tip", asking.SavedAs));

            // Both answers change which controls exist (the question gives way to the answer, or to the next question), so each is
            // only requested here and done at the next Layout pass (rule 11).
            if (GUILayout.Button(keep, GiltFrameTheme.Button, GUILayout.Width(ButtonWidth(keep, GiltFrameTheme.Button))))
            {
                // _asking is cleared by the answer, so nothing may read it afterwards.
                _pending = () =>
                {
                    asking.MarkAnswered();
                    _asking = null;
                };
            }

            GUILayout.Space(GiltFrameTheme.S(8f));

            if (GUILayout.Button(tryIt, GiltFrameTheme.Primary, GUILayout.Width(ButtonWidth(tryIt, GiltFrameTheme.Primary))))
            {
                _pending = () =>
                {
                    _result = asking.Try();

                    // A Try that did not go through leaves the question open; it is not offered again until the menu is re-entered.
                    if (asking.Pending) _skipThisVisit.Add(asking);
                };
            }
        }

        private static GUIStyle _statusMeasure, _statusMeasureSource;

        private static GUIStyle StatusMeasure()
        {
            if (_statusMeasure == null || !ReferenceEquals(_statusMeasureSource, GiltFrameTheme.Key))
            {
                _statusMeasureSource = GiltFrameTheme.Key;
                _statusMeasure = new GUIStyle(GiltFrameTheme.Key) { wordWrap = true };
            }
            return _statusMeasure;
        }

        // As wide as its words, so a long language does not clip a button.
        private static float ButtonWidth(GUIContent content, GUIStyle style) =>
            Mathf.Max(GiltFrameTheme.S(120f), style.CalcSize(content).x + 16f);

        // The words decide the height: the window is as tall as its question, and the window caps that at the screen and scrolls
        // the body when the screen is shorter.
        private static Vector2 DesignSize()
        {
            float w = Mathf.Min(GiltFrameTheme.S(540f), Screen.width * 0.8f);

            ShippedLayout asking = _asking;
            if (asking == null) return new Vector2(w, GiltFrameTheme.S(240f));

            float inner = w - 2f * (GiltFrameTheme.Band + GiltFrameTheme.Pad) - GiltFrameTheme.S(20f);   // room for a scroll bar

            float bodyH = GiltFrameTheme.Note.CalcHeight(new GUIContent(CurrentText(asking)), inner);

            // The status line is the window's own (a wrapped, muted line); this measures it the same way.
            float statusH = 0f;
            if (_result == null)
                statusH = StatusMeasure().CalcHeight(new GUIContent(VosText.L("vos_layout_prompt_ask_again")), inner) + 4f;

            float buttonsH = GiltFrameTheme.Primary.CalcSize(new GUIContent("Xg")).y + 8f;

            return new Vector2(w,
                2f * GiltFrameTheme.Band + GiltFrameTheme.TitleHeight + GiltFrameTheme.FooterHeight + bodyH + statusH + buttonsH + GiltFrameTheme.S(24f));
        }
    }
}
