using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // The state of the GIF search the player is looking at: which key, what was asked, what came back.
    // GifPicker draws it; GifKlipy spells the requests and reads the answers; GifHttp moves the bytes.
    //
    // ONE REQUEST MATTERS AT A TIME. Typing fires a search per pause, and the answers come back in whatever
    // order the network likes, so every request is numbered and an answer for anything but the latest is
    // thrown away on arrival - otherwise "cat" typed after "ca" could be overwritten by the slower "ca".
    internal static class GifSearch
    {
        public enum Phase
        {
            Idle,
            Loading,
            Ready,
            Error
        }

        // The app key VikingOS ships with, so a player needs no setup. KLIPY's terms are that a key belongs to
        // whoever registered the app (the VikingOS author, who handed it over and approved embedding it,
        // 2026-10-11); a player's own "GIF Search API Key" setting, when set, replaces it. It is an app key, not
        // a secret - it travels in every request URL and sits in the DLL of any build that carries it - and
        // this repository is private. If that ever changes, rotate the key in KLIPY's Partner Panel (API Keys)
        // first and paste the new one here.
        //
        // While the key is in KLIPY's testing mode it allows 100 requests an hour IN TOTAL (the response says
        // so: x-ratelimit-limit: 100, read 2026-10-11), shared by everyone using a build that carries it.
        // Production access, requested in the Partner Panel, unlocks this same key: no rebuild.
        private const string BuiltInKey = "WOh5vWL0UxvnQ2VaRDI2lKGK9pV3EMd7zr86Bzt9bQjLqaG4Zp3t5ntxesaIVCW5";

        public static Phase State { get; private set; }

        // 9L: held as a key and its words, and worded when it is read, so an error that is on screen follows a change of
        // language instead of staying in the language it happened in.
        private static string _errorKey;
        private static object[] _errorWords;

        public static string Error => _errorKey == null ? null : VosText.L(_errorKey, _errorWords);

        private static void SetError(string key, params object[] words)
        {
            _errorKey = key;
            _errorWords = words;
        }

        public static readonly List<GifResult> Results = new List<GifResult>();

        // The query the held results answer ("" is trending), and the one most recently asked for - they
        // differ while a newer search is in flight.
        public static string ResultsQuery { get; private set; }
        public static string Requested { get; private set; }

        public static bool HasNext { get; private set; }
        public static bool KeyRejected { get; private set; }

        private static int _page;
        private static int _requestId;
        private static float _lastRequestAt = -10f;

        // ---- configuration --------------------------------------------------------------------------

        public static string Key
        {
            get
            {
                string configured = ConfiguredKey();
                return string.IsNullOrEmpty(configured) ? BuiltInKey : configured;
            }
        }

        // The player's own key, as typed. Quotes are trimmed too: a key pasted into a .cfg line often arrives
        // wrapped in them.
        private static string ConfiguredKey()
        {
            string configured = Configuration.ConfigManager.gifApiKey != null
                ? Configuration.ConfigManager.gifApiKey.Value
                : null;

            return configured?.Trim().Trim('"', '\'').Trim();
        }

        // The search is running on the key that ships with the mod, not one the player set.
        public static bool UsingBuiltInKey => BuiltInKey.Length > 0 && string.IsNullOrEmpty(ConfiguredKey());

        public static bool Configured => GifUrlGuard.IsKey(Key);

        // The server's switch (a client with no VikingOS server in the picture uses its own setting).
        public static bool AllowedByServer =>
            Configuration.ConfigManager.gifAllowShared == null || Configuration.ConfigManager.gifAllowShared.Value;

        // Always sent, and the server's to set: KLIPY's own default is "off", so a missing parameter would be
        // the least safe setting there is.
        public static string ContentFilter
        {
            get
            {
                switch (Configuration.ConfigManager.gifContentFilter != null
                    ? Configuration.ConfigManager.gifContentFilter.Value
                    : Configuration.ConfigManager.GifContentFilter.High)
                {
                    case Configuration.ConfigManager.GifContentFilter.Low: return "low";
                    case Configuration.ConfigManager.GifContentFilter.Medium: return "medium";
                    default: return "high";
                }
            }
        }

        // An anonymous, stable per-install id: KLIPY asks for one so that its ranking and abuse handling
        // can tell users apart without knowing who they are. A random GUID kept in the config - never a
        // Steam id or a player name.
        private static string CustomerId
        {
            get
            {
                var entry = Configuration.ConfigManager.gifCustomerId;
                if (entry == null) return null;

                if (string.IsNullOrEmpty(entry.Value)) entry.Value = Guid.NewGuid().ToString("N");
                return entry.Value;
            }
        }

        private static string _locale;

        private static string Locale
        {
            get
            {
                if (_locale != null) return _locale;

                string code = "us";
                try
                {
                    string region = RegionInfo.CurrentRegion.TwoLetterISORegionName;
                    if (region != null && region.Length == 2 && char.IsLetter(region[0]) && char.IsLetter(region[1])
                        && !string.Equals(region, "IV", StringComparison.OrdinalIgnoreCase))
                    {
                        code = region.ToLowerInvariant();
                    }
                }
                catch (Exception)
                {
                    // A culture with no region (the invariant one, on some Linux setups): the default stands.
                }

                return _locale = code;
            }
        }

        // ---- searching ------------------------------------------------------------------------------

        // A fresh search. An empty query is "trending".
        public static void Begin(string query)
        {
            Fetch(GifKlipy.CleanQuery(query), 1, false);
        }

        public static void More()
        {
            if (!HasNext || State == Phase.Loading) return;
            Fetch(ResultsQuery ?? string.Empty, _page + 1, true);
        }

        private static void Fetch(string query, int page, bool append)
        {
            string key = Key;
            if (!GifUrlGuard.IsKey(key))
            {
                State = Phase.Error;
                SetError("vos_chat_gif_err_nokey");
                return;
            }

            // The same question asked twice in a breath (a held Enter, a double click on More) is one request.
            if (Time.unscaledTime - _lastRequestAt < 0.25f && State == Phase.Loading && query == Requested) return;
            _lastRequestAt = Time.unscaledTime;

            int id = ++_requestId;
            Requested = query;
            State = Phase.Loading;
            SetError(null);

            string url = query.Length == 0
                ? GifKlipy.TrendingUrl(key, page, CustomerId, Locale, ContentFilter)
                : GifKlipy.SearchUrl(key, query, page, CustomerId, Locale, ContentFilter);

            GifHttp.Get(url, 1500000, (bytes, error) => OnAnswer(id, query, page, append, bytes, error), true);
        }

        private static void OnAnswer(int id, string query, int page, bool append, byte[] bytes, string error)
        {
            if (id != _requestId) return;   // a newer search has been asked for since

            if (error != null)
            {
                // "HTTP 404\n{json}": the status line first, then whatever the API said about it.
                int newline = error.IndexOf('\n');
                string status = newline < 0 ? error : error.Substring(0, newline);
                string said = newline < 0 ? null : GifKlipy.ReadErrorMessage(error.Substring(newline + 1));

                // KLIPY answers a key it does not recognise with a 404 and a message, not a 401, so the
                // status alone cannot say "bad key" - the words have to be read too.
                KeyRejected = status == "HTTP 401" || status == "HTTP 403"
                              || (said != null && said.IndexOf("api key", StringComparison.OrdinalIgnoreCase) >= 0);

                State = Phase.Error;
                SetFriendly(status, said);
                Diagnostics.Trace(() => $"gif: search \"{query}\" failed ({status}{(said != null ? ": " + said : "")}).");
                return;
            }

            if (!GifKlipy.TryParse(Encoding.UTF8.GetString(bytes), out List<GifResult> results, out bool hasNext, out string parseError))
            {
                // parseError is a technical detail in English (GifKlipy.TryParse is pure and has no language); it goes in as a word.
                State = Phase.Error;
                SetError("vos_chat_gif_err_unexpected", parseError);
                return;
            }

            if (!append) Results.Clear();
            Results.AddRange(results);

            ResultsQuery = query;
            HasNext = hasNext;
            KeyRejected = false;
            _page = page;
            State = Phase.Ready;

            Diagnostics.Trace(() => $"gif: \"{query}\" page {page} -> {results.Count} result(s), more={hasNext}.");
        }

        // Which words to show for a failed request (the keys are in English.Chat.cs; "GIF Search API Key" inside them is the
        // config entry's own name and stays English). `said` is KLIPY's own message and `status` the HTTP status: data.
        private static void SetFriendly(string status, string said)
        {
            if (KeyRejected)
            {
                SetError(UsingBuiltInKey ? "vos_chat_gif_err_builtin_key" : "vos_chat_gif_err_key");
                return;
            }

            switch (status)
            {
                case "HTTP 429":
                    // The key that ships with the mod has one hourly allowance for everybody who uses it.
                    SetError(UsingBuiltInKey ? "vos_chat_gif_err_allowance" : "vos_chat_gif_err_rate");
                    return;
                case "HTTP 404":
                    if (said != null) SetError("vos_chat_gif_err_says", said);
                    else SetError("vos_chat_gif_err_notfound");
                    return;
                default:
                    if (status != null && status.StartsWith("HTTP 5", StringComparison.Ordinal)) SetError("vos_chat_gif_err_server");
                    else if (said != null) SetError("vos_chat_gif_err_says", said);
                    else SetError("vos_chat_gif_err_reach", status);
                    return;
            }
        }

        // Forget what is held: the picker is closed, or the world is being left.
        public static void Reset()
        {
            _requestId++;
            Results.Clear();
            ResultsQuery = null;
            Requested = null;
            HasNext = false;
            State = Phase.Idle;
            SetError(null);
            KeyRejected = false;
            _page = 0;
        }

        // ---- analytics ------------------------------------------------------------------------------

        // KLIPY asks to be told when one of its GIFs is actually sent ("share trigger"), because that is the
        // signal its ranking is built on. Anonymous (the customer id above), fire-and-forget, and skipped
        // without a valid key or slug.
        public static void NotifyShared(GifResult result, string query)
        {
            string key = Key;
            if (result == null || !GifUrlGuard.IsKey(key) || !GifUrlGuard.IsSlug(result.Slug)) return;

            var body = new StringBuilder("{");
            string customer = CustomerId;
            if (!string.IsNullOrEmpty(customer)) body.Append("\"customer_id\":\"").Append(customer).Append("\",");
            body.Append("\"q\":\"").Append(JsonEscape(query ?? string.Empty)).Append("\"}");

            GifHttp.Post(GifKlipy.ShareTriggerUrl(key, result.Slug), body.ToString());
        }

        private static string JsonEscape(string s)
        {
            var sb = new StringBuilder(s.Length + 2);
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 0x20) sb.Append(' ');
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
