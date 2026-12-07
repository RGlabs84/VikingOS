// The Hall of Arms layout as it was before the Compact arrangement was added: HEAD:HallOfArms/UI/SlotMap.cs (git show), unchanged
// but for its namespace, so the test can run the old and the new code side by side and compare every box.
using BarrkUI.HallOfArms;
using System;
using System.Collections.Generic;

namespace BarrkUI.HallOfArmsOld
{
    internal enum ArmsPreset
    {
        UoBody,   // UO's paperdoll: gear in two columns either side of the figure, hands below it
        Strip,    // the VALtima frame's strip of wells on the right
        Grid      // three columns to the left of the figure, like an extended-inventory panel
    }

    // Where everything goes on the Hall of Arms panel, in panel units (top-left origin, y down). Pure: no Unity or Valheim types, so the
    // offline harness can check every preset against many slot lists. The panel turns these into RectTransform positions once, when a
    // preset or the set of slots changes; after that the layout engine (F10) owns the sockets like any other element.
    //
    // Rules every layout keeps: no two rectangles overlap, nothing leaves the panel, every socket is at least MinSocket across, and the
    // same input always gives the same output.
    internal static class SlotMap
    {
        public const float Width = 620f, Height = 690f;
        public const float MinSocket = 40f;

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
            public Box Doll, Plaque, MainHand, OffHand, Runes, Stats;
            public float SatchelLabelY = -1f, PouchLabelY;
            public readonly Dictionary<string, Box> Sockets = new Dictionary<string, Box>(StringComparer.Ordinal);
        }

        public static Result Layout(ArmsPreset preset, IList<SlotIn> slots)
        {
            switch (preset)
            {
                case ArmsPreset.Strip: return Strip(slots);
                case ArmsPreset.Grid: return Grid(slots);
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

        // The checks the harness runs, and the panel logs once: overlaps, out-of-bounds, too small. Empty when the layout is sound.
        public static List<string> Problems(Result r)
        {
            var problems = new List<string>();
            var named = new List<KeyValuePair<string, Box>>(r.Sockets);
            named.Add(new KeyValuePair<string, Box>("(figure)", r.Doll));
            named.Add(new KeyValuePair<string, Box>("(plaque)", r.Plaque));
            named.Add(new KeyValuePair<string, Box>("(main hand)", r.MainHand));
            named.Add(new KeyValuePair<string, Box>("(off hand)", r.OffHand));
            named.Add(new KeyValuePair<string, Box>("(runes)", r.Runes));
            if (r.Stats.W > 0f) named.Add(new KeyValuePair<string, Box>("(stats)", r.Stats));
            for (int i = 0; i < named.Count; i++)
            {
                if (!named[i].Value.Inside(Width, Height)) problems.Add($"{named[i].Key} {named[i].Value} leaves the panel");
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
