# PROTOTYPE - NOT FOR PRODUCTION
# Builds every 3D model of the party-trio prototype in Blender and writes them as OBJ.
# Run from the prototype folder:  blender -b -P tools/make_models.py
# Optional preview renders:       blender -b -P tools/make_models.py -- --preview <folder>
#
# Coordinates in this file are Unity's (x right, y up, z forward, metres) so the numbers
# match the C# code. Material names carry the colour: c_rrggbb plain, e_rrggbb glowing,
# "tint" is recoloured per player at runtime (see Assets/Scripts/Core/Models.cs).
import bpy, bmesh, math, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Models")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW = argv[argv.index("--preview") + 1] if "--preview" in argv else None

parts = []
mats = {}
TINT_PREVIEW = (0.22, 0.84, 1.0)


def B(x, y, z):
    """Unity position -> Blender position (the OBJ importer in Unity mirrors X)."""
    return Vector((-x, -z, y))


def mat(name):
    if name in mats:
        return mats[name]
    m = bpy.data.materials.new(name)
    if name == "tint":
        rgb = TINT_PREVIEW
    else:
        h = name.split("_")[1]
        rgb = tuple((int(h[i:i + 2], 16) / 255.0) ** 2.2 for i in (0, 2, 4))
    m.diffuse_color = (*rgb, 1)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Roughness"].default_value = 0.7
    if name.startswith("e_"):
        bsdf.inputs["Emission Color"].default_value = (*rgb, 1)
        bsdf.inputs["Emission Strength"].default_value = 2.0
    mats[name] = m
    return m


def _done(o, m, bevel=0.0, segs=2):
    o.data.materials.append(mat(m))
    if bevel > 0:
        bpy.context.view_layer.objects.active = o
        md = o.modifiers.new("b", "BEVEL")
        md.width = bevel
        md.segments = segs
        md.limit_method = "ANGLE"
        bpy.ops.object.modifier_apply(modifier="b")
    parts.append(o)
    return o


def box(size, pos, m, bevel=0.02, rot=None):
    """size and pos in Unity axes. rot is a Blender euler (radians) for the rare tilted part."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=B(*pos))
    o = bpy.context.object
    o.scale = (size[0], size[2], size[1])
    if rot:
        o.rotation_euler = rot
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return _done(o, m, min(bevel, min(size) * 0.45))


def ball(d, pos, m, scale=(1, 1, 1), seg=20):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=d / 2, location=B(*pos), segments=seg, ring_count=seg // 2)
    o = bpy.context.object
    o.scale = (scale[0], scale[2], scale[1])
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return _done(o, m)


def limb(p0, p1, r, m, caps=True, r2=None, verts=14):
    """Round bar between two Unity points; caps adds a ball on each end."""
    a, b = B(*p0), B(*p1)
    d = b - a
    bpy.ops.mesh.primitive_cone_add(radius1=r, radius2=r if r2 is None else r2, depth=d.length,
                                    vertices=verts, location=(a + b) / 2)
    o = bpy.context.object
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = d.to_track_quat("Z", "Y")
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    _done(o, m)
    if caps:
        ball(r * 2, p0, m, seg=verts)
        ball((r if r2 is None else r2) * 2, p1, m, seg=verts)
    return o


def cyl(r, h, pos, m, axis="y", verts=24, bevel=0.0):
    half = {"x": (h / 2, 0, 0), "y": (0, h / 2, 0), "z": (0, 0, h / 2)}[axis]
    p0 = tuple(pos[i] - half[i] for i in range(3))
    p1 = tuple(pos[i] + half[i] for i in range(3))
    o = limb(p0, p1, r, m, caps=False, verts=verts)
    if bevel > 0:
        bpy.context.view_layer.objects.active = o
        md = o.modifiers.new("b", "BEVEL")
        md.width = bevel
        md.segments = 2
        md.limit_method = "ANGLE"
        bpy.ops.object.modifier_apply(modifier="b")
    return o


def torus(R, r, pos, m, axis="x"):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=28, minor_segments=8, location=B(*pos))
    o = bpy.context.object
    if axis == "x":
        o.rotation_euler = (0, math.pi / 2, 0)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return _done(o, m)


def finish(name):
    """Joins the collected parts into one mesh and writes <name>.obj."""
    global parts
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    o = bpy.context.object
    o.name = name
    o.data.name = name
    bpy.ops.object.shade_smooth()
    o.data.use_auto_smooth = True
    o.data.auto_smooth_angle = math.radians(35)
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.obj_export(filepath=os.path.join(OUT, name + ".obj"), export_selected_objects=True,
                          forward_axis="NEGATIVE_Z", up_axis="Y", export_materials=True,
                          export_normals=True, export_uv=False, export_triangulated_mesh=True)
    if PREVIEW:
        render(o, name)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
    bpy.ops.object.delete()
    parts = []


def render(o, name):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 24
    sc.cycles.use_denoising = False
    sc.cycles.device = "CPU"
    sc.render.resolution_x = 480
    sc.render.resolution_y = 480
    if "sun" not in bpy.data.objects:
        bpy.ops.object.light_add(type="SUN", rotation=(0.9, 0.2, 0.6))
        bpy.context.object.name = "sun"
        bpy.context.object.data.energy = 3.5
        bpy.ops.object.camera_add()
        bpy.context.object.name = "cam"
        sc.camera = bpy.context.object
        w = bpy.data.worlds.new("w") if not sc.world else sc.world
        sc.world = w
        w.use_nodes = True
        w.node_tree.nodes["Background"].inputs[0].default_value = (0.25, 0.28, 0.38, 1)
        w.node_tree.nodes["Background"].inputs[1].default_value = 1.2
    cam = bpy.data.objects["cam"]
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    lo = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
    hi = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    mid, size = (lo + hi) / 2, (hi - lo).length
    side = 1 if name in ("counter", "gate", "kiosk", "photo", "shutter", "scanner") else -1   # airport props face the passenger
    cam.location = mid + Vector((-0.9, 1.25 * side, 0.6)).normalized() * size * 1.35   # front-left of the model as Unity sees it
    cam.rotation_euler = (mid - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(PREVIEW, name + ".png")
    bpy.ops.render.render(write_still=True)


# ----------------------------------------------------------------------------- people
SKIN, HAIR, PANTS, SHOE, DARK = "c_f1d2b6", "c_3a2a20", "c_2f3a5e", "c_23263a", "c_1a1a22"


def head(x, y, z, helmet=None):
    ball(0.40, (x, y, z), SKIN)
    ball(0.05, (x - 0.08, y + 0.02, z + 0.185), DARK, seg=8)
    ball(0.05, (x + 0.08, y + 0.02, z + 0.185), DARK, seg=8)
    if helmet:
        ball(0.47, (x, y + 0.07, z - 0.02), helmet, scale=(1, 0.72, 1.12))
        box((0.30, 0.03, 0.12), (x, y + 0.08, z + 0.26), DARK, bevel=0.01)
    else:
        ball(0.44, (x, y + 0.06, z - 0.04), HAIR, scale=(1, 0.8, 1))


def person():
    for s in (-1, 1):
        box((0.13, 0.09, 0.27), (s * 0.1, 0.045, 0.04), SHOE, bevel=0.03)
        limb((s * 0.1, 0.12, 0), (s * 0.1, 0.84, 0), 0.085, PANTS)
        limb((s * 0.27, 1.34, 0), (s * 0.30, 0.90, 0.03), 0.065, "tint")
        ball(0.13, (s * 0.30, 0.84, 0.03), SKIN, seg=10)
    box((0.44, 0.60, 0.27), (0, 1.12, 0), "tint", bevel=0.10)
    box((0.40, 0.10, 0.25), (0, 0.84, 0), PANTS, bevel=0.04)
    cyl(0.06, 0.1, (0, 1.45, 0), SKIN, verts=10)
    head(0, 1.64, 0)
    box((0.32, 0.42, 0.17), (0, 1.14, -0.21), "c_e9e2d0", bevel=0.06)      # backpack
    box((0.22, 0.14, 0.05), (0, 1.03, -0.31), "c_b9b2a0", bevel=0.02)
    finish("person")


def rider():
    """Seated, leaning to the bars. Origin is the hip on the saddle. Helmet takes the role colour."""
    limb((0, 0.06, 0), (0, 0.50, 0.20), 0.17, "tint")
    for s in (-1, 1):
        limb((s * 0.19, 0.50, 0.22), (s * 0.23, 0.36, 0.60), 0.058, "tint")
        ball(0.12, (s * 0.23, 0.35, 0.62), SKIN, seg=10)
        limb((s * 0.11, 0.02, 0.02), (s * 0.13, -0.08, 0.40), 0.08, PANTS)
        limb((s * 0.13, -0.08, 0.40), (s * 0.14, -0.44, 0.27), 0.065, PANTS)
        box((0.11, 0.08, 0.25), (s * 0.14, -0.50, 0.31), SHOE, bevel=0.03)
    head(0, 0.76, 0.30, helmet="tint")
    finish("rider")


def suitcase():
    box((0.38, 0.56, 0.24), (0, 0.37, 0), "tint", bevel=0.06)
    for y in (0.22, 0.37, 0.52):
        box((0.39, 0.02, 0.25), (0, y, 0), DARK, bevel=0.0)
    for s in (-1, 1):
        cyl(0.04, 0.05, (s * 0.14, 0.04, 0), DARK, axis="x", verts=10)
        limb((s * 0.09, 0.65, -0.08), (s * 0.09, 0.98, -0.08), 0.012, "c_9aa0b8", caps=False, verts=8)
    limb((-0.1, 0.98, -0.08), (0.1, 0.98, -0.08), 0.02, DARK, verts=8)
    finish("suitcase")


# ----------------------------------------------------------------------------- bike, car
FRAME, METAL, RUBBER = "c_ff5db1", "c_cfd3e6", "c_23263a"
SEATS = (1.15, 0.0, -1.15)          # rider slots along the bike, front first (matches TteRidingGame)


def bike3():
    """Three-seat tandem ("triplet"). Reference: crossover drive, i.e. the cranks are linked by
    timing chains on the left and the rear crank drives the rear wheel by a chain on the right;
    each stoker's bars clamp to the seatpost ahead (Wikipedia, Tandem bicycle)."""
    tube = lambda a, b, r=0.035, m=FRAME: limb(a, b, r, m, verts=10)
    head_lo, head_hi = (0, 0.55, 1.58), (0, 0.95, 1.70)
    tube(head_lo, head_hi, 0.045)                                 # head tube
    tube((0, 0.95, 1.70), (0, 0.98, -1.25))                       # top tube over all three seats
    for z in SEATS:                                               # seat tubes down to each bottom bracket
        tube((0, 0.42, z + 0.18), (0, 1.0, z - 0.12), 0.035)
    tube(head_lo, (0, 0.42, SEATS[0] + 0.18), 0.04)               # down tube
    tube((0, 0.42, SEATS[0] + 0.18), (0, 0.42, SEATS[2] + 0.18), 0.04)   # boom tube along the bottom brackets
    for k in range(2):                                            # tandem "lateral" tubes, captain to stoker
        tube((0, 0.95, SEATS[k] - 0.05), (0, 0.42, SEATS[k + 1] + 0.18), 0.025)
    for sx in (-1, 1):
        tube((sx * 0.06, 0.38, -2.2), (sx * 0.03, 0.42, SEATS[2] + 0.18), 0.022)   # chain stays
        tube((sx * 0.06, 0.38, -2.2), (sx * 0.02, 0.98, SEATS[2] - 0.12), 0.02)    # seat stays
        tube((sx * 0.07, 0.38, 2.2), (0, 0.62, 1.62), 0.025, METAL)                # fork
    tube((0, 0.95, 1.70), (0, 1.38, 1.66), 0.025, METAL)          # steerer and stem
    # captain's bars: riser bar with grips and a brake lever
    limb((-0.32, 1.40, 1.72), (0.32, 1.40, 1.72), 0.022, METAL, verts=8)
    for sx in (-1, 1):
        limb((sx * 0.2, 1.40, 1.72), (sx * 0.33, 1.40, 1.72), 0.032, DARK, verts=8)
        limb((sx * 0.22, 1.42, 1.74), (sx * 0.28, 1.36, 1.86), 0.01, DARK, verts=6)
    for k, z in enumerate(SEATS):
        hip = z - 0.1
        cyl(0.02, 0.12, (0, 1.04, hip - 0.02), METAL, verts=8)      # seatpost
        box((0.18, 0.06, 0.30), (0, 1.0 + 0.08, hip), DARK, bevel=0.03)   # saddle
        box((0.10, 0.04, 0.12), (0, 1.07, hip + 0.18), DARK, bevel=0.02)  # saddle nose
        if k > 0:
            # stoker bars on a stem clamped round the seatpost ahead
            fz = SEATS[k - 1] - 0.1
            limb((0, 1.0, fz - 0.03), (0, 1.12, fz - 0.22), 0.018, METAL, verts=8)
            limb((-0.22, 1.12, fz - 0.24), (0.22, 1.12, fz - 0.24), 0.018, METAL, verts=8)
            for sx in (-1, 1):
                limb((sx * 0.22, 1.12, fz - 0.24), (sx * 0.24, 1.08, fz - 0.42), 0.026, DARK, verts=8)
        bb = (0, 0.42, z + 0.18)
        cyl(0.045, 0.16, bb, METAL, axis="x", verts=12)            # bottom bracket shell
        for sx, ph in ((-1, 0.5), (1, -0.5)):
            # crank arms point opposite ways, pedals at their ends
            cz, cy = math.sin(ph * math.pi) * 0.17, -math.cos(ph * math.pi) * 0.0 + (0.17 if sx < 0 else -0.17)
            end = (sx * 0.12, bb[1] + cy * 0.6, bb[2] + cz)
            limb((sx * 0.09, bb[1], bb[2]), end, 0.016, METAL, verts=6)
            box((0.10, 0.025, 0.07), (sx * 0.17, end[1], end[2]), DARK, bevel=0.008)
        cyl(0.12, 0.012, (-0.085, bb[1], bb[2]), DARK, axis="x", verts=20)   # left timing ring
        if k == len(SEATS) - 1:
            cyl(0.17, 0.012, (0.085, bb[1], bb[2]), METAL, axis="x", verts=24)   # right drive ring
    # timing chains on the left, linking every crank to the next
    for k in range(2):
        a, b = SEATS[k] + 0.18, SEATS[k + 1] + 0.18
        for dy in (0.12, -0.12):
            limb((-0.085, 0.42 + dy, a), (-0.085, 0.42 + dy, b), 0.008, DARK, caps=False, verts=5)
    # drive chain on the right, rear crank to the rear sprocket
    rz = SEATS[2] + 0.18
    for dy, dr in ((0.17, 0.07), (-0.17, -0.07)):
        limb((0.085, 0.42 + dy, rz), (0.085, 0.38 + dr, -2.2), 0.008, DARK, caps=False, verts=5)
    cyl(0.075, 0.03, (0.085, 0.38, -2.2), METAL, axis="x", verts=16)   # cassette
    limb((0.09, 0.30, -2.05), (0.09, 0.22, -2.12), 0.015, DARK, verts=6)  # derailleur
    # mudguards, rack, lights, kickstand
    box((0.11, 0.02, 0.65), (0, 0.80, -2.12), FRAME, bevel=0.01, rot=(math.radians(-14), 0, 0))
    box((0.11, 0.02, 0.55), (0, 0.80, 2.18), FRAME, bevel=0.01, rot=(math.radians(14), 0, 0))
    box((0.34, 0.03, 0.42), (0, 0.98, -2.15), METAL, bevel=0.01)      # rear rack
    for sx in (-1, 1):
        limb((sx * 0.15, 0.98, -2.0), (sx * 0.07, 0.40, -2.18), 0.01, METAL, verts=6)
    box((0.08, 0.08, 0.04), (0, 0.92, -2.4), "e_ff5d73", bevel=0.01)     # tail light
    box((0.12, 0.1, 0.08), (0, 1.22, 1.80), "e_fff2c0", bevel=0.02)      # head light
    limb((0.08, 0.42, SEATS[2] + 0.1), (0.2, 0.02, SEATS[2] - 0.15), 0.012, METAL, verts=6)   # kickstand
    finish("bike3")


def wheel():
    """Axle along x, radius 0.38."""
    torus(0.335, 0.045, (0, 0, 0), RUBBER)
    torus(0.30, 0.016, (0, 0, 0), METAL)
    cyl(0.04, 0.1, (0, 0, 0), METAL, axis="x", verts=10)
    for i in range(6):
        a = i * math.pi / 6
        limb((0, -math.sin(a) * 0.3, -math.cos(a) * 0.3), (0, math.sin(a) * 0.3, math.cos(a) * 0.3), 0.007, METAL, caps=False, verts=5)
    finish("wheel")


def car():
    """4.2 m long, tail lights at z = -2.1. Body colour is the tint."""
    box((1.9, 0.62, 4.2), (0, 0.62, 0), "tint", bevel=0.16)
    box((1.62, 0.56, 2.2), (0, 1.16, -0.15), "c_222a44", bevel=0.2)
    box((1.50, 0.06, 1.7), (0, 1.44, -0.15), "tint", bevel=0.03)
    box((1.94, 0.12, 4.26), (0, 0.36, 0), "c_23263a", bevel=0.04)
    for sx in (-1, 1):
        for z in (1.35, -1.35):
            cyl(0.34, 0.24, (sx * 0.86, 0.34, z), RUBBER, axis="x", verts=18, bevel=0.03)
            cyl(0.17, 0.26, (sx * 0.86, 0.34, z), METAL, axis="x", verts=12)
        box((0.46, 0.16, 0.06), (sx * 0.6, 0.72, -2.09), "e_ff5d73", bevel=0.02)
        box((0.42, 0.16, 0.06), (sx * 0.6, 0.68, 2.09), "e_fff2c0", bevel=0.02)
    box((0.5, 0.12, 0.03), (0, 0.5, -2.11), "c_e9e2d0", bevel=0.0)
    finish("car")


# ----------------------------------------------------------------------------- drone, cargo
def drone():
    """Heavy-lift delivery drone after the DJI FlyCart 30 layout: four folding arms, each with
    coaxial motors (8 rotors in all), two battery packs on top, skid landing gear and a winch
    underneath. Body and battery stripes take the player colour. Motors sit at (+-0.88, 0.16, +-0.88);
    the top rotors are separate objects that the game spins."""
    CARBON, GREY, LIGHT = "c_2a2f45", "c_8a90ad", "c_cfd3e6"
    box((0.78, 0.26, 1.0), (0, 0, 0), "tint", bevel=0.12)             # fuselage
    box((0.70, 0.08, 0.86), (0, 0.15, 0), CARBON, bevel=0.04)         # top deck
    for sx in (-1, 1):                                               # two battery packs
        box((0.24, 0.26, 0.44), (sx * 0.15, 0.32, -0.05), LIGHT, bevel=0.05)
        box((0.245, 0.05, 0.445), (sx * 0.15, 0.36, -0.05), "tint", bevel=0.0)
        box((0.08, 0.03, 0.06), (sx * 0.15, 0.46, 0.12), "c_23263a", bevel=0.01)
    cyl(0.07, 0.12, (0, 0.30, 0.34), GREY, verts=12)                  # GNSS mast
    cyl(0.11, 0.04, (0, 0.38, 0.34), LIGHT, verts=16)
    box((0.5, 0.12, 0.08), (0, -0.02, 0.52), "c_1c2238", bevel=0.03)  # front sensor bar
    for sx in (-1, 1):
        ball(0.07, (sx * 0.14, -0.02, 0.56), "e_7df9ff", seg=10)
    ball(0.2, (0, -0.18, 0.40), "c_1c2238")                          # camera ball
    ball(0.08, (0, -0.2, 0.49), "e_7df9ff", seg=10)
    for sx in (-1, 1):
        for sz in (-1, 1):
            root, tip = (sx * 0.28, 0.02, sz * 0.38), (sx * 0.88, 0.06, sz * 0.88)
            mid = tuple((a + b) / 2 for a, b in zip(root, tip))
            limb(root, tip, 0.06, CARBON, verts=12)                  # carbon arm
            cyl(0.085, 0.12, mid, GREY, verts=12)                     # folding knuckle
            cyl(0.15, 0.16, (tip[0], 0.13, tip[2]), "c_3d4672", verts=16, bevel=0.03)   # upper motor
            cyl(0.15, 0.16, (tip[0], -0.04, tip[2]), "c_3d4672", verts=16, bevel=0.03)  # lower motor
            cyl(0.04, 0.05, (tip[0], -0.14, tip[2]), "c_23263a", verts=8)
            # the lower (coaxial) rotor, drawn still as a faint cross
            box((1.0, 0.015, 0.09), (tip[0], -0.17, tip[2]), "c_6a7090", bevel=0.004, rot=(0, math.radians(30), 0))
            box((1.0, 0.015, 0.09), (tip[0], -0.17, tip[2]), "c_6a7090", bevel=0.004, rot=(0, math.radians(120), 0))
            led = "e_7dff9b" if sz > 0 else "e_ff5d73"                # green at the front, red at the back
            ball(0.06, (tip[0] + sx * 0.12, 0.0, tip[2] + sz * 0.12), led, seg=8)
    for sx in (-1, 1):                                               # skid landing gear
        for sz in (-1, 1):
            limb((sx * 0.3, -0.12, sz * 0.32), (sx * 0.52, -0.62, sz * 0.36), 0.03, LIGHT, verts=8)
        limb((sx * 0.52, -0.62, -0.6), (sx * 0.52, -0.62, 0.6), 0.035, LIGHT, verts=8)
        for sz in (-1, 1):
            ball(0.07, (sx * 0.52, -0.62, sz * 0.6), "c_23263a", seg=8)
    box((0.3, 0.22, 0.28), (0, -0.25, -0.12), GREY, bevel=0.04)       # winch
    cyl(0.07, 0.24, (0, -0.25, -0.12), "c_23263a", axis="x", verts=12)
    cyl(0.04, 0.14, (0, -0.42, -0.12), "c_9aa0b8", verts=8)          # hook
    finish("drone")


def rotor():
    cyl(0.05, 0.08, (0, 0, 0), "c_23263a", verts=10)
    box((1.15, 0.02, 0.13), (0, 0.04, 0), "c_e6e9ff", bevel=0.008)
    box((0.13, 0.02, 1.15), (0, 0.04, 0), "c_e6e9ff", bevel=0.008)
    finish("rotor")


def crate():
    """1 x 1 x 1 around the origin; scaled to the cargo size in code. Panels are the tint (flashes on a hit)."""
    box((0.92, 0.92, 0.92), (0, 0, 0), "tint", bevel=0.01)
    e, w = 0.46, 0.1
    for a in (-1, 1):
        for b in (-1, 1):
            box((1.0, w, w), (0, a * e, b * e), "c_8f6a35", bevel=0.012)
            box((w, 1.0, w), (a * e, 0, b * e), "c_8f6a35", bevel=0.012)
            box((w, w, 1.0), (a * e, b * e, 0), "c_8f6a35", bevel=0.012)
    for s in (-1, 1):
        box((0.06, 0.96, 0.96), (s * 0.2, 0, 0), "c_4a3a2a", bevel=0.0)
    box((0.3, 0.2, 0.02), (0, 0.1, 0.47), "c_e9e2d0", bevel=0.0)             # shipping label
    box((0.2, 0.03, 0.022), (0, 0.12, 0.47), "c_23263a", bevel=0.0)
    cyl(0.07, 0.1, (0, 0.52, 0), "c_9aa0b8", verts=10)                        # lifting ring
    finish("crate")


# ----------------------------------------------------------------------------- airport
DESK, DESKTOP, STEEL = "c_3d4672", "c_cfd3e6", "c_55597a"


def counter():
    """Check-in desk. Origin is where the passenger stands; the desk is 0.7 m ahead (+z).
    The bag goes on a weigh belt beside the passenger, then a second belt carries it off
    (stainless slider bed, diamond-pattern belt, two-belt layout: Robson check-in conveyor)."""
    box((2.6, 1.05, 0.85), (0, 0.525, 0.72), DESK, bevel=0.05)
    box((2.7, 0.07, 0.98), (0, 1.08, 0.72), DESKTOP, bevel=0.02)
    box((2.6, 0.12, 0.03), (0, 0.75, 0.285), "e_ff8fa3", bevel=0.0)
    box((2.62, 0.08, 0.02), (0, 0.06, 0.29), "c_23263a", bevel=0.0)          # kick plate
    box((0.5, 0.36, 0.05), (-0.6, 1.36, 0.85), "c_1c2238", bevel=0.02, rot=(math.radians(-12), 0, 0))
    box((0.44, 0.28, 0.01), (-0.6, 1.36, 0.815), "e_78c8ff", bevel=0.0, rot=(math.radians(-12), 0, 0))
    cyl(0.03, 0.14, (-0.6, 1.16, 0.88), STEEL, verts=8)
    box((0.32, 0.22, 0.04), (0.3, 1.24, 0.6), "c_1c2238", bevel=0.01, rot=(math.radians(-25), 0, 0))   # card reader
    box((0.2, 0.12, 0.2), (0.75, 1.17, 0.9), "c_e9e2d0", bevel=0.02)         # tag printer
    # weigh belt (passenger side) and take-away belt behind it
    box((0.95, 0.32, 0.8), (1.85, 0.16, 0.25), "c_aab0c4", bevel=0.03)
    box((0.85, 0.03, 0.68), (1.85, 0.33, 0.25), "c_23263a", bevel=0.0)
    for k in range(6):
        box((0.84, 0.005, 0.02), (1.85, 0.347, 0.0 + k * 0.1), "c_3a3f58", bevel=0.0)   # belt ribs
    box((0.95, 0.32, 0.8), (1.85, 0.16, 1.1), "c_aab0c4", bevel=0.03)
    box((0.85, 0.03, 0.68), (1.85, 0.33, 1.1), "c_23263a", bevel=0.0)
    box((0.06, 0.6, 1.75), (2.36, 0.62, 0.65), "c_aab0c4", bevel=0.02)       # side guard
    box((0.24, 0.16, 0.06), (1.4, 1.2, 0.3), "c_1c2238", bevel=0.01)         # scale display
    box((0.2, 0.08, 0.01), (1.4, 1.2, 0.268), "e_7dff9b", bevel=0.0)
    cyl(0.025, 0.85, (1.4, 0.75, 0.32), STEEL, verts=8)
    box((0.6, 1.0, 0.04), (1.85, 0.85, 1.52), "c_23263a", bevel=0.0)         # rubber curtain into the wall
    for k in range(5):
        box((0.1, 0.95, 0.045), (1.6 + k * 0.12, 0.85, 1.5), "c_1c2238", bevel=0.0)
    for s_ in (-1, 1):
        cyl(0.04, 1.5, (s_ * 1.2, 1.85, 1.1), STEEL, verts=10)
    box((2.6, 0.5, 0.1), (0, 2.6, 1.1), "c_1c2238", bevel=0.03)
    box((2.4, 0.34, 0.03), (0, 2.6, 1.04), "e_ff8fa3", bevel=0.0)
    finish("counter")


def scanner():
    """Walk-through arch across z (people pass along x), with an x-ray belt beside it.
    The x-ray unit follows the usual checkpoint layout: a long tunnel on a belt at
    waist height, lead curtains at both mouths, roller tables either side and an
    operator screen."""
    for s_ in (-1, 1):
        box((1.0, 2.2, 0.22), (0, 1.1, s_ * 1.0), "c_cfd3e6", bevel=0.05)
        box((0.8, 1.8, 0.03), (0, 1.1, s_ * 0.885), "c_55597a", bevel=0.0)
        for k in range(6):                                                 # sensor lamps up each post
            box((0.05, 0.08, 0.02), (0.42, 0.4 + k * 0.28, s_ * 0.875), "e_7dff9b" if k < 4 else "e_ff8fa3", bevel=0.0)
    box((1.0, 0.24, 2.22), (0, 2.3, 0), "c_cfd3e6", bevel=0.05)
    box((0.06, 0.1, 1.6), (-0.5, 2.3, 0), "e_ff8fa3", bevel=0.0)
    box((0.06, 0.1, 1.6), (0.5, 2.3, 0), "e_ff8fa3", bevel=0.0)
    for s_ in (-1, 1):
        box((0.9, 0.06, 0.4), (0, 0.03, s_ * 1.0), "c_55597a", bevel=0.01)     # feet
    # x-ray unit along x at z = 1.7
    zc, belt = 1.7, 0.78
    box((1.7, 1.45, 1.0), (-1.6, 0.725, zc), "c_e9ecf5", bevel=0.08)          # body
    box((1.72, 0.12, 1.02), (-1.6, 1.3, zc), "c_3d4672", bevel=0.02)          # stripe
    box((1.74, 0.5, 0.7), (-1.6, belt + 0.26, zc), "c_0c0f1c", bevel=0.0)    # tunnel
    for sx in (-1, 1):
        for k in range(7):                                                   # lead curtain strips
            box((0.02, 0.46, 0.09), (-1.6 + sx * 0.86, belt + 0.27, zc - 0.3 + k * 0.1), "c_2a2f45", bevel=0.0)
    for x0, x1 in ((-3.9, -2.45), (-0.75, 0.0)):                          # roller tables
        box((x1 - x0, 0.1, 0.75), ((x0 + x1) / 2, belt - 0.05, zc), "c_aab0c4", bevel=0.02)
        n = int((x1 - x0) / 0.12)
        for k in range(n):
            cyl(0.028, 0.66, (x0 + 0.06 + k * 0.12, belt + 0.03, zc), "c_cfd3e6", axis="z", verts=8)
        for sx in (x0 + 0.05, x1 - 0.05):
            for sz in (-1, 1):
                cyl(0.025, belt - 0.1, (sx, (belt - 0.1) / 2, zc + sz * 0.32), "c_55597a", verts=8)
    box((1.7, 0.03, 0.62), (-1.6, belt + 0.01, zc), "c_23263a", bevel=0.0)     # belt through the tunnel
    for k, x in enumerate((-3.6, -3.05)):                                    # grey trays waiting
        box((0.5, 0.1, 0.4), (x, belt + 0.11, zc), "c_8a8fa8", bevel=0.02)
        box((0.44, 0.02, 0.34), (x, belt + 0.155, zc), "c_6a7090", bevel=0.0)
    box((0.5, 0.1, 0.4), (-0.35, belt + 0.11, zc), "c_8a8fa8", bevel=0.02)
    # operator screen on a post at the exit
    cyl(0.03, 0.6, (-0.45, belt + 0.55, zc + 0.6), "c_55597a", verts=8)
    box((0.55, 0.36, 0.05), (-0.45, belt + 0.95, zc + 0.6), "c_1c2238", bevel=0.02, rot=(0, math.radians(25), 0))
    box((0.48, 0.3, 0.01), (-0.45, belt + 0.95, zc + 0.57), "e_ffcd78", bevel=0.0, rot=(0, math.radians(25), 0))
    box((0.3, 0.2, 0.03), (-2.4, 1.15, zc - 0.51), "e_7dff9b", bevel=0.0)       # status light
    finish("scanner")


def gate():
    """Boarding door 1.2 m ahead with a small desk. The lit sign above stays a separate box in code."""
    box((2.8, 3.0, 0.3), (0, 1.5, 1.25), "c_2a3152", bevel=0.04)
    for s in (-1, 1):
        box((1.1, 2.5, 0.08), (s * 0.57, 1.3, 1.08), "c_0c0f1c", bevel=0.02)
        box((0.6, 0.9, 0.02), (s * 0.57, 1.75, 1.03), "e_78c8ff", bevel=0.0)
        box((0.04, 0.5, 0.06), (s * 0.1, 1.2, 1.02), "c_cfd3e6", bevel=0.01)
    box((1.0, 1.05, 0.5), (1.9, 0.525, 0.5), DESK, bevel=0.05)
    box((1.1, 0.06, 0.6), (1.9, 1.08, 0.5), DESKTOP, bevel=0.02)
    box((0.3, 0.24, 0.04), (1.9, 1.3, 0.55), "c_1c2238", bevel=0.01)
    for s in (-1, 1):
        cyl(0.03, 1.0, (s * 1.45, 0.5, 0.1), "c_cfd3e6", verts=8)            # queue posts
        cyl(0.12, 0.03, (s * 1.45, 0.015, 0.1), "c_cfd3e6", verts=12)
    finish("gate")


def bench():
    """Four airport seats in a row along z, facing +x."""
    box((0.08, 0.06, 2.3), (0, 0.3, 0), STEEL, bevel=0.01)
    for z in (-0.95, 0.95):
        box((0.5, 0.05, 0.06), (0, 0.025, z), STEEL, bevel=0.01)
        cyl(0.03, 0.3, (0, 0.17, z), STEEL, verts=8)
    for i in range(4):
        z = (i - 1.5) * 0.58
        box((0.5, 0.07, 0.52), (0.05, 0.42, z), "c_4a5aa0", bevel=0.03)
        box((0.07, 0.5, 0.52), (-0.2, 0.7, z), "c_4a5aa0", bevel=0.03, rot=(0, math.radians(-10), 0))
    finish("bench")


def kiosk():
    """Shop stall: counter 0.9 m ahead, shelves behind, sign and awning in the tint."""
    box((2.6, 1.0, 0.85), (0, 0.5, 0.9), "c_2f3760", bevel=0.05)
    box((2.7, 0.07, 0.95), (0, 1.03, 0.9), DESKTOP, bevel=0.02)
    box((2.6, 2.9, 0.16), (0, 1.45, 1.52), "c_232a45", bevel=0.02)
    for y in (1.5, 2.0):
        box((2.3, 0.05, 0.3), (0, y, 1.36), "c_55597a", bevel=0.0)
        for i in range(6):
            col = ("c_ffc145", "c_ff8fa3", "c_7dff9b", "c_78c8ff", "c_e9e2d0", "c_ff8a3c")[(i + int(y * 2)) % 6]
            box((0.22, 0.3, 0.2), (-0.95 + i * 0.38, y + 0.18, 1.36), col, bevel=0.03)
    box((2.7, 0.5, 0.14), (0, 2.95, 1.3), "tint", bevel=0.03)
    box((2.8, 0.06, 0.9), (0, 2.62, 0.95), "tint", bevel=0.02, rot=(math.radians(-14), 0, 0))
    box((0.3, 0.25, 0.3), (0.9, 1.19, 0.9), "c_1c2238", bevel=0.03)          # till
    finish("kiosk")


def photo():
    """Photo spot: a lit departures board on two posts, 1.6 m ahead."""
    for s in (-1, 1):
        cyl(0.07, 2.5, (s * 1.9, 1.25, 1.6), STEEL, verts=10)
    box((4.5, 1.7, 0.2), (0, 3.2, 1.6), "c_1c2238", bevel=0.04)
    box((4.2, 1.4, 0.03), (0, 3.2, 1.49), "e_ffc145", bevel=0.0)
    for i in range(4):
        box((3.6, 0.1, 0.035), (0, 2.75 + i * 0.3, 1.488), "c_2a1c00", bevel=0.0)
    for a in range(3):                                                      # camera on a tripod
        ang = a * 2.094
        limb((math.sin(ang) * 0.45 - 2.6, 0, math.cos(ang) * 0.45 - 0.6), (-2.6, 1.25, -0.6), 0.02, DARK, caps=False, verts=6)
    box((0.3, 0.2, 0.2), (-2.6, 1.35, -0.6), DARK, bevel=0.03)
    cyl(0.07, 0.14, (-2.53, 1.35, -0.52), "c_55597a", axis="z", verts=10)
    finish("photo")


def shutter():
    box((2.7, 2.4, 0.5), (0, 1.2, 0.95), "c_232a45", bevel=0.03)
    for i in range(9):
        box((2.4, 0.2, 0.06), (0, 0.22 + i * 0.235, 0.69), "c_55597a", bevel=0.02)
    box((0.9, 0.3, 0.03), (0, 1.3, 0.65), "c_e9e2d0", bevel=0.0)
    box((0.7, 0.05, 0.035), (0, 1.3, 0.648), "c_d6263f", bevel=0.0)
    finish("shutter")


def plant():
    cyl(0.28, 0.5, (0, 0.25, 0), "c_cfd3e6", verts=14, bevel=0.03)
    for p, d in (((0, 0.95, 0), 0.75), ((0.2, 1.3, 0.1), 0.5), ((-0.18, 1.25, -0.12), 0.48), ((0, 1.6, 0), 0.4)):
        bpy.ops.mesh.primitive_ico_sphere_add(radius=d / 2, subdivisions=1, location=B(*p))
        _done(bpy.context.object, "c_2f8a5e")
    finish("plant")


# ----------------------------------------------------------------------------- city
def building(name, seed, glow_a, glow_b):
    """1 x 1 x 1 block standing on the origin; code scales it to the lot. Windows on all four sides."""
    import random
    rnd = random.Random(seed)
    box((1, 1, 1), (0, 0.5, 0), "c_161b30", bevel=0.0)
    box((1.04, 0.02, 1.04), (0, 0.99, 0), "c_2a3152", bevel=0.0)
    box((0.3, 0.05, 0.3), (0.2, 1.025, -0.1), "c_2a3152", bevel=0.0)
    rows, cols = 9, 4
    for r in range(rows):
        y = 0.12 + r * 0.092
        for c in range(cols):
            t = (c - (cols - 1) / 2) * 0.22
            for side in range(4):
                roll = rnd.random()
                m = glow_a if roll < 0.3 else glow_b if roll < 0.42 else "c_0c1020"
                if side == 0: box((0.14, 0.05, 0.01), (t, y, 0.503), m, bevel=0.0)
                if side == 1: box((0.14, 0.05, 0.01), (t, y, -0.503), m, bevel=0.0)
                if side == 2: box((0.01, 0.05, 0.14), (0.503, y, t), m, bevel=0.0)
                if side == 3: box((0.01, 0.05, 0.14), (-0.503, y, t), m, bevel=0.0)
    finish(name)


def lamp():
    """Street lamp, arm reaching +x over the road."""
    cyl(0.12, 0.3, (0, 0.15, 0), STEEL, verts=10)
    limb((0, 0.3, 0), (0, 5.2, 0), 0.06, STEEL, caps=False, verts=8)
    limb((0, 5.2, 0), (1.4, 5.6, 0), 0.05, STEEL, verts=8)
    box((0.7, 0.12, 0.3), (1.6, 5.56, 0), "c_23263a", bevel=0.03)
    box((0.6, 0.05, 0.24), (1.6, 5.48, 0), "e_ffe9b0", bevel=0.0)
    finish("lamp")


def tree():
    limb((0, 0, 0), (0, 1.6, 0), 0.16, "c_5a4630", caps=False, r2=0.1, verts=8)
    for p, d in (((0, 2.4, 0), 2.2), ((0.5, 3.1, 0.2), 1.5), ((-0.45, 3.0, -0.25), 1.4), ((0, 3.8, 0), 1.2)):
        bpy.ops.mesh.primitive_ico_sphere_add(radius=d / 2, subdivisions=2, location=B(*p))
        _done(bpy.context.object, "c_2f6a55")
    finish("tree")


bpy.ops.wm.read_factory_settings(use_empty=True)
def deer():
    """Running deer for the mountain road, about 1.6 m tall to the antlers, facing +z (it runs sideways in code)."""
    FUR, BELLY, DARKF, HORN = "c_a8683a", "c_e9d2b0", "c_5a3a22", "c_d8c8a8"
    ball(0.62, (0, 0.95, 0), FUR, scale=(0.75, 0.72, 1.75))                  # body
    ball(0.5, (0, 0.86, 0.05), BELLY, scale=(0.7, 0.5, 1.45))
    limb((0, 1.1, 0.45), (0, 1.45, 0.72), 0.13, FUR, r2=0.1)                  # neck
    ball(0.3, (0, 1.5, 0.82), FUR, scale=(0.75, 0.8, 1.25))                    # head
    ball(0.13, (0, 1.42, 1.0), DARKF, scale=(0.8, 0.7, 1.0))                   # muzzle
    for sx in (-1, 1):
        ball(0.06, (sx * 0.1, 1.55, 0.92), "c_1a1a22", seg=8)                  # eyes
        ball(0.16, (sx * 0.15, 1.66, 0.72), FUR, scale=(0.5, 1.0, 0.35))       # ears
        limb((sx * 0.06, 1.68, 0.78), (sx * 0.2, 1.98, 0.7), 0.025, HORN, verts=6)   # antlers
        limb((sx * 0.2, 1.98, 0.7), (sx * 0.32, 2.12, 0.62), 0.02, HORN, verts=6)
        limb((sx * 0.15, 1.88, 0.73), (sx * 0.12, 2.05, 0.86), 0.018, HORN, verts=6)
    # legs mid-gallop: front pair reaching forward, back pair pushing off
    for sx, z0, z1 in ((-1, 0.42, 0.75), (1, 0.42, 0.6), (-1, -0.42, -0.75), (1, -0.42, -0.6)):
        knee = (sx * 0.14, 0.45, (z0 + z1) / 2)
        limb((sx * 0.14, 0.85, z0), knee, 0.07, FUR, r2=0.05)
        limb(knee, (sx * 0.14, 0.05, z1), 0.045, FUR, r2=0.035)
        ball(0.09, (sx * 0.14, 0.04, z1), DARKF, seg=8)
    ball(0.14, (0, 1.05, -0.62), "c_f4ead8", scale=(0.8, 1.0, 0.6))          # white tail
    finish("deer")


def mountain():
    """Far peak for the skyline: 1 unit wide and 1 high on the origin, jagged sides, snow on top. Scaled in code."""
    import random
    rnd = random.Random(7)
    bpy.ops.mesh.primitive_cone_add(vertices=9, radius1=0.5, radius2=0.0, depth=1.0, location=B(0, 0.5, 0))
    o = bpy.context.object
    for v in o.data.vertices:
        if v.co.z < 0.4:
            k = 0.8 + rnd.random() * 0.45
            v.co.x *= k
            v.co.y *= k
            v.co.z += (rnd.random() - 0.5) * 0.12 if v.co.z > -0.45 else 0
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.subdivide(number_cuts=2)
    bpy.ops.object.mode_set(mode="OBJECT")
    for v in o.data.vertices:
        if -0.45 < v.co.z < 0.45:
            f = 1 + (rnd.random() - 0.5) * 0.25
            v.co.x *= f
            v.co.y *= f
    _done(o, "c_2b2c45")
    bpy.ops.mesh.primitive_cone_add(vertices=9, radius1=0.17, radius2=0.0, depth=0.34, location=B(0, 0.84, 0))
    _done(bpy.context.object, "c_dfe3f2")
    finish("mountain")


# car, rider and tree now come from CC0 models (tools/import_cc0.py writes them); the
# functions above stay as the fallback look and are not exported here.
for f in (person, suitcase, bike3, wheel, drone, rotor, crate,
          counter, scanner, gate, bench, kiosk, photo, shutter, plant, lamp, deer, mountain):
    f()
building("building_a", 11, "e_ffcd78", "e_78c8ff")
building("building_b", 23, "e_78c8ff", "e_ff8fa3")
print("models written to", os.path.abspath(OUT))
