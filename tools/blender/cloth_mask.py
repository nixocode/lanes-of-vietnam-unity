"""
Each man's cloth mask (PLAN §12.110a): where on him the weave's detail normal falls, in the alpha of
soldier_<side>_cloth.png (URP Lit's detail mask), baked in his atlas's own layout by soldier_rig.py's
own steps up to the atlas UVs, each material a constant: the uniform 1, webbing and hat cloth 0.6, a
flak vest 0.35, skin, hair, boots, steel and the rifle 0.

    Blender -b --factory-startup --python tools/blender/cloth_mask.py -- [us_a us_b ...]

It bakes his albedo again first and checks it against the shipped atlas: the same layout or nothing.
Written at 2048; shipped at 1024 (sips -Z 1024), and imported at 512.
"""
import os, sys
import bpy, numpy as np
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(ROOT, "tools", "blender"))
import soldier_rig as R
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Soldiers3D")
sides = (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) or list(R.SIDES)
WEAVE = {"fatigue": 1.0, "webbing": 0.6, "helmet_cover": 0.6, "hat_cloth": 0.6, "flakvest": 0.35}
for side in sides:
    spec = R.SIDES[side]
    arm, body = R.load(spec["src"])
    R.select_only([body])
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="DESELECT"); bpy.ops.object.mode_set(mode="OBJECT")
    gun = {i for i, m in enumerate(body.data.materials) if m and m.name in R.GUN_MATERIALS}
    for p in body.data.polygons:
        p.select = p.material_index in gun
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.separate(type="SELECTED"); bpy.ops.object.mode_set(mode="OBJECT")
    rifle = [o for o in bpy.context.selected_objects if o is not body][0]
    rifle.modifiers.clear(); rifle.vertex_groups.clear()
    for o in (body, rifle):
        used = {p.material_index for p in o.data.polygons}
        for i in reversed(range(len(o.data.materials))):
            if i not in used:
                o.data.materials.pop(index=i)
    R.push_vest(side, body)
    R.atlas_uv([body, rifle])
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    both = [body, rifle]
    mats = {m for o in both for m in o.data.materials if m}
    R.log(f"{side}: materials {sorted(m.name for m in mats)}")
    img = bpy.data.images.new("bake", R.ATLAS, R.ATLAS, alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    # The albedo once more, to check the layout against the shipped atlas.
    gains = R.albedo_gains(mats, spec.get("fatigue_to"), spec.get("tan"), spec.get("lift"), spec.get("shade"))
    restore = R.route(mats, "Base Color", gains); R.bake(both, "EMIT", img); restore()
    alb = R.pixels(img)[..., :3].copy()
    shipped = R.oiio.ImageInput.open(os.path.join(OUT, f"soldier_{side}_albedo.png"))
    had = shipped.read_image("float")[..., :3]; shipped.close()
    off = float(np.abs(R.to_srgb(alb) - had).mean())
    R.log(f"{side}: albedo against the shipped atlas, mean difference {off:.6f}")
    if off > 0.01:
        raise SystemExit(f"{side}: the layout is not the shipped atlas's; rebuild the men with soldier_rig.py first")
    # The mask: each material its constant.
    saved = {}
    for m in mats:
        p = R.principled(m); inp = p.inputs["Base Color"]
        saved[m.name] = [l.from_socket for l in inp.links]
        for l in list(inp.links): m.node_tree.links.remove(l)
        v = WEAVE.get(m.name, 0.0); inp.default_value = (v, v, v, 1)
    restore = R.route(mats, "Base Color"); R.bake(both, "EMIT", img); restore()
    w = R.pixels(img)[..., 0].copy()
    R.write_png(os.path.join(OUT, f"soldier_{side}_cloth.png"), np.dstack([w, w, w, w]))
    R.log(f"{side}: cloth covers {(w > 0.5).mean() * 100:.1f}% of the atlas")
    bpy.data.images.remove(img)
