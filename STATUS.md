<!-- CHECKPOINT -->
- **Updated:** 2026-12-13 (W3 of the coordinated plan; lead session "Standby for instructions").
- **Current task:** VikingOS 0.13.0 on `feat/hidden-shout-chat-colours` (from `cd55be7`): 3a hidden shout, 3b chat colours, 3c hitch measurement.
- **Done:** commits 3a `f86c4b4`, 3b `4da46b0` (each built alone, 0 warnings), 3c `f85cc03`; chain script `tools\gate-run.ps1`; DESIGN.md + DESIGN-CHECK.tsv; CHANGELOG 0.13.0.
- **Next step:** `tools\gate-run.ps1` steps 1-7; report to the lead; then `-WithScreen -Baseline` (the owner cleared the screen steps through heavy.ps1, 2026-12-13).
- **After the sitting:** read phase I's hitch.tsv against hitch-baseline.tsv and fix only what the numbers name (suspects: HallOfArmsPanel teardown/rebuild,
  ScanBoxes, PanelFrame.RescanIfDue, CharacterPreview RenderTexture, Survey/VosWindows garbage, AzuEPI name search). Then README NEW IN 0.13.0
  with the Y1/O1 shots on a review page, design check, fold. The libs-Tools fact sheet for the shout pin once phase N passes.
- **Blocked on:** nothing.
- **Files in progress:** README.src.md (NEW IN not yet written: needs the sitting's pictures).
- **Open questions for the owner:** none yet (any go on a review page).
<!-- /CHECKPOINT -->

# VikingOS status

## Draft NEW IN 0.13.0 (for README.src.md after the sitting)

**Shout without leaving a pin, and chat in your own colours.**

📍 **Hide Pin.** A button beside *Shout*: your shouts reach everyone's chat, but no pin marks where you stand, on any player's map,
VikingOS or not. The server decides whether it is allowed ({{key Allow Hidden Shouts}}). It hides what a shout gives away: if you share your
position on the map, that still shows you.

🎨 **Your chat colours.** Say, Shout, Whisper, Guild and Group, each in the colour you pick, on your screen only. Unset, nothing changes.
