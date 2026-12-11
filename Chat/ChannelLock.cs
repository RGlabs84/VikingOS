using System;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // The chat bar's lock for Guilds and Groups (Smoothbrain; 0.12.0).
    //
    // BOTH MODS ALREADY HAVE THE LOCK. "/g" and "/p" typed with no text switch a mode in which every line that does not start with "/" is
    // sent to the guild or the group instead (Guilds 1.1.14 GuildChat.SendMessageToGuild, Groups 1.2.12 ChatCommands, read in a
    // decompile on 2026-12-11). Each keeps the mode in the chat input's placeholder text and exposes one public static method to set it:
    //     Guilds.GuildChat.ToggleGuildsChat(bool)      Groups.ChatCommands.ToggleGroupsChat(bool)
    // and a private static property that reads it (guildChatActive / groupChatActive). This button calls those and reads those, and
    // routes nothing itself: what it shows is always what "/g" and "/p" would show, and the mods' own server rules stay theirs.
    // The two modes share the one placeholder, so switching to one switches the other off by itself.
    //
    // Reflection only, no reference to either mod; a name that is not found switches that channel off for the session with one log line.
    // A channel the player is not in is skipped, and a lock whose channel is lost (left, kicked, a disbanded group) is released here,
    // because Guilds answers every line typed under it with "You are not in a guild" and the message would be lost.
    internal static class ChannelLock
    {
        internal enum Channel { Off, Guild, Group }

        private const string GuildsGuid = "org.bepinex.plugins.guilds", GroupsGuid = "org.bepinex.plugins.groups";

        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ChannelLock");

        private static bool _resolved;
        private static MethodInfo _guildSet, _groupSet, _ownGuild;
        private static PropertyInfo _guildOn, _groupOn;
        private static FieldInfo _ownGroup;
        private static float _nextCheck;
        private static bool _inGuild, _inGroup;

        // True when at least one of the two mods is here and its calls were found: the button is drawn, and only then.
        internal static bool Available
        {
            get
            {
                if (!_resolved) Resolve();
                return _guildSet != null || _groupSet != null;
            }
        }

        private static void Resolve()
        {
            _resolved = true;
            try
            {
                if (Chainloader.PluginInfos.TryGetValue(GuildsGuid, out BepInEx.PluginInfo guilds) && guilds.Instance != null)
                {
                    Assembly asm = guilds.Instance.GetType().Assembly;
                    Type chat = asm.GetType("Guilds.GuildChat"), api = asm.GetType("Guilds.API");
                    _guildSet = chat == null ? null : AccessTools.Method(chat, "ToggleGuildsChat", new[] { typeof(bool) });
                    _guildOn = chat == null ? null : AccessTools.Property(chat, "guildChatActive");
                    _ownGuild = api == null ? null : AccessTools.Method(api, "GetOwnGuild", Type.EmptyTypes);
                    if (_guildSet == null || _guildOn == null || _ownGuild == null)
                    {
                        Log.LogWarning("Guilds " + guilds.Metadata.Version + " is installed but its chat lock is not the one this build knows (GuildChat.ToggleGuildsChat, guildChatActive, API.GetOwnGuild): no guild lock on the chat bar.");
                        _guildSet = null;
                    }
                }
                if (Chainloader.PluginInfos.TryGetValue(GroupsGuid, out BepInEx.PluginInfo groups) && groups.Instance != null)
                {
                    Assembly asm = groups.Instance.GetType().Assembly;
                    Type chat = asm.GetType("Groups.ChatCommands"), main = asm.GetType("Groups.Groups");
                    _groupSet = chat == null ? null : AccessTools.Method(chat, "ToggleGroupsChat", new[] { typeof(bool) });
                    _groupOn = chat == null ? null : AccessTools.Property(chat, "groupChatActive");
                    _ownGroup = main == null ? null : AccessTools.Field(main, "ownGroup");
                    if (_groupSet == null || _groupOn == null || _ownGroup == null)
                    {
                        Log.LogWarning("Groups " + groups.Metadata.Version + " is installed but its chat lock is not the one this build knows (ChatCommands.ToggleGroupsChat, groupChatActive, Groups.ownGroup): no group lock on the chat bar.");
                        _groupSet = null;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.LogWarning("Could not bind to Guilds or Groups (" + ex.Message + "): no chat lock on the bar.");
                _guildSet = _groupSet = null;
            }
        }

        // The channel the chat is locked to right now, asked of the mods themselves.
        internal static Channel Current
        {
            get
            {
                if (!Available || Chat.instance == null) return Channel.Off;
                try
                {
                    if (_guildSet != null && _guildOn.GetValue(null, null) is bool g && g) return Channel.Guild;
                    if (_groupSet != null && _groupOn.GetValue(null, null) is bool p && p) return Channel.Group;
                }
                catch (Exception) { /* the mods' own state is theirs: say Off */ }
                return Channel.Off;
            }
        }

        // Called every frame the bar is drawn; looks only twice a second. Releases a lock whose channel the player has left, and keeps
        // the membership answers the button's states are made from.
        internal static void Tick()
        {
            if (!Available || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 0.5f;
            try
            {
                _inGuild = _guildSet != null && _ownGuild.Invoke(null, null) != null;
                _inGroup = _groupSet != null && _ownGroup.GetValue(null) != null;
                Channel now = Current;
                if (now == Channel.Guild && !_inGuild) Set(Channel.Off);
                else if (now == Channel.Group && !_inGroup) Set(Channel.Off);
            }
            catch (Exception) { _inGuild = _inGroup = false; }
        }

        // Whether there is anything to lock to: the player is in a guild or a group (or is already locked).
        internal static bool CanLock => Current != Channel.Off || _inGuild || _inGroup;

        // Off, then each channel the player is in, then Off again.
        internal static void Cycle()
        {
            Tick();
            Channel now = Current;
            Channel next = now == Channel.Off ? (_inGuild ? Channel.Guild : _inGroup ? Channel.Group : Channel.Off)
                         : now == Channel.Guild ? (_inGroup ? Channel.Group : Channel.Off)
                         : Channel.Off;
            Set(next);
            _nextCheck = 0f;
        }

        private static void Set(Channel to)
        {
            try
            {
                if (to == Channel.Guild) _guildSet.Invoke(null, new object[] { true });
                else if (to == Channel.Group) _groupSet.Invoke(null, new object[] { true });
                else
                {
                    if (_guildSet != null) _guildSet.Invoke(null, new object[] { false });
                    if (_groupSet != null) _groupSet.Invoke(null, new object[] { false });
                }
            }
            catch (Exception ex)
            {
                Log.LogWarning("The chat lock could not be set (non-fatal): " + ex.Message);
            }
        }
    }
}
