"""
Veilstrike - rail yard props for Mission 4 (original designs).

    blender -b --factory-startup --python build_rail.py -- <models_root>

Exports <models_root>/Rail/ (everything long runs along X, symmetric, so yaw 0 = along the track):
    RailTrack     12 m of standard-gauge track: two rails, 20 sleepers, ballast bed
    Locomotive    15 m diesel shunter, cab at one end, hazard-striped buffers
    BoxWagon      12 m covered goods wagon with a sliding door each side
    TankWagon     12 m tank wagon with a walkway and a ladder
    FlatWagon     12 m flat wagon carrying a tarp-covered crate load
    BufferStop    end-of-track buffer with a red lamp
    SignalBox     7 x 5 m signal box shell (door gap in the -Y wall, 1.2 m wide), lever frame and desk inside
    SignalPost    track signal with red/green lamps
    CameraPole    4.6 m pole with a mounting arm (arm tip at local +Y 0.6, height 4.4)
    CameraHead    security camera head (lens faces -Y = "Front"), pivot at its mount
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import beam, box, cyl, empty, export, join, mat, origin_to_bottom_center, reset_scene  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
GAUGE = 1.435


def palette():
    return dict(
        rail=mat("Rail_Steel", (0.34, 0.31, 0.28), 0.45, 0.9),
        sleeper=mat("Sleeper_Wood", (0.2, 0.14, 0.09), 0.95),
        ballast=mat("Ballast", (0.33, 0.31, 0.29), 1.0),
        loco=mat("Loco_Orange", (0.78, 0.33, 0.07), 0.6),
        loco_dark=mat("Loco_Grey", (0.16, 0.17, 0.18), 0.6, 0.3),
        wagon_red=mat("Wagon_Rust", (0.42, 0.16, 0.1), 0.85),
        wagon_blue=mat("Wagon_Blue", (0.14, 0.22, 0.32), 0.75),
        tank=mat("Tank_Black", (0.1, 0.1, 0.11), 0.5, 0.4),
        under=mat("Underframe", (0.07, 0.07, 0.07), 0.8, 0.3),
        wheel=mat("Wheel", (0.18, 0.17, 0.16), 0.5, 0.8),
        tarp=mat("Tarp_Olive", (0.24, 0.28, 0.17), 1.0),
        yellow=mat("Hazard_Yellow", (0.85, 0.62, 0.05), 0.6),
        black=mat("Black", (0.03, 0.03, 0.03), 0.7),
        glass=mat("Cab_Glass", (0.12, 0.16, 0.2), 0.1, 0.2),
        brick=mat("Brick", (0.42, 0.2, 0.14), 0.95),
        wood=mat("Painted_Wood", (0.2, 0.3, 0.22), 0.8),
        roof=mat("Roof_Slate", (0.17, 0.18, 0.2), 0.8),
        lever=mat("Lever_Red", (0.6, 0.06, 0.05), 0.5, 0.4),
        red=mat("Lamp_Red", (1.0, 0.1, 0.05), 0.3, 0, emit=5.0),
        green=mat("Lamp_Green", (0.1, 1.0, 0.3), 0.3, 0, emit=4.0),
        cam=mat("Camera_White", (0.8, 0.8, 0.78), 0.5),
        lens=mat("Lens", (0.02, 0.02, 0.03), 0.1, 0.5),
    )


def finish(parts, name, front=None, extra=None):
    o = join(parts, name)
    origin_to_bottom_center(o)
    if front:
        empty("Front", front, o)
    for n, loc in (extra or {}).items():
        empty(n, loc, o)
    export(OUT, f"Rail/{name}.fbx")


def bogies(c, length, z=0.0):
    """Two bogies (4 wheels each side) and buffers; returns parts. Wagon floor sits at z+1.15."""
    p = []
    for bx in (-length / 2 + 2.2, length / 2 - 2.2):
        p.append(box("BogieFrame", (2.4, GAUGE + 0.3, 0.3), (bx, 0, z + 0.62), c["under"]))
        for wx in (bx - 0.85, bx + 0.85):
            for wy in (-GAUGE / 2, GAUGE / 2):
                p.append(cyl("Wheel", 0.46, 0.12, (wx, wy, z + 0.46), c["wheel"], axis="Y", verts=14))
    for sx in (-1, 1):
        p.append(box("Beam", (0.3, 2.6, 0.3), (sx * (length / 2 - 0.15), 0, z + 1.0), c["under"]))
        for sy in (-0.85, 0.85):
            p.append(cyl("Buffer", 0.2, 0.45, (sx * (length / 2 + 0.2), sy, z + 1.0), c["under"], axis="X", verts=12))
    p.append(box("Underframe", (length, 2.4, 0.25), (0, 0, z + 1.0), c["under"]))
    return p


def build_track():
    reset_scene()
    c = palette()
    L = 12.0
    p = [box("Ballast", (L, 3.6, 0.3), (0, 0, 0.15), c["ballast"], bevel=0.12),
         box("Shoulder", (L, 4.4, 0.12), (0, 0, 0.06), c["ballast"])]
    for i in range(20):
        p.append(box("Sleeper", (0.24, 2.6, 0.16), (-L / 2 + 0.3 + i * 0.6, 0, 0.36), c["sleeper"]))
    for y in (-GAUGE / 2, GAUGE / 2):
        p.append(box("RailFoot", (L, 0.14, 0.03), (0, y, 0.455), c["rail"]))
        p.append(box("RailWeb", (L, 0.03, 0.11), (0, y, 0.52), c["rail"]))
        p.append(box("RailHead", (L, 0.075, 0.045), (0, y, 0.595), c["rail"]))
    finish(p, "RailTrack")


def build_locomotive():
    reset_scene()
    c = palette()
    L = 15.0
    p = bogies(c, L)
    p += [box("Deck", (L, 2.9, 0.15), (0, 0, 1.2), c["loco_dark"]),
          box("LongHood", (8.6, 2.0, 2.3), (-2.4, 0, 2.43), c["loco"], bevel=0.08),
          box("Cab", (3.0, 2.8, 2.9), (3.6, 0, 2.73), c["loco"], bevel=0.06),
          box("CabRoof", (3.2, 2.95, 0.15), (3.6, 0, 4.25), c["loco_dark"]),
          box("ShortHood", (1.9, 1.9, 1.7), (6.2, 0, 2.13), c["loco"], bevel=0.06),
          box("FuelTank", (5.0, 2.0, 0.7), (-1.5, 0, 0.6), c["loco_dark"])]
    for y in (-1.41, 1.41):
        p.append(box("CabWindow", (1.6, 0.04, 0.9), (3.6, y, 3.4), c["glass"]))
        p.append(box("Handrail", (L - 1.0, 0.04, 0.04), (0, y * 1.02, 2.2), c["yellow"]))
    p.append(box("FrontWindow", (0.04, 2.2, 0.9), (5.11, 0, 3.4), c["glass"]))
    for i in range(6):
        p.append(box("Grille", (0.5, 2.02, 0.08), (-6.0 + i * 1.3, 0, 3.0), c["loco_dark"]))
    for sx in (-1, 1):
        for i in range(5):
            p.append(box("Stripe", (0.06, 0.4, 0.4), (sx * (L / 2 + 0.01), -1.0 + i * 0.5, 1.0),
                         c["yellow"] if i % 2 == 0 else c["black"]))
    p.append(cyl("Exhaust", 0.15, 0.4, (-4.0, 0, 3.75), c["black"]))
    p.append(cyl("Headlamp", 0.15, 0.06, (7.15, 0, 2.7), c["red"], axis="X", verts=12))
    finish(p, "Locomotive")


def build_box_wagon():
    reset_scene()
    c = palette()
    L = 12.0
    p = bogies(c, L)
    p += [box("Body", (L - 0.4, 2.8, 2.7), (0, 0, 2.5), c["wagon_red"]),
          box("Roof", (L - 0.3, 2.9, 0.18), (0, 0, 3.92), c["roof"], bevel=0.06)]
    for y in (-1.42, 1.42):
        p.append(box("Door", (2.6, 0.06, 2.4), (0, y, 2.4), c["wagon_red"]))
        p.append(box("DoorRail", (5.6, 0.08, 0.08), (1.4, y * 1.01, 3.65), c["under"]))
        p.append(box("Placard", (0.7, 0.07, 0.4), (-3.6, y, 2.9), c["yellow"]))
        for x in range(-5, 6, 2):
            p.append(box("Rib", (0.08, 0.05, 2.7), (x * 1.0 + 0.0, y * 1.0, 2.5), c["wagon_red"]))
    finish(p, "BoxWagon")


def build_tank_wagon():
    reset_scene()
    c = palette()
    L = 12.0
    p = bogies(c, L)
    p += [cyl("Tank", 1.35, L - 1.2, (0, 0, 2.55), c["tank"], axis="X", verts=24),
          cyl("CapL", 1.3, 0.2, (-(L - 1.2) / 2, 0, 2.55), c["tank"], axis="X", verts=24),
          cyl("CapR", 1.3, 0.2, ((L - 1.2) / 2, 0, 2.55), c["tank"], axis="X", verts=24),
          cyl("Dome", 0.45, 0.4, (0, 0, 4.0), c["tank"], verts=16),
          box("Walkway", (2.2, 1.0, 0.05), (0, 0, 3.9), c["under"]),
          cyl("Band", 1.39, 0.15, (-2.5, 0, 2.55), c["under"], axis="X", verts=24),
          cyl("Band", 1.39, 0.15, (2.5, 0, 2.55), c["under"], axis="X", verts=24)]
    for y in (-1.38, 1.38):
        p.append(box("HazardPanel", (0.8, 0.05, 0.6), (3.6, y, 2.6), c["yellow"]))
        for k in range(6):
            p.append(box("Rung", (0.4, 0.04, 0.04), (0, y * 1.02, 1.3 + k * 0.42), c["under"]))
    finish(p, "TankWagon")


def build_flat_wagon():
    reset_scene()
    c = palette()
    L = 12.0
    p = bogies(c, L)
    p += [box("Deck", (L - 0.2, 2.8, 0.12), (0, 0, 1.2), c["wagon_blue"]),
          box("Load", (7.5, 2.4, 1.6), (-0.8, 0, 2.06), c["tarp"], bevel=0.12),
          box("Crate", (2.0, 2.2, 1.2), (4.2, 0, 1.86), c["sleeper"], bevel=0.03)]
    for x in (-3.5, -0.8, 1.9):
        p.append(box("Strap", (0.08, 2.46, 1.64), (x, 0, 2.06), c["yellow"]))
    for i in range(7):
        for y in (-1.38, 1.38):
            p.append(box("Stake", (0.1, 0.1, 0.6), (-5.4 + i * 1.8, y, 1.55), c["under"]))
    finish(p, "FlatWagon")


def build_buffer_stop():
    reset_scene()
    c = palette()
    p = [box("Block", (1.2, 3.0, 0.9), (0, 0, 0.45), c["ballast"], bevel=0.05),
         box("Beam", (0.4, 3.0, 0.45), (0, 0, 1.15), c["lever"]),
         cyl("BufferL", 0.22, 0.5, (-0.35, -0.85, 1.15), c["under"], axis="X"),
         cyl("BufferR", 0.22, 0.5, (-0.35, 0.85, 1.15), c["under"], axis="X"),
         box("Post", (0.1, 0.1, 1.0), (0.2, 0, 1.85), c["under"]),
         cyl("Lamp", 0.12, 0.1, (0.2, 0, 2.4), c["red"], axis="X")]
    for i in range(5):
        p.append(box("Stripe", (0.42, 0.3, 0.46), (0, -1.2 + i * 0.6, 1.15), c["yellow"] if i % 2 else c["black"]))
    beam_parts = [beam("Brace", (1.0, -1.2, 0.0), (0.2, -1.2, 1.0), 0.12, c["under"]),
                  beam("Brace", (1.0, 1.2, 0.0), (0.2, 1.2, 1.0), 0.12, c["under"])]
    finish(p + beam_parts, "BufferStop")


def build_signal_box():
    reset_scene()
    c = palette()
    W, D, H, T = 7.0, 5.0, 3.2, 0.25
    door = 1.2
    p = [box("Floor", (W, D, 0.12), (0, 0, 0.06), c["sleeper"]),
         box("WallBack", (W, T, H), (0, D / 2 - T / 2, H / 2), c["brick"]),
         box("WallL", (T, D, H), (-W / 2 + T / 2, 0, H / 2), c["brick"]),
         box("WallR", (T, D, H), (W / 2 - T / 2, 0, H / 2), c["brick"]),
         box("FrontL", ((W - door) / 2, T, 1.1), (-(W + door) / 4, -D / 2 + T / 2, 0.55), c["brick"]),
         box("FrontR", ((W - door) / 2, T, 1.1), ((W + door) / 4, -D / 2 + T / 2, 0.55), c["brick"]),
         box("FrontTop", (W, T, 0.5), (0, -D / 2 + T / 2, H - 0.25), c["wood"]),
         box("DoorHead", (door + 0.1, T, 0.9), (0, -D / 2 + T / 2, 2.05 + 0.0), c["wood"])]
    # window band on the front (above the brick), mullions
    for side in (-1, 1):
        x0 = side * (door / 2 + (W - door) / 4)
        p.append(box("Glass", ((W - door) / 2 - 0.1, 0.04, 1.5), (x0, -D / 2 + T / 2, 1.85), c["glass"]))
        for k in range(4):
            p.append(box("Mullion", (0.06, T + 0.02, 1.5), (side * (door / 2 + 0.05 + k * 0.95), -D / 2 + T / 2, 1.85), c["wood"]))
    # side windows
    for sx in (-1, 1):
        p.append(box("SideGlass", (0.04, 2.6, 1.2), (sx * (W / 2 - T / 2), -0.4, 2.0), c["glass"]))
    # pitched roof
    import math
    a = math.radians(24)
    half = D / 2 + 0.5
    for sy in (-1, 1):
        p.append(box("Roof", (W + 0.8, half / math.cos(a) + 0.05, 0.14),
                     (0, sy * half / 2, H + half * math.tan(a) / 2), c["roof"], rot=(sy * -a, 0, 0)))
    p.append(box("Ceiling", (W, D, 0.1), (0, 0, H + 0.05), c["wood"]))
    # lever frame along the back wall, desk with a camera monitor bank
    p.append(box("LeverFrame", (4.4, 0.6, 0.5), (-0.6, D / 2 - 0.7, 0.37), c["under"]))
    for i in range(14):
        p.append(box("Lever", (0.06, 0.06, 1.1), (-2.6 + i * 0.3, D / 2 - 0.7, 1.15), c["lever"] if i % 3 else c["yellow"]))
    p.append(box("Desk", (1.6, 0.8, 0.8), (2.4, D / 2 - 0.65, 0.4), c["wood"]))
    p.append(box("Monitors", (1.4, 0.3, 0.5), (2.4, D / 2 - 0.55, 1.1), c["black"]))
    p.append(box("Sign", (2.4, 0.06, 0.45), (0, -D / 2 - 0.02, H - 0.25), c["yellow"]))
    finish(p, "SignalBox", front=(0, -D, 1.0))


def build_signal_post():
    reset_scene()
    c = palette()
    p = [box("Base", (0.5, 0.5, 0.3), (0, 0, 0.15), c["ballast"]),
         cyl("Mast", 0.08, 4.2, (0, 0, 2.3), c["under"]),
         box("Head", (0.4, 0.3, 1.0), (0, 0, 4.2), c["black"]),
         box("Hood", (0.42, 0.2, 0.06), (0, -0.2, 4.55), c["black"]),
         cyl("LampRed", 0.11, 0.05, (0, -0.16, 4.45), c["red"], axis="Y"),
         cyl("LampGreen", 0.11, 0.05, (0, -0.16, 3.95), c["green"], axis="Y")]
    for k in range(8):
        p.append(box("Rung", (0.3, 0.04, 0.04), (0, 0.12, 0.6 + k * 0.42), c["under"]))
    finish(p, "SignalPost", front=(0, -1.0, 4.2))


def build_camera_pole():
    reset_scene()
    c = palette()
    p = [box("Base", (0.4, 0.4, 0.2), (0, 0, 0.1), c["ballast"]),
         cyl("Pole", 0.07, 4.6, (0, 0, 2.3), c["under"]),
         box("Arm", (0.08, 0.6, 0.08), (0, -0.3, 4.4), c["under"]),
         box("Junction", (0.2, 0.12, 0.3), (0, 0.1, 2.0), c["cam"])]
    finish(p, "CameraPole", front=(0, -1.0, 4.4), extra={"Mount": (0, -0.6, 4.4)})


def build_camera_head():
    reset_scene()
    c = palette()
    p = [box("Mount", (0.1, 0.1, 0.25), (0, 0, -0.12), c["under"]),
         box("Body", (0.22, 0.5, 0.2), (0, -0.18, -0.3), c["cam"], bevel=0.03),
         box("Hood", (0.26, 0.56, 0.04), (0, -0.2, -0.18), c["cam"]),
         cyl("Lens", 0.07, 0.04, (0, -0.44, -0.3), c["lens"], axis="Y"),
         cyl("Led", 0.02, 0.02, (0.07, -0.43, -0.22), c["red"], axis="Y", verts=8)]
    o = join(p, "CameraHead")
    # pivot stays at the mount (top) so it pans and tilts like a real camera
    empty("Front", (0, -1.0, -0.3), o)
    export(OUT, "Rail/CameraHead.fbx")


if __name__ == "__main__":
    build_track()
    build_locomotive()
    build_box_wagon()
    build_tank_wagon()
    build_flat_wagon()
    build_buffer_stop()
    build_signal_box()
    build_signal_post()
    build_camera_pole()
    build_camera_head()
