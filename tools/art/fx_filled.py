#!/usr/bin/env python3
"""Where the smoke is in each frame of fx_smoke.png's Dust and Wisp sheets, and the frame after it: FxSheets.cs's
DustFilled and WispFilled (left, bottom, right, top, percent of the frame). Run it again if fx_atlas.py changes them."""
import math
import numpy as np
from PIL import Image

A = np.array(Image.open('Assets/_Project/Art/FX/fx_smoke.png').convert('RGBA'))[:, :, 3]


def filled(x, y, n, pitch, cols, count, loops):
    f = [A[y + i // cols * pitch:, x + i % cols * pitch:][:n, :n] for i in range(count)]
    out = []
    for i in range(count):
        m = np.maximum(f[i], f[(i + 1) % count if loops else min(i + 1, count - 1)]) > 4
        ys, xs = np.where(m)
        lo = lambda v: max(0, math.floor((v.min() - 1) / n * 100))
        hi = lambda v: min(100, math.ceil((v.max() + 2) / n * 100))
        out.append((lo(xs), 100 - hi(ys), hi(xs), 100 - lo(ys)) if len(xs) else (0, 0, 100, 100))
    return ', '.join('%d,%d,%d,%d' % b for b in out)


print('WispFilled:', filled(0, 1024, 128, 128, 8, 64, True))
print('DustFilled:', filled(2, 2, 200, 204, 5, 25, False))
