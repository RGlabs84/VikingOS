// VOSAutoTest, phase SH: the HUD widgets' text shadow as it ships (0.13.0, the owner: "Ship B only"): the shadow drawn once into a cached
// texture (UI/HudWidgets.cs). Three backgrounds - bright sky, night, busy grass at midday - shot at the same spot and moment, 1920x1080, with
// the clock, weight and compass rects written to shadow-rects.json; whether the cached texture really holds the text (read back from the
// GPU); and its cost over a fixed stretch with the inventory shut: VikingOS's bytes a frame (the three widgets' sections) and the collections.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
