using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Actors and vehicles: seats filled by script, actors that walk to a vehicle and
/// get in, one that drives where it is sent, vehicles opened to actors, and
/// passengers who leave with the driver. The level is a floor, a buggy, two
/// enemies and a friend, with the player off to one side.
/// </summary>
public sealed class VehicleActorTests : IDisposable
{
    private const float HalfHeight = 0.95f;
    private const string Player = "(list_get (players) 0)";

    private readonly TestLevel _level = new();

    public VehicleActorTests()
    {
        _level.Write("buggy.vehicle", """
            {
              "tag": "vehicle", "version": 1, "size": [2.2, 1.1, 4.2], "mass": 1400,
              "mass_points": [
                { "name": "front left", "flags": ["powered", "front_turning"], "position": [-1, -0.45, -1.45], "radius": 0.4 },
                { "name": "front right", "flags": ["powered", "front_turning"], "position": [1, -0.45, -1.45], "radius": 0.4 },
                { "name": "rear left", "flags": ["powered", "rear_turning"], "position": [-1, -0.45, 1.45], "radius": 0.4 },
                { "name": "rear right", "flags": ["powered", "rear_turning"], "position": [1, -0.45, 1.45], "radius": 0.4 },
                { "name": "roof", "position": [0, 0.75, 0], "radius": 0.3, "relative_mass": 0.2, "friction_type": "point" }],
              "seats": [
                { "label": "B-driver", "type": "driver", "position": [-0.5, 0.5, 0.2] },
                { "label": "B-passenger", "type": "passenger", "position": [0.5, 0.5, 0.2] }]
            }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100000 }""");
        _level.Write("soldier.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");

        // Blind, so that nobody starts a fight in the middle of a test about seats.
        _level.Write("mind.actor", """{ "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0 }""");
        _level.Write("soldier.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "soldier.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("friend.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);

        // Being run over hurts, so that a driver that does not go round someone is found out.
        _level.Write("crush.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 80 }""");
        _level.Write("usual.collision_damage", """{ "tag": "collision_damage", "version": 1 }""");
        _level.Write("game.globals", """
            { "tag": "globals", "version": 1, "vehicle_killed_unit_damage": "crush.damage_effect", "collision_damage": "usual.collision_damage" }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));

        // One that never gets out of a vehicle's way by itself.
        _level.Write("rooted.actor", """
            { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0, "notice_vehicle_chance": 0 }
            """);
        _level.Write("sentry.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "rooted.actor", "unit": "soldier.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
        _level.Place("vehicles", "buggy.vehicle", new Vector3(0, 1.2f, 0), "buggy");
        _level.AddSquad("foes", "pair", "soldier.actor_variant",
            [(new Vector3(-8, HalfHeight, 6), 0f), (new Vector3(8, HalfHeight, 6), 0f)]);
        _level.AddSquad("friends", "one", "friend.actor_variant", [(new Vector3(6, HalfHeight, -8), 0f)]);
    }

    public void Dispose() => _level.Dispose();

    private (World World, DatumHandle Buggy) Start(Vector3? player = null)
    {
        _level.SetPlayer("player.biped", player ?? new Vector3(-2.2f, 0, 0.2f));
        _level.GeneratePathfinding();
        World world = _level.Start();
        Run(world, 60);
        return (world, _level.FindHandle(world, "buggy"));
    }

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private static void RunUntil(World world, Func<bool> isDone, int limit)
    {
        for (int i = 0; i < limit && !isDone(); i++)
        {
            world.Update(default(PlayerInput));
        }

        Assert.True(isDone(), $"It had not happened after {limit} ticks.");
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    private static int Count(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    private static bool IsTrue(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsBoolean;
    }

    // ---- Seats filled by script ----

    [Fact]
    public void AScript_PutsUnitsInSeats_AndTakesThemOut()
    {
        (World world, DatumHandle buggy) = Start();
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders buggy))"));
        Assert.Equal(2, Count(world, "(vehicle_load_magic buggy \"\" (ai_actors foes))"));
        Assert.Equal(2, Count(world, "(list_count (vehicle_riders buggy))"));
        Assert.True(IsTrue(world, "(= (vehicle_driver buggy) (list_get (ai_actors foes) 0))"));
        Assert.True(IsTrue(world, "(vehicle_test_seat buggy \"b-DRIVER\" (list_get (ai_actors foes) 0))"));
        Assert.False(IsTrue(world, "(vehicle_test_seat buggy \"driver\" (list_get (ai_actors foes) 1))"));
        Assert.True(IsTrue(world, "(vehicle_test_seat_list buggy \"passenger\" (ai_actors foes))"));
        Assert.True(IsTrue(world, "(= (vehicle_gunner buggy) none)"));

        // There is no room for a third.
        Assert.Equal(0, Count(world, "(vehicle_load_magic buggy \"\" (ai_actors friends))"));

        // Out of the passenger's seat only, and then the rest.
        Assert.Equal(1, Count(world, "(vehicle_unload buggy \"passenger\")"));
        Assert.Equal(1, Count(world, "(list_count (vehicle_riders buggy))"));
        Tell(world, "(unit_exit_vehicle (vehicle_driver buggy))");
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders buggy))"));
        Assert.True(world.Vehicles.FindDriver(buggy).IsNone);

        // One unit, into a seat by name.
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"passenger\")");
        Assert.Equal(2, world.Bipeds.Get(world.Player.Biped).Seat);
        Tell(world, $"(unit_exit_vehicle {Player})");
        Assert.False(world.Bipeds.Get(world.Player.Biped).IsSeated);
    }

    // ---- Getting in by themselves ----

    [Fact]
    public void ActorsSentToAVehicle_WalkToItAndGetIn()
    {
        (World world, DatumHandle buggy) = Start(player: new Vector3(30, 0, 30));
        Tell(world, "(ai_go_to_vehicle foes buggy \"\")");
        Assert.Equal(2, Count(world, "(ai_going_to_vehicle buggy)"));
        Run(world, 30);
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders buggy))"));
        RunUntil(world, () => Count(world, "(ai_going_to_vehicle buggy)") == 0, 900);
        Assert.Equal(2, Count(world, "(list_count (vehicle_riders buggy))"));
        Assert.False(world.Vehicles.FindDriver(buggy).IsNone);

        // They are told to get out again.
        Tell(world, "(ai_exit_vehicle foes)");
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders buggy))"));
    }

    [Fact]
    public void SendingThemAgain_OnlyRedirectsThem_WhenItOverrides()
    {
        _level.Place("vehicles", "buggy.vehicle", new Vector3(20, 1.2f, 20), "other");
        (World world, DatumHandle _) = Start(player: new Vector3(30, 0, 30));
        Tell(world, "(ai_go_to_vehicle foes buggy \"driver\")");

        // Only one seat has that name, so only one of them goes.
        Assert.Equal(1, Count(world, "(ai_going_to_vehicle buggy)"));
        Tell(world, "(ai_go_to_vehicle foes other \"\")");
        Assert.Equal((1, 1), (Count(world, "(ai_going_to_vehicle buggy)"), Count(world, "(ai_going_to_vehicle other)")));
        Tell(world, "(ai_go_to_vehicle_override foes other \"\")");
        Assert.Equal((0, 2), (Count(world, "(ai_going_to_vehicle buggy)"), Count(world, "(ai_going_to_vehicle other)")));

        // Nobody goes to a vehicle that is on its roof, which is how a script can tell.
        world.Objects.SetTransform(_level.FindHandle(world, "buggy"), new Vector3(0, 2.2f, 0), Quaternion.CreateFromYawPitchRoll(0, 0, MathF.PI));
        Tell(world, "(ai_go_to_vehicle_override foes buggy \"\")");
        Assert.Equal((0, 2), (Count(world, "(ai_going_to_vehicle buggy)"), Count(world, "(ai_going_to_vehicle other)")));
    }

    // ---- Driving ----

    [Fact]
    public void AnActorInTheDriversSeat_DrivesWhereItIsSent_AndItsPassengerGoesAlong()
    {
        (World world, DatumHandle buggy) = Start(player: new Vector3(40, 0, 40));
        Tell(world, "(vehicle_load_magic buggy \"\" (ai_actors foes))");
        DatumHandle driver = world.Vehicles.FindDriver(buggy);
        var goal = new Vector3(-25, 0, -30);
        Assert.True(world.Navigation.WalkTo(driver, goal));
        RunUntil(world, () => world.Navigation.Get(driver).State != WalkState.Walking, 1500);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(driver).State);
        Run(world, 120);
        Vector3 place = world.Objects.Get(buggy).Position;
        Assert.True(Vector3.Distance(place with { Y = 0 }, goal) < 6, $"It stopped at {place}.");
        Assert.True(world.Vehicles.Get(buggy).Velocity.Length() < 0.5f);
        Assert.Equal(2, Count(world, "(list_count (vehicle_riders buggy))"));
        Assert.True(Vector3.Transform(Vector3.UnitY, world.Objects.Get(buggy).Rotation).Y > 0.95f);

        // And it stays there: it has nowhere else to be.
        Run(world, 300);
        Assert.True(Vector3.Distance(place, world.Objects.Get(buggy).Position) < 1);
    }

    // ---- What is in a driver's way ----

    /// <summary>Puts one of the enemy at the wheel and sends it 35 m straight ahead. Returns the driver.</summary>
    private static DatumHandle SendAhead(World world, DatumHandle buggy)
    {
        Tell(world, "(vehicle_load_magic buggy \"driver\" (ai_actors foes))");
        DatumHandle driver = world.Vehicles.FindDriver(buggy);
        Assert.True(world.Navigation.WalkTo(driver, new Vector3(0, 0, -35)));
        return driver;
    }

    [Fact]
    public void ADriver_GoesRoundSomeoneOnItsOwnSide()
    {
        _level.AddSquad("posts", "one", "sentry.actor_variant", [(new Vector3(0.2f, HalfHeight, -15), 0f)]);
        (World world, DatumHandle buggy) = Start(player: new Vector3(40, 0, 40));
        DatumHandle sentry = world.Evaluate("(list_get (ai_actors posts) 0)").Value.AsHandle;
        DatumHandle driver = SendAhead(world, buggy);
        RunUntil(world, () => world.Navigation.Get(driver).State != WalkState.Walking, 1800);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(driver).State);

        // The sentry never moved, and was never touched.
        Assert.Equal(100, world.Bipeds.Get(sentry).Health);
        Assert.True(Vector3.Distance(world.Objects.Get(sentry).Position, new Vector3(0.2f, HalfHeight, -15)) < 0.5f);
    }

    [Fact]
    public void ADriver_StopsForSomeoneItCannotGetRound_AndGoesOnWhenTheyMove()
    {
        // The player is the enemy of the driver's side by default, so a friend of the driver's stands in for one.
        _level.AddSquad("posts", "one", "sentry.actor_variant", [(new Vector3(0, HalfHeight, -4.5f), 0f)]);
        (World world, DatumHandle buggy) = Start(player: new Vector3(40, 0, 40));
        DatumHandle sentry = world.Evaluate("(list_get (ai_actors posts) 0)").Value.AsHandle;
        DatumHandle driver = SendAhead(world, buggy);

        // Right in front of its nose, there is no room to turn, so it waits.
        Run(world, 240);
        Assert.Equal(100, world.Bipeds.Get(sentry).Health);
        Assert.True(world.Objects.Get(buggy).Position.Z > -2, $"The buggy is at {world.Objects.Get(buggy).Position}.");

        // With the way clear it goes.
        Tell(world, "(ai_erase posts)");
        Assert.True(world.Navigation.WalkTo(driver, new Vector3(0, 0, -35)));
        RunUntil(world, () => world.Navigation.Get(driver).State != WalkState.Walking, 1500);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(driver).State);
    }

    [Fact]
    public void ADriver_RunsDownAnEnemy()
    {
        (World world, DatumHandle buggy) = Start(player: new Vector3(0, 0, -15));
        float shield = world.Bipeds.Get(world.Player.Biped).Shield;
        DatumHandle driver = SendAhead(world, buggy);

        // It neither slows nor turns, and the player's shield takes the hit.
        float lowest = shield;
        for (int i = 0; i < 1500 && world.Navigation.Get(driver).State == WalkState.Walking; i++)
        {
            world.Update(default(PlayerInput));
            lowest = Math.Min(lowest, world.Bipeds.Get(world.Player.Biped).Shield);
        }

        Assert.True(lowest < shield, "The player was never hit.");
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(driver).State);
    }

    [Fact]
    public void ADriver_GoesRoundAParkedVehicle()
    {
        _level.Place("vehicles", "buggy.vehicle", new Vector3(0.3f, 1.2f, -16), "parked");
        (World world, DatumHandle buggy) = Start(player: new Vector3(40, 0, 40));
        Vector3 parked = _level.Find(world, "parked").Position;
        DatumHandle driver = SendAhead(world, buggy);
        RunUntil(world, () => world.Navigation.Get(driver).State != WalkState.Walking, 1800);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(driver).State);

        // It was not rammed out of the way.
        Assert.True(Vector3.Distance(_level.Find(world, "parked").Position, parked) < 1, $"It is now at {_level.Find(world, "parked").Position}.");
    }

    [Fact]
    public void SomeoneOnFoot_WalksRoundAParkedVehicle()
    {
        (World world, DatumHandle _) = Start(player: new Vector3(40, 0, 40));
        DatumHandle walker = world.Evaluate("(list_get (ai_actors foes) 0)").Value.AsHandle;

        // From one side of the buggy to the other, with the buggy square in the way.
        world.Objects.SetTransform(walker, new Vector3(-7, HalfHeight, 0.3f), Quaternion.Identity);
        Run(world, 10);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(7, 0, 0.3f)));
        RunUntil(world, () => world.Navigation.Get(walker).State != WalkState.Walking, 600);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
    }

    [Fact]
    public void Actors_GetOutOfAVehicleThatIsNearlyDestroyed_AndDoNotGetBackIn()
    {
        _level.Write("frail.vehicle", """
            {
              "tag": "vehicle", "version": 1, "size": [2.2, 1.1, 4.2], "mass": 1400, "health": 100,
              "mass_points": [
                { "name": "front left", "flags": ["powered", "front_turning"], "position": [-1, -0.45, -1.45], "radius": 0.4 },
                { "name": "front right", "flags": ["powered", "front_turning"], "position": [1, -0.45, -1.45], "radius": 0.4 },
                { "name": "rear left", "flags": ["powered", "rear_turning"], "position": [-1, -0.45, 1.45], "radius": 0.4 },
                { "name": "rear right", "flags": ["powered", "rear_turning"], "position": [1, -0.45, 1.45], "radius": 0.4 }],
              "seats": [
                { "label": "driver", "type": "driver", "position": [-0.5, 0.5, 0.2] },
                { "label": "passenger", "type": "passenger", "position": [0.5, 0.5, 0.2] }]
            }
            """);
        _level.Place("vehicles", "frail.vehicle", new Vector3(0, 1.2f, 14), "frail");
        (World world, DatumHandle _) = Start(player: new Vector3(40, 0, 40));
        DatumHandle frail = _level.FindHandle(world, "frail");
        Tell(world, "(vehicle_load_magic frail \"\" (ai_actors foes))");
        Assert.Equal(2, Count(world, "(list_count (vehicle_riders frail))"));

        // Hurt, but with more than a quarter left, they stay. With less, they are out.
        Damage.Apply(world, frail, new DamageHit { Amount = 60 });
        Run(world, 30);
        Assert.Equal(2, Count(world, "(list_count (vehicle_riders frail))"));
        Damage.Apply(world, frail, new DamageHit { Amount = 20 });
        Run(world, 30);
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders frail))"));

        // Sent back to it, they give up at once.
        Tell(world, "(ai_go_to_vehicle foes frail \"\")");
        Run(world, 120);
        Assert.Equal(0, Count(world, "(ai_going_to_vehicle frail)"));
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders frail))"));
    }

    // ---- Opened to actors ----

    [Fact]
    public void AVehicleOpenedToActors_IsTakenByThoseNearEnough_DriverFirst()
    {
        (World world, DatumHandle buggy) = Start(player: new Vector3(40, 0, 40));
        Run(world, 120);
        Assert.Equal(0, Count(world, "(ai_going_to_vehicle buggy)"));

        // Only the enemy may have it. Both are within fifteen meters, and so is the friend.
        Tell(world, "(ai_vehicle_enterable_distance buggy 15)");
        Tell(world, "(ai_vehicle_enterable_team buggy enemy)");
        RunUntil(world, () => Count(world, "(list_count (vehicle_riders buggy))") == 2, 900);
        Assert.Equal(Team.Enemy, world.Bipeds.Get(world.Vehicles.FindDriver(buggy)).Team);
        Assert.False(IsTrue(world, "(vehicle_test_seat_list buggy \"\" (ai_actors friends))"));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(9, false)]
    public void AVehicleOpenedToOneKindOfActor_IsTakenOnlyByThatKind(int kind, bool isTaken)
    {
        // The soldiers are the first entry of the level's actor palette and the friend the second. Only the
        // enemy side may have it, so when the kind is the friend's, or one nobody is, nobody gets in.
        (World world, DatumHandle buggy) = Start(player: new Vector3(40, 0, 40));
        Tell(world, "(ai_vehicle_enterable_distance buggy 15)");
        Tell(world, "(ai_vehicle_enterable_team buggy enemy)");
        Tell(world, $"(ai_vehicle_enterable_actor_type buggy {kind})");
        Run(world, 600);
        Assert.Equal(isTaken, Count(world, "(list_count (vehicle_riders buggy))") > 0);
        if (!isTaken)
        {
            Assert.Equal(0, Count(world, "(ai_going_to_vehicle buggy)"));
        }

        // Closing it forgets the kind as well.
        Tell(world, "(ai_vehicle_enterable_disable buggy)");
        Assert.Equal(0, world.Vehicles.Get(buggy).EnterableActor);
    }

    [Fact]
    public void Friends_OnlyRideAlong_AndGetOutWhenThePlayerDoes()
    {
        (World world, DatumHandle buggy) = Start();
        Tell(world, "(ai_erase foes)");
        Tell(world, "(ai_vehicle_enterable_distance buggy 20)");
        Run(world, 200);

        // The friend leaves the driver's seat for the player, and does not get in a vehicle nobody is driving.
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders buggy))"));
        Assert.Equal(0, Count(world, "(ai_going_to_vehicle buggy)"));
        Run(world, 1, PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.PickUp));
        Assert.Equal(world.Player.Biped, world.Vehicles.FindDriver(buggy));
        RunUntil(world, () => IsTrue(world, "(vehicle_test_seat_list buggy \"passenger\" (ai_actors friends))"), 900);

        // The player gets out, and so does the friend a moment later. It does not get straight back in.
        Run(world, 1, PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.PickUp));
        Run(world, 45);
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders buggy))"));
        Run(world, 120);
        Assert.Equal(0, Count(world, "(list_count (vehicle_riders buggy))"));

        // Closed again, nobody gets in even with a driver.
        Tell(world, "(ai_vehicle_enterable_disable buggy)");
        Tell(world, $"(unit_enter_vehicle {Player} buggy \"driver\")");
        Run(world, 200);
        Assert.Equal(1, Count(world, "(list_count (vehicle_riders buggy))"));
    }

    // ---- The laws ----

    [Fact]
    public void ADriveByAnActor_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        (World world, DatumHandle buggy) = Start(player: new Vector3(40, 0, 40));
        Tell(world, "(ai_go_to_vehicle foes buggy \"\")");
        Run(world, 200);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        DatumHandle Driver() => world.Vehicles.FindDriver(buggy);
        void Drive(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                if (i % 400 == 0 && !Driver().IsNone)
                {
                    world.Navigation.WalkTo(Driver(), i % 800 == 0 ? new Vector3(-25, 0, -25) : new Vector3(25, 0, 20));
                }

                world.Update(default(PlayerInput));
            }
        }

        Drive(900);
        ulong after = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Drive(900);
        Assert.Equal(after, world.Checksum());
        Assert.False(Driver().IsNone);
        SteadyState.AssertNoAllocation(() => Drive(400));
    }
}
