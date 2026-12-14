// VOSAutoTest, two parties: a throwaway dedicated server and the real client (tools/vos-autotest/run-mp.ps1). SSRG step 11.
//
// WHAT IT PROVES. VikingOS 0.12.0 lets a player hide their helmet with one click (Wardrobe.ToggleHelm). The look is not local: it is
// what VisEquipment.SetHelmetItem writes to the player's ZDO, and every other client builds the player from that. A second client
// is not possible on one Steam account (the server would see one Steam id twice), so the SERVER plays the second party, as the
// studio's Autotester Standard v2.2 section 5 says: it holds the copy of the client's Player ZDO that other players receive, and it
// is asked, over one routed RPC, what that copy says. The client wears a helmet and a chest piece, hides the helmet, shows it again,
// and after each step the server's copy must say so (the chest piece must stay throughout).
//
// Not covered, and said so in the report: two real clients at once, a second human's eyes, the Wings slot (the server has no Wings
// mod), the chat Lock (client-only) and the Preview layout (client-only).
//
// Roles (environment): VOS_MP_ROLE=server runs MpServerMain on the dedicated server; VOS_MP_TARGET=host:port makes the client join it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BarrkUI;
using BarrkUI.HallOfArms;
using UnityEngine;
using UnityEngine.UI;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        static string MpRole => Environment.GetEnvironmentVariable("VOS_MP_ROLE") ?? "";
        static string MpTarget => Environment.GetEnvironmentVariable("VOS_MP_TARGET");

        // ------------------------------------------------------------------------------------------ server role
        static int serverCommands;

        IEnumerator MpServerMain()
        {
            phase = "server";
            Log("server role: waiting for the world");
            yield return WaitFor(() => ZNet.instance != null && ZRoutedRpc.instance != null && ZNet.instance.IsServer() && ZDOMan.instance != null, 900f);
            if (!waitOk) { Result("FAIL", "server up", "no ZNet within 900 s"); yield break; }
            ZRoutedRpc.instance.Register<string>("VosMP_Cmd", (sender, cmd) => ServerDo(sender, cmd));
            InstallPartnerPatches();   // the trade partner (MultiplayerTrade.cs): driver-only patches, never in the mod
            Result("PASS", "server up", $"listening for VosMP_Cmd; session {ZDOMan.GetSessionID()}; VikingOS {BarrkUI.Plugin.PluginVersion}");

            // A hidden Windows server cannot be sent Ctrl+C: the runner drops stop-request.txt here instead, the server saves the world
            // the way ZNet.Shutdown does, says so in stop-saved.txt and quits.
            string stopReq = Path.Combine(Out, "stop-request.txt"), stopSaved = Path.Combine(Out, "stop-saved.txt");
            while (!finished)
            {
                yield return Sec(1f);
                if (!File.Exists(stopReq)) continue;
                try { File.Delete(stopReq); } catch { }
                string how;
                try { ZNet.instance.Save(true); how = "saved (ZNet.Save sync)"; }
                catch (Exception e) { how = "save threw: " + e.Message; }
                Log($"server: stop requested; {how}; {serverCommands} command(s) answered");
                try { File.WriteAllText(stopSaved, how + "\n"); } catch { }
                yield return Sec(2f);
                Application.Quit();
                yield break;
            }
        }

        // The client's Player ZDO as the server holds it, found through the player list (the owner of the character is the sender).
        static ZDO PlayerZdoOf(long sender)
        {
            foreach (ZNet.PlayerInfo pi in ZNet.instance.GetPlayerList())
            {
                if (pi.m_characterID.UserID != sender) continue;
                return ZDOMan.instance.GetZDO(pi.m_characterID);
            }
            return null;
        }

        static void ServerDo(long sender, string cmd)
        {
            serverCommands++;
            string reply;
            try
            {
                if (cmd == "players") reply = $"players {ZNet.instance.GetPlayerList().Count}; version {BarrkUI.Plugin.PluginVersion}";
                else if (cmd == "look")
                {
                    ZDO z = PlayerZdoOf(sender);
                    reply = z == null ? "look: no player ZDO for this sender"
                        : $"look: helmet {z.GetInt(ZDOVars.s_helmetItem, 0)} chest {z.GetInt(ZDOVars.s_chestItem, 0)}";
                }
                else if (cmd == "shout")
                {
                    Vector3 s = BarrkUI.ChatOverhaul.HiddenShout.LastServerSent;
                    reply = string.Format(IC, "shout: seen {0} restored {1} action [{2}] sent {3:0.0} {4:0.0} {5:0.0}",
                        BarrkUI.ChatOverhaul.HiddenShout.ServerShoutsSeen, BarrkUI.ChatOverhaul.HiddenShout.ServerRestored,
                        BarrkUI.ChatOverhaul.HiddenShout.LastServerAction, s.x, s.y, s.z);
                }
                else if (cmd == "allow on" || cmd == "allow off")
                {
                    // The server's own config: ServerSync pushes the change to the client (hard rule 4).
                    BarrkUI.Configuration.ConfigManager.allowHiddenShouts.Value = cmd == "allow on";
                    reply = "allow: " + BarrkUI.Configuration.ConfigManager.allowHiddenShouts.Value;
                }
                else reply = ServerChestCommand(cmd, sender) ?? ServerTradeCommand(cmd, sender) ?? "unknown command " + cmd;
            }
            catch (Exception e) { reply = "server error: " + e.Message; }
            Log($"server: '{cmd}' from {sender}: {reply}");
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, "VosMP_Reply", reply);
        }

        // ------------------------------------------------------------------------------------------ client role
        static string mpReply;

        static IEnumerator Ask(string cmd, float timeout = 30f)
        {
            mpReply = null;
            ZRoutedRpc.instance.InvokeRoutedRPC("VosMP_Cmd", cmd);
            yield return WaitFor(() => mpReply != null, timeout);
            if (mpReply == null) mpReply = "(no reply in " + timeout + " s)";
            Log($"asked '{cmd}': {mpReply}");
        }

        static int Field(string reply, string name)
        {
            var m = System.Text.RegularExpressions.Regex.Match(reply ?? "", name + @" (-?\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value, IC) : int.MinValue;
        }

        // 0.13.1: the join goes through the Start button, from a MOCK FastLink servers file the driver writes into the test copy's config,
        // with FastLink NOT installed: a wrong password (refused, not sent twice, Valheim's own box), then the right one (into the world).
        static string MockServers(string host, int port, string password) =>
            "# Azumatt's FastLink -- a mock written by VikingOS's test\n" +
            "<color=#FFB347>VOS Test Server</color>:\n" +
            $"  address: {host}\n  port: {port}\n  password: {password}\n" +
            "  description: VikingOS test server.\n  joindelay: 30s\n";

        // Start, then the run's own test character on the character screen (never one of the player's real ones), then its Start
        static IEnumerator ClickStartAndPick(PlayerProfile own, Action<bool> went)
        {
            went(false);
            yield return WaitFor(() => FejdStartup.instance != null && FejdStartup.instance.m_mainMenu.activeInHierarchy && ZNet.instance == null, 120f);
            if (!waitOk) { Result("FAIL", "join through the Start button", "the main menu did not come back within 120 s"); yield break; }
            FejdStartup fs = FejdStartup.instance;
            yield return Sec(3f);
            if (fs.m_connectionFailedPanel != null) fs.m_connectionFailedPanel.SetActive(false);
            SelectOwnCharacter(fs);
            yield return Sec(1.5f);
            Button start = StartButton(fs);
            if (start == null || fs.m_eulaWindow.IsWindowActive()) { Result("FAIL", "join through the Start button", start == null ? "no Start button" : "the EULA window is up"); yield break; }
            Check(Words(start) == VosText.L("vos_start_join", BarrkUI.MenuPack.FastLinkFile.Label("<color=#FFB347>VOS Test Server</color>")),
                "Start reads \"Join <server name>\" from the mock file", "\"" + Words(start) + "\"");
            start.onClick.Invoke();
            yield return Sec(2f);
            if (!fs.m_characterSelectScreen.activeInHierarchy) { Result("FAIL", "join through the Start button", "no character screen after the click"); yield break; }
            fs.SetSelectedProfile(own.GetFilename());
            fs.UpdateCharacterList();
            yield return Sec(1f);
            bool ours = fs.m_profiles != null && fs.m_profileIndex >= 0 && fs.m_profileIndex < fs.m_profiles.Count && fs.m_profiles[fs.m_profileIndex].GetFilename() == own.GetFilename();
            if (!ours) { Result("FAIL", "join through the Start button", "the run's own test character is not the one selected: not started"); fs.OnSelelectCharacterBack(); yield break; }
            fs.OnCharacterStart();
            went(true);
        }

        // true: the client is joining through Start with the right password; false leaves the direct join below (the other phases go on)
        static IEnumerator JoinByStart(string host, int port, string password, Action<bool> asked)
        {
            asked(false);
            string file = BarrkUI.MenuPack.StartJoin.ServersPath;
            bool fastLink = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("Azumatt.FastLink");
            Check(!fastLink, "FastLink is not installed in this client", fastLink ? "it is in the chainloader" : "");
            if (File.Exists(file)) { Result("SKIP", "join through the Start button", "NOT ASSESSED: a servers file is already in the test copy"); yield break; }
            var own = EnsureCharacter();
            bool went = false;

            File.WriteAllText(file, MockServers(host, port, "wrong-" + password));
            yield return ClickStartAndPick(own, w => went = w);
            if (!went) yield break;
            yield return WaitFor(() => ZNet.GetConnectionStatus() == ZNet.ConnectionStatus.ErrorPassword, 180f);
            Check(waitOk, "a wrong password in the file is sent, and the server refuses it", $"status {ZNet.GetConnectionStatus()}");
            if (!waitOk) yield break;

            yield return ClickStartAndPick(own, w => went = w);
            if (!went) yield break;
            yield return WaitFor(() => ZNet.instance != null && ZNet.instance.InPasswordDialog(), 180f);
            Check(waitOk, "the refused password is not sent again: Valheim asks for it in its own box", $"status {ZNet.GetConnectionStatus()}");
            if (waitOk && Game.instance != null) Game.instance.Logout(true, true);
            if (!waitOk) yield break;

            File.WriteAllText(file, MockServers(host, port, password));   // corrected in the file: sent again
            yield return ClickStartAndPick(own, w => went = w);
            asked(went);
        }

        IEnumerator MpJoin()
        {
            var profile = EnsureCharacter();
            Game.SetProfile(profile.GetFilename(), profile.m_fileSource);
            string target = MpTarget;
            int c = target.LastIndexOf(':');
            string pw = Environment.GetEnvironmentVariable("VOS_MP_PASSWORD") ?? "";
            string host = target.Substring(0, c);
            int port = int.Parse(target.Substring(c + 1), IC);
            bool byStart = false;
            yield return JoinByStart(host, port, pw, asked => byStart = asked);
            if (!byStart)
            {
                typeof(FejdStartup).GetProperty("ServerPassword", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                    .GetSetMethod(true).Invoke(null, new object[] { pw });
                ZNet.m_onlineBackend = OnlineBackendType.Steamworks;
                ZNet.SetServer(false, false, false, "", pw, null);
                ZNet.SetServerHost(host, port, OnlineBackendType.Steamworks);
                FejdStartup.instance.LoadMainScene();
            }
            float t0 = Time.realtimeSinceStartup;
            bool boxed = false;
            yield return WaitFor(() =>
            {
                if (ZNet.instance != null && ZNet.instance.InPasswordDialog()) boxed = true;
                return boxed || (Player.m_localPlayer != null && ZoneSystem.instance != null && ZoneSystem.instance.IsActiveAreaLoaded() && !Player.m_localPlayer.IsTeleporting());
            }, 600f);
            if (boxed)
            {
                if (byStart) Result("FAIL", "join through the Start button", "the server asked for a password in Valheim's box: the file's was not sent");
                ZNet.instance.OnPasswordEntered(pw);
                yield return WaitFor(() => Player.m_localPlayer != null && ZoneSystem.instance != null && ZoneSystem.instance.IsActiveAreaLoaded() && !Player.m_localPlayer.IsTeleporting(), 600f);
            }
            if (!waitOk) { Result("FAIL", "join", $"not in the server's world within 600 s (status {ZNet.GetConnectionStatus()})"); yield break; }
            if (byStart && !boxed) Result("PASS", "join through the Start button: the mock file's server and password, into the world", $"after {Time.realtimeSinceStartup - t0:0} s");
            Result("PASS", $"join: the client is accepted by the server (VikingOS {BarrkUI.Plugin.PluginVersion})", $"in the server's world after {Time.realtimeSinceStartup - t0:0} s");
            if (byStart) Check(FejdStartup.ServerPassword == null || FejdStartup.ServerPassword != pw, "the file's password does not stay behind after the join", "");
            string own = BarrkUI.MenuPack.StartJoin.ServersPath;
            if (byStart && File.Exists(own)) File.Delete(own);
            ZRoutedRpc.instance.Register<string>("VosMP_Reply", (sender, r) => mpReply = r);
            yield return Sec(6f);
            Player.m_localPlayer.SetGodMode(true);
            inWorld = true;
        }

        // THE one list of the two-player client's phases (after J, the join). run-mp.ps1 reads phases-expected.txt, written from it, and
        // FAILS any phase that printed no result lines of its own.
        List<(string Id, string Title, Func<IEnumerator> Body)> MultiplayerPhases() => new List<(string, string, Func<IEnumerator>)>
        {
            ("M", "a second party sees the helmet: worn, hidden with one click, shown again", MpHelmet),
            ("N", "the hidden shout as the server holds it: off the map while allowed, the real place back when not", MpHiddenShout),
            ("T", "a trade with a second party (the server's stand-in): the wire, the escrow, forged senders refused", MpTrade),
            ("C", "the nearby-chests bag against the dedicated server: its list for the joined client, its refusals, a good move", MpChests),
        };

        IEnumerator MpClientMain()
        {
            var table = MultiplayerPhases();
            if (Environment.GetEnvironmentVariable("VOS_MP_JOINONLY") == "1") table.Clear();   // run-mp.ps1 -JoinOnly: A and J, the join through Start
            WriteExpected(new[] { "A", "J" }.Concat(table.Select(x => x.Id)));
            yield return RunPhase("J", "join the dedicated server", MpJoin);
            if (!inWorld) yield break;
            foreach (var ph in table) yield return RunPhase(ph.Id, ph.Title, ph.Body);
        }

        // "sent x y z" out of the server's reply to "shout".
        static Vector3 SentOf(string reply)
        {
            var m = System.Text.RegularExpressions.Regex.Match(reply ?? "", @"sent (-?[\d.]+) (-?[\d.]+) (-?[\d.]+)");
            return m.Success ? new Vector3(float.Parse(m.Groups[1].Value, IC), float.Parse(m.Groups[2].Value, IC), float.Parse(m.Groups[3].Value, IC))
                             : new Vector3(float.NaN, float.NaN, float.NaN);
        }

        static string ActionOf(string reply)
        {
            var m = System.Text.RegularExpressions.Regex.Match(reply ?? "", @"action \[([^\]]*)\]");
            return m.Success ? m.Groups[1].Value : "";
        }

        // A shout addressed to everybody crosses the server (ZRoutedRpc.InvokeRoutedRPC -> the server's RPC_RoutedRPC, HandleRoutedRPC and
        // RouteRPC, ZRoutedRpc.cs:120-187), which is where the server's copy is read. A shout in a one-player world never leaves the client
        // (Chat.SendText sends one packet per PLAYER, and the only player is the client itself), so the rig addresses it to everybody.
        static void ShoutToEverybody(Vector3 pos, string text) =>
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, "ChatMessage", pos, (int)Talker.Type.Shout, UserInfo.GetLocalUser(), text);

        IEnumerator MpHiddenShout()
        {
            Player p = Player.m_localPlayer;

            yield return Ask("allow on");
            yield return WaitFor(() => BarrkUI.ChatOverhaul.HiddenShout.AllowedByServer, 15f);
            BarrkUI.Configuration.ConfigManager.hideShoutPosition.Value = true;
            Check(BarrkUI.ChatOverhaul.HiddenShout.Active, "the client hides its shouts (switch on, server allows)", $"wanted {BarrkUI.ChatOverhaul.HiddenShout.Wanted}, allowed {BarrkUI.ChatOverhaul.HiddenShout.AllowedByServer}");

            // 1. Allowed: the server's copy carries the off-map point, untouched.
            Try(() => ShoutToEverybody(p.GetHeadPoint(), "vos mp hidden"), "a hidden shout to everybody");
            yield return Sec(3f);
            yield return Ask("shout");
            Vector3 sent = SentOf(mpReply);
            Check(ActionOf(mpReply) == "kept hidden" && BarrkUI.ChatOverhaul.HiddenShout.IsOffMap(sent),
                "the server's copy of a hidden shout carries the off-map point", $"{mpReply} (client head {p.GetHeadPoint()})");

            // 2. The server forbids it: the honest client stops hiding on its own (the synced value reached it) ...
            yield return Ask("allow off");
            yield return WaitFor(() => !BarrkUI.ChatOverhaul.HiddenShout.AllowedByServer, 15f);
            Check(waitOk && !BarrkUI.ChatOverhaul.HiddenShout.Active, "Allow Hidden Shouts off reaches the client through ServerSync, and it stops hiding",
                $"allowed here {BarrkUI.ChatOverhaul.HiddenShout.AllowedByServer}, active {BarrkUI.ChatOverhaul.HiddenShout.Active}");

            // ... and a client that sends the off-map point anyway gets its real position put back BY THE SERVER (hard rule 3). Judged by
            // the server's restored count (up by exactly one for one shout) and the position it forwarded, not by the last action label:
            // one shout to everybody passes the server twice (run 20261213-090459).
            yield return Ask("shout");
            int restoredBefore = Field(mpReply, "restored");
            Try(() => ShoutToEverybody(BarrkUI.ChatOverhaul.HiddenShout.OffMapPoint, "vos mp forced"), "a shout that hides against the rule");
            yield return Sec(3f);
            yield return Ask("shout");
            sent = SentOf(mpReply);
            Vector3 head = p.GetHeadPoint();
            Check(Field(mpReply, "restored") == restoredBefore + 1 && Vector3.Distance(sent, head) < 6f,
                "with Allow Hidden Shouts off the server puts the real position back (once, at the shouter's head)",
                $"{mpReply} (restored before {restoredBefore}; client head {head}, {Vector3.Distance(sent, head):0.0} m apart)");

            // 3. Put back as the run found it.
            yield return Ask("allow on");
            BarrkUI.Configuration.ConfigManager.hideShoutPosition.Value = false;
            yield return WaitFor(() => BarrkUI.ChatOverhaul.HiddenShout.AllowedByServer, 15f);
            Check(waitOk, "Allow Hidden Shouts back on reaches the client", $"allowed here {BarrkUI.ChatOverhaul.HiddenShout.AllowedByServer}");
        }

        static IEnumerator Wear2(string prefab, string what)
        {
            Player p = Player.m_localPlayer;
            Inventory inv = p.GetInventory();
            ItemDrop.ItemData item = Make(prefab, 1);
            inv.AddItem(item);
            if (!inv.ContainsItem(item)) { Result("FAIL", what + " goes into the bag", "AddItem did not keep it"); yield break; }
            Try(() => p.UseItem(inv, item, true), "right-clicking " + what);
            yield return WaitFor(() => p.IsItemEquiped(item), 12f);
            Check(waitOk, what + " is worn", $"equipped {p.IsItemEquiped(item)}");
        }

        IEnumerator MpHelmet()
        {
            Player p = Player.m_localPlayer;
            int bronze = "HelmetBronze".GetStableHashCode(), chest = "ArmorLeatherChest".GetStableHashCode();

            yield return Ask("players");
            Check(Field(mpReply, "players") == 1, "the server counts one player", mpReply);

            yield return Wear2("HelmetBronze", "a bronze helmet");
            yield return Wear2("ArmorLeatherChest", "a leather tunic");
            yield return Sec(4f);   // the owner's changes reach the server's copy on its next ZDO sends
            yield return Ask("look");
            Check(Field(mpReply, "helmet") == bronze && Field(mpReply, "chest") == chest, "the second party sees the helmet and the tunic",
                $"{mpReply} (bronze helmet {bronze}, tunic {chest})");

            Try(() => Wardrobe.ToggleHelm(), "clicking the helmet's eye");
            yield return Sec(4f);
            yield return Ask("look");
            Check(Wardrobe.HelmHidden && Field(mpReply, "helmet") == 0, "one click hides the helmet for the second party", $"{mpReply}; hidden here {Wardrobe.HelmHidden}");
            Check(Field(mpReply, "chest") == chest, "the tunic is still seen while the helmet is hidden", mpReply);
            Check(p.IsItemEquiped(p.GetInventory().GetAllItems().FirstOrDefault(i => i.m_dropPrefab != null && i.m_dropPrefab.name == "HelmetBronze")), "the helmet is still worn and protects", $"armour {p.GetBodyArmor():0.#}");

            Try(() => Wardrobe.ToggleHelm(), "clicking the helmet's eye again");
            yield return Sec(4f);
            yield return Ask("look");
            Check(!Wardrobe.HelmHidden && Field(mpReply, "helmet") == bronze, "a second click shows the helmet to the second party again", mpReply);
        }
    }
}
