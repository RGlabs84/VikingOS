using System;
using System.Collections.Generic;
using System.Threading;
using BepInEx.Logging;
using SharedMedia;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    internal enum GifAssetState
    {
        Loading,
        Ready,
        Failed
    }

    // A picture or an animation, as the screen wants it: textures, how long each frame stays up, and where
    // playback has got to. One type for everything the popup can show - a KLIPY GIF, a KLIPY still, or an
    // emote decoded for the hover zoom - so the drawing code has one thing to draw.
    internal sealed class GifAsset
    {
        public string Url;
        public GifAssetState State;
        public string Error;

        public Texture2D[] Frames;
        public float[] Delays;
        public int Width;
        public int Height;
        public long Bytes;

        // Printed under the picture ("via KLIPY"); null for something that is not a provider's content.
        public string Credit;

        public float LastUsed;

        private int _index;
        private float _clock;
        private int _advancedOnFrame = -1;

        public bool Animated => Frames != null && Frames.Length > 1;

        public Texture2D Current
        {
            get
            {
                if (Frames == null || Frames.Length == 0) return null;
                return Frames[Mathf.Clamp(_index, 0, Frames.Length - 1)];
            }
        }

        // Advances at most once per real frame: the popup is drawn from OnGUI, which runs for Layout and
        // Repaint alike, and counting both would play every animation at twice its speed.
        public void Advance()
        {
            if (!Animated || Time.frameCount == _advancedOnFrame) return;
            _advancedOnFrame = Time.frameCount;

            _clock += Time.unscaledDeltaTime;

            // A bounded loop: a long stall (alt-tab, a hitch) must not spin through hundreds of frames.
            for (int guard = 0; guard < Frames.Length && _clock >= Delays[_index]; guard++)
            {
                _clock -= Delays[_index];
                _index = (_index + 1) % Frames.Length;
            }

            if (_clock > 1f) _clock = 0f;
        }

        public void Restart()
        {
            _index = 0;
            _clock = 0f;
        }

        // Only for assets nobody else owns (the emote zoom's); GifMedia destroys the ones it caches.
        public void Destroy()
        {
            if (Frames != null)
            {
                foreach (Texture2D tex in Frames) if (tex != null) UnityEngine.Object.Destroy(tex);
            }

            Frames = null;
            Delays = null;
            State = GifAssetState.Failed;
        }
    }

    // Loads KLIPY pictures into memory, one request at a time per URL, and keeps only what is in use.
    //
    // NOTHING TOUCHES DISK. KLIPY's terms are that media is loaded directly and not stored, mirrored or
    // retained - so a download becomes textures, and the textures are dropped again once nothing has asked
    // for them for a while (Evict). A GIF scrolled back to in the chat log simply loads again.
    //
    // WHERE THE WORK HAPPENS. The download is UnityWebRequest on the main thread (it is just waiting). The
    // GIF decode is the one genuinely heavy step - LZW over every frame - so it runs on the thread pool,
    // and what comes back is raw pixels. Turning pixels into Texture2D objects is main-thread-only, and a
    // 60-frame animation is 60 of them, so that step is sliced across frames (TexturesPerPump) instead of
    // landing as one hitch.
    internal static class GifMedia
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Gif");

        private const long MaxAnimationBytes = 2000000;
        private const long MaxStillBytes = 250000;

        // Decoded memory across everything cached. 64 MB is a few dozen chat-sized animations.
        private const long BudgetBytes = 64L * 1024 * 1024;

        private const int MaxParallel = 6;
        private const int MaxParallelAnimations = 2;
        private const int TexturesPerPump = 6;

        private const float IdleSeconds = 90f;        // a ready asset nobody has asked for in this long is dropped
        private const float MinIdleToEvict = 3f;      // ...but budget pressure never evicts one used this recently
        private const float FailedRetrySeconds = 15f; // a failed load may be asked for again after this

        private static readonly Dictionary<string, GifAsset> _assets = new Dictionary<string, GifAsset>();
        private static readonly Queue<GifAsset> _queue = new Queue<GifAsset>();
        private static int _downloading;
        private static int _downloadingAnimations;

        private sealed class Decoded
        {
            public GifAsset Asset;
            public int Width;
            public int Height;
            public List<GifDecoder.Frame> Frames;
        }

        private sealed class Building
        {
            public GifAsset Asset;
            public Decoded Source;
            public Texture2D[] Textures;
            public int Next;
        }

        private static readonly object _lock = new object();
        private static readonly Queue<Decoded> _decoded = new Queue<Decoded>();
        private static readonly List<Building> _building = new List<Building>();

        public static int Count => _assets.Count;

        // Never null. The asset starts Loading and becomes Ready or Failed; asking again for the same URL
        // returns the same object, so a caller can simply ask every frame it wants to draw it.
        public static GifAsset Request(string url, bool animation)
        {
            // The common case first and cheaply: the grid and the popups ask for the same few addresses on
            // every draw pass, and those addresses came out of the parser already in their validated form,
            // so they are the cache's own keys. Parsing a URL per tile per pass would be most of a frame.
            if (url != null && _assets.TryGetValue(url, out GifAsset known))
            {
                known.LastUsed = Time.unscaledTime;
                return known;
            }

            // A new address (or a spelling of one): validated, then keyed by the validated form (host
            // lower-cased, nothing else), so two spellings of one address are one asset and every key is
            // something that passed the guard.
            if (!GifUrlGuard.TryMedia(url, animation ? ".gif" : ".jpg", out string clean)) return Rejected;

            if (_assets.TryGetValue(clean, out GifAsset existing))
            {
                existing.LastUsed = Time.unscaledTime;
                return existing;
            }

            var asset = new GifAsset { Url = clean, State = GifAssetState.Loading, Credit = GifKlipy.Credit, LastUsed = Time.unscaledTime };
            _assets[clean] = asset;
            _animation[asset] = animation;
            _queue.Enqueue(asset);
            return asset;
        }

        // What a refused address gets back: one shared, already-failed asset, so asking every frame costs
        // nothing and nothing is kept per attempt.
        private static readonly GifAsset Rejected = new GifAsset { State = GifAssetState.Failed, Error = "address not allowed" };

        // Whether each in-flight asset is an animation (true) or a still (false). Dropped once it settles.
        private static readonly Dictionary<GifAsset, bool> _animation = new Dictionary<GifAsset, bool>();

        private static void Fail(GifAsset asset, string error)
        {
            asset.State = GifAssetState.Failed;
            asset.Error = error;
            asset.LastUsed = Time.unscaledTime;
            _animation.Remove(asset);
            Diagnostics.Trace(() => $"gif: {asset.Url} failed ({error}).");
        }

        // Called every frame from Plugin.Update.
        public static void Pump()
        {
            if (_assets.Count == 0 && _queue.Count == 0) return;

            try
            {
                StartDownloads();
                DrainDecoded();
                BuildTextures();
                Evict();
            }
            catch (Exception ex)
            {
                Log.LogError($"gif media pump failed (non-fatal). Reason: {ex}");
            }
        }

        // ---- downloads ------------------------------------------------------------------------------

        private static void StartDownloads()
        {
            int guard = _queue.Count;

            while (guard-- > 0 && _queue.Count > 0 && _downloading < MaxParallel)
            {
                GifAsset asset = _queue.Dequeue();
                if (asset.State != GifAssetState.Loading || !_assets.TryGetValue(asset.Url, out GifAsset tracked) || tracked != asset) continue;

                bool animation = _animation.TryGetValue(asset, out bool kind) && kind;

                if (animation && _downloadingAnimations >= MaxParallelAnimations)
                {
                    _queue.Enqueue(asset);   // wait for an animation slot; stills behind it may go ahead
                    continue;
                }

                _downloading++;
                if (animation) _downloadingAnimations++;

                GifAsset captured = asset;
                GifHttp.Get(asset.Url, animation ? MaxAnimationBytes : MaxStillBytes, (bytes, error) =>
                {
                    _downloading--;
                    if (animation) _downloadingAnimations--;
                    OnDownloaded(captured, animation, bytes, error);
                });
            }
        }

        private static void OnDownloaded(GifAsset asset, bool animation, byte[] bytes, string error)
        {
            // Cleared or evicted while it was in flight: nobody is waiting for this any more.
            if (!_assets.TryGetValue(asset.Url, out GifAsset tracked) || tracked != asset || asset.State != GifAssetState.Loading) return;

            if (error != null || bytes == null)
            {
                Fail(asset, error ?? "no data");
                return;
            }

            if (!animation)
            {
                LoadStill(asset, bytes);
                return;
            }

            // The decode is the expensive step; it never touches a Unity object, so it can leave the main
            // thread. Exactly one result is queued back, success or not.
            ThreadPool.QueueUserWorkItem(_ => DecodeWorker(asset, bytes));
        }

        private static void LoadStill(GifAsset asset, byte[] bytes)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };

            if (!EmoteRenderer.LoadImage(tex, bytes))
            {
                UnityEngine.Object.Destroy(tex);
                Fail(asset, "not a picture we can read");
                return;
            }

            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            asset.Frames = new[] { tex };
            asset.Delays = new[] { 1f };
            asset.Width = tex.width;
            asset.Height = tex.height;
            asset.Bytes = (long)tex.width * tex.height * 4;
            asset.State = GifAssetState.Ready;
            _animation.Remove(asset);
        }

        // ---- decoding (thread pool) -----------------------------------------------------------------

        private static void DecodeWorker(GifAsset asset, byte[] bytes)
        {
            var result = new Decoded { Asset = asset };

            try
            {
                if (GifDecoder.TryDecode(bytes, out int w, out int h, out List<GifDecoder.Frame> frames) && frames != null && frames.Count > 0)
                {
                    // Decoder rows run top-down; textures want bottom-up. Done here, off the main thread,
                    // so building the texture later is a straight copy.
                    foreach (GifDecoder.Frame frame in frames) EmoteRenderer.FlipRows(frame.Pixels, w, h);

                    result.Width = w;
                    result.Height = h;
                    result.Frames = frames;
                }
            }
            catch (Exception)
            {
                result.Frames = null;
            }

            lock (_lock) _decoded.Enqueue(result);
        }

        private static void DrainDecoded()
        {
            while (true)
            {
                Decoded decoded;
                lock (_lock)
                {
                    if (_decoded.Count == 0) return;
                    decoded = _decoded.Dequeue();
                }

                GifAsset asset = decoded.Asset;
                if (!_assets.TryGetValue(asset.Url, out GifAsset tracked) || tracked != asset || asset.State != GifAssetState.Loading) continue;

                if (decoded.Frames == null)
                {
                    Fail(asset, "not a GIF we can read");
                    continue;
                }

                _building.Add(new Building { Asset = asset, Source = decoded, Textures = new Texture2D[decoded.Frames.Count] });
            }
        }

        // ---- textures (main thread, sliced) ---------------------------------------------------------

        private static void BuildTextures()
        {
            int budget = TexturesPerPump;

            for (int b = 0; b < _building.Count && budget > 0; b++)
            {
                Building job = _building[b];

                if (!_assets.TryGetValue(job.Asset.Url, out GifAsset tracked) || tracked != job.Asset)
                {
                    DestroyAll(job.Textures);
                    _building.RemoveAt(b--);
                    continue;
                }

                Decoded src = job.Source;

                while (job.Next < src.Frames.Count && budget-- > 0)
                {
                    var tex = new Texture2D(src.Width, src.Height, TextureFormat.RGBA32, false)
                    {
                        hideFlags = HideFlags.HideAndDontSave,
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    tex.SetPixels32(src.Frames[job.Next].Pixels);
                    tex.Apply(false, true);   // never read back, so the CPU copy is released

                    job.Textures[job.Next++] = tex;
                }

                if (job.Next < src.Frames.Count) continue;

                var delays = new float[src.Frames.Count];
                for (int i = 0; i < delays.Length; i++) delays[i] = Mathf.Max(0.02f, src.Frames[i].DelaySeconds);

                job.Asset.Frames = job.Textures;
                job.Asset.Delays = delays;
                job.Asset.Width = src.Width;
                job.Asset.Height = src.Height;
                job.Asset.Bytes = (long)src.Width * src.Height * 4 * src.Frames.Count;
                job.Asset.State = GifAssetState.Ready;
                _animation.Remove(job.Asset);

                Diagnostics.Trace(() => $"gif: {job.Asset.Url} ready, {src.Width}x{src.Height}, {src.Frames.Count} frame(s), {job.Asset.Bytes / 1024} KB.");

                _building.RemoveAt(b--);
            }
        }

        // ---- eviction -------------------------------------------------------------------------------

        private static float _nextEvict;

        private static void Evict()
        {
            float now = Time.unscaledTime;
            if (now < _nextEvict) return;
            _nextEvict = now + 1f;

            long total = 0;
            List<GifAsset> drop = null;

            foreach (GifAsset asset in _assets.Values)
            {
                if (asset.State == GifAssetState.Ready) total += asset.Bytes;

                bool stale = asset.State == GifAssetState.Ready && now - asset.LastUsed > IdleSeconds;
                bool retry = asset.State == GifAssetState.Failed && now - asset.LastUsed > FailedRetrySeconds;

                if (stale || retry) (drop ?? (drop = new List<GifAsset>())).Add(asset);
            }

            if (total > BudgetBytes)
            {
                var ready = new List<GifAsset>();
                foreach (GifAsset asset in _assets.Values)
                {
                    if (asset.State == GifAssetState.Ready && now - asset.LastUsed > MinIdleToEvict) ready.Add(asset);
                }

                ready.Sort((a, b) => a.LastUsed.CompareTo(b.LastUsed));

                foreach (GifAsset asset in ready)
                {
                    if (total <= BudgetBytes) break;
                    total -= asset.Bytes;
                    (drop ?? (drop = new List<GifAsset>())).Add(asset);
                }
            }

            if (drop == null) return;

            foreach (GifAsset asset in drop) Remove(asset);
        }

        private static void Remove(GifAsset asset)
        {
            if (asset.Url != null) _assets.Remove(asset.Url);
            _animation.Remove(asset);
            asset.Destroy();
        }

        private static void DestroyAll(Texture2D[] textures)
        {
            if (textures == null) return;
            foreach (Texture2D tex in textures) if (tex != null) UnityEngine.Object.Destroy(tex);
        }

        // Leaving a world (SessionState.Reset): nothing here belongs to the next one.
        public static void Clear()
        {
            foreach (GifAsset asset in new List<GifAsset>(_assets.Values)) Remove(asset);

            foreach (Building job in _building) DestroyAll(job.Textures);
            _building.Clear();
            _queue.Clear();
            _animation.Clear();

            lock (_lock) _decoded.Clear();
        }
    }
}
