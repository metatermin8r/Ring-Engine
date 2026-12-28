using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Being run over. A vehicle hurts and throws whoever it runs into, by how fast
/// the two came together, as the collision damage tag says. Slow vehicles hurt
/// nobody, friends take a share, someone who has just got out is spared, and
/// actors step out of the way. The level is a floor, a buggy facing along
/// negative Z with the player beside it, and someone standing in its path.
/// </summary>
public sealed class CollisionDamageTests : IDisposable
{
    private const float HalfHeight = 0.95f;
    private const string Player = "(list_get (players) 0)";

    /// <summary>The most a hit does, and what someone starts with.</summary>
    private const float Damage = 80;
    private const float Health = 100;

    private const string Buggy = """
        {
          "tag": "vehicle", "version": 1, "size": [2.2, 1.1, 4.2], "mass": 1400, RULES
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

    public CollisionDamageTests()
    {
        _level.Write("crush.damage_effect", $$"""{ "tag": "damage_effect", "version": 1, "damage": {{Damage}} }""");
        _level.Write("usual.collision_damage", """
            {
              "tag": "collision_damage", "version": 1, "minimum_velocity": 3, "impact_speed": [4, 14], "damage_scale": [0.2, 1],
              "friendly_scale": 0.25, "push_scale": 1.1, "effect": "thud.effect"
            }
            """);
        _level.Write("thud.effect", """{ "tag": "effect", "version": 1 }""");
        _level.Write("heavy.crate", """{ "tag": "crate", "version": 1, "mass": 2000 }""");
        _level.Write("light.crate", """{ "tag": "crate", "version": 1, "mass": 20 }""");
        _level.Write("padded.crate", """{ "tag": "crate", "version": 1, "mass": 2000, "causes_collision_damage": false }""");
        _level.Write("harmless.collision_damage", """{ "tag": "collision_damage", "version": 1, "damage_scale": [0, 0] }""");
        _level.Write("game.globals", """
            { "tag": "globals", "version": 1, "vehicle_killed_unit_damage": "crush.damage_effect", "collision_damage": "usual.collision_damage" }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.Write("buggy.vehicle", Buggy.Replace("RULES", "", StringComparison.Ordinal));
        _level.Write("gentle.vehicle", Buggy.Replace("RULES", "\"collision_damage\": \"harmless.collision_damage\",", StringComparison.Ordinal));
        _level.Write("padded.vehicle", Buggy.Replace("RULES", "\"causes_collision_damage\": false,", StringComparison.Ordinal));
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100000 }""");
        _level.Write("target.biped", $$"""{ "tag": "biped", "version": 1, "default_team": "enemy", "health": {{Health}}, "shield": 0 }""");
        _level.Write("friend.biped", $$"""{ "tag": "biped", "version": 1, "default_team": "ally", "health": {{Health}}, "shield": 0 }""");

        // Blind and deaf, so that all they have to go on is the vehicle coming.
        _level.Write("wary.actor", """
            { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0, "notice_vehicle_chance": 1 }
            """);
        _level.Write("oblivious.actor", """
            { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0, "notice_vehicle_chance": 0 }
            """);
        _level.Write("wary.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "wary.actor", "unit": "target.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("oblivious.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "oblivious.actor", "unit": "target.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Starts the level with the buggy at (0, 40) and the player in its driver's seat.</summary>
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

    /// <summary>Drives straight ahead until someone has been hurt, or for so many ticks. Returns how fast the buggy was going just before.</summary>
    private static float DriveInto(World world, DatumHandle buggy, DatumHandle target, int limit = 420, float forward = 1)
    {
        float speed = 0;
        for (int i = 0; i < limit && world.Bipeds.Get(target).Health == Health; i++)
        {
            speed = world.Vehicles.Get(buggy).Velocity.Length();
            world.Update(Drive(forward));
        }

        return speed;
    }

    // ---- The tag ----

    [Fact]
    public void TheTag_MapsHowHardAHitIs_ToHowMuchOfTheDamageIsDone()
    {
        var rules = (CollisionDamageTag)_level.FindTag("usual.collision_damage").Tag;
        Assert.Equal(0, rules.FindScale(3.9f));
        Assert.Equal(0.2f, rules.FindScale(4), 3);
        Assert.Equal(0.6f, rules.FindScale(9), 3);
        Assert.Equal(1, rules.FindScale(14), 3);
        Assert.Equal(1, rules.FindScale(40), 3);
        Assert.Equal(0, rules.FindScale(-5));
        Assert.Empty(rules.FindWarnings());

        _level.Write("backwards.collision_damage", """{ "tag": "collision_damage", "version": 1, "impact_speed": [10, 5] }""");
        Assert.Equal(["impact_speed"], ((CollisionDamageTag)_level.FindTag("backwards.collision_damage").Tag).FindWarnings().Select(warning => warning.Field));
    }

    // ---- Being hit ----

    [Fact]
    public void AFastVehicle_HurtsAndThrowsWhoeverItRunsInto_Once()
    {
        _level.Place("bipeds", "target.biped", new Vector3(0, HalfHeight, 14), "target");
        (World world, DatumHandle buggy) = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        float speed = DriveInto(world, buggy, target);
        Assert.True(speed > 14, $"It was going {speed} m/s.");

        // All of the damage, and no more, however long the buggy keeps coming. Something marks where it landed.
        Assert.Equal(Health - Damage, world.Bipeds.Get(target).Health, 2);
        Assert.True(HasEffect(world));
        Vector3 from = world.Objects.Get(target).Position;
        float highest = from.Y;
        for (int i = 0; i < 90; i++)
        {
            world.Update(Drive());
            highest = Math.Max(highest, world.Objects.Get(target).Position.Y);
        }

        Assert.Equal(Health - Damage, world.Bipeds.Get(target).Health, 2);

        // Thrown ahead of it and off the ground.
        Vector3 to = world.Objects.Get(target).Position;
        Assert.True(to.Z < from.Z - 4, $"It went from {from} to {to}.");
        Assert.True(highest > from.Y + 0.4f, $"It rose from {from.Y} to {highest}.");
    }

    [Fact]
    public void ASlowVehicle_HurtsNobody_ButStillShovesThemAlong()
    {
        _level.Place("bipeds", "target.biped", new Vector3(0, HalfHeight, 34), "target");
        (World world, DatumHandle buggy) = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        float speed = DriveInto(world, buggy, target, limit: 400, forward: 0.2f);
        Assert.True(speed is > 1 and < 3, $"It was going {speed} m/s.");
        Assert.Equal(Health, world.Bipeds.Get(target).Health);
        Assert.True(world.Objects.Get(target).Position.Z < 30, $"It is still at {world.Objects.Get(target).Position}.");
    }

    [Fact]
    public void AHitAtAMiddlingSpeed_DoesSomeOfTheDamage()
    {
        _level.Place("bipeds", "target.biped", new Vector3(0, HalfHeight, 33), "target");
        (World world, DatumHandle buggy) = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        float speed = DriveInto(world, buggy, target);
        Assert.True(speed is > 5 and < 13, $"It was going {speed} m/s.");
        float left = world.Bipeds.Get(target).Health;
        Assert.True(left > Health - Damage + 4 && left < Health - Damage * 0.2f, $"It has {left} left after a hit at {speed} m/s.");
    }

    [Fact]
    public void AFriendOfTheDrivers_TakesOnlyAShare()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(0, HalfHeight, 14), "target");
        (World world, DatumHandle buggy) = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        DriveInto(world, buggy, target);
        Assert.Equal(Health - Damage * 0.25f, world.Bipeds.Get(target).Health, 2);
    }

    [Theory]
    [InlineData("gentle.vehicle")]
    [InlineData("padded.vehicle")]
    public void AVehicleWithRulesOfItsOwn_OrMarkedToCauseNone_HurtsNobody(string vehicle)
    {
        _level.Place("bipeds", "target.biped", new Vector3(0, HalfHeight, 14), "target");
        (World world, DatumHandle buggy) = Start(vehicle);
        DatumHandle target = _level.FindHandle(world, "target");
        DriveInto(world, buggy, target, limit: 300);
        Assert.Equal(Health, world.Bipeds.Get(target).Health);
        Assert.True(world.Objects.Get(buggy).Position.Z < 14, "The buggy never got there.");
    }

    [Fact]
    public void SomeoneWhoHasJustGotOut_IsSpared_ForThreeSeconds()
    {
        _level.Place("bipeds", "target.biped", new Vector3(3, HalfHeight, 44), "target");
        (World world, DatumHandle buggy) = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        Tell(world, "(unit_enter_vehicle target buggy \"passenger\")");
        Run(world, 100, Drive());
        Assert.True(world.Vehicles.Get(buggy).Velocity.Length() > 12);

        // Out, and straight into its path.
        void PutInFront() => world.Objects.SetTransform(
            target, world.Objects.Get(buggy).Position + new Vector3(0, 0.3f, -5), Quaternion.Identity);
        Tell(world, "(unit_exit_vehicle target)");
        PutInFront();
        Run(world, 40, Drive());
        Assert.Equal(Health, world.Bipeds.Get(target).Health);

        // The same again once the three seconds are up.
        world.Objects.SetTransform(buggy, new Vector3(0, 1, 40), Quaternion.Identity);
        world.Objects.SetTransform(target, new Vector3(20, HalfHeight, 40), Quaternion.Identity);
        Run(world, 150, Drive());
        PutInFront();
        Run(world, 40, Drive());
        Assert.True(world.Bipeds.Get(target).Health < Health);
    }

    [Fact]
    public void SomeoneStandingOnIt_IsNotRunOver()
    {
        _level.Place("bipeds", "target.biped", new Vector3(0, 3, 39), "target");
        (World world, DatumHandle buggy) = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        Assert.True(world.Objects.Get(target).Position.Y > 1.5f, "It is not standing on the buggy.");
        Run(world, 240, Drive());
        Assert.True(world.Vehicles.Get(buggy).Velocity.Length() > 12);
        Assert.Equal(Health, world.Bipeds.Get(target).Health);
    }

    // ---- Loose objects ----

    [Theory]
    [InlineData("heavy.crate", true)]
    [InlineData("light.crate", false)]
    [InlineData("padded.crate", false)]
    public void AThrownCrate_HurtsByHowHeavyItIs_UnlessItIsMarkedNotTo(string crate, bool hurts)
    {
        _level.Place("bipeds", "target.biped", new Vector3(20, HalfHeight, 0), "target");
        _level.Place("crates", crate, new Vector3(20, 0.55f, 4), "crate");
        (World world, DatumHandle _) = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        DatumHandle thrown = _level.FindHandle(world, "crate");

        // Straight at them at 12 m/s. A heavy one gives them nearly all of that speed, and a light one very little.
        world.Physics.SetVelocity(thrown, new Vector3(0, 0, -12), Vector3.Zero);
        Run(world, 40);
        float left = world.Bipeds.Get(target).Health;
        if (hurts)
        {
            Assert.True(left < Health - Damage * 0.5f && left > Health - Damage - 1, $"It has {left} left.");

            // The crate lost what it gave, so it hit once.
            Assert.True(world.Physics.GetVelocity(thrown).Velocity.Length() < 12);
        }
        else
        {
            Assert.Equal(Health, left);
        }
    }

    [Theory]
    [InlineData("heavy.crate", 9, true)]
    [InlineData("heavy.crate", 0.6f, false)]
    [InlineData("padded.crate", 9, false)]
    public void ACrateThatFallsOnSomeone_HurtsThem_IfItFellFarEnough(string crate, float above, bool hurts)
    {
        // Nothing throws it: it is only let go over their head.
        _level.Place("bipeds", "target.biped", new Vector3(20, HalfHeight, 0), "target");
        _level.Place("crates", crate, new Vector3(20, HalfHeight * 2 + above, 0), "crate");
        (World world, DatumHandle _) = Start();
        DatumHandle target = _level.FindHandle(world, "target");
        Assert.True(world.Bipeds.IsAlive(target));
        Run(world, 120);

        // The heavy one kills. With no clip to die by, whoever it lands on is then gone.
        float left = world.Bipeds.IsAlive(target) ? world.Bipeds.Get(target).Health : 0;
        Assert.True(hurts ? left < Health : left == Health, $"It has {left} left of {Health}.");
    }

    // ---- Getting out of the way ----

    [Theory]
    [InlineData("wary", true)]
    [InlineData("oblivious", false)]
    public void AnActorThatNoticesTheVehicle_StepsOutOfItsWay(string kind, bool getsClear)
    {
        _level.AddSquad("foes", "one", kind + ".actor_variant", [(new Vector3(0.3f, HalfHeight, 8), 0f)]);
        _level.GeneratePathfinding();
        (World world, DatumHandle buggy) = Start();
        DatumHandle actor = world.Evaluate("(list_get (ai_actors foes) 0)").Value.AsHandle;

        // How far to one side it gets while the buggy goes by. Afterwards it walks back to its post.
        float furthest = 0;
        for (int i = 0; i < 300 && world.Objects.Exists(actor); i++)
        {
            world.Update(Drive());
            furthest = world.Objects.Exists(actor) ? Math.Max(furthest, MathF.Abs(world.Objects.Get(actor).Position.X)) : furthest;
        }

        Assert.True(world.Objects.Get(buggy).Position.Z < 0, "The buggy never got there.");
        if (getsClear)
        {
            Assert.Equal(Health, world.Bipeds.Get(actor).Health);
            Assert.True(furthest > 1.5f, $"It only got {furthest} m to one side.");
        }
        else
        {
            Assert.True(!world.Objects.Exists(actor) || world.Bipeds.Get(actor).Health < Health);
        }
    }

    // ---- The laws ----

    [Fact]
    public void RunningPeopleOver_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        _level.Place("bipeds", "target.biped", new Vector3(0, HalfHeight, 20), "first");
        _level.Place("bipeds", "friend.biped", new Vector3(0.4f, HalfHeight, 4), "second");
        (World world, DatumHandle _) = Start();
        DatumHandle first = _level.FindHandle(world, "first");
        DatumHandle second = _level.FindHandle(world, "second");
        Run(world, 30, Drive());
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 400, Drive());
        ulong after = world.Checksum();

        // Both were hit. One that is hit again and killed is gone, having no clip to die by.
        Assert.True(!world.Objects.Exists(first) || world.Bipeds.Get(first).Health < Health);
        Assert.True(!world.Objects.Exists(second) || world.Bipeds.Get(second).Health < Health);
        Assert.True(world.TryRestore(snapshot));
        Run(world, 400, Drive());
        Assert.Equal(after, world.Checksum());

        // And once more from the snapshot, counting what it costs. The first hit comes inside these ticks.
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 60, Drive()));
    }
}
