// VOSAutoTest, phase ED: the two demo layouts VikingOS ships (0.13.0), loaded from their shipped files and checked on screen.
//
// The owner picked two takes of phase E's three on 2026-12-13 (review page "Example: Modded Server", takes 3 and 1; "Both, as two
// demos"): take 3 ships as Presets\Example - Modded Server.json, take 1 as Presets\Example - Split View.json. This phase checks what a
// player gets: nothing while "Example Layouts" is off; both files in the preset folder once it is on; the F10 row's shown name and the
// file being one preset; and each one LOADED (not placed by the test) keeping phase E's promises on this screen: nothing overlaps,
// the 16 px margin holds, stamina's bar bottom is level with health's and eitr's middle with stamina's. Run at a second resolution
// (run-autotest.ps1 -Only ED -Width 1600 -Height 900) it is the review page's "NOT ASSESSED: a second resolution" line.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BarrkUI;
using BarrkUI.Configuration;
using BarrkUI.Layout;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        IEnumerator PhaseED()
        {
            Player p = Player.m_localPlayer;
            Result("INFO", "the screen", $"{Screen.width} x {Screen.height}");
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            Minimap.instance.SetMapMode(Minimap.MapMode.Small);

            var demos = new[]
            {
                (File: "Example - Modded Server", Key: "vos_layout_demo_modded_server", From: "take 3"),
                (File: "Example - Split View", Key: "vos_layout_demo_split_view", From: "take 1"),
            };
            var ids = new Dictionary<string, string> { { "chat", "Chat_box/root" }, { "minimap", "small" }, { "health", "healthpanel" },
                { "stamina", "staminapanel" }, { "eitr", "eitrpanel" }, { "effects", "StatusEffects" } };
            var t = ids.ToDictionary(kv => kv.Key, kv => FindTarget(kv.Value));
            if (t.Values.Any(x => x == null)) { Result("FAIL", "the six elements of the demo layouts are found", string.Join(", ", t.Select(kv => kv.Key + "=" + (kv.Value?.Id ?? "MISSING")))); yield break; }

            bool was = ConfigManager.exampleLayouts.Value;
            holdBars = true;
            StartCoroutine(HoldBars(p));
            try
            {
                if (was) { ConfigManager.exampleLayouts.Value = false; yield return null; }
                if (ConfigManager.exampleModdedServerExtracted.Value > 0 || ConfigManager.exampleSplitViewExtracted.Value > 0)
                    Result("SKIP", "with Example Layouts off, no demo is written into the preset folder",
                        "NOT ASSESSED: this profile had them written by an earlier run (the rig's profile is not fresh)");
                else
                    Check(demos.All(d => !LayoutPresets.Exists(d.File)), "with Example Layouts off, no demo is written into the preset folder",
                        string.Join(", ", demos.Select(d => d.File + (LayoutPresets.Exists(d.File) ? " present" : " absent"))));

                ConfigManager.exampleLayouts.Value = true;   // SettingChanged writes them at once (ShippedLayout.ExtractDemos)
                yield return Sec(0.5f);

                foreach (var d in demos)
                {
                    string shown = VosText.L(d.Key);
                    Check(LayoutPresets.Exists(d.File), $"{shown}: in the preset folder once Example Layouts is on", d.File + ".json");
                    Check(ShippedLayout.ShownAs(d.File) == shown && ShippedLayout.FileOf(shown) == d.File && ShippedLayout.FileOf(VosText.En(d.Key)) == d.File,
                        $"{shown}: the F10 row shows it by that name, and that name (or the English one) loads the same file", $"shown '{ShippedLayout.ShownAs(d.File)}', file '{ShippedLayout.FileOf(shown)}'");

                    Try(LayoutEngine.ResetAll, "back to the default before " + d.File); LayoutEngine.Commit();
                    yield return Sec(1f);
                    HudState(p);
                    yield return Sec(1.5f);
                    bool loaded = LayoutPresets.Load(d.File, out string msg, english: true);
                    Check(loaded, $"{shown}: loads from its shipped file (the owner's {d.From})", msg);
                    yield return Sec(1.5f);
                    ShowChat();
                    yield return Sec(0.5f);
                    yield return new WaitForEndOfFrame();

                    var boxes = new Dictionary<string, Rect>();
                    foreach (var kv in t) if (RectOf(kv.Value, out Rect r)) boxes[kv.Key] = r;
                    string problems = LayoutProblems(boxes);
                    Result("INFO", $"{shown}: where each element stands (screen px, y up)", string.Join(", ", boxes.Select(kv => kv.Key + G(kv.Value))));
                    Check(problems == null, $"{shown}: nothing overlaps and everything keeps the {Margin:0} px margin at {Screen.width} x {Screen.height}",
                        problems ?? string.Join(", ", boxes.Select(kv => kv.Key + G(kv.Value))));

                    Hud hud = Hud.instance;
                    float hb = BarY(hud.m_healthBarFast, 0f), sb = BarY(hud.m_staminaBar2Fast, 0f);
                    float sm = BarY(hud.m_staminaBar2Fast, 0.5f), em = p.m_maxEitr > 0f ? BarY(hud.m_eitrBarFast, 0.5f) : sm;
                    bool lined = !float.IsNaN(hb) && !float.IsNaN(sb) && !float.IsNaN(em) && Mathf.Abs(sb - hb) <= 2f && Mathf.Abs(em - sm) <= 2f;
                    Check(lined, $"{shown}: the bars are lined up by their visible bars as loaded (within 2 px)",
                        $"bottoms (y up): health {hb:0.0}, stamina {sb:0.0}; middles: stamina {sm:0.0}, eitr {em:0.0}");
                    yield return Shot("ED-" + d.File.Replace(' ', '-').Replace("---", "-") + "-" + Screen.width + "x" + Screen.height);
                }
            }
            finally
            {
                ConfigManager.exampleLayouts.Value = was;
                Try(LayoutEngine.ResetAll, "back to the default"); LayoutEngine.Commit();
                holdBars = false;
                if (EnvMan.instance != null) EnvMan.instance.m_debugTimeOfDay = false;
            }
            yield return Sec(1f);
        }
    }
}
