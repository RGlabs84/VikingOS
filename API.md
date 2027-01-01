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
| `VikingRunes`, `VikingWidgets` | a rune of your own; a HUD widget of your own | [4](#4-vikingrunes-and-vikingwidgets-a-rune-stone-and-a-hud-widget-of-your-own) |
| Menu packs | a server's own title, background, music, loading screen, splash cards and 3D scene (files only) | [5](#5-menu-packs-a-servers-own-look-for-the-start-screens) |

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

## 4. VikingRunes and VikingWidgets: a rune stone and a HUD widget of your own

Both in namespace `BarrkUI`, `ApiVersion = 1`, found by reflection (`asm.GetType("BarrkUI.VikingRunes")`,
`"BarrkUI.VikingWidgets"`). Check `ApiVersion` before any call.

```csharp
public static class VikingRunes
{
    public const int ApiVersion = 1;
    public static int Capacity { get; }   // other mods' stones the row takes in all: 2, or 1 while the quest mod's journal stone is there
    public static bool RegisterRune(string owner, string key, string label, string tip, string rune, System.Action onClick);
    public static bool SetRuneVisible(string key, bool visible);
    public static bool UnregisterRune(string key);
}

public static class VikingWidgets
{
    public const int ApiVersion = 1;
    public static int Capacity { get; }   // 8
    public static bool RegisterWidget(string owner, string key, string label, string anchor, float defaultX, float defaultY,
        System.Func<float, bool, UnityEngine.Vector2> measure,
        System.Action<float, float, float, float, float, bool> draw);
    public static bool UnregisterWidget(string key);
}
```

The rules, for both:

- **Keys**: 1 to 48 characters, without `;` or `=`, your mod's name in them, kept forever. The same key under the same owner
  **replaces** the entry (new label, tip, glyph, callbacks: that is how a language change is handled); the same key under another
  owner is **refused** (false, one log line naming both).
- **Faults**: every call into your mod (`onClick`, `measure`, `draw`) runs inside VikingOS's own try/catch. A throw skips that call
  with one log line; **three throws in a session switch the entry off** for the session. The Hall of Arms and the HUD go on.
- **Words**: `label` and `tip` arrive already in the player's language: they are your text, and VikingOS's translation checker has
  nothing to check there.

VikingRunes:

- The Hall of Arms rune row has **six places**: VikingOS's four (Skills, Stats, Wardrobe, Loadouts), the quest mod's journal while
  its API offers one, and the rest free. A registration past `Capacity` is **refused**, never squeezed in.
- `rune`: its first character must be an Elder Futhark rune (U+16A0 to U+16F8); anything else is drawn as ᛟ, with one log line.
- `onClick` runs from the stone's button, on the main thread, outside any IMGUI pass.
- A registration or `SetRuneVisible` rebuilds the row **once** (never per frame, never per opening).

VikingWidgets:

- `anchor`: `"left"`, `"right"` or `"center"`: which edge (or the middle) the saved x is; a right-anchored widget grows leftwards.
  `defaultX`, `defaultY`: fractions of the screen, used until the player moves it.
- `measure(scale, preview)` returns the size to draw at, in pixels; `Vector2.zero` means nothing to draw this frame. While the layout
  editor is open `preview` is true and it **must** return a non-zero stand-in size, so an empty widget can be grabbed. A Vector2,
  not an array, so the call makes no garbage every frame.
- `draw(x, y, width, height, scale, preview)` **only draws**, at the scale passed in (the player's resize changes it). VikingOS owns
  the mouse on a widget (drag, corner resize, snapping) and puts the GUI colours and matrix back after it. Buttons inside a widget
  are not supported in ApiVersion 1.
- Both run in VikingOS's OnGUI, in every event pass but Layout.
- Each widget gets four **local** settings, bound at registration in `6 - HUD Widgets (other mods)`: `<key> X`, `<key> Y`,
  `<key> Size`, `<key> Shown`. They are the player's own screen (never synced) and **layout presets carry them**. The two example
  layouts carry none, so a registered widget stands at its own default there. A preset loaded while your mod is absent cannot place
  your widget; its values stay in the preset file for the next time.
- The widget hides with the HUD, as VikingOS's own do.

**What `Capacity` counts.** `VikingRunes.Capacity` is how many other mods' stones the row takes in all (registered ones
included): 2, or 1 while the quest mod's journal stone is there. A `RegisterRune` with a new key is refused once that many are
registered. `VikingWidgets.Capacity` is 8, counted the same way.

**A complete plugin** that adds a stone and a widget. It is VikingOS's own test plugin (`tools/vos-apitest`), word for word: copy
it, change the plugin id, the keys and the words. It references the game and BepInEx only, never VikingOS.

```csharp
// VOSApiTest: another mod's rune stone and HUD widget in VikingOS, the way any mod adds them.
// No reference to VikingOS: it is found by its plugin id, and called through reflection. Works whichever of the two plugins loads
// first (it registers on the first frame in a world, not in Awake), and does nothing - one log line - when VikingOS is not installed.
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

namespace VOSApiTest
{
    [BepInPlugin("wubarrk.vos-apitest", "VikingOS API test", "0.1.0")]
    public class VosApiTest : BaseUnityPlugin
    {
        const string VikingOSId = "wubarrk.VikingOS";

        // Read by VikingOS's client test (phase HK); a real mod needs none of these.
        public static bool SawVikingOS, RuneRegistered, WidgetRegistered;
        public static int Clicks, Measures, Draws;

        private bool _tried;

        private void Update()
        {
            // Late, on purpose: on the first frame in a world, both plugins have long been loaded, in whatever order BepInEx chose.
            if (_tried || Player.m_localPlayer == null) return;
            _tried = true;

            if (!Chainloader.PluginInfos.TryGetValue(VikingOSId, out PluginInfo info) || info?.Instance == null)
            {
                Logger.LogInfo("VikingOS is not installed: nothing to register.");
                return;
            }
            SawVikingOS = true;

            Assembly vikingOS = info.Instance.GetType().Assembly;
            Type runes = vikingOS.GetType("BarrkUI.VikingRunes");
            Type widgets = vikingOS.GetType("BarrkUI.VikingWidgets");
            if (ApiVersion(runes) != 1 || ApiVersion(widgets) != 1)
            {
                Logger.LogWarning("VikingOS is installed, but not with the VikingRunes / VikingWidgets this mod knows (ApiVersion 1): nothing registered.");
                return;
            }

            // A rune stone on the Hall of Arms rune row. label and tip are this mod's own words, already in the player's language.
            RuneRegistered = (bool)runes.GetMethod("RegisterRune").Invoke(null, new object[]
            {
                "VikingOS API test", "vosapitest.rune", "API test", "The VikingOS API test plugin's stone", "\u16A8",
                (Action)(() => Clicks++)
            });

            // A HUD widget, placed, moved, sized and hidden with the HUD by VikingOS.
            WidgetRegistered = (bool)widgets.GetMethod("RegisterWidget").Invoke(null, new object[]
            {
                "VikingOS API test", "vosapitest.widget", "API test", "left", 0.02f, 0.45f,
                (Func<float, bool, Vector2>)Measure,
                (Action<float, float, float, float, float, bool>)Draw
            });
            Logger.LogInfo($"VikingOS found: rune registered {RuneRegistered}, widget registered {WidgetRegistered}.");
        }

        private static int ApiVersion(Type api) =>
            api?.GetField("ApiVersion", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() is int v ? v : 0;

        // The size to draw at, in pixels, at the scale VikingOS passes in. Never zero while preview is true (the layout editor is open).
        private static Vector2 Measure(float scale, bool preview)
        {
            Measures++;
            return new Vector2(150f * scale, 34f * scale);
        }

        // Draws only: VikingOS owns the mouse on the widget, and puts the GUI colours back afterwards.
        private static void Draw(float x, float y, float width, float height, float scale, bool preview)
        {
            Draws++;
            GUI.Label(new Rect(x + 6f, y + 6f, width - 12f, height - 12f), "API test widget");
        }
    }
}
```

**Load order.** Register late, as above (the first frame in a world), never in `Awake`: then it does not matter which of the two
plugins BepInEx loaded first. With VikingOS absent the plugin above does nothing and logs `VikingOS is not installed: nothing to
register.` once.

**What VikingOS logs when it refuses** (one line each, in VikingOS's log; `RegisterRune` / `RegisterWidget` return false):

| Case | Log line |
|:--|:--|
| a bad key | `VikingRunes: RegisterRune('<key>') from <owner> refused: the key must be 1-48 characters without ';' or '='` |
| no callback | `VikingRunes: RegisterRune('<key>') from <owner> refused: no onClick` |
| the key is another mod's | `VikingRunes: '<key>' is <their owner>'s; <owner> cannot register it (refused).` |
| the row is full | `VikingRunes: the rune row has no free place for <owner>'s '<key>' (capacity <n>; refused).` |
| not a Futhark rune (accepted, drawn as ᛟ) | `VikingRunes: '<key>' gave no Elder Futhark rune (U+16A0..U+16F8); it is drawn as ᛟ.` |
| your onClick threw | `VikingRunes: <owner>'s '<key>' threw on click (<n> of 3): <message>`, then after the third `VikingRunes: '<key>' switched off for this session after 3 faults.` |
| a widget's bad key, or no measure/draw | `VikingWidgets: RegisterWidget('<key>') from <owner> refused: <reason>` |
| VikingOS not finished loading | `VikingWidgets: RegisterWidget('<key>') from <owner> refused: VikingOS's settings are not loaded yet` (register later: on the first frame in a world) |
| the widget key is another mod's | `VikingWidgets: '<key>' is <their owner>'s; <owner> cannot register it (refused).` |
| 8 widgets already | `VikingWidgets: 8 widgets are registered already; <owner>'s '<key>' is refused.` |
| your measure or draw threw | `VikingWidgets: <owner>'s '<key>' threw in measure (<n> of 3): <message>` (or `in draw`), then `VikingWidgets: '<key>' switched off for this session after 3 faults.` |

A successful registration logs `VikingRunes: <owner> registered '<key>'.` (or `VikingWidgets: ...`).

**Checked** by the client test's phase HK, which calls both APIs by reflection as written here: a registration, a replacement,
another owner's key, a bad key, the row full, a non-Futhark glyph, hiding a stone, a click, three throws from `onClick` and from
`measure`, a widget's settings in a saved preset, and its preview size in the layout editor. With `run-autotest.ps1 -ApiTest` it
also loads the plugin above beside VikingOS and checks its stone, its callback and its widget; with `-ApiTest -Baseline` (VikingOS
absent) it checks the one "not installed" line. Not checked by a test: the missing-callback refusals, the ninth widget, a
registration before VikingOS's settings load, and BepInEx loading the two plugins in the other order (the rig cannot choose the
order; registering late makes it not matter, by design).

## 5. Menu packs: a server's own look for the start screens

A **menu pack** gives Valheim's start screens a modded server's own look. It is **files only**: one folder with a `vikingos-menu.json`
and the pictures and music it names. **No pack code ever runs**, and nothing is downloaded. A piece that is missing or wrong falls
back to Valheim's own for that one piece, with one line in the log; a pack that cannot be read at all leaves Valheim's menu as it is.

**Where VikingOS looks**, in this order; the first found is used:

1. `BepInEx/config/VikingOS/MenuPack/vikingos-menu.json` (a server owner's or a player's own; an update never touches it);
2. `BepInEx/plugins/**/vikingos-menu.json` (a modpack's own package), the first by path if there are several (the others are named
   in the log).

**The file:**

```json
{
  "apiVersion": 1,
  "name": "Example: Modded Server",
  "titleImage": "title.png",
  "titleText": "Example: Modded Server",
  "background": "background.jpg",
  "loadingScreen": "loading.jpg",
  "music": "menu.ogg",
  "hideButtons": ["credits", "cinematics", "boardgame", "merch", "changelog", "log"],
  "splashCards": ["card.jpg"]
}
```

| Field | What it does | Rules |
|:--|:--|:--|
| `apiVersion` | must be `1` | any other number: the whole pack is ignored |
| `name` | the pack's name, in the log | at most 60 characters |
| `titleImage` | a picture where Valheim's logo was (at most 800 x 300 canvas units, at its own shape) | `.png` or `.jpg` |
| `titleText` | words in the menu's own font, when there is no `titleImage` | at most 60 characters; no rich-text tags |
| `background` | a picture behind the main menu (only the main menu: the character and world screens keep Valheim's 3D scene) | fills the screen at its own shape; another screen shape crops its edges, never squashes |
| `backgroundVideo` | **(0.14.0)** a film behind the main menu, looped, without sound; the `background` picture shows until its first frame is there, and stays if this computer cannot play it, so name both | `.webm` (VP8) only, at most 64 MB |
| `loadingScreen` | the picture of the loading screen (a world loading, a respawn), of the menu's overlay as a world starts, and behind the progress bar on the start-up splash | Valheim's blue tint is dropped |
| `music` | the main menu's music, played by Valheim's own music player (its fade, mixer and Music volume) | `.ogg` (Ogg Vorbis) only, at most 20 MB |
| `skipIntro` | **(0.14.0)** `true`: Valheim's intro film before the menu is left out, so the pack's menu shows at once | the player's own setting is not changed, and Cinematics still plays the film |
| `hideButtons` | Valheim's buttons to hide, by name from the list above | **Start Game, Settings and Quit can never be hidden**: a player always keeps a way in, to the settings, and out |
| `splashCards` | up to 4 cards on the start-up splash, each 2 s, before Valheim's own logos | `.png` or `.jpg`, shown whole on black |

Every file name is a **name in the pack's own folder**: no folders, no `..`. A picture is at most 8 MB.

### Several scenes, one drawn at each start (0.14.0)

A pack may list up to 12 `scenes`. **One is drawn at random each time the game starts**, and stays until the game is closed: the splash,
the menu, the character select and the loading screens all show the same one. The log names it.

```json
{
  "apiVersion": 1,
  "name": "Example: Modded Server",
  "titleImage": "title.png",
  "background": "harbour.jpg",
  "loadingScreen": "harbour.jpg",
  "scenes": [
    { "name": "The harbour", "background": "harbour.jpg", "backgroundVideo": "harbour.webm" },
    { "name": "The peaks", "background": "peaks.jpg", "loadingScreen": "peaks.jpg", "scene": "peaks-scene.json" }
  ]
}
```

A scene may name any field of the pack except `hideButtons` and `apiVersion`; what it names wins over the pack's own, and what it leaves
out stays the pack's. Its `name` is for the log. **VikingOS 0.13 does not know `scenes`** and shows the pack's own fields, so keep a
`background` beside them.

**Making a film:** a loop of 10 to 20 seconds, 1920x1080, 30 frames a second, looks right on most screens; end it where it begins. With
ffmpeg: `ffmpeg -i in.mkv -c:v libvpx -b:v 6M -an out.webm`. `.webm` with VP8 is the one kind Unity plays on both Windows and Linux.

### A replacement scene behind the menu

A pack may also replace the 3D scene behind the main menu and the character select. Valheim's ground, sea and sky stay; its own props
where the scene stands (its campfire, its stones) are hidden. Two kinds, alone or together:

- **A list of build pieces** (`scene`): Valheim's own build pieces, and the server's modded ones, by name and position. Everything the
  hammer, hoe and cultivator place can be listed; **trees, rocks and creatures cannot**: the menu has no copy of them (Valheim 1.0.32's
  menu has no `ZNetScene`; they load only with a world). A piece the game does not have is left out and named in the log.
- **A Unity asset bundle** (`sceneBundle`): one prefab, built with **Unity 6000.0.x** (Valheim 1.0.32's), for what the piece list cannot
  bring: trees, rocks, your own models, creatures that idle (Unity's own `Animator` plays). **A bundle carries data, never code**: every
  script in it that is not Unity's own is removed before it is shown, with every rigidbody, joint, camera and audio listener.

| Field | What it does |
|:--|:--|
| `scene` | the piece list: VikingOS's `scene.json`, or a PlanBuild `.blueprint` / `.vbuild` file |
| `sceneBundle` | the bundle file (any name; `.bundle`, `.assets`, `.unity3d` or none), at most 512 MB |
| `scenePrefab` | the prefab's name in the bundle; empty: the bundle's first |
| `sceneTextures` | **(0.14.0)** the pack's own pictures in the bundle's materials: `{ "_MainTex": "wall.jpg" }`, material slot to file, at most 8. Each takes the place of the bundle's picture in every material that has that slot, with the same wrap and filter settings, so one bundle can serve several scenes |
| `sceneValues` | **(0.14.0)** numbers of the bundle's materials, by name: `{ "_Exposure": 0.8 }`, at most 8. For a shader's own settings, such as its brightness |
| `sceneOcclusion` | **(0.14.0)** `false`: the start screen's camera draws no corner shadows (ambient occlusion). For a scene whose far part is pictures on a wall: without it a grey band shows where the wall meets the floor |
| `sceneOffset` | `[x, y, z]` metres: where the scene's origin stands from Valheim's character spot (default `[0, 0, 0]`) |
| `sceneYaw` | degrees: the whole scene turned round its origin |
| `camera` | the main menu's view: `{"position": [x, y, z], "lookAt": [x, y, z]}` or `"rotation": [qx, qy, qz, qw]`, from the origin |
| `characterCamera`, `characterPoint` | the character select's view, and where the character stands (same shape) |

The camera spots are taken from the pack first, then from the bundle's own marker objects (named `VikingOS Camera`, `VikingOS Character
Camera`, `VikingOS Character Point`), then from the scene file; with none, the camera looks at the whole scene from in front of it.
The character select keeps Valheim's own spot unless one is named.

**`scene.json`**, VikingOS's own piece list (positions from the scene's origin):

```json
{
  "apiVersion": 1,
  "name": "My yard",
  "camera": { "position": [0, 3.2, -11], "lookAt": [0, 1, 1.5] },
  "characterPoint": { "position": [0.6, 0, -1.8], "lookAt": [0.6, 0, -4] },
  "pieces": [
    { "prefab": "fire_pit", "position": [0, 0, 0], "rotation": [0, 0, 0, 1] },
    { "prefab": "piece_groundtorch_wood", "position": [5, 0, 5], "rotation": [0, 0, 0, 1], "lit": false },
    { "prefab": "woodwall", "position": [0, 0, 6], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1] }
  ]
}
```

A fire is shown burning unless `"lit": false`. **PlanBuild's files** are read as PlanBuild 0.20.0 reads them: `.blueprint` piece lines
`name;category;x;y;z;qx;qy;qz;qw;info[;sx;sy;sz]` under `#Pieces`, and `.vbuild` lines `name qx qy qz qw x y z`.

**A living scene (0.14.1).** Beside `pieces`, `scene.json` may hold any of these. The game draws all of it live; an older VikingOS ignores them.

| Field | What it is |
|---|---|
| `props` | a list like `pieces`, but of any of the game's own prefabs by name: trees, rocks, plants (`Pinetree_01`, `FirTree`, `Rock_4`). Data only: no script runs, nothing blocks |
| `ground` | a `.bin` file beside `scene.json` (at most 32 MB): land of its own in Valheim's terrain shader. `VMG1`, the number of patches (int, 1 to 8), then per patch: width and height (int, 2 to 1024), x y z of each point (float, metres from the scene's origin; rows run away along +z), the biome colour of each (4 bytes, `Heightmap.GetBiomeColor`), its paint (1 byte: 0 none, 1 dirt, 2 paved, 3 cultivated) |
| `birds` | `[{ "prefab": "Crow", "centre": [16, 11, 58], "radius": 17, "speed": 8, "count": 4, "size": 1.6 }]`, at most 8 flocks of 20 |
| `viking` | the game's own Viking: `position`, `yaw`, `body` (0 or 1), `skin` and `hairColour` (0 to 1), `gear` by slot (`Helmet`, `Shoulder`, `Chest`, `Legs`, `BackLeft`, `BackRight`, `Hair`, `Beard`, `Utility`) |
| `viking.own` | `true`: once the player has played on a server with this pack, their own look stands there. It is kept in `BepInEx/config/VikingOS/menu-hero-<pack>.json` when the game saves the character: body, hair, colours and the worn gear, nothing else |
| `viking.planted` | an item set in the ground (`plantedAt`, `plantedTurn` in degrees, `plantedSize`), with `handAt`, the point his right hand rests on |
| `view` | `sun` (height and bearing in degrees), `sunColour`, `sunPower`, `ambient`, `fog` (density), `fogColour`, `sunFogColour`, `wind` (x, z, strength), `sway` (how far the camera drifts), `clear` (`true`: the menu's fog planes and blur are off, and its sky and sea come along to where the scene stands) |

**Making one in the game:** build it in a world (single-player, or as an admin), stand in its middle, look the way the menu should
look, and type `vikingos_menuscene save 30` in the console (the radius in metres, 5 to 200). It writes every build piece in that radius,
and your view, to `BepInEx/config/VikingOS/MenuPack/scene.json`, and names it in that folder's `vikingos-menu.json` (making one if there
is none). Then stand where the character should stand on the character select, look the way that view should look, and type
`vikingos_menuscene character`. The menu shows the scene at the next start.

**Size:** at most **10,000 pieces** by default; past that the rest are left out, with one log line. A player can change the cap in
`9 - Main Menu`, **Menu Scene Piece Cap**. Pieces are placed 150 a frame while the menu shows; a big scene appears a little later.

**The start-up splash** runs before any plugin loads, so VikingOS's package carries a small **preloader patcher**,
`patchers/VikingOS.Splash.dll`. It adds one call at the end of Valheim's `SceneLoader.Awake` and changes nothing else; if it cannot,
it logs why and Valheim's splash runs as always. It shows VikingOS's own card, "A Thorium Wubarrk Production", then the pack's cards,
then Valheim's own logos (never replaced). A click or a key skips a card. Server owners using AzuAntiCheat: patchers are checked apart
from plugins, so allow `VikingOS.Splash.dll` there as you do any patcher.

**The player's two settings**, in `9 - Main Menu`: **Use Menu Pack** (on; off gives Valheim's own menu and splash) and **Studio Card
On Start** (on; off skips VikingOS's own card). Both are the player's own and read when the game starts.

**The example.** The package carries one in `plugins/MenuPack-Example`: a text title, the Raven Iron Games card, two buttons hidden,
and a campsite yard of 24 of Valheim's own build pieces as its scene (`scene.json`). Its file is named `vikingos-menu.example.json`, so
it is never used by itself: copy the folder to `BepInEx/config/VikingOS/MenuPack/` and rename the file to try it.

**Not in ApiVersion 1:** an intro film, and moving cameras.

**Checked** by the client test's phase MM, with `run-autotest.ps1 -MenuPack` and a test pack made of plain generated files
(`tools/vos-autotest/make_test_pack.py`): the pack found; the title, the background, the hidden buttons and the music on the menu;
Start Game and Quit kept when the pack asks to hide `start`; both loading screens; and, from the log and the splash's own pictures,
the patcher's call, both cards, the loading picture behind the progress bar and the release of Valheim's start-up. For the scene: the
pieces placed and one that does not exist left out by name, no script but Unity's left, the fire burning, the camera at its spot, the
character spot moved, Valheim's props hidden, and a real Unity 6 bundle placed with its scripts removed. **Not checked by a test:** how a
scene looks (that is the owner's review page), a bundle built with another Unity version, a scene past the cap in the game.
