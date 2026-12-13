<!-- CHECKPOINT -->
- **Updated:** 2026-12-13 (W3; lead session "Dude in charge").
- **Where:** two checkouts. `BarrkUI` (feat/hidden-shout-chat-colours) holds 3a/3b/3c and the rig; `..\BarrkUI-wt` (feat/hidden-shout-wt, a git worktree) holds the fixes (583df16a31c825266a8151703b54069c66ed5e64), hitch fix 2 (a0b9957b1f96ca941f8fe6d5faa63779d77894df), fix 3 (4099e54249b35e79a35c63f2985910356b855337) and the VALtima/UO-skin removal (in progress). Fast-forward BarrkUI to the worktree's branch when its runs are done, then remove the worktree.
- **Current task:** the removal commit (build and refcheck), then the example layout, the main-menu API, VikingRunes/VikingWidgets + the QuestingQuestAPI reader, the nearby-chests bag, docs (API.md, README section, AI skill doc).
- **Next step:** read the removal build log; commit; measure hitch fix 3 (phase I + baseline, same sitting, with the first-opening line).
- **Blocked on:** the gate (heavy queue), and the owner's pictures for the example layout and the six-stone rune row.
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
