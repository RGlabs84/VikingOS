using BepInEx.Logging;

namespace BarrkUI.ChatOverhaul
{
    // The server's one switch.
    //
    // "A config chat on-off switch is all the server config needs, because that is all the server
    // controls" - and that is the whole design here. Everything else VikingOS does is a picture on one
    // player's monitor; the chat is the one part that reaches other people, so the server owns whether it
    // runs at all, and nothing else.
    //
    // LATCHED, NOT POLLED. The value is read once per session and then frozen, so a chat that was on when
    // you joined stays on for as long as you are connected. That is what makes "requires a server
    // restart" true rather than aspirational: half the chat overhaul is installed at Chat.Awake and at IL
    // level when the plugin loads, and a switch that pretended to flip live would leave the installed half
    // running against the uninstalled half. One value, decided once, for the whole session.
    //
    // WHERE IT IS LATCHED. A client latches at Player.SetLocalPlayer - by then ServerSync's handshake has
    // long since delivered the server's value, because config sync happens on peer connect and the player
    // spawns well after. A dedicated server latches at plugin load, from its own cfg, since there is no
    // local player to wait for and its file is the authority anyway.
    //
    // WHAT "OFF" ACTUALLY TURNS OFF: the VikingOS chat window controls (the shout/emoji strip, the picker
    // and autocomplete, the share box, the drag and resize grips), item sharing (a link from another
    // player renders as plain text instead of resolving), emoji and emote expansion, and Always Shout.
    //
    // WHAT IT DOES NOT: the shout-capitalisation fix, which is a transpiler that DELETES vanilla's
    // case-forcing calls when the plugin loads - there is no instruction to put back at runtime - and
    // Chat Text Size, which is a local preference about one player's eyesight and was never the server's
    // to set. Both are display-end only and neither reaches another player, which is exactly the line the
    // rest of this file is drawn on.
    internal static class ChatFeatures
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ChatFeatures");

        private static bool _latched;
        private static bool _enabled = true;

        // Defaults to ON while unlatched, so a client that somehow reaches a chat path before the
        // handshake behaves like the overwhelming majority case rather than mysteriously doing nothing.
        public static bool Enabled => _enabled;

        public static void LatchForSession()
        {
            if (_latched) return;

            _latched = true;
            _enabled = Configuration.ConfigManager.chatEnabled == null
                       || Configuration.ConfigManager.chatEnabled.Value;

            if (_enabled)
            {
                Diagnostics.Trace(() => "chat features enabled for this session.");
                return;
            }

            // Loud, and not gated on Debug Logging: a player whose chat window has no VikingOS controls on
            // it needs to be able to find out why without turning anything on first.
            Log.LogInfo("VikingOS chat is switched OFF for this session by the server ('Enable VikingOS Chat' " +
                        "in the server's wubarrk.VikingOS.cfg). The vanilla chat is left alone. Changing it " +
                        "takes a server restart.");
        }

        public static void ResetSession()
        {
            _latched = false;
            _enabled = true;
        }

        public static string Describe()
        {
            if (!_latched) return "not decided yet (no world joined)";
            return _enabled ? "on" : "off (server switched it off)";
        }
    }
}
