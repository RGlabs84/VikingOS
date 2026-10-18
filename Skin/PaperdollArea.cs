using System;
using System.Collections.Generic;

namespace BarrkUI.Skin
{
    // The paperdoll's free area as pure geometry: no Unity types, so it compiles on its own and a harness can run it.
    // World units, y up, exactly as RectTransform.GetWorldCorners reports them.
    //
    // WHY THIS IS NOT A SINGLE PASS. A neighbour counts as "to the right of the box", "above it" or "below it" by comparing its
    // centre and its overlap with the box's CURRENT rectangle, and the box is then moved to the middle of the area that came
    // out. So the answer depends on where the box is, and where the box is depends on the last answer. On the crafting tab that
    // is a two-cycle: with the box low and to the left, the crafting list's buttons sit above its row, nothing bounds it on the
    // right until the plus and minus buttons, and the area is wide, so the box jumps to its middle; from there the quiver slot
    // is above it and the filter buttons are to its right, the area is short and narrow, and the box jumps back. Every 0.5 s
    // (the search interval) the picture swings between the two, over the crafting list in one of them (the user's screencast,
    // 2026-10-13).
    //
    // THE FIX is to run that same dynamic to its end inside one search. Each round puts the box where the area would put it and
    // asks what is free around THAT box (the old code did exactly this, one round per 0.5 s). A layout that settles gives the
    // same fixed area as before, so nothing that was fine changes. A layout that swings comes back to an area it has already
    // had; the answer is then what every area of that cycle allows (their intersection), so the box in it is clear of the
    // neighbours in both of the positions the old search alternated between, and the result no longer depends on which of the
    // two the box happened to be in when the search ran.
    internal static class PaperdollArea
    {
        // More than a cycle of two or three positions needs. An orbit still moving after this many rounds keeps the
        // intersection of its last two areas, which is inside both.
        public const int MaxRounds = 6;

        // Below this much change in any side the area counts as unchanged, in world units.
        private const float Same = 0.5f;

        public struct Box
        {
            public float Left, Bottom, Right, Top;

            public Box(float left, float bottom, float right, float top)
            {
                Left = left; Bottom = bottom; Right = right; Top = top;
            }

            public float Width => Right - Left;
            public float Height => Top - Bottom;
            public float CentreX => (Left + Right) * 0.5f;
            public float CentreY => (Bottom + Top) * 0.5f;
            public bool Valid => Right - Left > 0f && Top - Bottom > 0f;
        }

        // One pass, as the search always did it: what is free around the box as it is now. The neighbours are the slots and
        // buttons the caller found (already limited to the sizes it counts as neighbours), the panel is the border to stay
        // inside by `inset`, and each neighbour is kept `gap` clear. False when nothing is left.
        public static bool Free(Box box, IList<Box> neighbours, Box panel, float inset, float gap, out Box area)
        {
            float boxX = box.CentreX, boxY = box.CentreY;
            float nearestRight = float.MaxValue, nearestAbove = float.MaxValue, nearestBelow = float.MinValue;

            for (int i = 0; i < neighbours.Count; i++)
            {
                Box n = neighbours[i];
                float cx = n.CentreX, cy = n.CentreY;
                bool overlapX = n.Right > box.Left && n.Left < box.Right;
                bool overlapY = n.Top > box.Bottom && n.Bottom < box.Top;

                if (cx > boxX && overlapY) nearestRight = Math.Min(nearestRight, n.Left);
                if (cy > boxY && overlapX) nearestAbove = Math.Min(nearestAbove, n.Bottom);
                if (cy < boxY && overlapX) nearestBelow = Math.Max(nearestBelow, n.Top);
            }

            area = new Box(
                panel.Left + inset,
                Math.Max(panel.Bottom + inset, nearestBelow + gap),
                Math.Min(panel.Right - inset, nearestRight - gap),
                Math.Min(panel.Top - inset, nearestAbove - gap));
            return area.Valid;
        }

        // The box the picture takes inside an area: its proportions, as large as fits, centred.
        public static Box Fit(Box area, float artW, float artH)
        {
            float fit = Math.Min(area.Width / artW, area.Height / artH);
            float w = artW * fit, h = artH * fit;
            return new Box(area.CentreX - w * 0.5f, area.CentreY - h * 0.5f, area.CentreX + w * 0.5f, area.CentreY + h * 0.5f);
        }

        public static Box Intersect(Box a, Box b)
        {
            return new Box(Math.Max(a.Left, b.Left), Math.Max(a.Bottom, b.Bottom), Math.Min(a.Right, b.Right), Math.Min(a.Top, b.Top));
        }

        private static bool SameBox(Box a, Box b)
        {
            return Math.Abs(a.Left - b.Left) < Same && Math.Abs(a.Bottom - b.Bottom) < Same
                && Math.Abs(a.Right - b.Right) < Same && Math.Abs(a.Top - b.Top) < Same;
        }

        // The settled area for a box that is now at `box`. `cycle` is 1 when the first pass was already a fixed point or settled
        // into one (nothing swings, the area is exactly what the old search ended on), 2 or more when the areas repeated with
        // that period and the answer is their intersection, and 0 when it was still moving after MaxRounds (the answer is then
        // the intersection of the last two areas, which is inside both).
        public static bool Settle(Box box, IList<Box> neighbours, Box panel, float inset, float gap, float artW, float artH,
            out Box area, out int cycle)
        {
            cycle = 1;
            if (!Free(box, neighbours, panel, inset, gap, out area)) return false;
            if (!(artW > 0f) || !(artH > 0f)) return true;

            var visited = new List<Box>();
            Box current = area;

            for (int round = 0; round <= MaxRounds; round++)
            {
                int seen = visited.FindIndex(v => SameBox(v, current));
                if (seen >= 0)
                {
                    cycle = visited.Count - seen;
                    area = Common(visited, seen);
                    return true;
                }

                visited.Add(current);

                // Where the old search would have moved the box, and what it would have found there. Nothing found there
                // leaves the area where it is, which is what the old search did too.
                if (!Free(Fit(current, artW, artH), neighbours, panel, inset, gap, out Box next))
                {
                    area = current;
                    return true;
                }

                current = next;
            }

            cycle = 0;
            area = Common(visited, Math.Max(0, visited.Count - 2));
            return true;
        }

        // What every area from `from` on allows. Never empty in practice (the areas of a cycle all contain the panel's
        // inset corner), but if it is, the first of them is kept so the box has somewhere to be.
        private static Box Common(List<Box> areas, int from)
        {
            Box common = areas[from];
            for (int i = from + 1; i < areas.Count; i++) common = Intersect(common, areas[i]);
            return common.Valid ? common : areas[from];
        }
    }
}
