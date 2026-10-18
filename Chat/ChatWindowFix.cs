using System;
using BepInEx.Logging;
using HarmonyLib;
using SharedUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using BarrkUI.Layout;

namespace BarrkUI.ChatOverhaul
{
    // Makes the vanilla chat box behave like a window instead of a pile of hardcoded rectangles.
    //
    // WHAT IS WRONG WITH IT AS SHIPPED. The chat window's log text is stretch-anchored to the box -
    // resize the box and the text area follows, exactly as it should. But the INPUT LINE is anchored to a
    // single point with a hardcoded size(500, 35.5) (live dump: ChatInput a[(0,0)..(0,0)] p(0.5,0.5)
    // pos(-0.5,150.25) size(500,35.5)). Resize the box and the input just... stays, 500 units wide,
    // wherever its point ended up. That is why resizing the chat box through the layout engine produced a
    // box that changed and contents that half-followed: the engine was doing its job on a panel whose own
    // internals disagree about what the box means.
    //
    // THE FIX IS ANCHORS, NOT PER-FRAME CODE. Chat_box's internals are re-anchored ONCE, at Chat.Awake,
    // so the input stretches across the bottom of the box the way the text stretches across the middle.
    // From then on the ordinary Size channel resizes the whole window correctly with no further
    // involvement from us - the same reason the theming rule is "whole panels or nothing": fix the
    // structure once rather than fighting the symptoms every frame.
    //
    // The re-anchoring PRESERVES the current on-screen rect exactly (the maths in Reanchor), so on an
    // untouched install this changes nothing visible - the input is where it always was, until the first
    // time the box is resized and it finally comes along.
    [HarmonyPatch]
    internal static class ChatWindowFix
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.ChatWindow");

        [HarmonyPatch(typeof(Chat), "Awake")]
        [HarmonyPostfix]
        private static void Chat_Awake_Postfix(Chat __instance)
        {
            try
            {
                NormaliseRoot(__instance);
                ApplyLogClip(__instance);
                FixAnchors(__instance);
                ApplyTextSize(__instance);
            }
            catch (Exception ex)
            {
                Diagnostics.Health("Chat window", false,
                    $"the chat box could not be restructured - resizing it may misplace the input line. Reason: {ex.Message}");
                Log.LogError(ex.ToString());
            }
        }

        // THE PREFAB'S ROOT RECT IS NOT WHERE ITS CONTENT IS. Measured in the live dump: Chat_box/root is a
        // 500x400 rect, but every visual child hangs off it displaced by one constant - bkg is a full-stretch
        // Image with offsetMin == offsetMax == (-250.5, 133), and Text and ChatInput carry the same
        // displacement inside their own offsets. Everything the layout engine, the resize grip and the
        // docked frame measure is root's RECT, so all three tracked a box 250 units right and 133 below what
        // the player actually sees - "chat and trim don't line up".
        //
        // The fix moves root onto its content ONCE and shifts every child back by the same amount, so
        // nothing visible moves and root's rect becomes the truth. bkg is the measuring stick because it is
        // a pure translation: full-stretch with equal offsets, its offset IS the displacement. After this
        // runs, bkg's offsets are zero - which is also what makes a second call a natural no-op.
        //
        // Saved layouts carry over exactly: the engine stores a DELTA from a baseline captured after Awake,
        // and shifting the baseline by the same amount the content was displaced means baseline + offset
        // lands the visual box precisely where the player last put it.
        private static void NormaliseRoot(Chat chat)
        {
            if (chat == null || chat.m_output == null) return;
            if (!(chat.m_output.rectTransform.parent is RectTransform root)) return;

            RectTransform bkg = null;
            foreach (Transform child in root)
            {
                if (child.name == "bkg" && child is RectTransform rt) { bkg = rt; break; }
            }

            if (bkg == null
                || (bkg.anchorMin - Vector2.zero).sqrMagnitude > 0.001f
                || (bkg.anchorMax - Vector2.one).sqrMagnitude > 0.001f)
            {
                Diagnostics.Trace(() => "chat root not normalised: no full-stretch bkg child to measure the content displacement from.");
                return;
            }

            Vector2 shift = (bkg.offsetMin + bkg.offsetMax) * 0.5f;
            if (shift.sqrMagnitude < 0.25f) return;   // already aligned (or already normalised)

            root.anchoredPosition += shift;

            foreach (Transform child in root)
            {
                if (!(child is RectTransform rt)) continue;
                rt.offsetMin -= shift;
                rt.offsetMax -= shift;
            }

            Diagnostics.Health("Chat window", true,
                $"chat root rect normalised onto its content (was displaced {shift.x:F0},{shift.y:F0})");
        }

        // ⚠️ VANILLA LETS THE LOG OVERFLOW ITS OWN WINDOW, AND AT VANILLA SIZES NOBODY EVER NOTICED.
        // m_output is bottom-aligned with overflow=Overflow (live dump), and Terminal.UpdateChat
        // (decompile 37941) pours up to m_maxVisibleBufferLength (20) buffered lines into it as one
        // string - the box only ever holds the newest few, and the rest tower out of its top edge, over
        // the world, over the button bar and over the gold frame. At 18pt that excess is a faint vanilla
        // quirk fading into the sky; raise Chat Text Size or Emote Size and it is a wall of chat
        // covering half the screen (tester screenshot, 2026-08-26).
        //
        // Chat_box DOES carry a RectMask2D - screen-sized, on the canvas root, clipping nothing. The
        // working mask goes on root, whose rect NormaliseRoot has just made the truth about where the
        // box is; nested RectMask2Ds intersect, so the outer one stays harmless. Everything under root
        // (bkg, log, input) lives inside the box by construction, so the only pixels this removes are
        // the overflow. History is not lost: vanilla's own chat scroll still pages older lines into the
        // box, where they are now actually readable against bkg instead of floating over the world.
        private static void ApplyLogClip(Chat chat)
        {
            if (chat == null || chat.m_output == null) return;
            if (!(chat.m_output.rectTransform.parent is RectTransform root)) return;

            bool wanted = Configuration.ConfigManager.chatLogClipped == null
                          || Configuration.ConfigManager.chatLogClipped.Value;

            RectMask2D mask = root.GetComponent<RectMask2D>();
            if (mask == null)
            {
                if (!wanted) return;   // vanilla spill chosen; leave the prefab untouched
                mask = root.gameObject.AddComponent<RectMask2D>();
                Diagnostics.Health("Chat window", true,
                    "chat log clipped to its box - history no longer spills past the frame");
            }

            mask.enabled = wanted;
        }

        public static void OnLogClipChanged()
        {
            try
            {
                ApplyLogClip(Chat.instance);
            }
            catch (Exception ex)
            {
                Log.LogError($"applying the chat log clip failed (non-fatal). Reason: {ex}");
            }
        }

        private static void FixAnchors(Chat chat)
        {
            if (chat == null || chat.m_input == null) return;

            if (!(chat.m_input.transform is RectTransform input)) return;

            // Stretch across the bottom of the parent: both x-anchors span the full width, both y-anchors
            // sit on the bottom edge. Height stays whatever vanilla made it; width now belongs to the box.
            Reanchor(input, new Vector2(0f, 0f), new Vector2(1f, 0f));

            Diagnostics.Health("Chat window", true, "input line re-anchored - the chat box resizes as one window");
        }

        // Change a RectTransform's anchors while keeping its on-screen rect EXACTLY where it is.
        //
        // The rect's corners in the parent's space are anchorPoint + offset, where the anchor point is a
        // fraction of the parent's rect. Changing the fraction moves the anchor point; adding the same
        // amount back into the offset cancels the move. Pivot is untouched - it only affects how future
        // writes are interpreted, not where the rect is now.
        private static void Reanchor(RectTransform rt, Vector2 newMin, Vector2 newMax)
        {
            if (!(rt.parent is RectTransform parent)) return;

            Vector2 parentSize = parent.rect.size;

            var dMin = new Vector2((rt.anchorMin.x - newMin.x) * parentSize.x, (rt.anchorMin.y - newMin.y) * parentSize.y);
            var dMax = new Vector2((rt.anchorMax.x - newMax.x) * parentSize.x, (rt.anchorMax.y - newMax.y) * parentSize.y);

            Vector2 offsetMin = rt.offsetMin + dMin;
            Vector2 offsetMax = rt.offsetMax + dMax;

            rt.anchorMin = newMin;
            rt.anchorMax = newMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        // ---- text size ------------------------------------------------------------------------------

        // Vanilla's 18-point chat text is a 2013 opinion rendered on 2026 monitors. The knob is local -
        // how big YOUR chat reads is nobody's business but yours - and applies live via SettingChanged
        // (wired in ConfigManager), so it can be tuned with the game running.
        public static void ApplyTextSize(Chat chat)
        {
            if (chat == null) return;

            float size = Configuration.ConfigManager.chatTextSize != null
                ? Configuration.ConfigManager.chatTextSize.Value
                : 18f;

            if (chat.m_output != null)
            {
                chat.m_output.fontSize = size;
            }

            // The input line and its placeholder hint, which are their own TMP texts under ChatInput.
            if (chat.m_input != null)
            {
                foreach (TMP_Text text in chat.m_input.GetComponentsInChildren<TMP_Text>(true))
                {
                    text.fontSize = size;
                }

                SizeInputToFont(chat, size);
            }
        }

        // ⚠️ THE INPUT'S HEIGHT IS A PREFAB CONSTANT CHOSEN FOR 18-POINT TEXT, AND THE KNOB GOES TO 40.
        // The field is 35.5 units tall (live dump), and a TMP input field MASKS its text area - so a line
        // set to 28pt or more is clipped to nothing at all, which the tester reported as exactly that:
        // *"what your typing you cant see at all"*. Setting fontSize without sizing the box that holds it
        // was only ever half the job.
        //
        // FixAnchors has already bottom-stretched the field, so its height is offsetMax.y - offsetMin.y and
        // growing the TOP edge keeps it seated on the bottom of the box. The formula returns exactly the
        // vanilla 35.5 at the vanilla 18pt, so an untouched install still changes nothing - the promise
        // FixAnchors makes, kept here.
        //
        // The LOG is full-stretch over the whole box, input band included, so a grown input would sit
        // UNDER the newest messages - and 0.9.4's Emote Size makes log lines up to four text lines tall,
        // which is how the band gets buried. Its bottom edge is therefore held above the input. Only ever
        // raised, never lowered: at stock sizes the prefab's own margin already clears the stock input,
        // and writing a smaller value than vanilla's would move a box on an install we promised not to touch.
        private static void SizeInputToFont(Chat chat, float size)
        {
            if (!(chat.m_input.transform is RectTransform input)) return;

            float needed = Mathf.Max(35.5f, size * 1.35f + 9f);
            input.offsetMax = new Vector2(input.offsetMax.x, input.offsetMin.y + needed);

            if (chat.m_output == null) return;

            RectTransform log = chat.m_output.rectTransform;
            if (log.anchorMin.y > 0.001f) return;   // not bottom-anchored to the box; nothing safe to hold

            float clear = input.offsetMin.y + needed + 4f;
            if (log.offsetMin.y < clear)
            {
                log.offsetMin = new Vector2(log.offsetMin.x, clear);
            }
        }

        public static void OnTextSizeChanged()
        {
            try
            {
                ApplyTextSize(Chat.instance);
            }
            catch (Exception ex)
            {
                Log.LogError($"applying the chat text size failed (non-fatal). Reason: {ex}");
            }
        }

        // ---- the live resize grip -------------------------------------------------------------------
        //
        // A corner grip on the chat box itself, available WHILE TYPING - the one moment the cursor is
        // already free and the box is guaranteed on screen - so sizing the chat never requires edit mode.
        // It drives the same LayoutEngine channels as the editor's grips, so the result persists in
        // layout.json and resets with everything else.

        private static LayoutTarget _chatTarget;
        private static bool _resizing;
        private static Vector2 _startMouse;

        private const float GripSize = 18f;

        // For ChatOverhaulWindow's visibility gate: a grip drag must keep the window drawn and the cursor
        // held even though the click that started it defocused the chat input (Chat.Update drops focus on
        // any left mouse down, decompile 34306).
        public static bool Resizing => _resizing;

        // Hands keyboard focus back to the chat input after a move or resize - the adjustment click took
        // it (see above), and without this the window vanishes the moment the mouse is released.
        public static void RefocusInput()
        {
            Chat chat = Chat.instance;
            if (chat == null || chat.m_input == null) return;

            chat.m_hideTimer = 0f;
            chat.m_input.gameObject.SetActive(true);
            chat.m_input.ActivateInputField();
        }

        // Found by category+depth rather than by name: the id is "Chat_box/root" today, but the label and
        // category are ours and stable.
        private static LayoutTarget ChatTarget()
        {
            if (_chatTarget != null && LayoutEngine.TryGetScreenRect(_chatTarget, out _, out _)) return _chatTarget;

            foreach (LayoutTarget target in LayoutEngine.Targets)
            {
                if (target.Category == "Chat" && target.Depth == 0)
                {
                    _chatTarget = target;
                    return target;
                }
            }

            return null;
        }

        // The layout target and pixel conversion for the chat box, for ChatOverhaulWindow's frame-drag and
        // wheel-scale - the same target the grip and the engine use, so all of them stay coupled.
        public static bool TryGetChatHandles(out LayoutTarget target, out Vector2 unitsPerPixel)
        {
            unitsPerPixel = Vector2.one;
            target = ChatTarget();
            return target != null && LayoutEngine.TryGetScreenRect(target, out _, out unitsPerPixel);
        }

        // The chat box's live rect in IMGUI coordinates (top-left origin) - the anchor the docked add-on
        // strip and the resize grip both build from, so they can never disagree about where chat is.
        public static bool TryGetChatGuiRect(out Rect gui)
        {
            gui = default;

            LayoutTarget target = ChatTarget();
            if (target == null) return false;
            if (!LayoutEngine.TryGetScreenRect(target, out Rect box, out _)) return false;

            // Screen rect is bottom-left origin (world corners of an overlay canvas ARE screen pixels);
            // IMGUI wants top-left.
            gui = new Rect(box.x, Screen.height - box.y - box.height, box.width, box.height);
            return true;
        }

        // Called from ChatOverhaulWindow.Draw while the chat input is focused. IMGUI coordinates: y down.
        // The docked strip draws the shared frame; this only adds the corner grip.
        public static void DrawGrip()
        {
            LayoutTarget target = ChatTarget();
            if (target == null) return;
            if (!LayoutEngine.TryGetScreenRect(target, out Rect box, out Vector2 unitsPerPixel)) return;

            var gui = new Rect(box.x, Screen.height - box.y - box.height, box.width, box.height);

            var grip = new Rect(gui.xMax - GripSize - 2f, gui.yMax - GripSize - 2f, GripSize, GripSize);
            GiltFrameTheme.DrawInset(grip);

            Event e = Event.current;
            if (e == null) return;

            if (!_resizing && e.type == EventType.MouseDown && e.button == 0 && grip.Contains(e.mousePosition))
            {
                _resizing = true;
                _startMouse = e.mousePosition;
                e.Use();
            }
            else if (_resizing && e.type == EventType.MouseDrag && e.button == 0)
            {
                Vector2 dPixels = e.mousePosition - _startMouse;
                _startMouse = e.mousePosition;

                if (!LayoutEngine.TryGetRectInfo(target, out Vector2 pivot, out _)) return;

                // Dragging right widens; dragging DOWN (IMGUI +y) grows the box downward. In canvas units
                // (y up) that is +height with the TOP edge held still, which is what the compensation
                // does: growing dh moves the top edge by (1-pivot.y)*dh, so shift down by the same.
                float dw = dPixels.x * unitsPerPixel.x;
                float dh = dPixels.y * unitsPerPixel.y;

                var compensation = new Vector2(pivot.x * dw, -(1f - pivot.y) * dh);
                LayoutEngine.Resize(target, new Vector2(dw, dh), compensation);
                e.Use();
            }
            else if (_resizing && (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp))
            {
                _resizing = false;
                LayoutEngine.Commit();
                RefocusInput();
                e.Use();
            }
        }
    }
}
