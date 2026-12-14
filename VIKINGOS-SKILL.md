---
name: vikingos-integration
description: Use when a Valheim mod should work with VikingOS (BepInEx GUID wubarrk.VikingOS): add a Hall of Arms slot, host a quest mod's journal and pinned quests, ship a layout preset, add a rune or HUD widget, or a main-menu card. Reflection only, no reference to VikingOS.
---

# Working with VikingOS from another mod

**OUTLINE (2026-12-13): the headings and the rules are settled; the steps are written as each API is built and checked.**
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
(to write: the RegisterSlot call, gear or holder, anatomy words, reading the slot back, the Changed event, AzuEPI.)

## 3. A quest mod hosted by VikingOS (QuestingQuestAPI): steps
(to write: what VikingOS binds, the claim rule, how to test with tools/questapi-shape and phase QA.)

## 4. A layout preset a server ships: steps
(to write: save from F10, take out theme/text/chat entries to move the HUD only, where the file goes, how elements not named reset.)

## 5. A rune and a HUD widget (VikingRunes, VikingWidgets): steps
(to write when built.)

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
(to write: the shape check against a given DLL, the client test's phases, what a NOT ASSESSED line means.)
