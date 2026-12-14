// VOSAutoTest, phase SH: the HUD widgets' text shadow as it ships (0.13.0, the owner: "Ship B only"): the shadow drawn once into a cached
// texture (UI/HudWidgets.cs). Three backgrounds - bright sky, night, busy grass at midday - shot at the same spot and moment, 1920x1080, with
// the clock, weight and compass rects written to shadow-rects.json; whether the cached texture really holds the text (read back from the
// GPU); and its cost over a fixed stretch with the inventory shut: VikingOS's bytes a frame (the three widgets' sections) and the collections.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BarrkUI;
using BarrkUI.Configuration;
using BarrkUI.UI;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        // a 24-bit BMP of bottom-up rows, as Texture2D.GetPixels32 gives them (the driver does not reference Unity's image-encoding module)
        static byte[] Bmp(Color32[] px, int w, int h)
        {
            int row = (w * 3 + 3) & ~3, size = 54 + row * h;
            var b = new byte[size];
            void I32(int at, int v) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24); }
            b[0] = (byte)'B'; b[1] = (byte)'M'; I32(2, size); I32(10, 54); I32(14, 40); I32(18, w); I32(22, h);
            b[26] = 1; b[28] = 24; I32(34, row * h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color32 c = px[y * w + x]; int at = 54 + y * row + x * 3;
                    b[at] = c.b; b[at + 1] = c.g; b[at + 2] = c.r;
                }
            return b;
        }

        IEnumerator PhaseSH()
        {
            Player p = Player.m_localPlayer;
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            bool clockWas = ConfigManager.hudClock.Value, weightWas = ConfigManager.hudWeight.Value, compassWas = ConfigManager.hudCompass.Value;
            var rects = new List<string>();
            try
            {
                ConfigManager.hudClock.Value = true; ConfigManager.hudWeight.Value = true; ConfigManager.hudCompass.Value = true;
                EnvMan.instance.SetForceEnvironment("Clear");
                EnvMan.instance.m_debugTimeOfDay = true;
                Chat.instance.m_hideTimer = 99f;
                int rendersBefore = HudWidgets.ShadowRenders;

                var backgrounds = new[] { (Name: "bright", Time: 0.5f, Pitch: -40f), (Name: "night", Time: 0.0f, Pitch: 0f), (Name: "grass", Time: 0.5f, Pitch: 35f) };
                foreach (var bg in backgrounds)
                {
                    EnvMan.instance.m_debugTime = bg.Time;
                    p.m_lookPitch = bg.Pitch;
                    yield return Sec(2.5f);
                    yield return new WaitForEndOfFrame();
                    rects.Add(string.Format(IC, "{{\"shot\":\"SH-{0}\",\"clock\":[{1:0},{2:0},{3:0},{4:0}],\"weight\":[{5:0},{6:0},{7:0},{8:0}],\"compass\":[{9:0},{10:0},{11:0},{12:0}]}}",
                        bg.Name,
                        HudWidgets.LastClockRect.x, HudWidgets.LastClockRect.y, HudWidgets.LastClockRect.width, HudWidgets.LastClockRect.height,
                        HudWidgets.LastWeightRect.x, HudWidgets.LastWeightRect.y, HudWidgets.LastWeightRect.width, HudWidgets.LastWeightRect.height,
                        HudWidgets.LastCompassRect.x, HudWidgets.LastCompassRect.y, HudWidgets.LastCompassRect.width, HudWidgets.LastCompassRect.height));
                    yield return Shot("SH-" + bg.Name);
                }
                try { File.WriteAllText(Path.Combine(Out, "shadow-rects.json"), "[" + string.Join(",\n", rects) + "]\n"); } catch (Exception e) { Log("shadow-rects.json not written: " + e.Message); }
                Check(HudWidgets.ShadowRenders > rendersBefore, "SH1 the HUD's text shadows are the cached kind (drawn into textures, the only way now)", $"{HudWidgets.ShadowRenders - rendersBefore} line(s) drawn into a texture over the three backgrounds; {HudWidgets.ShadowBuilds} texture(s) made this session");

                // the cached texture holds the text (read back from the GPU)
                yield return new WaitForEndOfFrame();
                RenderTexture rt = HudWidgets.LastShadowTexture;
                int inked = 0, total = 0;
                if (rt != null && rt.IsCreated())
                {
                    RenderTexture before = RenderTexture.active;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.ARGB32, false);
                    try
                    {
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                        tex.Apply();
                        foreach (Color32 c in tex.GetPixels32()) { total++; if (c.a > 40) inked++; }
                    }
                    finally { RenderTexture.active = before; UnityEngine.Object.Destroy(tex); }
                }
                Check(inked > 0, "SH2 the cached shadow holds the text (read back from the GPU)",
                    $"the last {(rt != null ? rt.width + "x" + rt.height : "none")}, {inked} of {total} pixels inked");

                // ---- no flicker when the clock ticks (the owner, 2026-12-13: "there is also a flicker every second the clock ticks"). The light
                // is held at noon and the clock is stepped by exactly one game minute every 0.4 s (a real tick is about 1.25 s; releasing the
                // fixed time instead races the clock through hours while the light changes, as the first measurement did, run 20261213-224908).
                // For ~6 s, at the end of every frame, the clock's box is read back from the screen: T = its bright text pixels, S = how dark
                // the spot just below-right of each is (where the shadow falls). A frame whose text drops out or doubles (T off the median by
                // 35%) or whose shadow goes missing (S more than 0.12 brighter than the median) is a flicker; the first four are saved as
                // pictures beside the frame before each (img/SH3-*.bmp).
                EnvMan.instance.m_debugTimeOfDay = true;
                EnvMan.instance.m_debugTime = 0.5f;
                p.m_lookPitch = -40f;
                yield return Sec(2f);
                var ts = new List<int>(); var ss = new List<float>(); var builds = new List<int>(); var ticks = new List<bool>();
                var crops = new List<Color32[]>(); int cw = 0, chh = 0;
                // the screen's bottom-left corner too: a GUI pass left with a texture-sized viewport draws everything after it squeezed there
                var corner = new List<int>(); var cornerGrab = new Texture2D(240, 80, TextureFormat.RGB24, false);
                string lastGame = HudWidgets.ClockValues[2];
                int madeBefore = HudWidgets.ShadowBuilds;
                Texture2D grab = null;
                float start = Time.realtimeSinceStartup, until = start + 6f, nextStep = start + 0.4f;
                while (Time.realtimeSinceStartup < until)
                {
                    if (Time.realtimeSinceStartup >= nextStep) { EnvMan.instance.m_debugTime += 1f / 1440f; nextStep += 0.4f; }
                    yield return new WaitForEndOfFrame();
                    Rect c = HudWidgets.LastClockRect;
                    int w = Mathf.Clamp(Mathf.RoundToInt(c.width), 8, 600), h = Mathf.Clamp(Mathf.RoundToInt(c.height), 8, 300);
                    if (grab == null || grab.width != w || grab.height != h) { if (grab != null) UnityEngine.Object.Destroy(grab); grab = new Texture2D(w, h, TextureFormat.RGB24, false); }
                    grab.ReadPixels(new Rect(Mathf.Round(c.x), Screen.height - Mathf.Round(c.y) - h, w, h), 0, 0, false);
                    Color32[] px = grab.GetPixels32();
                    int bright = 0; float under = 0f; int underN = 0;
                    for (int y = 1; y < h; y++)
                        for (int x = 0; x < w - 1; x++)
                        {
                            Color32 q = px[y * w + x];
                            if ((q.r + q.g + q.b) / 765f < 0.6f) continue;
                            bright++;
                            Color32 u = px[(y - 1) * w + x + 1];   // one right, one down (texture rows run bottom-up)
                            float ul = (u.r + u.g + u.b) / 765f;
                            if (ul < 0.6f) { under += ul; underN++; }
                        }
                    ts.Add(bright); ss.Add(underN > 0 ? under / underN : 1f); builds.Add(HudWidgets.ShadowRenders);
                    crops.Add(px); cw = w; chh = h;
                    cornerGrab.ReadPixels(new Rect(0, 0, 240, 80), 0, 0, false);
                    int lit = 0; foreach (Color32 q in cornerGrab.GetPixels32()) if ((q.r + q.g + q.b) / 765f >= 0.6f) lit++;
                    corner.Add(lit);
                    string game = HudWidgets.ClockValues[2];
                    ticks.Add(game != lastGame); lastGame = game;
                }
                UnityEngine.Object.Destroy(cornerGrab);
                int n = ts.Count;
                int cMed = n > 0 ? corner.OrderBy(v => v).ToList()[n / 2] : 0;
                var tSorted = ts.OrderBy(v => v).ToList(); var sSorted = ss.OrderBy(v => v).ToList();
                float tMed = n > 0 ? tSorted[n / 2] : 0f, sMed = n > 0 ? sSorted[n / 2] : 0f;
                var bad = new List<string>(); int saved = 0;
                for (int i = 0; i < n; i++)
                    if (Mathf.Abs(ts[i] - tMed) > tMed * 0.35f || ss[i] > sMed + 0.12f)
                    {
                        bad.Add($"frame {i}: text {ts[i]} (median {tMed:0}), shadow {ss[i]:0.00} (median {sMed:0.00}){(ticks[i] ? ", a tick" : "")}{(i > 0 && builds[i] != builds[i - 1] ? ", shadow redrawn" : "")}, bottom-left corner lit {corner[i]} (median {cMed})");
                        if (saved < 4 && grab != null && crops[i].Length == cw * chh)
                        {
                            try
                            {
                                var both = new Color32[cw * (chh * 2 + 4)];
                                Array.Copy(crops[i], 0, both, 0, cw * chh);                                   // bottom: the flicker frame
                                if (i > 0 && crops[i - 1].Length == cw * chh) Array.Copy(crops[i - 1], 0, both, cw * (chh + 4), cw * chh);   // top: the frame before
                                Directory.CreateDirectory(Path.Combine(Out, "img"));
                                File.WriteAllBytes(Path.Combine(Out, "img", $"SH3-flicker-{saved + 1}-frame{i}.bmp"), Bmp(both, cw, chh * 2 + 4));
                                saved++;
                            }
                            catch (Exception e) { Log("SH3 picture not written: " + e.Message); }
                        }
                    }
                if (grab != null) UnityEngine.Object.Destroy(grab);
                int madeDuring = HudWidgets.ShadowBuilds - madeBefore;
                int tickCount = ticks.Count(x => x), rebuilt = 0, badOnRebuild = 0;
                for (int i = 1; i < n; i++) if (builds[i] != builds[i - 1]) rebuilt++;
                for (int i = 1; i < n; i++) if (builds[i] != builds[i - 1] && (Mathf.Abs(ts[i] - tMed) > tMed * 0.35f || ss[i] > sMed + 0.12f)) badOnRebuild++;
                Check(n > 60 && tickCount >= 8 && bad.Count == 0, "SH3 no flicker when the clock ticks: no frame loses the clock's text or its shadow",
                    $"{n} frames, {tickCount} tick(s) of one game minute, {rebuilt} frame(s) that redrew a shadow, {bad.Count} flicker frame(s) ({badOnRebuild} on a redraw frame){(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(5)) + $"; {saved} saved as img/SH3-flicker-*.bmp (top the frame before, bottom the flicker)" : "")}");
                // a tick draws into the texture the line has: nothing is made per tick (only a change of the box's size makes one)
                Check(rebuilt >= tickCount && madeDuring <= Math.Max(0, tickCount / 4), "SH4 a tick redraws the line's own shadow texture; it does not make a new one",
                    $"{tickCount} tick(s), {rebuilt} redraw frame(s), {madeDuring} texture(s) made during them (a box that changes size makes one)");

                // its cost, the inventory shut, the grass background
                EnvMan.instance.m_debugTime = 0.5f;
                p.m_lookPitch = 35f;
                bool forceWas = FrameProfiler.ForceOn;
                FrameProfiler.ForceOn = true;
                try
                {
                    yield return Sec(1.5f);
                    FrameProfiler.Reset();
                    int g0 = GC.CollectionCount(0), f0 = Time.frameCount;
                    yield return Sec(15f);
                    int frames = Time.frameCount - f0, gc = GC.CollectionCount(0) - g0;
                    long widgets = FrameProfiler.BytesOf(FrameProfiler.Section.HudClock) + FrameProfiler.BytesOf(FrameProfiler.Section.HudWeight)
                                   + FrameProfiler.BytesOf(FrameProfiler.Section.HudCompass);
                    double perFrameAll = FrameProfiler.ShutFrames > 0 ? (double)FrameProfiler.ShutBytes / FrameProfiler.ShutFrames : 0;
                    Result("INFO", "shadow cost",
                        string.Format(IC, "over 15 s ({0} frames, inventory shut) the clock, weight and compass allocated {1:0} bytes a frame; all of VikingOS {2:0}; {3} collection(s)",
                            frames, frames > 0 ? (double)widgets / frames : 0, perFrameAll, gc));
                }
                finally { FrameProfiler.ForceOn = forceWas; }
            }
            finally
            {
                ConfigManager.hudClock.Value = clockWas; ConfigManager.hudWeight.Value = weightWas; ConfigManager.hudCompass.Value = compassWas;
                if (EnvMan.instance != null) { EnvMan.instance.m_debugTimeOfDay = false; EnvMan.instance.SetForceEnvironment(""); }
                p.m_lookPitch = 0f;
            }
        }
    }
}
