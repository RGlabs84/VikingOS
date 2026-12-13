using SharedUI;
using UnityEngine;

namespace BarrkUI.ChatOverhaul
{
    // The big, animated picture that appears over the game: beside the pointer for a hover (an emote, a
    // shared GIF's link, a tile in the GIF search), or above the chat window for a GIF that has just been
    // shared. One drawer, so they all look and behave alike.
    //
    // Why a popup at all: the chat log draws an emote from a small shared texture cell, and an emote that
    // is a smudge at that size is exactly what "oversized so people can see it" is about. This draws the
    // picture itself, at its own resolution, scaled by the GPU rather than resampled on the CPU.
    //
    // IMGUI, called from the chat window's OnGUI pass, so it sits above the game and the chat chrome the
    // same way the item tooltip does. It never takes input: nothing here is clickable, and a popup that
    // swallowed a click would be a popup that got in the way of the thing it was describing.
    internal static class MediaPopup
    {
        private const float Pad = 6f;

        // Beside the pointer, down and to the right like every tooltip, pulled back on screen.
        public static Rect DrawNearPointer(GifAsset asset, float maxSide)
        {
            if (asset == null) return default;

            Vector3 p = Input.mousePosition;
            return Draw(asset, new Vector2(p.x + 16f, Screen.height - p.y + 16f), maxSide, null);
        }

        // Above `anchor` (the chat window's frame) when there is room, below it when there is not.
        public static Rect DrawAbove(GifAsset asset, Rect anchor, float maxSide)
        {
            if (asset == null) return default;

            return Draw(asset, new Vector2(anchor.x, anchor.y), maxSide, anchor);
        }

        private static Rect Draw(GifAsset asset, Vector2 origin, float maxSide, Rect? above)
        {
            asset.LastUsed = Time.unscaledTime;

            float w;
            float h;
            string message = null;

            if (asset.State == GifAssetState.Ready && asset.Current != null)
            {
                asset.Advance();

                // Small pictures are enlarged (the point of the popup), large ones reduced so a popup never
                // dwarfs the chat window it is describing. The upscale is capped: past six times a 90-pixel
                // picture is a mosaic.
                float side = GiltFrameTheme.S(maxSide);
                float longest = Mathf.Max(1f, Mathf.Max(asset.Width, asset.Height));
                float scale = Mathf.Clamp(side / longest, 0.25f, 6f);

                w = asset.Width * scale;
                h = asset.Height * scale;
            }
            else
            {
                message = VosText.L(asset.State == GifAssetState.Failed ? "vos_chat_media_unavailable" : "vos_chat_media_loading");

                // 9L: the box is as wide as its words need (a longer language), never narrower than it was.
                w = Mathf.Max(GiltFrameTheme.S(150f), GiltFrameTheme.Note.CalcSize(new GUIContent(message)).x + 12f);
                h = GiltFrameTheme.S(34f);
            }

            float creditH = message == null && asset.Credit != null ? GiltFrameTheme.S(16f) : 0f;
            float outerW = w + Pad * 2f;
            float outerH = h + Pad * 2f + creditH;

            Rect outer;
            if (above.HasValue)
            {
                Rect a = above.Value;
                float y = a.y - outerH - 8f;
                if (y < 0f) y = a.yMax + 8f;

                outer = new Rect(Mathf.Clamp(origin.x, 0f, Mathf.Max(0f, Screen.width - outerW)),
                    Mathf.Clamp(y, 0f, Mathf.Max(0f, Screen.height - outerH)), outerW, outerH);
            }
            else
            {
                outer = new Rect(Mathf.Clamp(origin.x, 0f, Mathf.Max(0f, Screen.width - outerW)),
                    Mathf.Clamp(origin.y, 0f, Mathf.Max(0f, Screen.height - outerH)), outerW, outerH);
            }

            GiltFrameTheme.DrawFill(outer, new Color(0f, 0f, 0f, 0.82f));
            GiltFrameTheme.DrawOutline(outer, GiltFrameTheme.Gold, 1f);

            if (message != null)
            {
                GiltFrameTheme.DrawShadowed(new Rect(outer.x + Pad, outer.y + Pad, w, h), message, GiltFrameTheme.Note);
                return outer;
            }

            GUI.DrawTexture(new Rect(outer.x + Pad, outer.y + Pad, w, h), asset.Current, ScaleMode.StretchToFill, true);

            if (creditH > 0f)
            {
                ChatUi.FitShadowed(new Rect(outer.x + Pad, outer.yMax - creditH - 2f, w, creditH), VosText.L("vos_chat_media_via", asset.Credit), GiltFrameTheme.Note);
            }

            return outer;
        }
    }

    // The small things the chat's hand-drawn panels (the pickers, the button strip, the hover cards) all need, kept in one
    // place so each does it the same way: a tooltip at the cursor, a close button, an Esc hint, and text that shrinks to fit
    // its box. They are here, with the other hover-card drawing, rather than copied into every picker: menus schema v2 (rule 7,
    // tooltips) and 9L (rule 8, room for longer languages) asked the same of all of them.
    internal static class ChatUi
    {
        private static GUIStyle _tip;
        private static GUIStyle _tipSource;
        private static Texture2D _tipBackground;

        /// <summary>Rule 7 for a panel that is not a GUI.Window (a picker, the button strip): the tooltip of the control under the
        /// pointer, drawn at the cursor, wrapped, kept inside <paramref name="clampTo"/> and flipped above the cursor when there is no
        /// room below. Call it LAST in the panel's draw: GUI.tooltip is only filled in once the hovered control has drawn. Nothing is
        /// drawn unless the pointer is inside <paramref name="hoverRegion"/>, so a tip left over from another panel can never show
        /// here. (The same dozen lines as VosWindow.DrawFloatingTooltip, which belongs to a window and cannot be shared.)</summary>
        public static void DrawTip(Rect hoverRegion, Rect clampTo)
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.Repaint) return;

            string tip = GUI.tooltip;
            if (string.IsNullOrEmpty(tip)) return;

            Vector2 mouse = e.mousePosition;
            if (!hoverRegion.Contains(mouse)) return;
            LastTipDrawn = tip;
            LastTipFrame = Time.frameCount;

            GUIStyle style = TipStyle();
            var content = new GUIContent(tip);
            float width = Mathf.Min(GiltFrameTheme.S(300f), Mathf.Max(80f, clampTo.width - 24f));
            float height = style.CalcHeight(content, width);

            var box = new Rect(mouse.x + 16f, mouse.y + 24f, width, height);
            if (box.xMax > clampTo.xMax - 8f) box.x = Mathf.Max(clampTo.x + 8f, clampTo.xMax - 8f - width);
            if (box.yMax > clampTo.yMax - 8f) box.y = mouse.y - height - 10f;
            box.y = Mathf.Max(clampTo.y + 4f, box.y);

            GUI.Label(box, content, style);
        }

        public static void DrawTip(Rect panel) => DrawTip(panel, panel);

        /// <summary>Rule 7 (amended 2026-12-13): the first line of a panel's draw. GUI.tooltip is one global string, so a panel clears
        /// it before its own controls run, and draws only a tip one of them set. Called by the chat strip (DrawDocked), the emoji
        /// picker and the GIF picker; NOT by the player picker, which is drawn between the strip's buttons and the strip's own tip and
        /// would wipe a strip tip before it was drawn.</summary>
        public static void BeginTip() => GUI.tooltip = string.Empty;

        // The last tip a chat panel drew, and the frame (Repaint only), for the client rig.
        internal static string LastTipDrawn;
        internal static int LastTipFrame = -1;

        private static GUIStyle TipStyle()
        {
            if (_tip != null && ReferenceEquals(_tipSource, GiltFrameTheme.Note)) return _tip;

            if (_tipBackground == null)
            {
                _tipBackground = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                _tipBackground.SetPixel(0, 0, new Color(0.10f, 0.08f, 0.05f, 0.97f));
                _tipBackground.Apply();
            }

            _tipSource = GiltFrameTheme.Note;
            _tip = new GUIStyle(GiltFrameTheme.Note) { wordWrap = true, padding = new RectOffset(9, 9, 7, 7) };
            _tip.normal.background = _tipBackground;
            _tip.normal.textColor = new Color(0.92f, 0.87f, 0.74f, 1f);
            return _tip;
        }

        /// <summary>A button whose words always fit it: when the label is wider than the button (a longer language, a narrow screen)
        /// the text is drawn a little smaller instead of being cut off. The shared style is put back before this returns.</summary>
        public static bool FitButton(Rect r, string text, string tip, GUIStyle style)
        {
            var content = new GUIContent(text, tip);
            int size = style.fontSize;
            float need = style.CalcSize(content).x;
            if (need > r.width && r.width > 0f && size > 8) style.fontSize = Mathf.Max(8, Mathf.FloorToInt(size * r.width / need));

            try { return GUI.Button(r, content, style); }
            finally { style.fontSize = size; }
        }

        /// <summary>GiltFrameTheme.DrawShadowed on ONE line that fits <paramref name="r"/>: a label in a fixed box that is too wide
        /// for it is drawn smaller (never below 8 pt) instead of being clipped. The shared style is put back afterwards.</summary>
        public static void FitShadowed(Rect r, string text, GUIStyle style)
        {
            if (style == null || string.IsNullOrEmpty(text)) return;

            int size = style.fontSize;
            bool wrap = style.wordWrap;
            float need = style.CalcSize(new GUIContent(text)).x;
            if (need > r.width && r.width > 0f && size > 8) style.fontSize = Mathf.Max(8, Mathf.FloorToInt(size * r.width / need));
            style.wordWrap = false;

            try { GiltFrameTheme.DrawShadowed(r, text, style); }
            finally { style.fontSize = size; style.wordWrap = wrap; }
        }

        /// <summary>A word-wrapped paragraph in a fixed box: shrunk (never below 9 pt) until it fits the box's height.</summary>
        public static void FitBlock(Rect r, string text, GUIStyle wrapped)
        {
            var content = new GUIContent(text);
            int size = wrapped.fontSize;

            try
            {
                for (int s = size; s > 9 && wrapped.CalcHeight(content, r.width) > r.height; s--) wrapped.fontSize = s - 1;
                GUI.Label(r, content, wrapped);
            }
            finally { wrapped.fontSize = size; }
        }

        /// <summary>The picker's close button: the same small × in all three, with its tooltip.</summary>
        public static bool CloseButton(Rect r) =>
            GUI.Button(r, new GUIContent("×", VosText.L("vos_chat_picker_close_tip")), GiltFrameTheme.Button);

        /// <summary>The one-line hint under a picker (menus schema v2 rule 6; Esc itself is the registry's).</summary>
        public static void PickerFooter(Rect footerLine) =>
            GUI.Label(footerLine, VosText.L("vos_chat_picker_footer"), GiltFrameTheme.Footer);
    }
}
