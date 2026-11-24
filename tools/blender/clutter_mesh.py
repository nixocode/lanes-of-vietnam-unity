"""
What a firebase has lying about it, and the wire in front of it (PLAN §12.46 nos. 11 and 12, §12.83): the stores
stacked by the trucks and round the tower's foot, and the concertina coil in place of the grey hoops.

    Blender -b --factory-startup --python tools/blender/clutter_mesh.py
    Blender -b --factory-startup --python tools/blender/clutter_mesh.py -- --look   # build and render, bake nothing

Each is built to its real measurements with firebase_mesh.py's kit, and painted, baked and weathered as the trucks
are, on one atlas of its own, so that the game merges every one of them into one mesh and draws them at once.

  clutter_cans        M2A1 ammunition cans (.50 calibre, 30.5 x 15.5 x 19 cm), olive drab, their lids latched and
                      their handles folded down: six on the ground and three on them, one turned
  clutter_crates      wooden ammunition crates (56 x 40 x 30 cm), stained olive, their battens and rope handles:
                      three side by side, two on them, one knocked askew, and one on its own on the ground
  clutter_jerrycans   jerrycans (34.5 x 16.5 x 47 cm) with their three handles, the cross pressed in each side and the
                      spout's cap: three standing and one lying
  clutter_drums       55-gallon drums (58.5 cm across, 88 high) with their rolling hoops: two standing, one on its side
  wire_coil           concertina, a run of 4.8 m of it: two coils of barbed wire 0.9 m across, wound opposite ways and
                      clipped where they cross, which is what makes the diamonds, barbed along their length, held
                      down by a steel picket at each end. The game stretches or squeezes a run to the length it needs,
                      as concertina is
  wire_coil_short     the same, 2.4 m, for a broken run

Outputs, in Assets/_Project/Art/Structures/:
    clutter.fbx          the meshes above, each with its origin on the ground under its middle, its length along
                         Blender's x (Unity's -x)
    clutter_albedo.png (1024), clutter_normal.png, clutter_mask.png (512)
    clutter.json         each mesh's size and triangles
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
import mathutils  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector  # noqa: E402

import firebase_mesh as fm  # noqa: E402

OUT = fm.OUT
WIRE_RUN, WIRE_SHORT = 4.8, 2.4
COIL = 0.45          # the coil's radius (m): 0.9 m across, as issued
PITCH = 0.22         # one loop to the next along the run, stretched
WIRE = 0.011         # the wire's radius, with its tape (a pixel and a half across at the lanes' distance)


def log(msg):
    print(f"[clutter] {msg}", flush=True)


def own_materials():
    fm.painted("od_can", (0.066, 0.072, 0.040), 0.55)
    fm.painted("od_drum", (0.060, 0.066, 0.038), 0.6)
    fm.painted("black_drum", (0.030, 0.030, 0.028), 0.55)
    fm.painted("od_jerry", (0.070, 0.074, 0.042), 0.5)
    fm.flat("rope", (0.30, 0.25, 0.16), 0.95)
    fm.painted("wire", (0.15, 0.145, 0.13), 0.55, chips=True)      # galvanised gone dull, rusting where it was cut
    fm.painted("picket", (0.055, 0.060, 0.035), 0.6)


# --- the stores ----------------------------------------------------------------------------------------

def can(k, at, yaw=0.0):
    """An M2A1 can: its body, the lid's lip round the top, the latch at one end, the handle folded on the lid."""
    x, y, z = at
    L, W, H = 0.305, 0.155, 0.19
    m = mathutils.Matrix.Translation((x, y, z)) @ mathutils.Matrix.Rotation(yaw, 4, "Z")

    def box(lo, hi, mat="od_can", bevel=0.006):
        lo, hi = Vector(lo), Vector(hi)
        corners = [m @ Vector((a, b, c)) for a in (lo.x, hi.x) for b in (lo.y, hi.y) for c in (lo.z, hi.z)]
        if abs(yaw) < 1e-6:
            k.box(tuple(min(v[i] for v in corners) for i in range(3)), tuple(max(v[i] for v in corners) for i in range(3)), mat, bevel, 1)
        else:
            mid = (lo + hi) / 2
            w = m @ mid
            k.box(tuple(w - (hi - lo) / 2), tuple(w + (hi - lo) / 2), mat, bevel, 1, rot=(0, 0, yaw))
    box((-L / 2, -W / 2, 0), (L / 2, W / 2, H - 0.025))
    box((-L / 2 - 0.004, -W / 2 - 0.004, H - 0.03), (L / 2 + 0.004, W / 2 + 0.004, H))            # the lid
    box((L / 2, -0.03, H - 0.07), (L / 2 + 0.018, 0.03, H - 0.01), "steel", 0.003)                 # the latch
    box((-0.07, -0.012, H), (0.07, 0.012, H + 0.012), "steel", 0.004)                              # the handle, folded


def cans(k):
    rng = np.random.default_rng(3)
    for i in range(3):
        for j in range(2):
            can(k, (-0.34 + i * 0.315 + rng.uniform(-0.01, 0.01), -0.085 + j * 0.165, 0), rng.uniform(-0.03, 0.03))
    for i in range(2):
        can(k, (-0.17 + i * 0.32, 0.0 + rng.uniform(-0.03, 0.03), 0.19), rng.uniform(-0.06, 0.06))
    can(k, (0.62, 0.15, 0), 1.2)
    return k


def crate(k, at, yaw=0.0, size=(0.56, 0.40, 0.30)):
    """A wooden ammunition crate: its box, two battens round it, a rope handle at each end."""
    L, W, H = size
    x, y, z = at
    piv = (x, y, z + H / 2)
    rot = (0, 0, yaw)
    k.box((x - L / 2, y - W / 2, z), (x + L / 2, y + W / 2, z + H), "crate", 0.008, 1, rot=rot, pivot=piv)
    for e in (-0.32, 0.32):
        ex = x + e * L
        k.box((ex - 0.028, y - W / 2 - 0.008, z - 0.002), (ex + 0.028, y + W / 2 + 0.008, z + H + 0.008), "crate", 0.004, 1, rot=rot, pivot=piv)
    c, s = math.cos(yaw), math.sin(yaw)
    for end in (-1, 1):
        # (A loop of rope through two holes in the end, hanging.)
        ox = end * (L / 2 + 0.012)
        pts = []
        for t in np.linspace(0, math.pi, 7):
            ly, lz = 0.06 * math.cos(t), H * 0.62 - 0.045 * math.sin(t)
            pts.append((x + ox * c - ly * s, y + ox * s + ly * c, z + lz))
        k.tube(pts, 0.008, "rope", 5)


def crates(k):
    rng = np.random.default_rng(5)
    for i in range(3):
        crate(k, (-0.62 + i * 0.6, rng.uniform(-0.03, 0.03), 0), rng.uniform(-0.04, 0.04))
    crate(k, (-0.32, 0.02, 0.30), rng.uniform(-0.05, 0.05))
    crate(k, (0.30, -0.04, 0.30), 0.35)
    crate(k, (1.05, 0.55, 0), 1.35, (0.75, 0.40, 0.25))
    return k


def jerrycan(k, at, yaw=0.0, lying=False):
    """A jerrycan: its body, the cross pressed into each side, three handles across the top, the spout's cap."""
    L, W, H = 0.345, 0.165, 0.47
    x, y, z = at
    if lying:
        # On its side: its height along the ground, its width up.
        k.box((x - H / 2, y - L / 2, z), (x + H / 2, y + L / 2, z + W), "od_jerry", 0.02, 2, rot=(0, 0, yaw), pivot=(x, y, z))
        k.cyl((x + H / 2, y - L / 2 + 0.06, z + W / 2), (x + H / 2 + 0.035, y - L / 2 + 0.06, z + W / 2), 0.026, "od_jerry", 10)
        return
    rot, piv = (0, 0, yaw), (x, y, z + H / 2)
    k.box((x - L / 2, y - W / 2, z), (x + L / 2, y + W / 2, z + H - 0.04), "od_jerry", 0.02, 2, rot=rot, pivot=piv)
    k.box((x - L / 2 + 0.01, y - W / 2 + 0.01, z + H - 0.06), (x + L / 2 - 0.01, y + W / 2 - 0.01, z + H - 0.03), "od_jerry", 0.012, 1, rot=rot, pivot=piv)
    # The cross on each face, a raised bead from corner to corner.
    for side in (-1, 1):
        for a in (1, -1):
            k.box((x - 0.17, y + side * (W / 2) - 0.004, z + H * 0.45 - 0.008), (x + 0.17, y + side * (W / 2) + 0.004, z + H * 0.45 + 0.008),
                  "od_jerry", 0.003, 1, rot=(0, a * math.atan2(H * 0.72, 0.30), yaw), pivot=(x, y, z + H * 0.45))
    c, s = math.cos(yaw), math.sin(yaw)
    for hx in (-0.09, 0.0, 0.09):
        p = lambda lx, lz: (x + lx * c, y + lx * s, z + lz)   # noqa: E731
        k.tube([p(hx - 0.012, H - 0.03), p(hx - 0.012, H + 0.03), p(hx + 0.012, H + 0.03), p(hx + 0.012, H - 0.03)], 0.006, "od_jerry", 5)
    sx, sy = x + 0.13 * c, y + 0.13 * s
    k.cyl((sx, sy, z + H - 0.03), (sx, sy, z + H + 0.025), 0.026, "od_jerry", 10)


def jerrycans(k):
    for i, yaw in enumerate((0.03, -0.05, 0.08)):
        jerrycan(k, (-0.40 + i * 0.37, 0, 0), yaw)
    jerrycan(k, (0.32, 0.42, 0), 0.4, lying=True)
    return k


def drum(k, at, lying=False, mat="od_drum"):
    r, h = 0.2925, 0.88
    x, y, z = at
    if lying:
        a, axis = Vector((x - h / 2, y, z + r)), (1, 0, 0)
    else:
        a, axis = Vector((x, y, z)), (0, 0, 1)
    prof = [(0.0, r - 0.012), (0.006, r + 0.004), (0.02, r), (h - 0.02, r), (h - 0.006, r + 0.004), (h, r - 0.012)]
    k.lathe(prof, a, axis, mat, 24)
    for t in (h * 0.33, h * 0.67):
        k.lathe([(-0.012, r), (0.0, r + 0.012), (0.012, r)], a + Vector(axis) * t, axis, mat, 24)
    # The bung on its head.
    top = a + Vector(axis) * h
    off = Vector((0.17, 0, 0)) if not lying else Vector((0, 0.17, 0))
    k.cyl(top + off, top + off + Vector(axis) * 0.012, 0.03, "steel", 10)


def drums(k):
    drum(k, (-0.32, 0.0, 0))
    drum(k, (0.30, 0.08, 0), mat="black_drum")
    drum(k, (0.10, 0.75, 0), lying=True)
    return k


# --- the wire --------------------------------------------------------------------------------------------

def sweep(bm, pts, r, sides=3, twist=0.0):
    """A tube through many points at once, its ends open (it is wire: nobody sees into it)."""
    rings = []
    n = len(pts)
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        side = d.cross(Vector((0, 0, 1)))
        if side.length < 1e-4:
            side = d.cross(Vector((0, 1, 0)))
        side.normalize()
        up = side.cross(d)
        ring = []
        for s in range(sides):
            a = 2 * math.pi * s / sides + twist * i
            ring.append(bm.verts.new(p + (side * math.cos(a) + up * math.sin(a)) * r))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for s in range(sides):
            bm.faces.new((a[s], a[(s + 1) % sides], b[(s + 1) % sides], b[s]))


def barb(bm, at, d, size, roll):
    """A barb: a small sharp tetrahedron standing off the wire."""
    side = d.cross(Vector((0, 0, 1)))
    if side.length < 1e-4:
        side = Vector((0, 1, 0))
    side.normalize()
    up = side.cross(d)
    out = (side * math.cos(roll) + up * math.sin(roll))
    tip = at + out * size
    b0 = bm.verts.new(at - d * size * 0.5)
    b1 = bm.verts.new(at + d * size * 0.5)
    b2 = bm.verts.new(at + out.cross(d) * size * 0.25)
    t = bm.verts.new(tip)
    for f in ((b0, b1, t), (b1, b2, t), (b2, b0, t), (b0, b2, b1)):
        bm.faces.new(f)


def coil(name, length, seed):
    """A run of concertina: its loops, each a ring of barbed wire 0.9 m across, leaning one way and the next the
    other and clipped to its neighbours where they touch (which is what makes the diamonds seen end on, and the
    overlapping rings seen from the side), each a little its own, a little flattened by its weight; barbs along
    them; a picket at each end with the coil wired to it."""
    k = fm.Kit(name)
    rng = np.random.default_rng(seed)
    loops = max(4, int(round(length / PITCH)))
    per = 20
    bm = bmesh.new()
    for i in range(loops):
        x = -length / 2 + (i + 0.5) * length / loops
        lean = (1 if i % 2 == 0 else -1) * math.radians(rng.uniform(26, 34))
        u = Vector((-math.sin(lean), math.cos(lean), 0))
        rr = COIL * rng.uniform(0.95, 1.04)
        start = rng.uniform(0, 2 * math.pi)
        pts = []
        for j in range(per + 1):
            th = start + 2 * math.pi * j / per
            # (Its own weight flattens it a little: wider than it is tall, its bottom on the ground.)
            pts.append(Vector((x, 0, 0)) + u * (rr * 1.04 * math.cos(th)) + Vector((0, 0, COIL * 0.94 + rr * 0.94 * math.sin(th) + 0.01)))
        pts[-1] = pts[0].copy() + (pts[1] - pts[0]) * 0.02
        sweep(bm, pts, WIRE, 3, 0.9)
        for j in range(1, per, 2):
            d = (pts[j + 1] - pts[j - 1]).normalized()
            barb(bm, pts[j], d, 0.028, rng.uniform(0, 2 * math.pi))
    k.take(bm, "wire")
    # The pickets: angle-iron stakes leaning into the run, the coil's end lashed to each.
    for end in (-1, 1):
        x = end * (length / 2 + 0.05)
        k.box((x - 0.022, -0.02, 0), (x + 0.022, 0.02, 1.15), "picket", 0.004, 1, rot=(0, -end * 0.08, 0), pivot=(x, 0, 0))
        k.box((x - 0.022, -0.02, 0), (x - 0.017, 0.035, 1.15), "picket", 0.002, 1, rot=(0, -end * 0.08, 0), pivot=(x, 0, 0))
    return k


# --- baking ---------------------------------------------------------------------------------------------

def bake_clutter(objs, out, wire_from):
    """firebase_mesh.bake_set, but the wire is open air: a coil seen from inside is all occlusion, and the trucks'
    weathering made it black, earth packed in every turn. Where the wire is (the objects laid out past wire_from for
    the bake) it keeps its own colour, a little dust, and no occlusion to speak of."""
    fm.unwrap(objs)
    n = fm.ATLAS
    img = bpy.data.images.new("bake clutter", n, n, alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    base = fm.bake(objs, "DIFFUSE", img, passes={"COLOR"})[..., :3]
    rough = fm.bake(objs, "ROUGHNESS", img)[..., 0]
    normal = fm.bake(objs, "NORMAL", img)[..., :3]
    world = fm.bake(objs, "NORMAL", img, space="OBJECT")[..., :3] * 2 - 1
    place = fm.bake(objs, "POSITION", img)[..., :3]
    ao = fm.bake(objs, "AO", img, samples=96)[..., 0]
    used = base.sum(-1) > 1e-5
    wire = used & (place[..., 0] > wire_from)
    up = np.clip(world[..., 2], 0, 1)
    stain = fm.blotches(np.random.default_rng(7), n)[..., None]
    fine = fm.blotches(np.random.default_rng(9), n, 160)[..., None]
    albedo, smooth = fm.weather_vehicle(base, 1 - rough, ao, up, place[..., 2], stain, fine)
    bare = base * (0.9 + 0.2 * stain) * (1 - 0.15 * up[..., None]) + fm.DUST * 0.15 * up[..., None]
    albedo = np.where(wire[..., None], bare, albedo)
    smooth = np.where(wire, (1 - rough) * 0.5, smooth)
    ao = np.where(wire, np.maximum(ao, 0.85), ao)
    lum = albedo @ np.array([0.2126, 0.7152, 0.0722])
    log(f"clutter: atlas {n}, {used.mean() * 100:.0f}% used ({wire.mean() * 100:.0f}% wire), albedo median {np.median(lum[used]):.3f}, "
        f"the wire's {np.median(lum[wire]):.3f}")
    fm.write_png(os.path.join(out, "clutter_albedo.png"), fm.to_srgb(fm.smaller(albedo, 2)))
    nn = fm.smaller(normal, 4) * 2 - 1
    nn = nn / np.maximum(np.linalg.norm(nn, axis=-1, keepdims=True), 1e-4) * 0.5 + 0.5
    fm.write_png(os.path.join(out, "clutter_normal.png"), nn)
    fm.write_png(os.path.join(out, "clutter_mask.png"), fm.smaller(np.dstack([np.zeros_like(ao), ao, np.zeros_like(ao), smooth]), 4))


# --- putting it together --------------------------------------------------------------------------------

def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = OUT
    seen = os.path.join(fm.ROOT, "Logs", "clutter")
    os.makedirs(seen, exist_ok=True)
    sc = fm.setup()
    fm.materials()
    own_materials()
    kits = dict(clutter_cans=cans(fm.Kit("clutter_cans")), clutter_crates=crates(fm.Kit("clutter_crates")),
                clutter_jerrycans=jerrycans(fm.Kit("clutter_jerrycans")), clutter_drums=drums(fm.Kit("clutter_drums")),
                wire_coil=coil("wire_coil", WIRE_RUN, 11), wire_coil_short=coil("wire_coil_short", WIRE_SHORT, 13))
    objs = {n: k.object(weighted=not n.startswith("wire")) for n, k in kits.items()}
    tris = {n: sum(len(p.vertices) - 2 for p in o.data.polygons) for n, o in objs.items()}
    log("triangles: " + ", ".join(f"{n} {t}" for n, t in tris.items()))

    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0.0))
    ground = bpy.context.object
    ground.name = "ground"
    gm = bpy.data.materials.new("ground")
    gm.use_nodes = True
    next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.12, 0.10, 0.06, 1)
    ground.data.materials.append(gm)

    # Side by side, as the game will put them near each other, for a look.
    spots = dict(clutter_cans=(0, 0), clutter_crates=(0, 2.2), clutter_jerrycans=(2.4, 0), clutter_drums=(2.4, 2.2),
                 wire_coil=(1.2, -2.2), wire_coil_short=(1.2, 4.6))
    for n, (x, y) in spots.items():
        objs[n].location = (x, y, 0)
    bpy.context.view_layer.update()
    if "--look" in argv:
        fm.look(sc, list(objs.values()), os.path.join(seen, "clutter.png"), (1.2, 1.0, 0.4), (6.5, 7.0, 3.2), 40)
        return

    # Apart for the bake, so no thing's shade falls on another.
    for i, n in enumerate(objs):
        objs[n].location = (i * 7.0, 0, 0)
    bpy.context.view_layer.update()
    bake_clutter(list(objs.values()), out, wire_from=list(objs).index("wire_coil") * 7.0 - 3.5)
    bpy.data.objects.remove(ground, do_unlink=True)

    cm = bpy.data.materials.new("clutter_baked")
    info = {}
    for n, o in objs.items():
        o.location = (0, 0, 0)
        o.data.materials.clear()
        o.data.materials.append(cm)
    bpy.context.view_layer.update()
    for n, o in objs.items():
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        info[n] = dict(length=round(max(v.x for v in bb) - min(v.x for v in bb), 3), width=round(max(v.y for v in bb) - min(v.y for v in bb), 3),
                       height=round(max(v.z for v in bb), 3), triangles=tris[n])
        log(f"{n}: {info[n]}")
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs.values())
    bpy.context.view_layer.objects.active = objs["clutter_cans"]
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "clutter.fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             bake_anim=False, mesh_smooth_type="OFF", path_mode="STRIP")
    with open(os.path.join(out, "clutter.json"), "w") as f:
        json.dump(dict(wire_run=WIRE_RUN, wire_short=WIRE_SHORT, meshes=info), f, indent=1)
        f.write("\n")
    log(f"wrote {out}/clutter.fbx")

    # And a look at them wearing what was baked.
    cm.use_nodes = True
    nt = cm.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    col = nt.nodes.new("ShaderNodeTexImage")
    col.image = bpy.data.images.load(os.path.join(out, "clutter_albedo.png"))
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    for n, (x, y) in spots.items():
        objs[n].location = (x, y, 0)
    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0.0))
    g2 = bpy.context.object
    g2.name = "ground"
    g2.data.materials.append(gm)
    fm.look(sc, list(objs.values()), os.path.join(seen, "baked_clutter.png"), (1.2, 1.0, 0.4), (6.5, 7.0, 3.2), 40)


if __name__ == "__main__":
    main()
