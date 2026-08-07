using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.UI
{
    // Theming stage 1: the four inventory-screen panel backgrounds, re-skinned black and gold to match
    // the VikingOS windows. WHOLE PANELS OR NOTHING - the standing rule this feature was scoped by: a
    // panel either keeps its complete vanilla dressing or gets a complete replacement, never a mix, so
    // there is no half-themed seam anywhere.
    //
    // WHAT IS SWAPPED. Every Image under the four panel roots whose sprite is one of the woodpanel_*
    // family. Measured in the live dump before writing any of this: woodpanel_playerinventory,
    // woodpanel_container and woodpanel_crafting_240 carry border (10,10,10,10) but woodpanel_info_180
    // carries (19,13,16,13) - so one REPLACEMENT sprite works only because it is ours with our border,
    // not a re-bordered copy of theirs. All four draw color=#FFFFFFFF, so there is no vanilla tint to
    // preserve. The litpanel material is dropped entirely (material = null, the default UI material),
    // per instruction - it exists to receive scene lighting, and the VikingOS look is flat metal.
    //
    // WHAT IS NEVER TOUCHED: bars (GuiBar rewrites its fill's geometry every frame and ResetColor()
    // restores an Awake-cached colour - measured, documented in UI-DUMPS, and the reason bars are
    // excluded from theming outright), item slots, icons, text.
    //
    // REVERSIBLE LIVE. Originals are recorded before the first swap and restored on toggle-off, so the
    // config entry can be flipped in play to compare.
    [HarmonyPatch]
    internal static class PanelTheme
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.PanelTheme");

        private sealed class Original
        {
            public Sprite Sprite;
            public Material Material;
            public Color Color;

            // Swap() forces Sliced, so the draw MODE has to come back too. Left out until 0.8.2, which
            // meant a panel whose vanilla sprite was drawn Simple came back wearing vanilla's texture
            // stretched by nine-slice rules it was never authored for.
            public Image.Type Type;
        }

        private static readonly Dictionary<Image, Original> _swapped = new Dictionary<Image, Original>();

        // THE VANILLA DRESSING, REMEMBERED FOR THE WHOLE SESSION rather than for one Apply.
        //
        // _swapped is cleared by Restore, which is correct - it is a record of what is currently swapped.
        // But it was also the only place a vanilla sprite was ever remembered, so the moment it cleared,
        // the knowledge of what "off" is supposed to look like went with it. Anything still wearing our
        // sprite afterwards could not be put back, because nothing left in the process knew what it had
        // been. That is how a panel keeps its gold trim after the theme is switched off.
        //
        // Captured the first time a genuine woodpanel is seen and never cleared while the session lives.
        private static Original _vanillaPanel;
        private static Original _vanillaBadge;

        // The master gold switch AND this feature's own switch. Both default ON when unbound, which is the
        // state during the very first Awake if a bind ever moved after this class.
        private static bool Wanted =>
            (Configuration.ConfigManager.goldTheme == null || Configuration.ConfigManager.goldTheme.Value)
            && (Configuration.ConfigManager.themePanels == null || Configuration.ConfigManager.themePanels.Value);

        private static Sprite _panelSprite;
        private static Texture2D _panelTexture;
        private static Sprite _badgeSprite;
        private static Texture2D _badgeTexture;
        private static Color _builtFor;

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        [HarmonyPostfix]
        private static void InventoryGui_Awake_Postfix(InventoryGui __instance)
        {
            try
            {
                // A new scene means new Images; stale keys from the last world are dead Unity objects.
                _swapped.Clear();

                if (Wanted) Apply(__instance);
            }
            catch (Exception ex)
            {
                Diagnostics.Health("Panel theme", false, $"could not theme the inventory panels. Reason: {ex.Message}");
                Log.LogError(ex.ToString());
            }
        }

        public static void OnToggled()
        {
            try
            {
                if (Wanted)
                {
                    InventoryGui gui = InventoryGui.instance;
                    if (gui != null) Apply(gui);
                    return;
                }

                // Restore runs whether or not there is an InventoryGui. The old guard returned early on a
                // null one and took the restore with it, so switching the theme off anywhere the panels were
                // not currently instantiated left the ledger full and the swaps standing. SweepStrays is the
                // part that needs a live gui, and it no-ops quietly without one.
                Restore();
            }
            catch (Exception ex)
            {
                Log.LogError($"toggling the panel theme failed (non-fatal). Reason: {ex}");
            }
        }

        private static void Apply(InventoryGui gui)
        {
            int swapped = 0;
            int adopted = 0;

            foreach (RectTransform root in Roots(gui))
            {
                if (root == null) continue;

                Image[] images = root.GetComponentsInChildren<Image>(true);

                // The vanilla dressing of this root's OWN panel background - the biggest woodpanel under
                // it, not the first, because the first is as likely to be the repair badge as the panel.
                // Pass 2 restores adopted copies to this, which is the only honest answer available: a
                // copy made after our swap no longer carries a vanilla sprite for us to remember.
                Original vanilla = null;
                float vanillaArea = 0f;

                foreach (Image image in images)
                {
                    if (image == null || image.sprite == null) continue;
                    if (!image.sprite.name.StartsWith("woodpanel", StringComparison.Ordinal)) continue;

                    // woodpanel_flik_mask is not a panel - it is the tab-selected HIGHLIGHT, drawn tinted
                    // gold over the active tab. Swapping it for an opaque panel blacked the selection out.
                    if (image.sprite.name.EndsWith("_mask", StringComparison.Ordinal)) continue;

                    if (!_swapped.ContainsKey(image))
                    {
                        _swapped[image] = new Original
                        {
                            Sprite = image.sprite,
                            Material = image.material,
                            Color = image.color,
                            Type = image.type
                        };
                    }

                    RememberVanilla(image, _swapped[image]);

                    float area = Area(image);
                    if (area > vanillaArea) { vanillaArea = area; vanilla = _swapped[image]; }

                    Swap(image);
                    swapped++;
                }

                // ANOTHER MOD MAY COPY A PANEL BACKGROUND AFTER WE HAVE RE-SKINNED IT, and one does.
                // AzuExtendedPlayerInventory widens the crafting panel to hold the character preview: it
                // DISABLES the vanilla `Bkg` and draws its own `AzuEPI_PlayerBkg` over the pair, built from
                // the Bkg it found - which by then was already ours. The copy therefore carries our sprite
                // while being a different Image, so neither the woodpanel name test nor the swap ledger
                // could see it, and the whole character/crafting box drew themed but UNFRAMED. That is the
                // "need that to apply to the character and crafting" report, and it is not a merge bug.
                //
                // Adopting the copy costs nothing when there is none, and it also puts the copy back under
                // Restore(), so turning the gold off does not leave one black panel behind.
                foreach (Image image in images)
                {
                    if (!IsOurSprite(image) || _swapped.ContainsKey(image)) continue;

                    // NEVER RECORD OUR OWN SPRITE AS THE ORIGINAL, which is what the old fallback did when
                    // this root had no woodpanel to derive one from: Restore then faithfully "restored" the
                    // panel to VikingOS_Panel and it stayed gold forever, with the ledger insisting it had
                    // been put back. Second cause of the same report. The session-wide vanilla is used
                    // instead, and if even that is unknown the copy is left alone rather than adopted -
                    // an un-themed panel is a cosmetic miss, a permanently gold one is a bug.
                    Original restoreTo = vanilla ?? VanillaFor(image);
                    if (restoreTo == null) continue;

                    _swapped[image] = new Original
                    {
                        Sprite = restoreTo.Sprite,
                        Material = restoreTo.Material,
                        Color = restoreTo.Color,
                        Type = restoreTo.Type
                    };

                    Swap(image);
                    adopted++;
                }
            }

            Diagnostics.Health("Panel theme", true, adopted == 0
                ? $"{swapped} panel background(s) re-skinned black and gold"
                : $"{swapped} panel background(s) re-skinned black and gold, {adopted} adopted from another mod");
        }

        private static void Swap(Image image)
        {
            // The small woodpanel_flik badges (the Weight and Armor roundels, ~80x64) drown in the big
            // sprite's 16px border - at that size the frame ate the number it was framing, which is the
            // "border cuts off the weight" report. They get a thin-ring variant.
            Rect rect = image.rectTransform.rect;
            bool badge = Mathf.Min(rect.width, rect.height) < 120f;

            image.sprite = badge ? BadgeSprite() : PanelSprite();
            image.material = null;      // drop litpanel - flat, unlit, per instruction
            image.color = Color.white;
            image.type = Image.Type.Sliced;
        }

        // Keeps the biggest woodpanel ever seen as the panel original, and the smallest as the badge one -
        // the same size split Swap uses to decide which sprite to apply, so a stray badge is put back as a
        // badge rather than wearing a full panel's 16px border.
        private static void RememberVanilla(Image image, Original original)
        {
            if (image == null || original?.Sprite == null) return;

            Rect rect = image.rectTransform.rect;
            bool badge = Mathf.Min(rect.width, rect.height) < 120f;

            if (badge)
            {
                if (_vanillaBadge == null) _vanillaBadge = original;
                return;
            }

            if (_vanillaPanel == null) _vanillaPanel = original;
        }

        private static Original VanillaFor(Image image)
        {
            if (image == null) return _vanillaPanel;

            Rect rect = image.rectTransform.rect;
            bool badge = Mathf.Min(rect.width, rect.height) < 120f;

            return (badge ? _vanillaBadge : _vanillaPanel) ?? _vanillaPanel ?? _vanillaBadge;
        }

        private static void PutBack(Image image, Original original)
        {
            image.sprite = original.Sprite;
            image.material = original.Material;
            image.color = original.Color;
            image.type = original.Type;
        }

        // OFF HAS TO MEAN OFF, and the ledger alone could never promise that.
        //
        // Restoring what we remember swapping is necessary and not sufficient: the standing rule is that a
        // sprite is not an identity, and it cuts both ways. Another mod can COPY a themed Image at any
        // moment - AzuExtendedPlayerInventory does exactly this to the crafting panel - and a copy made
        // after our swap is wearing our sprite while being an Image no ledger has ever heard of. Restore
        // walked past it and it kept its gold trim, which is the *"several items retain the gold gilted
        // trim even when switched off"* report.
        //
        // So the ledger is replayed first, and then the roots are SWEPT for anything still drawing one of
        // our sprites - recognised by what is drawn rather than by what we remember doing, which is the only
        // test a copy cannot slip through. Strays go back to the session's remembered vanilla dressing.
        private static void Restore()
        {
            foreach (KeyValuePair<Image, Original> pair in _swapped)
            {
                if (pair.Key == null) continue;   // Unity's destroyed-object null

                PutBack(pair.Key, pair.Value);
            }

            _swapped.Clear();

            int strays = SweepStrays();

            Diagnostics.Health("Panel theme", true, strays == 0
                ? "restored - no panel is still wearing a VikingOS sprite"
                : $"restored, and {strays} stray copy/copies of our sprite were swept back to vanilla");
        }

        // Inactive included: a panel that is hidden right now is one the player will open later, and it
        // would open still gilded.
        private static int SweepStrays()
        {
            InventoryGui gui = InventoryGui.instance;
            if (gui == null) return 0;

            int strays = 0;

            foreach (RectTransform root in Roots(gui))
            {
                if (root == null) continue;

                foreach (Image image in root.GetComponentsInChildren<Image>(true))
                {
                    if (image == null || !IsOurSprite(image)) continue;

                    Original vanilla = VanillaFor(image);

                    if (vanilla == null)
                    {
                        // Nothing in this session ever saw what this panel looked like before we touched it.
                        // Said out loud rather than left as a mystery gold rectangle.
                        Diagnostics.Health("Panel theme", false,
                            $"\"{image.name}\" is still wearing a VikingOS sprite and no vanilla original was ever " +
                            $"recorded for it this session, so it cannot be put back. Reload the world to clear it.");
                        continue;
                    }

                    PutBack(image, vanilla);
                    strays++;
                }
            }

            return strays;
        }

        private static IEnumerable<RectTransform> Roots(InventoryGui gui)
        {
            yield return gui.m_player;
            yield return gui.m_crafting;
            yield return gui.m_info;
            yield return gui.m_container;
        }

        // ---- where the panel BOXES are ---------------------------------------------------------------

        // The visible panel backgrounds, for anything that needs to know where the boxes the player sees
        // actually are. PanelFrame needs exactly that, and taking the set from here is what makes the gilt
        // frames line up with the panels BY CONSTRUCTION.
        //
        // The alternative - measuring m_player/m_crafting/m_info/m_container themselves - does not work,
        // and the tester's screenshot is what proved it: those RectTransforms do not bound their own
        // content. Live dump, stock game: `Player` is a 570x287 rect while the inventory drawn inside it is
        // half as tall again, and AzuExtendedPlayerInventory hangs whole extra boxes off it. Frames built
        // from those rects cut straight through the panels they were meant to wrap.
        //
        // A background image, on the other hand, IS the box - it is the thing being drawn, at exactly the
        // size it is drawn - and it is the same set this class re-skins, so the frame and the fill can
        // never disagree about what counts as a panel.
        public static void CollectBackgrounds(InventoryGui gui, List<RectTransform> into)
        {
            into.Clear();
            if (gui == null) return;

            foreach (RectTransform root in Roots(gui))
            {
                if (root == null || !root.gameObject.activeInHierarchy) continue;

                // Active only: an inactive panel is not a box on screen, and a frame around one would be a
                // gilt rectangle floating over nothing.
                foreach (Image image in root.GetComponentsInChildren<Image>(false))
                {
                    if (IsPanelBackground(image)) into.Add(image.rectTransform);
                }
            }
        }

        // Why each of the four panels did or did not contribute a background, in one string.
        //
        // Written because three rounds of frame bugs were all diagnosed from a screenshot and a tape
        // measure, and the crafting panel in particular had never once appeared in a trace - which could
        // mean its root is inactive, its background Image is disabled, or its sprite is not one we
        // recognise, and those need completely different fixes. It answered on the first run: the sprite
        // WAS one of ours, on an Image that was not (see Apply's second pass). Diagnostic only; called
        // from the trace, and worth keeping - it is the only view of what another mod has done in here.
        public static string DescribeBackgrounds(InventoryGui gui)
        {
            if (gui == null) return "no InventoryGui";

            var sb = new System.Text.StringBuilder();

            foreach (RectTransform root in Roots(gui))
            {
                if (root == null) { sb.Append("\n  <null root>"); continue; }

                if (!root.gameObject.activeInHierarchy)
                {
                    sb.Append($"\n  {root.name}: INACTIVE root - contributes nothing");
                    continue;
                }

                int accepted = 0;
                var candidates = new List<Image>();

                foreach (Image image in root.GetComponentsInChildren<Image>(false))
                {
                    if (image == null) continue;
                    if (IsPanelBackground(image)) accepted++;
                    candidates.Add(image);
                }

                sb.Append($"\n  {root.name}: {accepted} accepted, {candidates.Count} active Image(s)");

                // The biggest handful, ACCEPTED OR NOT, with their sprite names. The sprite-name rule only
                // knows vanilla's woodpanel family and our own swaps, so a panel replaced by another mod
                // (AAA_Crafting rebuilds this one) is invisible to it and would otherwise be reported as a
                // flat zero with nothing to act on. This says what is actually being drawn there.
                candidates.Sort((a, b) => Area(b).CompareTo(Area(a)));

                for (int i = 0; i < candidates.Count && i < 4; i++)
                {
                    Image im = candidates[i];
                    Rect r = im.rectTransform.rect;
                    sb.Append($"\n      {(IsPanelBackground(im) ? "USED" : "skip")} {im.name} " +
                              $"sprite={(im.sprite == null ? "<none>" : im.sprite.name)} " +
                              $"{r.width:0}x{r.height:0} enabled={im.enabled} alpha={im.color.a:0.00}");
                }
            }

            return sb.ToString();
        }

        private static float Area(Image image)
        {
            if (image == null) return 0f;
            Rect r = image.rectTransform.rect;
            return Mathf.Abs(r.width * r.height);
        }

        // Vanilla's woodpanel family, or one this class has already swapped - after a swap the sprite is
        // called VikingOS_Panel, so the name test alone would stop recognising our own panels the moment
        // the theme was applied.
        public static bool IsPanelBackground(Image image)
        {
            if (image == null || !image.enabled || image.sprite == null) return false;
            if (_swapped.ContainsKey(image)) return true;

            // A COPY of one of ours, made by another mod after we swapped - see Apply's second pass. The
            // ledger cannot know it and the woodpanel name test cannot see it, but it is unmistakably a
            // panel background: nothing else in the game is wearing this sprite.
            if (IsOurSprite(image)) return true;

            string name = image.sprite.name;
            return name.StartsWith("woodpanel", StringComparison.Ordinal)
                && !name.EndsWith("_mask", StringComparison.Ordinal);   // the tab highlight, not a panel
        }

        // By reference first, and by name as well because a change of gold colour rebuilds the sprite and
        // destroys the old one - a copy left holding that destroyed sprite is still a copy of ours.
        private static bool IsOurSprite(Image image)
        {
            if (image == null || image.sprite == null) return false;
            if (image.sprite == _panelSprite || image.sprite == _badgeSprite) return true;

            string name = image.sprite.name;
            return name == "VikingOS_Panel" || name == "VikingOS_Badge";
        }

        // ---- the sprite ------------------------------------------------------------------------------

        // One 9-slice panel: near-black fill, gold double border with a shadow seam, corners handled by
        // the slicing. Rebuilt if the player changes their gold colour; ppu 50 matches the vanilla
        // woodpanels so the border thickness reads in the same units theirs did.
        private static Sprite PanelSprite()
        {
            Color gold = ThemeGold();
            Color fill = ThemeFill();

            // ⚠️ THE FILL IS PART OF THE CACHE KEY NOW. It used to be a constant, so the gold colour alone
            // was a complete description of this sprite; with the panel colour a setting, keying on gold
            // only would leave the old near-black on screen until something else happened to change the
            // metal - which reads exactly like the setting doing nothing.
            if (_panelSprite != null && _builtFor == gold && _panelFillBuiltFor == fill) return _panelSprite;

            _builtFor = gold;
            _panelFillBuiltFor = fill;

            const int size = 96;
            const int border = 16;

            if (_panelTexture == null)
            {
                _panelTexture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "VikingOS_Panel",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
            }

            var goldDark = new Color(gold.r * 0.45f, gold.g * 0.45f, gold.b * 0.45f, 1f);
            Color edge = EdgeSeam(fill);

            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Distance to the nearest edge decides the ring: outer seam, bright gold, dark gold,
                    // inner seam, then fill. The rings only exist inside the 16px border, so slicing
                    // stretches pure fill.
                    int d = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));

                    Color c;
                    if (d < 1) c = edge;
                    else if (d < 4) c = gold;
                    else if (d < 5) c = goldDark;
                    else if (d < 7) c = edge;
                    else if (d < border) c = Color.Lerp(new Color(fill.r * 1.6f, fill.g * 1.6f, fill.b * 1.5f, fill.a), fill, (d - 7) / 9f);
                    else c = fill;

                    pixels[y * size + x] = c;
                }
            }

            _panelTexture.SetPixels(pixels);
            _panelTexture.Apply(updateMipmaps: false);

            if (_panelSprite != null) UnityEngine.Object.Destroy(_panelSprite);

            _panelSprite = Sprite.Create(_panelTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                pixelsPerUnit: 50f, extrude: 0, meshType: SpriteMeshType.FullRect,
                border: new Vector4(border, border, border, border));
            _panelSprite.name = "VikingOS_Panel";

            return _panelSprite;
        }

        // The thin-ring sibling for the small badge roundels (Weight, Armor): same fill, same gold, but a
        // 6px border - one gold line and a seam - so an 80x64 badge is still mostly interior.
        private static Sprite BadgeSprite()
        {
            Color gold = ThemeGold();
            Color fill = ThemeFill();

            if (_badgeSprite != null && _badgeBuiltFor == gold && _badgeFillBuiltFor == fill) return _badgeSprite;

            _badgeBuiltFor = gold;
            _badgeFillBuiltFor = fill;

            const int size = 32;
            const int border = 6;

            if (_badgeTexture == null)
            {
                _badgeTexture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "VikingOS_Badge",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
            }

            Color edge = EdgeSeam(fill);

            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int d = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));

                    Color c;
                    if (d < 1) c = edge;
                    else if (d < 3) c = gold;
                    else if (d < 4) c = edge;
                    else c = fill;

                    pixels[y * size + x] = c;
                }
            }

            _badgeTexture.SetPixels(pixels);
            _badgeTexture.Apply(updateMipmaps: false);

            if (_badgeSprite != null) UnityEngine.Object.Destroy(_badgeSprite);

            _badgeSprite = Sprite.Create(_badgeTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                pixelsPerUnit: 50f, extrude: 0, meshType: SpriteMeshType.FullRect,
                border: new Vector4(border, border, border, border));
            _badgeSprite.name = "VikingOS_Badge";

            return _badgeSprite;
        }

        private static Color _badgeBuiltFor;
        private static Color _panelFillBuiltFor;
        private static Color _badgeFillBuiltFor;

        // ---- where these two sprites get their colours -------------------------------------------------
        //
        // THE PANELS VALHEIM ALREADY OWNS ARE THE BIGGEST DARK SURFACES ON SCREEN - the inventory, the
        // container, the crafting box - and until 0.9.0 their fill was a constant in this file that no
        // setting anywhere could reach. A player who lightened the VikingOS windows and found the inventory
        // still pitch black would reasonably conclude the setting was broken, so both read the same entry.
        //
        // The re-skin keeps its own slightly lower opacity floor: these sit over the game world rather than
        // over a window, and Valheim's own woodpanels are not fully opaque either.

        private static Color ThemeGold()
        {
            return Configuration.ConfigManager.uiGoldColour != null
                ? Configuration.ConfigManager.uiGoldColour.Value
                : new Color(0.80f, 0.62f, 0.26f, 1f);
        }

        private static Color ThemeFill()
        {
            Color c = Configuration.ConfigManager.uiPanelColour != null
                ? Configuration.ConfigManager.uiPanelColour.Value
                : new Color(0.075f, 0.065f, 0.051f, 1f);

            float a = Configuration.ConfigManager.uiPanelOpacity != null
                ? Configuration.ConfigManager.uiPanelOpacity.Value
                : 0.955f;

            // 0.94 at the shipped 0.955 opacity, which is the constant this replaced.
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(a * 0.984f));
        }

        // The dark seam between the gold ring and the fill. Derived rather than constant so it stays a SEAM
        // on a light panel instead of becoming a black bar drawn across it - the one place a fixed near-black
        // would have survived the change and looked like a bug.
        private static Color EdgeSeam(Color fill)
        {
            return new Color(fill.r * 0.45f, fill.g * 0.45f, fill.b * 0.45f, 1f);
        }
    }
}
