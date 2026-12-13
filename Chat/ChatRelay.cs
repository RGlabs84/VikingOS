using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx.Logging;
using HarmonyLib;
using Splatform;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // A chat transcript on disk, and a way to talk back from outside the game.
    //
    // TWO HOOKS, BECAUSE A MESSAGE CAN TAKE EITHER OF TWO ROUTES AND SOMETIMES NEITHER LEAVES THE MACHINE.
    // The first version watched only the wire and logged nothing at all in a one-player test. The reason is
    // in InvokeRoutedRPC (70934):
    //
    //     if (targetPeerID == m_id || targetPeerID == 0L) HandleRoutedRPC(data);
    //     if (targetPeerID != m_id)                       RouteRPC(data);
    //
    // and in CheckPermissionsAndSendChatMessageRPCsAsync (34582), which addresses a shout to each PLAYER in
    // GetPlayerList() one at a time. A dedicated server is not a player. So when you are the ONLY player on
    // a server, the single recipient of your own shout is yourself, targetPeerID == m_id, and the message is
    // handled locally with RouteRPC never called - nothing crosses the wire for anyone to log.
    //
    //   HandleRoutedRPC - everything this machine actually handles: its own messages, and anything that
    //                     arrived addressed to it.
    //   RouteRPC        - everything this machine sends or, on a server, relays onward to someone else.
    //
    // Together they cover every case; m_msgID (unique per sender per message) deduplicates the overlap.
    // Both take a decoded RoutedRPCData, so there is no raw packet parsing - only the parameter block has
    // to be read, and its position is saved and restored around the read because vanilla is not necessarily
    // finished with it.
    //
    // The parameter block has NO type tags (ZRpc.Serialize, 71349, writes values back to back), so it is
    // read positionally: Vector3, int type, UserInfo (name then id), string text. Our own item-share RPC
    // opens with the same four, which is why one parser serves both.
    //
    // CONSEQUENCE WORTH KNOWING: a solo player's chat is logged by their own client and by nothing else,
    // because it genuinely never leaves the machine. A server transcript fills up once there are two.
    //
    // THE OUTBOX is the other half, and it exists because a headless server has no console to type into.
    // Anything appended to Chats\outbox.txt is broadcast as a shout and the file is emptied. That makes a
    // one-person multiplayer test possible: one side plays, the other reads the transcript and answers by
    // writing a line. It is a testing tool and it says so in its own header - a server that does not want
    // it simply never creates the file.
    internal static class ChatRelay
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ChatRelay");

        private const string ChatMessageRpc = "ChatMessage";
        private const string ItemShareRpcName = "VikingOS_ChatItem";
        private const string GifShareRpcName = "VikingOS_ChatGif";

        // GetStableHashCode is Valheim's own, so these match what ZRoutedRpc keyed the method by.
        private static readonly int ChatMessageHash = ChatMessageRpc.GetStableHashCode();
        private static readonly int ItemShareHash = ItemShareRpcName.GetStableHashCode();
        private static readonly int GifShareHash = GifShareRpcName.GetStableHashCode();

        private const string OutboxName = "outbox.txt";
        private const float OutboxPollSeconds = 1f;

        private static float _nextOutboxPoll;
        private static string _writtenHeaderFor;

        public static string ChatsDir => ModPaths.InConfigDir("Chats");

        private static bool Enabled =>
            Configuration.ConfigManager.chatLog == null || Configuration.ConfigManager.chatLog.Value;

        // ---- the transcript ------------------------------------------------------------------------------

        // ⚠️ DEDUPED ON THE MESSAGE, NOT ON THE PACKET, AND THE DIFFERENCE IS THE WHOLE BUG.
        //
        // This used to key on data.m_msgID, on the reasoning that a message caught by both hooks is one
        // packet seen twice. That is true, and it is not the only way a line arrives twice.
        // CheckPermissionsAndSendChatMessageRPCsAsync (34582) addresses a shout to each PLAYER in
        // GetPlayerList() ONE AT A TIME, so one thing you typed becomes N separate InvokeRoutedRPC calls
        // with N different msgIDs. On your own client the packet to yourself is handled locally
        // (HandleRoutedRPC) and the packet to everyone else goes out (RouteRPC) - two sightings, two ids,
        // and a per-packet key cannot collapse them because they really are two different packets.
        //
        // FOUND ONLY BY THE FIRST TWO-CLIENT TEST (2026-08-07), and it could not have been found any other
        // way: alone, you are the only recipient, RouteRPC is never called, and exactly one line is written.
        // Every solo transcript in this project is clean for that reason. It scaled with headcount - the
        // tester's own lines appeared twice with two players and would have appeared three times with three,
        // while the other player's lines were always correct, because a receiver only ever sees the one
        // packet addressed to it.
        //
        // The key is therefore what a human would call the same message - sender, channel and text - held
        // for a SHORT window. The window has to be short enough that deliberately sending the same word
        // twice still logs twice, and long enough to cover one fan-out; the fan-out is a single call chain,
        // so sub-second is generous either way. Time rather than frame count because that method is async
        // and its awaits can straddle a frame boundary.
        private const float SameMessageWindow = 0.75f;
        private const int SeenCapacity = 256;

        private static readonly Dictionary<string, float> _seen = new Dictionary<string, float>();
        private static float _nextSeenSweep;

        private static bool FirstSighting(string key)
        {
            float now = Time.unscaledTime;

            if (_seen.TryGetValue(key, out float last) && now - last < SameMessageWindow)
            {
                // Refresh, so a fan-out across many players cannot age out mid-fan and let the tail through.
                _seen[key] = now;
                return false;
            }

            _seen[key] = now;

            // Swept on a timer rather than per call: this runs on every routed RPC, and the dictionary only
            // grows while people are talking. Anything older than the window can never suppress anything.
            if (now >= _nextSeenSweep || _seen.Count > SeenCapacity)
            {
                _nextSeenSweep = now + 5f;

                var stale = new List<string>();
                foreach (KeyValuePair<string, float> kv in _seen)
                {
                    if (now - kv.Value >= SameMessageWindow) stale.Add(kv.Key);
                }
                foreach (string k in stale) _seen.Remove(k);
            }

            return true;
        }

        [HarmonyPatch]
        internal static class RoutedRpcPatch
        {
            // Handled here: this machine's own messages, and anything addressed to it.
            [HarmonyPatch(typeof(ZRoutedRpc), "HandleRoutedRPC")]
            [HarmonyPostfix]
            private static void HandleRoutedRPC_Postfix(ZRoutedRpc.RoutedRPCData data) => Observe(data);

            // Sent or relayed from here: on a server that is every message passing through to someone else.
            [HarmonyPatch(typeof(ZRoutedRpc), "RouteRPC")]
            [HarmonyPostfix]
            private static void RouteRPC_Postfix(ZRoutedRpc.RoutedRPCData rpcData) => Observe(rpcData);
        }

        private static void Observe(ZRoutedRpc.RoutedRPCData data)
        {
            if (!Enabled || data == null || data.m_parameters == null) return;
            if (data.m_methodHash != ChatMessageHash && data.m_methodHash != ItemShareHash && data.m_methodHash != GifShareHash) return;

            try
            {
                // Which kind of line this is, for the transcript's channel column. Item and GIF shares open
                // with the same four fields as ordinary chat, which is why one parser serves all three.
                string kind = data.m_methodHash == ItemShareHash ? "item" : data.m_methodHash == GifShareHash ? "gif" : "text";

                // Read BEFORE the dedupe now, because the key is made of what was said. Cheap - four reads
                // off a buffer that is already in hand - and bounded by how fast people can type.
                if (!TryReadChat(data.m_parameters, out int type, out string name, out string id, out string text)) return;

                // Keyed on the platform id first: two players can pick the same display name, and the id is
                // the only part of this that is actually theirs. The fields are joined on U+0001, a control
                // character no chat message can contain, so a name ending in the next field's opening
                // characters cannot forge a collision. Spelled as an escape, never typed: this file stays
                // pure ASCII on disk (see the encoding rule in HANDOFF.md).
                string key = string.Join("\u0001",
                    id ?? string.Empty,
                    name ?? string.Empty,
                    type.ToString(CultureInfo.InvariantCulture),
                    kind,
                    text ?? string.Empty);

                if (!FirstSighting(key)) return;

                Append(type, name, id, text, kind);
            }
            catch (Exception ex)
            {
                // Never let a logging failure touch the chat path - this runs on every routed RPC.
                Log.LogError($"chat transcript failed for one message (non-fatal). Reason: {ex.Message}");
            }
        }

        // Positional read of ZRpc's untagged parameter block. Any shortfall means this is not the message
        // shape we thought it was, so it is skipped rather than guessed at.
        private static bool TryReadChat(ZPackage p, out int type, out string name, out string id, out string text)
        {
            type = 0;
            name = null;
            id = null;
            text = null;

            // Saved and RESTORED, not just rewound: unlike the old raw-packet hook, these run at points
            // where vanilla may not be finished with the buffer, and consuming it would break the very
            // message being logged.
            int pos = p.GetPos();

            try
            {
                p.SetPos(0);

                // Vector3: three floats, exactly as ZPackage.Write(Vector3) laid them down.
                p.ReadSingle();
                p.ReadSingle();
                p.ReadSingle();

                type = p.ReadInt();

                // UserInfo.Deserialize (61489): name, then the platform id as a string.
                name = p.ReadString();
                id = p.ReadString();
                text = p.ReadString();
            }
            finally
            {
                p.SetPos(pos);
            }

            return !string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(name);
        }

        // One file per day, appended. Named by DATE rather than by session because a server restart mid-day
        // should continue the same transcript, not start a rival one.
        private static void Append(int type, string name, string id, string text, string kind)
        {
            DateTime now = DateTime.Now;
            string path = Path.Combine(ChatsDir, $"chat-{now:yyyy-MM-dd}.log");

            Directory.CreateDirectory(ChatsDir);

            var sb = new StringBuilder();

            // A header once per file, so a transcript handed to someone else explains itself.
            if (_writtenHeaderFor != path && !File.Exists(path))
            {
                sb.AppendLine($"# VikingOS chat transcript - {now:yyyy-MM-dd}");
                sb.AppendLine("# time     | channel | player (platform id) | message");
            }
            _writtenHeaderFor = path;

            string channel = Channel(type) + (kind == "text" ? string.Empty : "+" + kind);
            sb.AppendLine($"{now:HH:mm:ss} | {channel,-8} | {name} ({id}) | {text}");

            File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static string Channel(int type)
        {
            switch (type)
            {
                case 0: return "whisper";
                case 1: return "normal";
                case 2: return "shout";
                case 3: return "ping";
                default: return "type" + type.ToString(CultureInfo.InvariantCulture);
            }
        }

        // ---- the outbox ----------------------------------------------------------------------------------

        // Polled rather than FileSystemWatcher-ed: a watcher fires on the OS thread pool and everything
        // below has to happen on Unity's main thread, so the callback would only be able to set a flag that
        // this method already is. One File.Exists a second costs nothing.
        public static void Pump()
        {
            if (!Enabled) return;
            if (Time.unscaledTime < _nextOutboxPoll) return;
            _nextOutboxPoll = Time.unscaledTime + OutboxPollSeconds;

            // Nothing to send to, and nothing that could receive it.
            if (ZRoutedRpc.instance == null) return;

            string path = Path.Combine(ChatsDir, OutboxName);

            try
            {
                if (!File.Exists(path)) return;

                var sendable = new List<string>();

                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw?.Trim();
                    if (string.IsNullOrEmpty(line)) continue;
                    if (line.StartsWith("#", StringComparison.Ordinal)) continue;   // comments, incl. our own header

                    sendable.Add(line);
                }

                // Nothing to send means DO NOT TOUCH THE FILE. The first version emptied it unconditionally
                // and so ate its own instruction header one second after writing it, leaving whoever opened
                // it a blank file and no clue what to put in it.
                if (sendable.Count == 0) return;

                // Reset BEFORE sending, not after: if a send throws, the line is gone and the server
                // carries on. Leaving it would re-broadcast the same message every second forever, which
                // is a far worse failure than one lost test message. Rewritten to the stub rather than to
                // nothing, so the instructions are always there when you next open it.
                WriteStub(path);

                foreach (string line in sendable) Broadcast(line);
            }
            catch (IOException)
            {
                // Someone is mid-write. Next tick.
            }
            catch (Exception ex)
            {
                Log.LogError($"outbox pump failed (non-fatal). Reason: {ex.Message}");
            }
        }

        // Sent as a routed ChatMessage to Everybody, which is exactly the shape a client's own shout takes
        // once it has been relayed - so it lands in Chat.OnNewChatMessage on every client and behaves like
        // any other line, emoji expansion and all.
        //
        // A line may be prefixed "Name: message" to choose the displayed sender; otherwise it comes from
        // SERVER. PlatformUserID.None because there is no platform account behind it.
        private static void Broadcast(string line)
        {
            string sender = "SERVER";
            string text = line;

            int colon = line.IndexOf(": ", StringComparison.Ordinal);
            if (colon > 0 && colon <= 32)
            {
                sender = line.Substring(0, colon);
                text = line.Substring(colon + 2);
            }

            var user = new UserInfo { Name = sender, UserId = PlatformUserID.None };

            // NOT written to the transcript here. InvokeRoutedRPC with a target of Everybody hands the
            // message to HandleRoutedRPC locally as well as sending it (70944), so the hook already
            // catches it - and an explicit write on top logged every server line twice, which is exactly
            // what the first live test showed.
            // OffMapPoint, not Vector3.zero: a shout's position becomes a Shout pin on every map (Minimap.UpdateShoutPins), and
            // zero pinned the world centre for every server line. Off the map, no client draws a pin (see HiddenShout).
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, ChatMessageRpc,
                HiddenShout.OffMapPoint, (int)Talker.Type.Shout, user, text);

            Log.LogInfo($"outbox -> all: {sender}: {text}");
        }

        private static void WriteStub(string path)
        {
            File.WriteAllText(path,
                "# VikingOS outbox. Any line written below is broadcast to every player as a shout, and" + Environment.NewLine +
                "# this file is then reset to these three lines. Prefix a line with \"Name: \" to choose the" + Environment.NewLine +
                "# displayed sender; without one it goes out as SERVER. Lines starting with # are ignored." + Environment.NewLine,
                Encoding.UTF8);
        }

        // Created eagerly on the machine that would write into it, so "drop a line into Chats\outbox.txt"
        // is an instruction about a folder that exists, exactly as the emotes folder is.
        public static void Init()
        {
            try
            {
                Directory.CreateDirectory(ChatsDir);

                // Rewritten when the file is MISSING OR EMPTY, not just when it is missing. An outbox that
                // has been drained by an older build - or copied to a server from a client profile, which
                // is exactly how the test rig is wired - arrives as a zero-byte file, and leaving it that
                // way hands whoever opens it a blank page with no clue what to put in it.
                string path = Path.Combine(ChatsDir, OutboxName);
                if (!File.Exists(path) || string.IsNullOrWhiteSpace(File.ReadAllText(path))) WriteStub(path);
            }
            catch (Exception ex)
            {
                Log.LogError($"could not create {ChatsDir} (chat transcript disabled). Reason: {ex.Message}");
            }
        }
    }
}
