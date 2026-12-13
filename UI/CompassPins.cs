using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.UI
{
    // What the compass has to point AT.
    //
    // EVERY MAP PIN IN THE GAME LIVES IN ONE LIST: Minimap.m_pins. `Minimap.AddPin` is the only public way
    // to make a pin and its last act is `m_pins.Add` (decompile 48581), so a mod that drops a portal
    // marker, a resource node, a quest target or a shop has already put it there. That is why there is no
    // per-mod support list here and why there never needs to be one - TortalPortal's portals, KG
    // Marketplace's NPCs and anything else that leaves a pin arrive by the same door. **If it is on the
    // map, it is on the compass**, and a mod released tomorrow is covered without a line of code.
    //
    // OTHER PLAYERS ARRIVE THE SAME WAY. `Minimap.UpdatePlayerPins` calls `GetOtherPublicPlayers` and feeds
    // each one through `AddPin` as `PinType.Player` (47781), so the red figures are ordinary entries in
    // `m_pins` carrying the map's own player sprite and the player's filtered name - already restricted to
    // those sharing their position, already smoothed towards their last known spot at 200 units/sec.
    // Reading the LIST rather than the peer list is deliberate: it means the compass and the map can never
    // disagree about where somebody is, and it costs nothing to keep them agreeing.
    //
    // The list is PRIVATE, so this is reflection - re-read every refresh rather than cached, because a
    // cached List reference would outlive the Minimap it came from when a world is left and rejoined.
    internal static class CompassPins
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.CompassPins");

        // One thing to point at. The bearing is ABSOLUTE - degrees clockwise from north - and the view's
        // heading is subtracted at draw time rather than baked in here, so a mark slides smoothly under the
        // centre line at the frame rate while the list itself is only rebuilt ten times a second.
        internal struct Mark
        {
            public float Bearing;
            public float Distance;     // flat, on the XZ plane, the same distance the map shows
            public Sprite Icon;        // may be null - PinType.None has no sprite
            public string Label;
            public Color Tint;         // vanilla's own colour for this pin, dimmed if it is ticked off
            public bool Player;
        }

        private static readonly List<Mark> _marks = new List<Mark>();
        private static readonly List<Mark> _scratch = new List<Mark>();

        // Nearest first, so the limit below keeps what is close and the drawing order can be reversed.
        private static readonly Comparison<Mark> ByDistance = (a, b) => a.Distance.CompareTo(b.Distance);

        // Read out for drawing. Far to near, so the nearest mark is drawn last and therefore on top.
        public static IList<Mark> Marks => _marks;

        private const float RefreshInterval = 0.1f;
        private static float _nextRefresh;

        private static FieldInfo _pinsField;
        private static FieldInfo _visibleField;
        private static FieldInfo _sharedFadeField;
        private static bool _resolved;
        private static bool _broken;

        // A ticked-off pin is somewhere you have already been. Still a landmark, so still shown - just not
        // as brightly as the one you are actually heading for.
        private const float CheckedFade = 0.45f;

        // A pin at your feet has no meaningful bearing - it whips round the tape as you take a step.
        private const float MinDistance = 0.5f;

        public static void Refresh(Vector3 origin)
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + RefreshInterval;

            _marks.Clear();
            if (_broken) return;

            bool wantPins = Configuration.ConfigManager.hudCompassPins != null && Configuration.ConfigManager.hudCompassPins.Value;
            bool wantPlayers = Configuration.ConfigManager.hudCompassPlayers != null && Configuration.ConfigManager.hudCompassPlayers.Value;
            if (!wantPins && !wantPlayers) return;

            Minimap mm = Minimap.instance;
            if (mm == null) return;

            Resolve();
            if (_broken) return;

            var pins = _pinsField.GetValue(mm) as List<Minimap.PinData>;
            if (pins == null) return;

            var visible = _visibleField != null ? _visibleField.GetValue(mm) as bool[] : null;

            // Somebody else's markers, arriving with your shared map data. Vanilla only paints these while
            // the shared overlay is up - and paints them grey rather than white while it is (47891, 47898).
            // Mirrored exactly, including the grey: a pin that is not yours should not read like one that is.
            float sharedFade = _sharedFadeField != null ? (float)_sharedFadeField.GetValue(mm) : 0f;
            var sharedTint = new Color(0.7f, 0.7f, 0.7f, 0.8f * sharedFade);

            float range = Configuration.ConfigManager.hudCompassPinRange != null
                ? Configuration.ConfigManager.hudCompassPinRange.Value : 0f;

            _scratch.Clear();

            for (int i = 0; i < pins.Count; i++)
            {
                Minimap.PinData p = pins[i];
                if (p == null || p.m_shouldDelete) continue;

                // A hidden shout (and the server's outbox lines) sits far off the map on purpose (ChatOverhaul.HiddenShout): the
                // map does not draw it, so the compass must not point at it either.
                if (ChatOverhaul.HiddenShout.IsOffMap(p.m_pos)) continue;

                bool isPlayer = p.m_type == Minimap.PinType.Player;
                if (isPlayer ? !wantPlayers : !wantPins) continue;

                // The map's own filter buttons win. Turning a pin type off on the map and finding it still
                // on the compass would make the two read as different maps, which is the one thing this
                // widget must never do. Bounds-checked because a mod can set m_type directly, past the end
                // of the array AddPin would have clamped it into.
                int t = (int)p.m_type;
                if (visible != null && t >= 0 && t < visible.Length && !visible[t]) continue;

                bool shared = p.m_ownerID != 0L;
                if (shared && sharedFade <= 0f) continue;

                float dx = p.m_pos.x - origin.x;
                float dz = p.m_pos.z - origin.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);

                if (dist < MinDistance) continue;
                if (range > 0f && dist > range) continue;

                float bearing = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                if (bearing < 0f) bearing += 360f;

                Color tint = shared ? sharedTint : Color.white;
                if (p.m_checked) tint.a *= CheckedFade;

                _scratch.Add(new Mark
                {
                    Bearing = bearing,
                    Distance = dist,
                    Icon = p.m_icon,
                    Label = LabelFor(p),
                    Tint = tint,
                    Player = isPlayer
                });
            }

            _scratch.Sort(ByDistance);

            // The limit is applied by DISTANCE RANK across every eligible pin, not across the ones that
            // happen to be in front of you. Culling by what is on screen would mean the tape's contents
            // changed as you turned - a mark appearing because you looked away from a nearer one - and a
            // compass whose readings depend on which way you are already facing is worse than none.
            int limit = Configuration.ConfigManager.hudCompassPinLimit != null
                ? Configuration.ConfigManager.hudCompassPinLimit.Value : 24;
            int take = Mathf.Min(limit, _scratch.Count);

            for (int i = take - 1; i >= 0; i--) _marks.Add(_scratch[i]);
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;

            _pinsField = AccessTools.Field(typeof(Minimap), "m_pins");
            _visibleField = AccessTools.Field(typeof(Minimap), "m_visibleIconTypes");
            _sharedFadeField = AccessTools.Field(typeof(Minimap), "m_sharedMapDataFade");

            if (_pinsField == null)
            {
                // Loud once, then the compass carries on as a compass. A game update that renames this
                // costs the player their pins, not their heading.
                _broken = true;
                Log.LogWarning("FEATURE-HEALTH: Minimap.m_pins was not found, so map pins and players cannot be " +
                               "read. The compass still works; the pin marks are off for this session.");
                return;
            }

            if (_visibleField == null)
                Log.LogWarning("Minimap.m_visibleIconTypes was not found - the map's pin-type filters will not " +
                               "be mirrored on the compass, so a type hidden on the map still shows here.");

            // Only trusted if it is still the float the condition it feeds expects. A wrong-typed cast here
            // would throw once per refresh inside the HUD's draw, which hides every widget on the frame.
            if (_sharedFadeField != null && _sharedFadeField.FieldType != typeof(float)) _sharedFadeField = null;
        }

        private static string LabelFor(Minimap.PinData p)
        {
            // A pin's own name is data and shows as written. One given as a token ("$...") is what the map itself puts through
            // Localization.Localize when it draws the name, so the compass does the same and the two read alike.
            if (!string.IsNullOrEmpty(p.m_name))
                return p.m_name[0] == '$' && Localization.instance != null ? Localization.instance.Localize(p.m_name) : p.m_name;

            // An unnamed pin still deserves to say what it is. Vanilla names none of these; a mod's pins
            // almost always carry a name of their own and never reach this switch. These words are ours, so they are the player's
            // language (the list is rebuilt ten times a second, so a language change shows at once); a pin's own name above is data.
            switch (p.m_type)
            {
                case Minimap.PinType.Death: return VosText.L("vos_hud_pin_death");
                case Minimap.PinType.Bed: return VosText.L("vos_hud_pin_home");
                case Minimap.PinType.Boss: return VosText.L("vos_hud_pin_boss");
                case Minimap.PinType.Shout: return VosText.L("vos_hud_pin_shout");
                case Minimap.PinType.Ping: return VosText.L("vos_hud_pin_ping");
                case Minimap.PinType.RandomEvent: return VosText.L("vos_hud_pin_event");
                case Minimap.PinType.Player: return VosText.L("vos_hud_pin_player");
                default: return VosText.L("vos_hud_pin_pin");
            }
        }

        public static string DistanceText(float metres)
        {
            // The number is data; the unit sits where the language puts it ("$1m", "$1 м").
            if (metres < 1000f) return VosText.L("vos_hud_dist_m", Mathf.RoundToInt(metres).ToString());
            return VosText.L("vos_hud_dist_km", (metres / 1000f).ToString("0.0"));
        }
    }
}
