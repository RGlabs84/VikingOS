"""check_patch_list.py [repo]: every class with a class-level [HarmonyPatch] is in Plugin.cs's patch lists (PatchTypes / UiPatchTypes).
VikingOS applies its patches from those two lists, not by scanning the assembly: a patch class left out is never applied, with no error.
Found 2026-12-13 by the first example-scene run (20261213-203306): the four menu-pack patches were missing, and the scene never built.
Prints one PASS/FAIL line per class and a count; exit 1 on any FAIL. Run: python -I tools/check_patch_list.py
"""
import re, os, sys
root = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
plugin = open(os.path.join(root, 'Plugin.cs'), encoding='utf-8-sig').read()
listed = set(re.findall(r'typeof\(([\w.]+)\)', plugin[plugin.index('PatchTypes'):plugin.index('public static Plugin Instance')]))
found = []
for dp, dn, fn in os.walk(root):
    if any(x in dp for x in ('\\tools', '/tools', '\\obj', '/obj', 'Splash', 'compat-against', 'HELPER', '\\bin', '/bin')): continue
    for f in fn:
        if not f.endswith('.cs'): continue
        src = open(os.path.join(dp, f), encoding='utf-8-sig').read()
        # a class directly preceded by [HarmonyPatch...] attributes (class-level patch)
        for m in re.finditer(r'((?:\[\s*Harmony\w*[^\]]*\]\s*)+)(?:(?:public|internal|private|static|sealed|partial)\s+)*class\s+(\w+)', src):
            if 'HarmonyPatch' not in m.group(1): continue
            found.append((f, m.group(2)))
ok = 0
for f, cls in found:
    hit = any(l.split('.')[-1] == cls for l in listed)
    print(('PASS' if hit else 'FAIL') + f'  {f}: [HarmonyPatch] class {cls} is in Plugin.cs\'s patch lists')
    ok += hit
print(f'patch-list check: {ok} of {len(found)} listed -> ' + ('PASS' if ok == len(found) else 'FAIL'))
sys.exit(0 if ok == len(found) else 1)
