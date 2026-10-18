using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // vikingos_gifcheck - what to run when GIF search does not work, and the self-test the feature was
    // built against.
    //
    // It reports the settings that gate the feature, runs the checks that need no network (the address
    // allowlist against hostile input, the share payload round trip, the chat-link resolution), then the
    // ones that do (the API answers, the picture CDN answers, a GIF downloads, decodes and turns into
    // textures). 'vikingos_gifcheck send' also shares KLIPY's own documentation example GIF with yourself
    // through the real send path - the same trick vikingos_whispertest uses, since a routed RPC aimed at
    // your own uid is handled in the same call stack - so the whole receive side (the chat line, the link,
    // the popup) can be seen on one machine with no API key and no second player.
    //
    // The example GIF is the one in KLIPY's published API documentation. If KLIPY ever retires it the
    // network checks that use it fail with an HTTP error, which is a statement about that file, not about
    // the feature.
    internal static class GifCheck
    {
        private const string SampleGif = "https://static.klipy.com/ii/935d7ab9d8c6202580a668421940ec81/14/af/A4bPjSsj.gif";
        private const string SampleStill = "https://static.klipy.com/ii/935d7ab9d8c6202580a668421940ec81/14/af/cGfi4U83.jpg";
        private const string NoSuchPicture = "https://static.klipy.com/ii/00000000000000000000000000000000/00/00/nothere.gif";

        private const float StepTimeoutSeconds = 20f;

        private static bool _running;
        private static int _passed;
        private static int _failed;
        private static Action<string> _say;

        public static void Run(Action<string> say, bool send)
        {
            if (_running)
            {
                say("gifcheck: already running.");
                return;
            }

            if (Plugin.Instance == null)
            {
                say("gifcheck: the mod is not ready yet.");
                return;
            }

            _running = true;
            Plugin.Instance.StartCoroutine(Go(say, send));
        }

        private static void Check(string name, bool ok, string detail = null)
        {
            if (ok) _passed++; else _failed++;
            _say((ok ? "  ok    " : "  FAIL  ") + name + (detail != null ? "  (" + detail + ")" : string.Empty));
        }

        private static IEnumerator Go(Action<string> say, bool send)
        {
            _say = say;
            _passed = 0;
            _failed = 0;

            try
            {
                Settings();
                Guard();
                Payload();
                Resolution();
            }
            catch (Exception ex)
            {
                Check("offline checks ran without throwing", false, ex.Message);
            }

            // ---- the network ------------------------------------------------------------------------

            say("gifcheck: network");

            yield return Run(Fetch("picture CDN answers (a still)", SampleStill, 250000, (bytes, error) =>
                Check("downloaded the example still", bytes != null && bytes.Length > 100, error ?? (bytes != null ? bytes.Length + " bytes" : "no data"))));

            yield return Run(Fetch("size limit stops a big download", SampleGif, 10000, (bytes, error) =>
                Check("a 10 KB limit refused the 70 KB example GIF", bytes == null && error != null && error.IndexOf("larger", StringComparison.Ordinal) >= 0, error)));

            // KLIPY's CDN answers a path that does not exist with a placeholder GIF and a 200, not an error - so
            // "answered, one way or the other, without hanging or throwing" is the thing to check.
            yield return Run(Fetch("a picture that does not exist", NoSuchPicture, 250000, (bytes, error) =>
                Check("a picture that does not exist is answered cleanly", bytes != null || (error != null && error.StartsWith("HTTP ", StringComparison.Ordinal)),
                    bytes != null ? "KLIPY sent a placeholder (" + bytes.Length + " bytes)" : error)));

            yield return Run(ApiProbe());

            // ---- the pipeline -----------------------------------------------------------------------

            say("gifcheck: loading a still and an animation through the real pipeline");

            GifAsset still = GifMedia.Request(SampleStill, false);
            GifAsset anim = GifMedia.Request(SampleGif, true);

            float until = Time.realtimeSinceStartup + StepTimeoutSeconds;
            while ((still.State == GifAssetState.Loading || anim.State == GifAssetState.Loading) && Time.realtimeSinceStartup < until)
            {
                GifMedia.Pump();   // also run by the plugin on a client; harmless twice, and it is all a server has
                yield return null;
            }

            Check("the still became textures", still.State == GifAssetState.Ready && still.Current != null && still.Width > 0,
                still.State + (still.Error != null ? ": " + still.Error : string.Empty));
            Check("the animation became textures", anim.State == GifAssetState.Ready && anim.Animated && anim.Width > 0,
                anim.State + (anim.State == GifAssetState.Ready ? $", {anim.Width}x{anim.Height}, {anim.Frames.Length} frames" : anim.Error != null ? ": " + anim.Error : string.Empty));

            GifAsset refused = GifMedia.Request("https://evil.example/a.gif", true);
            Check("an address off the allowlist is refused", refused.State == GifAssetState.Failed);

            // ---- the send path ----------------------------------------------------------------------

            if (send)
            {
                Send();
                yield return new WaitForSeconds(0.5f);
            }

            say($"gifcheck: {_passed} passed, {_failed} failed.");
            _running = false;
        }

        // ---- settings ---------------------------------------------------------------------------------

        private static void Settings()
        {
            _say("gifcheck: settings");
            _say("  chat features    : " + ChatFeatures.Describe());
            _say("  server allows    : " + (GifSearch.AllowedByServer ? "yes" : "NO - Allow Shared GIFs is off"));
            _say("  content filter   : " + GifSearch.ContentFilter);
            _say("  API key          : " + (GifSearch.Configured ? (GifSearch.UsingBuiltInKey ? "the shared key built into the mod (" : "your own key (") + GifSearch.Key.Length + " characters)" : string.IsNullOrEmpty(GifSearch.Key) ? "not set" : "set, but not a usable key (check for stray characters)"));
            _say("  show shared GIFs : " + (Configuration.ConfigManager.gifShowShared == null || Configuration.ConfigManager.gifShowShared.Value));
            _say("  auto-show        : " + (Configuration.ConfigManager.gifAutoShow == null || Configuration.ConfigManager.gifAutoShow.Value));
            _say($"  cache            : {GifShareCache.Count} shared, {GifMedia.Count} loaded");
        }

        // ---- offline checks ---------------------------------------------------------------------------

        private static readonly string[] HostileAddresses =
        {
            "http://static.klipy.com/ii/a/b.gif",
            "https://static.klipy.com:8443/ii/a/b.gif",
            "https://user@static.klipy.com/ii/a/b.gif",
            "https://static.klipy.com/ii/a/b.gif?x=1",
            "https://static.klipy.com/ii/a/b.gif#frag",
            "https://static.klipy.com/ii/%2e%2e/b.gif",
            "https://static.klipy.com/ii/../b.gif",
            "https://static.klipy.com.evil.com/ii/a/b.gif",
            "https://evil.com/static.klipy.com/b.gif",
            "https://klipy.com/ii/a/b.gif",
            "https://api.klipy.com/ii/a/b.gif",
            "https://static.klipy.com./ii/a/b.gif",
            "https://static.klipy.com\\@evil.com/b.gif",
            "https://static.klipy.com@evil.com/b.gif",
            "//static.klipy.com/ii/a/b.gif",
            "file:///etc/passwd",
            "ftp://static.klipy.com/b.gif",
            "https://static.klipy.com",
            "https://staѕic.klipy.com/ii/a/b.gif",
            "https://[::1]/ii/a/b.gif",
            "https://127.0.0.1/ii/a/b.gif",
            "not a url",
            ""
        };

        private static void Guard()
        {
            _say("gifcheck: address allowlist (hostile input)");

            int leaked = 0;
            string firstLeak = null;

            foreach (string url in HostileAddresses)
            {
                if (GifUrlGuard.TryMedia(url, null, out _))
                {
                    leaked++;
                    if (firstLeak == null) firstLeak = url;
                }
            }

            Check($"{HostileAddresses.Length} hostile addresses all refused", leaked == 0, firstLeak != null ? "accepted: " + firstLeak : null);
            Check("KLIPY's own GIF address is accepted", GifUrlGuard.TryMedia(SampleGif, ".gif", out string clean) && clean == SampleGif);
            Check("a GIF address is refused when a still is wanted", !GifUrlGuard.TryMedia(SampleGif, ".jpg", out _));
            Check("a title cannot carry markup or the share sentinels",
                GifUrlGuard.Title("<b>x</b> y", 48) == "bx/b y");
            Check("an API key cannot break out of its path segment",
                !GifUrlGuard.IsKey("abc/def?ghi#jkl") && !GifUrlGuard.IsKey("abcdefgh ijkl") && GifUrlGuard.IsKey("AbCdEf12_-.~34"));
            Check("KLIPY's required search placeholder is exactly \"Search KLIPY\"", GifKlipy.SearchPlaceholder == "Search KLIPY");
        }

        private static void Payload()
        {
            _say("gifcheck: share payload round trip");

            long origin = 0xABCDEF;
            string id = GifShareProtocol.MakeId(origin, 77);

            Check("a GIF id is recognised, and an item id is not",
                GifShareProtocol.IsGifId(id) && !GifShareProtocol.IsGifId(origin.ToString("x") + "-4d"));

            ZPackage good = GifShareRpc.WritePayload(id, SampleGif, "hello-hi-662", "Hello there", 90, 90);
            GifShareEntry read = GifShareRpc.ReadPayload(origin, good);
            Check("a good payload reads back intact",
                read != null && read.Id == id && read.Url == SampleGif && read.Slug == "hello-hi-662" && read.Title == "Hello there" && read.SenderId == origin);

            Check("the same payload from a different sender is dropped",
                GifShareRpc.ReadPayload(origin + 1, GifShareRpc.WritePayload(id, SampleGif, "s", "t", 1, 1)) == null);

            Check("a payload naming any other address is dropped",
                GifShareRpc.ReadPayload(origin, GifShareRpc.WritePayload(id, "https://evil.example/a.gif", "s", "t", 1, 1)) == null);

            Check("a payload carrying an item-style id is dropped",
                GifShareRpc.ReadPayload(origin, GifShareRpc.WritePayload(origin.ToString("x") + "-4d", SampleGif, "s", "t", 1, 1)) == null);

            GifShareEntry hostileTitle = GifShareRpc.ReadPayload(origin, GifShareRpc.WritePayload(id, SampleGif, "bad slug!", "<size=200>BIG", 1, 1));
            Check("a hostile title and slug are cleaned, not trusted",
                hostileTitle != null && hostileTitle.Title == "size=200BIG" && hostileTitle.Slug == string.Empty);
        }

        private static void Resolution()
        {
            _say("gifcheck: chat link resolution");

            long origin = 0x5EED;
            string id = GifShareProtocol.MakeId(origin, 900001);
            GifShareCache.Add(new GifShareEntry { SenderId = origin, Id = id, Url = SampleGif, Slug = string.Empty, Title = "Check GIF" });

            try
            {
                string line = "sent a GIF " + ItemShareProtocol.Wrap(id);
                string resolved = ItemShareProtocol.ResolveLinks(line, origin);

                Check("a GIF line resolves to a link", resolved != line && resolved.IndexOf(GifShareProtocol.LinkIdPrefix + id, StringComparison.Ordinal) >= 0);
                Check("the link carries only the cached title", resolved.IndexOf("Check GIF", StringComparison.Ordinal) >= 0);

                string shown = ItemShareProtocol.ForChatLog(resolved);
                Check("the log gets real link markup", shown.IndexOf("<link=\"" + GifShareProtocol.LinkIdPrefix + id + "\">", StringComparison.Ordinal) >= 0
                                                       && shown.IndexOf('') < 0 && shown.IndexOf('') < 0);

                string world = ItemShareProtocol.ForWorldText(resolved);
                Check("floating text gets the title and no markup", world.IndexOf("Check GIF", StringComparison.Ordinal) >= 0 && world.IndexOf('<') < 0);

                Check("the same line from another sender does not resolve",
                    ItemShareProtocol.ResolveLinks(line, origin + 1).IndexOf(GifShareProtocol.LinkIdPrefix, StringComparison.Ordinal) < 0);

                Check("the hover reads the id back from the link",
                    GifShareProtocol.TryGetGifIdFromLinkId(GifShareProtocol.LinkIdPrefix + id, out string back) && back == id
                    && !GifShareProtocol.TryGetGifIdFromLinkId("VikingOS_item:" + id, out _));
            }
            finally
            {
                GifShareCache.Remove(id);
            }
        }

        // ---- network helpers --------------------------------------------------------------------------

        private sealed class Waiter
        {
            public bool Done;
        }

        // Unity waits on a started coroutine, which is what makes a step a proper nested wait; a bare
        // IEnumerator handed to `yield return` is not something every Unity version steps through.
        private static Coroutine Run(IEnumerator step) => Plugin.Instance.StartCoroutine(step);

        // Runs one GifHttp.Get and waits for it (or the step timeout), then hands the result to `verdict`.
        private static IEnumerator Fetch(string label, string url, long maxBytes, Action<byte[], string> verdict)
        {
            var waiter = new Waiter();
            byte[] got = null;
            string failure = null;

            GifHttp.Get(url, maxBytes, (bytes, error) =>
            {
                got = bytes;
                failure = error;
                waiter.Done = true;
            });

            float until = Time.realtimeSinceStartup + StepTimeoutSeconds;
            while (!waiter.Done && Time.realtimeSinceStartup < until) yield return null;

            if (!waiter.Done) failure = "no answer within " + StepTimeoutSeconds + " s";

            verdict(got, failure);
        }

        // With a key: a real trending request, parsed. Without one: a deliberately bad key, which KLIPY
        // answers with a 404 and a message - proof that the API is reachable and that TLS works, and that the
        // error path reads what the API says.
        private static IEnumerator ApiProbe()
        {
            var waiter = new Waiter();
            byte[] got = null;
            string failure = null;

            bool real = GifSearch.Configured;
            string key = real ? GifSearch.Key : "vikingos-gifcheck-key";
            string url = GifKlipy.TrendingUrl(key, 1, null, "us", GifSearch.ContentFilter);

            GifHttp.Get(url, 1500000, (bytes, error) =>
            {
                got = bytes;
                failure = error;
                waiter.Done = true;
            }, true);

            float until = Time.realtimeSinceStartup + StepTimeoutSeconds;
            while (!waiter.Done && Time.realtimeSinceStartup < until) yield return null;

            if (!waiter.Done)
            {
                Check("the KLIPY API answers", false, "no answer within " + StepTimeoutSeconds + " s");
                yield break;
            }

            if (real)
            {
                List<GifResult> results = null;
                string parseError = null;
                bool parsed = got != null && GifKlipy.TryParse(System.Text.Encoding.UTF8.GetString(got), out results, out _, out parseError);

                if (parsed)
                {
                    Check("the KLIPY API answered the real key with trending GIFs", results.Count > 0, results.Count + " results" + (results.Count > 0 ? ", first: " + results[0].Title : string.Empty));
                }
                else
                {
                    int newline = failure != null ? failure.IndexOf('\n') : -1;
                    string said = newline >= 0 ? GifKlipy.ReadErrorMessage(failure.Substring(newline + 1)) : null;
                    Check("the KLIPY API answered the real key with trending GIFs", false, (failure ?? parseError) + (said != null ? " - " + said : string.Empty));
                }
            }
            else
            {
                int newline = failure != null ? failure.IndexOf('\n') : -1;
                string said = newline >= 0 ? GifKlipy.ReadErrorMessage(failure.Substring(newline + 1)) : null;
                Check("the KLIPY API is reachable and says the test key is invalid", failure != null && failure.StartsWith("HTTP ", StringComparison.Ordinal) && said != null, said ?? failure);
            }
        }

        // ---- the real send ----------------------------------------------------------------------------

        private static void Send()
        {
            _say("gifcheck: sharing the example GIF with yourself");

            if (!SessionState.PlayerReady)
            {
                Check("in a world", false, SessionState.Describe());
                return;
            }

            var result = new GifResult
            {
                Slug = "hello-hi-662",
                Title = "Hello (gifcheck)",
                ThumbUrl = SampleStill,
                PreviewUrl = SampleGif,
                ShareUrl = SampleGif,
                ShareWidth = 90,
                ShareHeight = 90
            };

            bool sent = GifShareRpc.Send(result, Talker.Type.Normal, out string refusal);
            Check("the GIF was sent", sent, refusal);
            if (sent) _say("  look in the chat log for the link, hover it, and watch for the popup above the chat window.");
        }
    }
}
