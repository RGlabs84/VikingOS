using System;
using System.Collections;
using System.Globalization;
using System.Text;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Networking;

namespace BarrkUI.ChatOverhaul
{
    // The mod's only outbound HTTP, and the reason it is narrow: every call is a GET or a POST to a KLIPY
    // host, started by something the player did (typing in the GIF search, hovering a GIF in chat), from
    // the player's own client - which is what KLIPY's integration requirements ask for.
    //
    // Callers hand in URLs that GifUrlGuard / GifKlipy have already built or validated. This class adds
    // the limits that do not depend on what the URL is: a hard ceiling on bytes (checked against the
    // Content-Length header as soon as it is known AND against what has actually arrived, because a header
    // can lie or be absent), a timeout, no redirects, and a single completion callback that cannot throw
    // into the player loop.
    //
    // Coroutines on the plugin object rather than threads: UnityWebRequest is main-thread API, and the
    // work here is waiting, not computing.
    internal static class GifHttp
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Gif");

        public const int TimeoutSeconds = 12;

        private static int _active;
        public static int Active => _active;

        // `done` is called exactly once, on the main thread: (bytes, null) on success, (null, reason) on any
        // failure. The reason starts with "HTTP <code>" when the server answered, and is otherwise the
        // engine's own text. With `errorBody` set, the first line is followed by "\n" and the start of the
        // response body: the API explains its refusals there (a bad key is a 404 with a JSON message), and
        // the picture CDN's error pages are not worth carrying.
        public static void Get(string url, long maxBytes, Action<byte[], string> done, bool errorBody = false)
        {
            if (done == null) return;

            if (Plugin.Instance == null || string.IsNullOrEmpty(url))
            {
                done(null, "not ready");
                return;
            }

            Plugin.Instance.StartCoroutine(Run(url, null, maxBytes, done, errorBody));
        }

        // Fire-and-forget analytics ping (KLIPY's share trigger). A failure here costs nothing, so the
        // caller gets no callback at all; it is logged under Debug Logging only.
        public static void Post(string url, string json)
        {
            if (Plugin.Instance == null || string.IsNullOrEmpty(url)) return;

            Plugin.Instance.StartCoroutine(Run(url, json ?? "{}", 4096, (bytes, error) =>
            {
                if (error != null) Diagnostics.Trace(() => $"gif: ping failed ({error}).");
            }, false));
        }

        private static IEnumerator Run(string url, string postJson, long maxBytes, Action<byte[], string> done, bool errorBody)
        {
            _active++;

            byte[] data = null;
            string error = null;

            try
            {
                using (UnityWebRequest request = postJson == null
                    ? UnityWebRequest.Get(url)
                    : new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
                {
                    if (postJson != null)
                    {
                        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(postJson))
                        {
                            contentType = "application/json"
                        };
                        request.downloadHandler = new DownloadHandlerBuffer();
                    }

                    request.timeout = TimeoutSeconds;
                    request.redirectLimit = 0;
                    request.SetRequestHeader("User-Agent", "VikingOS/" + Plugin.PluginVersion);

                    UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                    bool tooBig = false;

                    while (!operation.isDone)
                    {
                        if (!tooBig)
                        {
                            tooBig = request.downloadedBytes > (ulong)maxBytes || DeclaredTooBig(request, maxBytes);
                            if (tooBig) request.Abort();
                        }

                        yield return null;
                    }

                    if (tooBig)
                    {
                        error = TooBig(maxBytes);
                    }
                    else if (request.result != UnityWebRequest.Result.Success)
                    {
                        // Code first, because the status is what tells a bad key (401/403) from a rate limit
                        // (429) from a server fault; the engine's own text follows for the log.
                        error = request.responseCode > 0
                            ? "HTTP " + request.responseCode.ToString(CultureInfo.InvariantCulture)
                            : (request.error ?? "network error");

                        if (errorBody && request.responseCode > 0) error += BodyOf(request);
                    }
                    else
                    {
                        data = request.downloadHandler != null ? request.downloadHandler.data : null;

                        // The polling above only sees a download that is still running. One that finished
                        // before the first poll - a small file on a fast link, or a cached CDN hit - never gets
                        // checked in the loop at all, so the size is judged here as well, on what arrived.
                        if (data == null) error = "empty response";
                        else if (data.LongLength > maxBytes) { error = TooBig(maxBytes); data = null; }
                    }
                }
            }
            finally
            {
                _active--;
            }

            try
            {
                done(error == null ? data : null, error);
            }
            catch (Exception ex)
            {
                Log.LogError($"gif: a completion handler threw (non-fatal). Reason: {ex}");
            }
        }

        private static string TooBig(long maxBytes)
        {
            return "larger than the " + (maxBytes / 1024).ToString(CultureInfo.InvariantCulture) + " KB limit";
        }

        // "\n" and the first part of the body, or nothing. Never throws: this is already the failure path.
        private static string BodyOf(UnityWebRequest request)
        {
            try
            {
                string text = request.downloadHandler != null ? request.downloadHandler.text : null;
                if (string.IsNullOrEmpty(text)) return string.Empty;

                return "\n" + (text.Length > 1000 ? text.Substring(0, 1000) : text);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static bool DeclaredTooBig(UnityWebRequest request, long maxBytes)
        {
            string header = request.GetResponseHeader("Content-Length");
            return !string.IsNullOrEmpty(header)
                   && long.TryParse(header, NumberStyles.None, CultureInfo.InvariantCulture, out long length)
                   && length > maxBytes;
        }
    }
}
