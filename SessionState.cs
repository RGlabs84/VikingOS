using System;
using BepInEx.Logging;
using HarmonyLib;
using SharedUI;

namespace BarrkUI
{
    // "Is there actually a world with a player in it right now?"
    //
    // A BepInEx plugin's Awake runs in the START scene. ZNet, ZRoutedRpc, ObjectDB, Player and Chat do not
    // exist yet, and Update/OnGUI keep running the whole time you sit in the main menu - so every entry
    // point this mod owns can and will be called with none of them present. Worse, they all come back as
    // DIFFERENT instances on the next world join (see ItemShareRpc.RegisterPatch for the ZRoutedRpc case),
    // so anything cached across that boundary is stale rather than merely absent.
    //
    // Readiness is deliberately COMPUTED from the live objects rather than tracked with a bool set by a
    // "world loaded" event. A tracked flag has to be correct on every path that could ever change it -
    // including disconnects, failed joins, logout-to-menu and character switches - and is wrong forever the
    // first time one is missed. These checks cannot desync because there is nothing to keep in sync.
    //
    // The patches below exist only for the thing a computed property genuinely cannot do: TEAR DOWN
    // per-session state when a world ends.
    internal static class SessionState
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("VikingOS.Session");

        // Networking is up: routed RPCs can be registered and sent.
        public static bool NetworkReady =>
            ZNet.instance != null && ZRoutedRpc.instance != null;

        // The local player exists AND has been assigned a character id. LocalPlayerCharacterID is
        // m_characterID (decompile 66879) and stays ZDOID.None - UserID 0 - until the player has actually
        // spawned, so minting anything keyed off it before this point collides across every player.
        public static bool PlayerReady =>
            NetworkReady
            && Player.m_localPlayer != null
            && ZNet.instance.LocalPlayerCharacterID != ZDOID.None;

        // Item/prefab data is loaded. ObjectDB exists in the main menu too (for the character preview), so
        // the instance check alone is not enough - m_items being populated is what distinguishes a real
        // world's database from the menu's.
        public static bool ContentReady =>
            ObjectDB.instance != null && ObjectDB.instance.m_items != null && ObjectDB.instance.m_items.Count > 0;

        // The full gate: everything this mod touches is live. Cheap enough to call per frame.
        public static bool IsLive => PlayerReady && ContentReady;

        // Incremented on every teardown, so per-session work can ask "have I already done this for THIS
        // world?" without keeping a bool that has to be cleared correctly on every exit path. The layout
        // engine uses it to re-run element discovery once per world - the UI objects are rebuilt on a join,
        // and other mods may have added panels since the last one.
        public static int SessionId { get; private set; }

        // Describes exactly which gate is closed - for the debug overlay and the status command, where
        // "nothing is happening" needs to become "and here is why".
        public static string Describe()
        {
            if (ZNet.instance == null) return "no ZNet (main menu / not connected)";
            if (ZRoutedRpc.instance == null) return "no ZRoutedRpc";
            if (Player.m_localPlayer == null) return "no local player yet (still loading in)";
            if (ZNet.instance.LocalPlayerCharacterID == ZDOID.None) return "local player has no character id yet";
            if (!ContentReady) return "ObjectDB not populated yet";
            return "live";
        }

        // ---- lifecycle ---------------------------------------------------------------------------------

        [HarmonyPatch]
        internal static class LifecyclePatch
        {
            // Player.SetLocalPlayer assigns m_localPlayer (15941-15951) and is the moment "loading in"
            // becomes "playing". Nothing is initialised here - readiness is computed - but it is the right
            // place to say so once, rather than logging it from a per-frame path.
            [HarmonyPatch(typeof(Player), nameof(Player.SetLocalPlayer))]
            [HarmonyPostfix]
            private static void Player_SetLocalPlayer_Postfix()
            {
                try
                {
                    Diagnostics.Trace(() => $"local player is live; session state: {Describe()}.");

                    // The server's chat switch is latched HERE and only here: ServerSync delivers the
                    // server's config on peer connect, which is long before a player spawns, so this is
                    // the first moment the value is certainly the server's rather than this client's own
                    // default - and the last moment before anything can read it.
                    ChatOverhaul.ChatFeatures.LatchForSession();

                    // Chat ownership is only settled once a world is up: KG Chat installs from a synced
                    // config callback on connect, so this is the first point at which "did we actually keep
                    // the vanilla chat window" has a real answer.
                    Compat.KgChatOverride.VerifyOutcome();

                    // Anything the server is still holding for us - a trade we disconnected in the middle
                    // of, or one that timed out and was refunded - is asked for here. It has to be AFTER
                    // the player exists, because the answer arrives as items that need an inventory to go
                    // into, and this is the first frame there is one.
                    Trading.TradeRpc.ClaimPending();
                }
                catch (Exception ex)
                {
                    Log.LogError($"SetLocalPlayer postfix failed (non-fatal). Reason: {ex}");
                }
            }

            // Both teardown paths are patched because they are not the same event and neither implies the
            // other: Game.Logout is a deliberate exit to the menu, ZNet.Shutdown also covers a dropped
            // connection or a failed join. Reset is idempotent, so being called twice costs nothing and
            // being called by only one of them is still correct.
            [HarmonyPatch(typeof(Game), nameof(Game.Logout))]
            [HarmonyPrefix]
            private static void Game_Logout_Prefix() => Reset("logout");

            [HarmonyPatch(typeof(ZNet), nameof(ZNet.Shutdown))]
            [HarmonyPrefix]
            private static void ZNet_Shutdown_Prefix() => Reset("network shutdown");
        }

        // Drops everything that belongs to the world we are leaving. Anything NOT cleared here is a leak
        // into the next session - and because Valheim reuses the process, "next session" can be a
        // different server with different players, different mods and a different ObjectDB.
        public static void Reset(string reason)
        {
            try
            {
                // First, so that even if the teardown below throws, the next world still re-discovers its
                // UI rather than reusing handles into a destroyed one.
                SessionId++;

                int cached = ChatOverhaul.ItemShareCache.Count;

                // Share entries hold resolved names, tooltips and Sprites belonging to the ObjectDB that is
                // about to be torn down - keeping them would show the next world stale text and destroyed
                // textures.
                ChatOverhaul.ItemShareCache.Clear();

                // Shared GIFs: the addresses cached for the chat lines, any pictures still in memory, and
                // anything half-searched. Nothing here belongs to the next world.
                ChatOverhaul.GifShareCache.Clear();
                ChatOverhaul.GifMedia.Clear();
                ChatOverhaul.GifSearch.Reset();
                ChatOverhaul.GifPeek.Clear();
                ChatOverhaul.GifShareRpc.ResetSession();

                // The baked icon atlas resolves prefab+variant against the same ObjectDB - a different
                // world's mod list can put different art under the same name.
                ChatOverhaul.ItemIconSprites.Clear();

                // Transient drag tracking must not survive: it holds an ItemDrop.ItemData from an inventory
                // that no longer exists, and a half-finished drag would otherwise complete into the next
                // session.
                ChatOverhaul.ChatOverhaulWindow.ResetSession();

                // The frame caches the panel backgrounds' RectTransforms, which belong to the scene being
                // torn down.
                UI.PanelFrame.ResetSession();

                // The chat switch is the NEXT server's to set, and the next server may be a different one.
                ChatOverhaul.ChatFeatures.ResetSession();

                // The reply target is one player on one server; carrying it across would aim /r at a uid
                // that now belongs to somebody else entirely.
                ChatOverhaul.WhisperRpc.ResetSession();

                // A trade in progress cannot survive leaving the world, and must not appear to. Note what
                // this does NOT do: it does not cancel anything on the server. Items already deposited stay
                // in escrow and are claimed on the next join - that is the whole point of putting them
                // there, and clearing local state is exactly what a disconnect looks like from here.
                Trading.TradeRpc.ResetSession();
                Trading.TradeWindow.ResetSession();

                // The quest windows hand the quest UI back to VALtimaOnline and let go of the cursor and the input they held.
                Quests.QuestWindows.ResetSession();

                // Restore skinned paperdoll elements and reset minimap interaction/moongate session pins
                Skin.PaperdollSkin.Restore();
                Skin.MinimapSkin.ResetSession();
                Skin.MoongatePins.ResetSession();

                // Critical: a cursor request left standing outlives the window that made it, and UIFocus
                // replaces GameCamera.UpdateMouseCapture for as long as ANY request is registered - so a
                // logout while chat was focused would leave the cursor unlocked in the main menu and in
                // every world joined afterwards, with nothing on screen to explain it.
                UIFocus.SetWantsCursor(ChatOverhaul.ChatOverhaulWindow.WindowId, false);
                UIFocus.SetHasTextFocus(ChatOverhaul.ChatOverhaulWindow.WindowId, false);

                // And the same for the input token added in 0.9.4. A standing BlocksGameInput is worse than
                // a standing cursor request: it leaves the next world unable to move, attack or turn, with
                // nothing on screen at all.
                UIFocus.SetBlocksGameInput(ChatOverhaul.ChatOverhaulWindow.WindowId, false);

                Diagnostics.Trace(() => $"session reset ({reason}); dropped {cached} cached item share(s).");
            }
            catch (Exception ex)
            {
                Log.LogError($"Session reset failed after {reason} - state may leak into the next world. Reason: {ex}");
            }
        }
    }
}
