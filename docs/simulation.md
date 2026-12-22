# The simulation

How a level runs, and the rules that keep it exactly repeatable.

```
dotnet run --project src/Game -- levels/demo.scenario
```

## The pieces

| Class | Job |
|---|---|
| `Level` | A scenario tag made ready to run: names looked up, script compiled. Never changes. |
| `GameState` | The state block: everything that changes, in one fixed-size piece of memory |
| `ObjectSystem` | The only thing that creates and removes objects |
| `ScriptSystem` | Runs RingScript |
| `PhysicsSystem` | Wraps Jolt: loose objects, and what bipeds walk into |
| `PlayerSystem`, `BipedSystem`, `ProjectileSystem`, `EffectSystem` | See [the sandbox](sandbox.md) |
| `ActorSystem` | Thinks for characters. See [actors](actors.md). |
| `NavigationSystem` | Walks bipeds to places. See [navigation](navigation.md). |
| `World` | Ties them together: reset, update, edit, save, restore, checksum |
| `WorldClock` | Turns real time into ticks, and smooths motion between them for drawing |

## One tick

`World.Update` runs the systems in this order:

1. Scripts
2. The player's input is passed to their biped
3. Actors look, listen and decide what to do
4. Navigation works the controls of bipeds that are going somewhere
5. Bipeds walk, aim and fire
6. Projectiles fly, hit and explode
7. Physics moves everything loose
8. Effects that have finished are removed
9. Anything that has fallen out of the level is removed
10. The tick counter goes up

**The order affects the result**, so
changing it means raising `CurrentVersion` in `GameState`, which makes old saves
unusable.

## The state block

It is 1,088 KB, always, however busy the level is:

| Part | Holds | Size |
|---|---|---|
| Objects | 2,048 of any kind, scenery included | 96 KB |
| Details | 64 bipeds with the clip each is playing, 256 weapons, 256 projectiles, 256 effects, 32 machines | 28 KB |
| Navigation | Where each of the 64 bipeds is going | 12 KB |
| Actors | What each of the 64 bipeds thinks and remembers, what there is to hear, what was just said, and how each squad, platoon and encounter is doing | 102 KB |
| Scripts | See [RingScript](ringscript.md) | 210 KB |
| Physics | Up to 512 crates and dropped weapons moving at once | 640 KB |

Every checkpoint and rewind snapshot is a copy of it. Saving or restoring one takes
well under a millisecond.

To add state to a system, give it a `StateArray` or `DatumPool` and list it in the
system's `Sections`. It is then reset, saved, restored and checksummed with
everything else. Only plain numbers can go in, with no gaps between fields; the
engine refuses to start otherwise.

### Physics state

Jolt keeps its own state, so `PhysicsSystem` asks it for a copy when saving and hands
it back when restoring. Which bodies exist is not saved, because it follows from the
objects: each body's ID comes from its object's slot. Restoring first makes the bodies
match the objects, then gives Jolt its state. A body's kind must therefore depend only
on saved state and tags.

Three traps in Jolt and its binding, all avoided in `PhysicsSystem`:

- The body interface it returns is shared by every world on a thread. Ask for it each
  time, and never keep it.
- The default filters are new on every call, and leak if they are not kept.
- The top bit of a body ID belongs to Jolt. Setting it crashes.

### Handles

Anything stored from one tick to the next refers to objects by `DatumHandle`. When
an object is removed, its old handles stop working. Using one stops a debug build at
once; a release build gets a blank object that nothing else sees.

A save only loads into the same level. "The same" covers every tag that could
change how things play out, but not models and bitmaps.

## Keeping it repeatable

The same level, seed, player input and console commands must always give exactly the
same result. In simulation code (`Actors`, `Simulation`, `Objects`, `Navigation`, `Physics` and `Scripting`),
never use:

- the real time or the frame rate
- random numbers from anywhere but the state block
- the order of a dictionary or hash set
- anything from the window, renderer or editor

Five things check this:

- **100 runs in new processes:** CI runs
  `Tool check-determinism levels/demo.scenario`, with a pretend player fighting through
  the level. Half start from a snapshot.
- **100 replays** of a busy test level with recorded commands, in the test suite.
- **Firefights restored from dozens of moments,** with grenades in the air and crates
  falling, in the test suite.
- **A recorded baseline** in `src/Tests/Replays`, which notices when behavior
  changes at all.
- **A search of the source** for clocks and other sources of chance.

If you change behavior on purpose, the baseline test fails. Record a new one in the
same commit, and say so in the message:

```powershell
$env:RING_REBASELINE = 1; dotnet test src/RingEngine.slnx -c Release; $env:RING_REBASELINE = $null
```
