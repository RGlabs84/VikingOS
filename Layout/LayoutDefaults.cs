using System;
using System.IO;
using BepInEx.Configuration;
using BepInEx.Logging;
using SharedUI;
using UnityEngine;

namespace BarrkUI.Layout
{
    // THE SHIPPED DEFAULT ARRANGEMENT: what the screen looks like the first time VikingOS runs, before the
    // player has moved anything.
    //
    // Asked for as *"a better base layout that all the pieces are actually in line with each other"*, and
    // standing since 0.8.0 as "the shipping default is still owed". Until 0.9.4 there was no such thing:
    // each of VikingOS's own widgets carried a hand-picked pair of screen fractions bound in ConfigManager
    // - the clock at 0.45, the compass at 0.395, the weight meter at 0.86 - chosen one at a time, months
    // apart, with no relationship between them. Two of those numbers being different is precisely why the
    // clock and the compass never sat on the same line.
    //
    // ⚠️ THE DEFAULTS COULD NOT HAVE BEEN FIXED BY PICKING BETTER NUMBERS, and that is the part worth
    // understanding before touching this. Every box in HudWidgets is MEASURED from the text inside it, so
    // the clock, the compass and the weight meter are three different widths - and three different widths
    // again the moment UI Text Scale, any of the seven size deltas, or Compass Pin Size changes. A fraction
    // that named the box's top-left corner therefore could not express "line these two up": whatever pair
    // of numbers made them agree at one text size disagreed at the next. HudWidgets now hangs each widget
    // from a declared ANCHOR POINT instead (see the note there), which is what makes an arrangement
    // something that can be stated at all. This file is only the arrangement; that file is the mechanism.
    //
    // TWO SOURCES, AND THE PLAYER'S WINS. `presets/Default.json` - an ordinary preset, saved from the F10
    // menu like any other - is loaded in preference to anything built in. That is the answer to the
    // standing ask in its original form: arrange the screen in game, save it as "Default", and it IS the
    // shipped layout, with no code change and no rebuild. The built-in arrangement below is the fallback
    // for everyone who has not done that, which is everyone on their first run.
    //
    // WHAT IT DOES NOT TOUCH: Valheim's own elements. A first run does not rearrange the game's HUD.
    // Moving somebody's health bar because they installed a mod is a bug report however good the
    // arrangement is, and a preset - which a player chooses, by name, having read what it is - is the right
    // vehicle for an opinion that large. So the built-in default arranges VikingOS's own furniture and
    // nothing else, while `presets/Default.json` can carry the whole screen because somebody meant it to.
    internal static class LayoutDefaults
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.LayoutDefaults");

        // The preset name that overrides the built-in arrangement. Matched case-insensitively by
        // LayoutPresets.Exists, so "default.json" works too.
        public const string OverridePresetName = "Default";

        // Bumped when the built-in arrangement CHANGES in a way that should reach players who already took
        // the previous one untouched. It is not a file format version and it is not a mod version: it is
        // "how many times has this arrangement been rewritten". Raising it re-arranges only the screens
        // that are still exactly as this file left them - see WasUntouched.
        private const int CurrentGeneration = 1;

        // ---- measurements ------------------------------------------------------------------------------
        //
        // The arrangement is computed from the boxes as they actually measure THIS session, at this text
        // size, with this many pin icons on the compass - never from remembered pixel sizes. That is the
        // same rule HudWidgets' own header states, for the same reason, and it is why the placement runs on
        // the first drawn frame rather than at plugin load: a box's size is not knowable until the styles
        // it is drawn with exist.
        private struct Box
        {
            public float W;
            public float H;
            public int Frame;
        }

        private static Box _clock;
        private static Box _weight;
        private static Box _compass;

        public static void Measured(int widgetId, float w, float h)
        {
            var box = new Box { W = w, H = h, Frame = Time.frameCount };

            if (widgetId == UI.HudWidgets.ClockId) _clock = box;
            else if (widgetId == UI.HudWidgets.WeightId) _weight = box;
            else if (widgetId == UI.HudWidgets.CompassId) _compass = box;
        }

        private static bool Fresh(Box box)
        {
            // Two frames of grace, the same as the emoji watchdog and the chrome stamp: OnGUI runs several
            // times per frame and is not guaranteed to have run between two consecutive Updates.
            return box.Frame > 0 && Time.frameCount - box.Frame <= 2;
        }

        // ---- the one-shot ------------------------------------------------------------------------------

        private static bool _ranThisSession;

        // Called from HudWidgets.Draw, after the widgets have measured themselves and before anything else
        // can want their positions. Cheap enough to call every frame: the first line answers it.
        public static void ApplyIfDue()
        {
            try
            {
                ConfigEntry<int> generation = Configuration.ConfigManager.layoutDefaultsGeneration;
                if (generation == null || generation.Value >= CurrentGeneration) return;
                if (_ranThisSession) return;

                // A player-authored Default preset answers the whole question and needs no measurements -
                // it carries its own widget positions in its settings block.
                if (LayoutPresets.Exists(OverridePresetName))
                {
                    _ranThisSession = true;

                    if (LayoutPresets.Load(OverridePresetName, out string message, english: true))   // the message only goes to the log
                    {
                        generation.Value = CurrentGeneration;
                        Diagnostics.Health("Default layout", true, $"applied the \"{OverridePresetName}\" preset on first run - {message}");
                    }
                    else
                    {
                        // Deliberately NOT recording the generation: a preset that failed to load is a
                        // problem the player can fix (repair the file, or delete it and take the built-in),
                        // and marking the default as done would hide it behind a config edit.
                        Diagnostics.Health("Default layout", false,
                            $"the \"{OverridePresetName}\" preset could not be applied, so the screen is unarranged. {message}");
                        GaveUpThisSession = true;
                    }

                    return;
                }

                // Everything below needs measured boxes, and only an ENABLED widget ever measures itself.
                // A widget switched off has nothing to line up and nothing to convert.
                bool wantClock = Enabled(Configuration.ConfigManager.hudClock);
                bool wantWeight = Enabled(Configuration.ConfigManager.hudWeight);
                bool wantCompass = Enabled(Configuration.ConfigManager.hudCompass);

                if (!wantClock && !wantWeight && !wantCompass)
                {
                    // Nothing on screen to arrange, and nothing will be until a switch is flipped - at which
                    // point that widget draws at its bound default, which is where it has always drawn.
                    // Record and stop, or this would re-ask on every frame of every session forever.
                    _ranThisSession = true;
                    generation.Value = CurrentGeneration;
                    return;
                }

                if (wantClock && !Fresh(_clock)) return;
                if (wantWeight && !Fresh(_weight)) return;
                if (wantCompass && !Fresh(_compass)) return;

                _ranThisSession = true;

                // Asked for by name (Reapply) beats "do not disturb what the player placed" - see Reapply.
                bool arrange = _forceArrange || WasUntouched();
                _forceArrange = false;

                if (arrange) Arrange(wantClock, wantWeight, wantCompass);
                else Convert(wantClock, wantWeight, wantCompass);

                generation.Value = CurrentGeneration;
            }
            catch (Exception ex)
            {
                // Never retried and never fatal: a half-applied arrangement is worse than none, and the
                // widgets all have working bound defaults to fall back on.
                _ranThisSession = true;
                GaveUpThisSession = true;
                Log.LogError($"{nameof(ApplyIfDue)} failed (non-fatal, the widgets keep their bound default positions). Reason: {ex}");
            }
        }

        // ---- has the player already placed these? ------------------------------------------------------

        // ⚠️ AN UPGRADE MUST NOT REARRANGE A SCREEN SOMEBODY HAS ALREADY ARRANGED, and this is the test that
        // stops it. Generation 0 means two quite different things - "brand new install" and "installed
        // since before 0.9.4" - and only the first of them is allowed to be moved.
        //
        // ⚠️ THESE ARE LITERALS, AND ConfigEntry.DefaultValue CANNOT BE USED HERE. It is the obvious way to
        // write this and it is wrong, because these six entries are not bound with a constant: they are
        // bound through ConfigManager.Legacy(), which returns THE PLAYER'S OWN SAVED VALUE out of the
        // pre-0.9.0 "10 - Window Positions" section when one is present. On a profile making that jump,
        // entry.DefaultValue IS the position they carefully chose - so asking "is this still at its
        // default" would answer yes about a screen somebody had arranged, and this file would helpfully
        // throw it away. Narrow window, since the migration only fires once, and exactly the kind of thing
        // that is found by a player rather than by a compiler.
        //
        // So: the values VikingOS actually SHIPPED with before 0.9.4, spelled out. If ConfigManager's
        // defaults are ever retuned these must move with them - which is why they are here, named, in one
        // place, rather than inlined into a comparison.
        private const float ShippedClockX = 0.45f;
        private const float ShippedClockY = 0.005f;
        private const float ShippedWeightX = 0.86f;
        private const float ShippedWeightY = 0.72f;
        private const float ShippedCompassX = 0.395f;
        private const float ShippedCompassY = 0.078f;

        private static bool WasUntouched()
        {
            return At(Configuration.ConfigManager.hudClockX, ShippedClockX)
                   && At(Configuration.ConfigManager.hudClockY, ShippedClockY)
                   && At(Configuration.ConfigManager.hudWeightX, ShippedWeightX)
                   && At(Configuration.ConfigManager.hudWeightY, ShippedWeightY)
                   && At(Configuration.ConfigManager.hudCompassX, ShippedCompassX)
                   && At(Configuration.ConfigManager.hudCompassY, ShippedCompassY);
        }

        private static bool At(ConfigEntry<float> entry, float shipped)
        {
            // A missing entry cannot argue either way, and treating it as untouched is the branch that does
            // not move anything the player owns.
            if (entry == null) return true;

            // Approximately: BepInEx round-trips these through the .cfg as text, so a value that was never
            // touched can come back a float parse away from the literal it was bound with.
            return Mathf.Abs(entry.Value - shipped) < 0.0005f;
        }

        // ---- the built-in arrangement ------------------------------------------------------------------

        // The margin every piece of VikingOS furniture sits on, in pixels, and it is deliberately the SAME
        // number the chat window's shared frame uses for its own padding (ChatOverhaulWindow.DrawDocked).
        // That is what makes the HUD widgets and the chat frame read as furniture from one set rather than
        // as three mods that happened to be installed together: they stand off the screen edge by the same
        // distance, measured the same way, at any resolution.
        private static float Margin => GiltFrameTheme.Band + 4f;

        // What the clock and the compass measure at the default text size, in pixels (read from the 1920x1080 test run: the clock
        // about 170 x 75, the compass about 245 x 90). Used only for a widget that is switched off and so has not measured itself.
        private const float FallbackClockW = 175f, FallbackClockH = 78f, FallbackCompassW = 250f, FallbackCompassH = 92f;

        // Between the clock and the compass. Small on purpose - they are one stack, not two widgets that
        // happen to be near each other.
        private static float Gutter => 6f;

        private static void Arrange(bool wantClock, bool wantWeight, bool wantCompass)
        {
            float w = Mathf.Max(1f, Screen.width);

            // ⚠️ EVERY WIDGET IS PLACED, INCLUDING THE ONES THAT ARE SWITCHED OFF. Placing only what is on
            // screen looks right and is a trap: this runs once, records that it has run, and never comes
            // back - so a compass switched on next week would arrive at the position picked for it in 2026
            // and land on top of the clock, on a screen the player had been told was arranged. A widget's
            // home does not depend on whether it is currently being drawn.
            //
            // Only the vertical STACKING needs a measurement, which is the one thing a switched-off widget
            // cannot give us. Everything horizontal is free: an anchor fraction of 0.5 is the centre of the
            // screen whatever the box turns out to be, which is exactly the property that made anchors
            // worth adding.

            // THE CLOCK AND THE COMPASS SIT SIDE BY SIDE IN THE BOTTOM RIGHT CORNER (owner, 2026-12-11, on the review page for 0.12.0:
            // "move the clock and compass out of the way, default them to the bottom side-by-side in right corner"). Until then they
            // stood top-centre, and in the open inventory they lay over the third column of the Hall of Arms panel.
            //
            // They are still anchored top-CENTRE in HudWidgets, and that is not changed here: a stored fraction means "the point the
            // box hangs from", and changing the anchor would move every screen that has already been arranged. So the corner is
            // worked out from the measured widths instead: the compass against the right margin, the clock a gutter to its left, and
            // both bottoms on the one line a margin up from the bottom edge. A widget that is switched off has no measurement; it is
            // given the width and height the box measures at the default text size, only so that it is parked beside its neighbour
            // and not through it (it is placed again, by this same code, if the player asks for the default arrangement).
            PlaceCorner();

            // The weight meter is anchored top-RIGHT, so this is its right edge standing off the screen edge by the same margin.
            // Its height is where the old default put it (0.72, well above the corner the other two now take).
            Set(Configuration.ConfigManager.hudWeightX, (w - Margin) / w);
            Set(Configuration.ConfigManager.hudWeightY, 0.72f);

            Diagnostics.Health("Default layout", true,
                $"first run - VikingOS's own widgets arranged on a {Margin:0}px margin, clock and compass side by side in the bottom right corner");
        }

        // The clock and the compass in the bottom right corner, from the measured widths (see Arrange for why). Sets only these two.
        private static void PlaceCorner()
        {
            float h = Mathf.Max(1f, Screen.height);
            float w = Mathf.Max(1f, Screen.width);
            float right = w - Margin;
            float compassW = _compass.W > 0f ? _compass.W : FallbackCompassW;
            float compassH = _compass.H > 0f ? _compass.H : FallbackCompassH;
            float clockW = _clock.W > 0f ? _clock.W : FallbackClockW;
            float clockH = _clock.H > 0f ? _clock.H : FallbackClockH;

            Set(Configuration.ConfigManager.hudCompassX, (right - compassW * 0.5f) / w);
            Set(Configuration.ConfigManager.hudCompassY, (h - Margin - compassH) / h);
            Set(Configuration.ConfigManager.hudClockX, (right - compassW - Gutter - clockW * 0.5f) / w);
            Set(Configuration.ConfigManager.hudClockY, (h - Margin - clockH) / h);
        }

        // Set only when the move threw, so a failure is not retried every frame; success is guarded by the setting itself.
        private static bool _cornerTried;

        // ONE TIME, FOR EVERY PROFILE (owner, 2026-12-11, after reading the review page for 0.12.0: "make sure the compass and clock
        // default there for everyone from now on"): moves the clock and the compass into the bottom right corner on a profile that was
        // arranged before, and records that it has, so a player who then puts them somewhere else is never moved again.
        // A fresh profile gets there through Arrange; a profile of an earlier version waits for its own first-run pass (generation) and
        // for the two boxes to have measured themselves, then lands here. The weight meter and everything else stay where they are.
        public static void ApplyCornerIfDue()
        {
            try
            {
                ConfigEntry<bool> done = Configuration.ConfigManager.hudCornerApplied;
                if (done == null || done.Value || _cornerTried) return;

                ConfigEntry<int> generation = Configuration.ConfigManager.layoutDefaultsGeneration;
                if (generation == null || generation.Value < CurrentGeneration) return;   // the first-run pass goes first

                if (Enabled(Configuration.ConfigManager.hudClock) && !Fresh(_clock)) return;
                if (Enabled(Configuration.ConfigManager.hudCompass) && !Fresh(_compass)) return;

                PlaceCorner();
                done.Value = true;   // the setting is the guard: it is true from here on, so this runs once, and again only if a player sets it back
                Diagnostics.Health("Default layout", true, "the clock and the compass moved once to the bottom right corner (VikingOS 0.12.0); move them where you like and they stay");
            }
            catch (Exception ex)
            {
                _cornerTried = true;   // never retried, never fatal: the widgets stay where they are
                Log.LogError($"{nameof(ApplyCornerIfDue)} failed (non-fatal, the clock and the compass stay where they are). Reason: {ex}");
            }
        }

        // ---- carrying an existing screen across the anchor change --------------------------------------

        // For everyone upgrading from 0.9.2 or earlier, whose stored fractions mean the box's TOP-LEFT
        // CORNER because that is what they meant when they were written. Read back under the new anchors
        // they would move each widget half a box to the left (or a whole box, for the weight meter) the
        // first time they drew - which is a mod that moved your things because you updated it.
        //
        // So the numbers are converted rather than the meaning being changed under them: the same pixel
        // position, expressed as the anchor point instead of the corner. Nothing visibly moves, and from
        // then on the widget grows about the point the player actually left it on.
        // A widget that is switched OFF is deliberately left alone here, and cannot be otherwise: converting
        // it exactly needs its measured width, and a box that is not being drawn has not got one. The cost
        // is that switching it on afterwards shows it half a box (or a whole box, for the weight meter) from
        // where its old number said - once, on a widget the player had turned off and can drag. Guessing a
        // width to avoid that would be trading a visible one-time nudge for a wrong number written to disk.
        private static void Convert(bool wantClock, bool wantWeight, bool wantCompass)
        {
            float w = Mathf.Max(1f, Screen.width);
            int done = 0;

            if (wantClock && Shift(Configuration.ConfigManager.hudClockX, _clock.W * 0.5f, w)) done++;
            if (wantCompass && Shift(Configuration.ConfigManager.hudCompassX, _compass.W * 0.5f, w)) done++;
            if (wantWeight && Shift(Configuration.ConfigManager.hudWeightX, _weight.W, w)) done++;

            Diagnostics.Health("Default layout", true,
                $"an existing arrangement was found and kept - {done} widget position(s) re-expressed against their new anchors, none moved");
        }

        private static bool Shift(ConfigEntry<float> entry, float insetPixels, float screenWidth)
        {
            if (entry == null) return false;

            float left = Mathf.Clamp01(entry.Value) * screenWidth;
            Set(entry, Mathf.Clamp01((left + insetPixels) / screenWidth));
            return true;
        }

        // Whether this profile's first-run measurements have happened: the built-in arrangement was placed, or the existing
        // positions converted, in world. A named layout waits for this before it touches the HUD, because its positions are
        // already in the anchored form and the converter would shift them a second time.
        public static bool Settled =>
            Configuration.ConfigManager.layoutDefaultsGeneration != null
            && Configuration.ConfigManager.layoutDefaultsGeneration.Value >= CurrentGeneration;

        // True when this session's first-run measurement was abandoned (a Default preset that would not load, or an exception), so
        // the generation was never recorded and Settled will not become true this session. A named layout then applies at once.
        public static bool GaveUpThisSession { get; private set; }

        // Records the generation after a named layout has been applied: the layout's positions are already in the form this build
        // writes, so the next pass must neither convert nor arrange them. Used by ShippedLayout.ApplyNow.
        public static void SettleForLayout()
        {
            ConfigEntry<int> generation = Configuration.ConfigManager.layoutDefaultsGeneration;
            if (generation != null && generation.Value < CurrentGeneration) generation.Value = CurrentGeneration;
        }

        // ---- putting the built-in arrangement back ------------------------------------------------------

        // The way back, for a player who has moved things and wants the shipped screen again. Clears the
        // generation so the next drawn frame re-runs the whole thing from the top - including the
        // `presets/Default.json` check, because "the default" means whatever is currently shipping as the
        // default, not whichever branch happened to run last time.
        //
        // Note this deliberately runs the ARRANGE path rather than the convert path: it is being asked for
        // by name, so "do not move anything the player placed" is exactly the wrong instinct.
        public static void Reapply()
        {
            _ranThisSession = false;
            _forceArrange = true;

            if (Configuration.ConfigManager.layoutDefaultsGeneration != null)
            {
                Configuration.ConfigManager.layoutDefaultsGeneration.Value = 0;
            }
        }

        private static bool _forceArrange;

        // ---- odds and ends ------------------------------------------------------------------------------

        private static bool Enabled(ConfigEntry<bool> entry)
        {
            return entry != null && entry.Value;
        }

        // ConfigEntry's setter writes the whole .cfg to disk, so this is only ever reached from the one-shot
        // above - never from a draw path, and never per frame. Skipping a write that would not change
        // anything keeps a re-run from touching the file at all.
        private static void Set(ConfigEntry<float> entry, float value)
        {
            if (entry == null) return;
            if (Mathf.Abs(entry.Value - value) < 0.0001f) return;

            entry.Value = value;
        }

        // Whether the presets folder even exists yet, for the health line the menu shows. Cheap and only
        // asked when something is about to be said about it.
        public static bool OverridePresetPresent()
        {
            try
            {
                return Directory.Exists(LayoutPresets.Folder) && LayoutPresets.Exists(OverridePresetName);
            }
            catch
            {
                return false;
            }
        }
    }
}
