using System.Numerics;

namespace Engine.Core.Tags;

/// <summary>How a vehicle moves. The names are Halo's. Tanks, boats, fliers and turrets come later.</summary>
public enum VehicleType
{
    /// <summary>It drives on wheels, and steers towards where its driver looks.</summary>
    HumanJeep,
}

/// <summary>Who a seat is for.</summary>
public enum VehicleSeatType
{
    Passenger,

    /// <summary>Whoever sits here drives.</summary>
    Driver,

    /// <summary>Whoever sits here works the vehicle's gun, once vehicles have guns.</summary>
    Gunner,
}

/// <summary>What a mass point does besides rest on the ground. The names are Halo 2's.</summary>
[Flags]
public enum MassPointFlags
{
    None = 0,

    /// <summary>The engine turns it.</summary>
    Powered = 1 << 0,

    /// <summary>It turns the way the vehicle steers.</summary>
    FrontTurning = 1 << 1,

    /// <summary>It turns the other way, which tightens the turn.</summary>
    RearTurning = 1 << 2,
}

/// <summary>How a mass point grips the ground. The names are Halo's.</summary>
public enum MassPointFriction
{
    /// <summary>A wheel: it rolls forwards freely and grips sideways.</summary>
    Forward,

    /// <summary>A skid: it grips the same in every direction.</summary>
    Point,
}

/// <summary>
/// One of the balls a vehicle rests on, as in Halo. Each is sprung against the
/// ground under it and grips it, and that is all that holds the vehicle up.
/// </summary>
public sealed class VehicleMassPoint : TagStruct
{
    [TagField("What to call it, such as front left.")]
    public string Name { get; private set; } = "";

    [TagField("What it does besides rest on the ground.")]
    public MassPointFlags Flags { get; private set; }

    [TagField("Where it is, from the middle of the vehicle: to the right, up and back.", Unit = "m", Min = -100, Max = 100)]
    public Vector3 Position { get; private set; }

    [TagField("How big the ball is.", Unit = "m", Min = 0.01f, Max = 10)]
    public float Radius { get; private set; } = 0.4f;

    [TagField("How much of the vehicle's weight it carries, compared with the others.", Min = 0.01f, Max = 100)]
    public float RelativeMass { get; private set; } = 1;

    [TagField("How it grips.")]
    public MassPointFriction FrictionType { get; private set; }

    [TagField("How much of the ground's grip it has along the way it rolls. Low for a wheel.", Min = 0, Max = 10)]
    public float FrictionParallelScale { get; private set; } = 1;

    [TagField("How much of the ground's grip it has sideways. High for a wheel.", Min = 0, Max = 10)]
    public float FrictionPerpendicularScale { get; private set; } = 1;
}

/// <summary>What a seat lets its rider do.</summary>
[Flags]
public enum VehicleSeatFlags
{
    None = 0,
    /// <summary>Whoever sits here can fire and reload the weapon in their hands, as in Halo. A gunner works the vehicle's weapon and not their own.</summary>
    AllowsWeapons = 1 << 0,
}

/// <summary>A weapon that is part of a vehicle, worked by whoever is in its gunner's seat.</summary>
public sealed class VehicleWeapon : TagStruct
{
    [TagField("The weapon. One with a magazine of 0 never runs out.")]
    public TagReference<WeaponTag> Weapon { get; private set; }

    [TagField("Where it turns about, from the middle of the vehicle: to the right, up and back. Its shots start here.", Unit = "m", Min = -100, Max = 100)]
    public Vector3 Position { get; private set; }
}

/// <summary>Somewhere to sit in a vehicle.</summary>
public sealed class VehicleSeat : TagStruct
{
    [TagField("What to call it, such as driver. A rider's clips for sitting here will be looked up by this.")]
    public string Label { get; private set; } = "";

    [TagField("Who it is for.")]
    public VehicleSeatType Type { get; private set; }

    [TagField("Where the middle of whoever sits here goes, from the middle of the vehicle: to the right, up and back.", Unit = "m", Min = -100, Max = 100)]
    public Vector3 Position { get; private set; }

    [TagField("How near to it someone on foot has to be to get in.", Unit = "m", Min = 0.1f, Max = 100)]
    public float EntryDistance { get; private set; } = 2.5f;

    [TagField("Things to turn on.")]
    public VehicleSeatFlags Flags { get; private set; }

    [TagField("For a gunner's seat: how fast the vehicle's weapon turns to where its gunner looks. 0 for at once.", Unit = "°/s", Min = 0, Max = 10_000)]
    public float YawRate { get; private set; } = 240;

    [TagField("And how fast it tips up and down. 0 for at once.", Unit = "°/s", Min = 0, Max = 10_000)]
    public float PitchRate { get; private set; } = 180;

    [TagField("How far down and up it can point, from level.", Unit = "°", Min = -90, Max = 90)]
    public TagBounds PitchRange { get; private set; } = new(-15, 60);

    [TagField("How far it can turn to the right of straight ahead, as a negative angle. With both this and the next at 0, it turns all the way round.", Unit = "°", Min = -180, Max = 0)]
    public float YawMinimum { get; private set; }

    [TagField("How far it can turn to the left of straight ahead.", Unit = "°", Min = 0, Max = 180)]
    public float YawMaximum { get; private set; }
}

/// <summary>
/// Something to get into and drive. As in Halo it is a set of mass points on
/// springs, pushed along by the ones its engine turns, with nothing else holding
/// it up. Halo keeps the mass points in a tag of their own; here they are part of
/// this one.
/// </summary>
[Tag("vehicle", 1)]
public sealed class VehicleTag : Tag, IAppearance
{
    [TagField("What it looks like. With no model, it is drawn as a box.")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("Width, height and length of its body. Shots and people are stopped by a box this big.", Unit = "m", Min = 0.1f, Max = 100)]
    public Vector3 Size { get; private set; } = new(2.2f, 1.1f, 4.2f);

    [TagField("The color it is drawn in. Not used with a model.")]
    public TagColor Color { get; private set; } = new(0.42f, 0.46f, 0.36f);

    [TagField("How it moves.")]
    public VehicleType VehicleType { get; private set; }

    [TagField("How heavy it is.", Unit = "kg", Min = 1, Max = 1_000_000)]
    public float Mass { get; private set; } = 1400;

    [TagField("Where its weight is centered, from its middle: to the right, up and back. Lower is harder to tip over.", Unit = "m", Min = -100, Max = 100)]
    public Vector3 CenterOfMass { get; private set; } = new(0, -0.35f, 0);

    [TagField("How hard it is to spin, compared with a solid box of its size and weight.", Min = 0.1f, Max = 100)]
    public float MomentScale { get; private set; } = 1.4f;

    [TagField("Top speed going forwards.", Unit = "m/s", Min = 0, Max = 200)]
    public float MaximumForwardSpeed { get; private set; } = 15;

    [TagField("Top speed going backwards.", Unit = "m/s", Min = 0, Max = 200)]
    public float MaximumReverseSpeed { get; private set; } = 6;

    [TagField("How quickly its engine gets it up to speed.", Unit = "m/s²", Min = 0, Max = 500)]
    public float SpeedAcceleration { get; private set; } = 9;

    [TagField("How quickly it slows when the engine is not asked for anything. Braking is three times this.", Unit = "m/s²", Min = 0, Max = 500)]
    public float SpeedDeceleration { get; private set; } = 5;

    [TagField("The furthest its wheels turn to either side.", Unit = "°", Min = 0, Max = 80)]
    public float MaximumTurn { get; private set; } = 26;

    [TagField("How fast its wheels turn towards where the driver looks.", Unit = "°/s", Min = 1, Max = 10_000)]
    public float TurnRate { get; private set; } = 140;

    [TagField("How well the ground holds its mass points: the most grip one has, as a share of the weight on it.", Min = 0, Max = 10)]
    public float GroundFriction { get; private set; } = 1.1f;

    [TagField("How far a mass point's spring reaches below it. A vehicle at rest sits half this far into it.", Unit = "m", Min = 0.01f, Max = 10)]
    public float GroundDepth { get; private set; } = 0.3f;

    [TagField("How quickly its springs settle, from 0 for bouncing for ever to 1 for no bounce at all.", Min = 0, Max = 2)]
    public float GroundDampFraction { get; private set; } = 0.55f;

    [TagField("The steepest ground its engine can push against, as how far the ground's upward direction is from level: 1 is flat. Below the second its wheels only spin.", Min = 0, Max = 1)]
    public TagBounds GroundNormalLimits { get; private set; } = new(0.5f, 0.7f);

    [TagField("How much the air slows it. 0 for not at all.", Unit = "per s", Min = 0, Max = 10)]
    public float AirFriction { get; private set; } = 0.05f;

    [TagField("Gravity pulls on it this many times as hard as on anything else.", Min = 0, Max = 10)]
    public float GravityScale { get; private set; } = 1;

    [TagField("An actor driving it counts as there once it is this near where it was going.", Unit = "m", Min = 0.5f, Max = 1_000)]
    public float AiDestinationRadius { get; private set; } = 3.5f;

    [TagField("How far from there an actor starts to slow down.", Unit = "m", Min = 0, Max = 1_000)]
    public float AiDecelerationDistance { get; private set; } = 12;

    [TagField("The most an actor opens the throttle, from 0 to 1, and the least while it still has somewhere to go.", Min = 0, Max = 1)]
    public TagBounds AiThrottle { get; private set; } = new(0.25f, 0.7f);

    [TagField("Whether it hurts whoever and whatever it runs into.")]
    public bool CausesCollisionDamage { get; private set; } = true;

    [TagField("How hard it has to run into someone to hurt them, and how much. With none, the one the globals name.")]
    public TagReference<CollisionDamageTag> CollisionDamage { get; private set; }

    [TagField("Damage it can take before it is destroyed. 0 for one that cannot be destroyed, as Halo's jeep cannot.", Min = 0, Max = 1_000_000)]
    public float Health { get; private set; }

    [TagField("What it is made of, which picks the damage effect's modifier for whatever it takes.")]
    public MaterialType Material { get; private set; } = MaterialType.Machine;

    [TagField("How much of a hit that lands on it is passed on to its driver, and to any player riding in it, as in Halo. Explosions are not passed on: they reach riders by themselves.", Min = 0, Max = 1)]
    public float RiderDamageFraction { get; private set; } = 0.2f;

    [TagField("Appears where it is destroyed.")]
    public TagReference<EffectTag> DestroyedEffect { get; private set; }

    [TagField("Done to whoever and whatever is near when it is destroyed, as an explosion. Its riders are out by then, and near.")]
    public TagReference<DamageEffectTag> DestroyedDamage { get; private set; }

    [TagField("The balls it rests on.", MaxCount = Simulation.GameState.MaxMassPoints)]
    public TagBlock<VehicleMassPoint> MassPoints { get; private set; } = TagBlock<VehicleMassPoint>.Empty;

    [TagField("Where riders sit. The first driver's seat is the one that steers, and the first gunner's seat works its weapon.", MaxCount = Simulation.GameState.MaxSeats)]
    public TagBlock<VehicleSeat> Seats { get; private set; } = TagBlock<VehicleSeat>.Empty;

    [TagField("The weapon that is part of it. Halo allows four; one is all that is worked so far.", MaxCount = 1)]
    public TagBlock<VehicleWeapon> Weapons { get; private set; } = TagBlock<VehicleWeapon>.Empty;

    /// <summary>The place among its seats of the first of a type, or -1.</summary>
    public int FindSeat(VehicleSeatType type)
    {
        for (int i = 0; i < Seats.Count; i++)
        {
            if (Seats[i].Type == type)
            {
                return i;
            }
        }

        return -1;
    }

    public ObjectShape Shape => ObjectShape.Box;

    public override IEnumerable<(string Field, string Message)> FindWarnings()
    {
        if (MassPoints.Count == 0)
        {
            yield return ("mass_points", "With no mass points it has nothing to rest on, and falls through the level.");
        }
        else if (!MassPoints.Any(point => (point.Flags & MassPointFlags.Powered) != 0))
        {
            yield return ("mass_points", "None of its mass points is powered, so it cannot be driven.");
        }

        if (!Seats.Any(seat => seat.Type == VehicleSeatType.Driver))
        {
            yield return ("seats", "It has no driver's seat, so nobody can drive it.");
        }

        bool hasWeapon = Weapons.Any(weapon => weapon.Weapon.Slot is not null);
        if (hasWeapon != Seats.Any(seat => seat.Type == VehicleSeatType.Gunner))
        {
            yield return hasWeapon
                ? ("weapons", "It has a weapon but no gunner's seat, so nobody can fire it.")
                : ("seats", "It has a gunner's seat but no weapon, so whoever sits there has nothing to fire.");
        }
    }
}
