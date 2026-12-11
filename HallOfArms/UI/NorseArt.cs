using System;
using System.Collections.Generic;
using UnityEngine;

namespace BarrkUI.HallOfArms
{
    // The Norse look, drawn in code: carved oak with iron bands, iron socket wells, a runestone with a red serpent band, a stave-church
    // doorway, knotwork corners, and runes cut as strokes. No pictures ship, so there is nothing to license; everything is rasterised
    // once per process and cached. All drawing uses a top-left origin and is flipped into Unity's bottom-left texture rows on output.
    internal static class NorseArt
    {
        // The palette, the same tones as the planning mock.
        public static readonly Color OakLo = new Color32(0x1b, 0x12, 0x0b, 0xff);
        public static readonly Color Oak = new Color32(0x2b, 0x1e, 0x14, 0xff);
        public static readonly Color OakHi = new Color32(0x4a, 0x34, 0x23, 0xff);
        public static readonly Color Iron = new Color32(0x7d, 0x81, 0x89, 0xff);
        public static readonly Color IronDark = new Color32(0x3b, 0x3e, 0x44, 0xff);
        public static readonly Color IronLight = new Color32(0xb4, 0xb8, 0xbf, 0xff);
        public static readonly Color RuneRed = new Color32(0xb2, 0x3a, 0x2a, 0xff);
        public static readonly Color Stone = new Color32(0x8f, 0x8a, 0x80, 0xff);
        public static readonly Color StoneDark = new Color32(0x5e, 0x5a, 0x52, 0xff);
        public static readonly Color StoneInk = new Color32(0x2a, 0x26, 0x20, 0xff);
        public static readonly Color Gold = new Color32(0xd9, 0xa4, 0x41, 0xff);
        public static readonly Color GoldDeep = new Color32(0x7c, 0x5a, 0x22, 0xff);
        public static readonly Color Bone = new Color32(0xeb, 0xe3, 0xd1, 0xff);

        private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        // ---- the pieces ---------------------------------------------------------------------------------------------------------

        // The panel: oak grain in an iron band with rivets, a thin gold line inside. Nine-sliced by its 24 px border.
        public static Sprite Panel() => Cached("panel", () =>
        {
            const int s = 192, band = 8, border = 24;
            var c = new Raster(s, s);
            c.Fill((x, y) => OakAt(x, y));
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    int d = Math.Min(Math.Min(x, y), Math.Min(s - 1 - x, s - 1 - y));
                    if (d < band)
                    {
                        float bevel = d < 2 ? 1.25f : d > band - 3 ? 0.7f : 1f;
                        c.Set(x, y, Shade(Color.Lerp(IronDark, Iron, 0.35f + 0.1f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f)), bevel));
                    }
                    else if (d == band + 3)
                    {
                        c.Blend(x, y, GoldDeep, 0.9f);
                    }
                }
            for (int i = 12; i < s - 8; i += 28)
            {
                Rivet(c, i, band / 2f, 2.6f);
                Rivet(c, i, s - 1 - band / 2f, 2.6f);
                Rivet(c, band / 2f, i, 2.6f);
                Rivet(c, s - 1 - band / 2f, i, 2.6f);
            }
            return c.ToSprite("VikingOS hall panel", new Vector4(border, border, border, border));
        });

        // The Compact arrangement's panel: the same oak inside a thin iron edge with a gold hairline, no rivets (the big panel's band
        // and rivets are made for a 620-wide board and crowd a strip three cells wide). Nine-sliced by its 8 px border, which is the
        // margin SlotMap keeps round the sockets (CompactPad).
        public static Sprite Slim() => Cached("slim", () =>
        {
            const int s = 96, band = 3, border = 8;
            var c = new Raster(s, s);
            c.Fill((x, y) => OakAt(x, y));
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    int d = Math.Min(Math.Min(x, y), Math.Min(s - 1 - x, s - 1 - y));
                    if (d < band)
                    {
                        c.Set(x, y, d == 0 ? IronDark : Shade(Color.Lerp(IronDark, Iron, 0.45f), d == 1 ? 1.25f : 0.9f));
                    }
                    else if (d == band + 1)
                    {
                        c.Blend(x, y, GoldDeep, 0.9f);
                    }
                }
            return c.ToSprite("VikingOS hall slim panel", new Vector4(border, border, border, border));
        });

        // A socket well: dark iron hollow with a bevelled iron rim.
        public static Sprite Socket() => Cached("socket", () =>
        {
            const int s = 64, rim = 4;
            var c = new Raster(s, s);
            c.Fill((x, y) =>
            {
                float dx = (x - s / 2f) / (s / 2f), dy = (y - s * 0.4f) / (s / 2f);
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                return Color.Lerp(new Color(0.17f, 0.18f, 0.19f, 1f), new Color(0.06f, 0.06f, 0.07f, 1f), Mathf.Clamp01(r * 0.8f));
            });
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    int d = Math.Min(Math.Min(x, y), Math.Min(s - 1 - x, s - 1 - y));
                    if (d < rim)
                    {
                        bool topLeft = x < y ? x < s - 1 - y : y < s - 1 - x;
                        c.Set(x, y, d == 0 ? IronDark : topLeft ? Shade(IronLight, 0.85f) : Shade(Iron, 0.8f));
                    }
                }
            return c.ToSprite("VikingOS hall socket", new Vector4(rim + 2, rim + 2, rim + 2, rim + 2));
        });

        // The runestone: grey stone, a rounded top, a red-painted band inside the edge.
        public static Sprite Runestone(int w = 256, int h = 96) => Cached($"stone{w}x{h}", () =>
        {
            var c = new Raster(w, h);
            float capH = h * 0.42f;
            Func<int, int, bool> inside = (x, y) => InStone(x, y, w, h, capH, 0f);
            Func<int, int, bool> band = (x, y) => InStone(x, y, w, h, capH, 5f) && !InStone(x, y, w, h, capH, 8f);
            c.Fill((x, y) =>
            {
                if (!inside(x, y)) return Color.clear;
                float n = Mathf.PerlinNoise(x * 0.07f, y * 0.07f) * 0.6f + Mathf.PerlinNoise(x * 0.3f, y * 0.3f) * 0.4f;
                Color stone = Color.Lerp(StoneDark, Stone, n);
                if (band(x, y)) return Color.Lerp(stone, RuneRed, 0.85f);
                if (!InStone(x, y, w, h, capH, 2f)) return Shade(stone, 0.65f);
                return stone;
            });
            return c.ToSprite("VikingOS hall runestone", Vector4.zero);
        });

        // A small stone for the rune buttons.
        public static Sprite ButtonStone() => Runestone(40, 48);

        // The doorway's frame: a pointed stave-church arch in iron, riveted, with a gold inner line and a knot at the apex. Transparent
        // inside.
        public static Sprite Doorway() => Cached("doorway", () =>
        {
            const int w = 300, h = 380;
            var c = new Raster(w, h);
            Vector2[] outer = ArchPoints(w, h, 5f);
            Vector2[] inner = ArchPoints(w, h, 14f);
            c.Polyline(outer, 8f, IronDark);
            c.Polyline(outer, 5f, Iron);
            c.Polyline(inner, 2f, GoldDeep, dash: 7f);
            float run = 0f;
            for (int i = 0; i + 1 < outer.Length; i++)
            {
                float len = Vector2.Distance(outer[i], outer[i + 1]);
                for (float t = 0f; t < len; t += 1f)
                {
                    if (((int)(run + t)) % 34 == 17) Rivet(c, Mathf.Lerp(outer[i].x, outer[i + 1].x, t / len), Mathf.Lerp(outer[i].y, outer[i + 1].y, t / len), 2.4f);
                }
                run += len;
            }
            Vector2 apex = new Vector2(w / 2f, 5f);
            c.Polyline(Circle(apex + new Vector2(0f, 18f), 7f), 3f, Iron);
            c.Polyline(new[] { apex + new Vector2(-10f, 30f), apex + new Vector2(0f, 11f), apex + new Vector2(10f, 30f) }, 3f, Iron);
            return c.ToSprite("VikingOS hall doorway", Vector4.zero);
        });

        // The doorway filled, as a mask for the character preview.
        public static Sprite DoorwayMask() => Cached("doorwaymask", () =>
        {
            const int w = 300, h = 380;
            var c = new Raster(w, h);
            Vector2[] edge = ArchPoints(w, h, 6f);
            c.Fill((x, y) => PointInPolygon(new Vector2(x + 0.5f, y + 0.5f), edge) ? Color.white : Color.clear);
            return c.ToSprite("VikingOS hall doorway mask", Vector4.zero);
        });

        // A knotwork corner: interlaced curves in iron.
        public static Sprite Knot() => Cached("knot", () =>
        {
            const int s = 48;
            var c = new Raster(s, s);
            c.Polyline(Bezier(new Vector2(6, 42), new Vector2(6, 14), new Vector2(14, 6), new Vector2(42, 6)), 2.6f, Iron);
            c.Polyline(Bezier(new Vector2(13, 42), new Vector2(13, 22), new Vector2(22, 13), new Vector2(42, 13)), 2.6f, Iron);
            c.Polyline(Bezier(new Vector2(6, 27), new Vector2(15, 27), new Vector2(20, 31), new Vector2(20, 42)), 2.6f, Iron);
            c.Polyline(Bezier(new Vector2(27, 6), new Vector2(27, 15), new Vector2(31, 20), new Vector2(42, 20)), 2.6f, Iron);
            c.Polyline(Circle(new Vector2(17, 17), 4.6f), 2.4f, Iron);
            return c.ToSprite("VikingOS hall knot", Vector4.zero);
        });

        // One rune, cut and painted: a dark groove under a red stroke.
        public static Sprite Rune(char rune, int size = 32) => Cached($"rune{(int)rune}@{size}", () => RuneRaster(rune.ToString(), size, size, RuneRed).ToSprite("VikingOS rune", Vector4.zero));

        // The same in plain white, for a glyph that is tinted where it is used (the eye on the helm's socket).
        public static Sprite Glyph(char rune, int size) => Cached($"glyph{(int)rune}@{size}", () => RuneRaster(rune.ToString(), size, size, Color.white).ToSprite("VikingOS glyph", Vector4.zero));

        // A plain white square, for tinted fills and glows.
        public static Sprite White() => Cached("white", () =>
        {
            var c = new Raster(4, 4);
            c.Fill((x, y) => Color.white);
            return c.ToSprite("VikingOS white", new Vector4(1, 1, 1, 1));
        });

        // A soft glow ring, for the drag highlight.
        public static Sprite Glow() => Cached("glow", () =>
        {
            const int s = 64;
            var c = new Raster(s, s);
            c.Fill((x, y) =>
            {
                int d = Math.Min(Math.Min(x, y), Math.Min(s - 1 - x, s - 1 - y));
                float a = d < 3 ? 1f : Mathf.Clamp01(1f - (d - 3) / 9f) * 0.55f;
                return new Color(1f, 1f, 1f, d > 14 ? 0f : a);
            });
            return c.ToSprite("VikingOS glow", new Vector4(16, 16, 16, 16));
        });

        // ---- geometry helpers ----------------------------------------------------------------------------------------------------

        private static Raster RuneRaster(string text, int w, int h, Color paint)
        {
            var c = new Raster(w, h);
            float cell = text.Length > 0 ? (float)w / text.Length : w;
            float pad = h * 0.14f;
            float groove = Math.Max(1.6f, h * 0.17f), stroke = Math.Max(1.1f, h * 0.10f);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    if (!RuneStrokes.TryGet(text[i], out float[][] strokes)) continue;
                    float x0 = i * cell + cell * 0.18f, x1 = (i + 1) * cell - cell * 0.18f;
                    foreach (float[] line in strokes)
                    {
                        var pts = new Vector2[line.Length / 2];
                        for (int k = 0; k < pts.Length; k++)
                            pts[k] = new Vector2(Mathf.Lerp(x0, x1, line[2 * k]), Mathf.Lerp(pad, h - pad, line[2 * k + 1]));
                        if (pass == 0) c.Polyline(pts, groove, new Color(0f, 0f, 0f, 0.75f));
                        else c.Polyline(pts, stroke, paint);
                    }
                }
            }
            return c;
        }

        private static Color OakAt(int x, int y)
        {
            float warp = Mathf.PerlinNoise(x * 0.04f, y * 0.012f) * 22f;
            float grain = Mathf.Sin((x + warp) * 0.42f) * 0.5f + 0.5f;
            float knot = Mathf.PerlinNoise(x * 0.11f + 7.3f, y * 0.05f) * 0.25f;
            return Color.Lerp(OakLo, OakHi, Mathf.Clamp01(0.18f + grain * 0.45f + knot));
        }

        private static Color Shade(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);

        private static void Rivet(Raster c, float cx, float cy, float r)
        {
            for (int y = (int)(cy - r - 1); y <= cy + r + 1; y++)
                for (int x = (int)(cx - r - 1); x <= cx + r + 1; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    if (a <= 0f) continue;
                    bool lit = x < cx && y < cy;
                    c.Blend(x, y, lit ? IronLight : IronDark, a);
                }
        }

        private static bool InStone(int x, int y, int w, int h, float capH, float inset)
        {
            float px = x + 0.5f, py = y + 0.5f;
            if (px < inset || px > w - inset || py > h - inset) return false;
            if (py >= capH) return true;
            // An elliptical cap over the top part.
            float rx = w / 2f - inset, ry = capH - inset;
            if (rx <= 0f || ry <= 0f) return false;
            float dx = (px - w / 2f) / rx, dy = (py - capH) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        // The pointed arch, inset from the box: straight sides up to the springing line, then two curves that meet at an angle at the top.
        private static Vector2[] ArchPoints(int w, int h, float inset)
        {
            var pts = new List<Vector2>();
            float left = inset, right = w - inset, bottom = h - inset, spring = h * 0.36f, top = inset;
            pts.Add(new Vector2(left, bottom));
            pts.Add(new Vector2(left, spring));
            pts.AddRange(Bezier(new Vector2(left, spring), new Vector2(left, spring * 0.42f), new Vector2(w * 0.36f, top + h * 0.075f), new Vector2(w / 2f, top)));
            pts.AddRange(Bezier(new Vector2(w / 2f, top), new Vector2(w * 0.64f, top + h * 0.075f), new Vector2(right, spring * 0.42f), new Vector2(right, spring)));
            pts.Add(new Vector2(right, bottom));
            return pts.ToArray();
        }

        private static Vector2[] Bezier(Vector2 a, Vector2 b, Vector2 cc, Vector2 d)
        {
            var pts = new Vector2[25];
            for (int i = 0; i < pts.Length; i++)
            {
                float t = i / (float)(pts.Length - 1), u = 1f - t;
                pts[i] = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * cc + t * t * t * d;
            }
            return pts;
        }

        private static Vector2[] Circle(Vector2 centre, float r)
        {
            var pts = new Vector2[33];
            for (int i = 0; i < pts.Length; i++)
            {
                float a = i / 32f * Mathf.PI * 2f;
                pts[i] = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            return pts;
        }

        private static bool PointInPolygon(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            }
            return inside;
        }

        private static Sprite Cached(string key, Func<Sprite> make)
        {
            if (_cache.TryGetValue(key, out Sprite s) && s != null) return s;
            s = make();
            _cache[key] = s;
            return s;
        }

        // ---- the rasteriser --------------------------------------------------------------------------------------------------------

        private sealed class Raster
        {
            private readonly int _w, _h;
            private readonly Color[] _px;

            public Raster(int w, int h)
            {
                _w = w;
                _h = h;
                _px = new Color[w * h];
            }

            public void Fill(Func<int, int, Color> shader)
            {
                for (int y = 0; y < _h; y++)
                    for (int x = 0; x < _w; x++) _px[y * _w + x] = shader(x, y);
            }

            public void Set(int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= _w || y >= _h) return;
                _px[y * _w + x] = c;
            }

            // Source-over blend with coverage a.
            public void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= _w || y >= _h) return;
                a *= c.a;
                Color d = _px[y * _w + x];
                float outA = a + d.a * (1f - a);
                if (outA <= 0f) return;
                _px[y * _w + x] = new Color(
                    (c.r * a + d.r * d.a * (1f - a)) / outA,
                    (c.g * a + d.g * d.a * (1f - a)) / outA,
                    (c.b * a + d.b * d.a * (1f - a)) / outA,
                    outA);
            }

            // An anti-aliased polyline; with dash > 0, every other dash-length is skipped.
            public void Polyline(Vector2[] pts, float width, Color c, float dash = 0f)
            {
                float travelled = 0f;
                for (int i = 0; i + 1 < pts.Length; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1];
                    float len = Vector2.Distance(a, b);
                    if (dash > 0f && ((int)(travelled / dash)) % 2 == 1) { travelled += len; continue; }
                    Segment(a, b, width, c);
                    travelled += len;
                }
            }

            private void Segment(Vector2 a, Vector2 b, float width, Color c)
            {
                float half = width / 2f;
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - half - 1), x1 = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + half + 1);
                int y0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - half - 1), y1 = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + half + 1);
                Vector2 ab = b - a;
                float l2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
                        float d = Vector2.Distance(p, a + ab * t);
                        float cover = Mathf.Clamp01(half - d + 0.5f);
                        if (cover > 0f) MaxBlend(x, y, c, cover);
                    }
            }

            // Like Blend, but a pixel already covered by this stroke is not covered twice (joints stay even).
            private void MaxBlend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= _w || y >= _h) return;
                Color d = _px[y * _w + x];
                if (Mathf.Approximately(d.r, c.r) && Mathf.Approximately(d.g, c.g) && Mathf.Approximately(d.b, c.b) && d.a >= a * c.a) return;
                Blend(x, y, c, a);
            }

            public Sprite ToSprite(string name, Vector4 border)
            {
                var tex = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var flipped = new Color[_px.Length];
                for (int y = 0; y < _h; y++) Array.Copy(_px, y * _w, flipped, (_h - 1 - y) * _w, _w);
                tex.SetPixels(flipped);
                tex.Apply(false, true);
                Sprite sprite = Sprite.Create(tex, new Rect(0, 0, _w, _h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
                sprite.name = name;
                return sprite;
            }
        }
    }
}
