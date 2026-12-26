// VikingOS's MENU PACK in the game (0.13.0): applies a pack's title, background, hidden buttons and music to Valheim's main menu, and its
// picture to the loading screens. The pack's rules and its reader are MenuPackFile.cs; the boot splash before the menu is VikingOS.Splash.dll
// (Splash/). Every piece is applied on its own inside its own try/catch: a piece that fails leaves Valheim's own in its place, one log line.
// Client-only: nothing here affects the world or another player (hard rule 3 does not apply); the two settings are the player's own.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BarrkUI.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.Video;

namespace BarrkUI.MenuPack
{
    internal static class MainMenuPack
    {
        // what was applied, for the log and the client test's phase MM
        internal static MenuPackFile Pack;
        internal static bool Looked, TitleApplied, BackgroundApplied, HudLoadingApplied, MenuLoadingApplied;
        internal static string MusicApplied = "";
        internal static readonly List<string> Hidden = new List<string>();
        internal const string TitleName = "VikingOS pack title", BackgroundName = "VikingOS pack background", MenuLoadingName = "VikingOS pack loading";

        private static void Log(string s) => Plugin.Log.LogInfo("[menu pack] " + s);

        internal static MenuPackFile Current()
        {
            if (Looked) return Pack;
            Looked = true;
            if (ConfigManager.menuPackUse != null && !ConfigManager.menuPackUse.Value) { Log("Use Menu Pack is off: Valheim's own menu"); return null; }
            try { Pack = MenuPackFile.Find(BepInEx.Paths.ConfigPath, BepInEx.Paths.PluginPath, Log); }
            catch (Exception e) { Plugin.Log.LogWarning("[menu pack] " + e.Message); Pack = null; }
            if (Pack == null) Log("no menu pack: Valheim's own menu");
            return Pack;
        }

        [HarmonyPatch(typeof(FejdStartup), "SetupGui")]
        [HarmonyPriority(Priority.Last)]
        internal static class SetupGuiPatch
        {
            // A FINALIZER, not a postfix: a postfix is skipped when another mod's before it throws; this runs all the same, and ends
            // FastLink's error there so the rest of the start screen goes on (StartScreenGuard.cs).
            private static Exception Finalizer(FejdStartup __instance, Exception __exception)
            {
                EarlyLanguage.Settle();
                Apply(__instance);
                return StartScreenGuard.Contain(__exception, s => Plugin.Log.LogWarning("[start screen] " + s));
            }

            private static void Apply(FejdStartup fs)
            {
                MenuPackFile p = Current();
                if (p == null || fs == null) return;
                Piece("intro", () => Intro(p));
                Piece("title", () => Title(fs, p));
                Piece("background", () => Background(fs, p));
                Piece("hidden buttons", () => Hide(fs, p));
                Piece("music", () => { if (p.Music != null) fs.StartCoroutine(Music(p.Music)); });
            }
        }

        // Valheim plays its intro film before the menu at every start of the game (1.0.32 FejdStartup.TryPlayIntroCinematic, :473-508), unless the
        // player switched that off. A pack may ask for the menu at once (0.14.0): the start scene's own switch for it is turned off for this visit,
        // so Valheim takes its own "no intro" way. The player's saved setting is not touched, and Cinematics still plays the film. Done from here
        // (SetupGui runs inside FejdStartup.Start, before the intro is tried), not by a patch on TryPlayIntroCinematic: that method only makes its
        // coroutine, so Mono copies it into Start and a patch on it is never called (run menu-065424).
        internal static bool IntroSkipped;
        private static void Intro(MenuPackFile p)
        {
            if (!p.SkipIntro || CinematicsManager.s_instance == null || !CinematicsManager.s_instance.m_introOnStartup) return;
            CinematicsManager.s_instance.m_introOnStartup = false;
            IntroSkipped = true;
            Log("Valheim's intro film is skipped (the pack asks for it; it is still under Cinematics)");
        }

        private static void Piece(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { Plugin.Log.LogWarning($"[menu pack] the {what} failed, Valheim's own stays: {e.Message}"); }
        }

        // ---- the title, where Valheim's logo was
        private static void Title(FejdStartup fs, MenuPackFile p)
        {
            Sprite pic = p.TitleImage != null ? MenuPackFile.LoadSprite(p.TitleImage, true, Log) : null;
            if (pic == null && p.TitleText.Length == 0) return;
            Transform menu = fs.m_mainMenu.transform;
            if (menu.Find(TitleName) != null) return;
            Transform logo = menu.Find("Logo");
            if (logo != null) logo.gameObject.SetActive(false);
            var go = new GameObject(TitleName, typeof(RectTransform));
            go.transform.SetParent(menu, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -40f);
            if (pic != null)
            {
                // at most 800 x 300 canvas units (the canvas is 1080 tall whatever the screen), at the picture's own shape
                float aspect = (float)pic.texture.width / pic.texture.height;
                float w = Mathf.Min(800f, 300f * aspect);
                rt.sizeDelta = new Vector2(w, w / aspect);
                var img = go.AddComponent<Image>();
                img.sprite = pic; img.preserveAspect = true; img.raycastTarget = false;
            }
            else
            {
                rt.sizeDelta = new Vector2(1400f, 160f);
                TMP_Text model = fs.m_menuList != null ? fs.m_menuList.GetComponentInChildren<TMP_Text>(true) : null;
                var t = go.AddComponent<TextMeshProUGUI>();
                if (model != null) { t.font = model.font; t.fontSharedMaterial = model.fontSharedMaterial; }
                t.text = p.TitleText; t.fontSize = 96f; t.color = new Color(0.96f, 0.80f, 0.42f);
                t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
                t.outlineWidth = 0.18f; t.outlineColor = new Color32(30, 18, 6, 230);
            }
            TitleApplied = true;
            Log($"title: {(pic != null ? "the pack's picture" : "\"" + p.TitleText + "\"")}; Valheim's logo {(logo != null ? "hidden" : "not found (left as it is)")}");
        }

        // ---- the background: a picture or a film behind the menu, up exactly while the main menu is (not on the character or world screens)
        private static void Background(FejdStartup fs, MenuPackFile p)
        {
            if (p.Background == null && p.BackgroundVideo == null) return;
            Sprite pic = p.Background != null ? MenuPackFile.LoadSprite(p.Background, false, Log) : null;
            Transform menu = fs.m_mainMenu.transform, parent = menu.parent;
            if ((pic == null && p.BackgroundVideo == null) || parent == null || parent.Find(BackgroundName) != null) return;
            var go = new GameObject(BackgroundName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.SetSiblingIndex(menu.GetSiblingIndex());   // just under the menu
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.AddComponent<Image>().color = Color.black;
            go.GetComponent<Image>().raycastTarget = false;
            if (pic != null)
            {
                var art = new GameObject("Art", typeof(RectTransform));
                art.transform.SetParent(go.transform, false);
                var img = art.AddComponent<Image>();
                img.sprite = pic; img.raycastTarget = false;
                var fit = art.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;   // fills the screen; another shape crops its edges, never squashes
                fit.aspectRatio = (float)pic.texture.width / pic.texture.height;
            }
            if (p.BackgroundVideo != null) Piece("film", () => Film.Add(go.transform, p.BackgroundVideo));
            fs.m_mainMenu.AddComponent<Follow>().Target = go;
            go.SetActive(fs.m_mainMenu.activeInHierarchy);
            BackgroundApplied = true;
            Log($"background: {(pic != null ? $"{Path.GetFileName(p.Background)} ({pic.texture.width}x{pic.texture.height})" : "no still picture")}" +
                $"{(p.BackgroundVideo != null ? $", film {Path.GetFileName(p.BackgroundVideo)}" : "")} under {parent.name}");
        }

        // A film as the background (0.14.0): Valheim's own way of playing one (Unity's VideoPlayer, as its cinematics use), looped, without sound
        // (the menu's music goes on), streamed from the pack's file. It lies over the still picture and shows only once its first frame is there,
        // so the still covers the start, and stays when the film cannot be played on this computer. It stops while the main menu is not up.
        internal sealed class Film : MonoBehaviour
        {
            internal static string State = "";                              // for the log and the client test's phase MM
            internal static long Frames;
            private VideoPlayer _player;
            private RawImage _image;
            private AspectRatioFitter _fit;
            private RenderTexture _rt;
            private string _file;

            internal static void Add(Transform parent, string file)
            {
                var go = new GameObject("Film", typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var f = go.AddComponent<Film>();
                f._file = file;
                f._image = go.AddComponent<RawImage>(); f._image.raycastTarget = false; f._image.enabled = false;
                f._fit = go.AddComponent<AspectRatioFitter>(); f._fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                VideoPlayer v = f._player = go.AddComponent<VideoPlayer>();
                v.playOnAwake = false; v.isLooping = true; v.skipOnDrop = true; v.waitForFirstFrame = true;
                v.audioOutputMode = VideoAudioOutputMode.None;
                v.renderMode = VideoRenderMode.RenderTexture;
                v.source = VideoSource.Url; v.url = file;
                v.errorReceived += (s, why) => { State = "failed"; f._image.enabled = false; Log($"film: {Path.GetFileName(file)} cannot be played here ({why}): the still picture stays"); };
                v.prepareCompleted += f.Ready;
                State = "preparing";
                if (f.isActiveAndEnabled) f.OnEnable();
            }

            private void Ready(VideoPlayer v)
            {
                int w = Mathf.Clamp((int)v.width, 16, 4096), h = Mathf.Clamp((int)v.height, 16, 4096);
                if (_rt == null)
                {
                    _rt = new RenderTexture(w, h, 0) { name = "VikingOS menu film" };
                    _fit.aspectRatio = (float)w / h;
                    Log($"film: {Path.GetFileName(_file)} ({w}x{h}, {v.length:0.0} s at {v.frameRate:0.#} frames a second) plays behind the menu");
                }
                v.targetTexture = _rt; _image.texture = _rt;
                v.Play();
                State = "playing";
            }

            private void OnEnable() { if (_player != null && State != "failed") { if (_player.isPrepared) Ready(_player); else _player.Prepare(); } }
            private void OnDisable() { if (_image != null) _image.enabled = false; }
            private void Update()
            {
                if (_player == null || !_player.isPlaying || _player.frame <= 0) return;
                Frames = _player.frame;
                if (!_image.enabled) _image.enabled = true;                  // from the first frame on: never a black screen before it
            }
            private void OnDestroy() { if (_rt != null) { _rt.Release(); Destroy(_rt); } }
        }

        internal sealed class Follow : MonoBehaviour
        {
            internal GameObject Target;
            private void OnEnable() { if (Target != null) Target.SetActive(true); }
            private void OnDisable() { if (Target != null) Target.SetActive(false); }
        }

        // ---- hidden buttons, told apart by their click, never by name or order; kept hidden (Valheim shows some again later)
        private static void Hide(FejdStartup fs, MenuPackFile p)
        {
            if (p.HideButtons.Count == 0) return;
            var keep = fs.gameObject.GetComponent<KeepHidden>() ?? fs.gameObject.AddComponent<KeepHidden>();
            keep.Objects.Clear();
            Hidden.Clear();
            foreach (string key in p.HideButtons)
            {
                string how = MenuPackFile.Hideable[key];
                GameObject go = null;
                if (how.StartsWith("field:"))
                    go = AccessTools.Field(typeof(FejdStartup), how.Substring(6))?.GetValue(fs) as GameObject;
                else if (fs.m_menuList != null)
                    go = fs.m_menuList.GetComponentsInChildren<Button>(true).FirstOrDefault(b => Click(b) == how)?.gameObject;
                if (go == null) { Log($"hide \"{key}\": not on this menu (left as it is)"); continue; }
                go.SetActive(false);
                keep.Objects.Add(go);
                Hidden.Add(key);
            }
            Log($"hidden: {(Hidden.Count > 0 ? string.Join(", ", Hidden.ToArray()) : "none")}");
        }

        internal static string Click(Button b)
        {
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
            {
                string m = b.onClick.GetPersistentMethodName(i);
                if (!string.IsNullOrEmpty(m)) return m;
            }
            return "";
        }

        internal sealed class KeepHidden : MonoBehaviour
        {
            internal readonly List<GameObject> Objects = new List<GameObject>();
            private float _next;
            private void Update()
            {
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 0.5f;
                foreach (GameObject go in Objects) if (go != null && go.activeSelf) go.SetActive(false);
            }
        }

        // ---- music: the pack's .ogg takes the place of Valheim's "menu" track, so it plays with Valheim's own fade, mixer and music volume
        private static IEnumerator Music(string path)
        {
            if (MusicMan.instance == null) yield break;
            MusicMan.NamedMusic menu = MusicMan.instance.m_music.FirstOrDefault(m => m.m_name == "menu");
            if (menu == null) { Log("music: Valheim has no \"menu\" track to replace (left as it is)"); yield break; }
            using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS))
            {
                yield return req.SendWebRequest();
                AudioClip clip = null;
                try { if (req.result == UnityWebRequest.Result.Success) clip = DownloadHandlerAudioClip.GetContent(req); }
                catch (Exception e) { Log("music: " + e.Message); }
                if (clip == null || clip.length <= 0f) { Log($"music: {Path.GetFileName(path)} could not be read as Ogg Vorbis ({req.error}): Valheim's own"); yield break; }
                clip.name = "VikingOS menu pack " + Path.GetFileName(path);
                clip.hideFlags = HideFlags.HideAndDontSave;
                menu.m_clips = new[] { clip };
                menu.m_loop = true;
                menu.m_savedPlaybackPos = 0;   // a resume point of Valheim's track can be past the end of the pack's
                MusicApplied = clip.name;
                // Valheim's "menu" track is already playing: MusicMan.StartMusic returns at once for the track that is current (1.0.32
                // MusicMan.cs:548-551), so a Reset + TriggerMusic only faded it out, and the restart could then be held off by the
                // non-continuous-music timer (the new-features run 20261213-212753: "MenuMusic", not playing). The pack's clip goes onto
                // Valheim's own music source in its place, at once; MusicMan's own fade and volume go on applying to it.
                AudioSource src = MusicMan.instance.m_musicSource;
                if (FejdStartup.instance != null && src != null && MusicMan.instance.GetCurrentMusic() == "menu")
                {
                    src.clip = clip;
                    src.loop = true;
                    src.timeSamples = 0;
                    src.Play();
                }
                else if (FejdStartup.instance != null) MusicMan.instance.TriggerMusic("menu");
                Log($"music: {Path.GetFileName(path)} ({clip.length:0.0} s) plays as the menu's music");
            }
        }

        // ---- the loading screens: the Hud's (a world loading, a respawn) and the menu's overlay as a world starts
        [HarmonyPatch(typeof(Hud), "Awake")]
        internal static class HudPatch
        {
            private static void Postfix(Hud __instance)
            {
                MenuPackFile p = Current();
                if (p?.LoadingScreen == null || __instance?.m_loadingImage == null) return;
                Piece("loading screen", () =>
                {
                    Sprite pic = MenuPackFile.LoadSprite(p.LoadingScreen, true, Log);
                    if (pic == null) return;
                    Image img = __instance.m_loadingImage;
                    Color was = img.color;
                    Fill(img, pic);
                    img.color = new Color(1f, 1f, 1f, was.a);   // Valheim tints its picture blue; a pack's art shows its own colours
                    HudLoadingApplied = true;
                    Log($"loading screen: {Path.GetFileName(p.LoadingScreen)} on the Hud's {img.name} (its tint {was} dropped)");
                });
            }
        }

        [HarmonyPatch(typeof(FejdStartup), "Awake")]
        internal static class MenuLoadingPatch
        {
            private static void Postfix(FejdStartup __instance)
            {
                MenuPackFile p = Current();
                if (p?.LoadingScreen == null || __instance?.m_loading == null) return;
                Piece("menu's loading overlay", () =>
                {
                    if (!(__instance.m_loading.transform is RectTransform overlay)) return;
                    if (overlay.anchorMin != Vector2.zero || overlay.anchorMax != Vector2.one) { Log("the menu's loading overlay is a box, not the screen: Valheim's own"); return; }
                    Sprite pic = MenuPackFile.LoadSprite(p.LoadingScreen, true, Log);
                    if (pic == null || overlay.Find(MenuLoadingName) != null) return;
                    var go = new GameObject(MenuLoadingName, typeof(RectTransform), typeof(Image)) { layer = __instance.m_loading.layer };
                    var rt = (RectTransform)go.transform;
                    rt.SetParent(overlay, false);
                    rt.SetAsFirstSibling();
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                    Image img = go.GetComponent<Image>();
                    img.raycastTarget = false;
                    Fill(img, pic);
                    MenuLoadingApplied = true;
                    Log("the menu's loading overlay shows the pack's picture behind its text");
                });
            }
        }

        private static void Fill(Image img, Sprite pic)
        {
            img.sprite = pic; img.overrideSprite = null; img.type = Image.Type.Simple; img.preserveAspect = false; img.enabled = true;
            var fit = img.GetComponent<AspectRatioFitter>() ?? img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = (float)pic.texture.width / pic.texture.height;
        }
    }
}
