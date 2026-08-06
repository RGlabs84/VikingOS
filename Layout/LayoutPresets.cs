using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using Newtonsoft.Json;

namespace BarrkUI.Layout
{
    // Named, saved screens: config/VikingOS/presets/<name>.json.
    //
    // WHY THIS IS BARELY ANY CODE, AND WHY THAT IS THE POINT. LayoutStore was built flat, small and
    // hand-editable on the stated grounds that "a layout file is something a player might reasonably
    // hand-edit or paste to someone else". A preset is that file under another name. Nothing here invents a
    // second representation of a layout; it embeds LayoutStore.Adjustment verbatim, so a preset file IS a
    // valid layout.json plus one extra block, and layout.json can be dropped into presets/ and loaded.
    //
    // WHAT THE EXTRA BLOCK IS FOR. layout.json describes every VANILLA element the engine moves. It cannot
    // describe VikingOS's own widgets - the clock, the weight meter, the share box - because those are not
    // discovered elements and store screen fractions in the .cfg instead. A preset that restored only
    // layout.json would move every panel and leave those three sitting where they were. So a preset also
    // carries the handful of local config entries that decide where our own furniture sits and how big every
    // VikingOS window draws (ConfigManager.PresetEntries names them, and says what is deliberately left out).
    //
    // A PRESET IS A COMPLETE SCREEN, NOT A PATCH. Loading one resets every element it does not mention - see
    // LayoutEngine.ApplyAll for why anything else makes presets non-reproducible. LayoutStore.Backup() is
    // taken first, exactly as Reset all does, so an accidental load costs a file rename rather than an
    // evening.
    internal static class LayoutPresets
    {
        private const int CurrentVersion = 1;
        private const string Extension = ".json";

        [Serializable]
        private sealed class PresetFile
        {
            [JsonProperty("version")] public int Version = CurrentVersion;

            // The name as the player typed it, kept separately from the filename because the filename has
            // been through sanitisation and may have lost characters.
            [JsonProperty("name")] public string Name = string.Empty;

            // Same key and same shape as layout.json's own block. Not a copy of the format - the type itself.
            [JsonProperty("elements")] public Dictionary<string, LayoutStore.Adjustment> Elements
                = new Dictionary<string, LayoutStore.Adjustment>();

            // "Section/Key" -> BepInEx's own serialised form of the value. Keyed by the config definition
            // rather than by field name so a preset stays readable beside the .cfg it came from, and so a
            // renamed C# field cannot silently orphan an entry.
            [JsonProperty("settings")] public Dictionary<string, string> Settings
                = new Dictionary<string, string>();
        }

        public static string Folder => ModPaths.InConfigDir("presets");

        // ---- the list ----------------------------------------------------------------------------------

        private static readonly List<string> _names = new List<string>();
        private static bool _listed;

        public static IReadOnlyList<string> Names
        {
            get
            {
                if (!_listed) Refresh();
                return _names;
            }
        }

        // Cheap and on demand rather than watched: the folder only changes when this class changes it, or
        // when the player edits it by hand between sessions - and the menu offers a Refresh for exactly that.
        public static void Refresh()
        {
            _listed = true;
            _names.Clear();

            try
            {
                if (!Directory.Exists(Folder)) return;

                foreach (string path in Directory.GetFiles(Folder, "*" + Extension))
                {
                    _names.Add(Path.GetFileNameWithoutExtension(path));
                }

                _names.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                Diagnostics.Health("Layout presets", false,
                    $"the presets folder could not be read, so no presets are listed. Reason: {ex.Message}");
            }
        }

        public static bool Exists(string name)
        {
            return !string.IsNullOrEmpty(name)
                   && Names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        }

        // ---- save --------------------------------------------------------------------------------------

        public static bool Save(string name, out string message)
        {
            string file = ResolvePath(name, out message);
            if (file == null) return false;

            try
            {
                var preset = new PresetFile
                {
                    Name = name.Trim(),
                    Elements = LayoutStore.ExportAll(),
                    Settings = CaptureSettings()
                };

                Directory.CreateDirectory(Folder);
                File.WriteAllText(file, JsonConvert.SerializeObject(preset, Formatting.Indented));

                Refresh();

                message = $"Saved \"{preset.Name}\" - {preset.Elements.Count} element(s) and {preset.Settings.Count} setting(s).";
                Diagnostics.Trace(() => $"presets: wrote {file}");
                return true;
            }
            catch (Exception ex)
            {
                message = $"Could not save \"{name}\": {ex.Message}";
                Plugin.Log.LogError($"preset save failed for \"{name}\". Reason: {ex}");
                return false;
            }
        }

        // ---- load --------------------------------------------------------------------------------------

        public static bool Load(string name, out string message)
        {
            string file = ResolvePath(name, out message);
            if (file == null) return false;

            if (!File.Exists(file))
            {
                message = $"There is no preset called \"{name}\".";
                return false;
            }

            try
            {
                PresetFile preset = JsonConvert.DeserializeObject<PresetFile>(File.ReadAllText(file));
                if (preset == null)
                {
                    message = $"\"{name}\" is empty or unreadable and was NOT applied.";
                    return false;
                }

                // Settings first, then elements. The theme's text scale changes how big every VikingOS window
                // measures itself, and applying it after the layout would leave one frame of furniture sized
                // against the outgoing preset - visible as a flicker on load.
                int settings = RestoreSettings(preset.Settings);

                // ApplyAll takes the backup, so an accidental load is undoable by renaming one file - the same
                // safety net Reset all has, and the reason neither needs a confirmation prompt.
                LayoutEngine.ApplyAll(preset.Elements);

                int elements = preset.Elements?.Count ?? 0;
                message = $"Loaded \"{name}\" - {elements} element(s) and {settings} setting(s).";
                Diagnostics.Trace(() => $"presets: applied {file} ({elements} elements, {settings} settings)");
                return true;
            }
            catch (Exception ex)
            {
                // Deliberately leaves the live layout ALONE on a bad file rather than half-applying it: a
                // corrupt preset must not be able to destroy the arrangement it was supposed to replace.
                message = $"\"{name}\" could not be read, so nothing was changed: {ex.Message}";
                Plugin.Log.LogError($"preset load failed for \"{name}\". Reason: {ex}");
                return false;
            }
        }

        // ---- delete ------------------------------------------------------------------------------------

        public static bool Delete(string name, out string message)
        {
            string file = ResolvePath(name, out message);
            if (file == null) return false;

            try
            {
                if (!File.Exists(file))
                {
                    message = $"There is no preset called \"{name}\".";
                    return false;
                }

                File.Delete(file);
                Refresh();

                message = $"Deleted \"{name}\".";
                return true;
            }
            catch (Exception ex)
            {
                message = $"Could not delete \"{name}\": {ex.Message}";
                Plugin.Log.LogError($"preset delete failed for \"{name}\". Reason: {ex}");
                return false;
            }
        }

        // ---- the settings block -------------------------------------------------------------------------

        private static Dictionary<string, string> CaptureSettings()
        {
            var captured = new Dictionary<string, string>();

            foreach (ConfigEntryBase entry in Configuration.ConfigManager.PresetEntries())
            {
                if (entry == null) continue;   // Init has not run, or an entry was removed from the list

                try
                {
                    captured[Key(entry)] = entry.GetSerializedValue();
                }
                catch (Exception ex)
                {
                    Diagnostics.Trace(() => $"presets: could not read {Key(entry)} - {ex.Message}");
                }
            }

            return captured;
        }

        // Returns how many were actually applied, so the menu can say something true rather than echoing the
        // file's own count. Entries the file does not mention are LEFT ALONE rather than defaulted: unlike
        // layout elements, these are a short hand-written list, and a preset written by an older version
        // simply does not know about a setting added since.
        private static int RestoreSettings(Dictionary<string, string> settings)
        {
            if (settings == null || settings.Count == 0) return 0;

            int applied = 0;

            foreach (ConfigEntryBase entry in Configuration.ConfigManager.PresetEntries())
            {
                if (entry == null) continue;
                if (!settings.TryGetValue(Key(entry), out string value) || value == null) continue;

                try
                {
                    // One .cfg write per entry - ConfigEntry's setter saves the whole file. That is fine here
                    // and nowhere else in this codebase: loading a preset is a single deliberate click, not
                    // something that happens per frame during a drag.
                    entry.SetSerializedValue(value);
                    applied++;
                }
                catch (Exception ex)
                {
                    // A hand-edited or cross-version value that will not parse must not take the rest of the
                    // preset down with it - the layout is the substance, these are trimmings.
                    Diagnostics.Trace(() => $"presets: could not apply {Key(entry)} = \"{value}\" - {ex.Message}");
                }
            }

            return applied;
        }

        private static string Key(ConfigEntryBase entry)
        {
            return entry.Definition.Section + "/" + entry.Definition.Key;
        }

        // ---- naming ------------------------------------------------------------------------------------

        // A preset name becomes a filename, so it has to survive the trip. Rejected rather than silently
        // mangled: a player who types a name with a slash in it and gets back a file called something else
        // has been lied to, and will not find it again.
        private static string ResolvePath(string name, out string message)
        {
            message = null;

            if (string.IsNullOrWhiteSpace(name))
            {
                message = "Give the preset a name first.";
                return null;
            }

            string trimmed = name.Trim();

            if (trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                message = "A preset name cannot contain \\ / : * ? \" < > |";
                return null;
            }

            if (trimmed.Length > 48)
            {
                message = "That name is too long - 48 characters at most.";
                return null;
            }

            return Path.Combine(Folder, trimmed + Extension);
        }
    }
}
