using System;
using System.IO;
using BepInEx.Logging;

namespace BarrkUI
{
    // ONE place that knows what this mod is called on disk, and the one-way migration off the old name.
    //
    // Everything the player can see or type is VikingOS: the DLL, the config file, the config folder, the
    // console commands. BarrkUI and BarrkChat survive as the names of the two internal pieces (the layout
    // engine and the chat side) - which is why the C# namespaces and the embedded-resource prefixes still
    // say BarrkUI, and must keep saying it. See the RootNamespace note in BarrkUI.csproj.
    //
    // Every consumer of the config folder goes through ConfigDir rather than composing its own path, so
    // the folder name exists exactly once in the codebase. Before this refactor the string "BarrkUI" was
    // spelled out in five separate files, which is precisely how a rename goes half-done.
    internal static class ModPaths
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Paths");

        public const string FolderName = "VikingOS";

        // BepInEx/config/VikingOS - layout.json, emotes/, emotecache/, emojipacks/, ui dumps.
        public static string ConfigDir => Path.Combine(BepInEx.Paths.ConfigPath, FolderName);

        public static string InConfigDir(string leaf) => Path.Combine(ConfigDir, leaf);

        // ---- migration off the old name ----------------------------------------------------------------
        //
        // The mod shipped internally as BarrkUI up to 0.5.2 and was renamed to VikingOS in 0.6.0. Nothing
        // was ever published under the old name, so this exists for exactly one population: the machines
        // that ran the pre-release test builds - the tester's client and the dedicated MP testbed - where
        // a tuned layout.json and the server's emotes/ folder represent real work that must not be
        // silently orphaned by a rename.
        //
        // Deliberately a MOVE, not a copy: two live config files for one mod is a worse failure than
        // either one alone, because edits would land in whichever the build happened to read. And
        // deliberately one-way and non-destructive - if a VikingOS-named file already exists it wins and
        // the legacy one is left untouched for the player to reconcile, rather than being overwritten.
        //
        // Safe to delete this whole section once no machine anywhere still has a BarrkUI-named config.
        private const string LegacyFolderName = "BarrkUI";
        private const string LegacyConfigFile = "wubarrk.BarrkUI.cfg";
        private const string CurrentConfigFile = "wubarrk.VikingOS.cfg";

        // True when the .cfg was moved, which means BepInEx's already-constructed ConfigFile is pointing
        // at a file whose contents changed underneath it and must be reloaded before anything binds.
        public static bool MigrateLegacyNames()
        {
            bool cfgMoved = false;

            try
            {
                cfgMoved = MoveFile(
                    Path.Combine(BepInEx.Paths.ConfigPath, LegacyConfigFile),
                    Path.Combine(BepInEx.Paths.ConfigPath, CurrentConfigFile));

                MoveDirectory(
                    Path.Combine(BepInEx.Paths.ConfigPath, LegacyFolderName),
                    ConfigDir);
            }
            catch (Exception ex)
            {
                // Never fatal. A failed migration means the mod starts on defaults, which is recoverable;
                // throwing here would cost the player the entire mod over a file rename.
                Log.LogWarning($"could not migrate the old BarrkUI-named configuration (non-fatal, VikingOS starts on its defaults " +
                               $"and your old files are untouched). Reason: {ex.Message}");
            }

            return cfgMoved;
        }

        private static bool MoveFile(string from, string to)
        {
            if (!File.Exists(from) || File.Exists(to)) return false;

            File.Move(from, to);
            Log.LogInfo($"migrated configuration: {Path.GetFileName(from)} -> {Path.GetFileName(to)}");
            return true;
        }

        // Moved whole when the destination does not exist; merged entry by entry when it does, so a
        // half-migrated machine (new folder created by a previous launch, old folder still holding the
        // emotes) still ends up with everything in one place.
        private static void MoveDirectory(string from, string to)
        {
            if (!Directory.Exists(from)) return;

            if (!Directory.Exists(to))
            {
                Directory.Move(from, to);
                Log.LogInfo($"migrated configuration folder: {LegacyFolderName}/ -> {FolderName}/");
                return;
            }

            int moved = 0;

            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(from.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string destination = Path.Combine(to, relative);

                if (File.Exists(destination)) continue;   // the VikingOS-named copy wins

                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Move(file, destination);
                moved++;
            }

            if (moved > 0)
            {
                Log.LogInfo($"migrated {moved} file(s) from {LegacyFolderName}/ into {FolderName}/. " +
                            $"The old folder is left in place - delete it once you are happy.");
            }
        }
    }
}
