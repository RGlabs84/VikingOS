---
name: vikingos-integration
description: Use when a Valheim mod should work with VikingOS (BepInEx GUID wubarrk.VikingOS): add a Hall of Arms slot, host a quest mod's journal and pinned quests, ship a layout preset, add a rune or HUD widget, or a main-menu card. Reflection only, no reference to VikingOS.
---

# Working with VikingOS from another mod

**Written 2026-12-13 for VikingOS 0.13.0; every section's API is built.**
The reference is `API.md` beside this file. Where the two disagree, API.md and the code win.

## 1. The rules that hold for every VikingOS API
- Find it by reflection through `wubarrk.VikingOS`; never compile against VikingOS. The mod must load and run without it.
- Look the API up late (the first frame in a world, not in Awake), check `ApiVersion`, bind each member once, and switch your
  side off with one log line if a member is missing or of another shape.
- Primitive types only across the boundary (strings, numbers, arrays, delegates of them).
- Keys you register are saved with characters or layouts: 1 to 48 characters, no `;` or `=`, your mod's name in them, kept forever.
- Wrap every call in try/catch; never let a throw reach the game's frame.
- Server-authoritative work stays in your mod and on the server: VikingOS's APIs are client UI.

## 2. A slot in the Hall of Arms (VikingSlots): steps
API.md section 1 has every member.
1. On the first frame in a world, find `BarrkUI.VikingSlots` through the plugin `wubarrk.VikingOS`; check `ApiVersion == 1`.
2. Call `RegisterSlot(owner, key, label, prefabs, kind, anatomy, rune)`: `kind` is `"gear"` (worn, through the game's own `EquipItem`;
   the item must be equippable) or `"holder"` (kept only); `anatomy` is where the socket goes on the figure (`Head`, `Neck`, `Chest`, `Legs`,
   `Back`, `Belt`, `Finger`, `Trinket`, `Pack`, `Quiver`, `Satchel`; an unknown word means `Satchel`); `rune` is the one character on the
   empty socket. The key is saved with the character: keep it forever. The same key again replaces your slot.
3. Read the slot back with `GetItemPrefab(key)` or every slot with `GetSlotsJson()`; subscribe to `Changed` (raised on the main thread,
   each listener in its own try/catch) instead of polling.
4. With AzuExtendedPlayerInventory installed the Hall of Arms is off: your slot is still recorded and `Ready` stays false. Handle both.

## 3. A quest mod hosted by VikingOS (QuestingQuestAPI): steps
API.md section 2 says what VikingOS does with the quest mod's API; the quest mod documents the API itself.
1. VikingOS looks the API up late (the first frame in a world), checks `ApiVersion == 1` and binds the 17 members it uses, once. If one is
   missing or of another shape it switches its side off with one log line and the quest mod works on its own.
2. While the journal is available VikingOS shows the journal's stone on the Hall of Arms rune row (one of its six places) with the quest
   mod's own label and tip, and the rune opens and closes the quest mod's journal. The pinned-quests widget is hosted on VikingOS's HUD.
3. To check a new build of the quest mod against VikingOS: run `tools/questapi-shape` on the PACKED DLL (it compares every line of the
   frozen contract and the 17 bound members; PASS 5 of 5), then VikingOS's client test with `run-autotest.ps1 -Only QA -QuestDll <dll>`.

## 4. A layout preset a server ships: steps
API.md section 3.
1. Arrange the screen in the game, then save it from the F10 menu's preset row.
2. To move the HUD only, take the theme, text-size and chat entries out of the saved file (as the two example layouts do): a setting a
   preset does not carry is left as the player has it.
3. Hand players the file for `BepInEx/config/VikingOS/presets/`. Loading it puts every element it names where it says and every element
   it does not name back to its default spot.

## 5. A rune and a HUD widget (VikingRunes, VikingWidgets): steps
API.md section 4 has a complete plugin to copy (VikingOS's own test plugin) and every refusal's log line.
1. Register late (the first frame in a world), never in Awake: then it does not matter which plugin loads first. Without VikingOS, do
   nothing and log once.
2. A stone: `VikingRunes.RegisterRune(owner, key, label, tip, rune, onClick)`. The row has two free places (one while the quest mod's
   journal is there): read `Capacity`; past it you are refused, never squeezed in. The rune is an Elder Futhark character.
3. A widget: `VikingWidgets.RegisterWidget(owner, key, label, anchor, defaultX, defaultY, measure, draw)`. `measure` returns a Vector2
   (never zero while `preview` is true); `draw` only draws. VikingOS owns the mouse on it; its place is a local setting presets carry.
4. Label and tip are your own words, already in the player's language. A callback that throws three times is switched off for the
   session: wrap your own work.

## 6. A menu pack and a replacement scene: steps
The owner asked for this how-to (the scene-API page, 2026-12-13). API.md section 5 has every field.
1. **Make the folder** `BepInEx/config/VikingOS/MenuPack/` (or, for a modpack, any folder under its plugins) with a `vikingos-menu.json`
   holding `"apiVersion": 1` and a `name`. Copy `plugins/MenuPack-Example` as a start; rename its file to `vikingos-menu.json`.
2. **Pictures and music** are file names in that folder: `titleImage` or `titleText`, `background`, `loadingScreen` (`.png`/`.jpg`, at
   most 8 MB), `music` (`.ogg`), `splashCards` (up to 4). `hideButtons` from: credits, cinematics, boardgame, merch, changelog, log.
   Never ask to hide start, settings or quit: VikingOS refuses it.
3. **A scene of build pieces:** in a world (single-player or admin), build it, stand in its middle facing the view you want, run
   `vikingos_menuscene save <radius>`; stand where the character should stand on the character select and run `vikingos_menuscene character`.
   Or name a PlanBuild `.blueprint`/`.vbuild` in `scene` and give `camera` (and `characterCamera`, `characterPoint`) in the pack.
   Only BUILD PIECES can be placed at the menu: no trees, rocks or creatures.
4. **A scene from Unity** (for trees, creatures, your own models): one prefab in an asset bundle built with Unity 6000.0.x; name it in
   `sceneBundle` and `scenePrefab`. Put empty objects named `VikingOS Camera`, `VikingOS Character Camera`, `VikingOS Character Point` in the
   prefab for the views. No scripts: VikingOS removes every script that is not Unity's own. Animators play.
5. **Place it:** the scene's origin stands at Valheim's character spot; move it with `sceneOffset` `[x, y, z]` and turn it with `sceneYaw`.
   Valheim's ground stays, so lift or lower the scene with the offset's y until it sits on the ground.
6. **Check it:** start the game and read the `[menu pack]` and `[menu scene]` lines in `BepInEx/LogOutput.log`: what was found, what was
   refused and why, the pieces not placed by name, Valheim's props hidden, where the camera stands. Use Menu Pack off gives Valheim's own back.

## 7. Checking your integration
1. Read the `[VikingOS]` lines in `BepInEx/LogOutput.log`: every registration, refusal and switch-off is one line naming your key.
2. VikingOS's client test has a phase per API, each able to run alone from a fresh world: `HK` (runes and widgets; `-ApiTest` adds a
   separate stranger's plugin), `QA` (the quest mod; `-QuestDll`), `MM` (menu packs and the scene; `-MenuPack`), `NC` (the nearby-chests
   bag). A verdict is PASS, FAIL or NOT ASSESSED with the reason and a count: NOT ASSESSED means it did not run, never that it passed.
3. A quest mod's packed DLL is checked against the frozen contract offline with `tools/questapi-shape` before any game run.
