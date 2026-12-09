"""Preview sheet of the camp props.
blender -b --factory-startup --python preview_camp.py -- <models_root> <out_png>
"""
import math
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
ROOT, OUT = argv[0], argv[1]
items = [  # file, location
    ("FenceSegment", (-14, 6, 0)), ("FenceSegment", (-10, 6, 0)), ("WaterTower", (-4, 8, 0)), ("Truck", (4, 6, 0)),
    ("Tent", (11, 6, 0)), ("LampPost", (15, 6, 0)),
    ("GateBarrier", (-12, -1, 0)), ("SandbagWall", (-5, -1, 0)), ("Generator", (-1, -1, 0)), ("BarrelGroup", (2, -1, 0)),
    ("Barrel", (4, -1, 0)), ("PineTree", (8, 0, 0)), ("Rock", (12, -1, 0)),
    ("AmmoCrate", (-2, -4, 0)), ("AmmoBox", (0, -4, 0)), ("Medkit", (1, -4, 0)),
]
bpy.ops.wm.read_factory_settings(use_empty=True)
for name, loc in items:
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, "Camp", name + ".fbx"))
    for o in set(bpy.data.objects) - before:
        if o.parent is None:
            o.location = loc
bpy.ops.mesh.primitive_plane_add(size=80)
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "MATERIAL"
scene.display.shading.show_shadows = True
scene.display.shading.show_cavity = True
scene.render.resolution_x, scene.render.resolution_y = 1600, 800
scene.world = bpy.data.worlds.new("w")
scene.world.color = (0.55, 0.6, 0.62)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.location = (0, -26, 15)
cam.rotation_euler = (math.radians(62), 0, 0)
cam.data.lens = 30
scene.camera = cam
scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
