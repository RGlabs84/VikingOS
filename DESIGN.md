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
4. With the fixes, the worst frame within a second of opening and of closing the inventory is no worse than the game's own without VikingOS (the same 20 cycles, the baseline run).
5. VikingOS's own work stays under 8 ms in every frame of the 20 cycles.
6. VikingOS allocates nothing on every frame of normal play in the layout engine, so the collector runs no more often than without VikingOS.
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
