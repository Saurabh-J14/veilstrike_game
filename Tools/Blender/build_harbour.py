"""
Veilstrike - harbour props for Mission 6 "Dead Harbour" (original designs).

    blender -b --factory-startup --python build_harbour.py -- <models_root> [preview_dir]

Exports <models_root>/Harbour/:
    QuayCrane    ship-to-shore gantry crane: 4 legs on rail bogies, portal beams, 52 m boom (32 m over the water,
                 the "Front" empty points that way), A-frame, machinery house, operator cab, trolley and spreader
    CargoShip    84 m feeder ship (length along X): hull with boot-topping, bulwarks, hatch covers stacked with
                 containers, aft superstructure with bridge windows, funnel, mast, lifeboat
    Bollard      mooring bollard
    Warehouse    30 x 16 m portal-frame shed with roll-up door, side cladding ribs, roof vents (solid; not enterable)
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from vs_common import beam, box, cyl, empty, export, join, mat, origin_to_bottom_center, reset_scene  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
PREVIEW = argv[1] if len(argv) > 1 and not argv[1].startswith("--") else None


def palette():
    return dict(
        crane=mat("Crane_Red", (0.62, 0.12, 0.08), 0.6, 0.4),
        crane_w=mat("Crane_White", (0.78, 0.78, 0.76), 0.6, 0.3),
        steel=mat("Worn_Steel_Dark", (0.2, 0.21, 0.22), 0.55, 0.8),
        black=mat("Black", (0.03, 0.03, 0.03), 0.7),
        glass=mat("Glass_Dark", (0.08, 0.12, 0.14), 0.1, 0.4),
        lamp=mat("Lamp_Warm", (1.0, 0.8, 0.5), 0.3, 0, emit=5.0),
        red=mat("Led_Red", (1.0, 0.1, 0.05), 0.3, 0, emit=5.0),
        hull=mat("Hull_Navy", (0.1, 0.14, 0.2), 0.6, 0.3),
        boot=mat("Hull_Red", (0.45, 0.1, 0.07), 0.7, 0.2),
        deck=mat("Deck_Green", (0.2, 0.27, 0.2), 0.8, 0.2),
        white=mat("Superstructure_White", (0.82, 0.82, 0.8), 0.6, 0.1),
        funnel=mat("Funnel_Orange", (0.8, 0.38, 0.08), 0.6, 0.2),
        c_red=mat("Container_Red", (0.5, 0.12, 0.08), 0.7, 0.3),
        c_blue=mat("Container_Blue", (0.12, 0.24, 0.36), 0.7, 0.3),
        c_green=mat("Container_Green", (0.16, 0.32, 0.2), 0.7, 0.3),
        c_grey=mat("Container_Grey", (0.42, 0.43, 0.43), 0.7, 0.3),
        iron=mat("Bollard_Iron", (0.1, 0.1, 0.11), 0.6, 0.7),
        yellow=mat("Hazard_Yellow", (0.85, 0.62, 0.05), 0.6),
        clad=mat("Cladding_Grey", (0.5, 0.52, 0.52), 0.6, 0.5),
        roof=mat("Roof_Dark", (0.25, 0.27, 0.28), 0.7, 0.4),
        door=mat("Door_Steel", (0.38, 0.4, 0.42), 0.5, 0.6),
        concrete=mat("Concrete", (0.5, 0.5, 0.48), 0.9),
    )


def finish(parts, name, front=None):
    o = join(parts, name)
    origin_to_bottom_center(o)
    if front:
        empty("Front", front, o)
    export(OUT, f"Harbour/{name}.fbx")
    return o


def build_crane():
    """Legs at x = +-7, y = -7 (land side) and +7 (water side). The boom runs along +Y (water) from y = -20 to y = 32."""
    reset_scene()
    c = palette()
    p = []
    LEG_H, PORTAL = 16.0, 16.8
    for x in (-7, 7):
        for y in (-7, 7):
            p.append(box("Leg", (1.2, 1.2, LEG_H), (x, y, 1.4 + LEG_H / 2), c["crane"]))
            p.append(box("Bogie", (2.2, 3.6, 1.4), (x, y, 0.7), c["steel"]))
            for wy in (-1.1, 1.1):
                p.append(cyl("Wheel", 0.45, 0.4, (x, y + wy, 0.45), c["black"], axis="X", verts=12))
            p.append(box("BogieStripe", (2.25, 3.65, 0.25), (x, y, 1.2), c["yellow"]))
        # side sill beams and braces
        p.append(box("Sill", (1.0, 15.2, 1.4), (x, 0, PORTAL), c["crane"]))
        p.append(beam("Brace", (x, -6.6, 3.0), (x, 6.6, PORTAL - 1), 0.5, c["crane"]))
        p.append(box("LowSill", (0.8, 13, 0.8), (x, 0, 6.0), c["crane"]))
    for y in (-7, 7):
        p.append(box("Portal", (15.2, 1.2, 1.6), (0, y, PORTAL), c["crane"]))
    # boom: twin box girders
    BZ = PORTAL + 3.0
    for x in (-2.4, 2.4):
        p.append(box("BoomGirder", (1.0, 52, 1.6), (x, 6, BZ), c["crane_w"]))
    for y in range(-18, 32, 4):
        p.append(box("BoomTie", (5.8, 0.3, 0.3), (0, y, BZ - 0.6), c["crane_w"]))
    # A-frame and stays
    AZ = BZ + 14
    for x in (-3, 3):
        p.append(beam("AFrameF", (x, 7, PORTAL), (x, 1.5, AZ), 0.9, c["crane"]))
        p.append(beam("AFrameB", (x, -7, PORTAL), (x, 0.5, AZ), 0.9, c["crane"]))
        p.append(beam("ForeStay", (x * 0.8, 1.0, AZ), (x * 0.8, 28, BZ + 0.8), 0.25, c["steel"]))
        p.append(beam("ForeStay2", (x * 0.8, 1.0, AZ), (x * 0.8, 16, BZ + 0.8), 0.25, c["steel"]))
        p.append(beam("BackStay", (x * 0.8, 0.8, AZ), (x * 0.8, -18, BZ + 0.8), 0.25, c["steel"]))
    p.append(box("AFrameTop", (7.2, 1.4, 1.2), (0, 1.0, AZ), c["crane"]))
    p.append(cyl("WarningLight", 0.3, 0.4, (0, 1.0, AZ + 0.8), c["red"], verts=10))
    # machinery house on the back of the boom
    p.append(box("MachineryHouse", (7.0, 8.0, 3.6), (0, -14, BZ + 2.6), c["crane_w"]))
    p.append(box("HouseRoof", (7.3, 8.3, 0.25), (0, -14, BZ + 4.5), c["steel"]))
    for y in (-16.5, -13.5, -10.5):
        p.append(box("Vent", (7.1, 1.0, 0.6), (0, y, BZ + 2.6), c["steel"]))
    # trolley, cab and spreader over the water
    TY = 20
    p.append(box("Trolley", (6.0, 3.0, 1.0), (0, TY, BZ - 1.3), c["steel"]))
    p.append(box("Cab", (2.6, 2.4, 2.4), (-1.4, TY + 0.6, BZ - 3.2), c["crane_w"]))
    p.append(box("CabGlass", (2.65, 2.0, 1.2), (-1.4, TY + 0.8, BZ - 3.0), c["glass"]))
    p.append(box("CabLamp", (0.6, 0.3, 0.3), (-1.4, TY + 1.9, BZ - 4.3), c["lamp"]))
    for x in (-2, 2):
        for y in (-1, 1):
            p.append(beam("Cable", (x * 0.8, TY + y * 0.8, BZ - 1.8), (x, TY + y * 1.6, 8.5), 0.06, c["black"]))
    p.append(box("Spreader", (2.6, 12.2, 0.6), (0, TY, 8.2), c["yellow"]))
    # lights under the boom
    for y in (8, 16, 26):
        p.append(box("BoomLamp", (0.5, 0.5, 0.25), (0, y, BZ - 1.0), c["lamp"]))
    # ladder up a land-side leg
    for z in range(2, int(PORTAL), 1):
        p.append(box("Rung", (0.6, 0.05, 0.05), (7.9, -7, z), c["steel"]))
    finish(p, "QuayCrane", front=(0, 10, 0))


def build_ship():
    reset_scene()
    c = palette()
    L, B, D = 84.0, 13.0, 7.5          # length (X), beam (Y), hull depth above the keel (waterline ~3 m)
    p = []
    # hull: middle body plus tapered bow / rounded stern segments
    p.append(box("HullMid", (L - 16, B, D), (-2, 0, D / 2), c["hull"]))
    for i in range(6):                  # bow, narrowing forward
        t = i / 6
        w = B * (1 - t * t * 0.85)
        p.append(box("Bow", (2.0, w, D + t * 0.8), (L / 2 - 10 + i * 2 + 1, 0, (D + t * 0.8) / 2), c["hull"]))
    for i in range(3):                  # stern
        w = B * (1 - i * 0.12)
        p.append(box("Stern", (2.0, w, D), (-L / 2 + 6 - i * 2 - 1, 0, D / 2), c["hull"]))
    p.append(box("BootTop", (L - 14, B + 0.06, 3.0), (-1, 0, 1.5), c["boot"]))
    # deck, bulwarks
    p.append(box("Deck", (L - 6, B - 0.4, 0.2), (0, 0, D), c["deck"]))
    for s in (-1, 1):
        p.append(box("Bulwark", (L - 14, 0.2, 1.1), (-1, s * (B / 2 - 0.1), D + 0.55), c["hull"]))
        p.append(box("Rail", (L - 14, 0.1, 0.1), (-1, s * (B / 2 - 0.1), D + 1.15), c["white"]))
    # cargo: 4 hatches, each with a block of containers (6 m long along X, 2.45 wide along Y)
    cols = [c["c_red"], c["c_blue"], c["c_green"], c["c_grey"], c["c_blue"], c["c_red"]]
    k = 0
    for hx in (-16, -2, 12, 26):
        p.append(box("Hatch", (12.4, B - 2.4, 0.8), (hx, 0, D + 0.4), c["deck"]))
        height = 2 + (k % 2)
        for row in range(4):
            for tier in range(height):
                if tier == height - 1 and row == (k % 4):
                    continue
                col = cols[(k + row * 3 + tier) % len(cols)]
                y = -3.75 + row * 2.5
                p.append(box("Box", (12.0, 2.42, 2.55), (hx, y, D + 0.8 + tier * 2.6 + 1.28), col))
                for xr in (hx - 3.0, hx + 3.0):
                    p.append(box("Seam", (0.12, 2.46, 2.5), (xr, y, D + 0.8 + tier * 2.6 + 1.28), c["steel"]))
        k += 1
    # superstructure aft
    SX = -L / 2 + 9
    for i, (w, h) in enumerate(((11.5, 3.0), (10.5, 2.8), (9.5, 2.8), (12.6, 2.6))):
        z = D + sum(hh for _, hh in ((11.5, 3.0), (10.5, 2.8), (9.5, 2.8), (12.6, 2.6))[:i])
        p.append(box("Deckhouse", (8.0, w, h), (SX, 0, z + h / 2), c["white"]))
        p.append(box("Windows", (8.05, w * 0.85, 0.7), (SX, 0, z + h * 0.6), c["glass"]))
    bz = D + 11.2
    p.append(box("BridgeGlass", (0.1, 12.0, 1.2), (SX + 4.03, 0, bz - 1.0), c["glass"]))
    p.append(box("BridgeRoof", (8.6, 13.0, 0.25), (SX, 0, bz + 0.1), c["white"]))
    p.append(box("Funnel", (3.6, 3.0, 5.0), (SX - 3.0, 0, bz + 2.6), c["funnel"]))
    p.append(box("FunnelTop", (3.7, 3.1, 0.6), (SX - 3.0, 0, bz + 5.0), c["black"]))
    p.append(beam("Mast", (SX + 1, 0, bz), (SX + 1, 0, bz + 7), 0.25, c["white"]))
    p.append(box("Yard", (0.2, 4.0, 0.2), (SX + 1, 0, bz + 5.5), c["white"]))
    p.append(cyl("MastLight", 0.2, 0.3, (SX + 1, 0, bz + 7.2), c["lamp"], verts=8))
    for s in (-1, 1):
        p.append(box("Lifeboat", (5.0, 1.8, 1.6), (SX - 0.5, s * 7.4, D + 4.0), c["funnel"]))
        p.append(box("Davit", (0.25, 1.4, 0.25), (SX - 2.5, s * 6.8, D + 5.0), c["steel"]))
        p.append(box("Davit", (0.25, 1.4, 0.25), (SX + 1.5, s * 6.8, D + 5.0), c["steel"]))
    # forecastle, anchor
    p.append(box("Forecastle", (8.0, B * 0.7, 1.4), (L / 2 - 5, 0, D + 0.7), c["hull"]))
    p.append(box("Windlass", (1.4, 2.0, 0.8), (L / 2 - 6, 0, D + 1.8), c["steel"]))
    for s in (-1, 1):
        p.append(cyl("Hawse", 0.35, 0.3, (L / 2 - 4, s * (B * 0.3 + 0.1), D - 1.0), c["black"], axis="Y", verts=10))
    for x in (-30, -8, 14, 34):
        for s in (-1, 1):
            p.append(cyl("DeckBollard", 0.22, 0.6, (x, s * (B / 2 - 0.8), D + 0.4), c["iron"], verts=10))
    finish(p, "CargoShip", front=(10, 0, 0))


def build_bollard():
    reset_scene()
    c = palette()
    p = [cyl("Post", 0.22, 0.6, (0, 0, 0.3), c["iron"], verts=14),
         cyl("Cap", 0.32, 0.12, (0, 0, 0.66), c["iron"], verts=14),
         cyl("Base", 0.34, 0.08, (0, 0, 0.04), c["iron"], verts=14),
         box("Stripe", (0.46, 0.46, 0.06), (0, 0, 0.45), c["yellow"])]
    finish(p, "Bollard")


def build_warehouse():
    reset_scene()
    c = palette()
    L, W, H = 30.0, 16.0, 7.0          # length along X, door in the +Y wall
    p = [box("Shell", (L, W, H), (0, 0, H / 2), c["clad"])]
    for i in range(16):
        x = -L / 2 + 1 + i * 1.87
        for s in (-1, 1):
            p.append(box("Rib", (0.12, 0.1, H - 0.2), (x, s * (W / 2 + 0.04), H / 2), c["clad"]))
    for s in (-1, 1):                  # pitched roof
        p.append(box("RoofSide", (L + 0.6, W / 2 + 0.6, 0.2), (0, s * W / 4, H + 1.0), c["roof"],
                     rot=(s * math.atan2(2.0, W / 2), 0, 0)))
    for s in (-1, 1):
        p.append(box("Gable", (0.2, W, 1.6), (s * (L / 2 + 0.05), 0, H + 0.6), c["clad"]))
    for x in (-8, 8):
        p.append(box("RollDoor", (6.0, 0.2, 5.4), (x, W / 2 + 0.1, 2.7), c["door"]))
        for z in range(1, 6):
            p.append(box("DoorSlat", (6.0, 0.24, 0.06), (x, W / 2 + 0.12, z * 0.9), c["steel"]))
        p.append(box("DoorFrame", (6.6, 0.3, 0.3), (x, W / 2 + 0.12, 5.55), c["yellow"]))
        p.append(box("DoorLamp", (0.6, 0.3, 0.2), (x, W / 2 + 0.3, 6.2), c["lamp"]))
    p.append(box("ManDoor", (1.0, 0.18, 2.1), (0, W / 2 + 0.09, 1.05), c["door"]))
    for x in (-10, 0, 10):
        p.append(box("RoofVent", (1.2, 1.2, 0.8), (x, 0, H + 2.2), c["steel"]))
    p.append(box("Plinth", (L + 0.4, W + 0.4, 0.4), (0, 0, 0.2), c["concrete"]))
    finish(p, "Warehouse", front=(0, 5, 0))


def preview():
    import bpy
    reset_scene()
    x = 0.0
    for n in ("QuayCrane", "CargoShip", "Bollard", "Warehouse"):
        bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "Harbour", n + ".fbx"))
        for o in bpy.context.selected_objects:
            if o.parent is None:
                o.location.x = x
        x += {"QuayCrane": 70, "CargoShip": 60, "Bollard": 30}.get(n, 40)
    scene = bpy.context.scene
    bpy.ops.object.light_add(type="SUN", rotation=(0.8, 0.2, 0.6))
    bpy.context.active_object.data.energy = 3
    bpy.ops.object.camera_add(location=(90, -150, 60), rotation=(math.radians(70), 0, math.radians(8)))
    scene.camera = bpy.context.active_object
    scene.camera.data.lens = 26
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.color_type = "MATERIAL"
    scene.render.resolution_x, scene.render.resolution_y = 1400, 700
    scene.render.filepath = os.path.join(PREVIEW, "harbour_preview.png")
    bpy.ops.render.render(write_still=True)


build_crane()
build_ship()
build_bollard()
build_warehouse()
if PREVIEW:
    preview()
