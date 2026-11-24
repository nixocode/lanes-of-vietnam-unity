#!/usr/bin/env python3
"""
Batch E's page (PLAN §12.80): two sets of tools/look.sh's eight shots side by side, with LookMeter's table against
TARGET.jpg and the flicker of each set.

    tools/pairs.py before after          writes captures/e/pairs.html
    tools/pairs.py before after out.html

The images are referred to, not copied: open the page from captures/e/.
"""
import html
import json
import re
import sys
from pathlib import Path

E = Path(__file__).resolve().parent.parent / "captures" / "e"


def look(label):
    p = E / label / "1-firebase.look.json"
    return json.loads(p.read_text()) if p.exists() else None


def flicker(label, name):
    p = E / label / f"flicker-{name}.txt"
    if not p.exists():
        return None
    m = re.search(r"worst pair mean \|dL\*\| ([0-9.]+)", p.read_text())
    return float(m.group(1)) if m else None


# TARGET.jpg's own numbers, as `lookmeter.py --reference` reproduces them.
TARGET = {"sky + mountains": (69.7, 11.1), "treeline": (40.2, 16.7), "far lane": (32.8, 21.8), "near lane": (31.2, 33.8)}
WHOLE = [("p2", "L* p2", 4.0), ("p50", "L* p50", 41.0), ("p98", "L* p98", 93.0), ("sd", "L* spread", 24.7),
         ("dark", "dark % (<20)", 17.8), ("light", "light % (>75)", 15.8), ("sat", "saturation", 21.4)]


def table(a, b, la, lb):
    rows = []
    if a or b:
        for name, (tl, ts) in TARGET.items():
            def band(x):
                if not x:
                    return "", ""
                bd = next((v for v in x["bands"] if v["name"] == name), None)
                return (f"{bd['lstar']:.1f}", f"{bd['sat']:.1f}") if bd else ("", "")
            al, as_ = band(a)
            bl, bs = band(b)
            rows.append(f"<tr><td>{name}</td><td>{al}</td><td>{bl}</td><td>{tl}</td><td>{as_}</td><td>{bs}</td><td>{ts}</td></tr>")
        for key, label, t in WHOLE:
            av = f"{a[key]:.1f}" if a and key in a else ""
            bv = f"{b[key]:.1f}" if b and key in b else ""
            rows.append(f"<tr><td>{label}</td><td>{av}</td><td>{bv}</td><td>{t}</td><td></td><td></td><td></td></tr>")
    return ("<table><tr><th>the usual view</th><th>L* " + html.escape(la) + "</th><th>L* " + html.escape(lb) +
            "</th><th>L* TARGET</th><th>S " + html.escape(la) + "</th><th>S " + html.escape(lb) + "</th><th>S TARGET</th></tr>" +
            "".join(rows) + "</table>")


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        sys.exit(2)
    a, b = sys.argv[1], sys.argv[2]
    out = Path(sys.argv[3]) if len(sys.argv) > 3 else E / "pairs.html"
    names = sorted({p.stem for p in (E / a).glob("[1-8]-*.png")} | {p.stem for p in (E / b).glob("[1-8]-*.png")})
    fl = " · ".join(f"{n}: {flicker(a, n) or '–'} → {flicker(b, n) or '–'}" for n in ("firebase", "rice"))
    pairs = []
    for i, n in enumerate(names, 1):
        pairs.append(f"""<section><h2>{i}. {html.escape(n.split('-', 1)[1].replace('-', ' '))}</h2>
<div class="pair"><figure><img src="{a}/{n}.png" loading="lazy"><figcaption>{html.escape(a)}</figcaption></figure>
<figure><img src="{b}/{n}.png" loading="lazy"><figcaption>{html.escape(b)}</figcaption></figure></div>
<p class="ask">Better or worse?</p></section>""")
    page = f"""<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Look pairs</title><style>
:root {{ --bg:#111410; --fg:#ddd8c4; --dim:#8f8a76; --line:#2c3128; }}
body {{ background:var(--bg); color:var(--fg); font:15px/1.45 Georgia, serif; margin:0 auto; padding:16px; max-width:2400px; }}
h1 {{ font-size:20px; letter-spacing:.08em; }} h2 {{ font-size:16px; margin:28px 0 8px; }}
.pair {{ display:grid; grid-template-columns:1fr 1fr; gap:8px; }} figure {{ margin:0; }}
img {{ width:100%; display:block; border:1px solid var(--line); cursor:zoom-in; }} figcaption, .ask {{ color:var(--dim); font-size:13px; }}
table {{ border-collapse:collapse; margin:12px 0; font-size:13px; }} td, th {{ border:1px solid var(--line); padding:3px 8px; text-align:right; }}
td:first-child, th:first-child {{ text-align:left; }}
@media (max-width:900px) {{ .pair {{ grid-template-columns:1fr; }} }}
</style></head><body>
<h1>Batch E — {html.escape(a)} against {html.escape(b)}</h1>
<p>The same eight shots, seed, tick and camera fixed (tools/look.sh). Flicker, worst pair mean |dL*| (gate ≤ 1.30): {fl}.</p>
{table(look(a), look(b), a, b)}
{''.join(pairs)}
<script>document.querySelectorAll('img').forEach(i => i.onclick = () => window.open(i.src));</script>
</body></html>"""
    out.write_text(page)
    print(out)


if __name__ == "__main__":
    main()
