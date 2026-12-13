"""phases-for-diff.py <base> [<head>] : which tests a change needs, by the owner's rule "Only what the fix touches" (2026-12-13).

Lists the files changed between two commits (git diff --name-only base head; head defaults to the working tree), maps each through
tools/phase-map.tsv, and prints the client phases (for run-autotest.ps1 -Only), the server tests, and every file with what it
matched. A file no line matches, or a line that says FULL, means the full chain. The cheap offline steps always run and are not
printed. Exit 0 always; read the output.
"""
import fnmatch
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def rules():
    out = []
    for line in open(os.path.join(ROOT, "tools", "phase-map.tsv"), encoding="utf-8"):
        line = line.rstrip("\r\n")
        if not line or line.startswith("#") or line.startswith("pattern\t"):
            continue
        cols = line.split("\t")
        out.append((cols[0], cols[1], cols[2] if len(cols) > 2 else "-"))
    return out


def main(argv):
    if not argv:
        print(__doc__)
        return 0
    cmd = ["git", "-C", ROOT, "diff", "--name-only", argv[0]] + ([argv[1]] if len(argv) > 1 else [])
    files = [f for f in subprocess.run(cmd, capture_output=True, text=True, check=True).stdout.splitlines() if f.strip()]
    table = rules()
    phases, servers, full, report = set(), set(), [], []
    for f in files:
        hits = [(p, c, s) for p, c, s in table if fnmatch.fnmatch(f, p)]
        if not hits:
            full.append(f + " (not in the map)")
            report.append(f"  {f}: NOT IN THE MAP -> full chain")
            continue
        for p, c, s in hits:
            if c == "FULL":
                full.append(f)
            elif c != "-":
                phases.update(x for x in c.split(",") if x)
            if s != "-":
                servers.update(x for x in s.split(",") if x)
        report.append(f"  {f}: " + "; ".join(f"{p} -> {c}/{s}" for p, c, s in hits))
    print(f"{len(files)} file(s) changed between {argv[0]} and {argv[1] if len(argv) > 1 else 'the working tree'}:")
    print("\n".join(report))
    if full:
        print("FULL CHAIN: " + ", ".join(full))
    else:
        print("client phases: " + (",".join(sorted(phases)) if phases else "none") + "   (run-autotest.ps1 -Only \"" + ",".join(sorted(phases)) + "\")")
        print("server tests: " + (", ".join(sorted(servers)) if servers else "none"))
        print("plus, always: the offline steps, and one install-and-load check on the zip that ships")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
