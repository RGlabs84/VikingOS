using System;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // PERSONAL CHAT COLOURS, ONE PER CHANNEL (0.13.0). Each player picks the colour THEIR OWN chat shows a channel in: Say, Shout,
    // Whisper, Guild, Group. Local settings (BindLocal): a colour is what your own screen draws, nobody else's business.
    //
    // A colour whose alpha is 0 (the default for all five) means "leave it as it is": vanilla's white say, yellow shout and grey
    // whisper (Terminal.AddString, Terminal.cs:3047-3106; Chat.AddInworldText, Chat.cs:393-412), VikingOS's violet /w (WhisperRpc), and
    // whatever colour the Guilds or Groups mod chose. So nobody's chat changes until they pick a colour.
    //
    // Where each channel is coloured:
    //   Say / Shout / Whisper  - the chat log, through a prefix on both Terminal.AddString(.., Talker.Type, ..) overloads that wraps the
    //                            message in the chosen colour (the inner tag wins over vanilla's own), and the floating text, through a
    //                            postfix on Chat.AddInworldText that sets the instance's colour. /w (WhisperRpc) reads Whisper too.
    //   Guild / Group          - Smoothbrain Guilds 1.1.14 and Groups 1.2.12 deliver on their own routed RPCs ("Guilds ChatMessage",
    //                            "Groups ChatMessage") with no channel type: Guilds.GuildChat.onChatMessageReceived and
    //                            Groups.RPC.onChatMessageReceived (long, UserInfo, string) each call Terminal.AddString(string) with
    //                            "<color=orange>NAME</color>: <color=X>MESSAGE</color>", and Guilds also Chat.AddInworldText with
    //                            "<color=X>MESSAGE</color>" (decompiled 2026-12-13 from the "Blood Fury - Admin" profile's DLLs). A
    //                            prefix on each handler raises a flag for the call; the AddString(string) prefix and the AddInworldText
    //                            prefix swap X for the chosen colour while the flag is up. Patched by reflection, after every plugin
    //                            has loaded (first Chat.Awake): no reference to either mod, and a missing one is one log line.
    internal static class ChatColours
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ChatColours");

        public enum Channel { None, Guild, Group }

        // Raised for the length of a Guilds/Groups receive call (always the main thread: routed RPCs are handled in ZNet.Update).
        private static Channel _inModChannel = Channel.None;

        public static bool IsSet(ConfigEntry<Color> entry) => entry != null && entry.Value.a > 0.001f;

        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);

        private static ConfigEntry<Color> EntryFor(Talker.Type type)
        {
            switch (type)
            {
                case Talker.Type.Normal: return Configuration.ConfigManager.chatColourSay;
                case Talker.Type.Shout: return Configuration.ConfigManager.chatColourShout;
                case Talker.Type.Whisper: return Configuration.ConfigManager.chatColourWhisper;
                default: return null;
            }
        }

        private static ConfigEntry<Color> EntryFor(Channel ch) =>
            ch == Channel.Guild ? Configuration.ConfigManager.chatColourGuild
            : ch == Channel.Group ? Configuration.ConfigManager.chatColourGroup : null;

        // The /w line's colour: the Whisper setting when one is picked, else VikingOS's own violet.
        public static string WhisperHex(string fallback) =>
            IsSet(Configuration.ConfigManager.chatColourWhisper) ? Hex(Configuration.ConfigManager.chatColourWhisper.Value) : fallback;

        // "<color=#..>text</color>" when this channel has a colour picked, the text untouched otherwise.
        public static string Wrap(string text, Talker.Type type)
        {
            ConfigEntry<Color> e = EntryFor(type);
            return IsSet(e) && text != null ? $"<color={Hex(e.Value)}>{text}</color>" : text;
        }

        // In "<color=orange>NAME</color>: <color=X>MESSAGE</color>" (a log line) or "<color=X>MESSAGE</color>" (a floating text), the
        // colour X of the message: the first <color=...> after the name's closing tag, or the first one at all when the line starts
        // with it. Anything else is left exactly as it is.
        public static string Recolour(string line, string hex, bool hasName)
        {
            if (string.IsNullOrEmpty(line)) return line;

            int from = 0;
            if (hasName)
            {
                int nameEnd = line.IndexOf("</color>: ", StringComparison.Ordinal);
                if (nameEnd < 0) return line;
                from = nameEnd + "</color>: ".Length;
            }

            const string open = "<color=";
            if (string.Compare(line, from, open, 0, open.Length, StringComparison.OrdinalIgnoreCase) != 0) return line;
            int close = line.IndexOf('>', from + open.Length);
            if (close < 0) return line;

            return line.Substring(0, from) + open + hex + line.Substring(close);
        }

        // ---- vanilla channels ------------------------------------------------------------------------------------------

        [HarmonyPatch]
        internal static class VanillaPatch
        {
            [HarmonyPatch(typeof(Terminal), nameof(Terminal.AddString),
                new[] { typeof(Splatform.PlatformUserID), typeof(string), typeof(Talker.Type), typeof(bool) })]
            [HarmonyPrefix]
            private static void AddString_User(ref string text, Talker.Type type) => Safe(ref text, type);

            [HarmonyPatch(typeof(Terminal), nameof(Terminal.AddString),
                new[] { typeof(string), typeof(string), typeof(Talker.Type), typeof(bool) })]
            [HarmonyPrefix]
            private static void AddString_Title(ref string text, Talker.Type type) => Safe(ref text, type);

            // The line a mod hands in whole (Guilds, Groups): recoloured only while one of their receive calls is running.
            [HarmonyPatch(typeof(Terminal), nameof(Terminal.AddString), new[] { typeof(string) })]
            [HarmonyPrefix]
            private static void AddString_Line(ref string text)
            {
                if (_inModChannel == Channel.None) return;
                try
                {
                    ConfigEntry<Color> e = EntryFor(_inModChannel);
                    if (IsSet(e)) text = Recolour(text, Hex(e.Value), hasName: true);
                }
                catch (Exception ex) { Log.LogError($"recolouring a {_inModChannel} line failed (non-fatal). Reason: {ex.Message}"); }
            }

            // A Guilds floating text carries its colour inline; swapped while the flag is up.
            [HarmonyPatch(typeof(Chat), "AddInworldText",
                new[] { typeof(GameObject), typeof(long), typeof(Vector3), typeof(Talker.Type), typeof(UserInfo), typeof(string) })]
            [HarmonyPrefix]
            private static void AddInworldText_ModLine(ref string text)
            {
                if (_inModChannel == Channel.None) return;
                try
                {
                    ConfigEntry<Color> e = EntryFor(_inModChannel);
                    if (IsSet(e)) text = Recolour(text, Hex(e.Value), hasName: false);
                }
                catch (Exception ex) { Log.LogError($"recolouring a {_inModChannel} floating text failed (non-fatal). Reason: {ex.Message}"); }
            }

            // Vanilla sets the floater's colour by type (Chat.cs:393-412) just before this runs; replaced when the player picked one.
            [HarmonyPatch(typeof(Chat), "AddInworldText",
                new[] { typeof(GameObject), typeof(long), typeof(Vector3), typeof(Talker.Type), typeof(UserInfo), typeof(string) })]
            [HarmonyPostfix]
            private static void AddInworldText_Colour(Chat __instance, long senderID, Talker.Type type)
            {
                if (_inModChannel != Channel.None) return;
                try
                {
                    ConfigEntry<Color> e = EntryFor(type);
                    if (!IsSet(e)) return;
                    foreach (Chat.WorldTextInstance w in __instance.m_worldTexts)
                    {
                        if (w.m_talkerID == senderID && w.m_textMeshField != null) w.m_textMeshField.color = e.Value;
                    }
                }
                catch (Exception ex) { Log.LogError($"colouring a floating text failed (non-fatal). Reason: {ex.Message}"); }
            }

            private static void Safe(ref string text, Talker.Type type)
            {
                try { text = Wrap(text, type); }
                catch (Exception ex) { Log.LogError($"colouring a {type} line failed (non-fatal). Reason: {ex.Message}"); }
            }
        }

        // ---- Guilds and Groups, patched when the first Chat wakes (every plugin has loaded by then) -----------------------

        private static bool _modsTried;
        public static bool GuildHooked { get; private set; }
        public static bool GroupHooked { get; private set; }

        [HarmonyPatch]
        internal static class ModHookPatch
        {
            [HarmonyPatch(typeof(Chat), "Awake")]
            [HarmonyPostfix]
            private static void Chat_Awake_Postfix() => HookMods();
        }

        public static void HookMods()
        {
            if (_modsTried) return;
            _modsTried = true;

            var harmony = new Harmony(Plugin.PluginGUID + ".chatcolours");
            GuildHooked = Hook(harmony, "Guilds.GuildChat", "onChatMessageReceived", nameof(GuildPrefix), "Guilds");
            GroupHooked = Hook(harmony, "Groups.RPC", "onChatMessageReceived", nameof(GroupPrefix), "Groups");
        }

        private static bool Hook(Harmony harmony, string typeName, string methodName, string prefix, string label)
        {
            try
            {
                Type t = AccessTools.TypeByName(typeName);
                if (t == null) { Log.LogInfo($"{label} is not installed: its chat keeps its own colour"); return false; }

                MethodInfo m = AccessTools.Method(t, methodName, new[] { typeof(long), typeof(UserInfo), typeof(string) });
                if (m == null) { Log.LogWarning($"{label}: {typeName}.{methodName} not found (a newer version?): its chat keeps its own colour"); return false; }

                harmony.Patch(m,
                    prefix: new HarmonyMethod(typeof(ChatColours), prefix),
                    finalizer: new HarmonyMethod(typeof(ChatColours), nameof(ClearFlag)));
                Diagnostics.Health($"Chat colours ({label})", true, $"{typeName}.{methodName} hooked");
                return true;
            }
            catch (Exception ex)
            {
                Log.LogError($"{label}: could not hook its chat (non-fatal, its chat keeps its own colour). Reason: {ex.Message}");
                return false;
            }
        }

        private static void GuildPrefix() => _inModChannel = Channel.Guild;
        private static void GroupPrefix() => _inModChannel = Channel.Group;

        private static Exception ClearFlag(Exception __exception)
        {
            _inModChannel = Channel.None;
            return __exception;
        }

        // For the client rig: run a line through the same path a Guilds/Groups receive call would, without either mod present.
        internal static void SimulateModLine(Channel ch, string line)
        {
            _inModChannel = ch;
            try { Chat.instance?.AddString(line); }
            finally { _inModChannel = Channel.None; }
        }
    }
}
