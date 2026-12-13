using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace BarrkUI
{
    // A HUD widget of another mod's own, placed, moved, sized and hidden with the HUD by VikingOS (0.13.0). Found by reflection through
    // VikingOS's plugin GUID (wubarrk.VikingOS), never compiled against: primitives, System delegates and UnityEngine.Vector2 only.
    // ApiVersion 1; additive changes keep it.
    //
    //   measure(scale, preview) -> the size to draw at, in pixels; Vector2.zero = nothing to draw this frame. While preview is true (the
    //                              layout editor is open) it must return a non-zero stand-in size, so an empty widget can be grabbed.
    //   draw(x, y, width, height, scale, preview) -> draws only; VikingOS owns the mouse on a widget (drag, corner resize, snapping).
    // Both run in VikingOS's OnGUI, in every event pass but Layout, each in VikingOS's own try/catch: three throws in a session switch
    // the widget off. Up to Capacity (8) widgets.
    // Each widget gets four LOCAL settings, bound at registration in "6 - HUD Widgets (other mods)": "<key> X", "<key> Y", "<key> Size",
    // "<key> Shown". They are the player's own screen (never synced) and layout presets carry them like VikingOS's own widgets' places.
    public static class VikingWidgets
    {
        public const int ApiVersion = 1;
        public static int Capacity => 8;

        internal const string Section = "6 - HUD Widgets (other mods)";
        internal const int FirstId = 100;

        internal sealed class Entry
        {
            public string Owner, Key, Label, Anchor;
            public int Id;
            public Func<float, bool, Vector2> Measure;
            public Action<float, float, float, float, float, bool> Draw;
            public ConfigEntry<float> X, Y, Size;
            public ConfigEntry<bool> Shown;
            public int Faults;
            public bool Off;
        }

        private static readonly List<Entry> _entries = new List<Entry>();
        private static int _nextId = FirstId;
        internal static IReadOnlyList<Entry> Entries => _entries;

        public static bool RegisterWidget(string owner, string key, string label, string anchor, float defaultX, float defaultY,
            Func<float, bool, Vector2> measure, Action<float, float, float, float, float, bool> draw)
        {
            try
            {
                if (!VikingRunes.ValidKey(key)) throw new ArgumentException("the key must be 1-48 characters without ';' or '='");
                if (measure == null || draw == null) throw new ArgumentException("measure and draw are both needed");
                owner = string.IsNullOrEmpty(owner) ? "another mod" : owner;
                ConfigFile config = Configuration.ConfigManager.SettingsFile;
                if (config == null) throw new InvalidOperationException("VikingOS's settings are not loaded yet");

                Entry e = _entries.Find(x => x.Key == key);
                if (e != null && e.Owner != owner)
                {
                    Plugin.Log.LogWarning($"VikingWidgets: '{key}' is {e.Owner}'s; {owner} cannot register it (refused).");
                    return false;
                }
                if (e == null && _entries.Count >= Capacity)
                {
                    Plugin.Log.LogWarning($"VikingWidgets: {Capacity} widgets are registered already; {owner}'s '{key}' is refused.");
                    return false;
                }
                if (e == null)
                {
                    e = new Entry { Key = key, Owner = owner, Id = _nextId++ };
                    e.X = config.Bind(Section, key + " X", Mathf.Clamp01(defaultX), $"Where {owner}'s widget \"{label}\" stands across the screen (a fraction). Drag it to move it.");
                    e.Y = config.Bind(Section, key + " Y", Mathf.Clamp01(defaultY), $"Where {owner}'s widget \"{label}\" stands down the screen (a fraction). Drag it to move it.");
                    e.Size = config.Bind(Section, key + " Size", 1f, $"How big {owner}'s widget \"{label}\" is drawn. Drag its corner to resize it.");
                    e.Shown = config.Bind(Section, key + " Shown", true, $"Whether {owner}'s widget \"{label}\" is shown.");
                    _entries.Add(e);
                }
                e.Label = string.IsNullOrEmpty(label) ? key : label;
                e.Anchor = (anchor ?? "left").ToLowerInvariant();
                e.Measure = measure;
                e.Draw = draw;
                e.Off = false;
                e.Faults = 0;
                Plugin.Log.LogInfo($"VikingWidgets: {owner} registered '{key}'.");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"VikingWidgets: RegisterWidget('{key}') from {owner} refused: {ex.Message}");
                return false;
            }
        }

        public static bool UnregisterWidget(string key)
        {
            int i = _entries.FindIndex(x => x.Key == key);
            if (i < 0) return false;
            _entries.RemoveAt(i);   // its settings stay in the file: the player's place for it comes back if it registers again
            return true;
        }

        // Three throws in a session switch a widget off; one log line per throw, one when it is switched off.
        internal static void Fault(Entry e, string what, Exception ex)
        {
            e.Faults++;
            Plugin.Log.LogWarning($"VikingWidgets: {e.Owner}'s '{e.Key}' threw in {what} ({e.Faults} of 3): {ex.Message}");
            if (e.Faults >= 3) { e.Off = true; Plugin.Log.LogWarning($"VikingWidgets: '{e.Key}' switched off for this session after 3 faults."); }
        }

        // The registered widgets' settings, for layout presets (ConfigManager.PresetEntries).
        internal static IEnumerable<ConfigEntryBase> PresetEntries()
        {
            foreach (Entry e in _entries) { yield return e.Shown; yield return e.X; yield return e.Y; yield return e.Size; }
        }
    }
}
