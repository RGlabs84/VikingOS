using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace BarrkUI.Layout
{
    // Where saved layouts live: BepInEx/config/VikingOS/layout.json.
    //
    // WHY NOT THE BepInEx CONFIG FILE, which is where v0.0.1 kept this.
    //
    // Two reasons, and the second one is the important one.
    //
    // 1. Volume. Once every vanilla UI element is adjustable there are hundreds of them, and a .cfg with
    //    several hundred entries is unusable in the config manager and unreadable by hand. Worse, a
    //    ConfigEntry has to be BOUND to exist, so entries would have to be created for every element
    //    whether or not the player ever touched it.
    //
    // 2. Write cost. BepInEx's ConfigFile.SaveOnConfigSet defaults to true, so ANY write to a ConfigEntry
    //    rewrites the entire file synchronously. That makes a per-frame write catastrophically expensive
    //    and, worse, turns a transient bad value into a permanently persisted one before anything has a
    //    chance to notice it was wrong. That is exactly how the first build corrupted every saved offset:
    //    Valheim hides the HUD by moving hudroot to x=10000 (Hud.s_notVisiblePosition), which happens
    //    during every load screen, and an on-screen clamp reacting to that wrote the correction straight to
    //    disk before the HUD came back.
    //
    // This store holds values in memory and writes only when explicitly told to, at the end of an
    // interaction. A frame that produces a wrong number costs nothing as long as the frame after it is
    // right.
    internal static class LayoutStore
    {
        private const int CurrentVersion = 1;

        // Serialised shape. Kept deliberately small and flat - a layout file is something a player might
        // reasonably hand-edit or paste to someone else.
        //
        // PUBLIC because a preset file embeds this exact block (see LayoutPresets). One type, one on-disk
        // spelling of an element's adjustment: a preset and the live layout can never drift into two
        // dialects of the same format, and a preset file remains a valid layout.json by construction.
        [Serializable]
        public sealed class Adjustment
        {
            [JsonProperty("x")] public float X;
            [JsonProperty("y")] public float Y;
            [JsonProperty("scale")] public float Scale = 1f;

            // Degrees around z, added to whatever rotation the element already had. Defaulted rather than
            // required so a layout.json written before rotation existed still loads.
            [JsonProperty("rot")] public float Rotation;

            // Added to the element's own sizeDelta. Distinct from Scale on purpose: this makes the BOX
            // bigger and lets the contents reflow, the way dragging a window corner does, while Scale
            // magnifies everything including the text. Absent from older files, which read as zero.
            [JsonProperty("w")] public float Width;
            [JsonProperty("h")] public float Height;
        }

        [Serializable]
        private sealed class LayoutFile
        {
            [JsonProperty("version")] public int Version = CurrentVersion;
            [JsonProperty("elements")] public Dictionary<string, Adjustment> Elements = new Dictionary<string, Adjustment>();
        }

        private static LayoutFile _data = new LayoutFile();
        private static bool _dirty;

        public static string FilePath => ModPaths.InConfigDir("layout.json");

        // ---- whole-layout copy in and out, for presets ------------------------------------------------------

        // A deep copy, deliberately. A preset holding live Adjustment references would keep mutating as the
        // player carried on dragging, so "save this preset" would quietly mean "keep saving it".
        public static Dictionary<string, Adjustment> ExportAll()
        {
            var copy = new Dictionary<string, Adjustment>(_data.Elements.Count);

            foreach (KeyValuePair<string, Adjustment> pair in _data.Elements)
            {
                if (pair.Value == null) continue;

                copy[pair.Key] = new Adjustment
                {
                    X = pair.Value.X,
                    Y = pair.Value.Y,
                    Scale = pair.Value.Scale,
                    Rotation = pair.Value.Rotation,
                    Width = pair.Value.Width,
                    Height = pair.Value.Height
                };
            }

            return copy;
        }

        // Wholesale replacement, used when a preset is loaded. Goes through Set rather than assigning the
        // dictionary, so the "an element at its defaults is REMOVED rather than written as zeroes" rule holds
        // for preset content too - otherwise a hand-edited preset full of explicit zeroes would pin every
        // element it names against a future version's new default.
        public static void ReplaceAll(IDictionary<string, Adjustment> values)
        {
            Clear();

            if (values == null) return;

            foreach (KeyValuePair<string, Adjustment> pair in values)
            {
                if (pair.Value == null) continue;

                Set(pair.Key,
                    new Vector2(pair.Value.X, pair.Value.Y),
                    pair.Value.Scale,
                    pair.Value.Rotation,
                    new Vector2(pair.Value.Width, pair.Value.Height));
            }
        }

        // ---- reading -------------------------------------------------------------------------------------

        public static bool TryGet(string id, out Vector2 offset, out float scale, out float rotation, out Vector2 size)
        {
            if (_data.Elements.TryGetValue(id, out Adjustment adjustment))
            {
                offset = new Vector2(adjustment.X, adjustment.Y);
                scale = adjustment.Scale;
                rotation = adjustment.Rotation;
                size = new Vector2(adjustment.Width, adjustment.Height);
                return true;
            }

            offset = Vector2.zero;
            scale = 1f;
            rotation = 0f;
            size = Vector2.zero;
            return false;
        }

        public static int Count => _data.Elements.Count;

        // ---- writing -------------------------------------------------------------------------------------

        public static void Set(string id, Vector2 offset, float scale, float rotation, Vector2 size)
        {
            // An element back at its defaults is REMOVED rather than written as zeroes. It keeps the file to
            // only what the player actually changed, which is what makes it readable and shareable, and it
            // means a future version adding a new default cannot be overridden by a stale explicit zero.
            if (offset == Vector2.zero && Mathf.Approximately(scale, 1f)
                && Mathf.Approximately(rotation, 0f) && size == Vector2.zero)
            {
                if (_data.Elements.Remove(id)) _dirty = true;
                return;
            }

            if (!_data.Elements.TryGetValue(id, out Adjustment adjustment))
            {
                adjustment = new Adjustment();
                _data.Elements[id] = adjustment;
            }

            if (adjustment.X == offset.x && adjustment.Y == offset.y
                && adjustment.Scale == scale && adjustment.Rotation == rotation
                && adjustment.Width == size.x && adjustment.Height == size.y) return;

            adjustment.X = offset.x;
            adjustment.Y = offset.y;
            adjustment.Scale = scale;
            adjustment.Rotation = rotation;
            adjustment.Width = size.x;
            adjustment.Height = size.y;
            _dirty = true;
        }

        public static void Clear()
        {
            if (_data.Elements.Count == 0) return;
            _data.Elements.Clear();
            _dirty = true;
        }

        public static string BackupPath => ModPaths.InConfigDir("layout.backup.json");

        // Taken immediately before a reset-everything. That action is deliberately one click with no
        // confirmation prompt, which is only reasonable because this makes it undoable - an accidental
        // click costs a file rename rather than an evening of rearranging.
        //
        // Deliberately a SINGLE backup slot that is overwritten. A dated pile of backups in a config folder
        // is litter nobody ever reads; one file with an obvious name is something a player can actually be
        // told about in a sentence.
        public static void Backup()
        {
            try
            {
                if (!File.Exists(FilePath)) return;

                File.Copy(FilePath, BackupPath, overwrite: true);
                Diagnostics.Trace(() => $"layout: previous layout copied to {BackupPath} before reset");
            }
            catch (Exception ex)
            {
                // Not fatal - the reset itself is still valid, the player just has no undo. Say so rather
                // than letting them believe a safety net exists that does not.
                Diagnostics.Health("Saved layout", false,
                    $"the pre-reset backup could not be written, so this reset cannot be undone. Reason: {ex.Message}");
            }
        }

        // ---- disk ----------------------------------------------------------------------------------------

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    _data = new LayoutFile();
                    Diagnostics.Health("Saved layout", true, "no layout file yet - every element is at its default position");
                    return;
                }

                LayoutFile loaded = JsonConvert.DeserializeObject<LayoutFile>(File.ReadAllText(FilePath));
                _data = loaded ?? new LayoutFile();
                if (_data.Elements == null) _data.Elements = new Dictionary<string, Adjustment>();

                _dirty = false;
                Diagnostics.Health("Saved layout", true, $"{_data.Elements.Count} customised element(s) loaded from layout.json");
            }
            catch (Exception ex)
            {
                // A corrupt or unreadable layout must not take the mod down with it, and must not be
                // silently overwritten either - the player may want to salvage it.
                _data = new LayoutFile();
                Diagnostics.Health("Saved layout", false,
                    $"layout.json could not be read, so every element is at its default position. The file has been left alone. Reason: {ex.Message}");
                Plugin.Log.LogError(ex.ToString());
            }
        }

        public static void SaveIfDirty()
        {
            if (!_dirty) return;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(_data, Formatting.Indented));
                _dirty = false;
                Diagnostics.Trace(() => $"layout: saved {_data.Elements.Count} customised element(s) to {FilePath}");
            }
            catch (Exception ex)
            {
                Diagnostics.Health("Saved layout", false, $"layout.json could not be written. Your changes are active but will not survive a restart. Reason: {ex.Message}");
                Plugin.Log.LogError(ex.ToString());
            }
        }
    }
}
