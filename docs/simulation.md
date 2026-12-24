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
| `VehicleSystem` | See [vehicles](vehicles.md) |
| `ActorSystem` | Thinks for characters. See [actors](actors.md). |
| `NavigationSystem` | Walks bipeds to places. See [navigation](navigation.md). |
| `World` | Ties them together: reset, update, edit, save, restore, checksum |
| `WorldClock` | Turns real time into ticks, and smooths motion between them for drawing |

## One tick

`World.Update` runs the systems in this order:

1. Scripts
2. The player's input is passed to their biped
3. The display's timer counts down, and what the player did with the controls is noted
4. Actors look, listen and decide what to do
5. Navigation works the controls of bipeds that are going somewhere
6. Machines move
7. [Vehicles](vehicles.md) move, before anyone riding in them does
8. Bipeds walk, aim and fire
9. Projectiles fly, hit and explode
10. Physics moves everything loose
11. Effects that have finished are removed
12. Anything that has fallen out of the level is removed
13. The tick counter goes up

**The order affects the result**, so
changing it means raising `CurrentVersion` in `GameState`, which makes old saves
unusable.

## The state block

It is 1,195 KB, always, however busy the level is:

| Part | Holds | Size |
|---|---|---|
| Objects | 2,048 of any kind, scenery included | 96 KB |
| Details | 64 bipeds, living or dead, with the clip each is playing, 256 weapons, 256 projectiles, 256 effects, 32 machines, 16 vehicles | 30 KB |
| Navigation | Where each of the 64 bipeds is going, and how far it has got with a jump, a lift or a switch | 19 KB |
| Actors | What each of the 64 bipeds thinks and remembers, what there is to hear, what was just said, how each squad, platoon and encounter is doing, which sides are joined, how each conversation is going, and what scripts have ordered each to do | 152 KB |
| Scripts | See [RingScript](ringscript.md) | 210 KB |
| Physics | Up to 512 crates and dropped weapons moving at once, and the 256 pieces of a level that can break | 672 KB |

**Places that are remembered ride with what they are on.** Every place the block keeps
from one tick to the next is a *framed position*, as in Halo 2: a point in some object's
own space, with that object's handle, or a point in the world when the handle is none.
That covers an actor's post, what it is curious about, what it flees from, where it
last aimed, where it thinks each enemy is and the firing position it last left; where a
walker is going, each corner of its path and where it last was; and where the camera
set off from. A place is kept on an object when it is on or just above a
[platform that carries riders](sandbox.md#lifts-and-platforms), and in the world
otherwise. So an actor whose post is on a lift still has its post there when the lift
arrives. A firing position or move position that a level places on a lift is read the
same way, through `World.At`: nothing is stored for it, since where it sits on the lift
comes from the level. `World.Keep` makes one and `World.At` reads one: nothing else should store a
bare position across ticks. An object's own position, a machine's home and things that
last one tick, such as a noise or a spoken line, are not places of this kind. Vehicles
do not frame anything yet.

It also holds the part of the display that scripts control: what is hidden, the help
and objective text, the timer, up to 16 markers, what the player has done with the
controls, and which weapon the pick-up button would take. How any of it is drawn is
never stored.

It holds the sounds that scripts have started, up to 16, with when each began and when
it ends.

It holds what scripts have asked of the camera and the screen for a
[cutscene](ringscript.md): whether one is running, which camera point the camera is
going to, where it set off from and when it arrives, a fade, the bars, up to four
titles, and whether the player's controls are on. Drawing works the view out from
that. So a checkpoint taken part way through a cutscene brings it back as it was.
Skipping a cutscene is not in it: that only runs ticks faster, without drawing them,
which the level cannot tell from being watched.

It also holds how hard the level is. That is set when the level starts and never
changes after, so a checkpoint or a snapshot is always of one difficulty.

Every checkpoint is a copy of it. Saving or restoring one takes well under a
millisecond.

To add state to a system, give it a `StateArray` or `DatumPool` and list it in the
system's `Sections`. It is then reset, saved, restored and checksummed with
everything else. Only plain numbers can go in, with no gaps between fields; the
engine refuses to start otherwise.

### Checkpoints

A checkpoint is a copy of the whole state block, taken between two ticks. Scripts ask
for one with the [save verbs](ringscript.md), in Halo's three kinds: now, as soon as it
is safe but only for 8 seconds, or as soon as it is safe however long that takes.

**Safe** means the player is alive and standing on something, has not been hurt in the
last 3 seconds, and no enemy has seen or heard them in the last 3 seconds. A level
without a player is always safe. No save of any kind is made of a dead player.

When the player dies, the level goes back to its last checkpoint three seconds later.
Everything goes back: objects, actors and what they know, scripts and where each had
got to, the random numbers, and the tick itself. A level that has never saved keeps the
old way, and the player comes back at a start with everything else as it is.

There are two checkpoints, the latest and the one before. Going back within 15 seconds
of a checkpoint is a quick one. The fifth quick one in a row gives up on that checkpoint
and goes to the one before, as Halo 3 does, so a save made in a hopeless spot is not a
trap.

A few things must not go back, or a revert would forget that it had happened: which
checkpoints exist, how many reverts there have been, how many ticks have been played,
and whether the level is won. They are a small part of the state block that snapshots
save and checksums cover, but that going back leaves alone. `World.Saves.Played` is
the count of ticks that never goes back. Anything that runs a level for a set time
should count with it.

The two copies cannot be inside the block they are copies of, so `SaveSystem` keeps
them beside it. `World.Save` writes the block and both copies, which is why a snapshot
is three times the size of the block. Restoring a snapshot brings its checkpoints with
it.

Editing the level in Builder, or reloading a tag, drops both checkpoints, because they
would bring the old level back. So does a reset.

Not built: what the player sees is not put back. The view still points where the mouse
left it, and nothing is shown on screen but a line in the output. Nothing follows
`game_won`, since there is no next level to go to.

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

## Allocating nothing

A level allocates nothing on the heap while it runs: everything it needs is in the state
block already (Law 2). Tests check this with `SteadyState.AssertNoAllocation`, which
does some work thirteen times and asks that the last ten allocated nothing, bar one.

Two things to know when writing simulation code or such a test:

- **A static table is made the first time it is needed.** A
  `static readonly` array, list or object is created by .NET when its class's statics
  are first touched, and that can be in the middle of a tick. For a table of numbers,
  write a property that gives a `ReadOnlySpan` of them instead, as `WaysRound` in
  `Orders.cs` does: those are read straight from the program and never allocated.
  Anything else belongs to its system and is made when the system is.
- **The count of bytes allocated can jump for no reason of ours.** While a background
  garbage collection is under way, the count for a thread that allocated nothing can
  go up by a few kilobytes. `AssertNoAllocation` guards against it by collecting
  before each measurement. Measuring with
  `GC.GetAllocatedBytesForCurrentThread` by hand does not, and will fail now and then.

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
