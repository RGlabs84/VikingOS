using BepInEx.Configuration;
using ServerSync;
using UnityEngine;

namespace BarrkUI.Configuration
{
    public static class ConfigManager
    {
        // THE RULE THAT DECIDES SYNCED vs LOCAL, and it is a single line:
        //
        //     CHAT IS THE SERVER'S. THE UI IS THE PLAYER'S.
        //
        // Chat is a shared social space - who can shout, whether links are allowed - so the server sets the
        // rules, exactly as KG Marketplace does with EnableKGChat in its server-side MarketPlace.cfg. Those
        // entries are BindSynced.
        //
        // Everything else is a UI preference: where the player dragged a panel, how big they made it, what
        // colour their window frames are, which key opens edit mode. None of it affects another player or
        // any game state, so a server has no business dictating it. Those are BindLocal, and the saved
        // layout itself does not live in this file at all (see Layout/LayoutStore.cs).
        //
        // ALL OR NOTHING: the client matches the server or it does not get in. Instructed in as many words
        // - "it is all or nothing, versions match the server or bye bye" - and it reverses the earlier
        // 0.0.0 / ModRequired=false stance, which existed to avoid hard-blocking a client one build behind
        // over a handful of chat toggles.
        //
        // ConfigSync's constructor auto-registers a VersionCheck (ServerSync.cs:183). With
        // MinimumRequiredVersion set to our own version, a client on an older build is refused; with
        // ModRequired true, a client with no VikingOS at all is refused as well. Two consequences worth
        // knowing before touching this:
        //
        //   1. EVERY RELEASE IS A BREAKING RELEASE. Bumping PluginVersion locks out every client that has
        //      not updated, because the minimum moves with it. That is the point, but it means server and
        //      clients have to be updated together, and the test rig has to be re-wired after every build.
        //   2. It is also what makes the handshake VISIBLE. ServerSync only logs "Received VikingOS version
        //      X from the client" when it is actually checking, so with this on, the server log proves the
        //      round trip instead of merely proving the server offered its version.
        private const string MinimumClientVersion = Plugin.PluginVersion;
        //
        // Note that syncing does not mean seizing: ServerSync only overrides a client's value while the
        // admin has locked the configuration (serverConfigLocked below). An unlocked server leaves players
        // their own chat preferences and simply offers the defaults.
        //
        // Taken from Plugin rather than typed again: this id is the name both halves of a connection look
        // each other up by, so a server on "wubarrk.BarrkUI" and a client on "wubarrk.VikingOS" would not
        // see one another's settings at all. It changed once, at the 0.6.0 rename; deriving it here means
        // it can never drift from the GUID again.
        private static readonly ConfigSync configSync = new ConfigSync(Plugin.PluginGUID)
        {
            DisplayName = Plugin.PluginName,
            CurrentVersion = Plugin.PluginVersion,
            MinimumRequiredVersion = MinimumClientVersion,
            ModRequired = true
        };

        // Server-side lock, same pattern as every other ServerSync-based mod in this workspace.
        public static ConfigEntry<bool> serverConfigLocked;

        // For CustomSyncedValues that ride the same handshake as the synced config - the emote catalogue.
        // Internal rather than public: nothing outside this mod has business registering into our sync.
        internal static ConfigSync Sync => configSync;

        // Emotes. Server-owned like every chat rule: the SERVER decides what emotes exist (it holds the
        // files) and whether they are offered at all. Hidden from clients' config managers - see
        // BindServerOwned - because a switch only the server can meaningfully flip is noise on a client.
        public static ConfigEntry<bool> shareEmotes;

        // Client-only visual preferences for the shared gilt-frame theme (libs-Tools/SharedUI/GiltFrameTheme.cs).
        // Deliberately unsynced - a server has no business dictating another player's window scale or metal
        // tint. Fatty and TortalPortal expose the same three knobs at the same defaults, so setting all three
        // mods to matching values makes their windows read as one family.
        public static ConfigEntry<Color> uiGoldColour;
        public static ConfigEntry<float> uiTextScale;
        public static ConfigEntry<int> uiFontSizeDelta;
        public static ConfigEntry<int> uiHeadingSizeDelta;

        // Where the chat control strip docks. Side is the original column; Top and Bottom are one
        // horizontal row, which is what frees the width the column was spending on empty grey.
        public enum ChatStripPlacement { Side, Top, Bottom }

        public static ConfigEntry<ChatStripPlacement> chatStripPlacement;

        // How deep LayoutDiscovery walks each UI root. See the bind for why this is the player's to set.
        public static ConfigEntry<int> layoutDepth;

        // The server's master switch, and the only setting a server really needs: chat is the one part of
        // VikingOS that reaches other people, so the server decides whether it runs. Read once per session
        // and then frozen - see ChatOverhaul.ChatFeatures for why that has to be a latch rather than a
        // live poll, and for exactly what "off" does and does not turn off.
        public static ConfigEntry<bool> chatEnabled;

        // Chat overhaul. SERVER-SYNCED, per the rule above: chat reaches other people, so its rules belong
        // to whoever runs the world. On an unlocked server these stay whatever the player set.
        public static ConfigEntry<bool> alwaysShout;

        // How big the vanilla chat text reads. Local: your eyes, your monitor, your call.
        public static ConfigEntry<float> chatTextSize;

        // The emoji library baked into the DLL - ~1,900 standard emojis plus an animated set. Local and
        // client-side: it costs VRAM for the atlas pages, and that trade is the player's to make.
        public static ConfigEntry<bool> embeddedEmoji;

        // Theming. Local: how YOUR panels look is yours, like every other visual here.
        //
        // goldTheme is the MASTER, asked for by name: "a client side config that disables our gold stuff
        // but we still let them have barrkchat and ui customization". It covers everything VikingOS paints
        // onto VALHEIM's own interface and nothing else - the chat features, the emoji library, item
        // sharing and the whole layout engine are untouched by it, because none of those are decoration.
        public static ConfigEntry<bool> goldTheme;
        public static ConfigEntry<bool> themePanels;
        public static ConfigEntry<bool> giltFrames;

        // The chat transcript on disk, and the outbox that reads from the same folder. Local, because it
        // is about what THIS machine writes to its own disk - a server logs what it relays, a client logs
        // what it receives.
        public static ConfigEntry<bool> chatLog;

        // Compatibility overrides. LOCAL, and this one is deliberately an exception to "chat is the
        // server's": it does not change what chat DOES, it decides which chat implementation your own
        // client draws. Syncing it would let a server running KG Marketplace force KG Chat back onto a
        // player who wants VikingOS's - which is exactly the situation this setting exists to escape, since
        // KG's own switch is server-side only. See Compat/KgChatOverride.cs.
        public static ConfigEntry<bool> killKgChat;

        // The chat add-on strip has no geometry config since 0.4.1: it DOCKS to the vanilla chat box,
        // whose position and size live in layout.json with every other element's. One window, one place
        // its geometry is stored. (The VikingOS menu below still follows the Fatty window-position
        // pattern - it is not attached to anything in the world.)

        // The HUD widgets (clock and weight meter). Local, like every other visual: what sits on your
        // screen and where is your call. Positions are stored as FRACTIONS of the screen so they hold
        // through a resolution change - our own widgets cannot ride layout.json, but they can follow
        // its philosophy.
        public static ConfigEntry<bool> hudClock;
        public static ConfigEntry<bool> hudWeight;
        public static ConfigEntry<float> hudClockX;
        public static ConfigEntry<float> hudClockY;
        public static ConfigEntry<float> hudWeightX;
        public static ConfigEntry<float> hudWeightY;
        public static ConfigEntry<float> hudClockScale;
        public static ConfigEntry<float> hudWeightScale;

        // The item-share box. Same fractions-of-the-screen storage as the HUD widgets, with one extra
        // state: NEGATIVE means "never moved", and a box that has never been moved DOCKS itself beside
        // the character panel wherever the layout engine has put it. Once the player drags it, their
        // placement wins outright - the one thing on screen that was not customizable is now the same
        // as everything else. Set either of these back below zero to hand it back to the docker.
        public static ConfigEntry<float> shareBoxX;
        public static ConfigEntry<float> shareBoxY;

        // The trade window. Pixels rather than fractions, following the VikingOS menu: it is a window that
        // opens on demand and is dragged by its title bar, not a HUD widget that lives on screen - and it
        // clamps itself back on screen at every size, so a resolution change cannot strand it.
        public static ConfigEntry<float> tradeWindowX;
        public static ConfigEntry<float> tradeWindowY;

        // Layout edit mode. Local: a keybind is as personal as it gets, and the layout it edits is itself
        // never synced (see the "11 - Layout: *" sections, bound by LayoutEngine.Init).
        public static ConfigEntry<KeyboardShortcut> layoutEditorKey;
        public static ConfigEntry<bool> layoutTransformInPlace;
        public static ConfigEntry<bool> layoutReflowGrids;
        public static ConfigEntry<bool> layoutUprightText;
        public static ConfigEntry<bool> layoutSnap;

        // Where the VikingOS menu sits and whether it is rolled up. Local and unsynced for the same reason
        // as every other window position in this mod: it is your screen.
        public static ConfigEntry<float> layoutMenuX;
        public static ConfigEntry<float> layoutMenuY;
        public static ConfigEntry<bool> layoutMenuOpen;

        // Diagnostics. Off by default and local - see Diagnostics.cs. Note that FEATURE-HEALTH warnings
        // (a transpiler that matched nothing, an RPC that never registered) are deliberately NOT gated on
        // this: those report a feature that has silently stopped existing, which the player needs to see
        // whether or not they went looking for it.
        public static ConfigEntry<bool> debugLogging;
        public static ConfigEntry<bool> debugOverlay;

        public static void Init(ConfigFile config)
        {
            serverConfigLocked = config.Bind("1 - General", "Lock Configuration", true,
                "If on, the configuration is locked and can be changed by server admins only.");
            configSync.AddLockingConfigEntry(serverConfigLocked);

            uiGoldColour = BindLocal(config, "2 - UI Theme", "UIGoldColour", new Color(0.80f, 0.62f, 0.26f, 1f),
                "The metal of the window frames. The deep shadow and bright highlight tones are derived from this one colour, so silver, bronze or verdigris is a single change. Applies live.");
            uiTextScale = BindLocal(config, "2 - UI Theme", "UITextScale", 1.05f,
                "Scales all text in VikingOS windows, and the layout around it. 1 is the theme's designed size.");
            // The headings on their own. Shrinking the body text does not mean you wanted a window's gold
            // title to stay a third of the panel, and until now there was no way to say so - every size in
            // the theme moved as one block. Applies to the three gold heading styles only (window titles,
            // sub-titles, and the small caps labels over the chat strip and the pickers); nothing else in
            // the theme answers to it. 0 keeps the proportions the theme was designed at.
            uiHeadingSizeDelta = BindLocal(config, "2 - UI Theme", "UIHeadingSizeDelta", 0,
                "FLAT points added to HEADING text only - window titles, sub-titles and the small gold labels - on top of UIFontSizeDelta. Negative shrinks them. Use it when the body text is the size you want but the titles are not: 0 is the theme's designed proportion, -6 brings a window title down close to its body text. The title band resizes itself to match, so nothing clips.");

            uiFontSizeDelta = BindLocal(config, "2 - UI Theme", "UIFontSizeDelta", 3,
                "FLAT points added to every text size in VikingOS windows, applied after UITextScale. Fatty and TortalPortal share this theme and the same setting - match the number across mods for one consistent read. 0 = the theme's own base sizes.");

            killKgChat = BindLocal(config, "4 - Compatibility", "Disable KG Chat", true,
                "KG Chat (bundled inside KG Marketplace & Server NPCs) replaces Valheim's chat outright - it DESTROYS the vanilla Chat component, deactivates the vanilla input field and unregisters vanilla's ChatMessage RPC, then installs its own. VikingOS cannot skin, extend or coexist with what is no longer there. While this is on, VikingOS stops that swap from ever happening; the rest of KG Marketplace - the marketplace, NPCs, quests, everything else - is untouched and works normally. NOTE: if you run the server, the tidier fix is KG's own switch - set EnableKGChat=false in the server's MarketPlace.cfg (it defaults to true and is server-side only, so it cannot be set from a client). This setting is for when you are NOT the admin. Turn it OFF to keep KG Chat and give up VikingOS's chat features.");

            chatEnabled = BindServerOwned(config, "3 - Chat", "Enable VikingOS Chat", true,
                "The server's master switch for everything VikingOS does to chat: the shout and emoji strip, the emoji picker and autocomplete, drag-and-drop item sharing, emote rendering and Always Shout. Turn it off and every player on this server keeps Valheim's own chat, untouched - useful when the server already runs another chat mod. Server-owned and read ONCE, when a player joins, so a change here needs a SERVER RESTART to take effect; it cannot be flipped mid-session, because half the overhaul is installed while the game is starting up. Leave it at true unless you have a reason not to. Two things it deliberately does NOT switch off, because neither reaches another player: the fix that stops shouts being rewritten in CAPITALS (removed from the game's code at load, so there is nothing to put back) and each player's own Chat Text Size.");

            shareEmotes = BindServerOwned(config, "3 - Chat", "Share Emotes", true,
                "While on, PNG and GIF files the admin drops into config/VikingOS/emotes/ on the SERVER are offered to every player, who then type :filename: in chat to use them. Turning it off publishes an empty emote list. Server-owned, like every chat rule. Reload live with the 'vikingos_emotereload' console command (admins only).");

            alwaysShout = BindServerOwned(config, "3 - Chat", "Always Shout", false,
                "While on, every chat message you send goes out as Shout range regardless of typed /w or /s prefix, until you turn it back off. Server-owned: set it in wubarrk.VikingOS.cfg on the SERVER, the same way KG Chat is switched with EnableKGChat in MarketPlace.cfg.");

            goldTheme = BindLocal(config, "2 - UI Theme", "Gold Theme", true,
                "The master switch for everything VikingOS paints onto VALHEIM's own interface: the black-and-gold panel re-skin and the ornate gilt frames. Turn it off and the game's UI looks exactly as it did before you installed the mod - while KEEPING the chat window, emoji, item sharing and the whole layout editor, none of which are decoration. Toggles live. This is the setting for 'I want the features, not the look'.");
            goldTheme.SettingChanged += (_, __) => UI.PanelTheme.OnToggled();

            themePanels = BindLocal(config, "2 - UI Theme", "Theme Inventory Panels", true,
                "Re-skins the inventory, container, crafting and item-info panel backgrounds in VikingOS black and gold (whole panels, never a mix of vanilla and themed). The gold follows UIGoldColour. Toggles live, so you can compare in play. Bars, slots and icons are never touched. Ignored while Gold Theme is off.");
            themePanels.SettingChanged += (_, __) => UI.PanelTheme.OnToggled();

            giltFrames = BindLocal(config, "2 - UI Theme", "Gilt Frames", true,
                "Draws the ornate frame - rails, carved corners, crests, the same one the chat window wears - around the inventory and character screen, on the panels' own edges. Independent of the panel re-skin, so you can have the frames on vanilla wood or a themed panel with no frame. Ignored while Gold Theme is off.");

            embeddedEmoji = BindLocal(config, "3 - Chat", "Embedded Emoji Library", true,
                "The standard emoji set built into VikingOS: ~1,900 emojis under their usual :shortcodes: (:joy:, :fire:, :sob: - the same names Discord uses) plus an animated set that takes priority over its static twins. Type :name: in chat. Costs some video memory for the atlas; turn it off to keep only server emotes and your own emojipacks folder.");

            chatLog = BindLocal(config, "3 - Chat", "Chat Transcript", true,
                "Writes every chat message this machine sees to config/VikingOS/Chats/chat-YYYY-MM-DD.log, one file per day. On a SERVER that is every message it relays, which is the closest thing Valheim has to a shout log. The same folder holds outbox.txt: anything written into that file is broadcast to every player as a shout and the file is then emptied, which is how a headless server can talk without a console.");

            // WHERE THE CONTROL STRIP DOCKS. Side is what shipped: a 180-wide column beside the chat box,
            // as tall as it, with the buttons stacked down it. That column is mostly empty on a tall chat
            // box, and the empty part is dead screen - which is what Top and Bottom are for. Horizontal
            // puts the buttons in one row across the full width and hands the width the column was using
            // back to the chat log.
            chatStripPlacement = BindLocal(config, "3 - Chat", "Chat Button Bar", ChatStripPlacement.Top,
                "Where the VikingOS chat buttons sit. Top is one row above the chat box, which puts them next to the emoji picker and gives the chat log the full width. Bottom is the same row underneath. Side is the original column beside the chat box. Switching to or from Side widens or narrows the chat box once to match, which you can then adjust like any other layout change.");

            chatTextSize = BindLocalRanged(config, "3 - Chat", "Chat Text Size", 18f,
                "Point size of the chat log and input text. Vanilla is 18, which reads small on a 1440p or 4K monitor. Applies live.", 12f, 40f);
            chatTextSize.SettingChanged += (_, __) => ChatOverhaul.ChatWindowFix.OnTextSizeChanged();

            // A function key rather than a letter: Valheim binds most letters to something, and a modifier
            // combination is awkward to describe in the one-line legend the editor draws. Rebind it to
            // anything - including a combination, e.g. "LeftAlt + L" - or set it to None to disable the
            // hotkey entirely and drive edit mode from the 'vikingos_layout edit' console command instead.
            layoutEditorKey = BindLocal(config, "11 - Layout", "Edit Mode Key", new KeyboardShortcut(KeyCode.F10),
                "Opens and closes layout edit mode, where you can drag any VikingOS-managed UI element to move it, scroll over it to resize it, and right-click it to reset it. Rebind freely - modifier combinations work, and None disables the hotkey in favour of the 'vikingos_layout edit' console command. Ignored while you are typing in chat, the console or a text field.");

            // HOW DEEP THE ELEMENT LIST GOES. 2 is the shipped default because it is where the list stops
            // being a list of PANELS and starts being a list of the glyphs and bar fills inside them - at 3
            // and beyond the useful entries are buried under things nobody moves on purpose. But "nobody"
            // is not "no one", the whole point of this mod is that the screen is the player's, and the only
            // honest way to draw that line is to let the player draw it. Raise it and the search box is how
            // you cope with the extra rows.
            //
            // Changing it re-runs discovery immediately - saved offsets are keyed by path, so an element
            // that disappears when you LOWER this keeps its entry in layout.json and comes back untouched
            // when you raise it again.
            layoutDepth = BindLocalRangedInt(config, "11 - Layout", "Element Depth", 2,
                "How far into each UI panel the layout editor looks for things you can move. 2 lists panels and their major parts, which is what most screens want. 3 and 4 reach individual labels, icons and bar fills - far more entries, and the search box becomes the way you find anything. Nothing is lost by lowering it again: positions you have already set are remembered by name and return when you raise it.", 1, 5);
            layoutDepth.SettingChanged += (_, __) => Layout.LayoutEngine.RediscoverSoon();

            hudClock = BindLocal(config, "5 - HUD Widgets", "Clock", true,
                "A small VikingOS clock on the HUD: your local time, server time (EST), and the in-game day and time of day. Drag it anywhere while the cursor is free (inventory, chat or edit mode). Hides with the HUD (Ctrl+F3).");
            hudWeight = BindLocal(config, "5 - HUD Widgets", "Weight Meter", true,
                "A live carry-weight meter on the HUD - the 45/300 readout with a fill bar, without opening the inventory. Blinks red when overloaded, exactly like the inventory's own number. Drag it anywhere while the cursor is free. Hides with the HUD (Ctrl+F3).");

            hudClockX = BindLocal(config, "10 - Window Positions", "Clock X", 0.45f,
                "Where the clock sits, as a fraction of screen width (0 = left edge, 1 = right). Drag the widget to move it - this just remembers where you left it.");
            hudClockY = BindLocal(config, "10 - Window Positions", "Clock Y", 0.005f,
                "Where the clock sits, as a fraction of screen height (0 = top, 1 = bottom).");
            hudWeightX = BindLocal(config, "10 - Window Positions", "Weight Meter X", 0.86f,
                "Where the weight meter sits, as a fraction of screen width.");
            hudWeightY = BindLocal(config, "10 - Window Positions", "Weight Meter Y", 0.72f,
                "Where the weight meter sits, as a fraction of screen height.");

            // Sizes rather than positions, but they live beside them for the same reason: the widget owns
            // its own geometry and the gold grip in its corner is what actually sets these.
            hudClockScale = BindLocalRanged(config, "10 - Window Positions", "Clock Size", 1f,
                "How big the clock is. Drag the gold grip in its bottom-right corner to resize - this just remembers where you left it. The box measures itself around the text, so it grows and shrinks as one piece.", 0.5f, 3f);
            hudWeightScale = BindLocalRanged(config, "10 - Window Positions", "Weight Meter Size", 1f,
                "How big the weight meter is. Drag the gold grip in its bottom-right corner to resize.", 0.5f, 3f);

            shareBoxX = BindLocal(config, "10 - Window Positions", "Share Item Box X", -1f,
                "Where the Share Item box sits, as a fraction of screen width. Drag the box by its title bar to move it - this just remembers where you left it. Below zero means 'not placed yet', and an unplaced box docks itself beside your character panel wherever your layout puts it; set this back to -1 to get that behaviour again.");
            shareBoxY = BindLocal(config, "10 - Window Positions", "Share Item Box Y", -1f,
                "Where the Share Item box sits, as a fraction of screen height. Below zero means 'not placed yet' - see Share Item Box X.");

            tradeWindowX = BindLocal(config, "10 - Window Positions", "Trade Window X", 320f,
                "Where the trade window opens. Drag it by its title bar to move it - this just remembers where you left it.");
            tradeWindowY = BindLocal(config, "10 - Window Positions", "Trade Window Y", 180f,
                "Where the trade window opens. Drag it by its title bar to move it - this just remembers where you left it.");

            layoutMenuX = BindLocal(config, "10 - Window Positions", "Layout Menu X", 24f,
                "Drag the VikingOS menu by its title bar to move it - this just remembers where you left it.");
            layoutMenuY = BindLocal(config, "10 - Window Positions", "Layout Menu Y", 24f,
                "Drag the VikingOS menu by its title bar to move it - this just remembers where you left it.");
            layoutMenuOpen = BindLocal(config, "10 - Window Positions", "Layout Menu Open", true,
                "Whether the VikingOS menu is expanded or rolled up to its title pill. Click the arrow in its title bar to change it.");

            layoutTransformInPlace = BindLocal(config, "11 - Layout", "Scale And Rotate In Place", true,
                "Unity scales and rotates a UI element around its PIVOT, and Valheim's pivots are rarely the centre - the health panel's is its top-left corner, so resizing it makes it slide down-right and rotating it swings it off the screen entirely. While this is on, VikingOS compensates so elements grow and turn about their own centre, which is what everyone means by 'make it bigger'. Turn it off only if you specifically want raw pivot behaviour.");

            layoutReflowGrids = BindLocal(config, "11 - Layout", "Re-Flow Grids On Resize", true,
                "Valheim positions the slots in the hotbar and in every inventory grid by hand in code rather than with a Unity layout group, so resizing one of those boxes would otherwise change the box and leave the slots exactly where they were. With this on, VikingOS re-flows them to fit: make the hotbar narrower and it wraps onto a second row, make it wider and it unwraps. Only containers whose children really are a uniform grid are ever touched, and only after you have resized one. Reset the size and the game's own arrangement comes back.");

            layoutSnap = BindLocal(config, "11 - Layout", "Snap While Dragging", true,
                "While dragging in edit mode, elements snap to the screen's centre and edges and to the edges and centres of other panels, with a gold guide line showing what you aligned to. Hold Alt during a drag to suspend snapping for that drag.");

            layoutUprightText = BindLocal(config, "11 - Layout", "Keep Text Upright When Rotated", true,
                "Rotating an element rotates everything inside it, labels included - so turning the health bar on its side turns its numbers on their side too. With this on, VikingOS cancels the rotation back out of the text alone: the numbers keep the position the rotation gave them, so they still travel along a vertical bar, but they stay the right way up and readable. Turn it off if you actually want the text to turn with the panel.");

            debugLogging = BindLocal(config, "99 - Debug", "Debug Logging", false,
                "Verbose per-message and per-action logging to the BepInEx console: item shares sent and received, link resolution and why anything was rejected, drag detection, and panel visibility. Off by default because it is noisy. Toggle it live with the 'vikingos_debug' console command, which also prints a status summary.");
            debugOverlay = BindLocal(config, "99 - Debug", "Debug Overlay", false,
                "Draws a compact live state readout in the chat panel: visibility gates, drag state, cached share count. Independent of Debug Logging - useful when the question is 'why is nothing happening' rather than 'what happened'.");
        }

        // ---- what a layout preset carries besides layout.json -----------------------------------------
        //
        // layout.json is only HALF a screen. It owns every vanilla element the engine moves, but VikingOS's
        // own widgets are not vanilla elements and cannot ride it - the clock, the weight meter and the share
        // box store screen FRACTIONS here instead, and the theme's text metrics decide how big every VikingOS
        // window draws. A preset that restored only layout.json would move the panels and leave those exactly
        // where they were, which reads as a preset that half worked.
        //
        // DELIBERATELY EXCLUDED, and the exclusions are the interesting part:
        //   - Anything server-owned (Always Shout, Share Emotes, Enable VikingOS Chat). A preset that fought
        //     the server over a chat rule would be a bug report, not a feature. Chat is the server's.
        //   - Behaviour rather than appearance (Snap While Dragging, Re-Flow Grids, the edit-mode key). These
        //     are how the tool works, not what the screen looks like; nobody wants their keybind changed by
        //     loading a layout.
        //   - Disable KG Chat, which decides which chat implementation exists at all.
        //
        // Serialised through ConfigEntryBase.GetSerializedValue rather than by hand, so Color and float alike
        // round-trip in BepInEx's own spelling and a preset file stays diffable against the .cfg.
        public static ConfigEntryBase[] PresetEntries()
        {
            return new ConfigEntryBase[]
            {
                hudClock, hudWeight,
                hudClockX, hudClockY, hudWeightX, hudWeightY,
                hudClockScale, hudWeightScale,
                shareBoxX, shareBoxY,
                layoutMenuX, layoutMenuY,
                tradeWindowX, tradeWindowY,
                uiGoldColour, uiTextScale, uiFontSizeDelta,
                chatTextSize
            };
        }

        // Server-owned: synced AND hidden from the in-game config screen.
        //
        // ServerSync gets us most of the way on its own - AddConfigEntry injects a ConfigurationManagerAttributes
        // tag and flips its ReadOnly as the server's lock changes (ServerSync.cs:191 and :589), so a synced
        // entry already greys out on a locked server. But ReadOnly is the only lever it has; there is no way
        // to make an entry DISAPPEAR, and a greyed-out chat setting still invites a player to wonder why
        // they cannot change it.
        //
        // Browsable=false removes it from the config screen entirely. The value stays live, is still read
        // from the .cfg and is still synced - only the client-side UI for it is gone. ServerSync concatenates
        // onto the existing tag array rather than replacing it (ServerSync.cs:191), so the attributes object
        // passed in here survives being registered and the config manager merges the fields from both.
        //
        // The admin edits these in wubarrk.VikingOS.cfg on the server. Note the consequence for a LISTEN
        // server: the host is a client process, so these are hidden from them too and they must edit the
        // file rather than use the in-game screen.
        private static ConfigEntry<T> BindServerOwned<T>(ConfigFile config, string section, string key, T defaultValue, string description)
        {
            ConfigEntry<T> entry = config.Bind(section, key, defaultValue,
                new ConfigDescription(description, null, new SharedUI.ConfigManagerAttributes { Browsable = false }));

            configSync.AddConfigEntry(entry);
            return entry;
        }

        private static ConfigEntry<T> BindSynced<T>(ConfigFile config, string section, string key, T defaultValue, string description)
        {
            ConfigEntry<T> entry = config.Bind(section, key, defaultValue, description);
            configSync.AddConfigEntry(entry);
            return entry;
        }

        // THE ONE PLACE THAT KNOWS WHAT THE THEME TAKES. Every VikingOS window calls this at the top of its
        // OnGUI instead of listing the theme's inputs itself.
        //
        // It was six copies of the same argument list across five files, which is precisely how a fourth
        // knob gets added to four of them and quietly skipped in the other two - the window you did not
        // update simply keeps rebuilding the shared style set with the old value, and the two fight for it
        // every frame (see GiltFrameTheme's consumer-conflict warning, which is what that looks like from
        // the inside).
        public static void ApplyTheme()
        {
            SharedUI.GiltFrameTheme.EnsureBuilt(
                uiGoldColour.Value,
                uiTextScale.Value,
                uiFontSizeDelta.Value,
                uiHeadingSizeDelta.Value);
        }

        // Local/unsynced entries - deliberately never registered with configSync. Used for per-client
        // preferences a server has no business overriding.
        private static ConfigEntry<T> BindLocal<T>(ConfigFile config, string section, string key, T defaultValue, string description)
        {
            return config.Bind(section, key, defaultValue, description);
        }

        private static ConfigEntry<float> BindLocalRanged(ConfigFile config, string section, string key, float defaultValue, string description, float min, float max)
        {
            return config.Bind(section, key, defaultValue, new ConfigDescription(description, new AcceptableValueRange<float>(min, max)));
        }

        private static ConfigEntry<int> BindLocalRangedInt(ConfigFile config, string section, string key, int defaultValue, string description, int min, int max)
        {
            return config.Bind(section, key, defaultValue, new ConfigDescription(description, new AcceptableValueRange<int>(min, max)));
        }
    }
}
