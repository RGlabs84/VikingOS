using System.Collections.Generic;

namespace BarrkUI
{
    // The English source of every word VikingOS shows, one dictionary per area of the mod, each in its own file beside this one
    // (English.<Area>.cs). Key names: vos_<area>_<name>, lower case letters, digits and underscores only (Valheim ends a token at
    // a space or any punctuation mark, so no apostrophes, dots or dashes). A value may hold $1, $2 ... for words put in at run
    // time (VosText.L(key, a, b)); "_one" / "_many" pairs are chosen by VosText.Count(stem, n); "vos_wire_*" keys are English
    // sentences that travel to other machines as text and are matched back on receipt (VosText.FromWire).
    internal static partial class VosEnglish
    {
        internal static IEnumerable<Dictionary<string, string>> Areas
        {
            get
            {
                yield return Common;
                yield return Chat;
                yield return Trade;
                yield return Chests;
                yield return Quests;
                yield return Layout;
                yield return Hud;
                yield return Hall;
            }
        }
    }
}
