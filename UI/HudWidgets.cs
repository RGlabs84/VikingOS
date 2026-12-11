using System;
using System.Collections.Generic;
using BarrkUI.Quests;
using BepInEx.Configuration;
using BepInEx.Logging;
using SharedUI;
using UnityEngine;

namespace BarrkUI.UI
{
    // The VikingOS HUD widgets: a clock (your local time, server time, in-game day and time) and a live
    // carry-weight meter - the "45/300" readout without opening the inventory. Both requested by name in
    // SP test #2.
    //
    // IMGUI like every other VikingOS window, and positioned in SCREEN FRACTIONS rather than pixels -
    // these are our own widgets, not vanilla elements, so they cannot ride layout.json, but storing
    // "0.5 of the screen width" keeps them planted through a resolution change, which is the mod's whole
    // creed about positions. Drag them anywhere while the cursor is free (inventory open, chat focused,
    // or edit mode - any time the game shows a pointer), and drag the corner grip to resize.
    //
    // THE BOXES ARE MEASURED, NOT GUESSED. The first version sized them with GiltFrameTheme.S(), which
    // scales by UITextScale only - and the tester runs UIFontSizeDelta = 6, a FLAT six points added after
    // that scale. So the text grew and the box did not, and the in-game row ("Day 21 - 14:35" at 20pt in a
    // 108px column) was cut off exactly as reported. Everything here is laid out from CalcSize on the
    // styles actually being drawn with, so no combination of scale and delta can clip a row again.
    //
    // Both hide with the HUD (Ctrl+F3): a screenshot the player deliberately cleaned of interface should
    // not keep our clock in the corner.
    //
    // NONE OF THEM DRAWS A PANEL. The compass shed its box first (0.9.7 - "all we need is the actual
    // compass piece") and the other two followed at 0.9.8 ("apply the compass ui across the board"): the
    // text carries a drop shadow instead of a background, the weight bar's inset well is the only chrome,
    // and the widgets read as instruments lying on the screen rather than three more windows. See
    // DrawShell for what an unboxed widget still keeps.
    internal static class HudWidgets
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.HudWidgets");

        // Public so LayoutDefaults can name the same three widgets when it arranges them - it needs their
        // measured boxes, and a measurement filed under a number nobody else can spell is no use.
        // Where the clock and the compass were last drawn, in GUI pixels (y down): for a test driver, which reads where they stand.
        internal static Rect LastClockRect, LastCompassRect;

        public const int ClockId = 1;
        public const int WeightId = 2;
        public const int CompassId = 3;

        // The pinned-quest display: a fourth widget, drawn from the same machinery (anchor, drag, grip, snapping) but with its content
        // supplied by the quest windows. It is not part of LayoutDefaults' first-run arrangement, which places the other three.
        public const int QuestTrackerId = 4;

        public const float MinScale = 0.5f;
        public const float MaxScale = 3f;

        // Which widget a drag or a resize currently owns: 0 = none, else the id above.
        private static int _dragging;
        private static int _resizing;

        private static Vector2 _dragOffset;   // grab point relative to the widget's top-left

        // The live top-left of whichever widget is mid-drag, in pixels, and the live scale of whichever is
        // mid-resize. The CONFIG is only written on release: ConfigEntry.Value's setter saves the whole
        // .cfg to disk every time, and a per-frame write during a drag is the exact bug this workspace
        // found shipped in Fatty on 2026-08-04.
        private static Vector2 _dragPos;
        private static float _liveScale = 1f;
        private static float _resizeStartScale;
        private static float _resizeStartX;
        private static float _resizeNaturalWidth;

        // Eastern time resolved once - the server the tester plays on runs EST, hence the fixed zone. The
        // Windows id first, the IANA id for any Mono/platform that indexes zones that way instead.
        private static TimeZoneInfo _eastern;
        private static bool _easternLookedUp;

        public static void Draw()
        {
            try
            {
                // Cleared here rather than on a frame counter: OnGUI runs several times per frame (Layout
                // and Repaint are separate events) and each pass republishes, so a frame-stamped clear
                // would let the second pass stack a duplicate of everything the first one registered.
                // Before every early return below, so a hidden HUD publishes nothing rather than stale
                // rects from the last frame it was visible on.
                Layout.LayoutSnap.BeginWidgetRects();

                if (!SessionState.PlayerReady) return;
                if (Hud.instance == null || Hud.IsUserHidden()) return;

                bool clockOn = Configuration.ConfigManager.hudClock != null && Configuration.ConfigManager.hudClock.Value;
                bool weightOn = Configuration.ConfigManager.hudWeight != null && Configuration.ConfigManager.hudWeight.Value;
                bool compassOn = Configuration.ConfigManager.hudCompass != null && Configuration.ConfigManager.hudCompass.Value;
                bool questsOn = Configuration.ConfigManager.hudQuestTracker != null && Configuration.ConfigManager.hudQuestTracker.Value;
                if (!clockOn && !weightOn && !compassOn && !questsOn) return;

                Configuration.ConfigManager.ApplyTheme();

                if (clockOn) DrawClock();
                if (weightOn) DrawWeight();
                if (compassOn) DrawCompass();
                if (questsOn) DrawQuestTracker();

                // AFTER the three draws, because it arranges them from the boxes they just measured
                // themselves into - a size that is not knowable until the styles they draw with exist. It
                // answers itself in one comparison on every frame but the first. See LayoutDefaults.
                Layout.LayoutDefaults.ApplyIfDue();
                Layout.LayoutDefaults.ApplyCornerIfDue();

                // Drawn here as well as by the layout editor, because a widget can be dragged with nothing
                // but the inventory open - the editor is not running then and its overlay would never show
                // the guide the widget just landed on. Both paths read the same one line of state, so with
                // edit mode up the ruler is simply drawn twice in the same place.
                if (_dragging != 0) Layout.LayoutSnap.DrawGuides();
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Draw)} failed (non-fatal, HUD widgets hidden this frame). Reason: {ex}");
            }
        }

        // ---- the clock -------------------------------------------------------------------------------

        // The three words are the player's language and are asked for on every draw (DrawClock fills ClockLabels): a language change
        // shows on the next frame. The times beside them are data.
        private static readonly string[] ClockLabels = new string[3];
        private static readonly string[] ClockValues = new string[3];

        private static void DrawClock()
        {
            float scale = ScaleOf(ClockId, Configuration.ConfigManager.hudClockScale);
            GUIStyle key = KeyStyle(scale);
            GUIStyle value = ValueStyle(scale);

            ClockLabels[0] = VosText.L("vos_hud_clock_local");
            ClockLabels[1] = VosText.L("vos_hud_clock_server");
            ClockLabels[2] = VosText.L("vos_hud_clock_game");

            ClockValues[0] = DateTime.Now.ToShortTimeString();
            ClockValues[1] = EasternNow().ToString("HH:mm") + " EST";
            ClockValues[2] = GameTimeText();

            // 2, the compass's pad, for the compass's reason: with no shell box the pad is invisible margin,
            // and snap lines would sit visibly clear of the text they claim to describe. Cannot creep the
            // widget - the clock anchors from its centre and the pad is symmetric.
            float pad = Px(2f, scale);
            float gutter = Px(10f, scale);

            float labelW = 0f;
            float valueW = 0f;
            float rowH = 0f;

            for (int i = 0; i < 3; i++)
            {
                Vector2 l = key.CalcSize(new GUIContent(ClockLabels[i]));
                Vector2 v = value.CalcSize(new GUIContent(ClockValues[i]));

                labelW = Mathf.Max(labelW, l.x);
                valueW = Mathf.Max(valueW, v.x);
                rowH = Mathf.Max(rowH, Mathf.Max(l.y, v.y));
            }

            rowH += Px(3f, scale);

            float w = pad * 2f + labelW + gutter + valueW;
            float h = pad * 2f + rowH * 3f;

            Layout.LayoutDefaults.Measured(ClockId, w, h);

            Rect r = WidgetRect(ClockId, Configuration.ConfigManager.hudClockX, Configuration.ConfigManager.hudClockY, w, h);
            HandleInput(ClockId, ref r,
                Configuration.ConfigManager.hudClockX, Configuration.ConfigManager.hudClockY,
                Configuration.ConfigManager.hudClockScale, w / Mathf.Max(0.01f, scale));
            LastClockRect = r;

            DrawShell(r, scale);

            float x = r.x + pad;
            float y = r.y + pad;

            // Shadowed, not painted on a panel: with nothing behind them the shadow is what keeps the rows
            // legible over snow and sky. The same treatment as the compass readout.
            for (int i = 0; i < 3; i++)
            {
                GiltFrameTheme.DrawShadowed(new Rect(x, y, labelW, rowH), ClockLabels[i], key);
                GiltFrameTheme.DrawShadowed(new Rect(x + labelW + gutter, y, valueW, rowH), ClockValues[i], value);
                y += rowH;
            }
        }

        // The day counter and the day fraction mapped onto a 24h clock face.
        private static string GameTimeText()
        {
            if (EnvMan.instance == null) return "-";

            float frac = Mathf.Clamp01(EnvMan.instance.GetDayFraction());
            int minutes = Mathf.FloorToInt(frac * 24f * 60f);
            return VosText.L("vos_hud_day", EnvMan.instance.GetDay(), $"{minutes / 60:00}:{minutes % 60:00}");
        }

        private static DateTime EasternNow()
        {
            if (!_easternLookedUp)
            {
                _easternLookedUp = true;
                try { _eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"); }
                catch
                {
                    try { _eastern = TimeZoneInfo.FindSystemTimeZoneById("America/New_York"); }
                    catch { _eastern = null; }
                }
            }

            return _eastern != null
                ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _eastern)
                : DateTime.UtcNow.AddHours(-5);   // raw EST if the zone db has neither id
        }

        // ---- the weight meter ------------------------------------------------------------------------

        private static void DrawWeight()
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;

            float scale = ScaleOf(WeightId, Configuration.ConfigManager.hudWeightScale);
            GUIStyle key = KeyStyle(scale);
            GUIStyle value = ValueStyle(scale);

            // Ceil on both, matching the inventory screen's own readout (UpdateInventoryWeight, 41578).
            int current = Mathf.CeilToInt(player.GetInventory().GetTotalWeight());
            int max = Mathf.CeilToInt(player.GetMaxCarryWeight());
            bool over = current > max;

            string label = VosText.L("vos_hud_weight");
            string plain = $"{current}/{max}";

            // 2 like the clock and compass (see DrawClock). This one anchors from its RIGHT edge, so the
            // pad shrink is a one-off six-unit step of the text towards that edge, not a creep - the box
            // edge the anchor holds is unmoved, and the text now sits where the box says it does.
            float pad = Px(2f, scale);
            float gutter = Px(10f, scale);
            float barH = Px(7f, scale);

            Vector2 l = key.CalcSize(new GUIContent(label));
            Vector2 v = value.CalcSize(new GUIContent(plain));

            float rowH = Mathf.Max(l.y, v.y);
            float w = pad * 2f + l.x + gutter + v.x;
            float h = pad * 2f + rowH + barH + Px(3f, scale);

            Layout.LayoutDefaults.Measured(WeightId, w, h);

            Rect r = WidgetRect(WeightId, Configuration.ConfigManager.hudWeightX, Configuration.ConfigManager.hudWeightY, w, h);
            HandleInput(WeightId, ref r,
                Configuration.ConfigManager.hudWeightX, Configuration.ConfigManager.hudWeightY,
                Configuration.ConfigManager.hudWeightScale, w / Mathf.Max(0.01f, scale));

            DrawShell(r, scale);

            float x = r.x + pad;
            float y = r.y + pad;
            float inner = r.width - pad * 2f;

            GiltFrameTheme.DrawShadowed(new Rect(x, y, l.x, rowH), label, key);

            // Same blink vanilla gives an overloaded inventory readout, so the two never disagree in style.
            // The shadow pass is drawn from the PLAIN string: DrawShadowed recolours the style, and a
            // <color=red> tag overrides that, so shadowing the rich string would put a red shadow under
            // the red number.
            string text = over && Mathf.Sin(Time.time * 10f) > 0f ? $"<color=red>{current}</color>/{max}" : plain;
            var readout = new Rect(x + l.x + gutter, y, r.width - pad - (x + l.x + gutter - r.x), rowH);
            if (ReferenceEquals(text, plain))
            {
                GiltFrameTheme.DrawShadowed(readout, plain, value);
            }
            else
            {
                Color prev = value.normal.textColor;
                value.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
                GUI.Label(new Rect(readout.x + 1.5f, readout.y + 1.5f, readout.width, readout.height), plain, value);
                value.normal.textColor = prev;
                GUI.Label(readout, text, value);
            }

            y += rowH + Px(3f, scale);

            var barRect = new Rect(x, y, inner, barH);
            GiltFrameTheme.DrawInset(barRect);

            float fill = max > 0 ? Mathf.Clamp01(current / (float)max) : 0f;
            if (fill > 0f)
            {
                Color c = over ? new Color(0.85f, 0.25f, 0.20f, 0.95f) : GiltFrameTheme.Gold;
                GiltFrameTheme.DrawFill(new Rect(barRect.x + 1f, barRect.y + 1f, (barRect.width - 2f) * fill, barRect.height - 2f), c);
            }
        }

        // ---- the compass -----------------------------------------------------------------------------
        //
        // A sliding tape rather than a rose, because a rose answers "which way is north" and a tape answers
        // "which way am I going and what is off to my left", which is the question you have while walking.
        // The centre of the tape is where you are facing; everything else slides past it.
        //
        // NORTH IS +Z. Valheim's world is laid out that way and its own minimap agrees, so a bearing here
        // reads the same as a map pin's - if the two disagreed the compass would be worse than none.
        //
        // Reads the CAMERA, not the player. In third person the two differ while the camera swings round,
        // and a compass that pointed where your body was aimed rather than where you are looking would lag
        // the view every time you turned.

        // The eight points, by key: the letters differ by language (O for Ost, L for Leste, В for восток...).
        private static readonly string[] CardinalKeys =
        {
            "vos_hud_compass_n", "vos_hud_compass_ne", "vos_hud_compass_e", "vos_hud_compass_se",
            "vos_hud_compass_s", "vos_hud_compass_sw", "vos_hud_compass_w", "vos_hud_compass_nw"
        };

        // How much of the horizon the tape shows, each side of centre. 90 means the strip spans a full half
        // turn, so two cardinals are always visible and the thing never looks empty.
        private const float CompassHalfSweep = 90f;

        private static void DrawCompass()
        {
            float scale = ScaleOf(CompassId, Configuration.ConfigManager.hudCompassScale);
            GUIStyle key = KeyStyle(scale);
            GUIStyle value = ValueStyle(scale);

            float heading = CurrentHeading();
            string bearing = $"{Mathf.RoundToInt(heading) % 360:000}° {NearestCardinal(heading)}";

            bool marksOn = MarksWanted;
            bool labelOn = marksOn && Configuration.ConfigManager.hudCompassPinLabel != null
                                   && Configuration.ConfigManager.hudCompassPinLabel.Value;

            // 2, not the 8 these widgets carried while boxed: with no shell box (see DrawShell), an 8-unit
            // pad is invisible margin - the snap lines and the grab bounds would sit visibly clear of the
            // tape they claim to describe. Shrinking it cannot creep the widget: the compass anchors from
            // its CENTRE and the pad is symmetric, so the centre the anchor holds is the same point at
            // any pad.
            float pad = Px(2f, scale);
            float tapeW = Px(230f, scale);

            // The pins get a band of their own along the top of the well rather than sharing the letters'
            // line. Two things at the same height on the same strip is how a cardinal ends up hidden behind
            // a portal icon at the exact moment you are steering by it. Pin Size grows the BAND, so bigger
            // icons take more room instead of spilling into the letters.
            float pinBand = marksOn ? Px(18f * PinIconScale, scale) : 0f;
            float tapeH = Px(22f, scale) + pinBand;

            // Measured, never guessed - the widget-scale/font-delta trap this whole file was rewritten for.
            Vector2 b = value.CalcSize(new GUIContent(bearing));
            float headH = b.y;

            // The label row is RESERVED whether or not anything is named right now. It is a line that comes
            // and goes as you turn, and a box that changes height under the cursor is a box you cannot grab.
            float labelH = labelOn ? key.CalcSize(new GUIContent("Ag")).y : 0f;
            float labelGap = labelOn ? Px(3f, scale) : 0f;

            float w = pad * 2f + Mathf.Max(tapeW, b.x);
            float h = pad * 2f + headH + Px(4f, scale) + tapeH + labelGap + labelH;

            Layout.LayoutDefaults.Measured(CompassId, w, h);

            Rect r = WidgetRect(CompassId, Configuration.ConfigManager.hudCompassX, Configuration.ConfigManager.hudCompassY, w, h);
            HandleInput(CompassId, ref r,
                Configuration.ConfigManager.hudCompassX, Configuration.ConfigManager.hudCompassY,
                Configuration.ConfigManager.hudCompassScale, w / Mathf.Max(0.01f, scale));
            LastCompassRect = r;

            // No box of its own: the tape's inset well IS the compass's box, and a shell around it was a
            // frame around a frame. See DrawShell for what the shell still does.
            DrawShell(r, scale);

            // The bearing readout, centred over the tape. Shadowed, because with no shell box behind it
            // (see DrawShell) this line reads against the sky, the snow, whatever is there.
            var headRect = new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, headH);
            GUIStyle centred = CentredValue(value);
            GiltFrameTheme.DrawShadowed(headRect, bearing, centred);

            var tape = new Rect(r.x + pad, headRect.yMax + Px(4f, scale), r.width - pad * 2f, tapeH);
            GiltFrameTheme.DrawInset(tape);

            // Bearings are taken from the BODY, not the camera. The tape's centre is where you are looking
            // and that is the camera's business, but "how far is that portal" is answered from where your
            // feet are - in third person the two are metres apart, which is a degree or two on a near pin.
            if (marksOn)
            {
                Vector3 origin = Player.m_localPlayer != null ? Player.m_localPlayer.transform.position
                               : GameCamera.instance != null ? GameCamera.instance.transform.position
                               : Vector3.zero;
                CompassPins.Refresh(origin);
            }

            DrawCompassTape(tape, heading, scale, key, pinBand);

            // The centre mark, drawn last so nothing on the tape covers the one line you read it against.
            float mx = tape.center.x;
            GiltFrameTheme.DrawFill(new Rect(mx - 1f, tape.y + 1f, 2f, tape.height - 2f), GiltFrameTheme.GoldBright);

            if (labelOn)
            {
                var labelRect = new Rect(r.x + pad, tape.yMax + labelGap, r.width - pad * 2f, labelH);
                DrawCentreLabel(labelRect, heading, key);
            }
        }

        private static float PinIconScale =>
            Configuration.ConfigManager.hudCompassPinSize != null
                ? Mathf.Clamp(Configuration.ConfigManager.hudCompassPinSize.Value, 0.4f, 2f) : 1f;

        private static bool MarksWanted =>
            (Configuration.ConfigManager.hudCompassPins != null && Configuration.ConfigManager.hudCompassPins.Value)
            || (Configuration.ConfigManager.hudCompassPlayers != null && Configuration.ConfigManager.hudCompassPlayers.Value);

        // Only ONE pin ever names itself: whichever is nearest the centre line. A tape captioning everything
        // it holds is a tape of overlapping text, and the pin you want named is by definition the one you
        // have turned to face.
        private const float LabelWindow = 12f;

        private static void DrawCentreLabel(Rect where, float heading, GUIStyle key)
        {
            var marks = CompassPins.Marks;

            int best = -1;
            float bestOff = LabelWindow;

            // Far to near, so <= lets a nearer mark take an equally-centred one - if two things line up,
            // the one you are about to walk into is the one worth naming.
            for (int i = 0; i < marks.Count; i++)
            {
                float off = Mathf.Abs(Mathf.DeltaAngle(heading, marks[i].Bearing));
                if (off <= bestOff)
                {
                    bestOff = off;
                    best = i;
                }
            }

            if (best < 0) return;

            CompassPins.Mark m = marks[best];
            // Shadowed like the bearing readout above it, and for the same reason: no shell box behind it.
            GiltFrameTheme.DrawShadowed(where, $"{m.Label}  {CompassPins.DistanceText(m.Distance)}", CentredKey(key));
        }

        // Ticks and cardinal letters, clipped to the well so a letter half off the end is cut rather than
        // drawn over the frame. A GROUP is safe here in a way it is not everywhere: nothing measured inside
        // it escapes to be hit-tested later, which is exactly the mistake that broke the trade drop zone.
        // Input is handled before this is ever called, in screen space.
        private static void DrawCompassTape(Rect tape, float heading, float scale, GUIStyle key, float pinBand)
        {
            GUI.BeginGroup(tape);
            try
            {
                float pxPerDegree = tape.width / (CompassHalfSweep * 2f);
                float half = tape.width * 0.5f;

                // The letters and ticks keep the well BELOW the pin band, so growing the band never pushes
                // a cardinal off its own strip.
                float lettersTop = pinBand;
                float lettersH = tape.height - pinBand;

                // Walk whole 15-degree steps across the visible sweep. Stepping in DEGREES rather than in
                // pixels keeps the marks locked to the world instead of drifting with the widget's width.
                int first = Mathf.CeilToInt((heading - CompassHalfSweep) / 15f);
                int last = Mathf.FloorToInt((heading + CompassHalfSweep) / 15f);

                for (int step = first; step <= last; step++)
                {
                    float deg = step * 15f;
                    float x = half + (deg - heading) * pxPerDegree;

                    bool cardinal = ((step % 3) + 3) % 3 == 0;   // every 45 degrees
                    if (cardinal)
                    {
                        int idx = (((step / 3) % 8) + 8) % 8;
                        string label = VosText.L(CardinalKeys[idx]);

                        Vector2 size = key.CalcSize(new GUIContent(label));
                        var at = new Rect(x - size.x * 0.5f, lettersTop + (lettersH - size.y) * 0.5f, size.x, size.y);

                        // North is the one you look for, so it is the one that is lit.
                        Color prev = key.normal.textColor;
                        key.normal.textColor = idx == 0 ? GiltFrameTheme.GoldBright : GiltFrameTheme.Parchment;
                        GUI.Label(at, label, key);
                        key.normal.textColor = prev;
                    }
                    else
                    {
                        float tickH = Mathf.Max(2f, lettersH * 0.28f);
                        GiltFrameTheme.DrawFill(
                            new Rect(x - 0.5f, tape.height - tickH - 2f, 1f, tickH),
                            new Color(GiltFrameTheme.Gold.r, GiltFrameTheme.Gold.g, GiltFrameTheme.Gold.b, 0.55f));
                    }
                }

                if (pinBand > 0f) DrawPinMarks(heading, pxPerDegree, half, pinBand);
            }
            finally
            {
                // In a finally, because an exception thrown between Begin and End leaves IMGUI's clip stack
                // unbalanced for the rest of the frame - which corrupts every window drawn after this one,
                // not just the compass.
                GUI.EndGroup();
            }
        }

        // Map pins and other players, laid along the top band of the tape. Called from INSIDE the group, so
        // every rect here is tape-local and a mark half past the end is clipped rather than drawn over the
        // frame - which is the whole reason the group exists.
        //
        // CompassPins hands the list over far-to-near, so the nearest thing is drawn last and wins any
        // overlap. Two icons at the same bearing is the normal case in a base, not an edge one.
        private static void DrawPinMarks(float heading, float pxPerDegree, float half, float pinBand)
        {
            var marks = CompassPins.Marks;
            if (marks.Count == 0) return;

            // The BAND was sized from the pin scale, not the icon - so turning the icons up gives them more
            // room rather than growing them across the cardinal letters the band exists to keep clear.
            float size = Mathf.Max(6f, pinBand - 2f);
            Color prev = GUI.color;

            try
            {
                for (int i = 0; i < marks.Count; i++)
                {
                    CompassPins.Mark m = marks[i];

                    // DeltaAngle rather than a hand-rolled wrap: a pin at 359 degrees seen from a heading of
                    // 1 is two degrees to your LEFT, and the arithmetic that gets that wrong puts it off the
                    // far end of the tape.
                    float rel = Mathf.DeltaAngle(heading, m.Bearing);
                    if (Mathf.Abs(rel) > CompassHalfSweep + 5f) continue;

                    float x = half + rel * pxPerDegree;
                    var at = new Rect(x - size * 0.5f, (pinBand - size) * 0.5f + 1f, size, size);

                    // The tint is decided in CompassPins, next to the vanilla code it copies - grey for a
                    // pin off somebody else's shared map, faded for one already ticked off.
                    if (m.Icon != null)
                    {
                        // DrawTextureWithTexCoords honours GUI.color, so the sprite is tinted from here.
                        GUI.color = m.Tint;
                        DrawSprite(at, m.Icon);
                    }
                    else
                    {
                        // DrawDot sets and restores GUI.color ITSELF, so an outer tint would be thrown away
                        // - the colour has to travel in the one it is handed.
                        Color c = m.Player ? new Color(0.85f, 0.25f, 0.20f, 0.95f) : GiltFrameTheme.Gold;
                        GiltFrameTheme.DrawDot(at, new Color(c.r * m.Tint.r, c.g * m.Tint.g, c.b * m.Tint.b, c.a * m.Tint.a));
                    }
                }
            }
            finally
            {
                GUI.color = prev;
            }
        }

        // Sprite.texture is the whole atlas PAGE, not this sprite's region of it - drawing it directly
        // renders every icon in the atlas squashed into the rect. Map pin sprites are atlased like item
        // icons are, so the sprite's own textureRect has to be converted to normalised UVs.
        private static void DrawSprite(Rect r, Sprite sprite)
        {
            Texture2D tex = sprite.texture;
            if (tex == null) return;

            Rect tr = sprite.textureRect;
            GUI.DrawTextureWithTexCoords(r, tex,
                new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height));
        }

        // Degrees clockwise from north (+Z), 0-360.
        private static float CurrentHeading()
        {
            Transform t = GameCamera.instance != null ? GameCamera.instance.transform
                        : Player.m_localPlayer != null ? Player.m_localPlayer.transform
                        : null;
            if (t == null) return 0f;

            Vector3 f = t.forward;
            float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            return yaw < 0f ? yaw + 360f : yaw;
        }

        private static string NearestCardinal(float heading)
        {
            int idx = Mathf.RoundToInt(heading / 45f) % 8;
            return VosText.L(CardinalKeys[(idx + 8) % 8]);
        }

        // Two slots, not one: the compass centres BOTH its bearing (Value) and its pin caption (Key) in the
        // same frame, and a single-slot cache asked for two different sources rebuilds a GUIStyle on every
        // call - an allocation per widget per event, forever.
        private static GUIStyle _centred, _centredSource;
        private static GUIStyle _centredKey, _centredKeySource;

        private static GUIStyle CentredValue(GUIStyle source)
        {
            if (_centred != null && ReferenceEquals(_centredSource, source)) return _centred;

            _centredSource = source;
            _centred = new GUIStyle(source) { alignment = TextAnchor.MiddleCenter };
            return _centred;
        }

        // The compass caption, and the ONE style in this file that draws text somebody else wrote: a map pin
        // carries whatever name it was given, by another player on a shared map or by another mod. Every
        // theme style has richText on, so markup in that name would be OBEYED - a pin called
        // "<size=200>x</size>" would resize the caption out of its reserved row and push the widget's
        // measured height out from under it. Off here, and the angle brackets simply print.
        private static GUIStyle CentredKey(GUIStyle source)
        {
            if (_centredKey != null && ReferenceEquals(_centredKeySource, source)) return _centredKey;

            _centredKeySource = source;
            // Clipped rather than Overflow for the same reason: this row is the one whose width is not
            // measured from its own contents, because the contents are a name of unknown length.
            _centredKey = new GUIStyle(source)
            {
                alignment = TextAnchor.MiddleCenter,
                richText = false,
                clipping = TextClipping.Clip
            };
            return _centredKey;
        }

        // ---- styles ----------------------------------------------------------------------------------
        //
        // Clones of the theme's own Key/Value with the font size multiplied by the widget's scale, so
        // resizing grows the TEXT and not just the box - and so CalcSize above measures the exact style
        // the label is then drawn with. Rebuilt when the theme rebuilds (its style objects are replaced,
        // never mutated, so a reference compare is a sound cache key) or when the scale changes.

        private static GUIStyle _key, _keySource, _value, _valueSource;
        private static float _keyScale = float.NaN, _valueScale = float.NaN;

        private static GUIStyle KeyStyle(float scale)
        {
            if (_key != null && ReferenceEquals(_keySource, GiltFrameTheme.Key) && Mathf.Approximately(_keyScale, scale)) return _key;

            _keySource = GiltFrameTheme.Key;
            _keyScale = scale;
            _key = Scaled(GiltFrameTheme.Key, scale);
            return _key;
        }

        private static GUIStyle ValueStyle(float scale)
        {
            if (_value != null && ReferenceEquals(_valueSource, GiltFrameTheme.Value) && Mathf.Approximately(_valueScale, scale)) return _value;

            _valueSource = GiltFrameTheme.Value;
            _valueScale = scale;
            _value = Scaled(GiltFrameTheme.Value, scale);
            return _value;
        }

        private static GUIStyle Scaled(GUIStyle source, float scale)
        {
            return new GUIStyle(source)
            {
                fontSize = Mathf.Max(8, Mathf.RoundToInt(source.fontSize * scale)),
                wordWrap = false,

                // Overflow rather than Clip: the box is measured to fit, so this only ever matters when a
                // value changes width between the measure and the draw - and a character spilling a pixel
                // past the padding is a far better failure than the truncation this widget was reported for.
                clipping = TextClipping.Overflow
            };
        }

        // Metrics that hold text ride the widget scale as well as the theme's, for the same reason.
        private static float Px(float v, float scale) => Mathf.Round(GiltFrameTheme.S(v) * scale);

        // ---- the pinned quests -----------------------------------------------------------------------
        //
        // The quests the player ticked in the journal, standing on the screen on a see-through panel. What is shown is Quests/QuestTracker's
        // to decide (which quests, how many lines, what the status says); this only measures and paints it. Like its siblings it measures
        // itself from the text it holds, so no combination of UI scale, font delta and widget scale can clip a line, and a long label is
        // cut with dots rather than allowed to widen the box without limit.
        //
        // It is drawn only while VikingOS is drawing the quest windows (QuestWindows.PinnedBlocks is empty otherwise), so with VALtima's own
        // plain tracker in charge there is never a second one. The one exception is arranging the screen: with the layout editor up and
        // nothing pinned, a stand-in is drawn, because a widget with nothing to show cannot be grabbed and put somewhere.
        //
        // The stand-in's two lines are words, built once per language: a language change builds them again.
        private static List<TrackerBlock> _previewBlocks;
        private static string _previewLanguage;

        private static List<TrackerBlock> PreviewBlocks
        {
            get
            {
                if (_previewBlocks == null || _previewLanguage != VosText.Language)
                {
                    _previewBlocks = MakePreview();
                    _previewLanguage = VosText.Language;
                }
                return _previewBlocks;
            }
        }

        private static List<TrackerBlock> MakePreview()
        {
            var block = new TrackerBlock { Title = VosText.L("vos_hud_preview_title") };
            block.Objectives.Add(new QuestObjective { Id = "tick", Kind = "talk", Label = VosText.L("vos_hud_preview_objective"), Have = 0, Need = 1 });
            return new List<TrackerBlock> { block };
        }

        private static GUIStyle _qHead, _qLine, _qDone, _qCount, _qStatus, _qReady, _qSource;
        private static float _qScale = float.NaN;
        private static readonly Color DoneGreen = new Color(0.53f, 0.82f, 0.47f, 1f);

        private static void EnsureQuestStyles(float scale)
        {
            if (_qHead != null && ReferenceEquals(_qSource, GiltFrameTheme.Header) && Mathf.Approximately(_qScale, scale)) return;

            _qSource = GiltFrameTheme.Header;
            _qScale = scale;

            // A quest's words are somebody else's text, and the theme's styles obey rich-text markup: every one of these turns it off.
            _qHead = Scaled(GiltFrameTheme.Header, scale);
            _qLine = Scaled(GiltFrameTheme.Key, scale);
            _qDone = Scaled(GiltFrameTheme.Key, scale);
            _qCount = Scaled(GiltFrameTheme.Key, scale);
            _qStatus = Scaled(GiltFrameTheme.Key, scale);
            _qReady = Scaled(GiltFrameTheme.Key, scale);

            foreach (GUIStyle s in new[] { _qHead, _qLine, _qDone, _qCount, _qStatus, _qReady }) s.richText = false;

            _qLine.normal.textColor = GiltFrameTheme.Parchment;
            _qDone.normal.textColor = DoneGreen;
            _qCount.alignment = TextAnchor.MiddleRight;
            _qStatus.fontStyle = FontStyle.Italic;
            _qReady.normal.textColor = GiltFrameTheme.GoldBright;
            _qReady.fontStyle = FontStyle.Bold;
        }

        private static string QuestLabel(QuestObjective o) => o.Label.Length > 0 ? o.Label : o.Id;

        private static float TextWidth(GUIStyle style, string text) => Mathf.Ceil(style.CalcSize(new GUIContent(text)).x);

        // The longest start of `text` that, with dots after it, fits `maxWidth`.
        private static string Fit(string text, GUIStyle style, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || TextWidth(style, text) <= maxWidth) return text ?? "";

            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (TextWidth(style, text.Substring(0, mid) + "...") <= maxWidth) lo = mid;
                else hi = mid - 1;
            }
            return lo <= 0 ? "..." : text.Substring(0, lo).TrimEnd() + "...";
        }

        private static void DrawQuestTracker()
        {
            List<TrackerBlock> blocks = QuestWindows.PinnedBlocks;
            int overflow = QuestWindows.PinnedOverflow;
            if (blocks.Count == 0)
            {
                if (!(QuestWindows.Active && Layout.LayoutEditor.Active)) return;
                blocks = PreviewBlocks;
                overflow = 0;
            }

            string overflowText = overflow > 0 ? VosText.L("vos_hud_more_pinned", overflow) : "";

            float scale = ScaleOf(QuestTrackerId, Configuration.ConfigManager.hudQuestTrackerScale);
            EnsureQuestStyles(scale);

            float pad = Px(7f, scale);
            float gutter = Px(10f, scale);
            float dot = Px(8f, scale);
            float dotGap = Px(6f, scale);
            float minContent = Px(150f, scale);
            float maxContent = Px(320f, scale);
            float blockGap = Px(8f, scale);
            float rowH = TextHeight(_qLine) + Px(2f, scale);
            float headH = TextHeight(_qHead) + Px(3f, scale);

            // Pass one: how wide is the widest line, and how tall is it all.
            float natural = minContent;
            float height = 0f;
            for (int b = 0; b < blocks.Count; b++)
            {
                TrackerBlock block = blocks[b];
                natural = Mathf.Max(natural, TextWidth(_qHead, block.Title));
                height += headH;

                foreach (QuestObjective o in block.Objectives)
                {
                    natural = Mathf.Max(natural, dot + dotGap + TextWidth(_qLine, QuestLabel(o)) + gutter + TextWidth(_qCount, QuestText.Count(o)));
                    height += rowH;
                }

                if (block.More > 0) height += rowH;
                if (block.Status.Length > 0)
                {
                    natural = Mathf.Max(natural, TextWidth(_qStatus, block.Status));
                    height += rowH;
                }
                if (b < blocks.Count - 1) height += blockGap;
            }

            if (overflowText.Length > 0)
            {
                natural = Mathf.Max(natural, TextWidth(_qStatus, overflowText));
                height += blockGap + rowH;
            }

            float contentW = Mathf.Min(natural, maxContent);
            float w = pad * 2f + contentW;
            float h = pad * 2f + height;

            Rect r = WidgetRect(QuestTrackerId,
                Configuration.ConfigManager.hudQuestTrackerX, Configuration.ConfigManager.hudQuestTrackerY, w, h);
            HandleInput(QuestTrackerId, ref r,
                Configuration.ConfigManager.hudQuestTrackerX, Configuration.ConfigManager.hudQuestTrackerY,
                Configuration.ConfigManager.hudQuestTrackerScale, w / Mathf.Max(0.01f, scale));

            // The see-through panel: the player's own panel colour at the opacity they chose. Under the outline and the grip, which appear
            // only while the cursor is free.
            float opacity = Mathf.Clamp01(Configuration.ConfigManager.hudQuestTrackerOpacity.Value);
            if (opacity > 0.01f)
            {
                Color panel = Configuration.ConfigManager.uiPanelColour != null ? Configuration.ConfigManager.uiPanelColour.Value : new Color(0.075f, 0.065f, 0.051f, 1f);
                GiltFrameTheme.DrawFill(r, new Color(panel.r, panel.g, panel.b, opacity));
                GiltFrameTheme.DrawOutline(r, GiltFrameTheme.Metal(0.20f * opacity + 0.05f), 1f);
            }

            DrawShell(r, scale);

            // Pass two: paint.
            float x = r.x + pad;
            float y = r.y + pad;

            for (int b = 0; b < blocks.Count; b++)
            {
                TrackerBlock block = blocks[b];

                GiltFrameTheme.DrawShadowed(new Rect(x, y, contentW, headH), Fit(block.Title, _qHead, contentW), _qHead);
                y += headH;

                foreach (QuestObjective o in block.Objectives)
                {
                    string count = QuestText.Count(o);
                    float countW = TextWidth(_qCount, count);
                    float labelX = x + dot + dotGap;
                    float labelW = Mathf.Max(Px(20f, scale), contentW - (dot + dotGap) - gutter - countW);

                    GiltFrameTheme.DrawDot(new Rect(x + 1f, y + (rowH - dot) * 0.5f, dot, dot), o.Done ? DoneGreen : GiltFrameTheme.Metal(0.55f));
                    GiltFrameTheme.DrawShadowed(new Rect(labelX, y, labelW, rowH), Fit(QuestLabel(o), _qLine, labelW), o.Done ? _qDone : _qLine);
                    GiltFrameTheme.DrawShadowed(new Rect(x + contentW - countW, y, countW, rowH), count, _qCount);
                    y += rowH;
                }

                if (block.More > 0)
                {
                    GiltFrameTheme.DrawShadowed(new Rect(x + dot + dotGap, y, contentW, rowH), VosText.L("vos_hud_more", block.More), _qStatus);
                    y += rowH;
                }

                if (block.Status.Length > 0)
                {
                    GiltFrameTheme.DrawShadowed(new Rect(x, y, contentW, rowH), Fit(block.Status, block.Ready ? _qReady : _qStatus, contentW), block.Ready ? _qReady : _qStatus);
                    y += rowH;
                }

                y += blockGap;
            }

            if (overflowText.Length > 0)
            {
                GiltFrameTheme.DrawShadowed(new Rect(x, y, contentW, rowH), overflowText, _qStatus);
            }
        }

        private static float TextHeight(GUIStyle style) => Mathf.Ceil(style.CalcSize(new GUIContent("Ag")).y);

        // ---- shared shell / input --------------------------------------------------------------------

        // No panel fill and no standing outline. The compass shed its box first (0.9.7): its tape already
        // carries an inset well of its own and a second box around that read as pure chrome - "chunkier
        // than it needs to be" (2026-08-26). 0.9.8 took the box off the clock and weight meter to match
        // ("apply the compass ui across the board"), and with no caller left wanting a box the flag went
        // too. Everything FUNCTIONAL about the shell stays: the snap registration, the grip, and - only
        // while the cursor is free, the one moment it can be grabbed - a faint outline so the grab bounds
        // are still discoverable. The widgets' text is shadowed (GiltFrameTheme.DrawShadowed) because
        // nothing is behind it any more.
        private static void DrawShell(Rect r, float scale)
        {
            // Published so the layout editor can snap vanilla panels to these three, and so the other two
            // widgets can be snapped to this one. They are IMGUI rectangles, not RectTransforms, so they
            // can never appear in LayoutEngine.Targets - but they are boxes on the same screen and lining
            // the compass up with the health bar is exactly the thing a player is trying to do.
            Layout.LayoutSnap.RegisterWidgetRect(r);

            // The outline and grip only appear when the widget can actually be grabbed, so in ordinary
            // play these are clean readouts with no bounds or controls painted on them.
            if (!Cursor.visible) return;

            GiltFrameTheme.DrawOutline(r, new Color(GiltFrameTheme.Gold.r, GiltFrameTheme.Gold.g, GiltFrameTheme.Gold.b, 0.35f), 1f);

            Rect grip = GripRect(r, scale);
            // The player's metal, not the shipped gold - see GiltFrameTheme.Metal for what this used to be
            // and why it made Metal Colour look half-applied.
            GiltFrameTheme.DrawFill(grip, GiltFrameTheme.Metal(0.45f));
            GiltFrameTheme.DrawOutline(grip, GiltFrameTheme.MetalDeep(0.9f), 1f);
        }

        private static Rect GripRect(Rect r, float scale)
        {
            float s = Mathf.Max(10f, Px(11f, scale));
            return new Rect(r.xMax - s - 2f, r.yMax - s - 2f, s, s);
        }

        private static float ScaleOf(int id, ConfigEntry<float> entry)
        {
            if (_resizing == id) return _liveScale;
            return entry == null ? 1f : Mathf.Clamp(entry.Value, MinScale, MaxScale);
        }

        // Position is the widget's top-left as a fraction of the screen, clamped so it can never be
        // parked out of reach - the same reason the VikingOS menu clamps.
        // ---- anchors -----------------------------------------------------------------------------------
        //
        // ⚠️ THE STORED FRACTION USED TO BE THE BOX'S TOP-LEFT CORNER, AND THAT IS WHY NOTHING EVER LINED UP.
        //
        // Reported for 0.9.4 as needing "a better base layout that all the pieces are actually in line with
        // each other", and no set of default fractions could have delivered it. Every box in this file is
        // MEASURED from the text it contains - that is the whole point of the rewrite this file's header
        // describes - so the clock, the compass and the weight meter are three different widths, and three
        // different widths again the moment UI Text Scale, any of the seven size deltas, or Compass Pin Size
        // moves. Two boxes pinned by their left corners are two boxes whose centres are somewhere else, and
        // whose centres move apart whenever the text does.
        //
        // So the fraction now names an ANCHOR POINT ON THE BOX rather than always its corner, and each
        // widget declares which point it is hung from. A top-centre widget grows symmetrically about the
        // line it was left on, so the clock and the compass share a centre line permanently and for free -
        // at any resolution, at any text size, with pins on or off. A top-right widget grows leftwards from
        // a fixed right edge, which is what something parked near the screen edge has to do or it walks off
        // it as the text grows.
        //
        // THE ANCHOR IS FIXED IN CODE, NOT A SETTING. It is a property of what the widget IS - a horizon
        // tape belongs on a centre line, a readout tucked against the right edge belongs on that edge - and
        // three more knobs in a section that already carries twenty would be asking the player to solve this.
        //
        // Dragging still writes wherever you dropped it: HandleInput converts the dropped corner back
        // through the same anchor, so "leave it where I put it" and "keep it in line as it grows" are the
        // same stored number.
        private enum Anchor
        {
            TopLeft,
            TopCentre,
            TopRight
        }

        private static Anchor AnchorOf(int id)
        {
            switch (id)
            {
                // Both hang from their own centre so they share one vertical line down the middle of the
                // screen. This is the entire mechanism behind "in line with each other".
                case ClockId:
                case CompassId:
                    return Anchor.TopCentre;

                // Right edge: the default arrangement parks it near the right of the screen, and a growing
                // box pinned by its LEFT corner there is a box that grows off the edge.
                case WeightId:
                    return Anchor.TopRight;

                // Same reasoning: it hangs from a fixed right edge and grows leftwards with its text.
                case QuestTrackerId:
                    return Anchor.TopRight;

                default:
                    return Anchor.TopLeft;
            }
        }

        // How far the anchor point sits to the right of the box's left edge.
        private static float AnchorInset(Anchor anchor, float w)
        {
            switch (anchor)
            {
                case Anchor.TopCentre: return w * 0.5f;
                case Anchor.TopRight: return w;
                default: return 0f;
            }
        }

        private static Rect WidgetRect(int id, ConfigEntry<float> cx, ConfigEntry<float> cy, float w, float h)
        {
            float inset = AnchorInset(AnchorOf(id), w);

            float x = Mathf.Clamp01(cx.Value) * Screen.width - inset;
            float y = Mathf.Clamp01(cy.Value) * Screen.height;

            x = Mathf.Clamp(x, 0f, Mathf.Max(0f, Screen.width - w));
            y = Mathf.Clamp(y, 0f, Mathf.Max(0f, Screen.height - h));
            return new Rect(x, y, w, h);
        }

        // The inverse, used on release: the fraction that would put this box back exactly here. Kept beside
        // WidgetRect because the two must stay each other's inverse or a widget creeps a little every time
        // it is picked up and put down again.
        private static float AnchorFraction(int id, float left, float w)
        {
            return Mathf.Clamp01((left + AnchorInset(AnchorOf(id), w)) / Mathf.Max(1f, Screen.width));
        }

        // Manual drag rather than GUI.Window: while the cursor is locked to the camera no mouse event
        // ever lands here, so in ordinary play the widgets are inert; the moment the game shows a pointer
        // (inventory, chat, edit mode) they can be grabbed anywhere on their face, or resized by the
        // corner grip.
        //
        // `naturalWidth` is the widget's width at scale 1, which is what turns a horizontal drag into a
        // scale: dragging the grip out by one natural width doubles the widget, whatever size it is now.
        private static void HandleInput(int id, ref Rect r, ConfigEntry<float> cx, ConfigEntry<float> cy,
            ConfigEntry<float> scaleEntry, float naturalWidth)
        {
            Event e = Event.current;
            if (e == null) return;

            // Mid-drag the widget follows the mouse, not the (not-yet-written) config.
            if (_dragging == id)
            {
                r.x = _dragPos.x;
                r.y = _dragPos.y;
            }

            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0 && _dragging == 0 && _resizing == 0 && Cursor.visible && r.Contains(e.mousePosition)
                                              && !(id == QuestTrackerId && QuestWindows.PanelRect.Contains(e.mousePosition)):
                {
                    // The grip beats the body: it is drawn on top of it and is the smaller target.
                    if (scaleEntry != null && GripRect(r, ScaleOf(id, scaleEntry)).Contains(e.mousePosition))
                    {
                        _resizing = id;
                        _liveScale = Mathf.Clamp(scaleEntry.Value, MinScale, MaxScale);
                        _resizeStartScale = _liveScale;
                        _resizeStartX = e.mousePosition.x;
                        _resizeNaturalWidth = Mathf.Max(1f, naturalWidth);
                    }
                    else
                    {
                        _dragging = id;
                        _dragOffset = e.mousePosition - new Vector2(r.x, r.y);
                        _dragPos = new Vector2(r.x, r.y);

                        // Its own rect is excluded, or the widget snaps to where it already is and cannot
                        // be nudged a few pixels off its own edge.
                        Layout.LayoutSnap.Build(null, r);
                    }

                    e.Use();
                    break;
                }

                case EventType.MouseDrag when _dragging == id:
                {
                    // Where the widget would land with no snapping. A pure function of the mouse position
                    // - _dragOffset is fixed for the gesture - which is exactly the property snapping
                    // needs: a per-frame delta pipeline feeds each frame's correction back into the next
                    // frame's input and the widget fights the guide instead of resting on it.
                    Vector2 want = e.mousePosition - _dragOffset;

                    Layout.LayoutSnap.Clear();

                    if (Layout.LayoutSnap.Wanted(e))
                    {
                        want += Layout.LayoutSnap.ForBox(new Rect(want.x, want.y, r.width, r.height));
                    }

                    // Snap first, then clamp. The screen edges are guides in their own right, so the two
                    // agree at the boundary and the clamp only ever has the last word off screen.
                    _dragPos.x = Mathf.Clamp(want.x, 0f, Mathf.Max(0f, Screen.width - r.width));
                    _dragPos.y = Mathf.Clamp(want.y, 0f, Mathf.Max(0f, Screen.height - r.height));
                    r.x = _dragPos.x;
                    r.y = _dragPos.y;
                    e.Use();
                    break;
                }

                case EventType.MouseDrag when _resizing == id:
                    _liveScale = Mathf.Clamp(
                        _resizeStartScale + (e.mousePosition.x - _resizeStartX) / _resizeNaturalWidth,
                        MinScale, MaxScale);
                    e.Use();
                    break;

                case EventType.MouseUp when _dragging == id:
                    _dragging = 0;
                    Layout.LayoutSnap.Clear();

                    // Through the anchor, not straight off the corner - see AnchorFraction. Written from
                    // r.width rather than a remembered width because the box is measured fresh every frame
                    // and this is the width it was actually dropped at.
                    cx.Value = AnchorFraction(id, _dragPos.x, r.width);
                    cy.Value = Mathf.Clamp01(_dragPos.y / Screen.height);
                    e.Use();
                    break;

                case EventType.MouseUp when _resizing == id:
                    _resizing = 0;
                    if (scaleEntry != null) scaleEntry.Value = _liveScale;
                    e.Use();
                    break;
            }
        }
    }
}
