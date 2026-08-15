# CHECK ON THIS — VikingOS / BarrkUI

> ## ✅ RESOLVED in the 0.9.5 session (2026-08-14/15) — kept for the reasoning, not as a to-do list.
> §3's guard landed at `LayoutMenu`, `TradeWindow` and `LayoutEngine.ClampToScreen`; `EmojiPicker`'s own
> clamp was read and is already safe (Mathf.Max-ordered, no config write path). §4's `HideAndDontSave`
> landed on the panel/badge textures + sprites and the emote atlas set, plus bottom-latch fixes in
> `PanelTheme` and `GiltFrameTheme` (libs-Tools). §6's PostBuild papercut is fixed (MSBuild MakeDir/Copy).
> §4b remains what it always was: a KDE settings fix, no code. See HANDOFF's 0.9.5 section.

Left 2026-08-14 while fixing Fatty 1.1.10, checked against this working tree at `0.9.4`. **No VikingOS
code was changed.**

> ## Read §4b first — 🐧 LINUX-ONLY (Wayland + Proton)
> Fatty's reported symptom — buttons highlight on hover but ignore clicks, hotkeys unaffected — turned
> out to be **a KDE/Wayland compositor setting, not a mod bug at all**, and it is almost certainly the
> same fault as 0.9.4's open *"mouse trapping and clicking issues"* report. It is a settings change,
> not a code change. Everything else in this file was found while chasing it.
>
> **This cannot happen on Windows.** It is specific to running Valheim on Linux under Proton, where
> the game is an XWayland (X11) client and the compositor can hand it a surface at a different scale
> from the resolution the game renders at. Windows players are unaffected, so do not ship code — or
> write a changelog entry — implying they were.

The rest is "does VikingOS have Fatty's genuine bugs". **It is clean on both**, for one structural
reason — it re-derives its window size from state every frame, where Fatty carried a stored
user-resizable size. §1 and §2 are "don't go hunting for these". §3 and §4 are real and worth doing.

---

## 1. Adopting the wrong rect on the toggle frame — **NOT PRESENT HERE.**

A genuine Fatty bug, but **not** the cause of the reported symptom — that was §4b. This one needed a
click to actually land before it could bite, so it was hidden behind the compositor fault and would
have been the very next failure once that was fixed. Worth understanding because the shape recurs.

**What it actually was**, `Fatty/Patches/FeastLedgerGui.cs:100` before the fix:

```csharp
Rect drawRect = _open ? _rect : new Rect(_rect.x, _rect.y, ClosedWidth, ClosedHeight);
Rect result = GUI.Window(WindowId, drawRect, DrawWindow, GUIContent.none, _windowStyle);
...
if (_open)                        // <-- _open was flipped INSIDE the callback above
{
    _rect.width  = result.width;  // ...so this adopts the CLOSED pill's 110x30
    _rect.height = result.height;
}
```

The collapsed pill's button assigns `_open = true` from inside the `GUI.Window` callback. By the time
control returns, `_open` no longer describes what was drawn — but `result` still does, and on that frame
`result` is the 110×30 pill. So clicking to open also shrank the panel to the size of the button it had
just replaced. Its body rect then worked out to a **negative height**, which throws out of
`GUILayout.BeginArea` and gets swallowed by the plugin's `OnGUI` try/catch — so nothing drew, and the
pill was gone too because `_open` was now true. The hotkey escaped because it toggles from *outside* the
draw call, so the next frame drew and measured the same open rect. Fix: latch `bool wasOpen = _open`
before `GUI.Window` and gate on the latch, plus clamp the adopted size to the window's minimum.

**Why VikingOS cannot hit this:** both windows recompute size from state at the top of every `Draw()`
and write it into `_rect` *before* the window is drawn, so a mid-callback toggle is corrected on the very
next frame rather than persisted:

- `Layout/LayoutMenu.cs:205-214` — `Vector2 size = Open ? ExpandedSize() : CollapsedSize();` then
  `_rect.width = size.x; _rect.height = size.y;` then `GUI.Window(...)`.
- `Trade/TradeWindow.cs:109-119` — same shape via `Size()`.

There is no stored size to poison. **`LayoutMenu` having a collapsed state does not put it at risk.**

> **Do not use "hover works, click does nothing, hotkey works" as this section's fingerprint** — that
> is §4b's (the Linux/XWayland scale mismatch), and it was mis-attributed here for most of a session.
> THIS bug's tell is different: the click *does* register and the window then collapses or misdraws in
> the following frame. If the click never registers at all, you are in §4b.

---

## 2. The clamp measuring a stale size — **NOT PRESENT HERE.** No action needed.

Fatty's other bug, same root: `_rect` permanently held the **open** size while a smaller collapsed pill
was drawn, and its clamp measured `_rect.width` regardless. That gave a lower x bound of `72 - 622 = -550`
for a thing only 110px wide — a 440px band where the whole pill sat off the left edge and the clamp
considered it fine. Position persists, so the panel was gone for good.

Same reason as §1: `ClampToScreen`'s `-_rect.width + margin` here is always measured against the live
drawn width, because the size was written into `_rect` two lines earlier.

Second half of Fatty's clamp bug, also **not present**: Fatty seeded `_committedPos` from the *post*-clamp
rect at init, so an off-screen rescue equalled the committed value by construction and could never be
written back — the bad coordinate survived in the `.cfg` forever. Here `_committedPos` is left at its
`NaN` sentinel (`LayoutMenu.cs:163`, `TradeWindow.cs:30`) and never seeded, which is correct: `NaN`
compares equal to nothing, so the first settled frame persists whatever the clamp recovered.
**Fatty is the copy that deviated, not this one.**

---

## 3. Degenerate screen size — worth a guard. Real but narrow.

`Mathf.Clamp` is `if (v < min) v = min; else if (v > max) v = max`. Hand it `min > max` and it does
**not** settle — it alternates between the two on successive calls. Verified against the real Unity
source at `libs-Tools/decompiled_core/UnityEngine.CoreModule.decompiled.cs:57139`.

`LayoutMenu.cs:227-232` and `TradeWindow.cs:133-138` both do:

```csharp
float margin = GiltFrameTheme.S(28f);
_rect.y = Mathf.Clamp(_rect.y, 0f, Screen.height - margin);
```

If `Screen.height` ever reports below `margin` (alt-tab, minimise, a resolution change mid-frame — Unity
can report 0 for a frame), then `min = 0 > max = Screen.height - 28` and `_rect.y` flips between the two
on every OnGUI pass. `CommitPositionIfSettled` gates on **exact float equality** (`LayoutMenu.cs:238`,
`TradeWindow.cs:146`), so it can never match two alternating values — it assigns `ConfigEntry.Value` on
every pass, and with BepInEx `SaveOnConfigSet` that is a full `.cfg` serialise to disk several times per
frame. Strictly worse than the once-per-frame write this pattern exists to eliminate.

The x axis is fine in practice (`-width + 28 > Screen.width - 28` needs a window under ~56px wide).

Guard, matching what Fatty now does in `Patches/FeastLedgerGui.cs`:

```csharp
if (Screen.width < 1 || Screen.height < 1) return;   // minimised: nothing real to clamp to
...
_rect.y = Mathf.Clamp(_rect.y, 0f, Mathf.Max(0f, Screen.height - margin));
```

Ordering the bounds with `Mathf.Max` makes repeated application idempotent at every screen size.

**Not checked:** `Layout/LayoutEngine.cs:477 ClampToScreen(LayoutTarget)` is a different function with
its own maths and was not reviewed. It clamps the *user's* laid-out elements, so it is arguably the
higher-stakes one.

---

## 4. Runtime textures missing `HideAndDontSave` — check these three.

Unity collects runtime-created textures on scene load unless they are flagged. If the field holding one
is a static that only builds once, it is never rebuilt, and everything drawn from it silently stops
rendering for the rest of the session after the first world reload. Fatty genuinely had this — its
collapsed pill's background died this way, and that pill was the only way back into the panel.

This project already knows the rule; three sites don't follow it:

| Site | Texture | Flagged? |
|---|---|---|
| `Chat/ItemIconSprites.cs:168` | `VikingOS_ItemIcons` atlas | ✅ yes |
| `UI/PanelTheme.cs:631` | `VikingOS_Panel` — the panel background | ❌ **no** |
| `UI/PanelTheme.cs:710` | `VikingOS_Badge` | ❌ **no** |
| `Chat/EmoteRenderer.cs:398` | `VikingOS_Emotes` page atlas | ❌ **no** |

`EmoteRenderer.cs:230` is a short-lived scratch texture and probably doesn't matter.

**What to actually check:** whether `_panelTexture` / `_badgeTexture` / the emote page are held in statics
that rebuild on demand (a `!= null` re-check, as `GiltFrameTheme.EnsureBuilt` does) or in ones that latch.
If they latch, this reproduces as *"panel backgrounds and emotes vanish after going to the main menu and
back in"* — easy to misread as an unrelated rendering fault.

Related: Fatty also moved its `_stylesReady = true` from the **top** of its style builder to the
**bottom**. Set up front, anything throwing partway leaves permanently-null `GUIStyle`s with no retry,
and a null style handed to `GUI.Window` takes the whole window down for the session. Worth checking any
equivalent latch here.

---

## 4b. ⭐ 🐧 RESOLVED — a LINUX/Wayland compositor bug, not any mod. Do NOT write input code for this.

**2026-08-14. Root-caused to a KDE setting after a long hunt that blamed three innocent things first.
If VikingOS shows offset clicks, read this before touching a line of code.**

> **PLATFORM: Linux only — Valheim under Proton on a Wayland session (tested on KDE Plasma, Arch).**
> Valheim runs as an XWayland/X11 client there, and XWayland is where the mismatch is introduced.
> **Windows is not affected and neither is a native X11 session** — there is no separate surface scale
> for the compositor to disagree about. A Windows player reporting "clicks are offset" has a different
> problem; do not apply this diagnosis to them.

### The symptom

Fatty's IMGUI panel highlighted buttons on hover but ignored clicks; its keyboard hotkey worked fine.
Clicking was "very off" across *every* IMGUI mod in the profile, including the config manager.
Disabling mods changed nothing. This is almost certainly the same fault as 0.9.4's reported
*"mouse trapping and clicking issues"* — see §5.

### The cause

```
laptop panel eDP-1 scaled to 110%   (the external gaming monitor was correctly at 100%)
  -> KWin picks ONE XWayland scale session-wide: the MAX across outputs
    -> ~/.config/kwinrc  [Xwayland] Scale=1.1
      -> XWayland presents Valheim a 2816x1584 surface
        -> the game renders and reports itself as 2560x1440
```

Unity then reports the pointer in **two different spaces depending on the pass**: layout/repaint
synthesise it from `Input.mousePosition` (game space, correct), while MouseDown/MouseUp carry the
windowing system's coordinates (surface space, scaled by 1.1). Hover lands, clicks miss.

Measured from a live diagnostic build: scale **1.1000 to four decimal places** over every sample, in
a space of exactly `Screen x 1.1`. Three independent sources agreed — the mouse log, `xrandr`, and
`kwinrc`.

### The fix (no code)

Set every output to the same scale, or set **System Settings -> Display -> Legacy applications
(X11)** to *"Scaled by the system"*. `[Xwayland] Scale` must read `1`. **It applies live — no
re-login.** Confirm with `xrandr --current`: the reported resolution must equal the game's.

### How to recognise it in ten seconds

`xrandr --current | grep -E "^DP|^eDP"` and compare against the game's own resolution. If they differ,
the ratio between them IS the click offset. Also check `grep -A1 '\[Xwayland\]' ~/.config/kwinrc`.

**Fingerprint:** hover works + clicks miss + hotkeys work + *every* IMGUI mod affected + no mod sets
`GUI.matrix`. That combination is environmental every time. A mod bug does not produce a scale factor
clean to four decimals.

### What was wrongly blamed on the way here

Recorded so the same ground is not re-covered: a stale clamp rect, a mid-callback state flip,
ConfigurationManager (**not even installed in that profile** — a path-quoting bug in the scan
produced a phantom match), and "the adopted fixes". **None of the adopted fixes touch coordinates.**
The correlation the user perceived was the display setting changing around the same time.

### Optional hardening (Fatty took it; VikingOS need not)

Fatty now reads the pointer from `Input.mousePosition` rather than `Event.current.mousePosition`, so
it is immune if this recurs. It is a genuine no-op once scaling is 1:1 — the two agree — so it costs
nothing, but **it is insurance, not the fix.** Fixing the compositor fixes every mod at once.

```csharp
private static Vector2 MouseGui()          // raw device state: no matrix, no clip stack
{
    Vector3 hw = Input.mousePosition;      // bottom-up; IMGUI is top-down
    return new Vector2(hw.x, Screen.height - hw.y);
}
```

Note that resetting `GUI.matrix` alone does **not** work: Unity transforms
`Event.current.mousePosition` when the event is *dispatched* into OnGUI, so clearing the matrix
afterwards fixes drawing while leaving the pointer exactly as skewed as it arrived. Overwriting
`Event.current.mousePosition` at the top of OnGUI is what reaches controls drawn by GUI/GUILayout.

## 5. 0.9.4's own reported item this bears on

HANDOFF's first 0.9.4 item, verbatim: *"Mouse trapping and clicking issues similiar to the other mouse
capture isues we had, only this time is very specific to using the mouse with the emoji menu"*.

Fatty's symptom looked **exactly** like a mouse-capture bug and was not one (§1). Before chasing input
claim / cursor capture on the emoji menu, rule out the cheaper class of cause: is the click landing and
then something in the *following* frame undoing it — a rect, size or open-state recomputed from a value
that changed mid-callback? `Chat/EmojiPicker.cs` builds its panel through `ClampToScreen(new Rect(...))`
at `:257`, `:397` and has its own `ClampToScreen` at `:493`, which is a different implementation again
from the two in §3 and was not reviewed.

---

## 6. State of the tree when this note was written

- Source is `0.9.4` (`Plugin.cs:23`, `BarrkUI.csproj:21`), last commit is **0.9.2** (`f640d43`). ~10
  files modified and uncommitted, including `Chat/ChatOverhaulWindow.cs`, `Chat/ChatRelay.cs`,
  `Chat/EmojiPicker.cs`, `Configuration/ConfigManager.cs`. **0.9.4 exists only in the working tree.**
- **HANDOFF.md's DLL row is stale.** It claims `bin/Release/net48`, `HexiumDist/plugins` and the copy
  inside the zip are all `8d5d7050…`. Measured 2026-08-14:

  | Artifact | md5 | vs HANDOFF |
  |---|---|---|
  | `HexiumDist/VikingOS_v0.9.4.zip` (the file) | `07e40049d3de2ce5304ac2e9d8bfa669` | ✅ correct |
  | `plugins/VikingOS.dll` **inside** that zip | `8d5d7050dc3e1b58619e1d8834cd495e` | ✅ correct |
  | `HexiumDist/plugins/VikingOS.dll` | `cefa87dc7c31a3ba63bf2d1973cc5cfe` | ❌ not identical |
  | `bin/Release/net48/VikingOS.dll` | `9702b8e71d1d0944657d34632e6b20f7` | ❌ rebuilt 2026-08-14 |

  Not as bad as it looks: all three are exactly **6,021,120 bytes** and differ by only **72–240 bytes** —
  MVID, the git hash in `AssemblyInformationalVersion`, PE timestamp. **Same code, different build
  stamps.** `HexiumDist/plugins` was rebuilt after the zip was packed; `bin/Release` was rebuilt by this
  session. **Compare SIZE first, md5 second** — md5 alone cannot tell a rebuild from a code change.
- **`HexiumDist/plugins/VikingOS.dll` (`cefa87dc`) was deployed to the Gale `The Tester` profile on
  2026-08-14. It has NOT been launched** — 0.9.4 is still unverified in game, and is not committed,
  tagged or released.
- The profile it had been running was **6,011,904 bytes** — 9,216 smaller, genuinely older code. Whatever
  was last tested there, it was not 0.9.4.
- ⚠️ **HANDOFF's `Barrk UI - Tester` profile no longer exists.** Gale now lists `Default`, `The Tester`,
  `Wonderland ADMIN`, `Wonderland Client`. Deploy target is **`The Tester`**.
- ⚠️ All three profiles carrying VikingOS shared **one inode** (link count 4). `cp` over the file in
  `The Tester` writes through to both Wonderland profiles. **Always `rm` then `cp`**, verify
  `stat -c %h` reads `1`, and md5 the Wonderland copies to prove they didn't move.
  **The Wonderland profiles are off limits** (user's instruction, 2026-08-14).
- **The build "FAILS" on Linux while succeeding.** `BarrkUI.csproj:164`'s `PostBuild` runs `mkdir` +
  `copy /Y`; `copy` is a cmd builtin, so bash exits 127 and MSBuild prints `error MSB3073` /
  **"Build FAILED"** *after* writing the DLL with 0 warnings. Look for the `BarrkUI -> .../VikingOS.dll`
  line before believing it, then do the `HexiumDist/plugins` copy by hand. A
  `Condition="'$(OS)' == 'Windows_NT'"` on the target, or MSBuild `<Copy>` instead of `<Exec>`, fixes it.
