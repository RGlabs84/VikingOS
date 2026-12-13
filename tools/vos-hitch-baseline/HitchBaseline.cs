// VOSHitchBaseline: the inventory hitch's BASELINE run, the real Valheim client with NO VikingOS (run-autotest.ps1 -Baseline).
// Enters the same world with the same character as the VikingOS driver (tools/vos-autotest: character "vosautotest", world
// "VOSAutoTest", seed "VOSTest01", saves under VOS_AUTOTEST_SAVEDIR) and runs the same twenty inventory open/close cycles as its phase I
// (PhasesHitch.cs), writing hitch-baseline.tsv and the same results.tsv / results.txt / done.txt the rig reads.
// The world entry and the cycle are copied from that driver (AutoTest.EnterWorld, PhaseI), not shared: this assembly must not
// reference VikingOS at all.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace VOSHitchBaseline
{
    [BepInPlugin("wubarrk.voshitchbaseline", "VOS Hitch Baseline", "0.1.0")]
    public class HitchBaseline : BaseUnityPlugin
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        const string WorldName = "VOSAutoTest", WorldSeed = "VOSTest01", CharacterFile = "vosautotest";
        const int Cycles = 20;
        const float Hold = 1.2f;      // as the driver's phase I (PhasesHitch.cs): longer than the one-second window after each event
        const float Window = 1f;      // "around" an event: from its call to one second after it

        static string Out, saveDir;
        static readonly List<string> results = new List<string>();
        static int pass, fail;
        static string phase = "-";
        static bool waitOk, done;
        static readonly List<float> frameMs = new List<float>();
        static readonly List<float> frameAt = new List<float>();
        static readonly List<bool> frameGc0 = new List<bool>(), frameGc2 = new List<bool>();
        static readonly List<string> frameTags = new List<string>();
        static bool recording;
        static string nextTag = "";

        void Awake()
        {
            Out = Environment.GetEnvironmentVariable("VOS_AUTOTEST_OUT");
            if (string.IsNullOrEmpty(Out)) { Logger.LogInfo("VOSHitchBaseline is inert: VOS_AUTOTEST_OUT is not set."); return; }
            Directory.CreateDirectory(Out);
            saveDir = Environment.GetEnvironmentVariable("VOS_AUTOTEST_SAVEDIR");
            if (!string.IsNullOrEmpty(saveDir)) { Directory.CreateDirectory(saveDir); Utils.SetSaveDataPath(saveDir); }
            float timeout = float.TryParse(Environment.GetEnvironmentVariable("VOS_AUTOTEST_TIMEOUT") ?? "", NumberStyles.Float, IC, out float t) && t > 60f ? t : 1200f;
            new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(TimeSpan.FromSeconds(timeout + 120f));
                try { File.AppendAllText(Path.Combine(Out, "driver.log"), "backstop: the game did not quit in time; killing it\n"); } catch { }
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }) { IsBackground = true }.Start();
            StartCoroutine(Main());
        }

        void Log(string s) { Logger.LogInfo(s); try { File.AppendAllText(Path.Combine(Out, "driver.log"), $"[{Time.realtimeSinceStartup,7:0.0}] {s}\n"); } catch { } }

        void Result(string verdict, string name, string detail)
        {
            if (verdict == "PASS") pass++; else if (verdict == "FAIL") fail++;
            string line = $"{verdict}\t{phase}\t{name}\t{(detail ?? "").Replace("\n", " | ").Replace("\t", " ")}";
            results.Add(line);
            Log("RESULT " + line);
            try
            {
                File.WriteAllText(Path.Combine(Out, "results.tsv"), "verdict\tphase\tcheck\tdetail\n" + string.Join("\n", results) + "\n");
                File.WriteAllText(Path.Combine(Out, "results.txt"), $"VOSHitchBaseline: {pass} pass, {fail} fail (phase {phase})\n\n" +
                    string.Join("\n", results.Select(r => { var c = r.Split('\t'); return $"{c[0],-4}  {c[1]}  {c[2]}: {c[3]}"; })) + "\n");
            }
            catch { }
        }

        static IEnumerator WaitFor(Func<bool> cond, float timeout)
        {
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                bool ok = false;
                try { ok = cond(); } catch { }
                if (ok) { waitOk = true; yield break; }
                if (Time.realtimeSinceStartup - start > timeout) { waitOk = false; yield break; }
                yield return null;
            }
        }

        IEnumerator Main()
        {
            Log($"VOSHitchBaseline (no VikingOS): results in {Out}");
            yield return WaitFor(() => FejdStartup.instance != null, 300f);
            if (!waitOk) { Result("FAIL", "main menu", "FejdStartup never appeared within 300 s"); yield return Quit(); yield break; }
            StartCoroutine(Mute());
            yield return new WaitForSecondsRealtime(4f);

            phase = "A";
            string savePath = Utils.GetSaveDataPath(FileHelpers.FileSource.Local);
            if (string.IsNullOrEmpty(saveDir) || !Path.GetFullPath(savePath).StartsWith(Path.GetFullPath(saveDir), StringComparison.OrdinalIgnoreCase))
            { Result("FAIL", "saves redirected to the run folder", $"the save path is {savePath}: nothing run"); yield return Quit(); yield break; }
            Result(BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("wubarrk.VikingOS") ? "FAIL" : "PASS", "VikingOS is NOT loaded (baseline)",
                string.Join(", ", BepInEx.Bootstrap.Chainloader.PluginInfos.Keys));

            phase = "W";
            yield return EnterWorld();
            if (Player.m_localPlayer == null) { yield return Quit(); yield break; }

            phase = "I";
            yield return Measure();
            phase = "end";
            yield return Quit();
        }

        IEnumerator EnterWorld()
        {
            var profile = new PlayerProfile(CharacterFile, FileHelpers.FileSource.Local);
            if (!profile.Load()) { profile = new PlayerProfile(CharacterFile, FileHelpers.FileSource.Local); profile.SetName("Hallwarden"); }
            profile.m_firstSpawn = false;
            profile.Save();
            Game.SetProfile(profile.GetFilename(), profile.m_fileSource);
            SaveSystem.ClearWorldListCache(true);
            global::World world;
            if (SaveSystem.TryGetSaveByName(WorldName, SaveDataType.World, out var save) && !save.IsDeleted) world = global::World.LoadWorld(save);
            else
            {
                world = new global::World(WorldName, WorldSeed) { m_fileSource = FileHelpers.FileSource.Local };
                SaveSystem.SetSaveNumber(0u);
                world.SaveWorldFWLData(DateTime.Now);
            }
            FejdStartup.instance.m_world = world;
            ZNet.m_onlineBackend = OnlineBackendType.Steamworks;
            ZNet.SetServer(true, false, false, world.m_name, "", world);
            ZNet.ResetServerHost();
            FejdStartup.instance.LoadMainScene();
            yield return WaitFor(() => Game.instance != null, 300f);
            if (waitOk) Game.instance.m_firstSpawn = false;
            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => Player.m_localPlayer != null && ZoneSystem.instance != null && ZoneSystem.instance.IsActiveAreaLoaded() && !Player.m_localPlayer.IsTeleporting(), 900f);
            if (!waitOk) { Result("FAIL", "spawn", "no player in a loaded world within 900 s"); yield break; }
            Result("PASS", "spawn", $"player in the world after {Time.realtimeSinceStartup - t0:0} s");
            yield return new WaitForSecondsRealtime(8f);
            Player.m_localPlayer.SetGodMode(true);
            Player.m_localPlayer.SetGhostMode(true);
        }

        IEnumerator Record()
        {
            int g0 = GC.CollectionCount(0), g2 = GC.CollectionCount(2);
            while (recording)
            {
                yield return null;
                int n0 = GC.CollectionCount(0), n2 = GC.CollectionCount(2);
                frameMs.Add(Time.unscaledDeltaTime * 1000f);
                frameAt.Add(Time.realtimeSinceStartup);
                frameGc0.Add(n0 != g0); frameGc2.Add(n2 != g2);
                g0 = n0; g2 = n2;
                frameTags.Add(nextTag);
                nextTag = "";
            }
        }

        IEnumerator Measure()
        {
            if (InventoryGui.instance == null) { Result("FAIL", "inventory present", "no InventoryGui"); yield break; }
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            yield return new WaitForSecondsRealtime(2f);
            // One opening first, not counted, as the driver does.
            InventoryGui.instance.Show(null);
            yield return new WaitForSecondsRealtime(Hold);
            InventoryGui.instance.Hide();
            yield return new WaitForSecondsRealtime(Hold);
            recording = true;
            StartCoroutine(Record());
            yield return new WaitForSecondsRealtime(1f);
            int gc0Before = GC.CollectionCount(0), gc2Before = GC.CollectionCount(2);

            int opened = 0, closed = 0;
            for (int i = 0; i < Cycles; i++)
            {
                nextTag = "open" + i;
                InventoryGui.instance.Show(null);
                yield return new WaitForSecondsRealtime(Hold);
                if (InventoryGui.IsVisible()) opened++;
                nextTag = "close" + i;
                InventoryGui.instance.Hide();
                yield return new WaitForSecondsRealtime(Hold);
                if (!InventoryGui.IsVisible()) closed++;
            }
            int gc0 = GC.CollectionCount(0) - gc0Before, gc2 = GC.CollectionCount(2) - gc2Before;
            recording = false;
            yield return null;
            Result(opened == Cycles && closed == Cycles ? "PASS" : "FAIL", $"the inventory opened and closed {Cycles} times", $"opened {opened}, closed {closed} of {Cycles}");

            // Each frame belongs to the last event before it while it is within Window seconds of that event's call (as PhasesHitch.cs).
            string evt = null; float evtAt = -1f;
            var openW = new List<float>(); var closeW = new List<float>(); var outside = new List<float>();
            for (int i = 0; i < frameMs.Count; i++)
            {
                if (frameTags[i] != "") { evt = frameTags[i]; evtAt = frameAt[i] - frameMs[i] / 1000f; }
                bool inWindow = evt != null && frameAt[i] - evtAt <= Window;
                if (inWindow && evt.StartsWith("open")) openW.Add(frameMs[i]);
                else if (inWindow && evt.StartsWith("close")) closeW.Add(frameMs[i]);
                else outside.Add(frameMs[i]);
            }
            List<float> sorted = frameMs.OrderBy(x => x).ToList();
            float median = sorted.Count > 0 ? sorted[sorted.Count / 2] : 0f, worst = sorted.Count > 0 ? sorted[sorted.Count - 1] : 0f;
            string top5 = string.Join("; ", frameMs.Select((x, i) => new { x, i }).OrderByDescending(p => p.x).Take(5)
                .Select(p => string.Format(IC, "#{0} {1:0.0} ms{2}", p.i, p.x, frameGc2[p.i] ? " GC2" : frameGc0[p.i] ? " GC0" : "")));
            string summary = string.Format(IC,
                "WITHOUT VikingOS (baseline): {0} frames, median {1:0.0} ms, worst {2:0.0} ms; worst within {3:0.#} s after an opening {4:0.0} ms, after a closing {5:0.0} ms, outside both {6:0.0} ms; GC during the cycles: {7} gen-0, {8} gen-2; worst five: {9}",
                frameMs.Count, median, worst, Window, openW.DefaultIfEmpty(0f).Max(), closeW.DefaultIfEmpty(0f).Max(), outside.DefaultIfEmpty(0f).Max(), gc0, gc2, top5);
            Result("INFO", "hitch measurement over " + Cycles + " open/close cycles", summary);

            var rows = new List<string> { "frame\tms\tt\tevent\tgc0\tgc2" };
            for (int i = 0; i < frameMs.Count; i++) rows.Add(string.Format(IC, "{0}\t{1:0.00}\t{2:0.000}\t{3}\t{4}\t{5}", i, frameMs[i], frameAt[i], frameTags[i], frameGc0[i] ? 1 : 0, frameGc2[i] ? 1 : 0));
            rows.Add("# " + summary);
            try { File.WriteAllLines(Path.Combine(Out, "hitch-baseline.tsv"), rows); } catch (Exception e) { Log("hitch-baseline.tsv not written: " + e.Message); }
        }

        IEnumerator Mute() { while (true) { AudioListener.volume = 0f; yield return new WaitForSecondsRealtime(0.5f); } }

        IEnumerator Quit()
        {
            if (done) yield break;
            done = true;
            try { File.WriteAllText(Path.Combine(Out, "done.txt"), $"VOSHitchBaseline: {pass} pass, {fail} fail\n"); } catch { }
            if (Game.instance != null && Player.m_localPlayer != null)
            {
                try { Game.instance.Logout(true, true); } catch { }
                float t0 = Time.realtimeSinceStartup;
                while (ZNet.instance != null && Time.realtimeSinceStartup - t0 < 60f) yield return new WaitForSecondsRealtime(0.5f);
                yield return new WaitForSecondsRealtime(2f);
            }
            Application.Quit();
            yield return new WaitForSecondsRealtime(30f);
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }
    }
}
