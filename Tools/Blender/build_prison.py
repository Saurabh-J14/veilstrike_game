"""
Veilstrike - cell block props for the Hollow Peak base (original designs).

    blender -b --factory-startup --python build_prison.py -- <models_root>

Exports <models_root>/Prison/:
    CellFront    4.5 m barred cell front, 2.7 m high, with a centred 1 m doorway
    CellDoor     1 m barred door leaf (hinge at local x = 0, opens along +x), lock box
    Bunk         steel bunk with a thin mattress and a grey blanket
    Searchlight  tower searchlight head on a yoke (lens faces -Y = "Front")
    SecurityDoor 1.7 m steel door leaf with a vision slot and a hazard stripe (slides along X)
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import box, cyl, empty, export, join, mat, origin_to_bottom_center, reset_scene  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")


def palette():
    return dict(
        bars=mat("Cell_Bars", (0.2, 0.21, 0.22), 0.45, 0.85),
        frame=mat("Cell_Frame", (0.28, 0.29, 0.3), 0.5, 0.8),
        steel=mat("Door_Steel", (0.32, 0.34, 0.33), 0.5, 0.7),
        dark=mat("Dark_Steel", (0.08, 0.08, 0.09), 0.6, 0.6),
        yellow=mat("Hazard_Yellow", (0.85, 0.62, 0.05), 0.6),
        black=mat("Black", (0.03, 0.03, 0.03), 0.7),
        mattress=mat("Mattress", (0.42, 0.4, 0.33), 1.0),
        blanket=mat("Blanket", (0.3, 0.31, 0.32), 1.0),
        glass=mat("Search_Lens", (1.0, 0.97, 0.88), 0.2, 0, emit=6.0),
        red=mat("Led_Red", (1.0, 0.1, 0.05), 0.3, 0, emit=4.0),
    )


def finish(parts, name, front=None):
    o = join(parts, name)
    origin_to_bottom_center(o)
    if front:
        empty("Front", front, o)
    export(OUT, f"Prison/{name}.fbx")


def build_cell_front():
    reset_scene()
    c = palette()
    W, H = 4.5, 2.7
    d0, d1 = -0.5, 0.5                       # doorway, centred (symmetric model: no axis-flip surprises in Unity)
    p = [box("Head", (W, 0.12, 0.14), (0, 0, H - 0.07), c["frame"]),
         box("Sill", (W, 0.12, 0.06), (0, 0, 0.03), c["frame"]),
         box("Rail", (W, 0.06, 0.05), (0, 0, 1.1), c["frame"])]
    for x in (-W / 2 + 0.05, d0 - 0.04, d1 + 0.04, W / 2 - 0.05):
        p.append(box("Post", (0.1, 0.12, H), (x, 0, H / 2), c["frame"]))
    x = -W / 2 + 0.16
    while x < W / 2 - 0.1:
        if not (d0 - 0.05 < x < d1 + 0.05):
            p.append(cyl("Bar", 0.016, H - 0.2, (x, 0, H / 2), c["bars"], verts=8))
        x += 0.13
    p.append(box("DoorHead", (d1 - d0 + 0.1, 0.14, 0.18), (d0 + (d1 - d0) / 2, 0, 2.15), c["frame"]))
    finish(p, "CellFront")


def build_cell_door():
    reset_scene()
    c = palette()
    W, H = 1.0, 2.05
    p = [box("Top", (W, 0.06, 0.06), (W / 2, 0, H - 0.03), c["frame"]),
         box("Bottom", (W, 0.06, 0.06), (W / 2, 0, 0.06), c["frame"]),
         box("Mid", (W, 0.05, 0.05), (W / 2, 0, 1.05), c["frame"]),
         box("Hinge", (0.06, 0.07, H), (0.03, 0, H / 2), c["frame"]),
         box("Latch", (0.06, 0.07, H), (W - 0.03, 0, H / 2), c["frame"]),
         box("LockBox", (0.16, 0.12, 0.22), (W - 0.1, 0, 1.05), c["dark"]),
         box("FoodSlot", (0.4, 0.07, 0.12), (W / 2, 0, 0.95), c["frame"])]
    for i in range(6):
        p.append(cyl("Bar", 0.015, H - 0.1, (0.15 + i * 0.14, 0, H / 2), c["bars"], verts=8))
    finish(p, "CellDoor")


def build_bunk():
    reset_scene()
    c = palette()
    L, Wd = 1.95, 0.8
    p = [box("Frame", (L, Wd, 0.06), (0, 0, 0.45), c["frame"]),
         box("Mattress", (L - 0.05, Wd - 0.05, 0.1), (0, 0, 0.53), c["mattress"]),
         box("Blanket", (0.9, Wd - 0.02, 0.04), (0.35, 0, 0.6), c["blanket"]),
         box("Pillow", (0.3, Wd - 0.15, 0.08), (-L / 2 + 0.2, 0, 0.62), c["mattress"])]
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(box("Leg", (0.05, 0.05, 0.45), (sx * (L / 2 - 0.03), sy * (Wd / 2 - 0.03), 0.225), c["frame"]))
    finish(p, "Bunk")


def build_searchlight():
    reset_scene()
    c = palette()
    p = [cyl("Base", 0.18, 0.08, (0, 0, 0.04), c["dark"], verts=16),
         box("YokeL", (0.05, 0.08, 0.55), (-0.33, 0, 0.35), c["dark"]),
         box("YokeR", (0.05, 0.08, 0.55), (0.33, 0, 0.35), c["dark"]),
         box("YokeBar", (0.7, 0.08, 0.06), (0, 0, 0.1), c["dark"]),
         cyl("Drum", 0.27, 0.55, (0, 0.05, 0.55), c["steel"], axis="Y", verts=20),
         cyl("Rim", 0.29, 0.06, (0, -0.24, 0.55), c["dark"], axis="Y", verts=20),
         cyl("Lens", 0.25, 0.02, (0, -0.27, 0.55), c["glass"], axis="Y", verts=20),
         cyl("Back", 0.2, 0.1, (0, 0.36, 0.55), c["dark"], axis="Y", verts=16),
         box("Handle", (0.04, 0.3, 0.04), (0, 0.15, 0.85), c["dark"])]
    finish(p, "Searchlight", front=(0, -1.0, 0.55))


def build_security_door():
    reset_scene()
    c = palette()
    W, H = 1.7, 2.3
    p = [box("Leaf", (W, 0.1, H), (0, 0, H / 2), c["steel"], bevel=0.01),
         box("Slot", (0.36, 0.11, 0.1), (0, 0, 1.6), c["black"]),
         box("SlotFrame", (0.42, 0.115, 0.16), (0, 0, 1.6), c["dark"]),
         box("KickPlate", (W - 0.1, 0.11, 0.3), (0, 0, 0.2), c["dark"]),
         box("Handle", (0.05, 0.14, 0.3), (-W / 2 + 0.15, 0, 1.05), c["dark"])]
    for i in range(5):
        p.append(box("Stripe", (0.18, 0.112, 0.07), (-W / 2 + 0.2 + i * 0.32, 0, 0.42),
                     c["yellow"] if i % 2 == 0 else c["black"]))
    p.append(box("Sign", (0.5, 0.112, 0.18), (0, 0, 1.95), c["yellow"]))
    p.append(box("SignText", (0.4, 0.114, 0.04), (0, 0, 1.95), c["black"]))
    finish(p, "SecurityDoor")


if __name__ == "__main__":
    build_cell_front()
    build_cell_door()
    build_bunk()
    build_searchlight()
    build_security_door()
