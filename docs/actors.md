# Actors and senses

How characters think: what they see and hear, what they remember, and what they do about
it. They do not shoot yet. That is the next step of Phase 7.

## Three tags, as in Halo: Combat Evolved

| Tag | What it is |
|---|---|
| `biped` | The body: size, speed, health, weapons, and whose side it is on |
| `actor` | The mind: how far it sees and hears, and how quickly it reacts |
| `actor_variant` | The rank: which body goes with which mind, and what sets it apart |

Place an `actor_variant` in [Builder](builder.md), not a biped. A biped on its own just
stands there.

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
| Fight | Faces an enemy it can see. For now, that is all. |

- **It can be fooled.** It only knows what it saw or heard. A grenade in a far corner
  sends it to that corner.
- **It gives up** after the *target search time*, and goes back to its post. It stays on
  guard from then on, and so reacts faster.
- **Its post** is where it was placed, or where a script last sent it. If it is busy with
  an enemy when it is sent somewhere, it goes there afterwards.
- **A player who takes control** of it does its thinking. It carries on once they let go.

## Sides

Each biped has a `default_team`. Every side fights every other, except that `player` and
`ally` are friends, and `none` is nobody's enemy. The player's own biped is always on the
player's side, whatever its tag says.

## Seeing what they think

Tick *Show senses* in Builder, or just select an actor. The outline is what it can see.

- **Green:** suspects nothing. **Amber:** on guard. **Red:** in combat.
- **A thick line** goes to an enemy it can see.
- **A thin line ending in `?`** is where it only thinks one is.

## How it works

| Class | Job |
|---|---|
| `Senses` | Seeing and hearing. The only thing that may tell an actor where someone is. |
| `ActorSystem` | Decides what each actor does, and works its controls |
| `ActorData` | One mind, in the same slot as its biped |
| `Prop` | What one actor believes about one enemy. It keeps track of up to 8. |

Each actor looks around 10 times a second, and they take turns. In the worst case tried, 64
actors facing each other among 1,500 objects, a whole tick took 1.2 ms.

## How this compares with Halo

The settings follow the [documented](https://github.com/Sigmmma/c20) ones of Halo: Combat
Evolved, by name where possible. The values are our own.

- **Our reading:** the documentation often gives only a name and a unit. How perception
  times, side vision and loudness work exactly is our interpretation.
- **Left out until they do something:** noticing vehicles, crouching, and shooting at
  where a target was last seen.
- **Simpler for now:** actors are placed one by one. Halo groups them into encounters and
  squads, which comes later in Phase 7.
