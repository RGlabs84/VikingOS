<!-- CHECKPOINT -->
- **Updated:** 2026-12-14 06:4x (W3; lead session "Dude in charge").
- **Where:** code in `..\BarrkUI-hooks` (feat/hooks-wt), runs from `..\BarrkUI-wt` (feat/hidden-shout-wt, fast-forwarded from it). The release DLL is 4ee7e570fdc86d50a548bbdebde08b109d778ddfc9606c13b4ac8d25aa1ad13c (mod code at 5fc1a749c081684289c6c49a68d913af97631d2d), patcher 92aa0291c97fe86e6db5a62918e13a95ad4ce776f71f68789ae1829bc0b3a26c, both staged in BarrkUI-wt\HexiumDist.
- **Current task:** 0.13.0 is tested; the owner's screen budget is spent (step 8 20261214-054403: 522 pass of 525, skips covered; Run A 20261214-060729: 69 pass of 70, skip covered; step 6 smoke 13 of 13; step 9 and 8c/8d carried). Design check 0c0986add29a62658fd32fc6141578cf510ecb14: 61 pass, 1 broken (D3.4), 0 missing, 1 not assessed (D3.1) of 63.
- **Next step:** read the owner's verdicts on the README shots page (slug 8aa667a6-dac8-48d7-a1f6-1463c7a80e6c, collection picks) with db_list; commit the picked shots, README.src.md, shots.json and HexiumDist/README.md (now uncommitted in BarrkUI-hooks), redo what was sent back. Then D3.4 and D3.1 as the owner decides (both are with the lead).
- **Blocked on:** the owner's verdicts (shots page). D3.4 reworded and D3.1 kept NOT ASSESSED by his decisions of 2026-12-14.
- **FAST-FORWARD PROCEDURE (only on the owner's word):** as before: in `BarrkUI` drop the uncommitted rig copies, `git merge --ff-only refs/heads/feat/hidden-shout-wt`, rewrite every text file CRLF, check `git ls-files --eol`, then remove the worktrees.
- **Open questions for the owner:** none in chat; the shots page is with him.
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
- **0.14.0, the owner's q08 (2026-12-13):** the menu pack's join button with a built-in server list (above, "Main-menu API q08").


# VikingOS status

## Draft NEW IN 0.13.0 (for README.src.md after the sitting)

**Shout without leaving a pin, and chat in your own colours.**

📍 **Hide Pin.** A button beside *Shout*: your shouts reach everyone's chat, but no pin marks where you stand, on any player's map,
VikingOS or not. The server decides whether it is allowed ({{key Allow Hidden Shouts}}). It hides what a shout gives away: if you share your
position on the map, that still shows you.

🎨 **Your chat colours.** Say, Shout, Whisper, Guild and Group, each in the colour you pick, on your screen only. Unset, nothing changes.
