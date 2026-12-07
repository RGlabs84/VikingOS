using System;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // Item sharing rides on ONE custom RPC that carries the chat line and the item data together, rather
    // than a data RPC racing a vanilla chat message. That is the whole reason this exists:
    //
    //   Two messages cannot be ordered. Vanilla chat leaves by two different routes depending on channel -
    //   Shout goes out as a routed "ChatMessage" per recipient (decompile 34568-34574), Normal/Whisper go
    //   through Talker.Say as a ZDO-targeted "Say" (26871-26879) - and a dedicated server relays them with
    //   no ordering guarantee against a separate broadcast of ours. If the data lost that race the link
    //   resolved to dead "[shared item]" text permanently, because resolution happens once as the message
    //   is displayed and never runs again.
    //
    //   One message cannot race itself. RPC_ChatItem below resolves and caches the item, THEN hands the
    //   text to vanilla's own Chat.OnNewChatMessage, in the same call stack. The cache hit is guaranteed
    //   by construction; there is no retry logic because there is nothing to retry.
    //
    // Only item-share lines use this RPC. Ordinary chat is untouched vanilla. We replace the TRANSPORT
    // only, never the pipeline: sending still goes through Chat.CheckPermissionsAndSendChatMessageRPCsAsync
    // (34582) so platform mute/block permission checks and CensorShittyWords filtering run per recipient
    // exactly as vanilla runs them, and receiving still lands in Chat.OnNewChatMessage (34364) so the
    // `<`/`>` strip, chat buffer, world text and hide timer all behave normally.
    //
    // Trade-off, stated plainly: a player without VikingOS installed does not see item-share lines at all,
    // because their client has no handler for this RPC. Ordinary chat between them and a VikingOS user is
    // completely unaffected.
    //
    // WHAT CROSSES THE WIRE: per VALHEIM-API-REFERENCE 04-ITEMDROP-SHAREDDATA.md, "nothing from SharedData
    // is ever serialized or networked" by vanilla - items travel as a prefab name only. We keep that shape:
    // prefab name plus the handful of INSTANCE fields that vary per copy, with the receiver resolving base
    // stats, tooltip and icon from its own ObjectDB. A shared card therefore reflects whatever other mods
    // did to that item's SharedData or GetTooltip() on the VIEWER's client, with no duplicated stat maths
    // here. A ZPackage payload also means no 6-generic ceiling to design around.
    internal static class ItemShareRpc
    {
        // WIRE IDENTITY - the sender invokes this name on the recipient, so both ends must agree. Renamed
        // at 0.6.0 with the plugin GUID; a client on the other side of that version silently shows no
        // item-share lines, exactly as one without the mod installed does.
        private const string RpcName = "VikingOS_ChatItem";
        private const int PayloadVersion = 1;

        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ItemShareRpc");

        private static long _counter;

        // ---- registration ------------------------------------------------------------------------------

        // ZRoutedRpc.instance is null until ZNet.Awake constructs it (decompile 66897), which happens on
        // entering a world - NOT at BepInEx plugin Awake, which runs in the start scene. Worse, m_functions
        // is an INSTANCE field (70867) on a ZRoutedRpc that is rebuilt on every world entry, so a one-shot
        // registration would be discarded on the next world join even if it had somewhere to land.
        //
        // Chat.Awake is the right anchor for both problems: it runs once per session, and vanilla itself
        // registers "ChatMessage" there (34218), which is proof ZRoutedRpc is live by that point.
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
                        Diagnostics.Health("Item sharing", false,
                            "Chat.Awake ran with no ZRoutedRpc, so the RPC could not be registered. Sharing is disabled for this session.");
                        return;
                    }

                    ZRoutedRpc.instance.Register<Vector3, int, UserInfo, string, ZPackage>(RpcName, RPC_ChatItem);
                    Diagnostics.Health("Item sharing", true, $"{RpcName} registered for this session");
                }
                catch (Exception ex)
                {
                    Diagnostics.Health("Item sharing", false,
                        $"registering {RpcName} threw, so sharing is disabled for this session. Reason: {ex.Message}");
                    Log.LogError(ex.ToString());
                }
            }
        }

        // ---- send --------------------------------------------------------------------------------------

        public static bool Send(ItemDrop.ItemData item, Talker.Type type)
        {
            try
            {
                if (item?.m_shared == null || item.m_dropPrefab == null)
                {
                    Log.LogWarning("Send: item has no m_shared/m_dropPrefab, refusing to share an item with nothing to identify it by.");
                    return false;
                }

                if (ZNet.instance == null || ZRoutedRpc.instance == null || Player.m_localPlayer == null)
                {
                    return false;
                }

                // LocalPlayerCharacterID is m_characterID (66879) and is ZDOID.None - UserID 0 - until the
                // local player has actually spawned. Minting share ids off 0 would collide across players.
                ZDOID characterId = ZNet.instance.LocalPlayerCharacterID;
                if (characterId == ZDOID.None)
                {
                    return false;
                }

                long localId = characterId.UserID;
                string prefabName = item.m_dropPrefab.name;

                // "{originUserId:x}-{counter:x}" - the id carries its own origin, so a receiver can verify
                // that the peer who sent a message is the peer the share claims to come from without any
                // lookup, cache hit or ordering assumption. See ItemShareProtocol.TryGetOriginId.
                string shareId = $"{localId:x}-{++_counter:x}";

                // Seed our own cache so the sender's copy of their own line resolves without depending on
                // the RPC coming back around.
                ItemShareCache.Add(shareId, BuildEntry(localId, prefabName, item.m_quality, item.m_variant,
                    item.m_durability, item.m_crafterName));

                ZPackage payload = WritePayload(shareId, prefabName, item.m_quality, item.m_variant,
                    item.m_durability, item.m_crafterName ?? string.Empty);

                // English on the wire (9L): "shared <sentinel+id>". The sentinel is protocol and its bytes are untouched;
                // the receiver turns the sentence into its own language in RPC_ChatItem (VosText.FromWire), and the
                // transcript (ChatRelay) keeps reading the English line.
                string text = VosText.En("vos_wire_chat_shared", ItemShareProtocol.Wrap(shareId));
                Vector3 pos = Player.m_localPlayer.GetHeadPoint();
                int channel = (int)type;

                // Same per-recipient permission gate vanilla uses for its own chat - it invokes the handler
                // synchronously for the local user first (34593), then asynchronously per peer as each
                // relations check completes, skipping anyone who has us blocked.
                Diagnostics.Trace(() =>
                    $"sending share \"{shareId}\": {prefabName} q{item.m_quality} v{item.m_variant} " +
                    $"dur{item.m_durability:F1} as {type}, payload {payload.Size()} bytes.");

                int recipients = 0;
                Chat.CheckPermissionsAndSendChatMessageRPCsAsync(delegate (long user, bool filterText)
                {
                    Chat.GetChatMessageData(text, filterText, out UserInfo userInfoToSend, out string textToSend);
                    ZRoutedRpc.instance.InvokeRoutedRPC(user, RpcName, pos, channel, userInfoToSend, textToSend, payload);

                    // Counts up as each peer's permission check completes, so the running total is the
                    // point - the first line is the local player, resolved synchronously (decompile 34593).
                    recipients++;
                    Diagnostics.Trace(() => $"share \"{shareId}\" dispatched to {user:x} (recipient {recipients}, filtered={filterText}).");
                });

                return true;
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Send)} failed - item not shared. Reason: {ex}");
                return false;
            }
        }

        // ---- receive -----------------------------------------------------------------------------------

        private static void RPC_ChatItem(long sender, Vector3 pos, int type, UserInfo user, string text, ZPackage payload)
        {
            try
            {
                if (Chat.instance == null) return;

                // Cache the item BEFORE handing the text to the display path. This ordering is the entire
                // point of carrying both in one RPC - by the time ChatMessagePatch's OnNewChatMessage
                // prefix resolves the sentinel, the entry it needs is already there.
                ReadPayload(sender, payload);

                Talker.Type channel = (Talker.Type)type;
                if (!InSpeakingRange(pos, channel))
                {
                    Diagnostics.Trace(() => $"share message from {sender:x} cached but not displayed: out of {channel} range.");
                    return;
                }

                // 9L: the sender's English "shared <link>" is shown in this player's language. Only this line is touched
                // (what other players typed is not ours to translate), and anything FromWire does not recognise comes
                // back exactly as it arrived.
                text = VosText.FromWire(text);

                // `go` is null exactly as vanilla's own routed chat passes it (RPC_ChatMessage, 34558), so
                // the floating world text sits at the speaker's head point rather than tracking them.
                Chat.instance.OnNewChatMessage(null, sender, pos, channel, user, text);
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(RPC_ChatItem)} failed for sender={sender}. Reason: {ex}");
            }
        }

        // Mirrors how vanilla scopes each channel: Normal and Whisper are distance-limited on receipt by
        // Talker.RPC_Say (26885-26898), while Shout is NOT - it is sent per-recipient across the whole
        // player list with no distance test at all (34568-34574). Distances are read off the local Talker
        // rather than hardcoded so any mod that retunes them is respected.
        internal static bool InSpeakingRange(Vector3 pos, Talker.Type type)
        {
            if (type == Talker.Type.Shout || type == Talker.Type.Ping) return true;

            Player localPlayer = Player.m_localPlayer;
            if (localPlayer == null) return false;

            Talker talker = localPlayer.GetComponent<Talker>();
            if (talker == null) return true;

            float range = type == Talker.Type.Whisper ? talker.m_visperDistance : talker.m_normalDistance;
            return Vector3.Distance(localPlayer.transform.position, pos) < range;
        }

        // ---- payload -----------------------------------------------------------------------------------

        // Versioned and count-prefixed so a later build can carry several items per message, or extra
        // fields, without every older client choking on the read.
        private static ZPackage WritePayload(string shareId, string prefabName, int quality, int variant,
            float durability, string crafterName)
        {
            ZPackage pkg = new ZPackage();
            pkg.Write(PayloadVersion);
            pkg.Write(1);
            pkg.Write(shareId);
            pkg.Write(prefabName);
            pkg.Write(quality);
            pkg.Write(variant);
            pkg.Write(durability);
            pkg.Write(crafterName ?? string.Empty);

            // Returned ready to read. A ZPackage has ONE cursor, so Write leaves it at the end of what it
            // just wrote and Read(Write(x)) reads nothing at all.
            //
            // This payload is not currently broken by that, and the reason is worth stating so nobody
            // "simplifies" it away: its only caller hands it straight to InvokeRoutedRPC, whose transport
            // copies the whole buffer via GetArray() regardless of position and rebuilds it at 0 on the far
            // side - and the sender seeds its own cache from BuildEntry rather than by re-reading this.
            // So the bug is latent here, not live.
            //
            // It went live in TradeItem.Write, where a self-test read a payload back without sending it and
            // every item in a 21-item inventory failed identically. Same one-line ending, applied here so
            // the next thing that reads a payload back does not have to rediscover it. (0.8.0.)
            pkg.SetPos(0);

            return pkg;
        }

        private static void ReadPayload(long sender, ZPackage payload)
        {
            if (payload == null) return;

            int version = payload.ReadInt();
            if (version != PayloadVersion)
            {
                Log.LogWarning($"Ignoring item share payload version {version} from {sender} (this build speaks {PayloadVersion}).");
                return;
            }

            int count = payload.ReadInt();
            for (int i = 0; i < count; i++)
            {
                string shareId = payload.ReadString();
                string prefabName = payload.ReadString();
                int quality = payload.ReadInt();
                int variant = payload.ReadInt();
                float durability = payload.ReadSingle();
                string crafterName = payload.ReadString();

                // The id encodes its origin, so a peer cannot broadcast item data under somebody else's
                // identity. ItemShareProtocol.ResolveLinks re-checks the same thing against the message
                // sender, which additionally catches an id replayed out of an older message.
                if (!ItemShareProtocol.TryGetOriginId(shareId, out long originId) || originId != sender)
                {
                    Log.LogWarning($"Dropping item share \"{shareId}\" from {sender}: id does not belong to that sender.");
                    continue;
                }

                ItemShareEntry entry = BuildEntry(sender, prefabName, quality, variant, durability, crafterName);
                ItemShareCache.Add(shareId, entry);

                Diagnostics.Trace(() =>
                    $"received share \"{shareId}\" from {sender:x}: {prefabName} q{quality} v{variant} " +
                    $"-> \"{entry.DisplayName}\", icon={(entry.Icon != null ? "yes" : "no")}, " +
                    $"tooltip={(entry.TooltipText != null ? entry.TooltipText.Length + " chars" : "none")}. " +
                    $"Cache now holds {ItemShareCache.Count}.");
            }
        }

        // ---- resolution --------------------------------------------------------------------------------

        // Resolves display name/tooltip/icon the way vanilla itself would render this item, by building a
        // real (if disposable) ItemData against the RECEIVING client's own ObjectDB rather than trusting
        // pre-rendered strings off the wire. Clone() is shallow - m_shared stays a live reference to the
        // prefab's SharedData (verified: MemberwiseClone plus a fresh m_customData dict, decompile
        // 58178-58183) - so another mod's SharedData edits and GetTooltip() postfixes are picked up
        // exactly as they are for this client's own inventory.
        //
        // Every value used here arrives from the network and is treated as hostile: prefabName may be null
        // (ObjectDB.GetItemPrefab dereferences it without a guard, 90023-90025) and variant indexes an
        // array unchecked (GetIcon, 58396-58399).
        private static ItemShareEntry BuildEntry(long sender, string prefabName, int quality, int variant,
            float durability, string crafterName)
        {
            var entry = new ItemShareEntry
            {
                SenderId = sender,
                PrefabName = prefabName ?? "unknown",
                Quality = quality,
                Variant = variant,
                Durability = durability,
                CrafterName = crafterName ?? string.Empty,
                DisplayName = prefabName ?? "unknown",
                TooltipText = null,
                Icon = null
            };

            if (string.IsNullOrEmpty(prefabName) || ObjectDB.instance == null)
            {
                return entry;
            }

            GameObject prefab = ObjectDB.instance.GetItemPrefab(prefabName);
            ItemDrop itemDrop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (itemDrop == null || itemDrop.m_itemData?.m_shared == null)
            {
                Log.LogWarning($"BuildEntry: prefab \"{prefabName}\" not found in this client's ObjectDB (different mod list?) - falling back to the raw prefab name for display.");
                return entry;
            }

            ItemDrop.ItemData clone = itemDrop.m_itemData.Clone();
            clone.m_quality = Mathf.Max(1, quality);
            clone.m_variant = ClampVariant(variant, clone.m_shared);
            clone.m_durability = durability;
            clone.m_crafterName = crafterName ?? string.Empty;
            clone.m_dropPrefab = prefab;

            // Prefab ItemData is Unity-deserialized, so the `= Game.m_worldLevel` field initializer on
            // m_worldLevel (58148) never ran - it reads 0. GetTooltip feeds that straight into its stat
            // scaling (58393), which is why vanilla assigns it explicitly at every real item-creation site
            // (11427, 56664, 56836, 57630). Without this line every shared card renders at world level 0.
            clone.m_worldLevel = Game.m_worldLevel;

            entry.Variant = clone.m_variant;
            entry.DisplayName = Localization.instance != null
                ? Localization.instance.Localize(clone.m_shared.m_name)
                : clone.m_shared.m_name;

            // GetTooltip() returns text full of $-tokens ($item_torch_description, $item_durability, ...) -
            // vanilla localizes at DISPLAY time when the string lands in a uGUI tooltip, a step our IMGUI
            // card does not go through. Localized here, once, on the viewer's own language.
            string tooltip = clone.GetTooltip();
            entry.TooltipText = Localization.instance != null
                ? Localization.instance.Localize(tooltip)
                : tooltip;
            entry.Icon = clone.GetIcon();

            return entry;
        }

        private static int ClampVariant(int variant, ItemDrop.ItemData.SharedData shared)
        {
            int iconCount = shared.m_icons?.Length ?? 0;
            if (iconCount == 0) return 0;
            return Mathf.Clamp(variant, 0, iconCount - 1);
        }
    }
}
