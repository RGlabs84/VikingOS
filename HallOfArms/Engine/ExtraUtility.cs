using System;
using System.Collections.Generic;
using HarmonyLib;
using static BarrkUI.Plugin;

namespace BarrkUI.HallOfArms
{
    // Wishbone and Demister (the Wisplight) in their own slots, worn together with whatever is in the Utility slot (a Megingjord, say).
    // Vanilla has one utility slot; this gives the local player two more, the way Jewelcrafting gives itself a neck and a finger: our
    // own record of what is worn there, answered through Humanoid.EquipItem, UnequipItem, IsItemEquiped and UnequipAllItems, and the
    // items' status effects (the Wishbone's finder, the Wisplight's wisp) kept alive through UpdateEquipmentStatusEffects.
    //
    // Only for the local player and only while Hall of Arms is on and the setting allows it; otherwise the items are plain Utility
    // items and vanilla handles them.
    internal static class ExtraUtility
    {
        private sealed class Extra
        {
            public string Key;
            public string Prefab;
            public ItemDrop.ItemData Worn;
        }

        private static readonly Extra[] _extras =
        {
            new Extra { Key = "wishbone", Prefab = "Wishbone" },
            new Extra { Key = "demister", Prefab = "Demister" }
        };

        // The equip status effects we added, so the next pass can tell them from vanilla's.
        private static readonly HashSet<StatusEffect> _ours = new HashSet<StatusEffect>();

        static ExtraUtility()
        {
            SlotRegistry.Register(new SlotDef
            {
                Key = "wishbone", Label = "Wishbone", LabelKey = "vos_hall_slot_wishbone", Rune = "ᚠ", Anatomy = Anatomy.Satchel, Kind = SlotKind.Gear,
                PreferredCell = 6, Priority = 50,
                Accepts = item => IsPrefab(item, "Wishbone"),
                Available = Enabled
            });
            SlotRegistry.Register(new SlotDef
            {
                Key = "demister", Label = "Demister", LabelKey = "vos_hall_slot_demister", Rune = "ᛋ", Anatomy = Anatomy.Satchel, Kind = SlotKind.Gear,
                PreferredCell = 7, Priority = 50,
                Accepts = item => IsPrefab(item, "Demister"),
                Available = Enabled
            });
        }

        // Touching the class registers the two slots. Called from ArmsEngine.Apply.
        public static void EnsureRegistered() { }

        private static bool Enabled() =>
            ArmsEngine.Wanted && (Configuration.ConfigManager.hallOfArmsExtraUtility == null || Configuration.ConfigManager.hallOfArmsExtraUtility.Value);

        private static bool IsPrefab(ItemDrop.ItemData item, string prefab) => item?.m_dropPrefab != null && item.m_dropPrefab.name == prefab;

        private static Extra ExtraFor(ItemDrop.ItemData item)
        {
            if (item?.m_dropPrefab == null) return null;
            foreach (Extra extra in _extras)
            {
                if (item.m_dropPrefab.name == extra.Prefab) return extra;
            }
            return null;
        }

        private static Extra WornIn(ItemDrop.ItemData item)
        {
            if (item == null) return null;
            foreach (Extra extra in _extras)
            {
                if (ReferenceEquals(extra.Worn, item)) return extra;
            }
            return null;
        }

        public static ItemDrop.ItemData Worn(string key)
        {
            foreach (Extra extra in _extras) if (extra.Key == key) return extra.Worn;
            return null;
        }

        private static bool Ours(Humanoid h) => h != null && h == Player.m_localPlayer;

        // ---- equip / unequip ------------------------------------------------------------------------------------------------------

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipItem))]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.High)]
        private static bool EquipItem_Prefix(Humanoid __instance, ItemDrop.ItemData item, bool triggerEquipEffects, ref bool __result)
        {
            try
            {
                if (!Ours(__instance) || item == null || !Enabled()) return true;
                Extra extra = ExtraFor(item);
                if (extra == null) return true;

                // Vanilla's own refusals, left to vanilla so the messages and the answer are the game's.
                if (__instance.IsItemEquiped(item) || !__instance.GetInventory().ContainsItem(item) || __instance.InAttack() || __instance.InDodge()) return true;
                if (!__instance.IsDead() && __instance.IsSwimming() && !__instance.IsOnGround()) return true;
                if (Game.m_worldLevel > 0 && item.m_worldLevel < Game.m_worldLevel) return true;

                if (extra.Worn != null) __instance.UnequipItem(extra.Worn, triggerEquipEffects);
                extra.Worn = item;
                item.m_equipped = true;
                __instance.SetupEquipment();
                if (triggerEquipEffects) __instance.TriggerEquipEffect(item);
                __result = true;
                return false;
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: Wishbone/Demister equip failed (vanilla equips it instead). " + ex);
                return true;
            }
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UnequipItem))]
        [HarmonyPrefix]
        [HarmonyPriority(Priority.High)]
        private static bool UnequipItem_Prefix(Humanoid __instance, ItemDrop.ItemData item, bool triggerEquipEffects)
        {
            if (!Ours(__instance)) return true;
            Extra extra = WornIn(item);
            if (extra == null) return true;
            try
            {
                extra.Worn = null;
                item.m_equipped = false;
                __instance.SetupEquipment();
                if (triggerEquipEffects) __instance.TriggerEquipEffect(item);
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: Wishbone/Demister unequip failed (non-fatal). " + ex);
            }
            return false;
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.IsItemEquiped))]
        [HarmonyPostfix]
        private static void IsItemEquiped_Postfix(Humanoid __instance, ItemDrop.ItemData item, ref bool __result)
        {
            if (!__result && Ours(__instance) && WornIn(item) != null) __result = true;
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UnequipAllItems))]
        [HarmonyPostfix]
        private static void UnequipAllItems_Postfix(Humanoid __instance)
        {
            if (!Ours(__instance)) return;
            foreach (Extra extra in _extras)
            {
                if (extra.Worn != null) __instance.UnequipItem(extra.Worn, triggerEquipEffects: false);
            }
        }

        // A new Player object (respawn, a new character): the record belongs to the old one.
        public static void Forget()
        {
            foreach (Extra extra in _extras) extra.Worn = null;
            _ours.Clear();
        }

        // ---- status effects -------------------------------------------------------------------------------------------------------

        // Before vanilla's pass: take our effects out of the list vanilla reconciles, so it does not remove them (it removes whatever is
        // in that list and not in its own set).
        [HarmonyPatch(typeof(Humanoid), "UpdateEquipmentStatusEffects")]
        [HarmonyPrefix]
        private static void UpdateEffects_Prefix(Humanoid __instance)
        {
            if (!Ours(__instance) || _ours.Count == 0) return;
            __instance.m_equipmentStatusEffects.ExceptWith(_ours);
        }

        // After it: our worn items' effects are added back (started only if not already running, so the wisp does not flicker), and
        // the ones no longer worn are stopped unless vanilla now wants them too.
        [HarmonyPatch(typeof(Humanoid), "UpdateEquipmentStatusEffects")]
        [HarmonyPostfix]
        private static void UpdateEffects_Postfix(Humanoid __instance)
        {
            if (!Ours(__instance)) return;
            try
            {
                var want = new HashSet<StatusEffect>();
                foreach (Extra extra in _extras)
                {
                    StatusEffect se = extra.Worn?.m_shared?.m_equipStatusEffect;
                    if (se != null) want.Add(se);
                }

                foreach (StatusEffect se in _ours)
                {
                    if (!want.Contains(se) && !__instance.m_equipmentStatusEffects.Contains(se))
                    {
                        __instance.m_seman.RemoveStatusEffect(se.NameHash());
                    }
                }
                _ours.Clear();

                foreach (StatusEffect se in want)
                {
                    if (__instance.m_equipmentStatusEffects.Contains(se)) continue;   // vanilla provides it too; leave it vanilla's
                    if (!__instance.m_seman.HaveStatusEffect(se.NameHash())) __instance.m_seman.AddStatusEffect(se, resetTime: false, 0, 0f, -1);
                    _ours.Add(se);
                }
                __instance.m_equipmentStatusEffects.UnionWith(_ours);
            }
            catch (Exception ex)
            {
                Log.LogError("Hall of Arms: could not keep the Wishbone/Demister effects (non-fatal). " + ex);
            }
        }
    }
}
