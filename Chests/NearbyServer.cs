// VikingOS's NEARBY-CHESTS BAG, the server's half (0.13.0), from the owner's ten answers on the nearby-chests page (2026-12-13):
// one chest at a time, opened for about a second ("A but must have a timed refresh that doesnt hitch"); take and put back; 20 m by
// default, at most 40 m; chests only (no carts, no ship holds); Valheim's own ward rule; grouped by type; the 48 nearest chests; a button
// on the bag's frame ("A but must factor in Backpacks by Smoothbrain"); greyed when the server has it off; side by side with Wonderland.
//
// HARD RULE 3: the SERVER decides which chests a player may use: from the player's character as the server has it (a dedicated server
// holds no Player: the character's ZDO, SharedNet.ConnectedCharacters), each chest's privacy and the wards (SharedNet.ContainerAccess and
// WardAccess, shared with Wonderland in libs-Tools), whether it is in use, and the 48 nearest within the server's range. The client's own
// list is only what the server sent. HARD RULE 4: the switch and the range are server-owned (ServerSync).
//
// THE MOVE: vanilla's own open hand-over, as Wonderland's ALICE companion does it (Subsystems/Companion/CompanionContainers.cs). The owner
// of a chest's ZDO answers Container.RPC_RequestOpen (decompile 1.0.32 Container.cs:310-333: in use? CheckAccess? then ForceSendZDO +
// SetOwner + RPC_OpenResponse(true)). When a live game owns the chest, the client asks it the vanilla way (Owner). When nobody can answer
// (no owner, the server, or a game far away), the server does what the owner would, after its own checks (Handed). Either way the client
// then owns the chest for the move, sets it in use (the lid opens; Wonderland and every vanilla game treat it as busy), moves, saves and
// closes it about a second later.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BarrkUI.Configuration;
using SharedNet;
using UnityEngine;

namespace BarrkUI.Chests
{
    internal enum Grant { Handed = 0, Owner = 1, Yours = 2, Denied = 3, Busy = 4, Far = 5, Off = 6, Gone = 7 }

    internal static class NearbyServer
    {
        internal const int Cap = 48;
        internal const float MaxRange = 40f;

        internal static float Range => Mathf.Clamp(ConfigManager.nearbyChestsRange != null ? ConfigManager.nearbyChestsRange.Value : 20f, 2f, MaxRange);
        internal static bool On => ConfigManager.nearbyChests == null || ConfigManager.nearbyChests.Value;

        private static readonly List<ZDO> Buffer = new List<ZDO>();

        // who asked, as the SERVER knows them: the host's own player (single-player, or a listen server's host) or a peer's character ZDO
        internal static bool Who(long sender, out Vector3 at, out long playerId)
        {
            at = Vector3.zero; playerId = 0L;
            if (sender == ZNet.GetUID() && Player.m_localPlayer != null && Game.instance != null)
            {
                at = Player.m_localPlayer.transform.position;
                playerId = Game.instance.GetPlayerProfile().GetPlayerID();
                return true;
            }
            if (!ConnectedCharacters.TryGet(sender, out ConnectedCharacter c)) return false;
            at = c.Position; playerId = c.PlayerId;
            return playerId != 0L;
        }

        // the prefab's own chest: a Container on the piece itself (never a child: that is a ship's hold), and not a cart or a tombstone
        private static readonly Dictionary<int, Container> Chests = new Dictionary<int, Container>();
        internal static Container ChestTemplate(int prefabHash)
        {
            if (Chests.TryGetValue(prefabHash, out Container had)) return had;
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefabHash) : null;
            Container c = prefab != null ? prefab.GetComponent<Container>() : null;
            if (c != null && (prefab.GetComponent<Piece>() == null || prefab.GetComponent<Vagon>() != null || prefab.GetComponentInChildren<Ship>(true) != null
                              || prefab.GetComponent<TombStone>() != null)) c = null;
            Chests[prefabHash] = c;
            return c;
        }

        // Wonderland's "busy" (its own hand-overs in flight), read softly: VikingOS does not need Wonderland
        private static MethodInfo _wonderlandBusy;
        private static bool _wonderlandLooked;
        private static bool WonderlandBusy(ZDO zdo)
        {
            if (!_wonderlandLooked)
            {
                _wonderlandLooked = true;
                _wonderlandBusy = Type.GetType("Wonderland.Core.Data.ZdoInventoryIO, Wonderland")?.GetMethod("IsBusy", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(ZDO) }, null);
                if (_wonderlandBusy != null) Plugin.Log.LogInfo("[nearby chests] Wonderland is here: a chest it has busy is skipped");
            }
            try { return _wonderlandBusy != null && (bool)_wonderlandBusy.Invoke(null, new object[] { zdo }); }
            catch { return false; }
        }

        internal static bool Busy(ZDO zdo) => zdo.GetInt(ZDOVars.s_inUse) == 1 || WonderlandBusy(zdo);

        // the chests this player may use now: nearest first, at most Cap
        internal static List<ZDO> Allowed(Vector3 at, long playerId)
        {
            var found = new List<KeyValuePair<float, ZDO>>();
            float range = Range;
            WardAccess.WardSet wards = WardAccess.Around(at, range);
            foreach (ZDO zdo in ZdoNear.FindNear(at, range, Buffer))
            {
                Container template = ChestTemplate(zdo.GetPrefab());
                if (template == null || Busy(zdo) || !ContainerAccess.Allows(zdo, template, playerId, wards)) continue;
                found.Add(new KeyValuePair<float, ZDO>((zdo.GetPosition() - at).sqrMagnitude, zdo));
            }
            return found.OrderBy(k => k.Key).Take(Cap).Select(k => k.Value).ToList();
        }

        internal static Grant Judge(long sender, ZDOID id)
        {
            if (!On) return Grant.Off;
            if (!Who(sender, out Vector3 at, out long playerId)) return Grant.Denied;
            ZDO zdo = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(id) : null;
            if (zdo == null || !zdo.IsValid()) return Grant.Gone;
            Container template = ChestTemplate(zdo.GetPrefab());
            if (template == null) return Grant.Denied;
            if ((zdo.GetPosition() - at).magnitude > Range) return Grant.Far;
            if (Busy(zdo)) return Grant.Busy;
            if (!ContainerAccess.Allows(zdo, template, playerId)) return Grant.Denied;
            if (!Allowed(at, playerId).Any(z => z.m_uid == id)) return Grant.Far;   // past the 48 nearest

            long owner = zdo.GetOwner();
            if (owner == sender) return Grant.Yours;
            if (owner != 0L && Simulates(owner, zdo.GetPosition())) return Grant.Owner;   // a live game owns it: it answers the vanilla way
            // nobody can answer: hand it over the way the owner would (Container.RPC_RequestOpen), Wonderland told first if it is here
            WonderlandHandover(zdo.m_uid, sender);
            ZDOMan.instance.ForceSendZDO(sender, zdo.m_uid);
            zdo.SetOwner(sender);
            return Grant.Handed;
        }

        // does that game simulate the chest's place (it has its Container and answers RPC_RequestOpen)?
        private static bool Simulates(long owner, Vector3 at)
        {
            if (owner == ZNet.GetUID()) return Player.m_localPlayer != null && (Player.m_localPlayer.transform.position - at).magnitude < 96f;
            return ConnectedCharacters.TryGet(owner, out ConnectedCharacter c) && (c.Position - at).magnitude < 96f;
        }

        private static MethodInfo _wonderlandHandover;
        private static void WonderlandHandover(ZDOID id, long peer)
        {
            try
            {
                _wonderlandHandover ??= Type.GetType("Wonderland.Core.Data.ZdoInventoryIO, Wonderland")?.GetMethod("BeginHandover", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                _wonderlandHandover?.Invoke(null, new object[] { id, peer });
            }
            catch { }
        }
    }
}
