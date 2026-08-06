using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using BarrkUI.Configuration;
using SharedUI;

namespace BarrkUI.Layout
{
    // Edit mode: drag a vanilla UI element to move it, scroll or use +/- to resize it, right-click to reset
    // it.
    //
    // WHY IMGUI AND MANUAL HIT-TESTING, rather than spawning uGUI handles.
    //
    // The obvious design is a Canvas of our own with drag handlers on each handle. It would work - the HUD
    // canvas does have a GraphicRaycaster and the scene does have an EventSystem (InputSystemUIInputModule),
    // both confirmed in a live dump, so an earlier claim in this workspace that uGUI input is unavailable in
    // Valheim was simply wrong. But it would also make every handle's behaviour depend on things we do not
    // control: which canvas the target happens to live on and whether it has a raycaster (the Chat and
    // Chat_box canvases have NONE), canvas sortingOrder against 65 other canvases including other mods', and
    // whichever input module happens to be installed.
    //
    // Hit-testing rectangles we computed ourselves depends on none of that. We already know each element's
    // exact screen box - GetWorldCorners on a ScreenSpaceOverlay canvas returns screen pixels directly - so
    // the handle is just that box, and "is the mouse in it" is a Rect.Contains. IMGUI draws after every
    // canvas, so the overlay is on top of everything without competing for sort order at all.
    //
    // WHY SCROLLING GOES THROUGH ZInput RATHER THAN EventType.ScrollWheel. Valheim drives input through the
    // Unity Input System package (the scene's event system uses InputSystemUIInputModule, confirmed in the
    // dump), and IMGUI's legacy ScrollWheel event does not arrive reliably under it - which is why v0.0.1's
    // scroll-to-resize never fired. ZInput.GetMouseScrollWheel is what the game's own camera zoom, hotbar
    // cycling and scroll views use, so it is the one reading guaranteed to work here.
    internal static class LayoutEditor
    {
        public const string WindowId = "VikingOS_LayoutEditor";

        private const float HandleMinSize = 24f;      // screen px - tiny elements still need a grabbable box
        private const float ScrollScaleStep = 0.05f;
        private const float KeyNudgeUnits = 1f;       // canvas units per arrow-key press, for fine placement
        private const float QuarterTurn = 90f;
        private const float FineRotationStep = 15f;

        // How far in from a group's edge still counts as grabbing the group rather than what is inside it.
        // Generous enough to hit without care, narrow enough that a small panel still has an interior.
        private const float GroupGrabBand = 10f;

        private static bool _active;
        // Corner grip size in screen pixels. Big enough to hit without aiming, small enough that a modest
        // panel still has an interior between its four corners.
        private const float GripSize = 14f;

        private static bool _hoveredIsGroupGrab;
        private static bool _draggingIsGroupGrab;
        private static LayoutTarget _hovered;

        // Which element currently shows corner grips, and which grip is being dragged. Grips are drawn for
        // ONE element at a time - with several hundred boxes on screen, four grips each would be a wall of
        // squares - so this is whatever the cursor is over, or the last thing touched if it is over nothing.
        private static LayoutTarget _resizing;
        private static int _resizeH;   // 0 = the left edge is moving, 1 = the right edge
        private static int _resizeV;   // 0 = the bottom edge is moving, 1 = the top edge
        private static LayoutTarget _dragging;
        private static LayoutTarget _lastTouched;
        private static Vector2 _dragLastMouse;
        private static bool _pendingCommit;

        // Where the VikingOS menu is this frame. Held here because HandleMouse has to let the menu swallow
        // clicks that land on it, and that decision is made before the menu draws itself.
        private static Rect _menuRect;

        // ---- snapping state ----
        //
        // A drag is measured from its START, not frame to frame, precisely because of snapping: a
        // per-frame delta pipeline would feed each frame's snap correction into the next frame's input
        // and the element would fight the guide. Anchored to the start, "where should it be" is a pure
        // function of the total mouse travel, and releasing a snap is just moving past the threshold.
        private const float SnapDistance = 7f;        // screen px
        private static Vector2 _dragStartMouse;
        private static Vector2 _dragStartOffset;      // the element's Offset when the drag began
        private static Rect _dragStartRect;           // its GUI rect when the drag began
        private static readonly List<float> _guidesX = new List<float>();   // vertical guide lines (x positions)
        private static readonly List<float> _guidesY = new List<float>();   // horizontal guide lines
        private static float _snappedX = float.NaN;   // guide actually snapped to this frame, for drawing
        private static float _snappedY = float.NaN;

        // Rebuilt once per frame and reused by hit-testing and drawing so both agree within a frame.
        private static readonly List<Handle> _handles = new List<Handle>();
        private static int _handlesBuiltOnFrame = -1;

        private struct Handle
        {
            public LayoutTarget Target;
            public Rect GuiRect;          // GUI space: y measured DOWN from the top of the screen
            public Vector2 UnitsPerPixel;
        }

        public static bool Active => _active;

        // ---- selection from the menu ---------------------------------------------------------------------

        // The element the VikingOS menu has selected. A PIN, not a flash: the first version drew a
        // four-second pulse and then let the ordinary hover rules take over again, which the tester read
        // as nothing happening at all - "selecting from the list did not highlight and/or select the group
        // to move it". The menu exists precisely for elements that cannot be found by pointing, so its
        // selection has to survive until something replaces it, and it has to be draggable where it
        // stands even when it is buried under other elements.
        //
        // Cleared by clicking a DIFFERENT element in the world, and by leaving edit mode.
        private static LayoutTarget _pinned;
        private static float _pinnedFlashUntil;

        private const float MenuFlashSeconds = 4f;

        public static void OnMenuSelected(LayoutTarget target)
        {
            if (target == null) return;

            // _lastTouched as well, so the selection is immediately adjustable with arrows / +/- / [ ]
            // even on a frame where the pin cannot be resolved to a handle.
            _lastTouched = target;
            _pinned = target;
            _pinnedFlashUntil = Time.unscaledTime + MenuFlashSeconds;
        }

        // Lets go of the pin. A pin that can only be replaced and never released is a trap: the keyboard
        // stays aimed at whatever was last picked out of the list, so the arrow keys keep moving an
        // element that is no longer the one you are looking at, and the grips keep belonging to it. The
        // tester's words: "there is no unselect method".
        //
        // Reached three ways - the menu's Deselect button, clicking empty space in the world, and leaving
        // edit mode - all of which funnel here so there is one definition of "nothing is selected".
        public static void ClearMenuSelection()
        {
            _pinned = null;
            _pinnedFlashUntil = 0f;
        }

        // True while the list's selection is pinned, so the menu can offer the way out only when there is
        // something to get out of.
        public static bool HasMenuSelection => _pinned != null;

        // ---- lifecycle -----------------------------------------------------------------------------------

        public static void Toggle() => SetActive(!_active);

        public static void SetActive(bool active)
        {
            if (_active == active) return;

            _active = active;
            _dragging = null;
            _hovered = null;
            ClearMenuSelection();

            // Unlocks the mouse from the camera while edit mode is up. Without this the cursor stays
            // captured and the pointer never actually moves over anything.
            UIFocus.SetWantsCursor(WindowId, active);

            if (!active)
            {
                LayoutMenu.ForgetTextFocus();
                UIFocus.SetHasTextFocus(WindowId, false);
                Commit();
            }

            Diagnostics.Trace(() => $"layout editor {(active ? "opened" : "closed")}");
        }

        public static void Tick()
        {
            // Close on world exit rather than leaving a dead overlay up, and so the cursor is released.
            if (_active && !SessionState.PlayerReady)
            {
                SetActive(false);
                return;
            }

            KeyboardShortcut key = ConfigManager.layoutEditorKey.Value;
            if (key.MainKey != KeyCode.None && key.IsDown() && !TypingSomewhere())
            {
                Toggle();
                return;
            }

            if (!_active) return;

            // Every shortcut here is a bare key, so they all have to stand down while a menu field holds
            // the keyboard - otherwise typing "-12" into the X box also rotates and shrinks whatever the
            // mouse is over.
            if (LayoutMenu.HasTextFocus)
            {
                UIFocus.SetHasTextFocus(WindowId, true);
                return;
            }

            UIFocus.SetHasTextFocus(WindowId, false);

            HandleScroll();
            HandleKeys();
        }

        // A hotkey that fires while you are typing would insert its letter AND toggle the editor. Vanilla
        // gates its own hotkeys on this same set of conditions (Chat.Update, decompile 34280).
        //
        // OUR OWN MENU IS EXCLUDED, and that exclusion is not optional. The edit-mode key is the only way
        // out of edit mode, and the search box lives INSIDE edit mode - so counting its focus here means
        // clicking into the search box disables the key that closes the thing you are stuck in.
        // Reported exactly that way: "i entered edit mode and couldnt get out", "f10 let me in but not
        // out". Text focus anywhere ELSE - chat, the console, a sign - still stands the key down.
        // OUR OWN MENU IS ANSWERED FIRST AND RETURNS OUTRIGHT, and it has to be an early return rather than
        // a clause on the line below. `Chat.HasFocus()` is NOT vanilla's answer any more - SharedUI.UIFocus
        // postfixes it to report true whenever ANY registered window holds text focus, which is the whole
        // point of that patch and is what keeps keystrokes out of the game. This menu is one of those
        // windows. So excluding ourselves from UIFocus.HasTextFocus and then asking Chat.HasFocus() on the
        // very next line put the exclusion straight back: the 0.6.6 fix was applied to one gate and undone
        // by the one after it.
        //
        // Reported as "if something is typed in the search ui box hitting f10 does nothing until you click
        // outside the box" - clicking away worked because the MouseDown handler below drops the focus.
        //
        // If this menu's field holds the keyboard then the player is typing HERE, and the edit-mode key is
        // the only way out of the mode that field lives in. Nothing else can be focused at the same time,
        // and if it somehow were, letting the player out is the safer of the two failures. (0.8.0.)
        private static bool TypingSomewhere()
        {
            if (LayoutMenu.HasTextFocus) return false;

            // A KEY THAT TYPES NOTHING CANNOT DO TWO THINGS AT ONCE, so it has nothing to stand down for.
            //
            // This gate exists for one reason: a hotkey firing mid-sentence would insert its letter AND
            // toggle the editor. That is a real problem for a letter and no problem at all for F10, which
            // produces no character in any text field in the game.
            //
            // Refusing it anyway cost the player the case they most want: *"need to be able to hit f10 while
            // in chat to keep chat open for adjustments"*. The chat box is the hardest thing in the game to
            // lay out, because vanilla hides it on a ten-second timer - so the one moment you can see it
            // properly is while you are typing in it, which was exactly when the key was refused.
            //
            // A rebound letter still stands down, because for a letter the original reason still holds.
            if (!ProducesNoCharacter(ConfigManager.layoutEditorKey.Value.MainKey))
            {
                if (UIFocus.HasTextFocus) return true;
                if (Chat.instance != null && Chat.instance.HasFocus()) return true;
                if (Console.IsVisible()) return true;
                if (TextInput.IsVisible()) return true;
                if (Minimap.InTextInput()) return true;
            }

            return false;
        }

        // Function keys, and nothing else. Deliberately a whitelist rather than "is it not a letter":
        // punctuation, the numpad and the number row all type something, and a guess that lets one of them
        // through puts the 0.6.5 keystroke leak back.
        private static bool ProducesNoCharacter(KeyCode key)
        {
            return key >= KeyCode.F1 && key <= KeyCode.F15;
        }

        // Hover first, then the menu selection: the wheel is a POINTING gesture, so what is under the
        // pointer has to win it. The keyboard below resolves the other way round, for the opposite reason.
        private static void HandleScroll()
        {
            LayoutTarget target = _hovered ?? _pinned;
            if (target == null || !target.CanScale) return;

            float scroll = ZInput.GetMouseScrollWheel();
            if (Mathf.Approximately(scroll, 0f)) return;

            Resize(target, Mathf.Sign(scroll) * ScrollScaleStep);
        }

        // Keyboard fallback and fine control. The wheel is a blunt instrument for a 1-pixel adjustment, and
        // on a trackpad it may not be available at all.
        private static void HandleKeys()
        {
            // The menu selection wins the KEYBOARD, unlike the wheel above: the keys are not aimed at
            // anything, and "I picked it out of the list, now let me nudge it" is the whole reason the
            // list can select. Clicking another element in the world clears the pin and hands the keys
            // back to hover.
            LayoutTarget target = _pinned ?? _hovered ?? _lastTouched;
            if (target == null) return;

            if (ZInput.GetKeyDown(KeyCode.Equals) || ZInput.GetKeyDown(KeyCode.KeypadPlus)) Resize(target, ScrollScaleStep);
            if (ZInput.GetKeyDown(KeyCode.Minus) || ZInput.GetKeyDown(KeyCode.KeypadMinus)) Resize(target, -ScrollScaleStep);

            // Rotation. The default step is a quarter turn, because the thing people actually want from this
            // is a sideways health bar; hold Shift for 15-degree steps when a quarter turn is too coarse.
            bool fine = ZInput.GetKey(KeyCode.LeftShift) || ZInput.GetKey(KeyCode.RightShift);
            float rotationStep = fine ? FineRotationStep : QuarterTurn;

            if (ZInput.GetKeyDown(KeyCode.LeftBracket)) Rotate(target, -rotationStep);
            if (ZInput.GetKeyDown(KeyCode.RightBracket)) Rotate(target, rotationStep);

            Vector2 nudge = Vector2.zero;
            if (ZInput.GetKeyDown(KeyCode.LeftArrow)) nudge.x -= KeyNudgeUnits;
            if (ZInput.GetKeyDown(KeyCode.RightArrow)) nudge.x += KeyNudgeUnits;
            if (ZInput.GetKeyDown(KeyCode.UpArrow)) nudge.y += KeyNudgeUnits;
            if (ZInput.GetKeyDown(KeyCode.DownArrow)) nudge.y -= KeyNudgeUnits;

            if (nudge == Vector2.zero) return;

            LayoutEngine.Nudge(target, nudge);
            _lastTouched = target;
            Touch(target);
        }

        private static void Resize(LayoutTarget target, float delta)
        {
            LayoutEngine.SetScale(target, LayoutEngine.GetScale(target) + delta);
            _lastTouched = target;
            Touch(target);
        }

        private static void Rotate(LayoutTarget target, float degrees)
        {
            LayoutEngine.SetRotation(target, LayoutEngine.GetRotation(target) + degrees);
            _lastTouched = target;
            Touch(target);
        }

        // Every edit runs the safety clamp for that element and marks the layout as needing a save. The
        // clamp lives HERE and only here: an automatic per-frame clamp is what corrupted every saved offset
        // in v0.0.1, because Valheim parks the whole HUD at x=10000 during load screens and the clamp
        // faithfully "corrected" for it. In edit mode the player is looking at the element, so an off-screen
        // reading is real.
        private static void Touch(LayoutTarget target)
        {
            LayoutEngine.ClampToScreen(target);
            _pendingCommit = true;
        }

        private static void Commit()
        {
            if (!_pendingCommit) return;
            _pendingCommit = false;
            LayoutEngine.Commit();
        }

        // ---- drawing and input --------------------------------------------------------------------------

        public static void Draw()
        {
            if (!_active || !SessionState.PlayerReady) return;

            ConfigManager.ApplyTheme();

            if (_handlesBuiltOnFrame != Time.frameCount) RebuildHandles();

            // The menu's rect comes from where it was LAST frame, because GUI.Window only reports its new
            // position after it has drawn. A one-frame-stale rect is harmless for swallowing clicks - the
            // window has not moved between the two - and it is the only ordering that lets the mouse be
            // resolved before the menu draws.
            _menuRect = LayoutMenu.CurrentRect;
            HandleMouse();
            DrawHandles();
            LayoutMenu.Draw();
        }

        private static void RebuildHandles()
        {
            _handlesBuiltOnFrame = Time.frameCount;
            _handles.Clear();

            foreach (LayoutTarget target in LayoutEngine.Targets)
            {
                if (!LayoutEngine.TryGetScreenRect(target, out Rect screenRect, out Vector2 unitsPerPixel)) continue;

                // GetWorldCorners measures y up from the bottom of the screen; IMGUI measures it down from
                // the top. Flipping here once means everything downstream is in one consistent space.
                var rect = new Rect(screenRect.x, Screen.height - screenRect.yMax, screenRect.width, screenRect.height);

                // Several vanilla roots collapse to zero size when empty and cannot be grabbed. Grow the
                // HANDLE around the element's centre without touching the element itself.
                if (rect.width < HandleMinSize)
                {
                    rect.x -= (HandleMinSize - rect.width) * 0.5f;
                    rect.width = HandleMinSize;
                }
                if (rect.height < HandleMinSize)
                {
                    rect.y -= (HandleMinSize - rect.height) * 0.5f;
                    rect.height = HandleMinSize;
                }

                _handles.Add(new Handle { Target = target, GuiRect = rect, UnitsPerPixel = unitsPerPixel });
            }
        }

        private static void HandleMouse()
        {
            Event e = Event.current;
            Vector2 mouse = e.mousePosition;

            // The instruction panel eats the mouse while the pointer is over it. Without this the element
            // handles underneath would claim the click first - and since the panel sits centred at the top
            // of the screen, directly over the event bar and build hud, the Reset button would be
            // unclickable exactly where it is drawn.
            if (_dragging == null && _menuRect.Contains(mouse))
            {
                _hovered = null;
                return;
            }

            // Clicking outside the menu drops the keyboard, so the search box cannot silently keep it
            // after you have gone back to pointing at things. The second half of the "couldn't get out"
            // fix: one is the key never being refused, this is the focus not sticking in the first place.
            if (e.type == EventType.MouseDown && LayoutMenu.HasTextFocus)
            {
                GUI.FocusControl(null);
                LayoutMenu.ForgetTextFocus();
            }

            // Picking, in two passes.
            //
            // FIRST, the red border of a group. A container's interior is wall-to-wall children, so under
            // the smallest-box rule below a panel is effectively ungrabbable - every click lands on one of
            // its parts. Its BORDER is the one place that belongs to the container and nothing else, so
            // that band is a dedicated handle for the whole thing. Dragging it moves the container, and a
            // RectTransform carries its entire subtree, so the panel moves as one piece.
            //
            // SECOND, and only if no border was hit, the smallest box under the cursor - so an element
            // nested inside another is still individually selectable.
            // A resize in progress owns the mouse completely - no re-picking, no hover changes.
            if (_resizing != null)
            {
                HandleResizeDrag(e, mouse);
                return;
            }

            if (_dragging == null)
            {
                // Corner grips beat everything. They are drawn on top and are the smallest targets on
                // screen, so anything that could out-rank them would make them unusable.
                if (e.type == EventType.MouseDown && e.button == 0 && TryStartResize(mouse))
                {
                    e.Use();
                    return;
                }

                _hovered = null;
                _hoveredIsGroupGrab = false;

                float band = GiltFrameTheme.S(GroupGrabBand);
                float bestArea = float.MaxValue;

                for (int i = 0; i < _handles.Count; i++)
                {
                    if (!_handles[i].Target.IsGroup) continue;
                    if (!OnBorder(_handles[i].GuiRect, mouse, band)) continue;

                    // Innermost group wins, so a panel inside a panel is still reachable by its own edge.
                    float area = _handles[i].GuiRect.width * _handles[i].GuiRect.height;
                    if (area >= bestArea) continue;

                    bestArea = area;
                    _hovered = _handles[i].Target;
                    _hoveredIsGroupGrab = true;
                }

                if (_hovered == null)
                {
                    bestArea = float.MaxValue;

                    for (int i = 0; i < _handles.Count; i++)
                    {
                        if (!_handles[i].GuiRect.Contains(mouse)) continue;

                        float area = _handles[i].GuiRect.width * _handles[i].GuiRect.height;
                        if (area >= bestArea) continue;

                        bestArea = area;
                        _hovered = _handles[i].Target;
                    }
                }

                // A menu selection outranks both passes wherever the cursor is inside it. Without this a
                // pinned CONTAINER is still effectively unpickable - its interior is wall-to-wall
                // children, the same smallest-box problem the border band exists to solve - so "find it in
                // the list, then drag it" would only work if you could also hit its 10px edge. It grabs as
                // a group when it is one, so the whole panel moves, which is what selecting a group means.
                if (_pinned != null)
                {
                    Handle pin = HandleFor(_pinned);
                    if (pin.GuiRect.width > 0f && pin.GuiRect.Contains(mouse))
                    {
                        _hovered = _pinned;
                        _hoveredIsGroupGrab = _pinned.IsGroup;
                    }
                }
            }

            switch (e.type)
            {
                case EventType.MouseDown when _hovered != null && e.button == 0:
                    // Clicking something else in the world is how the pin is released.
                    if (_hovered != _pinned) _pinned = null;

                    _dragging = _hovered;
                    _draggingIsGroupGrab = _hoveredIsGroupGrab;
                    _lastTouched = _hovered;
                    LayoutMenu.Select(_hovered);
                    _dragLastMouse = mouse;
                    _dragStartMouse = mouse;
                    _dragStartOffset = LayoutEngine.GetOffset(_hovered);
                    _dragStartRect = HandleFor(_hovered).GuiRect;
                    BuildGuides(_hovered);
                    e.Use();
                    break;

                // Clicking bare screen is the other half of clicking an element: it lets everything go.
                // Without it the pin, the grips and the arrow keys stay aimed at the last thing touched
                // with no gesture that means "none of them" - so the keys keep nudging an element you
                // stopped caring about, which is what the tester hit.
                case EventType.MouseDown when _hovered == null && e.button == 0
                                              && (_pinned != null || _lastTouched != null):
                    ClearMenuSelection();
                    _lastTouched = null;
                    LayoutMenu.Select(null);
                    e.Use();
                    break;

                case EventType.MouseDown when _hovered != null && e.button == 1:
                    LayoutEngine.Reset(_hovered);
                    _pendingCommit = true;
                    Commit();
                    e.Use();
                    break;

                case EventType.MouseDrag when _dragging != null:
                {
                    Vector2 travel = mouse - _dragStartMouse;

                    // Snap in screen pixels, on the rect the element WOULD occupy - edges and centre
                    // against the guides gathered at drag start. Alt suspends it for the times you
                    // genuinely want 2 pixels off-centre.
                    _snappedX = float.NaN;
                    _snappedY = float.NaN;

                    bool snap = (ConfigManager.layoutSnap == null || ConfigManager.layoutSnap.Value) && !e.alt;
                    if (snap)
                    {
                        Rect wouldBe = new Rect(_dragStartRect.x + travel.x, _dragStartRect.y + travel.y,
                            _dragStartRect.width, _dragStartRect.height);

                        travel.x += SnapAxis(_guidesX, wouldBe.xMin, wouldBe.center.x, wouldBe.xMax, out _snappedX);
                        travel.y += SnapAxis(_guidesY, wouldBe.yMin, wouldBe.center.y, wouldBe.yMax, out _snappedY);
                    }

                    Handle handle = HandleFor(_dragging);

                    // The offset is recomputed from the drag START each frame rather than accumulated -
                    // see the snapping note above. x maps straight through; y is negated because GUI
                    // space grows downward and anchoredPosition grows upward.
                    Vector2 wanted = _dragStartOffset + new Vector2(
                        travel.x * handle.UnitsPerPixel.x,
                        -travel.y * handle.UnitsPerPixel.y);

                    LayoutEngine.Nudge(_dragging, wanted - LayoutEngine.GetOffset(_dragging));

                    // Nothing reaches the disk mid-drag: Commit happens on mouse up.
                    _pendingCommit = true;
                    e.Use();
                    break;
                }

                case EventType.MouseUp when _dragging != null:
                    Diagnostics.Trace(() => $"layout editor: moved {_dragging.Label} to offset {LayoutEngine.GetOffset(_dragging)}");
                    Touch(_dragging);
                    _dragging = null;
                    _snappedX = float.NaN;
                    _snappedY = float.NaN;
                    Commit();
                    e.Use();
                    break;
            }
        }

        // ---- corner resizing ------------------------------------------------------------------------------

        // The element whose grips are currently shown: whatever the cursor is over, else the last thing
        // touched. Keeping the grips on the last selection is what lets you release a drag, move the mouse
        // out to a corner, and resize - without it the grips would vanish the moment you left the box.
        private static LayoutTarget GripOwner()
        {
            return _resizing ?? _dragging ?? _hovered ?? _pinned ?? _lastTouched;
        }

        private static Rect GripRect(Rect box, int h, int v)
        {
            float s = GiltFrameTheme.S(GripSize);

            // v is in CANVAS terms (1 = top), and this rect is in GUI space where y grows downward, so the
            // top corner is the one at the rect's minimum y.
            float x = h == 1 ? box.xMax - s : box.xMin;
            float y = v == 1 ? box.yMin : box.yMax - s;

            return new Rect(x, y, s, s);
        }

        private static bool TryStartResize(Vector2 mouse)
        {
            LayoutTarget owner = GripOwner();
            if (owner == null) return false;

            Handle handle = HandleFor(owner);
            if (handle.Target == null) return false;

            for (int h = 0; h <= 1; h++)
            {
                for (int v = 0; v <= 1; v++)
                {
                    if (!GripRect(handle.GuiRect, h, v).Contains(mouse)) continue;

                    _resizing = owner;
                    _resizeH = h;
                    _resizeV = v;
                    _dragLastMouse = mouse;
                    _lastTouched = owner;
                    return true;
                }
            }

            return false;
        }

        private static void HandleResizeDrag(Event e, Vector2 mouse)
        {
            switch (e.type)
            {
                case EventType.MouseDrag:
                {
                    Vector2 deltaPixels = mouse - _dragLastMouse;
                    _dragLastMouse = mouse;

                    Handle handle = HandleFor(_resizing);

                    // Screen pixels to canvas units, and GUI's downward y to the canvas's upward y.
                    float dx = deltaPixels.x * handle.UnitsPerPixel.x;
                    float dy = -deltaPixels.y * handle.UnitsPerPixel.y;

                    // Dragging a right/top edge grows the box by the movement; dragging a left/bottom edge
                    // grows it by the opposite, because moving left makes it wider.
                    float dw = _resizeH == 1 ? dx : -dx;
                    float dh = _resizeV == 1 ? dy : -dy;

                    // Hold the opposite corner still. Growth spreads around the pivot in proportion to where
                    // the pivot sits, so the edge we are NOT dragging moves by pivot-many units unless we
                    // cancel it out. Worked through: with pivot.x = 0 the box only ever extends rightwards,
                    // so dragging the right edge needs no correction (dw * 0) while dragging the left edge
                    // needs the full -dw to stop the right edge running away.
                    if (!LayoutEngine.TryGetRectInfo(_resizing, out Vector2 pivot, out _)) break;

                    var compensation = new Vector2(
                        dw * (_resizeH == 1 ? pivot.x : -(1f - pivot.x)),
                        dh * (_resizeV == 1 ? pivot.y : -(1f - pivot.y)));

                    LayoutEngine.Resize(_resizing, new Vector2(dw, dh), compensation);

                    _pendingCommit = true;
                    e.Use();
                    break;
                }

                case EventType.MouseUp:
                    Diagnostics.Trace(() => $"layout editor: resized {_resizing.Label} to {LayoutEngine.GetSize(_resizing)}");
                    Touch(_resizing);
                    _resizing = null;
                    Commit();
                    e.Use();
                    break;
            }
        }

        // ---- snapping -------------------------------------------------------------------------------

        // The lines worth aligning to, gathered ONCE at drag start: the screen's centre and edges, and
        // the edges and centres of every other top-level element and group currently on screen. Not
        // rebuilt during the drag - the guides are where things WERE, which is what you are aligning to;
        // a guide that followed a reflowing element mid-drag would be aiming at a moving target.
        private static void BuildGuides(LayoutTarget dragged)
        {
            _guidesX.Clear();
            _guidesY.Clear();

            _guidesX.Add(Screen.width * 0.5f);
            _guidesX.Add(0f);
            _guidesX.Add(Screen.width);
            _guidesY.Add(Screen.height * 0.5f);
            _guidesY.Add(0f);
            _guidesY.Add(Screen.height);

            foreach (Handle handle in _handles)
            {
                LayoutTarget t = handle.Target;
                if (t == dragged) continue;

                // Only the things a player thinks of as units: top-level elements and groups. Every
                // depth-2 icon as a guide would make everywhere a snap point, which is the same as
                // nowhere being one. And nothing from the dragged element's own subtree - it moves WITH
                // the drag, so it can never be a reference.
                if (t.Depth != 0 && !t.IsGroup) continue;
                if (t.Id.StartsWith(dragged.Id + "/", System.StringComparison.Ordinal)) continue;
                if (dragged.Id.StartsWith(t.Id + "/", System.StringComparison.Ordinal)) continue;

                Rect r = handle.GuiRect;
                _guidesX.Add(r.xMin);
                _guidesX.Add(r.center.x);
                _guidesX.Add(r.xMax);
                _guidesY.Add(r.yMin);
                _guidesY.Add(r.center.y);
                _guidesY.Add(r.yMax);
            }
        }

        // The correction that puts the nearest of (min, centre, max) exactly on the nearest guide, or 0
        // when nothing is within SnapDistance. Centre wins ties via ordering: it is tested last with <=,
        // so at equal distance an element centres rather than edge-aligns - the more common intent.
        private static float SnapAxis(List<float> guides, float min, float centre, float max, out float snappedGuide)
        {
            snappedGuide = float.NaN;
            float best = SnapDistance;
            float correction = 0f;

            for (int i = 0; i < guides.Count; i++)
            {
                float g = guides[i];

                float d = Mathf.Abs(g - min);
                if (d < best) { best = d; correction = g - min; snappedGuide = g; }

                d = Mathf.Abs(g - max);
                if (d < best) { best = d; correction = g - max; snappedGuide = g; }

                d = Mathf.Abs(g - centre);
                if (d <= best) { best = d; correction = g - centre; snappedGuide = g; }
            }

            return correction;
        }

        // Inside the rect, but within `band` of any edge. Deliberately the border BAND rather than an
        // outline drawn outside the rect: an outside band would overlap whatever sits next to the panel and
        // make the neighbour unclickable along that seam.
        private static bool OnBorder(Rect r, Vector2 p, float band)
        {
            if (!r.Contains(p)) return false;

            return p.x - r.xMin <= band
                || r.xMax - p.x <= band
                || p.y - r.yMin <= band
                || r.yMax - p.y <= band;
        }

        private static Handle HandleFor(LayoutTarget target)
        {
            for (int i = 0; i < _handles.Count; i++)
            {
                if (_handles[i].Target == target) return _handles[i];
            }
            return new Handle { Target = target, UnitsPerPixel = Vector2.one };
        }


        private static void DrawGrips()
        {
            LayoutTarget owner = GripOwner();
            if (owner == null) return;

            Handle handle = HandleFor(owner);
            if (handle.Target == null) return;

            for (int h = 0; h <= 1; h++)
            {
                for (int v = 0; v <= 1; v++)
                {
                    Rect grip = GripRect(handle.GuiRect, h, v);
                    bool active = _resizing == owner && _resizeH == h && _resizeV == v;

                    GiltFrameTheme.DrawFill(grip, active
                        ? new Color(1f, 0.9f, 0.5f, 0.95f)
                        : new Color(1f, 0.85f, 0.4f, 0.55f));

                    GiltFrameTheme.DrawOutline(grip, new Color(0.15f, 0.11f, 0.06f, 0.9f), 1f);
                }
            }
        }

        private static void DrawHandles()
        {
            foreach (Handle handle in _handles)
            {
                bool isHot = handle.Target == _dragging;
                bool isHover = handle.Target == _hovered;
                bool isCustomised = LayoutEngine.IsCustomised(handle.Target);

                // Unselected elements are drawn very faintly: with every vanilla element discovered there
                // are hundreds of boxes on screen at once, and at any stronger weight the overlay becomes an
                // unreadable grid rather than something you can pick out of.
                Color tint = isHot ? new Color(1f, 0.85f, 0.4f, 0.30f)
                    : isHover ? new Color(1f, 0.85f, 0.4f, 0.18f)
                    : isCustomised ? new Color(0.4f, 0.9f, 0.5f, 0.08f)
                    : new Color(1f, 1f, 1f, 0.02f);

                Color line = isHot || isHover ? new Color(1f, 0.85f, 0.4f, 0.95f)
                    : isCustomised ? new Color(0.4f, 0.9f, 0.5f, 0.45f)
                    : new Color(1f, 1f, 1f, 0.14f);

                GiltFrameTheme.DrawFill(handle.GuiRect, tint);

                // A group's border is a control, not decoration - it is the grab handle for the whole panel
                // - so it is drawn in red and thick enough to aim at, clearly distinct from the thin pale
                // outlines that only say "this is an element".
                if (handle.Target.IsGroup)
                {
                    bool grabbing = isHot && _draggingIsGroupGrab;
                    bool aiming = isHover && _hoveredIsGroupGrab;

                    Color red = grabbing || aiming
                        ? new Color(1f, 0.35f, 0.30f, 1f)
                        : new Color(0.85f, 0.20f, 0.18f, 0.7f);

                    GiltFrameTheme.DrawOutline(handle.GuiRect, red, grabbing || aiming ? 3f : 2f);
                }
                else
                {
                    GiltFrameTheme.DrawOutline(handle.GuiRect, line, 1f);
                }
            }

            // The guide actually snapped to, full-height/width, so an alignment reads as a ruler across
            // the screen rather than a mystery halt.
            if (!float.IsNaN(_snappedX))
            {
                GiltFrameTheme.DrawFill(new Rect(_snappedX - 0.5f, 0f, 1f, Screen.height), new Color(1f, 0.85f, 0.4f, 0.85f));
            }
            if (!float.IsNaN(_snappedY))
            {
                GiltFrameTheme.DrawFill(new Rect(0f, _snappedY - 0.5f, Screen.width, 1f), new Color(1f, 0.85f, 0.4f, 0.85f));
            }

            // The menu-selected element, drawn after every box so no other handle can paint over it. The
            // solid outline STAYS for as long as the selection does - it is the answer to "which one is
            // selected" - and a pulsing halo runs outside it for the first few seconds, which is the
            // answer to "where on the screen is it", the question the search box is actually asked.
            if (_pinned != null)
            {
                Handle pin = HandleFor(_pinned);
                if (pin.GuiRect.width > 0f)
                {
                    GiltFrameTheme.DrawFill(pin.GuiRect, new Color(1f, 0.85f, 0.4f, 0.18f));
                    GiltFrameTheme.DrawOutline(pin.GuiRect, new Color(1f, 0.92f, 0.60f, 1f), 4f);

                    if (Time.unscaledTime < _pinnedFlashUntil)
                    {
                        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
                        var halo = new Rect(pin.GuiRect.x - 9f, pin.GuiRect.y - 9f,
                            pin.GuiRect.width + 18f, pin.GuiRect.height + 18f);
                        GiltFrameTheme.DrawOutline(halo, new Color(1f, 0.85f, 0.4f, pulse), 3f);
                    }

                    // Below the box rather than above it, so it cannot be hidden by the hover caption the
                    // block after this one draws over the same corner.
                    GiltFrameTheme.DrawShadowed(
                        new Rect(pin.GuiRect.x, pin.GuiRect.yMax + 2f, GiltFrameTheme.S(620f), GiltFrameTheme.S(20f)),
                        $"SELECTED · {_pinned.Label} · drag it here, nudge it with the arrow keys, or click empty space to let go",
                        GiltFrameTheme.Value);
                }
            }

            // Grips and the label are drawn after every box, so a later handle can never paint over them.
            DrawGrips();

            LayoutTarget labelled = _resizing ?? _dragging ?? _hovered;
            if (labelled == null) return;
            Handle h = HandleFor(labelled);

            string caption = $"{labelled.Label}   x{LayoutEngine.GetScale(labelled):0.##}";

            float rotation = LayoutEngine.GetRotation(labelled);
            if (!Mathf.Approximately(rotation, 0f)) caption += $"   {rotation:0}°";

            Vector2 offset = LayoutEngine.GetOffset(labelled);
            if (offset != Vector2.zero) caption += $"   ({offset.x:0.#}, {offset.y:0.#})";

            var labelRect = new Rect(h.GuiRect.x, h.GuiRect.y - GiltFrameTheme.S(20f), GiltFrameTheme.S(560f), GiltFrameTheme.S(20f));
            GiltFrameTheme.DrawShadowed(labelRect, caption, GiltFrameTheme.Value);
        }

    }
}
