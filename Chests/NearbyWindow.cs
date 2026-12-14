// VikingOS's NEARBY-CHESTS BAG, the window (0.13.0): one scrollable bag of every stack in the chests the server allows, with a search bar,
// one cell per kind of item, grouped by type and then by name (the owner's answer "bytype"). A click takes up to a stack from the nearest
// chest holding it (a right-click takes one); a stack dragged from the bag and let go over the window is put back (the nearest allowed
// chest already holding that kind with room, else the nearest with room). A Menus schema v2 window (VosWindow); every word a vos_ token.
using System;
using System.Collections.Generic;
using System.Linq;
using BarrkUI.Configuration;
using BarrkUI.UI;
using HarmonyLib;
using SharedUI;
using UnityEngine;

namespace BarrkUI.Chests
{
    internal static class NearbyWindow
    {
        public const string WindowId = "VikingOS.NearbyChests";
        private static readonly VosWindow Win = new VosWindow(WindowId, DesignSize, () => ConfigManager.nearbyWindowX, () => ConfigManager.nearbyWindowY);

        static NearbyWindow()
        {
            VosWindows.Register(WindowId, () => IsOpen, Close, modal: true, withInventory: true);
        }

        internal static bool IsOpen;
        private static string _search = "";
        private static int _builtVersion = -1;
        private static string _builtSearch = null;
        private static Rect _screenRect;   // the window on the screen, for the drop

        // one cell per kind: the totals across every chest, the group by type
        internal sealed class Cell { internal string Name, Shown; internal int Quality, Variant, Total, Group; internal Sprite Icon; }
        internal static readonly List<Cell> Cells = new List<Cell>();

        // the groups, in order (ItemDrop.ItemData.ItemType)
        internal static readonly string[] GroupKeys = { "vos_nc_group_materials", "vos_nc_group_food", "vos_nc_group_weapons", "vos_nc_group_armour", "vos_nc_group_ammo", "vos_nc_group_tools", "vos_nc_group_trophies", "vos_nc_group_other" };
        internal static int GroupOf(ItemDrop.ItemData.ItemType t)
        {
            switch (t)
            {
                case ItemDrop.ItemData.ItemType.Material: return 0;
                case ItemDrop.ItemData.ItemType.Consumable: return 1;
                case ItemDrop.ItemData.ItemType.OneHandedWeapon: case ItemDrop.ItemData.ItemType.TwoHandedWeapon: case ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft:
                case ItemDrop.ItemData.ItemType.Bow: case ItemDrop.ItemData.ItemType.Torch: return 2;
                case ItemDrop.ItemData.ItemType.Helmet: case ItemDrop.ItemData.ItemType.Chest: case ItemDrop.ItemData.ItemType.Legs: case ItemDrop.ItemData.ItemType.Shoulder:
                case ItemDrop.ItemData.ItemType.Shield: case ItemDrop.ItemData.ItemType.Utility: return 3;
                case ItemDrop.ItemData.ItemType.Ammo: case ItemDrop.ItemData.ItemType.AmmoNonEquipable: return 4;
                case ItemDrop.ItemData.ItemType.Tool: return 5;
                case ItemDrop.ItemData.ItemType.Trophy: return 6;
                default: return 7;
            }
        }

        internal static void Toggle() { if (IsOpen) Close(); else Open(); }

        internal static void Open()
        {
            if (!SessionState.IsLive || Player.m_localPlayer == null) return;
            IsOpen = true;
            _builtVersion = -1;
            Win.Open();
        }

        internal static void Close()
        {
            IsOpen = false;
            Win.Close();
        }

        // every frame (Plugin.Update): the refresh runs only while the window is open
        internal static void Update()
        {
            if (!IsOpen) return;
            if (!SessionState.IsLive || Player.m_localPlayer == null || !InventoryGui.IsVisible()) { Close(); return; }
            NearbyClient.Tick();
        }

        internal static void Rebuild()
        {
            if (_builtVersion == NearbyClient.Version && _builtSearch == _search) return;
            _builtVersion = NearbyClient.Version; _builtSearch = _search;
            Cells.Clear();
            var byKind = new Dictionary<string, Cell>();
            string find = _search.Trim().ToLowerInvariant();
            foreach (NearbyClient.Chest c in NearbyClient.Chests.Values)
                foreach (ItemDrop.ItemData i in c.Items)
                {
                    string key = i.m_shared.m_name + "|" + i.m_quality + "|" + i.m_variant;
                    if (!byKind.TryGetValue(key, out Cell cell))
                    {
                        string shown = Localization.instance.Localize(i.m_shared.m_name);
                        if (find.Length > 0 && !shown.ToLowerInvariant().Contains(find)) continue;
                        cell = new Cell { Name = i.m_shared.m_name, Shown = shown + (i.m_quality > 1 ? " ★" + i.m_quality : ""), Quality = i.m_quality, Variant = i.m_variant,
                                          Group = GroupOf(i.m_shared.m_itemType), Icon = i.GetIcon() };
                        byKind[key] = cell;
                    }
                    cell.Total += i.m_stack;
                }
            Cells.AddRange(byKind.Values.OrderBy(c => c.Group).ThenBy(c => c.Shown, StringComparer.CurrentCultureIgnoreCase));
        }

        private static Vector2 DesignSize() => new Vector2(Mathf.Min(GiltFrameTheme.S(560f), Screen.width * 0.6f), Mathf.Min(GiltFrameTheme.S(560f), Screen.height * 0.8f));

        // OnGUI
        internal static void Draw()
        {
            if (!IsOpen) return;
            Rebuild();
            string status = NearbyClient.Status;
            if (Win.Draw(VosText.L("vos_nc_title"), Header, Body, status)) Close();
            _screenRect = Win.Rect;
        }

        private static void Header()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(VosText.L("vos_nc_search"), GUILayout.ExpandWidth(false));
            GUI.SetNextControlName("VikingOS.NearbyChests.Search");
            _search = GUILayout.TextField(_search ?? "", 40, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            int chests = NearbyClient.Ids.Count;
            GUILayout.Label(!NearbyClient.Answered ? VosText.L("vos_nc_asking")
                : !NearbyClient.ServerOn ? VosText.L("vos_nc_off")
                : VosText.L("vos_nc_summary", chests, Mathf.RoundToInt(NearbyClient.ServerRange), Cells.Count));
        }

        private static void Body()
        {
            if (!NearbyClient.ServerOn) return;
            if (Cells.Count == 0) { GUILayout.Label(VosText.L(_search.Length > 0 ? "vos_nc_nothing_found" : "vos_nc_empty")); return; }
            float cell = GiltFrameTheme.S(64f);
            int perRow = Mathf.Max(1, Mathf.FloorToInt((Win.Rect.width - GiltFrameTheme.S(60f)) / (cell + 4f)));
            int group = -1, col = 0;
            bool rowOpen = false;
            foreach (Cell c in Cells)
            {
                if (c.Group != group)
                {
                    if (rowOpen) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); rowOpen = false; }
                    group = c.Group; col = 0;
                    GUILayout.Label(VosText.L(GroupKeys[group]));
                }
                if (!rowOpen) { GUILayout.BeginHorizontal(); rowOpen = true; }
                string tip = VosText.L("vos_nc_cell_tip", c.Shown, c.Total);
                Rect r = GUILayoutUtility.GetRect(new GUIContent("", tip), GUI.skin.button, GUILayout.Width(cell), GUILayout.Height(cell));
                GUI.enabled = NearbyClient.CanMove;
                if (GUI.Button(r, VosWindow.Tip("", tip)))
                    NearbyClient.Take(c.Name, c.Quality, c.Variant, Event.current.button == 1);
                GUI.enabled = true;
                if (Event.current.type == EventType.Repaint)
                {
                    if (c.Icon != null && c.Icon.texture != null)
                    {
                        Rect tr = c.Icon.textureRect;
                        var uv = new Rect(tr.x / c.Icon.texture.width, tr.y / c.Icon.texture.height, tr.width / c.Icon.texture.width, tr.height / c.Icon.texture.height);
                        GUI.DrawTextureWithTexCoords(new Rect(r.x + 6f, r.y + 4f, r.width - 12f, r.height - 12f), c.Icon.texture, uv);
                    }
                    GUI.Label(new Rect(r.x, r.yMax - GiltFrameTheme.S(20f), r.width - 4f, GiltFrameTheme.S(20f)), c.Total.ToString(), CountStyle());
                }
                if (++col >= perRow) { GUILayout.EndHorizontal(); rowOpen = false; col = 0; }
            }
            if (rowOpen) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); }
            GUILayout.Space(GiltFrameTheme.S(6f));
            GUILayout.Label(VosText.L("vos_nc_put_hint"));
        }

        private static GUIStyle _count;
        private static GUIStyle CountStyle()
        {
            if (_count == null) _count = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
            _count.fontSize = Mathf.RoundToInt(GiltFrameTheme.S(13f));
            return _count;
        }

        // a stack from the bag let go over the window: put back (InventoryGui.OnDropOutside, as the chat and trade windows take theirs)
        [HarmonyPatch(typeof(InventoryGui), "OnDropOutside")]
        internal static class DropPatch
        {
            private static bool Prefix(InventoryGui __instance)
            {
                try
                {
                    if (!IsOpen || __instance == null || __instance.m_dragItem == null || __instance.m_dragInventory != Player.m_localPlayer?.GetInventory()) return true;
                    Vector2 m = Input.mousePosition;
                    var gui = new Vector2(m.x, Screen.height - m.y);
                    if (!_screenRect.Contains(gui)) return true;
                    ItemDrop.ItemData item = __instance.m_dragItem;
                    __instance.SetupDragItem(null, null, 1);   // vanilla's own drag-cancel: the item stays where it is
                    NearbyClient.Put(item);
                    return false;
                }
                catch (Exception e) { Plugin.Log.LogWarning("[nearby chests] drop: " + e.Message); return true; }
            }
        }
    }
}
