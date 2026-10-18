using System;
using System.Collections.Generic;
using BepInEx.Logging;
using SharedUI;
using UnityEngine;

namespace BarrkUI.UI
{
    // Theming stage 2: the ornate gilt frame - the same rails, corner flourishes and crests the chat
    // window wears - drawn around the inventory and character screen. The tester's words: the flat gold
    // line was "fine, but it's supposed to be a nice border like the chat box is".
    //
    // THE FRAME IS BUILT FROM THE PANEL BACKGROUNDS, not from InventoryGui's panel RectTransforms. Two
    // earlier versions measured m_player/m_crafting/m_info/m_container directly and both produced frames
    // that did not line up with anything - "borders need to be dynamic, totally miss matched". The reason
    // is that those rects do not bound their own content: in the live dump `Player` is a 570x287 rect with
    // an inventory drawn inside it half as tall again, and AzuExtendedPlayerInventory hangs whole extra
    // boxes off it. A background IMAGE has no such problem - it is the box, at exactly the size it is
    // drawn - so PanelTheme.CollectBackgrounds is the single source of truth for "where the panels are",
    // shared with the class that re-skins them. Frame and fill cannot disagree.
    //
    // ONE FRAME PER CLUSTER, AND NEVER AROUND A HOLE. Boxes close enough that their frames would collide
    // become one frame, so a panel and the strip stacked under it read as the single box they look like.
    // But proximity alone is not enough, and 0.6.2 shipped the proof: merging is TRANSITIVE, so a narrow
    // strip touching both the equipment column and the crafting panel bridged them into one frame with
    // several hundred pixels of open world showing through the middle of it. A merge therefore has to
    // earn its place - the boxes inside a frame must actually FILL it, MinCoverage of it or better - or
    // the two stay separate and wear a frame each. A frame with daylight through it is the failure this
    // whole feature keeps rediscovering, so the rule is stated in one number and tested in one place.
    //
    // SMALL BOXES ARE NOT PANELS, AND THEY DO NOT MOVE THE FRAME. The weight and armour roundels are
    // backgrounds too (woodpanel_flik, ~80x64) and they are ANCHORED OUTSIDE their panel - the dump has
    // Armor at a[(1,0.5)] pos(32,72), i.e. hanging off the right edge. Letting them into the bounds
    // stretched the frame ~70px past the panel on that side and nowhere else, so the rails no longer sat
    // on the box: "the gold still doesnt fit properly around the inventory and character, right now tho
    // we have a gold line where the trim should be". The panel's own themed trim was in the right place
    // and the ornate frame was not, which is exactly what an asymmetric bulge looks like.
    //
    // So anything too small to carry a frame of its own is ignored outright - it neither seeds a cluster
    // nor expands one. The rail may cross a roundel; a frame that hugs the panel is worth that, and the
    // roundels wear their own gilt ring from PanelTheme's badge sprite either way.
    //
    // CUSTOMISED LAYOUTS STAY FRAMED. Only the TRANSFORM LIST is cached; every rect is read fresh from
    // GetWorldCorners each frame. So moving, resizing, scaling or re-flowing a panel with the layout
    // editor carries its frame along with it, live, with nothing to re-sync. (A ROTATED panel gets an
    // upright frame around its rotated bounds - IMGUI has no cheap way to rail a rotated rect, and a
    // rotated inventory is a deliberate act by someone who can see the result.)
    //
    // IMGUI, not uGUI: drawn after every canvas so it wraps the panels without fighting anything for
    // sort order. Trade-off, accepted: the band draws over a uGUI element that crosses it (a carried item
    // icon mid-drag, an oversized tooltip) for as long as the overlap lasts.
    internal static class PanelFrame
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.PanelFrame");

        // A frame needs room for two corner flourishes before it has any straight rail at all; below this
        // it would draw as a knot of ornament rather than a border, so small boxes are left alone.
        private const float MinFrameSide = 170f;

        // How much of a frame the panels inside it have to actually cover before the merge that produced
        // it is allowed. Tuned against the two shapes that matter: two panels of similar height sitting
        // side by side with a gap between them come out around 0.8 and must merge; a short strip bridging
        // to a tall panel comes out around 0.6 and must not. Anything under this is a frame with a hole
        // in it, which is worse than two frames sharing a seam.
        private const float MinCoverage = 0.72f;

        // How much of the panel tree is rescanned, and how often. GetComponentsInChildren over the
        // inventory screen is not something to do twice a frame - OnGUI runs at least Layout then Repaint -
        // but the panels themselves come and go (a chest opening, a tab switching), so it cannot be done
        // once either.
        private const float RescanSeconds = 0.25f;

        private static readonly List<RectTransform> _backgrounds = new List<RectTransform>();
        private static float _nextRescan;

        private static readonly List<Cluster> _clusters = new List<Cluster>();
        private static readonly List<Rect> _frames = new List<Rect>();
        private static int _builtOnFrame = -1;

        private static Rect _playerFrame;
        private static bool _playerFrameKnown;

        private static int _tracedFrameCount = -1;

        // One gilt frame in the making: the rectangle bounding the boxes in it, and how much of that
        // rectangle those boxes cover. Filled is a SUM of areas, so boxes that overlap each other
        // over-count and it is capped at the bounds - an approximation, deliberately, because the
        // alternative is rasterising a coverage mask every frame to answer a question whose threshold is
        // itself a judgement call.
        private struct Cluster
        {
            public Rect Bounds;
            public float Filled;
        }

        // The frame's reach outside the box it wraps, and the daylight two frames need between them
        // before they read as two. Band is an unscaled constant in the shared theme, so these are too.
        //
        // Pad is exactly Band, not Band + slack: DrawFrame lays its rails INSIDE the rect it is given, so
        // a pad of Band puts the rail's inner edge precisely on the panel's own border - the ornate trim
        // lands where the plain gold trim already is, which is what "like the chat box" means. Any slack
        // here is a visible gap between the panel and its frame.
        private static float Pad => GiltFrameTheme.Band;
        private static float Reach => Pad + GiltFrameTheme.Band * 0.5f;

        // The framed rect around the character/inventory column, for anything that wants to dock to it -
        // the item-share box does. Available whether or not the theme is drawing the frames, since docking
        // is not a theming decision.
        public static bool TryGetPlayerFrame(out Rect frame)
        {
            Rebuild();
            frame = _playerFrame;
            return _playerFrameKnown;
        }

        // Every framed rect this frame, so a docked window can pick a side that lands in open space.
        public static IReadOnlyList<Rect> Frames
        {
            get { Rebuild(); return _frames; }
        }

        // Clears the scan cache. Called when a world is left - the RectTransforms belong to that scene.
        public static void ResetSession()
        {
            _backgrounds.Clear();
            _nextRescan = 0f;
            _builtOnFrame = -1;
            _tracedFrameCount = -1;
            _scannedOverlay = null;
            _scannedPanels = -1;
        }

        public static void Draw()
        {
            try
            {
                if (!SessionState.IsLive) return;

                // Two switches, and the frames answer to BOTH: the master "Gold Theme" for anyone who
                // wants the features without the look, and "Gilt Frames" on its own for anyone who wants
                // the frames on vanilla wood. Note this gates DRAWING only - Rebuild still runs for
                // TryGetPlayerFrame, because docking the share box beside the inventory is not a theming
                // decision and must survive the theme being off.
                if (Configuration.ConfigManager.goldTheme != null && !Configuration.ConfigManager.goldTheme.Value) return;
                if (Configuration.ConfigManager.giltFrames != null && !Configuration.ConfigManager.giltFrames.Value) return;

                Rebuild();
                if (_frames.Count == 0) return;

                Configuration.ConfigManager.ApplyTheme();

                // A skinned panel carries its own frame in its picture, so the gilt rails stay off it. Rebuild above still
                // runs, so the share box keeps its dock beside the inventory whether or not anything is drawn. ApplyTheme
                // stays above this line: it runs every frame for the windows drawn after this one.
                if (PanelTheme.UoPanelsDrawn) return;

                for (int i = 0; i < _frames.Count; i++)
                {
                    GiltFrameTheme.DrawFrame(_frames[i]);
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Draw)} failed (non-fatal, inventory frame hidden this frame). Reason: {ex}");
            }
        }

        // ---- geometry ---------------------------------------------------------------------------------

        // Once per frame: OnGUI runs several times per frame and every consumer has to see the same answer
        // within one.
        private static void Rebuild()
        {
            if (_builtOnFrame == Time.frameCount) return;
            _builtOnFrame = Time.frameCount;

            _clusters.Clear();
            _frames.Clear();
            _playerFrameKnown = false;

            InventoryGui gui = InventoryGui.instance;
            if (gui == null || !InventoryGui.IsVisible())
            {
                _backgrounds.Clear();
                _nextRescan = 0f;
                _tracedFrameCount = -1;
                _scannedOverlay = null;
                _scannedPanels = -1;
                return;
            }

            RescanIfDue(gui);

            // While a dialog is up it is the only thing framed (see PanelTheme.CollectBackgrounds), so
            // m_player is not a box on screen and must not claim a frame or seed the fallback below.
            bool overlayUp = PanelTheme.ActiveOverlay(gui) != null;

            // The character column is identified afterwards by asking which cluster contains m_player's
            // own rect - that field is a poor guide to the panel's EXTENT (see the header) but a perfectly
            // good guide to which side of the screen it is on.
            Rect playerRect = default;
            bool havePlayer = !overlayUp && TryGuiRect(gui.m_player, out playerRect);

            for (int i = 0; i < _backgrounds.Count; i++)
            {
                if (!TryGuiRect(_backgrounds[i], out Rect r)) continue;

                // Roundels, badges and sub-strips: too small to frame, and anchored outside their panel,
                // so admitting them here is what pulled the frame off the box. See the header.
                if (r.width < MinFrameSide || r.height < MinFrameSide) continue;

                AddCluster(r);
            }

            // Fallback for a UI whose panels carry no recognisable background - better a frame built from
            // the panel roots than no frame at all. Never while a dialog is up: those panels are behind a
            // darken layer, so this would draw four frames over a screen that is showing one window.
            if (_clusters.Count == 0 && !overlayUp)
            {
                if (TryGuiRect(gui.m_player, out Rect a)) AddCluster(a);
                if (TryGuiRect(gui.m_container, out Rect b)) AddCluster(b);
                if (TryGuiRect(gui.m_info, out Rect c)) AddCluster(c);
                if (TryGuiRect(gui.m_crafting, out Rect d)) AddCluster(d);
            }

            MergeClusters();

            for (int i = 0; i < _clusters.Count; i++)
            {
                Rect c = _clusters[i].Bounds;
                var frame = new Rect(c.x - Pad, c.y - Pad, c.width + Pad * 2f, c.height + Pad * 2f);

                if (frame.width < MinFrameSide || frame.height < MinFrameSide) continue;

                _frames.Add(frame);

                if (havePlayer && !_playerFrameKnown && c.Overlaps(playerRect))
                {
                    _playerFrame = frame;
                    _playerFrameKnown = true;
                }
            }

            // If m_player's own rect matched nothing (a mod may have moved the grid out from under it),
            // dock to the leftmost frame instead - on every layout seen so far that is the character
            // column, and a share box beside the wrong panel still beats no share box.
            if (!_playerFrameKnown && _frames.Count > 0)
            {
                _playerFrame = _frames[0];
                for (int i = 1; i < _frames.Count; i++)
                {
                    if (_frames[i].x < _playerFrame.x) _playerFrame = _frames[i];
                }
                _playerFrameKnown = true;
            }

            TraceIfChanged();
        }

        private static void AddCluster(Rect r)
        {
            _clusters.Add(new Cluster { Bounds = r, Filled = r.width * r.height });
        }

        // What CollectBackgrounds was last answering for. An overlay dialog changes the whole answer rather
        // than adding to it, so the identity of the one that is up is part of the cache key.
        private static RectTransform _scannedOverlay;

        // What the four panel roots were doing when the set was last collected - see PanelsSignature.
        private static int _scannedPanels = -1;

        // ⚠️ VALHEIM DOES NOT DESTROY A PANEL IT CLOSES, IT DEACTIVATES IT, AND THE STALENESS TEST ONLY
        // KNEW ABOUT DESTRUCTION. This is the "borders lag on opening and closing" report, and the delay is
        // exactly RescanSeconds.
        //
        // A chest opening switches m_container on; a chest closing switches it off. Either way every
        // RectTransform in _backgrounds is still a perfectly live object, so the null sweep below finds
        // nothing and the only thing left is the quarter-second timer. For up to a quarter of a second
        // after you open a chest the frame is still wrapped around just the character column; for up to a
        // quarter of a second after you close one it is still wrapped around a box that is not on screen.
        // Then it jumps. That is a frame arriving late and in the wrong place, which is the one failure
        // this whole file exists to prevent - and it was being caused by the cache rather than the merge.
        //
        // So the set is now keyed on WHAT IS ON SCREEN as well as on what is alive. Both tests are kept and
        // neither is redundant: the null sweep catches an object genuinely destroyed under us (a tab switch
        // rebuilding its contents), the signature catches the far commoner case of one being switched off.
        // The timer stays as the backstop for everything neither of them can see - a sub-box appearing
        // inside a panel that was already active, another mod hanging a box off the inventory.
        private static void RescanIfDue(InventoryGui gui)
        {
            RectTransform overlay = PanelTheme.ActiveOverlay(gui);
            int panels = PanelsSignature(gui);

            // An opening or closing dialog replaces the entire background set, and the old set is still
            // perfectly alive - no null appears for the check below to catch. Without this the inventory's
            // frames stay drawn over the Compendium for up to a quarter of a second every time it opens,
            // which is long enough to see and exactly what it looks like when a frame is wrong.
            bool stale = _scannedOverlay != overlay
                         || _scannedPanels != panels
                         || _backgrounds.Count == 0
                         || Time.unscaledTime >= _nextRescan;

            if (!stale)
            {
                for (int i = 0; i < _backgrounds.Count; i++)
                {
                    // Two different questions, and the second is the one that was missing: has this been
                    // destroyed (Unity's == null overload), and is it still a box on screen. A background
                    // that has been switched off inside a root that is still active - the crafting panel's
                    // upgrade box, a container's own sub-strip - shows up here and nowhere else.
                    RectTransform rt = _backgrounds[i];
                    if (rt == null || !rt.gameObject.activeInHierarchy) { stale = true; break; }
                }
            }

            if (!stale) return;

            _nextRescan = Time.unscaledTime + RescanSeconds;
            _scannedOverlay = overlay;
            _scannedPanels = panels;
            PanelTheme.CollectBackgrounds(gui, _backgrounds);
        }

        // Which of the four panels are on screen right now, as one int. Deliberately the ROOTS rather than
        // the backgrounds: this has to be answerable without walking anything, because it is asked on every
        // frame in order to decide whether the walk is needed at all.
        private static int PanelsSignature(InventoryGui gui)
        {
            int bits = 0;
            if (IsUp(gui.m_player)) bits |= 1;
            if (IsUp(gui.m_crafting)) bits |= 2;
            if (IsUp(gui.m_info)) bits |= 4;
            if (IsUp(gui.m_container)) bits |= 8;
            return bits;
        }

        private static bool IsUp(RectTransform rt)
        {
            return rt != null && rt.gameObject.activeInHierarchy;
        }

        private static readonly Vector3[] _corners = new Vector3[4];

        private static bool TryGuiRect(RectTransform rt, out Rect gui)
        {
            gui = default;
            if (rt == null || !rt.gameObject.activeInHierarchy) return false;

            // Overlay-canvas world corners ARE screen pixels, bottom-left origin; IMGUI wants top-left.
            // Read fresh every frame, which is what makes a customised layout keep its frame.
            rt.GetWorldCorners(_corners);
            gui = new Rect(
                _corners[0].x,
                Screen.height - _corners[2].y,
                _corners[2].x - _corners[0].x,
                _corners[2].y - _corners[0].y);

            if (gui.width <= 1f || gui.height <= 1f) return false;

            // A full-screen image is a backdrop, not a panel - framing it would put the rails round the
            // monitor, which is precisely the failure this rewrite exists to undo.
            return gui.width < Screen.width * 0.95f || gui.height < Screen.height * 0.95f;
        }

        // Greedy, best-pair-first, to a fixed point.
        //
        // BEST PAIR RATHER THAN FIRST PAIR because the coverage gate makes merging order-dependent: a
        // marginal merge taken early can lock two boxes into a shape that then refuses the merge that
        // actually mattered. Taking the most-justified pair available each round removes that, and with a
        // few dozen rects the extra scan costs nothing.
        //
        // OVERLAPPING BOXES ALWAYS MERGE, coverage or not. There is no way to draw two frames through
        // each other and have them read as two windows, so where the boxes genuinely intersect the
        // question is not whether to merge but which frame to skip - and merging is the honest answer.
        private static void MergeClusters()
        {
            while (true)
            {
                int bestI = -1;
                int bestJ = -1;
                float bestScore = -1f;
                Cluster bestMerged = default;

                for (int i = 0; i < _clusters.Count; i++)
                {
                    for (int j = i + 1; j < _clusters.Count; j++)
                    {
                        Rect a = _clusters[i].Bounds;
                        Rect b = _clusters[j].Bounds;

                        // Far enough apart to wear a frame each: nothing to decide.
                        if (!Inflate(a, Reach).Overlaps(Inflate(b, Reach))) continue;

                        Rect bounds = Union(a, b);
                        float area = Mathf.Max(1f, bounds.width * bounds.height);
                        float filled = Mathf.Min(_clusters[i].Filled + _clusters[j].Filled, area);

                        bool forced = a.Overlaps(b);
                        float coverage = filled / area;

                        if (!forced && coverage < MinCoverage) continue;

                        float score = forced ? 2f : coverage;
                        if (score <= bestScore) continue;

                        bestI = i;
                        bestJ = j;
                        bestScore = score;
                        bestMerged = new Cluster { Bounds = bounds, Filled = filled };
                    }
                }

                if (bestI < 0) return;

                _clusters[bestI] = bestMerged;
                _clusters.RemoveAt(bestJ);
            }
        }

        private static Rect Inflate(Rect r, float by)
        {
            return new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);
        }

        private static Rect Union(Rect a, Rect b)
        {
            float xMin = Mathf.Min(a.xMin, b.xMin);
            float yMin = Mathf.Min(a.yMin, b.yMin);
            float xMax = Mathf.Max(a.xMax, b.xMax);
            float yMax = Mathf.Max(a.yMax, b.yMax);
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        // THE FRAME IS NEVER CLAMPED TO THE SCREEN, and that is a deliberate reversal.
        //
        // Clamping was added so a panel flush against an edge could not have that whole rail drawn off
        // screen. What it actually did was move the rail INWARDS, into the panel - which is the "doesn't
        // fit" complaint in its purest form. The live trace made it plain: the character panel sits at
        // y=-15 with the clamp at y=12, so its top rail was drawn 45px down inside the panel, slicing
        // across the content it was supposed to border. Both panels on that screen were doing it.
        //
        // A frame belongs to its panel. If the player has pushed a panel half off the top of the screen,
        // half its frame goes with it - that reads as a window running off the edge, which is what it is.
        // A rail through the middle of a panel reads as a bug, because it is one.

        // What the merge actually decided, once, whenever it changes. Every previous round of this bug was
        // diagnosed from a screenshot and a tape measure; a line in the log that says how many boxes went
        // in, how many frames came out and where they are turns the next round into a paste instead of an
        // argument. Gated on Debug Logging like every other trace.
        private static void TraceIfChanged()
        {
            // Keyed on the whole SHAPE, not just the count. Keying on the count alone was a mistake: a
            // panel opening and merging into an existing cluster leaves the count unchanged, so the log
            // could not distinguish "the crafting panel produced no frame" from "the crafting panel joined
            // one" - which is precisely the question that was open.
            int shape = _frames.Count * 397 ^ _backgrounds.Count;
            for (int i = 0; i < _frames.Count; i++)
            {
                Rect f = _frames[i];
                shape = shape * 31 ^ Mathf.RoundToInt(f.x) * 7 ^ Mathf.RoundToInt(f.y) * 13
                        ^ Mathf.RoundToInt(f.width) * 17 ^ Mathf.RoundToInt(f.height) * 23;
            }

            if (shape == _tracedFrameCount) return;
            _tracedFrameCount = shape;

            InventoryGui gui = InventoryGui.instance;

            Diagnostics.Trace(() =>
            {
                var sb = new System.Text.StringBuilder();
                sb.Append($"panel frame: {_backgrounds.Count} background(s) -> {_clusters.Count} cluster(s) -> {_frames.Count} frame(s)");
                sb.Append(PanelTheme.DescribeBackgrounds(gui));
                for (int i = 0; i < _frames.Count; i++)
                {
                    Rect f = _frames[i];
                    sb.Append($"\n  frame {i}: x{f.x:0} y{f.y:0} w{f.width:0} h{f.height:0}");
                }
                for (int i = 0; i < _clusters.Count; i++)
                {
                    Rect b = _clusters[i].Bounds;
                    float area = Mathf.Max(1f, b.width * b.height);
                    sb.Append($"\n  cluster {i}: x{b.x:0} y{b.y:0} w{b.width:0} h{b.height:0} coverage {_clusters[i].Filled / area:0.00}");
                }
                return sb.ToString();
            });
        }
    }
}
