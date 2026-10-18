using System;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // The pouch on the HUD: the three quick slots with their keys, so a mead is a glance and a key away. Built under the HUD's own root
    // when the HUD wakes, so the layout engine finds it like any HUD element ("Hall of Arms Pouch") and F10 can move and scale it. Shown
    // only while Hall of Arms holds rows for the player.
    internal static class QuickBar
    {
        private const string Name = "Hall of Arms Pouch";
        private const float Cell = 46f, Gap = 6f;

        private static RectTransform _bar;
        private static readonly Image[] _icons = new Image[SlotCells.QuickCount];
        private static readonly TextMeshProUGUI[] _counts = new TextMeshProUGUI[SlotCells.QuickCount];
        private static readonly TextMeshProUGUI[] _keys = new TextMeshProUGUI[SlotCells.QuickCount];

        [HarmonyPatch(typeof(Hud), "Awake")]
        [HarmonyPostfix]
        private static void Hud_Awake_Postfix(Hud __instance)
        {
            try
            {
                Build(__instance);
            }
            catch (Exception ex)
            {
                Log.LogWarning("Hall of Arms: could not build the pouch bar (non-fatal). " + ex.Message);
            }
        }

        private static void Build(Hud hud)
        {
            Transform root = hud.m_rootObject != null ? hud.m_rootObject.transform : null;
            if (root == null) return;
            TMP_Text sample = hud.m_hoverName;

            _bar = NewRect(Name, root);
            _bar.anchorMin = _bar.anchorMax = new Vector2(0f, 1f);
            _bar.pivot = new Vector2(0f, 1f);
            _bar.anchoredPosition = new Vector2(24f, -150f);
            _bar.sizeDelta = new Vector2(SlotCells.QuickCount * (Cell + Gap) - Gap, Cell);

            for (int i = 0; i < SlotCells.QuickCount; i++)
            {
                RectTransform cell = NewRect("VikingOS pouch " + (i + 1), _bar);
                cell.anchorMin = cell.anchorMax = new Vector2(0f, 1f);
                cell.pivot = new Vector2(0f, 1f);
                cell.anchoredPosition = new Vector2(i * (Cell + Gap), 0f);
                cell.sizeDelta = new Vector2(Cell, Cell);
                Image well = cell.gameObject.AddComponent<Image>();
                well.sprite = NorseArt.Socket();
                well.type = Image.Type.Sliced;
                well.raycastTarget = false;

                RectTransform ir = NewRect("VikingOS icon", cell);
                ir.anchorMin = Vector2.zero;
                ir.anchorMax = Vector2.one;
                ir.offsetMin = new Vector2(7f, 7f);
                ir.offsetMax = new Vector2(-7f, -7f);
                _icons[i] = ir.gameObject.AddComponent<Image>();
                _icons[i].preserveAspect = true;
                _icons[i].raycastTarget = false;

                _counts[i] = Text(cell, sample, 13f, TextAlignmentOptions.BottomRight, Color.white, new Vector2(2f, 1f));
                _keys[i] = Text(cell, sample, 11f, TextAlignmentOptions.TopLeft, NorseArt.Gold, new Vector2(4f, 2f));
            }
            _bar.gameObject.SetActive(false);
        }

        // From Plugin.LateUpdate.
        public static void LateUpdate()
        {
            if (_bar == null) return;
            Player p = Player.m_localPlayer;
            bool show = p != null && ArmsEngine.CurrentPlayer == p && ArmsEngine.PlayerBox != null && !p.IsDead()
                        && (Configuration.ConfigManager.hallOfArmsPanel?.Value ?? true);
            if (_bar.gameObject.activeSelf != show) _bar.gameObject.SetActive(show);
            if (!show) return;

            var keys = Configuration.ConfigManager.hallOfArmsQuickKeys;
            for (int i = 0; i < SlotCells.QuickCount; i++)
            {
                ItemDrop.ItemData item = QuickSlots.ItemIn(i);
                Sprite icon = item?.GetIcon();
                _icons[i].sprite = icon;
                _icons[i].enabled = icon != null;
                _counts[i].text = item != null && item.m_shared.m_maxStackSize > 1 ? item.m_stack.ToString() : "";
                _keys[i].text = keys != null && keys[i] != null ? Short(keys[i].Value) : "";
            }
        }

        private static string Short(BepInEx.Configuration.KeyboardShortcut k)
        {
            foreach (KeyCode m in k.Modifiers) if (m == KeyCode.LeftAlt || m == KeyCode.RightAlt) return "Alt " + k.MainKey;
            return k.MainKey.ToString();
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static TextMeshProUGUI Text(Transform parent, TMP_Text sample, float size, TextAlignmentOptions align, Color color, Vector2 inset)
        {
            RectTransform rt = NewRect("VikingOS text", parent);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = inset;
            rt.offsetMax = -inset;
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (sample != null) { t.font = sample.font; t.fontSharedMaterial = sample.fontSharedMaterial; }
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }
    }
}
