using System;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace BarrkUI
{
    // Soft dependency on KG Marketplace purely for LOAD ORDER: VikingOS resolves KG Chat's type by name at
    // runtime (Compat/KgChatOverride.cs) and must not be compile-time bound to it, but AccessTools.TypeByName
    // can only find a type in an assembly BepInEx has already loaded. This guarantees that ordering when KG
    // is present, and is ignored entirely when it is not.
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency("MarketplaceAndServerNPCs", BepInDependency.DependencyFlags.SoftDependency)]
    // The quest mod (QuestingQuestAPI, read by Quests/QuestApiReader.cs): soft, so VikingOS runs without it; declared so BepInEx loads it
    // first and the relation is on record in the plugin's own metadata (0.13.0).
    [BepInDependency("wubarrk.questymctreasureface", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        // The GUID decides the config file's name (wubarrk.VikingOS.cfg) and is the identity ServerSync
        // matches on, so it changed exactly once, at 0.6.0, while nothing was published under the old
        // one. See the csproj header for why that was the last free moment - and note that a client and
        // server on either side of that change do not recognise each other at all.
        public const string PluginGUID = "wubarrk.VikingOS";
        public const string PluginName = "VikingOS";
        public const string PluginVersion = "0.14.1";

        private readonly Harmony _harmony = new Harmony(PluginGUID);

        // SharedUI.UIFocus.UIFocusPatch (libs-Tools/SharedUI/UIFocus.cs) fixes two IMGUI gotchas that hit
        // TortalPortal first: an open text field silently eating the "Use" key via Chat.HasFocus(), and
        // windows opening with the mouse cursor still locked to the camera. Every VikingOS window announces
        // itself to SharedUI.UIFocus by its own id, so this one patch covers all of them.
        private static readonly Type[] PatchTypes =
        {
            typeof(SessionState.LifecyclePatch),
            typeof(SharedUI.UIFocus.UIFocusPatch),

            // 9L: VikingOS's words go into Valheim's dictionary after every Localization.SetupLanguage (Localization/VosLocalization.cs).
            // On both halves: a headless server builds no Localization, so the patch simply never runs there.
            typeof(VosLocalizationPatch),
            typeof(ChatOverhaul.ChatMessagePatch),
            typeof(ChatOverhaul.AlwaysShoutPatch),
            typeof(ChatOverhaul.ItemShareRpc.RegisterPatch),
            typeof(ChatOverhaul.GifShareRpc.RegisterPatch),

            // Trading is the one feature whose SERVER half does real work: it holds both sides' goods in
            // escrow while the swap happens (see Trade/TradeEscrow.cs). Its RPCs hang off ZNet.Awake rather
            // than Chat.Awake precisely so a dedicated server, which never instantiates Chat, still gets
            // them.
            typeof(Trading.TradeRpc.RegisterPatch),
            typeof(Chests.NearbyClient.RegisterPatch),   // the nearby-chests bag's four RPCs: the server judges, the client moves (both halves)

            // The chat transcript hooks ZRoutedRpc, which exists on both halves - and the SERVER is the
            // half that matters, since it is the only machine every message passes through.
            typeof(ChatOverhaul.ChatRelay.RoutedRpcPatch),

            // The hidden shout: the sender's rewrite (both halves; a dedicated server skips itself) and the server's check that
            // puts the real position back while Allow Hidden Shouts is off. The receiver half is client-only, below.
            typeof(ChatOverhaul.HiddenShout.SenderPatch),
            typeof(ChatOverhaul.HiddenShout.ServerPatch),

            // On the server: a chat or VikingOS packet must come from the connection it claims (ChatSenderGate). Both halves: a
            // listen-server host is a server too.
            typeof(ChatOverhaul.ChatSenderGate.GatePatch),

            // Emotes run on BOTH halves: the server scans, publishes and serves the files; only the
            // rendering half (EmoteRenderer, in UiPatchTypes below) is client-only.
            typeof(ChatOverhaul.EmoteLibrary.SessionPatch)
        };

        // Patches against types that only a client has. Kept separate rather than filtered inside
        // ApplyPatches so the split is visible at the declaration: a dedicated server has no Hud, and
        // asking Harmony for a method on a type that is not there fails loudly and for no reason.
        private static readonly Type[] UiPatchTypes =
        {
            typeof(Layout.LayoutBars),
            typeof(ChatOverhaul.EmoteRenderer.ChatHookPatch),
            typeof(ChatOverhaul.ChatWindowFix),
            typeof(ChatOverhaul.ChatOverhaulWindow.DropOutsidePatch),
            typeof(ChatOverhaul.HiddenShout.ReceiverPatch),

            // The server's own lines (the outbox) reach the chat log again (ServerLines).
            typeof(ChatOverhaul.ServerLines.ReceivePatch),

            // Each player's own chat colours (Say, Shout, Whisper; Guild and Group hooked by reflection when the first Chat wakes).
            typeof(ChatOverhaul.ChatColours.VanillaPatch),
            typeof(ChatOverhaul.ChatColours.ModHookPatch),

            // Whisper is client-to-client end to end - the server only routes it, and needs no handler -
            // so unlike the trade RPCs this hangs off Chat.Awake and is client-only.
            typeof(ChatOverhaul.WhisperRpc.RegisterPatch),

            // Reads what the player typed, which on a headless process is nothing at all.
            typeof(ChatOverhaul.ChatCommands.InputTextPatch),

            typeof(UI.PanelTheme),

            // Hall of Arms: the slot rows after the bag, and the hooks that keep anything from landing in them by accident. Each patch
            // passes straight through unless the engine governs the inventory (off with AzuEPI installed).
            typeof(HallOfArms.ArmsPatches),
            typeof(HallOfArms.ExtraUtility),
            typeof(HallOfArms.HallOfArmsPanel),
            typeof(HallOfArms.Wardrobe),
            typeof(HallOfArms.QuickBar),

            // Menus schema v2, the rules every VikingOS window shares (UI/VosWindows.cs): one Esc closes one window and not
            // the pause menu as well (8b), and the mouse wheel does not zoom the camera while a window is open (8).
            typeof(UI.VosWindows.MenuShowPatch),
            typeof(UI.VosWindows.WheelPatch),

            // The menu pack (0.13.0, Menu/): the main menu's pieces, the loading screens, and the replacement scene. Listed here like every
            // other patch (this list IS what gets patched: the first example-scene run, 20261213-203306, found them missing from it).
            typeof(MenuPack.MainMenuPack.SetupGuiPatch),
            typeof(MenuPack.MainMenuPack.HudPatch),
            typeof(MenuPack.MainMenuPack.MenuLoadingPatch),
            typeof(MenuPack.MenuSceneHost.StartPatch),

            // The Start button joins your server (0.13.1, Menu/StartJoin.cs): the click, the join it starts, its password, the way back.
            typeof(MenuPack.StartJoin.StartPatch),
            typeof(MenuPack.StartJoin.JoinPatch),
            typeof(MenuPack.StartJoin.PasswordPatch),
            typeof(MenuPack.StartJoin.BackPatch),
            typeof(MenuPack.StartJoin.MenuPatch),

            // The nearby-chests bag (0.13.0, Chests/): its button, the drop onto its window, and the silent open of a chest for a move.
            typeof(Chests.NearbyButton.UpdatePatch),
            typeof(Chests.NearbyWindow.DropPatch),
            typeof(Chests.NearbyClient.OpenResponsePatch)
        };

        public static Plugin Instance;
        public static ManualLogSource Log;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            // BEFORE anything binds a setting or reads a path. BepInEx built `Config` around
            // wubarrk.VikingOS.cfg before Awake was called, so if the migration has just moved the old
            // BarrkUI-named file into that place, what BepInEx has in memory is the empty "file did not
            // exist" state and every Bind below would hand back a default - silently wiping the settings
            // the move was supposed to rescue. Reload makes it read what is now actually on disk.
            if (ModPaths.MigrateLegacyNames())
            {
                Config.Reload();
            }

            Configuration.ConfigManager.Init(Config);
            MenuPack.MenuLiveScene.KnowEverything();   // before Valheim's asset loader starts

            // 9L: reads the built-in languages and the player's override files once (harmless on a headless server). The game's
            // Localization may already be built by now, before the SetupLanguage patch exists, so the words are put in here too.
            VosLocalization.Setup();
            try
            {
                if (RunMode.HasUI && Localization.instance != null) VosLocalization.Apply(Localization.instance, Localization.instance.GetSelectedLanguage());
            }
            catch (Exception ex)
            {
                Log.LogWarning("Localization: VikingOS's words were not added at start (they are added when the game sets its language). " + ex.Message);
            }

            // A dedicated server runs the half of this mod that has nothing to do with drawing: it owns the
            // chat rules (which is why those settings are the synced ones) and it routes the item-link RPC.
            // Everything below that touches Hud, InventoryGui, Minimap or IMGUI is skipped there - on a
            // headless process those singletons never exist, so this is the difference between "does
            // nothing" and "throws every frame".
            Log.LogInfo($"Running as {RunMode.Describe()}.");

            // A dedicated server settles the chat switch here rather than at Player.SetLocalPlayer the way
            // a client does: there is no local player to wait for, and its own cfg is the authority it
            // would otherwise be waiting to receive.
            if (!RunMode.HasUI) ChatOverhaul.ChatFeatures.LatchForSession();

            if (RunMode.HasUI)
            {
                // Reads the saved layout off disk. The ELEMENTS themselves are discovered on the first frame
                // in a world (they do not exist yet), but the saved offsets are loaded now so discovery has
                // something to match against the moment it runs.
                Layout.LayoutEngine.Init();
            }

            // Nothing here may touch ZNet/ZRoutedRpc/ObjectDB/Player: plugin Awake runs in the START scene,
            // long before any of them exist, and they are all replaced on each world join. Everything that
            // needs them goes through SessionState.IsLive, and the item-share RPC re-registers itself per
            // session from a Chat.Awake postfix - see ItemShareRpc.RegisterPatch.
            //
            // Terminal is the one exception, and only because a console command registers into a static
            // dictionary that exists from type-init and is never cleared - see RegisterConsoleCommand.
            Diagnostics.RegisterConsoleCommand();
            MenuPack.MenuSceneHost.RegisterCommand();   // vikingos_menuscene (0.13.0)

            // Both halves: creates the server's emotes folder, and on a client wires the renderer to the
            // library's change signal. Touching the class also registers its synced catalogue with
            // ConfigSync before ZNet.Awake wires the RPCs up.
            ChatOverhaul.EmoteLibrary.Init();

            // Creates config/VikingOS/Chats and its outbox stub, on whichever machine will write there.
            ChatOverhaul.ChatRelay.Init();

            // The sender check's self-test (the header peek against the game's own RoutedRPCData): if it fails, the check stays off.
            ChatOverhaul.ChatSenderGate.RunSelfTest();

            ApplyPatches();

            // After ApplyPatches so a failure here cannot cost us the rest of the mod, but still during
            // Awake - KG Chat installs from a synced-config callback that fires on connect, long after this.
            Compat.KgChatOverride.Apply(_harmony);

            Log.LogInfo($"{PluginName} v{PluginVersion} loaded successfully.");
        }

        private void Update()
        {
            // BEFORE the UI gate: the outbox is how a HEADLESS server talks, so it is the one per-frame
            // job that has to run on the half of this mod with no screen at all.
            ChatOverhaul.ChatRelay.Pump();

            // ALSO before the UI gate, and for the same reason: the escrow sweep runs on whichever machine
            // is the authority, and on a dedicated server that machine has no screen. TradeRpc.Tick is
            // deliberately the single entry point for both halves - it runs the server's sweep and then
            // returns immediately on anything that is not in a live trade.
            Trading.TradeRpc.Tick();

            if (!RunMode.HasUI) return;

            Chests.NearbyWindow.Update();   // the bag's timed refresh: nothing unless its window is open

            // The hitch measurement (FrameProfiler): the client half of Update as one section. Off unless debug logging is on.
            long prof = FrameProfiler.Mark();

            // Menus schema v2 rules 8, 8b, 9 and 10 for every VikingOS window, before any of them reads this frame's input.
            UI.VosWindows.Tick();

            // OUTSIDE the chat gate, deliberately, and it is the only picker call that is. It exists to
            // notice that the emoji grid is holding the keyboard while drawing nothing, and every reason
            // that can happen is a reason its own drawing path stopped being reached - so policing it from
            // inside that path would be asking the thing that failed to report its own failure.
            ChatOverhaul.EmojiPicker.Watchdog();
            ChatOverhaul.GifPicker.Watchdog();

            // Downloads, decodes and texture uploads for GIFs - slice by slice, so none of it can hitch a frame.
            ChatOverhaul.GifMedia.Pump();

            // ALSO outside the chat gate, and self-gating for the same reason the watchdog is: this is the
            // token that stops the game reading the mouse through our own chrome, and it has to be raised
            // from Update. Unity runs every Update before any OnGUI, so a claim made while drawing is a
            // claim the game has already asked about and been refused. See PumpInputClaim.
            ChatOverhaul.ChatOverhaulWindow.PumpInputClaim();
            Trading.TradeWindow.PumpInputClaim();

            // Hall of Arms: keeps every gear cell worn and every worn item in its cell (cheap unless the inventory changed).
            HallOfArms.ArmsEngine.Tick();
            HallOfArms.QuickSlots.Tick();
            HallOfArms.HallOfArmsWindow.Tick();

            // The quest mod's API (soft dependency): the journal rune and the pinned-quests claim. Takes, keeps and gives back the claim
            // here in Update, so the widget's MeasurePinned in OnGUI only ever runs while VikingOS holds it.
            Quests.QuestApiReader.Tick();

            // The server's chat switch gates the chat half and nothing else - the layout engine is not
            // the server's business and never asks it anything.
            if (ChatOverhaul.ChatFeatures.Enabled)
            {
                ChatOverhaul.ChatOverhaulWindow.Tick();
                ChatOverhaul.GifPicker.Tick();
            }

            Layout.LayoutEditor.Tick();
            FrameProfiler.Lap(FrameProfiler.Section.Update, ref prof);
        }

        // Unity runs Update -> Animator write-back -> LateUpdate, so this is the earliest point in the frame
        // at which a position we write cannot be overwritten by an animation clip in the same frame. Several
        // of the elements the layout engine owns are animator-driven (the health/stamina/eitr/adrenaline
        // panels, the inventory root), so the whole pass lives here rather than in Update.
        private void LateUpdate()
        {
            if (!RunMode.HasUI) return;

            // BEFORE the engine, and the order is load-bearing: if the player rotates the status effect
            // strip, LayoutUpright collects these very nodes - running the flip first means it collects
            // the corrected pose as the baseline, and the two compose instead of fighting. See the
            // header of StatusEffectNames.
            long prof = FrameProfiler.Mark();
            Layout.StatusEffectNames.LateUpdate();
            FrameProfiler.Lap(FrameProfiler.Section.StatusEffectNames, ref prof);

            Layout.LayoutEngine.LateUpdate();
            FrameProfiler.Lap(FrameProfiler.Section.LayoutEngine, ref prof);

            // Hall of Arms: puts the slot cells into their sockets and keeps the panel current (only with the Hall of Arms engine on).
            HallOfArms.HallOfArmsPanel.LateUpdate();
            FrameProfiler.Lap(FrameProfiler.Section.HallOfArmsPanel, ref prof);
            HallOfArms.AzuNorseSkin.LateUpdate();
            FrameProfiler.Lap(FrameProfiler.Section.AzuNorseSkin, ref prof);
            HallOfArms.QuickBar.LateUpdate();
            FrameProfiler.Lap(FrameProfiler.Section.QuickBarLate, ref prof);
        }

        private void OnGUI()
        {
            if (!RunMode.HasUI) return;

            long prof = FrameProfiler.Mark();

            // The ornate frame around the inventory screen draws first so every interactive window -
            // chat panel, pickers, tooltips - sits above it.
            UI.PanelFrame.Draw();
            FrameProfiler.Lap(FrameProfiler.Section.PanelFrame, ref prof);

            UI.HudWidgets.Draw();
            FrameProfiler.Lap(FrameProfiler.Section.HudWidgets, ref prof);

            // The Hall of Arms pouch and quiver bars, dragged directly like the widgets above (through the layout engine's offset).
            // After the widgets, so one lying over a bar takes the press; before the minimap, which the bars are drawn above.
            HallOfArms.QuickBar.OnGUI();
            FrameProfiler.Lap(FrameProfiler.Section.QuickBarGui, ref prof);

            // The small minimap interactive layer: zoom buttons and direct dragging without F10
            Skin.MinimapControls.OnGUI();
            FrameProfiler.Lap(FrameProfiler.Section.MinimapSkin, ref prof);

            if (ChatOverhaul.ChatFeatures.Enabled) ChatOverhaul.ChatOverhaulWindow.Draw();
            FrameProfiler.Lap(FrameProfiler.Section.ChatWindow, ref prof);

            // After the chat window, so a trade window dragged over the chat strip is the one on top - it
            // is a modal-ish thing you opened deliberately, and the strip is ambient. Not gated on the chat
            // switch: a server that has turned VikingOS chat off has not thereby turned off trading, which
            // is neither a chat feature nor drawn inside the chat window.
            Trading.TradeWindow.Draw();
            Chests.NearbyWindow.Draw();
            FrameProfiler.Lap(FrameProfiler.Section.TradeWindow, ref prof);

            // Last, so the edit overlay and its legend draw on top of VikingOS's own windows as well as the
            // game's - the whole point of it is to sit above everything it can move.
            Layout.LayoutEditor.Draw();
            FrameProfiler.Lap(FrameProfiler.Section.LayoutEditor, ref prof);

            // The one VikingOS window that lives at the MAIN MENU rather than in a world. It gates itself
            // on FejdStartup and stands down entirely unless a shipped layout (Wonderland, or VALtima Online
            // for a profile with that mod) is pending. Since 0.11.4 it is a modal VosWindow like the rest
            // (UI/VosWindows.cs): the registry's rules find nothing to close it for at the main menu.
            UI.ShippedLayoutPrompt.Draw();
            FrameProfiler.Lap(FrameProfiler.Section.OtherGui, ref prof);
        }

        private void ApplyPatches()
        {
            foreach (Type patchType in RunMode.HasUI ? PatchTypes.Concat(UiPatchTypes).ToArray() : PatchTypes)
            {
                try
                {
                    _harmony.PatchAll(patchType);

                    // ChatMessagePatch reports its own, finer-grained health from inside the transpilers -
                    // "the patch applied" and "the patch actually found what it was looking for" are
                    // different questions, and only the second one matters there.
                    if (patchType != typeof(ChatOverhaul.ChatMessagePatch))
                    {
                        Diagnostics.Health(patchType.Name, true, "patched");
                    }
                }
                catch (Exception ex)
                {
                    Diagnostics.Health(patchType.Name, false, $"failed to patch, related features are disabled. Reason: {ex.Message}");
                    Log.LogError(ex.ToString());
                }
            }
        }
    }
}
