using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Vehicles running into each other and into walls: they are solid to each
/// other and share the speed they meet at, a hard enough crash hurts them and
/// whoever is driving, and one with health is destroyed when it has taken
/// enough. The level is a floor, a buggy with the player in it facing along
/// negative Z, and something in its way.
/// </summary>
public sealed class VehicleCrashTests : IDisposable
{
    private const string Player = "(list_get (players) 0)";

    /// <summary>The most a crash does to a vehicle, and what the player starts with.</summary>
    private const float Crash = 100;
    private const float PlayerHealth = 100000;

    private const string Buggy = """
        {
          "tag": "vehicle", "version": 1, "size": [2.2, 1.1, 4.2], "mass": MASS, "health": HEALTH, "rider_damage_fraction": 0.2,
          "destroyed_effect": "bang.effect", "destroyed_damage": "blast.damage_effect",
          "mass_points": [
            { "name": "front left", "flags": ["powered", "front_turning"], "position": [-1, -0.45, -1.45], "radius": 0.4 },
            { "name": "front right", "flags": ["powered", "front_turning"], "position": [1, -0.45, -1.45], "radius": 0.4 },
            { "name": "rear left", "flags": ["powered", "rear_turning"], "position": [-1, -0.45, 1.45], "radius": 0.4 },
            { "name": "rear right", "flags": ["powered", "rear_turning"], "position": [1, -0.45, 1.45], "radius": 0.4 }],
          "seats": [
            { "label": "driver", "type": "driver", "position": [-0.5, 0.5, 0.2] },
            { "label": "passenger", "type": "passenger", "position": [0.5, 0.5, 0.2] }]
        }
        """;

    private readonly TestLevel _level = new();

    public VehicleCrashTests()
    {
        _level.Write("crash.damage_effect", $$"""{ "tag": "damage_effect", "version": 1, "damage": {{Crash}} }""");
        _level.Write("bang.effect", """{ "tag": "effect", "version": 1 }""");
        _level.Write("blast.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 40, "radius": 8 }""");
        _level.Write("usual.collision_damage", """
            { "tag": "collision_damage", "version": 1, "minimum_velocity": 3, "impact_speed": [4, 14], "damage_scale": [0.2, 1] }
            """);
        _level.Write("game.globals", """
            {
              "tag": "globals", "version": 1, "collision_damage": "usual.collision_damage", "body_garbage_time": 2, "body_garbage_distance": 15,
              "vehicle_collision_damage": "crash.damage_effect", "vehicle_environment_collision_damage": "crash.damage_effect"
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        Write("buggy.vehicle", 1400, 1000);
        Write("truck.vehicle", 5600, 1000);
        Write("frail.vehicle", 1400, 150);
        Write("jeep.vehicle", 1400, 0);
        _level.Write("player.biped", $$"""{ "tag": "biped", "version": 1, "health": {{PlayerHealth}}, "shield": 0 }""");
        _level.Write("rider.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");
        _level.Write("block.scenery", """{ "tag": "scenery", "version": 1, "size": [12, 6, 2] }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private void Write(string name, float mass, float health) => _level.Write(name, Buggy
        .Replace("MASS", mass.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
        .Replace("HEALTH", health.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));

    /// <summary>Starts the level with a vehicle at (0, 40) and the player in its driver's seat.</summary>
    private (World World, DatumHandle Buggy) Start(string vehicle = "buggy.vehicle")
    {
        _level.Place("vehicles", vehicle, new Vector3(0, 1.2f, 40), "buggy");
        _level.SetPlayer("player.biped", new Vector3(-2.2f, 0, 40.2f));
        World world = _level.Start();
        Run(world, 60);
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"driver\")");
        return (world, _level.FindHandle(world, "buggy"));
    }

    private static PlayerInput Drive(float forward = 1) => PlayerInput.From(new Vector2(0, forward), 0, 0, PlayerButtons.None);

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    /// <summary>True if an effect is showing somewhere.</summary>
    private static bool HasEffect(World world)
    {
        foreach (DatumHandle handle in world.Objects)
        {
            if (world.Objects.Get(handle).Type == ObjectType.EffectInstance)
            {
                return true;
            }
        }

        return false;
    }

    // ---- Solid to each other ----

    [Fact]
    public void TwoVehicles_AreSolidToEachOther_AndShareTheSpeedTheyMeetAt()
    {
        _level.Place("vehicles", "buggy.vehicle", new Vector3(0, 1.2f, 15), "other");
        (World world, DatumHandle buggy) = Start();
        DatumHandle other = _level.FindHandle(world, "other");
        float nearest = float.MaxValue;
        float fastest = 0;
        for (int i = 0; i < 300; i++)
        {
            world.Update(Drive());
            nearest = Math.Min(nearest, world.Objects.Get(buggy).Position.Z - world.Objects.Get(other).Position.Z);

            // How fast the hit left it going, before the buggy's engine has pushed the pair of them any faster.
            fastest = fastest == 0 && world.Vehicles.Get(other).Velocity.Length() > 1 ? world.Vehicles.Get(other).Velocity.Length() : fastest;
        }

        // Never nearer than nose to tail, and the one that was parked has been shoved along.
        Assert.True(nearest > 3.6f, $"Their middles came within {nearest} m.");
        Assert.True(world.Objects.Get(other).Position.Z < 12, $"The other is still at {world.Objects.Get(other).Position}.");

        // It took up about half the speed they met at, being as heavy.
        Assert.True(fastest is > 5 and < 10, $"The other got up to {fastest} m/s.");
    }

    [Fact]
    public void ALightVehicle_IsShovedHarderThanAHeavyOne()
    {
        _level.Place("vehicles", "truck.vehicle", new Vector3(0, 1.2f, 15), "other");
        (World world, DatumHandle _) = Start();
        DatumHandle other = _level.FindHandle(world, "other");
        float fastest = 0;
        for (int i = 0; i < 200; i++)
        {
            world.Update(Drive());
            fastest = fastest == 0 && world.Vehicles.Get(other).Velocity.Length() > 1 ? world.Vehicles.Get(other).Velocity.Length() : fastest;
        }

        // Four times as heavy as what hit it, it takes up a fifth of the speed.
        Assert.True(fastest is > 1.5f and < 5, $"The truck got up to {fastest} m/s.");
    }

    // ---- Crashes ----

    [Fact]
    public void ACrash_HurtsBothVehicles_AndTheDriver()
    {
        _level.Place("vehicles", "buggy.vehicle", new Vector3(0, 1.2f, 15), "other");
        (World world, DatumHandle buggy) = Start();
        DatumHandle other = _level.FindHandle(world, "other");
        Run(world, 200, Drive());

        // Each took up about half of 15 m/s, which is under half the damage.
        float mine = world.Vehicles.Get(buggy).Damage;
        float theirs = world.Vehicles.Get(other).Damage;
        Assert.True(mine is > 20 and < 70, $"The buggy took {mine}.");
        Assert.True(theirs is > 20 and < 70, $"The other took {theirs}.");
        Assert.Equal(1 - mine / 1000, world.Vehicles.FindHealth(buggy), 3);

        // A fifth of what the buggy took is passed to whoever is driving it.
        Assert.Equal(PlayerHealth - mine * 0.2f, world.Bipeds.Get(world.Player.Biped).Health, 1);
    }

    [Theory]
    [InlineData(1f, true)]
    [InlineData(0.2f, false)]
    public void AWall_HurtsAVehicleThatHitsItHardEnough(float throttle, bool hurts)
    {
        _level.Place("scenery", "block.scenery", new Vector3(0, 3, 14), "wall");
        (World world, DatumHandle buggy) = Start();
        Run(world, 500, Drive(throttle));
        Assert.True(world.Objects.Get(buggy).Position.Z is > 16 and < 19, $"It is at {world.Objects.Get(buggy).Position}.");
        float taken = world.Vehicles.Get(buggy).Damage;
        if (hurts)
        {
            Assert.True(taken > 80, $"It took {taken}.");
        }
        else
        {
            Assert.Equal(0, taken);
        }
    }

    // ---- Being hurt and destroyed ----

    [Theory]
    [InlineData(0, 10)]
    [InlineData(0.5f, 5)]
    [InlineData(1, 0)]
    public void ADamageEffect_CanKeepAShareOfAHitOnAVehicleFromItsRiders(float penalty, float taken)
    {
        // The vehicle passes on a fifth of a hit of 50. The effect keeps this much of that back.
        _level.Write("dull.damage_effect", $$"""
            { "tag": "damage_effect", "version": 2, "vehicle_passthrough_penalty": {{penalty.ToString(System.Globalization.CultureInfo.InvariantCulture)}} }
            """);
        (World world, DatumHandle buggy) = Start();
        var effect = (DamageEffectTag)_level.FindTag("dull.damage_effect").Tag;
        Damage.Apply(world, buggy, new DamageHit { Amount = 50, IsDirect = true, Effect = effect });
        Assert.Equal(50, world.Vehicles.Get(buggy).Damage);
        Assert.Equal(PlayerHealth - taken, world.Bipeds.Get(world.Player.Biped).Health, 2);
    }

    [Fact]
    public void AHitOnAVehicle_PassesAShareToItsDriverAndToPlayers_ButAnExplosionDoesNot()
    {
        _level.Place("bipeds", "rider.biped", new Vector3(3, 0.95f, 44), "rider");
        (World world, DatumHandle buggy) = Start();
        DatumHandle rider = _level.FindHandle(world, "rider");
        Tell(world, "(unit_enter_vehicle rider buggy \"passenger\")");

        // Something lands on it: the driver takes a fifth. The passenger is neither driving nor a player.
        Damage.Apply(world, buggy, new DamageHit { Amount = 50, IsDirect = true });
        Assert.Equal(50, world.Vehicles.Get(buggy).Damage);
        Assert.Equal(PlayerHealth - 10, world.Bipeds.Get(world.Player.Biped).Health, 2);
        Assert.Equal(100, world.Bipeds.Get(rider).Health);

        // The player as a passenger still takes a share, and nobody is driving to take one.
        Tell(world, $"(unit_exit_vehicle {Player})");
        Tell(world, "(unit_exit_vehicle rider)");
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"passenger\")");
        Damage.Apply(world, buggy, new DamageHit { Amount = 50, IsDirect = true });
        Assert.Equal(PlayerHealth - 20, world.Bipeds.Get(world.Player.Biped).Health, 2);

        // An explosion hurts and throws the vehicle, and reaches riders by itself or not at all.
        Damage.Apply(world, buggy, new DamageHit { Amount = 50, Push = new Vector3(0, 1400 * 5, 0) });
        Assert.Equal(150, world.Vehicles.Get(buggy).Damage);
        Assert.Equal(PlayerHealth - 20, world.Bipeds.Get(world.Player.Biped).Health, 2);
        Assert.True(world.Vehicles.Get(buggy).Velocity.Y > 4);
    }

    [Fact]
    public void AVehicleWithHealth_IsWreckedWhenItHasTakenThatMuch_AndBlowsUp()
    {
        _level.Place("bipeds", "rider.biped", new Vector3(4, 0.95f, 40), "bystander");
        _level.Place("bipeds", "rider.biped", new Vector3(30, 0.95f, 40), "faraway");
        _level.Place("vehicles", "buggy.vehicle", new Vector3(-5, 1.2f, 40), "other");
        (World world, DatumHandle buggy) = Start("frail.vehicle");
        Damage.Apply(world, buggy, new DamageHit { Amount = 100 });
        Assert.False(world.Vehicles.IsWreck(buggy));
        Assert.Equal(1f / 3, world.Vehicles.FindHealth(buggy), 3);
        Damage.Apply(world, buggy, new DamageHit { Amount = 60 });

        // It is still there, as a wreck, with something to show for it.
        Assert.True(world.Objects.Exists(buggy));
        Assert.True(world.Vehicles.IsWreck(buggy));
        Assert.Equal(0, world.Vehicles.FindHealth(buggy));
        Assert.True(HasEffect(world));

        // Whoever was in it is out, and the blast reached them, a bystander and the vehicle beside it. Not someone far off.
        BipedData player = world.Bipeds.Get(world.Player.Biped);
        Assert.False(player.IsSeated);
        Assert.True(player.Health < PlayerHealth);
        Assert.True(world.Bipeds.Get(_level.FindHandle(world, "bystander")).Health < 100);
        Assert.Equal(100, world.Bipeds.Get(_level.FindHandle(world, "faraway")).Health);
        Assert.True(world.Vehicles.Get(_level.FindHandle(world, "other")).Damage > 0);

        // Nobody can get into a wreck, nothing more can be done to it, and it is not offered to the player.
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"driver\")");
        Assert.False(world.Bipeds.Get(world.Player.Biped).IsSeated);
        Damage.Apply(world, buggy, new DamageHit { Amount = 1000 });
        Assert.Equal(160, world.Vehicles.Get(buggy).Damage);
        Run(world, 5);
        Assert.True(world.Hud.ActionVehicle.IsNone);
    }

    [Fact]
    public void AWreck_IsClearedAwayLikeABody()
    {
        (World world, DatumHandle buggy) = Start("frail.vehicle");
        Damage.Apply(world, buggy, new DamageHit { Amount = 500 });

        // Not while a player is near, however long it lies, and not by a script either.
        Run(world, 200);
        Tell(world, "(garbage_collect_now)");
        Assert.True(world.Objects.Exists(buggy));

        // With nobody near, a script clears it at once.
        world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 1, -30), Quaternion.Identity);
        Tell(world, "(garbage_collect_now)");
        Assert.False(world.Objects.Exists(buggy));
    }

    [Fact]
    public void AWreck_GoesByItself_OnceItHasLainLongEnoughWithNobodyNear()
    {
        (World world, DatumHandle buggy) = Start("frail.vehicle");
        Damage.Apply(world, buggy, new DamageHit { Amount = 500 });
        world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 1, -30), Quaternion.Identity);
        Run(world, 60);
        Assert.True(world.Objects.Exists(buggy));
        Run(world, 90);
        Assert.False(world.Objects.Exists(buggy));
    }

    [Fact]
    public void AVehicleWithNoHealth_IsNeverDestroyed()
    {
        (World world, DatumHandle buggy) = Start("jeep.vehicle");
        Damage.Apply(world, buggy, new DamageHit { Amount = 1_000_000, IsDirect = true });
        Assert.True(world.Objects.Exists(buggy));
        Assert.Equal(1, world.Vehicles.FindHealth(buggy));
        Assert.Equal(0, world.Vehicles.Get(buggy).Damage);
    }

    [Fact]
    public void AHardEnoughCrash_DestroysAFrailVehicle()
    {
        _level.Place("scenery", "block.scenery", new Vector3(0, 3, 14), "wall");
        (World world, DatumHandle buggy) = Start("frail.vehicle");

        // Into the wall, back off, and into it again.
        for (int i = 0; i < 4 && !world.Vehicles.IsWreck(buggy); i++)
        {
            Run(world, 300, Drive());
            if (!world.Vehicles.IsWreck(buggy))
            {
                world.Objects.SetTransform(buggy, new Vector3(0, 1, 40), Quaternion.Identity);
                Tell(world, $"(unit_enter_vehicle {Player} buggy \"driver\")");
            }
        }

        Assert.True(world.Vehicles.IsWreck(buggy));
        Assert.False(world.Bipeds.Get(world.Player.Biped).IsSeated);
    }

    // ---- The laws ----

    [Fact]
    public void ACrash_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        _level.Place("vehicles", "buggy.vehicle", new Vector3(0.6f, 1.2f, 15), "other");
        _level.Place("scenery", "block.scenery", new Vector3(0, 3, -20), "wall");
        (World world, DatumHandle buggy) = Start();
        Run(world, 30, Drive());
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 500, Drive());
        ulong after = world.Checksum();
        Assert.True(world.Vehicles.Get(buggy).Damage > 0);
        Assert.True(world.TryRestore(snapshot));
        Run(world, 500, Drive());
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 120, Drive()));
    }
}
