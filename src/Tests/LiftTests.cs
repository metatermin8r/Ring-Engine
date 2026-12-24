using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Platforms: machines that travel, and carry whoever and whatever stands on
/// them if they are early movers, as in Halo 2. One that catches someone in
/// its way holds still and hurts them, or turns back. The level is a floor
/// and a platform three meters square.
/// </summary>
public sealed class LiftTests : IDisposable
{
    private const float HalfHeight = 0.95f;

    private readonly TestLevel _level = new();

    public LiftTests()
    {
        _level.Write("squeeze.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 0.25, "damage_upper_bound": [0.25, 0.25] }""");
        Write("lift", "[0, 4, 0]", "\"early_mover\"", "");
        Write("slider", "[6, 0, 0]", "\"early_mover\"", "");
        Write("rug", "[6, 0, 0]", "", "");
        Write("press", "[0, 4, 0]", "\"early_mover\"", ", \"crush_damage\": \"squeeze.damage_effect\"");
        Write("shy", "[0, 4, 0]", "\"early_mover\"", ", \"collision_response\": \"reverse_directions\"");
        Write("shaft", "[0, 4, 0]", "\"early_mover\", \"pathfinding_obstacle\"", "");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0 }""");
        _level.Write("soldier.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");
        _level.Write("mind.actor", """{ "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0 }""");
        _level.Write("soldier.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "soldier.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private void Write(string name, string travel, string flags, string extra) => _level.Write(name + ".device_machine", $$"""
        {
          "tag": "device_machine", "version": 1, "machine_type": "platform", "size": [3, 0.4, 3], "travel": {{travel}},
          "machine_flags": [{{flags}}], "position_transition_time": 2, "position_acceleration_time": 0.4{{extra}}
        }
        """);

    /// <summary>Places a platform with its top this high, and starts the level with the player somewhere.</summary>
    /// <param name="bakes">True to make the level's navmesh once the platform is placed. The bake has something to say about a lift that goes nowhere, which these tests do not mind.</param>
    private (World World, DatumHandle Lift) Start(string kind, Vector3 player, float top = 0.4f, bool startsOpen = false, bool bakes = false)
    {
        int index = _level.Place("machines", kind + ".device_machine", new Vector3(0, top - 0.2f, 0), "lift");
        _level.SetElement("machines", index, "flags",
            MachinePlacementFlags.DoesNotOperateAutomatically | (startsOpen ? MachinePlacementFlags.InitiallyOpen : MachinePlacementFlags.None));
        if (bakes)
        {
            _level.GeneratePathfinding();
        }

        _level.SetPlayer("player.biped", player);
        World world = _level.Start();
        Run(world, 30);
        return (world, _level.FindHandle(world, "lift"));
    }

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    private static Vector3 Place(World world, DatumHandle handle) => world.Objects.Get(handle).Position;

    // ---- Travelling ----

    [Fact]
    public void APlatform_TravelsAsFarAsItsTagSays_InTheTimeItSays()
    {
        (World world, DatumHandle lift) = Start("lift", new Vector3(10, 0, 10));
        Assert.Equal(0.2f, Place(world, lift).Y, 3);
        Tell(world, "(device_set_position lift 1)");
        Run(world, 60);
        Assert.InRange(Place(world, lift).Y, 1.2f, 3.2f);
        Run(world, 70);
        Assert.Equal(4.2f, Place(world, lift).Y, 3);
        Assert.Equal(1, world.Devices.Get(lift).Position);

        // Part way is part way, and it is solid wherever it is.
        Tell(world, "(device_set_position_immediate lift 0.5)");
        Run(world, 2);
        Assert.Equal(2.2f, Place(world, lift).Y, 3);
        Assert.NotNull(RayCaster.Cast(world, new Vector3(0, 8, 0), -Vector3.UnitY, 20, RayTarget.Scenery) is RayHit hit && hit.Distance < 6 ? hit : null);
    }

    [Fact]
    public void OnePlacedOpen_StartsAtTheFarEnd_AndOneThatIsMovedTakesItsHomeWithIt()
    {
        (World world, DatumHandle lift) = Start("lift", new Vector3(10, 0, 10), startsOpen: true);
        Assert.Equal(4.2f, Place(world, lift).Y, 3);
        world.Objects.SetTransform(lift, new Vector3(5, 6, 5), Quaternion.Identity);
        Tell(world, "(device_set_position lift 0)");
        Run(world, 150);
        Assert.True(Vector3.Distance(Place(world, lift), new Vector3(5, 2, 5)) < 0.01f, $"It is at {Place(world, lift)}.");
    }

    // ---- Carrying ----

    [Fact]
    public void AnEarlyMover_CarriesWhoeverStandsOnIt_UpAndAcross()
    {
        (World world, DatumHandle lift) = Start("lift", new Vector3(0.5f, 0.4f, 0.5f));
        Assert.Equal(0.4f + HalfHeight, Place(world, world.Player.Biped).Y, 1);
        Tell(world, "(device_set_position lift 1)");
        Run(world, 150);
        Vector3 rider = Place(world, world.Player.Biped);
        Assert.Equal(4.4f + HalfHeight, rider.Y, 1);
        Assert.True(world.Bipeds.Get(world.Player.Biped).IsOnGround != 0);
        Assert.True(MathF.Abs(rider.X - 0.5f) < 0.1f && MathF.Abs(rider.Z - 0.5f) < 0.1f, $"The rider is at {rider}.");
        Assert.Equal(100, world.Bipeds.Get(world.Player.Biped).Health);

        // And down again.
        Tell(world, "(device_set_position lift 0)");
        Run(world, 150);
        Assert.Equal(0.4f + HalfHeight, Place(world, world.Player.Biped).Y, 1);
        Assert.Equal(100, world.Bipeds.Get(world.Player.Biped).Health);
        _ = lift;
    }

    [Theory]
    [InlineData("slider", true)]
    [InlineData("rug", false)]
    public void OnlyAnEarlyMover_CarriesItsRiderSideways(string kind, bool carries)
    {
        (World world, DatumHandle lift) = Start(kind, new Vector3(0, 0.4f, 0));
        Tell(world, "(device_set_position lift 1)");
        Run(world, 150);
        Assert.Equal(6, Place(world, lift).X, 2);
        float rider = Place(world, world.Player.Biped).X;
        if (carries)
        {
            Assert.True(rider > 5.5f, $"The rider only got to {rider}.");
        }
        else
        {
            Assert.True(rider < 1.5f, $"The rider was taken to {rider}.");
        }
    }

    [Fact]
    public void AnEarlyMover_CarriesACrateAndAnActorToo()
    {
        _level.Place("crates", "box.crate", new Vector3(-0.8f, 0.9f, -0.8f), "box");
        _level.AddSquad("friends", "one", "soldier.actor_variant", [(new Vector3(0.8f, 0.4f + HalfHeight, 0.8f), 0f)]);
        (World world, DatumHandle _) = Start("lift", new Vector3(10, 0, 10));
        DatumHandle friend = world.Evaluate("(list_get (ai_actors friends) 0)").Value.AsHandle;
        Tell(world, "(device_set_position lift 1)");
        Run(world, 180);
        Assert.Equal(4.4f + 0.5f, Place(world, _level.FindHandle(world, "box")).Y, 1);
        Assert.Equal(4.4f + HalfHeight, Place(world, friend).Y, 1);
    }

    // ---- Places that are kept ----

    [Fact]
    public void APlaceOnALift_IsKeptAsAPointOnTheLift_AndGoesWhereItGoes()
    {
        (World world, DatumHandle lift) = Start("lift", new Vector3(10, 0, 10));
        FramedPosition onIt = world.Keep(new Vector3(1, 0.4f, -1));
        FramedPosition overIt = world.Keep(new Vector3(1, 1.35f, -1));
        FramedPosition beside = world.Keep(new Vector3(4, 0.4f, 0));
        FramedPosition farAbove = world.Keep(new Vector3(0, 6, 0));
        Assert.Equal((lift, lift), (onIt.Frame, overIt.Frame));
        Assert.True(beside.Frame.IsNone && farAbove.Frame.IsNone);
        Assert.Equal(new Vector3(1, 0.4f, -1), world.At(onIt));
        Tell(world, "(device_set_position lift 1)");
        Run(world, 150);

        // Those on it have gone up four meters. Those that were never on it are where they were.
        Assert.True(Vector3.Distance(world.At(onIt), new Vector3(1, 4.4f, -1)) < 0.001f, $"It is at {world.At(onIt)}.");
        Assert.True(Vector3.Distance(world.At(overIt), new Vector3(1, 5.35f, -1)) < 0.001f);
        Assert.Equal(new Vector3(4, 0.4f, 0), world.At(beside));
        Assert.Equal(new Vector3(0, 6, 0), world.At(farAbove));

        // With the lift gone, what was kept on it is read as it stands, and nothing breaks.
        Tell(world, "(object_destroy lift)");
        Assert.Equal(onIt.Point, world.At(onIt));
    }

    [Fact]
    public void AnActorWhosePostIsOnALift_StillHasItsPostThere_WhenTheLiftArrives()
    {
        _level.AddSquad("friends", "one", "soldier.actor_variant", [(new Vector3(0.8f, 0.4f + HalfHeight, 0.8f), 0f)]);
        _level.AddSquad("friends", "ground", "soldier.actor_variant", [(new Vector3(8, HalfHeight, 8), 0f)]);
        (World world, DatumHandle lift) = Start("lift", new Vector3(10, 0, 10), bakes: true);
        DatumHandle rider = world.Evaluate("(list_get (ai_actors friends/one) 0)").Value.AsHandle;
        DatumHandle walker = world.Evaluate("(list_get (ai_actors friends/ground) 0)").Value.AsHandle;
        Assert.Equal(lift, world.Actors.Get(rider).Post.Frame);
        Assert.True(world.Actors.Get(walker).Post.Frame.IsNone);
        Tell(world, "(device_set_position lift 1)");
        Run(world, 400);

        // It rode up and stayed, because its post rode up with it. It did not walk off to get back to where its post had been.
        Assert.Equal(4.4f, world.At(world.Actors.Get(rider).Post).Y, 2);
        Assert.Equal(4.4f + HalfHeight, Place(world, rider).Y, 1);
        Assert.True(Vector3.Distance(Place(world, rider) with { Y = 0 }, new Vector3(0.8f, 0, 0.8f)) < 0.5f, $"It is at {Place(world, rider)}.");
        Assert.Equal(new Vector3(8, 0, 8), world.At(world.Actors.Get(walker).Post) with { Y = 0 });
    }

    // ---- Something in the way ----

    [Fact]
    public void APlatformThatPauses_HoldsStillAndHurtsWhoeverItHasCaught_ThenCarriesOn()
    {
        // Up in the air, with room to stand under it, and the player does.
        (World world, DatumHandle lift) = Start("press", new Vector3(0, 0, 0), top: 1.2f, startsOpen: true);
        Assert.Equal(5, Place(world, lift).Y, 2);
        Tell(world, "(device_set_position lift 0)");
        Run(world, 200);

        // It has come down as far as the player's head and no further, and has been hurting them since.
        Assert.InRange(Place(world, lift).Y, 1.5f, 2.3f);
        Assert.InRange(world.Devices.Get(lift).Position, 0.1f, 0.4f);
        float health = world.Bipeds.Get(world.Player.Biped).Health;
        Assert.True(health < 100, "The player was not hurt.");
        Run(world, 10);
        Assert.Equal(health - 2.5f, world.Bipeds.Get(world.Player.Biped).Health, 1);

        // Out from under it, it finishes.
        world.Objects.SetTransform(world.Player.Biped, new Vector3(10, 1, 10), Quaternion.Identity);
        Run(world, 120);
        Assert.Equal(0, world.Devices.Get(lift).Position);
    }

    [Fact]
    public void APlatformThatTurnsBack_GoesBackWhereItCameFrom_AndHurtsNobody()
    {
        (World world, DatumHandle lift) = Start("shy", new Vector3(0, 0, 0), top: 1.2f, startsOpen: true);
        Tell(world, "(device_set_position lift 0)");
        Run(world, 300);
        Assert.Equal(1, world.Devices.Get(lift).Position);
        Assert.Equal(5, Place(world, lift).Y, 2);
        Assert.Equal(100, world.Bipeds.Get(world.Player.Biped).Health);
    }

    // ---- The laws ----

    [Fact]
    public void ARideOnALift_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        _level.Place("crates", "box.crate", new Vector3(-0.8f, 0.9f, -0.8f), "box");
        (World world, DatumHandle _) = Start("lift", new Vector3(0.5f, 0.4f, 0.5f));
        Tell(world, "(device_set_position lift 1)");
        Run(world, 40);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 200);
        ulong after = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Run(world, 200);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 60));
    }

    [Theory]
    [InlineData("shaft", false)]
    [InlineData("lift", true)]
    public void NobodyPlansAWayUnderALiftThatIsUp_IfItsTagSaysItIsInTheWay(string kind, bool goesUnder)
    {
        // A wall with a gap in it, and the lift fills the gap. It is up, so the ground under it is clear to walk on.
        _level.Place("scenery", "wall.scenery", new Vector3(0, 1.5f, -6.4f));
        _level.Place("scenery", "wall.scenery", new Vector3(0, 1.5f, 6.4f));
        _level.AddSquad("friends", "one", "soldier.actor_variant", [(new Vector3(-4, HalfHeight, 0), 0f)]);
        (World world, _) = Start(kind, new Vector3(10, 0, 10), startsOpen: true, bakes: true);
        DatumHandle walker = world.Evaluate("(list_get (ai_actors friends/one) 0)").Value.AsHandle;
        Run(world, 5);

        // The short way to the far side is under the lift. It takes it only if the lift's tag does not say it is in the way.
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(4, 0, 0)));
        bool wentUnder = false;
        for (int i = 0; i < 240; i++)
        {
            world.Update();
            Vector3 at = Place(world, walker);
            wentUnder |= MathF.Abs(at.X) < 1 && MathF.Abs(at.Z) < 1.4f;
        }

        Assert.Equal(goesUnder, wentUnder);
    }
}
