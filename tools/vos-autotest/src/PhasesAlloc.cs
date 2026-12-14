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
        const int AllocCalls = 1000;

        static readonly List<(string Name, Action Call)> allocGui = new List<(string, Action)>();
        static readonly Dictionary<string, double> allocGuiResult = new Dictionary<string, double>();
        static bool allocGuiWanted;

        // From the driver's one OnGUI (PhasesTips.cs).
        void AllocOnGUI()
        {
            if (!allocGuiWanted || Event.current.type != EventType.Repaint) return;
            allocGuiWanted = false;
            foreach (var (name, call) in allocGui) allocGuiResult[name] = MeasureCalls(() => Safe(call));
        }

        static double MeasureCalls(Action call)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                int gc = GC.CollectionCount(0);
                long a = GC.GetTotalMemory(false);
                for (int i = 0; i < AllocCalls; i++) call();
                long b = GC.GetTotalMemory(false);
                if (GC.CollectionCount(0) == gc) return (double)(b - a) / AllocCalls;
            }
            return double.NaN;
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
            allocGui.Add(("HudWidgets.DrawClock", () => HudWidgets.DrawClock()));
            allocGui.Add(("HudWidgets.DrawWeight", () => HudWidgets.DrawWeight()));
            allocGui.Add(("HudWidgets.DrawCompass", () => HudWidgets.DrawCompass()));
            allocGui.Add(("HudWidgets.Draw (all of it)", () => HudWidgets.Draw()));
            allocGui.Add(("QuickBar.OnGUI", () => BarrkUI.HallOfArms.QuickBar.OnGUI()));
            allocGui.Add(("MinimapControls.OnGUI", () => BarrkUI.Skin.MinimapControls.OnGUI()));
            allocGui.Add(("ChatOverhaulWindow.Draw", () => { if (BarrkUI.ChatOverhaul.ChatFeatures.Enabled) BarrkUI.ChatOverhaul.ChatOverhaulWindow.Draw(); }));
            allocGui.Add(("TradeWindow.Draw", () => BarrkUI.Trading.TradeWindow.Draw()));
            allocGui.Add(("NearbyWindow.Draw", () => BarrkUI.Chests.NearbyWindow.Draw()));
            allocGui.Add(("LayoutEditor.Draw", () => BarrkUI.Layout.LayoutEditor.Draw()));
            allocGui.Add(("ShippedLayoutPrompt.Draw", () => ShippedLayoutPrompt.Draw()));

            var rows = new Dictionary<string, double>();
            for (int round = 0; round < 2; round++)
            {
                foreach (var (name, call) in update) { rows[name] = MeasureCalls(() => Safe(call)); yield return null; }
                allocGuiResult.Clear(); allocGuiWanted = true;
                float until = Time.realtimeSinceStartup + 3f;
                while (allocGuiWanted && Time.realtimeSinceStartup < until) yield return null;
                foreach (var kv in allocGuiResult) rows[kv.Key] = kv.Value;
                yield return Sec(0.5f);
            }

            var guarded = new HashSet<string> { "HallOfArmsPanel.LateUpdate", "LayoutEngine.LateUpdate", "GifMedia.Pump", "ChatRelay.Pump", "QuestApiReader.Tick" };
            string Line(KeyValuePair<string, double> kv) =>
                double.IsNaN(kv.Value) ? $"{kv.Key} not measured (a collection in every try)"
                : string.Format(IC, "{0} {1:0.0}{2}", kv.Key, kv.Value, guarded.Contains(kv.Key) ? " (may be guarded: low)" : "");
            var allocating = rows.Where(kv => double.IsNaN(kv.Value) || kv.Value >= 1.0).OrderByDescending(kv => double.IsNaN(kv.Value) ? 1e9 : kv.Value).ToList();
            var clean = rows.Where(kv => !double.IsNaN(kv.Value) && kv.Value < 1.0).Select(kv => kv.Key).ToList();
            Result("INFO", $"AL bytes a call, the inventory shut ({AllocCalls} calls each, the second round)",
                allocating.Count == 0 ? "every entry point under 1 byte a call" : string.Join("; ", allocating.Select(Line)));
            Result("INFO", "AL entry points under 1 byte a call", clean.Count + " of " + rows.Count + ": " + string.Join(", ", clean));
            int over = allocating.Count;
            Check(rows.Count >= 30 && over == 0, "AL1 no VikingOS per-frame entry point allocates with the inventory shut (under 1 byte a call)",
                $"{over} of {rows.Count} allocate{(over > 0 ? ": " + string.Join("; ", allocating.Take(8).Select(Line)) : "")}");
        }
    }
}
