# VikingOS: what other mods can use

**For mod authors.** VikingOS 0.13.0. Every API here is found **by reflection** and takes and returns primitive types (strings,
numbers, arrays of them, delegates of them), so a mod that uses it needs **no reference to VikingOS** and still loads when
VikingOS is not installed. VikingOS's BepInEx GUID is `wubarrk.VikingOS`.

Sections that say **not yet built** are the plan for 0.13.0 and change until they ship; everything else is in the code today.

| What | For | Section |
|:--|:--|:--|
| `BarrkUI.VikingSlots` | adding a slot of your own to the Hall of Arms | [1](#1-vikingslots-a-slot-of-your-own-in-the-hall-of-arms) |
| Your API, hosted by VikingOS | a journal rune and a pinned-quests widget for a quest mod | [2](#2-the-quest-mods-journal-and-pinned-quests-hosted-by-vikingos) |
| Layout presets | shipping a screen layout a server or player can load | [3](#3-layout-presets-and-the-two-example-layouts) |
| `VikingRunes`, `VikingWidgets` | a rune of your own; a HUD widget of your own | [4](#4-vikingrunes-and-vikingwidgets-not-yet-built) |
| The main-menu API | your own card on the main menu | [5](#5-the-main-menu-api-not-yet-built) |

---

## 1. VikingSlots: a slot of your own in the Hall of Arms

`public static class BarrkUI.VikingSlots` (in `HallOfArms/VikingSlots.cs`), `ApiVersion = 1`. Additive changes keep the version;
a breaking change bumps it.

| Member | What it does |
|:--|:--|
| `const int ApiVersion` | 1 |
| `bool Ready` (property) | true while the Hall of Arms holds rows for the local player |
| `event Action Changed` | raised on the main thread when the slots or what is in them change; each listener runs in its own try/catch |
| `bool RegisterSlot(string owner, string key, string label, string[] prefabs, string kind, string anatomy, string rune)` | adds a slot that accepts the items whose prefab name is in `prefabs`; false, with a log line, when the arguments are not usable |
| `string GetItemPrefab(string key)` | the prefab name of the item in the slot, or null |
| `string GetSlotsJson()` | every slot as JSON: `[{ "key", "label", "owner", "kind", "anatomy", "available", "cell", "item", "worn" }]` |

The rules of `RegisterSlot`:

- **`key`**: 1 to 48 characters, without `;` or `=`. Put your mod's name in it (`"mymod.spellbook"`). It is saved with the
  character, so **keep it forever** once you release it. Registering the same key again replaces your slot. VikingOS's own keys
  are refused.
- **`kind`**: `"gear"` (the item is worn while it is in the slot, through the game's own `EquipItem`, so it must be equippable)
  or `"holder"` (the slot only keeps the item; nothing is equipped). Anything else means holder.
- **`anatomy`**: where the socket goes on the figure: `Head`, `Neck`, `Chest`, `Legs`, `Back`, `Belt`, `Finger`, `Trinket`,
  `Pack`, `Quiver`, `Satchel`. An unknown word means `Satchel` (the strip under the figure).
- **`rune`**: the one character drawn on the empty socket.
- With **AzuExtendedPlayerInventory** installed the Hall of Arms is off: `RegisterSlot` still records the slot, and `Ready`
  stays false.

```csharp
// No reference to VikingOS: find the type through the plugin, call through reflection.
if (BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("wubarrk.VikingOS", out var info))
{
    var api = info.Instance.GetType().Assembly.GetType("BarrkUI.VikingSlots");
    var register = api?.GetMethod("RegisterSlot");
    bool ok = register != null && (bool)register.Invoke(null, new object[] {
        "MyMod", "mymod.spellbook", "Spellbook", new[] { "MyMod_Spellbook" }, "holder", "Satchel", "ᚨ" });
}
```

---

## 2. The quest mod's journal and pinned quests, hosted by VikingOS

Here VikingOS is the **caller**: it reads the quest mod's public API, `QuestMod.QuestingQuestAPI` (plugin GUID
`wubarrk.questymctreasureface`, `ApiVersion = 1`). The quest mod documents its own API; this section says what VikingOS does with it.

- **A soft dependency.** VikingOS declares `[BepInDependency("wubarrk.questymctreasureface", SoftDependency)]`: it loads after the
  quest mod when both are installed, and runs alone when it is not.
- **Looked up late, bound once.** On the first frame in a world, VikingOS finds the type, checks `ApiVersion == 1`, and binds the
  17 members it uses into typed delegates (the list: `Quests/QuestApiShape.cs`). A member missing or of another shape switches the
  whole reader off with one log line; the quest mod then draws its own windows, as it would without VikingOS.
- **The journal rune.** The Hall of Arms journal rune calls `ToggleJournal()` while `JournalAvailable` is true.
- **The pinned quests.** VikingOS's quest widget (HUD widget 4, *Quest Tracker* in the config) calls `ClaimPinned("VikingOS")`
  and then, inside its own widget machinery (place, drag, resize, presets, hiding with the HUD), `MeasurePinned` and `DrawPinned`.
  The quest mod's own readout stands down while VikingOS holds the claim.
- **The claim rule VikingOS keeps.** It releases the claim itself (`ReleasePinned("VikingOS")`) whenever it would stop measuring:
  no player (from death to respawn), the widget switched off, leaving the world, or three faults in one world (it then stands down
  for that world). It claims again as soon as it hosts again. A hidden HUD keeps the claim: the quest mod's silence rule does not
  count time while the HUD is hidden.
- **Checked:** `tools/questapi-shape` compares a given `QuestMod.dll` with the frozen contract (45 lines) and with the 17 members
  VikingOS binds; the client test's phase QA runs VikingOS with the real quest mod (journal rune, widget, preset, claim).

---

## 3. Layout presets and the two example layouts

A **preset** is a whole screen: `config/VikingOS/presets/<name>.json`, saved and loaded from the F10 menu's preset row.

- A preset names **elements** (each by its path, with its offset, scale, rotation and size) and **settings** (positions and sizes
  of VikingOS's own widgets and windows, and optionally theme, text-size and chat entries).
- Loading one puts every element it names where it says, and every element it does **not** name back to its default spot. A
  setting it does not carry is **left as it is**. So a preset that carries only positions moves the screen and nothing else.
- **Two example layouts ship inside VikingOS** (embedded in the DLL): *Example: Modded Server* and *Example: Split View*. They
  are written into the preset folder only while the local setting **Example Layouts** (`7 - Layout`, off by default) is on, and
  nothing changes until a player loads one. They carry positions and sizes only: a player's colours, text sizes, chat settings
  and which widgets are switched on stay as they are. The game scales the whole HUD with the screen, so they keep their
  proportions at other screen sizes.
- **Shipping a layout of your own** (a server's): arrange the screen in game, save it from the F10 preset row, and hand players
  the file to drop into `config/VikingOS/presets/`. Take out the theme, text-size and chat entries if the layout should move the
  HUD only, as the two examples do.

---

## 4. VikingRunes and VikingWidgets (not yet built)

Planned for 0.13.0, the signatures agreed with the lead; this section is written when they are built and checked.

- **VikingRunes**: a rune stone of your own on the Hall of Arms rune row, with a click delegate.
- **VikingWidgets**: a HUD widget of your own, measured and drawn by your delegates inside VikingOS's widget machinery (as the
  pinned quests are in section 2). Up to 8 widgets; keys 1 to 48 characters without `;` or `=`; a widget that throws three times
  stands down.

## 5. The main-menu API (not yet built)

Planned for 0.13.0: your own card on the main menu, with a preloader patcher shipped inside the package. This section is written
when it is built and checked.
