"""Preview sheet of the outpost buildings.
blender -b --factory-startup --python preview_buildings.py -- <models_root> <out_png>
"""
import math
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
ROOT, OUT = argv[0], argv[1]
items = [
    ("WallSegment", (-14, 6, 0), 0), ("WallSegment", (-10, 6, 0), 0),
    ("Barracks", (-2, 6, 0), 30), ("RadarBuilding", (10, 6, 0), -25), ("RadarDish", (10, 6, 3.65), -25),
    ("Watchtower", (-12, -4, 0), 20), ("IntelTable", (-5, -5, 0), 20), ("Helipad", (3, -5, 0), 0),
]

bpy.ops.wm.read_factory_settings(use_empty=True)
for name, loc, yaw in items:
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, "Buildings", name + ".fbx"))
    for o in set(bpy.data.objects) - before:
        if o.parent is None:
            o.location = loc
            o.rotation_euler[2] += math.radians(yaw)
            if name == "IntelTable":
                o.scale = [s * 2.5 for s in o.scale]

bpy.ops.mesh.primitive_plane_add(size=60)
ground = bpy.context.active_object
g = bpy.data.materials.new("g")
g.diffuse_color = (0.33, 0.38, 0.27, 1)
ground.data.materials.append(g)

scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "MATERIAL"
scene.display.shading.show_shadows = True
scene.display.shading.show_cavity = True
scene.render.resolution_x, scene.render.resolution_y = 1600, 900
scene.world = bpy.data.worlds.new("w")
scene.world.color = (0.6, 0.66, 0.7)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.location = (-1, -26, 15)
cam.rotation_euler = (math.radians(62), 0, 0)
cam.data.lens = 30
scene.camera = cam
scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("[Veilstrike] preview ->", OUT)
