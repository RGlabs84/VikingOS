using System.Collections.Generic;

namespace BarrkUI
{
    internal static partial class VosEnglish
    {
        // The HUD widgets (UI/HudWidgets.cs: the clock, the weight meter, the compass, the pinned-quest stand-in), the compass's own pin
        // words (UI/CompassPins.cs) and the one pin VikingOS names itself (Skin/MoongatePins.cs).
        // Not here, because they are data: the times, the numbers, the degrees, "EST" (a time zone's own abbreviation), the "-" shown
        // before a world has a clock, the "+" and "-" of the minimap's zoom buttons, and the name of any pin that has its own.
        internal static readonly Dictionary<string, string> Hud = new Dictionary<string, string>
        {
            // the clock: three rows, each a word and a time
            { "vos_hud_clock_local", "Local" },
            { "vos_hud_clock_server", "Server" },
            { "vos_hud_clock_game", "Game" },
            { "vos_hud_day", "Day $1 · $2" },

            // the carry-weight meter
            { "vos_hud_weight", "Weight" },

            // the compass: the eight points. The letters are the language's own.
            { "vos_hud_compass_n", "N" },
            { "vos_hud_compass_ne", "NE" },
            { "vos_hud_compass_e", "E" },
            { "vos_hud_compass_se", "SE" },
            { "vos_hud_compass_s", "S" },
            { "vos_hud_compass_sw", "SW" },
            { "vos_hud_compass_w", "W" },
            { "vos_hud_compass_nw", "NW" },

            // what the compass calls a pin that has no name of its own, and how it writes a distance
            { "vos_hud_pin_death", "Death" },
            { "vos_hud_pin_home", "Home" },
            { "vos_hud_pin_boss", "Boss" },
            { "vos_hud_pin_shout", "Shout" },
            { "vos_hud_pin_ping", "Ping" },
            { "vos_hud_pin_event", "Event" },
            { "vos_hud_pin_player", "Player" },
            { "vos_hud_pin_pin", "Pin" },
            { "vos_hud_dist_m", "$1m" },
            { "vos_hud_dist_km", "$1km" },

            // the map pin VikingOS puts on a moongate that has no name in its world's sites file
            { "vos_hud_pin_moongate", "Moongate" },

            // the pinned-quest display (the quests themselves are the server's words and are shown as sent)
            { "vos_hud_preview_title", "Pinned quests" },
            { "vos_hud_preview_objective", "Tick a quest in the journal" },
            { "vos_hud_more", "+$1 more" },
            { "vos_hud_more_pinned", "+$1 more pinned" },
        };
    }
}
