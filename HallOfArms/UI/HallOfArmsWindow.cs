using System;
using UnityEngine;
using UnityEngine.UI;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // The Hall of Arms on its own (P), away from the inventory: the same panel, lifted onto a canvas of our own. Here the sockets show
    // their items themselves (the inventory grid is not drawn while the inventory is closed): click worn gear to take it off, click a
    // quick slot to use it, turn the figure, use the rune stones. Opening the inventory closes this and the panel goes back inside it.
    // Esc or P closes it.
    internal static class HallOfArmsWindow
    {
        public const string WindowId = "VikingOS.HallOfArms";

        private static bool _open;
        private static int _closedFrame = -1;
        private static Canvas _canvas;

        public static bool Open => _open;

        // Esc closed us this frame: the pause menu must not open on the same press (QuestWindows.MenuShowPatch asks this).
        public static bool SwallowsMenu => _open || Time.frameCount - _closedFrame <= 1;

        public static Transform CanvasTransform
        {
            get
            {
                if (_canvas == null) BuildCanvas();
                return _canvas.transform;
            }
        }

        // From Plugin.Update, before anything reads input this frame.
        public static void Tick()
        {
            try
            {
                Player p = Player.m_localPlayer;
                bool can = p != null && !p.IsDead() && ArmsEngine.CurrentPlayer == p && ArmsEngine.PlayerBox != null
                           && (Configuration.ConfigManager.hallOfArmsPanel?.Value ?? true);

                if (_open && (!can || InventoryGui.IsVisible() || Menu.IsVisible()))
                {
                    Close();
                }
                else if (_open && (ZInput.GetKeyDown(KeyCode.Escape) || Pressed()))
                {
                    Close();
                }
                else if (!_open && can && Pressed() && p.TakeInput() && !InventoryGui.IsVisible())
                {
                    _open = true;
                    if (_canvas != null) _canvas.scaleFactor = GuiScale();
                }

                UI(_open);
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms window failed (closed, non-fatal). " + ex);
                Close();
            }
        }

        private static bool Pressed() => Configuration.ConfigManager.hallOfArmsKey != null && Configuration.ConfigManager.hallOfArmsKey.Value.IsDown();

        private static void Close()
        {
            if (_open) _closedFrame = Time.frameCount;
            _open = false;
            UI(false);
        }

        private static void UI(bool on)
        {
            SharedUI.UIFocus.SetWantsCursor(WindowId, on);
            SharedUI.UIFocus.SetBlocksGameInput(WindowId, on);
        }

        private static void BuildCanvas()
        {
            var go = new GameObject("VikingOS hall window canvas", typeof(RectTransform));
            UnityEngine.Object.DontDestroyOnLoad(go);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30;
            _canvas.scaleFactor = GuiScale();
            go.AddComponent<GraphicRaycaster>();
        }

        // The same scale the game's own panels are drawn at.
        private static float GuiScale()
        {
            InventoryGui gui = InventoryGui.instance;
            Canvas c = gui != null ? gui.GetComponentInParent<Canvas>() : null;
            return c != null && c.scaleFactor > 0f ? c.rootCanvas.scaleFactor : 1f;
        }
    }
}
