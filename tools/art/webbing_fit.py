"""
The Americans' shirts whole, and the webbing's straps laid on them (PLAN §12.179; seen on the live site, 2026-12-24: the
back torn, a black hole by the arm).

    Blender -b --factory-startup -P tools/art/webbing_fit.py -- <in.fbx> <cloth mask.png> <out.fbx> [vest]

The flak vest of us_a and us_c was a tube round the chest, open at the top and with no shoulders: the shirt came through it in
ragged patches, and where it stood off him one saw down into it. There is a whole shirt under it, so the vest is taken off.
The straps of the webbing, on all three, were closed lumps half sunk in the cloth: they are taken off too, and in their place
goes one strap a side, WIDE across, from the belt in front over the shoulder to the belt behind, laid CLEAR over the shirt
and moved by the bones that move the shirt under it.

The faces, points and weights are changed inside the file, as tools/art/helmet_fit.py does: the rig, the atlas and the ids
Unity knows it by are what they were. Which piece is which is read off the cloth mask (tools/blender/cloth_mask.py: the
uniform 1, webbing 0.6, the vest 0.35). Refuses a file already done.

The new cloth is a square of the old from the atlas, even in all its maps, laid over the whole piece once: tiled small, the
vest was a checkerboard and a strap black.

With the word "vest", a man who had one gets a new one: a closed body from the belt to under the arms and a panel over each
shoulder, with armholes and a neckline, VEST out from the shirt all round, smooth, and turned in at its edges. The shirt under
it that nobody can see is taken away, so nothing comes through it, and the straps go over it.
"""
import array
import collections
import math
import sys

import addon_utils
import bpy
import mathutils
import mathutils.geometry
import mathutils.interpolate
import mathutils.kdtree
from mathutils.bvhtree import BVHTree

WIDE, CLEAR, THICK = 0.036, 0.005, 0.014
ROWS = 30
VEST, EDGE = 0.014, 0.016

addon_utils.enable("io_scene_fbx")
from io_scene_fbx import encode_bin, parse_fbx          # noqa: E402

src, mask, dst = sys.argv[sys.argv.index("--") + 1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
addon_utils.enable("io_scene_fbx")
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
body = bpy.data.objects["soldier"]
me, M = body.data, body.matrix_world
bone = lambda n: arm.matrix_world @ arm.data.bones[n].head_local
P = [M @ v.co for v in me.vertices]

img = bpy.data.images.load(mask)
W, H = img.size
px = array.array("f", [0.0]) * (W * H * 4)
img.pixels.foreach_get(px)
alpha = min(px[3::4]) < 0.99
uv = me.uv_layers[0].data
def cloth(p):
    u = sum(uv[l].uv[0] for l in p.loop_indices) / len(p.loop_indices)
    v = sum(uv[l].uv[1] for l in p.loop_indices) / len(p.loop_indices)
    k = 4 * (min(H - 1, max(0, int(v * H))) * W + min(W - 1, max(0, int(u * W))))
    return px[k + 3] if alpha else px[k]

up = list(range(len(P)))
def root(a):
    while up[a] != a:
        up[a] = up[up[a]]
        a = up[a]
    return a
seen = {}
for i, p in enumerate(P):
    up[root(i)] = root(seen.setdefault((round(p.x, 4), round(p.y, 4), round(p.z, 4)), i))
for e in me.edges:
    up[root(e.vertices[0])] = root(e.vertices[1])
faces = collections.defaultdict(list)
for p in me.polygons:
    faces[root(p.vertices[0])].append(p)
belt = bone("spine_01").z
names = {g.index: g.name for g in body.vertex_groups}
vest, straps, shirt = set(), set(), []
for r, ps in faces.items():
    area = sum(p.area for p in ps)
    if area <= 0:
        continue
    kind = sum(cloth(p) * p.area for p in ps) / area
    vs = {v for p in ps for v in p.vertices}
    lo, hi = min(P[v].z for v in vs), max(P[v].z for v in vs)
    if "-v" in sys.argv:
        print(f"[LOV]   piece {len(ps)} faces, cloth {kind:.2f}, z {lo:.2f} to {hi:.2f}, across {min(P[v].x for v in vs):.2f} to {max(P[v].x for v in vs):.2f}")
    if 0.25 < kind < 0.45 and hi - lo > 0.2:
        vest |= vs
    elif kind > 0.8:
        shirt += ps
    elif 0.5 < kind < 0.7 and hi > belt + 0.1 and hi < bone("neck_01").z + 0.1 and hi - lo > 0.06:
        straps |= vs

if not straps:
    sys.exit(f"[LOV] {src}: no old straps on it: done already")
gone = vest | straps
tree = BVHTree.FromPolygons(P, [tuple(p.vertices) for p in shirt])
low = min(P[i].z for i in straps) + 0.015
def bones(vs, at):
    """The weights of the shirt's skin between its points vs, at a place on it, no more than four bones."""
    mix = collections.defaultdict(float)
    for v, k in zip(vs, mathutils.interpolate.poly_3d_calc([P[v] for v in vs], at)):
        for g in me.vertices[v].groups:
            mix[names[g.group]] += k * g.weight
    top = sorted(((k, n) for n, k in mix.items() if k > 0.01), reverse=True)[:4]
    total = sum(k for k, _ in top)
    return {n: k / total for k, n in top}

def stiff(w, low_):
    """A vest does not go with an arm: what the upper arm has of it is the chest's (its armhole stood out in a beak);
    and low_, by the armpit and under it, what the collarbone has."""
    out = collections.defaultdict(float)
    for n_, k in w.items():
        out["spine_03" if n_.startswith(("upperarm", "lowerarm", "clavicle") if low_ else ("upperarm", "lowerarm")) else n_] += k
    return dict(out)

# The new vest.
vestpts, vesttris, vestn, vestw, hidden, tucked = [], [], [], [], set(), {}

# His skin under the shirt, which came through it at the shoulder as he leaned on his arm (PLAN §12.184): gone, but for two
# faces' width in from where the shirt ends (the neck, the cuffs), where one can see in.
worn = {p.index for p in shirt}
bare, seams, armed = {}, collections.defaultdict(list), set()
for r_, ps in faces.items():
    if ps[0].vertices[0] in gone or ps[0].index in worn:
        continue
    for p in ps:
        out_ = (M.to_3x3() @ p.normal).normalized()
        bare[p.index] = True
        # (The top of the shoulder goes with the arm, a centimetre under the shirt: whatever is by it, that is what came through.)
        arm_ = sum(g.weight for i in p.vertices for g in me.vertices[i].groups if names[g.group].startswith("upperarm")) / len(p.vertices)
        hit, n_, _, d = tree.ray_cast(M @ p.center - out_ * 0.004, out_, 0.05)
        if arm_ > 0.15 and hit is not None and n_.dot(out_) > 0.2:
            armed.add(p.index)
        for q in [P[i] for i in p.vertices] + [M @ p.center]:
            hit, n_, _, d = tree.ray_cast(q - out_ * 0.004, out_, 0.05)
            if hit is None or n_.dot(out_) < 0.2:
                bare[p.index] = False
                break
        for i in p.vertices:
            seams[(round(P[i].x, 4), round(P[i].y, 4), round(P[i].z, 4))].append(p.index)
for _ in range(2):
    edge_of = {i for fs in seams.values() if any(not bare[i] for i in fs) for i in fs}
    for i in edge_of:
        bare[i] = False
under_it = {i for i, b in bare.items() if b} | armed
hidden |= under_it
print(f"[LOV] {len(under_it)} faces of him under his shirt gone")
if vest and "vest" in sys.argv:
    hold, neck = bone("upperarm_l"), bone("neck_01")
    arm_x, neck_x, pit = abs(hold.x) - 0.022, 0.082, hold.z - 0.105
    COLS = [-arm_x, -(arm_x + neck_x) / 2, -neck_x, -neck_x * 0.6, 0.0, neck_x * 0.6, neck_x, (arm_x + neck_x) / 2, arm_x]
    BODY, OVER, SIDE = 7, 14, 4
    axis = mathutils.Vector((0, hold.y + 0.02, 0))
    top = mathutils.Vector((0, axis.y, pit))
    V = mathutils.Vector
    def cast(o, d, far):
        hit = tree.ray_cast(o, d, far)[0]
        return hit
    grid = {}                                              # (where, across, up): its place and the way out there
    n_c = len(COLS)
    for r in range(BODY):
        z = low + (pit - low) * r / (BODY - 1)
        sides = [cast(V((0, axis.y, z)), V((s_, 0, 0)), 0.25) for s_ in (-1, 1)]
        half_ = min([abs(h.x) for h in sides if h is not None], default=arm_x)
        wide = 1 + (min(1.0, 0.8 * half_ / arm_x) - 1) * (1 - r / (BODY - 1))   # he is narrower at the waist
        for f, d in ((0, V((0, 1, 0))), (1, V((0, -1, 0)))):
            for j, x in enumerate(COLS):
                hit = cast(V((x * wide, axis.y, z)) - d * 0.5, d, 0.5)
                grid[("fb"[f], j, r)] = [hit, -d]
        for sgn, name in ((-1, "l"), (1, "r")):            # round his side under the arm, from the front to the back
            j = 0 if sgn < 0 else n_c - 1
            A, B = grid[("f", j, r)][0], grid[("b", j, r)][0]
            assert A and B, f"no shirt at row {r}, side {name}"
            ta, tb = math.atan2(abs(A.x), axis.y - A.y), math.atan2(abs(B.x), axis.y - B.y)
            for k in range(1, SIDE):
                t = ta + (tb - ta) * k / SIDE
                d = V((sgn * math.sin(t), -math.cos(t), 0))
                hit = cast(V((0, axis.y, z)) + d * 0.09, d, 0.17)
                grid[(name, k, r)] = [hit, d]
    # Over the shoulders, round the chest from the side, theta 0 ahead and 180 behind; the neck's columns stop short.
    F_STOP, B_STOP = 6, OVER - 5
    for j, x0 in enumerate(COLS):
        fa, ba = grid[("f", j, BODY - 1)][0], grid[("b", j, BODY - 1)][0]
        for k in range(1, OVER):
            inside = abs(x0) < neck_x - 1e-6
            if inside and F_STOP < k < B_STOP:
                continue
            th = math.pi * k / OVER
            if inside:                                     # the neckline dips in the middle
                dip = 1 - (abs(x0) / neck_x) ** 2
                th = th * (1 - 0.34 * dip) if k <= F_STOP else math.pi - (math.pi - th) * (1 - 0.06 * dip)
            narrow = 1 - 0.10 * math.sin(math.pi * k / OVER) if abs(x0) > neck_x + 1e-6 else 1
            d = V((0, -math.cos(th), math.sin(th)))
            o = V((x0 * narrow, top.y, top.z))
            hit = cast(o + d * 0.5, -d, 0.5)
            grid[("o", j, k)] = [hit, d]
    quad = []
    ring = [("f", j) for j in range(n_c)] + [("r", k) for k in range(1, SIDE)] + [("b", j) for j in reversed(range(n_c))] + [("l", k) for k in reversed(range(1, SIDE))]
    for r in range(BODY - 1):
        for i in range(len(ring)):
            A, B = ring[i], ring[(i + 1) % len(ring)]
            quad.append([(*A, r), (*B, r), (*B, r + 1), (*A, r + 1)])
    def col(j, k):
        return ("f", j, BODY - 1) if k == 0 else ("b", j, BODY - 1) if k == OVER else ("o", j, k)
    for j in range(n_c - 1):
        for k in range(OVER):
            q = [col(j, k), col(j + 1, k), col(j + 1, k + 1), col(j, k + 1)]
            if all(c in grid for c in q):
                quad.append(q)
    edges = collections.Counter(tuple(sorted((q[i], q[i - 1]), key=str)) for q in quad for i in range(4))
    near = collections.defaultdict(set)
    for (a_, b_) in edges:
        near[a_].add(b_); near[b_].add(a_)
    rim = {c for e, n_ in edges.items() if n_ == 1 for c in e}
    rims = collections.defaultdict(set)
    for (a_, b_), n_ in edges.items():
        if n_ == 1:
            rims[a_].add(b_); rims[b_].add(a_)
    for _ in range(8):                                     # a place the ray missed: between its neighbours
        for c, g_ in grid.items():
            if g_[0] is None:
                q = [grid[m][0] for m in near[c] if grid[m][0] is not None]
                if q:
                    g_[0] = sum(q, V()) / len(q)
    where_ = {c: g_[0] + g_[1] * VEST for c, g_ in grid.items()}
    for turn_ in range(6):                                 # stiff: smooth, and never nearer the shirt than VEST
        soft = {}
        for c, q in where_.items():
            m = rims[c] if c in rims else near[c]
            soft[c] = q.lerp(sum((where_[i] for i in m), V()) / len(m), 0.5)
        for c, q in soft.items():
            g_ = grid[c]
            short = (g_[0] + g_[1] * VEST - q).dot(g_[1])
            where_[c] = q + g_[1] * max(0.0, short)
    # The way out of it at each point.
    facing = collections.defaultdict(V)
    for q in quad:
        A, B, C, D = (where_[c] for c in q)
        n_ = (C - A).cross(D - B)
        for c in q:
            facing[c] += n_
    if sum(facing[c].normalized().dot(grid[c][1]) for c in facing) < 0:
        quad = [q[::-1] for q in quad]
        facing = {c: -n_ for c, n_ in facing.items()}
    facing = {c: n_.normalized() for c, n_ in facing.items()}
    skin_, at_ = {}, {}
    for c, q in where_.items():
        hit, _, f, _ = tree.find_nearest(grid[c][0])
        skin_[c] = stiff(bones(shirt[f].vertices, hit), q.z < pit + 0.05)
        at_[c] = len(vestpts); vestpts.append(q); vestn.append(facing[c]); vestw.append(skin_[c])
    for q in quad:
        i = [at_[c] for c in q]
        vesttris += [[i[0], i[1], i[2]], [i[0], i[2], i[3]]]
    shell = BVHTree.FromPolygons(list(vestpts), [tuple(t) for t in vesttris])
    for q in quad:                                         # its edge, turned in to the shirt
        for i in range(4):
            a_, b_ = q[i], q[(i + 1) % 4]
            if edges[tuple(sorted((a_, b_), key=str))] != 1:
                continue
            mid_ = sum((where_[c] for c in q), V()) / 4
            side_ = (where_[a_] + where_[b_]) / 2 - mid_
            n_ = (facing[a_] + facing[b_]).normalized()
            side_ = (side_ - n_ * side_.dot(n_)).normalized()
            k = len(vestpts)
            for c, d in ((a_, 0), (b_, 0), (b_, EDGE), (a_, EDGE)):
                vestpts.append(where_[c] - facing[c] * d); vestn.append(side_); vestw.append(skin_[c])
            vesttris += [[k + 1, k, k + 3], [k + 1, k + 3, k + 2]]
    # Its front, closed by a flap from the belt to the neck.
    y_, up_ = top.y, [where_[("o", n_c // 2, F_STOP)].z - 0.006, low]
    strip = []
    for r in range(13):
        z = up_[1] + (up_[0] - up_[1]) * r / 12
        row = [shell.ray_cast(V((x, y_ - 0.5, z)), V((0, 1, 0)), 0.5)[0] for x in (-0.019, 0.019)]
        if None not in row:
            strip.append(row)
    for a_, b_ in zip(strip, strip[1:]):
        lift, o_ = V((0, -0.004, 0)), V((0, 0.004, 0))
        for q, n_ in (([a_[0] + lift, a_[1] + lift, b_[1] + lift, b_[0] + lift], V((0, -1, 0))),
                      ([a_[0] + o_, a_[0] + lift, b_[0] + lift, b_[0] + o_], V((-1, 0, 0))),
                      ([a_[1] + lift, a_[1] + o_, b_[1] + o_, b_[1] + lift], V((1, 0, 0)))):
            k = len(vestpts)
            for c in q:
                hit, _, f, _ = tree.find_nearest(c)
                vestpts.append(c); vestn.append(shell.find_nearest(c)[1] if n_.y else n_); vestw.append(bones(shirt[f].vertices, hit))
            vesttris += [[k, k + 1, k + 2], [k, k + 2, k + 3]]
    # The edges the shirt can be seen past: the arms' and the neck's, not the one behind the belt.
    edge_ = [where_[c].lerp(where_[m], t / 4) for c in rims if c[0] == "o" or c[2] > 0 for m in rims[c] for t in range(4)]
    # The shirt well inside it: gone.
    kd = mathutils.kdtree.KDTree(len(edge_))
    for i, q in enumerate(edge_):
        kd.insert(q, i)
    kd.balance()
    def collar(q):
        return abs(q.x) < neck_x + 0.025 and q.z > min(where_[("o", n_c // 2, F_STOP)].z - 0.02 + 0.6 * max(0.0, q.y - where_[("o", n_c // 2, F_STOP)].y), neck.z - 0.04)
    def under(q):
        if collar(q):
            return False
        hit, n_, _, d = shell.find_nearest(q)
        return d < 0.06 and (hit - q).dot(n_) > 0 and kd.find(q)[2] > 0.080
    for p in shirt:
        if all(under(P[i]) for i in p.vertices):
            hidden.add(p.index)
    # What is left of it by those edges, tucked in under the vest wherever it lies against it or just through it.
    for i in {i for p in shirt if p.index not in hidden for i in p.vertices}:
        hit, n_, _, d = shell.find_nearest(P[i])
        deep = (hit - P[i]).dot(n_)
        if not collar(P[i]) and -0.015 < deep < 0.008 and d < 0.016 and P[i].z > low - 0.03 and kd.find(P[i])[2] > 0.012:
            tucked[i] = hit - n_ * 0.010
    left_ = [tuple(p.vertices) for p in shirt if p.index not in hidden]
    tree = BVHTree.FromPolygons(P + vestpts, left_ + [tuple(len(P) + i for i in t) for t in vesttris])
    print(f"[LOV] a new vest: {len(vesttris)} faces, {len(hidden - under_it)} of the shirt's under it gone, {len(tucked)} points of it tucked in")

# A strap a side. Round the chest from the side, theta 0 straight ahead (he faces -y), 90 up, 180 behind: how far out the
# shirt is that way at x; and pulled taut, straight over a hollow.
hub = mathutils.Vector((0, bone("spine_03").y - 0.01, bone("spine_03").z + 0.10))
def ray(x, th):
    d = mathutils.Vector((0, -math.cos(th), math.sin(th)))
    o = mathutils.Vector((x, hub.y, hub.z))
    hit = tree.ray_cast(o + d * 0.6, -d, 0.6)[0]
    return None if hit is None else (hit - o).length
def reach(x, th):
    near = [ray(x + dx, th) for dx in (-0.006, 0, 0.006)]
    return max((r for r in near if r is not None), default=None)
def end(front):
    """The angle at which the strap comes down to the belt."""
    for k in range(0, 85):
        th = math.radians(-k if front else 180 + k)
        r = ray(0.09, th)
        if r is None or hub.z + r * math.sin(th) < low:
            return th
    raise SystemExit("the belt not found")
a0, a1 = end(True), end(False)
def across(t):
    """Where its middle is, from his middle: wide on the chest, on the shoulder, closer behind."""
    return 0.092 + (0.100 - 0.092) * min(1, t / 0.45) if t < 0.45 else 0.100 - 0.040 * ((t - 0.45) / 0.55)
points, quads, normals = [], [], {}
for side in (1, -1):
    ths = [a0 + (a1 - a0) * i / 200 for i in range(201)]
    line = [[reach(side * (across(i / 200) + k * WIDE / 2), th) for k in (-1, 0, 1)] for i, th in enumerate(ths)]
    for k in range(3):                                      # a gap (the collar's) bridged, then smoothed, never inward
        col = [l[k] for l in line]
        known = [i for i, r in enumerate(col) if r is not None]
        col = [r if r is not None else col[min(known, key=lambda j: abs(j - i))] for i, r in enumerate(col)]
        for w in (12, 8, 5, 3, 2, 1):
            for i in range(w, 201 - w):                     # the straight line from a point before to one after
                t1, t, t2 = ths[i - w], ths[i], ths[i + w]
                taut = math.sin(t2 - t1) / (math.sin(t2 - t) / col[i - w] + math.sin(t - t1) / col[i + w])
                col[i] = max(col[i], taut)
        for i in range(201):
            line[i][k] = col[i] + CLEAR
            if math.sin(ths[i]) < -0.1:                     # and no lower than the belt it goes behind
                line[i][k] = min(line[i][k], (low - hub.z) / math.sin(ths[i]))
    at = lambda i, k, r: mathutils.Vector((side * (across(i / 200) + k * WIDE / 2), hub.y - math.cos(ths[i]) * r, hub.z + math.sin(ths[i]) * r))
    run = [0.0]
    for i in range(1, 201):
        run.append(run[-1] + (at(i, 0, line[i][1]) - at(i - 1, 0, line[i - 1][1])).length)
    base, rows = len(points), []
    for r in range(ROWS + 1):
        i = min(range(201), key=lambda i: abs(run[i] - run[-1] * r / ROWS))
        # under edge, outer edge, middle, outer edge, under edge
        rows.append([at(i, -1, line[i][0] - THICK), at(i, -1, line[i][0]), at(i, 0, line[i][1]), at(i, 1, line[i][2]), at(i, 1, line[i][2] - THICK)])
    for row in rows:
        points += row
    for r in range(ROWS):
        for c in range(4):
            q = [base + r * 5 + c, base + r * 5 + c + 1, base + (r + 1) * 5 + c + 1, base + (r + 1) * 5 + c]
            quads.append((q[::-1] if side > 0 else q, r, c, side))
for q, r, c, side in quads:
    A, B, C, D = (points[i] for i in q)
    n = (C - A).cross(D - B).normalized()
    normals[(r, c, side)] = n
# The outward side is the one away from him.
# (Each strap asked for itself: one of the two was inside out, and black.)
for one in {s for _, _, _, s in quads}:
    if sum(normals[(r, c, s)].dot(points[q[0]] - hub) for q, r, c, s in quads if c in (1, 2) and s == one) < 0:
        quads = [(q[::-1], r, c, s) if s == one else (q, r, c, s) for q, r, c, s in quads]
        normals = {k: -n if k[2] == one else n for k, n in normals.items()}

# Its cloth: the webbing's own, a square of it out of the biggest piece of the old straps in the atlas.
def tri(p):
    return [mathutils.Vector(uv[l].uv) for l in p.loop_indices][:3]
def inner(t):
    a, b, c = (t[1] - t[2]).length, (t[2] - t[0]).length, (t[0] - t[1]).length
    s = (a + b + c) / 2
    area = abs((t[1] - t[0]).cross(t[2] - t[0])) / 2 if len(t[0]) == 2 else 0
    return (area / s if s > 0 else 0), (t[0] * a + t[1] * b + t[2] * c) / max(a + b + c, 1e-9)
paint = bpy.data.images.load(mask.replace("_cloth", "_albedo"))
pw, ph = paint.size
ink = array.array("f", [0.0]) * (pw * ph * 4)
paint.pixels.foreach_get(ink)
bump = bpy.data.images.load(mask.replace("_cloth", "_normal"))
bump.colorspace_settings.name = "Non-Color"
bw, bh = bump.size
lean = array.array("f", [0.0]) * (bw * bh * 4)
bump.pixels.foreach_get(lean)
shut = bpy.data.images.load(mask.replace("_cloth", "_mask"))
shut.colorspace_settings.name = "Non-Color"
sw, sh = shut.size
dim = array.array("f", [0.0]) * (sw * sh * 4)
shut.pixels.foreach_get(dim)
def even(of, most=0.06):
    """The middle and the half-width of the biggest square of cloth in the atlas on these faces that is even to within most, else the evenest: a
    square with light and shade painted in it, laid again and again, was a checkerboard on the vest. And flat in the normal
    map: laid mirrored from row to row, one that leaned to a side leaned the other way in the next, and nowhere shut in (the mask's green): a strap laid with cloth from under another was black."""
    best = None
    for ps in faces.values():
        for p in ps:
            if p.vertices[0] not in of:
                continue
            r, m = inner(tri(p))
            h = r * 0.6
            if h * 2 * pw < 4:
                continue
            tone = [sum(ink[4 * (int((m.y + h * b / 3) * ph) * pw + int((m.x + h * a / 3) * pw)) + k] for k in range(3)) / 3 for a in range(-3, 4) for b in range(-3, 4)]
            mean = sum(tone) / len(tone)
            rough = (sum((t - mean) ** 2 for t in tone) / len(tone)) ** 0.5 / max(mean, 0.02)
            tilt = [0.0, 0.0]
            for a in range(-3, 4):
                for b in range(-3, 4):
                    k = 4 * (int((m.y + h * b / 3) * bh) * bw + int((m.x + h * a / 3) * bw))
                    tilt[0] += abs(lean[k] * 2 - 1) / 49
                    tilt[1] += abs(lean[k + 1] * 2 - 1) / 49
            open_ = [dim[4 * (int((m.y + h * b / 3) * sh) * sw + int((m.x + h * a / 3) * sw)) + 1] for a in range(-3, 4) for b in range(-3, 4)]
            rough = max(rough, max(tilt), max(open_) - min(open_), 0.9 - min(open_))
            key = (1, h) if rough <= most else (0, -rough)
            if best is None or key > best[0]:
                best = (key, rough, h, m, mean)
    return best[1:]
rough, half, mid, tone = even(straps)
print(f"[LOV] strap cloth: {2 * half * pw:.0f} texels, tone {tone:.2f}, uneven by {rough:.0%}")

# The weights: what the shirt under each point has, no more than four bones.
cloth_ = BVHTree.FromPolygons(P, [tuple(p.vertices) for p in shirt])
weights = []
for p in points:
    hit, _, f, _ = cloth_.find_nearest(p)
    weights.append(bones(shirt[f].vertices, hit))
strapped = len(points)
points += vestpts
weights += vestw

back = M.inverted()
tree_, version = parse_fbx.parse(src)
def kids(e, name):
    return [c for c in e.elems if c is not None and c.id == name]
objects = kids(tree_, b"Objects")[0]
body_ = [g for g in kids(objects, b"Geometry") if kids(g, b"Vertices") and len(kids(g, b"Vertices")[0].props[0]) == 3 * len(P)]
assert len(body_) == 1, f"{len(body_)} meshes with the body's points"
g = body_[0]
v = kids(g, b"Vertices")[0].props[0]
off = max((mathutils.Vector(v[3 * i:3 * i + 3]) - me.vertices[i].co).length for i in range(len(P)))
assert off < 1e-3 * max(1.0, max(map(abs, v))), f"the file's points are not Blender's ({off})"
first = len(P)
for i, q in tucked.items():
    v[3 * i:3 * i + 3] = array.array(v.typecode, back @ q)
for p in points:
    v.extend(back @ p)
idx = kids(g, b"PolygonVertexIndex")[0].props[0]
corners, polys, start, nth = [], 0, 0, 0
for c, i in enumerate(idx):
    if i < 0:
        if (~i) not in gone and nth not in hidden:
            corners += range(start, c + 1)
            polys += 1
        start = c + 1
        nth += 1
assert nth == len(me.polygons), f"{nth} faces in the file, {len(me.polygons)} in Blender"
was, kept = sum(i < 0 for i in idx), array.array(idx.typecode, [idx[c] for c in corners])
nl, ul = kids(g, b"LayerElementNormal")[0], kids(g, b"LayerElementUV")[0]
n, ni = kids(nl, b"Normals")[0].props[0], kids(nl, b"NormalsIndex")[0].props[0]
u, ui = kids(ul, b"UV")[0].props[0], kids(ul, b"UVIndex")[0].props[0]
nk, uk = array.array(ni.typecode, [ni[c] for c in corners]), array.array(ui.typecode, [ui[c] for c in corners])
R = back.to_3x3()
# The flat of it smooth from row to row, its two edges their own.
def shade(i, c, side):
    r = i % (5 * (ROWS + 1)) // 5
    like = [normals[k] for k in ((rr, cc, side) for rr in (r - 1, r) for cc in ((1, 2) if c in (1, 2) else (c,))) if k in normals]
    return (R @ sum(like, mathutils.Vector())).normalized()
for q, r, c, side in quads:
    for tri3 in ((0, 1, 2), (0, 2, 3)):
        for j, k in enumerate(tri3):
            i = q[k]
            kept.append(first + i if j < 2 else ~(first + i))
            nk.append(len(n) // 3)
            n.extend(shade(i, c, side))
            uk.append(len(u) // 2)
            row, col = i % (5 * (ROWS + 1)) // 5, i % 5
            u.extend((mid.x + half * (col / 2 - 1), mid.y + half * (2 * row / ROWS - 1)))
if vesttris:                                                # its cloth: the old vest's own nylon, off the atlas
    rough, half, mid, tone = even(vest)
    print(f"[LOV] vest cloth: {2 * half * pw:.0f} texels, tone {tone:.2f}, uneven by {rough:.0%}")
    # The square of cloth laid over it once, not tiled: tiled, each tile was mirrored and drew what lies by it in the atlas.
    xs, zs = [q.x for q in vestpts], [q.z for q in vestpts]
    once = lambda a, of: 2 * (a - min(of)) / (max(of) - min(of)) - 1
    for t in vesttris:
        for j, i in enumerate(t):
            kept.append(first + strapped + i if j < 2 else ~(first + strapped + i))
            nk.append(len(n) // 3)
            n.extend((R @ vestn[i]).normalized())
            uk.append(len(u) // 2)
            u.extend((mid.x + half * once(vestpts[i].x, xs), mid.y + half * once(vestpts[i].z, zs)))
kids(g, b"PolygonVertexIndex")[0].props[0] = kept
kids(nl, b"NormalsIndex")[0].props[0] = nk
kids(ul, b"UVIndex")[0].props[0] = uk
g.elems[:] = [c for c in g.elems if c is None or c.id != b"Edges"]

# The body's clusters: those bound to its skin.
links = [(c.props[1], c.props[2]) for c in kids(kids(tree_, b"Connections")[0], b"C")]
skins = {a for a, b in links if b == g.props[0]}
mine = {a for a, b in links if b in skins}
left = {n for w in weights for n in w}
for d in kids(objects, b"Deformer"):
    if d.props[0] not in mine or not kids(d, b"Indexes"):
        continue
    name = d.props[1].split(b"\x00")[0].decode()
    di, dw = kids(d, b"Indexes")[0], kids(d, b"Weights")[0]
    keep = [k for k, i in enumerate(di.props[0]) if i not in gone]
    di.props[0] = array.array(di.props[0].typecode, [di.props[0][k] for k in keep] + [first + i for i, w in enumerate(weights) if name in w])
    dw.props[0] = array.array(dw.props[0].typecode, [dw.props[0][k] for k in keep] + [w[name] for w in weights if name in w])
    left.discard(name)
assert not left, f"no weights in the file for {left}"

ADD = {b"Y": "add_int16", b"C": "add_char", b"B": "add_bool", b"Z": "add_int8", b"I": "add_int32", b"F": "add_float32", b"D": "add_float64", b"L": "add_int64",
       b"R": "add_bytes", b"S": "add_string", b"f": "add_float32_array", b"i": "add_int32_array", b"d": "add_float64_array",
       b"l": "add_int64_array", b"b": "add_bool_array", b"c": "add_byte_array"}
def copy(e):
    o = encode_bin.FBXElem(e.id)
    for kind, value in zip(e.props_type, e.props):
        getattr(o, ADD[bytes([kind])])(value)
    o.elems = [copy(c) for c in e.elems if c is not None]
    return o
encode_bin.write(dst, copy(tree_), version)
print(f"[LOV] {src.split('/')[-1]}: vest {len(vest)} points off, old straps {len(straps)} points off; {was} faces before, "
      f"{polys + 2 * len(quads) + len(vesttris)} now")
