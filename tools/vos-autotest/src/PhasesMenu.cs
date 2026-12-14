// VOSAutoTest, phase MM: VikingOS's menu pack (0.13.0) on the main menu, the loading screen and the boot splash.
// What a player sees on the main menu is looked at ON the main menu, before the run enters its world (MenuLook, called from Main for every
// run, so -Only MM works from a fresh start); phase MM reports it, and checks the Hud's loading picture once in the world. The boot splash
// runs before any plugin, so the rig checks it from the log and the splash's own pictures (run-autotest.ps1 -MenuPack).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BarrkUI.MenuPack;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        static readonly List<string[]> menuLook = new List<string[]>();   // {verdict, what, why}, reported by phase MM
        static bool menuLooked;

        static void Saw(bool ok, string what, string why) => menuLook.Add(new[] { ok ? "PASS" : "FAIL", what, why });

        IEnumerator MenuLook()
        {
            menuLooked = true;
            bool expect = Environment.GetEnvironmentVariable("VOS_MENU_PACK") == "1";
            MenuPackFile pack = MainMenuPack.Current();
            if (!expect)
            {
                Saw(pack == null, "with no menu pack installed, Valheim's own menu", pack != null ? "a pack was found: " + pack.Folder : "");
                yield break;
            }
            Saw(pack != null && pack.Name == "VOS test pack", "MM1 the test pack is found in BepInEx/config/VikingOS/MenuPack", pack != null ? pack.Name : "none");
            if (pack == null) yield break;
            FejdStartup fs = FejdStartup.instance;
            // the music loads in the background: give it up to 10 s
            float until = Time.realtimeSinceStartup + 10f;
            while (MainMenuPack.MusicApplied.Length == 0 && Time.realtimeSinceStartup < until) yield return null;
            Transform menu = fs.m_mainMenu.transform, logo = menu.Find("Logo"), title = menu.Find(MainMenuPack.TitleName);
            Saw(title != null && title.gameObject.activeInHierarchy && title.GetComponent<Image>()?.sprite != null && (logo == null || !logo.gameObject.activeInHierarchy),
                "MM2 the pack's title picture is where Valheim's logo was, and the logo is hidden",
                $"title {(title != null ? "there" : "missing")}, Valheim's logo {(logo == null ? "not found" : logo.gameObject.activeInHierarchy ? "STILL SHOWN" : "hidden")}");
            Transform bg = menu.parent != null ? menu.parent.Find(MainMenuPack.BackgroundName) : null;
            Saw(bg != null && bg.gameObject.activeInHierarchy && bg.GetSiblingIndex() < menu.GetSiblingIndex(), "MM3 the pack's background is up under the menu",
                bg != null ? $"index {bg.GetSiblingIndex()} under the menu's {menu.GetSiblingIndex()}" : "missing");
            var buttons = fs.m_menuList.GetComponentsInChildren<Button>(true).ToList();
            Func<string, bool> shown = m => buttons.Any(b => MainMenuPack.Click(b) == m && b.gameObject.activeInHierarchy);
            bool creditsGone = !shown("OnCredits");
            bool merchGone = fs.m_merchStoreButtonParent == null || !fs.m_merchStoreButtonParent.activeInHierarchy;
            bool changelogGone = fs.m_showChangelogButton == null || !fs.m_showChangelogButton.activeInHierarchy;
            Saw(creditsGone && merchGone && changelogGone, "MM4 the buttons the pack names are hidden (credits, merch, changelog)",
                $"credits {(creditsGone ? "hidden" : "SHOWN")}, merch {(merchGone ? "hidden" : "SHOWN")}, changelog {(changelogGone ? "hidden" : "SHOWN")}; applied: {string.Join(", ", MainMenuPack.Hidden.ToArray())}");
            bool start = shown("OnStartGame"), quit = shown("OnAbort");
            Saw(start && quit && !MainMenuPack.Hidden.Contains("start"), "MM5 Start Game and Quit stay, though the pack asked to hide \"start\" (refused)",
                $"Start Game {(start ? "shown" : "MISSING")}, Quit {(quit ? "shown" : "MISSING")}; buttons: {string.Join(", ", buttons.Select(MainMenuPack.Click).Where(m => m.Length > 0).Distinct().ToArray())}");
            AudioSource src = MusicMan.instance != null ? MusicMan.instance.m_musicSource : null;
            Saw(MainMenuPack.MusicApplied.Length > 0 && src != null && src.clip != null && src.clip.name == MainMenuPack.MusicApplied && src.isPlaying,
                "MM6 the pack's music plays as the menu's music (Valheim's own player, mixer and volume)",
                $"applied \"{MainMenuPack.MusicApplied}\", playing \"{(src != null && src.clip != null ? src.clip.name : "nothing")}\" ({(src != null && src.isPlaying ? "playing" : "not playing")}, volume {(src != null ? src.volume : 0f):0.00})");
            yield return Shot("MM1-main-menu");
        }

        IEnumerator PhaseMM()
        {
            if (!menuLooked) { Result("SKIP", "the main menu", "NOT ASSESSED: the menu was not looked at in this run"); yield break; }
            foreach (string[] r in menuLook) Result(r[0], r[1], r[2]);
            if (Environment.GetEnvironmentVariable("VOS_MENU_PACK") != "1") { Result("SKIP", "MM7 the loading screen", "NOT ASSESSED: no menu pack in this run (run-autotest.ps1 -MenuPack)"); yield break; }
            Image img = Hud.instance != null ? Hud.instance.m_loadingImage : null;
            Check(img != null && img.sprite != null && img.sprite.name.StartsWith("VikingOS menu pack") && MainMenuPack.HudLoadingApplied,
                "MM7 the Hud's loading screen shows the pack's picture", img != null && img.sprite != null ? img.sprite.name : "no picture");
            Check(MainMenuPack.MenuLoadingApplied, "MM8 the menu's loading overlay shows it too", MainMenuPack.MenuLoadingApplied ? "" : "not applied (see the [menu pack] lines)");
        }
    }
}
