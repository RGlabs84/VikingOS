using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.Skin
{
    // The character preview of AzuExtendedPlayerInventory (AzuEPI), dressed in the UO paperdoll frame.
    //
    // AzuEPI builds the preview itself (2.6.1, UIBuilder): a masked box named AzuEPI_PlayerPreview with a dark translucent
    // backdrop, a RawImage of the character named AzuEPI_PlayerPreviewImg inside it, and the name, a copy of the info panel's
    // title named AzuEPI_CharacterName. This file finds those three by name, the way the layout walker finds every element.
    // It does not call AzuEPI's API, which has no hook for the paperdoll.
    //
    // What it changes, and only this:
    //   - the box grows to fill the free area around it at the picture's own proportions (FindFreeArea), and AzuEPI's anchors come back when the skin is off;
    //   - the figure is sized to the arch's height and offset through its PIVOT, so it shows through the arch. Its anchor and
    //     position stay at the box centre, because AzuEPI's drag-to-turn tests the figure's own rect from that centre;
    //   - the name's letters are centred on the plaque, both ways (NameInkOffset);
    //   - the first seven equipment slots are moved into the frame's strip of wells, scaled to fit them, with their labels hidden;
    //   - the picture is a child of the box, inserted between the figure and the name, so it draws over the figure and under the
    //     name. It is raycast-transparent, so AzuEPI's input still reaches the box.
    //
    // WHERE THE ARCH AND THE PLAQUE ARE comes from the art's manifest item: "window" and "plaque", each [x, y, w, h] in picture
    // pixels from the top-left corner. The geometry lives with the picture, so a new picture brings its own.
    //
    // WHILE IT IS ON, the box, the figure, the name and the moved equipment slots are the skin's. The layout engine leaves them alone (Holds): it neither
    // captures nor applies them, so it never learns the fitted pose as their home. Moves made in the editor are kept, and they
    // apply when the skin is turned off.
    //
    // Everything goes back to AzuEPI's values when the skin is off, the art is absent, AzuEPI is not installed, or the inventory
    // is rebuilt. A failure restores AzuEPI's values, is logged once, and waits before it tries again. Nothing throws into LateUpdate.
    internal static class PaperdollSkin
    {
        private const string PreviewName = "AzuEPI_PlayerPreview";
        private const string FigureName = "AzuEPI_PlayerPreviewImg";
        private const string NameName = "AzuEPI_CharacterName";

        // AzuEPI's BepInEx GUID: its plugin attribute, and the dependency line in its wiki.
        private const string AzuEpiGuid = "Azumatt.AzuExtendedPlayerInventory";

        // Our picture's object name. It starts with the walker's exclusion prefix, so the layout editor never lists it.
        private const string FrameName = "VikingOS paperdoll frame";

        // The title's object name. It starts with the same walker exclusion prefix, so the layout editor never lists it.
        private const string TitleName = "VikingOS paperdoll title";

        // Where the plaque's two lines sit, as fractions of the plaque's height. With a title, the name lifts by NameLift, and the title
        // sits TitleDrop below the plaque's centre, in a box TitleHeight tall. The title's text is TitleScale of the name's size.
        // These are first guesses: the in-game look decides them.
        private const float NameLift = 0.15f;
        private const float TitleDrop = 0.22f;
        private const float TitleHeight = 0.26f;
        private const float TitleScale = 0.8f;

        // The name's box, as fractions of the plaque. The text grows to fill it, on one line, up to NameGrowth times AzuEPI's size and
        // never below NameFontFloor. With a title the box takes the upper part of the plaque, and the title the lower part.
        private const float NameBoxWidth = 0.86f;
        private const float NameBoxHeight = 0.62f;
        private const float NameBoxHeightTitled = 0.4f;
        private const float NameGrowth = 2f;
        private const float NameFontFloor = 8f;

        // The free area the box grows into: the panel's border is kept AreaInset in from, and each neighbour is kept AreaGap clear.
        // A neighbour is an active slot or button, no bigger than NeighbourMax on either side. The held slots are the box's own.
        private const string PanelName = "AzuEPI_PlayerBkg";
        private const float AreaInset = 12f;
        private const float AreaGap = 12f;
        private const float NeighbourMax = 150f;
        private const float MinAreaSide = 60f;

        // AzuEPI names an equipment slot "AzuEPI_Slot_" plus the slot's name. Its label is a child called "binding": the slot's name,
        // drawn over the top of the slot.
        private const string SlotPrefix = "AzuEPI_Slot_";
        private const string BindingName = "binding";

        // The frame's strip of seven wells, top to bottom: holes in the art, measured from Art/knockoff-uo-art/paperdoll-frame.png.
        // Each is [x, y, w, h] in picture pixels. The first seven equipment slots go in them, in AzuEPI's order. A slot past the
        // seventh stays where AzuEPI put it.
        private static readonly int[][] Wells =
        {
            new[] { 212, 32, 21, 20 },
            new[] { 212, 59, 21, 21 },
            new[] { 212, 90, 21, 18 },
            new[] { 212, 118, 21, 18 },
            new[] { 212, 146, 21, 21 },
            new[] { 212, 174, 21, 19 },
            new[] { 212, 202, 21, 20 },
        };

        // A search that misses is not repeated for this long, and a failure waits this long before the next attempt.
        private const float SearchInterval = 0.5f;
        private const float FailureBackoff = 2f;
        private const int MaxVisited = 6000;

        // What we changed, and what AzuEPI had, so Restore can put it back.
        private sealed class Saved
        {
            public RectTransform Preview;
            public Vector2 PreviewSizeDelta;
            public Vector2 PreviewAnchoredPosition;

            public RectTransform Figure;
            public Vector2 FigureSizeDelta;
            public Vector2 FigureAnchoredPosition;
            public Vector2 FigurePivot;
            public float FigureAspect;

            public RectTransform Name;
            public Vector2 NameAnchorMin;
            public Vector2 NameAnchorMax;
            public Vector2 NamePivot;
            public Vector2 NameAnchoredPosition;

            public Image Frame;

            public TMP_Text NameText;        // the name's text, whose font and colour the title copies
            public TextMeshProUGUI Title;    // the second line, under the name; made the first time there is a title

            public TextAlignmentOptions NameAlignment;   // AzuEPI's alignment for the name, put back when the skin is off

            public Transform Root;                       // the inventory screen, where the equipment slots are searched for
            public RectTransform PlayerBkg;              // AzuEPI_PlayerBkg panel, covering the extended left area
            public readonly List<HeldSlot> Slots = new List<HeldSlot>();
            public float NextSlotSearch;                 // a search that finds no slot is not repeated for SearchInterval

            public Vector2 PreviewAnchorMin;             // AzuEPI's anchors and pivot for the box, put back when the skin is off
            public Vector2 PreviewAnchorMax;
            public Vector2 PreviewPivot;

            public string InkText;                       // the name's text and size the ink offset was measured for
            public float InkSize;
            public float InkCentre;

            public Vector2 NameSizeDelta;                // the name's box, before the plaque sized it
            public bool NameAutoSize;
            public float NameFontMin;
            public float NameFontMax;
            public float NameFontSize;
            public TextWrappingModes NameWrap;
        }

        // An equipment slot moved into a well: what AzuEPI had, so Restore can put it back.
        private sealed class HeldSlot
        {
            public string Name;
            public RectTransform Rect;
            public Vector2 AnchorMin;
            public Vector2 AnchorMax;
            public Vector2 Pivot;
            public Vector2 AnchoredPosition;
            public Vector3 LocalScale;
            public bool BindingWasActive;   // the label's state before it was hidden in the well
            public int SiblingIndex;        // its place among its siblings, drawn last while it is in the well
            public bool IsExtra;            // extra equipment slots (Backpack, Quiver, etc.) placed beside the frame
        }

        private static Saved _saved;
        private static int _generation = -1;
        private static float _nextTry;
        private static InventoryGui _missedFor;   // a screen with no preview in it: AzuEPI builds it with the screen, so do not search again
        private static bool? _azuEpiLoaded;
        private static bool _reported;
        private static bool _badGeometryReported;
        private static bool _logged;

        // The layout engine asks this for each element it would capture or apply. True only while the skin holds the box, the
        // figure, the name and the moved slots: the engine then leaves them alone, so it never learns the fitted pose as their home.
        public static bool Holds(string objectName)
        {
            if (_saved == null) return false;
            if (objectName == PreviewName || objectName == FigureName || objectName == NameName) return true;

            foreach (HeldSlot slot in _saved.Slots)
            {
                if (slot.Name == objectName) return true;
            }
            return false;
        }

        // Called from Plugin.LateUpdate after the layout engine, so the box it has settled on is the one we fit.
        public static void LateUpdate()
        {
            try
            {
                Tick();
            }
            catch (Exception ex)
            {
                Restore();
                _nextTry = Time.unscaledTime + FailureBackoff;
                if (!_reported)
                {
                    _reported = true;
                    Plugin.Log.LogWarning($"paperdoll skin: not applied, AzuEPI's own layout stays (non-fatal). Reason: {ex.Message}");
                }
            }
        }

        // Puts AzuEPI's values back (the box, the figure, the name and the moved slots) and removes our picture. Safe to call
        // when nothing was applied.
        public static void Restore()
        {
            Saved s = _saved;
            if (s == null) return;
            _saved = null;

            if (s.Frame != null) UnityEngine.Object.Destroy(s.Frame.gameObject);
            if (s.Title != null) UnityEngine.Object.Destroy(s.Title.gameObject);

            if (s.Preview != null)
            {
                s.Preview.anchorMin = s.PreviewAnchorMin;
                s.Preview.anchorMax = s.PreviewAnchorMax;
                s.Preview.pivot = s.PreviewPivot;
                s.Preview.sizeDelta = s.PreviewSizeDelta;
                s.Preview.anchoredPosition = s.PreviewAnchoredPosition;
            }

            if (s.Figure != null)
            {
                s.Figure.pivot = s.FigurePivot;
                s.Figure.sizeDelta = s.FigureSizeDelta;
                s.Figure.anchoredPosition = s.FigureAnchoredPosition;
            }

            if (s.Name != null)
            {
                s.Name.anchorMin = s.NameAnchorMin;
                s.Name.anchorMax = s.NameAnchorMax;
                s.Name.pivot = s.NamePivot;
                s.Name.sizeDelta = s.NameSizeDelta;
                s.Name.anchoredPosition = s.NameAnchoredPosition;
            }

            if (s.NameText != null)
            {
                s.NameText.alignment = s.NameAlignment;
                s.NameText.enableAutoSizing = s.NameAutoSize;
                s.NameText.fontSizeMin = s.NameFontMin;
                s.NameText.fontSizeMax = s.NameFontMax;
                s.NameText.fontSize = s.NameFontSize;
                s.NameText.textWrappingMode = s.NameWrap;
            }

            foreach (HeldSlot slot in s.Slots)
            {
                if (slot.Rect == null) continue;
                slot.Rect.anchorMin = slot.AnchorMin;
                slot.Rect.anchorMax = slot.AnchorMax;
                slot.Rect.pivot = slot.Pivot;
                slot.Rect.anchoredPosition = slot.AnchoredPosition;
                slot.Rect.localScale = slot.LocalScale;
                slot.Rect.SetSiblingIndex(slot.SiblingIndex);

                Transform binding = slot.Rect.Find(BindingName);
                if (binding != null) binding.gameObject.SetActive(slot.BindingWasActive);
            }
        }

        private static void Tick()
        {
            InventoryGui gui = InventoryGui.instance;
            bool wanted = gui != null && UoArtSkin.Enabled && AzuEpiLoaded();
            Sprite frame = wanted ? UoArtSkin.SpriteFor(UoArtSkin.PaperdollFrame) : null;
            UoArtSkin.ManifestItem item = frame != null ? UoArtSkin.ItemForRole(UoArtSkin.PaperdollFrame) : null;

            if (item == null)
            {
                Restore();
                return;
            }

            if (!InsidePicture(item.window, item.width, item.height) || !InsidePicture(item.plaque, item.width, item.height))
            {
                if (!_badGeometryReported)
                {
                    _badGeometryReported = true;
                    Plugin.Log.LogWarning("paperdoll skin: the manifest's window or plaque lies outside the picture, so AzuEPI's paperdoll is left alone (non-fatal).");
                }
                Restore();
                return;
            }

            // The art was regenerated, or the switch flipped: drop our picture so the next pass draws the current one.
            if (_saved != null && _generation != UoArtSkin.Generation && _saved.Frame != null)
            {
                UnityEngine.Object.Destroy(_saved.Frame.gameObject);
                _saved.Frame = null;
            }
            _generation = UoArtSkin.Generation;

            if (_saved == null && !Capture(gui)) return;

            Saved s = _saved;
            if (s.Preview == null)
            {
                // The inventory was rebuilt under us. Its new preview is captured on a later pass.
                Restore();
                return;
            }

            // AzuEPI hides the preview in some layouts. Leave it alone then, and it reappears dressed.
            if (!s.Preview.gameObject.activeInHierarchy) return;

            Fit(s, frame, item);
        }

        // Finds AzuEPI's preview under the inventory and records what it has, before anything is changed.
        private static bool Capture(InventoryGui gui)
        {
            if (gui == null || gui == _missedFor || Time.unscaledTime < _nextTry) return false;

            RectTransform preview = FindPreview(gui.transform);
            RectTransform figure = preview != null ? preview.Find(FigureName) as RectTransform : null;
            if (figure == null)
            {
                _missedFor = gui;
                return false;
            }

            // The figure's proportions are AzuEPI's render, read from its texture, so a size the player gave the figure while the
            // skin was off cannot change the aspect the picture is fitted with.
            var raw = figure.GetComponent<RawImage>();
            float aspect = 0f;
            if (raw != null && raw.texture != null && raw.texture.height > 0)
                aspect = (float)raw.texture.width / raw.texture.height;
            else if (figure.sizeDelta.y > 0f)
                aspect = figure.sizeDelta.x / figure.sizeDelta.y;

            if (!(aspect > 0f))
            {
                _missedFor = gui;
                return false;
            }

            _saved = new Saved
            {
                Preview = preview,
                PreviewSizeDelta = preview.sizeDelta,
                PreviewAnchoredPosition = preview.anchoredPosition,
                PreviewAnchorMin = preview.anchorMin,
                PreviewAnchorMax = preview.anchorMax,
                PreviewPivot = preview.pivot,
                Figure = figure,
                FigureSizeDelta = figure.sizeDelta,
                FigureAnchoredPosition = figure.anchoredPosition,
                FigurePivot = figure.pivot,
                FigureAspect = aspect,
                Name = preview.Find(NameName) as RectTransform,
            };

            _saved.NameText = _saved.Name != null ? _saved.Name.GetComponent<TMP_Text>() : null;
            if (_saved.NameText != null)
            {
                _saved.NameAlignment = _saved.NameText.alignment;
                _saved.NameAutoSize = _saved.NameText.enableAutoSizing;
                _saved.NameFontMin = _saved.NameText.fontSizeMin;
                _saved.NameFontMax = _saved.NameText.fontSizeMax;
                _saved.NameFontSize = _saved.NameText.fontSize;
                _saved.NameWrap = _saved.NameText.textWrappingMode;
            }

            if (_saved.Name != null)
            {
                _saved.NameAnchorMin = _saved.Name.anchorMin;
                _saved.NameAnchorMax = _saved.Name.anchorMax;
                _saved.NamePivot = _saved.Name.pivot;
                _saved.NameAnchoredPosition = _saved.Name.anchoredPosition;
                _saved.NameSizeDelta = _saved.Name.sizeDelta;
            }

            _saved.Root = gui.transform;
            _saved.PlayerBkg = gui.m_crafting != null ? gui.m_crafting.Find(PanelName) as RectTransform : null;
            if (_saved.PlayerBkg == null) _saved.PlayerBkg = FindNamed(gui.transform, PanelName);
            AddSlots(_saved);
            return true;
        }

        // A breadth-first walk of the inventory screen, bounded by MaxVisited.
        private static RectTransform FindNamed(Transform root, string name)
        {
            var queue = new Queue<Transform>();
            queue.Enqueue(root);

            for (int visited = 0; queue.Count > 0 && visited < MaxVisited; visited++)
            {
                Transform t = queue.Dequeue();
                if (t.name == name && t is RectTransform rect) return rect;

                for (int i = 0; i < t.childCount; i++) queue.Enqueue(t.GetChild(i));
            }

            return null;
        }

        private static RectTransform FindPreview(Transform root) => FindNamed(root, PreviewName);

        // Dresses the preview for this frame. Written every pass, because AzuEPI and the layout engine both move these objects.
        // Every write is guarded, so a settled frame does no work at all.
        private static void Fit(Saved s, Sprite frame, UoArtSkin.ManifestItem item)
        {
            float artW = item.width;
            float artH = item.height;

            float k = FitBox(s, artW, artH);
            if (!(k > 0f) || float.IsInfinity(k)) return;   // a collapsed box has nothing to fit to

            // The figure is sized to the arch's height, at the render's own proportions. Its anchor and position stay at the box
            // centre, where AzuEPI's drag-to-turn looks for it. Its PIVOT carries the arch's offset: with the anchor at the centre,
            // pivot p puts the drawn rect's centre at (0.5 - p) * size, and the hit test uses that same rect.
            Rect window = Area(item.window);
            float figureHeight = window.height * k;
            Vector2 figureSize = new Vector2(figureHeight * s.FigureAspect, figureHeight);
            Vector2 archCentre = CentredOn(window, artW, artH, k);
            Vector2 pivot = new Vector2(0.5f - archCentre.x / figureSize.x, 0.5f - archCentre.y / figureSize.y);
            SetIfChanged(s.Figure, Vector2.one * 0.5f, Vector2.one * 0.5f, pivot, figureSize, Vector2.zero);

            // The picture fills the box exactly, so it lines up with the arch and the plaque at 1:1.
            EnsureFrame(s, frame);

            // With a title, the name lifts a little and the title sits under it. Without one, the name stays centred on the plaque.
            string title = s.NameText != null ? ValtimaTitle.LocalTitle() : null;
            bool titled = !string.IsNullOrEmpty(title);
            Rect plaque = Area(item.plaque);

            if (s.Name != null)
            {
                // The box fills most of the plaque, so the text grows into the empty parchment. With a title it takes the upper part.
                float boxHeight = titled ? NameBoxHeightTitled : NameBoxHeight;
                Vector2 nameBox = new Vector2(plaque.width * NameBoxWidth, plaque.height * boxHeight) * k;
                // The letters, not the line box, are centred: the box moves by how far the letters sit above its centre.
                Vector2 nameAt = CentredOn(plaque, artW, artH, k) + (titled ? new Vector2(0f, plaque.height * k * NameLift) : Vector2.zero)
                    - new Vector2(0f, s.NameText != null ? NameInkOffset(s) : 0f);
                SetIfChanged(s.Name, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, nameBox, nameAt);
                if (s.NameText != null) FitNameText(s);
            }

            ShowTitle(s, titled ? title : null, plaque, k, artW, artH);

            // AzuEPI draws the name top-aligned, which sat it high on the plaque. It is centred both ways now.
            if (s.NameText != null && s.NameText.alignment != TextAlignmentOptions.Center) s.NameText.alignment = TextAlignmentOptions.Center;

            // AzuEPI names its slots while it builds the screen, so a search that finds none is repeated until one is found.
            if (s.Slots.Count == 0 && Time.unscaledTime >= s.NextSlotSearch)
            {
                s.NextSlotSearch = Time.unscaledTime + SearchInterval;
                AddSlots(s);
            }
            FitSlots(s, k, artW, artH);

            if (!_logged)
            {
                _logged = true;
                Plugin.Log.LogInfo($"paperdoll skin: the AzuEPI preview is fitted to the frame at {k:0.000}x ({artW * k:0}x{artH * k:0}).");
            }
        }

        // Sizes the box. The paperdoll frame has a static, deterministic layout within the Left Panel area
        // (AzuEPI_PlayerBkg to the left of m_crafting) so it never overlaps the crafting panel, resizes,
        // or swings when crafting recipe buttons load or change.
        // Returns the picture's scale in the box's units, or 0 when there is nothing to fit to.
        private static float FitBox(Saved s, float artW, float artH)
        {
            var parent = s.Preview.parent as RectTransform;
            if (parent != null && parent.rect.width > MinAreaSide && parent.rect.height > MinAreaSide)
            {
                InventoryGui gui = InventoryGui.instance;
                if (s.PlayerBkg == null && gui != null)
                {
                    s.PlayerBkg = gui.m_crafting != null ? gui.m_crafting.Find(PanelName) as RectTransform : null;
                    if (s.PlayerBkg == null && s.Root != null) s.PlayerBkg = FindNamed(s.Root, PanelName);
                }

                const float extraColWidth = 85f;
                float zoneLeft, zoneRight, zoneBottom, zoneTop;

                if (s.PlayerBkg != null && s.PlayerBkg.gameObject.activeInHierarchy)
                {
                    var c = new Vector3[4];
                    s.PlayerBkg.GetWorldCorners(c);
                    Vector3 c0 = parent.InverseTransformPoint(c[0]);
                    Vector3 c2 = parent.InverseTransformPoint(c[2]);
                    float pLeft = Mathf.Min(c0.x, c2.x);
                    float pBottom = Mathf.Min(c0.y, c2.y);
                    float pTop = Mathf.Max(c0.y, c2.y);

                    float craftLeft;
                    if (gui != null && gui.m_crafting != null)
                    {
                        gui.m_crafting.GetWorldCorners(c);
                        Vector3 cr0 = parent.InverseTransformPoint(c[0]);
                        Vector3 cr2 = parent.InverseTransformPoint(c[2]);
                        craftLeft = Mathf.Min(cr0.x, cr2.x);
                    }
                    else
                    {
                        craftLeft = -parent.rect.width * parent.pivot.x;
                    }

                    zoneLeft = pLeft + AreaInset;
                    zoneRight = craftLeft - AreaGap;
                    zoneBottom = pBottom + 96f;
                    zoneTop = pTop - 46f;
                }
                else
                {
                    float craftLeft = -parent.rect.width * parent.pivot.x;
                    zoneLeft = craftLeft - parent.rect.width * 0.8f + AreaInset;
                    zoneRight = craftLeft - AreaGap;
                    zoneBottom = -parent.rect.height * parent.pivot.y + 96f;
                    zoneTop = parent.rect.height * (1f - parent.pivot.y) - 46f;
                }

                // If no extended left panel exists (e.g. side panel or overlapping tabbed mode),
                // fallback to fitting inside the parent's available content rect.
                if (zoneRight - zoneLeft < MinAreaSide)
                {
                    zoneLeft = -parent.rect.width * parent.pivot.x + AreaInset;
                    zoneRight = parent.rect.width * (1f - parent.pivot.x) - AreaGap - extraColWidth;
                    zoneBottom = -parent.rect.height * parent.pivot.y + 96f;
                    zoneTop = parent.rect.height * (1f - parent.pivot.y) - 46f;
                }

                float availW = Mathf.Max(MinAreaSide, (zoneRight - zoneLeft) - extraColWidth);
                float availH = Mathf.Max(MinAreaSide, zoneTop - zoneBottom);
                float fit = Mathf.Min(availW / artW, availH / artH);
                if (fit > 0f && !float.IsInfinity(fit))
                {
                    float frameW = artW * fit;
                    float frameH = artH * fit;

                    float frameLeft = zoneLeft;
                    float frameRight = frameLeft + frameW;
                    float centerX = (frameLeft + frameRight) * 0.5f;
                    float centerY = (zoneBottom + zoneTop) * 0.5f;

                    Vector2 anchorAt = Vector2.Scale(Vector2.one * 0.5f - parent.pivot, parent.rect.size);
                    Vector2 targetPos = new Vector2(centerX, centerY) - anchorAt;

                    SetIfChanged(s.Preview, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f,
                        new Vector2(frameW, frameH), targetPos);
                    return fit;
                }
            }

            Rect box = s.Preview.rect;
            float own = Mathf.Min(box.width / artW, box.height / artH);
            if (!(own > 0f) || float.IsInfinity(own)) return own;

            // The box takes the picture's proportions and keeps its centre: only its size changes.
            if (Mathf.Abs(box.width - artW * own) > 0.01f)
                s.Preview.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, artW * own);
            if (Mathf.Abs(box.height - artH * own) > 0.01f)
                s.Preview.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, artH * own);
            return own;
        }

        // How far the name's letters sit above the centre of its box, in the box's units. A line box has more room below its
        // letters than above them, so the letters sit high. Measured from the text's own glyphs, and kept until the text or its
        // size changes.
        private static float NameInkOffset(Saved s)
        {
            TMP_Text text = s.NameText;
            if (text.text == s.InkText && Mathf.Approximately(text.fontSize, s.InkSize)) return s.InkCentre;

            text.ForceMeshUpdate();
            TMP_TextInfo info = text.textInfo;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo glyph = info.characterInfo[i];
                if (!glyph.isVisible) continue;
                low = Mathf.Min(low, glyph.bottomLeft.y);
                high = Mathf.Max(high, glyph.topLeft.y);
            }

            s.InkText = text.text;
            s.InkSize = text.fontSize;
            s.InkCentre = low <= high ? (low + high) * 0.5f : 0f;
            return s.InkCentre;
        }

        // The name's text is sized to its box: one line, growing to fill it, and no bigger than NameGrowth times AzuEPI's size.
        // Every setting is a guarded write, so a settled name does no work.
        private static void FitNameText(Saved s)
        {
            TMP_Text text = s.NameText;
            if (!text.enableAutoSizing) text.enableAutoSizing = true;

            float max = s.NameFontSize * NameGrowth;
            if (!Mathf.Approximately(text.fontSizeMax, max)) text.fontSizeMax = max;
            if (!Mathf.Approximately(text.fontSizeMin, NameFontFloor)) text.fontSizeMin = NameFontFloor;
            if (text.textWrappingMode != TextWrappingModes.NoWrap) text.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // The plaque's title, a second line under the name. It is a text of its own, so AzuEPI's name is never rewritten. It is shown
        // only while VALtimaOnline gives a title; with none, the plaque shows the name alone.
        private static void ShowTitle(Saved s, string title, Rect plaque, float k, float artW, float artH)
        {
            if (title == null)
            {
                if (s.Title != null && s.Title.gameObject.activeSelf) s.Title.gameObject.SetActive(false);
                return;
            }

            if (s.Title == null) MakeTitle(s);
            if (!s.Title.gameObject.activeSelf) s.Title.gameObject.SetActive(true);
            if (s.Title.text != title) s.Title.text = title;

            RectTransform rt = s.Title.rectTransform;
            SetIfChanged(rt, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f,
                new Vector2(plaque.width * k, plaque.height * k * TitleHeight),
                CentredOn(plaque, artW, artH, k) + new Vector2(0f, -plaque.height * k * TitleDrop));

            // Just under the name, so it draws over the picture the way the name does.
            int after = s.Name.GetSiblingIndex() + 1;
            if (rt.GetSiblingIndex() != after) rt.SetSiblingIndex(after);
        }

        // The title copies the name's font, colour and alignment, at TitleScale of its size. It is not raycast, so AzuEPI's input passes it.
        private static void MakeTitle(Saved s)
        {
            var go = new GameObject(TitleName, typeof(RectTransform));
            go.transform.SetParent(s.Preview, false);

            var title = go.AddComponent<TextMeshProUGUI>();
            title.font = s.NameText.font;
            title.fontSize = s.NameText.fontSize * TitleScale;
            title.color = s.NameText.color;
            title.alignment = TextAlignmentOptions.Center;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.overflowMode = TextOverflowModes.Ellipsis;
            title.raycastTarget = false;
            s.Title = title;
        }

        // Adds AzuEPI's equipment slots: armor slots (Helmet, Chest, Legs, Shoulder, Utility) go into the frame's
        // wells, and extra equipment slots (Backpack, Quiver, Rings/Bags, etc.) are placed in a dedicated column
        // immediately to the right of the paperdoll frame.
        private static void AddSlots(Saved s)
        {
            if (s.Root == null) return;

            var found = new List<RectTransform>();
            var queue = new Queue<Transform>();
            queue.Enqueue(s.Root);
            for (int visited = 0; queue.Count > 0 && visited < MaxVisited; visited++)
            {
                Transform t = queue.Dequeue();
                if (t is RectTransform rect && t.name.StartsWith(SlotPrefix, StringComparison.Ordinal) && t.GetComponent<InventoryElement>() != null)
                    found.Add(rect);

                for (int i = 0; i < t.childCount; i++) queue.Enqueue(t.GetChild(i));
            }
            if (found.Count == 0) return;

            var parent = s.Preview != null ? s.Preview.parent as RectTransform : null;
            if (s.PlayerBkg == null && InventoryGui.instance != null)
            {
                s.PlayerBkg = InventoryGui.instance.m_crafting != null ? InventoryGui.instance.m_crafting.Find(PanelName) as RectTransform : null;
                if (s.PlayerBkg == null && s.Root != null) s.PlayerBkg = FindNamed(s.Root, PanelName);
            }

            float quickslotThresholdY = float.MinValue;
            if (parent != null)
            {
                if (s.PlayerBkg != null)
                {
                    var c = new Vector3[4];
                    s.PlayerBkg.GetWorldCorners(c);
                    Vector3 c0 = parent.InverseTransformPoint(c[0]);
                    Vector3 c2 = parent.InverseTransformPoint(c[2]);
                    quickslotThresholdY = Mathf.Min(c0.y, c2.y) + 96f;
                }
                else
                {
                    quickslotThresholdY = -parent.rect.height * parent.pivot.y + 96f;
                }
            }

            var extra = new List<RectTransform>();
            var armor = new List<RectTransform>();

            foreach (RectTransform r in found)
            {
                string name = r.name.Substring(SlotPrefix.Length);

                // Quickslots (hotkey slots like "Alt + Z", "Alt + X", "Alt + C") must never be touched
                if (IsQuickSlot(name)) continue;

                // Slots sitting in the bottom quickslots row must stay in their row and not be captured
                if (parent != null && parent.InverseTransformPoint(r.position).y <= quickslotThresholdY)
                    continue;

                if (IsExtraSlot(name))
                {
                    extra.Add(r);
                }
                else if (IsArmorSlot(name))
                {
                    armor.Add(r);
                }
            }

            // Sort armor slots: standard order Helmet, Chest, Legs, Shoulder, Utility, then top to bottom
            armor.Sort((a, b) =>
            {
                int orderA = ArmorOrder(a.name.Substring(SlotPrefix.Length));
                int orderB = ArmorOrder(b.name.Substring(SlotPrefix.Length));
                if (orderA != orderB) return orderA.CompareTo(orderB);
                return b.position.y.CompareTo(a.position.y);
            });

            // The first 7 armor slots go into Wells
            int count = Mathf.Min(armor.Count, Wells.Length);
            for (int i = 0; i < count; i++)
            {
                HeldSlot hs = CaptureSlot(armor[i]);
                hs.IsExtra = false;
                s.Slots.Add(hs);
            }

            // Any remaining armor slots become extra slots
            for (int i = count; i < armor.Count; i++)
            {
                extra.Add(armor[i]);
            }

            // Sort extra slots: Backpack first, Quiver second, then others
            extra.Sort((a, b) =>
            {
                int orderA = ExtraOrder(a.name.Substring(SlotPrefix.Length));
                int orderB = ExtraOrder(b.name.Substring(SlotPrefix.Length));
                if (orderA != orderB) return orderA.CompareTo(orderB);
                return b.position.y.CompareTo(a.position.y);
            });

            foreach (RectTransform r in extra)
            {
                HeldSlot hs = CaptureSlot(r);
                hs.IsExtra = true;
                s.Slots.Add(hs);
            }

            if (s.Slots.Count == 0) return;
            var names = new List<string>();
            foreach (HeldSlot held in s.Slots) names.Add(held.Name + (held.IsExtra ? "(extra)" : ""));
            Plugin.Log.LogInfo($"paperdoll skin: {s.Slots.Count} equipment slot(s) mapped: {string.Join(", ", names)}.");
        }

        private static bool IsQuickSlot(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string lower = name.ToLowerInvariant();
            return lower.StartsWith("alt +") || lower.Contains("quick") || lower.Contains("hotkey");
        }

        private static bool IsArmorSlot(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string lower = name.ToLowerInvariant();
            if (lower.Contains("backpack")) return false; // Backpack is an extra slot, never armor
            return lower.Contains("helm") || lower.Contains("chest") || lower.Contains("torso")
                || lower.Contains("leg") || lower.Contains("shoulder") || lower.Contains("cape")
                || lower.Contains("back") || lower.Contains("util");
        }

        private static bool IsExtraSlot(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string lower = name.ToLowerInvariant();
            return lower.Contains("backpack") || lower.Contains("quiver") || lower.Contains("bag") || lower.Contains("arrow")
                || lower.Contains("ring");
        }

        private static int ArmorOrder(string name)
        {
            if (string.IsNullOrEmpty(name)) return 100;
            string lower = name.ToLowerInvariant();
            if (lower.Contains("helm")) return 0;
            if (lower.Contains("chest") || lower.Contains("torso")) return 1;
            if (lower.Contains("leg")) return 2;
            if (lower.Contains("shoulder") || lower.Contains("cape") || lower.Contains("back")) return 3;
            if (lower.Contains("util")) return 4;
            return 50;
        }

        private static int ExtraOrder(string name)
        {
            if (string.IsNullOrEmpty(name)) return 100;
            string lower = name.ToLowerInvariant();
            if (lower.Contains("backpack") || lower.Contains("bag")) return 0;
            if (lower.Contains("quiver") || lower.Contains("arrow")) return 1;
            if (lower.Contains("ring")) return 2;
            return 50;
        }

        // What AzuEPI has on a slot, before anything is changed.
        private static HeldSlot CaptureSlot(RectTransform rect)
        {
            Transform binding = rect.Find(BindingName);
            return new HeldSlot
            {
                Name = rect.name,
                Rect = rect,
                AnchorMin = rect.anchorMin,
                AnchorMax = rect.anchorMax,
                Pivot = rect.pivot,
                AnchoredPosition = rect.anchoredPosition,
                LocalScale = rect.localScale,
                BindingWasActive = binding == null || binding.gameObject.activeSelf,
                SiblingIndex = rect.GetSiblingIndex(),
                IsExtra = false,
            };
        }

        // Each held slot is placed: well slots inside the frame's wells, and extra equipment slots (Backpack, Quiver, etc.)
        // in a dedicated column immediately to the right of the paperdoll frame.
        private static void FitSlots(Saved s, float k, float artW, float artH)
        {
            Rect box = s.Preview.rect;
            int wellIndex = 0;
            int extraIndex = 0;

            for (int i = 0; i < s.Slots.Count; i++)
            {
                HeldSlot held = s.Slots[i];
                if (held.Rect == null) continue;

                var parent = held.Rect.parent as RectTransform;
                if (parent == null || !(parent.lossyScale.x > 0f)) continue;

                Vector2 slotSize = held.Rect.rect.size;
                if (!(slotSize.x > 0f && slotSize.y > 0f))
                {
                    slotSize = (held.Rect.sizeDelta.x > 0f && held.Rect.sizeDelta.y > 0f)
                        ? held.Rect.sizeDelta
                        : new Vector2(64f, 64f);
                }

                if (!held.IsExtra && wellIndex < Wells.Length)
                {
                    // Primary well slot
                    float toParent = s.Preview.lossyScale.x / parent.lossyScale.x;
                    Rect well = Area(Wells[wellIndex]);
                    Vector2 wellSize = new Vector2(well.width * k, well.height * k) * toParent;

                    float scale = Mathf.Min(wellSize.x / slotSize.x, wellSize.y / slotSize.y);
                    Vector3 world = s.Preview.TransformPoint(box.center + CentredOn(well, artW, artH, k));
                    Vector2 local = parent.InverseTransformPoint(world);
                    Vector2 anchorAt = Vector2.Scale(Vector2.one * 0.5f - parent.pivot, parent.rect.size);

                    SetIfChanged(held.Rect, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, held.Rect.sizeDelta, local - anchorAt);
                    Vector3 scaled = Vector3.one * scale;
                    if (held.Rect.localScale != scaled) held.Rect.localScale = scaled;
                    if (held.Rect.GetSiblingIndex() != parent.childCount - 1) held.Rect.SetAsLastSibling();

                    Transform binding = held.Rect.Find(BindingName);
                    if (binding != null && binding.gameObject.activeSelf) binding.gameObject.SetActive(false);

                    wellIndex++;
                }
                else
                {
                    // Dedicated column to the right of the paperdoll frame:
                    Vector3 frameRightWorld = s.Preview.TransformPoint(new Vector3(box.xMax, box.center.y, 0f));
                    Vector2 frameRightLocal = parent.InverseTransformPoint(frameRightWorld);

                    float slotScale = 0.88f;
                    float effectiveSlotW = slotSize.x * slotScale;
                    float effectiveSlotH = slotSize.y * slotScale;

                    float extraX = frameRightLocal.x + 12f + effectiveSlotW * 0.5f;

                    // Align top of extra column with top of paperdoll frame
                    Vector3 frameTopWorld = s.Preview.TransformPoint(new Vector3(box.center.x, box.yMax, 0f));
                    Vector2 frameTopLocal = parent.InverseTransformPoint(frameTopWorld);

                    float extraY = frameTopLocal.y - 36f - extraIndex * (effectiveSlotH + 10f);

                    Vector2 anchorAt = Vector2.Scale(Vector2.one * 0.5f - parent.pivot, parent.rect.size);
                    Vector2 targetPos = new Vector2(extraX, extraY) - anchorAt;

                    SetIfChanged(held.Rect, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, held.Rect.sizeDelta, targetPos);
                    Vector3 scaled = Vector3.one * slotScale;
                    if (held.Rect.localScale != scaled) held.Rect.localScale = scaled;
                    if (held.Rect.GetSiblingIndex() != parent.childCount - 1) held.Rect.SetAsLastSibling();

                    Transform binding = held.Rect.Find(BindingName);
                    if (binding != null && !binding.gameObject.activeSelf) binding.gameObject.SetActive(true);

                    extraIndex++;
                }
            }
        }

        // Creates the picture once, and keeps it filling the box, under the figure and above the name.
        private static void EnsureFrame(Saved s, Sprite sprite)
        {
            if (s.Frame == null)
            {
                var go = new GameObject(FrameName, typeof(RectTransform));
                go.transform.SetParent(s.Preview, false);

                s.Frame = go.AddComponent<Image>();
                s.Frame.raycastTarget = false;          // AzuEPI's input must still reach the box and the figure under it
                s.Frame.type = Image.Type.Simple;
                s.Frame.preserveAspect = false;
                s.Frame.color = Color.white;
            }

            RectTransform rect = s.Frame.rectTransform;
            if (rect.anchorMin != Vector2.zero) rect.anchorMin = Vector2.zero;
            if (rect.anchorMax != Vector2.one) rect.anchorMax = Vector2.one;
            if (rect.offsetMin != Vector2.zero) rect.offsetMin = Vector2.zero;
            if (rect.offsetMax != Vector2.zero) rect.offsetMax = Vector2.zero;

            if (s.Frame.sprite != sprite) s.Frame.sprite = sprite;

            int above = s.Figure.GetSiblingIndex() + 1;
            if (rect.GetSiblingIndex() != above) rect.SetSiblingIndex(above);

            // The name must draw over the picture, or the plaque would hide it.
            if (s.Name != null && s.Name.GetSiblingIndex() <= rect.GetSiblingIndex())
                s.Name.SetSiblingIndex(rect.GetSiblingIndex() + 1);
        }

        // The centre of a picture rectangle, in the box's own units: the box centre is the origin and y points up. The picture's
        // rectangle is given from the top-left, so its y is flipped.
        private static Vector2 CentredOn(Rect area, float artW, float artH, float k)
        {
            float x = area.x + area.width * 0.5f - artW * 0.5f;
            float y = artH * 0.5f - (area.y + area.height * 0.5f);
            return new Vector2(x * k, y * k);
        }

        private static void SetIfChanged(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 sizeDelta, Vector2 anchoredPosition)
        {
            if (rt.anchorMin != anchorMin) rt.anchorMin = anchorMin;
            if (rt.anchorMax != anchorMax) rt.anchorMax = anchorMax;
            if (rt.pivot != pivot) rt.pivot = pivot;
            if (rt.sizeDelta != sizeDelta) rt.sizeDelta = sizeDelta;
            if (rt.anchoredPosition != anchoredPosition) rt.anchoredPosition = anchoredPosition;
        }

        // Whether AzuEPI is installed. The plugin list does not change while the game runs, so it is read once.
        private static bool AzuEpiLoaded()
        {
            if (!_azuEpiLoaded.HasValue) _azuEpiLoaded = Chainloader.PluginInfos.ContainsKey(AzuEpiGuid);
            return _azuEpiLoaded.Value;
        }

        // A manifest rectangle is usable when it has four numbers, a positive size, and lies inside the picture.
        private static bool InsidePicture(int[] r, int width, int height)
        {
            return r != null && r.Length == 4 && r[2] > 0 && r[3] > 0 && r[0] >= 0 && r[1] >= 0
                && r[0] + r[2] <= width && r[1] + r[3] <= height;
        }

        private static Rect Area(int[] r) => new Rect(r[0], r[1], r[2], r[3]);
    }
}
