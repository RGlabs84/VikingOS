#!/usr/bin/env python3
"""Fold the VikingOS release package.

THE RULE (the user, 2026-10-18): "for releases going forward, they are all both, as in one package that works for
both, the only time anything would be hexium only is RCs and alpha's beta's"
  * A RELEASE (manifest version plain Major.Minor.Patch, e.g. "0.11.0") is ONE zip, uploaded unchanged to
    Hexium AND Thunderstore: HexiumDist/VikingOS-v<ver>.zip. It must pass both stores' rules, so it is checked
    against the stricter of each (plain version, a Thunderstore-safe name, description <= 250 characters,
    a 256x256 icon, dependencies that exist on both).
  * A PRE-RELEASE ("0.12.0-alpha.1", "-beta.1", "-rc.1") is Hexium-only - Thunderstore accepts only
    Major.Minor.Patch: HexiumDist/VikingOS-v<ver>-<tag>.N-hexium.zip. The number after the tag is required.
  * The plugin's own version (Plugin.PluginVersion: what BepInEx and the version handshake see) stays plain
    Major.Minor.Patch; a pre-release tag lives in the manifest only.
  * The package is named "VikingOS" everywhere. The old Thunderstore listing "VikingOS_BETA" (last 0.10.0, its
    files in ThunderstoreDist/) is frozen: a published name cannot change, so 0.11.0 starts the listing
    "Wubarrk-VikingOS" on Thunderstore and VikingOS_BETA is deprecated by hand on the site.

LAYOUT
    HexiumDist/manifest.json, {README,CHANGELOG,LICENSE}.md, icon.png, plugins/VikingOS.dll + VikingOS.pdb  -> the zip
    since 0.13.0 also: patchers/VikingOS.Splash.dll + .pdb (the boot-splash patcher; a mod manager installs "patchers" into
    BepInEx/patchers) and plugins/MenuPack-Example/* (the example menu pack, switched off until its file is renamed). The chain's
    step 4 stages both; this fold checks each staged file against its build or its source before packing it.

USAGE
    python3 fold-packages.py                     build the zip if it does not exist yet, verify it
    python3 fold-packages.py --out-dir DIR       write to DIR instead (trial builds; nothing in the repo moves)
    python3 fold-packages.py --force             rebuild a zip that exists

A zip that exists is left alone unless --force: an uploaded version is frozen, and re-folding it under the
same version number is how two different files end up carrying one name. Change anything that ships and
bump the version instead.

Every entry carries the BUILD TIME (the owner, 2026-12-13: "The build time"), taken once when the fold runs, so the same inputs
no longer give the same bytes: a fixed 1980 stamp let an update land its new DLL with the old one's write time, and BepInEx's
plugin cache then loaded the new code under the old cached metadata. The stamp, the zip's sha256 and the inner DLL's are
printed; the zip that is tested is the zip that ships, never refolded. Attributes stay fixed.
"""
import hashlib
import json
import os
import re
import sys
import time
import zipfile

ROOT = os.path.dirname(os.path.abspath(__file__))
HEX = os.path.join(ROOT, "HexiumDist")
BUILT_DLL = os.path.join(ROOT, "bin", "Release", "net48", "VikingOS.dll")


def _libs_tools():
    for c in (os.environ.get("LIBS_TOOLS", ""), os.path.join(ROOT, "..", "libs-Tools"), os.path.expanduser("~/WubarrkCODING/libs-Tools")):
        if c and os.path.isfile(os.path.join(c, "pdb_match.py")):
            return os.path.abspath(c)
    raise SystemExit("libs-Tools/pdb_match.py not found (set LIBS_TOOLS)")


sys.path.insert(0, _libs_tools())
from pdb_match import check as pdb_check  # noqa: E402

# Studio rule (owner, 2026-11-20): every package ships the PDB that matches its DLL (checked with libs-Tools/pdb_match.py:
# the same GUID in both, and no home-folder path in either).
ENTRIES = ["manifest.json", "README.md", "CHANGELOG.md", "LICENSE.md", "icon.png", "plugins/VikingOS.dll", "plugins/VikingOS.pdb",
           # 0.13.0: the boot-splash patcher and the example menu pack (the README's NEW IN and the CHANGELOG name both)
           "patchers/VikingOS.Splash.dll", "patchers/VikingOS.Splash.pdb",
           "plugins/MenuPack-Example/README.md", "plugins/MenuPack-Example/raven-iron-games.jpg",
           "plugins/MenuPack-Example/scene.json", "plugins/MenuPack-Example/vikingos-menu.example.json"]
BUILT_PATCHER = os.path.join(ROOT, "Splash", "bin", "VikingOS.Splash.dll")
EXAMPLE_SOURCE = os.path.join(ROOT, "Menu", "ExamplePack")
NAME = "VikingOS"
MAX_DESCRIPTION = 250   # Thunderstore's limit
PRE_RELEASE = r"-(alpha|beta|rc)\.[1-9][0-9]*"


def md5(data):
    return hashlib.md5(data).hexdigest()


def read(path):
    with open(path, "rb") as fh:
        return fh.read()


def manifest(path):
    return json.loads(read(path).decode("utf-8-sig"))


def code_versions():
    csproj = re.search(r"<Version>([^<]+)</Version>", read(os.path.join(ROOT, "BarrkUI.csproj")).decode("utf-8-sig"))
    plugin = re.search(r'PluginVersion\s*=\s*"([^"]+)"', read(os.path.join(ROOT, "Plugin.cs")).decode("utf-8-sig"))
    return (csproj.group(1) if csproj else None, plugin.group(1) if plugin else None)


def validate():
    errors, notes = [], []

    def need(ok, message):
        if not ok:
            errors.append(message)

    csproj_version, plugin_version = code_versions()
    need(csproj_version and csproj_version == plugin_version,
         f"csproj <Version> ({csproj_version}) and Plugin.PluginVersion ({plugin_version}) disagree")
    version = csproj_version
    need(re.fullmatch(r"\d+\.\d+\.\d+", plugin_version or "") is not None,
         f"Plugin.PluginVersion {plugin_version!r} must stay plain Major.Minor.Patch - the beta tag is manifest-only")

    for name in ENTRIES[1:]:
        need(os.path.isfile(os.path.join(HEX, name)), f"shared file missing: HexiumDist/{name}")

    staged = os.path.join(HEX, "plugins", "VikingOS.dll")
    staged_pdb = os.path.join(HEX, "plugins", "VikingOS.pdb")
    if os.path.isfile(staged) and os.path.isfile(staged_pdb):
        ok, msg = pdb_check(staged, staged_pdb)
        need(ok, "PDB: " + msg)
        if ok:
            notes.append(msg)
    if os.path.isfile(staged) and os.path.isfile(BUILT_DLL):
        need(md5(read(staged)) == md5(read(BUILT_DLL)),
             "HexiumDist/plugins/VikingOS.dll is not the DLL in bin/Release/net48 (stale staging copy)")

    # The patcher: the staged copy is the build, and its PDB matches it with no home path (the same rule as the plugin's).
    patcher = os.path.join(HEX, "patchers", "VikingOS.Splash.dll")
    patcher_pdb = os.path.join(HEX, "patchers", "VikingOS.Splash.pdb")
    if os.path.isfile(patcher) and os.path.isfile(patcher_pdb):
        ok, msg = pdb_check(patcher, patcher_pdb)
        need(ok, "patcher PDB: " + msg)
        if ok:
            notes.append(msg)
    if os.path.isfile(patcher) and os.path.isfile(BUILT_PATCHER):
        need(md5(read(patcher)) == md5(read(BUILT_PATCHER)),
             "HexiumDist/patchers/VikingOS.Splash.dll is not the patcher in Splash/bin (stale staging copy)")
    # The example pack: each staged file is its source in Menu/ExamplePack.
    for name in [e for e in ENTRIES if e.startswith("plugins/MenuPack-Example/")]:
        src = os.path.join(EXAMPLE_SOURCE, name.split("/")[-1])
        dst = os.path.join(HEX, name)
        if os.path.isfile(src) and os.path.isfile(dst):
            need(read(src) == read(dst), f"HexiumDist/{name} differs from Menu/ExamplePack (stale staging copy)")

    m = manifest(os.path.join(HEX, "manifest.json"))
    v = m.get("version_number") or ""
    need(m.get("name") == NAME, f"manifest name is {m.get('name')!r}, expected {NAME!r}")
    need(re.fullmatch(re.escape(version or "") + "(" + PRE_RELEASE + ")?", v) is not None,
         f"manifest version is {v!r}, expected {version} (a release) or {version}-alpha.N / -beta.N / -rc.N "
         f"(a Hexium-only pre-release; the numbers must equal the plugin version and N is a whole number from 1)")
    need(len(m.get("description", "")) <= MAX_DESCRIPTION, f"description is over {MAX_DESCRIPTION} characters")
    need(bool(m.get("dependencies")), "manifest lists no dependencies")
    need(re.fullmatch(r"[A-Za-z0-9_]+", m.get("name") or "") is not None, "name may only hold letters, digits and _")
    icon = read(os.path.join(HEX, "icon.png")) if os.path.isfile(os.path.join(HEX, "icon.png")) else b""
    need(icon[:8] == b"\x89PNG\r\n\x1a\n" and icon[16:24] == (256).to_bytes(4, "big") * 2, "icon.png must be a 256x256 PNG")
    release = re.fullmatch(r"\d+\.\d+\.\d+", v) is not None
    notes.append("RELEASE: one zip for Hexium AND Thunderstore" if release
                 else "PRE-RELEASE: Hexium only (Thunderstore takes plain Major.Minor.Patch only)")
    return version, m, release, errors, notes


def fold(manifest_path, out_path):
    # THE BUILD TIME on every entry (the owner, 2026-12-13: "The build time"), taken ONCE per fold: local time, because a zip entry's
    # DOS stamp has no zone, and the seconds rounded down to even, because it has two-second steps. A fixed 1980-01-01 stamp let an
    # update extract its new DLL with the old one's write time, and BepInEx's plugin cache trusts a cached entry while the path and
    # the write time are unchanged (BepInEx 5.4.2360 TypeLoader.cs:116, chainloader cache from Chainloader.cs:302): the new code then
    # loaded under the old cached version, dependency list and process filters. Matched to AwayFromHome's fold-package.py (42e9dcb).
    # The zip that is tested is the zip that ships: never refolded afterwards.
    t = time.localtime()
    stamp = (t.tm_year, t.tm_mon, t.tm_mday, t.tm_hour, t.tm_min, t.tm_sec - t.tm_sec % 2)
    sources = {e: (manifest_path if e == "manifest.json" else os.path.join(HEX, e)) for e in ENTRIES}
    tmp = out_path + ".tmp"

    with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED) as zf:
        for entry in ENTRIES:
            info = zipfile.ZipInfo(entry, date_time=stamp)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            zf.writestr(info, read(sources[entry]))

    with zipfile.ZipFile(tmp) as zf:
        assert zf.testzip() is None, "zip integrity check failed"
        assert zf.namelist() == ENTRIES, f"unexpected entries: {zf.namelist()}"
        for entry in ENTRIES:
            assert zf.read(entry) == read(sources[entry]), f"{entry} in the zip differs from the file on disk"
        assert all(i.date_time == stamp for i in zf.infolist()), "an entry does not carry the build time"

    os.replace(tmp, out_path)
    return stamp


def describe(path):
    with zipfile.ZipFile(path) as zf:
        m = json.loads(zf.read("manifest.json").decode("utf-8-sig"))
        dll = md5(zf.read("plugins/VikingOS.dll"))
    print(f"    {os.path.relpath(path, ROOT)}  {os.path.getsize(path):,} bytes  md5 {md5(read(path))[:12]}")
    with zipfile.ZipFile(path) as zf:
        print(f"    zip sha256 {hashlib.sha256(read(path)).hexdigest()}")
        print(f"    inner DLL sha256 {hashlib.sha256(zf.read('plugins/VikingOS.dll')).hexdigest()}")
        if "patchers/VikingOS.Splash.dll" in zf.namelist():
            print(f"    inner patcher sha256 {hashlib.sha256(zf.read('patchers/VikingOS.Splash.dll')).hexdigest()}")
        print(f"    entries {len(zf.namelist())}: {', '.join(zf.namelist())}")
        stamps = sorted({'%04d-%02d-%02d %02d:%02d:%02d' % i.date_time for i in zf.infolist()})
        print(f"    entry stamp {', '.join(stamps)} (local build time, every entry)")
    print(f"    manifest: name={m['name']}  version={m['version_number']}  dependencies={', '.join(m['dependencies'])}")
    print(f"    inner DLL md5 {dll[:12]}")


def main(argv):
    force = "--force" in argv
    out_dir = None
    if "--out-dir" in argv:
        out_dir = os.path.abspath(argv[argv.index("--out-dir") + 1])
        os.makedirs(out_dir, exist_ok=True)

    version, m, release, errors, notes = validate()
    for note in notes:
        print("note:", note)
    if errors:
        print("NOT FOLDING - fix these first:")
        for e in errors:
            print("  -", e)
        return 1

    v = m["version_number"]
    out_path = os.path.join(out_dir or HEX, f"{NAME}-v{v}.zip" if release else f"{NAME}-v{v}-hexium.zip")
    if os.path.exists(out_path) and not force:
        print(f"    {os.path.relpath(out_path, ROOT)} already exists - left alone (--force to rebuild; "
              "an uploaded version is frozen, bump the version instead)")
    else:
        fold(os.path.join(HEX, "manifest.json"), out_path)
        describe(out_path)

    if release:
        print("Upload this same zip to Hexium AND Thunderstore (Thunderstore listing: Wubarrk-VikingOS).")
    else:
        print("Pre-release: upload to Hexium only.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
