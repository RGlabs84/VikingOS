# HANDOFF — VikingOS


## 2027-01-01 (newest, read this first): 0.14.1, a living menu, PUBLISHED on all three

- **What it is:** `Menu/MenuLiveScene.cs`: a menu pack's scene.json may hold `ground`, `props`, `birds`, `viking`, `view` (API.md section 5). First user: the New Dawn pack's sunrise. Trees and rocks load by name because the plugin's Awake calls `SoftReferenceableAssets.Runtime.MakeAllAssetsLoadable()` before Valheim's asset loader starts (only for a player whose pack has a scene); the ids come from `SoftRef/manifest_extended`.
- **Zip:** sha256 `572a4d7b3c4bde40a97480288e55d2b9f72b8f71a8f553779eec293831d1e31d`, 13 entries; plugin DLL `ef830931e0b01102478369b59d8b9502cb69c6809189a0bfb695a448c47ceb21`, patcher `f1ab7243...` (0.14.0's, source unchanged). Commit 34a8865, tag v0.14.1.
- **Seen on this DLL:** the New Dawn scene in the real game, 1920 x 1080 on an invisible screen: 1,778 props, 6 birds, 60 pictures a second, 0 error lines, the main menu and the new-character screen. Build 0 warnings.
- **Owner's word:** "all exception, get this published with just a updated changelog and whats new". So NOT ASSESSED: reference check, menu pack test, translations, server smoke, client autotest, two players, clean install, old saves, design check, and the store pictures had no review page. **Above all not seen: the player's own Viking** (the look is written on a server's save and read at the next start): nobody has joined a server with it yet.
- The picture rig `tools/menu-look/` is local only (absolute paths), kept out of git by .git/info/exclude.

## 2026-12-26: 0.14.0, a menu that changes (from the Linux laptop)

- **What it is:** menu packs with up to several scenes (one drawn at each start), a film as the background (`backgroundVideo`, .webm), the pack's own pictures in one bundle (`sceneTextures`, `sceneValues`), `sceneOcclusion`, `skipIntro` (straight to the menu; Valheim plays its intro at EVERY start otherwise, and `TryPlayIntroCinematic` is inlined by Mono, so the skip sits in the SetupGui finalizer), and `Menu/EarlyLanguage.cs` (mods load on a Valheim that has no language stored). API.md has the fields. No new server setting; the handshake is exact, so server and players update together.
- **Zip:** `HexiumDist/VikingOS-v0.14.0.zip`, sha256 `2905420e4300d2b5b2a855ffac6e678bc64ad8910d6f3c77b214d464a539d7f6`, 13 entries stamped 08:44:28; plugin DLL `86d6f945778aefdccdfd3794dff62245ed5cdb5fca8d6e74746ea6fae8023c62`, patcher `f1ab7243...`.
- **Tests:** build 0 warnings; menu pack 57 of 57; reference check, slot map and the Start reader on this DLL; a client with a 51-mod pack on a Valheim that had never stored a language joined a dedicated server (0 error lines; before the fix 6 mods stopped and the server refused it). The menu's scenes, films and frame time were measured in the game on the build before (a37b8a5b): only the language helper was added after that.
- **NOT ASSESSED on this DLL:** the full client autotest and two-player phases (their rigs are Windows scripts), clean install through a mod manager, old saves.

## 2026-12-14: 0.13.1 PUBLISHED on all three (owner: "lets go fold that shit and pub it")

- **Zip:** `HexiumDist/VikingOS-v0.13.1.zip`, 6,794,583 bytes, sha256 `614e8d3a2d02a29def0fe882ba2c7c6c8c7e975aa79eeaf738e3101aeae928bd`, 13 entries stamped 13:04:06; plugin DLL `f010c72b8175b85fdc3adcf3959437bd6e29c6ceabcf154099d78c370715a4ce`, patcher `c5540fbe...` (unchanged since 0.13.0).
- **Tests on this DLL:** build 0 warnings; refcheck client, patcher and server OK; translations 32848 of 32848, patch list 38 of 38, SlotMap 10052 of 10052, menu pack 43 of 43, Start reader and guard 44 of 44; server smoke 13 of 13; join test 20 of 21 (the join passed, FastLink absent; the fail was Steam's index catching up after a restore); menu phase SJ 22 of 27 (5 fails: the test's wrong token, Start did read "Start Game"; fixed, not rerun); upgrade 0.13.0 -> 0.13.1 8 of 8 (first ever for VikingOS; its Cecil read fixed).
- **Waived by the owner ("this needs to stop, we just tested it"), NOT ASSESSED on this DLL:** the full client autotest (4, 4b), the other two-player phases (11), clean install (9), old saves (10). Design check: 66 pass, 0 broken, 0 missing, 3 not assessed of 69, most passes resting on 0.13.0's runs.
- **Release review page (all three picked):** the new NEW IN picture and the ten carried ones approved, store description B (210 characters).
- **Publish:** P1 master 8872181 -> 7ad9e18 and tag v0.13.1 pushed from the side worktree (`git push origin HEAD:master`; the main checkout not touched). P2 shots live 11 of 11. P3 manifest success (README validator 500 as always; rendered 45 of 45 pictures). P4 Thunderstore and Hexium SUBMITTED. P5 GitHub release. P6 Thunderstore 13 of 13 (whole zip), GitHub 13 of 13, Hexium 12 of 13 (manifest.json). P7 both APIs list 0.13.1. P8 Discord: not asked.
- **The owner's main checkout** is behind: `git pull` there (its untracked `evidence\` is not touched). 0.13.1's zip is also in `BarrkUI\HexiumDist\`; a copy of this worktree's `evidence\` (chain 20261214-124421, design check) is in `%USERPROFILE%\valheim-testbed\release-evidence\VikingOS-0.13.1\`.

## 2026-12-14 (newest, read this first): 0.13.1 started, the Start button joins your server; NOT published, NOT seen in game

- **Owner:** "use the azulink for the start button", then "Take over Start" (VikingOS joins itself, not through FastLink) and "support fastlink \"style\" (ie existing) files".
- **How it joins:** reads `BepInEx/config/Azumatt.FastLink_servers.yml` with its own small reader (no YAML library shipped; tools/fastlink-test holds it against YamlDotNet), then Valheim's invite path (`ProceedJoinRequest`): character screen, `JoinServer`. The password is set in `FejdStartup.ServerPassword` only for the length of `ZNet.RPC_ClientHandshake` of that exact server, and not again after the server refused it. FastLink's example entries are never joined. FastLink's join queue (`joindelay`) and mod warnings are not reproduced.
- **The start-screen lock-up:** FastLink's `ServerTooltip.Build` reads `definition.password.Length`; a blank `password:` line gives null. The throw skips every later `SetupGui` postfix and ends `FejdStartup.Start`, so `ZSteamMatchmaking` is never initialised and `SteamworksMatchmaking.Tick` throws every frame (rig run 20261214-120744: 8,632). VikingOS's menu pack and password check are now finalizers, and a FastLink error stops at `SetupGui` (Menu/StartScreenGuard.cs). Not seen in game.
- **The owner's four answers (2026-12-14, review page):** always (setting to turn off), several servers = Valheim's, an "Other Worlds" button, "Join <server name>". Built in Menu/StartButtons.cs; the words in all ten languages.
- **The join test:** `tools/vos-autotest/run-mp.ps1 -JoinOnly` (screen, the owner's go): a password-protected dedicated server, a mock FastLink file, FastLink not installed; wrong password, Valheim's box, right password, into the world. Not run yet.
- **The join test ran once (12:46):** 22 of 23; the join itself passed end to end without FastLink. The fail: `JoinServer` added the test server to the owner's real Steam Cloud recent list (and dropped the oldest of 11). Put back from `serverlist_local`, SHA-256 equal to before; the driver now sets `DontSaveServerList` first (libs-Tools client test driver facts).
- **Worktree builds:** the projects and rigs now find libs-Tools four folders up from `.claude/worktrees/<name>` (no junction; libs-Tools/BUILD-GATE-AND-WORKTREE-FACTS.md).
- **Open:** four answers on the review page (STATUS checkpoint has the link), and everything they decide. See STATUS.

## 2026-12-14 (newest, read this first): 0.13.0 PUBLISHED on all three (owner: "skip and publish", the upgrade test skipped)

- **Zip:** `HexiumDist/VikingOS-v0.13.0.zip`, 6,782,730 bytes, sha256 `a2b5a1ee8cff2f7b5f3baf89b3a914af88e22c89819bd8116757f71ed4d211f7`, 13 entries:
  the plugin DLL `4ee7e570fdc86d50a548bbdebde08b109d778ddfc9606c13b4ac8d25aa1ad13c` (the one every 0.13.0 test ran on), its PDB, the
  boot-splash patcher `patchers/VikingOS.Splash.dll` `c5540fbec6056ee06ae4e285323e6e507a7f0a4b52edc8cf21fac668674fe84a` with its PDB, and the
  example menu pack `plugins/MenuPack-Example/` (4 files). Description: the owner's pick C (227 characters).
- **Tests:** step 8 run 20261214-054403 (522 pass, 0 fail of 525, skips covered), Run A run 20261214-060729 (69 pass, 0 fail of 70, quest
  mod 0.1.0, -ApiTest, the example scene), step 6 smoke 13 of 13; carried by the retest rule: step 9 (52 of 52, 7dd29e9c), 8c (34 of 34,
  bb858421), 8d's Backpacks checks (fc75bcbb). Design check: 62 pass, 0 broken, 0 missing, 1 not assessed (D3.1, by the owner's decision)
  of 63. The upgrade test (0.12.0 -> 0.13.0, no screen) was NOT run: the owner said skip.
- **The patcher was rebuilt at the fold** to take this machine's home path out of its DLL and PDB (PathMap over the repository, SourceLink
  off). No screen run saw c5540fbe itself; its IL equals the tested 92aa0291's but for two static data blobs' file offsets (8 of 5,273 lines).
- **P1** master fast-forwarded c429730 -> 8872181 (95 commits, by ref, no checkout touched), annotated tag `v0.13.0` on 8872181, both pushed.
  **P2** shots live PASS 10 of 10. **P3** manifest validator success (README validator 500, as always). **P4** Thunderstore SUBMITTED
  `Wubarrk-VikingOS-0.13.0`, Hexium SUBMITTED (upload id 2221), the same zip. **P5** GitHub release `v0.13.0` "VikingOS 0.13.0 - shout unseen,
  your server's menu", the zip the only asset. **P6** served back: Thunderstore 13 of 13 identical (the whole zip), GitHub 13 of 13 (the
  whole zip), Hexium 12 of 13 (`manifest.json` rewritten, expected); DLL 4ee7e570 in all three. **P7** Thunderstore lists 0.13.0 (latest,
  version endpoint 200); Hexium's catalogue did NOT list it right after the submit (its CDN serves it; the known lag): check again.
  **P8** (Discord) not done, not asked.
- **Shipped as is, not fixable in this version:** the CHANGELOG in the zip heads its section `## [0.13.0] — unreleased` (the heading was
  not dated before the fold). The GitHub release's notes are the section without the heading. Date it in the next version.
- **Cleaned up the same day (the owner: "Clean up"):** `BarrkUI` is on master, every text file CRLF; the four worktrees are removed after
  their evidence and the 0.13.0 zip were copied into `BarrkUI\evidence` and `BarrkUI\HexiumDist` (STATUS's checkpoint has the detail). The
  evidence paths above that start `BarrkUI-wt\evidence\` are now `BarrkUI\evidence\`. The next version's to-do list is in STATUS.md.
## 2026-12-11 (newest, read this first): 0.12.0 built and played in the rig; NOT committed, NOT folded, NOT published

- **Branch** `feat/wings-slot-hide-helm-preview` (off `fix/hall-dialogs-chat-arrow-slots`), nothing committed. Version 0.12.0 (`BarrkUI.csproj`, `Plugin.cs`, `HexiumDist/manifest.json`).
- **Owner's asks, all in:** a Wings slot (`ModAdapters.BindWings`, key `wov.wings`); a one-click helm hide, the eye on the Helm socket (`HallOfArmsPanel.BuildEye`, `Wardrobe.ToggleHelm`);
  the Hall's extended layout with the live preview and the runes but no HALL OF ARMS title as the default (new `ArmsPreset.Preview`; every profile moves to it ONCE, config `Preview Arrangement Applied`);
  a Guilds / Groups chat lock on the chat bar (`Chat/ChannelLock.cs`, the mods' own `/g` `/p` mode, facts in `libs-Tools/GUILDS-GROUPS-CHAT-LOCK-FACTS.md`).
- **Verdicts on this tree:** build 0 warnings 0 errors (plugin and driver); `slotmap-test` PASS 10262 of 10262 (with new Preview rules); translations PASS 0 failed of 30551;
  server smoke PASS 0 failed of 12; client autotest run `20261211-064116` (1920x1080, Wings 2.3.0, Groups 1.2.12 and Guilds 1.1.14 in the private pack):
  **NOT ASSESSED: 366 pass, 0 fail, 1 skipped of 367** (the skip is the same as ever: quest windows need VALtimaOnline, and a two-player trade). New phase V passed 16 of 16.
- **NOT tested:** clicking the Lock button while really in a guild or group (the rig character is in neither, so it was seen greyed out only); the wings' own flight and the
  `WingsSlot` rule with a cape (only "both worn, each in its own slot"); a second client; the Preview figure at other resolutions (1280x720 not run); the Leather look; old saves; clean install of a fold.
- **Looks to judge (owner):** `runs\20261211-064116\img` V1-preview, V2-helmet-hidden, V3-wings-and-cape, G-uobody (title gone), C1-chat (Lock button). In V1 the HUD clock and compass overlap the panel's top row in the rig's inventory view (they did before too; F10 moves them).
- **Next:** owner looks at the shots; then commit, fold (`fold-packages.py`, forge `README.src.md` with `--check-badges`), publish only on the owner's word. A guild/group lock click test would need a stand-in guild (TerroritySmellatory `tests\autotest-win\src\Multiplayer.cs` has one).
- **Review round 1 (2026-12-11), read back from the page's saved verdicts: 6 of 6 saved, 3 approved, 3 to change, 0 open.** Approved: the chat Lock button, the UO Body
  title gone, Compact unchanged. To change (the same note on all three): "move the clock and compass out of the way, default them to the bottom side-by-side in right
  corner". Done: `LayoutDefaults.Arrange` now puts the compass at the right margin and the clock a gutter to its left, bottoms level, a margin above the bottom edge
  (anchors unchanged, so no saved screen moves). It reaches fresh profiles only (an arranged profile keeps its places; F10 "Default arrangement" applies it).
  New rig check (phase V) passed: clock [171x71] beside compass [245x92], bottom right, bottoms level. Client run `20261211-081047`: NOT ASSESSED, 369 pass, 0 fail, 1 skipped of 370.
- **Review round 2, read back: 3 of 3 saved, 3 approved, 0 open.** With round 1, all six shots are approved. The owner then asked that the clock and compass default to the bottom
  right "for everyone from now on": done as a ONE-TIME move for every profile (`LayoutDefaults.ApplyCornerIfDue`, recorded in `Clock And Compass Corner Applied`; a fresh profile gets
  it through `Arrange`). The weight meter is not moved. Rig phase V proves it: a profile with the old top positions is moved and recorded, and a clock the player then moves stays.
  First run of that test FAILED (a per-session guard of mine blocked it; fixed). Final client run `20261211-083506`: NOT ASSESSED, 373 pass, 0 fail, 1 skipped of 374 (the quest-window skip);
  server smoke PASS 0 failed of 12; build 0 warnings 0 errors. The chat window's default place is near that corner too: they sit under it while the chat shows.
- **Owner decisions after the gate status (2026-12-11):** leftovers accepted (step 6 PASS). Manifest description = draft A (246 chars); website = https://wubarrk.rossgilsonlabs.dev (answers, HTTP 200),
  also in the README footer; README pictures = REUSE the approved shots (NOT built yet: needs the final DLL's frames at README sizes, the v4 conversion and `shots.json`, then a fresh review page).
  **Icon:** drawn on the local 4070 (24 takes of scenes in the Noodles and StackIT style; an earlier sticker batch was stopped by the owner); read back from the page: 1 picked
  (`b05-office-s11`), 0 to change, 0 rejected, 23 open of 24. Kept in `Art/concepts/package-icon/` with its record and `PICKS.md`; `HexiumDist/icon.png` is that picture at 256x256. NOT committed.
  The Alice/Wonderland session is testing bag growth 4 to 6 to 9 rows with gear worn on 0.11.4 and 0.12.0 and will send the result (it fills the "worn gear" gap above).
- **Owner's ruling, 2026-12-11 ("mark the valtima stuff pass"):** the ONE skipped check of the client autotest (the quest windows' rules, which need VALtimaOnline, and a
  trade between two players: "not opened by this rig") is accepted. Step 4 is recorded as PASS BY THE OWNER'S RULING with the count kept in view: **373 pass, 0 fail, 1 skipped of 374**,
  the skip not run and not claimed as passed. It covers that skip only: step 11 (the two-player test for the hidden helmet) is not covered by it.
- **Step 7b, 2026-12-11: PASS, 5 of 5.** Description 246 of 250 (draft A, covers what is new); version 0.12.0 matches in 3 places and is unspent on both stores (Thunderstore `.../0.12.0/` 404;
  Hexium's 10 versions do not list it; both stores' latest is 0.11.4); website https://wubarrk.rossgilsonlabs.dev answers 200; both pinned dependencies are the latest on BOTH stores
  (BepInExPack_Valheim 5.4.2360, JsonDotNET 13.0.4); `icon.png` 256x256.
- **Worn gear and bag growth, measured by the Alice/Wonderland session on THIS DLL (7e71d8a7..., run 20261211-095232, windowless, real graphics): PASS 9 of 9.** Helmet, chest, legs and cape worn in the slot
  rows (y = 4 with a 4-row bag); growing 4 -> 6 moved all four down by exactly 2, still equipped, the same item objects; 6 -> 9, then the server setting lowered to 4 (bag stays 9), then save and load, then
  everything taken off: 13 of 13 items each time, each in its own cell. NOT covered: Wings, Jewelcrafting or backpack slots, arrows, a death with gear worn, a shrinking bag. (Their report, not re-run here.)
- **Step 11 (two-player), 2026-12-11: PASS, 18 of 18** (16 checks plus the 2 safety checks; run `autotest-vikingos-mp\runs\20261211-101023`, 121 s, `heavy.ps1 12G vikingos-mp`). Rig: `tools/vos-autotest/run-mp.ps1` + `src/Multiplayer.cs`
  (written for this release from Njord's two-party rig; a hidden dedicated server plays the second party and reads the copy of the client's Player ZDO that other players receive). Server and client both ran DLL `7e71d8a7...`.
  The server's own log: bronze helmet 1813259955 -> **0** after one click on the eye -> 1813259955 after the second, tunic 1842977441 unchanged throughout. NOT covered: two real clients at once,
  a second human's eyes, the Wings slot (the server has no Wings mod), the chat Lock and the Preview layout (client-only). Registry and the 333 real game-data files unchanged.
- **Owner's rulings, 2026-12-11 ("its 11, then 8, then done"):** steps 4b, 5, 9 and 10 are WAIVED by the owner: not run, not claimed as passed. Step 4 carries the owner's ruling on its one skipped check (above).
- **Step 8 in progress:** README source is v4 (`<!-- README schema v4 -->`, 9 `{{shot}}` tokens; NEW IN is four paragraphs each beside its picture; the quest windows are no longer named as VikingOS windows, per the owner's "trim" answer).
  `screenshots/` holds the nine pictures (cropped and scaled from client run `20261211-100411`, 1,270 KiB) and `shots.json` (hashes recorded: 9 recorded, 0 refused). **Forge: shots PASS offline 9 of 9, shot build match 9 of 9;
  frames and addresses NOT ASSESSED** (frames until the owner's Approve; addresses until the tag exists, `--check-shots-live`). Attestation `names: "none"` rests on the owner's ruling that the rig's made-up character name
  (Hallwarden) is not a name in the rule's sense: it shows in the hero and the trade picture. **Review page for the nine pictures is published; no verdicts yet.** Nothing of step 8 is committed (held until Approve).
- **README pictures APPROVED by the owner on the review page, 2026-12-11: 9 of 9 approved, 0 open.** Committed as `fbdb402`.
- **Step 8, the fold, 2026-12-11: PASS.** Forge with `--check-badges`: 32 badges checked live, shots PASS offline 9 of 9, shot build match 9 of 9 (frames and addresses NOT ASSESSED until the owner's tag and `--check-shots-live`).
  `python fold-packages.py` built **`HexiumDist/VikingOS-v0.12.0.zip`** (5,344,023 bytes, md5 24d3087da81a; manifest 0.12.0, website https://wubarrk.rossgilsonlabs.dev, description 246/250, 256x256 icon; 41 images = 32 badges + 9 shots;
  PDB id c2d26bc6... matches the DLL, no home path). **The zip's DLL sha256 is `7e71d8a74c34c681ddb42a7be3773b75a8539dea1a55b0204b9c4dad051459bd`, the DLL every test ran on.** The zip is NOT committed, tagged, pushed or uploaded.
- **SSRG v1.3 verdict for 0.12.0 as of this entry: no step failed. PASS on 1, 2, 2b, 2c, 3, 4 (owner's ruling on its one skip), 5b, 6, 7, 7b, 8, 11 = 12 of 16; WAIVED BY THE OWNER, not run: 4b, 5, 9, 10.**
  Publishing (P1 to P8) has NOT started: it needs the owner's word, in order: diff scan and commit, tag v0.12.0, push, `--check-shots-live`, the manifest through the store's validator, upload to both stores, the GitHub release, a download-back comparison.
- **Panel on a taller bag, seen by the Alice/Wonderland session (run 20261211-101225, 1920x1080, 6-row bag, VikingOS 0.12.0 DLL `7e71d8a7...`, pictures only, THEIR reading, slots empty):** the Preview panel and figure hang level with the
  bag's first row and look right; our frame fits round the taller chest window; the Share Item box docks right of the bag under the panel with a chest open and under the bag alone; the clock and compass sit bottom right, clear of the panel.
  This fills the "panel hung on a bag taller than 4 rows" gap for empty slots only (worn gear in a 6-row view was covered by their measured 9-of-9 test). Also seen, not ours: Corewood Fortified's large storage window hangs about 66 px off a 1080p screen at 9 rows.
- **PUBLISHED 2026-12-11, on the owner's word ("Make it public", "pubs to the 3, gh to release"): VikingOS 0.12.0 is live on all three.** The repo `RGlabs84/VikingOS` was PRIVATE, which would have broken the README pictures,
  so the owner chose to make it PUBLIC (history scanned first: 30 commits, no keys or tokens; ~10 lines naming a Linux home path; commit author emails). P1: annotated tag `v0.12.0` on `c429730`, `master` pushed as a fast-forward.
  P2 `--check-shots-live`: **PASS 9 of 9**. P3 manifest validator `success` (README validator 500, as always). P4: Thunderstore **SUBMITTED** (`Wubarrk-VikingOS-0.12.0`) and Hexium **SUBMITTED** (upload id 2221), the same zip,
  categories as 0.11.4's. P5: GitHub release `v0.12.0` "VikingOS 0.12.0 - your Viking, your wings", the zip the only asset (sha256 d34c06d7dd7c...). P6 served back: Thunderstore 7 of 7, GitHub 7 of 7, Hexium CDN 6 of 7
  (`manifest.json` rewritten, expected); DLL `7e71d8a74c34` in all three. P7: Thunderstore lists 0.12.0 (latest + version endpoint 200); **Hexium's package list did NOT yet list 0.12.0 right after the submit** (its CDN serves it; the known lag,
  0.11.4 took under an hour): check again. P8 (the Discord post) NOT done and not asked. The Blood Fury and New Dawn packs still pin the old VikingOS: their move is the owner's call.
- **Queue note:** build, driver, slotmap and smoke all ran through `heavy.ps1`; a wrapper of mine once mangled the cap argument (gate refused, nothing ran), so call the gate directly.

## 2026-12-07 afternoon (newest, read this first): 0.11.4 PUBLISHED on all three (owner: "fold it and pub to 3")

- **Released:** `HexiumDist\VikingOS-v0.11.4.zip` (7 files, sha256 7cb9d2ef...; DLL sha256 d5b96d16..., the build the tests ran on).
  Commit `5f9ba0c` "VikingOS 0.11.4 - the Compact Hall, arrow slots, ten languages" on `master` (pushed; it also carries the
  0.11.1-0.11.3 work that was published but never committed), annotated tag `v0.11.4`, GitHub release with the zip.
  The working tree is still on the branch `fix/hall-dialogs-chat-arrow-slots` at the same commit (no checkout, so file times stand).
- **Gate on the released build:** build 0 warnings 0 errors; translations checker PASS (0 failed of 29847); server smoke
  PASS (0 failed of 12); client autotest run 7 (`runs\20261207-090309`) **NOT ASSESSED: 349 pass, 0 fail, 1 skipped of 350**
  (the skip: quest windows, which need VALtimaOnline, and a two-player trade); fold with the PDB (`pdb_match`: match, no home
  path); forge PASS, 32 badges. NOT ASSESSED: reference check (no refcheck tool here), design check (no DESIGN.md), clean
  install of the zip in a fresh profile, old saves, a second client. Published on the owner's word with that verdict.
- **New this release for the package:** the studio PDB rule (csproj: Deterministic, PathMap for the project, `../libs-Tools`
  and the NuGet root, portable PDB, SourceLink off; PostBuild copies the PDB; `fold-packages.py` packs `plugins/VikingOS.pdb`
  and refuses a pair `pdb_match.py` fails) and a ServerSync credit in the README's Needs line.
- **Served back (2026-12-07, right after the uploads):** Thunderstore 7 of 7 files identical (listing "unreviewed", `latest`
  0.11.4), GitHub 7 of 7, Hexium CDN 6 of 7 (`manifest.json` rewritten, as always; upload id 2221). Hexium's API did not list 0.11.4 at first (404, `latest` 0.10.0-rc.4); **on the recheck the same day it listed 0.11.4** (`latest` 0.11.4, version endpoint 200, the page's install link 0.11.4). All three are live.
- **Not done:** the build is NOT in the Blood Fury Admin profile (needs the owner's go in plain words) and the Blood Fury
  modpack still pins the old VikingOS. A 0.11.3 client cannot join a 0.11.4 server: server and players update together.

## 2026-12-07 (newest, read this first): 0.11.4, the README, the full auto tester, the standards audit

- **Owner, in order:** "perform all tests with auto tester!", then "001 bump, readme v3.1 studio v2.1".
- **Version 0.11.4** in `BarrkUI.csproj`, `Plugin.PluginVersion` and `HexiumDist\manifest.json` (ThunderstoreDist stays frozen).
  A 0.11.4 client does not join a 0.11.3 server: server and players update together.
- **README (schema v3.1) and CHANGELOG done for 0.11.4.** `README.src.md` + `readme_gen.py` (a default or range written as a
  constant, as "Arrow Slots" is, is now looked up in `HallOfArms\Engine\*.cs`; `{{gen arrow_default}}`, `{{gen arrow_max}}`), forged
  to `HexiumDist\README.md`: forge PASS, 0 failed of 32 badges, one NEW IN ("THE COMPACT HALL · ARROW SLOTS"), both markers.
  CHANGELOG `[0.11.4] — 2026-12-07` rewritten complete. Not on the page on purpose: arrow slots beside BowsBeforeHoes' quiver
  (unconfirmed), `vikingos_slotstest` modes (CHANGELOG only).
- **The auto tester now covers what it skipped** (`tools\vos-autotest\src\Phases.cs`): K a chest open beside the Compact panel,
  P the Stats/Wardrobe/Loadouts pages and the Hall on its own (P; the driver sets `HallOfArmsWindow._open`), X an F10 move of
  the panel across an arrangement switch and a reset, Q worn gear (helmet, cape, Megingjord + Wishbone + Wisplight together,
  take-off) and Quick 1 eaten through `QuickSlots.Use`, Z a REAL bow shot (a Harmony prefix on `Player.SetControls` holds the
  attack button) with wood arrows in Arrows 1 and flint in the bag. **`tools\server-smoke.ps1` is new** (dedicated server,
  private copy, VikingOS + Newtonsoft.Json): `heavy.ps1 6G vikingos-server tools\server-smoke.ps1`. Still not automatable on
  one machine: two players at once; AzuEPI installed beside it.
- **"studio v2.1" read as the studio standards pack whose Brain is at v2.1** (`Desktop\Wubarrk-Studio-Standards-2026-12-04`):
  README schema v3.1 (done), Menus schema v2 and 9L localization (NOT done; measured only, read-only audit by a subagent,
  nothing run in game):
  - **Menus schema v2 (13 rules):** real `GUI.Window`s are Trade (2 of 13 meet), quest dialog and journal (5 of 13 each), the F10
    menu (4 of 13). What a player would notice: Trade and the F10 menu have no Esc and no Close button (and no `Menu.Show`
    gate, which only the quest windows and the Hall have, `QuestWindows.cs:551`); all four drag by the title band only; no
    IMGUI tooltips anywhere (`GUI.tooltip`: 0 hits); nothing closes the windows when the inventory or map opens or when another
    VikingOS window opens; no mouse-wheel gate; Trade's offer lists do not scroll; windows clamp at 28 px so they can sit almost
    off screen. Size: about 12 to 14 files, or a `NjordWindow`-style shared class.
  - **9L:** no localization layer at all (only the game's own `$item_` names go through `Localize`). About 350 to 420
    player-facing English strings (±20%, by grep and sampling; config names/descriptions stay English under 9L), in about 30
    source files; needs a loader, tokens, 10 JSON files, overrides folder, `check_translations.py`, English on the wire with a
    receive-side swap (trade reasons and whisper notices travel as text today), plurals, smoke and phase-L test additions.
    About 3,200 to 3,800 translated values.
  The owner then said: **"fix all, must be v3.1 2.1, its a standard for a reason, fan out for 4 sonnet subs ... you review as
  the code comes in, then queue a playtest."** So both are being done for 0.11.4.
- **DONE (2026-12-07): both standards are in the 0.11.4 tree.** Nothing committed, nothing deployed, nothing uploaded.
  - **9L:** `Localization\VosLocalization.cs` (Njord's no-Jotunn loader ported: `VosText.L / Count / En / FromWire / Language`),
    English compiled in from `Localization\English\English.*.cs` (**466 keys**: Common 3, Chat 79, Trade 65, Quests 67, Layout 120,
    Hud 28, Hall 104), ten embedded `Translations\<Language>\vikingos.json` (466 each; the nine are MACHINE translations by
    Sonnet subagents, labelled so in the README), overrides in `BepInEx\config\VikingOS\Translations\<Language>\*.json`,
    `TEMPLATE-English.json` written there, English on the wire (`vos_wire_*`, `VosText.FromWire`), `_one/_many` plurals.
    `python -I tools\check_translations.py`: **0 failed of 29847 checks, PASS** (stale if a key or a language file changes).
  - **Menus schema v2:** `UI\VosWindow.cs` (NjordWindow ported) + `UI\VosWindows.cs` (the registry: Esc closes the newest, the
    pause-menu and wheel gates, closes under the menu / map / inventory per window, one window per `group`; a window that
    `holds` something, the trade, is never closed by a newcomer: the newcomer is shut instead). Registered: LayoutMenu,
    LayoutPrompt, Trade, QuestDialog, QuestJournal, HallOfArms, and the three chat pickers (`group: "chat picker"`).
  - **F10 preset row** (`LayoutMenu.DrawPresetRows`): the four buttons go to two rows of two when their words do not fit
    (Russian "По умолчанию" was cut off at 1280 wide in run 5's screenshot). Built, not yet seen in game.
- **Verdicts on the 0.11.4 tree (2026-12-07):**
  - Build: 0 warnings, 0 errors (plugin 08:38, then the driver against it).
  - Translations checker: PASS, 0 failed of 29847. SlotMap offline test: PASS, 6662 of 6662 (SlotMap untouched since).
  - Server smoke (`tools\server-smoke.ps1`) on the final build (sha256 877cf052...): **PASS, 0 failed of 12 checks.**
  - **Client playtest run 6** (`autotest-vikingos\runs\20261207-084044`, the final build, same sha): **NOT ASSESSED: 339 pass,
    0 fail, 1 skipped of 340, 0 error lines.** The one skip is the quest windows (need VALtimaOnline) and a two-player trade,
    which this rig cannot open. What run 5 failed or skipped:
    1. Bow shot: PASS (wood 50 -> 49 from Arrows 1, flint in the bag untouched). Run 5's skip was the driver holding the
       button during the take-up animation (`Player.UpdateAttackBowDraw` keeps the draw timer at -1; the game wants a release).
    2. Input after the trade test: PASS, and NOT a mod bug. `WhyNoInput` showed the chat's own input focused for typing (the
       pickers hand the keyboard to the chat line), input claims [], text focus [], cursor claim only the chat window's.
    3. Chat strip in phase U: now an INFO line (not drawn with the inventory open).
    4. **Dropped without a line in run 6: the ten per-language "chat strip is no wider than the screen" checks** (the driver
       read the strip after F10 closed). They passed 10 of 10 in run 5 on the same strip code and the same translation files.
       The driver now reads the strip with edit mode on and prints SKIP if it is absent; built 0/0, NOT yet run.
    `img\L-Russian-f10.png`: the preset row is two rows of two and "По умолчанию" is whole.
- **Open, the owner's calls:** copying the tested build into the Blood Fury Admin profile (the permission layer refused once;
  needs the owner's go in plain words); native review of the nine machine translations; whether trade outcome lines show
  after the window closes; the quiver bar's first place on the owner's profile; the HUD clock and compass over the panel at
  1280x720; the Compact page covering the Close strip when the page drops below; fold and upload of 0.11.4 (not asked for).

## 2026-12-06 (newest, read this first): the owner's four reports from Blood Fury, built, NOT seen in game, NOT committed

- **Where the work is:** the Windows PC, `%USERPROFILE%\WubarrkCODING\ValheimMods\BarrkUI`, copied the same evening from TheWall's
  `ValheimMods\BarrkUI` in one paced robocopy (without `bin`, `obj`, `compat-against`, `HELPER`, the zips, the unpacked `-hexium`
  folders and `ThunderstoreDist` except its manifest). Branch **`fix/hall-dialogs-chat-arrow-slots`** off `master`; the earlier
  uncommitted 0.11.1-0.11.3 work is in the same working tree. Nothing committed, nothing written back to TheWall (the owner does that).
  The local libs-Tools mirror lacked `SharedNet\` and `SharedMedia\`; both were fetched from TheWall for the build.
- **The reports (owner, in chat, no screenshot), from the Gale profile "Blood Fury - Admin" on 0.11.3** (Arrangement = Grid,
  Look = Leather, UO Art Skin Mode = Off, Frame Style = Runic, Backpacks installed, no VALtimaOnline, AzuMiscPatches):
  1. "needs a way better extended inventory layout" and "it seems to always show UO". **Reading acted on:** not the UO art (none is
     loaded there: `uo-art skin: 0 role(s)`), but that all three arrangements are the same UO paperdoll and Look = Leather silently
     falls back to Norse, so no setting changes what you see. The owner confirmed this reading on 2026-12-07 ("yes it is"): the Compact arrangement is the answer to it.
  2. "the inventory stays stuck open when opening say skills or achievements".
  3. "the chat and chat box dont line up".
  4. "add 2 slots or configable amount of slots for arrows".
- **What was done:**
  - **Dialogs (2).** `HallOfArmsPanel.KeepBelowDialogs`: the panel was the LAST child of `Inventory_screen/root`, so it drew over
    Skills, Trophies, Achievements, the Compendium, variants and the split box; it now sits just under the first of them.
    `PanelTheme.Overlays` gained `m_achievementsPanel` (new in Valheim 1.0, never listed), so the inventory's IMGUI frames step
    aside for it and it is re-skinned like the other four.
  - **Chat (3).** `ChatOverhaulWindow.ReconcileChatWidth` spent its one-shot latch on a `LayoutEngine.Resize` the engine refuses
    until it has a baseline (three passes after the box is first ACTIVE). With no arrival shout (AzuMiscPatches turns it off) the
    box's first frame is the first Enter, so it never grew to its button bar. New `LayoutEngine.IsMeasured`; the reconcile, the
    placement sync and the deferred fit now wait for it. The saved `Chat_box/root` x = -15.5 with w = 0 was the fit's own pull-back
    at 1440p, not a drag.
  - **Arrow slots (4).** `HallOfArms\Engine\ArrowSlots.cs`: four Holder slots `arrows1..4` (rune ᚦ, Anatomy.Quiver, cells 12-15),
    all always registered, `Available` per the new setting **Arrow Slots** (0-4, default 2; section 10 now has 14 entries). Vanilla
    finds ammo by walking the whole inventory (`Inventory.GetAmmoItem`), so a slot cell is shot from; bag arrows are used FIRST
    unless a stack is equipped (vanilla order, left as is). `ArmsEngine.HolderFor`, `StrayReason`, `SweepStrays`;
    `vikingos_slotstest arrows` (24 checks).
  - **Compact arrangement (1).** `ArmsPreset.Compact` (added last in the enum), now the DEFAULT for a new config file (an existing
    cfg keeps its value). No figure: sockets of one bag pitch less a 2-unit seam, four to a column, columns grow with the slots
    (order: head..pack, satchel, every quiver/arrow slot, quick slots), a row of five small rune stones beneath, pages in a flyout
    beside the panel. Its own object `root/Hall of Arms Compact` (so its F10 place is apart from the figure panel's), built at
    scale 1, hung on the bag's right edge beyond the armour/weight roundels (`CompactSpot`; then the left edge; then the old
    centred rule). It re-docks when the bag moves by retiring and rebuilding the panel (`Redock`, at most 8 per opening).
    `SlotMap.Result` has `PanelW/PanelH/Figure/CellTop`; the three figure arrangements give the same boxes as before.
- **Verdicts.** Build: **PASS**, `heavy.ps1 4G vikingos-build`, 0 warnings, 0 errors; `bin\Release\net48\VikingOS.dll` =
  `HexiumDist\plugins\VikingOS.dll`, 6,397,440 bytes, md5 `98c74eeefd52518ffeb82bc42ec74af6` (the 20:30 rebuild with the three
  older fixes in; stale after any further build).
  SlotMap offline test: **PASS, 2812 of 2812 checks** (sizes 9/12/16/22/30 with and without the arrow holders, four arrangements,
  the three old ones bit-identical to HEAD's SlotMap). In game: **NOT ASSESSED, 0 of 4 fixes seen** (no client run: it needs the
  owner's go). `vikingos_slotstest`: NOT ASSESSED (0 run of its checks; it runs in game). Server smoke: NOT ASSESSED (no
  `tools\server-smoke.ps1` for this mod yet).
- **Version: still 0.11.3 everywhere** (csproj, Plugin, manifest), on purpose: the handshake needs client == server, so a 0.11.3
  build can be tried against a 0.11.3 server. A release of this is **0.11.4** (0.11.3 is published); the CHANGELOG already has a
  `[0.11.4] — not released yet` section. Before a fold: bump the three versions together, rewrite the README's Hall of Arms
  chapter in `README.src.md` (it still presents the figure as what you see; add Compact, Arrow Slots, "four arrangements") and
  forge it, and run the `mod-release` gate.
- **Open, for the owner:**
  1. Is the reading of "always shows UO" right?
  2. Compact hangs beyond the armour/weight roundels (a gutter of about 70 units), not flush to the wood. Flush would cover them;
     trying the bag's LEFT edge first is a two-line swap in `CompactSpot`.
  3. Should arrows in the arrow slots be shot before the bag's? (a postfix on `Inventory.GetAmmoItem`; it also changes which
     stack a turret loads.)
  4. After an F10 reset of the chat's size the box stays narrower than its bar until restart (the latch is keyed on bar width).
     Re-arming it makes the box grow again right after a reset.
  5. Look = Leather without VALtima's art still falls back to Norse without a word (unchanged).
- **Three older bugs found on the way, FIXED the same evening on the owner's word ("fix the 3 issues"), none seen in game:**
  - **An API slot took quick1's cell.** `SlotDef.PreferredCell` defaulted to -1, which `EnsureAssignments` read as "the last cell".
    Now `SlotDef.NoPreference` (int.MinValue) is the default and `SlotDef.PreferredCellFor(count)` is the one place the cell is
    worked out (ArmsEngine and SlotsTest both call it). Nothing is migrated: a character whose API slot already sits in the last
    cell keeps it. New self-test mode `vikingos_slotstest nopref` (6 checks, also in `all`), on a throwaway cell map
    (`SlotRegistry.OrderedWith`, so nothing is registered).
  - **An F10 offset went on twice when an object was replaced at the same path in the same frame.** `LayoutEngine.Capture` now
    drops a baseline measured on another object (and the applied flags), and `ApplyOne`, `ClampToScreen`, `FitOnScreen`, `Resize`
    and `IsMeasured` all ask `HasBaselineFor(entry, rt)`. The panel's one-empty-frame work-round (`Retire`, `RetireArrangement`)
    is STILL IN PLACE and masks this fix: to prove the engine fix, rebuild a moved panel in the same frame with the work-round
    bypassed. Left alone: `Entry.Cached` is not re-resolved by path while the old object is still alive (renamed or reparented).
  - **Elements under the 2nd and later "Messages" / "Menus" roots resolved against the first root** (`RootResolverFor`, deleted):
    `Walk` now carries the resolver of the root it started from. Ids are unchanged, so saved layouts keep their meaning; positions
    saved for elements under ClosedCaptions, Tutorial, JoinCodeOverlay, UnifiedPopup and ConnectionPanel can now be applied.
- **`tools\` is new** (`<Compile Remove="tools\**\*.cs" />` in the csproj): `tools\slotmap-test\` is the offline SlotMap test,
  run with `heavy.ps1 4G vikingos-slotmap-test dotnet run --project tools\slotmap-test\SlotMapTest.csproj -c Release`.
- **The client autotest exists now: `tools\vos-autotest\`** (driver `src\AutoTest.cs` + `src\Phases.cs`, `run-autotest.ps1`; copied from
  AwayFromHome's rig). Build the driver AFTER the plugin (`heavy.ps1 4G vikingos-autotest-build dotnet build
  tools\vos-autotest\VOSAutoTest.csproj -c Release`), run with `heavy.ps1 6G vikingos-client powershell -NoProfile -ExecutionPolicy
  Bypass -File tools\vos-autotest\run-autotest.ps1`, only on the owner's go. It takes about 2.5 minutes; private copy in
  `%USERPROFILE%\valheim-testbed\autotest-vikingos`. Phases: A boot, W world (the arrival shout suppressed), C chat box and bar,
  S `vikingos_slotstest all`, H Compact panel (+ hover text, share box, joined frame), D dialogs, R arrow slots (+ HUD quiver),
  G arrangements, B HUD bars dragged. The owner's own mouse reaches the game window during a run (run 1: a real drag moved the
  Share Item box and a HUD widget), so ask for hands off.
- **Run 1 (2026-12-06 20:39, DLL md5 `98c74eee…`): FAIL, 135 pass, 2 fail, 1 skipped of 138; 0 error lines; real saves and
  registry unchanged.** Passed: every dialog over the panel (4 of 4 + frames), all 21 arrow-slot checks, the arrangements,
  slotstest 62 of 63. The two fails: (1) slotstest "every slot with an explicit cell still has exactly that cell": the
  no-preference fix sent an API slot to the FIRST free cell, the helm's, because it sorts before the helm; fixed by
  `SlotRegistry.AssignAll` (slots that name a cell first, the rest after; engine and self-test both call it); (2) "first row level
  with the bag" was the driver's own mistake (it measured a third-row socket; the numbers show the top row level). The skip: the
  chat input never took focus (the game window was not in front); the chat phase now runs first and needs no focus. The
  screenshots showed what no check did: **the Share Item box was drawn on top of the Compact panel** (and the figure panel's top).
- **Added after run 1, built (DLL md5 `58bc3c25…`, 6,410,752 bytes, 21:03), NOT yet seen in game:**
  - **Share Item box:** `PanelFrame.TryJoinCompact` joins the Compact panel to the bag's cluster (one gold frame round bag, roundels
    and panel; switch `JoinCompactToBag`), `HallBoxes`/`HallShown`/`HallJoined`; `ChatOverhaulWindow.DockClearOfHall` (right, left,
    under the bag, nearest free spot). A box the player dragged (`Share Item Box X/Y` >= 0) is left where it is.
  - **Hover text (owner: "runes are nice and all, but sometimes is hard to figure what should go where"):**
    `HallOfArms\Engine\SlotHints.cs` has the words per slot key; `HallOfArmsPanel.HintEmptyCells` writes them onto the empty
    cell's own UITooltip in the `InventoryGrid.UpdateGui` postfix (the well's tooltip was always hidden under the cell).
  - **HUD (owner: "make the arrows and quick slots moveable ... like the compase and time are"):** `QuickBar.cs` rebuilt round one
    builder for two bars, `hudroot/Hall of Arms Pouch` (unchanged id, the owner's saved offset still applies) and the new
    `hudroot/Hall of Arms Quiver` (one cell per open arrow slot, gold rim on the stack in use, away at 0). Both drag directly while
    the cursor is free, through the layout engine's own offset (`LayoutEngine.Nudge` + `Commit`), with HudWidgets' gates and
    LayoutSnap. `QuickBar.TestDrag/TestCanGrab/TestRect` are for the driver. Open: the quiver has no saved place on the owner's
    profile, so it first shows at its default (192, -150), far from their pouch.
  - Verdicts for this build: build PASS (0 warnings, 0 errors), SlotMap test PASS 2812 of 2812, driver build PASS.
- **Run 2 (21:15, the `58bc3c25…` DLL): FAIL, 156 pass, 3 fail, 0 skipped of 159; 0 error lines; real saves and registry
  unchanged. All three fails are the DRIVER's, not the mod's.** New passes: slotstest 63 of 63, hover text on 12 of 12 empty
  slots, the Share Item box clear of the panel in all four arrangements (it docks under the bag at 1280x720), one frame round
  bag and Compact panel, the quiver following counts 0/2/4 and marking the stack in use, both HUD bars moving by exactly the
  dragged distance. The fails: (1, 2) the chat bar was never reconciled, because the bar is only drawn while the chat input
  has the FOCUS and the driver had only put the box up (the driver now opens chat the way Enter does: window on, input on,
  ActivateInputField; VikingOS's RefocusInput cannot do it for a hidden window); (3) "a press on the pouch can grab it" was
  false because the driver had dragged the pouch UNDER the Share Item box, where the press rightly belongs to the box (the
  driver now drags both bars to open ground and checks each). **So the chat fix is still NOT ASSESSED in game** (run 1's
  screenshot G-uobody did show a grown box and bar lined up, 1155 px at 720p, after a real key press of the owner's; that is
  an observation, not a check). Driver rebuilt (22f3ab10…); run 3 waits for the owner's go.
- **Run 3 (21:42, the same `58bc3c25…` DLL, driver `22f3ab10…`): PASS, 160 pass, 0 fail, 0 skipped of 160; 0 error lines; real
  saves and registry unchanged.** The chat fix is now checked in game: with no arrival shout the box was first shown by the
  focus (frame 2), measured at frame 4, reconciled at frame 4, and box = bar = 1119 px at 1280x720 (size adjustment 1178.7
  units; shot `C1-chat.png`: box, bar and gold frame read as one window). Both HUD bars grab with the inventory open.
  Output: `%USERPROFILE%\valheim-testbed\autotest-vikingos\runs\20261206-214220` (stale as evidence after any further build).
  NOT covered by the rig: two players, a real bow shot, a chest open beside the Compact panel, a Compact page flyout, an F10
  move followed by an arrangement switch with the panel's one-frame work-round bypassed, AzuEPI installed, the owner's own
  resolution and profile (Blood Fury has 60+ mods), a dedicated server (no `tools\server-smoke.ps1` yet).
- **Run 4 (2026-12-07 06:50, DLL md5 `c66784e4…` / sha256 `87718b69…`, built 2026-12-06 22:52): PASS, 177 pass, 0 fail, 0
  skipped of 177; 0 error lines; real saves and registry unchanged.** All three "fix the 3" changes checked in game: the
  panel's oak reaches the bag's wood (panel left 412 px, wood right 413.3, gutter 70 units) with the bag drawn over it (panel
  at index 1, bag at 2) and a click reaching the cell in 13 of 13 sockets; the ammo lookup takes Arrows 1 with other arrows in
  the bag; after an F10 reset the chat box grew back (1119 px = bar) and a box narrowed on purpose stayed narrow (1019 px);
  slotstest 72 of 72. Output: `%USERPROFILE%\valheim-testbed\autotest-vikingos\runs\20261207-065011`.
- **NOT deployed.** The owner's Gale profile "Blood Fury - Admin" still runs the published 0.11.3 DLL (md5 `da60cbb2…`, at
  `...\profiles\Blood Fury - Admin\BepInEx\plugins\Wubarrk-VikingOS\VikingOS.dll`). On 2026-12-07 ~07:00 I tried to back that DLL
  up and copy the run-4 DLL in (the owner had answered the copy question with "fix the 3 first"); the permission layer refused
  the command and nothing was written. A deploy needs the owner's go in plain words ("copy the build into Blood Fury Admin
  now"), Valheim closed, a backup of the old DLL outside the profile, and the md5 checked after. The build is still version
  0.11.3, so it joins a 0.11.3 server; the profile's cfg has Arrangement = Grid (Compact must be chosen by hand).
- **After run 3, on the owner's "fix the 3 first" (the three open calls), built 22:52 (sha256 `87718b69…`):**
  1. **Compact flush against the bag.** `SlotMap.Layout(..., gutter)` / `Result.Gutter`: the panel's oak reaches the bag's wood
     (`BagEdges`: wood = the largest shown bag background, right = everything incl. the roundels; gutter = ceil(right + DockGap -
     wood) + 2, rounded, in the plan signature, settled over 5 frames), the cells stay where they were, and the panel is drawn
     BEFORE `gui.m_player` (`KeepBelowDialogs`, `_underBag`) so the roundels sit on the oak. Back on top while a page flyout is
     open. No roundels found: gutter 0, today's gap. Not checked: an open chest against the cells.
  2. **Arrow slots are shot first.** `ArmsPatches.GetAmmoItem_Postfix` (inventories Hall of Arms governs only): Arrows 1, 2, ...
     before the bag; a right-clicked stack still wins; a turret loaded from the player takes from the slots first too.
     `SlotsTest.ArrowsFirst` (+9 checks in `arrows`). The "Arrow Slots" description and ArrowSlots.cs's header say so.
  3. **The chat box grows back after an F10 reset.** `ReconcileChatWidth` re-arms when the bar is unchanged, the box is 2 px or
     more narrower AND its size adjustment is exactly zero (a reset); a non-zero adjustment (narrowed on purpose) is left alone.
  Verdicts: build PASS (0 warnings, 0 errors), driver build PASS, SlotMap test PASS 6662 of 6662 (gutter cases added). The
  driver gained checks for all three (oak reaches the wood, bag drawn over the gutter, a click reaches every socket cell,
  slots-first lookup, reset regrow, deliberate narrowing kept). Client autotest for THIS build: NOT ASSESSED (run 4 waits for
  the owner's go; run 3's PASS was the previous build).
- **Seen on the 1280x720 shots, left alone:** the HUD clock and compass (IMGUI, top centre by default) are drawn over the
  Compact panel's corner and over any open dialog at that window size.

## 2026-11-18 (newest, read this first): 0.11.3, the F10 double-offset fix

- **Where the work is:** the LOCAL copy `~/WubarrkCODING/BarrkUI` (rsynced from TheWall's `ValheimMods/BarrkUI` the same day,
  without bin/obj/*.mp4). Nothing was written back to TheWall and nothing was committed: the owner coordinates that.
- **The bug (found from Runic's autotest):** `HallOfArmsPanel.cs:306` calls `LayoutEngine.RediscoverSoon()` when the Hall of Arms
  builds (the first inventory open of a session). `EnsureDiscovered` rebuilt every entry with no baseline, so the next capture
  measured each adjusted element at baseline + offset and the offset went on twice. Proved on the vanilla health panel
  (layout +100,+50 -> on screen +200,+100) and on Runic's spell bar (-300,+40 -> -600,+80).
- **The fix (`Layout/LayoutEngine.cs` EnsureDiscovered):** within one session (`_entriesSession`), entries carry their baseline,
  live adjustments and applied flags over by id; the baseline's InstanceId check still re-measures anything rebuilt. The reflow,
  bar and upright caches are forgotten only on a new session (the reflow cache's own comment: re-measuring later adopts our
  adjustment as the game's intent - the same class of bug).
- **Version 0.11.3** (csproj, Plugin.PluginVersion, manifest). Docs start from the PUBLISHED 0.11.2 package (one README for every
  store, website https://ravenirongames.com/), which was newer than this repo's HexiumDist. Every release is breaking (the
  version handshake): server and players update together.

## 2026-10-18 (read this next): 0.11.0 "Hall of Arms" built, seen in game, fixed, documented with README schema v2, folded as ONE release zip for both stores, COMMITTED AND PUSHED to origin/master. NOT uploaded to either store, NOT deployed to ADMIN.

**Where it stands at wrap (~19:15):**
- **The release zip:** `HexiumDist/VikingOS-v0.11.0.zip` (md5 `3ec3ae0631d4…`, DLL `282e13cf…`) is ready to upload, the same zip to Hexium and to Thunderstore (new listing `Wubarrk-VikingOS`). The user uploads it.
- **Git:** the user said "github it up to main"; the repo's only and default branch is `master`, and both commits went there: the rc.4 tree `650f9af` and the Hall of Arms commit.
- **Standing rules made today:**
  - releases are one zip for both stores; only alpha, beta and RC go to Hexium alone;
  - README schema v2 (`libs-Tools/README-SCHEMA-v2.md`) is the README standard for every mod;
  - no "Open Beta" on a release.

**The plan** (approved): `~/.claude/plans/okay-the-time-has-cozy-hoare.md`. **The visualization** (private artifact, a working mock): https://claude.ai/artifact/KrW7wYgwaXctphQFnyruMm. The user's words: "our own inventory extension system similiar to EPI but with our custom tastes ... slot system similiar to the UO paperdoll but with epic wubarrk ness", then "make our own design ladden with norse viking wubarrk love, lets plan on supporting those mods".

**Picks:** `A b, B c, C a, D a, E all, F a, G a, H a, I a, J a, K b`:
- one 0.11.0 release;
- the panel inside the inventory AND as its own window on P;
- UO Body arrangement by default;
- VALtima leather for the circle;
- every extra: dress the doll, drag glow, outlines, rune buttons, stats strip, Wardrobe, Loadouts;
- Wishbone and Demister get their own slots;
- 3 quick slots on AzuEPI's keys **Alt+Z, Alt+X, Alt+C** (rc.4's notes name them; the plan file still says Z X C, and Alt+ is the right reading of "AzuEPI's default keys");
- the VikingOS slot API now, AzuEPI out of the VALtima pack later with the peer;
- version 0.11.0;
- commit first;
- the name "Hall of Arms".

Rulings during planning:
- **"dont steal from Azu"**: no AzuEPI code, API, stubs, GUID, names or art.
- **"if epi is installed we should step out of the way and only worry about skinning"**: with AzuEPI present, no engine, adapters, rows or P window. `PaperdollSkin` only dresses AzuEPI's panel, in the new Norse look.

**The design in one line:** our own slot rows, plus small adapters that read Jewelcrafting's, Backpacks' and BowsBeforeHoes' OWN equip records by reflection. All three equip their items themselves through their own `Humanoid.EquipItem`, `UnequipItem` and `IsItemEquiped` patches, read from the ADMIN DLLs.
- **Jewelcrafting 2.0.11**: `Visual.equippedFingerItem` / `equippedNeckItem`; items `$jc_ring_*` / `$jc_necklace_*`; settings "7 - Other / Ring Slot" and "Necklace Slot", on by default.
- **Backpacks 1.3.10**: `Visual.equippedBackpackItem`; an equipable `ItemContainer`.
- **BowsBeforeHoes**: public `Functions.IsQuiverSlot`, `GetQuiverSlot` and `GetQuiverSlotName`.

AzuEPI only ever gave them a visible cell. Migration from AzuEPI reads the player's own `AzuEPI.SlotLayout` custom data once. The AzuEPI decompile (`HELPER/`, 1.4 MB) is now in `.gitignore`. Scratch decompiles of the three mods were session-only.

**Licences checked:** AzuEPI has no public source, and blaxxun-boop/APIManager has no licence file, so both are all rights reserved. That is why the early "provide AzuEPI's API ourselves" design was dropped.

**rc.3 and rc.4 (found 2026-10-18; no HANDOFF entry was written for them).** Both were folded on 2026-10-14 by an unrecorded session; read from `HexiumDist/CHANGELOG.md`.
- **rc.3** (zip 09:06/15:17): minimap +/- buttons and wheel zoom, dragging the small minimap directly, moongate pins on the map and minimap (`Skin/MinimapSkin.cs`, `Skin/MoongatePins.cs`).
- **rc.4** (zip 15:26): the paperdoll fixed static inside `AzuEPI_PlayerBkg`, with the extra slots in their own column.
- **The DLLs:** `bin/Release/net48/VikingOS.dll` = `HexiumDist/plugins/VikingOS.dll` = the rc.4 DLL, md5 `888e2d4c4efa1985ea3b8078c5991fa3`.
- **Unknown:** whether rc.3 or rc.4 was uploaded, or deployed to ADMIN.

**BUILT the same day (all checkpoints CP1-CP8 compile, 0 warnings, 0 errors). NOT seen in a game window, NOT deployed, NOT committed (the commit `650f9af` is the tree from before Hall of Arms).**

**RELEASE POLICY (the user, ~19:00): "for releases going forward, they are all both, as in one package that works for both, the only time anything would be hexium only is RCs and alpha's beta's".** `fold-packages.py` was rewritten: a plain version folds ONE zip `HexiumDist/VikingOS-v<ver>.zip` for both stores, checked against both stores' rules; `-alpha.N`/`-beta.N`/`-rc.N` folds `-hexium.zip`, Hexium-only. Tested on a copy: alpha/beta/rc fold, and `-rc`, a mismatched version and `-gamma.1` are refused. The same policy is in `libs-Tools/HEXIUM-AND-THUNDERSTORE-PUBLISHING-FACTS.md`. **0.11.0 = `HexiumDist/VikingOS-v0.11.0.zip`, 5,116,215 bytes, md5 `3ec3ae0631d4…`, DLL `282e13cf…`, the same bytes as the last fold; the `-hexium.zip` of it was deleted (never uploaded).** On Thunderstore it starts a NEW listing `Wubarrk-VikingOS` (the name was free; dependencies 5.4.2351 and 13.0.4 exist there); `VikingOS_BETA` (0.10.0) stays frozen, for the user to deprecate. `ThunderstoreDist/` is now history only.

**Candidate: plain `0.11.0`** (the user, ~18:00: "loose the beta one, just stick with real version 0.11.0"). `HexiumDist/VikingOS-v0.11.0-hexium.zip`, 5,116,215 bytes, md5 `3ec3ae0631d4…` (re-folded for the second README, Open Beta dropped), inner DLL `282e13cf…` = `bin/Release/net48/VikingOS.dll`. The beta.1 zips (never uploaded; the first had the three bugs below) were deleted. `fold-packages.py` now accepts a plain `X.Y.Z` Hexium manifest as well as `-beta.N`/`-rc.N`.
- Plugin, csproj and Hexium manifest `0.11.0`; CHANGELOG heading `[0.11.0]` with a versions-must-match note; ThunderstoreDist untouched.
- **0.10.0-rc.4 IS LIVE on Hexium** (package metrics, 2026-10-18: latest_version 0.10.0-rc.4, 66 downloads), so rc.4 was uploaded after all.
- **The second README (what ships):** the user found the first overhaul "looks the same" and reported that the pictures and jump links don't work on Hexium or Thunderstore. Checked on the live pages: relative images (`icon.png`) are broken on both; Hexium numbers heading ids `rm-N` and Thunderstore gives none, so every `#anchor` link is dead; shields.io badges, tables, blockquotes and `<details>` all render. The README was rebuilt with chapter banners (shields `for-the-badge`), "You | It" cards and folded "📖 Read the saga" sections, with no contents list, no jump links and no relative images. All 17 badges were fetched and render. A preview (`scratchpad/readme-preview.html` and `.png`) was sent to the user. The schema now lives in **`~/WubarrkCODING/ValheimMods/libs-Tools/README-SCHEMA-v2.md`** (the user: "put that in libs-tools immediataely"), with a fill-in template and a pre-fold checklist; the BarrkUI copy was removed. "Open Beta" was dropped from the README (the user: "drop the open beta, we can use it when we post actual beta versions"); a STATUS badge now appears only on -beta/-rc versions.
- **README overhauled to "README schema v2"** (the user's words; this first version was superseded the same hour, see above). The schema (now in libs-Tools, see below): a fixed order, a "What's new in X.Y.Z" section replaced each version, one Read-this-first block, At a glance, features in chapters, Keys and commands, and settings split server-synced vs local. Every setting name was checked against ConfigManager, and the contents list was checked against the headings by script.
- Every release is breaking: server and clients update together.
- The post-build step copies every build into `HexiumDist/plugins`, so the staged rc.4 DLL is gone from there; rc.4's DLL survives in its zip and in the unpacked rc.4 folder.

**Files** (all new, under `HallOfArms/`):
- `Engine/`: `SlotEnums`, `SlotCells` (pure), `SlotRegistry`, `ArmsEngine` (rows, keeper, unpack, PlaceInSlot), `ArmsPatches` (bag sizing, load, guards, drop refusal, drag-out unequip), `ExtraUtility` (Wishbone and Demister worn alongside utility), `QuickSlots` (Alt+Z/X/C), `AzuLayoutText` (pure), `AzuMigration`, `SlotsTest`.
- `Adapters/ModAdapters` (Jewelcrafting by name prefix and its own settings; Backpacks' `validateBackpack`; BowsBeforeHoes' `Functions.IsQuiverSlot`).
- `VikingSlots.cs`: the public API, `ApiVersion` 1.
- `UI/`: `NorseArt`, `RuneStrokes`, `SlotMap` (pure), `CharacterPreview` (own camera on the real player, a slab of its layers), `HallOfArmsPanel`, `HallOfArmsWindow` (P), `HallPage`, `StatsPage`, `Wardrobe` (swaps the hash passed to VisEquipment's setters, so everyone sees the look), `Loadouts`, `QuickBar` (HUD), `RuneActions`, `AzuNorseSkin` (skin-only over AzuEPI).

**Touched:** `Plugin.cs` (patch types, Update and LateUpdate calls, version), `Configuration/ConfigManager.cs` (section `10 - Hall of Arms`, 13 entries), `Diagnostics.cs` (`vikingos_slotstest [status|cells|guards|migrate|all]`, `vikingos_slots_unpack`), `Quests/QuestWindows.cs` (`ToggleJournalFromHall`; MenuShowPatch also swallows Esc for the P window), `.gitignore`, CHANGELOG `[0.11.0-beta.1]`, README (Hall of Arms feature, Compatibility, Settings).

**Offline checks passed** (scratch harnesses on .NET 8 through heavy.sh):
- SlotCells + AzuLayoutText 18/18;
- SlotMap 40/40 (3 arrangements × 9/16/22 slots: no overlap, inside, minimum size, deterministic);
- the generated art rendered to PNG and looked at (oak panel, iron sockets, runestone, pointed riveted doorway, runes).

**FIRST LOOK IN GAME (the user: "Approve automatic run with screen shots for reference", 2026-10-18 ~15:10).** Unattended, on a PRIVATE Xvfb display `:97` (Mesa llvmpipe, `-force-glcore`), a null PulseAudio sink, fake HOME, through `heavy.sh 10G` (margin 4). The user's ADMIN (renamed in Gale to **"Valtima - Admin"**, 78 mods; it still runs rc.4 `888e2d4c`) was too big for the 15 GB free, so a LEAN profile `~/valheim-testbed/profiles/hall-look`: base-profile + JsonDotNET + the candidate + Jewelcrafting 2.0.11, Backpacks 1.3.10, BowsBeforeHoes 2.0.2 copied from ADMIN (read only), + AzuEPI 2.6.3 for the "azu" pass. Throwaway character and world `HallTest`. The driver is a scratch BepInEx plugin (`scratchpad/halllook/`: `Plugin.cs`, `run.sh`; never shipped): pass 1 "azu" wears a kit under AzuEPI and logs out; pass 2 "hall" loads the same character without AzuEPI and runs migration, `vikingos_slotstest all`, right-click equips, drops, glow, arrangements, the look, real Alt+Z and P key presses (xdotool), the pages, Wardrobe, a Loadout, a relog and the unpack, with 42 screenshots (Unity capture + X11 grab). Shots were sent to the user.
- **Passed in game:** AzuEPI seen and stepped around (no rows); migration of every piece worn under AzuEPI into its own slot, still worn (incl. BBH's quiver), unworn pieces left in the bag; `slotstest all` 30/30; right-click wears helm/chest/legs/cape/belt/Wishbone/Demister into their slots; a mead on quick slot 1, real Alt+Z drinks it; the helm socket refuses a mead and nothing is lost; drop on the figure swaps helms; real P opens the window; Wardrobe Hide/Clear; Loadout keep/strip/wear (9 -> 9 worn, 96 -> 96 items); belt + Wishbone + Demister with all three effects; a relog keeps every item and its worn state; unpack empties the rows with nothing lost (worn 11 -> 11). The backpack (Backpacks opened its own panel) and the trinket are worn in their sockets on the shots. Zero exceptions in both passes.
- **Three bugs found on the shots and FIXED:** (1) the oak frame was invisible: `NewImage(null sprite, raycast)` gives the click-catcher alpha 0 and `ApplyLook` never restored it (`_bg.color = Color.white`); (2) Stats/Wardrobe/Loadouts text ran vertically: callers pass `-0f` for "to the right edge" and `-0f < 0f` is false (`HallPage.Text` now `w <= 0f`); (3) inside the inventory the panel sat ON vanilla's crafting panel (right side): `PlaceClear` now centres it in the gap between `m_player` and `m_crafting` at build time, before the layout engine captures its baseline, shrinking to fit; with no gap the old right-hand default stays. Re-checked in pass 2 of the rerun: all three fixed.
- **Remaining FAILs are the driver's, not Hall of Arms':** vanilla moves dragged/swapped items as COPIES (`MoveItemToThis`), so the driver's held references went stale (helm drop, cape drag-out; the driver now looks items up again, not yet re-run); trinket and backpack checks ran before their equip landed (the shots show them worn).
- **Not exercised:** Jewelcrafting rings/necklaces (the driver's ObjectDB scan found no `JC_*Ring*`/`JC_*Necklace*` items though JC 2.0.11 loaded and its adapter bound "neck on, ring on"; cause unknown); F10 moving a socket; two players (the Wardrobe look and wisp seen by others); the Norse skin over AzuEPI (the AzuEPI pass's inventory shot was taken during the arrival cutscene).
- **Environment notes:** a new world on software GL took >15 min to place locations (the world now exists in the profile); the inventory closes during a new character's arrival cutscene (`InCutscene`), not by us; armour equips go through Valheim's timed action queue (`Player.m_actionQueue`), so checks must wait for it.

**Next:**
1. **The user's own look** in their real game (the shots are from software rendering at 1920x1080): F10 the panel, Jewelcrafting rings, a second player. ADMIN itself keeps AzuEPI, so there only the Norse skin-over-AzuEPI shows.
2. **Tell the VALtima peer (valtimaonline-d4, not running at 2026-10-18 ~14:30) the VikingSlots contract:**
   - `RegisterSlot(owner, key, label, string[] prefabs, "holder"|"gear", anatomy, rune)`, found through GUID `wubarrk.VikingOS`;
   - for the spellbook: `RegisterSlot("VALtimaOnline","valtima.spellbook","Spellbook",new[]{"VM_Spellbook"},"holder","Satchel","ᚨ")`.
3. Still open: row O, whether the Norse look is Hall of Arms' public look (★) or for every window.
4. Still open: screenshots on the store pages need public hosting (the stores cannot show files from the zip); asked, not answered.
5. After the user uploads 0.11.0: confirm with the Hexium package-metrics API and Thunderstore's experimental API (zip md5 / inner DLL md5), and remind them to deprecate `VikingOS_BETA` on Thunderstore.
6. A deploy to ADMIN ("Valtima - Admin", still rc.4 `888e2d4c`, with AzuEPI) needs the user's go, Valheim closed and the md5 checked. There, AzuEPI stays, so only the Norse skin over AzuEPI shows, and that has never been seen yet.
7. The private-display rig (`~/valheim-testbed/profiles/hall-look`; the driver was in the session scratchpad, now copied to `~/valheim-testbed/hall-look-driver/`) can re-run a look with the user's say-so.

## 2026-10-13: two fixes from the user's screencast and screenshots, then FOLDED as Hexium `0.10.0-rc.2`. NOT deployed, NOT seen in a game window.

**What the user sent (09:5x):** two screenshots (the chat window after a GIF line, and the Share Item box beside the inventory), `~/Screencast_20261013_095438.webm` (7.9 s, the crafting window in ADMIN's VALtima world) and the words **"also need valtima trim"**. "Trim" is the user's own word for the frame art (the 0.8.2 report said "gold gilted trim"). Readings acted on: **(1) the screencast** shows the AzuEPI paperdoll swinging between two places about every 0.5 s on the crafting tab, one of them over the recipe list; **(2) "valtima trim"**: the chat window, the share box and the other VikingOS windows wear the cream gilt rails while the inventory beside them wears the UO leather-and-brass frame, and the user wants them to match. (Alternatives not taken: the HUD badges and the layout menu; see below.)

**(1) Paperdoll swing, fixed in `Skin/PaperdollArea.cs` (new, pure geometry) + `Skin/PaperdollSkin.cs` (`FindFreeArea` now collects the neighbours and calls `PaperdollArea.Settle`).** Cause: the free area was computed from where the box IS (which neighbour is "right", "above", "below" depends on the box's current rectangle) and the box was then moved to the middle of the answer, so on the crafting tab the two answers fed each other: a 2-cycle every search (0.5 s). The old dynamic, run on the rectangles measured from the screencast, reproduces BOTH sizes seen in the video exactly (346x428 low and 518x641 in the middle, video px). `Settle` runs that same dynamic to its end inside one search: a layout that settles gets exactly the area the old search ended on; a layout that cycles gets the intersection of the cycle's areas, so the box is clear of the neighbours in both positions. Harness (scratchpad `areatest/`, session-only; compiles `Skin/PaperdollArea.cs` alone on .NET 8): 7/7 PASS (same area from either start, 12 searches in a row identical, no overlap, a negative control that shows the old dynamic swinging, a calm layout unchanged, degenerate inputs). The log gets one line when a swing is met: `paperdoll skin: the free area swung between N sizes...`. NOT proven in game: the harness geometry is from a video, not from the live rects.

**(2) The trim: `Skin/ValtimaTrim.cs` (new).** `ValtimaTrim.DrawFrame(rect)` draws the same picture the inventory panels wear (`container.panel`, else `inventory.panel`) as a rim only (never the middle, so the chat stays see-through; fills still come from `DrawPanelFill` and the Panel Colour), nine-sliced by the art's own border; with the skin off, no art, or no usable border it calls `GiltFrameTheme.DrawFrame` (so non-VALtima players see exactly what they saw). Geometry keeps every window where it was: the leather is scaled to fill the band the gilt rails used (`Band` 18, seated 2 px in) and the slice line lands on the rail's inner edge; the container picture has 14 clear px before its leather, which is measured from the picture (`ClearMargin`), not assumed. The art rect reaches about 4.6 px past the window's own. Swapped call sites (`GiltFrameTheme.DrawFrame` -> `Skin.ValtimaTrim.DrawFrame`): the chat+strip frame, the share box, the item tooltip (`ChatOverhaulWindow`), `EmojiPicker`, `GifPicker`, `PlayerPicker`, `TradeWindow`, `QuestWindows`, `LayoutMenu`. NOT swapped, on purpose: `PanelFrame` (the gilt rails round vanilla panels are already hidden while the skin is on), `ShippedLayoutPrompt` (uses `GiltFrameTheme.DrawWindow`, dormant until a "VALtima Online" preset ships), and the HUD badges (weight, armour, clock, compass keep their thin gilt ring: the skin has no badge art). Checked: builds with 0 warnings; an offline render of the same math at chat proportions puts the leather exactly between the window edge and the old rail's inner edge. NOT checked: any pixel in a game window (corner size, the leather against the gilt crests of anything docked, a window at the screen edge clipping the 4.6 px reach).

**FOLDED 2026-10-13 ~10:15 on the user's "hex fold 001 bump updated docs": Hexium-only `0.10.0-rc.2`.** Read as: bump the Hexium suffix by one (rc.1 -> rc.2), docs brought current, fold. (Not 0.10.1: the plugin and csproj stay plain `0.10.0`, and the earlier ruling was "no 0.10.1". If the user meant 0.10.1, say so: it needs `Plugin.PluginVersion`, the csproj and both manifests bumped together, and the version handshake changes.) **`HexiumDist/VikingOS-v0.10.0-rc.2-hexium.zip`, 5,074,942 bytes, md5 `9a2922050ac65b10812ea93a74f0a925`; inner DLL `ee40237217d96503e70321cfbeb5dad1` (6,252,032 bytes) = `bin/Release/net48/VikingOS.dll` = `HexiumDist/plugins/VikingOS.dll`** (the same bytes as the scratch build, so the build is reproducible). Built in one `heavy.sh 3G vikingos-fold-rc2` slot, 0 warnings, 0 errors, then `python3 fold-packages.py --only hexium` (every guard passed). Six entries (manifest, README, CHANGELOG, LICENSE, icon, DLL). The KLIPY key: 2 hits as UTF-16 in the DLL, 0 (ascii or UTF-16) in every other entry and in this file. Docs: CHANGELOG got a `[0.10.0-rc.2]` section (the paperdoll fix; one "Art update" line for the window frames, per the hidden-feature rule), the README's `UO Art Skin Mode` line names the window frames. NOT uploaded: untouched and still on disk are `VikingOS-v0.10.0-rc.1-hexium.zip` (md5 `28980c97...`, DLL `037df77c...`; whether it was ever uploaded is unknown, so it is not re-folded) and `ThunderstoreDist/` (0.10.0, frozen). The rc.2 zip is a CANDIDATE like rc.1 was: re-fold with `--force` after any further build and before upload; once uploaded any change is `-rc.3`. `deploy-admin.sh` still expects ADMIN's `1bde26d8...` and nothing has been deployed (ADMIN runs 0.10.0-beta.1). Nothing was committed. The G/H/J/K/L questions below are still unanswered.

## STATE — 2026-10-11, after the quest-windows build (read this first; the dated entries below are the log, newest first)

**Published (unchanged).** Thunderstore `Wubarrk-VikingOS_BETA` **0.10.0** is live (download-back byte-identical to `ThunderstoreDist/VikingOS-v0.10.0-thunderstore.zip`, DLL `1bde26d8…`; frozen, and it gets no new package for now). Hexium: the user submitted an OLD-manifest 0.10.0 (`VikingOS_BETA`) that was "waiting on review"; the replacement `VikingOS` `0.10.0-beta.1` (BepInExPack 5.4.2351, zip md5 `a084842c…`, DLL `1bde26d8…`) is built and verified, and second-hand (the VALtimaOnline session's `WORLD2-LOG.md`, about 16:20) appears to be submitted at `valheim.hexium.gg/mods/Wubarrk/VikingOS`, "waiting on approval"; unconfirmed.

**This session's build — NOT published, NOT yet seen in a game window: Hexium-only `0.10.0-rc.1`.** The user, in the evening of 2026-10-11: *"target 0.10.rc1"*, read as the Hexium version label `0.10.0-rc.1` (the same shape as `-beta.N`; `fold-packages.py` now accepts `-(beta|rc).N`, and "rc" sorts after "beta", so rc.1 is above every beta). It supersedes *"set version for hexium only 0.10.0-beta.2"*; the beta.2 candidate was never uploaded as far as this session knows, so `HexiumDist/VikingOS-v0.10.0-beta.2-hexium.zip` (DLL `e1f04071…`) is stale and can be deleted. `Plugin.PluginVersion` and the csproj stay plain `0.10.0`; `ThunderstoreDist/manifest.json` and its zip are untouched (0.10.0, BepInExPack 5.4.2350, frozen, md5 `f2cc3b23…`); no Thunderstore zip is made: `python3 fold-packages.py --only hexium`. **CURRENT CANDIDATE, built 19:16 in one `heavy.sh 3G vikingos-rebuild-rc1b` slot (0 warnings, 0 errors; the key counted in the DLL only, twice as UTF-16, and 0 times in every other entry of the zip): `HexiumDist/VikingOS-v0.10.0-rc.1-hexium.zip`, 5,073,272 bytes, md5 `28980c97337f9cb7a6796c352c1e1b9d`; inner DLL `037df77cf42cf20a3cd76b1173eab12e` (6,247,936 bytes) = `bin/Release/net48/VikingOS.dll` = `HexiumDist/plugins/VikingOS.dll`.** The deploy script's dry run passes with it. What rc.1 carries: **(1) the VALtimaOnline quest windows** (a giver's dialog, a journal with a pin tick on every quest, a see-through draggable pinned-quest panel on the HUD; **J** opens the journal; the watchdog counts frames, and J/L with no journal says so), **(2) 42 more emoji names** (`:+1:`, `:x:`, the long ones; a real public item) and **(3) GIF search with a built-in KLIPY key** (the next paragraph). Docs: CHANGELOG `[0.10.0-rc.1] — Release candidate` (emoji, one VALtima line, the GIF key), README lines; the VALtima work stays one line each per the hidden-feature rule. The zip is a CANDIDATE: not uploaded, so not frozen; re-fold with `--force` after any final build and before upload. Once uploaded, any change is `-rc.2`.

**The KLIPY key is built in (2026-10-11 evening).** The user asked where to get the key, registered at the Partner Panel and pasted it into the chat as a bare line, then said "target 0.10.rc1"; the permission layer refused my first edit that wrote it into source ("credential leakage"; not worked around), and the user then said **"you approved to embed the key"**, after which the edit went through. It lives in ONE place: `Chat/GifSearch.cs`, the `const string BuiltInKey` (the DLL holds it twice, as that field's constant and as the string literal, both UTF-16). It is in no doc, manifest, note or memory file (counted: 0 hits in README, CHANGELOG, manifest, HANDOFF and the memory folder). The repo is PRIVATE (`gh repo view RGlabs84/VikingOS`), which is why source is acceptable; if it is ever made public, rotate the key in the Partner Panel first. A player's own `GIF Search API Key` replaces it; `GifSearch.UsingBuiltInKey` says which is in use (shown by `vikingos_debug` and `vikingos_gifcheck`, neither of which prints the key); an HTTP 429 on the shared key says "The shared GIF allowance for this hour is used up - try again later, or put your own free key in GIF Search API Key.", and a rejected shared key says "KLIPY did not accept the GIF key that comes with VikingOS. Put your own free key in GIF Search API Key (see the README)." **Live test** (scratch `livetest/`, three requests through `heavy.sh 2G vikingos-klipy-live`, using the SHIPPED `GifKlipy` builder/parser and `GifUrlGuard`): the guard accepts the key; a search ("cat") and a trending page both returned HTTP 200 with 24 items, all 24 usable, every URL and slug passing the guard, share sizes 15 KB to 1.24 MB (cap 1.5 MB), renditions hd/md/sm/xs in gif and jpg as the parser assumes; a wrong key gives HTTP 404 `{"result":false,"errors":{"message":["The provided API key is invalid."]}}`, which the reader turns into the player's message. **The response headers say `x-ratelimit-limit: 100` with `x-ratelimit-remaining` counting down: the key is in TESTING mode, 100 requests an hour IN TOTAL for everybody using a build that carries it** (the picker waits 0.55 s after the last keystroke, so a search session costs a few requests). **The user's step: request Production access in the Partner Panel** (the same key is unlocked, no rebuild; KLIPY wants its branding in place - the "Search KLIPY" field and "Powered by KLIPY" are, but unseen in a game window). The live test's scratch copy of the key was shredded afterwards.

**Not done.**
1. Nothing from the quest windows has been seen in a game window, and 0.10.0's own features (GIF panel, "Search KLIPY" field, emote hover zoom) may not have been either. **ADMIN now runs VikingOS `0.10.0-beta.1`**: at 18:07 on 2026-10-11 the Hexium package was imported through Gale as `.../profiles/VALtima Online - ADMIN/BepInEx/plugins/Wubarrk-VikingOS/` (the old `Wubarrk-VikingOS_BETA/` folder with 0.9.12 is gone); its DLL is `1bde26d8…` and is HARD-LINKED to Gale's cache (link count 2), so a deploy must REPLACE the file (copy to a temp name beside it, `mv` over it), never write into it, or Gale's cached copy changes too. Putting a new build there needs the user's go (Valheim closed, md5 check, keep the old DLL as `VikingOS.dll.bak-1bde26d8`, never overwrite an existing `.bak`). ADMIN's installed VALtimaOnline (`c6770d17…`, 2026-10-09) has the full facade including `JournalRequested`, so VikingOS can claim there (bridge-tested against that very file).
2. The "VALtima Online" shipped layout is still dormant (no `Presets/VALtima Online.json`). The user arranges the screen in ADMIN once the quest windows can be seen there, saves it as "VALtima Online" (F10 menu, preset row); then the file is copied from `config/VikingOS/presets/` into `Presets/` and the build re-folded (the csproj glob embeds it; `ShippedLayout.ValtimaOnline` revision 1 then goes live). The preset now carries the quest tracker's and the two windows' positions (they are in `PresetEntries`).
3. The two trade findings are unfixed (see Next session 2). The user's answer to the matrix, "continue all fixes", was read as row F option (c): fix them as a separate patch after this release.
4. **The VALtimaOnline session (valtimaonline-d4 [fa10be]) was told at about 19:00 on 2026-10-11, on the user's "work with the valtima session"** (SendMessage id 819f483a…; no reply yet - it was busy). The message says what is built and checked, gives the candidate DLL path and md5 (`e1f04071…`), asks them to leave ADMIN's VikingOS alone, and asks: (1) the "[H] Talk" hover prompt and their tracker vanish under a claim - keep drawing the prompt when `UiOwner != null && Ready`, or add a facade read (`GetHoverJson`)? (2) nothing but the journal JSON and their fallback tracker reads `tracked`, and the engine auto-tracks the first accepted quest (`QuestEngine.cs:385`) - confirm, and is there a reason not to auto-pin the quest the server tracks the first time VikingOS sees it? (3) ADMIN has VALtimaOnline `c6770d17` (10-09; ONE quest file, no `credit`, no side-choice options, no `radar-world2`); when is `c3dd0728` (`valtima-work/stage/2026-10-11-b`, with `config/quests/nomadicwar`) staged into ADMIN? (4) where to stand and which `vq` commands and quest ids give a plain offer, a choose-one reward and the Savage Tribes side choice. And one request: if they have a look slot anyway, swap the candidate into their look profile and send screenshots and the `quests:` log lines (else this session does its own virtual-display run once the user agrees - question K). The trade findings were NOT mentioned (the user has not yet chosen the trade scope, matrix row H; their earlier word to the peer at its sheet v39 B3 was "leave VikingOS as it is"). Their own HANDOFF was last rewritten on 10-09, so what they are doing now is only in their session. **ANSWERED at about 19:25** (full text of the facts in the paragraph "Test recipes from the VALtima session", newest entry): (1) they fix the hover prompt on their side, in the plugin AFTER the one now being installed; no new facade member, API 1 unchanged. (2) Nothing else reads `tracked`; auto-pinning it the first time it is seen is fine with them, but NEVER re-pin after the player unpins (this is question L, still waiting for the user). (3) Their next install into ADMIN, "stage c" (plugin `7ba0397e`: c3dd0728's code + the World 2 treasure/spawn code, the 286 nomadicwar quests with `credit` and side-choice options, radar-world2), is about 1-2 hours away from ~19:25 (their walk 59, then a rebake rehearsal on a copy of the user's world, then the install); they will message when it is in. (4) Recipes with positions, `vq` commands and a test quest file: in the newest entry. **They declined the look request** (their heavy slots are the install path for the next 1-2 hours) and asked this session to do its own run on a private display once the user agrees, using stage c's DLL and `config/quests` COPIED (never built in their tree), through `heavy.sh` (13G for a client), closing fd 9 on any background follower (`9>&-`). Bridge harness against a copy of stage c (`7ba0397e`, copied into the scratchpad): **29/29 PASS** (it binds, the claim works, its real events reach VikingOS). Answers arrive as cross-session messages; act on the user's behalf only within the standing rules.
5. **Nothing is committed**: HEAD is `5389474` (0.9.6), about 60 uncommitted entries, no tag, no GitHub release. The published builds cannot be rebuilt from git until that happens.

**The user's reply to the G/H/J/K/L questions (2026-10-11 ~19:25): "a a a b c".** Five letters for the five rows in order read: G a (deploy the rc.1 candidate to ADMIN now), H a (start the trade patch, stable-identity escrow first), J a (commit everything, no tag), K b (no look of my own), and L c - but L has only a and b, so the string does not map cleanly. Another order would read G a, J a, K a, L b, H c; only G a and J a are the same in both readings. **What happened:** `./deploy-admin.sh bin/Release/net48/VikingOS.dll` was REFUSED by the permission layer ("Production Deploy"), and so was a read-only `git status` right after it; this session did not work around either. **So nothing was deployed (ADMIN still has beta.1 `1bde26d8…`), nothing was committed, and no trade code was touched.** The preconditions are all checked and ready: no Valheim client running (19:2x), the deploy script's dry run passes with the final DLL `037df77c…`, and the peer's `stage-c-admin.sh` leaves VikingOS alone (but refuses to run while Valheim is open, so tell the peer once the user is playing). **Next step:** the user states in plain words "deploy rc.1 to ADMIN now" and "commit everything, no tag", and re-sends H, K and L (K a would need the RAM queue and Steam presence; H a starts the trade work, which also wants the wording confirmed first). Before the commit: look at `git status` (21 untracked, 27 modified, 2 deleted; `Art/` 312K, `Skin/`, `Quests/`, `ThunderstoreDist/` manifest), do not push, end the message with the attribution line from the session reminder; the KLIPY key is in `Chat/GifSearch.cs` by the user's approval (private repo). After the deploy: set `EXPECT_PREFIX="037df77c"` in `deploy-admin.sh`, message valtimaonline-d4 that the candidate is in ADMIN (their look profile keeps its own old VikingOS `0c936462`, so their walks are not affected).

**Latest direction (the user, this session), in order:** "forget KG! focus on Valtima! 10.1 Enhance valtima compatiblity and layout" → a plan and a lettered matrix (A version, B windows, C tracker contents, D layout, E ride-alongs, F trade findings) → **"comtinue all fixs full imple"** (every recommended pick) → mid-build **"J opens the quest journal checking off which quests to pin with transparancy to the display, obviously drag andgable"** (row C changed: not "the tracked quest" but a set the player pins by ticking; see the newest entry) → **"set version for hexium only 0.10.0-beta.2"** (row A changed: no 0.10.1) → later, after the report: **"work with the valtima session"** (the message to valtimaonline-d4 and its answers, item 4 above) → **"where do i get the api key from for the gifs?"** (answered: the KLIPY Partner Panel) → the key itself, pasted bare → **"target 0.10.rc1"** (the version label is now `0.10.0-rc.1`) → **"you approved to embed the key"** (after the permission layer refused the first edit). KG Marketplace quest tracking stays OUT. The lettered questions G (deploy to ADMIN), H (trade scope), J (commit), K (a look of my own) and L (auto-pin the server-tracked quest) were NOT answered in letters; as of this writing they are all still open.

**Next session, in order of likely value:**
1. **The user's look at the build in ADMIN** (offer the deploy first; the checklist is in the newest entry). Fixes from that, then the layout (item 2 under Not done), then a final fold with `--force`.
2. **The two trade findings, as their own patch (row F c).** The sources are the VALtimaOnline session's notes (read-only: `~/WubarrkCODING/ValheimMods/ValtimaOnline/HANDOFF.md`, lines ~404-407, and the user's ruling at line ~330, sheet v39 B3: "leave VikingOS as it is (do NOT tell its session about the two trade holes)"). The user has since said "continue all fixes" after the findings were laid out in the matrix, but it is worth confirming that wording before touching escrow. The findings: **(a)** the escrow keys players by the session uid, which is random per join, so goods are stranded across a reconnect; **(b)** its ledger file runs ahead of the 30-minute character save. Their crash test (192 cases) gave VikingOS's order "1 dupe and 1 loss"; theirs gave none. The memory `vikingos-trade-escrow-invariants` is the law: one place at every instant; at-least-once needs a receiver ledger; with ServerCharacters nothing is undoable. A change needs the duplication argument re-derived from scratch, `vikingos_tradetest` extended to the crash cases, and a two-player test (a second tester exists but is occasional). Do it in a separate patch, and do not bundle it with a quest build.
3. KLIPY: the key is registered and built in (see "The KLIPY key is built in" above). Still the user's: request Production access in the Partner Panel (the key allows only 100 requests an hour in total in testing mode). Optional attribution still undone: a KLIPY watermark on the shared card, the logo pack. Seen in a game window: nothing of the GIF panel yet.
4. radar-world2: wait for the VALtimaOnline peer's staged build (they will message; `ListAgents` before messaging); the user decides deploy timing.
5. Optional: trim the 2,009 PNGs no shortcode reaches (2.05 MB of the 6.1 MB DLL; LICENSE.md and the README Credits say "the complete v15.1.0 set", so those sentences must change with it); a README line telling people to install only one of the two listings (offered, not added); Thunderstore's dependency to 5.4.2351 whenever a Thunderstore package is next made (it needs a new Thunderstore version number; 0.10.0 is frozen). DONE this session and no longer open: the 42 missing gemoji names.

**Open question put to the user (2026-10-11 ~18:50, unanswered): K - a look of my own before theirs.** A Valheim client on a PRIVATE virtual display, so the IMGUI code is run once before the user sees it. Everything needed is on the machine: `Xvfb` (Mesa llvmpipe gives OpenGL 4.6 core under `xvfb-run`, verified with `glxinfo`), `xdotool`, `xwd`, `import`, `ffmpeg`, `pactl`. The recipe is the peer's `~/valheim-testbed/valtima-work/capture/capture-intro2.sh` with `DISPLAY=:99` instead of `:1`, `-force-glcore`, and the null PulseAudio sink so nothing is heard; a throwaway profile (base profile + the candidate VikingOS + a small fake `wubarrk.valtimaonline` plugin that serves chosen journal and dialog JSON, so no VALtima world is needed); a scratch driver that enters a world the way the peer's `tools/VALtimaLook/Plugin.cs` `StartWorld` does (character profile, `World.LoadWorld`, `ZNet.SetServer`, `FejdStartup.LoadMainScene`) and takes `ScreenCapture.CaptureScreenshot` shots. It would catch an exception on first draw, a clipped word, a wrong row height BEFORE the user's first look. Costs: 6-10 GB through `heavy.sh`; **Steam would show the user as in-game for those minutes, and a Steam launch of Valheim by them at the same time would collide**, which is why it waits for their say-so; software rendering may not start the game at all (then stop and say so). Not started. A real client run needs the user's say-so (memory `heavy-jobs-through-heavy-sh`).

**Standing rules, unchanged (one learned 2026-10-11: a credential written into source needs the user's explicit say-so, as the permission layer showed; the user gave it for the KLIPY key, and only for that).** Each deploy needs the user's go: Valheim closed, md5 checked, never overwrite an existing `.bak`. Never touch Wonderland profiles. The VALtimaOnline repo is read-only for us. No sub-agents or workflows unless asked. Open decisions go in a lettered matrix with a recommended pick. Commit only when asked. Never re-fold a published version. Both packages come from `python3 fold-packages.py` at the repo root.

**Memory worth reading at start:** `dual-release-pattern` (two packages), `gif-search-klipy-constraints`, `emoji-art-credits`, `uo-skin-is-a-hidden-feature`, `uo-art-licence-line`, `valtima-peer-session` (the peer, and the quest-window contract).

## REFERENCE — the VALtimaOnline quest-window contract (read 2026-10-11 from the peer's repo; BUILT in VikingOS the same day, see the newest entry)

Canonical sources, read-only for us: `~/WubarrkCODING/ValheimMods/ValtimaOnline/ValtimaQuests.cs`, `Quests/Core/Api/{ApiJson,DialogJson,JournalJson,NoticeText}.cs`, and the design in `docs/research/2026-10-06-npcs-quests/quest-system-base.md` section 11. The KG comparison is in `kg-marketplace-format.md` section 8 and `quest-system-base.md` section 5.2. The peer owns them and may change them; additive changes keep `ApiVersion` at 1.

**Who draws what.** VALtima owns decisions, state, texts, rewards and what the NPC markers mean, and ships a minimal fallback (procedural uGUI dialog, journal, three-line tracker, notices through vanilla `MessageHud`). VikingOS would be "the real skin" (UO parchment; art roles such as `quest.dialog.frame` and `quest.journal.frame`, to be agreed with the peer). While VikingOS holds the claim the fallback stays hidden.

**Facade `VALtimaOnline.ValtimaQuests`** (public static; found by reflection through the plugin GUID `wubarrk.valtimaonline`, never compiled against; VikingOS already does this for `ValtimaMode` and `ValtimaTitles` in `Skin/ValtimaMode.cs` and `Skin/ValtimaTitle.cs`). Everything is read on the local client. The server decides; a command only sends a request and the answer returns as a changed journal or dialog.
- `const int ApiVersion = 1`: bumped on a breaking change only. Readers ignore fields they do not know.
- `bool Ready`: the journal for this character has arrived.
- Events (only `System.Action` types with primitive arguments; each listener runs in its own try/catch): `Changed`; `DialogChanged(string npcId)` (a giver dialog opened or updated; null when it closed); `Notice(string kind, string text)` with kind one of `accepted`, `progress`, `ready`, `completed`, `failed`, `abandoned`, `info`, `denied` (the design doc's older table says `reward` instead; the code wins) and text already worded in the player's language ("Quest accepted: Title (by Credit)", "Boars: 3/5", "Title: ready to hand in to Name"); `JournalRequested` (the journal key was pressed while a skin holds the claim; added after v1, additive).
- Reads: `string GetJournalJson()` (null before it arrives), `string GetDialogJson()` (null when no dialog is open).
- Commands, each true when the request was sent: `Accept(questId)`, `Decline(questId)`, `Abandon(questId)`, `TurnIn(questId, rewardChoice)` (the index of the chosen option of the `choose` reward when the entry has `choice: true`, else 0), `Track(questId, bool on)`, `CloseDialog()` (true when one was open).
- UI ownership: `ClaimUi(owner)` (false when another owner holds it), `ReleaseUi(owner)`, `UiOwner`. Journal key is L (`05 Quests / Journal Key`).

**Journal JSON.** `{ "v":1, "maxActive":10, "tracked": id|null, "active":[ { "id", "title", "state":"active"|"ready"|"retired", "giver":{"npc","name","town"}, "turnIn":{"npc" (null today),"name","hint"}, "text", "objectives":[ { "id","kind","label","have","need","done" } ], "timeLeftS": n|null, "rewards":[...], "credit"? } ], "done":[ { "id","title","times" } ] }`. A `retired` quest (gone from the files) keeps its accept-time title, says it is no longer available, and shows raw counters (`kind` is ""). Labels are localised on the client.

**Dialog JSON.** `{ "v":1, "npc":{"id","name","role","town"}, "playerTitle": str|null, "nothingText": str|null, "entries":[ { "quest", "state":"offer"|"progress"|"report"|"locked"|"cooldown", "title", ... } ] }`. By state: `locked` carries `reason`; `cooldown` carries `timeLeftS`; the others carry `text`, `objectives`, `rewards`, `choice` (bool), `choices` (n, only when choice), `refuse` (offer only, the decline line) and `credit`?. `report` is the hand-in button. `nothingText` is the empty-giver line; `playerTitle` lets the skin greet the player by title.

**Objective** `{ id, kind, label, have, need, done }`. Kinds: `kill`, `loot`, `collect` (have = what the player carries now), `craft`, `deliver`, `harvest`, `build`, `talk`, `reach`, `escort`, `skill`. Counts are clamped to `need`.
**Reward** `{ kind, ..., chance? }` (`chance` only when under 100): `item {prefab,label,count}`; `skill_xp {skill,label,amount}`; `random {options}` (one is picked for the player); `choose {options}` (the player picks one at report-back; an option's position is the `TurnIn` index); an option is `item`, `skill_xp`, or, new, `flag`/`key`/`boost` carrying only `label` (a side to take). An unknown kind arrives with only `kind`: draw it generically or skip it, never fail.

**The two additions (peer's message, 2026-10-11).** (1) `credit` (string) on a dialog entry and on a journal quest, only when the quest names an author (286 community quests by Nomadicwar). Their plain UI shows "Quest by X" in the journal and the giver dialog; the accept notice text already carries " (by X)", so a skin that shows notices verbatim needs nothing more there. (2) `flag`/`key`/`boost` options with only a `label`. Test: `vq give tribes_i001e_the_tribes_united <you>`, then talk to the king's astronomer; two choices, "Stand with the clans" and "Stand with the fire-priests".

**Is it "almost what KG Marketplace uses"? Same ideas, not the same format.** The quest model was built so KG scripts can be imported once, offline (KG never runs beside VALtima): objective kinds map (Kill, Collect, Craft, Harvest, Build and Talk keep their names; Move becomes `reach`; KillAndCollect becomes `loot`; Use and Activate import disabled), rewards map (Item, RandomItem, Skill_EXP; SetCustomValue becomes `flag`), and cooldown, time limit, requirements and turn-in-at-another-NPC all have equivalents. But KG's authored format is 7-line `.cfg` blocks, VALtima authors YAML, and the JSON above is VALtima's own view model; KG has no JSON, its windows read KG's C# types inside KG Marketplace. VALtima adds what KG lacks and a skin must draw: a UO-style dialog with several entries and states per NPC, `choose_one` (including side choices), `refuse` text, `credit`, `playerTitle`, `nothingText`, `deliver`/`skill`/`escort` objectives, retired quests. Nothing of KG's code can be reused to draw ours, and VikingOS keeps leaving KG's own quest UI alone.

**If built (scope).** A third reflection bridge beside `Skin/ValtimaMode.cs` and `Skin/ValtimaTitle.cs`; `ClaimUi("VikingOS")` only while VALtima mode is active; a dialog window, a journal window, a tracker and notices; new art roles (`quest.dialog.frame`, `quest.journal.frame`) alongside the existing inventory, container, paperdoll and minimap roles, with the pictures in the VALtimaOnline art folder; the IMGUI lessons from the GIF panel apply (cursor claim, chrome-click handling, watchdog). A 0.11.0-sized feature, not a 0.10.x patch.

## 2026-10-11 (newest): VALtima quest windows BUILT, 42 more emoji names, a built-in KLIPY key, Hexium-only candidate (first labelled 0.10.0-beta.2, relabelled 0.10.0-rc.1 that evening - the STATE block above has the current fingerprints). NOT yet seen in a game window.

**What the user asked, verbatim.** "comtinue all fixs full imple" (after the plan and matrix; every recommended pick). Then, mid-build: **"J opens the quest journal checking off which quests to pin with transparancy to the display, obviously drag andgable"**. Then: **"set version for hexium only 0.10.0-beta.2"**. Readings: J is the journal key (VikingOS's own setting; VALtima's L keeps working too); each quest in the journal has a tick box that PINS it to the screen, any number of quests, kept per character; the pinned display is see-through and draggable. The version: Hexium manifest `0.10.0-beta.2`, plugin stays `0.10.0`, no Thunderstore package.

**What was built.** New files, namespace `BarrkUI.Quests`, folder `Quests/`:

| file | job |
|---|---|
| `QuestModel.cs` | Plain data (`QuestJournal`, `JournalQuest`, `QuestObjective`, `QuestReward`, `QuestDialog`, `DialogEntry`), `QuestJson` (a tolerant reader for the facade's two JSON documents: ignores unknown fields, defaults missing ones, locks to `"v":1`, caps every string and list, never throws, returns false on garbage) and `QuestText` (durations, reward phrases, objective lines, `Plain` to strip angle brackets for rich-text styles). No Unity and no BepInEx: it compiles standalone. |
| `QuestSelfTest.cs` | The 91 offline checks: the peer's two PINNED documents quoted from their `ApiTests.cs`, a dialog with report/locked/cooldown/credit/flag-key-boost options, a journal with retired/timed/odd rewards, documents wrong in every way, pins and tracker blocks. Run by `vikingos_questcheck` in game and by a scratch harness. |
| `QuestTracker.cs` | `QuestTracker.Build` (what the pinned panel shows: journal order, retired skipped, at most 8 quests, 4 objectives each with the cut counted, a status line "Ready - hand in to X" or "Time left: N", an overflow count) and `PinSet` (the set of pinned ids and its JSON text, 64 at most). Pure. |
| `QuestPins.cs` | Keeps the pins in `Player.m_customData["vikingos.quest.pins"]` (saved with the character, follows it between worlds, never networked); loaded when the character changes, pruned against every journal read (a finished, abandoned or failed quest is unpinned), written at once. |
| `ValtimaQuestBridge.cs` | The reflection bridge to `VALtimaOnline.ValtimaQuests` (found through plugin GUID `wubarrk.valtimaonline`; no compile-time reference). Binds EVERY member or none: refuses an API version other than 1 and a facade without `JournalRequested` (without it a claim would take away the player's way to open the journal). Events re-raised under try/catch per handler. `BindFacade(Type, plugin)` is split out so the real binding can be run in a harness. `JournalKeyPressed()` reads VALtima's own "Journal Key" config entry (found by name, section-independent) because while a VikingOS window holds the game's input VALtima's own `InputFree()` stops reporting its key. |
| `QuestWindows.cs` | State, claim, input, drawing: the dialog window and the journal window (both `GUI.Window`, draggable by the title, explicit rectangles in a measure-then-draw `Flow`, never GUILayout), `PinnedBlocks` for the HUD, the `MenuShowPatch`. |
| `QuestCheck.cs` | `vikingos_questcheck`: bridge state and why, the windows' state, the live journal and dialog read through the bridge and parsed with the same reader, then the offline checks (failures only). `vikingos_debug` has a `quests` line. |

Edits elsewhere: `UI/HudWidgets.cs` (widget id 4, `QuestTrackerId`, TopRight anchor, `DrawQuestTracker`; the click-grab skips points inside a quest window); `Configuration/ConfigManager.cs` (see Settings); `Plugin.cs` (Tick + PumpInputClaim in Update after the trade window's, Draw in OnGUI after the trade window, `MenuShowPatch` in `UiPatchTypes`); `SessionState.Reset` (calls `QuestWindows.ResetSession`); `ChatOverhaulWindow.OverOwnChrome` (the quest window's rect counts as VikingOS chrome); `Diagnostics.cs` (command + debug line); `Chat/EmoteNames.cs` (new) + `EmoteRenderer` + `EmojiPicker` + `EmojiAssets/emojimap.txt` (+42 lines). `Plugin.PluginVersion`/csproj stay `0.10.0`.

**How it behaves.**
- **The claim.** VikingOS takes `ClaimUi("VikingOS")` only when `VALtima Quest Windows` (9 - Compatibility, default ON) is on, the bridge is bound and `Skin/ValtimaMode.Active` (a VALtimaOnline world). VALtima's plain windows stay hidden while it holds it. It lets go the moment any of that stops being true, when the world ends, and on ANY fault in its own code (`Fail`: logged once, the quest UI goes straight back to VALtima, the VikingOS windows stay off for the session). A document it cannot read counts as a fault. If another skin holds the claim VikingOS leaves it alone and asks again every 2 s.
- **The dialog.** Opens when VALtima's `DialogChanged(npc)` arrives (the player spoke to a giver). Modal: `UIFocus` cursor + input tokens raised from Update; Esc and the Close button close it (and call `CloseDialog()`). Per entry: title, a state tag (In progress / Ready to hand in / Locked), the text, objectives (dot, label, count, thin bar), "Reward: ...", "Quest by X" (`credit`), Accept/Decline for an offer (the giver's refusal line shows after Decline), Complete for a report (greyed until every objective reads done; sends `TurnIn(quest, index)` where the index is the POSITION of the picked option in the `choose` reward), radio rows for a choice including label-only `flag`/`key`/`boost` options, locked reason, cooldown time.
- **The journal.** `Quest Journal Key` (9 - Compatibility, default **J**) or VALtima's own key (L) opens and closes it; the footer names the keys. Left: tabs Quests n/max and Finished n; each quest a row with a PIN TICK BOX at its left, a "ready"/"gone" tag; a hint under the list. Right: the selected quest in full (giver, hand-in, text, objectives, rewards incl. a choice listed in plain, time left, "Quest by X"), a **Pin to screen / Unpin** button and **Abandon** (armed: a second click abandons). Mouse wheel scrolls via `ZInput` (an IMGUI ScrollWheel event is taken instead if one arrives, never both).
- **The pinned display.** HUD widget "Quest Tracker" (6 - HUD Widgets, default ON; X/Y/Size in 8 - Window Positions; **Quest Tracker Opacity** default 0.45): a translucent panel in the player's panel colour (0 = no panel, text only), one block per pinned quest in the journal's order, objectives with green dots when done, "+N more pinned" past 8. Draggable by its face and resizable by the grip whenever the cursor is free (the journal open, the inventory, edit mode); hides with the HUD (Ctrl+F3); drawn only while VikingOS holds the claim; in layout edit mode with nothing pinned a stand-in is drawn so it can be placed. Right-anchored (fraction of the screen width = its right edge), default 0.985 / 0.30 like VALtima's own tracker.
- **Pause menu.** Vanilla's `Menu.Update` tests `Chat.instance.m_wasFocused` (the real input field), not the `Chat.HasFocus` that `UIFocus` patches, so the claim alone would let the Esc that closes a quest window also open the pause menu. `QuestWindows.MenuShowPatch` is a prefix on `Menu.Show` that skips it while a quest window is open and for the frame after one closed.
- **Notices.** VikingOS shows none: VALtima prints its own through the vanilla `MessageHud` whatever the claim, and also raises `Notice`, which VikingOS does not subscribe to.
- **Not drawn by VikingOS (tell the peer).** The bound-giver hover prompt "[H] Talk (has a quest)" lives inside the fallback's `QuestUi.OnGUI` behind `FallbackActive`, so it vanishes under a claim; H itself still works (`BoundGivers.Tick` runs regardless). Suggest to the peer: draw it outside `FallbackActive`, or expose the hovered giver on the facade. **Told 2026-10-11 ~19:00** (see the STATE block, item 4), with the one-line fix proposed (keep calling `DrawHoverPrompt` when `UiOwner != null && Ready`); their tracker also vanishes under a claim (`QuestUi.cs:146-158`), which is why VikingOS has its own pinned panel.

**Settings added** (all in the README's settings list; all in `PresetEntries` except the two switches): `VALtima Quest Windows` and `Quest Journal Key` (9 - Compatibility); `Quest Tracker`, `Quest Tracker Opacity` (6 - HUD Widgets); `Quest Tracker X/Y/Size`, `Quest Dialog X/Y`, `Quest Journal X/Y` (8 - Window Positions; the two windows' X/Y are the CENTRE of the window as fractions).

**Emoji.** `EmojiAssets/emojimap.txt` 1,871 → 1,913 lines (= gemoji's own alias count; the stem rule reproduces all 1,871 old lines, so the 42 new ones are trustworthy; every picture was already embedded). The names were untypeable because three copies of the name rule said 2-24 characters of `[A-Za-z0-9_-]`. `Chat/EmoteNames.cs` is now the one rule: 1-48 characters, `+` allowed; the closed form `:x:` takes one letter, the type-it-in-full completion still wants two (`:x` `:o` `:v` are faces people type on purpose and are never closed behind their backs). Harness (scratch, pure): every one of the 1,913 names round-trips through the closed and open regexes, 48 is a name and 49 is not, `10:30` `12:30:45` URLs `:)` `:-)` `:D` `:o` `:x` `:v` are untouched, a 160 KB hostile line scans in well under a second: 26/26.

**Verified, and how far.**
- The reader and the pin/tracker logic: 91 offline checks, all passing; a negative control (four deliberate mutations of the parser) failed 7 of them, so the suite bites.
- The bridge: a scratch harness ran the REAL `ValtimaQuestBridge.cs` against four fakes that are wrong in the four ways a facade can be wrong (another API version, no version, no `JournalRequested`, a `TurnIn(string,long)`) - all refused with the right reason - against a faithful fake (every command reaches the right method with the right arguments; the claim, another skin's claim, release; events; a throwing handler never reaches the facade), and against BOTH real `VALtimaOnline.dll` files (the repo's `bin/` build `c3dd0728…` and ADMIN's installed `c6770d17…`): binds, claims, events arrive: 29/29 each. (Run on .NET 8, not Mono.)
- Names: see Emoji.
- The mod builds with 0 warnings, 0 errors.
- **The run inside Valheim's own runtime (Mono) PASSED** on a scratch copy taken 18:15 (bridge, claim, events, journal key, the 91 offline checks; see the last paragraph for exactly what it did and did not cover).

**NOT verified - everything that is IMGUI.** No window, no panel, no checkbox, no wheel scroll, no drag-and-persist, no Esc-closes-without-the-pause-menu, no `Menu.Show` patch on a real client, no claim hiding VALtima's windows, no pins surviving a restart, no look. The drawing code was read line by line twice and uses only calls the other VikingOS windows already use, but it has never drawn a pixel. The honest expectation is that the logic is right and the first look will find layout nits (spacing, a clipped word, a row height).

**The user's checklist in ADMIN** (after the deploy go; ADMIN currently runs 0.10.0-beta.1, so this is also their first look at anything newer): (1) log shows `quests: bound to VALtimaOnline's quest facade (API version 1)` and `quests: VikingOS now draws VALtima's quest windows.`; `vikingos_questcheck` all green. (2) `vq give <quest id> <you>` or accept one from a giver (ADMIN's current VALtimaOnline `c6770d17`, 10-09, carries only `britain/first-steps.yml`: `britain_crier_news` (talk), `britain_warriors_boars` (kill 5 boars; needs the first), `britain_tailor_hides` (collect 5 deer hides); the givers are the NPCs with the roles TownCrier / WarriorGuildmaster / TailorGuildmaster in Britain, or a stand-in: look at an object and type `vq bind britain.towncrier TownCrier britain`): the dialog is VikingOS's gilt window, not VALtima's plain one; Accept works; Esc closes it and the pause menu does NOT open. (3) ONLY WITH THE NEWER VALtimaOnline PACKAGE (`c3dd0728` or later with `config/quests/nomadicwar`, not in ADMIN yet - the peer was asked on 2026-10-11 when it is staged; `c6770d17` has no `credit` and no side-choice options): the Savage Tribes side choice: `vq give tribes_i001e_the_tribes_united <you>`, talk to the king's astronomer: two radio rows ("Stand with the clans", "Stand with the fire-priests"), pick the second, Complete, check the server got index 1; "Quest by Nomadicwar" shows. (4) **J** opens the journal; tick a quest: the translucent panel appears on the right; drag it; resize with the corner grip; J / L / Esc close the journal. (5) Pin two or three quests, quit, come back: the pins are still there. (6) Text scale up (Theme > Text Scale) and a small window size: nothing clipped badly. (7) Turn `VALtima Quest Windows` OFF: VALtima's plain windows come back at once. Then arrange the screen and save it as "VALtima Online".

**Test recipes from the VALtima session** (their message of ~19:25; World 2 positions are x/z). (a) A plain offer: `britain_crier_news`, giver The Town Crier (`TownCrier@britain`): Sherman at (-30557.6, 720.9), Kiele at (-30443.6, 602.9), Aprille at (-30075.6, 894.9). A fresh character gets the offer on H; redo with `vq reset all <player>`; `vq why britain_crier_news <player>` explains a missing offer. (b) A choose-one ITEM reward: the shipped ones (`rebels_i009_britain` / `_trinsic`, WarriorGuildmaster@britain, Kendra at (-30717.6, 650.9)) are hidden and need 3 dungeon-boss kills before the hand-in, so use a server-layer test file `BepInEx/config/VALtimaOnline/quests/vikingos-test.yml` in a TEST profile (or ADMIN's config, with the user's go), then `vq reload`:

```yaml
givers:
  vt_crier: { role: TownCrier@britain }
quests:
  - id: vikingos_test_choose
    title: Choose your reward (VikingOS test)
    giver: vt_crier
    text: { offer: "Bring me one piece of wood.", progress: "Still waiting.", complete: "Pick one." }
    collect: { item: Wood, count: 1 }
    rewards:
      - coins: 10
      - choose_one:
          - { item: { prefab: BowHuntsman, count: 1 } }
          - { item: { prefab: ShieldBanded, count: 1 } }
```

Talk to a Britain crier, accept, carry 1 Wood, talk again: the hand-in shows the choice. (c) The Savage Tribes side choice: `tribes_i001e_the_tribes_united`, giver `pap_explorer` = Mapmaker@papua, Horace at (-6140.4, -40305.5); its one objective is to talk to `bri_noble_tribes` (Noble@britain, Calder, a wanderer near (-30437.6, 608.9)); the hand-in at Horace then shows the label-only choose_one ("Stand with the clans" / "Stand with the fire-priests"). Steps: `vq give tribes_i001e_the_tribes_united <player>` (it ignores gates), talk to Calder in Britain, `goto -6140 -40305` with devcommands, talk to Horace. To repeat: `vq reset tribes_i001e_the_tribes_united <player>` and `vq flag sided_with_the_clans off <player>` (or the fire-priests flag). **Their stage c:** plugin `7ba0397e90a6bcbadb398c5b89e7630c` (5,919,744 bytes) at `~/valheim-testbed/valtima-work/stage/2026-10-11-c/VALtimaOnline.dll`, quests = their `config/quests` (Britain + the 286 nomadicwar quests, with `credit` and label-only options), radar-world2; "Journal Key" unchanged. **Their words on the facade:** the hover-prompt fix draws `DrawHoverPrompt` under a claim when Ready, `QuestClient.Dialog == null` and InputFree is true (the same gilt text, no tracker); `tracked` is read by nothing else (NPC markers come from `QuestClient.MarkerFor`); the engine sets it on the first accept only when nothing is tracked (`QuestEngine.cs:385`) and moves it to the next active quest in order when the tracked one ends (~448); the player can change it with `Track`.

**Packaging.** `python3 fold-packages.py --only hexium` (the Thunderstore zip is left alone). **Current candidate (relabelled and rebuilt 19:16, see the STATE block): `HexiumDist/VikingOS-v0.10.0-rc.1-hexium.zip`, 5,073,272 bytes, md5 `28980c97337f9cb7a6796c352c1e1b9d`, inner DLL `037df77cf42cf20a3cd76b1173eab12e` (6,247,936 bytes; `bin/Release/net48/VikingOS.dll` = `HexiumDist/plugins/VikingOS.dll`).** Manifest: `VikingOS` `0.10.0-rc.1`, BepInExPack 5.4.2351, JsonDotNET 13.0.4. Every guard in the script passed. If the DLL changes (it will if the ADMIN look finds anything), rebuild, copy the DLL to `HexiumDist/plugins/`, and re-fold with `--force` - all of it is one script: `scratchpad/vikingos-rebuild.sh`, queued with `heavy.sh 3G <label> <script>` (session-only; the steps are build, copy, `python3 fold-packages.py --only hexium --force`, then the fingerprints); verify a live Hexium upload by the INNER DLL md5, because Hexium repacks. Superseded folds today: the beta.2 candidate at 18:43 (DLL `e1f04071…`, zip `f422dbda…`; file still on disk, never uploaded as far as known), and before it `818b128d…`, `f44105c8…` and the 18:3x one (DLL `ba783f73…` / zip `eacf7223…`), which were overwritten. Also in this DLL beyond the first fold: the pinned-overflow line; single-line clipped quest rows in the journal list; a draw watchdog (a quest window open for 20+ Updates AND 1.5 s without being drawn is closed; three trips IN A ROW - a drawn frame resets the count - hand the UI back to VALtima; the 18:3x build counted seconds only and would have tripped on one long frame, see the lessons); a line on screen when J or L is pressed and no journal has arrived ("No quest journal yet - the world may have quests switched off."), because while VikingOS holds the claim VALtima's own key is silent too; and the stray sentence taken out of the Quest Journal Key description.

**Deploying to ADMIN: `./deploy-admin.sh <dll>` (new, repo root; written and dry-run this session, NOT yet run for real).** It refuses unless Valheim's client is closed, the installed DLL is the expected `1bde26d8…` (so nobody else changed ADMIN underneath), and no `.bak` of that name exists; it keeps the old DLL as `VikingOS.dll.bak-1bde26d8` and REPLACES the file (temp name beside it, then `mv`), because Gale hard-links the plugin files to its cache. `--dry-run DIR` runs it against a throwaway folder (the three cases - installs, same build, unexpected DLL - were tested that way). Edit `EXPECT_PREFIX` after a deploy. It still needs the user's go each time.

**TRADE FINDINGS - analysis only, NO trade code was touched this session.** Read in `Trade/TradeEscrow.cs`, `TradeInbox.cs`, `TradeRpc.cs` against the VALtimaOnline session's two lines (their HANDOFF ~404-407):
- **(a) Session uids.** `TradeEscrow._deposits` is keyed by `party`, and `Deposit.Party`/`Partner` are the routed-RPC sender ids, i.e. `ZNet.GetUID()` of the client, which Valheim draws at random for EVERY join (the peer's own note: `ZDOID.UserID` is a session id, PLAYER-IDENTITY-FACTS.md). `PendingFor(party)`, `Collect(party, partner)` and `RPC_Claim` all match on those. So the moment either side reconnects, or the server restarts and everybody rejoins, the record names a uid nobody has any more: a matched trade's goods wait for a claimant who can never be found, and a refund is "addressed" to a dead uid. "Property waits however long it takes" is true and useless. The peer solved the same problem for the bank with `Identity.TryOfSender` (`Quests/Game/Identity.cs`, read-only): key = `peer.m_socket.GetHostName()` (the platform id Steam's ticket verified) + `":" + the character ZDO's s_playerID`; the listen-server host is `PlatformManager.DistributionPlatform.LocalUser.PlatformUserID` + `Player.GetPlayerID()`; a sender is only trusted if the package arrived on the peer's own `m_rpc`. A fix keys the escrow's durable records by that string and keeps the uid only for live routing.
- **(b) The ledger is durable, the inventory is not.** `TradeInbox.MarkApplied` writes `config/VikingOS/trade-inbox.json` at once, but the items the delivery just added to the inventory reach the character file only at the next save (Valheim's autosave is about every 30 minutes, or logoff). A crash in that stretch leaves the ledger saying "applied", the escrow acked and deleted, and the character without the goods: a LOSS the ledger then makes unrecoverable by refusing the redelivery. The header comment's "NOT AIRTIGHT" paragraph names only the few-millisecond window and calls everything else covered; a crash is the case it missed. The same root has a mirror on the deposit side: `Settle()` removes the items from the inventory and sends the deposit, but the removal is not durable either, so a crash before the next save returns the items to the player while the server already holds them: a DUPE (the peer's harness found 1 dupe and 1 loss in its 192 crash cases).
- **The fix is one idea applied twice: the durable records must live IN the character file.** `Player.m_customData` is saved with the character and is atomic with the inventory (VALtima's own client ledger lives there too: `valtima.q1.grants`). Receive side: the applied-delivery ids go in `m_customData` (the file ledger kept as a read-only fallback for old entries), and the ack is sent only after the character has been saved (`Game.instance` save path; with ServerCharacters the save goes to the server), so a crash before the save leaves the escrow holding and redelivering, and a crash after it leaves ledger and items together. Deposit side: an outbox record in `m_customData`, written in the same step that removes the items; the deposit is sent only after that save, re-sent from the outbox on the next login, and the escrow dedups by the deposit's id. Do not trust an ordering of two separate durable stores; the argument has to be re-derived from scratch (the memory `vikingos-trade-escrow-invariants` says so) and checked by a model that crashes at every step, the way the peer's 192 cases did.
- **Costs and unknowns.** It changes the wire (ids, a new ack timing) so client and server must match versions (the hard gate already forces that); it needs a forced character save API that works under ServerCharacters (not yet looked up); the host/single-player case is client and server in one process; and it needs a second player to prove, which a solo session cannot. Suggested order: (1) escrow keyed by stable identity, alone (server side, the commonest real failure: any reconnect); (2) ledger in the character + ack after save; (3) the deposit outbox. Each is a separate version.

**Scratch, not in the repo (session-only, recreate from this description if needed):** `questtest/` (the offline reader harness), `bridgetest/` (the bridge harness with the fakes), `nametest/` (the emoji names), `bootcopy/` (a copy of the repo with a throwaway `Quests/BridgeAutorun.cs` hooked into `Plugin.Update`; its DLL `f072f880…` is the one in the profile below).

**The real-Valheim (Mono) check of the bridge and the reader RAN and PASSED - 2026-10-11 18:30:03-18:30:29 (26 s), through `heavy.sh 6G vikingos-questbridge-boot`.** The machine-wide `heavy.lock` had been held since about 18:15 by a leaked `tail -F` (pid 485445) from the VALtimaOnline session's capture script; its owner killed it at about 18:30 and says their scripts will close fd 9 on log followers from now on. The run was `VIKINGOS_QUESTBRIDGE=1 boot-check.sh vq-boot 2761 360` on the throwaway dedicated-server profile `~/valheim-testbed/profiles/vq-boot` (base profile + the peer's `agentI-quests` VALtimaOnline 0.0.18 + JsonDotNET/YamlDotNet + the scratch VikingOS `f072f880…`). Verdict **`QUESTBRIDGE-RESULT: PASS`**, 13 `ok` lines: the facade found through the Chainloader and bound (API 1, journal key L); `Ready` readable (false on a server); no journal or dialog text; the claim taken, another skin's claim respected, ours taken once it lets go, and given back; the facade's events reach VikingOS under Mono (changed 1, journal 1, dialogs 2); `CloseDialog` with none open is false and harmless; an empty quest id refused before it is sent; VALtima's journal key found in its own config; the 91 offline checks pass under Mono. **What it did not cover:** the scratch copy is byte-identical to the repo for `ValtimaQuestBridge.cs`, `QuestModel.cs`, `QuestPins.cs`, `QuestCheck.cs`, `EmoteNames.cs` and `ConfigManager.cs`, but it was taken at 18:15, BEFORE the 18:16 edits to `QuestTracker.cs` (the pinned-overflow counter: `Build` gained `out int more`) and `QuestSelfTest.cs` (its checks are still 91), `QuestWindows.cs` (watchdog, clipped rows) and `HudWidgets.cs` (the overflow line). The tracker change is pure and passes on .NET 8 (91/91); the other two are drawing, which a server never runs. So this proves nothing about drawing. To rerun: refresh the profile's `Wubarrk-VikingOS` folder from a build of the repo plus the throwaway `Quests/BridgeAutorun.cs` hook in `Plugin.Update` (scratch only, never commit it), then `heavy.sh 6G <label> run_vq_boot.sh`; the verdict is in the profile's `BepInEx/LogOutput.log` (grep `QUESTBRIDGE`).

## 2026-10-11 (earlier): TWO PACKAGES — Hexium split off as `VikingOS` 0.10.0-beta.1; Thunderstore stays `VikingOS_BETA` 0.10.0

The user: **"hexium package needs to be split off, remove the beta from the mod name, keep beta in the readme, flag manifest v 0.10.0-beta only hexium supports this, so its important to have the 2 packages"**, then **"also update the depo to 2351"**, then **"0.10.1-beta.1 must have a number, bepinex stays 0.10.0 no adds"** (corrected at once to **0.10.0-beta.1**): the Hexium version needs a number after "beta", and the plugin's own version stays plain 0.10.0. This supersedes the older "HEXIUM-ONLY from 0.9.7" package notes further down.

**THE RULE (flagged as asked).** Only Hexium accepts a pre-release suffix in `version_number`, and it needs a number: `-beta.1`, `-beta.2`, … (one per Hexium submission of the same release). Thunderstore takes plain Major.Minor.Patch and nothing else, so a `-beta` manifest must never go to Thunderstore. Every release is therefore TWO packages:

| | Hexium | Thunderstore |
|---|---|---|
| manifest `name` | `VikingOS` (BETA dropped) | `VikingOS_BETA` — the live package identity; a name cannot change, a rename would be a second listing |
| manifest `version_number` | `0.10.0-beta.1` | `0.10.0` |
| BepInExPack dependency | `5.4.2351` (the latest on Thunderstore, checked 2026-10-11) | `5.4.2350` — the live 0.10.0 is frozen |
| zip | `HexiumDist/VikingOS-v0.10.0-beta.1-hexium.zip`, md5 `a084842c…`, 5,038,462 bytes (an earlier build named `…-beta-hexium.zip`, version without the number, was never uploaded and is gone from the folder) | `ThunderstoreDist/VikingOS-v0.10.0-thunderstore.zip`, md5 `f2cc3b23…`, 5,038,460 bytes — the file that is live, moved here from `HexiumDist/VikingOS-v0.10.0-hexium.zip` |
| README | shared; still says OPEN BETA (the notice box and the Status badge) | the published copy, unchanged |

The DLL is the same in both (`1bde26d8…`). It still reports plain 0.10.0 to BepInEx and to the version handshake (the user: "bepinex stays 0.10.0 no adds"); the `-beta.1` lives in the Hexium manifest only, and the script refuses a suffix on `Plugin.PluginVersion`.

- **Layout and tool.** `HexiumDist/manifest.json` is the Hexium manifest. **New `ThunderstoreDist/manifest.json`** is the Thunderstore one (byte-identical to the published `a22f3474…`). README, CHANGELOG, LICENSE, icon and `plugins/VikingOS.dll` are shared from `HexiumDist/`. **New `fold-packages.py` (repo root)** builds both zips (`--only hexium|thunderstore`, `--out-dir DIR`, `--force`), deterministically, and refuses to fold if: the Thunderstore version is not plain X.Y.Z; the Hexium version is not X.Y.Z-beta.N (N a whole number from 1, X.Y.Z equal to the plugin version); `Plugin.PluginVersion` carries a suffix; a name is wrong; the csproj `<Version>` and `Plugin.PluginVersion` disagree; the staged DLL is not the one in `bin/Release/net48`; or a description is over 250 characters. An existing zip is left alone unless `--force` (published versions are frozen). Proved before trusting it: it rebuilt the live Thunderstore package **byte-for-byte** (`f2cc3b23…`), and each guard refuses its bad case in a scratch copy. `.gitignore` also ignores `ThunderstoreDist/*.zip` now.
- **README.** The Dependencies list said BepInExPack `5.4.2333` (stale since 0.9.9); it now says `5.4.2351`. Beta wording untouched.
- **To upload.** The Hexium zip goes to Hexium and the Thunderstore zip to Thunderstore, never crossed. The Hexium submission "waiting on review" is the OLD one (`VikingOS_BETA` 0.10.0); the user replaces it with the new zip. The new name is a NEW Hexium listing (`Wubarrk/VikingOS`), not an update of `VikingOS_BETA`. Verify it once live by the inner DLL md5 (`1bde26d8…`), because Hexium repacks.
- **Thunderstore and 2351.** The live 0.10.0 cannot change its dependency. 2351 reaches Thunderstore with **0.10.1**: bump `Plugin.PluginVersion`, csproj `<Version>` and both manifests (Thunderstore `0.10.1`, Hexium `0.10.1-beta.1`), set the Thunderstore dependency to 2351 in `ThunderstoreDist/manifest.json`, rebuild, run `fold-packages.py`. The script prints a note while the two dependency lists differ.
- **Heads-up for players.** Both listings are the same mod with the same plugin GUID, so a profile with both installed loads one and skips the other with a BepInEx warning. A README line telling people to install one of the two was NOT added (not asked); offered.
- Nothing here is committed (`fold-packages.py`, `ThunderstoreDist/`, the manifest, README and `.gitignore` edits sit on top of the existing uncommitted work).

## 2026-10-11 (just before): 0.10.0 is PUBLISHED — Thunderstore live and verified, Hexium waiting on review; still not committed

The user: "deployed to hexium(waiting on review) and thunderstore". **This supersedes every "not uploaded" line below.**

- **Thunderstore: live, verified by download-back.** `Wubarrk-VikingOS_BETA` 0.10.0, uploaded 2026-10-11 19:02:59 UTC (`thunderstore.io/api/experimental/package/Wubarrk/VikingOS_BETA/`; zip at `thunderstore.io/package/download/Wubarrk/VikingOS_BETA/0.10.0/`). The downloaded zip is 5,038,460 bytes, md5 `f2cc3b23…`: **byte-identical to `HexiumDist/VikingOS-v0.10.0-hexium.zip`**, all six entries identical, inner DLL `1bde26d8…`, changelog without 0.9.11. Thunderstore serves the uploaded zip unchanged (Hexium does not), so the zip md5 is a valid check there. Dependencies as in the manifest: BepInExPack 5.4.2350, JsonDotNET 13.0.4.
- **Hexium: waiting on review.** Not verifiable yet. When it is live, download it back and compare the *inner DLL* md5 (`1bde26d8…`), because Hexium repacks zips.
- **0.10.0 is now frozen.** Never re-fold the zip under a published version; any further change ships as 0.10.1.
- **Not committed, not tagged.** HEAD is still `5389474` (0.9.6) and 43 files differ from it, so the published 0.10.0 cannot be reproduced from git. The usual release step (commit, tag, GitHub release carrying the zip via `gh`, authed RGlabs84) has not been asked for.
- **ADMIN still runs 0.9.12 `b3e14167…`.** As far as this session knows, 0.10.0's GIF panel, its "Search KLIPY" field and the emote hover zoom have not been in any game window. If a player reports a problem, `vikingos_gifcheck` and `vikingos_debug` are the first things to ask for.
- **The public build has no built-in KLIPY key** (`GifSearch.BuiltInKey` is empty), so players can see shared GIFs but each must set `GIF Search API Key` to search until the user has production access and the key is pasted in. That change is 0.10.1's work.
- **For the next fold:** the README's Dependencies list still says `denikson-BepInExPack_Valheim-5.4.2333`; the manifest has depended on 5.4.2350 since 0.9.9. Cosmetic; fix it in 0.10.1, not by touching 0.10.0.

## 2026-10-11 (earlier): emoji credit added, README fixed, KLIPY's required "Search KLIPY" field added — 0.10.0 re-folded around a new DLL `1bde26d8…`

The user: "give the emoji credit", then "fix the readme", then "give me a link for the api stuff", then (on my offer) **"add the search klipy"**.

- **Where the emoji art comes from (verified this session, not remembered).** Static: all 3,838 `EmojiAssets/twemoji/*.png` are byte-identical to `jdecked/twemoji` tag **v15.1.0** `assets/72x72` (full md5 comparison against the GitHub tarball: 3,838 identical, 0 differ, 0 extra) — Twemoji graphics are **CC BY 4.0**, used unmodified. Animated: 154 of the 160 `EmojiAssets/anim` GIFs are Google's **Noto Emoji Animation**, resized to ~64 px by our codec — **CC BY 4.0** (Google Developers Blog: "The artwork is available under the CC BY 4.0 license"; google/fonts#7011: a Google Fonts maintainer says attribution anywhere reasonable, such as the app's website or GitHub page, is enough). **The old csproj comment said "Apache 2.0 upstream" for the animated set. That was wrong** (Apache/OFL is the *static* Noto Emoji repo); the comment is corrected. The other 6 (`skol chop huzzah longboat dwarfrage vikingdance`) are our own, made by `EmojiAssets/make_stock_emotes.py`. `emojimap.txt` is gemoji-derived (MIT, © 2019 GitHub, Inc.).
- **Credit added.** `HexiumDist/LICENSE.md` (and the identical root `LICENSE.md`) now end with a "Third-party notices" section: Twemoji, Noto Emoji Animation with its "changes made" line, gemoji, the original art. The README gets a **Credits** section before the sign-off, a credit sentence in the emoji section, and the License line now says the emoji pictures keep their own licences. **If the emoji set ever changes (a new Twemoji version, more animations), change LICENSE.md, the README Credits and the csproj comment together.**
- **README fixes.** (1) Line 17 said "No textures ship with this mod", false once 3,838 PNGs and 160 GIFs are counted; it now says the *interface* ships no textures and the only pictures are the credited emoji. (2) The GIF how-to's bare "partner.klipy.com" is now a link to the KLIPY Partner Panel plus KLIPY's quickstart.
- **"~1,900 emojis" is NOT stale — I was wrong to call it that (the note further down says so too).** `emojimap.txt` has 1,871 shortcodes → 1,829 distinct pictures; 3,838 is the PNG *file* count. 2,009 of those PNGs (2.05 MB of the 6.1 MB DLL) are reached by no shortcode, and nothing else in the code loads them, so they are dead weight if anyone wants to trim the DLL. Not touched; the `Embedded Emoji Library` setting text is therefore also fine.
- **KLIPY attribution page read** (`docs.klipy.com/attribution`; the docs are client-rendered, but every page has a plain-text twin at `<page>.md` and the site has `/llms.txt`). **REQUIRED: "Search KLIPY" as the default placeholder text in the search input.** Optional: a KLIPY watermark on the shared-content card; a visible "Powered by KLIPY" mark wherever KLIPY content is shown (the panel footer has the text). Logo pack: the Drive folder linked from that page. **Our `/gif` search runs in the chat input, which has no placeholder, so the one required item was unmet — now ADDED (the user: "add the search klipy").** `GifKlipy.SearchPlaceholder = "Search KLIPY"`; `GifPicker.DrawSearchField` draws a search field under the title row, styled with the theme's `Field` look: the words typed after `/gif ` (`_typed`) when there are any, "Search KLIPY" in muted italics (`Placeholder()`, a cached copy of `GiltFrameTheme.Field`, rebuilt when the theme replaces its styles) when there are none. It is a mirror, not a second input (the file's header explains why there is no real IMGUI field); a press on it is a press on VikingOS chrome, which `ChatOverhaulWindow.TrackChromeClick` already answers by handing focus back to the chat input, so no click code was added. Shown with or without a key. The panel got taller by the field's row (`S(26)+4`) so the grid keeps its size; the grid area is now `top → body.yMax - footerH - 6`. `vikingos_gifcheck` has one more offline check (the text is exactly "Search KLIPY"; the standalone harness has it too and passes). Build 0 errors, 0 warnings; "Search KLIPY" confirmed in the DLL's string heap; the headless Valheim run was NOT repeated for this DLL (the change is IMGUI draw code plus a constant). **Never seen in game:** the field's look (13 pt `Field` text in an `S(26)` row, clip/padding), that a click on it returns the caret to the chat line, that the taller panel still fits at small resolutions (it clamps to the screen like before).
- **Changelog: `[0.9.11]` removed** (the user: "remove 0911 from the changelog or simple label internal build only"). It was never public (only ADMIN ran it, `b00a685c…`), it held one "Art update" line, and the 0.10.0 "Art update" line said "now also covers…", which only made sense if 0.9.11 were public. That sentence is folded into the 0.10.0 line, which now stands alone. The label option is a one-line swap if the user prefers it (`## [0.9.11] — Internal build only`). `HexiumDist/VikingOS-v0.9.11-hexium-UO.zip` is left where it is (an internal artifact, not in the changelog).
- **Zip re-folded three times today after the first fold `614ce995…`:** docs only (`06df3275…`, DLL `431ef105…`), then around the new DLL (`9069e211…`), then after the changelog change: `HexiumDist/VikingOS-v0.10.0-hexium.zip` md5 `f2cc3b23…`, 5,038,460 bytes, the standard six entries, inner DLL `1bde26d8…` (6,148,608 bytes) equals `bin/Release/net48/VikingOS.dll` and `HexiumDist/plugins/VikingOS.dll`, inner README/LICENSE equal the files on disk, `unzip -t` clean. **The deploy candidate for ADMIN is now `1bde26d8…`, not `431ef105…`.** Not uploaded, not committed, not deployed; ADMIN still runs 0.9.12 `b3e14167…`.

## 2026-10-11 (before that): 0.10.0 gains GIF search (KLIPY) — built, headless-verified in Valheim's runtime, NOT yet seen in the game UI

The user: "make it EASIER to send Gifs, maybe we rope in a gif search similar to discord?" then, asked about trust and keys: **"internet with nsfw filter"**. So: open internet search, filtered, not server-curated. v0.10.0 is the headline release for it.

**Provider and why (read `memory/gif-search-klipy-constraints.md`).** Tenor's API is dead (keys stopped 2026-01-13, API ended 2026-06-30). KLIPY is the free successor: `content_filter` off/low/medium/high per request (we always send one, default `high`), several renditions per GIF (`file.{hd,md,sm,xs}.{gif,jpg,...}`), free keys. **KLIPY's integration requirements forbid server-side requests, proxying, caching and re-hosting without written approval**, so there is no server-mediated search: the sender's own client searches, the share carries a validated KLIPY URL, and every viewer's client downloads the picture itself. Nothing touches disk. The server relays a short address. A bad API key is answered with HTTP **404** and `{"result":false,"errors":{"message":["The provided API key is invalid."]}}`, not 401. KLIPY's CDN answers a missing picture with a placeholder GIF and a 200.

**What the player sees.** `/gif cat dance` or the new **GIF** button (strip, both placements) opens a panel above the chat: thumbnails (24 a page, "More"), hover a tile to watch the animation in a popup, click to send, **Enter sends the first result**. A shared GIF arrives as a light-blue link in the chat line ("sent a GIF 🎬 Title") and **pops up big and animated above the chat window for 7 s** (`GifPeek`, `Auto-Show Shared GIFs`), even with the chat hidden; hovering the link shows it again. The search box is the chat input itself (EmojiPicker's header explains why there is no IMGUI text field); a 0.55 s pause runs the search. The panel is "open", not "while focused", for the same click-defocus reason the emoji grid is (`GifPicker` header).

**Files (all `Chat/`).**
- `GifUrlGuard` (pure): KLIPY media allowlist (`static.klipy.com`, `static1`, `static2`; https only, default port, no userinfo/query/fragment, `[A-Za-z0-9._/-]` path, `..` `%` `\` rejected on the text *as written*, because `Uri` silently normalizes them), key/slug patterns, `Title()` sanitiser (no `<>`, no U+E000–F8FF sentinels, no controls/surrogates).
- `GifKlipy` (pure): request URLs, `CleanQuery`, `TryParse` (lenient numerics, ads/odd items skipped, picks `xs.jpg` thumb, `xs.gif` preview, `sm.gif` share unless over 1.5 MB then `xs`), `ReadErrorMessage`.
- `GifHttp`: UnityWebRequest coroutine GET/POST, 12 s timeout, no redirects, byte cap checked against Content-Length *and* downloaded bytes, optional error body.
- `GifMedia`: `GifAsset` (textures, delays, playback) + the cache: ≤6 parallel downloads (2 animations), GIF decode on the thread pool, texture upload 6 a frame, 64 MB budget, 90 s idle eviction, failed assets retry after 15 s. `Request()` hits the cache before parsing any URL.
- `GifSearch`: key (config, quotes trimmed; `BuiltInKey` empty in source), phase machine, numbered requests (stale answers dropped), friendly errors, anonymous `customer_id` GUID in a hidden config entry, share-trigger ping.
- `GifShareCache` + `GifShareProtocol`: ids `{origin:x}-g{counter:x}` (the `g` separates them from item ids); rides `ItemShareProtocol` (its escape chars are now `internal`; `ResolveLinks` hands GIF ids to `GifShareProtocol.ResolveFragment`).
- `GifShareRpc`: `VikingOS_ChatGif` (version 1: id, url, slug, title, w, h). **Registered via `GifShareRpc.RegisterPatch` in `Plugin.PatchTypes`** (I nearly shipped without that line). Receiver validates everything, ignores the sender's chat text and rebuilds it, 1.5 s per-sender cooldown, skips recipients with `filterText`. `ChatRelay` logs `+gif` lines.
- `MediaPopup` (shared drawer; the emote hover zoom now uses it too), `GifPeek`, `GifPicker`, `GifCheck`.
- Edits: `ChatOverhaulWindow` (button, strip maths `HStripShares` 4.75→5.75 and one more gap, in-use/claim/chrome/reset hooks, GIF link hover, peek call before the visibility early-outs), `ChatCommands` (`/gif`), `Plugin` (patch list, `GifPicker.Watchdog`, `GifMedia.Pump`, `GifPicker.Tick`), `SessionState.Reset`, `ConfigManager`, csproj (`UnityEngine.UnityWebRequestModule`).
- **Settings (5 - Chat).** Local: `GIF Search API Key`, `Show Shared GIFs`, `Auto-Show Shared GIFs`, hidden `GIF Customer Id`, plus the earlier `Zoom Emotes On Hover`. Server-owned: `Allow Shared GIFs` (default on), `GIF Content Filter` (Low/Medium/High, default High, no Off).

**Verified.** (1) Standalone .NET 8 harness (scratch `guardtest/`): URL guard against ~30 hostile addresses, title/key/slug rules, request URLs, parser on a hand-built response in KLIPY's documented shape, error-message reader — all pass. Real KLIPY GIFs (90 px/15 frames, 220 px/15 frames) decode with the in-house `GifDecoder` in ~8 ms. (2) **Inside Valheim's own Unity/Mono runtime on this Linux machine** (testbed profile `~/valheim-testbed/profiles/gifcheck`, headless dedicated server, shared `heavy.sh` lock): 23 hostile addresses refused under Mono's `Uri`; payload round trips and spoof/hostile-payload drops; link resolution; **HTTPS via UnityWebRequest works**; the byte cap aborts a big download; the API answers a bad key and the message is read; a still and a 15-frame GIF went through the real download → thread-pool decode → texture pipeline to Ready. That is `vikingos_gifcheck`, which now ships as a permanent diagnostic (`vikingos_gifcheck send` shares KLIPY's documentation example GIF with yourself through the real send path — the whisper-test trick — so the receive side can be seen with no key and no second player).

**NOT verified — needs the game.** Everything IMGUI: the panel's layout and click handling (tile click after the chat defocus; Enter sending the first result; the text restore after Enter), the strip with six buttons, the peek popup position and timing, hover on the GIF link, Esc/click-away, the cursor/input claims and watchdog, the setup message. Also never run: a *real* search (no key available to me), a second player receiving a GIF, `RegisterPatch` actually running on a client's `Chat.Awake`.

**The user's steps (Claude cannot do these).** (a) Register VikingOS as an app at partner.klipy.com (Partner Panel → API Keys), test with the testing-mode key (100/hour), then request **production access** and paste the key into `GifSearch.BuiltInKey` for zero-setup players; (b) KLIPY's attribution rules are now read (see the newest entry): the one REQUIRED item, the "Search KLIPY" placeholder, is now in the panel as a search field under the title (never seen in game); the logo and watermark are optional; (c) the in-game check list above.

**Bugs the verification found (all fixed):** (1) `GifShareRpc.RegisterPatch` was not in `Plugin.PatchTypes`, so `VikingOS_ChatGif` would never have been registered — found by reading, confirmed fixed by the debug-log line `health: OK  GIF sharing  -  VikingOS_ChatGif registered for this session` in the headless run; (2) the byte cap was only checked while a download was still running, so a download that finished before the first poll slipped past it — found by the headless run failing the "10 KB limit refuses a 70 KB GIF" check once in two runs, now judged on the arrived bytes too; (3) KLIPY answers a bad key with HTTP 404, not 401, so the first error text would have said "could not find that" — found by probing the live API with a dummy key; (4) the emote zoom would have popped over the link's own clapper emote — now stands down over a GIF link. Third and last headless run: **24 passed, 0 failed**.

**Test scaffolding:** `Chat/GifCheckAutorun.cs` and its `Plugin.Update` call were temporary (set `VIKINGOS_GIFCHECK=1` to run the self-test at startup on a headless server). They are removed; the final DLL contains neither string (checked with `strings`). Re-adding them for another headless run is the way to re-test (profile `~/valheim-testbed/profiles/gifcheck` was built from `final-VikingOS` + the test DLL, and deleted afterwards; `boot-check.sh <profile> <port> 300 GIFCHECK` under `heavy.sh`).

**Final artifacts (not deployed) — SUPERSEDED, see the newest entry:** this entry's DLL was `431ef105…` (6,148,096 bytes); after the "Search KLIPY" field it is `1bde26d8…` (6,148,608 bytes) in `bin/Release/net48` and `HexiumDist/plugins`, and `HexiumDist/VikingOS-v0.10.0-hexium.zip` is md5 `f2cc3b23…` (5,038,460 bytes, standard six entries, inner DLL verified). ADMIN still runs the 0.9.12 build `b3e14167…` (no zoom, no GIFs). Not uploaded anywhere. Not committed. The package description now ends "…drag-and-drop item sharing and GIF search." (240 of Thunderstore's 250 characters).

**Known side effect:** the horizontal chat bar has six buttons now, so its measured minimum width grew; `ReconcileChatWidth` will widen an existing chat box once to match, for players on the Top/Bottom placement.

## 2026-10-11 (earlier): 0.10.0 — hover-to-enlarge emotes, built and folded; NOT yet deployed, NOT yet seen in game

The user wanted something real for the general userbase ("give them something"), then: "v0.10.0 here we come." 0.9.12 never shipped anywhere, so the version is now **0.10.0** in all three places (`Plugin.PluginVersion`, csproj `<Version>`, `HexiumDist/manifest.json`); the 0.9.12 changelog entry became the 0.10.0 entry and the unshipped 0.9.12 zip was deleted.

- **The feature:** hover an emote/GIF in the chat log → a large animated copy pops up beside the cursor, decoded from the emote's own bytes at native resolution (all frames, own delays), not stretched from the 56px/48px atlas cell (which is what caps `Emote Size`). Trigger is hover only (the user's pick; no click mode). Code: `DrawEmoteZoomTooltip` and helpers in `Chat/ChatOverhaulWindow.cs`, next to `DrawLinkTooltip` and called right after it (so it inherits the same gating: chat focused or in use). `EmoteRenderer` now keeps `_sourcesByName` (filled in `BuildRoutine`) with `TryGetSource`, and `LoadImage`/`FlipRows` went from private to internal. Hit-test is `TMP_TextUtilities.FindIntersectingCharacter`; this TMP build has no `spriteAsset`/`spriteIndex` on `TMP_CharacterInfo`, the sprite is `info.textElement as TMP_SpriteCharacter` (animated frames are named `name~N`, base name recovered by cutting at `~`). GIF frames from `GifDecoder` are top-down and get one flip before `SetPixels32`; static PNGs via `LoadImage` need none. Textures are destroyed on every hover change. New setting `Zoom Emotes On Hover` (`5 - Chat`, default on, not in `PresetEntries` — a behaviour toggle like `Complete Typed Emoji`).
- **Build:** 0 errors, 0 warnings, DLL `df225490…`. Folded `HexiumDist/VikingOS-v0.10.0-hexium.zip` (md5 `92fae345…`, 5,013,868 bytes, standard six entries, inner DLL verified). **The `-UO` suffix is dropped on this fold** — it is a public release now; this reopens decision row 11 (the user asked "why a special uo version?" and called the UO skin a hidden feature). Say so if they want it back. Not uploaded.
- **ADMIN still runs the 0.9.12 build `b3e14167…`** (no zoom). Deploying `df225490…` needs the user's go; the previous DLL would be kept as `.bak-b3e14167`.
- **Never run in game.** Unverified: that the hit-test lands on the sprite (not the line), that animated frames resolve to the base name, orientation of GIF frames, popup position/clamp, and that nothing flickers when the cursor crosses between two emotes.
- **Open, the user's call — GIF search "like Discord":** not started. Needs a third-party GIF API (key handling/terms), and, bigger, a new way to broadcast arbitrary internet media to every client — today GIFs only come from the server admin's curated folder, so open search-and-send would bypass that curation (moderation/NSFW) and make every client decode untrusted GIF bytes with our own decoder. Recommendation sent to the user; nothing built.
- **Also noticed (RESOLVED later the same day, see the newest entry):** the missing Twemoji / Noto attribution is fixed. The "~1,900 emojis" worry was a mistake of mine: 3,838 is the PNG file count, the shortcode count is 1,871, so the text is right.

## 2026-10-11 (later): 0.9.12 folded and deployed to VALtima Online - ADMIN

The user: "get the admin profile completely ready, update to a new version if you have too." 0.9.11 was never uploaded anywhere public (decision row 9 always planned to fold 0.9.12 before any upload, once the reader change and the own-art route landed — both now have), so bumping was the right call rather than reusing a spent version.

- **Version bumped 0.9.11 → 0.9.12** in the three places that must agree: `Plugin.PluginVersion`, `BarrkUI.csproj` `<Version>`, `HexiumDist/manifest.json` `version_number`. All three verified.
- **CHANGELOG.md, then trimmed:** the user's call (2026-10-11) — the whole UO art skin is "more of a hidden feature for us to use," not a pitch for the general userbase: `Auto` only ever draws anything in a world running VALtimaOnline, so it's functionally invisible to every player who doesn't run that mod alongside this one, and nothing in this batch (paperdoll, containers, the radar picture, the ring frame) does anything without it. Checked for anything general-purpose hiding in there for everyone else — there isn't any. Both the 0.9.11 and 0.9.12 entries are now one plain "Art update:" line each, not a feature pitch (0.9.11 was never uploaded anywhere either, so re-editing it is free). README's settings-table line for `UO Art Skin Mode` was left as it was — it already read as plain reference material, not promotional copy.
- **Build**: `dotnet build -c Release --no-incremental`, 0 errors, 0 warnings. `bin/Release/net48/VikingOS.dll` and `HexiumDist/plugins/VikingOS.dll` are both `b3e14167…`, 6,087,680 bytes.
- **Folded, then re-folded after the changelog trim**: `HexiumDist/VikingOS-v0.9.12-hexium-UO.zip`, md5 `19abf46d…` (first fold `bdff84a9…` is superseded, the changelog text was the only difference), 5,012,246 bytes, the standard six entries (manifest.json, README.md, CHANGELOG.md, LICENSE.md, icon.png, plugins/VikingOS.dll), 1980-01-01 timestamps like every prior fold. Inner DLL verified `b3e14167…` in both folds, matching the loose build exactly. Not uploaded anywhere — this was a local fold for the ADMIN deploy, not a public release.
- **Deployed to VALtima Online - ADMIN** (`BepInEx/plugins/Wubarrk-VikingOS_BETA/VikingOS.dll`), Valheim confirmed closed first. The prior build (`0c936462…`, 0.9.11) is kept as `VikingOS.dll.bak-0c936462` — no existing `.bak` name was overwritten, the rule held. New file verified `b3e14167…`, 1 link, 6,087,680 bytes. The profile's bundled docs (CHANGELOG/README/LICENSE/manifest, still Gale's original 0.9.10-era copies) were left alone, matching how every prior deploy to this profile only ever swapped the DLL.
- **What this actually lights up in ADMIN right now**: the runtime `uo-art` folder already has `window`/`plaque` on `own-paperdoll-frame` and a mapped `container.panel` role (checked in `~/.config/unity3d/IronGate/Valheim/VALtimaOnline/uo-art/manifest.json` and `skin.json`), so the paperdoll and container skin — built earlier but never run in game — should now actually draw, not just the inventory and minimap frame. This is the first time either has been loaded in a real game session.
- **What it does not yet show**: no `radar-world2` item exists in that runtime manifest yet (the peer's build with it is still a few hours out, per their last message), so the small minimap's map stays Valheim's own there — expected, by design, not a bug to chase.
- **Known pre-existing cosmetic quirk, not touched**: Gale's own package-manifest copy for this profile still reports an older version number in Gale's UI (it tracks its own install record separately from the hand-deployed DLL); every prior hand-deploy to this profile left the same mismatch, and fixing it would mean letting Gale manage the DLL again, which the standing rule says not to do.
- **Still open, same as before**: the in-game check itself (does the paperdoll sit correctly in the arch, does drag-to-turn still work, do the container and inventory panels look right, does turning the skin off cleanly restore AzuEPI's own layout) has not been run. That's the natural next step once someone is actually in the game.

## 2026-10-11: radar-world2, a second radar item for World 2 (seed `ValtimaE1`)

The user gave the seed for the peer's new test world: `ValtimaE1` ("World 2", Trammel + Felucca in one world), not `UltimaVal`. The user's first instinct was to retag `radar-facet1`'s `world_seed` to `ValtimaE1`; the peer (`valtimaonline-d4`) correctly refused — `radar-facet1` is UO's Trammel radar under one fixed facet transform (4 m canvas pixels, one `canvas_origin`), and World 2 breaks every assumption in it (8 m canvas pixels, each landmass hand-moved, Felucca rotated 180° and placed east, 2 m town cores). Retagging would draw Britannia's coast kilometres off. `radar-facet1`'s `world_seed` stays `UltimaVal`, unchanged.

Agreed instead (the user's go): a second, independent radar item, **world-shaped** instead of facet-shaped. Built this session, not deployed:
- `UoArtSkin.ManifestItem` gained `world_min_m` and `world_max_m` (`double[2]`, the picture's SW/NE corners in world metres). `world_seed` is shared with the existing facet shape.
- `MinimapSkin.cs`: `RadarIds = { "radar-facet1", "radar-world2" }`. `ActiveRadar()` picks whichever known item's `world_seed` matches the loaded world. `Picture()` now also keys its cache on which radar item composed it (`_pictureRadar`), not just art generation and coverage — needed once two radar items can be active across a session. `Compose` split into `ComposeFacet` (unchanged facet-tile math), `ComposeWorld` (new: edges read straight from `world_min_m`/`world_max_m`, row 0 = north, same convention as the facet item), and a shared `Sample` that both call.
- Build: 0 errors, 0 warnings. `bin/Release/net48/VikingOS.dll` is `58f237b8…`. `HexiumDist/plugins/VikingOS.dll` restored to the folded `2adb31f4…` afterward (the dev build had overwritten it, per the standing rule below the version table).
- Peer delivered `radar-world2.png` (dev export, `ValtimaOnline/data/uo-art/`): 4096×4096 RGBA, sha256 `51b1aa0b…`, md5 `797f046f…` — both verified against the file on disk. Manifest item matches our field names exactly (`world_seed "ValtimaE1"`, `world_min_m [-65004,-65004]`, `world_max_m [65004,65004]`, row 0 north). Our `worldShaped` check accepts it as-is.
- Licensing gate (U1, "own art for every role, no UO extraction"): `radar-world2` is coloured from `radarcol.mul`, so it fell under that rule. The peer's user approved it as a named exception ("go for both"). It is now embedded in the VALtimaOnline plugin's own art (not hand-copied — their `UiArt` rewrites the runtime `uo-art` folder and `manifest.json` from its embedded copy at every start, so a hand copy would not have survived a relaunch). It lands in the runtime manifest at the peer's next staged build, bundled with their in-progress town/NPC/snow work — a few hours out, by their estimate, not minutes. They'll message when it's staged. Memory: `uo-art-licence-line` updated.
- Until that build is staged, our reader sees no `radar-world2` in the runtime manifest and draws nothing there, by design — no code change needed on our side for that interim state.
- **Open: whether to deploy our build (md5 `58f237b8…`, includes radar-world2 support plus all other accumulated uncommitted work) to ADMIN now, or hold until the peer's build is staged so both land together.** The peer explicitly left this as the user's call. Not yet decided.
- Memory: `valtima-peer-session` updated — the peer is now `valtimaonline-d4` (was `valtimaonline-d6`, then `-28`); ListAgents before messaging, names keep changing between sessions.

## CHECKPOINT — 2026-10-05, updated before a context compact (read this first; the older handoff is below it)

**State for the next session (2026-10-05, prepared for compact; read this first).**
- **Deployed in VALtima Online - ADMIN:** VikingOS 0.9.11, build `0c936462…` (6,086,656 bytes), staged 2026-10-06 with the user's go ("stage it"): the paperdoll box fills the free area around it, and the name's letters are centred on the plaque. Before it, `08fe83c6…` (the name fills the plaque, and the backpack and containers take the leather picture) is kept as `VikingOS.dll.bak-08fe83c6`. Earlier backups: `a7b5931a…` as `VikingOS.dll.bak-a7b5931a`, `cb20fb15…` as `VikingOS.dll.bak-cb20fb15`, `eec96398…` as `VikingOS.dll.bak-eec96398`. The peer has the md5 and what to check.
- **The minimap disc (`cb20fb15…`), now deployed:** The peer's user asked: "the minimap is small inside the ring, it needs to take up the entire ring and the part outside the ring chopped off". The map is now cut to a disc (`Skin/MinimapDisc.cs`, radius 0.76 of the frame's half-width), and a copy of the frame with its black centre cleared is drawn over it. The picture keeps Valheim's scale (same metres per pixel), so the disc shows about twice the old square's world. The other option is to zoom in so the same world fills the ring (B), which needs pins outside the disc hidden. Staged in ADMIN after the owner's go; the peer has the md5 and what to check.
- **Deployed (2026-10-06):** `08fe83c6…` (see the top bullet). The name's box is 0.86 of the plaque's width and 0.62 of its height, one line, growing up to 2x AzuEPI's size (`Skin/PaperdollSkin.cs`). The backpack and containers take the leather picture (`UI/PanelTheme.cs`, `Swap`), with the wood picture as fallback. The user has not confirmed either yet.
- **Deployed (2026-10-06):** `0c936462…` (0.9.11, 6,086,656 bytes). The user asked for the paperdoll to scale into the blank space and the name to be recentred. The box now grows into the free area around it (`Skin/PaperdollSkin.cs`, `FindFreeArea`): the panel's border (`AzuEPI_PlayerBkg`, 12 px in), the backpack column on the right, the tab buttons above and the quick-slot row below, each kept 12 px clear. It keeps the picture's proportions and is centred in that area. While held it takes fixed anchors, and AzuEPI's stretch anchors come back on Restore. The name's letters, not its line box, are centred on the plaque (`NameInkOffset`). Staged in ADMIN 2026-10-06. Not verified in game.
- **Repo:** nothing committed (HEAD `5389474`, 26 changed entries). `HexiumDist/plugins/VikingOS.dll` must be `2adb31f4…`: every dev build overwrites it, so restore it after each build. Restore it from the zip, which is unchanged: `unzip -p HexiumDist/VikingOS-v0.9.11-hexium-UO.zip plugins/VikingOS.dll > HexiumDist/plugins/VikingOS.dll` (the scratch copy is gone). The zip `HexiumDist/VikingOS-v0.9.11-hexium-UO.zip` is `9f620b6d…`, untouched and not uploaded.
- **Art:** VikingOS ships no pictures. The user decided the art lives in the VALtimaOnline mod ("art will live in ValtimeOnline mod", 2026-10-05). The peer's folder `~/.config/unity3d/IronGate/Valheim/VALtimaOnline/uo-art` has six files: four items and four roles (`inventory.panel`, `container.panel`, `paperdoll.frame`, `minimap.frame.small`), all four knock-off pictures. No large frame and no radar. Release hold: the user cleared the four knock-off pictures for free use on 2026-10-06 (AI-generated), so the hold is lifted by the user's word. The peer's `UI/Art/README.md` and the manifest's source line still say the hold; the peer updates those. VALtimaOnline's user confirmed on 2026-10-06 that the four pictures are their AI art to share freely, and their manifest says so. The mod does not yet copy them into each player's art folder (their side), so other players see Valheim's own look until it does.
- **Settled with the peer:** A1 (applied in `Skin/UoArtSkin.cs`); A2 (their art copy stays in ADMIN, excluded from Gale by the user's unticks); P1 (`VALtimaOnline.ValtimaTitles.LocalTitle`, in VALtimaOnline 0.0.7, read by reflection; built); R1 (today's picture, black centre; no ring, no `map` field, the measure unchanged); U1 (own art for every role); the merge (done and verified).
- **Waiting on the user:** (1) the three paperdoll choices (which slot stays outside the wells, whether labels show, the name's colour); (2) the in-game check of `0c936462…`: the picture fills the free area without overlapping the tabs or the backpack column, and the name is centred; (3) the smoke test: the frame, the title line, the backpack and containers, drag-to-turn, the skin switched off, and `uo-art skin: N role(s)` in the log.
- **Rules that bite:** each deploy needs the user's go. Check that Valheim is closed and the build's md5, and never overwrite an existing `.bak`. Don't update `VikingOS_BETA` from Gale in ADMIN (its manifest still says 0.9.10). The VALtimaOnline repo is read-only for us. No sub-agents or workflows unless the user asks. The peer is `valtimaonline-28`, reached by SendMessage at `uds:/run/user/1000/cc-socks/426776.sock`.
- **Phone page:** https://claude.ai/artifact/4mV6PEM7GMANBXZVdAuhXp (version 9, private).

**Peer U1 (2026-10-05): own art for every role, no UO extraction.** The mod's folder now holds four items and four roles: `inventory.panel` → `own-inventory-panel` (slice 36), `container.panel`, `paperdoll.frame` (with window and plaque), and `minimap.frame.small`. There is no `minimap.frame.large` and no `radar-facet1`. The deployed build reads that folder as it is, so the knock-off inventory, container and paperdoll show in VALtima mode. Our build never draws `minimap.frame.large`: the role is named in a list, and nothing draws it, so the large minimap keeps Valheim's own frame. With no `radar-facet1`, the small frame is drawn around Valheim's own map (R1): the map sits inside the frame's black centre, and the frame is the map's underlay. An earlier gate that hid the frame without a radar was a layering mistake; the new build (`eec96398…`, not deployed) removes it. The peer asked whether we should draw a radar from our compiled world. The build can take it: facet 1, `tiles_per_px`, `canvas_origin` and `world_seed` are required, the PNG's size must equal the item's width and height, and `metres_per_tile` and `world_origin_canvas` are read, with built-in defaults if missing. It draws only where the seed equals `world_seed`, which cannot tell the 2 m world from the 4 m one (row 14). Answers sent to the peer. Open for the user: the radar source, or a ring frame with a clear centre from the art agent, or leave the frame idle.

**The art lives in the VALtimaOnline mod (the user, 2026-10-05). This supersedes row 15.** VikingOS ships no pictures. The embedded pack is gone from the DLL (`BarrkUI.csproj` and `Skin/UoArtSkin.cs`), and the reader reads one folder: `Path.Combine(UnityEngine.Application.persistentDataPath, "VALtimaOnline", "uo-art")`, which is `~/.config/unity3d/IronGate/Valheim/VALtimaOnline/uo-art` on Linux. We read the user's words as approving A1. Row 19 (a) is now how the knock-off paperdoll and container pictures reach players: the peer merges our two roles into their folder and their install tool's data. The merge data went to the peer on 2026-10-05 (paths, items, roles, and the full sha256s: container-panel `090c8f39…`, paperdoll-frame `3109db14…`). The peer reports the merge done (2026-10-05), and it is verified on disk: 21 files, 19 manifest items, 5 skin roles, both pictures matching our sha256s, and the old ADMIN copy untouched. The inventory and minimap knock-off pictures are not merged; the UO art covers those roles. Until the merge is in, the paperdoll and container have no picture in the new build. Build: 0 errors, 0 warnings; `bin/Release/net48/VikingOS.dll` is `b8022277…`. The repo's plugin copy is restored to `2adb31f4…`. The zip is unchanged (`9f620b6d…`). Deployed 2026-10-05, on the user's go: ADMIN runs `b8022277…` (6,076,416 bytes), which reads the mod's folder and embeds no pictures. The previous build is kept as `VikingOS.dll.bak-b00a685c`, and the 0.9.10 build stays as `VikingOS.dll.bak`. The md5 went to the peer, who removes their old copy. Not run in game yet. The the user cleared the knock-off pictures for free use on 2026-10-06 (AI-generated).

**Decided and deployed (2026-10-05, the user's "A for all").** Rows 5, 15, 16, 17, 18 and 19 are (a). Row 18 is done: VALtima Online - ADMIN runs VikingOS 0.9.11, build `b00a685c…` (`BepInEx/plugins/Wubarrk-VikingOS_BETA/VikingOS.dll`). The 0.9.10 DLL (`f46cc010…`) is kept beside it as `VikingOS.dll.bak`. That profile's `uo-art` folder was not touched: 19 files, manifest `a4419c26…`, skin `e9b8c74b…`. Nothing has run in game yet. The peer confirmed the deploy on their side (the DLL, the `.bak`, and their 19 art files). Their package manifest in that profile still says 0.9.10, so a Gale update of `VikingOS_BETA` would put the store build back over ours: do not update that package from Gale while the test runs. The peer's P1 (the read-only title accessor) waits on their user; they will send the final name and shape once it is built. We need `LocalTitle` only: a static string property, read by reflection once per frame, where null or empty means no title. The proposed name is `VALtimaOnline.ValtimaTitles.LocalTitle`, and the final name comes once it is built. Not started on our side: the plaque keeps the name until the accessor exists. The peer will not Gale-update `VikingOS_BETA` in ADMIN during the test. P2 is settled: the pictures live in the DLL and no merge is needed.

**The plaque title (P1): built, not deployed (2026-10-05).** VALtimaOnline 0.0.7 (in ADMIN, md5 `77b1e95d…`) exposes `VALtimaOnline.ValtimaTitles.LocalTitle`, a static, read-only string. `Skin/ValtimaTitle.cs` finds it by reflection through the plugin GUID, the way `Skin/ValtimaMode.cs` finds the mode, and reads it once per frame while the paperdoll is held. A non-empty title draws as a second line under the name (`Skin/PaperdollSkin.cs`, `ShowTitle` and `MakeTitle`). The name lifts by `NameLift` (0.15 of the plaque height), the title sits `TitleDrop` (0.22) below the centre in a box `TitleHeight` (0.26) tall, and its text is `TitleScale` (0.8) of the name's size. These offsets are first guesses, and the in-game look decides them. AzuEPI's name is TextMeshPro, so the title is too, and `BarrkUI.csproj` now references `libs-Tools/Unity.TextMeshPro.dll`. Build: 0 errors, 0 warnings; `bin/Release/net48/VikingOS.dll` is `259d782b…`. The repo's plugin copy is restored to `2adb31f4…`. Not deployed: ADMIN still runs `b00a685c…`, which has no title. Deploying needs the user's go.

**A1 (where the art lives): applied 2026-10-05, read as the user's approval (see the top of this checkpoint).** The peer's user decided A1: the art moves to `Path.Combine(UnityEngine.Application.persistentDataPath, "VALtimaOnline", "uo-art")`, which is `~/.config/unity3d/IronGate/Valheim/VALtimaOnline/uo-art` on Linux. This machine already has it with 19 files. Our one line is the `Folder` property in `Skin/UoArtSkin.cs`. The peer asks us to change it only after our user approves. Recommendation: read the new folder only, with no fallback to the old config path, because that is the path Gale exports. The peer keeps its old copy in ADMIN until our new build is deployed, then removes it, and wants the version and md5 when it is deployed.

**The loader carries the pack (superseded 2026-10-05 by the mod-owned art above; kept for the record).** `Skin/UoArtSkin.cs` reads two sources per role: the VALtimaOnline folder first (`BepInEx/config/VALtimaOnline/uo-art`, unchanged), then the pack. The pack is `Art/knockoff-uo-art/` (manifest, skin, four PNGs), embedded in the DLL by the csproj as `BarrkUI.UoArtPack.<file name>`. So `paperdoll.frame` and `container.panel` draw with no merge, and `inventory.panel` and the minimap frame fill in wherever the folder has no role. Build: 0 errors, 0 warnings; `bin/Release/net48/VikingOS.dll` is `b00a685c…`. The repo's plugin copy is restored to `2adb31f4…`. The zip is untouched (`9f620b6d…`). Nothing is committed. Pack sha256 prefixes, for any later merge: container-panel `090c8f39…`, paperdoll-frame `3109db14…`, inventory-panel `4d6a1c0b…`, minimap-frame-small `9816509d…`, manifest `5cbbdd46…`, skin `2a9701ec…`.

**The small minimap frame gate is removed (R1, 2026-10-05).** `FrameHere()` in `Skin/MinimapSkin.cs` draws the frame whenever the art has it. The map sits inside the frame's black centre (`ShowFrame`), so the frame is never over the map. The peer's ring idea (transparent centre) needs one more change: `InscribedFraction` counts a transparent pixel as not black, so the map would shrink to about 10 px. The fix is to treat transparent pixels as window, or to read an explicit `map` rectangle. Settled 2026-10-05: the peer's user keeps today's picture (black centre), with no ring, no `map` field, and the measure unchanged. The peer says the deploy is the step that switches the frame on.

**Row 19 is held: no merge data was sent.** The build draws the two roles itself, so the test needs no merge. A merge would also put our PNGs into the peer's config folder, which Gale exports, and the pack's terms are not checked yet. The user decides whether to send it.

**Gale exports the config folder (the peer's finding, 2026-10-05).** Gale 1.23.0 exports every file under `BepInEx/config`, of any type, into a profile's share code, `.r2z`, profile sync and the modpack file list, all ticked by default. "Export profile as code" uploads at once to Thunderstore's or Hexium's unlisted store, with no expiry. So a player's own UO art in `BepInEx/config/VALtimaOnline/uo-art` leaks when they share a code. The peer's matrix A1 decides where that folder lives; their recommendation is `~/.config/unity3d/IronGate/Valheim/VALtimaOnline/uo-art` on Linux, outside every profile. A2 is decided (2026-10-05): the 19-file art copy stays in VALtima ADMIN, excluded from Gale's exports. The peer's user unticks the files in Gale (Preferences, then Exported config files), and in any modpack file list built from that profile. A1 and the peer's P1 are still open on their side; nothing changes here until they answer. A1 is applied: the `Folder` property in `Skin/UoArtSkin.cs` reads the new folder, and the next deploy carries it. Memory: `gale-export-config-folder`.

**Review:** solo, by reading (the workflow cap in this file). No review round on this change.

**Compact prep (2026-10-05, late).** The paperdoll and container skin is built (see the paperdoll paragraph below). Two review rounds found faults, and all of them are fixed except the known limits listed there. Built DLL md5 `2ba69570…`. The plugin copy is `2adb31f4…`, and the zip is untouched. The knock-off kit is the pack's art: `Art/knockoff-uo-art/` in the repo, and it is not yet wired into the fold or the loader, which still reads `BepInEx/config/VALtimaOnline/uo-art/`. Open: matrix rows 5 and 16 and 17. The peer's P1 is row 5, and its P2 is row 15, which the user has now decided (part of the pack). Both are with the VALtimaOnline user. The VALtima session has installed its own `uo-art` (manifest and skin, hashes match), so our kit is not copied into that folder. Open: matrix rows 18 (deploy our build to VALtima ADMIN) and 19 (our kit in the peer's folder). Next: the user's answers, then the in-game check.

**Version and release folder.** 0.9.11 is folded, re-folded on 2026-10-05 with the corrected wording: `HexiumDist/VikingOS-v0.9.11-hexium-UO.zip`. The `-UO` affix is the user's naming for this fold; earlier folds carry none. 4,998,186 bytes, zip md5 `9f620b6dd27b29b825c78043884b09ec`. The inner `plugins/VikingOS.dll` is md5 `2adb31f4d8c6748c98fa16097cc52668`, identical to `bin/Release/net48/VikingOS.dll` and `HexiumDist/plugins/VikingOS.dll`. The three version places all say 0.9.11 (`Plugin.PluginVersion`, csproj `<Version>`, `HexiumDist/manifest.json`). The docs are current: the 0.9.11 entry in `HexiumDist/CHANGELOG.md`, the README's settings list (`UO Art Skin Mode`), and the two caveats on Panel Colour and Panel Opacity. The user's go to re-fold 0.9.11 on 2026-10-05 implies the first zip was never uploaded. That first zip (inner DLL `d3343d98…`, the old Auto wording) is kept in scratch `superseded/`, with its DLL at `build-backup/VikingOS.plugins-0.9.11-superseded-d3343d98.dll`. The 0.9.10 release DLL (`f46cc010…`) is at `build-backup/VikingOS.plugins-0.9.10.dll`. Every build's PostBuild overwrites the plugins copy, so after the next dev build restore it from `build-backup/VikingOS.plugins-0.9.11.dll`. Once 0.9.11 is uploaded it is spent: any later change needs 0.9.12.

**Wording matches the source.** The re-fold carries the corrected Auto wording: the config description, `HexiumDist/README.md`, `HexiumDist/CHANGELOG.md`, and the comments in `Skin/ValtimaMode.cs` and `Skin/UoArtSkin.cs`. The code itself needed no change, because it reads the peer's `Active`, which now means "in a VALtima world". `HexiumDist/plugins/VikingOS.dll`, `bin/Release/net48/VikingOS.dll` and the zip's DLL are the same file (md5 `2adb31f4…`). `fold-0.9.11.py` refuses to run while the zip exists, so the next fold moves the zip aside first, and needs a new version if 0.9.11 has been uploaded.

**Ahead of the fold again.** The radar reader now takes `metres_per_tile` and `world_origin_canvas` (`Skin/MinimapSkin.cs`, `Skin/UoArtSkin.cs`). The build is md5 `4fff31ad…`. A comment fix moved it from `5104d85e…`, since the debug data hashes the source. The code is the same. The plugin copy is back on the folded `2adb31f4…`, so the zip is untouched. The next fold needs the same version decision as before.

**Git.** Nothing is committed, tagged, uploaded to hexium or released on GitHub. The working tree holds the user's uncommitted 0.9.7–0.9.10 work plus this session's changes, including the 0.9.11 bump. Do not reset, checkout or stash. Commit only when asked.

**Built this session (the 0.9.11 build: 0 errors, 0 warnings).**
- **Layout registry.** `Layout/ShippedLayout.cs` and `UI/ShippedLayoutPrompt.cs` replace the deleted `Layout/WonderlandLayout.cs` and `UI/WonderlandPrompt.cs` (both in HEAD). Two instances: Wonderland (behaviour unchanged) and VALtima Online, offered only while VALtimaOnline is loaded (GUID `wubarrk.valtimaonline`). Each is offered only when its layout file is embedded: `Presets/Wonderland.json` (absent) and `Presets/VALtima Online.json` (absent; the spaced name matches the in-game save).
- **First-world fix.** Applying a named layout before a profile's first world used to convert its HUD positions a second time. Try now waits for the first world (`ShippedLayout.ApplyDeferred`, called from `LayoutEngine.LateUpdate`), or applies at once when `LayoutDefaults.GaveUpThisSession` is set, and settles the generation (`LayoutDefaults.SettleForLayout`).
- **UO art skin.** `Skin/UoArtSkin.cs` (art loader), `Skin/MinimapSkin.cs` (minimap picture and small frame, a Harmony postfix on `Minimap.UpdateMap`), `Skin/ValtimaMode.cs` (reflection on `VALtimaOnline.ValtimaMode`, found by GUID). `UI/PanelTheme.cs` draws the big panels with the skin's picture. `UI/PanelFrame.cs` hides the gilt rails only while the panels are skinned. The setting is **UO Art Skin Mode** (section `2 - Theme`): Auto by default, which means on in VALtima mode. It is in `PresetEntries`, so layout presets carry it.
- **Config keys added:** `VALtima Online Layout Offered` and `VALtima Online Layout Extracted` (section `8 - Window Positions`).

**Paperdoll and containers (2026-10-05; built, not in game).** VikingOS owns the AzuEPI paperdoll (the user's direction, 2026-10-05). `Skin/PaperdollSkin.cs` finds `AzuEPI_PlayerPreview`, `AzuEPI_PlayerPreviewImg` and `AzuEPI_CharacterName` by name, the way the layout walker finds elements. It does not use AzuEPI's API, whose wiki has no paperdoll hook. It fits the box to the picture's proportions (its centre stays), sizes the figure to the arch's height, puts the name on the plaque, and draws the picture between figure and name. The figure keeps its anchor at the box centre and carries the arch offset in its PIVOT, because AzuEPI's drag-to-turn tests the figure's own rect from the box centre (`PlayerRotationController`). The arch and plaque come from the manifest item (`window` and `plaque`, `[x, y, w, h]` from the top-left). The 262×324 picture has window `[42, 39, 143, 184]` and plaque `[25, 240, 185, 46]`. Roles `paperdoll.frame` and `container.panel` are new in `Skin/UoArtSkin.cs`. The paperdoll picture has its own name prefix (`VikingOS uo-picture`), so the panel theme never claims it. In `UI/PanelTheme.cs`, `IsUnderContainer` picks the container picture (the inventory picture is its fallback), and only the main panel picture sets `_skinSwapped`, the gilt-rail gate. `Plugin.LateUpdate` calls the skin right after `LayoutEngine.LateUpdate`.
  While the skin holds the box, the figure and the name, the layout engine leaves all three alone: `PaperdollSkin.Holds` is checked in `Capture`, `ApplyOne`, `ClampToScreen` and `FitOnScreen`. Moves made in the editor are kept and apply when the skin is turned off. The skin does not call `RediscoverSoon`. A rediscovery makes the engine recapture an offset pose as home, which applied each saved offset again; the review found this, and the skin no longer triggers it. Known limits: with the skin on at Element Depth 3 or deeper, the paperdoll box sits at AzuEPI's default position, not the player's saved one, until the skin is turned off. The render texture is sized from AzuEPI's 500×630 at its own build, so the figure is drawn larger than it is shown, and its sharpness depends on AzuEPI. Repeated toggles leave the old textures allocated. UoArtSkin reads the art once per session, so a picture made later needs a restart or a switch flip. The name's box overhangs the plaque below about 70% scale.
  Build: 0 errors, 0 warnings. Built DLL md5 `2ba69570…`. The plugin copy is restored to `2adb31f4…`, and the zip is untouched.
  Test, on a test profile and never Wonderland. The kit is in the repo at `Art/knockoff-uo-art/` (with a README). It is NOT in any profile. The VALtima session has installed its own `manifest.json` and `skin.json` in `VALtima Online - ADMIN`'s `BepInEx/config/VALtimaOnline/uo-art/` (19 files; the hashes match `data/uo-art`, checked 2026-10-05). Our kit's `manifest.json` and `skin.json` have the same names, so copying them would overwrite theirs. That profile runs VikingOS 0.9.10 (md5 `f46cc010…`), which does not read `uo-art`. Our build (md5 `2ba69570…`) would read their files for `inventory.panel` and the minimap frames. Their `skin.json` has no `paperdoll.frame` or `container.panel` role, and no item carries `window` or `plaque`, so the paperdoll and container skin stays inert there until those exist. Deploying our build needs the user's go (matrix rows 18 and 19). Then set **UO Art Skin Mode** to On, and open the inventory and a chest. Check that the arch holds the figure, the name sits on the plaque, drag-to-turn works over the figure, the container takes its leather picture, and turning the skin off returns AzuEPI's layout.
  Peer: P1 (a read-only title string for the plaque) is row 5, and P2 (ship the pictures in VikingOS, or through the art folder) is row 15. Both are with the VALtimaOnline user. The peer's agreed position (2026-10-05): the test kit stays in our repo, and neither side copies its manifest.json or skin.json over the other's. If P2 is "through the art folder", the peer merges our two roles and pictures into its files (a data change, no DLL redeploy). If P2 is "ship in VikingOS", our loader must first read our own pack folder. Today it reads only `BepInEx/config/VALtimaOnline/uo-art/`, so that wiring is ours to do before any release. Their card (2026-10-05) now recommends "Test through VALtima's folder now, decide shipping later": a merge for this test only, in their profile, and not in their repo, data or tool. The merge needs only our two new roles, `paperdoll.frame` (`paperdoll-frame.png`) and `container.panel` (`container-panel.png`, slice 48), with their window and plaque fields. Their skin already maps `inventory.panel` and the minimap frames, so our versions of those are not part of the merge. No merge data has been sent: row 19 is held (see the checkpoint).

**Art contract with the VALtimaOnline session.** Their repo is theirs; we only read it.
- Dev export at `ValtimaOnline/data/uo-art/`: 16 PNGs, `manifest.json`, `skin.json`. Dev only, never packaged. Their mod will create `BepInEx/config/VALtimaOnline/uo-art/` later and will say so.
- `inventory.panel` = `gump-0x003c` (230x204), slice `[36, 64, 35, 52]`, minimum 71x116 (we do not clamp).
- `minimap.frame.small` = `gump-0x1392` (200x200, black centre), drawn. `minimap.frame.large` = `gump-0x1393` (280x280), not drawn: the large minimap is a 1620x880 rectangle.
- `radar-facet1` **is in the manifest for the 4 m world** (the peer's update, 2026-10-05; checked on disk): facet 1, `tiles_per_px` 4, `origin_tile` [0, 0], `canvas_origin` [1023, 2031], `metres_per_tile` 4, `world_origin_canvas` [4087, 4087], `world_seed` `UltimaVal`. The PNG is 1792×1024 RGBA, sha256 `3ba9d5f6…`. The 2 m item it replaced had `canvas_origin` [1682, 3186], `metres_per_tile` 2, `world_origin_canvas` [5250, 5250] and sha256 `32868dae…`. Our compose orientation (row 0 = north) matches the peer's writer. The origin is the peer's sample point, (N−1)/2 on an N-pixel canvas. The radar pixel is `tiles_per_px` × `metres_per_tile` = 16 m. The item's `width` and `height` must equal the PNG's size, or the item falls back. The picture is drawn only in a world whose `ZNet.World.m_seedName` is exactly the manifest's string (`Skin/MinimapSkin.cs`), so the seed cannot tell a 2 m world from a 4 m one (row 14).
- The VALtima mode signal matches on both sides. Peer 0.0.5 changed what `Active` means: true only while this client is in a world that runs VALtimaOnline (hello and welcome RPCs; a single-player or listen-server host welcomes itself; cleared at `ZNet.Shutdown`; false in the main menu). Our reader needed no change: it reads `Active` and subscribes to `Changed`. The 0.0.5 signal has not been run in a client yet.

**Full UO experience (the user's ask, 2026-10-05; scope not yet agreed).** The user wants almost the full UO look. In: the backpack (done), the minimap (done, except the large-frame decision), containers (ten UO container gumps are exported, marked "eye only", so each chest type needs a pick), the paperdoll with AzuEPI (VikingOS owns it, built 2026-10-05; see the checkpoint's paperdoll paragraph), the menu buttons (`gump-0x07d6` to `gump-0x07ef`), and the skills, trade and journal frames (need export and ids first). A UO-style status gump would mean our own bars: Valheim's bars cannot be re-skinned, because the game redraws them every frame. Not planned unless the user says so: fonts, cursors and the 3D world. The licence line holds: art comes from each player's own UO install through VALtimaOnline, and no UO art goes into our zip. Proposed order: containers (art already here), then the paperdoll, then buttons and frames, then the status gump, which carries the most risk. No agents are used: the project rule is no agents unless the user asks.

**Own art route (the user, 2026-10-05).** The user's art agent makes original art, so no EA art needs to ship. Four assets, each designed from scratch, with no UO screenshots or sprites given as references: `inventory-panel.png` (230×204, 9-slice, border about 35–65 px), `minimap-frame-small.png` (200×200, a solid black disc with RGB ≤ 20 and alpha 255, inside a gilt ring), `paperdoll-frame.png` (262×324, arch window with alpha 0), and `container-panel.png` (256×256, 9-slice). Each PNG's size must match its manifest entry, or the loader drops it. The first delivery sits in `ValtimaOnline/UI/Art/`, which we only read. Its sizes match, but the files are RGB on flat magenta (the chroma-key fallback), so they have no alpha. Keyed copies are in scratch `own-art/keyed/`, and the paperdoll window keys to alpha 0. Keying leaves a pink rim. The minimap disc is 59% of the half-width, not 85%, so the map would show about 83 px square. The inventory's top band has one centred medallion, which stretches badly. The files carry no prompt or agent name, so keep the agent's own records. This changes the licence line for these four assets, subject to the agent's terms on commercial use and ownership of output. The VALtimaOnline art route becomes optional, and the Auto gating needs a decision.

**Decision matrix (2026-10-05).** The user answers by letter, one per row. Rows 5, 15, 16, 17, 18 and 19 are (a), picked by the user on 2026-10-05. Row 18 is done. Row 19 is held (see the checkpoint). The other rows keep their earlier answers.

| # | Decision | Options | Pick |
|---|---|---|---|
| 1 | Scope of the full UO look | (a) phased: containers, paperdoll, buttons and frames, status (b) paperdoll first (c) stop at backpack and minimap | (a) |
| 2 | Status bars | (a) keep Valheim's (b) our own UO-style bars | (a), for now |
| 3 | AzuEPI paperdoll (VALtima's D10) | (a) yes, after the current skin passes an in-game check (b) now (c) decline | (a), answered in prose 2026-10-05: VikingOS builds it now, and the release waits on the smoke test |
| 4 | Paperdoll art | (a) `gump-0x07d0` frame only (b) plus blue buttons `0x07d6`–`0x07ef` (c) plus 2D body gumps | (a) |
| 5 | Title on the plaque | (a) VALtima adds a read-only title accessor (b) name only | (a), with the paperdoll. Picked 2026-10-05 ("A for all"); VALtimaOnline's user has the accessor to decide |
| 6 | Minimap frames | Small: (a) 99 px square in the black disc (b) circular mask. Large: (a) leave (b) centre the round frame | small (a), large (a) |
| 7 | Radar detail at 4 m a tile | (a) `tiles_per_px` 4: 16 m pixels, 1792×1024 texture (b) `tiles_per_px` 2: 8 m pixels, 3584×2048 texture (about four times the memory) | (b); the peer holds 4 until decided |
| 8 | VALtima layout | (a) the user arranges it in game and sends `config/VikingOS/presets/VALtima Online.json` (b) none | (a), once settled |
| 9 | Release | Smoke-test 0.9.11 on a test profile first (not Wonderland). Then (a) upload 0.9.11 as is (b) fold 0.9.12 with the reader change and the own art | smoke test, then (b) |
| 10 | Commit, tag, release | (a) now (b) after row 9, so the tag matches the shipped zip (c) never tag | (b) |
| 11 | `-UO` on future folds | (a) every fold (b) drop it after this one | (a) |
| 12 | Agents for the UO scope | (a) none, the project rule (b) bounded fan-out for the art survey | (a) |
| 13 | Own art | (a) resend the second prompt set (real alpha, disc about 85%, ornament only in the corners) (b) accept the first set and embed it | (a) |
| 14 | `Era01-VO-Test` (2 m, seed `UltimaVal`) against the 4 m picture, which lands wrong there | (a) no code change: test only in the fresh 4 m world (b) a different `world_seed` for the 4 m world, which the peer's compile reads too, so it reopens the seed decision (c) the peer adds the world's scale to the VALtima signal, if their mod can read it at run time | (a) |
| 15 | Ship the knock-off pictures in the zip | (a) yes, once the art agent's terms allow commercial use (b) no: they come through VALtimaOnline's generator only (c) decide after the in-game check | Superseded 2026-10-05: "art will live in ValtimeOnline mod". VikingOS ships no pictures; the terms still gate any public release |
| 16 | Auto gating for the knock-off pictures | (a) as today: Auto means VALtima mode (b) Auto means whenever the pictures are present (c) on for everyone | (a). Picked 2026-10-05; built this way |
| 17 | Paperdoll box | (a) the skin keeps the picture's proportions and shrinks the box to fit, centred where AzuEPI put it (b) the player sizes the box, and the frame letterboxes | (a). Picked 2026-10-05; built this way |
| 18 | Deploy our build (md5 `2ba69570…`) to VALtima Online - ADMIN | (a) now, with the rename-to-.bak rule and Valheim closed: the radar reader and the inventory and minimap skin get tested with the peer's art, and the paperdoll waits for the merge (b) after the merge, so the paperdoll is in the first deploy (c) use Proxima - ADMIN instead (AzuEPI 2.6.1, no VikingOS) | (a). Done 2026-10-05: build `b00a685c…` is in place, and the 0.9.10 DLL is kept as `VikingOS.dll.bak`. Not run in game yet; the user's smoke test is next |
| 19 | Our kit in the peer's uo-art folder | (a) merge: the peer adds our four items and the paperdoll and container roles to its manifest and skin, by agreement (b) hold the kit in the repo until row 15 is wired into the pack (c) replace the peer's manifest and skin with ours | (a), approved 2026-10-05. The hold is lifted, because A1 moved the folder out of the config folder, and the merge data went to the peer. (c) breaks the peer's test |

**Fixed, not for decision:** no EA art in our zip. Fonts, cursors and the 3D world stay out. The seed is `UltimaVal`. The 4 m world (`worlds/trammel-era1-4m`, compiled and checked 33/33 by the peer, not yet created in game) is the item now in the peer's manifest: `metres_per_tile` 4, `world_origin_canvas` [4087, 4087], `canvas_origin` [1023, 2031], a 1792×1024 radar at `tiles_per_px` 4, sha256 `3ba9d5f6…`. Our formulas give a west edge of −12256 and a north edge of 8224, matching the peer. Everything the world doesn't place is alpha 0: the dungeon floors, the grass filler between them and the Lost Lands, x ≥ 6144, and the Lost Lands' cut coast. The user's test world `Era01-VO-Test` is 2 m and carries the same seed, so the 4 m picture would land wrong on its ground (row 14). The peer's user will make a fresh 4 m world and test there. The 0.9.11 zip carries no picture, so this change needs no re-fold. The user's re-fold go implies 0.9.11 is not uploaded; that is assumed, not confirmed.

The peer messaged on 2026-10-05 that the 4 m world compiled and checked 33/33, and that the item is in its manifest. Nothing was sent back, because that message asks for no reply. We answered the AzuEPI questions on 2026-10-05 (message `7f1132c2`): we take the paperdoll, the roles are `paperdoll.frame` and `container.panel` with no gump ids, and the title is row 5. The peer still waits on our `tiles_per_px` answer (row 7).

**Not verified in game.** Everything above is compile-checked and reviewed by reading only. 0.9.11 has never run in game. Smoke-test it on a test profile before any upload: launch, load a world, open the inventory, toggle edit mode, check the minimap, and read the log for errors. Check in game: whether the vanilla `_MaskTex` and `_HeightTex` tint the picture; whether the map material's shader honours alpha; whether the frame's map inset moves the pins correctly; whether the menu prompt takes clicks cleanly. Test in a test profile only, never a Wonderland profile. The build is in VALtima Online - ADMIN now. Set UO Art Skin Mode to On for the test (Auto needs a VALtima world), then check: the backpack takes the inventory panel; a chest takes the container panel; the paperdoll figure sits in the arch, the name is on the plaque, and drag-to-turn works over the figure; turning the skin off returns AzuEPI's layout; the radar and the small frame appear only in the 4 m world, once the peer's user has made it (row 14: the 2 m test world carries the same seed); with Gold Theme off, the frames stay vanilla; and the log has `uo-art skin: N role(s) drawn from the VALtimaOnline folder`. Do not copy anything into the peer's uo-art folder.

**Facts worth keeping.**
- Valheim's minimap coverage is `m_textureSize` × `m_pixelSize` at run time. The decompile's field initialisers (256 × 64) are not the live values, and Better Continents rescales the minimap for its layout. Never hard-code 16,384 m.
- Gump art lives in `~/.wine-uo/drive_c/UO/gumpartLegacyMUL.uop`, not in `data/uo-client`. Do not delete the Wine prefix.
- Flag-3 (ZlibBwt) gumps use ClassicUO's frequency-grouped inverse, not a standard inverse BWT: the counts are not the last column's histogram. The VALtima decoder (`tools/VALtima.Data/UopZlibBwt.cs`) decodes all 5,545 gumps, with every row summing to its width.
- Known pre-existing issue, not fixed: `LayoutPresets.Load` can report "nothing was changed" after part of a preset was applied.
- AzuEPI 2.6.1 (2026-10-05; decompile in scratch `azuepi-2.6.1/`, wiki clone in scratch `azuepi-wiki/`). The public API (`AzuEPI/API.cs`) covers slots, quick slots and their events, and four HUD events typed to Valheim's `Hud`. It has no hook for the paperdoll, the preview, the plaque, the toggles or the layout mode. The paperdoll is built once, in the `InventoryGui.Awake` postfix (`AzuEPI.Game.Patches/InventoryGuiPatches.cs:137`, `UIBuilder.CreateAzuEpiPreview`). The `InventoryGui.Show` postfix calls `UIBuilder.RebuildUI()` only when the side panel's width changes (`:162-166`). That touches the Image components on the background and runs the toggle layout again, and does not recreate the preview. The names `AzuEPI_PlayerBkg`, `AzuEPI_PlayerPreview`, `AzuEPI_PlayerPreviewImg`, `AzuEPI_CharacterName` and `AzuEPI_ToggleButtonsGlg` exist in 2.6.1, but they are not a contract.

**Rules that still hold.** No sub-agents or workflows unless the user asks (the six allowed have all been used). Never deploy to the live server. Never touch the Wonderland Gale profiles. The VALtimaOnline repo is read-only for us. Talk to the VALtima session with `ListAgents` and `SendMessage`. Batch open decisions into one matrix, not a stream of questions.

---

## Older handoff (the 0.9.8-era text, kept as written)

**Last written 2026-09-01, wrapping the 0.9.8 session.** Two asks, both shipped in **0.9.8**: *"can we
apply the compass ui across the board?"* — the clock and weight meter lost their boxes the way the
compass did in 0.9.7 — and *"make emojis auto if the full :smile: :wink: is typed"* — a shortcode typed
in full now closes itself on space and on send instead of needing a click in the strip. Folded
hexium-only, **deployed to `Test-icles` AND to the live test server** — the server deploy was done by
the peer Claude session **`awayfromhome-86`** on the user's direct go, and that exchange corrected the
map: ⚠️ **the live test server is `~/valheim-server/profile-letitgrow` (world `LetItGrowDedi`) on the
away-from-home box, NOT the Windows PowerShell testbed** — see the Server rows. Session closed with the
user's *"good to wrap up session everything looks good"* — a soft verdict, not an itemised in-game pass.
⚠️ **NOTHING SINCE 0.9.6 IS COMMITTED: both 0.9.7 and 0.9.8 sit in the working tree** — the user has
still not said commit; the two-release commit train (0.9.7 first, tag `v0.9.7`, so the tag lands on the
DLL that was live on hexium before this) is the obvious first act of the next session. ⚠️ The 0.9.8 zip
existed but was **NOT yet confirmed uploaded to hexium** when this was written — check
`valheim.hexium.gg/mods/Wubarrk/VikingOS_BETA` before assuming. Read this first. Rewrite it at wrap-up.

> ⚠️ **THIS FILE SKIPS 0.9.0.** It was rewritten for 0.8.2, then 0.9.1, then 0.9.2, then this; the 0.9.0
> session shipped four frame styles, the compass, per-style text sizes, the colour set and the config
> reorganisation **without updating this file**. The commit message on `185a243` is the only prose account
> of that release and is worth reading in full — `git show 185a243`. Everything below the 0.9.x sections
> is 0.8.x-era and still true unless a 0.9.x section says otherwise.

> **0.9.3 DOES NOT EXIST.** The version went 0.9.2 → 0.9.4 by instruction. The CHANGELOG deliberately does
> not mention the skip; do not "fix" it.

---

## Where things stand

### ✅ 0.9.2 RAN IN GAME AND WAS A SUCCESS (reported 2026-08-12)

**This is the single most important line in the file, because three handoffs in a row opened by saying
nothing had ever been run.** The user's words: *"0.9.2 was a success"*. That release contained everything
0.9.0 and 0.9.1 added, so **the four frame styles, the compass, the map pins, the per-style text sizes and
the colour set have now all been seen working**, along with 0.9.2's own six bug fixes. The long-standing
"three releases of unverified UI work stacked on each other" problem is CLOSED.

No per-item pass/fail sheet was given — it was a single verdict, not a checklist — so if a specific 0.9.2
item ever comes into question, treat it as "believed working" rather than "individually confirmed".

### ✅ 0.9.4 RAN IN GAME (2026-08-14). The user's words: *"Okay v094 seems okay"*.

A single soft verdict, not a checklist — none of the 0a test items below were reported on by name, so
every 0.9.4 item is "believed working" rather than "individually confirmed", the same standing 0.9.2's
verdict has. The DLL that ran is `HexiumDist/plugins`' `cefa87dc` build (deployed to the Gale
**`The Tester`** profile on 2026-08-14 — same code as the zip's `8d5d70` copy, different build stamps;
see `CHECK-ON-THIS.md` §6 for the measurements). **0.9.4 is still NOT committed, NOT tagged and NOT
released — that is item 0 below, now fully unblocked.**

**Of the three 0.8.0 features, TRADING's settlement path is tested and passing** — `vikingos_tradetest`,
32 checks, which found and fixed one real bug on its first run. **Presets passed in game. Whisper has a
harness (`vikingos_whispertest`) that has never been run**, and trading's negotiation half still needs a
second client.

### ✅ 0.9.5 (second build, `f4f4481d…`) RAN IN GAME (2026-08-15). The user's words: *"everything else works, so mark is 096"*.

One soft verdict over the whole 0a sheet, with ONE named failure: *"the chat box was in fact wide
enough, but it did not line up with the gold trimmed box"*. Root cause: `ReconcileChatWidth` ran
`FitOnScreen` in the same OnGUI pass as the `Resize` — but `Resize` only RECORDS the size for the
engine's next pass, so the fit measured the PRE-resize box, pulled back too little, and the widening
landed a frame later overhanging the edge, permanently out of line with the bar (one-shot guard, so
nothing ever re-corrected). Fixed in **0.9.6**: the reconcile stamps `_fitAfterFrame` and `DrawDocked`
runs the fit + `Commit` on a LATER **Repaint** (repaint, not just a later frameCount — input-event OnGUI
calls arrive before that frame's engine pass). Everything else on the sheet — input growth, button bar,
buff names + rotation, modifiers, stock emotes, menu round trip, no Wonderland prompt — passed under
that verdict, i.e. "believed working", same standing as the 0.9.2/0.9.4 verdicts. **The alignment fix
itself is the only untested code in 0.9.6.**

### 0.9.8 — built, folded, client- and server-deployed 2026-09-01. ⚠️ UNCOMMITTED; hexium upload unconfirmed.

The session in one line: unbox the clock and weight meter to match the compass → typed emoji shortcodes
close themselves → fold → `Test-icles` → server deploy delegated to `awayfromhome-86` (held until the
user's own go — it had a direct "take server down, standby" standing) → server started fresh on 0.9.8 at
14:23 with `Loading [VikingOS 0.9.8]` clean, Njord 1.9.8 and Wings 2.1.2 in the same restart, join code
259307 (changes every restart). Full mechanics in "0.9.8 — what changed and why" below the state table.

The wrap verdict was *"everything looks good"* — the same soft standing as every verdict since 0.9.2:
believed working, nothing itemised. The named things never individually confirmed: the weight meter's
one-off six-unit step towards its right edge (it anchors there and its pad shrank), the caret staying
put when `CompleteOnSpace` rewrites the focused input, and the version handshake (`Received VikingOS
version 0.9.8 from the client`) in the server log. ModRequired lockstep note: the moment `Test-icles`
went to 0.9.8 it could no longer join the 0.9.7 server, so client and server deploys now always travel
together — that is why the server deploy was flagged REQUIRED, not optional, mid-session.

### 0.9.7 — built, packaged, uploaded 2026-08-27. ⚠️ UNCOMMITTED, and its three changes are UNTESTED.

The session in one line: a screenshot of chat history flooding the screen above the frame → three fixes
→ hexium-only package → the user uploaded it → the upload was verified byte-for-byte → the compass fix
almost missed the boat (see the ⚠️ below). Full mechanics in the "0.9.7 — what changed and why" section
below the state table.

**⚠️ THE FIRST-FOLD TRAP, RECORDED BECAUSE IT NEARLY SHIPPED THE WRONG BUILD.** The hexium zip was
packaged TWICE this session under the SAME name and version: once after the chat fixes (DLL
`432ca3b1…`), then again after the compass change was asked for and made (DLL `86fd5f5e…`). The user
installed the FIRST fold into `Test-icles` via Gale minutes after it existed, then reported the compass
unchanged — of course it was. The re-fold replaced the zip on disk, the correct DLL was hand-deployed
over the Gale install, and the CDN copy was downloaded back and hash-checked (`cdn.hexium.gg/upload/
612/0.9.7.zip`, inner DLL `86fd5f5e…` — correct). The user reached for a 0.9.8 bump to disambiguate,
then retracted once the upload proved right. **Lesson: never re-fold a zip under an already-installed
name without immediately redeploying every copy — or bump the version.**

> ⚠️ **THE STATE TABLE HAS DRIFTED IN EVERY HANDOFF THAT CARRIED IT FORWARD WITHOUT LOOKING.** The 0.9.1
> one was wrong in four places, and the original 0.9.4 DLL row was proven stale within two days. **Verify
> against disk before trusting it** — a file-size + md5 pass takes ten seconds. The **DLL and Client rows
> were re-measured 2026-08-14** (by the Fatty session, recorded in `CHECK-ON-THIS.md` §6, folded in
> below). The **SERVER row is still 0.9.2-era hearsay** and should be the first thing confirmed before
> any MP work.

| | |
|---|---|
| Version | `0.9.8` — bumped in the three places that must agree: `Plugin.PluginVersion`, csproj `<Version>`, `HexiumDist/manifest.json`. All three done and verified 2026-09-01. (The 0.9.7 session's retracted 0.9.8 bump is history — this one is real and shipped.) |
| DLL | **0.9.8**: `7abd52444353e69522308dc89103df04`, **6,047,232 bytes** — `bin/Release/net48`, `HexiumDist/plugins`, `Test-icles` and the live server, all verified identical 2026-09-01. A widgets-only 0.9.8 intermediate (`49bfa954…`, 6,045,184 — the 0.9.7 size) was overwritten everywhere and exists nowhere. 0.9.7 for reference: `86fd5f5e…`, 6,045,184 bytes (its superseded first fold `432ca3b1…` was the same size — md5 is the only tell); 0.9.6: `5568d7cb…`, 6,042,624. |
| Client | Gale profiles NOW: `Test-icles`, `Wonderland ADMIN`, `Wonderland Client`, under `~/.local/share/com.kesomannen.gale/valheim/profiles/`. ⚠️ **`Default` and `The Tester` are GONE — the user reshaped the profiles between sessions.** **Deploy target is `Test-icles`**: ONE VikingOS folder (`BepInEx/plugins/VikingOS_BETA/`, Gale-installed from the hexium zip 2026-08-27), so the two-folder duplicate-GUID trap died with `The Tester`. It carries **0.9.8** (`7abd5244…`), hand-deployed rm-then-cp over the Gale install, link count verified 1 (2026-09-01). The profile is otherwise a five-mod dev rig (Infinity Hammer, devcommands, World Edit…), not the 184-mod stack. **BOTH Wonderland profiles now carry 0.9.6** (`5568d7cb…`, mtime 2026-08-16 — someone updated them between sessions; the old ADMIN=0.9.4 / Client=pre-0.9.4 rows are obsolete). ⚠️ **The Wonderland profiles remain OFF LIMITS** (user's instruction, 2026-08-14); read-only md5'd this session, not touched. **Always `rm` then `cp`, verify `stat -c %h` reads 1.** |
| Server (LIVE) | **`~/valheim-server/profile-letitgrow`, world `LetItGrowDedi`, ON THE AWAY-FROM-HOME BOX — managed by the peer Claude session `awayfromhome-86`, reachable via SendMessage; deploys there go through it, not through this machine.** Pairs with `Test-icles` (15 DLLs, identical load-out; `diff -rq` clean 2026-09-01). Plugin folder is `BepInEx/plugins/VikingOS_BETA/` — keep that name. Running **0.9.8** (`7abd5244…`) since 2026-09-01 14:23, started fresh, boot log clean; crossplay join-by-code, code changes every restart (was 259307). Njord 1.9.8 and Wings 2.1.2 deployed in the same restart. |
| Server (testbed) | The Windows PowerShell rig (`DEDICATED-SERVER-TESTBED/profile-vikingos`, world `VikingDedi`, port 2486) **does not run on either current box and is NOT the deploy target** — `awayfromhome-86` confirmed it has no such rig. Its `profile-vikingos` still holds an ancient DLL (`fc7b0cbb…`) and `wire-vikingos-server.ps1` still points at the long-gone `Barrk UI - Tester` Gale profile. Historical: was stopped, wired to 0.8.2, 76 mods; `profile-vikingos-min` held 0.9.0. Fix the wire script's profile path before ever reviving it. |
| Package | **HEXIUM-ONLY from 0.9.7 on** (the dual Fatty/Wings pattern is RETIRED). **`HexiumDist/VikingOS-v0.9.8-hexium.zip`** — md5 `a9039531fc20bd28896b6786ccf7faf2`, **4,991,118 bytes**, the standard six entries, inner DLL verified `7abd5244…`, folded once (no first-fold trap this time). ⚠️ **Hexium upload NOT confirmed** when this was written — when it is up, download the CDN copy back and md5 the inner DLL, the 0.9.7 way (hexium repacks, so the outer md5 will differ). 0.9.7's zip for reference: `VikingOS-v0.9.7-hexium.zip`, md5 `cfb0b5f9…`, 4,991,999 bytes. ⚠️ This file was WRITTEN TWICE under the same name (first fold `51ed0ec9…` lacked the compass change — see the first-fold trap in the 0.9.7 section); only the re-fold exists on disk now. **UPLOADED to valheim.hexium.gg by the user 2026-08-27 and VERIFIED**: `https://valheim.hexium.gg/mods/Wubarrk/VikingOS_BETA`, CDN `cdn.hexium.gg/upload/612/0.9.7.zip` — hexium repacks the zip (outer md5 differs, `2a15adfb…`) but the inner DLL is bit-identical `86fd5f5e…` and the docs inside are the updated ones. The 0.9.6 zip pair and `VikingOS_v0.9.4.zip` still sit in `HexiumDist/`, all gitignored — RELEASE ASSETS, not commits. |
| Docs | CHANGELOG carries the 0.9.8 entry (one Added: typed emoji complete themselves; one Changed: clock and weight meter unboxed) above 0.9.7's (two Fixes: log clipped, window self-fits; one Changed: compass unboxed). **README changed for the first time since 0.9.4**: two new bullets in "One Chat Window" and a boxless-compass clause in the compass paragraph. Both still deliberately silent about Wonderland (item 0b). **0.9.1's CHANGELOG heading is `— Start of public beta`**, by instruction; everything after is `— Public beta`. |
| Git | **[RGlabs84/VikingOS](https://github.com/RGlabs84/VikingOS) — PRIVATE.** Committed through 0.9.6 (`5389474`, tagged `v0.9.6`, pushed, GitHub-released). ⚠️ **BOTH 0.9.7 AND 0.9.8 ARE UNCOMMITTED working-tree change** (0.9.7 since 2026-08-27, 0.9.8 layered on top 2026-09-01: `UI/HudWidgets.cs`, `Chat/EmojiPicker.cs`, `Chat/ChatCommands.cs`, `Configuration/ConfigManager.cs`, plus everything 0.9.7 touched) — the user has been told repeatedly and has not yet said commit. So two live releases exist in no commit: do not let a stray checkout/reset eat them. Commit as TWO commits is no longer possible from the tree alone (the changes are interleaved in `HudWidgets.cs` and `ConfigManager.cs`); one 0.9.8 commit carrying both, tagged `v0.9.7`+`v0.9.8` or just `v0.9.8`, is the honest option — the user decides. The commit train is the obvious first act of the next session (`gh` authed as RGlabs84; repo-local identity `Ross <(address removed)>`). |
| Thunderstore name | `VikingOS_BETA` (in `manifest.json`) — the package identity; renaming it would create a separate listing |
| Build | On THIS machine: **`~/.dotnet/dotnet build -c Release`** — dotnet is NOT on PATH, it lives in `~/.dotnet/`. The fixed PostBuild copies the DLL into `HexiumDist/plugins/` itself, both OSes. 0 warnings is the current baseline; treat any warning as new. |
| Test server | See the two Server rows above — the live one is `profile-letitgrow` via `awayfromhome-86`; `VikingDedi`/2486/`barrktest` is the dormant Windows testbed. |

### 0.9.8 — what changed and why (2026-09-01)

**1. THE CLOCK AND WEIGHT METER LOST THEIR BOXES** (*"can we apply the compass ui across the board?"*).
All in `UI/HudWidgets.cs`. `DrawShell` no longer takes a `boxed` flag — no caller wanted a box, so the
fill/standing-outline branch is gone; snap registration, the grip, and the cursor-visible faint outline
remain. Clock and weight labels draw through `GiltFrameTheme.DrawShadowed`; both pads dropped 8→2 like
the compass. ⚠️ **The weight meter anchors from its RIGHT edge**, so its pad shrink is a one-off
six-unit step of the text towards that edge (the box edge the anchor holds is unmoved) — if the readout
looks tucked oddly against the screen edge, that is why, not creep. The overload blink shadows from the
PLAIN string, because `<color=red>` overrides `DrawShadowed`'s recolour and would put a red shadow under
the red number. The chat frame was deliberately untouched — that is the frame-style feature, not a
widget box. (The 0.9.7 section below still describes `DrawShell` as having gained the flag; 0.9.8
removed it again.)

**2. A SHORTCODE TYPED IN FULL CLOSES ITSELF** (*"make emojis auto if the full :smile: :wink: is typed,
right now typing displays it in the emoji section but unless you click it it will only print the
text"*). Diagnosis: `EmoteRenderer.TokenRegex` only expands CLOSED `:name:` tokens, so `:smile` + Enter
went out as letters while the strip was showing the smile. Fix, exact names only (`:smi` could be three
different emoji — no guessing): **`EmojiPicker.CloseTypedShortcodes(text)`** closes every unclosed
exact-name token (`OpenTokenRegex`: colon, name, NOT followed by a name char or colon, so an
already-closed token is untouched), called from **`ChatCommands.InputTextPatch`**, which writes the
closed line back into `m_input.text` before vanilla's `Chat.InputText` (decompile 34533) reads it —
gated on `ChatFeatures.Enabled`. Live half: **`EmojiPicker.CompleteOnSpace`**, from `Draw` on Repaint
while chat is focused — a tail of `:name ` with an exact name becomes `:name: ` with the caret put back
at the end (the field is still focused, so no `ActivateInputField`, unlike `Insert`). Config:
**`Complete Typed Emoji`** (`5 - Chat`, local, default ON, `chatCompleteEmoji`) — exists because the
regex WILL close `3:100` to `3:100:` (💯 is an emoji) and `re:fire` to `re:fire:`, the Discord
behaviour; the setting text says so. Regex python-checked on ten cases; the caret-after-rewrite and any
second `onValueChanged` are the untested edges.

**3. THE SESSION ALSO REDREW THE DEPLOY MAP.** "Deploy to server" was delegated by instruction to the
peer session `awayfromhome-86` (ListAgents → SendMessage), whose reply established the live-server facts
now in the Server rows — including that the Windows testbed this file used to call "the rig" does not
exist on either current box. That session held the deploy until the user's own go (it had a direct
"standby" order — a relayed instruction does not outrank a direct one), then deployed, verified, and
reported back. Precedent worth keeping: server-side work goes through that session, and its reports
carried md5s, not just "done".

### 0.9.7 — what changed and why (2026-08-27)

**1. THE CHAT LOG IS CLIPPED TO ITS BOX, AND THE OVERFLOW WAS VANILLA'S ALL ALONG.** `m_output` is
bottom-aligned with `overflow=Overflow` (live dump line 959) and `Terminal.UpdateChat` (decompile
37941) pours up to `m_maxVisibleBufferLength` (20) buffered lines into it as ONE string — the box
holds the newest few and the rest tower out of the top. At vanilla 18pt nobody notices; at our text
and emote sizes it was the screenshot that opened the session. `Chat_box` DOES carry a RectMask2D but
it is SCREEN-sized (clips nothing); the working mask goes on **root** in `ChatWindowFix.ApplyLogClip`,
AFTER `NormaliseRoot` has made root's rect the truth. Nested RectMask2Ds intersect, so the outer one
stays harmless. Config: **`Chat Log Stays In The Box`** (`5 - Chat`, default ON — a vanilla-look
change on upgrade, deliberate, the Buff Names precedent), applies live, rides in `PresetEntries`.
Two knock-ons handled: the link tooltip is gated to the box while clipping is on, because
`TMP_TextUtilities.FindIntersectingLink` answers from TEXT GEOMETRY, not pixels — a link scrolled
into the clipped overflow still hit-tests; and history is not lost — vanilla's own chat scroll
(`m_scrollHeight`) still pages older lines into the box.

**2. THE CHAT ENSEMBLE NOW FITS ITSELF ON SCREEN BY DEFAULT** (*"the chat fitting and being proper
needs to default to fix"* — the user's words, mid-session). `RescueOffscreenInput` stamps the
deferred-fit frame whenever ANY edge of the box hangs past the screen (margin `Band+4`, FitOnScreen's
own), on three triggers: first sight of the box each session, every FOCUS GAIN (the moment typing
starts — the input line must be visible), and any resolution change. The old inline fit handler in
`DrawDocked` became **`PumpDeferredFit`**, called from `Draw` BEFORE the focused-only early-out — so a
box shown by an INCOMING message (visible, not focused) gets fixed too, and everything docked
afterwards measures the corrected box. Still repaint-gated (the 0.9.5 lesson: Resize lands a pass
later), still postponed mid-gesture, and the once-per-resolution latch is only spent when the box
could actually be measured (`RescueOffscreenInput` returns false before layout discovery has seen it).
`ResetSession` clears the latch and the focus edge.

**3. THE COMPASS LOST ITS OUTER BOX** (*"all we need is the actual compass piece and you can still put
the heading above it"*). The tape already sits in its own `DrawInset` well — the `DrawShell` panel
around that was a frame around a frame. `DrawShell` gained a `boxed` flag (clock and weight meter
unchanged): unboxed keeps the SNAP REGISTRATION and the grip, skips fill and standing outline, and
draws a faint outline only while `Cursor.visible` (the one moment it can be grabbed). The bearing
readout and pin caption now go through `GiltFrameTheme.DrawShadowed` — no fill behind them any more.
Compass `pad` dropped 8→2: with no box the pad is invisible margin and snap lines would sit visibly
clear of the tape. **That shrink cannot creep the widget** — the compass anchors from its CENTRE and
the pad is symmetric — but if the tape ever looks off-centre after this, that reasoning is the suspect.

### 0.9.5 → 0.9.6 — built 2026-08-14 (late session), live-tested 2026-08-15, shipped as 0.9.6

The user returned with three screenshots and two feature asks, verbatim: *"would like to have the SEs
read properly from top to bottom"* (a vertical "Spring" buff name), *"what your typing you cant see at
all"* (the chat input), *"spacing"* (the button bar, showing `hout: O.`), *"the snapping is great, but
also need more of a freeform button, we already use shift to grab hidden thingies, what if we use
ctrl?"*, and *"build in some gifs, hard to test local with nothing coming stock, silly dwarf viking
stuff will do"*. Everything below compiled clean (0 warnings) and went to `The Tester` in one build.

**1. THE SIDEWAYS BUFF NAME WAS NEVER OURS — VANILLA AUTHORS IT VERTICALLY, READING BOTTOM TO TOP.**
`LayoutUpright` deliberately preserves each node's baseline rotation, and this rotation IS the baseline —
which is why the timer beside it looked "fixed" while the name did not. New `Layout/StatusEffectNames.cs`
composes a half turn onto any text under `Hud.m_statusEffectListRoot` whose AUTHORED angle reads upward
(detected by angle range (45°,135°), not by name, so modded buffs like Seasons' "Spring" are covered and
already-downward or horizontal text is left alone). Config: `Buff Names Read Downward` (`6 - HUD
Widgets`, default ON — a vanilla-look change on upgrade, deliberate). Three structural notes: it runs
BEFORE `LayoutEngine.LateUpdate` so LayoutUpright collects the flipped pose as its baseline and the two
compose instead of fighting; it stands down per-node via `LayoutUpright.ClaimedLastPass` while the player
has the strip rotated; and it reuses the 0.9.4 childCount+torn rebuild detection because
`Hud.UpdateStatusEffects` still clones the whole row on any count change. ⚠️ **Not verified in game: the
flip rotates about each node's own pivot** — if a name visibly shifts sideways when flipped, the pivot is
not centred and the module needs the pivot-compensation trick from `LayoutEngine.ApplyOne`.

**2. THE INVISIBLE INPUT WAS A FIXED-HEIGHT BOX WITH A 40-POINT KNOB.** The chat input is 35.5 units tall
(a prefab constant sized for vanilla's 18pt) and a TMP input field MASKS its text area, so `Chat Text
Size` past ~28 clipped the typed line to literally nothing. `ChatWindowFix.SizeInputToFont` now grows the
field with the font (returns exactly 35.5 at 18pt, so an untouched install is untouched) and holds the
LOG's bottom edge above the input band — the log is full-stretch over the whole box, and 0.9.4's emote
lines are tall enough to bury the input. Runs from `ApplyTextSize`, so it applies live with the slider.

**3. `hout: O.` WAS THE S(82) GUESS DYING OF OLD AGE.** `MinHorizontalStripWidth` budgeted `S(82)` per
button — never measured, wrong three ways: the "on" states draw in `Primary` (16pt vs `Button`'s 13pt),
`Pt()` adds the flat font deltas after the scale so "Button Text Size" widened text but not budget, and
the styles clip centred text at BOTH ends (hence the missing S). The minimum is now MEASURED from the
widest fixed label per slot in the style that draws it; the gap grew S(4)→S(6); and the reply/trade
partner names are ellipsised to fit their actual button (`FitLabel`) instead of a character count. The
metrics are shared consts so the minimum and the drawing cannot drift apart.

**4. MODIFIERS: Ctrl IS NOW THE FREEFORM KEY, SHIFT GRABS THE PIECE INSIDE.** The user asked for "a
freeform button" on Ctrl (misremembering Shift as the piece-inside key — it was Ctrl; Shift only did fine
rotation on `[`/`]`, which it keeps). `LayoutSnap.Wanted` treats Ctrl OR Alt as suspend (Alt kept as a
free alias); `LayoutEditor.SectionModeWanted` inverts on Shift. Footer, both config descriptions and the
code comments all updated — grep for stale "Ctrl" hints before believing any doc string about edit mode.

**5. SIX STOCK EMOTES ARE EMBEDDED**: `:skol:` `:chop:` `:vikingdance:` `:longboat:` `:dwarfrage:`
`:huzzah:` — 64px hand-generated pixel-art GIFs in `EmojiAssets/anim/`, where **the filename IS the
shortcode** (no emojimap entry needed; the csproj glob picks them up; collision-checked against the
existing 154). **The generator is in the repo: `EmojiAssets/make_stock_emotes.py`** — pure-stdlib Python
with its own GIF89a/LZW encoder (this box has no Pillow), one function per emote; run it with an output
dir and copy the results into `anim/` to add or retune emotes. Frames were verified visually via
ImageMagick strips. Server emotes of the same name still win (priority 3 > 1), by design.

**6. THE WONDERLAND MECHANISM IS BUILT AND DORMANT.** `Layout/WonderlandLayout.cs` (embedded preset,
revision-gated extraction into `presets/Wonderland.json`) + `UI/WonderlandPrompt.cs` (the main-menu
"Keep your current or try Wubarrk's Wonderland default layout?" window, drawn from `Plugin.OnGUI`, gated
on `FejdStartup.instance`, claims nothing from UIFocus) + two bookkeeping ints in `8 - Window Positions`
(`Wonderland Layout Offered` / `Extracted`, NOT in PresetEntries). "Try Wonderland" saves the current
screen as preset `Previous` first, then loads Wonderland — both work from the menu (verified against the
code: settings are cfg writes, `ApplyAll` replaces the store, discovery re-reads it on world entry; all
three `SettingChanged` handlers a menu-time load can fire are null-guarded, checked this session).
**Everything stands down while the embedded resource is absent — which it currently is. To light it up:
the user arranges a screen in game, saves it as the preset `Wonderland`, and the file from
`config/VikingOS/presets/Wonderland.json` (under the Gale profile's BepInEx) goes into the repo as
`Presets/Wonderland.json`; rebuild. Then add a CHANGELOG line for it — 0.9.5's entry deliberately does
not mention it while it cannot appear.**

**7. CHECK-ON-THIS ITEMS LANDED**: §3 degenerate-screen guards in `LayoutMenu`, `TradeWindow` and
`LayoutEngine.ClampToScreen` (`EmojiPicker`'s own was READ and is already safe — `Mathf.Max`-ordered
bounds, no config write path; no change needed). §4 `HideAndDontSave` on the panel/badge textures AND
their sprites, and on the emote atlas textures, sprite assets and materials; the `PanelSprite`/
`BadgeSprite` cache keys now latch at the BOTTOM of the build (the Fatty latch-at-top bug, found live at
`PanelTheme.cs:623`); same bottom-latch fix applied to `GiltFrameTheme.BuildStyles` — ⚠️ **that file is
in `libs-Tools` (outside this repo's git) and is compiled by other projects too**. §6's build papercut is
fixed: the csproj PostBuild is now MSBuild `MakeDir`/`Copy`, so a Linux build says "Build succeeded" and
means it.

**8. LIVE-TEST FIXES (2026-08-15, second 0.9.5 build `f4f4481d…`)** — the tester's first run surfaced
three things, all fixed and redeployed the same day:
- **The stuck sideways buff timer** (screenshot: timer vertical, enforced every frame, after resetting a
  rotated strip). Root cause: `StatusEffectNames` skipped LayoutUpright-claimed nodes when WRITING but
  not when COLLECTING, so a timer wearing the +90° cancellation was collected as an "authored vertical
  name"; the reset lifted the claim and the flip of that poisoned baseline was rewritten forever. Two
  guards now: claimed nodes are skipped at collect too, and the apply pass refuses to touch any node not
  currently wearing our target or its collected baseline (foreign pose → torn → recollect). In-game
  unstick without redeploying: any buff count change rebuilds the row clean.
- **Chat box narrower than its measured button bar** (*"chat needs to widen to fill the area"*): new
  `ReconcileChatWidth` in `ChatOverhaulWindow` grows the box to the bar's width, one-shot per measured
  bar width, through the ordinary Resize channel (left edge held). Never fires mid-drag/mid-grip.
- **Chat ensemble hanging off the screen edge** (*"needs a nudge back on screen"*): new
  `LayoutEngine.FitOnScreen(target, margin)` — the STRONGER clamp that pulls a PARTIALLY offscreen box
  fully back on (ClampToScreen deliberately rescues only fully-off boxes). Called from the reconcile.
  Carries the same §3 degenerate-screen guard.
- Also learned in that test: **LayoutReflow needs ≥2 live buffs** to detect the StatusEffects lattice
  (MinChildren=2, and one entry has no pitch to measure) — a single buff makes "narrow the strip to get
  a vertical stack" a visible no-op. Not a bug; tell the tester to have two foods up.

**9. THE ALIGNMENT FIX THAT MADE 0.9.6 (2026-08-15, after the test verdict)** — the one failure the
tester named: box wide enough but out of line with the gold frame. `ReconcileChatWidth`'s `FitOnScreen`
ran in the same pass as its `Resize`, and `Resize` only records channel state — the engine writes the
RectTransform NEXT pass — so the fit measured the pre-resize box and the widening landed overhanging the
edge, with the one-shot guard ensuring nothing re-corrected it. Now: the reconcile stamps
`_fitAfterFrame`; `DrawDocked` runs `FitOnScreen` + `Commit` on a later **Repaint** event only (input
events on the next frameCount still precede that frame's engine pass), re-reads the chat rect, and the
gesture guard postpones rather than cancels. **General lesson for anything built on the channel API:
`Resize`/`Nudge`/`SetScale` take effect a pass later — never measure the rect in the same breath.**

**What has NOT been done for 0.9.6:** the alignment fix itself is untested in game; the Thunderstore
and Hexium uploads (user's own — both zips ready, see Package row); README untouched, server untouched.
Everything else IS done: committed, tagged `v0.9.6`, pushed, GitHub-released (hexium zip as asset),
dual-packaged, deployed to `The Tester` (BOTH plugin folders — see the Client row).

### 2026-08-14 — a read-only session: the 0.9.4 verdict, CHECK-ON-THIS, and the Wonderland design

**Paused early ("worky work") with NOTHING built, changed or committed.** What it produced is knowledge,
recorded here so the next session starts at the code instead of at the reading.

**The instruction queued for next session, verbatim:** *"standby to create the default Wonderland Client
layout, would also like the option to pop up to users when valheim loads the main menu 'Keep your current
or try Wubarrk's Wonderland default layout?' other mods do this with configs, so it should be possible.
Also CHECK-ON-THIS.md"*. The design and the plan are items **0b** and **0c** of "The next thing". The
LAYOUT itself is the user's in-game task — they said "standby"; when they hand it over (recommend they
save it in game as a preset named **`Wonderland`** and say so), embedding it lights the feature up.

**`CHECK-ON-THIS.md` was read in full** (left 2026-08-14 by the Fatty session; lives in the repo root,
untracked). Verdict on its items: §1/§2 are "not present here, don't hunt"; **§3 (degenerate-screen clamp
oscillation) and §4 (three runtime textures missing `HideAndDontSave`) are real and accepted as work**;
§4b is the Linux/Wayland compositor finding — a settings fix, NO code, and probably 0.9.4's
"mouse trapping" report; §6 is tree-state measurements (folded into the table above) plus the Linux build
papercut. Two additions from this session's own reading: `LayoutEngine.ClampToScreen` (`LayoutEngine.cs:477`),
which §3 flagged unreviewed, WAS reviewed — it is edit-mode-only but writes `entry.Offset` (which reaches
layout.json on the next Commit), so it deserves the same cheap guard; and `EmojiPicker`'s own
`ClampToScreen` at `:493` is still the one nobody has read.

**`njord132issue.txt`** (untracked, 324KB) is somebody else's full BepInEx startup log — Gale `DEFAULT`
profile, 184 plugins, Windows user "mdkam" — evidently a bug report against Njord 1.3.2. Not VikingOS
work. **Leave it untracked; do not commit it.**

### 0.9.4 — five reported items (2026-08-12). ✅ Ran 2026-08-14 — *"seems okay"* (soft verdict, no per-item sheet).

Verbatim: *"Mouse trapping and clicking issues similiar to the other mouse capture isues we had, only this
time is very specific to using the mouse with the emoji menu"*, *"Need a better base layout that all the
pieces are actually in line with eachother"*, *"Needs performance improvements, sometimes the borders and
stuff lag on closing and opening"*, *"we need to rotate SEs when they get rotated, similiar to what we did
with the health number"*, *"GIFs are way to small in the chat"*.

**1. THE MOUSE BUG WAS NOT THE EMOJI MENU'S. Every control this mod draws had it, and the emoji grid is
just the one you click repeatedly.** `ChatOverhaulWindow` and `TradeWindow` only ever claimed
`SetWantsCursor` — which frees the pointer and tells `Player.TakeInput` nothing at all.

> **THE REASON IT SURVIVED SEVEN MONTHS IS THAT VANILLA WAS COVERING FOR IT, AND THE CLICK IS WHAT REMOVES
> THE COVER.** `Chat.Update` (34306-34311) drops the input's focus on ANY Mouse0 down while focused —
> `SetSelectedGameObject(null)`, then `m_input.gameObject.SetActive(false)`. So while you are typing,
> `Chat.HasFocus()` is answering for us; the instant you press one of our buttons it stops, in the same
> frame, and a held left button is an attack.

**AND IT CANNOT BE FIXED FROM OnGUI**, which is the 0.9.2 lesson arriving one door along. Unity runs every
Update before any OnGUI, and both `TakeInput` overloads are consulted from Update — so a claim raised while
drawing is raised *after* the game has already asked and been refused. The emoji grid DID claim, correctly,
from `Draw` — one to two frames late, every time it opened. **The claim is therefore now raised on HOVER,
from `Plugin.Update`, before there is a click to be late for** (`ChatOverhaulWindow.PumpInputClaim`,
`TradeWindow.PumpInputClaim`, and `EmojiPicker.Watchdog` re-asserting under the watchdog's own condition).

- **`Cursor.visible` gates the hover test, and without it this would have been a disaster.**
  `Input.mousePosition` does not stop reporting while the cursor is locked — it keeps whatever it had when
  the pointer was last free. A player who closed chat with the pointer on the strip would have walked away
  unable to attack, with the answer never changing because the position never changes.
- **`SetBlocksGameInput`, not `SetHasTextFocus`** — nobody is typing at a grid of pictures, and text focus
  is what stands a rebound letter hotkey down. Same reasoning 0.9.2 gave for edit mode.
- **`LayoutEditor.HandlePanelKeys` now relays Tab and M for WHOEVER holds the gate**, not just for edit
  mode. Blocking game input takes vanilla's own panel hotkeys with it (`InventoryGui.Update` 41462,
  `Minimap.Update` 47165), and 0.9.2 already solved that once — a second copy would have been the wrong
  answer to a solved problem.

**Four more holes closed while in there, three of which were their own mouse-trapping reports waiting to
happen:** the grid could not be dismissed by clicking away (only Escape, × and the ☺ button); it held the
pointer forever if the emote library was empty, in the one spot the watchdog *cannot* see because the same
pass that draws nothing is the pass stamping its clock; `_addonRect` was treated as live long after the
strip stopped drawing, so a world click where chat *used to be* unlocked the cursor for half a second
mid-fight (`ChromeOnScreen` now gates it); and `_chromePressed` had no deadline, which was harmless while
it only kept a window visible and is not once it holds the game's input.

**2. THE BORDERS LAGGING WAS A CACHE BUG, NOT A PERFORMANCE BUG**, and the distinction mattered — the
report said "performance" and the fix is not in any hot loop. `PanelFrame.RescanIfDue` invalidated its
background list when an entry went Unity-null. **Valheim closes a panel with `SetActive(false)`, so nothing
ever goes null**: opening a chest left the frame around the old set for up to `RescanSeconds` (0.25s) and
then jumped, and closing one left it wrapped around a box that was not on screen. Now keyed on
`activeInHierarchy` per entry PLUS an O(1) signature of the four panel roots, so an *appearance* is caught
too — a null sweep can only ever notice things leaving. The timer stays as the backstop.

**3. THE DEFAULTS COULD NOT HAVE BEEN FIXED BY PICKING BETTER NUMBERS.** Every VikingOS widget is measured
from its own text, so a stored fraction naming the box's TOP-LEFT CORNER cannot express "line these two
up": whatever pair of values agreed at one text size disagreed at the next. `HudWidgets` now hangs each
widget from a declared **anchor** — clock and compass from their centres, weight meter from its right edge
— so writing 0.5 to both is the same line permanently, at any resolution, whatever either box grows to.
`AnchorInset` and `AnchorFraction` must stay each other's inverse or a widget creeps every time it is
picked up and put down.

`Layout/LayoutDefaults.cs` then arranges them once, on the first drawn frame, from the boxes as they
actually measure this session. Notes on it that are not obvious:

- **`presets/Default.json` wins over the built-in arrangement.** That is the standing ask from 0.8.0 in its
  original form — arrange the screen in game, save it as `Default`, and it IS the shipped layout with no
  code change. **The built-in one deliberately moves nothing of Valheim's own**; a preset can, because
  somebody chose it by name.
- **⚠️ `ConfigEntry.DefaultValue` CANNOT be used to ask "has the player placed this".** It is the obvious
  way to write it and it is wrong: these six entries are bound through `ConfigManager.Legacy()`, which
  returns the player's own saved value out of the pre-0.9.0 section when one is present. On a profile making
  that jump, `DefaultValue` IS the position they chose. The shipped literals are spelled out in
  `LayoutDefaults` instead, with that reasoning attached.
- **Every widget is placed, including switched-off ones.** This runs once and never returns, so placing only
  what is currently drawn would land a compass enabled next month on top of the clock. Only the vertical
  stacking needs a measurement; anchors make everything horizontal free.
- An existing arrangement is **converted, not rearranged** — same pixels, re-expressed against the new
  anchors, nothing visibly moves.
- A **`Default` button** on the preset row re-runs it, and says which of the two sources it used.

**4. THE STATUS EFFECT BUG WAS TWO BUGS, AND THE TEXT HALF WAS ALREADY BROKEN.** `LayoutUpright` handled
text and not icons, so a rotated buff row tipped every icon onto its corner. Underneath that:
**`Hud.UpdateStatusEffects` (40455) does not add or remove one entry when a buff changes — the moment the
count differs it `Destroy`s every entry and `Instantiate`s the whole row again.** The cache was keyed on
the *owner's* instance id, which never changes, so the held nodes were dead and their replacements had
never been straightened: a rotated strip came back sideways the moment anything changed. `childCount` on
the list root is an exact O(1) signal (`m_statusEffectListRoot` IS `hudroot/StatusEffects`, and the clones
are parented straight to it). **The old set is restored before re-collecting**, or a surviving node records
our own correction as its baseline — the 0.8.2 trap from a new direction.

> Which images count as icons is a rule, not a name check: **not stretch-anchored** (`anchorMin != anchorMax`
> means it resizes with its parent, i.e. it is a background) and **not under a `GuiBar`** (which rewrites its
> fill's `sizeDelta.x` every frame, and whose fill IS point-anchored, so it is the case the first test
> cannot see). Live dump: `Icon` and `Cooldown` are `a[(0.5,0.5)..(0.5,0.5)]`, `TimeBar/bkg` is
> `a[(0,0)..(1,1)]`. Backgrounds and bars still rotate — those are the shape of the thing, not something to
> read.

**5. GIFs DREW AT EXACTLY ONE LINE OF TEXT TALL, AND THAT WAS NEVER A DECISION.** TMP scales a sprite by
`fontSize / faceInfo.pointSize`; setting `pointSize` to the atlas cell height is what makes an emote track
the chat font at all, and one-line-tall fell out of the arithmetic. New `Emote Size` (`5 - Chat`, default
**2**, range 0.5–4) divides `pointSize`, with `lineHeight`/`ascentLine`/`descentLine` divided alongside so
the line box grows to hold the sprite. **A multiple of the line, never a pixel count** — an emote that
ignored the chat text size would be wrong again the next time anybody changed it. Re-applied to the live
atlas with no rebuild (only the ratio changes, not a pixel) plus `SetAllDirty()`, because a config slider
fires on every notch and rebuilding would re-decode every GIF on disk. **Atlas cells are 56px/48px, which
is what caps the range at 4**; past ~3 it is upscaling past the pixels that exist.

**What has NOT been done for 0.9.4:** not committed, not tagged, not released, not mirrored to the
server. (It HAS now been deployed to `The Tester` and run — 2026-08-14, "seems okay" — see the session
section above; the deploy and the run happened after this section was first written.)

### 0.9.2 — six reported bugs and two features (2026-08-08). ✅ RAN AND PASSED (2026-08-12).

The whole list, verbatim: *"when trying to move ui elements the player is constantly attacking and
moving"*, *"emjois work but emjoi button in chat is broken and does nothing"*, *"comendium has no ui
applied to it"*, *"background color selction does nothing"*, *"background opacity does nothing"*,
*"audit all color and ui user options for correctness and function"*, *"make it easier to lock on to and
move whole sections at once"*, *"better snapping"*.

**1. Edit mode never took the game's input, only the cursor.** `SetActive` called
`UIFocus.SetWantsCursor` and stopped there — so every drag was a held left mouse button the game read as
an attack, every nudge was an arrow key, and the camera turned under the pointer. **`e.Use()` cannot fix
this and it is worth knowing why**: IMGUI events and ZInput are two independent readings of the same
physical button, so consuming one tells the game nothing. `Chat.HasFocus()` is the single gate both
`Player.TakeInput` (17774) and `PlayerController.TakeInput` (22606) open with, and UIFocus already
patches it.

- **`UIFocus` gained a THIRD registry, `SetBlocksGameInput`, rather than reusing `SetHasTextFocus`.** Both
  reach the same postfix, but they answer different questions and one caller needs them apart: the gate
  that stands a hotkey down while the player is typing. Nobody is typing in edit mode, and claiming text
  focus would jam that gate on for as long as the overlay was up — for an overlay whose only way out IS a
  hotkey, that is being locked in.
- **`LayoutEditor.TypingSomewhere` no longer calls `Chat.HasFocus()`.** It spells vanilla's own three
  lines out instead, because the standing rule bit again: once you patch a predicate you cannot use it to
  ask the original question, and edit mode is now one of the things that makes it true. A rebound LETTER
  key would otherwise open the editor and never close it.
- **Tab and M are handled BY the editor while it is up** (`HandlePanelKeys`), because the same gate is
  what vanilla's own panel hotkeys hang off — blocking input would otherwise have traded one bug for
  another, and "F10, then open the inventory and arrange it" is the entire workflow. Two keys only: the
  Compendium, Skills and Trophies are uGUI BUTTONS on the inventory screen and those never went through
  `TakeInput` at all. Gated on the same stand-downs vanilla applies, or Tab typed into the console would
  open the inventory behind it.

**2. The ☺ Emoji button had done nothing since 0.9.0, and the 0.9.0 watchdog is why.** `Watchdog` closes
the grid if it has not drawn in two frames; `ToggleBrowse` set `_browseOpen` without stamping
`_lastDrawnFrame`, which is `-1`. Unity runs Update before OnGUI, so the click landed in OnGUI of frame
N and Update of frame N+1 computed `N+1 - (-1)` and shot it before it had ever been given a frame to
paint in. Every click, forever, with no log line. One line: stamp the clock when the grid OPENS, not when
it first paints — two different moments and only one of them is under the watchdog's control.

**3. The Compendium is `InventoryGui.m_textsDialog`** — the object is `Inventory_screen/root/Texts`, its
component is `TextsDialog` and its own title reads "Valheim Compendium". Its background is
`Texts_frame/bkg`, sprite `woodpanel_texts`, an ordinary member of the family `PanelTheme` already
recognises. **It was never skipped by a rule; it was never walked**, because `Roots(gui)` named four
fields and it is a fifth. Skills, Trophies and Variants had the identical omission and are added with it.

> **THE FRAME NEEDED A DIFFERENT RULE FROM THE RE-SKIN, and this is the interesting half.** All four
> dialogs draw a full-screen `darken` Image and then their own panel over the inventory. `PanelFrame`
> merges OVERLAPPING boxes unconditionally — there is no way to draw two frames through each other and
> read them as two windows — so a 1200x800 dialog over the inventory would have produced ONE frame around
> the union of the dialog and everything it was covering. A gilt rectangle with a great deal of nothing
> inside it: the exact failure the coverage gate exists for, in its fifth disguise. So `Roots` (what we
> re-skin) and `CollectBackgrounds` (what is a box on screen right now) are now separate questions, and
> while a dialog is up it is the only thing framed. `PanelFrame` also had to learn to rescan the moment
> the active overlay CHANGES — its 0.25s timer plus dead-entry check cannot see it, because the old
> backgrounds are all still perfectly alive.

**4 and 5. Panel Colour and Panel Opacity did nothing to Valheim's panels, and it was one bug with two
names.** `Apply` re-ran on every colour change and changed nothing: its first pass only accepted an Image
whose sprite name began `woodpanel`, and after the first Apply every one of them is called
`VikingOS_Panel`; the second pass skips anything already in the ledger. Several hundred Images walked,
zero changed. Three fixes, and the middle one is the real one:

- **A ledgered Image is re-swapped**, with its recorded `Original` left alone — overwriting that with what
  we drew last time is the "never let a restore record its own output as the original" trap from 0.8.2.
  The ledger is asked BEFORE the sprite, so a null sprite cannot hide a panel we own from its own re-apply.
- **`PanelSprite`/`BadgeSprite` repaint in place and never destroy the Sprite.** Every argument to
  `Sprite.Create` there is a constant; only the pixels change, and they live in a texture every Image
  already points at THROUGH that sprite. So a repaint reaches panels this pass will not walk — closed
  tabs, another mod's copies, anything the ledger has forgotten. Destroying and re-creating was also
  actively unsafe: the first Image re-swapped in a pass killed the sprite every later Image was still
  holding, and `image.sprite` came back as Unity's fake-null.
- **The colour entries hook `OnColourChanged`, not `OnToggled`.** `OnToggled` was wrong in both
  directions: with the theme ON it took the (broken) Apply path, and with it OFF it took the Restore path —
  so dragging an opacity slider with the theme off swept the whole inventory tree and wrote a
  FEATURE-HEALTH line per notch, to undo work that had not been done. **A colour change can never mean
  "switch the theme off".**

**6. The audit found one systematic fault and one piece of dead code.**

- **Nine hardcoded `new Color(1f, 0.85f, 0.4f, a)` literals** — every corner grip in edit mode and on the
  HUD widgets, the hover and drag highlights, the pin outline and halo, the emoji grid's hover tint. All
  of them are the SHIPPED gold, so setting Metal Colour to silver recoloured the frames and left every
  handle on the screen gold. `GiltFrameTheme` gained `Metal(a)` / `MetalBright(a)` / `MetalDeep(a)` and
  everything tinted with the metal goes through them. **The green "you changed this" tint and the red
  group border deliberately did NOT move**: those are meanings, not decoration, and a player who recoloured
  their frames green would lose the only mark that separates changed from unchanged.
- **`LayoutDiscovery` had two roots that never resolved**, added in 0.8.1: `InGui("SkillsDialog")` and
  `InGui("TextsDialog")` are COMPONENT names, and those objects are not children of IngameGui anyway.
  Deleted rather than repointed — the Inventory root has been walking them the whole time as `root/Skills`
  and `root/Texts`, and fixing the lambdas would have registered the same Compendium twice under two ids,
  so whichever one the player dragged is the only one `layout.json` would remember.
- Everything else checked out. Every entry in `4 - Text Sizes` reaches its own style through
  `ApplyTheme` → `BuildStyles`; Metal Shadow/Highlight correctly apply only with Derive Metal Tones off;
  the compass pin entries, the layout switches and the chat entries all have live consumers.

**7. Grab Whole Sections** (`7 - Layout`, default ON — a behaviour change for anyone upgrading). Before
this the only way to pick a panel up by pointing was its 10px red border: the pick rule is
smallest-box-wins and a panel's interior is wall-to-wall children. Now the interior grabs the panel and
**Ctrl reaches the piece inside**; Ctrl INVERTS the setting, so neither behaviour is ever unreachable.

> **Promotion walks UP from the exact hit rather than picking "the biggest group containing the cursor".**
> That was the first attempt and it is a worse rule: large groups overlap (the large minimap covers the
> screen, build mode sits over the HUD) so it hands you whichever giant box happens to be there. Walking
> up the hit's own ancestry — by id prefix, since an id IS a path — cannot make that mistake. And the
> border band is SKIPPED while sections are on, or the one place on a panel that would not give you the
> panel is its own outside edge, which is exactly where you would aim for it.

**8. Snapping moved into `Layout/LayoutSnap.cs` and now covers three gestures instead of one.** Corner-grip
resizing snaps the edge under the cursor (only that edge — the opposite one is being held still on
purpose), and the clock, weight meter and compass both snap and ARE snap targets. `Snap Distance` is a new
setting. The resize path had to be rewritten from frame-to-frame deltas to start-anchored totals with a
running `_resizeApplied`, for the reason the file already gave about moves: a per-frame delta pipeline
feeds each frame's snap correction into the next frame's input and the edge fights the guide.

> The widget rect registry is **double buffered**, and that is not fussiness. A widget handles its own
> MouseDown as it draws, and it draws before the widgets after it in the pass — so a gesture starting
> mid-pass that read the working list would see only the widgets ahead of it. Guides read the last
> COMPLETE pass.

**What has NOT been done for 0.9.2:** **not deployed to either Gale profile, not mirrored to the server,
and NOT RUN.** Packaged, committed, tagged and released — see the table. The two Gale profiles were left
alone on purpose: `MinimumRequiredVersion` moves with the version, so bumping the Wonderland client locks
it out of whatever server it plays on, and this file has never recorded which server that is.

### 0.9.1 — the compass reads the map (2026-08-07). UNTESTED in game.

Instruction: *"update the hud compass to read and show map pins, including all custom maps pins from
tortalportal or any other mod that would leave a map pin, also should be able to see other players little
red guy there"*.

**THE WHOLE FEATURE RESTS ON ONE FACT: every pin in the game is in `Minimap.m_pins`.** `Minimap.AddPin` is
the only public way to make a pin and its last act is `m_pins.Add` (decompile 48581) — so TortalPortal's
portals, KG Marketplace's NPCs and anything written next year are already in that list before we look. **A
per-mod support list would be pure liability here** and `UI/CompassPins.cs` says so at the top: read the
list the minimap reads, and "on the map" and "on the compass" cannot drift apart.

**Other players cost nothing extra for the same reason.** `Minimap.UpdatePlayerPins` calls
`GetOtherPublicPlayers` and feeds each one through `AddPin` as `PinType.Player` (47781), so the red figures
are ordinary `m_pins` entries carrying the map's own sprite and the player's already-censored name,
already restricted to those sharing their position and already smoothed towards their last known spot.
**Reading the peer list directly would have been more code AND less correct** — the compass would then have
its own opinion about where someone is.

`m_pins` is private, so `CompassPins` is reflection (`AccessTools.Field`), re-read each refresh rather than
cached: a cached `List` reference outlives the `Minimap` it came from across a world change. Three fields:
`m_pins`, `m_visibleIconTypes` (the map's filter buttons — a type hidden on the map is hidden here) and
`m_sharedMapDataFade` (shared-map pins are drawn only while that overlay is up, and grey when it is, which
is mirrored exactly). A missing `m_pins` sets `_broken`, logs one FEATURE-HEALTH line and **leaves the
compass working as a compass** — a game update costs the player their pins, not their heading.

Rebuilt at **10 Hz**, and the marks store an **ABSOLUTE** bearing with the view's heading subtracted at
draw time — so a mark slides under the centre line at the frame rate while the list behind it is cheap.

**The pin limit is applied by distance rank across the WHOLE map, not across what is in front of you.**
Culling by what is on screen would mean the tape's contents changed as you turned, and a compass whose
readings depend on which way you are already facing is worse than none.

**Layout, and why it is shaped this way:**
- Pins get a **band of their own** along the top of the well. Sharing the letters' line is how a cardinal
  ends up hidden behind a portal icon at the moment you are steering by it. `Compass Pin Size` grows the
  **band**, not just the icon, so turning it up never spills into the letters.
- **The caption row is reserved whether or not anything is named.** It comes and goes as you turn, and a
  box that changes height under the cursor is a box you cannot grab — the same rule the chat button bar
  learned in 0.8.1.
- Only the mark nearest the centre gets named, within 12°.

**`CentredKey` is the one style in `HudWidgets` with `richText = false`, and that is deliberate.** It draws
text somebody ELSE wrote — a pin name off a shared map or out of another mod. Every `GiltFrameTheme` style
has `richText` on, so a pin called `<size=200>x</size>` would be obeyed and would push the caption out of
the row whose height was measured before it was known. Clipped rather than Overflow for the matching
reason: it is the one row whose width is not derived from its own contents.

**`GiltFrameTheme.DrawDot` sets and restores `GUI.color` ITSELF**, so an outer tint is thrown away — the
fallback dot (drawn only for a pin whose type has no sprite) has the fade multiplied into the colour it is
handed. The sprite path tints through `GUI.color` normally, because `DrawTextureWithTexCoords` honours it.

**Six new settings** in `6 - HUD Widgets`: `Compass Map Pins`, `Compass Players`, `Compass Pin Names`,
`Compass Pin Range` (0 = no limit), `Compass Pin Limit` (24), `Compass Pin Size`. **All six are in
`PresetEntries`** — whether the strip carries pin icons is part of what a saved screen looks like.

**HUDCompass (Neobotics) is marked a HARD incompatibility in the README and CHANGELOG**, by instruction:
both mods draw a heading strip with map pins across the top of the screen. **Nothing in the code detects
it** — that was not asked for and was not added; a player running both gets two compasses and no warning
beyond the README. **The runtime check is owed for 0.9.2 — see item 0 of "The next thing".**

**What has NOT been done for 0.9.1:** not deployed to either Gale profile, not packaged, not mirrored to
the server, not committed. The state table above is the truth on disk.

### ⚠️ A text-encoding accident nearly shipped in 0.8.2 — read the standing rule

Found in the diff while preparing the commit, not by testing. A PowerShell rewriting pass had re-encoded
several files as CP1252, turning every non-ASCII character in them into mojibake: the `☺ Emoji`, `↩ Reply`
and `⇄ Trade` buttons, the `…` truncation mark, `TRADE —`, `✔ Confirmed`, the `×` close button and the HUD
clock's `·` separator, plus 38 lines of `CHANGELOG.md`. **It compiled clean with zero warnings**, and the
0.8.2 DLL that had already been deployed, packaged and mirrored to the server contained all of it.

Repaired at source, rebuilt (md5 `ff895f…` → `fc7b0c…`), re-verified by searching the built assembly's
UTF-16 string heap for each correct codepoint and the absence of each corrupt one, then redeployed
everywhere. See **"PowerShell 5.1 reads and writes CP1252"** in the standing rules for how to detect it
and how not to cause it, and **`libs-Tools/TEXT-ENCODING-FACTS.md`** for the cross-project version with a
ready-made scanner.

**The blast radius beyond this repo is UNKNOWN.** Two files in `libs-Tools` are confirmed damaged already —
`IMPLEMENTATIONS/SharedInfrastructure.md` and `VALHEIM-DEDICATED-SERVER-FACTS.md` — and the other project
folders have never been swept. Worth one scanner run at the start of any session that touches them.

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

**0. ✅ DONE 2026-08-15 — PUSHED AND RELEASED.** The credentials blocker dissolved: `gh` is now
installed at `/usr/bin/gh` and **authenticated as RGlabs84 (keyring)** — someone signed in between
sessions. This session pushed `master` with tags `v0.9.4` and `v0.9.6`, then created BOTH GitHub
releases: **v0.9.4** with `VikingOS_v0.9.4.zip` as its asset, and **v0.9.6** (latest) with
`VikingOS-v0.9.6-hexium.zip` — the Fatty/Wings dual-release pattern, where the GitHub release carries
the hexium zip and the `-thunderstore` twin (banner README) waits for the user's own Thunderstore
upload. The release asset is the zip's survival — older local zips get deleted by instruction after
release. `njord132issue.txt` stays untracked (someone else's log). **`libs-Tools` changed in the 0.9.4
session** (`SharedUI/UIFocus.cs`, `IMPLEMENTATIONS/*`) **and again on 2026-08-15**
(`SharedUI/GiltFrameTheme.cs`, bottom-latch fix) — it is outside version control; the repo's diff is
not the whole change.

**0a. ✅ RUN 2026-08-15 — verdict *"everything else works"* with one failure (chat/frame alignment,
fixed as 0.9.6 — see the verdict section up top).** The 2026-08-27 screenshot ran on 0.9.6 and showed
the frame, bar and box agreeing, so the 0.9.6 alignment fix is now "believed working" by sight.

**THE 0.9.7 CHECKS, all untested (on `86fd5f5e…`, deployed to `Test-icles`):**

- **The log stays in the box.** Fill the chat past its height (an `/emotes`-style dump does it in one
  message) — nothing may draw above the box top or behind the button bar. Toggle `Chat Log Stays In
  The Box` off and vanilla's spill must return, live.
- **The self-fit.** Drag the chat so its bottom hangs off the screen, close chat, press Enter — the
  whole ensemble must pull fully back on with the input line visible, and STAY where it lands
  (layout.json). Then a resolution change with the box parked near an edge: same pull-back.
- **The compass.** No panel behind it — just the tape well, heading above, caption below, all three
  readable over bright sky/snow (the new drop shadows are what carries that). With the cursor free, a
  faint outline must appear and the widget must still drag, snap (both directions) and grip-resize.
  ⚠️ If the tape sits visibly off its old spot, the pad-shrink reasoning in 0.9.7 §3 is the suspect.
- **The tooltip gate.** Hover an item card link in a visible log line — tooltip works. Hover the empty
  air ABOVE the box where clipped lines would be — nothing may pop.

The 0.9.6 sheet that was run, kept for the next full pass:

- **Chat Text Size at 30+, then type.** The line being typed must be fully visible, and the newest log
  lines must sit ABOVE the input rather than over it. Slide the setting live and watch the input grow.
  Then back to 18 and confirm the box looks exactly as it always did.
- **The button bar.** All five labels whole at default settings; raise Button Text Size and All Text Size
  and confirm the bar WIDENS rather than clipping (`Shout: ON` is the canary). A long whisper-reply name
  must end in `…` inside its button, not run under its neighbour.
- **Buff names.** With a buff up (food, Rested, a Seasons season), the vertical name must read TOP TO
  BOTTOM. ⚠️ **If a name sits visibly displaced sideways from its icon, that is the pivot caveat in the
  0.9.5 section** — report it, don't live with it. Toggle `Buff Names Read Downward` off and confirm
  vanilla's upward text returns. Then gain/lose a buff with it on — the rebuilt row must read down too.
  Then rotate the whole StatusEffects strip 90° in edit mode: icons upright, names still reading down.
- **Modifiers in edit mode.** Ctrl+drag must move an element FREEHAND (no gold guides, no snap); Alt
  must do the same; Shift+click inside a panel must grab the individual piece; a plain click the whole
  panel. The footer must say so.
- **Stock emotes.** Type `:skol:` and `:vikingdance:` in chat — animated, about two lines tall. Open the
  ☺ picker and find all six. This is also the first live test of the whole embedded-GIF path with OUR
  OWN encoder's files, so any one of the six failing to decode is worth its own report.
- **The menu round trip (the §4 fix).** Enter a world, out to the main menu, back in: panel backgrounds,
  badge rings and chat emotes must all still draw. Before this session that was a real (unreported)
  break waiting to happen.
- **The Wonderland prompt must NOT appear** — the resource is absent, the whole feature is dormant. If a
  gold window shows up at the main menu, something is wrong.
- Minimise mid-session and come back (the §3 guard): no visible effect is the pass.

**0b. LIGHT UP WONDERLAND — the mechanism is built, only the layout is missing.** The user arranges the
whole screen in game and saves it as a preset named **`Wonderland`** (F10, preset row). Then: copy
`.../profiles/The Tester/BepInEx/config/VikingOS/presets/Wonderland.json` into the repo as
**`Presets/Wonderland.json`**, rebuild (the csproj glob embeds it), redeploy, and the main-menu prompt
comes to life by itself. Add the CHANGELOG line for it at that point — 0.9.5's entry deliberately omits
it while it cannot appear. Test: prompt shows once; "Keep my layout" never asks again; set `Wonderland
Layout Offered` to 0, take "Try Wonderland", and confirm the next world wears it, `Previous` exists in
the preset row, and loading `Previous` puts everything back.

**0c. ✅ DONE as 0.9.6 (2026-08-15)** — committed, tagged, dual-packaged, pushed, GitHub-released; see
item 0 and the state table. Every bump is a version wall; the server is still on 0.8.2 and stopped.

- **The one failure to watch for: getting STUCK unable to move, attack or turn, with nothing on screen.**
  That is `SetBlocksGameInput` held by something that never released it. Every known release path is
  covered and there is a five-second deadline on the only unbounded latch, but this is a new standing
  claim on the gate that controls whether the game reads your input at all. **If it happens, say so
  immediately and note what was on screen just before** — opening the chat, hovering the strip, a trade
  window, a drag that ended off-screen.
- **Open chat, click ☺ Emoji, then click a dozen emoji.** The character must not swing once — not on the
  click that opens the grid, and not on any click in it. That opening click is the exact frame the bug
  lived in. Then **click somewhere in the world**: the grid must close, and that click must not attack
  either.
- **Open the trade window and click around it.** Same test, and it is the window where a stray swing
  matters most.
- **Hover the chat strip and press Tab.** The inventory must still open. Then **M** for the map. If either
  does nothing, `HandlePanelKeys` is not relaying for the new claimants.
- **Close chat and fight something with the pointer left where the strip was.** The cursor must stay
  locked and the character must respond normally — that is the `Cursor.visible` gate and the
  `ChromeOnScreen` fix.
- **Open and close a chest, watching the gold frame.** It must follow immediately both ways, with no
  quarter-second where it wraps the wrong boxes.
- **On a FRESH profile** (or set `Default Arrangement Applied` to 0): the clock and compass must sit on the
  screen's centre line, one under the other, and the weight meter against the right edge. Then **change UI
  Text Scale** and confirm they stay in line rather than drifting apart. Then press **Default** on the
  preset row and confirm it puts it back.
- **On YOUR existing profile**, confirm the widgets did NOT move on first launch — that is the Convert path,
  and it moving anything is a bug.
- **Rotate the status effect row** (F10, find `StatusEffects`, Turn 90°). Icons and timers stay upright.
  Then **gain or lose a buff** with it still rotated — the new icons must be upright too. That second half
  is the bug that was there before today.
- **Say something with a GIF in it.** It should be about twice the height of a line of chat. Try `Emote
  Size` at 1 and at 4 and confirm it applies live.


**1. OWED — detect HUDCompass (Neobotics) in code.** 0.9.1 marked it a hard incompatibility in the README
and the CHANGELOG and **does nothing about it at runtime**; 0.9.2 spent its session on the reported bugs
instead and did not get to it either. That is now owed twice. A player running both gets two heading strips with the
same pins on them, across the same band of screen, and **nothing on screen says which mod either belongs
to** — that is a bug report about VikingOS drawing twice, and it will be a confusing one.

What it should do, in `Compat/`, on the `KgChatOverride` pattern:
- Find it, log **one** FEATURE-HEALTH line naming both mods and saying to pick one, and — the part worth
  arguing about — **consider standing our own compass down rather than theirs**. Suppressing another mod's
  feature is what `KgChatOverride` does, but that is licensed by *"KG Chat dies, KG Marketplace lives"*,
  which was a decision about a mod whose rest we need. There is no equivalent here: HUDCompass is a
  compass and nothing else, so switching it off is switching the whole mod off, and a mod the player
  deliberately installed should not be silently disabled by ours. **Standing our own down is the polite
  default and leaves the player's own choice standing.**
- **Do not resolve it in `Awake`.** Plugin load order is not ours to assume — `Chainloader.PluginInfos` is
  the honest source and it is not fully populated until every plugin has loaded. `KgChatOverride` already
  had to solve exactly this and its comment (line 54) says why `AccessTools.TypeByName` can search a set
  of assemblies that does not yet include the one you want. Copy the timing, not just the shape.
- **The GUID is NOT KNOWN and must not be guessed.** Read it out of HUDCompass's own `manifest.json` or
  its `BepInPlugin` attribute before writing the string. A wrong GUID is a check that silently never fires,
  which is worse than no check because it looks like it is working.

**2. Four 0.8.1/0.8.2 leftovers, none of them individually confirmed.** ⚠️ **This item used to read
"nothing in either has been seen working", and that is no longer true** — 0.9.2 passed, and its build
contains all of 0.8.x, so these are almost certainly fine. They were never checked *by name*, though, and
each is ten seconds while item 0 already has you in the right screens:
- Turn the **Gold Theme off** and confirm the crafting/character panel goes fully vanilla. That is the
  0.8.2 gilt fix, and the crafting panel is the one AzuEPI copies — the exact case that broke.
- Press **F10 while typing in chat**. It should open, and the chat box should stay on screen for as long
  as edit mode is up rather than vanishing after ~10s.
- Check the **chat button row** at a narrow chat width — all five buttons present, none clipped.
- Glance at the **eight repaired labels** (`☺ Emoji`, `↩ Reply`, `⇄ Trade`, the `…` truncation, the trade
  window's `TRADE —` title, `✔ Confirmed`, the `×` close button, the HUD clock's `·`). If any shows as
  `â˜º`-style mojibake, the encoding repair did not take.

**3. Run `vikingos_whispertest`.** Built, deployed, never executed. Solo, one line, no second client
needed.

**4. ✅ THE SHIPPING DEFAULT IS DONE — but the half that was actually asked for is YOURS to do.** 0.9.4
built the mechanism and a built-in arrangement for VikingOS's own furniture (see the 0.9.4 section). **The
original standing ask was "arrange the UI, save it as a preset, and that file becomes the first-run
default", and that now works exactly as worded: save a preset named `Default` and it beats the built-in
one.** So the remaining job is not code — it is sitting down in game, arranging the whole screen including
Valheim's own panels, and saving it under that name. **Do NOT bake vanilla element offsets into code
instead**; that decision was made deliberately (a first run must not rearrange somebody's HUD because they
installed a mod) and a preset is the right vehicle for an opinion that large.

**5. MP whisper and trade** need the second tester. Start the server for a join code; they need the **full
mod set**, not just the VikingOS zip, now that the server mirrors 76 mods.

**6. Sweep the other project folders for the CP1252 damage** — see the warning above. Not urgent for
VikingOS, which is clean. ⚠️ **`libs-Tools/IMPLEMENTATIONS/SharedInfrastructure.md` was confirmed clean
UTF-8 on 2026-08-12**, so the "two files in libs-Tools are confirmed damaged" warning below is now stale
for that one — somebody repaired it. `VALHEIM-DEDICATED-SERVER-FACTS.md` was not re-checked.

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

### ✅ THE HARNESS FOUND A BUG ON ITS FIRST RUN (2026-08-06) — `TradeItem.Write` left the cursor at the end

`roundtrip` failed **21 out of 21 items, all identically** — *"the payload could not be read back off the
wire"* — and the `swap` that followed refused to start, with nothing moved. That is the harness working
exactly as intended: a total, uniform failure is a broken mechanism, not an edge case.

**A ZPackage has ONE cursor for reading and writing.** `TradeItem.Write` filled the buffer and returned it
with the cursor parked at the end, so `Read` started there and got nothing. One line, `pkg.SetPos(0)`
before the return.

**It could never have shown up over the wire, and that is the interesting part.**
`ZPackage.Write(ZPackage)` copies via `GetArray()` (70500) — the whole buffer, whatever the position — and
the receiver rebuilds it with `ReadPackage()` (70750), whose constructor parks the cursor at 0. Vanilla
normalises it again itself one line after `ZRpc.Serialize` (70943). **So real trading was never broken by
this**, and no amount of two-client testing would have found it. Only reading a payload back WITHOUT
sending it does — a test, a log dump, a retry that keeps the package instead of the items. The codebase
already knew the trap in two other places (`ChatRelay` brackets its read with `GetPos`/`SetPos`,
`RPC_Deposit`'s refusal echo calls `SetPos(0)`); the writer was the one place it was missing.

Re-run after the fix: **32 checks, zero failures** — see Test state.

### 0.8.2 — the gilt that would not switch off, and two chat fixes (2026-08-06). UNTESTED.

**⚠️ "SEVERAL ITEMS RETAIN THE GOLD GILTED TRIM EVEN WHEN SWITCHED OFF" — two causes, both fixed.**

This is the 0.6.7 lesson arriving from the other direction. *A sprite is not an identity* was learned when
another mod's COPY of a themed panel had to be recognised as one of ours. The same fact breaks the way
back: `Restore()` replayed the swap ledger, and a copy made after our swap is an `Image` no ledger has ever
heard of. It kept its gold.

1. **`Restore` now SWEEPS.** After replaying the ledger it walks the panel roots for anything still drawing
   a VikingOS sprite — recognised by what is drawn, which is the only test a copy cannot slip through — and
   puts strays back. It reports the count, and says so loudly if it finds one it cannot restore.
2. **The vanilla dressing is remembered for the SESSION, not for one `Apply`.** `_swapped` is cleared by
   `Restore`, and it used to be the only place a vanilla sprite was ever kept — so the instant it cleared,
   the knowledge of what "off" looks like went with it. `_vanillaPanel`/`_vanillaBadge` now outlive it.
3. **`Apply`'s second pass no longer records OUR OWN sprite as the original.** When a root had a copy but
   no woodpanel to derive an original from, the old fallback stored the copy's current sprite — which was
   already ours — so `Restore` faithfully "restored" it to `VikingOS_Panel` and the ledger insisted it had
   been put back. If no honest original is known the copy is now left alone: an unthemed panel is a
   cosmetic miss, a permanently gold one is a bug.
4. **`Image.type` is saved and restored.** `Swap` forces `Sliced`; nothing ever put the original draw mode
   back, so a panel authored `Simple` came back wearing vanilla's texture under nine-slice rules.
5. **`OnToggled` no longer drops the restore when there is no `InventoryGui`.** It returned early on a null
   one and took `Restore()` with it, so switching the theme off away from the panels left every swap
   standing.

**F10 works while typing in chat**, *"need to be able to hit f10 while in chat to keep chat open for
adjustments"*. The typing gate exists so a hotkey does not insert its letter AND toggle the editor — which
is a real problem for a letter and **no problem at all for a key that types nothing**. `TypingSomewhere`
now skips the whole gate for F1-F15 and keeps it for everything else, so a rebound letter still stands
down. And **edit mode counts as "in use"**, which holds `Chat.m_hideTimer` at zero: vanilla hides the chat
box ten seconds after the last message, so the moment you stopped typing to go and drag it, the thing you
were dragging vanished.

**Chat buttons are no longer cut off.** Two changes: the share width has no floor any more (clamping it UP
does not create room, it just draws the last buttons past the edge), and **the bar is allowed to be wider
than the chat box** — it claims what its contents need, clamped to the screen, and the shared frame wraps
whichever is wider. `MinHorizontalStripWidth` is derived from the same arithmetic `DrawHorizontalStrip`
divides by, so the two cannot drift apart and start clipping again.

### 0.8.1 — why the version moved

0.8.0 was committed to master. Everything since — the `SetPos` fix, the equipped-item unequip, the F10
fix, a changed font default, three new settings, twelve new discovery roots, the horizontal chat bar, and
two self-test harnesses — is materially different code. **Handing anyone a zip labelled 0.8.0 whose
contents are not the committed 0.8.0 is how "works on my machine" starts**, so the version moved.

Bumped in the three places that must agree or the mod lies about itself: `Plugin.PluginVersion`, the
csproj `<Version>`, and `HexiumDist/manifest.json`. Remember `MinimumRequiredVersion = PluginVersion`, so
this bump is a wall — client, server and package were all rebuilt and re-wired together, and the join code
changed with them.

### `vikingos_whispertest` — BUILT (2026-08-06), NOT YET RUN

Whisper had no test path for the same reason trading had none, and the tester hit it exactly as predicted:
*"cant test whisper can barely see it"*, then *"it said it was empty"*.

**The empty player list was CORRECT.** `OnlinePlayers()` reads the peer list and drops you, so alone it
has nothing to show. Not a bug - a true answer to a question that cannot be asked usefully by one person.

Solved the same way trading was: a routed RPC addressed to your OWN uid is handed straight to the handler
in process (70934), so **whispering yourself runs the whole path for real** — `Send` → `InvokeRoutedRPC` →
`RPC_Whisper` → `Sanitise` → reply target captured → `Show`. Everything but the network hop.

It asserts the whisper reached the RECEIVING handler, arrived attributed to the right uid, that the
markup in `hello </color><size=200>BIG</size> world` was **stripped while the words survived** (that is
the entire attack surface — a name or message with angle brackets is what reformats someone's chat
window), that `/r` went live pointing at the right person, and that **nothing was written to the
transcript**, checked on disk by file size because privacy is a claim about a file other people read.

**Whispering yourself is still not a feature** and is not being made one — `OnlinePlayers` still excludes
you, so neither the picker nor `/w` will ever offer it. The command addresses the uid directly and is the
only thing that does. It cannot prove a whisper reaches the RIGHT player and only that player; that needs
someone else.

The PASS/FAIL reporter moved out of `TradeTest` into a shared `TestReport` — a tester should not have to
learn two output formats for the two features that reach other players.

### The minimal server rig (2026-08-06)

`wire-vikingos-minimal.ps1` / `start-vikingos-minimal.ps1` — VikingOS and Server devcommands only, world
`VikingMP` in `saves-vikingos-min`. Built for a two-person test where the other player should have to
install one mod rather than twenty. **Currently NOT the wired rig** — the tester asked to match the app's
active mods instead, so the full mirror is what is wired.

**⚠️ It uses its own world, and that is not optional.** `VikingDedi` was generated by a server running
Jotunn, KG Marketplace, Avalor and Njord. Valheim DROPS ZDOs whose prefabs it cannot resolve, so loading
that world on a two-mod server would silently delete every modded object in it and save it back that way.

**The client-side catch, if the minimal rig is ever used:** a client carrying Jotunn content mods the
server lacks may be refused outright (`NetworkCompatibility` / `EveryoneMustHaveMod`), and items from
absent mods cannot resolve. Both clients want the same short list or neither does.

### 0.8.1 — customization opened up (2026-08-06), UNTESTED in game

Instruction: *"the object is full customization so any more options to open up, open them"*.

**Element Depth** (`11 - Layout`, default 2, range 1-5). `LayoutDiscovery.MaxDepth` was a `const 2` whose
comment said depth 3 produces things "not independently movable in any meaningful sense" — which is this
file deciding on the player's behalf what is worth moving, the one judgement a layout mod does not get to
make. Now a config entry; changing it calls `LayoutEngine.RediscoverSoon()`. **Positions survive a change
in either direction** — they live in `LayoutStore` keyed by path, so an element that vanishes when you
lower it returns untouched when you raise it.

**Twelve new discovery roots.** Discovery walked three hand-picked subtrees out of the ~65 canvases this
game puts on screen, so "move any UI element" quietly meant "any element of the three we thought of".
Added: **Dialogue** (`Chat.instance.transform` — a DIFFERENT object from `m_chatWindow`; it carries
`DialogBox`, `NpcDialog` and `NpcDialogLarge`), **Messages** (TopLeftMessage, ClosedCaptions, Tutorial,
JoinCodeOverlay), **Trader**, **Skills**, **Texts**, **Barber**, **Menus**. A root that does not exist in
a given session resolves to null and is skipped, so a screen only listed while it is open costs nothing.

> **⚠️ THE FIRST THREE ROOTS ARE FROZEN.** An element's id is its PATH from its root, and `layout.json`
> and every preset are keyed by that id. Re-rooting HUD, Inventory or Chat — even onto a parent that
> contains them — rewrites every id under it and silently orphans every position the player has ever set.
> New screens are ADDED as their own roots, never folded in under a common ancestor.

**UIHeadingSizeDelta** (`2 - UI Theme`, default 0). Every size in the theme moved as one block, so
shrinking the body text left window titles looking a third of the panel and there was no way to say so.
A second delta on the three gold heading styles only (`Title`, `SubTitle`, `Header`) via a new
`HeadingPt()`. The title BAND sizes itself off whichever delta asks for more room, so nothing clips.
Added to `GiltFrameTheme` as an optional 4th parameter defaulting to 0 — no other project currently
compiles that file, and a consumer that never passes it is byte-identical to before.

**UIFontSizeDelta default 6 → 3**, by instruction.

**The chat button bar is horizontal and on top** (`Chat Button Bar`, `3 - Chat`: Top / Bottom / Side).
*"i dont like how the buttons are laid out"* — and the buttons turned out to be unreachable by the thing
that was supposed to reach them.

> **The chat GameObjects were never the problem.** `root` (depth 0), `bkg` / `Text` / `ChatInput`
> (depth 1), `Text Area` (depth 2) — all already listed at the default depth. **But the buttons are not
> GameObjects at all.** They are IMGUI, drawn in a hardcoded order in `ChatOverhaulWindow`, and
> `LayoutDiscovery` walks RectTransforms and skips anything named `VikingOS*`. **No Element Depth value
> will ever expose them.** IMGUI chrome needs its own arrangement feature, every time.

One row, equal shares rather than measured widths — the labels change as you use them ("Shout: ON", the
reply target, "Trading: *partner*") and a row that resizes to its text is a row whose buttons move under
the cursor. Flips to the bottom when the chat box is too near the top to fit, the same fits-or-flips rule
Side uses for left/right. Drops the title and the move hint: there is no vertical room and not spending
any is the point.

**A three-dot grip at the left end**, because the Side column's title row doubles as a fat drag handle and
a bar of edge-to-edge buttons has none — leaving only a few pixels of band ring to grab the window by.
Same gesture the share box got in 0.7.1.

**The chat box stretches into the reclaimed width**, once per transition, through the ordinary
`LayoutEngine.Resize` channel so it lands in layout.json as a normal change the player can adjust or reset.
Guarded by `_widthSyncedFor` so re-entering a world cannot stack widens on top of one already saved.

**The player list is bigger** — rows 24→34px, and the width no longer inherits its anchor. It was taking
the 180-wide button column's width, so **every name past about twelve characters was clipped in the one
control whose whole job is showing names.** Floor of 320, capped at a third of the screen. The header
carries a count, because "is it even seeing anyone" is the question a short list actually raises.

**`ConfigManager.ApplyTheme()` is now the only caller of `EnsureBuilt`.** It was six copies of the same
argument list across five files, which is exactly how a fourth knob reaches four of them and is skipped in
the other two — and the window you missed then rebuilds the shared style set with the old value every
frame, which is what `GiltFrameTheme`'s consumer-conflict warning looks like from the inside.

### Two more fixes applied after that pass (2026-08-06), both UNTESTED in game

**An equipped item could be traded away without being unequipped.** `AddToOffer` accepts one and `Settle`
called `inventory.RemoveItem(source)` straight off — but `RemoveItem` only removes from a list, so
`Humanoid` went on holding the reference in `m_rightItem`/`m_leftItem`/the armour slots and the player
kept wielding and wearing something they no longer owned for the rest of the session. Not a duplication
(the inventory IS the save, so it is genuinely gone on next login), but a phantom, and every equip-driven
system was reading a stale reference. `Settle` now makes the same two calls vanilla makes in the same
order immediately before an item leaves an inventory by being dropped — `RemoveEquipAction` then
`UnequipItem(item, false)`, `Humanoid.DropItem` decompile 13559. Both are safe on an unequipped item.
**`vikingos_tradetest` cannot cover this: it deliberately skips equipped items**, so trading a worn
helmet is a manual check.

**`ItemShareRpc.WritePayload` got the same `SetPos(0)` ending as `TradeItem.Write`.** It was never broken
— its only caller hands it straight to `InvokeRoutedRPC`, and the sender seeds its own cache from
`BuildEntry` rather than by re-reading the payload — so this closes a latent trap rather than a live bug,
and it is provably inert for every current caller. **Item sharing is tested and passing, so if a share
ever misbehaves after this, look here first.**

### `vikingos_tradetest` — BUILT, DEPLOYED AND PASSING (2026-08-06)

`Trade/TradeTest.cs`. A solo self-test driving the REAL settlement path — not a reimplementation of it —
against a synthetic partner, using real items out of your own inventory. **Run it before anything else.**

```
vikingos_tradetest roundtrip     every carried item: From -> Write -> Read -> Rebuild, field by field
vikingos_tradetest swap [n]      a whole trade, both halves, escrow to inbox to ack
vikingos_tradetest dupe [n]      a swap, then the same delivery re-sent. NOTHING MAY ARRIVE TWICE.
vikingos_tradetest refund [n]    a deposit nobody counters, aged past 90s, swept and claimed
vikingos_tradetest status        what escrow and the ledger hold right now
vikingos_tradetest claim         recovery: ask the server for anything held for you
```

**Why it works solo:** single player is a listen server, so `InvokeRoutedRPC(RpcDeposit, ...)` is handled
IN PROCESS by `HandleRoutedRPC` (decompile 70934) and the whole path — `RPC_Deposit` → `TradeEscrow` →
`trades.json` → `RPC_Deliver` → `TradeInbox` → `RPC_Ack` → `RPC_Claim` — runs for real in one call stack.
Every assertion can therefore be made immediately after the command returns.

**Exactly two things the harness does on the partner's behalf,** and both are single calls into the real
code rather than substitutes for it: the partner's DEPOSIT is `TradeEscrow.Accept` (what `RPC_Deposit`
does once it has read the payload) and the partner's ACK is `TradeEscrow.Collect` (the entire body of
`RPC_Ack`). Nothing else is stood in for.

**THE ORACLE IS YOUR OWN INVENTORY.** The synthetic partner offers back a wire-round-tripped copy of what
you put up, so a passing swap ends with your pack byte-identical to how it started. Anything the wire, the
disk or the rebuild quietly loses shows up as a field-level difference in your own items, with no table of
expected values to get wrong. Both files are checked **on disk**, not in memory — surviving the process
dying is the entire reason either of them exists.

Two clearly-labelled `ForTesting` classes were added (`TradeEscrow.ForTesting`, `TradeRpc.ForTesting`)
rather than loosening a scatter of access modifiers, so "what can reach into escrow's internals" has one
grep. Only three of the hooks mutate anything, and each exists because a self-test cannot reach it
otherwise: backdate (you cannot wait 90s inside a console command), force-tick (the sweep is rate-limited
to once per 5s), and un-collect (the hand-edit the MP sheet describes in words).

**Safety, because this runs on the tester's real gear.** Guarded on `ZNet.instance.IsServer()` so it can
never run as a client against somebody else's server; refuses to start while a real trade is open or while
escrow is holding anything. If a deposit is refused and the items are demonstrably not back, it reports the
failure and then puts them back by hand. A `swap` that fails part way discards the synthetic deposit — the
one deposit in this system that may be discarded, because its items are copies and nothing anywhere is
short of them. Nothing else is ever dropped: a real deposit is somebody's property and is refunded through
the sweep.

**What it will NOT prove:** the negotiation wire, offers crossing between two clients, confirmations
clearing each other, and a real heartbeat over a real connection. Those need a second client and there
isn't one. Options if that is ever wanted: a second game instance via `steam_appid.txt` (892970) beside a
copied `valheim.exe`, launched directly to bypass Steam's single-instance lock — unverified here — or an
in-client ghost partner.

### Ship stance for 0.8.0 — DECIDED

**Test solo with the harness above, fix what it finds, then ship all three features as beta**, with
trading flagged in the README and CHANGELOG as not yet tested by two real players. The first genuine
two-player trade will happen on someone else's gear, and that is understood and accepted.

Order: ~~build the harness~~ ✅, ~~run it~~ ✅ (32 checks, one bug found and fixed), run the SP sheet
(steps 10 and 11 cover presets and whisper — **neither has ever been run**), re-wire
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

### ✅ PRESETS PASSED (2026-08-06, on 0.8.0). Tester: *"presets work great"*.

SP sheet step 10. **Whisper is still untested** — *"cant test whisper can barely see it"*, which is what the
heading-size knob below came out of, not a whisper fault.

### ⚠️ THE F10 TRAP CAME BACK IN A NARROWER FORM, AND IS FIXED (2026-08-06)

*"if something is typed in the search ui box hitting f10 does nothing until you click outside the box"* —
the 0.6.6 bug, in a new disguise, and it had been shipping since then.

`TypingSomewhere()` excluded our own menu from the `UIFocus.HasTextFocus` test on one line and then asked
`Chat.instance.HasFocus()` on the next. **That is not vanilla's answer any more**: `SharedUI.UIFocus`
postfixes `Chat.HasFocus()` to return true whenever ANY registered window holds text focus, which is the
whole point of that patch — and the layout menu is one of those windows. So the exclusion was undone by
the line after it. Clicking away worked because the MouseDown handler drops the focus.

Now an early `if (LayoutMenu.HasTextFocus) return false;` before any of the other tests. **The lesson
worth keeping: once you patch a vanilla predicate, you can no longer use it to ask vanilla's question.**

### ✅ THE TRADE SELF-TEST PASSED (2026-08-06, on 0.8.0). 32 checks, zero failures.

Run after the `SetPos` fix below. **This is the first time any line of the trade code has been executed.**

| | |
|---|---|
| `roundtrip` | 21 of 21 items, 0 skipped, no field mismatch; the 21-item framing pass came back intact |
| `swap 2` | Hammer + Torch. 10 checks. Inventory byte-identical afterwards |
| `dupe 2` | Ashen Cape + Blighted Iron Scale Mail. 13 checks, **NOTHING ARRIVED A SECOND TIME** |
| `refund 2` | Blighted Iron Helmet + Hammer. 7 checks. Sweep re-addressed, claim returned, inventory identical |
| `status` | escrow holding nothing, 3 deliveries remembered |

**The ledger is the headline.** The dupe pass reopened a delivery already applied, re-claimed it through
the real `RPC_Claim` path, and the inventory did not move — then `trade-inbox.json` still held **3** ids,
not 4, so the redelivery was recognised rather than recorded twice. That is the single defence standing
between at-least-once delivery and an item duplication bug, and it works.

Modded gear was deliberately in the sample (Ashen Cape, two Blighted pieces) because those are the items
most likely to be carrying another mod's `m_customData`, and the round trip preserved every field.

**Two log-reading notes, so neither is mistaken for a defect later:**

- The refund logs `escrow released` **before** `sent 2 item(s)`. That is the listen server being
  synchronous: `Send` invokes the RPC, which delivers, acks and closes escrow entirely inside that call,
  and only then reaches its own log line. **Over a real network the order reverses.**
- Delivery sequence numbers climb 1, 3, 5 — each swap makes two deposits, so the counter is consumed in
  pairs. Not a gap.

**Still not proven by any of this, and it needs a second client:** the negotiation wire, offers crossing
between two machines, confirmations clearing each other, and a real heartbeat over a real connection.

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

- **`TradeEscrow.Count` does not force the load.** It reads `_deposits.Count` without calling
  `EnsureLoaded()`, so on a session where nothing has touched escrow yet it answers 0 no matter what
  `trades.json` holds — which is exactly what `vikingos_debug`'s "escrow held here" line prints. Harmless on
  a server (`Tick` loads within 5s of boot) and cosmetic on a client. `TradeTest.Ready` works around it by
  counting `ForTesting.All()` instead. One-word fix if it is ever worth making the debug line honest.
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

**Freeing the CURSOR is not taking the INPUT, and `e.Use()` cannot close the gap.** IMGUI events and
ZInput are two independent readings of the same physical button, so consuming an IMGUI event stops our
own other handlers seeing it and tells the game nothing at all. Any window that wants a held mouse button
or the arrow keys has to claim `UIFocus.SetBlocksGameInput` as well as the cursor, or the game reads the
same gesture as an attack and a walk. (0.9.2, and it had shipped that way since the layout editor
existed.)

**Anything a config entry paints has to be REACHED by that entry's own change, not merely rebuilt for
new work.** A cache keyed on what the value USED to produce silently stops matching the moment we have
written our own output over the input — `Apply` looked for `woodpanel*` and, having renamed every one of
them to `VikingOS_Panel`, could never find one again. The cheapest safe answer is to repaint the shared
texture in place and never replace the object every consumer already points at: it reaches the ones this
pass will not walk, and it cannot leave a destroyed reference behind mid-pass. (0.9.2, and it is the
0.6.7 "a sprite is not an identity" lesson arriving from a third direction.)

**A watchdog has to start its clock when the thing it is watching OPENS, not when it first draws.** Those
are two different moments and only one of them is under the watchdog's control — Unity runs Update before
OnGUI, so a window opened from an IMGUI click is always at least one Update old before it has ever
painted. Miss it and the guard fires on the very first frame, every time, and the feature simply never
happens. (`EmojiPicker`, 0.9.2; shipped broken in 0.9.0 and 0.9.1.)

**A watchdog has to count FRAMES, not only seconds - and three trips must mean "in a row".** One long frame (an autosave, a garbage-collection pause, the desktop holding the window by its title bar) advances `Time.unscaledTime` by seconds inside a single Update, so a clock-only guard fires on a window that is merely waiting for its next frame; only a run of Updates with nothing drawn means nothing is drawing. The first `QuestWindows.Watchdog` (2026-10-11) compared seconds only and never reset its trip count, so three stalls in one session would have closed the windows each time and then handed the quest UI back to VALtima for good. Now it asks for 20 frames AND 1.5 s, and a drawn frame (`Drawn()`) resets the count. Found by re-reading before anyone had seen the windows; the pickers' watchdogs already count frames. (`QuestWindows`, 0.10.0-beta.2.)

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

**A ZPackage has one cursor, and a writer must hand it back ready to read.** `Write` leaves it at the end
of what it wrote, so `Read(Write(x))` reads nothing — while the SAME payload works perfectly over the wire,
because `ZPackage.Write(ZPackage)` copies the whole buffer via `GetArray()` and the receiver rebuilds it at
position 0. A payload that only ever gets sent will therefore hide this forever. End every writer with
`SetPos(0)`. (`TradeItem.Write`, 0.8.0, found by `vikingos_tradetest` on its first run.)

**A preset is a complete screen, not a patch.** Loading one resets every element it does not name.
Anything else and switching between two presets gives you the union of both, and neither is reproducible.

**A sprite is not an identity, and that cuts BOTH ways.** Another mod can COPY a themed Image, and the copy
is missing from every ledger we keep while looking exactly like ours — that is the whole of the 0.6.7
crafting bug. Anything that recognises our own work must recognise it by what is *drawn*, not only by what
we remember doing. **Undoing our work needs the same test**: a ledger can only put back what it remembers
changing, so any "switch it off" path has to SWEEP for what is actually drawn or it leaves copies behind
wearing our look. (0.8.2, and it took the same bug twice to learn the second half.)

**Never let a "restore" record its own output as the original.** If the only thing available to restore to
is the value we just wrote, the honest answer is to decline the adoption, not to store it — a ledger that
says it put something back while putting our own sprite back is worse than one that admits it cannot.
(0.8.2.)

**A keystroke gate is about the KEY, not the situation.** "Stand down while the player is typing" exists so
one keypress cannot both type a letter and fire a shortcut. A function key types nothing, so it has nothing
to stand down for — and refusing it anyway costs the player the case they most want, because the UI you
most need to arrange is the one that is only on screen while you are typing in it. (0.8.2.)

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

**PowerShell 5.1 reads and writes CP1252 unless told otherwise — never let it touch a source file.**
It reads a `.ps1` with no BOM as ANSI, so a script containing `☺` is corrupted *before it runs*; and
`Set-Content`/`Out-File`/`>` will happily rewrite a UTF-8 file as CP1252-with-BOM. One rewriting pass
turned `☺ Emoji`, `↩ Reply`, `⇄ Trade`, `✔ Confirmed`, `×` and the HUD clock's `·` into mojibake in
`ChatOverhaulWindow.cs`, `TradeWindow.cs`, `HudWidgets.cs` and 38 lines of `CHANGELOG.md` — it compiled
clean and would have shipped. Keep scripts pure ASCII (spell awkward characters as `[char]0x263A`), read
and write project files only through `[System.IO.File]::ReadAllBytes`/`WriteAllBytes` with an explicit
`UTF8Encoding($false)`, and prefer the editing tools over any shell rewrite. **Detect it structurally,
not by eye**: mojibake is text that survives a CP1252 encode followed by a UTF-8 decode, where genuine
UTF-8 throws — and *both* codecs must use exception fallbacks, because a lenient CP1252 encoder maps `✦`
to `?` and reports every clean file as corrupt. Verify the fix reached the DLL, not just the source: .NET
literals sit in the `#US` heap as UTF-16, so searching the built assembly for the correct codepoint and
the absence of the corrupt one is a real end-to-end check. (2026-08-06, caught only because the mojibake
happened to land in a diff being read before a commit.)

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
12. **⚠️ THE TRADE SELF-TEST (0.8.0) — DO THIS ONE FIRST, before anything else on this sheet.** In a
    single-player world, carrying a few pieces of *gear* (not stacks — see the note the command prints, and
    nothing equipped), run in order and stop at the first FAIL:

    ```
    vikingos_debug on
    vikingos_tradetest roundtrip
    vikingos_tradetest swap 2
    vikingos_tradetest dupe 2
    vikingos_tradetest refund 2
    vikingos_tradetest status
    ```

    Every line is printed to the console **and** to `LogOutput.log`, so the log is what to keep. Each run
    ends `---- N check(s) passed, none failed.` **A single FAIL on `dupe` means the receiver's ledger is not
    working and trading does not ship** — that is the whole reason the command exists. `status` at the end
    must show escrow holding nothing.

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
  for the day there is one; until then `vikingos_tradetest` covers steps 4, 7, 8 and 9 solo (`swap`, `dupe`
  and `refund` respectively) and nothing covers 1, 2, 3, 5 or 6.** Work through these in order and stop at
  the first failure:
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
