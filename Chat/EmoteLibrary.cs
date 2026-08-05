using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using ServerSync;
using SharedNet;

namespace BarrkUI.ChatOverhaul
{
    // BarrkChat's emote store: which emotes exist, where their bytes are, and how both reach every client.
    //
    // All of the actual machinery is SharedNet.BlobLibrary (libs-Tools), generalised out of TortalPortal's
    // pin library for exactly this second consumer. This file is only the wiring: VikingOS's folders,
    // config, session lifecycle and console commands.
    //
    // THE MODEL, per the standing rule "CHAT IS THE SERVER'S. THE UI IS THE PLAYER'S":
    //
    //   - The SERVER admin drops PNGs and GIFs into config/VikingOS/emotes/. That folder is the entire
    //     admin interface - no manifest, no IDs, the filename is the emote name.
    //   - The server publishes the catalogue through the same ServerSync handshake as the chat rules, and
    //     clients pull the bytes down in the background, cached by content hash.
    //   - A player types :skol: in chat and EmoteRenderer draws it inline. Which emotes EXIST is the
    //     server's decision; everything about how they are displayed is the client's.
    //
    // A dedicated server runs everything here except rendering: it scans, publishes and serves bytes, and
    // never decodes an image (BlobLibrary validates headers arithmetically - see the notes there).
    internal static class EmoteLibrary
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Emotes");

        // Registered at type-init so it exists before ZNet.Awake wires ConfigSync's RPCs, the same
        // contract as every synced ConfigEntry in ConfigManager.
        // WIRE IDENTITY - both ends of a connection must agree on this key and on the rpcPrefix below, so
        // they were renamed at 0.6.0 together with the plugin GUID and never independently of it. A server
        // and client split across that version see no emotes at all (and, because the ConfigSync id moved
        // too, no shared chat rules either).
        private static readonly CustomSyncedValue<string> SyncedCatalogue =
            new CustomSyncedValue<string>(Configuration.ConfigManager.Sync, "vikingos_emotecatalogue", "");

        // Chat emotes are drawn at text height, so the ceilings are chat-sized, not wallpaper-sized. GIFs
        // get more bytes than the pins did because frames add up fast even at 64 pixels.
        public static readonly BlobLibrary Library = new BlobLibrary(
            name: "emote",
            rpcPrefix: "VikingOS_Emote",
            catalogue: SyncedCatalogue,
            packFolder: () => ModPaths.InConfigDir("emotes"),
            cacheDir: ModPaths.InConfigDir("emotecache"),
            // Generous by explicit decision - "we can make our own RPCs carry bigger gifs". The chunked
            // transfer moves ~2 MB/s in the background, so a 4 MB emote costs a couple of seconds once
            // per client per machine, ever (the cache is by content hash). Anything even bigger than
            // THIS gets shrunk server-side by the transcoder below rather than refused.
            limits: new BlobLibrary.Limits
            {
                MaxBytes = 4 * 1024 * 1024,
                MaxWidth = 512,
                MaxHeight = 256,
                MaxCount = 256,
                AcceptGif = true,
                OversizeRewriter = TranscodeOversizeGif
            },
            // Two gates, and they are different questions: the master switch asks whether this server runs
            // VikingOS chat at all, Share Emotes asks whether a chat-running server publishes its folder.
            sharingEnabled: () => ChatFeatures.Enabled
                                  && (Configuration.ConfigManager.shareEmotes == null
                                      || Configuration.ConfigManager.shareEmotes.Value),
            coroutineHost: () => Plugin.Instance,
            logInfo: s => Log.LogInfo(s),
            logWarning: s => Log.LogWarning(s),
            logError: s => Log.LogError(s));

        // The server's answer to an admin dropping in a full-size internet GIF: decode it, shrink it to
        // the transfer caps, re-encode it - all with our own pure-C# codec (SharedMedia), so it runs on a
        // HEADLESS dedicated server with no GPU and no Unity image pipeline involved. The admin's file is
        // never touched; the shrunk copy is served from the cache.
        //
        // PNGs are deliberately not rewritten: a PNG within 512x256 is practically never oversized in
        // bytes, and shrinking one here would need a PNG encoder for a case that does not occur.
        private static byte[] TranscodeOversizeGif(string path, byte[] bytes)
        {
            try
            {
                if (!SharedMedia.GifDecoder.TryDecode(bytes, out int w, out int h, out var frames)) return null;

                const int targetFrames = 16;

                // Shrink to the dimension caps first; if the bytes still do not fit, keep scaling down by
                // steps - each pass roughly halves the pixel count.
                float scale = UnityEngine.Mathf.Min(1f, UnityEngine.Mathf.Min(512f / w, 256f / h));

                for (int attempt = 0; attempt < 4; attempt++)
                {
                    int dw = UnityEngine.Mathf.Max(16, UnityEngine.Mathf.RoundToInt(w * scale));
                    int dh = UnityEngine.Mathf.Max(16, UnityEngine.Mathf.RoundToInt(h * scale));

                    int take = System.Math.Min(frames.Count, targetFrames);
                    float total = 0f;
                    foreach (var f in frames) total += UnityEngine.Mathf.Max(0.02f, f.DelaySeconds);

                    var resized = new System.Collections.Generic.List<SharedMedia.GifEncoder.Frame>(take);
                    for (int i = 0; i < take; i++)
                    {
                        // Evenly sampled so the loop keeps its whole arc rather than losing its ending.
                        var src = frames[(int)((long)i * frames.Count / take)];
                        resized.Add(new SharedMedia.GifEncoder.Frame
                        {
                            Pixels = SharedMedia.GifEncoder.Resize(src.Pixels, w, h, dw, dh),
                            DelaySeconds = total / take
                        });
                    }

                    byte[] encoded = SharedMedia.GifEncoder.Encode(dw, dh, resized);
                    if (encoded != null && encoded.Length <= 4 * 1024 * 1024) return encoded;

                    scale *= 0.7f;
                }

                return null;
            }
            catch (Exception ex)
            {
                Log.LogWarning($"transcoding '{System.IO.Path.GetFileName(path)}' failed (the file is skipped). Reason: {ex.Message}");
                return null;
            }
        }

        // The pack folder is created eagerly on the machine that would serve from it, so "drop files into
        // config/VikingOS/emotes" is an instruction about a folder that actually exists.
        public static void Init()
        {
            try
            {
                Directory.CreateDirectory(ModPaths.InConfigDir("emotes"));
            }
            catch (Exception ex)
            {
                Log.LogWarning($"could not create the emotes folder (non-fatal): {ex.Message}");
            }

            if (RunMode.HasUI)
            {
                Library.Changed += EmoteRenderer.OnLibraryChanged;
            }
        }

        // ---- session lifecycle ---------------------------------------------------------------------
        //
        // ZNet.Awake rather than Chat.Awake, unlike ItemShareRpc: a dedicated server has no Chat, and the
        // server is the half of this feature that must not be missing. ZNet.Awake constructs ZRoutedRpc
        // (decompile 66897) before our postfix runs, so registration always has somewhere to land.

        [HarmonyPatch]
        internal static class SessionPatch
        {
            [HarmonyPatch(typeof(ZNet), "Awake")]
            [HarmonyPostfix]
            private static void ZNet_Awake_Postfix()
            {
                try
                {
                    Library.OnSessionStart();
                    Diagnostics.Health("Emotes", true, "library registered for this session");
                }
                catch (Exception ex)
                {
                    Diagnostics.Health("Emotes", false,
                        $"the emote library could not start, emotes are plain text this session. Reason: {ex.Message}");
                    Log.LogError(ex.ToString());
                }
            }

            // Per-SERVER state has to die with the session, or one server's emotes leak into the next -
            // same reasoning as the library's own teardown notes.
            [HarmonyPatch(typeof(ZNet), "Shutdown")]
            [HarmonyPostfix]
            private static void ZNet_Shutdown_Postfix()
            {
                try
                {
                    Library.OnSessionEnd();
                }
                catch (Exception ex)
                {
                    Log.LogError(ex.ToString());
                }
            }

            // Console commands, registered once into Terminal's static dictionary - the same anchor and
            // the same one-shot guard as Diagnostics.RegisterConsoleCommand.
            private static bool _commandsRegistered;

            [HarmonyPatch(typeof(Terminal), "InitTerminal")]
            [HarmonyPostfix]
            private static void Terminal_InitTerminal_Postfix()
            {
                if (_commandsRegistered) return;
                _commandsRegistered = true;

                try
                {
                    new Terminal.ConsoleCommand("vikingos_emotereload",
                        "rescans the server's config/VikingOS/emotes folder and offers any new emotes to every player, without a restart. Admins only.",
                        args =>
                        {
                            Library.RequestReload(msg => args.Context?.AddString($"vikingos_emotereload: {msg}"));
                        },
                        isCheat: false, isNetwork: false, onlyServer: false);

                    new Terminal.ConsoleCommand("vikingos_emotes",
                        "lists this world's SERVER emotes and the total emoji count. Type :name: in chat; standard names (:joy:, :fire:) come from the embedded library.",
                        args =>
                        {
                            var entries = Library.Entries();
                            entries.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

                            args.Context?.AddString(RunMode.HasUI
                                ? $"vikingos_emotes: {EmoteRenderer.Count} emoji(s) ready in all - {entries.Count} of them this server's own:"
                                : $"vikingos_emotes: offering {entries.Count} server emote(s):");

                            foreach (BlobLibrary.Entry e in entries)
                            {
                                string ready = RunMode.HasUI && !EmoteRenderer.IsReady(e.Name) ? "   (downloading...)" : "";
                                args.Context?.AddString($"  :{e.Name.ToLowerInvariant()}:{(e.Kind == BlobLibrary.BlobKind.Gif ? " (animated)" : "")}{ready}");
                            }
                        },
                        isCheat: false, isNetwork: false, onlyServer: false);
                }
                catch (Exception ex)
                {
                    Log.LogError($"could not register the emote console commands (non-fatal). Reason: {ex}");
                }
            }
        }
    }
}
