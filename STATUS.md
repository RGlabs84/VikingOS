<!-- CHECKPOINT -->
- **Updated:** 2026-12-14 (W3; lead session "Dude in charge").
- **Where:** 0.13.0 is PUBLISHED on Thunderstore, Hexium and GitHub (tag v0.13.0 = master 8872181645c60f106cf7b974c7a6be2f79dbe8f7; zip sha256 a2b5a1ee8cff2f7b5f3baf89b3a914af88e22c89819bd8116757f71ed4d211f7). HANDOFF's newest entry has every step.
- **Current task:** none open for 0.13.0 but one check: Hexium's catalogue listing 0.13.0 (it lagged right after the submit; its CDN serves the zip).
- **Next step:** read `https://valheim.hexium.gg/api/v1/package/` for Wubarrk/VikingOS 0.13.0. Then the next version: its to-do list is below.
- **Blocked on:** nothing.
- **Clean-up DONE 2026-12-14 (the owner: "Clean up"):** the main checkout `BarrkUI` is on master (0ebae5c, one docs commit ahead of origin, not pushed), every text file CRLF; the worktrees BarrkUI-wt, BarrkUI-hooks, BarrkUI-v0120 and BarrkUI-before are removed. Kept first: the 0.13.0 zip in `HexiumDist/` beside 0.11.4's and 0.12.0's, the chains' evidence in `evidence/` (chain-20261213-220756, chain-20261214-053629: 47 files, identical), the old uncommitted rig diff as `evidence/main-checkout-uncommitted-2026-12-14.patch`.
- **Open questions for the owner:** none in chat.
<!-- /CHECKPOINT -->

## The owner's decisions recorded here (2026-12-13)

- **VALtima page q05 amended:** "Keep the five (Recommended)". The pinned-quests widget's five settings ("Quest Tracker", "Quest Tracker X", "Quest Tracker Y", "Quest Tracker Size", "Quest Tracker Opacity") keep their 0.12 keys; the quest WINDOW settings (VALtima Quest Windows, Quest Journal Key, Quest Dialog X/Y, Quest Journal X/Y) are removed.
- **q06 "keep":** the 67 `vos_quest_*` words stay in all ten languages though no code shows them; `tools\check_translations.py` names them in KEPT_UNUSED_PREFIXES ("owner's verdict q06, 2026-12-13") and counts them in its summary. The two layout-offer words stay with the example layout.
- **Main-menu API q08:** "hold feature until 0.14 where we have our own fastlink style built in": NO join button in 0.13.0; planned for 0.14.0 with a built-in server list. `menu.json` leaves room for it.
- **Rune row:** "Grow the row to six". VikingOS's four, the quest rune (when the quest mod's QuestingQuestAPI is present), and one generic registration (VikingRunes.Capacity 1 with the quest mod, 2 without). The six-stone row goes on a review page before the Hall's README pictures are retaken.
- **Generic hooks:** "Ship both anyway": VikingRunes and VikingWidgets ship in 0.13.0 with a test-only caller in the rig.
- **The UO Art Skin, whole:** "Remove it in 0.13.0" (On mode, minimap radar art, the Hall's leather look, Strip). Saved configs naming Leather or Strip still load: read as Norse and UO Body.


## To do in the next version (the owner's answers; NOT in the CHANGELOG or README)

- **2026-12-14, the owner ("put on to-do list for next version only", on the lead's pop-up):** a 30.64 ms VikingOS frame after world
  entry, 30.21 ms of it the chat window (ChatOverhaulWindow.Draw), most likely its first draw (Run A, run 20261214-060729, DLL 4ee7e570,
  phase I's "the profiler's worst VikingOS frame since world entry"). Outside every 0.13.0 claim: not in the bag cycles. Find what that
  first draw does (fonts, the emoji atlas, the strip's styles) and spread it out or prepare it ahead, as the gear panel's prewarm does.
- **2026-12-14, the owner ("Accept, reword", D3.4):** find which part makes VikingOS's about 3 ms over the game's own worst frame after
  closing the inventory (step 8 run 20261214-054403: 21.4 ms against the baseline's 18.0): VikingOS's own work (at most 3.10 ms a frame) or
  the collections the accepted IMGUI cost brings (5 against 1). Phase I could mark the frames a collection fell in and subtract them.
- **2026-12-14, the owner ("Not assessed, to-do", D3.1):** the next version's first screen run turns VikingOS's Debug Logging on for a
  phase and checks that a VikingOS frame over 8 ms writes its "slow VikingOS frame" line with the per-section breakdown.
- **2026-12-14 (found at the publish):** date the CHANGELOG's version heading before the fold: 0.13.0 shipped `## [0.13.0] — unreleased`.
- **2026-12-14 (the owner said skip it for 0.13.0):** the no-screen upgrade test (`tools/upgrade-test.ps1`, the published zip -> the new one,
  BepInEx's cache kept) has never run for VikingOS: run it before the next release.
- **0.14.0, the owner's q08 (2026-12-13):** the menu pack's join button with a built-in server list (above, "Main-menu API q08").


# VikingOS status

## Draft NEW IN 0.13.0 (for README.src.md after the sitting)

**Shout without leaving a pin, and chat in your own colours.**

📍 **Hide Pin.** A button beside *Shout*: your shouts reach everyone's chat, but no pin marks where you stand, on any player's map,
VikingOS or not. The server decides whether it is allowed ({{key Allow Hidden Shouts}}). It hides what a shout gives away: if you share your
position on the map, that still shows you.

🎨 **Your chat colours.** Say, Shout, Whisper, Guild and Group, each in the colour you pick, on your screen only. Unset, nothing changes.
