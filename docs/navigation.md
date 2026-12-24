# Navigation

How characters find their way around a level and walk there.

## Using it

1. Open the level in [Builder](builder.md) and choose **Scenario > Generate Pathfinding**.
2. Select a trooper, then **Ctrl+click** where it should go.
3. Save. The result goes in a `navmesh` tag beside the level.

*Paths* in the Tool window draws where characters can walk in blue, and where
each is going in yellow. After the scenery, jumps or bipeds change, the area turns orange
and the bar along the bottom says so, which means it is time to generate it again. A busy
level 400 m across takes about two seconds.

A level's own [walls and floors](levels.md) are baked with its scenery. Importing them
generates the pathfinding as well, so that only needs doing by hand after scenery or
jumps change.

Tool does the same thing:

```
dotnet run --project src/Tool -- generate-pathfinding levels/demo.scenario
```

Scripts use `biped_walk_to`, `biped_stop` and `biped_is_walking`. See
[RingScript](ringscript.md).

## Jumps

Characters only jump where they are told they can. Pick *jump* under *Place*, click where
they take off, then click where they land. They jump both ways if they are able to, or
only one way if *Is one way* is ticked. Use a one-way jump to let them drop off a ledge.

Jumps that are too high or too far are left out, and the console says which.

## Worth knowing

- **One size for everyone.** The walkable area has room for the biggest biped in the
  level, and only goes where the least able one can follow. One giant shuts everyone out
  of narrow places.
- **Only scenery counts.** Crates can move, so characters walk around them as they go.
- **If there is no way,** they go as near as they can and stop. If something blocks them
  for 8 seconds, they give up.
- **Actors have minds of their own.** Sending one somewhere gives it a new post. If it is
  busy with an enemy, it goes there afterwards. A squad on patrol walks its
  [move positions](encounters.md) without being sent. See [actors](actors.md).
- **The player always wins.** Taking control of a biped stops it walking on its own.

## How it works

| Class | Job |
|---|---|
| `NavmeshBaker` | Turns scenery into a navmesh, using DotRecast |
| `NavmeshSource` | Everything in a level that the navmesh depends on, to notice when it is out of date |
| `Navmesh` | The finished mesh. Never changes. |
| `PathFinder` | Finds a path, then the corners to turn at |
| `NavigationSystem` | Walks bipeds along their paths, by working their controls |
| `NavmeshRenderer` | Draws the walkable area |

**DotRecast only does part of the job.** It bakes the mesh and answers simple questions,
such as where the nearest place to stand is. The path search is our own, for the reasons
in [the spike](../spikes/pathfinding-determinism/README.md). A test fails if anything
uses the parts we ruled out.

**The baker works on one thread.** On several, the pieces come out in a different order
each time, and so do paths.

**Walking uses the same controls as a player,** so a trooper can do nothing that you
could not. `WalkData` holds where each is going and its next 8 corners. It is in the
state block, so a checkpoint can catch someone halfway through a jump.

**Paths are found again once a second** for anyone walking. If many are needed at once,
some wait a tick, which keeps every tick short.

**Doors are not part of the navmesh.** It is never cut while a level runs. A
[door](sandbox.md) marked as a pathfinding obstacle is a rectangle the search will not
lead across, asked for afresh every tick. Paths are found again once a second, so
everyone learns that a door has shut or opened within that time. Whoever is standing in
the doorway can still plan a way out.

## Not here yet

- Walking onto [lifts](sandbox.md#lifts-and-platforms) and other moving surfaces, which need
  walkable areas of their own and a link that says "wait for the lift". Until then an
  actor rides a lift only if it is standing on it, and a lift's tag should set
  `pathfinding_obstacle` so that nobody plans a way under it. The places a walker keeps
  are already [framed](simulation.md#the-state-block), so a path made on a lift will go
  with it.
- Choosing to vault, smash or trample things in the way. A trooper that gets stuck on a
  crate just tries to jump onto it.
- Two troopers that meet head-on at the same jump can block each other until both give up.
