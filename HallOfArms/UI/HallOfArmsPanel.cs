using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    internal enum HallLook
    {
        Auto,     // the VALtima leather where VALtima's art is on, the Norse oak everywhere else
        Norse,
        Leather
    }

    // The Hall of Arms panel inside the inventory screen. Its sockets ARE the inventory grid's own cells for the slot rows: each cell's
    // object is moved into its socket, so Valheim's own clicking, dragging, splitting, tooltips and right-click work there unchanged
    // (the grid finds a cell by its index in its own list, never by where it sits).
    //
    // Hierarchy, and what F10 sees (the walker skips anything whose name starts with "VikingOS"):
    //   root/Hall of Arms                                   the whole panel (movable, scalable)
    //     Hall of Arms - UO Body                            one container per arrangement, so F10 offsets are kept per arrangement
    //       Socket Helm, Socket Neck, ...                   each socket
    //       Figure, Plaque, Main Hand, Off Hand, Rune Stones, Stats
    // Positions come from SlotMap once, when the arrangement or the set of slots changes (the container is rebuilt, so the layout
    // engine takes fresh baselines); every frame after that the layout engine owns them like any other element.
    internal static class HallOfArmsPanel
    {
        private const string PanelName = "Hall of Arms";

        private static RectTransform _panel;
        private static RectTransform _arrangement;
        private static RectTransform _spare;
        private static Image _bg;
        private static readonly List<Image> _knots = new List<Image>();
        private static TextMeshProUGUI _title, _name, _subtitle, _stats, _satchelLabel, _pouchLabel;
        private static Image _titleRunes;
        private static RawImage _preview;
        private static RectTransform _doll;
        private static Image _dollGlow;
        private static Hand _main, _off;
        private static string _builtFor;
        private static int _unplacedLogged = -1;
        private static TMP_FontAsset _font;
        private static Material _fontMaterial;
        private static readonly CharacterPreview _camera = new CharacterPreview();
        private static RectTransform _pageHost;

        // For the pages (HallPage): where they open, and the game's font.
        internal static RectTransform PageHost => _pageHost;
        internal static TMP_FontAsset Font => _font;
        internal static Material FontMaterial => _fontMaterial;
        internal static bool Leather => Look() == HallLook.Leather;

        private sealed class Socket
        {
            public SlotDef Def;
            public RectTransform Root;
            public RectTransform Cell;     // where the grid's element goes
            public CanvasGroup Group;
            public Image Outline;
            public Image Glow;
            public Image Icon;        // the item, drawn by us when the panel is on its own (P); the grid's cell draws it in the inventory
            public float Size;
        }

        private sealed class Hand
        {
            public RectTransform Root;
            public Image Icon;
            public Image Glow;
            public bool Left;
        }

        private static readonly Dictionary<string, Socket> _sockets = new Dictionary<string, Socket>(StringComparer.Ordinal);

        // Grid elements we moved: where they came from, so they can go back.
        private sealed class Moved
        {
            public Transform Parent;
            public Vector2 AnchorMin, AnchorMax, Pivot, Anchored;
            public Vector3 Scale;
        }

        private static readonly Dictionary<InventoryElement, Moved> _moved = new Dictionary<InventoryElement, Moved>();

        // ---- lifetime ------------------------------------------------------------------------------------------------------------

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        [HarmonyPostfix]
        private static void InventoryGui_Awake_Postfix(InventoryGui __instance)
        {
            // A new scene: the old objects died with the old InventoryGui.
            _panel = null;
            _standalone = false;
            _tooltipPrefab = null;
            _arrangement = null;
            _sockets.Clear();
            _moved.Clear();
            _knots.Clear();
            _builtFor = null;
        }

        // The grid sizes its scroll content to the whole inventory, rows included; the rows' cells live in our sockets, so the bag's
        // panel would otherwise scroll into empty space.
        [HarmonyPatch(typeof(InventoryGrid), "UpdateGui")]
        [HarmonyPostfix]
        private static void InventoryGrid_UpdateGui_Postfix(InventoryGrid __instance)
        {
            try
            {
                if (_panel == null || _standalone || InventoryGui.instance == null || __instance != InventoryGui.instance.m_playerGrid) return;
                if (!ArmsEngine.Governs(__instance.GetInventory(), out ArmsEngine.Box box)) return;
                __instance.m_gridRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, box.BagRows * __instance.m_elementSpace);
            }
            catch (Exception)
            {
                // cosmetic only
            }
        }

        private static bool Wanted =>
            ArmsEngine.Wanted && ArmsEngine.PlayerBox != null && ArmsEngine.CurrentPlayer == Player.m_localPlayer
            && Configuration.ConfigManager.hallOfArmsPanel != null && Configuration.ConfigManager.hallOfArmsPanel.Value;

        // Called from Plugin.LateUpdate, after the layout engine.
        public static void LateUpdate()
        {
            try
            {
                InventoryGui gui = InventoryGui.instance;
                if (gui == null) return;

                if (!Wanted)
                {
                    if (_panel != null && _panel.gameObject.activeSelf) Hide(gui);
                    return;
                }
                if (_panel == null) Build(gui);
                if (_panel == null) return;
                if (!_panel.gameObject.activeSelf) _panel.gameObject.SetActive(true);

                Player p = Player.m_localPlayer;
                bool alone = HallOfArmsWindow.Open;
                if (alone != _standalone) SetStandalone(gui, alone);

                if (!alone && !InventoryGui.IsVisible()) return;

                RebuildIfChanged(gui);
                if (!alone) AdoptCells(gui, p);
                Refresh(gui, p);
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms panel failed this frame (non-fatal). " + ex);
            }
        }

        private static bool _standalone;

        // On its own (P): lifted onto the window's canvas, the grid's cells handed back, our own icons on. Back in the inventory: the
        // reverse. The panel keeps its anchored position, so it opens where the player put it.
        private static void SetStandalone(InventoryGui gui, bool alone)
        {
            _standalone = alone;
            ReturnCells(gui);
            Transform parent = alone ? HallOfArmsWindow.CanvasTransform : gui.m_inventoryRoot;
            if (parent != null && _panel.parent != parent) _panel.SetParent(parent, false);
            foreach (Socket s in _sockets.Values) if (s.Icon != null) s.Icon.enabled = false;
        }

        private static void Hide(InventoryGui gui)
        {
            ReturnCells(gui);
            _panel.gameObject.SetActive(false);
        }

        // ---- building --------------------------------------------------------------------------------------------------------------

        private static void Build(InventoryGui gui)
        {
            Transform root = gui.m_inventoryRoot;
            if (root == null) return;
            Transform existing = root.Find(PanelName);
            if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);

            if (gui.m_containerName != null)
            {
                _font = gui.m_containerName.font;
                _fontMaterial = gui.m_containerName.fontSharedMaterial;
            }

            _panel = NewRect(PanelName, root);
            _panel.anchorMin = _panel.anchorMax = new Vector2(1f, 0.5f);
            _panel.pivot = new Vector2(1f, 0.5f);
            _panel.anchoredPosition = new Vector2(-30f, 20f);
            _panel.sizeDelta = new Vector2(SlotMap.Width, SlotMap.Height);
            float scale = Configuration.ConfigManager.hallOfArmsScale?.Value ?? 0.85f;
            _panel.localScale = new Vector3(scale, scale, 1f);
            PlaceClear(gui, root as RectTransform, scale);

            // The background catches clicks, so an item released over the panel is never dropped into the world (vanilla drops on the
            // invisible full-screen button behind the panels).
            _bg = NewImage("VikingOS hall background", _panel, null, true);
            Stretch(_bg.rectTransform);
            _bg.type = Image.Type.Sliced;

            _knots.Clear();
            for (int i = 0; i < 4; i++)
            {
                // Corner knots, mirrored into each corner around their own centre.
                Image k = NewImage("VikingOS hall knot", _panel, NorseArt.Knot(), false);
                RectTransform rt = k.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(48f, 48f);
                rt.anchoredPosition = new Vector2(i % 2 == 0 ? 32f : SlotMap.Width - 32f, -(i < 2 ? 32f : SlotMap.Height - 32f));
                rt.localScale = new Vector3(i % 2 == 0 ? 1f : -1f, i < 2 ? 1f : -1f, 1f);
                _knots.Add(k);
            }

            _title = NewText("VikingOS hall title", _panel, 22f, TextAlignmentOptions.Center, NorseArt.Gold);
            Place(_title.rectTransform, 60f, 14f, SlotMap.Width - 120f, 28f);
            _title.characterSpacing = 8f;
            _titleRunes = NewImage("VikingOS hall title runes", _panel, NorseArt.RuneLine(RuneStrokes.Title, 40, NorseArt.RuneRed), false);
            _titleRunes.preserveAspect = true;
            Place(_titleRunes.rectTransform, SlotMap.Width / 2f - 110f, 40f, 220f, 18f);

            _spare = NewRect("VikingOS hall spare cells", _panel);
            _spare.gameObject.SetActive(false);

            ApplyLook();
            _builtFor = null;
        }

        // The arrangement container and everything in it, for the current preset and slots.
        private static void RebuildIfChanged(InventoryGui gui)
        {
            ArmsPreset preset = Configuration.ConfigManager.hallOfArmsArrangement?.Value ?? ArmsPreset.UoBody;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;

            var slots = new List<SlotMap.SlotIn>();
            var defs = new List<SlotDef>();
            foreach (SlotDef def in SlotRegistry.All)
            {
                if (!SlotRegistry.IsAvailable(def) || !box.Cells.TryGet(def.Key, out _)) continue;
                slots.Add(new SlotMap.SlotIn(def.Key, def.Anatomy, def.Kind));
                defs.Add(def);
            }
            string signature = preset + "|" + string.Join(",", slots.ConvertAll(s => s.Key)) + "|" + ApplyLookKey();
            if (signature == _builtFor && _arrangement != null) return;

            ReturnCells(gui);
            if (_arrangement != null) UnityEngine.Object.Destroy(_arrangement.gameObject);
            _sockets.Clear();
            ApplyLook();

            SlotMap.Result map = SlotMap.Layout(preset, slots);
            _arrangement = NewRect($"{PanelName} - {PresetName(preset)}", _panel);
            Stretch(_arrangement);

            foreach (SlotDef def in defs)
            {
                if (!map.Sockets.TryGetValue(def.Key, out SlotMap.Box b)) continue;
                _sockets[def.Key] = NewSocket(def, b);
            }
            int unplaced = defs.Count - _sockets.Count;
            if (unplaced != _unplacedLogged)
            {
                _unplacedLogged = unplaced;
                if (unplaced > 0) Log.LogWarning($"Hall of Arms: {unplaced} slot(s) have no room on the {PresetName(preset)} panel; their items stay safe in their cells but have no socket. Try the Grid arrangement.");
            }
            foreach (string problem in SlotMap.Problems(map)) Log.LogWarning("Hall of Arms layout: " + problem);

            HallPage.Close();
            BuildFigure(map.Doll);
            _pageHost = NewRect("VikingOS page host", _arrangement);
            Place(_pageHost, map.Doll.X - 6f, map.Doll.Y - 4f, map.Doll.W + 12f, map.Doll.H + 8f);
            BuildPlaque(map.Plaque);
            _main = BuildHand("Main Hand", map.MainHand, 'ᛏ', left: false);
            _off = BuildHand("Off Hand", map.OffHand, 'ᛉ', left: true);
            BuildRunes(map.Runes);

            _stats = NewText("Stats", _arrangement, 15f, TextAlignmentOptions.TopRight, NorseArt.Bone);
            if (map.Stats.W > 0f) Place(_stats.rectTransform, map.Stats.X, map.Stats.Y, map.Stats.W, map.Stats.H);
            else _stats.gameObject.SetActive(false);

            _satchelLabel = NewText("VikingOS hall satchel label", _arrangement, 13f, TextAlignmentOptions.Left, NorseArt.Bone * 0.8f);
            _satchelLabel.text = "SATCHEL";
            _satchelLabel.characterSpacing = 6f;
            Place(_satchelLabel.rectTransform, 22f, Math.Max(0f, map.SatchelLabelY - 8f), 76f, 18f);
            _satchelLabel.gameObject.SetActive(map.SatchelLabelY >= 0f);
            _pouchLabel = NewText("VikingOS hall pouch label", _arrangement, 13f, TextAlignmentOptions.Left, NorseArt.Bone * 0.8f);
            _pouchLabel.text = "POUCH";
            _pouchLabel.characterSpacing = 6f;
            Place(_pouchLabel.rectTransform, 22f, map.PouchLabelY - 8f, 76f, 18f);

            _builtFor = signature;
            Outlines.Clear();

            // New objects for F10: the layout engine walks again next frame (saved positions are kept, keyed by path).
            Layout.LayoutEngine.RediscoverSoon();
        }

        private static Socket NewSocket(SlotDef def, SlotMap.Box b)
        {
            var s = new Socket { Def = def, Size = b.W };
            s.Root = NewRect("Socket " + def.Label, _arrangement);
            Place(s.Root, b.X, b.Y, b.W, b.H);
            s.Group = s.Root.gameObject.AddComponent<CanvasGroup>();

            Image well = NewImage("VikingOS well", s.Root, Look() == HallLook.Leather ? null : NorseArt.Socket(), true);
            well.type = Image.Type.Sliced;
            if (Look() == HallLook.Leather) well.color = new Color(0.08f, 0.05f, 0.03f, 0.85f);
            Stretch(well.rectTransform);
            well.gameObject.AddComponent<SocketHandler>().Key = def.Key;

            s.Outline = NewImage("VikingOS outline", s.Root, null, false);
            s.Outline.color = new Color(1f, 1f, 1f, 0.16f);
            s.Outline.preserveAspect = true;
            Inset(s.Outline.rectTransform, b.W * 0.2f);

            s.Icon = NewImage("VikingOS icon", s.Root, null, false);
            s.Icon.preserveAspect = true;
            Inset(s.Icon.rectTransform, b.W * 0.12f);
            s.Icon.enabled = false;

            s.Cell = NewRect("VikingOS cell", s.Root);
            Stretch(s.Cell);

            if (!string.IsNullOrEmpty(def.Rune) && def.Rune.Length == 1)
            {
                Image rune = NewImage("VikingOS rune", s.Root, NorseArt.Rune(def.Rune[0], 32), false);
                Place(rune.rectTransform, 2f, 1f, b.W * 0.3f, b.W * 0.3f);
            }
            if (def.Kind == SlotKind.Quick)
            {
                TextMeshProUGUI key = NewText("VikingOS key", s.Root, 12f, TextAlignmentOptions.BottomRight, NorseArt.Gold);
                key.text = QuickKeyLabel(def);
                Place(key.rectTransform, 2f, b.H - 16f, b.W - 4f, 14f);
            }

            s.Glow = NewImage("VikingOS glow", s.Root, NorseArt.Glow(), false);
            s.Glow.type = Image.Type.Sliced;
            s.Glow.color = NorseArt.Gold;
            Place(s.Glow.rectTransform, -10f, -10f, b.W + 20f, b.H + 20f);
            s.Glow.enabled = false;

            // Hover tells what the slot is (and whose).
            Tooltip(well.gameObject, def.Label, def.Owner != null ? "Slot from " + def.Owner : "");
            return s;
        }

        private static void BuildFigure(SlotMap.Box b)
        {
            _doll = NewRect("Figure", _arrangement);
            Place(_doll, b.X, b.Y, b.W, b.H);

            Image mask = NewImage("VikingOS doorway mask", _doll, NorseArt.DoorwayMask(), true);
            Stretch(mask.rectTransform);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            mask.color = Look() == HallLook.Leather ? new Color(0.93f, 0.88f, 0.76f, 1f) : new Color(0.09f, 0.07f, 0.05f, 1f);

            _preview = NewRawImage("VikingOS preview", mask.rectTransform);
            Stretch(_preview.rectTransform);

            Image frame = NewImage("VikingOS doorway", _doll, NorseArt.Doorway(), false);
            Stretch(frame.rectTransform);

            _dollGlow = NewImage("VikingOS doll glow", _doll, NorseArt.Glow(), false);
            _dollGlow.type = Image.Type.Sliced;
            _dollGlow.color = new Color(NorseArt.Gold.r, NorseArt.Gold.g, NorseArt.Gold.b, 0.6f);
            Place(_dollGlow.rectTransform, -12f, -12f, b.W + 24f, b.H + 24f);
            _dollGlow.enabled = false;

            mask.gameObject.AddComponent<DollHandler>();
        }

        private static void BuildPlaque(SlotMap.Box b)
        {
            RectTransform plaque = NewRect("Plaque", _arrangement);
            Place(plaque, b.X, b.Y, b.W, b.H);
            Image stone = NewImage("VikingOS plaque stone", plaque, Look() == HallLook.Leather ? null : NorseArt.Runestone(), false);
            if (Look() == HallLook.Leather) stone.color = new Color(0.91f, 0.85f, 0.7f, 1f);
            Stretch(stone.rectTransform);
            Color ink = Look() == HallLook.Leather ? new Color(0.23f, 0.16f, 0.09f) : NorseArt.StoneInk;
            _name = NewText("VikingOS plaque name", plaque, 19f, TextAlignmentOptions.Center, ink);
            Place(_name.rectTransform, 6f, b.H * 0.22f, b.W - 12f, b.H * 0.4f);
            _name.enableAutoSizing = true;
            _name.fontSizeMin = 10f;
            _name.fontSizeMax = 20f;
            _subtitle = NewText("VikingOS plaque title", plaque, 12f, TextAlignmentOptions.Center, ink);
            _subtitle.fontStyle = FontStyles.Italic;
            Place(_subtitle.rectTransform, 6f, b.H * 0.6f, b.W - 12f, b.H * 0.3f);
        }

        private static Hand BuildHand(string name, SlotMap.Box b, char rune, bool left)
        {
            var h = new Hand { Left = left };
            h.Root = NewRect(name, _arrangement);
            Place(h.Root, b.X, b.Y, b.W, b.H);
            Image well = NewImage("VikingOS well", h.Root, NorseArt.Socket(), true);
            well.type = Image.Type.Sliced;
            Stretch(well.rectTransform);
            h.Icon = NewImage("VikingOS hand icon", h.Root, null, false);
            h.Icon.preserveAspect = true;
            Inset(h.Icon.rectTransform, b.W * 0.14f);
            Image r = NewImage("VikingOS rune", h.Root, NorseArt.Rune(rune, 32), false);
            Place(r.rectTransform, 2f, 1f, b.W * 0.3f, b.W * 0.3f);
            h.Glow = NewImage("VikingOS glow", h.Root, NorseArt.Glow(), false);
            h.Glow.type = Image.Type.Sliced;
            h.Glow.color = NorseArt.Gold;
            Place(h.Glow.rectTransform, -10f, -10f, b.W + 20f, b.H + 20f);
            h.Glow.enabled = false;
            HandHandler handler = well.gameObject.AddComponent<HandHandler>();
            handler.Left = left;
            Tooltip(well.gameObject, left ? "Off hand" : "Main hand", "What you hold. Weapons stay in your bag, as always; click to put away, or drop one here to take it up.");
            return h;
        }

        private static void BuildRunes(SlotMap.Box b)
        {
            RectTransform column = NewRect("Rune Stones", _arrangement);
            Place(column, b.X, b.Y, b.W, b.H);
            (char rune, string key, string label, RuneAction action)[] stones =
            {
                ('ᛚ', "J", "Journal", RuneAction.Journal),
                ('ᚲ', "K", "Skills", RuneAction.Skills),
                ('ᛊ', "S", "Stats", RuneAction.Stats),
                ('ᚹ', "W", "Wardrobe", RuneAction.Wardrobe),
                ('ᛚ', "L", "Loadouts", RuneAction.Loadouts)
            };
            for (int i = 0; i < stones.Length; i++)
            {
                var (rune, key, label, action) = stones[i];
                Image stone = NewImage("VikingOS rune stone " + label, column, NorseArt.ButtonStone(), true);
                Place(stone.rectTransform, 0f, i * 54f, 40f, 48f);
                Image glyph = NewImage("VikingOS glyph", stone.rectTransform, NorseArt.Rune(rune, 32), false);
                Place(glyph.rectTransform, 8f, 10f, 24f, 24f);
                TextMeshProUGUI k = NewText("VikingOS key", stone.rectTransform, 10f, TextAlignmentOptions.Bottom, NorseArt.StoneInk);
                k.text = key;
                Place(k.rectTransform, 0f, 34f, 40f, 12f);
                Button button = stone.gameObject.AddComponent<Button>();
                button.targetGraphic = stone;
                RuneAction captured = action;
                button.onClick.AddListener(() => RuneActions.Run(captured));
                Tooltip(stone.gameObject, label, RuneActions.Describe(action));
            }
        }

        // ---- the cells ---------------------------------------------------------------------------------------------------------------

        // Moves each slot cell's grid element into its socket, and every other element of the rows out of sight. Re-run every frame:
        // cheap when nothing changed, and the grid rebuilds its elements whenever the inventory changes size.
        private static void AdoptCells(InventoryGui gui, Player p)
        {
            InventoryGrid grid = gui.m_playerGrid;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            if (grid == null || box == null) return;
            int width = p.GetInventory().GetWidth();

            for (int cell = 0; cell < box.Cells.Count; cell++)
            {
                Vector2i pos = box.PosOf(cell);
                InventoryElement element = grid.GetElement(pos.x, pos.y, width);
                if (element == null) continue;
                string key = box.Cells.KeyAt(cell);
                if (key != null && _sockets.TryGetValue(key, out Socket socket)) Adopt(element, socket.Cell, socket.Size);
                else Adopt(element, _spare, 0f);
            }
        }

        private static void Adopt(InventoryElement element, RectTransform holder, float size)
        {
            RectTransform rt = element.transform as RectTransform;
            if (rt == null || rt.parent == holder) return;
            if (!_moved.ContainsKey(element))
            {
                _moved[element] = new Moved { Parent = rt.parent, AnchorMin = rt.anchorMin, AnchorMax = rt.anchorMax, Pivot = rt.pivot, Anchored = rt.anchoredPosition, Scale = rt.localScale };
            }
            rt.SetParent(holder, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            float native = Mathf.Max(1f, rt.rect.width);
            float k = size > 0f ? size / native * 0.94f : 1f;
            rt.localScale = new Vector3(k, k, 1f);
        }

        private static void ReturnCells(InventoryGui gui)
        {
            foreach (var kv in _moved)
            {
                if (kv.Key == null) continue;
                RectTransform rt = kv.Key.transform as RectTransform;
                Moved m = kv.Value;
                if (rt == null || m.Parent == null) continue;
                rt.SetParent(m.Parent, false);
                rt.anchorMin = m.AnchorMin;
                rt.anchorMax = m.AnchorMax;
                rt.pivot = m.Pivot;
                rt.anchoredPosition = m.Anchored;
                rt.localScale = m.Scale;
            }
            _moved.Clear();
        }

        // ---- per frame -------------------------------------------------------------------------------------------------------------

        private static void Refresh(InventoryGui gui, Player p)
        {
            Inventory inv = p.GetInventory();
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            ItemDrop.ItemData dragging = gui.m_dragGo != null ? gui.m_dragItem : null;
            bool glowOn = Configuration.ConfigManager.hallOfArmsGlow?.Value ?? true;
            bool outlinesOn = Configuration.ConfigManager.hallOfArmsOutlines?.Value ?? true;
            bool anyFits = false;
            Outlines.Budget = 2;

            foreach (Socket s in _sockets.Values)
            {
                box.Cells.TryGet(s.Def.Key, out int cell);
                Vector2i pos = box.PosOf(cell);
                ItemDrop.ItemData item = inv.GetItemAt(pos.x, pos.y);

                Sprite outline = item == null && outlinesOn ? Outlines.For(s.Def) : null;
                s.Outline.sprite = outline;
                s.Outline.enabled = outline != null;

                if (_standalone)
                {
                    Sprite icon = item?.GetIcon();
                    s.Icon.sprite = icon;
                    s.Icon.enabled = icon != null;
                }

                if (dragging != null && glowOn)
                {
                    bool fits = SlotRegistry.CanHold(s.Def, dragging);
                    s.Glow.enabled = fits && s.Def.Kind != SlotKind.Quick;
                    s.Group.alpha = fits ? 1f : 0.42f;
                    if (fits && s.Def.Kind != SlotKind.Quick) anyFits = true;
                }
                else
                {
                    s.Glow.enabled = false;
                    s.Group.alpha = 1f;
                }
            }

            bool wieldable = dragging != null && dragging.IsEquipable() && SlotRegistry.HomeOf(dragging) == null && dragging.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Ammo;
            _dollGlow.enabled = dragging != null && glowOn && (anyFits || wieldable);
            RefreshHand(_main, p.m_rightItem ?? p.m_hiddenRightItem, dragging, glowOn && wieldable && !IsLeftHanded(dragging));
            RefreshHand(_off, p.m_leftItem ?? p.m_hiddenLeftItem, dragging, glowOn && wieldable && IsLeftHanded(dragging));

            string name = p.GetPlayerName();
            _title.text = "HALL OF ARMS";
            _name.text = name;
            string title = Skin.ValtimaTitle.LocalTitle();
            _subtitle.text = string.IsNullOrEmpty(title) ? "" : title;

            if (_stats.gameObject.activeSelf)
            {
                float move = p.GetEquipmentMovementModifier() * 100f;
                _stats.text = $"Armour <b>{p.GetBodyArmor():0}</b>   Weight <b>{inv.GetTotalWeight():0}</b> / {p.GetMaxCarryWeight():0}\nMovement <b>{(move >= 0 ? "+" : "")}{move:0}%</b>";
            }

            HallPage.Refresh();
            _pageHost.SetAsLastSibling();

            RectTransform doll = _preview.rectTransform;
            _camera.Render(p, Mathf.RoundToInt(doll.rect.width * 1.5f), Mathf.RoundToInt(doll.rect.height * 1.5f));
            _preview.texture = _camera.Texture;
        }

        private static bool IsLeftHanded(ItemDrop.ItemData item) =>
            item != null && (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield || item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow
                             || item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Torch || item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft);

        private static void RefreshHand(Hand h, ItemDrop.ItemData held, ItemDrop.ItemData dragging, bool glow)
        {
            Sprite icon = held != null ? held.GetIcon() : null;
            h.Icon.sprite = icon;
            h.Icon.enabled = icon != null;
            h.Glow.enabled = dragging != null && glow;
        }

        // ---- dressing the doll -----------------------------------------------------------------------------------------------------

        // An item carried onto the figure goes to its slot (through vanilla's own drop on that cell), or, for a weapon, into the hand.
        internal static void DressWithCarried()
        {
            InventoryGui gui = InventoryGui.instance;
            Player p = Player.m_localPlayer;
            if (gui == null || p == null || gui.m_dragGo == null || gui.m_dragItem == null) return;
            if (!(Configuration.ConfigManager.hallOfArmsDressOnDrop?.Value ?? true)) return;
            ItemDrop.ItemData item = gui.m_dragItem;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;

            SlotDef home = SlotRegistry.HomeOf(item);
            if (home == null)
            {
                foreach (SlotDef def in SlotRegistry.All)
                {
                    if (def.Kind == SlotKind.Holder && SlotRegistry.CanHold(def, item)) { home = def; break; }
                }
            }
            if (home != null && box != null && box.Cells.TryGet(home.Key, out int cell))
            {
                Vector2i pos = box.PosOf(cell);
                ItemDrop.ItemData occupant = p.GetInventory().GetItemAt(pos.x, pos.y);
                gui.OnSelectedItem(gui.m_playerGrid, occupant, pos, InventoryGrid.Modifier.Select);
                return;
            }

            // A weapon, shield, tool or torch: take it up, if it is in your own inventory.
            if (item.IsEquipable() && p.GetInventory().ContainsItem(item))
            {
                gui.SetupDragItem(null, null, 1);
                p.EquipItem(item);
                return;
            }
            p.Message(MessageHud.MessageType.Center, $"Nothing in the Hall of Arms takes {Localization.instance.Localize(item.m_shared.m_name)}");
        }

        internal static void TurnFigure(float delta) => _camera.Yaw += delta;

        internal static void ClickHand(bool left)
        {
            InventoryGui gui = InventoryGui.instance;
            Player p = Player.m_localPlayer;
            if (gui == null || p == null) return;
            if (gui.m_dragGo != null && gui.m_dragItem != null)
            {
                DressWithCarried();
                return;
            }
            ItemDrop.ItemData held = left ? p.m_leftItem : p.m_rightItem;
            if (held != null) p.UnequipItem(held);
        }

        // ---- look ------------------------------------------------------------------------------------------------------------------

        // The default spot, chosen before the layout engine captures its baseline (F10 moves are offsets from it): centred in the gap
        // between the inventory and the crafting panel, which vanilla puts on the right. Shrunk to fit a narrow gap; with no gap at
        // all (another mod moved the panels), the right-hand default stays and F10 moves it.
        private static void PlaceClear(InventoryGui gui, RectTransform root, float scale)
        {
            if (root == null || gui.m_player == null || gui.m_crafting == null) return;
            Rect player = RectIn(root, gui.m_player), craft = RectIn(root, gui.m_crafting);
            float gap = craft.xMin - player.xMax - 24f;
            if (gap < SlotMap.Width * 0.5f) return;
            Rect r = root.rect;
            float fit = Mathf.Min(scale, gap / SlotMap.Width, (r.height - 40f) / SlotMap.Height);
            if (fit < scale) _panel.localScale = new Vector3(fit, fit, 1f);
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.anchoredPosition = new Vector2((player.xMax + craft.xMin) / 2f - r.center.x, -20f);
        }

        private static Rect RectIn(RectTransform root, RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector3 a = root.InverseTransformPoint(corners[0]), b = root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static HallLook Look()
        {
            HallLook setting = Configuration.ConfigManager.hallOfArmsLook?.Value ?? HallLook.Auto;
            if (setting == HallLook.Auto) return Skin.UoArtSkin.Enabled && Skin.UoArtSkin.SpriteFor(Skin.UoArtSkin.ContainerPanel) != null ? HallLook.Leather : HallLook.Norse;
            if (setting == HallLook.Leather && Skin.UoArtSkin.SpriteFor(Skin.UoArtSkin.ContainerPanel) == null) return HallLook.Norse;
            return setting;
        }

        private static string ApplyLookKey() => Look().ToString();

        private static void ApplyLook()
        {
            if (_bg == null) return;
            bool leather = Look() == HallLook.Leather;
            _bg.sprite = leather ? Skin.UoArtSkin.SpriteFor(Skin.UoArtSkin.ContainerPanel) : NorseArt.Panel();
            _bg.type = Image.Type.Sliced;
            _bg.color = Color.white;   // built as a clear click-catcher (no sprite yet): the frame needs its colour back
            foreach (Image k in _knots) k.enabled = !leather;
            if (_titleRunes != null) _titleRunes.color = leather ? new Color(0.71f, 0.56f, 0.29f) : Color.white;
            if (_title != null) _title.color = leather ? new Color(0.93f, 0.87f, 0.71f) : NorseArt.Gold;
        }

        private static string PresetName(ArmsPreset p) => p == ArmsPreset.UoBody ? "UO Body" : p.ToString();

        private static string QuickKeyLabel(SlotDef def)
        {
            int i = def.Key == "quick1" ? 0 : def.Key == "quick2" ? 1 : 2;
            var keys = Configuration.ConfigManager.hallOfArmsQuickKeys;
            if (keys == null || keys[i] == null) return "";
            KeyboardShortcut k = keys[i].Value;
            string main = k.MainKey.ToString();
            foreach (KeyCode m in k.Modifiers) if (m == KeyCode.LeftAlt || m == KeyCode.RightAlt) return "Alt " + main;
            return main;
        }

        // ---- the outlines of empty sockets: the icon of a typical item, found once in ObjectDB -------------------------------------

        private static class Outlines
        {
            private static readonly Dictionary<string, Sprite> _found = new Dictionary<string, Sprite>(StringComparer.Ordinal);

            // How many new lookups this frame may do: each walks the whole ObjectDB, so the first opening spreads them over a few frames.
            public static int Budget;

            public static void Clear() => _found.Clear();

            public static Sprite For(SlotDef def)
            {
                if (def.Kind == SlotKind.Quick) return null;
                if (_found.TryGetValue(def.Key, out Sprite s)) return s;
                if (Budget <= 0) return null;
                Budget--;
                s = null;
                if (ObjectDB.instance != null)
                {
                    foreach (GameObject prefab in ObjectDB.instance.m_items)
                    {
                        ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                        if (drop == null) continue;
                        ItemDrop.ItemData data = drop.m_itemData.Clone();
                        data.m_dropPrefab = prefab;
                        bool fits;
                        try { fits = SlotRegistry.CanHold(def, data); }
                        catch { fits = false; }
                        if (!fits) continue;
                        s = data.GetIcon();
                        if (s != null) break;
                    }
                }
                _found[def.Key] = s;
                return s;
            }
        }

        // ---- clicks on a socket when the panel is on its own ---------------------------------------------------------------------------

        // In the inventory the grid's own cell sits on top of the well and takes the click; this only answers on the window (P).
        internal static void ClickSocket(string key, bool right)
        {
            if (!_standalone)
            {
                // In the inventory: a click on the rim around the cell, while carrying an item, is a drop on that cell.
                InventoryGui gui = InventoryGui.instance;
                ArmsEngine.Box b = ArmsEngine.PlayerBox;
                Player me = Player.m_localPlayer;
                if (right || gui == null || me == null || b == null || gui.m_dragGo == null || !b.Cells.TryGet(key, out int c)) return;
                Vector2i at = b.PosOf(c);
                gui.OnSelectedItem(gui.m_playerGrid, me.GetInventory().GetItemAt(at.x, at.y), at, InventoryGrid.Modifier.Select);
                return;
            }
            Player p = Player.m_localPlayer;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            SlotDef def = SlotRegistry.Get(key);
            if (p == null || box == null || def == null || !box.Cells.TryGet(key, out int cell)) return;
            Vector2i pos = box.PosOf(cell);
            ItemDrop.ItemData item = p.GetInventory().GetItemAt(pos.x, pos.y);
            if (item == null) return;

            if (def.Kind == SlotKind.Quick && !right)
            {
                p.UseItem(p.GetInventory(), item, fromInventoryGui: false);
                return;
            }
            if (def.Kind == SlotKind.Gear && p.IsItemEquiped(item))
            {
                p.UnequipItem(item);   // the keeper then moves it to the bag
                return;
            }
            if (!ArmsEngine.MoveToBag(p.GetInventory(), item))
                p.Message(MessageHud.MessageType.Center, "Your bag is full");
        }

        // A hover text, using the game's own tooltip (its prefab is borrowed from a vanilla tooltip in the inventory screen).
        private static GameObject _tooltipPrefab;

        private static void Tooltip(GameObject on, string topic, string text)
        {
            if (_tooltipPrefab == null && InventoryGui.instance != null)
            {
                foreach (UITooltip t in InventoryGui.instance.GetComponentsInChildren<UITooltip>(true))
                {
                    if (t.m_tooltipPrefab != null) { _tooltipPrefab = t.m_tooltipPrefab; break; }
                }
            }
            if (_tooltipPrefab == null) return;
            UITooltip tip = on.AddComponent<UITooltip>();
            tip.m_tooltipPrefab = _tooltipPrefab;
            tip.m_topic = topic;
            tip.m_text = text;
        }

        // ---- small builders ----------------------------------------------------------------------------------------------------------

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, bool raycast)
        {
            RectTransform rt = NewRect(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = raycast;
            if (sprite == null && raycast) img.color = new Color(0f, 0f, 0f, 0f);
            return img;
        }

        private static RawImage NewRawImage(string name, Transform parent)
        {
            RectTransform rt = NewRect(name, parent);
            RawImage img = rt.gameObject.AddComponent<RawImage>();
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI NewText(string name, Transform parent, float size, TextAlignmentOptions align, Color color)
        {
            RectTransform rt = NewRect(name, parent);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null) t.font = _font;
            if (_fontMaterial != null) t.fontSharedMaterial = _fontMaterial;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.richText = true;
            return t;
        }

        // Top-left origin, y down, in panel units.
        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void Inset(RectTransform rt, float by)
        {
            Stretch(rt);
            rt.offsetMin = new Vector2(by, by);
            rt.offsetMax = new Vector2(-by, -by);
        }

        // ---- input on the figure and the hands -------------------------------------------------------------------------------------

        private sealed class DollHandler : MonoBehaviour, IPointerDownHandler, IDropHandler, IDragHandler
        {
            public void OnPointerDown(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left) DressWithCarried();
            }

            public void OnDrop(PointerEventData e) => DressWithCarried();

            public void OnDrag(PointerEventData e)
            {
                if (InventoryGui.instance != null && InventoryGui.instance.m_dragGo != null) return;
                TurnFigure(-e.delta.x * 0.6f);
            }
        }

        private sealed class SocketHandler : MonoBehaviour, IPointerDownHandler
        {
            public string Key;

            public void OnPointerDown(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left) ClickSocket(Key, false);
                else if (e.button == PointerEventData.InputButton.Right) ClickSocket(Key, true);
            }
        }

        private sealed class HandHandler : MonoBehaviour, IPointerDownHandler, IDropHandler
        {
            public bool Left;

            public void OnPointerDown(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left) ClickHand(Left);
            }

            public void OnDrop(PointerEventData e) => DressWithCarried();
        }
    }
}
