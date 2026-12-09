"""
Veilstrike - wearable gear and bag items (Blender 4.x). Original geometry generated in code.

    blender -b --factory-startup --python build_gear.py -- <Assets/_Project/Resources/Pickups>

Exports (spawned at runtime, so they live in Resources):
    Helmet_L1..L3    light olive / dark with goggles band / black heavy with visor + rails
    Vest_L1..L3      soft vest / plate carrier with pouches / heavy carrier with collar and side plates
    Backpack_L1..L3  small daypack / medium with side pockets / large rucksack with frame and bedroll
    Medkit, Bandage
"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import box, cyl, export, join, mat, origin_to_bottom_center, reset_scene  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")

SHELL = {1: (0.36, 0.38, 0.24), 2: (0.2, 0.23, 0.15), 3: (0.07, 0.075, 0.08)}
TRIM = {1: (0.25, 0.26, 0.17), 2: (0.12, 0.13, 0.09), 3: (0.2, 0.2, 0.22)}
# small level stripe so the level reads on the ground: grey / blue / purple
STRIPE = {1: (0.75, 0.77, 0.8), 2: (0.2, 0.5, 1.0), 3: (0.62, 0.3, 1.0)}


def finish(parts, name):
    o = join(parts, name)
    origin_to_bottom_center(o)
    export(OUT, name + ".fbx")


def dome(name, r, loc, material, squash=0.8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=10, radius=r, location=loc)
    o = bpy.context.active_object
    o.name = name
    # keep the top half only
    me = o.data
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    for v in [v for v in bm.verts if v.co.z < -0.0001]:
        bm.verts.remove(v)
    for v in bm.verts:
        v.co.z *= squash
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    me.materials.append(material)
    return o


def helmet(level):
    reset_scene()
    shell = mat(f"Helmet_Shell_L{level}", SHELL[level], 0.75 if level < 3 else 0.5)
    trim = mat(f"Helmet_Trim_L{level}", TRIM[level], 0.8)
    stripe = mat(f"Level_L{level}", STRIPE[level], 0.5, emit=0.6)
    p = [dome("Shell", 0.15, (0, 0, 0.02), shell, 0.85),
         cyl("Rim", 0.155, 0.02, (0, 0, 0.02), trim, verts=20)]
    p.append(box("Stripe", (0.03, 0.12, 0.012), (0, 0, 0.15), stripe))
    if level >= 2:   # goggles band and pads
        p.append(cyl("Band", 0.152, 0.035, (0, 0, 0.06), trim, verts=20))
        p.append(box("Goggles", (0.16, 0.05, 0.04), (0, -0.14, 0.07), mat("Goggle_Lens", (0.25, 0.3, 0.32), 0.1, 0.4)))
    if level == 3:   # visor mount, side rails, ear protection
        for s in (-1, 1):
            p.append(box("Rail", (0.015, 0.12, 0.02), (s * 0.135, 0, 0.07), trim))
            p.append(cyl("EarCup", 0.045, 0.035, (s * 0.15, 0.01, 0.0), trim, axis="X", verts=12))
        p.append(box("NVGMount", (0.05, 0.03, 0.05), (0, -0.15, 0.11), trim))
    finish(p, f"Helmet_L{level}")


def vest(level):
    reset_scene()
    shell = mat(f"Vest_L{level}", SHELL[level], 0.85)
    trim = mat(f"Vest_Trim_L{level}", TRIM[level], 0.85)
    stripe = mat(f"Level_L{level}", STRIPE[level], 0.5, emit=0.6)
    # lying flat on the ground (z is up): front panel, two shoulder straps, back panel peeking out
    p = [box("Front", (0.42, 0.5, 0.05 + 0.015 * level), (0, 0, 0.03), shell, bevel=0.02),
         box("Back", (0.4, 0.46, 0.03), (0.02, 0.04, 0.005), trim, bevel=0.01)]
    for s in (-1, 1):
        p.append(box("Strap", (0.07, 0.16, 0.03), (s * 0.13, 0.31, 0.04), trim))
    p.append(box("Stripe", (0.3, 0.025, 0.012), (0, -0.2, 0.06 + 0.015 * level), stripe))
    if level >= 2:   # magazine pouches across the chest
        for i in range(3):
            p.append(box("Pouch", (0.1, 0.12, 0.06), (-0.12 + i * 0.12, -0.06, 0.09), trim, bevel=0.01))
    if level == 3:   # collar, side plates, radio pouch
        p.append(box("Collar", (0.3, 0.06, 0.08), (0, 0.24, 0.08), trim, bevel=0.02))
        for s in (-1, 1):
            p.append(box("SidePlate", (0.06, 0.3, 0.05), (s * 0.24, 0.0, 0.04), shell, bevel=0.01))
        p.append(box("Radio", (0.06, 0.05, 0.12), (0.16, 0.13, 0.11), mat("Radio", (0.05, 0.05, 0.05), 0.6)))
    finish(p, f"Vest_L{level}")


def backpack(level):
    reset_scene()
    shell = mat(f"Pack_L{level}", SHELL[level], 0.9)
    trim = mat(f"Pack_Trim_L{level}", TRIM[level], 0.9)
    stripe = mat(f"Level_L{level}", STRIPE[level], 0.5, emit=0.6)
    w, d, h = (0.32, 0.18, 0.4) if level == 1 else (0.38, 0.22, 0.52) if level == 2 else (0.44, 0.26, 0.66)
    p = [box("Body", (w, d, h), (0, 0, h / 2), shell, bevel=0.04),
         box("Lid", (w * 1.02, d * 1.05, 0.08), (0, 0, h - 0.02), trim, bevel=0.03),
         box("FrontPocket", (w * 0.7, 0.06, h * 0.4), (0, -d / 2 - 0.02, h * 0.3), trim, bevel=0.02),
         box("Stripe", (w * 0.5, 0.012, 0.03), (0, -d / 2 - 0.055, h * 0.42), stripe)]
    for s in (-1, 1):
        p.append(box("Strap", (0.05, 0.03, h * 0.8), (s * w * 0.28, d / 2 + 0.015, h * 0.5), trim))
    if level >= 2:   # side pockets
        for s in (-1, 1):
            p.append(box("SidePocket", (0.05, d * 0.7, h * 0.35), (s * (w / 2 + 0.02), 0, h * 0.25), trim, bevel=0.015))
    if level == 3:   # frame + bedroll on top
        p.append(cyl("Bedroll", 0.07, w * 1.1, (0, 0, h + 0.08), mat("Bedroll", (0.3, 0.27, 0.2), 0.95), axis="X", verts=12))
        for s in (-1, 1):
            p.append(box("Frame", (0.02, 0.02, h * 1.05), (s * w * 0.45, d / 2 + 0.03, h * 0.52), mat("Frame", (0.1, 0.1, 0.1), 0.4, 0.8)))
    finish(p, f"Backpack_L{level}")


def medkit():
    reset_scene()
    white = mat("Medkit_White", (0.88, 0.88, 0.85), 0.6)
    red = mat("Medkit_Red", (0.75, 0.08, 0.06), 0.6)
    dark = mat("Medkit_Dark", (0.12, 0.12, 0.12), 0.6)
    finish([box("Case", (0.32, 0.12, 0.24), (0, 0, 0.12), white, bevel=0.02),
            box("CrossV", (0.055, 0.005, 0.16), (0, -0.062, 0.12), red),
            box("CrossH", (0.16, 0.005, 0.055), (0, -0.062, 0.12), red),
            box("Handle", (0.12, 0.035, 0.035), (0, 0, 0.255), dark)], "Medkit")


def bandage():
    reset_scene()
    cloth = mat("Bandage_Cloth", (0.86, 0.84, 0.78), 0.95)
    red = mat("Bandage_Red", (0.75, 0.08, 0.06), 0.6)
    finish([cyl("Roll", 0.05, 0.09, (0, 0, 0.05), cloth, axis="X", verts=14),
            box("Tail", (0.08, 0.12, 0.004), (0, -0.08, 0.002), cloth),
            box("Cross", (0.02, 0.004, 0.05), (0.046, 0, 0.05), red, rot=(0, 0, math.radians(90)))], "Bandage")


if __name__ == "__main__":
    for lv in (1, 2, 3):
        helmet(lv)
        vest(lv)
        backpack(lv)
    medkit()
    bandage()
