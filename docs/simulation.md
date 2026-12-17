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
| `World` | Ties them together: reset, update, edit, save, restore, checksum |
| `WorldClock` | Turns real time into ticks, and smooths motion between them for drawing |

## One tick

`World.Update` runs the systems in this order:

1. Scripts
2. The tick counter goes up

Physics, characters and AI will join this list. **The order affects the result**, so
changing it means raising `CurrentVersion` in `GameState`, which makes old saves
unusable.

## The state block

It is 286 KB, always, however busy the level is: 2,048 object slots and the
scripts. Every checkpoint and rewind snapshot is a straight copy of it.

To add state to a system, give it a `StateArray` or `DatumPool` and list it in the
system's `Sections`. It is then reset, saved, restored and checksummed with
everything else. Only plain numbers can go in, with no gaps between fields; the
engine refuses to start otherwise.

Anything stored from one tick to the next refers to objects by `DatumHandle`. When
an object is removed, its old handles stop working. Using one stops a debug build at
once; a release build gets a blank object that nothing else sees.

A save only loads into the same level. "The same" covers every tag that could
change how things play out, but not models and bitmaps.

## Keeping it repeatable

The same level, seed and console commands must always give exactly the same result.
In simulation code (`Simulation`, `Objects` and `Scripting`), never use:

- the real time or the frame rate
- random numbers from anywhere but the state block
- the order of a dictionary or hash set
- anything from the window, renderer or editor

Four things check this:

- **100 runs in new processes:** CI runs
  `Tool check-determinism levels/demo.scenario`. Half start from a snapshot.
- **100 replays** of a busy test level with recorded commands, in the test suite.
- **A recorded baseline** in `src/Tests/Replays`, which notices when behavior
  changes at all.
- **A search of the source** for clocks and other sources of chance.

If you change behavior on purpose, the baseline test fails. Record a new one in the
same commit, and say so in the message:

```powershell
$env:RING_REBASELINE = 1; dotnet test src/RingEngine.slnx -c Release; $env:RING_REBASELINE = $null
```
