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

## 6. A main-menu card: steps
(to write when built.)

## 7. Checking your integration
(to write: the shape check against a given DLL, the client test's phases, what a NOT ASSESSED line means.)
