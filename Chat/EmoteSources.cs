using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using SharedNet;

namespace BarrkUI.ChatOverhaul
{
    // Where emotes COME FROM, merged into one list for the renderer. Three tiers, later tiers winning
    // name conflicts:
    //
    //   1. EMBEDDED - the vast library, baked into VikingOS.dll itself: the full Twemoji static set with
    //      gemoji shortcodes (:joy:, :fire:, :sob: - the names every Discord and Slack user already
    //      knows) plus a curated set of Google's Noto animated emoji, transcoded down to emote size at
    //      build time by our own GIF codec. Embedded rather than loose files by explicit decision: every
    //      client has the whole library the moment the mod is installed, nothing to download, nothing to
    //      sync, nothing for a mod manager to lose.
    //
    //   2. LOCAL PACKS - config/VikingOS/emojipacks/ on this machine, for players adding their own.
    //
    //   3. SERVER - the per-world custom emotes BlobLibrary syncs from the server's emotes folder. The
    //      server's :skol: beats an embedded :skol:, because the server's set is this world's identity.
    //
    // An animated embedded emoji deliberately REPLACES its static twin under the same name - typing
    // :joy: should get the animated one, exactly as a modern phone keyboard would.
    internal sealed class EmoteSource
    {
        public string Name;
        public bool Gif;
        public int Priority;                 // higher wins name conflicts
        public Func<byte[]> Load;            // deferred - thousands of embedded entries must not load eagerly
    }

    internal static class EmoteSources
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Emotes");

        // THESE STAY "BarrkUI." AND ARE NOT A LEFTOVER FROM THE 0.6.0 RENAME.
        //
        // An EmbeddedResource's logical name is $(RootNamespace).$(RelativePath), and RootNamespace is
        // still BarrkUI (deliberately - see the csproj header). So the ~3,800 baked-in emoji really are
        // called "BarrkUI.EmojiAssets.*" inside VikingOS.dll, and this is the name they answer to.
        //
        // Renaming RootNamespace without changing these in the same commit would not fail the build or
        // throw - GetManifestResourceStream would simply return null for every lookup and the emoji
        // library would come up silently empty. The guard in AddEmbedded turns that into a loud health
        // warning naming this exact cause, because a silent empty library is the failure mode this
        // codebase's whole Diagnostics.Health contract exists to prevent.
        private const string TwemojiPrefix = "BarrkUI.EmojiAssets.twemoji.";
        private const string AnimPrefix = "BarrkUI.EmojiAssets.anim.";
        private const string MapResource = "BarrkUI.EmojiAssets.emojimap.txt";

        public static List<EmoteSource> Gather()
        {
            var byName = new Dictionary<string, EmoteSource>(StringComparer.OrdinalIgnoreCase);

            if (Configuration.ConfigManager.embeddedEmoji == null || Configuration.ConfigManager.embeddedEmoji.Value)
            {
                AddEmbedded(byName);
            }

            AddLocalPacks(byName);
            AddServer(byName);

            return new List<EmoteSource>(byName.Values);
        }

        private static void Add(Dictionary<string, EmoteSource> byName, EmoteSource source)
        {
            if (!byName.TryGetValue(source.Name, out EmoteSource existing) || existing.Priority < source.Priority)
            {
                byName[source.Name] = source;
            }
        }

        // ---- tier 1: embedded ----------------------------------------------------------------------

        private static void AddEmbedded(Dictionary<string, EmoteSource> byName)
        {
            try
            {
                Assembly assembly = typeof(EmoteSources).Assembly;

                // The static set is aliased through the map (many aliases can share one image); the
                // animated set is named directly by its files.
                Dictionary<string, string> map = ReadMap(assembly);

                var resources = new HashSet<string>(assembly.GetManifestResourceNames(), StringComparer.Ordinal);

                // See the constants above: a RootNamespace change renames every embedded resource and
                // would otherwise leave this loop matching nothing, in silence.
                if (!resources.Contains(MapResource))
                {
                    Diagnostics.Health("Embedded emoji", false,
                        $"no embedded resource is named '{MapResource}', so the built-in emoji library is empty. " +
                        "The resource names come from RootNamespace in the .csproj (still 'BarrkUI' by design) - " +
                        "if that was changed, EmoteSources' prefix constants must change with it.");
                    return;
                }

                foreach (KeyValuePair<string, string> pair in map)
                {
                    string resource = TwemojiPrefix + pair.Value + ".png";
                    if (!resources.Contains(resource)) continue;

                    Add(byName, new EmoteSource
                    {
                        Name = pair.Key,
                        Gif = false,
                        Priority = 0,
                        Load = () => ReadResource(assembly, resource)
                    });
                }

                foreach (string resource in resources)
                {
                    if (!resource.StartsWith(AnimPrefix, StringComparison.Ordinal)) continue;
                    if (!resource.EndsWith(".gif", StringComparison.Ordinal)) continue;

                    string name = resource.Substring(AnimPrefix.Length, resource.Length - AnimPrefix.Length - 4);
                    string captured = resource;

                    Add(byName, new EmoteSource
                    {
                        Name = name,
                        Gif = true,
                        Priority = 1,       // the animated :joy: replaces the static :joy:
                        Load = () => ReadResource(assembly, captured)
                    });
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"reading the embedded emoji library failed (non-fatal, embedded emojis unavailable). Reason: {ex}");
            }
        }

        private static Dictionary<string, string> ReadMap(Assembly assembly)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            using (Stream stream = assembly.GetManifestResourceStream(MapResource))
            {
                if (stream == null) return map;

                using (var reader = new StreamReader(stream))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        int space = line.IndexOf(' ');
                        if (space <= 0 || space >= line.Length - 1) continue;
                        map[line.Substring(0, space)] = line.Substring(space + 1);
                    }
                }
            }

            return map;
        }

        private static byte[] ReadResource(Assembly assembly, string name)
        {
            using (Stream stream = assembly.GetManifestResourceStream(name))
            {
                if (stream == null) return null;

                var bytes = new byte[stream.Length];
                int at = 0;
                while (at < bytes.Length)
                {
                    int read = stream.Read(bytes, at, bytes.Length - at);
                    if (read <= 0) break;
                    at += read;
                }
                return at == bytes.Length ? bytes : null;
            }
        }

        // ---- tier 2: local packs -------------------------------------------------------------------

        private static void AddLocalPacks(Dictionary<string, EmoteSource> byName)
        {
            try
            {
                string dir = ModPaths.InConfigDir("emojipacks");
                if (!Directory.Exists(dir)) return;

                foreach (string file in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".png" && ext != ".gif") continue;

                    string captured = file;
                    Add(byName, new EmoteSource
                    {
                        Name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant(),
                        Gif = ext == ".gif",
                        Priority = 2,
                        Load = () =>
                        {
                            try { return File.ReadAllBytes(captured); }
                            catch { return null; }
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"scanning emojipacks failed (non-fatal, local packs unavailable). Reason: {ex}");
            }
        }

        // ---- tier 3: the server --------------------------------------------------------------------

        private static void AddServer(Dictionary<string, EmoteSource> byName)
        {
            foreach (BlobLibrary.Entry entry in EmoteLibrary.Library.Entries())
            {
                BlobLibrary.Entry captured = entry;
                Add(byName, new EmoteSource
                {
                    Name = entry.Name,
                    Gif = entry.Kind == BlobLibrary.BlobKind.Gif,
                    Priority = 3,
                    Load = () => EmoteLibrary.Library.TryReadBytes(captured)
                });
            }
        }
    }
}
