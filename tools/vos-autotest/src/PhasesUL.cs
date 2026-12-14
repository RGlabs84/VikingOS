// VOSAutoTest phases U and L: the two studio standards, in the live game.
//
// U  Menus schema v2 (libs-Tools/IMPLEMENTATIONS/MENUS-SCHEMA-V2.md): the registry's rules on real windows. The F10 menu is the
//    window a lone player can open: it opens, sits on the screen even when its saved place is far off it (rule 4), is not taller
//    than the screen (5), takes the cursor and the player's input (8), holds the pause menu back (8b), stays up over the
//    inventory (it is registered withInventory) and closes when another VikingOS window opens (10). The Hall of Arms on P closes
//    when the inventory or the map comes up (9) and shows its Close strip only while it stands alone (6). The chat's three
//    pickers close each other and never a window (10, per group), and stay on the screen (4, 5).
//    The trade window is opened with nobody on the other end (TradeRpc.ForTesting.Begin): another window opening must not
//    cancel the trade, a chat picker opens beside it, and closing it calls the trade off. The quest windows need the
//    VALtimaOnline mod and are not opened here.
// L  9L (libs-Tools/IMPLEMENTATIONS/9L-LOCALIZATION.md), after Njord's PhasesL.cs: for each of the ten languages,
//    Localization.SetLanguage (the game settings' own path), then every token both ways VikingOS shows it (VosText.L for its own
//    windows, Localization.Localize for what Valheim draws) against the repo's Translations/<Language>/vikingos.json exactly; a
//    line with words put in; a sentence from another machine turned back into the language; the Hall of Arms rebuilt in the
//    language; screenshots for German, Russian, Chinese, Japanese and Korean. Then the player's override folder and the English
//    fallback, and the language is put back.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BarrkUI;
using BarrkUI.ChatOverhaul;
using BarrkUI.Configuration;
using BarrkUI.HallOfArms;
using BarrkUI.Layout;
using BarrkUI.Trading;
using BarrkUI.UI;
using UnityEngine;
using UnityEngine.UI;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        static bool GuiOnScreen(Rect r) => r.width > 0f && r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= Screen.width + 0.5f && r.yMax <= Screen.height + 0.5f;
        static string G(Rect r) => $"[{r.x:0},{r.y:0} {r.width:0}x{r.height:0}]";
        static string OpenWindows() => string.Join(", ", VosWindows.State().Where(kv => kv.Value).Select(kv => kv.Key).DefaultIfEmpty("none"));

        // What is holding the player's input, when Player.TakeInput() says no: vanilla's own reasons and VikingOS's claims by id.
        static string WhyNoInput()
        {
            var why = new List<string>();
            try { if (ChatTyping()) why.Add("the chat's own input is focused (the player is typing)"); else if (Chat.instance != null && Chat.instance.HasFocus()) why.Add("Chat.HasFocus (a claim, not typing)"); } catch { }
            try { if (Console.IsVisible()) why.Add("Console"); } catch { }
            try { if (TextInput.IsVisible()) why.Add("TextInput"); } catch { }
            try { if (StoreGui.IsVisible()) why.Add("StoreGui"); } catch { }
            try { if (InventoryGui.IsVisible()) why.Add("InventoryGui"); } catch { }
            try { if (Menu.IsVisible()) why.Add("Menu"); } catch { }
            try { if (Minimap.IsOpen()) why.Add("Minimap"); } catch { }
            try { if (GameCamera.InFreeFly()) why.Add("free fly"); } catch { }
            try
            {
                why.Add("input claims [" + string.Join(", ", SharedUI.UIFocus._inputBlockWindows) + "]");
                why.Add("cursor claims [" + string.Join(", ", SharedUI.UIFocus._cursorWindows) + "]");
                why.Add("text focus [" + string.Join(", ", SharedUI.UIFocus._textFocusWindows) + "]");
            }
            catch (Exception e) { why.Add("claims unreadable: " + e.Message); }
            why.Add($"cursor visible {Cursor.visible}");
            return string.Join("; ", why);
        }

        // The game's own chat focus, without the claims the UIFocus patch adds to Chat.HasFocus().
        static bool ChatTyping()
        {
            Chat c = Chat.instance;
            return c != null && c.m_chatWindow != null && c.m_chatWindow.gameObject.activeInHierarchy && c.m_input != null && c.m_input.isFocused;
        }

        static bool AnyClaim() => SharedUI.UIFocus._inputBlockWindows.Count > 0 || SharedUI.UIFocus._textFocusWindows.Count > 0;

        // The input comes back within a few frames of the last window closing (the registry releases its claims on its next pass,
        // and the game's own menus count as visible for two frames after they close): wait for it, and say what held it if not.
        IEnumerator InputBack(string name)
        {
            Player p = Player.m_localPlayer;
            string first = p.TakeInput() ? null : WhyNoInput();
            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => p.TakeInput(), 4f);
            if (!waitOk && ChatTyping() && !AnyClaim())
            {
                // The pickers hand the keyboard to the chat line (an emoji or a name is typed into it): that is the player typing,
                // not a window holding the game. Leave the chat as Esc does, and the input has to come back with nothing else held.
                string held = WhyNoInput();
                Chat c = Chat.instance;
                if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                c.m_input.gameObject.SetActive(false);
                yield return WaitFor(() => p.TakeInput(), 4f);
                Check(waitOk, name, waitOk ? $"the chat line was left focused for typing and no VikingOS claim was standing ({held}); the input came back on leaving the chat" : $"still held after leaving the chat by: {WhyNoInput()} (open: {OpenWindows()})");
                yield break;
            }
            Check(waitOk, name, waitOk ? (first == null ? "at once" : $"after {Time.realtimeSinceStartup - t0:0.00} s; held by: {first}") : $"still held after 4 s by: {WhyNoInput()} (open: {OpenWindows()})");
        }

        // ------------------------------------------------------------------------------------------ U: the window rules
        IEnumerator PhaseU()
        {
            if (InventoryGui.IsVisible()) { Gui.Hide(); yield return Sec(1f); }
            Player p = Player.m_localPlayer;
            VosWindows.CloseAll();
            yield return Sec(0.5f);

            var ids = VosWindows.State().Select(kv => kv.Key).ToList();
            foreach (string want in new[] { "VikingOS.LayoutMenu", "VikingOS.HallOfArms", "VikingOS.Trade", "VikingOS.EmojiPicker", "VikingOS.GifPicker", "VikingOS.PlayerPicker" })
                Check(ids.Contains(want), $"registry: {want} is registered", ids.Contains(want) ? "" : "registered: " + string.Join(", ", ids));
            Check(!VosWindows.AnyModalOpen && p.TakeInput(), "with no window open the player has the input", $"open: {OpenWindows()}, TakeInput {p.TakeInput()}");

            // The patches every window leans on.
            var menuShow = HarmonyLib.Harmony.GetPatchInfo(HarmonyLib.AccessTools.Method(typeof(Menu), nameof(Menu.Show)));
            Check(menuShow != null && menuShow.Prefixes.Any(x => x.owner == BarrkUI.Plugin.PluginGUID), "rule 8b: the pause-menu gate is in place", "");
            var wheelMethod = HarmonyLib.AccessTools.Method(typeof(ZInput), "Internal_GetMouseScrollWheel");
            var wheel = wheelMethod != null ? HarmonyLib.Harmony.GetPatchInfo(wheelMethod) : null;
            Check(wheel != null && wheel.Postfixes.Any(x => x.owner == BarrkUI.Plugin.PluginGUID), "rule 8: the mouse-wheel gate is in place", wheelMethod == null ? "ZInput.Internal_GetMouseScrollWheel not found" : "");

            // ---- the F10 menu ----
            float savedX = ConfigManager.layoutMenuX.Value, savedY = ConfigManager.layoutMenuY.Value;
            ConfigManager.layoutMenuX.Value = 99999f;   // a place saved on a far bigger screen
            ConfigManager.layoutMenuY.Value = 99999f;
            Try(() => LayoutEditor.SetActive(true), "opening the F10 menu");
            yield return Sec(1.2f);
            Rect f10 = LayoutMenu.CurrentRect;
            Check(LayoutEditor.Active && LayoutMenu.IsWindowOpen && VosWindows.IsOpen(LayoutMenu.WindowId), "F10: the layout menu opens as a registered window", $"edit mode {LayoutEditor.Active}, window {LayoutMenu.IsWindowOpen}");
            Check(GuiOnScreen(f10), "rule 4: a place saved far off the screen is pulled back onto it", $"{G(f10)} on {Screen.width}x{Screen.height}");
            Check(f10.height <= Screen.height + 0.5f, "rule 5: the window is not taller than the screen", $"{f10.height:0} of {Screen.height}");
            Check(VosWindows.AnyModalOpen && !p.TakeInput(), "rule 8: while it is open the player has no input", $"TakeInput {p.TakeInput()}");
            Check(VosWindows.SwallowsMenu, "rule 8b: the pause menu is held back while it is open", "");
            bool menuWas = Menu.IsActive();
            Try(() => Menu.instance.Show(), "asking for the pause menu");
            yield return Sec(0.4f);
            Check(!menuWas && !Menu.IsActive(), "rule 8b: the pause menu does not open over it", $"Menu.IsActive {Menu.IsActive()}");
            if (Menu.IsActive()) { Menu.instance.Hide(); yield return Sec(0.5f); }
            yield return Shot("U1-f10-menu");

            Gui.Show(null);
            yield return Sec(1.5f);
            Check(InventoryGui.IsVisible() && LayoutMenu.IsWindowOpen, "rule 9: the F10 menu stays up over the inventory (that is its job)", $"inventory {InventoryGui.IsVisible()}, window {LayoutMenu.IsWindowOpen}");
            Gui.Hide();
            yield return Sec(0.8f);

            // rule 10: another window of the mod opens, this one closes (and leaves edit mode the way F10 does).
            HallOfArmsWindow._open = true;
            bool stayed = VosWindows.Opening(HallOfArmsWindow.WindowId);
            yield return Sec(1.2f);
            Check(stayed && HallOfArmsWindow.Open && !LayoutMenu.IsWindowOpen && !LayoutEditor.Active, "rule 10: opening the Hall of Arms closes the F10 menu and leaves edit mode", $"open: {OpenWindows()}, edit mode {LayoutEditor.Active}");
            ConfigManager.layoutMenuX.Value = savedX;
            ConfigManager.layoutMenuY.Value = savedY;

            // ---- the Hall of Arms on its own ----
            Check(HallOfArmsPanel.WindowChrome != null, "rule 6: the Hall of Arms on its own shows a Close button and its footer", HallOfArmsPanel.WindowChrome != null ? HallOfArmsPanel.WindowChrome.name : "no chrome shown");
            if (HallOfArmsPanel.WindowChrome != null)
            {
                var texts = HallOfArmsPanel.WindowChrome.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => t.text).ToList();
                Check(texts.Any(t => t == VosText.L("vos_ui_close")) && texts.Any(t => t == VosText.L("vos_hall_footer", HallOfArmsWindow.KeyName())), "rule 6: they read Close and how to close", string.Join(" | ", texts));
            }
            Check(!p.TakeInput(), "rule 8: while the Hall of Arms is open the player has no input", $"TakeInput {p.TakeInput()}");
            yield return Shot("U2-hall-window");
            Gui.Show(null);
            yield return Sec(2f);
            Check(!HallOfArmsWindow.Open && InventoryGui.IsVisible(), "rule 9: the inventory coming up closes the Hall of Arms window", $"open: {OpenWindows()}");
            Check(HallOfArmsPanel.WindowChrome == null, "rule 6: inside the inventory the Close strip is not shown", "");
            Gui.Hide();
            yield return Sec(1f);

            HallOfArmsWindow._open = true;
            VosWindows.Opening(HallOfArmsWindow.WindowId);
            yield return Sec(1f);
            Try(() => Minimap.instance.SetMapMode(Minimap.MapMode.Large), "opening the map");
            yield return Sec(1.2f);
            Check(!HallOfArmsWindow.Open, "rule 9: the map coming up closes the Hall of Arms window", $"open: {OpenWindows()}");
            Try(() => Minimap.instance.SetMapMode(Minimap.MapMode.Small), "closing the map");
            yield return Sec(1.2f);
            yield return InputBack("with every window closed the player has the input back");

            // ---- the chat's pickers: side lists in a group of their own ----
            // The chat strip is drawn where the chat box is, so the box is put up first (what an incoming line does); run 5 asked
            // for the strip with the box hidden and was rightly told there was none.
            Gui.Show(null);
            float stripT0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - stripT0 < 2f) { if (Chat.instance != null) Chat.instance.m_hideTimer = 0f; yield return null; }
            bool haveStrip = ChatOverhaulWindow.TryGetStripRect(out Rect strip, out bool twoRows);
            if (haveStrip) Check(GuiOnScreen(strip), "the chat strip is drawn on the screen", $"{G(strip)}, two rows {twoRows}");
            else Result("INFO", "the chat strip", "not drawn with the inventory open and the chat box up (it is drawn while typing): checked in phase C's screenshot only");
            Try(EmojiPicker.ToggleBrowse, "opening the emoji picker");
            yield return Sec(1f);
            Check(EmojiPicker.BrowseOpen && VosWindows.IsOpen(EmojiPicker.RegistryId) && GuiOnScreen(EmojiPicker.PanelRect), "the emoji picker opens on the screen (rules 4, 5)", $"{G(EmojiPicker.PanelRect)}");
            Check(InventoryGui.IsVisible(), "a picker opening does not close the inventory", "");
            yield return Shot("U3-emoji-picker");
            Try(GifPicker.Toggle, "opening the GIF picker");
            yield return Sec(1f);
            Check(GifPicker.IsOpen && !EmojiPicker.BrowseOpen, "rule 10: opening the GIF picker closes the emoji picker", $"open: {OpenWindows()}");
            Check(GuiOnScreen(GifPicker.PanelRect), "the GIF picker is on the screen (rules 4, 5)", G(GifPicker.PanelRect));
            Try(() => PlayerPicker.Open("vos_chat_picker_whisper", (name, uid) => { }), "opening the player picker");
            yield return Sec(1f);
            Check(PlayerPicker.IsOpen && !GifPicker.IsOpen, "rule 10: opening the player picker closes the GIF picker", $"open: {OpenWindows()}");
            Check(GuiOnScreen(PlayerPicker.PanelRect), "the player picker is on the screen (rules 4, 5)", G(PlayerPicker.PanelRect));
            yield return Shot("U4-player-picker");
            VosWindows.CloseAll();
            yield return Sec(0.8f);
            Check(!PlayerPicker.IsOpen && !EmojiPicker.BrowseOpen && !GifPicker.IsOpen, "every picker closes", $"open: {OpenWindows()}");
            Gui.Hide();
            yield return Sec(0.8f);

            // ---- the trade window: a session with nobody on the other end (TradeRpc.ForTesting.Begin sends nothing) ----
            long self = ZNet.instance != null ? ZNet.instance.LocalPlayerCharacterID.UserID : 0L;
            if (Try(() => TradeRpc.ForTesting.Begin(TradeRpc.Phase.Open, "Hallwarden", self), "starting a trade with nobody on the other end"))
            {
                yield return Sec(1.5f);
                bool up = TradeWindow.IsOpen && VosWindows.IsOpen(TradeWindow.WindowId);
                Check(up, "trade: the window opens as a registered window", $"state {TradeRpc.State}, open: {OpenWindows()}");
                if (up)
                {
                    Check(GuiOnScreen(TradeWindow.Window.Rect), "trade: the window is on the screen and no taller than it (rules 4, 5)", G(TradeWindow.Window.Rect));
                    Check(!p.TakeInput(), "trade: while it is open the player has no input (rule 8)", $"TakeInput {p.TakeInput()}");

                    HallOfArmsWindow._open = true;
                    bool newcomerStayed = VosWindows.Opening(HallOfArmsWindow.WindowId);
                    yield return Sec(0.8f);
                    Check(!newcomerStayed && !HallOfArmsWindow.Open && TradeWindow.IsOpen && TradeRpc.State == TradeRpc.Phase.Open,
                        "rule 10: another window opening does not cancel a trade (the newcomer is shut instead)", $"open: {OpenWindows()}, trade {TradeRpc.State}");

                    Gui.Show(null);
                    yield return Sec(1.5f);
                    Check(TradeWindow.IsOpen && InventoryGui.IsVisible(), "rule 9: the trade window stays up with the inventory (items are dragged in from the bag)", $"open: {OpenWindows()}");
                    Try(EmojiPicker.ToggleBrowse, "opening the emoji picker beside the trade");
                    yield return Sec(0.8f);
                    Check(EmojiPicker.BrowseOpen && TradeWindow.IsOpen && TradeRpc.State == TradeRpc.Phase.Open, "a chat picker opens beside a trade without closing it", $"open: {OpenWindows()}");
                    Try(EmojiPicker.CloseBrowse, "closing the emoji picker");
                    yield return Shot("U5-trade-window");

                    Try(TradeWindow.CloseAndCancel, "closing the trade window");
                    yield return Sec(1f);
                    Check(!TradeWindow.IsOpen && TradeRpc.State == TradeRpc.Phase.Idle, "trade: closing the window calls the trade off, once, and nothing is left open", $"state {TradeRpc.State}, open: {OpenWindows()}");
                    Gui.Hide();
                    yield return Sec(0.8f);
                }
            }
            yield return InputBack("after the trade test the player has the input back");

        }

        // Rule 7 as amended on 2026-12-13: U13 and U14 (PhasesTips.cs), a phase of its own so it can run alone (-Only UT).
        IEnumerator PhaseUT()
        {
            if (InventoryGui.IsVisible()) { Gui.Hide(); yield return Sec(1f); }
            VosWindows.CloseAll();
            yield return Sec(0.5f);
            yield return TipChecks();
            yield return InputBack("after the tooltip checks the player has the input back");
        }

        // ------------------------------------------------------------------------------------------ L: the languages
        static readonly string[] Langs9L = { "English", "German", "French", "Spanish", "Portuguese_Brazilian", "Russian", "Polish", "Chinese", "Korean", "Japanese" };
        static readonly HashSet<string> ShotLangs = new HashSet<string> { "German", "Russian", "Chinese", "Japanese", "Korean" };
        static readonly Regex MissingToken = new Regex(@"\[[A-Za-z0-9_]+\]");

        static string BepLog()
        {
            try
            {
                string path = Path.Combine(BepInEx.Paths.BepInExRootPath, "LogOutput.log");
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var r = new StreamReader(fs, Encoding.UTF8)) return r.ReadToEnd();
            }
            catch (Exception) { return ""; }
        }

        IEnumerator PhaseL()
        {
            Localization loc = Localization.instance;
            string was = loc.GetSelectedLanguage();
            string dir = Environment.GetEnvironmentVariable("VOS_AUTOTEST_TRANSLATIONS");
            int total = VosText.English.Count;

            var expect = new Dictionary<string, Dictionary<string, string>>();
            foreach (string lang in Langs9L)
            {
                string path = dir != null ? Path.Combine(dir, lang, "vikingos.json") : null;
                if (path != null && File.Exists(path)) expect[lang] = VosFlatJson.Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            Check(expect.Count == Langs9L.Length, "9L: expected words read", $"{expect.Count} of {Langs9L.Length} language files from {dir ?? "(VOS_AUTOTEST_TRANSLATIONS not set)"}");
            if (expect.Count == 0) yield break;

            var loaded = VosLocalization.Loaded;
            Check(Langs9L.All(l => loaded.TryGetValue(l, out int n) && n == total), "9L: all ten languages loaded, every key",
                string.Join(", ", loaded.Select(kv => $"{kv.Key} {kv.Value}")) + $" (of {total})");
            Check(loaded.TryGetValue("Swedish", out int sw) && sw == 1, "9L: a player's override folder adds a language",
                $"Swedish: {(loaded.ContainsKey("Swedish") ? sw.ToString() : "not loaded")} key(s), want 1 (the unknown key in the same file is ignored)");
            string bep = BepLog();
            Check(bep.Contains("broken.json skipped"), "9L: a broken translation file is skipped with a warning, never an error", bep.Contains("broken.json skipped") ? "warning logged" : "no 'broken.json skipped' line");
            // the detail quotes VikingOS's own line (another mod's localization line can come first: the quest mod's did in run 20261213-220942)
            Check(bep.Contains("Localization: 11 languages"), "9L: the log names the languages", bep.Split('\n').FirstOrDefault(l => l.Contains("Localization: 11 languages")) ?? "no line");
            Check(File.Exists(Path.Combine(VosLocalization.OverrideDir, VosLocalization.TemplateFile)), "9L: TEMPLATE-English.json is written beside the overrides", VosLocalization.OverrideDir);

            string wireKey = VosText.English.Keys.FirstOrDefault(k => k.StartsWith("vos_wire_", StringComparison.Ordinal) && VosText.English[k].Contains("$1") && !VosText.English[k].Contains("$2"));
            foreach (string lang in Langs9L)
            {
                if (!expect.TryGetValue(lang, out var want)) continue;
                loc.SetLanguage(lang);
                yield return null;

                var bad = new List<string>();
                int n = 0;
                foreach (var kv in VosText.English)
                {
                    n++;
                    string exp = want.TryGetValue(kv.Key, out string w) && !string.IsNullOrEmpty(w) ? w : kv.Value;
                    string own = VosText.L(kv.Key);
                    string game = loc.Localize("$" + kv.Key);
                    if (own != exp) bad.Add($"{kv.Key}: L '{own}' want '{exp}'");
                    else if (game != exp && !exp.Contains("$")) bad.Add($"{kv.Key}: Localize '{game}' want '{exp}'");   // a text with $1 in it is only ever shown through VosText
                }
                Check(bad.Count == 0 && VosText.Language == lang, $"9L {lang}: every word as the file says",
                    bad.Count == 0 ? $"{n} of {n} tokens (VosText.Language {VosText.Language})" : $"{bad.Count} of {n} wrong: " + string.Join(" || ", bad.Take(5)));

                var leftover = VosText.English.Keys.Where(k => MissingToken.IsMatch(VosText.L(k)) && !MissingToken.IsMatch(VosText.English[k])).Take(5).ToList();
                Check(leftover.Count == 0, $"9L {lang}: no word reads as a missing [token]", string.Join(", ", leftover));

                string arrows = VosText.L("vos_hall_slot_arrows", 2);
                Check(arrows.Contains("2") && !arrows.Contains("$"), $"9L {lang}: a number is put into its sentence", arrows);

                if (wireKey != null)
                {
                    string sent = VosText.En(wireKey, "Wubarrk");
                    string shown = VosText.FromWire(sent);
                    Check(shown == VosText.L(wireKey, "Wubarrk"), $"9L {lang}: an English line from another machine is shown in the language", $"sent '{sent}' shown '{shown}'");
                }

                // The Hall of Arms is rebuilt in the language: an empty slot's hover heading is the slot's name as the file says.
                Gui.Show(null);
                yield return Sec(2.5f);
                RectTransform panel = CompactPanel;
                SlotDef helm = SlotRegistry.Get("helm");
                Transform socket = panel != null && helm != null ? Socket(panel, helm.Label) : null;
                InventoryElement cell = socket != null ? socket.GetComponentInChildren<InventoryElement>(true) : null;
                string wantHelm = want.TryGetValue("vos_hall_slot_helm", out string h) && !string.IsNullOrEmpty(h) ? h : "Helm";
                Check(socket != null && cell != null && cell.m_tooltip != null && (cell.m_tooltip.m_topic == wantHelm || Player.m_localPlayer.GetInventory().GetItemAt(ArmsEngine.PlayerBox.PosOf(CellOf("helm")).x, ArmsEngine.PlayerBox.PosOf(CellOf("helm")).y) != null),
                    $"9L {lang}: the Hall of Arms is rebuilt in the language and its object names stay English", socket == null ? "no 'Socket Helm' object" : $"hover heading '{(cell != null && cell.m_tooltip != null ? cell.m_tooltip.m_topic : "?")}' want '{wantHelm}'");
                if (ShotLangs.Contains(lang))
                {
                    yield return Shot("L-" + lang + "-inventory");
                    Gui.Hide();
                    yield return Sec(0.8f);
                    Try(() => LayoutEditor.SetActive(true), "opening the F10 menu in " + lang);
                    yield return Sec(1.2f);
                    Check(GuiOnScreen(LayoutMenu.CurrentRect), $"9L {lang}: the F10 menu still fits the screen", G(LayoutMenu.CurrentRect));
                    yield return Shot("L-" + lang + "-f10");
                    Try(() => LayoutEditor.SetActive(false), "closing the F10 menu");
                    yield return Sec(0.6f);
                }
                else
                {
                    Gui.Hide();
                    yield return Sec(0.8f);
                }
                // The strip is drawn while the chat is up: F10's edit mode shows it (run 6 read it after F10 had closed, found no
                // strip and said nothing, which dropped ten checks without a line). Read it with edit mode on, and say so if absent.
                Try(() => LayoutEditor.SetActive(true), "showing the chat strip in " + lang);
                yield return Sec(0.9f);
                if (ChatOverhaulWindow.TryGetStripRect(out Rect strip, out bool two))
                    Check(strip.width <= Screen.width + 0.5f, $"9L {lang}: the chat strip is no wider than the screen", $"{G(strip)}, two rows {two}");
                else
                    Result("SKIP", $"9L {lang}: the chat strip is no wider than the screen", "the strip was not drawn, so its width was not read");
                Try(() => LayoutEditor.SetActive(false), "leaving edit mode");
                yield return Sec(0.5f);
            }

            // A key the override language lacks stays English.
            loc.SetLanguage("Swedish");
            yield return null;
            string other = VosText.English.Keys.First(k => k != "vos_ui_close");
            Check(VosText.L("vos_ui_close") == "Stang" && VosText.L(other) == VosText.English[other], "9L: a language with one word shows English for the rest", $"vos_ui_close '{VosText.L("vos_ui_close")}', {other} '{VosText.L(other)}'");

            loc.SetLanguage(was);
            yield return Sec(0.5f);
            Check(VosText.Language == was && VosText.L("vos_ui_close") == (was == "English" ? "Close" : VosText.L("vos_ui_close")), "9L: the language is put back", $"{VosText.Language}");
        }

        static int CellOf(string key) => ArmsEngine.PlayerBox.Cells.TryGet(key, out int c) ? c : 0;
    }
}
