// VOSAutoTest, two-player phase C: the nearby-chests bag against a DEDICATED server (hard rule 3, client against server). The server makes
// the chests itself, as ZDOs at the joined client's place: a good one it owns (so its own hand-over path runs), one past the range, another
// player's private one, and one under another player's ward. The client then sees what the server lists FOR IT (the real RPC), asks to
// move with each forbidden one and is refused by the server, and takes the good one's wood: the server's own copy of the chest shows it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BarrkUI.Chests;
using UnityEngine;

namespace VOSAutoTest
{
    public partial class AutoTest
    {
        const long ChestStranger = 535353535353L;
        static readonly List<ZDO> serverChests = new List<ZDO>();

        // ---- on the server: "chests make", "chest <id>", "chests clear"
        static string ServerChestCommand(string cmd, long sender)
        {
            if (cmd == "chests make")
            {
                ZDO me = PlayerZdoOf(sender);
                if (me == null) return "chests: no player ZDO for this sender";
                Vector3 at = me.GetPosition();
                ZDO Make(string prefab, float dx, float dz, string item, int n, long creator)
                {
                    Vector3 p = at + new Vector3(dx, 0f, dz);
                    ZDO z = ZDOMan.instance.CreateNewZDO(p, prefab.GetStableHashCode());
                    z.SetPrefab(prefab.GetStableHashCode());
                    z.Persistent = true;
                    z.SetOwner(ZDOMan.GetSessionID());   // the server's own: no game simulates it, so the server hands it over
                    if (creator != 0L) z.Set(ZDOVars.s_creator, creator);
                    if (item != null)
                    {
                        var inv = new Inventory("", null, 5, 2);
                        inv.AddItem(ObjectDB.instance.GetItemPrefab(item), n);
                        var pkg = new ZPackage();
                        inv.Save(pkg);
                        z.Set(ZDOVars.s_items, pkg.GetArray());
                    }
                    serverChests.Add(z);
                    return z;
                }
                ZDO good = Make("piece_chest_wood", 3f, 0f, "Wood", 30, 0L);
                ZDO far = Make("piece_chest_wood", 30f, 0f, "Coal", 10, 0L);
                ZDO priv = Make("piece_chest_private", -4f, 0f, "Resin", 5, ChestStranger);
                // a ward covers 32 m: it stands 45 m off, its circle reaching only the warded chest (as phase NC, after its first run)
                ZDO ward = Make("guard_stone", -45f, 0f, null, 0, ChestStranger);
                ward.Set(ZDOVars.s_enabled, true);
                ZDO warded = Make("piece_chest_wood", -15f, 0f, "Flint", 5, 0L);
                return $"chests: good {Id(good)} far {Id(far)} private {Id(priv)} warded {Id(warded)}";
            }
            if (cmd.StartsWith("chest "))
            {
                ZDO z = ZDOMan.instance.GetZDO(ParseId(cmd.Substring(6)));
                if (z == null) return "chest: none";
                var inv = new Inventory("", null, 5, 2);
                byte[] b = z.GetByteArray(ZDOVars.s_items);
                if (b != null) inv.Load(new ZPackage(b));
                return $"chest: wood {inv.CountItems("$item_wood")} owner {(z.GetOwner() == ZDOMan.GetSessionID() ? "server" : z.GetOwner().ToString())} inuse {z.GetInt(ZDOVars.s_inUse)}";
            }
            if (cmd == "chests clear")
            {
                foreach (ZDO z in serverChests) if (z != null && z.IsValid()) ZDOMan.instance.DestroyZDO(z);
                int n = serverChests.Count; serverChests.Clear();
                return $"chests: cleared {n}";
            }
            return null;
        }

        static string Id(ZDO z) => $"{z.m_uid.UserID}:{z.m_uid.ID}";
        static ZDOID ParseId(string s) { string[] p = s.Trim().Split(':'); return new ZDOID(long.Parse(p[0]), uint.Parse(p[1])); }
        static ZDOID IdIn(string reply, string name)
        {
            var m = System.Text.RegularExpressions.Regex.Match(reply ?? "", name + @" (-?\d+:\d+)");
            return m.Success ? ParseId(m.Groups[1].Value) : ZDOID.None;
        }

        // ---- on the client
        IEnumerator MpChests()
        {
            yield return Ask("chests make");
            ZDOID good = IdIn(mpReply, "good"), far = IdIn(mpReply, "far"), priv = IdIn(mpReply, "private"), warded = IdIn(mpReply, "warded");
            Check(!good.IsNone() && !far.IsNone() && !priv.IsNone() && !warded.IsNone(), "C1 the server makes the test chests at the client's place", mpReply);
            if (good.IsNone()) yield break;
            yield return Sec(3f);   // the ZDOs reach the client and its game instantiates them

            InventoryGui.instance.Show(null);
            NearbyWindow.Open();
            float until = Time.realtimeSinceStartup + 10f;
            while (!NearbyClient.Ids.Contains(good) && Time.realtimeSinceStartup < until) yield return null;
            var ids = new HashSet<ZDOID>(NearbyClient.Ids);
            Check(ids.Contains(good) && !ids.Contains(far) && !ids.Contains(priv) && !ids.Contains(warded),
                "C2 the dedicated server lists, for the joined client, the good chest and not the one past the range, another player's private one or the warded one",
                $"good {ids.Contains(good)}, far {ids.Contains(far)}, private {ids.Contains(priv)}, warded {ids.Contains(warded)}; {ids.Count} listed");

            // a client that asks anyway, through the real grant RPC: the server refuses each
            foreach (var (id, want, what) in new[] { (far, "vos_nc_refused_far", "past the range"), (priv, "vos_nc_refused_denied", "private"), (warded, "vos_nc_refused_denied", "warded") })
            {
                int refusedBefore = NearbyClient.Refused;
                NearbyClient.Start(id, c => "MOVED: must not happen");
                until = Time.realtimeSinceStartup + 8f;
                while (NearbyClient.Busy && Time.realtimeSinceStartup < until) yield return null;
                Check(NearbyClient.Refused == refusedBefore + 1 && NearbyClient.Status == VosText(want), $"C3 the server refuses a joined client's ask for the chest {what}", NearbyClient.Status);
            }

            // a good ask moves the stack: the server hands its own chest over, the client takes the wood, the server's copy shows it
            int woodBefore = Player.m_localPlayer.GetInventory().CountItems("$item_wood");
            NearbyClient.Take("$item_wood", 1, 0, false);
            until = Time.realtimeSinceStartup + 10f;
            while (NearbyClient.Busy && Time.realtimeSinceStartup < until) yield return null;
            yield return Sec(3f);
            int took = Player.m_localPlayer.GetInventory().CountItems("$item_wood") - woodBefore;
            yield return Ask("chest " + good.UserID + ":" + good.ID);
            Check(took == 30 && Field(mpReply, "wood") == 0 && Field(mpReply, "inuse") == 0,
                "C4 a good ask moves the stack: the client has the 30 wood, the server's own copy of the chest has none and is closed again",
                $"took {took}; server: {mpReply}; {NearbyClient.Status}");

            NearbyWindow.Close();
            InventoryGui.instance.Hide();
            yield return Ask("chests clear");
        }

        static string VosText(string key) => BarrkUI.VosText.L(key);
    }
}
