# Translating VikingOS: the brief for a translator agent (2026-12-07)

You translate the words of a Valheim mod, VikingOS (it lets a player rearrange the game's interface, and adds equipment slots,
chat tools, trading and quest windows), from English into THREE languages. Your three are named in your instructions.

- Source: `C:\Users\rglmo\WubarrkCODING\ValheimMods\BarrkUI\Translations\English\vikingos.json` (a flat JSON object, 466 keys;
  read all of it before you start, so you know the whole voice).
- You write, for each of your languages, `C:\Users\rglmo\WubarrkCODING\ValheimMods\BarrkUI\Translations\<Language>\vikingos.json`
  where `<Language>` is exactly the folder name given to you (it is Valheim's own name for the language). Create the folder.
  Write no other file and edit no other file.

## The file
- One flat JSON object, the SAME keys in the SAME order as the English file, every key present, every value a string.
- UTF-8, no BOM, two-space indent, real characters (no `\uXXXX` escapes for letters), a newline at the end.
- Write it with a script or in several passes if that helps, but the finished file must be complete: all 466 keys.

## The rules for every value
1. `$1`, `$2`, `$3`, `$4` are words the game puts in at run time (a name, a number, a key). Keep every one that the English
   has, exactly as written, and add none. Put them wherever your language needs them: the order may change.
2. No other `$` anywhere. No square-bracketed word like `[name]` unless the English has it. No line break unless the English
   has one in the same place. Keep `·` separators, `→`, `×`, `★`, `✔`, `▼`, `▲`, quotation marks and trailing `:` or `...`
   as the English uses them (use your language's own quotation marks only if the English has none in that value).
3. Do NOT translate, and keep exactly: `VikingOS`, `KLIPY`, `GIF`, `Valheim`, key names (`Esc`, `F10`, `Tab`, `Alt`, `Ctrl`, `Shift`, and
   single letters that are keys such as `P`, `J`, `L`, `M`), chat commands (`/w`, `/r`, `/gif`, `/trade`), emoji shortcodes
   like `:name:`, setting names quoted inside a sentence (a setting name is a file key: leave it in English, e.g.
   "GIF Search API Key", "5 - Chat", "Configuration Manager"), file names, URLs, `EST`.
   Names of other mods stay as they are: Jewelcrafting, Backpacks, BowsBeforeHoes, VALtimaOnline, AzuMiscPatches.
   "Hall of Arms" is the name of a feature: translate it as a name (German "Waffenhalle" style), and use the SAME rendering
   everywhere it appears in your file.
4. Keys whose value is a single letter (rune stone letters and similar mnemonics): keep the letter as it is.
5. Use the game's own words. Valheim is officially translated into your languages: use ITS terms for inventory, chest,
   helmet, cape, trinket, Wishbone, Wisplight, Megingjord, arrows, bolts, trophies, skills, map, minimap, hotbar, armour,
   carry weight, stamina, eitr, the damage types and resistances (blunt, slash, pierce, fire, frost, lightning, poison,
   spirit), crafting, quest, trade. When you are not sure of the official term, choose the plain everyday word a player would
   expect, not a literal calque.
6. Buttons, tabs and labels are SHORT: one or two words, the way a game UI says them ("Cancel", "Close", "Accept"). A button
   that is one word in English should not become a sentence. German and Russian run long: prefer the shorter natural word.
7. Tooltips and messages are plain, friendly, second person where English uses "you", in the register Valheim's own
   translation uses for your language (German: "du"; French: "vous" as the game does; Spanish: neutral "tú"; Brazilian
   Portuguese: "você"; Russian: "вы" lower case; Polish: neutral/impersonal where natural; Japanese: plain polite です/ます
   for sentences and bare nouns for buttons; Korean: 합니다/하세요 style for sentences, nouns for buttons; Chinese: Simplified,
   concise). No slang, no exclamation marks the English does not have.
8. Pairs ending in `_one` and `_many` are chosen by a count (`_one` when it is exactly 1). Word each as your language can. If
   your language has more than two plural forms (Russian, Polish), write `_many` in a count-neutral way that is right for
   every number ("Предметов: $1", "Liczba przedmiotów: $1") rather than a form that is wrong for 2 to 4. Languages without
   plural forms (Chinese, Japanese, Korean) may give both the same text.
9. Keys starting with `vos_wire_` are sentences that also travel between players' machines in English and are shown to each
   player in their own language; translate them like any other. Several are sentence FRAGMENTS that follow a name and a
   colon (for example a reason after "Trade cancelled: "): keep them as fragments that read right after a colon.
10. Compass points (keys with `compass` in them): use your language's standard abbreviations (German N/NO/O/SO/S/SW/W/NW,
    French N/NE/E/SE/S/SO/O/NO, and so on).
11. Do not "improve" the meaning. If an English line is terse or odd, translate what it says.
12. An empty value is not allowed: if you truly cannot translate a line, copy the English.

## Check your work
When a language's file is written, run from the repo folder:
`python -I tools\check_translations.py`
It checks every language file that exists. Lines beginning `FAIL <YourLanguage>:` are yours to fix (missing placeholders, a
stray `$`, an unknown or missing key, invalid JSON). Lines about languages that are not yours, or about files that are still
`missing` because another agent has not written them yet, are not your concern. Run it again until no FAIL line names one of
your three languages. Do not run anything else, do not build, do not use git, never touch `Z:\`.

## Report
For each of your three languages: the number of keys written (it must be 466), the checker's line for that language, and a
short list of the choices a native speaker should look at first (terms you were unsure of, lines that had to be shortened,
plural handling). These are machine translations and will be labelled as such; say plainly where you guessed.
