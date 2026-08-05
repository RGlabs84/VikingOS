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

        // GetStableHashCode is Valheim's own, so these match what ZRoutedRpc keyed the method by.
        private static readonly int ChatMessageHash = ChatMessageRpc.GetStableHashCode();
        private static readonly int ItemShareHash = ItemShareRpcName.GetStableHashCode();

        private const string OutboxName = "outbox.txt";
        private const float OutboxPollSeconds = 1f;

        private static float _nextOutboxPoll;
        private static string _writtenHeaderFor;

        public static string ChatsDir => ModPaths.InConfigDir("Chats");

        private static bool Enabled =>
            Configuration.ConfigManager.chatLog == null || Configuration.ConfigManager.chatLog.Value;

        // ---- the transcript ------------------------------------------------------------------------------

        // The last few message ids seen, so a message caught by both hooks is written once. Small and
        // ring-buffered: ids are monotonic per sender, so anything old enough to fall out can never come
        // back round.
        private const int SeenCapacity = 128;
        private static readonly Queue<long> _seenOrder = new Queue<long>();
        private static readonly HashSet<long> _seen = new HashSet<long>();

        private static bool FirstSighting(long msgId)
        {
            if (!_seen.Add(msgId)) return false;

            _seenOrder.Enqueue(msgId);
            if (_seenOrder.Count > SeenCapacity) _seen.Remove(_seenOrder.Dequeue());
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
            if (data.m_methodHash != ChatMessageHash && data.m_methodHash != ItemShareHash) return;

            try
            {
                if (!FirstSighting(data.m_msgID)) return;

                bool share = data.m_methodHash == ItemShareHash;
                if (TryReadChat(data.m_parameters, out int type, out string name, out string id, out string text))
                {
                    Append(type, name, id, text, share);
                }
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
        private static void Append(int type, string name, string id, string text, bool share)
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

            string channel = Channel(type) + (share ? "+item" : string.Empty);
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
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, ChatMessageRpc,
                Vector3.zero, (int)Talker.Type.Shout, user, text);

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
