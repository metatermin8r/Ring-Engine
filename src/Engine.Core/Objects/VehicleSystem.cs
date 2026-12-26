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

    /// <summary>How long passengers stay in a vehicle whose driver has got out.</summary>
    private const float SecondsWithoutADriver = 0.5f;

    /// <summary>How near an actor has to be to get into a vehicle by itself, when a script has not said.</summary>
    internal const float UsualEnterableDistance = 12;

    /// <summary>A rider's middle is this far above where their feet go when they get out.</summary>
    private const float ExitDrop = 4;

    private readonly World _world;

    internal VehicleSystem(World world) => _world = world;

    private DatumPool<VehicleData> Pool => _world.State.Vehicles;

    /// <summary>The rest of a vehicle's state.</summary>
    public VehicleData Get(DatumHandle vehicle) => Pool.Get(_world.Objects.Get(vehicle).Details);

    /// <summary>The vehicle in one of the level's places for vehicles, or none if that place is free. For what is heard and seen, which keeps one of something for each.</summary>
    public DatumHandle FindInSlot(int slot) => Pool.HandleAt(slot) is { IsNone: false } details ? Pool.Get(details).Object : DatumHandle.None;

    private bool IsVehicle(DatumHandle handle) => _world.Objects.Exists(handle) && _world.Objects.Get(handle).Type == ObjectType.Vehicle;

    /// <summary>The live vehicle made from one of the level's placements, or none.</summary>
    internal DatumHandle FindPlaced(int placement)
    {
        foreach (DatumHandle details in Pool)
        {
            DatumHandle vehicle = Pool.Get(details).Object;
            if (_world.Objects.Get(vehicle).Placement == placement)
            {
                return vehicle;
            }
        }

        return DatumHandle.None;
    }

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

    /// <summary>
    /// Where the middle of whoever is in a seat goes, and which way the vehicle faces.
    /// A gunner's seat goes round with the vehicle's weapon, so that its gunner stays behind it.
    /// </summary>
    public (Vector3 Position, Quaternion Rotation) FindSeat(DatumHandle vehicle, int seat)
    {
        ObjectData body = _world.Objects.Get(vehicle);
        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        Vector3 place = tag.Seats[seat].Position;
        VehicleData data = Get(vehicle);
        if (!data.Weapon.IsNone && seat == tag.FindSeat(VehicleSeatType.Gunner) && (tag.Seats[seat].Flags & VehicleSeatFlags.FixedInPlace) == 0)
        {
            Vector3 pivot = tag.Weapons[0].Position;
            place = pivot + Vector3.Transform(place - pivot, Quaternion.CreateFromYawPitchRoll(data.WeaponYaw, 0, 0));
        }

        return (body.Position + Vector3.Transform(place, body.Rotation), body.Rotation);
    }

    // ---- Running into people ----

    /// <summary>The rules for what a vehicle's hits do: its own, or else the ones the level's globals name. Null if there are none.</summary>
    internal CollisionDamageTag? FindCollisionDamage(DatumHandle vehicle) =>
        ((VehicleTag)_world.Objects.GetDefinition(vehicle)).CollisionDamage.Tag ?? _world.Level.Globals.CollisionDamage.Tag;

    /// <summary>
    /// Hurts and throws whoever a moving vehicle has run into. Their body is already
    /// kept out of the vehicle's by the physics library, which carries them along in
    /// front of it. This is what makes that cost them something. How much depends on
    /// how fast the two came together, as the collision damage tag says. The throw
    /// leaves them going as fast as the vehicle, so one hit is one hit.
    /// As in Halo, someone who has just got out of it is spared, and so is anyone
    /// standing on it. Whoever is driving is blamed.
    /// </summary>
    private void RunInto(ref VehicleData vehicle, VehicleTag tag)
    {
        CollisionDamageTag? rules = tag.CollisionDamage.Tag ?? _world.Level.Globals.CollisionDamage.Tag;
        DamageEffectTag? damage = _world.Level.Globals.VehicleKilledUnitDamage.Tag;
        if (rules is null || damage is null || !tag.CausesCollisionDamage || vehicle.Velocity.Length() < rules.MinimumVelocity)
        {
            return;
        }

        DatumHandle handle = vehicle.Object;
        ObjectData body = _world.Objects.Get(handle);
        DatumHandle driver = FindDriver(handle);
        Vector3 given = Collisions.HitBipeds(_world, new Hitter(
            handle, body.Position, body.Rotation, tag.Size / 2, vehicle.Velocity, vehicle.Spin, tag.Mass, driver,
            driver.IsNone ? Team.None : _world.Bipeds.Get(driver).Team,
            driver.IsNone ? 1 : _world.Bipeds.FindDamageScale(driver), Reach: 0), rules, damage);

        // It loses what it gave them, which for anything as heavy as a vehicle is very little.
        vehicle.Velocity -= given / tag.Mass;
    }

    /// <summary>
    /// True if a vehicle is about to run over someone standing at a place: it is going
    /// fast enough to hurt, and within a second and a half will pass close enough to touch them.
    /// </summary>
    /// <param name="aside">Which way to step to get clear of it: across its path, to the side they are already on.</param>
    internal bool IsBearingDownOn(DatumHandle vehicle, Vector3 place, float radius, out Vector3 aside)
    {
        aside = Vector3.Zero;
        if (!IsVehicle(vehicle) || FindCollisionDamage(vehicle) is not CollisionDamageTag rules
            || _world.Level.Globals.VehicleKilledUnitDamage.Tag is null
            || !((VehicleTag)_world.Objects.GetDefinition(vehicle)).CausesCollisionDamage)
        {
            return false;
        }

        Vector3 velocity = Get(vehicle).Velocity with { Y = 0 };
        float speed = velocity.Length();
        if (speed < Math.Max(rules.MinimumVelocity, rules.ImpactSpeed.Min) || speed < 0.1f)
        {
            return false;
        }

        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        Vector3 heading = velocity / speed;
        Vector3 to = (place - _world.Objects.Get(vehicle).Position) with { Y = 0 };
        float ahead = Vector3.Dot(to, heading);
        Vector3 off = to - heading * ahead;
        float width = tag.Size.X / 2 + radius + DangerMargin;
        if (ahead < 0 || ahead > tag.Size.Z / 2 + speed * SecondsOfWarning || off.Length() > width)
        {
            return false;
        }

        // Dead ahead of it, either side will do, so the right is picked.
        Vector3 across = off.Length() > 0.05f ? off / off.Length() : new Vector3(-heading.Z, 0, heading.X);
        aside = place + across * (width + DangerMargin - off.Length());
        return true;
    }

    /// <summary>How far ahead of itself a vehicle is dangerous, as time, and how much room to leave beside it.</summary>
    private const float SecondsOfWarning = 1.5f;
    private const float DangerMargin = 1;

    // ---- Its weapon ----

    /// <summary>
    /// Gives a new vehicle the weapon its tag says is part of it, as Halo makes a
    /// vehicle's weapons along with it. The object system calls this, and makes the
    /// weapon (Law 5). With no room for another weapon, the vehicle goes without.
    /// </summary>
    internal void Arm(DatumHandle vehicle)
    {
        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        if (tag.Weapons.Count == 0 || tag.Weapons[0].Weapon.Slot is not TagSlot slot)
        {
            return;
        }

        ObjectData body = _world.Objects.Get(vehicle);
        DatumHandle weapon = _world.Objects.Create(_world.Level.FindDefinition(slot), body.Position, body.Rotation);
        if (weapon.IsNone)
        {
            return;
        }

        // It belongs to the vehicle, so it is not a loose object: nothing can pick it up or knock it about.
        _world.Physics.Remove(weapon);
        _world.State.Weapons.Get(_world.Objects.Get(weapon).Details).Owner = vehicle;
        ref VehicleData data = ref Pool.Get(body.Details);
        data.Weapon = weapon;
        PlaceWeapon(data, tag);
    }

    /// <summary>
    /// The vehicle's weapon, if a rider is the one who works it: whoever is in the
    /// first gunner's seat. None for anyone else.
    /// </summary>
    internal DatumHandle FindWeapon(in BipedData rider)
    {
        if (!rider.IsSeated || !IsVehicle(rider.Vehicle))
        {
            return DatumHandle.None;
        }

        DatumHandle weapon = Get(rider.Vehicle).Weapon;
        var tag = (VehicleTag)_world.Objects.GetDefinition(rider.Vehicle);
        return rider.Seat - 1 == tag.FindGunnerSeat() && _world.Objects.Exists(weapon) ? weapon : DatumHandle.None;
    }

    /// <summary>True if a rider's seat lets them use the weapon in their hands.</summary>
    internal bool AllowsWeapons(in BipedData rider) =>
        rider.IsSeated && IsVehicle(rider.Vehicle)
        && _world.Objects.GetDefinition(rider.Vehicle) is VehicleTag tag && (uint)(rider.Seat - 1) < (uint)tag.Seats.Count
        && (tag.Seats[rider.Seat - 1].Flags & VehicleSeatFlags.AllowsWeapons) != 0;

    /// <summary>
    /// Turns a vehicle's weapon towards where its gunner looks, no faster than the
    /// gunner's seat allows and no further, as in Halo. With no gunner it stays
    /// as it was left.
    /// </summary>
    private void AimWeapon(ref VehicleData vehicle, VehicleTag tag)
    {
        if (vehicle.Weapon.IsNone)
        {
            return;
        }

        if (!_world.Objects.Exists(vehicle.Weapon))
        {
            vehicle.Weapon = DatumHandle.None;
            return;
        }

        int seat = tag.FindGunnerSeat();
        if (seat >= 0 && _world.Bipeds.IsAlive(vehicle.Riders[seat]))
        {
            const float Radians = MathF.PI / 180;
            VehicleSeat limits = tag.Seats[seat];

            // Which way the gunner looks, as seen from the vehicle.
            Vector3 look = Vector3.Transform(-Vector3.UnitZ, BipedSystem.AimRotation(_world.Bipeds.Get(vehicle.Riders[seat])));
            look = Vector3.Transform(look, Quaternion.Conjugate(_world.Objects.Get(vehicle.Object).Rotation));
            float yaw = MathF.Atan2(-look.X, -look.Z);
            float pitch = Math.Clamp(MathF.Asin(Math.Clamp(look.Y, -1, 1)), limits.PitchRange.Min * Radians, limits.PitchRange.Max * Radians);
            float mostYaw = limits.YawRate > 0 ? limits.YawRate * Radians * EngineInfo.SecondsPerTick : MathF.Tau;
            float mostPitch = limits.PitchRate > 0 ? limits.PitchRate * Radians * EngineInfo.SecondsPerTick : MathF.Tau;
            if (limits.YawMinimum != 0 || limits.YawMaximum != 0)
            {
                // It cannot go all the way round, so it turns back the way it came and not through the stop.
                yaw = Math.Clamp(yaw, limits.YawMinimum * Radians, limits.YawMaximum * Radians);
                vehicle.WeaponYaw += Math.Clamp(yaw - vehicle.WeaponYaw, -mostYaw, mostYaw);
            }
            else
            {
                float turn = MathF.IEEERemainder(yaw - vehicle.WeaponYaw, MathF.Tau);
                vehicle.WeaponYaw = MathF.IEEERemainder(vehicle.WeaponYaw + Math.Clamp(turn, -mostYaw, mostYaw), MathF.Tau);
            }

            vehicle.WeaponPitch += Math.Clamp(pitch - vehicle.WeaponPitch, -mostPitch, mostPitch);
        }

        PlaceWeapon(vehicle, tag);
    }

    /// <summary>Puts a vehicle's weapon where it is mounted, pointing the way it has been turned.</summary>
    private void PlaceWeapon(in VehicleData vehicle, VehicleTag tag)
    {
        ObjectData body = _world.Objects.Get(vehicle.Object);
        ref ObjectData weapon = ref _world.State.Objects.Get(vehicle.Weapon);
        weapon.Position = body.Position + Vector3.Transform(tag.Weapons[0].Position, body.Rotation);
        weapon.Rotation = body.Rotation * Quaternion.CreateFromYawPitchRoll(vehicle.WeaponYaw, vehicle.WeaponPitch, 0);
    }

    /// <summary>Call when a vehicle has been put somewhere else, so that its weapon goes with it at once.</summary>
    internal void Settle(DatumHandle vehicle)
    {
        VehicleData data = Get(vehicle);
        if (_world.Objects.Exists(data.Weapon))
        {
            PlaceWeapon(data, (VehicleTag)_world.Objects.GetDefinition(vehicle));
        }
    }

    // ---- Moving ----

    /// <summary>Moves every vehicle one tick. Call before bipeds move, so that riders go with them.</summary>
    internal void Update()
    {
        foreach (DatumHandle details in Pool)
        {
            ref VehicleData vehicle = ref Pool.Get(details);
            var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle.Object);
            if (vehicle.DestroyedAt != 0 && _world.Tick - vehicle.DestroyedAt >= EngineInfo.ToTicks(_world.Level.Globals.BodyGarbageTime)
                && IsFarFromPlayers(vehicle.Object))
            {
                // A wreck is cleared away as a body is: once it has lain long enough and no player is near.
                _world.Objects.Destroy(vehicle.Object);
                continue;
            }

            DropRiders(ref vehicle, tag);
            LeaveWithTheDriver(ref vehicle);
            ObjectData was = _world.Objects.Get(vehicle.Object);
            Step(ref vehicle, tag, out Crash crash);
            if ((tag.Flags & VehicleFlags.EarlyMover) != 0)
            {
                // Whoever stands in one that carries people is turned with it, as on a platform.
                float swing = MathF.IEEERemainder(
                    BipedSystem.FindYaw(_world.Objects.Get(vehicle.Object).Rotation) - BipedSystem.FindYaw(was.Rotation), MathF.Tau);
                if (swing != 0)
                {
                    _world.Bipeds.TurnRiders(was.Position, was.Rotation, tag.Size, tag, swing);
                }
            }

            RunInto(ref vehicle, tag);
            AimWeapon(ref vehicle, tag);

            // Last, because a crash can destroy it, and then there is nothing left here to work on.
            Collide(vehicle.Object, tag, crash);
        }
    }

    /// <summary>What a vehicle ran into as it moved: how much speed it lost, which vehicle it hit if it was one, and how much speed that one took up.</summary>
    private readonly record struct Crash(float Speed, DatumHandle Into, float Theirs);

    private void Step(ref VehicleData vehicle, VehicleTag tag, out Crash crash)
    {
        if (tag.VehicleType == VehicleType.HumanPlane)
        {
            Fly(ref vehicle, tag, out crash);
            return;
        }

        const float Tick = EngineInfo.SecondsPerTick;
        ref ObjectData body = ref _world.State.Objects.Get(vehicle.Object);
        Quaternion rotation = body.Rotation;
        Vector3 up = Vector3.Transform(Vector3.UnitY, rotation);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        Vector3 center = body.Position + Vector3.Transform(tag.CenterOfMass, rotation);
        float gravity = _world.Level.Physics.Gravity * tag.GravityScale;

        // What the driver asks for: how hard to go, whether to brake, and which way to head.
        float throttle = 0;
        bool brakes = false;
        float wantedSteering = 0;
        if (TryFindControls(vehicle, out BipedData controls))
        {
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
        Support(ref vehicle, tag, rotation, center, gravity, throttle, brakes, ref force, ref torque);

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
        Move(ref vehicle, tag, ref body, center, out crash);
        _world.Physics.MoveVehicle(vehicle.Object);
    }

    // ---- Flying ----

    /// <summary>
    /// Flies a vehicle of Halo's human_plane type for one tick. How Halo turns its
    /// fields into forces is not known, so this is ours, under Halo's field names.
    /// Its pilot asks for a speed forwards, sideways and upwards, and it gets there
    /// as fast as its accelerations allow. It turns to where the pilot looks, tips
    /// into a slide and noses down into speed. With a pilot its engines carry its
    /// weight. With none it has weight like anything else, and comes down onto its
    /// mass points, which are its legs. It never tumbles: which way up it is is
    /// worked, not solved.
    ///
    /// Hovering is the simple way to fly, which Halo's scripts can switch a vehicle
    /// to: no weight, nothing from the ground, and the speed asked for is the speed
    /// it gets, within the same limits. A pilot following points flies like that.
    /// </summary>
    private void Fly(ref VehicleData vehicle, VehicleTag tag, out Crash crash)
    {
        const float Tick = EngineInfo.SecondsPerTick;
        const float Radians = MathF.PI / 180;
        ref ObjectData body = ref _world.State.Objects.Get(vehicle.Object);
        Quaternion rotation = body.Rotation;
        Vector3 center = body.Position + Vector3.Transform(tag.CenterOfMass, rotation);
        float gravity = _world.Level.Physics.Gravity * tag.GravityScale;
        Vector3 nose = Vector3.Transform(-Vector3.UnitZ, rotation);
        float heading = MathF.Atan2(-nose.X, -nose.Z);
        var ahead = new Vector3(-MathF.Sin(heading), 0, -MathF.Cos(heading));
        var right = new Vector3(MathF.Cos(heading), 0, -MathF.Sin(heading));

        // What the pilot asks for.
        bool isFlown = vehicle.DestroyedAt == 0 & TryFindControls(vehicle, out BipedData controls);
        float slideSpeed = Math.Max(tag.MaximumLeftSlide, tag.MaximumRightSlide);
        (float go, float slide, float rise, float wantedHeading) = (0, 0, 0, heading);
        if (isFlown && tag.ThrusterEffect.Slot is TagSlot thrust)
        {
            // Its thrusters show while someone flies it, a few times a second each, and they take turns.
            ObjectData hull = _world.Objects.Get(vehicle.Object);
            for (int i = 0; i < tag.Thrusters.Count; i++)
            {
                if ((_world.Tick + i * TicksBetweenWheels) % TicksBetweenSlips == 0)
                {
                    _world.Effects.Create(
                        thrust, hull.Position + Vector3.Transform(tag.Thrusters[i].Position, hull.Rotation), Vector3.Transform(-Vector3.UnitY, hull.Rotation));
                }
            }
        }

        if (isFlown)
        {
            go = Math.Clamp(controls.Move.Y, -1, 1);
            slide = Math.Clamp(controls.Move.X, -1, 1);

            // Up and down are the jump and crouch buttons, as on Halo 3's flyer, or the up axis for whoever has one.
            rise = Math.Clamp(
                controls.MoveUp + ((controls.Buttons & PlayerButtons.Jump) != 0 ? 1 : 0) - ((controls.Buttons & PlayerButtons.Crouch) != 0 ? 1 : 0), -1, 1);
            wantedHeading = controls.Yaw;
            if (tag.HasHatch && (controls.Buttons & PlayerButtons.Reload) != 0 && (controls.LastButtons & PlayerButtons.Reload) == 0)
            {
                vehicle.HatchWanted = vehicle.HatchWanted != 0 ? 0 : 1;
            }
        }
        else
        {
            vehicle.IsHovering = 0;
        }

        var wanted = new Vector3(
            slide * (slide < 0 ? tag.MaximumLeftSlide : tag.MaximumRightSlide),
            rise * slideSpeed,
            go * (go >= 0 ? tag.MaximumForwardSpeed : tag.MaximumReverseSpeed));
        var speed = new Vector3(Vector3.Dot(vehicle.Velocity, right), vehicle.Velocity.Y, Vector3.Dot(vehicle.Velocity, ahead));
        bool hovers = isFlown && vehicle.IsHovering != 0;
        vehicle.Grounded = 0;
        if (hovers)
        {
            speed = new Vector3(
                Approach(speed.X, wanted.X, tag.SlideAcceleration, tag.SlideDeceleration),
                Approach(speed.Y, wanted.Y, tag.SlideAcceleration, tag.SlideDeceleration),
                Approach(speed.Z, wanted.Z, tag.SpeedAcceleration, tag.SpeedDeceleration));
            vehicle.Velocity = right * speed.X + Vector3.UnitY * speed.Y + ahead * speed.Z;
        }
        else
        {
            // Its weight, and what the ground does to its legs. Whichever way its mass points would turn it is left out.
            Vector3 force = new(0, -tag.Mass * gravity, 0);
            Vector3 unused = Vector3.Zero;
            Support(ref vehicle, tag, rotation, center, gravity, 0, brakes: true, ref force, ref unused);
            if (isFlown)
            {
                // The engines carry the weight, and push towards the speed asked for.
                force.Y += tag.Mass * gravity;
                var push = new Vector3(
                    Approach(speed.X, wanted.X, tag.SlideAcceleration, tag.SlideDeceleration) - speed.X,
                    Approach(speed.Y, wanted.Y, tag.SlideAcceleration, tag.SlideDeceleration) - speed.Y,
                    Approach(speed.Z, wanted.Z, tag.SpeedAcceleration, tag.SpeedDeceleration) - speed.Z);
                force += (right * push.X + Vector3.UnitY * push.Y + ahead * push.Z) * (tag.Mass / Tick);
            }
            else
            {
                force -= vehicle.Velocity * (tag.Mass * tag.AirFriction);
            }

            vehicle.Velocity += force / tag.Mass * Tick;
        }

        float topSpeed = _world.Level.Physics.MaxSpeed;
        if (vehicle.Velocity.Length() > topSpeed)
        {
            vehicle.Velocity = Vector3.Normalize(vehicle.Velocity) * topSpeed;
        }

        // Which way it faces: round to where the pilot looks, tipped into a slide and nosed down into speed.
        float turn = tag.TurnRate * Radians * Tick;
        heading += Math.Clamp(MathF.IEEERemainder(wantedHeading - heading, MathF.Tau), -turn, turn);
        float bank = tag.BankAngle * Radians;
        float wantedBank = slideSpeed > 0 && isFlown ? -Math.Clamp(Vector3.Dot(vehicle.Velocity, right) / slideSpeed, -1, 1) * bank : 0;
        float wantedLean = tag.MaximumForwardSpeed > 0 && isFlown
            ? Math.Clamp(Vector3.Dot(vehicle.Velocity, ahead) / tag.MaximumForwardSpeed, -1, 1) * bank * tag.PitchRatio
            : 0;
        vehicle.Bank = Tip(vehicle.Bank, wantedBank, bank, tag);
        vehicle.Lean = Tip(vehicle.Lean, wantedLean, bank, tag);
        Quaternion facing = Quaternion.CreateFromYawPitchRoll(heading, -vehicle.Lean, vehicle.Bank);

        // Moving turns it by its spin, so the spin is whatever takes it from how it is to how it should be.
        Quaternion change = Quaternion.Normalize(facing * Quaternion.Conjugate(rotation));
        change = change.W < 0 ? Quaternion.Negate(change) : change;
        var axis = new Vector3(change.X, change.Y, change.Z);
        float half = axis.Length();
        vehicle.Spin = half < 1e-7f ? Vector3.Zero : axis / half * (2 * MathF.Atan2(half, change.W) / Tick);
        Move(ref vehicle, tag, ref body, center, out crash);
        Work(ref vehicle, tag, body, isFlown);
        _world.Physics.MoveVehicle(vehicle.Object);
    }

    /// <summary>A speed one tick nearer the speed wanted: gaining at one rate, and losing at another.</summary>
    private static float Approach(float speed, float wanted, float gain, float loss)
    {
        // It is losing speed while it is going faster than asked, or the other way.
        bool isSlowing = MathF.Abs(wanted) < MathF.Abs(speed) || wanted * speed < 0;
        float most = (isSlowing ? loss : gain) * EngineInfo.SecondsPerTick;
        return speed + Math.Clamp(wanted - speed, -most, most);
    }

    /// <summary>How far tipped a flyer is one tick on: over at its apply time, and back level at its decay time.</summary>
    private static float Tip(float now, float wanted, float most, VehicleTag tag)
    {
        float time = MathF.Abs(wanted) > MathF.Abs(now) ? tag.BankApplyTime : tag.BankDecayTime;
        float step = time > 0 ? most / time * EngineInfo.SecondsPerTick : float.MaxValue;
        return now + Math.Clamp(wanted - now, -step, step);
    }

    /// <summary>
    /// Works a flyer's legs and its hatch. The legs are down whenever nobody is flying
    /// it, and when the ground is near below it. The hatch goes where it was told.
    /// </summary>
    private void Work(ref VehicleData vehicle, VehicleTag tag, in ObjectData body, bool isFlown)
    {
        const float Tick = EngineInfo.SecondsPerTick;
        bool isNearGround = !isFlown
            || RayCaster.Cast(_world, body.Position, -Vector3.UnitY, tag.LandingHeight, RayTarget.Scenery) is not null;
        float legs = tag.LandingTime > 0 ? Tick / tag.LandingTime : 1;
        vehicle.Landing = Math.Clamp(vehicle.Landing + (isNearGround ? legs : -legs), 0, 1);
        float hatch = tag.HatchTime > 0 ? Tick / tag.HatchTime : 1;
        vehicle.Hatch = Math.Clamp(vehicle.Hatch + (vehicle.HatchWanted != 0 && tag.HasHatch ? hatch : -hatch), 0, 1);
    }

    /// <summary>Opens or shuts a vehicle's hatch, which then moves at its own speed. False if it has none.</summary>
    internal bool SetHatch(DatumHandle vehicle, bool isOpen)
    {
        if (!IsVehicle(vehicle) || !((VehicleTag)_world.Objects.GetDefinition(vehicle)).HasHatch)
        {
            return false;
        }

        Pool.Get(_world.Objects.Get(vehicle).Details).HatchWanted = isOpen ? 1 : 0;
        return true;
    }

    /// <summary>Switches a flyer to the simple way of flying, or back. It only holds while someone is flying it.</summary>
    internal bool SetHovering(DatumHandle vehicle, bool hovers)
    {
        if (!IsVehicle(vehicle) || ((VehicleTag)_world.Objects.GetDefinition(vehicle)).VehicleType != VehicleType.HumanPlane)
        {
            return false;
        }

        Pool.Get(_world.Objects.Get(vehicle).Details).IsHovering = hovers ? 1 : 0;
        return true;
    }

    /// <summary>
    /// What the ground does to a vehicle through its mass points: each one that is on
    /// the ground is pushed up by its spring and grips, and a wheel is driven or braked.
    /// Adds it all to the force and the turning force, and counts the points that are down.
    /// </summary>
    private void Support(
        ref VehicleData vehicle, VehicleTag tag, Quaternion rotation, Vector3 center, float gravity, float throttle, bool brakes,
        ref Vector3 force, ref Vector3 torque)
    {
        const float Tick = EngineInfo.SecondsPerTick;
        Vector3 up = Vector3.Transform(Vector3.UnitY, rotation);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        float shares = 0;
        for (int i = 0; i < tag.MassPoints.Count; i++)
        {
            shares += tag.MassPoints[i].RelativeMass;
        }

        // It lands when it was off the ground a tick ago, and the first point to touch is the one that thumps.
        bool wasInTheAir = vehicle.Grounded == 0;
        TagSlot? thump = tag.SuspensionEffect.Slot;
        MaterialEffectsTag? thrown = tag.MaterialEffects.Tag;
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

            // What the ground is made of there changes how it holds the vehicle up and how it grips, as in Halo.
            GlobalsMaterial? surface = _world.Level.Globals.FindMaterial(MaterialFinder.Find(_world, ground));
            float depth = tag.GroundDepth * Math.Clamp(surface?.GroundDepthScale ?? 1, 0.25f, 1.9f);
            float damp = tag.GroundDampFraction * (surface?.GroundDampFractionScale ?? 1);

            // The spring. At rest, half way in, it carries its share of the weight. A softer one lets it sink further.
            vehicle.Grounded++;
            Vector3 normal = ground.Normal;
            float mass = tag.Mass * point.RelativeMass / shares;
            Vector3 speed = vehicle.Velocity + Vector3.Cross(vehicle.Spin, arm);
            float sinking = Vector3.Dot(speed, normal);
            if (wasInTheAir && thump is not null && -sinking >= LandingSpeed)
            {
                _world.Effects.Create(thump, ground.Point, normal);
                thump = null;
            }

            float stiffness = mass * gravity / (depth / 2);
            float push = stiffness * (reach - ground.Distance) - 2 * MathF.Sqrt(stiffness * mass) * damp * sinking;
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
                float grip = tag.GroundFriction * (surface?.GroundFrictionScale ?? 1) * push;
                bool isWheel = point.FrictionType == MassPointFriction.Forward;

                // Sideways it grips: as much as would stop the slide, up to what the ground gives.
                float most = grip * point.FrictionPerpendicularScale;
                pointForce += side * Math.Clamp(-mass * sliding / Tick * GripShare, -most, most);

                // Along the way it rolls, the engine pushes or the brakes hold. A skid grips that way as it does sideways.
                bool isDriven = isWheel && (point.Flags & MassPointFlags.Powered) != 0 && throttle != 0 && !brakes;
                float wanted = isDriven ? throttle * (throttle > 0 ? tag.MaximumForwardSpeed : tag.MaximumReverseSpeed) : 0;
                float limit = !isWheel ? grip * point.FrictionParallelScale
                    : isDriven ? Math.Min(mass * tag.SpeedAcceleration * FindTraction(tag, normal.Y, surface), grip)
                    : Math.Min(mass * tag.SpeedDeceleration * (brakes ? BrakeStrength : 1), grip);
                pointForce += roll * Math.Clamp(mass * (wanted - rolling) / Tick * GripShare, -limit, limit);

                // A wheel that slips throws up whatever the ground is made of, as in Halo: one that slides sideways,
                // one the brakes have locked, and one the engine spins faster than the ground will take. A few times
                // a second for each wheel, and the wheels take turns.
                if (thrown is not null && isWheel && (_world.Tick + i * TicksBetweenWheels) % TicksBetweenSlips == 0)
                {
                    bool spins = isDriven && limit >= grip && MathF.Abs(wanted - rolling) >= SlipSpeed;
                    bool isLocked = brakes && MathF.Abs(rolling) >= SlipSpeed;
                    if ((MathF.Abs(sliding) >= SlipSpeed || spins || isLocked)
                        && thrown.Find(MaterialEffectType.TireSlip, MaterialFinder.Find(_world, ground)) is TagSlot spray)
                    {
                        _world.Effects.Create(spray, ground.Point, normal);
                    }
                }
            }

            force += pointForce;
            torque += Vector3.Cross(arm, pointForce);
        }
    }

    /// <summary>How much of its engine's push a wheel gets on ground this steep: all of it on the flat, and none where it is too steep to climb.</summary>
    /// <summary>How fast a vehicle has to be coming down for its landing to thump, and how fast a wheel has to slip to throw anything up.</summary>
    private const float LandingSpeed = 2.5f;
    private const float SlipSpeed = 2.5f;

    /// <summary>A slipping wheel throws something up every so many ticks, and each wheel does it this many ticks after the one before.</summary>
    private const int TicksBetweenSlips = 8;
    private const int TicksBetweenWheels = 2;

    /// <param name="surface">What is different about the ground there, if anything.</param>
    internal static float FindTraction(VehicleTag tag, float upward, GlobalsMaterial? surface)
    {
        TagBounds limits = tag.GroundNormalLimits;
        if (surface is not null)
        {
            limits = new TagBounds(
                Math.Min(limits.Min * surface.GroundFrictionNormalK0Scale, 1), Math.Min(limits.Max * surface.GroundFrictionNormalK1Scale, 1));
        }

        return limits.Max <= limits.Min ? upward >= limits.Max ? 1 : 0 : Math.Clamp((upward - limits.Min) / (limits.Max - limits.Min), 0, 1);
    }

    /// <summary>
    /// Moves a vehicle by its speed and spin, unless that would take one of its
    /// mass points through something solid. Then, as in Halo, it loses the speed
    /// that took it there and tries again, and if it still cannot move it stays
    /// where it is for this tick. Another vehicle is solid too, and the two share
    /// the speed they met at by their weights, so a heavy one shoves a light one along.
    /// </summary>
    private void Move(ref VehicleData vehicle, VehicleTag tag, ref ObjectData body, Vector3 center, out Crash crash)
    {
        const float Tick = EngineInfo.SecondsPerTick;
        const int Tries = 3;
        crash = default;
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
                    blocked = Sweep(vehicle.Object, from, step / distance, distance, point.Radius * SolidShare);
                }
            }

            if (blocked is not RayHit wall)
            {
                (body.Position, body.Rotation) = (moved - Vector3.Transform(tag.CenterOfMass, turned), turned);
                return;
            }

            if (!wall.IsStructure && IsVehicle(wall.Handle))
            {
                // Each takes up its share of the speed they met at: the lighter one more of it.
                ref VehicleData other = ref Pool.Get(_world.Objects.Get(wall.Handle).Details);
                float weight = ((VehicleTag)_world.Objects.GetDefinition(wall.Handle)).Mass;
                float closing = -Vector3.Dot(vehicle.Velocity - other.Velocity, wall.Normal);
                if (closing > 0)
                {
                    float mine = closing * weight / (tag.Mass + weight);
                    float theirs = closing - mine;
                    vehicle.Velocity += wall.Normal * mine;
                    other.Velocity -= wall.Normal * theirs;
                    crash = mine > crash.Speed ? new Crash(mine, wall.Handle, theirs) : crash;
                }
            }
            else
            {
                // It keeps what speed it has along the wall.
                float into = Vector3.Dot(vehicle.Velocity, wall.Normal);
                vehicle.Velocity -= wall.Normal * Math.Min(into, 0);
                crash = -into > crash.Speed ? new Crash(-into, DatumHandle.None, 0) : crash;
            }

            // And half its spin.
            vehicle.Spin *= 0.5f;
        }
    }

    /// <summary>
    /// What a mass point would run into on its way: the level, solid scenery, or
    /// another vehicle. A vehicle it is already inside does not count, so that two
    /// that have been put on top of each other can drive apart.
    /// </summary>
    private RayHit? Sweep(DatumHandle self, Vector3 from, Vector3 direction, float distance, float radius)
    {
        RayHit? hit = RayCaster.Cast(_world, from, direction, distance, RayTarget.Ground, radius, self);
        if (hit is RayHit { IsStructure: false } found && IsVehicle(found.Handle))
        {
            ObjectData other = _world.Objects.Get(found.Handle);
            Vector3 half = ((VehicleTag)_world.Objects.GetDefinition(found.Handle)).Size / 2 + new Vector3(radius);
            Vector3 local = Vector3.Transform(from - other.Position, Quaternion.Conjugate(other.Rotation));
            if (MathF.Abs(local.X) <= half.X && MathF.Abs(local.Y) <= half.Y && MathF.Abs(local.Z) <= half.Z)
            {
                return RayCaster.Cast(_world, from, direction, distance, RayTarget.Scenery, radius);
            }
        }

        return hit;
    }

    // ---- Being hurt ----

    /// <summary>
    /// Has a crash cost something: the vehicle is hurt by how much speed it lost,
    /// as its collision damage tag says, and so is a vehicle it ran into, by how
    /// much that one took up. Their riders take their share. Each driver is
    /// blamed for what happens to the other.
    /// </summary>
    private void Collide(DatumHandle handle, VehicleTag tag, in Crash crash)
    {
        if (crash.Speed <= 0 || !tag.CausesCollisionDamage || FindCollisionDamage(handle) is not CollisionDamageTag rules)
        {
            return;
        }

        GlobalsTag globals = _world.Level.Globals;
        DamageEffectTag? damage = crash.Into.IsNone ? globals.VehicleEnvironmentCollisionDamage.Tag : globals.VehicleCollisionDamage.Tag;
        float mine = rules.FindScale(crash.Speed);
        float theirs = crash.Into.IsNone ? 0 : rules.FindScale(crash.Theirs);
        if (damage is null || (mine <= 0 && theirs <= 0))
        {
            return;
        }

        Vector3 at = _world.Objects.Get(handle).Position;
        DatumHandle driver = FindDriver(handle);
        DatumHandle otherDriver = crash.Into.IsNone ? DatumHandle.None : FindDriver(crash.Into);
        float most = Damage.Pick(_world, damage, 1);
        _world.Effects.Create(tag.CrashEffect.Slot ?? rules.Effect.Slot, at, Vector3.UnitY);
        if (theirs > 0)
        {
            Hurt(crash.Into, new DamageHit
            {
                Effect = damage,
                Amount = most * theirs,
                IsDirect = true,
                Point = at,
                Attacker = driver,
                Team = _world.Bipeds.FindTeam(driver),
            });
        }

        if (mine > 0)
        {
            Hurt(handle, new DamageHit
            {
                Effect = damage,
                Amount = most * mine,
                IsDirect = true,
                Point = at,
                Attacker = otherDriver,
                Team = _world.Bipeds.FindTeam(otherDriver),
            });
        }
    }

    /// <summary>
    /// Hurts a vehicle. A hit that lands on it passes a share to its driver and to
    /// any player riding in it, as in Halo: Combat Evolved. One with health is
    /// destroyed when it has taken that much. One without, like Halo's jeep,
    /// never is. An explosion throws it as well.
    /// </summary>
    internal void Hurt(DatumHandle handle, in DamageHit hit)
    {
        if (!IsVehicle(handle))
        {
            return;
        }

        var tag = (VehicleTag)_world.Objects.GetDefinition(handle);
        ref VehicleData vehicle = ref Pool.Get(_world.Objects.Get(handle).Details);
        vehicle.Velocity += hit.Push / tag.Mass;
        float amount = hit.Amount * (hit.Effect?.FindModifier(tag.Material) ?? 1);
        if (amount <= 0 || vehicle.DestroyedAt != 0)
        {
            // Nothing more can be done to a wreck but shove it.
            return;
        }

        vehicle.LastHurt = _world.Tick;
        if (hit.IsDirect && tag.RiderDamageFraction > 0)
        {
            // What is passed on lands nowhere in particular on them, so no part of them counts as hit.
            DatumHandle driver = FindDriver(handle);
            VehicleRiders riders = vehicle.Riders;
            for (int i = 0; i < GameState.MaxSeats; i++)
            {
                if (!riders[i].IsNone && (riders[i] == driver || riders[i] == _world.State.Player.Biped) && _world.Bipeds.IsAlive(riders[i]))
                {
                    _world.Bipeds.Hurt(riders[i], new DamageHit
                    {
                        Effect = hit.Effect,
                        // The damage effect can keep some or all of it from them, as Halo's pass-through penalty does.
                        Amount = hit.Amount * tag.RiderDamageFraction * (1 - Math.Clamp(hit.Effect?.VehiclePassthroughPenalty ?? 0, 0, 1)),
                        Point = hit.Point,
                        Attacker = hit.Attacker,
                        Team = hit.Team,
                    });
                }
            }
        }

        if (tag.Health <= 0)
        {
            return;
        }

        vehicle.Damage += amount;
        if (vehicle.Damage >= tag.Health)
        {
            Wreck(handle, tag, hit.Attacker, hit.Team);
        }
    }

    /// <summary>How much of its health a vehicle has left, from 1 down to 0. Always 1 for one that cannot be destroyed, and 0 for a wreck.</summary>
    public float FindHealth(DatumHandle vehicle)
    {
        float most = IsVehicle(vehicle) ? ((VehicleTag)_world.Objects.GetDefinition(vehicle)).Health : 0;
        return most <= 0 ? 1 : Get(vehicle).DestroyedAt != 0 ? 0 : Math.Clamp(1 - Get(vehicle).Damage / most, 0, 1);
    }

    /// <summary>True for a vehicle that has been destroyed and lies as a wreck.</summary>
    public bool IsWreck(DatumHandle vehicle) => IsVehicle(vehicle) && Get(vehicle).DestroyedAt != 0;

    /// <summary>
    /// Destroys a vehicle, as in Halo: its riders are put out, its weapon goes, it
    /// blows up, and what is left stays where it is as a wreck that nobody can get
    /// into. The blast reaches the riders it has just put out, and anything else
    /// near, other vehicles included. Whoever destroyed it is blamed for the blast.
    /// </summary>
    private void Wreck(DatumHandle handle, VehicleTag tag, DatumHandle attacker, Team team)
    {
        VehicleRiders riders = Get(handle).Riders;
        for (int i = 0; i < GameState.MaxSeats; i++)
        {
            Exit(riders[i]);
        }

        ref VehicleData vehicle = ref Pool.Get(_world.Objects.Get(handle).Details);
        DatumHandle mounted = vehicle.Weapon;
        (vehicle.DestroyedAt, vehicle.Weapon, vehicle.IsEnterable, vehicle.HadDriver) = (_world.Tick, DatumHandle.None, 0, 0);
        _world.Objects.Destroy(mounted);
        Vector3 at = _world.Objects.Get(handle).Position;
        _world.Effects.Create(tag.DestroyedEffect.Slot, at, Vector3.UnitY);
        if (tag.DestroyedDamage.Tag is DamageEffectTag blast)
        {
            _world.Actors.MakeNoise(NoiseVolume.Loud, at, attacker, isAtSource: false);
            Damage.Explode(_world, blast, at, 1, attacker, team);
        }
    }

    /// <summary>True if no player is within the distance that keeps a body, or a wreck, from being cleared away.</summary>
    private bool IsFarFromPlayers(DatumHandle vehicle)
    {
        float distance = _world.Level.Globals.BodyGarbageDistance;
        DatumHandle player = _world.State.Player.Biped;
        return distance <= 0 || !_world.Objects.Exists(player)
            || Vector3.DistanceSquared(_world.Objects.Get(player).Position, _world.Objects.Get(vehicle).Position) > distance * distance;
    }

    /// <summary>Clears away every wreck that no player is near, however long it has lain. Returns how many.</summary>
    internal int CollectGarbage()
    {
        int removed = 0;
        foreach (DatumHandle details in Pool)
        {
            DatumHandle vehicle = Pool.Get(details).Object;
            if (Pool.Get(details).DestroyedAt != 0 && IsFarFromPlayers(vehicle))
            {
                _world.Objects.Destroy(vehicle);
                removed++;
            }
        }

        return removed;
    }

    // ---- Turning it back over ----

    /// <summary>True for a vehicle that is tipped far enough to be turned back onto its wheels, and has nobody in it.</summary>
    public bool CanBeRighted(DatumHandle vehicle)
    {
        if (!IsVehicle(vehicle) || Get(vehicle).RightingEnd != 0 || Get(vehicle).DestroyedAt != 0)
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
            if (Vector3.Transform(Vector3.UnitY, body.Rotation).Y < Tilted || data.RightingEnd != 0 || data.DestroyedAt != 0)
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
        if (!data.Riders[seat].IsNone || data.DestroyedAt != 0)
        {
            return false;
        }

        data.Riders[seat] = biped;
        _world.Bipeds.Seat(biped, vehicle, seat);
        if (data.Encounter != 0)
        {
            // The vehicle belongs to an encounter, and whoever gets in joins it, as in Halo.
            _world.Actors.Squads.Join(biped, data.Encounter - 1);
        }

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
            bool isSeat = (uint)seat < (uint)tag.Seats.Count;
            leavesAt = FindExit(body, tag, isSeat ? tag.Seats[seat].Position : Vector3.Zero, isSeat ? tag.Seats[seat].ExitPosition : Vector3.Zero, biped);
        }

        _world.Bipeds.Unseat(biped, leavesAt, speed);
        return true;
    }

    /// <summary>Where a rider can stand after getting out: the first of a fixed list of places that has ground under it and nothing in the way.</summary>
    /// <param name="exit">Where its seat says to get out to, from the middle of the vehicle, or all zeros for the usual places.</param>
    private Vector3 FindExit(in ObjectData body, VehicleTag tag, Vector3 seat, Vector3 exit, DatumHandle biped)
    {
        var rider = (BipedTag)_world.Objects.GetDefinition(biped);
        if (exit != Vector3.Zero)
        {
            // A seat deep inside says where its rider goes: there, if there is ground under it that is not the
            // vehicle's own floor. Nothing is checked on the way, since the way is through the vehicle.
            Vector3 over = body.Position + Vector3.Transform(exit, body.Rotation) + new Vector3(0, rider.Height / 2, 0);
            if (RayCaster.Cast(_world, over, -Vector3.UnitY, ExitDrop + rider.Height, RayTarget.Scenery) is RayHit under)
            {
                return under.Point + new Vector3(0, rider.Height / 2 + 0.02f, 0);
            }
        }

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

    /// <summary>
    /// What is at a vehicle's controls this tick: a recording being played on it, which
    /// needs nobody in the seat, or failing that whatever its driver is doing. False if
    /// neither, and then nothing is working it.
    /// </summary>
    private bool TryFindControls(in VehicleData vehicle, out BipedData controls)
    {
        if (_world.Recordings.TryFindControls(vehicle.Object, out controls))
        {
            return true;
        }

        DatumHandle driver = FindDriver(vehicle.Object);
        if (driver.IsNone)
        {
            return false;
        }

        controls = _world.Bipeds.Get(driver);
        return true;
    }

    /// <summary>
    /// Has passengers that think for themselves get out of a vehicle whose driver has
    /// left, as in Halo 2. So friends riding with the player get out when the player does.
    /// </summary>
    private void LeaveWithTheDriver(ref VehicleData vehicle)
    {
        // A vehicle that a recording is working is being driven, whoever is or is not in the seat.
        if (!FindDriver(vehicle.Object).IsNone || _world.Recordings.IsPlaying(vehicle.Object))
        {
            (vehicle.HadDriver, vehicle.DriverGone) = (1, 0);
            return;
        }

        if (vehicle.HadDriver == 0)
        {
            return;
        }

        vehicle.DriverGone = vehicle.DriverGone == 0 ? _world.Tick : vehicle.DriverGone;
        if (_world.Tick - vehicle.DriverGone < EngineInfo.ToTicks(SecondsWithoutADriver))
        {
            return;
        }

        (vehicle.HadDriver, vehicle.DriverGone) = (0, 0);
        for (int i = 0; i < GameState.MaxSeats; i++)
        {
            DatumHandle rider = vehicle.Riders[i];
            if (!rider.IsNone && _world.Actors.Get(rider).IsActive && rider != _world.State.Player.Biped)
            {
                _world.Bipeds.LeaveSeat(rider);
            }
        }
    }

    // ---- What scripts and actors ask ----

    /// <summary>True for a vehicle that is the right way up enough to get into.</summary>
    public bool IsUpright(DatumHandle vehicle) =>
        IsVehicle(vehicle) && Get(vehicle).RightingEnd == 0 && Get(vehicle).DestroyedAt == 0 && Vector3.Transform(Vector3.UnitY, _world.Objects.Get(vehicle).Rotation).Y >= Tilted;

    /// <summary>True if a seat's label has some text in it, whatever the case, as Halo matches seats. No text matches every seat.</summary>
    private static bool Matches(VehicleSeat seat, string label) => label.Length == 0 || seat.Label.Contains(label, StringComparison.OrdinalIgnoreCase);

    /// <summary>The first empty seat whose label has some text in it, or -1.</summary>
    /// <param name="type">Only a seat of this type, or null for any.</param>
    public int FindFreeSeat(DatumHandle vehicle, string label, VehicleSeatType? type = null)
    {
        if (!IsVehicle(vehicle))
        {
            return -1;
        }

        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        VehicleData data = Get(vehicle);
        for (int i = 0; i < tag.Seats.Count; i++)
        {
            if (data.Riders[i].IsNone && Matches(tag.Seats[i], label) && (type is null || tag.Seats[i].Type == type))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Whoever is in the first seat of a type, or none.</summary>
    public DatumHandle FindRider(DatumHandle vehicle, VehicleSeatType type)
    {
        if (!IsVehicle(vehicle))
        {
            return DatumHandle.None;
        }

        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        VehicleData data = Get(vehicle);
        if (type == VehicleSeatType.Gunner)
        {
            // Whoever works the weapon, which may be the driver.
            int gunner = tag.FindGunnerSeat();
            return gunner >= 0 && _world.Objects.Exists(data.Riders[gunner]) ? data.Riders[gunner] : DatumHandle.None;
        }

        for (int i = 0; i < tag.Seats.Count; i++)
        {
            if (tag.Seats[i].Type == type)
            {
                return _world.Objects.Exists(data.Riders[i]) ? data.Riders[i] : DatumHandle.None;
            }
        }

        return DatumHandle.None;
    }

    /// <summary>True if someone is in a seat whose label has some text in it.</summary>
    public bool IsInSeat(DatumHandle vehicle, string label, DatumHandle unit)
    {
        if (!IsVehicle(vehicle) || unit.IsNone)
        {
            return false;
        }

        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        VehicleData data = Get(vehicle);
        for (int i = 0; i < tag.Seats.Count; i++)
        {
            if (data.Riders[i] == unit && Matches(tag.Seats[i], label))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Puts a unit straight into the first empty seat whose label has some text in it. False if there is none, or it cannot ride.</summary>
    internal bool Load(DatumHandle vehicle, string label, DatumHandle unit) =>
        FindFreeSeat(vehicle, label) is >= 0 and int seat && Enter(unit, vehicle, seat);

    /// <summary>Gets everyone out of the seats whose labels have some text in them. Returns how many got out.</summary>
    internal int Unload(DatumHandle vehicle, string label)
    {
        if (!IsVehicle(vehicle))
        {
            return 0;
        }

        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        int count = 0;
        for (int i = 0; i < tag.Seats.Count; i++)
        {
            DatumHandle rider = Get(vehicle).Riders[i];
            if (Matches(tag.Seats[i], label) && Exit(rider))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Lets actors get into a vehicle by themselves, or stops them. As in Halo, a new vehicle is closed to them.</summary>
    /// <param name="distance">How near they must be, or null to leave that as it was.</param>
    /// <param name="team">Their side, or null to leave that as it was.</param>
    /// <param name="ai">Their encounter or squad as scripts number it, or null to leave that as it was.</param>
    /// <summary>Makes a vehicle belong to an encounter or squad, so that actors who get in join it. The riders it has now join at once.</summary>
    /// <param name="ai">The encounter or squad, as scripts number them.</param>
    internal void SetEncounter(DatumHandle vehicle, int ai)
    {
        if (!IsVehicle(vehicle))
        {
            return;
        }

        ref VehicleData data = ref Pool.Get(_world.Objects.Get(vehicle).Details);
        data.Encounter = ai + 1;
        foreach (DatumHandle rider in data.Riders)
        {
            if (_world.Bipeds.IsAlive(rider))
            {
                _world.Actors.Squads.Join(rider, ai);
            }
        }
    }

    /// <param name="actor">The one kind of actor that may get in: an entry of the scenario's actor palette.</param>
    internal void SetEnterable(DatumHandle vehicle, bool isEnterable, float? distance = null, Team? team = null, int? ai = null, int? actor = null)
    {
        if (!IsVehicle(vehicle))
        {
            return;
        }

        ref VehicleData data = ref Pool.Get(_world.Objects.Get(vehicle).Details);
        if (!isEnterable)
        {
            (data.IsEnterable, data.EnterableDistance, data.EnterableTeam, data.EnterableAi, data.EnterableActor) = (0, 0, Team.None, 0, 0);
            return;
        }

        data.IsEnterable = 1;
        data.EnterableDistance = distance ?? data.EnterableDistance;
        data.EnterableTeam = team ?? data.EnterableTeam;
        data.EnterableAi = ai + 1 ?? data.EnterableAi;
        if (actor is int entry)
        {
            // A kind that nobody in the level is lets nobody in.
            var palette = _world.Level.Scenario.ActorPalette;
            TagSlot? kind = entry >= 0 && entry < palette.Count ? palette[entry].Actor.Slot : null;
            data.EnterableActor = kind is null ? int.MaxValue : _world.Level.Actors.IndexOf(kind) + 1 is > 0 and int found ? found : int.MaxValue;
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
