namespace BarrkUI.HallOfArms
{
    // What goes in a slot, in plain words: the hover text on its socket. The rune cut into a socket looks the part, but a rune does
    // not say "helmet" (owner, 2026-12-06: "runes are nice and all, but sometimes is hard to figure what should go where").
    // Keyed by the slot's own key, which never changes once released. The sentences are 9L words (vos_hall_hint_*), in the player's
    // language when this runs; the panel asks again whenever it is rebuilt, and it is rebuilt when the language changes.
    internal static class SlotHints
    {
        // quickKey is the key that uses a quick slot ("Alt Z"), when the caller knows it.
        public static string For(SlotDef def, string quickKey = null)
        {
            if (def == null) return "";
            switch (def.Key)
            {
                case "helm": return VosText.L("vos_hall_hint_helm");
                case "chest": return VosText.L("vos_hall_hint_chest");
                case "legs": return VosText.L("vos_hall_hint_legs");
                case "cape": return VosText.L("vos_hall_hint_cape");
                case "utility": return VosText.L("vos_hall_hint_utility");
                case "trinket": return VosText.L("vos_hall_hint_trinket");
                case "wishbone": return VosText.L("vos_hall_hint_wishbone");
                case "demister": return VosText.L("vos_hall_hint_demister");
                case "jc.neck": return VosText.L("vos_hall_hint_neck");
                case "jc.finger": return VosText.L("vos_hall_hint_finger");
                case "bp.backpack": return VosText.L("vos_hall_hint_backpack");
                case "wov.wings": return VosText.L("vos_hall_hint_wings");
                case "bbh.quiver": return VosText.L("vos_hall_hint_quiver");
            }

            if (def.Kind == SlotKind.Quick)
            {
                return string.IsNullOrEmpty(quickKey)
                    ? VosText.L("vos_hall_hint_quick")
                    : VosText.L("vos_hall_hint_quick_key", quickKey);
            }
            if (def.Key.StartsWith("arrows", System.StringComparison.Ordinal))
                return VosText.L("vos_hall_hint_arrows");

            // A slot another mod registered: its name is all we know. Four whole sentences (gear or holder, with or without the
            // owner), so a language can order the words its own way.
            bool gear = def.Kind == SlotKind.Gear;
            if (string.IsNullOrEmpty(def.Owner))
                return VosText.L(gear ? "vos_hall_hint_other_worn_bare" : "vos_hall_hint_other_holds_bare");
            return VosText.L(gear ? "vos_hall_hint_other_worn" : "vos_hall_hint_other_holds", def.Owner);
        }
    }
}
