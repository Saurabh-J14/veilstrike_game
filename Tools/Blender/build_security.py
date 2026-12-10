"""
Veilstrike - security hardware for locked gates (original designs).

    blender -b --factory-startup --python build_security.py -- <models_root>

Exports <models_root>/Security/:
    SlidingGate     8 m steel sliding gate leaf (runs along X, origin bottom centre) - this part moves
    GateMotorPost   gate post with the motor housing and an amber beacon
    GateTrack       16 m ground rail the gate rolls on
    AccessPanel     post-mounted access panel: screen, keypad, card reader (+ "Front" empty: the side you use)
    BoomBarrier     road boom barrier: motor cabinet with beacon, round striped boom with a stop sign, forked
                    rest post (+ empties BoomStart / BoomEnd / Cabinet so Unity can fit colliders)
"""
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import box, cyl, empty, export, join, mat, origin_to_bottom_center, reset_scene  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")


def palette():
    return dict(
        steel=mat("Gate_Steel", (0.27, 0.29, 0.28), 0.55, 0.7),
        galv=mat("Galvanised", (0.5, 0.51, 0.5), 0.45, 0.8),
        yellow=mat("Hazard_Yellow", (0.85, 0.62, 0.05), 0.6),
        black=mat("Black", (0.03, 0.03, 0.03), 0.7),
        housing=mat("Panel_Housing", (0.18, 0.2, 0.21), 0.5, 0.5),
        screen=mat("Panel_Screen", (0.1, 0.9, 0.45), 0.3, 0, emit=3.0),
        key=mat("Panel_Key", (0.55, 0.56, 0.57), 0.4, 0.6),
        led_red=mat("Led_Red", (1.0, 0.1, 0.05), 0.3, 0, emit=4.0),
        amber=mat("Beacon_Amber", (1.0, 0.55, 0.05), 0.3, 0, emit=3.0),
        sign=mat("Sign_White", (0.85, 0.85, 0.82), 0.7),
        sign_red=mat("Sign_Red", (0.7, 0.08, 0.06), 0.7),
        concrete=mat("Concrete", (0.5, 0.5, 0.47), 0.9),
    )


def finish(parts, name, front=None):
    o = join(parts, name)
    origin_to_bottom_center(o)
    if front:
        empty("Front", front, o)
    export(OUT, f"Security/{name}.fbx")


def build_gate():
    reset_scene()
    c = palette()
    L, H = 8.0, 2.4
    p = [box("BottomRail", (L, 0.1, 0.12), (0, 0, 0.26), c["steel"]),
         box("TopRail", (L, 0.1, 0.1), (0, 0, H), c["steel"]),
         box("MidRail", (L, 0.06, 0.06), (0, 0, 1.2), c["steel"])]
    for x in (-L / 2 + 0.05, 0, L / 2 - 0.05):
        p.append(box(f"Stile{x}", (0.1, 0.1, H - 0.2), (x, 0, (H + 0.2) / 2 + 0.05), c["steel"]))
    n = int(L / 0.14)
    for i in range(n):
        x = -L / 2 + 0.14 * (i + 0.5)
        p.append(cyl(f"Bar{i}", 0.016, H - 0.3, (x, 0, (H + 0.3) / 2 + 0.05), c["galv"], verts=6))
    # spikes on top, wheels underneath, warning signs
    for i in range(n // 2):
        x = -L / 2 + 0.28 * (i + 0.5)
        p.append(box(f"Spike{i}", (0.03, 0.03, 0.18), (x, 0, H + 0.12), c["steel"]))
    for x in (-L / 2 + 0.6, L / 2 - 0.6):
        p.append(cyl(f"Wheel{x}", 0.1, 0.05, (x, 0, 0.1), c["black"], axis="Y", verts=12))
    p.append(box("Sign", (0.7, 0.02, 0.5), (1.6, -0.07, 1.5), c["sign"]))
    p.append(box("SignStripe", (0.7, 0.025, 0.12), (1.6, -0.07, 1.67), c["sign_red"]))
    p.append(box("HazardStripe", (L, 0.11, 0.06), (0, 0, 0.35), c["yellow"]))
    finish(p, "SlidingGate")


def build_motor_post():
    reset_scene()
    c = palette()
    p = [box("Footing", (0.7, 0.7, 0.15), (0, 0, 0.075), c["concrete"]),
         box("Post", (0.2, 0.2, 2.7), (0, 0, 1.35), c["steel"]),
         box("MotorBox", (0.45, 0.35, 0.55), (0.35, 0, 0.45), c["housing"], bevel=0.03),
         box("MotorVent", (0.3, 0.36, 0.06), (0.35, 0, 0.55), c["black"]),
         cyl("BeaconBase", 0.08, 0.06, (0, 0, 2.73), c["black"], verts=12),
         cyl("Beacon", 0.07, 0.14, (0, 0, 2.83), c["amber"], verts=12)]
    for z in (0.6, 1.8):
        p.append(cyl(f"Roller{z}", 0.06, 0.12, (0, 0.14, z), c["black"], axis="X", verts=10))
    finish(p, "GateMotorPost")


def build_track():
    reset_scene()
    c = palette()
    p = [box("Rail", (16.0, 0.06, 0.05), (0, 0, 0.025), c["galv"]),
         box("Plate", (16.0, 0.3, 0.02), (0, 0, 0.01), c["concrete"])]
    finish(p, "GateTrack")


def build_panel():
    reset_scene()
    c = palette()
    p = [box("Footing", (0.35, 0.35, 0.1), (0, 0, 0.05), c["concrete"]),
         box("Post", (0.1, 0.1, 1.15), (0, 0, 0.62), c["steel"]),
         box("Housing", (0.36, 0.14, 0.5), (0, 0, 1.4), c["housing"], bevel=0.015),
         box("Hood", (0.4, 0.2, 0.04), (0, -0.03, 1.67), c["housing"]),
         box("Screen", (0.24, 0.01, 0.12), (0, -0.072, 1.54), c["screen"]),
         box("CardReader", (0.08, 0.02, 0.1), (0.12, -0.075, 1.27), c["black"]),
         box("ReaderLed", (0.02, 0.01, 0.015), (0.12, -0.087, 1.33), c["led_red"]),
         cyl("Conduit", 0.018, 1.2, (0.07, 0.04, 0.7), c["galv"], verts=8)]
    for r in range(4):
        for k in range(3):
            p.append(box(f"Key{r}{k}", (0.04, 0.012, 0.03), (-0.1 + k * 0.05, -0.075, 1.44 - r * 0.045), c["key"]))
    finish(p, "AccessPanel", front=(0, -1.0, 1.4))


def build_boom():
    reset_scene()
    c = palette()
    cx, hz = -3.3, 1.02          # cabinet x, boom height
    p = [box("Plinth", (0.8, 0.62, 0.12), (cx, 0, 0.06), c["concrete"], bevel=0.02),
         box("Cabinet", (0.46, 0.4, 0.98), (cx, 0, 0.61), c["yellow"], bevel=0.03),
         box("Lid", (0.52, 0.46, 0.05), (cx, 0, 1.125), c["housing"], bevel=0.01),
         box("DoorSeam", (0.008, 0.36, 0.8), (cx - 0.232, 0, 0.6), c["black"]),
         box("Lock", (0.02, 0.05, 0.05), (cx - 0.235, 0.12, 0.72), c["galv"]),
         box("Label", (0.004, 0.2, 0.12), (cx - 0.233, -0.06, 0.9), c["sign"]),
         cyl("BeaconBase", 0.06, 0.04, (cx, 0, 1.17), c["black"], verts=12),
         cyl("Beacon", 0.05, 0.11, (cx, 0, 1.245), c["amber"], verts=12),
         cyl("Hub", 0.1, 0.5, (cx + 0.3, 0, hz), c["housing"], axis="Y", verts=16),
         box("HubPlate", (0.08, 0.5, 0.26), (cx + 0.25, 0, hz), c["steel"])]
    for i in range(4):
        p.append(box("Vent", (0.004, 0.24, 0.02), (cx - 0.233, 0, 0.35 + i * 0.05), c["black"]))
    # round boom, red/white reflective stripes, tapering slightly
    x0, x1, n = cx + 0.35, 3.15, 12
    seg = (x1 - x0) / n
    for i in range(n):
        r = 0.058 - 0.012 * i / n
        p.append(cyl(f"Boom{i}", r, seg, (x0 + seg * (i + 0.5), 0, hz), c["sign_red"] if i % 2 == 0 else c["sign"],
                     axis="X", verts=14))
    p.append(cyl("EndCap", 0.05, 0.06, (x1 + 0.03, 0, hz), c["black"], axis="X", verts=14))
    # stop sign clamped on the boom
    sx = x0 + (x1 - x0) * 0.45
    p.append(cyl("StopSign", 0.2, 0.015, (sx, -0.02, hz), c["sign_red"], axis="Y", verts=24))
    p.append(cyl("StopRim", 0.215, 0.01, (sx, -0.012, hz), c["sign"], axis="Y", verts=24))
    p.append(box("StopBar", (0.26, 0.004, 0.06), (sx, -0.03, hz), c["sign"]))
    # forked rest post at the far end
    rx = 3.05
    p += [box("RestPlate", (0.3, 0.3, 0.02), (rx, 0, 0.01), c["galv"]),
          cyl("RestPost", 0.045, 0.9, (rx, 0, 0.46), c["galv"], verts=12),
          cyl("RestBand", 0.047, 0.15, (rx, 0, 0.7), c["yellow"], verts=12),
          cyl("RestBand2", 0.047, 0.15, (rx, 0, 0.4), c["yellow"], verts=12),
          box("ForkBase", (0.1, 0.22, 0.03), (rx, 0, 0.925), c["galv"])]
    for y in (-0.09, 0.09):
        p.append(box("Fork", (0.06, 0.025, 0.16), (rx, y, 1.0), c["galv"]))
    o = join(p, "BoomBarrier")
    origin_to_bottom_center(o)
    for name, loc in (("BoomStart", (x0, 0, hz)), ("BoomEnd", (x1 + 0.06, 0, hz)), ("Cabinet", (cx, 0, 0.6))):
        empty(name, (loc[0] - o.location.x, loc[1] - o.location.y, loc[2] - o.location.z), o)
    export(OUT, "Security/BoomBarrier.fbx")


if __name__ == "__main__":
    build_boom()
    build_gate()
    build_motor_post()
    build_track()
    build_panel()
