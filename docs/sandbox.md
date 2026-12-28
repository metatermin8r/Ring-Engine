# The sandbox

Characters, weapons, grenades and explosions. Everything here is put together from
tags, so most new weapons need no code.

```
dotnet run --project src/Game
```

| Control | Does |
|---|---|
| W A S D, Space | Move, jump |
| Left mouse | Fire |
| F | Melee |
| Right mouse, or G | Throw a grenade |
| R | Reload |
| Q, or the mouse wheel | Swap weapon |
| E | Pick up the nearest weapon |
| Tab | Switch between playing and flying around |
| Esc | Let go of the mouse, then quit |
| F5, F9 | Save a checkpoint, go back to it |
| P, Backspace, F8 | Pause, start again, reload every tag |

## How the tags fit together

```
biped ── weapon ── projectile ──┬── damage_effect   what it does
  │         │                   └── effect          what it looks like
  │         └── effect (firing, empty, reloading, ready)
  │                    └── decal                    the mark it leaves
  └── projectile (its grenade)
```

| Type | What it is |
|---|---|
| `biped` | Something that walks: size, speed, jump, health, shield, and what it carries |
| `weapon` | What it fires, how fast, how accurately, and how much it holds |
| `projectile` | How it flies, and whether it goes off on impact or on a timer |
| `damage_effect` | How much it hurts, what it does more or less to, how hard it pushes, and how far an explosion reaches |
| `effect` | Bursts of particles, a [sound](sound.md), or both. Its `required_for_gameplay` flag keeps it from being [left out](simulation.md#when-there-is-no-room) when there are too many |
| `decal` | A mark an effect leaves on a surface, such as a bullet hole. See [decals](#decals) |
| `device_machine` | A door: how fast it opens, when it opens by itself, and what it sounds like |
| `globals` | Values for the whole game: so far, what each difficulty changes, how far a fall hurts, the motion tracker, what breaks glass, and kinds of marker |
| `damage_response` | What a player who is hit sees and feels: a flash over the picture and a shake of the view |

A level needs a `player` and at least one player start. [Builder](builder.md) places
starts, bipeds and weapons.

### A new weapon

Put its model in its own folder under `/data`, then:

```
dotnet run --project src/Tool -- import-weapon data/objects/weapons/smg/smg.glb
```

That does every step at once:

- **The model** becomes `objects/weapons/smg/smg.model`, as `import-model` makes it.
- **The grip** is where the hand holds it. A node called `#grip` in the file says where.
  With none, it is held at its origin, as every weapon in Halo: Combat Evolved is.
- **The weapon tag**, `smg.weapon`, starts as a copy of the rifle: what it fires, how
  fast, its label (which picks the clips characters hold it with) and where it is
  carried. Its `size` is the model's. Add `--like objects/weapons/pistol/pistol.weapon`
  to copy another.
- **First person.** A `first_person.glb` beside the model holds the arms with this
  weapon's clips, named `first-person idle` and so on (see [animation](animation.md)). It
  becomes `first_person.animation_graph` and the weapon uses it. With none, the weapon
  uses the clips of the one it copied.

Run it again after changing the model. What was changed by hand in Lifeworker stays.

Then change the numbers in [Lifeworker](tags.md). A shotgun is a rifle with
`projectiles_per_shot` at 8, a wide `error_angle` and a slow `shots_per_second`. A rocket
is a slow projectile with `detonation_damage` and an explosion.

## Rules worth knowing

- Shields take damage first, and come back after a few seconds without being hurt.
  Health does not come back.
- Shots start at the eyes, so they go exactly where the crosshair points. They are
  only drawn coming out of the barrel.
- **The motion tracker**, in the bottom left, shows everyone near who is moving, firing
  or throwing, by Halo: Combat Evolved's rules. You are the dot in the middle, facing
  up. Enemies are red. A vehicle is a larger dot, on the side of whoever rides it, and
  one with nobody in it counts as a friend. Standing still, or creeping slower than
  `motion_sensor_speed` in `globals`, shows nothing. Moving means moving over what
  someone stands on: riders standing still on a deck that carries them do not show. It reaches `motion_sensor_range`
  along the ground, and height does not count. It looks twice a second, shows sixteen
  at most, and the fainter dots are where each was at its last few looks.
- **An arrow at the edge of the view** shows which side a hit came from, for a second.
  It is fixed by the way you faced when you were hit, and does not turn with you
  afterwards. A hit from nowhere in particular, such as a fall, reddens the top and
  bottom instead. A damage effect with `indicator_points_down` always shows the bottom
  arrow.
- **Flashing** is three pulses and a rest, as in Halo. The shield bar flashes below a
  quarter, and the health bar while the shield is gone. The ammunition count flashes
  with a quarter of a magazine or less, with "Reload" or "No ammunition" once it is
  empty. One grenade or none is shown in red.
- Weapons get less accurate while they keep firing, and settle when they stop. Short bursts
  hit more.
- **A weapon can heat up**, as Halo's energy weapons do. Each shot adds
  `heat_generated_per_round`. At `overheated_threshold` it overheats and will not fire
  until it has cooled to `heat_recovery_threshold`. It cools by `heat_loss_per_second`,
  or by `overheated_heat_loss_per_second` while overheated, whether or not anyone is
  holding it. A bar by the ammunition count shows the heat. The dropship's gun heats
  up: about four seconds of holding the trigger overheats it.
- **A weapon can have a battery**, which Halo calls its age. Each shot uses
  `age_generated_per_round` of it, and it never comes back. A worn battery fires more
  slowly (`age_rate_of_fire_penalty`), cools more slowly (`age_heat_recovery_penalty`),
  and past `age_misfire_start` may misfire: the shot costs heat and battery and
  nothing comes out. The display shows what is left. An actor's battery never wears.
- **A weapon that gets too hot can blow up** in its holder's hands. Past
  `heat_detonation_threshold`, each shot has `heat_detonation_fraction` of a chance to,
  doing `detonation_damage_effect` to everything near. An actor's weapon never gets
  that hot. The coil gun near the yard's start has heat, a battery and this.
- **A shot can home**, as Halo's needles do. A projectile's `guided_angular_velocity`
  is how fast it can turn, in degrees a second, and 0 means it never turns.
  - A player's shot follows whoever their aim was on when it was fired: an enemy
    inside the weapon's `autoaim_angle` and `autoaim_range`. This is the same with a
    mouse or a controller. Aimed at nobody, it flies straight.
  - An actor's shot follows the enemy it is attacking, but only while it can see them
    and is firing their way. A burst at where someone was last seen follows nobody, so
    a shot never finds someone its actor has lost.
  - Each tick it turns toward its target's middle by no more than its rate. A target
    it has gone past is not chased. A target that dies is still followed, until its
    body is gone.
  - A slow shot that turns fast curves a long way. A fast one hardly bends.
  - Against a player, the rate is multiplied by the difficulty's `guidance_vs_player`.

  The seeker, a purple box beside the coil gun in the yard, fires slow bolts that home.
  One of the yard's raiders carries one too, and so do two enemies in the test room and
  two on the ground in the walker level, by their starting locations' `initial_weapon`.
- **A trigger can need charging**, as in Halo. A weapon's `charging_time` is how long
  its trigger must be held to be charged. A bar shows how far it has got, and
  "Charged" once it is ready.
  - With a second trigger behind it, as Halo's plasma pistol has: let go early, it
    fires its own shot as the trigger is let go. Let go once charged, it fires the
    second trigger's shot. So a tap is a bolt and a hold is the big one.
  - With no second trigger: let go early it fires nothing, and charged it fires its
    own shot.
  - Held charged for `charged_time`, it does its `overcharged_action`: `none` stays
    charged until it is let go, `discharge` fires as if it had been, and `explode`
    blows the weapon up in its holder's hands. One that has gone off by itself must
    be let go before it charges again, unless the trigger is automatic.
  - A charge is lost by anything that takes the hands off the weapon: a reload, a
    melee, a swap, a dive.
  - `charging_effect` appears when it starts to charge.
  - A charged weapon does not cool, as in Halo: the time it is held charged does
    not count towards its cooling.
  - With a `spew_time`, a trigger that has discharged by itself goes on firing for
    that long, held or not, at its rate of fire. The flag `discharging_spews`
    makes that every tick.
- **A trigger has flags**, six of Halo's. The first trigger's are the weapon's
  `trigger_flags`, and the second's are its own `flags`.

  | Flag | What it does |
  |---|---|
  | `can_fire_with_partial_ammo` | Fires with fewer rounds left than a shot takes, and takes what there is |
  | `projectiles_have_identical_error` | Every projectile of one shot strays the same way, so they fly together |
  | `discharging_spews` | Above |
  | `use_error_when_unzoomed` | Its shots stray only while the weapon is not zoomed. Zoomed, they go exactly where it is aimed |
  | `locks_in_on_off_state` | The trigger is a switch: one pull turns it on, and it fires as if held until another turns it off. Dropping the weapon turns it off, which is not Halo's way |
  | `projectiles_use_weapon_origin` | Its shots start at the end of the barrel, not at the eyes |
  | `sticks_when_dropped` | Dropped, the weapon goes on firing where it lies, the way it points, until it is empty. Its battery does not wear. Only for the first trigger |

  Halo's `does_not_repeat_automatically` is `is_automatic` here, the other way round.
- **A rate of fire can spin up.** `shots_per_second` is the rate at the first shot and
  `final_shots_per_second` the rate once the trigger has been held for
  `acceleration_time`. Let go, it falls back over `deceleration_time`. These are
  Halo's pair of rates and two times. With no final rate, it fires at the one rate.
  The buggy's gun does this, and it gets hot as well: held down it overheats, and has
  to cool. A second trigger has the same three fields.
- **A weapon can zoom**, as in Halo: Combat Evolved. `zoom_levels` is how many steps
  it has, and `zoom_magnification_range` how much nearer things look at the first
  step and at the last. Any between are spaced by equal ratios, as in Halo: from 2 to 8
  in three steps is 2, 4 and 8. The zoom button (Z, or
  clicking the right stick) goes to the next step, and from the last back to none.
  - Zoom ends by itself on a reload, a swap, a pick-up, a throw, any damage and
    getting into a vehicle. The button does nothing while the weapon reloads.
  - A melee cannot start while zoomed.
  - Zoomed, the view turns as much slower as things look nearer, for a mouse and a
    stick alike.
  - Zoomed, aim assist reaches that many times further, inside angles that many
    times narrower. With `aim_assists_only_when_zoomed` there is none at all until
    the weapon is zoomed, as with Halo's sniper rifle.
  - `zoom_in_effect` appears with each step in and `zoom_out_effect` on the step
    back to none. Halo has a sound for each.
  - The weapon is not drawn while its holder looks through it. Everything outside the
    glass is at half brightness, as in Halo's scopes, and the magnification shows
    under the crosshair. Halo also blurs the view, which needs a shader and is not
    done. The view slides to each step over a moment, which is only for looks.
  - `(players_unzoom_all)` takes the player out of zoom from a script.

  Actors do not zoom.
- **A weapon can slow whoever holds it.** `forward_movement_penalty` and
  `sideways_movement_penalty` are how much slower they go each way, where 1 is not
  at all. `movement_penalized` says when: `always`, or `when_zoomed`.
- **A weapon can have a second trigger**, in its `secondary_trigger`, with a shot,
  rate, heat, battery use and effects of its own. `rounds_per_shot` is how many
  rounds each of its shots takes from the magazine, and it will not fire with fewer.
  Its `secondary_trigger_mode` says how it is pulled:
  - `normal`: by a first trigger that has been charged, as above. With
    `secondary_trigger_overrides_grenades`, the grenade button fires it too, and
    whoever holds the weapon throws no grenades, as in Halo.
  - `slaved_to_primary`: the fire button pulls both.
  - `inhibits_primary`: while it is held, the first trigger does nothing.
  - `loads_alternate_ammunition`: it fires nothing itself. Each pull loads one of
    its shots, up to `maximum_alternate_shots_loaded`, and the first trigger fires
    those before its own, one a pull. Each costs the second trigger's
    `rounds_per_shot` when it is fired.
  - `loads_multiple_primary_ammunition`: each pull loads one more of the first
    trigger's shots, and the next pull of the first trigger fires them all at once.

  The last two are Halo's names with this engine's reading of them: nothing
  published says what Halo did with either. Loading takes the second trigger's time
  between pulls, shows its `charging_effect`, and stops when the magazine could not
  pay for one more. The shots loaded show before the rounds, as `+2`. The volley
  rifle, rust red, by the start of the yard and the room, uses the second: the
  grenade button loads up to three more rounds, and the next pull fires them all.
  The jammed rifle, mustard yellow, in the yard, has `sticks_when_dropped`: swap it
  for another and it empties its magazine where it lies.

  A shot from the second trigger makes the first wait its usual time as well.

  Two weapons lie by the start of the yard and of the test room. The coil pistol,
  small and green, fires a bolt for a tap and a slow heavy bolt that homes for a
  hold, which leaves it overheated. The grenadier, an olive rifle, fires a round
  that bursts where it lands when you press the grenade button, for six rounds of
  its magazine. A third lies with them: the marksman rifle, dark green, with two
  steps of zoom, at twice and at eight times. It strays from the hip and is exact
  zoomed, its aim is only helped zoomed, and it slows you while you look through it.
  The pistol has one step, at twice.
- **A hit can stun**, as in Halo. A damage effect's `stun` is added by each hit, up to
  its `maximum_stun`, and each hit adds `stun_time`, up to `maximum_stun_time` in
  `globals`. Someone stunned runs, jumps and, if an actor, turns slower, by the three
  penalties in `globals`. When the time is up it ends at once.
- **A big hit jolts the player's aim**: a damage effect's
  `permanent_camera_impulse_angle`, mostly upwards. It is for good, so the next shot
  goes where the jolt left the crosshair.
- **Camouflage** hides a biped, as Halo's active camouflage does. It fades in and out
  over three seconds. Each shot takes off the weapon's `active_camo_ding`, though never
  the last twentieth, and each hit takes off the damage effect's
  `active_camouflage_damage`. It grows back. An actor sees someone camouflaged that
  much less well, and fully camouflaged not at all. More hidden than not, they are off
  the motion tracker. A rank with `active_camouflage` starts hidden.
- **The flashlight** (V) runs for a biped's `flashlight_time`, goes out when it is
  empty, and charges while it is off, as in Halo: Combat Evolved. Its meter shows
  while it is on. With it on, camouflage hides nothing. Its beam is the biped's
  `flashlight`, a [light](levels.md#lights-that-move), which shines from its eyes
  along the way it looks.
- **A hit flashes the screen and shakes the view**, by a `damage_response` tag, as in
  Halo 3. It has a part for hits on a shield and a part for hits on the body. A damage
  effect names one, or the `globals` give a default, and a friend's hit takes the one
  the `globals` name for that. A new flash takes over unless the one showing has a
  higher priority and longer to go. Only the view shakes: shots still go where the
  crosshair was.
- **Glass in a level's walls breaks**, as in Halo: Combat Evolved. A shot, a blow or a
  nearby explosion that does at least `breakable_surface_vitality` in one hit breaks
  it, and less does nothing: it never cracks first. A broken piece stops nothing, is
  not drawn, and whatever rested on it falls. Starting the level again mends it, and a
  checkpoint keeps what was broken. Unbroken, characters see through glass that is
  marked see-through, though it stops their shots. See [levels](levels.md).
- Nothing can hit whoever fired it, until it has bounced.
- Explosions fade with distance and are stopped by solid scenery, but not by crates.
- A crate with a `health` can be destroyed, as Halo 2's can. Shots, explosions and melee
  each add what they do to what it has taken, with no modifiers, and it never mends.
  Once that reaches its `health` it is gone at the end of that tick, and its
  `destroyed_effect` is made where it was. A crate with a `health` of 0, as every crate
  starts, cannot be destroyed.
- A destroyed crate can leave pieces: its `debris` names another crate, and its
  `debris_count` says how many, 8 at most. They start on a ring inside where it stood
  and are thrown outwards at 3 m/s and upwards at 2, by rule, with no luck in it. They
  are crates like any other, so with no room for one it is not made.
- Standing by a loose weapon shows what E would do: pick it up, or swap the one in
  hand for it. The level works that out, so the words and the button always agree.
- A new checkpoint shows as a line on the screen for a few seconds.
- A biped drops its weapons when it dies. The player comes back after three seconds.
- Anything that falls 60 m below the lowest scenery is removed.

## Doors

A door is a `device_machine`, the first of Halo's devices. It has a **position**, from 0
for shut to 1 for open, and a position it is heading for. It also has **power**: with
none, it stays where it is.

| Field | Meaning |
|---|---|
| `position_transition_time` | Seconds to go from shut to open, or back |
| `position_acceleration_time` | How much of that is spent getting up to speed, and as much again slowing down |
| `automatic_activation_radius` | How near a biped must come for it to open by itself. 0 uses its size. |
| `travel` | For a door with no clips: how far it is drawn slid out of the way when open, in its own directions. Halo's doors always open by a clip. This is for a door that came in with a [level](levels.md#groups-that-move), which has none |
| `door_open_time` | Seconds it stays fully open before it starts to close |
| `open`, `close`, `opened`, `closed` | An effect for starting to open, starting to close, and having finished each |
| `shape`, `size` | The simple shape that fills the doorway |
| `model`, `animation_graph` | What it looks like, and the clip that opens it. See [animation](animation.md). |

- **It opens by itself,** by Halo's rule: every fourth tick it looks for a biped inside
  its radius and heads for open. Once it has been fully open for its open time, with
  nobody near, it heads for shut. Any biped opens it, friend or enemy, unless its tag
  has Halo's `cannot_open_doors_automatically` in its `flags`.
- **It blocks while it is less than half open.** Then it stops walking, shots, sight and
  explosions, as solid scenery does. Half open or more, it stops nothing. Halo's doors
  block bone by bone, exactly where they are drawn. Nothing here does yet, so a door is
  one shape that is in the way or not.
- **It will not shut on someone.** It waits, half open, until they have gone.
- **A level sets how it starts,** with Halo's flags: `initially_open`, `initially_off`
  for no power, and `does_not_operate_automatically`. Builder places machines like
  scenery, under **Objects > Machines**.
- **Pathfinding takes no notice of a door unless its tag says so,** with Halo's two
  `machine_flags`. A doorway counts as open ground, which suits a door that opens for
  whoever comes. For one that may stay shut, set `pathfinding_obstacle` and
  `but_not_when_open`: then nobody plans a way through it while it is shut, and they go
  round or wait as near as they can get. With only the first, nobody ever does.

A level can hold 32 machines.

## Lifts and platforms

**A platform** is a machine whose `machine_type` is `platform`: a lift, or a floor that
moves. Where it is placed is its shut end. Its `travel` is how far away its open end is,
in its own directions: right, up and back. Its position is how far along it is, and it
takes its time from the same two fields as a door. It is solid all the way, and never
opens by itself: a [switch](#switches-and-device-groups) or a script moves it.

| Field | Meaning |
|---|---|
| `travel` | Where its open end is, in meters from where it is placed. Not used if its clip moves it: see below. |
| `return_time` | Seconds it stays fully open before it heads back by itself. 0 for never. |
| `machine_flags` | `early_mover` makes it carry what stands on it. With that, `deck` makes it somewhere to fight from: see [Giants](#giants) |
| `collision_response` | What it does when someone is caught in its way: `pause_until_crushed` or `reverse_directions` |
| `crush_damage` | A [damage effect](#damage) dealt every tick to whoever a pausing platform has caught |

- **It carries riders only if it is an early mover,** which is Halo 2's name. Machines
  move before bipeds in the tick, and whoever and whatever stands on an early mover
  moves with it: players, actors, crates, dropped weapons. One that starts or stops
  hard enough can still shake them, as players report of Halo 2. Without the flag the
  platform moves out from under them, which is right for a crusher or a moving wall.
- **Someone is caught when it is pressing into them,** not when it is pushing them
  along: they are well inside its shape and it is about to go further in. That happens
  to someone under a lift that is coming down, or between a moving wall and a fixed one.
- **One that pauses holds still** and deals its `crush_damage` to them every tick, then
  carries on once they are out of the way or dead. The two responses and their names
  are Halo 2's and Halo 3's. What crushing does is our own rule, since Halo's is not
  known: the tag's effect makes it a squeeze or a kill. With no effect it only waits.
- **One that turns back** stops and heads for the end it came from, and takes its
  device group with it, so its switch shows where it is going. It hurts nobody.
- **It goes back by itself if its tag gives it a `return_time`,** whoever is on it, and
  takes its device group with it. This is our own: in Halo only doors work themselves,
  and a script brings a lift back. Placing it with `does_not_operate_automatically`,
  or a script, turns that off.
- **A platform with a model goes where its clip takes it,** as Halo's machines do. If
  the `device position` clip moves the model's first bone, the platform follows that
  bone from the clip's first frame to its last, and `travel` is not used. The path can
  bend, and if the clip turns the bone the platform turns with it, and so does
  everything on it. The importer leaves the bone's path on the animation graph as
  `device_path`, so the simulation never reads a clip. Its solid shape is still one
  box. See [animation](animation.md#doors-and-other-machines).
- **Doors keep their own rule.** They wait half open and never shut on anyone.
- **Only bipeds are caught.** A crate in the way is pushed, and a vehicle is passed
  through.
- **Characters take a lift by themselves** if it is an early mover with somewhere to
  stand beside both ends. One that shares its device group with switches goes only for
  a switch, for them as for a player. See [navigation](navigation.md#lifts).
- **Pathfinding takes no notice of it otherwise, unless its tag says so,** as with a
  door. With `pathfinding_obstacle` nobody plans a way through the box around its two
  ends, at any height it travels through, so nobody walks under a lift that is up. A
  lift should set it.

In the [yard](levels.md) there is a lift along from the gate, up to a lookout, with a
switch at its corner and another at the top. Its model and clip are made by
`scripts/make-lift.cs`: the deck rises four meters and leans two meters over as it goes.

### Giants

A giant is a machine big enough to fight on, which walks a path through a level, as
Halo 2's Scarab does. It is not a kind of object of its own, and nothing drives it. It
is a platform with three things set:

- **A path that turns.** Its `device position` clip walks its first bone along the path
  and turns it to face the way it goes. The platform follows, turn and all.
- **`early_mover`,** so that it carries whoever stands on it.
- **`deck`.** Whoever stands on a deck fights from the firing positions placed on it,
  and walks straight between them, as on the [floor of a
  dropship](vehicles.md#a-hull-to-stand-in). Those positions ride with it. Nobody on the
  ground uses them, nobody aboard uses any others, and nobody takes it as a lift.
  Nothing finds a way on foot between a deck and the ground: place its crew on it, and
  let a player jump once it [kneels](#giants).

A script walks it. `(device_set_position walker 1)` sends it along its whole path in
its tag's `position_transition_time`. `(device_animate_position walker 1 75 5 5 false)`,
which is Halo's, sends it there over 75 seconds, with 5 to get going and 5 to stop, in
place of the tag's time. That is for this move only, and it can be sent part of the
way: 0.5 is half the path.

**Its legs are solid** if its tag says so. A platform's `collision_boxes` are more boxes
it is solid as, besides its own size, each fixed to it: where its middle is, from the
machine's middle, and its size. They go where it goes and turn as it turns. Shots stop
at them, nobody walks through them, and a leg that comes up behind someone shoves them
along. Someone a leg presses against a wall is caught, as by any platform. People on
foot steer round a leg as they do round a vehicle. The boxes do not follow the model's
bones, so a leg that swings far in its clip would leave its box behind: the walker's
legs lift straight up and down.

**Shoot a leg out and it kneels,** as Halo 3's Scarab does, so that it can be boarded.
A collision box with `health` can be hurt, by shots that land on it and by explosions
beside it. When one has taken all it can, the machine buckles:

| Field | Meaning |
|---|---|
| `health`, on a collision box | How much it takes before it gives way. 0 for one that cannot be hurt |
| `buckle_depth` | How far the machine sinks. 0 for one that never buckles |
| `buckle_lower_time`, `buckle_pause_time`, `buckle_raise_time` | How long it takes to sink, how long it stays down, and how long it takes to get up |
| `easy_buckle_pause_time`, `hard_...`, `impossible_...` | How long it stays down on that difficulty, as Halo 3's giant has. 0 for the same |
| `buckle_effect` | Appears at the leg that gave way |

- It stops where it is along its path, and goes on from there once it is up.
- Everyone aboard goes down with it and comes up with it. Anyone under it is caught
  as under any platform, so the walker's `crush_damage` kills them.
- Down, nothing more can be done to it. Its legs are whole again when it gets up.
- `(device_get_buckle walker)` is how far down it is, from 0 to 1, and
  `(device_buckle walker)` brings it down without a shot.
- Its legs fold. A marker on its model whose name starts with `foot` is kept where it
  was as the rest goes down, and the two bones above that marker's bone bend to let it.
  So a leg needs a thigh, a shin and a foot, with the marker under the foot, and a knee
  that is already a little bent the way it should fold. A model with no such markers
  sinks into the ground, legs and all.
- That is only what is drawn. The boxes it is solid as go down with it, as before, so
  what is solid of a leg is the part of its box still above the ground. The walker's
  knees fold in under its hull, where nobody can stand.

The walker's legs each take 250, which is two grenades or most of a magazine. It
sinks 3.2 m in two seconds, which brings its deck low enough to jump onto, stays down
for twelve, and takes four to get up.

**A rider is turned with it.** Whoever stands on something that turns is turned by as
much, so what was ahead of them along its deck still is, and a player's view goes
round with them. The same goes for someone standing in a dropship's bay.

**It can go by more than one clip.** Every other clip on its animation graph that moves
the first bone is a track, as Halo's position tracks are. `(device_set_position_track
walker "walk on" 0)` has it go by the clip of that name from now on. The new clip is
measured from where the machine stands at that moment, and it starts at the beginning
of it, so choosing a track moves nothing. Make each track's clip start with the model
at rest. So one walk can follow another, in any order: `"device position"` goes back to
the first. The last value is Halo's time to ease onto the track, and is not used.

**Standing still on a deck is standing still.** Whoever rides is carried along at the
machine's speed, but plays its idle clip and makes no sound of steps: the clip, the
steps and the noise of running go by how fast someone moves over what they stand on.

`levels/walker.scenario` has one: see [levels](levels.md#the-walker).

## Damage

A hit on a biped goes through three steps, in Halo: Combat Evolved's order.

1. **The part.** A biped's `materials` are its parts. Each covers a band of its height,
   and a hit lands on the first part that covers where it struck. An explosion lands on
   the `indirect_damage_material`. A biped with no parts is flesh all over.
2. **The shield.** The part's `shield_leak` is the share that goes past the shield. The
   shield loses the rest, times the part's `shield_damage_multiplier` and the effect's
   modifier for the biped's `shield_material`. What the shield cannot take goes on to
   the body.
3. **The body.** What reaches it is multiplied by the part's `body_damage_multiplier`
   and the effect's modifier for the part's material.

A `damage_effect` lists the materials it does more or less to in `modifiers`. A material
it does not list takes the hit as it is, and a scale of 0 does nothing at all. The
materials are a fixed list in code: flesh, armor, heavy armor, machine, energy shield
and hand shield, and then what the world is made of. See [Materials](#materials).

| Flag on a damage effect | What it does |
|---|---|
| `can_cause_headshots` | A hit on a part marked `head` kills, if any of it reaches the body. Never a player. |
| `skips_shields` | Goes straight to the body, and does not hold up the shield's return |
| `only_hurts_shields` | Whatever the shield does not take is lost |
| `does_not_hurt_owner` | An explosion leaves whoever set it off alone |
| `does_not_hurt_friends` | An explosion leaves their friends alone as well |
| `cannot_cause_betrayals` | A player who hurts a friend with it is not [blamed](actors.md). For accidents |

- A hit from a friend never leaks past the shield, and the body shrugs off its
  `friendly_damage_resistance`.
- The shield starts to come back `shield_delay` after the last hit that sent at least
  `minimum_stun_damage` at it. A hit on an empty shield always counts.
- `category` says what kind of thing did the damage. Nothing reads it yet.

**Two things differ from Halo: Combat Evolved,** so hits to kill worked out from its
numbers can be wrong here. What breaks through a shield is multiplied by the body's
numbers only, where Halo multiplies it by the shield's as well. And a biped dies when
its health reaches 0, where in Halo it must go below.

**A part is a band of height** because bipeds here are capsules. Halo marks the
surfaces of a collision model instead.

The trooper has a head above 1.55 m, and the pistol can cause headshots.

### Materials

Everything is made of something, and one list of materials serves for all of it, as in
Halo: Combat Evolved. After the six that matter for damage come the ones the world is
made of: dirt, sand, stone, snow, wood, hollow metal, thin metal, thick metal, rubber,
glass, plastic, water, leaves and ice.

| What | Where its material is set |
|---|---|
| A level's walls and floors | `material_type` on each material of the level's `model`, in [Lifeworker](tags.md). Importing guesses it from a word in the material's name the first time: `metal_plate` is thick metal, `floor_concrete` is stone. See [levels](levels.md). |
| Scenery, a crate, a machine | `material_type` on its tag |
| A vehicle | `material` on its tag |
| A biped | The part that was hit, or its `shield_material` while its shield is up |

Anything that does not say is stone.

What a vehicle drives over changes how it [grips and sits](vehicles.md#how-it-moves).

Four things are chosen by the material that was met:

- **Footsteps.** A biped's `footsteps` names a `material_effects` tag, as in Halo. It
  has an entry for each way of meeting a surface: `walk`, `run`, `jump` and
  `jump_land`. Each entry has a `default_effect`, and a list of materials that get an
  effect of their own. With no entry for `run`, a run sounds as a walk does. A biped
  runs when it goes faster than six tenths of its `run_speed`.
- **The mark a shot leaves.** A `projectile` has `material_responses`: for each
  material listed, the `effect` that appears in place of its `impact_effect`, and a
  `detonation_effect` to use in place of its own. A material listed with no effect
  leaves no mark.
- **A melee.** The `globals` tag has `materials`: for each one listed, the
  `melee_hit_effect` that appears in place of the usual one.
- **What a slipping wheel throws up.** A vehicle's `material_effects` names a table
  with a `tire_slip` entry. See [vehicles](vehicles.md#what-is-heard-and-thrown-up).

An effect brings its own sound, so these name effects where Halo names an effect and
a sound.

The trooper's steps ring on metal, its bullets spark off it, and a melee clanks on it.
The crate is wood, and doors are thick metal. In the [room](levels.md), the top of the
platform and the low wall are thick metal, and the window is glass.

### Melee

Hold F to swing. It works with any weapon that has `melee_damage`, and with nothing in
hand if the biped has its own.

- **When it lands** comes from the weapon's `first-person melee` clip, as in Halo:
  Combat Evolved: the blow lands the frame after the clip's `key_frame_index`, and the
  hands are busy for three quarters of the clip. A weapon with no such clip takes 0.15 s
  to land and 0.75 s in all, and the arms are swung for it.
- **What it reaches** is the weapon's damage pyramid, Halo 2's: a space in front of the
  eyes so many degrees wide and tall and so many meters deep. Lines fan out across it.
  The nearest biped any of them meets takes the blow. Failing that the nearest crate or
  loose weapon is shoved.
- **The lunge,** also Halo 2's: an enemy within `melee_lunge_range`, and within
  `melee_lunge_angle` of the aim, is run at until the blow lands. It is steered like
  any other movement and never jumps there.
- **How hard** depends on speed, as in Halo: Combat Evolved. Standing still it does the
  effect's lower bound, at a full run forward its upper, and after half a second in
  the air half as much again of the difference.
- **From behind** it kills outright, shield and all, if the damage effect's
  `side_effect` is `lethal_to_the_unsuspecting`. Behind means behind the way they are
  looking. A biped flagged `not_instantly_killed_by_melee` is only hurt.
- It lands on no part in particular, like an explosion, so it is never a headshot.
- While the hands are busy nothing else can be done with them: no firing, reloading,
  throwing, swapping or picking up. Starting one ends a reload: one more than half done
  goes through, and one that is not is lost.
- A weapon's `player_melee_response`, Halo's name, is a damage response shown to a
  player who swings it: a shake of the view, as a rule. Actors swinging show nothing.

[Actors](actors.md) melee too, with the same blow, and some leap into it.

### Flinching and staggering

A hit that gets through to a biped's body can show, as Halo's pings do. A light one is a
flinch: a [clip](animation.md) laid over whatever the biped is doing. A heavy one is a
stagger, which also stops the biped moving, firing or throwing for a moment. It can still
turn. A player who is staggered sees the clip on their body and is not stopped.

| Field on `biped` | Meaning |
|---|---|
| `soft_ping_threshold` | A hit that takes at least this much of its health is a flinch. 0, so any hit to the body |
| `soft_ping_interrupt_time` | How long after a flinch before another hit can make it flinch again. A fifth of a second, so that automatic fire does not leave it twitching |
| `hard_ping_threshold` | A hit that takes at least this much is a stagger, and gets the louder cry of pain. A quarter. More than 1 for never |
| `hard_ping_interrupt_time` | How long a stagger stops it. 0.6 seconds |
| `resists_pings`, a flag | It only flinches or staggers at damage flagged `pings_resistant_units` |

A damage effect flagged `does_not_ping_units` never makes anyone flinch. A hit that a
shield takes whole is not felt, and nor is one taken while a script's clip is playing.
A biped whose character has no clip for it takes its hits without a sign, and is never
stopped.

### Dying, and bodies

A biped that dies stays in the level as a body, as in Halo. It drops what it was holding,
plays the [clip its character has for dying that way](animation.md), and lies where it
falls. One whose character has no such clip is removed at once, so the capsule figures
vanish as they always did.

A body is still a `biped` object, so a script can name it, count it and remove it. To
everything else it is only there to be seen:

- It has no mind. Nobody sees it as an enemy, aims at it or counts it as alive.
- Shots, blows and lines of sight go through it, and nothing more can hurt or push it.
- It falls and slides to a stop like anyone who has let go of the controls. Once it is
  at rest it has no physics body: the living walk through it, and doors ignore it.
- A script cannot walk it anywhere or have it play a clip.

| Field | Meaning |
|---|---|
| `hard_death_threshold` on `biped` | A blow that takes this much of its health by itself is a hard death: a louder cry, and a clip for being thrown. Halo's name |
| `damage_part` on a biped's material | Which part of the body it counts as when a clip is picked |
| `body_garbage_time` in `globals` | How long a body lies before it may be cleared away. 30 seconds |
| `body_garbage_distance` in `globals` | It is only cleared away while every player is further from it than this. 20 m. 0 for however near they are |

**Clearing away** goes by time and by how far players are, never by what the camera can
see, so a level plays out the same however it is watched. A player who has died counts
as being where their body lies until they come back. `(garbage_collect_now)` clears away
every body that no player is near without waiting.

**When there is no room.** Bodies share the 64 places for bipeds with the living. When
all are taken and someone new has to be placed, the body that has lain longest gives up
its place. Weapons and crates lying about make way in much the same manner: see
[when there is no room](simulation.md#when-there-is-no-room).

A body does not ride a lift or a moving platform: it stays where it came to rest.

### Falling

Landing is judged by how fast a biped meets the ground head on, as in Halo: Combat
Evolved, so a glancing landing on a slope is gentler. Ground too steep to stand on is
not ground, and nothing lands on it.

- **A soft landing,** at `minimum_soft_landing_velocity` or more, only shows in a
  character's `land-soft` clip.
- **A hard landing,** at `minimum_hard_landing_velocity` or more, stops the biped where
  it lands for `maximum_hard_landing_time`. It cannot jump until then.
- **Fall damage** is set in `globals` by height. A fall from the first height of
  `harmful_falling_distance` starts to hurt, and from the second does all of
  `falling_damage`. The shield takes it first.
- **Falling too far:** anyone falling as fast as a fall from `maximum_falling_distance`
  takes `distance_damage` every tick, and dies in the air.
- A biped flagged `immune_to_falling_damage` takes neither. A script can do the same
  to one biped with `(unit_falling_damage_disable <biped> true)`, which is Halo 3's.
- A fall within five seconds of being hurt by someone is their doing, as in Halo: they
  get the kill, and a player who does it to a friend has [betrayed](actors.md) them.
  Any other fall is nobody's. The five seconds are ours.

The heights become speeds when the level loads, from its gravity. The game's own
`globals` starts to hurt from 6 m, does all it can from 14 m, and kills from 40 m.

### Being run over

A [vehicle](vehicles.md#running-into-people) hurts and throws whoever it runs into, and
so does a crate that is thrown or shoved hard enough. The `globals` name the damage,
`vehicle_killed_unit_damage`, and the `collision_damage` tag that says how hard a hit
has to be and how much of the damage it does. A crate tag can name rules of its own, or
turn `causes_collision_damage` off.

Vehicles can be hurt too: by shots, explosions and
[crashes](vehicles.md#vehicles-running-into-things).

### Difficulty

A level is easy, normal, hard or impossible from its start to its end. The `globals`
tag that its scenario names has a row of four values, one for each, as in Halo: Combat
Evolved. Only actors are changed. A player is not, and neither is a biped placed by
itself, as in Halo.

| Rows | What they change |
|---|---|
| `enemy_damage`, `enemy_vitality`, `enemy_shield`, `enemy_recharge` | For the player's enemies: damage done, most health, most shield, and how fast a shield comes back |
| `friend_damage` and the same three | The same for actors on the player's side |
| `rate_of_fire` | How often an enemy taps the trigger |
| `projectile_error` | How far its shots stray |
| `guidance_vs_player` | How fast a shot that [homes](#rules-worth-knowing) can turn when it is a player it is after. This one applies to any such shot, whoever fired it |
| `burst_error` | How far to one side of its target each burst starts. Halo names the row and does not say what it scales, so this is our reading |
| `new_target_delay` | How long it waits before its first burst at someone new |
| `burst_separation` | How long it waits between bursts |
| `overcharge_chance` | How likely it is to fire a charged shot, when its rank lets it |
| `special_fire_delay` | How long it waits after its special fire before the next |
| `target_tracking`, `target_leading` | Added to how closely its bursts follow someone who moves, and how well it aims ahead |
| `melee_delay_base`, `melee_delay_scale` | How long it waits between one try at a [melee](actors.md) and the next: its own tag's time, times the scale, plus the base in seconds |
| `grenade_chance_scale` | Its chance of throwing a grenade |
| `grenade_timer_scale` | How long an encounter waits after one of its actors throws |
| `major_upgrade`, `major_upgrade1`, `major_upgrade2` | The chance that an actor is placed as [the next rank up](encounters.md): for a squad's usual share, for one set to few, and for one set to many |
| `forgiveness_time` | How long friends take to [forgive](actors.md) a player, for each friend killed, in seconds |

Each is written with the difficulty in front, such as `hard_rate_of_fire`. A row is
multiplied in, so 1 changes nothing, except the two that are added and the melee delay's
base, where 0 does, and the forgiveness time, which is a time.
The rows from `rate_of_fire` down change only the player's enemies.

A squad can also place more on harder difficulties: see [encounters](encounters.md).

To choose one, pick it from **Scenario > Difficulty** in Builder, which starts the level
again, or give it to Game: `dotnet run --project src/Game -- levels/demo.scenario hard`.
`(game_difficulty_set hard)` in the console sets it for the next time the level starts.
Builder's bar shows it when it is not normal. A scenario with no `globals` is the same
at every difficulty, but for its squads.

## Scripts

Scripts can use `object_health`, `object_damage` and `object_push` on named objects, and
`garbage_collect_now` to clear bodies away.
See [RingScript](ringscript.md).

For a door, by the name it has in the level, with Halo's names and meanings:

| Function | What it does |
|---|---|
| `(device_set_position door 1)` | Sends it to a position at its own speed. True if that is a machine. |
| `(device_set_position_immediate door 1)` | Puts it there at once |
| `(device_animate_position walker 1 75 5 5 false)` | Sends it to a position over a time of the script's own: 75 seconds, with 5 to get going and 5 to stop. For [walking a machine along a path](#giants). The last value is Halo's and is not used |
| `(device_set_position_track walker "walk on" 0)` | Has it go by another of its clips from now on, starting from where it stands. True if it has a clip of that name that takes it anywhere |
| `(device_get_position door)` | How open it is, from 0 to 1 |
| `(device_set_power door 0)` | Sets its power at once |
| `(device_get_power door)` | Its power, from 0 to 1 |
| `(device_operates_automatically_set door false)` | Stops it opening by itself, or starts it again |
| `(device_group_get gate)` | What a device group is at, from 0 to 1 |
| `(device_group_set gate 1)` | Changes a device group. Every machine that takes its position from it heads there. False if it may no longer change |
| `(device_group_set_immediate gate 1)` | The same, with every machine there at once |
| `(device_group_change_only_once_more_set gate true)` | Says whether a group may change only once more and then never again |

## Recordings

A recording is what someone did at the controls of a biped or a vehicle, tick by tick.
Played back, it works the unit's controls again and the simulation does the rest. This
is Halo: Combat Evolved's recorded animation: it holds controls, never places. Halo flew
its dropships this way in the first game, and acted its cutscenes.

**Making one.** In [Builder](builder.md#recording), press Tab to take control, then F9.
Do what you want recorded and press F9 again. Give it a name. What is recorded is the
biped you are playing, or the vehicle you are driving.

**Playing one.** From a script, by Halo's functions and under its names:

| Function | What it does |
|---|---|
| `(recording_play pilot wave)` | Plays a recording on a biped or a vehicle, from wherever it is. False if it could not |
| `(recording_play_and_delete pilot wave)` | The same, and removes the unit when the recording ends |
| `(recording_play_and_hover transport fly_in)` | For a vehicle that flies: leaves it hanging where the recording ends |
| `(recording_kill transport)` | Stops a recording, or lets go of a vehicle it is holding |
| `(recording_time transport)` | How many ticks it has left. 0 if none is playing |
| `(recording_place transport fly_in)` | Puts a unit where the recording began, facing as it did. Ours: Halo's scripts move the unit to a flag first |

- **It plays on anything.** A recording made on one biped plays on another, and one made
  driving plays on the vehicle with nobody in it.
- **It starts wherever the unit is.** So put the unit where the recording began first, or
  it does the same things from somewhere else. A recording keeps where it began for that.
- **It has the last word.** A player's controls and an actor's mind are ignored while it
  plays. An actor thinks for itself again when it ends.
- **Sixteen can play at once,** one on each unit. Each can be nine minutes long.
- **A checkpoint keeps one in progress.** What is playing is in the state block.

**When it drifts.** A recording holds controls and not places, so changing the unit's
tag, or what is in its way, changes where it ends up. Halo kept old copies of its
vehicles' tags for this reason. Here a recording keeps where it ends when played from
its start in a level that has just begun, and Tool says when that has changed:

```
dotnet run --project src/Tool -- check-recordings levels/yard.scenario
```

Then record it again, or undo what changed. One made on a unit with no name cannot be
checked, since there is nothing to play it on.

The yard has one: type `(wake replay)` to see the dropship flown in by a recording.

Recordings are kept in the level, and their controls in a `.data` file beside it. Keep
the two together.

## Decals

A decal is a flat mark left on a surface: a bullet hole, a scorch. An `effect` names
the `decal` it leaves. The tag and its field names are Halo: Combat Evolved's.

| Field | What it does |
|---|---|
| `radius` | How far it reaches from its middle. Each decal picks its own between the two numbers |
| `intensity` | How strongly it shows, from 0 to 1, picked the same way |
| `color_lower_bounds`, `color_upper_bounds` | Its image is tinted a color picked between these two |
| `lifetime` | How long it stays. 0 stays until its place is needed |
| `decay_time` | How long it takes to fade, at the end of its lifetime and not after it |
| `framebuffer_blend_function` | `alpha_blend` paints over the surface, `multiply` darkens it, `add` brightens it |
| `map` | Its image, a `bitmap`. With none it is a round mark that is soft at the edge |
| `next_decal_in_chain` | Another decal left in the same place at the same time |
| `flags` | `no_random_rotation`: each one lies the same way round. Otherwise each is turned a random amount |

**Where one is left.** When the effect appears, the nearest surface behind it is looked
for, back along the way its particles fly, no further than half a meter. A mark is left
if that surface is the level's own walls and floors, or solid scenery.

- **Never on anything that moves.** Not a crate, a door, a lift, a vehicle or a person.
  A shot that hits someone standing against a wall leaves nothing on the wall.
- **Never on glass that can break**, whether or not it has broken yet.
- Halo marks only the level itself. Here scenery takes marks too, because it never
  moves and most of our levels are built from it.

**How it lies.** It is cut to fit what it is on. It bends over a step, stops at an
edge, and does not climb the wall at the end of a floor.

**Chains.** A decal can name a next one, and that one another, up to four. All are made
in one place at one moment. The game's explosion leaves a glow that fades in three
seconds over a scorch that stays a minute and a half.

**Room.** There is room for 2,048, which is Halo's number. A new one takes the place of
one that has gone. When none has, it takes the place of the one made longest ago.

Decals are in the state block, as Halo's are. A checkpoint keeps them, a replay makes
the same ones, and starting the level again clears them. Nothing in the game reads them
back: they are only drawn.

The game has `effects/bullet_hole.decal`, on both bullet impacts, and
`effects/scorch_glow.decal`, which chains to `effects/scorch.decal`, on the explosion.

**Placed by hand.** A level can have decals of its own: a painted mark, an old stain.
As in Halo, the scenario has a `decal_palette` of the kinds it uses and a list of
`decals`, each with a place and a way to face. [Builder](builder.md) puts them there.

- They are part of the level and not of the game as it runs. They are not in the state
  block, they do not count toward the 2,048, and nothing takes their place.
- **They never fade.** A placed decal's `lifetime` and `decay_time` are not used.
- Each faces along its `rotation`, and its roll turns it on its surface. Nothing about
  where it lies is random. Its size and tint are still picked from its tag's ranges,
  by its number in the level, so each is the same every time.
- It reaches a little further for a surface than one left by a shot: as far as its
  radius, between 10 and 50 cm.
- Halo keeps a yaw and a pitch for each. The roll is ours.

A script can leave one too: [`effect_new`](ringscript.md) makes an effect at a flag,
and the effect leaves its decal as it would anywhere.

**A decal is in the light of where it lies.** One that paints over a level's own
surface is drawn in the baked light of every pixel it covers, as the surface is: a
mark across the edge of a wall's shadow is bright on one side and dim on the other. One
on scenery, or with corners on two different images of that light, takes one reading
of it for the whole decal. A [light that moves](levels.md#lights-that-move) falls on it
as on the surface. One that darkens has darkened the surface's light already, and one
that brightens is a glow, which no light changes.

| Not here | Why |
|---|---|
| Halo's `type` and `layer`, and images that play as a film | Every decal here bends to fit, and all are drawn in one pass |
| Halo's other five blend functions | These three are the ones its notes give a use for |
| Tyre marks | No tyre effect names a decal |

## Crouching

A biped crouches for as long as its crouch button is held, which for a player is Left
Ctrl or C. It takes `crouch_transition_time` to get down or up. Crouched:

- it goes no faster than `crouch_speed`,
- its eyes are at `crouching_eye_height`, so the player's view drops and shots start lower,
- it is `crouching_height` tall to shots, blows and anyone looking for it, so what would
  have hit its head goes over it and low cover hides it,
- and it plays its character's `crouch` set of clips, as Halo names it.

A biped with a `crouching_height` of 0 cannot crouch. One as tall crouched as standing is
only slowed, as some of Halo's are. Nobody crouches in a seat.

**Getting under things.** Once a biped is all the way down, it is `crouching_height` tall
to whatever it bumps into as well, with its feet where they were. So it fits under
anything lower than it stands and higher than it crouches. Halo has a field of its own
for this, the crouching collision height. Ours is the one height for both.

- It is its standing height until it is fully down, and again from the moment it
  starts to get up. There is no height in between.
- **It stays down while there is no room to stand.** Under something low, letting go of
  the button does nothing: it creeps, at `crouch_speed`, until it is out from under,
  and then gets up by itself. Halo keeps a crouched biped down the same way.
- Actors do not go looking for ways under things. The walkable area is made for someone
  standing, so a gap only a croucher fits is not on it.

Actors crouch when their `actor` tag says to: see [actors](actors.md).

## Flying

A biped with the `flying` flag flies. The flag and the settings are Halo: Combat
Evolved's, under its names with `flying_` in front. The numbers are ours.

| Setting | Meaning |
|---|---|
| `flying_max_velocity` | Top speed forwards and back |
| `flying_max_sidestep_velocity` | Top speed sideways, and also up and down |
| `flying_acceleration`, `flying_deceleration` | How fast it picks up speed and loses it |
| `flying_bank_angle` | How far it tips into a slide at full speed |
| `flying_bank_apply_time`, `flying_bank_decay_time` | How long it takes to tip that far, and to come level |
| `flying_pitch_ratio` | How far it noses down going forwards, as a share of the bank angle |

A flyer has no weight while it lives. Its controls ask for a speed and it gets there:
W, A, S and D as on foot, Space up and Left Ctrl down. It slides along whatever it meets.
It never lands, crouches, jumps or takes a fall. It turns no faster than `turn_speed`.

When it dies it falls like anyone else, if its character has a clip to fall by. With no
clips at all it leaves no body, as with any biped.

A flyer that an [actor](actors.md) runs goes straight to where it is going. See
[navigation](navigation.md#flyers).

The stand-in is `objects/characters/drone`, made by `scripts/make-drone.cs`.

## Switches and device groups

**A device group** is a value from 0 to 1 that machines share, as in Halo. A level lists
them under `device_groups`, each with a name, what it starts at, and whether it can
change only once. A placed machine can name two:

- its `position_group`: it heads for whatever the group is at, and telling it where to
  be tells the group, so everything else in the group follows. A door that takes its
  position from a group does not open by itself.
- its `power_group`: it has as much power as the group is at.

**A switch** is a machine whose tag has a `control_type`, as Halo's controls do. A player
standing within about two meters of one that has power is offered it, and E works it:

| `control_type` | What a use does |
|---|---|
| `toggle_switch` | Sends it to the other end: open if it is shut, shut if it is open |
| `on_button` | Opens it |
| `off_button` | Shuts it |
| `call_button` | Sends it to its `call_value` |

So a switch and a door placed with the same `position_group` are a door worked by a
switch, and a script can work the same door with `device_group_set`. A switch is solid
and drawn whichever way it is thrown. Characters use one for two things only: to
[send for or send a lift](navigation.md#lifts), and to
[open a gate](navigation.md#gates-that-a-switch-opens) that is the only way through.

In the [yard](levels.md), the gate behind where the player starts is worked by the
switch beside it.

## Controllers

Plug a controller in and touch it: the game and Builder's play mode take it up at once.
Touch the mouse or a key and they go back. Whichever was touched last is in use.

This is the layout to start with. [Your own controls](#your-own-controls) says how to
change it.

| Control | Does |
|---|---|
| Left stick | Move |
| Right stick | Look |
| Right trigger | Fire |
| Left trigger | Throw a grenade |
| A | Jump |
| B | Melee |
| X | Pick up, get in or use if there is something to. Otherwise reload |
| Y | Swap weapon |
| Click the left stick | Crouch |
| Right shoulder | Flashlight |
| Directional pad | Walk, as the left stick pushed all the way would |

**How a stick is read.** In Halo's order, as others have worked it out from the game:

- *The dead zone* is taken from each of the stick's two directions by itself, not from
  the stick as a whole. So a push that is nearly straight comes out exactly straight,
  which steadies an aim along a wall. It starts at Halo's 27% and is the player's own
  to [change](#your-own-controls).
- *The round reach of the stick is made square,* so that pushed all the way into a
  corner it reads full both ways. The stick that looks is stretched a second time.
  Walking is still never faster than full speed, whichever way.
- *On the two legacy layouts* each stick does some of both jobs, so the weaker of its
  two directions fades as the push turns away from the diagonal: over 35° on the
  stick that walks and turns, and 10° on the one that looks up and down.
- *A trigger* counts as pulled by how far it has moved, not by where it is: once it
  has risen a quarter of its travel from the lowest it has been, and let go once it
  has fallen an eighth from the highest. A trigger that does not spring all the way
  back still works.

**Looking.** A mouse says where to look. A stick says how fast to turn, and the
simulation keeps where that leaves the view. The `globals` tag sets the speeds, under
Halo's names.

- `look_yaw_rate` and `look_pitch_rate` are the speeds at full tilt.
- `look_function` is how much of that speed the stick gives as it is pushed over:
  evenly spaced samples from rest to full tilt, joined by straight lines, as Halo
  keeps it. The game's gives a third of the speed with the stick two thirds over, so
  most of the stick's travel is for fine aim. Each way goes through it by itself.
- Held over to one side, past `look_peg_threshold`, the turn speeds up to
  `look_acceleration_scale` times as fast over `look_acceleration_time`, and starts
  again the moment the stick is let back. Looking up and down speeds up by itself, by
  `look_pitch_acceleration_scale` and `look_pitch_acceleration_time`. Each way has a
  timer of its own, as in Halo 2. In Halo: Combat Evolved only turning to either side
  speeds up: set the pitch scale to 1 for that.
- The player's own sensitivity scales those speeds, by Halo's table: each step from 1
  to 10 is a sixth of the usual speed.
- Zoomed, it turns as much slower as things look nearer. Stunned by a hit, it turns
  slower by the globals' `stun_turning_penalty`.
- The view stops 85.5° up and down, as in Halo, for a mouse as well.

*Not as Halo.* Halo turns the view by the stick every drawn frame and gives the
simulation the angles that leaves. Here the simulation turns it, 60 times a second,
and the view takes where the last tick left it. On a 60 Hz screen that looks the
same. On a faster one the stick turns the view in 60 steps a second, where a mouse
turns it every frame. The developer chose to leave it so on 2026-12-26.

**Crouching.** With a controller, pushing the stick nearly all the way over on the
ground stands a crouched player up, as in Halo: Combat Evolved. Keys are either down or
not, so a crouched walk with them stays crouched.

**Aim assist** is for a controller only. A mouse gets none: that was decided, and is
not Halo's way. It follows Halo: Combat Evolved, as a community specification describes
it, with Ring's own numbers.

- *Who.* Every tick the nearest living enemy to the crosshair is chosen, if one is
  within the weapon's angles and ranges with nothing in the way. Friends, the dead, the
  fully camouflaged and any biped flagged `ignored_by_autoaiming` are never chosen. Nor
  is anyone while you ride in a vehicle.
- *Where on them.* The point up the middle of their body nearest to your aim, moved
  toward your aim by their `autoaim_width`.
- *Shots bend* toward that point, inside the weapon's `autoaim_angle` and
  `autoaim_range`, and never further from where you aimed than `deviation_angle`, or
  the autoaim angle if that is more.
- *The view is held* inside `magnetism_angle` and `magnetism_range`. The stick turns
  the view less near a target, by the globals' `magnetism_friction`, and while you move
  or turn, the view follows the target across by the globals' `magnetism_adhesion`.
- *How strongly.* At full strength out to `aim_assist_full_strength` of each angle and
  range, half to start, fading to nothing at the whole of it.
- *The crosshair turns red* when a shot would be bent at full strength. That shows
  with a mouse too, though nothing is bent.

A weapon with every angle at 0 gets no help, which is right for a vehicle's gun.

**Rumble.** A `damage_response` has four fields under Halo's names:
`low_frequency_vibrate_frequency` and `low_frequency_vibrate_duration` for the heavy
motor, and the same with `high` for the light one. Each fades over its own time. Being
hit shakes the controller by the response shown for the hit. Firing shakes it by the
weapon's `player_firing_response`, which is Halo's firing damage. Rumble only goes
out to the controller. Nothing in the simulation reads it. Everything shaking it at
once is added together and stopped at full, as in Halo.

**Recordings** made with a controller are kept as a mouse would have made them: each
tick holds where the view ended up. So a recording plays back the same on whoever it is
given to, and nothing helps them aim.

### Your own controls

How sensitive looking is, whether up is down, and what each button and key does are the
player's own settings. Halo keeps them in a player's profile. Here they are in one
file, which the game and Builder share:

```
%LOCALAPPDATA%\Ring Engine\controls.json
```

It is made the first time either program runs. Change it in the controls window, which
is described further down, or in one of these two ways.

**Edit the file.** It is read again within a second of being saved, while the game
runs. Anything in it that makes no sense is skipped and reported, in Builder's console
or the game's terminal.

```json
{
  "version": 1,
  "mouse": {
    "horizontal_sensitivity": 3,
    "vertical_sensitivity": 3,
    "invert_look": false,
    "buttons": { "left": "fire", "right": "grenade", "wheel": "swap_weapon" }
  },
  "controller": {
    "horizontal_sensitivity": 3,
    "vertical_sensitivity": 3,
    "invert_look": false,
    "stick_layout": "default",
    "dead_zone": 0.27,
    "buttons": { "a": "jump", "b": "melee", "x": "action", "right_trigger": "fire" }
  },
  "keyboard": { "W": "move_forward", "Space": "jump", "LeftCtrl": "crouch" }
}
```

**Or type in the console.** The first three are Halo's own console commands, and the
fourth is its script function. A change is written to the file straight away.

| Function | What it does |
|---|---|
| `(bind "controller" "b" "jump")` | Makes a button or key do something, in place of what it did |
| `(unbind "controller" "b")` | Makes it do nothing |
| `(print_binds)` | Lists what everything does, and the sensitivities |
| `(player0_look_invert_pitch true)` | Makes pushing up look down, for the mouse and the stick |
| `(look_sensitivity "controller" 5 4)` | Sets how fast a device turns the view, across and then up and down |
| `(controller_stick_layout "legacy")` | Sets which stick moves and which looks |
| `(controller_button_layout "boxer")` | Sets what every button of a controller does, by one of Halo 2's layouts |
| `(controller_dead_zone 0.2)` | Sets how far a stick must be pushed before it does anything |

- **Sensitivity** goes from 1 to 10 and starts at 3, as Halo's does. 3 turns at the
  speeds in the globals. For a controller the steps are Halo's: 1 is two thirds as
  fast and 10 a little over twice. For a mouse they are ours: 1 is half as fast and
  10 nearly three times.
- **Devices** are `controller`, `keyboard` and `mouse`.
- **A controller's buttons** are `a`, `b`, `x`, `y`, `left_stick`, `right_stick`,
  `left_shoulder`, `right_shoulder`, `left_trigger`, `right_trigger`, `dpad_up`,
  `dpad_down`, `dpad_left`, `dpad_right`, `start` and `back`.
- **A mouse's** are `left`, `right`, `middle` and `wheel`.
- **Keys** are named as in `W`, `Space`, `LeftCtrl`, `F1`, `Keypad0` and `UpArrow`.
- **What they can do:** `fire`, `grenade`, `jump`, `melee`, `action`, `reload`,
  `pick_up`, `swap_weapon`, `crouch`, `flashlight`, `zoom`, `move_forward`, `move_back`,
  `move_left`, `move_right`, and `none`. `action` picks up, gets in or uses if there is
  something to, and reloads otherwise.
- A button does one thing. The same thing may be on several buttons.
- In the file, a device's list of buttons is taken whole: a button left out of it does
  nothing. Leave the whole list out to keep the usual ones.
- `stick_layout` is one of the four in Halo: Combat Evolved. `default` moves with the
  left stick and looks with the right. `southpaw` is the other way round. `legacy` walks
  and turns with the left stick, and looks up and down and steps sideways with the
  right. `legacy_southpaw` is legacy the other way round.
- **Button layouts** are Halo 2's four. Each is the usual one with a few buttons
  changed, and choosing one sets every controller button at once:

  | Layout | What differs from `default` |
  |---|---|
  | `default` | Right trigger fires, left trigger throws a grenade, B is a melee, clicking the right stick zooms |
  | `southpaw` | The triggers the other way round |
  | `boxer` | Left trigger is a melee, and B throws a grenade |
  | `green_thumb` | Clicking the right stick is a melee, and B zooms |

  A layout is kept in the file as what each button does. Change one button by hand
  and it is no longer any of the four.
- **The controls window** shows all of this with sliders and lists: F1 in Game, and
  *View > Controls...* in Builder. The game waits while it is open. In it, *Add* puts
  the next key, mouse button or controller button you press on a control, and
  clicking one takes it off. The left mouse button works the window, so it is given
  a control from the mouse's own list.
- `dead_zone` is how far a stick must be pushed before it does anything, from 0 to 0.9.
  Past it the stick works up from nothing, so there is no jump. Raise it for a worn
  stick that drifts.

None of this is in the simulation or in a tag. It only changes the input that is made,
and the input is what a replay plays. The stick's sensitivity is the one thing the
simulation needs, to turn the view, so it travels with each tick's input.

## How it works

| Class | Job |
|---|---|
| `PlayerSystem` | Passes the player's input to their biped, and brings them back |
| `BipedSystem` | Walking, aiming, weapons, shields |
| `HudSystem` | The part of the display that [scripts](ringscript.md) control: text, the timer, markers, and what the player has done |
| `ProjectileSystem` | Flying, bouncing, hitting, exploding |
| `DeviceSystem` | Doors: moving, blocking, and opening by themselves |
| `PhysicsSystem` | Loose objects, and what bipeds walk into. The only code that uses Jolt. |
| `RayCaster` | What a line through the world hits first |
| `RecordingSystem` | Plays recordings back: reads the next tick of each and hands it to its unit |
| `RecordingStream` | How a recording is written down |
| `RecordingCheck` | Plays a recording again from its start, for Builder and for Tool |
| `PlayerView` | Mouse, keyboard and controller, first-person view, everything drawn over it, and which clips the player's arms play. Shared by Game and Builder. |
| `ControlSettings` | The player's own controls: sensitivity, and which button and key does what. Reads and writes their file. |

**A biped does whatever its controls say,** whoever set them. [Navigation](navigation.md)
fills in the same controls that the player does, and the rest of AI will too.

**The player's input is a small set of whole numbers per tick** (`PlayerInput`).
Recording those and the console commands is enough to replay a whole game. Besides
moving right and forward, it has an up axis for vehicles that rise and sink straight,
such as dropships. Bipeds ignore it, and nothing sets it from the keyboard yet.
It also says what made it, a mouse or a controller, and for a controller how hard the
stick is turning the view and how sensitive the player has it. So a replay turns the
view and helps the aim exactly as the game did.

**Particles are never stored.** Where each one is follows from the effect's seed and
age, so an explosion looks the same in a replay or after going back to a checkpoint.

**Projectiles do not use Jolt.** When two surfaces are equally near, its answer can
depend on things that are not saved. `RayCaster` always picks the lower slot. The
level's own [walls and floors](levels.md) are tested first, against their triangles, and
win a tie with any object.

## Not here yet

Characters [fight back](actors.md) and take cover, and [move their limbs](animation.md) to run, fire, reload
and aim, flinch when they are hit, and leave a [body](#dying-and-bodies) when they die.
Bodies are stiff: there are no ragdolls.
There is a [vehicle](vehicles.md) to drive and fight from, for the player and for actors.
Of Halo's damage rules,
shields that fail as they weaken and parts that can be shot off are not built. Of Halo's devices there are doors, switches and
platforms: no lights.
