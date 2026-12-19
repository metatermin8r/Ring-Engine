# Sets Blender up to work on a character from the engine, and sends the work back when
# the file is saved. Lifeworker's "Open in Blender" button runs it. It is not run by hand:
#
#   blender character.blend --python scripts/open-in-blender.py -- job.json
#
# The job file says what Lifeworker was showing: which clip and frame, which weapon is in
# the hand and where the engine draws it, and where each marker is.
#
# What it does:
#   1. If the character has no .blend yet, makes one from its glTF file.
#   2. Picks the clip and the frame.
#   3. Brings in the weapons and hangs each from its bone, in a collection of their own
#      that is never sent back.
#   4. Puts each marker in the scene as an empty whose name starts with #.
#   5. For a player's arms, adds a camera where the player's eye is and looks through it.
#   6. From then on, saving the .blend also writes the character's glTF file, which
#      Lifeworker notices and imports.
#
# The engine and glTF have Y up. Blender has Z up, so the job's numbers are already
# turned to suit Blender.
import json
import math
import os
import shutil
import sys

import bpy
from bpy.app.handlers import persistent
from mathutils import Matrix, Quaternion, Vector

HELPERS = "Ring Engine helpers"
MARKERS = "Ring Engine markers"
SHOWN = "ring_engine_shown"

with open(sys.argv[sys.argv.index("--") + 1], encoding="utf-8") as file:
    job = json.load(file)

messages = []


def say(text):
    messages.append(text)
    print("open-in-blender:", text)


def make_working_file():
    """Starts the character's .blend from its glTF file."""
    for thing in list(bpy.data.objects):
        bpy.data.objects.remove(thing, do_unlink=True)

    # Before reading, because that is when a clip's seconds are turned into frames.
    bpy.context.scene.render.fps = job["frames_per_second"]
    bpy.ops.import_scene.gltf(filepath=job["make_from"])

    # Blender keeps each clip on a track with the clip's name, and adds the armature's
    # name to the action. Giving the action the clip's own name means that whichever of
    # the two is written back, the engine finds the clip it knows.
    for thing in bpy.data.objects:
        for track in (thing.animation_data.nla_tracks if thing.animation_data else []):
            for strip in track.strips:
                if strip.action:
                    strip.action.name = track.name

        # Blender draws each bone of a glTF file as a ball, which hides the character.
        # Thin sticks drawn over the mesh are easier to pick and to see past.
        if thing.type == "ARMATURE":
            for bone in thing.pose.bones:
                bone.custom_shape = None

            thing.data.display_type = "STICK"
            thing.show_in_front = True

    bpy.ops.wm.save_as_mainfile(filepath=job["working_file"])
    say(f"Made {os.path.basename(job['working_file'])} from {os.path.basename(job['make_from'])}.")


def find_collection(name):
    collection = bpy.data.collections.get(name)
    if collection is None:
        collection = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(collection)

    return collection


def move_to(thing, collection):
    for other in list(thing.users_collection):
        other.objects.unlink(thing)

    collection.objects.link(thing)


def find_armature(bone):
    """The armature that has a bone of this name, or the only armature if no bone is asked for."""
    armatures = [thing for thing in bpy.context.scene.objects if thing.type == "ARMATURE"]
    for armature in armatures:
        if bone and bone in armature.data.bones:
            return armature

    return armatures[0] if armatures and not bone else None


def place(thing, where):
    """
    Puts something where the engine has it while the character stands at rest, and
    hangs it from its bone so that it then moves as the bone does.
    """
    world = Matrix.LocRotScale(Vector(where["position"]), Quaternion(where["rotation"]), Vector(where["scale"]))
    armature = find_armature(where["bone"]) if where["bone"] else None
    if armature is None:
        if where["bone"]:
            say(f"There is no bone called '{where['bone']}', so {thing.name} is not attached to anything.")

        thing.parent = None
        thing.matrix_world = world
        return

    # Blender measures a bone's child from the end of the bone.
    bone = armature.data.bones[where["bone"]]
    at_rest = armature.matrix_world @ bone.matrix_local @ Matrix.Translation((0, bone.length, 0))
    thing.parent = armature
    thing.parent_type = "BONE"
    thing.parent_bone = bone.name
    thing.matrix_parent_inverse = Matrix.Identity(4)
    thing.matrix_basis = at_rest.inverted() @ world


def add_helpers():
    """The weapons, as the engine draws them. Made again from nothing every time."""
    helpers = find_collection(HELPERS)
    for old in list(helpers.objects):
        bpy.data.objects.remove(old, do_unlink=True)

    for helper in job["helpers"]:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=helper["file"])
        added = [thing for thing in bpy.data.objects if thing not in before]
        root = bpy.data.objects.new(helper["name"], None)
        root.empty_display_size = 0.05
        helpers.objects.link(root)
        for thing in added:
            move_to(thing, helpers)
            thing.animation_data_clear()
            if thing.parent is None:
                thing.parent = root

        place(root, helper)
        for thing in [root, *added]:
            # Not rendered is what keeps it out of the glTF file. Not selectable keeps it from being moved by accident.
            thing.hide_render = True
            thing.hide_select = True


def add_camera():
    """
    For a player's arms: a camera at the eye, which is the origin, seeing as much from top
    to bottom as the game does. A file that faces +Z in glTF faces -Y here, and one that
    faces -Z faces +Y.
    """
    wanted = job.get("camera")
    if not wanted:
        return

    lens = bpy.data.cameras.new("Ring Engine eye")
    lens.sensor_fit = "VERTICAL"
    lens.angle_y = math.radians(wanted["field_of_view"])
    lens.clip_start, lens.clip_end = 0.01, 100
    eye = bpy.data.objects.new("Ring Engine eye", lens)
    eye.rotation_euler = (math.radians(90), 0, math.radians(180) if wanted["turned"] else 0)
    eye.hide_render = True
    eye.hide_select = True
    find_collection(HELPERS).objects.link(eye)
    bpy.context.scene.camera = eye


def add_markers():
    """
    One empty for each marker. A marker that was lined up in Lifeworker is put where
    Lifeworker has it. One that follows the source file is left where this scene has it.
    """
    markers = find_collection(MARKERS)
    for marker in job["markers"]:
        name = "#" + marker["name"]
        empty = bpy.data.objects.get(name)
        is_new = empty is None
        if is_new:
            empty = bpy.data.objects.new(name, None)
            empty.empty_display_type = "ARROWS"
            empty.empty_display_size = 0.06
            markers.objects.link(empty)

        empty.show_name = True

        if is_new or not marker["from_source"]:
            place(empty, marker)

        # What the tag had when this scene was shown it. The importer reads this to tell
        # a marker moved here from one that was moved in Lifeworker afterwards.
        empty[SHOWN] = marker["shown"]


def pick_clip():
    """Puts the clip Lifeworker was showing on the character, and goes to its frame."""
    scene = bpy.context.scene
    armature = find_armature(None)
    if armature is None or not job["clip"]:
        return

    # A clip read from a glTF file is kept on a track of that name, and its action has the
    # armature's name added. The track's name is the one that is written back.
    wanted = job["clip"].lower()
    tracks = armature.animation_data.nla_tracks if armature.animation_data else []
    actions = [strip.action for track in tracks if track.name.lower() == wanted for strip in track.strips if strip.action]
    actions += [action for action in bpy.data.actions if action.name.lower() == wanted]
    actions += [action for action in bpy.data.actions if action.name.lower().startswith(wanted + "_")]
    if not actions and len(bpy.data.actions) == 1:
        actions = list(bpy.data.actions)

    if not actions:
        say(f"There is no clip called '{job['clip']}' in this file.")
        return

    action = actions[0]
    if armature.animation_data is None:
        armature.animation_data_create()

    armature.animation_data.action = action
    start, end = action.frame_range
    scene.frame_start, scene.frame_end = int(start), int(end)
    scene.frame_set(int(start) + round(job["frame"] * scene.render.fps / job["frames_per_second"]))


@persistent
def write_gltf(*_):
    """After the .blend is saved: writes the glTF file the engine imports, without the helpers."""
    if os.path.normcase(os.path.abspath(bpy.data.filepath)) != os.path.normcase(os.path.abspath(job["working_file"])):
        return

    target = job["source"]
    if os.path.exists(target) and not os.path.exists(target + ".bak"):
        # The file as it was before Blender first wrote over it.
        shutil.copyfile(target, target + ".bak")

    # Written beside the real one and then moved over it, so that nothing ever reads half a file.
    name, ending = os.path.splitext(target)
    partial = name + ".writing" + ending
    bpy.ops.export_scene.gltf(
        filepath=partial, export_format="GLB" if ending.lower() == ".glb" else "GLTF_SEPARATE",
        use_renderable=True, export_animations=True, export_skins=True, export_yup=True, export_extras=True,
        export_optimize_animation_size=True, export_optimize_animation_keep_anim_armature=False)
    os.replace(partial, target)
    print("open-in-blender: wrote", target)


def get_ready():
    """Once the window is up: select the character, ready to pose, and look at it."""
    armature = find_armature(None)
    try:
        # Look at the character and whatever is skinned to it, then leave only its bones selected.
        if armature is not None:
            for thing in bpy.context.view_layer.objects:
                thing.select_set(thing == armature or thing.parent == armature and thing.type == "MESH")

            bpy.context.view_layer.objects.active = armature

        for window in bpy.context.window_manager.windows:
            for area in [area for area in window.screen.areas if area.type == "VIEW_3D"]:
                if job.get("camera"):
                    # Through the eye, which is what the game shows.
                    area.spaces.active.region_3d.view_perspective = "CAMERA"
                    continue

                region = next(region for region in area.regions if region.type == "WINDOW")
                with bpy.context.temp_override(window=window, area=area, region=region):
                    bpy.ops.view3d.view_selected() if armature is not None else bpy.ops.view3d.view_all()

        if armature is not None:
            for thing in bpy.context.view_layer.objects:
                thing.select_set(thing == armature)

            bpy.ops.object.mode_set(mode="POSE")
    except (RuntimeError, StopIteration) as problem:
        # Only a convenience. The scene is right either way.
        print("open-in-blender: could not frame the view.", problem)

    return None


if job["make_from"] and not os.path.exists(job["working_file"]):
    make_working_file()
elif os.path.normcase(os.path.abspath(bpy.data.filepath)) != os.path.normcase(os.path.abspath(job["working_file"])):
    # It was made a moment ago by another Blender, after this job was written.
    bpy.ops.wm.open_mainfile(filepath=job["working_file"])

add_helpers()
add_camera()
add_markers()
pick_clip()
bpy.app.handlers.save_post.append(write_gltf)
if job.get("report"):
    # For the engine's tests: what there was to say, and where each weapon ended up on the frame that was picked.
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    placed = {}
    for helper in job["helpers"]:
        world = bpy.data.objects[helper["name"]].evaluated_get(graph).matrix_world
        placed[helper["name"]] = [*world.to_translation(), *world.to_quaternion()]

    # Which way the eye looks, if there is one: a camera looks along its own -Z.
    eye = bpy.context.scene.camera
    looks = list(eye.matrix_world.to_quaternion() @ Vector((0, 0, -1))) if eye and job.get("camera") else None
    with open(job["report"], "w", encoding="utf-8") as file:
        json.dump({"messages": messages, "frame": bpy.context.scene.frame_current, "helpers": placed, "eye_looks": looks}, file)

if not bpy.app.background:
    bpy.app.timers.register(get_ready, first_interval=0.5)
