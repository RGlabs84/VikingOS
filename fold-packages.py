#!/usr/bin/env python3
"""Fold the VikingOS release packages: one for Hexium, one for Thunderstore.

WHY THERE ARE TWO PACKAGES (decided with the user, 2026-10-11)
  * Hexium accepts a pre-release version string, so its manifest says "0.10.0-beta.1" (or "0.10.0-rc.1" for a
    release candidate, 2026-10-11: "target 0.10.rc1"). The number after the tag is required; it counts the
    Hexium submissions of one release at that stage (beta.1, beta.2, ..., rc.1, rc.2, ...), and "rc" sorts after
    "beta", so semver puts rc.1 above every beta. Thunderstore accepts only Major.Minor.Patch, so its manifest
    must NEVER carry a "-beta" or "-rc" suffix.
  * The plugin's own version (Plugin.PluginVersion: what BepInEx and the version handshake see) stays plain
    Major.Minor.Patch, "0.10.0". The pre-release tag lives in the Hexium manifest only.
  * The Hexium listing is named "VikingOS" (the beta status lives in the README and the version suffix).
    The Thunderstore listing stays "VikingOS_BETA": a published package's name is its identity and cannot
    be changed, and renaming would be a second listing.
  * Everything else (README, CHANGELOG, LICENSE, icon, the DLL) is shared and read from HexiumDist/.

LAYOUT
    HexiumDist/manifest.json         the Hexium manifest      -> HexiumDist/VikingOS-v<ver>-<beta|rc>.N-hexium.zip
    ThunderstoreDist/manifest.json   the Thunderstore manifest -> ThunderstoreDist/VikingOS-v<ver>-thunderstore.zip
    HexiumDist/{README,CHANGELOG,LICENSE}.md, icon.png, plugins/VikingOS.dll   shared by both

USAGE
    python3 fold-packages.py                     build whichever zips do not exist yet, verify them
    python3 fold-packages.py --only hexium       just one store (--only thunderstore)
    python3 fold-packages.py --out-dir DIR       write to DIR instead (trial builds; nothing in the repo moves)
    python3 fold-packages.py --force             rebuild a zip that exists

A zip that exists is left alone unless --force: an uploaded version is frozen, and re-folding it under the
same version number is how two different files end up carrying one name. Change anything that ships and
bump the version instead.

The fold is deterministic (fixed timestamps and attributes), so the same inputs give the same bytes; the
0.10.0 Thunderstore package was checked against the live download that way.
"""
import hashlib
import json
import os
import re
import sys
import zipfile

ROOT = os.path.dirname(os.path.abspath(__file__))
HEX = os.path.join(ROOT, "HexiumDist")
TS = os.path.join(ROOT, "ThunderstoreDist")
BUILT_DLL = os.path.join(ROOT, "bin", "Release", "net48", "VikingOS.dll")

ENTRIES = ["manifest.json", "README.md", "CHANGELOG.md", "LICENSE.md", "icon.png", "plugins/VikingOS.dll"]
HEXIUM_NAME = "VikingOS"
THUNDERSTORE_NAME = "VikingOS_BETA"
MAX_DESCRIPTION = 250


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


def validate(stores):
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
    if os.path.isfile(staged) and os.path.isfile(BUILT_DLL):
        need(md5(read(staged)) == md5(read(BUILT_DLL)),
             "HexiumDist/plugins/VikingOS.dll is not the DLL in bin/Release/net48 (stale staging copy)")

    manifests = {}
    if "hexium" in stores:
        m = manifests["hexium"] = manifest(os.path.join(HEX, "manifest.json"))
        need(m.get("name") == HEXIUM_NAME, f"Hexium manifest name is {m.get('name')!r}, expected {HEXIUM_NAME!r}")
        need(re.fullmatch(re.escape(version or "") + r"-(beta|rc)\.[1-9][0-9]*", m.get("version_number") or "") is not None,
             f"Hexium manifest version is {m.get('version_number')!r}, expected {version}-beta.N or {version}-rc.N: the "
             f"numbers before the tag must equal the plugin version ({version}) and N is a whole number from 1 "
             f"({version}-rc.1, not {version}-rc and not {version}-rc1)")
    if "thunderstore" in stores:
        m = manifests["thunderstore"] = manifest(os.path.join(TS, "manifest.json"))
        need(m.get("name") == THUNDERSTORE_NAME,
             f"Thunderstore manifest name is {m.get('name')!r}, expected {THUNDERSTORE_NAME!r}")
        need(re.fullmatch(r"\d+\.\d+\.\d+", m.get("version_number") or "") is not None,
             f"Thunderstore manifest version {m.get('version_number')!r} must be plain Major.Minor.Patch - "
             "no '-beta': only Hexium accepts a suffix")
        need(m.get("version_number") == version,
             f"Thunderstore manifest version is {m.get('version_number')!r}, expected {version!r}")

    for store, m in manifests.items():
        need(len(m.get("description", "")) <= MAX_DESCRIPTION, f"{store} description is over {MAX_DESCRIPTION} characters")
        need(bool(m.get("dependencies")), f"{store} manifest lists no dependencies")

    if len(manifests) == 2:
        a, b = manifests["hexium"], manifests["thunderstore"]
        need(a.get("description") == b.get("description"), "the two manifests carry different descriptions")
        if a.get("dependencies") != b.get("dependencies"):
            notes.append("the two manifests list different dependencies (fine only while Thunderstore is an "
                         "already-published version)")

    return version, manifests, errors, notes


def fold(manifest_path, out_path):
    sources = {e: (manifest_path if e == "manifest.json" else os.path.join(HEX, e)) for e in ENTRIES}
    tmp = out_path + ".tmp"

    with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED) as zf:
        for entry in ENTRIES:
            info = zipfile.ZipInfo(entry, date_time=(1980, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            zf.writestr(info, read(sources[entry]))

    with zipfile.ZipFile(tmp) as zf:
        assert zf.testzip() is None, "zip integrity check failed"
        assert zf.namelist() == ENTRIES, f"unexpected entries: {zf.namelist()}"
        for entry in ENTRIES:
            assert zf.read(entry) == read(sources[entry]), f"{entry} in the zip differs from the file on disk"

    os.replace(tmp, out_path)


def describe(path):
    with zipfile.ZipFile(path) as zf:
        m = json.loads(zf.read("manifest.json").decode("utf-8-sig"))
        dll = md5(zf.read("plugins/VikingOS.dll"))
    print(f"    {os.path.relpath(path, ROOT)}  {os.path.getsize(path):,} bytes  md5 {md5(read(path))[:12]}")
    print(f"    manifest: name={m['name']}  version={m['version_number']}  dependencies={', '.join(m['dependencies'])}")
    print(f"    inner DLL md5 {dll[:12]}")


def main(argv):
    force = "--force" in argv
    stores = ["hexium", "thunderstore"]
    out_dir = None

    if "--only" in argv:
        stores = [argv[argv.index("--only") + 1]]
    if "--out-dir" in argv:
        out_dir = os.path.abspath(argv[argv.index("--out-dir") + 1])
        os.makedirs(out_dir, exist_ok=True)

    if any(s not in ("hexium", "thunderstore") for s in stores):
        print("--only takes 'hexium' or 'thunderstore'")
        return 2

    version, manifests, errors, notes = validate(stores)
    for note in notes:
        print("note:", note)
    if errors:
        print("NOT FOLDING - fix these first:")
        for e in errors:
            print("  -", e)
        return 1

    plan = {
        "hexium": (os.path.join(HEX, "manifest.json"),
                   os.path.join(out_dir or HEX, f"VikingOS-v{manifests['hexium']['version_number']}-hexium.zip")
                   if "hexium" in manifests else None),
        "thunderstore": (os.path.join(TS, "manifest.json"),
                         os.path.join(out_dir or TS, f"VikingOS-v{manifests['thunderstore']['version_number']}-thunderstore.zip")
                         if "thunderstore" in manifests else None),
    }

    for store in stores:
        manifest_path, out_path = plan[store]
        print(f"{store}:")
        if os.path.exists(out_path) and not force:
            print(f"    {os.path.relpath(out_path, ROOT)} already exists - left alone (--force to rebuild; "
                  "an uploaded version is frozen, bump the version instead)")
            continue
        fold(manifest_path, out_path)
        describe(out_path)

    print("Upload the -hexium zip to Hexium and the -thunderstore zip to Thunderstore. Never the other way round.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
