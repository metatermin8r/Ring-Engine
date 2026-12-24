using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// Moves every vehicle, and seats and unseats its riders. A vehicle is Halo's set
/// of mass points: each is sprung against the ground under it, grips it, and is
/// pushed along if the engine turns it. Their forces are added up and the body is
/// moved once a tick, with nothing solved. All of it is worked out here from the
/// state block, so it is the same every time (Law 3).
/// </summary>
public sealed class VehicleSystem
{
    /// <summary>How much of what would stop a slide in one tick is asked for. All of it at four corners would overshoot.</summary>
    private const float GripShare = 0.25f;

    /// <summary>The most a spring pushes, as a multiple of the weight it carries at rest. Keeps a hard landing from throwing the vehicle. After Halo 3.</summary>
    private const float MostSpringForce = 3;

    /// <summary>The steepest ground a spring will push against, as the upward part of the ground's direction.</summary>
    private const float SteepestGround = 0.2f;

    /// <summary>How much of a ball's size is checked for walls as it moves. The rest of it is the spring's to deal with.</summary>
    private const float SolidShare = 0.5f;

    /// <summary>How much spin a vehicle loses each second with nothing else to stop it.</summary>
    private const float SpinDamping = 0.6f;

    /// <summary>Going backwards faster than this, it steers the other way.</summary>
    private const float ReversingSpeed = 0.5f;

    /// <summary>Braking slows it this many times as fast as coasting does.</summary>
    private const float BrakeStrength = 3;

    /// <summary>Tipped further than this from upright, it throws its riders out, and can be turned back over. As the upward part of its own up.</summary>
    private const float Overturned = 0.2f;
    private const float Tilted = 0.7f;

    /// <summary>How long turning it back over may take, and how far above the ground it is lifted to do it.</summary>
    private const float RightingSeconds = 0.6f;
    private const float RightingLift = 3;

    /// <summary>A rider's middle is this far above where their feet go when they get out.</summary>
    private const float ExitDrop = 4;

    private readonly World _world;

    internal VehicleSystem(World world) => _world = world;

    private DatumPool<VehicleData> Pool => _world.State.Vehicles;

    /// <summary>The rest of a vehicle's state.</summary>
    public VehicleData Get(DatumHandle vehicle) => Pool.Get(_world.Objects.Get(vehicle).Details);

    private bool IsVehicle(DatumHandle handle) => _world.Objects.Exists(handle) && _world.Objects.Get(handle).Type == ObjectType.Vehicle;

    /// <summary>Who is driving a vehicle: whoever is in its first driver's seat. None if nobody is.</summary>
    public DatumHandle FindDriver(DatumHandle vehicle)
    {
        if (!IsVehicle(vehicle))
        {
            return DatumHandle.None;
        }

        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        VehicleData data = Get(vehicle);
        for (int i = 0; i < tag.Seats.Count; i++)
        {
            if (tag.Seats[i].Type == VehicleSeatType.Driver)
            {
                return _world.Bipeds.IsAlive(data.Riders[i]) ? data.Riders[i] : DatumHandle.None;
            }
        }

        return DatumHandle.None;
    }

    /// <summary>Where the middle of whoever is in a seat goes, and which way the vehicle faces.</summary>
    public (Vector3 Position, Quaternion Rotation) FindSeat(DatumHandle vehicle, int seat)
    {
        ObjectData body = _world.Objects.Get(vehicle);
        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        return (body.Position + Vector3.Transform(tag.Seats[seat].Position, body.Rotation), body.Rotation);
    }

    // ---- Moving ----

    /// <summary>Moves every vehicle one tick. Call before bipeds move, so that riders go with them.</summary>
    internal void Update()
    {
        foreach (DatumHandle details in Pool)
        {
            ref VehicleData vehicle = ref Pool.Get(details);
            var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle.Object);
            DropRiders(ref vehicle, tag);
            Step(ref vehicle, tag);
        }
    }

    private void Step(ref VehicleData vehicle, VehicleTag tag)
    {
        const float Tick = EngineInfo.SecondsPerTick;
        ref ObjectData body = ref _world.State.Objects.Get(vehicle.Object);
        Quaternion rotation = body.Rotation;
        Vector3 up = Vector3.Transform(Vector3.UnitY, rotation);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        Vector3 center = body.Position + Vector3.Transform(tag.CenterOfMass, rotation);
        float gravity = _world.Level.Physics.Gravity * tag.GravityScale;

        // What the driver asks for: how hard to go, whether to brake, and which way to head.
        DatumHandle driver = FindDriver(vehicle.Object);
        float throttle = 0;
        bool brakes = false;
        float wantedSteering = 0;
        if (!driver.IsNone)
        {
            BipedData controls = _world.Bipeds.Get(driver);
            throttle = Math.Clamp(controls.Move.Y, -1, 1);
            brakes = (controls.Buttons & PlayerButtons.Jump) != 0;

            // As in Halo, it steers towards where its driver is looking.
            float heading = MathF.Atan2(-forward.X, -forward.Z);
            float most = tag.MaximumTurn * (MathF.PI / 180);
            wantedSteering = Math.Clamp(MathF.IEEERemainder(controls.Yaw - heading, MathF.Tau), -most, most);

            // Going backwards, the wheels have to turn the other way to bring its nose round the same way.
            wantedSteering *= Vector3.Dot(vehicle.Velocity, forward) < -ReversingSpeed ? -1 : 1;
        }

        float turn = tag.TurnRate * (MathF.PI / 180) * Tick;
        vehicle.Steering += Math.Clamp(wantedSteering - vehicle.Steering, -turn, turn);

        Vector3 force = new(0, -tag.Mass * gravity, 0);
        Vector3 torque = Vector3.Zero;
        float shares = 0;
        for (int i = 0; i < tag.MassPoints.Count; i++)
        {
            shares += tag.MassPoints[i].RelativeMass;
        }

        vehicle.Grounded = 0;
        for (int i = 0; i < tag.MassPoints.Count; i++)
        {
            VehicleMassPoint point = tag.MassPoints[i];
            Vector3 arm = Vector3.Transform(point.Position - tag.CenterOfMass, rotation);
            float reach = point.Radius + tag.GroundDepth;
            // Looked for straight down, whichever way up the vehicle is, so that one on its roof rests on the points up there.
            if (RayCaster.Cast(_world, center + arm, -Vector3.UnitY, reach, RayTarget.Scenery) is not RayHit ground || ground.Normal.Y < SteepestGround)
            {
                continue;
            }

            // The spring. At rest, half way in, it carries its share of the weight.
            vehicle.Grounded++;
            Vector3 normal = ground.Normal;
            float mass = tag.Mass * point.RelativeMass / shares;
            Vector3 speed = vehicle.Velocity + Vector3.Cross(vehicle.Spin, arm);
            float sinking = Vector3.Dot(speed, normal);
            float stiffness = mass * gravity / (tag.GroundDepth / 2);
            float push = stiffness * (reach - ground.Distance) - 2 * MathF.Sqrt(stiffness * mass) * tag.GroundDampFraction * sinking;
            push = Math.Clamp(push, 0, MostSpringForce * mass * gravity);
            Vector3 pointForce = normal * push;

            // Which way it rolls: the way the vehicle faces, turned by the steering if it steers, and laid on the ground.
            float steer = (point.Flags & MassPointFlags.FrontTurning) != 0 ? vehicle.Steering
                : (point.Flags & MassPointFlags.RearTurning) != 0 ? -vehicle.Steering : 0;
            Vector3 heading = Vector3.Transform(forward, Quaternion.CreateFromAxisAngle(up, steer));
            Vector3 roll = heading - normal * Vector3.Dot(heading, normal);
            if (roll.LengthSquared() > 1e-6f)
            {
                roll = Vector3.Normalize(roll);
                Vector3 side = Vector3.Cross(normal, roll);
                float rolling = Vector3.Dot(speed, roll);
                float sliding = Vector3.Dot(speed, side);
                float grip = tag.GroundFriction * push;
                bool isWheel = point.FrictionType == MassPointFriction.Forward;

                // Sideways it grips: as much as would stop the slide, up to what the ground gives.
                float most = grip * point.FrictionPerpendicularScale;
                pointForce += side * Math.Clamp(-mass * sliding / Tick * GripShare, -most, most);

                // Along the way it rolls, the engine pushes or the brakes hold. A skid grips that way as it does sideways.
                bool isDriven = isWheel && (point.Flags & MassPointFlags.Powered) != 0 && throttle != 0 && !brakes;
                float wanted = isDriven ? throttle * (throttle > 0 ? tag.MaximumForwardSpeed : tag.MaximumReverseSpeed) : 0;
                float limit = !isWheel ? grip * point.FrictionParallelScale
                    : isDriven ? Math.Min(mass * tag.SpeedAcceleration * FindTraction(tag, normal.Y), grip)
                    : Math.Min(mass * tag.SpeedDeceleration * (brakes ? BrakeStrength : 1), grip);
                pointForce += roll * Math.Clamp(mass * (wanted - rolling) / Tick * GripShare, -limit, limit);
            }

            force += pointForce;
            torque += Vector3.Cross(arm, pointForce);
        }

        // The air slows it a little, and takes some of its spin.
        force -= vehicle.Velocity * (tag.Mass * tag.AirFriction);
        vehicle.Velocity += force / tag.Mass * Tick;
        float topSpeed = _world.Level.Physics.MaxSpeed;
        if (vehicle.Velocity.Length() > topSpeed)
        {
            vehicle.Velocity = Vector3.Normalize(vehicle.Velocity) * topSpeed;
        }

        // Turning is worked out in the vehicle's own directions, where its shape is a plain box.
        Vector3 size = tag.Size;
        Vector3 moment = new Vector3(size.Y * size.Y + size.Z * size.Z, size.X * size.X + size.Z * size.Z, size.X * size.X + size.Y * size.Y)
            * (tag.Mass / 12 * tag.MomentScale);
        Vector3 turning = Vector3.Transform(torque, Quaternion.Conjugate(rotation)) / moment;
        vehicle.Spin += Vector3.Transform(turning, rotation) * Tick;
        vehicle.Spin *= MathF.Max(1 - SpinDamping * Tick, 0);
        Right(ref vehicle, up);
        Move(ref vehicle, tag, ref body, center);
        _world.Physics.MoveVehicle(vehicle.Object);
    }

    /// <summary>How much of its engine's push a wheel gets on ground this steep: all of it on the flat, and none where it is too steep to climb.</summary>
    private static float FindTraction(VehicleTag tag, float upward)
    {
        TagBounds limits = tag.GroundNormalLimits;
        return limits.Max <= limits.Min ? upward >= limits.Max ? 1 : 0 : Math.Clamp((upward - limits.Min) / (limits.Max - limits.Min), 0, 1);
    }

    /// <summary>
    /// Moves a vehicle by its speed and spin, unless that would take one of its
    /// mass points through something solid. Then, as in Halo, it loses the speed
    /// that took it there and tries again, and if it still cannot move it stays
    /// where it is for this tick.
    /// </summary>
    private void Move(ref VehicleData vehicle, VehicleTag tag, ref ObjectData body, Vector3 center)
    {
        const float Tick = EngineInfo.SecondsPerTick;
        const int Tries = 3;
        Quaternion rotation = body.Rotation;
        for (int attempt = 0; attempt < Tries; attempt++)
        {
            float angle = vehicle.Spin.Length() * Tick;
            Quaternion turned = angle < 1e-7f ? rotation
                : Quaternion.Normalize(Quaternion.Concatenate(rotation, Quaternion.CreateFromAxisAngle(vehicle.Spin / (angle / Tick), angle)));
            Vector3 moved = center + vehicle.Velocity * Tick;
            RayHit? blocked = null;
            for (int i = 0; i < tag.MassPoints.Count && blocked is null; i++)
            {
                VehicleMassPoint point = tag.MassPoints[i];
                Vector3 from = center + Vector3.Transform(point.Position - tag.CenterOfMass, rotation);
                Vector3 step = moved + Vector3.Transform(point.Position - tag.CenterOfMass, turned) - from;
                float distance = step.Length();
                if (distance > 1e-6f)
                {
                    blocked = RayCaster.Cast(_world, from, step / distance, distance, RayTarget.Scenery, point.Radius * SolidShare);
                }
            }

            if (blocked is not RayHit wall)
            {
                (body.Position, body.Rotation) = (moved - Vector3.Transform(tag.CenterOfMass, turned), turned);
                return;
            }

            // It keeps what speed it has along the wall, and half its spin.
            float into = Vector3.Dot(vehicle.Velocity, wall.Normal);
            vehicle.Velocity -= wall.Normal * Math.Min(into, 0);
            vehicle.Spin *= 0.5f;
        }
    }

    // ---- Turning it back over ----

    /// <summary>True for a vehicle that is tipped far enough to be turned back onto its wheels, and has nobody in it.</summary>
    public bool CanBeRighted(DatumHandle vehicle)
    {
        if (!IsVehicle(vehicle) || Get(vehicle).RightingEnd != 0)
        {
            return false;
        }

        VehicleData data = Get(vehicle);
        for (int i = 0; i < GameState.MaxSeats; i++)
        {
            if (!data.Riders[i].IsNone)
            {
                return false;
            }
        }

        return Vector3.Transform(Vector3.UnitY, _world.Objects.Get(vehicle).Rotation).Y < Tilted;
    }

    /// <summary>Starts turning a vehicle back onto its wheels, as Halo's flip does. It is spun, not set upright, so it takes a moment.</summary>
    internal bool StartRighting(DatumHandle vehicle)
    {
        if (!CanBeRighted(vehicle))
        {
            return false;
        }

        ref VehicleData data = ref Pool.Get(_world.Objects.Get(vehicle).Details);
        data.RightingEnd = _world.Tick + EngineInfo.ToTicks(RightingSeconds);
        data.Velocity = new Vector3(0, RightingLift, 0);
        return true;
    }

    /// <summary>While a vehicle is being turned back over, its spin is set to what brings its top uppermost by the time that ends.</summary>
    private void Right(ref VehicleData vehicle, Vector3 up)
    {
        if (vehicle.RightingEnd == 0)
        {
            return;
        }

        int left = vehicle.RightingEnd - _world.Tick;
        Vector3 axis = Vector3.Cross(up, Vector3.UnitY);
        float angle = MathF.Atan2(axis.Length(), up.Y);
        if (left <= 0 || angle < 0.05f)
        {
            (vehicle.RightingEnd, vehicle.Spin) = (0, Vector3.Zero);
            return;
        }

        // Upside down, any way round will do.
        axis = axis.LengthSquared() < 1e-6f ? Vector3.Transform(-Vector3.UnitZ, _world.Objects.Get(vehicle.Object).Rotation) : Vector3.Normalize(axis);
        vehicle.Spin = axis * (angle / (left * EngineInfo.SecondsPerTick));
    }

    // ---- Seats ----

    /// <summary>
    /// The seat someone on foot would get into by pressing the button now, as in
    /// Halo: a free one they are near enough to, the driver's before the others.
    /// -1 if there is none, or the vehicle is tipped over.
    /// </summary>
    /// <param name="vehicle">The vehicle it is in.</param>
    public int FindSeatInReach(DatumHandle biped, out DatumHandle vehicle)
    {
        vehicle = DatumHandle.None;
        int best = -1;
        float nearest = float.MaxValue;
        Vector3 place = _world.Objects.Get(biped).Position;
        foreach (DatumHandle details in Pool)
        {
            ref readonly VehicleData data = ref Pool.Get(details);
            ObjectData body = _world.Objects.Get(data.Object);
            var tag = (VehicleTag)_world.Objects.GetDefinition(data.Object);
            if (Vector3.Transform(Vector3.UnitY, body.Rotation).Y < Tilted || data.RightingEnd != 0)
            {
                continue;
            }

            for (int i = 0; i < tag.Seats.Count; i++)
            {
                VehicleSeat seat = tag.Seats[i];
                float distance = Vector3.Distance(place, body.Position + Vector3.Transform(seat.Position, body.Rotation));
                if (!data.Riders[i].IsNone || distance > seat.EntryDistance)
                {
                    continue;
                }

                // A driver's seat counts as half again nearer than it is.
                float counted = seat.Type == VehicleSeatType.Driver ? distance : distance * 1.5f;
                if (counted < nearest)
                {
                    (best, nearest, vehicle) = (i, counted, data.Object);
                }
            }
        }

        return best;
    }

    /// <summary>Puts a biped in a seat. It rides there from now on, and if it is the driver's seat, it drives.</summary>
    /// <returns>False if the seat is taken, or either of them is not what it should be.</returns>
    internal bool Enter(DatumHandle biped, DatumHandle vehicle, int seat)
    {
        if (!_world.Bipeds.IsAlive(biped) || !IsVehicle(vehicle) || _world.Bipeds.Get(biped).IsSeated
            || (uint)seat >= (uint)((VehicleTag)_world.Objects.GetDefinition(vehicle)).Seats.Count)
        {
            return false;
        }

        ref VehicleData data = ref Pool.Get(_world.Objects.Get(vehicle).Details);
        if (!data.Riders[seat].IsNone)
        {
            return false;
        }

        data.Riders[seat] = biped;
        _world.Bipeds.Seat(biped, vehicle, seat);
        return true;
    }

    /// <summary>
    /// Gets a biped out of its seat, onto the ground beside the vehicle. As in Halo
    /// a fixed list of places is tried: beside its seat on its own side, then the
    /// other side, then behind, in front and above. It leaves with the vehicle's speed.
    /// </summary>
    /// <returns>False if it is not in a seat.</returns>
    internal bool Exit(DatumHandle biped)
    {
        if (!_world.Objects.Exists(biped) || _world.Objects.Get(biped).Type != ObjectType.Biped || !_world.Bipeds.Get(biped).IsSeated)
        {
            return false;
        }

        BipedData rider = _world.Bipeds.Get(biped);
        Vector3 leavesAt = _world.Objects.Get(biped).Position;
        Vector3 speed = Vector3.Zero;
        if (IsVehicle(rider.Vehicle))
        {
            ref VehicleData data = ref Pool.Get(_world.Objects.Get(rider.Vehicle).Details);
            var tag = (VehicleTag)_world.Objects.GetDefinition(rider.Vehicle);
            ObjectData body = _world.Objects.Get(rider.Vehicle);
            int seat = rider.Seat - 1;
            if ((uint)seat < GameState.MaxSeats && data.Riders[seat] == biped)
            {
                data.Riders[seat] = DatumHandle.None;
            }

            speed = data.Velocity;
            leavesAt = FindExit(body, tag, (uint)seat < (uint)tag.Seats.Count ? tag.Seats[seat].Position : Vector3.Zero, biped);
        }

        _world.Bipeds.Unseat(biped, leavesAt, speed);
        return true;
    }

    /// <summary>Where a rider can stand after getting out: the first of a fixed list of places that has ground under it and nothing in the way.</summary>
    private Vector3 FindExit(in ObjectData body, VehicleTag tag, Vector3 seat, DatumHandle biped)
    {
        var rider = (BipedTag)_world.Objects.GetDefinition(biped);
        float aside = tag.Size.X / 2 + rider.Radius + 0.4f;
        float along = tag.Size.Z / 2 + rider.Radius + 0.4f;
        float side = seat.X < 0 ? -1 : 1;
        Vector3 from = body.Position + Vector3.Transform(seat, body.Rotation);
        ReadOnlySpan<Vector3> places =
        [
            new(side * aside, 0, seat.Z), new(-side * aside, 0, seat.Z), new(side * aside, 0, 0), new(-side * aside, 0, 0),
            new(0, 0, along), new(0, 0, -along),
        ];
        foreach (Vector3 place in places)
        {
            // Out to the place at the height of the seat, then down to the ground.
            Vector3 over = body.Position + Vector3.Transform(place with { Y = seat.Y + rider.Height / 2 }, body.Rotation);
            Vector3 step = over - from;
            if (RayCaster.Cast(_world, from, Vector3.Normalize(step), step.Length(), RayTarget.Scenery, rider.Radius * 0.5f) is null
                && RayCaster.Cast(_world, over, -Vector3.UnitY, ExitDrop + rider.Height, RayTarget.Scenery) is RayHit ground
                && ground.Distance >= rider.Height / 2)
            {
                return ground.Point + new Vector3(0, rider.Height / 2 + 0.02f, 0);
            }
        }

        // Boxed in on every side: out through the top.
        return body.Position + new Vector3(0, tag.Size.Y / 2 + rider.Height / 2 + 0.1f, 0);
    }

    /// <summary>Forgets riders who have died or gone, and throws everyone out of a vehicle that has gone over, as Halo does.</summary>
    private void DropRiders(ref VehicleData vehicle, VehicleTag tag)
    {
        bool isOver = Vector3.Transform(Vector3.UnitY, _world.Objects.Get(vehicle.Object).Rotation).Y < Overturned;
        for (int i = 0; i < GameState.MaxSeats; i++)
        {
            DatumHandle rider = vehicle.Riders[i];
            if (rider.IsNone)
            {
                continue;
            }

            if (!_world.Bipeds.IsAlive(rider) || _world.Bipeds.Get(rider).Vehicle != vehicle.Object || i >= tag.Seats.Count)
            {
                vehicle.Riders[i] = DatumHandle.None;
            }
            else if (isOver)
            {
                Exit(rider);
            }
        }
    }

    /// <summary>Call when a vehicle is removed: whoever was in it is left where they sat.</summary>
    internal void Empty(DatumHandle vehicle)
    {
        VehicleData data = Get(vehicle);
        for (int i = 0; i < GameState.MaxSeats; i++)
        {
            if (_world.Objects.Exists(data.Riders[i]))
            {
                _world.Bipeds.Unseat(data.Riders[i], _world.Objects.Get(data.Riders[i]).Position, data.Velocity);
            }
        }
    }
}
