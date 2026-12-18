# Turns an FBX or .blend file into a GLB that Tool can import, with its skeleton and clips.
# Run it with Blender, not with Python:
#
#   blender -b --factory-startup --python scripts/to-gltf.py -- character.fbx character.glb
#
# Blender writes glTF facing +Z. The engine's forward is -Z, so import the result with --turn.
import sys

import bpy

source, target = sys.argv[sys.argv.index("--") + 1:][:2]
if source.lower().endswith(".blend"):
    bpy.ops.wm.open_mainfile(filepath=source)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=source)

bpy.ops.export_scene.gltf(filepath=target, export_format="GLB", export_animations=True, export_skins=True, export_yup=True)
print("wrote", target)
