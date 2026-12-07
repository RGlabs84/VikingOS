using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Bootstrap;
using UnityEngine;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    internal enum ArmsEngineMode
    {
        Auto,   // on, unless AzuExtendedPlayerInventory is installed (then VikingOS only skins its panel)
        Off     // off; anything in the Hall of Arms rows is moved into the bag
    }

    // The Hall of Arms engine: three rows after the player's bag that hold the equipment slots, and the rules that keep them honest.
    //
    // THE RULES (the same law as the trade escrow: one item, one cell, at every instant):
    //   1. An item in a gear cell is equipped. One that arrives there is equipped; one that is taken off there goes to the bag; one that
    //      does not belong there goes to the bag.
    //   2. An equipped item that has a slot lives in that slot's cell. Equipping from the bag (right-click, a mod, a load) moves it in,
    //      and whatever was there swaps to where it came from.
    //   3. Picking up, buying, taking from a chest: nothing ever lands in the rows unless it belongs in the cell it was aimed at.
    //   4. Nothing is ever dropped or destroyed by Hall of Arms. If the bag is full, an item that should leave a cell stays put and the
    //      log says so.
    // Moves within the inventory change the item's own m_gridPos, so the object (and every reference to it: the equipped-item fields,
    // other mods' records) stays the same. Vanilla's own moves clone; ours never do.
    //
    // With AzuExtendedPlayerInventory installed this stays off entirely: two mods adding rows to one inventory would collide, and the user's
    // rule is to step out of its way (memory: no-azuepi-borrowing).
    internal static class ArmsEngine
    {
        private const string AzuEpiGuid = "Azumatt.AzuExtendedPlayerInventory";

        // The slot-to-cell assignment, in the player's own custom data, so it travels with the character (and with ServerCharacters).
        internal const string LayoutKey = "VikingOS.SlotLayout";

        private static bool? _azuEpi;

        public static bool AzuEpiInstalled
        {
            get
            {
                if (_azuEpi == null) _azuEpi = Chainloader.PluginInfos.ContainsKey(AzuEpiGuid);
                return _azuEpi.Value;
            }
        }

        public static bool Wanted =>
            RunMode.HasUI
            && Configuration.ConfigManager.hallOfArmsEngine != null
            && Configuration.ConfigManager.hallOfArmsEngine.Value == ArmsEngineMode.Auto
            && !AzuEpiInstalled;

        // What one governed inventory looks like: its bag height and its cell assignment. The player's, and any the self-test makes.
        internal sealed class Box
        {
            public int BagRows;
            public SlotCells Cells;
            public int Width => Cells.Width;

            public int CellAt(Vector2i pos)
            {
                if (pos.x < 0 || pos.x >= Width || pos.y < BagRows || pos.y >= BagRows + SlotCells.Rows) return -1;
                return (pos.y - BagRows) * Width + pos.x;
            }

            public Vector2i PosOf(int cell) => new Vector2i(cell % Width, BagRows + cell / Width);

            public SlotDef SlotAt(int cell) => SlotRegistry.Get(Cells.KeyAt(cell));

            public bool InRows(Vector2i pos) => pos.y >= BagRows;
        }

        private static Player _player;
        private static Box _box;
        private static int _seenRevision = -1;
        private static bool _dirty;
        private static float _nextSweep;
        private static float _nextStuckWarning;

        // The self-test's throwaway inventories, governed exactly like the player's. Weak, so a forgotten one is collected.
        private static readonly ConditionalWeakTable<Inventory, Box> _tests = new ConditionalWeakTable<Inventory, Box>();

        public static Player CurrentPlayer => _player;
        public static Box PlayerBox => _player != null ? _box : null;

        // True when Hall of Arms owns this inventory's rows right now.
        public static bool Governs(Inventory inv, out Box box)
        {
            box = null;
            if (inv == null) return false;
            if (_player != null && _box != null && ReferenceEquals(_player.GetInventory(), inv))
            {
                box = _box;
                return true;
            }
            return _tests.TryGetValue(inv, out box);
        }

        public static void MarkDirty() => _dirty = true;

        // A setting changed which slots exist (the arrow slot count). Only a note, safe from any thread: the next Tick runs the keeper
        // (which moves what sits in a slot that went away to the bag) and tells the listeners.
        private static volatile bool _slotsChanged;

        public static void SlotsChanged() => _slotsChanged = true;

        internal static void RegisterTest(Inventory inv, Box box) { _tests.Remove(inv); _tests.Add(inv, box); }
        internal static void ForgetTest(Inventory inv) => _tests.Remove(inv);

        // ---- applying the rows ----------------------------------------------------------------------------------------------------

        public static int ReadBagRows(Player p)
        {
            int rows = 4;
            if (p != null && p.TryGetUniqueKeyValue("invrows", out string value) && int.TryParse(value, out int parsed)) rows = parsed;
            return Mathf.Clamp(rows, 0, 9);
        }

        // Gives this player's inventory the Hall of Arms rows. Called at load (before vanilla equips the saved gear), when the bag is
        // sized at spawn, and from Tick if both were missed. Safe to call again.
        public static void Apply(Player p)
        {
            if (p == null || !Wanted) return;
            Inventory inv = p.GetInventory();
            if (inv == null) return;

            // The mod adapters bind here, the first time: every plugin is loaded by the time a player exists. The Wishbone and Demister
            // slots and the arrow slots register on first touch too.
            ModAdapters.BindOnce();
            ExtraUtility.EnsureRegistered();
            ArrowSlots.EnsureRegistered();

            bool fresh = _player != p;
            bool firstTime = false;
            if (fresh)
            {
                ExtraUtility.Forget();
                firstTime = !p.m_customData.ContainsKey(LayoutKey);
                p.m_customData.TryGetValue(LayoutKey, out string saved);
                _box = new Box { BagRows = ReadBagRows(p), Cells = SlotCells.Parse(saved, inv.GetWidth()) };
                _player = p;
                _seenRevision = -1;
                _dirty = true;
            }

            EnsureAssignments();
            inv.SetHeight(_box.BagRows + SlotCells.Rows);

            // A character coming from AzuExtendedPlayerInventory: its gear is in AzuEPI's rows. Moved once, the first time we see it.
            if (firstTime && p.m_customData.TryGetValue(AzuMigration.AzuKey, out string azuText) && !p.m_customData.ContainsKey(AzuMigration.DoneKey))
            {
                int placed = AzuMigration.Migrate(inv, _box, azuText, line => Log.LogInfo("Hall of Arms, from AzuEPI: " + line));
                p.m_customData[AzuMigration.DoneKey] = DateTime.UtcNow.ToString("o");
                Log.LogInfo($"Hall of Arms: moved {placed} item(s) from AzuEPI's rows into Hall of Arms.");
            }

            if (fresh)
            {
                Log.LogInfo($"Hall of Arms: {SlotCells.Rows} rows of slots after a bag of {_box.BagRows} rows ({CountAssigned()} slot(s) placed).");
                RaiseChanged();
            }
        }

        // Something about the slots changed: what exists, or what is in them. VikingSlots.Changed and the panel listen.
        internal static event Action Changed;

        internal static void RaiseChanged()
        {
            Action handlers = Changed;
            if (handlers == null) return;
            foreach (Action handler in handlers.GetInvocationList())
            {
                try { handler(); }
                catch (Exception ex) { Log.LogWarning("Hall of Arms: a Changed listener threw (ignored): " + ex.Message); }
            }
        }

        // Gives every registered slot a cell, and saves the assignment when it changed.
        private static void EnsureAssignments()
        {
            if (_box == null || _seenRevision == SlotRegistry.Revision) return;
            _seenRevision = SlotRegistry.Revision;

            string before = _box.Cells.Format();
            // Saved cells win inside Assign; slots that name a cell go first, the ones with no preference after them (AssignAll).
            SlotRegistry.AssignAll(_box.Cells, SlotRegistry.All, def =>
                Log.LogWarning($"Hall of Arms: no free cell for the slot '{def.Key}' ({def.Owner ?? "VikingOS"}); it has no socket this session."));
            SaveLayout(before);
        }

        private static void SaveLayout(string before = null)
        {
            if (_player == null || _box == null) return;
            string now = _box.Cells.Format();
            if (now == before) return;
            _player.m_customData[LayoutKey] = now;
        }

        private static int CountAssigned()
        {
            int n = 0;
            foreach (var _ in _box.Cells.All) n++;
            return n;
        }

        // The bag changed height (vanilla's inventory upgrades: Player.SetInventorySize). The rows move with it as one block, so every
        // item keeps its slot. Called by the patch that replaces SetInventorySize while Hall of Arms is on.
        public static void ResizeBag(Player p, int rows)
        {
            Inventory inv = p.GetInventory();
            int oldBag = _box.BagRows;
            int newBag = Mathf.Clamp(rows, 0, 9);
            if (newBag == oldBag)
            {
                inv.SetHeight(newBag + SlotCells.Rows);
                return;
            }

            // Bag items below the new bag's end (only when it shrinks) would sit where the rows are about to be. They are lifted out
            // first and put back into the bag below, or left to vanilla's DropInvalidItems exactly as vanilla would.
            var overflow = new List<ItemDrop.ItemData>();
            var rowItems = new List<ItemDrop.ItemData>();
            foreach (ItemDrop.ItemData item in inv.GetAllItems())
            {
                if (item.m_gridPos.y >= oldBag) rowItems.Add(item);
                else if (item.m_gridPos.y >= newBag) overflow.Add(item);
            }

            int delta = newBag - oldBag;
            foreach (ItemDrop.ItemData item in rowItems) item.m_gridPos = new Vector2i(item.m_gridPos.x, item.m_gridPos.y + delta);
            _box.BagRows = newBag;
            inv.SetHeight(newBag + SlotCells.Rows);

            foreach (ItemDrop.ItemData item in overflow)
            {
                Vector2i free = FindBagCell(inv, _box, true);
                // No room: park it past the rows, where DropInvalidItems drops it, as vanilla would have.
                item.m_gridPos = free.x >= 0 ? free : new Vector2i(item.m_gridPos.x, newBag + SlotCells.Rows + 1);
            }
            inv.Changed();
            Log.LogInfo($"Hall of Arms: the bag is now {newBag} rows; the slot rows moved with it ({rowItems.Count} item(s)).");
        }

        // ---- the per-frame keeper -------------------------------------------------------------------------------------------------

        private sealed class Seen
        {
            public int Cell;
            public bool Equipped;
        }

        private static readonly Dictionary<ItemDrop.ItemData, Seen> _last = new Dictionary<ItemDrop.ItemData, Seen>(ReferenceComparer.Instance);

        public static void Tick()
        {
            if (!RunMode.HasUI) return;
            Player p = Player.m_localPlayer;

            if (_player != null && (p != _player || !Wanted))
            {
                if (!Wanted && p == _player)
                {
                    // Turned off in the config while playing: empty the rows into the bag, then hand the inventory back to vanilla.
                    if (!Unpack(p, out int stuck) && Time.time >= _nextStuckWarning)
                    {
                        _nextStuckWarning = Time.time + 30f;
                        Log.LogWarning($"Hall of Arms is off, but {stuck} item(s) are still in its rows because the bag is full. Make room and they move.");
                    }
                    return;
                }
                Release();
            }

            if (p == null || !Wanted || p.m_isLoading) return;
            if (_player != p) Apply(p);
            if (_box == null) return;

            if (_seenRevision != SlotRegistry.Revision || _slotsChanged)
            {
                _slotsChanged = false;
                EnsureAssignments();
                _dirty = true;
                RaiseChanged();
            }

            if (!_dirty && Time.time < _nextSweep) return;
            _dirty = false;
            _nextSweep = Time.time + 1f;

            if (p.IsDead() || p.IsTeleporting()) return;
            try
            {
                Reconcile(p);
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: the slot keeper failed (non-fatal; nothing was moved after the failure). " + ex);
                _nextSweep = Time.time + 5f;
            }
        }

        private static void Release()
        {
            _player = null;
            _box = null;
            _last.Clear();
            _seenRevision = -1;
        }

        // Applies the four rules once. Idempotent: a second run right after changes nothing.
        internal static void Reconcile(Player p)
        {
            Inventory inv = p.GetInventory();
            Box box = _box;
            bool moved = false;
            var items = new List<ItemDrop.ItemData>(inv.GetAllItems());

            // Rule 1: what is in the rows.
            foreach (ItemDrop.ItemData item in items)
            {
                if (!box.InRows(item.m_gridPos)) continue;
                int cell = box.CellAt(item.m_gridPos);

                string stray = StrayReason(box, item, out SlotDef def);
                if (stray != null)
                {
                    // An unowned cell, a slot that is gone or turned off, past the rows, or a holder that does not hold this: the bag.
                    // Its equipped state is left alone; rule 2 then finds it a slot if it has one.
                    moved |= ToBag(inv, box, item, stray);
                    continue;
                }
                // A quick slot holds anything, and a holder what it accepts (arrows, a spellbook); neither wears what is in it, so
                // being equipped or not changes nothing there (equipped arrows stay in their arrow slot).
                if (def.Kind != SlotKind.Gear) continue;

                bool equipped = p.IsItemEquiped(item);
                if (!SlotRegistry.CanHold(def, item))
                {
                    // Something that does not belong here. If it is equipped and has its own slot, rule 2 moves it there; otherwise
                    // it is taken off and goes to the bag.
                    if (equipped && SlotRegistry.HomeOf(item) != null) continue;
                    if (equipped) p.UnequipItem(item, triggerEquipEffects: false);
                    moved |= ToBag(inv, box, item, $"it does not belong in {def.Label}");
                    continue;
                }
                if (equipped) continue;

                _last.TryGetValue(item, out Seen seen);
                bool arrived = seen == null || seen.Cell != cell;
                if (arrived)
                {
                    // Dropped into its slot, or back from a tombstone: put it on. If the game refuses (mid-attack, swimming, broken),
                    // it goes back to the bag rather than sit in a gear cell unequipped.
                    if (!p.EquipItem(item, triggerEquipEffects: true))
                    {
                        moved |= ToBag(inv, box, item, "it could not be equipped just now");
                    }
                }
                else if (seen.Equipped)
                {
                    // Taken off where it sat (right-click, a mod): off it goes to the bag.
                    moved |= ToBag(inv, box, item, null);
                }
                // else: it sat here unequipped last time too (the bag was full when it should have left); leave it.
            }

            // Rule 2: equipped gear lives in its slot.
            foreach (ItemDrop.ItemData item in new List<ItemDrop.ItemData>(inv.GetAllItems()))
            {
                if (!p.IsItemEquiped(item)) continue;
                SlotDef home = SlotRegistry.HomeOf(item);
                if (home == null || !box.Cells.TryGet(home.Key, out int homeCell)) continue;
                Vector2i target = box.PosOf(homeCell);
                if (item.m_gridPos.x == target.x && item.m_gridPos.y == target.y) continue;

                ItemDrop.ItemData occupant = inv.GetItemAt(target.x, target.y);
                if (occupant == null)
                {
                    item.m_gridPos = target;
                    moved = true;
                }
                else if (!p.IsItemEquiped(occupant))
                {
                    // The one the new item replaced (vanilla took it off): it goes where the new one came from.
                    occupant.m_gridPos = item.m_gridPos;
                    item.m_gridPos = target;
                    moved = true;
                }
                // else: two equipped items claim one slot. Leave both; this only happens if another mod equips around the game's rules.
            }

            // Remember what is in the rows now, for "arrived" and "taken off" next time.
            _last.Clear();
            foreach (ItemDrop.ItemData item in inv.GetAllItems())
            {
                int cell = box.CellAt(item.m_gridPos);
                if (cell >= 0) _last[item] = new Seen { Cell = cell, Equipped = p.IsItemEquiped(item) };
            }

            if (moved)
            {
                inv.Changed();
                RaiseChanged();
            }
        }

        // ---- moving --------------------------------------------------------------------------------------------------------------

        // The first free cell of the bag (never the rows), top first or bottom first as vanilla's own search would.
        public static Vector2i FindBagCell(Inventory inv, Box box, bool topFirst)
        {
            int width = inv.GetWidth();
            for (int r = 0; r < box.BagRows; r++)
            {
                int y = topFirst ? r : box.BagRows - 1 - r;
                for (int x = 0; x < width; x++)
                {
                    if (inv.GetItemAt(x, y) == null) return new Vector2i(x, y);
                }
            }
            return new Vector2i(-1, -1);
        }

        public static int BagFreeCells(Inventory inv, Box box)
        {
            int used = 0;
            foreach (ItemDrop.ItemData item in inv.GetAllItems())
            {
                if (item.m_gridPos.y >= 0 && item.m_gridPos.y < box.BagRows) used++;
            }
            return Math.Max(0, box.BagRows * inv.GetWidth() - used);
        }

        // Moves an item of the player's rows into the bag (the window's click on a quick or holder slot). False when the bag is full.
        public static bool MoveToBag(Inventory inv, ItemDrop.ItemData item)
        {
            if (!Governs(inv, out Box box)) return false;
            bool ok = ToBag(inv, box, item, null);
            if (ok) inv.Changed();
            return ok;
        }

        // Puts an item of the player's inventory into a slot's cell, swapping whatever is there to where the item came from (a loadout
        // filling a quick or holder slot). Worn gear is never placed this way: equipping it lets the keeper put it in its slot.
        public static bool PlaceInSlot(Inventory inv, ItemDrop.ItemData item, string slotKey)
        {
            if (!Governs(inv, out Box box) || !box.Cells.TryGet(slotKey, out int cell)) return false;
            SlotDef def = SlotRegistry.Get(slotKey);
            if (!SlotRegistry.CanHold(def, item)) return false;
            Vector2i pos = box.PosOf(cell);
            ItemDrop.ItemData occupant = inv.GetItemAt(pos.x, pos.y);
            if (ReferenceEquals(occupant, item)) return true;
            if (occupant != null) occupant.m_gridPos = item.m_gridPos;
            item.m_gridPos = pos;
            inv.Changed();
            return true;
        }

        // The holder slot a loose item should go to (dress-on-drop, the move from AzuEPI's rows), or null when no holder takes it.
        // Several holders can take the same kind of item (the arrow slots), so: the one that already holds a stack of it with room,
        // else the first empty one, else the first. With emptyOnly, an empty one or null.
        public static SlotDef HolderFor(Inventory inv, Box box, ItemDrop.ItemData item, bool emptyOnly = false)
        {
            if (inv == null || box == null || item == null) return null;
            SlotDef first = null, empty = null;
            foreach (SlotDef def in SlotRegistry.All)
            {
                if (def.Kind != SlotKind.Holder || !SlotRegistry.CanHold(def, item) || !box.Cells.TryGet(def.Key, out int cell)) continue;
                Vector2i pos = box.PosOf(cell);
                ItemDrop.ItemData there = inv.GetItemAt(pos.x, pos.y);
                if (ReferenceEquals(there, item)) return def;   // it is in one already
                if (there == null)
                {
                    if (empty == null) empty = def;
                }
                else if (!emptyOnly && there.m_shared.m_maxStackSize > 1 && there.m_stack < there.m_shared.m_maxStackSize
                         && there.m_shared.m_name == item.m_shared.m_name && there.m_quality == item.m_quality && there.m_worldLevel == item.m_worldLevel)
                {
                    return def;
                }
                if (first == null) first = def;
            }
            return emptyOnly ? empty : empty ?? first;
        }

        // Why an item in the rows must leave its cell whatever is worn: the cell has no slot (unowned, the slot's mod is gone, the slot
        // is turned off in the settings), or it is a holder that does not hold this item. Null when it may stay as far as that goes;
        // def is then the cell's slot. The keeper's first question about every item in the rows, and the self-test's.
        internal static string StrayReason(Box box, ItemDrop.ItemData item, out SlotDef def)
        {
            int cell = box.CellAt(item.m_gridPos);
            def = cell >= 0 ? box.SlotAt(cell) : null;
            if (def == null || !SlotRegistry.IsAvailable(def)) return "its cell has no slot";
            if (def.Kind == SlotKind.Holder && !SlotRegistry.CanHold(def, item)) return $"it does not belong in {def.Label}";
            return null;
        }

        // That question and its answer for a self-test's throwaway inventory (the player's own goes through Reconcile, which asks the
        // same thing): every stray in the rows goes to the bag. Returns how many moved; left says how many stayed because the bag is
        // full.
        internal static int SweepStrays(Inventory inv, out int left)
        {
            left = 0;
            if (!_tests.TryGetValue(inv, out Box box)) return 0;
            int moved = 0;
            foreach (ItemDrop.ItemData item in new List<ItemDrop.ItemData>(inv.GetAllItems()))
            {
                if (!box.InRows(item.m_gridPos)) continue;
                string stray = StrayReason(box, item, out _);
                if (stray == null) continue;
                if (ToBag(inv, box, item, stray, log: false)) moved++;
                else left++;
            }
            if (moved > 0) inv.Changed();
            return moved;
        }

        private static readonly HashSet<string> _stuckLogged = new HashSet<string>();

        private static bool ToBag(Inventory inv, Box box, ItemDrop.ItemData item, string why, bool log = true)
        {
            Vector2i free = FindBagCell(inv, box, inv.TopFirst(item));
            if (free.x < 0)
            {
                string name = item.m_shared.m_name;
                if (log && _stuckLogged.Add(name)) Log.LogWarning($"Hall of Arms: {name} should go to the bag ({why ?? "taken off"}), but the bag is full. It stays where it is.");
                return false;
            }
            item.m_gridPos = free;
            return true;
        }

        // Empties the rows into the bag and, when they are empty, gives the inventory back to vanilla's height. Equipped items stay
        // equipped (vanilla wears gear from the bag). False when the bag could not take everything; stuck says how many are left.
        public static bool Unpack(Player p, out int stuck)
        {
            stuck = 0;
            if (p == null || _box == null || p != _player) return true;
            Inventory inv = p.GetInventory();
            bool moved = false;
            foreach (ItemDrop.ItemData item in new List<ItemDrop.ItemData>(inv.GetAllItems()))
            {
                if (!_box.InRows(item.m_gridPos)) continue;
                Vector2i free = FindBagCell(inv, _box, inv.TopFirst(item));
                if (free.x < 0) { stuck++; continue; }
                item.m_gridPos = free;
                moved = true;
            }
            if (moved) inv.Changed();
            if (stuck > 0) return false;

            inv.SetHeight(_box.BagRows);
            Log.LogInfo("Hall of Arms: the rows are empty and the inventory is back to the bag alone.");
            Release();
            return true;
        }

        private sealed class ReferenceComparer : IEqualityComparer<ItemDrop.ItemData>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public bool Equals(ItemDrop.ItemData a, ItemDrop.ItemData b) => ReferenceEquals(a, b);
            public int GetHashCode(ItemDrop.ItemData item) => RuntimeHelpers.GetHashCode(item);
        }
    }
}
