using System.Collections.Generic;

namespace BarrkUI.ChatOverhaul
{
    // What a shared GIF is, as far as this client knows: where it lives and what to call it. NOT the
    // picture - that is loaded from the URL, on demand, by GifMedia, and dropped again when idle.
    internal sealed class GifShareEntry
    {
        public long SenderId;
        public string Id;
        public string Url;        // validated KLIPY animation URL (GifUrlGuard)
        public string Slug;       // KLIPY's id for it, for a report or an analytics ping; may be empty
        public string Title;      // sanitised (GifUrlGuard.Title)
    }

    // Bounded, oldest-out, like ItemShareCache and for the same reason: an entry is only needed while the
    // chat line that links to it can still be scrolled to.
    internal static class GifShareCache
    {
        private const int MaxEntries = 200;

        private static readonly Dictionary<string, GifShareEntry> _entries = new Dictionary<string, GifShareEntry>();
        private static readonly Queue<string> _order = new Queue<string>();

        public static int Count => _entries.Count;

        public static void Add(GifShareEntry entry)
        {
            if (entry == null || entry.Id == null) return;

            if (_entries.ContainsKey(entry.Id))
            {
                _entries[entry.Id] = entry;
                return;
            }

            _entries[entry.Id] = entry;
            _order.Enqueue(entry.Id);

            while (_order.Count > MaxEntries) _entries.Remove(_order.Dequeue());
        }

        public static bool TryGet(string id, out GifShareEntry entry) => _entries.TryGetValue(id, out entry);

        // For the self-test, which must not leave its fixtures in a real session's cache. (The id also stays
        // in the eviction queue until it ages out, which is harmless: removing a missing key is a no-op.)
        public static void Remove(string id) => _entries.Remove(id);

        public static void Clear()
        {
            _entries.Clear();
            _order.Clear();
        }
    }

    // How a shared GIF shows up in a chat line. It rides the item-share machinery (ItemShareProtocol): the
    // line carries an id between private-use sentinels, the receive-side prefix swaps the id for a TMP link
    // whose brackets are escaped past the game's `<`/`>` strip, and the output stage makes them real. Read
    // that file's header for why every step is shaped the way it is - this only supplies the GIF's half.
    //
    // A GIF's id is "{originUserId:x}-g{counter:x}". The 'g' is what tells it from an item's
    // "{originUserId:x}-{counter:x}", so the two namespaces can never collide even for one sender, and the
    // origin before the dash is checked against the transport-stamped sender exactly as an item's is.
    internal static class GifShareProtocol
    {
        // Own prefix, so a GIF link can never be mistaken for an item link (or another mod's) by the hover.
        public const string LinkIdPrefix = "VikingOS_gif:";

        // Light blue: it is a link, and nothing else in the log is.
        private const string LinkColour = "#9FD8FF";

        public static string MakeId(long originId, long counter)
        {
            return originId.ToString("x") + "-g" + counter.ToString("x");
        }

        public static bool IsGifId(string shareId)
        {
            if (string.IsNullOrEmpty(shareId)) return false;

            int dash = shareId.IndexOf('-');
            return dash > 0 && dash + 1 < shareId.Length && shareId[dash + 1] == 'g';
        }

        public static bool TryGetGifIdFromLinkId(string linkId, out string gifId)
        {
            if (linkId != null && linkId.StartsWith(LinkIdPrefix, System.StringComparison.Ordinal))
            {
                gifId = linkId.Substring(LinkIdPrefix.Length);
                return true;
            }

            gifId = null;
            return false;
        }

        // Called by ItemShareProtocol.ResolveLinks once the id's origin has been checked against the sender.
        // Returns the bracket-escaped link fragment. The title was sanitised when the entry was made, and
        // is the only sender-supplied text that reaches the line.
        public static string ResolveFragment(string shareId)
        {
            if (!GifShareCache.TryGet(shareId, out GifShareEntry entry))
            {
                // Should be unreachable - the entry is cached from the same RPC that carries the line.
                Diagnostics.Trace(() => $"gif share \"{shareId}\" has no cache entry - the message did not arrive via VikingOS_ChatGif.");
                return "[GIF]";
            }

            char open = ItemShareProtocol.EscapedOpen;
            char close = ItemShareProtocol.EscapedClose;

            return $"{open}link=\"{LinkIdPrefix}{shareId}\"{close}" +
                   $"{open}color={LinkColour}{close}:clapper: {entry.Title}{open}/color{close}" +
                   $"{open}/link{close}";
        }
    }
}
