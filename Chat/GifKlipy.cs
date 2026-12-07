using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace BarrkUI.ChatOverhaul
{
    // One search hit, reduced to the three pictures the feature actually uses.
    internal sealed class GifResult
    {
        public string Slug;
        public string Title;

        public string ThumbUrl;        // a still (jpg) for the grid
        public string PreviewUrl;      // a small animation, loaded when the pointer rests on the tile
        public string ShareUrl;        // the animation that is sent to chat

        public int ShareWidth;
        public int ShareHeight;
        public long ShareBytes;
    }

    // The KLIPY side of GIF search: how a request is spelled and how an answer is read. Pure (no Unity
    // types), so the parser can be exercised against real response bodies outside the game.
    //
    // WHY KLIPY. Google's Tenor API stopped issuing keys on 13 January 2026 and ended on 30 June 2026.
    // KLIPY is the free successor (founded by former Tenor staff, near-identical request shape), and it has
    // what the feature needs: a per-request `content_filter` level and several renditions per GIF.
    //
    // THE RULES THAT SHAPE THE REST OF THE FEATURE (docs.klipy.com/integration-requirements):
    //   - requests and media loads must originate from the player's own client, never a relay - so the
    //     search runs on the sender's machine and each receiver loads the picture itself;
    //   - media is loaded from the URLs the API returned, as returned - which is why a share carries the
    //     URL and not an id the receiver would have to rebuild a URL from;
    //   - media is not stored or re-hosted - so nothing here is ever written to disk;
    //   - results are shown in the order given, none dropped for taste - the content filter is the API's
    //     `content_filter`, set per request, not a second pass of ours.
    internal static class GifKlipy
    {
        public const string Credit = "KLIPY";

        // The default placeholder text of the search input - the one REQUIRED item on KLIPY's attribution page
        // (docs.klipy.com/attribution). "Powered by KLIPY" and a watermark are optional; this is not.
        //
        // 9L: a LITERAL, deliberately - never a VosText key and never translated. KLIPY's terms ask for exactly these words as
        // the search field's placeholder, so every language shows "Search KLIPY" (GifCheck asserts it; the footer and the
        // field's tooltip next to it are ordinary 9L text).
        public const string SearchPlaceholder = "Search KLIPY";

        public const int PerPage = 24;
        public const int MaxQueryLength = 50;

        // A shared GIF is downloaded by every receiver, so the bigger rendition is only sent when it is
        // reasonable to push at everyone. The small rendition is always available as the fallback.
        public const long MaxShareBytes = 1500000;

        private const int MaxResponseChars = 3000000;

        // ---- requests -------------------------------------------------------------------------------

        private static string Base(string key) => "https://" + GifUrlGuard.ApiHost + "/api/v1/" + key + "/gifs/";

        // The key is validated by the caller (GifUrlGuard.IsKey) - it becomes a path segment here.
        public static string TrendingUrl(string key, int page, string customerId, string locale, string contentFilter)
        {
            return Base(key) + "trending" + Query(page, null, customerId, locale, contentFilter);
        }

        public static string SearchUrl(string key, string query, int page, string customerId, string locale, string contentFilter)
        {
            return Base(key) + "search" + Query(page, query, customerId, locale, contentFilter);
        }

        public static string ShareTriggerUrl(string key, string slug) => Base(key) + "share/" + slug;

        // format_filter trims the response to the two formats used (a still and an animation): KLIPY's own
        // guidance puts the saving at over 70% of the body. content_filter is ALWAYS sent - the API's own
        // default is "off".
        private static string Query(int page, string query, string customerId, string locale, string contentFilter)
        {
            string q = "?page=" + Math.Max(1, page).ToString(CultureInfo.InvariantCulture)
                       + "&per_page=" + PerPage.ToString(CultureInfo.InvariantCulture);

            if (!string.IsNullOrEmpty(query)) q += "&q=" + Uri.EscapeDataString(query);
            if (!string.IsNullOrEmpty(customerId)) q += "&customer_id=" + Uri.EscapeDataString(customerId);
            if (!string.IsNullOrEmpty(locale)) q += "&locale=" + Uri.EscapeDataString(locale);

            return q + "&content_filter=" + Uri.EscapeDataString(contentFilter) + "&format_filter=gif,jpg";
        }

        // The words the player typed, reduced to what a search box should send: control characters out,
        // whitespace collapsed, capped at the length the API takes.
        public static string CleanQuery(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;

            var sb = new System.Text.StringBuilder(raw.Length);
            bool space = false;

            foreach (char c in raw)
            {
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (char.IsControl(c)) continue;

                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
                if (sb.Length >= MaxQueryLength) break;
            }

            return sb.ToString();
        }

        // ---- answers --------------------------------------------------------------------------------

        // The API's own explanation of a refusal, from a body like
        //   {"result":false,"errors":{"message":["The provided API key is invalid."]}}
        // or null when there is none worth showing. Printable characters only, and short: it is shown to
        // the player in a status line.
        public static string ReadErrorMessage(string body)
        {
            if (string.IsNullOrEmpty(body)) return null;

            try
            {
                JToken message = JObject.Parse(body)["errors"]?["message"];
                string text = message is JArray array && array.Count > 0 ? array[0].Value<string>() : message?.Value<string>();

                return string.IsNullOrWhiteSpace(text) ? null : GifUrlGuard.Title(text, 100);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private struct Rendition
        {
            public string Url;
            public int Width;
            public int Height;
            public long Size;
        }

        public static bool TryParse(string json, out List<GifResult> results, out bool hasNext, out string error)
        {
            results = new List<GifResult>();
            hasNext = false;
            error = null;

            if (string.IsNullOrEmpty(json) || json.Length > MaxResponseChars)
            {
                error = "empty or oversized response";
                return false;
            }

            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (Exception ex)
            {
                error = "not JSON (" + ex.Message + ")";
                return false;
            }

            JToken ok = root["result"];
            if (ok != null && ok.Type == JTokenType.Boolean && !(bool)ok)
            {
                error = "the service refused the request";
                return false;
            }

            var data = root["data"] as JObject;
            var items = (data != null ? data["data"] : root["data"]) as JArray;
            if (items == null)
            {
                error = "no results in the response";
                return false;
            }

            JToken next = data?["has_next"];
            hasNext = next != null && next.Type == JTokenType.Boolean && (bool)next;

            foreach (JToken token in items)
            {
                var item = token as JObject;
                if (item == null) continue;

                try
                {
                    GifResult result = ReadItem(item);
                    if (result != null) results.Add(result);
                }
                catch (Exception)
                {
                    // One odd entry (a width that is a string, a size that is an object) is that entry's
                    // problem, not the page's.
                }
            }

            return true;
        }

        private static GifResult ReadItem(JObject item)
        {
            // Ads and anything else that is not a GIF cannot be shown in a GIF grid.
            string type = item.Value<string>("type");
            if (type != null && !string.Equals(type, "gif", StringComparison.OrdinalIgnoreCase)) return null;

            string slug = item.Value<string>("slug");
            if (!GifUrlGuard.IsSlug(slug)) return null;

            var file = item["file"] as JObject;
            if (file == null) return null;

            Rendition thumb = Pick(file, "jpg", "xs", "sm");
            Rendition preview = Pick(file, "gif", "xs", "sm");
            Rendition small = Pick(file, "gif", "sm");

            // The bigger animation when it is a sensible size to send to everyone; otherwise the small
            // one. An unknown size is trusted - the receiver enforces its own download cap regardless.
            Rendition share = small.Url != null && (small.Size == 0 || small.Size <= MaxShareBytes) ? small : preview;

            if (thumb.Url == null || share.Url == null) return null;

            return new GifResult
            {
                Slug = slug,
                Title = GifUrlGuard.Title(item.Value<string>("title"), 48),
                ThumbUrl = thumb.Url,
                PreviewUrl = preview.Url ?? share.Url,
                ShareUrl = share.Url,
                ShareWidth = share.Width,
                ShareHeight = share.Height,
                ShareBytes = share.Size
            };
        }

        // The first size that has this format with a valid, allowed URL.
        private static Rendition Pick(JObject file, string format, params string[] sizes)
        {
            string extension = "." + format;

            foreach (string size in sizes)
            {
                var rendition = (file[size] as JObject)?[format] as JObject;
                if (rendition == null) continue;

                if (!GifUrlGuard.TryMedia(rendition.Value<string>("url"), extension, out string clean)) continue;

                return new Rendition
                {
                    Url = clean,
                    Width = (int)Math.Min(Number(rendition, "width"), 4096),
                    Height = (int)Math.Min(Number(rendition, "height"), 4096),
                    Size = Number(rendition, "size")
                };
            }

            return default;
        }

        // Lenient on purpose: width, height and size are hints (the decoder reads the real dimensions out of
        // the file, and the receiver enforces its own byte cap), so a field that is missing or not a number
        // is zero, not a reason to lose the result.
        private static long Number(JObject o, string name)
        {
            var value = o[name] as JValue;
            if (value == null) return 0;
            if (value.Type != JTokenType.Integer && value.Type != JTokenType.Float) return 0;

            double d = Convert.ToDouble(value.Value, CultureInfo.InvariantCulture);
            return d > 0 && d < long.MaxValue ? (long)d : 0;
        }
    }
}
