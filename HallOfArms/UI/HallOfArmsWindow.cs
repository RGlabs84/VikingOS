using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // The Hall of Arms on its own (P), away from the inventory: the same panel, lifted onto a canvas of our own. Here the sockets show
    // their items themselves (the inventory grid is not drawn while the inventory is closed): click worn gear to take it off, click a
    // quick slot to use it, turn the figure, use the rune stones. Opening the inventory closes this and the panel goes back inside it.
    // P, Esc, or the Close button the panel shows while it stands here, closes it.
    //
    // Menus schema v2 (libs-Tools/IMPLEMENTATIONS/MENUS-SCHEMA-V2.md): the rules for a window that is a uGUI panel, not an IMGUI one.
    // Rules 1, 2 and 7 (the GUI.Window, the drag, the floating tooltip) are the layout engine's and the game's own tooltips here; the
    // rest is the registry's (UI/VosWindows.cs): it claims the cursor and blocks the game's input while this is open (8), closes it on
    // Esc and keeps the pause menu from opening on that press (8b), closes it when the pause menu, the map or the inventory comes up
    // (9; it is not registered withInventory: opening the inventory closes this and the panel goes back inside, as it always did),
    // and closes it when another VikingOS window opens (10). What is left here is the P key and the cases that are this window's own:
    // the player gone or dead or in a cutscene (12).
    internal static class HallOfArmsWindow
    {
        public const string WindowId = "VikingOS.HallOfArms";

        private static bool _open;
        private static Canvas _canvas;

        static HallOfArmsWindow()
        {
            // modal: it takes the cursor and the player's input while it is open, like any window.
            UI.VosWindows.Register(WindowId, () => _open, Close, modal: true);
        }

        public static bool Open => _open;

        // Kept for a pause-menu gate that lives in another file (QuestWindows.MenuShowPatch asks this): the registry now answers it,
        // for every VikingOS window at once (Esc closed one this frame, or one is open).
        public static bool SwallowsMenu => UI.VosWindows.SwallowsMenu;

        public static Transform CanvasTransform
        {
            get
            {
                if (_canvas == null) BuildCanvas();
                return _canvas.transform;
            }
        }

        // From Plugin.Update, after VosWindows.Tick (which has already done Esc, the vanilla menus and the cursor claims this frame).
        public static void Tick()
        {
            try
            {
                Player p = Player.m_localPlayer;
                // Rule 12: no player, a dead one, one in a cutscene (sleeping, the intro, a cinematic), or the panel switched off.
                bool can = p != null && !p.IsDead() && !p.InCutscene() && ArmsEngine.CurrentPlayer == p && ArmsEngine.PlayerBox != null
                           && (Configuration.ConfigManager.hallOfArmsPanel?.Value ?? true);

                if (_open && !can)
                {
                    Close();
                }
                else if (_open && Pressed())
                {
                    Close();
                }
                else if (!_open && can && Pressed() && p.TakeInput() && !InventoryGui.IsVisible())
                {
                    _open = true;
                    UI.VosWindows.Opening(WindowId);   // rule 10: the mod's other windows close
                    if (_canvas != null) _canvas.scaleFactor = GuiScale();
                }
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms window failed (closed, non-fatal). " + ex);
                Close();
            }
        }

        private static bool Pressed() => Configuration.ConfigManager.hallOfArmsKey != null && Configuration.ConfigManager.hallOfArmsKey.Value.IsDown();

        // The key that opens and closes it, as the footer and the messages name it ("P" unless the player rebound it).
        internal static string KeyName()
        {
            ConfigEntry<KeyboardShortcut> entry = Configuration.ConfigManager.hallOfArmsKey;
            if (entry == null) return "P";
            KeyboardShortcut k = entry.Value;
            string name = k.MainKey == KeyCode.None ? "P" : k.MainKey.ToString();
            foreach (KeyCode m in k.Modifiers)
            {
                if (m == KeyCode.LeftAlt || m == KeyCode.RightAlt) name = "Alt " + name;
                else if (m == KeyCode.LeftControl || m == KeyCode.RightControl) name = "Ctrl " + name;
                else if (m == KeyCode.LeftShift || m == KeyCode.RightShift) name = "Shift " + name;
            }
            return name;
        }

        // The registry's Close, the Close button's and the P key's: safe when already closed. The registry releases the cursor and the
        // input claims itself on its next pass.
        internal static void Close()
        {
            _open = false;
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
