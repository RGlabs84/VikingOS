using System;
using BepInEx.Logging;
using HarmonyLib;

namespace BarrkUI.ChatOverhaul
{
    // The slash commands VikingOS adds, and the one hook that catches them.
    //
    // WHY THIS IS A HOOK AND NOT A ConsoleCommand REGISTRATION. Terminal's registry is a plain dictionary
    // assignment - `commands[command.ToLower()] = this` (decompile 35518) - so a same-named command SILENTLY
    // REPLACES whatever was there, and which one survives is decided by plugin load order. Registering "w"
    // would be a coin toss between us, vanilla and any other chat mod, resolved differently on different
    // machines and different days. Reading the typed line ourselves is deterministic and beholden to
    // nobody's load order.
    //
    // Returning false from the prefix skips vanilla's InputText entirely. Terminal.SendInput clears
    // m_input.text and pushes the history entry AFTER InputText returns (37796-37806), so a line claimed
    // here still behaves normally in every respect except being run as a chat message.
    //
    // WHAT IS GATED ON THE SERVER'S CHAT SWITCH AND WHAT IS NOT. Whisper is chat - it reaches another
    // player as words - so it stands down with the rest of chat when a server turns VikingOS chat off.
    // Trading is not chat; it is an inventory feature that happens to be reachable by typing. The trade
    // BUTTON lives on the chat strip and disappears with it, which is exactly why /trade has to survive:
    // otherwise switching off chat would silently switch off trading too.
    internal static class ChatCommands
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ChatCommands");

        [HarmonyPatch(typeof(Chat), "InputText")]
        internal static class InputTextPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Chat __instance)
            {
                try
                {
                    string typed = __instance.m_input != null ? __instance.m_input.text : null;

                    // A shortcode typed in full but never closed - ":smile" and Enter - closes itself here,
                    // BEFORE vanilla reads the line: Chat.InputText (decompile 34533) starts with
                    // `string text = m_input.text`, so writing the field back is enough, and SendInput's
                    // history push after InputText returns records the closed form too. Gated on the
                    // server's chat switch like the strip that would have offered the emoji.
                    if (typed != null && ChatFeatures.Enabled)
                    {
                        string closed = EmojiPicker.CloseTypedShortcodes(typed);
                        if (!ReferenceEquals(closed, typed))
                        {
                            __instance.m_input.text = closed;
                            typed = closed;
                        }
                    }

                    return !TryHandle(typed);
                }
                catch (Exception ex)
                {
                    // Never eat the player's message over a bug in here - fall through to vanilla so the
                    // line goes out as ordinary chat rather than vanishing.
                    Log.LogError($"chat command handling failed (non-fatal, the line runs as normal chat). Reason: {ex}");
                    return true;
                }
            }
        }

        private static bool TryHandle(string typed)
        {
            if (string.IsNullOrEmpty(typed) || typed[0] != '/') return false;

            string body = typed.Substring(1);
            int space = body.IndexOf(' ');
            string verb = (space < 0 ? body : body.Substring(0, space)).ToLowerInvariant();
            string rest = space < 0 ? string.Empty : body.Substring(space + 1).Trim();

            // Trading first, and ungated - see the header.
            if (verb == "trade")
            {
                Trade(rest);
                return true;
            }

            if (!ChatFeatures.Enabled) return false;

            // GIF search: Enter on "/gif some words" sends the first result, or runs the search if there
            // is nothing to send yet. Always claimed - a /gif line is never a chat message.
            if (verb == "gif") return GifPicker.OnEnter(rest);

            return WhisperRpc.TryHandleVerb(verb, rest);
        }

        // "/trade" with no name opens the picker, which is the same thing the strip button does; with a
        // name it goes straight out, so the command is usable from a keybind or a macro.
        private static void Trade(string rest)
        {
            if (Trading.TradeRpc.Busy)
            {
                Trading.TradeWindow.BringToFront();
                return;
            }

            if (string.IsNullOrWhiteSpace(rest))
            {
                // The picker is anchored to the chat strip and drawn by it, so it has nowhere to appear on
                // a server that has switched VikingOS chat off. Saying so beats opening a control that
                // exists but cannot be seen - which is what this did until the gate was noticed.
                // 9L: every Notice here is composed and shown on this machine only (a chat line that never leaves it), so it
                // is plain VosText.L, not wire text.
                if (!ChatFeatures.Enabled)
                {
                    Notice(VosText.L("vos_chat_trade_needs_chat"));
                    return;
                }

                PlayerPicker.Open("vos_chat_picker_trade", (name, uid) => Trading.TradeRpc.Invite(name, uid));
                return;
            }

            foreach (System.Collections.Generic.KeyValuePair<string, long> player in WhisperRpc.OnlinePlayers())
            {
                if (!string.Equals(player.Key, rest, StringComparison.OrdinalIgnoreCase)) continue;

                Trading.TradeRpc.Invite(player.Key, player.Value);
                return;
            }

            Notice(VosText.L("vos_chat_no_player_online", rest));
        }

        private static void Notice(string text)
        {
            Chat chat = Chat.instance;
            if (chat == null) return;

            chat.AddString(text);
            chat.m_hideTimer = 0f;
        }
    }
}
