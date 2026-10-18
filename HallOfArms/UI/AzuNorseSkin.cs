using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // With AzuExtendedPlayerInventory installed, VikingOS steps out of its way and only skins (the user, 2026-10-18). This dresses AzuEPI's
    // own panel in the Norse look: the oak and iron background, the stave doorway round its character preview, and a rune on each of its
    // slots. It moves nothing, calls nothing of AzuEPI's, and finds its objects by name the way Skin/PaperdollSkin does. In VALtima,
    // where the UO art is on, PaperdollSkin's leather dressing is the look instead, and this stays out.
    //
    // Everything it adds is a child named "VikingOS ...", and the one sprite it swaps is put back, when the look is off or AzuEPI rebuilds.
    internal static class AzuNorseSkin
    {
        private const string PanelName = "AzuEPI_PlayerBkg";
        private const string PreviewName = "AzuEPI_PlayerPreview";
        private const string SlotPrefix = "AzuEPI_Slot_";
        private const string Mark = "VikingOS norse";

        private static Image _panelImage;
        private static Sprite _panelSprite;
        private static Image.Type _panelType;
        private static readonly List<GameObject> _added = new List<GameObject>();
        private static float _nextSearch;
        private static bool _applied;

        private static bool Wanted =>
            RunMode.HasUI && ArmsEngine.AzuEpiInstalled && !Skin.UoArtSkin.Enabled
            && (Configuration.ConfigManager.hallOfArmsLook?.Value ?? HallLook.Auto) != HallLook.Leather
            && (Configuration.ConfigManager.hallOfArmsPanel?.Value ?? true);

        public static void LateUpdate()
        {
            try
            {
                InventoryGui gui = InventoryGui.instance;
                if (gui == null) return;
                if (!Wanted)
                {
                    if (_applied) Restore();
                    return;
                }
                if (!InventoryGui.IsVisible()) return;

                // AzuEPI rebuilds its panel with the inventory; a destroyed panel image means start again.
                if (_applied && _panelImage == null) { _added.Clear(); _applied = false; }
                if (_applied || Time.time < _nextSearch) return;
                _nextSearch = Time.time + 0.5f;
                Apply(gui.m_inventoryRoot);
            }
            catch (Exception ex)
            {
                Log.LogWarning("Hall of Arms: the Norse skin over AzuEPI failed; AzuEPI's own look stays (non-fatal). " + ex.Message);
                Restore();
                _nextSearch = Time.time + 5f;
            }
        }

        private static void Apply(Transform root)
        {
            if (root == null) return;
            Transform panel = Find(root, PanelName);
            if (panel == null) return;

            Image img = panel.GetComponent<Image>();
            if (img != null)
            {
                _panelImage = img;
                _panelSprite = img.sprite;
                _panelType = img.type;
                img.sprite = NorseArt.Panel();
                img.type = Image.Type.Sliced;
            }

            Transform preview = Find(root, PreviewName);
            if (preview != null && preview.Find(Mark + " doorway") == null)
            {
                Image frame = Add(preview, Mark + " doorway", NorseArt.Doorway());
                Stretch(frame.rectTransform, -6f);
            }

            foreach (Transform slot in FindAll(root, SlotPrefix))
            {
                if (slot.Find(Mark + " rune") != null) continue;
                char rune = RuneFor(slot.name.Substring(SlotPrefix.Length));
                if (rune == '\0') continue;
                Image r = Add(slot, Mark + " rune", NorseArt.Rune(rune, 32));
                RectTransform rt = r.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(2f, -1f);
                rt.sizeDelta = new Vector2(16f, 16f);
            }
            _applied = true;
        }

        public static void Restore()
        {
            if (_panelImage != null)
            {
                _panelImage.sprite = _panelSprite;
                _panelImage.type = _panelType;
            }
            foreach (GameObject go in _added) if (go != null) UnityEngine.Object.Destroy(go);
            _added.Clear();
            _panelImage = null;
            _applied = false;
        }

        // AzuEPI names a slot by its display name; the rune follows the word. "Backpack" is tested before "Back".
        private static char RuneFor(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("helm")) return 'ᚺ';
            if (n.Contains("chest")) return 'ᛒ';
            if (n.Contains("leg")) return 'ᛚ';
            if (n.Contains("backpack") || n.Contains("bag")) return 'ᛈ';
            if (n.Contains("back") || n.Contains("cape") || n.Contains("shoulder")) return 'ᚲ';
            if (n.Contains("util") || n.Contains("belt")) return 'ᛗ';
            if (n.Contains("trinket")) return 'ᛃ';
            if (n.Contains("wish")) return 'ᚠ';
            if (n.Contains("demist") || n.Contains("wisp")) return 'ᛋ';
            if (n.Contains("neck")) return 'ᚾ';
            if (n.Contains("finger") || n.Contains("ring")) return 'ᚱ';
            if (n.Contains("quiver")) return 'ᛇ';
            return '\0';
        }

        private static Image Add(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            _added.Add(go);
            return img;
        }

        private static void Stretch(RectTransform rt, float outset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(outset, outset);
            rt.offsetMax = new Vector2(-outset, -outset);
        }

        private static Transform Find(Transform root, string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(root);
            int visited = 0;
            while (stack.Count > 0 && visited++ < 6000)
            {
                Transform t = stack.Pop();
                if (t.name == name) return t;
                for (int i = 0; i < t.childCount; i++) stack.Push(t.GetChild(i));
            }
            return null;
        }

        private static List<Transform> FindAll(Transform root, string prefix)
        {
            var found = new List<Transform>();
            var stack = new Stack<Transform>();
            stack.Push(root);
            int visited = 0;
            while (stack.Count > 0 && visited++ < 6000)
            {
                Transform t = stack.Pop();
                if (t.name.StartsWith(prefix, StringComparison.Ordinal)) found.Add(t);
                for (int i = 0; i < t.childCount; i++) stack.Push(t.GetChild(i));
            }
            return found;
        }
    }
}
