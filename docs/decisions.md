# Decided, not built yet

Designs the developer has settled but nobody has built. Each follows Halo where Halo's
way is known; where it is not, the rule here is Ring's own and says so. The research
behind them is in the [knowledge base](knowledge-base.md).

When one is built, describe it in the doc named beside it and delete it here. Only
pickups need a change to the constitution, and that waits until the first one is built.

## Checkpoints and cutscenes (Phase 9)

**Checkpoints.** **Built**: see [simulation](simulation.md). What is left is rewind,
which is shelved along with saved films until the developer brings them back.

- Rewind keeps its own ring of snapshots, one a second: about 1 MB each, 32 MB for 30 s.
- Rewind cannot go back past a change that is not in the recorded input: a tag edited or
  reloaded, a console command, possessing a biped, or an edit in Builder. The change drops
  the snapshots before it, and the ring starts again from just after it. This is ours.

**A stricter test for when it is safe to save.** Not built; agreed on 2026-12-26. Ring's
test follows Halo 2's, whose rules are in full in the
[knowledge base](knowledge-base.md). It is for the two kinds of save that wait. When
built, describe it in [simulation](simulation.md). Distances are Halo's, in meters.

- Three good checks in a row are needed, a third of a second apart. A bad one starts the
  count again. The count and the time of the next check go in the save request, so they
  are in the state block.
- Not within 10 seconds of the last checkpoint.
- Not while the player is dead, in the air, or has an empty shield that is not yet
  refilling. Flyers stay exempt from the test for being in the air, which is ours.
- Not while a projectile is in flight or a fuse is burning anywhere in the level, or an
  effect that is a danger reaches the player.
- Not while any active character is throwing, striking or falling dead.
- Not while a player on foot has a vehicle within 30 m moving at 3 m a second or more,
  or a wreck within 30 m that is about to explode.
- Not with an awake enemy within 12 m; nor within 46 m if it sees, or has just lost, the
  player it is after; nor within 37 m if it saw the player in the last 3 seconds, or 5 if
  it is after them. Halo 2 raises the 46 m for some weapons, and counts some kinds of
  enemy only within 12 m.
- This changes when levels save, so replays that save need a new baseline.

**Cameras and cutscenes.** **Built**: see
[simulation](simulation.md) and [RingScript](ringscript.md). What was decided:

- Aiming stays in the state block. The view camera is drawing only.
- A scripted camera's state is in the block: which camera point, how far a blend has
  got and how long is left. Drawing works out the view from it.
- Cutscenes run in the live game, as in Halo: Combat Evolved, so checkpoints and rewind
  cover them.
- Skipping a cutscene runs the simulation forward behind a fade, without drawing, until
  the cutscene ends. The world is then exactly as if it had been watched. If long
  cutscenes make skipping slow, that comes back to the developer.

**Music around reverts.** **Built**: see [sound](sound.md#looping-sounds-and-music), but
for ambience, which waits for sound environments. Those go by cluster, as in Halo, so
they wait for portals from Ptah (decided 2026-12-25).

- What a script asked for is in the block: which looping sound, from which source,
  playing or stopping, the alternate flag, the volume scale and the tick it started.
  Which piece of it is playing, and how far a fade has got, is sound only and rebuilt
  after a restore.
- After a revert, a piece still asked for fades back in from its loop, without its
  intro, as Reach's resume does. One whose time limit had run out stays silent.
- Ambience fades back in after a revert, but not during a cutscene skip.
- Music is started by scripts and designers, never by the fight, as in every Halo game.

**To be drawn with shaders of our own.** The developer sanctioned MonoGame's effect
compiler on 2026-12-26 (constitution v1.11). It is pinned in `dotnet-tools.json`, and
`dotnet mgfxc file.fx file.mgfxo /Profile:OpenGL` compiles an effect. It was tried on
the developer's machine. The first effect of our own is the one that draws
[lights](levels.md#lights-that-move), built that day. `scripts/make-shaders.ps1`
compiles them all. These were built as a likeness, or not built, for want of one:

- Shadows cast by a light that shines every way, such as an explosion's.
- Moving things stopping each other's shadows from the sun.

Further work the shaders make possible, noted on 2026-12-26 and none of it designed.
The developer set it aside that day to look at controller support first.

- Bump maps and shine on surfaces. The bake already stores which way the light came
  from at each pixel, which is what Halo uses for this. It needs new fields on a
  model's materials, which are the developer's to decide, and art that has the maps.
- Detail maps: a fine pattern over a surface up close.
- Reflections on metal and glass.
- Camouflage as a bending of what is behind, where ours is plain see-through.
- One drawing where there are three. A surface is drawn, then again for the sun's
  shadows, then again for moving lights. All three could be worked out in the one
  drawing, which would be faster and change nothing that is seen.

**Waiting for the portal system.** In Halo these go by cluster, and a level here has no
clusters until Ptah can mark portals. None is to be built with a rule of our own in the
meantime, since it would be thrown away when clusters come.

- Sound environments and ambience (decided 2026-12-25).
- Visibility by portals and clusters, so that what cannot be seen is not drawn. What is
  outside the camera's view is already left out: see
  [levels](levels.md#what-is-left-out-of-the-picture). What is hidden behind a wall is not.
- **Weather chosen by cluster** (noted 2026-12-26). A level has the one weather its
  scenario names. See [levels](levels.md#weather).
- **More than one sky in a level** (noted 2026-12-26). Halo allows up to eight, and each
  cluster picks one. Until then a level has the one sky its scenario names. See
  [levels](levels.md#sky-and-fog).

## Vehicles, lifts and giants (Phase 10)

**Started.** A vehicle that the player gets into and drives is built: see
[vehicles](vehicles.md). Of what is below, the driver already works the vehicle through
the same controls a biped walks by, vehicles move before bipeds as early movers do, and
the seat list is on the tag. Actors get in, drive and ride, with the vehicle record on
the actor, three driving settings on the tag, passengers leaving a driverless vehicle,
and vehicles closed to actors until a script opens them. A vehicle has a gun that its
gunner works, a seat flag lets a rider fire their own weapon, and the gun names the
rank an actor fires it as. A vehicle hurts whoever it runs into, and actors get out of
its way. Vehicles are solid to each other, can have health, and are hurt by crashes, and
actors at the wheel go round people and other vehicles. A destroyed vehicle blows up and
leaves a wreck, riders use their seats' clips, people walk round vehicles, gunners favour
what a player driver looks at, actors leave a failing vehicle, and Builder shows seats
and claims. The rest is still to build.

**One control record for every unit.** **Built**: see
[sandbox](sandbox.md#recordings). What was decided:

- The player, an AI pilot and a recording all fill the same per-tick record, built on
  `PlayerInput`. Its up axis is already there.
- A recording is a stream of that record, kept in the scenario, and works for any
  biped or vehicle. Tool replays every recording and reports any that no longer ends
  where it was recorded, which happens when a vehicle's tag changes.

**Dropships, as in Halo 2.** **Built**: see
[vehicles](vehicles.md#flying). A vehicle of Halo's `human_plane` type flies, has a hull
to stand in, legs and a hatch, seats in its bay, and a pilot that follows a script's
orders. An AI pilot flies through points a script names, then the
ship drops off a squad. It flies with real physics, and with a simpler mode, speed and
turning set directly within limits, only while following points. That mode is state in
the block. Encounters stay as in Halo: Combat Evolved.

**Orders to pilots and actors.** Goes in [encounters](encounters.md).

- They are RingScript verbs called from ordinary scripts, such as flying to a point.
  A separate kind of script for them comes only if this gets awkward.
- Each ends one of three ways: finished, aborted or replaced.
- If the actor dies or is erased, its order ends that tick and anything queued behind
  it is dropped. The verb returns "aborted" and the script carries on. Halo never said
  what happens, so this is ours.
- An abort condition, such as being hurt or alerted, ends the order the same way, drops
  the queue and hands the actor back to its encounter.
- A squad's order goes to each living member, in the squad's order. Anyone placed later
  does not get it unless the verb says so.
- An order in progress is part of a script thread, so checkpoints and reverts keep it,
  and a reset ends it.

**Seats.** A list on the vehicle tag: marker, how near to get in, animation label, and
driver, gunner or passenger. Getting out of a boxed-in or overturned vehicle tries the
exit spots in a fixed order, as in Halo: Combat Evolved.

**AI in vehicles.** Goes in [actors](actors.md) and [encounters](encounters.md).

- AI drivers fill the same control record as players, as in Halo: Combat Evolved, and
  only once they are fully seated.
- Each actor keeps its vehicle, seat and way in on its own record in the state block,
  as Halo 3 does. Bungie found Halo 2 lost the vehicle when getting in was interrupted;
  this way checkpoints keep a half-finished entry too.
- Driving settings stay on the vehicle tag, as in Halo: Combat Evolved, under Halo 2's
  names: destination radius, slowing distance, steering limit, sideslip and throttle
  floor. A setting per actor comes only if two drivers of one vehicle need to differ.
- Drivers get out when danger comes near, and passengers leave a vehicle with no
  driver, as in Halo 2.
- A vehicle's gun can name how an AI on it fires, as in Halo: Combat Evolved. Seat
  flags say who aims the vehicle's gun and who may fire their own weapon.
- AI empty and reload magazines but never run out, and their heat stops at the
  overheat point, as in Halo: Combat Evolved. **Built**: see [sandbox](sandbox.md).
- One weapon per actor variant. A starting point can change the weapon and grenade
  type, as in Halo 2. **Built**: see [encounters](encounters.md). Trading weapons and
  picking them up wait.
- Builder shows which vehicles are open to AI, who has claimed which seat, and each
  actor's vehicle record.

**Positions on moving things.** **Built**: see
[simulation](simulation.md#the-state-block). Every position the state block keeps is in
an object's space, held by a handle, or in the world when the handle is empty, as in
Halo 2. All of them changed in one change, with the first lift. A firing position or
move position placed on a lift, or inside a vehicle that carries people, takes it as its
frame without being told to, as Halo 2's do. Ring's firing positions are in lettered
groups, not areas, so there is no area to tie. Whoever stands in such a vehicle fights
from the positions that ride in it: see [vehicles](vehicles.md#a-hull-to-stand-in).
Finding a way on foot between a vehicle's floor and the ground is not built: it is the
"walking level" of Phase 11.

**Machines.** **Built**: see [sandbox](sandbox.md#lifts-and-platforms). A platform's tag
chooses what happens when someone is caught in its way: pause until crushed, or turn
back, as in Halo 2 and 3. Crushing is ours, since Halo's rule is not known: while
blocked, the machine holds still and deals a damage effect named on its tag to whoever
blocks it, every tick, then carries on once it is clear. Doors keep their rule: they
wait half open and never shut on anyone.

**Switches.** **Built**: see [sandbox](sandbox.md#switches-and-device-groups). A switch is a machine whose tag says the
player can use it and what kind of control it is: toggle, on, off or call, as Halo:
Combat Evolved's controls are. Using it sets its position. Device groups link it to
doors and lifts, as in Halo. There is no separate control type.

**Riding on things that move, as in Halo 2.** Goes in [sandbox](sandbox.md).

- **Built**: for machines see [sandbox](sandbox.md#lifts-and-platforms), and for
  vehicles see [vehicles](vehicles.md#a-hull-to-stand-in).
- Vehicle and machine tags get an "early mover" flag. Only machines with it carry what
  stands on them, as Halo: Combat Evolved's elevators do.
- Early movers update first in the tick, before bipeds. Doors already do; vehicles will
  need to, which changes the tick order and raises the state block's version.
- A biped standing on one moves with it, its position kept relative to it. A hard
  enough jolt can still throw it off. This lets troopers stand on a dropship's deck, or
  the player ride a giant.

**Giants.** **Built**: see [sandbox](sandbox.md#giants). A giant such as a walking tank
is a `device_machine` on a scripted path, as in Halo 2, and characters fight on it
through positions tied to it. Making one a vehicle with an AI pilot stays possible
later: nothing built for it rules that out, since a vehicle that carries people already
has a deck of the same kind.

## Combat

**Difficulty.** **Built**: see [sandbox](sandbox.md). The `globals` tag, the difficulty
in the state block, sixteen rows, squad counts and a way to choose it are in. What is
left:

- Halo's overcharge chance and special fire delay rows are **built**. Guidance
  against the player, burst error, the three upgrade mixes and the two melee delays
  are **built**.
- Tuning. The numbers in the game's `globals` are a first guess. Tune at hard first, as
  Bungie did at Heroic.

**Melee.** **Built**: see [sandbox](sandbox.md). The pyramid, the lunge, timing from the
first-person clip, damage by speed and the kill from behind are in. What is left:

- Nothing. What was hit picks the effect, by its material, and the effect brings the
  sound: **built**, see [sandbox](sandbox.md#materials).

The effect on whoever swings, the reload that finishes, and the clip for an actor's
leap are **built**: see [sandbox](sandbox.md) and [actors](actors.md).

**Falls, as in Halo: Combat Evolved.** **Built**: see [sandbox](sandbox.md). Landing
speed along the ground's normal, the two damage effects, heights in `globals`, the
immunity flag and soft and hard landings are in. What is left:

- Nothing. A recent attacker getting the kill and the script flag are **built**.

**Aim assist.** **Built**, with controller support and rumble: see
[sandbox](sandbox.md#controllers). What was decided:

- A mouse gets none. A controller gets Halo: Combat Evolved's: shots bend toward a
  target chosen when they are fired, and the view is slowed and pulled near a target.
- The input record says which device made it, so a replay helps the same way.
- With a mouse the target is still chosen, for homing shots and the red crosshair; only
  the bending is skipped. Homing shots are **built**: see [sandbox](sandbox.md).
- Where full strength ends is disputed: at half the weapon's angle and range, or at the
  whole of it. A weapon tag field sets it, at half to start, until play settles it.
- Pulling the view needs controller input given as turning speed, with the simulation
  holding where the view points. It comes with controller support.

**The HUD.** **Partly built**: see [RingScript](ringscript.md) and
[sandbox](sandbox.md). The prompt, text, navpoints, the timer and the training checks
are in the state block. The motion tracker, damage arrows and flashing are drawn from
it. The flashlight's state and meter, camouflage, the jolt to aim and the player's
warning sounds are built too. Left: the flashlight's beam, which needs real lights.

- In the state block: what the action button would do, which the prompt shows; the
  flashlight and its charge; camouflage; what scripts set, such as text, navpoints and
  the timer; and training checks, such as whether the player has jumped yet.
- Drawn from the block and never kept: motion tracker blips and echoes, flashing,
  damage arrows, warning sounds, shaking and screen flashes.
- The one exception is the jolt to the player's aim from a big hit. It changes where
  shots go, so it happens in damage.

**What blocks what.** Goes in [sandbox](sandbox.md).

- `RayCaster`'s targets already separate shots, sight, explosions and picking.
- "Drawn but not solid" and "see-through" are different things, and the engine must keep
  them apart. Being drawn, stopping movement, stopping shots and stopping sight are
  separate answers, so a surface is one of these kinds:

  | Kind | Drawn | Stops movement | Stops shots and explosions | Stops sight |
  |---|---|---|---|---|
  | Ordinary | yes | yes | yes | yes |
  | Drawn but not solid, Halo's `!` | yes | no | no | no |
  | See-through, such as glass | yes | yes | yes | no |
  | Invisible wall, Halo's `@` | no | yes | yes | yes |
  | Player clip, Halo's `*` | no | yes | no | no |

- Today a whole object is solid or not, so only the first two kinds exist. See-through
  lets characters see through a window that stops their bullets, as in Halo: Combat
  Evolved.
- Drawing glass so that the player sees through it is separate work: models are only drawn
  opaque today. How a surface is drawn never decides what characters see.
- How a Ptah face is marked as one of these is still parked. The engine reads the kind
  from the imported level, so it does not depend on the answer.
- Player clip is only in the level's Jolt body, as the Ptah proposal says: bipeds,
  crates and dropped weapons stop at it, and shots, sight and explosions pass. Halo:
  Combat Evolved let dropped weapons fall through; Ring keeps them.
- Explosions stay as they are: one ray from the blast to the middle of each thing in
  reach. Solid scenery and shut machines block it, and the level and vehicles will when
  they exist. Crates, bipeds and loose weapons never shield anyone.

**Breakable glass, as in Halo: Combat Evolved.** **Built**: see [sandbox](sandbox.md)
and [levels](levels.md#glass). What was decided:

- Each breakable piece has one bit in the state block, broken or not, up to 256 a
  level. Checkpoints keep it, and loading the level mends everything.
- Its health comes from its material, through `globals`. Shots, nearby explosions and
  melee break it. It does not crack first.
- A broken piece is skipped by every ray, and what rested on it falls.
- Each breakable piece is its own Jolt body, made when the level loads in a fixed
  order. Breaking it turns its collision off; the body is never removed, so restoring
  a checkpoint finds the same bodies.
- The navmesh does not change.

**Collision damage, as in Halo 3.** Goes in [sandbox](sandbox.md) and [tags](tags.md).
A `collision_damage` tag maps how hard something is hit to damage, with a lowest speed
that hurts and a smaller scale against allies, as Reach added. `globals` names the
default, any object can name its own, and an object can be marked to cause none.
**Built**: see [vehicles](vehicles.md#running-into-people). Vehicles and crates cause
it, vehicles take it from each other and from walls, and either can be marked to cause
none.

**Damage, as in Halo: Combat Evolved.** **Built**: see [sandbox](sandbox.md). Materials,
modifiers on `damage_effect`, parts on a biped, and a hit applied in Halo: Combat
Evolved's order without its two quirks are in. What is left:

- Shields that fail as they weaken, as a Marine's do. The sources read do not give the
  rule well enough to build it.
- Stun is **built**: see [sandbox](sandbox.md). Region damage waits: models have no
  regions.
- Screen flashes and shaking, in a separate damage response tag, as in Halo 3, with one
  for shielded and one for unshielded hits. `globals` names a default and one for
  friendly fire, as Reach does. **Built**: see [sandbox](sandbox.md), as is the jolt to
  aim from a big hit, which stays on the damage effect. Rumble is **built** too, under
  Halo: Combat Evolved's field names.
- The category choosing what characters say as they die, and what whoever killed them
  says. **Built**: see [sound](sound.md).
- Halo 2's shared table of damage types can come later, as an option.

**Pickups, as in Halo: Combat Evolved.** Goes in [sandbox](sandbox.md). Overshields,
camouflage, health packs, and grenades and ammunition on the ground are Halo: Combat
Evolved's `equipment` type. Adding it to the closed list of object types is an amendment
to Law 4, made when a level first needs a pickup. Halo 3's deployables, such as the
bubble shield, wait.

**Bodies and cleanup.** Goes in [sandbox](sandbox.md) and [animation](animation.md).

- Death clips come first, with Halo 2's order for filling missing ones. **Built**: see
  [sandbox](sandbox.md) and [animation](animation.md). Ragdolls come
  later, through Jolt and saved in the block, with a cap, since each takes 10 to 15 of
  the 512 physics bodies.
- The slot-to-clip table is built once when an `animation_graph` loads, not searched
  each time. Halo 2's death clips need it. **Built** for the death clips. The other
  slots are still searched, which is a handful of comparisons.
- Cleanup decides from simulation state only, such as distance to players, never from
  what the camera sees. **Built** for bodies, by time and distance.

## Characters

**Big characters.** **Built**: see [navigation](navigation.md#big-characters). One
walkable area, baked for standard-sized characters, as in Halo 2. Big characters plan
on it, keep out of gaps they do not fit and from under what is too low, and ignore,
smash, jump, vault, mount or hoist onto what is in their way. Jumps at a level's ledges
and the markers on its crates can be generated. Actors hide behind marked crates and
fight from them, knock over or destroy a crate that leaves them no other way, shoot
away a crate their enemy is behind, and stand a slab on its edge to hide behind.

**Flying characters.** **Built**. See
[sandbox](sandbox.md#flying), [navigation](navigation.md#flyers) and
[encounters](encounters.md#in-the-air). What was decided:

- A flyer is an ordinary biped or pilot with Halo: Combat Evolved's flight settings.
  There is no walkable area for the air and no search for a route.
- Halo: Combat Evolved's "3D firing positions" flag goes on the encounter or squad.
  Builder warns when a flyer is placed without it, and only then are firing positions
  left off the ground.
- A flyer picks a firing position in the usual way and flies straight at it, steering
  round things with a fixed number of rays. A swept test rules out positions it cannot
  reach directly.
- Designers draw point lists to lead flyers through awkward places. An area can name one
  as its way in.
- It picks again on arriving, or when a timer runs out; Halo 3 uses 6 to 7 s. The timer
  and target are in the block.
- Reach's flight, built for dogfights, is kept in mind for vehicles later.

**Speaking.** **Built**: see [sound](sound.md). A speaker is busy for as long as its
line lasts, going by the length in the sound's tag, and sound tags are part of the level
like weapon tags. The simulation still never reads audio.

**Allies.** Following, betrayal and bipeds that cannot die are **built**: see
[encounters](encounters.md) and [actors](actors.md). So are crouching when in a friend's
line of fire, the lines of speech for betrayal and forgiveness, and riding with the
player. What was decided:

- Following, as in Halo: Combat Evolved: an encounter follows a target, the nearest
  player, a unit or a squad, within a distance. Past it, squads move to positions whose
  letter matches those near the target. A small margin past the distance, as in Reach,
  stops allies moving back and forth when the player stands at the edge.
- Betrayal, as in Halo: Combat Evolved: one record per pair of sides, at most 8, in the
  state block, with a broken flag, a count of kills and a forgiveness timer. About two
  kills turn the whole team. Forgiveness time per kill is in the difficulty table,
  starting from one player's measurements: 37, 55, 145 and 325 s, Easy to Legendary.
  Shooting them while they are hostile starts the timer again. A damage effect can be
  marked never to cause betrayal, as in Halo 3, for accidents such as falling crates.
- Vehicles are closed to allies until a script opens them, by actor type, encounter,
  team or distance, as in Halo: Combat Evolved. An actor flag lets allies ride with the
  player. Passengers leave a vehicle with no driver, as in Halo 2, so allies get out
  when the player does. Halo 3's pickup by an ally driver waits for tasks.
- The player counts as a friend when allies keep out of lines of fire, and allies crouch
  when in one, as in Halo: Combat Evolved.
- When the player drives, an AI gunner favours targets near where the player looks, as
  in Halo 3. It reads the look from the recorded input, not the camera.
- A character can be made unable to die, a flag in the state block. Scripts can still
  kill it.
- Betrayal and forgiveness raise dialogue events in the simulation. Choosing and playing
  a line stays presentation, and a forgiving line waits until the speaker sees or hears
  the player, as in Halo: Combat Evolved.

## Scripts and limits

**What RingScript adds next.** Goes in [RingScript](ringscript.md). Missing verbs come
in this order, by how soon a first level needs them.

1. Trigger volumes, cutscene flags, players and lists of objects. **Built**: see
   [RingScript](ringscript.md).
2. Saving and game flow. **Built**: see [RingScript](ringscript.md).
3. Sound. **Partly built**: see [sound](sound.md). A script starts a sound, reads its
   time left from the length in its tag, and stops it, and the scenario lists the sounds
   its script names. Looping sounds and music are in too.
4. The HUD. **Built**: see [RingScript](ringscript.md). Left out until there is
   something for them to act on: the training checks for accept and back.
5. Cameras and cutscenes. **Built**: see [RingScript](ringscript.md). Camera points
   and titles in the scenario, camera moves, fades, letterbox, turning player input
   off, skipping, and clips that scripts play on bipeds.
6. Vehicle verbs, with Phase 10. Halo: Combat Evolved's command lists are not needed:
   the orders to pilots and actors replace them.
7. More AI verbs. **Built**: see [encounters](encounters.md).
   Timers, follow targets, allegiances, target preference, who can be hurt, and conversations.

Halo never says what these do, so the rules are Ring's own:

- `ai_actors` lists actors in placement order, and `players` in player order.
- Testing whether all of an empty list is inside a volume gives true.
- A second save request while one waits replaces it.
- Starting a sound that is already playing starts it again.
- A camera cut during a blend starts from where the blend has got to.

**Full pools, as in Halo: Combat Evolved.** **Built**: see
[simulation](simulation.md#when-there-is-no-room), which lists every pool's rule,
decals included.

## Lifeworker

Following changes to the folders, and dragging tags between folders, are **built**:
see [tags](tags.md#moving-tags). Neither is Halo's: Guerilla had nothing like them.
