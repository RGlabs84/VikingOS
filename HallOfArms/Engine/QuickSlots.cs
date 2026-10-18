using System;
using BepInEx.Configuration;
using UnityEngine;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // The three quick slots: whatever sits in the pouch cells is used by its key, the way the hotbar's 1-8 use the bag's top row.
    // Defaults are Alt+Z, Alt+X and Alt+C. Use goes through vanilla's Player.UseItem, so a mead is drunk, food eaten and a tool equipped
    // exactly as from the hotbar.
    internal static class QuickSlots
    {
        public static void Tick()
        {
            Player p = Player.m_localPlayer;
            if (p == null || ArmsEngine.CurrentPlayer != p || ArmsEngine.PlayerBox == null) return;

            ConfigEntry<KeyboardShortcut>[] keys = Configuration.ConfigManager.hallOfArmsQuickKeys;
            if (keys == null) return;

            for (int i = 0; i < keys.Length && i < SlotCells.QuickCount; i++)
            {
                if (keys[i] == null || !keys[i].Value.IsDown()) continue;

                // The game's own gate for the hotbar keys: no chat, console, menu, map or text box has the keyboard.
                if (!p.TakeInput()) return;
                Use(p, i);
                return;
            }
        }

        public static ItemDrop.ItemData ItemIn(int index)
        {
            Player p = ArmsEngine.CurrentPlayer;
            ArmsEngine.Box box = ArmsEngine.PlayerBox;
            if (p == null || box == null || !box.Cells.TryGet("quick" + (index + 1), out int cell)) return null;
            Vector2i pos = box.PosOf(cell);
            return p.GetInventory().GetItemAt(pos.x, pos.y);
        }

        private static void Use(Player p, int index)
        {
            try
            {
                ItemDrop.ItemData item = ItemIn(index);
                if (item == null) return;
                p.UseItem(p.GetInventory(), item, fromInventoryGui: false);
            }
            catch (Exception ex)
            {
                Log.LogError($"Hall of Arms: quick slot {index + 1} failed (non-fatal). " + ex);
            }
        }
    }
}
