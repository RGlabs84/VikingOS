using System.Text;
using TMPro;
using UnityEngine;

namespace BarrkUI.HallOfArms
{
    // The ᛊ rune: what your gear gives you, read from the game's own numbers.
    internal static class StatsPage
    {
        private static TextMeshProUGUI _text;
        private static string _shown;   // what _text holds: it is only rewritten when the words change (it is auto-sized to its box)

        public static void Toggle()
        {
            RectTransform body = HallPage.Open("stats", VosText.L("vos_hall_page_stats"), Refresh);
            if (body == null) { _text = null; return; }
            _text = HallPage.Text(body, 0f, 0f, -0f, 400f, 16f, TextAlignmentOptions.TopLeft, HallPage.Ink(false), "");
            HallPage.Fit(_text, wrap: true);   // a longer language's lines shrink to stay on the page
            _shown = null;
            Refresh();
        }

        private static void Refresh()
        {
            Player p = Player.m_localPlayer;
            if (_text == null || p == null) return;

            // Every row is one sentence with its values as words ($1, $2), so a language orders them its own way. The values and the
            // damage types' names are the game's (the damage types are its own $inventory_* tokens); the rest is VikingOS's words.
            var sb = new StringBuilder();
            sb.AppendLine(VosText.L("vos_hall_stats_armour", p.GetBodyArmor().ToString("0")));
            sb.AppendLine(VosText.L("vos_hall_stats_carry", p.GetInventory().GetTotalWeight().ToString("0"), p.GetMaxCarryWeight().ToString("0")));
            sb.AppendLine(VosText.L("vos_hall_stats_movement", Signed(p.GetEquipmentMovementModifier())));
            sb.AppendLine(VosText.L("vos_hall_stats_eitr", Signed(p.GetEquipmentEitrRegenModifier())));
            sb.AppendLine();

            HitData.DamageModifiers mods = p.GetDamageModifiers();
            int shown = 0;
            shown += Line(sb, "$inventory_blunt", mods.m_blunt);
            shown += Line(sb, "$inventory_slash", mods.m_slash);
            shown += Line(sb, "$inventory_pierce", mods.m_pierce);
            shown += Line(sb, "$inventory_fire", mods.m_fire);
            shown += Line(sb, "$inventory_frost", mods.m_frost);
            shown += Line(sb, "$inventory_lightning", mods.m_lightning);
            shown += Line(sb, "$inventory_poison", mods.m_poison);
            shown += Line(sb, "$inventory_spirit", mods.m_spirit);
            if (shown == 0) sb.AppendLine(VosText.L("vos_hall_stats_none"));

            string text = sb.ToString();
            if (text == _shown) return;
            _shown = text;
            _text.text = text;
        }

        private static string Signed(float fraction)
        {
            float pct = fraction * 100f;
            return (pct >= 0f ? "+" : "") + pct.ToString("0") + "%";
        }

        // damageToken is the game's own word for the damage type ("$inventory_blunt"): localized by the game, as everywhere else.
        private static int Line(StringBuilder sb, string damageToken, HitData.DamageModifier mod)
        {
            if (mod == HitData.DamageModifier.Normal) return 0;
            sb.AppendLine(VosText.L("vos_hall_stats_resist", Localization.instance.Localize(damageToken), ModifierWord(mod)));
            return 1;
        }

        // The resistance or weakness as a word ("very resistant"): VikingOS's own lower-case words, one key each.
        private static string ModifierWord(HitData.DamageModifier mod)
        {
            switch (mod)
            {
                case HitData.DamageModifier.Resistant: return VosText.L("vos_hall_mod_resistant");
                case HitData.DamageModifier.Weak: return VosText.L("vos_hall_mod_weak");
                case HitData.DamageModifier.Immune: return VosText.L("vos_hall_mod_immune");
                case HitData.DamageModifier.Ignore: return VosText.L("vos_hall_mod_ignore");
                case HitData.DamageModifier.VeryResistant: return VosText.L("vos_hall_mod_veryresistant");
                case HitData.DamageModifier.VeryWeak: return VosText.L("vos_hall_mod_veryweak");
                case HitData.DamageModifier.SlightlyResistant: return VosText.L("vos_hall_mod_slightlyresistant");
                case HitData.DamageModifier.SlightlyWeak: return VosText.L("vos_hall_mod_slightlyweak");
                default: return mod.ToString().ToLowerInvariant();
            }
        }
    }
}
