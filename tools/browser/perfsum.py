"""Sum up [LOV] perf lines in each log of a folder: the runs' mean frame times and p95s, after the first (a warm-up).
   python3 tools/browser/perfsum.py Logs/perf/<folder>"""
import re, sys, pathlib, statistics
for f in sorted(pathlib.Path(sys.argv[1]).glob("*.log")):
    rows = [(float(a), float(b)) for a, b in re.findall(r"\[LOV\] perf: \d+ frames, mean ([\d.]+) ms, median [\d.]+, p95 ([\d.]+)", f.read_text(errors="ignore"))][1:]
    if not rows: print(f"{f.stem:14s} no perf lines"); continue
    print(f"{f.stem:14s} {len(rows):2d} runs: mean {statistics.mean(r[0] for r in rows):.2f} ms (median of runs {statistics.median(r[0] for r in rows):.2f}), p95 {statistics.mean(r[1] for r in rows):.1f}")
