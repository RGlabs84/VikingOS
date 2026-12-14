// VOSAutoTest, the 0.13.0 chat phases (single-player world): Y the hidden shout, O the personal chat colours (below PhaseY).
//
// Y proves, on the client: the setting and the server's rule exist with their defaults; with "Hide My Position When Shouting" on, a real
// shout (Chat.SendText) leaves with the off-map point and puts no floating text and no Shout pin on the map; the vanilla map refuses to
// draw a pin at that point at any zoom (Minimap.IsPointVisible, which every client runs, VikingOS or not); a shout from someone else at
// that point draws nothing either; with the server's "Allow Hidden Shouts" off the same shout carries the real position again; the
// server's outbox line no longer pins the world centre. The server's own check (it puts the real position back) needs a second party:
// that is phase N of the two-party rig (Multiplayer.cs).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BarrkUI.ChatOverhaul;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Cfg = BarrkUI.Configuration.ConfigManager;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        static List<Chat.WorldTextInstance> ShoutTexts()
        {
            var list = new List<Chat.WorldTextInstance>();
            Chat.instance.GetShoutWorldTexts(list);
            return list;
        }

        static List<Minimap.PinData> ShoutPins() =>
            Traverse.Create(Minimap.instance).Field("m_shoutPins").GetValue<List<Minimap.PinData>>() ?? new List<Minimap.PinData>();

        static bool MapDraws(Vector3 p, bool large)
        {
            RawImage img = large ? Minimap.instance.m_mapImageLarge : Minimap.instance.m_mapImageSmall;
            return Traverse.Create(Minimap.instance).Method("IsPointVisible", new[] { typeof(Vector3), typeof(RawImage) }).GetValue<bool>(p, img);
        }

        static void ClearWorldTexts()
        {
            foreach (Chat.WorldTextInstance w in Chat.instance.m_worldTexts.ToList())
            {
                if (w.m_gui != null) Object.Destroy(w.m_gui);
                Chat.instance.m_worldTexts.Remove(w);
            }
        }

        IEnumerator PhaseY()
        {
            Player p = Player.m_localPlayer;
            if (Chat.instance == null || Minimap.instance == null) { Result("FAIL", "chat and map present", "Chat or Minimap missing"); yield break; }

            Check(Cfg.hideShoutPosition != null && Cfg.hideShoutPosition.Value == false, "the player's switch exists and is off by default",
                $"Hide My Position When Shouting = {Cfg.hideShoutPosition?.Value}");
            Check(Cfg.allowHiddenShouts != null && Cfg.allowHiddenShouts.Value, "the server's rule exists and allows hiding by default",
                $"Allow Hidden Shouts = {Cfg.allowHiddenShouts?.Value}");

            // The vanilla map's own test (Minimap.cs:1772-1780), the one every client runs: no pin outside the map image.
            Check(!MapDraws(HiddenShout.OffMapPoint, true) && !MapDraws(HiddenShout.OffMapPoint, false),
                "the map draws no pin at the off-map point (large and small map)", $"point {HiddenShout.OffMapPoint}");
            Check(MapDraws(p.transform.position, false), "control: the map draws a pin where the player stands", $"player at {p.transform.position}");

            // 1. Hidden: a real shout from the chat path.
            ClearWorldTexts();
            Cfg.hideShoutPosition.Value = true;
            int sentBefore = HiddenShout.SenderHidden;
            Try(() => Chat.instance.SendText(Talker.Type.Shout, "vos hidden shout one"), "shouting with the position hidden");
            yield return Sec(1.5f);
            Check(HiddenShout.SenderHidden > sentBefore, "the shout leaves with the off-map point", $"packets rewritten {HiddenShout.SenderHidden - sentBefore}");
            Check(ShoutTexts().Count == 0, "no floating text marks the shouter", $"shout texts {ShoutTexts().Count}");
            Check(ShoutPins().Count == 0, "no Shout pin on the map", $"shout pins {ShoutPins().Count}");
            Check(Chat.instance.m_chatBuffer.Any(l => l.IndexOf("HIDDEN SHOUT ONE", System.StringComparison.OrdinalIgnoreCase) >= 0),
                "the shout is still in the chat log", $"last line: {Chat.instance.m_chatBuffer.LastOrDefault()}");

            // 2. Someone else's hidden shout arriving (a player without VikingOS who hid nothing would arrive with a real point; this is the
            //    off-map one): the receiver draws nothing for it.
            long me = ZNet.instance.LocalPlayerCharacterID.UserID;
            Try(() => Chat.instance.OnNewChatMessage(null, me, HiddenShout.OffMapPoint, Talker.Type.Shout, UserInfo.GetLocalUser(), "vos hidden arrival"), "an off-map shout arriving");
            yield return Sec(1.5f);
            Check(ShoutTexts().Count == 0 && ShoutPins().Count == 0, "an arriving off-map shout draws no text and no pin", $"texts {ShoutTexts().Count}, pins {ShoutPins().Count}");

            // 3. The server says no: the player's wish stands, the shout carries the real position.
            Cfg.allowHiddenShouts.Value = false;
            sentBefore = HiddenShout.SenderHidden;
            Check(!HiddenShout.Active, "with Allow Hidden Shouts off, hiding is not active", $"wanted {HiddenShout.Wanted}, allowed {HiddenShout.AllowedByServer}");
            Try(() => Chat.instance.SendText(Talker.Type.Shout, "vos refused hide"), "shouting while the server forbids hiding");
            yield return Sec(1.5f);
            List<Chat.WorldTextInstance> texts = ShoutTexts();
            Check(HiddenShout.SenderHidden == sentBefore && texts.Count == 1 && Vector3.Distance(texts[0].m_position, p.GetHeadPoint()) < 3f,
                "the refused shout carries the real position", texts.Count == 1 ? $"at {texts[0].m_position}, head {p.GetHeadPoint()}" : $"shout texts {texts.Count}");
            Check(ShoutPins().Count == 1, "and pins the map as before", $"shout pins {ShoutPins().Count}");
            Cfg.allowHiddenShouts.Value = true;

            // 4. Off again (the player's switch): the ordinary shout, ordinary pin.
            ClearWorldTexts();
            Cfg.hideShoutPosition.Value = false;
            sentBefore = HiddenShout.SenderHidden;
            Try(() => Chat.instance.SendText(Talker.Type.Shout, "vos plain shout"), "an ordinary shout");
            yield return Sec(1.5f);
            texts = ShoutTexts();
            Check(HiddenShout.SenderHidden == sentBefore && texts.Count == 1 && !HiddenShout.IsOffMap(texts[0].m_position),
                "with the switch off, a shout is ordinary", texts.Count == 1 ? $"at {texts[0].m_position}" : $"shout texts {texts.Count}");

            // 5. The server's outbox line (ChatRelay.Broadcast) used to pin the world centre (Vector3.zero).
            ClearWorldTexts();
            Try(() => Traverse.Create(typeof(ChatRelay)).Method("Broadcast", new[] { typeof(string) }).GetValue("SERVER: vos outbox line"), "an outbox line");
            yield return Sec(1.5f);
            Check(ShoutTexts().Count == 0 && ShoutPins().Count == 0, "an outbox line pins nothing (it used to pin the world centre)",
                $"texts {ShoutTexts().Count}, pins {ShoutPins().Count}");

            // 6. A picture of the chat bar with the new button, for the owner's eyes (no check is claimed from it).
            ClearWorldTexts();
            yield return Shot("Y1-chat-hide-button");

            // 7. The README's picture (0.13.0's NEW IN): the strip with "Pin Hidden" lit beside Shout. The strip is drawn where the chat box
            // is, so the box is held up with the inventory open, as phase U does for its pickers; then everything is put back.
            bool hideWas = Cfg.hideShoutPosition.Value;
            Cfg.hideShoutPosition.Value = true;
            Gui.Show(null);
            float y0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - y0 < 2f) { if (Chat.instance != null) Chat.instance.m_hideTimer = 0f; yield return null; }
            bool strip = ChatOverhaulWindow.TryGetStripRect(out Rect stripRect, out bool _);
            Result("INFO", "Y0 the README's picture: the chat strip with the hidden shout on", strip ? $"strip at {stripRect}" : "no strip drawn");
            yield return Shot("Y0-hide-pin-on");
            Cfg.hideShoutPosition.Value = hideWas;
            Gui.Hide();
            yield return Sec(1f);
        }

        static string LastLine() => Chat.instance.m_chatBuffer.Count > 0 ? Chat.instance.m_chatBuffer[Chat.instance.m_chatBuffer.Count - 1] : "";

        // O: each player's own chat colours. A colour with alpha 0 (the default) leaves a channel alone; a picked one shows in the chat log
        // (Terminal.AddString) and above the speaker (Chat.AddInworldText). Real sends for Say, Shout and Whisper (Chat.SendText); Guild and
        // Group through the same recolour path their mods' receive calls take, plus whether those mods were found and hooked.
        IEnumerator PhaseO()
        {
            if (Chat.instance == null) { Result("FAIL", "chat present", "Chat missing"); yield break; }
            var entries = new[] { Cfg.chatColourSay, Cfg.chatColourShout, Cfg.chatColourWhisper, Cfg.chatColourGuild, Cfg.chatColourGroup };
            Check(entries.All(e => e != null && !ChatColours.IsSet(e)), "five colour settings, all unset by default (nobody's chat changes)",
                string.Join(", ", entries.Select(e => e == null ? "missing" : e.Definition.Key + " a=" + e.Value.a.ToString("0.##", IC))));

            Cfg.hideShoutPosition.Value = false;
            var picks = new (Talker.Type type, BepInEx.Configuration.ConfigEntry<Color> entry, Color colour, string word)[]
            {
                (Talker.Type.Normal, Cfg.chatColourSay, new Color(0.2f, 0.9f, 0.3f, 1f), "vos colour say"),
                (Talker.Type.Shout, Cfg.chatColourShout, new Color(1f, 0.4f, 0.1f, 1f), "vos colour shout"),
                (Talker.Type.Whisper, Cfg.chatColourWhisper, new Color(0.3f, 0.6f, 1f, 1f), "vos colour whisper"),
            };

            // Unset first: the line keeps vanilla's colour only (no extra tag).
            Try(() => Chat.instance.SendText(Talker.Type.Normal, "vos colour unset"), "saying a line with no colour picked");
            yield return Sec(1f);
            Check(LastLine().IndexOf("vos colour unset", System.StringComparison.OrdinalIgnoreCase) >= 0 && LastLine().Split(new[] { "<color=" }, System.StringSplitOptions.None).Length == 3,
                "with no colour picked a said line is exactly vanilla's (name tag + message tag)", LastLine());

            foreach (var pick in picks)
            {
                ClearWorldTexts();
                pick.entry.Value = pick.colour;
                string hex = ChatColours.Hex(pick.colour);
                Try(() => Chat.instance.SendText(pick.type, pick.word), "sending a " + pick.type + " line");
                yield return Sec(1.5f);
                string line = LastLine();
                Check(line.IndexOf("<color=" + hex + ">", System.StringComparison.OrdinalIgnoreCase) >= 0 && line.IndexOf(pick.word, System.StringComparison.OrdinalIgnoreCase) >= 0,
                    $"a {pick.type} line shows in the picked colour in the chat log", $"{line} (want {hex})");
                Chat.WorldTextInstance w = Chat.instance.m_worldTexts.FirstOrDefault(x => x.m_type == pick.type);
                if (pick.type == Talker.Type.Whisper && w == null)
                    Result("INFO", "a Whisper floating text", "none drawn for a whisper in this run (vanilla draws close-range whispers only near the speaker)");
                else
                    Check(w != null && w.m_textMeshField != null && Close(w.m_textMeshField.color, pick.colour),
                        $"a {pick.type} floating text is drawn in the picked colour", w == null ? "no floating text" : $"{w.m_textMeshField.color} (want {pick.colour})");
            }

            Check(ChatColours.WhisperHex("#E39BFF") == ChatColours.Hex(Cfg.chatColourWhisper.Value), "VikingOS's /w lines use the Whisper colour",
                $"{ChatColours.WhisperHex("#E39BFF")}");

            // Guild and Group: the recolour path their receive calls take, with each mod's own line shape.
            foreach (var (ch, entry, colour) in new[] { (ChatColours.Channel.Guild, Cfg.chatColourGuild, new Color(1f, 0.85f, 0.2f, 1f)),
                                                         (ChatColours.Channel.Group, Cfg.chatColourGroup, new Color(0.6f, 1f, 0.6f, 1f)) })
            {
                entry.Value = colour;
                Try(() => ChatColours.SimulateModLine(ch, "<color=orange>Ann</color>: <color=#00FF00FF>vos " + ch + " line</color>"), "a " + ch + " line");
                string line = LastLine();
                Check(line.Contains("<color=" + ChatColours.Hex(colour) + ">vos " + ch + " line") && line.StartsWith("<color=orange>Ann</color>: "),
                    $"a {ch} line is recoloured and its name kept", line);
                Try(() => Chat.instance.AddString("<color=orange>Ann</color>: <color=#00FF00FF>vos plain line</color>"), "a line outside any mod call");
                Check(LastLine().Contains("<color=#00FF00FF>vos plain line"), $"a line outside a {ch} call is left alone", LastLine());
            }

            bool guilds = HarmonyLib.AccessTools.TypeByName("Guilds.GuildChat") != null, groups = HarmonyLib.AccessTools.TypeByName("Groups.RPC") != null;
            if (guilds) Check(ChatColours.GuildHooked, "the Guilds mod's chat receive call is hooked", "Guilds.GuildChat.onChatMessageReceived");
            else Result("INFO", "the Guilds hook", "NOT ASSESSED here: the Guilds mod is not in this run's pack");
            if (groups) Check(ChatColours.GroupHooked, "the Groups mod's chat receive call is hooked", "Groups.RPC.onChatMessageReceived");
            else Result("INFO", "the Groups hook", "NOT ASSESSED here: the Groups mod is not in this run's pack");

            yield return Shot("O1-chat-colours");
            foreach (var e in entries) e.Value = new Color(e.Value.r, e.Value.g, e.Value.b, 0f);
            ClearWorldTexts();
        }

        static bool PinMarkerShown(Minimap.PinData pin) => pin != null && pin.m_uiElement != null && pin.m_uiElement.gameObject.activeInHierarchy;

        // Y2 (added 2026-12-13 for the lead): the hidden shout from the RECEIVER's side, as far as one client can show it, and the two
        // other carriers of a shout (an item share, a GIF share).
        //  - Receiver with VikingOS: a shout arriving at the off-map point (the routed ChatMessage path) is in the chat log, makes no
        //    floating text, no Shout pin and no compass mark.
        //  - Receiver WITHOUT VikingOS (the vanilla path): VikingOS's receiver patch is a prefix on Chat.AddInworldText, so a vanilla client
        //    WOULD make the floating text. This builds that floating text by hand, exactly as vanilla's AddInworldText would (a Shout world
        //    text at the received position), then runs vanilla's own Minimap.UpdateShoutPins and UpdatePins: the Shout pin data is
        //    made, and its marker must not be shown, because IsPointVisible refuses the point. Control: the same at the player's own
        //    position DOES show a marker, so the check cannot pass by doing nothing.
        //  - Not shown here, by name: a second real player's map (no second client).
        IEnumerator PhaseY2()
        {
            Player p = Player.m_localPlayer;
            if (Chat.instance == null || Minimap.instance == null) { Result("FAIL", "chat and map present", "Chat or Minimap missing"); yield break; }
            var mm = Traverse.Create(Minimap.instance);

            // 1. Receiver with VikingOS: an off-map shout arriving from the server.
            ClearWorldTexts();
            // Through the real receive path (routed "ChatMessage" -> Chat.RPC_ChatMessage -> OnNewChatMessage), from a real user: the outbox's
            // own lines have no player behind them and vanilla's Terminal.AddString drops them from the log (Terminal.cs:3064-3067).
            Try(() => ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, "ChatMessage", HiddenShout.OffMapPoint, (int)Talker.Type.Shout,
                UserInfo.GetLocalUser(), "vos receiver check"), "a shout arriving at the off-map point");
            yield return Sec(1.5f);
            BarrkUI.UI.CompassPins.Refresh(p.transform.position);
            yield return Sec(0.3f);
            BarrkUI.UI.CompassPins.Refresh(p.transform.position);
            Check(Chat.instance.m_chatBuffer.Any(l => l.IndexOf("receiver check", System.StringComparison.OrdinalIgnoreCase) >= 0), "receiver with VikingOS: the off-map shout is in the chat log", LastLine());
            Check(ShoutTexts().Count == 0, "receiver with VikingOS: no floating text for it", $"shout texts {ShoutTexts().Count}");
            Check(ShoutPins().Count == 0, "receiver with VikingOS: no Shout pin in the map's list", $"shout pins {ShoutPins().Count}");
            string shoutLabel = BarrkUI.VosText.L("vos_hud_pin_shout");
            Check(!BarrkUI.UI.CompassPins.Marks.Any(m => m.Label == shoutLabel), "receiver with VikingOS: no Shout mark on the compass",
                $"compass marks {BarrkUI.UI.CompassPins.Marks.Count}, Shout marks {BarrkUI.UI.CompassPins.Marks.Count(m => m.Label == shoutLabel)}");

            // 2. The vanilla receiver's path, built by hand (see the header), then vanilla's own pin code.
            foreach (var (where, pos, wantShown) in new[] { ("at the off-map point (vanilla receiver)", HiddenShout.OffMapPoint, false),
                                                             ("control: at the player's own position", p.GetHeadPoint(), true) })
            {
                ClearWorldTexts();
                Try(() =>
                {
                    var w = new Chat.WorldTextInstance
                    {
                        m_talkerID = 424242, m_type = Talker.Type.Shout, m_position = pos, m_userInfo = UserInfo.GetLocalUser(), m_text = "VOS VANILLA PATH", m_timer = 0f,
                        m_gui = Object.Instantiate(Chat.instance.m_worldTextBase, Chat.instance.transform)
                    };
                    w.m_gui.SetActive(true);
                    w.m_textMeshField = w.m_gui.transform.Find("Text").GetComponent<TMPro.TextMeshProUGUI>();
                    Chat.instance.m_worldTexts.Add(w);
                }, "building a vanilla Shout floating text " + where);
                yield return Sec(1f);
                Try(() => { mm.Method("UpdateShoutPins").GetValue(); mm.Method("UpdatePins").GetValue(); }, "vanilla's UpdateShoutPins and UpdatePins");
                yield return null;
                List<Minimap.PinData> pins = ShoutPins();
                bool shown = pins.Any(PinMarkerShown);
                Check(pins.Count == 1 && shown == wantShown, $"vanilla map code, a Shout pin {where}: marker {(wantShown ? "shown" : "not shown")}",
                    $"shout pins {pins.Count}, marker shown {shown}, IsPointVisible(small) {MapDraws(pos, false)}");
            }
            ClearWorldTexts();
            yield return Sec(0.5f);
            Try(() => { mm.Method("UpdateShoutPins").GetValue(); mm.Method("UpdatePins").GetValue(); }, "clearing the test pins");

            // 3. The other two carriers of a shout: an item share and a GIF share sent as Shout leave with the off-map point.
            Cfg.hideShoutPosition.Value = true;
            bool showGifs = Cfg.gifShowShared.Value, autoGifs = Cfg.gifAutoShow.Value;
            Cfg.gifShowShared.Value = false; Cfg.gifAutoShow.Value = false;   // nothing is fetched from KLIPY by this check

            ItemDrop.ItemData item = Make("Wood", 1);
            int before = HiddenShout.SenderHidden;
            bool sent = false;
            Try(() => sent = ItemShareRpc.Send(item, Talker.Type.Shout), "sharing an item as a shout");
            yield return Sec(1f);
            Check(sent && HiddenShout.SenderHidden > before, "an item share sent as a shout leaves with the off-map point", $"sent {sent}, packets rewritten {HiddenShout.SenderHidden - before}");

            before = HiddenShout.SenderHidden;
            sent = false; string refusal = null;
            var gif = new GifResult { Slug = "vos-test", Title = "vos test", ShareUrl = "https://static.klipy.com/vos-autotest/test.gif", ShareWidth = 100, ShareHeight = 100 };
            Try(() => sent = GifShareRpc.Send(gif, Talker.Type.Shout, out refusal), "sharing a GIF as a shout");
            yield return Sec(1f);
            Check(sent && HiddenShout.SenderHidden > before, "a GIF share sent as a shout leaves with the off-map point", $"sent {sent} {refusal}, packets rewritten {HiddenShout.SenderHidden - before}");
            Check(ShoutTexts().Count == 0 && ShoutPins().Count == 0, "and neither share draws a floating text or a pin", $"texts {ShoutTexts().Count}, pins {ShoutPins().Count}");

            Cfg.gifShowShared.Value = showGifs; Cfg.gifAutoShow.Value = autoGifs;
            Cfg.hideShoutPosition.Value = false;
            ClearWorldTexts();
            Result("INFO", "not shown by one client", "a second real player's map: NOT ASSESSED (no second client); the vanilla path above is the game's own pin code on this client");
        }

        static bool Close(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f && Mathf.Abs(a.a - b.a) < 0.02f;
    }
}
