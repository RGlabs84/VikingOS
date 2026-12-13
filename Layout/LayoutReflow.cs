using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BarrkUI.Layout
{
    // Makes a resized container's contents actually re-flow into the new box.
    //
    // WHY THIS HAS TO EXIST AT ALL.
    //
    // The Size channel changes a RectTransform's rect, and in a UI built the Unity way that is enough: a
    // LayoutGroup notices the rect changed and re-lays its children out. Valheim's item grids are not built
    // that way. They position their slots by hand, in code, once, at creation:
    //
    //     HotkeyBar.UpdateIcons       elementData.m_go.transform.localPosition
    //                                     = new Vector3(i * m_elementSpace, 0f, 0f);      (decompile 38858)
    //     InventoryGrid.UpdateGui     (go.transform as RectTransform).anchoredPosition
    //                                     = vector + new Vector2(j * m_elementSpace,
    //                                                            i * -m_elementSpace);    (decompile 40802)
    //
    // Neither object carries a LayoutGroup - confirmed in the live dump, where HotKeyBar's children sit at
    // pos(0,0), pos(70,0), pos(140,0) under a bare HotkeyBar component. So making the hotbar's box twice as
    // tall and half as wide did exactly what it said and nothing else: the box changed and the slots stayed
    // in their one hardcoded row, half of them now outside it. That is the "things arent auto sorting"
    // report, and no amount of work on the Size channel would have fixed it, because there was nothing
    // listening to the rect.
    //
    // So we do the re-flow ourselves, for containers whose children ARE a regular grid.
    //
    // WHY IT IS DETECTED RATHER THAN HARDCODED. Naming HotkeyBar and InventoryGrid would cover vanilla and
    // miss everything else - the tester profile alone has AzuExtendedPlayerInventory's quick access bar,
    // which is a second HotkeyBar instance under a different name, and equipment slot grids from other mods.
    // The shape is what matters, not the class: uniform children on a regular lattice. Derive says whether a
    // container has that shape, and anything that does not is left completely alone.
    //
    // WHAT TRIGGERS IT. The container's own visible width, compared against the width it had before any of
    // our adjustments. NOT "did the player resize this element", which was the first version and was wrong:
    // the inventory slots live under Player/PlayerGrid/Root, and what a player actually drags is the Player
    // panel three levels up. Root has no Size adjustment of its own - it widens because its anchors follow
    // its resized ancestor. Watching the rect catches both, and it is also what makes an ancestor's SCALE
    // change a non-event: scale multiplies the whole subtree uniformly, so nothing needs to re-flow.
    internal static class LayoutReflow
    {
        // Canvas units. Children must agree on their size to within this to count as a uniform grid.
        private const float SizeTolerance = 0.5f;

        // How far off its lattice point a child may sit and still be considered part of the pattern.
        private const float LatticeTolerance = 1f;

        // Two is enough, and it has to be: the vanilla hotbar holds exactly one element per BOUND item, so
        // a player with a hammer and a torch has a two-slot hotbar. Requiring three was why the vanilla bar
        // sat there unchanged while AzuExtendedPlayerInventory's four-slot bar - same component, same
        // prefab - re-flowed perfectly.
        //
        // What replaces the count as the safety check is SameNamedChildren below. A pair of equally-sized
        // icons deliberately placed side by side is a real thing in this UI and must not be mistaken for a
        // grid; a pair of clones of one prefab is never anything else.
        private const int MinChildren = 2;

        private sealed class Lattice
        {
            public bool Valid;            // false entries are remembered too, so a non-grid is not re-tested every frame
            public int ChildCount;        // re-derive when the container rebuilds its children
            public int LiveChildren;      // ...or merely shows or hides some of them
            public int FirstChildId;

            public RectTransform Container;
            public Vector2 Cell;          // uniform child size

            // SIGNED pitch: the distance AND the direction the grid grows, per axis. Status effects run
            // right to left (Hud.UpdateStatusEffects lays them out at -4 - column * spacing, decompile
            // 40471), and every vanilla grid runs top to bottom, so neither axis can be assumed positive.
            // Taking the sign from the data means the reading order is preserved whichever way it runs.
            public float StepX;
            public float StepY;

            public Vector2 Origin;        // anchoredPosition of the FIRST child in sibling order
            public int GridChildren;      // how many children we place
            public int OriginalColumns;   // how many columns the game itself used

            // The visible width this grid had when it was measured, which - because measuring happens in the
            // capture pass, before anything is written - is always the width the game and your other mods
            // intended. Every column decision is relative to this.
            public float BaselineWidth;

            public bool Applied;          // currently holding a non-vanilla arrangement
        }

        private static readonly Dictionary<string, Lattice> _lattices = new Dictionary<string, Lattice>();
        private static readonly List<RectTransform> _kids = new List<RectTransform>();
        private static readonly List<float> _axis = new List<float>();

        // Discovery re-runs on every world change, and a lattice describes one particular set of child
        // objects that no longer exists by then.
        public static void Forget()
        {
            _lattices.Clear();
        }

        // ---- the capture pass ---------------------------------------------------------------------------

        // Called for every element BEFORE anything is written this frame, which is what makes BaselineWidth
        // trustworthy. Measuring later would measure our own adjustment and adopt it as the game's intent -
        // the same class of bug that corrupted every saved offset in v0.0.1.
        //
        // Cheap on the overwhelming majority of elements: one dictionary lookup and two integer compares.
        public static void Observe(string id, RectTransform container)
        {
            if (!Configuration.ConfigManager.layoutReflowGrids.Value) return;

            int childCount = container.childCount;
            Survey(container, out int liveChildren, out int firstChildId);

            if (_lattices.TryGetValue(id, out Lattice existing)
                && existing.ChildCount == childCount
                && existing.LiveChildren == liveChildren
                && existing.FirstChildId == firstChildId)
            {
                existing.Container = container;
                return;
            }

            // The children have been replaced - HotkeyBar destroys and re-instantiates every slot whenever
            // the count changes, and InventoryGrid does the same when the inventory's dimensions change. The
            // frame after that rebuild is the one moment the positions are pristine, so it is the only
            // moment worth measuring the GEOMETRY: cell, pitch, direction, and how many columns the game
            // itself wants for this many items.
            Lattice lattice = Derive(container) ?? new Lattice();

            lattice.ChildCount = childCount;
            lattice.LiveChildren = liveChildren;
            lattice.FirstChildId = firstChildId;
            lattice.Container = container;
            lattice.BaselineWidth = VisibleWidth(container);

            if (existing != null)
            {
                // Carry the applied flag across a rebuild: the new children arrive at the game's
                // arrangement, so if we were re-flowing before, we still have work to do.
                lattice.Applied = existing.Applied;

                // And carry the BASELINE WIDTH, which is the fix for a re-flowed arrangement dissolving the
                // moment its item count changed. A status effect wearing off rebuilds the panel; the live
                // width we would measure here still contains the PLAYER'S resize, because our sizeDelta
                // write from last frame persists - only the children were replaced, not the box. Adopt that
                // as "what the game intended" and the resize delta reads as zero, the column count comes
                // out vanilla, and the stack the player built falls back to a row. The game never touches
                // this container's width, so the intent measured when the container was first seen - before
                // any of our writes - remains the truth for as long as the container lives.
                if (ReferenceEquals(existing.Container, container) && existing.BaselineWidth > 0f)
                {
                    lattice.BaselineWidth = existing.BaselineWidth;
                }
            }

            _lattices[id] = lattice;

            if (lattice.Valid)
            {
                TraceLattice(id, lattice);
            }
        }

        // A COLD METHOD ON PURPOSE (0.13.0, the per-frame allocation): a lambda that captures a parameter makes C# allocate its
        // closure when the method that holds it is ENTERED, whether or not the lambda ever runs. Inline in a method called for
        // every element every frame, that was one small object per element per frame with tracing off. Here it is made only
        // when the trace actually fires.
        private static void TraceLattice(string id, Lattice lattice) =>
            Diagnostics.Trace(() =>
                $"layout: {id} is a {lattice.OriginalColumns}-column grid of {lattice.Cell.x:0}x{lattice.Cell.y:0} " +
                $"cells at {lattice.StepX:0}x{lattice.StepY:0} pitch in {lattice.BaselineWidth:0} units - it will re-flow when resized");

        // ---- the re-flow pass ---------------------------------------------------------------------------

        // Runs after every element has been placed, and deliberately so: a container's children are
        // adjustable elements in their own right, so re-flowing in the middle of the main pass would be
        // undone a few entries later by a child's own write. Last write in the frame wins, and for a
        // container that has been resized it has to be this one.
        public static void ApplyAll()
        {
            if (!Configuration.ConfigManager.layoutReflowGrids.Value) return;

            foreach (KeyValuePair<string, Lattice> pair in _lattices)
            {
                Lattice lattice = pair.Value;
                if (!lattice.Valid) continue;

                RectTransform container = lattice.Container;
                if (container == null || !container.gameObject.activeInHierarchy) continue;

                try
                {
                    ApplyOne(lattice, container);
                }
                catch
                {
                    // A grid that cannot be laid out is left exactly where the game put it. Silent because
                    // this runs every frame and the element-level health register already covers the
                    // failures a player can act on.
                    lattice.Valid = false;
                }
            }
        }

        private static void ApplyOne(Lattice lattice, RectTransform container)
        {
            float width = VisibleWidth(container);
            if (float.IsNaN(width) || float.IsInfinity(width)) return;

            // WHY THE COLUMN COUNT IS COUNTED FROM THE GAME'S OWN, RATHER THAN FROM HOW MANY FIT.
            //
            // "Fit as many as the box holds" gives the wrong answer on the very first element anyone will
            // try. The vanilla hotbar's box is size(552,64) while eight 64-wide slots at 70 pitch span
            // (8-1)*70 + 64 = 554. Valheim's own box is two units too small for Valheim's own contents, so
            // "how many fit" says seven and the hotbar would wrap a slot the instant you touched it.
            //
            // Counting the CHANGE instead sidesteps every such off-by-a-bit: one column per pitch of width
            // gained or lost, from however many columns the game itself used. Drag a panel in by one slot
            // and it wraps by one slot; put the width back and you are exactly where you started.
            // Magnitude of the pitch, because a grid that grows leftwards still gains a column when its box
            // gets wider.
            int columns = Mathf.Clamp(
                lattice.OriginalColumns + Mathf.RoundToInt((width - lattice.BaselineWidth) / Mathf.Abs(lattice.StepX)),
                1,
                Mathf.Max(1, lattice.GridChildren));

            if (columns == lattice.OriginalColumns)
            {
                // Nothing to do - unless we were re-flowing a moment ago, in which case the children are
                // still holding OUR arrangement and nobody else will ever move them back. The game only
                // writes these positions when it rebuilds the slots.
                if (!lattice.Applied) return;

                lattice.Applied = false;
                Place(container, lattice, lattice.OriginalColumns);
                return;
            }

            lattice.Applied = true;
            Place(container, lattice, columns);
        }

        private static void Place(RectTransform container, Lattice lattice, int columns)
        {
            int index = 0;

            for (int i = 0; i < container.childCount; i++)
            {
                if (!(container.GetChild(i) is RectTransform child)) continue;
                if (!child.gameObject.activeSelf) continue;      // the parked prefab template is not a slot

                int col = index % columns;
                int row = index / columns;
                index++;

                // Sibling order is the reading order in both of the layouts this targets: the hotbar fills
                // left to right, and InventoryGrid's nested loop puts the row on the outside. Laying out in
                // sibling order therefore keeps slot 1 first and the number keys pointing at what they used
                // to - which matters, because InventoryGrid.GetButtonPos maps a slot to its inventory
                // coordinates by INDEX, not by position, so the arrangement is free to change but the order
                // is not.
                var target = new Vector2(
                    lattice.Origin.x + col * lattice.StepX,
                    lattice.Origin.y + row * lattice.StepY);

                if (child.anchoredPosition != target) child.anchoredPosition = target;
            }
        }

        // How wide this grid can actually be SEEN, which is not always its own rect.
        //
        // The player inventory's slots live in Player/PlayerGrid/Root, and Root is deliberately far wider
        // than the panel - 1024 units for a 566-unit panel in the live dump - because PlayerGrid carries a
        // RectMask2D and Root scrolls behind it. Measuring Root would have it fitting fifteen columns into
        // a panel that shows eight. The narrowest clipping ancestor is the honest answer, and using the same
        // measure for the baseline and for the live value keeps the comparison consistent whichever it is.
        private static float VisibleWidth(RectTransform rt)
        {
            float width = rt.rect.width;

            Transform t = rt.parent;
            while (t != null)
            {
                if (t is RectTransform parentRect)
                {
                    if (t.GetComponent<RectMask2D>() != null || t.GetComponent<Mask>() != null)
                    {
                        width = Mathf.Min(width, parentRect.rect.width);
                    }

                    if (t.GetComponent<Canvas>() != null) break;
                }

                t = t.parent;
            }

            return width;
        }

        // ---- detection -------------------------------------------------------------------------------

        // One pass over the children producing both re-derivation keys: how many are live, and which is
        // first. Counting the LIVE ones matters because Valheim leaves prefab templates parked in the
        // hierarchy - StatusEffects keeps an inactive SE_Template at (0,0) alongside its clones - and
        // showing or hiding a child never changes childCount.
        private static void Survey(RectTransform container, out int liveChildren, out int firstChildId)
        {
            liveChildren = 0;
            firstChildId = 0;

            for (int i = 0; i < container.childCount; i++)
            {
                if (!(container.GetChild(i) is RectTransform child)) continue;
                if (!child.gameObject.activeSelf) continue;

                if (firstChildId == 0) firstChildId = child.GetInstanceID();
                liveChildren++;
            }
        }

        private static void CollectLive(RectTransform container)
        {
            _kids.Clear();

            for (int i = 0; i < container.childCount; i++)
            {
                if (!(container.GetChild(i) is RectTransform child)) continue;

                // Inactive children are not part of the arrangement and must not be measured as part of it.
                // StatusEffects is the case that proves it: its inactive SE_Template sits at (0,0) while the
                // real effects are clones at -4, -104, -204. Include the template and the spacing reads as
                // 4 then 100 - not a lattice at all - and the whole panel is rejected. That is why the
                // status effects did not re-flow.
                if (!child.gameObject.activeSelf) continue;

                _kids.Add(child);
            }
        }

        private static Lattice Derive(RectTransform container)
        {
            CollectLive(container);

            if (_kids.Count < MinChildren) return null;
            if (!SameNamedChildren()) return null;

            Vector2 cell = _kids[0].rect.size;
            if (!(cell.x > 1f) || !(cell.y > 1f)) return null;

            foreach (RectTransform child in _kids)
            {
                Vector2 size = child.rect.size;
                if (Mathf.Abs(size.x - cell.x) > SizeTolerance) return null;
                if (Mathf.Abs(size.y - cell.y) > SizeTolerance) return null;

                Vector2 pos = child.anchoredPosition;
                if (float.IsNaN(pos.x) || float.IsNaN(pos.y)) return null;
                if (float.IsInfinity(pos.x) || float.IsInfinity(pos.y)) return null;
            }

            float stepX = DistinctStep(horizontal: true, out int columns, out float minX, out float maxX);
            float stepY = DistinctStep(horizontal: false, out int rows, out float minY, out float maxY);

            // A single row or a single column is still a grid - the vanilla hotbar is one row of eight. A
            // single POINT is not: that is a stack of children on top of each other, which is how Valheim
            // builds a lot of its layered icons, and re-flowing one would tear it apart.
            if (columns < 2 && rows < 2) return null;
            if (columns >= 2 && float.IsNaN(stepX)) return null;
            if (rows >= 2 && float.IsNaN(stepY)) return null;

            // The missing axis borrows the other one's gap, so a one-row hotbar wrapped into two rows gets
            // the same spacing between the rows that it has between the slots. Magnitudes only - the sign
            // is decided below, and an axis with nothing on it has no direction to read.
            if (columns < 2) stepX = cell.x + (Mathf.Abs(stepY) - cell.y);
            if (rows < 2) stepY = cell.y + (Mathf.Abs(stepX) - cell.x);

            if (!(stepX > 0.5f) || !(stepY > 0.5f)) return null;

            // DIRECTION. The first child in sibling order is slot one, so the grid grows AWAY from it: if
            // slot one is at the leftmost column the grid runs left to right, and if it is at the rightmost
            // it runs right to left. The status effects run right to left -
            //
            //     rectTransform.anchoredPosition = new Vector3(-4f - column * m_statusEffectSpacing,
            //                                                  -row * m_statusEffectSpacing, 0f);
            //                                                                    (decompile 40471)
            //
            // - and every vanilla grid runs top to bottom, so neither axis can be assumed positive. Reading
            // the direction off the data keeps slot one in slot one's place whichever way it runs, and a
            // one-row grid wrapping for the first time inherits "downwards" as the sane default.
            Vector2 origin = _kids[0].anchoredPosition;

            if (columns >= 2 && Mathf.Abs(origin.x - maxX) < Mathf.Abs(origin.x - minX)) stepX = -stepX;
            stepY = (rows >= 2 && Mathf.Abs(origin.y - minY) < Mathf.Abs(origin.y - maxY)) ? stepY : -stepY;

            // Every child has to sit ON the lattice, not merely near it. Without this a panel holding a few
            // equally-sized but deliberately placed icons would be mistaken for a grid and get rearranged.
            foreach (RectTransform child in _kids)
            {
                float fx = (child.anchoredPosition.x - origin.x) / stepX;
                float fy = (child.anchoredPosition.y - origin.y) / stepY;

                if (Mathf.Abs(fx - Mathf.Round(fx)) * Mathf.Abs(stepX) > LatticeTolerance) return null;
                if (Mathf.Abs(fy - Mathf.Round(fy)) * Mathf.Abs(stepY) > LatticeTolerance) return null;

                // A negative index means the pattern does not start where sibling order says it does, so
                // laying it out from here would move slot one. Not a grid we understand; leave it alone.
                if (Mathf.Round(fx) < -0.5f || Mathf.Round(fy) < -0.5f) return null;
            }

            return new Lattice
            {
                Valid = true,
                Cell = cell,
                StepX = stepX,
                StepY = stepY,
                Origin = origin,
                GridChildren = _kids.Count,
                OriginalColumns = Mathf.Max(1, columns)
            };
        }

        // Grid slots are clones of one prefab, and that is a far better test than counting them. Two
        // equally-sized icons deliberately placed side by side are a real thing in this UI; two clones of
        // HotKeyElement are never anything but a hotbar. This is what lets MinChildren drop to 2 without
        // the detector starting to guess.
        private static bool SameNamedChildren()
        {
            string name = _kids[0].name;

            for (int i = 1; i < _kids.Count; i++)
            {
                if (!string.Equals(_kids[i].name, name, System.StringComparison.Ordinal)) return false;
            }

            return true;
        }

        // The pitch along one axis, or NaN if the distinct positions are not evenly spaced. Also reports how
        // many distinct positions there were, which for the x axis is the grid's original column count.
        private static float DistinctStep(bool horizontal, out int count, out float min, out float max)
        {
            _axis.Clear();

            foreach (RectTransform child in _kids)
            {
                float v = horizontal ? child.anchoredPosition.x : child.anchoredPosition.y;

                bool seen = false;
                foreach (float existing in _axis)
                {
                    if (Mathf.Abs(existing - v) <= LatticeTolerance) { seen = true; break; }
                }

                if (!seen) _axis.Add(v);
            }

            _axis.Sort();

            count = _axis.Count;
            min = _axis.Count > 0 ? _axis[0] : 0f;
            max = _axis.Count > 0 ? _axis[_axis.Count - 1] : 0f;

            if (_axis.Count < 2) return float.NaN;

            float step = _axis[1] - _axis[0];
            if (step <= 0f) return float.NaN;

            for (int i = 2; i < _axis.Count; i++)
            {
                if (Mathf.Abs((_axis[i] - _axis[i - 1]) - step) > LatticeTolerance) return float.NaN;
            }

            return step;
        }
    }
}
