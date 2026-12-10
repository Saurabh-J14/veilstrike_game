"""
Veilstrike - black site props for Mission 5 (original designs).

    blender -b --factory-startup --python build_blacksite.py -- <models_root>

Exports <models_root>/BlackSite/:
    Warhead      the stolen prototype: a finned cylinder strapped into a transport cradle, status lights
    VaultDoor    2.6 m heavy vault door leaf (slides along X), locking bars, hand wheel, hazard edge
    ServerRack   2 m equipment rack with blinking status LEDs
    RadSign      radiation hazard sign on a post (original pictogram: three bars round a dot)
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import box, cone, cyl, empty, export, join, mat, origin_to_bottom_center, reset_scene  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")


def palette():
    return dict(
        shell=mat("Warhead_Shell", (0.62, 0.64, 0.62), 0.35, 0.8),
        band=mat("Warhead_Band", (0.12, 0.13, 0.14), 0.5, 0.6),
        cradle=mat("Cradle_Olive", (0.22, 0.26, 0.18), 0.7, 0.2),
        strap=mat("Strap_Yellow", (0.85, 0.62, 0.05), 0.7),
        steel=mat("Vault_Steel", (0.42, 0.44, 0.45), 0.35, 0.9),
        dark=mat("Dark_Steel", (0.08, 0.08, 0.09), 0.6, 0.6),
        black=mat("Black", (0.03, 0.03, 0.03), 0.7),
        yellow=mat("Hazard_Yellow", (0.85, 0.62, 0.05), 0.6),
        red=mat("Led_Red", (1.0, 0.1, 0.05), 0.3, 0, emit=4.0),
        green=mat("Led_Green", (0.1, 1.0, 0.3), 0.3, 0, emit=3.0),
        blue=mat("Led_Blue", (0.2, 0.5, 1.0), 0.3, 0, emit=3.0),
    )


def finish(parts, name, front=None):
    o = join(parts, name)
    origin_to_bottom_center(o)
    if front:
        empty("Front", front, o)
    export(OUT, f"BlackSite/{name}.fbx")


def build_warhead():
    reset_scene()
    c = palette()
    L = 2.2
    z = 0.95
    p = [cyl("Body", 0.32, L, (0, 0, z), c["shell"], axis="X", verts=24),
         cone("Nose", 0.32, 0.05, 0.7, (L / 2 + 0.35, 0, z), c["shell"], rot=(0, math.pi / 2, 0), verts=24),
         cyl("Tail", 0.26, 0.2, (-L / 2 - 0.1, 0, z), c["band"], axis="X", verts=20)]
    for x in (-0.6, 0.15, 0.8):
        p.append(cyl("Band", 0.335, 0.08, (x, 0, z), c["band"], axis="X", verts=24))
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4
        p.append(box("Fin", (0.5, 0.03, 0.32), (-L / 2 + 0.25, math.cos(ang) * 0.42, z + math.sin(ang) * 0.42), c["band"],
                     rot=(ang, 0, 0)))
    # cradle: base frame, two saddles, straps
    p += [box("Base", (2.8, 1.1, 0.12), (0, 0, 0.3), c["cradle"]),
          box("SkidL", (2.9, 0.12, 0.2), (0, -0.5, 0.1), c["cradle"]),
          box("SkidR", (2.9, 0.12, 0.2), (0, 0.5, 0.1), c["cradle"])]
    for x in (-0.75, 0.75):
        p.append(box("Saddle", (0.22, 0.9, 0.45), (x, 0, 0.55), c["cradle"]))
        p.append(box("Strap", (0.08, 0.74, 0.06), (x, 0, z + 0.33), c["strap"]))
        for y in (-0.36, 0.36):
            p.append(box("StrapSide", (0.08, 0.06, 0.5), (x, y, z + 0.08), c["strap"]))
    p.append(box("StatusBox", (0.36, 0.24, 0.22), (1.25, 0.42, 0.47), c["dark"]))
    p.append(box("LedR", (0.06, 0.02, 0.06), (1.18, 0.55, 0.5), c["red"]))
    p.append(box("LedG", (0.06, 0.02, 0.06), (1.32, 0.55, 0.5), c["green"]))
    finish(p, "Warhead")


def build_vault_door():
    reset_scene()
    c = palette()
    W, H, T = 2.6, 2.6, 0.45
    p = [box("Slab", (W, T, H), (0, 0, H / 2), c["steel"], bevel=0.03),
         box("Frame", (W - 0.3, T + 0.04, H - 0.3), (0, 0, H / 2), c["dark"]),
         box("Face", (W - 0.4, T + 0.06, H - 0.4), (0, 0, H / 2), c["steel"])]
    for z in (0.6, 1.3, 2.0):
        p.append(box("LockBar", (W - 0.2, T + 0.1, 0.12), (0, 0, z), c["dark"]))
    for side in (-1, 1):
        p.append(cyl("Hub", 0.18, 0.12, (0, side * (T / 2 + 0.1), 1.3), c["dark"], axis="Y", verts=16))
        p.append(cyl("Wheel", 0.42, 0.05, (0, side * (T / 2 + 0.16), 1.3), c["dark"], axis="Y", verts=24))
        for k in range(3):
            ang = k * math.pi / 3
            p.append(box("Spoke", (0.84, 0.04, 0.05), (0, side * (T / 2 + 0.16), 1.3), c["dark"], rot=(0, ang, 0)))
        for k in range(8):
            p.append(box("Stripe", (0.08, 0.02, 0.3), (side * (W / 2 - 0.05), side * (T / 2 + 0.01), 0.25 + k * 0.3),
                         c["yellow"] if k % 2 == 0 else c["black"]))
    finish(p, "VaultDoor")


def build_server_rack():
    reset_scene()
    c = palette()
    p = [box("Cabinet", (0.6, 0.9, 2.0), (0, 0, 1.0), c["black"]),
         box("Door", (0.62, 0.02, 1.9), (0, -0.46, 1.0), c["dark"])]
    for k in range(9):
        z = 0.25 + k * 0.19
        p.append(box("Unit", (0.5, 0.03, 0.15), (0, -0.475, z), c["dark"]))
        p.append(box("Led", (0.03, 0.02, 0.03), (-0.18, -0.49, z), (c["green"], c["blue"], c["red"])[k % 3]))
        p.append(box("Led", (0.03, 0.02, 0.03), (-0.12, -0.49, z), c["green"]))
    finish(p, "ServerRack", front=(0, -1.0, 1.0))


def build_rad_sign():
    reset_scene()
    c = palette()
    p = [cyl("Post", 0.04, 1.6, (0, 0.03, 0.8), c["dark"], verts=8),
         box("Plate", (0.7, 0.03, 0.7), (0, 0, 1.5), c["yellow"]),
         cyl("Dot", 0.06, 0.02, (0, -0.02, 1.5), c["black"], axis="Y", verts=12)]
    for k in range(3):
        ang = k * 2 * math.pi / 3 + math.pi / 2
        p.append(box("Blade", (0.22, 0.02, 0.1), (math.cos(ang) * 0.17, -0.02, 1.5 + math.sin(ang) * 0.17), c["black"],
                     rot=(0, -ang, 0)))
    finish(p, "RadSign", front=(0, -1.0, 1.5))


if __name__ == "__main__":
    build_warhead()
    build_vault_door()
    build_server_rack()
    build_rad_sign()
