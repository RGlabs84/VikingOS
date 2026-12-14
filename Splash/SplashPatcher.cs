// VikingOS.Splash: the boot splash of VikingOS's menu pack (0.13.0). Built from VALtimaOnline's splash patcher (2026-10), cut loose from
// VALtima: no film, no credits card, no Valheim art taken or shown. What it does, from the owner's answers on the main-menu API page:
//   - "A Thorium Wubarrk Production" for two seconds before Valheim's own start-up logos, as VikingOS's example of a splash card, while the
//     player's setting "9 - Main Menu / Studio Card On Start" is on;
//   - a menu pack's own cards (splashCards, up to four) after it, the same way;
//   - a menu pack's loading-screen picture behind Valheim's progress bar, where Valheim's game logo was.
// Valheim's own studio logos are never touched. Nothing here may stop the game starting: every step is in a try/catch, and a failure leaves
// Valheim's own splash running.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BarrkUI.MenuPack;
using BepInEx.Logging;
using Mono.Cecil;
using Mono.Cecil.Cil;
using UnityEngine;
using UnityEngine.UI;

namespace VikingOS.Splash
{
    // THE PATCHER: one call at the end of SceneLoader.Awake (1.0.32 decompile, SceneLoader.cs:61-72: Awake hides the three logos, Start runs the
    // sequence that shows them) to Hook.OnAwake(this). Nothing else in the game is changed, and nothing at all when SceneLoader or its Awake is
    // missing. It uses Mono.Cecil only: no Unity type may load during the preload (VALtima's walks 41-43, 2026-10-09: a Unity module loaded by a
    // patcher's reflection stopped EVERY plugin loading), so its own method is found by Cecil in this DLL's file, never by typeof(Hook).
    public static class SplashPatcher
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Splash");

        public static IEnumerable<string> TargetDLLs { get; } = new[] { "assembly_valheim.dll" };

        public static void Patch(AssemblyDefinition assembly)
        {
            try
            {
                TypeDefinition loader = assembly.MainModule.GetType("SceneLoader");
                MethodDefinition awake = loader?.Methods.FirstOrDefault(m => m.Name == "Awake" && !m.HasParameters && !m.IsStatic);
                if (awake == null || !awake.HasBody) { Log.LogWarning("SceneLoader.Awake not found: Valheim's splash is left as it is"); return; }
                ModuleDefinition own = ModuleDefinition.ReadModule(typeof(SplashPatcher).Assembly.Location);
                MethodDefinition hookDef = own.GetType("VikingOS.Splash.Hook")?.Methods.FirstOrDefault(m => m.Name == "OnAwake");
                if (hookDef == null) { Log.LogWarning("VikingOS.Splash.Hook.OnAwake not found in this DLL: Valheim's splash is left as it is"); return; }
                MethodReference hook = assembly.MainModule.ImportReference(hookDef);
                ILProcessor il = awake.Body.GetILProcessor();
                List<Instruction> rets = awake.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList();
                foreach (Instruction ret in rets)
                {
                    // the call goes in front of each return; a jump that pointed at the return now points at the call
                    Instruction load = il.Create(OpCodes.Ldarg_0);
                    il.InsertBefore(ret, load);
                    il.InsertBefore(ret, il.Create(OpCodes.Call, hook));
                    foreach (Instruction ins in awake.Body.Instructions)
                        if (ins.Operand == ret && ins != load) ins.Operand = load;
                    foreach (ExceptionHandler h in awake.Body.ExceptionHandlers)
                    { if (h.TryEnd == ret) h.TryEnd = load; if (h.HandlerEnd == ret) h.HandlerEnd = load; }
                }
                Log.LogInfo($"SceneLoader.Awake calls VikingOS.Splash ({rets.Count} return(s))");
            }
            catch (Exception e) { Log.LogError("the patch failed; Valheim's splash is left as it is: " + e); }
        }
    }

    // THE HOOK, in the boot scene, before any plugin has loaded
    public static class Hook
    {
        internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Splash");
        private static bool s_done;

        public static void OnAwake(MonoBehaviour loader)
        {
            if (s_done || loader == null) return;
            s_done = true;
            try
            {
                if (Application.isBatchMode) { Log.LogInfo("batch mode: no splash cards"); return; }
                string cfg = Path.Combine(BepInEx.Paths.ConfigPath, "wubarrk.VikingOS.cfg");
                bool usePack = !"false".Equals(MenuPackFile.CfgValue(cfg, MenuPackFile.KeyUse, "true"), StringComparison.OrdinalIgnoreCase);
                bool card = !"false".Equals(MenuPackFile.CfgValue(cfg, MenuPackFile.KeyCard, "true"), StringComparison.OrdinalIgnoreCase);
                MenuPackFile pack = usePack ? MenuPackFile.Find(BepInEx.Paths.ConfigPath, BepInEx.Paths.PluginPath, s => Log.LogInfo(s)) : null;

                var cards = new List<KeyValuePair<string, Sprite>>();
                if (card)
                {
                    Sprite s = MenuPackFile.LoadSprite(Embedded("thorium-wubarrk-production.jpg"), "thorium-wubarrk-production.jpg", true, x => Log.LogInfo(x));
                    if (s != null) cards.Add(new KeyValuePair<string, Sprite>("A Thorium Wubarrk Production", s));
                }
                if (pack != null)
                    foreach (string f in pack.SplashCards)
                    {
                        Sprite s = MenuPackFile.LoadSprite(f, true, x => Log.LogInfo(x));
                        if (s != null) cards.Add(new KeyValuePair<string, Sprite>(Path.GetFileName(f), s));
                    }
                Log.LogInfo($"studio card {(card ? "on" : "off")}, menu pack {(pack != null ? "\"" + pack.Name + "\"" : usePack ? "none found" : "off")}: {cards.Count} card(s) before Valheim's logos");

                if (pack?.LoadingScreen != null) LoadingArt(loader, MenuPackFile.LoadSprite(pack.LoadingScreen, true, x => Log.LogInfo(x)));
                if (cards.Count > 0) Cards.Begin(cards, loader);
            }
            catch (Exception e) { Log.LogError("the splash failed; Valheim's own runs: " + e); }
        }

        private static byte[] Embedded(string name)
        {
            using (Stream s = typeof(Hook).Assembly.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                var bytes = new byte[s.Length];
                int read = 0;
                while (read < bytes.Length) { int n = s.Read(bytes, read, bytes.Length - read); if (n <= 0) break; read += n; }
                return read == bytes.Length ? bytes : null;
            }
        }

        // the pack's picture fills the screen under Valheim's progress bar while its game logo is up (the logo's own images are switched off)
        private static void LoadingArt(MonoBehaviour loader, Sprite art)
        {
            if (art == null) return;
            try
            {
                var logo = loader.GetType().GetField("gameLogo", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(loader) as GameObject;
                Transform parent = logo != null ? logo.transform.parent : null;
                if (logo == null || parent == null) { Log.LogInfo("SceneLoader's game logo not found: the progress bar keeps Valheim's look"); return; }
                foreach (Graphic g in logo.GetComponentsInChildren<Graphic>(true)) g.enabled = false;
                var holder = new GameObject("VikingOS splash art", typeof(RectTransform));
                holder.transform.SetParent(parent, false);
                holder.transform.SetSiblingIndex(logo.transform.GetSiblingIndex());
                var rt = (RectTransform)holder.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                var black = holder.AddComponent<Image>(); black.color = Color.black; black.raycastTarget = false;
                var frame = new GameObject("Art", typeof(RectTransform));
                frame.transform.SetParent(holder.transform, false);
                var img = frame.AddComponent<Image>(); img.sprite = art; img.raycastTarget = false;
                var fit = frame.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)art.texture.width / art.texture.height;
                logo.AddComponent<Follow>().Target = holder;
                holder.SetActive(logo.activeInHierarchy);
                Log.LogInfo($"the pack's loading picture ({art.texture.width}x{art.texture.height}) is behind the progress bar");
            }
            catch (Exception e) { Log.LogError("the loading picture failed; Valheim's logo stays: " + e); }
        }

        // the client test (VOS_SPLASH_SHOTS set) takes one picture of each card at full strength, and of the loading picture
        internal static void Shot(string name)
        {
            string dir = Environment.GetEnvironmentVariable("VOS_SPLASH_SHOTS");
            if (string.IsNullOrEmpty(dir)) return;
            try
            {
                MethodInfo m = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule")?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
                m?.Invoke(null, new object[] { Path.Combine(dir, name) });
                Log.LogInfo($"picture {name} at {Time.realtimeSinceStartup:0.00} s");
            }
            catch (Exception e) { Log.LogInfo("picture " + name + ": " + e.Message); }
        }
    }

    // the loading picture is up exactly while Valheim's game logo is
    public sealed class Follow : MonoBehaviour
    {
        public GameObject Target;
        private float _shotAt = -1f;
        private void OnEnable() { if (Target != null) Target.SetActive(true); _shotAt = Time.realtimeSinceStartup + 0.5f; }
        private void OnDisable() { if (Target != null) Target.SetActive(false); }
        private void Update() { if (_shotAt > 0f && Time.realtimeSinceStartup >= _shotAt) { _shotAt = -1f; Hook.Shot("splash-loading.png"); } }
    }

    // THE CARDS: each fades in (0.5 s), holds 2 s, fades out (0.5 s), the timing of Valheim's own logos. SceneLoader is held (its component off)
    // until the last card starts to fade out, so Valheim's sequence then starts beneath it. A click or a key skips to that fade-out.
    public sealed class Cards : MonoBehaviour
    {
        internal const float FadeIn = 0.5f, Hold = 2f, FadeOut = 0.5f;
        private List<KeyValuePair<string, Sprite>> _cards;
        private Image _image;
        private CanvasGroup _group;
        private Behaviour _loader;
        private int _index;
        private float _began;
        private bool _shot, _released;

        internal static void Begin(List<KeyValuePair<string, Sprite>> cards, Behaviour loader)
        {
            GameObject go = null;
            try
            {
                go = new GameObject("VikingOS splash cards");
                DontDestroyOnLoad(go);
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32760;   // over the boot scene's own layers
                var group = go.AddComponent<CanvasGroup>();
                group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
                var black = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
                black.transform.SetParent(go.transform, false);
                Stretch(black.rectTransform);
                black.color = Color.black; black.raycastTarget = false;
                var img = new GameObject("Card", typeof(RectTransform)).AddComponent<Image>();
                img.transform.SetParent(black.transform, false);
                Stretch(img.rectTransform);
                img.raycastTarget = false;
                img.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;   // the whole card, black beside it
                var me = go.AddComponent<Cards>();
                me._cards = cards; me._image = img; me._group = group; me._loader = loader;
                me.Show(0);
                if (loader != null) loader.enabled = false;   // last: a failure above leaves Valheim's boot running
                Hook.Log.LogInfo($"cards up at {Time.realtimeSinceStartup:0.00} s ({Screen.width}x{Screen.height}): {string.Join(", ", cards.Select(c => c.Key).ToArray())}; SceneLoader held until the last fades");
            }
            catch (Exception e)
            {
                Hook.Log.LogError("the cards failed; Valheim's own splash runs: " + e);
                if (loader != null) loader.enabled = true;
                if (go != null) Destroy(go);
            }
        }

        private static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        private void Show(int i)
        {
            _index = i; _began = Time.realtimeSinceStartup; _shot = false;
            Sprite s = _cards[i].Value;
            _image.sprite = s;
            _image.GetComponent<AspectRatioFitter>().aspectRatio = (float)s.texture.width / s.texture.height;
        }

        private void Update()
        {
            try
            {
                float t = Time.realtimeSinceStartup - _began;
                bool last = _index == _cards.Count - 1;
                if (t > FadeIn && t < FadeIn + Hold && (Input.anyKeyDown || Input.GetMouseButtonDown(0))) { _began -= FadeIn + Hold - t; t = FadeIn + Hold; }
                if (!_shot && t >= FadeIn + 1f) { _shot = true; Hook.Shot($"splash-card-{_index + 1}.png"); }
                if (last && !_released && t >= FadeIn + Hold) Release(t);
                if (t >= FadeIn + Hold + FadeOut)
                {
                    if (!last) { Show(_index + 1); return; }
                    Hook.Log.LogInfo($"cards done at {Time.realtimeSinceStartup:0.00} s");
                    Destroy(gameObject);
                    return;
                }
                // between two cards the black stays and only the card fades; after the last, the whole overlay fades and Valheim's logo shows
                float a = t < FadeIn ? t / FadeIn : t < FadeIn + Hold ? 1f : 1f - (t - FadeIn - Hold) / FadeOut;
                if (last && t >= FadeIn + Hold) _group.alpha = a;
                else { _group.alpha = 1f; _image.color = new Color(1f, 1f, 1f, a); }
            }
            catch (Exception e) { Release(0f); Hook.Log.LogError("the cards stopped; Valheim's own splash runs: " + e); Destroy(gameObject); }
        }

        private void Release(float t)
        {
            if (_released) return;
            _released = true;
            if (_loader != null) _loader.enabled = true;
            Hook.Log.LogInfo($"SceneLoader released at {Time.realtimeSinceStartup:0.00} s");
        }

        private void OnDestroy() { if (!_released && _loader != null) _loader.enabled = true; }
    }
}
