"""
Veilstrike - hydro dam props for Mission 7 "Cold Storage" (original designs).

    blender -b --factory-startup --python build_dam.py -- <models_root> [preview_dir]

Exports <models_root>/Dam/:
    Transformer   power transformer: tank, radiator fins, three bushings, conservator tank, on a plinth
    SwitchGantry  switchyard gantry: two lattice towers, cross beam, hanging insulator strings (12 m wide, 10 m tall)
    GateHoist     spillway gate hoist house on steel legs (sits on the dam's upstream edge)
    Penstock      26 m steel pipe with flanges and anchor saddles, built upright (origin at the bottom end)
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import beam, box, cyl, export, join, mat, origin_to_bottom_center, reset_scene, set_origin  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
PREVIEW = argv[1] if len(argv) > 1 and not argv[1].startswith("--") else None


def palette():
    return dict(
        tank=mat("Transformer_Grey", (0.36, 0.4, 0.38), 0.6, 0.6),
        steel=mat("Galvanised_Steel", (0.52, 0.54, 0.55), 0.45, 0.85),
        dark=mat("Worn_Steel_Dark", (0.18, 0.19, 0.2), 0.55, 0.8),
        porcelain=mat("Insulator_Brown", (0.36, 0.2, 0.12), 0.25, 0.0),
        concrete=mat("Concrete", (0.52, 0.52, 0.5), 0.9),
        house=mat("Hoist_Cream", (0.72, 0.68, 0.58), 0.7, 0.1),
        roof=mat("Roof_Dark", (0.22, 0.24, 0.25), 0.7, 0.4),
        glass=mat("Glass_Dark", (0.08, 0.12, 0.14), 0.1, 0.4),
        yellow=mat("Hazard_Yellow", (0.85, 0.62, 0.05), 0.6),
        red=mat("Led_Red", (1.0, 0.1, 0.05), 0.3, 0, emit=5.0),
        pipe=mat("Penstock_Green", (0.2, 0.28, 0.24), 0.6, 0.6),
    )


def finish(parts, name):
    o = join(parts, name)
    origin_to_bottom_center(o)
    export(OUT, f"Dam/{name}.fbx")
    return o


def bushing(p, c, x, y, z, h=1.2):
    for k in range(int(h / 0.15)):
        p.append(cyl("Shed", 0.16, 0.06, (x, y, z + k * 0.15), c["porcelain"], verts=10))
    p.append(cyl("Core", 0.08, h, (x, y, z + h / 2), c["porcelain"], verts=8))
    p.append(cyl("Terminal", 0.06, 0.2, (x, y, z + h + 0.1), c["steel"], verts=8))


def build_transformer():
    reset_scene()
    c = palette()
    p = [box("Plinth", (4.2, 3.2, 0.3), (0, 0, 0.15), c["concrete"]),
         box("Tank", (2.8, 1.8, 2.4), (0, 0, 1.5), c["tank"]),
         box("Lid", (3.0, 2.0, 0.12), (0, 0, 2.76), c["tank"])]
    for s in (-1, 1):
        for i in range(9):
            p.append(box("Fin", (0.06, 0.5, 1.9), (-1.2 + i * 0.3, s * 1.15, 1.45), c["tank"]))
    for x in (-0.8, 0, 0.8):
        bushing(p, c, x, 0.3, 2.82)
    for x in (-0.6, 0.6):
        bushing(p, c, x, -0.5, 2.82, h=0.6)
    p.append(cyl("Conservator", 0.35, 2.2, (0, -0.6, 3.75), c["tank"], axis="X", verts=16))
    for x in (-0.8, 0.8):
        p.append(box("Strut", (0.1, 0.1, 0.9), (x, -0.6, 3.25), c["tank"]))
    p.append(box("ControlBox", (0.6, 0.3, 0.8), (1.0, -1.05, 1.1), c["dark"]))
    p.append(box("Warning", (0.5, 0.02, 0.35), (-0.6, -0.91, 1.8), c["yellow"]))
    finish(p, "Transformer")


def lattice_tower(p, c, x, H):
    for sx in (-0.6, 0.6):
        for sy in (-0.6, 0.6):
            p.append(box("TowerLeg", (0.12, 0.12, H), (x + sx, sy, H / 2), c["steel"]))
    for z0 in range(0, int(H) - 1, 2):
        for sy in (-0.6, 0.6):
            p.append(beam("XBrace", (x - 0.6, sy, z0), (x + 0.6, sy, z0 + 2), 0.06, c["steel"]))
        for sx in (-0.6, 0.6):
            p.append(beam("YBrace", (x + sx, -0.6, z0 + 2), (x + sx, 0.6, z0), 0.06, c["steel"]))
    p.append(box("Footing", (1.8, 1.8, 0.3), (x, 0, 0.15), c["concrete"]))


def build_gantry():
    reset_scene()
    c = palette()
    H, W = 10.0, 12.0
    p = []
    for x in (-W / 2, W / 2):
        lattice_tower(p, c, x, H)
    for sy in (-0.5, 0.5):
        p.append(box("Girder", (W + 1.4, 0.12, 0.6), (0, sy, H - 0.3), c["steel"]))
    for x in range(-5, 6, 2):
        p.append(beam("GirderBrace", (x, -0.5, H - 0.6), (x + 1, 0.5, H), 0.05, c["steel"]))
    for x in (-3.0, 0.0, 3.0):
        for k in range(8):
            p.append(cyl("Disc", 0.14, 0.05, (x, 0, H - 0.8 - k * 0.16), c["porcelain"], verts=10))
        p.append(beam("Conductor", (x, 0, H - 2.2), (x, -6, H - 3.2), 0.05, c["dark"]))
        p.append(beam("Conductor", (x, 0, H - 2.2), (x, 6, H - 3.2), 0.05, c["dark"]))
    finish(p, "SwitchGantry")


def build_hoist():
    reset_scene()
    c = palette()
    p = []
    for x in (-2.2, 2.2):
        for y in (-1.6, 1.6):
            p.append(box("Leg", (0.35, 0.35, 2.4), (x, y, 1.2), c["dark"]))
    p.append(box("Deck", (5.2, 3.8, 0.25), (0, 0, 2.5), c["dark"]))
    p.append(box("House", (4.6, 3.2, 2.8), (0, 0, 4.0), c["house"]))
    p.append(box("Roof", (5.0, 3.6, 0.2), (0, 0, 5.5), c["roof"]))
    for y in (-1.61, 1.61):
        p.append(box("Window", (2.4, 0.04, 0.8), (0, y, 4.4), c["glass"]))
    p.append(box("Door", (0.04, 1.0, 2.0), (2.31, 0, 3.6), c["dark"]))
    p.append(box("HoistBeam", (0.3, 5.6, 0.4), (0, 0, 5.85), c["yellow"]))
    p.append(box("Drum", (1.4, 0.8, 0.8), (-1.0, 0, 6.3), c["dark"]))
    for y in (-2.6, 2.6):
        p.append(beam("Chain", (0, y, 5.6), (0, y, 0.0), 0.08, c["dark"]))
    p.append(cyl("Beacon", 0.15, 0.25, (1.8, 1.2, 5.75), c["red"], verts=8))
    finish(p, "GateHoist")


def build_penstock():
    reset_scene()
    c = palette()
    L, R = 26.0, 0.9
    p = [cyl("Pipe", R, L, (0, 0, L / 2), c["pipe"], verts=20)]
    for z in range(1, int(L), 3):
        p.append(cyl("Flange", R + 0.1, 0.18, (0, 0, z), c["dark"], verts=20))
    for z in (2.5, 9.5, 16.5, 23.5):
        p.append(box("Saddle", (1.6, 2.2, 0.8), (R + 0.3, 0, z), c["concrete"]))
    o = join(p, "Penstock")
    set_origin(o, (0, 0, 0))
    export(OUT, "Dam/Penstock.fbx")


def preview():
    import bpy
    reset_scene()
    x = 0.0
    for n in ("Transformer", "SwitchGantry", "GateHoist", "Penstock"):
        bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "Dam", n + ".fbx"))
        for o in bpy.context.selected_objects:
            if o.parent is None:
                o.location.x = x
        x += 12
    scene = bpy.context.scene
    bpy.ops.object.light_add(type="SUN", rotation=(0.8, 0.2, 0.6))
    bpy.context.active_object.data.energy = 3
    bpy.ops.object.camera_add(location=(18, -40, 14), rotation=(math.radians(78), 0, math.radians(0)))
    scene.camera = bpy.context.active_object
    scene.camera.data.lens = 26
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.color_type = "MATERIAL"
    scene.render.resolution_x, scene.render.resolution_y = 1400, 700
    scene.render.filepath = os.path.join(PREVIEW, "dam_preview.png")
    bpy.ops.render.render(write_still=True)


build_transformer()
build_gantry()
build_hoist()
build_penstock()
if PREVIEW:
    preview()
