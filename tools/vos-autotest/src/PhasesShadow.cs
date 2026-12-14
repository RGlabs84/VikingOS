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
                int buildsBefore = HudWidgets.ShadowBuilds;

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
                Check(HudWidgets.ShadowBuilds > buildsBefore, "SH1 the HUD's text shadows are the cached kind (textures made, the only way now)", $"{HudWidgets.ShadowBuilds - buildsBefore} made over the three backgrounds");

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

                // ---- no flicker when the clock ticks (the owner, 2026-12-13: "there is also a flicker every second the clock ticks"). The game
                // clock runs (a game minute is about 1.25 s); for ~5 s, at the end of every frame, the clock's box is read back from the screen:
                // T = its bright text pixels, S = how dark the spot just below-right of each is (where the shadow falls). A frame whose text
                // drops out (T under 60% of the median) or whose shadow goes missing (S more than 0.12 brighter than the median) is a flicker.
                EnvMan.instance.m_debugTimeOfDay = false;
                p.m_lookPitch = -40f;
                yield return Sec(1.5f);
                var ts = new List<int>(); var ss = new List<float>(); var builds = new List<int>(); var ticks = new List<bool>();
                string lastGame = HudWidgets.ClockValues != null && HudWidgets.ClockValues.Length > 2 ? HudWidgets.ClockValues[2] : "";
                Texture2D grab = null;
                float until = Time.realtimeSinceStartup + 5f;
                while (Time.realtimeSinceStartup < until)
                {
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
                    ts.Add(bright); ss.Add(underN > 0 ? under / underN : 1f); builds.Add(HudWidgets.ShadowBuilds);
                    string game = HudWidgets.ClockValues != null && HudWidgets.ClockValues.Length > 2 ? HudWidgets.ClockValues[2] : "";
                    ticks.Add(game != lastGame); lastGame = game;
                }
                if (grab != null) UnityEngine.Object.Destroy(grab);
                int n = ts.Count;
                var tSorted = ts.OrderBy(v => v).ToList(); var sSorted = ss.OrderBy(v => v).ToList();
                float tMed = n > 0 ? tSorted[n / 2] : 0f, sMed = n > 0 ? sSorted[n / 2] : 0f;
                var bad = new List<string>();
                for (int i = 0; i < n; i++)
                    if (ts[i] < tMed * 0.6f || ss[i] > sMed + 0.12f)
                        bad.Add($"frame {i}: text {ts[i]} (median {tMed:0}), shadow {ss[i]:0.00} (median {sMed:0.00}){(ticks[i] ? ", a tick" : "")}{(i > 0 && builds[i] != builds[i - 1] ? ", shadow rebuilt" : "")}");
                int tickCount = ticks.Count(x => x), rebuilt = 0;
                for (int i = 1; i < n; i++) if (builds[i] != builds[i - 1]) rebuilt++;
                Check(n > 60 && tickCount >= 2 && bad.Count == 0, "SH3 no flicker when the clock ticks: no frame loses the clock's text or its shadow",
                    $"{n} frames, {tickCount} tick(s), {rebuilt} frame(s) that rebuilt a shadow, {bad.Count} flicker frame(s){(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(5)) : "")}");
                EnvMan.instance.m_debugTimeOfDay = true;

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
