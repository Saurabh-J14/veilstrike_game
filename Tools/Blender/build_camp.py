"""
Veilstrike - base camp props (Blender 4.x). Original geometry generated in code.

    blender -b --factory-startup --python build_camp.py -- <output_root>

Exports into <output_root>/Camp/:
    FenceSegment   4 m chain-link fence module with posts and barbed wire (tiled along fences)
    SandbagWall    3 m sandbag barrier, 1 m high
    Barrel         oil drum            BarrelGroup  four drums on a pallet
    Tent           6 x 4 m military tent
    Truck          canvas-covered army truck
    WaterTower     water tank on steel legs (8 m)
    LampPost       floodlight pole
    GateBarrier    striped boom gate with guard booth
    Generator      diesel generator
    AmmoCrate      long weapons crate      AmmoBox  small ammo can
    Medkit         first-aid case
    PineTree       low-poly pine           Rock     boulder
"""
import math
import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import (beam, box, cone, cyl, export, join, mat,  # noqa: E402
                       origin_to_bottom_center, reset_scene)

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")


def palette():
    return dict(
        steel=mat("Galvanised_Steel", (0.55, 0.57, 0.58), 0.4, 0.9),
        dark=mat("Dark_Steel", (0.16, 0.16, 0.17), 0.5, 0.9),
        wire=mat("Wire", (0.42, 0.43, 0.44), 0.5, 0.9),
        sand=mat("Sandbag", (0.56, 0.49, 0.34), 1.0),
        sand_d=mat("Sandbag_Dark", (0.45, 0.39, 0.26), 1.0),
        olive=mat("Olive_Paint", (0.24, 0.27, 0.16), 0.8),
        olive_d=mat("Olive_Dark", (0.15, 0.17, 0.10), 0.85),
        canvas=mat("Canvas", (0.33, 0.33, 0.22), 1.0),
        rust=mat("Rust", (0.42, 0.20, 0.10), 0.9, 0.3),
        blue=mat("Drum_Blue", (0.10, 0.20, 0.35), 0.6, 0.4),
        red=mat("Paint_Red", (0.70, 0.08, 0.06), 0.6),
        white=mat("Paint_White", (0.88, 0.88, 0.85), 0.7),
        yellow=mat("Paint_Yellow", (0.85, 0.66, 0.10), 0.7),
        black=mat("Rubber_Black", (0.04, 0.04, 0.045), 0.9),
        glass=mat("Glass", (0.08, 0.11, 0.13), 0.1, 0.3),
        lamp=mat("Light_Warm", (1.0, 0.9, 0.7), 0.4, 0, emit=5.0),
        wood=mat("Wood", (0.40, 0.29, 0.17), 0.9),
        bark=mat("Bark", (0.25, 0.17, 0.10), 1.0),
        pine=mat("Pine_Needles", (0.11, 0.22, 0.12), 0.9),
        pine2=mat("Pine_Needles_Light", (0.16, 0.29, 0.15), 0.9),
        rock=mat("Rock", (0.42, 0.41, 0.38), 0.95),
        concrete=mat("Concrete", (0.52, 0.51, 0.48), 0.95),
    )


def prism(name, verts2d, depth, material, y0=0.0):
    """Extrude a 2D outline (x, z points) along Y - tents, truck covers."""
    n = len(verts2d)
    verts = [(x, y0 - depth / 2, z) for x, z in verts2d] + [(x, y0 + depth / 2, z) for x, z in verts2d]
    faces = [tuple(range(n))[::-1], tuple(range(n, 2 * n))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, n + j, n + i))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(material)
    return o


def finish(parts, name, folder="Camp"):
    o = join(parts, name)
    origin_to_bottom_center(o)
    export(OUT, f"{folder}/{name}.fbx")


# ------------------------------------------------------------------ fence
def build_fence():
    reset_scene()
    c = palette()
    L, H = 4.0, 2.4
    p = [cyl("Post", 0.045, H + 0.4, (-L / 2, 0, (H + 0.4) / 2), c["steel"], verts=8),
         cyl("TopRail", 0.025, L, (0, 0, H), c["steel"], axis="X", verts=6),
         cyl("BottomWire", 0.012, L, (0, 0, 0.08), c["wire"], axis="X", verts=4)]
    # chain-link diamonds: two sets of diagonals
    step = 0.32
    k = -H
    while k < L:
        for sgn in (1, -1):
            # segment of the line z = sgn*(x - x0) clipped to the panel
            x0 = -L / 2 + k
            pts = []
            for z in (0.08, H):
                x = x0 + (z if sgn > 0 else H - z)
                pts.append((x, z))
            (xa, za), (xb, zb) = pts
            # clip to [-L/2, L/2]
            def clip(xa, za, xb, zb):
                if xa < -L / 2:
                    za += (zb - za) * (-L / 2 - xa) / (xb - xa); xa = -L / 2
                if xb > L / 2:
                    zb -= (zb - za) * (xb - L / 2) / (xb - xa); xb = L / 2
                return xa, za, xb, zb
            if xa > xb:
                xa, za, xb, zb = xb, zb, xa, za
            if xb <= -L / 2 or xa >= L / 2:
                continue
            xa, za, xb, zb = clip(xa, za, xb, zb)
            if abs(xb - xa) > 0.05:
                p.append(beam("Mesh", (xa, 0, za), (xb, 0, zb), 0.012, c["wire"]))
        k += step
    # barbed wire arm (angled outwards) + 3 strands
    p.append(beam("Arm", (-L / 2, 0, H + 0.38), (-L / 2, -0.35, H + 0.7), 0.035, c["steel"]))
    for i in range(3):
        y, z = -0.1 - i * 0.12, H + 0.45 + i * 0.1
        p.append(cyl("Barb", 0.01, L, (0, y, z), c["wire"], axis="X", verts=4))
        for bx in range(8):
            x = -L / 2 + 0.25 + bx * 0.5
            p.append(beam("Spike", (x - 0.04, y, z - 0.04), (x + 0.04, y, z + 0.04), 0.008, c["wire"]))
    finish(p, "FenceSegment")


# ------------------------------------------------------------------ sandbags
def build_sandbags():
    reset_scene()
    c = palette()
    p = []
    bag_l, bag_w, bag_h = 0.6, 0.38, 0.2
    rows = 5
    random.seed(3)
    for r in range(rows):
        n = 5 if r % 2 == 0 else 4
        off = 0 if r % 2 == 0 else bag_l / 2
        for i in range(n):
            x = -1.5 + bag_l / 2 + off + i * bag_l
            for y in (-bag_w / 2, bag_w / 2) if r < 3 else (0,):
                m = c["sand"] if random.random() > 0.3 else c["sand_d"]
                p.append(box("Bag", (bag_l * 0.97, bag_w * 0.95, bag_h), (x, y, bag_h / 2 + r * bag_h * 0.95), m, bevel=0.06,
                             rot=(0, 0, math.radians(random.uniform(-4, 4)))))
    finish(p, "SandbagWall")


# ------------------------------------------------------------------ barrels
def drum(c, x, y, mtl, tilt=0.0):
    parts = [cyl("Drum", 0.29, 0.88, (x, y, 0.44), mtl, verts=14)]
    for z in (0.02, 0.3, 0.58, 0.86):
        parts.append(cyl("Rim", 0.3, 0.035, (x, y, z), c["dark"], verts=14))
    parts.append(cyl("Cap", 0.04, 0.03, (x + 0.15, y, 0.89), c["dark"], verts=6))
    return parts


def build_barrels():
    reset_scene()
    c = palette()
    finish(drum(c, 0, 0, c["olive"]), "Barrel")
    reset_scene()
    c = palette()
    p = [box("Pallet", (1.3, 1.3, 0.14), (0, 0, 0.07), c["wood"], bevel=0.01)]
    for (x, y), m in zip(((-0.31, -0.31), (0.31, -0.31), (-0.31, 0.31), (0.31, 0.31)), (c["blue"], c["olive"], c["rust"], c["blue"])):
        for part in drum(c, x, y, m):
            part.location.z += 0.14
            p.append(part)
    finish(p, "BarrelGroup")


# ------------------------------------------------------------------ tent
def build_tent():
    reset_scene()
    c = palette()
    W, D, H, wall = 4.0, 6.0, 2.8, 1.3
    outline = [(-W / 2, 0), (W / 2, 0), (W / 2, wall), (0, H), (-W / 2, wall)]
    p = [prism("Tent", outline, D, c["canvas"])]
    # door flap darker + ridge pole + guy ropes stakes
    p.append(box("Door", (1.2, 0.04, 1.9), (0, -D / 2 - 0.02, 0.95), c["olive_d"]))
    p.append(cyl("Ridge", 0.04, D + 0.3, (0, 0, H + 0.02), c["wood"], axis="Y", verts=6))
    for y in (-D / 2 + 0.3, 0, D / 2 - 0.3):
        for s in (-1, 1):
            p.append(beam("Rope", (s * W / 2, y, wall), (s * (W / 2 + 0.9), y, 0.02), 0.015, c["sand_d"]))
            p.append(box("Stake", (0.05, 0.05, 0.25), (s * (W / 2 + 0.9), y, 0.1), c["wood"]))
    finish(p, "Tent")


# ------------------------------------------------------------------ truck
def build_truck():
    reset_scene()
    c = palette()
    p = []
    # chassis along Y (front = -Y, matches our "Front" convention)
    p.append(box("Chassis", (1.8, 6.2, 0.35), (0, 0, 0.75), c["olive_d"]))
    p.append(box("Cab", (2.2, 1.9, 1.5), (0, -2.15, 1.65), c["olive"], bevel=0.06))
    p.append(box("Hood", (2.0, 1.0, 0.8), (0, -3.4, 1.3), c["olive"], bevel=0.05))
    p.append(box("Windshield", (1.9, 0.05, 0.6), (0, -3.11, 2.05), c["glass"]))
    for s in (-1, 1):
        p.append(box("SideWindow", (0.05, 0.9, 0.55), (s * 1.11, -2.2, 2.05), c["glass"]))
        p.append(box("Mirror", (0.08, 0.1, 0.25), (s * 1.25, -3.0, 2.0), c["dark"]))
    p.append(box("Grille", (1.4, 0.06, 0.5), (0, -3.92, 1.25), c["dark"]))
    for s in (-1, 1):
        p.append(cyl("Headlight", 0.12, 0.06, (s * 0.75, -3.93, 1.35), c["lamp"], axis="Y", verts=10))
    p.append(box("Bumper", (2.2, 0.15, 0.25), (0, -3.98, 0.85), c["dark"]))
    # cargo bed + canvas cover
    p.append(box("Bed", (2.3, 4.0, 0.15), (0, 0.9, 1.0), c["olive_d"]))
    for s in (-1, 1):
        p.append(box("BedSide", (0.08, 4.0, 0.6), (s * 1.12, 0.9, 1.35), c["olive"]))
    cover = [(-1.15, 0), (1.15, 0), (1.15, 1.0)] + [(1.15 * math.cos(a), 1.0 + 0.7 * math.sin(a))
                                                    for a in [math.radians(t) for t in range(15, 180, 30)]] + [(-1.15, 1.0)]
    cv = prism("Cover", cover, 4.0, c["canvas"], y0=0)
    cv.location = (0, 0.9, 1.08)
    p.append(cv)
    # wheels (2 front, 4 rear)
    for y in (-3.0, 0.4, 1.7):
        for s in (-1, 1):
            p.append(cyl("Tyre", 0.52, 0.38, (s * 1.0, y, 0.52), c["black"], axis="X", verts=16))
            p.append(cyl("Hub", 0.25, 0.4, (s * 1.0, y, 0.52), c["dark"], axis="X", verts=8))
    p.append(box("FuelTank", (0.5, 0.9, 0.45), (1.0, -1.0, 0.85), c["dark"]))
    finish(p, "Truck")


# ------------------------------------------------------------------ water tower
def build_water_tower():
    reset_scene()
    c = palette()
    leg, h = 1.4, 6.0
    p = []
    corners = [(-leg, -leg), (leg, -leg), (leg, leg), (-leg, leg)]
    for x, y in corners:
        p.append(beam("Leg", (x * 1.15, y * 1.15, 0), (x * 0.85, y * 0.85, h), 0.14, c["rust"]))
    for z0, z1 in ((0.3, 2.9), (2.9, 5.5)):
        for i in range(4):
            (xa, ya), (xb, yb) = corners[i], corners[(i + 1) % 4]
            fa, fb = 1.15 - 0.3 * z0 / h, 1.15 - 0.3 * z1 / h
            p.append(beam("Brace", (xa * fa, ya * fa, z0), (xb * fb, yb * fb, z1), 0.06, c["dark"]))
            p.append(beam("Brace", (xb * fa, yb * fa, z0), (xa * fb, ya * fb, z1), 0.06, c["dark"]))
    p.append(box("Platform", (3.4, 3.4, 0.15), (0, 0, h + 0.07), c["dark"]))
    p.append(cyl("Tank", 1.6, 2.6, (0, 0, h + 1.45), c["steel"], verts=20))
    p.append(cone("Roof", 1.7, 0.2, 0.7, (0, 0, h + 3.1), c["dark"], verts=20))
    for z in (h + 0.5, h + 1.45, h + 2.4):
        p.append(cyl("Band", 1.63, 0.06, (0, 0, z), c["dark"], verts=20))
    p.append(beam("Ladder", (leg * 1.15, -leg * 1.15 - 0.1, 0), (leg * 0.85, -leg * 0.85 - 0.1, h), 0.05, c["dark"]))
    finish(p, "WaterTower")


# ------------------------------------------------------------------ lamp post
def build_lamp():
    reset_scene()
    c = palette()
    p = [box("Base", (0.5, 0.5, 0.3), (0, 0, 0.15), c["concrete"], bevel=0.03),
         cyl("Pole", 0.08, 6.0, (0, 0, 3.0), c["dark"], verts=8),
         beam("Arm", (0, 0, 5.8), (0, -0.9, 6.1), 0.07, c["dark"]),
         box("LampHousing", (0.5, 0.35, 0.18), (0, -1.0, 6.05), c["dark"], bevel=0.02),
         box("LampGlass", (0.42, 0.28, 0.02), (0, -1.0, 5.95), c["lamp"])]
    finish(p, "LampPost")


# ------------------------------------------------------------------ gate barrier + booth
def build_gate():
    reset_scene()
    c = palette()
    p = [box("Post", (0.3, 0.3, 1.1), (-3.0, 0, 0.55), c["concrete"], bevel=0.02),
         box("Rest", (0.25, 0.25, 0.95), (3.0, 0, 0.47), c["concrete"], bevel=0.02),
         box("Counterweight", (0.5, 0.35, 0.35), (-3.45, 0, 1.0), c["dark"])]
    n = 10
    for i in range(n):
        x = -3.0 + (i + 0.5) * 6.0 / n
        p.append(box("Boom", (6.0 / n, 0.12, 0.12), (x, 0, 1.0), c["red"] if i % 2 == 0 else c["white"]))
    # small guard booth next to the post
    bx = -4.6
    p.append(box("Booth", (1.6, 1.6, 2.3), (bx, 0, 1.15), c["olive"], bevel=0.03))
    p.append(box("BoothRoof", (1.9, 1.9, 0.12), (bx, 0, 2.36), c["dark"]))
    for s in (-1, 1):
        p.append(box("BoothWindow", (1.0, 0.04, 0.6), (bx, s * 0.81, 1.6), c["glass"]))
    p.append(box("BoothWindowSide", (0.04, 1.0, 0.6), (bx + 0.81, 0, 1.6), c["glass"]))
    finish(p, "GateBarrier")


# ------------------------------------------------------------------ generator
def build_generator():
    reset_scene()
    c = palette()
    p = [box("Skid", (2.4, 1.1, 0.15), (0, 0, 0.075), c["dark"]),
         box("Body", (2.2, 1.0, 1.2), (0, 0, 0.75), c["olive"], bevel=0.04),
         box("Panel", (0.5, 0.04, 0.4), (0.6, -0.52, 0.9), c["dark"]),
         cyl("Exhaust", 0.06, 0.8, (-0.8, 0.2, 1.7), c["rust"], verts=8),
         box("Vent", (0.8, 0.04, 0.5), (-0.4, -0.52, 0.8), c["dark"])]
    for i in range(5):
        p.append(box("Slat", (0.75, 0.05, 0.03), (-0.4, -0.55, 0.62 + i * 0.09), c["olive_d"]))
    finish(p, "Generator")


# ------------------------------------------------------------------ crates, ammo, medkit
def build_supplies():
    reset_scene()
    c = palette()
    p = [box("Crate", (1.4, 0.6, 0.45), (0, 0, 0.225), c["olive"], bevel=0.02),
         box("Lid", (1.44, 0.64, 0.06), (0, 0, 0.47), c["olive_d"], bevel=0.01),
         box("Stripe", (0.3, 0.62, 0.02), (-0.45, 0, 0.5), c["yellow"]),
         box("Stripe", (0.3, 0.62, 0.02), (0.45, 0, 0.5), c["yellow"])]
    for s in (-1, 1):
        p.append(box("Handle", (0.2, 0.06, 0.05), (s * 0.5, -0.33, 0.3), c["dark"]))
        p.append(box("Latch", (0.08, 0.66, 0.08), (s * 0.62, 0, 0.42), c["dark"]))
    finish(p, "AmmoCrate", "Camp")

    reset_scene()
    c = palette()
    p = [box("Can", (0.32, 0.16, 0.22), (0, 0, 0.11), c["olive"], bevel=0.01),
         box("Lid", (0.33, 0.17, 0.03), (0, 0, 0.235), c["olive_d"]),
         box("Handle", (0.14, 0.03, 0.03), (0, 0, 0.265), c["dark"]),
         box("Label", (0.12, 0.005, 0.06), (0, -0.083, 0.13), c["yellow"])]
    finish(p, "AmmoBox", "Camp")

    reset_scene()
    c = palette()
    p = [box("Case", (0.42, 0.14, 0.3), (0, 0, 0.15), c["white"], bevel=0.02),
         box("CrossV", (0.07, 0.005, 0.2), (0, -0.072, 0.15), c["red"]),
         box("CrossH", (0.2, 0.005, 0.07), (0, -0.072, 0.15), c["red"]),
         box("Handle", (0.16, 0.04, 0.04), (0, 0, 0.32), c["dark"])]
    finish(p, "Medkit", "Camp")


# ------------------------------------------------------------------ nature
def ragged_tier(name, r, h, z, material, seed, verts=16, droop=0.35):
    """One layer of pine branches: a cone whose rim is ragged (branch tips hang down, notches between)
    with a hollow underside, smooth shaded."""
    rnd = random.Random(seed)
    v = [(0.0, 0.0, z + h)]
    for i in range(verts):
        a = 2 * math.pi * i / verts + rnd.uniform(-0.08, 0.08)
        tip = i % 2 == 0
        rr = r * (rnd.uniform(0.92, 1.1) if tip else rnd.uniform(0.62, 0.75))
        zz = z - (droop * r * rnd.uniform(0.25, 0.45) if tip else rnd.uniform(-0.05, 0.1) * r)
        v.append((rr * math.cos(a), rr * math.sin(a), zz))
    v.append((0.0, 0.0, z + h * 0.28))  # underside centre (hollow, like real branches)
    c = len(v) - 1
    faces = [(0, 1 + i, 1 + (i + 1) % verts) for i in range(verts)]
    faces += [(c, 1 + (i + 1) % verts, 1 + i) for i in range(verts)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(v, [], faces)
    me.update()
    for poly in me.polygons:
        poly.use_smooth = True
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(material)
    return o


def blob(name, radius, loc, material, seed, squash=0.8):
    rnd = random.Random(seed)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=radius, location=loc)
    o = bpy.context.active_object
    o.name = name
    for v in o.data.vertices:
        k = rnd.uniform(0.82, 1.12)
        v.co.x *= k; v.co.y *= k * rnd.uniform(0.92, 1.08); v.co.z *= k * squash
    for poly in o.data.polygons:
        poly.use_smooth = True
    o.data.materials.append(material)
    return o


def build_tree():
    # two pine variants (tall / full) - tiers shrink upward, alternating needle shades
    for variant, (tiers, base_r, height, seed) in enumerate(((7, 2.1, 8.5, 11), (6, 2.5, 7.0, 23))):
        reset_scene()
        c = palette()
        p = [cone("Trunk", 0.24, 0.1, height * 0.55, (0, 0, height * 0.275), c["bark"], verts=8)]
        for t in range(tiers):
            k = t / (tiers - 1)
            r = base_r * (1 - k * 0.8)
            z = 1.5 + k * (height - 2.6)
            h = 1.9 - k * 0.6
            p.append(ragged_tier("Tier", r, h, z, c["pine"] if t % 2 == 0 else c["pine2"], seed + t, droop=0.45 - k * 0.2))
        p.append(cone("Top", 0.28, 0.0, 1.0, (0, 0, height - 0.2), c["pine2"], verts=6))
        finish(p, "PineTree" if variant == 0 else "PineTree_B")

    # broadleaf tree: trunk, two branches, clustered leafy blobs
    reset_scene()
    c = palette()
    leaf = mat("Leaves", (0.2, 0.34, 0.13), 0.9)
    leaf2 = mat("Leaves_Light", (0.27, 0.4, 0.15), 0.9)
    p = [cone("Trunk", 0.26, 0.14, 3.6, (0, 0, 1.8), c["bark"], verts=8),
         beam("Branch", (0, 0, 2.6), (0.9, 0.3, 3.7), 0.12, c["bark"]),
         beam("Branch", (0, 0, 2.9), (-0.8, -0.4, 4.0), 0.11, c["bark"])]
    for k, (x, y, z, r) in enumerate(((0, 0, 4.6, 1.7), (1.1, 0.4, 4.1, 1.2), (-1.0, -0.5, 4.3, 1.25),
                                      (0.3, -0.9, 5.2, 1.1), (-0.4, 0.8, 5.4, 1.05), (0.1, 0.1, 6.0, 0.9))):
        p.append(blob("Leaves", r, (x, y, z), leaf if k % 2 == 0 else leaf2, 100 + k))
    finish(p, "BroadleafTree")

    # bush
    reset_scene()
    leaf = mat("Bush", (0.18, 0.3, 0.12), 0.9)
    leaf2 = mat("Bush_Light", (0.24, 0.36, 0.14), 0.9)
    p = [blob("Bush", r, (x, y, r * 0.55), leaf if k % 2 == 0 else leaf2, 200 + k, 0.7)
         for k, (x, y, r) in enumerate(((0, 0, 0.75), (0.6, 0.25, 0.55), (-0.55, -0.2, 0.6), (0.1, -0.5, 0.5)))]
    finish(p, "Bush")


def build_rock():
    reset_scene()
    c = palette()
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=(0, 0, 0.5))
    o = bpy.context.active_object
    random.seed(7)
    for v in o.data.vertices:
        v.co.x *= 1.4 + random.uniform(-0.12, 0.12)
        v.co.y *= 1.0 + random.uniform(-0.12, 0.12)
        v.co.z *= 0.7 + random.uniform(-0.1, 0.1)
    o.name = "Rock"
    o.data.materials.append(c["rock"])
    finish([o], "Rock")


if __name__ == "__main__":
    if "--trees" in sys.argv:       # only rebuild the vegetation
        build_tree()
        sys.exit(0)
    build_fence()
    build_sandbags()
    build_barrels()
    build_tent()
    build_truck()
    build_water_tower()
    build_lamp()
    build_gate()
    build_generator()
    build_supplies()
    build_tree()
    build_rock()
