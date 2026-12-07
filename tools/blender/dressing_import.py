"""
What stands about the field and the bases, sourced (the owner, 2026-12-06: the Sketchfab models of round 2, ASSETS.md;
2026-12-07: "keep working on additions to all maps").

    Blender -b --factory-startup --python tools/blender/dressing_import.py

Seven Sketchfab models, each CC BY 4.0 (ASSETS.md, "Sketchfab, round 2": author, address, hash; credited in the
game's settings), from the ignored SourceArt/sketchfab/<name>/<name>.glb. Each is set on the ground with its middle
over the origin and scaled to its real size. The two photoscans have the patch of ground they were scanned on cut
away round them. Each is then rebuilt at the triangles the game can afford (a scan of 64,000 is cut to 2,500: the field draws a score of them, and each again for every shadow it casts)
and what it looked like baked onto that from the original: its colour with the shade of its own hollows and the
ground under it, and the relief the cut took away as a normal map, on one 2048 x 1024 atlas, a 512 square each.

  dress_termite     a termite mound of red earth, 2.4 m (LZ X-Ray's clearing: "Termite Mound", Chaitanya Krishnan)
  dress_boulder     a mossy boulder, 2.4 m across ("Mossy Beach Boulder Photoscan", sixonetwo)
  dress_log         a fallen trunk, black with rot, 2.6 m ("Mossy old tree log", Julian Malik)
  dress_ammocrate   a wooden ammunition crate with rope handles, 0.95 m ("Old Ammo Crate", SuperMopsek)
  dress_stores      three crates under a tarpaulin, three drums and a camouflage net ("Crates And Barrels", SpatialNeglect)
  dress_jerrycans   four jerrycans in a row ("Game Ready Jerry Cans", Liam3D)
  dress_tent        a squad tent, 4.6 m square and 2.6 m to its ridge, without its guy lines ("Tent", VENIKAMEN)

Outputs, in Assets/_Project/Art/Structures/:
    dressing.fbx                                     the meshes above, each its origin on the ground under its middle
    dressing_albedo.png, dressing_normal.png (1024 x 512), dressing_mask.png (512 x 256)
    dressing.json                                    each one's length, width, height and triangles
And a picture of them all, Logs/dressing/dressing.png.
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import numpy as np  # noqa: E402

import firebase_mesh as fm  # noqa: E402

# The source models are not in a worktree's checkout (SourceArt/ is ignored): LOV_SOURCE_ART names the folder they are in.
SRC = os.path.join(os.environ.get("LOV_SOURCE_ART", os.path.join(fm.ROOT, "SourceArt")), "sketchfab")
OUT = fm.OUT
W, H, CELL = 2048, 1024, 512

# src: its folder; size: (which measure, metres) it is scaled to, or scale: by how much; crop: cut the scan's ground
# away; tris: what it is cut to (none: as it is); wrap: how a cut scan is laid on its square (round: about its
# height, as a label round a tin; top: from above), which keeps it in one piece where the angles of its faces would
# break it into thousands; match: the median colour (sRGB, 0-255) its square is brought to, where a model was lit or
# painted far from the game's light and the things it stands among, in its brightness alone, or with hue in its colour
# too (a channel at a time: a grey stone so treated turned violet where its moss was green); sat: how much of its
# colour it keeps (the scanned moss was a spring green that shone out of the dry season's grass); outward: its faces turned to face out (the
# boulder's scan faced in, and the game draws a face from its front only: it was the dark of its inside); box: faces further out than this from its middle (m) are dropped.
ITEMS = {
    # (The scan's laterite is lit orange: brought to the built mounds' red-brown, landing_zone_mesh.py's, beside which it stands.)
    "dress_termite": dict(src="termite", size=("height", 2.4), crop=True, tris=2500, wrap="round", match=(84, 60, 44), hue=True, outward=True),
    "dress_boulder": dict(src="boulder", size=("length", 2.4), crop=True, tris=1500, wrap="top", match=(88, 88, 70), sat=0.55, outward=True),
    "dress_log": dict(src="mossylog", size=("length", 2.6), tris=1200, match=(50, 43, 35), outward=True),
    "dress_ammocrate": dict(src="ammocrate", size=("length", 0.95), tris=700),
    "dress_stores": dict(src="crates", scale=0.85, tris=3500),
    "dress_jerrycans": dict(src="jerrycans", size=("height", 0.47), tris=1400),
    # (Its guy lines run out ten metres from it: the game has no room for them, and a line a pixel wide shimmers.)
    "dress_tent": dict(src="tent", scale=0.01, box=2.42, match=(60, 61, 41), tris=3000),
}
SMOOTH = 0.14


def log(msg):
    print(f"[dressing] {msg}", flush=True)


def bring(name, cfg):
    """The model as one mesh, on the ground with its middle over the origin, at its real size."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, cfg["src"], cfg["src"] + ".glb"))
    meshes = [o for o in bpy.data.objects if o not in before and o.type == "MESH" and len(o.data.polygons) > 0]
    for o in meshes:
        uvs = o.data.uv_layers
        keep = next((l.name for l in uvs if l.active_render), uvs[0].name if uvs else None)
        for l in [l for l in uvs if l.name != keep]:
            uvs.remove(l)
        if uvs:
            uvs[0].name = "UVMap"
    for o in [o for o in bpy.context.view_layer.objects if o]:
        o.select_set(o in meshes)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    for o in [o for o in bpy.data.objects if o not in before and o != obj]:
        bpy.data.objects.remove(o, do_unlink=True)
    obj.name = obj.data.name = name + "_source"
    me = obj.data
    co = np.array([v.co[:] for v in me.vertices], np.float64)
    if cfg.get("scale"):
        co *= cfg["scale"]
    if cfg.get("crop"):
        # A scan stands on the ground it was scanned on: its middle and its reach are those of what stands above the
        # lowest third of it (all but the farthest twentieth: a stray stalk), and every face further out than that,
        # and a little, is the ground's.
        lo, hi = co[:, 2].min(), co[:, 2].max()
        body = co[co[:, 2] > lo + 0.3 * (hi - lo)]
        mid = body[:, :2].mean(0)
        reach = np.percentile(np.linalg.norm(body[:, :2] - mid, axis=1), 95) * 1.12
        far = np.linalg.norm(co[:, :2] - mid, axis=1) > reach
        drop_faces(obj, far)
        co = np.array([v.co[:] for v in me.vertices], np.float64) * (cfg.get("scale") or 1)
    if cfg.get("box"):
        mid = (co[:, :2].max(0) + co[:, :2].min(0)) / 2
        drop_faces(obj, np.abs(co[:, :2] - mid).max(1) > cfg["box"])
        co = np.array([v.co[:] for v in me.vertices], np.float64) * (cfg.get("scale") or 1)
    co[:, :2] -= (co[:, :2].max(0) + co[:, :2].min(0)) / 2
    # (A scan's cut edge is ragged: it stands on the most of it, not on its lowest point.)
    co[:, 2] -= np.percentile(co[:, 2], 2) if cfg.get("crop") else co[:, 2].min()
    if cfg.get("size"):
        kind, metres = cfg["size"]
        now = co[:, 2].max() if kind == "height" else np.ptp(co[:, :2], 0).max()
        co *= metres / now
    me.vertices.foreach_set("co", co.astype(np.float32).ravel())
    me.update()
    if cfg.get("outward"):
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        me.update()
    for mat in me.materials:
        if mat and mat.use_nodes:
            for n in mat.node_tree.nodes:
                if n.type == "BSDF_PRINCIPLED":
                    for l in list(n.inputs["Metallic"].links):
                        mat.node_tree.links.remove(l)
                    n.inputs["Metallic"].default_value = 0.0
    log(f"{name}: {len(me.polygons)} faces, {np.ptp(co, 0).round(2)} m")
    return obj


def drop_faces(obj, vert_mask):
    """Remove every face with a vertex the mask marks, and what is left loose."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    gone = [f for f in bm.faces if any(vert_mask[v.index] for v in f.verts)]
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def low(name, src, cfg, cell):
    """What the game draws: the model cut to its triangles, unwrapped into its square of the atlas."""
    obj = src.copy()
    obj.data = src.data.copy()
    obj.name = obj.data.name = name
    bpy.context.scene.collection.objects.link(obj)
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    if cfg.get("tris") and tris > cfg["tris"]:
        # (A scan comes in pieces, each with its own edge along the others': welded first, or the cut opens them.)
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.004)
        bm.to_mesh(obj.data)
        bm.free()
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        m = obj.modifiers.new("cut", "DECIMATE")
        m.ratio = cfg["tris"] / tris
        for o in [o for o in bpy.context.view_layer.objects if o]:
            o.select_set(o is obj)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier="cut")
    me = obj.data
    me.materials.clear()
    mat = bpy.data.materials.new("bake " + name)
    mat.use_nodes = True
    me.materials.append(mat)
    for l in list(me.uv_layers):
        me.uv_layers.remove(l)
    me.uv_layers.new(name="atlas")
    layer = me.uv_layers["atlas"]
    if cfg.get("wrap"):
        uv = wrapped(me, cfg["wrap"])
    else:
        for o in [o for o in bpy.context.view_layer.objects if o]:
            o.select_set(o is obj)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004, area_weight=0.0, correct_aspect=True, scale_to_bounds=True)
        bpy.ops.object.mode_set(mode="OBJECT")
        layer = me.uv_layers["atlas"]
        uv = np.empty(len(me.loops) * 2, np.float32)
        layer.data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
    cols, pad = W // CELL, 6 / CELL
    cx, cy = cell % cols, cell // cols
    uv[:, 0] = (cx + pad + uv[:, 0] * (1 - 2 * pad)) * CELL / W
    uv[:, 1] = (cy + pad + uv[:, 1] * (1 - 2 * pad)) * CELL / H
    layer.data.foreach_set("uv", uv.ravel())
    for p in me.polygons:
        p.use_smooth = True
    return obj


def wrapped(me, how):
    """Each corner of each face laid out by where it is: round its height (u the way round, v up), or from above."""
    co = np.array([v.co[:] for v in me.vertices], np.float64)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    p = co[vi]
    if how == "top":
        lo, hi = p[:, :2].min(0), p[:, :2].max(0)
        return ((p[:, :2] - lo) / (hi - lo).max()).astype(np.float32)
    u = (np.arctan2(p[:, 1], p[:, 0]) / (2 * math.pi)) % 1.0
    # A face across the seam has corners at both ends of the way round: those at the start go round once more.
    start = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", start)
    count = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_total", count)
    for s, n in zip(start, count):
        f = u[s:s + n]
        if f.max() - f.min() > 0.5:
            f[f < 0.5] += 1.0
    v = (p[:, 2] - p[:, 2].min()) / np.ptp(p[:, 2])
    return np.column_stack([u / u.max(), v]).astype(np.float32)


def bake_onto(lo, hi, kind, img, first, size, samples=4, passes=None):
    """One pass of what the original looks like, onto the low mesh's square of an atlas."""
    nt = lo.data.materials[0].node_tree
    t = nt.nodes.get("bake target") or nt.nodes.new("ShaderNodeTexImage")
    t.name = "bake target"
    t.image = img
    nt.nodes.active = t
    for o in [o for o in bpy.context.view_layer.objects if o]:
        o.select_set(o is lo or o is hi)
    bpy.context.view_layer.objects.active = lo
    sc = bpy.context.scene
    sc.cycles.samples = samples
    b = sc.render.bake
    b.use_selected_to_active = True
    b.cage_extrusion = 0.02 * size
    b.max_ray_distance = 0.1 * size
    b.margin = 6
    b.use_clear = first
    if kind == "NORMAL":
        b.normal_space = "TANGENT"
    bpy.ops.object.bake(type=kind, **({"pass_filter": passes} if passes else {}))


def pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)[::-1].copy()


def main():
    sc = fm.setup()
    os.makedirs(OUT, exist_ok=True)
    seen = os.path.join(fm.ROOT, "Logs", "dressing")
    os.makedirs(seen, exist_ok=True)
    bpy.ops.mesh.primitive_plane_add(size=400, location=(60, 0, 0))
    ground = bpy.context.object
    ground.name = "ground"
    gm = bpy.data.materials.new("ground")
    gm.use_nodes = True
    next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.12, 0.10, 0.06, 1)
    ground.data.materials.append(gm)

    imgs = {}
    for k in ("colour", "normal", "ao"):
        imgs[k] = bpy.data.images.new("bake " + k, W, H, alpha=True, float_buffer=True)
        imgs[k].colorspace_settings.name = "Non-Color"
    los, info = [], {}
    for i, (name, cfg) in enumerate(ITEMS.items()):
        hi = bring(name, cfg)
        lo = low(name, hi, cfg, i)
        # Each apart from the others, so that none shades another.
        hi.location = lo.location = (i * 20.0, 0, 0)
        bpy.context.view_layer.update()
        co = np.array([v.co[:] for v in lo.data.vertices])
        size = float(np.ptp(co, 0).max())
        bake_onto(lo, hi, "DIFFUSE", imgs["colour"], i == 0, size, passes={"COLOR"})
        bake_onto(lo, hi, "NORMAL", imgs["normal"], i == 0, size)
        bake_onto(lo, hi, "AO", imgs["ao"], i == 0, size, samples=64)
        tris = sum(len(p.vertices) - 2 for p in lo.data.polygons)
        info[name] = dict(length=round(float(np.ptp(co[:, 0])), 2), width=round(float(np.ptp(co[:, 1])), 2),
                          height=round(float(co[:, 2].max()), 2), triangles=tris)
        log(f"{name}: {info[name]}")
        bpy.data.objects.remove(hi, do_unlink=True)
        los.append(lo)

    colour = pixels(imgs["colour"])[..., :3]
    normal = pixels(imgs["normal"])[..., :3]
    ao = pixels(imgs["ao"])[..., 0]
    used = colour.sum(-1) > 1e-5
    albedo = colour * (0.6 + 0.4 * np.clip(ao * 1.3, 0, 1))[..., None]
    cols = W // CELL
    for i, cfg in enumerate(ITEMS.values()):
        if not cfg.get("match"):
            continue
        cx, cy = i % cols, i // cols
        cell = albedo[H - CELL * (cy + 1):H - CELL * cy, CELL * cx:CELL * (cx + 1)]
        mask = used[H - CELL * (cy + 1):H - CELL * cy, CELL * cx:CELL * (cx + 1)]
        want = np.array(cfg["match"]) / 255.0
        want = np.where(want <= 0.04045, want / 12.92, ((want + 0.055) / 1.055) ** 2.4)
        have = np.maximum(np.median(cell[mask], 0), 1e-4)
        if cfg.get("hue"):
            cell *= want / have
        else:
            lum = np.array([0.2126, 0.7152, 0.0722])
            cell *= (want @ lum) / (have @ lum)
        if cfg.get("sat") is not None:
            grey = (cell @ np.array([0.2126, 0.7152, 0.0722]))[..., None]
            cell[...] = grey + cfg["sat"] * (cell - grey)
    lum = albedo @ np.array([0.2126, 0.7152, 0.0722])
    log(f"atlas {W} x {H}, {used.mean() * 100:.0f}% used, albedo median {np.median(lum[used]):.3f}")
    fm.write_png(os.path.join(OUT, "dressing_albedo.png"), fm.to_srgb(albedo))
    nn = fm.smaller(normal, 2) * 2 - 1
    nn = nn / np.maximum(np.linalg.norm(nn, axis=-1, keepdims=True), 1e-4) * 0.5 + 0.5
    nn[~fm.smaller(used[..., None].astype(np.float32), 2)[..., 0].astype(bool)] = (0.5, 0.5, 1.0)
    fm.write_png(os.path.join(OUT, "dressing_normal.png"), nn)
    # (The shade of its hollows is in its colour already: the mask's occlusion only deepens it a little.)
    occ = 0.7 + 0.3 * np.clip(ao * 1.3, 0, 1)
    fm.write_png(os.path.join(OUT, "dressing_mask.png"), fm.smaller(np.dstack([np.zeros_like(ao), occ, np.zeros_like(ao), np.full_like(ao, SMOOTH)]), 4))

    final = bpy.data.materials.new("dressing")
    final.use_nodes = True
    tex = final.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(OUT, "dressing_albedo.png"))
    bsdf = next(n for n in final.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    final.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    for lo in los:
        lo.data.materials.clear()
        lo.data.materials.append(final)
    # To look at: in a row, as they were baked.
    for i, lo in enumerate(los):
        lo.location = (i * 4.6 - 13.8, 0, 0)
    fm.look(sc, los + [ground], os.path.join(seen, "dressing.png"), at=(0, 0, 0.8), eye=(0, -30, 8), lens=32)

    for lo in los:
        lo.location = (0, 0, 0)
    bpy.context.view_layer.update()
    for o in [o for o in bpy.context.view_layer.objects if o]:
        o.select_set(o in los)
    bpy.context.view_layer.objects.active = los[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "dressing.fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             bake_anim=False, mesh_smooth_type="OFF", path_mode="STRIP")
    with open(os.path.join(OUT, "dressing.json"), "w") as f:
        json.dump(info, f, indent=1)
        f.write("\n")
    log(f"wrote {OUT}/dressing.fbx")


if __name__ == "__main__":
    main()
