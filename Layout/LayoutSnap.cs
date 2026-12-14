using System;
using System.Collections.Generic;
using SharedUI;
using UnityEngine;
using BarrkUI.Configuration;

namespace BarrkUI.Layout
{
    // Everything that decides where a dragged box wants to come to rest, in one place.
    //
    // WHY THIS IS ITS OWN FILE. Until 0.9.2 snapping lived inside LayoutEditor and was reachable from
    // exactly one gesture - moving a vanilla element. Three others on the same screen had none of it:
    // resizing by a corner grip, and dragging the clock, the weight meter or the compass. So half the
    // things a player arranges snapped and the other half did not, with nothing on screen to explain the
    // difference. Snapping that works everywhere is a different feature from snapping that works once.
    //
    // WHAT COUNTS AS A GUIDE. The screen's centre and its four edges, the edges and centres of every
    // top-level element and group currently on screen, and VikingOS's own HUD widgets. Deliberately NOT
    // every element: at Element Depth 3 there are individual glyphs and bar fills registered, and a guide
    // on each of those makes everywhere a snap point, which is indistinguishable from nowhere being one.
    //
    // GUIDES ARE GATHERED ONCE, AT THE START OF THE GESTURE, and that is not an optimisation. They are
    // where things WERE, which is what the player is aligning to; a guide that tracked a reflowing element
    // mid-drag would be aiming at a moving target. It is also why every gesture that uses this measures
    // its travel from the START of the drag rather than frame to frame - a per-frame delta pipeline feeds
    // each frame's snap correction into the next frame's input and the element fights the guide.
    internal static class LayoutSnap
    {
        private static readonly List<float> _guidesX = new List<float>();
        private static readonly List<float> _guidesY = new List<float>();

        // The guide actually matched this frame, for drawing. NaN means none.
        private static float _shownX = float.NaN;
        private static float _shownY = float.NaN;

        public static float Distance =>
            ConfigManager.layoutSnapDistance != null ? ConfigManager.layoutSnapDistance.Value : 8f;

        // Ctrl (or Alt) suspends snapping for the length of one gesture, for the times you genuinely do
        // want two pixels off centre. Ctrl is the FREEFORM key, asked for by name once Shift took over
        // section-grabbing ("need more of a freeform button... what if we use ctrl?", 2026-08-14); Alt
        // stays as an alias because it has meant this since 0.9.2 and costs nothing to keep. Checked per
        // event rather than latched, so letting go mid-drag brings the guides back.
        public static bool Wanted(Event e)
        {
            if (ConfigManager.layoutSnap != null && !ConfigManager.layoutSnap.Value) return false;
            return e == null || !(e.alt || e.control);
        }

        // ---- VikingOS's own widgets --------------------------------------------------------------------
        //
        // The clock, the weight meter and the compass are IMGUI rectangles, not RectTransforms, so they can
        // never appear in LayoutEngine.Targets - but they are boxes on the same screen and lining a vanilla
        // panel up with one is exactly the kind of thing this feature is for. They publish their rects each
        // time they draw.
        //
        // DOUBLE BUFFERED, and it has to be. The publisher clears at the top of its own draw pass rather
        // than on a frame counter, because OnGUI runs several times per frame (Layout and Repaint are
        // separate events) and a frame-stamped clear would let the second pass stack a duplicate of
        // everything the first one registered. But a widget also handles its own MOUSE DOWN as it draws,
        // and it draws before the widgets below it in the pass - so a gesture that started mid-pass and
        // read the working list would see only the widgets that happened to come before it.
        //
        // Guides therefore read the last COMPLETE pass. One pass stale is nothing here: a snap reference
        // is a box that was on screen a sixtieth of a second ago, and the whole design already gathers
        // guides from where things WERE.
        private static readonly List<Rect> _widgets = new List<Rect>();
        private static readonly List<Rect> _widgetsBuilding = new List<Rect>();

        public static void BeginWidgetRects()
        {
            // By index, not AddRange: .NET Framework's List.InsertRange copies through a new temporary array (0.13.0, D3.6).
            _widgets.Clear();
            for (int i = 0; i < _widgetsBuilding.Count; i++) _widgets.Add(_widgetsBuilding[i]);
            _widgetsBuilding.Clear();
        }

        public static void RegisterWidgetRect(Rect r)
        {
            if (r.width > 1f && r.height > 1f) _widgetsBuilding.Add(r);
        }

        // ---- building ----------------------------------------------------------------------------------

        // `exclude` is the element being dragged, or null when the thing being dragged is not a layout
        // element at all (a HUD widget). `excludeRect` drops one published widget rect - a widget must not
        // be its own reference, or it snaps to where it already is and cannot be moved a few pixels.
        public static void Build(LayoutTarget exclude, Rect? excludeRect)
        {
            _guidesX.Clear();
            _guidesY.Clear();
            _shownX = float.NaN;
            _shownY = float.NaN;

            _guidesX.Add(Screen.width * 0.5f);
            _guidesX.Add(0f);
            _guidesX.Add(Screen.width);
            _guidesY.Add(Screen.height * 0.5f);
            _guidesY.Add(0f);
            _guidesY.Add(Screen.height);

            foreach (LayoutTarget t in LayoutEngine.Targets)
            {
                if (t == exclude) continue;

                // Only the things a player thinks of as units. And nothing from the dragged element's own
                // subtree, or its own parent chain: both move WITH the drag, so neither can be a reference.
                if (t.Depth != 0 && !t.IsGroup) continue;

                if (exclude != null)
                {
                    if (t.Id.StartsWith(exclude.Id + "/", StringComparison.Ordinal)) continue;
                    if (exclude.Id.StartsWith(t.Id + "/", StringComparison.Ordinal)) continue;
                }

                if (!LayoutEngine.TryGetScreenRect(t, out Rect screenRect, out _)) continue;

                // GetWorldCorners measures y up from the bottom of the screen; IMGUI measures it down from
                // the top. Flipped here so everything downstream is in one consistent space.
                Add(new Rect(screenRect.x, Screen.height - screenRect.yMax, screenRect.width, screenRect.height));
            }

            for (int i = 0; i < _widgets.Count; i++)
            {
                Rect w = _widgets[i];
                if (excludeRect.HasValue && SameBox(w, excludeRect.Value)) continue;
                Add(w);
            }
        }

        // Two rects that are the same box to within a pixel. Used rather than reference identity because a
        // widget publishes a fresh Rect value every pass and the caller is holding last pass's copy.
        private static bool SameBox(Rect a, Rect b)
        {
            return Mathf.Abs(a.x - b.x) < 1f && Mathf.Abs(a.y - b.y) < 1f
                   && Mathf.Abs(a.width - b.width) < 1f && Mathf.Abs(a.height - b.height) < 1f;
        }

        private static void Add(Rect r)
        {
            _guidesX.Add(r.xMin);
            _guidesX.Add(r.center.x);
            _guidesX.Add(r.xMax);
            _guidesY.Add(r.yMin);
            _guidesY.Add(r.center.y);
            _guidesY.Add(r.yMax);
        }

        public static void Clear()
        {
            _shownX = float.NaN;
            _shownY = float.NaN;
        }

        // ---- applying ----------------------------------------------------------------------------------

        // The correction that puts a whole box on the nearest guides. `wouldBe` is where the box would land
        // with no snapping at all; the returned vector is added to the travel.
        public static Vector2 ForBox(Rect wouldBe)
        {
            _shownX = float.NaN;
            _shownY = float.NaN;

            return new Vector2(
                Axis(_guidesX, wouldBe.xMin, wouldBe.center.x, wouldBe.xMax, ref _shownX),
                Axis(_guidesY, wouldBe.yMin, wouldBe.center.y, wouldBe.yMax, ref _shownY));
        }

        // The correction for a single moving EDGE, which is what a corner-grip resize is. Only the edge
        // under the cursor is a candidate: the opposite one is being held still on purpose, and offering it
        // as a snap target would make the box jump to a size nobody asked for.
        public static Vector2 ForEdges(float x, float y)
        {
            _shownX = float.NaN;
            _shownY = float.NaN;

            return new Vector2(Edge(_guidesX, x, ref _shownX), Edge(_guidesY, y, ref _shownY));
        }

        // Centre wins ties via ordering: it is tested last with <=, so at equal distance a box centres
        // rather than edge-aligns - the more common intent.
        private static float Axis(List<float> guides, float min, float centre, float max, ref float shown)
        {
            float best = Distance;
            float correction = 0f;

            for (int i = 0; i < guides.Count; i++)
            {
                float g = guides[i];

                float d = Mathf.Abs(g - min);
                if (d < best) { best = d; correction = g - min; shown = g; }

                d = Mathf.Abs(g - max);
                if (d < best) { best = d; correction = g - max; shown = g; }

                d = Mathf.Abs(g - centre);
                if (d <= best) { best = d; correction = g - centre; shown = g; }
            }

            return correction;
        }

        private static float Edge(List<float> guides, float edge, ref float shown)
        {
            float best = Distance;
            float correction = 0f;

            for (int i = 0; i < guides.Count; i++)
            {
                float d = Mathf.Abs(guides[i] - edge);
                if (d >= best) continue;

                best = d;
                correction = guides[i] - edge;
                shown = guides[i];
            }

            return correction;
        }

        // ---- drawing -----------------------------------------------------------------------------------

        // The guide actually matched, drawn the full height or width of the screen, so an alignment reads
        // as a ruler rather than as a mystery halt.
        public static void DrawGuides()
        {
            if (!float.IsNaN(_shownX))
            {
                GiltFrameTheme.DrawFill(new Rect(_shownX - 0.5f, 0f, 1f, Screen.height), GuideColour);
            }

            if (!float.IsNaN(_shownY))
            {
                GiltFrameTheme.DrawFill(new Rect(0f, _shownY - 0.5f, Screen.width, 1f), GuideColour);
            }
        }

        private static Color GuideColour =>
            new Color(GiltFrameTheme.Gold.r, GiltFrameTheme.Gold.g, GiltFrameTheme.Gold.b, 0.85f);
    }
}
