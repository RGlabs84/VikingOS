namespace BarrkUI.Quests
{
    // What VikingOS uses of the quest mod's public API (QuestingQuestAPI, ApiVersion 1), one line per member, written exactly as the
    // frozen contract file writes it (QuestieMcTreasure docs\QUESTINGQUEST-API.contract.txt at W6 commit 7ba2859; VikingOS's rig keeps a
    // byte-for-byte copy in tools\questapi-shape\). Shared by the reader (QuestApiReader.cs) and the rig (tools\questapi-shape), so the
    // rig checks the same list the reader binds: a member missing from a given QuestMod.dll fails the rig before it fails a player.
    internal static class QuestApiShape
    {
        internal const string Guid = "wubarrk.questymctreasureface";
        internal const string TypeName = "QuestMod.QuestingQuestAPI";
        internal const int ApiVersion = 1;
        internal const string Owner = "VikingOS";

        internal static readonly string[] Used =
        {
            "type QuestMod.QuestingQuestAPI",
            "const System.Int32 ApiVersion = 1",
            "method Boolean get_Ready()",
            "method Boolean Has(System.String)",
            "method Boolean get_JournalAvailable()",
            "method Boolean get_JournalOpen()",
            "method Boolean ToggleJournal()",
            "method System.String get_JournalLabel()",
            "method System.String get_JournalTip()",
            "method Void add_Changed(System.Action)",
            "method Void remove_Changed(System.Action)",
            "method Boolean ClaimPinned(System.String)",
            "method Void ReleasePinned(System.String)",
            "method System.String get_PinnedOwner()",
            "method System.String get_PinnedLabel()",
            "method UnityEngine.Vector2 MeasurePinned(Single, Boolean)",
            "method Void DrawPinned(Single, Single, Single, Single, Single, Boolean)",
        };
    }
}
