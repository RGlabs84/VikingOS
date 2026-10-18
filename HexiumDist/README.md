<!-- README schema v2 -->
# 🛡️ VikingOS

![VIKINGOS](https://img.shields.io/badge/VIKINGOS-REBUILD_VALHEIM%27S_INTERFACE-c9a227?style=for-the-badge&labelColor=1b1b1b)
![VERSION](https://img.shields.io/badge/VERSION-0.11.0-8b1e1e?style=for-the-badge&labelColor=1b1b1b)
![CLIENT SIDE](https://img.shields.io/badge/CLIENT--SIDE-SERVER_OPTIONAL-1f4e79?style=for-the-badge&labelColor=1b1b1b)

> *"THE HEARTH IS THAT WAY," he bellowed, because the gods had decreed that any man raising his voice must also lose the shape of his words. A Viking may shout. A Viking may also be understood. It was never obvious why he could not do both.*

### Press **F10**. Everything on your screen is now yours to move.

Health, stamina, the hotbar, the minimap, the crafting list — and the hundred smaller pieces inside them, other mods' panels included. Drag, resize, scale, turn. It snaps like a real editor and comes back exactly on any monitor.

Then it keeps going: **your gear in slots of its own** round a living portrait of your Viking, **a chat that behaves like a modern one**, **trades that cannot vanish halfway**, and a **compass, clock and weight meter** across the top of the screen. All of it drawn in code — no textures, and the metal is a colour picker.

---

![NEW IN 0.11.0](https://img.shields.io/badge/NEW_IN_0.11.0-THE_HALL_OF_ARMS-8b1e1e?style=for-the-badge&labelColor=1b1b1b)

**Your gear gets its own slots.** Open the inventory and your character stands — live, wearing what you wear — in a carved stave-church doorway, every slot laid out round them like Ultima Online's paperdoll. Oak, iron, and a rune cut into every slot.

| You | It |
|---|---|
| **Right-click** a helmet, a cape, a ring | goes to its slot; whatever was there comes back to your bag |
| **Drag it out** of its slot | comes off |
| **Carry an item onto your figure** | goes where it belongs — a weapon into your hand |
| **Carry anything** | lights up the slots that take it |
| **Press P** | opens the Hall of Arms on its own |
| **Alt+Z · Alt+X · Alt+C** | uses the three pouch slots — a mead, food, a torch |

🦴 **Wishbone and Wisplight** worn beside your belt, not instead of it · 💍 **Jewelcrafting, Backpacks, BowsBeforeHoes** get Neck, Finger, Backpack and Quiver slots · 👘 **Wardrobe** — wear one item, show another, everyone sees it · 🎒 **Loadouts** — five gear sets, one click each · ↪ **Coming from AzuEPI?** Your gear moves over by itself.

---

![BEFORE YOU INSTALL](https://img.shields.io/badge/BEFORE_YOU_INSTALL-READ_THIS-b8860b?style=for-the-badge&labelColor=1b1b1b)

| | If… | Then… |
|---|---|---|
| 🛑 | you run **KG Marketplace & Server NPCs** | set `EnableKGChat = false` on the **server**. The rest of KG Marketplace is unaffected. |
| ⛔ | you run **HUDCompass** | pick one. Two compasses fight for one strip of screen. |
| 🤝 | you play on a **server** | server and players update together — it only accepts the same version. |
| 🛡️ | you ever **remove VikingOS** | type `vikingos_slots_unpack` in the console (F5) first, so your Hall of Arms empties into your bag. |
| 🪓 | you move **another mod's** panel | it may misbehave — it was not written expecting it. Right-click puts it back. |

---

![I](https://img.shields.io/badge/I-THE_SCREEN_IS_YOURS-c9a227?style=for-the-badge&labelColor=1b1b1b)

**Move, resize, scale and rotate anything — and it survives a new monitor.**

| You | It |
|---|---|
| **F10** | outlines everything you can adjust, other mods' panels included |
| **Drag** · **Ctrl + drag** | moves the whole panel · just the piece under your cursor |
| **Corner grip** | resizes the box; the contents re-flow to fit |
| **Scroll** or **+ / −** | scales it |
| **`[` / `]`** | turns it a quarter turn (**Shift**: 15°) — the text stays upright |
| **Right-click** | puts that one back |
| **Search box** | finds any element by name, even buried under three panels |
| **Save** in the preset row | keeps the whole screen as a named layout; **Default** becomes your fresh-profile screen |

<details>
<summary>📖 <b>Read the saga</b> — how it remembers, and why it plays nicely with other mods</summary>

**It does not work from a list.** VikingOS walks the interface and offers everything it finds, so the pieces *inside* panels are adjustable and panels from **other mods** show up without VikingOS knowing they exist. How deep it looks is a setting.

**A layout built at 4K comes back right at 1080p.** Valheim measures every 16:9 screen as the same 1920×1080 interface units, and VikingOS stores your changes in those units.

**It cooperates instead of overruling.** Each change is stored as a difference from where the element already was. If another mod moved your hotbar, that is the starting point — and reset returns it to what *your* mods intended, not to vanilla. Your whole layout is one small file: delete it to start fresh, or send it to a friend.

**Snapping is everywhere** — edges and centres line up with the screen, other panels and VikingOS's widgets, with a gold rule showing what matched (**Alt** suspends it). **Grids re-flow**: narrow the hotbar and it wraps onto a second row. **Stat bars widen without breaking**: a wider health bar still grows when you eat. **Scale and rotate happen about the centre**, not the corner Valheim would swing them from.

**Saved screens** are complete screens, not patches — panels, widgets, metal colour, text sizes — so two presets always give two results, and your current layout is copied aside before every load. They are ordinary files in `config/VikingOS/presets/`.

> ⚠️ Moving another mod's interface can make that mod snap back, redraw in the wrong place or stop answering clicks. That is two things arranging one object, not a bug in either. Right-click puts it back; deleting your layout file undoes everything.

</details>

---

![II](https://img.shields.io/badge/II-THE_HALL_OF_ARMS-8b1e1e?style=for-the-badge&labelColor=1b1b1b)

**Your gear, your portrait, your rune stones.**

| On the panel | |
|---|---|
| **Your figure** | live, dressed as you are; drag to turn them |
| **Down the sides** | helm · neck · chest · legs · quiver — cape · belt · finger · trinket · backpack |
| **Below** | weapon and shield · the Wishbone and Wisplight · the pouch |
| **ᛚ ᚲ ᛊ ᚹ ᛚ** | quest journal · skills · what your gear gives you · Wardrobe · Loadouts |
| **Three arrangements** | *UO Body*, *Strip*, *Grid* — every slot movable in F10 |

<details>
<summary>📖 <b>Read the saga</b> — Wardrobe, Loadouts, other mods, and moving from AzuEPI</summary>

**Worn gear leaves your bag**, so the bag is for what you carry. An item that does not belong in a slot is refused, and anything Hall of Arms cannot place stays in your bag — **nothing is ever dropped.**

**ᛊ What you wear gives** — armour, carry weight, movement, eitr, and every resistance and weakness on one page.

**ᚹ Wardrobe** — give your helm, chest, legs or cape another item's look while the real one keeps its armour. Carry the item whose look you want and press **Take the look**; **Hide** puts a helm or cape out of sight; **Clear** shows what you wear. Everyone sees the look, with or without VikingOS.

**ᛚ Loadouts** — *Raid*, *Hunt*, *Forge*, *Voyage*, *Feast*. **Keep** remembers what you wear; **Wear** puts it back on from your inventory. A loadout never makes anything; it tells you what it could not find.

**Jewelcrafting, Backpacks and BowsBeforeHoes** get their slots when installed. Each mod still equips and draws its own items — Hall of Arms gives them a home, and honours Jewelcrafting's own Ring and Necklace slot settings.

**Coming from AzuExtendedPlayerInventory?** Remove it and play: the gear you wore in its slots moves into Hall of Arms the first time, every move written to the log. Keep it instead and VikingOS steps aside, only dressing AzuEPI's panel in oak and iron.

</details>

---

![III](https://img.shields.io/badge/III-THE_CHAT-1f4e79?style=for-the-badge&labelColor=1b1b1b)

**A chat that behaves like the one you use every day.**

| | |
|---|---|
| 😀 **~1,900 emoji** | `:joy:` `:fire:` `:skull:` — every Discord name, ~150 animated, a picker and autocomplete |
| 🎞️ **GIF search** | `/gif cat dance` — it pops up big for everyone in range |
| 🏰 **Server emotes** | admins drop PNGs and GIFs in a folder; every player gets them |
| 🔠 **Your capitals kept** | `Head SE from Haldor` stays `Head SE from Haldor` |
| 📣 **Always Shout** | every message at shout range, no `/s` |
| 🤫 **Real whispers** | `/w <player>` reaches one person anywhere; `/r` replies |
| 🪟 **A real window** | drag its gold frame, resize its corner, scale it with the wheel |
| 📜 **A daily log** | everything said, in a plain text file |

<details>
<summary>📖 <b>Read the saga</b> — emoji, GIFs, server emotes and the window</summary>

**Emoji.** The built-in set is [Twemoji](https://github.com/jdecked/twemoji), with Google's [Noto](https://googlefonts.github.io/noto-emoji-animation/) for the animated ones. Type `:fi` and suggestions pop up; type a full name and press space and it completes itself. Emoji show in the text over people's heads too, wide emotes draw wide, **Emote Size** makes them as big as you like, and **hovering one shows it large**.

**GIF search** is powered by [KLIPY](https://klipy.com), its adult-content filter **on its strictest setting by default** — and on a server, the setting is the server's. It works with no setup on a shared key; if that allowance runs out, a free key of your own takes two minutes (below). Your game talks to KLIPY directly; the server relays only a short address, and nothing is saved to disk.

**Server emotes** are cached, so a rejoin costs nothing, and **oversized GIFs are shrunk by the server** instead of refused. When names collide: the server wins, then your own packs, then the built-ins.

**The capitals fix** removes vanilla's forced-case rewrite and nothing else. It happens on your machine, so it fixes messages from vanilla players too.

**The window**: log, input line and controls travel together; the history stays inside the box instead of spilling over the game; it pulls itself back on screen after a resolution change; the button row docks top, bottom or side.

</details>

---

![IV](https://img.shields.io/badge/IV-BETWEEN_VIKINGS-2e5e3a?style=for-the-badge&labelColor=1b1b1b)

**Show off a find. Trade without trusting anyone.**

| | |
|---|---|
| 🎒 **Share an item** | drop it on the **Share Item** box — the party hovers its name for the full stat card, in their own language |
| ⇄ **Trade** | the **Trade** button or `/trade` — two columns, both confirm, any change tears up both confirmations |

<details>
<summary>📖 <b>Read the saga</b> — why a trade here cannot lose your gear</summary>

A straight swap between two players has a moment where an item has left one pack and not yet reached the other — and a disconnect there is how gear gets lost. **VikingOS never does that.** The server takes both sides, and only then hands each of you the other's: your item is in exactly one place at every instant.

A partner who drops is noticed within seconds and the trade simply ends with nothing moved. A swap that went through waits for you at your next login, and a delivery that arrives twice is recognised rather than paid twice. Items arrive whole — quality, durability, crafter, and anything other mods attached.

Shared item cards are worked out on the reader's machine, so other mods' stat changes show through. The item never leaves your bag.

> ⚔️ Trading needs VikingOS on the **server**. Item cards need it on **both ends**.

</details>

---

![V](https://img.shields.io/badge/V-THE_HUD-5b2c83?style=for-the-badge&labelColor=1b1b1b)

**Everything you keep opening the map for, already on screen.**

| | |
|---|---|
| 🧭 **Compass** | a tape of the horizon with **every map pin on it** — yours, the game's, and every other mod's |
| 🕰️ **Clock** | your time, the server's, and the in-game day |
| ⚖️ **Weight meter** | `45/300` at a glance; blinks red when you are overloaded |
| 🗺️ **Minimap** | **+ / −** buttons and the wheel to zoom; drag it across the screen |

<details>
<summary>📖 <b>Read the saga</b> — the compass</summary>

The compass follows your camera, not your body, so it turns with the view; north is lit. It reads the **same pin list the minimap reads**, so a pin from a mod released tomorrow is on it too. Other players show as the map's red figure, and whatever you look towards names itself with its distance. Hide a pin type on the map and it hides here as well. Range, pin count, icon size and names are all settings.

The clock, compass and weight meter start lined up and stay lined up as you resize them; drag them anywhere while the cursor is free, and resize them by the gold grip.

</details>

---

![VI](https://img.shields.io/badge/VI-THE_LOOK-c9a227?style=for-the-badge&labelColor=1b1b1b)

**Black and gold, four carvings, and any metal you like.**

| | |
|---|---|
| ⬛ **Whole panels re-skinned** | inventory, containers, crafting, skills, trophies — never a half-themed seam |
| ✨ **Four frames** | **Gilt** · **Runic** · **Serpent** · **Ironbound** — switch live, nothing moves |
| 🎨 **The metal is a setting** | silver, bronze, black iron, verdigris — one colour value; it rebakes while you watch |
| 🔠 **Every text size** | titles, labels, buttons, rows — each on its own dial |
| 🎛️ **Features without the look** | one switch turns the painting off and keeps everything else |

**Art update:** in a world running VALtimaOnline, the panels, the minimap, VikingOS's windows and the Hall of Arms can wear that world's leather-and-brass art. **Fatty** and **TortalPortal** share VikingOS's frame — give them the same metal colour and they read as one family.

---

![THE TOOLBOX](https://img.shields.io/badge/THE_TOOLBOX-QUICK_START_%C2%B7_KEYS_%C2%B7_HOW--TO-1b1b1b?style=for-the-badge&labelColor=8b1e1e)

**First ten minutes:** install with your mod manager → launch once → **F10** and move something → open the inventory and right-click a helmet → put a mead in the pouch and press **Alt+Z** → **Enter**, then `/gif hello`.

| Key | | Command | |
|---|---|---|---|
| **F10** | edit mode | `vikingos_debug` | what works, what does not, and why — paste it with a bug report |
| **P** | Hall of Arms | `vikingos_layout` | your changes; `edit` / `reset` |
| **Alt+Z / X / C** | pouch slots | `vikingos_slots_unpack` | empty the Hall of Arms into your bag |
| **J** | quest journal (VALtimaOnline) | `vikingos_gifcheck` | test GIF search end to end |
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

Make a free account at the [KLIPY Partner Panel](https://partner.klipy.com/), create a platform under **API Keys**, and paste the key into **Configuration Manager › VikingOS › 5 - Chat › GIF Search API Key**. `vikingos_gifcheck` says what is wrong if it does not work.

</details>

<details>
<summary>🧹 <b>Remove VikingOS cleanly</b></summary>

Type `vikingos_slots_unpack` in the console (F5) — everything in the Hall of Arms moves into your bag, worn gear stays worn — then quit and remove the mod. Skip it and Valheim drops what was in the slots at your feet.

</details>

---

![MULTIPLAYER](https://img.shields.io/badge/MULTIPLAYER-YOUR_SCREEN_%C2%B7_THE_SERVER%27S_CHAT-1f4e79?style=for-the-badge&labelColor=1b1b1b)

| Works with vanilla players and servers | Needs VikingOS on the server | Needs VikingOS on both ends |
|---|---|---|
| layout · theme · chat window · Hall of Arms · Wardrobe looks · capitals · Always Shout · emoji | server emotes · trading | item cards · shared GIFs |

> ⚠️ **Versions must match.** A server running VikingOS refuses other versions. Update the server and its players together. Single player and vanilla servers do not care.

---

![COMPATIBILITY](https://img.shields.io/badge/COMPATIBILITY-PLAYS_WELL_WITH_OTHERS-2e5e3a?style=for-the-badge&labelColor=1b1b1b)

| Mod | |
|---|---|
| 🛑 **KG Marketplace & Server NPCs** | **KG Chat must be off:** `EnableKGChat = false` in `BepInEx/config/Marketplace/MarketPlace.cfg` on the **server**, then restart — before its first boot if you can. Players have nothing to do. The marketplace, NPCs, quests and trading are unaffected. |
| ⛔ **HUDCompass** | **Do not run both.** Keep it? Switch the VikingOS compass off. |
| **AzuExtendedPlayerInventory** | Choose one for your gear. With AzuEPI, Hall of Arms steps aside and dresses AzuEPI's panel; without it, your gear moves into Hall of Arms. |
| **Jewelcrafting · Backpacks · BowsBeforeHoes** | Get Hall of Arms slots; each still equips its own items. |
| **VALtimaOnline** | Its quest dialog, journal and pinned quests (**J**) drawn in VikingOS's frame. |
| **Hygge · MarsarahTweaks** | No conflicts — what they move becomes VikingOS's baseline. |
| **Fatty · TortalPortal** | Share the frame. |

---

![SETTINGS](https://img.shields.io/badge/SETTINGS-F1_IN_GAME-b8860b?style=for-the-badge&labelColor=1b1b1b)

All safe to leave alone. **Configuration Manager** (`F1`) in game, or `BepInEx/config/wubarrk.VikingOS.cfg`.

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
| **2 – Theme** | `Gold Theme` · `Theme Inventory Panels` · `Ornate Frames` · `Frame Style` · `UO Art Skin Mode` |
| **3 – Theme Colours** | `Metal Colour` · `Derive Metal Tones` · `Metal Shadow` · `Metal Highlight` · `Panel Colour` · `Panel Opacity` · `Text Colour` · `Muted Text Colour` |
| **4 – Text Sizes** | `Text Scale` · `All Text Size` · `Window Title Size` · `Sub-Title Size` · `Small Label Size` · `Button Text Size` · `List Row Size` · `Footer Size` · `Input Field Size` |
| **5 – Chat** | `Embedded Emoji Library` · `Chat Transcript` · `Chat Button Bar` · `Chat Text Size` · `Emote Size` · `Zoom Emotes On Hover` · `Complete Typed Emoji` · `GIF Search API Key` · `Show Shared GIFs` · `Auto-Show Shared GIFs` |
| **6 – HUD Widgets** | `Clock` · `Weight Meter` · `Compass` · `Compass Map Pins` · `Compass Players` · `Compass Pin Names` · `Compass Pin Range` · `Compass Pin Limit` · `Compass Pin Size` · `Quest Tracker` · `Quest Tracker Opacity` |
| **7 – Layout** | `Edit Mode Key` · `Element Depth` · `Scale And Rotate In Place` · `Re-Flow Grids On Resize` · `Snap While Dragging` · `Snap Distance` · `Grab Whole Sections` · `Keep Text Upright When Rotated` |
| **8 – Window Positions** | set by dragging; `Default Arrangement Applied` = 0 lays the default screen out again |
| **9 – Compatibility** | `Disable KG Chat` · `VALtima Quest Windows` · `Quest Journal Key` |
| **10 – Hall of Arms** | `Slots` · `Wishbone and Demister Slots` · `Quick Slot 1/2/3 Key` · `Show Panel` · `Arrangement` · `Look` · `Panel Scale` · `Drag Glow` · `Empty Slot Outlines` · `Dress On Drop` · `Hall of Arms Key` |
| **99 – Debug** | `Debug Logging` · `Debug Overlay` |

</details>

---

![CREDITS](https://img.shields.io/badge/CREDITS-THANK_YOU-1b1b1b?style=for-the-badge&labelColor=c9a227)

**Needs:** [BepInExPack Valheim](https://valheim.thunderstore.io/package/denikson/BepInExPack_Valheim/) `5.4.2351` · [JsonDotNET](https://valheim.thunderstore.io/package/ValheimModding/JsonDotNET/) `13.0.4`

- **Static emoji — [Twemoji](https://github.com/jdecked/twemoji)**, © 2019 Twitter, Inc and other contributors, maintained by Jason Sofonia and Justine De Caires, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The v15.1.0 set, unchanged.
- **Animated emoji — [Noto Emoji Animation](https://googlefonts.github.io/noto-emoji-animation/)** by Google, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Resized to about 64 px and re-encoded as small GIFs.
- **Emoji names** follow GitHub's [gemoji](https://github.com/github/gemoji) (MIT, © 2019 GitHub, Inc.).
- **GIF search by [KLIPY](https://klipy.com)** — GIFs come from KLIPY to your game; none is part of VikingOS or saved by it.
- **The six Viking animations** (`:skol:`, `:chop:`, `:huzzah:`, `:longboat:`, `:dwarfrage:`, `:vikingdance:`) and **the Hall of Arms art** are original to VikingOS, drawn in code.

> 🔗 Also by me: **TortalPortal**, a complete overhaul of Valheim's portal network, and **Mists of Avalor**, in open beta on [Hexium](https://valheim.hexium.gg/mods/Wubarrk/Mists_of_Avalor_BETA).

*Made by Wubarrk. Bug reports and abuse welcome on [Discord](https://discord.com/invite/GTTCnGS6Ym).* **License:** MIT — keep the copyright notice; the emoji pictures are under their own licences. Full text in `LICENSE.md`.
