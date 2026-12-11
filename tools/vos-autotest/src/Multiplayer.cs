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
using System.IO;
using System.Linq;
using BarrkUI.HallOfArms;
using UnityEngine;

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
                else reply = "unknown command " + cmd;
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

        IEnumerator MpJoin()
        {
            var profile = EnsureCharacter();
            Game.SetProfile(profile.GetFilename(), profile.m_fileSource);
            string target = MpTarget;
            int c = target.LastIndexOf(':');
            string pw = Environment.GetEnvironmentVariable("VOS_MP_PASSWORD") ?? "";
            typeof(FejdStartup).GetProperty("ServerPassword", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                .GetSetMethod(true).Invoke(null, new object[] { pw });
            ZNet.m_onlineBackend = OnlineBackendType.Steamworks;
            ZNet.SetServer(false, false, false, "", pw, null);
            ZNet.SetServerHost(target.Substring(0, c), int.Parse(target.Substring(c + 1), IC), OnlineBackendType.Steamworks);
            FejdStartup.instance.LoadMainScene();
            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => Player.m_localPlayer != null && ZoneSystem.instance != null && ZoneSystem.instance.IsActiveAreaLoaded() && !Player.m_localPlayer.IsTeleporting(), 600f);
            if (!waitOk) { Result("FAIL", "join", $"not in the server's world within 600 s (status {ZNet.GetConnectionStatus()})"); yield break; }
            Result("PASS", "join: the 0.12.0 client is accepted by the 0.12.0 server", $"in the server's world after {Time.realtimeSinceStartup - t0:0} s");
            ZRoutedRpc.instance.Register<string>("VosMP_Reply", (sender, r) => mpReply = r);
            yield return Sec(6f);
            Player.m_localPlayer.SetGodMode(true);
            inWorld = true;
        }

        IEnumerator MpClientMain()
        {
            yield return RunPhase("J", "join the dedicated server", MpJoin);
            if (!inWorld) yield break;
            yield return RunPhase("M", "a second party sees the helmet: worn, hidden with one click, shown again", MpHelmet);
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
