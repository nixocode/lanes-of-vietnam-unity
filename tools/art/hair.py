"""The soldiers' hair, given the look of hair (PLAN §12.143).

Each body's hair was baked (tools/blender/soldier_rig.py) as one flat colour, as smooth as
the helmet: under the helmet the back of a man's head read as a shiny dark cap, its
hairline the stair steps of the low scalp's triangles against his skin. This gives the
hair's island in the albedo a short crop's grain, a hairline that thins into the skin over
its last texels, and takes its shine off in the mask (alpha: smoothness).

    tools/unity.sh -executeMethod LanesOfVietnam.Tools.SoldierPreview.HairFade \
        -lovHair "us_a:1208,1340;us_b:707,1036:dark;us_c:1111,1460;vc_a:794,954;vc_b:80,962;vc_c:67,1196"
    /usr/bin/python3 tools/art/hair.py            # every body; or name them: us_a vc_b

The island is the connected run of the hair's flat colour around one texel of it, found by
pointing at the back of each man's head in RenderHeads' kneel_rear34 view
(SoldierPreview.Pick, 2026-12-11). Run it on the maps as baked: a second run finds no flat
colour at the seed and leaves the map alone. (scipy: /usr/bin/python3 on the Mac has it.)
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
PROJ = os.path.dirname(os.path.dirname(HERE))
ART = os.path.join(PROJ, "Assets/_Project/Art/Soldiers3D")
CAP = os.path.join(PROJ, "captures/heads")
BODIES = ["us_a", "us_b", "us_c", "vc_a", "vc_b", "vc_c"]

FADE = 28.0        # millimetres over which the hairline thins into the skin
SHINE = 30         # the hair's smoothness (mask alpha, of 255): a crop's dull sheen
GRAIN = 0.16       # how far a texel's brightness wanders from the hair's colour


# One texel of each body's hair (x, y from the top of the 2048 albedo), from SoldierPreview.Pick.
# (us_a: moved on 2026-12-24. The vest rebuild, 1e43f53, gave him new maps and put his flat hair back.)
SEEDS = {"us_a": (83, 888), "us_b": (707, 1036), "us_c": (1111, 1460),
         "vc_a": (794, 954), "vc_b": (80, 962), "vc_c": (67, 1196)}


def island(alb, seed):
    """The hair's island: the connected run of the seed texel's flat colour."""
    x, y = seed
    flat = alb[y, x].copy()
    near = np.abs(alb - flat).max(axis=2) < 0.02
    lab, _ = ndimage.label(near)
    if lab[y, x] == 0:
        return None, flat
    return lab == lab[y, x], flat


def grain(shape, seed):
    """A short crop's grain: fine noise drawn out along one way, a little coarser noise over it."""
    rng = np.random.default_rng(seed)
    fine = ndimage.gaussian_filter(rng.standard_normal(shape), (2.2, 0.6))
    coarse = ndimage.gaussian_filter(rng.standard_normal(shape), 6)
    g = fine / (fine.std() + 1e-6) * 0.8 + coarse / (coarse.std() + 1e-6) * 0.45
    return np.clip(g, -2.5, 2.5)


def run(body):
    alb_path = os.path.join(ART, f"soldier_{body}_albedo.png")
    mask_path = os.path.join(ART, f"soldier_{body}_mask.png")
    alb = np.asarray(Image.open(alb_path).convert("RGB")).astype(np.float64) / 255
    msk = np.asarray(Image.open(mask_path).convert("RGBA")).copy()
    isl, flat = island(alb, SEEDS[body])
    if isl is None or isl.sum() < 2000:
        print(f"{body}: no flat hair at {SEEDS[body]} (already done?)"); return
    # (His skin's tone: the mean of the head's skin corners, SoldierPreview.HairFade.)
    skin = np.array([float(x) for x in open(os.path.join(CAP, f"{body}_skin.txt")).read().split()])
    # How far each texel is from his skin over the head (SoldierPreview.HairFade, millimetres): the hairline thins
    # over its first FADE mm, across triangles, so the scalp's stair steps blur into a faded crop.
    fade = np.asarray(Image.open(os.path.join(CAP, f"{body}_hairfade.png")).convert("RGBA")).astype(np.float64)
    known = fade[..., 3] == 255
    d = np.where(known, fade[..., 0], 255.0)
    # (Texels of the island no hair triangle reaches: the nearest known distance.)
    if (~known & isl).any():
        idx = ndimage.distance_transform_edt(~known, return_distances=False, return_indices=True)
        d = d[idx[0], idx[1]]
    w = np.clip(d / FADE, 0, 1) ** 0.8
    g = grain(isl.shape, sum(body.encode()) * 7919)
    hair = flat[None, None, :] * (1 + GRAIN * g)[..., None]
    if skin is not None:
        # (The thinning hairline: the skin through it, darkened as a shadow under short hair is.)
        thin = skin * 0.72
        new = thin[None, None, :] * (1 - w[..., None]) + hair * w[..., None]
    else:
        new = hair
    out = alb.copy()
    out[isl] = np.clip(new[isl], 0, 1)
    msk[..., 3][isl] = SHINE
    Image.fromarray((out * 255 + 0.5).astype(np.uint8)).save(alb_path)
    Image.fromarray(msk).save(mask_path)
    print(f"{body}: hair island {int(isl.sum())} texels, flat colour {np.round(flat, 3).tolist()}, "
          f"skin {None if skin is None else np.round(skin, 3).tolist()}")


if __name__ == "__main__":
    for b in sys.argv[1:] or BODIES:
        run(b)
