using System;
using System.Collections.Generic;
using BepInEx.Logging;
using SharedMedia;
using SharedUI;
using TMPro;
using UnityEngine;
using BarrkUI.Layout;

namespace BarrkUI.ChatOverhaul
{
    // The chat add-on: the always-shout toggle and the emoji picker, DOCKED to the vanilla chat box, plus
    // a hover tooltip for any <link> region inside vanilla's own chat log text - and, separately, the
    // item-share box that opens with the inventory screen.
    //
    // NOT A WINDOW OF ITS OWN, deliberately, since 0.4.1. The first version was an independently movable
    // gilt panel, which meant two separate chat-shaped things on screen that the player had to position
    // and keep track of separately. Now the add-on derives its rect from the chat box every frame - move
    // or resize the chat (the layout engine owns that) and the controls come along - and ONE shared frame
    // is drawn around the union of both, so chat and controls read as a single window.
    //
    // Docked to the RIGHT of the chat box when there is room, to the LEFT when there is not - the common
    // layout parks chat flush against the screen's right edge, where a right-side dock would be off
    // screen and the options unreachable.
    //
    // Tick() does per-frame STATE tracking (drag begin/end) and must run from Update(), not OnGUI() - OnGUI
    // fires multiple times per frame (Layout then Repaint), which would double-count a drag-release
    // transition. Draw() does the actual IMGUI rendering and must run from OnGUI().
    internal static class ChatOverhaulWindow
    {
        // Every cross-mod identifier is VikingOS-prefixed. UIFocus is a registry SHARED between mods through
        // libs-Tools, so a bare class name would collide with any other mod that happens to have a class of
        // the same name and let one mod's window clear the other's cursor request.
        public const string WindowId = "VikingOS_ChatOverhaulWindow";

        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ChatOverhaulWindow");

        private static GUIStyle _tooltipBody;
        private static GUIStyle _tooltipBodySource;

        private static bool _wasDragging;
        private static ItemDrop.ItemData _lastDraggedItem;

        // Set when DropOutsidePatch already shared the item this click - Tick's own release detection
        // fires on the same drag-ended transition and would share it a second time.
        private static bool _suppressReleaseShare;

        // Where the add-on strip drew last, kept for the frames where the chat box itself is hidden
        // (vanilla hides it on a ten-second timer) but the strip is still in use - a frame drag, a press
        // on one of its buttons. Starts empty; until the chat box has been seen once there is nothing to
        // dock to and nothing is drawn.
        private static Rect _addonRect;
        private static bool _addonKnown;
        private static Rect _frameRect;

        // ⚠️ _addonKnown IS "HAVE WE EVER SEEN IT", NOT "IS IT ON SCREEN NOW", AND THE TWO WERE BEING
        // CONFLATED. Once the chat box has been seen once, _addonKnown stays true for the session and
        // _addonRect keeps whatever it last held - which is correct for the frames where the strip is
        // hidden mid-gesture, and wrong for every other purpose. OverOwnChrome was answering "yes, that
        // is our chrome" for clicks landing in empty world where the strip had been ten minutes earlier,
        // which made TrackChromeClick hold the window in use and UNLOCK THE CURSOR for half a second in
        // the middle of a fight.
        //
        // Stamped where the strip commits to drawing, and read with the same two frames of grace the emoji
        // watchdog uses, for the same reason: OnGUI can run several times per frame but is not guaranteed
        // to have run between two consecutive Updates, and this is read from both.
        private static int _chromeDrawnFrame = -1;

        private static bool ChromeOnScreen => _addonKnown && Time.frameCount - _chromeDrawnFrame <= 2;

        // The three-dot drag handle at the left of the horizontal bar. Only meaningful while that placement
        // is drawing; TryStartFrameMove ignores it otherwise.
        private static Rect _stripGrip;
        private static bool _stripGripKnown;

        // Which placement family the chat box's width has already been adjusted for - horizontal (true) or
        // the side column (false). Null until the first placement is seen in this process, which is what
        // stops a world entry re-applying a widen that is already saved in layout.json. Deliberately NOT
        // cleared by ResetSession: the width it tracks lives in layout.json, which outlives the session.
        private static bool? _widthSyncedFor;

        // The second drop zone: a small share box docked to the character panel, drawn whenever the
        // inventory is open. The tester could not reach the chat-docked one at all - "i could not have the
        // chat and the inv open at the same time" - because vanilla hides the chat box on its own timer
        // while you are in the inventory, which left the strip parked wherever chat had last been seen,
        // often behind the inventory or off the edge. A box that opens WITH the inventory, beside the
        // panel you are dragging out of, needs no chat window to exist at all.
        private static Rect _invShareRect;
        private static Rect _invDropZone;
        private static bool _invShareKnown;

        // Moving that box. It was the one thing on screen the player could not place: everything else
        // rides layout.json or a window position, and this docked itself and stayed docked - "everything
        // is customizable, except we cant move the share item drop box". Grabbed by its TITLE ROW, never
        // by its face, because its face is a drop target and a click there means "share this". Held in
        // pixels while the drag runs and written to the config as screen fractions on release, for the
        // same reason HudWidgets does: ConfigEntry's setter saves the whole .cfg to disk on every write.
        private static bool _movingShare;
        private static Vector2 _shareGrabOffset;
        private static Vector2 _sharePos;

        // A click that lands on VikingOS's own chrome. Chat.Update drops the input's focus on ANY left
        // mouse down while focused (decompile 34306-34311), so pressing our own emoji button closed the
        // window that button lives in - "trying to click the emoji button closes the chat". The press is
        // NOT consumed here (the button underneath still needs it); it only records that the window is in
        // use, and hands focus back on release. The grace window covers the frame or two between
        // ActivateInputField and the input actually reporting isFocused.
        private static bool _chromePressed;
        private static bool _chromePressedWasFocused;
        private static float _chromeGraceUntil;

        // ⚠️ A DEADLINE ON THE PRESS, BECAUSE IT NOW HOLDS THE GAME'S INPUT AND NOT JUST THE CURSOR.
        //
        // _chromePressed is raised in OnGUI and cleared on the matching MouseUp, which TrackChromeClick
        // catches on rawType too so a release outside the window still counts. That was airtight enough
        // while the flag only kept a window visible. Since 0.9.4 it also feeds PumpInputClaim, and the cost
        // of the one path where a release could go missing - anything that stops Draw() being reached
        // between the press and the release - changed from "the chat strip lingers" to "the player cannot
        // move, attack or turn, with nothing on screen to explain it or dismiss it".
        //
        // Five seconds is far longer than any click and far shorter than a player working out what happened.
        // A genuine press-and-hold beyond it is a DRAG, and every drag has its own flag (_movingChat,
        // _movingShare, ChatWindowFix.Resizing) which PumpInputClaim reads separately - so nothing real is
        // cut short by this expiring.
        private static float _chromePressedUntil;

        private static bool ChromePressedLive => _chromePressed && Time.unscaledTime < _chromePressedUntil;

        private static bool ChromeBusy => ChromePressedLive || Time.unscaledTime < _chromeGraceUntil;

        // Frame-drag state: grabbing the gold band (or the strip's title row) moves the whole chat window -
        // chat box, input and controls together - through the same LayoutEngine offset the F10 editor
        // writes, so the arrangement persists like any other element's.
        private static bool _movingChat;
        private static Vector2 _moveLastMouse;

        // 9L: looked up each draw, so it follows a change of language.
        private static string MoveHint => VosText.L("vos_chat_move_hint");

        private static float _hintHeight;

        // ---- visibility --------------------------------------------------------------------------------

        // Vanilla's IsChatDialogWindowVisible() is NOT "the player opened chat" - it reads
        // m_chatWindow.gameObject.activeSelf (decompile 34268-34271), which Chat.Update drives off a timer:
        // m_chatWindow.SetActive(m_hideTimer < m_hideDelay) with m_hideDelay = 10f (34179, 34277) and
        // m_hideTimer reset to 0 on every INCOMING message (34392). Gating on it meant the panel appeared
        // and the cursor unlocked for ten seconds every time anybody said anything.
        //
        // This replicates vanilla's own HasFocus() (34259-34266) directly rather than calling it, because
        // SharedUI.UIFocus postfixes Chat.HasFocus to return true whenever any window has registered text
        // focus - which would latch this panel open the moment some other VikingOS window did so.
        private static bool ChatInputFocused()
        {
            Chat chat = Chat.instance;
            return chat != null
                && chat.m_chatWindow != null
                && chat.m_chatWindow.gameObject.activeInHierarchy
                && chat.m_input != null
                && chat.m_input.isFocused;
        }

        // The panel is up while you are typing, or while the inventory is open so there is something to
        // drag an item FROM.
        private static bool PanelVisible()
        {
            return ChatInputFocused() || InventoryGui.IsVisible();
        }

        // ---- per-frame state tracking (call from Update) --------------------------------------------------

        // Out of Tick, so Tick holds no closure: one capturing its locals was made at the top of its scope on EVERY call, drag or not
        // (0.13.0, D3.6: 28.7 bytes a call in the client rig's phase AL).
        private static void TraceReleased(bool visible, bool overZone, Vector2 releasedAt)
        {
            if (!Diagnostics.Enabled) return;
            Diagnostics.Trace(() =>
                $"drag released without sharing - invBox={_invShareKnown}, panelVisible={visible}, " +
                $"item={(_lastDraggedItem != null ? "yes" : "null")}, overDropZone={overZone} " +
                $"(mouse {releasedAt.x:F0},{releasedAt.y:F0} vs share box {_invDropZone.x:F0},{_invDropZone.y:F0} " +
                $"{_invDropZone.width:F0}x{_invDropZone.height:F0}).");
        }

        public static void Tick()
        {
            try
            {
                // Update() runs in the main menu and all the way through world load, where none of the
                // objects below exist yet. SessionState.IsLive is the single gate for "there is a world
                // with a spawned player in it".
                if (!SessionState.IsLive) return;

                InventoryGui gui = InventoryGui.instance;
                bool isDragging = gui != null && gui.m_dragGo != null && gui.m_dragItem != null;

                if (isDragging)
                {
                    if (!_wasDragging)
                    {
                        ItemDrop.ItemData started = gui.m_dragItem;
                        Diagnostics.Trace(() => $"drag started: {started.m_shared?.m_name ?? "?"} ({started.m_dropPrefab?.name ?? "no drop prefab"}).");
                    }
                    _lastDraggedItem = gui.m_dragItem;
                    _wasDragging = true;
                    return;
                }

                if (!_wasDragging)
                {
                    return;
                }

                // Transition frame: a drag that WAS active last frame just ended (vanilla itself cleared
                // m_dragGo/m_dragItem, whatever the outcome). If the release point is over our drop zone,
                // treat it as a share - using the item reference captured while it was still valid, since
                // vanilla may have already nulled its own fields by the time we get here.
                _wasDragging = false;

                if (_suppressReleaseShare)
                {
                    _suppressReleaseShare = false;
                    _lastDraggedItem = null;
                    return;
                }

                bool visible = PanelVisible();
                Vector2 releasedAt = GuiMousePosition();
                DropAction action = ActionFor(releasedAt);
                bool overZone = action != DropAction.None;

                // The trade zone does not need the chat panel to be visible - the trade window is its own
                // window and is on screen because somebody opened it.
                if (_lastDraggedItem != null && (visible || action == DropAction.Trade) && overZone)
                {
                    Deliver(action, _lastDraggedItem);
                }
                else
                {
                    TraceReleased(visible, overZone, releasedAt);
                }

                _lastDraggedItem = null;
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Tick)} failed (non-fatal, item-share drag detection disabled this frame). Reason: {ex}");
            }
        }

        // Releasing a carried item over the drop zone lands on vanilla's full-screen m_dropButton (the
        // backdrop behind the inventory), whose onClick is OnDropOutside - "throw the item on the ground"
        // (decompile 41400, 41732). So before this patch, sharing an item ALSO tossed it at your feet:
        // the only way to share without losing the item was to catch it mid-air, which is exactly what
        // the tester reported. The prefix claims the click when it lands on our zone: cancel the drag
        // (the item never actually left the inventory - the carried icon is only a visual), share, and
        // skip vanilla's drop entirely.
        [HarmonyLib.HarmonyPatch(typeof(InventoryGui), "OnDropOutside")]
        internal static class DropOutsidePatch
        {
            [HarmonyLib.HarmonyPrefix]
            private static bool Prefix(InventoryGui __instance)
            {
                try
                {
                    return !TryInterceptDropOutside(__instance);
                }
                catch (Exception ex)
                {
                    Log.LogError($"drop-zone intercept failed (non-fatal, vanilla drop runs). Reason: {ex}");
                    return true;
                }
            }
        }

        private static bool TryInterceptDropOutside(InventoryGui gui)
        {
            if (!SessionState.IsLive) return false;
            if (gui == null || gui.m_dragGo == null || gui.m_dragItem == null) return false;

            DropAction action = ActionFor(GuiMousePosition());
            if (action == DropAction.None) return false;
            if (action == DropAction.Share && !PanelVisible()) return false;

            ItemDrop.ItemData item = gui.m_dragItem;

            // Clear the drag BEFORE acting: SetupDragItem(null,..) is vanilla's own drag-cancel
            // (it destroys the carried icon and leaves the item in whichever inventory it lives in).
            gui.SetupDragItem(null, null, 1);
            _suppressReleaseShare = true;

            Diagnostics.Trace(() => $"drop zone claimed the release: {action} {item.m_shared?.m_name ?? "?"}.");
            Deliver(action, item);
            return true;
        }

        // Both release paths - the Update-side drag-ended transition and the OnDropOutside intercept - land
        // here, so "what does dropping an item somewhere do" has exactly one definition.
        private static void Deliver(DropAction action, ItemDrop.ItemData item)
        {
            switch (action)
            {
                case DropAction.Share:
                    ShareItem(item);
                    break;

                case DropAction.Trade:
                    // The item is NOT removed from the inventory here. Putting something on the table is a
                    // statement of intent; it does not leave your hands until both sides confirm and the
                    // server takes it - see TradeRpc.Settle.
                    Trading.TradeRpc.AddToOffer(item);
                    break;
            }
        }

        // The share message goes out on VikingOS's own RPC, which carries the item data and the chat line
        // together - see ItemShareRpc.cs. Always-shout is applied here as well as in AlwaysShoutPatch,
        // because that patch hooks Chat.SendText and this path deliberately does not go through it.
        private static void ShareItem(ItemDrop.ItemData item)
        {
            Talker.Type type = Configuration.ConfigManager.alwaysShout.Value
                ? Talker.Type.Shout
                : Talker.Type.Normal;

            ItemShareRpc.Send(item, type);
        }

        // ---- drawing (call from OnGUI) ---------------------------------------------------------------------

        public static void Draw()
        {
            try
            {
                // OnGUI runs in the main menu too. Release any standing cursor request on the way out -
                // UIFocus replaces GameCamera.UpdateMouseCapture for as long as ANY request is registered,
                // so leaving one set while no world is loaded unlocks the cursor over the main menu.
                if (!SessionState.IsLive)
                {
                    UIFocus.SetWantsCursor(WindowId, false);
                    return;
                }

                bool chatFocused = ChatInputFocused();

                // A move or resize in progress counts as "the window is in use" for every gate below.
                // The very click that STARTS either one defocuses the chat input - Chat.Update drops
                // focus on ANY left mouse down while focused (decompile 34306-34311) - so gating purely
                // on focus made the whole window vanish the moment you grabbed it, and the rest of the
                // drag ran blind. This is the fix for "chat disappears when I try to move it".
                bool adjusting = _movingChat || ChatWindowFix.Resizing;

                // Same defect, second symptom: a plain CLICK on our own emoji button defocused chat and
                // took the button's own window down with it. Recorded here, before any gate, and never
                // consumed - the button still receives the click it is being pressed with.
                TrackChromeClick(chatFocused);

                // THE ONE MOMENT THE INPUT LINE MUST BE ON SCREEN IS THE MOMENT TYPING STARTS. The box's
                // position is the player's own (layout.json), and a resolution change or a drag that
                // ended low can leave its bottom band - where the input line lives - past the screen
                // edge, which the player reads as "you can't see what you're typing". Checked on the
                // focus EDGE, not per frame: while typing, the box is theirs to move again.
                if (chatFocused && !_wasChatFocused) RescueOffscreenInput();
                _wasChatFocused = chatFocused;

                // PlayerPicker counts as "in use" for the same reason the emoji picker does: it is anchored
                // to the strip, so a strip that vanished while it was open would take it with it - and the
                // click that opened it is itself what defocuses the chat input.
                // LAYOUT EDIT MODE COUNTS AS IN USE, and this is the other half of letting F10 through while
                // chat is focused. The chat box is the hardest thing in the game to lay out precisely
                // because vanilla hides it on a ten-second timer that only INCOMING messages reset - so the
                // moment you stopped typing to go and drag it, the thing you were dragging disappeared.
                // While the editor is open the timer is held down and the box stays put. (0.8.2.)
                bool inUse = adjusting || ChromeBusy || EmojiPicker.BrowseOpen || PlayerPicker.IsOpen || GifPicker.IsOpen
                             || Layout.LayoutEditor.Active;

                // Only ASK for the cursor while chat is focused or the window is in use (releasing the
                // request mid-drag would hand the mouse back to the camera). When the inventory is open
                // vanilla has already released it (GameCamera.UpdateMouseCapture, 86440), so requesting
                // it there would suppress vanilla's own handling for no gain.
                UIFocus.SetWantsCursor(WindowId, chatFocused || inUse);

                // Before the visibility early-out: a frame drag in progress must keep receiving drag/up
                // events even on a frame where the panel flickers hidden (the click itself can defocus the
                // input for one frame before vanilla's Update re-activates it).
                PumpFrameMove();

                // Vanilla hides the chat box on a ten-second timer that only incoming messages reset -
                // mid-adjustment the box itself would wink out from under the frame being dragged, and
                // the emoji grid would lose the window it is anchored to.
                if (inUse && Chat.instance != null)
                {
                    Chat.instance.m_hideTimer = 0f;
                }

                // The default-to-fixed pass, run whenever the vanilla chat window is VISIBLE, focused or
                // not - an incoming message shows the box on its ten-second timer, and a box hanging off
                // the screen then is just as wrong as while typing. First sight this session and any
                // resolution change re-check; the focus edge above re-checks too. The stamped fit itself
                // runs in PumpDeferredFit, below, BEFORE DrawDocked measures the box.
                if (Chat.instance != null && Chat.instance.m_chatWindow != null
                    && Chat.instance.m_chatWindow.gameObject.activeInHierarchy
                    && (_rescueScreenW != Screen.width || _rescueScreenH != Screen.height)
                    && RescueOffscreenInput())
                {
                    _rescueScreenW = Screen.width;
                    _rescueScreenH = Screen.height;
                }

                // Any owed FitOnScreen pull-back (a ReconcileChatWidth resize, or a rescue stamped
                // above), run one repaint later so the box is measured at the size the engine has
                // actually applied. Runs before DrawDocked, so everything docked this pass measures the
                // corrected box.
                PumpDeferredFit();

                Configuration.ConfigManager.ApplyTheme();

                // The inventory share box is independent of every chat gate: it belongs to the inventory
                // screen, opens with it, and is the drop zone that works when there is no chat box up.
                DrawInventoryShareBox();

                // A freshly shared GIF pops up above the chat window whether or not the chat is showing -
                // during play it almost never is, which is the whole reason the popup exists.
                GifPeek.Draw(_addonKnown
                    ? _frameRect
                    : new Rect(GiltFrameTheme.S(24f), Screen.height * 0.55f, GiltFrameTheme.S(320f), GiltFrameTheme.S(120f)));

                // Not gated on the inventory any more. The strip used to stay up with the inventory open
                // because it carried the drop zone; now that the share box does, a strip of chat controls
                // parked at wherever chat last was is just clutter over the inventory.
                if (!chatFocused && !inUse)
                {
                    // Nothing left holding the pickers open, and no window for them to anchor to.
                    EmojiPicker.CloseBrowse();
                    PlayerPicker.Close();
                    GifPicker.Close();

                    if (Diagnostics.OverlayEnabled) DrawDebugOverlay(chatFocused);
                    return;
                }

                DrawDocked(chatFocused);

                if (chatFocused || ChatWindowFix.Resizing) ChatWindowFix.DrawGrip();

                DrawLinkTooltip();
                DrawEmoteZoomTooltip();

                if (Diagnostics.OverlayEnabled) DrawDebugOverlay(chatFocused);
            }
            catch (Exception ex)
            {
                Log.LogError($"{nameof(Draw)} failed (non-fatal, chat overhaul panel hidden this frame). Reason: {ex}");
            }
        }

        // Clears everything that belongs to the world being left. Called from SessionState.Reset - see the
        // note there about why nothing may be allowed to survive into the next session.
        public static void ResetSession()
        {
            _wasDragging = false;
            _lastDraggedItem = null;
            _suppressReleaseShare = false;
            _addonKnown = false;
            _invShareKnown = false;
            _movingShare = false;
            _movingChat = false;
            _chromePressed = false;
            _chromePressedUntil = 0f;
            _chromeGraceUntil = 0f;
            _chromeDrawnFrame = -1;
            _wasChatFocused = false;
            _fitAfterFrame = -1;
            _rescueScreenW = 0;
            _rescueScreenH = 0;
            UIFocus.SetBlocksGameInput(WindowId, false);
            EmojiPicker.CloseBrowse();
            PlayerPicker.Close();
            GifPicker.Close();
        }

        // ---- standing the game down while the pointer is on our chrome --------------------------------

        // ⚠️ THIS WINDOW FREED THE CURSOR AND NEVER TOOK THE INPUT, WHICH IS HALF A JOB.
        //
        // Reported for 0.9.4 as mouse trapping "very specific to using the mouse with the emoji menu", and
        // the emoji menu is only where it is loudest. Every control this file draws had the same hole:
        // UIFocus.SetWantsCursor was the ONLY token ever claimed here, and that one unlocks the pointer
        // without telling Player.TakeInput (decompile 17774) or PlayerController.TakeInput (22606)
        // anything at all. Both of those open with Chat.HasFocus(), which is the gate UIFocus patches -
        // and while chat is focused vanilla was answering it for us, which is exactly why this was never
        // noticed.
        //
        // THE CLICK ITSELF IS WHAT REMOVES THE COVER. Chat.Update (34306-34311) drops the input's focus on
        // any Mouse0 down while focused - SetSelectedGameObject(null), then m_input.SetActive(false). So
        // the frame you press one of our buttons is the frame vanilla's chat focus ends, and from that
        // frame until ActivateInputField takes effect nothing is holding the gate. A held left button in
        // that gap is an attack; a moved mouse is the camera turning under the pointer.
        //
        // AND IT CANNOT BE FIXED FROM OnGUI, which is what the 0.9.2 fix for the same class of bug already
        // established. Unity runs every Update before any OnGUI, so by the time an IMGUI control sees the
        // press, Player.Update has already asked and already been answered. A claim raised in reaction to
        // the click is a claim raised one frame too late, every time. e.Use() is no help either - IMGUI
        // events and ZInput are two independent readings of the same physical button.
        //
        // So the claim is raised on HOVER, from Update, before there is a click to be late for: if the
        // pointer is over a VikingOS surface that is on screen right now, the game does not get the mouse.
        // The rects are last frame's, which is correct - chrome does not teleport, and this is the same
        // one-frame-stale read TrackChromeClick has always made.
        //
        // BlocksGameInput rather than HasTextFocus, for the reason UIFocus spells out: nobody is typing at
        // a row of buttons, and text focus is what stands a rebound letter hotkey down.
        public static void PumpInputClaim()
        {
            try
            {
                // The player list's watchdog rides here, outside the chat gate: it is the one picker Plugin.Update does not
                // police itself, and the registry holds the cursor for it while it is open (see PlayerPicker.Watchdog).
                PlayerPicker.Watchdog();

                if (!SessionState.IsLive || !ChatFeatures.Enabled)
                {
                    UIFocus.SetBlocksGameInput(WindowId, false);
                    return;
                }

                // Mid-gesture counts whether or not the pointer is still over anything: a drag that started
                // on the frame band routinely leaves the rect it started in, and releasing the claim
                // half-way through would hand the mouse back to the camera in the middle of the drag.
                bool claim = _movingChat || _movingShare || ChatWindowFix.Resizing || ChromeBusy
                             || EmojiPicker.BrowseOpen || PlayerPicker.IsOpen || GifPicker.IsOpen

                             // ⚠️ Cursor.visible GATES THE HOVER TEST, AND WITHOUT IT THIS WOULD BE A
                             // DISASTER. Input.mousePosition does not stop reporting while the cursor is
                             // locked to the camera - it simply keeps whatever value it had when the
                             // pointer was last free. So "is the mouse over our chrome" asked during
                             // ordinary play is really "was the mouse over our chrome the last time you
                             // could see it", and a player who closed chat with the pointer resting on the
                             // strip would have walked away unable to attack, with the answer never
                             // changing because the position never changes. The claim belongs to a pointer
                             // the player can actually aim, which is exactly what Cursor.visible means -
                             // the same test HudWidgets already puts in front of its own drag handling.
                             //
                             // No feedback loop with UIFocus's cursor prefix: that one answers to
                             // WantsCursor, which this line does not touch.
                             || (Cursor.visible && OverOwnChrome(GuiMousePosition()));

                UIFocus.SetBlocksGameInput(WindowId, claim);
            }
            catch (Exception ex)
            {
                // Never leave the token standing on a failure - a claim nothing releases locks the player
                // out of their own game with nothing on screen to explain it.
                UIFocus.SetBlocksGameInput(WindowId, false);
                Log.LogError($"{nameof(PumpInputClaim)} failed (non-fatal, the game may read the mouse through the chat chrome this frame). Reason: {ex}");
            }
        }

        // ---- clicks on our own chrome -----------------------------------------------------------------

        // Observe-only: no e.Use(), because the control being pressed still has to receive this event. All
        // this does is remember that the press landed on a VikingOS surface, so the gates in Draw keep the
        // window alive across the frame where Chat.Update takes the input's focus away, and hand focus
        // back on release if the player was typing when they pressed.
        private static void TrackChromeClick(bool chatFocused)
        {
            Event e = Event.current;
            if (e == null) return;

            // Self-healing: past the deadline the flag stops counting (see ChromePressedLive), and leaving
            // it raised would also stop the NEXT press being recorded. Cleared here so a missing MouseUp
            // costs one gesture rather than every gesture after it.
            if (_chromePressed && Time.unscaledTime >= _chromePressedUntil) _chromePressed = false;

            if (!_chromePressed && e.type == EventType.MouseDown && e.button == 0 && OverOwnChrome(e.mousePosition))
            {
                _chromePressed = true;
                _chromePressedWasFocused = chatFocused;
                _chromePressedUntil = Time.unscaledTime + 5f;   // see the note on _chromePressedUntil
                return;
            }

            if (!_chromePressed) return;
            if (e.type != EventType.MouseUp && e.rawType != EventType.MouseUp) return;

            _chromePressed = false;

            // ActivateInputField does not make isFocused true on the same frame, so the gates need a
            // moment of slack or the window closes in the gap and takes the picker with it.
            _chromeGraceUntil = Time.unscaledTime + 0.5f;

            if (_chromePressedWasFocused) ChatWindowFix.RefocusInput();
        }

        // Everything VikingOS draws that a click can land on. The standing rule: anything new drawn inside
        // or beside the chat window MUST be added here, or Chat.Update's blanket "any left mouse down while
        // focused defocuses the input" (decompile 34306-34311) closes the window the new control lives in.
        // That is the bug that made the emoji button close its own picker before 0.6.1.
        // Public since 0.9.4: EmojiPicker asks it too, to tell "clicked away from the grid" apart from
        // "clicked the button that owns the grid". Those are the same physical click and opposite answers.
        public static bool OverOwnChrome(Vector2 mouse)
        {
            // ChromeOnScreen, not _addonKnown: a rect the strip left behind when the chat box timed out is
            // not a surface a click can land on. See the note on _chromeDrawnFrame.
            if (ChromeOnScreen && _addonRect.Contains(mouse)) return true;
            if (_invShareKnown && _invShareRect.Contains(mouse)) return true;

            Rect picker = EmojiPicker.PanelRect;
            if (picker.width > 0f && picker.Contains(mouse)) return true;

            Rect players = PlayerPicker.PanelRect;
            if (players.width > 0f && players.Contains(mouse)) return true;

            Rect gifs = GifPicker.PanelRect;
            if (gifs.width > 0f && gifs.Contains(mouse)) return true;

            Rect trade = Trading.TradeWindow.PanelRect;
            return trade.width > 0f && trade.Contains(mouse);
        }

        // ---- the docked strip -------------------------------------------------------------------------

        // The column width the Side placement uses, and therefore exactly the width the chat box gets back
        // when the strip stops standing beside it. One constant because the placement code and the one-shot
        // chat widen have to agree about it or the box ends up a few pixels wrong every time you toggle.
        private static float SideStripWidth => GiltFrameTheme.S(180f);
        private const float StripGap = 6f;

        private static Configuration.ConfigManager.ChatStripPlacement Placement =>
            Configuration.ConfigManager.chatStripPlacement != null
                ? Configuration.ConfigManager.chatStripPlacement.Value
                : Configuration.ConfigManager.ChatStripPlacement.Top;

        private static bool Horizontal => Placement != Configuration.ConfigManager.ChatStripPlacement.Side;

        // One row of buttons plus the padding above and below it. No title and no legend, deliberately:
        // both exist in the Side column because it has height to spare, and a horizontal bar's whole
        // purpose is to not spend any.
        private static float HorizontalStripHeight => GiltFrameTheme.S(28f) + GiltFrameTheme.S(14f);

        // ONE set of metrics that both the minimum and the drawing divide by - shared constants are what
        // keep the two from drifting apart and clipping again.
        private const float HStripPad = 7f;
        private const float HStripGap = 6f;
        private const float HStripGrip = 14f;
        private const float ReplyShare = 0.75f;
        // The hidden-shout toggle (0.13.0) rides beside Shout at the same narrow share as the lock: it is a small on/off switch.
        private const float HideShare = 0.7f;
        private const float HStripShares = 5f + ReplyShare + HideShare;

        // Guilds / Groups: the chat lock is one more, narrow, button at the end of the bar, present only when one of those mods is
        // (ChannelLock.Available). With neither, the bar is exactly what it was.
        private const float LockShare = 0.7f;
        private static bool LockOn => ChannelLock.Available;

        // What the five controls and the grip need to be drawn whole - MEASURED, from the widest FIXED
        // label each button can wear, with the style that actually draws it. The old version budgeted
        // S(82) per button, a guess that was wrong three ways at once: the "on" states draw in Primary,
        // which is a bigger font than Button; Pt() adds the flat font deltas AFTER the scale, so "Button
        // Text Size" widened the text and not the budget; and S() carries none of that. *"hout: O."* is
        // what the guess looks like once the labels outgrow it - the standing rule about never sizing a
        // box with S() alone, caught wearing a new hat. States are measured in BOTH styles and the max
        // taken, because a bar that resized when a toggle went on would move the buttons under the cursor.
        // The name-carrying labels (reply target, trade partner) are deliberately absent: they are
        // unbounded, so they are ellipsised to fit their button at draw time instead of driving the width.
        //
        // 9L (0.11.4): the labels are the PLAYER'S-LANGUAGE words (German and Russian run about 30% longer), so the bar is
        // as wide as the longest of them needs, and measured again whenever the language or a style changes (StripUnit).
        // A bar that would be wider than the screen - a long language on a small window - wraps to TWO ROWS instead
        // (see _stripTwoRows below), and a button whose words still do not fit its share draws them smaller (ChatUi.FitButton)
        // rather than cut off. So the bar can never be wider than the screen.
        private static float MinHorizontalStripWidth =>
            GiltFrameTheme.S(HStripPad) * 2f + GiltFrameTheme.S(HStripGrip)
            + GiltFrameTheme.S(HStripGap) * (LockOn ? 8f : 7f) + StripUnit() * (HStripShares + (LockOn ? LockShare : 0f));

        // The wrapped form: Shout, Hide, Emoji and GIF on the first row beside the grip, Whisper, Reply and Trade on the second,
        // so the widest row holds three shares instead of five and three quarters.
        private static float MinTwoRowStripWidth => Mathf.Max(
            GiltFrameTheme.S(HStripPad) * 2f + GiltFrameTheme.S(HStripGrip)
            + GiltFrameTheme.S(HStripGap) * 4f + StripUnit() * (3f + HideShare),
            // the second row, which carries the lock too when there is one (Whisper, Reply, Trade, Lock)
            GiltFrameTheme.S(HStripPad) * 2f + GiltFrameTheme.S(HStripGap) * (LockOn ? 3f : 2f) + StripUnit() * (2f + ReplyShare + (LockOn ? LockShare : 0f)));

        private static float TwoRowStripHeight =>
            GiltFrameTheme.S(28f) * 2f + GiltFrameTheme.S(HStripGap) + GiltFrameTheme.S(14f);

        // Set by DrawDocked each pass, read by DrawHorizontalStrip: this pass the bar is drawn in two rows.
        private static bool _stripTwoRows;

        // The width of the widest label one button can wear, in the player's language - cached, because the answer only
        // changes with the language or with the theme's styles (a text-size change rebuilds them as new objects, and a font
        // size change shows in fontSize), and measuring fourteen strings every pass is waste.
        private static float _unitWidth = -1f;
        private static string _unitLanguage;
        private static GUIStyle _unitButton, _unitPrimary;
        private static int _unitButtonSize, _unitPrimarySize;

        private static float StripUnit()
        {
            GUIStyle button = GiltFrameTheme.Button;
            GUIStyle primary = GiltFrameTheme.Primary;

            if (_unitWidth >= 0f && _unitLanguage == VosText.Language
                && ReferenceEquals(_unitButton, button) && ReferenceEquals(_unitPrimary, primary)
                && _unitButtonSize == button.fontSize && _unitPrimarySize == primary.fontSize)
            {
                return _unitWidth;
            }

            _unitLanguage = VosText.Language;
            _unitButton = button;
            _unitPrimary = primary;
            _unitButtonSize = button.fontSize;
            _unitPrimarySize = primary.fontSize;

            _unitWidth = Mathf.Max(
                Mathf.Max(LabelW(primary, VosText.L("vos_chat_shout_on")), LabelW(button, VosText.L("vos_chat_shout_off")),
                    LabelW(primary, VosText.L("vos_chat_hide_on")) / HideShare, LabelW(button, VosText.L("vos_chat_hide_off")) / HideShare),
                Mathf.Max(
                    Mathf.Max(LabelW(primary, VosText.L("vos_chat_emoji_shown")), LabelW(button, VosText.L("vos_chat_emoji"))),
                    Mathf.Max(
                        Mathf.Max(LabelW(primary, VosText.L("vos_chat_gif_shown")), LabelW(button, VosText.L("vos_chat_gif"))),
                        Mathf.Max(LabelW(button, VosText.L("vos_chat_whisper")),
                            Mathf.Max(LabelW(button, VosText.L("vos_chat_reply")) / ReplyShare,
                                LabelW(button, VosText.L("vos_chat_trade")))))));

            return _unitWidth;
        }

        // CalcSize includes the style's own padding, so this is the whole truth about one label.
        private static float LabelW(GUIStyle style, string label)
        {
            return style.CalcSize(new GUIContent(label)).x;
        }

        // The widest form of "prefix + name" that fits the button being drawn, ellipsised - measured
        // against that button's own style, because a character count knows nothing about glyph widths,
        // the player's text scale or the font deltas.
        private static string FitLabel(GUIStyle style, string prefix, string name, float width)
        {
            string full = prefix + (name ?? string.Empty);
            if (style.CalcSize(new GUIContent(full)).x <= width) return full;

            for (int keep = (name?.Length ?? 0) - 1; keep >= 1; keep--)
            {
                string candidate = prefix + name.Substring(0, keep) + "…";
                if (style.CalcSize(new GUIContent(candidate)).x <= width) return candidate;
            }

            return prefix.TrimEnd();
        }

        private static void DrawDocked(bool chatFocused)
        {
            // Rule 7 (amended 2026-12-13): the tooltip cleared first. The pickers drawn inside this run before the strip's buttons and
            // draw their own tips at their own ends; the player picker is drawn after the buttons and does NOT clear (ChatUi.BeginTip).
            ChatUi.BeginTip();
            float addonW = SideStripWidth;
            float gap = StripGap;

            // The chat box's live screen rect, from the same layout target the engine and the resize grip
            // use. When the chat box is hidden (vanilla's ten-second timer) the strip stays where it last
            // was, so a drag or a button press already in progress does not lose its window mid-gesture.
            if (ChatWindowFix.TryGetChatGuiRect(out Rect chat))
            {
                SyncChatWidthToPlacement();

                if (Horizontal)
                {
                    // 9L: a bar that needs more than the screen has (a long language, a small window) is drawn in two
                    // rows - narrower and taller - instead of being squeezed or cut off. Decided from the measured
                    // labels every pass, so it follows a change of language or of text size at once.
                    float maxBarW = Screen.width - GiltFrameTheme.Band * 2f - 8f;
                    _stripTwoRows = MinHorizontalStripWidth > maxBarW;

                    float barH = _stripTwoRows ? TwoRowStripHeight : HorizontalStripHeight;
                    float minBarW = _stripTwoRows ? MinTwoRowStripWidth : MinHorizontalStripWidth;

                    // THE BAR IS ALLOWED TO BE WIDER THAN THE CHAT BOX. It used to take the chat box's width
                    // and divide it, which means a narrow chat box does not produce narrow buttons, it
                    // produces buttons drawn past the edge - *"buttons are cut off"*. The bar now claims the
                    // width its own contents need and the shared frame wraps whichever is wider, so the
                    // buttons are always whole and the chat box keeps whatever width the player gave it.
                    // Never wider than the screen (maxBarW), whatever the language.
                    float barW = Mathf.Min(Mathf.Max(chat.width, minBarW), maxBarW);

                    // ...whichever is wider, but not INDEFINITELY wider: a chat box narrower than its own
                    // button bar leaves a band of dead framed space beside the log - *"chat needs to widen
                    // to fill the area"* (2026-08-15) - so the box is grown to match the bar, once per
                    // measured bar width, through the ordinary Resize channel. See ReconcileChatWidth.
                    ReconcileChatWidth(chat, barW);

                    // Kept on screen: a bar wider than its chat box grows to the right, and a chat box near
                    // the right edge would push it off. Pulled back rather than clipped.
                    float barX = Mathf.Min(chat.x, Screen.width - GiltFrameTheme.Band - 4f - barW);
                    barX = Mathf.Max(GiltFrameTheme.Band + 4f, barX);

                    // Top unless there is no room above, which a chat box parked near the top of the screen
                    // will not have. Same fits-or-flips rule the Side placement uses for left/right, and for
                    // the same reason: a strip drawn off screen cannot be clicked.
                    bool wantTop = Placement == Configuration.ConfigManager.ChatStripPlacement.Top;
                    bool fitsAbove = chat.y - gap - barH - GiltFrameTheme.Band - 4f >= 0f;

                    _addonRect = (wantTop && fitsAbove)
                        ? new Rect(barX, chat.y - gap - barH, barW, barH)
                        : new Rect(barX, chat.yMax + gap, barW, barH);
                }
                else
                {
                    bool fitsRight = chat.xMax + gap + addonW + GiltFrameTheme.Band + 4f <= Screen.width;

                    _addonRect = fitsRight
                        ? new Rect(chat.xMax + gap, chat.y, addonW, chat.height)
                        : new Rect(chat.x - gap - addonW, chat.y, addonW, chat.height);
                }

                _addonKnown = true;

                // ONE border around chat and controls together, drawn OUTSIDE both so the frame's band
                // never sits on top of the chat text. This is what makes the two read as a single window.
                Rect union = Union(chat, _addonRect);
                float pad = GiltFrameTheme.Band + 4f;
                var frame = new Rect(union.x - pad, union.y - pad, union.width + pad * 2f, union.height + pad * 2f);

                GiltFrameTheme.DrawFrame(frame);
                _frameRect = frame;

                // Grabbing the band ring (the frame minus the chat and the strip - which includes the gap
                // column between them) starts a window move. The strip's title row below doubles as a
                // fatter handle for the same drag.
                TryStartFrameMove(frame, chat);
            }

            if (!_addonKnown) return;   // chat box never seen yet this session - nothing to dock to

            // Past every early return: from here the strip IS being painted this pass. See _chromeDrawnFrame.
            _chromeDrawnFrame = Time.frameCount;

            HandleWheelScale();

            // The picker anchors to the shared frame and draws above it.
            EmojiPicker.Draw(_frameRect, chatFocused);
            GifPicker.Draw(_frameRect);

            // The strip's own fill is drawn only behind the CONTROLS - the chat half of the frame stays
            // transparent so the log text keeps reading against the world, exactly as vanilla drew it.
            GiltFrameTheme.DrawPanelFill(_addonRect);
            GiltFrameTheme.DrawOutline(_addonRect, new Color(0f, 0f, 0f, 0.35f), 1f);

            if (Horizontal)
            {
                DrawHorizontalStrip();
                PlayerPicker.Draw(_addonRect);
                DrawStripTip();
                return;
            }

            float x = _addonRect.x + GiltFrameTheme.S(8f);
            float w = _addonRect.width - GiltFrameTheme.S(16f);
            float y = _addonRect.y + GiltFrameTheme.S(8f);

            ChatUi.FitShadowed(new Rect(x, y, w, GiltFrameTheme.S(22f)), VosText.L("vos_chat_strip_title"), GiltFrameTheme.Header);
            y += GiltFrameTheme.S(26f);

            float toggleH = GiltFrameTheme.S(28f);
            DrawShoutToggle(new Rect(x, y, w, toggleH));
            y += toggleH + GiltFrameTheme.S(6f);

            DrawHideToggle(new Rect(x, y, w, toggleH));
            y += toggleH + GiltFrameTheme.S(6f);

            DrawEmojiButton(new Rect(x, y, w, toggleH));
            y += toggleH + GiltFrameTheme.S(6f);

            DrawGifButton(new Rect(x, y, w, toggleH));
            y += toggleH + GiltFrameTheme.S(6f);

            // ---- the rest of the strip -------------------------------------------------------------
            //
            // The strip is as tall as the chat box it docks to, and below the two original controls all of
            // that was empty grey. These are the things you reach for while the chat window is already
            // open and the cursor is already free, which is the same test shout and emoji passed.
            //
            // No drop zone here, still, and for the reason 0.6.2 removed the last one: the share box that
            // opens with the inventory is the one you can actually reach with an item in hand. These are
            // all click targets, not drop targets.
            y = DrawWhisperButtons(x, y, w, toggleH);
            y = DrawTradeButton(x, y, w, toggleH);
            if (LockOn)
            {
                DrawLockButton(new Rect(x, y, w, toggleH));
                y += toggleH + GiltFrameTheme.S(6f);
            }

            string hint = MoveHint;
            _hintHeight = GiltFrameTheme.Note.CalcHeight(new GUIContent(hint), w);

            // Pinned to the BOTTOM of the strip rather than following the buttons. It is a legend, not a
            // control, and a legend that drifts up and down as buttons appear reads as another button.
            float hintY = Mathf.Max(y, _addonRect.yMax - GiltFrameTheme.S(8f) - _hintHeight);
            GUI.Label(new Rect(x, hintY, w, _hintHeight), hint, GiltFrameTheme.Note);

            // Drawn after the strip so it sits over it, and anchored to the strip's own rect.
            PlayerPicker.Draw(_addonRect);
            DrawStripTip();
        }

        // The strip's tooltips (menus schema v2 rule 7, for a panel with no GUI.Window to draw them in): the tip of the
        // button under the pointer, drawn at the cursor and clamped to the screen by the helper the pickers use. Only while
        // the pointer is on the strip itself - a picker draws its own, and a tip can never show over the chat log.
        private static void DrawStripTip()
        {
            ChatUi.DrawTip(_addonRect, new Rect(0f, 0f, Screen.width, Screen.height));
        }

        // ---- the horizontal bar -------------------------------------------------------------------------

        // The same five controls as the column, in one row across the full width of the chat box.
        //
        // Equal shares rather than measured widths: the labels change as you use them ("Shout: ON", the
        // reply target's name, "Trading: <partner>"), and a row whose buttons resize as their text changes
        // is a row whose buttons move under the cursor. Fixed shares stay still.
        //
        // The grip on the left is not decoration. In the Side column the title row doubles as a fat drag
        // handle; a bar that is buttons edge to edge has no such spare space, and the gold band ring around
        // the frame is only a few pixels wide. Three dots, the same gesture the share box got in 0.7.1.
        private static void DrawHorizontalStrip()
        {
            float pad = GiltFrameTheme.S(HStripPad);
            float gap = GiltFrameTheme.S(HStripGap);
            float gripW = GiltFrameTheme.S(HStripGrip);
            float h = GiltFrameTheme.S(28f);

            float y = _addonRect.y + pad;
            float x = _addonRect.x + pad;

            DrawStripGrip(new Rect(x, y, gripW, h));
            float left = x;
            x += gripW + gap;

            // 9L: when the labels of the player's language need more than the screen has, the bar is two rows (see
            // _stripTwoRows). Row one is the grip, Shout, Emoji and GIF; row two is Whisper, Reply and Trade, across the
            // bar's full width (under the grip too). Same shares-not-measured-widths rule as below: the buttons stay put.
            if (_stripTwoRows)
            {
                float unit1 = Mathf.Max(1f, (_addonRect.xMax - pad - x - gap * 3f) / (3f + HideShare));

                DrawShoutToggle(new Rect(x, y, unit1, h));
                x += unit1 + gap;
                DrawHideToggle(new Rect(x, y, unit1 * HideShare, h));
                x += unit1 * HideShare + gap;
                DrawEmojiButton(new Rect(x, y, unit1, h));
                x += unit1 + gap;
                DrawGifButton(new Rect(x, y, unit1, h));

                y += h + gap;
                x = left;
                float unit2 = Mathf.Max(1f, (_addonRect.xMax - pad - left - gap * (LockOn ? 3f : 2f)) / (2f + ReplyShare + (LockOn ? LockShare : 0f)));

                DrawWhisperBarButton(new Rect(x, y, unit2, h));
                x += unit2 + gap;
                DrawReplyBarButton(new Rect(x, y, unit2 * ReplyShare, h));
                x += unit2 * ReplyShare + gap;
                DrawTradeBarButton(new Rect(x, y, unit2, h));
                if (LockOn)
                {
                    x += unit2 + gap;
                    DrawLockButton(new Rect(x, y, unit2 * LockShare, h));
                }
                return;
            }

            // Reply rides at three quarters of a share: it is the narrowest label of the five and sits
            // beside the Whisper button that fills it.
            float shares = HStripShares + (LockOn ? LockShare : 0f);
            float available = _addonRect.xMax - pad - x;

            // NO FLOOR ON THE SHARE, and that is the whole fix for *"buttons are cut off"*.
            //
            // This used to clamp the share up to a legibility minimum, which does not create the room it
            // asks for - it just draws the last button or two past the right-hand edge of the bar and off
            // the window. A button you cannot see is worse than a narrow one, and a narrow one is honest
            // about the space it has. The bar now divides exactly what it owns, and the chat box's own
            // width is the thing to widen if the labels are too tight.
            float unit = Mathf.Max(1f, (available - gap * (LockOn ? 7f : 6f)) / shares);

            DrawShoutToggle(new Rect(x, y, unit, h));
            x += unit + gap;

            DrawHideToggle(new Rect(x, y, unit * HideShare, h));
            x += unit * HideShare + gap;

            DrawEmojiButton(new Rect(x, y, unit, h));
            x += unit + gap;

            DrawGifButton(new Rect(x, y, unit, h));
            x += unit + gap;

            DrawWhisperBarButton(new Rect(x, y, unit, h));
            x += unit + gap;

            float replyW = unit * ReplyShare;
            DrawReplyBarButton(new Rect(x, y, replyW, h));
            x += replyW + gap;

            DrawTradeBarButton(new Rect(x, y, unit, h));
            if (LockOn)
            {
                x += unit + gap;
                DrawLockButton(new Rect(x, y, unit * LockShare, h));
            }
        }

        // The bar's buttons, one method each so the one-row and two-row layouts draw exactly the same thing. Every label is
        // the player's-language word; every button carries a tooltip (drawn by DrawStripTip); a label wider than its button is
        // drawn smaller by ChatUi.FitButton rather than cut off.

        private static void DrawEmojiButton(Rect r)
        {
            bool open = EmojiPicker.BrowseOpen;
            if (ChatUi.FitButton(r, VosText.L(open ? "vos_chat_emoji_shown" : "vos_chat_emoji"), VosText.L("vos_chat_emoji_tip"),
                open ? GiltFrameTheme.Primary : GiltFrameTheme.Button))
            {
                EmojiPicker.ToggleBrowse();
            }
        }

        // Guilds and Groups: lock what you type to your guild or group chat (ChannelLock). Shown only when one of those mods is installed;
        // greyed, not hidden, while the player is in neither, so the bar does not move. Lit while locked, and says which channel.
        private static void DrawLockButton(Rect r)
        {
            ChannelLock.Tick();
            ChannelLock.Channel now = ChannelLock.Current;
            bool on = now != ChannelLock.Channel.Off;
            bool can = ChannelLock.CanLock;
            string label = VosText.L(now == ChannelLock.Channel.Guild ? "vos_chat_lock_guild" : now == ChannelLock.Channel.Group ? "vos_chat_lock_group" : "vos_chat_lock");
            string tip = VosText.L(now == ChannelLock.Channel.Guild ? "vos_chat_lock_tip_guild" : now == ChannelLock.Channel.Group ? "vos_chat_lock_tip_group"
                                   : can ? "vos_chat_lock_tip" : "vos_chat_lock_tip_none");
            GUI.enabled = can;
            if (ChatUi.FitButton(r, label, tip, on ? GiltFrameTheme.Primary : GiltFrameTheme.Button)) ChannelLock.Cycle();
            GUI.enabled = true;
        }

        private static void DrawWhisperBarButton(Rect r)
        {
            if (ChatUi.FitButton(r, VosText.L("vos_chat_whisper"), VosText.L("vos_chat_whisper_tip"), GiltFrameTheme.Button))
            {
                PlayerPicker.Toggle("vos_chat_picker_whisper", (name, uid) => PrefillInput($"/w {name} "));
            }
        }

        // Named target and the disabled state, both exactly as the column draws them - "Reply" alone
        // asks the player to remember who last whispered them, which is the thing the button is for.
        // The name is fitted to the BUTTON rather than to a character count: nine characters of "W"
        // and nine of "i" are different widths, and only the style knows which this name is.
        private static void DrawReplyBarButton(Rect r)
        {
            bool canReply = WhisperRpc.CanReply;
            GUI.enabled = canReply;
            if (ChatUi.FitButton(r,
                canReply ? FitLabel(GiltFrameTheme.Button, "↩ ", WhisperRpc.LastFromName, r.width) : VosText.L("vos_chat_reply"),
                VosText.L("vos_chat_reply_tip"), GiltFrameTheme.Button))
            {
                PrefillInput("/r ");
            }
            GUI.enabled = true;
        }

        private static void DrawTradeBarButton(Rect r)
        {
            bool trading = Trading.TradeRpc.Busy;
            GUIStyle tradeStyle = trading ? GiltFrameTheme.Primary : GiltFrameTheme.Button;
            if (ChatUi.FitButton(r,
                trading ? FitLabel(tradeStyle, "⇄ ", Trading.TradeRpc.PartnerName, r.width) : VosText.L("vos_chat_trade"),
                VosText.L(trading ? "vos_chat_trading_tip" : "vos_chat_trade_tip"), tradeStyle))
            {
                if (trading) Trading.TradeWindow.BringToFront();
                else PlayerPicker.Toggle("vos_chat_picker_trade", (name, uid) => Trading.TradeRpc.Invite(name, uid));
            }
        }

        // The GIF search button. Greyed out, not hidden, when the server has turned GIF sharing off: the strip's
        // layout is measured for it, and a button that vanished would move the others under the cursor.
        private static void DrawGifButton(Rect r)
        {
            bool allowed = GifSearch.AllowedByServer;
            bool open = GifPicker.IsOpen;

            GUI.enabled = allowed;
            if (ChatUi.FitButton(r, VosText.L(open ? "vos_chat_gif_shown" : "vos_chat_gif"),
                VosText.L(allowed ? "vos_chat_gif_tip" : "vos_chat_gif_server_off"),
                open ? GiltFrameTheme.Primary : GiltFrameTheme.Button))
            {
                GifPicker.Toggle();
            }
            GUI.enabled = true;
        }

        // Puts text into the chat input and focuses it - the whisper button's trick, for the GIF panel.
        internal static void PrefillChatInput(string text) => PrefillInput(text);

        // Three gold dots, and the rect they occupy is registered as a drag handle by TryStartFrameMove.
        private static void DrawStripGrip(Rect r)
        {
            _stripGrip = r;
            _stripGripKnown = true;

            float d = Mathf.Max(2f, GiltFrameTheme.S(3f));
            float cx = r.center.x - d * 0.5f;
            float cy = r.center.y - d * 2.5f;

            var c = new Color(GiltFrameTheme.Gold.r, GiltFrameTheme.Gold.g, GiltFrameTheme.Gold.b, 0.75f);
            for (int i = 0; i < 3; i++)
            {
                GiltFrameTheme.DrawFill(new Rect(cx, cy + i * d * 2f, d, d), c);
            }

            // Says what the dots are for: an empty label over the grip carries the tip (the bar has no title row or legend).
            GUI.Label(r, new GUIContent(string.Empty, VosText.L("vos_chat_grip_tip")), GiltFrameTheme.Key);
        }

        // ---- keeping the chat box the right width -------------------------------------------------------

        // The Side column stands BESIDE the chat box, so the window as a whole is chat + 180. Move the
        // buttons to a horizontal bar and that 180 becomes dead screen unless the chat box takes it back;
        // move them back and the box has to give it up again or the window grows every time you toggle.
        //
        // Applied ONCE per transition, through the ordinary Resize channel, so it lands in layout.json as
        // a normal layout change the player can adjust or reset like any other. Not a permanent override:
        // widen or narrow the box afterwards and nothing here argues with it.
        //
        // Grows RIGHTWARD (offset compensated by half the delta against a centred pivot), because the
        // column is on the right whenever there is room for it there, which is the overwhelming case.
        private static void SyncChatWidthToPlacement()
        {
            bool horizontal = Horizontal;

            if (_widthSyncedFor.HasValue && _widthSyncedFor.Value == horizontal) return;

            // First sight of any placement in this session is recorded WITHOUT resizing. Otherwise every
            // world entry would re-apply the widen on top of the one already saved in layout.json.
            if (!_widthSyncedFor.HasValue)
            {
                _widthSyncedFor = horizontal;
                return;
            }

            if (!ChatWindowFix.TryGetChatHandles(out LayoutTarget target, out Vector2 unitsPerPixel)) return;

            // The same wait as ReconcileChatWidth, for the same reason: an unmeasured box refuses the
            // resize, and the transition must not be recorded as applied when it was not.
            if (!LayoutEngine.IsMeasured(target)) return;

            _widthSyncedFor = horizontal;

            float pixels = SideStripWidth + StripGap;
            float units = pixels * unitsPerPixel.x * (horizontal ? 1f : -1f);

            LayoutEngine.Resize(target, new Vector2(units, 0f), new Vector2(units * 0.5f, 0f));
            LayoutEngine.Commit();

            Diagnostics.Trace(() => $"chat strip is now {(horizontal ? "horizontal" : "a side column")}; " +
                                    $"chat box width adjusted by {units:F0} canvas units.");
        }

        // The last bar width the chat box was grown to match, so the reconcile is an EVENT (the measured
        // bar width changed - a text size moved, or the first sight this session) rather than a per-frame
        // rule. NaN until the first sight. Per-frame enforcement would argue with a player narrowing the
        // box mid-drag, which is exactly what SyncChatWidthToPlacement promises not to do.
        private static float _barWidthSynced = float.NaN;

        // The frame after which the deferred FitOnScreen pull-back runs; -1 when none is owed. Stamped by
        // ReconcileChatWidth and RescueOffscreenInput, honoured by DrawDocked on a LATER repaint - repaint,
        // not just a later frame, because input-event OnGUI calls arrive before that frame's engine pass
        // has applied any pending resize.
        private static int _fitAfterFrame = -1;

        // Last pass's answer to ChatInputFocused, so the rescue below fires once per focus gain rather
        // than per OnGUI call.
        private static bool _wasChatFocused;

        // The screen size the last rescue check ran against, so a resolution change re-checks: the box's
        // stored position is resolution-relative, but a box that FIT the old screen can hang off the new
        // one, and nothing else re-examines it. Zero until the box's first sight each session.
        private static int _rescueScreenW;
        private static int _rescueScreenH;

        // Stamp the deferred FitOnScreen when any part of the chat box hangs past a screen edge. A chat
        // box off the edge is never an arrangement - it is the input line you cannot read, the log you
        // cannot see, or a frame wrapping nothing - so unlike every other panel (where half-off IS a
        // legitimate parking spot, see ClampToScreen) this one defaults to fixing itself: on first sight,
        // on every focus gain, and on a resolution change. Once the fit runs it pulls the whole ensemble
        // fully on (bottom edge winning for a box taller than the screen - see FitOnScreen), and the
        // Commit lands the rescue in layout.json. Returns false when the box could not be measured yet
        // (layout discovery has not seen it), so the caller's once-per-resolution latch is not spent on
        // a check that never looked.
        private static bool RescueOffscreenInput()
        {
            if (!ChatWindowFix.TryGetChatGuiRect(out Rect chat)) return false;

            float margin = GiltFrameTheme.Band + 4f;   // FitOnScreen's own margin: the frame band comes back on too
            if (chat.x < margin || chat.y < margin
                || chat.xMax > Screen.width - margin || chat.yMax > Screen.height - margin)
            {
                _fitAfterFrame = Time.frameCount;
            }

            return true;
        }

        // Runs any owed FitOnScreen pull-back, one repaint after it was stamped. Repaint, not just a
        // later frameCount: Resize only RECORDS the wanted size and the engine writes the RectTransform
        // on its next pass, so a fit on an input event of the right frame can still measure last frame's
        // rect (the 0.9.5 alignment failure). Repaint events run after LateUpdate, when the box is real.
        // The gesture guard postpones rather than cancels - the stamp survives until a free repaint.
        // FitOnScreen writes anchoredPosition directly, so callers after this see the corrected rect.
        private static void PumpDeferredFit()
        {
            if (_fitAfterFrame < 0 || Time.frameCount <= _fitAfterFrame) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            if (_movingChat || ChatWindowFix.Resizing) return;

            if (!ChatWindowFix.TryGetChatHandles(out LayoutTarget fitTarget, out _))
            {
                _fitAfterFrame = -1;   // the box is not on screen: nothing to fit, as before
                return;
            }

            // 0.11.3: postponed, not spent, while the engine has not measured the box. FitOnScreen stands
            // down without a baseline just as Resize does (see ReconcileChatWidth), so the first-sight
            // rescue of a box that had only just appeared was thrown away and the box hung off the screen
            // edge until the next focus gain stamped another one.
            if (!LayoutEngine.IsMeasured(fitTarget)) return;

            _fitAfterFrame = -1;
            LayoutEngine.FitOnScreen(fitTarget, GiltFrameTheme.Band + 4f);
            LayoutEngine.Commit();
        }

        // Grow the chat box to its button bar's width, and pull the ensemble fully back on screen.
        //
        // The 0.9.5 bar MEASURES its labels, so it can be legitimately wider than the chat box - and the
        // shared frame then wraps a band of dead space beside the log, reported as *"chat needs to widen to
        // fill the area, and needs a nudge back on screen"* (2026-08-15, screenshot). The box adopting the
        // bar's width is what makes the two read as one window again, and FitOnScreen is the nudge: the
        // bar already pulls ITSELF back from the screen edge, but nothing was doing it for the box.
        //
        // Applied through the ordinary Resize channel so it lands in layout.json, adjustable and resettable
        // like any other change. Grows keeping the LEFT edge still (the bar aligns to the box's left), and
        // only ever grows - a box already wider than the bar means the bar took the box's width instead.
        private static void ReconcileChatWidth(Rect chat, float barW)
        {
            bool barUnchanged = !float.IsNaN(_barWidthSynced) && Mathf.Abs(barW - _barWidthSynced) < 0.5f;

            // Cheap early out: same bar, and the box is as wide as it (the usual state, every frame).
            if (barUnchanged && barW - chat.width < 2f) return;

            // Never mid-gesture: a drag or grip-resize in flight owns the box until it is released.
            if (_movingChat || ChatWindowFix.Resizing) return;

            if (!ChatWindowFix.TryGetChatHandles(out LayoutTarget target, out Vector2 unitsPerPixel)) return;

            // 0.11.3: the latch above is keyed on the bar width alone, so a RESET undid the grow for good
            // (F10 right-click reset, Reset All, a preset with no size for the chat): the box went back to
            // its vanilla width under an unchanged bar and stayed narrower until the game restarted. Same
            // bar but a box 2px+ narrower than it is therefore work to redo - but ONLY when the engine's
            // size adjustment is exactly zero, which is what a reset leaves. A non-zero adjustment is the
            // player's own grip or F10 handle narrowing the box (Resize accepts any size down to MinSize),
            // and that stays theirs. After the grow the adjustment is non-zero and the box as wide as the
            // bar, so this cannot repeat.
            if (barUnchanged && Mathf.Abs(LayoutEngine.GetSize(target).x) > 0.01f) return;

            // ⚠️ 0.11.3: NOT BEFORE THE ENGINE HAS MEASURED THE BOX. Resize does nothing at all without a
            // baseline, and a baseline takes three engine passes from the first frame the box is ACTIVE.
            // Vanilla's "I have arrived!" shout used to hide that: it put the box up at login, long before
            // anybody typed. With the shout switched off (AzuMiscPatches does it by default) the first
            // frame the box exists is the first Enter, which is this very pass - so the resize was refused,
            // the bar width below was recorded as dealt with anyway, and the box stayed its vanilla width
            // under a wider bar and frame for the rest of the run, every run: *"the chat and chat box dont
            // line up"* (2026-12-06; layout.json had the fit's x offset and w = 0). Nothing is recorded
            // until the resize can land - this comes back next pass.
            if (!LayoutEngine.IsMeasured(target)) return;

            _barWidthSynced = barW;

            float dwPixels = barW - chat.width;
            if (dwPixels >= 2f && LayoutEngine.TryGetRectInfo(target, out Vector2 pivot, out _))
            {
                float dw = dwPixels * unitsPerPixel.x;
                LayoutEngine.Resize(target, new Vector2(dw, 0f), new Vector2(pivot.x * dw, 0f));
            }

            // ⚠️ NOT FitOnScreen here. Resize only RECORDS the wanted size - the engine writes it to the
            // RectTransform on its next pass - so a fit run now measures the PRE-resize box, pulls back
            // too little, and the widening lands a frame later overhanging the edge, out of line with the
            // frame that wraps its bar - *"it did not line up with the gold trimmed box"* (2026-08-15,
            // second test). PumpDeferredFit runs the fit (and the Commit) next repaint, once the box is real.
            _fitAfterFrame = Time.frameCount;

            Diagnostics.Trace(() => $"chat box reconciled to its button bar: {barW:F0}px wide.");
        }

        // Whisper opens the list of who is online; Reply needs no list, because the person it answers is
        // already decided. So they are one row of two, sized to what each actually needs.
        private static float DrawWhisperButtons(float x, float y, float w, float h)
        {
            float gap = GiltFrameTheme.S(4f);
            float whisperW = (w - gap) * 0.55f;

            DrawWhisperBarButton(new Rect(x, y, whisperW, h));

            // The reply target is named on the button. "Reply" alone asks the player to remember who last
            // whispered them, which is exactly the thing the button exists to save them doing.
            bool canReply = WhisperRpc.CanReply;
            string label = canReply ? "↩ " + Shorten(WhisperRpc.LastFromName, 9) : VosText.L("vos_chat_reply");

            GUI.enabled = canReply;
            if (ChatUi.FitButton(new Rect(x + whisperW + gap, y, w - whisperW - gap, h), label, VosText.L("vos_chat_reply_tip"), GiltFrameTheme.Button))
            {
                PrefillInput("/r ");
            }
            GUI.enabled = true;

            return y + h + GiltFrameTheme.S(6f);
        }

        private static float DrawTradeButton(float x, float y, float w, float h)
        {
            bool trading = Trading.TradeRpc.Busy;

            // While a trade is live the button stops being "start one" and becomes the way back to a window
            // that may be buried under the inventory - which is where it will be, since trading means
            // dragging items out of it.
            string label = trading ? VosText.L("vos_chat_trading", Shorten(Trading.TradeRpc.PartnerName, 10)) : VosText.L("vos_chat_trade");

            if (ChatUi.FitButton(new Rect(x, y, w, h), label, VosText.L(trading ? "vos_chat_trading_tip" : "vos_chat_trade_tip"),
                trading ? GiltFrameTheme.Primary : GiltFrameTheme.Button))
            {
                if (trading)
                {
                    // Bring it back to the middle of the screen rather than doing nothing when it is already
                    // open somewhere the player cannot see.
                    Trading.TradeWindow.BringToFront();
                }
                else
                {
                    PlayerPicker.Toggle("vos_chat_picker_trade", (name, uid) => Trading.TradeRpc.Invite(name, uid));
                }
            }

            return y + h + GiltFrameTheme.S(6f);
        }

        // Types the command for the player and hands the keyboard back, caret at the end. The whole value of
        // the button over typing "/w " is that it also fills in a name spelled exactly right.
        private static void PrefillInput(string prefix)
        {
            Chat chat = Chat.instance;
            if (chat?.m_input == null) return;

            chat.m_input.text = prefix;
            chat.m_input.caretPosition = prefix.Length;
            chat.m_hideTimer = 0f;

            ChatWindowFix.RefocusInput();
        }

        // The strip is a fixed ~180 units wide and player names are not. Clipped with an ellipsis rather
        // than left to be cut off mid-glyph by the theme's TextClipping.Clip.
        private static string Shorten(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Length <= max ? value : value.Substring(0, max - 1) + "…";
        }

        // ---- moving and scaling the whole window ------------------------------------------------------

        // MouseDown on the gold band ring or the strip's title row begins a move. The drag itself is
        // continued by PumpFrameMove from Draw(), which stays alive even when the panel skips a frame.
        private static void TryStartFrameMove(Rect frame, Rect chatRect)
        {
            Event e = Event.current;
            if (e == null || _movingChat) return;
            if (e.type != EventType.MouseDown || e.button != 0) return;

            Vector2 m = e.mousePosition;

            // The column's title row, or - when the strip is a horizontal bar with no title row to spare -
            // the three-dot grip at its left end. Without one of the two, a bar of edge-to-edge buttons
            // leaves only the few pixels of band ring to grab the window by.
            Rect handle = Horizontal
                ? (_stripGripKnown ? _stripGrip : new Rect(0f, 0f, 0f, 0f))
                : new Rect(_addonRect.x + GiltFrameTheme.S(8f), _addonRect.y + GiltFrameTheme.S(8f),
                    _addonRect.width - GiltFrameTheme.S(16f), GiltFrameTheme.S(22f));

            bool onBand = frame.Contains(m) && !chatRect.Contains(m) && !_addonRect.Contains(m);
            if (!onBand && !(handle.width > 0f && handle.Contains(m))) return;

            _movingChat = true;
            _moveLastMouse = m;
            e.Use();
        }

        // Per-pixel deltas converted to canvas units and pushed through the SAME offset channel the F10
        // editor writes, so the move persists in layout.json and the docked strip, grip and frame all
        // follow automatically next frame.
        private static void PumpFrameMove()
        {
            if (!_movingChat) return;

            Event e = Event.current;
            if (e == null) return;

            if (e.type == EventType.MouseDrag && e.button == 0)
            {
                if (ChatWindowFix.TryGetChatHandles(out LayoutTarget target, out Vector2 unitsPerPixel))
                {
                    Vector2 d = e.mousePosition - _moveLastMouse;
                    _moveLastMouse = e.mousePosition;

                    // IMGUI y grows downward, canvas units grow upward.
                    LayoutEngine.Nudge(target, new Vector2(d.x * unitsPerPixel.x, -d.y * unitsPerPixel.y));
                }
                e.Use();
            }
            else if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
            {
                _movingChat = false;
                LayoutEngine.Commit();

                // The click that started this drag defocused the chat input (see the `adjusting` note in
                // Draw). Hand focus straight back so the window is still there for the next adjustment
                // instead of vanishing the moment the mouse is released.
                ChatWindowFix.RefocusInput();
                e.Use();
            }
        }

        // Mouse wheel anywhere over the control strip scales the chat window - multiplicative steps so up
        // then down always returns exactly to where you started. Committed per notch; notches are discrete
        // and each one is a deliberate act, unlike the continuous positions inside a drag.
        private static void HandleWheelScale()
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.ScrollWheel) return;
            if (!_addonRect.Contains(e.mousePosition)) return;
            if (!ChatWindowFix.TryGetChatHandles(out LayoutTarget target, out _)) return;

            float current = LayoutEngine.GetScale(target);
            LayoutEngine.SetScale(target, e.delta.y > 0f ? current / 1.05f : current * 1.05f);
            LayoutEngine.Commit();
            e.Use();
        }

        private static Rect Union(Rect a, Rect b)
        {
            float xMin = Mathf.Min(a.xMin, b.xMin);
            float yMin = Mathf.Min(a.yMin, b.yMin);
            float xMax = Mathf.Max(a.xMax, b.xMax);
            float yMax = Mathf.Max(a.yMax, b.yMax);
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        private static void DrawShoutToggle(Rect r)
        {
            bool active = Configuration.ConfigManager.alwaysShout.Value;
            GUIStyle style = active ? GiltFrameTheme.Primary : GiltFrameTheme.Button;
            if (ChatUi.FitButton(r, VosText.L(active ? "vos_chat_shout_on" : "vos_chat_shout_off"), VosText.L("vos_chat_shout_tip"), style))
            {
                Configuration.ConfigManager.alwaysShout.Value = !active;
            }
        }

        // Hide My Position When Shouting (HiddenShout): the player's own switch, drawn beside Shout. Greyed, not hidden, while the
        // server does not allow hidden shouts, so the bar does not move; the tip says why.
        private static void DrawHideToggle(Rect r)
        {
            bool allowed = HiddenShout.AllowedByServer;
            bool on = HiddenShout.Wanted && allowed;
            string tip = VosText.L(!allowed ? "vos_chat_hide_tip_refused" : on ? "vos_chat_hide_tip_on" : "vos_chat_hide_tip");
            GUI.enabled = allowed;
            if (ChatUi.FitButton(r, VosText.L(on ? "vos_chat_hide_on" : "vos_chat_hide_off"), tip, on ? GiltFrameTheme.Primary : GiltFrameTheme.Button))
            {
                Configuration.ConfigManager.hideShoutPosition.Value = !HiddenShout.Wanted;
            }
            GUI.enabled = true;
        }

        private static void DrawDropZone(Rect r)
        {
            if (r.height < GiltFrameTheme.S(30f)) return;   // a squashed chat box leaves no room - skip, don't overlap

            bool dragging = InventoryGui.instance != null && InventoryGui.instance.m_dragGo != null;
            bool hovering = dragging && r.Contains(GuiMousePosition());

            GiltFrameTheme.DrawInset(r);
            if (hovering)
            {
                GiltFrameTheme.DrawSelection(r);
            }

            // Note wraps its words (9L: a longer language takes more lines in the same box, never spills out of it).
            GUI.Label(r, VosText.L(dragging ? "vos_chat_share_release" : "vos_chat_share_drag"), GiltFrameTheme.Note);
        }

        // ---- the inventory share box -------------------------------------------------------------------

        // A share target that belongs to the INVENTORY rather than to chat, because the two are not
        // reliably on screen together: vanilla hides the chat box on a ten-second timer while you are in
        // the inventory, so the chat-docked strip could be anywhere or nowhere by the time you had an item
        // in hand. This one appears with the inventory, beside the panel you are dragging out of.
        //
        // Docked to whichever side of the character panel has room - on Valheim's stock layout that is the
        // wide gutter between the character column and the crafting column, which is empty screen. The
        // anchor comes from PanelFrame, so the box tracks the panels wherever the layout engine puts them
        // and lands OUTSIDE the gilt frame rather than on top of it.
        //
        // That docking is now only the DEFAULT. Drag the box by its title row and the player's position
        // takes over for good (see TryPlaceShareBox) - it was the last thing on screen that could not be
        // placed, which in a mod whose whole creed is "your screen, your arrangement" read as a bug.
        private static void DrawInventoryShareBox()
        {
            if (!InventoryGui.IsVisible())
            {
                _invShareKnown = false;
                _movingShare = false;   // the box left the screen mid-drag; there is nothing to hold on to
                return;
            }

            // 9L: the box is as wide as its title needs (it was already measured from it), in the player's language.
            string title = VosText.L("vos_chat_share_title");

            float inset = GiltFrameTheme.Band + 8f;
            float headerH = GiltFrameTheme.Header.CalcHeight(new GUIContent(title), 1000f);
            float zoneH = GiltFrameTheme.S(104f);

            float w = Mathf.Max(GiltFrameTheme.S(210f),
                inset * 2f + GiltFrameTheme.Header.CalcSize(new GUIContent(title)).x);
            float h = inset * 2f + headerH + GiltFrameTheme.S(6f) + zoneH;

            if (!TryPlaceShareBox(w, h, out Rect place))
            {
                _invShareKnown = false;
                _movingShare = false;
                return;
            }

            // Input before drawing, so a drag that starts on this frame moves the box on this frame.
            HandleShareBoxMove(ref place, inset + headerH);

            _invShareRect = place;
            _invShareKnown = true;

            GiltFrameTheme.DrawPanelFill(place);
            GiltFrameTheme.DrawFrame(place);

            float x = place.x + inset;
            float y = place.y + inset;
            float inner = place.width - inset * 2f;

            GiltFrameTheme.DrawShadowed(new Rect(x, y, inner, headerH), title, GiltFrameTheme.Header);
            DrawShareGrabDots(new Rect(x, y, inner, headerH));
            y += headerH + GiltFrameTheme.S(6f);

            _invDropZone = new Rect(x, y, inner, zoneH);
            DrawDropZone(_invDropZone);
        }

        // Where the box goes. Two regimes, and the player's beats ours: a negative stored fraction means
        // "never moved", and only then does the box dock itself. Once placed it is clamped on screen and
        // nothing else - no fits-or-flips, no frame avoidance. Parking it over the crafting column is a
        // choice the player is allowed to make.
        private static bool TryPlaceShareBox(float w, float h, out Rect place)
        {
            var cx = Configuration.ConfigManager.shareBoxX;
            var cy = Configuration.ConfigManager.shareBoxY;

            if (cx != null && cy != null && cx.Value >= 0f && cy.Value >= 0f)
            {
                // Fractions rather than pixels, so the box holds its place through a resolution change -
                // the same storage the HUD widgets use, and the same reason.
                place = ClampToScreen(new Rect(
                    Mathf.Clamp01(cx.Value) * Screen.width,
                    Mathf.Clamp01(cy.Value) * Screen.height,
                    w, h));
                return true;
            }

            if (!UI.PanelFrame.TryGetPlayerFrame(out Rect anchor))
            {
                place = default;
                return false;
            }

            float gap = GiltFrameTheme.Band + 12f;

            // Right of the character column first, then left, then simply clamped on screen - the same
            // fits-or-flips rule the chat strip uses, for the same reason: a layout that parks the panel
            // against a screen edge must not put the box off it.
            var right = new Rect(anchor.xMax + gap, anchor.y, w, h);
            var left = new Rect(anchor.x - gap - w, anchor.y, w, h);

            // No Hall of Arms panel on the inventory screen (the feature is off, AzuExtendedPlayerInventory
            // owns the slots, a dialog is up): the rule above, to the letter, as it has always been.
            if (!UI.PanelFrame.HallShown)
            {
                place = Fits(right) ? right : Fits(left) ? left : ClampToScreen(right);
                return true;
            }

            place = DockClearOfHall(anchor, right, left, w, h, gap);
            return true;
        }

        // ⚠️ THE BOX IS IMGUI AND DRAWS OVER EVERY CANVAS, SO WHERE IT DOCKS IT COVERS.
        //
        // The Hall of Arms panel hangs in the gutter beside the bag - the Compact one on the bag's edge,
        // the figure panel centred between bag and crafting - which is the very spot the right-hand dock
        // was chosen for being empty. In the 2026-12-06 client run (1280x720) the box sat on the Compact
        // panel with only the panel's bottom strip showing, and across the top of the figure panel.
        //
        // Two things keep it off now. PanelFrame takes the Compact panel into the player's frame, so the
        // anchor itself ends beyond the panel; and whatever of the Hall of Arms is NOT inside a frame (the
        // figure panel, a Compact panel with a chest open or moved off the bag, an open Compact page) comes
        // back as PanelFrame.HallBoxes and Fits refuses any spot that touches one.
        //
        // The order is the old one with two more steps on the end, so a layout the old rule already
        // served is served the same way: right of the player's frame, left of it, UNDER it (the free
        // screen below the bag on vanilla's layout), and only then the free spot nearest the right-hand
        // dock, wherever that is. If the screen has no free spot of this size at all, the same search is
        // run again caring only about the Hall of Arms - overlapping a framed panel is what the old
        // last resort did anyway - and after that there is nothing left but the old clamp.
        //
        // The player's own placement never comes through here: TryPlaceShareBox returns before it.
        private static Rect DockClearOfHall(Rect anchor, Rect right, Rect left, float w, float h, float gap)
        {
            if (Fits(right)) return right;
            if (Fits(left)) return left;

            var under = new Rect(anchor.x, anchor.yMax + gap, w, h);
            if (Fits(under)) return under;

            if (TryNearestFreeSpot(right, w, h, gap, true, out Rect spot)) return spot;
            if (TryNearestFreeSpot(right, w, h, gap, false, out spot)) return spot;

            return ClampToScreen(right);
        }

        private static readonly List<float> _dockXs = new List<float>();
        private static readonly List<float> _dockYs = new List<float>();

        // The free spot nearest `want`, out of the only places worth trying. A box that fits somewhere
        // can always be slid left and up until it meets an edge - of the screen, or of something it must
        // not cover - so the candidates are those edges and nothing in between: against each obstacle's
        // right, left, top and bottom at the docking gap, level with its own top-left corner, and against
        // the screen's four sides. A few dozen rects, each tested with the same Fits as the docks above;
        // no grid, nothing remembered between frames. It only runs at all when right, left and under have
        // all failed.
        private static bool TryNearestFreeSpot(Rect want, float w, float h, float gap, bool clearOfFrames, out Rect spot)
        {
            _dockXs.Clear();
            _dockYs.Clear();

            _dockXs.Add(want.x);
            _dockXs.Add(0f);
            _dockXs.Add(Screen.width - w);
            _dockYs.Add(want.y);
            _dockYs.Add(0f);
            _dockYs.Add(Screen.height - h);

            IReadOnlyList<Rect> frames = UI.PanelFrame.Frames;
            for (int i = 0; i < frames.Count; i++) AddDockEdges(frames[i], w, h, gap);

            IReadOnlyList<Rect> hall = UI.PanelFrame.HallBoxes;
            for (int i = 0; i < hall.Count; i++) AddDockEdges(hall[i], w, h, gap);

            spot = want;
            bool found = false;
            float best = float.MaxValue;

            for (int i = 0; i < _dockXs.Count; i++)
            {
                for (int j = 0; j < _dockYs.Count; j++)
                {
                    var r = new Rect(_dockXs[i], _dockYs[j], w, h);
                    float dx = r.x - want.x;
                    float dy = r.y - want.y;
                    float distance = dx * dx + dy * dy;

                    // Nearest first, and only then the costlier question of whether it is free.
                    if (distance >= best || !Fits(r, clearOfFrames)) continue;

                    best = distance;
                    spot = r;
                    found = true;
                }
            }

            return found;
        }

        private static void AddDockEdges(Rect o, float w, float h, float gap)
        {
            _dockXs.Add(o.x);
            _dockXs.Add(o.xMax + gap);
            _dockXs.Add(o.x - gap - w);
            _dockYs.Add(o.y);
            _dockYs.Add(o.yMax + gap);
            _dockYs.Add(o.y - gap - h);
        }

        // The share box as it was last drawn, for the autotest driver: its whole rect in IMGUI pixels
        // (TOP-left origin - flip y against Screen.height to compare with a uGUI rect), and whether the
        // docker put it there (false: the player dragged it, and the saved place in "8 - Window Positions"
        // rules, or a drag is running). Returns false when the box is not on screen. Written during
        // OnGUI, so read it a frame after whatever was changed.
        internal static bool TryGetShareBox(out Rect rect, out bool docked)
        {
            rect = _invShareRect;
            docked = !ShareBoxPlacedByPlayer && !_movingShare;
            return _invShareKnown;
        }

        // The button strip as it was last drawn, for the autotest driver: its rect in IMGUI pixels (top-left origin) and
        // whether the bar was wrapped to two rows (a long language on a narrow screen). False when the strip is not on
        // screen. Written during OnGUI, so read it a frame after whatever was changed.
        internal static bool TryGetStripRect(out Rect rect, out bool twoRows)
        {
            rect = _addonRect;
            twoRows = _stripTwoRows;
            return ChromeOnScreen;
        }

        private static bool ShareBoxPlacedByPlayer =>
            Configuration.ConfigManager.shareBoxX != null && Configuration.ConfigManager.shareBoxY != null
            && Configuration.ConfigManager.shareBoxX.Value >= 0f && Configuration.ConfigManager.shareBoxY.Value >= 0f;

        // The title row moves the box; the rest of it is a drop target and must stay one. A press while an
        // item is in hand is never a move either - that gesture already means "share this", and vanilla's
        // full-screen drop button is underneath us where an IMGUI e.Use() cannot reach it anyway.
        private static void HandleShareBoxMove(ref Rect place, float handleH)
        {
            Event e = Event.current;
            if (e == null) return;

            if (_movingShare)
            {
                place.x = _sharePos.x;
                place.y = _sharePos.y;
            }

            if (!_movingShare)
            {
                var handle = new Rect(place.x, place.y, place.width, handleH);

                if (e.type == EventType.MouseDown && e.button == 0 && Cursor.visible
                    && !CarryingItem() && handle.Contains(e.mousePosition))
                {
                    _movingShare = true;
                    _sharePos = new Vector2(place.x, place.y);
                    _shareGrabOffset = e.mousePosition - _sharePos;
                    e.Use();
                }

                return;
            }

            // A release OUTSIDE the box arrives as EventType.Ignore carrying rawType MouseUp - the same
            // trap the chat frame-drag hit. Missing it would leave the box glued to the cursor.
            if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
            {
                _movingShare = false;

                // One write, on release: ConfigEntry's setter saves the whole .cfg to disk, so a
                // per-frame write during a drag is a per-frame file write. Both entries go non-negative
                // together, which is what takes the box out of the docker's hands for good.
                if (Configuration.ConfigManager.shareBoxX != null && Configuration.ConfigManager.shareBoxY != null)
                {
                    Configuration.ConfigManager.shareBoxX.Value = Mathf.Clamp01(_sharePos.x / Mathf.Max(1f, Screen.width));
                    Configuration.ConfigManager.shareBoxY.Value = Mathf.Clamp01(_sharePos.y / Mathf.Max(1f, Screen.height));
                }

                e.Use();
                return;
            }

            if (e.type == EventType.MouseDrag)
            {
                _sharePos = e.mousePosition - _shareGrabOffset;
                _sharePos.x = Mathf.Clamp(_sharePos.x, 0f, Mathf.Max(0f, Screen.width - place.width));
                _sharePos.y = Mathf.Clamp(_sharePos.y, 0f, Mathf.Max(0f, Screen.height - place.height));
                place.x = _sharePos.x;
                place.y = _sharePos.y;
                e.Use();
            }
        }

        private static bool CarryingItem()
        {
            InventoryGui gui = InventoryGui.instance;
            return gui != null && gui.m_dragGo != null;
        }

        // A grab handle has to look like one. Three dots at the end of the title row, drawn only while the
        // cursor is free and empty-handed - the two conditions under which the row will actually take a
        // drag - so the box stays a clean readout the rest of the time.
        private static void DrawShareGrabDots(Rect titleRow)
        {
            if (!Cursor.visible || CarryingItem()) return;

            float d = Mathf.Max(2f, GiltFrameTheme.S(3f));
            float gap = d * 2f;
            float y = titleRow.y + titleRow.height * 0.5f - d * 0.5f;
            float x = titleRow.xMax - d;

            var c = new Color(GiltFrameTheme.Gold.r, GiltFrameTheme.Gold.g, GiltFrameTheme.Gold.b, 0.75f);
            for (int i = 0; i < 3; i++)
            {
                GiltFrameTheme.DrawFill(new Rect(x, y, d, d), c);
                x -= gap;
            }
        }

        // On screen, and clear of every other framed panel - a box that overlapped the crafting column
        // would cover the thing the player is trying to drag from.
        //
        // And clear of the Hall of Arms, wherever no frame already wraps it (see DockClearOfHall). Those
        // boxes are bare panel rects with no rail round them, and this box's own corners and crests sit
        // 10px outside the rect it is given, so they are kept a little further off than a frame is. The
        // list is empty whenever no Hall of Arms panel is on screen, which leaves the test what it was.
        private const float HallClearance = 12f;

        private static bool Fits(Rect r) => Fits(r, true);

        // clearOfFrames false is the last resort only: on screen and off the Hall of Arms, whatever else
        // it lands on.
        private static bool Fits(Rect r, bool clearOfFrames)
        {
            if (r.xMin < 0f || r.xMax > Screen.width || r.yMin < 0f || r.yMax > Screen.height) return false;

            if (clearOfFrames)
            {
                IReadOnlyList<Rect> frames = UI.PanelFrame.Frames;
                for (int i = 0; i < frames.Count; i++)
                {
                    if (r.Overlaps(frames[i])) return false;
                }
            }

            IReadOnlyList<Rect> hall = UI.PanelFrame.HallBoxes;
            for (int i = 0; i < hall.Count; i++)
            {
                Rect h = hall[i];
                var keepOff = new Rect(h.x - HallClearance, h.y - HallClearance,
                    h.width + HallClearance * 2f, h.height + HallClearance * 2f);
                if (r.Overlaps(keepOff)) return false;
            }

            return true;
        }

        // The drop zones, and what releasing over each one MEANS. Read from Update() as well as from OnGUI,
        // so both are the rects measured during the draw pass rather than recomputed here - IMGUI style
        // metrics are not reliably available outside OnGUI.
        //
        // There were two of these once before (the chat strip carried one until 0.6.2) and collapsing to a
        // single rect was the fix. This is not that mistake returning: those two were the SAME action in two
        // places, which is what made one of them redundant. These are different actions - share it with the
        // room, or put it on the table in front of one person - and the trade zone only exists at all while
        // a trade window is open.
        private enum DropAction { None, Share, Trade }

        private static DropAction ActionFor(Vector2 mouse)
        {
            // The trade window is tested FIRST and wins any overlap. It is transient, it was deliberately
            // opened, and it is the more specific intent - a share is always available, a trade is not.
            if (Trading.TradeWindow.DropZoneKnown && Trading.TradeWindow.DropZone.Contains(mouse))
            {
                return DropAction.Trade;
            }

            if (_invShareKnown && _invDropZone.Contains(mouse)) return DropAction.Share;

            return DropAction.None;
        }

        private static bool OverAnyDropZone(Vector2 mouse)
        {
            return ActionFor(mouse) != DropAction.None;
        }

        // ---- debug overlay ----------------------------------------------------------------------------

        // Answers "why is nothing happening", which the trace log cannot: the interesting cases are the
        // ones where no code path runs at all. Deliberately still drawn when the panel itself is hidden -
        // that is precisely when it is needed.
        private static void DrawDebugOverlay(bool chatFocused)
        {
            Configuration.ConfigManager.ApplyTheme();

            InventoryGui gui = InventoryGui.instance;
            bool dragging = gui != null && gui.m_dragGo != null && gui.m_dragItem != null;
            Vector2 mouse = GuiMousePosition();

            string text =
                $"session   : {SessionState.Describe()}\n" +
                $"gates     : chatFocus={chatFocused}  invOpen={InventoryGui.IsVisible()}  panel={PanelVisible()}\n" +
                $"cursor    : wantsCursor={UIFocus.WantsCursor}  textFocus={UIFocus.HasTextFocus}\n" +
                $"drag      : dragging={dragging}  wasDragging={_wasDragging}  held={(_lastDraggedItem?.m_shared?.m_name ?? "-")}\n" +
                $"mouse     : {mouse.x:F0},{mouse.y:F0}  overDropZone={OverAnyDropZone(mouse)}\n" +
                $"shareBox  : {_invDropZone.x:F0},{_invDropZone.y:F0} {_invDropZone.width:F0}x{_invDropZone.height:F0}  shown={_invShareKnown}  " +
                $"placed={(Configuration.ConfigManager.shareBoxX != null && Configuration.ConfigManager.shareBoxX.Value >= 0f ? "player" : "docked")}  moving={_movingShare}  panelFrames={UI.PanelFrame.Frames.Count}\n" +
                $"addon     : {_addonRect.x:F0},{_addonRect.y:F0} {_addonRect.width:F0}x{_addonRect.height:F0}  docked={_addonKnown}  chrome={ChromeBusy}\n" +
                $"shares    : {ItemShareCache.Count} cached   alwaysShout={Configuration.ConfigManager.alwaysShout.Value}";

            GUIStyle style = TooltipBodyStyle();
            float width = 460f;
            float height = style.CalcHeight(new GUIContent(text), width) + 16f;
            float y = _addonKnown ? _addonRect.yMax + 6f : 6f;

            Rect box = ClampToScreen(new Rect(_addonKnown ? _addonRect.x : 6f, y, width, height));
            GiltFrameTheme.DrawFill(box, new Color(0f, 0f, 0f, 0.78f));
            GiltFrameTheme.DrawOutline(box, GiltFrameTheme.Gold, 1f);
            GUI.Label(new Rect(box.x + 8f, box.y + 8f, box.width - 16f, box.height - 16f), text, style);
        }

        // ---- hover tooltip over vanilla's own chat log -----------------------------------------------------

        private static void DrawLinkTooltip()
        {
            TMP_Text output = Chat.instance != null ? Chat.instance.m_output : null;
            if (output == null) return;

            // The log is clipped to its box (ChatWindowFix.ApplyLogClip), but FindIntersectingLink
            // answers from TEXT GEOMETRY, not pixels - a link scrolled up into the clipped overflow
            // still hit-tests where it would have drawn. While the clip is on, only ask for the mouse
            // actually over the box; with it off the overflow is visible and hoverable, as it always was.
            if (Configuration.ConfigManager.chatLogClipped == null || Configuration.ConfigManager.chatLogClipped.Value)
            {
                if (!ChatWindowFix.TryGetChatGuiRect(out Rect logBox) || !logBox.Contains(GuiMousePosition())) return;
            }

            int linkIndex = TMP_TextUtilities.FindIntersectingLink(output, Input.mousePosition, null);
            if (linkIndex < 0) return;

            string linkId = output.textInfo.linkInfo[linkIndex].GetLinkID();

            if (GifShareProtocol.TryGetGifIdFromLinkId(linkId, out string gifId))
            {
                DrawGifLinkPopup(gifId);
                return;
            }

            if (!ItemShareProtocol.TryGetShareIdFromLinkId(linkId, out string shareId)) return;
            if (!ItemShareCache.TryGet(shareId, out ItemShareEntry entry) || entry.TooltipText == null) return;

            GUIStyle bodyStyle = TooltipBodyStyle();

            // 280 was too narrow for a real tooltip - stat lines wrapped mid-value. 30% wider by request.
            float width = GiltFrameTheme.S(364f);
            Rect frameProbe = new Rect(0f, 0f, width, 0f);
            float textWidth = GiltFrameTheme.Body(frameProbe).width;
            float iconSize = entry.Icon != null ? GiltFrameTheme.S(32f) : 0f;
            float iconGutter = entry.Icon != null ? GiltFrameTheme.S(40f) : 0f;

            // CalcHeight, not CalcSize: CalcSize measures the string as one unwrapped line, which for a
            // Valheim tooltip reports a single line height and a width of several thousand pixels.
            float textHeight = bodyStyle.CalcHeight(new GUIContent(entry.TooltipText), textWidth - iconGutter);

            // The title band. DrawWindow's own title is one clipped line, and item names are drawn in all
            // caps at title size - a two-word legendary already ran off the card. Measured wrapped instead,
            // and the whole window grows by however much the extra lines need.
            string title = (entry.DisplayName ?? entry.PrefabName ?? string.Empty).ToUpperInvariant();
            GUIStyle titleStyle = TooltipTitleStyle();

            // GiltFrameTheme's corner flourishes reach CornerTile - Overhang = 74px along each edge; the
            // title is inset past them exactly as DrawWindow insets its own (that constant is private).
            const float cornerInset = 74f;
            float titleWidth = width - 2f * cornerInset;
            float baseTitleH = GiltFrameTheme.TitleHeight - 20f;
            float titleH = Mathf.Max(baseTitleH, titleStyle.CalcHeight(new GUIContent(title), titleWidth));
            float extraTitle = titleH - baseTitleH;

            float chrome = GiltFrameTheme.Band + GiltFrameTheme.TitleHeight + GiltFrameTheme.Band + GiltFrameTheme.S(12f);
            float height = Mathf.Max(iconSize, textHeight) + chrome + extraTitle;

            Vector2 mouse = GuiMousePosition();
            Rect tip = ClampToScreen(new Rect(mouse.x + 16f, mouse.y + 16f, width, height));

            // DrawWindow's pieces laid out by hand, because its title band is fixed-height: fill, frame,
            // the wrapped title, and the rule pushed down by the extra title lines.
            GiltFrameTheme.DrawPanelFill(tip);
            GiltFrameTheme.DrawFrame(tip);
            GiltFrameTheme.DrawShadowed(new Rect(tip.x + cornerInset, tip.y + GiltFrameTheme.Band + 8f, titleWidth, titleH),
                title, titleStyle);
            GiltFrameTheme.DrawRule(new Rect(tip.x + GiltFrameTheme.Band + GiltFrameTheme.Pad,
                tip.y + GiltFrameTheme.Band + GiltFrameTheme.TitleHeight - 12f + extraTitle,
                width - 2f * (GiltFrameTheme.Band + GiltFrameTheme.Pad), 1f));

            Rect body = GiltFrameTheme.Body(tip);
            body.y += extraTitle;
            body.height -= extraTitle;
            if (entry.Icon != null)
            {
                DrawSprite(new Rect(body.x, body.y, iconSize, iconSize), entry.Icon);
                GUI.Label(new Rect(body.x + iconGutter, body.y, body.width - iconGutter, body.height),
                    entry.TooltipText, bodyStyle);
            }
            else
            {
                GUI.Label(body, entry.TooltipText, bodyStyle);
            }
        }

        private static GUIStyle _tooltipTitle;
        private static GUIStyle _tooltipTitleSource;

        // GiltFrameTheme.Title with wrapping on, rebuilt whenever the theme rebuilds its styles (same
        // cache-invalidation trick as TooltipBodyStyle below).
        private static GUIStyle TooltipTitleStyle()
        {
            if (_tooltipTitle != null && ReferenceEquals(_tooltipTitleSource, GiltFrameTheme.Title))
            {
                return _tooltipTitle;
            }

            _tooltipTitleSource = GiltFrameTheme.Title;
            _tooltipTitle = new GUIStyle(GiltFrameTheme.Title)
            {
                wordWrap = true,
                clipping = TextClipping.Overflow
            };
            return _tooltipTitle;
        }

        private static GUIStyle TooltipBodyStyle()
        {
            if (_tooltipBody != null && ReferenceEquals(_tooltipBodySource, GiltFrameTheme.Value))
            {
                return _tooltipBody;
            }

            _tooltipBodySource = GiltFrameTheme.Value;
            _tooltipBody = new GUIStyle(GiltFrameTheme.Value)
            {
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                clipping = TextClipping.Overflow,

                // Valheim tooltips carry <color>/<b> markup. IMGUI renders those fine, but only with
                // richText on - off, the tags print literally right next to the freshly localized text.
                richText = true
            };
            return _tooltipBody;
        }

        // Sprite.texture is the whole atlas PAGE, not this sprite's region of it - drawing it directly
        // renders every icon in the atlas squashed into the rect. Valheim's item icons are atlased, so the
        // sprite's own textureRect has to be converted to normalised UVs.
        private static void DrawSprite(Rect r, Sprite sprite)
        {
            Texture2D tex = sprite.texture;
            if (tex == null) return;

            Rect tr = sprite.textureRect;
            GUI.DrawTextureWithTexCoords(r, tex,
                new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height));
        }

        // ---- hover zoom over an emote in vanilla's own chat log --------------------------------------------
        //
        // EmoteRenderer.Scale explains why Emote Size stops at 4x: every emote shares a small atlas cell
        // (56px animated, 48px static), so stretching it further only softens it. This sidesteps that cap
        // entirely by re-decoding just the HOVERED emote's own file, at its own native resolution, one at a
        // time - which the atlas build cannot afford to do for every emote in the library at once, but a
        // single on-demand popup can. The drawing is MediaPopup's, shared with the GIF features.

        private static string _zoomName;
        private static GifAsset _zoomAsset;

        private static void DrawEmoteZoomTooltip()
        {
            if (Configuration.ConfigManager.chatZoomEmotes != null && !Configuration.ConfigManager.chatZoomEmotes.Value)
            {
                ClearZoom();
                return;
            }

            TMP_Text output = Chat.instance != null ? Chat.instance.m_output : null;
            if (output == null || output.textInfo == null)
            {
                ClearZoom();
                return;
            }

            // Same clip-aware gate DrawLinkTooltip uses: FindIntersectingCharacter answers from text
            // geometry, not pixels, so a hovered-looking emote scrolled into the clipped overflow would
            // otherwise still hit-test where it would have drawn.
            if (Configuration.ConfigManager.chatLogClipped == null || Configuration.ConfigManager.chatLogClipped.Value)
            {
                if (!ChatWindowFix.TryGetChatGuiRect(out Rect logBox) || !logBox.Contains(GuiMousePosition()))
                {
                    ClearZoom();
                    return;
                }
            }

            // A shared GIF's link starts with a little clapper emote of its own. The pointer being over that
            // emote is the pointer being over the link, and the link's popup is the one wanted - not the
            // clapper blown up on top of it.
            string name = OverGifLink(output) ? null : HoveredEmoteName(output);
            if (name == null)
            {
                ClearZoom();
                return;
            }

            if (name != _zoomName) LoadZoom(name);
            if (_zoomAsset == null) return;   // could not be decoded - nothing to show, and _zoomName stops it being retried every frame

            MediaPopup.DrawNearPointer(_zoomAsset, 320f);
        }

        private static bool OverGifLink(TMP_Text output)
        {
            int link = TMP_TextUtilities.FindIntersectingLink(output, Input.mousePosition, null);
            return link >= 0
                   && GifShareProtocol.TryGetGifIdFromLinkId(output.textInfo.linkInfo[link].GetLinkID(), out _);
        }

        // The emote name under the cursor, if the glyph there is one of ours rather than ordinary text.
        // Animated frames are named "name~1", "name~2"...; the base name is what EmoteRenderer indexes by.
        private static string HoveredEmoteName(TMP_Text output)
        {
            int index = TMP_TextUtilities.FindIntersectingCharacter(output, Input.mousePosition, null, true);
            if (index < 0 || index >= output.textInfo.characterCount) return null;

            TMP_CharacterInfo info = output.textInfo.characterInfo[index];
            if (!info.isVisible || info.elementType != TMP_TextElementType.Sprite) return null;

            // This TMP build keeps the glyph's sprite on textElement (there is no spriteAsset/spriteIndex
            // on TMP_CharacterInfo here); for a sprite it is the TMP_SpriteCharacter EmoteRenderer named.
            var sprite = info.textElement as TMP_SpriteCharacter;
            if (sprite == null || string.IsNullOrEmpty(sprite.name)) return null;

            string charName = sprite.name;
            int tilde = charName.IndexOf('~');
            return tilde < 0 ? charName : charName.Substring(0, tilde);
        }

        private static void LoadZoom(string name)
        {
            ClearZoom();
            _zoomName = name;

            if (!EmoteRenderer.TryGetSource(name, out EmoteSource source)) return;

            byte[] bytes = source.Load?.Invoke();
            if (bytes == null) return;

            var asset = new GifAsset { State = GifAssetState.Ready };

            if (source.Gif)
            {
                if (!GifDecoder.TryDecode(bytes, out int w, out int h, out List<GifDecoder.Frame> frames) || frames.Count == 0) return;

                asset.Frames = new Texture2D[frames.Count];
                asset.Delays = new float[frames.Count];
                asset.Width = w;
                asset.Height = h;

                for (int i = 0; i < frames.Count; i++)
                {
                    asset.Frames[i] = BuildZoomTexture(frames[i].Pixels, w, h, flip: true);
                    asset.Delays[i] = Mathf.Max(0.02f, frames[i].DelaySeconds);
                }
            }
            else
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false) { hideFlags = HideFlags.HideAndDontSave };
                if (!EmoteRenderer.LoadImage(tex, bytes))
                {
                    UnityEngine.Object.Destroy(tex);
                    return;
                }

                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.Apply(false, false);

                asset.Frames = new[] { tex };
                asset.Delays = new[] { 1f };
                asset.Width = tex.width;
                asset.Height = tex.height;
            }

            _zoomAsset = asset;
        }

        // GifDecoder's frames are top-down (row 0 = top); Texture2D.SetPixels32 wants bottom-up, the same
        // flip EmoteRenderer applies to its own atlas cells. LoadImage (the static, non-GIF path) already
        // hands back a normal bottom-up texture, so only this path needs it.
        private static Texture2D BuildZoomTexture(Color32[] pixels, int w, int h, bool flip)
        {
            if (flip)
            {
                pixels = (Color32[])pixels.Clone();
                EmoteRenderer.FlipRows(pixels, w, h);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void ClearZoom()
        {
            _zoomAsset?.Destroy();
            _zoomAsset = null;
            _zoomName = null;
        }

        // ---- a shared GIF, hovered in the log ---------------------------------------------------------------

        // The popup for a GIF link under the pointer. The link text only carries the id; the address is in the
        // cache entry the RPC made, and the picture is loaded from it on demand.
        private static void DrawGifLinkPopup(string gifId)
        {
            if (Configuration.ConfigManager.gifShowShared != null && !Configuration.ConfigManager.gifShowShared.Value) return;
            if (!GifShareCache.TryGet(gifId, out GifShareEntry entry)) return;

            MediaPopup.DrawNearPointer(GifMedia.Request(entry.Url, true), 320f);
        }

        // ---- helpers ---------------------------------------------------------------------------------------

        private static Vector2 GuiMousePosition()
        {
            // Input.mousePosition is bottom-left origin; IMGUI Rects are top-left origin.
            Vector3 p = Input.mousePosition;
            return new Vector2(p.x, Screen.height - p.y);
        }

        private static Rect ClampToScreen(Rect r)
        {
            r.x = Mathf.Clamp(r.x, 0f, Mathf.Max(0f, Screen.width - r.width));
            r.y = Mathf.Clamp(r.y, 0f, Mathf.Max(0f, Screen.height - r.height));
            return r;
        }
    }
}
