"""
Veilstrike - procedural outpost buildings for Mission 1 (Blender 4.x).

    blender -b --factory-startup --python build_buildings.py -- <output_root>

Exports into <output_root>/Buildings/:
    WallSegment.fbx   4 m concrete wall module with barbed wire (tiled along each wall)
    Barracks.fbx      8 x 10 x 3 m prefab barracks
    RadarBuilding.fbx 8 x 6 x 4 m concrete control building
    RadarDish.fbx     pedestal + "Dish" child that rotates in game
    Watchtower.fbx    3 x 3 x 6 m steel watchtower
    IntelTable.fbx    field desk with laptop and papers
    Helipad.fbx       6 m landing pad
All geometry is original and generated here - owned by the studio, no licences.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import (beam, box, cone, cyl, empty, export, join, mat,  # noqa: E402
                       origin_to_bottom_center, reset_scene, set_origin)

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")


def palette():
    return dict(
        concrete=mat("Concrete", (0.52, 0.51, 0.48), 0.95),
        concrete_d=mat("Concrete_Dark", (0.36, 0.35, 0.33), 0.95),
        dirt=mat("Dirt_Stain", (0.30, 0.27, 0.21), 1.0),
        olive=mat("Olive_Paint", (0.24, 0.27, 0.16), 0.8),
        olive_d=mat("Olive_Dark", (0.15, 0.17, 0.10), 0.85),
        roof=mat("Corrugated_Roof", (0.33, 0.34, 0.33), 0.55, 0.7),
        steel=mat("Steel", (0.40, 0.41, 0.42), 0.45, 0.9),
        dark_steel=mat("Dark_Steel", (0.16, 0.16, 0.17), 0.5, 0.9),
        glass=mat("Window_Glass", (0.06, 0.09, 0.11), 0.1, 0.3),
        door=mat("Door_Metal", (0.22, 0.25, 0.22), 0.6, 0.6),
        wood=mat("Wood_Planks", (0.38, 0.28, 0.17), 0.9),
        white=mat("Paint_White", (0.86, 0.86, 0.82), 0.8),
        yellow=mat("Paint_Yellow", (0.85, 0.66, 0.10), 0.7),
        red_light=mat("Light_Red", (0.9, 0.1, 0.05), 0.4, 0, emit=3.0),
        lamp=mat("Light_Warm", (1.0, 0.85, 0.55), 0.4, 0, emit=4.0),
        black=mat("Plastic_Black", (0.04, 0.04, 0.045), 0.6),
        paper=mat("Paper", (0.88, 0.87, 0.82), 0.95),
        screen=mat("Screen_Glow", (0.2, 0.55, 0.65), 0.3, 0, emit=2.0),
    )


# ------------------------------------------------------------------ wall module
def build_wall_segment():
    reset_scene()
    c = palette()
    L, T, H = 4.0, 0.5, 3.0
    p = [
        box("Footing", (L, T + 0.12, 0.25), (0, 0, 0.125), c["dirt"]),
        box("Panel", (L, T - 0.1, 2.6), (0, 0, 0.25 + 1.3), c["concrete"], bevel=0.02),
        box("Cap", (L, T, 0.14), (0, 0, 2.92 - 0.07), c["concrete_d"], bevel=0.02),
        box("Pillar", (0.5, T + 0.12, 2.92), (0, 0, 1.46), c["concrete_d"], bevel=0.03),
    ]
    # panel joints / grooves on both faces
    for z in (1.1, 1.95):
        for s in (-1, 1):
            p.append(box("Groove", (L, 0.02, 0.04), (0, s * (T - 0.1) / 2, z), c["concrete_d"]))
    # barbed wire on top: brackets + three strands (strands span the full 4 m so modules join up)
    for x in (-1.0, 1.0):
        p.append(beam("Bracket", (x, 0, 2.92), (x, -0.12, 3.35), 0.04, c["dark_steel"]))
        p.append(beam("Bracket", (x, 0, 2.92), (x, 0.12, 3.35), 0.04, c["dark_steel"]))
    for y, z in ((-0.12, 3.33), (0.12, 3.33), (0, 3.15)):
        p.append(cyl("Wire", 0.012, L, (0, y, z), c["dark_steel"], axis="X", verts=5))
    w = join(p, "WallSegment")
    origin_to_bottom_center(w)
    export(OUT, "Buildings/WallSegment.fbx")


# ------------------------------------------------------------------ barracks
def build_barracks():
    reset_scene()
    c = palette()
    W, D = 8.0, 10.0               # X width, Y length
    base_h, wall_h, roof_h = 0.3, 2.0, 0.7
    p = [box("Foundation", (W + 0.4, D + 0.4, base_h), (0, 0, base_h / 2), c["concrete_d"], bevel=0.03)]
    z0 = base_h
    p.append(box("Walls", (W, D, wall_h), (0, 0, z0 + wall_h / 2), c["olive"], bevel=0.02))
    # vertical panel ribs along the long sides
    for i in range(11):
        y = -D / 2 + 0.45 + i * (D - 0.9) / 10
        for s in (-1, 1):
            p.append(box("Rib", (0.05, 0.08, wall_h), (s * (W / 2 + 0.02), y, z0 + wall_h / 2), c["olive_d"]))
    # gable roof (two sloped sheets along Y)
    half = W / 2 + 0.35
    slope = math.atan2(roof_h, half)
    sheet = math.hypot(half, roof_h)
    for s in (-1, 1):
        p.append(box("RoofSheet", (sheet, D + 0.6, 0.08), (s * half / 2, 0, z0 + wall_h + roof_h / 2),
                     c["roof"], rot=(0, s * slope, 0)))
    for s in (-1, 1):   # gable end triangles (approximated with a wedge of boxes)
        for k in range(4):
            wdt = W * (1 - (k + 0.5) / 4)
            p.append(box("Gable", (wdt, 0.1, roof_h / 4), (0, s * D / 2, z0 + wall_h + roof_h * (k + 0.5) / 4), c["olive"]))
    p.append(box("Ridge", (0.3, D + 0.6, 0.1), (0, 0, z0 + wall_h + roof_h + 0.02), c["dark_steel"]))
    # doors + steps on both ends, lamp above each door
    for s in (-1, 1):
        y = s * (D / 2 + 0.03)
        p.append(box("DoorFrame", (1.2, 0.08, 2.0), (0, y, z0 + 1.0), c["dark_steel"]))
        p.append(box("Door", (1.0, 0.1, 1.85), (0, y + s * 0.01, z0 + 0.93), c["door"]))
        p.append(box("Handle", (0.12, 0.06, 0.03), (0.35, y + s * 0.07, z0 + 0.95), c["steel"]))
        p.append(box("Step", (1.6, 0.6, 0.15), (0, s * (D / 2 + 0.5), 0.08), c["concrete_d"]))
        p.append(box("Lamp", (0.25, 0.15, 0.12), (0, y + s * 0.1, z0 + 2.25), c["lamp"]))
    # windows along the long sides
    for i in range(4):
        y = -D / 2 + 1.6 + i * 2.25
        for s in (-1, 1):
            x = s * (W / 2 + 0.04)
            p.append(box("WinFrame", (0.08, 1.1, 0.8), (x, y, z0 + 1.35), c["dark_steel"]))
            p.append(box("WinGlass", (0.1, 0.95, 0.65), (x + s * 0.01, y, z0 + 1.35), c["glass"]))
    # AC unit and a few sandbags by the wall
    p.append(box("ACUnit", (0.5, 0.9, 0.6), (W / 2 + 0.3, 0.4, z0 + 0.3), c["steel"], bevel=0.02))
    for i in range(5):
        p.append(box("Sandbag", (0.55, 0.35, 0.22), (-W / 2 - 0.35, -2 + i * 0.5, 0.11 + (i % 2) * 0.0), c["dirt"], bevel=0.06))
    b = join(p, "Barracks")
    origin_to_bottom_center(b)
    export(OUT, "Buildings/Barracks.fbx")


# ------------------------------------------------------------------ radar control building
def build_radar_building():
    reset_scene()
    c = palette()
    W, D, H = 8.0, 6.0, 3.4
    p = [
        box("Plinth", (W + 0.3, D + 0.3, 0.25), (0, 0, 0.125), c["concrete_d"]),
        box("Block", (W, D, H), (0, 0, 0.25 + H / 2), c["concrete"], bevel=0.03),
        box("Parapet", (W + 0.1, D + 0.1, 0.3), (0, 0, 0.25 + H + 0.15), c["concrete_d"], bevel=0.02),
        box("RoofInset", (W - 0.4, D - 0.4, 0.05), (0, 0, 0.25 + H + 0.28), c["roof"]),
    ]
    top = 0.25 + H
    # front: steel door, hazard stripes, sign plate
    y = -D / 2 - 0.03
    p += [
        box("DoorFrame", (1.4, 0.08, 2.2), (-2.2, y, 0.25 + 1.1), c["dark_steel"]),
        box("Door", (1.2, 0.1, 2.05), (-2.2, y - 0.01, 0.25 + 1.03), c["door"]),
        box("Sign", (1.2, 0.04, 0.4), (0.8, y, 2.6), c["yellow"]),
        box("SignText", (0.9, 0.05, 0.1), (0.8, y - 0.01, 2.6), c["black"]),
    ]
    for i in range(5):
        p.append(box("Hazard", (0.12, 0.05, 0.25), (-2.85 + i * 0.32, y - 0.01, 0.4), c["yellow"] if i % 2 == 0 else c["black"]))
    # narrow slit windows
    for x in (1.8, 3.0):
        p.append(box("Slit", (0.9, 0.08, 0.35), (x, y, 2.0), c["glass"]))
    for s in (-1, 1):
        for yy in (-1.5, 0.0, 1.5):
            p.append(box("SideSlit", (0.08, 0.9, 0.35), (s * (W / 2 + 0.03), yy, 2.2), c["glass"]))
    # wall vents, cable tray, roof equipment, antenna masts with warning lights
    p.append(box("Vent", (0.6, 0.1, 0.6), (3.2, D / 2 + 0.04, 1.2), c["dark_steel"]))
    p.append(box("CableTray", (0.2, 0.15, H - 0.6), (W / 2 + 0.1, -2.4, 0.25 + H / 2), c["dark_steel"]))
    p.append(box("Generator", (1.4, 0.9, 0.9), (-2.5, 1.2, top + 0.75), c["olive"], bevel=0.03))
    p.append(box("Exhaust", (0.15, 0.15, 0.6), (-1.95, 1.2, top + 1.4), c["dark_steel"]))
    for x, h in ((3.2, 2.4), (2.4, 1.6)):
        p.append(cyl("Mast", 0.04, h, (x, -2.2, top + 0.3 + h / 2), c["steel"], verts=6))
        p.append(cyl("MastLight", 0.07, 0.1, (x, -2.2, top + 0.3 + h + 0.05), c["red_light"], verts=8))
    b = join(p, "RadarBuilding")
    origin_to_bottom_center(b)
    export(OUT, "Buildings/RadarBuilding.fbx")


# ------------------------------------------------------------------ radar dish (two objects: pedestal + rotating Dish)
def build_radar_dish():
    reset_scene()
    c = palette()
    ped = join([
        box("Base", (1.2, 1.2, 0.3), (0, 0, 0.15), c["dark_steel"], bevel=0.03),
        cyl("Column", 0.28, 1.3, (0, 0, 0.95), c["steel"], verts=12),
        cyl("Bearing", 0.42, 0.25, (0, 0, 1.72), c["dark_steel"], verts=16),
    ], "Pedestal")
    origin_to_bottom_center(ped)
    tilt = math.radians(65)   # dish faces forward and slightly up
    dish_parts = [
        box("Yoke", (0.9, 0.25, 0.5), (0, 0, 2.05), c["dark_steel"]),
        cone("Reflector", 1.5, 0.35, 0.55, (0, -0.25, 2.55), c["white"], rot=(tilt, 0, 0), verts=24),
        cone("ReflectorBack", 0.36, 0.2, 0.25, (0, 0.05, 2.45), c["steel"], rot=(tilt, 0, 0), verts=12),
        beam("FeedArm", (0, -0.5, 2.5), (0, -1.3, 3.0), 0.05, c["dark_steel"]),
        cyl("FeedHorn", 0.1, 0.25, (0, -1.35, 3.05), c["dark_steel"], rot=(tilt, 0, 0), verts=8),
    ]
    dish = join(dish_parts, "Dish")
    set_origin(dish, (0, 0, 1.85))   # spin axis = pedestal centre line
    dish.parent = ped
    export(OUT, "Buildings/RadarDish.fbx")


# ------------------------------------------------------------------ watchtower
def build_watchtower():
    reset_scene()
    c = palette()
    S, plat_z, H = 3.0, 4.0, 6.0
    leg = S / 2 - 0.2
    p = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(beam("Leg", (sx * (leg + 0.15), sy * (leg + 0.15), 0), (sx * leg, sy * leg, plat_z), 0.14, c["dark_steel"]))
            p.append(box("LegFoot", (0.4, 0.4, 0.2), (sx * (leg + 0.15), sy * (leg + 0.15), 0.1), c["concrete_d"]))
    # cross braces on all four sides, two levels
    for z0, z1 in ((0.3, 2.0), (2.0, 3.8)):
        for s in (-1, 1):
            p.append(beam("Brace", (-leg, s * leg, z0), (leg, s * leg, z1), 0.07, c["steel"]))
            p.append(beam("Brace", (leg, s * leg, z0), (-leg, s * leg, z1), 0.07, c["steel"]))
            p.append(beam("Brace", (s * leg, -leg, z0), (s * leg, leg, z1), 0.07, c["steel"]))
            p.append(beam("Brace", (s * leg, leg, z0), (s * leg, -leg, z1), 0.07, c["steel"]))
    # platform, railing walls (wood) with a gap at the ladder
    p.append(box("Platform", (S, S, 0.15), (0, 0, plat_z + 0.075), c["wood"], bevel=0.02))
    rail_h = 1.0
    p.append(box("RailN", (S, 0.08, rail_h), (0, S / 2 - 0.04, plat_z + 0.15 + rail_h / 2), c["wood"]))
    p.append(box("RailE", (0.08, S, rail_h), (S / 2 - 0.04, 0, plat_z + 0.15 + rail_h / 2), c["wood"]))
    p.append(box("RailW", (0.08, S, rail_h), (-S / 2 + 0.04, 0, plat_z + 0.15 + rail_h / 2), c["wood"]))
    p.append(box("RailS_L", (1.0, 0.08, rail_h), (-1.0, -S / 2 + 0.04, plat_z + 0.15 + rail_h / 2), c["wood"]))
    p.append(box("RailS_R", (1.0, 0.08, rail_h), (1.0, -S / 2 + 0.04, plat_z + 0.15 + rail_h / 2), c["wood"]))
    # roof on four corner posts
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(box("RoofPost", (0.1, 0.1, H - plat_z - 0.3), (sx * (S / 2 - 0.1), sy * (S / 2 - 0.1), plat_z + (H - plat_z) / 2), c["dark_steel"]))
    p.append(box("Roof", (S + 0.4, S + 0.4, 0.12), (0, 0, H - 0.1), c["roof"], rot=(math.radians(4), 0, 0)))
    # searchlight
    p.append(cyl("LightBody", 0.18, 0.35, (1.0, -1.0, plat_z + 1.35), c["dark_steel"], axis="Y", verts=10))
    p.append(cyl("LightLens", 0.15, 0.04, (1.0, -1.19, plat_z + 1.35), c["lamp"], axis="Y", verts=10))
    # ladder on the south side
    for x in (-0.25, 0.25):
        p.append(beam("LadderRail", (x, -leg - 0.35, 0), (x, -leg - 0.15, plat_z + 0.15), 0.05, c["steel"]))
    for i in range(12):
        z = 0.3 + i * 0.32
        y = -leg - 0.35 + 0.2 * (z / plat_z)
        p.append(box("Rung", (0.5, 0.04, 0.04), (0, y, z), c["steel"]))
    t = join(p, "Watchtower")
    origin_to_bottom_center(t)
    # markers the game uses to make the tower climbable (Unity builds colliders and the ladder from these)
    empty("PlatformTop", (0, 0, plat_z + 0.15), t)
    empty("LadderBottom", (0, -leg - 0.55, 0.0), t)
    empty("LadderTop", (0, -leg - 0.3, plat_z + 0.15), t)
    export(OUT, "Buildings/Watchtower.fbx")


# ------------------------------------------------------------------ intel table
def build_intel_table():
    reset_scene()
    c = palette()
    W, D, H = 1.6, 0.8, 0.78
    p = [box("Top", (W, D, 0.05), (0, 0, H - 0.025), c["olive"], bevel=0.01)]
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(box("Leg", (0.05, 0.05, H - 0.05), (sx * (W / 2 - 0.06), sy * (D / 2 - 0.06), (H - 0.05) / 2), c["dark_steel"]))
    p.append(box("Stretcher", (W - 0.12, 0.03, 0.03), (0, 0, 0.2), c["dark_steel"]))
    # rugged laptop
    p.append(box("LaptopBase", (0.36, 0.26, 0.03), (-0.45, 0.05, H + 0.015), c["black"]))
    p.append(box("LaptopLid", (0.36, 0.02, 0.24), (-0.45, 0.19, H + 0.13), c["black"], rot=(math.radians(-15), 0, 0)))
    p.append(box("LaptopScreen", (0.31, 0.005, 0.19), (-0.45, 0.177, H + 0.13), c["screen"], rot=(math.radians(-15), 0, 0)))
    # papers, map, radio, mug
    p.append(box("Map", (0.6, 0.45, 0.004), (0.35, -0.05, H + 0.002), c["paper"], rot=(0, 0, math.radians(8))))
    p.append(box("Papers", (0.22, 0.3, 0.02), (0.05, 0.2, H + 0.01), c["paper"], rot=(0, 0, math.radians(-10))))
    p.append(box("Radio", (0.12, 0.08, 0.2), (0.65, 0.25, H + 0.1), c["olive_d"], bevel=0.01))
    p.append(cyl("RadioAntenna", 0.006, 0.3, (0.68, 0.27, H + 0.35), c["black"], verts=4))
    p.append(cyl("Mug", 0.045, 0.1, (-0.1, -0.25, H + 0.05), c["white"], verts=10))
    t = join(p, "IntelTable")
    origin_to_bottom_center(t)
    export(OUT, "Buildings/IntelTable.fbx")


# ------------------------------------------------------------------ helipad
def build_helipad():
    reset_scene()
    c = palette()
    R = 3.0
    p = [cyl("Pad", R, 0.12, (0, 0, 0.06), c["concrete_d"], verts=32)]
    # painted ring (8 segments) and the H
    for i in range(16):
        a = i * math.tau / 16
        p.append(box("Ring", (1.05, 0.18, 0.01), (math.cos(a) * (R - 0.45), math.sin(a) * (R - 0.45), 0.125),
                     c["white"], rot=(0, 0, a + math.pi / 2)))
    p.append(box("H_L", (0.3, 1.8, 0.01), (-0.55, 0, 0.125), c["white"]))
    p.append(box("H_R", (0.3, 1.8, 0.01), (0.55, 0, 0.125), c["white"]))
    p.append(box("H_M", (0.8, 0.3, 0.01), (0, 0, 0.125), c["white"]))
    # edge lights
    for i in range(8):
        a = i * math.tau / 8 + math.pi / 8
        p.append(cyl("EdgeLight", 0.08, 0.12, (math.cos(a) * (R - 0.1), math.sin(a) * (R - 0.1), 0.18), c["lamp"], verts=8))
    h = join(p, "Helipad")
    origin_to_bottom_center(h)
    export(OUT, "Buildings/Helipad.fbx")


if __name__ == "__main__":
    build_wall_segment()
    build_barracks()
    build_radar_building()
    build_radar_dish()
    build_watchtower()
    build_intel_table()
    build_helipad()
    print("[Veilstrike] all buildings built ->", OUT)
