using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    internal enum RuneAction
    {
        Journal,
        Skills,
        Stats,
        Wardrobe,
        Loadouts
    }

    // What the rune stones on the Hall of Arms panel do.
    internal static class RuneActions
    {
        // What a player reads on and beside a rune stone (9L, vos_hall_rune_*). The panel asks when it builds, and it builds again when
        // the language changes. The stone's GameObject keeps its English name (HallOfArmsPanel.BuildRunes).

        // The stone's name: the heading of its hover text.
        public static string Label(RuneAction action)
        {
            switch (action)
            {
                // The journal is the quest mod's: its own name for it, in the player's language, when it gives one.
                case RuneAction.Journal: return Quests.QuestApiReader.JournalLabel ?? VosText.L("vos_hall_rune_journal");
                case RuneAction.Skills: return VosText.L("vos_hall_rune_skills");
                case RuneAction.Stats: return VosText.L("vos_hall_rune_stats");
                case RuneAction.Wardrobe: return VosText.L("vos_hall_rune_wardrobe");
                default: return VosText.L("vos_hall_rune_loadouts");
            }
        }

        // The letter cut under a full-size stone (a mnemonic for the stone's name, not a key binding).
        public static string KeyLetter(RuneAction action)
        {
            switch (action)
            {
                case RuneAction.Journal: return VosText.L("vos_hall_rune_key_journal");
                case RuneAction.Skills: return VosText.L("vos_hall_rune_key_skills");
                case RuneAction.Stats: return VosText.L("vos_hall_rune_key_stats");
                case RuneAction.Wardrobe: return VosText.L("vos_hall_rune_key_wardrobe");
                default: return VosText.L("vos_hall_rune_key_loadouts");
            }
        }

        public static string Describe(RuneAction action)
        {
            switch (action)
            {
                case RuneAction.Journal: return Quests.QuestApiReader.JournalTip ?? VosText.L("vos_hall_rune_journal_tip");
                case RuneAction.Skills: return VosText.L("vos_hall_rune_skills_tip");
                case RuneAction.Stats: return VosText.L("vos_hall_rune_stats_tip");
                case RuneAction.Wardrobe: return VosText.L("vos_hall_rune_wardrobe_tip");
                default: return VosText.L("vos_hall_rune_loadouts_tip");
            }
        }

        // The journal's open/close, from whoever provides a journal (Quests/QuestApiReader.cs). Null: no journal here.
        internal static System.Func<bool> JournalToggle { get; set; }

        public static void Run(RuneAction action)
        {
            try
            {
                switch (action)
                {
                    case RuneAction.Skills:
                        InventoryGui.instance?.OnOpenSkills();
                        break;
                    case RuneAction.Journal:
                        // Since 0.13.0 the journal is another mod's (the quest mod, read through its public API): JournalToggle is
                        // handed in by Quests/QuestApiReader.cs while that mod is present. None: the rune says so.
                        System.Func<bool> toggle = JournalToggle;
                        if (toggle == null || !toggle())
                            Player.m_localPlayer?.Message(MessageHud.MessageType.Center, VosText.L("vos_hall_msg_no_journal"));
                        break;
                    case RuneAction.Stats:
                        StatsPage.Toggle();
                        break;
                    case RuneAction.Wardrobe:
                        Wardrobe.Toggle();
                        break;
                    case RuneAction.Loadouts:
                        Loadouts.Toggle();
                        break;
                }
            }
            catch (System.Exception ex)
            {
                Log.LogError($"Hall of Arms: the {action} rune failed (non-fatal). " + ex);
            }
        }
    }
}
