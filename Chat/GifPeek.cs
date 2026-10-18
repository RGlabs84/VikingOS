using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // A GIF that has just been shared pops up above the chat window, big and moving, for a few seconds.
    //
    // Hovering the link in the chat log works too, but the chat log is hidden most of the time during play
    // and hovering needs a free cursor - so without this a shared GIF would be a line of text nobody was
    // looking at. The popup is the "oversized so people can see it" half of the feature.
    //
    // One at a time. A newer GIF replaces the one showing (after the older one has had a moment, so a burst
    // does not become a strobe), and the clock starts when the picture is READY, not when the message
    // arrived: the download takes a moment and the viewer should get the full time with it on screen.
    internal static class GifPeek
    {
        private const float ShowSeconds = 7f;
        private const float MinShowSeconds = 2.5f;
        private const float GiveUpSeconds = 12f;
        private const float MaxSide = 320f;

        private static GifShareEntry _current;
        private static GifShareEntry _next;
        private static float _arrivedAt;
        private static float _shownAt;     // 0 until the picture is on screen

        private static bool Wanted =>
            ChatFeatures.Enabled
            && GifSearch.AllowedByServer
            && (Configuration.ConfigManager.gifShowShared == null || Configuration.ConfigManager.gifShowShared.Value)
            && (Configuration.ConfigManager.gifAutoShow == null || Configuration.ConfigManager.gifAutoShow.Value);

        public static void Notify(GifShareEntry entry)
        {
            if (entry == null || !Wanted) return;

            // Start loading now, whether it is shown at once or waits its turn.
            GifMedia.Request(entry.Url, true);

            if (_current == null)
            {
                Begin(entry);
                return;
            }

            _next = entry;
        }

        private static void Begin(GifShareEntry entry)
        {
            _current = entry;
            _next = null;
            _arrivedAt = Time.unscaledTime;
            _shownAt = 0f;
        }

        public static void Clear()
        {
            _current = null;
            _next = null;
            _shownAt = 0f;
        }

        // `anchor` is the chat window's frame; the popup sits above it.
        public static void Draw(Rect anchor)
        {
            if (_current == null) return;

            float now = Time.unscaledTime;

            if (!Wanted)
            {
                Clear();
                return;
            }

            GifAsset asset = GifMedia.Request(_current.Url, true);

            if (asset.State == GifAssetState.Failed || (asset.State == GifAssetState.Loading && now - _arrivedAt > GiveUpSeconds))
            {
                Advance();
                return;
            }

            if (asset.State != GifAssetState.Ready) return;   // nothing flashes up until there is a picture

            if (_shownAt <= 0f)
            {
                _shownAt = now;
                asset.Restart();
            }

            // Something newer is waiting: let this one have its minimum, then hand over.
            if (_next != null && now - _shownAt >= MinShowSeconds)
            {
                Advance();
                return;
            }

            if (now - _shownAt >= ShowSeconds)
            {
                Advance();
                return;
            }

            MediaPopup.DrawAbove(asset, anchor, MaxSide);
        }

        private static void Advance()
        {
            GifShareEntry next = _next;
            _current = null;
            _shownAt = 0f;

            if (next != null) Begin(next);
        }
    }
}
