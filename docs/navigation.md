# Navigation

How characters find their way around a level and walk there.

## Using it

1. Open the level in [Builder](builder.md) and choose **Scenario > Generate Pathfinding**.
2. Select a trooper, then **Ctrl+click** where it should go.
3. Save. The result goes in a `navmesh` tag beside the level.

*Paths*, under *Show...* over the level in Builder, draws where characters can walk in blue, and where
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

Two characters that meet at the same jump do not jump into each other. Whoever would take
off where someone else is about to land steps to one side and waits for them to come down
and move on. Whoever started first goes first.

### Generating the jumps

The obvious ones need not be placed by hand. In Builder, choose **Scenario > Generate
Jumps**. Tool does the same thing, and saves the level:

```
dotnet run --project src/Tool -- generate-jumps levels/demo.scenario
```

It looks out from every edge of the walkable area for somewhere to land, every 3 m
along the edge and up to 4 m out, and puts a jump there if:

- the least able biped in the level can make it one way or the other,
- the drop is no deeper than where falls start to hurt, or 5 m in a level with no fall
  damage,
- nothing solid is in the way, straight across at the height of the higher end and
  then straight down, and
- walking there instead is at least three times as far, and more than 6 m.

So it finds drops off ledges, hops onto platforms, gaps to cross and low walls to jump.
It then works out the pathfinding again, since jumps are part of it.

- A jump it made has `is_generated` on. Running it again replaces those, and leaves
  every jump placed by hand alone. Turn `is_generated` off on one to keep it.
- It does not put a jump within 3 m of another that joins the same two places.
- Only scenery and the level's own walls count as in the way. A crate in the way does
  not stop a jump being made.

This is ours. In Halo a designer draws every jump. No level that comes with the game
has had this run on it: that is for whoever builds the level to choose.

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

## Aboard a vehicle

Someone standing in a [vehicle that carries people](vehicles.md#a-hull-to-stand-in), and
told to go somewhere else in it, walks straight there. The navmesh is of the level and
knows nothing of the vehicle's floor, so it is not used: what is in the way stops them,
and after a while of getting nowhere they give up. Told to go somewhere outside, they
wait while the vehicle is moving faster than half a meter a second.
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
- **It goes round what stands alone.** With the straight line blocked and no hint that
  serves, it looks around where the line is first blocked, a little way out and then
  further, for one place with a clear line to it and a clear line on from it. That is
  one turn and no more: enough for a pillar, a beam or the end of a wall, and not for a
  maze, which needs a hint. A firing position whose group names the hint to come in by
  is only ever reached by that hint.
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

A big flyer needs nothing special. The balls swept along its way are as wide as it is,
so one 5 m across will not set off through a gap 4 m wide, and goes round what a small
one goes round. Give its actor a `friend_avoid_dist` wider than it is, or two will pick
firing positions that overlap.

## Big characters

There is one walkable area in a level, made for characters of the usual size, as in
Halo 2. A big character finds its way on the same one.

**Say that it is big.** A biped's tag has an `ai_size`, Halo 2's name: `tiny`, `small`,
`medium`, `large`, `huge` or `immobile`, with `default` counting as medium. A biped that
is `large` or `huge` is left out when **Generate Pathfinding** works out how much room
to leave, so it does not shut everyone else out of narrow places. What everyone must be
able to do, such as the highest step, still counts it. A level with nothing but big
bipeds in it is made to fit them.

A biped that is wide but does not say so is counted like any other, as it always was.

**It keeps out of gaps it does not fit.** The walkable area stops a trooper's half-width
short of every wall. Someone wider will not cross an edge of it that is narrower than
the room they still need, so a doorway too narrow for them is not on any way they find.
If that leaves no way, they go as near as they can and stop, at once, without pushing
at the doorway. The room they need is half the width of their body, or their actor's
`pathfinding_radius` if it has one, which is Halo's field.

**It turns corners wider.** Where its way bends round the end of a wall, the corner is
moved out by the room it still needs, as far as there is ground.

**It does not go under what it does not fit under.** A way found for someone taller
than the walkable area was made for is checked for room overhead, between the corners it
turns at. Where there is not enough, that place is shut to the search for 2 m either
side, as a shut door is, and the way is found again, up to three times. If it still
leads under something too low, it ends short of it, and the walker stops there at once.
Only what never moves counts: scenery and the level's own walls.

**It only chooses firing positions it has a way to.** Before an actor too wide or too
tall for the walkable area settles on a [firing position](encounters.md), the way there
is found. If there is none it takes the next best, up to three, and otherwise stays
where it is. Finding a way is the slow part of all this, so it is only done for them.

All of these are ours. Halo 2 keeps no room for size in its walkable area, and nothing
published says how its Hunters stay out of gaps. The width of an edge is only a guess at
the width of a gap: one that is crossed at a slant can still be tried and not fit, and
then the walker gives up after 8 seconds like anyone who is blocked. Room overhead is
checked along the straight line between corners, which over a dip in the ground runs
higher than a head does. A low beam wider than the search can be sent round in three
tries stops a tall one that could have walked round its end.

**What it does about things in its way** is its actor's choice, by size, as in Halo 2.
Crates and bipeds have an `ai_size`. Vehicles and switches are always gone round.

| On the actor | What it does | Default |
|---|---|---|
| `obstacle_ignore_size` | Crates and bipeds of this size and smaller are walked straight into, and shoved along as far as its biped's `push_force` can shove them | none |
| `obstacle_smashable_size` | Crates of this size and smaller are walked straight into, and knocked aside when it touches them. So is anyone on foot of such a size, friend or enemy | none |
| `obstacle_leap_min_size`, `obstacle_leap_max_size` | A crate it is stuck against is jumped onto only if its size is between these. With neither set, any crate it can jump onto | none |
| `pathfinding_radius` | The room it leaves between its middle and a wall. 0 for half the width of its body | 0 |

Nothing is planned for a crate it ignores or smashes: it happens on contact, which is
Halo 2's rule for cheap ways past. A crate marked `immobile` is never ignored, smashed
or jumped. A crate that is knocked aside goes ahead and to one side at one and a half
times the walker's speed, and at least 4 m/s, and can
[hurt whoever it hits](sandbox.md#being-run-over). How hard is ours.

Someone on foot who is knocked aside is thrown off their feet the same way, as a jump
would throw them, and carries on with whatever they were doing when they land. A biped's
`ai_size` is medium unless it says otherwise, so an actor that smashes medium things
knocks over troopers and the player alike. Knocking people aside is ours: Halo 2 says it
only of objects.

It hurts them only if the actor has a `trample_damage`: a damage effect done to each
person as they are thrown, friend or enemy, once each time. This is trampling, which
Halo 2 names.

Only an actor has these rules. A biped walked by a script with no actor goes round
everything, and is as wide as its body.

## Vaulting

An actor whose tag has the `vault_crouch` flag jumps over a crate in its way, where
others go round, if the crate says it can be vaulted there. Both halves are Halo 2's.

- **The crate says where.** Its model has a marker called `hint_vault_crouch`, Halo 2's
  name: a node called `#hint_vault_crouch` in the source file, or one added in
  Lifeworker. A crate can have several. One with no model, or no such marker, is never
  vaulted.
- **Nothing is planned.** The actor does not look for a marker. It vaults when the line
  it is walking passes within half a meter of one, the crate's top is higher than it
  can step and at least 15 cm lower than it can jump. Then it does not steer round
  the crate, runs at it, and jumps as late as still clears the near side.
- **It is an ordinary jump,** made by working the jump button, so a crate too deep to
  clear is landed on and walked off. If its character has a `vault`
  [clip](animation.md) for the weapon it holds, that is laid over the jump.

Halo's heights for the crouch and stand classes, which it keeps in `globals`, are not
used for a vault: how high the biped can jump decides.

**Mounting and hoisting** are Halo 2's last resorts, for when there is no way round.
Someone who has been stuck against a crate for half a second gets up onto it, if the
crate is marked for that and their actor does it.

| Marker on the crate's model | Flag on the actor | The crate's top is | What happens |
|---|---|---|---|
| `hint_mount_crouch` | `mount_crouch` | higher than a step, and at least 15 cm lower than it can jump | It jumps onto it, with its `mount` clip laid over |
| `hint_hoist_crouch` | `hoist_crouch` | within the globals' `hoist_crouch` range, 0.9 to 1.5 m as shipped | It is thrown just high enough to land on it, with its `hoist_crouch` clip laid over |
| `hint_hoist_stand` | `hoist_stand` | within the globals' `hoist_stand` range, 1.5 to 2.4 m | The same, with its `hoist_stand` clip |

The line it is walking has to pass within half a meter of the marker, as for a vault.
Once up, it walks on across the top and off the far side. A hoist is the one thing here
that a player could not do: nobody can climb, so it is thrown. That is ours. Halo's is
a clip that pulls the character up.

An actor with none of these flags still jumps onto any crate it can when it is stuck,
unless its leap sizes rule the crate out, as before. The same rules decide how someone
gets up who means to: see [onto crates](#onto-crates).

**Knocking over and destroying** are Halo 2's other two last resorts. They come after
the ones above, in this order, each time someone has been stuck for half a second:

| Flag on the actor | The crate | What happens |
|---|---|---|
| `knock_obstacle` | any that is not `immobile` | It is shoved at its top, away from them, as hard as their own weight would go at 3 m/s. A light crate goes over or flies. One much heavier than they are hardly moves. Its `knock` clip is laid over |
| `destroy_obstacle` | one with a `health`: see [the sandbox](sandbox.md) | With a weapon their rank may fire, they turn to it and shoot it until it is gone, standing still. Without, they melee it, again and again |

Neither needs a marker. Someone breaking their way through does not give up for getting
nowhere. For one that shoots, that holds once the crate has taken some damage. For one
that strikes, it holds as long as their melee does some damage from standing still,
which is its `damage_lower_bound`. If it does none, they give up after 8 seconds like
anyone.

The first shot is fired when they are stuck. After that they keep shooting, every tick
that a crate which has taken damage is right in front of them, whoever damaged it.

`destroy_obstacle` is Halo's name. Halo 2's design calls the other a knock, and says it
takes far more effort than smashing. How hard the shove is is ours.

In Builder, with *Paths* shown, each marker on a crate is drawn with Halo 2's letter and
color: a green V, an orange M and a blue H. Places to hide are a pale B for a bunker
and C for a corner, which are our letters.

### Generating the markers

Nobody has to place these on a plain box. In Builder, choose **Scenario > Generate Crate
Markers**. Tool does the same thing:

```
dotnet run --project src/Tool -- generate-crate-markers levels/demo.scenario
```

It goes through every kind of crate in the level, works out from the crate's shape what
can be done at it, and puts the markers on the crate's model. The models are saved at
once: they are not part of the level, and every level that uses the crate gets them.

| A box gets | If it is |
|---|---|
| `hint_vault_crouch` | at least 0.3 m tall, lower than the top of the globals' `hoist_crouch` range, and no more than 1.2 m deep the short way across |
| `hint_mount_crouch` | of that height, with a top at least 0.6 m each way to stand on |
| `hint_hoist_crouch` | within the `hoist_crouch` range, with room to stand |
| `hint_hoist_stand` | within the `hoist_stand` range, with room to stand |
| `hint_bunker` | 0.8 m to 1.6 m tall: low enough to shoot over standing up. One every meter along the foot of each side |
| `hint_bunker`, on its top and its underside | lower than 0.8 m, and at least that much from front to back: a slab that could be [stood on its long edge](actors.md#how-it-fights) to hide behind. These only count once it is on its edge and they face sideways |
| `hint_corner_left`, `hint_corner_right` | 1.6 m tall or more: tall enough to hide someone standing. One of each on every side, 0.3 m in from its ends |

The last two kinds are for [hiding behind the crate](actors.md#how-it-fights).
They go at the foot of its sides, each turned so that its +Z points out of the crate.

The others go across its top a meter apart, so that any line over the crate passes
within reach of one. A model holds 32 markers, so a very big crate gets them further
apart. Whether a particular biped can make the jump is still decided as it walks, from
how high it can jump.

- Running it again replaces the markers of these kinds that it made before, or that
  were placed in Lifeworker, and leaves every other marker alone.
- A model whose source file has markers of these kinds is left alone: its artist has
  spoken, as in Halo 2.
- A crate with no model has nowhere to keep markers, so it is given the ones for its
  shape each time a level starts, and nobody has to generate them. To choose them by
  hand, give the crate a model. A crate that is not a box has no flat top, and gets none.

This is ours. In Halo 2 an artist places every one of these by hand. The crate that
comes with the game has the markers this gives it.

A model's markers were only for drawing until now. A crate's vault markers are read by
the simulation when a level starts, so importing a crate's model again with its markers
moved changes what happens in the level, as changing any tag does.

## Onto crates

The walkable area knows nothing of crates, because they move. But the flat top of a box
that is lying still is somewhere to stand, and characters use it in three ways.

- **Sent to a place on a crate, they get up onto it.** That is `biped_walk_to`, a
  Ctrl+click in Builder, or an actor going after an enemy who is standing on one. The way
  leads to the ground beside the crate, at whichever side is nearest that they can get up
  by, and from there up onto its top and across it to the place.
- **From a crate's top, they get down by the side that leaves the shortest way** to
  wherever they are going next. Down is a step off the edge. Where that side is a ledge
  above the crate, it is a jump.
- **A crate between two heights is a way over.** With no way to somewhere on foot, or
  only a long way round, they look at the crates within 15 m of them. One that stands
  against a ledge, with a way up onto it from where they are and a way off it onto the
  ledge, is taken if that is shorter, counting 4 m for the trouble. A crate on open ground
  leads nowhere that walking round it does not, and is never taken.

How they get up is decided as it is when they are [stuck against a crate](#vaulting):

| The top is | They |
|---|---|
| no higher than a step | walk onto it |
| low enough to jump onto, on a crate with a `hint_mount_crouch` marker, and their actor has `mount_crouch` | jump, with the `mount` clip laid over |
| low enough to jump onto, and their actor's leap sizes allow the crate | jump |
| within a hoist range, with the marker and the flag for it | are thrown up, with that clip laid over |
| anything else | cannot get up. Sent to a place on it, they go to the ground nearest it |

- **A top** is one side of a `box` crate facing straight up, on a crate that is not
  moving, with room for whoever it is: three quarters of their width each way at least.
- **Each side has one way on and off:** the ground or the ledge beside it. That can be as
  far down as a fall does no harm, which is the globals' `harmful_falling_distance`, or
  5 m in a level with no fall damage. It can be as far up as they can jump. Nothing that
  never moves may be in the way. Other crates are not looked for.
- **Nothing is kept.** Every search works the tops out again, once a second, so a crate
  that is knocked away stops being a way at the next search. Someone sent to a place on a
  crate that has since gone goes to the ground under it.
- **Actors do not choose to fight from a crate.** Firing positions and places to hide are
  on the walkable area.
- Drivers and flyers have no use for any of this.

Halo 3 gives a crate a pathfinding policy, and its usual one adds the crate's own
surfaces to the walkable area. This is our smaller version of that, with no setting:
every box does it, while it is still. Getting up by a mount or a hoist is Halo 2's.
Planning one, where Halo 2 keeps them for a last resort, and the plain jump, are ours.

## Worth knowing

- **One size for everyone of the usual size.** The walkable area has room for the biggest
  biped in the level that is not [marked as big](#big-characters), and only goes where
  the least able one can follow.
- **Only scenery counts.** Crates can move, so characters walk around them as they go,
  or [get onto them](#onto-crates).
  A crate is walked round as a circle as wide as it is long. Someone whose way ends
  beside a long crate, inside that circle but outside the crate, walks right up to it.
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

- Walkable areas on things that move, such as a big lift's deck or a dropship's. A lift
  is only ridden from one end to the other.
- Jumps are not generated across a level's moving parts. A jump is a fixed link in the
  walkable area, and those move. Crates need none: see [onto crates](#onto-crates).
- Ways under what someone must [crouch](sandbox.md#crouching) to pass. The walkable
  area is made for someone standing.
