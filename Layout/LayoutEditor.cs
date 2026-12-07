using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using BarrkUI.Configuration;
using BarrkUI.UI;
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
    // cycling and scroll views use, so it is the one reading guaranteed to work here. (Read through VosWindows.Wheel since 0.11.4:
    // the F10 window is modal, so the game is told the wheel is 0 while it is up, and the registry keeps the real reading.)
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
        //
        // Still 10 rather than wider, because it is no longer load-bearing: with Grab Whole Sections on
        // (the default since 0.9.2) the whole interior grabs the panel anyway, and widening the band would
        // only eat into the interior of the SMALL groups, which are the ones that need theirs.
        private const float GroupGrabBand = 10f;

        // The F10 window has to be known to the registry (UI/VosWindows.cs) before anything asks it about the windows that are open, so
        // it registers when this class is first touched, which is the first frame of the plugin (Plugin.Update calls Tick).
        static LayoutEditor()
        {
            LayoutMenu.EnsureRegistered();
        }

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
        private static bool _pendingCommit;

        // Where the VikingOS menu is this frame. Held here because HandleMouse has to let the menu swallow
        // clicks that land on it, and that decision is made before the menu draws itself.
        private static Rect _menuRect;

        // ---- snapping state ----
        //
        // Every gesture here is measured from its START, not frame to frame, precisely because of
        // snapping: a per-frame delta pipeline would feed each frame's snap correction into the next
        // frame's input and the element would fight the guide. Anchored to the start, "where should it be"
        // is a pure function of the total mouse travel, and releasing a snap is just moving past the
        // threshold. The guides themselves live in LayoutSnap, which the HUD widgets share.
        private static Vector2 _dragStartMouse;
        private static Vector2 _dragStartOffset;      // the element's Offset when the drag began
        private static Rect _dragStartRect;           // its GUI rect when the drag began

        // The same discipline for a corner-grip resize, which had no snapping at all before 0.9.2 and was
        // written as a frame-to-frame delta because of it. _resizeApplied is the running total already
        // handed to LayoutEngine.Resize, so each frame can ask for an absolute size and pay only the
        // difference - which is what lets the dragged edge sit still on a guide instead of creeping.
        private static Vector2 _resizeStartMouse;
        private static Rect _resizeStartRect;
        private static Vector2 _resizeApplied;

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

            // EDIT MODE IS THE F10 WINDOW, and the window is the one that holds the cursor and stands the game down (menus schema v2,
            // rule 8, kept by UI/VosWindows.cs for every VikingOS window): the registry frees the cursor and claims the game's input
            // for as long as it is open, from Plugin.Update, and lets both go when it closes. This used to be claimed here by hand -
            // and for seven versions the INPUT half was missing, which is why arranging the health bar swung an axe at whatever was
            // in front of you: freeing the CURSOR is not taking the INPUT, and e.Use() cannot do it (IMGUI events and ZInput are two
            // readings of the same button). One token on Chat.HasFocus() - the gate Player.TakeInput and PlayerController.TakeInput
            // both open with - switches off movement, attacking and mouse-look together; that is what the registry raises.
            //
            // Text focus is NOT the registry's and stays here, deliberately: nobody is typing, and claiming text focus would jam the
            // "stand down while typing" gate that the edit-mode key itself has to get through. See SetHasTextFocus below.
            if (active) LayoutMenu.Open();
            else LayoutMenu.CloseWindow();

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
            // Close on world exit rather than leaving a dead overlay up, and so the cursor is released. Rule 12: the same when
            // what edit mode is about is gone - the player died, or a cutscene began (sleeping, the arrival, a cinematic) -
            // through the same exit path as every other way out (the Close button, Esc, the pause menu and the key itself).
            if (_active && (!SessionState.PlayerReady || PlayerGone()))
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

            // ⚠️ RUN THE PANEL RELAY FOR WHOEVER IS HOLDING THE GATE, NOT JUST FOR EDIT MODE.
            //
            // 0.9.2 wrote HandlePanelKeys because standing the game's input down takes vanilla's own Tab and
            // M with it - both hang off the very gate we hold (InventoryGui.Update 41462, Minimap.Update
            // 47165 each open with !Chat.instance.HasFocus()). 0.9.4 gives the chat chrome and the trade
            // window the same standing claim, so they inherit the same side effect, and the answer is the
            // one already written here rather than a second copy of it. Otherwise a trade window on screen
            // is a Tab key that does nothing, which is the "traded one bug for another" outcome that note
            // was warning about.
            //
            // Gated on UIFocus.BlocksGameInput specifically, and NOT on HasTextFocus: text focus means
            // somebody is typing, and Tab belongs to the field they are typing in.
            if (!LayoutMenu.HasTextFocus && !UIFocus.HasTextFocus && UIFocus.BlocksGameInput)
            {
                HandlePanelKeys();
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

        private static bool PlayerGone()
        {
            Player player = Player.m_localPlayer;
            return player == null || player.IsDead() || player.InCutscene();
        }

        // ---- opening the screens you came here to arrange -------------------------------------------------
        //
        // Standing the game's input down (see SetActive) takes vanilla's own panel hotkeys with it, because
        // they hang off the very gate we are holding: InventoryGui.Update (decompile 41462) and
        // Minimap.Update (47165) each open with `!Chat.instance.HasFocus()`. Left alone, that trades one bug
        // for another - "F10, then open the inventory and arrange it" is the whole workflow, and Tab would
        // do nothing.
        //
        // TWO KEYS, DELIBERATELY, and this is not the start of reimplementing vanilla's input. Everything
        // else worth arranging is reachable once one of these is up: the Compendium, Skills and Trophies are
        // BUTTONS on the inventory screen, and a uGUI button is driven by the EventSystem and never went
        // through TakeInput at all. These two are the only screens with no door except a key.
        //
        // ResetButtonStatus for the same reason vanilla calls it on the same button (41487): without it the
        // press is still pending when the editor closes on the very next frame, and the panel toggles twice.
        private static void HandlePanelKeys()
        {
            // The same stand-downs vanilla applies to these two keys, minus the one we are holding
            // ourselves. Without them, Tab typed into the console or into a sign would open the inventory
            // behind it - we would have re-created the keystroke leak of 0.6.5 in a new place. (The menu's
            // own text focus was already answered by an early return in Tick.)
            if (ChatInputFocused() || Console.IsVisible() || TextInput.IsVisible()
                || Minimap.InTextInput() || Menu.IsVisible()) return;

            if (ZInput.GetButtonDown("Inventory"))
            {
                ZInput.ResetButtonStatus("Inventory");

                InventoryGui gui = InventoryGui.instance;
                if (gui != null)
                {
                    if (InventoryGui.IsVisible()) gui.Hide();
                    else gui.Show(null);
                }
            }

            if (ZInput.GetButtonDown("Map") && Minimap.instance != null)
            {
                ZInput.ResetButtonStatus("Map");

                Minimap.instance.SetMapMode(Minimap.instance.m_mode == Minimap.MapMode.Large
                    ? Minimap.MapMode.Small
                    : Minimap.MapMode.Large);
            }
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
                if (ChatInputFocused()) return true;
                if (Console.IsVisible()) return true;
                if (TextInput.IsVisible()) return true;
                if (Minimap.InTextInput()) return true;
            }

            return false;
        }

        // Vanilla's own HasFocus() (decompile 34259-34266) spelled out rather than called, and the standing
        // rule says why: ONCE YOU PATCH A VANILLA PREDICATE YOU CAN NO LONGER USE IT TO ASK VANILLA'S
        // QUESTION. UIFocus postfixes Chat.HasFocus to report true whenever any VikingOS window holds the
        // input - which, since 0.9.2, includes edit mode itself. Calling it here would mean a rebound
        // LETTER key could open the editor and then never close it, because the editor's own claim would
        // read back as "the player is typing". The same trap the 0.6.6 and 0.8.0 fixes each hit once.
        //
        // ChatOverhaulWindow.ChatInputFocused is the same three lines for the same reason; kept local
        // rather than shared because the chat half of the mod can be switched off by the server and the
        // layout editor cannot depend on it being installed.
        private static bool ChatInputFocused()
        {
            Chat chat = Chat.instance;
            return chat != null
                   && chat.m_chatWindow != null
                   && chat.m_chatWindow.gameObject.activeInHierarchy
                   && chat.m_input != null
                   && chat.m_input.isFocused;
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

            // The F10 window is modal, so the game itself is told the wheel is 0 while it is up (rule 8: the camera must not zoom
            // under it): the registry keeps the real reading for whoever scrolls by hand, and this is such a window.
            float scroll = VosWindows.Wheel;
            if (Mathf.Approximately(scroll, 0f)) return;

            // A turn of the wheel over the window itself is the window's - its list scrolls - and not a resize of whatever happens
            // to be pinned behind it.
            Vector3 mouse = Input.mousePosition;
            if (LayoutMenu.CurrentRect.Contains(new Vector2(mouse.x, Screen.height - mouse.y))) return;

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

                bool sections = SectionModeWanted(e);
                float bestArea = float.MaxValue;

                // THE BORDER BAND ONLY RUNS WHEN THE PICK IS BEING PRECISE. It exists to reach a specific,
                // possibly nested, group; with Grab Whole Sections on, the whole interior already reaches
                // the panel, and running the band first would mean the one place on a panel where you do
                // NOT get the panel is its own outside edge - the exact spot you would aim at for it.
                if (!sections)
                {
                    float band = GiltFrameTheme.S(GroupGrabBand);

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

                    // ---- GRAB WHOLE SECTIONS -------------------------------------------------------
                    //
                    // *"make it easier to lock on to and move whole sections at once"*. The pass above
                    // finds the precise thing under the cursor, and inside a panel that is a slot, a
                    // label or a bar fill - almost never the thing anybody was pointing at. So it is
                    // PROMOTED to the outermost panel it belongs to, and the whole panel moves.
                    //
                    // Promoted from the exact hit rather than picked directly as "the biggest group
                    // containing the cursor", which was the first attempt and is a worse rule: several
                    // large groups overlap (the minimap's large mode covers the screen, build mode sits
                    // over the HUD), so "biggest containing the point" hands you whichever giant box
                    // happens to be there rather than the section the thing under your cursor is part
                    // of. Starting from the precise hit and walking UP its own ancestry cannot make that
                    // mistake - the answer is always the section of the thing you were pointing at.
                    //
                    // Shift reaches back inside for the individual piece (it was Ctrl until 0.9.5 - Ctrl
                    // is now the freeform key, suspending snap for the length of a drag, by instruction).
                    if (sections) _hovered = SectionOf(_hovered);

                    _hoveredIsGroupGrab = _hovered != null && _hovered.IsGroup;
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
                    _dragStartMouse = mouse;
                    _dragStartOffset = LayoutEngine.GetOffset(_hovered);
                    _dragStartRect = HandleFor(_hovered).GuiRect;
                    LayoutSnap.Build(_hovered, null);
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
                    LayoutSnap.Clear();

                    if (LayoutSnap.Wanted(e))
                    {
                        var wouldBe = new Rect(_dragStartRect.x + travel.x, _dragStartRect.y + travel.y,
                            _dragStartRect.width, _dragStartRect.height);

                        travel += LayoutSnap.ForBox(wouldBe);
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
                    LayoutSnap.Clear();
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
                    _lastTouched = owner;

                    // Anchored to the start, exactly as a move is, and for the same reason - the snap
                    // correction below has to be a pure function of total travel or the edge fights the
                    // guide it is trying to sit on.
                    _resizeStartMouse = mouse;
                    _resizeStartRect = handle.GuiRect;
                    _resizeApplied = Vector2.zero;
                    LayoutSnap.Build(owner, null);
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
                    Vector2 travel = mouse - _resizeStartMouse;

                    // ⚠️ A RESIZE SNAPS TOO, SINCE 0.9.2, AND ONLY THE EDGE UNDER THE CURSOR IS A
                    // CANDIDATE. The opposite edge is being held still on purpose (see the pivot
                    // compensation below), so offering it as a snap target would resize the box to a
                    // width nobody asked for the moment the far side happened to pass a guide.
                    LayoutSnap.Clear();

                    if (LayoutSnap.Wanted(e))
                    {
                        // Which edge the grip is dragging, in GUI space. `v` is in CANVAS terms where 1 is
                        // the top, and GUI y grows downward, so the top edge is the rect's MINIMUM y.
                        float edgeX = (_resizeH == 1 ? _resizeStartRect.xMax : _resizeStartRect.xMin) + travel.x;
                        float edgeY = (_resizeV == 1 ? _resizeStartRect.yMin : _resizeStartRect.yMax) + travel.y;

                        travel += LayoutSnap.ForEdges(edgeX, edgeY);
                    }

                    Handle handle = HandleFor(_resizing);

                    // Screen pixels to canvas units, and GUI's downward y to the canvas's upward y.
                    float dx = travel.x * handle.UnitsPerPixel.x;
                    float dy = -travel.y * handle.UnitsPerPixel.y;

                    // Dragging a right/top edge grows the box by the movement; dragging a left/bottom edge
                    // grows it by the opposite, because moving left makes it wider.
                    //
                    // These are TOTALS measured from the start of the gesture, so what is applied this
                    // frame is the total minus whatever has already been handed over.
                    var wanted = new Vector2(_resizeH == 1 ? dx : -dx, _resizeV == 1 ? dy : -dy);
                    Vector2 delta = wanted - _resizeApplied;

                    if (delta == Vector2.zero)
                    {
                        e.Use();
                        break;
                    }

                    // Hold the opposite corner still. Growth spreads around the pivot in proportion to where
                    // the pivot sits, so the edge we are NOT dragging moves by pivot-many units unless we
                    // cancel it out. Worked through: with pivot.x = 0 the box only ever extends rightwards,
                    // so dragging the right edge needs no correction (dw * 0) while dragging the left edge
                    // needs the full -dw to stop the right edge running away.
                    if (!LayoutEngine.TryGetRectInfo(_resizing, out Vector2 pivot, out _)) break;

                    _resizeApplied = wanted;

                    var compensation = new Vector2(
                        delta.x * (_resizeH == 1 ? pivot.x : -(1f - pivot.x)),
                        delta.y * (_resizeV == 1 ? pivot.y : -(1f - pivot.y)));

                    LayoutEngine.Resize(_resizing, delta, compensation);

                    _pendingCommit = true;
                    e.Use();
                    break;
                }

                case EventType.MouseUp:
                    Diagnostics.Trace(() => $"layout editor: resized {_resizing.Label} to {LayoutEngine.GetSize(_resizing)}");
                    Touch(_resizing);
                    _resizing = null;
                    _resizeApplied = Vector2.zero;
                    LayoutSnap.Clear();
                    Commit();
                    e.Use();
                    break;
            }
        }

        // ---- whole sections -----------------------------------------------------------------------------

        // Shift INVERTS the setting rather than only ever switching sections off, so whichever way the
        // player has it, the other behaviour is one modifier away and neither is unreachable. This moved
        // OFF Ctrl in 0.9.5: Ctrl is now the freeform key (suspends snapping), by instruction. Shift's
        // only other job is the fine-rotation step, which lives on the [ ] keys and cannot collide with a
        // click.
        private static bool SectionModeWanted(Event e)
        {
            bool on = ConfigManager.layoutSectionMode == null || ConfigManager.layoutSectionMode.Value;
            bool inverted = e != null && e.shift;
            return on != inverted;
        }

        // The outermost group this element belongs to - what a player means by "the panel it is part of".
        //
        // Ancestry is read off the ids, which are hierarchy PATHS from a discovery root, so a proper
        // prefix ending in '/' is an ancestor and nothing else can be. Outermost means lowest Depth; the
        // root itself is never registered, so on the HUD that lands on `healthpanel` rather than on
        // `hudroot`, and on the inventory screen it lands on `Player`, `Crafting` or `Texts`. Exactly the
        // granularity the element list already calls a panel.
        //
        // Returns the element itself when it has no group ancestor, so this is always safe to apply.
        //
        // Public because the menu offers the same promotion as a button: an element found through the
        // search box is found by NAME, and a name is exactly the case where you cannot see that the thing
        // you asked for is one slot of a panel you meant to move whole.
        public static LayoutTarget SectionOf(LayoutTarget target)
        {
            if (target == null) return null;

            LayoutTarget best = target.IsGroup ? target : null;

            for (int i = 0; i < _handles.Count; i++)
            {
                LayoutTarget t = _handles[i].Target;

                if (t == target || !t.IsGroup) continue;
                if (!target.Id.StartsWith(t.Id + "/", System.StringComparison.Ordinal)) continue;
                if (best != null && t.Depth >= best.Depth) continue;

                best = t;
            }

            return best ?? target;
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

                    // The METAL, not a literal gold: these are the same ornament as the frames, and before
                    // 0.9.2 they were spelled out as constants - so a player who set Metal Colour to silver
                    // got silver frames and gold grips. See GiltFrameTheme.Metal.
                    GiltFrameTheme.DrawFill(grip, active
                        ? GiltFrameTheme.MetalBright(0.95f)
                        : GiltFrameTheme.Metal(0.55f));

                    GiltFrameTheme.DrawOutline(grip, GiltFrameTheme.MetalDeep(0.9f), 1f);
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
                //
                // The two attention colours ride the player's metal; the CUSTOMISED green and the plain
                // white do not, and that is the line. Green says "you have changed this" and red says "this
                // is a grab handle" - they are meanings, not decoration, and a player who recoloured their
                // frames to green would otherwise lose the only mark that tells changed from unchanged.
                Color tint = isHot ? GiltFrameTheme.Metal(0.30f)
                    : isHover ? GiltFrameTheme.Metal(0.18f)
                    : isCustomised ? new Color(0.4f, 0.9f, 0.5f, 0.08f)
                    : new Color(1f, 1f, 1f, 0.02f);

                Color line = isHot || isHover ? GiltFrameTheme.Metal(0.95f)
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
            LayoutSnap.DrawGuides();

            // The menu-selected element, drawn after every box so no other handle can paint over it. The
            // solid outline STAYS for as long as the selection does - it is the answer to "which one is
            // selected" - and a pulsing halo runs outside it for the first few seconds, which is the
            // answer to "where on the screen is it", the question the search box is actually asked.
            if (_pinned != null)
            {
                Handle pin = HandleFor(_pinned);
                if (pin.GuiRect.width > 0f)
                {
                    GiltFrameTheme.DrawFill(pin.GuiRect, GiltFrameTheme.Metal(0.18f));
                    GiltFrameTheme.DrawOutline(pin.GuiRect, GiltFrameTheme.MetalBright(1f), 4f);

                    if (Time.unscaledTime < _pinnedFlashUntil)
                    {
                        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
                        var halo = new Rect(pin.GuiRect.x - 9f, pin.GuiRect.y - 9f,
                            pin.GuiRect.width + 18f, pin.GuiRect.height + 18f);
                        GiltFrameTheme.DrawOutline(halo, GiltFrameTheme.Metal(pulse), 3f);
                    }

                    // Below the box rather than above it, so it cannot be hidden by the hover caption the
                    // block after this one draws over the same corner. As wide as its words: a longer language does not run past it.
                    string selected = VosText.L("vos_layout_selected_note", LayoutMenu.DisplayName(_pinned));
                    float selectedW = Mathf.Max(GiltFrameTheme.S(620f), GiltFrameTheme.Value.CalcSize(new GUIContent(selected)).x + 8f);
                    GiltFrameTheme.DrawShadowed(
                        new Rect(pin.GuiRect.x, pin.GuiRect.yMax + 2f, selectedW, GiltFrameTheme.S(20f)),
                        selected,
                        GiltFrameTheme.Value);
                }
            }

            // Grips and the label are drawn after every box, so a later handle can never paint over them.
            DrawGrips();

            LayoutTarget labelled = _resizing ?? _dragging ?? _hovered;
            if (labelled == null) return;
            Handle h = HandleFor(labelled);

            // The element's name for the player (its Label and Id stay English: they are what saved layouts and the console look up).
            string caption = $"{LayoutMenu.DisplayName(labelled)}   x{LayoutEngine.GetScale(labelled):0.##}";

            float rotation = LayoutEngine.GetRotation(labelled);
            if (!Mathf.Approximately(rotation, 0f)) caption += $"   {rotation:0}°";

            Vector2 offset = LayoutEngine.GetOffset(labelled);
            if (offset != Vector2.zero) caption += $"   ({offset.x:0.#}, {offset.y:0.#})";

            var labelRect = new Rect(h.GuiRect.x, h.GuiRect.y - GiltFrameTheme.S(20f), GiltFrameTheme.S(560f), GiltFrameTheme.S(20f));
            GiltFrameTheme.DrawShadowed(labelRect, caption, GiltFrameTheme.Value);
        }

    }
}
