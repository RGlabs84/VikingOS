#!/usr/bin/env python3
"""Check Translations/<Language>/vikingos.json against the English compiled into Localization/English/English.*.cs
(9L schema; after Njord's tools/check_translations.py, token prefix vos_).

Every check ends PASS or FAIL with a denominator. A missing key is not an error (English shows), only reported.
  python -I tools/check_translations.py            check
  python -I tools/check_translations.py --english  (re)write Translations/English/vikingos.json from the code first
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LANGS = ["English", "German", "French", "Spanish", "Portuguese_Brazilian", "Russian", "Polish", "Chinese", "Korean", "Japanese"]
FORBIDDEN = set(" (){}[]+-!?/\\&%,.:-=<>\n")      # Valheim's Localization word ends, for token names
ENGLISH_DIR = ROOT / "Localization" / "English"
PAIR = re.compile(r'\{\s*"(vos_\w+)",\s*"((?:[^"\\]|\\.)*)"\s*\}')
SKIP_DIRS = {"tools", "obj", "bin", "compat-against", "HELPER", "HexiumDist", "ThunderstoreDist"}


def unescape(s):
    return s.encode("utf-8").decode("unicode_escape").encode("latin-1").decode("utf-8") if "\\" in s else s


english, order, twice = {}, [], []
for path in sorted(ENGLISH_DIR.glob("English.*.cs")):
    for key, value in PAIR.findall(path.read_text(encoding="utf-8")):
        if key in english:
            twice.append(key)
            continue
        english[key] = unescape(value)
        order.append(key)

if "--english" in sys.argv:
    path = ROOT / "Translations" / "English" / "vikingos.json"
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({k: english[k] for k in order}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"wrote {path.relative_to(ROOT)} ({len(order)} keys)")

checks, fails, notes = 0, [], []


def need(ok, msg):
    global checks
    checks += 1
    if not ok:
        fails.append(msg)


need(len(english) > 0, "no English dictionary found in Localization/English/English.*.cs")
need(not twice, f"key(s) defined twice in the English dictionaries: {', '.join(sorted(set(twice)))}")
for key in english:
    need(not (set(key) & FORBIDDEN), f"token {key} holds a character Valheim's Localization ends a word on")
    need(re.fullmatch(r"vos_[a-z0-9_]+", key) is not None, f"token {key} is not lower case letters, digits and underscores")
    need(re.search(r"\$(?!\d)", english[key]) is None, f"English {key} holds a '$' that is not $1/$2")

files = [p for p in ROOT.rglob("*.cs")
         if not (set(p.relative_to(ROOT).parts) & SKIP_DIRS) and p.parent != ENGLISH_DIR]
code = "\n".join(p.read_text(encoding="utf-8") for p in files)
# VosText.Count("stem", n, ...): the _one and _many keys
stems = set(re.findall(r'Count\(\s*"(vos_[a-z0-9_]+)"', code))
used = set()
for stem in stems:
    used |= {stem + "_one", stem + "_many"}
# every other key literal anywhere in the code (a key is only ever written to be looked up)
literals = set(re.findall(r'"\$?(vos_[a-z0-9_]+)"', code))
# a literal ending in "_" is a prefix the code builds keys from ("vos_hall_slot_" + key): every key under it counts as used
prefixes = {k for k in literals if k.endswith("_")}
used |= {k for k in literals if not k.endswith("_") and k not in stems}
for key in sorted(used):
    need(key in english, f"code uses {key} but it has no English text")
# KEPT ON PURPOSE, no code shows them: the owner's verdict q06 on the VALtima review page (2026-12-13, "keep"), when the quest windows
# left VikingOS for the quest mod (QuestieMcTreasure / QuestyMcTreasureface). Named here so the pass is not silent: each is counted
# and listed in the summary. Remove a prefix here when the owner says the words may go.
KEPT_UNUSED_PREFIXES = {"vos_quest_": "owner's verdict q06, 2026-12-13: the quest words stay though VikingOS no longer shows them"}
unused = sorted(k for k in set(english) - used
                if not k.startswith("vos_wire_") and not any(k.startswith(p) for p in prefixes))
kept = [k for k in unused if any(k.startswith(p) for p in KEPT_UNUSED_PREFIXES)]
for key in unused:
    if key in kept: continue
    need(False, f"{key} has English text but no code uses it")
for p_, why in KEPT_UNUSED_PREFIXES.items():
    n_ = sum(1 for k in kept if k.startswith(p_))
    print(f"  KEPT, unused on purpose: {n_} key(s) under {p_} ({why})")

for lang in LANGS:
    path = ROOT / "Translations" / lang / "vikingos.json"
    need(path.is_file(), f"{lang}: {path.relative_to(ROOT)} missing")
    if not path.is_file():
        continue
    raw = path.read_bytes()
    need(not raw.startswith(b"\xef\xbb\xbf"), f"{lang}: file has a UTF-8 BOM")
    try:
        data = json.loads(raw.decode("utf-8"))
    except Exception as e:      # noqa: BLE001
        need(False, f"{lang}: not valid UTF-8 JSON ({e})")
        continue
    for key, text in data.items():
        need(key in english, f"{lang}: unknown key {key}")
        need(isinstance(text, str), f"{lang}: {key} is not a string")
        if key not in english or not isinstance(text, str):
            continue
        want = sorted(set(re.findall(r"\$\d", english[key])))
        need(sorted(set(re.findall(r"\$\d", text))) == want, f"{lang}: {key} must keep the placeholders {want}")
        need(re.search(r"\$(?!\d)", text) is None, f"{lang}: {key} holds a '$' that is not $1/$2 (Valheim would read it as a token)")
        need(re.search(r"\[[A-Za-z0-9_]+\]", text) is None or re.search(r"\[[A-Za-z0-9_]+\]", english[key]) is not None,
             f"{lang}: {key} holds a [word] the English has not (it would read as a missing token)")
        need("\n" not in text or "\n" in english[key], f"{lang}: {key} holds a line break the English has not")
        if key.startswith("vos_wire_") and lang != "English":
            pass    # a wire line is matched back from its ENGLISH text; the translation is only ever shown
    if lang == "English":
        need(data == english, "English JSON differs from the English compiled into Localization/English/English.*.cs")
    missing = [k for k in english if not data.get(k)]
    notes.append(f"{lang}: {len(english) - len(missing)} of {len(english)} keys"
                 + (f" (English shows for {len(missing)}: {', '.join(missing[:12])}{' ...' if len(missing) > 12 else ''})" if missing else ""))

print(f"  code uses {len(used)} tokens (+{len(prefixes)} built prefix(es)); English has {len(english)}")
for n in notes:
    print("  " + n)
print(f"check_translations: {len(fails)} failed of {checks} checks -> {'PASS' if not fails else 'FAIL'}")
for f in fails[:80]:
    print("  FAIL", f)
if len(fails) > 80:
    print(f"  ... and {len(fails) - 80} more")
sys.exit(1 if fails else 0)
