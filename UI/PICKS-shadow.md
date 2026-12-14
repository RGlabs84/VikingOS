# Picks: the HUD's text shadow (VikingOS 0.13.0)

2026-12-13. Review page: "VikingOS 0.13.0: text shadows on the HUD, three takes" (https://claude.ai/artifact/4o8dnA1nWcNGNCcURZEAos),
run 20261213-172950 (DLL 61cb53a2). Verdicts read back from its `picks` collection: **6 picked of 9**, 0 rejected, 0 to change,
3 open (bright-C, night-A, grass-A); no notes.

| Background | A (today's shadow) | B (cached shadow) | C (no shadow) |
|:--|:--|:--|:--|
| bright | pick | pick | open |
| night | open | pick | pick |
| grass | open | pick | pick |

B was picked on all three backgrounds, A once and C twice, which could be read two ways, so the owner was asked. His answer, given to
the lead session's question and relayed to this one: **"Ship B only (Recommended)"**: the cached shadow everywhere, today's shadow (A)
goes, no new setting. Done in UI/HudWidgets.cs (the A and C branches and the test-only ShadowMode removed); phase SH checks what ships.
