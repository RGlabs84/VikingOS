// VikingOS's NEARBY-CHESTS BAG, the client's half and the four RPCs (0.13.0). The server's half and the design: NearbyServer.cs.
//
//   VikingOS_NearbyList     client -> server: which chests may I use now?   reply VikingOS_NearbyListed (ZPackage: on, range, ids)
//   VikingOS_NearbyGrant    client -> server: may I move with this chest?   reply VikingOS_NearbyGranted (seq, Grant)
// All four are in ChatSenderGate's guarded set: the server drops a packet whose claimed sender is not its own connection.
//
// THE TIMED REFRESH THAT DOES NOT HITCH (the owner's note on question 1): while the bag is open the list is asked for every 2 s; a chest's
// contents are read from its synced ZDO (its "items" blob, the way Container.Load reads it), at most 3 chests a frame, and only when the
// chest's data revision changed since it was read; the grid is rebuilt only when something read changed. Nothing is read with the bag shut.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BarrkUI.Configuration;
using HarmonyLib;
using UnityEngine;

namespace BarrkUI.Chests
{
    internal static class NearbyClient
    {
        internal const string RpcList = "VikingOS_NearbyList", RpcListed = "VikingOS_NearbyListed", RpcGrant = "VikingOS_NearbyGrant", RpcGranted = "VikingOS_NearbyGranted";
        private const float ListEvery = 2f, AnswerWithin = 4f, OwnWithin = 4f, LidOpen = 1f;
        private const int ReadsPerFrame = 3;

        // ---- what the server said
        internal static bool Answered, ServerOn;
        internal static float ServerRange;
        internal static readonly List<ZDOID> Ids = new List<ZDOID>();
        private static float _askedAt = -99f, _answeredAt = -99f;

        // ---- what the chests hold (read from their ZDOs)
        internal sealed class Chest { internal ZDOID Id; internal uint Revision = uint.MaxValue; internal float Distance; internal List<ItemDrop.ItemData> Items = new List<ItemDrop.ItemData>(); internal int Width, Height; }
        internal static readonly Dictionary<ZDOID, Chest> Chests = new Dictionary<ZDOID, Chest>();
        internal static int Version;   // bumped when anything read changed: the window rebuilds its grid only then

        // ---- the move in flight (one at a time)
        internal static string Status = "";
        internal static bool Busy;
        private static int _seq;
        private static Action<Container> _pendingMove;
        private static ZDOID _pendingId = ZDOID.None;
        private static float _pendingSince;
        internal static int Moves, Refused;   // for the client test

        private static void Log(string s) => Plugin.Log.LogInfo("[nearby chests] " + s);

        internal static void Reset() { Answered = false; ServerOn = false; Ids.Clear(); Chests.Clear(); Version++; Busy = false; _pendingMove = null; Status = ""; }

        // ================================================================ RPCs
        [HarmonyPatch(typeof(ZNet), "Awake")]
        internal static class RegisterPatch
        {
            private static void Postfix()
            {
                try
                {
                    Reset();
                    ZRoutedRpc.instance.Register(RpcList, OnServerList);
                    ZRoutedRpc.instance.Register<ZPackage>(RpcListed, OnListed);
                    ZRoutedRpc.instance.Register<ZDOID, int>(RpcGrant, OnServerGrant);
                    ZRoutedRpc.instance.Register<int, int>(RpcGranted, OnGranted);
                }
                catch (Exception e) { Plugin.Log.LogError("[nearby chests] registering: " + e); }
            }
        }

        // ---- on the server
        private static void OnServerList(long sender)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
            var pkg = new ZPackage();
            bool on = NearbyServer.On;
            pkg.Write(on);
            pkg.Write(NearbyServer.Range);
            List<ZDO> allowed = on && NearbyServer.Who(sender, out Vector3 at, out long playerId) ? NearbyServer.Allowed(at, playerId) : new List<ZDO>();
            pkg.Write(allowed.Count);
            foreach (ZDO z in allowed) pkg.Write(z.m_uid);
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcListed, pkg);
        }

        private static void OnServerGrant(long sender, ZDOID id, int seq)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
            Grant g;
            try { g = NearbyServer.Judge(sender, id); }
            catch (Exception e) { Plugin.Log.LogWarning("[nearby chests] judging: " + e.Message); g = Grant.Denied; }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcGranted, seq, (int)g);
        }

        // ---- on the client
        private static void OnListed(long sender, ZPackage pkg)
        {
            if (ZNet.instance == null || sender != ZRoutedRpc.instance.GetServerPeerID() && sender != ZNet.GetUID()) return;
            Answered = true; _answeredAt = Time.realtimeSinceStartup;
            ServerOn = pkg.ReadBool();
            ServerRange = pkg.ReadSingle();
            int n = Mathf.Clamp(pkg.ReadInt(), 0, NearbyServer.Cap);
            Ids.Clear();
            for (int i = 0; i < n; i++) Ids.Add(pkg.ReadZDOID());
            foreach (ZDOID gone in Chests.Keys.Where(k => !Ids.Contains(k)).ToList()) { Chests.Remove(gone); Version++; }
        }

        // ================================================================ the timed refresh (called every frame while the bag is open)
        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (ZRoutedRpc.instance == null || Player.m_localPlayer == null) return;
            if (now - _askedAt >= ListEvery) { _askedAt = now; ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), RpcList); }
            if (!Answered && now - _askedAt > AnswerWithin && _answeredAt < 0f) Status = VosText.L("vos_nc_no_server");
            int reads = 0;
            Vector3 me = Player.m_localPlayer.transform.position;
            foreach (ZDOID id in Ids)
            {
                ZDO zdo = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(id) : null;
                if (zdo == null) continue;
                if (!Chests.TryGetValue(id, out Chest c)) { c = new Chest { Id = id }; Chests[id] = c; }
                c.Distance = (zdo.GetPosition() - me).magnitude;
                if (c.Revision == zdo.DataRevision || reads >= ReadsPerFrame) continue;
                reads++;
                Read(zdo, c);
                Version++;
            }
            if (Busy && _pendingMove != null && now - _pendingSince > OwnWithin + AnswerWithin) Finish(VosText.L("vos_nc_no_answer"), false);
        }

        // the way Container.Load reads a chest (decompile 1.0.32 Container.cs:482-498), into a throwaway Inventory of the chest's size
        private static void Read(ZDO zdo, Chest c)
        {
            c.Revision = zdo.DataRevision;
            Container template = NearbyServer.ChestTemplate(zdo.GetPrefab());
            c.Width = template != null ? template.m_width : 8; c.Height = template != null ? template.m_height : 4;
            byte[] bytes = zdo.GetByteArray(ZDOVars.s_items);
            var inv = new Inventory("", null, c.Width, c.Height);
            if (bytes != null) { try { inv.Load(new ZPackage(bytes)); } catch (Exception e) { Log($"could not read {zdo.m_uid}: {e.Message}"); } }
            c.Items = inv.GetAllItems().ToList();
        }

        // ================================================================ the move: ask the server, own the chest, open, move, close
        internal static bool CanMove => !Busy && Answered && ServerOn;

        // take: from the nearest chest holding this kind, up to one stack (or 1)
        internal static void Take(string name, int quality, int variant, bool one)
        {
            if (!CanMove || Player.m_localPlayer == null) return;
            Chest from = Chests.Values.Where(c => Ids.Contains(c.Id) && c.Items.Any(i => Same(i, name, quality, variant))).OrderBy(c => c.Distance).FirstOrDefault();
            if (from == null) { Status = VosText.L("vos_nc_gone"); return; }
            ItemDrop.ItemData sample = from.Items.First(i => Same(i, name, quality, variant));
            if (!Player.m_localPlayer.GetInventory().CanAddItem(sample, 1)) { Status = VosText.L("vos_nc_full_you"); return; }
            Start(from.Id, chest =>
            {
                Inventory src = chest.GetInventory(), dst = Player.m_localPlayer.GetInventory();
                ItemDrop.ItemData item = src.GetAllItems().Where(i => Same(i, name, quality, variant)).OrderByDescending(i => i.m_stack).FirstOrDefault();
                if (item == null) return VosText.L("vos_nc_gone");
                int want = one ? 1 : Mathf.Min(item.m_stack, item.m_shared.m_maxStackSize);
                while (want > 0 && !dst.CanAddItem(item, want)) want--;
                if (want <= 0) return VosText.L("vos_nc_full_you");
                ItemDrop.ItemData copy = item.Clone();
                copy.m_stack = want;
                // the order that cannot duplicate or lose: room was checked, so take it out, then put it in
                if (!src.RemoveItem(item, want)) return VosText.L("vos_nc_gone");
                if (!dst.AddItem(copy)) { src.AddItem(copy); return VosText.L("vos_nc_full_you"); }
                return VosText.L("vos_nc_took", want, Localization.instance.Localize(copy.m_shared.m_name));
            });
        }

        // put back: to the nearest allowed chest already holding this kind with room, else the nearest with room
        internal static void Put(ItemDrop.ItemData item)
        {
            if (!CanMove || item == null || Player.m_localPlayer == null) return;
            Inventory mine = Player.m_localPlayer.GetInventory();
            if (!mine.ContainsItem(item)) return;
            if (Player.m_localPlayer.IsItemEquiped(item)) { Status = VosText.L("vos_nc_equipped"); return; }
            Chest to = Chests.Values.Where(c => Ids.Contains(c.Id) && c.Items.Any(i => i.m_shared.m_name == item.m_shared.m_name) && Room(c, item)).OrderBy(c => c.Distance).FirstOrDefault()
                    ?? Chests.Values.Where(c => Ids.Contains(c.Id) && Room(c, item)).OrderBy(c => c.Distance).FirstOrDefault();
            if (to == null) { Status = VosText.L("vos_nc_full_chests"); return; }
            Start(to.Id, chest =>
            {
                Inventory dst = chest.GetInventory();
                if (!mine.ContainsItem(item)) return VosText.L("vos_nc_gone");
                int n = item.m_stack;
                if (!dst.CanAddItem(item, n)) return VosText.L("vos_nc_full_chests");
                ItemDrop.ItemData copy = item.Clone();
                if (!mine.RemoveItem(item, n)) return VosText.L("vos_nc_gone");
                if (!dst.AddItem(copy)) { mine.AddItem(copy); return VosText.L("vos_nc_full_chests"); }
                return VosText.L("vos_nc_put", n, Localization.instance.Localize(copy.m_shared.m_name));
            });
        }

        private static bool Room(Chest c, ItemDrop.ItemData item)
        {
            var inv = new Inventory("", null, c.Width, c.Height);
            foreach (ItemDrop.ItemData i in c.Items) inv.AddItem(i.Clone(), i.m_stack, i.m_gridPos.x, i.m_gridPos.y);
            return inv.CanAddItem(item, item.m_stack);
        }

        internal static bool Same(ItemDrop.ItemData i, string name, int quality, int variant) => i.m_shared.m_name == name && i.m_quality == quality && i.m_variant == variant;

        private static void Start(ZDOID id, Func<Container, string> move)
        {
            Busy = true; _pendingId = id; _pendingSince = Time.realtimeSinceStartup;
            int seq = ++_seq;
            _pendingMove = chest =>
            {
                string said;
                try { said = move(chest); }
                catch (Exception e) { said = VosText.L("vos_nc_failed"); Plugin.Log.LogWarning("[nearby chests] the move: " + e); }
                Plugin.Instance.StartCoroutine(CloseLater(chest));   // the lid stays up about a second
                Finish(said, true);
            };
            _waitSeq = seq;
            Status = VosText.L("vos_nc_opening");
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), RpcGrant, id, seq);
        }

        private static int _waitSeq;

        private static void OnGranted(long sender, int seq, int grant)
        {
            if (seq != _waitSeq || _pendingMove == null) return;
            var g = (Grant)grant;
            switch (g)
            {
                case Grant.Handed:
                case Grant.Yours:
                    Plugin.Instance.StartCoroutine(WhenOwned(_pendingId));
                    break;
                case Grant.Owner:
                    // a live game owns it: vanilla's own request, answered by that game (in use, privacy); OpenResponsePatch catches the reply
                    Container c = Find(_pendingId);
                    if (c == null) { Finish(VosText.L("vos_nc_gone"), false); return; }
                    c.m_nview.InvokeRPC("RPC_RequestOpen", Game.instance.GetPlayerProfile().GetPlayerID());
                    break;
                default:
                    Finish(VosText.L("vos_nc_refused_" + g.ToString().ToLowerInvariant()), false);
                    Refused++;
                    break;
            }
        }

        private static IEnumerator WhenOwned(ZDOID id)
        {
            float until = Time.realtimeSinceStartup + OwnWithin;
            Container c = null;
            while (Time.realtimeSinceStartup < until)
            {
                c = Find(id);
                if (c != null && c.m_nview != null && c.m_nview.IsValid() && c.m_nview.IsOwner()) break;
                c = null;
                yield return null;
            }
            if (c == null) { Finish(VosText.L("vos_nc_no_answer"), false); yield break; }
            Run(c);
        }

        // the chest's latest contents loaded (a chest in use loads nothing new), the lid up, then the move
        private static void Run(Container c)
        {
            Action<Container> move = _pendingMove;
            if (move == null) return;
            _pendingMove = null;
            c.Load();
            c.SetInUse(true);
            move(c);
        }

        private static IEnumerator CloseLater(Container c)
        {
            yield return new WaitForSecondsRealtime(LidOpen);
            if (c != null && c.m_nview != null && c.m_nview.IsValid()) c.SetInUse(false);
        }

        private static void Finish(string said, bool moved)
        {
            Status = said ?? "";
            Busy = false; _pendingMove = null; _pendingId = ZDOID.None;
            if (moved) { Moves++; _askedAt = -99f; }   // a fresh list at once: the counts show the move
            Log(said);
        }

        internal static Container Find(ZDOID id)
        {
            GameObject go = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(id) : null;
            return go != null ? go.GetComponentInChildren<Container>() : null;
        }

        // the vanilla open's reply to OUR request: the move, never the chest window
        [HarmonyPatch(typeof(Container), "RPC_OpenResponse")]
        internal static class OpenResponsePatch
        {
            private static bool Prefix(Container __instance, bool granted)
            {
                if (_pendingMove == null || __instance == null || __instance.m_nview == null || __instance.m_nview.GetZDO() == null || __instance.m_nview.GetZDO().m_uid != _pendingId) return true;
                if (granted) Run(__instance);
                else { Finish(VosText.L("vos_nc_refused_busy"), false); Refused++; }
                return false;
            }
        }
    }
}
