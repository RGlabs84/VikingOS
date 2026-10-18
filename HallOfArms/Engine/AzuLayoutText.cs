using System;
using System.Collections.Generic;

namespace BarrkUI.HallOfArms
{
    // Reads the slot record AzuExtendedPlayerInventory leaves in a player's own save (custom data "AzuEPI.SlotLayout"), so a character
    // coming from AzuEPI keeps its gear. Only the player's own data is read; nothing of AzuEPI's is used or called.
    //
    // The record is text: the first line is how many bag rows the inventory had, then one slot name per line, in cell order after the
    // bag (cell i is column i % width, row bagRows + i / width). Quick slots are written "quick:0", "quick:1", ... A record that is only
    // the number means AzuEPI's rows were off. Pure: no Unity or Valheim types, so the offline harness can compile it alone.
    internal sealed class AzuLayoutText
    {
        public int BagRows;
        public readonly List<string> Keys = new List<string>();

        public static bool TryParse(string text, out AzuLayoutText layout)
        {
            layout = null;
            if (string.IsNullOrEmpty(text)) return false;
            string[] lines = text.Split('\n');
            if (!int.TryParse(lines[0].Trim(), out int rows) || rows < 0 || rows > 64) return false;
            layout = new AzuLayoutText { BagRows = rows };
            for (int i = 1; i < lines.Length; i++) layout.Keys.Add(lines[i].Trim());
            return true;
        }

        public string KeyAt(int index) => index >= 0 && index < Keys.Count ? Keys[index] : null;

        // "quick:2" gives 2; anything else -1.
        public static int QuickIndex(string key)
        {
            if (key == null || !key.StartsWith("quick:", StringComparison.Ordinal)) return -1;
            return int.TryParse(key.Substring(6), out int n) && n >= 0 ? n : -1;
        }
    }
}
