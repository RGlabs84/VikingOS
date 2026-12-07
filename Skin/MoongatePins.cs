using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BarrkUI.Skin
{
    // MOONGATES ON THE MAP AND MINIMAP
    // Reads moongate positions from sites.json (in the active world save folder or BetterContinents directory)
    // and live world objects/locations, and adds them as portal pins (Minimap.PinType.Icon3) to Minimap.instance.
    // The pins are added with save: false so they appear on both the large map and small minimap during
    // the game session without polluting the player's saved pin file.
    internal static class MoongatePins
    {
        private const string SitesFileName = "sites.json";
        private const string MoongateLocationName = "VALtima_Moongate";

        // The name of a pin that has no name of its own, as a TOKEN: the map writes a pin's name through Localization.Localize when it
        // draws it (Minimap.PinNameData), so the word follows the player's language, including a change made while the map is up.
        // The token is also the pin's identity here (the duplicate check below), so it never depends on the language.
        private const string DefaultPinName = "$vos_hud_pin_moongate";

        private static readonly List<Minimap.PinData> _registeredPins = new List<Minimap.PinData>();
        private static readonly HashSet<string> _pinnedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static float _nextCheck;
        private static string _loadedWorld;

        public static void Tick()
        {
            if (Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 4f;

            if (Minimap.instance == null || Player.m_localPlayer == null || ZNet.instance == null) return;

            string currentWorld = ZNet.World != null ? ZNet.World.m_worldName : null;
            if (currentWorld != _loadedWorld)
            {
                ResetSession();
                _loadedWorld = currentWorld;
            }

            EnsurePins();
        }

        public static void ResetSession()
        {
            if (Minimap.instance != null)
            {
                foreach (Minimap.PinData pin in _registeredPins)
                {
                    try
                    {
                        Minimap.instance.RemovePin(pin);
                    }
                    catch
                    {
                        // ignore if pin already destroyed
                    }
                }
            }
            _registeredPins.Clear();
            _pinnedKeys.Clear();
            _loadedWorld = null;
            _nextCheck = 0f;
        }

        private static void EnsurePins()
        {
            Minimap map = Minimap.instance;
            if (map == null) return;

            // 1. Discover from sites.json
            DiscoverFromSitesJson(map);

            // 2. Discover from live ZoneSystem locations
            DiscoverFromLocations(map);
        }

        private static void DiscoverFromSitesJson(Minimap map)
        {
            string sitesPath = FindSitesJsonPath();
            if (string.IsNullOrEmpty(sitesPath) || !File.Exists(sitesPath)) return;

            try
            {
                string json = File.ReadAllText(sitesPath);
                JObject root = JObject.Parse(json);
                if (root["pins"] is JArray pins)
                {
                    foreach (JToken t in pins)
                    {
                        if (t is JObject o)
                        {
                            string kind = (string)o["kind"] ?? "";
                            if (!string.Equals(kind, "Moongate", StringComparison.OrdinalIgnoreCase)) continue;

                            string name = (string)o["Name"] ?? "";
                            if (string.IsNullOrEmpty(name)) name = DefaultPinName;   // a name from sites.json is data and is shown as written

                            if (!float.TryParse((string)o["worldX"], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                                || !float.TryParse((string)o["worldZ"], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
                            {
                                continue;
                            }

                            float y = 0f;
                            if (float.TryParse((string)o["aboveWaterM"], NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedY))
                            {
                                y = parsedY;
                            }

                            AddMoongatePin(map, name, new Vector3(x, y, z));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"[moongates] could not read {sitesPath}: {ex.Message}");
            }
        }

        private static void DiscoverFromLocations(Minimap map)
        {
            if (ZoneSystem.instance == null) return;
            var locations = ZoneSystem.instance.m_locationInstances;
            if (locations == null) return;

            foreach (var kvp in locations)
            {
                ZoneSystem.LocationInstance inst = kvp.Value;
                if (inst.m_location == null) continue;

                string locName = inst.m_location.m_prefabName ?? "";
                if (string.Equals(locName, MoongateLocationName, StringComparison.OrdinalIgnoreCase)
                    || locName.IndexOf("moongate", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    AddMoongatePin(map, DefaultPinName, inst.m_position);
                }
            }
        }

        private static void AddMoongatePin(Minimap map, string name, Vector3 pos)
        {
            string key = name + "_" + Mathf.RoundToInt(pos.x / 15f) + "_" + Mathf.RoundToInt(pos.z / 15f);
            if (_pinnedKeys.Contains(key)) return;

            // Check if Minimap already has a similar pin nearby
            if (map.HaveSimilarPin(pos, Minimap.PinType.Icon3, name, save: false))
            {
                _pinnedKeys.Add(key);
                return;
            }

            Minimap.PinData pin = map.AddPin(pos, Minimap.PinType.Icon3, name, save: false, isChecked: false);
            if (pin != null)
            {
                _registeredPins.Add(pin);
                _pinnedKeys.Add(key);
                Plugin.Log.LogInfo($"[moongates] added pin '{name}' at ({pos.x:0}, {pos.z:0}) to map and minimap.");
            }
        }

        private static string FindSitesJsonPath()
        {
            if (ZNet.World != null)
            {
                string dir = ZNet.World.GetSaveDirectory(ZNet.World.m_fileSource);
                if (!string.IsNullOrEmpty(dir))
                {
                    string own = Path.Combine(dir, SitesFileName);
                    if (File.Exists(own)) return own;
                }
            }

            string bcDir = BetterContinentsDirectory();
            if (!string.IsNullOrEmpty(bcDir))
            {
                string bc = Path.Combine(bcDir, SitesFileName);
                if (File.Exists(bc)) return bc;
            }

            return null;
        }

        private static string BetterContinentsDirectory()
        {
            try
            {
                string cfg = Path.Combine(Paths.ConfigPath, "BetterContinents.cfg");
                if (!File.Exists(cfg)) return null;
                foreach (string raw in File.ReadAllLines(cfg))
                {
                    string line = raw.Trim();
                    if (!line.StartsWith("Directory", StringComparison.Ordinal)) continue;
                    int eq = line.IndexOf('=');
                    if (eq < 0 || line.Substring(0, eq).Trim() != "Directory") continue;
                    string value = line.Substring(eq + 1).Trim();
                    return value.Length > 0 && Directory.Exists(value) ? value : null;
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }
    }
}
