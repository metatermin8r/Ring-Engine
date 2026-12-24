# Vehicles

A vehicle is something to get into and drive. There is one kind so far, a buggy on four
wheels, and one seat that matters, the driver's. The model follows Halo: Combat Evolved:
a vehicle is a set of mass points on springs, and nothing else holds it up. The numbers
and the buggy are our own.

Try it:

```
dotnet run --project src/Builder -c Release -- levels/yard.scenario
```

Press Tab to play, walk up to the buggy and press E. W and S drive and reverse, the mouse
steers, Space brakes and E gets out.

## The tag

A `vehicle` tag has a body, how it drives, the mass points it rests on and its seats.

| Field | Meaning |
|---|---|
| `model`, `size`, `color` | What it looks like, and the box that stops shots and people |
| `mass`, `center_of_mass`, `moment_scale` | How heavy it is, where its weight sits, and how hard it is to spin. A low center is hard to tip over |
| `maximum_forward_speed`, `maximum_reverse_speed` | Top speed each way |
| `speed_acceleration`, `speed_deceleration` | How quickly the engine gets it there, and how quickly it slows with nothing asked. Braking is three times that |
| `maximum_turn`, `turn_rate` | How far its wheels turn, and how fast they get there |
| `ground_friction` | The most grip a mass point has, as a share of the weight on it |
| `ground_depth`, `ground_damp_fraction` | How far a spring reaches below its mass point, and how quickly it settles. At rest it sits half way in |
| `ground_normal_limits` | How steep the ground can be before its wheels only spin |
| `air_friction`, `gravity_scale` | How much the air slows it, and how hard gravity pulls |

**A mass point** is a ball the vehicle rests on. Each has a `position`, a `radius`, a
`relative_mass` and:

| Field | Meaning |
|---|---|
| `flags` | `powered`: the engine turns it. `front_turning`: it steers. `rear_turning`: it steers the other way, which tightens the turn |
| `friction_type` | `forward` for a wheel, which rolls freely and grips sideways. `point` for a skid, which grips the same every way |
| `friction_parallel_scale`, `friction_perpendicular_scale` | How much of the ground's grip it has along the way it rolls, and across it |

Give a vehicle points on its roof as well as its wheels, or it will sink into the ground
when it lands upside down. The buggy has two, as skids.

**A seat** has a `label`, a `type` (`driver`, `gunner` or `passenger`), a `position` for
the middle of whoever sits there, and an `entry_distance`.

These are part of the level, like weapons, and not art. Where a rider sits and where the
wheels are come from this tag and never from the model.

## How it moves

Every tick, for each mass point:

1. A line is cast straight down from it. If the ground is within its radius and the
   ground depth, a spring pushes it up, harder the deeper it has sunk, and damped.
2. It grips sideways: enough to stop it sliding, up to what the ground gives.
3. Along the way it rolls, the engine pushes it towards the speed the driver asks for,
   or the brakes hold it. With nobody driving it slows at `speed_deceleration`, so a
   parked vehicle stays put on a slope.

The forces are added up, and the body is moved once. Nothing is solved, which is how
Halo: Combat Evolved did it. If moving would take a mass point through something solid,
the vehicle loses the speed that took it there and tries again, and if it still cannot
move it stays where it is for that tick.

It steers towards where the driver is looking, as in Halo, and not by a key. Reversing,
the wheels turn the other way so that the nose still comes round the same way.

All of it is worked out from the state block, with no help from the physics library, so a
drive replays exactly. The library only gives the vehicle a body for people and crates to
run into.

## Seats

- **Getting in.** Stand within a seat's `entry_distance` and press E. A free seat is
  offered, the driver's before the others. A weapon within reach comes first.
- **Riding.** A rider goes where the seat goes. Its own body is out of the way until it
  gets out. It can look about, and not yet fire, throw or strike.
- **Driving.** Whoever is in the driver's seat drives. The vehicle reads the same
  controls a biped walks by, so anything that can work a biped's controls can drive.
- **Getting out.** E again. The rider is put on the ground beside its seat, on its own
  side if there is room, then the other side, then behind and in front, and over the top
  if it is boxed in. It leaves with the vehicle's speed.
- **Dying in a seat** drops the rider out of it.
- A vehicle that is removed leaves its riders standing.

The player sees the vehicle from behind while riding, with their own body in the seat.

## Turned over

A vehicle tipped right over throws its riders out. An empty one tipped past about 45° can
be turned back: stand by it and press E. It is lifted and spun upright over about half a
second, as Halo's flip is.

## What it is to everything else

- Shots, blows and people on foot are stopped by its box. Lines of sight are not.
- It shoves crates and dropped weapons out of its way.
- It does not hurt anyone it hits yet, and two vehicles pass through each other.
- Actors take no notice of it: they neither drive nor walk round it.

## Scripts

There are no functions for vehicles yet. `object_create`, `object_destroy`,
`object_teleport` and the list functions work on one by name, as on anything placed.

## How it works

| Piece | Job |
|---|---|
| `VehicleTag` | The tag |
| `VehicleSystem` | Moves every vehicle, and seats and unseats riders |
| `VehicleData` | Speed, spin, steering and who is in each seat, in the state block |
| `BipedSystem.Ride` | What a seated biped does each tick |

A level holds up to 16 vehicles, each with up to 8 seats and 16 mass points. Vehicles
move after machines and before bipeds, as Halo 2's early movers do, so that riders go
with them in the same tick.

## How this compares with Halo

- **Mass points on springs, added up once a tick** is Halo: Combat Evolved's model. Its
  force formulas are only known from one unreviewed source, so ours are our own: the
  spring, the damping, and grip as "what would stop the slide, up to a limit".
- **Halo keeps the mass points in a tag of their own,** built from markers on the model.
  Ours are part of the vehicle tag and typed in.
- **The flags on a mass point** are Halo 2's. Halo: Combat Evolved has powered mass
  points as a block of their own.
- **Steering towards the camera,** all four wheels steering with the rear ones opposite,
  and the jump button as the brake are the first game's jeep.
- **Seats** in Halo have many flags, camera settings and a built-in gunner. Ours have a
  type and a place. Halo's seat has no entry distance until its second game.
- **Getting in and out** take a clip each in Halo, and the rider leaves where the clip
  ends. Ours are instant.
- **Halo throws riders out** and offers the flip at the same angles we do.

| Not here yet | Waiting for |
|---|---|
| Clips for sitting, getting in and getting out | To do next |
| Firing from a seat, and a vehicle's own gun | To do next |
| Actors that drive, ride and get out of the way | To do next: the design is decided |
| Running someone over, and vehicles hitting each other | The collision damage tag |
| Script functions for seats and loading | To do with actors in vehicles |
| Wheels that turn and suspension that shows | Clips looked up by a mass point's depth, as in Halo |
| Tanks, hover vehicles, fliers, boats and turrets | A need for each |
| Mass points made from markers at import | A need for it |
| Sleeping when at rest | A level with enough vehicles to need it |
