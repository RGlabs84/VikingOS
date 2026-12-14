// The main menu's Start button joins your server (0.13.1; the owner, 2026-12-14: "Take over Start", "support fastlink \"style\" (ie
// existing) files"). The server comes from Azumatt FastLink's own file, read as it is (FastLinkFile.cs); FastLink need not be installed
// and nothing of it is called. The join is Valheim's own, the path an invite takes: character screen, then JoinServer. The file's password
// is put where Valheim looks for one only for the moment that server asks, so it never reaches another server, and it is never logged.
// With no file, nothing to join in it or more than one server, Start is exactly Valheim's. While it joins, it reads "Join <server>" and
// an "Other Worlds" button under it is Valheim's own Start (StartButtons.cs).
// The hooks are on the click itself and on the join, never on the menu's SetupGui, which another mod's failure can cut short.
// Client-only: nothing here changes the world; the server still decides who gets in (its password, its version and mod checks).
using System;
using System.Collections.Generic;
using System.IO;
using BarrkUI.Configuration;
using HarmonyLib;

namespace BarrkUI.MenuPack
{
    internal static class StartJoin
    {
        private static FastLinkServer _pending;       // the join Start asked for, until the player backs out or the menu returns
        private static ServerJoinData _pendingData;
        private static FastLinkServer _armed;         // the same, once Valheim is joining exactly that server
        private static string _sentTo = "";           // the server the file's password was just sent to
        private static bool _vanilla;                 // Other Worlds was pressed: Valheim's own Start, once
        private static readonly HashSet<string> Refused = new HashSet<string>();   // server and password that server rejected (memory only)

        private static void Log(string s) => Plugin.Log.LogInfo("[start join] " + s);
        private static void Warn(string s) => Plugin.Log.LogWarning("[start join] " + s);

        internal static string ServersPath => Path.Combine(BepInEx.Paths.ConfigPath, FastLinkFile.FileName);

        // the server Start joins now; null: Start is Valheim's own
        internal static FastLinkServer Target()
        {
            if (ConfigManager.startJoins != null && !ConfigManager.startJoins.Value) return null;
            List<FastLinkServer> servers = Read();
            return servers.Count == 1 ? servers[0] : null;   // more than one: Valheim's own Start (the owner's answer, 2026-12-14)
        }

        // what Start's words depend on: the setting and the file as it is now
        internal static string Signature()
        {
            var file = new FileInfo(ServersPath);
            return (ConfigManager.startJoins == null || ConfigManager.startJoins.Value) + "|" + (file.Exists ? file.LastWriteTimeUtc.Ticks + "|" + file.Length : "no file");
        }

        // Other Worlds: what Valheim's Start Game does
        internal static void OtherWorlds(FejdStartup fs)
        {
            _vanilla = true;
            try { fs.OnStartGame(); }
            finally { _vanilla = false; }
        }

        // the file's joinable servers, read fresh each time so an edit counts at once
        internal static List<FastLinkServer> Read()
        {
            var none = new List<FastLinkServer>();
            try
            {
                var file = new FileInfo(ServersPath);
                if (!file.Exists) return none;
                if (file.Length > 1L << 20) { Warn($"{FastLinkFile.FileName} is over 1 MB: Start is Valheim's own"); return none; }
                if (FastLinkFile.TryParse(File.ReadAllText(file.FullName), out List<FastLinkServer> all, out int line)) return FastLinkFile.Usable(all);
                Warn($"{FastLinkFile.FileName} could not be read at line {line}: Start is Valheim's own");
            }
            catch (Exception e) { Warn($"{FastLinkFile.FileName}: {e.Message}: Start is Valheim's own"); }
            return none;
        }

        // Start was clicked. False: Valheim's own Start goes on.
        internal static bool TryJoin(FejdStartup fs)
        {
            try
            {
                // A join already asked for (an invite, +connect) keeps its place.
                if (_vanilla || fs.m_queuedJoinServer.IsValid) return false;
                FastLinkServer server = Target();
                if (server == null) return false;
                var data = new ServerJoinData(new ServerJoinDataDedicated(server.Address.Trim(), (ushort)server.Port));
                Log($"Start joins \"{FastLinkFile.PlainName(server.Name)}\" from {FastLinkFile.FileName}");
                if (PlatformPrefs.GetBool("EulaAccepted")) Proceed(fs, server, data);
                else fs.m_eulaWindow.Open(accepted => { if (accepted) Proceed(fs, server, data); else Log("the EULA was not accepted: no join"); });
                return true;
            }
            catch (Exception e)
            {
                Warn(e.Message + ": Start is Valheim's own");
                Forget();
                return false;
            }
        }

        private static void Proceed(FejdStartup fs, FastLinkServer server, ServerJoinData data)
        {
            _pending = server;
            _pendingData = data;
            fs.ProceedJoinRequest(data);   // Valheim's own way in for an invite: the multiplayer privilege, then the character screen
            if (fs.m_queuedJoinServer != data) return;   // refused, or already joining: nothing left to do here
            if (SaveSystem.GetAllPlayerProfiles().Count == 0) { fs.OnCharacterNew(); return; }
            if (server.Character.Length > 0) StartAs(fs, server.Character);
        }

        // the file's "character:": that character starts at once, without the character screen
        private static void StartAs(FejdStartup fs, string name)
        {
            int at = fs.m_profiles.FindIndex(p => string.Equals(p.GetFilename(), name, StringComparison.OrdinalIgnoreCase) ||
                                                  string.Equals(p.GetName(), name, StringComparison.OrdinalIgnoreCase));
            if (at < 0) { Warn("the character the servers file names is not one of yours: pick one"); return; }
            fs.m_profileIndex = at;
            fs.UpdateCharacterList();
            fs.OnCharacterStart();
        }

        private static void Forget()
        {
            _pending = null;
            _armed = null;
            _sentTo = "";
        }

        // the server and the password together: once the file is corrected, the new one is sent
        private static string Key(FastLinkServer s) => s.Address.Trim().ToLowerInvariant() + ":" + s.Port + "\n" + s.Password;

        [HarmonyPatch(typeof(FejdStartup), "OnStartGame")]
        internal static class StartPatch
        {
            private static bool Prefix(FejdStartup __instance) => !TryJoin(__instance);
        }

        // only a join of exactly the server Start asked for carries the file's password
        [HarmonyPatch(typeof(FejdStartup), "JoinServer")]
        internal static class JoinPatch
        {
            private static void Prefix(FejdStartup __instance)
            {
                _armed = _pending != null && __instance.m_joinServer == _pendingData ? _pending : null;
                if (_armed == null) _pending = null;
            }
        }

        // Valheim sends FejdStartup.ServerPassword by itself when it is set (ZNet.RPC_ClientHandshake, 1.0.32). The file's password is
        // there for that one call only, then what was there comes back.
        [HarmonyPatch(typeof(ZNet), "RPC_ClientHandshake")]
        internal static class PasswordPatch
        {
            private static void Prefix(bool needPassword, out Tuple<string> __state)
            {
                __state = null;
                if (!needPassword || _armed == null || _armed.Password.Length == 0 || Refused.Contains(Key(_armed))) return;
                __state = Tuple.Create(FejdStartup.ServerPassword);
                FejdStartup.ServerPassword = _armed.Password;
                _sentTo = Key(_armed);
                Log("the server asks for a password: the one in the servers file is sent");
            }

            private static void Finalizer(Tuple<string> __state)
            {
                if (__state != null) FejdStartup.ServerPassword = __state.Item1;
            }
        }

        // the player backed out of the character screen
        [HarmonyPatch(typeof(FejdStartup), "OnSelelectCharacterBack")]
        internal static class BackPatch
        {
            private static void Postfix() => Forget();
        }

        // the menu is (back) up: a wrong password in the file is not sent again, so the next try gets Valheim's own password box; and the
        // buttons are made. On SetupGui and as a finalizer, so another mod's error on the start screen cannot skip it (StartScreenGuard.cs).
        [HarmonyPatch(typeof(FejdStartup), "SetupGui")]
        internal static class MenuPatch
        {
            private static void Finalizer(FejdStartup __instance)
            {
                if (ZNet.GetConnectionStatus() == ZNet.ConnectionStatus.ErrorPassword && _sentTo.Length > 0 && Refused.Add(_sentTo))
                    Warn("the server refused the password in the servers file: Valheim asks for it next time");
                Forget();
                try { if (__instance != null) StartButtons.On(__instance); }
                catch (Exception e) { Warn("the main menu's buttons: " + e.Message); }
            }
        }
    }
}
