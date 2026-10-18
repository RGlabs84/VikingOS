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
        public static string Describe(RuneAction action)
        {
            switch (action)
            {
                case RuneAction.Journal: return "Your quest journal (VALtima's quests, where VALtimaOnline runs).";
                case RuneAction.Skills: return "Valheim's skills page.";
                case RuneAction.Stats: return "Everything your gear gives you: armour, resistances, eitr, movement.";
                case RuneAction.Wardrobe: return "Give a slot another item's look. Your real gear and its stats stay; other VikingOS players see the look.";
                default: return "Save what you wear as a named set, and put a set back on in one click.";
            }
        }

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
                        if (!Quests.QuestWindows.ToggleJournalFromHall())
                            Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "No quest journal here (VALtimaOnline's quests are not running)");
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
