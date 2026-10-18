using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SharedMedia;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace BarrkUI.ChatOverhaul
{
    // Turns the merged emote library (EmoteSources: embedded + local packs + server) into things TMP can
    // draw inline, and :tokens: into the markup that draws them. Client-only.
    //
    // HOW AN EMOTE GETS ON SCREEN. Valheim's chat log is one TextMeshProUGUI (Terminal.m_output,
    // decompile 35693). TMP renders inline images through <sprite> tags resolved against the text's
    // sprite asset AND that asset's fallback chain - which is what makes a multi-page atlas work: page
    // one is assigned to the text, every further page hangs off it as a fallback, and a name lookup
    // walks the chain.
    //
    // THE PAGE LAYOUT, and the two rules that force it:
    //
    //   - TMP's animation tag (<sprite anim="first,last,fps">) indexes glyphs in the PRIMARY asset only.
    //     So every animated emote's frames live on page zero, consecutively, and the page is 4096 wide
    //     to hold a smartphone-sized animated set.
    //   - Name lookups DO traverse fallbacks, so static emotes fill ordinary 2048-wide pages after it,
    //     as many as needed.
    //
    // CELLS ARE VARIABLE WIDTH. Height is fixed per tier (that is what makes shelf-packing trivial and
    // line metrics uniform) but width follows the source's aspect up to 4:1 - a wide banner emote stays
    // wide instead of being letterboxed into a square.
    //
    // THE BUILD IS A COROUTINE. The embedded library alone is ~2,000 images; decoding them synchronously
    // at login would be a multi-second hitch. Sliced at a few milliseconds a frame it finishes in a few
    // seconds of background work, and chat simply shows plain :tokens: until the swap - which is atomic:
    // the finished pages replace the old ones in one assignment, never a half-built state.
    internal static class EmoteRenderer
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Emotes");

        private const int AnimCellH = 56;
        private const int StaticCellH = 48;
        private const int MaxAspect = 4;              // widest cell = MaxAspect * cell height

        private const int AnimPageW = 4096;
        private const int AnimPageMaxH = 2048;
        private const int StaticPageW = 2048;
        private const int StaticPageMaxH = 2048;

        private const int MaxGifFrames = 14;          // evenly sampled, so the loop keeps its whole arc
        private const double BuildBudgetMs = 6.0;     // decode time per frame before yielding

        // What a shortcode looks like is EmoteNames' business: it is the same rule the picker's autocomplete and completion use.
        private static readonly Regex TokenRegex = EmoteNames.Closed;

        private sealed class Emote
        {
            public string Markup;
        }

        // What the picker draws: one entry per emote, pointing at its first frame's cell in the atlas.
        // Rebuilt with the atlas, and handed out as the same list instance - the picker treats it as
        // read-only and re-reads it whenever PreviewVersion moves.
        public sealed class Preview
        {
            public string Name;
            public Texture2D Tex;
            public Rect Uv;                // normalised, bottom-left origin - GUI.DrawTextureWithTexCoords space
            public float WidthOverHeight;
            public bool Animated;
        }

        private static readonly List<Preview> _previews = new List<Preview>();
        public static IReadOnlyList<Preview> Previews => _previews;
        public static int PreviewVersion { get; private set; }

        private static readonly Dictionary<string, Emote> _emotes = new Dictionary<string, Emote>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<TMP_SpriteAsset> _assets = new List<TMP_SpriteAsset>();
        private static readonly List<Texture2D> _textures = new List<Texture2D>();

        // Kept alongside the atlas so EmoteZoom (hover-to-enlarge) can re-decode one emote's own bytes at
        // full resolution on demand, instead of stretching its small, shared atlas cell. Same lifetime as
        // the atlas: rebuilt whenever it is, read-only to everyone else.
        private static readonly Dictionary<string, EmoteSource> _sourcesByName = new Dictionary<string, EmoteSource>(StringComparer.OrdinalIgnoreCase);

        public static bool TryGetSource(string name, out EmoteSource source) => _sourcesByName.TryGetValue(name, out source);

        private static Coroutine _build;
        private static bool _rebuildQueued;

        public static bool IsReady(string name) => _emotes.ContainsKey(name);
        public static int Count => _emotes.Count;

        public static void OnLibraryChanged()
        {
            RequestBuild();
        }

        public static void RequestBuild()
        {
            if (!RunMode.HasUI || Plugin.Instance == null) return;

            if (_build != null)
            {
                _rebuildQueued = true;    // finish the current pass, then run again with the new inputs
                return;
            }

            _build = Plugin.Instance.StartCoroutine(BuildRoutine());
        }

        // ---- token expansion (called from ChatMessagePatch output prefixes) --------------------------

        public static string Expand(string text)
        {
            if (!RunMode.HasUI) return text;
            if (string.IsNullOrEmpty(text)) return text;
            if (text.IndexOf(':') < 0) return text;   // the cheap reject - most lines have no colon
            if (_emotes.Count == 0) return text;

            return TokenRegex.Replace(text, match =>
                _emotes.TryGetValue(match.Groups[1].Value, out Emote emote)
                    ? emote.Markup
                    : match.Value);   // not an emote anyone offers - leave the text exactly as typed
        }

        // ---- the build -------------------------------------------------------------------------------

        private sealed class Prepared
        {
            public string Name;
            public List<Color32[]> Frames;
            public int W;                  // cell width; height is the tier's cell height
            public float Fps;
            public bool Animated => Frames.Count > 1;
        }

        private static IEnumerator BuildRoutine()
        {
            var watch = new System.Diagnostics.Stopwatch();
            watch.Start();

            List<EmoteSource> sources = EmoteSources.Gather();

            _sourcesByName.Clear();
            foreach (EmoteSource source in sources) _sourcesByName[source.Name] = source;

            var prepared = new List<Prepared>(sources.Count);
            double sliceStart = watch.Elapsed.TotalMilliseconds;

            foreach (EmoteSource source in sources)
            {
                Prepared p = null;
                try
                {
                    p = Decode(source);
                }
                catch (Exception ex)
                {
                    Log.LogWarning($"emote '{source.Name}' failed to decode - skipped. Reason: {ex.Message}");
                }

                if (p != null) prepared.Add(p);

                if (watch.Elapsed.TotalMilliseconds - sliceStart > BuildBudgetMs)
                {
                    yield return null;
                    sliceStart = watch.Elapsed.TotalMilliseconds;
                }
            }

            // Deterministic page layout for a given set: animated first (page zero is theirs by
            // necessity), then statics, both alphabetical.
            prepared.Sort((a, b) =>
                a.Animated != b.Animated
                    ? (a.Animated ? -1 : 1)
                    : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

            try
            {
                Commit(prepared);
            }
            catch (Exception ex)
            {
                Log.LogError($"building the emote atlas failed (non-fatal, emotes show as text). Reason: {ex}");
            }

            Log.LogInfo($"emote atlas: {_emotes.Count} emote(s) across {_assets.Count} page(s) in {watch.Elapsed.TotalSeconds:0.0}s of background work.");

            _build = null;
            if (_rebuildQueued)
            {
                _rebuildQueued = false;
                RequestBuild();
            }
        }

        private static Prepared Decode(EmoteSource source)
        {
            byte[] bytes = source.Load?.Invoke();
            if (bytes == null) return null;

            int cellH = source.Gif ? AnimCellH : StaticCellH;
            int maxW = cellH * MaxAspect;

            if (source.Gif)
            {
                if (!GifDecoder.TryDecode(bytes, out int w, out int h, out List<GifDecoder.Frame> frames)) return null;

                int take = Mathf.Min(frames.Count, MaxGifFrames);
                float totalDelay = 0f;
                foreach (GifDecoder.Frame f in frames) totalDelay += Mathf.Max(0.02f, f.DelaySeconds);

                int outW = FitWidth(w, h, cellH, maxW);
                var cellFrames = new List<Color32[]>(take);

                for (int i = 0; i < take; i++)
                {
                    // Evenly sampled across the whole animation, not truncated - a wave that never
                    // comes back down reads as broken.
                    GifDecoder.Frame f = frames[(int)((long)i * frames.Count / take)];
                    cellFrames.Add(GifEncoder.Resize(f.Pixels, w, h, outW, cellH));
                }

                return new Prepared
                {
                    Name = source.Name,
                    Frames = cellFrames,
                    W = outW,
                    Fps = take > 1 ? Mathf.Clamp(frames.Count / totalDelay, 1f, 30f) : 1f
                };
            }

            Texture2D tex = null;
            try
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                if (!LoadImage(tex, bytes)) return null;

                int outW = FitWidth(tex.width, tex.height, cellH, maxW);

                // GetPixels32 rows are bottom-up; the atlas convention is top-down - flip via resample
                // input by reversing rows first (cheap at these sizes).
                Color32[] src = tex.GetPixels32();
                FlipRows(src, tex.width, tex.height);

                return new Prepared
                {
                    Name = source.Name,
                    Frames = new List<Color32[]> { GifEncoder.Resize(src, tex.width, tex.height, outW, cellH) },
                    W = outW,
                    Fps = 1f
                };
            }
            finally
            {
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
        }

        private static int FitWidth(int srcW, int srcH, int cellH, int maxW)
        {
            if (srcW <= 0 || srcH <= 0) return cellH;
            return Mathf.Clamp(Mathf.RoundToInt(cellH * (srcW / (float)srcH)), 8, maxW);
        }

        // Internal, not private: EmoteZoom re-decodes one emote's own bytes at full resolution and needs
        // the same bottom-up/top-down conversion this file already works out for the atlas.
        internal static void FlipRows(Color32[] pixels, int w, int h)
        {
            var row = new Color32[w];
            for (int y = 0; y < h / 2; y++)
            {
                int a = y * w, b = (h - 1 - y) * w;
                Array.Copy(pixels, a, row, 0, w);
                Array.Copy(pixels, b, pixels, a, w);
                Array.Copy(row, 0, pixels, b, w);
            }
        }

        // ---- pages -----------------------------------------------------------------------------------

        private sealed class Page
        {
            public int W;
            public int MaxH;
            public int CellH;
            public int X;
            public int Y;
            public Color32[] Pixels;       // allocated at MaxH, trimmed at texture time
            public int UsedH;
            public int TexH;               // set once the trimmed texture exists
            public TMP_SpriteAsset Asset;

            public bool TryPlace(int w, out int x, out int y)
            {
                if (X + w > W)
                {
                    X = 0;
                    Y += CellH;
                }
                if (Y + CellH > MaxH)
                {
                    x = 0; y = 0;
                    return false;
                }

                x = X; y = Y;
                X += w;
                UsedH = Y + CellH;
                return true;
            }
        }

        private static void Commit(List<Prepared> prepared)
        {
            // The old generation is torn down only AFTER the new one is fully built, so a failed build
            // above leaves the previous emotes working.
            var pages = new List<Page>();
            var animPage = new Page { W = AnimPageW, MaxH = AnimPageMaxH, CellH = AnimCellH, Pixels = new Color32[AnimPageW * AnimPageMaxH] };
            Page staticPage = null;

            var placedEmotes = new List<(Prepared emote, Page page, int firstGlyph, List<(int x, int y)> cells)>();
            bool animPageUsed = false;
            int droppedAnims = 0;

            foreach (Prepared p in prepared)
            {
                if (p.Animated)
                {
                    var cells = new List<(int, int)>(p.Frames.Count);
                    bool fits = true;

                    foreach (Color32[] _ in p.Frames)
                    {
                        if (!animPage.TryPlace(p.W, out int x, out int y)) { fits = false; break; }
                        cells.Add((x, y));
                    }

                    if (!fits) { droppedAnims++; continue; }

                    animPageUsed = true;
                    placedEmotes.Add((p, animPage, 0, cells));   // glyph indices assigned later
                }
                else
                {
                    // TryPlace ADVANCES the cursor when it succeeds, so it is called at most once per
                    // page here - probing and then placing again would burn a cell.
                    int x, y;

                    if (staticPage == null || !staticPage.TryPlace(p.W, out x, out y))
                    {
                        staticPage = new Page { W = StaticPageW, MaxH = StaticPageMaxH, CellH = StaticCellH, Pixels = new Color32[StaticPageW * StaticPageMaxH] };
                        pages.Add(staticPage);

                        if (!staticPage.TryPlace(p.W, out x, out y)) continue;   // wider than an empty page - impossible by the aspect clamp
                    }

                    placedEmotes.Add((p, staticPage, 0, new List<(int, int)> { (x, y) }));
                }
            }

            if (droppedAnims > 0)
            {
                Log.LogWarning($"the animation page is full - {droppedAnims} animated emote(s) were not rendered. " +
                               "Fewer or shorter animated GIFs will bring them back.");
            }

            var orderedPages = new List<Page>();
            if (animPageUsed) orderedPages.Add(animPage);
            orderedPages.AddRange(pages);

            if (orderedPages.Count == 0)
            {
                Swap(new Dictionary<string, Emote>(StringComparer.OrdinalIgnoreCase), new List<TMP_SpriteAsset>(), new List<int>(), new List<Texture2D>(), new List<Preview>());
                return;
            }

            // Blit every cell into its page's pixel buffer.
            foreach ((Prepared emote, Page page, int _, List<(int x, int y)> cells) in placedEmotes)
            {
                for (int f = 0; f < emote.Frames.Count; f++)
                {
                    (int cx, int cy) = cells[f];
                    Color32[] frame = emote.Frames[f];

                    for (int y = 0; y < page.CellH; y++)
                    {
                        Array.Copy(frame, y * emote.W, page.Pixels, (cy + y) * page.W + cx, emote.W);
                    }
                }
            }

            // Textures and sprite assets - the Unity-object half, done in one pass at the end.
            var newAssets = new List<TMP_SpriteAsset>();
            var newAssetCellH = new List<int>();
            var newTextures = new List<Texture2D>();
            var newEmotes = new Dictionary<string, Emote>(StringComparer.OrdinalIgnoreCase);
            var newPreviews = new List<Preview>();

            var glyphCursor = new Dictionary<Page, int>();

            foreach (Page page in orderedPages)
            {
                int texH = Mathf.Max(4, ((page.UsedH + 3) / 4) * 4);

                var tex = new Texture2D(page.W, texH, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "VikingOS_Emotes",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,

                    // Unity collects runtime-created objects on every scene load unless told otherwise,
                    // and NOTHING triggers a rebuild on a plain menu-and-back trip - the atlas only
                    // rebuilds when the library changes. Without the flag, one world reload and every
                    // emote in chat goes blank for the rest of the session (CHECK-ON-THIS.md §4; Fatty
                    // lost a texture to exactly this). The sprite asset and its material are runtime
                    // objects with the same lifetime and get the same flag below.
                    hideFlags = HideFlags.HideAndDontSave
                };

                // Page rows are top-down; texture rows are bottom-up. Flip whole rows at blit time.
                var texPixels = new Color32[page.W * texH];
                for (int y = 0; y < page.UsedH; y++)
                {
                    Array.Copy(page.Pixels, y * page.W, texPixels, (texH - 1 - y) * page.W, page.W);
                }
                tex.SetPixels32(texPixels);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

                var asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                asset.name = "VikingOS_Emotes_" + newAssets.Count;
                asset.hideFlags = HideFlags.HideAndDontSave;
                asset.spriteSheet = tex;

                Shader shader = Shader.Find("TextMeshPro/Sprite");
                asset.material = new Material(shader != null ? shader : Shader.Find("Sprites/Default"))
                {
                    mainTexture = tex,
                    hideFlags = HideFlags.HideAndDontSave
                };

                TrySetFaceInfo(asset, page.CellH);
                TrySetVersion(asset);

                newAssets.Add(asset);
                newAssetCellH.Add(page.CellH);   // parallel to newAssets - see _assetCellH
                newTextures.Add(tex);
                glyphCursor[page] = 0;
                page.TexH = texH;
                page.Asset = asset;
            }

            foreach ((Prepared emote, Page page, int _, List<(int x, int y)> cells) in placedEmotes)
            {
                TMP_SpriteAsset asset = page.Asset;
                int first = glyphCursor[page];

                for (int f = 0; f < cells.Count; f++)
                {
                    (int cx, int cy) = cells[f];
                    int index = glyphCursor[page]++;

                    var glyph = new TMP_SpriteGlyph
                    {
                        index = (uint)index,
                        // glyphRect is bottom-up texture space; page coordinates are top-down.
                        glyphRect = new GlyphRect(cx, page.TexH - cy - page.CellH, emote.W, page.CellH),
                        metrics = new GlyphMetrics(emote.W, page.CellH, 0f, page.CellH * 0.82f, emote.W + 2),
                        scale = 1f
                    };
                    asset.spriteGlyphTable.Add(glyph);

                    // 0xFFFE: no unicode of its own - referenced by name (statics) or index (animation).
                    var character = new TMP_SpriteCharacter(0xFFFE, glyph)
                    {
                        name = f == 0 ? emote.Name.ToLowerInvariant() : $"{emote.Name.ToLowerInvariant()}~{f}",
                        scale = 1f
                    };
                    asset.spriteCharacterTable.Add(character);
                }

                newEmotes[emote.Name] = new Emote
                {
                    Markup = emote.Animated
                        ? $"<sprite anim=\"{first},{glyphCursor[page] - 1},{Mathf.RoundToInt(emote.Fps)}\">"
                        : $"<sprite name=\"{emote.Name.ToLowerInvariant()}\">"
                };

                (int px, int py) = cells[0];
                newPreviews.Add(new Preview
                {
                    Name = emote.Name.ToLowerInvariant(),
                    Tex = (Texture2D)page.Asset.spriteSheet,
                    Uv = new Rect(
                        px / (float)page.W,
                        (page.TexH - py - page.CellH) / (float)page.TexH,
                        emote.W / (float)page.W,
                        page.CellH / (float)page.TexH),
                    WidthOverHeight = emote.W / (float)page.CellH,
                    Animated = emote.Animated
                });
            }

            foreach (TMP_SpriteAsset asset in newAssets) asset.UpdateLookupTables();

            // Page zero carries the rest as fallbacks - this is what makes one spriteAsset assignment on
            // the chat text reach every page.
            for (int i = 1; i < newAssets.Count; i++)
            {
                newAssets[0].fallbackSpriteAssets = newAssets[0].fallbackSpriteAssets ?? new List<TMP_SpriteAsset>();
                newAssets[0].fallbackSpriteAssets.Add(newAssets[i]);
            }

            // Alphabetical for the picker grid, animated sorted in with everything else.
            newPreviews.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

            Swap(newEmotes, newAssets, newAssetCellH, newTextures, newPreviews);
        }

        private static void Swap(Dictionary<string, Emote> emotes, List<TMP_SpriteAsset> assets, List<int> assetCellH, List<Texture2D> textures, List<Preview> previews)
        {
            foreach (TMP_SpriteAsset asset in _assets) if (asset != null) UnityEngine.Object.Destroy(asset);
            foreach (Texture2D tex in _textures) if (tex != null) UnityEngine.Object.Destroy(tex);

            _assets.Clear();
            _assetCellH.Clear();
            _textures.Clear();
            _emotes.Clear();
            _previews.Clear();

            _assets.AddRange(assets);
            _assetCellH.AddRange(assetCellH);
            _textures.AddRange(textures);
            _previews.AddRange(previews);
            foreach (KeyValuePair<string, Emote> pair in emotes) _emotes[pair.Key] = pair.Value;

            PreviewVersion++;
            AssignToChat();
        }

        // World-space chat floaters get the same sprite pages as the log - they are TMP texts too, and
        // TMP renders sprites identically in world space.
        public static void AssignTo(TMP_Text text)
        {
            if (text == null || _assets.Count == 0) return;
            if (!ReferenceEquals(text.spriteAsset, _assets[0])) text.spriteAsset = _assets[0];
        }

        // Idempotent, and called from two directions: after a build (the asset is new) and after
        // Chat.Awake (the text component is new). Whichever happens second wins, which is the point.
        public static void AssignToChat()
        {
            if (_assets.Count == 0) return;

            try
            {
                Chat chat = Chat.instance;
                if (chat == null || chat.m_output == null) return;

                if (!ReferenceEquals(chat.m_output.spriteAsset, _assets[0]))
                {
                    chat.m_output.spriteAsset = _assets[0];
                    chat.m_output.SetAllDirty();
                }

                // The swap above replaced the primary asset, and with it the fallback list the item-icon
                // atlas rides on - re-attach it to the new chain.
                ItemIconSprites.EnsureAttached();
            }
            catch (Exception ex)
            {
                Log.LogError($"assigning the emote atlas to chat failed (non-fatal). Reason: {ex}");
            }
        }

        [HarmonyPatch]
        internal static class ChatHookPatch
        {
            [HarmonyPatch(typeof(Chat), "Awake")]
            [HarmonyPostfix]
            private static void Chat_Awake_Postfix()
            {
                EmoteRenderer.RequestBuild();
                EmoteRenderer.AssignToChat();
            }
        }

        // ---- Unity/TMP internals ---------------------------------------------------------------------

        // ImageConversion.LoadImage, bound by exact signature via reflection. Not paranoia: the module
        // also declares ReadOnlySpan overloads, and merely compiling `tex.LoadImage(bytes)` makes the
        // compiler consider them - which fails CS0518 on net48, where Span does not exist.
        private static readonly MethodInfo LoadImageMethod =
            typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) })
            ?? typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]) });

        // Internal, not private: EmoteZoom loads a static emote's own bytes the same way, at full size.
        internal static bool LoadImage(Texture2D tex, byte[] bytes)
        {
            if (LoadImageMethod == null) return false;

            object[] args = LoadImageMethod.GetParameters().Length == 3
                ? new object[] { tex, bytes, false }
                : new object[] { tex, bytes };

            return (bool)LoadImageMethod.Invoke(null, args);
        }

        // ---- how big an emote draws --------------------------------------------------------------------
        //
        // ⚠️ AN EMOTE WAS EXACTLY ONE LINE OF TEXT TALL, WHICH IS WHY *"GIFs are way too small in the chat"*.
        //
        // TMP scales a sprite glyph by fontSize / spriteAsset.faceInfo.pointSize when the asset declares a
        // face. Setting pointSize to the atlas CELL height makes that ratio fontSize / cellH, and the glyph
        // is cellH tall, so an emote drew at precisely fontSize - the cap height of the chat font. That was
        // never a decision about how big an emote should be; it was the arithmetic that made emotes track
        // the font size at all, and one-line-tall fell out of it. A word rendered at that size is a word; a
        // GIF rendered at that size is a smudge.
        //
        // Dividing pointSize by the wanted multiple scales the whole thing up, and it stays a MULTIPLE OF
        // THE LINE rather than a pixel count on purpose: an emote that ignored the chat's text size would
        // be the wrong size again the moment anybody changed it, on a mod whose entire premise is that the
        // player sets the sizes.
        //
        // The ascent and line height are divided with it, so the line box grows to hold the bigger sprite
        // instead of the sprite overlapping the messages above and below.
        //
        // ATLAS CELLS ARE 56px (animated) AND 48px (static), WHICH IS WHAT CAPS THE RANGE. Beyond roughly
        // 3x a typical chat line the sprite is being upscaled past the pixels that exist and starts to
        // soften; the setting stops at 4 rather than pretending otherwise. Raising the cells would cost
        // atlas memory and rebuild time for every emote whether or not anyone turned the dial up.
        public static float Scale
        {
            get
            {
                ConfigEntry<float> entry = Configuration.ConfigManager.chatEmoteSize;
                return entry != null ? Mathf.Clamp(entry.Value, 0.5f, 4f) : 1f;
            }
        }

        // Re-applied to the live atlas rather than rebuilt: the pixels are unchanged, only the ratio TMP
        // divides by. Rebuilding for a size change would re-decode every GIF on the disk to answer a
        // question about one float, and a config slider fires on every notch of the drag.
        public static void ApplyScale()
        {
            try
            {
                for (int i = 0; i < _assets.Count; i++)
                {
                    if (_assets[i] == null || i >= _assetCellH.Count) continue;
                    TrySetFaceInfo(_assets[i], _assetCellH[i]);
                }

                // TMP caches the metrics it laid the current text out with, so the chat log keeps drawing
                // the old size until something makes it lay out again.
                Chat chat = Chat.instance;
                if (chat != null && chat.m_output != null) chat.m_output.SetAllDirty();
            }
            catch (Exception ex)
            {
                Log.LogWarning($"could not re-scale the emote atlas (non-fatal, emotes keep their current size). Reason: {ex.Message}");
            }
        }

        // The cell height each published asset was built at, in the same order as _assets - anim pages and
        // static pages have different cells, so "what do I divide for this asset" is a per-asset question
        // and ApplyScale has no page objects left to ask.
        private static readonly List<int> _assetCellH = new List<int>();

        // Both fields are internal on a runtime-created asset, hence the reflection; if either is missing
        // on some future TMP, the emotes still draw, just at glyph size.
        private static void TrySetFaceInfo(TMP_SpriteAsset asset, int cellH)
        {
            try
            {
                FieldInfo field = FindField(asset.GetType(), "m_FaceInfo");
                if (field == null) return;

                // Guarded against a zero or negative multiple reaching a divide, which would put NaN into
                // every glyph metric on the page and take the whole chat log's layout with it.
                float point = cellH / Mathf.Max(0.05f, Scale);

                var face = new FaceInfo
                {
                    pointSize = point,
                    scale = 1f,
                    lineHeight = point * 1.1f,
                    ascentLine = point * 0.82f,
                    descentLine = -point * 0.18f
                };

                field.SetValue(asset, face);
            }
            catch (Exception ex)
            {
                Log.LogWarning($"could not set the emote atlas face info - emotes may render oversized. Reason: {ex.Message}");
            }
        }

        private static void TrySetVersion(TMP_SpriteAsset asset)
        {
            try
            {
                FieldInfo field = FindField(asset.GetType(), "m_Version");
                field?.SetValue(asset, "1.1.0");
            }
            catch
            {
                // Harmless: TMP falls back to its legacy sprite-scaling path.
            }
        }

        private static FieldInfo FindField(Type type, string name)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null) return field;
                type = type.BaseType;
            }
            return null;
        }
    }
}
