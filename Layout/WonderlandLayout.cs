using System;
using System.IO;
using BarrkUI.Configuration;

namespace BarrkUI.Layout
{
    // The shipped "Wonderland" layout: a complete screen arranged in game, embedded in the DLL, and
    // offered - never imposed - through the main-menu prompt (UI.WonderlandPrompt).
    //
    // ⚠️ DELIBERATELY NOT presets/Default.json. LayoutDefaults applies a preset named Default on its own
    // authority whenever a profile's generation is behind - and every profile upgrading from pre-0.9.4 IS
    // behind, so shipping a Default.json would rearrange screens whose owners were never asked. Wonderland
    // is an ordinary named preset instead: it applies when somebody chooses it, from the prompt or from
    // the preset row, and at no other time. The player's own "save a preset named Default" mechanism is
    // untouched.
    //
    // EMBEDDED rather than shipped loose because a package folder cannot be trusted to reach config/
    // through every mod manager, while the DLL always arrives whole - the same decision the emoji library
    // made. The logical name rides RootNamespace (the 0.6.0 coupling), so it is spelled once, here.
    internal static class WonderlandLayout
    {
        public const string PresetName = "Wonderland";

        private const string ResourceName = "BarrkUI.Presets.Wonderland.json";

        // Bumped when a NEW arrangement ships, so the refreshed file reaches players who took the old one
        // - and so a player who deliberately overwrote their copy keeps theirs until a new one genuinely
        // ships. The prompt re-asks on a new revision for the same reason. Same idea as
        // LayoutDefaults.CurrentGeneration.
        public const int CurrentRevision = 1;

        private static bool? _available;

        // Whether this build actually carries the layout. The whole feature - prompt included - stands
        // down when it does not, which is what lets the mechanism ship BEFORE the layout file exists:
        // dropping Presets/Wonderland.json into the project and rebuilding is the entire launch.
        public static bool Available
        {
            get
            {
                if (_available == null)
                {
                    try
                    {
                        using (Stream s = typeof(WonderlandLayout).Assembly.GetManifestResourceStream(ResourceName))
                        {
                            _available = s != null;
                        }
                    }
                    catch
                    {
                        _available = false;
                    }
                }

                return _available.Value;
            }
        }

        // Writes presets/Wonderland.json when this build carries a newer revision than the profile has
        // seen, so the F10 preset row lists it - including for a player who answered "keep mine" and
        // changes their mind next month. Deleting the file stays deleted (this only re-runs when a newer
        // revision ships); the bookkeeping entry's description says how to get it back.
        public static void EnsureExtracted()
        {
            try
            {
                if (!Available) return;
                if (ConfigManager.wonderlandExtracted == null) return;
                if (ConfigManager.wonderlandExtracted.Value >= CurrentRevision) return;

                using (Stream s = typeof(WonderlandLayout).Assembly.GetManifestResourceStream(ResourceName))
                {
                    if (s == null) return;

                    Directory.CreateDirectory(LayoutPresets.Folder);
                    using (FileStream file = File.Create(Path.Combine(LayoutPresets.Folder, PresetName + ".json")))
                    {
                        s.CopyTo(file);
                    }
                }

                ConfigManager.wonderlandExtracted.Value = CurrentRevision;
                LayoutPresets.Refresh();
                Diagnostics.Trace(() => $"wonderland: revision {CurrentRevision} extracted into presets/");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"could not extract the Wonderland preset (non-fatal, the prompt and preset row simply go without it). Reason: {ex.Message}");
            }
        }
    }
}
