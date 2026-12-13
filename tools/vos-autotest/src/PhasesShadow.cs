// VOSAutoTest, phase SH: the HUD widgets' text shadow three ways, for the owner's review page (2026-12-13, his answer "Show me takes").
// A: as today (every line drawn twice), B: the shadow drawn once into a cached texture, C: no shadow (UI/HudWidgets.cs, ShadowMode).
// Three backgrounds - bright sky, night, busy grass at midday - each shot in A, B and C at the same spot and moment, 1920x1080, with
// the clock, weight and compass rects written to shadow-rects.json for the page's crops. Then each way's cost over a fixed stretch with
// the inventory shut: VikingOS's bytes a frame (the three widgets' sections) and the collections. And whether B's cached texture
// actually holds the text (read back from the GPU): if it does not, the page says B was not achieved.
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
        static readonly string[] ShadowNames = { "A", "B", "C" };

        IEnumerator PhaseSH()
        {
            Player p = Player.m_localPlayer;
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            bool clockWas = ConfigManager.hudClock.Value, weightWas = ConfigManager.hudWeight.Value, compassWas = ConfigManager.hudCompass.Value;
            int modeWas = HudWidgets.ShadowMode;
            var rects = new List<string>();
            try
            {
                ConfigManager.hudClock.Value = true; ConfigManager.hudWeight.Value = true; ConfigManager.hudCompass.Value = true;
                EnvMan.instance.SetForceEnvironment("Clear");
                EnvMan.instance.m_debugTimeOfDay = true;
                Chat.instance.m_hideTimer = 99f;

                // ---- the takes: three backgrounds x A, B, C
                var backgrounds = new[] { (Name: "bright", Time: 0.5f, Pitch: -40f), (Name: "night", Time: 0.0f, Pitch: 0f), (Name: "grass", Time: 0.5f, Pitch: 35f) };
                foreach (var bg in backgrounds)
                {
                    EnvMan.instance.m_debugTime = bg.Time;
                    p.m_lookPitch = bg.Pitch;
                    yield return Sec(2.5f);
                    for (int m = 0; m < 3; m++)
                    {
                        HudWidgets.ShadowMode = m;
                        p.m_lookPitch = bg.Pitch;
                        yield return Sec(0.6f);
                        yield return new WaitForEndOfFrame();
                        rects.Add(string.Format(IC, "{{\"shot\":\"SH-{0}-{1}\",\"clock\":[{2:0},{3:0},{4:0},{5:0}],\"weight\":[{6:0},{7:0},{8:0},{9:0}],\"compass\":[{10:0},{11:0},{12:0},{13:0}]}}",
                            bg.Name, ShadowNames[m],
                            HudWidgets.LastClockRect.x, HudWidgets.LastClockRect.y, HudWidgets.LastClockRect.width, HudWidgets.LastClockRect.height,
                            HudWidgets.LastWeightRect.x, HudWidgets.LastWeightRect.y, HudWidgets.LastWeightRect.width, HudWidgets.LastWeightRect.height,
                            HudWidgets.LastCompassRect.x, HudWidgets.LastCompassRect.y, HudWidgets.LastCompassRect.width, HudWidgets.LastCompassRect.height));
                        yield return Shot("SH-" + bg.Name + "-" + ShadowNames[m]);
                    }
                    Result("INFO", "shadow takes: " + bg.Name, "A, B and C shot at time " + bg.Time.ToString("0.00", IC) + ", pitch " + bg.Pitch.ToString("0", IC));
                }
                try { File.WriteAllText(Path.Combine(Out, "shadow-rects.json"), "[" + string.Join(",\n", rects) + "]\n"); } catch (Exception e) { Log("shadow-rects.json not written: " + e.Message); }

                // ---- B's cached texture: does it hold the text? (read back from the GPU)
                HudWidgets.ShadowMode = 1;
                yield return Sec(0.5f);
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
                Check(HudWidgets.ShadowBuilds > 0 && inked > 0, "B: the shadow drawn once into a cached texture holds the text (read back from the GPU)",
                    $"{HudWidgets.ShadowBuilds} shadow texture(s) made; the last {(rt != null ? rt.width + "x" + rt.height : "none")}, {inked} of {total} pixels inked");

                // ---- each way's cost, the inventory shut, the same stretch, the grass background
                EnvMan.instance.m_debugTime = 0.5f;
                p.m_lookPitch = 35f;
                bool forceWas = FrameProfiler.ForceOn;
                FrameProfiler.ForceOn = true;
                try
                {
                    for (int m = 0; m < 3; m++)
                    {
                        HudWidgets.ShadowMode = m;
                        yield return Sec(1.5f);   // B makes its textures here, before the stretch
                        FrameProfiler.Reset();
                        int g0 = GC.CollectionCount(0), f0 = Time.frameCount;
                        yield return Sec(15f);
                        int frames = Time.frameCount - f0, gc = GC.CollectionCount(0) - g0;
                        long widgets = FrameProfiler.BytesOf(FrameProfiler.Section.HudClock) + FrameProfiler.BytesOf(FrameProfiler.Section.HudWeight)
                                       + FrameProfiler.BytesOf(FrameProfiler.Section.HudCompass);
                        double perFrameAll = FrameProfiler.ShutFrames > 0 ? (double)FrameProfiler.ShutBytes / FrameProfiler.ShutFrames : 0;
                        Result("INFO", "shadow cost: " + ShadowNames[m],
                            string.Format(IC, "{0}: over 15 s ({1} frames, inventory shut) the clock, weight and compass allocated {2:0} bytes a frame; all of VikingOS {3:0}; {4} collection(s)",
                                ShadowNames[m], frames, frames > 0 ? (double)widgets / frames : 0, perFrameAll, gc));
                    }
                }
                finally { FrameProfiler.ForceOn = forceWas; }
            }
            finally
            {
                HudWidgets.ShadowMode = modeWas;
                ConfigManager.hudClock.Value = clockWas; ConfigManager.hudWeight.Value = weightWas; ConfigManager.hudCompass.Value = compassWas;
                if (EnvMan.instance != null) { EnvMan.instance.m_debugTimeOfDay = false; EnvMan.instance.SetForceEnvironment(""); }
                p.m_lookPitch = 0f;
            }
        }
    }
}
