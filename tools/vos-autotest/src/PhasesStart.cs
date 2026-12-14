// VOSAutoTest, phase SJ: the main menu's Start button joins your server (0.13.1), on the main menu, before the run enters its world
// (StartLook, called from Main for every run; phase SJ reports it). The driver writes its own servers file into the TEST COPY's
// BepInEx/config and removes it again; a file already there is never touched. No server is running at the addresses: nothing is joined
// (the character screen is backed out of). The join itself and the password are the two-player test's (Multiplayer.cs, MpJoin).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BarrkUI;
using BarrkUI.Configuration;
using BarrkUI.MenuPack;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        static readonly List<string[]> startLook = new List<string[]>();   // {verdict, what, why}, reported by phase SJ
        static bool startLooked;

        const string RigServerName = "<color=#FFB347>VOS Rig</color>";

        static void StartSaw(bool ok, string what, string why) => startLook.Add(new[] { ok ? "PASS" : "FAIL", what, why });
        static void StartSkipped(string what, string why) => startLook.Add(new[] { "SKIP", what, "NOT ASSESSED: " + why });

        // a servers file as FastLink writes one; the password is the rig's own made-up one
        static string Entry(string name, string address, int port, string extra = "") =>
            $"{name}:\n  address: {address}\n  port: {port}\n  password: vos-rig-password\n{extra}\n";

        // the run's own test character, selected before any screen that shows one (never one of the player's real characters)
        static PlayerProfile SelectOwnCharacter(FejdStartup fs)
        {
            PlayerProfile own = EnsureCharacter();
            SaveSystem.InvalidateCache();
            fs.m_profiles = null;
            fs.SetSelectedProfile(own.GetFilename());
            fs.UpdateCharacterList();
            return own;
        }

        static Button StartButton(FejdStartup fs) => fs.m_menuList.GetComponentsInChildren<Button>(true).FirstOrDefault(b => MainMenuPack.Click(b) == "OnStartGame");

        static Button OtherWorldsButton(FejdStartup fs) =>
            fs.m_menuList.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.gameObject.name == StartButtons.OtherName && b.gameObject.activeSelf);

        static string Words(Button b) => b != null && b.GetComponentInChildren<TMP_Text>(true) != null ? b.GetComponentInChildren<TMP_Text>(true).text : "(none)";

        IEnumerator StartLook()
        {
            startLooked = true;
            FejdStartup fs = FejdStartup.instance;
            yield return WaitFor(() => fs.m_mainMenu.activeInHierarchy, 300f);   // Valheim's intro film may play first
            string file = StartJoin.ServersPath;
            Button start = fs.m_menuList != null ? StartButton(fs) : null;
            if (!waitOk || start == null) { StartSaw(false, "SJ0 the main menu and its Start Game button", waitOk ? "no button with the click OnStartGame" : "the main menu never showed"); yield break; }
            if (File.Exists(file)) { StartSkipped("SJ the Start button", "a servers file is already in the test copy: not touched"); yield break; }
            PlayerProfile own = SelectOwnCharacter(fs);
            yield return Sec(1.5f);

            // "Valheim's own": the words Valheim itself put on the button, and still in its translation cache (so a language change keeps them
            // right). Asked of the game, not assumed: the token is not the one the first run of this phase guessed (2026-12-14, 5 false fails).
            Localization loc = Localization.instance;
            TMP_Text label = start.GetComponentInChildren<TMP_Text>(true);
            string token = loc.textMeshStrings.TryGetValue(label, out string t) ? t : null;
            string vanilla = Words(start);
            Func<bool> valheims = () => loc.textMeshStrings.TryGetValue(label, out string now) && now == token && Words(start) == vanilla;
            string joinWords = VosText.L("vos_start_join", FastLinkFile.Label(RigServerName));
            int buttons = fs.m_menuButtons.Length;
            var below = start.navigation.selectOnDown;
            StartSaw(token != null && valheims() && OtherWorldsButton(fs) == null, "SJ1 with no servers file, Start is Valheim's own and there is no Other Worlds button",
                $"Start reads \"{Words(start)}\" (token {token ?? "NONE"}), Other Worlds {(OtherWorldsButton(fs) == null ? "absent" : "PRESENT")}");
            bool setting = ConfigManager.startJoins.Value;
            try
            {
                File.WriteAllText(file, Entry(RigServerName, "127.0.0.1", 2999));
                yield return Sec(1.2f);   // the buttons follow the file within half a second
                Button other = OtherWorldsButton(fs);
                StartSaw(Words(start) == joinWords, "SJ2 with one server in the file, Start reads \"Join <server name>\"", $"\"{Words(start)}\" (want \"{joinWords}\")");
                StartSaw(other != null && other.transform.parent == start.transform.parent && other.transform.GetSiblingIndex() == start.transform.GetSiblingIndex() + 1 &&
                         Words(other) == VosText.L("vos_start_other"), "SJ3 an Other Worlds button stands right under it",
                    other != null ? $"\"{Words(other)}\", index {other.transform.GetSiblingIndex()} under Start's {start.transform.GetSiblingIndex()}" : "missing");
                int at = Array.IndexOf(fs.m_menuButtons, start);
                StartSaw(other != null && at >= 0 && at + 1 < fs.m_menuButtons.Length && fs.m_menuButtons[at + 1] == other && fs.m_menuButtons.Length == buttons + 1,
                    "SJ4 the keyboard's order has it right after Start", $"{fs.m_menuButtons.Length} buttons (before {buttons}), Start at {at}");
                yield return Shot("SJ1-main-menu-join");

                File.WriteAllText(file, Entry("Example Server", "example.com", 1234) + Entry("Some IPv6 Server", "2606:2800:220:1:248:1893:25c8:1946", 4023));
                yield return Sec(1.2f);
                StartSaw(valheims() && OtherWorldsButton(fs) == null, "SJ5 FastLink's example servers are not joined: Start stays Valheim's", $"\"{Words(start)}\"");

                File.WriteAllText(file, Entry(RigServerName, "127.0.0.1", 2999) + Entry("Second", "127.0.0.1", 2998));
                yield return Sec(1.2f);
                StartSaw(valheims() && OtherWorldsButton(fs) == null, "SJ6 with two servers in the file, Start stays Valheim's", $"\"{Words(start)}\"");

                File.WriteAllText(file, Entry(RigServerName, "127.0.0.1", 2999));
                yield return Sec(1.2f);
                other = OtherWorldsButton(fs);
                if (other == null) StartSaw(false, "SJ7 Other Worlds opens Valheim's own character screen", "no button");
                else
                {
                    other.onClick.Invoke();
                    yield return Sec(1.5f);
                    StartSaw(fs.m_characterSelectScreen.activeInHierarchy && !fs.m_queuedJoinServer.IsValid, "SJ7 Other Worlds opens Valheim's own character screen, no join asked for",
                        $"character screen {(fs.m_characterSelectScreen.activeInHierarchy ? "shown" : "NOT shown")}, a join {(fs.m_queuedJoinServer.IsValid ? "QUEUED" : "not queued")}");
                    fs.OnSelelectCharacterBack();
                    yield return Sec(1.5f);
                }

                start.onClick.Invoke();
                yield return Sec(1.5f);
                if (fs.m_eulaWindow.IsWindowActive()) StartSkipped("SJ8 Start asks Valheim to join the file's server", "the EULA window opened in this profile; not accepted by the driver");
                else
                {
                    ServerJoinData queued = fs.m_queuedJoinServer;
                    bool right = queued.IsValid && queued.m_type == ServerJoinDataType.Dedicated && queued.Dedicated.m_host == "127.0.0.1" && queued.Dedicated.m_port == 2999;
                    StartSaw(right && fs.m_characterSelectScreen.activeInHierarchy, "SJ8 Start asks Valheim to join the file's server, and shows the character screen",
                        $"queued {(queued.IsValid ? queued.m_type + " " + (queued.m_type == ServerJoinDataType.Dedicated ? queued.Dedicated.ToString() : "") : "nothing")}, character screen {(fs.m_characterSelectScreen.activeInHierarchy ? "shown" : "NOT shown")}");
                    fs.OnSelelectCharacterBack();
                    yield return Sec(1.5f);
                    StartSaw(!fs.m_queuedJoinServer.IsValid && fs.m_mainMenu.activeInHierarchy, "SJ9 Back from the character screen drops the join", "");
                }

                ConfigManager.startJoins.Value = false;
                yield return Sec(1.2f);
                StartSaw(valheims() && OtherWorldsButton(fs) == null, "SJ10 with the setting off, Start is Valheim's own", $"\"{Words(start)}\"");
                ConfigManager.startJoins.Value = setting;
                yield return Sec(1.2f);
                StartSaw(Words(start) == joinWords && OtherWorldsButton(fs) != null, "SJ11 and on again, Start joins again", $"\"{Words(start)}\"");
            }
            finally
            {
                ConfigManager.startJoins.Value = setting;
                if (File.Exists(file)) File.Delete(file);   // the driver's own file
            }
            yield return Sec(1.2f);
            StartSaw(valheims() && OtherWorldsButton(fs) == null && fs.m_menuButtons.Length == buttons && start.navigation.selectOnDown == below,
                "SJ12 with the file gone, the menu is as Valheim made it (words, buttons, keyboard and gamepad order)",
                $"\"{Words(start)}\", {fs.m_menuButtons.Length} buttons (before {buttons})");
        }

        IEnumerator PhaseSJ()
        {
            if (!startLooked) { Result("SKIP", "the Start button", "NOT ASSESSED: the menu was not looked at in this run"); yield break; }
            foreach (string[] r in startLook) Result(r[0], r[1], r[2]);
        }
    }
}
