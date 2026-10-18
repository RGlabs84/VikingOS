using System;
using System.Collections.Generic;
using System.Text;

namespace BarrkUI.HallOfArms
{
    // Which slot owns which cell of the Hall of Arms rows. Pure: no Unity or Valheim types, so the offline harness can compile this
    // file alone, the way it compiles Skin/PaperdollArea.cs.
    //
    // The rows sit after the player's bag (see ArmsEngine). A slot keeps its cell for good once it has one: the assignment is saved in
    // the player's own custom data, so an item sitting in a cell always means the same slot, even after a mod that owned a slot is
    // removed and comes back. A slot asks for a preferred cell (the built-in slots take the first row, the quick slots the last three
    // cells); a slot that has no preference, or whose preference is taken, gets the first free general cell.
    internal sealed class SlotCells
    {
        public const int Rows = 3;

        // The quick slots take the last cells, so the general range ends before them.
        public const int QuickCount = 3;

        public readonly int Width;
        public int Count => Width * Rows;
        public int FirstQuickCell => Count - QuickCount;

        private readonly Dictionary<string, int> _cellOf = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly string[] _keyAt;

        public SlotCells(int width)
        {
            if (width < 1) throw new ArgumentOutOfRangeException(nameof(width));
            Width = width;
            _keyAt = new string[width * Rows];
        }

        public bool TryGet(string key, out int cell) => _cellOf.TryGetValue(key, out cell);

        public string KeyAt(int cell) => cell >= 0 && cell < _keyAt.Length ? _keyAt[cell] : null;

        public IEnumerable<KeyValuePair<string, int>> All => _cellOf;

        // Returns the slot's cell: the one it already has, else its preferred cell if free, else the first free general cell (never a
        // quick cell, unless it asked for one). -1 when nothing is free.
        public int Assign(string key, int preferred)
        {
            if (string.IsNullOrEmpty(key)) return -1;
            if (_cellOf.TryGetValue(key, out int have)) return have;

            int cell = -1;
            if (preferred >= 0 && preferred < Count && _keyAt[preferred] == null) cell = preferred;
            for (int i = 0; cell < 0 && i < FirstQuickCell; i++)
            {
                if (_keyAt[i] == null) cell = i;
            }
            if (cell < 0) return -1;

            _cellOf[key] = cell;
            _keyAt[cell] = key;
            return cell;
        }

        // Frees a slot's cell. The caller has made sure the cell is empty; a cell with an item in it is never released.
        public bool Release(string key)
        {
            if (!_cellOf.TryGetValue(key, out int cell)) return false;
            _cellOf.Remove(key);
            _keyAt[cell] = null;
            return true;
        }

        // "helm=0;chest=1;q1=21". Keys are slot keys, which never contain ';' or '='.
        public string Format()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < _keyAt.Length; i++)
            {
                if (_keyAt[i] == null) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(_keyAt[i]).Append('=').Append(i);
            }
            return sb.ToString();
        }

        // Reads what Format wrote. Anything malformed, out of range or doubled is skipped, never thrown: a damaged entry costs at most
        // that one slot its old cell, and the slot is then assigned afresh.
        public static SlotCells Parse(string text, int width)
        {
            var cells = new SlotCells(width);
            if (string.IsNullOrEmpty(text)) return cells;

            foreach (string part in text.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string key = part.Substring(0, eq);
                if (!int.TryParse(part.Substring(eq + 1), out int cell)) continue;
                if (cell < 0 || cell >= cells.Count) continue;
                if (cells._keyAt[cell] != null || cells._cellOf.ContainsKey(key)) continue;
                cells._cellOf[key] = cell;
                cells._keyAt[cell] = key;
            }
            return cells;
        }
    }
}
