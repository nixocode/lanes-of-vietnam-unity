"""Contact sheets of the WorldEdge captures (PLAN §12.133): per map, a row per spot, eight headings across.
   tools/.venv/bin/python tools/worldedge_sheet.py captures/worldedge/before"""
import sys, os
from PIL import Image, ImageDraw
d = sys.argv[1]
W, H = 320, 180
for mp in ["firebase", "rice-fields", "lz-x-ray", "the-dikes"]:
    rows = [("behind", [f"{h:03d}" for h in range(0, 360, 45)]), ("beyond", [f"{h:03d}" for h in range(0, 360, 45)]),
            ("west", [f"{h:03d}" for h in range(0, 360, 45)]), ("east", [f"{h:03d}" for h in range(0, 360, 45)]),
            ("behind_sights", [f"{h:03d}" for h in range(0, 360, 90)]),
            # (PLAN §12.137: out by a hamlet and a paddy field, three ways at the hip and down the sights.)
            ("", ["hamlet_0", "hamlet_1", "hamlet_2", "hamlet_sights", "paddy_0", "paddy_1", "paddy_2", "paddy_sights"])]
    out = Image.new("RGB", (W * 8, H * len(rows)), (0, 0, 0))
    dr = ImageDraw.Draw(out)
    for r, (spot, hs) in enumerate(rows):
        for c, h in enumerate(hs):
            stem = f"{spot}_{h}" if spot else h
            p = os.path.join(d, f"{mp}_{stem}.png")
            if not os.path.exists(p): continue
            out.paste(Image.open(p).resize((W, H)), (c * W, r * H))
            dr.text((c * W + 4, r * H + 4), stem.replace("_", " "), fill=(255, 255, 0))
    out.save(os.path.join(d, f"sheet_{mp}.jpg"), quality=85)
