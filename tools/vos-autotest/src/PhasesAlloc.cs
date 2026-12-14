// VOSAutoTest, phase AL: WHAT EACH OF VIKINGOS'S PER-FRAME ENTRY POINTS ALLOCATES (0.13.0, D3.6: "VikingOS allocates nothing on every frame
// of normal play"). The profiler's per-section bytes come from GC.GetTotalMemory, which moves in whole heap blocks and counts every
// thread, so on one build it read 961 and 1,262 bytes a frame (runs 20261214-001609 and -003013); the runtime's per-thread counter does
// not track (a 256 KB probe did not move it). So each entry point is called many times in a row, the heap read before and after: many
// calls make a few bytes a call readable, and nothing else runs in between. Update and LateUpdate pieces from a coroutine, OnGUI pieces
// inside the driver's own Repaint. Two rounds, the second reported (the first warms caches); a round a collection fell into is run
// again. The inventory is SHUT and the player still, the steady state the claim is about. A method with a once-a-frame or timed guard
// does its work on the first call only, so its figure reads low: those are named in the line.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BarrkUI;
using BarrkUI.UI;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        // 10,000 calls, three repeats, the HIGHEST kept. The heap figure can miss a real allocation (after a collection the game's Boehm
        // collector hands out freed small objects without growing the heap: GUI.Button with a string, which allocates through
        // GUIContent.Temp on every call, read 0.0 on run 20261214-050852), and it can only be raised by noise in whole blocks. A method
        // that reads over 1 byte a call on any repeat is looked at; the collections against the baseline decide.
        const int AllocCalls = 10000;
        const int AllocRepeats = 3;

        static readonly List<(string Name, Action Call)> allocGui = new List<(string, Action)>();
        static readonly Dictionary<string, double> allocGuiResult = new Dictionary<string, double>();
        // the pieces a widget is made of, and Unity's own calls with VikingOS's styles: INFO only, not part of AL1
        static readonly List<(string Name, Action Call)> allocSub = new List<(string, Action)>();
        static readonly Dictionary<string, double> allocSubResult = new Dictionary<string, double>();
        static bool allocGuiWanted;
        static readonly Dictionary<string, int> allocGuiLabels = new Dictionary<string, int>();   // lines one call draws

        // From the driver's one OnGUI (PhasesTips.cs).
        void AllocOnGUI()
        {
            if (!allocGuiWanted || Event.current.type != EventType.Repaint) return;
            allocGuiWanted = false;
            foreach (var (name, call) in allocGui)
            {
                int l0 = HudWidgets.LabelCalls;
                Safe(call);
                allocGuiLabels[name] = HudWidgets.LabelCalls - l0;
                allocGuiResult[name] = MeasureCalls(() => Safe(call));
            }
            foreach (var (name, call) in allocSub) allocSubResult[name] = MeasureCalls(() => Safe(call));
        }

        static double MeasureCalls(Action call)
        {
            double best = double.NaN;
            for (int attempt = 0, kept = 0; attempt < AllocRepeats + 3 && kept < AllocRepeats; attempt++)
            {
                int gc = GC.CollectionCount(0);
                long a = GC.GetTotalMemory(false);
                for (int i = 0; i < AllocCalls; i++) call();
                long b = GC.GetTotalMemory(false);
                if (GC.CollectionCount(0) != gc) continue;   // a collection fell in: not counted
                kept++;
                double v = (double)(b - a) / AllocCalls;
                if (double.IsNaN(best) || v > best) best = v;
            }
            return best;
        }

        static void Safe(Action a) { try { a(); } catch (Exception) { } }

        IEnumerator PhaseAL()
        {
            Player p = Player.m_localPlayer;
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            EnvMan.instance.m_debugTimeOfDay = true;
            EnvMan.instance.m_debugTime = 0.5f;
            p.m_lookPitch = 10f;
            yield return Sec(3f);

            var update = new List<(string, Action)>
            {
                ("ChatRelay.Pump", () => BarrkUI.ChatOverhaul.ChatRelay.Pump()),
                ("TradeRpc.Tick", () => BarrkUI.Trading.TradeRpc.Tick()),
                ("NearbyWindow.Update", () => BarrkUI.Chests.NearbyWindow.Update()),
                ("VosWindows.Tick", () => VosWindows.Tick()),
                ("EmojiPicker.Watchdog", () => BarrkUI.ChatOverhaul.EmojiPicker.Watchdog()),
                ("GifPicker.Watchdog", () => BarrkUI.ChatOverhaul.GifPicker.Watchdog()),
                ("GifMedia.Pump", () => BarrkUI.ChatOverhaul.GifMedia.Pump()),
                ("ChatOverhaulWindow.PumpInputClaim", () => BarrkUI.ChatOverhaul.ChatOverhaulWindow.PumpInputClaim()),
                ("TradeWindow.PumpInputClaim", () => BarrkUI.Trading.TradeWindow.PumpInputClaim()),
                ("ArmsEngine.Tick", () => BarrkUI.HallOfArms.ArmsEngine.Tick()),
                ("QuickSlots.Tick", () => BarrkUI.HallOfArms.QuickSlots.Tick()),
                ("HallOfArmsWindow.Tick", () => BarrkUI.HallOfArms.HallOfArmsWindow.Tick()),
                ("QuestApiReader.Tick", () => BarrkUI.Quests.QuestApiReader.Tick()),
                ("ChatOverhaulWindow.Tick", () => BarrkUI.ChatOverhaul.ChatOverhaulWindow.Tick()),
                ("GifPicker.Tick", () => BarrkUI.ChatOverhaul.GifPicker.Tick()),
                ("LayoutEditor.Tick", () => BarrkUI.Layout.LayoutEditor.Tick()),
                // LateUpdate
                ("StatusEffectNames.LateUpdate", () => BarrkUI.Layout.StatusEffectNames.LateUpdate()),
                ("LayoutEngine.LateUpdate", () => BarrkUI.Layout.LayoutEngine.LateUpdate()),
                ("HallOfArmsPanel.LateUpdate", () => BarrkUI.HallOfArms.HallOfArmsPanel.LateUpdate()),
                ("AzuNorseSkin.LateUpdate", () => BarrkUI.HallOfArms.AzuNorseSkin.LateUpdate()),
                ("QuickBar.LateUpdate", () => BarrkUI.HallOfArms.QuickBar.LateUpdate()),
            };
            allocGui.Clear();
            allocGui.Add(("PanelFrame.Draw", () => PanelFrame.Draw()));
            // each widget alone: the rect list is reset per call, as HudWidgets.Draw does, so its growth in this loop is not charged
            allocGui.Add(("HudWidgets.DrawClock", () => { BarrkUI.Layout.LayoutSnap.BeginWidgetRects(); HudWidgets.DrawClock(); }));
            allocGui.Add(("HudWidgets.DrawWeight", () => { BarrkUI.Layout.LayoutSnap.BeginWidgetRects(); HudWidgets.DrawWeight(); }));
            allocGui.Add(("HudWidgets.DrawCompass", () => { BarrkUI.Layout.LayoutSnap.BeginWidgetRects(); HudWidgets.DrawCompass(); }));
            allocGui.Add(("HudWidgets.Draw (all of it)", () => HudWidgets.Draw()));
            allocGui.Add(("QuickBar.OnGUI", () => BarrkUI.HallOfArms.QuickBar.OnGUI()));
            allocGui.Add(("MinimapControls.OnGUI", () => BarrkUI.Skin.MinimapControls.OnGUI()));
            allocGui.Add(("ChatOverhaulWindow.Draw", () => { if (BarrkUI.ChatOverhaul.ChatFeatures.Enabled) BarrkUI.ChatOverhaul.ChatOverhaulWindow.Draw(); }));
            allocGui.Add(("TradeWindow.Draw", () => BarrkUI.Trading.TradeWindow.Draw()));
            allocGui.Add(("NearbyWindow.Draw", () => BarrkUI.Chests.NearbyWindow.Draw()));
            allocGui.Add(("LayoutEditor.Draw", () => BarrkUI.Layout.LayoutEditor.Draw()));
            allocGui.Add(("ShippedLayoutPrompt.Draw", () => ShippedLayoutPrompt.Draw()));

            allocSub.Clear();
            var cr = new Rect(-600f, -600f, 140f, 24f);
            var gc = new GUIContent("Local");
            GUIStyle KeyS() => HudWidgets.KeyStyle(1f);
            GUIStyle ValS() => HudWidgets.ValueStyle(1f);
            allocSub.Add(("GUI.Label(GUIContent) the widgets' key style", () => GUI.Label(cr, gc, KeyS())));
            allocSub.Add(("GUI.Label(GUIContent) the widgets' value style", () => GUI.Label(cr, gc, ValS())));
            allocSub.Add(("GUI.Label(GUIContent) the theme's Value style, rich text on", () => GUI.Label(cr, gc, SharedUI.GiltFrameTheme.Value)));
            var richOff = new GUIStyle(SharedUI.GiltFrameTheme.Value) { richText = false };
            allocSub.Add(("GUI.Label(GUIContent) the theme's Value style, rich text off", () => GUI.Label(cr, gc, richOff)));
            allocSub.Add(("GUI.Label(string) the widgets' value style", () => GUI.Label(cr, "11:17 PM", ValS())));
            allocSub.Add(("HudWidgets.Label", () => HudWidgets.Label(cr, "Local", KeyS())));
            allocSub.Add(("GUI.DrawTexture(a shadow texture)", () => { if (HudWidgets.LastShadowTexture != null) GUI.DrawTexture(cr, HudWidgets.LastShadowTexture); }));
            allocSub.Add(("GUI.color set and put back", () => { Color c = GUI.color; GUI.color = new Color(c.r, c.g, c.b, 0.7f); GUI.color = c; }));
            allocSub.Add(("HudWidgets.Measure (kept)", () => HudWidgets.Measure(KeyS(), "Local")));
            allocSub.Add(("HudWidgets.KeyStyle", () => HudWidgets.KeyStyle(1f)));
            allocSub.Add(("HudWidgets.ScaleOf", () => HudWidgets.ScaleOf(HudWidgets.ClockId, BarrkUI.Configuration.ConfigManager.hudClockScale)));
            allocSub.Add(("HudWidgets.WidgetRect", () => HudWidgets.WidgetRect(HudWidgets.ClockId, BarrkUI.Configuration.ConfigManager.hudClockX, BarrkUI.Configuration.ConfigManager.hudClockY, 140f, 70f)));
            allocSub.Add(("HudWidgets.HandleInput", () => { Rect rr = cr; HudWidgets.HandleInput(HudWidgets.ClockId, ref rr, BarrkUI.Configuration.ConfigManager.hudClockX, BarrkUI.Configuration.ConfigManager.hudClockY, BarrkUI.Configuration.ConfigManager.hudClockScale, 140f); }));
            allocSub.Add(("HudWidgets.DrawShell (registers a rect: its list grows in this loop)", () => HudWidgets.DrawShell(cr, 1f)));
            allocSub.Add(("LayoutSnap.BeginWidgetRects", () => BarrkUI.Layout.LayoutSnap.BeginWidgetRects()));
            allocSub.Add(("LayoutDefaults.Measured", () => BarrkUI.Layout.LayoutDefaults.Measured(HudWidgets.ClockId, 140f, 70f)));
            allocSub.Add(("GiltFrameTheme.DrawInset", () => SharedUI.GiltFrameTheme.DrawInset(cr)));
            allocSub.Add(("the clock's time reads", () => { long a = DateTime.UtcNow.Ticks; float b = EnvMan.instance.GetDayFraction(); int c = EnvMan.instance.GetDay(); string d = VosText.Language; }));
            allocSub.Add(("ShadowOf, the kept path (slot 0 as it stands)", () =>
            {
                var s = HudWidgets._shadowSlots[0];
                if (s != null && s.Texture != null) HudWidgets.ShadowOf(0, s.Text, s.Style, new Rect(0f, 0f, s.LineW - 2, s.LineH - 2));
            }));
            allocSub.Add(("GUI.Label(GUIContent) Unity's default skin label", () => GUI.Label(cr, gc, GUI.skin.label)));
            allocSub.Add(("prompt: ShippedLayoutPrompt.DrawPrompt", () => ShippedLayoutPrompt.DrawPrompt()));
            allocSub.Add(("prompt: FejdStartup.instance == null", () => { bool b = FejdStartup.instance == null; }));
            allocSub.Add(("prompt: its skip set cleared", () => ShippedLayoutPrompt._skipThisVisit.Clear()));
            allocSub.Add(("prompt: its window closed", () => ShippedLayoutPrompt.Window.Close()));
            var plus = new GUIContent("+");
            allocSub.Add(("GUI.Button(string) gilt style", () => GUI.Button(cr, "+", SharedUI.GiltFrameTheme.Button)));
            allocSub.Add(("GUI.Button(GUIContent) gilt style", () => GUI.Button(cr, plus, SharedUI.GiltFrameTheme.Button)));
            var buttonOff = new GUIStyle(SharedUI.GiltFrameTheme.Button) { richText = false };
            allocSub.Add(("GUI.Button(GUIContent) gilt style, rich text off", () => GUI.Button(cr, plus, buttonOff)));

            // the layout pass's steps, from the coroutine (INFO, not part of AL1)
            var updateSub = new List<(string, Action)>
            {
                ("layout: EnsureDiscovered", () => BarrkUI.Layout.LayoutEngine.EnsureDiscovered()),
                ("layout: ShippedLayout.ApplyDeferred", () => BarrkUI.Layout.ShippedLayout.ApplyDeferred()),
                ("layout: Capture, every entry", () => { var es = BarrkUI.Layout.LayoutEngine._entries; for (int i = 0; i < es.Count; i++) BarrkUI.Layout.LayoutEngine.Capture(es[i]); }),
                ("layout: LayoutUpright.BeginFrame", () => BarrkUI.Layout.LayoutUpright.BeginFrame()),
                ("layout: ApplyOne, every entry", () => { var es = BarrkUI.Layout.LayoutEngine._entries; for (int i = 0; i < es.Count; i++) BarrkUI.Layout.LayoutEngine.ApplyOne(es[i]); }),
                ("layout: LayoutReflow.ApplyAll", () => BarrkUI.Layout.LayoutReflow.ApplyAll()),
            };
            var updateSubRows = new Dictionary<string, double>();

            var rows = new Dictionary<string, double>();
            for (int round = 0; round < 2; round++)
            {
                foreach (var (name, call) in update) { rows[name] = MeasureCalls(() => Safe(call)); yield return null; }
                foreach (var (name, call) in updateSub) { updateSubRows[name] = MeasureCalls(() => Safe(call)); yield return null; }
                allocGuiResult.Clear(); allocSubResult.Clear(); allocGuiWanted = true;
                float until = Time.realtimeSinceStartup + 3f;
                while (allocGuiWanted && Time.realtimeSinceStartup < until) yield return null;
                foreach (var kv in allocGuiResult) rows[kv.Key] = kv.Value;
                yield return Sec(0.5f);
            }

            // What Unity's IMGUI costs inside each entry point, subtracted (the owner, 2026-12-14, "Accept Unity's cost", relayed by the
            // lead): each line drawn costs a GUI.Label, each zoom button a GUI.Button, both measured above in this same run.
            double labelCost = allocSubResult.TryGetValue("GUI.Label(GUIContent) the widgets' key style", out double lc) && !double.IsNaN(lc) ? lc : 0;
            double buttonCost = allocSubResult.TryGetValue("GUI.Button(GUIContent) gilt style", out double bc) && !double.IsNaN(bc) ? bc : 0;
            var unity = new Dictionary<string, double>();
            foreach (var kv in allocGuiLabels) if (kv.Value > 0) unity[kv.Key] = kv.Value * labelCost;
            if (rows.ContainsKey("MinimapControls.OnGUI")) unity["MinimapControls.OnGUI"] = 2 * buttonCost;
            const double Noise = 4.0;   // bytes a call: what the long loops read with nothing to find (the layout pass, 2.9-3.7)
            double Own(KeyValuePair<string, double> kv) => double.IsNaN(kv.Value) ? double.NaN : Math.Max(0, kv.Value - (unity.TryGetValue(kv.Key, out double u) ? u : 0));
            string Line(KeyValuePair<string, double> kv) =>
                double.IsNaN(kv.Value) ? $"{kv.Key} not measured (a collection in every try)"
                : string.Format(IC, "{0} {1:0.0}{2}", kv.Key, kv.Value,
                    unity.TryGetValue(kv.Key, out double u) ? string.Format(IC, " (Unity's IMGUI {0:0.0}{1}: VikingOS's own {2:0.0})", u,
                        allocGuiLabels.TryGetValue(kv.Key, out int n) && n > 0 ? $", {n} line(s)" : ", 2 buttons", Own(kv)) : "");
            var allocating = rows.Where(kv => double.IsNaN(kv.Value) || kv.Value >= 1.0).OrderByDescending(kv => double.IsNaN(kv.Value) ? 1e9 : kv.Value).ToList();
            var clean = rows.Where(kv => !double.IsNaN(kv.Value) && kv.Value < 1.0).Select(kv => kv.Key).ToList();
            Result("INFO", $"AL bytes a call, the inventory shut ({AllocCalls} calls each, the highest of {AllocRepeats} repeats, the second round)",
                allocating.Count == 0 ? "every entry point under 1 byte a call" : string.Join("; ", allocating.Select(Line)));
            Result("INFO", "AL the pieces a widget is made of, bytes a call (not part of AL1)",
                string.Join("; ", allocSubResult.Concat(updateSubRows).OrderByDescending(kv => double.IsNaN(kv.Value) ? 1e9 : kv.Value).Select(kv => double.IsNaN(kv.Value) ? kv.Key + " not measured" : string.Format(IC, "{0} {1:0.0}", kv.Key, kv.Value))));
            Result("INFO", "AL entry points under 1 byte a call", clean.Count + " of " + rows.Count + ": " + string.Join(", ", clean));
            var own = rows.Where(kv => double.IsNaN(kv.Value) || Own(kv) >= Noise).ToList();
            Check(rows.Count >= 30 && labelCost > 0 && own.Count == 0,
                "AL1 VikingOS's own per-frame code allocates nothing with the inventory shut, beyond what Unity's IMGUI costs for each line and button it draws",
                string.Format(IC, "{0} of {1} entry points over {2:0} bytes a call of their own{3}; Unity's IMGUI measured at {4:0.0} bytes a line, {5:0.0} a button",
                    own.Count, rows.Count, Noise, own.Count > 0 ? ": " + string.Join("; ", own.Select(Line)) : "", labelCost, buttonCost));
        }
    }
}
