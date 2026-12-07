"""Generated blocks for README.src.md (called by libs-Tools/readme-forge/forge_readme.py).

Everything numeric on the store page is read from the code or the shipped assets here, so the page cannot drift from the DLL:
  - {{gen emoji}}     the number of emoji names, from EmojiAssets/emojimap.txt (one name per line),
  - {{gen animated}}  the number of animated emoji (EmojiAssets/anim/*.gif; six of them are the mod's own Viking ones),
  - {{gen loadouts}}  the number of Loadout sets, from HallOfArms/UI/Loadouts.cs,
  - {{gen ledger}}    the defaults and ranges of the settings that matter, from Configuration/ConfigManager.cs
                      (Bind / BindLocal / BindLocalRanged / BindLocalRangedInt / BindServerOwned / BindSynced and their Legacy(...) defaults).
                      A default or a range end written as a constant (HallOfArms.ArrowSlots.Max) is looked up where it is declared,
  - {{gen arrow_default}} / {{gen arrow_max}}   the "Arrow Slots" setting's default and its upper end, from the same reading.
"""
import glob
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))

# What each rune seals on this page (the rune legend's last column).
RUNE_SEALS = {
    "ᚢ": "the name: strength, a whole interface rebuilt",
    "ᛞ": "what is new",
    "ᚾ": "what you need to know first",
    "ᛖ": "moving and scaling the screen",
    "ᛉ": "the Hall of Arms, your gear",
    "ᚨ": "the chat",
    "ᚹ": "sharing and trading",
    "ᚱ": "the HUD: compass, clock, weight, pouch and quiver",
    "ᚲ": "the look: frames and metals",
    "ᛃ": "the ledger of defaults",
    "ᚠ": "the toolbox",
    "ᚷ": "multiplayer",
    "ᛗ": "other mods",
    "ᛚ": "the settings",
    "ᛟ": "the credits",
}

UNITS = {"Compass Pin Range": "m", "Snap Distance": "px", "Emote Size": "× a line of text", "Chat Text Size": "pt"}

# Built or kept out of sight (Browsable = false): not a choice a player makes.
HIDDEN = ("GIF Customer Id",)

# The settings worth a place on the visible half of the ledger.
HIGHLIGHTS = ["Edit Mode Key", "Element Depth", "Snap Distance", "Hall of Arms Key", "Quick Slot 1 Key", "Arrangement", "Arrow Slots", "Panel Scale",
              "Text Scale", "All Text Size",
              "Panel Opacity", "Frame Style", "Emote Size", "Compass Pin Limit", "Compass Pin Range", "Always Shout",
              "GIF Content Filter"]

# Position and bookkeeping entries (the "8 - Window Positions" section) are layout state, not choices: left out of the ledger.
SKIP_SECTIONS = ("8 - Window Positions",)


def _read(*parts):
    with open(os.path.join(HERE, *parts), encoding="utf-8-sig") as fh:
        return fh.read()


def emoji(forge):
    with open(os.path.join(HERE, "EmojiAssets", "emojimap.txt"), encoding="utf-8-sig") as fh:
        n = sum(1 for line in fh if line.strip())
    if n < 1000:
        raise SystemExit(f"readme_gen: read only {n} emoji names")
    return f"{n:,}"


def animated(forge):
    return str(len(glob.glob(os.path.join(HERE, "EmojiAssets", "anim", "*.gif"))))


def loadouts(forge):
    names = re.search(r"Names = \{([^}]*)\}", _read("HallOfArms", "UI", "Loadouts.cs")).group(1)
    return str(len(re.findall(r'"[^"]+"', names)))


# --------------------------------------------------------------------------------------------- the settings

CALL = re.compile(r'\b(Bind(?:Local(?:Ranged(?:Int)?)?|Synced|ServerOwned)?)\((?:config|cfg),\s*"([^"]+)",\s*"([^"]+)",\s*', re.S)
DIRECT_BIND = re.compile(r'config\.Bind\("([^"]+)",\s*"([^"]+)",\s*', re.S)


# A default or a range end may be a named constant rather than a number (HallOfArms.ArrowSlots.DefaultCount). They are declared in
# the Hall of Arms engine: "Class.Name" -> the number as written.
_CONSTS = None


def _consts():
    global _CONSTS
    if _CONSTS is None:
        _CONSTS = {}
        for path in glob.glob(os.path.join(HERE, "HallOfArms", "Engine", "*.cs")):
            with open(path, encoding="utf-8-sig") as fh:
                text = fh.read()
            classes = [(m.start(), m.group(1)) for m in re.finditer(r"\b(?:class|struct)\s+(\w+)", text)]
            for m in re.finditer(r"\bconst\s+(?:int|float)\s+(\w+)\s*=\s*(-?[\d.]+)f?\s*;", text):
                owner = [name for pos, name in classes if pos < m.start()]
                if owner:
                    _CONSTS[f"{owner[-1]}.{m.group(1)}"] = m.group(2)
    return _CONSTS


def _resolve(value, must=False):
    """A named constant becomes its number. Anything else comes back as it is; with must, anything that is not a number is refused."""
    m = re.match(r"^(?:\w+\.)*(\w+\.\w+)$", value)
    if m and m.group(1) in _consts():
        return _consts()[m.group(1)]
    if must and not re.match(r"^-?[\d.]+f?$", value):
        raise SystemExit(f"readme_gen: cannot read the number behind {value!r} (a range end in ConfigManager.cs)")
    return value


def _balanced(text, start):
    """The text from `start` up to the first top-level comma or closing paren."""
    depth = 0
    in_str = False
    i = start
    while i < len(text):
        c = text[i]
        if in_str:
            if c == "\\":
                i += 1
            elif c == '"':
                in_str = False
        elif c == '"':
            in_str = True
        elif c in "([":
            depth += 1
        elif c in ")]":
            if depth == 0:
                break
            depth -= 1
        elif c == "," and depth == 0:
            break
        i += 1
    return text[start:i].strip()


def _default(text, pos):
    """The default value written at `pos`: either a plain expression or Legacy("old section", "old key", VALUE)."""
    if text.startswith("Legacy(", pos):
        inner = pos + len("Legacy(")
        # skip the two string arguments
        for _ in range(2):
            inner = text.index(",", inner) + 1
        return _balanced(text, inner).strip()
    return _balanced(text, pos)


def _settings():
    src = _read("Configuration", "ConfigManager.cs")
    out = []
    for m in CALL.finditer(src):
        kind, section, name = m.groups()
        # the helpers' own declarations (BindLocal<T>(ConfigFile config, string section...) do not match CALL: they have no string literals
        default = _resolve(_default(src, m.end()))
        end = src.find(");", m.end())
        # a range is the last two values of a Ranged call: ... , MIN, MAX);  each a number or a named constant
        rng = None
        if "Ranged" in kind:
            tail = re.search(r",\s*(-?[\w.]+),\s*(-?[\w.]+)\s*$", src[m.end(): end])
            if not tail:
                raise SystemExit(f"readme_gen: no range found for the ranged setting {name!r}")
            rng = (_resolve(tail.group(1), must=True), _resolve(tail.group(2), must=True))
        out.append({"section": section, "name": name, "default": default, "range": rng,
                    "server": kind in ("BindServerOwned", "BindSynced")})
    for m in DIRECT_BIND.finditer(src):
        section, name = m.groups()
        out.append({"section": section, "name": name, "default": _balanced(src, m.end()), "range": None,
                    "server": section == "1 - General"})
    # the three quick-slot keys are bound in a loop: read their defaults from the keys array, one row each
    keys = re.search(r"KeyCode\[\] quickDefaults = \{([^}]*)\}", src)
    if keys:
        for i, code in enumerate(re.findall(r"KeyCode\.(\w+)", keys.group(1)), 1):
            out.append({"section": "10 - Hall of Arms", "name": f"Quick Slot {i} Key", "default": f"new KeyboardShortcut(KeyCode.{code}, KeyCode.LeftAlt)",
                        "range": None, "server": False})
    if len(out) < 60:
        raise SystemExit(f"readme_gen: read only {len(out)} settings from ConfigManager.cs (expected 60 or more)")
    return out


def _num(v):
    return re.sub(r"(?<=\d)f$", "", v)


def _show(s):
    d = s["default"]
    if d in ("true", "false"):
        return "on" if d == "true" else "off"
    if d.startswith("new KeyboardShortcut"):
        codes = re.findall(r"KeyCode\.(\w+)", d)
        return codes[0] if len(codes) == 1 else "+".join(c.replace("LeftAlt", "Alt") for c in reversed(codes))
    if d.startswith("new Color"):
        return "a colour (see the config)"
    if d == "string.Empty":
        return "empty"
    if d == "legacyHeading":
        return "0"
    m = re.match(r"^[A-Za-z]+\.(\w+)$", d)
    if m:
        return m.group(1)
    m = re.match(r"^[A-Za-z]+\.[A-Za-z]+\.(\w+)$", d)
    if m:
        return m.group(1)
    return _num(d) + (" " + UNITS[s["name"]] if s["name"] in UNITS else "")


def _range(s):
    return f"{_num(s['range'][0])} to {_num(s['range'][1])}" if s["range"] else ""


def _setting(name):
    for s in _settings():
        if s["name"] == name:
            return s
    raise SystemExit(f"readme_gen: no setting named {name!r} in ConfigManager.cs")


def arrow_default(forge):
    return _show(_setting("Arrow Slots"))


def arrow_max(forge):
    s = _setting("Arrow Slots")
    if not s["range"]:
        raise SystemExit("readme_gen: Arrow Slots has no range")
    return _num(s["range"][1])


def _row(s):
    return f"| {s['section'].split(' - ', 1)[-1]} | `{s['name']}` | **{_show(s)}** | {_range(s)} |"


def ledger(forge):
    rows = [s for s in _settings() if s["section"] not in SKIP_SECTIONS and s["name"] not in HIDDEN]
    by_name = {s["name"]: s for s in rows}
    head = "| Section | Setting | Default | Range |\n|---|---|---|---|"
    out = [head] + [_row(by_name[k]) for k in HIGHLIGHTS]
    server = [s for s in rows if s["server"]]
    local = [s for s in rows if not s["server"]]
    out += ["", "<details>",
            f"<summary>📜 <b>The whole ledger</b> — {len(rows)} settings: {len(server)} the server's, {len(local)} yours "
            "(window positions, which are saved by dragging, are left out)</summary>",
            "", "🔒 **The server's**", "", head] + [_row(s) for s in server]
    out += ["", "🖥️ **Yours alone**", "", head] + [_row(s) for s in local]
    out += ["", "</details>"]
    return "\n".join(out)
