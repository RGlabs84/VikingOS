using BarrkUI.Configuration;
using BarrkUI.Layout;
using SharedUI;
using UnityEngine;

namespace BarrkUI.UI
{
    // "Keep your current layout, or try Wubarrk's Wonderland default?" - asked once, at the main menu.
    //
    // THE MAIN MENU IS THE ONE RIGHT MOMENT FOR THIS, for three reasons that took a design pass to line
    // up. The cursor is already free and there is no Player whose input needs guarding, so this is the
    // one VikingOS window that claims nothing from UIFocus. Nothing the player is doing can be interrupted
    // by it. And a preset genuinely APPLIES from here: LayoutPresets.Load is config writes plus
    // LayoutEngine.ApplyAll, and ApplyAll with no elements discovered still replaces LayoutStore - which
    // is exactly what discovery re-reads on the first live frame of the next world. No queue, no deferred
    // apply, no half-applied screen.
    //
    // CONSENT IS THE WHOLE DESIGN. A layout mod moving somebody's screen unasked is a bug report however
    // good the arrangement is (LayoutDefaults says this in its own words), so the shipped screen arrives
    // as a question. Answering "try it" saves the current screen as a preset named "Previous" FIRST - the
    // visible way back, one click in the preset row - on top of the layout.backup.json that ApplyAll
    // writes anyway. Answering "keep" records the answer and touches nothing.
    internal static class WonderlandPrompt
    {
        private static string _result;

        public static void Draw()
        {
            if (!WonderlandLayout.Available) return;
            if (ConfigManager.wonderlandOffered == null) return;
            if (FejdStartup.instance == null) return;   // the singleton only exists in the start scene

            // Answered this revision, and no result still on screen: nothing to say. A NEW revision
            // re-asks - the question is materially different when the screen behind it changed.
            bool answered = ConfigManager.wonderlandOffered.Value >= WonderlandLayout.CurrentRevision;
            if (answered && _result == null) return;

            // Every client passes this gate, so the preset row lists Wonderland even for players who
            // never take the prompt's offer.
            WonderlandLayout.EnsureExtracted();

            ConfigManager.ApplyTheme();

            string body = _result ??
                "Keep your current layout, or try Wubarrk's Wonderland default layout?\n\n" +
                "Trying it saves your current screen first, as a preset called \"Previous\" - you can " +
                "switch back any time from the preset row of the in-game F10 menu.";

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
                }
                return;
            }

            float half = (r.width - pad * 2f - gap) * 0.5f;

            if (GUI.Button(new Rect(r.x + pad, y, half, rowH), "Keep my layout", GiltFrameTheme.Button))
            {
                ConfigManager.wonderlandOffered.Value = WonderlandLayout.CurrentRevision;
            }

            if (GUI.Button(new Rect(r.x + pad + half + gap, y, half, rowH), "Try Wonderland", GiltFrameTheme.Primary))
            {
                ConfigManager.wonderlandOffered.Value = WonderlandLayout.CurrentRevision;
                _result = TryWonderland();
            }
        }

        private static string TryWonderland()
        {
            // Best-effort, and its failure must not block the offer - a profile that has never arranged
            // anything still deserves the shipped screen. The result line says whether the way back
            // exists, because "your old screen is saved" is a promise worth only what actually happened.
            bool saved = LayoutPresets.Save("Previous", out string savedMessage);
            if (!saved) Plugin.Log.LogWarning($"wonderland: could not save the \"Previous\" preset first. Reason: {savedMessage}");

            if (!LayoutPresets.Load(WonderlandLayout.PresetName, out string loadedMessage))
            {
                return $"That did not work, and nothing was changed: {loadedMessage}";
            }

            return "The Wonderland layout is in place - it will greet you in the next world you enter."
                   + (saved
                       ? " Your old screen is saved as the \"Previous\" preset."
                       : " (Your old screen could not be saved as a preset, but layout.backup.json was written.)");
        }
    }
}
