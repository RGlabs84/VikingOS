using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace BarrkUI.ChatOverhaul
{
    // Bakes shared items' inventory icons into a runtime TMP sprite asset, so a share line in the chat
    // log carries the item's actual icon inline instead of a generic ✦ marker. Client-only.
    //
    // WHY A BAKE AND NOT THE SPRITE DIRECTLY. TMP renders inline images only out of a TMP_SpriteAsset,
    // and Valheim's item icons live on compressed atlas pages (BC7, not CPU-readable) that no sprite
    // asset knows about. So each icon is copied ONCE, on first share, through a RenderTexture blit -
    // which works on unreadable textures because it never leaves the GPU until our own ReadPixels - into
    // one readable atlas page of ours that IS a sprite asset.
    //
    // HOW IT REACHES THE CHAT TEXT. The same fallback-chain mechanism the emote atlas uses: if the emote
    // pages exist, this asset rides their page-zero fallback list (EmoteRenderer.AssignToChat calls
    // EnsureAttached after every assignment, covering rebuilds); if the player disabled emotes entirely,
    // this asset is assigned to the chat text directly. Name lookups traverse the chain either way.
    //
    // The atlas is per-session state: entries resolve against the current world's ObjectDB, and the
    // sprite names encode prefab+variant which may mean different art under a different mod list.
    // SessionState.Reset clears it with the share cache.
    internal static class ItemIconSprites
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ItemIcons");

        private const int Cell = 48;              // matches the static emote tier, so line metrics agree
        private const int PageSize = 1024;        // 21x21 cells - far more than a session ever shares
        private const string SpritePrefix = "buiitem_";

        private static readonly Dictionary<string, string> _markup = new Dictionary<string, string>();

        private static Texture2D _atlas;
        private static TMP_SpriteAsset _asset;
        private static int _cursorX;
        private static int _cursorY;
        private static bool _full;

        // The TMP sprite name for this entry's icon, baking it into the atlas on first sight. Returns
        // false when there is no icon, the page is full, or anything about the copy fails - the caller
        // then falls back to the plain ✦ marker and nothing is lost but the picture.
        public static bool TryGetSpriteName(ItemShareEntry entry, out string spriteName)
        {
            spriteName = null;

            try
            {
                if (!RunMode.HasUI || entry?.Icon == null) return false;

                string key = SpriteNameFor(entry);

                if (_markup.TryGetValue(key, out string known))
                {
                    spriteName = known;
                    EnsureAttached();
                    return known != null;   // null is a remembered failure - don't retry every message
                }

                bool baked = Bake(key, entry.Icon);
                _markup[key] = baked ? key : null;

                if (baked)
                {
                    spriteName = key;
                    EnsureAttached();
                }
                return baked;
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(TryGetSpriteName)} failed (non-fatal, share line falls back to text). Reason: {ex}");
                return false;
            }
        }

        // TMP name lookups are effectively identifiers - lowercase alphanumerics only, so a prefab name
        // with spaces or punctuation (modded items) cannot break the tag.
        private static string SpriteNameFor(ItemShareEntry entry)
        {
            var sb = new StringBuilder(SpritePrefix, SpritePrefix.Length + entry.PrefabName.Length + 4);
            foreach (char c in entry.PrefabName)
            {
                sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_');
            }
            sb.Append('_').Append(entry.Variant);
            return sb.ToString();
        }

        // ---- the bake --------------------------------------------------------------------------------

        private static bool Bake(string name, Sprite icon)
        {
            if (_full) return false;

            Texture2D src = icon.texture;
            if (src == null) return false;

            EnsureAtlas();

            if (_cursorY + Cell > PageSize)
            {
                _full = true;
                Log.LogWarning($"item icon page is full after {_markup.Count} icons - further shares show as text only this session.");
                return false;
            }

            int cx = _cursorX;
            int cy = _cursorY;    // top-down page coordinates, converted at glyph time

            // GPU-side copy of just this sprite's atlas region into a cell-sized RT, then read back into
            // our own page. Works on the compressed, unreadable icon atlas because Blit is a draw, not a
            // memory read.
            Rect tr = icon.textureRect;
            RenderTexture rt = RenderTexture.GetTemporary(Cell, Cell, 0, RenderTextureFormat.ARGB32);
            RenderTexture prev = RenderTexture.active;
            try
            {
                GL.Clear(false, true, Color.clear);
                Graphics.Blit(src, rt,
                    new Vector2(tr.width / src.width, tr.height / src.height),
                    new Vector2(tr.x / src.width, tr.y / src.height));

                RenderTexture.active = rt;
                // Destination is texture space (bottom-up): row 0 of the page is its bottom.
                _atlas.ReadPixels(new Rect(0, 0, Cell, Cell), cx, PageSize - cy - Cell, false);
                _atlas.Apply(updateMipmaps: false);
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }

            _cursorX += Cell;
            if (_cursorX + Cell > PageSize)
            {
                _cursorX = 0;
                _cursorY += Cell;
            }

            int index = _asset.spriteGlyphTable.Count;
            var glyph = new TMP_SpriteGlyph
            {
                index = (uint)index,
                glyphRect = new GlyphRect(cx, PageSize - cy - Cell, Cell, Cell),
                // Same metrics family as the emote cells, so an icon sits on the text line the way an
                // emote does instead of at its own height.
                metrics = new GlyphMetrics(Cell, Cell, 0f, Cell * 0.82f, Cell + 2),
                scale = 1f
            };
            _asset.spriteGlyphTable.Add(glyph);
            _asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, glyph) { name = name, scale = 1f });
            _asset.UpdateLookupTables();

            Diagnostics.Trace(() => $"baked item icon \"{name}\" into atlas cell ({cx},{cy}).");
            return true;
        }

        private static void EnsureAtlas()
        {
            if (_atlas != null && _asset != null) return;

            _atlas = new Texture2D(PageSize, PageSize, TextureFormat.RGBA32, mipChain: false)
            {
                name = "VikingOS_ItemIcons",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            // A fresh RGBA32 texture's contents are undefined - clear it or unbaked cells shimmer.
            var clear = new Color32[PageSize * PageSize];
            _atlas.SetPixels32(clear);
            _atlas.Apply(updateMipmaps: false);

            _asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            _asset.name = "VikingOS_ItemIcons";
            _asset.spriteSheet = _atlas;
            _asset.hideFlags = HideFlags.HideAndDontSave;

            Shader shader = Shader.Find("TextMeshPro/Sprite");
            _asset.material = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { mainTexture = _atlas };

            // pointSize = cell height makes TMP scale the icon with the chat's font size - the same trick
            // EmoteRenderer.TrySetFaceInfo documents.
            TrySetFaceInfo(_asset);
        }

        // Wire this asset into whatever sprite chain the chat text currently has. Called after every bake
        // AND from EmoteRenderer.AssignToChat, because either side can be (re)built last: the emote atlas
        // swap replaces the primary asset and with it the fallback list this rode on.
        public static void EnsureAttached()
        {
            if (_asset == null) return;

            Chat chat = Chat.instance;
            if (chat == null || chat.m_output == null) return;

            TMP_SpriteAsset primary = chat.m_output.spriteAsset;

            if (primary == null)
            {
                chat.m_output.spriteAsset = _asset;
                chat.m_output.SetAllDirty();
                return;
            }

            if (ReferenceEquals(primary, _asset)) return;

            primary.fallbackSpriteAssets = primary.fallbackSpriteAssets ?? new List<TMP_SpriteAsset>();
            if (!primary.fallbackSpriteAssets.Contains(_asset))
            {
                primary.fallbackSpriteAssets.Add(_asset);
                chat.m_output.SetAllDirty();
            }
        }

        // Called from SessionState.Reset - the icons were resolved against the ObjectDB that is going
        // away, and the chat text they were attached to is being destroyed with the scene.
        public static void Clear()
        {
            if (_asset != null) UnityEngine.Object.Destroy(_asset);
            if (_atlas != null) UnityEngine.Object.Destroy(_atlas);
            _asset = null;
            _atlas = null;
            _markup.Clear();
            _cursorX = 0;
            _cursorY = 0;
            _full = false;
        }

        private static void TrySetFaceInfo(TMP_SpriteAsset asset)
        {
            try
            {
                System.Reflection.FieldInfo field = null;
                for (Type t = asset.GetType(); t != null && field == null; t = t.BaseType)
                {
                    field = t.GetField("m_FaceInfo",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                }
                if (field == null) return;

                field.SetValue(asset, new FaceInfo
                {
                    pointSize = Cell,
                    scale = 1f,
                    lineHeight = Cell * 1.1f,
                    ascentLine = Cell * 0.82f,
                    descentLine = -Cell * 0.18f
                });

                for (Type t = asset.GetType(); t != null; t = t.BaseType)
                {
                    System.Reflection.FieldInfo version = t.GetField("m_Version",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    if (version != null) { version.SetValue(asset, "1.1.0"); break; }
                }
            }
            catch (Exception ex)
            {
                Log.LogWarning($"could not set the item icon face info - icons may render oversized. Reason: {ex.Message}");
            }
        }
    }
}
