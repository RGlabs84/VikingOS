using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using BarrkUI.Configuration;

namespace BarrkUI.Layout
{
    // A complete screen VikingOS ships as a named preset: arranged in game, embedded in the DLL, and either OFFERED - never
    // imposed - through the main-menu prompt (UI.ShippedLayoutPrompt), or, for a DEMO, only written into the preset folder while
    // the player has "Example Layouts" switched on, to be loaded from the F10 preset row. Wonderland is the first kind (its file is
    // still to come). The two demos are the owner's picks of 2026-12-13 (review page "Example: Modded Server", takes 3 and 1; his
    // answer "Both, as two demos"): take 3 ships as "Example: Modded Server", take 1 as "Example: Split View". VALtima Online's
    // layout was removed with the rest of that mod's support (0.13.0); its config entries are no longer bound.
    //
    // ⚠️ DELIBERATELY NOT presets/Default.json. LayoutDefaults applies a preset named Default on its own authority whenever a
    // profile's generation is behind - and every profile upgrading from pre-0.9.4 IS behind, so shipping a Default.json would
    // rearrange screens whose owners were never asked. A shipped layout is an ordinary named preset instead: it applies when
    // somebody chooses it, from the prompt or from the preset row, and at no other time.
    //
    // EMBEDDED rather than shipped loose, because a package folder cannot be trusted to reach config/ through every mod
    // manager, while the DLL always arrives whole. The logical name rides RootNamespace, so each resource name is spelled once.
    internal sealed class ShippedLayout
    {
        private const string Extension = ".json";

        // Wonderland first: when both are pending, a player is asked about it first.
        public static readonly ShippedLayout Wonderland = new ShippedLayout(
            presetName: "Wonderland",
            resourceName: "BarrkUI.Presets.Wonderland.json",
            revision: 1,
            savedAs: "Previous",
            questionKey: "vos_layout_ask_wonderland",
            tryKey: "vos_layout_try_wonderland",
            applicable: () => true,
            offered: () => ConfigManager.wonderlandOffered,
            extracted: () => ConfigManager.wonderlandExtracted,
            displayKey: null);

        // THE DEMOS: never asked about (offered is null, so never Pending); written into presets/ only while "Example Layouts" is on.
        // A file name cannot hold a colon, so the file says "Example - Modded Server" and the F10 preset row shows the name in the
        // player's language ("Example: Modded Server"); typing either name in the row means the same file (FileOf).
        // MSBuild keeps the spaces in the manifest name, which the lookup relies on.
        public static readonly ShippedLayout ExampleModdedServer = new ShippedLayout(
            presetName: "Example - Modded Server",
            resourceName: "BarrkUI.Presets.Example - Modded Server.json",
            revision: 1,
            savedAs: null,
            questionKey: null,
            tryKey: null,
            applicable: () => ConfigManager.exampleLayouts != null && ConfigManager.exampleLayouts.Value,
            offered: () => null,
            extracted: () => ConfigManager.exampleModdedServerExtracted,
            displayKey: "vos_layout_demo_modded_server");

        public static readonly ShippedLayout ExampleSplitView = new ShippedLayout(
            presetName: "Example - Split View",
            resourceName: "BarrkUI.Presets.Example - Split View.json",
            revision: 1,
            savedAs: null,
            questionKey: null,
            tryKey: null,
            applicable: () => ConfigManager.exampleLayouts != null && ConfigManager.exampleLayouts.Value,
            offered: () => null,
            extracted: () => ConfigManager.exampleSplitViewExtracted,
            displayKey: "vos_layout_demo_split_view");

        public static readonly ShippedLayout[] All = { Wonderland, ExampleModdedServer, ExampleSplitView };

        // The name the F10 preset row shows for a preset file: a demo's name in the player's language, any other name as it is.
        public static string ShownAs(string fileName)
        {
            foreach (ShippedLayout l in All)
                if (l._displayKey != null && string.Equals(l.PresetName, fileName, StringComparison.OrdinalIgnoreCase)) return VosText.L(l._displayKey);
            return fileName;
        }

        // The preset file a name typed or shown in the row means: a demo's shown name (in the player's language or in English) is
        // its file; any other name is itself.
        public static string FileOf(string typed)
        {
            if (string.IsNullOrWhiteSpace(typed)) return typed;
            string t = typed.Trim();
            foreach (ShippedLayout l in All)
            {
                if (l._displayKey == null) continue;
                if (string.Equals(t, VosText.L(l._displayKey), StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t, VosText.En(l._displayKey), StringComparison.OrdinalIgnoreCase)) return l.PresetName;
            }
            return typed;
        }

        // "Example Layouts" switched on in game: the demos are written now, not at the next main menu.
        public static void ExtractDemos()
        {
            foreach (ShippedLayout l in All) if (l._displayKey != null) l.EnsureExtracted();
        }

        // Layouts tried before this profile's first world. They wait for that world, and are not counted as answered until they
        // are in place. A player who quits first is asked again next time, which is the honest outcome.
        private static readonly List<ShippedLayout> Deferred = new List<ShippedLayout>();

        private readonly string _resourceName;
        private readonly string _questionKey, _tryKey;
        private readonly Func<bool> _applicable;
        private readonly Func<ConfigEntry<int>> _offered;
        private readonly Func<ConfigEntry<int>> _extracted;
        private readonly string _displayKey;
        private bool? _available;
        private bool _extractGaveUp;

        private ShippedLayout(string presetName, string resourceName, int revision, string savedAs, string questionKey,
            string tryKey, Func<bool> applicable, Func<ConfigEntry<int>> offered, Func<ConfigEntry<int>> extracted, string displayKey)
        {
            _displayKey = displayKey;
            PresetName = presetName;
            _resourceName = resourceName;
            Revision = revision;
            SavedAs = savedAs;
            _questionKey = questionKey;
            _tryKey = tryKey;
            _applicable = applicable;
            _offered = offered;
            _extracted = extracted;
        }

        public string PresetName { get; }
        public string SavedAs { get; }      // the preset the screen is saved under before a Try (a file name: data, never translated)

        // Words, so they are asked for in the player's language each time rather than built once.
        public string Question => VosText.L(_questionKey);     // the prompt's first line, asked once per revision
        public string TryLabel => VosText.L(_tryKey);          // the button that applies this layout

        // Bumped when a NEW arrangement ships, so the refreshed file reaches players who took the old one - and so a player who
        // deliberately overwrote their copy keeps theirs until a new one genuinely ships.
        public int Revision { get; }

        // Whether this build actually carries the layout. The whole feature stands down when it does not, which is what lets
        // the mechanism ship BEFORE the layout file exists.
        public bool Available
        {
            get
            {
                if (_available == null)
                {
                    try
                    {
                        using (Stream s = typeof(ShippedLayout).Assembly.GetManifestResourceStream(_resourceName))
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

        // Offered to this profile right now: the build carries it, this profile has the mod it is for, the question has not been
        // answered at this revision, and it is not already waiting for the first world.
        public bool Pending
        {
            get
            {
                ConfigEntry<int> offered = _offered();
                return offered != null && Available && _applicable() && offered.Value < Revision && !Deferred.Contains(this);
            }
        }

        // Records that the question was answered at this revision, whichever way the player went.
        public void MarkAnswered()
        {
            ConfigEntry<int> offered = _offered();
            if (offered != null) offered.Value = Revision;
        }

        // Writes presets/<name>.json when this build carries a newer revision than the profile has seen, so the F10 preset row
        // lists it. A preset this profile already had under the same name is someone's own screen: it is set aside with a
        // timestamp, never overwritten. A write that fails is not retried, so a read-only folder costs one log line.
        public void EnsureExtracted()
        {
            try
            {
                if (_extractGaveUp || !Available || !_applicable()) return;

                ConfigEntry<int> extracted = _extracted();
                if (extracted == null || extracted.Value >= Revision) return;

                string path = Path.Combine(LayoutPresets.Folder, PresetName + Extension);
                if (extracted.Value == 0 && File.Exists(path))
                {
                    string copy = KeepExisting(PresetName);
                    Plugin.Log.LogInfo($"{PresetName}: a preset of that name already existed, so it was kept as {copy}.");
                }

                using (Stream s = typeof(ShippedLayout).Assembly.GetManifestResourceStream(_resourceName))
                {
                    if (s == null) return;

                    Directory.CreateDirectory(LayoutPresets.Folder);
                    using (FileStream file = File.Create(path))
                    {
                        s.CopyTo(file);
                    }
                }

                extracted.Value = Revision;
                LayoutPresets.Refresh();
                Diagnostics.Trace(() => $"{PresetName}: revision {Revision} extracted into presets/");
            }
            catch (Exception ex)
            {
                _extractGaveUp = true;
                Plugin.Log.LogWarning($"could not extract the {PresetName} preset (non-fatal; the prompt and preset row go without it this session). Reason: {ex.Message}");
            }
        }

        // What the prompt's Try does. Before this profile's first world its screen has not been measured, so the apply waits for
        // that world: the saved "before" screen and the layout then both take the converted form. When the measurement has been
        // abandoned this session, there is nothing to wait for, so the apply happens now. Otherwise it happens at once.
        public string Try()
        {
            if (!LayoutDefaults.Settled && !LayoutDefaults.GaveUpThisSession)
            {
                if (!Deferred.Contains(this)) Deferred.Add(this);
                return VosText.L("vos_layout_try_deferred", PresetName, SavedAs);
            }

            return ApplyNow(false);
        }

        // Runs every frame once a world is running (LayoutEngine calls it). Applies whatever was tried before the first world.
        // Each one is attempted on its own, so a failure cannot drop the others.
        public static void ApplyDeferred()
        {
            if (Deferred.Count == 0) return;
            if (!LayoutDefaults.Settled && !LayoutDefaults.GaveUpThisSession) return;

            ShippedLayout[] waiting = Deferred.ToArray();
            Deferred.Clear();
            foreach (ShippedLayout layout in waiting)
            {
                try
                {
                    Plugin.Log.LogInfo($"{layout.PresetName}: {layout.ApplyNow(true)}");
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning($"{layout.PresetName}: could not be put in place when the world started (non-fatal, it will be offered again). Reason: {ex.Message}");
                }
            }
        }

        // Saves the screen as it is, then loads this layout. The layout must be there to load before anything is saved, so a
        // missing file cannot replace the "before" preset, and a preset already holding the save's name is kept as a copy first.
        // The question counts as answered only once the layout is in place.
        //
        // The answer is read by the player (the prompt shows it) and, for a layout that waited for the first world, by the log:
        // forLog asks for the English sentences, so the log stays English whatever language the player plays in.
        private string ApplyNow(bool forLog)
        {
            try
            {
                if (!LayoutPresets.Exists(PresetName))
                {
                    return Say(forLog, "vos_layout_try_missing", PresetName);
                }

                string kept = KeepExisting(SavedAs);

                bool saved = LayoutPresets.Save(SavedAs, out string savedMessage, english: true);   // only ever logged
                if (!saved) Plugin.Log.LogWarning($"{PresetName}: could not save the \"{SavedAs}\" preset first. Reason: {savedMessage}");

                if (!LayoutPresets.Load(PresetName, out string loadedMessage, english: forLog))
                {
                    return Say(forLog, "vos_layout_try_failed", loadedMessage);
                }

                // The layout's positions are already in the form this build writes, so the next pass must not convert them again.
                LayoutDefaults.SettleForLayout();
                MarkAnswered();

                // Whole sentences, one after the other: each says one thing, and none is built from a half sentence.
                string message = Say(forLog, "vos_layout_try_inplace", PresetName) + " "
                                 + (saved
                                     ? Say(forLog, "vos_layout_try_saved", SavedAs)
                                     : Say(forLog, "vos_layout_try_notsaved"));
                if (kept != null) message += " " + Say(forLog, "vos_layout_try_kept", SavedAs, kept);
                return message;
            }
            catch (Exception ex)
            {
                return Say(forLog, "vos_layout_try_failed", ex.Message);
            }
        }

        private static string Say(bool english, string key, params object[] words) =>
            english ? VosText.En(key, words) : VosText.L(key, words);

        // Moves a preset that already has this name to a timestamped copy, so a save cannot destroy it. Returns the copy's name,
        // or null when there was nothing to keep.
        private static string KeepExisting(string name)
        {
            string path = Path.Combine(LayoutPresets.Folder, name + Extension);
            if (!File.Exists(path)) return null;

            string copy = name + ".your-copy-" + DateTime.Now.ToString("yyyyMMddHHmmss") + Extension;
            File.Move(path, Path.Combine(LayoutPresets.Folder, copy));
            LayoutPresets.Refresh();
            return copy;
        }
    }
}
