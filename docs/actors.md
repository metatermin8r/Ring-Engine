# Actors

How characters think: what they see and hear, what they remember, and how they fight.

## Three tags, as in Halo: Combat Evolved

| Tag | What it is |
|---|---|
| `biped` | The body: size, speed, health, weapons, and whose side it is on |
| `actor` | The mind: how far it sees and hears, and how quickly it reacts |
| `actor_variant` | The rank: which body goes with which mind, how it shoots, and what it carries |

Actors are placed in squads, which belong to [encounters](encounters.md). A biped placed
on its own just stands there.

## What an actor can tell

**Sight.** *Central vision angle* is straight ahead, where it sees the furthest and
notices quickest. Out to *max vision angle*, it sees less far and takes twice as long.
*Peripheral* vision is the corner of its eye: wide, but very short. Walls and crates block
sight, and other characters do not.

**Noticing takes time.** An enemy has to stay in view for the *perception time*. There is
one for when it suspects nothing, one for being on guard and one for combat. Duck back
out of sight in time, and it forgets.

**Hearing.** *Hearing distance* is how far away it hears a loud noise. How loud something
is belongs to whatever makes the noise:

| Volume | Carries | Used for |
|---|---|---|
| `quiet` | A quarter of the hearing distance | Running, bullets hitting things |
| `medium` | Just over half | The pistol |
| `loud` | All of it | The rifle |
| `shout` | Everywhere | Explosions |

Walls do not muffle sound. Standing still is silent.

**Shots.** It may notice one flying past, and always notices being hit. Either way, it
knows the direction but guesses no further than 15 m.

## What it does about it

| Action | When |
|---|---|
| Wait | Stands at its post and looks around |
| Return | Goes back to its post |
| Alert | Watches the place where it thinks something is |
| Search | Goes there, then looks around nearby |
| Fight | Shoots and throws grenades at an enemy it can see, moving between [firing positions](encounters.md) |
| Avoid | Runs from a grenade, or out of the way of a [vehicle](vehicles.md#running-into-people), still shooting if it can |
| Cover | Goes to a firing position its enemy cannot see, and waits there |
| Flee | Runs away without shooting back |
| Cower | Does nothing for a while after running away |
| Charge | Runs straight at its enemy, shooting |

- **It can be fooled.** It only knows what it saw or heard. A grenade in a far corner
  sends it to that corner.
- **It gives up** after the *target search time*. It stays on guard from then on, and so
  reacts faster. What it does next is up to [its squad](encounters.md).
- **Its post** is where it stands when its squad gives it nowhere to walk: where it was
  placed, where a fight left it, or where it was last sent. If it is busy with an enemy
  when it is sent somewhere, it goes there afterwards.
- **A player who takes control** of it does its thinking. It carries on once they let go.

## How it fights

**Bursts.** As in Halo, each burst starts beside its target and is dragged back towards it,
so enemies miss first and then close in. These settings are on the `actor_variant`:

| Setting | What it changes |
|---|---|
| `burst_duration`, `burst_separation` | How long it fires, and how long it waits in between |
| `burst_origin_radius`, `burst_return_length` | How far to one side a burst starts, and how far it comes back |
| `projectile_error` | How much its shots scatter |
| `target_tracking` | How well a burst follows someone who moves |
| `target_leading` | How well it aims ahead of them |
| `new_target_...`, `moving_...` | Multiply some of these against someone new, or on the move |

**Special fire.** As in Halo, a rank can fire its weapon another way now and then.
Its `special_fire_mode` says which:

- `overcharge`: it holds the first trigger for a whole burst and lets go when the
  burst ends, so a weapon that [charges](sandbox.md#rules-worth-knowing) fires
  charged. A burst shorter than the weapon takes to charge fires nothing charged, so
  give such a rank bursts that are long enough. Something that makes it let go early,
  such as a dive from a grenade, loses the charge.
- `secondary_trigger`: it fires the weapon's second trigger for the burst.

`special_fire_situation` says when it may: at an enemy it can see, at one it cannot,
or while it is on the move. Each burst that may be one is one `special_fire_chance`
of the time, and after one it waits `special_fire_delay`. `special_damage_modifier`
and `special_projectile_error` scale and scatter those shots on top of its usual.

An actor that taps the trigger, with a `rate_of_fire` above 0, never charges a
weapon by its ordinary fire. One that holds it, with 0, lets go at the end of each
burst, and a weapon that charges fires then.

The skirmisher, a trooper with a coil pistol, overcharges half its bursts at an
enemy it can see. One comes to the door of the test room with the second wave.

**Grenades.** Every `grenade_check_time` it decides whether to throw one. It does not if
the target is out of range, a friend is too close, or too few enemies would be hit.

**Melee.** A rank with a `melee_range` runs at an enemy it can see that comes within it,
and strikes when it is close enough, as in Halo: Combat Evolved. It swings on the run,
because a blow is harder the faster whoever throws it is going. It gives up if the enemy
gets beyond `melee_abort_range`, if it loses sight of them, or after the actor's
`melee_charge_time`, and then waits `melee_attack_delay` before trying again. Berserk,
it uses `berserk_melee_range` and `berserk_melee_abort_range` if they are set. The blow
is the biped's own, the same as a player's: see [the sandbox](sandbox.md).

| On the actor | What it does | Default |
|---|---|---|
| `melee_attack_delay` | The least time between one try and the next. For the player's enemies the [difficulty](sandbox.md#difficulty) changes it | 1.5 s |
| `melee_charge_time` | How long it runs at an enemy before giving up | 3 s |
| `melee_fudge_factor` | The gap between itself and its enemy at which it starts its swing, never more than its reach. 0 for the usual, four fifths of its reach between their middles | 0 |
| `melee_leap_range` | An enemy it is running at that is between these two distances may be leapt at | 0 and 0, for never |
| `melee_leap_velocity` | How fast a leap carries it over the ground | 0, for never |
| `melee_leap_chance` | The chance that it leaps, decided once each time it sets off | 0 |
| `melee_leap_ballistic` | How much of an arc a leap is. At 1 it comes down where its enemy was. Less is flatter, and comes down short | 0 |

**Leaping.** These are Halo: Combat Evolved's fields. An actor that is to leap runs
until its enemy is within its leap range, then leaves the ground at its leap velocity,
aimed at where the enemy is now. It swings as it comes within reach, and a blow thrown
after half a second in the air is the hardest there is. If it comes down short it runs
the rest of the way. It leaps at most once each time it sets off, and a flyer never
does. If its character has a `leap` [clip](animation.md) for the weapon it holds, that
is laid over as it leaves the ground. With none it is seen as falling.

**Crouching.** An actor crouches to be a smaller target when its `defensive_crouch_type`
says: `danger` for a few seconds after it is hurt, `low_shields` while its shield is
under half, `any_target` whenever it is fighting someone it can see. With
`crouch_when_guarding` it crouches while it stands guard, and with
`crouch_when_in_line_of_fire` while a friend who has just fired is aiming past it, the
player included. It only crouches standing still, and stands to go anywhere.

**Good sense.** The `actor` decides whether it holds its fire when a friend is in the way,
fires a burst at the place where it lost sight of someone, how often it runs from a
grenade, and how often it notices a vehicle about to run it over.

**Where it stands.** These decide how an actor uses its squad's
[firing positions](encounters.md):

| Tag | Setting | What it changes | Trooper |
|---|---|---|---|
| variant | `desired_combat_range` | The distance it likes to fight from | 8–20 m |
| actor | `combat_position_time` | How long it stays at one position | 4–9 s |
| actor | `guard_position_time` | The same, while guarding | 6–14 s |
| actor | `old_position_avoid_dist` | Its next position is at least this far from the last | 3 m |
| actor | `friend_avoid_dist` | It does not pick a position this close to a friend. Make it wider than a [big character](navigation.md#big-characters) is | 2.5 m |

**Cover.** An actor thinks about hiding when it gets into trouble, and makes up its mind
once each time.

| Tag | Setting | What it changes | Trooper |
|---|---|---|---|
| actor | `hide_shield_fraction` | It is in trouble when its shield is below this | 0.3 |
| actor | `cover_damage_threshold` | So is losing about this much health and shield within two seconds | 0.4 |
| actor | `dive_into_cover_chance` | The chance that it then hides. It throws itself the first couple of meters, if the way is clear | 0.8 |
| actor | `dive_off_ledges`, a flag | It dives even where that takes it over an edge. Without it, only onto ground it could have walked to. Halo's name | off |
| actor | `max_seek_cover_distance` | The furthest it goes to hide | 12 m |
| actor | `hide_behind_cover_time` | How long it stays hidden | 3–6 s |
| actor | `attack_shield_fraction` | It also waits for its shield to be above this | 0.8 |
| actor | `emerge_from_cover_chance` | The chance that it comes out when its time is up | 0.6 |
| actor | `pursue_shield_fraction` | It only goes looking for a lost enemy above this | 0.5 |

**Hiding behind crates.** An actor that hides takes the nearest place its enemy cannot see. That is a firing
position, or a place behind a crate that is marked for it, as in Halo 2. The crate's
model says where, with Halo 2's markers:

| Marker | What it is | The actor |
|---|---|---|
| `hint_bunker` | A place at the side of a crate low enough to shoot over | crouches there while it hides |
| `hint_corner_left`, `hint_corner_right` | A place by a corner of a crate tall enough to hide someone standing | stands there |

**Generate Crate Markers** puts these on a box: see
[navigation](navigation.md#generating-the-markers). In Lifeworker, a crate has a
**Generate markers** button that does the same for that one crate.

- It stands out from the crate's side by half its own width and 15 cm.
- The place has to be ground it can stand on, within `max_seek_cover_distance`, out of
  danger, hidden from where it thinks its enemy is, and further than
  `friend_avoid_dist` from any friend and from where any friend is walking to.
- A bunker is judged from a crouched actor's eyes, by the same test as seeing anyone.
  A crate lower than its crouched eye height hides it only from an enemy that is close
  or lower down, and is not chosen otherwise. A biped that cannot crouch is judged
  standing.
- Nothing is kept. Each tick an actor in cover that stands at a bunker marker crouches,
  so one whose crate is knocked away stands up.
- When its time in cover is up it stands, and goes back to a firing position.
- A squad with no firing positions to fight from does not take cover at all, behind
  crates or anywhere else, as before.

**Fighting from behind a crate.** With `cover_peek`, Halo 3's name, an actor that has
hidden behind a crate does not go back to a firing position when it comes out. It
fights from the crate for as long as it would stay at a firing position, its
`combat_position_time`.

- **At a bunker** it stands to fire and crouches again.
- **At a corner** it steps out past the end of the crate's side, to the left or right
  as the marker says, fires, and steps back behind it.
- It is up or out for its rank's longest `burst_duration` and three quarters of a
  second, then down or back for its longest `burst_separation`, a second at least. The
  count starts when it comes out of hiding, so it comes up at once.
- Down or back, it cannot see its enemy. It takes it that they are still there until
  it has been up and down once, and a second more, without seeing them. Then it goes
  looking, as anyone does.
- Hurt again, it hides again, at the same crate if that is still the nearest place.
- It only ever stands, crouches or walks, so it needs no clip. Halo's actors lean out
  with clips of their own.

**Destroying cover.** With `destroy_cover`, Halo 3's name, an actor whose enemy has gone
behind a crate that can be destroyed shoots the crate until it is gone.

- It applies while the actor is watching the place where it lost them, and its rank
  may fire its weapon.
- The crate is the first thing a shot would hit on the way to where they were last
  seen, or up to 3 m beyond, struck within 3 m of that place.
- It fires burst after burst at the crate's middle, and does not go looking while it
  has that to do, for up to 12 seconds after it last saw or heard them.
- The same actor, whose enemy is out of sight up on a [machine that can be brought to
  its knees](sandbox.md#giants), shoots the nearest leg of it instead. This one is
  ours: nothing we know of says Halo's actors do.

**Making cover.** With `knock_to_make_cover`, an actor in trouble that finds nowhere to
hide looks for a crate to make somewhere out of. Halo 2's design has actors knock
things over to create cover.

- The crate is a slab that lies flat and hides nobody, but would on its long edge.
  **Generate Crate Markers** marks the top and underside of such a crate.
- It has to be no more than three times the actor's weight, not `immobile`, and lying
  so that on its edge it would be broadside to the enemy.
- The actor goes to the long side of it away from its enemy, stands it up on its edge
  where it lay, steps in behind it and crouches.
- The crate is set on its edge, not shoved there, since a shove does not land a slab
  on its edge. Its `knock` clip is laid over.

What an actor does with either is ours. Halo's notes name the behaviours and no more.

**Nerves.** An actor that panics runs for its `retreat_time`, to firing positions away
from its enemy if its squad has any. Then it cowers for its `cowering_time`, and then it
is itself again, wherever it ended up. These are on the `actor`:

| Setting | What sets it off | Trooper |
|---|---|---|
| `leader_type`, `leader_killed_panic_chance` | Seeing one of its leaders die. A leader is anyone in its encounter whose `actor` tag is the one named. | The sergeant, 0.7 |
| `friends_killed_trigger`, `friend_killed_panic_chance` | Seeing this many friends die, and then each one more | 2, and 0.25 |
| `panic_damage_threshold` | Losing about this much health and shield within two seconds | 0.6 |
| flag `panic_in_groups`, `friends_retreating_trigger` | Seeing this many friends running | On, 2 |
| flag `panic_when_surprised` | An enemy turning up inside its `surprise_distance` | Off |

**Temper.** A berserk actor stops using firing positions and cover, ignores grenades,
never panics, and runs straight at its enemy, shooting. It calms down once it has nobody
left to fight.

| Setting | What sets it off | Trooper |
|---|---|---|
| `berserk_damage_threshold`, `berserk_damage_amount` | With this much health and shield left or less, one hit that takes this much | 0.25 and 0.15 |
| `berserk_proximity` | An enemy it can see this close | Off |
| flag `always_berserk_in_attacking_mode` | Having an enemy while its squad is attacking | Off |

The flags `always_charge_at_enemies` and `always_charge_in_attacking_mode` make it run at
its enemy the same way, but leave it its fear.

**Taking turns.** With `encounter_grenade_timeout`, nobody throws a grenade within 4
seconds of someone else in the same encounter.

**Rank.** A variant can have its own weapon, health, shield and damage. Actors reload, but
never run out of ammunition, and a weapon that heats up stops just short of overheating
in their hands, as in Halo. A battery never wears in their hands either. A rank with the
`active_camouflage` flag starts camouflaged.

**Camouflage.** How well an actor makes someone out is multiplied by how much of them
there is to see: all of them with no camouflage, none with it full. So someone fully
hidden is never noticed by sight, and firing or being hit shows them up for a while.

**How deadly is it?** With the trooper's numbers, one guard usually needs about 10 seconds
to kill a player who stands still, and 12 to 17 against one who keeps moving.

**Getting past things.** What an actor does about a crate in its way is on its tag: the
sizes of crate it ignores, knocks aside and jumps onto. With `vault_crouch` it jumps
over crates that are marked for it, and with `mount_crouch`, `hoist_crouch` and
`hoist_stand` it gets up onto them when it is stuck. With `knock_obstacle` it shoves a
crate over, and with `destroy_obstacle` it strikes one until it is gone. With
`knock_onto_target` it shoves a loose crate at an enemy it can see, when one is at arm's
length on the line between them and the enemy is within 8 m: the crate goes as hard as
the actor's weight makes it, hurts whoever it hits as any thrown crate does, and the
actor waits two seconds before doing it again. Halo 2's design names this and says no
more, so the rule is ours. An actor too big for the level's walkable area keeps
out of gaps it does not fit, and only picks firing positions it has a way to. See
[big characters](navigation.md#big-characters) and [vaulting](navigation.md#vaulting).

**Flyers.** An actor whose biped [flies](sandbox.md#flying) thinks like any other. What
differs is how it gets about: it flies straight to firing positions in the air, with no
navmesh. See [encounters](encounters.md#in-the-air) and
[navigation](navigation.md#flyers). It never crouches, and it shoots from the air only
if its variant has `can_shoot_while_flying`. It still tries to take cover, run from
grenades and flee, going wherever it has a clear way to. Idle, it hangs at its post. With
a `flight_wander_distance` on its actor tag it drifts about instead, as Halo 2's idle
flyers wander: every `flight_wander_time` it picks somewhere within that distance of its
post, a third as far up or down, that it has a clear way to. Its post does not move.

## Sides

Each biped has a `default_team`: `player`, `ally`, `enemy`, `outsider` or `guardian`.
`none` is nobody's enemy. The player's own biped is always on the player's side, whatever
its tag says.

As in Halo: Combat Evolved, every side fights every other unless an **allegiance** joins
the two. A level starts with one, between `player` and `ally`, and
[scripts](encounters.md) make and remove others, up to 8 at once. Joining is not passed
on: if allies make peace with outsiders, the player has not.

**Betrayal.** A player who kills friends is forgiven for a while and then not:

- Each kill counts against the player. At `betrayal_kills` in the level's `globals`, 2 to
  begin with, the allegiance breaks: everyone on both sides fights, not just who saw it.
- They forgive after the forgiveness time for each kill, which the `globals` give for
  each difficulty: 40, 60, 150 and 300 seconds to begin with.
- Hurting them while they are hostile starts the wait again.
- A kill that never reaches the limit is forgotten after the same wait.
- Only a player is blamed, and never for a damage effect flagged
  `cannot_cause_betrayals`. Friends who shoot each other by accident stay friends.

## Seeing what they think

Tick *Sight*, *Props* and *States* under *Show...* over the level in Builder, or just select an actor. The
outline is what it can see. The console can switch these too: see [Builder](builder.md).

- **Green:** suspects nothing. **Amber:** on guard. **Red:** in combat.
- **A thick line** goes to an enemy it can see.
- **A thin line ending in `?`** is where it only thinks one is.

Actors also say what they are doing. See [sound](sound.md).

## How it works

| Class | Job |
|---|---|
| `Senses` | Seeing and hearing. The only thing that may tell an actor where someone is. |
| `ActorSystem` | Decides what each actor does, and works its controls |
| `Combat` | Bursts, aim and grenades |
| `Positions` | Where to stand, and when to hide |
| `Morale` | When to run away, and when to charge |
| `ActorData` | One mind, in the same slot as its biped |
| `Prop` | What one actor believes about one enemy. It keeps track of up to 8. |

Each actor looks around 10 times a second, and they take turns. In the worst case tried, 64
actors facing each other among 1,500 objects, a whole tick took 1.2 ms.

## How this compares with Halo

The settings follow the [documented](https://github.com/Sigmmma/c20) ones of Halo: Combat
Evolved, by name where possible. The values are our own.

- **Our reading:** the documentation often gives only a name and a unit. How perception
  times, side vision and loudness work exactly is our interpretation. So are endless
  ammunition, and shooting while running from a grenade.
- **Not quite like a player:** actors have their own accuracy and damage, as in Halo. A
  player who takes control of one does not get them.

- **Leaders.** Halo's `leader_type` picks from a fixed list of its own kinds of character,
  each with its own decision code. Here it names an `actor` tag, and there is one set of
  behaviors for everyone.
- **A leap's arc.** Halo documents `melee_leap_ballistic` only as a number from 0 to 1.
  What it does here is our reading. So is how the difficulty's two melee rows combine
  with the actor's own delay, and `melee_fudge_factor` being a gap between two bodies.

| Not here yet | Waiting for |
|---|---|
| Getting out of a vehicle for any danger but the vehicle failing | Something published on what Halo's drivers leave for. Stepping out of a vehicle's way, and getting in, driving and firing from seats, are in [vehicles](vehicles.md) |
