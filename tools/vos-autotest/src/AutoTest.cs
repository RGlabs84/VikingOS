// VOSAutoTest: drives the real Valheim CLIENT unattended through VikingOS's in-game checks, in a single-player world.
// Inert unless VOS_AUTOTEST_OUT is set. Adapted from AwayFromHome's tools/afh-autotest (AutoTest.cs), itself DvergrAllies' /
// Runic's / BCAutoTest's. Facts: libs-Tools/VALHEIM-CLIENT-TEST-DRIVER-FACTS.md.
//
// Phases: A boot, W into a world (the arrival shout suppressed, so the chat box is first shown by the chat phase),
// S vikingos_slotstest all, H the Compact panel, D the dialogs over the inventory, R the arrow slots, G the arrangements,
// C the chat box and its button bar. Phases.cs holds S to C.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace VOSAutoTest
{
    [BepInPlugin("wubarrk.vosautotest", "VOS AutoTest", "0.1.0")]
    [BepInDependency("wubarrk.VikingOS")]
    public partial class AutoTest : BaseUnityPlugin
    {
        internal static string Out, Img;
        internal static ManualLogSource L;
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        static readonly List<string> results = new List<string>();
        static int pass, fail, warn, skip;
        static string phase = "-";
        static bool finished;
        static float timeoutSeconds = 1200f;
        static DateTime startedUtc;
        static Coroutine mainRoutine;

        const string WorldName = "VOSAutoTest";
        const string WorldSeed = "VOSTest01";
        const string CharacterFile = "vosautotest";
        static string saveDir, saveRefusal;

        void Awake()
        {
            Out = Environment.GetEnvironmentVariable("VOS_AUTOTEST_OUT");
            L = Logger;
            if (string.IsNullOrEmpty(Out)) { Logger.LogInfo("VOSAutoTest is inert: VOS_AUTOTEST_OUT is not set."); return; }
            startedUtc = DateTime.UtcNow;
            Img = Path.Combine(Out, "img");
            Directory.CreateDirectory(Out);
            Directory.CreateDirectory(Img);
            if (float.TryParse(Environment.GetEnvironmentVariable("VOS_AUTOTEST_TIMEOUT") ?? "", NumberStyles.Float, IC, out float t) && t > 60f) timeoutSeconds = t;

            // Every character and world this run makes goes to the run's own save folder, never the owner's real saves.
            saveDir = Environment.GetEnvironmentVariable("VOS_AUTOTEST_SAVEDIR");
            if (!string.IsNullOrEmpty(saveDir)) { Directory.CreateDirectory(saveDir); Utils.SetSaveDataPath(saveDir); }
            else if (Application.platform == RuntimePlatform.WindowsPlayer) saveRefusal = "VOS_AUTOTEST_SAVEDIR is not set: on Windows the run would write the owner's real Valheim saves";

            ErrorWatch.Install();
            var backstop = new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(TimeSpan.FromSeconds(timeoutSeconds + 120f));
                try { File.AppendAllText(Path.Combine(Out, "driver.log"), "backstop: the game did not quit in time; killing it\n"); } catch { }
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }) { IsBackground = true, Name = "VOSAutoTest backstop" };
            backstop.Start();
            // The two-party test (run-mp.ps1): the dedicated server runs the server role, the client joins it (Multiplayer.cs).
            mainRoutine = StartCoroutine(MpRole == "server" ? MpServerMain() : Main());
            StartCoroutine(Watchdog());
            StartCoroutine(Heartbeat());
        }

        // ------------------------------------------------------------------------------------------ logging and results
        static string T => Time.realtimeSinceStartup.ToString("0.0", IC).PadLeft(7);
        internal static void Log(string s) { L.LogInfo(s); try { File.AppendAllText(Path.Combine(Out, "driver.log"), $"[{T}] {s}\n"); } catch { } }

        internal static void Result(string verdict, string name, string detail)
        {
            switch (verdict) { case "PASS": pass++; break; case "FAIL": fail++; break; case "WARN": warn++; break; case "SKIP": skip++; break; }
            detail = (detail ?? "").Replace("\r", " ").Replace("\n", " | ").Replace("\t", " ");
            string line = $"{verdict}\t{phase}\t{name}\t{detail}";
            results.Add(line);
            Log("RESULT " + line);
            try
            {
                File.WriteAllText(Path.Combine(Out, "results.tsv"), "verdict\tphase\tcheck\tdetail\n" + string.Join("\n", results) + "\n");
                File.WriteAllText(Path.Combine(Out, "results.txt"), Summary() + "\n\n" + string.Join("\n", results.Select(Pretty)) + "\n");
            }
            catch { }
        }
        static string Pretty(string tsv) { var c = tsv.Split('\t'); return c.Length < 4 ? tsv : $"{c[0],-4}  {c[1]}  {c[2]}: {c[3]}"; }
        static string Summary() => $"VOSAutoTest: {pass} pass, {fail} fail, {warn} warn, {skip} skip (phase {phase}, {(DateTime.UtcNow - startedUtc).TotalSeconds:0} s)";
        internal static void Check(bool ok, string name, string detail) => Result(ok ? "PASS" : "FAIL", name, detail);

        // A call into the game or the mod that may throw: a throw is a FAIL of its own and the phase goes on.
        static bool Try(Action act, string what)
        {
            try { act(); return true; }
            catch (Exception e) { Result("FAIL", what + " threw", e.ToString()); return false; }
        }

        // ------------------------------------------------------------------------------------------ coroutine helpers
        static bool waitOk;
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
        static IEnumerator Sec(float s) { yield return new WaitForSecondsRealtime(s); }

        static IEnumerator Flat(IEnumerator inner, string what)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(inner);
            while (stack.Count > 0)
            {
                if (finished) yield break;
                object current = null;
                bool more;
                try { more = stack.Peek().MoveNext(); if (more) current = stack.Peek().Current; }
                catch (Exception e) { Result("FAIL", what + " threw", e.ToString()); yield break; }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }

        IEnumerator RunPhase(string name, string title, Func<IEnumerator> body)
        {
            phase = name;
            Log($"==== phase {name}: {title}");
            int mark = ErrorWatch.Mark();
            float t0 = Time.realtimeSinceStartup;
            IEnumerator e = null;
            try { e = body(); } catch (Exception ex) { Result("FAIL", "phase setup", ex.ToString()); }
            int before = results.Count;
            if (e != null) yield return StartCoroutine(Flat(e, "phase " + name));
            int own = results.Count - before;
            if (own == 0) Result("FAIL", "the phase printed no result lines of its own", "phase " + name + " ran without a single PASS, FAIL, SKIP or INFO line");
            ReportErrors(mark, "log during phase " + name);
            Log($"==== phase {name} done in {Time.realtimeSinceStartup - t0:0.0} s");
        }

        static void ReportErrors(int mark, string label)
        {
            List<string> lines = ErrorWatch.Since(mark);
            List<string> mine = lines.Where(ErrorWatch.MentionsMod).ToList();
            if (mine.Count > 0) Result("FAIL", label, $"{mine.Count} VikingOS error/exception line(s): " + string.Join(" || ", mine.Take(4).Select(Short)));
            else if (lines.Count > 0) Result("INFO", label, $"no VikingOS errors; {lines.Count} other error line(s): " + string.Join(" || ", lines.Take(3).Select(Short)));
            else Result("PASS", label, "no error or exception lines");
        }
        static string Short(string s) => s.Length > 400 ? s.Substring(0, 400) + "..." : s;

        // ------------------------------------------------------------------------------------------ the phase table
        // THE one list of single-player phases. A full run runs every row, in this order; -Only picks rows from it by id. The runner
        // (run-autotest.ps1) reads phases-expected.txt, written from this list, and FAILS any phase that printed no result lines of its own,
        // so a phase can never be skipped without a word (the lead's lesson from ALICE's run, 2026-12-13: a stale second list in a runner
        // hid two phases behind "404 of 407").
        List<(string Id, string Title, Func<IEnumerator> Body)> SinglePlayerPhases() => new List<(string, string, Func<IEnumerator>)>
        {
            ("C", "the chat box grows to its button bar on its first showing", PhaseC),
            ("S", "vikingos_slotstest all (throwaway inventories)", PhaseS),
            ("H", "the Compact panel: there, every slot a socket, the bag's cell size, on the bag's edge", PhaseH),
            ("D", "Skills, Trophies, Achievements and the Compendium are drawn over the panel", PhaseD),
            ("R", "arrow slots: default two, hold, shoot from, equip, top up, counts 4 and 0", PhaseR),
            ("G", "the arrangements: figure panels and back to Compact", PhaseG),
            ("K", "a chest open beside the Compact panel", PhaseK),
            ("P", "the Stats, Wardrobe and Loadouts pages, and the Hall of Arms on its own (P)", PhaseP),
            ("X", "an F10 move of the Compact panel across an arrangement switch, and a reset", PhaseX),
            ("Q", "worn gear goes to its slots, three utility pieces together, a quick slot is used", PhaseQ),
            ("V", "the Preview arrangement, the helm's eye, the Wings slot", PhaseV),
            ("Z", "a real bow shot takes its arrow from the arrow slots", PhaseZ),
            ("B", "the HUD bars: pouch and quiver, moved by a direct drag", PhaseB),
            ("U", "menus schema v2: the F10 menu, the Hall of Arms window and the chat pickers under the window rules", PhaseU),
            ("UT", "menus schema rule 7 (amended): a tip shows on its control; a closed window's tip is not drawn by the next", PhaseUT),
            ("Y", "the hidden shout: no floating text, no map pin, the server's rule, the outbox line", PhaseY),
            ("Y2", "the hidden shout from the receiver's side, vanilla map code, item and GIF shares", PhaseY2),
            ("O", "personal chat colours: Say, Shout, Whisper, Guild, Group", PhaseO),
            ("MM", "the menu pack: title, background, hidden buttons, music, loading screens (the splash: the rig)", PhaseMM),
            ("SJ", "the Start button joins your server: its words, Other Worlds, the join asked for, and Valheim's own menu back", PhaseSJ),
            ("NC", "the nearby-chests bag: what the server lists, the grid, take, put back, refusals, the off switch, the button, no hitch", PhaseNC),
            ("HK", "VikingRunes and VikingWidgets called by reflection as another mod calls them: rules, the row, the HUD, presets, faults", PhaseHK),
            ("QA", "the quest mod's API hosted by VikingOS: the journal rune, the pinned quests in the widget, a preset, the claim", PhaseQA),
            ("E", "the example layout's three takes for the review page, each saved as a preset", PhaseE),
            ("ED", "the two shipped demo layouts: written only when switched on, loaded from their files, lined up, nothing overlapping", PhaseED),
            ("I", "the inventory opened and closed twenty times, every frame timed, VikingOS's share of the worst", PhaseI),
            ("L", "9L: every word in ten languages, the override folder, the English fallback, screenshots", PhaseL),
            ("SH", "the widgets' text shadow as it ships (drawn once from a cached texture, the owner's pick): three backgrounds, the texture holds the text, its cost", PhaseSH),
            ("AL", "what each of VikingOS's per-frame entry points allocates with the inventory shut (D3.6)", PhaseAL),
        };

        // phases-expected.txt: one phase id a line, what this run means to run. The runner checks every id against results.tsv.
        static void WriteExpected(IEnumerable<string> ids)
        {
            var list = ids.ToList();
            Log("phases expected: " + string.Join(",", list));
            try { File.WriteAllText(Path.Combine(Out, "phases-expected.txt"), string.Join("\n", list) + "\n"); } catch (Exception e) { Log("phases-expected.txt not written: " + e.Message); }
        }

        // ------------------------------------------------------------------------------------------ main
        static bool inWorld;

        IEnumerator Main()
        {
            // Joining a server writes Valheim's "recent servers" list, which lives in Steam Cloud and NOT in the run's save folder (the join
            // test changed the owner's list on 2026-12-14; put back from serverlist_local, hash for hash). Valheim's own switch, set first.
            SaveSystem.SetSessionFlags(SaveSystemSessionFlags.DontSaveServerList);
            Log($"VOSAutoTest: results in {Out}; overall timeout {timeoutSeconds:0} s");
            yield return WaitFor(() => FejdStartup.instance != null, 300f);
            if (!waitOk) { Result("FAIL", "main menu", "FejdStartup never appeared within 300 s"); yield return Quit(); yield break; }
            StartCoroutine(Mute());
            yield return new WaitForSecondsRealtime(4f);

            string savePath = Utils.GetSaveDataPath(FileHelpers.FileSource.Local);
            if (saveRefusal == null && !string.IsNullOrEmpty(saveDir) && !Path.GetFullPath(savePath).StartsWith(Path.GetFullPath(saveDir), StringComparison.OrdinalIgnoreCase))
                saveRefusal = $"the save path is {savePath}, not the run's {saveDir}";
            if (saveRefusal != null) { phase = "safety"; Result("FAIL", "saves redirected to the run folder", saveRefusal + ": nothing run"); yield return Quit("safety refusal"); yield break; }
            Log($"saves go to {savePath}");

            yield return MenuLook();   // the main menu as a player sees it, before the world (reported by phase MM)
            if (string.IsNullOrEmpty(MpTarget)) yield return StartLook();   // the Start button, on the main menu (reported by phase SJ)
            yield return RunPhase("A", "boot", PhaseA);
            if (!string.IsNullOrEmpty(MpTarget))
            {
                yield return MpClientMain();
                phase = "end";
                ReportErrors(0, "log over the whole run");
                yield return Quit();
                yield break;
            }
            yield return RunPhase("W", "into a single-player world", EnterWorld);
            // run-autotest.ps1 -QuestTestQuests: the quest mod's test quests on for the whole run, so the Hall of Arms shows the journal stone
            // in every phase's pictures (the six-stone page's third column). Only with the quest mod in the pack.
            if (Environment.GetEnvironmentVariable("VOS_QUEST_TESTQUESTS") == "1") yield return QuestTestQuestsOn();
            string only = Environment.GetEnvironmentVariable("VOS_ONLY");
            var table = SinglePlayerPhases();
            var chosen = new List<(string Id, string Title, Func<IEnumerator> Body)>();
            if (string.IsNullOrEmpty(only)) chosen.AddRange(table);
            else
            {
                // A short run of named phases only (run-autotest.ps1 -Only "E,I"): any phase of the table, the rest not run, and the rig
                // marks the run NOT ASSESSED for them.
                foreach (string id in only.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0))
                {
                    var hit = table.FirstOrDefault(x => x.Id == id);
                    if (hit.Body != null) chosen.Add(hit);
                    else { phase = id; Result("FAIL", "VOS_ONLY names a phase this driver does not have", id + " (the table: " + string.Join(",", table.Select(x => x.Id)) + ")"); }
                }
            }
            WriteExpected(new[] { "A", "W" }.Concat(chosen.Select(x => x.Id)));
            if (inWorld && Player.m_localPlayer != null)
            {
                foreach (var ph in chosen) yield return RunPhase(ph.Id, ph.Title, ph.Body);
            }
            else { phase = "S"; Result("SKIP", "every in-world phase", "not in a world (phase W failed)"); }
            phase = "end";
            ReportErrors(0, "log over the whole run");
            yield return Quit();
        }

        IEnumerator PhaseA()
        {
            Check(BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(BarrkUI.Plugin.PluginGUID, out var info), "VikingOS loaded",
                info != null ? $"{info.Metadata.Name} {info.Metadata.Version}" : "not in the chainloader");
            string want = Environment.GetEnvironmentVariable("VOS_EXPECT_VERSION");
            if (!string.IsNullOrEmpty(want)) Check(BarrkUI.Plugin.PluginVersion == want, "plugin version is the one under test", $"{BarrkUI.Plugin.PluginVersion} (want {want})");
            yield break;
        }

        static void WriteDone(string why)
        {
            try { File.WriteAllText(Path.Combine(Out, "done.txt"), Summary() + (why != null ? " - " + why : "") + "\n"); } catch { }
            Log("DONE " + Summary() + (why != null ? " - " + why : ""));
        }

        IEnumerator Quit(string why = null)
        {
            if (finished) yield break;
            finished = true;
            WriteDone(why);
            if (Game.instance != null && Player.m_localPlayer != null)
            {
                Log("logging out");
                try { Game.instance.Logout(true, true); } catch (Exception e) { Log("logout threw: " + e.Message); }
                float t0 = Time.realtimeSinceStartup;
                while (ZNet.instance != null && Time.realtimeSinceStartup - t0 < 60f) yield return new WaitForSecondsRealtime(0.5f);
                yield return new WaitForSecondsRealtime(2f);
            }
            Log("Application.Quit");
            Application.Quit();
            yield return new WaitForSecondsRealtime(30f);
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        IEnumerator Watchdog()
        {
            while (!finished)
            {
                if ((DateTime.UtcNow - startedUtc).TotalSeconds > timeoutSeconds)
                {
                    Result("FAIL", "overall timeout", $"still running after {timeoutSeconds:0} s (in phase {phase}); quitting");
                    if (mainRoutine != null) StopCoroutine(mainRoutine);
                    yield return Quit("overall timeout");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        // One line a minute, so the rig's watchdog (run-autotest.ps1, run-mp.ps1) can tell a quiet phase from a dead driver.
        IEnumerator Heartbeat() { while (!finished) { yield return new WaitForSecondsRealtime(60f); Log($"heartbeat: phase {phase}"); } }

        IEnumerator Mute() { while (true) { AudioListener.volume = 0f; yield return new WaitForSecondsRealtime(0.5f); } }

        // ------------------------------------------------------------------------------------------ world entry
        static PlayerProfile EnsureCharacter()
        {
            var profile = new PlayerProfile(CharacterFile, FileHelpers.FileSource.Local);
            if (!profile.Load()) { profile = new PlayerProfile(CharacterFile, FileHelpers.FileSource.Local); profile.SetName("Hallwarden"); }
            profile.m_firstSpawn = false;
            profile.Save();
            return profile;
        }

        static bool shoutSuppressed;

        IEnumerator EnterWorld()
        {
            inWorld = false;
            var profile = EnsureCharacter();
            Game.SetProfile(profile.GetFilename(), profile.m_fileSource);
            SaveSystem.ClearWorldListCache(true);
            global::World world;
            if (SaveSystem.TryGetSaveByName(WorldName, SaveDataType.World, out var save) && !save.IsDeleted)
                world = global::World.LoadWorld(save);
            else
            {
                world = new global::World(WorldName, WorldSeed) { m_fileSource = FileHelpers.FileSource.Local };
                SaveSystem.SetSaveNumber(0u);
                world.SaveWorldFWLData(DateTime.Now);
                Log($"world {WorldName} created (seed {WorldSeed})");
            }
            FejdStartup.instance.m_world = world;
            ZNet.m_onlineBackend = OnlineBackendType.Steamworks;
            ZNet.SetServer(true, false, false, world.m_name, "", world);
            ZNet.ResetServerHost();
            FejdStartup.instance.LoadMainScene();

            // The chat phase needs the chat box to be FIRST shown by a focus, as on a server whose mods turn the arrival shout off
            // (Game.SpawnPlayer shouts "I have arrived!" while Game.m_firstSpawn is true, and the shout puts the box up).
            yield return WaitFor(() => Game.instance != null, 300f);
            if (waitOk) { Game.instance.m_firstSpawn = false; shoutSuppressed = true; Log("arrival shout suppressed (Game.m_firstSpawn = false)"); }

            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => Player.m_localPlayer != null && ZoneSystem.instance != null && ZoneSystem.instance.IsActiveAreaLoaded() && !Player.m_localPlayer.IsTeleporting(), 900f);
            if (!waitOk) { Result("FAIL", "spawn", "no player in a loaded world within 900 s"); yield break; }
            Result("PASS", "spawn", $"player in the world after {Time.realtimeSinceStartup - t0:0} s");
            yield return Sec(8f);
            Player p = Player.m_localPlayer;
            p.SetGodMode(true);
            p.SetGhostMode(true);
            inWorld = true;
            // D3.7, measured on the session's first opening whichever phase makes it (the owner's last runs, 2026-12-14: one session holds
            // everything, so phase I can no longer count on opening the bag first). The profiler runs from here; see PhasesHitch.Update.
            BarrkUI.FrameProfiler.ForceOn = true;
            BarrkUI.FrameProfiler.Reset();
            coldArmed = true;
        }

        // ------------------------------------------------------------------------------------------ screenshots
        static MethodInfo captureMethod;
        static IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(0.4f);
            string path = Path.Combine(Img, name + ".png");
            try
            {
                if (captureMethod == null)
                {
                    Type sc = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
                    captureMethod = sc?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
                }
                if (captureMethod == null) Log("screenshot: ScreenCapture not found");
                else captureMethod.Invoke(null, new object[] { path });
            }
            catch (Exception e) { Log("screenshot failed: " + e.Message); }
            yield return new WaitForSecondsRealtime(0.8f);
            Log("screenshot " + path + (File.Exists(path) ? "" : " (not written yet)"));
        }
    }

    /// <summary>Every error, fatal and exception line any BepInEx log source writes while the driver runs.</summary>
    internal sealed class ErrorWatch : ILogListener
    {
        static readonly List<string> lines = new List<string>();
        static bool installed;
        internal static void Install() { if (installed) return; installed = true; BepInEx.Logging.Logger.Listeners.Add(new ErrorWatch()); }
        internal static int Mark() { lock (lines) return lines.Count; }
        internal static List<string> Since(int mark) { lock (lines) return lines.Skip(mark).ToList(); }
        internal static bool MentionsMod(string line) =>
            (line.IndexOf("VikingOS", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("BarrkUI", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("Hall of Arms", StringComparison.OrdinalIgnoreCase) >= 0)
            && line.IndexOf("VOS AutoTest", StringComparison.Ordinal) < 0;

        public void LogEvent(object sender, LogEventArgs e)
        {
            try
            {
                string text = e.Data?.ToString() ?? "";
                bool bad = (e.Level & (LogLevel.Error | LogLevel.Fatal)) != 0 || text.IndexOf("Exception", StringComparison.Ordinal) >= 0;
                if (!bad) return;
                string src = e.Source?.SourceName ?? "?";
                if (src == "VOS AutoTest" && (e.Level & (LogLevel.Error | LogLevel.Fatal)) == 0) return;
                string line = $"[{e.Level}:{src}] {text}";
                lock (lines) lines.Add(line);
                if (AutoTest.Out != null) File.AppendAllText(Path.Combine(AutoTest.Out, "errors.log"), line + "\n");
            }
            catch { }
        }
        public void Dispose() { }
    }
}
