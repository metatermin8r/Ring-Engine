# Turns an FBX, .blend or glTF file into a GLB that Tool can import, with its skeleton and clips.
# Run it with Blender, not with Python:
#
#   blender -b --factory-startup --python scripts/to-gltf.py -- character.fbx character.glb
#
# A character often comes with its weapon as a separate object in the same file. Here a
# weapon is a model of its own, held at a marker, so split them:
#
#   ... -- character.glb character-only.glb --without "Rifle"
#   ... -- character.glb rifle.glb --only "Rifle"
#
# --without leaves an object out, and may be given more than once. --only keeps one
# object and nothing else, stood at the origin with no clips, which is what a weapon's
# model wants.
#
# Blender works in whole frames, 24 a second unless told otherwise. A glTF file keeps its
# clips in seconds, so give the rate they were made at, or they come out cut short and coarser:
#
#   ... -- character.glb character-only.glb --fps 60
#
# Blender writes glTF facing +Z. The engine's forward is -Z, so import the result with --turn.
import sys

import bpy

arguments = sys.argv[sys.argv.index("--") + 1:]
source, target = arguments[:2]
without = [arguments[i + 1] for i in range(2, len(arguments) - 1) if arguments[i] == "--without"]
only = next((arguments[i + 1] for i in range(2, len(arguments) - 1) if arguments[i] == "--only"), None)
fps = next((int(arguments[i + 1]) for i in range(2, len(arguments) - 1) if arguments[i] == "--fps"), None)

if source.lower().endswith(".blend"):
    bpy.ops.wm.open_mainfile(filepath=source)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if fps:
        # Before reading, because that is when seconds are turned into frames.
        bpy.context.scene.render.fps = fps

    if source.lower().endswith((".glb", ".gltf")):
        bpy.ops.import_scene.gltf(filepath=source)
    else:
        bpy.ops.import_scene.fbx(filepath=source)

for name in without + ([only] if only else []):
    if name not in bpy.data.objects:
        sys.exit(f"There is no object called '{name}'. The file has: {', '.join(sorted(o.name for o in bpy.data.objects))}")

if only:
    kept = bpy.data.objects[only]
    for other in [o for o in bpy.data.objects if o != kept]:
        bpy.data.objects.remove(other, do_unlink=True)

    # Wherever a clip had left it, it now stands at the origin and has nothing to play.
    kept.animation_data_clear()
    kept.parent = None
    kept.location = (0, 0, 0)
    kept.rotation_mode = "QUATERNION"
    kept.rotation_quaternion = (1, 0, 0, 0)
    kept.scale = (1, 1, 1)
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)
else:
    for name in without:
        # Its clips go with it, or they would be written out with nothing to move.
        left_out = bpy.data.objects[name]
        action = left_out.animation_data.action if left_out.animation_data else None
        tracks = left_out.animation_data.nla_tracks if left_out.animation_data else []
        actions = {strip.action for track in tracks for strip in track.strips} | ({action} if action else set())
        bpy.data.objects.remove(left_out, do_unlink=True)
        for unused in [a for a in actions if a and a.users == 0]:
            bpy.data.actions.remove(unused)

bpy.ops.export_scene.gltf(
    filepath=target, export_format="GLB", export_animations=not only, export_skins=True, export_yup=True)
print("wrote", target)
