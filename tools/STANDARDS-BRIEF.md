# Bringing VikingOS to the studio standards: the shared brief (2026-12-07)

Read this whole file before touching code. It is the part of your instructions that is the same for every area.

Mod: VikingOS (C# BepInEx plugin, net48, namespace `BarrkUI`), repo `C:\Users\rglmo\WubarrkCODING\ValheimMods\BarrkUI`, branch
`fix/hall-dialogs-chat-arrow-slots`, version 0.11.4. The tree carries a lot of uncommitted work: leave everything outside your
files exactly as it is.

## The two standards (read both fully first)
- `C:\Users\rglmo\WubarrkCODING\ValheimMods\libs-Tools\IMPLEMENTATIONS\MENUS-SCHEMA-V2.md`: 13 rules for an in-game window.
- `C:\Users\rglmo\WubarrkCODING\ValheimMods\libs-Tools\IMPLEMENTATIONS\9L-LOCALIZATION.md`: English + 9 languages. Read the
  section "A mod without Jotunn (Njord 2.1.2)": that is VikingOS's route.
- Working reference code (read, do not edit): `C:\Users\rglmo\WubarrkCODING\ValheimMods\Njord\HUD\NjordWindow.cs`,
  `Njord\HUD\NjordShipwrightPanel.cs` (a window built on it), `Njord\Core\NjordLocalization.cs`.

## The foundation that already exists in this repo (read these four files; do NOT edit them)
- `Localization\VosLocalization.cs`:
  - `VosText.L(key, words...)`: the word in the player's language, `$1`, `$2`... replaced by `words`. Use this everywhere.
  - `VosText.Count(stem, n, words...)`: picks `stem + "_one"` when n is 1, else `stem + "_many"`; `$1` is the count, `words`
    start at `$2`.
  - `VosText.En(key, words...)`: the ENGLISH line, for text that travels to other machines and for the log.
  - `VosText.FromWire(text)`: turns a received English sentence (any `vos_wire_*` key's English, `$1`.. as wildcards) into the
    player's language; anything it does not recognise comes back unchanged.
  - `VosText.Language`: the current language name (changes when the player changes language in the game's settings).
- `Localization\English\English.cs` and `English.<Area>.cs`: the English source, one dictionary per area. **Yours is named in
  your own instructions; it is the only one you add to.**
- `UI\VosWindow.cs`: the one window class (the port of NjordWindow). `new VosWindow(id, designSize, x, y, legacyFractions)`,
  `Open()`, `Close()`, `IsOpen`, `Rect`, `Draw(title, header, body, status, buttons, closeKey, footerKey)` returns true when
  Close was clicked (close AFTER it returns), `Queue(action)` for any change that adds or removes controls, `VosWindow.Tip(text,
  tip)` for a control with a floating tooltip. It does rules 1 to 7, 10b and 11.
- `UI\VosWindows.cs`: the registry that does rules 8, 8b, 9 and 10 for every window. Each window calls
  `VosWindows.Register(id, isOpen, close, modal, withInventory, withMap, parent)` ONCE (a static constructor or first use) and
  `VosWindows.Opening(id)` when it opens (VosWindow.Open() does that for you). The registry then: claims the cursor and blocks
  game input while the window is open (SharedUI.UIFocus), closes it when the pause menu / map / inventory comes up (unless
  `withMap` / `withInventory`), closes the newest window on Esc and keeps the pause menu from opening on that press, closes
  the mod's other windows when one opens (a child with `parent:` stays with its parent), and tells the game the mouse wheel
  is 0 while a modal window is open. **A window that scrolls with the wheel itself reads `VosWindows.Wheel`, never
  `ZInput.GetMouseScrollWheel()`** (that returns 0 while a window is open). IMGUI scroll views are not affected.

## 9L: what to do in your files
1. Find EVERY string a player can read that your files produce: window titles, button and tab labels, row text, status lines,
   tooltips and hover texts, centre-screen and top-left messages (`Player.Message`, `MessageHud`), lines added to the chat by
   the mod, TextMeshPro and uGUI texts.
2. Give each one a key `vos_<area>_<name>` (lower case letters, digits, underscores; nothing else) in YOUR English dictionary,
   with the English text EXACTLY as it reads today (do not reword, do not fix style), and use `VosText.L(key)` where the
   literal was.
3. A string built from pieces (`"Trade with " + name`, `$"{n} item(s)"`, an interpolated string) becomes ONE key with `$1`,
   `$2`... and `VosText.L(key, a, b)`, so a language can put the words in its own order. Never join translated fragments into
   a sentence. A count that changes the wording ("1 item" / "3 items", "item(s)") becomes a `_one` / `_many` pair and
   `VosText.Count`.
4. Stays ENGLISH and untouched, because it is an identifier or a file key, not text: config section / entry names and
   descriptions, everything written with `Log.`, console command names and what the developer commands print (the
   `vikingos_*test`, dump and check commands), GameObject and transform names, layout ids, slot keys, RPC names, file and
   folder names, JSON field names, emoji shortcodes. If in doubt whether a player reads it as prose: a HUD/window/message/
   tooltip is text; a name the code or a saved file looks things up by is not.
5. **Text that is sent to other players' machines as a string stays ENGLISH ON THE WIRE** (a player on another language, or on
   an older version, must still read it): put the sentence in your dictionary under a key `vos_wire_<area>_<name>`, SEND
   `VosText.En(key, words...)`, and where such text is RECEIVED and shown, show `VosText.FromWire(received)`. Do not change
   any RPC's name or the shape of what it carries.
6. The game's own names (item names and other `$item_...` tokens) keep going through `Localization.instance.Localize` as today.
   A player's name, a server's quest text, an emoji name, a URL are data: never translated, and passed as `$n` words.
7. A text object built once (TextMeshPro, uGUI `Text`, a cached `GUIContent` or measured width) must follow a language change:
   rebuild or refresh it when `VosText.Language` differs from the language it was built in.
8. Room for longer languages (German and Russian run about 30% longer): size a button from its own words
   (`style.CalcSize(new GUIContent(text))` plus padding, or `GUILayout` without a fixed width) instead of a fixed pixel width;
   status and help lines word-wrap; a label in a fixed box gets `wordWrap` or auto-size.
9. Before you remove or change a literal, grep `readme_gen.py` and `tools\` for code that reads it (9L trap 9), and keep
   anything they parse.
10. You do NOT write translations and you do NOT create anything under `Translations\`: the nine languages are made from the
    finished English file afterwards.

## Menus schema v2: what to do for the windows in your files
- A real, modal window (one the player opens, uses and closes) is drawn in a `VosWindow` and registered with `VosWindows`.
  Remove its own versions of what those two now do: its own frame and title drawing, title-band drag, position clamp and
  save, Esc handling, `Menu.Show` gate, UIFocus claims, "is another of our windows open" checks. Keep its content.
- Its body goes in the `body` callback (GUILayout, window-local); a row of tabs in `header`; a one-line status in `status`;
  its own action buttons in `buttons` (they sit left of Close). If the body had an inner scroll view only so that it would
  fit, remove it (nested scroll views fight over the wheel); a list that is long by nature may keep its own.
- Every control that is not self-explanatory gets a tooltip: `VosWindow.Tip(VosText.L("..."), VosText.L("..._tip"))`.
- Rule 11: a click that changes which controls exist (accept, cancel, switch tab, remove a row, close) calls
  `window.Queue(() => ...)` instead of doing it inside the callback.
- Rule 12: close it properly (`Close()` and whatever it holds) when what it is about is gone: the player died, the partner /
  quest giver / target left or is out of reach, a cutscene began, the world is being left.
- Rule 9 is the registry's. Tell it the truth when registering: `withInventory: true` only if the window is MEANT to be used
  with the inventory open; the same for `withMap`.
- Position entries (rule 3): use the window's existing X / Y config entries. `Configuration\ConfigManager.cs` is NOT yours to
  edit: where an entry holds a 0..1 screen fraction today, pass `legacyFractions: true`; if an entry is missing or its
  default must become -1, write the exact line you need in your report and reference the field you expect.
- A panel that is NOT a window (a readout the player drags, a strip docked to a vanilla panel, a hover card) takes rules 3
  and 4 only (plus 9L). Do not force it into a `GUI.Window`. Say in your report which of your panels you treated this way
  and why.
- A picker or side list that belongs to another panel registers with `parent:` and follows its anchor; it still must not be
  taller than the screen, must close on Esc by itself, must keep the wheel from the camera (register it `modal: true`) and
  must close for the pause menu and the map.

## Hard rules
- Edit ONLY the files listed as yours in your instructions. Three other agents are editing the other areas at the same time,
  and the coordinator owns `Plugin.cs`, `BarrkUI.csproj`, `Configuration\ConfigManager.cs`, `Localization\VosLocalization.cs`,
  `Localization\English\English.cs`, `English.Common.cs`, `UI\VosWindow.cs`, `UI\VosWindows.cs`, `tools\*`, `README*`,
  `HexiumDist\*`. If you need something changed in a file that is not yours, describe the exact change in your report.
- If the foundation lacks something you need (a `Draw` option, a registry flag), do NOT work round it with a private copy:
  say exactly what is missing in your report and use the closest thing that exists.
- Do NOT build, do NOT run `dotnet`, do NOT start Valheim, do NOT run any git command that changes state, never read or write
  `Z:\`. The coordinator builds once when all four areas are in. So re-read every edit for compile errors (C# latest, a
  publicized assembly_valheim so private game members are accessible, TextMeshPro and UnityEngine.UI referenced).
- Do not change what a feature DOES beyond the two standards. No refactors for taste. Keep each file's comment style, and add
  a short comment where a decision is not obvious (why a panel is a readout, why a window is `withInventory`).
- Vanilla reference when you need it: `C:\Users\rglmo\WubarrkCODING\ValheimMods\libs-Tools\Decompiled_1.0.32\assembly_valheim\<Type>.cs`
  (never anything under `libs-Tools\OLD`).
- House rules: nothing borrowed from AzuExtendedPlayerInventory; the Ultima-Online art skin stays a private feature (do not
  add player-facing text about it).

## Your report (the coordinator reviews the code against it)
1. Every window / panel in your files: what it is now (VosWindow, readout, side list, hover card), its registry id and flags,
   and rule by rule (1 to 13) MEETS / N/A with one line each. Anything that still FAILS, say so plainly with the reason.
2. The number of English keys you added, by kind (labels, tooltips, messages, wire), and every `vos_wire_*` key with where it
   is sent and where it is received.
3. Strings you found and deliberately left in English, with the reason for each group.
4. For the test driver: how to open and close each window from code (the method to call), and any internal static it can
   read to check a rule (for example the window object, its `Rect`).
5. Changes you need in files that are not yours (exact lines).
6. Everything you could not verify without a build or the game.
