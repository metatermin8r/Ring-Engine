# Level geometry

A level's walls and floors are made in a level editor, such as Ptah or Blender, exported
as glTF, and brought in by Tool. Halo's Tool does the same with its `structure` verb, from
a model file. Everything placed in a level, such as crates and squads, is still placed in
[Builder](builder.md).

## Bringing a level in

```
dotnet run --project src/Tool -- import-level data/levels/yard/yard.glb
```

One command does all of it:

- A `structure` tag, `levels/yard/yard.structure`: what the level collides as.
- A `model` tag beside it: what the level looks like, with a bitmap for each image.
- The level itself, `levels/yard/yard.scenario`, if there is none. A level that exists
  keeps everything in it.
- The level's pathfinding, so that the two never disagree.

To give the geometry to a level of another name, add it: `import-level yard.glb
levels/other.scenario`. Importing again keeps what was set by hand, such as a material's
bitmap, as every import does.

Then open the level in Builder and give it a player, a place to start, and whoever
fights there.

## What the file needs

1. One `.glb` file with its images inside, or a `.gltf` file.
2. Triangles in meters with Y up, which is what glTF and Blender already use.
3. Material names as they are in the editor. Nothing is tidied.
4. **One mesh for each solid piece:** each brush, or each part left when one is cut.
   Pathfinding needs to know which triangles make one solid. See below.
5. A group that moves, such as a door, marked with the extra property `"static": false`.
   It is left out, with a warning that names it. Doors and lifts are
   [machines](sandbox.md), placed in Builder.

A file from Blender works as long as it has the first three. A mesh that is not one
closed solid, such as a whole room modelled in one piece, is handled too.

Triangles with no area are left out. Corners in the same place are joined.

## What the level does with it

- **It is drawn** as any model is.
- **Bipeds, crates and dropped weapons stand on it** and are stopped by it. It is one
  fixed body in the physics, made before anything placed in the level, and one more for
  each piece that can break.
- **Shots, sight and explosions are stopped by it.** These are tested with our own code
  against its triangles, sorted into a grid when the level loads, and not by the physics
  library, so that two equally near surfaces always give the same answer: the level
  before any object, and the earlier triangle before the later.
- **Only the front of a face counts,** as in Halo. A wall is a shell and not a solid
  block, so something that did get inside one can come out, and is not held in.
- **Characters find their way round it.** The pathfinding bakes it with the scenery.
- **It is not an object.** It cannot be picked or moved, and a hit on it names no
  object. All that changes while a level runs is which of its glass has broken, and
  that is one bit a piece in the state block. See [Glass](#glass).

## Glass

A piece of the level breaks if its material is marked for it. Open the level's model in
Lifeworker, such as `levels/room/room.model`, and on the material set:

| Field | Does |
|---|---|
| `breakable` | Pieces covered in it break when hit hard enough |
| `see_through` | Characters see through it, though it stops them and their shots |
| `opacity` | How solid a breakable piece looks. It is drawn in the material's `color` alone, with no image |

Importing the level again keeps these. Each mesh in the file is one piece, so make each
pane its own brush. A level can have 256 breakable pieces; any more stay solid. Where
characters can walk is worked out with the glass in place and does not change when it
breaks. How hard a hit it takes is `breakable_surface_vitality` in `globals`, and
`breakable_surface_effect` appears where a piece breaks: shards and a crash, in the
repository's own. Builder draws a box round each piece that can break.

## Pathfinding and solid pieces

The library that bakes pathfinding sees only surfaces, and would let people stand inside
a wall. So each piece is filled in:

- **A piece that bulges outwards everywhere,** as every brush does, is solid from its
  bottom to its top.
- **Any other piece,** such as a sculpted brush or a room made as one mesh, is solid
  between each face that looks down and the next face above it that looks up. That is
  the inside of a closed shape. A floor with nothing under it stays a plain surface.

This is why a level editor should keep its pieces apart when it exports. Filled as one
shape, a room would be solid rock.

## Light

A level's light is worked out once and kept in an image laid over its walls and floors: a
lightmap, as in Halo. Bake it after the level is imported:

    dotnet run --project src/Tool -c Release -- generate-lighting levels/room/room.scenario final

Leave off `final` for a quick, coarser bake while a level is being built. In Builder it
is **Scenario > Generate Lighting**, and **Generate Lighting, Final**. The result is a
`lightmap` tag beside the level's `structure`. Nothing has to be saved afterwards.

**The light comes from the level's sky.** A `sky` tag is named by the scenario's `sky`
field, and holds what Halo's sky tag holds for lighting:

| Field | What it does |
|---|---|
| `lights` | The sun, and any other light in the sky. Each has a color, a power, which way it lies (`yaw`, from north, turning left), how high it stands (`pitch`) and how wide it looks (`diameter`). A wider light gives softer shadows |
| `outdoor_ambient_color`, `outdoor_ambient_power` | The glow of the sky itself. A spot gets as much of it as it can see of the sky, so it fills in shadows out of doors and fades away under a roof |
| `indoor_ambient_color`, `indoor_ambient_power` | Light that reaches everywhere. It sets how dark the darkest corner is |

A power of 1 lights a surface that faces the sun squarely to its own colors. A level with
no sky is baked with a plain daylight, and Tool says so. `tags/sky/afternoon.sky` is the
test room's.

**What else gives light.** A material of the level's model that glows gives off light in
the bake if its `emitted_light_power` is more than 0, in its emission color. That is how
a room with no sky is lit: by its lamps. Light that lands on a surface lights the
surfaces round it in turn, tinted by its color, once in a draft bake and twice in a final
one.

**What casts shadows in the bake.** The level's walls and floors, and its scenery, since
scenery never moves. Scenery with `no_shadow` among its flags casts none. Glass lets
through as much light as its `opacity` leaves.

**What casts shadows as it moves.** Characters, vehicles, crates, machines and weapons
lying about. As in Halo, each shadow is the outline of the thing's own model, seen from
where its light comes from, laid over whatever is behind it: the level's walls and
floors, its scenery, and machines, vehicles and crates wherever they have got to. The
direction is the one the bake stored for the ground under it, so the shadow leans the way
the baked shadows round it do. It is as dark as the share of the light there that comes
from one side: dark in the sun, faint in the shade.

- A shadow is at full strength for about a body's length past its caster and gone by two
  and a half, so someone who jumps keeps theirs and a ship high up has none.
- Only the 32 things nearest the eye cast one, and shadows fade out between 40 m and 60 m
  away.
- A level with no baked light is lit the plain way, and its shadows fall from that
  light. Its scenery casts them too, as nothing else would: all but pieces wider than
  24 m, which are the ground.
- Someone on a lift, in a vehicle or on the deck of a [giant](sandbox.md#giants) has
  their shadow on it, and it stays put under them as the thing moves and turns. Each
  part of a machine or vehicle takes shadows where its bone has carried it: a door's
  leaf, a ship's hatch, a walker's leg. Halo's first game lays shadows only on the
  level; later ones lay them on everything, as this does.
- Nothing takes its own shadow, so a walker's legs do not shade its deck. Characters
  take none at all, and neither do weapons. Only the 24 moving things nearest a shadow
  take one in a frame.
- A weapon in someone's hands is left out of their shadow.
- No depths are compared, so a shadow lies on every surface behind its caster within
  its reach. It can show on a wall that stands between its caster and the light. And
  someone on a deck has their shadow on the deck and again on the ground under it,
  inside the deck's own.

**What moves is lit to match.** The bake keeps, beside the light at each spot, which way
most of it came from. In a level with baked light, characters and objects are lit by the
light on the ground under them, from that side: someone who walks into a wall's shadow
goes dark, and someone under a lamp is lit from above. Over no ground at all they are lit
by the sky. A level with no sky and no baked light is lit the plain way it always was.

**How fine it is.** A final bake is 16 pixels to the meter and a draft 8. A material of
the level's model can ask for less with its `lightmap_detail`: `high` is all of that,
`medium` half, `low` a quarter and `lowest` an eighth. Lower it on what is far off or
never looked at, and there is more room for the rest.

**How the image is shared out.** Triangles that touch and lie in one plane share a patch
of the image, with no seam between them. So do triangles that are nearly in one plane,
such as rolling ground or the side of something round: each may lean up to 20° from the
one beside it and 35° from the first of its patch. A sharper fold is an edge and gets a
seam.

**A big level** gets up to four images, 2,048 pixels square in a final bake and 1,024 in
a draft. If that is still not room enough, the whole bake is made coarser until it fits,
and Tool says what it came to. One face cannot be split between images, so a single
flat floor wider than 128 m is baked coarser too. The same level and sky always bake to
the same images.

## When the file changes

Export it again and run `import-level` again. If Builder is open on the level, it sees
the new tag within a second and starts the level again, with you standing where you were.
Builder does not watch the `.glb` file itself yet. A level that had baked light has it
baked again by the import, at draft quality, since the old light was for the old walls.
Run `generate-lighting` with `final` when the level is as you want it.

## The test room

`levels/room/room.scenario` is a room 16 m square with a doorway, a porch, a pillar, a
low wall, a platform and a ramp, with two squads to fight in it. Its geometry is made by
a script, as the trooper is, and stands in for a level from a real editor:

```
dotnet run scripts/make-room.cs
dotnet run --project src/Tool -- import-level data/levels/room/room.glb
dotnet run --project src/Builder -- levels/room/room.scenario
```

It has its own determinism check, beside the demo's.

Its script, `data/levels/room/room.rsc`, shows [trigger volumes, flags and
lists](ringscript.md): crossing the middle of the room brings two more enemies to the
porch, reaching the porch makes a crate appear there, and `(back_to_start)` in the
console puts you back where you began. It saves a [checkpoint](simulation.md) as it
starts, and another on the porch once nobody is after you. What it puts on the screen,
an objective at each step and a marker on the crate, is in `room.messages` beside it.

It opens with a short [cutscene](ringscript.md): the screen fades in on a view across
the room, a title comes up, the camera comes round to the player and their two friends,
who wave, and it cuts to behind the player before handing back to them. Everyone is
told to stand still until it is over. Its camera points are `intro_wide`,
`intro_friends` and `intro_player`, its title is in `room.titles`, and the wave is a
clip of the trooper's that only a script plays.

After it, the two friends [follow](encounters.md) the player. Their encounter has a squad
for the back of the room, one for the far half and one for the porch, each with its own
group of firing positions, and they move from one to the next as the player goes.

It has two [conversations](encounters.md#conversations). In `ready`, one friend says they
will follow and the other agrees, both looking at the player. In `well_done`, a voice on
the radio speaks when the porch is reached, and the script waits for it. Their voices are
made on each computer: see [sound](sound.md).

## What comes after a level

A scenario's `next_level` is the tag path of the level that follows it, such as
`levels/yard.scenario`. When a script calls `game_won`, Game shows that the level is
complete and then starts that one. It is a path and not a reference, so that opening a
level does not load every level after it. The test room names the yard: reaching the
crate on the porch wins it. Played in Builder, the next level is opened for editing.

## Names given while the level runs

A scenario's `object_names` are names that belong to nothing placed. One is given to
something while the level runs, and a script then uses it like any other name. So far a
conversation gives them: a participant's `set_new_name` names whoever was picked. In the
test room the friend who speaks first becomes `spokesman`, and `(spokesman_here)` brings
them back to the start. Halo
keeps every object's name in such a list. A level has up to 32, and who has each is in
the state block.

## The yard

`levels/yard.scenario` is open ground to [drive](vehicles.md) on: a floor 60 m square, a
ramp to jump from, a row of pillars to weave through, three walls and a buggy beside
where the player starts. It is made of the test shapes and has no walls and floors of
its own. It has its own determinism check too.

Its script, `data/levels/yard.rsc`, opens the buggy to the player's two friends, who ride
along once the player is driving, one of them at its gun. It sends two more troopers to
a second buggy, one to drive it round the yard by their squad's move positions and one
to its gun. Once the player is driving, it places three raiders on the platform. It
starts the yard's music, which `(quiet)` in the console stops.

In the far corner is a [dropship](vehicles.md#flying) to fly, and `(wake drop)` in the
console has a pilot fly it in with four troopers and let them out.

Behind where the player starts is a walled pen. Its gate and the switch on either side
of it share the device group `gate`: E at a switch opens and shuts it. The gate's tag,
`objects/machines/gate/gate.device_machine`, is the door with `pathfinding_obstacle` and
`but_not_when_open` set, so nobody plans a way through it while it is shut, and a friend
who has to get in [goes to the switch first](navigation.md#gates-that-a-switch-opens). Along from the gate is a lift up to a
lookout, with a switch at its corner and another at the top, on the group `lift`. Stand
on the lift to use the switch. Its tag sends it back down four seconds after it gets to
the top. The player's two friends keep up with the player, by firing positions around
the start and on the lookout: so they come up by the lift when the player is on the
lookout, and press its switches themselves. `(up)`, `(down)` and `(pen)` in the
console send one of them up, down or into the pen. They stop the friends keeping up
first, and `(follow)` starts that again. Type them once the level is running: before
that, the level's own script has yet to run and will undo them.

By the start are two [decals placed by hand](sandbox.md#decals): a yellow paint mark
and an old scorch. `(bang)` in the console makes the explosion effect a little way
ahead, by `effect_new`, which leaves a scorch of its own and hurts nobody.

## The walker

`levels/walker.scenario` is a floor with a [giant](sandbox.md#giants) on it: a machine
six meters wide and nine long that walks on four legs. You start on its deck with two
friends. After two seconds it sets off: 24 m ahead, a quarter turn to its right, and
14 m on, in a minute and a quarter. Then it rests for five seconds and walks ten meters
further by its second clip. Six enemies wait on the ground along the way, two of them
with the [seeker](sandbox.md), whose bolts curve up at the deck, and your friends fight
them from the deck.

Each leg is a thigh, a shin and a foot. Shoot a leg out, or type `(device_buckle
walker)`, and it kneels with its legs folding in under it.

Its model and its walk are made by `scripts/make-walker.cs`. Its tag is
`objects/machines/walker/walker.device_machine`, and its script is
`data/levels/walker.rsc`. It has its own determinism check.

## Not yet

- **Marking a face** as drawn but not solid, invisible or stopping only the player.
  Apart from glass, every face is drawn and stops everything. See
  `docs/open-questions.md`.
- **Groups that move.** They are left out of the import.
- **Portals, fog and weather.**
- **Shadows on characters,** a thing's shadow on itself, and a flag on an object to stop
  it casting one, as Halo has.
- **Surfaces that slow or slide anyone on foot.** What a surface is made of changes how
  a [vehicle](vehicles.md#how-it-moves) drives on it, and a script makes ground that
  [hurts](ringscript.md#objects-lists-volumes-and-flags). Halo has no rule for walking
  on ice or sand, so there is none here.

## How this compares with Halo

- Halo's tag is `scenario_structure_bsp`, and a level can have several, loaded one at a
  time. Ours is `structure`, one to a level: it is plain triangles and not a BSP, and we
  do not load a level in parts.
- Halo's Tool makes the level if there is none, and so does ours.
- Halo's one tag holds what is drawn, the collision, and the surfaces AI walk on. Ours
  keeps what is drawn in an ordinary model, and pathfinding in the `navmesh` tag.
- Halo marks special faces with symbols at the end of material names. Ours has none yet.
- Halo's Tool bakes light with its `lightmaps` verb, by radiosity, into a bitmap of several
  pages, and takes a quality and a threshold to stop at. Ours is `generate-lighting`,
  takes `draft` or `final`, traces lines from each pixel, and makes up to four images in
  a `lightmap` tag of its own. Halo's sky has an ambient light for clusters that see the sky
  and one for those that do not. We have no clusters, so each spot gets the outdoor light
  by how much sky it can see.
- Halo's shaders have a detail level of high, medium, low or turd for the baked light on
  them. Ours is the material's `lightmap_detail`, with the last called `lowest`.
- Halo lights an object by the lightmap under it and by the direction its light came
  from, which it stores at each corner of the level. Ours does the same, and stores the
  direction at each pixel, since our floors are a few big triangles with corners far apart.
- Halo casts an object's shadow along that direction, as a picture of its model taken
  from the light. So does ours. Halo's compares depths, so its shadows stop at the first
  surface. Ours is laid on every surface in a box behind the caster.
