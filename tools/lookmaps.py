#!/usr/bin/env python3
"""
The look checklist's page (tools/lookmaps.sh): every map's frame and close-up of the men, with a man's height on the
picture under each, from the .json the capture writes beside it.

    tools/lookmaps.py base             captures/maps/base.html: one set
    tools/lookmaps.py base after       captures/maps/base-after.html: two sets side by side, a row a picture

The images are referred to, not copied: open the page from captures/maps/.
"""
import html
import json
import sys
from pathlib import Path

MAPS = Path(__file__).resolve().parent.parent / "captures" / "maps"


def shots(label):
    """(scenario id, shot) for every picture of a set, in the order lookmaps.sh took them."""
    d = MAPS / label
    if not d.is_dir():
        sys.exit(f"lookmaps.py: no set {d}")
    out = []
    for p in sorted(d.glob("*.png"), key=lambda p: p.stat().st_mtime):
        stem = p.stem
        if stem.endswith("-frame") or stem.endswith("-men"):
            sid, shot = stem.rsplit("-", 1)
            out.append((sid, shot))
    return out


def facts(label, sid, shot):
    p = MAPS / label / f"{sid}-{shot}.json"
    if not p.exists():
        return "no picture"
    j = json.loads(p.read_text())
    return (f"{j.get('menInFrame', '?')} men in frame, a man {j.get('manPixelsMedian', '?')} px tall · "
            f"{j.get('drawCalls', '?')} draws, {j.get('triangles', 0) / 1e6:.2f} M triangles")


def cell(label, sid, shot):
    img = f"{label}/{sid}-{shot}.png"
    return (f'<td><a href="{html.escape(img)}"><img src="{html.escape(img)}"></a>'
            f'<div class="f">{html.escape(label)}: {html.escape(facts(label, sid, shot))}</div></td>')


def main():
    labels = sys.argv[1:3]
    if not labels:
        sys.exit(__doc__)
    order = shots(labels[0])
    for extra in labels[1:]:
        order += [s for s in shots(extra) if s not in order]
    rows = []
    for sid, shot in order:
        what = "the frame, HUD on" if shot == "frame" else "the men, close"
        rows.append(f'<tr><th colspan="{len(labels)}">{html.escape(sid)} · {what}</th></tr>'
                    f'<tr>{"".join(cell(l, sid, shot) for l in labels)}</tr>')
    page = ("<!DOCTYPE html><meta charset=utf-8><title>look checklist: " + html.escape(" / ".join(labels)) + "</title>"
            "<style>body{background:#1b1d18;color:#ddd;font:13px system-ui;margin:16px}table{border-collapse:collapse;width:100%}"
            "th{text-align:left;padding:14px 4px 4px;font-size:15px}td{vertical-align:top;padding:4px}"
            "img{width:100%;display:block}.f{color:#aaa;padding:4px 0}</style>"
            f"<h1>Look checklist: {html.escape(' vs '.join(labels))}</h1>"
            "<p>seed 3, tick 1400 (Rice Fields 800, where the match is over by 1400), each scenario's battle view; the close-up is the field glasses on the thickest knot of men.</p>"
            f"<table>{''.join(rows)}</table>")
    out = MAPS / f"{'-'.join(labels)}.html"
    out.write_text(page)
    print(f"lookmaps.py: {out}")


if __name__ == "__main__":
    main()
