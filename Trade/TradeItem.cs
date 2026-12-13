using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace BarrkUI.Trading
{
    // One item, as it travels between two players and through the server's escrow.
    //
    // WHY THIS IS NOT ItemShareRpc's PAYLOAD. A share is a PICTURE of an item - the receiver rebuilds a
    // disposable copy purely to render a name, an icon and a tooltip, and anything lost in transit costs a
    // slightly wrong card. A trade MOVES the item. Anything this struct fails to carry is destroyed the
    // moment the trade completes: an unlisted field means an enchant, a repair state or another mod's
    // custom data silently evaporating out of somebody's inventory.
    //
    // So the field list is not designed, it is COPIED - from Inventory.Save (decompile 57466-57494), which
    // is the set vanilla itself considers sufficient to reconstruct an inventory from disk. m_customData is
    // the important one and the one an ad-hoc payload always forgets: it is the dictionary every other mod
    // hangs its per-item state on.
    //
    // Two of vanilla's fields are deliberately NOT carried: m_gridPos and m_equipped. Both describe where an
    // item sat in the inventory it came from, which is meaningless in the inventory it is going to - and
    // carrying m_equipped would hand someone an item the game believes is already worn.
    //
    // JSON-serialisable as well as ZPackage-serialisable, because the server's escrow has to survive being
    // written to disk and read back after a restart. Same fields, one type, no second dialect.
    [Serializable]
    internal sealed class TradeItem
    {
        [JsonProperty("prefab")] public string PrefabName = string.Empty;
        [JsonProperty("stack")] public int Stack = 1;
        [JsonProperty("quality")] public int Quality = 1;
        [JsonProperty("variant")] public int Variant;
        [JsonProperty("durability")] public float Durability;
        [JsonProperty("crafterId")] public long CrafterID;
        [JsonProperty("crafterName")] public string CrafterName = string.Empty;
        [JsonProperty("worldLevel")] public int WorldLevel;
        [JsonProperty("pickedUp")] public bool PickedUp;

        // The game's own "spawned with cheats" mark (ItemDrop.ItemData.m_cheated, decompile 1.0.32 ItemDrop.cs:447). Carried since 0.13.0:
        // before, a cheated item that went through a trade came back without it, as a clean one (payload version 1 had no field for it).
        [JsonProperty("cheated")] public bool Cheated;
        [JsonProperty("custom")] public Dictionary<string, string> CustomData = new Dictionary<string, string>();

        // ---- capture -----------------------------------------------------------------------------------

        public static TradeItem From(ItemDrop.ItemData item, int stack)
        {
            var copy = new TradeItem
            {
                PrefabName = item.m_dropPrefab != null ? item.m_dropPrefab.name : string.Empty,
                Stack = Mathf.Max(1, stack),
                Quality = item.m_quality,
                Variant = item.m_variant,
                Durability = item.m_durability,
                CrafterID = item.m_crafterID,
                CrafterName = item.m_crafterName ?? string.Empty,
                WorldLevel = item.m_worldLevel,
                PickedUp = item.m_pickedUp,
                Cheated = item.m_cheated
            };

            if (item.m_customData != null)
            {
                foreach (KeyValuePair<string, string> pair in item.m_customData)
                {
                    copy.CustomData[pair.Key] = pair.Value;
                }
            }

            return copy;
        }

        // ---- rebuild -----------------------------------------------------------------------------------

        // Built against the RECEIVING client's own ObjectDB, exactly as a shared card is: base stats,
        // tooltip and icon come from the local prefab, and only the per-instance fields travel. Clone() is
        // shallow - m_shared stays a live reference to the prefab's SharedData - which is what makes another
        // mod's edits to that item apply on this end too.
        //
        // Returns null when the prefab is unknown here, which is a real possibility on a server whose
        // players run different mod sets. The CALLER must treat null as "do not complete this trade" rather
        // than as "skip that one" - see TradeRpc.Deliver.
        public ItemDrop.ItemData Rebuild()
        {
            if (string.IsNullOrEmpty(PrefabName) || ObjectDB.instance == null) return null;

            GameObject prefab = ObjectDB.instance.GetItemPrefab(PrefabName);
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null || drop.m_itemData?.m_shared == null) return null;

            ItemDrop.ItemData item = drop.m_itemData.Clone();

            item.m_stack = Mathf.Max(1, Stack);
            item.m_quality = Mathf.Max(1, Quality);
            item.m_variant = ClampVariant(Variant, item.m_shared);
            item.m_durability = Durability;
            item.m_crafterID = CrafterID;
            item.m_crafterName = CrafterName ?? string.Empty;
            item.m_pickedUp = PickedUp;
            item.m_cheated = Cheated;
            item.m_dropPrefab = prefab;

            // Prefab ItemData is Unity-deserialized, so the `= Game.m_worldLevel` field initializer never
            // ran and reads 0 - the same trap ItemShareRpc.BuildEntry documents. Here it is not a cosmetic
            // problem: a zero would change the item's actual stats on arrival. The SENDER's value is used,
            // because the item keeps the world level it was made at.
            item.m_worldLevel = WorldLevel;

            // Clone() gives a FRESH m_customData dictionary (58178-58183), so filling it here cannot write
            // through into the prefab that every other copy of this item shares.
            if (item.m_customData == null) item.m_customData = new Dictionary<string, string>();
            item.m_customData.Clear();

            if (CustomData != null)
            {
                foreach (KeyValuePair<string, string> pair in CustomData)
                {
                    item.m_customData[pair.Key] = pair.Value;
                }
            }

            return item;
        }

        private static int ClampVariant(int variant, ItemDrop.ItemData.SharedData shared)
        {
            int icons = shared.m_icons?.Length ?? 0;
            return icons == 0 ? 0 : Mathf.Clamp(variant, 0, icons - 1);
        }

        // ---- display -----------------------------------------------------------------------------------

        // What the trade window shows. Resolved on the VIEWER's client and localized here, for the same
        // reason the share card is: GetTooltip returns $-tokens that vanilla localizes at display time, and
        // an IMGUI window is not a step that goes through.
        public string DisplayName()
        {
            ItemDrop.ItemData rebuilt = Rebuild();
            if (rebuilt?.m_shared == null) return VosText.L("vos_trade_unknown_here", PrefabName);

            string name = Localization.instance != null
                ? Localization.instance.Localize(rebuilt.m_shared.m_name)
                : rebuilt.m_shared.m_name;

            string quality = Quality > 1 ? $"  ★{Quality}" : string.Empty;
            string stack = Stack > 1 ? $"  ×{Stack}" : string.Empty;

            return name + quality + stack;
        }

        public Sprite Icon()
        {
            return Rebuild()?.GetIcon();
        }

        // ---- the wire ----------------------------------------------------------------------------------

        private const int PayloadVersion = 2;   // 2 (0.13.0): the cheated mark

        // Count-prefixed and versioned, so a later build can add a field without every older client choking
        // on the read. A list rather than a single item because an offer is always sent WHOLE - see
        // TradeRpc for why offers are never deltas.
        public static ZPackage Write(List<TradeItem> items)
        {
            var pkg = new ZPackage();
            pkg.Write(PayloadVersion);
            pkg.Write(items?.Count ?? 0);

            if (items == null) return pkg;

            foreach (TradeItem item in items)
            {
                pkg.Write(item.PrefabName ?? string.Empty);
                pkg.Write(item.Stack);
                pkg.Write(item.Quality);
                pkg.Write(item.Variant);
                pkg.Write(item.Durability);
                pkg.Write(item.CrafterID);
                pkg.Write(item.CrafterName ?? string.Empty);
                pkg.Write(item.WorldLevel);
                pkg.Write(item.PickedUp);
                pkg.Write(item.Cheated);

                pkg.Write(item.CustomData?.Count ?? 0);
                if (item.CustomData == null) continue;

                foreach (KeyValuePair<string, string> pair in item.CustomData)
                {
                    pkg.Write(pair.Key ?? string.Empty);
                    pkg.Write(pair.Value ?? string.Empty);
                }
            }

            // RETURNED READY TO READ, and this line is not defensive tidying - without it Read(Write(x))
            // cannot work at all, because a ZPackage has ONE cursor for reading and writing and Write leaves
            // it at the end of what it just wrote.
            //
            // It never showed up over the wire, which is exactly why it survived to be found by a self-test:
            // ZPackage.Write(ZPackage) copies via GetArray() (70500), which is the whole buffer regardless of
            // position, and the receiving side rebuilds the package with ReadPackage() (70750), whose
            // constructor parks the cursor at 0. So the transport normalises what this forgot, and vanilla
            // does the same thing for the same reason one line after ZRpc.Serialize (70943).
            //
            // Anything that reads a payload back WITHOUT sending it - a test, a log dump, a retry that keeps
            // the package rather than the items - hits it immediately and reads nothing but the end of the
            // buffer. Found by vikingos_tradetest on its first run, where every item in a 21-item inventory
            // failed identically. (0.8.0.)
            pkg.SetPos(0);

            return pkg;
        }

        // Returns null - NOT an empty list - when the payload cannot be read. The difference matters: an
        // empty offer is a legitimate thing to send ("I am giving you nothing for this"), and silently
        // turning a corrupt read into one would let a malformed packet complete a trade for free.
        public static List<TradeItem> Read(ZPackage pkg)
        {
            if (pkg == null) return null;

            try
            {
                int version = pkg.ReadInt();
                if (version != PayloadVersion) return null;

                int count = pkg.ReadInt();
                if (count < 0 || count > 64) return null;      // an inventory is 32 slots; 64 is generous

                var items = new List<TradeItem>(count);

                for (int i = 0; i < count; i++)
                {
                    var item = new TradeItem
                    {
                        PrefabName = pkg.ReadString(),
                        Stack = pkg.ReadInt(),
                        Quality = pkg.ReadInt(),
                        Variant = pkg.ReadInt(),
                        Durability = pkg.ReadSingle(),
                        CrafterID = pkg.ReadLong(),
                        CrafterName = pkg.ReadString(),
                        WorldLevel = pkg.ReadInt(),
                        PickedUp = pkg.ReadBool(),
                        Cheated = pkg.ReadBool()
                    };

                    int custom = pkg.ReadInt();
                    if (custom < 0 || custom > 256) return null;

                    for (int c = 0; c < custom; c++)
                    {
                        string key = pkg.ReadString();
                        string value = pkg.ReadString();
                        if (!string.IsNullOrEmpty(key)) item.CustomData[key] = value;
                    }

                    // Stacks are clamped on the way IN, not trusted from the wire: m_stack is written
                    // straight into an inventory and a negative or absurd value from a hand-built packet
                    // would be an item duplication bug.
                    item.Stack = Mathf.Clamp(item.Stack, 1, 9999);
                    item.Quality = Mathf.Clamp(item.Quality, 1, 100);

                    items.Add(item);
                }

                return items;
            }
            catch (Exception)
            {
                // A short or malformed package throws out of ZPackage's own readers. Treated as unreadable
                // rather than as a partial offer, for the reason above.
                return null;
            }
        }
    }
}
