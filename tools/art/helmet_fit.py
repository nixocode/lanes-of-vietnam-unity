"""
The steel helmet seated on the head (PLAN §12.173; the owner, 2026-12-22: "look at the head and helmet").

    Blender -b --factory-startup -P tools/art/helmet_fit.py -- <in.fbx> <out.fbx>

Every point of the helmet is the head bone's alone, so it never came off him: it was too big. 29 cm by 34 over a skull 16
across, with 10 cm of air over the crown, its rim level: a man who bowed his head showed the back of it bare. Here the
helmet, its band, its cover and its straps are made SCALE of their size, tipped TILT degrees back (the front rim over the
brow, the back one down on the nape) and set RIM over the head's joint.

The points and normals are changed inside the file, and nothing else in it: the rig, the weights, the atlas and the ids
Unity knows it by are what they were (an import and an export through Blender turns the bones). Refuses a file already done.
"""
import array
import collections
import math
import sys

import addon_utils
import bpy
import mathutils

SCALE, TILT, RIM = 0.84, 14.0, 0.047
WIDE = 0.27          # a helmet wider than this has not been fitted yet

addon_utils.enable("io_scene_fbx")
from io_scene_fbx import encode_bin, parse_fbx          # noqa: E402

src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
addon_utils.enable("io_scene_fbx")
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
body = bpy.data.objects["soldier"]
me, M = body.data, body.matrix_world
joint = arm.matrix_world @ arm.data.bones["head"].head_local
names = {g.index: g.name for g in body.vertex_groups}
P = [M @ v.co - joint for v in me.vertices]

# Its pieces, welded by where they are (the atlas splits them): those wholly the head's that are not his eyes, nor his skin
# and hair, which reach down his neck.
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
pieces = collections.defaultdict(list)
for i in range(len(P)):
    pieces[root(i)].append(i)
def heads(i):
    return all(names[g.group] == "head" or g.weight < 1e-4 for g in me.vertices[i].groups)
hat = set()
for vs in pieces.values():
    if all(heads(i) for i in vs) and max(abs(P[i].x) for i in vs) > 0.10:
        hat.update(vs)
wide = max(P[i].x for i in hat) - min(P[i].x for i in hat)
if wide < WIDE:
    sys.exit(f"[LOV] {src}: the helmet is {wide * 100:.1f} cm wide: fitted already")
rim = min(P[i].z for i in hat if abs(P[i].x) > 0.12)
turn = mathutils.Matrix.Rotation(math.radians(-TILT), 3, "X")          # he faces -y: the front up, the back down
def fit(p):
    return turn @ ((p - mathutils.Vector((0, 0, rim))) * SCALE) + mathutils.Vector((0, 0, RIM))
back = M.inverted()
new = {i: back @ (fit(P[i]) + joint) for i in hat}

tree, version = parse_fbx.parse(src)
def kids(e, name):
    return [c for c in e.elems if c is not None and c.id == name]
done = 0
R = (back.to_3x3() @ turn @ M.to_3x3()).normalized()
geoms = [g for g in kids(kids(tree, b"Objects")[0], b"Geometry") if kids(g, b"Vertices")]
for g in geoms:
    v = kids(g, b"Vertices")[0].props[0]
    if len(v) != 3 * len(P):
        continue
    off = max((mathutils.Vector(v[3 * i:3 * i + 3]) - me.vertices[i].co).length for i in range(len(P)))
    assert off < 1e-3 * max(1.0, max(map(abs, v))), f"the file's points are not Blender's ({off})"
    for i, p in new.items():
        v[3 * i:3 * i + 3] = array.array(v.typecode, p)
    idx = kids(g, b"PolygonVertexIndex")[0].props[0]
    for layer in kids(g, b"LayerElementNormal"):
        assert kids(layer, b"MappingInformationType")[0].props[0] == b"ByPolygonVertex"
        n = kids(layer, b"Normals")[0].props[0]
        ni = kids(layer, b"NormalsIndex")
        turned = set()
        for c, i in enumerate(idx):
            i = i if i >= 0 else ~i
            k = ni[0].props[0][c] if ni else c
            if i in hat and k not in turned:
                turned.add(k)
                n[3 * k:3 * k + 3] = array.array(n.typecode, R @ mathutils.Vector(n[3 * k:3 * k + 3]))
    done += 1
assert done == 1, f"{done} meshes with the body's points"

ADD = {b"Y": "add_int16", b"C": "add_char", b"B": "add_bool", b"Z": "add_int8", b"I": "add_int32", b"F": "add_float32", b"D": "add_float64", b"L": "add_int64",
       b"R": "add_bytes", b"S": "add_string", b"f": "add_float32_array", b"i": "add_int32_array", b"d": "add_float64_array",
       b"l": "add_int64_array", b"b": "add_bool_array", b"c": "add_byte_array"}
def copy(e):
    out = encode_bin.FBXElem(e.id)
    for kind, value in zip(e.props_type, e.props):
        getattr(out, ADD[bytes([kind])])(value)
    out.elems = [copy(c) for c in e.elems if c is not None]
    return out
encode_bin.write(dst, copy(tree), version)
q = [fit(P[i]) for i in hat]
print(f"[LOV] {src.split('/')[-1]}: {len(hat)} points; {wide * 100:.1f} cm wide to {(max(p.x for p in q) - min(p.x for p in q)) * 100:.1f}, "
      f"crown {max(P[i].z for i in hat) * 100:.1f} cm over the joint to {max(p.z for p in q) * 100:.1f}")
