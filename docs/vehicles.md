# Vehicles

A vehicle is something to get into, drive and fight from. There are two kinds so far: a
buggy on four wheels with a gun on the back, and a [dropship](#flying) that flies, carries
a squad in its bay and lets them out down its ramp. The player drives and flies both, and
so do actors. The model follows Halo: Combat Evolved:
a vehicle is a set of mass points on springs, and nothing else holds it up. The numbers
and the buggy are our own.

Try it:

```
dotnet run --project src/Builder -c Release -- levels/yard.scenario
```

Press Tab to play, walk up to the buggy and press E. W and S drive and reverse, the mouse
steers, Space brakes and E gets out. Once you are driving, your two friends get in, one at
the gun and one beside you, and raiders turn up on the platform across the yard. Two more
troopers take a second buggy round the yard, one driving and one at its gun. To work the
gun yourself, walk round to the back of the buggy and press E there.

## The tag

A `vehicle` tag has a body, how it drives, the mass points it rests on, its seats and
its weapon.

| Field | Meaning |
|---|---|
| `model`, `size`, `color` | What it looks like, and the box that stops shots and people |
| `mass`, `center_of_mass`, `moment_scale` | How heavy it is, where its weight sits, and how hard it is to spin. A low center is hard to tip over |
| `maximum_forward_speed`, `maximum_reverse_speed` | Top speed each way |
| `speed_acceleration`, `speed_deceleration` | How quickly the engine gets it there, and how quickly it slows with nothing asked. Braking is three times that |
| `maximum_turn`, `turn_rate` | How far its wheels turn, and how fast they get there |
| `ground_friction` | The most grip a mass point has, as a share of the weight on it |
| `ground_depth`, `ground_damp_fraction` | How far a spring reaches below its mass point, and how quickly it settles. At rest it sits half way in |
| `ground_normal_limits` | How steep the ground can be before its wheels only spin |
| `air_friction`, `gravity_scale` | How much the air slows it, and how hard gravity pulls |
| `collision_damage` | Its own rules for [running into people](#running-into-people). With none, the ones the globals name |
| `suspension_effect`, `crash_effect`, `material_effects`, `engine_sound` | [What it makes besides its way](#what-is-heard-and-thrown-up) |
| `ai_destination_radius` | An actor driving it counts as there once it is this near where it was going |
| `ai_deceleration_distance` | How far from there an actor starts to slow down |
| `ai_throttle` | The least and the most an actor opens the throttle, from 0 to 1 |

**A mass point** is a ball the vehicle rests on. Each has a `position`, a `radius`, a
`relative_mass` and:

| Field | Meaning |
|---|---|
| `flags` | `powered`: the engine turns it. `front_turning`: it steers. `rear_turning`: it steers the other way, which tightens the turn |
| `friction_type` | `forward` for a wheel, which rolls freely and grips sideways. `point` for a skid, which grips the same every way |
| `friction_parallel_scale`, `friction_perpendicular_scale` | How much of the ground's grip it has along the way it rolls, and across it |

Give a vehicle points on its roof as well as its wheels, or it will sink into the ground
when it lands upside down. The buggy has two, as skids.

**A seat** has a `label`, a `type` (`driver`, `gunner` or `passenger`), a `position` for
the middle of whoever sits there, an `entry_distance`, and:

| Field | Meaning |
|---|---|
| `flags` | `allows_weapons`: whoever sits here can fire and reload the weapon in their hands. `fixed_in_place`: a gunner's seat that stays where it is while the weapon turns, for a gun worked from inside. `gunner`, on a driver's seat: the driver works the vehicle's weapon too, which follows where they look within the seat's limits. Halo's seats can be both. An actor that drives one fires only while the weapon bears on its enemy, since its eyes stay on the road |
| `yaw_rate`, `pitch_rate` | For a gunner's seat: how fast the vehicle's weapon turns to where its gunner looks. 0 for at once |
| `pitch_range` | How far down and up it can point |
| `yaw_minimum`, `yaw_maximum` | How far it can turn to the right and to the left. Both 0 for all the way round |

**A weapon** in the `weapons` list is a `weapon` tag and a `position`: where it turns
about, and where its shots start. There can be one. It is an ordinary weapon tag, so
what it fires, how fast and how accurately are set as for a rifle. A `magazine` of 0
makes a weapon that needs no ammunition and never runs out or reloads, which is how
Halo's vehicle guns are. Its `actor_firing_parameters` names a rank, and an actor at the
gun fires as that rank does and not as its own: how long its bursts are, how far it can
shoot and how well.

These are part of the level, like weapons, and not art. Where a rider sits and where the
wheels are come from this tag and never from the model.

## How it moves

Every tick, for each mass point:

1. A line is cast straight down from it. If the ground is within its radius and the
   ground depth, a spring pushes it up, harder the deeper it has sunk, and damped.
2. It grips sideways: enough to stop it sliding, up to what the ground gives.
3. Along the way it rolls, the engine pushes it towards the speed the driver asks for,
   or the brakes hold it. With nobody driving it slows at `speed_deceleration`, so a
   parked vehicle stays put on a slope.

**What the ground is made of matters,** as in Halo. The level's `globals` can give a
[material](sandbox.md#materials) five scales, with Halo's names, that act on any vehicle
whose mass point is over it:

| In `materials` of the globals | What it scales |
|---|---|
| `ground_friction_scale` | The vehicle's `ground_friction`: how much grip its wheels have to push, steer and stop with |
| `ground_depth_scale` | Its `ground_depth`: more makes its springs softer, so it sits lower and wallows |
| `ground_damp_fraction_scale` | Its `ground_damp_fraction`: more settles it sooner |
| `ground_friction_normal_k1_scale`, `ground_friction_normal_k0_scale` | The upper and lower of its `ground_normal_limits`: more means it needs flatter ground for its engine to push |

A material with no entry, or an entry that leaves these at 1, holds a vehicle as it
always did. Here ice has a fifth of the grip, so a buggy is slow to get going, slides
wide in a turn and takes four times as far to stop. Sand and snow are soft and grip
less. Each wheel goes by what is under it, so one side on ice pulls the vehicle round.

The yard has a pale slab of ice by the start and a yellow slab of sand across it.

None of this touches anyone on foot: Halo's globals have no such scales for walking.

The forces are added up, and the body is moved once. Nothing is solved, which is how
Halo: Combat Evolved did it. If moving would take a mass point through something solid,
the vehicle loses the speed that took it there and tries again, and if it still cannot
move it stays where it is for that tick.

It steers towards where the driver is looking, as in Halo, and not by a key. Reversing,
the wheels turn the other way so that the nose still comes round the same way.

All of it is worked out from the state block, with no help from the physics library, so a
drive replays exactly. The library only gives the vehicle a body for people and crates to
run into.

## Flying

A vehicle whose `vehicle_type` is `human_plane` flies. That is Halo: Combat Evolved's
type for its dropship: "capable of VTOL and forward flight". How Halo turns its fields
into forces is not known, so the flying is our own, under Halo's field names.

Walk up to the nose of the dropship in the far corner of the yard and press E.

| Key | What it does |
|---|---|
| W, S | Forwards and back |
| A, D | Sideways |
| Space | Up |
| Left Ctrl | Down |
| Mouse | It turns to where you look |
| R | Opens and shuts the ramp |
| E | Gets out, wherever it is |

- **Its pilot asks for a speed** forwards, sideways and upwards, and it gets there as
  fast as its accelerations allow. With nothing asked it stops and stays.
- **With a pilot, its engines carry its weight.** With none it has weight like anything
  else and comes down onto its mass points, which are its legs. So it rests on its legs
  when parked, and falls if its pilot gets out in the air.
- **It never tumbles.** It turns to where the pilot looks, tips into a slide and noses
  down into speed, and comes level again. Which way up it is is worked, not solved.
- **Its mass points stop it** at the ground, walls and other vehicles, as a buggy's do.

| Field | Meaning |
|---|---|
| `maximum_forward_speed`, `maximum_reverse_speed`, `speed_acceleration`, `speed_deceleration`, `turn_rate` | As for a buggy: Halo's fields |
| `maximum_left_slide`, `maximum_right_slide`, `slide_acceleration`, `slide_deceleration` | Sideways, and also up and down. Halo's fields. Halo has none for climbing, and caps its flying bipeds' climb by their sidestep speed, so we do the same |
| `bank_angle`, `bank_apply_time`, `bank_decay_time`, `pitch_ratio` | How far it tips, how fast, and how far it noses down. Halo: Combat Evolved has these on flying bipeds, not vehicles |
| `landing_height`, `landing_time` | How near the ground its legs come down, and how long they take |
| `ai_sideslip_distance` | Inside this distance of where it is going, a pilot slides there and does not turn. Halo's field |

**Hovering** is a second, simpler way to fly, which Halo's scripts can switch a vehicle
to with `vehicle_hover`. It has no weight, nothing on the ground holds or pushes it, and
the speed asked for is the speed it gets, within the same limits. A pilot following a
script's orders flies like that. It lasts only while someone is flying it.

### A hull to stand in

A vehicle is solid as one box of its `size`, unless its tag lists `collision_boxes`.
Then it is those boxes and nothing else, so it can be hollow: a floor, walls, a roof and
a ramp. People walk about inside, shots hit whichever box is in their way and pass
through any opening, and a shot fired from inside goes out through one.

With the `early_mover` flag, as in Halo 2, **it carries whoever and whatever stands in
it**, and [places kept](simulation.md#the-state-block) on it go where it goes. On it
means over the top of one of its solid boxes, up to 2.2 m above: its floor, or its roof,
but not the ground under it, and not its hatch. Vehicles move before bipeds in the tick, so a rider goes with it the same
tick. Climbing hard or turning sharply can still shake someone about.

**Firing positions and move positions ride in it too.** One that a level places on the
floor of such a vehicle, where the vehicle is placed, is in the vehicle from then on,
wherever it flies. Nobody marks it: as with a [lift](sandbox.md#lifts-and-platforms), it
goes by where it was put. Builder shows it where the vehicle is now.

**Whoever stands in it fights from it.** An actor standing in such a vehicle, not in a
seat, uses the firing positions that ride in it and no others, and nobody outside uses
those. It walks straight from one to the next across the floor, in the air or on the
ground: there is no navmesh aboard and none is needed, as for a
[flyer](navigation.md#flyers). Told to walk somewhere outside, it waits until the vehicle
has all but stopped and then finds its way from where it stands, as it would from the
ground. Nobody walks aboard by themselves: actors get in by its
[seats](#seats), or are placed in it.

**Its hatch** is the boxes flagged `on_hatch`. They swing about a line from side to side
through `hatch_hinge`, by `hatch_open_angle` over `hatch_time`. The yard's dropship has a
ramp that swings down behind, to end a step above the ground.

### Legs and hatch

How far the legs are down and how far the hatch is open are two numbers in the state
block, each from 0 to 1. The legs are down whenever nobody is flying it, and whenever the
ground is within `landing_height` below it. The hatch goes where it is told.

Both are shown by one clip, named `landing`, in the vehicle's `animation_graph`. It is
looked up and never played, as a [machine's](animation.md#doors-and-other-machines) is.
The tag says which of its frames are which: `landing_frames` go from flying to landed,
and `hatch_frames` from shut to open. The bones that move in the hatch's frames follow
the hatch, and every other bone follows the legs. So one clip that shows a landing from
start to finish serves both, and the hatch can open in the air though the clip never
shows that.

### Seats in the bay, and getting out

A vehicle has up to 16 seats. A seat deep inside can say where its rider gets out to
with `exit_position`: there, if there is ground under it. That puts a squad on the
ground behind the ramp, each in a place of its own, and not standing in the bay. With
no ground there, as in the air, the usual places beside the vehicle are tried.

### A pilot and its orders

An actor in the pilot's seat flies where scripts tell it, and nowhere else. With nothing
to do it holds the ship where it is. It does not fight, flee or think for itself, or it
would fly back to wherever it was posted. See [orders](encounters.md#orders).

The yard has a whole drop. Type `(wake drop)` in the console once the level is running:

```
(script dormant drop
  (ai_place pilots)
  (ai_place gunners)
  (ai_place reinforcements)
  (vehicle_load_magic transport "pilot" (ai_actors pilots))
  (vehicle_load_magic transport "gunner" (ai_actors gunners))
  (vehicle_load_magic transport "passenger" (ai_actors reinforcements))
  (cs_fly_by pilots drop_up 6)
  (cs_fly_to pilots drop_zone 0)
  (sleep_until (not (cs_running pilots)) 15)
  (unit_open transport)
  (sleep 110)
  (vehicle_unload transport "passenger")
  (sleep 60)
  (unit_close transport)
  (cs_fly_by pilots drop_up 6)
  (cs_fly_to pilots drop_home 0)
  (sleep_until (not (cs_running pilots)) 15)
  (vehicle_unload transport "gunner")
  (vehicle_unload transport "pilot"))
```

That is Halo 2's way: a pilot squad flies through places a script names, lands, unloads
and leaves. The places are cutscene flags. A flag for landing goes where the ship's
middle should be when its legs are on the ground.

**Keeping clear.** A pilot looks a second and a half ahead, and at least 12 m. If another
vehicle is on its line it tries six ways round: up, right and left, then each more
steeply. It never dives under. Boxed in, it stops and waits. Only vehicles count:
keeping a ship clear of walls is for whoever places its flags, as in Halo.

**Giving up.** `(cs_abort_on_damage pilots true)` ends a pilot's orders when it is hurt
or its ship is hit, and `(cs_abort_on_alert pilots true)` when it finds someone to
fight. Both are Halo's, and both are off to begin with. The pilot keeps its seat and
holds the ship where it is, and `cs_aborted` is true.

**By a recording.** A ship can also be flown by a [recording](sandbox.md#recordings) of
someone at its controls, with nobody in it, as Halo: Combat Evolved's dropships were.
`(recording_play_and_hover transport fly_in)` plays one and leaves the ship hanging where
it ends. A recording flies as a player does, with the ship's weight and its engines, and
not in the simpler way a pilot under orders flies.

### Its gun

The scout, behind the weapons at the start of the yard, is a buggy with no gunner's seat:
its driver's seat has `gunner`, so whoever drives works the gun, within 35 degrees
either side of straight ahead.

The dropship has a gun under its nose and a gunner's seat inside, beside the pilot's.
The seat has `fixed_in_place`, so the gunner stays put while the gun turns: 110 degrees
either way, and from 10 degrees up to 70 down. Get in on the right of the nose to man
it. An actor in the seat fights by itself, as at any [vehicle's weapon](#its-weapon),
and a ship under orders shoots on the way.

### Lamps

A model's material can glow: see [tags](tags.md). The stand-in has three lamps in the
roof of its bay and a light on each wing. Those only glow. What lights the bay is the
vehicle's `attachments`: a red [light](levels.md#lights-that-move) at its middle.

## Seats

- **Getting in.** Stand within a seat's `entry_distance` and press E. A free seat is
  offered, the driver's before the others. A weapon within reach comes first.
- **Riding.** A rider goes where the seat goes, and leans as the vehicle does. The driver
  faces the way it faces, a gunner the way its weapon points, and anyone else the way
  they look. Its own body is out of the way until it gets out. As in Halo, nobody throws
  or strikes from a seat.
- **Clips.** A character's clips for a seat are the set named for the seat's label, as in
  Halo: `driver rifle idle` is what a trooper holding a rifle plays in a seat called
  driver. `enter` is laid over that on getting in, and `exit` on getting out. A character
  with no clips for a seat stands in it. Someone whose hands are on the wheel or the
  vehicle's weapon has their own weapon put away.
- **Firing.** In a seat that allows weapons, a rider fires, reloads and swaps the weapon
  in their hands. A driver's seat usually does not allow it. A gunner fires the
  vehicle's weapon and not their own.
- **Driving.** Whoever is in the driver's seat drives. The vehicle reads the same
  controls a biped walks by, so anything that can work a biped's controls can drive.
- **Getting out.** E again. With a clip for getting out of that seat, the rider stays in
  the seat, still at the controls, until the clip ends, as in Halo. Without one it is
  out at once, and a script or being thrown out never waits. The rider is put on the
  ground beside its seat, on its own side if there is room, then the other side, then
  behind and in front, and over the top if it is boxed in. It leaves with the vehicle's
  speed.
- **Dying in a seat** drops the rider out of it.
- A vehicle that is removed leaves its riders standing.

The player sees the vehicle from behind while riding, with their own body in the seat.

## Its weapon

A vehicle's weapon is made along with it, as in Halo, and is a weapon object like any
other. It belongs to the vehicle: nobody can pick it up, and it goes when the vehicle
does. If the level has no room for another weapon, the vehicle goes without.

Whoever is in the first gunner's seat works it. It turns towards where they look, no
faster than the seat's rates and no further than its limits, so it lags a quick turn and
stops short of pointing into the vehicle. Its shots start where it is mounted and go the
way it points, which is not quite where the gunner looks until it has caught up. The
gunner's seat goes round with it, so the gunner stays behind it. With nobody at it, it
stays as it was left.

A shot fired from a seat, by the gun or by a rider's own weapon, passes through the
vehicle it came from, and through whoever else is riding in it, until it bounces. So a
gunner fires over the people in front, and an actor does not count them as in its way.

The player at the gun sees along it from just behind and above, with the middle of the
view where it points. There is no ammunition to show.

## Turned over

A vehicle tipped right over throws its riders out. An empty one tipped past about 45° can
be turned back: stand by it and press E. It is lifted and spun upright over about half a
second, as Halo's flip is.

## Actors in vehicles

**Getting in.** An actor gets into a vehicle because a script sends it, or because a
script has opened the vehicle to it. Either way it walks to the ground beside its seat and
gets in when it is within reach. It keeps the vehicle and the seat it is making for on its
own record in the state block, as Halo 3 does, so a checkpoint taken on the way keeps
them. It gives up if the vehicle goes, tips over or fills, or there is no way there.

**Opened to actors.** As in Halo, a new vehicle is closed to them. Once a script opens
it, an actor with nobody to fight that is near enough makes for a seat:

- One on the player's side never takes the driver's seat, and only gets in once there is
  a driver. So friends ride with the player and leave the driving to them.
- Anyone else takes the driver's seat if it is empty, and otherwise rides with whoever
  has it or is on the way to it.

**Driving.** A driver goes wherever it would have walked: back to its post, round its
squad's move positions, after whoever its encounter follows, to a firing position. It
finds its way as it would on foot and works the vehicle along it, looking at the next
corner, which is what a vehicle steers by. It opens the throttle less on a sharp turn and
as it nears the end. The way was made for someone on foot, so a vehicle cuts corners and
may scrape what it passes. A driver's eyes stay on the road: it does not turn to look at
things as it would on foot.

**Getting out.** Passengers that think for themselves get out half a second after the
driver does, as in Halo 2, so friends get out when the player does. A script can have
actors get out at any time.

**Fighting.** An actor at the gun, or in a seat that allows weapons, shoots at what it
would have shot at on foot. An actor that takes a vehicle by itself prefers the gunner's
seat to any other but the driver's. Someone riding in a vehicle that another is driving
cannot run away, take cover or go looking for anyone, so it does none of those. Having
lost sight of an enemy, or only heard one, it keeps watching where they were. A driver
does not fire, and goes on driving to its firing positions, unless its seat works the
vehicle's weapon: then it fires while the weapon points within 6 degrees of its enemy.

With a player at the wheel, the actors riding along go first for whoever the player is
looking at, within 15 degrees, as Halo 3's gunners do. Otherwise it is the nearest.

**Abandoning it.** Actors get out of a vehicle with less than a quarter of its health
left, and will not get into one. This is our reading of Halo 2's drivers getting out
when danger comes near.

## Running into people

A vehicle that runs into someone on foot hurts them and throws them, by how hard they
are hit. A loose crate that is thrown or shoved into someone does the same, by the same
rules.

**The rules** are a `collision_damage` tag. The level's `globals` name the usual one, and
a vehicle or a crate can name its own.

| Field | Meaning |
|---|---|
| `minimum_velocity` | Whatever does the hitting must be going at least this fast, or nothing is hurt. So nobody is hurt by walking into something parked |
| `impact_speed` | How much speed whoever is hit takes up: at the first speed a hit starts to hurt, and at the second it hurts as much as it can |
| `damage_scale` | How much of the damage is done at the first speed, and at the second |
| `friendly_scale` | Multiplies the damage when whoever is hit is on the driver's side |
| `push_scale` | How hard they are thrown, compared with the speed they would take up anyway |
| `effect` | Appears where a hit that hurts lands, which is how it is heard |

**How hard a hit is** is how much speed whoever is hit takes up, which depends on weight.
Something far heavier than them, as a vehicle is, gives them nearly all the speed the two
came together at. Something lighter gives them less: a 50 kg crate gives a trooper about a
third. So one set of rules does for a buggy and for a box.

**The damage** is the `vehicle_killed_unit_damage` that the `globals` name, an ordinary
damage effect. Its upper bound is what the hardest hit does. With either that or the
rules missing, being run into never hurts. The game's own globals kill a trooper at about
13 m/s and do a quarter of that to a friend.

**What happens.** Someone touching the vehicle's box is hit if the part of the vehicle
they are against is coming at them hard enough. They take the damage, with their shield
first, and are thrown ahead of it and upwards. The throw leaves them going as fast as
what hit them, and off the ground, so one hit is one hit. Whatever hit them loses the
speed it gave. Whoever is driving is blamed, which is how running over a friend counts
against the player. A vehicle rolling along with nobody in it hurts as much, and nobody
is blamed. Nobody is blamed for a crate.

**Who is spared.** As in Halo: Combat Evolved, someone who got out of that vehicle in the
last three seconds. Anyone standing on it. Riders, and bodies.

**Marked to cause none.** A vehicle or crate tag with `causes_collision_damage` off never
hurts anyone it runs into, and a vehicle with it off is not hurt by a crash either.

**Getting out of the way.** An actor on foot looks out for a vehicle that is going fast
enough to hurt and will reach it within a second and a half. With its `actor` tag's
`notice_vehicle_chance` it steps aside, across the vehicle's path, to whichever side it is
already on. It makes up its mind once for each vehicle bearing down on it.

Below the lowest speed, the physics library still shoves people along in front of a
vehicle, as it always did.

## What is heard and thrown up

Halo's vehicle names four things besides how it drives. Ours names the same four.
Where Halo names a sound, ours names an effect, which brings its own sound.

- **Wheels that slip** throw up whatever the ground is made of. The vehicle's
  `material_effects` names a table, as a biped's footsteps do, and its `tire_slip`
  entry has an effect for each material that should differ and a default for the
  rest. A wheel slips when it slides sideways faster than 2.5 m/s, when the brakes
  have locked it at that speed, or when the engine spins it faster than the ground
  will take, which is what happens on [ice](#how-it-moves). Each slipping wheel throws
  something up about seven times a second.
- **Coming down from the air** makes its `suspension_effect`, once, under the first
  wheel to touch, if it comes down faster than 2.5 m/s.
- **A crash** hard enough to hurt it makes its `crash_effect`, in place of the one its
  collision damage rules name.
- **Its engine** is its `engine_sound`, a [looping sound](sound.md#looping-sounds-and-music)
  that goes round while it has a driver. How loud and how high it is follows its
  speed as a share of its top speed. The loop's own `sound` tag says how, by four
  numbers with Halo's names: `zero_gain_modifier` and `zero_pitch_modifier` for
  standing still, and `one_gain_modifier` and `one_pitch_modifier` for flat out. A
  loop with an `end` plays it when the driver gets out.

- **A flier's thrusters** show its `thruster_effect` while someone flies it, at each
  place in its `thrusters`, about seven times a second each. Halo calls the field
  `effect` and puts it at markers on the model. Here the places are typed into the
  tag, from the vehicle's middle.

The engine is only heard. Nothing about it is in the level, so it is not saved and
cannot change what happens. The rest are effects like any other.

The buggy has all but a crash effect of its own: dust from its wheels, a pale spray on
ice and snow, more dust on sand and dirt, a thump when it lands, and an engine. The
dropship has an engine of its own and a blue thruster under each wing.

## Vehicles running into things

**Each other.** Two vehicles are solid to each other. When one runs into another they
share the speed they met at by their weights, so a buggy shoves another along at half its
speed and barely moves a truck. One that has been put inside another can drive out.

**Crashes.** Running into another vehicle, or into a wall, hurts the vehicle by how much
speed it lost, by the same `collision_damage` rules. The `globals` name what is done:
`vehicle_collision_damage` for another vehicle, which is hurt too, and
`vehicle_environment_collision_damage` for anything that does not move. A hard landing
counts. Each driver is blamed for what happens to the other vehicle.

**Health.** A `vehicle` tag has:

| Field | Meaning |
|---|---|
| `health` | Damage it can take before it is destroyed. 0 for one that cannot be destroyed, as Halo's jeep cannot |
| `material` | What it is made of, which picks the damage effect's modifier for whatever it takes |
| `rider_damage_fraction` | How much of a hit that lands on it is passed on to its driver, and to any player riding in it, as in Halo. A damage effect's `vehicle_passthrough_penalty` keeps a share of that back first: 1 keeps all of it. The coil's bolts keep back half |
| `destroyed_effect` | Appears where it is destroyed |
| `destroyed_damage` | Done to whoever and whatever is near when it is destroyed, as an explosion |

Shots and explosions hurt a vehicle as crashes do, and an explosion throws it as well.
A hit that lands on it passes a share to whoever is driving and to any player riding.
An explosion is not passed on, since it reaches riders by itself. The buggy is heavy
armor, which rifle and pistol bullets do a quarter to.

**Destroyed.** A vehicle that has taken as much as its health is destroyed, as in Halo.
Its riders are put out, its weapon goes, its effect appears, and it blows up: its
`destroyed_damage` reaches the riders it has just put out and anything else near, other
vehicles included, so one can set off the next. Whoever destroyed it is blamed. What is
left is a wreck: drawn burnt, still solid, still able to roll and to hurt, but nobody can
get into it and nothing more can be done to it. A wreck is cleared away as a body is,
once it has lain for the globals' `body_garbage_time` with no player within
`body_garbage_distance`, or by `garbage_collect_now`.

The player sees how much more their vehicle can take as a third bar on the HUD.

**Actors at the wheel** go round whoever and whatever is on the line to where they are
going: someone on foot who is not their enemy, or another vehicle. They slow right down,
head for a line that passes beside it, and hold that until it is behind them. For someone
right in front of the nose all the same, they stop and wait. An enemy on foot is not in
the way: it is run down, as Halo's drivers do.

## What it is to everything else

- Shots, blows and people on foot are stopped by its box. Lines of sight are not.
- It shoves crates and dropped weapons out of its way.
- People on foot walk round it, parked or moving, as they walk round each other.

## Scripts

The names and meanings are Halo: Combat Evolved's. A seat is named by any part of its
label, whatever the case, and `""` means every seat.

| Function | What it does |
|---|---|
| `(unit_enter_vehicle <unit> buggy "driver")` | Puts a unit straight into the first empty seat with that name |
| `(unit_exit_vehicle <unit>)` | Gets it out |
| `(vehicle_load_magic buggy "" (ai_actors crew))` | Puts a list of units straight into seats. Gives how many got one |
| `(vehicle_unload buggy "passenger")` | Gets everyone out of those seats. Gives how many got out |
| `(vehicle_driver buggy)`, `(vehicle_gunner buggy)` | Whoever is in that seat, or none |
| `(vehicle_riders buggy)` | A list of everyone in it |
| `(vehicle_test_seat buggy "driver" <unit>)`, `vehicle_test_seat_list` | Whether a unit, or any of a list, is in a seat with that name |
| `(ai_go_to_vehicle crew buggy "")` | Sends actors to get in. Any already on their way to a vehicle carry on |
| `(ai_go_to_vehicle_override crew buggy "")` | The same, but those go to this one instead |
| `(ai_going_to_vehicle buggy)` | How many are still on their way. 0 straight after sending some means it is tipped over |
| `(ai_exit_vehicle crew)` | Has actors get out, and give up getting into anything |
| `(ai_vehicle_enterable_distance buggy 20)` | Opens it to actors this near |
| `(ai_vehicle_enterable_team buggy enemy)` | Opens it to one side only |
| `(ai_vehicle_enterable_actors buggy crew)` | Opens it to one encounter or squad only |
| `(ai_vehicle_enterable_actor_type buggy 0)` | Opens it to one kind of actor only: an entry of the level's actor palette, counting from 0. Halo's takes one of its own fixed kinds |
| `(ai_vehicle_enterable_disable buggy)` | Closes it again |
| `(ai_vehicle_encounter buggy crew)` | Makes it belong to an encounter or squad, as in Halo: actors who get in join that, and so do those in it now. A vehicle more than one side may drive needs an encounter of its own |
| `(unit_open transport)`, `(unit_close transport)` | Opens and shuts a vehicle's hatch, as Halo's do |
| `(vehicle_hover transport true)` | Switches a flyer to the simple way of flying, or back |

The three that open a vehicle add up: with a side and a distance set, an actor has to be
on that side and that near. With no distance set, 12 m is used.

`object_create`, `object_destroy`, `object_teleport` and the list functions work on a
vehicle by name, as on anything placed.

## Seeing it in Builder

With **States** ticked, or a vehicle selected, Builder writes above each vehicle whether
it is open to actors and to whom, how much health it has left, and who is in each seat:
the player, an actor, empty, or claimed by an actor on its way. Each actor's own line
says which seat it is in or going to.

## How it works

| Piece | Job |
|---|---|
| `VehicleTag` | The tag |
| `VehicleSystem` | Moves every vehicle, and seats and unseats riders |
| `VehicleData` | Speed, spin, steering, who is in each seat, and its weapon and which way that points, in the state block |
| `VehicleSystem.Arm`, `AimWeapon` | Makes the vehicle's weapon, and turns it after its gunner |
| `Collisions` | What being run into does, for vehicles and crates alike |
| `VehicleSystem.Move`, `Collide`, `Hurt` | Stops a vehicle at walls and other vehicles, and what a crash or a hit costs it |
| `NavigationSystem.FindInTheWay` | What an actor at the wheel goes round or stops for |
| `NavigationSystem.AddVehicle` | What people on foot walk round |
| `BipedSystem.FindUnit`, `LeaveSeat` | Which clips a seated biped uses, and getting out by one |
| `LevelEditor.DescribeVehicle`, `DescribeRide` | What Builder's States view says about seats |
| `CollisionDamageTag` | How hard a hit has to be, and how much it does |
| `Combat.Avoid` | Has an actor step out of a vehicle's way, as it runs from a grenade |
| `BipedSystem.Ride` | What a seated biped does each tick, firing included |
| `BipedSystem.FindWeaponInUse` | Which weapon a biped would fire: its own, the vehicle's, or none |
| `Riding` | Gets actors to their seats |
| `NavigationSystem.Drive` | Works a vehicle along its driver's path |
| `VehicleVerbs` | The script functions |
| `VehicleSystem.Fly`, `Work` | Flies a `human_plane`, and works its legs and hatch |
| `VehicleTag.FindBox` | Where each of a hollow vehicle's boxes is, with its hatch this far open |
| `PhysicsSystem.MakeBoxes` | A hollow vehicle's shape, one of its own for each, since each one's hatch moves |
| `Poser.FindVehicleBones` | Draws its legs and hatch from the state block |
| `Orders` | What scripts have told a pilot to do, and flying it there |

A level holds up to 16 vehicles, each with up to 16 seats, 16 mass points and 32 solid
boxes. Vehicles
move after machines and before bipeds, as Halo 2's early movers do, so that riders go
with them in the same tick.

## How this compares with Halo

- **Mass points on springs, added up once a tick** is Halo: Combat Evolved's model. Its
  force formulas are only known from one unreviewed source, so ours are our own: the
  spring, the damping, and grip as "what would stop the slide, up to a limit".
- **Halo keeps the mass points in a tag of their own,** built from markers on the model.
  Ours are part of the vehicle tag and typed in.
- **The flags on a mass point** are Halo 2's. Halo: Combat Evolved has powered mass
  points as a block of their own.
- **Steering towards the camera,** all four wheels steering with the rear ones opposite,
  and the jump button as the brake are the first game's jeep.
- **Seats** in Halo have many flags, camera settings and a built-in gunner. Ours have a
  type, a place, one of the flags and the aiming fields. Halo's seat has no entry
  distance until its second game. Halo marks a seat as the driver's and the gunner's
  with two flags, so one seat can be both, as on its hover bike. Ours has one type.
- **A vehicle's weapons** in Halo are a list of up to four weapon tags, made with the
  vehicle and put on its model's markers. Ours is one, placed by the tag. That the
  gun follows its gunner at the seat's rates and within its limits, that a weapon with
  no magazine needs no ammunition, and that a weapon names the rank an actor fires it
  as, are all the first game's.
- **Halo 3's gunners** favour what the driver is looking at when the driver is a
  player. Ours pick their own targets.
- **Running people over** in Halo: Combat Evolved kills outright: a vehicle does the
  globals' damage to any biped it touches unless it is slow and going the same way, or
  the biped has just got out. From Halo 2 speed matters. Halo 3 puts the rules in a
  `collision_damage` tag, named by the globals and by any object, and Reach adds the
  lowest speed and the scale for friends. Ours is that tag with Reach's two fields,
  the first game's name for the damage and its rule for someone who has just got out.
  Halo measures a hit as an acceleration. Ours is the speed whoever is hit takes up,
  which is the same thing over one tick.
- **Vehicles hitting each other** in Halo: Combat Evolved push only through their mass
  points' springs. Ours stop each other outright and share their speed. Only two of
  its vehicles can be destroyed, and a share of a hit on any of them is passed to its
  driver and to players riding. From Halo 2 every vehicle has health. Ours has both: a
  vehicle with no health cannot be destroyed. Halo's globals name the damage for a
  vehicle hitting the level and hitting another vehicle, as ours do.
- **Halo's actors** have a `notice_vehicle_chance`, as ours do. Its Marines dive.
  Ours run, since there are no clips for diving.
- **Getting in and out** take a clip each in Halo, and the rider leaves where the clip
  ends. Ours are instant.
- **Halo's dropships** are ordinary vehicles of the `human_plane` type, flown in the
  first game by replaying a recording of a player's controls and from the second by an
  AI pilot following a script. Ours is the second. Its collision follows its model
  bone by bone. Ours is boxes typed into the tag, with one hinge for a hatch. Its
  doors open through seat clips, and `unit_open` and `unit_close`. Ours have those two.
- **Recordings** are built as Halo: Combat Evolved has them: see [sandbox](sandbox.md#recordings).
- **Halo hangs each seat on a bone of the model,** so a turret's seat goes round and a
  cockpit's does not. Ours go round with the weapon unless flagged `fixed_in_place`.
- **Halo lights a cabin** with light tags attached to the object, which light what is
  near them. So do we: a vehicle's `attachments`.
- **Halo throws riders out** and offers the flip at the same angles we do.
- **Halo's actors in vehicles** go to firing positions much as they do on foot, and
  ours do the same through the same code. Halo's driving settings are a block of
  about a dozen on the vehicle tag. Ours has three of them, under Halo 2's names.
- **That friends never take the wheel** is the first game's, where they only ride and
  man the gun. That enemies drive is every game's.

| Not here yet | Waiting for |
|---|---|
| Getting in from outside by a clip, and leaving where the clip for getting out ends | Clips that move a character across the ground |
| A rider's hit volume that sits down with them | Hit volumes that follow clips |
| More than one weapon on a vehicle | A vehicle that needs it |
| Drivers that get out for any other danger than a failing vehicle | Something published on what Halo's drivers leave for: nothing found says |
| A wreck with a model of its own, and pieces that fly off | Destroyed looks for models |
| Vehicles that spin each other round when they hit off-centre | A need for it |
| Dropped weapons that hurt whoever they land on | Not planned: nothing found says Halo's do |
| Wheels that turn and suspension that shows | Clips looked up by a mass point's depth, as in Halo |
| An engine that revs with the throttle, and thrusters that grow with thrust | Halo's functions, which pass a vehicle's own numbers to what is attached to it |
| Tread marks | A [decal](sandbox.md#decals) on the tyre effects, and a way to lay one along the way the wheel is going |
| Tanks, hover vehicles, fliers, boats and turrets | A need for each |
| Mass points made from markers at import | A need for it |
| Sleeping when at rest | A level with enough vehicles to need it |
