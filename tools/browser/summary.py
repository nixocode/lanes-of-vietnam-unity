#!/usr/bin/env python3
"""Batch D's numbers as a table (PLAN §12.80): one row for each part of each stress match in a run of tools/browser/perf.sh.

    python3 tools/browser/summary.py Logs/perf/<when>            the run's table
    python3 tools/browser/summary.py Logs/perf/<a> Logs/perf/<b>  two runs side by side (the day before, and today)

Read from the [LOV] stress lines each run's console.txt keeps (PerfProbe.Measure).
"""
import os
import re
import sys

PART = re.compile(r"\[LOV\] stress: (?P<name>[^:]+): (?P<n>\d+) frames, mean (?P<mean>[\d.]+), p95 (?P<p95>[\d.]+), "
                  r"p99 (?P<p99>[\d.]+), max (?P<max>\d+) ms; over 33 ms (?P<o33>\d+), over 50 ms (?P<o50>\d+)"
                  r"(?:; shader programs built (?P<prog>\d+))?")
DONE = re.compile(r"\[LOV\] stress: done: (?P<n>\d+) frames, p50 (?P<p50>[\d.]+), p95 (?P<p95>[\d.]+), p99 (?P<p99>[\d.]+), "
                  r"max (?P<max>\d+) ms; over 33 ms (?P<o33>\d+), over 50 ms (?P<o50>\d+)")
CARD = re.compile(r"under the card (\d+) frames, the longest (\d+) ms")
READY = re.compile(r"\[LOV\] ready: the game shown ([\d.]+) s")
WARM = re.compile(r"\[LOV\] warm-up: .*?(\d+) ms; (\d+) shader programs built")


def read(run):
    """{machine: (parts, done, extras)} for a run's folder."""
    out = {}
    for sub in sorted(os.listdir(run)):
        path = os.path.join(run, sub, "console.txt")
        if not os.path.isfile(path):
            continue
        parts, done, extras = [], None, {}
        for line in open(path, encoding="utf-8", errors="replace"):
            m = PART.search(line)
            if m and m.group("name") != "done":
                card = CARD.search(line)
                parts.append((m.group("name"), m.groupdict(), card.groups() if card else None))
            m = DONE.search(line)
            if m:
                done = m.groupdict()
            m = READY.search(line)
            if m:
                extras["ready"] = m.group(1)
            m = WARM.search(line)
            if m:
                extras["warm-up"] = f"{m.group(1)} ms, {m.group(2)} programs"
        out[sub] = (parts, done, extras)
    return out


def table(run):
    for machine, (parts, done, extras) in read(run).items():
        print(f"== {machine}" + "".join(f"; {k} {v}" for k, v in extras.items()))
        if not parts:
            continue
        print(f"  {'part':44} {'mean':>5} {'p95':>5} {'p99':>5} {'max':>5} {'>33':>4} {'>50':>4} {'prog':>4}  card")
        for name, g, card in parts:
            print(f"  {name[:44]:44} {g['mean']:>5} {g['p95']:>5} {g['p99']:>5} {g['max']:>5} {g['o33']:>4} {g['o50']:>4} "
                  f"{g['prog'] or '-':>4}  {f'{card[0]} frames, longest {card[1]} ms' if card else ''}")
        if done:
            print(f"  {'THE WHOLE MATCH':44} {'':>5} {done['p95']:>5} {done['p99']:>5} {done['max']:>5} {done['o33']:>4} {done['o50']:>4}"
                  f"        p50 {done['p50']}, {done['n']} frames")


def compare(a, b):
    ra, rb = read(a), read(b)
    for machine in sorted(set(ra) | set(rb)):
        print(f"== {machine}: {os.path.basename(a.rstrip('/'))} -> {os.path.basename(b.rstrip('/'))} (max ms, p99, frames over 50 ms)")
        pa = {n: g for n, g, _ in ra.get(machine, ([], None, {}))[0]}
        pb = {n: g for n, g, _ in rb.get(machine, ([], None, {}))[0]}
        for name in list(pa) + [n for n in pb if n not in pa]:
            x, y = pa.get(name), pb.get(name)
            fx = f"{x['max']:>4} {x['p99']:>5} {x['o50']:>3}" if x else f"{'':>14}"
            fy = f"{y['max']:>4} {y['p99']:>5} {y['o50']:>3}" if y else f"{'':>14}"
            print(f"  {name[:44]:44} {fx}  ->  {fy}")


if __name__ == "__main__":
    if len(sys.argv) == 2:
        table(sys.argv[1])
    elif len(sys.argv) == 3:
        compare(sys.argv[1], sys.argv[2])
    else:
        print(__doc__)
        sys.exit(2)
