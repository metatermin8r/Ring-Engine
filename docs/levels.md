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
   It is no part of the level's walls: it becomes a [machine](#groups-that-move).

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

## Groups that move

A door or a lift drawn in the level's file is not part of the level here, any more than
in Halo, where a door is a model of its own placed in the level. So the import cuts each
group that moves out and makes it one. For a group called `Door` in
`levels/room/room.glb` it writes:

- `levels/room/door.model`: the group's brushes, made about their middle, with the
  level's own images on them.
- `levels/room/door.device_machine`: a [machine](sandbox.md#doors) with that model,
  solid as a box the group's size.
- A machine called `door` in the scenario, placed where the group was.

**The file says nothing about how a group moves,** so a new one is a door that slides
up by its own height when someone comes near. Change that in Lifeworker, in the
machine's tag: its `travel` for which way it slides and how far, `machine_type` to make
it a platform that carries people, and the rest. Tool says what it made.

**Importing again** brings the group's shape in again: its model and its size. It
keeps everything else that was set by hand, and leaves the machine in the level
wherever it has been moved to. A group that has been renamed in the file is a new
machine, and the old one stays until it is removed in Builder.

A group's name becomes its tag's name and the name scripts use: small letters and
digits, with anything else made an underscore. Whatever is under the group's node goes
with it. The group's pivot is not used: Ptah does not write it yet.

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
scenery never moves. Scenery with `no_shadow` among its flags casts none, and nor does
a biped, a vehicle or a machine with it. Glass lets
through as much light as its `opacity` leaves.

**What casts shadows as it moves.** Characters, vehicles, crates, machines and weapons
lying about. As in Halo, each has a small picture of its own model, taken from where its
light comes from. The picture keeps how far along the light's path each part of the
thing is. Whatever is further along that path is in its shadow: the level's walls and
floors, scenery, characters, vehicles, and the thing itself. The direction is the one
the bake stored for the ground under it, so the shadow leans the way the baked shadows
round it do. It is as dark as the share of the light there that comes from one side:
dark in the sun, faint in the shade.

- A shadow is at full strength for about a body's length past its caster and gone by two
  and a half, so someone who jumps keeps theirs and a ship high up has none.
- Only the things nearest the eye cast one, and shadows fade out between 40 m and 60 m
  away. All the casters share one image, cut into squares: 32 of them if all are small.
  Something that reaches 2 m or more from its middle, such as a vehicle or a walker,
  takes a square of four times the room, so that its shadow is as sharp as a
  soldier's. Up to four things do, and with four there is room for 20 casters in all.
- A level with no baked light is lit the plain way, and its shadows fall from that
  light. Its scenery casts them too, as nothing else would: all but pieces wider than
  24 m, which are the ground.
- **Everything that is drawn takes shadows,** characters included. Someone on a lift,
  in a vehicle or on the deck of a [giant](sandbox.md#giants) has their shadow on it.
  Halo's first game lays shadows only on the level. Later ones lay them on everything,
  as this does.
- **A thing shades itself.** A buggy's roll bar shades its bonnet, a walker's deck its
  legs, a soldier's arm their chest.
- **A shadow falls only on what is behind its caster.** Never on a wall between the
  caster and its light.
- **A shadow stops at the first wall or floor behind its caster.** The level's own, or
  scenery's. It does not go on through a wall onto the floor of the next room, and
  someone on a bridge has their shadow on the bridge and not on the ground under it.
  A second image keeps, for each caster, how far along the light's path that first
  surface is.
- **Where shadows cross, the place is as dark as the darkest of them,** not darker. So
  someone on a deck has their shadow on the deck, and the ground under it has only
  the deck's.
- A surface turned away from the light has none of that light to lose, so no shadow
  shows on it. One turned partly away loses less.
- A weapon in someone's hands is left out of their shadow.
- Glow is not dimmed by a shadow, and nor is the light of a
  [light that moves](#lights-that-move), which is added afterwards.
- A decal that paints over a surface is darkened with the surface.
- Someone camouflaged takes none, and nor do the player's own arms.

What it cannot do:

- **Only what never moves stops a shadow.** One thing that moves does not stop
  another's: a soldier behind a crate has the crate's shadow, and whatever is behind
  them both has both. Where they cross they are no darker than one.
- **A wall thinner than a hand's breadth or so can let a sliver through,** since a
  shadow is let reach a little past the wall's face to be sure of lying on it.
- A big thing's picture is 512 pixels across and a small one's 256. Something very
  big, or very long and thin, still has steps along its shadow's edge up close.
- Up to eight shadows are taken in one drawing of a thing. Past eight, a thing is
  drawn again for the rest, and shadows from different drawings do darken each other.

It is drawn with a shader of our own, `Shadows.fx`. See
[changing a shader](#lights-that-move).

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

## Sky and fog

The level's `sky` tag also says what the sky looks like and how far you can see. Both
are Halo's, under its field names. Neither is anything the game knows about: a level
plays out the same in fog as in clear air.

**The sky that is seen** is the sky's `model`. It is drawn round the camera before
anything else, so everything is in front of it and nothing can be flown up to. It is
drawn as bright as it was made, whatever the sun is doing, and fog never covers it.
With no model the background is one flat color, as it always was.

**Fog** hides what is far away, by fading it to one color.

| Field | What it does |
|---|---|
| `outdoor_fog_color` | What far things fade to. Use the color of the sky's edge, so that far ground runs into the sky |
| `outdoor_fog_start_distance` | Nearer than this there is no fog |
| `outdoor_fog_opaque_distance` | How far away the fog is at its maximum density. 0 for no fog |
| `outdoor_fog_maximum_density` | How much of something is hidden at that distance: 1 for all of it |
| `indoor_fog_...` | The same four, for when the camera is under a roof |

- **Indoors or out goes by what is over the camera.** Halo has one fog for clusters that
  can see the sky and one for those that cannot. A level here has no clusters, so the
  indoor fog is used while something solid is over the camera's head, and the outdoor
  fog otherwise. Going from one to the other, the fog changes over 10 m of the
  camera's movement, so it does not jump at a doorway.
- **Past the opaque distance it is no thicker.** With a `maximum_density` of 0.75, the
  furthest hill is three quarters hidden and no more, as in Halo.
- **It goes by distance from the camera,** in a straight line, whichever way the camera
  looks. So what is at the edge of the picture is as hidden as what is in the middle,
  and turning round does not change how far you can see.
- It is worked out at every pixel, by the engine's own shader for surfaces. A big flat
  floor is fogged as evenly as a small one.
- Fog is over the level, everything in it, shadows, decals and particles. A glow fades
  to nothing in it, and so does the light of a [light that moves](#lights-that-move).
  The player's own arms and weapon are never fogged by the air.

**A sky that moves.** As in Halo, the sky names an `animation_graph`, and its
`animations` say which clip the model plays and how long one time through takes: the
`period`. The clip is stretched to the period, however long it was made, and goes
round again when it is up. It goes by the level's own clock, so a level that is
stopped has a still sky. A sky can have several `animations`. All play at once: each
moves the bones its clip moves, and whatever hangs from them, over the ones before it.

**The flare round the sun.** Each of the sky's `lights` can name a `lens_flare`: the
glare seen round the light when it is in view, and the row of shapes that throws
across the picture as a camera's lens would. The tag is Halo's.

| Field | What it does |
|---|---|
| `reflections` | The shapes. Each has a `position` along the line from the light through the middle of the picture: 0 on the light, 1 in the middle, 2 as far past it |
| `radius`, `brightness` | Each a range, with a `..._scaled_by`. With `none` the first number is used. With `distance_from_center` it is the first with the light in the middle of the picture and the second with it at the edge |
| `tint_color` | A shape's color. It is added to the picture, so black adds nothing |
| `occlusion_radius` | How wide the patch round the light is that must be clear. The more of it the level hides, the fainter the flare |
| `bitmap` | The image every shape is drawn with. With none each is a soft round glow |
| `horizontal_scale`, `vertical_scale` | Stretch the first shape |
| `flags` | `no_occlusion_test`: it shows whatever is in front of the light. `sun`: the light sends beams, as below |

A light's `lens_flare_marker_name` names a marker on the sky's model, and the flare is
then drawn there, so it goes where the model's clip takes it. With a name the model
does not have, it is not drawn, as in Halo. The afternoon sky's flare is on its `sun`
marker.

**The sun's beams** are Halo's "ray of Buddha": the light of the sun itself, smeared
outward across the picture from where the sun is. Only as much of the sun as can be
seen sends any. In a clear sky that is an even glow. With a tower or a branch across
the sun, the glow is broken into shafts between them. With the sun hidden there is
none. As in Halo, the flare's `occlusion_radius` is how big the sun's light is.

- How much of the sun shows is found by casting lines from the camera through a grid of
  places round it, half of them each frame, and eased over a few frames. Halo reads it
  from the picture. So a thin thing between two lines is missed.
- The beams are drawn as far away as anything can be, so whatever stands in front of
  the sky hides them. With `no_occlusion_test` they are drawn over everything.

A flare fades as its light leaves the picture, and comes and goes over a few frames, so
that a post crossing the sun does not make it blink. Halo sizes a reflection in world
units. A light in the sky is at no distance, so ours is a share of the picture's height,
and the occlusion radius is an angle.

**Fog under a plane.** Mist in a hollow, or the murk of a pool, is Halo's `fog` tag: a
`color`, a `maximum_density`, an `opaque_depth` and an `opaque_distance`. The scenario's
`fog_planes` say where: each is a level rectangle with a `fog`, a `position` at the
middle of the fog's top, a `width`, a `length` and a yaw. The fog is under it, however
far down. In Builder, open the *Fog planes* folder, pick a `fog` tag and click the
ground: the plane goes 1.5 m above it, 20 m square.

- **It hides by how far the line of sight runs through it,** as Halo's does. Along the
  level it takes the `opaque_distance` to hide all it can. Straight down or up it takes
  only the `opaque_depth`. On a slant it is the two together.
- **From above, deeper is foggier.** Something `opaque_depth` under the plane is hidden
  by the maximum density, and less is hidden above that, evenly.
- **From inside, further is foggier.** Standing in it, what is near is clear and what
  is across the hollow is pale.
- **From the side it is a bank of mist.** Looking through it low down hides what is
  beyond, the sky included. It fades in from its edges, since a line of sight that has
  only just entered has run through little of it.
- It is worked out at every pixel of everything drawn. Nothing is drawn for the fog
  itself. The two planes nearest the camera are the ones seen. Halo lets a place see one.
- The fog of the air is laid over it, for whatever is far enough off.
- Particles and weather are hidden by it too. Each works it out for itself, a particle
  at a time, from the same numbers.
- How Halo weighs distance against depth on a slant is not written down anywhere we
  may read. Ours measures the line of sight with a different ruler each way and takes
  its length.
- In Halo a fog plane is a face of the level, marked as one. Faces cannot be marked
  here yet, so ours is placed like a trigger volume.
- Halo's fog can also be water, which stops some vehicles. Ours is only drawn.

`tags/sky/afternoon.sky` has all of this: a blue sky that is pale at the horizon, a disc
for the sun with a flare, clouds that go once round in fifteen minutes, and a haze that
starts 15 m away and is solid at 260 m. The room and the yard use it. The yard also has
a low mist, `sky/ground_mist.fog`, in its south-east corner. The model is made by recipe:

    dotnet run scripts/make-sky.cs
    dotnet run --project src/Tool -- import-model data/sky/afternoon.glb
    dotnet run --project src/Tool -- import-animations data/sky/afternoon.glb

The sun's disc is put where the script says, which is where the sky tag's first light
is. Change one and change the other.

| Not here | Why |
|---|---|
| More than one sky in a level | It waits for the portal system. Halo picks a sky by cluster, and a level here has no clusters until it has portals: see [decisions](decisions.md) |
| A flare on a marker in a level | Halo puts them on lights and on markers. Ours go on a light in the sky and on a [light that moves](#lights-that-move) |

## Weather

A level's scenario can name its `weather`: a `weather_particle_system`, which is Halo's
tag. It is rain, snow or anything else that falls or drifts. It is only drawn, round
the camera, and the game knows nothing of it.

| Field of a particle type | What it does |
|---|---|
| `particle_count` | How many there are in each cubic meter of air |
| `fall_speed` | How fast each falls, picked from a range. Negative rises |
| `particle_radius` | How big each is |
| `color_lower_bound`, `color_upper_bound`, `opacity` | Each is a color and a solidness picked from these |
| `fade_in_...distance`, `fade_out_...distance` | None are seen too near the camera or too far from it. The last of the four is how far out they are kept at all |
| `fade_in_...height`, `fade_out_...height` | None are seen below one height in the level or above another |
| `render_mode` | `screen_facing` for a flake. `parallel_to_direction` for a streak, drawn out along its path |
| `sprite_bitmap` | Its image. With none it is a soft round dot |
| `framebuffer_blend_function` | `alpha_blend` for rain and snow, `add` for sparks |

| `acceleration_magnitude`, `acceleration_turning_rate` | For particles that fly on their own, such as insects: how hard each pushes itself about, and how many times a second it turns. Each goes round a loop of its own |

**Wind.** The scenario's `wind_direction` and `wind_magnitude` carry all of it sideways,
steadily, at that many meters a second. In Halo those are set with the weather in the
level's weather palette.

For a wind that gusts and veers, the scenario names a `wind` tag, which is Halo's.
`wind_magnitude` then multiplies its speed, as in Halo, and 0 is taken as 1.

| Field of a wind | What it does |
|---|---|
| `velocity` | It blows between these two speeds, rising and falling in gusts |
| `variation_area_yaw`, `variation_area_pitch` | How far it swings from side to side and up and down, in all |
| `local_variation_weight` | How much each particle goes its own way, as a share of the wind's speed |

- **It stops at whatever is under the open sky.** Weather is not drawn below a roof, or
  below the ground. How high that is over each square meter is found once and kept.
  Only the level and solid scenery count. Halo masks weather with volumes drawn by hand.
- **The same particles follow the camera.** Only a cube of air round the camera has any,
  as in Halo. One that leaves by a side comes back in by the other.
- A system's kinds share room for 2,048 particles. Halo's share 512.
- In [fog](#sky-and-fog) weather fades as everything else does.

**One weather to a level.** In Halo each cluster picks its weather, so it can rain in a
courtyard and not in the next. Choosing by cluster
[waits for the portal system](decisions.md), as more than one sky does.

The repository has `sky/snow.weather_particle_system` and
`sky/rain.weather_particle_system`. The walker level has the snow, with a light wind.

| Not here | Why |
|---|---|
| Halo's `point_physics` tag for how a particle falls | Ours has a `fall_speed`, which says the same in one number |
| A wind's `local_variation_rate` and `damping` | How long a gust lasts and how often the wind swings are fixed here |
| The sound of rain | Halo's weather has no sound. It comes from a cluster's background sound |

## Lights that move

A level's own light is baked. A `light` tag is for everything else: a flashlight's
beam, a lamp, the flash of a shot. The tag is Halo's.

| Field | What it does |
|---|---|
| `radius` | How far it reaches. It is brightest at the light and gone at this distance |
| `color`, `intensity` | Its color, and how strong. At 1, a surface right at the light and facing it shows its own colors as they are |
| `falloff_angle`, `cutoff_angle` | For a spot: full inside the first angle from the way it points, none outside the second. 180 for a light that shines every way |
| `duration` | For a light an effect makes: how long it lasts, fading evenly. 0 lasts as long as the effect |
| `gel_map` | For a spot: an image its light shines through, spread across the beam with its edge where the light ends. White lets all of it through, black none |
| `lens_flare` | The flare seen round the light itself: the same tag a [sky's light](#sky-and-fog) names |
| `flags` | `dont_light_own_object`: it does not light the thing it is on, as a flashlight does not light its holder. `shadow_casting`: what is in its way stops its light |

**A pattern in the beam.** Halo wraps its image all the way round a light, as a cube.
Ours is one flat image, so only a spot of 85° or less has one. Its top is the light's
own top: a flashlight's is upward as its holder looks. The trooper's flashlight has a
hot middle and a ring, made by `scripts/make-gel.cs`.

**A flare on a light** is drawn where the light is, over everything, when nothing is in
the way. A spot's shows only from where its light reaches, so a flashlight glares when
it points at you and not from behind. One on a fading light fades with it. Beyond the
light's radius its shapes shrink, by how much further off the camera is. The trooper's
flashlight and the explosion have one.

Three things have one:

- **An effect** names a `light`, given off where the effect appears. The game's shots
  flash and its explosion glows.
- **A biped** names its `flashlight`: a spot from its eyes along the way it looks, while
  its [flashlight](sandbox.md) is on. Halo fixes that light to the unit's model.
- **Scenery, a vehicle or a machine** has `attachments`, as Halo's objects do. Each is a
  light and the name of a marker on the model: the light is at the marker and points
  the way the marker's top does. With no marker it is at the object's middle. A
  machine's are lit only while it has power, so a switch, a device group or
  `device_set_power` turns them on and off. That is what a lamp is: scenery or a
  machine with a light on it.

**How they are drawn.** Everything is drawn first as it always was. Then whatever a
light reaches is drawn again with a shader of our own, which adds that light. So a
level with no lights about looks and costs as it did.

- The 24 lights nearest the camera are drawn, and up to four fall on any one thing.
  The level is lit a piece at a time, so each piece has the four nearest it.
- **A light casts no shadow unless it is flagged `shadow_casting`.** Without the flag
  it shines through a wall onto whatever is within its radius and faces it, so keep
  such radii small indoors. The flag is Halo 3's, and as there it is for a spot: here
  one of 85° or less. A light that shines every way cannot have it.
- **A light that casts shadows is stopped by the level, its scenery and whatever moves:**
  characters, vehicles, crates, machines and weapons lying about. Glass lets it
  through. If it does not light the thing it is on, that thing does not stop it
  either, so a flashlight is not blocked by its holder. A weapon in someone's hands
  stops no light, as it casts no shadow from the sun.
- Only the four such lights nearest the camera are drawn that way. Any more shine
  through things, as an unflagged light does. Each costs a drawing of what it sees.
  The trooper's flashlight is one.
- **The player's own arms and weapon** take the lights within 1.5 m of the eyes: the
  flash of a shot, an explosion, someone else's flashlight. Not the player's own
  flashlight, which does not light its holder.
- **Breakable glass** is lit from either side, as faintly as it is see-through.
- **Decals** that paint over a surface are lit as the surface is. See
  [decals](sandbox.md).
- Lights are only drawn. Nobody in the game sees better or worse by one.

**The engine's shaders.** They are in `src/Engine.Core/Shaders`:

| File | What it draws |
|---|---|
| `Surface.fx` | Every surface: the level's, with its baked light, and everything in it. It stands where three of MonoGame's own effects stood, and adds fog as Halo has it |
| `Shadows.fx` | The shadows of things that move |
| `Lights.fx` | The light of lights that move |
| `Beams.fx` | The sun's beams |
| `Fog.fxh` | The fog rules, which the other three share, so that a surface, the light on it and the shadow on it are hidden alike |

Beside each `.fx` file is the `.mgfxo` file that MonoGame's effect compiler makes from
it. Both are kept in the repository, and the compiled one is built into the engine, so
nobody needs the compiler but whoever changes a shader. After changing one:

    powershell -File scripts/make-shaders.ps1

## What is left out of the picture

Whatever is wholly outside what the camera sees is not drawn. The picture is the same
as if everything were: this only saves the work.

- **Objects** are judged by a ball round each, a little bigger than it measures, so that
  an arm a clip has thrown out is never cut off at the edge of the picture.
- **The level** is sorted into pieces when it is first drawn, by which 16 m cell of a
  grid each triangle's middle is in. A piece is left out when its box is out of view.
  Halo divides a cluster into subclusters, each a box and a list of surfaces, for the
  same reason.
- **Decals** are judged one by one, by a ball round each.
- Something left out still casts its shadow into the picture.
- **Effects** are judged by how far their particles can get from where they appeared,
  weather one particle at a time.
- The sky is always drawn.

This is not Halo's visibility, which goes by portals: what is behind a wall but in
front of the camera is still drawn here. That
[waits for the portal system](decisions.md).

## When the file changes

Export it again and run `import-level` again. If Builder is open on the level, it sees
the new tag within a second and starts the level again, with you standing where you were.
Builder does not watch the `.glb` file itself yet. A level that had baked light has it
baked again by the import, at draft quality, since the old light was for the old walls.
Run `generate-lighting` with `final` when the level is as you want it.

## The test room

`levels/room/room.scenario` is a room 16 m square with a doorway and a door in it, a
porch, a pillar, a low wall, a platform and a ramp, with two squads to fight in it. Its geometry is made by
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
- **Portals.**
- A crate or a weapon has no flag to stop it casting a shadow, as Halo's have: neither
  has any flags yet.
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
  from the light. So does ours, and like Halo's it compares depths.
