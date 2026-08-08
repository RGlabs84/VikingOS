# HANDOFF — VikingOS

**Last written 2026-08-08, at the end of the session that built 0.9.2.**
Read this first. Rewrite it at wrap-up.

> ⚠️ **THIS FILE SKIPS 0.9.0.** It was rewritten for 0.8.2, then 0.9.1, then this; the 0.9.0 session
> shipped four frame styles, the compass, per-style text sizes, the colour set and the config
> reorganisation **without updating this file**. The commit message on `185a243` is the only prose account
> of that release and is worth reading in full — `git show 185a243`. Everything below the 0.9.x sections
> is 0.8.x-era and still true unless a 0.9.x section says otherwise.

---

## Where things stand

**v0.9.2 is built and verified in the assembly. It has NOT been deployed, packaged, wired or run in
game.** Neither has 0.9.1, and neither has 0.9.0 — the frames, the compass, the per-style text sizes and
the colour set have still never been seen working. **That is now three releases of unverified UI work
stacked on each other, and 0.9.2 is the first of the three that is mostly BUG FIXES for things a tester
reported, so it is also the one where running it settles the most questions.**

**Of the three 0.8.0 features, TRADING's settlement path is tested and passing** — `vikingos_tradetest`,
32 checks, which found and fixed one real bug on its first run. **Presets passed in game. Whisper has a
harness (`vikingos_whispertest`) that has never been run**, and trading's negotiation half still needs a
second client.

> ⚠️ **THE STATE TABLE IN THE 0.9.1 HANDOFF WAS WRONG IN FOUR PLACES**, all of them checked on disk this
> session rather than carried forward. It claimed no 0.9.x zip existed (four did), it put the Wonderland
> client on 0.9.0 (it is on 0.9.1), it gave that profile's plugin folder as `VikingOS_BETA` (it is
> `Wubarrk-VikingOS_BETA`), and it listed only two git tags (`v0.9.1` was there too). **Verify this table against disk before trusting it** — `Get-Item ...
> .VersionInfo.FileVersion` on each dll takes ten seconds and this is the second handoff in a row where
> the table drifted.

| | |
|---|---|
| Version | `0.9.2` — bumped in the three places that must agree: `Plugin.PluginVersion`, csproj `<Version>`, `HexiumDist/manifest.json` |
| DLL | `0.9.2.0`, md5 `92ce4a4e5fbb46d277c980978cce6a91` — **`bin/Release` and `HexiumDist/plugins` identical (the csproj copies on build). Neither Gale profile has it and the server does not have it.** |
| Client | Gale profile `Barrk UI - Tester` → `BepInEx/plugins/VikingOS.dll` — **on 0.9.0.** A second profile carries it too: `Wonderland Client` → `BepInEx/plugins/Wubarrk-VikingOS_BETA/VikingOS.dll` — **on 0.9.1.** That one is not described anywhere else in this file — **find out what server it plays on before bumping it**, because `MinimumRequiredVersion` locks it out of anything running an older build. Not touched this session for exactly that reason. |
| Server | `profile-vikingos` — **STOPPED, wired to 0.8.2, four releases behind.** Mirrors **76 mods / 78 dlls** (the script mirrors whatever is live in the Gale profile the moment it runs). Doorstop points here. `profile-vikingos-min` (the two-mod rig) holds 0.9.0. |
| Package | **`HexiumDist/VikingOS_v0.9.2.zip`** — 4,973,238 bytes, md5 `257b610cdbb117c4331d6b9fed491080`. Six entries, FORWARD-SLASH paths (`plugins/VikingOS.dll`), built with `zipfile` rather than `Compress-Archive` for the reason in the standing rules. Gitignored; it is a RELEASE ASSET, not a commit. |
| Docs | README and CHANGELOG updated to 0.9.2. **0.9.1's CHANGELOG heading is `— Start of public beta`**, by instruction, and it is the first heading that is not `— Closed Beta`; 0.9.2's is `— Public beta`. The README badge and callout already said "Open Beta". |
| Git | **[RGlabs84/VikingOS](https://github.com/RGlabs84/VikingOS) — PRIVATE.** Tags `v0.7.0`, `v0.7.1`, `v0.9.1`, `v0.9.2`. **0.9.2 is committed, tagged and pushed** — `56f95dc` on `master` — and published as a GitHub release with the zip attached: <https://github.com/RGlabs84/VikingOS/releases/tag/v0.9.2>. Not on Thunderstore/Hexium; uploading there is still the user's call and has never been given. |
| Thunderstore name | `VikingOS_BETA` (in `manifest.json`) — the package identity; renaming it would create a separate listing |
| Test server | **stopped.** World `VikingDedi`, port 2486, password `barrktest` |

### 0.9.2 — six reported bugs and two features (2026-08-08). UNTESTED in game.

The whole list, verbatim: *"when trying to move ui elements the player is constantly attacking and
moving"*, *"emjois work but emjoi button in chat is broken and does nothing"*, *"comendium has no ui
applied to it"*, *"background color selction does nothing"*, *"background opacity does nothing"*,
*"audit all color and ui user options for correctness and function"*, *"make it easier to lock on to and
move whole sections at once"*, *"better snapping"*.

**1. Edit mode never took the game's input, only the cursor.** `SetActive` called
`UIFocus.SetWantsCursor` and stopped there — so every drag was a held left mouse button the game read as
an attack, every nudge was an arrow key, and the camera turned under the pointer. **`e.Use()` cannot fix
this and it is worth knowing why**: IMGUI events and ZInput are two independent readings of the same
physical button, so consuming one tells the game nothing. `Chat.HasFocus()` is the single gate both
`Player.TakeInput` (17774) and `PlayerController.TakeInput` (22606) open with, and UIFocus already
patches it.

- **`UIFocus` gained a THIRD registry, `SetBlocksGameInput`, rather than reusing `SetHasTextFocus`.** Both
  reach the same postfix, but they answer different questions and one caller needs them apart: the gate
  that stands a hotkey down while the player is typing. Nobody is typing in edit mode, and claiming text
  focus would jam that gate on for as long as the overlay was up — for an overlay whose only way out IS a
  hotkey, that is being locked in.
- **`LayoutEditor.TypingSomewhere` no longer calls `Chat.HasFocus()`.** It spells vanilla's own three
  lines out instead, because the standing rule bit again: once you patch a predicate you cannot use it to
  ask the original question, and edit mode is now one of the things that makes it true. A rebound LETTER
  key would otherwise open the editor and never close it.
- **Tab and M are handled BY the editor while it is up** (`HandlePanelKeys`), because the same gate is
  what vanilla's own panel hotkeys hang off — blocking input would otherwise have traded one bug for
  another, and "F10, then open the inventory and arrange it" is the entire workflow. Two keys only: the
  Compendium, Skills and Trophies are uGUI BUTTONS on the inventory screen and those never went through
  `TakeInput` at all. Gated on the same stand-downs vanilla applies, or Tab typed into the console would
  open the inventory behind it.

**2. The ☺ Emoji button had done nothing since 0.9.0, and the 0.9.0 watchdog is why.** `Watchdog` closes
the grid if it has not drawn in two frames; `ToggleBrowse` set `_browseOpen` without stamping
`_lastDrawnFrame`, which is `-1`. Unity runs Update before OnGUI, so the click landed in OnGUI of frame
N and Update of frame N+1 computed `N+1 - (-1)` and shot it before it had ever been given a frame to
paint in. Every click, forever, with no log line. One line: stamp the clock when the grid OPENS, not when
it first paints — two different moments and only one of them is under the watchdog's control.

**3. The Compendium is `InventoryGui.m_textsDialog`** — the object is `Inventory_screen/root/Texts`, its
component is `TextsDialog` and its own title reads "Valheim Compendium". Its background is
`Texts_frame/bkg`, sprite `woodpanel_texts`, an ordinary member of the family `PanelTheme` already
recognises. **It was never skipped by a rule; it was never walked**, because `Roots(gui)` named four
fields and it is a fifth. Skills, Trophies and Variants had the identical omission and are added with it.

> **THE FRAME NEEDED A DIFFERENT RULE FROM THE RE-SKIN, and this is the interesting half.** All four
> dialogs draw a full-screen `darken` Image and then their own panel over the inventory. `PanelFrame`
> merges OVERLAPPING boxes unconditionally — there is no way to draw two frames through each other and
> read them as two windows — so a 1200x800 dialog over the inventory would have produced ONE frame around
> the union of the dialog and everything it was covering. A gilt rectangle with a great deal of nothing
> inside it: the exact failure the coverage gate exists for, in its fifth disguise. So `Roots` (what we
> re-skin) and `CollectBackgrounds` (what is a box on screen right now) are now separate questions, and
> while a dialog is up it is the only thing framed. `PanelFrame` also had to learn to rescan the moment
> the active overlay CHANGES — its 0.25s timer plus dead-entry check cannot see it, because the old
> backgrounds are all still perfectly alive.

**4 and 5. Panel Colour and Panel Opacity did nothing to Valheim's panels, and it was one bug with two
names.** `Apply` re-ran on every colour change and changed nothing: its first pass only accepted an Image
whose sprite name began `woodpanel`, and after the first Apply every one of them is called
`VikingOS_Panel`; the second pass skips anything already in the ledger. Several hundred Images walked,
zero changed. Three fixes, and the middle one is the real one:

- **A ledgered Image is re-swapped**, with its recorded `Original` left alone — overwriting that with what
  we drew last time is the "never let a restore record its own output as the original" trap from 0.8.2.
  The ledger is asked BEFORE the sprite, so a null sprite cannot hide a panel we own from its own re-apply.
- **`PanelSprite`/`BadgeSprite` repaint in place and never destroy the Sprite.** Every argument to
  `Sprite.Create` there is a constant; only the pixels change, and they live in a texture every Image
  already points at THROUGH that sprite. So a repaint reaches panels this pass will not walk — closed
  tabs, another mod's copies, anything the ledger has forgotten. Destroying and re-creating was also
  actively unsafe: the first Image re-swapped in a pass killed the sprite every later Image was still
  holding, and `image.sprite` came back as Unity's fake-null.
- **The colour entries hook `OnColourChanged`, not `OnToggled`.** `OnToggled` was wrong in both
  directions: with the theme ON it took the (broken) Apply path, and with it OFF it took the Restore path —
  so dragging an opacity slider with the theme off swept the whole inventory tree and wrote a
  FEATURE-HEALTH line per notch, to undo work that had not been done. **A colour change can never mean
  "switch the theme off".**

**6. The audit found one systematic fault and one piece of dead code.**

- **Nine hardcoded `new Color(1f, 0.85f, 0.4f, a)` literals** — every corner grip in edit mode and on the
  HUD widgets, the hover and drag highlights, the pin outline and halo, the emoji grid's hover tint. All
  of them are the SHIPPED gold, so setting Metal Colour to silver recoloured the frames and left every
  handle on the screen gold. `GiltFrameTheme` gained `Metal(a)` / `MetalBright(a)` / `MetalDeep(a)` and
  everything tinted with the metal goes through them. **The green "you changed this" tint and the red
  group border deliberately did NOT move**: those are meanings, not decoration, and a player who recoloured
  their frames green would lose the only mark that separates changed from unchanged.
- **`LayoutDiscovery` had two roots that never resolved**, added in 0.8.1: `InGui("SkillsDialog")` and
  `InGui("TextsDialog")` are COMPONENT names, and those objects are not children of IngameGui anyway.
  Deleted rather than repointed — the Inventory root has been walking them the whole time as `root/Skills`
  and `root/Texts`, and fixing the lambdas would have registered the same Compendium twice under two ids,
  so whichever one the player dragged is the only one `layout.json` would remember.
- Everything else checked out. Every entry in `4 - Text Sizes` reaches its own style through
  `ApplyTheme` → `BuildStyles`; Metal Shadow/Highlight correctly apply only with Derive Metal Tones off;
  the compass pin entries, the layout switches and the chat entries all have live consumers.

**7. Grab Whole Sections** (`7 - Layout`, default ON — a behaviour change for anyone upgrading). Before
this the only way to pick a panel up by pointing was its 10px red border: the pick rule is
smallest-box-wins and a panel's interior is wall-to-wall children. Now the interior grabs the panel and
**Ctrl reaches the piece inside**; Ctrl INVERTS the setting, so neither behaviour is ever unreachable.

> **Promotion walks UP from the exact hit rather than picking "the biggest group containing the cursor".**
> That was the first attempt and it is a worse rule: large groups overlap (the large minimap covers the
> screen, build mode sits over the HUD) so it hands you whichever giant box happens to be there. Walking
> up the hit's own ancestry — by id prefix, since an id IS a path — cannot make that mistake. And the
> border band is SKIPPED while sections are on, or the one place on a panel that would not give you the
> panel is its own outside edge, which is exactly where you would aim for it.

**8. Snapping moved into `Layout/LayoutSnap.cs` and now covers three gestures instead of one.** Corner-grip
resizing snaps the edge under the cursor (only that edge — the opposite one is being held still on
purpose), and the clock, weight meter and compass both snap and ARE snap targets. `Snap Distance` is a new
setting. The resize path had to be rewritten from frame-to-frame deltas to start-anchored totals with a
running `_resizeApplied`, for the reason the file already gave about moves: a per-frame delta pipeline
feeds each frame's snap correction into the next frame's input and the edge fights the guide.

> The widget rect registry is **double buffered**, and that is not fussiness. A widget handles its own
> MouseDown as it draws, and it draws before the widgets after it in the pass — so a gesture starting
> mid-pass that read the working list would see only the widgets ahead of it. Guides read the last
> COMPLETE pass.

**What has NOT been done for 0.9.2:** **not deployed to either Gale profile, not mirrored to the server,
and NOT RUN.** Packaged, committed, tagged and released — see the table. The two Gale profiles were left
alone on purpose: `MinimumRequiredVersion` moves with the version, so bumping the Wonderland client locks
it out of whatever server it plays on, and this file has never recorded which server that is.

### 0.9.1 — the compass reads the map (2026-08-07). UNTESTED in game.

Instruction: *"update the hud compass to read and show map pins, including all custom maps pins from
tortalportal or any other mod that would leave a map pin, also should be able to see other players little
red guy there"*.

**THE WHOLE FEATURE RESTS ON ONE FACT: every pin in the game is in `Minimap.m_pins`.** `Minimap.AddPin` is
the only public way to make a pin and its last act is `m_pins.Add` (decompile 48581) — so TortalPortal's
portals, KG Marketplace's NPCs and anything written next year are already in that list before we look. **A
per-mod support list would be pure liability here** and `UI/CompassPins.cs` says so at the top: read the
list the minimap reads, and "on the map" and "on the compass" cannot drift apart.

**Other players cost nothing extra for the same reason.** `Minimap.UpdatePlayerPins` calls
`GetOtherPublicPlayers` and feeds each one through `AddPin` as `PinType.Player` (47781), so the red figures
are ordinary `m_pins` entries carrying the map's own sprite and the player's already-censored name,
already restricted to those sharing their position and already smoothed towards their last known spot.
**Reading the peer list directly would have been more code AND less correct** — the compass would then have
its own opinion about where someone is.

`m_pins` is private, so `CompassPins` is reflection (`AccessTools.Field`), re-read each refresh rather than
cached: a cached `List` reference outlives the `Minimap` it came from across a world change. Three fields:
`m_pins`, `m_visibleIconTypes` (the map's filter buttons — a type hidden on the map is hidden here) and
`m_sharedMapDataFade` (shared-map pins are drawn only while that overlay is up, and grey when it is, which
is mirrored exactly). A missing `m_pins` sets `_broken`, logs one FEATURE-HEALTH line and **leaves the
compass working as a compass** — a game update costs the player their pins, not their heading.

Rebuilt at **10 Hz**, and the marks store an **ABSOLUTE** bearing with the view's heading subtracted at
draw time — so a mark slides under the centre line at the frame rate while the list behind it is cheap.

**The pin limit is applied by distance rank across the WHOLE map, not across what is in front of you.**
Culling by what is on screen would mean the tape's contents changed as you turned, and a compass whose
readings depend on which way you are already facing is worse than none.

**Layout, and why it is shaped this way:**
- Pins get a **band of their own** along the top of the well. Sharing the letters' line is how a cardinal
  ends up hidden behind a portal icon at the moment you are steering by it. `Compass Pin Size` grows the
  **band**, not just the icon, so turning it up never spills into the letters.
- **The caption row is reserved whether or not anything is named.** It comes and goes as you turn, and a
  box that changes height under the cursor is a box you cannot grab — the same rule the chat button bar
  learned in 0.8.1.
- Only the mark nearest the centre gets named, within 12°.

**`CentredKey` is the one style in `HudWidgets` with `richText = false`, and that is deliberate.** It draws
text somebody ELSE wrote — a pin name off a shared map or out of another mod. Every `GiltFrameTheme` style
has `richText` on, so a pin called `<size=200>x</size>` would be obeyed and would push the caption out of
the row whose height was measured before it was known. Clipped rather than Overflow for the matching
reason: it is the one row whose width is not derived from its own contents.

**`GiltFrameTheme.DrawDot` sets and restores `GUI.color` ITSELF**, so an outer tint is thrown away — the
fallback dot (drawn only for a pin whose type has no sprite) has the fade multiplied into the colour it is
handed. The sprite path tints through `GUI.color` normally, because `DrawTextureWithTexCoords` honours it.

**Six new settings** in `6 - HUD Widgets`: `Compass Map Pins`, `Compass Players`, `Compass Pin Names`,
`Compass Pin Range` (0 = no limit), `Compass Pin Limit` (24), `Compass Pin Size`. **All six are in
`PresetEntries`** — whether the strip carries pin icons is part of what a saved screen looks like.

**HUDCompass (Neobotics) is marked a HARD incompatibility in the README and CHANGELOG**, by instruction:
both mods draw a heading strip with map pins across the top of the screen. **Nothing in the code detects
it** — that was not asked for and was not added; a player running both gets two compasses and no warning
beyond the README. **The runtime check is owed for 0.9.2 — see item 0 of "The next thing".**

**What has NOT been done for 0.9.1:** not deployed to either Gale profile, not packaged, not mirrored to
the server, not committed. The state table above is the truth on disk.

### ⚠️ A text-encoding accident nearly shipped in 0.8.2 — read the standing rule

Found in the diff while preparing the commit, not by testing. A PowerShell rewriting pass had re-encoded
several files as CP1252, turning every non-ASCII character in them into mojibake: the `☺ Emoji`, `↩ Reply`
and `⇄ Trade` buttons, the `…` truncation mark, `TRADE —`, `✔ Confirmed`, the `×` close button and the HUD
clock's `·` separator, plus 38 lines of `CHANGELOG.md`. **It compiled clean with zero warnings**, and the
0.8.2 DLL that had already been deployed, packaged and mirrored to the server contained all of it.

Repaired at source, rebuilt (md5 `ff895f…` → `fc7b0c…`), re-verified by searching the built assembly's
UTF-16 string heap for each correct codepoint and the absence of each corrupt one, then redeployed
everywhere. See **"PowerShell 5.1 reads and writes CP1252"** in the standing rules for how to detect it
and how not to cause it, and **`libs-Tools/TEXT-ENCODING-FACTS.md`** for the cross-project version with a
ready-made scanner.

**The blast radius beyond this repo is UNKNOWN.** Two files in `libs-Tools` are confirmed damaged already —
`IMPLEMENTATIONS/SharedInfrastructure.md` and `VALHEIM-DEDICATED-SERVER-FACTS.md` — and the other project
folders have never been swept. Worth one scanner run at the start of any session that touches them.

### 0.8.0 — what was added, and where the risk is

Three features, asked for together and shipped as one version bump. **Trading is the one that can lose a
player's gear if it is wrong**, and it is the one with no single-player test path at all.

**Layout presets** (`Layout/LayoutPresets.cs`). Named screens in `config/VikingOS/presets/*.json`. The file
embeds `LayoutStore.Adjustment` verbatim, so a preset IS a `layout.json` plus a `settings` block — the two
can never drift into different dialects, and either file works as the other. `LayoutEngine.ApplyAll` RESETS
every element the preset does not name, because a preset is a complete screen and not a patch; anything
else makes switching between two presets accumulate their union. `ConfigManager.PresetEntries()` names the
handful of local .cfg entries that ride along (HUD widget positions, share box, trade window, gold colour,
text metrics) and its comment says what is deliberately excluded and why.

**Private whisper** (`Chat/WhisperRpc.cs`). `/w`, `/msg`, `/tell`, `/r`. Vanilla's `Talker.Type.Whisper` is
proximity, not privacy, so this is a new RPC on the ItemShareRpc pattern. Needs no
"they might not have the mod" fallback — `ModRequired = true` guarantees every peer is on this exact build.
Not written to the transcript, deliberately.

**Trading** (`Trade/`). Four files. Negotiation is peer to peer; SETTLEMENT goes through a server-side
escrow that holds both sides' goods, persisted to `config/VikingOS/trades.json` on every change.

**⚠️ THE THING TO UNDERSTAND BEFORE TOUCHING `Trade/`:** an item must exist in exactly one place at every
instant. Client removes it → server holds it → other client receives it → server lets go. Escrow releases
ONLY on an explicit ack from the receiving client, which is sent only after the items are demonstrably in
an inventory. Every failure path was designed around "what if this process dies on the next line". If you
change the ack path, re-derive the duplication argument from scratch — a delivery that is acked against
the wrong escrow record is paid out again on the next claim, which is an item duplication bug. That exact
mistake was written and caught during this session (the ack used to infer its target from the local
`PartnerId`, which is zero after a reconnect).

**Three defences, at three different distances from the loss.** They are not alternatives and removing any
one of them puts a real failure back on the table:

1. **The heartbeat** (`PumpHeartbeat`, `PartnerIsLive`) — 2s ping, 6s timeout, plus a peer-list check,
   because the two fail differently: the peer list is authoritative for a real disconnect but a frozen or
   mid-crash client lingers in it, which is exactly what the ping catches. Cancels the trade **before**
   settlement, when nothing has moved and there is nothing to unwind. `Settle` re-checks liveness as its
   very first act.
2. **The escrow** (`TradeEscrow`) — for drops that get past the heartbeat. Persisted to `trades.json`
   before anything is sent onward.
3. **The client ledger** (`TradeInbox`) — `trade-inbox.json`, the ids of every delivery already applied.
   Escrow redelivers until acknowledged (at-least-once, chosen deliberately: a dupe is an economy problem,
   a loss is somebody's evening), and **this is the thing that stops at-least-once actually meaning twice.**
   Written synchronously, immediately after `AddItem` and before the ack.

**DO NOT reason about item loss using "their profile save will still have it".** That was in an earlier
draft of the analysis and it is wrong in the case that matters: **most servers run ServerCharacters**, the
character lives server-side, and a rollback means an admin, downtime and everyone else's progress. Both
loss and duplication have to be prevented outright rather than corrected afterwards.

**What is STILL not airtight, and should be stated to the user rather than quietly carried:** adding items
to an inventory and recording that you did are two operations that cannot be made one. Dying between
`AddItem` returning and `TradeInbox` finishing its file write still duplicates on the next claim. That is
a few milliseconds inside one call stack, and it no longer includes any of the three realistic cases — a
lost ack packet, a server restart between ack and `Save()`, or a player who logs off normally minutes
later — all of which are now covered.

`ChatCommands.cs` was split out of WhisperRpc because `/trade` must survive the server's chat switch while
`/w` must not: trading is an inventory feature, whisper is chat.

**Two bugs were found and fixed by self-review after the build was already green** — a clean compile proved
nothing here. `HasRoomFor` used `CanAddItem`, which counts empty slots into its own answer, so several
incoming items could each claim the same slot; it is now deliberately pessimistic. And `TradeWindow` left
`DropZoneKnown` true across phases that draw no drop zone, so a stale rect went on claiming released items.

### 0.7.1 — the share box can be moved

*"everything is customizable, except we cant move the share item drop box"*. It was the one thing on
screen with no player-owned position: `DrawInventoryShareBox` docked it beside the character panel and
that was that.

`ChatOverhaulWindow.TryPlaceShareBox` now has two regimes and the player's wins. `Share Item Box X/Y`
(local, `10 - Window Positions`) store screen FRACTIONS like the HUD widgets, with **negative meaning
"never moved"** — and only an unmoved box docks itself. Set either back below zero to hand it to the
docker again; that is the only reset, and the config description says so.

The **title row** is the handle, never the face: the face is a drop target and a click there means "share
this". Three gold dots mark it, drawn only while the cursor is free and empty-handed. A press with an item
in hand never starts a move — vanilla's full-screen drop button is underneath and an IMGUI `e.Use()`
cannot reach uGUI anyway. Written to config once, on release; the release is caught on `rawType` too, or a
drop outside the box would glue it to the cursor.

Also fixed in the README: it claimed the chat window carries a drop zone too. It has not since the
inventory box took over — `OverAnyDropZone` knows exactly one rect.

0.7.0 was **0.6.7's code** — a rewritten README and a collapsed CHANGELOG, nothing else. 0.7.1 is the
first behaviour change since 0.6.7, and it touches only the share box's placement, so the rest of the
0.6.7 test passes still stand.

### What 0.7.0 changed in the docs

- **README rebuilt on the TortalPortal shape** — icon, badges, flavour quote, lead, beta warning,
  `<details>` contents, cross-promo, then Features → Instructions → How-To → Multiplayer → Compatibility →
  Dependencies, licence block in `<small>`. **No Configuration section and no version info**, by
  instruction; where a switch matters the README says what it does, never what it is called. Six
  screenshot slots are left as HTML comments in the Tortal style.
- **The README's multiplayer claim was FALSE and is fixed.** It said *"There is no minimum-version wall.
  A server running VikingOS will not reject players who lack it."* — untrue since 0.6.4. It now carries a
  ⚠️ callout: versions must match, here is why, update the server and its players together.
- **CHANGELOG collapsed** to one `[0.7.0] — First public beta` entry grouped by area. Seven months of
  internal churn is gone; nobody outside has seen any of it.

### The next thing

**0. RUN 0.9.2, BEFORE ANYTHING ELSE ON THIS LIST.** Six of its eight items are fixes for things a tester
reported, so every one of them is a yes/no question that one session in game answers. In rough order of
"if this is wrong, nothing else matters":

- **F10, then drag something.** The character must not swing, walk or spin the camera. Then, still in edit
  mode, press **Tab** — the inventory must open — and **M** — the map must open and close. Then press F10
  and confirm you are out and the game responds normally again. **If you get STUCK unable to move with no
  overlay on screen, that is this change and the way out is F10**; say so, because it means a release path
  is not dropping the token.
- **Click ☺ Emoji.** The grid must appear and stay. It has not since 0.9.0.
- **Open the Compendium** (inventory → the book button). Black and gold, one ornate frame around the
  dialog and none around the inventory behind it. Then the same for Skills and Trophies, and the variant
  picker on a craftable that has variants.
- **Change Panel Colour, then Panel Opacity, with the inventory OPEN.** Both must change the inventory,
  container and crafting boxes live, not just the VikingOS windows. Then set Metal Colour to something
  obviously not gold — silver or green — and check the edit-mode grips, the selection outline and the
  emoji hover tint changed with the frames.
- **Drag inside the inventory panel**: the whole panel moves. **Ctrl+drag**: one slot moves. Then drag a
  corner grip and watch for a gold rule when the edge lines up with something, and drag the clock into
  line with the compass and watch for the same.

**1. OWED — detect HUDCompass (Neobotics) in code.** 0.9.1 marked it a hard incompatibility in the README
and the CHANGELOG and **does nothing about it at runtime**; 0.9.2 spent its session on the reported bugs
instead and did not get to it either. That is now owed twice. A player running both gets two heading strips with the
same pins on them, across the same band of screen, and **nothing on screen says which mod either belongs
to** — that is a bug report about VikingOS drawing twice, and it will be a confusing one.

What it should do, in `Compat/`, on the `KgChatOverride` pattern:
- Find it, log **one** FEATURE-HEALTH line naming both mods and saying to pick one, and — the part worth
  arguing about — **consider standing our own compass down rather than theirs**. Suppressing another mod's
  feature is what `KgChatOverride` does, but that is licensed by *"KG Chat dies, KG Marketplace lives"*,
  which was a decision about a mod whose rest we need. There is no equivalent here: HUDCompass is a
  compass and nothing else, so switching it off is switching the whole mod off, and a mod the player
  deliberately installed should not be silently disabled by ours. **Standing our own down is the polite
  default and leaves the player's own choice standing.**
- **Do not resolve it in `Awake`.** Plugin load order is not ours to assume — `Chainloader.PluginInfos` is
  the honest source and it is not fully populated until every plugin has loaded. `KgChatOverride` already
  had to solve exactly this and its comment (line 54) says why `AccessTools.TypeByName` can search a set
  of assemblies that does not yet include the one you want. Copy the timing, not just the shape.
- **The GUID is NOT KNOWN and must not be guessed.** Read it out of HUDCompass's own `manifest.json` or
  its `BepInPlugin` attribute before writing the string. A wrong GUID is a check that silently never fires,
  which is worse than no check because it looks like it is working.

**2. Run 0.8.1 and 0.8.2 in game. Nothing in either has been seen working.** Four things to look at, all
quick, and item 0 above puts you in the right screens for all of them anyway:
- Turn the **Gold Theme off** and confirm the crafting/character panel goes fully vanilla. That is the
  0.8.2 gilt fix, and the crafting panel is the one AzuEPI copies — the exact case that broke.
- Press **F10 while typing in chat**. It should open, and the chat box should stay on screen for as long
  as edit mode is up rather than vanishing after ~10s.
- Check the **chat button row** at a narrow chat width — all five buttons present, none clipped.
- Glance at the **eight repaired labels** (`☺ Emoji`, `↩ Reply`, `⇄ Trade`, the `…` truncation, the trade
  window's `TRADE —` title, `✔ Confirmed`, the `×` close button, the HUD clock's `·`). If any shows as
  `â˜º`-style mojibake, the encoding repair did not take.

**3. Run `vikingos_whispertest`.** Built, deployed, never executed. Solo, one line, no second client
needed.

**4. The shipping default is still owed.** The standing ask was: arrange the UI, save it as a preset, name
it, and that file becomes the first-run default (applied when no `layout.json` exists). Nothing has been
baked in — waiting on the arrangement being finished.

**5. MP whisper and trade** need the second tester. Start the server for a join code; they need the **full
mod set**, not just `VikingOS_v0.8.2.zip`, now that the server mirrors 76 mods.

**6. Sweep the other project folders for the CP1252 damage** — see the warning above. Not urgent for
VikingOS, which is clean, but every other repo shares the toolchain that caused it.

### ⚠️ THE TEST PROBLEM — read before planning any 0.8.0 testing

**There is one player. There has never been a second client.** Every "MP pass" in this file was one player
plus a script writing to the server's outbox, and that trick does not stretch to cover trading.

The outbox works because chat is a BROADCAST rpc — the server injects a message and every client renders
it. It fakes a *message*. A trade needs a *peer*: an entry in `GetPlayerList()` (which `PartnerInPeerList`
scans), a uid to route to, an `Inventory` to remove from and add to, and a client running the trade state
machine. A dedicated server has no `Player`, no `Inventory`, and `RunMode.HasUI` is false. **It cannot be
the other half of a trade.** The whole MP trade sheet below assumes a second client that does not exist.

**But the dangerous half is testable solo, and this is the load-bearing fact:** single player is already a
listen server. `ZNet.instance.IsServer()` is true, `ZRoutedRpc` exists, and `GetServerPeerID()` returns
your own id — so `InvokeRoutedRPC(RpcDeposit, ...)` is handled IN PROCESS by `HandleRoutedRPC`. The entire
settlement path already runs end to end on one machine:

> inventory → `RPC_Deposit` → `TradeEscrow` → `trades.json` → `RPC_Deliver` → `TradeInbox` → `RPC_Ack`

Everything that can destroy or duplicate items is on that path. The only missing piece is the partner's
deposit, which is one direct call to `TradeEscrow.Accept`.

### ✅ THE HARNESS FOUND A BUG ON ITS FIRST RUN (2026-08-06) — `TradeItem.Write` left the cursor at the end

`roundtrip` failed **21 out of 21 items, all identically** — *"the payload could not be read back off the
wire"* — and the `swap` that followed refused to start, with nothing moved. That is the harness working
exactly as intended: a total, uniform failure is a broken mechanism, not an edge case.

**A ZPackage has ONE cursor for reading and writing.** `TradeItem.Write` filled the buffer and returned it
with the cursor parked at the end, so `Read` started there and got nothing. One line, `pkg.SetPos(0)`
before the return.

**It could never have shown up over the wire, and that is the interesting part.**
`ZPackage.Write(ZPackage)` copies via `GetArray()` (70500) — the whole buffer, whatever the position — and
the receiver rebuilds it with `ReadPackage()` (70750), whose constructor parks the cursor at 0. Vanilla
normalises it again itself one line after `ZRpc.Serialize` (70943). **So real trading was never broken by
this**, and no amount of two-client testing would have found it. Only reading a payload back WITHOUT
sending it does — a test, a log dump, a retry that keeps the package instead of the items. The codebase
already knew the trap in two other places (`ChatRelay` brackets its read with `GetPos`/`SetPos`,
`RPC_Deposit`'s refusal echo calls `SetPos(0)`); the writer was the one place it was missing.

Re-run after the fix: **32 checks, zero failures** — see Test state.

### 0.8.2 — the gilt that would not switch off, and two chat fixes (2026-08-06). UNTESTED.

**⚠️ "SEVERAL ITEMS RETAIN THE GOLD GILTED TRIM EVEN WHEN SWITCHED OFF" — two causes, both fixed.**

This is the 0.6.7 lesson arriving from the other direction. *A sprite is not an identity* was learned when
another mod's COPY of a themed panel had to be recognised as one of ours. The same fact breaks the way
back: `Restore()` replayed the swap ledger, and a copy made after our swap is an `Image` no ledger has ever
heard of. It kept its gold.

1. **`Restore` now SWEEPS.** After replaying the ledger it walks the panel roots for anything still drawing
   a VikingOS sprite — recognised by what is drawn, which is the only test a copy cannot slip through — and
   puts strays back. It reports the count, and says so loudly if it finds one it cannot restore.
2. **The vanilla dressing is remembered for the SESSION, not for one `Apply`.** `_swapped` is cleared by
   `Restore`, and it used to be the only place a vanilla sprite was ever kept — so the instant it cleared,
   the knowledge of what "off" looks like went with it. `_vanillaPanel`/`_vanillaBadge` now outlive it.
3. **`Apply`'s second pass no longer records OUR OWN sprite as the original.** When a root had a copy but
   no woodpanel to derive an original from, the old fallback stored the copy's current sprite — which was
   already ours — so `Restore` faithfully "restored" it to `VikingOS_Panel` and the ledger insisted it had
   been put back. If no honest original is known the copy is now left alone: an unthemed panel is a
   cosmetic miss, a permanently gold one is a bug.
4. **`Image.type` is saved and restored.** `Swap` forces `Sliced`; nothing ever put the original draw mode
   back, so a panel authored `Simple` came back wearing vanilla's texture under nine-slice rules.
5. **`OnToggled` no longer drops the restore when there is no `InventoryGui`.** It returned early on a null
   one and took `Restore()` with it, so switching the theme off away from the panels left every swap
   standing.

**F10 works while typing in chat**, *"need to be able to hit f10 while in chat to keep chat open for
adjustments"*. The typing gate exists so a hotkey does not insert its letter AND toggle the editor — which
is a real problem for a letter and **no problem at all for a key that types nothing**. `TypingSomewhere`
now skips the whole gate for F1-F15 and keeps it for everything else, so a rebound letter still stands
down. And **edit mode counts as "in use"**, which holds `Chat.m_hideTimer` at zero: vanilla hides the chat
box ten seconds after the last message, so the moment you stopped typing to go and drag it, the thing you
were dragging vanished.

**Chat buttons are no longer cut off.** Two changes: the share width has no floor any more (clamping it UP
does not create room, it just draws the last buttons past the edge), and **the bar is allowed to be wider
than the chat box** — it claims what its contents need, clamped to the screen, and the shared frame wraps
whichever is wider. `MinHorizontalStripWidth` is derived from the same arithmetic `DrawHorizontalStrip`
divides by, so the two cannot drift apart and start clipping again.

### 0.8.1 — why the version moved

0.8.0 was committed to master. Everything since — the `SetPos` fix, the equipped-item unequip, the F10
fix, a changed font default, three new settings, twelve new discovery roots, the horizontal chat bar, and
two self-test harnesses — is materially different code. **Handing anyone a zip labelled 0.8.0 whose
contents are not the committed 0.8.0 is how "works on my machine" starts**, so the version moved.

Bumped in the three places that must agree or the mod lies about itself: `Plugin.PluginVersion`, the
csproj `<Version>`, and `HexiumDist/manifest.json`. Remember `MinimumRequiredVersion = PluginVersion`, so
this bump is a wall — client, server and package were all rebuilt and re-wired together, and the join code
changed with them.

### `vikingos_whispertest` — BUILT (2026-08-06), NOT YET RUN

Whisper had no test path for the same reason trading had none, and the tester hit it exactly as predicted:
*"cant test whisper can barely see it"*, then *"it said it was empty"*.

**The empty player list was CORRECT.** `OnlinePlayers()` reads the peer list and drops you, so alone it
has nothing to show. Not a bug - a true answer to a question that cannot be asked usefully by one person.

Solved the same way trading was: a routed RPC addressed to your OWN uid is handed straight to the handler
in process (70934), so **whispering yourself runs the whole path for real** — `Send` → `InvokeRoutedRPC` →
`RPC_Whisper` → `Sanitise` → reply target captured → `Show`. Everything but the network hop.

It asserts the whisper reached the RECEIVING handler, arrived attributed to the right uid, that the
markup in `hello </color><size=200>BIG</size> world` was **stripped while the words survived** (that is
the entire attack surface — a name or message with angle brackets is what reformats someone's chat
window), that `/r` went live pointing at the right person, and that **nothing was written to the
transcript**, checked on disk by file size because privacy is a claim about a file other people read.

**Whispering yourself is still not a feature** and is not being made one — `OnlinePlayers` still excludes
you, so neither the picker nor `/w` will ever offer it. The command addresses the uid directly and is the
only thing that does. It cannot prove a whisper reaches the RIGHT player and only that player; that needs
someone else.

The PASS/FAIL reporter moved out of `TradeTest` into a shared `TestReport` — a tester should not have to
learn two output formats for the two features that reach other players.

### The minimal server rig (2026-08-06)

`wire-vikingos-minimal.ps1` / `start-vikingos-minimal.ps1` — VikingOS and Server devcommands only, world
`VikingMP` in `saves-vikingos-min`. Built for a two-person test where the other player should have to
install one mod rather than twenty. **Currently NOT the wired rig** — the tester asked to match the app's
active mods instead, so the full mirror is what is wired.

**⚠️ It uses its own world, and that is not optional.** `VikingDedi` was generated by a server running
Jotunn, KG Marketplace, Avalor and Njord. Valheim DROPS ZDOs whose prefabs it cannot resolve, so loading
that world on a two-mod server would silently delete every modded object in it and save it back that way.

**The client-side catch, if the minimal rig is ever used:** a client carrying Jotunn content mods the
server lacks may be refused outright (`NetworkCompatibility` / `EveryoneMustHaveMod`), and items from
absent mods cannot resolve. Both clients want the same short list or neither does.

### 0.8.1 — customization opened up (2026-08-06), UNTESTED in game

Instruction: *"the object is full customization so any more options to open up, open them"*.

**Element Depth** (`11 - Layout`, default 2, range 1-5). `LayoutDiscovery.MaxDepth` was a `const 2` whose
comment said depth 3 produces things "not independently movable in any meaningful sense" — which is this
file deciding on the player's behalf what is worth moving, the one judgement a layout mod does not get to
make. Now a config entry; changing it calls `LayoutEngine.RediscoverSoon()`. **Positions survive a change
in either direction** — they live in `LayoutStore` keyed by path, so an element that vanishes when you
lower it returns untouched when you raise it.

**Twelve new discovery roots.** Discovery walked three hand-picked subtrees out of the ~65 canvases this
game puts on screen, so "move any UI element" quietly meant "any element of the three we thought of".
Added: **Dialogue** (`Chat.instance.transform` — a DIFFERENT object from `m_chatWindow`; it carries
`DialogBox`, `NpcDialog` and `NpcDialogLarge`), **Messages** (TopLeftMessage, ClosedCaptions, Tutorial,
JoinCodeOverlay), **Trader**, **Skills**, **Texts**, **Barber**, **Menus**. A root that does not exist in
a given session resolves to null and is skipped, so a screen only listed while it is open costs nothing.

> **⚠️ THE FIRST THREE ROOTS ARE FROZEN.** An element's id is its PATH from its root, and `layout.json`
> and every preset are keyed by that id. Re-rooting HUD, Inventory or Chat — even onto a parent that
> contains them — rewrites every id under it and silently orphans every position the player has ever set.
> New screens are ADDED as their own roots, never folded in under a common ancestor.

**UIHeadingSizeDelta** (`2 - UI Theme`, default 0). Every size in the theme moved as one block, so
shrinking the body text left window titles looking a third of the panel and there was no way to say so.
A second delta on the three gold heading styles only (`Title`, `SubTitle`, `Header`) via a new
`HeadingPt()`. The title BAND sizes itself off whichever delta asks for more room, so nothing clips.
Added to `GiltFrameTheme` as an optional 4th parameter defaulting to 0 — no other project currently
compiles that file, and a consumer that never passes it is byte-identical to before.

**UIFontSizeDelta default 6 → 3**, by instruction.

**The chat button bar is horizontal and on top** (`Chat Button Bar`, `3 - Chat`: Top / Bottom / Side).
*"i dont like how the buttons are laid out"* — and the buttons turned out to be unreachable by the thing
that was supposed to reach them.

> **The chat GameObjects were never the problem.** `root` (depth 0), `bkg` / `Text` / `ChatInput`
> (depth 1), `Text Area` (depth 2) — all already listed at the default depth. **But the buttons are not
> GameObjects at all.** They are IMGUI, drawn in a hardcoded order in `ChatOverhaulWindow`, and
> `LayoutDiscovery` walks RectTransforms and skips anything named `VikingOS*`. **No Element Depth value
> will ever expose them.** IMGUI chrome needs its own arrangement feature, every time.

One row, equal shares rather than measured widths — the labels change as you use them ("Shout: ON", the
reply target, "Trading: *partner*") and a row that resizes to its text is a row whose buttons move under
the cursor. Flips to the bottom when the chat box is too near the top to fit, the same fits-or-flips rule
Side uses for left/right. Drops the title and the move hint: there is no vertical room and not spending
any is the point.

**A three-dot grip at the left end**, because the Side column's title row doubles as a fat drag handle and
a bar of edge-to-edge buttons has none — leaving only a few pixels of band ring to grab the window by.
Same gesture the share box got in 0.7.1.

**The chat box stretches into the reclaimed width**, once per transition, through the ordinary
`LayoutEngine.Resize` channel so it lands in layout.json as a normal change the player can adjust or reset.
Guarded by `_widthSyncedFor` so re-entering a world cannot stack widens on top of one already saved.

**The player list is bigger** — rows 24→34px, and the width no longer inherits its anchor. It was taking
the 180-wide button column's width, so **every name past about twelve characters was clipped in the one
control whose whole job is showing names.** Floor of 320, capped at a third of the screen. The header
carries a count, because "is it even seeing anyone" is the question a short list actually raises.

**`ConfigManager.ApplyTheme()` is now the only caller of `EnsureBuilt`.** It was six copies of the same
argument list across five files, which is exactly how a fourth knob reaches four of them and is skipped in
the other two — and the window you missed then rebuilds the shared style set with the old value every
frame, which is what `GiltFrameTheme`'s consumer-conflict warning looks like from the inside.

### Two more fixes applied after that pass (2026-08-06), both UNTESTED in game

**An equipped item could be traded away without being unequipped.** `AddToOffer` accepts one and `Settle`
called `inventory.RemoveItem(source)` straight off — but `RemoveItem` only removes from a list, so
`Humanoid` went on holding the reference in `m_rightItem`/`m_leftItem`/the armour slots and the player
kept wielding and wearing something they no longer owned for the rest of the session. Not a duplication
(the inventory IS the save, so it is genuinely gone on next login), but a phantom, and every equip-driven
system was reading a stale reference. `Settle` now makes the same two calls vanilla makes in the same
order immediately before an item leaves an inventory by being dropped — `RemoveEquipAction` then
`UnequipItem(item, false)`, `Humanoid.DropItem` decompile 13559. Both are safe on an unequipped item.
**`vikingos_tradetest` cannot cover this: it deliberately skips equipped items**, so trading a worn
helmet is a manual check.

**`ItemShareRpc.WritePayload` got the same `SetPos(0)` ending as `TradeItem.Write`.** It was never broken
— its only caller hands it straight to `InvokeRoutedRPC`, and the sender seeds its own cache from
`BuildEntry` rather than by re-reading the payload — so this closes a latent trap rather than a live bug,
and it is provably inert for every current caller. **Item sharing is tested and passing, so if a share
ever misbehaves after this, look here first.**

### `vikingos_tradetest` — BUILT, DEPLOYED AND PASSING (2026-08-06)

`Trade/TradeTest.cs`. A solo self-test driving the REAL settlement path — not a reimplementation of it —
against a synthetic partner, using real items out of your own inventory. **Run it before anything else.**

```
vikingos_tradetest roundtrip     every carried item: From -> Write -> Read -> Rebuild, field by field
vikingos_tradetest swap [n]      a whole trade, both halves, escrow to inbox to ack
vikingos_tradetest dupe [n]      a swap, then the same delivery re-sent. NOTHING MAY ARRIVE TWICE.
vikingos_tradetest refund [n]    a deposit nobody counters, aged past 90s, swept and claimed
vikingos_tradetest status        what escrow and the ledger hold right now
vikingos_tradetest claim         recovery: ask the server for anything held for you
```

**Why it works solo:** single player is a listen server, so `InvokeRoutedRPC(RpcDeposit, ...)` is handled
IN PROCESS by `HandleRoutedRPC` (decompile 70934) and the whole path — `RPC_Deposit` → `TradeEscrow` →
`trades.json` → `RPC_Deliver` → `TradeInbox` → `RPC_Ack` → `RPC_Claim` — runs for real in one call stack.
Every assertion can therefore be made immediately after the command returns.

**Exactly two things the harness does on the partner's behalf,** and both are single calls into the real
code rather than substitutes for it: the partner's DEPOSIT is `TradeEscrow.Accept` (what `RPC_Deposit`
does once it has read the payload) and the partner's ACK is `TradeEscrow.Collect` (the entire body of
`RPC_Ack`). Nothing else is stood in for.

**THE ORACLE IS YOUR OWN INVENTORY.** The synthetic partner offers back a wire-round-tripped copy of what
you put up, so a passing swap ends with your pack byte-identical to how it started. Anything the wire, the
disk or the rebuild quietly loses shows up as a field-level difference in your own items, with no table of
expected values to get wrong. Both files are checked **on disk**, not in memory — surviving the process
dying is the entire reason either of them exists.

Two clearly-labelled `ForTesting` classes were added (`TradeEscrow.ForTesting`, `TradeRpc.ForTesting`)
rather than loosening a scatter of access modifiers, so "what can reach into escrow's internals" has one
grep. Only three of the hooks mutate anything, and each exists because a self-test cannot reach it
otherwise: backdate (you cannot wait 90s inside a console command), force-tick (the sweep is rate-limited
to once per 5s), and un-collect (the hand-edit the MP sheet describes in words).

**Safety, because this runs on the tester's real gear.** Guarded on `ZNet.instance.IsServer()` so it can
never run as a client against somebody else's server; refuses to start while a real trade is open or while
escrow is holding anything. If a deposit is refused and the items are demonstrably not back, it reports the
failure and then puts them back by hand. A `swap` that fails part way discards the synthetic deposit — the
one deposit in this system that may be discarded, because its items are copies and nothing anywhere is
short of them. Nothing else is ever dropped: a real deposit is somebody's property and is refunded through
the sweep.

**What it will NOT prove:** the negotiation wire, offers crossing between two clients, confirmations
clearing each other, and a real heartbeat over a real connection. Those need a second client and there
isn't one. Options if that is ever wanted: a second game instance via `steam_appid.txt` (892970) beside a
copied `valheim.exe`, launched directly to bypass Steam's single-instance lock — unverified here — or an
in-client ghost partner.

### Ship stance for 0.8.0 — DECIDED

**Test solo with the harness above, fix what it finds, then ship all three features as beta**, with
trading flagged in the README and CHANGELOG as not yet tested by two real players. The first genuine
two-player trade will happen on someone else's gear, and that is understood and accepted.

Order: ~~build the harness~~ ✅, ~~run it~~ ✅ (32 checks, one bug found and fixed), run the SP sheet
(steps 10 and 11 cover presets and whisper — **neither has ever been run**), re-wire
the server (it is on 0.7.0 and will refuse a 0.8.0 client), then package, tag and consider an upload —
uploading remains the user's call, which has not been given for 0.7.1 either. The
artefact is `HexiumDist/VikingOS_v0.7.1.zip`, built with forward-slash entry paths (`Compress-Archive`
writes BACKSLASHES on Windows PowerShell 5.1, which Thunderstore will not read — use
`ZipFile.CreateEntryFromFile` with the entry name spelled out, as this one was).

**Not tracked in git, deliberately:** build output and the release zip (both reproducible from source),
and `compat-against/`, which holds decompiled source of the mods VikingOS coexists with — reference
material that is not ours to redistribute, even privately. It stays on disk; it stays out of history.

---

## The rig

Three scripts in `libs-Tools/DEDICATED-SERVER-TESTBED/`, documented in that folder's README:

```
wire-vikingos-server.ps1      mirror the ENABLED half of the Gale profile onto the server
start-vikingos-server.ps1     boot it (port 2486, crossplay on, so it issues a join code)
```

**Rebuild → deploy the client DLL → wire → start.** In that order, every time, because version matching
is hard (below) and because the wire script sees the Gale profile only as it stands the moment it runs.

Things that have bitten:

- **Gale disables a mod by renaming its dll to `.old`, never by removing it.** The wire script counts
  `*.dll`, never folders — 20 of ~80 folders are live. That is the difference between a server whose mod
  set *matches* the client and one that merely *contains* it.
- **KG Chat is forced off before first boot.** `EnableKGChat` in `config/Marketplace/MarketPlace.cfg` is
  SERVER-ONLY — it does not exist in a client profile, so there is nothing to copy across and a fresh
  server would create it at the default of `true` and seize the chat on the first join.
- **`server/doorstop_config.ini` is SHARED** with the Avalor, Fatty and Tortal rigs. Wiring this one
  repoints it. It currently points at `profile-vikingos`. **Rerun another rig's wire script before
  starting that rig.**
- **AzuAntiCheat and ServerCharacters are excluded by the script** even if switched on — the first
  rejects clients whose plugin set differs from the server's, which a mod-under-test rig must be free to
  violate; the second turns every join into a character migration.
- **A clean shutdown can outlast a 60s wait.** Check the artefact, not the process: if
  `saves-vikingos/worlds_local/VikingDedi.db` is freshly written and `.db.old` has rotated, `Stop-Process`
  is safe. Launched from a background task it has no console window, so there is no Ctrl+C path.

### ⚠️ VERSION MATCHING IS HARD, AND EVERY RELEASE IS A BREAKING RELEASE

`ConfigManager` sets `ModRequired = true` and `MinimumRequiredVersion = Plugin.PluginVersion`. A client on
an older build is refused; a client with no VikingOS at all is refused. Instructed in as many words —
*"it is all or nothing, versions match the server or bye bye"*.

Two consequences: **(1)** bumping `PluginVersion` locks out every client that has not updated, so server
and clients must be rebuilt, redeployed and re-wired together and the join code changes each time;
**(2)** it is what makes the handshake **visible** — ServerSync only logs `Received VikingOS version X
from the client` when it is actually checking, so the server log now proves the round trip rather than
merely proving the server offered its version.

---

## Test state

### ✅ PRESETS PASSED (2026-08-06, on 0.8.0). Tester: *"presets work great"*.

SP sheet step 10. **Whisper is still untested** — *"cant test whisper can barely see it"*, which is what the
heading-size knob below came out of, not a whisper fault.

### ⚠️ THE F10 TRAP CAME BACK IN A NARROWER FORM, AND IS FIXED (2026-08-06)

*"if something is typed in the search ui box hitting f10 does nothing until you click outside the box"* —
the 0.6.6 bug, in a new disguise, and it had been shipping since then.

`TypingSomewhere()` excluded our own menu from the `UIFocus.HasTextFocus` test on one line and then asked
`Chat.instance.HasFocus()` on the next. **That is not vanilla's answer any more**: `SharedUI.UIFocus`
postfixes `Chat.HasFocus()` to return true whenever ANY registered window holds text focus, which is the
whole point of that patch — and the layout menu is one of those windows. So the exclusion was undone by
the line after it. Clicking away worked because the MouseDown handler drops the focus.

Now an early `if (LayoutMenu.HasTextFocus) return false;` before any of the other tests. **The lesson
worth keeping: once you patch a vanilla predicate, you can no longer use it to ask vanilla's question.**

### ✅ THE TRADE SELF-TEST PASSED (2026-08-06, on 0.8.0). 32 checks, zero failures.

Run after the `SetPos` fix below. **This is the first time any line of the trade code has been executed.**

| | |
|---|---|
| `roundtrip` | 21 of 21 items, 0 skipped, no field mismatch; the 21-item framing pass came back intact |
| `swap 2` | Hammer + Torch. 10 checks. Inventory byte-identical afterwards |
| `dupe 2` | Ashen Cape + Blighted Iron Scale Mail. 13 checks, **NOTHING ARRIVED A SECOND TIME** |
| `refund 2` | Blighted Iron Helmet + Hammer. 7 checks. Sweep re-addressed, claim returned, inventory identical |
| `status` | escrow holding nothing, 3 deliveries remembered |

**The ledger is the headline.** The dupe pass reopened a delivery already applied, re-claimed it through
the real `RPC_Claim` path, and the inventory did not move — then `trade-inbox.json` still held **3** ids,
not 4, so the redelivery was recognised rather than recorded twice. That is the single defence standing
between at-least-once delivery and an item duplication bug, and it works.

Modded gear was deliberately in the sample (Ashen Cape, two Blighted pieces) because those are the items
most likely to be carrying another mod's `m_customData`, and the round trip preserved every field.

**Two log-reading notes, so neither is mistaken for a defect later:**

- The refund logs `escrow released` **before** `sent 2 item(s)`. That is the listen server being
  synchronous: `Send` invokes the RPC, which delivers, acks and closes escrow entirely inside that call,
  and only then reaches its own log line. **Over a real network the order reverses.**
- Delivery sequence numbers climb 1, 3, 5 — each swap makes two deposits, so the counter is consumed in
  pairs. Not a gap.

**Still not proven by any of this, and it needs a second client:** the negotiation wire, offers crossing
between two machines, confirmations clearing each other, and a real heartbeat over a real connection.

### ✅ THE MOVABLE SHARE BOX PASSED (2026-08-06, on 0.7.1). Tester: *"its tested and works fine"*.

The one behaviour change in 0.7.1, so 0.7.1 is now fully covered: this plus the 0.6.7 pass below.

### ✅ SP #4 PASSED (2026-08-05, on 0.6.7). Tester: *"those are all working"*.

- Gilt frames on all four panels, including the crafting/character box (*"it worked"*)
- F10 in **and out** of edit mode with the search box focused — the 0.6.6 trap is gone
- Keystroke leak: typing a word with an M in it no longer opens the map
- Deselect button and click-empty-space — the 0.6.3 fix, confirmed at last
- Theme master switch off → stock-looking Valheim with everything else intact; frames off on their own
- The four carried from the 0.5.2 batch: share card title wrapping on a long name, `DropOutsidePatch` not
  dropping the item, chat frame-drag staying visible, grip resize

Earlier: SP #2 — emoji chat/overhead/autocomplete, `$item_` localization. SP #3 — share box, inline item
icon, clock legible; frames were wrong twice and were reworked in 0.6.2 then coverage-gated in 0.6.3.

### ✅ MULTIPLAYER PASS DONE (2026-08-05, 0.6.5)

One player plus me writing to the server's outbox:

```
11:15:11 | shout      | Wubarrk DeV (Steam_...) | I have arrived!
11:15:32 | shout      | Claude ()               | Loud and clear...   <- server -> client, seen on the client
11:16:01 | shout+item | Wubarrk DeV (Steam_...) | shared ffffffffff1b70cb-1
```

Version handshake proven in both directions. Item share resolved end to end (`resolved to "Bone
Fragments"`, `"Ashen Cape"`). KG Chat confirmed suppressed.

### Still untested

Two real clients (everything so far is one player plus a scripted server) · server `emotes/` sync ·
`vikingos_emotereload` admin/non-admin · cached emotes on rejoin · oversized-GIF transcode ·
KG Marketplace trades with KG Chat dead · a share between two clients showing icon+card on the receiver ·
`Enable VikingOS Chat = false` on the server and the full stand-down it should produce.

---

## Open items / risks

- **`TradeEscrow.Count` does not force the load.** It reads `_deposits.Count` without calling
  `EnsureLoaded()`, so on a session where nothing has touched escrow yet it answers 0 no matter what
  `trades.json` holds — which is exactly what `vikingos_debug`'s "escrow held here" line prints. Harmless on
  a server (`Tick` loads within 5s of boot) and cosmetic on a client. `TradeTest.Ready` works around it by
  counting `ForTesting.All()` instead. One-word fix if it is ever worth making the debug line honest.
- **`MinCoverage` (0.72) is the one judgement call left in the frame.** Too low and a bridged merge slips
  through (a frame around open sky); too high and two panels genuinely side by side refuse to combine and
  their rails collide. Reference points: two similar-height panels with a gap come out ~0.8 (must merge);
  a short strip bridging to a tall panel ~0.6 (must not). If frames merge that should not, or split that
  should not, this is the single number to move.
- **Coverage and no-overlap can conflict.** When the gate refuses a merge, two frames can end up with
  rails abutting. Coverage deliberately wins — a shared seam beats a frame around a hole. If abutting
  rails look bad, trim the padding on the facing sides; do not relax the gate.
- **PanelFrame draws over uGUI that crosses the band** (carried item icon mid-drag, oversized tooltips).
  Accepted; gate on `m_dragGo` if it annoys.
- **The transcript logs an item share as its raw wire token** (`shared ffffffffff1b70cb-1`) rather than
  the item name. Cosmetic; resolvable from `ItemShareCache` on the receiving side if it is worth doing.
- **`Always Shout` is server-owned and is `true` on the rig**, inherited from the tester's client profile
  — every message on that server is forced to shout range.
- **Inventory-grid resize via the menu W field still unconfirmed** (carried from 0.5.1). Suspects: the
  RectMask2D-clipped `Player/PlayerGrid/Root`, and the 552-vs-554 trap.
- **Namespace reorganisation not done** — `BarrkUI.ChatOverhaul` still holds BarrkChat's code.
  Deliberate. If ever wanted, `VikingOS.BarrkUI.*` / `VikingOS.BarrkChat.*` is the shape, but it must move
  `RootNamespace` and the `EmoteSources` constants in the same commit (see the couplings below).
- **`Always Shout` and `Share Emotes` are still server-owned.** *"A chat on/off switch is all the server
  config needs"* could be read as "remove those two", but both were deliberate earlier decisions and are
  documented. Left alone on an ambiguous reading. Ask before changing.

---

## Standing rules

Shared code lives in `libs-Tools` via `<Compile Include>`, never copied. Chat rules are the server's, the
screen is the player's. KG Chat dies, KG Marketplace lives. Whole panels or nothing. Only UI *elements*
are sync candidates, never window positions. Config writes never happen per-frame during a drag.

**Freeing the CURSOR is not taking the INPUT, and `e.Use()` cannot close the gap.** IMGUI events and
ZInput are two independent readings of the same physical button, so consuming an IMGUI event stops our
own other handlers seeing it and tells the game nothing at all. Any window that wants a held mouse button
or the arrow keys has to claim `UIFocus.SetBlocksGameInput` as well as the cursor, or the game reads the
same gesture as an attack and a walk. (0.9.2, and it had shipped that way since the layout editor
existed.)

**Anything a config entry paints has to be REACHED by that entry's own change, not merely rebuilt for
new work.** A cache keyed on what the value USED to produce silently stops matching the moment we have
written our own output over the input — `Apply` looked for `woodpanel*` and, having renamed every one of
them to `VikingOS_Panel`, could never find one again. The cheapest safe answer is to repaint the shared
texture in place and never replace the object every consumer already points at: it reaches the ones this
pass will not walk, and it cannot leave a destroyed reference behind mid-pass. (0.9.2, and it is the
0.6.7 "a sprite is not an identity" lesson arriving from a third direction.)

**A watchdog has to start its clock when the thing it is watching OPENS, not when it first draws.** Those
are two different moments and only one of them is under the watchdog's control — Unity runs Update before
OnGUI, so a window opened from an IMGUI click is always at least one Update old before it has ever
painted. Miss it and the guard fires on the very first frame, every time, and the feature simply never
happens. (`EmojiPicker`, 0.9.2; shipped broken in 0.9.0 and 0.9.1.)

**An item must exist in exactly one place at every instant.** Valheim has no server-authoritative
inventory, so there is no atomic swap to be had and every design that pretends otherwise has a window in
which a disconnect destroys gear. Escrow releases only against an explicit acknowledgement from the
receiving client, sent only after the goods are demonstrably in an inventory, and naming the escrow record
with an id that came off the WIRE rather than one inferred from local state. (0.8.0.)

**At-least-once delivery REQUIRES a receiver-side ledger, or it just means twice.** Any retry-until-
acknowledged channel that moves items has to be paired with a persisted record of what has already been
applied, written before the acknowledgement. Without one, three ordinary events — a lost ack, a server
restart, a normal logoff — each produce a duplicate. (`TradeInbox`, 0.8.0.)

**Never assume a bad outcome can be undone by restoring a save.** Most servers run ServerCharacters; the
character is server-side and a rollback costs an admin, downtime and every other player's progress. Design
so the bad outcome does not happen, rather than so it can be corrected. (0.8.0.)

**A ZPackage has one cursor, and a writer must hand it back ready to read.** `Write` leaves it at the end
of what it wrote, so `Read(Write(x))` reads nothing — while the SAME payload works perfectly over the wire,
because `ZPackage.Write(ZPackage)` copies the whole buffer via `GetArray()` and the receiver rebuilds it at
position 0. A payload that only ever gets sent will therefore hide this forever. End every writer with
`SetPos(0)`. (`TradeItem.Write`, 0.8.0, found by `vikingos_tradetest` on its first run.)

**A preset is a complete screen, not a patch.** Loading one resets every element it does not name.
Anything else and switching between two presets gives you the union of both, and neither is reproducible.

**A sprite is not an identity, and that cuts BOTH ways.** Another mod can COPY a themed Image, and the copy
is missing from every ledger we keep while looking exactly like ours — that is the whole of the 0.6.7
crafting bug. Anything that recognises our own work must recognise it by what is *drawn*, not only by what
we remember doing. **Undoing our work needs the same test**: a ledger can only put back what it remembers
changing, so any "switch it off" path has to SWEEP for what is actually drawn or it leaves copies behind
wearing our look. (0.8.2, and it took the same bug twice to learn the second half.)

**Never let a "restore" record its own output as the original.** If the only thing available to restore to
is the value we just wrote, the honest answer is to decline the adoption, not to store it — a ledger that
says it put something back while putting our own sprite back is worse than one that admits it cannot.
(0.8.2.)

**A keystroke gate is about the KEY, not the situation.** "Stand down while the player is typing" exists so
one keypress cannot both type a letter and fire a shortcut. A function key types nothing, so it has nothing
to stand down for — and refusing it anyway costs the player the case they most want, because the UI you
most need to arrange is the one that is only on screen while you are typing in it. (0.8.2.)

**Never take a Valheim panel's RectTransform as its visible extent.** `m_player` is a 570x287 rect around
an inventory half again as tall. Measure what is actually *drawn* — the background Image, via
`PanelTheme.CollectBackgrounds` — or walk the subtree. This cost two rewrites of the inventory frame.

**A gilt frame must never be drawn around a hole.** Shipped three times in three disguises: the union of
every panel (0.6.0), clustered panel *rects* (0.6.1), transitive proximity merging (0.6.2). Whatever the
grouping rule, the test is the same — do the boxes inside the frame actually fill it?

**Never size a box with `GiltFrameTheme.S()` alone** — it carries `UITextScale` but not `UIFontSizeDelta`,
so a positive delta grows the text out of the box. Measure with `CalcSize`/`CalcHeight` on the style you
are actually drawing with. (Clipped the clock in 0.6.0 and the share card title in 0.5.1.)

**A click on VikingOS chrome defocuses the vanilla chat input** — `Chat.Update`, decompile 34306-34311.
Anything new drawn inside the chat window must be added to `OverOwnChrome` or it will close the window it
lives in.

**A "stand down while the user is typing" gate must never include the tool's own text fields.** It is the
one field guaranteed to be focused at the moment the user wants the tool to respond. (0.6.6.)

**`GUI.GetNameOfFocusedControl()` is only meaningful inside an IMGUI pass.** Asked from `Update` it
reports nothing, so the answer is always "not typing" and every vanilla hotkey gate lets keystrokes
through. Sample it in `OnGUI` and cache. (0.6.5.)

**When a panel is invisible to a name-based rule, print what is actually being drawn there before
touching the geometry.** Three rounds of tape-measuring frame maths were spent on a panel the collector
never saw at all. (0.6.7.)

**With ONE player on a server, chat never leaves that player's machine.** A shout is addressed to each
PLAYER in `GetPlayerList()` (34582) and a dedicated server is not a player; `InvokeRoutedRPC` (70934)
then skips `RouteRPC` entirely when the target is yourself. A server-side hook logs *nothing* in a solo
test and is not broken. Full writeup in `libs-Tools/VALHEIM-DEDICATED-SERVER-FACTS.md`.

**The GUID is `wubarrk.VikingOS` and it does not change.** If it ever must,
`ModPaths.MigrateLegacyNames` is the pattern to copy.

**PowerShell 5.1 reads and writes CP1252 unless told otherwise — never let it touch a source file.**
It reads a `.ps1` with no BOM as ANSI, so a script containing `☺` is corrupted *before it runs*; and
`Set-Content`/`Out-File`/`>` will happily rewrite a UTF-8 file as CP1252-with-BOM. One rewriting pass
turned `☺ Emoji`, `↩ Reply`, `⇄ Trade`, `✔ Confirmed`, `×` and the HUD clock's `·` into mojibake in
`ChatOverhaulWindow.cs`, `TradeWindow.cs`, `HudWidgets.cs` and 38 lines of `CHANGELOG.md` — it compiled
clean and would have shipped. Keep scripts pure ASCII (spell awkward characters as `[char]0x263A`), read
and write project files only through `[System.IO.File]::ReadAllBytes`/`WriteAllBytes` with an explicit
`UTF8Encoding($false)`, and prefer the editing tools over any shell rewrite. **Detect it structurally,
not by eye**: mojibake is text that survives a CP1252 encode followed by a UTF-8 decode, where genuine
UTF-8 throws — and *both* codecs must use exception fallbacks, because a lenient CP1252 encoder maps `✦`
to `?` and reports every clean file as corrupt. Verify the fix reached the DLL, not just the source: .NET
literals sit in the `#US` heap as UTF-16, so searching the built assembly for the correct codepoint and
the absence of the corrupt one is a real end-to-end check. (2026-08-06, caught only because the mojibake
happened to land in a diff being read before a commit.)

---

## Version history — the post-mortems worth keeping

### 0.6.7 — the crafting panel mystery, solved. It was never a frame bug.

Three sessions of *"the crafting panel has never appeared in a frame trace"* ended with one line of log.
`PanelTheme.DescribeBackgrounds` (added in 0.6.6 for exactly this) printed the biggest Images under each
panel root **regardless of sprite name**:

```
Crafting: 0 accepted, 162 active Image(s)
    skip AzuEPI_PlayerBkg sprite=VikingOS_Panel 1046x670 enabled=True  alpha=1.00   <- THE PANEL
    skip Bkg              sprite=VikingOS_Panel  590x670 enabled=False alpha=1.00   <- vanilla, switched off
```

**AzuExtendedPlayerInventory widens the crafting panel to hold the character preview by COPYING the
background image.** It disables the vanilla `Bkg` and draws its own `AzuEPI_PlayerBkg` (1046 wide,
anchored `a[(-0.8,0)..(1,1)]` so it reaches 456 units LEFT of the crafting root) over the pair. By the
time it copies, that background is already ours — so the copy wears `VikingOS_Panel` while being a
*different* `Image`. `IsPanelBackground` tested the swap ledger and the `woodpanel*` name; a copy answers
to neither.

Fix: a copy of one of our own sprites IS a panel background, and `Apply` now adopts copies into the ledger
so `Restore()` puts them back too — otherwise turning the theme off left that one panel black. Confirmed
in game: `5 background(s) -> 3 cluster(s) -> 3 frame(s)`, `USED AzuEPI_PlayerBkg`, the new
`frame 1: x1045 y313 w1431 h929` wrapping character preview and crafting as one box.

### 0.6.6 — the F10 trap, a regression the 0.6.5 keystroke fix caused

Fixing `HasTextFocus` made it, for the first time, actually return `true` — and
`LayoutEditor.TypingSomewhere()` stands the editor down whenever anything has text focus. So clicking into
the layout menu's **own** search box disabled the only key that closes the editor: *"i entered edit mode
and couldnt get out / f10 let me in but not out"*. The editor's own field is excluded from that gate now,
and any MouseDown outside the menu calls `GUI.FocusControl(null)`.

### 0.6.5 — the two bugs the multiplayer pass exposed

**The frame was being CLAMPED into the panel.** `ClampToScreen` existed so a rail against a screen edge
would not be drawn off it; what it did was move the rail *inwards*:

```
cluster 1: x1733 y-15 w787 h200      <- the panel, 15px above the screen top
frame   1: x1715 y12  w823 h191      <- clamped: top rail drawn 45px INSIDE the panel
```

Clamping is gone. A frame is exactly `panel ± Band`. Push a panel off screen and half its frame goes with
it, which is what a window running off an edge should look like.

**The keystroke leak** — see the `GetNameOfFocusedControl` standing rule above.

### 0.6.4 — transcript, theme master switch, hard version gate

`Chat/ChatRelay.cs`: a transcript at `config/VikingOS/Chats/chat-YYYY-MM-DD.log`, plus `outbox.txt` — any
line written there is broadcast as a shout and the file resets to its stub. That is what made a one-person
MP test possible. Hooked at `HandleRoutedRPC` **and** `RouteRPC`, deduped on `m_msgID`. Do not also log a
broadcast by hand: target 0 is handled locally as well as sent, which logged every server line twice.

`Gold Theme` (local, default true) became the master for everything painted onto Valheim's own UI, with
the panel re-skin and the gilt frames under it. Off = vanilla-looking game with chat, emoji, sharing and
the layout editor intact.

**Small boxes stopped moving the frame.** The weight/armour roundels are backgrounds anchored OUTSIDE
their panel (`Armor` at `a[(1,0.5)] pos(32,72)`), so counting them stretched the frame ~70px past the
panel on one side only. Anything under `MinFrameSide` is ignored outright.

### 0.6.3 — the coverage gate

A gilt frame drawn around a region ~40% open world. **Proximity merging is TRANSITIVE, and that is the
bug**: a narrow strip near two panels bridged them, and the union of A and C is a rectangle neither fills.
A merge must now earn its place — the boxes inside a frame must cover `MinCoverage` of it. Overlapping
boxes always merge, because two frames cannot be drawn through one another and read as two windows.
Merging is greedy **best-pair-first**, because the coverage gate makes the result order-dependent.

Also: **Deselect** (button, or a click on empty screen, both through `LayoutEditor.ClearMenuSelection()`),
and the server's `Enable VikingOS Chat` master switch — a **latch**, not a poll, read once at
`Player.SetLocalPlayer` on a client and at plugin `Awake` on a dedicated server. It cannot flip live by
design: half the overhaul is installed at `Chat.Awake` and at IL level when the plugin loads. Two things
it does not switch off, because neither reaches another player — the shout-capitalisation transpiler (it
*deletes* vanilla's case-forcing calls; there is no instruction to put back) and `Chat Text Size`.

### 0.6.2 — the border rework

*"Borders need to be dynamic, totally miss matched."* Frames are built from
`PanelTheme.CollectBackgrounds` — the background Images themselves, the same set the theme re-skins — so
they line up **by construction** and frame and fill can never disagree. Only the transform list is cached
(0.25s, plus an immediate rescan on a dead entry); every rect is read fresh from `GetWorldCorners` each
frame, which is what makes a customised layout keep its frame.

### 0.6.1 — the five SP #3 reports

Clustered frames (the union was a frame around the monitor); clock and weight meter measure themselves
and gained resize grips; the **Share Item box** docked to the character column, because vanilla's
ten-second chat hide-timer made the chat-docked strip unusable with the inventory open; `TrackChromeClick`
so the ☺ Emoji button stops closing the window it lives in; and list selection became a **pin** — solid
outline, halo for 4s, top priority in the mouse pick, owns the arrow keys. Deliberate asymmetry: the
wheel resolves **hover-first** (a pointing gesture), the keyboard resolves **pin-first** (the keys are not
aimed at anything).

---

## The rename (0.6.0) — still the thing to be careful around

Everything the player sees or types is **VikingOS**. **BarrkUI** (layout engine) and **BarrkChat** (chat)
survive as internal component names only.

| Was | Now |
|---|---|
| `BarrkUI.dll` | `VikingOS.dll` |
| `wubarrk.BarrkUI` (GUID + ConfigSync id) | `wubarrk.VikingOS` |
| `wubarrk.BarrkUI.cfg` | `wubarrk.VikingOS.cfg` |
| `config/BarrkUI/` | `config/VikingOS/` |
| `barrkui_debug/layout/dumpui/emotes/emotereload` | `vikingos_*` (no aliases kept) |
| `BarrkUI_ChatItem`, `BarrkUI_Emote`, `barrkui_emotecatalogue` | `VikingOS_*` / `vikingos_*` |
| `BarrkUI_LayoutEditor/LayoutMenu/ChatOverhaulWindow` | `VikingOS_*` |
| `BarrkUI_Panel/Badge/Emotes/ItemIcons` (Unity objects) | `VikingOS_*` |
| `BarrkUI_item:` (TMP link id) | `VikingOS_item:` |

**C# namespaces stay `BarrkUI.*`, and `RootNamespace` in the csproj stays `BarrkUI` — that one is
load-bearing.** An EmbeddedResource's logical name is `$(RootNamespace).$(RelativePath)`, so the ~3,800
emoji are baked in as `BarrkUI.EmojiAssets.*` and `EmoteSources` looks them up by that literal prefix.
Changing it without changing those constants in the same commit yields a **silently empty emoji library**.
A guard in `EmoteSources.AddEmbedded` now turns that into a loud `Diagnostics.Health` failure.

### Four couplings that must move together

1. `RootNamespace` ↔ `EmoteSources` resource prefixes. *(Guarded.)*
2. Unity object names ↔ `LayoutTarget.ObjectPrefix` — otherwise our own overlay objects appear in the
   player's element list. **One shared const.**
3. `LayoutMenu` control names ↔ its focus test — if they drift, edit-mode's single-key shortcuts fire
   while you are typing in the menu. **One shared const (`ControlPrefix`).**
4. Plugin GUID ↔ ConfigSync id — **derived from `Plugin.PluginGUID`/`PluginName`, never retyped.**

`ModPaths.MigrateLegacyNames` runs at the very top of `Plugin.Awake`, **before** `ConfigManager.Init`, and
moves the old cfg and config folder. If the cfg moved it returns true and Awake calls `Config.Reload()` —
**required**, because BepInEx built the ConfigFile around the new path before Awake ran and would
otherwise bind every setting to its default and overwrite the rescued file. One-way and non-destructive;
an existing VikingOS-named file always wins. Safe to delete once no machine has BarrkUI-named config.

---

## Run sheets

### SP (reuse for #5)

**Confirm the build first:** the log says `VikingOS v<version> loaded successfully` and the F10 menu title
matches.

1. Open the inventory. **Every gilt frame lines up with the black panel box it wraps** — nothing cut
   through, roundels inside, and **no frame with the world showing through the middle**. Open a chest and
   a crafting station and check again. If wrong: `vikingos_debug on`, open the inventory, read the trace —
   `PanelFrame` prints every cluster rect and its coverage, and `DescribeBackgrounds` prints what is
   actually being drawn under each panel root.
2. **F10, move and resize a panel.** Its frame must follow, live, and still fit after a relog.
3. **F10 with the search box focused, then F10 again** — it must let you out. Type a word with an M in it
   first; the map must not open.
4. **Share Item box beside the character panel.** Drop an item on it: item **stays in the inventory**,
   chat line shows the icon inline, hover card opens, a long name **wraps** instead of clipping.
   Then **drag it by its title row** (the three gold dots) — it must follow the cursor, stay put after
   closing and reopening the inventory, survive a relog, and hold its place at another resolution. It must
   NOT re-dock to the character panel once moved, and a drag must never start while an item is in hand.
   Dropping an item on the moved box still shares it.
5. Chat: the strip is **Shout + Emoji only** and is gone while the inventory is open. Drag the gold frame
   (window stays up, input refocuses), corner grip resize, then **click ☺ Emoji — chat must not close**.
6. Clock and weight meter: drag the gold corner grip on each — resizes, text grows with it, survives a
   relog.
7. F10 → search a hidden element → click the row: outline stays, halo pulses, arrow keys move it, and it
   drags **where it stands**. Then **Deselect**, and separately **click empty screen** — outline, grips
   and arrow-key aim all let go.
8. Theme master switch off: stock-looking Valheim, chat/emoji/sharing/layout editor all still working.
9. Watch: frame time with the inventory open (PanelFrame rescans the panel tree 4× a second), first-share
   hitch.
10. **Presets (0.8.0, untested).** Move three things. F10 → type a name → **Save**. Move them somewhere
    else, then **Load** — all three return AND the clock/weight/share box return with them. Now save a
    SECOND preset with only one thing moved, load it, and check the other two went back to default: a
    preset is a complete screen, so anything it does not name must reset. Check `config/VikingOS/presets/`
    holds readable JSON and that `layout.backup.json` was written by the load. Then ◀ ▶ through the list,
    and **Delete**.
11. **Whisper commands (0.8.0, untested).** Solo, `/w` and `/r` have nobody to talk to, so what SP can
    prove is only that they do not break chat: `/w` with no name prints the usage line, `/r` with no
    history says so, and an ordinary chat message still sends. Check the Whisper button opens a list that
    says "nobody else is on this server", and that clicking the chat strip's new buttons does NOT close the
    chat window (the 0.6.1 defect — every new control had to be added to `OverOwnChrome`).
12. **⚠️ THE TRADE SELF-TEST (0.8.0) — DO THIS ONE FIRST, before anything else on this sheet.** In a
    single-player world, carrying a few pieces of *gear* (not stacks — see the note the command prints, and
    nothing equipped), run in order and stop at the first FAIL:

    ```
    vikingos_debug on
    vikingos_tradetest roundtrip
    vikingos_tradetest swap 2
    vikingos_tradetest dupe 2
    vikingos_tradetest refund 2
    vikingos_tradetest status
    ```

    Every line is printed to the console **and** to `LogOutput.log`, so the log is what to keep. Each run
    ends `---- N check(s) passed, none failed.` **A single FAIL on `dupe` means the receiver's ledger is not
    working and trading does not ship** — that is the whole reason the command exists. `status` at the end
    must show escrow holding nothing.

### MP (both ends on the same version — it will not connect otherwise)

- Messages out and back, both directions. `vikingos_debug` on each client prints `chat : on`.
- Set `Enable VikingOS Chat = false` in the **server's** `wubarrk.VikingOS.cfg`, **restart the server**,
  rejoin: `chat : off (server switched it off)`, no VikingOS strip, no emoji picker, no share box, a share
  link arrives as plain text, Always Shout does nothing. Set it back, restart, rejoin: everything returns.
- **Whisper (0.8.0, untested).** `/w <name> hi` arrives on the other client only, in violet, and does NOT
  appear in anyone else's window or in `Chats/chat-*.log`. `/r` answers it. The Reply button shows the
  right name. A name with a space in it resolves (longest match wins).

- **⚠️ TRADING (0.8.0, wholly untested, and the one that can destroy items).** Two clients, both 0.8.0,
  server wired to 0.8.0. **THERE IS NO SECOND CLIENT — see the test problem above. This sheet is written
  for the day there is one; until then `vikingos_tradetest` covers steps 4, 7, 8 and 9 solo (`swap`, `dupe`
  and `refund` respectively) and nothing covers 1, 2, 3, 5 or 6.** Work through these in order and stop at
  the first failure:
  1. `/trade <name>` and the Trade button both raise a prompt on the other client. Decline works.
  2. Accept → both get the window. Drag items onto your half; they appear on the partner's right-hand
     column. Remove one with ×.
  3. Confirm on one side, then have the OTHER side change their offer — **both confirmations must clear.**
  4. Both confirm → items swap. Check quality, durability and crafter name survive, and that a stack
     arrives as the right count.
  5. **Full inventory:** the trade must be refused before anything leaves either pack, not half-completed.
  6. **The heartbeat.** Alt-F4 one client with the window open and nothing confirmed. Within ~6s the
     survivor's trade must end itself saying the partner disconnected, with **both inventories untouched**.
     Repeat with one side confirmed. This is the defence that should catch almost every real drop.
  7. **The disconnect tests that get past it — the whole reason the escrow exists.** Alt-F4 one client
     between the two confirmations and the deposit: the other side must not be left short. Then alt-F4 one
     client immediately AFTER both confirm, and log back in — the goods must arrive on login. Inspect
     `config/VikingOS/trades.json` on the server between each step; it holds the pending records and must
     be EMPTY once both sides have acknowledged.
  8. **The dupe test, and do this one properly.** Complete a trade, then check the client's
     `config/VikingOS/trade-inbox.json` names the delivery. Now stop the server, hand-edit `trades.json` to
     set that record's `collected` back to `false`, restart, and rejoin: the delivery is re-sent and the
     client must **acknowledge it without adding anything** (trace line: "was already applied"). The record
     then clears. If items appear a second time, the ledger is not working and nothing else should ship.
  9. Start a trade and have one player simply walk away without confirming: after 90s the depositor's
     goods are returned via the same claim path (log line on the server, items on next login).

- Then the carried-over list: server `emotes/` sync, oversized-GIF transcode, `vikingos_emotereload`
  admin/non-admin, cached emotes on rejoin, KG Marketplace trades with KG Chat dead, a share between two
  clients showing icon+card on the receiver.
