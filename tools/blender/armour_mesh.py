"""
The M113 (MatchOptions.Armour, PLAN §12.102): the armoured personnel carrier of the war in the South, built to its
measurements with firebase_mesh.py's kit and painted, baked and weathered as the trucks are, on an atlas of its own.

    Blender -b --factory-startup --python tools/blender/armour_mesh.py
    Blender -b --factory-startup --python tools/blender/armour_mesh.py -- --look   # build and render, bake nothing

  m113_hull   the M113A1, 4.86 m long, 2.69 wide, 1.85 to its roof: the aluminium hull, a box whose upper sides
              stand out over the tracks, its glacis sloped steep from the roof to the nose and the lower plate back
              under it, the trim vane folded flat on the glacis, the driver's hatch and periscopes forward on the
              left, the exhaust grille and the air intake beside them on the right, the cargo hatch on the roof
              behind, the ramp at the back with its door, the headlight guards and the tow hooks; and under the
              side plates the running gear: five road wheels a side on their arms, the drive sprocket high at the
              front and the idler at the back, the track round them link by link, and the shroud over it
  m113_gun    the commander's .50 as the cavalry armed it (the "ACAV"): the cupola's ring, the M2 on its pintle
              with its feed tray and ammunition can, its barrel in its perforated jacket, and the shield bent round
              it in three plates. Its origin is the ring's middle, its barrel along Blender's +x, so the game turns
              it about its own origin toward what it fires at

The hull's front is toward Blender's +x (Unity's -x), as the trucks', and its origin is on the ground under its
middle. Where the gun goes on it is in armour.json (`ring`, metres from the hull's origin, Blender's axes).

Outputs, in Assets/_Project/Art/Structures/:
    armour.fbx                m113_hull, m113_gun
    armour_albedo.png (1024), armour_normal.png, armour_mask.png (512)
    armour.json               each mesh's size and triangles, and where the gun's ring is on the hull
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
import mathutils  # noqa: E402
from mathutils import Vector  # noqa: E402

import firebase_mesh as fm  # noqa: E402

OUT = fm.OUT

# --- the M113A1's measurements (m) --------------------------------------------------------------------------
HALF_L = 2.43             # half its length
HALF_W = 1.345            # half its width over the side plates
ROOF = 1.85               # the roof
SILL = 0.98               # where the side plates stand out over the tracks
BELLY = 0.43              # its clearance
LOWER_W = 0.93            # half the width of the hull between the tracks
TRACK_W = 0.38            # a track's width
TRACK_Y = HALF_W - TRACK_W / 2 - 0.03     # a track's middle
WHEEL_R = 0.305           # a road wheel's radius (24 in.)
WHEELS = (1.23, 0.62, 0.0, -0.62, -1.23)  # the road wheels along it
SPROCKET = (1.98, 0.66, 0.27)             # x, z, radius: high at the front
IDLER = (-2.02, 0.56, 0.26)               # and the idler at the back
RING = (0.05, -0.42, ROOF)                # the commander's cupola, on the right of the roof's middle


def log(msg):
    print(f"[armour] {msg}", flush=True)


def own_materials():
    fm.painted("od_m113", (0.064, 0.070, 0.040), 0.62)
    fm.painted("od_gun", (0.040, 0.042, 0.032), 0.45, chips=False)
    fm.painted("hatch_dark", (0.006, 0.006, 0.005), 0.9, chips=False)   # down a hatch: the dark inside the hull
    fm.flat("track", (0.050, 0.047, 0.043), 0.7, 0.35)


def prism(k, profile, y0, y1, mat, bevel=0.02, segs=2):
    """A side profile (x, z points, in order round it) drawn out across from y0 to y1, its edges rounded."""
    bm = bmesh.new()
    a = [bm.verts.new((x, y0, z)) for x, z in profile]
    b = [bm.verts.new((x, y1, z)) for x, z in profile]
    bm.faces.new(a[::-1])
    bm.faces.new(b)
    n = len(profile)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segs, profile=0.5, affect="EDGES", clamp_overlap=True)
    k.take(bm, mat)


def hull(k):
    # The upper hull, full width over the tracks: the glacis from the roof's front edge down to the nose.
    upper = [(-HALF_L, SILL), (HALF_L - 0.02, SILL), (HALF_L, 1.06), (1.30, ROOF), (-HALF_L, ROOF)]
    prism(k, upper, -HALF_W, HALF_W, "od_m113", 0.03, 3)
    # The lower hull between the tracks: the lower plate sloping back under the nose to the belly.
    lower = [(-HALF_L + 0.06, BELLY + 0.08), (1.92, BELLY), (HALF_L - 0.03, 0.80), (HALF_L - 0.02, SILL + 0.01), (-HALF_L + 0.02, SILL + 0.01)]
    prism(k, lower, -LOWER_W, LOWER_W, "od_dark", 0.025, 2)
    # The glacis's trim vane, folded flat on it: a board on its hinges, its frame round it.
    slope = math.atan2(ROOF - 1.06, HALF_L - 1.30)
    mid = Vector(((HALF_L + 1.30) / 2 + 0.03, 0.0, (ROOF + 1.06) / 2 + 0.03))
    k.box(mid - Vector((0.36, 1.12, 0.018)), mid + Vector((0.36, 1.12, 0.018)), "od_m113", 0.012, 2, rot=(0, slope, 0))
    for sy in (-1, 1):
        k.box(mid + Vector((-0.40, sy * 1.10 - 0.04, -0.02)), mid + Vector((0.40, sy * 1.10 + 0.04, 0.03)), "od_dark", 0.01, 1, rot=(0, slope, 0), pivot=mid)
    # The driver's hatch, forward on the left, its periscopes round it; the exhaust grille and the intake on the right.
    k.cyl((1.02, 0.62, ROOF), (1.02, 0.62, ROOF + 0.07), 0.34, "od_m113", 20, bevel=0.012)
    k.cyl((1.02, 0.62, ROOF + 0.07), (1.02, 0.62, ROOF + 0.11), 0.27, "od_m113", 18, bevel=0.01)
    for a in range(5):
        t = math.radians(-50 + a * 25)
        px, py = 1.02 + 0.39 * math.cos(t), 0.62 + 0.39 * math.sin(t)
        k.box((px - 0.04, py - 0.06, ROOF), (px + 0.04, py + 0.06, ROOF + 0.09), "glass", 0.008, 1, rot=(0, 0, t))
    k.box((1.05, -1.18, ROOF - 0.01), (1.34, -0.38, ROOF + 0.025), "od_dark", 0.008, 1)
    for i in range(7):
        y = -1.13 + i * 0.11
        k.box((1.07, y, ROOF + 0.02), (1.32, y + 0.05, ROOF + 0.04), "steel", 0.004, 1)
    k.box((0.55, -1.20, ROOF), (0.92, -0.92, ROOF + 0.12), "od_m113", 0.02, 2)
    # The cargo hatch on the roof behind: its plate, its hinges and its handles.
    k.box((-1.95, -0.78, ROOF - 0.005), (-0.55, 0.78, ROOF + 0.035), "od_m113", 0.015, 2)
    for y in (-0.55, 0.55):
        k.cyl((-0.50, y - 0.12, ROOF + 0.03), (-0.50, y + 0.12, ROOF + 0.03), 0.035, "od_dark", 10)
    k.tube([(-1.80, -0.25, ROOF + 0.03), (-1.80, -0.25, ROOF + 0.09), (-1.80, 0.25, ROOF + 0.09), (-1.80, 0.25, ROOF + 0.03)], 0.012, "steel", 6)
    # The ramp at the back: its plate proud of the hull, the door in it, its hinges at the foot.
    k.box((-HALF_L - 0.04, -0.92, BELLY + 0.12), (-HALF_L + 0.01, 0.92, ROOF - 0.12), "od_m113", 0.02, 2)
    k.box((-HALF_L - 0.065, -0.05, 0.62), (-HALF_L - 0.03, 0.55, 1.55), "od_m113", 0.012, 2)
    k.box((-HALF_L - 0.08, 0.40, 1.02), (-HALF_L - 0.05, 0.48, 1.12), "steel", 0.006, 1)
    for y in (-0.75, 0.0, 0.75):
        k.cyl((-HALF_L - 0.05, y - 0.13, BELLY + 0.14), (-HALF_L - 0.05, y + 0.13, BELLY + 0.14), 0.05, "od_dark", 10)
    # The headlight guards on the glacis's foot, and the tow hooks under the nose and on the back.
    for sy in (-1, 1):
        y = sy * 1.05
        k.cyl((HALF_L - 0.02, y, 1.13), (HALF_L + 0.09, y, 1.13), 0.07, "od_dark", 12)
        k.cyl((HALF_L + 0.085, y, 1.13), (HALF_L + 0.10, y, 1.13), 0.06, "lens", 12)
        k.tube([(HALF_L - 0.02, y - 0.12, 1.05), (HALF_L + 0.16, y - 0.12, 1.08), (HALF_L + 0.16, y + 0.12, 1.08), (HALF_L - 0.02, y + 0.12, 1.05)], 0.012, "od_dark", 6)
        k.tube([(HALF_L + 0.16, y, 1.08), (HALF_L + 0.16, y, 1.22), (HALF_L, y, 1.22)], 0.012, "od_dark", 6)
        for x, dx in ((HALF_L - 0.06, 1), (-HALF_L - 0.02, -1)):
            k.tube([(x, sy * 0.70, 0.70), (x + dx * 0.14, sy * 0.70, 0.70), (x + dx * 0.14, sy * 0.70, 0.58)], 0.03, "steel", 8)
    # Stowage on the sides: a jerrycan rack and a pioneer tool on each, the dents a carrier picks up.
    for sy in (-1, 1):
        y = sy * (HALF_W + 0.02)
        y0, y1 = sorted((sy * (HALF_W - 0.01), sy * (HALF_W + 0.06)))
        k.box((-2.10, y0, 1.25), (-1.65, y1, 1.70), "od_dark", 0.01, 1)
        k.cyl((0.0, y, 1.62), (1.0, y, 1.62), 0.03, "timber", 8)
        y0, y1 = sorted((sy * (HALF_W - 0.01), sy * (HALF_W + 0.04)))
        k.box((1.0, y0, 1.55), (1.22, y1, 1.70), "steel", 0.006, 1)


def running_gear(k):
    for sy in (-1, 1):
        y = sy * TRACK_Y
        # The road wheels on their arms, in pairs (an M113's are twin discs with a rubber tyre each).
        for x in WHEELS:
            for half in (-1, 1):
                yy = y + half * 0.105
                k.lathe([(-0.045, 0.0), (-0.045, WHEEL_R - 0.03), (-0.03, WHEEL_R), (0.03, WHEEL_R), (0.045, WHEEL_R - 0.03), (0.045, 0.0)],
                        (x, yy, WHEEL_R + 0.05), (0, 1, 0), "tyre", 20)
                k.lathe([(-0.05, 0.0), (-0.05, 0.20), (-0.02, WHEEL_R - 0.05), (0.02, WHEEL_R - 0.05), (0.05, 0.20), (0.05, 0.0)],
                        (x, yy + half * 0.006, WHEEL_R + 0.05), (0, 1, 0), "od_dark", 20)
            k.cyl((x, sy * LOWER_W, WHEEL_R + 0.05), (x, y, WHEEL_R + 0.05), 0.07, "steel", 10)
            k.box((x - 0.30, sy * LOWER_W - 0.04, WHEEL_R + 0.03), (x + 0.02, sy * LOWER_W + 0.04, WHEEL_R + 0.12), "od_dark", 0.01, 1, rot=(0, -0.35, 0))
        # The drive sprocket, high at the front, its teeth; the idler at the back.
        sx, sz, sr = SPROCKET
        for half in (-1, 1):
            k.lathe([(-0.03, 0.0), (-0.03, sr), (0.03, sr), (0.03, 0.0)], (sx, y + half * 0.09, sz), (0, 1, 0), "od_dark", 12)
        # (Its teeth: ten bars between the two discs, round its rim.)
        for t in range(10):
            a = 2 * math.pi * t / 10
            tx, tz = sx + (sr - 0.02) * math.cos(a), sz + (sr - 0.02) * math.sin(a)
            k.box((tx - 0.03, y - 0.10, tz - 0.03), (tx + 0.03, y + 0.10, tz + 0.03), "steel", 0.008, 1)
        k.cyl((sx, y - 0.14, sz), (sx, y + 0.14, sz), 0.09, "steel", 12)
        ix, iz, ir = IDLER
        for half in (-1, 1):
            k.lathe([(-0.04, 0.0), (-0.04, ir), (0.04, ir), (0.04, 0.0)], (ix, y + half * 0.09, iz), (0, 1, 0), "od_dark", 18)
        k.cyl((ix, y - 0.15, iz), (ix, y + 0.15, iz), 0.07, "steel", 10)
        # The track round them all: a band of links, the bottom run on the ground, the top run sagging on the wheels,
        # round the sprocket and the idler. Each link a plate with its grouser across it and its end connectors.
        path = []
        bottom_front, bottom_back = WHEELS[0] + 0.20, WHEELS[-1] - 0.20
        top = WHEEL_R * 2 + 0.05 + 0.02
        def arc(cx, cz, r, a0, a1, n):
            return [(cx + r * math.cos(a0 + (a1 - a0) * i / n), cz + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]
        path += [(bottom_back, 0.025), (bottom_front, 0.025)]
        path += [(sx + (sr + 0.02) * math.cos(a), sz + (sr + 0.02) * math.sin(a)) for a in [math.radians(d) for d in range(-120, 100, 20)]]
        path += [(1.25, top), (0.62, top - 0.025), (0.0, top - 0.035), (-0.62, top - 0.025), (-1.25, top)]
        path += [(ix + (ir + 0.02) * math.cos(a), iz + (ir + 0.02) * math.sin(a)) for a in [math.radians(d) for d in range(80, 280, 20)]]
        path.append(path[0])
        pitch = 0.152
        for (x0, z0), (x1, z1) in zip(path, path[1:]):
            seg = math.hypot(x1 - x0, z1 - z0)
            n = max(1, int(round(seg / pitch)))
            ang = math.atan2(z1 - z0, x1 - x0)
            for i in range(n):
                t = (i + 0.5) / n
                cx, cz = x0 + (x1 - x0) * t, z0 + (z1 - z0) * t
                c = Vector((cx, y, cz))
                # (Plain boxes: a link is a few pixels at the game's distance, and rounded they were most of the carrier's triangles.)
                k.box(c - Vector((pitch * 0.46, TRACK_W / 2, 0.022)), c + Vector((pitch * 0.46, TRACK_W / 2, 0.022)), "track", 0.0, 1, rot=(0, -ang, 0))
                # (Its end connectors, standing proud at each side of the band.)
                for side in (-1, 1):
                    e = c + Vector((0.0, side * (TRACK_W / 2 + 0.012), 0.0))
                    k.box(e - Vector((0.03, 0.012, 0.03)), e + Vector((0.03, 0.012, 0.03)), "steel", 0.0, 1, rot=(0, -ang, 0))
        # The shroud over the track: the side plate's lip, and the mud flaps front and back.
        k.box((-HALF_L + 0.05, y - TRACK_W / 2 - 0.04, SILL - 0.04), (HALF_L - 0.08, y + TRACK_W / 2 + 0.04, SILL), "od_m113", 0.01, 1)
        k.box((HALF_L - 0.32, y - TRACK_W / 2, SILL - 0.30), (HALF_L - 0.30, y + TRACK_W / 2, SILL - 0.02), "tyre", 0.005, 1)


def gun(k):
    """The ACAV's .50, its origin the cupola ring's middle on the roof, its barrel along +x."""
    # The ring and the cupola's low hatch ring.
    k.lathe([(0.0, 0.0), (0.0, 0.42), (0.10, 0.42), (0.13, 0.38), (0.13, 0.30), (0.10, 0.30), (0.10, 0.0)], (0, 0, 0), (0, 0, 1), "od_m113", 28)
    # The gunner's hatch behind the gun, which he stands in and which turns with it (ArmourView.Grips, 0.72 m back):
    # the dark of the hull's inside, a coaming round it and its lid standing open behind him. (Without it he stood on
    # the roof's plate, cut off at the waist.)
    hx, hr = -0.72, 0.28
    k.cyl((hx, 0.0, 0.004), (hx, 0.0, 0.016), hr, "hatch_dark", 24)
    k.lathe([(0.0, hr), (0.06, hr), (0.06, hr + 0.04), (0.0, hr + 0.04)], (hx, 0.0, 0.0), (0, 0, 1), "od_m113", 24)
    k.cyl((hx - hr - 0.06, 0.0, hr + 0.06), (hx - hr - 0.10, 0.0, hr + 0.06), hr + 0.02, "od_m113", 20, bevel=0.008)
    k.cyl((hx - hr - 0.05, -0.12, 0.05), (hx - hr - 0.05, 0.12, 0.05), 0.03, "od_dark", 10)
    # The shield: three plates bent round the gun, the middle one with its slot, standing on the ring's front.
    # (The front plate 0.9 m wide with the barrel's slot; a wing each side bent back 40 degrees, 0.35 m long.)
    h0, h1, fx, half = 0.14, 0.88, 0.40, 0.45
    k.box((fx - 0.012, -half, h0), (fx + 0.012, -0.07, h1), "od_gun", 0.006, 1)
    k.box((fx - 0.012, 0.07, h0), (fx + 0.012, half, h1), "od_gun", 0.006, 1)
    k.box((fx - 0.012, -0.07, h0), (fx + 0.012, 0.07, 0.48), "od_gun", 0.006, 1)
    k.box((fx - 0.012, -0.07, 0.66), (fx + 0.012, 0.07, h1), "od_gun", 0.006, 1)
    for sy in (-1, 1):
        a = sy * math.radians(40)
        hinge = Vector((fx, sy * half, 0))
        mid = hinge + Vector((-0.175 * math.sin(abs(a)), sy * 0.175 * math.cos(a), 0))
        k.box((mid.x - 0.012, mid.y - 0.175, h0), (mid.x + 0.012, mid.y + 0.175, h1 - 0.08), "od_gun", 0.006, 1, rot=(0, 0, -a), pivot=(mid.x, mid.y, 0.5))
    # The pintle and its cradle.
    k.cyl((0.06, 0.0, 0.10), (0.06, 0.0, 0.46), 0.035, "steel", 10)
    k.box((-0.02, -0.06, 0.44), (0.16, 0.06, 0.50), "od_gun", 0.008, 1)
    # The M2: its receiver, the feed cover, the spade grips and the trigger behind, the barrel in its jacket.
    k.box((-0.28, -0.065, 0.50), (0.18, 0.065, 0.64), "od_gun", 0.01, 2)
    k.box((-0.20, -0.07, 0.64), (0.10, 0.07, 0.67), "od_gun", 0.008, 1)
    for sy in (-1, 1):
        k.tube([(-0.28, sy * 0.05, 0.54), (-0.36, sy * 0.07, 0.55), (-0.40, sy * 0.07, 0.62)], 0.014, "steel", 6)
    k.cyl((0.18, 0.0, 0.57), (0.44, 0.0, 0.57), 0.045, "od_gun", 12)
    for i in range(6):
        x = 0.21 + i * 0.04
        k.cyl((x, 0.0, 0.57), (x + 0.012, 0.0, 0.57), 0.05, "steel", 12)
    k.cyl((0.44, 0.0, 0.57), (1.30, 0.0, 0.57), 0.021, "steel", 10)
    k.cyl((1.26, 0.0, 0.57), (1.33, 0.0, 0.57), 0.03, "steel", 10)
    # The ammunition can on its tray at the gun's left, the belt into the feed.
    k.box((-0.15, 0.08, 0.46), (0.15, 0.24, 0.66), "od_m113", 0.012, 2)
    k.box((-0.06, 0.06, 0.62), (0.06, 0.09, 0.65), "steel", 0.004, 1)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = OUT
    seen = os.path.join(fm.ROOT, "Logs", "armour")
    os.makedirs(seen, exist_ok=True)
    sc = fm.setup()
    fm.materials()
    own_materials()
    hk = fm.Kit("m113_hull")
    hull(hk)
    running_gear(hk)
    gk = fm.Kit("m113_gun")
    gun(gk)
    objs = dict(m113_hull=hk.object(), m113_gun=gk.object())
    tris = {n: sum(len(p.vertices) - 2 for p in o.data.polygons) for n, o in objs.items()}
    log("triangles: " + ", ".join(f"{n} {t}" for n, t in tris.items()))

    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0.0))
    ground = bpy.context.object
    ground.name = "ground"
    gm = bpy.data.materials.new("ground")
    gm.use_nodes = True
    next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.12, 0.10, 0.06, 1)
    ground.data.materials.append(gm)

    # The gun on its ring, for a look; turned a little, as it would be in the game.
    objs["m113_gun"].location = RING
    objs["m113_gun"].rotation_euler = (0, 0, math.radians(20))
    bpy.context.view_layer.update()
    if "--look" in argv:
        both = list(objs.values())
        fm.look(sc, both, os.path.join(seen, "m113.png"), (0, 0, 1.1), (7.5, -7.0, 3.6), 45)
        fm.look(sc, both, os.path.join(seen, "m113_back.png"), (0, 0, 1.1), (-7.0, 6.0, 3.8), 45)
        fm.look(sc, both, os.path.join(seen, "m113_game.png"), (0, 0, 1.0), (2.0, -14.0, 9.0), 40)
        return

    # Apart for the bake, so neither's shade falls on the other.
    objs["m113_gun"].rotation_euler = (0, 0, 0)
    objs["m113_gun"].location = (0, 6.0, 0)
    objs["m113_hull"].location = (0, 0, 0)
    bpy.context.view_layer.update()
    fm.bake_set("armour", list(objs.values()), fm.weather_vehicle, out, albedo_by=2, rest_by=4)
    bpy.data.objects.remove(ground, do_unlink=True)

    am = bpy.data.materials.new("armour_baked")
    info = {}
    for n, o in objs.items():
        o.location = (0, 0, 0)
        o.data.materials.clear()
        o.data.materials.append(am)
    bpy.context.view_layer.update()
    for n, o in objs.items():
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        info[n] = dict(length=round(max(v.x for v in bb) - min(v.x for v in bb), 3), width=round(max(v.y for v in bb) - min(v.y for v in bb), 3),
                       height=round(max(v.z for v in bb), 3), triangles=tris[n])
        log(f"{n}: {info[n]}")
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs.values())
    bpy.context.view_layer.objects.active = objs["m113_hull"]
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "armour.fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             bake_anim=False, mesh_smooth_type="OFF", path_mode="STRIP")
    with open(os.path.join(out, "armour.json"), "w") as f:
        json.dump(dict(ring=list(RING), meshes=info), f, indent=1)
        f.write("\n")
    log(f"wrote {out}/armour.fbx")

    # And a look at it wearing what was baked.
    am.use_nodes = True
    nt = am.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    col = nt.nodes.new("ShaderNodeTexImage")
    col.image = bpy.data.images.load(os.path.join(out, "armour_albedo.png"))
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    objs["m113_gun"].location = RING
    objs["m113_gun"].rotation_euler = (0, 0, math.radians(20))
    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0.0))
    g2 = bpy.context.object
    g2.name = "ground"
    g2.data.materials.append(gm)
    fm.look(sc, list(objs.values()), os.path.join(seen, "baked_m113.png"), (0, 0, 1.1), (7.5, -7.0, 3.6), 45)
    fm.look(sc, list(objs.values()), os.path.join(seen, "baked_m113_game.png"), (0, 0, 1.0), (2.0, -14.0, 9.0), 40)


if __name__ == "__main__":
    main()
