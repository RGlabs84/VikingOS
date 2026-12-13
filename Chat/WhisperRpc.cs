using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // Private whisper, and the reply that goes with it.
    //
    // WHY THIS EXISTS AT ALL, given that Valheim already has Talker.Type.Whisper. Vanilla's whisper is not
    // private - it is PROXIMITY. Talker.RPC_Say range-checks it against m_visperDistance (decompile
    // 26885-26898) and everyone standing close enough reads it; it is a volume, in the same family as Shout,
    // not an address. There is no "to", which is also why there is nothing for a reply to point at. So a
    // private message is a thing Valheim does not have and this file builds.
    //
    // BUILT ON THE ITEM-SHARE PATTERN, deliberately, because that file already proved the shape: register on
    // Chat.Awake (ZRoutedRpc is a per-world instance and does not exist at plugin load), send with
    // InvokeRoutedRPC, resolve on receipt. The difference is the target - a share goes to every peer through
    // Chat.CheckPermissionsAndSendChatMessageRPCsAsync, a whisper goes to exactly one uid.
    //
    // WHY THERE IS NO "THEY MIGHT NOT HAVE THE MOD" FALLBACK. Item sharing needs one, because a client
    // without VikingOS has no handler for its RPC and the line silently vanishes. A whisper does not, and
    // for a reason worth writing down: ConfigManager sets ModRequired = true and MinimumRequiredVersion =
    // Plugin.PluginVersion, so every peer on a VikingOS server is running this exact build or is not
    // connected. The version wall is a nuisance at release time and a guarantee here.
    //
    // NOT IN THE TRANSCRIPT, and not by omission. ChatRelay logs by hooking the routed "ChatMessage" RPC;
    // whispers ride their own and never reach it. A private message should not be written into a shared log
    // that a server admin reads, so this is left exactly as it is.
    internal static class WhisperRpc
    {
        // WIRE IDENTITY. Both ends must agree; the version wall above guarantees they do.
        private const string RpcName = "VikingOS_Whisper";

        // Soft violet - distinct from vanilla's yellow shout and white say at a glance, which is the whole
        // job of the colour. Rich text, because vanilla's chat output is TMP and already renders it.
        private const string Colour = "#E39BFF";

        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Whisper");

        // Who to answer. Set on RECEIPT ONLY - never on send - because "reply" means "answer the last person
        // who spoke to me", and setting it when you whisper someone would make /r bounce your own last
        // outgoing message back at its recipient, which is a different and much less useful command.
        private static long _lastFromId;
        private static string _lastFromName;

        public static bool CanReply => _lastFromId != 0L && !string.IsNullOrEmpty(_lastFromName);
        public static string LastFromName => _lastFromName;

        public static void ResetSession()
        {
            _lastFromId = 0L;
            _lastFromName = null;
        }

        // ---- registration ------------------------------------------------------------------------------

        // Same anchor and the same reasoning as ItemShareRpc.RegisterPatch: ZRoutedRpc.instance does not
        // exist at plugin Awake and m_functions is rebuilt on every world entry, so registration has to
        // happen once per session at a point where the router is known to be live. Vanilla registers
        // "ChatMessage" in this very method, which is the proof.
        [HarmonyPatch]
        internal static class RegisterPatch
        {
            [HarmonyPatch(typeof(Chat), "Awake")]
            [HarmonyPostfix]
            private static void Chat_Awake_Postfix()
            {
                try
                {
                    if (ZRoutedRpc.instance == null)
                    {
                        Diagnostics.Health("Whisper", false,
                            "Chat.Awake ran with no ZRoutedRpc, so the whisper RPC could not be registered. Whispers are disabled for this session.");
                        return;
                    }

                    ZRoutedRpc.instance.Register<string, string>(RpcName, RPC_Whisper);
                    Diagnostics.Health("Whisper", true, $"{RpcName} registered for this session");
                }
                catch (Exception ex)
                {
                    Diagnostics.Health("Whisper", false,
                        $"registering {RpcName} threw, so whispers are disabled for this session. Reason: {ex.Message}");
                    Log.LogError(ex.ToString());
                }
            }
        }

        // ---- the chat commands -------------------------------------------------------------------------

        // Dispatched from ChatCommands, which owns the Chat.InputText hook. True when the verb was ours.
        public static bool TryHandleVerb(string verb, string rest)
        {
            switch (verb)
            {
                case "w":
                case "whisper":
                case "msg":
                case "tell":
                    SendToTypedName(rest);
                    return true;

                case "r":
                case "reply":
                    Reply(rest);
                    return true;

                default:
                    return false;
            }
        }

        // Shown by the /? help line in ChatCommands, so the list of verbs lives beside the switch that
        // implements it rather than in a string somewhere else that will drift.
        public const string Usage = "/w <player> <message> · /r <message> replies to the last whisper you got";

        // ---- sending -----------------------------------------------------------------------------------

        // "/w Some Player hello there" - the name and the message are not separated by anything, because
        // Valheim player names contain spaces and always have. Resolved by matching the LONGEST player name
        // the line starts with, so "Ross" and "Ross the Elder" both work and the longer one wins when both
        // are online. Anything else would make one of those two players unreachable.
        private static void SendToTypedName(string rest)
        {
            // 9L: every Notice below is composed and shown on THIS machine only, so it is plain VosText.L (never wire text).
            if (string.IsNullOrEmpty(rest))
            {
                Notice(VosText.L("vos_chat_whisper_usage"));
                return;
            }

            if (!TryMatchName(rest, out string name, out long uid, out string text))
            {
                // The typed name is echoed back rather than a bare "not found": nine times out of ten the
                // player has mistyped it or the target has logged off, and seeing what we read tells them.
                string attempted = rest.Split(' ')[0];
                Notice(VosText.L("vos_chat_whisper_no_player", attempted));
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                Notice(VosText.L("vos_chat_whisper_say_something", name));
                return;
            }

            Send(uid, name, text);
        }

        private static void Reply(string text)
        {
            if (!CanReply)
            {
                Notice(VosText.L("vos_chat_reply_nobody"));
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                Notice(VosText.L("vos_chat_reply_usage", _lastFromName));
                return;
            }

            // The remembered uid is used as-is rather than re-resolved by name: if they have logged off, the
            // routed RPC simply goes nowhere, which is the same outcome as re-resolving and failing, without
            // the failure mode where a DIFFERENT player has since taken a similar name.
            Send(_lastFromId, _lastFromName, text);
        }

        public static void Send(long targetUid, string targetName, string text)
        {
            try
            {
                if (ZRoutedRpc.instance == null || Player.m_localPlayer == null) return;

                if (targetUid == 0L)
                {
                    Notice(VosText.L("vos_chat_whisper_unreachable"));
                    return;
                }

                string from = Player.m_localPlayer.GetPlayerName();

                // Only the sender's NAME and the message itself travel (no composed English sentence), so a whisper has
                // no wire text to keep in English: each end writes its own "[you -> name]" / "[name -> you]" tag below.
                ZRoutedRpc.instance.InvokeRoutedRPC(targetUid, RpcName, from, text);

                // The sender's own copy, echoed locally. The RPC is addressed to ONE peer and does not come
                // back around, so without this the player would type into what looks like a void.
                Show(VosText.L("vos_chat_whisper_tag_out", targetName), text);

                Diagnostics.Trace(() => $"whisper -> {targetName} ({targetUid:x}): {text.Length} chars.");
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Send)} failed - whisper not sent. Reason: {ex}");
                Notice(VosText.L("vos_chat_whisper_failed"));
            }
        }

        // ---- receiving ---------------------------------------------------------------------------------

        private static void RPC_Whisper(long sender, string fromName, string text)
        {
            try
            {
                if (Chat.instance == null) return;

                // Everything off the wire is hostile. A name is drawn into a rich-text line, so a peer
                // sending "</color><size=200>" would otherwise reformat the recipient's chat window.
                string safeName = Sanitise(fromName, 32);
                string safeText = Sanitise(text, 500);

                if (string.IsNullOrEmpty(safeText)) return;

                _lastFromId = sender;
                _lastFromName = string.IsNullOrEmpty(safeName) ? VosText.L("vos_chat_someone") : safeName;

                // What actually survived the sanitiser, kept only so vikingos_whispertest can assert on the
                // received end rather than on what it hoped was received. Costs one reference.
                ForTesting.LastReceivedText = safeText;
                ForTesting.LastReceivedFrom = sender;
                ForTesting.ReceivedCount++;

                Show(VosText.L("vos_chat_whisper_tag_in", _lastFromName), safeText);

                Diagnostics.Trace(() => $"whisper <- {_lastFromName} ({sender:x}): {safeText.Length} chars.");
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_Whisper)} failed for sender={sender}. Reason: {ex}");
            }
        }

        // Angle brackets are the whole attack surface: TMP reads them as markup and vanilla's own
        // OnNewChatMessage strips them from ordinary chat for exactly this reason. Stripped rather than
        // escaped, matching what vanilla does to a normal line.
        private static string Sanitise(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;

            string cleaned = value.Replace('<', ' ').Replace('>', ' ').Trim();
            return cleaned.Length > maxLength ? cleaned.Substring(0, maxLength) : cleaned;
        }

        // ---- display -----------------------------------------------------------------------------------

        private static void Show(string tag, string text)
        {
            Chat chat = Chat.instance;
            if (chat == null) return;

            chat.AddString($"<color={ChatColours.WhisperHex(Colour)}>{tag}</color> {text}");

            // Vanilla hides the chat box on a ten-second timer that only its OWN incoming messages reset
            // (34392). A whisper that arrived into a hidden window would be a private message the player
            // never saw.
            chat.m_hideTimer = 0f;
        }

        // Local-only feedback - a usage line, a name that did not resolve. Never leaves this machine.
        private static void Notice(string text)
        {
            Chat chat = Chat.instance;
            if (chat == null) return;

            chat.AddString($"<color={ChatColours.WhisperHex(Colour)}>{text}</color>");
            chat.m_hideTimer = 0f;
        }

        // ---- who is online -----------------------------------------------------------------------------

        // Longest-match-wins, so a name that is a prefix of another still addresses the right player.
        private static bool TryMatchName(string rest, out string name, out long uid, out string text)
        {
            name = null;
            uid = 0L;
            text = null;

            int bestLength = -1;

            foreach (KeyValuePair<string, long> player in OnlinePlayers())
            {
                if (player.Key.Length <= bestLength) continue;
                if (!rest.StartsWith(player.Key, StringComparison.OrdinalIgnoreCase)) continue;

                bestLength = player.Key.Length;
                name = player.Key;
                uid = player.Value;
                text = rest.Substring(player.Key.Length).Trim();
            }

            return bestLength >= 0;
        }

        // ---- test hooks --------------------------------------------------------------------------------
        //
        // For vikingos_whispertest and nothing else. Read-only observation of what the RECEIVING half
        // actually got, which is the only way a self-test can tell "the whisper arrived intact" from "the
        // whisper was sent and we assume the rest".
        //
        // Whispering yourself is deliberately not a feature and is not being made one - OnlinePlayers still
        // excludes you, so neither the picker nor /w will ever offer it. The harness addresses its own uid
        // directly, which works because a routed RPC aimed at yourself is handled in process (70934).
        internal static class ForTesting
        {
            public static string LastReceivedText = string.Empty;
            public static long LastReceivedFrom;
            public static int ReceivedCount;

            public static void Forget()
            {
                LastReceivedText = string.Empty;
                LastReceivedFrom = 0L;
                ReceivedCount = 0;
            }

            // Lets the harness verify that a reply targets what actually whispered us, without having to
            // reach into private state to find out.
            public static long ReplyTargetId => _lastFromId;
            public static string ReplyTargetName => _lastFromName;
        }

        // The peer list as name -> routing uid. m_characterID.UserID is what vanilla itself addresses a
        // routed chat message to (CheckPermissionsAndSendChatMessageRPCsAsync, 34593-34600), so it is the
        // right identity to whisper at; ZDOID.None means the player has not finished spawning and cannot
        // receive anything yet.
        public static IEnumerable<KeyValuePair<string, long>> OnlinePlayers()
        {
            if (ZNet.instance == null) yield break;

            ZDOID self = ZNet.instance.LocalPlayerCharacterID;

            foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList())
            {
                if (info.m_characterID == ZDOID.None) continue;
                if (info.m_characterID == self) continue;              // whispering yourself is not a feature
                if (string.IsNullOrEmpty(info.m_name)) continue;

                yield return new KeyValuePair<string, long>(info.m_name, info.m_characterID.UserID);
            }
        }
    }
}
