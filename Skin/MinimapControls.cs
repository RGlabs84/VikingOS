using SharedUI;
using UnityEngine;

namespace BarrkUI.Skin
{
    // The small minimap's own controls: zoom in and out buttons on its right edge, the mouse wheel over it, and dragging it straight
    // with the mouse whenever the cursor is free, without the F10 menu (the move goes through the layout engine's offset, so F10 and
    // a drag are the same move). VikingOS's own feature, kept when the UO Art Skin was removed in 0.13.0 (the owner's verdict): it was
    // the generic half of Skin/MinimapSkin.cs, whose other half drew VALtimaOnline's radar art. It reads the minimap from
    // Minimap.instance each pass and patches nothing.
    internal static class MinimapControls
    {
        private static bool _dragging;
        private static Vector2 _dragStartMouse;
        private static Layout.LayoutTarget _smallTarget;
        private static readonly Vector3[] _corners = new Vector3[4];

        public static void ZoomIn()
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null) return;
            if (minimap.m_minZoom > 0.002f) minimap.m_minZoom = 0.002f;
            minimap.SmallZoom = Mathf.Max(0.002f, minimap.SmallZoom * 0.7f);
        }

        public static void ZoomOut()
        {
            Minimap minimap = Minimap.instance;
            if (minimap == null) return;
            minimap.SmallZoom = Mathf.Min(minimap.m_maxZoom, minimap.SmallZoom * 1.4f);
        }

        private static Layout.LayoutTarget GetSmallTarget()
        {
            if (_smallTarget != null) return _smallTarget;
            foreach (Layout.LayoutTarget t in Layout.LayoutEngine.Targets)
            {
                if (t.Id == "hudroot/MiniMap/small") return _smallTarget = t;
            }
            foreach (Layout.LayoutTarget t in Layout.LayoutEngine.Targets)
            {
                if (t.Id == "hudroot/MiniMap") return _smallTarget = t;
            }
            return null;
        }

        public static void ResetSession()
        {
            _dragging = false;
            _smallTarget = null;
        }

        // Made once (0.13.0, D3.6: GUI.Button with a string, two a frame, 131 bytes a call in the client rig's phase AL).
        private static readonly GUIContent PlusLabel = new GUIContent("+"), MinusLabel = new GUIContent("-");
        private static GUIStyle _plain, _plainSource;

        public static void OnGUI()
        {
            // Only once the player is in the world. The small minimap is already up while the world loads, before the gilt theme's styles
            // exist (Configuration.ConfigManager.ApplyTheme, first called by HudWidgets.Draw once PlayerReady); a GUI.Button with a null style
            // there threw on every frame of every world entry (run 20261213-130626: 281 NullReferenceExceptions in GUI.DoControl). The
            // old MinimapSkin only drew after its own late setup, which is why its copy never met this.
            if (!SessionState.PlayerReady)
            {
                _dragging = false;
                return;
            }
            Minimap minimap = Minimap.instance;
            RectTransform root = minimap != null && minimap.m_smallRoot != null ? minimap.m_smallRoot.GetComponent<RectTransform>() : null;
            if (minimap == null || minimap.m_mode != Minimap.MapMode.Small || root == null || !root.gameObject.activeInHierarchy)
            {
                _dragging = false;
                return;
            }

            root.GetWorldCorners(_corners);
            float minX = _corners[0].x, maxX = _corners[2].x;
            float minY = _corners[0].y, maxY = _corners[1].y;
            float gw = maxX - minX;
            float gh = maxY - minY;
            if (gw <= 10f || gh <= 10f) return;

            float gx = minX;
            float gy = Screen.height - maxY;
            var mapGuiRect = new Rect(gx, gy, gw, gh);

            // Zoom buttons: + (in) and - (out) on the right edge of the small minimap
            float bw = 22f;
            float bh = 22f;
            float bx = gx + gw - bw - 4f;
            float byIn = gy + gh * 0.5f - bw - 2f;
            float byOut = gy + gh * 0.5f + 4f;
            var btnInRect = new Rect(bx, byIn, bw, bh);
            var btnOutRect = new Rect(bx, byOut, bw, bh);

            Event e = Event.current;

            // Mouse wheel zoom when hovering over the small minimap
            if (e.type == EventType.ScrollWheel && mapGuiRect.Contains(e.mousePosition))
            {
                if (e.delta.y < 0f) ZoomIn();
                else if (e.delta.y > 0f) ZoomOut();
                e.Use();
            }

            // Draggable without F10 when the cursor is free
            if (Cursor.visible && !Layout.LayoutEditor.Active)
            {
                if (e.type == EventType.MouseDown && e.button == 0 && mapGuiRect.Contains(e.mousePosition)
                    && !btnInRect.Contains(e.mousePosition) && !btnOutRect.Contains(e.mousePosition))
                {
                    _dragging = true;
                    _dragStartMouse = e.mousePosition;
                    e.Use();
                }
                else if (_dragging && (e.type == EventType.MouseDrag || (e.isMouse && e.type == EventType.MouseMove)))
                {
                    Vector2 delta = e.mousePosition - _dragStartMouse;
                    if (delta.sqrMagnitude > 0f)
                    {
                        Layout.LayoutTarget target = GetSmallTarget();
                        if (target != null && Layout.LayoutEngine.TryGetScreenRect(target, out _, out Vector2 unitsPerPixel))
                        {
                            Layout.LayoutEngine.Nudge(target, new Vector2(delta.x * unitsPerPixel.x, -delta.y * unitsPerPixel.y));
                        }
                        _dragStartMouse = e.mousePosition;
                        e.Use();
                    }
                }
                else if (_dragging && e.type == EventType.MouseUp && e.button == 0)
                {
                    _dragging = false;
                    Layout.LayoutEngine.Commit();
                    e.Use();
                }
            }
            else if (_dragging && !Cursor.visible)
            {
                _dragging = false;
            }

            // The zoom buttons, in the gilt theme
            GUIStyle btnStyle = GiltFrameTheme.Button;
            if (btnStyle == null)
            {
                Configuration.ConfigManager.ApplyTheme();
                btnStyle = GiltFrameTheme.Button;
                if (btnStyle == null) return;
            }
            // A copy with rich text off: with it on, every button drawn allocated (0.13.0, D3.6; phase AL: 32.8 bytes a button).
            if (!ReferenceEquals(_plainSource, btnStyle)) { _plainSource = btnStyle; _plain = new GUIStyle(btnStyle) { richText = false }; }
            if (GUI.Button(btnInRect, PlusLabel, _plain)) ZoomIn();
            if (GUI.Button(btnOutRect, MinusLabel, _plain)) ZoomOut();
        }
    }
}
