<!-- CHECKPOINT -->
- **Updated:** 2026-12-13 15:3x (W3; lead session "Dude in charge").
- **Where:** the work is on `..\BarrkUI-wt` (branch feat/hidden-shout-wt, a git worktree), HEAD 6ae4793686fc554c9415325a068821d58715980e, DLL 89381952316206e2399f9f9af71d68d03aa11b06c18badf98eed21d11bc353cc (rebuilds to the same hash after commit). `BarrkUI` (feat/hidden-shout-chat-colours, 7c46a3b) is behind it and holds only uncommitted copies of rig changes the worktree also carries.
- **Current task:** hitch fixes 4+5 (allocation, first opening) and the rule-7 tooltip fix are built; one `-Only I` run and one `-Only ED -Width 1600 -Height 900` run are queued (lead's word) on 89381952.
- **Next step:** read both runs, report to the lead (bytes a frame shut/open, collections against the baseline's 1/1, first opening against 16 ms, retires, worst five; ED with the HUD-scaled margin, D5.5). Then the six-stone rune row.
- **FAST-FORWARD PROCEDURE (only on the owner's word; the lead puts it to him at the publish decision):** (1) in `BarrkUI`, drop the uncommitted rig copies (the worktree carries the same changes): `git restore .` and remove `tools/stop-game.ps1`; (2) `git merge --ff-only refs/heads/feat/hidden-shout-wt`; (3) the main checkout's files are LF from an older checkout and `.gitattributes` now pins CRLF: `git rm -r --cached -q . ; git reset --hard` to write every text file CRLF, then `git ls-files --eol` must show no `w/lf` or `w/mixed` outside `-text` (chain step 1a checks it). Then remove the worktrees `BarrkUI-wt` and `BarrkUI-v0120` (the latter after the upgrade test).
- **Blocked on:** the test lane (one mod at a time; Fatty first). The upgrade test (published 0.12.0 -> 0.13.0) and its control wait for VikingOS's turn.
- **Open questions for the owner:** none waiting in chat; decisions go to review pages.
<!-- /CHECKPOINT -->

## The owner's decisions recorded here (2026-12-13)

- **VALtima page q05 amended:** "Keep the five (Recommended)". The pinned-quests widget's five settings ("Quest Tracker", "Quest Tracker X", "Quest Tracker Y", "Quest Tracker Size", "Quest Tracker Opacity") keep their 0.12 keys; the quest WINDOW settings (VALtima Quest Windows, Quest Journal Key, Quest Dialog X/Y, Quest Journal X/Y) are removed.
- **q06 "keep":** the 67 `vos_quest_*` words stay in all ten languages though no code shows them; `tools\check_translations.py` names them in KEPT_UNUSED_PREFIXES ("owner's verdict q06, 2026-12-13") and counts them in its summary. The two layout-offer words stay with the example layout.
- **Main-menu API q08:** "hold feature until 0.14 where we have our own fastlink style built in": NO join button in 0.13.0; planned for 0.14.0 with a built-in server list. `menu.json` leaves room for it.
- **Rune row:** "Grow the row to six". VikingOS's four, the quest rune (when the quest mod's QuestingQuestAPI is present), and one generic registration (VikingRunes.Capacity 1 with the quest mod, 2 without). The six-stone row goes on a review page before the Hall's README pictures are retaken.
- **Generic hooks:** "Ship both anyway": VikingRunes and VikingWidgets ship in 0.13.0 with a test-only caller in the rig.
- **The UO Art Skin, whole:** "Remove it in 0.13.0" (On mode, minimap radar art, the Hall's leather look, Strip). Saved configs naming Leather or Strip still load: read as Norse and UO Body.


# VikingOS status

## Draft NEW IN 0.13.0 (for README.src.md after the sitting)

**Shout without leaving a pin, and chat in your own colours.**

📍 **Hide Pin.** A button beside *Shout*: your shouts reach everyone's chat, but no pin marks where you stand, on any player's map,
VikingOS or not. The server decides whether it is allowed ({{key Allow Hidden Shouts}}). It hides what a shout gives away: if you share your
position on the map, that still shows you.

🎨 **Your chat colours.** Say, Shout, Whisper, Guild and Group, each in the colour you pick, on your screen only. Unset, nothing changes.
