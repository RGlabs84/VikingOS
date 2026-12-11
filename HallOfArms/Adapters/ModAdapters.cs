using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // Slots for the mods whose own items have their own equip rules. Each of these mods equips its items itself (its own patches on
    // Humanoid.EquipItem, UnequipItem and IsItemEquiped) and draws them itself; without a slot, a worn ring or backpack just sits in the
    // bag marked as worn, the way a weapon does. Hall of Arms gives those items a cell and asks each mod one thing: "is this item yours?"
    // Whether it is worn is vanilla's IsItemEquiped, which each mod answers for its own items.
    //
    // Read from the mods' own DLLs on the ADMIN profile (2026-10-18): Jewelcrafting 2.0.11, Backpacks 1.3.10, BowsBeforeHoes 2.0.2. A
    // name that no longer binds in a later version switches that adapter off with one log line; the mod keeps working its own way.
    // Nothing here touches AzuExtendedPlayerInventory or its API (memory: no-azuepi-borrowing).
    internal static class ModAdapters
    {
        private const int Priority = 10;   // before the generic type slots: a ring is a Utility item, but its home is the finger

        private static bool _bound;

        // Once per process, the first time the engine runs in a world: by then every plugin is loaded.
        public static void BindOnce()
        {
            if (_bound) return;
            _bound = true;
            Try("Jewelcrafting", BindJewelcrafting);
            Try("Backpacks", BindBackpacks);
            Try("BowsBeforeHoes", BindBowsBeforeHoes);
            Try("Wings of the Valkyrie", BindWings);
        }

        private static void Try(string mod, Action bind)
        {
            try
            {
                bind();
            }
            catch (Exception ex)
            {
                Log.LogWarning($"Hall of Arms: the {mod} adapter could not bind, so {mod}'s items stay in the bag as that mod handles them (non-fatal). Reason: {ex.Message}");
            }
        }

        private static PluginInfo Find(string guid) => Chainloader.PluginInfos.TryGetValue(guid, out PluginInfo info) && info?.Instance != null ? info : null;

        // ---- Jewelcrafting: Neck and Finger --------------------------------------------------------------------------------------

        private static void BindJewelcrafting()
        {
            PluginInfo jc = Find("org.bepinex.plugins.jewelcrafting");
            if (jc == null) return;

            // Its own settings decide whether rings and necklaces get their own slot ("7 - Other": "Ring Slot", "Necklace Slot",
            // On by default); with one Off, its items go in the Utility slot as Jewelcrafting says, and so does our socket.
            ConfigEntryBase ring = Entry(jc, "7 - Other", "Ring Slot");
            ConfigEntryBase neck = Entry(jc, "7 - Other", "Necklace Slot");

            SlotRegistry.Register(new SlotDef
            {
                Key = "jc.neck", Label = "Neck", LabelKey = "vos_hall_slot_neck", Rune = "ᚾ", Anatomy = Anatomy.Neck, Kind = SlotKind.Gear, Owner = "Jewelcrafting",
                PreferredCell = 8, Priority = Priority,
                Accepts = item => NameStarts(item, "$jc_necklace_"),
                Available = () => IsOn(neck)
            });
            SlotRegistry.Register(new SlotDef
            {
                Key = "jc.finger", Label = "Finger", LabelKey = "vos_hall_slot_finger", Rune = "ᚱ", Anatomy = Anatomy.Finger, Kind = SlotKind.Gear, Owner = "Jewelcrafting",
                PreferredCell = 9, Priority = Priority,
                Accepts = item => NameStarts(item, "$jc_ring_"),
                Available = () => IsOn(ring)
            });
            Log.LogInfo($"Hall of Arms: Jewelcrafting {jc.Metadata.Version} found; Neck and Finger slots ({(IsOn(neck) ? "neck on" : "neck off")}, {(IsOn(ring) ? "ring on" : "ring off")} in its own settings).");
        }

        // ---- Backpacks: Backpack ------------------------------------------------------------------------------------------------

        private static void BindBackpacks()
        {
            PluginInfo bp = Find("org.bepinex.plugins.backpacks");
            if (bp == null) return;

            // Backpacks' own test for "an equipable backpack" (it reads its item data, which only it understands).
            MethodInfo test = AccessTools.Method(bp.Instance.GetType(), "validateBackpack", new[] { typeof(ItemDrop.ItemData) });
            if (test == null || test.ReturnType != typeof(bool)) throw new MissingMethodException("Backpacks.validateBackpack(ItemData) not found");
            var accepts = (Func<ItemDrop.ItemData, bool>)Delegate.CreateDelegate(typeof(Func<ItemDrop.ItemData, bool>), test);

            SlotRegistry.Register(new SlotDef
            {
                Key = "bp.backpack", Label = "Backpack", LabelKey = "vos_hall_slot_backpack", Rune = "ᛈ", Anatomy = Anatomy.Pack, Kind = SlotKind.Gear, Owner = "Backpacks",
                PreferredCell = 10, Priority = Priority,
                Accepts = item => item != null && accepts(item)
            });
            Log.LogInfo($"Hall of Arms: Backpacks {bp.Metadata.Version} found; Backpack slot.");
        }

        // ---- BowsBeforeHoes: Quiver ---------------------------------------------------------------------------------------------

        private static void BindBowsBeforeHoes()
        {
            PluginInfo bbh = Find("Azumatt.BowsBeforeHoes");
            if (bbh == null) return;

            Type functions = bbh.Instance.GetType().Assembly.GetType("BowsBeforeHoes.Util.Functions");
            MethodInfo test = functions == null ? null : AccessTools.Method(functions, "IsQuiverSlot", new[] { typeof(ItemDrop.ItemData) });
            if (test == null || test.ReturnType != typeof(bool)) throw new MissingMethodException("BowsBeforeHoes.Util.Functions.IsQuiverSlot(ItemData) not found");
            var accepts = (Func<ItemDrop.ItemData, bool>)Delegate.CreateDelegate(typeof(Func<ItemDrop.ItemData, bool>), test);

            SlotRegistry.Register(new SlotDef
            {
                Key = "bbh.quiver", Label = "Quiver", LabelKey = "vos_hall_slot_quiver", Rune = "ᛇ", Anatomy = Anatomy.Quiver, Kind = SlotKind.Gear, Owner = "BowsBeforeHoes",
                PreferredCell = 11, Priority = Priority,
                Accepts = item => item != null && accepts(item)
            });
            Log.LogInfo($"Hall of Arms: BowsBeforeHoes {bbh.Metadata.Version} found; Quiver slot.");
        }

        // ---- Wings of the Valkyrie: Wings ---------------------------------------------------------------------------------------

        // Every tier's prefab is named "WingsOf_<tier>" (WingsItem.Tiers, 2.3.0); those names are saved in characters, so they stay.
        internal const string WingsPrefix = "WingsOf_";

        // The wings are cape-typed items that their mod wears in the game's cape OR trinket field, as its server's WingsSlot rule says.
        // Without a slot of their own they were sent to the Cape cell, and stayed in the bag when a cape was already there. The slot is
        // a home for the item only: which field wears them, and so whether a cape or a trinket can be worn too, is still that mod's and
        // its server's decision.
        private static void BindWings()
        {
            PluginInfo wings = Find("wubarrk.wingsofthevalkyrie");
            if (wings == null) return;

            SlotRegistry.Register(new SlotDef
            {
                Key = "wov.wings", Label = "Wings", LabelKey = "vos_hall_slot_wings", Rune = "ᛉ", Anatomy = Anatomy.Satchel, Kind = SlotKind.Gear, Owner = "Wings of the Valkyrie",
                PreferredCell = 16, Priority = Priority,
                Accepts = IsWings
            });
            Log.LogInfo($"Hall of Arms: Wings of the Valkyrie {wings.Metadata.Version} found; Wings slot.");
        }

        internal static bool IsWings(ItemDrop.ItemData item) =>
            item?.m_dropPrefab != null && item.m_dropPrefab.name.StartsWith(WingsPrefix, StringComparison.Ordinal);

        // ---- helpers ------------------------------------------------------------------------------------------------------------

        private static bool NameStarts(ItemDrop.ItemData item, string prefix) =>
            item?.m_shared?.m_name != null && item.m_shared.m_name.StartsWith(prefix, StringComparison.Ordinal);

        private static ConfigEntryBase Entry(PluginInfo plugin, string section, string key)
        {
            ConfigFile config = plugin.Instance.Config;
            return config.Keys.Where(d => d.Section == section && d.Key == key).Select(d => config[d]).FirstOrDefault();
        }

        // A missing entry counts as on: that is the mod's default, and the mod itself decides in the end (an item it does not claim is
        // not worn in our slot; the keeper sends it to the bag).
        private static bool IsOn(ConfigEntryBase entry)
        {
            if (entry == null) return true;
            object value = entry.BoxedValue;
            return value == null || !string.Equals(value.ToString(), "Off", StringComparison.OrdinalIgnoreCase);
        }
    }
}
