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
2. The player's input is passed to their biped. A controller's stick turns their view, and who their aim is helped toward is chosen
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

Before the first of these, loose things are cleared away if the physics state is
[nearly too big to save](#when-there-is-no-room). After the last, a checkpoint is taken
if one is due, and the physics state is measured for the next tick.

**The order affects the result**, so
changing it means raising `CurrentVersion` in `GameState`, which makes old saves
unusable.

## The state block

It is 1,218 KB, always, however busy the level is:

| Part | Holds | Size |
|---|---|---|
| Objects | 2,048 of any kind, scenery included, and how much damage each crate has taken | 104 KB |
| Details | 64 bipeds, living or dead, with the clip each is playing, 256 weapons, 256 projectiles, 256 effects, 32 machines, 16 vehicles | 32 KB |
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
[platform that carries riders](sandbox.md#lifts-and-platforms), or on the floor of a
[vehicle that carries whoever stands in it](vehicles.md#a-hull-to-stand-in), and in the
world otherwise. So an actor whose post is on a lift still has its post there when the
lift arrives, and one whose post is in a dropship's bay has it there wherever the ship
flies. A firing position or move position that a level places on a lift, or inside such
a vehicle where the vehicle is placed, is read the same way, through `World.At`: nothing
is stored for it, since where it sits on the lift or in the vehicle comes from the level.
`World.Keep` makes one and `World.At` reads one: nothing else should store a
bare position across ticks. An object's own position, a machine's home and things that
last one tick, such as a noise or a spoken line, are not places of this kind. An ordinary
vehicle carries no places: an actor would otherwise know where someone it had lost sight
of had been driven to.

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
without a player is always safe. No save of any kind is made of a dead player. A
stricter test, after Halo 2's, is [decided but not built](decisions.md).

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

The player's view goes back to where it pointed at the checkpoint. Nothing is shown on
screen but a line in the output.

`game_won` ends the level. Game stops running it, says so for three seconds, and starts
the level its scenario names in `next_level`, in the same world. With none named it
stays ended until Backspace starts it again. Builder shows that it was won, and if
someone is playing it, opens the next level after the same wait, asking first about
anything unsaved. A level won while nobody is at the controls stays open. The wait is
real time, kept outside the state block by `LevelEnding`.

`map_reset` is done by the level itself once the tick is over, with the seed it started
with, which the state block keeps. So a replay goes through it the same way. `map_name`
only leaves the level, as a request to the program running it: Game starts the level
and Builder opens it.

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

### When there is no room

Everything in the state block has a fixed amount of room. As in Halo: Combat Evolved,
there is no one rule for what happens when some of it runs out: each part has its own,
so that a shortage in one never shows up as a fault in another. Every rule goes by the
state block alone, never by what is drawn, so a level plays out the same however it is
watched.

| What | Room | When it is full |
|---|---|---|
| Objects of every kind | 2,048 | The new one is refused, and the console says so. A weapon or a crate first tries to make room as below |
| Bipeds, living and dead | 64 | The [body](sandbox.md#dying-and-bodies) that has lain longest gives up its place. With no body, the new one is refused |
| Weapons | 256 | A loose weapon that no player is near gives up its place. With none, the new one is refused |
| Crates and loose weapons | 512 moving at once | Something loose that no player is near gives up its place. With nothing, the new one is refused, and a weapon that was being dropped is removed |
| Projectiles | 256 | The new one is refused, and the console says so |
| Effects | 256 | One the game needs takes the place of one it does not. Any other is left out, and nothing is said: that is ordinary in a firefight |
| [Decals](sandbox.md#decals) | 2,048 | The new one takes the place of the one made longest ago, as in Halo |
| Machines, vehicles | 32, 16 | The new one is refused, and the console says so |
| The physics state | 672 KB | Loose things are cleared away before it gets there: see below |
| Breakable pieces of the level | 256 | Any more are solid for good |
| Noises, and lines spoken, in one tick | 64, 16 | The later ones are not heard |
| Who an actor keeps track of | 8 | It forgets whoever it sensed longest ago that it cannot see |
| Orders waiting for one actor | 8 | It does not take another |
| Markers, script sounds, looping sounds, recordings playing, sides joined | 16, 16, 8, 16, 8 | The new one is refused. A script that asked is told so |
| Titles on the screen | 4 | The oldest makes way |
| A script's nested expressions, and values it is holding | 64, 64 | That script stops, with an error on the console. The others carry on |
| Lists of objects in scripts | 48 | Those nobody holds are cleared out. If that frees none, the script that asked stops |
| Scripts, and globals | 128, 256 | The script file does not compile |

**"Loose" things go in a fixed order:** weapons before crates. Of the weapons, the one
that was dropped longest ago goes first, and one that nobody has ever held goes last,
since the level put it there. Crates go in the order of their places in the pool. One
that a player is within `body_garbage_distance` of stays, as a
[body](sandbox.md#dying-and-bodies) does.

**An effect the game needs** is one whose tag has the `required_for_gameplay` flag,
which is Halo: Combat Evolved's. It takes the place of the effect in the lowest place
that does not have the flag. So an explosion is always seen and heard, however many
sparks are in the air. If every effect there is has the flag, the new one is refused
and the console says so.

**The physics state** is the one part whose size is not known ahead. Jolt's copy of
itself is small while things are apart and grows as they touch: 512 crates landing in
one heap take it from 300 KB to 680 KB in a dozen ticks, which is all but the 672 KB
and 16 KB to spare that are set aside. A save that did not fit would fail part way
through. So after every tick its size is measured, and while it is within 96 KB of the
room there is:

- At least eight loose things are cleared away each tick, and more the further over it
  is: those no player is near first, in the order above, and then any.
- Nothing new that moves is made.

It ends as soon as the state is smaller again. In the heap of 512 crates, 55 are
cleared away and the rest stay. Measuring takes about a millisecond with that much
moving, so it is skipped while the level holds too few bodies for the state to be
anywhere near its limit, which is nearly always.

[Sounds](sound.md) are not in the state block, and have their own rule.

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
