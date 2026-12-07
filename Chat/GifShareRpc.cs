using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // Sharing a GIF: one custom RPC that carries the chat line and the GIF's address together, built the
    // way item sharing is (ItemShareRpc.cs - read its header for why one message and not two racing ones).
    //
    // WHAT CROSSES THE WIRE IS A REFERENCE, NEVER THE PICTURE. The payload is an id, a KLIPY URL, KLIPY's
    // slug and a title. Each receiving client then loads the picture itself, straight from KLIPY's servers
    // (GifMedia) - which is what KLIPY's integration requirements say a client must do, and which also means
    // the game server relays a few hundred bytes per GIF and never touches the picture. The server is not
    // an intermediary for KLIPY's media or its API, and has no part in the search at all.
    //
    // EVERYTHING IN THE PAYLOAD IS HOSTILE ON ARRIVAL. A modified client can put any bytes in it, so the
    // receiver re-derives what it can and checks the rest:
    //   - the URL must pass GifUrlGuard (KLIPY's own hosts, https, a plain path) or the whole share is
    //     dropped - this is the line that stops a share becoming "make everyone's game fetch my address";
    //   - the id must belong to the peer that sent it (it carries its origin), exactly as an item's does;
    //   - the title is rebuilt from printable characters only;
    //   - the chat TEXT the sender supplies is ignored and rebuilt locally, so this RPC cannot be used to
    //     put arbitrary lines in other players' chat logs;
    //   - a sender gets one GIF per second and a half, however fast their client sends.
    //
    // Trade-off, as with item sharing: a player without VikingOS has no handler for this RPC and simply does
    // not see GIF lines. Ordinary chat is untouched.
    internal static class GifShareRpc
    {
        private const string RpcName = "VikingOS_ChatGif";
        private const int PayloadVersion = 1;

        // The chat line is rebuilt on both ends ("vos_wire_chat_gif_sent": the sentence, then the sentinel id that becomes the
        // clickable title). 9L: it goes out in ENGLISH, so a transcript or a player on another build reads it as ever, and the
        // receiver rebuilds it in its own language (see RPC_ChatGif: what the sender wrote is deliberately ignored).

        private const float SendCooldown = 2f;
        private const float ReceiveCooldown = 1.5f;

        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.GifShare");

        private static long _counter;
        private static float _lastSentAt = -10f;
        private static readonly Dictionary<long, float> _lastFrom = new Dictionary<long, float>();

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
                        Diagnostics.Health("GIF sharing", false,
                            "Chat.Awake ran with no ZRoutedRpc, so the RPC could not be registered. GIF sharing is disabled for this session.");
                        return;
                    }

                    ZRoutedRpc.instance.Register<Vector3, int, UserInfo, string, ZPackage>(RpcName, RPC_ChatGif);
                    Diagnostics.Health("GIF sharing", true, $"{RpcName} registered for this session");
                }
                catch (Exception ex)
                {
                    Diagnostics.Health("GIF sharing", false,
                        $"registering {RpcName} threw, so GIF sharing is disabled for this session. Reason: {ex.Message}");
                    Log.LogError(ex.ToString());
                }
            }
        }

        // ---- send -----------------------------------------------------------------------------------

        public static bool Send(GifResult result, Talker.Type type, out string refusal)
        {
            refusal = null;

            try
            {
                // The refusals are shown on this machine only (the GIF panel's footer): plain 9L text, not wire text.
                if (result == null || !GifUrlGuard.TryMedia(result.ShareUrl, ".gif", out string url))
                {
                    refusal = VosText.L("vos_chat_gif_no_address");
                    return false;
                }

                if (!ChatFeatures.Enabled || !GifSearch.AllowedByServer)
                {
                    refusal = VosText.L("vos_chat_gif_server_off");
                    return false;
                }

                if (ZNet.instance == null || ZRoutedRpc.instance == null || Player.m_localPlayer == null
                    || ZNet.instance.LocalPlayerCharacterID == ZDOID.None)
                {
                    refusal = VosText.L("vos_chat_gif_no_world");
                    return false;
                }

                if (Time.unscaledTime - _lastSentAt < SendCooldown)
                {
                    refusal = VosText.L("vos_chat_gif_cooldown");
                    return false;
                }

                _lastSentAt = Time.unscaledTime;

                long localId = ZNet.instance.LocalPlayerCharacterID.UserID;
                string id = GifShareProtocol.MakeId(localId, ++_counter);
                string title = GifUrlGuard.Title(result.Title, 48);
                string slug = GifUrlGuard.IsSlug(result.Slug) ? result.Slug : string.Empty;

                // The sender's own line resolves from here, without waiting for the RPC to come back round.
                GifShareCache.Add(new GifShareEntry { SenderId = localId, Id = id, Url = url, Slug = slug, Title = title });

                ZPackage payload = WritePayload(id, url, slug, title, result.ShareWidth, result.ShareHeight);

                // English on the wire (9L): the receiver ignores this text and rebuilds the line in its own language, but the
                // transcript (ChatRelay) and any peer that does read it get the sentence they always did.
                string text = VosText.En("vos_wire_chat_gif_sent", ItemShareProtocol.Wrap(id));
                Vector3 pos = Player.m_localPlayer.GetHeadPoint();
                int channel = (int)type;

                Diagnostics.Trace(() => $"sending gif \"{id}\" ({title}) as {type}, payload {payload.Size()} bytes.");

                // Vanilla's per-recipient permission gate: it handles the local user first, synchronously,
                // then each peer as its relations check completes, skipping anyone who has blocked us.
                Chat.CheckPermissionsAndSendChatMessageRPCsAsync(delegate (long user, bool filterText)
                {
                    // A recipient whose platform account asks for filtered text is asking for the internet
                    // not to be piped into their chat. A GIF is exactly that, so they do not get it.
                    if (filterText) return;

                    Chat.GetChatMessageData(text, filterText, out UserInfo userInfoToSend, out string textToSend);
                    ZRoutedRpc.instance.InvokeRoutedRPC(user, RpcName, pos, channel, userInfoToSend, textToSend, payload);
                });

                return true;
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Send)} failed - GIF not shared. Reason: {ex}");
                refusal = VosText.L("vos_chat_gif_send_failed");
                return false;
            }
        }

        // ---- receive --------------------------------------------------------------------------------

        private static void RPC_ChatGif(long sender, Vector3 pos, int type, UserInfo user, string ignoredText, ZPackage payload)
        {
            try
            {
                if (Chat.instance == null || !ChatFeatures.Enabled || !GifSearch.AllowedByServer) return;

                GifShareEntry entry = ReadPayload(sender, payload);
                if (entry == null) return;

                // Per sender, however many their client sends. Checked after the payload is known good, so
                // junk cannot use up a legitimate sender's turn.
                float now = Time.unscaledTime;
                if (_lastFrom.TryGetValue(sender, out float last) && now - last < ReceiveCooldown)
                {
                    Diagnostics.Trace(() => $"gif from {sender:x} ignored: faster than one per {ReceiveCooldown} s.");
                    return;
                }
                _lastFrom[sender] = now;

                GifShareCache.Add(entry);

                Talker.Type channel = (Talker.Type)type;
                if (!ItemShareRpc.InSpeakingRange(pos, channel))
                {
                    Diagnostics.Trace(() => $"gif from {sender:x} cached but not displayed: out of {channel} range.");
                    return;
                }

                // Rebuilt here and not taken from the wire - see the header. In THIS player's language: the same sentence the
                // sender put on the wire in English (VosText.FromWire would give the same words; the text is ignored, so
                // the line is built from the key directly).
                string line = VosText.L("vos_wire_chat_gif_sent", ItemShareProtocol.Wrap(entry.Id));
                Chat.instance.OnNewChatMessage(null, sender, pos, channel, user, line);

                GifPeek.Notify(entry);
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_ChatGif)} failed for sender={sender}. Reason: {ex}");
            }
        }

        // ---- payload --------------------------------------------------------------------------------

        internal static ZPackage WritePayload(string id, string url, string slug, string title, int width, int height)
        {
            var pkg = new ZPackage();
            pkg.Write(PayloadVersion);
            pkg.Write(1);
            pkg.Write(id);
            pkg.Write(url);
            pkg.Write(slug ?? string.Empty);
            pkg.Write(title ?? string.Empty);
            pkg.Write(Mathf.Clamp(width, 0, 4096));
            pkg.Write(Mathf.Clamp(height, 0, 4096));

            // Rewound, for the same reason ItemShareRpc.WritePayload is: a ZPackage has one cursor.
            pkg.SetPos(0);
            return pkg;
        }

        // Null when the payload is not something to act on. Reads at most one entry; the count is there so a
        // later build can send several without older clients choking.
        internal static GifShareEntry ReadPayload(long sender, ZPackage payload)
        {
            if (payload == null) return null;

            int version = payload.ReadInt();
            if (version != PayloadVersion)
            {
                Log.LogWarning($"Ignoring GIF payload version {version} from {sender} (this build speaks {PayloadVersion}).");
                return null;
            }

            int count = payload.ReadInt();
            if (count < 1 || count > 8) return null;

            GifShareEntry first = null;

            for (int i = 0; i < count; i++)
            {
                string id = payload.ReadString();
                string url = payload.ReadString();
                string slug = payload.ReadString();
                string title = payload.ReadString();
                payload.ReadInt();   // width, height: hints for a future layout; the decoder reads the real ones
                payload.ReadInt();

                if (first != null) continue;   // only the first is used today

                if (!GifShareProtocol.IsGifId(id) || !ItemShareProtocol.TryGetOriginId(id, out long originId) || originId != sender)
                {
                    Log.LogWarning($"Dropping GIF share \"{id}\" from {sender}: id does not belong to that sender.");
                    return null;
                }

                if (!GifUrlGuard.TryMedia(url, ".gif", out string clean))
                {
                    Log.LogWarning($"Dropping GIF share \"{id}\" from {sender}: address is not an allowed KLIPY GIF.");
                    return null;
                }

                first = new GifShareEntry
                {
                    SenderId = sender,
                    Id = id,
                    Url = clean,
                    Slug = GifUrlGuard.IsSlug(slug) ? slug : string.Empty,
                    Title = GifUrlGuard.Title(title, 48)
                };
            }

            return first;
        }

        public static void ResetSession()
        {
            _lastFrom.Clear();
            _lastSentAt = -10f;
        }
    }
}
