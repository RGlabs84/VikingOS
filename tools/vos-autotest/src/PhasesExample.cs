// VOSAutoTest, phase E: the "Example: Modded Server" layout's three takes, for the owner's review page (2026-12-13).
//
// The owner's choice: VikingOS's default arrangement with the chat bottom left and the minimap top right and larger, AND the status
// effects and the health, stamina and eitr bars moved to fit, "line everything up nice": shared edges, one margin from the screen's
// edges (Margin), one gap between neighbours (Gap). The three takes vary what is a real choice: where the bars and the status effects go.
// Each take is placed by measuring the live elements (LayoutEngine.TryGetScreenRect, screen pixels, y up) and moving them through the
// same offset channel F10 writes (LayoutEngine.Nudge / SetScale / Commit), checked for overlaps and screen edges, saved as a preset file
// (LayoutPresets.Save, the file the F10 preset row loads) and photographed with food eaten, status effects up, chat showing and the
// minimap. The default arrangement is photographed first, for comparison. At the end the screen is put back to the default.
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
        static IEnumerator PlaceAt(LayoutTarget t, float x, float y)
        {
            if (t == null) yield break;
            for (int pass = 0; pass < 3; pass++)
            {
                if (!LayoutEngine.TryGetScreenRect(t, out Rect r, out Vector2 upp)) yield break;
                Vector2 d = new Vector2(x - r.xMin, y - r.yMin);
                if (d.sqrMagnitude < 0.25f) yield break;
                LayoutEngine.Nudge(t, new Vector2(d.x * upp.x, d.y * upp.y));
                yield return null; yield return null; yield return null;
            }
        }

        static void HudState(Player p)
        {
            foreach (string food in new[] { "CookedMeat", "MushroomMagecap", "Honey" })
            {
                GameObject prefab = ObjectDB.instance.GetItemPrefab(food);
                if (prefab != null) { try { p.EatFood(prefab.GetComponent<ItemDrop>().m_itemData.Clone()); } catch { } }
            }
            foreach (string se in new[] { "Rested", "Shelter", "CampFire", "Wet" })
            {
                try { p.GetSEMan().AddStatusEffect(se.GetStableHashCode(), true); } catch { }
            }
            try { p.UseStamina(25f); p.UseEitr(5f); } catch { }
            Chat.instance.AddString("<color=orange>Hallwarden</color>: the boats are ready at the dock");
            Chat.instance.AddString("<color=orange>Ann</color>: on my way, bring the meads");
            Chat.instance.AddString("<color=orange>Hallwarden</color>: see you at the portal");
            Chat.instance.m_hideTimer = 0f;
        }

        // Every pair of placed boxes apart, and every box on the screen with the margin.
        static string LayoutProblems(Dictionary<string, Rect> boxes)
        {
            var bad = new List<string>();
            var screen = new Rect(Margin - 1f, Margin - 1f, Screen.width - 2f * Margin + 2f, Screen.height - 2f * Margin + 2f);
            foreach (var kv in boxes)
            {
                if (kv.Value.xMin < screen.xMin || kv.Value.yMin < screen.yMin || kv.Value.xMax > screen.xMax || kv.Value.yMax > screen.yMax) bad.Add(kv.Key + " off the margin " + G(kv.Value));
            }
            var keys = boxes.Keys.ToList();
            for (int i = 0; i < keys.Count; i++)
                for (int j = i + 1; j < keys.Count; j++)
                {
                    Rect a = boxes[keys[i]], b = boxes[keys[j]];
                    if (keys[i] == "chat" || keys[j] == "chat") { a = keys[i] == "chat" ? new Rect(a.x, a.y, a.width, a.height + StripRoom) : a; b = keys[j] == "chat" ? new Rect(b.x, b.y, b.width, b.height + StripRoom) : b; }
                    if (a.Overlaps(b)) bad.Add(keys[i] + " overlaps " + keys[j]);
                }
            return bad.Count == 0 ? null : string.Join("; ", bad);
        }

        IEnumerator PhaseE()
        {
            Player p = Player.m_localPlayer;
            if (InventoryGui.IsVisible()) InventoryGui.instance.Hide();
            Minimap.instance.SetMapMode(Minimap.MapMode.Small);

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
                LayoutEngine.SetScale(t["minimap"], MinimapScale);
                yield return Sec(0.5f);
                if (RectOf(t["minimap"], out Rect mm)) yield return PlaceAt(t["minimap"], Screen.width - Margin - mm.width, Screen.height - Margin - mm.height);
                if (RectOf(t["chat"], out Rect ch)) yield return PlaceAt(t["chat"], Margin, Margin);
                RectOf(t["minimap"], out mm); RectOf(t["chat"], out ch);
                RectOf(t["health"], out Rect hp); RectOf(t["stamina"], out Rect st); RectOf(t["effects"], out Rect se);
                bool eitrUp = RectOf(t["eitr"], out Rect ei);

                if (take == 1)
                {
                    // Take 1, "left column": the bars stacked above the chat, left edges on the margin; the status effects under the minimap,
                    // right edges flush with it.
                    float y = ch.yMax + StripRoom + Gap;
                    yield return PlaceAt(t["health"], Margin, y); y += hp.height + Gap;
                    yield return PlaceAt(t["stamina"], Margin, y); y += st.height + Gap;
                    if (eitrUp) yield return PlaceAt(t["eitr"], Margin, y);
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
                    // Take 3, "right column": the bars stacked under the minimap, right edges flush with it; the status effects to the
                    // minimap's left, tops level with it.
                    float y = mm.yMin - Gap - hp.height;
                    yield return PlaceAt(t["health"], Screen.width - Margin - hp.width, y); y -= Gap + st.height;
                    yield return PlaceAt(t["stamina"], Screen.width - Margin - st.width, y); y -= Gap + (eitrUp ? ei.height : 0f);
                    if (eitrUp) yield return PlaceAt(t["eitr"], Screen.width - Margin - ei.width, y);
                    yield return PlaceAt(t["effects"], mm.xMin - Gap - se.width, Screen.height - Margin - se.height);
                }
                LayoutEngine.Commit();
                yield return Sec(1.5f);

                var boxes = new Dictionary<string, Rect>();
                foreach (var kv in t) if (RectOf(kv.Value, out Rect r)) boxes[kv.Key] = r;
                string problems = LayoutProblems(boxes);
                Check(problems == null, $"take {take}: nothing overlaps and everything keeps the {Margin:0} px margin",
                    problems ?? string.Join(", ", boxes.Select(kv => kv.Key + G(kv.Value))));
                if (!eitrUp) Result("INFO", $"take {take}: the eitr bar", "not shown (no eitr): placed by the others' rule but not seen in the picture");

                string name = "Example - Modded Server - take " + take;
                bool saved = LayoutPresets.Save(name, out string msg, english: true);
                Check(saved, $"take {take} saved as a preset the F10 row can load", msg);
                if (saved) { try { File.Copy(Path.Combine(LayoutPresets.Folder, name + ".json"), Path.Combine(outDir, name + ".json"), true); } catch (System.Exception e) { Log("copy failed " + e.Message); } }
                yield return Shot("E" + take + "-take" + take);
            }

            Try(LayoutEngine.ResetAll, "back to the default"); LayoutEngine.Commit();
            yield return Sec(1f);
        }
    }
}
