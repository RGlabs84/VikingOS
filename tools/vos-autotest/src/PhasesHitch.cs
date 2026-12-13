// VOSAutoTest, phase I: the hitch when the inventory opens and closes (0.13.0). A MEASUREMENT, not a fix: it opens and closes the
// inventory twenty times and records every frame's length (Time.unscaledDeltaTime), the worst frame overall, around each opening and
// around each closing, and, with VikingOS loaded, VikingOS's own share of the worst frame from FrameProfiler (BarrkUI/FrameProfiler.cs).
//
// THE BASELINE. run-autotest.ps1 -Baseline installs the driver WITHOUT VikingOS and sets VOS_HITCH_BASELINE=1: Awake starts BaselineMain,
// which enters the same world and runs the same twenty cycles. Nothing on that path touches a VikingOS type (the profiler is read in
// VosShare, a method the baseline never calls, so the JIT never asks for VikingOS.dll). The two runs' hitch.tsv files compare directly:
// if the hitch is as large without VikingOS, it is not VikingOS's (said plainly in the report).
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
        static bool Baseline => Environment.GetEnvironmentVariable("VOS_HITCH_BASELINE") == "1";

        const int HitchCycles = 20;
        const float HitchHold = 0.8f;      // seconds each state is held: long enough for the panel to settle, short enough to stay a test
        const int HitchWindowFrames = 6;   // frames after a Show/Hide call that count as "around" it

        static readonly List<float> frameMs = new List<float>();
        static readonly List<string> frameTags = new List<string>();
        static bool recordingFrames;
        static string nextTag = "";

        IEnumerator RecordFrames()
        {
            while (recordingFrames)
            {
                yield return null;
                frameMs.Add(Time.unscaledDeltaTime * 1000f);
                frameTags.Add(nextTag);
                nextTag = "";
            }
        }

        IEnumerator PhaseI()
        {
            if (InventoryGui.instance == null || Player.m_localPlayer == null) { Result("FAIL", "inventory present", "no InventoryGui or player"); yield break; }

            if (!Baseline) VosProfilerStart();
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            yield return Sec(2f);

            frameMs.Clear(); frameTags.Clear();
            recordingFrames = true;
            StartCoroutine(RecordFrames());
            yield return Sec(1f);   // a quiet second first: the floor the cycles are compared with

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
            recordingFrames = false;
            yield return null;

            Check(opened == HitchCycles && closed == HitchCycles, $"the inventory opened and closed {HitchCycles} times", $"opened {opened}, closed {closed} of {HitchCycles}");

            // Frames within HitchWindowFrames after each tag belong to that event.
            var around = new Dictionary<string, float>();
            string current = null; int left = 0;
            for (int i = 0; i < frameMs.Count; i++)
            {
                if (frameTags[i] != "") { current = frameTags[i]; left = HitchWindowFrames; }
                if (left-- > 0 && current != null) around[current] = Math.Max(around.TryGetValue(current, out float v) ? v : 0f, frameMs[i]);
            }

            List<float> sorted = frameMs.OrderBy(x => x).ToList();
            float median = sorted.Count > 0 ? sorted[sorted.Count / 2] : 0f;
            float worst = sorted.Count > 0 ? sorted[sorted.Count - 1] : 0f;
            float worstOpen = around.Where(k => k.Key.StartsWith("open")).Select(k => k.Value).DefaultIfEmpty(0f).Max();
            float worstClose = around.Where(k => k.Key.StartsWith("close")).Select(k => k.Value).DefaultIfEmpty(0f).Max();
            float worstOpenLater = around.Where(k => k.Key.StartsWith("open") && k.Key != "open0").Select(k => k.Value).DefaultIfEmpty(0f).Max();
            float firstOpen = around.TryGetValue("open0", out float f0) ? f0 : 0f;

            string who = Baseline ? "WITHOUT VikingOS (baseline)" : "with VikingOS";
            string summary = string.Format(IC, "{0}: {1} frames, median {2:0.0} ms, worst {3:0.0} ms; worst around an opening {4:0.0} ms (first {5:0.0}, later {6:0.0}); worst around a closing {7:0.0} ms",
                who, frameMs.Count, median, worst, worstOpen, firstOpen, worstOpenLater, worstClose);
            Result("INFO", "hitch measurement over " + HitchCycles + " open/close cycles", summary);

            try
            {
                var rows = new List<string> { "frame\tms\tevent" };
                for (int i = 0; i < frameMs.Count; i++) rows.Add(string.Format(IC, "{0}\t{1:0.00}\t{2}", i, frameMs[i], frameTags[i]));
                rows.Add("# " + summary);
                if (!Baseline) rows.Add("# " + VosShare());
                File.WriteAllLines(Path.Combine(Out, Baseline ? "hitch-baseline.tsv" : "hitch.tsv"), rows);
            }
            catch (Exception e) { Log("hitch.tsv not written: " + e.Message); }

            if (!Baseline) { Result("INFO", "VikingOS's own share of its worst frame (FrameProfiler)", VosShare()); VosProfilerStop(); }
        }

        // The only VikingOS-touching methods of this phase: kept apart so the baseline never JIT-compiles them.
        static bool debugWas;
        static void VosProfilerStart()
        {
            BarrkUI.FrameProfiler.ForceOn = true;
            BarrkUI.FrameProfiler.Reset();
            // Debug logging for the cycles: VikingOS's Trace lines (a slow frame with its breakdown, the Hall of Arms panel retired or
            // redocked, each with its frame number) land in LogOutput.log beside hitch.tsv's frames.
            debugWas = BarrkUI.Configuration.ConfigManager.debugLogging.Value;
            BarrkUI.Configuration.ConfigManager.debugLogging.Value = true;
        }

        static void VosProfilerStop() => BarrkUI.Configuration.ConfigManager.debugLogging.Value = debugWas;

        static string VosShare() => string.Format(IC, "VikingOS's worst frame {0:0.00} ms (frame {1}); {2} of {3} frames over 8 ms; breakdown: {4}",
            BarrkUI.FrameProfiler.WorstMs, BarrkUI.FrameProfiler.WorstFrame, BarrkUI.FrameProfiler.SlowFrames, BarrkUI.FrameProfiler.FramesSeen,
            BarrkUI.FrameProfiler.WorstBreakdown);

        // ------------------------------------------------------------------------------------------ the baseline run (no VikingOS)
        IEnumerator BaselineMain()
        {
            Log($"VOSAutoTest BASELINE (no VikingOS): results in {Out}");
            yield return WaitFor(() => FejdStartup.instance != null, 300f);
            if (!waitOk) { Result("FAIL", "main menu", "FejdStartup never appeared within 300 s"); yield return Quit(); yield break; }
            StartCoroutine(Mute());
            yield return new WaitForSecondsRealtime(4f);

            string savePath = Utils.GetSaveDataPath(FileHelpers.FileSource.Local);
            if (saveRefusal == null && !string.IsNullOrEmpty(saveDir) && !Path.GetFullPath(savePath).StartsWith(Path.GetFullPath(saveDir), StringComparison.OrdinalIgnoreCase))
                saveRefusal = $"the save path is {savePath}, not the run's {saveDir}";
            if (saveRefusal != null) { phase = "safety"; Result("FAIL", "saves redirected to the run folder", saveRefusal + ": nothing run"); yield return Quit("safety refusal"); yield break; }

            phase = "A";
            Check(!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("wubarrk.VikingOS"), "VikingOS is NOT loaded (baseline)",
                string.Join(", ", BepInEx.Bootstrap.Chainloader.PluginInfos.Keys));
            yield return RunPhase("W", "into a single-player world", EnterWorld);
            if (inWorld && Player.m_localPlayer != null)
                yield return RunPhase("I", "the inventory opened and closed twenty times, every frame timed (baseline)", PhaseI);
            else { phase = "I"; Result("SKIP", "the baseline cycles", "not in a world (phase W failed)"); }
            phase = "end";
            ReportErrors(0, "log over the whole run");
            yield return Quit();
        }
    }
}
