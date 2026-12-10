"""
Veilstrike - weapon models (Blender 4.x). Original designs in the style of common real-world types,
built from side profiles so the silhouettes read like real guns. No brand markings.

    blender -b --factory-startup --python build_weapons.py -- <models_root> [<icons_dir>]

Exports <models_root>/Weapons/:
    Pistol    compact pistol with a long suppressor          (wpn_pistol_sd)
    SMG       roller-delayed style 9 mm SMG, curved mag      (wpn_smg)
    Shotgun   pump-action 12 gauge                           (wpn_shotgun)
    Rifle     stamped-receiver 7.62 rifle, wood furniture    (wpn_rifle)  - also carried by guards
    Carbine   flat-top 5.56 carbine with rails and red dot   (wpn_carbine)
    Sniper    long marksman rifle with wood stock and scope  (wpn_sniper)
Convention: barrel along -Y, up = +Z, width = X, an empty "Muzzle" at the barrel tip.
With <icons_dir> also renders side-view pictures Weapon_<id>.png (transparent) for the UI.
"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import box, cyl, export, join, mat, reset_scene  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
ICONS = argv[1] if len(argv) > 1 else None


def palette():
    return dict(
        blued=mat("Blued_Steel", (0.07, 0.075, 0.08), 0.35, 0.95),
        steel=mat("Worn_Steel", (0.3, 0.3, 0.31), 0.4, 0.95),
        bright=mat("Bright_Steel", (0.55, 0.55, 0.56), 0.3, 1.0),
        poly=mat("Polymer", (0.045, 0.045, 0.05), 0.55),
        poly2=mat("Polymer_Grey", (0.12, 0.12, 0.13), 0.6),
        wood=mat("Wood_Walnut", (0.38, 0.17, 0.06), 0.5),
        wood2=mat("Wood_Light", (0.5, 0.26, 0.1), 0.55),
        glass=mat("Scope_Glass", (0.05, 0.12, 0.16), 0.05, 0.5),
        red=mat("Red_Dot", (1.0, 0.1, 0.05), 0.3, 0, emit=4.0),
        rubber=mat("Rubber", (0.03, 0.03, 0.03), 0.95),
        shell=mat("Shell_Red", (0.55, 0.06, 0.04), 0.5),
        brass=mat("Brass", (0.75, 0.55, 0.2), 0.3, 1.0),
    )


def prof(name, pts, width, material, x=0.0):
    """Extrude a side profile (list of (y, z) points, any shape) across X."""
    n = len(pts)
    verts = [(x - width / 2, y, z) for y, z in pts] + [(x + width / 2, y, z) for y, z in pts]
    faces = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, n + i, n + j, j))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    me.validate()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(material)
    # consistent normals, and triangulate so concave outlines import correctly
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    o.select_set(False)
    o.modifiers.new("tri", "TRIANGULATE").quad_method = "BEAUTY"
    return o


def tube(name, r, y0, y1, z, material, verts=14, x=0.0):
    return cyl(name, r, abs(y1 - y0), (x, (y0 + y1) / 2, z), material, axis="Y", verts=verts)


def arc_mag(name, top_front, top_back, depth, curve, width, material, segs=8):
    """Curved box magazine: top edge from top_front to top_back (y), bending forward by `curve` at the bottom."""
    pts_f, pts_b = [], []
    for i in range(segs + 1):
        t = i / segs
        bend = curve * t * t
        z = -0.02 - depth * t
        pts_f.append((top_front - bend, z))
        pts_b.append((top_back - bend * 1.1, z))
    return prof(name, pts_f + pts_b[::-1], width, material)


def rail(parent_parts, y0, y1, z, width, material, x=0.0, step=0.01, side=False):
    parent_parts.append(box("Rail", (width if not side else 0.008, abs(y1 - y0), 0.008 if not side else width),
                            (x, (y0 + y1) / 2, z), material))
    y = min(y0, y1) + step / 2
    while y < max(y0, y1):
        if side:
            parent_parts.append(box("Tooth", (0.012, step * 0.5, width * 1.1), (x, y, z), material))
        else:
            parent_parts.append(box("Tooth", (width * 1.15, step * 0.5, 0.006), (x, y, z + 0.006), material))
        y += step


def trigger_guard(p, y_front, y_back, z_top, depth, material, w=0.012):
    p.append(prof("TriggerGuard", [(y_front, z_top), (y_front, z_top - depth), (y_back, z_top - depth),
                                   (y_back, z_top - depth + 0.006), (y_front + 0.006, z_top - depth + 0.006),
                                   (y_front + 0.006, z_top)], w, material))
    p.append(prof("Trigger", [((y_front + y_back) / 2, z_top), ((y_front + y_back) / 2 + 0.006, z_top - depth * 0.7),
                              ((y_front + y_back) / 2 + 0.012, z_top - depth * 0.65), ((y_front + y_back) / 2 + 0.008, z_top)], 0.006, material))


def world_uvs(o):
    """Box-projected UVs in metres, so the surface textures (Editor/GunSkins.cs) tile at the same size on every part.
    Side and top faces put u along the barrel (-Y): steel brushing and wood grain run the length of the gun."""
    me = o.data
    uv = me.uv_layers.active or me.uv_layers.new(name="UVMap")
    mw = o.matrix_world
    for poly in me.polygons:
        n = poly.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            co = mw @ me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv = (co.y, co.z) if ax == 0 else (co.x, co.z) if ax == 1 else (co.y, co.x)


def soften(o):
    """Machined look: a tiny bevel on every hard edge, with weighted normals so flat faces stay flat."""
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.shade_smooth()
    bev = o.modifiers.new("Bevel", "BEVEL")
    bev.width = 0.0011
    bev.segments = 2
    bev.limit_method = "ANGLE"
    bev.angle_limit = math.radians(35)
    bev.harden_normals = True
    bev.miter_outer = "MITER_ARC"
    wn = o.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
    wn.keep_sharp = True
    wn.weight = 100


def finish(parts, name, muzzle_y, muzzle_z):
    gun = join(parts, name)
    world_uvs(gun)
    soften(gun)
    e = bpy.data.objects.new("Muzzle", None)
    e.empty_display_size = 0.02
    bpy.context.collection.objects.link(e)
    e.location = (0, muzzle_y, muzzle_z)
    e.parent = gun
    export(OUT, f"Weapons/{name}.fbx")
    return gun


# ------------------------------------------------------------------ rifle (stamped receiver, wood furniture)
def build_rifle():
    reset_scene()
    c = palette()
    p = []
    # receiver with the slanted rear, dust cover on top
    p.append(prof("Receiver", [(-0.13, -0.03), (0.17, -0.03), (0.19, 0.0), (0.19, 0.035), (0.12, 0.05),
                               (-0.13, 0.05)], 0.044, c["blued"]))
    p.append(prof("DustCover", [(-0.12, 0.05), (0.14, 0.05), (0.17, 0.035), (0.14, 0.062), (-0.1, 0.066)], 0.04, c["blued"]))
    p.append(box("SelectorLever", (0.004, 0.12, 0.014), (0.024, 0.02, 0.025), c["steel"]))
    p.append(box("ChargingHandle", (0.03, 0.012, 0.012), (0.035, -0.08, 0.04), c["steel"]))
    p.append(prof("RearSight", [(-0.14, 0.05), (-0.09, 0.05), (-0.1, 0.072), (-0.14, 0.07)], 0.03, c["blued"]))
    # wooden handguards around the gas tube
    p.append(prof("LowerHandguard", [(-0.14, -0.028), (-0.36, -0.018), (-0.37, 0.03), (-0.14, 0.045)], 0.05, c["wood"]))
    p.append(prof("UpperHandguard", [(-0.15, 0.05), (-0.33, 0.05), (-0.34, 0.072), (-0.16, 0.078)], 0.036, c["wood"]))
    p.append(tube("GasTube", 0.011, -0.33, -0.4, 0.062, c["blued"]))
    p.append(prof("GasBlock", [(-0.38, 0.008), (-0.42, 0.008), (-0.42, 0.072), (-0.38, 0.072)], 0.03, c["blued"]))
    p.append(tube("Barrel", 0.009, -0.13, -0.58, 0.018, c["blued"]))
    p.append(prof("FrontSight", [(-0.5, 0.0), (-0.54, 0.0), (-0.535, 0.075), (-0.52, 0.09), (-0.505, 0.075)], 0.026, c["blued"]))
    p.append(tube("MuzzleBrake", 0.013, -0.58, -0.63, 0.018, c["blued"], verts=10))
    # long curved magazine raked forward
    p.append(arc_mag("Magazine", -0.085, -0.02, 0.2, 0.09, 0.03, c["steel"]))
    for i in range(5):
        p.append(box("MagRib", (0.032, 0.005, 0.03), (0, -0.06 - i * 0.012 - (i * 0.03) ** 2, -0.06 - i * 0.03), c["blued"]))
    # pistol grip and trigger guard
    p.append(prof("Grip", [(0.06, -0.03), (0.105, -0.03), (0.14, -0.14), (0.1, -0.15), (0.07, -0.06)], 0.034, c["wood"]))
    trigger_guard(p, 0.0, 0.06, -0.03, 0.045, c["blued"])
    # stock: tapers down to the butt
    p.append(prof("Stock", [(0.18, 0.035), (0.54, 0.012), (0.55, -0.12), (0.5, -0.12), (0.2, -0.04), (0.18, -0.03)],
                  0.042, c["wood"]))
    p.append(prof("ButtPlate", [(0.55, 0.012), (0.565, 0.012), (0.565, -0.12), (0.55, -0.12)], 0.044, c["blued"]))
    p.append(box("SlingLoop", (0.006, 0.02, 0.025), (0.026, 0.42, -0.07), c["steel"]))
    # rivets on the stamped receiver, trunnion block, handguard retainer, cleaning rod, mag catch, front sling swivel
    for s_ in (-1, 1):
        for y, z in ((-0.115, -0.012), (-0.095, -0.012), (-0.115, 0.022), (0.15, -0.012), (0.165, 0.02), (0.02, -0.022)):
            p.append(cyl("Rivet", 0.0035, 0.004, (s_ * 0.0235, y, z), c["bright"], axis="X", verts=8))
    p.append(box("Trunnion", (0.046, 0.03, 0.06), (0, -0.125, 0.008), c["blued"]))
    p.append(box("HandguardRetainer", (0.054, 0.012, 0.05), (0, -0.362, 0.006), c["blued"]))
    p.append(tube("CleaningRod", 0.003, -0.15, -0.53, -0.006, c["steel"], verts=8))
    p.append(box("MagCatch", (0.034, 0.012, 0.016), (0, 0.0, -0.038), c["blued"]))
    p.append(cyl("FrontSwivel", 0.008, 0.004, (0.0, -0.405, -0.022), c["steel"], axis="X", verts=10))
    for k in range(3):
        p.append(box("FingerGroove", (0.052, 0.04, 0.004), (0, -0.2 - k * 0.05, -0.012), c["wood2"]))
    p.append(box("BrakeSlot", (0.03, 0.012, 0.004), (0, -0.605, 0.031), c["bright"]))
    return finish(p, "Rifle", -0.63, 0.018)


# ------------------------------------------------------------------ carbine (flat-top, rails, red dot)
def build_carbine():
    reset_scene()
    c = palette()
    p = []
    p.append(prof("Upper", [(-0.08, 0.0), (0.17, 0.0), (0.17, 0.05), (-0.08, 0.05)], 0.04, c["poly"]))
    p.append(prof("Lower", [(-0.06, 0.0), (0.16, 0.0), (0.16, -0.035), (0.1, -0.045), (-0.03, -0.045), (-0.06, -0.02)],
                  0.038, c["poly"]))
    p.append(prof("MagWell", [(-0.05, -0.045), (0.015, -0.045), (0.015, -0.075), (-0.05, -0.075)], 0.04, c["poly"]))
    rail(p, -0.08, 0.17, 0.056, 0.022, c["poly"])
    p.append(box("ForwardAssist", (0.018, 0.03, 0.018), (0.025, 0.09, 0.035), c["poly"]))
    p.append(box("EjectionPort", (0.002, 0.06, 0.02), (0.021, 0.02, 0.025), c["blued"]))
    # free-float rail handguard with side / bottom rails
    p.append(prof("Handguard", [(-0.08, -0.025), (-0.36, -0.025), (-0.36, 0.05), (-0.08, 0.05)], 0.05, c["poly2"]))
    rail(p, -0.09, -0.36, 0.056, 0.022, c["poly2"])
    for s in (-1, 1):
        rail(p, -0.14, -0.33, 0.012, 0.022, c["poly2"], x=s * 0.027, side=True)
    p.append(prof("VertGrip", [(-0.25, -0.025), (-0.29, -0.025), (-0.285, -0.11), (-0.255, -0.11)], 0.028, c["poly"]))
    p.append(tube("Barrel", 0.008, -0.36, -0.5, 0.02, c["blued"]))
    p.append(prof("FrontSight", [(-0.4, 0.008), (-0.43, 0.008), (-0.42, 0.08), (-0.41, 0.08)], 0.02, c["blued"]))
    p.append(tube("FlashHider", 0.012, -0.5, -0.54, 0.02, c["blued"], verts=10))
    # straight-ish box magazine
    p.append(arc_mag("Magazine", -0.045, 0.012, 0.16, 0.03, 0.028, c["poly2"]))
    p.append(prof("Grip", [(0.07, -0.035), (0.11, -0.035), (0.145, -0.14), (0.11, -0.15), (0.08, -0.06)], 0.032, c["poly"]))
    trigger_guard(p, 0.01, 0.07, -0.035, 0.035, c["poly"])
    # buffer tube + collapsible stock
    p.append(tube("BufferTube", 0.016, 0.17, 0.37, 0.025, c["poly"]))
    p.append(prof("Stock", [(0.26, 0.045), (0.4, 0.045), (0.41, -0.08), (0.37, -0.08), (0.3, -0.005), (0.26, -0.005)],
                  0.04, c["poly"]))
    p.append(prof("ButtPad", [(0.4, 0.045), (0.415, 0.045), (0.415, -0.08), (0.405, -0.08)], 0.042, c["rubber"]))
    # red dot sight
    p.append(prof("Optic", [(-0.04, 0.062), (0.04, 0.062), (0.035, 0.11), (-0.035, 0.11)], 0.034, c["poly"]))
    p.append(tube("OpticWindow", 0.016, -0.045, 0.045, 0.092, c["glass"], verts=16))
    p.append(box("Dot", (0.003, 0.003, 0.003), (0, -0.04, 0.092), c["red"]))
    # charging handle, castle nut, mag release, bolt catch, dust cover, flip-up rear sight, flash-hider prongs, mag ribs
    p.append(box("ChargingHandle", (0.05, 0.02, 0.01), (0, 0.18, 0.045), c["poly"]))
    p.append(tube("CastleNut", 0.021, 0.17, 0.182, 0.025, c["blued"], verts=12))
    p.append(cyl("MagRelease", 0.006, 0.006, (0.022, -0.01, -0.025), c["steel"], axis="X", verts=10))
    p.append(box("BoltCatch", (0.004, 0.02, 0.014), (-0.021, -0.02, -0.02), c["steel"]))
    p.append(box("DustCover", (0.003, 0.05, 0.018), (0.0215, 0.035, 0.025), c["blued"]))
    p.append(prof("RearSight", [(0.13, 0.06), (0.16, 0.06), (0.158, 0.085), (0.135, 0.085)], 0.02, c["poly"]))
    for k in range(4):
        p.append(box("HiderSlot", (0.026, 0.02, 0.003), (0, -0.52, 0.02 + (k - 1.5) * 0.007), c["poly"]))
    for k in range(4):
        p.append(box("MagRib", (0.03, 0.004, 0.004), (0, -0.02 - k * 0.002, -0.1 - k * 0.022), c["poly"]))
    p.append(box("TakedownPin", (0.042, 0.006, 0.006), (0, 0.15, -0.012), c["steel"]))
    return finish(p, "Carbine", -0.54, 0.02)


# ------------------------------------------------------------------ SMG (roller-delayed style)
def build_smg():
    reset_scene()
    c = palette()
    p = []
    p.append(tube("Receiver", 0.024, -0.14, 0.19, 0.03, c["blued"], verts=16))
    p.append(prof("ReceiverLower", [(-0.13, 0.0), (0.17, 0.0), (0.17, 0.03), (-0.13, 0.03)], 0.042, c["blued"]))
    p.append(tube("CockingTube", 0.012, -0.14, -0.27, 0.05, c["blued"]))
    p.append(box("CockingHandle", (0.03, 0.01, 0.01), (-0.025, -0.24, 0.055), c["steel"]))
    # rear drum sight and hooded front sight
    p.append(tube("RearDrum", 0.016, 0.13, 0.16, 0.068, c["blued"], verts=12))
    p.append(prof("FrontSightHood", [(-0.22, 0.04), (-0.27, 0.04), (-0.27, 0.085), (-0.22, 0.085)], 0.03, c["blued"]))
    p.append(prof("Handguard", [(-0.12, -0.035), (-0.29, -0.03), (-0.3, 0.02), (-0.12, 0.025)], 0.052, c["poly"]))
    p.append(tube("Barrel", 0.008, -0.27, -0.34, 0.03, c["blued"]))
    p.append(tube("TriLug", 0.012, -0.32, -0.345, 0.03, c["blued"], verts=6))
    # slim curved magazine with strong forward curve
    p.append(prof("MagWell", [(-0.085, 0.0), (0.025, 0.0), (0.025, -0.02), (-0.085, -0.035)], 0.044, c["blued"]))
    p.append(arc_mag("Magazine", -0.075, -0.03, 0.17, 0.06, 0.028, c["blued"]))
    # trigger group / grip housing
    p.append(prof("TriggerHousing", [(0.02, 0.0), (0.17, 0.0), (0.17, -0.025), (0.12, -0.03), (0.02, -0.02)], 0.038, c["poly"]))
    p.append(prof("Grip", [(0.08, -0.03), (0.12, -0.03), (0.15, -0.13), (0.115, -0.14), (0.09, -0.06)], 0.034, c["poly"]))
    trigger_guard(p, 0.025, 0.08, -0.02, 0.04, c["poly"])
    # retractable stock: two rails and a butt pad
    for s in (-1, 1):
        p.append(tube("StockRod", 0.006, 0.19, 0.36, 0.03, c["steel"], x=s * 0.02, verts=8))
    p.append(prof("ButtPad", [(0.35, 0.06), (0.375, 0.06), (0.375, -0.05), (0.35, -0.05)], 0.05, c["poly"]))
    # magazine ribs, paddle release, sling loops, fire selector, ejection port
    for k in range(5):
        p.append(box("MagRib", (0.03, 0.004, 0.004), (0, -0.06 - k * 0.006 - (k * 0.02) ** 2, -0.05 - k * 0.025), c["steel"]))
    p.append(box("PaddleRelease", (0.02, 0.025, 0.006), (0, -0.005, -0.028), c["steel"]))
    for y in (-0.2, 0.18):
        p.append(cyl("SlingLoop", 0.007, 0.004, (0.025, y, 0.03), c["steel"], axis="X", verts=10))
    p.append(box("Selector", (0.004, 0.016, 0.01), (0.021, 0.11, -0.01), c["steel"]))
    p.append(box("EjectionPort", (0.003, 0.04, 0.014), (0.0245, -0.03, 0.035), c["poly"]))
    return finish(p, "SMG", -0.345, 0.03)


# ------------------------------------------------------------------ pump shotgun
def build_shotgun():
    reset_scene()
    c = palette()
    p = []
    p.append(prof("Receiver", [(-0.05, -0.03), (0.2, -0.03), (0.2, 0.03), (0.17, 0.05), (-0.05, 0.05)], 0.046, c["poly2"]))
    p.append(box("EjectionPort", (0.002, 0.07, 0.025), (0.024, 0.07, 0.02), c["blued"]))
    p.append(tube("Barrel", 0.012, -0.05, -0.68, 0.036, c["blued"]))
    p.append(tube("MagTube", 0.013, -0.05, -0.6, 0.002, c["blued"]))
    p.append(prof("BarrelClamp", [(-0.57, -0.012), (-0.6, -0.012), (-0.6, 0.05), (-0.57, 0.05)], 0.03, c["blued"]))
    p.append(cyl("Bead", 0.004, 0.006, (0, -0.67, 0.05), c["bright"], axis="Z", verts=8))
    # ribbed pump
    p.append(prof("Pump", [(-0.17, -0.025), (-0.39, -0.025), (-0.39, 0.024), (-0.17, 0.024)], 0.05, c["poly"]))
    for i in range(9):
        p.append(box("PumpRib", (0.054, 0.006, 0.042), (0, -0.19 - i * 0.022, 0.0), c["poly2"]))
    trigger_guard(p, 0.03, 0.09, -0.03, 0.04, c["poly"])
    # sporting-style stock with integrated grip
    p.append(prof("Stock", [(0.2, 0.045), (0.58, 0.015), (0.59, -0.125), (0.54, -0.125), (0.24, -0.06), (0.16, -0.09),
                            (0.12, -0.085), (0.13, -0.03)], 0.044, c["poly"]))
    p.append(prof("ButtPad", [(0.59, 0.015), (0.61, 0.015), (0.61, -0.125), (0.59, -0.125)], 0.046, c["rubber"]))
    # side saddle with four spare shells, safety button, sling stud
    p.append(box("SideSaddle", (0.006, 0.1, 0.05), (-0.026, 0.08, 0.008), c["poly"]))
    for k in range(4):
        p.append(cyl("Shell", 0.0095, 0.05, (-0.034, 0.045 + k * 0.024, 0.012), c["shell"], axis="Z", verts=10))
        p.append(cyl("ShellBase", 0.0098, 0.012, (-0.034, 0.045 + k * 0.024, -0.016), c["brass"], axis="Z", verts=10))
    p.append(cyl("Safety", 0.005, 0.05, (0, 0.11, -0.02), c["steel"], axis="X", verts=8))
    p.append(cyl("SlingStud", 0.005, 0.01, (0, 0.5, -0.11), c["steel"], axis="Z", verts=8))
    return finish(p, "Shotgun", -0.68, 0.036)


# ------------------------------------------------------------------ marksman rifle
def build_sniper():
    reset_scene()
    c = palette()
    p = []
    p.append(prof("Receiver", [(-0.14, -0.025), (0.17, -0.025), (0.17, 0.045), (-0.14, 0.045)], 0.042, c["blued"]))
    p.append(box("Bolt", (0.04, 0.012, 0.012), (0.035, 0.1, 0.03), c["steel"]))
    p.append(prof("Handguard", [(-0.14, -0.025), (-0.42, -0.012), (-0.42, 0.055), (-0.14, 0.06)], 0.048, c["wood2"]))
    for i in range(4):
        p.append(box("Vent", (0.05, 0.03, 0.008), (0, -0.2 - i * 0.05, 0.02), c["blued"]))
    p.append(tube("Barrel", 0.008, -0.14, -0.86, 0.02, c["blued"]))
    p.append(tube("FlashHider", 0.011, -0.86, -0.91, 0.02, c["blued"], verts=8))
    p.append(prof("Magazine", [(-0.07, -0.025), (-0.005, -0.025), (-0.01, -0.1), (-0.075, -0.1)], 0.03, c["blued"]))
    p.append(prof("Grip", [(0.07, -0.025), (0.11, -0.025), (0.15, -0.13), (0.11, -0.14), (0.08, -0.055)], 0.034, c["wood2"]))
    trigger_guard(p, 0.01, 0.07, -0.025, 0.04, c["blued"])
    # skeleton stock (wood) with cheek rest
    p.append(prof("StockTop", [(0.17, 0.045), (0.58, 0.035), (0.58, 0.0), (0.2, 0.005)], 0.04, c["wood2"]))
    p.append(prof("StockBottom", [(0.2, -0.03), (0.58, -0.08), (0.58, -0.13), (0.52, -0.13), (0.2, -0.06)], 0.04, c["wood2"]))
    p.append(prof("StockBack", [(0.53, 0.035), (0.58, 0.035), (0.58, -0.13), (0.53, -0.13)], 0.04, c["wood2"]))
    p.append(prof("CheekRest", [(0.3, 0.035), (0.46, 0.035), (0.46, 0.06), (0.32, 0.058)], 0.036, c["rubber"]))
    p.append(prof("ButtPlate", [(0.58, 0.035), (0.595, 0.035), (0.595, -0.13), (0.58, -0.13)], 0.042, c["rubber"]))
    # scope on a side mount
    p.append(prof("ScopeMount", [(-0.06, 0.045), (0.06, 0.045), (0.05, 0.09), (-0.05, 0.09)], 0.022, c["blued"]))
    p.append(tube("ScopeTube", 0.016, -0.12, 0.12, 0.11, c["blued"], verts=16))
    p.append(tube("ObjectiveBell", 0.025, -0.13, -0.2, 0.11, c["blued"], verts=16))
    p.append(tube("ObjectiveLens", 0.022, -0.2, -0.203, 0.11, c["glass"], verts=16))
    p.append(tube("Eyepiece", 0.021, 0.12, 0.18, 0.11, c["blued"], verts=16))
    p.append(cyl("TurretTop", 0.012, 0.025, (0, -0.02, 0.135), c["blued"], axis="Z", verts=10))
    p.append(cyl("TurretSide", 0.012, 0.025, (0.026, -0.02, 0.11), c["blued"], axis="X", verts=10))
    # bolt knob, scope rings, lens caps, folded bipod, sling studs, fluted barrel
    p.append(cyl("BoltKnob", 0.009, 0.012, (0.058, 0.1, 0.03), c["steel"], axis="X", verts=12))
    for y in (-0.06, 0.06):
        p.append(tube("ScopeRing", 0.019, y - 0.008, y + 0.008, 0.11, c["blued"], verts=16))
    p.append(tube("FrontCap", 0.026, -0.203, -0.212, 0.11, c["rubber"], verts=16))
    p.append(tube("RearCap", 0.022, 0.18, 0.19, 0.11, c["rubber"], verts=16))
    for s_ in (-1, 1):
        p.append(tube("BipodLeg", 0.004, -0.4, -0.22, -0.02, c["blued"], verts=8, x=s_ * 0.012))
    p.append(box("BipodMount", (0.04, 0.03, 0.014), (0, -0.4, -0.014), c["blued"]))
    for y in (-0.36, 0.5):
        p.append(cyl("SlingStud", 0.005, 0.01, (0, y, -0.03 if y < 0 else -0.13), c["steel"], axis="Z", verts=8))
    for k in range(6):
        ang = k * math.pi / 3
        p.append(box("Flute", (0.0025, 0.3, 0.0025), (math.cos(ang) * 0.0085, -0.6, 0.02 + math.sin(ang) * 0.0085), c["steel"]))
    return finish(p, "Sniper", -0.91, 0.02)


# ------------------------------------------------------------------ suppressed pistol
def build_pistol():
    reset_scene()
    c = palette()
    p = []
    p.append(prof("Slide", [(-0.1, 0.0), (0.085, 0.0), (0.09, 0.03), (-0.095, 0.034)], 0.028, c["blued"]))
    for i in range(6):
        p.append(box("Serration", (0.03, 0.003, 0.024), (0, 0.055 + i * 0.006, 0.018), c["poly"]))
    p.append(box("EjectPort", (0.002, 0.03, 0.012), (0.014, -0.01, 0.022), c["steel"]))
    p.append(prof("Frame", [(-0.09, 0.0), (0.07, 0.0), (0.075, -0.022), (-0.03, -0.022), (-0.09, -0.012)], 0.026, c["poly"]))
    p.append(prof("Grip", [(0.025, -0.02), (0.08, -0.015), (0.1, -0.12), (0.045, -0.13)], 0.03, c["poly"]))
    trigger_guard(p, -0.03, 0.03, -0.02, 0.03, c["poly"], w=0.02)
    p.append(box("RearSight", (0.02, 0.008, 0.008), (0, 0.075, 0.038), c["blued"]))
    p.append(box("FrontSight", (0.004, 0.006, 0.008), (0, -0.09, 0.038), c["blued"]))
    p.append(tube("ThreadedBarrel", 0.007, -0.1, -0.115, 0.018, c["steel"]))
    p.append(tube("Suppressor", 0.017, -0.115, -0.29, 0.018, c["poly"], verts=16))
    p.append(tube("SuppressorCap", 0.015, -0.29, -0.297, 0.018, c["blued"], verts=16))
    # magazine base plate, accessory rail, grip stippling, slide cut, take-down lever, suppressor grip rings
    p.append(prof("MagBase", [(0.04, -0.128), (0.1, -0.118), (0.102, -0.132), (0.042, -0.142)], 0.032, c["blued"]))
    for k in range(3):
        p.append(box("RailSlot", (0.022, 0.006, 0.004), (0, -0.05 - k * 0.012, -0.024), c["poly2"]))
    for k in range(5):
        p.append(box("Stipple", (0.0315, 0.012, 0.012), (0, 0.05 + k * 0.006, -0.04 - k * 0.016), c["poly2"]))
    p.append(box("SlideCut", (0.029, 0.04, 0.004), (0, -0.05, 0.034), c["poly"]))
    p.append(box("TakedownLever", (0.003, 0.012, 0.006), (0.0145, -0.04, -0.006), c["steel"]))
    for k in range(4):
        p.append(tube("SuppRing", 0.0175, -0.15 - k * 0.03, -0.153 - k * 0.03, 0.018, c["blued"], verts=16))
    return finish(p, "Pistol", -0.297, 0.018)


# ------------------------------------------------------------------ UI icons
def render_icon(gun, path, sil_path=None, size=(512, 200)):
    """Side view of the gun on a transparent background: a lit EEVEE render (bag / details screen), plus a flat white
    silhouette of the same frame (the loadout bar on the HUD)."""
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items.keys() else "BLENDER_EEVEE"
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Punchy" if "AgX - Punchy" in [i.identifier for i in scene.view_settings.bl_rna.properties["look"].enum_items] else "None"
    world = scene.world or bpy.data.worlds.new("IconWorld")
    scene.world = world
    world.use_nodes = True
    bgn = world.node_tree.nodes.get("Background")
    if bgn:
        bgn.inputs[0].default_value = (0.16, 0.17, 0.19, 1)   # soft grey surroundings for the metal to reflect
        bgn.inputs[1].default_value = 1.0
    lights = []
    for name, loc, rot, energy, sz in (("Key", (-1.2, 0.4, 0.9), (math.radians(50), 0, math.radians(-110)), 22, 0.8),
                                       ("Rim", (0.8, -0.6, 0.6), (math.radians(60), 0, math.radians(60)), 18, 0.6),
                                       ("Fill", (-1.0, -0.8, -0.2), (math.radians(100), 0, math.radians(-60)), 5, 1.2)):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy
        ld.size = sz
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = rot
        scene.collection.objects.link(lo)
        lights.append(lo)
    cam = bpy.data.objects.new("IconCam", bpy.data.cameras.new("IconCam"))
    scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    # look from -X (left side) so the barrel points to the right of the picture
    xs = [v[0] for v in gun.bound_box]; ys = [v[1] for v in gun.bound_box]; zs = [v[2] for v in gun.bound_box]
    cy, cz = (min(ys) + max(ys)) / 2, (min(zs) + max(zs)) / 2
    length, height = max(ys) - min(ys), max(zs) - min(zs)
    cam.location = (-2.0, cy, cz)
    cam.rotation_euler = (math.radians(90), 0, math.radians(-90))
    cam.data.ortho_scale = max(length * 1.08, height * 1.08 * size[0] / size[1])
    scene.camera = cam
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    if sil_path:
        img = bpy.data.images.load(path)
        px = list(img.pixels)
        for i in range(0, len(px), 4):
            px[i] = px[i + 1] = px[i + 2] = 1.0
        img.pixels = px
        img.filepath_raw = sil_path
        img.file_format = "PNG"
        img.save()
        bpy.data.images.remove(img)
    bpy.data.objects.remove(cam)
    for lo in lights:
        bpy.data.objects.remove(lo)


if __name__ == "__main__":
    for builder, wid in ((build_pistol, "wpn_pistol_sd"), (build_smg, "wpn_smg"), (build_shotgun, "wpn_shotgun"),
                         (build_rifle, "wpn_rifle"), (build_carbine, "wpn_carbine"), (build_sniper, "wpn_sniper")):
        gun = builder()
        if ICONS:
            os.makedirs(ICONS, exist_ok=True)
            render_icon(gun, os.path.join(ICONS, f"Weapon_{wid}.png"), os.path.join(ICONS, f"WeaponSil_{wid}.png"))
