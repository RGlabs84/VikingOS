# Changelog

## [0.14.1] - A living menu (2027-01-01)

### ✨ Added
- **Menu packs: a living scene, drawn by the game itself.** A pack's `scene.json` can now hold land of its own in Valheim's terrain shader, any of the game's own trees, rocks and plants by name, circling birds, and the light, haze and wind they stand in. The whole scene is live: trees sway, birds fly, and the camera can drift slowly.
- **Menu packs: a Viking in the scene.** The game's own Viking stands in the scene in the gear the pack names, and can rest a hand on a weapon set in the ground. He breathes and looks around.
- **Menu packs: your own Viking.** With `"own": true` the scene shows the pack's Viking the first time. Once you have played on a server with that pack, yours stands there instead, in the helmet, armour, cape and shield you last wore. Only his look is kept, in a small file on your own computer: no skills, no items, nothing is sent anywhere.
- On the character screen your chosen character takes the Viking's place.

### ⚠️ Versions
- A 0.14.0 client cannot join a 0.14.1 server. Update the server and its players together.
- Menu packs made for 0.13 and 0.14.0 work as before.

## [0.14.0] - A menu that changes (2026-12-26)

### ✨ Added
- **Menu packs: several scenes, one drawn at each start.** A server's menu pack can list up to 12 scenes, each with its own background, loading screen, music and 3D scene. One is drawn at random each time the game starts.
- **Menu packs: a film as the background.** `backgroundVideo` plays a looping `.webm` behind the main menu, without sound. The still picture shows first, and stays if a computer cannot play the film.
- **Menu packs: straight to the menu.** `skipIntro` leaves out Valheim's intro film, which otherwise plays before the menu at every start. It is still under Cinematics.
- **Menu packs: your own pictures in a scene bundle.** `sceneTextures` puts the pack's pictures into a bundle's materials, so one bundle can serve several scenes.

### 🐛 Fixed
- **Mods no longer stop loading when Valheim has no language stored yet.** Until the game's settings have been saved once, a mod that asked for a translated word while it loaded was cut off ("Steamworks is not initialized"), and a server that needs that mod refused the player as a wrong version. It hits a brand-new Valheim, and on Linux every start. VikingOS now loads first and lends the game English for those seconds; your own language is settled at the start screen as always.

### ⚠️ Versions
- A 0.13.1 client cannot join a 0.14.0 server. Update the server and its players together.
- A menu pack made for 0.13 works as before.

## [0.13.1] - Your server on the Start button (2026-12-14)

### ✨ Added
- **Start joins your server.** If Azumatt FastLink's server file (*BepInEx/config/Azumatt.FastLink_servers.yml*) holds one server, the main menu's Start button reads **Join** and the server's name, and joins it. The file's password is sent only to that server, and a `character` named in the file starts at once. VikingOS does this itself, so FastLink does not have to be installed, and the file is read as it is. A new **Other Worlds** button under it does what Valheim's Start Game does.
- With no file, more than one server in it, or only FastLink's example servers, the main menu is Valheim's own. **Start Joins Your Server** in the config turns it off.
- FastLink's join queue (`joindelay`) and its mod warnings are not part of this.

### 🐛 Fixed
- **FastLink's start-screen error no longer breaks the menu.** FastLink 1.5.3 crashes on a blank `password:` line, which left Valheim's start screen half set up: an error on every frame, a very slow menu, and no menu pack or scene. VikingOS now stops that one error, and the rest of the start screen loads.

### ⚠️ Versions
- A 0.13.0 client cannot join a 0.13.1 server. Update the server and its players together.

## [0.13.0] - 2026-12-14

### ✨ Added
- **Shout without a map pin.** A new *Hide Pin* button beside *Shout* on the chat bar (or **Hide My Position When Shouting** in the config). While it is on, your shouts still reach everyone's chat, but no Shout pin appears on their map and no floating text marks where you stand. That holds for players without VikingOS too, because the hiding happens in the shout you send. It hides what a shout gives away. If you share your position on the map, that still shows you.
- **The server decides whether shouts may be hidden:** **Allow Hidden Shouts** (server-owned, on by default). Turn it off and the button greys out for everyone, and the server puts the real position back on every shout that passes through it. That includes shouts from a player whose game ignores the setting.
- **Your own chat colours, one per channel:** **Say Colour**, **Shout Colour**, **Whisper Colour**, **Guild Colour** and **Group Colour** in the config. They are shown on your screen only, in the chat log and in the floating text above a speaker. Guild and Group work with **Guilds** and **Groups** installed, and recolour those mods' lines. Each starts unset (fully transparent), which keeps today's colours, so nothing changes until you pick one. *Whisper Colour* also covers VikingOS's private `/w` messages.
- **The nearby-chests bag.** A *Nearby chests* button under your bag opens one searchable bag of every stack in the chests near you, grouped by type (materials, food, weapons, armour and so on), with the total of each across chests. Click to take a stack from the nearest chest holding it (right-click takes one); drop a stack from your bag on the window to put it back in the nearest chest that already holds it, or has room. The server decides which chests you may use: within its range (20 m by default, at most 40), the 48 nearest, Valheim's own privacy and ward rules, and never a chest someone else has open. Chests only, not carts or ship holds. The server can switch it off (**Nearby Chests**); the button is then greyed.
- **Menu packs: a modded server's own start screens.** A server owner can give Valheim's main menu its own title, background picture and music, hide some of Valheim's buttons (never Start Game, Settings or Quit), put its own picture on the loading screens, and add its own cards to the start-up splash. A pack is a folder of pictures, music and one small file: no pack code ever runs. See *API.md*, section 5, and the example in *plugins/MenuPack-Example* (with a campsite yard as its scene). Off with **Use Menu Pack** in the config.
- **A server's own 3D scene behind the menu.** A menu pack can stand its own scene behind the main menu and the character select: Valheim's build pieces from a list (made in the game with the console command `vikingos_menuscene save`, or a PlanBuild blueprint), and a Unity asset bundle for trees, creatures and models of its own. Valheim's ground, sea and sky stay. A bundle carries data only: any script in it is removed. At most 10,000 pieces by default (**Menu Scene Piece Cap**).
- **A start-up card.** VikingOS shows "A Thorium Wubarrk Production" for two seconds before Valheim's own logos, as an example of a splash card; a click skips it, and **Studio Card On Start** turns it off. This needs a small patcher that VikingOS's package now carries (*patchers/VikingOS.Splash.dll*); it changes nothing else in the game.

### 🐛 Fixed
- **Server messages no longer pin the middle of the world.** A line a server broadcast through `outbox.txt` used to drop a Shout pin at the world centre on every map. It now carries no position.
- **Server messages reach the chat again.** Lines a server broadcast through `outbox.txt` were dropped by every player's game since an update of Valheim's; they now show in the chat under the name given.
- **The server checks who sent each VikingOS message.** Trades, whispers, shares and chat lines are refused when they do not come from the player they name. This closes a way to interfere with another player's trade.
- **Opening and closing the inventory is smooth again.** The gear panel beside the bag was rebuilt twice on every opening, the figure in it was drawn again on every frame, and VikingOS made a little garbage on every frame of play for the game to clear away; all three are gone or much smaller. The first opening after entering a world now takes about half as long as before; it still costs a moment, and the clock, compass and weight widgets still make some garbage while they are shown.
- **A window's tooltip no longer shows in the next window.** With the pointer left still, a tip from a window you had just closed could be drawn by the next VikingOS window or chat panel; each now draws only its own.

### 🔧 Changed
- **The clock, weight and compass text shadows are drawn once and kept**, instead of every line being drawn twice every frame: the same look, about a third less garbage made each frame.
- With VikingOS's debug logging on, any frame where VikingOS's own work takes more than 8 ms is now written to the log, with what took the time. This is to find the hitch when the inventory opens and closes; on its own it fixes nothing.

### ⚠️ Versions
- A 0.12.0 client cannot join a 0.13.0 server. Update the server and its players together.

## [0.12.0] - 2026-12-11

### ✨ Added
- **Preview, a fifth arrangement for the Hall of Arms, and the new default.** The Compact panel on your bag's edge, with your live figure in a plain frame beside the slots. Drag the figure to turn it; drop gear on it to wear it. The frame is as wide as the space before the crafting panel allows, and where there is none the panel is Compact.
- **A Wings slot** when **Wings of the Valkyrie** is installed. Wings used to share the Cape cell, and stayed in the bag when a cape was already there. Whether a cape or a trinket can be worn with them is still decided by that mod's own `WingsSlot` setting on the server.
- **Hide your helmet with one click:** an eye on the Helm slot. Only the look changes: the helmet stays on and keeps its armour, and every player sees it the same way. Showing it again brings back the Wardrobe look you had chosen. The Wardrobe's own **Hide** button still works.
- **A Guild and Group chat lock.** With **Guilds** or **Groups** installed, one small **Lock** button ends the chat bar: click it and what you type goes to your guild, again for your group, again for normal chat. It is those mods' own `/g` and `/p` lock (the button only flips and reads it), a channel you are not in is skipped, and the lock lets go by itself if you leave. Without those mods there is no button and the bar is exactly as before.

### 🔧 Changed
- **Every profile moves to Preview once,** the first time this version starts, also one that had chosen another arrangement. Change **Arrangement** back and it stays (`Preview Arrangement Applied` in the config remembers that it was done).
- **The clock and the compass move to the bottom right corner, side by side,** once on every profile, and are placed there on a new one. They used to stand top-centre and lay over the slot panel. Move them where you like and they stay (`Clock And Compass Corner Applied` remembers that it was done). The weight meter and everything else is not moved.
- **A new package icon:** a horned Viking in his longhouse office with three monitors and a raven, drawn for Viking OS as an operating system. Store listing only.
- **The website link is the Wubarrk site,** https://wubarrk.rossgilsonlabs.dev, in the store listing and at the foot of the page.
- **The HALL OF ARMS title and its line of runes are gone** from *UO Body*, *Strip* and *Grid*. The runes on the slots and the rune stones stay.

### ⚠️ Versions
- A 0.11.4 client cannot join a 0.12.0 server. Update the server and its players together.

## [0.11.4] - 2026-12-07

### ✨ Added
- **Compact, a fourth arrangement for the Hall of Arms, and the default for a new profile.** No figure, no doorway: every slot is a cell the size of your bag's own, four to a column, on an oak panel that sits flush against the bag inside the bag's own gold frame, with the armour and weight roundels on it. More slots add a column, so every slot always has its cell. The rune stones sit in a small row beneath, and Stats, Wardrobe and Loadouts open beside it. A profile that already has an **Arrangement** keeps it: set it to *Compact* to switch. *UO Body*, *Strip* and *Grid* are unchanged.
- **Arrow slots.** **Arrow Slots** (0 to 4, 2 unless you change it) gives your arrows and bolts slots of their own. Your bow shoots from them first (Arrows 1, then Arrows 2, and so on), then from the bag. Right-click a stack to make it the one in use and it stays in its slot; picking up more of a kind that is already there tops the stack up. Lower the number and the arrows in a slot that goes away move to your bag. A turret loaded from your inventory also takes from the slots first.
- **A quiver bar on the HUD,** beside the pouch: one cell per arrow slot, with a gold rim on the stack in use.
- **The pouch and the quiver can be dragged straight with the mouse** whenever the cursor is free, the way the clock and the compass can, with the same snapping. **F10** still moves and scales them.
- **Hover text on every empty slot:** its name and what goes there ("Helm: Your helmet goes here."). The runes stay.
- **VikingOS now speaks ten languages.** English, German, French, Spanish, Brazilian Portuguese, Russian, Polish, Simplified Chinese, Korean and Japanese. Every word VikingOS itself shows (windows, buttons, tooltips, messages, the Hall of Arms, the HUD words) follows the language chosen in the game's own settings. **The nine translations were made by machine** and are labelled as such until a native speaker corrects them; corrections are welcome.
- **Fix a word, or add your language, with no new download.** Put a JSON file in `BepInEx/config/VikingOS/Translations/<Language>/` (the folder name is Valheim's own name for the language, for example `German`, `Portuguese_Brazilian`, `Chinese`) with only the keys you want to change. `TEMPLATE-English.json` in `BepInEx/config/VikingOS/Translations/` lists every key with its English text and is rewritten when the English changes. A broken file is skipped with a warning in the log, and unknown keys are ignored.
- Setting names and descriptions (the config file and Configuration Manager), console commands and the log stay English: they are file keys.
- **Lines that travel between players** (an item share, a GIF line, a trade's cancel reason) are sent in English and shown to each player in their own language, so a player on another language reads them correctly. A player still on 0.11.3 sees them in English, as before; a 0.11.3 client cannot join a 0.11.4 server at all, so this only matters for chat text relayed outside the game.

### 🐛 Fixed
- **The Hall of Arms no longer stays lit over Skills, Trophies, Achievements or the Compendium.** The panel was drawn on top of every dialog that opens over the inventory, as if the inventory were stuck open.
- **The inventory's frames no longer stay drawn over the Achievements page.**
- **The chat box now grows to its button bar on first use.** Where nothing shows the chat at login (the arrival shout switched off, as AzuMiscPatches does by default), the box stayed its vanilla width under a wider bar and frame for the whole session. It also grows back after its size is reset in **F10**. A box you made narrower on purpose is left alone.
- **The Share Item box no longer sits on top of the Hall of Arms.** It docks beyond the panel, or under the bag.
- **A slot another mod registers through VikingOS's slot API without naming a cell no longer takes the first quick slot's cell** (nor the helm's).
- **An element moved in F10 no longer jumps by its own offset when its panel is rebuilt in place.** Fixed in the code by reading it; this one has not been seen in game.
- **Elements under the second and later "Messages" and "Menus" roots can be moved and keep their place:** closed captions, the tutorial, the join code, popups and the connection panel. Fixed in the code by reading it; this one has not been seen in game.

### 🔧 Changed
- **Every VikingOS window now behaves the same way** (the studio's window standard). This covers the trade window, the quest dialog and journal, the F10 layout menu, the Hall of Arms on its own (**P**) and the chat's emoji, GIF and player pickers.
  - Drag a window by any empty part, not only its title.
  - It remembers where you put it and is always pulled back onto the screen.
  - It is never taller than the screen: the middle scrolls, with the mouse wheel too, and the wheel no longer zooms the camera while a window is open.
  - It has a Close button. **Esc** closes it (one press closes one window and does not also open the pause menu), and a line at the bottom says so.
  - Controls have tooltips at the cursor.
  - **Trade window:** the bottom-right button and **Esc** cancel the trade (the button says what it does in each phase), and nothing else can cancel it: opening another VikingOS window during a trade is refused. A trade request that arrives while the map or the pause menu is open waits until you close it.
  - **F10 layout menu:** **Esc** now leaves edit mode (it used to open the pause menu with edit mode still on), and the menu's roll-up button moved to its bottom row.
  - **Hall of Arms on P:** it shows a Close button and closes when the map opens.
  - **Chat pickers:** opening one closes the other two.
- **Panel Scale** applies to the three figure arrangements (*UO Body*, *Strip*, *Grid*). Compact is always drawn at the bag's own cell size.
- `vikingos_slotstest` gained the modes `arrows` and `nopref`.
- The package now carries `VikingOS.pdb` beside the DLL, so an error in the log names the file and the line it came from.

> ⚠️ **Versions must match.** A server on `0.11.3` will not accept a client on `0.11.4`. Update the server and its players together.

## [0.11.3] - 2026-11-18

### 🐛 Fixed
- **Moved elements no longer jump the first time you open your inventory.** Opening the inventory builds the Hall of Arms, which makes the layout engine look for elements again; the elements it already knew were then measured where VikingOS had moved them, and their offset was added a second time. Every element moved with **F10** jumped by its own offset (the health panel moved 100 right went 200 right, a Runic spell bar moved 300 left went 600 left). They now keep their place: within a session an element is measured once, and only an element the game rebuilt is measured again.

> ⚠️ **Versions must match.** A server on `0.11.1` or `0.11.2` will not accept a client on `0.11.3`. Update the server and its players together.

## [0.11.2] - 2026-11-12

### 🔧 Changed
- Store page only: one README for every store, with no store-specific links; the website link now goes to https://ravenirongames.com/.
- No change to the mod: `VikingOS.dll` is the same file as in 0.11.1, so 0.11.1 and 0.11.2 play together.

## [0.11.1] - 2026-11-01

### 🔧 Changed
- Rebuilt and checked against Valheim 1.0.21 (network version 41). Nothing VikingOS hooks changed in a way that needs a code fix.
- Website link moved to https://www.rossgilsonlabs.dev.
- Now depends on BepInExPack Valheim 5.4.2360.

> ⚠️ **Versions must match.** A server on `0.11.0` will not accept a client on `0.11.1`. Update the server and its players together.

## [0.11.0]

### ✨ Added
- **Hall of Arms: your gear gets its own slots.** Three rows after your bag hold what you wear — helm, chest, legs, cape, utility, trinket, the Wishbone and the Wisplight — and a pouch of three quick slots on **Alt+Z**, **Alt+X** and **Alt+C**. Worn gear leaves your bag: right-click a helmet and it goes to its slot, drag it out and it comes off. The panel beside your inventory shows your character standing in a carved stave-church doorway with every slot laid out round them, the way Ultima Online's paperdoll did it, in oak, iron and runes. **P** opens it on its own, away from the inventory.
- **Drop it on yourself.** Carry an item onto your figure and it goes to its slot; a weapon goes into your hand. While you carry something, the slots that take it glow and the rest dim; an empty slot shows a faint outline of what goes there.
- **The Wishbone and the Wisplight, worn together** with whatever is in your Utility slot, a Megingjord included.
- **Jewelcrafting, Backpacks and BowsBeforeHoes get their slots:** Neck and Finger, Backpack, Quiver. Each mod still equips its own items and draws them itself; Hall of Arms gives them a home. Jewelcrafting's own Ring Slot and Necklace Slot settings are honoured.
- **Rune stones on the panel:** ᛚ your quest journal, ᚲ skills, ᛊ everything your gear gives you (armour, carry weight, movement, eitr, every resistance and weakness), ᚹ **Wardrobe** — wear one item, show another, or hide your helm or cape; everyone sees the look — and ᛚ **Loadouts**, five sets of gear you can keep and put back on in one click.
- **Every slot can be moved in F10,** like any other part of the screen, and each of the three arrangements (UO Body, Strip, Grid) keeps its own moves. The pouch on the HUD moves too.
- **Coming from AzuExtendedPlayerInventory:** the first time Hall of Arms sees your character, the gear you wore there moves into its slots. Nothing is dropped, nothing is lost, and every move is in the log. With AzuEPI still installed, VikingOS stays out of its way and only dresses its panel in the Norse look.
- **Art update:** the Hall of Arms panel wears the leather frame in a world running VALtimaOnline.
- `vikingos_slotstest` checks the slots (on throwaway inventories, never yours); `vikingos_slots_unpack` empties them into your bag before you remove VikingOS.

> ⚠️ **Versions must match.** A server on `0.10.0` will not accept a client on `0.11.0`. Update the server and its players together.

## [0.10.0-rc.4] - Release candidate

### 🩹 Fixes
- **The paperdoll holds still, is static, and stays in the Left Panel.** With the UO art on, the character paperdoll frame now uses a static, deterministic layout anchored within the extended Left Panel (`AzuEPI_PlayerBkg`), safely to the left of `m_crafting`. It never covers or overlaps the crafting panel, resizes, swings, or gets bullied by AzuEPI when recipe buttons load or tabs switch.
- **Dedicated space for Quiver and Backpack.** Extra equipment slots (Backpack, Quiver, rings, etc.) now sit neatly in a dedicated column immediately to the right of the paperdoll frame (between the frame and the crafting panel) rather than overlapping the armor wells, while bottom quickslots (`Finger`, `Alt + Z`, `Alt + X`, `Alt + C`) remain untouched in their bottom row.

## [0.10.0-rc.3] - Release candidate

### ✨ Added
- **Minimap zoom buttons and wheel scroll:** Added `+` and `-` zoom buttons on the small minimap ring, as well as mouse-wheel zoom support when hovering over the small minimap.
- **Minimap direct dragging:** The small minimap can now be dragged directly across the screen whenever the cursor is free (e.g. inventory or chat open) without needing to open the F10 layout editor.
- **Moongates on map and minimap:** Discovered moongates now appear as portal pins on both the full map (M) and the small minimap.

## [0.10.0-rc.2] - Release candidate

### 🩹 Fixes
- **The paperdoll holds still.** With the UO art on, the character paperdoll had a two-size cycle on the crafting tab — about every half-second it would jump between a small box low down and a larger one in the middle, swinging between them. It settles to a single size now and stays there.

### 🔧 Changed
- **Art update:** VikingOS's own windows (chat, item sharing, trade, the emoji and GIF panels, the quest windows) wear the same frame as the inventory panels when the UO art is on. Only active in a world running VALtimaOnline; everywhere else they keep the gold frame.

## [0.10.0-rc.1] - Release candidate

### ✨ Added
- **Every Discord emoji name works.** 42 of the standard shortcodes were in the library with their pictures embedded but could not be typed: `:+1:` (the plus), the one-letter ones — `:x:`, `:o:`, `:a:`, `:b:`, `:m:`, `:v:` — and thirty-odd long ones such as `:hand_with_index_finger_and_thumb_crossed:` and `:family_woman_woman_girl_girl:`, which ran past the 24-character limit on a name. A name can now be up to 48 characters and may contain `+`. A single letter counts only once you close it yourself, so `:x` and `:o` typed as faces stay faces, and ordinary text such as `12:30:45` is left exactly as typed.
- **VALtimaOnline quest windows:** its quest dialog and journal drawn in VikingOS's frame, with a see-through, draggable panel for the quests you tick to pin (**J** opens the journal). Only active in a world running VALtimaOnline; `VALtima Quest Windows`, under Compatibility, switches it off.

### 🔧 Changed
- **GIF search works with no setup.** This build carries a shared KLIPY key, so `/gif` and the **GIF** button search straight away. The key has one hourly allowance for everybody who uses it (KLIPY's testing tier is 100 requests an hour); if the panel says it is used up, or you want searches that are only yours, put your own free key in **GIF Search API Key** (README: *Turn On GIF Search*). Seeing a GIF never needed a key.

## [0.10.0] - Public beta

### ✨ Added
- **GIF search, like Discord's.** Type `/gif cat dance` (or press the new **GIF** button) and a panel of results opens above the chat; click one — or press Enter to send the first — and it goes to everyone in range as a link in the chat log, **and pops up big and animated above the chat window for a few seconds**, so it is seen without hovering anything. Results come from KLIPY (the free service that replaced Google's Tenor) through its adult-content filter, **on its strictest setting by default**. Your game talks to KLIPY directly; the server only relays a short address, and nothing is written to disk. Searching and sending needs a free KLIPY API key (the panel explains how); seeing a GIF does not. **GIF Search API Key**, **Show Shared GIFs** and **Auto-Show Shared GIFs**, under Chat, are yours; servers get **Allow Shared GIFs** and **GIF Content Filter**. `vikingos_gifcheck` tests the whole path.
- **Hover an emote to see it big.** Point at any emote or GIF in the chat log and a large copy pops up beside the cursor, animated at the GIF's own speed and frame count. It is decoded fresh from the emote's own file rather than stretched from the small shared cell the chat draws it from — that cell is why **Emote Size** stops at 4 and softens before then — so it shows the detail the original actually has. Move off and it goes. **Zoom Emotes On Hover**, under Chat, turns it off.
- **Art update:** the inventory panels, containers, the paperdoll and the small minimap can draw from art supplied by the VALtimaOnline mod, including a radar picture inside a full-ring minimap frame. `UO Art Skin Mode`, under Theme, Auto by default — only active in a world running VALtimaOnline.

## [0.9.10] - Public beta

### 🔧 Changed
- **Rebuilt for Valheim 1.0.16.** Rebuilt against the 1.0.16 game assemblies (client build 25527674 / server build 25527701, network version 40) with no source change: every Harmony target and every game member VikingOS reaches into was checked against the 1.0.16 decompile and nothing moved. Verified by a static reference check against both the client and dedicated-server assemblies and by loading on a real 1.0.16 Linux dedicated server. **Behaviour is unchanged.**

## [0.9.9] - Public beta

### 🔧 Changed
- **Built for Valheim 1.0.7.** Rebuilt against the 1.0.7 game assemblies (client build 25185596 / server build 25185644, network version 39) and BepInExPack Valheim **5.4.2350**, which the package now lists as its dependency in place of 5.4.2333. Every Harmony target and every game member VikingOS reaches into was checked against the 1.0.7 decompile: all 44 targets still resolve, unambiguously, and nothing VikingOS uses moved. The one shape change the rebuild absorbed without a source edit: the console-command constructor gained a `hideBehindDevCommands` flag in the middle of its optional-parameter list, and because VikingOS passes its flags by name the seven `vikingos_*` commands bind to the new shape as they are. **Behaviour is unchanged.** Verified by loading on a real 1.0.7 Linux dedicated server: every patch group reports healthy and the three case-preservation transpilers still find exactly the two case-forcing calls they remove, so mixed-case chat keeps working.

## [0.9.8] - Public beta

### ✨ Added
- **Type an emoji's name and it just works.** Typing `:smile` showed the smile in the suggestion strip, but unless you clicked it the message went out as the letters — the renderer only draws a shortcode with *both* colons, and nobody remembers the second one. Now a name typed in full closes itself: the moment you press space after it, and again when the line is sent, so `:smile` and `:wink` become the pictures without a click. Only exact names are completed — a half-typed name is left for the strip to offer, rather than guessed at. **Complete Typed Emoji**, under Chat, turns it off if you would rather `3:100` stayed text.

### 🔧 Changed
- **The clock and the weight meter lost their boxes too.** 0.9.7 took the panel off the compass; this finishes the job, so the three VikingOS widgets read as one set — text with a drop shadow lying straight on the screen, the weight bar's recessed well the only chrome left, and nothing framed around any of them. Dragging, resizing, snapping and the corner grip all work exactly as before, and the faint outline still appears whenever the cursor is free to grab a widget. The weight readout keeps its red overload blink, now over a shadow rather than a panel.

## [0.9.7] - Public beta

### 🩹 Fixes
- **Chat history stays inside the chat box.** Valheim lets the chat log overflow its own window — the box only ever shows the newest few lines and the other twenty draw straight up over the game above it, which at a raised Chat Text Size or Emote Size becomes a wall of text covering half the screen and running over VikingOS's own button bar and gold frame. The log is now clipped to the box: what doesn't fit isn't drawn, the game's own chat scrolling still pages older lines back into view, and making the box taller shows more at once. **Chat Log Stays In The Box**, under Chat, turns the vanilla overflow back on.
- **The chat window puts itself back on screen.** A chat box left hanging past a screen edge — after a resolution change, or a drag that ended low — is a chat box whose input line you cannot read, so it is no longer allowed to stay there: the whole ensemble pulls itself fully back on screen when it first appears, whenever you start typing, and whenever the resolution changes. The corrected position is saved like any other layout change.

### 🔧 Changed
- **The compass lost its box.** The tape already sits in a recessed well of its own, and the panel drawn around *that* was a frame around a frame — chunkier than it needed to be. Now the tape is all there is: the bearing readout and the pin caption carry a drop shadow instead of a background, and the widget still snaps, drags and resizes exactly as before (a faint outline shows its bounds whenever the cursor is free to grab it).

## [0.9.6] - Public beta

### 🩹 Fixes
- **You can see what you're typing again.** The chat input line is a fixed-height box sized for the game's own 18-point text, and it clips whatever doesn't fit — so raising Chat Text Size far enough made everything you typed invisible while you typed it. The input now grows with the text size, and the chat log is held above it so oversized emote lines can't bury the line being written either.
- **The chat buttons stopped cutting their labels off.** The bar guessed at how wide a "legible button" is instead of measuring its own labels with the fonts that actually draw them, so the guess went stale the moment any text setting grew — "Shout: ON" rendered as *"hout: O"*. The minimum is measured now, the buttons get a little more air between them, and a long reply or trade partner name is shortened with an ellipsis to fit its button instead of being cut mid-letter.
- **The chat box keeps up with its own button bar.** A bar wider than the chat box left a band of dead framed space beside the log; the box now widens to match — waiting for the new width to really land before lining everything up, so the box, the bar and the gold frame agree — and the whole chat window is pulled fully back on screen if it ends up hanging off an edge.
- **Panel backgrounds and emotes can no longer vanish after a trip to the main menu.** Unity throws away runtime-created textures on every scene load unless they are specifically kept, and the panel skin, the badge ring and the emote atlas were not being kept. Fixed before anyone hit it in the wild.
- **A minimised game can no longer scribble on saved positions.** For one frame during minimise or a resolution change the screen can report a size of zero, and the code that keeps windows on screen would fight over it forever — rewriting the config file many times a second until the game came back. Everything that clamps to the screen now recognises a screen that isn't there.

### 🔧 Changed
- **The edit-mode modifier keys moved, to make room for a freeform key.** **Hold Ctrl to drag with snapping suspended** — freehand placement, for the times you genuinely want two pixels off centre (Alt still works too). **Shift+drag now reaches the individual piece inside a panel**, which used to be Ctrl's job. The menu footer says all of this while you're in edit mode.

### ✨ Added
- **Buff names read downward.** Valheim writes each status effect's name vertically beside its icon reading *bottom to top*; they now read top to bottom, the way a book spine does — modded buffs included. **Buff Names Read Downward**, under HUD Widgets, turns it back off.
- **Six viking emotes built in**, so animated chat works out of the box with no server emotes installed: `:skol:` (clinking tankards), `:chop:` (axe on log), `:vikingdance:`, `:longboat:`, `:dwarfrage:` and `:huzzah:` (a helmet tossed and caught). Type the shortcode in chat or find them in the ☺ picker; server emotes of the same name still win.

## [0.9.4] - Public beta

### 🩹 Fixes
- **⚠️ Clicking VikingOS's own buttons no longer swings your axe.** Most obvious on the emoji grid, because that is the one you click over and over — but every control in the chat strip and the whole trade window had it. Freeing the mouse cursor for a window is not the same as telling the game to stop reading the mouse, and only the first half was ever being done here. Worse, the click itself is what caused it: Valheim drops the chat box's keyboard focus the instant you press any mouse button, so pressing one of our buttons removed the very thing that had been quietly covering for us. VikingOS now stands the game's input down while the pointer is on anything it drew, and does it *before* the press rather than in response to it.
- **The emoji grid closes when you click away from it.** It used to be dismissable only by Escape, the × or the ☺ button, so a grid opened by accident stayed open and the obvious way to get rid of it did nothing.
- **The emoji grid can no longer hold the pointer while showing nothing.** With no emotes installed it opened onto an empty panel and stayed there, cursor freed, with nothing on screen to click.
- **The gold borders keep up with the panels.** Opening or closing a chest left the frame drawn around the old set of boxes for up to a quarter of a second before it jumped — the frame was watching for panels being *destroyed*, and Valheim closes a panel by switching it off instead. It now notices immediately, both ways.
- **Status effect icons stay the right way up when you rotate the row.** Turning the buff strip on its side tipped every icon onto its corner. It also fixes a second half of the same bug that hit the *text*: gaining or losing a buff makes Valheim rebuild the entire row from scratch, and the new entries had never been straightened, so a rotated strip came back sideways the moment anything changed.
- Clicking in open world where the chat strip had been earlier no longer unlocks the mouse for half a second.

### 🔧 Changed
- **Emotes and GIFs in chat are twice the size, and there is a dial for it.** They drew at exactly one line of text tall — which was never a decision, just the arithmetic that makes an emote follow your chat font size — and an animation that small is not worth playing. **Emote Size**, under Chat, sets it as a multiple of a line of chat text, so it still tracks Chat Text Size instead of going wrong the next time you change one.

### ✨ Added
- **A shipped default arrangement.** VikingOS's own furniture is now placed on one grid the first time it runs, instead of at three positions picked months apart: the clock and the compass share the screen's centre line, and the weight meter stands off the right edge by the same margin the chat frame uses. **Nothing of Valheim's own is moved.**
- **Widgets stay in line as they grow.** Each one is now hung from a declared point on its own box — the clock and compass from their centres, the weight meter from its right edge — so changing the text size, or turning compass pins on, no longer drifts them out of alignment with each other. An existing arrangement is carried across untouched.
- **A `Default` button on the preset row** puts the shipped arrangement back. **Save a preset named `Default` and it becomes the shipped arrangement** — arrange your screen once, save it under that name, and that is what a fresh profile starts with.

## [0.9.2] - Public beta

### 🩹 Fixes
- **⚠️ Arranging your UI no longer swings your axe.** Every drag in edit mode is a held mouse button and every nudge is an arrow key, and the game was reading all of it — so laying out the HUD attacked whatever was in front of you, walked you away from the screen you were arranging and turned the camera under the cursor. Edit mode now takes the input for as long as it is open. **Tab and M still work while it is up**, so you can open the inventory or the map and arrange those too.
- **The ☺ Emoji button works again.** It has done nothing at all since 0.9.0: a safety check added that version was closing the grid one frame after it opened, before it had ever been drawn. Typing `:name:` in chat was unaffected throughout.
- **Background Colour and Panel Opacity now actually change Valheim's panels.** Both settings applied instantly to the VikingOS windows and did nothing whatsoever to the inventory, container and crafting boxes — which are the biggest surfaces on the screen and the reason anyone reaches for the setting. The re-skin now repaints in place, so a change reaches every panel including ones that are closed at the time.
- **The Compendium is themed.** So are the Skills, Trophies and Variants dialogs. All four open on top of the inventory screen and all four were being walked straight past, so they kept their vanilla wood while everything behind them was black and gold. Each is framed on its own while it is up, since it covers the screen it opens over.
- **Everything the layout editor draws follows your Metal Colour.** The corner grips, the highlight round whatever the cursor is on, the selection outline, the emoji grid's hover tint and the HUD widget grips were all painted in the shipped gold as a fixed value, so choosing silver or verdigris recoloured the frames and left every handle behind.

### ✨ Added
- **Drag anywhere on a panel to move the whole panel.** Previously the only way to pick one up by pointing at it was its ten-pixel red border, because a click anywhere inside landed on whichever slot or label was under the cursor. Now the interior moves the whole thing, and **holding Ctrl reaches the individual piece inside**. Turn it off under Layout if you preferred it the other way round; Ctrl then does the reverse.
- **A ▣ Whole panel button** beside the selection in the layout menu, which promotes whatever you found through the search box to the panel it belongs to — the same answer the world gives, for the times you found something by name rather than by pointing.
- **Snapping works everywhere now**, not only when moving an element: dragging a corner grip to resize snaps the edge you are dragging, and the clock, weight meter and compass snap as you drag them. **Those three are snap targets in their own right**, so a vanilla panel can be lined up with your compass and vice versa. **Snap Distance** is a new setting for how close is close enough.

## [0.9.1] - Start of public beta

### ✨ Added
- **The compass shows your map pins.** Every pin the map knows about now slides along the top of the compass tape as you turn — your own markers, your death, your bed and the boss stones — and **so does every pin any other mod leaves behind**, portals, shops, quest targets and resource nodes alike. There is no list of supported mods and there never needs to be one: the compass reads *the same pin list the minimap reads*, so if it is on your map it is on your compass, including pins from a mod released tomorrow.
- **Other players appear on it too**, as the same small red figure the map uses — anyone sharing their position, moving along the tape as they move.
- **Whatever you have turned to face names itself** underneath the compass, with how far away it is. Only the mark nearest the centre line is named; a caption on every pin would be a row of overlapping text.
- **The map's own pin filters carry across.** Hide a pin type with the map's filter buttons and it is hidden on the compass as well, so the two can never tell you different things. Pins ticked off as visited are shown faded rather than removed — they are still landmarks. Pins that came in on somebody else's shared map appear only while you are actually looking at shared map data, greyed exactly as the map greys them.
- **Six new settings**, under HUD Widgets: map pins and players can be turned off one at a time, the caption can be turned off, and you can set how far away a pin can be and still count, how many pins may crowd the strip at once, and how big the icons are.

### 🔧 Changed
- The compass strip is a little taller when pins are shown, so the icons get a band of their own and never sit on top of a cardinal letter.

### ⚠️ Compatibility
- **HUDCompass (Neobotics) is now a hard incompatibility — do not run both.** Both mods draw a heading strip with your map pins on it across the top of the screen, so the pair gives you two compasses fighting over the same band. Pick one. If you would rather keep HUDCompass, switch the VikingOS compass off in the configuration and the rest of VikingOS is unaffected.

## [0.9.0] - Closed Beta

### ✨ Added
- **Three more frames to choose from, beside the original gilt.** **Runic** is a broad chiselled band with square shoulders, a cut bind-rune at every corner and drilled pits marching along the edges. **Serpent** braids two strands down each rail and resolves them into a beast head biting each corner. **Ironbound** is a heavy riveted strap with a bracket at the corners and a shield boss at the crest. All four take their metal from your own colour, so a silver serpent or a blackened iron rune band is one more setting. Swap them from the **Frame** row in the layout menu (F10) and watch the window you are standing in change as you click. Every style is drawn at the same size, so switching never moves a control.
- **A compass across the top of the screen.** A sliding tape of the horizon centred on where you are looking, with the eight cardinal points, a bearing in degrees, and north lit because north is the one you look for. It follows the camera rather than your body, so it turns with the view, and its bearings match the map's. Drag it anywhere, resize it by the corner grip, and it hides with the HUD like the clock and weight meter.
- **Every kind of text has its own size now.** There used to be two dials for twelve styles, so "the buttons are too small" could only be answered by making the whole window bigger. Window titles, sub-titles, small gold labels, button text, list rows, footers and input fields each have their own setting, all on top of the single "All Text Size" dial that still moves everything at once.
- **The colours are yours.** The window background and its opacity, the body and muted text colours, and — if you turn off the derived tones — the metal's shadow and highlight by hand. **The panel colour reaches Valheim's own re-skinned panels too**, and the buttons, list rows and text fields are derived from it, so lightening the interface lightens the things you click instead of leaving them black on a pale panel.

### 🔧 Changed
- **The configuration file has been reorganised** into sections named for the question each answers — Theme, Theme Colours, Text Sizes, Chat, HUD Widgets, Layout, Window Positions, Compatibility. **Your existing settings move with it**; nothing is reset.

### 🩹 Fixes
- **Your own messages were written to the chat transcript twice.** Only yours, and only with someone else on the server — the game sends a shout to each player separately, so with two people your own line arrived by two different routes and the log counted both. It would have been three times with three players. Everyone else's lines were always correct.
- **Keys pressed while the emoji grid was open reached the game.** Browsing emoji could walk you, mount your horse or crouch you, and the chat window "stuck" until you closed the picker by hand. The grid now holds the keyboard for exactly as long as it is on screen, and **Escape** closes it.

## [0.8.3] - Closed Beta

### 🩹 Fixes
- **Dragging an item into a trade dropped it on the ground instead.** The trade window's "YOU OFFER" column was measuring where it sat *inside its own window* rather than where it sat *on the screen*, so releasing an item over it matched nothing and the game fell back to throwing the item at your feet. Items were never lost — they landed on the ground and could be picked back up — but no trade could be set up. The offer column now claims the release wherever the window has been moved to.
- A side effect of the same fault: while a trade window was open, dropping an item in the **empty top-left corner of the screen** would silently add it to your offer. That phantom zone is gone.

## [0.8.2] - Closed Beta

### 🩹 Fixes
- **Panels could keep their black-and-gold trim after the theme was switched off.** Turning the look off restored every panel VikingOS remembered changing — but another mod can *copy* a panel background after it has been re-skinned, and a copy is a different thing wearing the same coat. Those were walked straight past. Switching the theme off now sweeps for anything still drawing a VikingOS panel and puts it back, recognising it by what is drawn rather than by what was remembered. Panels also get their original draw mode back, not just their original texture.
- **F10 now works while you are typing in chat.** The chat box is the hardest thing on screen to arrange, because the game hides it a few seconds after the last message — so the one moment you can see it properly was exactly when the key was refused. Edit mode also **holds the chat box open** for as long as you are arranging. A letter key rebound to edit mode still stands down while you type, as it must.
- **Chat buttons are no longer cut off.** The button row divides the width it actually has, and claims enough width for all five buttons even when the chat box is narrower than that — instead of drawing the last one or two past the edge of the window.
- The player list is **bigger, and wide enough for a name**. It used to inherit the button column's width, so anything longer than about twelve characters was clipped in the one list whose whole job is showing names. It also says how many people it found.

## [0.8.1] - Closed Beta

### ✨ Added
- **The chat buttons can sit in a row** across the top or bottom of the chat box instead of in a column beside it — which hands the column's width back to the chat log. The row is the new default.
- **Heading text has its own size.** Window titles and the small gold labels used to move only with the body text, so making the text smaller left the titles looking twice the size they should. Now they adjust on their own.
- **How deep the layout editor looks is yours to set.** The default lists panels and their major parts; turn it up to reach individual labels, icons and bar fills. Positions survive being turned back down.
- **Far more of the interface is adjustable**: the dialogue and NPC panels, the top-left messages, subtitles, the tutorial and join-code overlays, the trader, the skills and text windows, the barber and the menus. Previously the editor only ever walked the HUD, the inventory and the chat box.
- Body text is a little smaller by default.

### 🩹 Fixes
- **A traded item that you were wearing is now taken off first.** Trading away an equipped weapon or armour left you still holding something you no longer owned until you logged out.
- **Trade payloads could not be read back without being sent.** Harmless in a real trade — the network layer papered over it — but it made the feature impossible to test, and anything that reads a payload without sending it got nothing.

## [0.8.0] - Closed Beta

### 🪓 Layout presets
- **Save a whole screen and load it back by name.** The layout menu (F10) has a preset row: type a name, **Save**, and everything about your arrangement is written to `config/VikingOS/presets/`. Use the ◀ ▶ arrows to walk what you have saved, and **Load** to put one on.
- **A preset is a complete screen, not a patch.** Loading one resets every element it does not mention, so switching between two presets always gives you the same result rather than the two of them piled on top of each other.
- A preset carries more than panel positions: your clock and weight meter, the share box, the trade window, the metal colour and the text sizes all travel with it. What it deliberately does **not** carry: anything the server owns, your keybind, and the layout behaviour switches.
- **Undoable.** Loading a preset copies your current layout to `layout.backup.json` first, exactly as "Reset all" does. An accidental click costs a file rename.
- Preset files are ordinary `layout.json` files with one extra block, so you can hand one to somebody else — or drop your `layout.json` into the presets folder and it just works.

### 💬 Whispers, and a reply that knows who
- **Real private messages.** `/w <player> <message>` reaches exactly one person, wherever they are on the map. Valheim's own whisper is a *volume* — short-range and overheard by anyone standing near — so this is a new thing rather than a louder one. `/msg` and `/tell` do the same.
- **`/r` replies to whoever whispered you last**, and the chat strip's reply button shows their name so you do not have to remember it.
- **A Whisper button** on the chat strip opens a list of who is online and fills the name in for you, spelled right.
- Whispers are **not** written to the server's chat transcript.

### ⇄ Player-to-player trading
- **A proper trade window.** `/trade`, or the Trade button on the chat strip, asks somebody to trade. Both of you get a two-column window: **drag items from your inventory onto your side** to offer them, exactly the way item sharing already works.
- **Both sides confirm, and any change tears up both confirmations.** If they add or remove something after you have confirmed, you confirm again — so what you agreed to is always what you saw.
- **The server holds both sides while the swap happens.** Items go from your inventory to the server to their inventory, existing in exactly one place at every instant. If either of you disconnects mid-trade, nothing is destroyed: a swap that completed is delivered when you next log in, and a trade the other player abandoned is returned to you.
- **A disconnect is caught before anything moves.** The two clients keep a heartbeat while the window is open, so a partner who drops out ends the trade in a few seconds — with both inventories untouched — rather than being noticed only once goods are already in transit.
- **A redelivered trade cannot pay you twice.** The server keeps offering your goods until your client confirms it has them, which is what stops a lost packet costing you the trade. Your client remembers every delivery it has already applied, so the second offer of the same one is recognised and simply confirmed again.
- Items keep everything — quality, durability, who crafted them, and any data other mods have attached.

> ⚠️ **Trading needs the server to be running VikingOS.** The escrow is the server's job, and there is no safe way to do it without one. Whispers and presets work regardless.

> ⚠️ **Versions must match.** A server on `0.8.0` will not accept a client on `0.7.1`. Update the server and its players together.

## [0.7.1] - Closed Beta

### 🪓 The layout engine
- **The Share Item box can be moved.** It was the one thing on screen you could not place: it docked itself beside your character panel and stayed there. Drag it by its title row and it stays where you put it, remembered as a fraction of the screen like the clock and the weight meter, so it holds through a resolution change. Leave it alone and it docks itself exactly as before.

> ⚠️ **Versions must match.** A server on `0.7.1` will not accept a client on `0.7.0`. Update the server and its players together.

## [0.7.0] - Closed Beta

Everything from `0.0.1` through `0.7.0` was built privately. This is the first release handed to anyone outside, so rather than list seven months of internal churn, here is what actually arrived.

### 🪓 The layout engine
- **Move, resize, scale and rotate any element on screen.** Press F10 and everything adjustable is outlined — vanilla panels, the pieces *inside* them, and other mods' panels too, discovered by walking the interface rather than working from a list of the dozen somebody thought of.
- **Layouts are stored in resolution-independent units**, so a layout built at 4K comes back correct at 1080p, and as *differences* from where your other mods put things — VikingOS composes with them instead of overruling them. Reset returns an element to what *your* mods intended, not to vanilla.
- **Resizing a grid re-flows it.** Valheim positions slots in code, once. Narrow the hotbar and it wraps onto a second row; the arrangement survives items and status effects coming and going, and modded bars re-flow too because the *shape* is detected, not the name.
- **Stat bars widen without breaking.** A bar's width *is* the game's readout of your maximum, so the adjustment rides inside the game's own calculation — a wider health bar still grows with max health.
- **Scale and rotate happen about the centre**, not Valheim's wandering pivots, and **rotated panels keep their text upright** at any depth.
- **Snapping** to screen centre, screen edges and other panels, with a gold guide line. Alt suspends it.
- **Layouts restore exactly** after a relog — an element must hold still before its home is trusted, so an intro animation can never smuggle a wrong position into your save.
- **Select an element from the search list** and it is pinned in the world: outlined, haloed for a few seconds so you can find it, and draggable where it stands even when buried under other panels. Deselect with the button or a click on empty screen.

### 😀 A phone's emoji library, built in
- **~1,900 emojis embedded in the mod** under the shortcodes you know from Discord. **~150 are animated**, running on a GIF engine written for this mod, and an animated `:joy:` outranks its static twin the way a phone keyboard would.
- **A picker and autocomplete** — a browsable grid, and suggestions that pop above the chat input as you type `:fi`.
- Emojis render **in the floating text over people's heads**, and **wide emotes render wide** (up to 4:1) instead of being squeezed square.
- **Server emotes:** admins drop PNGs and GIFs into a folder on the server and every player receives them, cached across sessions. **Oversized GIFs are shrunk by the server itself** — headless, no GPU — rather than refused. A console command picks up new files live.

### 💬 One chat window
- **The chat is restructured into an actual window:** drag the gold frame to move it, corner grip to resize (while typing — the input line stays glued inside the box), wheel over the control strip to scale. The VikingOS controls dock to the chat inside one shared frame. All of it saves with your layout.
- **Shouts keep their capitals.** Vanilla's forced ALL-CAPS rewrite is removed at the display end, so you read what was typed — from everyone, vanilla players included.
- **Always Shout** — every message goes out at Shout range, no `/s`. Server-owned on servers running VikingOS: the chat is the server's, the screen is yours.
- **Drag an item onto the chat to share it.** The party gets a linked name; hovering it opens a card with the item's icon and real stats, localized in the reader's own language and computed on the reader's machine at the right quality, durability and world level. A **Share Item** box also opens beside your character panel whenever the inventory is open.
- **A chat transcript on disk**, one file per day. On a server that is every message it relays — the closest thing Valheim has to a shout log.

### ⬛ The look
- **The inventory, container, crafting and item-info panels re-skin in black and gold** — whole panels, never a half-themed seam.
- **An ornate gilt frame** — polished double rails, carved corners, palmette crests — around the chat window and around every panel of the inventory screen. It is built from the panel backgrounds themselves, so a frame is always exactly the size of the box it wraps, and it follows a panel that you move, resize or scale. Panels that visually touch share one frame; panels with a gap between them keep a frame each, rather than one frame drawn around open sky.
- **None of it is a shipped image.** Every rail, flourish and crest is generated in code at runtime, so the metal is a colour rather than a texture pack — silver, bronze, verdigris, applied live.
- **A clock and a carry-weight meter** on the HUD, both resizable, both remembering their place as a fraction of the screen.
- **A master switch turns all of it off** while leaving the chat window, emoji, item sharing and the whole layout editor exactly as they are.

### 🤝 Multiplayer
- Chat behaviour is **server-owned**; everything about your screen is local and never touched by a server.
- **A server switch turns the whole chat side off** for everyone connected — the one setting a server really needs, because chat is the only part of VikingOS that reaches other people.
- **Versions must match.** A server running VikingOS requires every client to run the same version, and refuses clients without it.

### 🧩 Compatibility
- **KG Marketplace & Server NPCs** — **KG Chat must be off**; server admins set `EnableKGChat = false` on the server. The marketplace, NPCs, quests and trading are completely unaffected. See the README.
- **AzuExtendedPlayerInventory** — extended hotbars re-flow like vanilla ones, and the panel it builds over the crafting and character area is themed and framed with the rest.

---

> 🚧 **This is a beta.** It is tested before every release and it is genuinely usable, but it has not had a long soak across many machines and mod lists. Rough edges are expected, and bug reports genuinely shape what gets built next.
>
> ⚠️ **VikingOS can move other mods' UI, and doing so may cause unwanted behaviour** — those mods were not written expecting anything else to arrange them. Every change is reversible: right-click resets one element, deleting your layout file resets everything. Read the warning at the top of the README before you start rearranging.
