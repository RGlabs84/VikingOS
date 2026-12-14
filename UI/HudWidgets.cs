using System;
using System.Collections.Generic;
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
        internal static Rect LastClockRect, LastCompassRect, LastWeightRect;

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
            // No widget here uses GUILayout, so the Layout pass has nothing to do: returning at once halves the passes this pays
            // for (0.13.0, the per-frame allocation: OnGUI runs for Layout, for Repaint and once per input event).
            if (Event.current != null && Event.current.type == EventType.Layout) return;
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
                if (!clockOn && !weightOn && !compassOn && !questsOn && VikingWidgets.Entries.Count == 0) return;

                Configuration.ConfigManager.ApplyTheme();

                // Each widget its own detail section in the profiler (time and bytes), so a run names what allocates.
                long prof = FrameProfiler.Mark();
                if (clockOn) DrawClock();
                FrameProfiler.Lap(FrameProfiler.Section.HudClock, ref prof);
                if (weightOn) DrawWeight();
                FrameProfiler.Lap(FrameProfiler.Section.HudWeight, ref prof);
                if (compassOn) DrawCompass();
                FrameProfiler.Lap(FrameProfiler.Section.HudCompass, ref prof);
                if (questsOn) DrawQuestTracker();
                FrameProfiler.Lap(FrameProfiler.Section.HudTracker, ref prof);
                // Other mods' widgets (VikingWidgets), each through the same place, drag, resize and snapping as VikingOS's own.
                IReadOnlyList<VikingWidgets.Entry> others = VikingWidgets.Entries;
                for (int i = 0; i < others.Count; i++) DrawRegistered(others[i]);
                FrameProfiler.Lap(FrameProfiler.Section.HudTracker, ref prof);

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

            // The six strings are made again only when the minute (real or in game), the day or the language changes (0.13.0, the
            // per-frame allocation: they were made on every OnGUI pass, two or more a frame, for as long as the clock showed).
            long realMinute = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMinute;
            int gameMinute = EnvMan.instance != null ? Mathf.FloorToInt(Mathf.Clamp01(EnvMan.instance.GetDayFraction()) * 24f * 60f) : -1;
            int gameDay = EnvMan.instance != null ? EnvMan.instance.GetDay() : -1;
            if (realMinute != _clockRealMinute || gameMinute != _clockGameMinute || gameDay != _clockGameDay || _clockLanguage != VosText.Language)
            {
                _clockRealMinute = realMinute; _clockGameMinute = gameMinute; _clockGameDay = gameDay; _clockLanguage = VosText.Language;
                ClockLabels[0] = VosText.L("vos_hud_clock_local");
                ClockLabels[1] = VosText.L("vos_hud_clock_server");
                ClockLabels[2] = VosText.L("vos_hud_clock_game");

                ClockValues[0] = DateTime.Now.ToShortTimeString();
                ClockValues[1] = EasternNow().ToString("HH:mm") + " EST";
                ClockValues[2] = GameTimeText();
            }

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
                Vector2 l = Measure(key, ClockLabels[i]);
                Vector2 v = Measure(value, ClockValues[i]);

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
                Shadowed(SlotClockLabel + i, new Rect(x, y, labelW, rowH), ClockLabels[i], key);
                Shadowed(SlotClockValue + i, new Rect(x + labelW + gutter, y, valueW, rowH), ClockValues[i], value);
                y += rowH;
            }
        }

        private static long _clockRealMinute = -1;
        private static int _clockGameMinute = -2, _clockGameDay = -2;
        private static string _clockLanguage;

        // ONE GUIContent for every measurement in this file (0.13.0, the per-frame allocation: a new one per CalcSize, several per
        // widget per OnGUI pass). CalcSize reads it at once and keeps nothing.
        private static readonly GUIContent _measure = new GUIContent();

        // Unity 6's GUIContent.text setter makes a new string (the text + a zero-width space) whenever the text CHANGES, and GUI.Label with
        // a string goes through GUIContent.Temp, which does it on every call (decompile of UnityEngine.IMGUIModule: GUIContent.text,
        // textWithWhitespace, Temp). So a size is measured once per style and text and kept, and every line is drawn through a GUIContent of
        // its OWN, whose text is set only when the line changes (0.13.0, D3.6: one GUIContent shared by every line changed text six times a
        // frame for the clock alone; phase AL, run 20261214-050852: HudWidgets.Label 47.9 bytes a call, GUI.Label with a fixed GUIContent 0).
        private static readonly Dictionary<(GUIStyle style, string text), Vector2> _measured = new Dictionary<(GUIStyle, string), Vector2>();
        private static readonly GUIContent _label = new GUIContent();          // only for the shadow's redraw, which happens on a change
        private static readonly GUIContent[] _cardinalContent = new GUIContent[8];

        private static Vector2 Measure(GUIStyle style, string text)
        {
            var key = (style, text ?? string.Empty);
            if (_measured.TryGetValue(key, out Vector2 size)) return size;
            if (_measured.Count > 160) _measured.Clear();   // styles are replaced, never changed, when the theme or a scale changes
            _measure.text = key.Item2;
            size = style.CalcSize(_measure);
            _measured[key] = size;
            return size;
        }

        private static void Label(Rect r, string text, GUIStyle style) => Label(_label, r, text, style);

        // The setter compares first: the same text sets nothing and makes nothing.
        // Every line drawn, counted for the client rig's phase AL (what Unity's IMGUI costs per line is subtracted from a widget's bytes).
        internal static int LabelCalls { get; private set; }

        private static void Label(GUIContent content, Rect r, string text, GUIStyle style)
        {
            LabelCalls++;
            content.text = text;
            GUI.Label(r, content, style);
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
            // Made again only when a number changes (it was formatted on every OnGUI pass).
            if (current != _weightCurrent || max != _weightMax || _weightPlain == null)
            {
                _weightCurrent = current; _weightMax = max;
                _weightPlain = current + "/" + max;
                _weightRed = "<color=red>" + current + "</color>/" + max;
            }
            string plain = _weightPlain;

            // 2 like the clock and compass (see DrawClock). This one anchors from its RIGHT edge, so the
            // pad shrink is a one-off six-unit step of the text towards that edge, not a creep - the box
            // edge the anchor holds is unmoved, and the text now sits where the box says it does.
            float pad = Px(2f, scale);
            float gutter = Px(10f, scale);
            float barH = Px(7f, scale);

            Vector2 l = Measure(key, label);
            Vector2 v = Measure(value, plain);

            float rowH = Mathf.Max(l.y, v.y);
            float w = pad * 2f + l.x + gutter + v.x;
            float h = pad * 2f + rowH + barH + Px(3f, scale);

            Layout.LayoutDefaults.Measured(WeightId, w, h);

            Rect r = WidgetRect(WeightId, Configuration.ConfigManager.hudWeightX, Configuration.ConfigManager.hudWeightY, w, h);
            HandleInput(WeightId, ref r,
                Configuration.ConfigManager.hudWeightX, Configuration.ConfigManager.hudWeightY,
                Configuration.ConfigManager.hudWeightScale, w / Mathf.Max(0.01f, scale));
            LastWeightRect = r;

            DrawShell(r, scale);

            float x = r.x + pad;
            float y = r.y + pad;
            float inner = r.width - pad * 2f;

            Shadowed(SlotWeightLabel, new Rect(x, y, l.x, rowH), label, key);

            // Same blink vanilla gives an overloaded inventory readout, so the two never disagree in style.
            // The shadow pass is drawn from the PLAIN string: DrawShadowed recolours the style, and a
            // <color=red> tag overrides that, so shadowing the rich string would put a red shadow under
            // the red number.
            string text = over && Mathf.Sin(Time.time * 10f) > 0f ? _weightRed : plain;
            var readout = new Rect(x + l.x + gutter, y, r.width - pad - (x + l.x + gutter - r.x), rowH);
            Shadowed(SlotWeightValue, readout, plain, value, text);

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
            // Made again only when the whole degree, the cardinal or the language changes (it was formatted on every OnGUI pass).
            int degree = ((Mathf.RoundToInt(heading) % 360) + 360) % 360;
            string cardinal = NearestCardinal(heading);
            if (degree != _bearingDegree || !ReferenceEquals(cardinal, _bearingCardinal) || _bearingText == null)
            {
                _bearingDegree = degree; _bearingCardinal = cardinal;
                _bearingText = degree.ToString("000") + "° " + cardinal;
            }
            string bearing = _bearingText;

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
            Vector2 b = Measure(value, bearing);
            float headH = b.y;

            // The label row is RESERVED whether or not anything is named right now. It is a line that comes
            // and goes as you turn, and a box that changes height under the cursor is a box you cannot grab.
            float labelH = labelOn ? Measure(key, "Ag").y : 0f;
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
            Shadowed(SlotBearing, headRect, bearing, centred);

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
            // Made again only when the pin, its whole metres or the language changes.
            int metres = Mathf.RoundToInt(m.Distance);
            if (!ReferenceEquals(m.Label, _pinLabelFor) || metres != _pinLabelMetres || _pinLabelLanguage != VosText.Language || _pinLabelText == null)
            {
                _pinLabelFor = m.Label; _pinLabelMetres = metres; _pinLabelLanguage = VosText.Language;
                _pinLabelText = m.Label + "  " + CompassPins.DistanceText(m.Distance);
            }
            Shadowed(SlotPinLabel, where, _pinLabelText, CentredKey(key));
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

                        Vector2 size = Measure(key, label);
                        var at = new Rect(x - size.x * 0.5f, lettersTop + (lettersH - size.y) * 0.5f, size.x, size.y);

                        // North is the one you look for, so it is the one that is lit.
                        Color prev = key.normal.textColor;
                        key.normal.textColor = idx == 0 ? GiltFrameTheme.GoldBright : GiltFrameTheme.Parchment;
                        Label(_cardinalContent[idx] ?? (_cardinalContent[idx] = new GUIContent()), at, label, key);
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

        // ---- the text shadow: drawn once into a cached texture (0.13.0, the owner: "Ship B only") ---------------------------------------
        //
        // The shadow of each line is drawn ONCE into a small cached RenderTexture (black, opaque), reused until the line, its style or its
        // size changes, and put down at +1 px (the texture holds it at +0.5 and the line's own fraction, so it lands where the old +1.5
        // copy did) at 70%; the line itself drawn once. Half the text draws of the old way (every line drawn twice), which is gone; there is
        // no setting. The owner picked B on the shadow-takes page (6 saved of 9: B on all three backgrounds) and answered "Ship B only".
        //
        // ONE texture per line (a slot per Shadowed call), made once and drawn into again in place when its line changes (0.13.0, the
        // owner: "there is also a flicker every second the clock ticks"). The first version made a new texture per new line and switched
        // the render target back with `RenderTexture.active = before`: during OnGUI that is null, and null is NOT where the game's
        // interface is being drawn, so every IMGUI draw after a rebuild was lost for that frame (the rest of the clock, the weight, the
        // compass; phase SH's SH3: 7 flicker frames of 656, all 7 on a rebuild frame, run 20261213-230330). Putting the real target back
        // (Graphics.activeColorBuffer / activeDepthBuffer, Graphics.SetRenderTarget) was not enough: 10 flicker frames of 666, run
        // 20261213-231707, in-place redraws too), nor was the viewport (run 20261213-233504). The cause, found by leaving out one part
        // of the redraw at a time (run 20261213-235933: 0 flicker frames only without the GUI.matrix change, and with no redraw at all):
        // GUI.matrix was set back while the shadow's texture was still the target, and IMGUI works its clip out against the target
        // active when the matrix is set, so every later draw of the frame was clipped away. GUI.matrix is now left alone when it is
        // already the identity (it is, during VikingOS's OnGUI), and otherwise set back only after the target is. Each texture has room to spare
        // (32 px steps wide, 8 high) and is made again only when its line outgrows it, so a digit that changes the column's width by a
        // pixel makes nothing new (SH4: 21 made over 14 ticks before).
        internal static int ShadowBuilds { get; private set; }     // textures made
        internal static int ShadowRenders { get; private set; }    // lines drawn into a texture (a made one or an existing one)
        internal static RenderTexture LastShadowTexture { get; private set; }

        private const int SlotClockLabel = 0, SlotClockValue = 3, SlotWeightLabel = 6, SlotWeightValue = 7, SlotBearing = 8, SlotPinLabel = 9, SlotCount = 10;

        private sealed class ShadowSlot
        {
            public RenderTexture Texture;
            public string Text;
            public GUIStyle Style;
            public readonly GUIContent Content = new GUIContent();   // the line as drawn, its own (see Label)
            public int W, H;           // the texture's size
            public int LineW, LineH;   // the line's box when it was drawn
        }

        private static readonly ShadowSlot[] _shadowSlots = new ShadowSlot[SlotCount];
        private static readonly Color ShadowInk = new Color(0f, 0f, 0f, 0.7f);
        private static readonly Color ShadowClear = new Color(0f, 0f, 0f, 0f);

        // `shadowText` is what casts the shadow, `text` what is drawn (they differ only for the weight's blinking red number: its
        // shadow is the plain number, because a <color> tag would colour the shadow too).
        private static void Shadowed(int slot, Rect r, string shadowText, GUIStyle style, string text = null)
        {
            if (style == null || string.IsNullOrEmpty(shadowText)) return;
            text = text ?? shadowText;
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                RenderTexture shadow = ShadowOf(slot, shadowText, style, r);
                if (shadow != null)
                {
                    Color prev = GUI.color;
                    GUI.color = new Color(prev.r, prev.g, prev.b, prev.a * ShadowInk.a);
                    GUI.DrawTexture(new Rect(Mathf.Floor(r.x) + 1f, Mathf.Floor(r.y) + 1f, shadow.width, shadow.height), shadow);
                    GUI.color = prev;
                }
            }
            ShadowSlot slot0 = _shadowSlots[slot] ?? (_shadowSlots[slot] = new ShadowSlot());
            Label(slot0.Content, r, text, style);
        }

        // The shadow of one line, in black, in its slot's texture. Drawn into the texture at (0.5, 0.5) + the line's own fraction of a
        // pixel, so that put down at the line's whole pixel + 1 it lands where the old two-draw shadow's +1.5 copy landed. The texture is
        // made again only when the line's box changes size; a new line of the same size is drawn into the texture it has.
        private static RenderTexture ShadowOf(int slot, string text, GUIStyle style, Rect r)
        {
            int needW = Mathf.CeilToInt(r.width) + 2, needH = Mathf.CeilToInt(r.height) + 2;
            ShadowSlot s = _shadowSlots[slot] ?? (_shadowSlots[slot] = new ShadowSlot());
            bool live = s.Texture != null && s.Texture.IsCreated();
            bool fits = live && s.W >= needW && s.H >= needH;
            if (fits && s.LineW == needW && s.LineH == needH && ReferenceEquals(s.Style, style) && string.Equals(s.Text, text, StringComparison.Ordinal)) return s.Texture;

            if (!fits)
            {
                if (s.Texture != null) { s.Texture.Release(); UnityEngine.Object.Destroy(s.Texture); }
                int w0 = (needW + 31) / 32 * 32, h0 = (needH + 7) / 8 * 8;
                s.Texture = new RenderTexture(w0, h0, 0, RenderTextureFormat.ARGB32) { name = "VikingOS widget shadow", filterMode = FilterMode.Point };
                s.Texture.Create();
                s.W = w0; s.H = h0;
                ShadowBuilds++;
            }
            int w = s.W, h = s.H;

            // The target the interface is being drawn into, saved as buffers: RenderTexture.active reads null here, and putting back null
            // would send every later draw of this frame somewhere that is never shown.
            RenderBuffer colourBefore = Graphics.activeColorBuffer, depthBefore = Graphics.activeDepthBuffer;
            RenderTexture before = RenderTexture.active;
            Matrix4x4 matrix = GUI.matrix;
            bool setMatrix = !matrix.isIdentity;
            Color colour = style.normal.textColor;
            try
            {
                RenderTexture.active = s.Texture;
                GL.Clear(true, true, ShadowClear);
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, w, h, 0f);
                if (setMatrix) GUI.matrix = Matrix4x4.identity;
                style.normal.textColor = Color.black;
                float fx = r.x - Mathf.Floor(r.x), fy = r.y - Mathf.Floor(r.y);
                Label(new Rect(0.5f + fx, 0.5f + fy, r.width, r.height), text, style);
                GL.PopMatrix();
            }
            finally
            {
                style.normal.textColor = colour;
                if (before != null) { RenderTexture.active = before; GL.Viewport(new Rect(0f, 0f, before.width, before.height)); }
                else { Graphics.SetRenderTarget(colourBefore, depthBefore); GL.Viewport(new Rect(0f, 0f, Screen.width, Screen.height)); }
                if (setMatrix) GUI.matrix = matrix;   // after the target: the clip is worked out against the target active now
            }
            s.Text = text; s.Style = style; s.LineW = needW; s.LineH = needH;
            ShadowRenders++;
            LastShadowTexture = s.Texture;
            return s.Texture;
        }

        private static int _weightCurrent = int.MinValue, _weightMax;
        private static string _weightPlain, _weightRed;
        private static int _bearingDegree = -1;
        private static string _bearingCardinal, _bearingText;
        private static string _pinLabelFor, _pinLabelText, _pinLabelLanguage;
        private static int _pinLabelMetres = int.MinValue;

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

        // ---- the hosted widget (the pinned quests, when the quest mod is installed) ------------------------------------------------

        // Widget 4, "Quest Tracker" in the config, kept under its 0.12 keys (the owner's answer, 2026-12-13) so a player's place, size and
        // opacity and the layout presets carry over. Since 0.13.0 VikingOS draws no quest content of its own: what stands in the widget
        // comes from a PROVIDER, a measure and a draw call another component hands in (UI/WidgetHost.cs: the quest mod's QuestingQuestAPI
        // through Quests/QuestApiReader.cs). With no provider, nothing is drawn. VikingOS keeps what is its own: the place, the drag, the
        // corner resize, the snapping, the see-through panel at the player's opacity, and hiding with the HUD.
        internal static Func<float, bool, Vector2> PinnedMeasure { get; set; }
        internal static Action<float, float, float, float, float, bool> PinnedDraw { get; set; }
        internal static Action<Exception> PinnedFault { get; set; }

        private static void DrawQuestTracker()
        {
            Func<float, bool, Vector2> measure = PinnedMeasure;
            Action<float, float, float, float, float, bool> draw = PinnedDraw;
            if (measure == null || draw == null) return;

            bool preview = Layout.LayoutEditor.Active;
            float scale = ScaleOf(QuestTrackerId, Configuration.ConfigManager.hudQuestTrackerScale);
            Vector2 size;
            try { size = measure(scale, preview); }
            catch (Exception ex) { PinnedFault?.Invoke(ex); return; }
            if (!(size.x > 0f) || !(size.y > 0f)) return;

            Rect r = WidgetRect(QuestTrackerId,
                Configuration.ConfigManager.hudQuestTrackerX, Configuration.ConfigManager.hudQuestTrackerY, size.x, size.y);
            HandleInput(QuestTrackerId, ref r,
                Configuration.ConfigManager.hudQuestTrackerX, Configuration.ConfigManager.hudQuestTrackerY,
                Configuration.ConfigManager.hudQuestTrackerScale, size.x / Mathf.Max(0.01f, scale));

            // The see-through panel: the player's own panel colour at the opacity they chose, under the content.
            float opacity = Mathf.Clamp01(Configuration.ConfigManager.hudQuestTrackerOpacity.Value);
            if (opacity > 0.01f)
            {
                Color panel = Configuration.ConfigManager.uiPanelColour != null ? Configuration.ConfigManager.uiPanelColour.Value : new Color(0.075f, 0.065f, 0.051f, 1f);
                GiltFrameTheme.DrawFill(r, new Color(panel.r, panel.g, panel.b, opacity));
                GiltFrameTheme.DrawOutline(r, GiltFrameTheme.Metal(0.20f * opacity + 0.05f), 1f);
            }

            DrawShell(r, scale);

            // The provider's own drawing, its GUI state put back whatever it does.
            Color color = GUI.color, content = GUI.contentColor, background = GUI.backgroundColor;
            Matrix4x4 matrix = GUI.matrix;
            try { draw(r.x, r.y, r.width, r.height, scale, preview); }
            catch (Exception ex) { PinnedFault?.Invoke(ex); }
            finally
            {
                GUI.color = color; GUI.contentColor = content; GUI.backgroundColor = background; GUI.matrix = matrix;
            }
        }

        // One other mod's widget: its measure (a stand-in size while the layout editor is open), VikingOS's place and input and shell,
        // then its draw with the GUI state put back whatever it does. A throw skips the frame; three switch it off (VikingWidgets.Fault).
        private static void DrawRegistered(VikingWidgets.Entry e)
        {
            if (e.Off || e.Shown == null || !e.Shown.Value) return;
            bool preview = Layout.LayoutEditor.Active;
            float scale = ScaleOf(e.Id, e.Size);
            Vector2 size;
            try { size = e.Measure(scale, preview); }
            catch (Exception ex) { VikingWidgets.Fault(e, "measure", ex); return; }
            if (!(size.x > 0f) || !(size.y > 0f)) return;

            Rect r = WidgetRect(e.Id, e.X, e.Y, size.x, size.y);
            HandleInput(e.Id, ref r, e.X, e.Y, e.Size, size.x / Mathf.Max(0.01f, scale));
            DrawShell(r, scale);

            Color color = GUI.color, content = GUI.contentColor, background = GUI.backgroundColor;
            Matrix4x4 matrix = GUI.matrix;
            try { e.Draw(r.x, r.y, r.width, r.height, scale, preview); }
            catch (Exception ex) { VikingWidgets.Fault(e, "draw", ex); }
            finally { GUI.color = color; GUI.contentColor = content; GUI.backgroundColor = background; GUI.matrix = matrix; }
        }

        private static float TextHeight(GUIStyle style) => Mathf.Ceil(Measure(style, "Ag").y);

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
                    // Another mod's widget (VikingWidgets): the edge it declared.
                    if (id >= VikingWidgets.FirstId)
                    {
                        IReadOnlyList<VikingWidgets.Entry> others = VikingWidgets.Entries;
                        for (int i = 0; i < others.Count; i++)
                            if (others[i].Id == id) return others[i].Anchor == "right" ? Anchor.TopRight : others[i].Anchor == "center" || others[i].Anchor == "centre" ? Anchor.TopCentre : Anchor.TopLeft;
                    }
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
:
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
