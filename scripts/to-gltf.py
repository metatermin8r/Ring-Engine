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
# A character often comes with each clip in a file of its own, every one a copy of the
# whole character. "Open in Blender" wants the character and its clips in one file:
#
#   ... -- character.glb character-with-clips.glb --clips animations --fps 30
#
# --clips takes every glTF, GLB or FBX file in a folder and puts its clips on the
# character, which must have the same bones. A file with one clip gives a clip named
# after the file, as Tool names it. The character's own clips are left out, so that the
# folder alone says which clips there are.
#
# Blender writes glTF facing +Z. The engine's forward is -Z, so import the result with --turn.
import os
import sys

import bpy

arguments = sys.argv[sys.argv.index("--") + 1:]
source, target = arguments[:2]
without = [arguments[i + 1] for i in range(2, len(arguments) - 1) if arguments[i] == "--without"]
only = next((arguments[i + 1] for i in range(2, len(arguments) - 1) if arguments[i] == "--only"), None)
fps = next((int(arguments[i + 1]) for i in range(2, len(arguments) - 1) if arguments[i] == "--fps"), None)
clips = next((arguments[i + 1] for i in range(2, len(arguments) - 1) if arguments[i] == "--clips"), None)


def read(file):
    if file.lower().endswith((".glb", ".gltf")):
        bpy.ops.import_scene.gltf(filepath=file)
    else:
        bpy.ops.import_scene.fbx(filepath=file)


def find_actions(thing):
    """The clips on something, each with the name it would be written under."""
    data = thing.animation_data
    if data is None:
        return []

    found = [(strip.action, track.name) for track in data.nla_tracks for strip in track.strips if strip.action]
    if data.action and data.action not in [action for action, _ in found]:
        found.append((data.action, data.action.name))

    return found


def add_clips(folder):
    """Puts the clips of every file in a folder on the one armature that is already here."""
    armatures = [thing for thing in bpy.data.objects if thing.type == "ARMATURE"]
    if len(armatures) != 1:
        sys.exit(f"--clips needs a file with one skeleton in it. This one has {len(armatures)}.")

    # The character's own clips go, so that the folder alone says which there are.
    character = armatures[0]
    for action, _ in find_actions(character):
        bpy.data.actions.remove(action)

    character.animation_data_clear()
    character.animation_data_create()
    files = sorted(file for file in os.listdir(folder) if file.lower().endswith((".glb", ".gltf", ".fbx")))
    if not files:
        sys.exit(f"There are no glTF, GLB or FBX files in '{folder}'.")

    for file in files:
        before = set(bpy.data.objects)
        read(os.path.join(folder, file))
        added = [thing for thing in bpy.data.objects if thing not in before]
        found = [pair for thing in added if thing.type == "ARMATURE" for pair in find_actions(thing)]
        if not found:
            sys.exit(f"'{file}' has no clip in it.")

        for action, name in found:
            missing = sorted({curve.data_path.split('"')[1] for curve in action.fcurves if curve.data_path.startswith("pose.bones[")}
                             - set(character.data.bones.keys()))
            if missing:
                sys.exit(f"'{file}' moves bones the character does not have: {', '.join(missing[:5])}")

            # One clip in the file: it is named after the file. Several: each keeps its own name.
            action.name = os.path.splitext(file)[0] if len(found) == 1 else name
            action.use_fake_user = True
            track = character.animation_data.nla_tracks.new()
            track.name = action.name
            track.strips.new(action.name, int(action.frame_range[0]), action)
            track.mute = True

        # The copy of the character that came with the clip is not wanted.
        for thing in added:
            thing.animation_data_clear()
            bpy.data.objects.remove(thing, do_unlink=True)

        print("added", ", ".join(action.name for action, _ in found), "from", file)


if source.lower().endswith(".blend"):
    bpy.ops.wm.open_mainfile(filepath=source)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if fps:
        # Before reading, because that is when seconds are turned into frames.
        bpy.context.scene.render.fps = fps

    read(source)

if clips:
    add_clips(clips)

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
