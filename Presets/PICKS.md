# The demo layouts: the owner's picks

**2026-12-13.** Review page "VikingOS 0.13.0: Example: Modded Server, three takes" (published artifact, slug
`0a9aa03a-31d3-439c-acd2-522e40db39e4`), built from the client autotest's phase E, run 20261213-133751, DLL sha256
`8790d8bbf0eb1bdc53142b2899fb834065e4fa33474d40a37c537e8944d51db1`, 1920 x 1080.

His ask for the layout, word for word: "A but more the SE and hp bars, line everything up nice". His name for it: "Example: Modded Server".

**Read back from the page's `picks` collection: 2 picked, 0 to change, 0 rejected, 1 still open, of 3.**

| Take | Verdict | His note, word for word | Saved |
|:--|:--|:--|:--|
| take 1 (bars on the left above the chat, status effects under the minimap) | pick | "split view" | 12/13/2026, 2:15:56 PM |
| take 2 (one bottom-centre row) | open (no verdict) | | |
| take 3 (bars and status effects by the minimap on the right) | pick | (none) | 12/13/2026, 2:15:46 PM |

Two picks of one subject could be read more than one way, so the lead asked him in the pop-up "What should VikingOS ship?". His answer,
as the lead relayed it (the pop-up is not readable from here): **"Both, as two demos"**. The option read: take 3 ships as
"Example: Modded Server", take 1 as a second demo named "Example: Split View" (the name is the lead's, from his note "split view").

What was done:

| File | From | Shown in the F10 preset row as |
|:--|:--|:--|
| `Example - Modded Server.json` | take 3's saved preset, its name field changed | "Example: Modded Server" (token `vos_layout_demo_modded_server`, ten languages) |
| `Example - Split View.json` | take 1's saved preset, its name field changed | "Example: Split View" (token `vos_layout_demo_split_view`, ten languages) |

Both are embedded in the DLL and written into `config/VikingOS/presets/` only while the local setting **Example Layouts**
("7 - Layout", off by default) is on; nothing is applied until a player loads one (`Layout/ShippedLayout.cs`).

**NOT ASSESSED yet:** a second resolution (the page said so). Phase ED loads each shipped file and checks it; it needs a client run
(`run-autotest.ps1 -Only ED -Width 1600 -Height 900`), which waits for the test lane.
Take 2 was not picked and not rejected with a reason: it is not shipped.

**The lead decided on 2026-12-13 that the two demos move the HUD only** (reversible): the "2 - Theme", "3 - Theme Colours", "4 - Text
Sizes" and "5 - Chat" entries were taken out of both files (50 settings to 29 each). Why, in the lead's words: "he picked two
arrangements of bars, effects, minimap and chat. Nothing he saw or said was about colours or text sizes, and what the files carry
there is only the test profile's defaults." Loading one therefore leaves a player's colours, text sizes and chat settings alone.
Later the same day the lead took out every "6 - HUD Widgets" entry as well (which widgets are switched on, the compass-pin choices,
the quest tracker's opacity: 29 settings to 18 each), keeping every position and size: "he chose where things go, not which widgets
a player has switched on." Pieces a demo does not name go back to their default spots on load, as with every preset.
