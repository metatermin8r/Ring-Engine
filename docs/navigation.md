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

## Lifts

Characters take a [lift](sandbox.md#lifts-and-platforms) by themselves. Nobody places
anything for it. **Generate Pathfinding** links every platform that is an `early_mover`:
from the ground beside where it is shut to the ground beside where it is open, on
whichever of its four sides has somewhere to stand about level with its top. It says so
if a lift has nowhere to stand at one end, and leaves that lift out.

Taking one goes by the steps Halo 2's design gives a lift link:

1. Walk to the place beside the lift.
2. If the lift is at the other end, at rest, with nobody on it, send for it. A lift with
   no switches comes for whoever stands here. One that has
   [switches](sandbox.md#switches-and-device-groups) comes only for a switch: go to one
   that would bring it, within five meters, use it, and come back.
3. Wait until it is here and still, then walk onto it and send it. A lift with no
   switches goes for whoever stands in its middle. One that has switches goes only for
   a switch: stand at the edge nearest one that would send it, and use it.
4. Stand on it until it stops at the far end. Anyone else aboard when it sets off rides
   too. If it turns back or comes back by itself, send it again.
5. Walk off to the place beside that end, and carry on from there.

**A lift that has switches is worked by its switches and nothing else.** A lift shares
its position with its switches through a device group, so this is the same for a player
and for everyone else. It gives a level two ways to shut a lift to characters: take the
power from the lift, or from its switches.

**Nobody plans a way by a lift they cannot take.** That is a lift that has no power, a
lift whose switches all have no power, and for a biped whose tag has
`cannot_use_switches`, any lift that has switches. Such a lift is left out of their
path search, so they go another way or stop as near as they can, at once. They do not
walk to it and wait.

The bake cannot see power, but it can see where switches are. **Generate Pathfinding**
says so if a lift has switches and none of them can be reached at one of its ends, both
from beside the lift and from on it. Such a lift is still linked, and anyone who tries
it from that end waits their 45 seconds and gives up.

A ride counts as 12 meters of walking when a path is chosen, so stairs nearby win.
Someone who is knocked off finds a new way from where they land, and anyone gives up on
a lift after 45 seconds. A vehicle's driver does not take lifts. Someone who is told to
go somewhere while standing on a lift waits for it to stop, then leaves by the place
beside the end it is at.

The lift's top is not part of the navmesh. Nobody fights from a lift by choosing to walk
onto one: they stand on it only to ride. A [firing position](encounters.md) placed on a
lift is on the lift wherever it goes, as in Halo 2, and so is a squad's move position.

## Gates that a switch opens

A [door](sandbox.md) that takes its position from a device group does not open for
whoever comes. If its tag makes it a pathfinding obstacle and it is shut, nobody plans a
way through it. When that leaves someone with no way to where they are going, or only a
long way round, they look for a switch that would open it: one in the same group, with
power, that they can walk to. They go to it, use it, wait for the door to open, and
carry on.

This is our own. In Halo only a player works a control, and the nearest thing is the
"press a button" step of Halo 2's lift link. So it is kept narrow:

- **Only when it is shorter.** A switch is judged by the walk to it, the walk on from
  there with that door open, and 8 meters for stopping and waiting. It is used if
  that comes to less than the way there is without it. Nobody asks at all unless the
  way they have is more than half as long again as a straight line, plus those 8 meters.
- **Only a door marked `pathfinding_obstacle` and `but_not_when_open`.** Any other shut
  door looks like open ground to the search, as it always has, and they walk up to it
  and stop.
- **Anyone on foot does it, friend or enemy,** unless their biped's tag has
  `cannot_use_switches`. That flag is ours. Such a biped takes no
  [lift that has switches](#lifts) either, and as a player is not offered one. To keep a gate shut against everyone,
  take the power from its switch: a switch with no power opens nothing.
- They wait up to ten seconds for the door, then think again.

A switch is a post standing in the open, which the navmesh knows nothing of. Walkers go
round one as they go round a crate.

Halo's own flag for who opens doors is on the unit: `cannot_open_doors_automatically`.
A biped with it does not open a [door that opens by itself](sandbox.md#doors).

## Flyers

A biped that [flies](sandbox.md#flying) does not use the navmesh. It goes straight to
where it is sent, which can be anywhere, in the air or not. This is the design Halo:
Combat Evolved and Halo 3 point to: no search and no flight graph.

- **It only sets off with a clear way.** Balls as wide as the flyer are swept along the
  line, one above another to its height. If scenery, a shut machine or the level's walls
  are in the way, it does not go, and an actor picks somewhere else.
- **It steers round what moves.** On the way it looks a little ahead. If a crate, a
  vehicle or someone else is there, it tries eight ways round, over the top first.
- **Flight hints take it through awkward places.** A flight hint is a list of points
  drawn by hand, as in Halo 2 and 3. When the straight line is blocked, the flyer goes
  onto a hint at a point it can fly straight to, along the list, and off at a point with
  a clear line to where it is going. Each hint is tried by itself and the shortest way
  wins. Hints are flown in either direction. Nothing joins one hint to another.
- **It gives up like anyone.** Eight seconds with nothing gained, and it stops.

Flight hints are the scenario's `flight_hints`: up to 16, of up to 16 points each. In
Builder, choose **AI > Flight hints**, pick *flight hint point* under *Place*, and click
one place after another. Each point goes in 2 m above where you click: lift it with the
move handle. With a point selected, the next click adds one after it in the same hint.
With anything else selected, it starts a new hint. Deleting a hint's last point removes
the hint. They are drawn in yellow.

An encounter can name one hint as the way in to a group of its firing positions: see
[encounters](encounters.md#in-the-air).

A flyer with nothing to do hangs at its post, or drifts about it if its actor tag has a
`flight_wander_distance`: see [actors](actors.md).

The navmesh is not made to fit flyers. A level's walkable area is sized by the bipeds in
it that walk.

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
state block, so a checkpoint can catch someone halfway through a jump, a ride on a lift
or a walk to a switch.

**Paths are found again once a second** for anyone walking. If many are needed at once,
some wait a tick, which keeps every tick short.

**Doors are not part of the navmesh.** It is never cut while a level runs. A
[door](sandbox.md) marked as a pathfinding obstacle is a rectangle the search will not
lead across, asked for afresh every tick. Paths are found again once a second, so
everyone learns that a door has shut or opened within that time. Whoever is standing in
the doorway can still plan a way out.

## Not here yet

- A flyer squeezing past scenery by steering. Scenery in the straight line means a hint
  or nothing.
- Walkable areas on things that move, such as a big lift's deck or a dropship's. A lift
  is only ridden from one end to the other.
- Choosing to vault, smash or trample things in the way. A trooper that gets stuck on a
  crate just tries to jump onto it.
- Two troopers that meet head-on at the same jump can block each other until both give up.
