// VOSAutoTest, phase U's U13 and U14: Menus schema rule 7 as amended on 2026-12-13 (GUI.tooltip cleared first in every window).
// U13: a control's tip is drawn while the real pointer rests on it (the F10 menu's Close button, whose tip is vos_ui_close_tip).
// U14: that window closed with the pointer left exactly where it was (no pointer move by the rig), and another VikingOS window
// opened: it must not draw the old tip. The other window is the driver's own, built on VosWindow like every VikingOS window, with
// no Close button and no control that has a tip, so any tip it draws can only be one left over. Copied from Away from Home's
// U13/U14 (commit f164d54, tools/afh-autotest/src/PhaseU.cs) and its pointer helper (PhaseS.cs).
using System;
using System.Collections;
using System.Runtime.InteropServices;
using BarrkUI.Layout;
using BarrkUI.UI;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        [StructLayout(LayoutKind.Sequential)] struct SPoint { public int X, Y; }
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hWnd, ref SPoint point);

        // The real pointer put on a GUI point (IMGUI coordinates: origin top left of the game window's client area).
        static void PointerAt(float guiX, float guiY)
        {
            try
            {
                var pt = new SPoint { X = Mathf.RoundToInt(guiX), Y = Mathf.RoundToInt(guiY) };
                IntPtr w = GetActiveWindow();
                if (w != IntPtr.Zero && ClientToScreen(w, ref pt)) SetCursorPos(pt.X, pt.Y);
            }
            catch (Exception ex) { Log("moving the pointer failed: " + ex.Message); }
        }

        static VosWindow _tipWindow;
        static bool _tipWindowShown;

        void OnGUI()
        {
            GuiFloorOnGUI();
            AllocOnGUI();
            if (!_tipWindowShown || _tipWindow == null) return;
            _tipWindow.Draw("VOSAutoTest: U14", null, () => GUILayout.Label("No control here has a tip."), null, null, closeKey: null, footerKey: null);
        }

        IEnumerator TipChecks()
        {
            Try(() => LayoutEditor.SetActive(true), "opening the F10 menu for U13");
            yield return Sec(1.2f);
            Rect r = LayoutMenu.CurrentRect;
            string tip = null;
            // U13: the Close button sits at the right of the bottom row.
            foreach (float fx in new[] { 0.86f, 0.80f, 0.74f })
                for (float fy = 0.975f; fy >= 0.80f && tip == null; fy -= 0.012f)
                {
                    PointerAt(r.x + r.width * fx, r.y + r.height * fy);
                    int f0 = Time.frameCount;
                    for (int k = 0; k < 4; k++) yield return null;
                    if (VosWindow.LastTipFrame > f0 && !string.IsNullOrEmpty(VosWindow.LastTipDrawn)) tip = VosWindow.LastTipDrawn;
                }
            Check(tip != null, "U13 a control's tip is drawn while the pointer rests on it (rule 7)",
                tip != null ? $"'{tip}'" : $"no tip found over the F10 menu's bottom row {G(r)}");

            // U14: closed with the pointer left where it is; another window opened; the old tip must not be drawn by it.
            Try(() => LayoutEditor.SetActive(false), "closing the F10 menu");
            yield return null;
            if (_tipWindow == null) _tipWindow = new VosWindow("VOSAutoTest.U14", () => new Vector2(520f, 260f), () => null, () => null);
            int open0 = Time.frameCount;
            _tipWindow.Open();
            _tipWindowShown = true;
            yield return Sec(1.5f);
            bool stale = VosWindow.LastTipFrame > open0 && VosWindow.LastTipDrawn == tip;
            Check(tip != null && _tipWindow.IsOpen && !stale, "U14 a closed window's tip is not drawn by the next window while the pointer stays put (rule 7, amended 2026-12-13)",
                tip == null ? "U13 found no tip to carry over" : $"test window open {_tipWindow.IsOpen}; last tip drawn since it opened: {(VosWindow.LastTipFrame > open0 ? "'" + VosWindow.LastTipDrawn + "'" : "none")}");
            _tipWindowShown = false;
            _tipWindow.Close();
            yield return Sec(0.5f);
        }
    }
}
