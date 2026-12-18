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
| Avoid | Runs from a grenade, still shooting if it can |
| Cover | Goes to a firing position its enemy cannot see, and waits there |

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

**Grenades.** Every `grenade_check_time` it decides whether to throw one. It does not if
the target is out of range, a friend is too close, or too few enemies would be hit.

**Good sense.** The `actor` decides whether it holds its fire when a friend is in the way,
fires a burst at the place where it lost sight of someone, and how often it runs from a
grenade.

**Where it stands.** These decide how an actor uses its squad's
[firing positions](encounters.md):

| Tag | Setting | What it changes | Trooper |
|---|---|---|---|
| variant | `desired_combat_range` | The distance it likes to fight from | 8–20 m |
| actor | `combat_position_time` | How long it stays at one position | 4–9 s |
| actor | `guard_position_time` | The same, while guarding | 6–14 s |
| actor | `old_position_avoid_dist` | Its next position is at least this far from the last | 3 m |
| actor | `friend_avoid_dist` | It does not pick a position this close to a friend | 2.5 m |

**Cover.** An actor thinks about hiding when it gets into trouble, and makes up its mind
once each time.

| Tag | Setting | What it changes | Trooper |
|---|---|---|---|
| actor | `hide_shield_fraction` | It is in trouble when its shield is below this | 0.3 |
| actor | `cover_damage_threshold` | So is losing about this much health and shield within two seconds | 0.4 |
| actor | `dive_into_cover_chance` | The chance that it then hides | 0.8 |
| actor | `max_seek_cover_distance` | The furthest it goes to hide | 12 m |
| actor | `hide_behind_cover_time` | How long it stays hidden | 3–6 s |
| actor | `attack_shield_fraction` | It also waits for its shield to be above this | 0.8 |
| actor | `emerge_from_cover_chance` | The chance that it comes out when its time is up | 0.6 |
| actor | `pursue_shield_fraction` | It only goes looking for a lost enemy above this | 0.5 |

**Taking turns.** With `encounter_grenade_timeout`, nobody throws a grenade within 4
seconds of someone else in the same encounter.

**Rank.** A variant can have its own weapon, health, shield and damage. Actors reload, but
never run out of ammunition.

**How deadly is it?** With the trooper's numbers, one guard usually needs about 10 seconds
to kill a player who stands still, and 12 to 17 against one who keeps moving.

## Sides

Each biped has a `default_team`. Every side fights every other, except that `player` and
`ally` are friends, and `none` is nobody's enemy. The player's own biped is always on the
player's side, whatever its tag says.

## Seeing what they think

Tick *Senses* in Builder's Tool window, or just select an actor. The outline is what it can see.

- **Green:** suspects nothing. **Amber:** on guard. **Red:** in combat.
- **A thick line** goes to an enemy it can see.
- **A thin line ending in `?`** is where it only thinks one is.

## How it works

| Class | Job |
|---|---|
| `Senses` | Seeing and hearing. The only thing that may tell an actor where someone is. |
| `ActorSystem` | Decides what each actor does, and works its controls |
| `Combat` | Bursts, aim and grenades |
| `Positions` | Where to stand, and when to hide |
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

| Not here yet | Waiting for |
|---|---|
| Going berserk, panic, retreating | The next step of Phase 7 |
| Melee, crouching, diving | Animation, in Phase 8 |
| Noticing and using vehicles | Phase 10 |
