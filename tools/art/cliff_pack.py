"""
The Razorback's limestone (PLAN §12.163): one tiling albedo and one normal map for its cliff and its fallen blocks, in
place of the face made in code (WorldDressing.Terraces.LimestoneFace, 256 texels over 8 m: 32 a metre, the blurriest
thing in the soldier's view beside the ground's 340 to 680).

    tools/.venv/bin/python tools/art/cliff_pack.py            # 1024, tiled every 3 m: 341 texels a metre

Sources, the 2K PNG downloads in SourceArt/ambientcg/ (gitignored, re-fetchable; CC0; URLs and hashes in ASSETS.md):

    Rock051   grey bedded cliff rock, the karst's limestone
    Rock057   the same kind of rock under moss: laid over Rock051 in soft patches where a wrap-around noise is high and
              in the low places of Rock051's own relief, where the wet and the moss collect

Outputs, in Assets/_Project/Resources/Rock/ (loaded by name: the dressing has no texture slot in the scene):

    cliff_limestone_albedo.png   RGB albedo (sRGB), Rock051's occlusion half multiplied in
    cliff_limestone_normal.png   tangent-space normal (OpenGL, +Y), the two blended by the same mask

Why 1024 over 3 m: the owner, 2026-12-21, "keep a balance of quality ... keep it all the same". 341 texels a metre is
the ground's verge (Ground047, 1024 over 3 m) and about the sandbags' 370; the floor grass is 640, the small plants 240
to 320, the bamboo 112.
"""
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.environ.get("LOV_SOURCE_ART") or os.path.join(ROOT, "SourceArt")
OUT = os.path.join(ROOT, "Assets", "_Project", "Resources", "Rock")
SIZE = int(sys.argv[sys.argv.index("--size") + 1]) if "--size" in sys.argv else 1024


def load(name, kind):
    p = os.path.join(SRC, "ambientcg", name, f"{name}_2K-PNG_{kind}.png")
    im = Image.open(p)
    im = im.convert("RGB") if kind in ("Color", "NormalGL") else im.convert("L")
    return np.asarray(im.resize((SIZE, SIZE), Image.LANCZOS), dtype=np.float64) / 255.0


def tiling_noise(n, seed, octaves=((2, 1.0), (3, 0.7), (5, 0.45), (8, 0.25))):
    """A noise that wraps: a sum of waves of whole periods across the tile."""
    rng = np.random.default_rng(seed)
    u = np.arange(n) / n
    x, y = np.meshgrid(u, u)
    f = np.zeros((n, n))
    for k, a in octaves:
        for _ in range(3):
            kx, ky = rng.integers(-k, k + 1, 2)
            if kx == 0 and ky == 0:
                kx = k
            f += a * np.sin(2 * np.pi * (kx * x + ky * y) + rng.uniform(0, 2 * np.pi))
    f -= f.min()
    return f / f.max()


def smoothstep(e0, e1, v):
    t = np.clip((v - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def main():
    os.makedirs(OUT, exist_ok=True)
    rock, moss = load("Rock051", "Color"), load("Rock057", "Color")
    nr, nm = load("Rock051", "NormalGL"), load("Rock057", "NormalGL")
    ao, disp = load("Rock051", "AmbientOcclusion"), load("Rock051", "Displacement")
    # Moss where the noise is high and in the rock's hollows: about a third of the face, soft-edged.
    mask = smoothstep(0.40, 0.62, tiling_noise(SIZE, 51) * 0.8 + (1 - disp) * 0.35)[..., None]
    albedo = rock * (1 - mask) + moss * mask
    albedo *= (0.5 + 0.5 * ao)[..., None]
    n = (nr * 2 - 1) * (1 - mask) + (nm * 2 - 1) * mask
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray((np.clip(albedo, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "cliff_limestone_albedo.png"))
    Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "cliff_limestone_normal.png"))
    lum = albedo @ np.array([0.2126, 0.7152, 0.0722])
    print(f"cliff_pack: {SIZE} texels, moss {float(mask.mean()):.2f} of the face, albedo (sRGB) mean {float(lum.mean()):.3f}")


if __name__ == "__main__":
    main()
