using System;
using System.Collections.Generic;
using System.Linq;
using BarrkUI.HallOfArms;
using Old = BarrkUI.HallOfArmsOld;

namespace SlotMapTest
{
    // Checks SlotMap offline, for every arrangement against slot lists of 9, 12, 16, 22 and 30 slots:
    //   1. SlotMap.Problems() is empty (no overlap, nothing outside the layout's own panel, no socket under MinSocket).
    //   2. The same input gives the same output.
    //   3. UO Body, Strip and Grid give, bit for bit, the boxes the file at HEAD gave (SlotMapOld.cs), on a 620x690 panel.
    //   4. Compact gives every slot a socket, four to a column with no holes, in the stated order, on a panel cut to its columns.
    //   5. Preview is Compact, socket for socket, with a frame for the figure at its right.
    // Exit code 0 PASS, 1 FAIL. The last line carries the count: "PASS: n of n checks".
    internal static class Program
    {
        private static int _checks, _failed;

        private static void Check(bool ok, string what)
        {
            _checks++;
            if (ok) return;
            _failed++;
            Console.WriteLine("FAIL  " + what);
        }

        private static bool Bits(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

        private static bool Bits(SlotMap.Box a, Old.SlotMap.Box b) => Bits(a.X, b.X) && Bits(a.Y, b.Y) && Bits(a.W, b.W) && Bits(a.H, b.H);

        private static bool Bits(SlotMap.Box a, SlotMap.Box b) => Bits(a.X, b.X) && Bits(a.Y, b.Y) && Bits(a.W, b.W) && Bits(a.H, b.H);

        private static bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;

        // ---- the slots ---------------------------------------------------------------------------------------------------------------

        private static SlotMap.SlotIn S(string key, Anatomy anatomy, SlotKind kind) => new SlotMap.SlotIn(key, anatomy, kind);

        private static readonly SlotMap.SlotIn[] Quick =
        {
            S("quick1", Anatomy.Pouch, SlotKind.Quick), S("quick2", Anatomy.Pouch, SlotKind.Quick), S("quick3", Anatomy.Pouch, SlotKind.Quick)
        };

        // The four arrow slots: four holders that share one place on the body.
        private static readonly SlotMap.SlotIn[] Arrows =
        {
            S("arrows1", Anatomy.Quiver, SlotKind.Holder), S("arrows2", Anatomy.Quiver, SlotKind.Holder),
            S("arrows3", Anatomy.Quiver, SlotKind.Holder), S("arrows4", Anatomy.Quiver, SlotKind.Holder)
        };

        // Everything else, the game's own first, then the mod adapters', then made-up API slots (several share an anatomy on purpose).
        private static readonly SlotMap.SlotIn[] Pool =
        {
            S("helm", Anatomy.Head, SlotKind.Gear), S("chest", Anatomy.Chest, SlotKind.Gear), S("legs", Anatomy.Legs, SlotKind.Gear),
            S("cape", Anatomy.Back, SlotKind.Gear), S("utility", Anatomy.Belt, SlotKind.Gear), S("trinket", Anatomy.Trinket, SlotKind.Gear),
            S("jc.neck", Anatomy.Neck, SlotKind.Gear), S("jc.finger", Anatomy.Finger, SlotKind.Gear), S("bp.backpack", Anatomy.Pack, SlotKind.Gear),
            S("wishbone", Anatomy.Satchel, SlotKind.Gear), S("demister", Anatomy.Satchel, SlotKind.Gear),
            S("bbh.quiver", Anatomy.Quiver, SlotKind.Gear), S("valtima.spellbook", Anatomy.Satchel, SlotKind.Holder),
            S("api.belt2", Anatomy.Belt, SlotKind.Gear), S("api.head2", Anatomy.Head, SlotKind.Gear), S("api.charm", Anatomy.Satchel, SlotKind.Holder),
            S("api.neck2", Anatomy.Neck, SlotKind.Gear), S("api.pack2", Anatomy.Pack, SlotKind.Gear), S("api.quiver2", Anatomy.Quiver, SlotKind.Holder),
            S("api.tome", Anatomy.Satchel, SlotKind.Holder), S("api.ring2", Anatomy.Finger, SlotKind.Gear), S("api.totem", Anatomy.Trinket, SlotKind.Gear),
            S("api.sash", Anatomy.Back, SlotKind.Gear), S("api.greaves", Anatomy.Legs, SlotKind.Gear), S("api.vest", Anatomy.Chest, SlotKind.Gear),
            S("api.flask", Anatomy.Satchel, SlotKind.Holder), S("api.horn", Anatomy.Satchel, SlotKind.Gear), S("api.pouch2", Anatomy.Pouch, SlotKind.Holder)
        };

        // A list of `size` slots: the three quick slots, the four arrow slots when asked for, the rest from the pool in its order.
        private static List<SlotMap.SlotIn> Slots(int size, bool arrows)
        {
            var list = new List<SlotMap.SlotIn>();
            int fromPool = size - Quick.Length - (arrows ? Arrows.Length : 0);
            if (fromPool < 0 || fromPool > Pool.Length) throw new InvalidOperationException($"cannot make a list of {size} slots");
            list.AddRange(Pool.Take(fromPool));
            if (arrows) list.AddRange(Arrows);
            list.AddRange(Quick);
            return list;
        }

        // The same slots in another order of arrival (the registry sorts by priority and key, which is not the order above).
        private static List<SlotMap.SlotIn> Shuffled(List<SlotMap.SlotIn> list, int variant)
        {
            if (variant == 0) return list;
            if (variant == 1) return Enumerable.Reverse(list).ToList();
            return list.Where((s, i) => i % 2 == 1).Concat(list.Where((s, i) => i % 2 == 0)).ToList();
        }

        // ---- the old arrangements: unchanged ---------------------------------------------------------------------------------------

        private static void SameAsBefore(ArmsPreset preset, List<SlotMap.SlotIn> slots, string name)
        {
            var oldSlots = slots.Select(s => new Old.SlotMap.SlotIn(s.Key, s.Anatomy, s.Kind)).ToList();
            Old.SlotMap.Result was = Old.SlotMap.Layout((Old.ArmsPreset)Enum.Parse(typeof(Old.ArmsPreset), preset.ToString()), oldSlots);
            SlotMap.Result now = SlotMap.Layout(preset, slots);

            Check(now.Figure, $"{name}: a figure arrangement");
            Check(Bits(now.PanelW, SlotMap.Width) && Bits(now.PanelH, SlotMap.Height) && SlotMap.Width == 620f && SlotMap.Height == 690f,
                $"{name}: the panel is 620 x 690 (it is {now.PanelW} x {now.PanelH})");
            // 0.13.0: the rune column grew from five places to SlotMap.RuneRowSize (the owner: "Grow the row to six"). Its top, left and
            // width are where they were; only its height is the new number of places times the 54-unit step.
            Check(Bits(now.Doll, was.Doll) && Bits(now.Plaque, was.Plaque) && Bits(now.MainHand, was.MainHand) && Bits(now.OffHand, was.OffHand)
                  && Bits(now.Runes.X, was.Runes.X) && Bits(now.Runes.Y, was.Runes.Y) && Bits(now.Runes.W, was.Runes.W) && Bits(now.Stats, was.Stats),
                $"{name}: figure, plaque, hands, the rune column's place and stats are where they were");
            Check(Bits(now.Runes.H, SlotMap.RuneRowSize * 54f) && SlotMap.RuneRowSize == 6,
                $"{name}: the rune column holds six stones (it is {now.Runes.H} high, {SlotMap.RuneRowSize} x 54)");
            Check(Bits(now.SatchelLabelY, was.SatchelLabelY) && Bits(now.PouchLabelY, was.PouchLabelY), $"{name}: the labels are where they were");

            bool sameKeys = now.Sockets.Count == was.Sockets.Count && now.Sockets.Keys.All(was.Sockets.ContainsKey);
            Check(sameKeys, $"{name}: the same slots have a socket ({now.Sockets.Count} now, {was.Sockets.Count} before)");
            var moved = now.Sockets.Where(kv => was.Sockets.TryGetValue(kv.Key, out Old.SlotMap.Box b) && !Bits(kv.Value, b)).Select(kv => kv.Key).ToList();
            Check(moved.Count == 0, $"{name}: every socket is where it was (moved: {string.Join(", ", moved)})");

            Check(SlotMap.Problems(now).SequenceEqual(Old.SlotMap.Problems(was)), $"{name}: Problems() says what it said before");
        }

        // ---- Compact -----------------------------------------------------------------------------------------------------------------

        // The order the rule gives, worked out here on its own: worn gear by place on the body, then the satchel (and anything else),
        // then every quiver slot, then the quick slots; slots of one kind in the order they came in.
        private static readonly Anatomy[] Body =
        {
            Anatomy.Head, Anatomy.Neck, Anatomy.Chest, Anatomy.Legs, Anatomy.Back, Anatomy.Belt, Anatomy.Finger, Anatomy.Trinket, Anatomy.Pack
        };

        private static int Rank(SlotMap.SlotIn s)
        {
            if (s.Kind == SlotKind.Quick) return 300;
            if (s.Anatomy == Anatomy.Quiver) return 200;
            int body = Array.IndexOf(Body, s.Anatomy);
            return body >= 0 ? body : 100;
        }

        private static void CompactRules(List<SlotMap.SlotIn> slots, float pitch, float cell, string name)
        {
            SlotMap.Result r = SlotMap.Layout(ArmsPreset.Compact, slots, pitch, cell);
            float side = pitch - SlotMap.CompactSeam;

            Check(!r.Figure, $"{name}: no figure");
            var missing = slots.Where(s => !r.Sockets.ContainsKey(s.Key)).Select(s => s.Key).ToList();
            Check(missing.Count == 0, $"{name}: every slot has a socket (missing: {string.Join(", ", missing)})");
            Check(r.Sockets.Count == slots.Count, $"{name}: one socket per slot ({r.Sockets.Count} sockets for {slots.Count} slots)");

            // Four to a column, top to bottom then left to right, no holes: the i-th slot of the order sits in cell i.
            List<SlotMap.SlotIn> order = slots.Select((s, i) => (s, i)).OrderBy(t => Rank(t.s)).ThenBy(t => t.i).Select(t => t.s).ToList();
            var misplaced = new List<string>();
            for (int i = 0; i < order.Count; i++)
            {
                int col = i / SlotMap.CompactRows, row = i % SlotMap.CompactRows;
                var want = new SlotMap.Box(SlotMap.CompactPad + col * pitch, SlotMap.CompactPad + row * pitch, side, side);
                if (!r.Sockets.TryGetValue(order[i].Key, out SlotMap.Box got) || !Bits(got, want)) misplaced.Add($"{order[i].Key} {got} wanted {want}");
            }
            Check(misplaced.Count == 0, $"{name}: columns of {SlotMap.CompactRows}, in order, no holes ({string.Join("; ", misplaced)})");

            // Said again in plain terms, from the boxes alone: the quick slots are the last three, and the quiver slots sit together.
            List<string> byPlace = r.Sockets.OrderBy(kv => kv.Value.X).ThenBy(kv => kv.Value.Y).Select(kv => kv.Key).ToList();
            var kind = slots.ToDictionary(s => s.Key, s => s);
            int quick = slots.Count(s => s.Kind == SlotKind.Quick);
            Check(byPlace.Skip(byPlace.Count - quick).All(k => kind[k].Kind == SlotKind.Quick), $"{name}: the quick slots come last");
            List<int> quiverAt = Enumerable.Range(0, byPlace.Count).Where(i => kind[byPlace[i]].Kind != SlotKind.Quick && kind[byPlace[i]].Anatomy == Anatomy.Quiver).ToList();
            Check(quiverAt.Count == 0 || (quiverAt[quiverAt.Count - 1] - quiverAt[0] == quiverAt.Count - 1 && quiverAt[quiverAt.Count - 1] == byPlace.Count - quick - 1),
                $"{name}: every quiver slot together, just before the quick slots");
            Check(r.Sockets.Values.GroupBy(b => b.X).All(g => g.Count() <= SlotMap.CompactRows), $"{name}: no column holds more than {SlotMap.CompactRows}");

            // The panel is cut to the columns.
            int columns = Math.Max(1, (slots.Count + SlotMap.CompactRows - 1) / SlotMap.CompactRows);
            float wantW = 2f * SlotMap.CompactPad + columns * pitch - SlotMap.CompactSeam;
            float wantH = 2f * SlotMap.CompactPad + SlotMap.CompactRows * pitch - SlotMap.CompactSeam + SlotMap.CompactRuneGap + SlotMap.CompactRuneHeight;
            Check(Near(r.PanelW, wantW) && Near(r.PanelH, wantH), $"{name}: the panel is {wantW} x {wantH} (it is {r.PanelW} x {r.PanelH})");
            Check(Near(r.CellTop, SlotMap.CompactPad + (side - cell) / 2f), $"{name}: the first row's cells start {r.CellTop} under the panel's top");
            Check(r.Runes.W > 0f && Near(r.Runes.H, SlotMap.CompactRuneHeight) && r.Runes.Inside(r.PanelW, r.PanelH)
                  && r.Sockets.Values.All(b => b.Y + b.H <= r.Runes.Y), $"{name}: the rune row {r.Runes} is under the sockets, inside the panel");
            Check(r.Sockets.Values.All(b => b.W >= SlotMap.MinSocket && Bits(b.W, b.H)), $"{name}: sockets are square and at least {SlotMap.MinSocket}");

            List<string> problems = SlotMap.Problems(r);
            Check(problems.Count == 0, $"{name}: no Problems ({string.Join("; ", problems)})");
        }

        // ---- the left gutter ---------------------------------------------------------------------------------------------------------

        // With no gutter Compact is exactly what it was; with one, every socket and the rune row start that much further right, the
        // panel is that much wider, nothing else moves, and the figure arrangements do not read it.
        private static void GutterRules(List<SlotMap.SlotIn> slots, float pitch, float cell, string name)
        {
            SlotMap.Result none = SlotMap.Layout(ArmsPreset.Compact, slots, pitch, cell);
            Check(SameResult(none, SlotMap.Layout(ArmsPreset.Compact, slots, pitch, cell, 0f)) && Bits(none.Gutter, 0f),
                $"{name}: a gutter of 0 is exactly the layout without one");
            foreach (float bad in new[] { -12f, float.NaN, float.PositiveInfinity })
            {
                Check(SameResult(none, SlotMap.Layout(ArmsPreset.Compact, slots, pitch, cell, bad)), $"{name}: a gutter of {bad} is taken as none");
            }

            foreach (float g in new[] { 30f, 47.5f, 70f })
            {
                SlotMap.Result r = SlotMap.Layout(ArmsPreset.Compact, slots, pitch, cell, g);
                string at = $"{name}, gutter {g}";
                Check(Near(r.Gutter, g) && r.Sockets.Count == none.Sockets.Count, $"{at}: the same sockets, the gutter is {r.Gutter}");
                var off = r.Sockets.Where(kv => !none.Sockets.TryGetValue(kv.Key, out SlotMap.Box o)
                                                || !Near(kv.Value.X, o.X + g) || !Bits(kv.Value.Y, o.Y) || !Bits(kv.Value.W, o.W) || !Bits(kv.Value.H, o.H))
                    .Select(kv => kv.Key).ToList();
                Check(off.Count == 0, $"{at}: every socket is shifted right by exactly the gutter (not: {string.Join(", ", off)})");
                Check(Near(r.Runes.X, none.Runes.X + g) && Bits(r.Runes.Y, none.Runes.Y) && Bits(r.Runes.W, none.Runes.W) && Bits(r.Runes.H, none.Runes.H),
                    $"{at}: the rune row is shifted right by exactly the gutter");
                Check(Near(r.PanelW, none.PanelW + g) && Bits(r.PanelH, none.PanelH) && Bits(r.CellTop, none.CellTop),
                    $"{at}: the panel is wider by exactly the gutter ({r.PanelW} against {none.PanelW}), as tall as before");
                List<string> problems = SlotMap.Problems(r);
                Check(problems.Count == 0, $"{at}: no Problems ({string.Join("; ", problems)})");
                Check(r.Sockets.Values.All(b => b.X >= SlotMap.CompactPad + g - 0.001f) && r.Runes.X >= SlotMap.CompactPad + g - 0.001f,
                    $"{at}: nothing starts left of the gutter");
            }

            // Strip was removed in 0.13.0: a saved "Strip" lays out exactly as UoBody.
            Check(SameResult(SlotMap.Layout(ArmsPreset.Strip, slots), SlotMap.Layout(ArmsPreset.UoBody, slots)), $"{name}: Strip (removed) lays out as UoBody");
            foreach (ArmsPreset preset in new[] { ArmsPreset.UoBody, ArmsPreset.Grid })
            {
                Check(SameResult(SlotMap.Layout(preset, slots), SlotMap.Layout(preset, slots, pitch, cell, 47.5f)) && Bits(SlotMap.Layout(preset, slots, pitch, cell, 47.5f).Gutter, 0f),
                    $"{name}: {preset} ignores the gutter");
            }
        }

        // ---- Preview -----------------------------------------------------------------------------------------------------------------

        // With no figure Preview is exactly Compact; with one, every socket and the rune row are where Compact has them, and the panel is
        // wider by the gap and the frame, which stands clear of everything.
        private static void PreviewRules(List<SlotMap.SlotIn> slots, float pitch, float cell, string name)
        {
            SlotMap.Result compact = SlotMap.Layout(ArmsPreset.Compact, slots, pitch, cell, 30f);
            foreach (float none in new[] { 0f, -5f, float.NaN, float.PositiveInfinity })
                Check(SameResult(compact, SlotMap.Layout(ArmsPreset.Preview, slots, pitch, cell, 30f, none)), $"{name}: a figure of {none} is exactly Compact");
            foreach (float w in SlotMap.FigureWidths)
            {
                SlotMap.Result r = SlotMap.Layout(ArmsPreset.Preview, slots, pitch, cell, 30f, w);
                string at = $"{name}, figure {w}";
                Check(!r.Figure && r.Sockets.Count == slots.Count && compact.Sockets.All(kv => Bits(kv.Value, r.Sockets[kv.Key])) && Bits(r.Runes, compact.Runes),
                    $"{at}: sockets and runes are where Compact has them");
                Check(Near(r.PanelW, compact.PanelW + SlotMap.FigureGap + w) && Bits(r.PanelH, compact.PanelH) && Bits(r.CellTop, compact.CellTop), $"{at}: the panel is wider by the gap and the frame");
                Check(Near(r.Doll.W, w) && r.Doll.H > 200f && r.Doll.Inside(r.PanelW, r.PanelH), $"{at}: the figure {r.Doll} is inside the panel");
                List<string> problems = SlotMap.Problems(r);
                Check(problems.Count == 0, $"{at}: no Problems ({string.Join("; ", problems)})");
            }
        }

        private static bool SameResult(SlotMap.Result a, SlotMap.Result b) =>
            Bits(a.PanelW, b.PanelW) && Bits(a.PanelH, b.PanelH) && a.Figure == b.Figure && Bits(a.CellTop, b.CellTop)
            && Bits(a.Doll, b.Doll) && Bits(a.Plaque, b.Plaque) && Bits(a.MainHand, b.MainHand) && Bits(a.OffHand, b.OffHand) && Bits(a.Runes, b.Runes) && Bits(a.Stats, b.Stats)
            && Bits(a.SatchelLabelY, b.SatchelLabelY) && Bits(a.PouchLabelY, b.PouchLabelY)
            && a.Sockets.Count == b.Sockets.Count && a.Sockets.All(kv => b.Sockets.TryGetValue(kv.Key, out SlotMap.Box o) && Bits(kv.Value, o));

        private static void Print(string title, List<SlotMap.SlotIn> slots)
        {
            SlotMap.Result r = SlotMap.Layout(ArmsPreset.Compact, slots);
            Console.WriteLine($"{title}: panel {r.PanelW} x {r.PanelH}, rune row {r.Runes}, cells start {r.CellTop} under the top");
            foreach (var kv in r.Sockets.OrderBy(kv => kv.Value.X).ThenBy(kv => kv.Value.Y)) Console.WriteLine($"    {kv.Key,-12} {kv.Value}");
        }

        private static int Main()
        {
            int[] sizes = { 9, 12, 16, 22, 30 };
            ArmsPreset[] figures = { ArmsPreset.UoBody, ArmsPreset.Grid };   // Strip removed in 0.13.0 (checked above to lay out as UoBody)
            (float pitch, float cell)[] bags = { (SlotMap.BagPitch, SlotMap.BagCell), (64f, 58f), (80f, 72f), (70f, 70f), (72.5f, 66.25f) };

            foreach (int size in sizes)
            {
                foreach (bool arrows in new[] { true, false })
                {
                    for (int variant = 0; variant < 3; variant++)
                    {
                        List<SlotMap.SlotIn> slots = Shuffled(Slots(size, arrows), variant);
                        string list = $"{size} slots{(arrows ? " with four arrow slots" : "")}, order {variant}";

                        foreach (ArmsPreset preset in figures)
                        {
                            string name = $"{preset}, {list}";
                            SlotMap.Result r = SlotMap.Layout(preset, slots);
                            List<string> problems = SlotMap.Problems(r);
                            Check(problems.Count == 0, $"{name}: no Problems ({string.Join("; ", problems)})");
                            Check(SameResult(r, SlotMap.Layout(preset, slots)), $"{name}: the same input gives the same output");
                            SameAsBefore(preset, slots, name);
                        }

                        foreach ((float pitch, float cell) in bags)
                        {
                            string name = $"Compact (pitch {pitch}, cell {cell}), {list}";
                            CompactRules(slots, pitch, cell, name);
                            GutterRules(slots, pitch, cell, name);
                            PreviewRules(slots, pitch, cell, "Preview, like " + name);
                            Check(SameResult(SlotMap.Layout(ArmsPreset.Compact, slots, pitch, cell), SlotMap.Layout(ArmsPreset.Compact, slots, pitch, cell)),
                                $"{name}: the same input gives the same output");
                        }
                    }
                }
            }

            // Compact at the edges: no slots, one, a full column, one over; and a bag that could not be measured.
            foreach (int few in new[] { 0, 1, 4, 5 })
            {
                CompactRules(Pool.Take(few).ToList(), SlotMap.BagPitch, SlotMap.BagCell, $"Compact, {few} slot(s)");
                GutterRules(Pool.Take(few).ToList(), SlotMap.BagPitch, SlotMap.BagCell, $"Compact, {few} slot(s)");
            }
            foreach (float bad in new[] { 0f, -5f, 12f, float.NaN })
            {
                SlotMap.Result r = SlotMap.Layout(ArmsPreset.Compact, Slots(12, false), bad, bad);
                List<string> problems = SlotMap.Problems(r);
                Check(problems.Count == 0 && r.Sockets.Count == 12, $"Compact with a pitch of {bad}: still sound ({string.Join("; ", problems)})");
            }

            // The numbers, for the two lists a player is most likely to have (vanilla's own cell: pitch 70, cell 64).
            Print("Compact, 9 slots (the game's own)", Pool.Take(6).Concat(Quick).ToList());
            Print("Compact, 12 slots (with Jewelcrafting and Backpacks)", Pool.Take(9).Concat(Quick).ToList());

            Console.WriteLine(_failed == 0 ? $"PASS: {_checks} of {_checks} checks" : $"FAIL: {_failed} failed of {_checks} checks");
            return _failed == 0 ? 0 : 1;
        }
    }
}
