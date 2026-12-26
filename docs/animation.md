# Animation

Characters move their limbs by playing clips on a skeleton. A biped stands, runs and jumps
with whatever clips it has, moves its arms to fire, reload and throw, tilts to aim up and
down, and holds its weapon in its hand. Footsteps and doors are still to come.

The design follows Halo: Combat Evolved. A character supplies clips, slotted by name. The
engine's own code decides which one plays. There is no state machine in the data (Law 9).

## The rule behind it

**The simulation knows which clips and since when. It never works out a pose.** Each biped
keeps six numbers in the state block: the clip it is playing and the tick that started,
the same for the clip before, so that one can ease into the other, and the same for a
clip laid over them. A clip that a script started adds which clip, of which graph, and
when it began and ends. The renderer turns those into bone positions when it draws.

So a replay, a checkpoint and a rewind show exactly the poses that were seen, and none of
the bone arithmetic can change how a level plays out.

## The tags

| Tag | What it holds |
|---|---|
| `model` | Besides its shape: `nodes`, the bones, each after its parent, and which bones move each vertex. A model with no nodes is rigid, as before. Also `markers`: named places on it. |
| `animation_graph` | Every clip a character has, and which clip goes in which slot. For each clip, the frames its feet come down on. For each kind of weapon, the two markers that meet when it is held. Halo calls this `model_animations`. |
| `biped` | Names its `animation_graph`. With none, its model is drawn stiff. Also names its `footsteps`, the effects a step makes on each kind of surface. |
| `weapon` | Has a `label`, such as `rifle`, that picks which set of a character's clips goes with it, and a `stow_marker` for where it is carried when not in hand. |
| `device_machine` | Names its `animation_graph`. Its clip is looked up by how open it is. |

A model and its graph find each other's bones by name, so a graph can serve any model with
the same skeleton. A bone the clips say nothing about stays at rest.

A model can have 72 bones, and each vertex can be moved by four of them. That is what the
graphics card is given at once.

`animation_graph` is not art. Which slots are filled decides which clip the simulation
picks, so changing one makes old checkpoints unusable.

## Slots

A clip is slotted by three words: the stance, the weapon, and what the character is doing.

| | So far |
|---|---|
| Stance | `stand` |
| Weapon | whatever labels weapons have, such as `rifle` and `pistol`. `unarmed` for empty hands. |
| Doing | `idle`, `move_front`, `move_back`, `move_left`, `move_right`, `airborne` |
| Laid over | `fire1`, `reload1`, `throw_grenade`, `surprise_front`, `berserk`, `panic` |
| Looked up | `aim_still` |

When a slot is empty the engine makes do:

- A stance or weapon with no clips uses the character's first.
- Sideways and backwards use `move_front`.
- Anything else uses `idle`.

One clip eases into the next over a little under a fifth of a second.

### Clips for being hit, and for dying

A clip that answers a hit is named for no weapon, since it plays whatever is in hand. It
has four words: the stance, the kind of answer, the side the hit came from, and the part
it landed on. `stand s-kill front gut` is a soldier shot dead in the stomach from in front.

| | Choices |
|---|---|
| Kind | `s-ping` for a flinch at a light hit, and `h-ping` for a stagger at a heavy one. `s-kill` for a soft death, such as a pistol shot: it crumples. `h-kill` for a hard one, such as a rocket: it is thrown. |
| Side | `front`, `back`, `left`, `right` |
| Part | `gut`, `chest`, `head`, and `left-` or `right-` `arm`, `hand`, `leg` and `foot` |

Which kind it is follows from the [biped's thresholds](sandbox.md): how much of its health
the hit took by itself. The side is worked out from where the blow
came from and which way the biped faces. The part is the `damage_part` of the
[material](sandbox.md) that was hit, and an explosion counts as the gut.

That is 176 slots, as in Halo, and a character needs very few. When the exact clip is
missing the engine looks, in Halo 2's order:

1. The same part hit from another side.
2. Parts nearer the middle of the body: a foot gives way to its leg and then the gut, a
   hand to its arm and then the chest. The gut, chest and head stand in for each other.

After that, for dying, it tries the other kind of death in the same order, and then any
clip for dying that the character has, so one is enough. A stagger with no clip makes do
with a flinch. A flinch never becomes a stagger, and a hit that is lived through is never
answered with a clip for dying.

Which clip fills each slot is worked out once, as the tag is first used, and looked up
after that.

- **A clip for dying** plays once and its last frame is held, so it should end lying
  down. A character with none at all is removed the moment it dies, as before.
- **A flinch or a stagger** is laid over whatever else is playing, and takes over only
  the bones it moves. So a flinch should turn the back and the head and leave the legs
  to go on running, and a stagger should move the whole body. A character with no such
  clips takes its hits without a sign.

## The layers

The layers are fixed, as in Halo, and the same for every character. There are three for
clips, and a fourth that [reaches for the weapon](#hands-that-reach-the-weapon):

1. **Underneath,** a clip for the whole body: standing, moving or in the air.
2. **Laid over it,** one clip that plays once: a shot, a reload, a throw, a start of
   surprise. It takes over only the bones it moves and leaves the rest to the clip
   underneath, so a character can reload while it runs. A new one replaces the last. An
   empty slot means nothing is laid over: there is no making do, as there is underneath.
3. **Aiming,** which is not played but looked up. The `aim_still` clip holds poses that run
   evenly from looking straight down to straight up, with level in the middle. The pose
   for the biped's pitch is found, and how it differs from the level one is added on top
   of the other two layers. So a character aims up while it runs, fires and reloads.

In a file, Halo's names are used as they are: `stand rifle fire-1`, `stand rifle
aim-still`. The first word is the set: `stand`, or the label of a [vehicle's seat](vehicles.md#seats),
such as `driver rifle idle`. In a seat's set, `enter` and `exit` are laid over on getting
in and out. The `asleep` set, if a character has one, is used by an actor whose squad is
[sleeping](encounters.md). The `crouch` set is used while a biped is [crouched](sandbox.md#crouching),
and a character with none uses its standing clips. In the standing set, `airborne-dead`
is what a body killed in the air plays until it lands, and `landing-dead` what it plays
then, both Halo's names. A character with neither falls by where it was hit. A `melee` clip is laid over when a [melee](sandbox.md) starts, and `land-soft`
or `land-hard` when a biped comes down. A `vault` clip is laid over when an actor [jumps over a crate](navigation.md#vaulting), and `mount`, `hoist_crouch` or `hoist_stand` when it gets up onto one. A clip that is laid over should only have keys on the bones it is about.

## Clips that scripts play

A [script](ringscript.md) can have a biped play any clip by name, as Halo's
`custom_animation` does. That is how a character acts in a cutscene.

- **Any clip will do.** Every clip that is imported is kept under the name it came in
  with. One named for no slot, such as `wave`, is played only by a script. Importing
  says so, in case the name was meant to be a slot.
- **Any graph with the same bones will do.** The script names the graph, so a
  character's cutscene clips can be kept in a graph of their own, apart from the
  clips it fights with. Bones are matched by name.
- **It takes over the bones it moves,** from all three layers, for as long as it plays.
  A clip for the whole body should have keys on every bone.
- **It plays once** and holds its last frame while the usual clips ease back in, or it
  goes round until the script stops it.
- **The biped stays where it is.** As with every other clip here, it plays on the spot.

## Markers, and where weapons sit

A marker is a named place on a model that moves with one of its bones. In a source file
it is a node whose name starts with `#`, as in Halo.

A held weapon is drawn with its `grip` marker on its owner's `right hand` marker: moved
there, and turned the same way. A weapon with no `grip` is held by its middle. A
character with no `right hand`, or no bones, has its weapon drawn where it always was, at
a fixed place in front of it.

As in Halo, the animation graph names the two markers. Each kind of weapon in it has a
`hand_marker` and a `grip_marker`, which start as `right hand` and `grip`. Change them to
hold a pistol at another place than a rifle, or in the other hand. Importing the clips
again keeps what you put there.

**The spare weapon** works the same way, with the names the other way round, as in Halo
3. A `weapon` tag has a `stow_marker`: the name of a marker on whoever carries it, such
as `back` or `hip`. The weapon is drawn there when it is not in hand, riding on that
bone. If the weapon's model has a marker called `stow`, that is the part of it that goes
there. With none, its origin does. A weapon with no `stow_marker`, or a character with no
marker of that name, shows the spare behind the character as it always was.

A marker can be added to a model by hand in Lifeworker, for a model that came without
one.

### Hands that reach the weapon

A held weapon is pinned to one hand. The other only meets it if the clip happened to put
it there, which a clip made for another weapon will not. So, as in Halo, the animation
graph can name limbs that reach for the weapon whatever the clip does. Each kind of
weapon in it has `ik_points`, up to four:

| Field | Meaning |
|---|---|
| `marker` | A marker on the character, such as `left hand` |
| `attach_to_marker` | The marker on the weapon that it is pulled onto |

After the clips have been worked out, the two bones above the marker's bone are bent so
that the marker lands on the weapon's: for a hand, the upper arm and the forearm. Two
bones can be solved exactly, so there is nothing to tune.

- The elbow stays on the side the clip had it.
- The hand is turned to match the weapon's marker, so turn that marker to turn the hand.
- If the weapon's marker is out of reach, the arm goes straight towards it and stops.
- While a clip that is laid over the others is moving the arm, as reloading and throwing
  do, the arm lets go by as much as that clip has taken over, and comes back after.
- A weapon with no marker of that name is held as the clip has it.

A weapon's first-person clips have the same block for the player's arms,
`first_person_ik_points`, on the graph itself.

It is set by hand in Lifeworker and kept when the clips are imported again. In
Lifeworker's view, untick **Reach** to see the clip bare, with the hand wherever it
left it. None of this is known to the simulation: it changes what is drawn and nothing
else.

In the repository, the trooper's left hand reaches a `left hand` marker on the rifle and
on the pistol. It has no clips for a pistol and holds one as it would a rifle, which used
to leave its left hand in the air. The rifle's marker is just ahead of the trigger and
not along the barrel, because the trooper's arms are too short to reach further. The
first-person clips were made against their weapons, so they name no points.

**A marker belongs to whoever moved it last.** Each has a tick, `from_source`:

- On: it is where the source file has it, and importing again moves it if the file has.
- Off: it was put where it is by hand. Importing again leaves it alone.

A marker new from a file starts with the tick on. Dragging its handle in Lifeworker takes
the tick off. Put it back on to have the marker follow the file again. A marker that
[Blender was shown](#working-in-blender) and that was then moved there counts as moved
by Blender, tick or no tick.

This is only for looks. Shots still leave from in front of the eye, and the simulation
never asks where a hand is.

## Doors and other machines

A machine's clip is not played. It is looked up by how open the machine is, as Halo's
are: the first frame is shut, the last is open, and position picks the frame between.
Aiming is looked up the same way, by pitch. So a door half open in a checkpoint is drawn
half open, with nothing extra saved.

- The clip is the one named `device position`, which is Halo's name for it. A file with
  one clip is named by the file, so either call the file that or add a line to
  `rename.txt`: `device position = door`.
- The animation graph keeps which clip it is in `device_position`. There is a
  `device_power` beside it, as in Halo, that nothing uses yet.
- The clip only says where the parts are at each position. How fast a door moves, and
  how it eases, is in its [`device_machine`](sandbox.md) tag.
- In Lifeworker a machine has a **Position** slider in place of a list of clips. **Play**
  opens and shuts it over and over.
- A vehicle has a clip of the same kind, named `landing`, for its legs and its hatch:
  see [vehicles](vehicles.md#legs-and-hatch). The graph keeps which clip it is in
  `vehicle_landing`.
- If the clip turns the model's first bone as well, the importer notes that too, and a
  platform turns as it goes: see [giants](sandbox.md#giants).
- If the clip moves the model's first bone, the importer notes where that bone goes, up
  to 256 points, in the graph's `device_path`. A [platform](sandbox.md#lifts-and-platforms)
  travels along it, as Halo's machines move by their root node. The model is then drawn
  from where the machine was placed, since the clip already carries it along. A door's
  frame does not move, so a door has no path.

**Feet that stay on the ground.** A machine that [kneels](sandbox.md#giants) sinks, and
its legs fold. Give each foot a marker whose name starts with `foot`: a node such as
`#foot_front_left` under the foot's bone, where the foot meets the ground. While the
machine is down, each of those markers is put back up by as far as the machine has sunk,
and the two bones above its bone bend, as an arm does to
[reach a weapon](#hands-that-reach-the-weapon). The knee bends the way it is already
bent, so make it a little bent at rest. This is ours. Halo 3's walking machine places
its feet on the ground wherever it walks, and its tag has limits for how far a leg
reaches. Ours only keeps them still while it kneels.

The demo's door is made by `scripts/make-door.cs`, as the trooper is by its script: a
frame and two leaves on three bones, with one clip that slides the leaves apart. The
yard's lift is made by `scripts/make-lift.cs`: a deck on one bone, which its clip raises
and leans over.

```
dotnet run scripts/make-lift.cs
dotnet run --project src/Tool -- import-model data/objects/machines/lift/lift.glb
dotnet run --project src/Tool -- import-animations data/objects/machines/lift/lift.glb
```

```
dotnet run scripts/make-door.cs
dotnet run --project src/Tool -- import-model data/objects/machines/door/door.glb
dotnet run --project src/Tool -- import-animations data/objects/machines/door/door.glb
```

## Models made of rigid parts

A machine or a vehicle usually comes out of a modelling program as rigid parts on
pivots, each hanging from a body, with no skeleton: a hull, with its ramp, its legs and
its engines. Tool takes such a file as it is. **If a file has clips and no skeleton, its
parts are its bones.** Every object that has a mesh, or that a clip moves, is a bone at
that object's pivot, and so is anything such an object hangs from. Each part is moved
wholly by its own bone. Markers are not bones. From there on it is a model with a
skeleton like any other: the same tags, the same clips, the same views in Lifeworker.

A file with no clips and no skeleton is still a model with no bones, as before. So a
part that should move has to come in the same file as a clip that moves it, as a door's
leaves do.

The repository's stand-in dropship is made this way by `scripts/make-dropship.cs`: a
hull, a ramp, two engines and four legs, with one clip, `landing`, that goes from flying
to landed with the ramp open. The dropship's [legs and hatch](vehicles.md#legs-and-hatch)
are looked up in it.

```
dotnet run scripts/make-dropship.cs
dotnet run --project src/Tool -- import-model data/objects/vehicles/dropship/dropship.glb
dotnet run --project src/Tool -- import-animations data/objects/vehicles/dropship/dropship.glb
```

**A model that faces along X** needs turning before it comes in, since Tool's `--turn`
only turns one right round. `scripts/turn-gltf.cs` turns everything in a GLB about its
up axis and writes a copy, leaving its parts, pivots, clips and textures as they were:

```
dotnet run scripts/turn-gltf.cs -- nose-along-minus-x.glb facing-forward.glb -90
```

## Footsteps

A step is heard when a clip brings a foot down. As in Halo, each clip says on which frame
that is: `left_foot_frame_index` and `right_foot_frame_index`, or -1 for a clip in which
that foot never lands. They are set by hand, and importing the clips again keeps them.

A `biped` names its `footsteps`, a `material_effects` tag, as in Halo. Each time the
clip it is playing passes a foot frame while it is on the ground, the effect that tag
has for [what is underfoot](sandbox.md#materials) appears under that side of the body,
with its sound and a little dust. A character with no `footsteps`, or clips with no
foot frames, makes none.

The simulation only asks which frame the clip is on. It never works out where the foot
is, so the effect goes a fixed way to the left or right of the biped's middle.

**To set them,** open the animation graph in Lifeworker, pick the clip, and hold it on the
frame where a foot meets the floor. Press **Left foot lands here** or **Right foot lands
here**. The bar shows each with an L or an R. **Neither** takes both away.

This is not what [actors](actors.md) hear. They hear running at a steady beat that does
not depend on the clips, so that changing a character's looks never changes a fight.

## Looking at a character in Lifeworker

Open a `model`, an `animation_graph` or a `biped` in Lifeworker and a 3D view appears
beside its fields. It shows the character in any of its clips, with a weapon in its hand.

| To | Do this |
|---|---|
| Look around | Drag to turn. Drag with the middle button to slide. The wheel zooms. **Frame it** starts again. |
| Play a clip | Pick it under **Clip**. They are listed by slot, such as `stand rifle move-front`. |
| Hold a frame | Drag the bar under the clip, or step with **<** and **>**. |
| See a reload while running | Pick the run under **Clip** and the reload under **Laid over it**. Each has its own bar. |
| Aim up and down | Drag **Aim**. |
| Change who is shown, or what they carry | **Shown with** picks a biped, **In hand** a weapon, and **Stowed** the spare. |
| See the skeleton | Tick **Bones**. |
| See a clip without the hand reaching for the weapon | Untick **Reach**. It is only there when the weapon in hand has somewhere to reach. |

The view asks the same code as the game where every bone is, so what it shows is what
the game shows.

**To line a weapon up with a hand:**

1. Open the character's model. Pick `right hand` under **Move marker**, or click the
   marker in the view.
2. Drag the handles. **Move** slides the marker and **Turn** turns it. The weapon follows.
3. Or type into the marker's `position` and `rotation` on the left. The view follows that
   too.
4. Hold the clip on different frames, and try other clips, to see that it suits them all.
5. Save. Until then nothing is written, and Ctrl+Z takes back a whole drag.

To change where one weapon is held and leave the rest alone, open the weapon's model
and pick its `grip`. The view shows it in the hand of whoever carries it. The handles
are then on the weapon itself: drag it to where it should sit, and its `grip` is worked
out from that.

**To change where a spare weapon sits:**

- For every weapon that stows there, open the character's model and move its `back` or
  `hip` marker. Set **In hand** and **Stowed** to see the weapon you mean.
- For one weapon only, open that weapon's model. It is shown twice, in the hand and
  stowed. Pick its `stow` marker and the handles go on the stowed one.
- To stow a weapon somewhere else, change `stow_marker` on the `weapon` tag.

Only the open tag's markers can be moved, because that is the tag the changes go to.
What the view remembers, such as the clip and the camera, lasts until Lifeworker is
closed and is never written to a tag.

## Working in Blender

When a clip or a bone is wrong, the fix is in Blender. **Open in Blender**, above the
view, takes you there and back:

1. Press it. Blender opens on the character, on the clip and frame that were showing, in
   pose mode. The weapon is in its hand and the spare is stowed, exactly where the
   engine draws them.
2. Change what needs changing.
3. Save, with Ctrl+S.
4. Lifeworker's view shows the change within a second or two. So does Builder, if a
   level is running.

Nothing is exported or imported by hand.

**The working file.** A character's `.blend` sits beside its source file and has the same
name: `trooper.blend` beside `trooper.glb`. If there is none, Blender makes one from the
glTF file the first time. To use a `.blend` of your own, with its rig controls, put a
copy there first. Saving it writes the glTF file, which is what the engine imports.

**What is added to the scene.**

- *Ring Engine helpers:* the weapons. They ride on their bones, cannot be selected, and
  are never written to the glTF file. They are made again each time the button is pressed.
- *Ring Engine markers:* an empty for each marker, named with a `#`. Move one and save,
  and the marker moves in the engine. A marker you had lined up in Lifeworker is put
  where Lifeworker has it. One that follows the source file is left where the scene has it.

**What is written back** is everything that would be rendered: the character, its
skeleton, its markers and every clip. Anything hidden from rendering stays behind.

**Things to know.**

- The first time Blender writes over a source file, the file as it was is kept beside it
  with `.bak` on the end.
- Blender puts the clips in order of name. Slots, and the frames on which feet come down,
  are found again by each clip's name, so nothing is lost. Renaming a clip in Blender is
  the same as renaming its file.
- A clip is written at the scene's frame rate. A working file made from glTF is set to
  the rate of the clip that was showing.
- This needs the model and its clips in one file. A character whose clips come from a
  folder of files opens without them, and Lifeworker says so. To put them in one file,
  run `scripts/to-gltf.py` with `--clips` and the folder, then import the model and the
  clips from the result. The top of that script shows how.
- In a working file made from glTF, bones are drawn as thin sticks over the mesh. Blender
  would otherwise draw each as a ball.
- Lifeworker has to be open for a save to be taken in. With it closed, press **Import
  again** on the model and the animation graph next time, or use Tool.
- Blender is looked for in its usual place. To use another, set `RING_BLENDER` to its
  program before starting Lifeworker. With no Blender, the button is greyed out and
  nothing else is affected.

The script that does this is `scripts/open-in-blender.py`. It is run by the button, not
by hand.

## First person

What the player sees of themselves is a pair of arms holding the weapon, as in Halo.

**The tags.**

| Tag | Field | Meaning |
|---|---|---|
| `biped` | `first_person_hands` | The arms seen when this biped is played. A `model`. |
| `weapon` | `first_person_animations` | An `animation_graph`: the arms' clips for this weapon. |
| `weapon` | `first_person_model` | The weapon as its holder sees it. With none, its ordinary model. |

With both of the first two, the arms are drawn holding the weapon. Without either, the
weapon is drawn by itself as it always was, with its kick and dip done in code. The same
happens when a weapon's clips were made for other arms and move none of these arms' bones.

**The arms' model** has the eye at its origin, looking forward. A clip places the
shoulders below that. It has a `right hand` marker, and the weapon's `grip` goes on it,
exactly as in third person.

**The clips** are named as in Halo and fill slots of their own:

| Clip | Plays |
|---|---|
| `first-person idle` | All the time, underneath |
| `first-person moving` | Mixed in with idle, more of it the faster the player runs |
| `first-person fire-1` | Laid over, for each shot |
| `first-person reload-full` | Laid over, stretched to take as long as reloading does |
| `first-person throw-grenade` | Laid over, when a grenade is thrown |
| `first-person ready` | Laid over, when the weapon comes to hand |
| `first-person melee` | Laid over, for a melee. Its length and `key_frame_index` set when the blow lands. Without it, the arms are swung in code |

Only `idle` is needed. Reloading comes before the others, and of the rest whichever
started last is the one that shows. A clip laid over takes only the bones it moves.

**Each weapon's clips are a file of their own,** which holds the arms again so that it
can be opened by itself. A file with one clip names that clip after the file, as always,
unless the clip is already called `first-person` something. Name the file
`first_person.glb` and put it beside the weapon's model, and `Tool import-weapon` brings it
in and hooks it up: see [the sandbox](sandbox.md#a-new-weapon).

**How it is drawn.** After the world, over it, with a near edge of its own, as in Halo:
nothing in the level hides the arms, and a wall does not cut the weapon off. They move
with the view and not a tick behind it. Everyone else sees the player as before.

**None of it is in the simulation.** Which clip plays is worked out from what the weapon
and the biped are already doing. Shots still leave from the same fixed place in front of
the eye, so a pose that holds the weapon somewhere else will show the flash off the barrel.

**In Lifeworker,** a weapon that has such clips, the clips themselves, and the arms' model
all open as the arms holding the weapon. **Through the eye** shows what the player sees.
Untick it to look from outside and to move the `right hand` marker with its handles.

**In Blender,** Open in Blender on any of those opens the weapon's clips with the weapon
in hand and a camera at the eye. The frame of that camera is what the game shows.
Markers are not put in that scene, because they belong to the arms' own file.

**The basic arms** are boxes, made with the two weapons' clips by `scripts/make-arms.cs`,
as the trooper is made. Run it, then import the three files as its first lines say.

## The basic trooper

The repository's own character is made by a script: boxes on sixteen bones, with
forty-four crude clips worked out from sines and a few hand positions. Four of them are
for dying: shot from in front, from behind, in the head, and thrown by a hard blow. Four
more are a flinch and a stagger, each from in front and from behind. Nine are laid over
whatever else it is doing as it throws itself about: `dive-front`, `dive-left` and
`dive-right`, `vault`, `mount`, `hoist-crouch`, `hoist-stand`, `knock` and `leap`. Three
more are a `melee`, and `land-soft` and `land-hard` for coming down. When a melee's blow
lands comes from the weapon's first-person clip, so the trooper's own only shows it. It
is a stand-in, like the weapon sounds, so that a
clone has something that moves. It has three markers:
`right hand`, `back` for the rifle and `hip` for the pistol. Its run has a foot frame for
each foot. One clip, `wave`, is named for no slot: the test room's opening
[cutscene](levels.md) plays it from a script.

```
dotnet run scripts/make-trooper.cs
dotnet run --project src/Tool -- import-model data/objects/characters/trooper/trooper.glb
dotnet run --project src/Tool -- import-animations data/objects/characters/trooper/trooper.glb
```

The model and all its clips are in the one file. The script always writes the same file.

## Bringing a character in

Characters come as glTF or GLB, with the skeleton, the skin and the clips in the file.

```
dotnet run --project src/Tool -- import-model data/objects/characters/trooper/trooper.glb --turn
dotnet run --project src/Tool -- import-animations data/objects/characters/trooper/animations --turn
```

The second reads every glTF file in the folder into one graph. As with Halo's Tool, the
clips in `characters/trooper/animations` make `characters/trooper/trooper.animation_graph`.

- **Names.** A file with one clip gives the clip its name, as in Halo. A clip called
  `stand rifle move-front` goes in that slot by itself.
- **`rename.txt`** in the folder gives clips other names, one `new name = clip` per line,
  as Halo's does. That is how a clip called `aimed_run` gets used for
  `stand rifle move-front`, and how one clip can fill several slots.
- **`--turn`.** Most programs make characters facing +Z, and here forward is -Z. Use it on
  the model and on its clips. The tag remembers, so it is only needed the first time.
- **Frame rate** is worked out from the file. Clips play at their own speed whatever it is.
- **The last frame** should be the same as the first, so that the clip can go round.
- **Standing on the origin.** A character is made with its feet at the origin. Bipeds are
  drawn that way when their model has bones.
- **FBX and .blend** are not read. `scripts/to-gltf.py` converts them with Blender:

```
blender -b --factory-startup --python scripts/to-gltf.py -- character.fbx character.glb
```

- **A weapon in the same file.** A character often comes holding its weapon as a separate
  object. Here a weapon is a model of its own, held at a marker, so take them apart with
  the same script. `--without` leaves an object out, and `--only` keeps one object and
  stands it at the origin with no clips:

```
blender -b --factory-startup --python scripts/to-gltf.py -- character.glb character-only.glb --without "Rifle" --fps 60
blender -b --factory-startup --python scripts/to-gltf.py -- character.glb rifle.glb --only "Rifle"
```

- **`--fps`.** Blender works in whole frames, 24 a second unless told otherwise. When the
  source is a glTF file, give the rate its clips were made at, or they come out a
  little short and coarser.

### A whole character, step by step

Nothing below is code. A second character is a second set of tags.

1. Convert it if it is not glTF, and take any weapon out of the file, as above.
2. Import the model and the clips, with `--turn` if it faces +Z.
3. Add a `rename.txt` beside the clips for any clip whose name is not a slot.
4. Open the model in Lifeworker and add a `right hand` marker on its hand bone. Drag it
   until the weapon sits right. Add `back` and `hip` if it should show a spare weapon.
5. Open the animation graph, pick the run, and mark the frame each foot lands on.
6. Make a `biped` that names the model, the graph, a weapon and the footstep effect, with
   the character's own height, radius, eye height and run speed. Its run looks right at
   the speed the clip was made for.
7. Make an `actor_variant` whose `unit` is that biped, and place it in a level.
8. If it is taller or wider than the level's other characters, generate the level's
   pathfinding again.

The test `ACharacterIsOnlyTags_SoAnotherNeedsNoCode` does this for two characters with
different skeletons and runs each through the same level.

## How it works

| Class | Job |
|---|---|
| `BipedSystem.Animate` | Picks the clip for what a biped is doing, each tick |
| `AnimationGraphTag.Find` | Looks up a slot, with the fallbacks above |
| `BipedSystem.PlayOver` | Lays a clip over, when something happens to a biped |
| `BipedSystem.PlayCustom` | Starts a clip that a script named |
| `Poser` | Works out where the bones and markers are from the clips and their times. Front-ends only. |
| `LevelRenderer` | Draws models with bones using MonoGame's skinned effect, and held weapons at the hand |
| `Importer` | Reads skeletons and clips from glTF, in the same bone order for both. `ReadParts` makes a skeleton of a file's rigid parts |

## How this compares with Halo

- Halo's clips can carry the body along, so that feet do not slide. Ours play on the spot
  and the biped moves as it always did. That goes for a clip a script plays too, where
  Halo moves the unit by what the clip does.
- Halo's scripts can also play clips on scenery, and from Halo 2 play one measured from
  another object. Ours play them on bipeds only.
- Halo tells a base clip from an overlay by the file's extension. Ours goes by the slot.
- Halo has clips that take bones over and clips that are added on. Ours that are laid
  over all take bones over, and only aiming is added on.
- Halo's aiming has a pose for each step of yaw as well as pitch. Our bipeds turn their
  whole body to face, so only pitch is looked up.
- Halo has many more slots. Ours has only what our bipeds can already do.
- Halo: Combat Evolved fills the empty slots for a hit when a character is built, and
  Halo 2 looks for a stand-in in a fixed order. Ours uses Halo 2's order, and adds
  steps of its own after it so that one clip for dying is always enough.
- Halo 2 lays a flinch over what is playing and has a stagger take the whole body.
  Ours lays both over, and leaves it to the clip which bones it moves.
- Halo has clips for dying in the air and for landing dead. Ours plays the same clip
  wherever it dies, and the body falls as it plays.
- Halo checks that a model and its clips have the same bones. Ours matches them by name
  and leaves the rest alone.
- Halo's tag editor shows bitmaps and plays sounds, and has no view of a model. Models
  were looked at in the level editor or the game. Lifeworker's view goes past that.
- Halo's footsteps go through a tag that picks an effect by what is underfoot: dirt,
  metal, water. So do ours. Halo's tag has a place for every material. Ours lists the
  ones that differ and has a default for the rest.
- Halo's clips also mark a key frame and a frame for a sound. Ours mark only the feet.
- Halo: Combat Evolved pulls a hand onto the weapon with IK points, and so do we, with
  its two fields. Later games have IK that a clip switches on and off with marked
  frames. Ours lets go while a clip that is laid over has the arm, with nothing to mark.
- Halo's animators worked in their own program with the weapon in the scene, and
  exported by hand. Open in Blender, and saving to come back, go past that.
- Halo has one first-person hands model for the whole game. Ours is named by the biped.
- Halo's first-person weapon shares bones with the hands, so a clip can move the weapon
  apart from the hand and move its parts. Ours is held at a marker, so it goes where the
  right hand goes, unless the arms are given a bone for it and the marker is put there.
- Halo adds its first-person `moving` clip on top of the others. Ours is mixed with idle.
- From its third game, Halo's weapons have first-person clips for each kind of player.
  Ours have one set, so a weapon serves one kind of arms.
