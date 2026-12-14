// VOSAutoTest, phase NC: the nearby-chests bag (0.13.0) in a single-player world, where this game is also the server (NearbyServer judges
// the host's own player). The phase places its own chests round the player, then checks what the server lists, the grid, a take, a put
// back, the server's refusals, its off switch, the button's place (under the bag, and under the container panel when one is open: where
// Backpacks shows a backpack too) and that the timed refresh does not hitch. Everything it placed is removed at the end. Runs alone.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BarrkUI.Chests;
using BarrkUI.Configuration;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        // the button's screen box (IMGUI coordinates, y down) against every gilt frame VikingOS draws and the item-share box
        static bool Clear(UnityEngine.UI.Button button, out string over)
        {
            var c = new Vector3[4];
            ((RectTransform)button.transform).GetWorldCorners(c);
            var box = new Rect(c[0].x, Screen.height - c[1].y, c[2].x - c[0].x, c[1].y - c[0].y);
            foreach (Rect f in BarrkUI.UI.PanelFrame.Frames)
            {
                // a frame's rails are its outer band: overlapping the rect at all is over the frame (the button stands outside every frame)
                if (f.Overlaps(box)) { over = $"a frame [{f.x:0},{f.y:0} {f.width:0}x{f.height:0}] (button [{box.x:0},{box.y:0} {box.width:0}x{box.height:0}])"; return false; }
            }
            if (BarrkUI.ChatOverhaul.ChatOverhaulWindow._invShareKnown && BarrkUI.ChatOverhaul.ChatOverhaulWindow._invShareRect.Overlaps(box))
            { over = "the item-share box"; return false; }
            over = "";
            return true;
        }

        IEnumerator PhaseNC()
        {
            Player me = Player.m_localPlayer;
            var placed = new List<GameObject>();
            Vector3 at = me.transform.position;
            Vector3 Ground(float dx, float dz) { Vector3 p = at + new Vector3(dx, 0f, dz); p.y = ZoneSystem.instance.GetGroundHeight(p) + 0.05f; return p; }
            Container Chest(string prefab, float dx, float dz, params (string item, int n)[] items)
            {
                GameObject go = UnityEngine.Object.Instantiate(ZNetScene.instance.GetPrefab(prefab), Ground(dx, dz), Quaternion.identity);
                placed.Add(go);
                Container c = go.GetComponentInChildren<Container>();
                foreach (var (item, n) in items) c.GetInventory().AddItem(ObjectDB.instance.GetItemPrefab(item), n);
                return c;
            }
            ZDOID IdOf(Container c) => c.m_nview.GetZDO().m_uid;
            const long Stranger = 424242424242L;

            Container a = Chest("piece_chest_wood", 2.5f, 0f, ("Wood", 50), ("Stone", 30));
            Container b = Chest("piece_chest_wood", 0f, 5.5f, ("Wood", 20), ("Raspberry", 10));
            Container far = Chest("piece_chest_wood", 30f, 0f, ("Coal", 10));                          // past the 20 m range
            Container priv = Chest("piece_chest_private", -4f, 0f, ("Resin", 5));                       // private, another player's
            priv.m_nview.GetZDO().Set(ZDOVars.s_creator, Stranger);
            // under another player's ward: a ward covers 32 m round it, so it stands 45 m off, its circle reaching only this chest (15 m from
            // the player); the first run (20261213-213317) put it among the others and the server rightly refused them all
            Container warded = Chest("piece_chest_wood", -15f, 0f, ("Flint", 5));
            GameObject ward = UnityEngine.Object.Instantiate(ZNetScene.instance.GetPrefab("guard_stone"), Ground(-45f, 0f), Quaternion.identity);
            placed.Add(ward);
            ward.GetComponent<ZNetView>().GetZDO().Set(ZDOVars.s_creator, Stranger);
            ward.GetComponent<ZNetView>().GetZDO().Set(ZDOVars.s_enabled, true);
            Container busy = Chest("piece_chest_wood", 0f, -5f, ("Feathers", 5));                       // in use, the way a player has it open
            busy.SetInUse(true);   // Valheim's own in-use (its owner keeps s_inUse from it; a bare ZDO write was put back to 0 in the first run)
            var ring = new List<Container>();
            for (int i = 0; i < 46; i++)                                                                  // with a and b: 48, the cap
            {
                float r = 8f + (i % 2) * 1.5f, ang = i * Mathf.PI * 2f / 46f;   // well clear of the ward's circle
                ring.Add(Chest("piece_chest_wood", r * Mathf.Cos(ang), r * Mathf.Sin(ang)));
            }
            Chest("piece_chest_wood", 0f, 17.5f, ("Copper", 1));                                         // the 49th: past the cap
            yield return Sec(1.5f);

            // ---- the button, the window, the list
            InventoryGui.instance.Show(null);
            yield return Sec(2.5f);
            UnityEngine.UI.Button button = NearbyButton.Button;
            Check(button != null && button.gameObject.activeInHierarchy && button.interactable, "NC1 the Nearby chests button is on the bag's frame, active once the server answers",
                button != null ? $"interactable {button.interactable}, server answered {NearbyClient.Answered}, on {NearbyClient.ServerOn}" : "no button");
            Vector3[] bag = new Vector3[4], btn = new Vector3[4], bag4 = new Vector3[4];
            InventoryGui.instance.m_player.GetWorldCorners(bag);
            if (button != null) ((RectTransform)button.transform).GetWorldCorners(btn);
            Check(button != null && btn[1].y <= bag[0].y + 0.5f && Clear(button, out string over), "NC2 it stands under the bag, over none of VikingOS's gilt frames and not on the item-share box",
                button != null ? $"button top {btn[1].y:0}, bag bottom {bag[0].y:0}; {(Clear(button, out string o2) ? "clear" : "over " + o2)}" : "no button");
            yield return Shot("NC1-the-button");

            NearbyWindow.Open();
            float until = Time.realtimeSinceStartup + 10f;
            while ((NearbyClient.Ids.Count < 48 || NearbyClient.Chests.Values.Count(c => c.Revision != uint.MaxValue) < 48) && Time.realtimeSinceStartup < until) yield return null;
            var ids = new HashSet<ZDOID>(NearbyClient.Ids);
            Check(ids.Count == 48, "NC3 the server lists the 48 nearest chests (the cap), the 49th left out", $"{ids.Count} listed");
            Check(ids.Contains(IdOf(a)) && ids.Contains(IdOf(b)) && !ids.Contains(IdOf(far)) && !ids.Contains(IdOf(priv)) && !ids.Contains(IdOf(warded)) && !ids.Contains(IdOf(busy)),
                "NC4 the near chests are listed; one past the range, another player's private one, one under another player's ward and one in use are not",
                $"near {ids.Contains(IdOf(a))}/{ids.Contains(IdOf(b))}, far {ids.Contains(IdOf(far))}, private {ids.Contains(IdOf(priv))}, warded {ids.Contains(IdOf(warded))}, in use {ids.Contains(IdOf(busy))}");
            yield return Sec(0.5f);
            NearbyWindow.Rebuild();
            NearbyWindow.Cell wood = NearbyWindow.Cells.FirstOrDefault(c => c.Name == "$item_wood");
            NearbyWindow.Cell berry = NearbyWindow.Cells.FirstOrDefault(c => c.Name == "$item_raspberries");
            Check(wood != null && wood.Total == 70 && NearbyWindow.GroupKeys[wood.Group] == "vos_nc_group_materials" && berry != null && NearbyWindow.GroupKeys[berry.Group] == "vos_nc_group_food",
                "NC5 one cell per kind with its total across chests, grouped by type (wood 70 in Materials, raspberries in Food)",
                $"wood {wood?.Total} in {(wood != null ? NearbyWindow.GroupKeys[wood.Group] : "-")}, raspberries in {(berry != null ? NearbyWindow.GroupKeys[berry.Group] : "-")}; {NearbyWindow.Cells.Count} cells");
            yield return Shot("NC2-the-bag");

            // ---- the timed refresh does not hitch: frame times with the bag open, 48 chests, 5 s
            var clock = new Stopwatch(); float worst = 0f; int frames = 0;
            float end = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < end) { clock.Restart(); yield return null; worst = Mathf.Max(worst, (float)clock.Elapsed.TotalMilliseconds); frames++; }
            Result("INFO", "NC frame times with the bag open (48 chests)", $"worst {worst:0.0} ms over {frames} frames");

            // ---- take: a stack of wood from the nearest chest (a), the lid up and down again
            int woodBefore = me.GetInventory().CountItems("$item_wood");
            NearbyClient.Take("$item_wood", 1, 0, false);
            until = Time.realtimeSinceStartup + 6f;
            while (NearbyClient.Busy && Time.realtimeSinceStartup < until) yield return null;
            bool lidUp = a.m_nview.GetZDO().GetInt(ZDOVars.s_inUse) == 1;
            yield return Sec(1.6f);
            int took = me.GetInventory().CountItems("$item_wood") - woodBefore;
            Check(took == 50 && a.GetInventory().CountItems("$item_wood") == 0 && b.GetInventory().CountItems("$item_wood") == 20,
                "NC6 a click takes a stack from the NEAREST chest holding it: 50 wood from the near chest, the other untouched", $"took {took}, near chest {a.GetInventory().CountItems("$item_wood")}, other {b.GetInventory().CountItems("$item_wood")}; {NearbyClient.Status}");
            Check(lidUp && a.m_nview.GetZDO().GetInt(ZDOVars.s_inUse) == 0, "NC7 the chest was in use during the move (its lid up) and closed again after about a second", $"in use during {lidUp}, after {a.m_nview.GetZDO().GetInt(ZDOVars.s_inUse)}");

            // ---- put back: the stack goes to the nearest chest already holding wood with room (b)
            ItemDrop.ItemData stack = me.GetInventory().GetAllItems().FirstOrDefault(i => i.m_shared.m_name == "$item_wood");
            int bBefore = b.GetInventory().CountItems("$item_wood");
            NearbyClient.Put(stack);
            until = Time.realtimeSinceStartup + 6f;
            while (NearbyClient.Busy && Time.realtimeSinceStartup < until) yield return null;
            yield return Sec(1.6f);
            Check(stack != null && b.GetInventory().CountItems("$item_wood") == bBefore + stack.m_stack && me.GetInventory().CountItems("$item_wood") == woodBefore,
                "NC8 a stack put back goes to the nearest chest already holding that kind, with room", $"other chest {bBefore} -> {b.GetInventory().CountItems("$item_wood")}; {NearbyClient.Status}");

            // ---- the server's own refusals (judged in this game, which is the server)
            long host = ZNet.GetUID();
            Grant gPriv = NearbyServer.Judge(host, IdOf(priv)), gFar = NearbyServer.Judge(host, IdOf(far)), gWard = NearbyServer.Judge(host, IdOf(warded)), gBusy = NearbyServer.Judge(host, IdOf(busy));
            Check(gPriv == Grant.Denied && gFar == Grant.Far && gWard == Grant.Denied && gBusy == Grant.Busy, "NC9 the server refuses each: private (Denied), past the range (Far), warded (Denied), in use (Busy)",
                $"private {gPriv}, far {gFar}, warded {gWard}, in use {gBusy}");

            // ---- the button under the container panel when a chest is open (where Backpacks shows a backpack)
            InventoryGui.instance.Show(a);   // the near chest: the bag closes a chest farther than its auto-close distance (b at 5.5 m did, first run)
            yield return Sec(1.5f);
            InventoryGui.instance.m_container.GetWorldCorners(bag);
            if (button != null) ((RectTransform)button.transform).GetWorldCorners(btn);
            Check(button != null && btn[1].y <= bag[0].y + 0.5f && Clear(button, out string over10), "NC10 with a chest (or a backpack) open, the button stands under that panel, over no frame and not on the share box",
                button != null ? $"button top {btn[1].y:0}, container panel bottom {bag[0].y:0}; {(Clear(button, out string o10) ? "clear" : "over " + o10)}" : "no button");
            yield return Shot("NC3-button-under-a-chest");
            InventoryGui.instance.Hide();
            yield return Sec(1f);
            // ---- Backpacks by Smoothbrain (the owner's note on question 8), when the rig put it in this run's own copy (run-autotest.ps1 -Backpacks)
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("org.bepinex.plugins.backpacks"))
            {
                // a backpack is whatever Backpacks' own test says it is (validateBackpack(ItemData), as the Hall of Arms adapter asks it,
                // HallOfArms/Adapters/ModAdapters.cs): its prefabs carry no "Backpack" in their names (run 20261213-215839)
                object bpPlugin = BepInEx.Bootstrap.Chainloader.PluginInfos["org.bepinex.plugins.backpacks"].Instance;
                var isPack = HarmonyLib.AccessTools.Method(bpPlugin.GetType(), "validateBackpack", new[] { typeof(ItemDrop.ItemData) });
                GameObject pack = isPack == null ? null : ObjectDB.instance.m_items.FirstOrDefault(i =>
                {
                    ItemDrop d = i != null ? i.GetComponent<ItemDrop>() : null;
                    if (d == null) return false;
                    try { return (bool)isPack.Invoke(null, new object[] { d.m_itemData }); } catch { return false; }
                });
                Check(pack != null, "NC12 Backpacks is loaded and registers a backpack item", pack != null ? pack.name : isPack == null ? "Backpacks.validateBackpack not found" : "no item Backpacks calls a backpack");
                if (pack != null)
                {
                    ItemDrop.ItemData backpack = pack.GetComponent<ItemDrop>().m_itemData.Clone();
                    backpack.m_dropPrefab = pack;
                    me.GetInventory().AddItem(backpack);
                    me.EquipItem(backpack);
                    yield return Sec(1f);
                    InventoryGui.instance.Show(null);
                    yield return Sec(2.5f);
                    bool panel = InventoryGui.instance.m_container != null && InventoryGui.instance.m_container.gameObject.activeInHierarchy;
                    if (!panel) Result("SKIP", "NC13 the button stands clear of the backpack's panel", $"NOT ASSESSED: with {pack.name} worn ({me.IsItemEquiped(backpack)}) the inventory opened no backpack panel");
                    else
                    {
                        InventoryGui.instance.m_container.GetWorldCorners(bag4);
                        if (button != null) ((RectTransform)button.transform).GetWorldCorners(btn);
                        Check(button != null && btn[1].y <= bag4[0].y + 0.5f && Clear(button, out string over13), "NC13 with a Backpacks backpack open, the button stands under its panel, over no frame and not on the share box",
                            $"{pack.name}: button top {btn[1].y:0}, backpack panel bottom {bag4[0].y:0}; {(Clear(button, out string o13) ? "clear" : "over " + o13)}");
                        yield return Shot("NC4-button-under-a-backpack");
                    }
                    InventoryGui.instance.Hide();
                    me.UnequipItem(backpack);
                    me.GetInventory().RemoveItem(backpack);
                    yield return Sec(1f);
                }
            }
            else Result("SKIP", "NC12-NC13 Backpacks by Smoothbrain", "NOT ASSESSED: Backpacks is not in this run's pack (run-autotest.ps1 -Backpacks)");

            // ---- the server's switch off: the button greyed
            bool was = ConfigManager.nearbyChests.Value;
            ConfigManager.nearbyChests.Value = false;
            InventoryGui.instance.Show(null);
            NearbyWindow.Open();
            yield return Sec(3f);
            Check(!NearbyClient.ServerOn && button != null && !button.interactable, "NC11 with the server's switch off the button is greyed and the bag lists nothing", $"server on {NearbyClient.ServerOn}, button {button?.interactable}");
            ConfigManager.nearbyChests.Value = was;
            NearbyWindow.Close();
            InventoryGui.instance.Hide();

            busy.SetInUse(false);
            foreach (GameObject go in placed) if (go != null) ZNetScene.instance.Destroy(go);
            yield return Sec(1f);
        }
    }
}
