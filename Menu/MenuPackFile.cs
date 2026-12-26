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
        internal const long MaxFilm = 64L << 20;   // a film is streamed from its file, never read whole
        internal const int MaxScenes = 12, MaxSceneTextures = 8;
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
        // 0.14.0 (the owner, 2026-12-26: "a real start menu ... at random 3 dif scene get choose 1 during start"): a pack may list several
        // "scenes"; one is drawn at random at each start of the game and its fields win over the pack's own. A background may be a film
        // (backgroundVideo), and the pack's own pictures may take the place of a scene bundle's (sceneTextures: material slot -> file)
        internal string BackgroundVideo, SceneName = "";
        internal bool SkipIntro;   // Valheim's intro film before the menu is left out (the owner, 2026-12-26: "please skip the cut scene")
        internal int SceneIndex = -1, SceneCount;
        internal readonly Dictionary<string, string> SceneTextures = new Dictionary<string, string>(StringComparer.Ordinal);
        internal readonly Dictionary<string, float> SceneValues = new Dictionary<string, float>(StringComparer.Ordinal);   // material number -> value (a shader's brightness, its ripple)
        // the replacement scene (0.13.0, the scene-API page): a piece list (scene.json, .blueprint, .vbuild) and/or an asset bundle, placed with
        // its origin at Valheim's character spot moved by SceneOffset (metres) and turned by SceneYaw (degrees); camera spots the pack names
        // win over the scene file's own
        internal string Scene, SceneBundle, ScenePrefab = "";
        internal float[] SceneOffset = { 0f, 0f, 0f };
        internal float SceneYaw;
        internal bool SceneOcclusion = true;   // false: the menu camera's corner shadows are off (a surround made of pictures has seams, not corners)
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
            p.DrawScene(j, path, log);
            p.TitleText = Text(j["titleText"], 60);
            p.TitleImage = p.FileOf(j["titleImage"], "titleImage", new[] { ".png", ".jpg", ".jpeg" }, MaxPicture, log);
            p.Background = p.FileOf(j["background"], "background", new[] { ".png", ".jpg", ".jpeg" }, MaxPicture, log);
            p.BackgroundVideo = p.FileOf(j["backgroundVideo"], "backgroundVideo", new[] { ".webm" }, MaxFilm, log);
            p.SkipIntro = j["skipIntro"] != null && j["skipIntro"].Type == JTokenType.Boolean && (bool)j["skipIntro"];
            p.LoadingScreen = p.FileOf(j["loadingScreen"], "loadingScreen", new[] { ".png", ".jpg", ".jpeg" }, MaxPicture, log);
            p.Music = p.FileOf(j["music"], "music", new[] { ".ogg" }, MaxMusic, log);
            p.Scene = p.FileOf(j["scene"], "scene", new[] { ".json", ".blueprint", ".vbuild" }, MaxScene, log);
            p.SceneBundle = p.FileOf(j["sceneBundle"], "sceneBundle", new[] { ".bundle", ".assets", ".unity3d", "" }, MaxBundle, log);
            p.ScenePrefab = Text(j["scenePrefab"], 100);
            if (j["sceneTextures"] is JObject textures)
                foreach (JProperty t in textures.Properties().Take(MaxSceneTextures))
                {
                    string slot = Text(t.Name, 60), f = p.FileOf(t.Value, "sceneTextures", new[] { ".png", ".jpg", ".jpeg" }, MaxPicture, log);
                    if (slot.Length > 0 && f != null) p.SceneTextures[slot] = f;
                }
            if (j["sceneValues"] is JObject values)
                foreach (JProperty v in values.Properties().Take(MaxSceneTextures))
                {
                    string slot = Text(v.Name, 60);
                    if (slot.Length > 0 && (v.Value.Type == JTokenType.Float || v.Value.Type == JTokenType.Integer)) p.SceneValues[slot] = (float)v.Value;
                    else log($"menu pack: sceneValues \"{slot}\" is not a number: ignored");
                }
            p.SceneOffset = SceneSpot.Floats(j["sceneOffset"], 3) ?? p.SceneOffset;
            p.SceneOcclusion = !(j["sceneOcclusion"] != null && j["sceneOcclusion"].Type == JTokenType.Boolean && !(bool)j["sceneOcclusion"]);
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
            log($"menu pack \"{p.Name}\" from {p.Folder}: {(p.SceneIndex >= 0 ? $"scene \"{p.SceneName}\" ({p.SceneIndex + 1} of {p.SceneCount}, drawn at random), " : "")}title {(p.TitleImage != null ? "picture" : p.TitleText.Length > 0 ? "text" : "Valheim's")}, background {(p.BackgroundVideo != null ? "film" : p.Background != null ? "yes" : "no")}, " +
                $"loading screen {(p.LoadingScreen != null ? "yes" : "no")}, music {(p.Music != null ? "yes" : "no")}, scene {(p.Scene != null ? Path.GetFileName(p.Scene) : "no")}, " +
                $"scene bundle {(p.SceneBundle != null ? Path.GetFileName(p.SceneBundle) : "no")}, {p.HideButtons.Count} button(s) hidden, Valheim's intro {(p.SkipIntro ? "skipped" : "as the player has it")}, {p.SplashCards.Count} splash card(s)");
            return p;
        }

        // one of the pack's "scenes", its fields written over the pack's own (title, background, film, loading screen, music, 3D scene, camera
        // spots, splash cards). Drawn ONCE for the whole start of the game, whoever reads the pack first: the splash (its own assembly) and the
        // menu read it apart from each other and must agree, and so must every return to the menu. An AppDomain slot is what the two share.
        // An older VikingOS does not know "scenes" and shows the pack's own fields, so a pack should name a background beside them.
        internal static Func<int, int> Draw = n => new System.Random(Guid.NewGuid().GetHashCode()).Next(n);

        private void DrawScene(JObject j, string path, Action<string> log)
        {
            JObject[] scenes = j["scenes"] is JArray all ? all.OfType<JObject>().Take(MaxScenes).ToArray() : new JObject[0];
            if (j["scenes"] != null && scenes.Length == 0) log("menu pack: \"scenes\" holds no scene: the pack's own fields");
            if (scenes.Length == 0) return;
            string key = "VikingOS.MenuPack.Scene:" + Path.GetFullPath(path);
            int i = AppDomain.CurrentDomain.GetData(key) is int had ? had : -1;
            if (i < 0 || i >= scenes.Length)
            {
                i = Math.Max(0, Math.Min(scenes.Length - 1, Draw(scenes.Length)));
                AppDomain.CurrentDomain.SetData(key, i);
            }
            SceneIndex = i; SceneCount = scenes.Length;
            SceneName = Text(scenes[i]["name"], 60);
            foreach (JProperty f in scenes[i].Properties())
                if (f.Name != "name" && f.Name != "apiVersion" && f.Name != "scenes" && f.Name != "hideButtons") j[f.Name] = f.Value.DeepClone();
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

        // a picture as a plain texture for a scene bundle's material; read again after the start scene is left (Unity drops it with the scene)
        internal static Texture2D LoadTexture(string path, Action<string> log)
        {
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "VikingOS menu pack " + Path.GetFileName(path) };
                if (Art.LoadImage != null && (bool)Art.LoadImage.Invoke(null, new object[] { tex, File.ReadAllBytes(path), true })) return tex;
                UnityEngine.Object.Destroy(tex);
                log($"menu pack: {Path.GetFileName(path)} could not be read as a picture: ignored");
            }
            catch (Exception e) { log($"menu pack: {Path.GetFileName(path)}: {e.Message}"); }
            return null;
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
