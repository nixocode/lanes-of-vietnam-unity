#!/usr/bin/env python3
"""Sum a heat bench's folder (tools/browser/heat.sh, PLAN §12.168): for each scene, the Mac's mean power over the run
after its first minute, the battery's temperature at the start, the end and its most, Chrome's processor share, and the
frame lines the probe logged (mean, p95). With powermetrics, the processor's and graphics' own watts as well."""
import os, re, sys, statistics as st

def num(v):
    try: return float(v)
    except ValueError: return None

def power(path):
    rows = [l.split() for l in open(path).read().splitlines()[1:] if l.strip()]
    rows = [r for r in rows if len(r) >= 9]
    if not rows: return None
    t = [num(r[0]) for r in rows]
    late = [r for r, ti in zip(rows, t) if ti is not None and ti >= 60] or rows
    def col(rs, i): return [x for x in (num(r[i]) for r in rs) if x is not None]
    sysw = col(late, 1); temp = col(rows, 4); cpu = col(late, 7); uni = col(late, 8)
    return dict(n=len(rows), w=st.mean(sysw) / 1000 if sysw else None, wmax=max(sysw) / 1000 if sysw else None,
                t0=temp[0] / 100 if temp else None, t1=temp[-1] / 100 if temp else None, tmax=max(temp) / 100 if temp else None,
                cpu=st.mean(cpu) if cpu else None, unity=st.mean(uni) if uni else None,
                charging=rows[-1][5], therm=rows[-1][6])

def frames(folder):
    p = os.path.join(folder, 'run', 'console.txt')
    if not os.path.exists(p): return ''
    means, p95s = [], []
    for l in open(p, errors='replace'):
        m = re.search(r'\[LOV\] perf: \d+ frames, mean ([\d.]+) ms, median [\d.]+, p95 ([\d.]+)', l)
        if m: means.append(float(m.group(1))); p95s.append(float(m.group(2)))
    if len(means) > 2: means, p95s = means[1:], p95s[1:]
    return f'{st.mean(means):5.1f} {st.mean(p95s):5.1f}' if means else '    -     -'

def pm(folder):
    p = os.path.join(folder, 'powermetrics.txt')
    if not os.path.exists(p): return ''
    txt = open(p, errors='replace').read()
    c = [float(x) for x in re.findall(r'CPU Power: (\d+) mW', txt)]
    g = [float(x) for x in re.findall(r'GPU Power: (\d+) mW', txt)]
    pr = re.findall(r'pressure level: (\w+)', txt)
    return (f'  cpu {st.mean(c)/1000:4.1f} W gpu {st.mean(g)/1000:4.1f} W' if c and g else '') + (f' pressure {max(set(pr), key=pr.count)}' if pr else '')

out = sys.argv[1]
print(f'{"scene":24} {"W":>5} {"Wmax":>5} {"°C":>5} {"°Cend":>5} {"°Cmax":>5} {"chrome%":>7} {"unity%":>6}  {"ms":>5} {"p95":>5}  (on the charger, CPU speed limit %)')
for name in sorted(os.listdir(out), key=lambda n: os.path.getmtime(os.path.join(out, n))):
    f = os.path.join(out, name)
    if not os.path.isdir(f) or not os.path.exists(os.path.join(f, 'power.txt')): continue
    r = power(os.path.join(f, 'power.txt'))
    if not r: continue
    fmt = lambda v, w=5, d=1: f'{v:{w}.{d}f}' if v is not None else ' ' * (w - 2) + 'NA'
    print(f'{name:24} {fmt(r["w"])} {fmt(r["wmax"])} {fmt(r["t0"])} {fmt(r["t1"])} {fmt(r["tmax"])} {fmt(r["cpu"],7,0)} {fmt(r["unity"],6,0)}  {frames(f)}'
          f'  ({r["charging"]}, {r["therm"]}){pm(f)}')
