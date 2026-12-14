using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using ServerSync;
using SharedUI;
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
        // ---- HOW THE FILE IS LAID OUT (reworked in 0.9.0) --------------------------------------------
        //
        // Sections are numbered because BepInEx sorts them as text, so the number IS the running order, and
        // the order is the only documentation a .cfg gets. 0.8.x had four theme knobs in one "2 - UI Theme"
        // section; 0.9.0 has twenty-one, and a single section of twenty-one is a wall rather than a menu.
        // They are split by the QUESTION each one answers:
        //
        //   1 - General          the server's lock
        //   2 - Theme            is the look on at all, and which frame
        //   3 - Theme Colours    what colour everything is          <- "this is too dark / too bright"
        //   4 - Text Sizes       how big each kind of text is       <- "not one size cascades here"
        //   5 - Chat             the chat overhaul
        //   6 - HUD Widgets      clock, weight, compass, and what the compass points at
        //   7 - Layout           how the layout editor behaves
        //   8 - Window Positions where VikingOS's own windows sit
        //   9 - Compatibility    other mods
        //  99 - Debug
        //
        // ⚠️ RENUMBERING A SECTION ORPHANS EVERY VALUE IN IT. BepInEx keys an entry by (section, key), so
        // "2 - UI Theme"/"UITextScale" and "4 - Text Sizes"/"Text Scale" are unrelated as far as it is
        // concerned, and an upgrading player would silently get defaults back for their whole theme. That is
        // exactly the kind of thing this mod must not do - the creed is that the screen is the player's - so
        // every moved entry carries its old address and is migrated. See LoadLegacy below.
        private const string MinimumClientVersion = Plugin.PluginVersion;
        //
        // ALL OR NOTHING: the client matches the server or it does not get in. Instructed in as many words
        // - "it is all or nothing, versions match the server or bye bye".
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
        //
        // Note that syncing does not mean seizing: ServerSync only overrides a client's value while the
        // admin has locked the configuration (serverConfigLocked below). An unlocked server leaves players
        // their own chat preferences and simply offers the defaults.
        //
        // Taken from Plugin rather than typed again: this id is the name both halves of a connection look
        // each other up by, so a server on "wubarrk.BarrkUI" and a client on "wubarrk.VikingOS" would not
        // see one another's settings at all.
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
        internal static ConfigSync Sync => configSync;

        // Emotes. Server-owned like every chat rule.
        public static ConfigEntry<bool> shareEmotes;

        // ---- 2 - Theme ---------------------------------------------------------------------------------
        //
        // goldTheme is the MASTER, asked for by name: "a client side config that disables our gold stuff
        // but we still let them have barrkchat and ui customization". It covers everything VikingOS paints
        // onto VALHEIM's own interface and nothing else - the chat features, the emoji library, item
        // sharing and the whole layout engine are untouched by it, because none of those are decoration.
        public static ConfigEntry<bool> goldTheme;
        public static ConfigEntry<bool> themePanels;
        public static ConfigEntry<bool> giltFrames;
        // Internal rather than public because FrameStyle is: the whole SharedUI theme is internal, and this
        // is the one config entry whose TYPE comes from it. Nothing outside the assembly reads it.
        internal static ConfigEntry<FrameStyle> frameStyle;


        // Hall of Arms: VikingOS's own equipment slots (HallOfArms/). Auto = on unless AzuExtendedPlayerInventory is installed.
        internal static ConfigEntry<HallOfArms.ArmsEngineMode> hallOfArmsEngine;
        internal static ConfigEntry<bool> hallOfArmsExtraUtility;
        internal static ConfigEntry<int> hallOfArmsArrowSlots;
        internal static ConfigEntry<KeyboardShortcut>[] hallOfArmsQuickKeys;
        internal static ConfigEntry<bool> hallOfArmsPanel;
        internal static ConfigEntry<HallOfArms.ArmsPreset> hallOfArmsArrangement;
        internal static ConfigEntry<HallOfArms.HallLook> hallOfArmsLook;
        internal static ConfigEntry<float> hallOfArmsScale;
        internal static ConfigEntry<bool> hallOfArmsGlow;
        internal static ConfigEntry<bool> hallOfArmsOutlines;
        internal static ConfigEntry<bool> hallOfArmsDressOnDrop;
        internal static ConfigEntry<KeyboardShortcut> hallOfArmsKey;

        // ---- 3 - Theme Colours -------------------------------------------------------------------------
        //
        // Client-only, deliberately unsynced - a server has no business dictating another player's colours.
        public static ConfigEntry<Color> uiGoldColour;
        public static ConfigEntry<bool> uiDeriveTones;
        public static ConfigEntry<Color> uiMetalShadow;
        public static ConfigEntry<Color> uiMetalHighlight;
        public static ConfigEntry<Color> uiPanelColour;
        public static ConfigEntry<float> uiPanelOpacity;
        public static ConfigEntry<Color> uiTextColour;
        public static ConfigEntry<Color> uiMutedTextColour;

        // ---- 4 - Text Sizes ----------------------------------------------------------------------------
        //
        // One proportional zoom, one flat delta for everything, and then a delta PER KIND OF TEXT. The last
        // group is the answer to "not one size cascades here": before 0.9.0 there were two dials for twelve
        // styles, so making buttons readable meant making the whole window bigger.
        public static ConfigEntry<float> uiTextScale;
        public static ConfigEntry<int> uiFontSizeDelta;
        public static ConfigEntry<int> uiTitleSizeDelta;
        public static ConfigEntry<int> uiSubTitleSizeDelta;
        public static ConfigEntry<int> uiHeaderSizeDelta;
        public static ConfigEntry<int> uiButtonSizeDelta;
        public static ConfigEntry<int> uiRowSizeDelta;
        public static ConfigEntry<int> uiFooterSizeDelta;
        public static ConfigEntry<int> uiFieldSizeDelta;

        // Where the chat control strip docks.
        public enum ChatStripPlacement { Side, Top, Bottom }

        public static ConfigEntry<ChatStripPlacement> chatStripPlacement;

        // How strict the GIF search's safety filter is. There is deliberately no "off": the filter is the
        // server's to tighten or loosen, not to remove. See GifSearch.ContentFilter.
        public enum GifContentFilter { Low, Medium, High }

        // How deep LayoutDiscovery walks each UI root.
        public static ConfigEntry<int> layoutDepth;

        // The server's master switch for chat. Read once per session and then frozen.
        public static ConfigEntry<bool> chatEnabled;
        public static ConfigEntry<bool> alwaysShout;

        // A shout that does not pin you on everyone's map (Chat/HiddenShout.cs): the player's wish is local, whether hiding is
        // allowed at all is the server's (it changes what other players see).
        public static ConfigEntry<bool> hideShoutPosition;
        public static ConfigEntry<bool> allowHiddenShouts;

        // Each player's own chat colours, one per channel (Chat/ChatColours.cs). Alpha 0 = leave the channel's colour as it is.
        public static ConfigEntry<Color> chatColourSay;
        public static ConfigEntry<Color> chatColourShout;
        public static ConfigEntry<Color> chatColourWhisper;
        public static ConfigEntry<Color> chatColourGuild;
        public static ConfigEntry<Color> chatColourGroup;

        public static ConfigEntry<float> chatTextSize;

        // Whether the chat history is clipped to the chat box. See ChatWindowFix.ApplyLogClip for why
        // vanilla's overflow was tolerable at 18pt and is not at ours.
        public static ConfigEntry<bool> chatLogClipped;

        // How big an emote draws, as a multiple of a line of chat text. See EmoteRenderer.Scale for why it
        // is a multiple rather than a pixel size, and what caps the top of the range.
        public static ConfigEntry<float> chatEmoteSize;
        public static ConfigEntry<bool> embeddedEmoji;

        // A shortcode typed in full closes itself - see EmojiPicker.CloseTypedShortcodes.
        public static ConfigEntry<bool> chatCompleteEmoji;

        // Hover an emote in the log to see it big - see ChatOverhaulWindow.DrawEmoteZoomTooltip.
        public static ConfigEntry<bool> chatZoomEmotes;

        // GIF search and sharing (Chat/Gif*.cs). The key and the two display switches are the player's own;
        // whether GIFs may be shared at all, and how strict the safety filter is, are the server's.
        public static ConfigEntry<string> gifApiKey;
        public static ConfigEntry<bool> gifShowShared;
        public static ConfigEntry<bool> gifAutoShow;
        public static ConfigEntry<string> gifCustomerId;
        public static ConfigEntry<bool> gifAllowShared;
        public static ConfigEntry<GifContentFilter> gifContentFilter;
        public static ConfigEntry<bool> chatLog;

        // Compatibility overrides. LOCAL, and deliberately an exception to "chat is the server's": it does
        // not change what chat DOES, it decides which chat implementation your own client draws.
        public static ConfigEntry<bool> killKgChat;

        // ---- 6 - HUD Widgets ---------------------------------------------------------------------------
        //
        // Positions are stored as FRACTIONS of the screen so they hold through a resolution change - our own
        // widgets cannot ride layout.json, but they can follow its philosophy.
        public static ConfigEntry<bool> hudClock;
        public static ConfigEntry<bool> hudWeight;
        public static ConfigEntry<bool> hudCompass;
        public static ConfigEntry<float> hudClockX;
        public static ConfigEntry<float> hudClockY;
        public static ConfigEntry<float> hudWeightX;
        public static ConfigEntry<float> hudWeightY;
        public static ConfigEntry<float> hudCompassX;
        public static ConfigEntry<float> hudCompassY;
        public static ConfigEntry<float> hudClockScale;
        public static ConfigEntry<float> hudWeightScale;
        public static ConfigEntry<float> hudCompassScale;

        // The quest tracker is a fourth widget, drawn from the same machinery (anchors, snapping, the grip), its content from the quest mod
        // when that mod is installed (UI/HudWidgets.cs, the hosted widget). Its five settings keep their 0.12 keys (the owner, 2026-12-13).
        public static ConfigEntry<bool> hudQuestTracker;
        public static ConfigEntry<float> hudQuestTrackerX;
        public static ConfigEntry<float> hudQuestTrackerY;
        public static ConfigEntry<float> hudQuestTrackerScale;
        public static ConfigEntry<float> hudQuestTrackerOpacity;

        // What the compass points at besides north. Read straight off the minimap's own pin list, so these
        // switches govern every mod's pins as well as vanilla's - see CompassPins.
        // Vanilla writes each buff's name vertically reading BOTTOM TO TOP; this turns them to read down.
        public static ConfigEntry<bool> hudSeNamesDown;

        public static ConfigEntry<bool> hudCompassPins;
        public static ConfigEntry<bool> hudCompassPlayers;
        public static ConfigEntry<bool> hudCompassPinLabel;
        public static ConfigEntry<float> hudCompassPinRange;
        public static ConfigEntry<int> hudCompassPinLimit;
        public static ConfigEntry<float> hudCompassPinSize;

        // The item-share box. NEGATIVE means "never moved", and an unmoved box docks itself.
        public static ConfigEntry<float> shareBoxX;
        public static ConfigEntry<float> shareBoxY;

        // The trade window. Pixels rather than fractions - it opens on demand and clamps itself on screen.
        public static ConfigEntry<float> tradeWindowX;
        public static ConfigEntry<float> tradeWindowY;


        // Bookkeeping, not a preference: which generation of the shipped default arrangement this profile
        // has already had applied. Deliberately NOT in PresetEntries - a preset describes a screen, and
        // "the default has been applied" is a fact about this install, not part of what a screen looks like.
        // Loading a preset that carried it would re-run the first-run placement over the preset that just
        // loaded. See Layout/LayoutDefaults.cs.
        public static ConfigEntry<int> layoutDefaultsGeneration;
        public static ConfigEntry<bool> hudCornerApplied;

        // The shipped layouts' bookkeeping - same reasoning, same exclusion from PresetEntries. See
        // Layout/ShippedLayout.cs and UI/ShippedLayoutPrompt.cs.
        public static ConfigEntry<int> wonderlandOffered;
        public static ConfigEntry<int> wonderlandExtracted;
        public static ConfigEntry<bool> exampleLayouts;
        internal static ConfigEntry<bool> menuPackUse;     // 9 - Main Menu (0.13.0): the player's own; the patcher reads them from the .cfg text
        internal static ConfigEntry<bool> studioCardOnStart;
        internal static ConfigEntry<int> menuSceneCap;
        internal static ConfigEntry<bool> startJoins;      // 9 - Main Menu (0.13.1): the player's own (Menu/StartJoin.cs)
        // 10 - Nearby Chests (0.13.0): the switch and the range are the server's (hard rule 4); the window's place is the player's
        internal static ConfigEntry<bool> nearbyChests;
        internal static ConfigEntry<float> nearbyChestsRange;
        internal static ConfigEntry<float> nearbyWindowX, nearbyWindowY;
        public static ConfigEntry<int> exampleModdedServerExtracted;
        public static ConfigEntry<int> exampleSplitViewExtracted;

        // Layout edit mode.
        public static ConfigEntry<KeyboardShortcut> layoutEditorKey;
        public static ConfigEntry<bool> layoutTransformInPlace;
        public static ConfigEntry<bool> layoutReflowGrids;
        public static ConfigEntry<bool> layoutUprightText;
        public static ConfigEntry<bool> layoutSnap;
        public static ConfigEntry<float> layoutSnapDistance;
        public static ConfigEntry<bool> layoutSectionMode;

        // Where the VikingOS menu sits and whether it is rolled up.
        public static ConfigEntry<float> layoutMenuX;
        public static ConfigEntry<float> layoutMenuY;
        public static ConfigEntry<bool> layoutMenuOpen;

        // Diagnostics. Off by default and local. FEATURE-HEALTH warnings are deliberately NOT gated on this.
        public static ConfigEntry<bool> debugLogging;
        public static ConfigEntry<bool> debugOverlay;

        // VikingOS's own settings file, for settings bound later (VikingWidgets binds a registered widget's place at registration).
        internal static ConfigFile SettingsFile { get; private set; }

        public static void Init(ConfigFile config)
        {
            SettingsFile = config;
            LoadLegacy(config);

            serverConfigLocked = config.Bind("1 - General", "Lock Configuration", true,
                "If on, the configuration is locked and can be changed by server admins only.");
            configSync.AddLockingConfigEntry(serverConfigLocked);

            // ---- 2 - Theme -----------------------------------------------------------------------------

            goldTheme = BindLocal(config, "2 - Theme", "Gold Theme",
                Legacy("2 - UI Theme", "Gold Theme", true),
                "The master switch for everything VikingOS paints onto VALHEIM's own interface: the black-and-gold panel re-skin and the ornate frames. Turn it off and the game's UI looks exactly as it did before you installed the mod - while KEEPING the chat window, emoji, item sharing and the whole layout editor, none of which are decoration. Toggles live. This is the setting for 'I want the features, not the look'.");
            goldTheme.SettingChanged += (_, __) => UI.PanelTheme.OnToggled();

            themePanels = BindLocal(config, "2 - Theme", "Theme Inventory Panels",
                Legacy("2 - UI Theme", "Theme Inventory Panels", true),
                "Re-skins the inventory, container, crafting and item-info panel backgrounds in the VikingOS colours (whole panels, never a mix of vanilla and themed). Toggles live, so you can compare in play. Bars, slots and icons are never touched. Ignored while Gold Theme is off.");
            themePanels.SettingChanged += (_, __) => UI.PanelTheme.OnToggled();

            giltFrames = BindLocal(config, "2 - Theme", "Ornate Frames",
                Legacy("2 - UI Theme", "Gilt Frames", true),
                "Draws the ornate frame - rails, carved corners, crests, the same one the chat window wears - around the inventory and character screen, on the panels' own edges. Independent of the panel re-skin, so you can have the frames on vanilla wood or a themed panel with no frame. Ignored while Gold Theme is off.");

            // FOUR CARVINGS, ONE SET OF METRICS. Every style uses the same rail thickness, corner tile and
            // crest box, so switching never reflows a window - which is what makes this a look rather than a
            // layout change, and why it can be flipped mid-game without anything moving under the cursor.
            frameStyle = BindLocal(config, "2 - Theme", "Frame Style", FrameStyle.Gilt,
                "Which carving the ornate frames are cut from. GILT is the original: a polished double rail with acanthus corners and a palmette crest. RUNIC is a broad chiselled band with square shoulders, a cut bind-rune at each corner and drilled pits along the edges - the most austere of the four. SERPENT braids two strands down every rail and resolves them into a beast head biting each corner. IRONBOUND is a heavy riveted strap with a bracket at each corner and a shield boss at the crest. All four are drawn at the same size, so switching moves nothing - and all four take their metal from the colours below, so a silver serpent or a black iron rune band is a second setting away.");

            // ---- 3 - Theme Colours ---------------------------------------------------------------------

            uiGoldColour = BindLocal(config, "3 - Theme Colours", "Metal Colour",
                Legacy("2 - UI Theme", "UIGoldColour", new Color(0.80f, 0.62f, 0.26f, 1f)),
                "The metal every frame, rail and heading is made of. Unless you turn off the derived tones below, the shadow and highlight are worked out from this one colour - so silver, bronze, verdigris or blued steel is a single change. Applies live.");

            uiDeriveTones = BindLocal(config, "3 - Theme Colours", "Derive Metal Tones", true,
                "While on, the metal's shadow and highlight are derived from Metal Colour, which is what keeps a recolour looking like one material. Turn it off to set both by hand below - useful for a metal that is not a simple tint of one colour, such as a dark iron with a cold blue sheen.");

            uiMetalShadow = BindLocal(config, "3 - Theme Colours", "Metal Shadow", new Color(0.26f, 0.17f, 0.05f, 1f),
                "The deep tone in the carved parts of the frame. Ignored unless Derive Metal Tones is off.");

            uiMetalHighlight = BindLocal(config, "3 - Theme Colours", "Metal Highlight", new Color(1.00f, 0.94f, 0.72f, 1f),
                "The bright tone where the light catches the frame, and the colour of window titles. Ignored unless Derive Metal Tones is off. THIS IS THE ONE TO BRING DOWN if the headings read as too bright.");

            // THE ANSWER TO "this is too dark". Until 0.9.0 the window fill was a hardcoded near-black with
            // no setting anywhere, and the only colour a player could reach was the metal on top of it.
            uiPanelColour = BindLocal(config, "3 - Theme Colours", "Panel Colour", new Color(0.075f, 0.065f, 0.051f, 1f),
                "The background of every VikingOS window and re-skinned panel. The default is the warm near-black the mod shipped with. Raise it for a lighter, parchment-ish interface; the buttons, list rows and text fields are all derived from it, so they lighten with it instead of staying black on a pale panel. While the UO Art Skin is drawing the inventory panels this does not reach them, because the picture is the panel; it still colours the VikingOS windows and the badges.");

            uiPanelOpacity = BindLocalRanged(config, "3 - Theme Colours", "Panel Opacity", 0.955f,
                "How solid the window backgrounds are. 1 is opaque; lower it to let the game show through. Below about 0.5 the text starts competing with whatever is behind it. While the UO Art Skin is drawing the inventory panels this does not reach them: the picture sets its own transparency.", 0.15f, 1f);

            uiTextColour = BindLocal(config, "3 - Theme Colours", "Text Colour", new Color(0.90f, 0.86f, 0.75f, 1f),
                "The main body text in VikingOS windows - values, list rows, field contents.");

            uiMutedTextColour = BindLocal(config, "3 - Theme Colours", "Muted Text Colour", new Color(0.60f, 0.56f, 0.48f, 1f),
                "The quieter text: labels, hints, footers and notes. Keep it dimmer than Text Colour or the two stop being distinguishable, which is the whole job they do.");

            // RE-SKINNING VALHEIM'S OWN PANELS IS NOT A PER-FRAME JOB, so unlike everything the theme draws
            // itself these do not pick a colour change up on their own. PanelTheme paints a sprite once and
            // then leaves it alone; without this the new colour arrives "whenever you happen to reopen the
            // inventory". All three descriptions above promise the change applies live, and this is what
            // makes that true.
            //
            // ⚠️ OnColourChanged, NOT OnToggled - see the note on it. Hooking the on/off handler meant a
            // colour change with the theme SWITCHED OFF ran a full restore-and-sweep once per slider notch,
            // and a colour change with it ON ran an Apply that (until 0.9.2) re-skinned nothing at all.
            // That second half is the *"background color selection does nothing"* report.
            //
            // Deliberately NOT hooked on the text colours: those are GUIStyle fields the theme rebuilds
            // every frame anyway, and re-skinning the whole inventory to change a label would be wasted work.
            uiGoldColour.SettingChanged += (_, __) => UI.PanelTheme.OnColourChanged();
            uiPanelColour.SettingChanged += (_, __) => UI.PanelTheme.OnColourChanged();
            uiPanelOpacity.SettingChanged += (_, __) => UI.PanelTheme.OnColourChanged();

            // ---- 4 - Text Sizes ------------------------------------------------------------------------

            uiTextScale = BindLocal(config, "4 - Text Sizes", "Text Scale",
                Legacy("2 - UI Theme", "UITextScale", 1.05f),
                "Scales all text in VikingOS windows, and the layout around it. 1 is the theme's designed size. This is the proportional zoom - use it to make everything bigger at once, and the per-kind settings below to change the balance between them.");

            uiFontSizeDelta = BindLocal(config, "4 - Text Sizes", "All Text Size",
                Legacy("2 - UI Theme", "UIFontSizeDelta", 3),
                "FLAT points added to every text size, applied after Text Scale. 0 = the theme's own base sizes. Every setting below is added ON TOP of this one, so this stays the single dial for 'a bit bigger everywhere'.");

            // The old single heading delta fed all three heading styles, so it migrates into all three -
            // anyone who had set it keeps exactly the proportions they had, and can now pull them apart.
            int legacyHeading = Legacy("2 - UI Theme", "UIHeadingSizeDelta", 0);

            uiTitleSizeDelta = BindLocal(config, "4 - Text Sizes", "Window Title Size", legacyHeading,
                "FLAT points added to WINDOW TITLES only, on top of All Text Size. Negative shrinks them. The title band resizes itself to match, so nothing clips. Use it when the body text is right but the titles are shouting.");

            uiSubTitleSizeDelta = BindLocal(config, "4 - Text Sizes", "Sub-Title Size", legacyHeading,
                "FLAT points added to SUB-TITLES only - the larger gold headings inside a window - on top of All Text Size.");

            uiHeaderSizeDelta = BindLocal(config, "4 - Text Sizes", "Small Label Size", legacyHeading,
                "FLAT points added to the SMALL GOLD LABELS only - the caps headings over the chat strip, the pickers and each column of the trade window - on top of All Text Size.");

            uiButtonSizeDelta = BindLocal(config, "4 - Text Sizes", "Button Text Size", 0,
                "FLAT points added to BUTTON text only, on top of All Text Size. The chat button bar divides the width it has between five buttons, so this is the setting for 'the labels are too small to read' without enlarging the whole window.");

            uiRowSizeDelta = BindLocal(config, "4 - Text Sizes", "List Row Size", 0,
                "FLAT points added to LIST ROWS only - the layout editor's element list, the player list, the emoji footer - on top of All Text Size.");

            uiFooterSizeDelta = BindLocal(config, "4 - Text Sizes", "Footer Size", 0,
                "FLAT points added to the FOOTER line at the bottom of a window, on top of All Text Size. The footer band resizes itself to match.");

            uiFieldSizeDelta = BindLocal(config, "4 - Text Sizes", "Input Field Size", 0,
                "FLAT points added to TEXT FIELDS only - the layout editor's search and preset name boxes - on top of All Text Size.");

            // ---- 5 - Chat ------------------------------------------------------------------------------

            chatEnabled = BindServerOwned(config, "5 - Chat", "Enable VikingOS Chat",
                Legacy("3 - Chat", "Enable VikingOS Chat", true),
                "The server's master switch for everything VikingOS does to chat: the shout and emoji strip, the emoji picker and autocomplete, drag-and-drop item sharing, emote rendering and Always Shout. Turn it off and every player on this server keeps Valheim's own chat, untouched - useful when the server already runs another chat mod. Server-owned and read ONCE, when a player joins, so a change here needs a SERVER RESTART to take effect; it cannot be flipped mid-session, because half the overhaul is installed while the game is starting up. Leave it at true unless you have a reason not to. Two things it deliberately does NOT switch off, because neither reaches another player: the fix that stops shouts being rewritten in CAPITALS (removed from the game's code at load, so there is nothing to put back) and each player's own Chat Text Size.");

            shareEmotes = BindServerOwned(config, "5 - Chat", "Share Emotes",
                Legacy("3 - Chat", "Share Emotes", true),
                "While on, PNG and GIF files the admin drops into config/VikingOS/emotes/ on the SERVER are offered to every player, who then type :filename: in chat to use them. Turning it off publishes an empty emote list. Server-owned, like every chat rule. Reload live with the 'vikingos_emotereload' console command (admins only).");

            alwaysShout = BindServerOwned(config, "5 - Chat", "Always Shout",
                Legacy("3 - Chat", "Always Shout", false),
                "While on, every chat message you send goes out as Shout range regardless of typed /w or /s prefix, until you turn it back off. Server-owned: set it in wubarrk.VikingOS.cfg on the SERVER, the same way KG Chat is switched with EnableKGChat in MarketPlace.cfg.");

            hideShoutPosition = BindLocal(config, "5 - Chat", "Hide My Position When Shouting", false,
                "While on, your shouts carry no position: other players read them in chat, but no Shout pin appears on their map and no floating text marks where you stand - players without VikingOS included. Also the button beside Shout on the chat bar. Only while the server's Allow Hidden Shouts is on. It hides what a SHOUT gives away; if you share your position on the map, that still shows you.");

            allowHiddenShouts = BindServerOwned(config, "5 - Chat", "Allow Hidden Shouts", true,
                "Whether players on this server may shout without putting a pin on everyone's map (each player's own Hide My Position When Shouting). Server-owned: it changes what other players see, so it is the server's to decide. Turn it off and the server puts the real position back on every shout that passes through it, so a hidden shout pins again even from a client that ignores this setting.");

            const string colourNote = " Your own screen only. Fully transparent (alpha 0, the default) leaves it as it is; pick any colour with alpha above 0 to use it.";
            chatColourSay = BindLocal(config, "5 - Chat", "Say Colour", new Color(1f, 1f, 1f, 0f),
                "The colour your chat shows ordinary (said) lines in, in the chat log and above the speaker's head. Valheim's own is white." + colourNote);
            chatColourShout = BindLocal(config, "5 - Chat", "Shout Colour", new Color(1f, 0.92f, 0.016f, 0f),
                "The colour your chat shows shouts in, in the chat log and above the shouter's head. Valheim's own is yellow." + colourNote);
            chatColourWhisper = BindLocal(config, "5 - Chat", "Whisper Colour", new Color(0.89f, 0.61f, 1f, 0f),
                "The colour your chat shows whispers in: VikingOS's private /w messages (violet unless you pick one) and Valheim's own close-range whispers (grey)." + colourNote);
            chatColourGuild = BindLocal(config, "5 - Chat", "Guild Colour", new Color(0.4f, 0.8f, 1f, 0f),
                "The colour your chat shows guild chat in (the Guilds mod's /g). Only with that mod installed; otherwise unused. Unset, the Guilds mod's own colour is kept." + colourNote);
            chatColourGroup = BindLocal(config, "5 - Chat", "Group Colour", new Color(0.4f, 1f, 0.5f, 0f),
                "The colour your chat shows group chat in (the Groups mod's /p). Only with that mod installed; otherwise unused. Unset, the Groups mod's own colour is kept." + colourNote);

            embeddedEmoji = BindLocal(config, "5 - Chat", "Embedded Emoji Library",
                Legacy("3 - Chat", "Embedded Emoji Library", true),
                "The standard emoji set built into VikingOS: ~1,900 emojis under their usual :shortcodes: (:joy:, :fire:, :sob: - the same names Discord uses) plus an animated set that takes priority over its static twins. Type :name: in chat. Costs some video memory for the atlas; turn it off to keep only server emotes and your own emojipacks folder.");

            chatCompleteEmoji = BindLocal(config, "5 - Chat", "Complete Typed Emoji", true,
                "Type an emoji's full name after a colon - :smile, :wink, :fire - and it closes itself: the moment you press space, and again when the line is sent, so a shortcode you typed out in full is drawn as the picture without having to click it in the strip or remember the second colon. Only EXACT names are completed; a half-typed name is left alone for the strip to offer. Turn it off if you write things like 3:100 and would rather they stayed text.");

            chatLog = BindLocal(config, "5 - Chat", "Chat Transcript",
                Legacy("3 - Chat", "Chat Transcript", true),
                "Writes every chat message this machine sees to config/VikingOS/Chats/chat-YYYY-MM-DD.log, one file per day. On a SERVER that is every message it relays, which is the closest thing Valheim has to a shout log. The same folder holds outbox.txt: anything written into that file is broadcast to every player as a shout and the file is then emptied, which is how a headless server can talk without a console. Players see these lines in their chat under the name given; on a server running VikingOS only the server itself can send a line like that, but on a server without VikingOS such a line is only as trustworthy as that server.");

            chatStripPlacement = BindLocal(config, "5 - Chat", "Chat Button Bar",
                Legacy("3 - Chat", "Chat Button Bar", ChatStripPlacement.Top),
                "Where the VikingOS chat buttons sit. Top is one row above the chat box, which puts them next to the emoji picker and gives the chat log the full width. Bottom is the same row underneath. Side is the original column beside the chat box. Switching to or from Side widens or narrows the chat box once to match, which you can then adjust like any other layout change.");

            chatTextSize = BindLocalRanged(config, "5 - Chat", "Chat Text Size",
                Legacy("3 - Chat", "Chat Text Size", 18f),
                "Point size of the chat log and input text. Vanilla is 18, which reads small on a 1440p or 4K monitor. Applies live.", 12f, 40f);
            chatTextSize.SettingChanged += (_, __) => ChatOverhaul.ChatWindowFix.OnTextSizeChanged();

            chatEmoteSize = BindLocalRanged(config, "5 - Chat", "Emote Size", 2f,
                "How big emotes and GIFs draw in chat, as a multiple of a line of chat text. 1 is one line tall, which is what every version before 0.9.4 drew and is far too small to actually see an animation. Applies live, and follows Chat Text Size, so raising one does not un-size the other. The emote atlas stores cells 56 pixels tall, so past about 3 on a 1440p screen they are being enlarged beyond the detail that is there and will start to soften.",
                0.5f, 4f);
            chatEmoteSize.SettingChanged += (_, __) => ChatOverhaul.EmoteRenderer.ApplyScale();

            chatZoomEmotes = BindLocal(config, "5 - Chat", "Zoom Emotes On Hover", true,
                "Hover an emote or GIF in the chat log and it pops up big next to the cursor, decoded fresh from its own file rather than stretched from its small shared atlas cell - the cell is what caps Emote Size, so this is the way to actually see detail past that point. Moving off hides it again. Turn it off if the popups get in the way while you read fast-moving chat.");

            gifApiKey = BindLocal(config, "5 - Chat", "GIF Search API Key", string.Empty,
                "OPTIONAL - your own free KLIPY API key for GIF search (the GIF button, or /gif cat). VikingOS comes with a shared key, so search works out of the box; that key has one hourly allowance for everybody who uses it. If the GIF panel says the allowance is used up, or you want searches that are only yours, get a key at partner.klipy.com (create an account, add an app under API Keys) and paste it here. It stays on this machine and is used only to ask KLIPY for GIFs - the search runs from YOUR game, not the server's, which is what KLIPY's terms require. You do NOT need any key to SEE GIFs other players send.");

            gifShowShared = BindLocal(config, "5 - Chat", "Show Shared GIFs", true,
                "Load and show the GIFs other players share. Each one is fetched straight from KLIPY's servers by your game when it is shown (and never saved to disk), so turn this off if you do not want your game contacting KLIPY. With it off a shared GIF is just a line of text.");

            gifAutoShow = BindLocal(config, "5 - Chat", "Auto-Show Shared GIFs", true,
                "When a GIF is shared, pop it up big above the chat window for a few seconds, even with the chat hidden. Turn it off to see GIFs only when you hover their link in the chat log. Needs Show Shared GIFs.");

            // Hidden from the in-game screen (nobody should edit it) and never synced: an anonymous random id
            // KLIPY asks every app to send so it can tell users apart without knowing who they are.
            gifCustomerId = config.Bind("5 - Chat", "GIF Customer Id", string.Empty,
                new ConfigDescription("Anonymous random id sent to KLIPY with GIF searches (it asks for a stable one per user). Generated on first use; not your name or account.",
                    null, new SharedUI.ConfigManagerAttributes { Browsable = false }));

            gifAllowShared = BindServerOwned(config, "5 - Chat", "Allow Shared GIFs", true,
                "Whether players on this server may share GIFs in chat. Server-owned: it decides what everyone sees, so it is the server's to set. Turn it off and the GIF button greys out for everyone and any GIF a client does send is ignored. GIFs are fetched from KLIPY by each player's own game; the server only relays a short address, never a picture.");

            gifContentFilter = BindServerOwned(config, "5 - Chat", "GIF Content Filter", GifContentFilter.High,
                "How strictly KLIPY filters GIF search results for adult content: High (the default) is the strictest, Low the loosest. Server-owned, so one setting covers everybody on the server. KLIPY's own filter is good, not perfect - on a server with younger players keep it on High and consider turning Allow Shared GIFs off if something gets through.");

            chatLogClipped = BindLocal(config, "5 - Chat", "Chat Log Stays In The Box", true,
                "Keeps the chat history inside the chat box. Vanilla lets the log overflow its own window - the box only ever shows the newest few lines and the rest draw straight over the game above it, which at a raised Chat Text Size or Emote Size becomes a wall of text covering half the screen. With this on, what does not fit is simply not drawn; vanilla's own chat scrolling still pages older lines back into the box, and making the box taller shows more at once. Turn it off to get vanilla's overflow back. Applies live.");
            chatLogClipped.SettingChanged += (_, __) => ChatOverhaul.ChatWindowFix.OnLogClipChanged();

            // ---- 6 - HUD Widgets -----------------------------------------------------------------------

            hudClock = BindLocal(config, "6 - HUD Widgets", "Clock",
                Legacy("5 - HUD Widgets", "Clock", true),
                "A small VikingOS clock on the HUD: your local time, server time (EST), and the in-game day and time of day. Drag it anywhere while the cursor is free (inventory, chat or edit mode). Hides with the HUD (Ctrl+F3).");

            hudWeight = BindLocal(config, "6 - HUD Widgets", "Weight Meter",
                Legacy("5 - HUD Widgets", "Weight Meter", true),
                "A live carry-weight meter on the HUD - the 45/300 readout with a fill bar, without opening the inventory. Blinks red when overloaded, exactly like the inventory's own number. Drag it anywhere while the cursor is free. Hides with the HUD (Ctrl+F3).");

            hudCompass = BindLocal(config, "6 - HUD Widgets", "Compass", true,
                "A compass across the top of the screen: a sliding tape of the horizon centred on where you are looking, with the eight cardinal points and a bearing in degrees. North is lit, because north is the one you look for. It reads the CAMERA rather than your body, so it turns with the view rather than lagging behind it, and its bearings match the map's. Drag it anywhere while the cursor is free, and drag the corner grip to resize. Hides with the HUD (Ctrl+F3).");

            hudQuestTracker = BindLocal(config, "6 - HUD Widgets", "Quest Tracker", true,
                "The quests you have pinned to the screen, on a see-through panel. They come from the quest mod (QuestyMcTreasureface) when it is installed: with it, VikingOS hosts its pinned quests here; without it, nothing is shown. Drag it anywhere while the cursor is free (the inventory open, edit mode), and drag the corner grip to resize. Hides with the HUD (Ctrl+F3).");

            hudQuestTrackerOpacity = BindLocalRanged(config, "6 - HUD Widgets", "Quest Tracker Opacity", 0.45f,
                "How solid the panel behind the pinned quests is. 0 draws no panel at all, only the shadowed text, like the clock and the compass; 1 is as solid as a window. The text itself is always fully opaque.", 0f, 1f);

            hudSeNamesDown = BindLocal(config, "6 - HUD Widgets", "Buff Names Read Downward", true,
                "Valheim writes each status effect's name vertically beside its icon, reading BOTTOM TO TOP. While this is on, the names are turned to read top to bottom instead - the way a book spine reads - and modded buffs drawn through the same list get the same treatment. Turn it off for vanilla's upward text. Applies live.");

            hudCompassPins = BindLocal(config, "6 - HUD Widgets", "Compass Map Pins", true,
                "Show your map pins on the compass. Every pin the map knows about appears, whoever made it - your own markers, your death and your bed, boss stones, and the pins any other mod leaves behind, portals and shops included. A pin type you have hidden with the map's filter buttons is hidden here too, so the compass and the map always agree.");

            hudCompassPlayers = BindLocal(config, "6 - HUD Widgets", "Compass Players", true,
                "Show other players on the compass, as the same small red figure the map uses. Only players sharing their position appear, exactly as on the map.");

            hudCompassPinLabel = BindLocal(config, "6 - HUD Widgets", "Compass Pin Names", true,
                "Name whatever you have turned to face, underneath the compass, with how far away it is. Only the mark nearest the centre line is named - a caption on every pin would be a row of overlapping text.");

            hudCompassPinRange = BindLocalRanged(config, "6 - HUD Widgets", "Compass Pin Range", 0f,
                "How far away a pin can be and still show on the compass, in metres. 0 means no limit. Raise it to steer towards something across the map; lower it to clear the clutter of a busy base.", 0f, 10000f);

            hudCompassPinLimit = BindLocalRangedInt(config, "6 - HUD Widgets", "Compass Pin Limit", 24,
                "The most pins the compass will show at once. The nearest ones win, counted across the whole map rather than across what is in front of you - so the marks do not change as you turn.", 1, 100);

            hudCompassPinSize = BindLocalRanged(config, "6 - HUD Widgets", "Compass Pin Size", 1f,
                "How big the pin icons are on the compass, relative to the strip they sit in.", 0.4f, 2f);

            hudClockX = BindLocal(config, "8 - Window Positions", "Clock X",
                Legacy("10 - Window Positions", "Clock X", 0.45f),
                "Where the clock sits, as a fraction of screen width (0 = left edge, 1 = right). Drag the widget to move it - this just remembers where you left it.");
            hudClockY = BindLocal(config, "8 - Window Positions", "Clock Y",
                Legacy("10 - Window Positions", "Clock Y", 0.005f),
                "Where the clock sits, as a fraction of screen height (0 = top, 1 = bottom).");
            hudWeightX = BindLocal(config, "8 - Window Positions", "Weight Meter X",
                Legacy("10 - Window Positions", "Weight Meter X", 0.86f),
                "Where the weight meter sits, as a fraction of screen width.");
            hudWeightY = BindLocal(config, "8 - Window Positions", "Weight Meter Y",
                Legacy("10 - Window Positions", "Weight Meter Y", 0.72f),
                "Where the weight meter sits, as a fraction of screen height.");

            // Clear of the clock's default (0.45, 0.005, about 70px tall) so a fresh install does not open
            // with two widgets stacked on top of each other.
            hudCompassX = BindLocal(config, "8 - Window Positions", "Compass X", 0.395f,
                "Where the compass sits, as a fraction of screen width. Drag the widget to move it.");
            hudCompassY = BindLocal(config, "8 - Window Positions", "Compass Y", 0.078f,
                "Where the compass sits, as a fraction of screen height. The default clears the clock; set it to 0 to put the compass hard against the top edge.");

            hudClockScale = BindLocalRanged(config, "8 - Window Positions", "Clock Size",
                Legacy("10 - Window Positions", "Clock Size", 1f),
                "How big the clock is. Drag the gold grip in its bottom-right corner to resize - this just remembers where you left it. The box measures itself around the text, so it grows and shrinks as one piece.", 0.5f, 3f);
            hudWeightScale = BindLocalRanged(config, "8 - Window Positions", "Weight Meter Size",
                Legacy("10 - Window Positions", "Weight Meter Size", 1f),
                "How big the weight meter is. Drag the gold grip in its bottom-right corner to resize.", 0.5f, 3f);
            hudCompassScale = BindLocalRanged(config, "8 - Window Positions", "Compass Size", 1f,
                "How big the compass is. Drag the gold grip in its bottom-right corner to resize. A wider compass shows the same half-turn of horizon spread over more pixels, so the marks separate rather than the sweep changing.", 0.5f, 3f);

            // Right-anchored, like the weight meter: the tracker hangs from a fixed right edge, so it grows leftwards as its text does instead
            // of walking off the screen. 0.30 down is where VALtima's own plain tracker sits, so the switch between the two moves nothing.
            hudQuestTrackerX = BindLocal(config, "8 - Window Positions", "Quest Tracker X", 0.985f,
                "Where the quest tracker's right edge sits, as a fraction of screen width. Drag the widget to move it - this just remembers where you left it.");
            hudQuestTrackerY = BindLocal(config, "8 - Window Positions", "Quest Tracker Y", 0.30f,
                "Where the quest tracker's top sits, as a fraction of screen height.");
            hudQuestTrackerScale = BindLocalRanged(config, "8 - Window Positions", "Quest Tracker Size", 1f,
                "How big the quest tracker is. Drag the gold grip in its bottom-right corner to resize.", 0.5f, 3f);

            shareBoxX = BindLocal(config, "8 - Window Positions", "Share Item Box X",
                Legacy("10 - Window Positions", "Share Item Box X", -1f),
                "Where the Share Item box sits, as a fraction of screen width. Drag the box by its title bar to move it - this just remembers where you left it. Below zero means 'not placed yet', and an unplaced box docks itself beside your character panel wherever your layout puts it; set this back to -1 to get that behaviour again.");
            shareBoxY = BindLocal(config, "8 - Window Positions", "Share Item Box Y",
                Legacy("10 - Window Positions", "Share Item Box Y", -1f),
                "Where the Share Item box sits, as a fraction of screen height. Below zero means 'not placed yet' - see Share Item Box X.");

            tradeWindowX = BindLocal(config, "8 - Window Positions", "Trade Window X",
                Legacy("10 - Window Positions", "Trade Window X", 320f),
                "Where the trade window opens. Drag it by any empty part to move it - this just remembers where you left it.");
            tradeWindowY = BindLocal(config, "8 - Window Positions", "Trade Window Y",
                Legacy("10 - Window Positions", "Trade Window Y", 180f),
                "Where the trade window opens. Drag it by any empty part to move it - this just remembers where you left it.");
            nearbyWindowX = BindLocal(config, "8 - Window Positions", "Nearby Chests Window X", -1f,
                "Where the nearby-chests bag opens, in pixels from the left (-1: centred). Drag it by any empty part to move it.");
            nearbyWindowY = BindLocal(config, "8 - Window Positions", "Nearby Chests Window Y", -1f,
                "Where the nearby-chests bag opens, in pixels from the top (-1: centred).");
            nearbyChests = BindServerOwned(config, "10 - Nearby Chests", "Nearby Chests", true,
                "The nearby-chests bag: a button under the inventory opens one bag of every stack in the chests near the player, to take from and to put back into. Server-owned: the server decides which chests a player may use (its own view of where the player is, each chest's privacy and the wards, chests in use, the 48 nearest), and with this off the button is greyed for everyone.");
            nearbyChestsRange = BindServerOwned(config, "10 - Nearby Chests", "Range", 20f,
                "How far the nearby-chests bag reaches, in metres, from the player as the server sees them. At most 40 (a larger value counts as 40). Chests only: no carts, no ship holds.");


            layoutDefaultsGeneration = BindLocal(config, "8 - Window Positions", "Default Arrangement Applied", 0,
                "Bookkeeping. Which generation of VikingOS's shipped default arrangement this profile has already had. Set it back to 0 to have the default screen applied again on the next frame - which is also what the layout menu's \"Default arrangement\" button does. If a preset called \"Default\" exists it is used in preference to the built-in one, so saving your own screen under that name makes it the default.");

            hudCornerApplied = BindLocal(config, "8 - Window Positions", "Clock And Compass Corner Applied", false,
                "Bookkeeping. VikingOS 0.12.0 moved the clock and the compass to the bottom right corner once on this profile; this remembers that it did, so they stay wherever you put them afterwards. Set it to false to have them moved there once more (at once, while the game runs).");

            wonderlandOffered = BindLocal(config, "8 - Window Positions", "Wonderland Layout Offered", 0,
                "Bookkeeping. Which revision of the shipped Wonderland layout this profile has been asked about at the main menu. Set it back to 0 to be asked again the next time the menu loads.");

            wonderlandExtracted = BindLocal(config, "8 - Window Positions", "Wonderland Layout Extracted", 0,
                "Bookkeeping. Which revision of the shipped Wonderland layout has been copied into config/VikingOS/presets/. Set it back to 0 to restore the shipped file on the next visit to the main menu - the way back if you deleted or overwrote it.");

            // The VALtima Online layout's two entries ("VALtima Online Layout Offered" / "... Extracted") are no longer bound (0.13.0):
            // that mod's support was removed. BepInEx keeps their old lines in the file untouched; nothing reads them.

            exampleModdedServerExtracted = BindLocal(config, "8 - Window Positions", "Example Modded Server Layout Extracted", 0,
                "Bookkeeping. Which revision of the \"Example: Modded Server\" demo layout has been copied into config/VikingOS/presets/ (only while Example Layouts is on). Set it back to 0 to have the shipped file written again - the way back if you deleted or overwrote it.");

            exampleSplitViewExtracted = BindLocal(config, "8 - Window Positions", "Example Split View Layout Extracted", 0,
                "Bookkeeping. Which revision of the \"Example: Split View\" demo layout has been copied into config/VikingOS/presets/ (only while Example Layouts is on). Set it back to 0 to have the shipped file written again - the way back if you deleted or overwrote it.");

            layoutMenuX = BindLocal(config, "8 - Window Positions", "Layout Menu X",
                Legacy("10 - Window Positions", "Layout Menu X", 24f),
                "Drag the VikingOS menu by any empty part to move it - this just remembers where you left it.");
            layoutMenuY = BindLocal(config, "8 - Window Positions", "Layout Menu Y",
                Legacy("10 - Window Positions", "Layout Menu Y", 24f),
                "Drag the VikingOS menu by any empty part to move it - this just remembers where you left it.");
            layoutMenuOpen = BindLocal(config, "8 - Window Positions", "Layout Menu Open",
                Legacy("10 - Window Positions", "Layout Menu Open", true),
                "Whether the VikingOS menu is expanded or rolled up to its title pill. Click the arrow button at the bottom of the menu to change it.");

            // ---- 7 - Layout ----------------------------------------------------------------------------

            // The owner's two picks of 2026-12-13, shipped as demos: off unless a player switches them on; then they appear in the F10
            // preset row and load like any preset. Nothing is applied by switching this on. The files carry no theme, colour, text-size
            // or chat entries (the lead's decision, 2026-12-13: they move the HUD only), and a preset load leaves an entry it does not
            // carry alone (LayoutPresets.RestoreSettings).
            exampleLayouts = BindLocal(config, "7 - Layout", "Example Layouts", false,
                "Adds two example screens to the F10 preset row: \"Example: Modded Server\" (the bars and status effects by the minimap on the right) and \"Example: Split View\" (the bars on the left, the status effects under the minimap). Switching this on only lists them; a layout changes when you load one. The examples place the whole HUD (pieces they do not mention go back to their default spots); your colours, text sizes, chat settings and which widgets are switched on stay as they are.");
            exampleLayouts.SettingChanged += (_, __) => { if (exampleLayouts.Value) Layout.ShippedLayout.ExtractDemos(); };

            menuPackUse = BindLocal(config, MenuPack.MenuPackFile.Section, MenuPack.MenuPackFile.KeyUse, true,
                "Shows a server's menu pack, when one is installed: its title, background, music and loading-screen picture, the Valheim buttons it hides, and its cards on the start-up splash. A pack is files only (BepInEx/config/VikingOS/MenuPack, or a modpack's vikingos-menu.json); no pack code ever runs. Off: Valheim's own menu and splash. Read when the game starts.");
            studioCardOnStart = BindLocal(config, MenuPack.MenuPackFile.Section, MenuPack.MenuPackFile.KeyCard, true,
                "Shows the card \"A Thorium Wubarrk Production\" for two seconds before Valheim's own start-up logos: VikingOS's example of a splash card (a menu pack can add its own). Off: straight to Valheim's logos. Read when the game starts.");
            startJoins = BindLocal(config, MenuPack.MenuPackFile.Section, "Start Joins Your Server", true,
                "When Azumatt FastLink's server file (BepInEx/config/Azumatt.FastLink_servers.yml) holds one server, the main menu's Start button reads \"Join <server name>\" and joins it, with the file's password and character, and an \"Other Worlds\" button under it does what Valheim's Start Game does. FastLink itself is not needed. With no file, more than one server in it, or only FastLink's example servers, Start is Valheim's own.");
            menuSceneCap = BindLocal(config, MenuPack.MenuPackFile.Section, MenuPack.MenuPackFile.KeyCap, 10000,
                "The most build pieces a menu pack's scene may place behind the menu; past it the rest are left out, with one log line. A big scene makes the menu slower to appear. Read when the menu loads.");

            layoutEditorKey = BindLocal(config, "7 - Layout", "Edit Mode Key",
                Legacy("11 - Layout", "Edit Mode Key", new KeyboardShortcut(KeyCode.F10)),
                "Opens and closes layout edit mode, where you can drag any VikingOS-managed UI element to move it, scroll over it to resize it, and right-click it to reset it. Rebind freely - modifier combinations work, and None disables the hotkey in favour of the 'vikingos_layout edit' console command. Ignored while you are typing in chat, the console or a text field - except for function keys, which type nothing and so have nothing to stand down for.");

            layoutDepth = BindLocalRangedInt(config, "7 - Layout", "Element Depth",
                Legacy("11 - Layout", "Element Depth", 2),
                "How far into each UI panel the layout editor looks for things you can move. 2 lists panels and their major parts, which is what most screens want. 3 and 4 reach individual labels, icons and bar fills - far more entries, and the search box becomes the way you find anything. Nothing is lost by lowering it again: positions you have already set are remembered by name and return when you raise it.", 1, 5);
            layoutDepth.SettingChanged += (_, __) => Layout.LayoutEngine.RediscoverSoon();

            layoutTransformInPlace = BindLocal(config, "7 - Layout", "Scale And Rotate In Place",
                Legacy("11 - Layout", "Scale And Rotate In Place", true),
                "Unity scales and rotates a UI element around its PIVOT, and Valheim's pivots are rarely the centre - the health panel's is its top-left corner, so resizing it makes it slide down-right and rotating it swings it off the screen entirely. While this is on, VikingOS compensates so elements grow and turn about their own centre, which is what everyone means by 'make it bigger'. Turn it off only if you specifically want raw pivot behaviour.");

            layoutReflowGrids = BindLocal(config, "7 - Layout", "Re-Flow Grids On Resize",
                Legacy("11 - Layout", "Re-Flow Grids On Resize", true),
                "Valheim positions the slots in the hotbar and in every inventory grid by hand in code rather than with a Unity layout group, so resizing one of those boxes would otherwise change the box and leave the slots exactly where they were. With this on, VikingOS re-flows them to fit: make the hotbar narrower and it wraps onto a second row, make it wider and it unwraps. Only containers whose children really are a uniform grid are ever touched, and only after you have resized one. Reset the size and the game's own arrangement comes back.");

            layoutSnap = BindLocal(config, "7 - Layout", "Snap While Dragging",
                Legacy("11 - Layout", "Snap While Dragging", true),
                "While arranging, things snap to the screen's centre and edges, to the edges and centres of other panels, and to the VikingOS clock, weight meter and compass - with a gold guide line across the screen showing what you lined up with. Applies to moving an element, to dragging a corner grip to resize one, and to dragging the HUD widgets. Hold Ctrl to drag freehand - no snapping - for as long as you hold it (Alt still works too).");

            layoutSnapDistance = BindLocalRanged(config, "7 - Layout", "Snap Distance", 8f,
                "How close, in screen pixels, an edge has to come to a guide before it snaps to it. Small values make snapping feel precise but hard to catch; large ones make it hard to place something deliberately NEAR an edge without landing on it. Raise it on a 4K screen, where the same distance is a smaller part of the picture.", 1f, 30f);

            // ⚠️ DEFAULT ON, AND THAT IS A CHANGE OF BEHAVIOUR FOR ANYONE UPGRADING - deliberately.
            //
            // Asked for as *"make it easier to lock on to and move whole sections at once"*. Before this,
            // the ONLY way to grab a whole panel by pointing at it was its 10-pixel red border band: the
            // pick rule is smallest-box-wins, and a panel's interior is wall to wall children, so aiming at
            // the inventory got you a slot. That band is still there and still works; it is just no longer
            // the only way in, because a ten-pixel target is a ten-pixel target.
            layoutSectionMode = BindLocal(config, "7 - Layout", "Grab Whole Sections", true,
                "While on, clicking anywhere inside a panel in edit mode picks up the WHOLE panel - everything in it moves together, which is almost always what you want. Hold Shift while you click to reach the individual piece under the cursor instead (this was Ctrl before 0.9.5 - Ctrl now drags freehand, without snapping). Turn this off to go back to the reverse: pieces by default, and the panel only by its red border. Either way, choosing a row from the list above always selects exactly that row.");

            layoutUprightText = BindLocal(config, "7 - Layout", "Keep Text Upright When Rotated",
                Legacy("11 - Layout", "Keep Text Upright When Rotated", true),
                "Rotating an element rotates everything inside it, labels included - so turning the health bar on its side turns its numbers on their side too. With this on, VikingOS cancels the rotation back out of the text and the ICONS: the numbers keep the position the rotation gave them, so they still travel along a vertical bar, but they stay the right way up and readable, and a rotated status effect row keeps its icons square instead of tipping every buff on its corner. Bar fills and panel backgrounds still turn with the panel, because those are the shape of the thing rather than something to read. Turn it off if you actually want everything to turn together.");

            // ---- 9 - Compatibility ---------------------------------------------------------------------

            killKgChat = BindLocal(config, "9 - Compatibility", "Disable KG Chat",
                Legacy("4 - Compatibility", "Disable KG Chat", true),
                "KG Chat (bundled inside KG Marketplace & Server NPCs) replaces Valheim's chat outright - it DESTROYS the vanilla Chat component, deactivates the vanilla input field and unregisters vanilla's ChatMessage RPC, then installs its own. VikingOS cannot skin, extend or coexist with what is no longer there. While this is on, VikingOS stops that swap from ever happening; the rest of KG Marketplace - the marketplace, NPCs, quests, everything else - is untouched and works normally. NOTE: if you run the server, the tidier fix is KG's own switch - set EnableKGChat=false in the server's MarketPlace.cfg (it defaults to true and is server-side only, so it cannot be set from a client). This setting is for when you are NOT the admin. Turn it OFF to keep KG Chat and give up VikingOS's chat features.");

            // ---- 10 - Hall of Arms ----------------------------------------------------------------------

            hallOfArmsEngine = BindLocal(config, "10 - Hall of Arms", "Slots", HallOfArms.ArmsEngineMode.Auto,
                "Hall of Arms gives your equipment its own slots: three rows after your bag that hold what you wear (helm, chest, legs, cape, utility, trinket, and the slots of Jewelcrafting, Backpacks, BowsBeforeHoes and Wings of the Valkyrie when they are installed) plus slots for your arrows and three quick slots. Auto turns it on unless AzuExtendedPlayerInventory is installed; then VikingOS stays out of its way and only skins its panel. Off empties the rows into your bag (gear stays worn) and gives the inventory back to vanilla. Before removing VikingOS, set this to Off or type vikingos_slots_unpack, or Valheim will drop whatever is still in the rows at your feet.");

            hallOfArmsExtraUtility = BindLocal(config, "10 - Hall of Arms", "Wishbone and Demister Slots", true,
                "The Wishbone and the Demister (Wisplight) get slots of their own, so both can be worn alongside whatever is in the Utility slot (a Megingjord, say). Off: they are plain Utility items again, one at a time, as in vanilla.");

            hallOfArmsArrowSlots = BindLocalRangedInt(config, "10 - Hall of Arms", "Arrow Slots", HallOfArms.ArrowSlots.DefaultCount,
                "How many slots hold arrows and bolts, so they stay out of your bag; your bow shoots from them first, Arrows 1 then Arrows 2 and so on, and from the bag after. 0 turns them off. Lower it while arrows sit in a slot that goes away and they move to your bag.",
                0, HallOfArms.ArrowSlots.Max);
            // Any thread may change a setting; the engine only notes it and its own Tick does the work.
            hallOfArmsArrowSlots.SettingChanged += (_, __) => HallOfArms.ArmsEngine.SlotsChanged();

            hallOfArmsQuickKeys = new ConfigEntry<KeyboardShortcut>[3];
            KeyCode[] quickDefaults = { KeyCode.Z, KeyCode.X, KeyCode.C };
            for (int i = 0; i < hallOfArmsQuickKeys.Length; i++)
            {
                hallOfArmsQuickKeys[i] = BindLocal(config, "10 - Hall of Arms", $"Quick Slot {i + 1} Key", new KeyboardShortcut(quickDefaults[i], KeyCode.LeftAlt),
                    $"Uses whatever is in quick slot {i + 1} of the Hall of Arms pouch (drink the mead, eat the food, take up the tool), the way the hotbar keys use the bag's top row.");
            }

            hallOfArmsPanel = BindLocal(config, "10 - Hall of Arms", "Show Panel", true,
                "The Hall of Arms panel beside your inventory: every slot as a cell on the bag's edge (Compact), or your figure in a carved doorway with the slots round it (the other arrangements), plus the pouch and the rune stones. Off hides the panel (the slots still work; their cells then show nowhere, so keep it on unless you are testing).");
            // Preview is the default since 0.12.0 (owner, 2026-12-11: "default to a extended layout with the preview but no hall of arms").
            // Compact was the default in 0.11.4 (owner, 2026-12-06: "needs a way better extended inventory layout", "it seems to always
            // show UO"). A profile that already has this setting written keeps its value: BepInEx only uses the default for a new file.
            hallOfArmsArrangement = BindLocal(config, "10 - Hall of Arms", "Arrangement", HallOfArms.ArmsPreset.Preview,
                "Where the slots sit. Preview: the Compact panel with your live figure beside the slots, as wide as the space before the crafting panel allows (where there is no room for it, the panel is Compact). Compact: no figure, only the slots, as cells the size of the bag's own in a slim panel hung on the bag's edge, with the rune stones in a small row beneath and the pages opening beside it (Panel Scale does not apply). UoBody: in two columns either side of your figure, the way Ultima Online's paperdoll does it. (Strip, a column of wells beside the figure, was removed in 0.13.0 and is read as UO Body.) Grid: in three columns to the left of the figure. Each arrangement keeps its own socket moves from the layout editor (F10), and the Compact panel keeps its own place apart from the figure panel's.");
            // 0.12.0 (owner, 2026-12-11): every profile moves to the Preview arrangement ONCE, also one that had saved another. The mark
            // below is written in the same step, so a player who changes it back is never moved again.
            ConfigEntry<bool> previewApplied = BindLocal(config, "10 - Hall of Arms", "Preview Arrangement Applied", false,
                "Bookkeeping, leave it alone: VikingOS 0.12.0 switched Arrangement to Preview once on this profile. Setting it to false switches it once more at the next start.");
            if (!previewApplied.Value)
            {
                hallOfArmsArrangement.Value = HallOfArms.ArmsPreset.Preview;
                previewApplied.Value = true;
            }
            hallOfArmsLook = BindLocal(config, "10 - Hall of Arms", "Look", HallOfArms.HallLook.Auto,
                "The Hall of Arms panel's look: carved oak, iron bands, runes. (Leather, the other look until 0.13.0, drew art that came with another mod and was removed; every value draws the oak.)");
            hallOfArmsScale = BindLocalRanged(config, "10 - Hall of Arms", "Panel Scale", 0.85f,
                "The figure panel's size (UoBody, Grid). The Compact arrangement is always drawn at the bag's own cell size. The layout editor (F10) can move and scale either further, and remembers that per resolution.", 0.4f, 1.6f);
            hallOfArmsGlow = BindLocal(config, "10 - Hall of Arms", "Drag Glow", true,
                "While you carry an item, the sockets that take it glow and the rest dim.");
            hallOfArmsOutlines = BindLocal(config, "10 - Hall of Arms", "Empty Slot Outlines", true,
                "An empty socket shows a faint outline of what goes there.");
            hallOfArmsDressOnDrop = BindLocal(config, "10 - Hall of Arms", "Dress On Drop", true,
                "Drop an item on your figure and it goes to its slot (a weapon goes into your hand).");
            hallOfArmsKey = BindLocal(config, "10 - Hall of Arms", "Hall of Arms Key", new KeyboardShortcut(KeyCode.P),
                "Opens the Hall of Arms on its own, away from the inventory, to look at and change what you wear.");

            // ---- 99 - Debug ----------------------------------------------------------------------------

            debugLogging = BindLocal(config, "99 - Debug", "Debug Logging",
                Legacy("99 - Debug", "Debug Logging", false),
                "Verbose per-message and per-action logging to the BepInEx console: item shares sent and received, link resolution and why anything was rejected, drag detection, and panel visibility. Off by default because it is noisy. Toggle it live with the 'vikingos_debug' console command, which also prints a status summary.");
            debugOverlay = BindLocal(config, "99 - Debug", "Debug Overlay",
                Legacy("99 - Debug", "Debug Overlay", false),
                "Draws a compact live state readout in the chat panel: visibility gates, drag state, cached share count. Independent of Debug Logging - useful when the question is 'why is nothing happening' rather than 'what happened'.");

            _legacy = null;   // nothing reads it after Init, and it holds the whole old file
        }

        // ---- migrating the 0.8.x section names ---------------------------------------------------------
        //
        // Read the .cfg ONCE, raw, before anything is bound, and keep every (section, key) it holds. A moved
        // entry then binds with its old value as its DEFAULT, which is the whole trick: BepInEx still reads
        // the new key normally if it is already there, so this is idempotent - it does the work on the first
        // 0.9.0 launch and is a no-op on every launch after it, with no "have I migrated yet" flag to get
        // wrong.
        //
        // Parsed by hand rather than through BepInEx's own orphaned-entry table, which is internal and would
        // need reflection into another mod loader's private state to reach. A .cfg is an INI file; twelve
        // lines of parsing is cheaper than a reflection contract that breaks on a BepInEx update.
        private static Dictionary<string, string> _legacy;

        private static void LoadLegacy(ConfigFile config)
        {
            _legacy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                string path = config.ConfigFilePath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

                string section = string.Empty;

                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;

                    if (line[0] == '[' && line[line.Length - 1] == ']')
                    {
                        section = line.Substring(1, line.Length - 2).Trim();
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    _legacy[LegacyKey(section, line.Substring(0, eq).Trim())] = line.Substring(eq + 1).Trim();
                }
            }
            catch (Exception ex)
            {
                // A migration is a convenience, never a reason not to start. Worst case the player's old
                // theme settings return to their defaults, which is visible and fixable; a throw here would
                // take the whole mod down before a single window existed to explain it.
                Plugin.Log.LogWarning($"could not read the existing config for migration (non-fatal, 0.8.x settings may return to defaults). Reason: {ex.Message}");
            }
        }

        // U+0001 joins the two halves: a control character cannot appear in an INI section or key, so no
        // section/key pair can collide with another. Spelled as an escape to keep this file pure ASCII.
        private static string LegacyKey(string section, string key) => section + "\u0001" + key;

        private static T Legacy<T>(string oldSection, string oldKey, T fallback)
        {
            if (_legacy == null) return fallback;
            if (!_legacy.TryGetValue(LegacyKey(oldSection, oldKey), out string raw)) return fallback;

            try
            {
                return (T)TomlTypeConverter.ConvertToValue(raw, typeof(T));
            }
            catch
            {
                // A value we cannot parse is a value we should not guess at - fall back to the new default
                // rather than binding something arbitrary.
                return fallback;
            }
        }

        // ---- what a layout preset carries besides layout.json -----------------------------------------
        //
        // layout.json is only HALF a screen. It owns every vanilla element the engine moves, but VikingOS's
        // own widgets are not vanilla elements and cannot ride it - the clock, the weight meter, the compass
        // and the share box store screen FRACTIONS here instead, and the theme's colours and text metrics
        // decide how every VikingOS window draws. A preset that restored only layout.json would move the
        // panels and leave those exactly where they were, which reads as a preset that half worked.
        //
        // 0.9.1 adds what the compass points at - map pins, players, the caption, their range, count and
        // size. They are here for the same reason the compass's own switch is: whether the strip carries a
        // row of pin icons is part of what a saved screen LOOKS like, not a rule about how the mod behaves.
        //
        // 0.9.0 adds the compass and the whole colour/size set. THE FRAME STYLE TRAVELS WITH A PRESET and
        // the frame TOGGLES do not: which carving you chose is part of what a saved screen looks like, while
        // "ornate frames off entirely" is closer to a behaviour switch, and a preset that silently turned
        // the frames back on would be fighting the player rather than dressing their screen.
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
            // Other mods' widgets (VikingWidgets) are part of the screen too: their place, size and shown, after VikingOS's own.
            var all = new List<ConfigEntryBase>(OwnPresetEntries());
            all.AddRange(VikingWidgets.PresetEntries());
            return all.ToArray();
        }

        private static ConfigEntryBase[] OwnPresetEntries()
        {
            return new ConfigEntryBase[]
            {
                hudClock, hudWeight, hudCompass,
                hudClockX, hudClockY, hudWeightX, hudWeightY, hudCompassX, hudCompassY,
                hudClockScale, hudWeightScale, hudCompassScale,
                hudQuestTracker, hudQuestTrackerX, hudQuestTrackerY, hudQuestTrackerScale, hudQuestTrackerOpacity,
                hudCompassPins, hudCompassPlayers, hudCompassPinLabel,
                hudCompassPinRange, hudCompassPinLimit, hudCompassPinSize,
                shareBoxX, shareBoxY,
                layoutMenuX, layoutMenuY,
                tradeWindowX, tradeWindowY,

                frameStyle,
                uiGoldColour, uiDeriveTones, uiMetalShadow, uiMetalHighlight,
                uiPanelColour, uiPanelOpacity, uiTextColour, uiMutedTextColour,

                uiTextScale, uiFontSizeDelta,
                uiTitleSizeDelta, uiSubTitleSizeDelta, uiHeaderSizeDelta,
                uiButtonSizeDelta, uiRowSizeDelta, uiFooterSizeDelta, uiFieldSizeDelta,

                chatTextSize, chatEmoteSize, chatLogClipped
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
        // from the .cfg and is still synced - only the client-side UI for it is gone.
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
        // the inside). With twenty-one knobs in 0.9.0 that argument is no longer close.
        public static void ApplyTheme()
        {
            ThemeOptions o = ThemeOptions.Default;

            o.Frame = frameStyle != null ? frameStyle.Value : FrameStyle.Gilt;

            o.Metal = uiGoldColour.Value;
            o.DeriveTones = uiDeriveTones == null || uiDeriveTones.Value;
            o.Deep = uiMetalShadow != null ? uiMetalShadow.Value : o.Deep;
            o.Bright = uiMetalHighlight != null ? uiMetalHighlight.Value : o.Bright;
            o.Panel = uiPanelColour != null ? uiPanelColour.Value : o.Panel;
            o.PanelOpacity = uiPanelOpacity != null ? uiPanelOpacity.Value : o.PanelOpacity;
            o.Text = uiTextColour != null ? uiTextColour.Value : o.Text;
            o.MutedText = uiMutedTextColour != null ? uiMutedTextColour.Value : o.MutedText;

            o.Scale = uiTextScale.Value;
            o.BodyDelta = uiFontSizeDelta.Value;
            o.TitleDelta = uiTitleSizeDelta != null ? uiTitleSizeDelta.Value : 0;
            o.SubTitleDelta = uiSubTitleSizeDelta != null ? uiSubTitleSizeDelta.Value : 0;
            o.HeaderDelta = uiHeaderSizeDelta != null ? uiHeaderSizeDelta.Value : 0;
            o.ButtonDelta = uiButtonSizeDelta != null ? uiButtonSizeDelta.Value : 0;
            o.RowDelta = uiRowSizeDelta != null ? uiRowSizeDelta.Value : 0;
            o.FooterDelta = uiFooterSizeDelta != null ? uiFooterSizeDelta.Value : 0;
            o.FieldDelta = uiFieldSizeDelta != null ? uiFieldSizeDelta.Value : 0;

            GiltFrameTheme.EnsureBuilt(o);
        }

        // Local/unsynced entries - deliberately never registered with configSync. Used for per-client
        // preferences a server has no business overriding.
        private static ConfigEntry<T> BindLocal<T>(ConfigFile config, string section, string key, T defaultValue, string description)
        {
            return config.Bind(section, key, defaultValue, description);
        }

        private static ConfigEntry<float> BindLocalRanged(ConfigFile config, string section, string key, float defaultValue, string description, float min, float max)
        {
            return config.Bind(section, key, Mathf.Clamp(defaultValue, min, max),
                new ConfigDescription(description, new AcceptableValueRange<float>(min, max)));
        }

        private static ConfigEntry<int> BindLocalRangedInt(ConfigFile config, string section, string key, int defaultValue, string description, int min, int max)
        {
            return config.Bind(section, key, Mathf.Clamp(defaultValue, min, max),
                new ConfigDescription(description, new AcceptableValueRange<int>(min, max)));
        }
    }
}
