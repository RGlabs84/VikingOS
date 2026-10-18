using System;
using System.Collections.Generic;
using HarmonyLib;
using SharedUI;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.Skin
{
    // The minimap, drawn from the Ultima Online art and the VALtima world's radar. Two radar items are known, each
    // for one world (by world_seed), checked in order: "radar-facet1" (facet 1, tiles_per_px, origin_tile [0, 0],
    // canvas_origin, metres_per_tile, world_origin_canvas — one fixed UO-tile transform) and "radar-world2"
    // (world_min_m, world_max_m — the picture's own metre bounds, for a world no single facet transform covers).
    //
    // Two parts, each with its own gate:
    //   1. THE PICTURE. Valheim draws its map through each map material's _MainTex, and the fog, pins and markers sit on the
    //      same UV square, so swapping that one texture leaves all of them working. It is composed for the coverage the live
    //      minimap has now (m_textureSize x m_pixelSize metres, which Better Continents changes), so it is never placed by a
    //      guessed size. It is drawn only on the world the radar names. Any other world keeps Valheim's own picture.
    //   2. THE FRAME. The small minimap gets the round gilt frame from the art. Its centre is opaque black. The picture is cut
    //      to a disc that reaches under the ring (MinimapDisc), and a copy of the frame with its black centre cleared is drawn
    //      over it, so the ring frames the whole picture. The large minimap is a rectangle, so the round frame is not stretched
    //      onto it.
    //
    // Nothing here writes Valheim's own textures, fog, pins or caches. Every change is put back when the skin is switched
    // off. The map material's _MainTex is set again on every frame, because Better Continents' regeneration resets it.
    internal static class MinimapSkin
    {
        private const string RadarId = "radar-facet1";
        private const string RadarWorld2Id = "radar-world2";
        private static readonly string[] RadarIds = { RadarId, RadarWorld2Id };
        private const int PictureSize = 2048;          // texels across the picture square, whatever the live coverage
        // The radar's scale is read from the radar item. These are the values the skin was first built on, used only when the
        // item leaves them out: a 2 m UO tile, and the world origin at the centre of the 10,500 px canvas.
        private const double DefaultMetresPerTile = 2.0;
        private static readonly double[] DefaultWorldOrigin = { 5250.0, 5250.0 };
        private const int DarkLimit = 24;              // a channel below this, fully opaque, belongs to the frame's black centre
        // The picture's disc, in the frame's half-width units (1 is the frame's edge). The black centre reaches 0.68 to 0.74 from
        // the centre, and the gilt ring's visible outer edge is 0.778 to 0.81, so 0.76 covers the black centre at every angle and
        // stays under the ring at its thinnest. These numbers belong to the art in the mod's folder: if that art changes, measure it again.
        private const float MapDiscRadius = 0.76f;

        private static readonly Color32 Ocean = new Color32(36, 58, 92, 255);
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");

        // The picture, per material, and the vanilla texture each material had before the picture went on.
        private static readonly Dictionary<Material, Texture> _vanilla = new Dictionary<Material, Texture>();
        private static Minimap _minimap;
        private static RawImage _small;
        private static RawImage _large;

        private static Texture2D _picture;             // null when this world gets none
        private static int _pictureFor = -1;           // the art generation it was composed from
        private static float _pictureSide = -1f;       // the live coverage, in metres, it was composed for
        private static UoArtSkin.ManifestItem _pictureRadar;  // the radar item it was composed from
        private static bool _shapeLogged;

        // The small minimap's frame. Its root is the 200 px square the frame is drawn at.
        private static Image _rootImage;
        private static RectTransform _rootRect;
        private static RectTransform _mapRect;
        private static bool _frameOn;
        private static Sprite _rootSprite;
        private static Image.Type _rootType;
        private static Color _rootColor;
        private static Vector2 _mapMin;
        private static Vector2 _mapMax;
        private static Texture2D _measured;            // the frame texture whose black centre was measured last
        private static float _measuredFraction;
        private static MinimapDisc _disc;              // the square becomes a disc under the ring (ShowDisc)
        private static RectTransform _bezelRect;       // the frame with its black centre cleared, drawn over the picture (ShowBezel)
        private static Image _bezel;
        private static Sprite _bezelSprite;
        private static Texture2D _bezelFrom;           // the frame texture the bezel was cut from

        private static bool _faultLogged;

        // Harmony postfix, every frame. It cannot throw into the game, and a fault is logged once, not every frame.
        [HarmonyPatch(typeof(Minimap), "UpdateMap")]
        [HarmonyPostfix]
        private static void UpdateMapPostfix(Minimap __instance)
        {
            try
            {
                Apply(__instance);
            }
            catch (Exception ex)
            {
                if (_faultLogged) return;
                _faultLogged = true;
                Plugin.Log.LogWarning($"minimap skin: could not apply it (non-fatal, Valheim's own minimap stays). Reason: {ex.Message}");
            }
        }

        private static void Apply(Minimap minimap)
        {
            if (minimap == null) return;
            if (!ReferenceEquals(minimap, _minimap)) SwitchTo(minimap);

            Texture2D picture = PictureHere(minimap);
            Drawn(_small, picture, minimap);
            Drawn(_large, picture, minimap);
            FrameHere();
        }

        // A new minimap is a new set of objects. The old frame goes back first, while its objects can still be reached,
        // and the vanilla textures remembered for the old materials mean nothing for the new ones.
        private static void SwitchTo(Minimap minimap)
        {
            if (_frameOn) HideFrame();
            _vanilla.Clear();

            _minimap = minimap;
            _small = minimap.m_mapImageSmall;
            _large = minimap.m_mapImageLarge;
            _rootImage = minimap.m_smallRoot != null ? minimap.m_smallRoot.GetComponent<Image>() : null;
            _rootRect = minimap.m_smallRoot != null ? minimap.m_smallRoot.GetComponent<RectTransform>() : null;
            _mapRect = _small != null ? _small.rectTransform : null;
        }

        // The picture when the skin is on, the radar says which world it was made for, and this is that world.
        private static Texture2D PictureHere(Minimap minimap)
        {
            if (!UoArtSkin.Enabled) return null;

            UoArtSkin.ManifestItem radar = ActiveRadar();
            if (radar == null) return null;

            // The live coverage: Valheim's own texture size times its pixel size. Better Continents changes both.
            float side = minimap.m_textureSize * minimap.m_pixelSize;
            if (!(side > 1000f && side < 200000f)) return null;

            return Picture(radar, side);
        }

        // The known radar item whose world_seed matches the world that's loaded now, if any.
        private static UoArtSkin.ManifestItem ActiveRadar()
        {
            string seed = ZNet.World != null ? ZNet.World.m_seedName : null;
            if (string.IsNullOrEmpty(seed)) return null;

            foreach (string id in RadarIds)
            {
                UoArtSkin.ManifestItem item = UoArtSkin.Item(id);
                if (item != null && item.world_seed == seed) return item;
            }

            return null;
        }

        // Composed once per art generation, per coverage, and per radar item (a world change can switch which known
        // radar item is active even with the art generation and coverage unchanged). A new one composes again, and the
        // old picture is destroyed, because it is replaced on both materials in the same call.
        private static Texture2D Picture(UoArtSkin.ManifestItem radar, float side)
        {
            if (_pictureFor == UoArtSkin.Generation && _pictureRadar == radar && Mathf.Abs(_pictureSide - side) < 0.5f) return _picture;

            Texture2D old = _picture;
            _picture = null;
            _pictureFor = UoArtSkin.Generation;
            _pictureRadar = radar;
            _pictureSide = side;

            bool facetShaped = radar.facet == 1 && radar.tiles_per_px >= 1 && radar.canvas_origin != null && radar.canvas_origin.Length == 2;
            bool worldShaped = radar.world_min_m != null && radar.world_min_m.Length == 2 && radar.world_max_m != null && radar.world_max_m.Length == 2;

            if (!facetShaped && !worldShaped)
            {
                if (!_shapeLogged)
                {
                    _shapeLogged = true;
                    Plugin.Log.LogWarning($"minimap skin: \"{radar.id}\" must give either a facet shape (facet 1, tiles_per_px, canvas_origin) or a world shape (world_min_m, world_max_m) (non-fatal, Valheim's own minimap stays).");
                }
            }
            else
            {
                Texture2D source = UoArtSkin.TextureFor(radar);
                if (source != null) _picture = facetShaped ? ComposeFacet(source, radar, side) : ComposeWorld(source, radar, side);
            }

            if (old != null) UnityEngine.Object.Destroy(old);
            if (_picture != null) Plugin.Log.LogInfo($"minimap skin: picture composed for a {side:0} m minimap, drawn on world \"{radar.world_seed}\" only.");
            return _picture;
        }

        // The radar's scale, read from the radar item. A missing field falls back to the values above, so a radar item that
        // leaves them out draws exactly as the skin always has.
        private static float MetresPerTile(UoArtSkin.ManifestItem radar)
        {
            return radar.metres_per_tile > 0 ? (float)radar.metres_per_tile : (float)DefaultMetresPerTile;
        }

        private static double[] WorldOrigin(UoArtSkin.ManifestItem radar)
        {
            return radar.world_origin_canvas != null && radar.world_origin_canvas.Length == 2 ? radar.world_origin_canvas : DefaultWorldOrigin;
        }

        // radar-facet1's edges: one fixed UO-tile transform (facet, tiles_per_px, canvas_origin, metres_per_tile,
        // world_origin_canvas), in metres.
        private static Texture2D ComposeFacet(Texture2D source, UoArtSkin.ManifestItem radar, float side)
        {
            float tile = MetresPerTile(radar);                                 // one UO tile, in metres
            double[] origin = WorldOrigin(radar);                              // the canvas pixel of Valheim's (0,0)
            float pixel = radar.tiles_per_px * tile;                           // one radar pixel, in metres
            float west = tile * (radar.canvas_origin[0] - (float)origin[0]);   // the radar's west edge, in metres
            float north = tile * ((float)origin[1] - radar.canvas_origin[1]);  // the radar's north edge, in metres
            return Sample(source, west, north, pixel, pixel, side);
        }

        // radar-world2's edges: the picture's own metre bounds (world_min_m, world_max_m), for a world no single
        // facet transform covers.
        private static Texture2D ComposeWorld(Texture2D source, UoArtSkin.ManifestItem radar, float side)
        {
            float west = (float)radar.world_min_m[0];
            float north = (float)radar.world_max_m[1];
            float pixelX = ((float)radar.world_max_m[0] - west) / source.width;
            float pixelZ = (north - (float)radar.world_min_m[1]) / source.height;
            return Sample(source, west, north, pixelX, pixelZ, side);
        }

        // Copies the radar onto a square of PictureSize texels that covers the live coverage, centred on the origin. Each
        // texel takes the radar pixel under its centre (nearest). A 16,384 m minimap therefore gets exactly 8 m texels, and
        // a larger one gets texels of its own size, sampled from the same radar. west/north are the radar's edges in
        // metres, and pixelX/pixelZ are one radar pixel's width/height in metres (row 0 is the picture's north edge).
        private static Texture2D Sample(Texture2D source, float west, float north, float pixelX, float pixelZ, float side)
        {
            Color32[] pixels = source.GetPixels32();   // Unity stores rows bottom-up
            int w = source.width;
            int h = source.height;
            float texel = side / PictureSize;
            float half = side * 0.5f;

            var square = new Color32[PictureSize * PictureSize];
            for (int i = 0; i < square.Length; i++) square[i] = Ocean;

            for (int y = 0; y < PictureSize; y++)                       // y counts from the south, as Unity's rows do
            {
                float z = (y + 0.5f) * texel - half;
                int v = Mathf.FloorToInt((north - z) / pixelZ);     // radar rows count from the north
                if (v < 0 || v >= h) continue;

                int from = (h - 1 - v) * w;                             // the PNG's row v is Unity's row h - 1 - v
                int to = y * PictureSize;
                for (int c = 0; c < PictureSize; c++)
                {
                    float x = (c + 0.5f) * texel - half;
                    int u = Mathf.FloorToInt((x - west) / pixelX);
                    if (u < 0 || u >= w) continue;

                    Color32 px = pixels[from + u];
                    if (px.a >= 128) square[to + c] = new Color32(px.r, px.g, px.b, 255);   // alpha 0 is no data: ocean stays
                }
            }

            var picture = new Texture2D(PictureSize, PictureSize, TextureFormat.RGB24, false)
            {
                name = "VikingOS minimap picture",
                hideFlags = HideFlags.HideAndDontSave,   // runtime textures are discarded on scene loads unless kept
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            picture.SetPixels32(square);
            picture.Apply(false, true);
            return picture;
        }

        // Swaps the picture into one map material, and back. Going back uses the minimap's current texture, because Better
        // Continents can replace that object, and a remembered one would be stale by then.
        private static void Drawn(RawImage image, Texture2D picture, Minimap minimap)
        {
            // The minimap's own material is a per-instance clone. A RawImage that fell back to Unity's shared UI material
            // must never be touched, because every UI graphic on screen draws with that one.
            Material material = image != null ? image.material : null;
            if (material == null || material == image.defaultMaterial || !material.HasProperty(MainTex)) return;

            if (picture != null)
            {
                if (!_vanilla.ContainsKey(material)) _vanilla[material] = material.GetTexture(MainTex);
                if (material.GetTexture(MainTex) != picture) material.SetTexture(MainTex, picture);
            }
            else if (_vanilla.ContainsKey(material))
            {
                Texture current = minimap.m_mapTexture != null ? (Texture)minimap.m_mapTexture : _vanilla[material];
                if (material.GetTexture(MainTex) != current) material.SetTexture(MainTex, current);
                _vanilla.Remove(material);
            }
        }

        // The small minimap's frame, when the skin is on and the art has one. The frame is the root's own picture, drawn under the
        // map, and a copy with its black centre cleared is drawn over the map (ShowBezel). So the ring frames Valheim's own map as
        // well as the radar picture. No radar is needed.
        private static void FrameHere()
        {
            Sprite frame = UoArtSkin.SpriteFor(UoArtSkin.MinimapFrameSmall);
            if (frame != null && _rootImage != null && _rootRect != null && _mapRect != null)
            {
                ShowFrame(frame);
            }
            else if (_frameOn)
            {
                HideFrame();
            }
        }

        private static void ShowFrame(Sprite frame)
        {
            if (!_frameOn)
            {
                _rootSprite = _rootImage.sprite;
                _rootType = _rootImage.type;
                _rootColor = _rootImage.color;
                _mapMin = _mapRect.offsetMin;
                _mapMax = _mapRect.offsetMax;
                _frameOn = true;
                Plugin.Log.LogInfo("minimap skin: small frame drawn; the map is cut to a disc under the ring.");
            }

            if (_rootImage.sprite != frame) _rootImage.sprite = frame;
            if (_rootImage.type != Image.Type.Simple) _rootImage.type = Image.Type.Simple;
            if (_rootImage.color != Color.white) _rootImage.color = Color.white;

            // The map's rectangle is the largest square that fits in the black disc. MinimapDisc then carries the picture on past
            // that square, to the ring, and the bezel is drawn over the picture's edge.
            float fraction = InscribedFraction(frame.texture);
            float inset = _rootRect.rect.width * (1f - fraction) * 0.5f;
            Vector2 min = new Vector2(inset, inset);
            Vector2 max = new Vector2(-inset, -inset);
            if (_mapRect.offsetMin != min) _mapRect.offsetMin = min;
            if (_mapRect.offsetMax != max) _mapRect.offsetMax = max;

            ShowDisc(fraction);
            ShowBezel(frame);
        }

        private static void HideFrame()
        {
            if (_rootImage != null)
            {
                _rootImage.sprite = _rootSprite;
                _rootImage.type = _rootType;
                _rootImage.color = _rootColor;
            }

            if (_mapRect != null)
            {
                _mapRect.offsetMin = _mapMin;
                _mapRect.offsetMax = _mapMax;
            }

            if (_disc != null) UnityEngine.Object.Destroy(_disc);
            _disc = null;
            if (_bezelRect != null) UnityEngine.Object.Destroy(_bezelRect.gameObject);
            _bezelRect = null;
            _bezel = null;

            _frameOn = false;
        }

        // The picture's disc. The map's square is the inscribed one, and its half-size is InscribedFraction in the frame's half-width
        // units, so a disc of MapDiscRadius over that half-size is the same picture, carried out to the ring at the same scale.
        private static void ShowDisc(float fraction)
        {
            if (_disc == null)
            {
                _disc = _small.GetComponent<MinimapDisc>();
                if (_disc == null) _disc = _small.gameObject.AddComponent<MinimapDisc>();
            }

            _disc.Reach = MapDiscRadius / fraction;
        }

        // The frame again, with its black centre cleared, drawn over the picture. The ring is opaque, so it covers the picture's
        // outer edge, and the picture shows through the centre. It sits in the map's own parent, as that parent's last child, so
        // it is drawn above the picture and the pins whatever the hierarchy is. Its rectangle is that parent's, which is the root.
        private static void ShowBezel(Sprite frame)
        {
            Transform host = _mapRect.parent;
            if (_bezelRect == null)
            {
                var go = new GameObject("VikingOS minimap bezel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _bezelRect = go.GetComponent<RectTransform>();
                _bezel = go.GetComponent<Image>();
                _bezel.raycastTarget = false;
            }

            if (_bezelRect.parent != host)
            {
                _bezelRect.SetParent(host, false);
                _bezelRect.anchorMin = Vector2.zero;
                _bezelRect.anchorMax = Vector2.one;
                _bezelRect.offsetMin = Vector2.zero;
                _bezelRect.offsetMax = Vector2.zero;
                _bezelRect.localScale = Vector3.one;
            }

            Sprite bezel = BezelFor(frame);
            if (_bezel.sprite != bezel) _bezel.sprite = bezel;
            if (_bezelRect.GetSiblingIndex() != host.childCount - 1) _bezelRect.SetAsLastSibling();
        }

        // The frame's own pixels, with the black centre made clear. Made once per frame texture, and destroyed when the art changes.
        private static Sprite BezelFor(Sprite frame)
        {
            if (_bezelSprite != null && frame.texture == _bezelFrom) return _bezelSprite;
            if (_bezelSprite != null)
            {
                UnityEngine.Object.Destroy(_bezelSprite.texture);
                UnityEngine.Object.Destroy(_bezelSprite);
            }

            Texture2D source = frame.texture;
            Color32[] pixels = source.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                if (IsBlack(pixels[i])) pixels[i].a = 0;
            }

            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                name = "VikingOS minimap bezel",
                hideFlags = HideFlags.HideAndDontSave,   // runtime textures are discarded on scene loads unless kept
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            _bezelFrom = source;
            _bezelSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), frame.pixelsPerUnit);
            _bezelSprite.hideFlags = HideFlags.HideAndDontSave;
            return _bezelSprite;
        }

        // A fully opaque pixel that is near black: the frame's black centre. Measured for the map's square, and cleared in the bezel.
        private static bool IsBlack(Color32 p)
        {
            return p.a == 255 && p.r < DarkLimit && p.g < DarkLimit && p.b < DarkLimit;
        }

        // The side of the largest square inside the frame's black centre, as a fraction of the frame: the distance from the
        // centre to the nearest pixel that is not near black, times root two. Measured once per frame texture.
        private static float InscribedFraction(Texture2D frame)
        {
            if (frame == _measured) return _measuredFraction;

            Color32[] pixels = frame.GetPixels32();
            int w = frame.width;
            int h = frame.height;
            // Distances are taken in the frame's own half-size units, so a frame that is not square is measured correctly once it
            // is stretched to the square root: its disc is then the ellipse the picture must stay inside.
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float nearest = 1f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color32 p = pixels[y * w + x];
                    if (IsBlack(p)) continue;

                    float dx = (x - cx) / (w * 0.5f);
                    float dy = (y - cy) / (h * 0.5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < nearest) nearest = d;
                }
            }

            _measured = frame;
            _measuredFraction = Mathf.Clamp(nearest / Mathf.Sqrt(2f), 0.05f, 1f);
            return _measuredFraction;
        }

        private static bool _dragging;
        private static Vector2 _dragStartMouse;
        private static Layout.LayoutTarget _smallTarget;
        private static readonly Vector3[] _corners = new Vector3[4];

        public static void ZoomIn()
        {
            if (_minimap == null) return;
            if (_minimap.m_minZoom > 0.002f) _minimap.m_minZoom = 0.002f;
            float current = _minimap.SmallZoom;
            float target = Mathf.Max(0.002f, current * 0.7f);
            _minimap.SmallZoom = target;
        }

        public static void ZoomOut()
        {
            if (_minimap == null) return;
            float current = _minimap.SmallZoom;
            float target = Mathf.Min(_minimap.m_maxZoom, current * 1.4f);
            _minimap.SmallZoom = target;
        }

        private static Layout.LayoutTarget GetSmallTarget()
        {
            if (_smallTarget != null) return _smallTarget;
            foreach (Layout.LayoutTarget t in Layout.LayoutEngine.Targets)
            {
                if (t.Id == "hudroot/MiniMap/small")
                {
                    _smallTarget = t;
                    return t;
                }
            }
            foreach (Layout.LayoutTarget t in Layout.LayoutEngine.Targets)
            {
                if (t.Id == "hudroot/MiniMap")
                {
                    _smallTarget = t;
                    return t;
                }
            }
            return null;
        }

        public static void ResetSession()
        {
            _dragging = false;
            _smallTarget = null;
        }

        // The small minimap interactive layer: zoom in/out buttons, mouse wheel zoom, and direct dragging
        // when the cursor is free without requiring the F10 layout edit menu.
        public static void OnGUI()
        {
            if (_minimap == null || _minimap.m_mode != Minimap.MapMode.Small || _rootRect == null || !_rootRect.gameObject.activeInHierarchy)
            {
                _dragging = false;
                return;
            }

            _rootRect.GetWorldCorners(_corners);
            float minX = _corners[0].x, maxX = _corners[2].x;
            float minY = _corners[0].y, maxY = _corners[1].y;
            float gw = maxX - minX;
            float gh = maxY - minY;
            if (gw <= 10f || gh <= 10f) return;

            float gx = minX;
            float gy = Screen.height - maxY;
            var mapGuiRect = new Rect(gx, gy, gw, gh);

            // Zoom buttons: + (in) and - (out) on the right edge of the small minimap
            float bw = 22f;
            float bh = 22f;
            float bx = gx + gw - bw - 4f;
            float byIn = gy + gh * 0.5f - bw - 2f;
            float byOut = gy + gh * 0.5f + 4f;
            var btnInRect = new Rect(bx, byIn, bw, bh);
            var btnOutRect = new Rect(bx, byOut, bw, bh);

            Event e = Event.current;

            // Mouse wheel zoom when hovering over the small minimap
            if (e.type == EventType.ScrollWheel && mapGuiRect.Contains(e.mousePosition))
            {
                if (e.delta.y < 0f) ZoomIn();
                else if (e.delta.y > 0f) ZoomOut();
                e.Use();
            }

            // Draggable without F10 when cursor is free (visible)
            if (Cursor.visible && !Layout.LayoutEditor.Active)
            {
                if (e.type == EventType.MouseDown && e.button == 0 && mapGuiRect.Contains(e.mousePosition)
                    && !btnInRect.Contains(e.mousePosition) && !btnOutRect.Contains(e.mousePosition))
                {
                    _dragging = true;
                    _dragStartMouse = e.mousePosition;
                    e.Use();
                }
                else if (_dragging && (e.type == EventType.MouseDrag || (e.isMouse && e.type == EventType.MouseMove)))
                {
                    Vector2 delta = e.mousePosition - _dragStartMouse;
                    if (delta.sqrMagnitude > 0f)
                    {
                        Layout.LayoutTarget target = GetSmallTarget();
                        if (target != null && Layout.LayoutEngine.TryGetScreenRect(target, out _, out Vector2 unitsPerPixel))
                        {
                            Layout.LayoutEngine.Nudge(target, new Vector2(delta.x * unitsPerPixel.x, -delta.y * unitsPerPixel.y));
                        }
                        _dragStartMouse = e.mousePosition;
                        e.Use();
                    }
                }
                else if (_dragging && e.type == EventType.MouseUp && e.button == 0)
                {
                    _dragging = false;
                    Layout.LayoutEngine.Commit();
                    e.Use();
                }
            }
            else if (_dragging && !Cursor.visible)
            {
                _dragging = false;
            }

            // Draw zoom buttons with gilded theme
            GUIStyle btnStyle = GiltFrameTheme.Button;
            if (GUI.Button(btnInRect, "+", btnStyle))
            {
                ZoomIn();
            }
            if (GUI.Button(btnOutRect, "-", btnStyle))
            {
                ZoomOut();
            }
        }
    }
}
