using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace BarrkUI.Layout
{
    // The layout engine: what actually moves and resizes vanilla UI elements.
    //
    // THE PERSISTENCE MODEL, and why it is resolution-independent for free.
    //
    // Every vanilla UI canvas carries a GuiScaler (assembly_guiutils), which each Update sets
    //
    //     canvas.scaleFactor = min(Screen.width / 1920, Screen.height / 1080) * GuiScale
    //
    // Because of the min(), the canvas measured in CANVAS UNITS is exactly 1920x1080 at any 16:9
    // resolution - 1080p, 1440p and 4K are literally the same coordinate space. Verified in a live dump at
    // 2560x1440: scaleFactor 1.3333, "canvas rect in canvas units = 1920 x 1080". Off 16:9 one axis grows
    // (21:9 gives ~2580x1080, 4:3 gives 1920x1440) and the other stays at the reference value.
    //
    // So we do NOT store absolute positions. We store, per element:
    //
    //     offset  - a delta in canvas units, added to the element's own baseline anchoredPosition
    //     scale   - a multiplier on the element's own baseline localScale
    //
    // A delta in canvas units is the same physical size at every 16:9 resolution, and because it is applied
    // on top of the element's EXISTING anchor - vanilla already anchors the minimap to the top-right, the
    // bars to the bottom-centre, the crafting panel to the top-right - it stays glued to the right corner
    // when the aspect ratio changes too. The anchors do the aspect work; we only ever nudge from them.
    //
    // Storing a delta rather than an absolute also means we COMPOSE with other mods instead of fighting
    // them. The tester profile has Hygge moving the chat box and AzuExtendedPlayerInventory moving the
    // hotbar; a baseline captured live picks both up as the starting point, so "reset" returns to what that
    // player's other mods intended rather than to vanilla.
    //
    // WHEN WE WRITE. Unity's order is Update -> Animator write-back -> LateUpdate, so LateUpdate is the
    // earliest point at which our value cannot be overwritten by an animation in the same frame. Several of
    // these elements are animator-driven (health/stamina/eitr/adrenaline panels carry clips, the inventory
    // root plays inventory_show/hide), so everything is written in LateUpdate. Untouched elements - offset
    // zero and scale one - are never written to at all.
    internal static class LayoutEngine
    {
        private const float MinVisiblePixels = 32f;
        private const float MaxOffset = 4000f;
        private const float MinScale = 0.2f;
        private const float MaxScale = 5f;

        // Baseline capture. An element must sit still for this many consecutive frames before its position
        // is trusted as a baseline, because "the first frame it is alive" is exactly when the intro
        // animations play. But an element the game moves continuously would then never be captured at all,
        // so after MaxCaptureWait frames of watching, the current pose is taken as the best available.
        private const int StableCaptureFrames = 3;
        private const int MaxCaptureWait = 60;
        private const float StableEpsilon = 0.01f;   // squared canvas units - animator idle jitter, not movement

        // Canvas units. Below this a box has no interior left to grab, so a resize that would produce it is
        // refused outright rather than clamped - clamping would let the drag continue silently doing nothing.
        private const float MinSize = 12f;

        private sealed class Baseline
        {
            public int InstanceId;
            public Vector2 AnchoredPosition;
            public Vector3 LocalScale;
            public Quaternion LocalRotation;
            public Vector2 SizeDelta;
        }

        private sealed class Entry
        {
            public LayoutTarget Target;
            public Vector2 Offset;
            public float Scale = 1f;
            public float Rotation;        // degrees around z, added to the element's own rotation
            public Vector2 Size;          // added to the element's own sizeDelta - resizes the BOX, not its contents

            public Baseline Baseline;
            public RectTransform Cached;
            public bool Warned;

            // Tracked per channel, not as one flag, because the three are independent: an element whose
            // POSITION the player moved must still be free to have its rotation driven by the game.
            // Valheim rotates several UI elements at runtime - the minimap wind marker, the player marker,
            // the ship rudder - and writing an unchanged rotation back every frame would freeze them.
            public bool AppliedPosition;
            public bool AppliedScale;
            public bool AppliedRotation;
            public bool AppliedSize;

            // Baseline candidacy - see Capture. A baseline is only committed once the element has held the
            // same position for a few consecutive frames, so a pose caught mid-animation is never adopted
            // as "where this element belongs".
            public Vector2 PendingPosition;
            public int PendingStreak;     // consecutive frames at PendingPosition
            public int PendingTotal;      // frames spent waiting in all, so a forever-moving element still resolves
        }

        private static readonly List<Entry> _entries = new List<Entry>();
        private static readonly Dictionary<string, Entry> _byId = new Dictionary<string, Entry>();

        private static int _discoveredForScene = -1;

        // The session the current entries were built in. A re-discovery inside the same session (RediscoverSoon:
        // the Hall of Arms adds its objects on the first inventory open, or Element Depth changes) carries each
        // surviving entry's measured state over; only a new session starts from scratch. See EnsureDiscovered.
        private static int _entriesSession = -1;

        public static IReadOnlyList<LayoutTarget> Targets => LayoutDiscovery.All;
        public static int ElementCount => _entries.Count;

        public static int CustomisedCount
        {
            get
            {
                int n = 0;
                foreach (Entry entry in _entries)
                {
                    if (IsCustomised(entry)) n++;
                }
                return n;
            }
        }

        // ---- setup ---------------------------------------------------------------------------------------

        public static void Init()
        {
            LayoutStore.Load();
        }

        // Forces the next frame to rebuild the element list from scratch. Used when something changes what
        // discovery WOULD find rather than what it did find - Element Depth being the one case.
        //
        // Safe at any moment, including from a config callback mid-frame, because it only invalidates: the
        // rebuild itself happens where it always has, inside EnsureDiscovered on the next pass. Positions
        // survive it untouched - they live in LayoutStore keyed by path, and are re-attached to whatever
        // discovery finds this time.
        public static void RediscoverSoon()
        {
            _discoveredForScene = -1;
        }

        // Discovery needs the in-world singletons, so it runs on the first live frame of each session
        // rather than at plugin load.
        private static void EnsureDiscovered()
        {
            if (_discoveredForScene == SessionState.SessionId) return;
            _discoveredForScene = SessionState.SessionId;

            // 0.11.3: a re-discovery in the SAME session must not re-measure what it already measured. The rebuilt
            // entries used to start with no baseline, so the next capture measured every adjusted element where
            // we had already moved it - baseline + offset - and then added the offset again on top: every element
            // moved in F10 jumped by its own offset the first time the inventory opened (the Hall of Arms builds
            // then and calls RediscoverSoon), found with Runic's spell bar and proved on the vanilla health panel
            // (+100,+50 became +200,+100). So within a session each entry's baseline, its live adjustments (they
            // may be newer than the last Commit) and its applied flags carry over by id. The baseline still checks
            // its InstanceId against what the path resolves to now, so an element the game or a mod rebuilt in
            // between is measured afresh; only a new session (other objects entirely) starts clean.
            bool sameSession = _entriesSession == SessionState.SessionId;
            Dictionary<string, Entry> previous = sameSession && _byId.Count > 0 ? new Dictionary<string, Entry>(_byId) : null;
            _entriesSession = SessionState.SessionId;

            LayoutDiscovery.Discover();
            if (previous == null)
            {
                LayoutReflow.Forget();      // a lattice describes child objects that no longer exist
                LayoutBars.Forget();        // and the Hud instance those bar roots belonged to is gone too
                LayoutUpright.Forget();     // and so are the text nodes we were holding upright
            }

            _entries.Clear();
            _byId.Clear();

            foreach (LayoutTarget target in LayoutDiscovery.All)
            {
                // Duplicate sibling names are possible ("Misc(Clone)" appears 16 times under the build hud),
                // and two entries sharing an id would make the saved layout ambiguous. First one wins;
                // the rest stay at their defaults rather than silently inheriting someone else's offset.
                if (_byId.ContainsKey(target.Id)) continue;

                var entry = new Entry { Target = target };

                if (previous != null && previous.TryGetValue(target.Id, out Entry old))
                {
                    entry.Offset = old.Offset;
                    entry.Scale = old.Scale;
                    entry.Rotation = old.Rotation;
                    entry.Size = old.Size;
                    entry.Baseline = old.Baseline;
                    entry.Warned = old.Warned;
                    entry.AppliedPosition = old.AppliedPosition;
                    entry.AppliedScale = old.AppliedScale;
                    entry.AppliedRotation = old.AppliedRotation;
                    entry.AppliedSize = old.AppliedSize;
                }
                else if (LayoutStore.TryGet(target.Id, out Vector2 offset, out float scale, out float rotation, out Vector2 size))
                {
                    entry.Offset = ClampOffset(offset);
                    entry.Scale = Mathf.Clamp(scale, MinScale, MaxScale);
                    entry.Rotation = NormaliseAngle(rotation);
                    entry.Size = ClampOffset(size);
                }

                _entries.Add(entry);
                _byId[target.Id] = entry;
            }

            Diagnostics.Health("Layout engine", true,
                $"{_entries.Count} adjustable elements found, {LayoutStore.Count} customised");
        }

        // ---- the per-frame pass --------------------------------------------------------------------------

        public static void LateUpdate()
        {
            if (!SessionState.PlayerReady) return;

            EnsureDiscovered();

            // A layout tried before this profile's first world is put in place now, after discovery: the same path the F10
            // preset row takes, once the screen has been measured. Returns at once when nothing is waiting.
            ShippedLayout.ApplyDeferred();

            // PASS ONE: measure everything, before anything is written.
            //
            // Baselines used to be captured lazily inside the apply loop, which was subtly wrong for any
            // element under a resized ancestor: discovery is depth-first, so the ancestor had already been
            // written by the time its descendant was measured, and the descendant recorded OUR geometry as
            // the game's. Rect changes propagate to children the moment sizeDelta is set, so there is no
            // frame of grace. Separating the passes makes "the baseline is what the game intended" true by
            // construction rather than by luck of iteration order.
            for (int i = 0; i < _entries.Count; i++)
            {
                try
                {
                    Capture(_entries[i]);
                }
                catch
                {
                    // Reported by the apply pass below, which reaches the same element a moment later.
                }
            }

            // PASS TWO: write. Depth-first order matters here beyond tidiness - it is what makes the
            // outermost rotated element the one that gets to keep a shared text node upright.
            LayoutUpright.BeginFrame();

            for (int i = 0; i < _entries.Count; i++)
            {
                try
                {
                    ApplyOne(_entries[i]);
                }
                catch (Exception ex)
                {
                    // One bad element must never stop the other several hundred, and must never spam:
                    // report it once through the health register and then leave it alone.
                    if (!_entries[i].Warned)
                    {
                        _entries[i].Warned = true;
                        Diagnostics.Health(_entries[i].Target.Label, false,
                            $"could not be laid out and has been left alone. Reason: {ex.Message}");
                    }
                }
            }

            // PASS THREE: re-flow the contents of anything whose box ended up a different width.
            LayoutReflow.ApplyAll();
        }

        // Measure, never write. Split out of ApplyOne so that every baseline in the frame is taken before
        // any of them is acted on - see the comment in LateUpdate.
        private static void Capture(Entry entry)
        {
            // The paperdoll skin holds this element: it is neither measured nor written until the skin lets go.
            if (Skin.PaperdollSkin.Holds(entry.Target.Leaf)) return;

            RectTransform rt = Resolve(entry);

            if (rt == null)
            {
                entry.Baseline = null;
                entry.AppliedPosition = false;
                entry.AppliedScale = false;
                entry.AppliedRotation = false;
                entry.AppliedSize = false;
                return;
            }

            // 0.11.4: a baseline belongs to ONE object. When the path now resolves to a different object - a panel
            // destroyed and rebuilt under the same name in the same frame, so the path was never seen empty -
            // the old baseline used to stay in place while the new object waited out its stable frames, and
            // ApplyOne wrote "old baseline + offset" to it. The capture then measured THAT pose, offset already
            // inside it, and added the offset a second time. The old baseline is dropped here, and the applied
            // flags with it (we have written nothing to the new object, so there is nothing to put back), so
            // the new object is measured untouched and the adjustment lands on it once. Safe because it fires
            // only on a resolved, live object whose id differs: a null/destroyed target returns above, an
            // inactive one keeps its baseline while it is the same object, and the first capture has none.
            if (entry.Baseline != null && entry.Baseline.InstanceId != rt.GetInstanceID())
            {
                entry.Baseline = null;
                entry.AppliedPosition = false;
                entry.AppliedScale = false;
                entry.AppliedRotation = false;
                entry.AppliedSize = false;
                entry.PendingStreak = 0;
                entry.PendingTotal = 0;
            }

            if (entry.Baseline == null)
            {
                // Never capture from an object that is hidden: several of these are posed off-screen by an
                // animator's "hidden" clip while inactive, and capturing that pose as the baseline would
                // permanently bake the hidden position in as "where this element belongs".
                if (!rt.gameObject.activeInHierarchy)
                {
                    entry.PendingStreak = 0;
                    entry.PendingTotal = 0;
                    return;
                }

                if (!IsFinite(rt.anchoredPosition) || !IsFinite(rt.localScale)) return;

                // Nor from an object that is still MOVING. Several panels play an intro clip on their first
                // live frames - which is precisely when a new element is first seen - and one sample cannot
                // tell "settled" from "mid-slide". A pose caught mid-animation becomes a baseline that is
                // different every session, and every saved offset lands relative to it: the layout comes
                // back a little wrong each time, in a different way each time. So a baseline is committed
                // only after the element holds one position for a few consecutive frames, with a generous
                // upper bound so an element the game never stops moving still gets its best-effort capture
                // instead of being silently unadjustable.
                Vector2 pos = rt.anchoredPosition;

                if (entry.PendingStreak == 0 || (pos - entry.PendingPosition).sqrMagnitude > StableEpsilon)
                {
                    entry.PendingPosition = pos;
                    entry.PendingStreak = 1;
                }
                else
                {
                    entry.PendingStreak++;
                }

                entry.PendingTotal++;

                if (entry.PendingStreak < StableCaptureFrames && entry.PendingTotal < MaxCaptureWait) return;

                if (entry.PendingTotal >= MaxCaptureWait && entry.PendingStreak < StableCaptureFrames)
                {
                    Diagnostics.Trace(() =>
                        $"layout: {entry.Target.Label} never held still - baseline captured from a moving pose");
                }

                entry.PendingStreak = 0;
                entry.PendingTotal = 0;

                entry.Baseline = new Baseline
                {
                    InstanceId = rt.GetInstanceID(),
                    AnchoredPosition = pos,
                    LocalScale = rt.localScale,
                    LocalRotation = rt.localRotation,
                    SizeDelta = rt.sizeDelta
                };
            }

            if (rt.gameObject.activeInHierarchy) LayoutReflow.Observe(entry.Target.Id, rt);
        }

        private static void ApplyOne(Entry entry)
        {
            // The paperdoll skin holds this element (see Capture).
            if (Skin.PaperdollSkin.Holds(entry.Target.Leaf)) return;

            RectTransform rt = Resolve(entry);

            // Both are the capture pass's verdict: no transform, or one it declined to measure because the
            // object was hidden and would have baked its hidden pose in as its home.
            // Third condition: a baseline measured on another object is not this one's (Capture drops it, but
            // never write on the strength of it in the meantime - see Capture).
            if (rt == null || !HasBaselineFor(entry, rt)) return;

            // Each channel is written ONLY while it is actually adjusted. An element the player has never
            // touched is never written to at all - which is not just an optimisation: it means VikingOS is
            // invisible to other mods until you customise something, so nothing can be blamed on us that we
            // did not do. The one-shot "put it back" branch exists because skipping straight to doing
            // nothing after a reset would strand the element at the last value we wrote.

            // PIVOT COMPENSATION - "scale and rotate in place".
            //
            // A RectTransform scales and rotates about its PIVOT, not its centre, and vanilla's pivots are
            // all over the place: the health panel's is (0,1), its top-left corner. Scale that panel up and
            // it does not grow in place, it grows down and to the right, sliding away from where it was.
            // Rotate it and it swings around its corner and leaves the screen entirely. Both read as "the
            // control is broken" even though the transform is doing exactly what it was asked.
            //
            // The rect centre sits at c = ((0.5 - pivot.x) * w, (0.5 - pivot.y) * h) in local space, so in
            // parent space the centre is anchoredPosition + R*S*c. Holding that fixed across a change from
            // (R0,S0) to (R1,S1) needs anchoredPosition shifted by R0*S0*c - R1*S1*c. That is the whole
            // trick, and it covers scale and rotation in one expression.
            //
            // It is computed fresh every frame rather than folded into the stored offset, which matters:
            // the player's own offset stays exactly what they dragged, and undoing a rotation restores the
            // position by itself instead of leaving a compensation baked in behind it.
            Vector2 pivotCompensation = Vector2.zero;

            bool scaled = !Mathf.Approximately(entry.Scale, 1f);
            bool rotated = !Mathf.Approximately(entry.Rotation, 0f);
            Quaternion rotationTarget = entry.Baseline.LocalRotation * Quaternion.Euler(0f, 0f, entry.Rotation);

            if ((scaled || rotated) && Configuration.ConfigManager.layoutTransformInPlace.Value)
            {
                Rect rect = rt.rect;
                var centre = new Vector3((0.5f - rt.pivot.x) * rect.width, (0.5f - rt.pivot.y) * rect.height, 0f);

                Vector3 before = entry.Baseline.LocalRotation * Vector3.Scale(centre, entry.Baseline.LocalScale);
                Vector3 after = rotationTarget * Vector3.Scale(centre, entry.Baseline.LocalScale * entry.Scale);

                pivotCompensation = before - after;
                if (!IsFinite(pivotCompensation)) pivotCompensation = Vector2.zero;
            }

            if (entry.Offset != Vector2.zero || pivotCompensation != Vector2.zero)
            {
                entry.AppliedPosition = true;
                Vector2 target = entry.Baseline.AnchoredPosition + entry.Offset + pivotCompensation;
                if (rt.anchoredPosition != target) rt.anchoredPosition = target;
            }
            else if (entry.AppliedPosition)
            {
                entry.AppliedPosition = false;
                rt.anchoredPosition = entry.Baseline.AnchoredPosition;
            }

            if (scaled)
            {
                entry.AppliedScale = true;
                Vector3 targetScale = entry.Baseline.LocalScale * entry.Scale;
                if (rt.localScale != targetScale) rt.localScale = targetScale;
            }
            else if (entry.AppliedScale)
            {
                entry.AppliedScale = false;
                rt.localScale = entry.Baseline.LocalScale;
            }

            // Composed onto the element's own rotation rather than replacing it, so an element vanilla spawns
            // at an angle keeps that angle and the adjustment reads as a relative turn.
            if (rotated)
            {
                entry.AppliedRotation = true;
                if (rt.localRotation != rotationTarget) rt.localRotation = rotationTarget;
            }
            else if (entry.AppliedRotation)
            {
                entry.AppliedRotation = false;
                rt.localRotation = entry.Baseline.LocalRotation;
            }

            // Turning a panel turns its labels too, which is correct and unreadable. This cancels the
            // rotation back out of the text alone, at any depth - including nodes far below the two levels
            // discovery reaches, which is where the health and stamina numbers live.
            LayoutUpright.Apply(entry.Target.Id, rt, entry.Rotation);

            // SIZE is the fourth channel and is NOT the same thing as scale. Scale magnifies an element and
            // everything drawn inside it, text included. Size changes the box and lets the contents respond
            // - which is what dragging a window corner does in any desktop UI.
            //
            // How much responds is decided by each child's anchors, not by us: a child anchored to stretch
            // (0,0)..(1,1) follows the new rect exactly, while a child on a point anchor keeps its own size
            // and simply sits at a new offset from that anchor. Valheim's panels use both, so a resized
            // panel reflows its backgrounds and lists while its labels and icons stay their own size. That
            // is the correct behaviour, and it is why both channels exist rather than one.
            //
            // The exception is an element whose width the game recomputes every frame from a stat - the
            // four stat bars. Writing their width here would pin them and stop them growing with max
            // health, so it is left to LayoutBars, which adds the same delta to Valheim's own calculation
            // instead. Height is unaffected either way: SetSizeWithCurrentAnchors(Horizontal, ...) does not
            // touch it.
            bool widthDriven = LayoutBars.IsWidthDriven(rt);

            if (entry.Size != Vector2.zero)
            {
                entry.AppliedSize = true;
                Vector2 targetSize = ClampSize(entry.Baseline.SizeDelta + entry.Size);
                if (widthDriven) targetSize.x = rt.sizeDelta.x;
                if (rt.sizeDelta != targetSize) rt.sizeDelta = targetSize;
            }
            else if (entry.AppliedSize)
            {
                entry.AppliedSize = false;
                Vector2 restored = entry.Baseline.SizeDelta;
                if (widthDriven) restored.x = rt.sizeDelta.x;
                rt.sizeDelta = restored;
            }
        }

        // ---- clamping ------------------------------------------------------------------------------------
        //
        // THIS IS NEVER CALLED FROM THE PER-FRAME PASS, and that is the whole point.
        //
        // v0.0.1 clamped every element against the screen every frame. Valheim hides the HUD by moving
        // hudroot to x=10000 (Hud.s_notVisiblePosition, decompile 39285) and that happens during every load
        // screen - so on each relog the clamp saw every element sitting 13,000 pixels off the right of the
        // screen, "corrected" it by the maximum allowed offset, and wrote that to disk. The result was a
        // layout where everything was shoved off screen, permanently, and it got worse on every relog.
        //
        // The fix is not a better off-screen test. It is that an automatic process must never write to a
        // saved layout. Clamping now happens only while the player is in edit mode, looking at the thing
        // being clamped - the one moment we can be sure the UI is actually on screen and that a correction
        // is what they want.

        private static readonly Vector3[] _corners = new Vector3[4];

        // The screen-space axis-aligned bounding box of a RectTransform.
        //
        // GetWorldCorners returns bottom-left/top-left/top-right/bottom-right in the transform's OWN
        // rotation, so on a rotated element corner[0] is not the minimum - the live dump has plenty of
        // rotated UI (the minimap player and wind markers, the food bars, the ship rudder icons). Taking
        // min/max across all four is the only ordering-independent way to get the box.
        //
        // For a ScreenSpaceOverlay canvas - which every vanilla UI canvas is, confirmed in the dump - world
        // coordinates ARE screen pixels, so no camera projection is needed.
        private static Rect ScreenAabb(RectTransform rt)
        {
            rt.GetWorldCorners(_corners);

            float minX = _corners[0].x, maxX = _corners[0].x;
            float minY = _corners[0].y, maxY = _corners[0].y;

            for (int i = 1; i < 4; i++)
            {
                if (_corners[i].x < minX) minX = _corners[i].x;
                if (_corners[i].x > maxX) maxX = _corners[i].x;
                if (_corners[i].y < minY) minY = _corners[i].y;
                if (_corners[i].y > maxY) maxY = _corners[i].y;
            }

            return new Rect(minX, minY, maxX - minX, maxY - minY);
        }

        // Pull an element back on screen if a drag has taken it entirely off. Call only from edit mode.
        public static void ClampToScreen(LayoutTarget target)
        {
            // The paperdoll skin holds this element: its pose and offset are not written while the skin holds it.
            if (Skin.PaperdollSkin.Holds(target.Leaf)) return;

            // A minimised or mid-resize screen reports 0 for a frame. This method WRITES entry.Offset -
            // which reaches layout.json on the next Commit - so against a degenerate screen it would pull
            // every touched element toward a point, the 0.0.1 disaster in miniature. Nothing real to clamp
            // to means nothing to do. CHECK-ON-THIS.md §3 (2026-08-14).
            if (Screen.width < 1 || Screen.height < 1) return;

            if (!_byId.TryGetValue(target.Id, out Entry entry) || entry.Baseline == null) return;

            RectTransform rt = Resolve(entry);
            if (rt == null || !rt.gameObject.activeInHierarchy || !HasBaselineFor(entry, rt)) return;

            Rect box = ScreenAabb(rt);
            if (!IsFinite(box)) return;

            if (box.Overlaps(new Rect(0f, 0f, Screen.width, Screen.height))) return;

            float pushX = 0f;
            float pushY = 0f;

            if (box.xMax < MinVisiblePixels) pushX = MinVisiblePixels - box.xMax;
            else if (box.xMin > Screen.width - MinVisiblePixels) pushX = (Screen.width - MinVisiblePixels) - box.xMin;

            if (box.yMax < MinVisiblePixels) pushY = MinVisiblePixels - box.yMax;
            else if (box.yMin > Screen.height - MinVisiblePixels) pushY = (Screen.height - MinVisiblePixels) - box.yMin;

            if (pushX == 0f && pushY == 0f) return;

            // The push is in screen pixels; anchoredPosition is in the PARENT's local units. The parent's
            // lossyScale is the conversion - not the canvas scale factor, because an element may sit under
            // additional scaled parents.
            Vector2 unitsPerPixel = UnitsPerPixel(rt);
            entry.Offset = ClampOffset(entry.Offset + new Vector2(pushX * unitsPerPixel.x, pushY * unitsPerPixel.y));

            rt.anchoredPosition = entry.Baseline.AnchoredPosition + entry.Offset;

            Diagnostics.Trace(() => $"layout: {entry.Target.Label} was fully off screen, pulled back");
        }

        // Push an element FULLY back inside the screen, best effort - a stronger promise than ClampToScreen,
        // which rescues only a box dragged entirely off and deliberately leaves a partial overhang alone
        // (parking a panel half off the edge is a legitimate arrangement). This one is for the chat
        // ensemble, where an overhang is never an arrangement - it is the input line you cannot read -
        // and the caller decides which elements deserve the stronger rule. Margin keeps the shared frame's
        // band on screen too, not just the box it wraps.
        public static void FitOnScreen(LayoutTarget target, float margin)
        {
            // The paperdoll skin holds this element: its pose and offset are not written while the skin holds it.
            if (Skin.PaperdollSkin.Holds(target.Leaf)) return;

            // Same degenerate-screen guard as ClampToScreen, for the same reason: this writes entry.Offset,
            // which reaches layout.json. CHECK-ON-THIS.md §3 (2026-08-14).
            if (Screen.width < 1 || Screen.height < 1) return;

            if (!_byId.TryGetValue(target.Id, out Entry entry) || entry.Baseline == null) return;

            RectTransform rt = Resolve(entry);
            if (rt == null || !rt.gameObject.activeInHierarchy || !HasBaselineFor(entry, rt)) return;

            Rect box = ScreenAabb(rt);
            if (!IsFinite(box)) return;

            float pushX = 0f;
            float pushY = 0f;

            // Right/top overhang first, then left/bottom wins for a box bigger than the screen - the side
            // where reading starts is the one to keep.
            if (box.xMax > Screen.width - margin) pushX = (Screen.width - margin) - box.xMax;
            if (box.xMin + pushX < margin) pushX = margin - box.xMin;

            if (box.yMax > Screen.height - margin) pushY = (Screen.height - margin) - box.yMax;
            if (box.yMin + pushY < margin) pushY = margin - box.yMin;

            if (Mathf.Abs(pushX) < 0.5f && Mathf.Abs(pushY) < 0.5f) return;

            Vector2 unitsPerPixel = UnitsPerPixel(rt);
            entry.Offset = ClampOffset(entry.Offset + new Vector2(pushX * unitsPerPixel.x, pushY * unitsPerPixel.y));

            rt.anchoredPosition = entry.Baseline.AnchoredPosition + entry.Offset;

            Diagnostics.Trace(() => $"layout: {entry.Target.Label} hung off the screen edge, pulled fully back on");
        }

        // ---- geometry, for the editor ---------------------------------------------------------------------

        // Where an element currently sits on screen, and how many canvas units one screen pixel is worth for
        // it. The editor needs both: the first to draw and hit-test a handle, the second to turn a mouse
        // drag measured in pixels into an offset measured in canvas units.
        public static bool TryGetScreenRect(LayoutTarget target, out Rect screenRect, out Vector2 unitsPerPixel)
        {
            screenRect = default;
            unitsPerPixel = Vector2.one;

            if (target == null || !_byId.TryGetValue(target.Id, out Entry entry)) return false;

            RectTransform rt = Resolve(entry);
            if (rt == null || !rt.gameObject.activeInHierarchy) return false;

            Rect box = ScreenAabb(rt);
            if (!IsFinite(box)) return false;

            // Elements hidden by being parked off screen (Hud.SetVisible parks hudroot at x=10000) must not
            // produce handles - they would all pile up far off the right edge and be undraggable anyway.
            if (!box.Overlaps(new Rect(-Screen.width, -Screen.height, Screen.width * 3f, Screen.height * 3f))) return false;

            unitsPerPixel = UnitsPerPixel(rt);
            screenRect = box;
            return true;
        }

        // Derived from the PARENT's lossyScale rather than the canvas scale factor, because an element can
        // sit under further scaled parents - and because the element's own localScale, which we are about to
        // change, must not enter the conversion.
        private static Vector2 UnitsPerPixel(RectTransform rt)
        {
            Vector3 parentScale = rt.parent != null ? rt.parent.lossyScale : Vector3.one;
            return new Vector2(
                Mathf.Abs(parentScale.x) > 0.0001f ? 1f / parentScale.x : 1f,
                Mathf.Abs(parentScale.y) > 0.0001f ? 1f / parentScale.y : 1f);
        }

        // ---- editing -------------------------------------------------------------------------------------

        public static void Nudge(LayoutTarget target, Vector2 deltaCanvasUnits)
        {
            if (!_byId.TryGetValue(target.Id, out Entry entry)) return;
            entry.Offset = ClampOffset(entry.Offset + deltaCanvasUnits);
        }

        public static void SetScale(LayoutTarget target, float scale)
        {
            if (!_byId.TryGetValue(target.Id, out Entry entry)) return;
            entry.Scale = Mathf.Clamp(scale, MinScale, MaxScale);
        }

        public static float GetScale(LayoutTarget target)
        {
            return _byId.TryGetValue(target.Id, out Entry entry) ? entry.Scale : 1f;
        }

        // Rotation is the third channel, and the one that turns the health bar on its side. It composes on
        // top of whatever rotation the element already had rather than replacing it.
        //
        // Worth knowing when using it: rotating a panel rotates its TEXT too. Because discovery registers
        // the children as elements in their own right, the fix is to rotate the text child back by the same
        // amount - a vertical health bar with horizontal numbers is healthpanel at 90 and HealthText at -90.
        public static void SetRotation(LayoutTarget target, float degrees)
        {
            if (!_byId.TryGetValue(target.Id, out Entry entry)) return;
            entry.Rotation = NormaliseAngle(degrees);
        }

        public static float GetRotation(LayoutTarget target)
        {
            return _byId.TryGetValue(target.Id, out Entry entry) ? entry.Rotation : 0f;
        }

        // Corner-drag resizing. `delta` is the change in the box's width and height, in canvas units;
        // `anchorCompensation` is the shift in position needed to hold the OPPOSITE corner still.
        //
        // The second part is what makes it feel like a window rather than a rubber band. A RectTransform
        // grows about its pivot, and Valheim's pivots are rarely the middle - drag the right edge of a
        // top-left-pivoted panel and only the right edge moves, but drag the right edge of a RIGHT-pivoted
        // one and the whole box slides left as it grows. The editor computes the compensation from the
        // pivot and the corner being dragged, so whichever corner you hold stays under your cursor and the
        // one across from it does not move at all.
        public static void Resize(LayoutTarget target, Vector2 delta, Vector2 anchorCompensation)
        {
            if (!_byId.TryGetValue(target.Id, out Entry entry) || entry.Baseline == null) return;
            if (!HasBaselineFor(entry, Resolve(entry))) return;     // measured on another object: stand down

            Vector2 wanted = ClampOffset(entry.Size + delta);

            // Refuse a resize that would collapse the box. Done against the RESULTING size rather than the
            // delta, because the baseline is what the limit is really about - a naturally tiny element must
            // not be shrunk to nothing, and a huge one has plenty of room to lose.
            Vector2 resulting = entry.Baseline.SizeDelta + wanted;
            if (resulting.x < MinSize || resulting.y < MinSize) return;

            entry.Size = wanted;
            entry.Offset = ClampOffset(entry.Offset + anchorCompensation);
        }

        public static Vector2 GetSize(LayoutTarget target)
        {
            return _byId.TryGetValue(target.Id, out Entry entry) ? entry.Size : Vector2.zero;
        }

        // Whether the engine has measured this element yet, which is the same as whether Resize and
        // FitOnScreen can act on it: both stand down, silently, without a baseline.
        //
        // A baseline takes StableCaptureFrames passes from the first frame the element is ACTIVE (see
        // Capture). For anything the game keeps hidden until it is used - the chat box is the one that
        // matters - that is the first few frames it is on screen, which is exactly when code that reacts to
        // "the box has appeared" runs. A caller that acts ONCE must ask this first, or it spends its one
        // shot on a call that did nothing. Found in 0.11.3 as a chat box that never grew to its button bar.
        public static bool IsMeasured(LayoutTarget target)
        {
            // False too while the path resolves to a different object than the baseline was measured on (a
            // rebuilt panel waiting for its fresh capture): Resize and FitOnScreen stand down then as well.
            return target != null && _byId.TryGetValue(target.Id, out Entry entry) && HasBaselineFor(entry, Resolve(entry));
        }

        // True when the entry holds a baseline AND it was measured on this very object. Unity's == null in the
        // callers' checks handles destroyed objects; an id mismatch is the "different object, same path" case.
        private static bool HasBaselineFor(Entry entry, RectTransform rt)
        {
            return rt != null && entry.Baseline != null && entry.Baseline.InstanceId == rt.GetInstanceID();
        }

        // The size adjustment for a transform we have only a reference to, rather than a target.
        //
        // Used by LayoutBars, which is handed a bar root by Valheim's own code and has to find out whether
        // the player has widened it. A linear scan looks careless next to the id dictionary, but the caller
        // is four bars a frame and the alternative - a second index, invalidated on every world change and
        // every time a cached transform goes stale - is more to get wrong than a few hundred reference
        // comparisons are to run.
        public static Vector2 GetSizeFor(RectTransform rt)
        {
            if (rt == null) return Vector2.zero;

            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                if (entry.Size == Vector2.zero) continue;       // the common case, and no lookup needed
                if (ReferenceEquals(entry.Cached, rt)) return entry.Size;
            }

            return Vector2.zero;
        }

        // The live box, needed by the editor to turn a corner drag into a pivot-correct compensation.
        public static bool TryGetRectInfo(LayoutTarget target, out Vector2 pivot, out Vector2 size)
        {
            pivot = new Vector2(0.5f, 0.5f);
            size = Vector2.zero;

            if (!_byId.TryGetValue(target.Id, out Entry entry)) return false;

            RectTransform rt = Resolve(entry);
            if (rt == null) return false;

            pivot = rt.pivot;
            size = rt.rect.size;
            return true;
        }

        public static Vector2 GetOffset(LayoutTarget target)
        {
            return _byId.TryGetValue(target.Id, out Entry entry) ? entry.Offset : Vector2.zero;
        }

        public static bool IsCustomised(LayoutTarget target)
        {
            return _byId.TryGetValue(target.Id, out Entry entry) && IsCustomised(entry);
        }

        private static bool IsCustomised(Entry entry)
        {
            return entry.Offset != Vector2.zero
                   || !Mathf.Approximately(entry.Scale, 1f)
                   || !Mathf.Approximately(entry.Rotation, 0f)
                   || entry.Size != Vector2.zero;
        }

        // Reset writes the baseline back explicitly rather than just zeroing the offset, because zeroing
        // alone would leave the element wherever the last frame's write put it until something else moved
        // it - and for a non-animated element that is forever.
        public static void Reset(LayoutTarget target)
        {
            if (!_byId.TryGetValue(target.Id, out Entry entry)) return;

            entry.Offset = Vector2.zero;
            entry.Scale = 1f;
            entry.Rotation = 0f;
            entry.Size = Vector2.zero;

            RectTransform rt = Resolve(entry);
            if (rt != null && entry.Baseline != null && entry.Baseline.InstanceId == rt.GetInstanceID())
            {
                rt.anchoredPosition = entry.Baseline.AnchoredPosition;
                rt.localScale = entry.Baseline.LocalScale;
                rt.localRotation = entry.Baseline.LocalRotation;

                // Width left alone for a stat bar: the game will put it back itself on the next Update, now
                // that LayoutBars has nothing to add to it. Writing the baseline here would restore a width
                // measured at whatever max health you had when you first loaded in.
                Vector2 restored = entry.Baseline.SizeDelta;
                if (LayoutBars.IsWidthDriven(rt)) restored.x = rt.sizeDelta.x;
                rt.sizeDelta = restored;
                entry.AppliedPosition = false;
                entry.AppliedScale = false;
                entry.AppliedRotation = false;
                entry.AppliedSize = false;
            }
        }

        // Puts every element back where the game - and your other mods - had it, and forgets the lot.
        //
        // The saved file is copied aside first. This is a one-click, no-confirmation action by design (a
        // "are you sure" on something that takes one second to redo is just friction), and that is only a
        // defensible choice because an accidental click is recoverable: hours of arranging come back by
        // renaming one file.
        public static void ResetAll()
        {
            LayoutStore.Backup();

            foreach (Entry entry in _entries) Reset(entry.Target);

            LayoutStore.Clear();
            LayoutStore.SaveIfDirty();
        }

        // Adopts a whole saved layout at once - what loading a preset actually does.
        //
        // Every element the preset does NOT name is RESET rather than left alone, and that is the important
        // half. A preset is a complete description of a screen, not a patch: if loading one merely layered
        // its entries on top of whatever was already there, switching between two presets would accumulate
        // the union of both and neither would ever be reproducible. Reset also puts the baseline back
        // explicitly, which is what makes an element the new preset is silent about actually MOVE.
        //
        // Values arrive from a file a player may have hand-edited or been sent, so they go through the same
        // clamps discovery applies to layout.json rather than being trusted.
        public static void ApplyAll(IDictionary<string, LayoutStore.Adjustment> values)
        {
            LayoutStore.Backup();

            foreach (Entry entry in _entries)
            {
                if (values != null && values.TryGetValue(entry.Target.Id, out LayoutStore.Adjustment adjustment) && adjustment != null)
                {
                    entry.Offset = ClampOffset(new Vector2(adjustment.X, adjustment.Y));
                    entry.Scale = Mathf.Clamp(adjustment.Scale, MinScale, MaxScale);
                    entry.Rotation = NormaliseAngle(adjustment.Rotation);
                    entry.Size = ClampOffset(new Vector2(adjustment.Width, adjustment.Height));

                    // The per-channel applied flags stay as they are: LateUpdate writes the new values on
                    // the next pass, and clearing them here would only skip one frame of that.
                    continue;
                }

                Reset(entry.Target);
            }

            // The store is replaced from the PRESET rather than from the entries, so ids the preset carries
            // for elements not present in this session - a panel belonging to a mod that is switched off, or
            // one whose screen has not been opened yet - survive instead of being dropped on the first save.
            LayoutStore.ReplaceAll(values);
            LayoutStore.SaveIfDirty();
        }

        // Called at the end of an interaction - a finished drag, a scroll that has stopped, closing edit
        // mode. Everything in between stays in memory, so a half-finished drag never reaches the disk.
        public static void Commit()
        {
            foreach (Entry entry in _entries)
            {
                LayoutStore.Set(entry.Target.Id, entry.Offset, entry.Scale, entry.Rotation, entry.Size);
            }
            LayoutStore.SaveIfDirty();
        }

        // ---- diagnostics ---------------------------------------------------------------------------------

        public static string Describe()
        {
            if (_entries.Count == 0)
            {
                return "  (nothing discovered yet - elements are found on the first frame in a world)";
            }

            var sb = new StringBuilder();
            int customised = 0;

            foreach (Entry entry in _entries)
            {
                if (!IsCustomised(entry)) continue;

                customised++;
                sb.AppendLine($"  {entry.Target.Label,-24} offset {entry.Offset.x,7:0.#},{entry.Offset.y,7:0.#}   scale {entry.Scale:0.##}   rot {entry.Rotation,4:0}   [{entry.Target.Id}]");
            }

            sb.AppendLine($"  {customised} customised of {_entries.Count} adjustable elements. Saved to {LayoutStore.FilePath}");
            return sb.ToString().TrimEnd();
        }

        // ---- helpers -------------------------------------------------------------------------------------

        private static RectTransform Resolve(Entry entry)
        {
            // The == null here is Unity's overload, not a reference comparison: it reports true for an
            // object that has been Destroyed as well as for a genuinely null field, which is what makes the
            // cache self-invalidating across world changes.
            if (entry.Cached == null) entry.Cached = entry.Target.Resolve();
            return entry.Cached;
        }

        // Applied at write time as well as in Resize(), because a hand-edited layout.json can carry anything
        // and a negative sizeDelta on a stretch-anchored element inverts its rect rather than shrinking it.
        private static Vector2 ClampSize(Vector2 size)
        {
            if (!IsFinite(size)) return Vector2.zero;

            return new Vector2(
                Mathf.Max(size.x, MinSize),
                Mathf.Max(size.y, MinSize));
        }

        private static Vector2 ClampOffset(Vector2 offset)
        {
            // NaN never survives a clamp into the stored value: Mathf.Clamp passes NaN straight through, so
            // it is tested for explicitly. Vanilla genuinely produces NaN in this UI - the live dump caught
            // eitr_slow/bar at size(NaN,16) - and a NaN in anchoredPosition propagates to every child and
            // cannot be undone by another write.
            if (!IsFinite(offset)) return Vector2.zero;

            return new Vector2(
                Mathf.Clamp(offset.x, -MaxOffset, MaxOffset),
                Mathf.Clamp(offset.y, -MaxOffset, MaxOffset));
        }

        // Kept in (-180, 180] so the value shown in the editor and written to layout.json reads the short way
        // round: a quarter turn left is -90, not 270.
        private static float NormaliseAngle(float degrees)
        {
            if (!IsFinite(degrees)) return 0f;

            degrees %= 360f;
            if (degrees > 180f) degrees -= 360f;
            if (degrees <= -180f) degrees += 360f;
            return degrees;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool IsFinite(Vector2 v) => IsFinite(v.x) && IsFinite(v.y);
        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
        private static bool IsFinite(Rect r) => IsFinite(r.x) && IsFinite(r.y) && IsFinite(r.width) && IsFinite(r.height);
    }
}
