// VOSAutoTest, the 0.13.0 chat phases (single-player world): Y the hidden shout.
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
        }
    }
}
