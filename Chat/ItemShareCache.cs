using System.Collections.Generic;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // What we actually know about a shared item, resolved once on receipt of the RPC (not re-resolved per
    // frame the tooltip is shown).
    //
    // SenderId is the ZRoutedRpc transport sender - a long stamped by the networking layer itself, which
    // the RPC payload content cannot lie about. It is checked twice, both times against the origin encoded
    // in the share id ("{originUserId:x}-{counter:x}", see ItemShareProtocol.TryGetOriginId):
    //   - ItemShareRpc.ReadPayload rejects data whose id does not belong to the peer that sent it, so a
    //     client cannot broadcast items under another player's identity;
    //   - ItemShareProtocol.ResolveLinks rejects a sentinel whose id does not belong to the sender of the
    //     message carrying it, which additionally catches an id copied out of somebody else's older line.
    // Neither check needs a lookup or a cache hit, so neither depends on message ordering.
    internal sealed class ItemShareEntry
    {
        public long SenderId;
        public string PrefabName;
        public int Quality;
        public int Variant;
        public float Durability;
        public string CrafterName;

        // Resolved once at receive time via ObjectDB, so the tooltip draw never has to touch it again.
        public string DisplayName;
        public string TooltipText;
        public Sprite Icon;
    }

    // Bounded receive-side cache of shares we've seen this session, keyed by share id. Every player who has
    // ever shared or received an item share accumulates entries here for as long as the session runs -
    // capped and evicted oldest-first so a long session doesn't grow this without bound (same discipline as
    // DeepReflectionWalker's MAX_ITEMS and TortalPortal's various bounded caches).
    //
    // The cap matches Terminal's own chat scrollback (m_maxBufferLength = 300, decompile 35705): an entry
    // is only still needed while the line referencing it can still be scrolled to, so evicting on the same
    // horizon vanilla forgets the message means a visible link never loses its tooltip.
    internal static class ItemShareCache
    {
        private const int MaxEntries = 300;

        private static readonly Dictionary<string, ItemShareEntry> _entries = new Dictionary<string, ItemShareEntry>();
        private static readonly Queue<string> _order = new Queue<string>();

        public static void Add(string shareId, ItemShareEntry entry)
        {
            if (_entries.ContainsKey(shareId))
            {
                _entries[shareId] = entry;
                return;
            }

            _entries[shareId] = entry;
            _order.Enqueue(shareId);

            while (_order.Count > MaxEntries)
            {
                string oldest = _order.Dequeue();
                _entries.Remove(oldest);
            }
        }

        public static bool TryGet(string shareId, out ItemShareEntry entry)
        {
            return _entries.TryGetValue(shareId, out entry);
        }

        public static int Count => _entries.Count;

        // Called when a world ends (SessionState.Reset). Entries hold Sprites and resolved strings owned by
        // the ObjectDB that is about to be destroyed, so carrying them into the next world would mean stale
        // names and destroyed textures.
        public static void Clear()
        {
            _entries.Clear();
            _order.Clear();
        }
    }
}
