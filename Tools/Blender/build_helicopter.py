"""
Veilstrike - extraction helicopter (original design, no real-world markings).

    blender -b --factory-startup --python build_helicopter.py -- <output_root> [preview_png]

Exports <output_root>/Vehicles/Helicopter.fbx with child objects:
    MainRotor   (origin at the hub, spins about the helicopter's up axis)
    TailRotor   (origin at the hub, spins about the helicopter's side axis)
    Front       empty in front of the nose (Unity uses it to face the model forward)
    Door        empty at the open cabin door (where the agent boards)
Faces -Y in Blender, skids on z = 0.  ~12.5 m long, 11 m rotor.
"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import box, cone, cyl, empty, export, join, mat, reset_scene, set_origin, beam  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
PREVIEW = argv[1] if len(argv) > 1 else None

reset_scene()
paint = mat("Heli_Paint", (0.20, 0.23, 0.19), 0.6, 0.2)
paint_dark = mat("Heli_PaintDark", (0.12, 0.13, 0.11), 0.6, 0.2)
glass = mat("Heli_Glass", (0.06, 0.09, 0.11), 0.1, 0.6)
metal = mat("Heli_Metal", (0.25, 0.25, 0.26), 0.4, 0.8)
black = mat("Heli_Black", (0.03, 0.03, 0.03), 0.7)
interior = mat("Heli_Interior", (0.08, 0.08, 0.08), 0.9)
light_red = mat("Heli_LightRed", (1.0, 0.1, 0.05), 0.4, 0.0, 3.0)
light_green = mat("Heli_LightGreen", (0.1, 1.0, 0.2), 0.4, 0.0, 3.0)

body = []
# fuselage: cabin + nose + belly
body.append(box("Cabin", (2.3, 4.2, 2.0), (0, 0.4, 1.75), paint, bevel=0.35))
body.append(box("Nose", (2.0, 1.8, 1.55), (0, -2.4, 1.6), paint, bevel=0.45))
body.append(box("NoseTip", (1.3, 0.8, 0.9), (0, -3.45, 1.45), paint, bevel=0.3))
body.append(box("Belly", (2.0, 5.6, 0.4), (0, -0.4, 0.85), paint_dark, bevel=0.15))
# cockpit glass (wraps the nose)
body.append(box("Windshield", (1.9, 1.3, 0.85), (0, -2.75, 2.05), glass, bevel=0.3))
for sx in (-1, 1):
    body.append(box(f"SideWindow{sx}", (0.05, 1.2, 0.7), (sx * 1.16, -1.55, 2.05), glass))
    body.append(box(f"CabinWindow{sx}", (0.05, 0.9, 0.55), (sx * 1.16, 1.75, 2.1), glass))
# open cabin door on the right side (dark opening) with the slid-back door panel
body.append(box("DoorOpening", (0.06, 1.6, 1.5), (-1.16, 0.25, 1.65), interior))
body.append(box("DoorPanel", (0.08, 1.6, 1.55), (-1.25, 1.75, 1.68), paint, bevel=0.03))
body.append(box("Bench", (1.6, 0.5, 0.15), (0, 1.5, 1.2), interior))
# engine housing + exhausts + rotor mast
body.append(box("Engine", (1.5, 3.2, 0.75), (0, 0.6, 3.05), paint, bevel=0.3))
body.append(box("Intake", (1.1, 0.5, 0.45), (0, -0.95, 3.1), paint_dark, bevel=0.15))
for sx in (-1, 1):
    body.append(cyl(f"Exhaust{sx}", 0.17, 0.6, (sx * 0.55, 2.2, 3.05), black, axis="Y", verts=10))
body.append(cyl("Mast", 0.14, 0.55, (0, 0.1, 3.65), metal, verts=10))
# tail boom, fin, stabilizer
body.append(box("TailBoom", (0.75, 5.6, 0.7), (0, 5.2, 2.35), paint, bevel=0.25))
body.append(box("TailTaper", (0.5, 1.4, 0.5), (0, 8.4, 2.45), paint, bevel=0.15))
body.append(box("Fin", (0.18, 1.2, 1.9), (0, 8.95, 3.15), paint, bevel=0.06, rot=(math.radians(-18), 0, 0)))
body.append(box("Stabilizer", (2.4, 0.6, 0.1), (0, 7.9, 2.4), paint, bevel=0.03))
body.append(cyl("TailHub", 0.12, 0.3, (0.2, 9.15, 3.4), metal, axis="X", verts=8))
# skids
for sx in (-1, 1):
    body.append(cyl(f"Skid{sx}", 0.07, 4.4, (sx * 1.25, -0.2, 0.07), metal, axis="Y", verts=8))
    body.append(cone(f"SkidTip{sx}", 0.07, 0.03, 0.4, (sx * 1.25, -2.55, 0.2), metal, rot=(math.radians(-60), 0, 0), verts=8))
    for y in (-1.4, 1.1):
        body.append(beam(f"Strut{sx}{y}", (sx * 1.25, y, 0.07), (sx * 0.85, y, 0.9), 0.08, metal))
# lights
body.append(box("NavLeft", (0.1, 0.15, 0.1), (1.17, -0.6, 2.75), light_green))   # left = green
body.append(box("NavRight", (0.1, 0.15, 0.1), (-1.17, -0.6, 2.75), light_red))   # right = red
body.append(box("Beacon", (0.15, 0.15, 0.12), (0, 1.9, 3.48), light_red))
heli = join(body, "Helicopter")

# main rotor: hub + 4 blades
rotor = [cyl("Hub", 0.32, 0.22, (0, 0.1, 3.98), metal, verts=12)]
for i in range(4):
    a = math.radians(45 + i * 90)
    cx, cy = math.cos(a) * 2.85, math.sin(a) * 2.85 + 0.1
    rotor.append(box(f"Blade{i}", (5.4, 0.36, 0.05), (cx, cy, 4.02), black, rot=(0, math.radians(3), a)))
main_rotor = join(rotor, "MainRotor")
set_origin(main_rotor, (0, 0.1, 3.98))
main_rotor.parent = heli

tail = [cyl("TailRotorHub", 0.1, 0.2, (0.35, 9.15, 3.4), metal, axis="X", verts=8)]
for i in range(2):
    a = math.radians(i * 90)
    tail.append(box(f"TailBlade{i}", (0.04, 0.2, 1.7), (0.38, 9.15, 3.4), black, rot=(a, 0, 0)))
tail_rotor = join(tail, "TailRotor")
set_origin(tail_rotor, (0.38, 9.15, 3.4))
tail_rotor.parent = heli

empty("Front", (0, -6.0, 1.5), heli)
empty("Door", (-1.9, 0.25, 0.0), heli)

if PREVIEW:
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_shadows = True
    scene.render.resolution_x, scene.render.resolution_y = 1400, 900
    scene.world = bpy.data.worlds.new("w")
    scene.world.color = (0.6, 0.65, 0.68)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = (-13, -12, 7.5)
    cam.rotation_euler = (math.radians(68), 0, math.radians(-47))
    cam.data.lens = 35
    scene.render.filepath = PREVIEW
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)

export(OUT, os.path.join("Vehicles", "Helicopter.fbx"))
tris = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons)
print(f"[Veilstrike] exported Vehicles/Helicopter.fbx ({tris} triangles)")
