"""
Pack the ground's scanned layers into the two texture arrays the ground shader
samples (PLAN §12.10, "terrain materials: albedo measured, not guessed").

    tools/.venv/bin/python tools/art/terrain_pack.py            # 1K per layer
    tools/.venv/bin/python tools/art/terrain_pack.py --size 2048
    tools/.venv/bin/python tools/art/terrain_pack.py --near 1024   # the near detail alone (PLAN §12.127)

Sources are the 2K PNG downloads in SourceArt/ (gitignored, re-fetchable; the
URLs and hashes are in ASSETS.md). Outputs, in Assets/_Project/Art/Terrain/,
one pair per layer (slice i, name n):

    ground_<i>_<n>_albedo.png   RGB albedo (sRGB), A height
    ground_<i>_<n>_normal.png   tangent-space normal (OpenGL, +Y)
    ground_layers.json          per layer: source, scan size, tile size,
                                measured albedo — what the shader's tiling is
                                set from

Separate textures, not a texture array: Unity's crunch compression, which cuts
the download of DXT data by about two thirds, does not take arrays (it falls
back to uncompressed RGBA), and eight textures sit well inside WebGL2's sixteen
fragment texture units.

Why 1K. At this camera the nearest ground is 23 m away and a pixel there
covers ~7.7 mm across; under the field glasses (7 degrees) ~2.8 mm. A 1K layer
tiled every 2.5 m is 2.4 mm a texel, so 1K already out-resolves the screen and
2K would be four times the download for detail no pixel can show.

One step is not a straight copy: each albedo is flattened at low frequency (its
luminance divided by a wrap-around blur of itself, scales above ~1/6 of the
tile). A scan's broad bright or dark patch is what makes a tiled texture read
as tiles from a distance; the shader puts large-scale variation back as noise
in world space, where it does not repeat.
"""
import argparse
import json
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.environ.get("LOV_SOURCE_ART") or os.path.join(ROOT, "SourceArt")   # (a worktree has none of its own)
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Terrain")

# Slice order is the shader's: 0 grass floor, 1 verge, 2 track, 3 disturbed earth, 4 dry grass.
# Chosen by measured hue, chroma and albedo against TARGET.jpg's ground and by
# eye, tiled 2 x 2 (the survey is in ASSETS.md). The verge keeps half its broad
# variation on purpose: its grass clumps on dirt are the feature, not a flaw.
# scan_m is the real width the scan covers (Poly Haven's API "dimensions";
# ambientCG does not publish Ground103's, estimated from its grain against
# Ground109's 2.8 m). tile_m is how wide one repeat is laid in the world.
LAYERS = [
    dict(name="grass_floor", source="ambientcg/Grass003", scan_m=1.4, tile_m=1.6, flatten=0.8,
         diff="ambientcg/Grass003/Grass003_2K-PNG_Color.png",
         nor="ambientcg/Grass003/Grass003_2K-PNG_NormalGL.png",
         disp="ambientcg/Grass003/Grass003_2K-PNG_Displacement.png"),
    dict(name="verge", source="ambientcg/Ground047", scan_m=3.0, tile_m=3.0, flatten=0.5,
         diff="ambientcg/Ground047/Ground047_2K-PNG_Color.png",
         nor="ambientcg/Ground047/Ground047_2K-PNG_NormalGL.png",
         disp="ambientcg/Ground047/Ground047_2K-PNG_Displacement.png"),
    dict(name="track", source="ambientcg/Ground103", scan_m=2.0, tile_m=2.2, flatten=0.8,
         diff="ambientcg/Ground103/Ground103_2K-PNG_Color.png",
         nor="ambientcg/Ground103/Ground103_2K-PNG_NormalGL.png",
         disp="ambientcg/Ground103/Ground103_2K-PNG_Displacement.png"),
    dict(name="disturbed_earth", source="polyhaven/brown_mud_03", scan_m=1.3, tile_m=1.5, flatten=0.9,
         diff="polyhaven/brown_mud_03/brown_mud_03_diff_2k.png",
         nor="polyhaven/brown_mud_03/brown_mud_03_nor_gl_2k.png",
         disp="polyhaven/brown_mud_03/brown_mud_03_disp_2k.png"),
    # The field's other grass (PLAN §12.108): Grass003 alone is a lawn, one even turf, and the owner's word on the maps
    # was "too generic". Poly Haven's grass_ground (CC0, Rob Tuytel) is a rough meadow, sparse green through dried straw
    # and bare earth; the shader lays it over the grass floor in broad patches. Its scan size is not published: 2.4 m
    # from its grain against Grass003's 1.4. Flattened less than the lawn, as the verge: its blotches are the feature.
    dict(name="dry_grass", source="polyhaven/grass_ground", scan_m=2.4, tile_m=2.6, flatten=0.5,
         diff="polyhaven/grass_ground/grass_ground_diff_2k.png",
         nor="polyhaven/grass_ground/grass_ground_nor_gl_2k.png",
         disp="polyhaven/grass_ground/grass_ground_disp_2k.png"),
]


def load(path, channels):
    im = Image.open(os.path.join(SRC, path))
    a = np.asarray(im)
    if a.dtype == np.uint16 or im.mode.startswith("I"):
        a = a.astype(np.float64) / 65535.0
    else:
        a = a.astype(np.float64) / 255.0
    if a.ndim == 2:
        a = a[..., None]
    return a[..., :channels]


def to_linear(s):
    return np.where(s <= 0.04045, s / 12.92, ((s + 0.055) / 1.055) ** 2.4)


def to_srgb(l):
    l = np.clip(l, 0, 1)
    return np.where(l <= 0.0031308, l * 12.92, 1.055 * np.power(l, 1 / 2.4) - 0.055)


def wrap_blur(img, sigma):
    """Gaussian blur on a torus, so a tiling texture stays tiling."""
    h, w = img.shape
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    k = np.exp(-2 * (np.pi ** 2) * (sigma ** 2) * (fx ** 2 + fy ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(img) * k))


def resize(a, size):
    """Resample each channel in float, so linear data stays linear."""
    out = [np.asarray(Image.fromarray(a[..., c].astype(np.float32), mode="F").resize((size, size), Image.LANCZOS))
           for c in range(a.shape[2])]
    return np.stack(out, -1).astype(np.float64)


def lum(lin):
    return lin @ np.array([0.2126, 0.7152, 0.0722])


# The ground close to (PLAN §12.127): four Poly Haven scans (CC0, ASSETS.md) seen only in the soldier's view, within
# ~15 m of the camera, as a detail over the layer the ground already is there. One channel each of one texture, in the
# shader's order: R under the grass floor and the meadow (leaf litter), G the verge, B the track, A the disturbed earth.
# Each channel is the scan's luminance over its broad average, 0.5 the average (so 0.25 is half as bright, 0.75 half as
# bright again): it carries the detail and not the colour, which stays the layer's. The shader takes a height from it as
# well, for the light across it. All four laid on one tile of NEAR_TILE_M, each resampled from its own scan size to it.
NEAR_TILE_M = 2.0
NEAR = [
    dict(name="leaf_litter", source="polyhaven/forest_leaves_02", scan_m=3.0,
         diff="polyhaven/forest_leaves_02/forest_leaves_02_diffuse_2k.png"),
    dict(name="mud_leaves", source="polyhaven/brown_mud_leaves_01", scan_m=1.3,
         diff="polyhaven/brown_mud_leaves_01/brown_mud_leaves_01_diff_2k.png"),
    dict(name="muddy_tracks", source="polyhaven/muddy_tracks", scan_m=2.25,
         diff="polyhaven/muddy_tracks/muddy_tracks_diff_2k.png"),
    dict(name="forest_mud", source="polyhaven/mud_forest", scan_m=2.35,
         diff="polyhaven/mud_forest/mud_forest_diff_2k.png"),
]


def tile_to(a, scan_m, tile_m, size):
    """A tiling scan of scan_m metres laid over a tile of tile_m: repeated or cropped by whole repeats is not possible
    in general, so it is resampled (the scan's features grow or shrink by tile_m / scan_m), which keeps it tiling."""
    return resize(a, size)


def near(size):
    chans, meta = [], []
    for L in NEAR:
        lin = to_linear(load(L["diff"], 3))
        y = lum(lin)
        broad = wrap_blur(y, y.shape[0] / 8.0)
        ratio = np.clip(y / np.maximum(broad, 1e-4), 0.0, 2.0)
        r = np.clip(tile_to(ratio[..., None], L["scan_m"], NEAR_TILE_M, size)[..., 0], 0, 2)
        chans.append(r * 0.5)
        meta.append(dict(name=L["name"], source=L["source"], scan_m=L["scan_m"], scale=round(NEAR_TILE_M / L["scan_m"], 3),
                         spread=round(float(r.std()), 4)))
        print(f"[terrain] near {L['name']:13s} from {L['source']}: detail spread {r.std():.3f} of its mean, "
              f"features x{NEAR_TILE_M / L['scan_m']:.2f}")
    rgba = np.stack(chans, -1)
    Image.fromarray((np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(
        os.path.join(OUT, "ground_near_detail.png"), optimize=True)
    with open(os.path.join(OUT, "ground_near.json"), "w") as f:
        json.dump(dict(size=size, tile_m=NEAR_TILE_M, channels=meta), f, indent=1)
    print(f"[terrain] wrote ground_near_detail.png ({size}, one tile {NEAR_TILE_M} m, {NEAR_TILE_M / size * 1000:.1f} mm/texel)")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--size", type=int, default=1024)
    ap.add_argument("--near", type=int, default=0, help="pack only the near detail, at this size (1024)")
    args = ap.parse_args()
    if args.near:
        near(args.near)
        return
    size = args.size
    os.makedirs(OUT, exist_ok=True)

    meta = []
    for i, L in enumerate(LAYERS):
        lin = to_linear(load(L["diff"], 3))
        before = lum(lin)
        Y = before.mean()
        # Flatten broad patches: divide by a blur of the luminance.
        blur = wrap_blur(before, lin.shape[0] / 12.0)
        ratio = np.clip(Y / np.maximum(blur, 1e-4), 0.25, 4.0) ** L["flatten"]
        lin = lin * ratio[..., None]
        lin *= Y / lum(lin).mean()                 # keep the measured mean albedo exactly
        lin = np.clip(resize(lin, size), 0, 1)

        h = load(L["disp"], 1)[..., 0]
        lo, hi = np.percentile(h, [1, 99])
        h = np.clip((h - lo) / max(hi - lo, 1e-6), 0, 1)
        h = np.clip(resize(h[..., None], size)[..., 0], 0, 1)

        n = load(L["nor"], 3) * 2 - 1
        n = resize(n, size)
        n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)

        stem = os.path.join(OUT, f"ground_{i}_{L['name']}")
        rgba = np.concatenate([to_srgb(lin), h[..., None]], -1)
        Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(stem + "_albedo.png", optimize=True)
        Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8), "RGB").save(stem + "_normal.png", optimize=True)

        broad_before = wrap_blur(before, before.shape[0] / 12.0)
        m = dict(slice=i, name=L["name"], source=L["source"], scan_m=L["scan_m"], tile_m=L["tile_m"],
                 albedo_linear_rgb=[round(float(v), 4) for v in lin.reshape(-1, 3).mean(0)],
                 albedo_luminance=round(float(Y), 4),
                 broad_variation_before=round(float(broad_before.std() / Y), 4),
                 broad_variation_after=round(float(wrap_blur(lum(lin), size / 12.0).std() / lum(lin).mean()), 4))
        meta.append(m)
        print(f"[terrain] {i} {L['name']:16s} albedo Y {Y:.3f}  broad variation {m['broad_variation_before']:.3f} -> "
              f"{m['broad_variation_after']:.3f}  tile {L['tile_m']} m ({L['tile_m'] / size * 1000:.1f} mm/texel)")

    for stale in ("ground_albedo.png", "ground_normal.png"):          # the earlier strip layout
        for f in (stale, stale + ".meta"):
            if os.path.exists(os.path.join(OUT, f)):
                os.remove(os.path.join(OUT, f))
    with open(os.path.join(OUT, "ground_layers.json"), "w") as f:
        json.dump(dict(size=size, layers=meta), f, indent=1)
    print(f"[terrain] wrote {OUT} ({len(LAYERS)} layers at {size})")


main()
