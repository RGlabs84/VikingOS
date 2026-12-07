using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.HallOfArms
{
    // One page at a time over the figure in the doorway: Stats, Wardrobe, Loadouts. Its rune stone opens it, the same stone (or the
    // close mark) shuts it. A page is built when it opens and refreshed every frame the panel is drawn. The Compact arrangement has
    // no figure: there the page opens in a box of the same size hanging off the panel (HallOfArmsPanel.OpenPageHost).
    internal static class HallPage
    {
        private static string _id;
        private static RectTransform _root;
        private static Action _refresh;

        // The language the open page's words were built in (9L). A page is built when it opens, and its rows and buttons are text built
        // once, so a language change closes it (Refresh): the player opens it again and it is built in the new language.
        private static string _language;

        public static bool IsOpen(string id) => _id == id && _root != null;

        // The page's body to fill, or null when this call closed it (it was open) or there is nowhere to open it. The title comes in
        // already in the player's language.
        public static RectTransform Open(string id, string title, Action refresh)
        {
            if (IsOpen(id)) { Close(); return null; }
            Close();
            RectTransform host = HallOfArmsPanel.OpenPageHost();
            if (host == null)
            {
                Player.m_localPlayer?.Message(MessageHud.MessageType.Center, VosText.L("vos_hall_msg_open_first", HallOfArmsWindow.KeyName()));
                return null;
            }

            _root = Rect("VikingOS page", host);
            Stretch(_root, 0f);
            Image bg = _root.gameObject.AddComponent<Image>();
            bg.sprite = HallOfArmsPanel.Leather ? null : NorseArt.Panel();
            bg.type = Image.Type.Sliced;
            bg.color = HallOfArmsPanel.Leather ? new Color(0.91f, 0.85f, 0.7f, 0.97f) : new Color(1f, 1f, 1f, 0.97f);
            bg.raycastTarget = true;

            TextMeshProUGUI t = Text(_root, 16f, 12f, -64f, 26f, 19f, TextAlignmentOptions.Left, Ink(true), title.ToUpperInvariant());
            t.characterSpacing = 6f;
            // The close mark is a glyph, not a word: "x" in every language. It gets the game's own tooltip, as the panel's other controls do.
            Button x = Button(_root, -46f, 10f, 30f, 26f, "x", Close);
            HallOfArmsPanel.Tooltip(x.gameObject, VosText.L("vos_hall_page_close"), VosText.L("vos_hall_page_close_tip"));

            RectTransform body = Rect("VikingOS page body", _root);
            Stretch(body, 0f);
            body.offsetMin = new Vector2(16f, 14f);
            body.offsetMax = new Vector2(-16f, -46f);

            _id = id;
            _refresh = refresh;
            _language = VosText.Language;
            Refresh();
            return body;
        }

        public static void Close()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
            _root = null;
            _id = null;
            _refresh = null;
        }

        public static void Refresh()
        {
            if (_root == null) { _id = null; return; }
            if (_language != VosText.Language) { Close(); return; }   // built in another language: closed, to be opened again in this one
            try { _refresh?.Invoke(); }
            catch (Exception ex) { Plugin.Log.LogError($"Hall of Arms: the {_id} page failed (closed). " + ex); Close(); }
        }

        // ---- builders, in page units: x and y from the top-left; a negative x counts from the right edge -----------------------------

        public static Color Ink(bool strong) =>
            HallOfArmsPanel.Leather ? (strong ? new Color(0.23f, 0.16f, 0.09f) : new Color(0.38f, 0.28f, 0.18f))
                                    : (strong ? NorseArt.Gold : NorseArt.Bone);

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            bool fromRight = x < 0f;
            rt.anchorMin = rt.anchorMax = new Vector2(fromRight ? 1f : 0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static TextMeshProUGUI Text(Transform parent, float x, float y, float w, float h, float size, TextAlignmentOptions align, Color color, string text)
        {
            RectTransform rt = Rect("VikingOS text", parent);
            if (w <= 0f)
            {
                // Zero or a negative width means "to the right edge, minus this" (callers write -0f, which is not < 0).
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(x, -y);
                rt.sizeDelta = new Vector2(w - x, h);
            }
            else Place(rt, x, y, w, h);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (HallOfArmsPanel.Font != null) t.font = HallOfArmsPanel.Font;
            if (HallOfArmsPanel.FontMaterial != null) t.fontSharedMaterial = HallOfArmsPanel.FontMaterial;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.text = text;
            return t;
        }

        public static Image Icon(Transform parent, float x, float y, float size)
        {
            RectTransform rt = Rect("VikingOS icon", parent);
            Place(rt, x, y, size, size);
            Image well = rt.gameObject.AddComponent<Image>();
            well.sprite = NorseArt.Socket();
            well.type = Image.Type.Sliced;
            well.raycastTarget = false;
            RectTransform irt = Rect("VikingOS icon item", rt);
            Stretch(irt, size * 0.12f);
            Image icon = irt.gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;
            return icon;
        }

        // A text that must stay inside the box it was given (9L: German and Russian run about 30% longer than English). It is the
        // size it was made at while it fits, and shrinks to min only when it does not; wrap says whether a long line may break (a
        // paragraph) or must shrink to stay on one line (a label, a button).
        public static void Fit(TextMeshProUGUI t, bool wrap, float min = 9f)
        {
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = Mathf.Min(min, t.fontSize);
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        }

        // name is the English word the object is called by (the layout engine and the test driver find it by that); label is what
        // the player reads and is in their language. With no name, the object is named after its label.
        public static Button Button(Transform parent, float x, float y, float w, float h, string label, Action onClick, string name = null)
        {
            RectTransform rt = Rect("VikingOS button " + (name ?? label), parent);
            Place(rt, x, y, w, h);
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = HallOfArmsPanel.Leather ? null : NorseArt.Socket();
            bg.type = Image.Type.Sliced;
            bg.color = HallOfArmsPanel.Leather ? new Color(0.38f, 0.25f, 0.14f, 1f) : Color.white;
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => onClick());
            TextMeshProUGUI t = Text(rt, 0f, 0f, w, h, Mathf.Min(14f, h * 0.55f), TextAlignmentOptions.Center, HallOfArmsPanel.Leather ? new Color(0.95f, 0.9f, 0.78f) : NorseArt.Bone, label);
            Fit(t, wrap: false, min: 8f);   // the word shrinks to its button in a longer language
            return b;
        }
    }
}
