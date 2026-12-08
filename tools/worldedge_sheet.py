"""Contact sheets of the WorldEdge captures (PLAN §12.133): per map, a row per spot, eight headings across.
   tools/.venv/bin/python tools/worldedge_sheet.py captures/worldedge/before"""
import sys, os
from PIL import Image, ImageDraw
d = sys.argv[1]
W, H = 320, 180
for mp in ["firebase", "rice-fields", "lz-x-ray", "the-dikes"]:
    rows = [("behind", [f"{h:03d}" for h in range(0, 360, 45)]), ("beyond", [f"{h:03d}" for h in range(0, 360, 45)]),
            ("west", [f"{h:03d}" for h in range(0, 360, 45)]), ("east", [f"{h:03d}" for h in range(0, 360, 45)]),
            ("behind_sights", [f"{h:03d}" for h in range(0, 360, 90)])]
    out = Image.new("RGB", (W * 8, H * len(rows)), (0, 0, 0))
    dr = ImageDraw.Draw(out)
    for r, (spot, hs) in enumerate(rows):
        for c, h in enumerate(hs):
            p = os.path.join(d, f"{mp}_{spot}_{h}.png")
            if not os.path.exists(p): continue
            out.paste(Image.open(p).resize((W, H)), (c * W, r * H))
            dr.text((c * W + 4, r * H + 4), f"{spot} {h}", fill=(255, 255, 0))
    out.save(os.path.join(d, f"sheet_{mp}.jpg"), quality=85)
