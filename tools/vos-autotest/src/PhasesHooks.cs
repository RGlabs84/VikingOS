// VOSAutoTest, phase HK: VikingRunes and VikingWidgets (0.13.0) called EXACTLY as another mod calls them - by reflection through
// the plugin GUID "wubarrk.VikingOS", primitives, System delegates and UnityEngine.Vector2 only - and what a player then sees.
// This driver is the test-only caller: it never touches the two classes by their compiled names.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        IEnumerator PhaseHK()
        {
            if (!Chainloader.PluginInfos.TryGetValue("wubarrk.VikingOS", out BepInEx.PluginInfo vos) || vos?.Instance == null)
            { Result("FAIL", "VikingOS is found by its plugin id", "wubarrk.VikingOS not in Chainloader.PluginInfos"); yield break; }
            Assembly asm = vos.Instance.GetType().Assembly;
            Type runes = asm.GetType("BarrkUI.VikingRunes"), widgets = asm.GetType("BarrkUI.VikingWidgets");
            Check(runes != null && widgets != null && (int)runes.GetField("ApiVersion").GetRawConstantValue() == 1 && (int)widgets.GetField("ApiVersion").GetRawConstantValue() == 1,
                "HK1 both APIs are found through the plugin by name, ApiVersion 1", $"VikingRunes {runes != null}, VikingWidgets {widgets != null}");
            if (runes == null || widgets == null) yield break;

            MethodInfo regRune = runes.GetMethod("RegisterRune"), setVisible = runes.GetMethod("SetRuneVisible"), unregRune = runes.GetMethod("UnregisterRune");
            MethodInfo regWidget = widgets.GetMethod("RegisterWidget"), unregWidget = widgets.GetMethod("UnregisterWidget");
            Func<int> runeCapacity = () => (int)runes.GetProperty("Capacity").GetValue(null, null);
            bool R(string owner, string key, string label, string tip, string glyph, Action click) => (bool)regRune.Invoke(null, new object[] { owner, key, label, tip, glyph, click });

            // ---- a stranger's mod: the separate API test plugin (run-autotest.ps1 -ApiTest), loaded beside VikingOS with no reference to it
            if (Chainloader.PluginInfos.TryGetValue("wubarrk.vos-apitest", out BepInEx.PluginInfo apiTest) && apiTest?.Instance != null)
            {
                Type t = apiTest.Instance.GetType();
                Func<string, object> F = name => t.GetField(name, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                Check((bool)F("SawVikingOS") && (bool)F("RuneRegistered") && (bool)F("WidgetRegistered"),
                    "HK12 a separate plugin with its own id and no reference to VikingOS finds it and registers a rune and a widget",
                    $"saw VikingOS {F("SawVikingOS")}, rune {F("RuneRegistered")}, widget {F("WidgetRegistered")}");
                InventoryGui.instance.Show(null);
                yield return Sec(1.5f);
                GameObject theirs = GameObject.Find("VikingOS rune stone vosapitest.rune");
                if (theirs != null) { theirs.GetComponent<Button>()?.onClick.Invoke(); yield return null; }
                Check(theirs != null && (int)F("Clicks") == 1 && (int)F("Draws") > 0,
                    "HK13 its stone is on the row and runs its callback; its widget is drawn on the HUD",
                    $"stone {(theirs != null)}, clicks {F("Clicks")}, widget measured {F("Measures")}, drawn {F("Draws")}");
                yield return Shot("HK0-a-strangers-mod");
                InventoryGui.instance.Hide();
                yield return Sec(0.5f);
                // Its rune takes one of the free places; this phase's own checks below need both.
                unregRune.Invoke(null, new object[] { "vosapitest.rune" });
                yield return Sec(0.5f);
            }
            else Result("SKIP", "HK12-HK13 a separate plugin registering a rune and a widget", "NOT ASSESSED: the API test plugin is not in this run's pack (run-autotest.ps1 -ApiTest)");

            // ---- VikingRunes. The row's free places are 2, or 1 while the quest mod's journal is there (the full chain's step 8 runs with the
            // quest mod: run 20261213-220942 had Capacity 1 and this phase assumed 2). The checks fill exactly what is free.
            bool journal = BarrkUI.Quests.QuestApiReader.JournalAvailable;
            int cap = runeCapacity(), expected = journal ? 1 : 2;
            Check(cap == expected, "HK2 the rune row's free places are two, or one while the quest mod's journal is there",
                $"Capacity {cap}, journal {(journal ? "there" : "not there")}, expected {expected}");
            int clicks = 0;
            bool first = R("HK test", "hktest.ledger", "Ledger", "The test's ledger", "ᚠ", () => clicks++);
            bool replaced = R("HK test", "hktest.ledger", "Ledger 2", "Replaced", "ᚱ", () => clicks++);
            bool otherOwner = R("Someone else", "hktest.ledger", "Theirs", "", "ᚦ", () => { });
            bool badKey = R("HK test", "bad;key", "x", "", "ᚠ", () => { });
            bool second = cap >= 2 && R("HK test", "hktest.map", "Map", "The test's map", "X", () => { });   // not a rune: drawn as the fallback
            bool over = R("HK test", "hktest.third", "Third", "", "ᚢ", () => { });                         // one past the free places
            Check(first && replaced && !otherOwner && !badKey && (cap < 2 || second) && !over,
                "HK3 rules: register, same owner replaces, another owner refused, a bad key refused, the free places fill and the next is refused",
                $"first {first}, replaced {replaced}, other owner {otherOwner}, bad key {badKey}, second {(cap >= 2 ? second.ToString() : "(one free place: none)")}, past the free places {over}");

            InventoryGui.instance.Show(null);
            yield return Sec(1.5f);
            GameObject stone = GameObject.Find("VikingOS rune stone hktest.ledger");
            bool mapShown = GameObject.Find("VikingOS rune stone hktest.map") != null;
            Check(stone != null && (cap < 2 || mapShown), "HK4 the registered stones are on the Hall of Arms rune row",
                $"ledger {(stone != null)}, map {(cap >= 2 ? mapShown.ToString() : "(not registered: one free place)")}");
            if (stone != null) { stone.GetComponent<Button>()?.onClick.Invoke(); yield return null; }
            Check(clicks == 1, "HK5 a click on the stone runs the registering mod's callback once", $"{clicks} call(s)");
            yield return Shot("HK1-registered-runes");

            string hideKey = cap >= 2 ? "hktest.map" : "hktest.ledger";
            setVisible.Invoke(null, new object[] { hideKey, false });
            yield return Sec(1.5f);
            bool hidden = GameObject.Find("VikingOS rune stone " + hideKey) == null;
            setVisible.Invoke(null, new object[] { hideKey, true });
            yield return Sec(1.5f);
            Check(hidden && GameObject.Find("VikingOS rune stone " + hideKey) != null, "HK6 SetRuneVisible takes the stone off the row and puts it back (rebuilt once each)",
                $"{hideKey}: hidden {hidden}, back {GameObject.Find("VikingOS rune stone " + hideKey) != null}");

            R("HK test", "hktest.ledger", "Ledger", "throws", "ᚠ", () => throw new InvalidOperationException("HK test throw"));
            yield return Sec(1.5f);
            for (int k = 0; k < 3; k++) { GameObject s = GameObject.Find("VikingOS rune stone hktest.ledger"); s?.GetComponent<Button>()?.onClick.Invoke(); yield return null; }
            yield return Sec(1.5f);
            Check(GameObject.Find("VikingOS rune stone hktest.ledger") == null, "HK7 a stone whose callback throws three times is switched off; the Hall of Arms goes on",
                $"panel still there {(GameObject.Find("VikingOS rune stone Skills") != null)}");
            unregRune.Invoke(null, new object[] { "hktest.ledger" }); unregRune.Invoke(null, new object[] { "hktest.map" });
            InventoryGui.instance.Hide();
            yield return Sec(1f);

            // ---- VikingWidgets
            int measured = 0, drawn = 0; bool previewSeen = false;
            Func<float, bool, Vector2> measure = (scale, preview) => { measured++; if (preview) previewSeen = true; return new Vector2(160f * scale, 40f * scale); };
            Action<float, float, float, float, float, bool> draw = (x, y, w, h, scale, preview) => { drawn++; GUI.Label(new Rect(x + 6f, y + 6f, w - 12f, h - 12f), "HK widget"); GUI.color = Color.red; };
            bool wOk = (bool)regWidget.Invoke(null, new object[] { "HK test", "hktest.widget", "HK widget", "right", 0.9f, 0.4f, measure, draw });
            bool wOther = (bool)regWidget.Invoke(null, new object[] { "Someone else", "hktest.widget", "x", "left", 0.1f, 0.1f, measure, draw });
            yield return Sec(1f);
            Check(wOk && !wOther && measured > 0 && drawn > 0 && GUI.color == Color.white, "HK8 a registered widget is measured and drawn on the HUD, another owner's same key refused, and VikingOS puts the GUI colour back",
                $"registered {wOk}, other owner {wOther}, measured {measured}, drawn {drawn}");
            yield return Shot("HK2-registered-widget");

            ConfigFile cfg = vos.Instance.Config;
            bool bound = cfg.TryGetEntry(new ConfigDefinition("6 - HUD Widgets (other mods)", "hktest.widget X"), out ConfigEntry<float> wx);
            bool savedInPreset = false;
            try
            {
                BarrkUI.Layout.LayoutPresets.Save("VOS autotest HK", out _, english: true);
                string file = System.IO.Path.Combine(BarrkUI.Layout.LayoutPresets.Folder, "VOS autotest HK.json");
                savedInPreset = System.IO.File.ReadAllText(file).Contains("hktest.widget X");
                BarrkUI.Layout.LayoutPresets.Delete("VOS autotest HK", out _, english: true);
            }
            catch (Exception e) { Log("preset check: " + e.Message); }
            Check(bound && savedInPreset, "HK9 the widget's place is a local setting in \"6 - HUD Widgets (other mods)\" and layout presets carry it",
                $"setting bound {bound} (X {(bound ? wx.Value : -1):0.00}), in a saved preset {savedInPreset}");

            BarrkUI.Layout.LayoutEditor.SetActive(true);
            yield return Sec(1f);
            Check(previewSeen, "HK10 while the layout editor is open the widget is asked for its stand-in (preview) size", "");
            BarrkUI.Layout.LayoutEditor.SetActive(false);
            yield return Sec(0.5f);

            regWidget.Invoke(null, new object[] { "HK test", "hktest.widget", "HK widget", "right", 0.9f, 0.4f,
                (Func<float, bool, Vector2>)((s, p) => throw new InvalidOperationException("HK measure throw")), draw });
            yield return Sec(1f);
            int drawnBefore = drawn;
            yield return Sec(0.5f);
            Check(drawn == drawnBefore, "HK11 a widget whose measure throws three times is switched off; the HUD goes on", $"drawn since: {drawn - drawnBefore}");
            unregWidget.Invoke(null, new object[] { "hktest.widget" });
            yield return Sec(0.5f);
        }
    }
}
