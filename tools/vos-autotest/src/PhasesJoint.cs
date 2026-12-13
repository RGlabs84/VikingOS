// VOSAutoTest, phase QA: the quest mod's API hosted by VikingOS, in game (0.13.0's joint rows; Order of Ops step 7's in-game half).
//
// Runs only when the rig put the quest mod in the pack (run-autotest.ps1 -QuestDll, the DLL the quest mod's own chain passed: copied, never
// built against). Without it phase QA is SKIP with that reason, and the joint rows stay NOT ASSESSED.
//
// The driver has NO reference to the quest mod. What it reads of it goes through the same public API VikingOS reads, by reflection. The
// SETUP that the API does not offer (switching the quest mod's test quests on, taking and pinning a test quest) reaches into the quest mod's
// own test calls by reflection too, the same calls its own rig's phase P makes (QuestieMcTreasure tools\quest-autotest\src\PhaseP.cs:46-68):
// a setup step that cannot be reached is NOT ASSESSED by name, never a pass.
using System;
using System.Collections;
using System.Reflection;
using BarrkUI.Configuration;
using BarrkUI.HallOfArms;
using BarrkUI.Layout;
using BarrkUI.Quests;
using BarrkUI.UI;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        const BindingFlags AnyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        const BindingFlags AnyInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        static object Invoke(Type t, object target, string method, params object[] args)
        {
            MethodInfo m = t?.GetMethod(method, target == null ? AnyStatic : AnyInstance);
            if (m == null) throw new MissingMethodException(t?.FullName ?? "(no type)", method);
            return m.Invoke(target, args);
        }

        IEnumerator QuestTestQuestsOn()
        {
            if (!Chainloader.PluginInfos.TryGetValue(QuestApiShape.Guid, out BepInEx.PluginInfo info) || info?.Instance == null)
            { Result("SKIP", "the quest mod's test quests on for the run", "NOT ASSESSED: the quest mod is not in this run's pack"); yield break; }
            info.Instance.Config.TryGetEntry(new ConfigDefinition("1 - Server", "Test Quests"), out ConfigEntry<bool> testQuests);
            if (testQuests == null) { Result("SKIP", "the quest mod's test quests on for the run", "NOT ASSESSED: no Test Quests setting"); yield break; }
            testQuests.Value = true;
            yield return WaitFor(() => QuestApiReader.JournalAvailable, 20f);
            Result(waitOk ? "INFO" : "SKIP", "the quest mod's test quests on for the run", waitOk ? "the journal is available: the journal stone shows" : "NOT ASSESSED: the journal did not become available in 20 s");
            yield return Sec(1.5f);   // the panel's plan takes the journal stone in (the row is rebuilt once)
        }

        IEnumerator PhaseQA()
        {
            if (!Chainloader.PluginInfos.TryGetValue(QuestApiShape.Guid, out BepInEx.PluginInfo info) || info?.Instance == null)
            {
                Result("SKIP", "the quest mod's API in game", "the quest mod is not in this run's pack (run-autotest.ps1 -QuestDll): the joint rows stay NOT ASSESSED");
                yield break;
            }
            Assembly quest = info.Instance.GetType().Assembly;
            Type api = quest.GetType(QuestApiShape.TypeName);
            Func<string> owner = () => (string)api.GetProperty("PinnedOwner").GetValue(null, null);
            Func<bool> journalOpen = () => (bool)api.GetProperty("JournalOpen").GetValue(null, null);
            Func<bool> journalAvailable = () => (bool)api.GetProperty("JournalAvailable").GetValue(null, null);
            Func<Vector2> measure = () => (Vector2)api.GetMethod("MeasurePinned").Invoke(null, new object[] { 1f, false });

            Check(QuestApiReader.Available, "QA1 VikingOS reads the quest mod's API (ApiVersion 1, every member it uses bound)",
                $"{info.Metadata.Name} {info.Metadata.Version}");
            if (!QuestApiReader.Available) yield break;

            info.Instance.Config.TryGetEntry(new ConfigDefinition("1 - Server", "Test Quests"), out ConfigEntry<bool> testQuests);
            bool testWas = testQuests != null && testQuests.Value;
            bool trackerWas = ConfigManager.hudQuestTracker.Value;
            float xWas = ConfigManager.hudQuestTrackerX.Value, yWas = ConfigManager.hudQuestTrackerY.Value;
            const string PresetName = "VOS autotest J";
            int drawn = 0;
            Rect drawnAt = default;
            Func<Action<float, float, float, float, float, bool>, Action<float, float, float, float, float, bool>> Watch = inner =>
                (x, y, w, h, s, p) => { drawn++; drawnAt = new Rect(x, y, w, h); inner?.Invoke(x, y, w, h, s, p); };

            try
            {
                // ---- quests in the world (this client hosts it, so the server setting is its own to change)
                if (testQuests == null)
                {
                    Result("SKIP", "QA2-QA8 the quest mod's journal and pinned quests", "NOT ASSESSED: the quest mod has no \"1 - Server / Test Quests\" setting to switch its test quests on");
                    yield break;
                }
                testQuests.Value = true;
                yield return WaitFor(journalAvailable, 20f);
                Check(waitOk && QuestApiReader.JournalAvailable, "QA2 with quests in the world, the journal is available to VikingOS",
                    $"API JournalAvailable {journalAvailable()}, VikingOS reads {QuestApiReader.JournalAvailable}, label '{QuestApiReader.JournalLabel}'");

                // ---- the journal rune
                RuneActions.Run(RuneAction.Journal);
                yield return Sec(0.6f);
                bool opened = journalOpen();
                if (opened) yield return Shot("QA1-journal-from-the-rune");
                RuneActions.Run(RuneAction.Journal);
                yield return Sec(0.5f);
                Check(opened && !journalOpen(), "QA3 the Hall of Arms journal rune opens the quest mod's journal and closes it again",
                    $"opened {opened}, open afterwards {journalOpen()}");

                // ---- a quest taken and pinned (setup through the quest mod's own test calls)
                bool setup = false;
                string setupWhy = "";
                try
                {
                    object server = quest.GetType("QuestMod.Quests.QuestSources")?.GetField("Server", AnyStatic)?.GetValue(null);
                    Type serverType = server?.GetType();
                    if (server == null) setupWhy = "no QuestSources.Server";
                    else
                    {
                        Invoke(serverType, server, "OpenDialog", "test.giver");
                        setup = true;
                    }
                }
                catch (Exception ex) { setupWhy = ex.GetType().Name + ": " + ex.Message; }
                if (setup)
                {
                    yield return Sec(1.0f);
                    try
                    {
                        object server = quest.GetType("QuestMod.Quests.QuestSources").GetField("Server", AnyStatic).GetValue(null);
                        Invoke(server.GetType(), server, "Accept", "test_gather");
                    }
                    catch (Exception ex) { setup = false; setupWhy = "Accept: " + ex.Message; }
                }
                if (setup)
                {
                    yield return WaitFor(() => ((string)api.GetMethod("GetJournalJson").Invoke(null, null) ?? "").Contains("test_gather"), 5f);
                    try
                    {
                        object server = quest.GetType("QuestMod.Quests.QuestSources").GetField("Server", AnyStatic).GetValue(null);
                        Invoke(server.GetType(), server, "CloseDialog");
                        Type pins = quest.GetType("QuestMod.Quests.QuestPins");
                        if (!(bool)Invoke(pins, null, "IsPinned", "test_gather")) Invoke(pins, null, "Toggle", "test_gather");
                    }
                    catch (Exception ex) { setup = false; setupWhy = "pin: " + ex.Message; }
                }
                yield return Sec(0.8f);
                Vector2 content = setup ? measure() : Vector2.zero;
                if (!setup || content.x <= 0f)
                {
                    Result("SKIP", "QA4-QA8 the pinned quests in VikingOS's widget",
                        "NOT ASSESSED: no pinned quest to show: " + (setupWhy.Length > 0 ? setupWhy : $"MeasurePinned answered {content.x:0}x{content.y:0} after taking and pinning test_gather"));
                    yield break;
                }

                // ---- the claim and the widget
                ConfigManager.hudQuestTracker.Value = true;
                yield return WaitFor(() => owner() == QuestApiShape.Owner && QuestApiReader.HoldsPinned, 3f);
                Check(waitOk, "QA4 with its quest widget on, VikingOS holds the pinned quests (the quest mod's own readout stands down)",
                    $"PinnedOwner '{owner() ?? "none"}', VikingOS holds {QuestApiReader.HoldsPinned}");

                HudWidgets.PinnedDraw = Watch(HudWidgets.PinnedDraw);
                yield return Sec(1.0f);
                Check(drawn > 0 && drawnAt.width > 0f, "QA5 the pinned quests are drawn inside VikingOS's widget",
                    $"{drawn} draw call(s), last at [{drawnAt.x:0},{drawnAt.y:0} {drawnAt.width:0}x{drawnAt.height:0}]; the quest mod measures {content.x:0}x{content.y:0}");
                yield return Shot("QA2-pinned-quests-in-the-vikingos-widget");

                // ---- moved, saved in a preset, moved away, the preset loaded: back where it was saved
                ConfigManager.hudQuestTrackerX.Value = 0.70f; ConfigManager.hudQuestTrackerY.Value = 0.45f;
                yield return Sec(0.6f);
                Rect placed = drawnAt;
                bool saved = LayoutPresets.Save(PresetName, out string saveMsg, english: true);
                ConfigManager.hudQuestTrackerX.Value = 0.95f; ConfigManager.hudQuestTrackerY.Value = 0.15f;
                yield return Sec(0.6f);
                Rect away = drawnAt;
                bool loaded = LayoutPresets.Load(PresetName, out string loadMsg, english: true);
                yield return Sec(0.8f);
                Rect back = drawnAt;
                bool same = Mathf.Abs(back.x - placed.x) <= 1f && Mathf.Abs(back.y - placed.y) <= 1f;
                Check(saved && loaded && same && (Mathf.Abs(away.x - placed.x) > 20f || Mathf.Abs(away.y - placed.y) > 20f),
                    "QA6 the widget moved, saved in a layout preset, moved away and the preset loaded: it is back where it was saved",
                    $"saved at [{placed.x:0},{placed.y:0}], moved to [{away.x:0},{away.y:0}], after loading [{back.x:0},{back.y:0}]; {saveMsg} / {loadMsg}");
                yield return Shot("QA3-widget-restored-from-a-preset");

                // ---- given back when VikingOS stops hosting, taken again when it hosts again
                ConfigManager.hudQuestTracker.Value = false;
                yield return WaitFor(() => owner() == null, 1f);
                bool releasedAtOnce = waitOk && !QuestApiReader.HoldsPinned;
                yield return Shot("QA4-widget-off-the-quest-mod-draws-its-own");
                ConfigManager.hudQuestTracker.Value = true;
                yield return WaitFor(() => owner() == QuestApiShape.Owner, 3f);
                Check(releasedAtOnce && waitOk, "QA7 widget off: VikingOS gives the pinned quests back at once (not by the two-second silence); on again: it takes them back",
                    $"released within a second {releasedAtOnce}; claimed again {waitOk} ('{owner() ?? "none"}')");

                // ---- the HUD hidden keeps the claim (the quest mod's rule does not count time while it is hidden)
                Hud.instance.m_userHidden = true;
                yield return Sec(3.0f);
                string hiddenOwner = owner();
                Hud.instance.m_userHidden = false;
                yield return Sec(0.5f);
                Check(hiddenOwner == QuestApiShape.Owner && owner() == QuestApiShape.Owner, "QA8 the HUD hidden for three seconds: VikingOS keeps the pinned quests",
                    $"owner while hidden '{hiddenOwner ?? "none"}', after '{owner() ?? "none"}'");
            }
            finally
            {
                if (Hud.instance != null) Hud.instance.m_userHidden = false;
                ConfigManager.hudQuestTracker.Value = trackerWas;
                ConfigManager.hudQuestTrackerX.Value = xWas; ConfigManager.hudQuestTrackerY.Value = yWas;
                if (testQuests != null) testQuests.Value = testWas;
                try { if (LayoutPresets.Exists(PresetName)) LayoutPresets.Delete(PresetName, out _, english: true); } catch { }
            }
        }
    }
}
