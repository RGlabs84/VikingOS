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
            if (Environment.GetEnvironmentVariable("VOS_MENU_PACK") == "example") { yield return ExampleLook(pack); yield break; }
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
            yield return SceneLook(fs, pack);
        }

        // the replacement scene (0.13.0, the scene-API page): the test pack's scene.json (9 pieces of Valheim's, one that does not exist) and
        // the guards bundle the rig copies in
        IEnumerator SceneLook(FejdStartup fs, MenuPackFile pack)
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (!MenuSceneHost.Done && Time.realtimeSinceStartup < until) yield return null;
            GameObject root = MenuSceneHost.Root;
            Saw(MenuSceneHost.Done && root != null && root.activeInHierarchy && MenuSceneHost.Placed == 9,
                "MS1 the scene's pieces stand behind the menu (9 of Valheim's own build pieces)", $"built {MenuSceneHost.Done}, placed {MenuSceneHost.Placed}, not placed {MenuSceneHost.Missing}");
            Saw(MenuSceneHost.Missing == 1 && MenuSceneHost.MissingNames.Contains("vos_no_such_piece"), "MS2 a piece the game does not have is left out and named in the log",
                string.Join(", ", MenuSceneHost.MissingNames.ToArray()));
            if (root == null) yield break;
            var scripts = root.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m != null && !MenuSceneHost.IsUnity(m.GetType())).Select(m => m.GetType().Name).Distinct().ToList();
            int bodies = root.GetComponentsInChildren<Rigidbody>(true).Length, colliders = root.GetComponentsInChildren<Collider>(true).Count(c => c.enabled);
            Saw(scripts.Count == 0 && bodies == 0 && colliders == 0, "MS3 no script but Unity's own is left in the scene (data, never code), no physics, no collider on",
                $"{MenuSceneHost.Stripped} removed; left: {(scripts.Count > 0 ? string.Join(", ", scripts.ToArray()) : "none")}, rigidbodies {bodies}, colliders on {colliders}");
            Transform fire = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "fire_pit");
            int fireLights = fire != null ? fire.GetComponentsInChildren<Light>().Count(l => l.enabled) : 0;
            Saw(fireLights > 0, "MS4 the fire pit burns (its own flame and light)", $"{fireLights} light(s) on in fire_pit");
            Vector3 want = fs.m_characterPreviewPoint.position;   // the character spot moved by the pack: [3, 0, 3] from the origin
            yield return new WaitForSecondsRealtime(2f);
            float camOff = Vector3.Distance(fs.m_mainCamera.transform.position, fs.m_cameraMarkerMain.position);
            Saw(MenuSceneHost.CameraMoved && camOff < 0.5f, "MS5 the menu's camera stands at the scene's camera spot",
                $"camera {fs.m_mainCamera.transform.position}, spot {fs.m_cameraMarkerMain.position} ({camOff:0.00} m apart)");
            Saw(MenuSceneHost.CharacterMoved, "MS6 the character select's spot moved to the one the pack names", $"character spot {want}");
            Saw(MenuSceneHost.HiddenProps.Count > 0, "MS7 Valheim's own props inside the scene are hidden; its ground, sea and sky stay",
                MenuSceneHost.HiddenProps.Count > 0 ? string.Join(", ", MenuSceneHost.HiddenProps.Distinct().Take(12).ToArray()) : "nothing hidden");
            if (pack.SceneBundle == null) menuLook.Add(new[] { "SKIP", "MS8 an asset bundle's prefab stands in the scene", "NOT ASSESSED: no test bundle in this run (TerroritySmellatory's guards bundle not found)" });
            else
            {
                Transform b = root.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Bundle "));
                Saw(MenuSceneHost.BundlePlaced && b != null && b.GetComponentsInChildren<Renderer>().Length > 0, "MS8 an asset bundle's prefab stands in the scene, its scripts removed",
                    b != null ? $"{b.name}: {b.GetComponentsInChildren<Renderer>().Length} renderer(s), {b.GetComponentsInChildren<Animator>().Length} animator(s)" : "no bundle placed");
            }
            yield return Shot("MS1-menu-scene");
        }

        // -ExampleScene: the example scene's pictures for its review page (the main menu, then the character select), and what was placed
        IEnumerator ExampleLook(MenuPackFile pack)
        {
            Saw(pack != null && pack.Scene != null, "EX1 the example pack and its scene are found", pack != null ? pack.Name + ", scene " + (pack.Scene ?? "none") : "none");
            if (pack == null) yield break;
            float until = Time.realtimeSinceStartup + 30f;
            while (!MenuSceneHost.Done && Time.realtimeSinceStartup < until) yield return null;
            Saw(MenuSceneHost.Done && MenuSceneHost.Placed == 24 && MenuSceneHost.Missing == 0, "EX2 every one of the example scene's 24 pieces is placed",
                $"placed {MenuSceneHost.Placed}, not placed {MenuSceneHost.Missing} ({string.Join(", ", MenuSceneHost.MissingNames.ToArray())}); hidden: {string.Join(", ", MenuSceneHost.HiddenProps.Distinct().Take(12).ToArray())}");
            FejdStartup fs = FejdStartup.instance;
            // the run's own test character, selected BEFORE any picture: the main menu shows the selected character standing at the spot too
            // (run 20261213-204913's main-menu pictures showed one of the player's real characters; only the character select had been fixed)
            PlayerProfile own = EnsureCharacter();   // made and saved in the run's own save folder
            // the menu keeps its profile list once loaded (FejdStartup.ShowCharacterSelection reloads only when it is null): drop it, so the
            // character just made is in it
            SaveSystem.InvalidateCache();
            fs.m_profiles = null;
            fs.SetSelectedProfile(own.GetFilename());
            fs.UpdateCharacterList();
            yield return new WaitForSecondsRealtime(1.5f);
            Func<bool> ours = () => fs.m_profiles != null && fs.m_profileIndex >= 0 && fs.m_profileIndex < fs.m_profiles.Count && fs.m_profiles[fs.m_profileIndex].GetFilename() == own.GetFilename();
            Saw(ours(), "EX6 the main menu shows the run's own test character (never one of the player's real ones)",
                ours() ? own.GetName() : $"index {fs.m_profileIndex} of {fs.m_profiles?.Count ?? 0}: another character; NO pictures taken");
            if (!ours()) yield break;
            // today's default menu for comparison: the scene off, Valheim's own props and camera back, one picture, then the scene again
            if (MenuSceneHost.Root != null)
            {
                Vector3 at = fs.m_cameraMarkerMain.position; Quaternion rot = fs.m_cameraMarkerMain.rotation;
                Transform title = fs.m_mainMenu.transform.Find(MainMenuPack.TitleName), logo = fs.m_mainMenu.transform.Find("Logo");
                if (title != null) title.gameObject.SetActive(false);
                if (logo != null) logo.gameObject.SetActive(true);
                MenuSceneHost.Root.SetActive(false);
                foreach (Renderer r in MenuSceneHost.HiddenRenderers) if (r != null) r.enabled = true;
                foreach (Behaviour b in MenuSceneHost.HiddenBehaviours) if (b != null) b.enabled = true;
                fs.m_cameraMarkerMain.SetPositionAndRotation(MenuSceneHost.ValheimCameraAt, MenuSceneHost.ValheimCameraRot);
                fs.m_mainCamera.transform.SetPositionAndRotation(MenuSceneHost.ValheimCameraAt, MenuSceneHost.ValheimCameraRot);
                yield return new WaitForSecondsRealtime(2f);
                yield return Shot("EX0-default-main-menu");
                foreach (Renderer r in MenuSceneHost.HiddenRenderers) if (r != null) r.enabled = false;
                foreach (Behaviour b in MenuSceneHost.HiddenBehaviours) if (b != null) b.enabled = false;
                MenuSceneHost.Root.SetActive(true);
                if (title != null) title.gameObject.SetActive(true);
                if (logo != null) logo.gameObject.SetActive(false);
                fs.m_cameraMarkerMain.SetPositionAndRotation(at, rot);
                fs.m_mainCamera.transform.SetPositionAndRotation(at, rot);
            }
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot("EX1-example-main-menu");
            // the run's own character (never a real one from the Steam cloud list: its name must not reach a review page)
            fs.OnStartGame();   // Valheim's own character select, at the scene's character spot
            yield return new WaitForSecondsRealtime(1f);
            fs.SetSelectedProfile(own.GetFilename());
            fs.UpdateCharacterList();
            yield return new WaitForSecondsRealtime(3f);
            Saw(ours(), "EX5 the character select shows the run's own test character (never one of the player's real ones)",
                ours() ? own.GetName() : $"index {fs.m_profileIndex} of {fs.m_profiles?.Count ?? 0}: another character; NO picture taken");
            if (!ours()) { fs.OnSelelectCharacterBack(); yield return new WaitForSecondsRealtime(2f); yield break; }
            if (fs.m_csFileSource != null) fs.m_csFileSource.gameObject.SetActive(false);
            Saw(fs.m_playerInstance != null && Vector3.Distance(fs.m_playerInstance.transform.position, fs.m_characterPreviewPoint.position) < 0.5f && fs.m_playerInstance.GetComponentsInChildren<Renderer>().Any(r => r.enabled),
                "EX4 the character stands, seen, at the example scene's character spot", fs.m_playerInstance != null ? $"{fs.m_playerInstance.transform.position}, spot {fs.m_characterPreviewPoint.position}" : "no character");
            yield return Shot("EX2-example-character-select");
            Saw(MenuSceneHost.CharacterMoved, "EX3 the character select stands at the example scene's character spot", fs.m_characterPreviewPoint.position.ToString());
            fs.OnSelelectCharacterBack();
            yield return new WaitForSecondsRealtime(2f);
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
