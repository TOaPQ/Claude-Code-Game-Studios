# PROTOTYPE - NOT FOR PRODUCTION
# Turns CC0 glTF models (Kenney, Quaternius) into the OBJ + colour-named materials the
# prototype loads (see Assets/Scripts/Core/Models.cs). Textured palettes are baked into
# one c_rrggbb material per colour, so Unity needs no textures and the runtime tint works.
#
# The source files must be plain glTF (no meshopt compression). Decompress first with
#   gltf-transform copy in.glb out.glb
# Run from the prototype folder:
#   blender -b -P tools/import_cc0.py -- --src <folder of plain .glb> [--preview <folder>]
# Licences and sources: Assets/Resources/Models/PROVENANCE.md

import bpy, bmesh, colorsys, math, os, sys
from collections import Counter
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Models")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SRC = argv[argv.index("--src") + 1]
PREVIEW = argv[argv.index("--preview") + 1] if "--preview" in argv else None
ONLY = argv[argv.index("--only") + 1].split(",") if "--only" in argv else None

# out name, source file, fit (axis in Unity terms: h = height, l = length along z, w = width along x), size,
# tint rule, extra yaw in degrees (to face +z in Unity), pose (animation name baked into the mesh)
JOBS = [
    # people: torso colour becomes the per-person tint (party colours in 파이널 콜)
    ("person_a", "mini_male_a", "h", 1.52, "shirt:319a74", 0, "idle"),
    ("person_b", "mini_female_c", "h", 1.46, "shirt:617dcf", 0, "idle"),
    ("person_c", "mini_male_b", "h", 1.54, "shirt:e25d49", 0, "idle"),
    ("person_d", "mini_female_b", "h", 1.44, "shirt:ffab42", 0, "idle"),
    ("person_e", "mini_male_d", "h", 1.50, "shirt:3f3f46", 0, "idle"),
    ("person_f", "mini_female_d", "h", 1.47, "shirt:71778e", 0, "idle"),
    ("staff", "mini_male_c", "h", 1.55, None, 0, "idle"),          # the one in a uniform and cap
    # riders: seated, hands forward on the bars; origin at the hip
    ("rider", "mini_male_a", "h", 1.35, "shirt:319a74", 0, "drive"),
    ("rider_b", "mini_female_c", "h", 1.30, "shirt:617dcf", 0, "drive"),
    ("rider_c", "mini_male_e", "h", 1.35, "shirt:e6e6ef", 0, "drive"),
    # traffic for 떼라이딩: the most common body colour becomes the tint
    ("car", "sedan", "l", 4.3, "largest", 0),
    ("car_suv", "suv", "l", 4.6, "largest", 0),
    ("car_hatch", "hatchback_sports", "l", 4.1, "largest", 0),
    ("car_van", "van", "l", 4.9, "largest", 0),
    ("car_taxi", "taxi", "l", 4.4, None, 0),
    # city (our own night buildings stay: these daytime blocks stretch badly to the lots)
    # mountain road for 떼라이딩: boulders, a log and roadside rock (the deer is modelled in make_models.py)
    ("rock", "rock_large", "w", 2.4, None, 0),
    ("rock_tall", "rock_tall", "h", 6.0, None, 0),
    ("log", "log", "h", 0.7, None, 0),
    ("stump", "stump", "h", 0.6, None, 0),
    # trees: the pastel source greens wash out at night, so they are deepened (see SHADE)
    ("tree", "tree_oak", "h", 5.0, None, 0),
    ("tree_pine", "tree_pine_tall", "h", 6.5, None, 0),
    ("tree_fat", "tree_fat", "h", 4.2, None, 0),
]


# per-model colour adjustment: (brightness, saturation boost)
SHADE = {"rock": (0.8, 0.45), "rock_tall": (0.75, 0.45), "tree": (0.62, 1.5), "tree_pine": (0.55, 1.5), "tree_fat": (0.6, 1.5)}


def shade(rgb, k):
    if not k:
        return rgb
    b, sat = k
    m = sum(rgb) / 3
    return tuple(max(0.0, min(1.0, (m + (c - m) * sat) * b)) for c in rgb)


def srgb(c):
    return c * 12.92 if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055


def hexcol(rgb):
    return "%02x%02x%02x" % tuple(max(0, min(255, int(round(v * 255)))) for v in rgb[:3])


mats = {}


def mat(name):
    if name in mats:
        return mats[name]
    m = bpy.data.materials.new(name)
    rgb = (0.22, 0.84, 1.0) if name == "tint" else tuple((int(name[2:][i:i + 2], 16) / 255.0) ** 2.2 for i in (0, 2, 4))
    m.diffuse_color = (*rgb, 1)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = 0.7
    mats[name] = m
    return m


def material_reader(m):
    """Returns a function (face, uv_layer) -> sRGB colour for one source material."""
    img, base = None, (0.8, 0.8, 0.8)
    if m and m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == "TEX_IMAGE" and n.image:
                img = n.image
            if n.type == "BSDF_PRINCIPLED":
                base = tuple(n.inputs["Base Color"].default_value)[:3]
    if img is None:
        c = tuple(srgb(v) for v in base)
        return lambda f, uv: c
    w, h = img.size
    px = list(img.pixels)
    linear = img.colorspace_settings.name != "sRGB"

    def read(f, uv):
        us = [l[uv].uv for l in f.loops]
        u = sum(p.x for p in us) / len(us) % 1.0
        v = sum(p.y for p in us) / len(us) % 1.0
        x, y = min(w - 1, int(u * w)), min(h - 1, int(v * h))
        i = (y * w + x) * 4
        c = px[i:i + 3]
        return tuple(srgb(k) for k in c) if linear else tuple(c)
    return read


def load(path, pose=None):
    """Imports a glTF and leaves its meshes frozen in world space. Returns (meshes, hip position or None)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats.clear()
    bpy.ops.import_scene.gltf(filepath=path)
    hip = None
    for a in [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]:
        act = next((x for x in bpy.data.actions if pose and x.name.split("_")[0] == pose), None)
        if a.animation_data is None:
            a.animation_data_create()
        a.animation_data.action = act
        bpy.context.scene.frame_set(int(act.frame_range[0]) if act else 0)
        if act is None:
            a.data.pose_position = "REST"
        b = a.pose.bones.get("torso")
        if b:
            hip = a.matrix_world @ b.head
    meshes = []
    for o in list(bpy.context.scene.objects):
        if o.type != "MESH" or o.name.lower().startswith("ico"):   # Icosphere: a helper (bounds or shadow), not art
            continue
        meshes.append(o)
    # freeze every mesh in its rest pose and world transform
    for o in meshes:
        bpy.context.view_layer.objects.active = o
        for md in list(o.modifiers):
            if md.type == "ARMATURE" and pose:
                bpy.ops.object.modifier_apply(modifier=md.name)   # bake the pose into the mesh
            else:
                o.modifiers.remove(md)
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    for o in list(bpy.context.scene.objects):
        if o not in meshes:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.make_single_user(object=True, obdata=True)   # Kenney cars share one wheel mesh four times
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return meshes, hip


def bake(o, tint_rule, adjust=None):
    """Gives every face of o a colour-named material read from its source material."""
    me = o.data
    readers = [material_reader(s.material) for s in o.material_slots] or [lambda f, uv: (0.8, 0.8, 0.8)]
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.active
    cols = []
    for f in bm.faces:
        r = readers[min(f.material_index, len(readers) - 1)]
        cols.append(hexcol(shade(r(f, uv) if uv else r(f, None), adjust)))
    bm.free()
    return cols


def tint_colour(objs, cols_per_obj, rule):
    """Colours that take the runtime tint. "shirt:rrggbb" picks every palette shade of that shirt colour
    (the Kenney palette shades one cloth in several steps); "largest" picks the biggest saturated colour."""
    if rule is None:
        return set()
    used = Counter()
    for o, cols in zip(objs, cols_per_obj):
        for p, c in zip(o.data.polygons, cols):
            used[c] += p.area
    if rule == "largest":
        for c, _ in used.most_common():
            r, g, b = (int(c[i:i + 2], 16) for i in (0, 2, 4))
            if max(r, g, b) - min(r, g, b) >= 40:   # skip glass, tyres, bumpers
                return {c}
        return set()
    seed = [int(rule[6:][i:i + 2], 16) for i in (0, 2, 4)]
    h0, s0, v0 = colorsys.rgb_to_hsv(*(x / 255 for x in seed))
    group = set()
    for c in used:
        rgb = [int(c[i:i + 2], 16) for i in (0, 2, 4)]
        h, sat, v = colorsys.rgb_to_hsv(*(x / 255 for x in rgb))
        near = sum(abs(x - y) for x, y in zip(rgb, seed)) < 50
        shade = s0 > 0.3 and abs(sat - s0) < 0.2 and min(abs(h - h0), 1 - abs(h - h0)) < 0.03
        if near or shade:
            group.add(c)
    return group


def convert(out, src, fit, size, rule, yaw, pose=None):
    objs, hip = load(os.path.join(SRC, src + ".glb"), pose)
    cols = [bake(o, rule, SHADE.get(out)) for o in objs]
    tint = tint_colour(objs, cols, rule)
    zlo = min(v.co.z for o in objs for v in o.data.vertices)
    zhi = max(v.co.z for o in objs for v in o.data.vertices)
    for o, cs in zip(objs, cols):
        # a shirt colour above the shoulders is a beard, hair band or eye: keep its own colour
        keys = ["tint" if c in tint and (rule is None or not rule.startswith("shirt") or
                (p.center.z - zlo) / max(1e-6, zhi - zlo) < 0.55) else "c_" + c
                for p, c in zip(o.data.polygons, cs)]
        o.data.materials.clear()
        names = sorted(set(keys))
        for n in names:
            o.data.materials.append(mat(n))
        idx = {n: i for i, n in enumerate(names)}
        for p, k in zip(o.data.polygons, keys):
            p.material_index = idx[k]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    o = bpy.context.object
    o.name = o.data.name = out
    # glTF +z (forward) lands on Blender -y, which the exporter writes as Unity +z, so only extra yaw is needed
    if yaw:
        o.rotation_euler = (0, 0, math.radians(yaw))
        bpy.ops.object.transform_apply(rotation=True)
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    lo = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
    hi = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    dim = hi - lo
    if fit == "unit":
        sc = (1 / dim.x, 1 / dim.y, 1 / dim.z)   # code scales city blocks to the lot
    else:
        k = size / {"h": dim.z, "l": dim.y, "w": dim.x}[fit]
        # chibi people are nearly as wide as tall (big head, arms out): slim them so queues and seats do not overlap
        sc = (k * 0.78, k, k) if out.startswith(("person", "staff", "rider")) else (k, k, k)
    # stand it on the origin, centred; a rider sits with its hip on the origin
    o.location = (-hip.x, -hip.y, -hip.z) if out.startswith("rider") and hip else (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)
    bpy.ops.object.transform_apply(location=True)
    o.scale = sc
    bpy.ops.object.transform_apply(scale=True)
    bpy.ops.object.shade_flat()
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.obj_export(filepath=os.path.join(OUT, out + ".obj"), export_selected_objects=True,
                          forward_axis="NEGATIVE_Z", up_axis="Y", export_materials=True,
                          export_normals=True, export_uv=False, export_triangulated_mesh=True)
    print("wrote", out, "from", src, "tint", tint, "size", tuple(round(d * s, 2) for d, s in zip(dim, sc)))
    if PREVIEW:
        render(o, out)


def render(o, name):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 24
    sc.cycles.use_denoising = False
    sc.render.resolution_x = sc.render.resolution_y = 360
    bpy.ops.object.light_add(type="SUN", rotation=(0.9, 0.2, 0.6))
    bpy.context.object.data.energy = 3.5
    bpy.ops.object.camera_add()
    cam = bpy.context.object
    sc.camera = cam
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.25, 0.28, 0.38, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 1.2
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    lo = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
    hi = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    mid, size = (lo + hi) / 2, (hi - lo).length
    cam.location = mid + Vector((-0.9, -1.25, 0.6)).normalized() * size * 1.35   # front-left as Unity sees it
    cam.rotation_euler = (mid - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(PREVIEW, name + ".png")
    bpy.ops.render.render(write_still=True)


for job in JOBS:
    if ONLY is None or job[0] in ONLY:
        convert(*job)
print("cc0 models written to", os.path.abspath(OUT))
