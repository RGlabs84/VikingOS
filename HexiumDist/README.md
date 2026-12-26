<!-- README schema v3 -->
<!-- README schema v3.1 -->
<!-- README schema v4 -->
# 🛡️ VikingOS

![ᚢ VIKINGOS · REBUILD VALHEIM'S INTERFACE](https://img.shields.io/badge/VIKINGOS-REBUILD_VALHEIM%27S_INTERFACE-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM1YxTDggNVYxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)
![VERSION · 0.14.0](https://img.shields.io/badge/VERSION-0.14.0-8b1e1e?style=for-the-badge&labelColor=1b1b1b)
![CLIENT-SIDE · SERVER OPTIONAL](https://img.shields.io/badge/CLIENT--SIDE-SERVER_OPTIONAL-1f4e79?style=for-the-badge&labelColor=1b1b1b)

| ⌨️ **F10** | 😀 **1,913** | 🎒 **5** | 🧭 **Pins** |
|:-:|:-:|:-:|:-:|
| edit mode: move, scale and turn the screen | emoji names, with a picker and autocomplete | gear sets, one click each | every map pin, on the compass |

> *"THE HEARTH IS THAT WAY," he bellowed, because the gods had decreed that any man raising his voice must also lose the shape of his words. A Viking may shout. A Viking may also be understood. It was never obvious why he could not do both.*

### Press **F10**. Everything on your screen is now yours to move.

Health, stamina, the hotbar, the minimap, the crafting list — and the hundred smaller pieces inside them, other mods' panels included. Drag, resize, scale, turn. It snaps like a real editor and comes back exactly on any monitor.

Then it keeps going: **your gear in slots of its own**, beside your bag or round a living portrait of your Viking, **a chat that behaves like a modern one**, **trades that cannot vanish halfway**, and a **compass, clock and weight meter** across the top of the screen. All of it drawn in code — no textures, and the metal is a colour picker.

![The VikingOS inventory in game: gear slots and a live figure of the Viking beside the bag](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/01-hero-preview.jpg)

*The default look: your bag, your gear in slots of its own, and your Viking beside them.*

---

![ᛞ NEW IN 0.14.0 · A MENU THAT CHANGES](https://img.shields.io/badge/NEW_IN_0.14.0-A_MENU_THAT_CHANGES-8b1e1e?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAyVjEyTDkgMlYxMkwxIDIiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2JmODM4MyIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

**A server's menu pack can now move, and can look different every time the game starts.**

🎲 **Several scenes, one drawn at each start.** A menu pack can list up to 12 scenes, each with its own background, loading picture, music and 3D scene. One is drawn at random when the game starts and stays until you close it.

🎞️ **A film behind the menu.** A pack can name a looping film as its background: falling water, drifting clouds, a burning shore. It plays without sound under the menu's own music. The still picture shows first, and stays if a computer cannot play the film.

![The main menu of a PvP server's menu pack: its title over a film of a waterfall between snowy pines](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/02-menu-film.jpg)

*One of three scenes in the Blood Fury server's menu pack; the water falls behind the buttons.*

⏭️ **Straight to the menu.** Valheim plays its intro film before the menu at every start. A pack can leave it out; it stays under *Cinematics*.

🖼️ **One bundle, many scenes.** For pack makers: `sceneTextures` puts the pack's own pictures into an asset bundle's materials.

🩹 **Mods load on a fresh Valheim.** Until the game's settings have been saved once, and on Linux at every start, mods that ask for a translated word while loading were cut off with "Steamworks is not initialized", and servers refused the player as a wrong version. VikingOS now loads first and lends the game English for those seconds; your own language is settled at the start screen as always.

🔹 **Versions must match.** A server on 0.13.1 and a player on 0.14.0 cannot play together, either way round. Update the server and its players together. A menu pack made for 0.13 works as before.

---

![ᚾ BEFORE YOU INSTALL · READ THIS](https://img.shields.io/badge/BEFORE_YOU_INSTALL-READ_THIS-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTIgNUw4IDkiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2Q3YmM3OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

| | If… | Then… |
|---|---|---|
| 🛑 | you run **KG Marketplace & Server NPCs** | set `EnableKGChat = false` on the **server**. The rest of KG Marketplace is unaffected. |
| ⛔ | you run **HUDCompass** | pick one. Two compasses fight for one strip of screen. |
| 🤝 | you play on a **server** | server and players update together — it only accepts the same version. |
| 🛡️ | you ever **remove VikingOS** | type `vikingos_slots_unpack` in the console (F5) first, so your Hall of Arms empties into your bag. |
| 🪓 | you move **another mod's** panel | it may misbehave — it was not written expecting it. Right-click puts it back. |

---

![ᛖ I · THE SCREEN IS YOURS](https://img.shields.io/badge/I-THE_SCREEN_IS_YOURS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDUgNUw5IDFWMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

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

**It does not work from a list.** VikingOS walks the interface and offers everything it finds, so the pieces *inside* panels are adjustable and panels from **other mods** show up without VikingOS knowing they exist. How deep it looks is a setting (`Element Depth`).

**A layout built at 4K comes back right at 1080p.** Valheim measures every 16:9 screen as the same 1920×1080 interface units, and VikingOS stores your changes in those units.

**It cooperates instead of overruling.** Each change is stored as a difference from where the element already was. If another mod moved your hotbar, that is the starting point — and reset returns it to what *your* mods intended, not to vanilla. Your whole layout is one small file: delete it to start fresh, or send it to a friend.

**Snapping is everywhere** — edges and centres line up with the screen, other panels and VikingOS's widgets, with a gold rule showing what matched (**Alt** suspends it). **Grids re-flow**: narrow the hotbar and it wraps onto a second row. **Stat bars widen without breaking**: a wider health bar still grows when you eat. **Scale and rotate happen about the centre**, not the corner Valheim would swing them from.

**The menu is a window like any other.** Drag it by any empty part; its roll-up button (edit mode stays on) is on its bottom row.

![The VikingOS edit menu open on the right of the game screen with its preset row and element list](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/03-f10-menu.jpg)

*The F10 menu, a window like any other: drag it by any empty part.*

**Saved screens** are complete screens, not patches — panels, widgets, metal colour, text sizes — so two presets always give two results, and your current layout is copied aside before every load. They are ordinary files in `config/VikingOS/presets/`.

**Two example screens ship with VikingOS**, off until you switch on `Example Layouts`: then *Example: Modded Server* (the bars and status effects by the minimap on the right) and *Example: Split View* (the bars on the left, the status effects under the minimap) appear in the preset row. Switching it on changes nothing on screen; loading one does, like any preset. The examples place the whole HUD (pieces they do not mention go back to their default spots); your colours, text sizes, chat settings and which widgets are switched on stay as they are. They keep their proportions at other screen sizes, because the game scales the whole HUD with the screen.

> ⚠️ Moving another mod's interface can make that mod snap back, redraw in the wrong place or stop answering clicks. That is two things arranging one object, not a bug in either. Right-click puts it back; deleting your layout file undoes everything.

</details>

---

![ᛉ II · THE HALL OF ARMS](https://img.shields.io/badge/II-THE_HALL_OF_ARMS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTUgNkwxIDJNNSA2TDkgMiIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**Your gear gets its own slots.** Open the inventory and they are there beside your bag. A new profile gets Preview: oak flush against the bag, every slot a cell the size of the bag's own, a rune cut into each, and your character beside them — live, wearing what you wear. Want only the slots? Compact drops the figure. Three more arrangements stand your character in a carved stave-church doorway, every slot laid out round them like Ultima Online's paperdoll. Oak and iron every way.

| You | It |
|---|---|
| **Right-click** a helmet, a cape, a ring | goes to its slot; whatever was there comes back to your bag |
| **Drag it out** of its slot | comes off |
| **Hover an empty slot** | says its name and what goes there — *Helm: Your helmet goes here.* |
| **Carry anything** | lights up the slots that take it |
| **Put arrows or bolts in an arrow slot** | the bow shoots from there first, then from the bag; right-click a stack to make it the one in use |
| **Carry an item onto your figure** | goes where it belongs — a weapon into your hand (every arrangement but *Compact*) |
| **Press P** | opens the Hall of Arms on its own (`Hall of Arms Key`); a Close button or **Esc** shuts it, and so does opening the map |
| **Alt+Z · Alt+X · Alt+C** | uses the three pouch slots — a mead, food, a torch |

![The Hall of Arms opened on its own in a window over the game, with its slots, runes and figure](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/04-hall-window.jpg)

*Press P and the Hall of Arms opens on its own, with a Close button.*

| On the panel | |
|---|---|
| **Preview** | what VikingOS starts with: *Compact*, with your live figure in a frame beside the slots. The frame narrows to fit, and where there is no room for it at all you get *Compact* |
| **Compact** | no figure, every slot a bag-sized cell, four to a column, inside the bag's own gold frame, with the armour and weight roundels on its oak. More slots add a column, so every slot always has a cell |
| **UO Body · Strip · Grid** | your figure in the doorway — live, dressed as you are; drag to turn them — with the slots round it and weapon and shield below |
| **The slots** | helm · neck · chest · legs · quiver — cape · belt · finger · trinket · backpack — the Wishbone and Wisplight · wings · arrows · the pouch |
| **ᛚ ᚲ ᛊ ᚹ ᛚ** | quest journal · skills · what your gear gives you · Wardrobe · Loadouts |
| **Five arrangements** | *Preview*, *Compact*, *UO Body*, *Strip*, *Grid* (`Arrangement`) — every slot movable in F10 |

🏹 **Arrows and bolts** in slots of their own, with a quiver bar on the HUD · 🦴 **Wishbone and Wisplight** worn beside your belt, not instead of it · 💍 **Jewelcrafting, Backpacks, BowsBeforeHoes** get Neck, Finger, Backpack and Quiver slots · 🪽 **Wings of the Valkyrie** get a Wings slot · 👘 **Wardrobe** — wear one item, show another, everyone sees it · 🎒 **Loadouts** — 5 gear sets, one click each · ↪ **Coming from AzuEPI?** Your gear moves over by itself.

🧰 **The nearby-chests bag.** A *Nearby chests* button under your bag opens one searchable bag of every stack in the chests around you, grouped by kind, with the total of each. Click a stack to take it, drop one from your bag to put it back. The server decides which chests you may use: within its `Range` (20 m unless changed, 40 at most), by Valheim's own privacy and ward rules, and never a chest someone else has open. Off with `Nearby Chests` on the server.

![The Nearby Chests window beside the bag: a search box, stacks grouped by kind with their totals, and a Close button](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/05-nearby-chests.jpg)

*Every stack in the chests around you, in one window beside your bag.*

<details>
<summary>📖 <b>Read the saga</b> — the arrangements, arrow slots, Wardrobe, Loadouts, other mods, and moving from AzuEPI</summary>

**Worn gear leaves your bag**, so the bag is for what you carry. An item that does not belong in a slot is refused, and anything Hall of Arms cannot place stays in your bag — **nothing is ever dropped.**

**Five arrangements.** *Preview* is the one VikingOS starts with: *Compact* with your live figure beside the slots. In both, the rune stones are a small row beneath the slots, and Stats, Wardrobe and Loadouts open beside the panel. *UO Body*, *Strip* and *Grid* keep the figure in its doorway and differ in where the slots stand round it; `Panel Scale` sizes those three, while Preview and Compact are always drawn at the bag's own cell size. `Arrangement` switches between them.

**Arrow slots.** `Arrow Slots` says how many there are: 0 to 4, 2 unless you change it. The bow shoots from them first — Arrows 1, then Arrows 2, and so on — and from the bag after that. Right-click a stack to make it the one in use; it stays in its slot. Pick up more of a kind that is already there and it tops the stack up. Lower the number and the arrows in a slot that goes away move to your bag. A turret you load from your inventory takes from the slots first too.

**ᛊ What you wear gives** — armour, carry weight, movement, eitr, and every resistance and weakness on one page.

**ᚹ Wardrobe** — give your helm, chest, legs or cape another item's look while the real one keeps its armour. Carry the item whose look you want and press **Take the look**; **Hide** puts a helm or cape out of sight (the helm also has a one-click eye on its slot); **Clear** shows what you wear. Everyone sees the look, with or without VikingOS.

**ᛚ Loadouts** — *Raid*, *Hunt*, *Forge*, *Voyage*, *Feast*. **Keep** remembers what you wear; **Wear** puts it back on from your inventory. A loadout never makes anything; it tells you what it could not find.

**Jewelcrafting, Backpacks, BowsBeforeHoes and Wings of the Valkyrie** get their slots when installed. Each mod still equips and draws its own items — Hall of Arms gives them a home, and honours Jewelcrafting's own Ring and Necklace slot settings.

**Coming from AzuExtendedPlayerInventory?** Remove it and play: the gear you wore in its slots moves into Hall of Arms the first time, every move written to the log. Keep it instead and VikingOS steps aside, only dressing AzuEPI's panel in oak and iron.

</details>

---

![ᚨ III · THE CHAT](https://img.shields.io/badge/III-THE_CHAT-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgMUw4IDVNMyA1TDggOSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**A chat that behaves like the one you use every day.**

| | |
|---|---|
| 😀 **1,913 emoji** | `:joy:` `:fire:` `:skull:` — every Discord name, 160 of them animated, a picker and autocomplete |
| 🎞️ **GIF search** | `/gif cat dance` — it pops up big for everyone in range |
| 🏰 **Server emotes** | admins drop PNGs and GIFs in a folder; every player gets them |
| 🔠 **Your capitals kept** | `Head SE from Haldor` stays `Head SE from Haldor` |
| 📣 **Always Shout** | every message at shout range, no `/s` |
| 🤫 **Real whispers** | `/w <player>` reaches one person anywhere; `/r` replies |
| 🪟 **A real window** | drag its gold frame, resize its corner, scale it with the wheel |
| 📜 **A daily log** | everything said, in a plain text file |

![The chat window with its button bar and the emoji picker open above it](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/06-chat-pickers.jpg)

*The chat window with its emoji picker open: a picker and autocomplete, in one frame.*

📣 **Shout without a map pin.** A *Hide Pin* button beside *Shout* on the chat bar (`Hide My Position When Shouting`). Your shouts still reach everyone's chat, but no Shout pin lands on their map and no floating text marks where you stand, for players without VikingOS too. It hides what a shout gives away: a player who shares their position on the map is still shown by that. The server decides with `Allow Hidden Shouts` (on unless its owner turns it off); off, the button greys out and the server puts the real position back on every shout.

![The chat window's button bar: Shout, Hide Pin, Emoji, GIF and Whisper](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/07-hide-pin.jpg)

*The Hide Pin button beside Shout on the chat bar.*

🎨 **Your own chat colours.** One per channel: `Say Colour`, `Shout Colour`, `Whisper Colour`, and `Guild Colour` and `Group Colour` with **Guilds** and **Groups** installed. They show on your screen only, in the chat log and above a speaker's head. Each starts unset, which keeps today's colours.

![The chat log with Say, Shout and Whisper lines each in its own colour, and guild and group lines](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/08-chat-colours.jpg)

*Each channel in a colour of your own.*

<details>
<summary>📖 <b>Read the saga</b> — emoji, GIFs, server emotes and the window</summary>

**Emoji.** The built-in set is [Twemoji](https://github.com/jdecked/twemoji), with Google's [Noto](https://googlefonts.github.io/noto-emoji-animation/) for the animated ones. Type `:fi` and suggestions pop up; type a full name and press space and it completes itself. Emoji show in the text over people's heads too, wide emotes draw wide, `Emote Size` makes them as big as you like, and **hovering one shows it large**.

**GIF search** is powered by [KLIPY](https://klipy.com), its adult-content filter **on its strictest setting by default** (`GIF Content Filter`) — and on a server, the setting is the server's. It works with no setup on a shared key; if that allowance runs out, a free key of your own takes two minutes (below). Your game talks to KLIPY directly; the server relays only a short address, and nothing is saved to disk.

**Server emotes** are cached, so a rejoin costs nothing, and **oversized GIFs are shrunk by the server** instead of refused. When names collide: the server wins, then your own packs, then the built-ins.

**The capitals fix** removes vanilla's forced-case rewrite and nothing else. It happens on your machine, so it fixes messages from vanilla players too.

**The window**: log, input line and controls travel together; the history stays inside the box instead of spilling over the game; it pulls itself back on screen after a resolution change; the button row docks top, bottom or side.

**The pickers** (emoji, GIF and player) work like the rest of the chat: drag one by any empty part, close it with its Close button or **Esc**, and opening one closes the other two.

</details>

---

![ᚹ IV · BETWEEN VIKINGS](https://img.shields.io/badge/IV-BETWEEN_VIKINGS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNEwzIDciIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

**Show off a find. Trade without trusting anyone.**

| | |
|---|---|
| 🎒 **Share an item** | drop it on the **Share Item** box — the party hovers its name for the full stat card, in their own language |
| ⇄ **Trade** | the **Trade** button or `/trade` — two columns, both confirm, any change tears up both confirmations |

![The trade window with two empty offer columns and a Confirm button and a Cancel button](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/09-trade-window.jpg)

*The trade window: you offer on one side, your partner on the other, and both confirm.*

<details>
<summary>📖 <b>Read the saga</b> — why a trade here cannot lose your gear</summary>

A straight swap between two players has a moment where an item has left one pack and not yet reached the other — and a disconnect there is how gear gets lost. **VikingOS never does that.** The server takes both sides, and only then hands each of you the other's: your item is in exactly one place at every instant.

A partner who drops is noticed within seconds and the trade simply ends with nothing moved. A swap that went through waits for you at your next login, and a delivery that arrives twice is recognised rather than paid twice. Items arrive whole — quality, durability, crafter, and anything other mods attached.

**One button ends a trade.** The bottom-right button and **Esc** cancel it, and the button says what it will do in each phase. Nothing else can: opening another VikingOS window during a trade is refused. A trade request that arrives while the map or the pause menu is open waits until you close it.

Shared item cards are worked out on the reader's machine, so other mods' stat changes show through. The item never leaves your bag.

> ⚔️ Trading needs VikingOS on the **server**. Item cards need it on **both ends**.

</details>

---

![ᚱ V · THE HUD](https://img.shields.io/badge/V-THE_HUD-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNEwzIDdMOCAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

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

The compass follows your camera, not your body, so it turns with the view; north is lit. It reads the **same pin list the minimap reads**, so a pin from a mod released tomorrow is on it too. Other players show as the map's red figure, and whatever you look towards names itself with its distance. Hide a pin type on the map and it hides here as well. Range (`Compass Pin Range`), pin count (`Compass Pin Limit`), icon size (`Compass Pin Size`) and names (`Compass Pin Names`) are all settings.

The clock, compass and weight meter start lined up and stay lined up as you resize them; drag them anywhere while the cursor is free, and resize them by the gold grip.

The pouch and the quiver are Hall of Arms bars, and they drag straight with the mouse the same way, with the same snapping; **F10** still moves and scales them. The quiver shows only the arrow slots you have, and goes away when `Arrow Slots` is 0.

</details>

---

![ᚲ VI · THE LOOK](https://img.shields.io/badge/VI-THE_LOOK-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNOCAyTDMgN0w4IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Black and gold, four carvings, and any metal you like.**

| | |
|---|---|
| ⬛ **Whole panels re-skinned** | inventory, containers, crafting, skills, trophies — never a half-themed seam |
| ✨ **Four frames** | **Gilt** · **Runic** · **Serpent** · **Ironbound** (`Frame Style`) — switch live, nothing moves |
| 🎨 **The metal is a setting** | silver, bronze, black iron, verdigris — one colour value (`Metal Colour`); it rebakes while you watch |
| 🔠 **Every text size** | titles, labels, buttons, rows — each on its own dial |
| 🎛️ **Features without the look** | one switch (`Gold Theme`) turns the painting off and keeps everything else |
| 🪟 **Windows that agree** | the trade window, the F10 menu, the Hall of Arms on **P** and the chat with its pickers all work alike: drag by any empty part, they remember where you put them and stay on screen, the middle scrolls on a short screen (the wheel no longer zooms the camera while one is open), and a Close button or **Esc** closes one window per press |

**Fatty** and **TortalPortal** share VikingOS's frame — give them the same metal colour and they read as one family.

---

![ᚦ VII · YOUR SERVER'S MENU](https://img.shields.io/badge/VII-YOUR_SERVER%27S_MENU-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxVjEzTTMgNEw4IDdMMyAxMCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**Give your server start screens of its own.**

🚪 **Start joins your server.** If your modpack, or you, put one server in Azumatt FastLink's server file (*BepInEx/config/Azumatt.FastLink_servers.yml*), the main menu's button reads *Join* and the server's name. It takes you to your characters and joins, sending the file's password to that server only; a `character` named in the file starts at once. An *Other Worlds* button under it is Valheim's own Start Game. FastLink itself does not need to be installed: VikingOS reads the file as it is. With no file, several servers in it, or only FastLink's example servers, your menu is untouched. Off with `Start Joins Your Server`.

![The main menu with a button reading Join and the server's name, and Other Worlds under it](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/10-start-join.jpg)

*Your server on the Start button (here a test server, VOS Rig), with Other Worlds under it.*

🏰 **Menu packs: your server's own start screens.** A server can give the main menu its own title, background, music and loading pictures, and stand a 3D scene of its own behind the menu and the character select: Valheim's pieces from a list (saved in game with `vikingos_menuscene save`, or a PlanBuild blueprint) and an asset bundle for models of its own. A pack is files only; no pack code ever runs. An example ships in *plugins/MenuPack-Example*, switched off until you rename its file (its README says how). Off with `Use Menu Pack`.

![The main menu with the example menu pack: its own title, and a campsite scene behind the buttons](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/11-menu-pack.jpg)

*The example pack: the server's own title and a 3D scene behind the menu.*

🎬 **A start-up card.** "A Thorium Wubarrk Production" for two seconds before Valheim's own logos, as an example of the splash cards a pack can add. A click skips it; `Studio Card On Start` turns it off.

![A start-up card reading A Thorium Wubarrk Production](https://raw.githubusercontent.com/RGlabs84/VikingOS/v0.14.0/screenshots/12-studio-card.jpg)

*The start-up card, shown before Valheim's own logos.*

🔹 **A small patcher comes with it.** The start-up card and a pack's splash cards need *patchers/VikingOS.Splash.dll*, which VikingOS's package now carries; it changes nothing else in the game.

---

![ᛃ THE LEDGER · WHAT THE DLL SHIPS WITH](https://img.shields.io/badge/THE_LEDGER-WHAT_THE_DLL_SHIPS_WITH-3d3d3d?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNCAyTDEgNUw0IDhNNiA2TDkgOUw2IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiM5NDk0OTQiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Every default and range, read from the code at each build.** The page cannot drift from the DLL.

| Section | Setting | Default | Range |
|---|---|---|---|
| Layout | `Edit Mode Key` | **F10** |  |
| Layout | `Element Depth` | **2** | 1 to 5 |
| Layout | `Snap Distance` | **8 px** | 1 to 30 |
| Hall of Arms | `Hall of Arms Key` | **P** |  |
| Hall of Arms | `Quick Slot 1 Key` | **Alt+Z** |  |
| Hall of Arms | `Arrangement` | **Preview** |  |
| Hall of Arms | `Arrow Slots` | **2** | 0 to 4 |
| Hall of Arms | `Panel Scale` | **0.85** | 0.4 to 1.6 |
| Text Sizes | `Text Scale` | **1.05** |  |
| Text Sizes | `All Text Size` | **3** |  |
| Theme Colours | `Panel Opacity` | **0.955** | 0.15 to 1 |
| Theme | `Frame Style` | **Gilt** |  |
| Chat | `Emote Size` | **2 × a line of text** | 0.5 to 4 |
| HUD Widgets | `Compass Pin Limit` | **24** | 1 to 100 |
| HUD Widgets | `Compass Pin Range` | **0 m** | 0 to 10000 |
| Chat | `Always Shout` | **off** |  |
| Chat | `GIF Content Filter` | **High** |  |

<details>
<summary>📜 <b>The whole ledger</b> — 86 settings: 9 the server's, 77 yours (window positions, which are saved by dragging, are left out)</summary>

🔒 **The server's**

| Section | Setting | Default | Range |
|---|---|---|---|
| Chat | `Enable VikingOS Chat` | **on** |  |
| Chat | `Share Emotes` | **on** |  |
| Chat | `Always Shout` | **off** |  |
| Chat | `Allow Hidden Shouts` | **on** |  |
| Chat | `Allow Shared GIFs` | **on** |  |
| Chat | `GIF Content Filter` | **High** |  |
| Nearby Chests | `Nearby Chests` | **on** |  |
| Nearby Chests | `Range` | **20** |  |
| General | `Lock Configuration` | **on** |  |

🖥️ **Yours alone**

| Section | Setting | Default | Range |
|---|---|---|---|
| Theme | `Gold Theme` | **on** |  |
| Theme | `Theme Inventory Panels` | **on** |  |
| Theme | `Ornate Frames` | **on** |  |
| Theme | `Frame Style` | **Gilt** |  |
| Theme Colours | `Metal Colour` | **a colour (see the config)** |  |
| Theme Colours | `Derive Metal Tones` | **on** |  |
| Theme Colours | `Metal Shadow` | **a colour (see the config)** |  |
| Theme Colours | `Metal Highlight` | **a colour (see the config)** |  |
| Theme Colours | `Panel Colour` | **a colour (see the config)** |  |
| Theme Colours | `Panel Opacity` | **0.955** | 0.15 to 1 |
| Theme Colours | `Text Colour` | **a colour (see the config)** |  |
| Theme Colours | `Muted Text Colour` | **a colour (see the config)** |  |
| Text Sizes | `Text Scale` | **1.05** |  |
| Text Sizes | `All Text Size` | **3** |  |
| Text Sizes | `Window Title Size` | **0** |  |
| Text Sizes | `Sub-Title Size` | **0** |  |
| Text Sizes | `Small Label Size` | **0** |  |
| Text Sizes | `Button Text Size` | **0** |  |
| Text Sizes | `List Row Size` | **0** |  |
| Text Sizes | `Footer Size` | **0** |  |
| Text Sizes | `Input Field Size` | **0** |  |
| Chat | `Hide My Position When Shouting` | **off** |  |
| Chat | `Say Colour` | **a colour (see the config)** |  |
| Chat | `Shout Colour` | **a colour (see the config)** |  |
| Chat | `Whisper Colour` | **a colour (see the config)** |  |
| Chat | `Guild Colour` | **a colour (see the config)** |  |
| Chat | `Group Colour` | **a colour (see the config)** |  |
| Chat | `Embedded Emoji Library` | **on** |  |
| Chat | `Complete Typed Emoji` | **on** |  |
| Chat | `Chat Transcript` | **on** |  |
| Chat | `Chat Button Bar` | **Top** |  |
| Chat | `Chat Text Size` | **18 pt** | 12 to 40 |
| Chat | `Emote Size` | **2 × a line of text** | 0.5 to 4 |
| Chat | `Zoom Emotes On Hover` | **on** |  |
| Chat | `GIF Search API Key` | **empty** |  |
| Chat | `Show Shared GIFs` | **on** |  |
| Chat | `Auto-Show Shared GIFs` | **on** |  |
| Chat | `Chat Log Stays In The Box` | **on** |  |
| HUD Widgets | `Clock` | **on** |  |
| HUD Widgets | `Weight Meter` | **on** |  |
| HUD Widgets | `Compass` | **on** |  |
| HUD Widgets | `Quest Tracker` | **on** |  |
| HUD Widgets | `Quest Tracker Opacity` | **0.45** | 0 to 1 |
| HUD Widgets | `Buff Names Read Downward` | **on** |  |
| HUD Widgets | `Compass Map Pins` | **on** |  |
| HUD Widgets | `Compass Players` | **on** |  |
| HUD Widgets | `Compass Pin Names` | **on** |  |
| HUD Widgets | `Compass Pin Range` | **0 m** | 0 to 10000 |
| HUD Widgets | `Compass Pin Limit` | **24** | 1 to 100 |
| HUD Widgets | `Compass Pin Size` | **1** | 0.4 to 2 |
| Layout | `Example Layouts` | **off** |  |
| Layout | `Edit Mode Key` | **F10** |  |
| Layout | `Element Depth` | **2** | 1 to 5 |
| Layout | `Scale And Rotate In Place` | **on** |  |
| Layout | `Re-Flow Grids On Resize` | **on** |  |
| Layout | `Snap While Dragging` | **on** |  |
| Layout | `Snap Distance` | **8 px** | 1 to 30 |
| Layout | `Grab Whole Sections` | **on** |  |
| Layout | `Keep Text Upright When Rotated` | **on** |  |
| Compatibility | `Disable KG Chat` | **on** |  |
| Hall of Arms | `Slots` | **Auto** |  |
| Hall of Arms | `Wishbone and Demister Slots` | **on** |  |
| Hall of Arms | `Arrow Slots` | **2** | 0 to 4 |
| Hall of Arms | `Show Panel` | **on** |  |
| Hall of Arms | `Arrangement` | **Preview** |  |
| Hall of Arms | `Preview Arrangement Applied` | **off** |  |
| Hall of Arms | `Look` | **Auto** |  |
| Hall of Arms | `Panel Scale` | **0.85** | 0.4 to 1.6 |
| Hall of Arms | `Drag Glow` | **on** |  |
| Hall of Arms | `Empty Slot Outlines` | **on** |  |
| Hall of Arms | `Dress On Drop` | **on** |  |
| Hall of Arms | `Hall of Arms Key` | **P** |  |
| Debug | `Debug Logging` | **off** |  |
| Debug | `Debug Overlay` | **off** |  |
| Hall of Arms | `Quick Slot 1 Key` | **Alt+Z** |  |
| Hall of Arms | `Quick Slot 2 Key` | **Alt+X** |  |
| Hall of Arms | `Quick Slot 3 Key` | **Alt+C** |  |

</details>

---

![ᚠ THE TOOLBOX · QUICK START · KEYS · HOW-TO](https://img.shields.io/badge/THE_TOOLBOX-QUICK_START_%C2%B7_KEYS_%C2%B7_HOW--TO-1b1b1b?style=for-the-badge&labelColor=8b1e1e&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgNUw4IDFNMyA5TDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZThjMzVhIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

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

Make a free account at the [KLIPY Partner Panel](https://partner.klipy.com/), create a platform under **API Keys**, and paste the key into **Configuration Manager › VikingOS › 5 - Chat › `GIF Search API Key`**. `vikingos_gifcheck` says what is wrong if it does not work.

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

![ᚷ MULTIPLAYER · YOUR SCREEN · THE SERVER'S CHAT](https://img.shields.io/badge/MULTIPLAYER-YOUR_SCREEN_%C2%B7_THE_SERVER%27S_CHAT-1f4e79?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxTDkgMTNNOSAxTDEgMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzOWRiNSIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

| Works with vanilla players and servers | Needs VikingOS on the server | Needs VikingOS on both ends |
|---|---|---|
| layout · theme · chat window · Hall of Arms · Wardrobe looks · capitals · Always Shout · emoji | server emotes · trading | item cards · shared GIFs |

> ⚠️ **Versions must match.** A server running VikingOS refuses other versions. Update the server and its players together. Single player and vanilla servers do not care.

> 🌍 **Languages.** Lines that travel between players (an item share, a GIF line, a trade's cancel reason) are sent in English and shown to each player in their own language, so two players on different languages each read them in theirs.

---

![ᛗ COMPATIBILITY · PLAYS WELL WITH OTHERS](https://img.shields.io/badge/COMPATIBILITY-PLAYS_WELL_WITH_OTHERS-2e5e3a?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDkgN005IDEzVjFMMSA3IiBmaWxsPSJub25lIiBzdHJva2U9IiM4Y2E2OTIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

| Mod | |
|---|---|
| 🛑 **KG Marketplace & Server NPCs** | **KG Chat must be off:** `EnableKGChat = false` in `BepInEx/config/Marketplace/MarketPlace.cfg` on the **server**, then restart — before its first boot if you can. Players have nothing to do. The marketplace, NPCs, quests and trading are unaffected. |
| ⛔ **HUDCompass** | **Do not run both.** Keep it? Switch the VikingOS compass off (`Compass`). |
| **AzuExtendedPlayerInventory** | Choose one for your gear. With AzuEPI, Hall of Arms steps aside and dresses AzuEPI's panel; without it, your gear moves into Hall of Arms. |
| **Jewelcrafting · Backpacks · BowsBeforeHoes** | Get Hall of Arms slots; each still equips its own items. |
| **Hygge · MarsarahTweaks** | No conflicts — what they move becomes VikingOS's baseline. |
| **Fatty · TortalPortal** | Share the frame. |
| **Azumatt FastLink** | Not needed for Start. With it installed its panel stays, and Start uses its server file. |

---

![ᛚ SETTINGS · F1 IN GAME](https://img.shields.io/badge/SETTINGS-F1_IN_GAME-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZDdiYzc4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

All safe to leave alone. **Configuration Manager** (`F1`) in game, or `BepInEx/config/wubarrk.VikingOS.cfg`. Every default and range is in the Ledger above. Setting names and descriptions stay English in every language: they are the keys of the config file.

<details>
<summary>🔒 <b>Server-synced</b> — set on the server, hidden on clients</summary>

| Section | Setting | |
|---|---|---|
| 1 – General | `Lock Configuration` | only admins change synced settings |
| 5 – Chat | `Enable VikingOS Chat` | the whole chat side (server restart) |
| 5 – Chat | `Share Emotes` | hand the server's emotes to players |
| 5 – Chat | `Always Shout` | every message at shout range |
| 5 – Chat | `Allow Shared GIFs` | GIF sharing for everyone |
| 5 – Chat | `GIF Content Filter` | High / Medium / Low |

</details>

<details>
<summary>🖥️ <b>Local to your game</b> — yours alone</summary>

| Section | Settings |
|---|---|
| **2 – Theme** | `Gold Theme` · `Theme Inventory Panels` · `Ornate Frames` · `Frame Style` |
| **3 – Theme Colours** | `Metal Colour` · `Derive Metal Tones` · `Metal Shadow` · `Metal Highlight` · `Panel Colour` · `Panel Opacity` · `Text Colour` · `Muted Text Colour` |
| **4 – Text Sizes** | `Text Scale` · `All Text Size` · `Window Title Size` · `Sub-Title Size` · `Small Label Size` · `Button Text Size` · `List Row Size` · `Footer Size` · `Input Field Size` |
| **5 – Chat** | `Embedded Emoji Library` · `Chat Transcript` · `Chat Button Bar` · `Chat Text Size` · `Emote Size` · `Zoom Emotes On Hover` · `Complete Typed Emoji` · `GIF Search API Key` · `Show Shared GIFs` · `Auto-Show Shared GIFs` |
| **6 – HUD Widgets** | `Clock` · `Weight Meter` · `Compass` · `Compass Map Pins` · `Compass Players` · `Compass Pin Names` · `Compass Pin Range` · `Compass Pin Limit` · `Compass Pin Size` · `Quest Tracker` · `Quest Tracker Opacity` |
| **7 – Layout** | `Edit Mode Key` · `Element Depth` · `Scale And Rotate In Place` · `Re-Flow Grids On Resize` · `Snap While Dragging` · `Example Layouts` · `Snap Distance` · `Grab Whole Sections` · `Keep Text Upright When Rotated` |
| **8 – Window Positions** | set by dragging; `Default Arrangement Applied` = 0 lays the default screen out again; `Clock And Compass Corner Applied` remembers the one-time move of the clock and compass to the bottom right corner |
| **9 – Compatibility** | `Disable KG Chat` |
| **10 – Hall of Arms** | `Slots` · `Wishbone and Demister Slots` · `Arrow Slots` · `Quick Slot 1/2/3 Key` · `Show Panel` · `Arrangement` · `Preview Arrangement Applied` · `Look` · `Panel Scale` · `Drag Glow` · `Empty Slot Outlines` · `Dress On Drop` · `Hall of Arms Key` |
| **99 – Debug** | `Debug Logging` · `Debug Overlay` |

</details>

---

![ᛟ CREDITS · THANK YOU](https://img.shields.io/badge/CREDITS-THANK_YOU-1b1b1b?style=for-the-badge&labelColor=c9a227&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM0w4IDZMNSAyTDIgNkw4IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiMxYjFiMWIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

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

| Rune | Means | Seals |
|---|---|---|
| ![ᚢ Uruz](https://img.shields.io/badge/-URUZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM1YxTDggNVYxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | the aurochs, raw strength | the name: strength, a whole interface rebuilt |
| ![ᛞ Dagaz](https://img.shields.io/badge/-DAGAZ-8b1e1e?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAyVjEyTDkgMlYxMkwxIDIiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2JmODM4MyIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | dawn, a new day | what is new |
| ![ᚾ Nauthiz](https://img.shields.io/badge/-NAUTHIZ-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTIgNUw4IDkiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2Q3YmM3OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | need, what must be | what you need to know first |
| ![ᛖ Ehwaz](https://img.shields.io/badge/-EHWAZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDUgNUw5IDFWMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | the horse, movement | moving and scaling the screen |
| ![ᛉ Algiz](https://img.shields.io/badge/-ALGIZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTUgNkwxIDJNNSA2TDkgMiIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | the elk, protection | the Hall of Arms, your gear |
| ![ᚨ Ansuz](https://img.shields.io/badge/-ANSUZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgMUw4IDVNMyA1TDggOSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | Odin's word, a message | the chat |
| ![ᚹ Wunjo](https://img.shields.io/badge/-WUNJO-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNEwzIDciIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | joy, fellowship | sharing and trading |
| ![ᚱ Raidho](https://img.shields.io/badge/-RAIDHO-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNEwzIDdMOCAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | the ride, the road | the HUD: compass, clock, weight, pouch and quiver |
| ![ᚲ Kenaz](https://img.shields.io/badge/-KENAZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNOCAyTDMgN0w4IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the torch, light in the dark | the look: frames and metals |
| ![ᚦ Thurisaz](https://img.shields.io/badge/-THURISAZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxVjEzTTMgNEw4IDdMMyAxMCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | Thor's thorn, thunder |  |
| ![ᛃ Jera](https://img.shields.io/badge/-JERA-3d3d3d?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNCAyTDEgNUw0IDhNNiA2TDkgOUw2IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiM5NDk0OTQiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the harvest, the year's reckoning | the ledger of defaults |
| ![ᚠ Fehu](https://img.shields.io/badge/-FEHU-1b1b1b?style=for-the-badge&labelColor=8b1e1e&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgNUw4IDFNMyA5TDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZThjMzVhIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | cattle, wealth earned | the toolbox |
| ![ᚷ Gebo](https://img.shields.io/badge/-GEBO-1f4e79?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxTDkgMTNNOSAxTDEgMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzOWRiNSIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | the gift, give and take | multiplayer |
| ![ᛗ Mannaz](https://img.shields.io/badge/-MANNAZ-2e5e3a?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDkgN005IDEzVjFMMSA3IiBmaWxsPSJub25lIiBzdHJva2U9IiM4Y2E2OTIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | humankind, the folk | other mods |
| ![ᛚ Laguz](https://img.shields.io/badge/-LAGUZ-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZDdiYzc4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | water, the flow | the settings |
| ![ᛟ Othala](https://img.shields.io/badge/-OTHALA-1b1b1b?style=for-the-badge&labelColor=c9a227&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM0w4IDZMNSAyTDIgNkw4IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiMxYjFiMWIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the homestead, heritage | the credits |

</details>
