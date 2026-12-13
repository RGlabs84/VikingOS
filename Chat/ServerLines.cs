using System;
using BepInEx.Logging;
using HarmonyLib;
using Splatform;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // THE SERVER'S OWN CHAT LINES REACH THE CHAT LOG AGAIN (0.13.0; promised since 0.6.4 by the "Chat Transcript" setting's text:
    // "anything written into [outbox.txt] is broadcast to every player as a shout").
    //
    // The outbox sends a routed "ChatMessage" from a UserInfo with no platform account (PlatformUserID.None, ChatRelay.Broadcast).
    // Chat.RPC_ChatMessage (Chat.cs:473) -> OnNewChatMessage -> Terminal.AddString(sender.UserId, ...) (Chat.cs:309), and that
    // returns early when ZNet.TryGetPlayerByPlatformUserID finds no player (Terminal.cs:3064-3067): every such line was dropped on
    // every client, with "Failed to get player info" in the log (client run 20261213-085156), while the server's transcript showed it
    // as sent.
    //
    // Shown here instead, through vanilla's titled overload Terminal.AddString(title, text, type) - the one the game uses for lines
    // with a name but no player - and ONLY when (a) the line names no player (exactly the case vanilla drops) and (b) the packet's
    // sender is the SERVER. Any other unattributed line is still dropped, as vanilla does. (b) holds because a VikingOS server drops a
    // chat packet whose claimed sender is not the connection it came on (ChatSenderGate), so no client's packet carries the server's
    // id past it. On a server WITHOUT VikingOS nothing checks the claimed sender, so there such a line is only as trustworthy as that
    // server (said in the "Chat Transcript" setting's description).
    internal static class ServerLines
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ServerLines");

        public static int Shown { get; private set; }

        private static long ServerId()
        {
            ZNet z = ZNet.instance;
            if (z == null) return long.MinValue;
            if (z.IsServer()) return ZDOMan.GetSessionID();
            ZNetPeer server = z.GetServerPeer();
            return server != null ? server.m_uid : long.MinValue;
        }

        [HarmonyPatch]
        internal static class ReceivePatch
        {
            [HarmonyPatch(typeof(Chat), "RPC_ChatMessage")]
            [HarmonyPrefix]
            private static bool Prefix(Chat __instance, long sender, int type, UserInfo userInfo, string text)
            {
                try
                {
                    if (userInfo == null || sender != ServerId()) return true;
                    if (ZNet.TryGetPlayerByPlatformUserID(userInfo.UserId, out _)) return true;   // a real player: vanilla's own path
                    if (Player.m_localPlayer == null || Player.m_localPlayer.InIntro()) return true;

                    // What OnNewChatMessage does to any line before it is shown (Chat.cs:298-299).
                    string clean = (text ?? string.Empty).Replace('<', ' ').Replace('>', ' ');
                    string name = string.IsNullOrEmpty(userInfo.Name) ? "SERVER" : userInfo.Name.Replace('<', ' ').Replace('>', ' ');

                    __instance.AddString(name, clean, (Talker.Type)type);
                    __instance.m_hideTimer = 0f;
                    Shown++;
                    return false;   // no floating text for it: the server stands nowhere (the outbox sends HiddenShout.OffMapPoint)
                }
                catch (Exception ex)
                {
                    Log.LogError($"showing a server line failed (non-fatal, the line takes vanilla's path). Reason: {ex.Message}");
                    return true;
                }
            }
        }
    }
}
