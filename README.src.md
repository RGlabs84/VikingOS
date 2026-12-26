<!-- README schema v4 -->
<!--
  SOURCE of the store README (README schema v4). Edit THIS file, then run from this folder:
    python3 ../libs-Tools/readme-forge/forge_readme.py README.src.md HexiumDist/README.md --schema 4 --manifest HexiumDist/manifest.json --code-root . --check-badges
  The forge writes HexiumDist/README.md. Never edit that output.
  The mod is VikingOS (folder BarrkUI). Numbers that live in the code or the shipped assets (emoji, loadouts, defaults, ranges)
  come from readme_gen.py ({{gen ...}}), never typed here.
-->
# 🛡️ VikingOS

{{rune ᚢ | VIKINGOS | REBUILD VALHEIM'S INTERFACE | c9a227}}
{{badge VERSION | {{version}} | 8b1e1e}}
{{badge CLIENT-SIDE | SERVER OPTIONAL | 1f4e79}}

| ⌨️ **F10** | 😀 **{{gen emoji}}** | 🎒 **{{gen loadouts}}** | 🧭 **Pins** |
|:-:|:-:|:-:|:-:|
| edit mode: move, scale and turn the screen | emoji names, with a picker and autocomplete | gear sets, one click each | every map pin, on the compass |

> *"THE HEARTH IS THAT WAY," he bellowed, because the gods had decreed that any man raising his voice must also lose the shape of his words. A Viking may shout. A Viking may also be understood. It was never obvious why he could not do both.*

### Press **F10**. Everything on your screen is now yours to move.

Health, stamina, the hotbar, the minimap, the crafting list — and the hundred smaller pieces inside them, other mods' panels included. Drag, resize, scale, turn. It snaps like a real editor and comes back exactly on any monitor.

Then it keeps going: **your gear in slots of its own**, beside your bag or round a living portrait of your Viking, **a chat that behaves like a modern one**, **trades that cannot vanish halfway**, and a **compass, clock and weight meter** across the top of the screen. All of it drawn in code — no textures, and the metal is a colour picker.

{{shot screenshots/01-hero-preview.jpg | The VikingOS inventory in game: gear slots and a live figure of the Viking beside the bag | The default look: your bag, your gear in slots of its own, and your Viking beside them.}}

---

{{rune ᛞ | NEW IN {{version}} | A MENU THAT CHANGES | 8b1e1e}}

**A server's menu pack can now move, and can look different every time the game starts.**

🎲 **Several scenes, one drawn at each start.** A menu pack can list up to 12 scenes, each with its own background, loading picture, music and 3D scene. One is drawn at random when the game starts and stays until you close it.

🎞️ **A film behind the menu.** A pack can name a looping film as its background: falling water, drifting clouds, a burning shore. It plays without sound under the menu's own music. The still picture shows first, and stays if a computer cannot play the film.

{{shot screenshots/02-menu-film.jpg | The main menu of a PvP server's menu pack: its title over a film of a waterfall between snowy pines | One of three scenes in the Blood Fury server's menu pack; the water falls behind the buttons.}}

⏭️ **Straight to the menu.** Valheim plays its intro film before the menu at every start. A pack can leave it out; it stays under *Cinematics*.

🖼️ **One bundle, many scenes.** For pack makers: `sceneTextures` puts the pack's own pictures into an asset bundle's materials.

🩹 **Mods load on a fresh Valheim.** Until the game's settings have been saved once, and on Linux at every start, mods that ask for a translated word while loading were cut off with "Steamworks is not initialized", and servers refused the player as a wrong version. VikingOS now loads first and lends the game English for those seconds; your own language is settled at the start screen as always.

🔹 **Versions must match.** A server on 0.13.1 and a player on 0.14.0 cannot play together, either way round. Update the server and its players together. A menu pack made for 0.13 works as before.

---

{{rune ᚾ | BEFORE YOU INSTALL | READ THIS | b8860b}}

| | If… | Then… |
|---|---|---|
| 🛑 | you run **KG Marketplace & Server NPCs** | set `EnableKGChat = false` on the **server**. The rest of KG Marketplace is unaffected. |
| ⛔ | you run **HUDCompass** | pick one. Two compasses fight for one strip of screen. |
| 🤝 | you play on a **server** | server and players update together — it only accepts the same version. |
| 🛡️ | you ever **remove VikingOS** | type `vikingos_slots_unpack` in the console (F5) first, so your Hall of Arms empties into your bag. |
| 🪓 | you move **another mod's** panel | it may misbehave — it was not written expecting it. Right-click puts it back. |

---

{{rune ᛖ | I | THE SCREEN IS YOURS | c9a227}}

**Move, resize, scale and rotate anything — and it survives a new monitor.**

| You | It |
|---|---|
| **F10** | outlines everything you can adjust, other mods' panels included |
| **Drag** · **Ctrl + drag** | moves the whole panel · just the piece under your cursor |
| **Corner grip** | resizes the box; the contents re-flow to fit |
| **Scroll** or **+ / −** | scales it |
| **`[` / `]`** | turns it a quarter turn (**Shift**: 15°) — the text stays upright |
| **Right-click** | puts that one back |
| **Esc** or **Close** | leaves edit mode; the pause menu stays shut |
| **Search box** | finds any element by name, even buried under three panels |
| **Save** in the preset row | keeps the whole screen as a named layout; **Default** becomes your fresh-profile screen |

<details>
<summary>📖 <b>Read the saga</b> — how it remembers, and why it plays nicely with other mods</summary>

**It does not work from a list.** VikingOS walks the interface and offers everything it finds, so the pieces *inside* panels are adjustable and panels from **other mods** show up without VikingOS knowing they exist. How deep it looks is a setting ({{key Element Depth}}).

**A layout built at 4K comes back right at 1080p.** Valheim measures every 16:9 screen as the same 1920×1080 interface units, and VikingOS stores your changes in those units.

**It cooperates instead of overruling.** Each change is stored as a difference from where the element already was. If another mod moved your hotbar, that is the starting point — and reset returns it to what *your* mods intended, not to vanilla. Your whole layout is one small file: delete it to start fresh, or send it to a friend.

**Snapping is everywhere** — edges and centres line up with the screen, other panels and VikingOS's widgets, with a gold rule showing what matched (**Alt** suspends it). **Grids re-flow**: narrow the hotbar and it wraps onto a second row. **Stat bars widen without breaking**: a wider health bar still grows when you eat. **Scale and rotate happen about the centre**, not the corner Valheim would swing them from.

**The menu is a window like any other.** Drag it by any empty part; its roll-up button (edit mode stays on) is on its bottom row.

{{shot screenshots/03-f10-menu.jpg | The VikingOS edit menu open on the right of the game screen with its preset row and element list | The F10 menu, a window like any other: drag it by any empty part.}}

**Saved screens** are complete screens, not patches — panels, widgets, metal colour, text sizes — so two presets always give two results, and your current layout is copied aside before every load. They are ordinary files in `config/VikingOS/presets/`.

**Two example screens ship with VikingOS**, off until you switch on {{key Example Layouts}}: then *Example: Modded Server* (the bars and status effects by the minimap on the right) and *Example: Split View* (the bars on the left, the status effects under the minimap) appear in the preset row. Switching it on changes nothing on screen; loading one does, like any preset. The examples place the whole HUD (pieces they do not mention go back to their default spots); your colours, text sizes, chat settings and which widgets are switched on stay as they are. They keep their proportions at other screen sizes, because the game scales the whole HUD with the screen.

> ⚠️ Moving another mod's interface can make that mod snap back, redraw in the wrong place or stop answering clicks. That is two things arranging one object, not a bug in either. Right-click puts it back; deleting your layout file undoes everything.

</details>

---

{{rune ᛉ | II | THE HALL OF ARMS | c9a227}}

**Your gear gets its own slots.** Open the inventory and they are there beside your bag. A new profile gets Preview: oak flush against the bag, every slot a cell the size of the bag's own, a rune cut into each, and your character beside them — live, wearing what you wear. Want only the slots? Compact drops the figure. Three more arrangements stand your character in a carved stave-church doorway, every slot laid out round them like Ultima Online's paperdoll. Oak and iron every way.

| You | It |
|---|---|
| **Right-click** a helmet, a cape, a ring | goes to its slot; whatever was there comes back to your bag |
| **Drag it out** of its slot | comes off |
| **Hover an empty slot** | says its name and what goes there — *Helm: Your helmet goes here.* |
| **Carry anything** | lights up the slots that take it |
| **Put arrows or bolts in an arrow slot** | the bow shoots from there first, then from the bag; right-click a stack to make it the one in use |
| **Carry an item onto your figure** | goes where it belongs — a weapon into your hand (every arrangement but *Compact*) |
| **Press P** | opens the Hall of Arms on its own ({{key Hall of Arms Key}}); a Close button or **Esc** shuts it, and so does opening the map |
| **Alt+Z · Alt+X · Alt+C** | uses the three pouch slots — a mead, food, a torch |

{{shot screenshots/04-hall-window.jpg | The Hall of Arms opened on its own in a window over the game, with its slots, runes and figure | Press P and the Hall of Arms opens on its own, with a Close button.}}

| On the panel | |
|---|---|
| **Preview** | what VikingOS starts with: *Compact*, with your live figure in a frame beside the slots. The frame narrows to fit, and where there is no room for it at all you get *Compact* |
| **Compact** | no figure, every slot a bag-sized cell, four to a column, inside the bag's own gold frame, with the armour and weight roundels on its oak. More slots add a column, so every slot always has a cell |
| **UO Body · Strip · Grid** | your figure in the doorway — live, dressed as you are; drag to turn them — with the slots round it and weapon and shield below |
| **The slots** | helm · neck · chest · legs · quiver — cape · belt · finger · trinket · backpack — the Wishbone and Wisplight · wings · arrows · the pouch |
| **ᛚ ᚲ ᛊ ᚹ ᛚ** | quest journal · skills · what your gear gives you · Wardrobe · Loadouts |
| **Five arrangements** | *Preview*, *Compact*, *UO Body*, *Strip*, *Grid* ({{key Arrangement}}) — every slot movable in F10 |

🏹 **Arrows and bolts** in slots of their own, with a quiver bar on the HUD · 🦴 **Wishbone and Wisplight** worn beside your belt, not instead of it · 💍 **Jewelcrafting, Backpacks, BowsBeforeHoes** get Neck, Finger, Backpack and Quiver slots · 🪽 **Wings of the Valkyrie** get a Wings slot · 👘 **Wardrobe** — wear one item, show another, everyone sees it · 🎒 **Loadouts** — {{gen loadouts}} gear sets, one click each · ↪ **Coming from AzuEPI?** Your gear moves over by itself.

🧰 **The nearby-chests bag.** A *Nearby chests* button under your bag opens one searchable bag of every stack in the chests around you, grouped by kind, with the total of each. Click a stack to take it, drop one from your bag to put it back. The server decides which chests you may use: within its {{key Range}} (20 m unless changed, 40 at most), by Valheim's own privacy and ward rules, and never a chest someone else has open. Off with {{key Nearby Chests}} on the server.

{{shot screenshots/05-nearby-chests.jpg | The Nearby Chests window beside the bag: a search box, stacks grouped by kind with their totals, and a Close button | Every stack in the chests around you, in one window beside your bag.}}

<details>
<summary>📖 <b>Read the saga</b> — the arrangements, arrow slots, Wardrobe, Loadouts, other mods, and moving from AzuEPI</summary>

**Worn gear leaves your bag**, so the bag is for what you carry. An item that does not belong in a slot is refused, and anything Hall of Arms cannot place stays in your bag — **nothing is ever dropped.**

**Five arrangements.** *Preview* is the one VikingOS starts with: *Compact* with your live figure beside the slots. In both, the rune stones are a small row beneath the slots, and Stats, Wardrobe and Loadouts open beside the panel. *UO Body*, *Strip* and *Grid* keep the figure in its doorway and differ in where the slots stand round it; {{key Panel Scale}} sizes those three, while Preview and Compact are always drawn at the bag's own cell size. {{key Arrangement}} switches between them.

**Arrow slots.** {{key Arrow Slots}} says how many there are: 0 to {{gen arrow_max}}, {{gen arrow_default}} unless you change it. The bow shoots from them first — Arrows 1, then Arrows 2, and so on — and from the bag after that. Right-click a stack to make it the one in use; it stays in its slot. Pick up more of a kind that is already there and it tops the stack up. Lower the number and the arrows in a slot that goes away move to your bag. A turret you load from your inventory takes from the slots first too.

**ᛊ What you wear gives** — armour, carry weight, movement, eitr, and every resistance and weakness on one page.

**ᚹ Wardrobe** — give your helm, chest, legs or cape another item's look while the real one keeps its armour. Carry the item whose look you want and press **Take the look**; **Hide** puts a helm or cape out of sight (the helm also has a one-click eye on its slot); **Clear** shows what you wear. Everyone sees the look, with or without VikingOS.

**ᛚ Loadouts** — *Raid*, *Hunt*, *Forge*, *Voyage*, *Feast*. **Keep** remembers what you wear; **Wear** puts it back on from your inventory. A loadout never makes anything; it tells you what it could not find.

**Jewelcrafting, Backpacks, BowsBeforeHoes and Wings of the Valkyrie** get their slots when installed. Each mod still equips and draws its own items — Hall of Arms gives them a home, and honours Jewelcrafting's own Ring and Necklace slot settings.

**Coming from AzuExtendedPlayerInventory?** Remove it and play: the gear you wore in its slots moves into Hall of Arms the first time, every move written to the log. Keep it instead and VikingOS steps aside, only dressing AzuEPI's panel in oak and iron.

</details>

---

{{rune ᚨ | III | THE CHAT | c9a227}}

**A chat that behaves like the one you use every day.**

| | |
|---|---|
| 😀 **{{gen emoji}} emoji** | `:joy:` `:fire:` `:skull:` — every Discord name, {{gen animated}} of them animated, a picker and autocomplete |
| 🎞️ **GIF search** | `/gif cat dance` — it pops up big for everyone in range |
| 🏰 **Server emotes** | admins drop PNGs and GIFs in a folder; every player gets them |
| 🔠 **Your capitals kept** | `Head SE from Haldor` stays `Head SE from Haldor` |
| 📣 **Always Shout** | every message at shout range, no `/s` |
| 🤫 **Real whispers** | `/w <player>` reaches one person anywhere; `/r` replies |
| 🪟 **A real window** | drag its gold frame, resize its corner, scale it with the wheel |
| 📜 **A daily log** | everything said, in a plain text file |

{{shot screenshots/06-chat-pickers.jpg | The chat window with its button bar and the emoji picker open above it | The chat window with its emoji picker open: a picker and autocomplete, in one frame.}}

📣 **Shout without a map pin.** A *Hide Pin* button beside *Shout* on the chat bar ({{key Hide My Position When Shouting}}). Your shouts still reach everyone's chat, but no Shout pin lands on their map and no floating text marks where you stand, for players without VikingOS too. It hides what a shout gives away: a player who shares their position on the map is still shown by that. The server decides with {{key Allow Hidden Shouts}} (on unless its owner turns it off); off, the button greys out and the server puts the real position back on every shout.

{{shot screenshots/07-hide-pin.jpg | The chat window's button bar: Shout, Hide Pin, Emoji, GIF and Whisper | The Hide Pin button beside Shout on the chat bar.}}

🎨 **Your own chat colours.** One per channel: {{key Say Colour}}, {{key Shout Colour}}, {{key Whisper Colour}}, and {{key Guild Colour}} and {{key Group Colour}} with **Guilds** and **Groups** installed. They show on your screen only, in the chat log and above a speaker's head. Each starts unset, which keeps today's colours.

{{shot screenshots/08-chat-colours.jpg | The chat log with Say, Shout and Whisper lines each in its own colour, and guild and group lines | Each channel in a colour of your own.}}

<details>
<summary>📖 <b>Read the saga</b> — emoji, GIFs, server emotes and the window</summary>

**Emoji.** The built-in set is [Twemoji](https://github.com/jdecked/twemoji), with Google's [Noto](https://googlefonts.github.io/noto-emoji-animation/) for the animated ones. Type `:fi` and suggestions pop up; type a full name and press space and it completes itself. Emoji show in the text over people's heads too, wide emotes draw wide, {{key Emote Size}} makes them as big as you like, and **hovering one shows it large**.

**GIF search** is powered by [KLIPY](https://klipy.com), its adult-content filter **on its strictest setting by default** ({{key GIF Content Filter}}) — and on a server, the setting is the server's. It works with no setup on a shared key; if that allowance runs out, a free key of your own takes two minutes (below). Your game talks to KLIPY directly; the server relays only a short address, and nothing is saved to disk.

**Server emotes** are cached, so a rejoin costs nothing, and **oversized GIFs are shrunk by the server** instead of refused. When names collide: the server wins, then your own packs, then the built-ins.

**The capitals fix** removes vanilla's forced-case rewrite and nothing else. It happens on your machine, so it fixes messages from vanilla players too.

**The window**: log, input line and controls travel together; the history stays inside the box instead of spilling over the game; it pulls itself back on screen after a resolution change; the button row docks top, bottom or side.

**The pickers** (emoji, GIF and player) work like the rest of the chat: drag one by any empty part, close it with its Close button or **Esc**, and opening one closes the other two.

</details>

---

{{rune ᚹ | IV | BETWEEN VIKINGS | c9a227}}

**Show off a find. Trade without trusting anyone.**

| | |
|---|---|
| 🎒 **Share an item** | drop it on the **Share Item** box — the party hovers its name for the full stat card, in their own language |
| ⇄ **Trade** | the **Trade** button or `/trade` — two columns, both confirm, any change tears up both confirmations |

{{shot screenshots/09-trade-window.jpg | The trade window with two empty offer columns and a Confirm button and a Cancel button | The trade window: you offer on one side, your partner on the other, and both confirm.}}

<details>
<summary>📖 <b>Read the saga</b> — why a trade here cannot lose your gear</summary>

A straight swap between two players has a moment where an item has left one pack and not yet reached the other — and a disconnect there is how gear gets lost. **VikingOS never does that.** The server takes both sides, and only then hands each of you the other's: your item is in exactly one place at every instant.

A partner who drops is noticed within seconds and the trade simply ends with nothing moved. A swap that went through waits for you at your next login, and a delivery that arrives twice is recognised rather than paid twice. Items arrive whole — quality, durability, crafter, and anything other mods attached.

**One button ends a trade.** The bottom-right button and **Esc** cancel it, and the button says what it will do in each phase. Nothing else can: opening another VikingOS window during a trade is refused. A trade request that arrives while the map or the pause menu is open waits until you close it.

Shared item cards are worked out on the reader's machine, so other mods' stat changes show through. The item never leaves your bag.

> ⚔️ Trading needs VikingOS on the **server**. Item cards need it on **both ends**.

</details>

---

{{rune ᚱ | V | THE HUD | c9a227}}

**Everything you keep opening the map or the bag for, already on screen.**

| | |
|---|---|
| 🧭 **Compass** | a tape of the horizon with **every map pin on it** — yours, the game's, and every other mod's |
| 🕰️ **Clock** | your time, the server's, and the in-game day |
| ⚖️ **Weight meter** | `45/300` at a glance; blinks red when you are overloaded |
| 🗺️ **Minimap** | **+ / −** buttons and the wheel to zoom; drag it across the screen |
| 🏹 **Pouch and quiver** | the three pouch slots with their keys, and beside them one cell per arrow slot, a gold rim on the stack in use |

<details>
<summary>📖 <b>Read the saga</b> — the compass, and dragging the widgets and bars</summary>

The compass follows your camera, not your body, so it turns with the view; north is lit. It reads the **same pin list the minimap reads**, so a pin from a mod released tomorrow is on it too. Other players show as the map's red figure, and whatever you look towards names itself with its distance. Hide a pin type on the map and it hides here as well. Range ({{key Compass Pin Range}}), pin count ({{key Compass Pin Limit}}), icon size ({{key Compass Pin Size}}) and names ({{key Compass Pin Names}}) are all settings.

The clock, compass and weight meter start lined up and stay lined up as you resize them; drag them anywhere while the cursor is free, and resize them by the gold grip.

The pouch and the quiver are Hall of Arms bars, and they drag straight with the mouse the same way, with the same snapping; **F10** still moves and scales them. The quiver shows only the arrow slots you have, and goes away when {{key Arrow Slots}} is 0.

</details>

---

{{rune ᚲ | VI | THE LOOK | c9a227}}

**Black and gold, four carvings, and any metal you like.**

| | |
|---|---|
| ⬛ **Whole panels re-skinned** | inventory, containers, crafting, skills, trophies — never a half-themed seam |
| ✨ **Four frames** | **Gilt** · **Runic** · **Serpent** · **Ironbound** ({{key Frame Style}}) — switch live, nothing moves |
| 🎨 **The metal is a setting** | silver, bronze, black iron, verdigris — one colour value ({{key Metal Colour}}); it rebakes while you watch |
| 🔠 **Every text size** | titles, labels, buttons, rows — each on its own dial |
| 🎛️ **Features without the look** | one switch ({{key Gold Theme}}) turns the painting off and keeps everything else |
| 🪟 **Windows that agree** | the trade window, the F10 menu, the Hall of Arms on **P** and the chat with its pickers all work alike: drag by any empty part, they remember where you put them and stay on screen, the middle scrolls on a short screen (the wheel no longer zooms the camera while one is open), and a Close button or **Esc** closes one window per press |

**Fatty** and **TortalPortal** share VikingOS's frame — give them the same metal colour and they read as one family.

---

{{rune ᚦ | VII | YOUR SERVER'S MENU | c9a227}}

**Give your server start screens of its own.**

🚪 **Start joins your server.** If your modpack, or you, put one server in Azumatt FastLink's server file (*BepInEx/config/Azumatt.FastLink_servers.yml*), the main menu's button reads *Join* and the server's name. It takes you to your characters and joins, sending the file's password to that server only; a `character` named in the file starts at once. An *Other Worlds* button under it is Valheim's own Start Game. FastLink itself does not need to be installed: VikingOS reads the file as it is. With no file, several servers in it, or only FastLink's example servers, your menu is untouched. Off with {{key Start Joins Your Server}}.

{{shot screenshots/10-start-join.jpg | The main menu with a button reading Join and the server's name, and Other Worlds under it | Your server on the Start button (here a test server, VOS Rig), with Other Worlds under it.}}

🏰 **Menu packs: your server's own start screens.** A server can give the main menu its own title, background, music and loading pictures, and stand a 3D scene of its own behind the menu and the character select: Valheim's pieces from a list (saved in game with `vikingos_menuscene save`, or a PlanBuild blueprint) and an asset bundle for models of its own. A pack is files only; no pack code ever runs. An example ships in *plugins/MenuPack-Example*, switched off until you rename its file (its README says how). Off with {{key Use Menu Pack}}.

{{shot screenshots/11-menu-pack.jpg | The main menu with the example menu pack: its own title, and a campsite scene behind the buttons | The example pack: the server's own title and a 3D scene behind the menu.}}

🎬 **A start-up card.** "A Thorium Wubarrk Production" for two seconds before Valheim's own logos, as an example of the splash cards a pack can add. A click skips it; {{key Studio Card On Start}} turns it off.

{{shot screenshots/12-studio-card.jpg | A start-up card reading A Thorium Wubarrk Production | The start-up card, shown before Valheim's own logos.}}

🔹 **A small patcher comes with it.** The start-up card and a pack's splash cards need *patchers/VikingOS.Splash.dll*, which VikingOS's package now carries; it changes nothing else in the game.

---

{{rune ᛃ | THE LEDGER | WHAT THE DLL SHIPS WITH | 3d3d3d}}

**Every default and range, read from the code at each build.** The page cannot drift from the DLL.

{{gen ledger}}

---

{{rune ᚠ | THE TOOLBOX | QUICK START · KEYS · HOW-TO | 1b1b1b | 8b1e1e | e8c35a}}

**First ten minutes:** install with your mod manager → launch once → **F10** and move something → open the inventory and right-click a helmet → drop your arrows in an arrow slot → put a mead in the pouch and press **Alt+Z** → **Enter**, then `/gif hello`.

| Key | | Command | |
|---|---|---|---|
| **F10** | edit mode | `vikingos_debug` | what works, what does not, and why — paste it with a bug report |
| **P** | Hall of Arms | `vikingos_layout` | your changes; `edit` / `reset` |
| **Alt+Z / X / C** | pouch slots | `vikingos_slots_unpack` | empty the Hall of Arms into your bag |
| | | `vikingos_gifcheck` | test GIF search end to end |
| **Enter** | chat: `/gif` `/w` `/r` `/trade` | `vikingos_emotereload` | admins: new server emotes, no restart |

<details>
<summary>🛠️ <b>Add your own emojis</b></summary>

Drop PNGs or GIFs into the **`emojipacks`** folder in VikingOS's config directory — the filename is the shortcode, so `skol.png` is `:skol:` — and restart. Yours outrank the built-ins.

</details>

<details>
<summary>📡 <b>Share emotes from your server</b></summary>

Drop PNGs and GIFs into the **`emotes`** folder in VikingOS's config directory on the **server**, then run `vikingos_emotereload` or restart. Each player downloads what is missing once.

</details>

<details>
<summary>🎞️ <b>Use your own GIF key</b></summary>

Make a free account at the [KLIPY Partner Panel](https://partner.klipy.com/), create a platform under **API Keys**, and paste the key into **Configuration Manager › VikingOS › 5 - Chat › {{key GIF Search API Key}}**. `vikingos_gifcheck` says what is wrong if it does not work.

</details>

<details>
<summary>🌍 <b>Fix a word, or add your language</b></summary>

VikingOS shows its words in the language set in Valheim's own settings: English, German, French, Spanish, Brazilian Portuguese, Russian, Polish, Simplified Chinese, Korean and Japanese are built in. ⚠️ **The nine translations were made by machine**, a starting point until native speakers correct them.

1. Open `BepInEx/config/VikingOS/Translations/`. `TEMPLATE-English.json` there lists every line with its English text, and is rewritten when the English changes.
2. Make a folder inside it named with Valheim's own name for the language, such as `German`, `Portuguese_Brazilian` or `Chinese`, and put a `.json` file in it with only the lines you want to change, for example `{ "vos_ui_close": "Schließen" }`.
3. Restart the game. Your lines win over the built-in ones, and every line you leave out stays as it was.

A file that cannot be read is skipped with a warning in the log, and a key VikingOS does not know is ignored. Setting names and descriptions (in the config file and Configuration Manager), console commands and the log stay English.

</details>

<details>
<summary>🧹 <b>Remove VikingOS cleanly</b></summary>

Type `vikingos_slots_unpack` in the console (F5) — everything in the Hall of Arms moves into your bag, worn gear stays worn — then quit and remove the mod. Skip it and Valheim drops what was in the slots at your feet.

</details>

---

{{rune ᚷ | MULTIPLAYER | YOUR SCREEN · THE SERVER'S CHAT | 1f4e79}}

| Works with vanilla players and servers | Needs VikingOS on the server | Needs VikingOS on both ends |
|---|---|---|
| layout · theme · chat window · Hall of Arms · Wardrobe looks · capitals · Always Shout · emoji | server emotes · trading | item cards · shared GIFs |

> ⚠️ **Versions must match.** A server running VikingOS refuses other versions. Update the server and its players together. Single player and vanilla servers do not care.

> 🌍 **Languages.** Lines that travel between players (an item share, a GIF line, a trade's cancel reason) are sent in English and shown to each player in their own language, so two players on different languages each read them in theirs.

---

{{rune ᛗ | COMPATIBILITY | PLAYS WELL WITH OTHERS | 2e5e3a}}

| Mod | |
|---|---|
| 🛑 **KG Marketplace & Server NPCs** | **KG Chat must be off:** `EnableKGChat = false` in `BepInEx/config/Marketplace/MarketPlace.cfg` on the **server**, then restart — before its first boot if you can. Players have nothing to do. The marketplace, NPCs, quests and trading are unaffected. |
| ⛔ **HUDCompass** | **Do not run both.** Keep it? Switch the VikingOS compass off ({{key Compass}}). |
| **AzuExtendedPlayerInventory** | Choose one for your gear. With AzuEPI, Hall of Arms steps aside and dresses AzuEPI's panel; without it, your gear moves into Hall of Arms. |
| **Jewelcrafting · Backpacks · BowsBeforeHoes** | Get Hall of Arms slots; each still equips its own items. |
| **Hygge · MarsarahTweaks** | No conflicts — what they move becomes VikingOS's baseline. |
| **Fatty · TortalPortal** | Share the frame. |
| **Azumatt FastLink** | Not needed for Start. With it installed its panel stays, and Start uses its server file. |

---

{{rune ᛚ | SETTINGS | F1 IN GAME | b8860b}}

All safe to leave alone. **Configuration Manager** (`F1`) in game, or `BepInEx/config/wubarrk.VikingOS.cfg`. Every default and range is in the Ledger above. Setting names and descriptions stay English in every language: they are the keys of the config file.

<details>
<summary>🔒 <b>Server-synced</b> — set on the server, hidden on clients</summary>

| Section | Setting | |
|---|---|---|
| 1 – General | {{key Lock Configuration}} | only admins change synced settings |
| 5 – Chat | {{key Enable VikingOS Chat}} | the whole chat side (server restart) |
| 5 – Chat | {{key Share Emotes}} | hand the server's emotes to players |
| 5 – Chat | {{key Always Shout}} | every message at shout range |
| 5 – Chat | {{key Allow Shared GIFs}} | GIF sharing for everyone |
| 5 – Chat | {{key GIF Content Filter}} | High / Medium / Low |

</details>

<details>
<summary>🖥️ <b>Local to your game</b> — yours alone</summary>

| Section | Settings |
|---|---|
| **2 – Theme** | {{key Gold Theme}} · {{key Theme Inventory Panels}} · {{key Ornate Frames}} · {{key Frame Style}} |
| **3 – Theme Colours** | {{key Metal Colour}} · {{key Derive Metal Tones}} · {{key Metal Shadow}} · {{key Metal Highlight}} · {{key Panel Colour}} · {{key Panel Opacity}} · {{key Text Colour}} · {{key Muted Text Colour}} |
| **4 – Text Sizes** | {{key Text Scale}} · {{key All Text Size}} · {{key Window Title Size}} · {{key Sub-Title Size}} · {{key Small Label Size}} · {{key Button Text Size}} · {{key List Row Size}} · {{key Footer Size}} · {{key Input Field Size}} |
| **5 – Chat** | {{key Embedded Emoji Library}} · {{key Chat Transcript}} · {{key Chat Button Bar}} · {{key Chat Text Size}} · {{key Emote Size}} · {{key Zoom Emotes On Hover}} · {{key Complete Typed Emoji}} · {{key GIF Search API Key}} · {{key Show Shared GIFs}} · {{key Auto-Show Shared GIFs}} |
| **6 – HUD Widgets** | {{key Clock}} · {{key Weight Meter}} · {{key Compass}} · {{key Compass Map Pins}} · {{key Compass Players}} · {{key Compass Pin Names}} · {{key Compass Pin Range}} · {{key Compass Pin Limit}} · {{key Compass Pin Size}} · {{key Quest Tracker}} · {{key Quest Tracker Opacity}} |
| **7 – Layout** | {{key Edit Mode Key}} · {{key Element Depth}} · {{key Scale And Rotate In Place}} · {{key Re-Flow Grids On Resize}} · {{key Snap While Dragging}} · {{key Example Layouts}} · {{key Snap Distance}} · {{key Grab Whole Sections}} · {{key Keep Text Upright When Rotated}} |
| **8 – Window Positions** | set by dragging; {{key Default Arrangement Applied}} = 0 lays the default screen out again; {{key Clock And Compass Corner Applied}} remembers the one-time move of the clock and compass to the bottom right corner |
| **9 – Compatibility** | {{key Disable KG Chat}} |
| **10 – Hall of Arms** | {{key Slots}} · {{key Wishbone and Demister Slots}} · {{key Arrow Slots}} · `Quick Slot 1/2/3 Key` · {{key Show Panel}} · {{key Arrangement}} · {{key Preview Arrangement Applied}} · {{key Look}} · {{key Panel Scale}} · {{key Drag Glow}} · {{key Empty Slot Outlines}} · {{key Dress On Drop}} · {{key Hall of Arms Key}} |
| **99 – Debug** | {{key Debug Logging}} · {{key Debug Overlay}} |

</details>

---

{{rune ᛟ | CREDITS | THANK YOU | 1b1b1b | c9a227 | 1b1b1b}}

**Needs:** **BepInExPack Valheim** `5.4.2360` · **JsonDotNET** `13.0.4` · **Carries:** ServerSync by blaxxun (the version check and the server's settings), compiled in: nothing else to download

- **Static emoji — [Twemoji](https://github.com/jdecked/twemoji)**, © 2019 Twitter, Inc and other contributors, maintained by Jason Sofonia and Justine De Caires, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The v15.1.0 set, unchanged.
- **Animated emoji — [Noto Emoji Animation](https://googlefonts.github.io/noto-emoji-animation/)** by Google, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Resized to about 64 px and re-encoded as small GIFs.
- **Emoji names** follow GitHub's [gemoji](https://github.com/github/gemoji) (MIT, © 2019 GitHub, Inc.).
- **The server file** Start reads is [Azumatt FastLink](https://thunderstore.io/c/valheim/p/Azumatt/FastLink/)'s; FastLink is not included.
- **GIF search by [KLIPY](https://klipy.com)** — GIFs come from KLIPY to your game; none is part of VikingOS or saved by it.
- **The six Viking animations** (`:skol:`, `:chop:`, `:huzzah:`, `:longboat:`, `:dwarfrage:`, `:vikingdance:`) and **the Hall of Arms art** are original to VikingOS, drawn in code.

> 🔗 Also by me: **TortalPortal**, a complete overhaul of Valheim's portal network, and **Mists of Avalor**.

*Made by Wubarrk — [wubarrk.rossgilsonlabs.dev](https://wubarrk.rossgilsonlabs.dev). Bug reports and abuse welcome on [Discord](https://discord.com/invite/GTTCnGS6Ym).* **License:** MIT — keep the copyright notice; the emoji pictures are under their own licences. Full text in `LICENSE.md`.

<details>
<summary>ᛟ <b>The runes on this page</b> — every banner is sealed with one</summary>

{{runes}}

</details>
