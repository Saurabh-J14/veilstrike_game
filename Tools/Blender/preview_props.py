"""Renders a preview sheet of exported FBX props (for checking the models without Unity).
blender -b --factory-startup --python preview_props.py -- <models_root> <out_png>
"""
import math
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
ROOT, OUT = argv[0], argv[1]
items = [("Props/Crate.fbx", (-1.6, 0, 0), 1.0), ("Props/IntelFolder.fbx", (-0.3, 0, 0), 2.5),
         ("Weapons/Rifle.fbx", (0.9, 0, 0.35), 1.6), ("Weapons/Pistol.fbx", (0.9, 0, 0.05), 2.5)]

bpy.ops.wm.read_factory_settings(use_empty=True)
for rel, loc, s in items:
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, rel))
    for o in set(bpy.data.objects) - before:
        if o.parent is None:
            o.location = loc
            o.scale = (o.scale[0] * s, o.scale[1] * s, o.scale[2] * s)
            if "Weapons" in rel:
                o.rotation_euler[2] += math.radians(60)

scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "MATERIAL"
scene.display.shading.show_shadows = True
scene.display.shading.show_cavity = True
scene.render.resolution_x, scene.render.resolution_y = 1400, 700
scene.world = bpy.data.worlds.new("w")
scene.world.color = (0.55, 0.6, 0.62)

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.location = (-0.2, -4.2, 2.2)
cam.rotation_euler = (math.radians(65), 0, 0)
cam.data.lens = 40
scene.camera = cam
scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("[Veilstrike] preview ->", OUT)
