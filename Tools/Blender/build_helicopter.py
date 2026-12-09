"""
Veilstrike - extraction helicopter: a twin-engine military transport (original design, no real-world markings).

    blender -b --factory-startup --python build_helicopter.py -- <output_root> [preview_png]

Exports <output_root>/Vehicles/Helicopter.fbx with child objects:
    MainRotor   (origin at the hub, spins about the helicopter's up axis) - 5 blades, ~15 m disc
    TailRotor   (origin at the hub, spins about the helicopter's side axis)
    Front       empty in front of the nose (Unity uses it to face the model forward)
    Door        empty at the open sliding cabin door (where the agent boards)
Faces -Y in Blender, wheels on z = 0.  ~18.5 m long.
The fuselage is lofted from rounded cross-sections, so it has a real aircraft shape; cockpit glass,
cabin windows and the door opening are painted onto the hull's faces.
"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import beam, box, cyl, empty, export, join, mat, reset_scene, set_origin  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
PREVIEW = argv[1] if len(argv) > 1 else None

reset_scene()
paint = mat("Heli_Paint", (0.22, 0.25, 0.19), 0.65, 0.15)
paint_dark = mat("Heli_PaintDark", (0.13, 0.14, 0.12), 0.65, 0.15)
glass = mat("Heli_Glass", (0.05, 0.08, 0.1), 0.08, 0.7)
metal = mat("Heli_Metal", (0.28, 0.28, 0.29), 0.4, 0.8)
black = mat("Heli_Black", (0.03, 0.03, 0.03), 0.7)
interior = mat("Heli_Interior", (0.06, 0.06, 0.06), 0.9)
tyre = mat("Heli_Tyre", (0.02, 0.02, 0.02), 0.95)
light_red = mat("Heli_LightRed", (1.0, 0.1, 0.05), 0.4, 0.0, 3.0)
light_green = mat("Heli_LightGreen", (0.1, 1.0, 0.2), 0.4, 0.0, 3.0)

DOOR_Y = (-1.7, 0.6)          # sliding door opening on the -X side
DOOR_Z = (0.95, 2.85)


def loft(name, sections, materials, face_mat, ring=28, power=2.6):
    """sections: (y, width, height, z_centre). Superellipse rings joined into a closed hull."""
    verts, rings = [], []
    for y, w, h, zc in sections:
        r = []
        for i in range(ring):
            t = i / ring * math.tau
            c, s = math.cos(t), math.sin(t)
            x = w / 2 * math.copysign(abs(c) ** (2 / power), c)
            z = zc + h / 2 * math.copysign(abs(s) ** (2 / power), s)
            r.append(len(verts))
            verts.append((x, y, z))
        rings.append(r)
    faces, mats = [], []
    for a, b in zip(rings, rings[1:]):
        for i in range(ring):
            j = (i + 1) % ring
            f = (a[i], a[j], b[j], b[i])
            faces.append(f)
            mats.append(face_mat(*(sum(verts[k][n] for k in f) / 4 for n in range(3))))
    faces.append(tuple(rings[0][::-1])); mats.append(0)
    faces.append(tuple(rings[-1])); mats.append(0)
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    for m in materials:
        me.materials.append(m)
    for p, m in zip(me.polygons, mats):
        p.material_index = m
        p.use_smooth = True
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    try:
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    except Exception:
        pass
    o.select_set(False)
    return o


# ---------------------------------------------------------------- fuselage
FUSELAGE = [
    (-7.45, 0.25, 0.3, 1.55),
    (-7.2, 1.0, 1.0, 1.6),
    (-6.7, 1.75, 1.7, 1.75),
    (-6.0, 2.3, 2.2, 1.9),
    (-5.0, 2.6, 2.5, 2.0),
    (-4.0, 2.75, 2.65, 2.05),
] + [(y, 2.75, 2.65, 2.05) for y in (-3.5, -2.8, -2.3, -1.7, -1.1, -0.5, 0.0, 0.6, 1.0, 1.7)] + [
    (2.2, 2.75, 2.65, 2.05),
    (3.2, 2.4, 2.3, 2.2),
    (4.2, 1.5, 1.5, 2.55),
    (5.0, 0.95, 1.0, 2.8),
    (9.6, 0.6, 0.65, 2.95),
    (10.6, 0.45, 0.5, 3.0),
]
CABIN_WINDOWS = [(-3.5, -2.8), (1.0, 1.7)]   # (y0, y1) each side


def hull_material(x, y, z):
    # 0 paint, 1 glass, 2 interior (open door), 3 dark belly
    if y < -4.7 and z > 1.75:
        return 1                                                    # wrap-around cockpit glass
    if -6.3 < y < -5.2 and abs(x) > 1.0 and 1.2 < z < 1.75:
        return 1                                                    # chin windows by the pilots' feet
    if x < -1.2 and DOOR_Y[0] < y < DOOR_Y[1] and DOOR_Z[0] < z < DOOR_Z[1]:
        return 2
    if abs(x) > 1.2 and 2.25 < z < 2.85 and any(a < y < b for a, b in CABIN_WINDOWS):
        return 1
    if z < 0.95:
        return 3
    return 0


body = [loft("Fuselage", FUSELAGE, [paint, glass, interior, paint_dark], hull_material)]

# window frame posts on the cockpit glass
body.append(box("CenterPost", (0.07, 0.07, 1.2), (0, -6.25, 2.55), paint_dark, rot=(math.radians(-48), 0, 0)))
for sx in (-1, 1):
    body.append(box(f"SidePost{sx}", (0.06, 0.06, 1.1), (sx * 1.12, -5.2, 2.6), paint_dark, rot=(math.radians(-20), 0, 0)))
# open door: interior wall + bench, slid-back door panel and rail
body.append(box("CabinFloor", (2.3, 5.5, 0.08), (0, -0.6, 0.95), interior))
body.append(box("CabinWall", (0.06, 2.3, 1.9), (0.9, -0.55, 1.9), interior))
body.append(box("Bench", (0.5, 2.2, 0.12), (0.6, -0.55, 1.45), black))
body.append(box("DoorPanel", (0.07, 2.25, 1.95), (-1.43, 1.75, 1.9), paint, bevel=0.03))
body.append(box("DoorRail", (0.06, 4.6, 0.06), (-1.42, 0.3, 2.92), metal))
body.append(box("Step", (0.35, 1.6, 0.06), (-1.45, -0.55, 0.75), metal))

# ---------------------------------------------------------------- engines, gearbox, mast
body.append(box("EngineDeck", (1.9, 5.0, 0.35), (0, -0.6, 3.45), paint, bevel=0.15))
for sx in (-1, 1):
    eng = loft(f"Engine{sx}", [(-3.0, 0.3, 0.3, 3.8), (-2.85, 0.75, 0.7, 3.8), (0.5, 0.8, 0.75, 3.8),
                               (1.6, 0.6, 0.55, 3.8), (2.0, 0.45, 0.4, 3.8)],
               [paint], lambda x, y, z: 0, ring=16)
    eng.location.x = sx * 0.62
    body.append(eng)
    body.append(cyl(f"IntakeHole{sx}", 0.27, 0.05, (sx * 0.62, -2.98, 3.8), black, axis="Y", verts=14))
    body.append(beam(f"Exhaust{sx}", (sx * 0.65, 1.9, 3.82), (sx * 1.05, 2.4, 3.95), 0.32, black))
body.append(box("Gearbox", (1.0, 1.6, 0.55), (0, -0.4, 3.95), paint, bevel=0.2))
body.append(cyl("Mast", 0.16, 0.65, (0, -0.4, 4.5), metal, verts=12))

# ---------------------------------------------------------------- tail
body.append(box("Fin", (0.22, 1.6, 2.6), (0, 10.55, 4.1), paint, bevel=0.08, rot=(math.radians(-25), 0, 0)))
body.append(box("FinTop", (0.2, 1.1, 0.3), (0, 11.05, 5.25), paint, bevel=0.06))
body.append(box("Stabilator", (4.2, 0.85, 0.1), (0, 9.7, 3.05), paint, bevel=0.03))
body.append(box("TailGearbox", (0.45, 0.6, 0.45), (-0.2, 11.05, 4.95), paint_dark, bevel=0.1))
body.append(box("TailBumper", (0.12, 0.12, 0.5), (0, 8.8, 2.45), metal))

# ---------------------------------------------------------------- landing gear (wheels) and sponsons
for sx in (-1, 1):
    body.append(box(f"Sponson{sx}", (0.55, 2.6, 0.55), (sx * 1.55, 0.9, 1.05), paint, bevel=0.2))
    body.append(beam(f"MainLeg{sx}", (sx * 1.6, 1.2, 0.4), (sx * 1.55, 1.0, 0.95), 0.14, metal))
    body.append(cyl(f"MainWheel{sx}", 0.4, 0.26, (sx * 1.65, 1.2, 0.4), tyre, axis="X", verts=16))
    body.append(cyl(f"MainHub{sx}", 0.2, 0.28, (sx * 1.65, 1.2, 0.4), metal, axis="X", verts=10))
    body.append(cyl(f"NoseWheel{sx}", 0.32, 0.18, (sx * 0.16, -5.5, 0.32), tyre, axis="X", verts=14))
body.append(beam("NoseLeg", (0, -5.5, 0.32), (0, -5.5, 1.0), 0.12, metal))

# ---------------------------------------------------------------- details
body.append(beam("RefuelProbe", (0.85, -4.5, 1.6), (1.0, -8.3, 1.75), 0.09, metal))
body.append(box("Antenna", (0.05, 0.5, 0.4), (0, 4.5, 3.4), black, rot=(math.radians(-30), 0, 0)))
for sx in (-1, 1):
    body.append(box(f"Mirror{sx}", (0.08, 0.2, 0.15), (sx * 1.3, -6.4, 2.1), black))
body.append(box("NavLeft", (0.1, 0.15, 0.1), (1.42, -3.6, 2.8), light_green))   # left = green
body.append(box("NavRight", (0.1, 0.15, 0.1), (-1.42, -3.6, 2.8), light_red))   # right = red
body.append(box("Beacon", (0.15, 0.15, 0.12), (0, 2.8, 3.35), light_red))
body.append(box("TailLight", (0.12, 0.12, 0.12), (0, 11.4, 5.4), light_red))
heli = join(body, "Helicopter")

# ---------------------------------------------------------------- main rotor: hub + 5 blades
HUB = (0, -0.4, 4.88)
rotor = [cyl("Hub", 0.42, 0.3, HUB, metal, verts=14),
         cyl("HubCap", 0.22, 0.25, (HUB[0], HUB[1], HUB[2] + 0.25), metal, verts=10)]
for i in range(5):
    a = math.radians(i * 72)
    for k, (r0, r1, chord) in enumerate(((0.3, 1.1, 0.24), (1.1, 7.6, 0.55))):
        mid = (r0 + r1) / 2
        cx, cy = HUB[0] + math.cos(a) * mid, HUB[1] + math.sin(a) * mid
        rotor.append(box(f"Blade{i}_{k}", (r1 - r0, chord, 0.06), (cx, cy, HUB[2] - mid * 0.012),
                         metal if k == 0 else black, rot=(0, math.radians(2), a)))
    tx, ty = HUB[0] + math.cos(a) * 7.45, HUB[1] + math.sin(a) * 7.45
    rotor.append(box(f"BladeTip{i}", (0.3, 0.56, 0.065), (tx, ty, HUB[2] - 0.09), paint_dark, rot=(0, 0, a)))
main_rotor = join(rotor, "MainRotor")
set_origin(main_rotor, HUB)
main_rotor.parent = heli

# ---------------------------------------------------------------- tail rotor (left side of the fin)
TR = (-0.42, 11.05, 4.95)
tail = [cyl("TailRotorHub", 0.15, 0.3, TR, metal, axis="X", verts=10)]
for i in range(2):   # two full-length bars = four blades
    tail.append(box(f"TailBlade{i}", (0.05, 0.24, 3.0), (TR[0] - 0.05, TR[1], TR[2]), black, rot=(math.radians(i * 90), 0, 0)))
tail_rotor = join(tail, "TailRotor")
set_origin(tail_rotor, TR)
tail_rotor.parent = heli

empty("Front", (0, -9.0, 1.5), heli)
empty("Door", (-2.3, -0.55, 0.0), heli)

if PREVIEW:
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_shadows = True
    scene.display.shading.show_cavity = True
    scene.render.resolution_x, scene.render.resolution_y = 1400, 900
    scene.world = bpy.data.worlds.new("w")
    scene.world.color = (0.6, 0.65, 0.68)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = (-17, -13, 8)
    cam.rotation_euler = (math.radians(72), 0, math.radians(-52))
    cam.data.lens = 35
    scene.render.filepath = PREVIEW
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)

export(OUT, os.path.join("Vehicles", "Helicopter.fbx"))
tris = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons)
print(f"[Veilstrike] exported Vehicles/Helicopter.fbx ({tris} triangles)")
