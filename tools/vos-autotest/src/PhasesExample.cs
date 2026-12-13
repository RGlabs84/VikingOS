// VOSAutoTest, phase E: the "Example: Modded Server" layout's three takes, for the owner's review page (2026-12-13).
//
// The owner's choice: VikingOS's default arrangement with the chat bottom left and the minimap top right and larger, AND the status
// effects and the health, stamina and eitr bars moved to fit, "line everything up nice": shared edges, one margin from the screen's
// edges (Margin), one gap between neighbours (Gap). The three takes vary what is a real choice: where the bars and the status effects go.
// Each take is placed by measuring the live elements (LayoutEngine.TryGetScreenRect, screen pixels, y up) and moving them through the
// same offset channel F10 writes (LayoutEngine.Nudge / SetScale / Commit), checked for overlaps and screen edges, saved as a preset file
// (LayoutPresets.Save, the file the F10 preset row loads) and photographed with food eaten, status effects up, chat showing and the
// minimap. The default arrangement is photographed first, for comparison. At the end the screen is put back to the default.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BarrkUI.Layout;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        const float Margin = 16f, Gap = 8f, StripRoom = 52f, MinimapScale = 1.25f;

        static LayoutTarget FindTarget(string suffix) =>
            LayoutEngine.Targets.FirstOrDefault(t => t.Id == suffix || t.Id.EndsWith("/" + suffix));

        static bool RectOf(LayoutTarget t, out Rect r) { r = default; return t != null && LayoutEngine.TryGetScreenRect(t, out r, out _); }

        // Moves an element so its screen box's lower-left corner lands on (x, y), in pixels with y up. Three passes, a few frames apart:
        // the engine applies offsets in LateUpdate and a box can shift as its contents settle.
        //
        // MEASURED AT THE END OF THE FRAME, never straight after a plain yield. A coroutine resumes after every Update and before any
        // LateUpdate, and vanilla Hud.Update writes the stamina and eitr bars back to anchoredPosition (0, 130) on every frame
        // (Hud.cs:1109-1116 UpdateStamina, 1178-1185 UpdateEitr, decompile 1.0.32); VikingOS puts its offset back in LateUpdate. Measured
        // mid-frame those two always read as vanilla, so each pass added the whole move again (run 20261213-115936: both bars "never
        // moved", stamina over eitr in every take). At the end of the frame the box is the one on screen.
        static readonly List<string> placeNotes = new List<string>();

        static IEnumerator PlaceAt(LayoutTarget t, float x, float y)
        {
            if (t == null) yield break;
            for (int pass = 0; pass < 3; pass++)
            {
                yield return new WaitForEndOfFrame();
                if (!LayoutEngine.TryGetScreenRect(t, out Rect r, out Vector2 upp))
                {
                    placeNotes.Add($"{t.Id}: no screen rect on pass {pass} (active {t != null}, measured {LayoutEngine.IsMeasured(t)})");
                    yield break;
                }
                Vector2 d = new Vector2(x - r.xMin, y - r.yMin);
                if (d.sqrMagnitude < 0.25f) yield break;
                LayoutEngine.Nudge(t, new Vector2(d.x * upp.x, d.y * upp.y));
                yield return null; yield return null; yield return null;
            }
        }

        // The BARS line up by what a player sees, not by their root boxes: the eitr bar's fill sits about 23 px higher inside its root box
        // than the stamina bar's does (run 20261213-130838, all three takes, read off the frames). So after the boxes are placed, stamina is
        // moved so the BOTTOM of its visible bar (Hud.m_staminaBar2Fast) is level with the bottom of health's (m_healthBarFast, which stands
        // upright), then eitr so the MIDDLE of its bar is level with stamina's (m_eitrBarFast; both lie flat); Hud.cs:118,171,195, decompile
        // 1.0.32. Min and max over all four corners, so a rotated bar measures true. At the end of the frame, as PlaceAt is.
        static readonly Vector3[] barCorners = new Vector3[4];
        static float BarY(GuiBar bar, float at)   // at 0: the bottom, 0.5: the middle, 1: the top (screen px, y up)
        {
            if (bar == null || !(bar.transform is RectTransform rt) || !rt.gameObject.activeInHierarchy) return float.NaN;
            rt.GetWorldCorners(barCorners);
            float lo = Mathf.Min(Mathf.Min(barCorners[0].y, barCorners[1].y), Mathf.Min(barCorners[2].y, barCorners[3].y));
            float hi = Mathf.Max(Mathf.Max(barCorners[0].y, barCorners[1].y), Mathf.Max(barCorners[2].y, barCorners[3].y));
            return Mathf.Lerp(lo, hi, at);
        }
        static string lineUpNote = "";

        static IEnumerator LevelWith(LayoutTarget t, Func<float> mine, Func<float> theirs)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                yield return new WaitForEndOfFrame();
                float a = mine(), b = theirs();
                if (float.IsNaN(a) || float.IsNaN(b) || !LayoutEngine.TryGetScreenRect(t, out _, out Vector2 upp)) yield break;
                float d = b - a;
                if (Mathf.Abs(d) < 0.5f) yield break;
                LayoutEngine.Nudge(t, new Vector2(0f, d * upp.y));
                yield return null; yield return null; yield return null;
            }
        }

        static IEnumerator LineUpBars(Dictionary<string, LayoutTarget> t, bool eitrUp)
        {
            Hud hud = Hud.instance;
            yield return LevelWith(t["stamina"], () => BarY(hud.m_staminaBar2Fast, 0f), () => BarY(hud.m_healthBarFast, 0f));
            if (eitrUp) yield return LevelWith(t["eitr"], () => BarY(hud.m_eitrBarFast, 0.5f), () => BarY(hud.m_staminaBar2Fast, 0.5f));
            yield return new WaitForEndOfFrame();
            float hb = BarY(hud.m_healthBarFast, 0f), sb = BarY(hud.m_staminaBar2Fast, 0f);
            float sm = BarY(hud.m_staminaBar2Fast, 0.5f), em = eitrUp ? BarY(hud.m_eitrBarFast, 0.5f) : sm;
            lineUpNote = $"bottoms (y up): health {hb:0.0}, stamina {sb:0.0}; middles: stamina {sm:0.0}, eitr {(eitrUp ? em.ToString("0.0") : "not shown")}";
            lineUpOk = !float.IsNaN(hb) && !float.IsNaN(sb) && !float.IsNaN(em) && Mathf.Abs(sb - hb) <= 2f && Mathf.Abs(em - sm) <= 2f;
        }
        static bool lineUpOk;

        static bool holdBars;
        static string eaten = "";

        // Daylight, three foods (one with eitr), four status effects and three chat lines: a HUD with everything the layout moves showing.
        static void HudState(Player p)
        {
            EnvMan.instance.m_debugTimeOfDay = true;
            EnvMan.instance.m_debugTime = 0.5f;   // noon (local to this client; put back at the end of the phase)
            // The character keeps its foods between runs, and a full stomach refuses more: emptied first, so all three are eaten
            // (and the eitr food gives an eitr bar to place).
            p.m_foods.Clear();
            var ate = new List<string>();
            foreach (string food in new[] { "CookedMeat", "MushroomMagecap", "Honey" })
            {
                bool ok = false; string why = "";
                try { ok = p.EatFood(Make(food, 1)); } catch (System.Exception e) { why = ": " + e.GetType().Name + " " + e.Message; }
                ate.Add(food + (ok ? "" : " (not eaten" + why + ")"));
            }
            eaten = string.Join(", ", ate);
            foreach (string se in new[] { "Rested", "Shelter", "CampFire", "Wet" })
            {
                try { p.GetSEMan().AddStatusEffect(se.GetStableHashCode(), true); } catch { }
            }
            Chat.instance.m_chatBuffer.Clear();   // only the three lines below in the picture, not earlier phases' help text
            Chat.instance.AddString("<color=orange>Hallwarden</color>: the boats are ready at the dock");
            Chat.instance.AddString("<color=orange>Ann</color>: on my way, bring the meads");
            Chat.instance.AddString("<color=orange>Hallwarden</color>: see you at the portal");
        }

        // The stamina and eitr bars show only while they are not full, and the health bar reads best part-way: held there every frame while
        // the layout is placed and photographed, so their boxes are measured at the size they are drawn.
        IEnumerator HoldBars(Player p)
        {
            while (holdBars && p != null)
            {
                p.m_stamina = p.GetMaxStamina() * 0.55f;
                if (p.m_maxEitr > 0f) p.m_eitr = p.m_maxEitr * 0.6f;
                if (p.GetHealth() > p.GetMaxHealth() * 0.75f) p.SetHealth(p.GetMaxHealth() * 0.7f);
                yield return null;
            }
        }

        // The chat box up with its lines, as phase C opens it (Phases.cs), for the picture.
        static void ShowChat()
        {
            Chat chat = Chat.instance;
            chat.m_hideTimer = 0f;
            chat.m_chatWindow.gameObject.SetActive(true);
        }

        // Every pair of placed boxes apart, and every box on the screen with the margin. `hud` is the HUD's own scale against a
        // 1080-high screen (1 there): the game scales the whole HUD with the screen, so the margin and the chat strip allowance are
        // the 1080 ones scaled with it. Changed by the lead on 2026-12-13 after run 20261213-143800 FAILED the fixed-pixel margin at
        // 1600x900 on a layout that was proportionally identical (every box 13 to 14 px from an edge = 16 x 900/1080).
        static string LayoutProblems(Dictionary<string, Rect> boxes, float hud = 1f)
        {
            var bad = new List<string>();
            float margin = Margin * hud, strip = StripRoom * hud;
            var screen = new Rect(margin - 1f, margin - 1f, Screen.width - 2f * margin + 2f, Screen.height - 2f * margin + 2f);
            foreach (var kv in boxes)
            {
                if (kv.Value.xMin < screen.xMin || kv.Value.yMin < screen.yMin || kv.Value.xMax > screen.xMax || kv.Value.yMax > screen.yMax) bad.Add(kv.Key + " off the margin " + G(kv.Value));
            }
            var keys = boxes.Keys.ToList();
            for (int i = 0; i < keys.Count; i++)
                for (int j = i + 1; j < keys.Count; j++)
                {
                    Rect a = boxes[keys[i]], b = boxes[keys[j]];
                    if (keys[i] == "chat" || keys[j] == "chat") { a = keys[i] == "chat" ? new Rect(a.x, a.y, a.width, a.height + strip) : a; b = keys[j] == "chat" ? new Rect(b.x, b.y, b.width, b.height + strip) : b; }
                    if (a.Overlaps(b)) bad.Add(keys[i] + " overlaps " + keys[j]);
                }
            return bad.Count == 0 ? null : string.Join("; ", bad);
        }

        IEnumerator PhaseE()
        {
            Player p = Player.m_localPlayer;
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            Minimap.instance.SetMapMode(Minimap.MapMode.Small);
            holdBars = true;
            StartCoroutine(HoldBars(p));

            var ids = new Dictionary<string, string> { { "chat", "Chat_box/root" }, { "minimap", "small" }, { "health", "healthpanel" },
                { "stamina", "staminapanel" }, { "eitr", "eitrpanel" }, { "effects", "StatusEffects" } };
            var t = ids.ToDictionary(kv => kv.Key, kv => FindTarget(kv.Value));
            Check(t.Values.All(x => x != null), "the six elements of the example layout are found", string.Join(", ", t.Select(kv => kv.Key + "=" + (kv.Value?.Id ?? "MISSING"))));
            if (t.Values.Any(x => x == null))
            {
                Log("layout targets: " + string.Join(" | ", LayoutEngine.Targets.Select(x => x.Id)));
                yield break;
            }

            // 0. The default, for comparison.
            Try(LayoutEngine.ResetAll, "the default arrangement"); LayoutEngine.Commit();
            yield return Sec(1f);
            HudState(p);
            yield return Sec(2f);
            Result("INFO", "the HUD for the pictures", $"foods: {eaten}; max eitr {p.m_maxEitr:0}; noon");
            ShowChat();
            yield return Shot("E0-default");

            string outDir = Path.Combine(Out, "presets");
            Directory.CreateDirectory(outDir);

            for (int take = 1; take <= 3; take++)
            {
                Try(LayoutEngine.ResetAll, "back to the default before take " + take); LayoutEngine.Commit();
                yield return Sec(1f);
                HudState(p);
                yield return Sec(1.5f);

                // Common to every take: the minimap larger in the top right corner, the chat in the bottom left corner.
                RectOf(t["minimap"], out Rect mm0);
                LayoutEngine.SetScale(t["minimap"], MinimapScale);
                LayoutEngine.Commit();
                yield return Sec(0.5f);
                if (RectOf(t["minimap"], out Rect mm)) yield return PlaceAt(t["minimap"], Screen.width - Margin - mm.width, Screen.height - Margin - mm.height);
                if (take == 1) Check(mm.width > mm0.width * 1.15f, "the minimap is drawn larger", $"{mm0.width:0} -> {mm.width:0} px wide (scale {MinimapScale})");
                ShowChat();
                yield return null;
                if (RectOf(t["chat"], out Rect ch)) yield return PlaceAt(t["chat"], Margin, Margin);
                yield return new WaitForEndOfFrame();
                RectOf(t["minimap"], out mm); RectOf(t["chat"], out ch);
                RectOf(t["health"], out Rect hp); RectOf(t["stamina"], out Rect st); RectOf(t["effects"], out Rect se);
                bool eitrUp = RectOf(t["eitr"], out Rect ei);

                if (take == 1)
                {
                    // Take 1, "left, above the chat": health on the left margin above the chat, stamina and then eitr BESIDE it to its right,
                    // bottoms level with health's; the status effects under the minimap, right edges flush with it.
                    float y = ch.yMax + StripRoom + Gap;
                    float x = Margin;
                    yield return PlaceAt(t["health"], x, y); x += hp.width + Gap;
                    yield return PlaceAt(t["stamina"], x, y); x += st.width + Gap;
                    if (eitrUp) yield return PlaceAt(t["eitr"], x, y);
                    yield return PlaceAt(t["effects"], Screen.width - Margin - se.width, mm.yMin - Gap - se.height);
                }
                else if (take == 2)
                {
                    // Take 2, "bottom centre": the bars in one row centred on the bottom margin, stamina in the middle; the status effects
                    // centred above them.
                    float rowH = Mathf.Max(hp.height, st.height, eitrUp ? ei.height : 0f);
                    float cx = Screen.width / 2f;
                    yield return PlaceAt(t["stamina"], cx - st.width / 2f, Margin);
                    yield return PlaceAt(t["health"], cx - st.width / 2f - Gap - hp.width, Margin);
                    if (eitrUp) yield return PlaceAt(t["eitr"], cx + st.width / 2f + Gap, Margin);
                    yield return PlaceAt(t["effects"], cx - se.width / 2f, Margin + rowH + Gap);
                }
                else
                {
                    // Take 3, "right, under the minimap": health's right edge flush with the minimap's, its top a gap under it; stamina and
                    // then eitr BESIDE it to its left, tops level with health's; the status effects to the minimap's left, tops level with it.
                    float top = mm.yMin - Gap;
                    float x = Screen.width - Margin - hp.width;
                    yield return PlaceAt(t["health"], x, top - hp.height);
                    x -= Gap + st.width;
                    yield return PlaceAt(t["stamina"], x, top - st.height);
                    if (eitrUp) { x -= Gap + ei.width; yield return PlaceAt(t["eitr"], x, top - ei.height); }
                    yield return PlaceAt(t["effects"], mm.xMin - Gap - se.width, Screen.height - Margin - se.height);
                }
                yield return LineUpBars(t, eitrUp);
                LayoutEngine.Commit();
                yield return Sec(1.5f);
                yield return new WaitForEndOfFrame();
                Check(lineUpOk, $"take {take}: the health, stamina and eitr bars are lined up by their visible bars: stamina's bottom on health's, eitr's middle on stamina's (within 2 px)", lineUpNote);

                var boxes = new Dictionary<string, Rect>();
                foreach (var kv in t) if (RectOf(kv.Value, out Rect r)) boxes[kv.Key] = r;
                Result("INFO", $"take {take}: measured by the layout engine", string.Join(", ", t.Select(kv => kv.Key + "=" + LayoutEngine.IsMeasured(kv.Value)))
                    + (placeNotes.Count > 0 ? "; placing: " + string.Join("; ", placeNotes) : ""));
                placeNotes.Clear();
                string problems = LayoutProblems(boxes);
                Result("INFO", $"take {take}: where each element stands (screen px, y up)", string.Join(", ", boxes.Select(kv => kv.Key + G(kv.Value))));
                Check(problems == null, $"take {take}: nothing overlaps and everything keeps the {Margin:0} px margin",
                    problems ?? string.Join(", ", boxes.Select(kv => kv.Key + G(kv.Value))));
                if (!eitrUp) Result("INFO", $"take {take}: the eitr bar", "not shown (no eitr): placed by the others' rule but not seen in the picture");

                ShowChat();
                string name = "Example - Modded Server - take " + take;
                bool saved = LayoutPresets.Save(name, out string msg, english: true);
                Check(saved, $"take {take} saved as a preset the F10 row can load", msg);
                if (saved) { try { File.Copy(Path.Combine(LayoutPresets.Folder, name + ".json"), Path.Combine(outDir, name + ".json"), true); } catch (System.Exception e) { Log("copy failed " + e.Message); } }
                yield return Shot("E" + take + "-take" + take);
            }

            Try(LayoutEngine.ResetAll, "back to the default"); LayoutEngine.Commit();
            holdBars = false;
            EnvMan.instance.m_debugTimeOfDay = false;
            yield return Sec(1f);
        }
    }
}
