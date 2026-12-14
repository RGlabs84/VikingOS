# VikingOS: design

Started 2026-12-13 for 0.13.0. VikingOS had no design doc before this: its earlier promises live in the README and CHANGELOG and
were checked by the client autotest's phases. This doc holds the promises from 0.13.0 on, one checkable line each. The claims
are checked in `DESIGN-CHECK.tsv` (the `design-check` skill).

## 1. Shout without a map pin (0.13.0)

1. A player can turn on **Hide My Position When Shouting**: a local setting, off by default, and a *Hide Pin* button beside *Shout* on the chat bar.
2. While it is on, a shout the player sends carries a point far off the map, not their position, on every route a shout takes: ordinary chat, Always Shout, an item share and a GIF share.
3. A shout carrying that point puts no Shout pin on any map, a player without VikingOS included.
4. A player with VikingOS draws no floating text and no compass mark for that point.
5. The shout still reaches every player's chat log.
6. **Allow Hidden Shouts** is server-owned (ServerSync), on by default. While it is off, the client stops hiding, and the button is greyed with a tip saying why.
7. While Allow Hidden Shouts is off, the server puts the sender's real position back on every shout carrying an off-map point that passes through it, so a client that ignores the rule still pins.
8. A line the server broadcasts from `outbox.txt` carries the off-map point: it no longer pins the world centre.
9. The README says the limit: a player who shares their position on the map is still shown by that.

## 2. Personal chat colours (0.13.0)

1. Five local settings: Say, Shout, Whisper, Guild and Group colour. All start unset (alpha 0), which changes nothing.
2. A picked Say, Shout or Whisper colour shows in the chat log and on the floating text above the speaker.
3. VikingOS's own `/w` lines use the Whisper colour when one is picked.
4. With Guilds or Groups installed, their chat lines are recoloured to the Guild or Group colour, and nothing else is changed. Without them, nothing is patched and one log line says so.

## 3. The inventory hitch (0.13.0, measurement only)

1. With debug logging on, a frame where VikingOS's own work takes over 8 ms is logged with a per-section breakdown.
2. The client rig opens and closes the inventory twenty times and records every frame. It records the same with VikingOS removed (`-Baseline`), so the two can be compared.
3. No fix is claimed until the numbers name a cause.
4. VikingOS adds at most about 3 ms to the game's own worst frame within a second of opening and of closing the inventory (the owner's decision, 2026-12-14, "Accept, reword" on the lead's pop-up: step 8's 19.8 and 21.4 ms against the baseline's 17.2 and 18.0, inside the five baseline runs' spread after an opening and 3.0 ms over it after a closing, with VikingOS's own work at most 3.10 ms a frame).
   Which part makes the 3 ms (VikingOS's own work or the collections the accepted IMGUI cost brings) is on the next version's to-do list.
5. VikingOS's own work stays under 8 ms in every frame of the 20 cycles.
6. VikingOS's own per-frame code allocates nothing with the inventory shut (the client rig's phase AL). What Unity's IMGUI allocates for
   each text line it draws (about 48 bytes) and each button (about 32) stays, so the collector runs more often than without VikingOS
   (4 collections against the baseline's 1 over the 20 cycles). The owner accepted that cost on 2026-12-14 ("Accept Unity's cost", on
   the lead's pop-up) instead of drawing the widgets' text from cached images, which changes how its edges look.
7. VikingOS's share of the first opening after entering a world is under 16 ms.
8. The figure in the gear panel is drawn at most every other frame while the inventory is open, and a gear change on its own frame.

## 4. Traps

1. A shout in a one-player world never reaches the server: `Chat.SendText` sends one packet per player. So the server's rewrite can only be shown with a second party (`run-mp.ps1`, phase N).

## 5. The two demo layouts (0.13.0, the owner's picks of 2026-12-13)

1. VikingOS carries two demo layouts in its DLL: "Example: Modded Server" (take 3 of the review page) and "Example: Split View" (take 1).
2. **Example Layouts** is a local setting, off by default. While it is off, neither demo is written into the preset folder.
3. Switched on, both are written into `config/VikingOS/presets/` at once, and the F10 preset row lists them under their names in the player's language. Nothing is applied until a player loads one.
4. Loaded, each keeps the promises of its take: nothing overlaps, everything keeps a 16 px margin from the screen edge, stamina's bar bottom is level with health's and eitr's middle with stamina's (within 2 px).
5. Point 4 holds at a second resolution as well as at 1920 x 1080.
6. The demos place the whole HUD (pieces they do not name go back to their default spots, as with every preset) and nothing else: loading one leaves the player's theme colours, text sizes, chat settings and which widgets are switched on (with their compass-pin choices) as they were. The files carry only "8 - Window Positions" entries (positions and sizes), and a preset load leaves any entry it does not carry alone.

## 6. The six-place rune row (0.13.0, the owner: "Grow the row to six")

1. The Hall of Arms rune row has six places: VikingOS's four, the quest mod's journal while its API offers one, and the rest free for other mods' stones.

## 7. VikingRunes and VikingWidgets: other mods' stones and HUD widgets (0.13.0, the owner: "Ship both anyway")

1. Another mod, found by reflection only, can register a stone on the rune row (in a free place; past them refused) and a click runs its callback.
2. The rules hold: the same key under the same owner replaces; another owner's key, a bad key and a full row are refused.
3. A stone or widget whose callback throws three times is switched off; the Hall of Arms and the HUD go on.
4. A registered widget is drawn on the HUD, its place is a local setting, and layout presets carry it.
5. A separate plugin with its own id and no reference to VikingOS registers a stone and a widget, and they work.

## 8. Menu packs (0.13.0, the owner's answers on the main-menu API page)

1. A pack is files only, found in `config/VikingOS/MenuPack` or a modpack's plugins; no pack code runs.
2. A pack's title takes the place of Valheim's logo; its background stands behind the main menu.
3. A pack can hide Valheim's buttons, never Start Game, Settings or Quit.
4. A pack's music plays as the menu's music.
5. A pack's picture is on the loading screens.
6. The start-up splash shows VikingOS's card, then the pack's, before Valheim's own; the patcher changes nothing else and the game starts.
7. Anything wrong in a pack is refused piece by piece with a log line; the rest stands.

## 9. A replacement scene behind the menu (0.13.0, the owner's answers on the scene-API page)

1. A pack's scene of Valheim's build pieces stands behind the main menu; a piece the game does not have is left out and named.
2. A scene carries data, never code: no script but Unity's own is left in it, no physics.
3. The menu's camera and the character select's spot move to the scene's.
4. Valheim's own props inside the scene's area are hidden; its ground, sea and sky stay; a character is never hidden.
5. A Unity asset bundle's prefab stands in the scene with its scripts removed.
6. The piece cap (10,000 by default) is applied while reading: a huge scene cannot stall the menu.
7. The example scene ships as the owner approved it.

## 10. The nearby-chests bag (0.13.0, the owner's answers on the nearby-chests page)

1. A Nearby chests button stands under the bag, and under the container panel when a chest or a Backpacks backpack is open; greyed while the server has the bag off.
2. The server lists the 48 nearest chests within its range that the player may use; not one past the range, another player's private one, one under another player's ward, or one in use.
3. The bag shows one cell per kind with its total across chests, grouped by type.
4. A click takes a stack from the nearest chest holding it; the chest is in use during the move and closed after.
5. A stack put back goes to the nearest chest already holding that kind with room.
6. The server refuses a chest that is private, warded, past the range or in use, for a joined client as for the host.
7. The timed refresh does not hitch.
8. With Backpacks by Smoothbrain installed the button still stands clear of the backpack's panel.

## 11. The quest mod hosted by VikingOS (0.13.0)

1. VikingOS reads the quest mod's API (ApiVersion 1) and shows its journal stone while the journal is available; the rune opens and closes the quest mod's journal.

## 12. Text shadows on the HUD (0.13.0, the owner: "Ship B only")

1. The HUD's text shadow is the cached one (B), the owner's pick; today's shadow (A) is gone and there is no setting.
2. A line that changes (the clock's tick, the compass's bearing) redraws its shadow without any frame losing the HUD's text or its
   shadow, and without making a new texture (the owner, 2026-12-13: "there is also a flicker every second the clock ticks").

## 13. The Start button joins your server (0.13.1, the owner's answers on the Start-button page, 2026-12-14)

1. With one server in FastLink's servers file, Start reads "Join <server name>" and joins it; FastLink need not be installed.
2. The file is read as FastLink reads it; FastLink's example servers are never joined.
3. The file's password goes only to that server, is not kept afterwards and is never logged; a refused one is not sent again until the file changes.
4. An "Other Worlds" button under Start does what Valheim's Start Game does.
5. With no file, more than one server in it, or the setting off, the menu is exactly Valheim's.
6. FastLink's error on the start screen does not stop the rest of it.
