// VOSAutoTest, phase I: the hitch when the inventory opens and closes (0.13.0). It opens and closes the inventory twenty times and records
// every frame: its length (Time.unscaledDeltaTime), its time, the event that preceded it, and whether a garbage collection ran in it
// (GC.CollectionCount for generations 0 and 2, read each frame). Reported: the median frame, the worst frame, the worst within one second
// after an opening and within one second after a closing (each event's window is the call and the second after it; the next event comes
// HitchHold later, so the windows never overlap), the worst frame outside both, and the collections during the cycles. VikingOS's own share
// of its worst frame comes from FrameProfiler (BarrkUI/FrameProfiler.cs), and the Hall of Arms panel's rebuild counters
// (HallOfArmsPanel.Retires / Redocks) are checked: the 0.13.0 fix promises 0 rebuilds across 20 openings at an unchanged spot.
//
// LOGGING. VikingOS's debug logging stays as the run found it (off in the rig), so before and after numbers come from runs at the same
// logging level. VOS_HITCH_TRACE=1 turns it on for the cycles, for a diagnosis run (its Trace lines cost time of their own).
//
// THE BASELINE (the game without VikingOS) is not here: this driver cannot load without VikingOS. It is tools/vos-hitch-baseline
// (run-autotest.ps1 -Baseline), which runs the same cycles and writes hitch-baseline.tsv.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        const int HitchCycles = 20;
        const float HitchHold = 1.2f;     // seconds each state is held: longer than the one-second window that follows each event
        const float HitchWindow = 1f;     // "around" an event: from its call to one second after it

        sealed class FrameRow { public float Ms, At; public int Frame; public string Tag = ""; public bool Gc0, Gc2; }

        // Every opening of the inventory this session, by any phase (D3.7: phase I's "first opening" is the session's first only when
        // phase I runs first; in a full run earlier phases have opened it, and run 20261213-220942 measured a warm 11.45 ms that way).
        static int inventoryOpenings;
        static bool inventoryWasVisible;

        // The session's first opening, whichever phase opens the bag: the profiler is on from world entry (AutoTest.EnterWorld); for the
        // first few frames after the bag first shows, the highest of VikingOS's per-frame totals (FrameProfiler.LastMs: the last finished
        // frame, so the opening frame lands within two frames) is kept, with the profiler's worst breakdown since world entry.
        static bool coldArmed, coldDone;
        static int coldFramesLeft, coldFrame;
        static double coldMax, coldWorst;
        static string coldPhase = "", coldBreakdown = "";
        void Update()
        {
            bool v = InventoryGui.IsVisible();
            if (v && !inventoryWasVisible)
            {
                if (inventoryOpenings == 0 && coldArmed) { coldFramesLeft = 6; coldFrame = Time.frameCount; coldPhase = phase; coldMax = 0; }
                inventoryOpenings++;
            }
            inventoryWasVisible = v;
            if (coldFramesLeft > 0)
            {
                coldMax = Math.Max(coldMax, BarrkUI.FrameProfiler.LastMs);
                if (--coldFramesLeft == 0) { coldDone = true; coldWorst = BarrkUI.FrameProfiler.WorstMs; coldBreakdown = BarrkUI.FrameProfiler.WorstBreakdown; }
            }
        }
        static readonly List<FrameRow> frames = new List<FrameRow>();
        static bool recordingFrames;
        static string nextTag = "";

        IEnumerator RecordFrames()
        {
            int g0 = GC.CollectionCount(0), g2 = GC.CollectionCount(2);
            while (recordingFrames)
            {
                yield return null;
                int n0 = GC.CollectionCount(0), n2 = GC.CollectionCount(2);
                frames.Add(new FrameRow { Ms = Time.unscaledDeltaTime * 1000f, At = Time.realtimeSinceStartup, Frame = Time.frameCount - 1, Tag = nextTag, Gc0 = n0 != g0, Gc2 = n2 != g2 });
                g0 = n0; g2 = n2;
                nextTag = "";
            }
        }

        IEnumerator PhaseI()
        {
            if (InventoryGui.instance == null || Player.m_localPlayer == null) { Result("FAIL", "inventory present", "no InventoryGui or player"); yield break; }

            bool trace = Environment.GetEnvironmentVariable("VOS_HITCH_TRACE") == "1";
            VosProfilerStart(trace);
            int retires0 = PanelRetires();
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            yield return Sec(2f);

            // One opening first, not counted: the panel may be built or placed for the first time on it (a fresh profile, a new spot).
            int openingsBefore = inventoryOpenings;
            var figure = BarrkUI.HallOfArms.HallOfArmsPanel._camera;
            int texBefore = figure.TexturesMade, rendersBefore = figure.Renders;
            string sizeBefore = figure.TextureSize;
            InventoryGui.instance.Show(null);
            yield return Sec(HitchHold);
            InventoryGui.instance.Hide();
            yield return Sec(HitchHold);
            int retiresStart = PanelRetires(), redocksStart = PanelRedocks();
            // The first opening after world entry, on its own line (the lead's ask, 2026-12-13): VikingOS's worst frame from the profiler's
            // start to here, and what it allocated; then the profiler starts again, so the cycles' line is the cycles' alone.
            Result("INFO", "the first opening after world entry (not counted in the cycles): VikingOS's share",
                VosShare() + "; allocated: " + BarrkUI.FrameProfiler.AllocBreakdown);
            Result("INFO", "that opening was the session's first",
                (openingsBefore == 0 ? "yes" : $"NO: {openingsBefore} earlier opening(s) this session, so it was measured warm")
                + $"; the figure's texture: {sizeBefore} before, {figure.TextureSize} after, {figure.TexturesMade - texBefore} made at the opening ({texBefore} before it, the prewarm's); renders {rendersBefore} before, {figure.Renders - rendersBefore} at the opening; bytes counted {BarrkUI.FrameProfiler.ByteSource ?? "not yet"}");
            Check(coldDone && coldMax > 0 && coldMax < 16.0, "D3.7 the session's first opening, whichever phase opened the bag: VikingOS's share under 16 ms",
                coldDone ? string.Format(IC, "{0:0.00} ms (frame {1}, opened in phase {2}); the profiler's worst VikingOS frame since world entry {3:0.00} ms: {4}",
                    coldMax, coldFrame, coldPhase, coldWorst, coldBreakdown) : "not measured: the bag was not opened after world entry with the profiler on");
            Result("INFO", "the figure's first renders, in order", figure.FirstRenders.Count > 0 ? string.Join("; ", figure.FirstRenders) : "none");
            BarrkUI.FrameProfiler.Reset();

            frames.Clear();
            recordingFrames = true;
            StartCoroutine(RecordFrames());
            yield return Sec(1f);   // a quiet second first: the floor the cycles are compared with
            int gc0Before = GC.CollectionCount(0), gc2Before = GC.CollectionCount(2);

            int opened = 0, closed = 0;
            for (int i = 0; i < HitchCycles; i++)
            {
                nextTag = "open" + i;
                InventoryGui.instance.Show(null);
                yield return Sec(HitchHold);
                if (InventoryGui.IsVisible()) opened++;

                nextTag = "close" + i;
                InventoryGui.instance.Hide();
                yield return Sec(HitchHold);
                if (!InventoryGui.IsVisible()) closed++;
            }
            int gc0 = GC.CollectionCount(0) - gc0Before, gc2 = GC.CollectionCount(2) - gc2Before;
            recordingFrames = false;
            yield return null;

            Check(opened == HitchCycles && closed == HitchCycles, $"the inventory opened and closed {HitchCycles} times", $"opened {opened}, closed {closed} of {HitchCycles}");

            int retires = PanelRetires() - retiresStart, redocks = PanelRedocks() - redocksStart;
            Check(retires == 0 && redocks == 0, $"the gear panel is not rebuilt on any of {HitchCycles} openings at an unchanged spot",
                $"{retires} retired, {redocks} redocked in the {HitchCycles} cycles ({PanelRetires() - retires0} retired since the phase began, the uncounted first opening included)");

            // Each frame belongs to the last event before it while it is within HitchWindow seconds of that event's call.
            string evt = null; float evtAt = -1f;
            var openW = new List<FrameRow>(); var closeW = new List<FrameRow>(); var outside = new List<FrameRow>();
            foreach (FrameRow f in frames)
            {
                if (f.Tag != "") { evt = f.Tag; evtAt = f.At - f.Ms / 1000f; }
                bool inWindow = evt != null && f.At - evtAt <= HitchWindow;
                if (inWindow && evt.StartsWith("open")) openW.Add(f);
                else if (inWindow && evt.StartsWith("close")) closeW.Add(f);
                else outside.Add(f);
            }
            float Worst(List<FrameRow> l) => l.Count == 0 ? 0f : l.Max(x => x.Ms);
            List<float> sorted = frames.Select(x => x.Ms).OrderBy(x => x).ToList();
            float median = sorted.Count > 0 ? sorted[sorted.Count / 2] : 0f;
            float worst = sorted.Count > 0 ? sorted[sorted.Count - 1] : 0f;
            string top5 = string.Join("; ", frames.Select((x, i) => new { x, i }).OrderByDescending(p => p.x.Ms).Take(5)
                .Select(p => string.Format(IC, "#{0} (frame {3}, {4}) {1:0.0} ms{2}", p.i, p.x.Ms, p.x.Gc2 ? " GC2" : p.x.Gc0 ? " GC0" : "", p.x.Frame, EventOf(p.i))));

            string summary = string.Format(IC,
                "with VikingOS (logging {0}): {1} frames, median {2:0.0} ms, worst {3:0.0} ms; worst within {4:0.#} s after an opening {5:0.0} ms, after a closing {6:0.0} ms, outside both {7:0.0} ms; GC during the cycles: {8} gen-0, {9} gen-2; worst five: {10}",
                trace ? "TRACE" : "as found", frames.Count, median, worst, HitchWindow, Worst(openW), Worst(closeW), Worst(outside), gc0, gc2, top5);
            Result("INFO", "hitch measurement over " + HitchCycles + " open/close cycles", summary);
            Result("INFO", "VikingOS's own share of its worst frame (FrameProfiler)", VosShare());
            Result("INFO", "what VikingOS allocated during the cycles, by section (the collector's cause)", BarrkUI.FrameProfiler.AllocBreakdown);

            double perShut = BarrkUI.FrameProfiler.ShutFrames > 0 ? (double)BarrkUI.FrameProfiler.ShutBytes / BarrkUI.FrameProfiler.ShutFrames : 0;
            double perOpen = BarrkUI.FrameProfiler.OpenFrames > 0 ? (double)BarrkUI.FrameProfiler.OpenBytes / BarrkUI.FrameProfiler.OpenFrames : 0;
            Result("INFO", "what VikingOS allocates per frame during the cycles, the inventory shut and open",
                string.Format(IC, "shut {0:0} bytes a frame over {1} frames; open {2:0} bytes a frame over {3} frames; collections during the cycles {4} (gen-0) / {5} (gen-2). " +
                    "Targets reported against, not tuned to: the baseline run's collections, and VikingOS's share of the first opening under 16 ms. " +
                    "The rig's managed heap is small: how long one collection pauses on a large (heavily modded) heap is NOT ASSESSED here.",
                    perShut, BarrkUI.FrameProfiler.ShutFrames, perOpen, BarrkUI.FrameProfiler.OpenFrames, gc0, gc2));

            try
            {
                var rows = new List<string> { "frame\tms\tt\tevent\tgc0\tgc2\tunityframe" };
                for (int i = 0; i < frames.Count; i++)
                    rows.Add(string.Format(IC, "{0}\t{1:0.00}\t{2:0.000}\t{3}\t{4}\t{5}\t{6}", i, frames[i].Ms, frames[i].At, frames[i].Tag, frames[i].Gc0 ? 1 : 0, frames[i].Gc2 ? 1 : 0, frames[i].Frame));
                rows.Add("# " + summary);
                rows.Add("# " + VosShare());
                File.WriteAllLines(Path.Combine(Out, "hitch.tsv"), rows);
            }
            catch (Exception e) { Log("hitch.tsv not written: " + e.Message); }

            VosProfilerStop();

            // The figure (0.13.0): rendered at most every other frame with the inventory open and idle, and a gear change drawn on its
            // own frame. After the cycles, so it cannot move their figures.
            yield return DollChecks();
        }

        // "after open7, 0.31 s" for a frame index: the last event before it and how long after it the frame ended.
        static string EventOf(int i)
        {
            for (int j = i; j >= 0; j--)
                if (frames[j].Tag != "") return string.Format(IC, "after {0}, {1:0.00} s", frames[j].Tag, frames[i].At - (frames[j].At - frames[j].Ms / 1000f));
            return "before the first event";
        }

        IEnumerator DollChecks()
        {
            Player p = Player.m_localPlayer;
            InventoryGui.instance.Show(null);
            yield return Sec(1.0f);
            if (BarrkUI.HallOfArms.HallOfArmsPanel._preview == null)
            {
                Result("SKIP", "the figure is rendered at most every other frame while the inventory is open", "NOT ASSESSED: this arrangement has no figure");
                InventoryGui.instance.Hide();
                yield break;
            }
            int r0 = BarrkUI.HallOfArms.HallOfArmsPanel.DollRenders, f0 = Time.frameCount;
            yield return Sec(2.0f);
            int renders = BarrkUI.HallOfArms.HallOfArmsPanel.DollRenders - r0, frames = Time.frameCount - f0;
            Check(frames > 0 && renders * 2 <= frames + 2 && renders * 3 >= frames, "the figure is rendered at most every other frame while the inventory is open and idle (and still alive)",
                $"{renders} render(s) in {frames} frames over 2 s ({renders / 2f:0} a second)");

            ItemDrop.ItemData helm = null;
            bool equipped = false;
            try
            {
                helm = Make("HelmetLeather", 1);
                if (helm != null && p.GetInventory().AddItem(helm)) equipped = p.EquipItem(helm, true);
            }
            catch (Exception e) { Log("equipping a helmet for the figure check failed: " + e.Message); }
            int c0 = Time.frameCount;
            for (int k = 0; k < 4; k++) yield return null;
            int changeAt = BarrkUI.HallOfArms.HallOfArmsPanel.DollLastChangeFrame;
            bool atOnce = BarrkUI.HallOfArms.HallOfArmsPanel.DollChangeDrawnAtOnce;
            if (!equipped) Result("SKIP", "a gear change is drawn on the figure on its own frame", "NOT ASSESSED: the test helmet could not be equipped");
            else Check(changeAt >= c0 && atOnce, "a gear change is drawn on the figure on its own frame",
                $"change seen on frame {changeAt} (equipped on {c0}), drawn at once {atOnce}");
            try { if (helm != null) { p.UnequipItem(helm, false); p.GetInventory().RemoveItem(helm); } } catch { }
            InventoryGui.instance.Hide();
            yield return Sec(0.5f);
        }

        static bool debugWas;
        static void VosProfilerStart(bool trace)
        {
            BarrkUI.FrameProfiler.ForceOn = true;
            BarrkUI.FrameProfiler.Reset();
            debugWas = BarrkUI.Configuration.ConfigManager.debugLogging.Value;
            if (trace) BarrkUI.Configuration.ConfigManager.debugLogging.Value = true;
        }

        static void VosProfilerStop()
        {
            BarrkUI.Configuration.ConfigManager.debugLogging.Value = debugWas;
            BarrkUI.FrameProfiler.ForceOn = false;
        }

        static int PanelRetires() => BarrkUI.HallOfArms.HallOfArmsPanel.Retires;
        static int PanelRedocks() => BarrkUI.HallOfArms.HallOfArmsPanel.Redocks;

        static string VosShare() => string.Format(IC, "VikingOS's worst frame {0:0.00} ms (frame {1}); {2} of {3} frames over 8 ms; breakdown: {4}",
            BarrkUI.FrameProfiler.WorstMs, BarrkUI.FrameProfiler.WorstFrame, BarrkUI.FrameProfiler.SlowFrames, BarrkUI.FrameProfiler.FramesSeen,
            BarrkUI.FrameProfiler.WorstBreakdown);
    }
}
