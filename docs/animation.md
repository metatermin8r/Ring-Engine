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
clip laid over them. The renderer turns those into bone positions when it draws.

So a replay, a checkpoint and a rewind show exactly the poses that were seen, and none of
the bone arithmetic can change how a level plays out.

## The tags

| Tag | What it holds |
|---|---|
| `model` | Besides its shape: `nodes`, the bones, each after its parent, and which bones move each vertex. A model with no nodes is rigid, as before. Also `markers`: named places on it. |
| `animation_graph` | Every clip a character has, and which clip goes in which slot. Halo calls this `model_animations`. |
| `biped` | Names its `animation_graph`. With none, its model is drawn stiff. |
| `weapon` | Has a `label`, such as `rifle`, that picks which set of a character's clips goes with it. |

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

## The three layers

The layers are fixed, as in Halo, and the same for every character:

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
aim-still`. A clip that is laid over should only have keys on the bones it is about.

## Markers, and the weapon in the hand

A marker is a named place on a model that moves with one of its bones. In a source file
it is a node whose name starts with `#`, as in Halo.

A held weapon is drawn with its `grip` marker on its owner's `right hand` marker: moved
there, and turned the same way. A weapon with no `grip` is held by its middle. A
character with no `right hand`, or no bones, has its weapon drawn where it always was, at
a fixed place in front of it.

**To line a weapon up,** open the character's model in Lifeworker and change the
`position` and `rotation` of its `right hand` marker, or the weapon's `grip`. A marker can
also be added there by hand, for a model that came without one. Importing again keeps
the markers a tag already has, and only adds new ones from the file.

This is only for looks. Shots still leave from in front of the eye, and the simulation
never asks where a hand is.

## The basic trooper

The repository's own character is made by a script: boxes on sixteen bones, with ten
crude clips worked out from sines and a few hand positions. It is a stand-in, like the
weapon sounds, so that a clone has something that moves.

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

## How it works

| Class | Job |
|---|---|
| `BipedSystem.Animate` | Picks the clip for what a biped is doing, each tick |
| `AnimationGraphTag.Find` | Looks up a slot, with the fallbacks above |
| `BipedSystem.PlayOver` | Lays a clip over, when something happens to a biped |
| `Poser` | Works out where the bones and markers are from the clips and their times. Front-ends only. |
| `LevelRenderer` | Draws models with bones using MonoGame's skinned effect, and held weapons at the hand |
| `Importer` | Reads skeletons and clips from glTF, in the same bone order for both |

## How this compares with Halo

- Halo's clips can carry the body along, so that feet do not slide. Ours play on the spot
  and the biped moves as it always did.
- Halo tells a base clip from an overlay by the file's extension. Ours goes by the slot.
- Halo has clips that take bones over and clips that are added on. Ours that are laid
  over all take bones over, and only aiming is added on.
- Halo's aiming has a pose for each step of yaw as well as pitch. Our bipeds turn their
  whole body to face, so only pitch is looked up.
- Halo has many more slots. Ours has only what our bipeds can already do.
- Halo checks that a model and its clips have the same bones. Ours matches them by name
  and leaves the rest alone.
