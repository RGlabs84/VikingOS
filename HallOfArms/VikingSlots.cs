using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace BarrkUI
{
    // The Hall of Arms API for other mods. Found by reflection through VikingOS's plugin GUID (wubarrk.VikingOS), never compiled
    // against: every member takes and returns primitive types only, so a caller needs no reference to VikingOS. Additive changes keep
    // ApiVersion at 1; a breaking change bumps it. The first user is VALtimaOnline's spellbook slot.
    //
    //   bool ok = VikingSlots.RegisterSlot("VALtimaOnline", "valtima.spellbook", "Spellbook", new[] { "VM_Spellbook" }, "holder", "Satchel", "ᚨ");
    //
    // kind:    "gear"   - the item is worn while it is in the slot (equipped through the game's own EquipItem, so the item must be
    //                     equippable, or the caller's own Humanoid.EquipItem patch must accept it)
    //          "holder" - the slot only keeps its items (a spellbook); nothing is equipped
    // anatomy: where the socket goes on the body - Head, Neck, Chest, Legs, Back, Belt, Finger, Trinket, Pack, Quiver, Satchel
    //          (unknown words mean Satchel, the strip under the figure)
    // When AzuExtendedPlayerInventory is installed Hall of Arms is off: RegisterSlot still records the slot, and Ready stays false.
    public static class VikingSlots
    {
        public const int ApiVersion = 1;

        // True while Hall of Arms holds rows for the local player.
        public static bool Ready => HallOfArms.ArmsEngine.CurrentPlayer != null && HallOfArms.ArmsEngine.PlayerBox != null;

        // Raised (on the main thread) when the slots or what is in them change. Each listener runs in its own try/catch.
        public static event Action Changed;

        static VikingSlots()
        {
            HallOfArms.ArmsEngine.Changed += () =>
            {
                Action handlers = Changed;
                if (handlers == null) return;
                foreach (Action handler in handlers.GetInvocationList())
                {
                    try { handler(); }
                    catch (Exception ex) { Plugin.Log.LogWarning("VikingSlots: a Changed listener threw (ignored): " + ex.Message); }
                }
            };
        }

        // Adds a slot that accepts the items whose prefab name is in `prefabs`. The key should carry the caller's name
        // ("valtima.spellbook"); it is saved with the character, so keep it forever once released. Registering the same key again
        // replaces the slot. False (with a log line) when the arguments are not usable.
        public static bool RegisterSlot(string owner, string key, string label, string[] prefabs, string kind, string anatomy, string rune)
        {
            try
            {
                if (string.IsNullOrEmpty(key) || key.Length > 48 || key.IndexOf(';') >= 0 || key.IndexOf('=') >= 0)
                    throw new ArgumentException("the key must be 1-48 characters without ';' or '='");
                if (prefabs == null || prefabs.Length == 0) throw new ArgumentException("no prefab names");
                HallOfArms.ArrowSlots.EnsureRegistered();   // arrows1..4 are VikingOS's own even before a player exists
                if (HallOfArms.SlotRegistry.Get(key) is HallOfArms.SlotDef existing && existing.Owner == null)
                    throw new ArgumentException($"'{key}' is one of VikingOS's own slots");

                var names = new HashSet<string>(prefabs.Where(n => !string.IsNullOrEmpty(n)), StringComparer.Ordinal);
                HallOfArms.SlotKind slotKind = string.Equals(kind, "gear", StringComparison.OrdinalIgnoreCase) ? HallOfArms.SlotKind.Gear : HallOfArms.SlotKind.Holder;
                if (!Enum.TryParse(anatomy ?? "", true, out HallOfArms.Anatomy where) || where == HallOfArms.Anatomy.Pouch) where = HallOfArms.Anatomy.Satchel;

                HallOfArms.SlotRegistry.Register(new HallOfArms.SlotDef
                {
                    Key = key,
                    Label = string.IsNullOrEmpty(label) ? key : label,
                    Rune = rune,
                    Anatomy = where,
                    Kind = slotKind,
                    Owner = string.IsNullOrEmpty(owner) ? "another mod" : owner,
                    Priority = 20,
                    Accepts = item => item?.m_dropPrefab != null && names.Contains(item.m_dropPrefab.name)
                });
                Plugin.Log.LogInfo($"VikingSlots: {owner} registered '{key}' ({slotKind}, {where}, {names.Count} item(s)).");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"VikingSlots: RegisterSlot('{key}') from {owner} refused: {ex.Message}");
                return false;
            }
        }

        // The prefab name of the item in the slot, or null (empty, unknown key, or Hall of Arms not holding rows).
        public static string GetItemPrefab(string key)
        {
            ItemDrop.ItemData item = ItemIn(key, out _);
            return item?.m_dropPrefab != null ? item.m_dropPrefab.name : null;
        }

        // Every slot, as JSON: [{ "key", "label", "owner", "kind", "anatomy", "available", "cell", "item", "worn" }].
        public static string GetSlotsJson()
        {
            var list = new List<object>();
            foreach (HallOfArms.SlotDef def in HallOfArms.SlotRegistry.All)
            {
                ItemDrop.ItemData item = ItemIn(def.Key, out int cell);
                list.Add(new
                {
                    key = def.Key,
                    label = def.Label,
                    owner = def.Owner ?? "VikingOS",
                    kind = def.Kind.ToString().ToLowerInvariant(),
                    anatomy = def.Anatomy.ToString(),
                    available = HallOfArms.SlotRegistry.IsAvailable(def),
                    cell,
                    item = item?.m_dropPrefab != null ? item.m_dropPrefab.name : null,
                    worn = item != null && Player.m_localPlayer != null && Player.m_localPlayer.IsItemEquiped(item)
                });
            }
            return JsonConvert.SerializeObject(list);
        }

        private static ItemDrop.ItemData ItemIn(string key, out int cell)
        {
            cell = -1;
            Player p = HallOfArms.ArmsEngine.CurrentPlayer;
            HallOfArms.ArmsEngine.Box box = HallOfArms.ArmsEngine.PlayerBox;
            if (p == null || box == null || key == null || !box.Cells.TryGet(key, out cell)) return null;
            Vector2i pos = box.PosOf(cell);
            return p.GetInventory().GetItemAt(pos.x, pos.y);
        }
    }
}
