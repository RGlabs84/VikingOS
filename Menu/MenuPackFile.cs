// VikingOS's MENU PACK (0.13.0): a modded server's own look for Valheim's start screens, supplied as FILES ONLY: one folder with a
// vikingos-menu.json and the pictures and music it names. No pack code ever runs. Anything missing or wrong falls back to Valheim's own
// look for that one piece, with one log line. The owner's answers on the main-menu API page (2026-12-13): every piece in 0.13.0, the boot
// splash included; title, background, hidden buttons, music and loading screen; no 3D scene, no film, no join button (held for 0.14).
//
// This file is compiled into BOTH VikingOS.dll (the menu, the loading screen, the music) and VikingOS.Splash.dll (the preloader patcher's
// boot splash), so it uses nothing of either: BepInEx's paths, Newtonsoft (in Valheim's own Managed folder) and UnityEngine only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BarrkUI.MenuPack
{
    internal sealed class MenuPackFile
    {
        internal const int ApiVersion = 1;
        internal const string FileName = "vikingos-menu.json";
        internal const long MaxPicture = 8L << 20, MaxMusic = 20L << 20, MaxScene = 32L << 20, MaxBundle = 512L << 20;   // bytes: a pack is read whole, on the main thread

        // the buttons a pack may hide, by their click (Valheim's own wiring, never their names or order); Start Game, Settings and Quit can
        // never be hidden: a player always keeps a way into the game, to its settings and out of it
        internal static readonly Dictionary<string, string> Hideable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "credits", "OnCredits" }, { "cinematics", "OnCinematics" }, { "boardgame", "OnBoardGameButton" },
            { "merch", "field:m_merchStoreButtonParent" }, { "changelog", "field:m_showChangelogButton" }, { "log", "field:m_showLogButton" },
        };

        internal string Folder;
        internal string Name = "", TitleText = "", TitleImage, Background, LoadingScreen, Music;
        // the replacement scene (0.13.0, the scene-API page): a piece list (scene.json, .blueprint, .vbuild) and/or an asset bundle, placed with
        // its origin at Valheim's character spot moved by SceneOffset (metres) and turned by SceneYaw (degrees); camera spots the pack names
        // win over the scene file's own
        internal string Scene, SceneBundle, ScenePrefab = "";
        internal float[] SceneOffset = { 0f, 0f, 0f };
        internal float SceneYaw;
        internal SceneSpot Camera, CharacterCamera, CharacterPoint;
        internal readonly List<string> HideButtons = new List<string>();
        internal readonly List<string> SplashCards = new List<string>();

        // Where a pack is looked for, in this order; the first found is used:
        //   1. BepInEx/config/VikingOS/MenuPack/vikingos-menu.json   (a player's or a server owner's own; never overwritten by an update)
        //   2. BepInEx/plugins/**/vikingos-menu.json                 (a modpack's package), the first by path when there are several
        // VikingOS's own example (plugins/.../VikingOS/MenuPack-Example) is named vikingos-menu.example.json, so it is never picked up by itself.
        internal static MenuPackFile Find(string configPath, string pluginPath, Action<string> log)
        {
            var found = new List<string>();
            string own = Path.Combine(Path.Combine(Path.Combine(configPath, "VikingOS"), "MenuPack"), FileName);
            if (File.Exists(own)) found.Add(own);
            try { if (Directory.Exists(pluginPath)) found.AddRange(Directory.GetFiles(pluginPath, FileName, SearchOption.AllDirectories).OrderBy(p => p, StringComparer.OrdinalIgnoreCase)); }
            catch (Exception e) { log($"menu pack: could not search {pluginPath}: {e.Message}"); }
            if (found.Count == 0) return null;
            if (found.Count > 1) log($"menu pack: {found.Count} found; using {found[0]} (not used: {string.Join(", ", found.Skip(1).ToArray())})");
            return Read(found[0], log);
        }

        internal static MenuPackFile Read(string path, Action<string> log)
        {
            JObject j;
            try { j = JObject.Parse(File.ReadAllText(path)); }
            catch (Exception e) { log($"menu pack: {path} is not valid JSON ({e.Message}): Valheim's own menu"); return null; }
            int version = (int?)j["apiVersion"] ?? 0;
            if (version != ApiVersion) { log($"menu pack: {path} says apiVersion {version}; this VikingOS reads {ApiVersion}: Valheim's own menu"); return null; }
            var p = new MenuPackFile { Folder = Path.GetDirectoryName(Path.GetFullPath(path)) };
            p.Name = Text(j["name"], 60);
            p.TitleText = Text(j["titleText"], 60);
            p.TitleImage = p.FileOf(j["titleImage"], "titleImage", new[] { ".png", ".jpg", ".jpeg" }, MaxPicture, log);
            p.Background = p.FileOf(j["background"], "background", new[] { ".png", ".jpg", ".jpeg" }, MaxPicture, log);
            p.LoadingScreen = p.FileOf(j["loadingScreen"], "loadingScreen", new[] { ".png", ".jpg", ".jpeg" }, MaxPicture, log);
            p.Music = p.FileOf(j["music"], "music", new[] { ".ogg" }, MaxMusic, log);
            p.Scene = p.FileOf(j["scene"], "scene", new[] { ".json", ".blueprint", ".vbuild" }, MaxScene, log);
            p.SceneBundle = p.FileOf(j["sceneBundle"], "sceneBundle", new[] { ".bundle", ".assets", ".unity3d", "" }, MaxBundle, log);
            p.ScenePrefab = Text(j["scenePrefab"], 100);
            p.SceneOffset = SceneSpot.Floats(j["sceneOffset"], 3) ?? p.SceneOffset;
            p.SceneYaw = j["sceneYaw"] != null && (j["sceneYaw"].Type == JTokenType.Float || j["sceneYaw"].Type == JTokenType.Integer) ? (float)j["sceneYaw"] : 0f;
            p.Camera = SceneSpot.Parse(j["camera"]);
            p.CharacterCamera = SceneSpot.Parse(j["characterCamera"]);
            p.CharacterPoint = SceneSpot.Parse(j["characterPoint"]);
            if (j["hideButtons"] is JArray hide)
                foreach (JToken t in hide)
                {
                    string k = (string)t ?? "";
                    if (Hideable.ContainsKey(k)) { if (!p.HideButtons.Contains(k.ToLowerInvariant())) p.HideButtons.Add(k.ToLowerInvariant()); }
                    else log($"menu pack: hideButtons \"{k}\" is not one VikingOS hides (it hides {string.Join(", ", Hideable.Keys.ToArray())}; Start Game, Settings and Quit never): ignored");
                }
            if (j["splashCards"] is JArray cards)
                foreach (JToken t in cards.Take(4))
                {
                    string f = p.FileOf(t, "splashCards", new[] { ".png", ".jpg", ".jpeg" }, MaxPicture, log);
                    if (f != null) p.SplashCards.Add(f);
                }
            log($"menu pack \"{p.Name}\" from {p.Folder}: title {(p.TitleImage != null ? "picture" : p.TitleText.Length > 0 ? "text" : "Valheim's")}, background {(p.Background != null ? "yes" : "no")}, " +
                $"loading screen {(p.LoadingScreen != null ? "yes" : "no")}, music {(p.Music != null ? "yes" : "no")}, scene {(p.Scene != null ? Path.GetFileName(p.Scene) : "no")}, " +
                $"scene bundle {(p.SceneBundle != null ? Path.GetFileName(p.SceneBundle) : "no")}, {p.HideButtons.Count} button(s) hidden, {p.SplashCards.Count} splash card(s)");
            return p;
        }

        private static string Text(JToken t, int max)
        {
            string s = t != null && t.Type == JTokenType.String ? (string)t : "";
            s = new string(s.Where(c => !char.IsControl(c) && c != '<' && c != '>').ToArray()).Trim();   // no rich-text tags from a pack
            return s.Length > max ? s.Substring(0, max) : s;
        }

        // a file NAME inside the pack's own folder: no folders, no "..", one of the allowed kinds, not too large; else null with one line
        private string FileOf(JToken t, string field, string[] kinds, long max, Action<string> log)
        {
            string name = t != null && t.Type == JTokenType.String ? ((string)t).Trim() : "";
            if (name.Length == 0) return null;
            if (name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || name.Contains("..") || name != Path.GetFileName(name))
            { log($"menu pack: {field} \"{name}\" must be a file name in the pack's own folder: ignored"); return null; }
            if (!kinds.Contains(Path.GetExtension(name).ToLowerInvariant()))
            { log($"menu pack: {field} \"{name}\" must be {string.Join(" or ", kinds)}: ignored"); return null; }
            string full = Path.Combine(Folder, name);
            var info = new FileInfo(full);
            if (!info.Exists) { log($"menu pack: {field} \"{name}\" is not in {Folder}: ignored"); return null; }
            if (info.Length > max) { log($"menu pack: {field} \"{name}\" is {info.Length >> 20} MB, over {max >> 20} MB: ignored"); return null; }
            return full;
        }

        // ---- pictures, read once each and kept for the session

        // The Unity statics live in their own class (Art), so reading a pack touches no Unity type: the offline test reads packs without the
        // game (tools/menupack-test caught it: MenuPackFile's static setup loaded Unity's modules), and nothing Unity loads before it is needed.
        private static class Art
        {
            // Valheim 1.0's Unity added ReadOnlySpan overloads to LoadImage, which net48 cannot name (CS0518): the byte[] one, by reflection
            internal static readonly MethodInfo LoadImage = typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) });
            internal static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        }

        internal static Sprite LoadSprite(string path, bool mipmaps, Action<string> log) => LoadSprite(path != null ? File.ReadAllBytes(path) : null, path, mipmaps, log);

        internal static Sprite LoadSprite(byte[] bytes, string name, bool mipmaps, Action<string> log)
        {
            if (bytes == null || name == null) return null;
            if (Art.Sprites.TryGetValue(name, out Sprite had) && had != null) return had;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipmaps)
                { name = "VikingOS menu pack " + Path.GetFileName(name), wrapMode = TextureWrapMode.Clamp, filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear };
                if (Art.LoadImage == null || !(bool)Art.LoadImage.Invoke(null, new object[] { tex, bytes, true }))
                { UnityEngine.Object.Destroy(tex); log($"menu pack: {Path.GetFileName(name)} could not be read as a picture: ignored"); return null; }
                tex.hideFlags = HideFlags.HideAndDontSave;   // kept across scene changes and asset unloads
                Sprite s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                s.name = tex.name;
                s.hideFlags = HideFlags.HideAndDontSave;
                Art.Sprites[name] = s;
                return s;
            }
            catch (Exception e) { log($"menu pack: {Path.GetFileName(name)}: {e.Message}"); return null; }
        }

        // ---- the two settings, as the .cfg file has them (the patcher runs before VikingOS's ConfigFile exists, so it reads the text)
        internal const string Section = "9 - Main Menu", KeyUse = "Use Menu Pack", KeyCard = "Studio Card On Start", KeyCap = "Menu Scene Piece Cap";

        internal static string CfgValue(string cfgPath, string key, string fallback)
        {
            try
            {
                if (!File.Exists(cfgPath)) return fallback;
                foreach (string raw in File.ReadAllLines(cfgPath))
                {
                    string line = raw.Trim();
                    int eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(0, eq).Trim() == key) return line.Substring(eq + 1).Trim();
                }
            }
            catch { }
            return fallback;
        }
    }
}
