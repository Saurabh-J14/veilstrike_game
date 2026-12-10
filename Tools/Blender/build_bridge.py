"""
Veilstrike - Mission 2 "Silent Bridge" models (original designs, no markings).

    blender -b --factory-startup --python build_bridge.py -- <models_root> [preview_png]

Exports <models_root>/Bridge/:
    Bridge          44 m steel truss road bridge (span along Y, deck top at z = 0.35, bottom of deck at 0)
    BridgePier      concrete river pier with cutwaters (top at z = 6)
    PatrolBoat      8 m patrol boat with a console, windshield and twin outboards     (+ "Front" empty)
    Terminal        checkpoint computer console with glowing screens                   (+ "Front" empty)
    CommandPost     open-sided canopy (4 poles, camo roof) to shelter the terminal
    GuardBooth      small concrete checkpoint booth with windows                       (+ "Front" empty)
    JerseyBarrier   3 m concrete road barrier
    Container       6 m shipping container
    Dock            12 m wooden jetty on posts, deck top at z = 2.6                    (runs along Y)
"Front" empties sit in front of the model so Unity can turn it to face a direction.
"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import beam, box, cyl, empty, export, join, mat, origin_to_bottom_center, reset_scene  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
PREVIEW = argv[1] if len(argv) > 1 else None


def palette():
    return dict(
        steel=mat("Bridge_Steel", (0.2, 0.24, 0.22), 0.6, 0.5),
        rust=mat("Rust", (0.32, 0.18, 0.1), 0.85, 0.2),
        concrete=mat("Concrete", (0.52, 0.51, 0.48), 0.9),
        concrete_dark=mat("Concrete_Dark", (0.36, 0.35, 0.33), 0.9),
        asphalt=mat("Asphalt", (0.09, 0.09, 0.09), 0.95),
        paint_white=mat("Road_White", (0.85, 0.85, 0.8), 0.8),
        hull=mat("Boat_Hull", (0.22, 0.25, 0.24), 0.55, 0.2),
        hull_dark=mat("Boat_Dark", (0.08, 0.09, 0.09), 0.6),
        rubber=mat("Rubber", (0.04, 0.04, 0.04), 0.95),
        glass=mat("Glass", (0.08, 0.12, 0.14), 0.05, 0.6),
        metal=mat("Metal", (0.4, 0.4, 0.41), 0.4, 0.8),
        black=mat("Black", (0.03, 0.03, 0.03), 0.7),
        screen=mat("Screen_Glow", (0.15, 0.85, 0.45), 0.3, 0, emit=3.0),
        screen2=mat("Screen_Blue", (0.2, 0.5, 1.0), 0.3, 0, emit=2.5),
        led=mat("Led_Red", (1.0, 0.15, 0.05), 0.3, 0, emit=4.0),
        camo=mat("Camo_Net", (0.26, 0.3, 0.18), 0.95),
        wood=mat("Wood_Planks", (0.36, 0.26, 0.16), 0.9),
        wood_dark=mat("Wood_Wet", (0.2, 0.15, 0.1), 0.9),
        orange=mat("Hazard_Orange", (0.9, 0.4, 0.05), 0.7),
        container=mat("Container_Blue", (0.12, 0.24, 0.36), 0.7, 0.3),
    )


def finish(parts, name, front=None):
    o = join(parts, name)
    origin_to_bottom_center(o)
    if front:
        empty("Front", front, o)
    export(OUT, f"Bridge/{name}.fbx")
    return o


def lofted(name, sections, material):
    """sections: lists of (x, z) points (same count) at given y: [(y, [(x, z), ...]), ...]. Closed hull."""
    verts, rings = [], []
    for y, pts in sections:
        rings.append([len(verts) + i for i in range(len(pts))])
        verts += [(x, y, z) for x, z in pts]
    n = len(sections[0][1])
    faces = [tuple(rings[0][::-1]), tuple(rings[-1])]
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            faces.append((a[i], a[j], b[j], b[i]))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(material)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    o.select_set(False)
    return o


# ------------------------------------------------------------------ bridge
def build_bridge():
    reset_scene()
    c = palette()
    L, W, TOP = 44.0, 8.0, 6.2
    half = L / 2
    p = [box("Deck", (W, L, 0.35), (0, 0, 0.175), c["concrete"]),
         box("Road", (6.0, L, 0.02), (0, 0, 0.36), c["asphalt"])]
    for y in [i * 3.0 - half + 1.5 for i in range(int(L / 3))]:
        p.append(box("CentreLine", (0.12, 1.6, 0.005), (0, y, 0.372), c["paint_white"]))
    for sx in (-1, 1):
        p.append(box(f"EdgeLine{sx}", (0.12, L, 0.005), (sx * 2.85, 0, 0.372), c["paint_white"]))
        p.append(box(f"Walkway{sx}", (0.9, L, 0.18), (sx * 3.45, 0, 0.44), c["concrete_dark"]))
        p.append(box(f"Girder{sx}", (0.35, L, 0.9), (sx * 2.2, 0, -0.45), c["steel"]))
        p.append(box(f"GirderFlange{sx}", (0.8, L, 0.08), (sx * 2.2, 0, -0.9), c["steel"]))
        # truss: bottom chord, top chord, sloped end posts, verticals and diagonals
        x = sx * 4.15
        p.append(box(f"BottomChord{sx}", (0.4, L, 0.45), (x, 0, 0.55), c["steel"]))
        top_half = half - 4.4
        p.append(box(f"TopChord{sx}", (0.42, top_half * 2, 0.45), (x, 0, TOP), c["steel"]))
        for e in (-1, 1):
            p.append(beam(f"EndPost{sx}{e}", (x, e * (half - 0.2), 0.6), (x, e * top_half, TOP), 0.42, c["steel"]))
        n = int(top_half * 2 / 4.4)
        for i in range(n + 1):
            y = -top_half + i * 4.4
            p.append(box(f"Vertical{sx}{i}", (0.3, 0.3, TOP - 0.6), (x, y, (TOP + 0.6) / 2), c["steel"]))
            if i < n:
                a, b = (y, y + 4.4) if i < n / 2 else (y + 4.4, y)
                p.append(beam(f"Diag{sx}{i}", (x, a, TOP - 0.15), (x, b, 0.75), 0.24, c["steel"]))
            # rivet plates at the joints
            p.append(box(f"Gusset{sx}{i}", (0.46, 0.7, 0.7), (x, y, TOP - 0.1), c["rust"]))
            p.append(box(f"GussetB{sx}{i}", (0.46, 0.7, 0.6), (x, y, 0.65), c["rust"]))
        # handrail along the walkway
        p.append(box(f"Rail{sx}", (0.08, L, 0.08), (sx * 3.85, 0, 1.45), c["metal"]))
        p.append(box(f"RailMid{sx}", (0.06, L, 0.06), (sx * 3.85, 0, 1.0), c["metal"]))
        for y in [i * 2.2 - half + 0.3 for i in range(int(L / 2.2) + 1)]:
            p.append(box(f"RailPost{sx}{y:.1f}", (0.07, 0.07, 1.0), (sx * 3.85, y, 1.0), c["metal"]))
    # overhead bracing between the trusses (high enough for trucks)
    top_half = half - 4.4
    n = int(top_half * 2 / 4.4)
    for i in range(n + 1):
        y = -top_half + i * 4.4
        p.append(box(f"CrossBeam{i}", (8.3, 0.3, 0.35), (0, y, TOP), c["steel"]))
        if i < n:
            p.append(beam(f"XBrace{i}a", (-4.0, y, TOP + 0.05), (4.0, y + 4.4, TOP + 0.05), 0.14, c["steel"]))
            p.append(beam(f"XBrace{i}b", (4.0, y, TOP + 0.05), (-4.0, y + 4.4, TOP + 0.05), 0.14, c["steel"]))
    # portal signs at both ends
    for e in (-1, 1):
        p.append(box(f"Portal{e}", (8.3, 0.25, 0.9), (0, e * top_half, TOP - 0.6), c["steel"]))
        p.append(box(f"Sign{e}", (2.2, 0.06, 0.55), (0, e * (top_half + 0.16), TOP - 0.6), c["paint_white"]))
    finish(p, "Bridge")


def build_pier():
    reset_scene()
    c = palette()
    H = 6.0
    p = [box("PierBody", (2.4, 7.0, H), (0, 0, H / 2), c["concrete"]),
         cyl("CutwaterA", 1.2, H, (0, -3.5, H / 2), c["concrete"], verts=16),
         cyl("CutwaterB", 1.2, H, (0, 3.5, H / 2), c["concrete"], verts=16),
         box("Cap", (3.0, 9.0, 0.5), (0, 0, H - 0.25), c["concrete_dark"]),
         box("WaterStain", (2.45, 7.05, 1.6), (0, 0, 2.4), c["concrete_dark"])]
    finish(p, "BridgePier")


# ------------------------------------------------------------------ patrol boat
def build_boat():
    reset_scene()
    c = palette()
    # V hull: keel, chine, gunwale on each side. Bow at -Y.
    def section(y, half_w, keel, gun, deck):
        return (y, [(0, keel), (half_w * 0.75, keel + 0.3), (half_w, gun), (half_w * 0.6, deck),
                    (-half_w * 0.6, deck), (-half_w, gun), (-half_w * 0.75, keel + 0.3)])
    secs = [section(-4.0, 0.15, 0.75, 1.15, 1.18),
            section(-3.4, 0.8, 0.3, 1.15, 1.17),
            section(-2.4, 1.2, 0.08, 1.1, 1.12),
            section(-1.0, 1.35, 0.0, 1.05, 1.08),
            section(3.6, 1.35, 0.0, 1.0, 1.03),
            section(4.0, 1.3, 0.05, 1.0, 1.02)]
    p = [lofted("Hull", secs, c["hull"])]
    p.append(box("BootStripe", (2.75, 7.6, 0.12), (0, 0.3, 0.55), c["hull_dark"]))
    for sx in (-1, 1):   # rubber fenders along the sides
        p.append(cyl(f"Fender{sx}", 0.17, 6.8, (sx * 1.33, 0.3, 1.0), c["rubber"], axis="Y", verts=10))
    p.append(box("DeckFloor", (2.2, 6.6, 0.05), (0, 0.4, 0.95), c["hull_dark"]))
    # centre console with windshield and T-top
    p.append(box("Console", (1.0, 1.0, 1.0), (0, -0.2, 1.5), c["hull"], bevel=0.06))
    p.append(box("Windshield", (1.1, 0.06, 0.5), (0, -0.75, 2.2), c["glass"], rot=(math.radians(-25), 0, 0)))
    p.append(box("Wheel", (0.35, 0.05, 0.35), (0, 0.25, 2.05), c["black"], rot=(math.radians(-60), 0, 0)))
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(cyl(f"TTopPost{sx}{sy}", 0.03, 1.5, (sx * 0.55, -0.2 + sy * 0.6, 2.7), c["metal"], verts=8))
    p.append(box("TTopRoof", (1.5, 1.8, 0.08), (0, -0.2, 3.45), c["hull_dark"]))
    p.append(box("Radar", (0.6, 0.15, 0.08), (0, -0.2, 3.6), c["black"]))
    p.append(box("Seat", (1.0, 0.5, 0.45), (0, 1.0, 1.3), c["black"], bevel=0.05))
    # bow rail and twin outboard engines at the stern
    for sx in (-1, 1):
        p.append(beam(f"BowRail{sx}", (sx * 0.9, -2.0, 1.75), (sx * 0.15, -3.9, 1.75), 0.04, c["metal"]))
        for y in (-3.0, -2.2):
            p.append(cyl(f"BowStanchion{sx}{y}", 0.025, 0.6, (sx * (0.15 + (y + 3.9) * 0.39), y, 1.45), c["metal"], verts=6))
    for sx in (-1, 1):
        p.append(box(f"Outboard{sx}", (0.45, 0.6, 0.85), (sx * 0.55, 4.25, 1.4), c["black"], bevel=0.08))
        p.append(box(f"OutboardLeg{sx}", (0.12, 0.25, 0.9), (sx * 0.55, 4.3, 0.55), c["black"]))
    p.append(box("NavLight", (0.08, 0.08, 0.1), (0, -0.2, 3.7), c["led"]))
    finish(p, "PatrolBoat", front=(0, -6.0, 0.5))


# ------------------------------------------------------------------ terminal + command post
def build_terminal():
    reset_scene()
    c = palette()
    p = [box("Desk", (1.8, 0.8, 0.06), (0, 0, 0.76), c["metal"]),
         box("DeskFront", (1.8, 0.05, 0.6), (0, -0.38, 0.45), c["hull_dark"])]
    for sx in (-1, 1):
        p.append(box(f"DeskLeg{sx}", (0.06, 0.75, 0.73), (sx * 0.86, 0, 0.37), c["metal"]))
    # two monitors on stands, rugged laptop, keyboard, server box with LEDs
    for i, sx in enumerate((-0.42, 0.42)):
        p.append(box(f"MonitorStand{i}", (0.08, 0.08, 0.3), (sx, 0.18, 0.94), c["black"]))
        p.append(box(f"Monitor{i}", (0.62, 0.05, 0.4), (sx, 0.15, 1.27), c["black"], bevel=0.01, rot=(math.radians(-8), 0, 0)))
        p.append(box(f"Screen{i}", (0.56, 0.01, 0.34), (sx, 0.12, 1.27), c["screen"] if i == 0 else c["screen2"],
                     rot=(math.radians(-8), 0, 0)))
    p.append(box("Keyboard", (0.5, 0.18, 0.025), (0, -0.18, 0.8), c["black"]))
    p.append(box("Server", (0.5, 0.6, 0.75), (1.25, 0, 0.375), c["hull_dark"], bevel=0.02))
    for k in range(4):
        p.append(box(f"Led{k}", (0.05, 0.01, 0.03), (1.1 + k * 0.08, -0.305, 0.6), c["led"] if k % 2 else c["screen"]))
    p.append(cyl("Antenna", 0.012, 1.2, (1.4, 0.2, 1.35), c["black"], verts=6))
    p.append(beam("Cable", (0.9, 0.2, 0.78), (1.1, 0.2, 0.5), 0.03, c["black"]))
    finish(p, "Terminal", front=(0, -2.0, 1.0))


def build_command_post():
    reset_scene()
    c = palette()
    W, D, H = 5.0, 4.0, 2.6
    p = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(cyl(f"Pole{sx}{sy}", 0.06, H, (sx * W / 2, sy * D / 2, H / 2), c["metal"], verts=8))
    p.append(box("Roof", (W + 0.6, D + 0.6, 0.06), (0, 0, H + 0.05), c["camo"], rot=(math.radians(4), 0, 0)))
    for sx in (-1, 1):   # sagging net edges
        p.append(box(f"NetFlap{sx}", (0.04, D + 0.4, 0.5), (sx * (W / 2 + 0.3), 0, H - 0.2), c["camo"]))
    p.append(box("NetBack", (W + 0.4, 0.04, 0.7), (0, D / 2 + 0.3, H - 0.3), c["camo"]))
    finish(p, "CommandPost")


def build_booth():
    reset_scene()
    c = palette()
    W, H = 2.4, 2.5
    p = [box("BoothBase", (W, W, 0.9), (0, 0, 0.45), c["concrete"]),
         box("BoothRoof", (W + 0.4, W + 0.4, 0.2), (0, 0, H + 0.1), c["concrete_dark"])]
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(box(f"Corner{sx}{sy}", (0.25, 0.25, H - 0.9), (sx * (W / 2 - 0.125), sy * (W / 2 - 0.125), 0.9 + (H - 0.9) / 2), c["concrete"]))
    for name, size, loc in (("WinF", (W - 0.5, 0.05, H - 1.0), (0, -W / 2 + 0.05, 1.4)),
                            ("WinB", (W - 0.5, 0.05, H - 1.0), (0, W / 2 - 0.05, 1.4)),
                            ("WinL", (0.05, W - 0.5, H - 1.0), (-W / 2 + 0.05, 0, 1.4)),
                            ("WinR", (0.05, W - 0.5, H - 1.0), (W / 2 - 0.05, 0, 1.4))):
        p.append(box(name, size, loc, c["glass"]))
    p.append(box("Stripe", (W + 0.02, W + 0.02, 0.15), (0, 0, 0.75), c["orange"]))
    p.append(box("Light", (0.2, 0.2, 0.15), (0, 0, H + 0.28), c["led"]))
    finish(p, "GuardBooth", front=(0, -3.0, 1.0))


def build_jersey():
    reset_scene()
    c = palette()
    prof = [(-0.3, 0.0), (0.3, 0.0), (0.3, 0.08), (0.12, 0.3), (0.1, 0.82), (-0.1, 0.82), (-0.12, 0.3), (-0.3, 0.08)]
    p = [lofted("Barrier", [(-1.5, prof), (1.5, prof)], c["concrete"])]
    p.append(box("Stripe", (0.22, 3.0, 0.12), (0, 0, 0.62), c["orange"]))
    finish(p, "JerseyBarrier")


def build_container():
    reset_scene()
    c = palette()
    L, W, H = 6.0, 2.45, 2.6
    p = [box("Body", (W, L, H), (0, 0, H / 2), c["container"])]
    for sx in (-1, 1):
        for i in range(14):
            p.append(box(f"Rib{sx}{i}", (0.05, 0.12, H - 0.3), (sx * (W / 2 + 0.02), -L / 2 + 0.4 + i * 0.4, H / 2), c["container"]))
    for e in (-1, 1):
        p.append(box(f"Frame{e}", (W + 0.08, 0.15, H + 0.05), (0, e * (L / 2 - 0.05), H / 2), c["hull_dark"]))
    for sx in (-0.35, 0.35):
        p.append(box(f"DoorBar{sx}", (0.05, 0.05, H - 0.3), (sx, L / 2 + 0.06, H / 2), c["metal"]))
    p.append(box("RustPatch", (W + 0.03, 1.2, 0.6), (0, -1.5, 0.35), c["rust"]))
    finish(p, "Container")


def build_dock():
    reset_scene()
    c = palette()
    L, W, TOP = 12.0, 3.0, 2.6
    p = []
    for i in range(int(L / 0.25)):
        y = -L / 2 + 0.125 + i * 0.25
        p.append(box(f"Plank{i}", (W, 0.22, 0.06), (0, y, TOP - 0.03), c["wood"] if i % 3 else c["wood_dark"]))
    for sx in (-1, 1):
        p.append(box(f"Stringer{sx}", (0.15, L, 0.25), (sx * (W / 2 - 0.2), 0, TOP - 0.2), c["wood_dark"]))
        for k in range(5):
            y = -L / 2 + 0.3 + k * (L - 0.6) / 4
            p.append(cyl(f"Post{sx}{k}", 0.13, TOP + 0.9, (sx * (W / 2 - 0.1), y, (TOP + 0.9) / 2), c["wood_dark"], verts=8))
        p.append(box(f"Bumper{sx}", (0.12, L, 0.3), (sx * (W / 2 + 0.05), 0, TOP - 0.45), c["rubber"]))
    for k, y in enumerate((-4.0, 0.0, 4.0)):
        p.append(cyl(f"Bollard{k}", 0.1, 0.35, (W / 2 - 0.3, y, TOP + 0.17), c["metal"], verts=10))
    finish(p, "Dock")


def preview(path):
    """Contact sheet: re-import every exported model in a row and render it."""
    reset_scene()
    names = ["Bridge", "BridgePier", "PatrolBoat", "Terminal", "CommandPost", "GuardBooth", "JerseyBarrier", "Container", "Dock"]
    x = 0.0
    for n in names:
        bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "Bridge", n + ".fbx"))
        objs = [o for o in bpy.context.selected_objects if o.type == "MESH"]
        if not objs:
            continue
        xs = [ (o.matrix_world @ __import__("mathutils").Vector(v)).x for o in objs for v in o.bound_box]
        w = max(xs) - min(xs)
        for o in bpy.context.selected_objects:
            if o.parent is None:
                o.location.x += x - min(xs)
        x += w + 3
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_shadows = True
    scene.display.shading.show_cavity = True
    scene.render.resolution_x, scene.render.resolution_y = 1800, 700
    scene.world = bpy.data.worlds.new("w")
    scene.world.color = (0.6, 0.65, 0.68)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = x * 0.9
    cam.location = (x / 2 - 3, -60, 30)
    cam.rotation_euler = (math.radians(62), 0, 0)
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    build_bridge()
    build_pier()
    build_boat()
    build_terminal()
    build_command_post()
    build_booth()
    build_jersey()
    build_container()
    build_dock()
    if PREVIEW:
        preview(PREVIEW)
