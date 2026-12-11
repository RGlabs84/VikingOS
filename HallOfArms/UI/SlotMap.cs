using System;
using System.Collections.Generic;

namespace BarrkUI.HallOfArms
{
    internal enum ArmsPreset
    {
        UoBody,   // UO's paperdoll: gear in two columns either side of the figure, hands below it
        Strip,    // the VALtima frame's strip of wells on the right
        Grid,     // three columns to the left of the figure, like an extended-inventory panel
        Compact,  // no figure at all: every slot as a bag-sized cell, four to a column, in a slim panel hung on the bag
        Preview   // Compact with the live figure in a plain frame at its right
    }

    // Where everything goes on the Hall of Arms panel, in panel units (top-left origin, y down). Pure: no Unity or Valheim types, so the
    // offline harness can check every preset against many slot lists. The panel turns these into RectTransform positions once, when a
    // preset or the set of slots changes; after that the layout engine (F10) owns the sockets like any other element.
    //
    // Rules every layout keeps: no two rectangles overlap, nothing leaves the panel, every socket is at least MinSocket across, and the
    // same input always gives the same output.
    //
    // The three figure arrangements share one fixed canvas (Width x Height) and may run out of room: a slot they cannot place has no
    // socket. Compact has no fixed canvas: its panel is as wide as its columns (Result.PanelW/PanelH), so every slot gets a socket.
    internal static class SlotMap
    {
        public const float Width = 620f, Height = 690f;
        public const float MinSocket = 40f;

        // Compact: four sockets to a column, because a vanilla bag is four rows tall and the panel hangs beside it.
        public const int CompactRows = 4;

        // The bag's own numbers in vanilla: the distance from one cell to the next, and a cell's width. The panel measures both on the
        // live grid and passes them in; these stand in where nothing was measured (the offline harness).
        public const float BagPitch = 70f, BagCell = 64f;

        // Compact's frame: the margin round the sockets (a thin iron edge and a little oak), the gap left between two sockets (so the
        // socket's rim shows round the bag-sized cell inside it: a socket is the pitch less this), and the row of small rune stones
        // under the sockets.
        public const float CompactPad = 8f, CompactSeam = 2f, CompactRuneGap = 6f, CompactRuneHeight = 30f;

        // Preview: the gap between the last column and the figure's frame, and how wide the frame may be. The panel picks the widest of
        // these that fits beside the bag (the crafting panel limits it); 0 means none fits, and the panel is then exactly Compact.
        public const float FigureGap = 8f;
        public static readonly float[] FigureWidths = { 226f, 200f, 176f, 152f, 128f };

        // The size a page (Stats, Wardrobe, Loadouts) opens at: the UO Body doorway and its margin. The figure arrangements open a
        // page over the figure; Compact has none, and hangs a box of this size outside the panel.
        public const float PageW = 312f, PageH = 384f;

        public struct Box
        {
            public float X, Y, W, H;
            public Box(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
            public bool Overlaps(Box o) => X < o.X + o.W && o.X < X + W && Y < o.Y + o.H && o.Y < Y + H;
            public bool Inside(float w, float h) => X >= 0f && Y >= 0f && X + W <= w && Y + H <= h;
            public override string ToString() => $"[{X:0},{Y:0} {W:0}x{H:0}]";
        }

        public struct SlotIn
        {
            public string Key;
            public Anatomy Anatomy;
            public SlotKind Kind;
            public SlotIn(string key, Anatomy anatomy, SlotKind kind) { Key = key; Anatomy = anatomy; Kind = kind; }
        }

        public sealed class Result
        {
            // The panel these boxes are laid out on: the fixed canvas for the figure arrangements, as wide as its columns in Compact.
            public float PanelW = Width, PanelH = Height;

            // False in Compact and Preview (which has a Doll box all the same): no figure, plaque, hand sockets or stats strip (those boxes stay empty), and Runes is a row, not a column.
            public bool Figure = true;

            // Compact only: from the panel's top edge down to the top of the first row's cells (a bag-sized cell sits in the middle
            // of its socket), so the panel can be hung with its rows level with the bag's.
            public float CellTop;

            // Compact only: the empty strip at the panel's left edge (see Layout); 0 for every other arrangement.
            public float Gutter;

            public Box Doll, Plaque, MainHand, OffHand, Runes, Stats;
            public float SatchelLabelY = -1f, PouchLabelY;
            public readonly Dictionary<string, Box> Sockets = new Dictionary<string, Box>(StringComparer.Ordinal);
        }

        // pitch and cell are the bag's own (see BagPitch); only Compact reads them. gutter (Compact only, panel units) is empty oak
        // left of the sockets and the rune row: the panel reaches back over it to the bag's wood, and the bag's roundels stand on it.
        public static Result Layout(ArmsPreset preset, IList<SlotIn> slots, float pitch = BagPitch, float cell = BagCell, float gutter = 0f, float figure = 0f)
        {
            switch (preset)
            {
                case ArmsPreset.Strip: return Strip(slots);
                case ArmsPreset.Grid: return Grid(slots);
                case ArmsPreset.Compact: return Compact(slots, pitch, cell, gutter);
                case ArmsPreset.Preview: return WithFigure(Compact(slots, pitch, cell, gutter), figure);
                default: return UoBody(slots);
            }
        }

        // ---- UO Body -------------------------------------------------------------------------------------------------------------

        private static readonly Anatomy[] LeftColumn = { Anatomy.Head, Anatomy.Neck, Anatomy.Chest, Anatomy.Legs, Anatomy.Quiver };
        private static readonly Anatomy[] RightColumn = { Anatomy.Back, Anatomy.Belt, Anatomy.Finger, Anatomy.Trinket, Anatomy.Pack };

        private static Result UoBody(IList<SlotIn> slots)
        {
            var r = Common(new Box(150f, 64f, 300f, 376f), new Box(222f, 452f, 156f, 66f), new Box(150f, 458f, 60f, 60f), new Box(390f, 458f, 60f, 60f));
            var placed = new HashSet<string>(StringComparer.Ordinal);
            var taken = new HashSet<Anatomy>();
            foreach (SlotIn s in slots)
            {
                if (s.Kind != SlotKind.Gear || taken.Contains(s.Anatomy)) continue;
                int left = Array.IndexOf(LeftColumn, s.Anatomy), right = Array.IndexOf(RightColumn, s.Anatomy);
                if (left < 0 && right < 0) continue;
                float x = left >= 0 ? 66f : 474f;
                float y = 70f + (left >= 0 ? left : right) * 72f;
                r.Sockets[s.Key] = new Box(x, y, 60f, 60f);
                placed.Add(s.Key);
                taken.Add(s.Anatomy);
            }
            Satchel(r, slots, placed, 540f);
            return r;
        }

        // ---- Strip ---------------------------------------------------------------------------------------------------------------

        private static readonly string[] StripOrder = { "helm", "chest", "legs", "cape", "utility", "wishbone", "demister" };

        private static Result Strip(IList<SlotIn> slots)
        {
            var r = Common(new Box(56f, 64f, 344f, 390f), new Box(150f, 468f, 172f, 62f), new Box(72f, 470f, 60f, 60f), new Box(340f, 470f, 60f, 60f));
            var placed = new HashSet<string>(StringComparer.Ordinal);
            int well = 0;
            foreach (string key in StripOrder)
            {
                if (!Has(slots, key)) continue;
                r.Sockets[key] = new Box(428f, 66f + well * 56f, 50f, 50f);
                placed.Add(key);
                well++;
            }
            if (Has(slots, "trinket") && !placed.Contains("trinket"))
            {
                r.Sockets["trinket"] = new Box(494f, 66f, 50f, 50f);
                placed.Add("trinket");
            }
            Satchel(r, slots, placed, 548f);
            return r;
        }

        // ---- Grid ----------------------------------------------------------------------------------------------------------------

        private static Result Grid(IList<SlotIn> slots)
        {
            var r = Common(new Box(236f, 64f, 300f, 376f), new Box(318f, 452f, 136f, 66f), new Box(254f, 458f, 60f, 60f), new Box(458f, 458f, 60f, 60f));
            var placed = new HashSet<string>(StringComparer.Ordinal);
            int n = 0;
            const int perColumn = 7;
            foreach (SlotIn s in slots)
            {
                if (s.Kind == SlotKind.Quick) continue;
                int col = n / perColumn, row = n % perColumn;
                if (col >= 3) break;   // past 21 gear slots the rest go to the satchel
                r.Sockets[s.Key] = new Box(24f + col * 68f, 64f + row * 66f, 58f, 58f);
                placed.Add(s.Key);
                n++;
            }
            Satchel(r, slots, placed, 548f);
            if (r.SatchelLabelY >= 0f && !AnyIn(r, slots, placed)) r.SatchelLabelY = -1f;
            return r;
        }

        // ---- Compact -------------------------------------------------------------------------------------------------------------

        // The order the sockets are dealt in: what is worn, head to pack, then the satchel, then every quiver slot together, then the
        // quick slots. Several slots may share one place on the body (four arrow slots and a quiver are all Quiver); they follow each
        // other in the order they came in.
        private static readonly Anatomy[] CompactBody =
        {
            Anatomy.Head, Anatomy.Neck, Anatomy.Chest, Anatomy.Legs, Anatomy.Back, Anatomy.Belt, Anatomy.Finger, Anatomy.Trinket, Anatomy.Pack
        };

        private const int SatchelRank = 9, QuiverRank = 10, QuickRank = 11;

        private static int CompactRank(SlotIn s)
        {
            if (s.Kind == SlotKind.Quick) return QuickRank;
            if (s.Anatomy == Anatomy.Quiver) return QuiverRank;
            int body = Array.IndexOf(CompactBody, s.Anatomy);
            return body >= 0 ? body : SatchelRank;
        }

        // Sockets only, as cells of the bag's own size: columns of four, filled top to bottom and then left to right, with no holes (a
        // slot that is missing leaves no gap, unlike UO Body) and no limit (another column is added; nothing is ever left without a
        // socket). A socket is one pitch less the seam, so the cell the grid draws in its middle, at the bag's size, keeps the bag's
        // spacing and shows a thin rim of the socket round it. The five rune stones sit in one small row underneath.
        private static Result Compact(IList<SlotIn> slots, float pitch, float cell, float gutter)
        {
            if (!(gutter > 0f) || float.IsInfinity(gutter)) gutter = 0f;   // none, negative or not a number: no gutter
            float left = CompactPad + gutter;   // where the sockets and the rune row start; with no gutter, exactly CompactPad
            // Whatever was measured, the rules above hold: a pitch too small for a MinSocket socket (or not a number) is raised to
            // one, and a cell that cannot be right (none, or wider than its own pitch) is taken to fill its socket.
            float least = MinSocket + CompactSeam;
            if (!(pitch >= least)) pitch = least;
            float side = pitch - CompactSeam;
            if (!(cell > 0f && cell <= pitch)) cell = side;

            var order = new List<SlotIn>(slots.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int rank = 0; rank <= QuickRank; rank++)
            {
                foreach (SlotIn s in slots)
                {
                    if (s.Key != null && CompactRank(s) == rank && seen.Add(s.Key)) order.Add(s);
                }
            }

            var r = new Result { Figure = false, Gutter = gutter };
            for (int i = 0; i < order.Count; i++)
            {
                int col = i / CompactRows, row = i % CompactRows;
                r.Sockets[order[i].Key] = new Box(left + col * pitch, CompactPad + row * pitch, side, side);
            }

            int columns = Math.Max(1, (order.Count + CompactRows - 1) / CompactRows);
            float inner = columns * pitch - CompactSeam;
            float runesY = CompactPad + CompactRows * pitch - CompactSeam + CompactRuneGap;
            r.Runes = new Box(left, runesY, inner, CompactRuneHeight);
            r.PanelW = left + inner + CompactPad;
            r.PanelH = runesY + CompactRuneHeight + CompactPad;
            r.CellTop = CompactPad + (side - cell) / 2f;
            return r;
        }

        // ---- Preview -------------------------------------------------------------------------------------------------------------

        // Compact's panel made wider by a frame for the figure, as tall as the sockets and the rune row together. Nothing else moves.
        private static Result WithFigure(Result r, float figure)
        {
            if (!(figure > 0f) || float.IsInfinity(figure)) return r;
            r.Doll = new Box(r.PanelW - CompactPad + FigureGap, CompactPad, figure, r.PanelH - 2f * CompactPad);
            r.PanelW += FigureGap + figure;
            return r;
        }

        // ---- shared --------------------------------------------------------------------------------------------------------------

        private static Result Common(Box doll, Box plaque, Box main, Box off)
        {
            var r = new Result { Doll = doll, Plaque = plaque, MainHand = main, OffHand = off };
            r.Runes = new Box(Width - 50f, 70f, 40f, 5 * 54f);
            r.PouchLabelY = 616f;
            r.Stats = new Box(330f, 606f, 230f, 64f);
            return r;
        }

        // Everything not placed yet goes in the satchel strip (two rows at most, smaller sockets when crowded); the three quick slots
        // go in the pouch row at the bottom.
        private static void Satchel(Result r, IList<SlotIn> slots, HashSet<string> placed, float y)
        {
            var rest = new List<SlotIn>();
            foreach (SlotIn s in slots)
            {
                if (s.Kind == SlotKind.Quick || placed.Contains(s.Key)) continue;
                rest.Add(s);
            }

            float size = rest.Count > 7 ? 46f : 52f, step = size + 8f;
            int perRow = (int)((Width - 100f - 60f) / step);
            for (int i = 0; i < rest.Count && i < perRow * 1; i++)
            {
                r.Sockets[rest[i].Key] = new Box(100f + i * step, y, size, size);
            }
            // A second satchel row would run into the pouch; past one row the extras share the pouch row's free right side.
            for (int i = perRow; i < rest.Count; i++)
            {
                int j = i - perRow;
                float x = 300f + j * (size + 6f);
                if (x + size > Width - 60f) break;   // more slots than room: those have no socket (logged by the panel)
                r.Sockets[rest[i].Key] = new Box(x, 606f, size, size);
                r.Stats = new Box(0f, 0f, 0f, 0f);   // the stats strip gives way
            }
            r.SatchelLabelY = rest.Count > 0 ? y + 18f : -1f;

            int q = 0;
            foreach (SlotIn s in slots)
            {
                if (s.Kind != SlotKind.Quick) continue;
                r.Sockets[s.Key] = new Box(100f + q * 60f, 606f, 52f, 52f);
                q++;
            }
        }

        private static bool Has(IList<SlotIn> slots, string key)
        {
            foreach (SlotIn s in slots) if (s.Key == key) return true;
            return false;
        }

        private static bool AnyIn(Result r, IList<SlotIn> slots, HashSet<string> placed)
        {
            foreach (SlotIn s in slots) if (s.Kind != SlotKind.Quick && !placed.Contains(s.Key) && r.Sockets.ContainsKey(s.Key)) return true;
            return false;
        }

        // The checks the harness runs, and the panel logs once: overlaps, out-of-bounds (of this layout's own panel), too small. Empty
        // when the layout is sound.
        public static List<string> Problems(Result r)
        {
            var problems = new List<string>();
            if (!(r.PanelW > 0f && r.PanelH > 0f) || float.IsInfinity(r.PanelW) || float.IsInfinity(r.PanelH))
                problems.Add($"the panel has no size ({r.PanelW} x {r.PanelH})");
            var named = new List<KeyValuePair<string, Box>>(r.Sockets);
            if (r.Figure)
            {
                named.Add(new KeyValuePair<string, Box>("(figure)", r.Doll));
                named.Add(new KeyValuePair<string, Box>("(plaque)", r.Plaque));
                named.Add(new KeyValuePair<string, Box>("(main hand)", r.MainHand));
                named.Add(new KeyValuePair<string, Box>("(off hand)", r.OffHand));
            }
            else if (r.Doll.W > 0f) named.Add(new KeyValuePair<string, Box>("(figure)", r.Doll));
            named.Add(new KeyValuePair<string, Box>("(runes)", r.Runes));
            if (r.Stats.W > 0f) named.Add(new KeyValuePair<string, Box>("(stats)", r.Stats));
            for (int i = 0; i < named.Count; i++)
            {
                if (!named[i].Value.Inside(r.PanelW, r.PanelH)) problems.Add($"{named[i].Key} {named[i].Value} leaves the panel");
                if (r.Sockets.ContainsKey(named[i].Key) && named[i].Value.W < MinSocket) problems.Add($"{named[i].Key} is smaller than {MinSocket}");
                for (int j = i + 1; j < named.Count; j++)
                {
                    if (named[i].Value.Overlaps(named[j].Value)) problems.Add($"{named[i].Key} {named[i].Value} overlaps {named[j].Key} {named[j].Value}");
                }
            }
            return problems;
        }
    }
}
