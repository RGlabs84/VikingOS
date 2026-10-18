using System.Text;
using TMPro;
using UnityEngine;

namespace BarrkUI.HallOfArms
{
    // The ᛊ rune: what your gear gives you, read from the game's own numbers.
    internal static class StatsPage
    {
        private static TextMeshProUGUI _text;

        public static void Toggle()
        {
            RectTransform body = HallPage.Open("stats", "What you wear gives", Refresh);
            if (body == null) { _text = null; return; }
            _text = HallPage.Text(body, 0f, 0f, -0f, 400f, 16f, TextAlignmentOptions.TopLeft, HallPage.Ink(false), "");
            Refresh();
        }

        private static void Refresh()
        {
            Player p = Player.m_localPlayer;
            if (_text == null || p == null) return;

            var sb = new StringBuilder();
            sb.AppendLine($"Armour  <b>{p.GetBodyArmor():0}</b>");
            sb.AppendLine($"Carry  <b>{p.GetInventory().GetTotalWeight():0}</b> of {p.GetMaxCarryWeight():0}");
            sb.AppendLine($"Movement  <b>{Signed(p.GetEquipmentMovementModifier())}</b>");
            sb.AppendLine($"Eitr regeneration  <b>{Signed(p.GetEquipmentEitrRegenModifier())}</b>");
            sb.AppendLine();

            HitData.DamageModifiers mods = p.GetDamageModifiers();
            int shown = 0;
            shown += Line(sb, "Blunt", mods.m_blunt);
            shown += Line(sb, "Slash", mods.m_slash);
            shown += Line(sb, "Pierce", mods.m_pierce);
            shown += Line(sb, "Fire", mods.m_fire);
            shown += Line(sb, "Frost", mods.m_frost);
            shown += Line(sb, "Lightning", mods.m_lightning);
            shown += Line(sb, "Poison", mods.m_poison);
            shown += Line(sb, "Spirit", mods.m_spirit);
            if (shown == 0) sb.AppendLine("No resistances or weaknesses.");
            _text.text = sb.ToString();
        }

        private static string Signed(float fraction)
        {
            float pct = fraction * 100f;
            return (pct >= 0f ? "+" : "") + pct.ToString("0") + "%";
        }

        private static int Line(StringBuilder sb, string name, HitData.DamageModifier mod)
        {
            if (mod == HitData.DamageModifier.Normal) return 0;
            string words = System.Text.RegularExpressions.Regex.Replace(mod.ToString(), "(?<!^)([A-Z])", " $1").ToLowerInvariant();
            sb.AppendLine($"{name}  <b>{words}</b>");
            return 1;
        }
    }
}
