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

        // Unity's own floor (D3.6): what IMGUI itself allocates per call, measured in the driver's own Repaint, 500 calls each, the heap
        // figure before and after (whole heap blocks, so 500 calls make a per-call number readable). Nothing of VikingOS's runs in it.
        static bool guiFloorWanted;
        static string guiFloor;
        static readonly GUIContent floorContent = new GUIContent("12:34 Day 3");
        // called from the driver's one OnGUI (PhasesTips.cs)
        void GuiFloorOnGUI()
        {
            if (!guiFloorWanted || Event.current.type != EventType.Repaint) return;
            guiFloorWanted = false;
            GUIStyle st = GUI.skin.label;
            var r = new Rect(-400f, -400f, 200f, 30f);   // off the screen: drawn, not seen
            long a = GC.GetTotalMemory(false);
            for (int i = 0; i < 500; i++) GUI.Label(r, "12:34 Day 3", st);
            long b = GC.GetTotalMemory(false);
            for (int i = 0; i < 500; i++) GUI.DrawTexture(r, Texture2D.whiteTexture);
            long c = GC.GetTotalMemory(false);
            for (int i = 0; i < 500; i++) st.CalcSize(floorContent);
            long d = GC.GetTotalMemory(false);
            for (int i = 0; i < 500; i++) GUI.Label(r, floorContent, st);
            long e = GC.GetTotalMemory(false);
            guiFloor = string.Format(IC, "GUI.Label(string) {0:0.0} bytes a call, GUI.DrawTexture {1:0.0}, GUIStyle.CalcSize {2:0.0}, GUI.Label(GUIContent) {3:0.0} (500 calls each; a negative is a collection in between)",
                (b - a) / 500.0, (c - b) / 500.0, (d - c) / 500.0, (e - d) / 500.0);
        }

        sealed class TickRun { public int Frames, Ticks, Redraws, BadOnRedraw, Made, Saved; public readonly List<string> Bad = new List<string>(); }

        // SH3's measurement: `seconds` of one-game-minute ticks every 0.4 s, the clock's box read back at the end of every frame.
        IEnumerator MeasureTicks(float seconds, TickRun res, string pic, int maxPics)
        {
            var ts = new List<int>(); var ss = new List<float>(); var redraws = new List<int>(); var ticks = new List<bool>();
            var crops = new List<Color32[]>(); var sizes = new List<Vector2Int>();
            string lastGame = HudWidgets.ClockValues[2];
            int madeBefore = HudWidgets.ShadowBuilds;
            Texture2D grab = null;
            float start = Time.realtimeSinceStartup, until = start + seconds, nextStep = start + 0.4f;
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
                ts.Add(bright); ss.Add(underN > 0 ? under / underN : 1f); redraws.Add(HudWidgets.ShadowRenders);
                crops.Add(px); sizes.Add(new Vector2Int(w, h));
                string game = HudWidgets.ClockValues[2];
                ticks.Add(game != lastGame); lastGame = game;
            }
            if (grab != null) UnityEngine.Object.Destroy(grab);
            int n = ts.Count;
            float tMed = n > 0 ? ts.OrderBy(x => x).ToList()[n / 2] : 0f, sMed = n > 0 ? ss.OrderBy(x => x).ToList()[n / 2] : 0f;
            res.Frames = n; res.Ticks = ticks.Count(x => x); res.Made = HudWidgets.ShadowBuilds - madeBefore;
            for (int i = 1; i < n; i++) if (redraws[i] != redraws[i - 1]) res.Redraws++;
            for (int i = 0; i < n; i++)
            {
                if (!(Mathf.Abs(ts[i] - tMed) > tMed * 0.35f || ss[i] > sMed + 0.12f)) continue;
                bool redrawn = i > 0 && redraws[i] != redraws[i - 1];
                if (redrawn) res.BadOnRedraw++;
                res.Bad.Add($"frame {i}: text {ts[i]} (median {tMed:0}), shadow {ss[i]:0.00} (median {sMed:0.00}){(ticks[i] ? ", a tick" : "")}{(redrawn ? ", shadow redrawn" : "")}");
                if (res.Saved >= maxPics) continue;
                try
                {
                    int cw = sizes[i].x, chh = sizes[i].y;
                    var both = new Color32[cw * (chh * 2 + 4)];
                    Array.Copy(crops[i], 0, both, 0, cw * chh);                                                   // bottom: the flicker frame
                    if (i > 0 && sizes[i - 1] == sizes[i]) Array.Copy(crops[i - 1], 0, both, cw * (chh + 4), cw * chh);   // top: the frame before
                    Directory.CreateDirectory(Path.Combine(Out, "img"));
                    File.WriteAllBytes(Path.Combine(Out, "img", $"{pic}-{res.Saved + 1}-frame{i}.bmp"), Bmp(both, cw, chh * 2 + 4));
                    res.Saved++;
                }
                catch (Exception e) { Log("SH3 picture not written: " + e.Message); }
            }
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
                // At the end of every frame the clock's box is read back from the screen: T = its bright text pixels, S = how dark the spot
                // just below-right of each is (where the shadow falls). A frame whose text drops out or doubles (T off the median by 35%) or
                // whose shadow goes missing (S more than 0.12 brighter than the median) is a flicker; up to four are saved as pictures beside
                // the frame before each (img/SH3-*.bmp). First, ~3 s under each of the test hook's variants (HudWidgets.ShadowVariant: one part
                // of the redraw left out at a time), as INFO lines that name the part that loses the frame; then ~6 s as shipped, the check.
                // (The screen's bottom-left corner was read too on run 20261213-233504: unchanged on every flicker frame, so the lost draws
                // are not squeezed into a texture-sized viewport.)
                EnvMan.instance.m_debugTimeOfDay = true;
                EnvMan.instance.m_debugTime = 0.5f;
                p.m_lookPitch = -40f;
                yield return Sec(2f);
                string[] variantNames = { "as shipped", "no GUI.matrix change", "no GL matrix push/load/pop", "no clear", "no label drawn into the texture", "no redraw at all (control)", "the label in its own colour, not black" };
                try
                {
                    for (int v = 1; v <= 6; v++)
                    {
                        HudWidgets.ShadowVariant = v;
                        var tv = new TickRun();
                        yield return MeasureTicks(3f, tv, "SH3-variant" + v, 1);
                        Result("INFO", $"SH3 variant {v}, {variantNames[v]}", $"{tv.Frames} frames, {tv.Ticks} tick(s), {tv.Redraws} redraw frame(s), {tv.Bad.Count} flicker frame(s) ({tv.BadOnRedraw} on a redraw frame){(tv.Bad.Count > 0 ? ": " + tv.Bad[0] : "")}");
                    }
                }
                finally { HudWidgets.ShadowVariant = 0; }
                yield return Sec(0.5f);
                var tr = new TickRun();
                yield return MeasureTicks(6f, tr, "SH3-flicker", 4);
                Check(tr.Frames > 60 && tr.Ticks >= 8 && tr.Bad.Count == 0, "SH3 no flicker when the clock ticks: no frame loses the clock's text or its shadow",
                    $"{tr.Frames} frames, {tr.Ticks} tick(s) of one game minute, {tr.Redraws} frame(s) that redrew a shadow, {tr.Bad.Count} flicker frame(s) ({tr.BadOnRedraw} on a redraw frame){(tr.Bad.Count > 0 ? ": " + string.Join("; ", tr.Bad.Take(5)) + $"; {tr.Saved} saved as img/SH3-flicker-*.bmp (top the frame before, bottom the flicker)" : "")}");
                // a tick draws into the texture the line has: nothing is made per tick (only a change of the box's size makes one)
                Check(tr.Redraws >= tr.Ticks && tr.Made <= Math.Max(0, tr.Ticks / 4), "SH4 a tick redraws the line's own shadow texture; it does not make a new one",
                    $"{tr.Ticks} tick(s), {tr.Redraws} redraw frame(s), {tr.Made} texture(s) made during them (a box that changes size makes one)");

                // Unity's own per-call floor (D3.6), measured twice
                for (int k = 0; k < 2; k++)
                {
                    guiFloor = null; guiFloorWanted = true;
                    float waitUntil = Time.realtimeSinceStartup + 2f;
                    while (guiFloor == null && Time.realtimeSinceStartup < waitUntil) yield return null;
                    Result("INFO", "what Unity's IMGUI itself allocates per call (the floor under VikingOS's widgets)", guiFloor ?? "not measured: no Repaint in 2 s");
                }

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
