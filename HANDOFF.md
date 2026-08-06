# HANDOFF — VikingOS

**Last written 2026-08-06, at the end of the session that built 0.8.0.**
Read this first. Rewrite it at wrap-up.

---

## Where things stand

**v0.8.0 is built and deployed to the client. It is NOT tested, NOT packaged, NOT committed, NOT tagged,
NOT released and the server is NOT wired to it. Three large features landed in one version and not one
line of any of them has been run in game.**

| | |
|---|---|
| Version | `0.8.0` — layout presets, private whisper, player-to-player trading |
| DLL | `0.8.0.0`, md5 `8a18f9f491fac89c6fb26fced4964969` (client, dist and `bin/Release` identical) |
| Client | Gale profile `Barrk UI - Tester` → `BepInEx/plugins/VikingOS.dll` — **on 0.8.0** |
| Server | `libs-Tools/DEDICATED-SERVER-TESTBED/profile-vikingos` — **still on 0.7.0. Re-wire before any MP test or it will refuse the client — and trading CANNOT be tested until you do, because the escrow is server-side.** |
| Package | `HexiumDist/VikingOS_v0.7.1.zip` is the newest zip and is now STALE. No 0.8.0 package has been built. |
| Git | **[RGlabs84/VikingOS](https://github.com/RGlabs84/VikingOS) — PRIVATE.** Tags `v0.7.0` and `v0.7.1`, each with a release carrying its zip. **0.8.0 is committed to master but NOT tagged and NOT released — deliberately, because it is untested.** |
| Thunderstore name | `VikingOS_BETA` (in `manifest.json`) — the package identity; renaming it would create a separate listing |
| Test server | **stopped.** World `VikingDedi`, port 2486, password `barrktest` |

### 0.8.0 — what was added, and where the risk is

Three features, asked for together and shipped as one version bump. **Trading is the one that can lose a
player's gear if it is wrong**, and it is the one with no single-player test path at all.

**Layout presets** (`Layout/LayoutPresets.cs`). Named screens in `config/VikingOS/presets/*.json`. The file
embeds `LayoutStore.Adjustment` verbatim, so a preset IS a `layout.json` plus a `settings` block — the two
can never drift into different dialects, and either file works as the other. `LayoutEngine.ApplyAll` RESETS
every element the preset does not name, because a preset is a complete screen and not a patch; anything
else makes switching between two presets accumulate their union. `ConfigManager.PresetEntries()` names the
handful of local .cfg entries that ride along (HUD widget positions, share box, trade window, gold colour,
text metrics) and its comment says what is deliberately excluded and why.

**Private whisper** (`Chat/WhisperRpc.cs`). `/w`, `/msg`, `/tell`, `/r`. Vanilla's `Talker.Type.Whisper` is
proximity, not privacy, so this is a new RPC on the ItemShareRpc pattern. Needs no
"they might not have the mod" fallback — `ModRequired = true` guarantees every peer is on this exact build.
Not written to the transcript, deliberately.

**Trading** (`Trade/`). Four files. Negotiation is peer to peer; SETTLEMENT goes through a server-side
escrow that holds both sides' goods, persisted to `config/VikingOS/trades.json` on every change.

**⚠️ THE THING TO UNDERSTAND BEFORE TOUCHING `Trade/`:** an item must exist in exactly one place at every
instant. Client removes it → server holds it → other client receives it → server lets go. Escrow releases
ONLY on an explicit ack from the receiving client, which is sent only after the items are demonstrably in
an inventory. Every failure path was designed around "what if this process dies on the next line". If you
change the ack path, re-derive the duplication argument from scratch — a delivery that is acked against
the wrong escrow record is paid out again on the next claim, which is an item duplication bug. That exact
mistake was written and caught during this session (the ack used to infer its target from the local
`PartnerId`, which is zero after a reconnect).

**Three defences, at three different distances from the loss.** They are not alternatives and removing any
one of them puts a real failure back on the table:

1. **The heartbeat** (`PumpHeartbeat`, `PartnerIsLive`) — 2s ping, 6s timeout, plus a peer-list check,
   because the two fail differently: the peer list is authoritative for a real disconnect but a frozen or
   mid-crash client lingers in it, which is exactly what the ping catches. Cancels the trade **before**
   settlement, when nothing has moved and there is nothing to unwind. `Settle` re-checks liveness as its
   very first act.
2. **The escrow** (`TradeEscrow`) — for drops that get past the heartbeat. Persisted to `trades.json`
   before anything is sent onward.
3. **The client ledger** (`TradeInbox`) — `trade-inbox.json`, the ids of every delivery already applied.
   Escrow redelivers until acknowledged (at-least-once, chosen deliberately: a dupe is an economy problem,
   a loss is somebody's evening), and **this is the thing that stops at-least-once actually meaning twice.**
   Written synchronously, immediately after `AddItem` and before the ack.

**DO NOT reason about item loss using "their profile save will still have it".** That was in an earlier
draft of the analysis and it is wrong in the case that matters: **most servers run ServerCharacters**, the
character lives server-side, and a rollback means an admin, downtime and everyone else's progress. Both
loss and duplication have to be prevented outright rather than corrected afterwards.

**What is STILL not airtight, and should be stated to the user rather than quietly carried:** adding items
to an inventory and recording that you did are two operations that cannot be made one. Dying between
`AddItem` returning and `TradeInbox` finishing its file write still duplicates on the next claim. That is
a few milliseconds inside one call stack, and it no longer includes any of the three realistic cases — a
lost ack packet, a server restart between ack and `Save()`, or a player who logs off normally minutes
later — all of which are now covered.

`ChatCommands.cs` was split out of WhisperRpc because `/trade` must survive the server's chat switch while
`/w` must not: trading is an inventory feature, whisper is chat.

**Two bugs were found and fixed by self-review after the build was already green** — a clean compile proved
nothing here. `HasRoomFor` used `CanAddItem`, which counts empty slots into its own answer, so several
incoming items could each claim the same slot; it is now deliberately pessimistic. And `TradeWindow` left
`DropZoneKnown` true across phases that draw no drop zone, so a stale rect went on claiming released items.

### 0.7.1 — the share box can be moved

*"everything is customizable, except we cant move the share item drop box"*. It was the one thing on
screen with no player-owned position: `DrawInventoryShareBox` docked it beside the character panel and
that was that.

`ChatOverhaulWindow.TryPlaceShareBox` now has two regimes and the player's wins. `Share Item Box X/Y`
(local, `10 - Window Positions`) store screen FRACTIONS like the HUD widgets, with **negative meaning
"never moved"** — and only an unmoved box docks itself. Set either back below zero to hand it to the
docker again; that is the only reset, and the config description says so.

The **title row** is the handle, never the face: the face is a drop target and a click there means "share
this". Three gold dots mark it, drawn only while the cursor is free and empty-handed. A press with an item
in hand never starts a move — vanilla's full-screen drop button is underneath and an IMGUI `e.Use()`
cannot reach uGUI anyway. Written to config once, on release; the release is caught on `rawType` too, or a
drop outside the box would glue it to the cursor.

Also fixed in the README: it claimed the chat window carries a drop zone too. It has not since the
inventory box took over — `OverAnyDropZone` knows exactly one rect.

0.7.0 was **0.6.7's code** — a rewritten README and a collapsed CHANGELOG, nothing else. 0.7.1 is the
first behaviour change since 0.6.7, and it touches only the share box's placement, so the rest of the
0.6.7 test passes still stand.

### What 0.7.0 changed in the docs

- **README rebuilt on the TortalPortal shape** — icon, badges, flavour quote, lead, beta warning,
  `<details>` contents, cross-promo, then Features → Instructions → How-To → Multiplayer → Compatibility →
  Dependencies, licence block in `<small>`. **No Configuration section and no version info**, by
  instruction; where a switch matters the README says what it does, never what it is called. Six
  screenshot slots are left as HTML comments in the Tortal style.
- **The README's multiplayer claim was FALSE and is fixed.** It said *"There is no minimum-version wall.
  A server running VikingOS will not reject players who lack it."* — untrue since 0.6.4. It now carries a
  ⚠️ callout: versions must match, here is why, update the server and its players together.
- **CHANGELOG collapsed** to one `[0.7.0] — First public beta` entry grouped by area. Seven months of
  internal churn is gone; nobody outside has seen any of it.

### The next thing

### ⚠️ THE TEST PROBLEM — read before planning any 0.8.0 testing

**There is one player. There has never been a second client.** Every "MP pass" in this file was one player
plus a script writing to the server's outbox, and that trick does not stretch to cover trading.

The outbox works because chat is a BROADCAST rpc — the server injects a message and every client renders
it. It fakes a *message*. A trade needs a *peer*: an entry in `GetPlayerList()` (which `PartnerInPeerList`
scans), a uid to route to, an `Inventory` to remove from and add to, and a client running the trade state
machine. A dedicated server has no `Player`, no `Inventory`, and `RunMode.HasUI` is false. **It cannot be
the other half of a trade.** The whole MP trade sheet below assumes a second client that does not exist.

**But the dangerous half is testable solo, and this is the load-bearing fact:** single player is already a
listen server. `ZNet.instance.IsServer()` is true, `ZRoutedRpc` exists, and `GetServerPeerID()` returns
your own id — so `InvokeRoutedRPC(RpcDeposit, ...)` is handled IN PROCESS by `HandleRoutedRPC`. The entire
settlement path already runs end to end on one machine:

> inventory → `RPC_Deposit` → `TradeEscrow` → `trades.json` → `RPC_Deliver` → `TradeInbox` → `RPC_Ack`

Everything that can destroy or duplicate items is on that path. The only missing piece is the partner's
deposit, which is one direct call to `TradeEscrow.Accept`.

### The next thing: build `vikingos_tradetest`

**DECIDED THIS SESSION, and not yet built.** A solo self-test console command driving the REAL settlement
path (not a reimplementation of it) against a synthetic partner, using real items out of your inventory:

- `roundtrip` — `TradeItem.From → Write → Read → Rebuild` over every item you are carrying, comparing every
  field including `m_customData`. Moves nothing, risks nothing, and catches the failure that matters most:
  lossy serialisation silently eating another mod's per-item data.
- `swap [n]` — deposit both sides, match, deliver, ack. Assert the right items left and arrived, that
  `trades.json` ends empty and `trade-inbox.json` holds the delivery id.
- `dupe [n]` — do a swap, then re-send the SAME delivery without collecting. Inventory must not change and
  the trace must say "was already applied". **If items appear twice here, nothing else ships.**
- `refund [n]` — deposit with no counterpart, backdate the record, force the sweep, claim.
- `status` — dump escrow and inbox.

Needs a couple of members opened up (`TradeRpc.DeliverIfMatched`, `TradeRpc.Send`, a `TradeEscrow.Find`
and a clearly-labelled test-only backdate hook). Guard the whole command on `ZNet.instance.IsServer()` so
it can never be run as a client against somebody else's server.

**What it will NOT prove:** the negotiation wire, offers crossing between two clients, confirmations
clearing each other, and a real heartbeat over a real connection. Those need a second client and there
isn't one. Options if that is ever wanted: a second game instance via `steam_appid.txt` (892970) beside a
copied `valheim.exe`, launched directly to bypass Steam's single-instance lock — unverified here — or an
in-client ghost partner.

### Ship stance for 0.8.0 — DECIDED

**Test solo with the harness above, fix what it finds, then ship all three features as beta**, with
trading flagged in the README and CHANGELOG as not yet tested by two real players. The first genuine
two-player trade will happen on someone else's gear, and that is understood and accepted.

Order: build the harness, run it, run the SP sheet (steps 10 and 11 cover presets and whisper), re-wire
the server (it is on 0.7.0 and will refuse a 0.8.0 client), then package, tag and consider an upload —
uploading remains the user's call, which has not been given for 0.7.1 either. The
artefact is `HexiumDist/VikingOS_v0.7.1.zip`, built with forward-slash entry paths (`Compress-Archive`
writes BACKSLASHES on Windows PowerShell 5.1, which Thunderstore will not read — use
`ZipFile.CreateEntryFromFile` with the entry name spelled out, as this one was).

**Not tracked in git, deliberately:** build output and the release zip (both reproducible from source),
and `compat-against/`, which holds decompiled source of the mods VikingOS coexists with — reference
material that is not ours to redistribute, even privately. It stays on disk; it stays out of history.

---

## The rig

Three scripts in `libs-Tools/DEDICATED-SERVER-TESTBED/`, documented in that folder's README:

```
wire-vikingos-server.ps1      mirror the ENABLED half of the Gale profile onto the server
start-vikingos-server.ps1     boot it (port 2486, crossplay on, so it issues a join code)
```

**Rebuild → deploy the client DLL → wire → start.** In that order, every time, because version matching
is hard (below) and because the wire script sees the Gale profile only as it stands the moment it runs.

Things that have bitten:

- **Gale disables a mod by renaming its dll to `.old`, never by removing it.** The wire script counts
  `*.dll`, never folders — 20 of ~80 folders are live. That is the difference between a server whose mod
  set *matches* the client and one that merely *contains* it.
- **KG Chat is forced off before first boot.** `EnableKGChat` in `config/Marketplace/MarketPlace.cfg` is
  SERVER-ONLY — it does not exist in a client profile, so there is nothing to copy across and a fresh
  server would create it at the default of `true` and seize the chat on the first join.
- **`server/doorstop_config.ini` is SHARED** with the Avalor, Fatty and Tortal rigs. Wiring this one
  repoints it. It currently points at `profile-vikingos`. **Rerun another rig's wire script before
  starting that rig.**
- **AzuAntiCheat and ServerCharacters are excluded by the script** even if switched on — the first
  rejects clients whose plugin set differs from the server's, which a mod-under-test rig must be free to
  violate; the second turns every join into a character migration.
- **A clean shutdown can outlast a 60s wait.** Check the artefact, not the process: if
  `saves-vikingos/worlds_local/VikingDedi.db` is freshly written and `.db.old` has rotated, `Stop-Process`
  is safe. Launched from a background task it has no console window, so there is no Ctrl+C path.

### ⚠️ VERSION MATCHING IS HARD, AND EVERY RELEASE IS A BREAKING RELEASE

`ConfigManager` sets `ModRequired = true` and `MinimumRequiredVersion = Plugin.PluginVersion`. A client on
an older build is refused; a client with no VikingOS at all is refused. Instructed in as many words —
*"it is all or nothing, versions match the server or bye bye"*.

Two consequences: **(1)** bumping `PluginVersion` locks out every client that has not updated, so server
and clients must be rebuilt, redeployed and re-wired together and the join code changes each time;
**(2)** it is what makes the handshake **visible** — ServerSync only logs `Received VikingOS version X
from the client` when it is actually checking, so the server log now proves the round trip rather than
merely proving the server offered its version.

---

## Test state

### ✅ THE MOVABLE SHARE BOX PASSED (2026-08-06, on 0.7.1). Tester: *"its tested and works fine"*.

The one behaviour change in 0.7.1, so 0.7.1 is now fully covered: this plus the 0.6.7 pass below.

### ✅ SP #4 PASSED (2026-08-05, on 0.6.7). Tester: *"those are all working"*.

- Gilt frames on all four panels, including the crafting/character box (*"it worked"*)
- F10 in **and out** of edit mode with the search box focused — the 0.6.6 trap is gone
- Keystroke leak: typing a word with an M in it no longer opens the map
- Deselect button and click-empty-space — the 0.6.3 fix, confirmed at last
- Theme master switch off → stock-looking Valheim with everything else intact; frames off on their own
- The four carried from the 0.5.2 batch: share card title wrapping on a long name, `DropOutsidePatch` not
  dropping the item, chat frame-drag staying visible, grip resize

Earlier: SP #2 — emoji chat/overhead/autocomplete, `$item_` localization. SP #3 — share box, inline item
icon, clock legible; frames were wrong twice and were reworked in 0.6.2 then coverage-gated in 0.6.3.

### ✅ MULTIPLAYER PASS DONE (2026-08-05, 0.6.5)

One player plus me writing to the server's outbox:

```
11:15:11 | shout      | Wubarrk DeV (Steam_...) | I have arrived!
11:15:32 | shout      | Claude ()               | Loud and clear...   <- server -> client, seen on the client
11:16:01 | shout+item | Wubarrk DeV (Steam_...) | shared ffffffffff1b70cb-1
```

Version handshake proven in both directions. Item share resolved end to end (`resolved to "Bone
Fragments"`, `"Ashen Cape"`). KG Chat confirmed suppressed.

### Still untested

Two real clients (everything so far is one player plus a scripted server) · server `emotes/` sync ·
`vikingos_emotereload` admin/non-admin · cached emotes on rejoin · oversized-GIF transcode ·
KG Marketplace trades with KG Chat dead · a share between two clients showing icon+card on the receiver ·
`Enable VikingOS Chat = false` on the server and the full stand-down it should produce.

---

## Open items / risks

- **`MinCoverage` (0.72) is the one judgement call left in the frame.** Too low and a bridged merge slips
  through (a frame around open sky); too high and two panels genuinely side by side refuse to combine and
  their rails collide. Reference points: two similar-height panels with a gap come out ~0.8 (must merge);
  a short strip bridging to a tall panel ~0.6 (must not). If frames merge that should not, or split that
  should not, this is the single number to move.
- **Coverage and no-overlap can conflict.** When the gate refuses a merge, two frames can end up with
  rails abutting. Coverage deliberately wins — a shared seam beats a frame around a hole. If abutting
  rails look bad, trim the padding on the facing sides; do not relax the gate.
- **PanelFrame draws over uGUI that crosses the band** (carried item icon mid-drag, oversized tooltips).
  Accepted; gate on `m_dragGo` if it annoys.
- **The transcript logs an item share as its raw wire token** (`shared ffffffffff1b70cb-1`) rather than
  the item name. Cosmetic; resolvable from `ItemShareCache` on the receiving side if it is worth doing.
- **`Always Shout` is server-owned and is `true` on the rig**, inherited from the tester's client profile
  — every message on that server is forced to shout range.
- **Inventory-grid resize via the menu W field still unconfirmed** (carried from 0.5.1). Suspects: the
  RectMask2D-clipped `Player/PlayerGrid/Root`, and the 552-vs-554 trap.
- **Namespace reorganisation not done** — `BarrkUI.ChatOverhaul` still holds BarrkChat's code.
  Deliberate. If ever wanted, `VikingOS.BarrkUI.*` / `VikingOS.BarrkChat.*` is the shape, but it must move
  `RootNamespace` and the `EmoteSources` constants in the same commit (see the couplings below).
- **`Always Shout` and `Share Emotes` are still server-owned.** *"A chat on/off switch is all the server
  config needs"* could be read as "remove those two", but both were deliberate earlier decisions and are
  documented. Left alone on an ambiguous reading. Ask before changing.

---

## Standing rules

Shared code lives in `libs-Tools` via `<Compile Include>`, never copied. Chat rules are the server's, the
screen is the player's. KG Chat dies, KG Marketplace lives. Whole panels or nothing. Only UI *elements*
are sync candidates, never window positions. Config writes never happen per-frame during a drag.

**An item must exist in exactly one place at every instant.** Valheim has no server-authoritative
inventory, so there is no atomic swap to be had and every design that pretends otherwise has a window in
which a disconnect destroys gear. Escrow releases only against an explicit acknowledgement from the
receiving client, sent only after the goods are demonstrably in an inventory, and naming the escrow record
with an id that came off the WIRE rather than one inferred from local state. (0.8.0.)

**At-least-once delivery REQUIRES a receiver-side ledger, or it just means twice.** Any retry-until-
acknowledged channel that moves items has to be paired with a persisted record of what has already been
applied, written before the acknowledgement. Without one, three ordinary events — a lost ack, a server
restart, a normal logoff — each produce a duplicate. (`TradeInbox`, 0.8.0.)

**Never assume a bad outcome can be undone by restoring a save.** Most servers run ServerCharacters; the
character is server-side and a rollback costs an admin, downtime and every other player's progress. Design
so the bad outcome does not happen, rather than so it can be corrected. (0.8.0.)

**A preset is a complete screen, not a patch.** Loading one resets every element it does not name.
Anything else and switching between two presets gives you the union of both, and neither is reproducible.

**A sprite is not an identity.** Another mod can COPY a themed Image, and the copy is missing from every
ledger we keep while looking exactly like ours — that is the whole of the 0.6.7 crafting bug. Anything
that recognises our own work must recognise it by what is *drawn*, not only by what we remember doing.

**Never take a Valheim panel's RectTransform as its visible extent.** `m_player` is a 570x287 rect around
an inventory half again as tall. Measure what is actually *drawn* — the background Image, via
`PanelTheme.CollectBackgrounds` — or walk the subtree. This cost two rewrites of the inventory frame.

**A gilt frame must never be drawn around a hole.** Shipped three times in three disguises: the union of
every panel (0.6.0), clustered panel *rects* (0.6.1), transitive proximity merging (0.6.2). Whatever the
grouping rule, the test is the same — do the boxes inside the frame actually fill it?

**Never size a box with `GiltFrameTheme.S()` alone** — it carries `UITextScale` but not `UIFontSizeDelta`,
so a positive delta grows the text out of the box. Measure with `CalcSize`/`CalcHeight` on the style you
are actually drawing with. (Clipped the clock in 0.6.0 and the share card title in 0.5.1.)

**A click on VikingOS chrome defocuses the vanilla chat input** — `Chat.Update`, decompile 34306-34311.
Anything new drawn inside the chat window must be added to `OverOwnChrome` or it will close the window it
lives in.

**A "stand down while the user is typing" gate must never include the tool's own text fields.** It is the
one field guaranteed to be focused at the moment the user wants the tool to respond. (0.6.6.)

**`GUI.GetNameOfFocusedControl()` is only meaningful inside an IMGUI pass.** Asked from `Update` it
reports nothing, so the answer is always "not typing" and every vanilla hotkey gate lets keystrokes
through. Sample it in `OnGUI` and cache. (0.6.5.)

**When a panel is invisible to a name-based rule, print what is actually being drawn there before
touching the geometry.** Three rounds of tape-measuring frame maths were spent on a panel the collector
never saw at all. (0.6.7.)

**With ONE player on a server, chat never leaves that player's machine.** A shout is addressed to each
PLAYER in `GetPlayerList()` (34582) and a dedicated server is not a player; `InvokeRoutedRPC` (70934)
then skips `RouteRPC` entirely when the target is yourself. A server-side hook logs *nothing* in a solo
test and is not broken. Full writeup in `libs-Tools/VALHEIM-DEDICATED-SERVER-FACTS.md`.

**The GUID is `wubarrk.VikingOS` and it does not change.** If it ever must,
`ModPaths.MigrateLegacyNames` is the pattern to copy.

---

## Version history — the post-mortems worth keeping

### 0.6.7 — the crafting panel mystery, solved. It was never a frame bug.

Three sessions of *"the crafting panel has never appeared in a frame trace"* ended with one line of log.
`PanelTheme.DescribeBackgrounds` (added in 0.6.6 for exactly this) printed the biggest Images under each
panel root **regardless of sprite name**:

```
Crafting: 0 accepted, 162 active Image(s)
    skip AzuEPI_PlayerBkg sprite=VikingOS_Panel 1046x670 enabled=True  alpha=1.00   <- THE PANEL
    skip Bkg              sprite=VikingOS_Panel  590x670 enabled=False alpha=1.00   <- vanilla, switched off
```

**AzuExtendedPlayerInventory widens the crafting panel to hold the character preview by COPYING the
background image.** It disables the vanilla `Bkg` and draws its own `AzuEPI_PlayerBkg` (1046 wide,
anchored `a[(-0.8,0)..(1,1)]` so it reaches 456 units LEFT of the crafting root) over the pair. By the
time it copies, that background is already ours — so the copy wears `VikingOS_Panel` while being a
*different* `Image`. `IsPanelBackground` tested the swap ledger and the `woodpanel*` name; a copy answers
to neither.

Fix: a copy of one of our own sprites IS a panel background, and `Apply` now adopts copies into the ledger
so `Restore()` puts them back too — otherwise turning the theme off left that one panel black. Confirmed
in game: `5 background(s) -> 3 cluster(s) -> 3 frame(s)`, `USED AzuEPI_PlayerBkg`, the new
`frame 1: x1045 y313 w1431 h929` wrapping character preview and crafting as one box.

### 0.6.6 — the F10 trap, a regression the 0.6.5 keystroke fix caused

Fixing `HasTextFocus` made it, for the first time, actually return `true` — and
`LayoutEditor.TypingSomewhere()` stands the editor down whenever anything has text focus. So clicking into
the layout menu's **own** search box disabled the only key that closes the editor: *"i entered edit mode
and couldnt get out / f10 let me in but not out"*. The editor's own field is excluded from that gate now,
and any MouseDown outside the menu calls `GUI.FocusControl(null)`.

### 0.6.5 — the two bugs the multiplayer pass exposed

**The frame was being CLAMPED into the panel.** `ClampToScreen` existed so a rail against a screen edge
would not be drawn off it; what it did was move the rail *inwards*:

```
cluster 1: x1733 y-15 w787 h200      <- the panel, 15px above the screen top
frame   1: x1715 y12  w823 h191      <- clamped: top rail drawn 45px INSIDE the panel
```

Clamping is gone. A frame is exactly `panel ± Band`. Push a panel off screen and half its frame goes with
it, which is what a window running off an edge should look like.

**The keystroke leak** — see the `GetNameOfFocusedControl` standing rule above.

### 0.6.4 — transcript, theme master switch, hard version gate

`Chat/ChatRelay.cs`: a transcript at `config/VikingOS/Chats/chat-YYYY-MM-DD.log`, plus `outbox.txt` — any
line written there is broadcast as a shout and the file resets to its stub. That is what made a one-person
MP test possible. Hooked at `HandleRoutedRPC` **and** `RouteRPC`, deduped on `m_msgID`. Do not also log a
broadcast by hand: target 0 is handled locally as well as sent, which logged every server line twice.

`Gold Theme` (local, default true) became the master for everything painted onto Valheim's own UI, with
the panel re-skin and the gilt frames under it. Off = vanilla-looking game with chat, emoji, sharing and
the layout editor intact.

**Small boxes stopped moving the frame.** The weight/armour roundels are backgrounds anchored OUTSIDE
their panel (`Armor` at `a[(1,0.5)] pos(32,72)`), so counting them stretched the frame ~70px past the
panel on one side only. Anything under `MinFrameSide` is ignored outright.

### 0.6.3 — the coverage gate

A gilt frame drawn around a region ~40% open world. **Proximity merging is TRANSITIVE, and that is the
bug**: a narrow strip near two panels bridged them, and the union of A and C is a rectangle neither fills.
A merge must now earn its place — the boxes inside a frame must cover `MinCoverage` of it. Overlapping
boxes always merge, because two frames cannot be drawn through one another and read as two windows.
Merging is greedy **best-pair-first**, because the coverage gate makes the result order-dependent.

Also: **Deselect** (button, or a click on empty screen, both through `LayoutEditor.ClearMenuSelection()`),
and the server's `Enable VikingOS Chat` master switch — a **latch**, not a poll, read once at
`Player.SetLocalPlayer` on a client and at plugin `Awake` on a dedicated server. It cannot flip live by
design: half the overhaul is installed at `Chat.Awake` and at IL level when the plugin loads. Two things
it does not switch off, because neither reaches another player — the shout-capitalisation transpiler (it
*deletes* vanilla's case-forcing calls; there is no instruction to put back) and `Chat Text Size`.

### 0.6.2 — the border rework

*"Borders need to be dynamic, totally miss matched."* Frames are built from
`PanelTheme.CollectBackgrounds` — the background Images themselves, the same set the theme re-skins — so
they line up **by construction** and frame and fill can never disagree. Only the transform list is cached
(0.25s, plus an immediate rescan on a dead entry); every rect is read fresh from `GetWorldCorners` each
frame, which is what makes a customised layout keep its frame.

### 0.6.1 — the five SP #3 reports

Clustered frames (the union was a frame around the monitor); clock and weight meter measure themselves
and gained resize grips; the **Share Item box** docked to the character column, because vanilla's
ten-second chat hide-timer made the chat-docked strip unusable with the inventory open; `TrackChromeClick`
so the ☺ Emoji button stops closing the window it lives in; and list selection became a **pin** — solid
outline, halo for 4s, top priority in the mouse pick, owns the arrow keys. Deliberate asymmetry: the
wheel resolves **hover-first** (a pointing gesture), the keyboard resolves **pin-first** (the keys are not
aimed at anything).

---

## The rename (0.6.0) — still the thing to be careful around

Everything the player sees or types is **VikingOS**. **BarrkUI** (layout engine) and **BarrkChat** (chat)
survive as internal component names only.

| Was | Now |
|---|---|
| `BarrkUI.dll` | `VikingOS.dll` |
| `wubarrk.BarrkUI` (GUID + ConfigSync id) | `wubarrk.VikingOS` |
| `wubarrk.BarrkUI.cfg` | `wubarrk.VikingOS.cfg` |
| `config/BarrkUI/` | `config/VikingOS/` |
| `barrkui_debug/layout/dumpui/emotes/emotereload` | `vikingos_*` (no aliases kept) |
| `BarrkUI_ChatItem`, `BarrkUI_Emote`, `barrkui_emotecatalogue` | `VikingOS_*` / `vikingos_*` |
| `BarrkUI_LayoutEditor/LayoutMenu/ChatOverhaulWindow` | `VikingOS_*` |
| `BarrkUI_Panel/Badge/Emotes/ItemIcons` (Unity objects) | `VikingOS_*` |
| `BarrkUI_item:` (TMP link id) | `VikingOS_item:` |

**C# namespaces stay `BarrkUI.*`, and `RootNamespace` in the csproj stays `BarrkUI` — that one is
load-bearing.** An EmbeddedResource's logical name is `$(RootNamespace).$(RelativePath)`, so the ~3,800
emoji are baked in as `BarrkUI.EmojiAssets.*` and `EmoteSources` looks them up by that literal prefix.
Changing it without changing those constants in the same commit yields a **silently empty emoji library**.
A guard in `EmoteSources.AddEmbedded` now turns that into a loud `Diagnostics.Health` failure.

### Four couplings that must move together

1. `RootNamespace` ↔ `EmoteSources` resource prefixes. *(Guarded.)*
2. Unity object names ↔ `LayoutTarget.ObjectPrefix` — otherwise our own overlay objects appear in the
   player's element list. **One shared const.**
3. `LayoutMenu` control names ↔ its focus test — if they drift, edit-mode's single-key shortcuts fire
   while you are typing in the menu. **One shared const (`ControlPrefix`).**
4. Plugin GUID ↔ ConfigSync id — **derived from `Plugin.PluginGUID`/`PluginName`, never retyped.**

`ModPaths.MigrateLegacyNames` runs at the very top of `Plugin.Awake`, **before** `ConfigManager.Init`, and
moves the old cfg and config folder. If the cfg moved it returns true and Awake calls `Config.Reload()` —
**required**, because BepInEx built the ConfigFile around the new path before Awake ran and would
otherwise bind every setting to its default and overwrite the rescued file. One-way and non-destructive;
an existing VikingOS-named file always wins. Safe to delete once no machine has BarrkUI-named config.

---

## Run sheets

### SP (reuse for #5)

**Confirm the build first:** the log says `VikingOS v<version> loaded successfully` and the F10 menu title
matches.

1. Open the inventory. **Every gilt frame lines up with the black panel box it wraps** — nothing cut
   through, roundels inside, and **no frame with the world showing through the middle**. Open a chest and
   a crafting station and check again. If wrong: `vikingos_debug on`, open the inventory, read the trace —
   `PanelFrame` prints every cluster rect and its coverage, and `DescribeBackgrounds` prints what is
   actually being drawn under each panel root.
2. **F10, move and resize a panel.** Its frame must follow, live, and still fit after a relog.
3. **F10 with the search box focused, then F10 again** — it must let you out. Type a word with an M in it
   first; the map must not open.
4. **Share Item box beside the character panel.** Drop an item on it: item **stays in the inventory**,
   chat line shows the icon inline, hover card opens, a long name **wraps** instead of clipping.
   Then **drag it by its title row** (the three gold dots) — it must follow the cursor, stay put after
   closing and reopening the inventory, survive a relog, and hold its place at another resolution. It must
   NOT re-dock to the character panel once moved, and a drag must never start while an item is in hand.
   Dropping an item on the moved box still shares it.
5. Chat: the strip is **Shout + Emoji only** and is gone while the inventory is open. Drag the gold frame
   (window stays up, input refocuses), corner grip resize, then **click ☺ Emoji — chat must not close**.
6. Clock and weight meter: drag the gold corner grip on each — resizes, text grows with it, survives a
   relog.
7. F10 → search a hidden element → click the row: outline stays, halo pulses, arrow keys move it, and it
   drags **where it stands**. Then **Deselect**, and separately **click empty screen** — outline, grips
   and arrow-key aim all let go.
8. Theme master switch off: stock-looking Valheim, chat/emoji/sharing/layout editor all still working.
9. Watch: frame time with the inventory open (PanelFrame rescans the panel tree 4× a second), first-share
   hitch.
10. **Presets (0.8.0, untested).** Move three things. F10 → type a name → **Save**. Move them somewhere
    else, then **Load** — all three return AND the clock/weight/share box return with them. Now save a
    SECOND preset with only one thing moved, load it, and check the other two went back to default: a
    preset is a complete screen, so anything it does not name must reset. Check `config/VikingOS/presets/`
    holds readable JSON and that `layout.backup.json` was written by the load. Then ◀ ▶ through the list,
    and **Delete**.
11. **Whisper commands (0.8.0, untested).** Solo, `/w` and `/r` have nobody to talk to, so what SP can
    prove is only that they do not break chat: `/w` with no name prints the usage line, `/r` with no
    history says so, and an ordinary chat message still sends. Check the Whisper button opens a list that
    says "nobody else is on this server", and that clicking the chat strip's new buttons does NOT close the
    chat window (the 0.6.1 defect — every new control had to be added to `OverOwnChrome`).

### MP (both ends on the same version — it will not connect otherwise)

- Messages out and back, both directions. `vikingos_debug` on each client prints `chat : on`.
- Set `Enable VikingOS Chat = false` in the **server's** `wubarrk.VikingOS.cfg`, **restart the server**,
  rejoin: `chat : off (server switched it off)`, no VikingOS strip, no emoji picker, no share box, a share
  link arrives as plain text, Always Shout does nothing. Set it back, restart, rejoin: everything returns.
- **Whisper (0.8.0, untested).** `/w <name> hi` arrives on the other client only, in violet, and does NOT
  appear in anyone else's window or in `Chats/chat-*.log`. `/r` answers it. The Reply button shows the
  right name. A name with a space in it resolves (longest match wins).

- **⚠️ TRADING (0.8.0, wholly untested, and the one that can destroy items).** Two clients, both 0.8.0,
  server wired to 0.8.0. **THERE IS NO SECOND CLIENT — see the test problem above. This sheet is written
  for the day there is one; until then `vikingos_tradetest` covers steps 4, 7, 8 and 9 solo and nothing
  covers 1, 2, 3, 5 or 6.** Work through these in order and stop at the first failure:
  1. `/trade <name>` and the Trade button both raise a prompt on the other client. Decline works.
  2. Accept → both get the window. Drag items onto your half; they appear on the partner's right-hand
     column. Remove one with ×.
  3. Confirm on one side, then have the OTHER side change their offer — **both confirmations must clear.**
  4. Both confirm → items swap. Check quality, durability and crafter name survive, and that a stack
     arrives as the right count.
  5. **Full inventory:** the trade must be refused before anything leaves either pack, not half-completed.
  6. **The heartbeat.** Alt-F4 one client with the window open and nothing confirmed. Within ~6s the
     survivor's trade must end itself saying the partner disconnected, with **both inventories untouched**.
     Repeat with one side confirmed. This is the defence that should catch almost every real drop.
  7. **The disconnect tests that get past it — the whole reason the escrow exists.** Alt-F4 one client
     between the two confirmations and the deposit: the other side must not be left short. Then alt-F4 one
     client immediately AFTER both confirm, and log back in — the goods must arrive on login. Inspect
     `config/VikingOS/trades.json` on the server between each step; it holds the pending records and must
     be EMPTY once both sides have acknowledged.
  8. **The dupe test, and do this one properly.** Complete a trade, then check the client's
     `config/VikingOS/trade-inbox.json` names the delivery. Now stop the server, hand-edit `trades.json` to
     set that record's `collected` back to `false`, restart, and rejoin: the delivery is re-sent and the
     client must **acknowledge it without adding anything** (trace line: "was already applied"). The record
     then clears. If items appear a second time, the ledger is not working and nothing else should ship.
  9. Start a trade and have one player simply walk away without confirming: after 90s the depositor's
     goods are returned via the same claim path (log line on the server, items on next login).

- Then the carried-over list: server `emotes/` sync, oversized-GIF transcode, `vikingos_emotereload`
  admin/non-admin, cached emotes on rejoin, KG Marketplace trades with KG Chat dead, a share between two
  clients showing icon+card on the receiver.
