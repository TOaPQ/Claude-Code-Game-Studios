# PROTOTYPE - NOT FOR PRODUCTION
# Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
#
# Builds every model the game uses and writes them as OBJ into Assets/Resources/Models.
#   blender -b -P tools/make_models.py            (add "-- --preview out.png" for a test render)
# Nothing is downloaded: all shapes are made here, so there is no third-party asset licence.
# Sizes are in Unity units and mirror Assets/Scripts/Data.cs (HalfW, EdgeZ, GutZ, ...).
# Unity reads OBJ with X flipped, so a Unity point (X, Y, Z) is built at Blender (-X, -Z, Y).
import bpy, bmesh, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Models")
HW, EZ, GZ, WZ, ST, TF, TZ, THICK = 6.0, 13.0, 10.0, 0.5, 1.2, -3.4, 16.6, 0.17

FONTS = [
    "/usr/share/fonts/truetype/nanum/NanumSquareRoundEB.ttf",
    "/usr/share/fonts/truetype/nanum/NanumSquareRoundB.ttf",
    "/usr/share/fonts/truetype/nanum/NanumGothicBold.ttf",
    "C:/Windows/Fonts/malgunbd.ttf",
    "/System/Library/Fonts/AppleSDGothicNeo.ttc",
]
FONT = None
for f in FONTS:
    if os.path.exists(f):
        FONT = bpy.data.fonts.load(f)
        break

PREVIEW_COL = {
    "Cabinet": (0.45, 0.03, 0.07), "CabinetDark": (0.05, 0.02, 0.04), "Gold": (0.9, 0.6, 0.15),
    "Chrome": (0.8, 0.82, 0.86), "Felt": (0.03, 0.25, 0.17), "Bulb": (1, 0.9, 0.6), "Neon": (1, 0.8, 0.2),
    "Glass": (0.03, 0.04, 0.08), "Black": (0.01, 0.01, 0.02), "WheelA": (0.8, 0.1, 0.25), "WheelB": (0.1, 0.5, 0.6),
    "WheelC": (0.95, 0.6, 0.05), "WheelD": (0.15, 0.6, 0.3), "Face": (0.7, 0.4, 0.2), "Emblem": (0.95, 0.75, 0.5),
}


def U(x, y, z):
    return (-x, -z, y)


def mat(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        c = PREVIEW_COL.get(name, (0.5, 0.5, 0.5))
        m.diffuse_color = (c[0], c[1], c[2], 1)
        m.use_nodes = True
        b = m.node_tree.nodes.get("Principled BSDF")
        if b:
            b.inputs["Base Color"].default_value = (c[0], c[1], c[2], 1)
            if name in ("Gold", "Chrome", "Face", "Emblem"):
                b.inputs["Metallic"].default_value = 1.0
                b.inputs["Roughness"].default_value = 0.25
            if name in ("Bulb", "Neon"):
                b.inputs["Emission Color" if "Emission Color" in b.inputs else "Emission"].default_value = (c[0], c[1], c[2], 1)
                b.inputs["Emission Strength"].default_value = 3.0
    return m


def reset():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)


def finish(o, material, bevel=0.0, split=35):
    """Applies scale, an optional bevel, hard-edge splitting and smooth shading; assigns the material."""
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if bevel > 0:
        mod = o.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        mod.limit_method = "ANGLE"
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if split:
        mod = o.modifiers.new("split", "EDGE_SPLIT")
        mod.split_angle = math.radians(split)
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.shade_smooth()
    o.data.materials.clear()
    o.data.materials.append(mat(material))
    return o


def box(center, size, material, bevel=0.04):
    bpy.ops.mesh.primitive_cube_add(size=1, location=U(*center))
    o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    return finish(o, material, bevel)


def cyl(center, radius, height, material, axis="y", verts=32, bevel=0.0):
    """axis is the Unity axis the cylinder runs along."""
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=height, location=U(*center))
    o = bpy.context.active_object
    if axis == "z":
        o.rotation_euler = (math.pi / 2, 0, 0)
    elif axis == "x":
        o.rotation_euler = (0, math.pi / 2, 0)
    return finish(o, material, bevel)


def ball(center, radius, material, seg=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, radius=radius, location=U(*center))
    return finish(bpy.context.active_object, material, 0, 0)


def text(body, center, size, depth, material, flat=False, flip=False):
    """Extruded text. flat=True lies on a coin face (Unity +Y, or -Y with flip); otherwise it faces the player (+Z)."""
    if FONT is None:
        return None
    cu = bpy.data.curves.new("txt", "FONT")
    cu.body = body
    cu.font = FONT
    cu.size = size
    cu.align_x = "CENTER"
    cu.align_y = "CENTER"
    cu.extrude = depth / 2
    cu.resolution_u = 3
    o = bpy.data.objects.new("txt", cu)
    bpy.context.collection.objects.link(o)
    o.location = U(*center)
    if flat:
        o.rotation_euler = (math.pi, 0, 0) if flip else (0, 0, 0)
    else:
        o.rotation_euler = (math.pi / 2, 0, 0)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.active_object
    return finish(o, material, 0, 30)


def lathe(profile, material, n=40):
    """Spins a (radius, height) profile around the up axis. A radius of 0 closes the shape."""
    bm = bmesh.new()
    rings = []
    for r, h in profile:
        if r <= 1e-6:
            rings.append([bm.verts.new((0, 0, h))])
        else:
            rings.append([bm.verts.new((r * math.cos(i * 2 * math.pi / n), r * math.sin(i * 2 * math.pi / n), h)) for i in range(n)])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                bm.faces.new((a[0], b[i], b[j]))
            elif len(b) == 1:
                bm.faces.new((a[i], b[0], a[j]))
            else:
                bm.faces.new((a[i], b[i], b[j], a[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("lathe")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("lathe", me)
    bpy.context.collection.objects.link(o)
    return finish(o, material, 0, 35)


def join(objs, name):
    objs = [o for o in objs if o is not None]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    o.data.name = name
    return o


def export(o, name):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.wm.obj_export(
        filepath=os.path.join(OUT, name + ".obj"), export_selected_objects=True,
        forward_axis="NEGATIVE_Z", up_axis="Y", export_materials=True, export_normals=True,
        export_uv=True, export_triangulated_mesh=True, apply_modifiers=True)
    print("wrote", name, len(o.data.vertices), "verts")


# ---------------------------------------------------------------- coins

COINS = {  # id: (radius, emblem)
    "copper": (0.50, "1"), "silver": (0.50, "3"), "gold": (0.55, "8"),
    "seed": (0.50, "씨"), "water": (0.46, "물"), "tree": (0.85, "나무"),
    "rabbit": (0.50, "토"), "cat": (0.55, "냥"), "rat": (0.42, "쥐"),
    "tnt": (0.55, "폭"), "multi": (0.55, "×"), "star": (0.55, "단"),
}


def coin(cid, r, glyph):
    t, rim, dip, bev = THICK, 0.1 * r / 0.5, 0.024, 0.02
    prof = [(0, t / 2 - dip), (r - rim - 0.02, t / 2 - dip), (r - rim, t / 2), (r - bev, t / 2), (r, t / 2 - bev),
            (r, -t / 2 + bev), (r - bev, -t / 2), (r - rim, -t / 2), (r - rim - 0.02, -t / 2 + dip), (0, -t / 2 + dip)]
    parts = [lathe(prof, "Face", 40)]
    size = (r - rim) * (1.5 if len(glyph) == 1 else 0.82)
    for flip in (False, True):
        y = (t / 2 - dip / 2) * (-1 if flip else 1)
        parts.append(text(glyph, (0, y, 0), size, dip, "Emblem", flat=True, flip=flip))
    # a ring of small studs just inside the rim, so plain coins do not look like blank discs
    n = 16
    for i in range(n):
        a = i * 2 * math.pi / n
        rr = r - rim - 0.07
        for s in (1, -1):
            bpy.ops.mesh.primitive_uv_sphere_add(segments=6, ring_count=3, radius=0.028, location=(rr * math.cos(a), rr * math.sin(a), s * (t / 2 - dip)))
            parts.append(finish(bpy.context.active_object, "Emblem", 0, 0))
    return join(parts, "coin_" + cid)


# ---------------------------------------------------------------- machine

def bulbs(points, r=0.16):
    return [ball(p, r, "Bulb", 8) for p in points]


def machine():
    p = []
    # board and its front trim
    p.append(box((0, -0.3, EZ / 2), (HW * 2, 0.6, EZ), "Felt", 0.0))
    p.append(box((0, -0.52, EZ + 0.04), (HW * 2 + 0.2, 0.3, 0.1), "Gold", 0.02))
    for s in (-1, 1):
        # side walls, with a gold rail on top
        p.append(box((s * (HW + 0.8), 1.2, (GZ - 1) / 2), (1.6, 3.6, GZ + 1), "Cabinet", 0.12))
        p.append(box((s * (HW + 0.8), 3.04, (GZ - 1) / 2), (1.72, 0.14, GZ + 1.1), "Gold", 0.04))
        p.append(cyl((s * (HW + 0.04), 0.14, (GZ + WZ) / 2), 0.07, GZ - WZ, "Chrome", "z", 12))
        # outer wall beside the side gap
        p.append(box((s * (HW + 1.85), 1.2, (GZ + EZ) / 2), (0.5, 3.6, EZ - GZ), "Cabinet", 0.1))
        p.append(box((s * (HW + 1.85), 3.04, (GZ + EZ) / 2), (0.62, 0.14, EZ - GZ + 0.1), "Gold", 0.04))
        p.append(box((s * (HW + 0.8), -2.6, (GZ + EZ) / 2), (1.6, 0.2, EZ - GZ), "Black", 0.0))
        # shell below the board
        p.append(box((s * (HW + 1.85), -2.25, EZ / 2), (0.5, 3.3, EZ), "Cabinet", 0.1))
        p.append(box((s * (HW + 0.8), -2.25, (GZ - 1) / 2), (1.6, 3.3, GZ + 1), "CabinetDark", 0.0))
        # tray sides
        p.append(box((s * (HW + 0.5), (TF - 0.6) / 2, (EZ + TZ) / 2), (0.4, -0.6 - TF, TZ - EZ + 0.6), "Cabinet", 0.08))
        p.append(box((s * (HW + 0.5), -0.56, (EZ + TZ) / 2), (0.5, 0.12, TZ - EZ + 0.7), "Gold", 0.03))
        p += bulbs([(s * (HW + 1.3), 3.2, z * 0.8 + 0.6) for z in range(12)])
        p += bulbs([(s * (HW + 1.85), 3.2, GZ + 0.3 + i * 0.6) for i in range(5)])
    # back panel that scrapes coins off the moving shelf, and the sign above it
    p.append(box((0, (ST + 0.06 + 8) / 2, WZ - 0.75), (HW * 2 + 3.2, 8 - ST - 0.06, 1.5), "CabinetDark", 0.05))
    p.append(box((0, ST + 0.3, WZ + 0.02), (HW * 2, 0.08, 0.06), "Gold", 0.0))
    p.append(box((0, 8.7, WZ - 0.65), (HW * 2 + 4.0, 1.5, 1.9), "Cabinet", 0.25))
    p.append(box((0, 8.7, WZ + 0.31), (HW * 2 + 3.4, 1.1, 0.06), "Black", 0.0))
    p.append(text("와 르 르", (0, 8.7, WZ + 0.36), 0.95, 0.14, "Neon"))
    p += bulbs([(-7.6 + i * 0.8, y, WZ + 0.34) for i in range(20) for y in (9.32, 8.08)], 0.13)
    # wheel surround and pointer
    bpy.ops.mesh.primitive_torus_add(major_radius=1.72, minor_radius=0.11, major_segments=40, minor_segments=8, location=U(0, 5.0, WZ + 0.1), rotation=(math.pi / 2, 0, 0))
    p.append(finish(bpy.context.active_object, "Gold", 0, 0))
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.26, depth=0.6, location=U(0, 6.85, WZ + 0.3), rotation=(math.pi, 0, 0))
    p.append(finish(bpy.context.active_object, "Gold", 0, 20))
    p += bulbs([(1.95 * math.sin(i * math.pi / 8), 5.0 + 1.95 * math.cos(i * math.pi / 8), WZ + 0.06) for i in range(16) if i != 0], 0.1)
    # tray
    p.append(box((0, TF - 0.25, (EZ + TZ) / 2), (HW * 2 + 1.6, 0.5, TZ - EZ + 0.6), "Felt", 0.0))
    p.append(box((0, (TF - 0.6) / 2, EZ - 0.3), (HW * 2 + 1.6, -0.6 - TF, 0.5), "CabinetDark", 0.0))
    p.append(box((0, TF + 0.7, TZ + 0.15), (HW * 2 + 1.6, 1.4, 0.3), "Cabinet", 0.1))
    p.append(box((0, TF + 1.44, TZ + 0.15), (HW * 2 + 1.7, 0.12, 0.42), "Gold", 0.04))
    # base
    p.append(box((0, -5.05, 8.0), (HW * 2 + 4.4, 2.2, 19.6), "Cabinet", 0.25))
    p.append(box((0, -4.3, 17.85), (HW * 2 + 4.0, 0.5, 0.08), "Gold", 0.0))
    # tower pedestal (right) and a matching finial (left)
    p.append(cyl((HW + 0.8, 3.12, 4.0), 0.72, 0.12, "Gold", "y", 32, 0.03))
    p.append(cyl((-HW - 0.8, 3.12, 4.0), 0.5, 0.12, "Gold", "y", 32, 0.03))
    p.append(ball((-HW - 0.8, 3.62, 4.0), 0.42, "Chrome", 20))
    return join(p, "machine")


def pusher():
    """Origin: bottom centre of the shelf's front face. It reaches back along -Z."""
    p = [box((0, 0.6, -4.05), (HW * 2 - 0.1, 1.18, 7.9), "Glass", 0.03),
         box((0, 0.6, -0.05), (HW * 2 - 0.1, 1.2, 0.1), "Chrome", 0.03)]
    for i in range(-5, 6):
        p.append(box((i * 1.05, 0.6, 0.01), (0.12, 0.8, 0.03), "Gold", 0.0))
    return join(p, "pusher")


def wheel():
    """Disc in Unity's XY plane facing +Z. Slot i covers 45 degrees starting at +Y; code labels them the same way."""
    R, th, parts = 1.6, 0.12, []
    names = ["WheelA", "WheelB", "WheelC", "WheelD"]
    for i in range(8):
        bm = bmesh.new()
        a0, a1, steps = i * math.pi / 4, (i + 1) * math.pi / 4, 6
        front = [bm.verts.new((0, -th / 2, 0))]
        back = [bm.verts.new((0, th / 2, 0))]
        for k in range(steps + 1):
            a = a0 + (a1 - a0) * k / steps
            front.append(bm.verts.new((R * math.sin(a), -th / 2, R * math.cos(a))))
            back.append(bm.verts.new((R * math.sin(a), th / 2, R * math.cos(a))))
        bm.faces.new(front)
        bm.faces.new(list(reversed(back)))
        for k in range(1, steps + 1):
            bm.faces.new((front[k], front[k + 1], back[k + 1], back[k]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new("wedge")
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("wedge", me)
        bpy.context.collection.objects.link(o)
        parts.append(finish(o, names[i % 4], 0, 35))
        a = a0
        parts.append(ball((R * 0.94 * math.sin(a), R * 0.94 * math.cos(a), 0.09), 0.07, "Chrome", 8))
    parts.append(cyl((0, 0, 0.08), 0.3, 0.14, "Gold", "z", 24, 0.02))
    return join(parts, "wheel")


def preview(path):
    """Quick look at everything in one picture (not used by the game)."""
    import random
    random.seed(1)
    reset()
    machine()
    pu = pusher(); pu.location = U(0, 0, 3.5)
    wh = wheel(); wh.location = U(0, 5.0, WZ + 0.12)
    ids = list(COINS.keys())
    for i in range(70):
        cid = ids[i % len(ids)] if i < 36 else "copper"
        c = coin(cid, *COINS[cid])
        c.location = U(random.uniform(-5.3, 5.3), 0.1 + 0.18 * (i % 3), random.uniform(5.2, 12.5))
        c.rotation_euler = (random.uniform(-0.1, 0.1), random.uniform(-0.1, 0.1), random.uniform(0, 6.28))
    sc = bpy.context.scene
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    cam.location = U(0, 17.5, 29.5)
    cam.data.angle_y = math.radians(50); cam.data.sensor_fit = "VERTICAL"
    tgt = bpy.data.objects.new("tgt", None); sc.collection.objects.link(tgt); tgt.location = U(0, 1.2, 7.0)
    tr = cam.constraints.new("TRACK_TO"); tr.target = tgt
    sc.camera = cam
    for loc, col, e in (((0, 14, 12), (1, 0.9, 0.75), 6000), ((-10, 6, 16), (1, 0.4, 0.6), 2500), ((10, 6, 16), (0.3, 0.9, 0.8), 2500)):
        l = bpy.data.lights.new("l", "POINT"); l.energy = e; l.color = col; l.shadow_soft_size = 1.5
        lo = bpy.data.objects.new("l", l); sc.collection.objects.link(lo); lo.location = U(*loc)
    sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.035, 0.07, 1)
    sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.cycles.use_denoising = False
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if FONT is None:
        print("WARNING: no Korean font found; coins will have no emblem")
    reset()
    for cid, (r, g) in COINS.items():
        export(coin(cid, r, g), "coin_" + cid)
        reset()
    export(machine(), "machine"); reset()
    export(pusher(), "pusher"); reset()
    export(wheel(), "wheel"); reset()
    if "--preview" in argv:
        preview(argv[argv.index("--preview") + 1])


if not os.environ.get("CP_NO_MAIN"):
    main()
