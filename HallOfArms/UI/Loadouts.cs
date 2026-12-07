using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.HallOfArms
{
    // The ᛚ rune: five sets of gear, saved with the character. "Keep" remembers what is in every slot now; "Wear" puts that set back on
    // from your inventory. Nothing is ever made: a set only moves items you carry, and says what it could not find.
    internal static class Loadouts
    {
        private const string Key = "VikingOS.Loadouts";
        private static readonly string[] Names = { "Raid", "Hunt", "Forge", "Voyage", "Feast" };

        // The same five sets' names as a player reads them (9L), one key each, in the order of Names. Names itself stays as it is:
        // it is the English id (and readme_gen.py counts the sets from it).
        private static readonly string[] NameKeys =
        {
            "vos_hall_loadout_raid", "vos_hall_loadout_hunt", "vos_hall_loadout_forge", "vos_hall_loadout_voyage", "vos_hall_loadout_feast"
        };

        private static string SetName(int index) => VosText.L(NameKeys[index]);

        // One remembered item: enough to find the same one again (prefab, quality, variant, who made it).
        private struct Remembered
        {
            public string Prefab;
            public int Quality, Variant;
            public long Crafter;

            public string Format() => $"{Prefab}:{Quality}:{Variant}:{Crafter}";

            public static bool TryParse(string text, out Remembered r)
            {
                r = default;
                string[] p = text.Split(':');
                if (p.Length < 4 || string.IsNullOrEmpty(p[0])) return false;
                r.Prefab = p[0];
                int.TryParse(p[1], out r.Quality);
                int.TryParse(p[2], out r.Variant);
                long.TryParse(p[3], out r.Crafter);
                return true;
            }

            public int Match(ItemDrop.ItemData item)
            {
                if (item?.m_dropPrefab == null || item.m_dropPrefab.name != Prefab) return 0;
                int score = 1;
                if (item.m_quality == Quality) score += 4;
                if (item.m_variant == Variant) score += 2;
                if (item.m_crafterID == Crafter) score += 1;
                return score;
            }
        }

        private static readonly TextMeshProUGUI[] _summaries = new TextMeshProUGUI[5];

        // ---- the page -------------------------------------------------------------------------------------------------------------

        public static void Toggle()
        {
            RectTransform body = HallPage.Open("loadouts", VosText.L("vos_hall_page_loadouts"), Refresh);
            if (body == null) return;
            HallPage.Fit(HallPage.Text(body, 0f, 0f, -0f, 36f, 13f, TextAlignmentOptions.TopLeft, HallPage.Ink(false),
                VosText.L("vos_hall_loadouts_intro")), wrap: true);
            for (int i = 0; i < Names.Length; i++)
            {
                int index = i;
                float y = 40f + i * 60f;
                HallPage.Fit(HallPage.Text(body, 0f, y, 120f, 22f, 17f, TextAlignmentOptions.Left, HallPage.Ink(true), SetName(i)), wrap: false);
                _summaries[i] = HallPage.Text(body, 0f, y + 22f, -0f, 16f, 12f, TextAlignmentOptions.Left, HallPage.Ink(false), "");
                HallPage.Fit(_summaries[i], wrap: false);
                // The object names stay the English words (the last argument); the buttons read in the player's language.
                HallPage.Button(body, -168f, y + 2f, 50f, 24f, VosText.L("vos_hall_loadouts_keep"), () => Keep(index), "Keep");
                HallPage.Button(body, -114f, y + 2f, 50f, 24f, VosText.L("vos_hall_loadouts_wear"), () => Wear(index), "Wear");
                HallPage.Button(body, -60f, y + 2f, 44f, 24f, VosText.L("vos_hall_clear"), () => Save(index, null), "Clear");
            }
            Refresh();
        }

        private static void Refresh()
        {
            List<Dictionary<string, Remembered>> sets = Load(Player.m_localPlayer);
            for (int i = 0; i < _summaries.Length; i++)
            {
                if (_summaries[i] == null) continue;
                Dictionary<string, Remembered> set = sets[i];
                string summary = set == null || set.Count == 0 ? VosText.L("vos_hall_loadouts_empty") : VosText.Count("vos_hall_loadouts_items", set.Count);
                if (_summaries[i].text != summary) _summaries[i].text = summary;   // auto-sized to its line: only touched when the words change
            }
        }

        // ---- keep and wear ----------------------------------------------------------------------------------------------------------

        private static void Keep(int index)
        {
            Player p = Player.m_localPlayer;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            if (p == null || box == null) return;
            var set = new Dictionary<string, Remembered>(StringComparer.Ordinal);
            foreach (SlotDef def in SlotRegistry.All)
            {
                if (!box.Cells.TryGet(def.Key, out int cell)) continue;
                Vector2i pos = box.PosOf(cell);
                ItemDrop.ItemData item = p.GetInventory().GetItemAt(pos.x, pos.y);
                if (item?.m_dropPrefab == null) continue;
                set[def.Key] = new Remembered { Prefab = item.m_dropPrefab.name, Quality = item.m_quality, Variant = item.m_variant, Crafter = item.m_crafterID };
            }
            Save(index, set);
            p.Message(MessageHud.MessageType.TopLeft, VosText.Count("vos_hall_loadouts_kept", set.Count, SetName(index)));
        }

        private static void Wear(int index)
        {
            Player p = Player.m_localPlayer;
            if (p == null || ArmsEngine.PlayerBox == null) return;
            Dictionary<string, Remembered> set = Load(p)[index];
            if (set == null || set.Count == 0) { p.Message(MessageHud.MessageType.Center, VosText.L("vos_hall_loadouts_isempty", SetName(index))); return; }

            Inventory inv = p.GetInventory();
            var used = new HashSet<ItemDrop.ItemData>();
            var missing = new List<string>();
            int moved = 0;
            foreach (var kv in set)
            {
                SlotDef def = SlotRegistry.Get(kv.Key);
                if (def == null || !SlotRegistry.IsAvailable(def)) continue;
                ItemDrop.ItemData best = inv.GetAllItems()
                    .Where(i => !used.Contains(i))
                    .Select(i => (item: i, score: kv.Value.Match(i)))
                    .Where(t => t.score > 0)
                    .OrderByDescending(t => t.score)
                    .Select(t => t.item)
                    .FirstOrDefault();
                if (best == null) { missing.Add(kv.Value.Prefab); continue; }
                used.Add(best);

                if (def.Kind == SlotKind.Gear)
                {
                    if (!p.IsItemEquiped(best) && p.EquipItem(best)) moved++;   // the keeper moves it into its slot
                }
                else if (ArmsEngine.PlaceInSlot(inv, best, def.Key)) moved++;
            }
            ArmsEngine.MarkDirty();
            // One whole sentence either way (a language orders the words itself): the item names are localized and put in as a list word.
            string text = missing.Count > 0
                ? VosText.L("vos_hall_loadouts_worn_missing", moved, missing.Count, SetName(index),
                    string.Join(", ", missing.Take(4).Select(Pretty)) + (missing.Count > 4 ? "..." : ""))
                : VosText.Count("vos_hall_loadouts_worn", moved, SetName(index));
            p.Message(MessageHud.MessageType.TopLeft, text);
        }

        private static string Pretty(string prefab)
        {
            GameObject go = ObjectDB.instance?.GetItemPrefab(prefab);
            string token = go != null ? go.GetComponent<ItemDrop>()?.m_itemData.m_shared.m_name : null;
            return token != null ? Localization.instance.Localize(token) : prefab;
        }

        // ---- saved with the character: one line per set, "slot=prefab:quality:variant:crafter;..." -------------------------------------

        private static List<Dictionary<string, Remembered>> Load(Player p)
        {
            var sets = new List<Dictionary<string, Remembered>>();
            string[] lines = p != null && p.m_customData.TryGetValue(Key, out string text) ? text.Split('\n') : new string[0];
            for (int i = 0; i < Names.Length; i++)
            {
                var set = new Dictionary<string, Remembered>(StringComparer.Ordinal);
                if (i < lines.Length)
                {
                    foreach (string part in lines[i].Split(';'))
                    {
                        int eq = part.IndexOf('=');
                        if (eq > 0 && Remembered.TryParse(part.Substring(eq + 1), out Remembered r)) set[part.Substring(0, eq)] = r;
                    }
                }
                sets.Add(set);
            }
            return sets;
        }

        private static void Save(int index, Dictionary<string, Remembered> set)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            List<Dictionary<string, Remembered>> sets = Load(p);
            sets[index] = set ?? new Dictionary<string, Remembered>();
            var sb = new StringBuilder();
            for (int i = 0; i < sets.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(string.Join(";", sets[i].Select(kv => kv.Key + "=" + kv.Value.Format())));
            }
            p.m_customData[Key] = sb.ToString();
        }
    }
}
