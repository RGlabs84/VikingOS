using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // The ᚹ rune: wear one item and show another. A look is only the picture: the real item, its armour and its effects stay. It works
    // by handing the game a different item to DRAW for that slot (VisEquipment's own setters, which also tell every other player through
    // the network), so everyone sees the look, with or without VikingOS. A helm or cape can also be hidden.
    //
    // Pick a look by carrying an item (pick it up in the inventory) and pressing "Take the look" on that row. Saved with the character.
    internal static class Wardrobe
    {
        private const string Key = "VikingOS.Looks";
        private const string Hidden = "-";

        // The helm's one-click toggle (the eye on its socket), kept apart from its look so that showing the helmet again brings back the
        // look that was chosen. Stored beside the looks under a name that is no slot's.
        private const string HelmOff = "helm.hidden";

        private sealed class Row
        {
            // Label is the slot's English name, the fallback only: what the page shows is the slot's own display name (SlotDef.DisplayLabel).
            public string Slot, Label;
            public ItemDrop.ItemData.ItemType Type;
            public bool CanHide;
            public Image Icon;
            public TextMeshProUGUI Note;
            public Button Take;
        }

        private static readonly Row[] _rows =
        {
            new Row { Slot = "helm", Label = "Helm", Type = ItemDrop.ItemData.ItemType.Helmet, CanHide = true },
            new Row { Slot = "chest", Label = "Chest", Type = ItemDrop.ItemData.ItemType.Chest },
            new Row { Slot = "legs", Label = "Legs", Type = ItemDrop.ItemData.ItemType.Legs },
            new Row { Slot = "cape", Label = "Cape", Type = ItemDrop.ItemData.ItemType.Shoulder, CanHide = true }
        };

        // ---- the page -------------------------------------------------------------------------------------------------------------

        public static void Toggle()
        {
            RectTransform body = HallPage.Open("wardrobe", VosText.L("vos_hall_page_wardrobe"), Refresh);
            if (body == null) return;
            HallPage.Fit(HallPage.Text(body, 0f, 0f, -0f, 40f, 13f, TextAlignmentOptions.TopLeft, HallPage.Ink(false),
                VosText.L("vos_hall_wardrobe_intro")), wrap: true);
            for (int i = 0; i < _rows.Length; i++)
            {
                Row r = _rows[i];
                float y = 46f + i * 74f;
                r.Icon = HallPage.Icon(body, 0f, y, 54f);
                SlotDef slot = SlotRegistry.Get(r.Slot);
                HallPage.Fit(HallPage.Text(body, 64f, y, 120f, 22f, 16f, TextAlignmentOptions.Left, HallPage.Ink(true), slot != null ? slot.DisplayLabel : r.Label), wrap: false);
                r.Note = HallPage.Text(body, 64f, y + 22f, -0f, 18f, 12f, TextAlignmentOptions.Left, HallPage.Ink(false), "");
                HallPage.Fit(r.Note, wrap: false);
                Row captured = r;
                // The object names stay the English words (the last argument); the buttons read in the player's language.
                r.Take = HallPage.Button(body, 64f, y + 40f, 96f, 24f, VosText.L("vos_hall_wardrobe_take"), () => TakeCarried(captured), "Take the look");
                if (r.CanHide) HallPage.Button(body, 166f, y + 40f, 52f, 24f, VosText.L("vos_hall_wardrobe_hide"), () => Set(captured.Slot, Hidden), "Hide");
                HallPage.Button(body, r.CanHide ? 224f : 166f, y + 40f, 52f, 24f, VosText.L("vos_hall_clear"), () => ClearRow(captured), "Clear");
            }
            Refresh();
        }

        private static void Refresh()
        {
            ItemDrop.ItemData carried = InventoryGui.instance != null && InventoryGui.instance.m_dragGo != null ? InventoryGui.instance.m_dragItem : null;
            foreach (Row r in _rows)
            {
                if (r.Icon == null) continue;
                string look = r.Slot == "helm" && HelmHidden ? Hidden : Get(r.Slot);
                Sprite icon = null;
                if (!string.IsNullOrEmpty(look) && look != Hidden)
                {
                    GameObject prefab = ObjectDB.instance?.GetItemPrefab(look);
                    icon = prefab != null ? prefab.GetComponent<ItemDrop>()?.m_itemData.GetIcon() : null;
                }
                r.Icon.sprite = icon;
                r.Icon.enabled = icon != null;
                string note = look == null ? VosText.L("vos_hall_wardrobe_as_worn") : look == Hidden ? VosText.L("vos_hall_wardrobe_hidden") : Localization.instance.Localize(NameOf(look));
                if (r.Note.text != note) r.Note.text = note;   // auto-sized to its line: only touched when the words change
                r.Take.interactable = carried != null && carried.m_shared.m_itemType == r.Type;
            }
        }

        private static void TakeCarried(Row r)
        {
            ItemDrop.ItemData carried = InventoryGui.instance != null && InventoryGui.instance.m_dragGo != null ? InventoryGui.instance.m_dragItem : null;
            if (carried?.m_dropPrefab == null || carried.m_shared.m_itemType != r.Type) return;
            Set(r.Slot, carried.m_dropPrefab.name);
            if (r.Slot == "helm") Set(HelmOff, null);   // a look just chosen is meant to be seen
        }

        private static void ClearRow(Row r)
        {
            Set(r.Slot, null);
            if (r.Slot == "helm") Set(HelmOff, null);
        }

        private static string NameOf(string prefab)
        {
            GameObject go = ObjectDB.instance?.GetItemPrefab(prefab);
            return go != null ? go.GetComponent<ItemDrop>()?.m_itemData.m_shared.m_name ?? prefab : prefab;
        }

        // ---- the looks, saved with the character -------------------------------------------------------------------------------------

        private static Dictionary<string, string> Looks(Player p)
        {
            var looks = new Dictionary<string, string>(StringComparer.Ordinal);
            if (p == null || !p.m_customData.TryGetValue(Key, out string text) || string.IsNullOrEmpty(text)) return looks;
            foreach (string part in text.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq > 0) looks[part.Substring(0, eq)] = part.Substring(eq + 1);
            }
            return looks;
        }

        public static string Get(string slot)
        {
            Dictionary<string, string> looks = Looks(Player.m_localPlayer);
            return looks.TryGetValue(slot, out string look) ? look : null;
        }

        public static bool HelmHidden => Get(HelmOff) != null || Get("helm") == Hidden;

        // Both ways of hiding are undone by showing: the toggle's own mark, and the Hide button's on the Wardrobe page.
        public static void ToggleHelm()
        {
            bool hidden = HelmHidden;
            if (hidden && Get("helm") == Hidden) Set("helm", null);
            Set(HelmOff, hidden ? null : "1");
        }

        // A prefab name, Hidden, or null to show what is worn.
        public static void Set(string slot, string look)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            Dictionary<string, string> looks = Looks(p);
            if (look == null) looks.Remove(slot); else looks[slot] = look;
            var sb = new StringBuilder();
            foreach (var kv in looks) { if (sb.Length > 0) sb.Append(';'); sb.Append(kv.Key).Append('=').Append(kv.Value); }
            if (sb.Length == 0) p.m_customData.Remove(Key); else p.m_customData[Key] = sb.ToString();
            p.SetupEquipment();   // redraws the gear, through the patches below
        }

        // ---- drawing: the game's own setters, handed the look instead of the worn item -------------------------------------------------

        private static bool Mine(VisEquipment vis)
        {
            // With AzuEPI installed, VikingOS only skins: AzuEPI's own vanity is the one in charge.
            if (!ArmsEngine.Wanted) return false;
            Player p = Player.m_localPlayer;
            return p != null && vis != null && ReferenceEquals(p.m_visEquipment, vis);
        }

        // The hash to draw for a slot: unchanged when nothing is worn there (a look never puts clothes on an empty slot) or no look is set.
        private static int Swap(string slot, int itemHash)
        {
            if (itemHash == 0) return 0;
            if (slot == "helm" && Get(HelmOff) != null) return 0;
            string look = Get(slot);
            if (look == null) return itemHash;
            if (look == Hidden) return 0;
            return ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab(look) != null ? look.GetStableHashCode() : itemHash;
        }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetHelmetItem))]
        [HarmonyPrefix]
        private static void Helmet(VisEquipment __instance, ref int itemHash) { if (Mine(__instance)) itemHash = Swap("helm", itemHash); }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetChestItem))]
        [HarmonyPrefix]
        private static void Chest(VisEquipment __instance, ref int itemHash) { if (Mine(__instance)) itemHash = Swap("chest", itemHash); }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetLegItem))]
        [HarmonyPrefix]
        private static void Legs(VisEquipment __instance, ref int itemHash) { if (Mine(__instance)) itemHash = Swap("legs", itemHash); }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetShoulderItem))]
        [HarmonyPrefix]
        private static void Cape(VisEquipment __instance, ref int itemHash, ref int variant)
        {
            if (!Mine(__instance)) return;
            int swapped = Swap("cape", itemHash);
            if (swapped != itemHash) variant = 0;   // the look's own first variant
            itemHash = swapped;
        }
    }
}
