"""
What a landing zone has in place of a base's sandbags (LZ X-Ray, PLAN §12.85): the termite mounds the Americans
fought from in the Ia Drang valley, and the earth thrown up in front of a foxhole or along a dry creek bed.

    Blender -b --factory-startup --python tools/blender/landing_zone_mesh.py
    Blender -b --factory-startup --python tools/blender/landing_zone_mesh.py -- --look   # build and render, bake nothing

At X-Ray the clearing and the scrub round it were full of termite hills, some higher than a man and as big as a car,
of the red laterite clay of the highlands baked hard: they stopped rifle bullets, and the battalion's command post was
behind the largest. A foxhole was dug where a man was, and the spoil thrown in front of it. Built here by script, as
the trucks and the wire are (firebase_mesh.py's kit), on one small atlas of their own.

  termite_a      a big rounded mound, 1.5 m high and 3.2 m along: two humps grown together, lumpy, a gully down
                 one side where the rain runs
  termite_b      a smaller one, 1.1 m and 2.2 m, with a spire on its shoulder
  termite_c      the command post's, 2.3 m high and 5 m along, a cathedral of them: a broad base, three spires
  spoil_run      earth thrown up in front of a hole, 2.4 m of it, 0.35 m high: the game lays runs end to end along a
                 foxhole or a creek bed, drawn out to its length

  the clay       Poly Haven `brown_mud_02` (CC0, already in SourceArt), laid on from three sides and reddened to
                 laterite; the mounds baked hard and pale where the sun is on them, the foot darker and damp; the
                 spoil fresh, darker, and less red

Outputs, in Assets/_Project/Art/Structures/:
    landing_zone.fbx         the meshes above, each with its origin on the ground under its middle, its length along
                             Blender's x (Unity's -x); their foot sunk 0.25 m so a slope does not show under them
    landing_zone_albedo.png (512), landing_zone_normal.png, landing_zone_mask.png (256)
    landing_zone.json        each mesh's size and triangles
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector  # noqa: E402

import firebase_mesh as fm  # noqa: E402

OUT = fm.OUT
SPOIL_RUN = 2.4
SINK = 0.25          # how far each is sunk into the ground at its foot


def log(msg):
    print(f"[landing_zone] {msg}", flush=True)


def own_materials():
    fm.scanned("laterite", "polyhaven/brown_mud_02", "brown_mud_02", 0.7, (1.25, 0.78, 0.58), rough=0.92, strength=1.4)
    fm.scanned("spoil", "polyhaven/brown_mud_02", "brown_mud_02", 0.9, (0.95, 0.80, 0.66), rough=0.95, strength=1.8)


def lumps(rng, n=6):
    """A few waves round a circle and up a height: what makes a mound its own, as (amplitude, k, phase, vertical) rows."""
    return [(rng.uniform(0.04, 0.12), rng.integers(2, 8), rng.uniform(0, 2 * math.pi), rng.uniform(-4.0, 4.0)) for _ in range(n)]


def mound(k, at, length, width, height, rng, mat="laterite", rings=20, around=44, peak=2.4, spires=(), lean=0.0):
    """A mound: rings stacked from its sunk foot to its top, each an ellipse length by width at the foot narrowing as
    (1 - t^peak)^0.5, a dome rounded over at its top (steeper sided the higher peak is), the radius waved by lumps at
    several sizes and roughened, a gully cut down one side, the whole leaning a little; spires added as chimneys on its
    shoulder, (x, y, height, radius) each, rounded at their tops and grown into it."""
    x0, y0 = at
    waves = lumps(rng)
    gully = rng.uniform(0, 2 * math.pi)
    bm = bmesh.new()
    rows = []
    rough = rng.uniform(0, 2 * math.pi, size=(3,))
    for i in range(rings):
        t = i / rings
        z = -SINK + (height + SINK) * t
        shrink = max(0.0, 1 - t ** peak) ** 0.5
        ring = []
        for j in range(around):
            th = 2 * math.pi * j / around
            r = 1.0
            for a, kk, ph, v in waves:
                r += a * math.sin(kk * th + ph + v * t)
            r += 0.025 * math.sin(11 * th + rough[0] + 9 * t) + 0.02 * math.sin(17 * th + rough[1] - 13 * t) + 0.015 * math.sin(29 * th + rough[2] + 21 * t)
            d = math.atan2(math.sin(th - gully), math.cos(th - gully))
            r -= 0.12 * math.exp(-(d / 0.22) ** 2) * (0.3 + t)
            r = max(0.3, r) * shrink
            ring.append(bm.verts.new((x0 + math.cos(th) * length / 2 * r + lean * max(0.0, z), y0 + math.sin(th) * width / 2 * r, z)))
        rows.append(ring)
    top = bm.verts.new((x0 + lean * height, y0, height))
    for a, b in zip(rows, rows[1:]):
        for j in range(around):
            bm.faces.new((a[j], a[(j + 1) % around], b[(j + 1) % around], b[j]))
    for j in range(around):
        bm.faces.new((rows[-1][j], rows[-1][(j + 1) % around], top))
    k.take(bm, mat)
    for sx, sy, sh, sr in spires:
        mound(k, (x0 + sx, y0 + sy), sr * 2, sr * 1.8, sh, rng, mat, 12, 20, 1.3, lean=rng.uniform(-0.08, 0.08))


def termite_a(k):
    rng = np.random.default_rng(21)
    mound(k, (-0.45, 0.0), 2.3, 1.5, 1.5, rng, peak=2.6, lean=0.06)
    mound(k, (0.75, 0.05), 1.7, 1.25, 1.05, rng, peak=2.2, lean=-0.05)
    return k


def termite_b(k):
    rng = np.random.default_rng(23)
    mound(k, (0.0, 0.0), 2.2, 1.4, 0.95, rng, peak=2.2, spires=[(0.45, 0.1, 1.2, 0.42)])
    return k


def termite_c(k):
    rng = np.random.default_rng(25)
    mound(k, (0.0, 0.0), 5.0, 2.0, 1.4, rng, peak=2.6,
          spires=[(-1.2, 0.1, 2.3, 0.7), (0.3, -0.15, 1.9, 0.6), (1.5, 0.15, 1.65, 0.5)])
    return k


def spoil_run(k):
    """Earth thrown up along a hole: a long low ridge, lumpy along its length, its ends run down into the ground (so
    runs laid end to end overlap into one bank)."""
    rng = np.random.default_rng(27)
    bm = bmesh.new()
    n, m = 24, 9
    rows = []
    for i in range(n + 1):
        u = i / n
        x = -SPOIL_RUN / 2 - 0.15 + (SPOIL_RUN + 0.3) * u
        end = min(1.0, min(u, 1 - u) / 0.12)
        h = 0.35 * (0.8 + 0.25 * math.sin(u * 9 + 1.3) + 0.15 * math.sin(u * 23)) * end
        ring = []
        for j in range(m + 1):
            v = j / m
            y = -0.45 + 0.9 * v + 0.04 * math.sin(u * 13 + j)
            prof = max(0.0, math.sin(math.pi * v)) ** 0.8
            z = -SINK * (1 - prof) + (h + SINK * 0.0) * prof + rng.uniform(-0.015, 0.015) * prof
            ring.append(bm.verts.new((x, y, z)))
        rows.append(ring)
    for a, b in zip(rows, rows[1:]):
        for j in range(m):
            bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))
    k.take(bm, "spoil")
    return k


def weather_earth(base, smooth, ao, up, height, stain, fine):
    """Clay: baked pale where the sun is on it, packed darker in every crease, damp and dark at its foot."""
    crease = np.clip((0.65 - ao) * 1.3, 0, 0.6)[..., None]
    albedo = base * (0.86 + 0.28 * stain)
    albedo = albedo * (1 - crease) + albedo * 0.45 * crease
    bake = (up ** 1.4)[..., None] * (0.18 + 0.12 * fine)
    albedo = albedo * (1 - bake) + (albedo * 0.6 + fm.DUST * 0.55) * bake
    damp = np.clip(1 - (height + SINK) / 0.55, 0, 1)[..., None] * (0.35 + 0.3 * stain)
    albedo = albedo * (1 - damp) + (albedo * 0.55 + fm.MOSS * 0.25) * damp
    return albedo, smooth * 0.4


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = OUT
    seen = os.path.join(fm.ROOT, "Logs", "landing_zone")
    os.makedirs(seen, exist_ok=True)
    sc = fm.setup()
    fm.materials()
    own_materials()
    kits = dict(termite_a=termite_a(fm.Kit("termite_a")), termite_b=termite_b(fm.Kit("termite_b")),
                termite_c=termite_c(fm.Kit("termite_c")), spoil_run=spoil_run(fm.Kit("spoil_run")))
    objs = {n: k.object(weighted=False) for n, k in kits.items()}
    tris = {n: sum(len(p.vertices) - 2 for p in o.data.polygons) for n, o in objs.items()}
    log("triangles: " + ", ".join(f"{n} {t}" for n, t in tris.items()))

    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0.0))
    ground = bpy.context.object
    ground.name = "ground"
    gm = bpy.data.materials.new("ground")
    gm.use_nodes = True
    next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.09, 0.11, 0.05, 1)
    ground.data.materials.append(gm)

    spots = dict(termite_a=(-3.2, 0), termite_b=(0.4, 0.3), termite_c=(4.5, 2.6), spoil_run=(0.0, -2.4))
    for n, (x, y) in spots.items():
        objs[n].location = (x, y, 0)
    bpy.context.view_layer.update()
    if "--look" in argv:
        fm.look(sc, list(objs.values()), os.path.join(seen, "landing_zone.png"), (0.6, 0.8, 0.8), (3.0, -11.0, 3.6), 35)
        return

    for i, n in enumerate(objs):
        objs[n].location = (i * 8.0, 0, 0)
    bpy.context.view_layer.update()
    # (A small atlas: the mounds are a few metres of clay, a handful of pixels a metre at the lanes' distance.)
    fm.ATLAS = 1024
    fm.bake_set("landing_zone", list(objs.values()), weather_earth, out, albedo_by=2, rest_by=4)
    bpy.data.objects.remove(ground, do_unlink=True)

    lm = bpy.data.materials.new("landing_zone_baked")
    info = {}
    for n, o in objs.items():
        o.location = (0, 0, 0)
        o.data.materials.clear()
        o.data.materials.append(lm)
    bpy.context.view_layer.update()
    for n, o in objs.items():
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        info[n] = dict(length=round(max(v.x for v in bb) - min(v.x for v in bb), 3), width=round(max(v.y for v in bb) - min(v.y for v in bb), 3),
                       height=round(max(v.z for v in bb), 3), triangles=tris[n])
        log(f"{n}: {info[n]}")
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs.values())
    bpy.context.view_layer.objects.active = objs["termite_a"]
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "landing_zone.fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             bake_anim=False, mesh_smooth_type="FACE", path_mode="STRIP")
    with open(os.path.join(out, "landing_zone.json"), "w") as f:
        json.dump(dict(spoil_run=SPOIL_RUN, sink=SINK, meshes=info), f, indent=1)
        f.write("\n")
    log(f"wrote {out}/landing_zone.fbx")

    # And a look at them wearing what was baked.
    lm.use_nodes = True
    nt = lm.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    col = nt.nodes.new("ShaderNodeTexImage")
    col.image = bpy.data.images.load(os.path.join(out, "landing_zone_albedo.png"))
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    for n, (x, y) in spots.items():
        objs[n].location = (x, y, 0)
    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0.0))
    g2 = bpy.context.object
    g2.name = "ground"
    g2.data.materials.append(gm)
    fm.look(sc, list(objs.values()), os.path.join(seen, "baked_landing_zone.png"), (0.6, 0.8, 0.8), (3.0, -11.0, 3.6), 35)


if __name__ == "__main__":
    main()
