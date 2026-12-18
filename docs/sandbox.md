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
  └── projectile (its grenade)
```

| Type | What it is |
|---|---|
| `biped` | Something that walks: size, speed, jump, health, shield, and what it carries |
| `weapon` | What it fires, how fast, how accurately, and how much it holds |
| `projectile` | How it flies, and whether it goes off on impact or on a timer |
| `damage_effect` | How much it hurts, how hard it pushes, and how far an explosion reaches |
| `effect` | Bursts of particles, a [sound](sound.md), or both |

To make a new weapon, open a similar one in [Lifeworker](tags.md), or copy its file,
and change the numbers. A shotgun is a rifle with `projectiles_per_shot` at 8, a wide
`error_angle` and a slow `shots_per_second`. A rocket is a slow projectile with
`detonation_damage` and an explosion.

A level needs a `player` and at least one player start. [Builder](builder.md) places
starts, bipeds and weapons.

## Rules worth knowing

- Shields take damage first, and come back after a few seconds without being hurt.
  Health does not come back.
- Shots start at the eyes, so they go exactly where the crosshair points. They are
  only drawn coming out of the barrel.
- Weapons get less accurate while they keep firing, and settle when they stop. Short bursts
  hit more.
- Nothing can hit whoever fired it, until it has bounced.
- Explosions fade with distance and are stopped by solid scenery, but not by crates.
- A biped drops its weapons when it dies. The player comes back after three seconds.
- Anything that falls 60 m below the lowest scenery is removed.

## Scripts

Scripts can use `object_health`, `object_damage` and `object_push` on named objects.
See [RingScript](ringscript.md).

## How it works

| Class | Job |
|---|---|
| `PlayerSystem` | Passes the player's input to their biped, and brings them back |
| `BipedSystem` | Walking, aiming, weapons, shields |
| `ProjectileSystem` | Flying, bouncing, hitting, exploding |
| `PhysicsSystem` | Loose objects, and what bipeds walk into. The only code that uses Jolt. |
| `RayCaster` | What a line through the world hits first |
| `PlayerView` | Mouse and keyboard, first-person view, crosshair. Shared by Game and Builder. |

**A biped does whatever its controls say,** whoever set them. [Navigation](navigation.md)
fills in the same controls that the player does, and the rest of AI will too.

**The player's input is a small set of whole numbers per tick** (`PlayerInput`).
Recording those and the console commands is enough to replay a whole game.

**Particles are never stored.** Where each one is follows from the effect's seed and
age, so an explosion looks the same in a replay or after going back to a checkpoint.

**Projectiles do not use Jolt.** When two surfaces are equally near, its answer can
depend on things that are not saved. `RayCaster` always picks the lower slot.

## Not here yet

Characters [fight back](actors.md) and take cover. One with clips [stands and runs](animation.md), but none
of them moves its arms to fire or reload yet, and the demo's trooper has no clips at all.
There is no melee, crouching or falling damage.
