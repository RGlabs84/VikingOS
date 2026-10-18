using System;
using System.Text;
using System.Text.RegularExpressions;

namespace BarrkUI.ChatOverhaul
{
    // Everything the GIF feature will ever fetch or show passes through here first.
    //
    // A shared GIF crosses the network as a URL, written by whichever client sent it, and every receiving
    // client then loads it. So the receiver treats that URL as hostile no matter who relayed it: a modified
    // client could name any address on the internet, and loading it would hand that address the receiver's
    // IP (and, for a crafted file, the GIF decoder's attention). The rule is therefore an allowlist of KLIPY's
    // own delivery hosts, taken from KLIPY's published network requirements, over https only, with a path made
    // of nothing but the characters KLIPY's own URLs use. Anything else is not "sanitised", it is dropped.
    //
    // PURE, on purpose: no Unity types, so the rules can be tested without the game.
    internal static class GifUrlGuard
    {
        public const string ApiHost = "api.klipy.com";

        // docs.klipy.com/network-requirements: "Media delivery (GIFs, stickers, thumbnails)".
        private static readonly string[] MediaHosts = { "static.klipy.com", "static1.klipy.com", "static2.klipy.com" };

        public const int MaxUrlLength = 300;

        private static readonly Regex PathPattern = new Regex(@"^/[A-Za-z0-9._/\-]{1,260}$", RegexOptions.Compiled);
        private static readonly Regex SlugPattern = new Regex(@"^[A-Za-z0-9_\-]{1,100}$", RegexOptions.Compiled);

        // The key rides in the URL PATH (api/v1/{app_key}/...), so anything that could end the path segment
        // or start another is refused. RFC 3986's unreserved characters are the whole alphabet.
        private static readonly Regex KeyPattern = new Regex(@"^[A-Za-z0-9._~\-]{8,200}$", RegexOptions.Compiled);

        // Returns the URL rebuilt from its validated parts (so nothing the caller passed in survives
        // unchecked), and only when its extension is the one wanted: ".gif" for an animation, ".jpg" for a
        // still. The extension is checked because KLIPY serves webp/mp4/webm from the same hosts and a
        // different format arriving where a GIF was promised is a mismatch, not a variation.
        public static bool TryMedia(string url, string wantedExtension, out string clean)
        {
            clean = null;

            if (string.IsNullOrEmpty(url) || url.Length > MaxUrlLength) return false;

            // Checked on the text as written, before parsing: Uri quietly rewrites "/a/../b" and "%2e%2e" into
            // a different path, and a URL that needs rewriting was never one of KLIPY's.
            if (url.IndexOf("..", StringComparison.Ordinal) >= 0 || url.IndexOf('%') >= 0 || url.IndexOf('\\') >= 0) return false;

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)) return false;

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)) return false;
            if (!uri.IsDefaultPort) return false;
            if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)) return false;

            string host = uri.Host.ToLowerInvariant();
            if (Array.IndexOf(MediaHosts, host) < 0) return false;

            // AbsolutePath keeps percent-escapes as written, and '%' is not in the allowed alphabet, so an
            // escaped dot or slash is refused outright rather than decoded into something else.
            string path = uri.AbsolutePath;
            if (!PathPattern.IsMatch(path) || path.IndexOf("..", StringComparison.Ordinal) >= 0) return false;

            if (wantedExtension != null && !path.EndsWith(wantedExtension, StringComparison.OrdinalIgnoreCase)) return false;

            clean = "https://" + host + path;
            return true;
        }

        public static bool IsSlug(string slug) => slug != null && SlugPattern.IsMatch(slug);

        public static bool IsKey(string key) => key != null && KeyPattern.IsMatch(key);

        // A title is text a stranger wrote that this client will put into the chat log, so it is reduced to
        // plain printable characters. The cases that matter:
        //   - '<' and '>' are removed: Chat.OnNewChatMessage strips them anyway, and the share link is built
        //     from brackets we escape ourselves (ItemShareProtocol) - a title must never carry a tag.
        //   - U+E000..U+F8FF (private use) is removed: U+E000..U+E003 are the sentinels the share protocol
        //     is built on, and a title containing one could forge a link.
        //   - Control characters and surrogates are removed: newlines would break the log line, and half a
        //     surrogate pair is an invalid string.
        public static string Title(string raw, int max)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "GIF";

            var sb = new StringBuilder(Math.Min(raw.Length, max + 1));
            bool pendingSpace = false;
            bool truncated = false;

            foreach (char c in raw)
            {
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = sb.Length > 0;
                    continue;
                }

                if (char.IsControl(c) || char.IsSurrogate(c) || c == '<' || c == '>' || (c >= '' && c <= ''))
                {
                    continue;
                }

                if (sb.Length + (pendingSpace ? 2 : 1) > max)
                {
                    truncated = true;
                    break;
                }

                if (pendingSpace)
                {
                    sb.Append(' ');
                    pendingSpace = false;
                }

                sb.Append(c);
            }

            if (sb.Length == 0) return "GIF";
            return truncated ? sb.ToString() + "…" : sb.ToString();
        }
    }
}
