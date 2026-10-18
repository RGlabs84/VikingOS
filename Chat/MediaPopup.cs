using SharedUI;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // The big, animated picture that appears over the game: beside the pointer for a hover (an emote, a
    // shared GIF's link, a tile in the GIF search), or above the chat window for a GIF that has just been
    // shared. One drawer, so they all look and behave alike.
    //
    // Why a popup at all: the chat log draws an emote from a small shared texture cell, and an emote that
    // is a smudge at that size is exactly what "oversized so people can see it" is about. This draws the
    // picture itself, at its own resolution, scaled by the GPU rather than resampled on the CPU.
    //
    // IMGUI, called from the chat window's OnGUI pass, so it sits above the game and the chat chrome the
    // same way the item tooltip does. It never takes input: nothing here is clickable, and a popup that
    // swallowed a click would be a popup that got in the way of the thing it was describing.
    internal static class MediaPopup
    {
        private const float Pad = 6f;

        // Beside the pointer, down and to the right like every tooltip, pulled back on screen.
        public static Rect DrawNearPointer(GifAsset asset, float maxSide)
        {
            if (asset == null) return default;

            Vector3 p = Input.mousePosition;
            return Draw(asset, new Vector2(p.x + 16f, Screen.height - p.y + 16f), maxSide, null);
        }

        // Above `anchor` (the chat window's frame) when there is room, below it when there is not.
        public static Rect DrawAbove(GifAsset asset, Rect anchor, float maxSide)
        {
            if (asset == null) return default;

            return Draw(asset, new Vector2(anchor.x, anchor.y), maxSide, anchor);
        }

        private static Rect Draw(GifAsset asset, Vector2 origin, float maxSide, Rect? above)
        {
            asset.LastUsed = Time.unscaledTime;

            float w;
            float h;
            string message = null;

            if (asset.State == GifAssetState.Ready && asset.Current != null)
            {
                asset.Advance();

                // Small pictures are enlarged (the point of the popup), large ones reduced so a popup never
                // dwarfs the chat window it is describing. The upscale is capped: past six times a 90-pixel
                // picture is a mosaic.
                float side = GiltFrameTheme.S(maxSide);
                float longest = Mathf.Max(1f, Mathf.Max(asset.Width, asset.Height));
                float scale = Mathf.Clamp(side / longest, 0.25f, 6f);

                w = asset.Width * scale;
                h = asset.Height * scale;
            }
            else
            {
                message = asset.State == GifAssetState.Failed ? "GIF unavailable" : "loading...";
                w = GiltFrameTheme.S(150f);
                h = GiltFrameTheme.S(34f);
            }

            float creditH = message == null && asset.Credit != null ? GiltFrameTheme.S(16f) : 0f;
            float outerW = w + Pad * 2f;
            float outerH = h + Pad * 2f + creditH;

            Rect outer;
            if (above.HasValue)
            {
                Rect a = above.Value;
                float y = a.y - outerH - 8f;
                if (y < 0f) y = a.yMax + 8f;

                outer = new Rect(Mathf.Clamp(origin.x, 0f, Mathf.Max(0f, Screen.width - outerW)),
                    Mathf.Clamp(y, 0f, Mathf.Max(0f, Screen.height - outerH)), outerW, outerH);
            }
            else
            {
                outer = new Rect(Mathf.Clamp(origin.x, 0f, Mathf.Max(0f, Screen.width - outerW)),
                    Mathf.Clamp(origin.y, 0f, Mathf.Max(0f, Screen.height - outerH)), outerW, outerH);
            }

            GiltFrameTheme.DrawFill(outer, new Color(0f, 0f, 0f, 0.82f));
            GiltFrameTheme.DrawOutline(outer, GiltFrameTheme.Gold, 1f);

            if (message != null)
            {
                GiltFrameTheme.DrawShadowed(new Rect(outer.x + Pad, outer.y + Pad, w, h), message, GiltFrameTheme.Note);
                return outer;
            }

            GUI.DrawTexture(new Rect(outer.x + Pad, outer.y + Pad, w, h), asset.Current, ScaleMode.StretchToFill, true);

            if (creditH > 0f)
            {
                GiltFrameTheme.DrawShadowed(new Rect(outer.x + Pad, outer.yMax - creditH - 2f, w, creditH), "via " + asset.Credit, GiltFrameTheme.Note);
            }

            return outer;
        }
    }
}
