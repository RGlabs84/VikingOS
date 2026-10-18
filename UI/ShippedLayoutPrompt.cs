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
    // so this is the one VikingOS window that claims nothing from UIFocus. Nothing the player is doing can be interrupted by it.
    // A layout applied from here is config writes plus LayoutEngine.ApplyAll, the same path the F10 preset row takes; a profile
    // that has not yet measured its screen waits for its first world instead (ShippedLayout.Try).
    //
    // CONSENT IS THE WHOLE DESIGN. A layout mod moving somebody's screen unasked is a bug report however good the arrangement
    // is, so the shipped screen arrives as a question. Answering "try it" saves the current screen as a preset FIRST - the
    // visible way back, one click in the preset row. Answering "keep" records the answer and touches nothing.
    internal static class ShippedLayoutPrompt
    {
        // The layout whose question is on screen, and the line a Try left behind until Done is pressed.
        private static ShippedLayout _asking;
        private static string _result;
        private static bool _faultLogged;

        // Layouts whose Try failed this visit. They are not asked again until the player leaves the menu and comes back.
        private static readonly HashSet<ShippedLayout> _skipThisVisit = new HashSet<ShippedLayout>();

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
            // menu starts clean instead of repeating a stale result.
            if (FejdStartup.instance == null)
            {
                _asking = null;
                _result = null;
                _skipThisVisit.Clear();
                return;
            }

            // Every client passes this point, so the preset row lists each shipped layout even for players who never take the
            // offer. Revision-gated, so once a layout is extracted this is a few comparisons.
            foreach (ShippedLayout layout in ShippedLayout.All) layout.EnsureExtracted();

            if (_asking == null)
            {
                _asking = ShippedLayout.All.FirstOrDefault(l => l.Pending && !_skipThisVisit.Contains(l));
                if (_asking == null) return;
            }

            ShippedLayout asking = _asking;
            ConfigManager.ApplyTheme();

            string body = _result ?? (asking.Question + "\n\n" +
                "Trying it saves your current screen first, as a preset called \"" + asking.SavedAs + "\" - you can " +
                "switch back any time from the preset row of the in-game F10 menu.");

            float w = Mathf.Min(GiltFrameTheme.S(540f), Screen.width * 0.8f);
            float pad = GiltFrameTheme.Band + GiltFrameTheme.Pad;
            float rowH = GiltFrameTheme.S(34f);
            float gap = GiltFrameTheme.S(10f);

            float bodyH = GiltFrameTheme.Note.CalcHeight(new GUIContent(body), w - pad * 2f);
            float h = GiltFrameTheme.Band + GiltFrameTheme.TitleHeight + bodyH + gap + rowH + pad;

            var r = new Rect(
                Mathf.Round((Screen.width - w) * 0.5f),
                Mathf.Round((Screen.height - h) * 0.38f),   // a touch above centre, where menu dialogs sit
                w, h);

            GiltFrameTheme.DrawWindow(r, "VIKING OS");

            float y = r.y + GiltFrameTheme.Band + GiltFrameTheme.TitleHeight - 8f;
            GUI.Label(new Rect(r.x + pad, y, r.width - pad * 2f, bodyH), body, GiltFrameTheme.Note);
            y += bodyH + gap;

            if (_result != null)
            {
                float doneW = GiltFrameTheme.S(120f);
                if (GUI.Button(new Rect(r.center.x - doneW * 0.5f, y, doneW, rowH), "Done", GiltFrameTheme.Primary))
                {
                    _result = null;
                    _asking = null;
                }
                return;
            }

            float half = (r.width - pad * 2f - gap) * 0.5f;

            // Keep returns straight away: _asking is cleared by the click, so nothing below may read it.
            if (GUI.Button(new Rect(r.x + pad, y, half, rowH), "Keep my layout", GiltFrameTheme.Button))
            {
                asking.MarkAnswered();
                _asking = null;
                return;
            }

            if (GUI.Button(new Rect(r.x + pad + half + gap, y, half, rowH), asking.TryLabel, GiltFrameTheme.Primary))
            {
                _result = asking.Try();

                // A Try that did not go through leaves the question open; it is not offered again until the menu is re-entered.
                if (asking.Pending) _skipThisVisit.Add(asking);
            }
        }
    }
}
