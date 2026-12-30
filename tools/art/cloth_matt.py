"""The uniforms' cloth made matt: the smoothness (alpha) of the six men's masks taken down to MATT where the cloth mask says
uniform (alpha 1; webbing and hat cloth are 0.6 and already as dull, skin and steel 0 and left alone).

At 0.30 the cloth mirrored the sky at a grazing angle more brightly than it was lit there itself, so the shaded underside of
an arm had a blue edge that looked like a gap in the sleeve (the owner's picture, 2026-12-25, PLAN §12.191). Turning the
material's reflections off does not cure it: URP then uses one flat sky colour in their place.

Run after soldier_rig.py, hair.py or webbing_fit.py have written the masks; running it twice changes nothing.

    python3 tools/art/cloth_matt.py
"""
import os
import numpy as np
from PIL import Image

MATT = 13           # of 255: a washed cotton's, 0.05
UNIFORM = 230       # the cloth mask's alpha from which it is uniform
HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Project", "Art", "Soldiers3D")

for side in ("us", "vc"):
    for man in "abc":
        name = f"soldier_{side}_{man}"
        path = os.path.join(HERE, f"{name}_mask.png")
        mask = np.array(Image.open(path).convert("RGBA"))
        cloth = Image.open(os.path.join(HERE, f"{name}_cloth.png")).convert("RGBA").getchannel("A")
        if cloth.size != (mask.shape[1], mask.shape[0]): cloth = cloth.resize((mask.shape[1], mask.shape[0]), Image.BILINEAR)
        on = (np.array(cloth) >= UNIFORM) & (mask[..., 3] > MATT)
        if on.any():
            print(f"[LOV] {name}: {on.mean():.0%} of the atlas made matt, from {np.median(mask[..., 3][on]) / 255:.2f} to {MATT / 255:.2f}")
            mask[..., 3][on] = MATT
            Image.fromarray(mask).save(path, optimize=True)
        else:
            print(f"[LOV] {name}: matt already")
