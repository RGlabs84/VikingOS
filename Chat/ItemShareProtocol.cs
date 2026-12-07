using System.Globalization;
using System.Text.RegularExpressions;

namespace BarrkUI.ChatOverhaul
{
    // The in-text marker that says "a shared item goes HERE", and the two-stage escaping that lets it
    // survive Chat.OnNewChatMessage's own `<`/`>` stripping without weakening that stripping for anyone.
    //
    // The item's actual DATA does not travel through here at all - it rides in the same VikingOS_ChatItem
    // RPC as the chat line itself (see ItemShareRpc.cs), so by the time any of this runs the receiver has
    // already resolved and cached the item. This marker is purely positional.
    //
    // WHY THE ESCAPING EXISTS: Chat.OnNewChatMessage runs `text.Replace('<', ' ')` / `.Replace('>', ' ')`
    // on every message before it is displayed (decompile 34384-34385) - vanilla's guard against a player
    // typing rich-text markup into chat. Weakening that guard for everyone is a real griefing vector, so
    // instead of fighting it we never put a real `<`/`>` on the wire at all:
    //
    //   1. SEND: the chat text carries the share id wrapped in Unicode Private-Use-Area sentinels
    //      (U+E000/U+E001) - characters no real keyboard or IME can produce, so they cannot collide with
    //      anything a player actually typed. No angle brackets, so the strip does nothing to them.
    //   2. RESOLVE (ChatMessagePatch's OnNewChatMessage prefix, which runs BEFORE the strip): the sentinel
    //      becomes a TMP <link> fragment - but with its angle brackets written as a SECOND PUA pair
    //      (U+E002/U+E003), so the fragment is still inert to the strip about to run on the same text.
    //   3. UNESCAPE (ChatMessagePatch's prefixes on Terminal.AddString, which run AFTER the strip):
    //      U+E002/U+E003 become real `<`/`>`, turning the fragment into a live TMP link tag as it lands in
    //      the chat buffer.
    //
    // The only string ever promoted into live markup is our own DisplayName, resolved locally from this
    // client's ObjectDB/Localization - never a byte read verbatim out of the incoming message.
    internal static class ItemShareProtocol
    {
        // Built via numeric cast rather than a \u literal so the source renders as plain visible text in
        // every editor and diff tool regardless of font coverage - these four are all non-printable.
        private static readonly char SentinelStart = (char)0xE000;
        private static readonly char SentinelEnd = (char)0xE001;
        internal static readonly char EscapedOpen = (char)0xE002;
        internal static readonly char EscapedClose = (char)0xE003;

        private static readonly Regex SentinelPattern =
            new Regex(((char)0xE000) + "([A-Za-z0-9-]+)" + ((char)0xE001), RegexOptions.Compiled);

        // VikingOS-prefixed so the TMP link id can never be confused with another mod's link regions in the
        // same chat log - TMP_TextUtilities.FindIntersectingLink reports whatever link the cursor is over,
        // including one some other mod inserted. Purely client-local: it is written into the chat text and
        // read back by our own hover test in the same process, so unlike the RPC name it crosses nothing.
        public const string LinkIdPrefix = "VikingOS_item:";

        // Wraps a share id for embedding in outgoing chat text. The item NAME is deliberately not written
        // here - ResolveLinks substitutes the receiver's own localized name when it expands the sentinel,
        // so the name is never duplicated and never comes from the wire.
        public static string Wrap(string shareId)
        {
            return $"{SentinelStart}{shareId}{SentinelEnd}";
        }

        public static bool ContainsShare(string text)
        {
            return text != null && text.IndexOf(SentinelStart) >= 0;
        }

        // Replaces every sentinel with a (bracket-escaped) live link fragment, or an inert plain fallback
        // if the cache somehow has no entry. Safe to call on text with no sentinel at all.
        //
        // `senderId` is the transport-stamped sender of the message carrying this text. Because the item
        // data and the text arrive in the SAME RPC (ItemShareRpc.RPC_ChatItem), a peer cannot attach data
        // broadcast by somebody else to their own message - but the share id itself encodes its origin, so
        // we still check it, which also catches a replayed id lifted out of an older message.
        public static string ResolveLinks(string text, long senderId)
        {
            if (!ContainsShare(text)) return text;

            return SentinelPattern.Replace(text, match =>
            {
                string shareId = match.Groups[1].Value;

                // The inert fallback is plain 9L text, shown only on this machine ("vos_chat_shared_item").
                if (!TryGetOriginId(shareId, out long originId))
                {
                    Diagnostics.Trace(() => $"share \"{shareId}\" rejected: id carries no parseable origin.");
                    return VosText.L("vos_chat_shared_item");
                }

                if (originId != senderId)
                {
                    Diagnostics.Trace(() => $"share \"{shareId}\" rejected: minted by {originId:x} but the message came from {senderId:x} (replayed or spoofed).");
                    return VosText.L("vos_chat_shared_item");
                }

                // A shared GIF travels the same road (see GifShareProtocol); its id says so, and its data is
                // in a cache of its own.
                if (GifShareProtocol.IsGifId(shareId)) return GifShareProtocol.ResolveFragment(shareId);

                if (ItemShareCache.TryGet(shareId, out ItemShareEntry entry) && entry.DisplayName != null)
                {
                    Diagnostics.Trace(() => $"share \"{shareId}\" resolved to \"{entry.DisplayName}\" ({entry.PrefabName}).");

                    // The item's real icon, baked into a TMP sprite on first sight. The tag's brackets are
                    // escaped like the link's, so the strip about to run leaves both alone; ForWorldText
                    // strips both again, so the floater shows plain text. ✦ is the no-icon fallback only -
                    // beside the real picture it is just clutter.
                    string marker = ItemIconSprites.TryGetSpriteName(entry, out string spriteName)
                        ? $"{EscapedOpen}sprite name=\"{spriteName}\"{EscapedClose}"
                        : "✦";

                    return $"{EscapedOpen}link=\"{LinkIdPrefix}{shareId}\"{EscapedClose}" +
                           $"{marker} {entry.DisplayName}{EscapedOpen}/link{EscapedClose}";
                }

                // Should be unreachable: the item data rides in the same RPC as this text and is cached
                // before the display path is entered (ItemShareRpc.RPC_ChatItem). Reaching here means the
                // message arrived by some OTHER route, so say so rather than silently degrading.
                Diagnostics.Trace(() => $"share \"{shareId}\" has no cache entry - message did not arrive via VikingOS_ChatItem.");
                return VosText.L("vos_chat_shared_item");
            });
        }

        private static readonly Regex EscapedTagPattern =
            new Regex(((char)0xE002) + "[^" + ((char)0xE003) + "]*" + ((char)0xE003), RegexOptions.Compiled);

        private static bool NeedsOutputPass(string text)
        {
            return text != null && (text.IndexOf(EscapedOpen) >= 0 || text.IndexOf(SentinelStart) >= 0);
        }

        // ---- output stages -------------------------------------------------------------------------------
        //
        // Both run as prefixes AFTER OnNewChatMessage's `<`/`>` strip has already happened, and both also
        // mop up any sentinel that never got resolved (a message that reached the display path without
        // passing our OnNewChatMessage prefix) so a stray marker can never render as tofu.

        // The scrollback log: escaped brackets become real ones, turning the fragment into a live TMP link
        // that DrawLinkTooltip can hit-test.
        public static string ForChatLog(string text)
        {
            if (!NeedsOutputPass(text)) return text;

            // An evaluator, not a replacement string: the words may hold a "$" and a replacement string would read it.
            text = SentinelPattern.Replace(text, m => VosText.L("vos_chat_shared_item"));
            return text.Replace(EscapedOpen, '<').Replace(EscapedClose, '>');
        }

        // The floating world-space text: a throwaway GameObject with no hover target, so the link tags are
        // dead weight there. Drop the tags entirely and keep the visible name they wrapped.
        public static string ForWorldText(string text)
        {
            if (!NeedsOutputPass(text)) return text;

            text = SentinelPattern.Replace(text, m => VosText.L("vos_chat_shared_item"));
            return EscapedTagPattern.Replace(text, string.Empty);
        }

        // Share ids are minted as "{originUserId:x}-{counter:x}" (ItemShareRpc.Send), so the id carries its
        // own origin and validating it needs no lookup, no cache hit and no ordering assumption.
        public static bool TryGetOriginId(string shareId, out long originId)
        {
            originId = 0;
            if (string.IsNullOrEmpty(shareId)) return false;

            int dash = shareId.IndexOf('-');
            if (dash <= 0) return false;

            return long.TryParse(shareId.Substring(0, dash), NumberStyles.HexNumber,
                CultureInfo.InvariantCulture, out originId);
        }

        // The link id TMP hands back from FindIntersectingLink is the LinkIdPrefix + share id written
        // above, verbatim - this strips the prefix back off.
        public static bool TryGetShareIdFromLinkId(string linkId, out string shareId)
        {
            if (linkId != null && linkId.StartsWith(LinkIdPrefix))
            {
                shareId = linkId.Substring(LinkIdPrefix.Length);
                return true;
            }
            shareId = null;
            return false;
        }
    }
}
