using SharedUI;
using UnityEngine;

namespace BarrkUI.Skin
{
    // The VALtima trim: the leather-and-brass rim the UO art skin puts round the inventory, drawn round VikingOS's own windows
    // (chat, the share box, trade, the quest windows, the emoji and GIF panels, the player picker, item tooltips, the layout menu)
    // so they match the panels beside them. The user, 2026-10-13, over a chat window and a share box in cream gilt next to an
    // inventory in leather: "also need valtima trim".
    //
    // It draws the SAME picture the panels wear (PanelTheme.Swap takes container.panel, then inventory.panel), cut as a nine-slice
    // by the border the art's skin.json gives it. The picture belongs to the VALtimaOnline mod; VikingOS ships none of it, so
    // with the skin off, or no art in the folder, or a picture without a usable border, this falls back to the gilt frame the
    // window always had. A caller swaps one call, GiltFrameTheme.DrawFrame(r) for ValtimaTrim.DrawFrame(r), and nothing else.
    //
    // THE GEOMETRY MATCHES THE GILT FRAME'S. GiltFrameTheme lays its rails INSIDE the rect it is given, a band of Band wide, and
    // every window in this mod is laid out against that (the chat's pad is Band + 4, the share box's inset Band + 8). So the
    // leather is scaled until it fills that band, and its inner edge (the slice line) is put exactly on the rail's inner edge:
    // no window moves a pixel. The art's own slice is wider than its leather, because the picture starts with a clear margin
    // (14 of the container picture's 48 slice pixels are transparent), so the margin is measured from the picture and the
    // leather, not the slice, is what gets scaled to the band. The picture is drawn into a rect that reaches a few pixels past
    // the window's own, by exactly the slice's overshoot; the part that reaches out is the clear margin.
    // ONLY THE RIM IS DRAWN, never the picture's middle. The chat window's body must stay see-through (the log reads against the
    // world, as vanilla drew it), and the windows that want a fill already draw one with DrawPanelFill, which keeps answering to
    // the player's Panel Colour and Panel Opacity.
    internal static class ValtimaTrim
    {
        // How far inside the window's edge the leather starts, in pixels: the rim sits in the band the gilt rails used, a little
        // in from the edge, as the leather panels beside it do.
        private const float Seat = 2f;

        // The picture measured once: the clear pixels before the leather on its left edge, at mid height. Kept for the sprite it
        // was measured for; the art being regenerated gives a new sprite, which is measured again.
        private static Sprite _measured;
        private static float _clear;

        // Whether a rim would be drawn right now. For callers that lay out differently when it is.
        public static bool Active => Art() != null;

        public static void DrawFrame(Rect r)
        {
            Sprite art = Art();
            if (art == null || !TryDraw(art, r)) GiltFrameTheme.DrawFrame(r);
        }

        // The same picture the inventory panels wear: the leather container panel, the wooden inventory panel when it is absent.
        private static Sprite Art()
        {
            return UoArtSkin.SpriteFor(UoArtSkin.ContainerPanel) ?? UoArtSkin.SpriteFor(UoArtSkin.InventoryPanel);
        }

        // False when this picture cannot be cut as a rim round this rect, so the caller draws the gilt frame instead.
        private static bool TryDraw(Sprite art, Rect r)
        {
            Texture2D texture = art.texture;
            if (texture == null) return false;

            // Unity counts a sprite's border from its bottom-left corner: left, bottom, right, top, in picture pixels.
            Vector4 border = art.border;
            if (!(border.x > 0f) || !(border.y > 0f) || !(border.z > 0f) || !(border.w > 0f)) return false;   // no slice in skin.json

            float w = texture.width, h = texture.height;
            if (!(w > 0f) || !(h > 0f)) return false;
            if (border.x + border.z >= w || border.y + border.w >= h) return false;

            // The leather runs from the first opaque pixel to the slice line. A picture with no clear margin, or one too thin to
            // measure, is taken whole.
            float clear = ClearMargin(art, texture, border.x);
            float leather = border.x - clear;
            if (leather < 4f) { clear = 0f; leather = border.x; }
            if (!(leather > 0f)) return false;

            float k = (GiltFrameTheme.Band - Seat) / leather;
            float left = border.x * k, bottom = border.y * k, right = border.z * k, top = border.w * k;

            // Where the slice lines must land: Band in from each edge of the window. A border wider than Band reaches out past the
            // window's edge by the difference, a narrower one stops short of it.
            r = Rect.MinMaxRect(r.xMin - (left - GiltFrameTheme.Band), r.yMin - (top - GiltFrameTheme.Band),
                r.xMax + (right - GiltFrameTheme.Band), r.yMax + (bottom - GiltFrameTheme.Band));
            if (r.width <= left + right || r.height <= top + bottom) return false;

            float u1 = border.x / w, u2 = (w - border.z) / w;       // the slice lines across the picture
            float v1 = border.y / h, v2 = (h - border.w) / h;       // ... and up it, from the bottom

            float innerW = r.width - left - right, innerH = r.height - top - bottom;

            // Corners, then the four edges. The middle is left alone.
            Piece(new Rect(r.x, r.y, left, top), texture, new Rect(0f, v2, u1, 1f - v2));
            Piece(new Rect(r.xMax - right, r.y, right, top), texture, new Rect(u2, v2, 1f - u2, 1f - v2));
            Piece(new Rect(r.x, r.yMax - bottom, left, bottom), texture, new Rect(0f, 0f, u1, v1));
            Piece(new Rect(r.xMax - right, r.yMax - bottom, right, bottom), texture, new Rect(u2, 0f, 1f - u2, v1));

            Piece(new Rect(r.x + left, r.y, innerW, top), texture, new Rect(u1, v2, u2 - u1, 1f - v2));
            Piece(new Rect(r.x + left, r.yMax - bottom, innerW, bottom), texture, new Rect(u1, 0f, u2 - u1, v1));
            Piece(new Rect(r.x, r.y + top, left, innerH), texture, new Rect(0f, v1, u1, v2 - v1));
            Piece(new Rect(r.xMax - right, r.y + top, right, innerH), texture, new Rect(u2, v1, 1f - u2, v2 - v1));

            return true;
        }

        // How many pixels along the left edge, at mid height, are clear before the first mostly opaque one. Zero when the picture
        // cannot be read.
        private static float ClearMargin(Sprite art, Texture2D texture, float limit)
        {
            if (art == _measured) return _clear;

            _measured = art;
            _clear = 0f;
            try
            {
                int y = texture.height / 2;
                int to = (int)Mathf.Min(limit, texture.width);
                for (int x = 0; x < to; x++)
                {
                    if (texture.GetPixel(x, y).a > 0.5f)
                    {
                        _clear = x;
                        break;
                    }
                }
            }
            catch (System.Exception)
            {
                _clear = 0f;   // an unreadable picture is drawn whole
            }

            return _clear;
        }

        private static void Piece(Rect to, Texture2D texture, Rect uv)
        {
            GUI.DrawTextureWithTexCoords(to, texture, uv, true);
        }
    }
}
