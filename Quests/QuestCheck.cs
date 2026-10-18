using System;

namespace BarrkUI.Quests
{
    // vikingos_questcheck - what to run when the quest windows do not appear, and the self-test they were built against.
    //
    // It reports whether VALtimaOnline's quest facade was found and why not if not, what the windows are doing (drawing, waiting, off,
    // failed), reads the live journal and dialog through the bridge and parses them with the same reader the windows use, and then runs the
    // offline checks (QuestSelfTest) - the pinned JSON of the facade, and documents that are wrong in every way a document can be - printing
    // only what failed. Nothing here changes the game: it reads.
    internal static class QuestCheck
    {
        public static void Run(Action<string> say)
        {
            say("questcheck: the bridge");
            say("  VALtima mode : " + (Skin.ValtimaMode.Active ? "on (this world runs VALtimaOnline)" : "off (no world, or a world without VALtimaOnline)"));
            say("  facade       : " + ValtimaQuestBridge.Describe());
            say("  settings     : VALtima Quest Windows " + OnOff(Configuration.ConfigManager.questWindows) + ", Quest Tracker " + OnOff(Configuration.ConfigManager.hudQuestTracker)
                + ", journal key " + Configuration.ConfigManager.questJournalKey.Value);
            say("  windows      : " + QuestWindows.Describe());

            if (ValtimaQuestBridge.Bound)
            {
                say("questcheck: what the facade says right now");
                Live(say);
            }

            say("questcheck: offline");
            int failed = QuestSelfTest.Run(line =>
            {
                if (line.IndexOf("FAIL", StringComparison.Ordinal) >= 0 || line.StartsWith("questcheck (offline)", StringComparison.Ordinal)) say(line);
            });

            say(failed == 0 ? "questcheck: all offline checks passed." : $"questcheck: {failed} offline check(s) FAILED - see above.");
        }

        private static void Live(Action<string> say)
        {
            if (!ValtimaQuestBridge.Ready)
            {
                say("  journal      : not arrived (join a world that runs VALtimaOnline, with quests enabled)");
            }
            else
            {
                string json = ValtimaQuestBridge.JournalJson();
                if (json == null)
                {
                    say("  journal      : Ready, but the facade gave no text");
                }
                else if (QuestJson.TryParseJournal(json, out QuestJournal j, out string error))
                {
                    say($"  journal      : read - {json.Length} bytes, {j.Active.Count} active of {j.MaxActive}, {j.Done.Count} finished, {QuestPins.Count} pinned");
                    foreach (JournalQuest q in j.Active)
                    {
                        say($"                 {q.Id}  [{q.State}]  \"{q.Title}\"  {q.Objectives.Count} objective(s){(QuestPins.IsPinned(q.Id) ? "  PINNED" : "")}");
                    }
                }
                else
                {
                    say($"  journal      : NOT READABLE - {error}");
                    say("                 (VikingOS hands the quest UI back to VALtima when this happens)");
                }
            }

            string dialog = ValtimaQuestBridge.DialogJson();
            if (dialog == null)
            {
                say("  dialog       : none open (talk to a quest giver, then run this again)");
            }
            else if (QuestJson.TryParseDialog(dialog, out QuestDialog d, out string dialogError))
            {
                say($"  dialog       : read - {dialog.Length} bytes, {d.NpcName} ({d.NpcId}), {d.Entries.Count} entr{(d.Entries.Count == 1 ? "y" : "ies")}");
                foreach (DialogEntry e in d.Entries)
                {
                    string choice = e.Chooser != null ? $", a choice of {e.Chooser.Options.Count}" : "";
                    say($"                 {e.QuestId}  [{e.State}]  \"{e.Title}\"{choice}{(e.Credit.Length > 0 ? ", by " + e.Credit : "")}");
                }
            }
            else
            {
                say($"  dialog       : NOT READABLE - {dialogError}");
            }
        }

        private static string OnOff(BepInEx.Configuration.ConfigEntry<bool> entry) => entry != null && entry.Value ? "on" : "off";
    }
}
