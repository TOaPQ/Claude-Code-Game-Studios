# PROTOTYPE - NOT FOR PRODUCTION
# Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
#
# Builds every model the game uses and writes them as OBJ into Assets/Resources/Models.
#   blender -b -P tools/make_models.py            (add "-- --preview out.png" for a test render)
# Shapes follow photos of real machines and tokens; the list is in tools/REFERENCES.md.
# Nothing is downloaded or copied in: every shape is made here, so there is no third-party asset licence.
# Sizes are in Unity units and mirror Assets/Scripts/Data.cs (HalfW, EdgeZ, GutZ, ...).
# Unity reads OBJ with X flipped, so a Unity point (X, Y, Z) is built at Blender (-X, -Z, Y).
import bpy, bmesh, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Models")
HW, EZ, GZ, WZ, ST, TF, TZ, THICK = 6.0, 13.0, 10.0, 0.5, 1.2, -3.4, 16.6, 0.17

FONTS = [
    os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Resources", "Fonts", "NanumSquareRoundB.ttf"),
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
    "WheelC": (0.95, 0.6, 0.05), "WheelD": (0.15, 0.6, 0.3), "Face": (0.9, 0.6, 0.15), "Emblem": (0.98, 0.9, 0.6),
    "Enamel": (0.75, 0.08, 0.2), "LedPink": (1, 0.25, 0.6), "LedCyan": (0.2, 0.9, 0.85), "LedGold": (1, 0.75, 0.2),
    "WheelText": (1, 0.96, 0.85), "GlassPane": (0.6, 0.8, 0.9), "ShelfTop": (0.1, 0.12, 0.25), "Star": (1, 0.85, 0.4),
    "Mirror": (0.9, 0.92, 0.95), "Alu": (0.7, 0.72, 0.75), "LedRed": (1, 0.1, 0.1), "PrintYellow": (0.95, 0.75, 0.1),
    "PrintRed": (0.8, 0.08, 0.12), "PrintBlue": (0.05, 0.08, 0.3), "PrintPurple": (0.3, 0.12, 0.5),
}
GLOW = ("Bulb", "Neon", "LedPink", "LedCyan", "LedGold", "LedRed", "Star")


def U(x, y, z):
    return (-x, -z, y)


def mat(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        c = PREVIEW_COL.get(name, (0.5, 0.5, 0.5))
        m.diffuse_color = (c[0], c[1], c[2], 1)
        m.use_nodes = True
        b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)  # node names are localised
        if b:
            b.inputs["Base Color"].default_value = (c[0], c[1], c[2], 1)
            if name in ("Gold", "Chrome", "Face", "Emblem", "Mirror", "Alu"):
                b.inputs["Metallic"].default_value = 1.0
                b.inputs["Roughness"].default_value = 0.25
            if name == "GlassPane":
                b.inputs["Alpha"].default_value = 0.12
                b.inputs["Roughness"].default_value = 0.05
                m.blend_method = "BLEND"
            if name in GLOW:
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


def box(center, size, material, bevel=0.04, face_uv=False):
    """face_uv=True gives every face the whole 0..1 texture square (the felt print covers a face once)."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=U(*center))
    o = bpy.context.active_object
    o.scale = (size[0], size[2], size[1])
    if face_uv:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.reset()
        bpy.ops.object.mode_set(mode="OBJECT")
    return finish(o, material, bevel)


def star(center, r, depth, material):
    """Five-pointed star facing the player (+Z)."""
    bm = bmesh.new()
    pts = []
    for i in range(10):
        a = i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.42
        pts.append((rr * math.sin(a), rr * math.cos(a)))
    f = [bm.verts.new((x, -depth / 2, y)) for x, y in pts]
    b = [bm.verts.new((x, depth / 2, y)) for x, y in pts]
    cf, cb = bm.verts.new((0, -depth, 0)), bm.verts.new((0, depth / 2, 0))
    for i in range(10):
        j = (i + 1) % 10
        bm.faces.new((cf, f[i], f[j])); bm.faces.new((cb, b[j], b[i])); bm.faces.new((f[i], b[i], b[j], f[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("star"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("star", me)
    bpy.context.collection.objects.link(o)
    o.location = U(*center)
    return finish(o, material, 0, 20)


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


def text(body, center, size, depth, material, flat=False, flip=False, chamfer=0.0, res=3):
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
    cu.resolution_u = res
    if chamfer > 0:  # a stamped relief has sloped sides, not the vertical walls of plain extruded type
        cu.bevel_depth = chamfer
        cu.bevel_resolution = 0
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


def lathe(profile, material, n=40, reed=0.0):
    """Spins a (radius, height) profile around the up axis. A radius of 0 closes the shape.
    reed > 0 pulls every other pair of columns in at the widest rings, which reads as a milled coin edge."""
    bm = bmesh.new()
    rings = []
    rmax = max(r for r, _ in profile)
    for r, h in profile:
        if r <= 1e-6:
            rings.append([bm.verts.new((0, 0, h))])
        else:
            ring = []
            for i in range(n):
                rr = r - reed if (reed > 0 and r >= rmax - 1e-6 and (i // 2) % 2 == 1) else r
                ring.append(bm.verts.new((rr * math.cos(i * 2 * math.pi / n), rr * math.sin(i * 2 * math.pi / n), h)))
            rings.append(ring)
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
# Built from photos of real arcade tokens (tools/REFERENCES.md, T1-T4): a plain raised rim, a ring of
# radial denticles just inside it, a slightly sunk field, and a chamfered relief in the middle.

COINS = {  # id: (radius, emblem)
    "copper": (0.50, "1"), "silver": (0.50, "3"), "gold": (0.55, "8"),
    "seed": (0.50, "씨"), "water": (0.46, "물"), "tree": (0.85, "나무"),
    "rabbit": (0.50, "토"), "cat": (0.55, "냥"), "rat": (0.42, "쥐"),
    "tnt": (0.55, "폭"), "multi": (0.55, "×"), "star": (0.55, "단"),
}


def denticles(r_in, r_out, h, rise, teeth, up, material):
    """A flat ring whose surface is a saw of radial ridges (the tick marks stamped inside a token's rim)."""
    bm = bmesh.new()
    cols = []
    for i in range(teeth * 2):
        a = i * math.pi / teeth
        z = h + (rise if i % 2 == 0 else 0.0) * (1 if up else -1)
        cols.append((bm.verts.new((r_in * math.cos(a), r_in * math.sin(a), z)),
                     bm.verts.new((r_out * math.cos(a), r_out * math.sin(a), z))))
    n = len(cols)
    for i in range(n):
        a, b = cols[i], cols[(i + 1) % n]
        bm.faces.new((a[0], a[1], b[1], b[0]) if up else (b[0], b[1], a[1], a[0]))
    me = bpy.data.meshes.new("dent"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("dent", me)
    bpy.context.collection.objects.link(o)
    return finish(o, material, 0, 20)


def disc(radius, h, up, material, n=32):
    bm = bmesh.new()
    c = bm.verts.new((0, 0, h))
    ring = [bm.verts.new((radius * math.cos(i * 2 * math.pi / n), radius * math.sin(i * 2 * math.pi / n), h)) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((c, ring[i], ring[j]) if up else (c, ring[j], ring[i]))
    me = bpy.data.meshes.new("disc"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("disc", me)
    bpy.context.collection.objects.link(o)
    return finish(o, material, 0, 0)


def coin(cid, r, glyph):
    """Slots: Face (rim and reeded edge), Enamel (the sunk field), Emblem (denticle ring and the relief)."""
    t, rim, dip, bev = THICK, 0.085 * r / 0.5, 0.022, 0.018
    inner = r - rim - 0.014
    prof = [(inner, t / 2 - dip), (r - rim, t / 2), (r - bev, t / 2), (r, t / 2 - bev),
            (r, -t / 2 + bev), (r - bev, -t / 2), (r - rim, -t / 2), (inner, -t / 2 + dip)]
    parts = [lathe(prof, "Face", 64, 0.007)]
    band = 0.085 * r / 0.5
    for s in (1, -1):
        h = s * (t / 2 - dip)
        parts.append(disc(inner + 0.002, h, s > 0, "Enamel", 32))
        parts.append(denticles(inner - band, inner - 0.004, h + s * 0.002, 0.013, 32, s > 0, "Emblem"))
    size = (inner - band) * (1.5 if len(glyph) == 1 else 0.82)
    for flip in (False, True):
        y = (t / 2 - dip + 0.006) * (-1 if flip else 1)
        parts.append(text(glyph, (0, y, 0), size, 0.012, "Emblem", flat=True, flip=flip, chamfer=0.007, res=1))
    return join(parts, "coin_" + cid)


# ---------------------------------------------------------------- machine
# Built from photos of real pushers (tools/REFERENCES.md, M1-M12). The physics shapes (bed, side walls,
# side gaps, shelf, tray) are unchanged; everything here is what a real cabinet puts around them.

def bulbs(points, r=0.16):
    return [ball(p, r, "Bulb", 8) for p in points]


def sunburst(center, r0, r1, rays, material):
    """Flat rays fanning out on the back panel (facing +Z), like the printed art behind a prize wheel."""
    bm = bmesh.new()
    for i in range(rays):
        a0 = (i * 2) * math.pi / rays
        a1 = (i * 2 + 1) * math.pi / rays
        v = [bm.verts.new((r * math.sin(a), 0, r * math.cos(a))) for r, a in ((r0, a0), (r1, a0), (r1, a1), (r0, a1))]
        bm.faces.new(v)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("burst"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("burst", me)
    bpy.context.collection.objects.link(o)
    o.location = U(*center)
    o = finish(o, material, 0, 0)
    # make every ray face the player (-Y in Blender is +Z in Unity)
    for poly in o.data.polygons:
        if poly.normal.y > 0:
            poly.flip()
    return o


PRINT = ["PrintYellow", "PrintRed", "PrintBlue", "PrintPurple"]


def machine():
    p = []
    # --- playfield bed: a printed glossy laminate, with a rounded chrome lip where coins win (M3, M4, M5)
    p.append(box((0, -0.3, EZ / 2), (HW * 2, 0.6, EZ), "Felt", 0.0, True))
    p.append(cyl((0, -0.075, EZ + 0.01), 0.07, HW * 2 + 0.2, "Chrome", "x", 12))
    p.append(box((0, -0.5, EZ + 0.04), (HW * 2 + 0.2, 0.4, 0.1), "Chrome", 0.02))
    for s in (-1, 1):
        # side walls: mirror liners facing the coins (M1, M4), brushed aluminium rail with a row of holes on top (M5, M8)
        p.append(box((s * (HW + 0.8), 1.2, (GZ - 1) / 2), (1.6, 3.6, GZ + 1), "Cabinet", 0.12))
        p.append(box((s * (HW + 0.002), 1.55, (GZ + WZ) / 2), (0.02, 2.5, GZ - WZ - 0.1), "Mirror", 0.0))
        p.append(box((s * (HW + 0.8), 3.05, (GZ - 1) / 2), (1.74, 0.16, GZ + 1.1), "Alu", 0.04))
        for k in range(15):
            p.append(cyl((s * (HW + 0.8), 3.135, -0.3 + k * 0.7), 0.17, 0.02, "Black", "y", 10))
        p.append(cyl((s * (HW + 0.04), 0.14, (GZ + WZ) / 2), 0.07, GZ - WZ, "Chrome", "z", 12))
        # outer wall beside the side gap, and the gap itself: a striped house slot (M1 "LOSE", M4 colour strips)
        p.append(box((s * (HW + 1.85), 1.2, (GZ + EZ) / 2), (0.5, 3.6, EZ - GZ), "Cabinet", 0.1))
        p.append(box((s * (HW + 1.85), 3.05, (GZ + EZ) / 2), (0.64, 0.16, EZ - GZ + 0.1), "Alu", 0.04))
        for i in range(4):
            p.append(box((s * (HW + 0.8), -2.6, GZ + 0.375 + i * 0.75), (1.6, 0.2, 0.75), PRINT[i % 2], 0.0))
        p.append(box((s * (HW + 0.8), -1.0, GZ + 0.03), (1.6, 0.9, 0.06), "PrintRed", 0.0))
        # shell below the board
        p.append(box((s * (HW + 1.85), -2.25, EZ / 2), (0.5, 3.3, EZ), "Cabinet", 0.1))
        p.append(box((s * (HW + 0.8), -2.25, (GZ - 1) / 2), (1.6, 3.3, GZ + 1), "CabinetDark", 0.0))
        # tray sides with a chrome cap
        p.append(box((s * (HW + 0.5), (TF - 0.6) / 2, (EZ + TZ) / 2), (0.4, -0.6 - TF, TZ - EZ + 0.6), "Cabinet", 0.08))
        p.append(box((s * (HW + 0.5), -0.56, (EZ + TZ) / 2), (0.5, 0.12, TZ - EZ + 0.7), "Chrome", 0.03))
    # --- back panel: printed art with a sunburst behind the wheel (M1, M11), a strip of picture tiles and a
    #     small red counter display low down (M5, M8)
    p.append(box((0, (ST + 0.06 + 8) / 2, WZ - 0.75), (HW * 2 + 3.2, 8 - ST - 0.06, 1.5), "CabinetDark", 0.05))
    p.append(box((0, 4.75, WZ + 0.008), (HW * 2 - 0.1, 6.1, 0.016), "PrintBlue", 0.0))
    p.append(sunburst((0, 5.0, WZ + 0.022), 1.95, 4.6, 14, "PrintPurple"))
    p.append(box((0, ST + 0.3, WZ + 0.03), (HW * 2, 0.08, 0.06), "Chrome", 0.0))
    for i in range(8):
        p.append(box((-1.75 + i * 0.98, 2.25, WZ + 0.04), (0.9, 0.62, 0.05), PRINT[i % 4], 0.03))
    p.append(box((-4.15, 2.25, WZ + 0.05), (1.9, 0.66, 0.08), "Black", 0.03))
    p.append(text("0888", (-4.15, 2.25, WZ + 0.1), 0.42, 0.02, "LedRed"))
    # coin entry: a slim slot in the back wall on the drop line
    p.append(box((0, 3.12, WZ + 0.05), (HW * 2, 0.22, 0.1), "Black", 0.0))
    p.append(box((0, 3.27, WZ + 0.08), (HW * 2 + 0.1, 0.06, 0.14), "Alu", 0.02))
    p.append(box((0, 2.97, WZ + 0.08), (HW * 2, 0.05, 0.08), "LedGold", 0.0))
    # clear acrylic guard hanging in front of the entry on two brackets (M3, M4, M9)
    p.append(box((0, 3.75, WZ + 0.22), (HW * 2 - 0.4, 0.7, 0.04), "GlassPane", 0.0))
    for x in (-4.2, 4.2):
        p.append(box((x, 3.75, WZ + 0.12), (0.12, 0.5, 0.2), "Alu", 0.02))
    # --- header: a lit sign box with a rounded crown and chasing bulbs (M7, M11, M12)
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=1.0, depth=1.7, location=U(0, 9.3, WZ - 0.75), rotation=(math.pi / 2, 0, 0))
    o = bpy.context.active_object
    o.scale = (5.2, 1.75, 1.0)
    p.append(finish(o, "Cabinet", 0.12))
    p.append(box((0, 8.7, WZ - 0.65), (HW * 2 + 4.0, 1.5, 1.9), "Cabinet", 0.25))
    p.append(box((0, 8.7, WZ + 0.31), (HW * 2 + 3.4, 1.1, 0.06), "Black", 0.0))
    p.append(text("와 르 르", (0, 8.7, WZ + 0.36), 0.95, 0.14, "Neon"))
    p += bulbs([(-7.6 + i * 0.8, y, WZ + 0.34) for i in range(20) for y in (9.32, 8.08)], 0.13)
    p += bulbs([(4.9 * math.sin(a), 9.45 + 1.5 * math.cos(a), WZ + 0.12) for a in [math.radians(d) for d in range(-60, 61, 12)]], 0.12)
    p.append(star((0, 10.25, WZ + 0.14), 0.5, 0.1, "Star"))
    for y in (9.5, 7.9):
        p.append(box((0, y, WZ + 0.32), (HW * 2 + 3.7, 0.07, 0.06), "LedPink", 0.0))
    # wheel surround and pointer
    bpy.ops.mesh.primitive_torus_add(major_radius=1.72, minor_radius=0.11, major_segments=40, minor_segments=8, location=U(0, 5.0, WZ + 0.1), rotation=(math.pi / 2, 0, 0))
    p.append(finish(bpy.context.active_object, "Gold", 0, 0))
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.26, depth=0.6, location=U(0, 6.85, WZ + 0.3), rotation=(math.pi, 0, 0))
    p.append(finish(bpy.context.active_object, "Gold", 0, 20))
    p += bulbs([(1.95 * math.sin(i * math.pi / 8), 5.0 + 1.95 * math.cos(i * math.pi / 8), WZ + 0.06) for i in range(16) if i != 0], 0.1)
    # --- tray: brushed metal back under the win lip (M4 has a mirror there), chrome cap on the front lip
    p.append(box((0, TF - 0.25, (EZ + TZ) / 2), (HW * 2 + 1.6, 0.5, TZ - EZ + 0.6), "Felt", 0.0, True))
    p.append(box((0, (TF - 0.6) / 2, EZ - 0.3), (HW * 2 + 1.6, -0.6 - TF, 0.5), "CabinetDark", 0.0))
    p.append(box((0, (TF - 0.75) / 2, EZ - 0.04), (HW * 2 + 0.6, -0.95 - TF, 0.02), "Alu", 0.0))
    p.append(box((0, TF + 0.7, TZ + 0.15), (HW * 2 + 1.6, 1.4, 0.3), "Cabinet", 0.1))
    p.append(box((0, TF + 1.44, TZ + 0.15), (HW * 2 + 1.7, 0.12, 0.42), "Chrome", 0.04))
    p.append(box((0, TF + 1.1, TZ + 0.31), (HW * 2 + 1.2, 0.1, 0.04), "LedCyan", 0.0))
    # --- plinth: moulded base on a recessed kick board with levelling feet (M7, M11, M12)
    p.append(box((0, -4.95, 8.0), (HW * 2 + 4.4, 2.0, 19.6), "Cabinet", 0.3))
    p.append(box((0, -6.05, 8.0), (HW * 2 + 3.7, 0.2, 18.9), "Black", 0.0))
    for sx in (-1, 1):
        for z in (-1.0, 17.0):
            p.append(cyl((sx * (HW + 1.5), -6.1, z), 0.4, 0.1, "Chrome", "y", 16))
        p.append(box((sx * (HW + 2.21), -4.0, 8.0), (0.05, 0.1, 19.2), "Chrome", 0.0))
    p.append(box((0, -4.0, 17.81), (HW * 2 + 4.0, 0.1, 0.05), "Chrome", 0.0))
    # front of the plinth: two payout cups, a coin door with a slot and two lit buttons (M7, M12)
    for sx in (-1, 1):
        p.append(box((sx * 4.3, -5.05, 17.81), (2.6, 0.9, 0.06), "Black", 0.03))
        p.append(box((sx * 4.3, -5.55, 17.9), (2.8, 0.12, 0.22), "Chrome", 0.04))
    p.append(box((0, -5.0, 17.82), (2.4, 1.3, 0.06), "Alu", 0.03))
    p.append(box((0, -4.62, 17.86), (0.6, 0.09, 0.03), "Black", 0.0))
    p.append(cyl((-0.55, -5.2, 17.88), 0.24, 0.1, "LedGold", "z", 16))
    p.append(cyl((0.55, -5.2, 17.88), 0.24, 0.1, "LedCyan", "z", 16))
    p.append(box((0, -4.3, 17.82), (HW * 2 + 3.6, 0.1, 0.05), "LedPink", 0.0))
    # tower pedestal (right) and a matching finial (left)
    p.append(cyl((HW + 0.8, 3.12, 4.0), 0.72, 0.12, "Gold", "y", 32, 0.03))
    p.append(cyl((-HW - 0.8, 3.12, 4.0), 0.5, 0.12, "Gold", "y", 32, 0.03))
    p.append(ball((-HW - 0.8, 3.62, 4.0), 0.42, "Chrome", 20))
    # --- glazed upper cabinet: black frame posts and rails, glass side panes, light strips up the posts (M11, M12)
    for s in (-1, 1):
        x = s * (HW + 1.5)
        z0, z1 = WZ + 0.15, GZ - 0.3
        p.append(box((x, 4.85, (z0 + z1) / 2), (0.05, 3.5, z1 - z0), "GlassPane", 0.0))
        for z in (z0, z1):
            p.append(box((x, 5.0, z), (0.24, 3.8, 0.24), "Black", 0.04))
        p.append(box((x, 6.9, (z0 + z1) / 2), (0.24, 0.24, z1 - z0 + 0.24), "Black", 0.04))
        p.append(box((x, 7.04, (z0 + z1) / 2), (0.1, 0.05, z1 - z0), "Chrome", 0.0))
        p.append(box((x, 5.0, z1 + 0.13), (0.1, 3.5, 0.03), "LedPink" if s < 0 else "LedCyan", 0.0))
        # light strips: up the front of the outer walls, along the inner top edge of the side walls
        p.append(box((s * (HW + 1.85), 1.2, EZ + 0.02), (0.14, 3.3, 0.05), "LedPink", 0.02))
        p.append(box((s * (HW + 0.03), 2.9, (GZ + WZ) / 2), (0.05, 0.08, GZ - WZ - 0.2), "LedCyan", 0.0))
        p.append(box((s * (HW + 1.85), -2.6, EZ + 0.02), (0.14, 2.4, 0.05), "LedCyan", 0.02))
        p.append(star((s * 8.55, 8.7, WZ + 0.4), 0.42, 0.08, "Star"))
    return join(p, "machine")


def pusher():
    """Origin: bottom centre of the shelf's front face. It reaches back along -Z.
    A glossy dark deck with a rounded chrome nose and a mirror front, as on M2, M4 and M9."""
    w = HW * 2 - 0.1
    p = [box((0, 0.6, -4.05), (w, 1.18, 7.9), "Glass", 0.03),
         box((0, 0.56, -0.02), (w, 1.0, 0.04), "Mirror", 0.0),
         cyl((0, 1.2 - 0.09, -0.09), 0.09, w, "Chrome", "x", 16),
         box((0, 0.1, -0.005), (w, 0.18, 0.03), "PrintRed", 0.0),
         box((0, 1.185, -4.1), (w - 0.2, 0.012, 7.7), "ShelfTop", 0.0),
         box((0, 1.19, -0.3), (w - 0.1, 0.014, 0.08), "LedGold", 0.0)]
    return join(p, "pusher")


WHEEL_LABELS = ["동전비", "금화비", "배율+", "피버", "티켓", "묶음×2", "탑", "흔들기"]  # same order as Data.Wheel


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
    parts.append(ball((0, 0, 0.15), 0.14, "Chrome", 12))
    bpy.ops.mesh.primitive_torus_add(major_radius=R - 0.03, minor_radius=0.045, major_segments=48, minor_segments=6, location=U(0, 0, 0.06), rotation=(math.pi / 2, 0, 0))
    parts.append(finish(bpy.context.active_object, "Gold", 0, 0))
    # Raised labels. Unity turns the wheel by (i + 0.5) * 45 degrees to stop on slot i, which brings the
    # local point (sin a, cos a) to the top, so label i is built upright at the top and turned to that point.
    from mathutils import Matrix
    for i, lab in enumerate(WHEEL_LABELS):
        a = (i + 0.5) * math.pi / 4
        o = text(lab, (0, 0, 0), 0.25 if len(lab) <= 3 else 0.2, 0.03, "WheelText")
        if o is None:
            continue
        o.data.transform(Matrix.Translation((0, -th / 2 - 0.012, 1.08)))
        o.data.transform(Matrix.Rotation(-a, 4, "Y"))
        parts.append(o)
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
    bg = next((n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND"), None)  # the node name is localised
    if bg:
        bg.inputs[0].default_value = (0.05, 0.035, 0.07, 1)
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
