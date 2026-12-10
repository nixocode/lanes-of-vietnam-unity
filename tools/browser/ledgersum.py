"""The frame's ledger (PLAN §12.142) from a folder ledger.sh wrote: for each map and view, the reference run (none) and
what each switch saves against it, mean and 95th percentile. The first five-second line of a run is a warm-up and left out.
   python3 tools/browser/ledgersum.py Logs/perf/ledger-<when>"""
import re, sys, pathlib, statistics

PERF = re.compile(r"\[LOV\] perf: \d+ frames, mean ([\d.]+) ms, median [\d.]+, p95 ([\d.]+)")
HZ = re.compile(r"display ([\d.]+) Hz")

def run(folder):
    text = (folder / "console.txt").read_text(errors="ignore") if (folder / "console.txt").exists() else ""
    rows = [(float(a), float(b)) for a, b in PERF.findall(text)][1:]
    if not rows: return None
    return statistics.mean(r[0] for r in rows), statistics.mean(r[1] for r in rows), len(rows)

root = pathlib.Path(sys.argv[1])
groups = {}
for d in sorted(p for p in root.iterdir() if p.is_dir()):
    parts = d.name.split("-")
    # <map>-<view>-<switch>; a map's id may have hyphens of its own (lz-x-ray, rice-fields).
    view_at = next(i for i, p in enumerate(parts) if p in ("battle", "soldier"))
    key = ("-".join(parts[:view_at]), parts[view_at])
    groups.setdefault(key, {})["-".join(parts[view_at + 1:])] = d
# (drive.mjs prints the page's own count of the display's rate, ledger.json's eval, to drive.txt.)
hz = sorted({m for d in root.rglob("drive.txt") for m in HZ.findall(d.read_text(errors="ignore"))})
print(f"display: {', '.join(hz) + ' Hz' if hz else 'not read'}")
for (map_, view), runs in groups.items():
    ref = run(runs["none"]) if "none" in runs else None
    print(f"\n{map_}, {view} view" + (f": {ref[0]:.2f} ms mean, p95 {ref[1]:.1f} ({ref[2]} lines)" if ref else ": no reference run"))
    for sw, d in runs.items():
        if sw == "none": continue
        r = run(d)
        if r is None: print(f"  {sw:14s} no perf lines"); continue
        saved = f"saves {ref[0] - r[0]:+.2f} ms, p95 {ref[1] - r[1]:+.1f}" if ref else ""
        print(f"  {sw:14s} {r[0]:6.2f} ms, p95 {r[1]:5.1f}   {saved}")
