using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Characters that fly: a biped with Halo's flying flag, flown by a player's
/// controls or by an actor, which goes straight to where it is going. The level is
/// a floor. The drone is a meter tall and 0.8 across.
/// </summary>
public sealed class FlyingTests : IDisposable
{
    private const float HalfHeight = 0.5f;

    /// <summary>The drone's top speed forwards, and sideways or up and down.</summary>
    private const float Fast = 6;
    private const float Slow = 3;

    private readonly TestLevel _level = new();

    public FlyingTests()
    {
        _level.Write("drone.biped", """
            {
              "tag": "biped", "version": 1, "default_team": "enemy", "flags": ["flying"], "height": 1, "radius": 0.4, "eye_height": 0.6,
              "health": 50, "shield": 0, "flying_max_velocity": 6, "flying_max_sidestep_velocity": 3,
              "flying_acceleration": 12, "flying_deceleration": 12,
              "flying_bank_angle": 20, "flying_bank_apply_time": 0.5, "flying_bank_decay_time": 0.5, "flying_pitch_ratio": 0.5
            }
            """);
        _level.Write("falls.animation_graph", """
            {
              "tag": "animation_graph", "version": 1, "animations": [{ "name": "idle" }, { "name": "in the air" }, { "name": "landed" }],
              "units": [{ "label": "stand", "weapons": [{ "label": "unarmed", "animations": [{ "action": "idle", "animation": 0 },
                { "action": "airborne_dead", "animation": 1 }, { "action": "landing_dead", "animation": 2 }] }] }]
            }
            """);
        _level.Write("bird.biped", """
            { "tag": "biped", "version": 1, "default_team": "enemy", "flags": ["flying"], "height": 1, "radius": 0.4, "health": 50, "shield": 0, "animation_graph": "falls.animation_graph" }
            """);
        _level.Write("bird.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "blind.actor", "unit": "bird.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("walker.biped", """{ "tag": "biped", "version": 1, "health": 100000, "shield": 0 }""");
        _level.Write("mind.actor", """
            {
              "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "idle_facing_range": 0,
              "combat_position_time": [100, 100], "guard_position_time": [1, 1]
            }
            """);
        _level.Write("blind.actor", """{ "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0 }""");
        _level.Write("drone.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "drone.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("idle.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "blind.actor", "unit": "drone.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("walker.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "blind.actor", "unit": "walker.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("slab.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 30, 10] }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    // ---- Flown by hand ----

    /// <summary>Starts with the player as a drone, its feet at a place.</summary>
    private World StartAsDrone(Vector3 feet)
    {
        _level.SetPlayer("drone.biped", feet);
        return _level.Start();
    }

    private static void Run(World world, int ticks, float forward = 0, float right = 0, float up = 0, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(new Vector2(right, forward), 0, 0, buttons, up));
        }
    }

    private static BipedData Me(World world) => world.Bipeds.Get(world.Player.Biped);

    private static Vector3 MyPlace(World world) => world.Objects.Get(world.Player.Biped).Position;

    [Fact]
    public void AFlyer_HasNoWeight_AndHangsWhereItIsPut()
    {
        World world = StartAsDrone(new Vector3(0, 5, 0));
        Vector3 before = MyPlace(world);
        Run(world, 180);
        Assert.True(Vector3.Distance(before, MyPlace(world)) < 0.01f, $"It went from {before} to {MyPlace(world)}.");
        Assert.Equal(0, Me(world).IsOnGround);
        Assert.Equal(Vector3.Zero, Me(world).Velocity);
    }

    [Fact]
    public void ItsControls_AskForASpeed_WhichItGetsToAtItsAcceleration()
    {
        World world = StartAsDrone(new Vector3(0, 20, 0));

        // A quarter of a second at 12 m/s² is 3 m/s, and it tops out at 6. Facing the way it starts, forwards is -Z.
        Run(world, 15, forward: 1);
        Assert.InRange(-Me(world).Velocity.Z, 2.7f, 3.3f);
        Run(world, 60, forward: 1);
        Assert.InRange(-Me(world).Velocity.Z, Fast - 0.05f, Fast + 0.05f);

        // Letting go, it loses speed as fast, and stops.
        Run(world, 15);
        Assert.InRange(-Me(world).Velocity.Z, 2.7f, 3.3f);
        Run(world, 30);
        Assert.Equal(Vector3.Zero, Me(world).Velocity);
    }

    [Fact]
    public void Sideways_AndUpAndDown_AreCappedByItsSidestepSpeed()
    {
        World world = StartAsDrone(new Vector3(0, 20, 0));
        Run(world, 90, right: 1);
        Assert.InRange(Me(world).Velocity.X, Slow - 0.05f, Slow + 0.05f);
        Run(world, 90, right: -1);
        Assert.InRange(Me(world).Velocity.X, -Slow - 0.05f, -Slow + 0.05f);

        // Up and down are the jump and crouch buttons, or the up axis for whoever has one.
        Run(world, 90, buttons: PlayerButtons.Jump);
        Assert.InRange(Me(world).Velocity.Y, Slow - 0.05f, Slow + 0.05f);
        Run(world, 90, buttons: PlayerButtons.Crouch);
        Assert.InRange(Me(world).Velocity.Y, -Slow - 0.05f, -Slow + 0.05f);
        Run(world, 90, up: 0.5f);
        Assert.InRange(Me(world).Velocity.Y, Slow / 2 - 0.05f, Slow / 2 + 0.05f);

        // The crouch button is the way down and nothing else: it does not make a flyer any shorter.
        Run(world, 30, buttons: PlayerButtons.Crouch);
        Assert.Equal(0, Me(world).Crouch);
    }

    [Fact]
    public void ItTipsIntoASlide_AndNosesDownIntoSpeed_AndComesLevelAgain()
    {
        World world = StartAsDrone(new Vector3(0, 20, 0));
        const float Bank = 20 * MathF.PI / 180;
        Run(world, 120, right: 1);
        Assert.InRange(MathF.Abs(Me(world).FlyBank), Bank - 0.01f, Bank + 0.01f);
        Assert.InRange(MathF.Abs(Me(world).FlyLean), 0, 0.01f);

        // Tipped to the right, its top is to the right of its middle.
        Vector3 top = Vector3.Transform(Vector3.UnitY, world.Objects.Get(world.Player.Biped).Rotation);
        Assert.True(top.X > 0.3f, $"Its top points {top}.");

        // Half the bank angle, by its pitch ratio, with its top ahead of its middle.
        Run(world, 120, forward: 1);
        Assert.InRange(MathF.Abs(Me(world).FlyLean), Bank / 2 - 0.01f, Bank / 2 + 0.01f);
        Assert.InRange(MathF.Abs(Me(world).FlyBank), 0, 0.01f);
        top = Vector3.Transform(Vector3.UnitY, world.Objects.Get(world.Player.Biped).Rotation);
        Assert.True(top.Z < -0.15f, $"Its top points {top}.");

        Run(world, 120);
        Assert.Equal((0, 0), (Me(world).FlyBank, Me(world).FlyLean));
        Assert.Equal(Quaternion.Identity, world.Objects.Get(world.Player.Biped).Rotation);
    }

    [Fact]
    public void FlyingIntoAWall_StopsIt_AndTheFloorStopsItGoingDown()
    {
        _level.AddWalls();
        World world = StartAsDrone(new Vector3(0, 3, 0));
        Run(world, 240, right: 1);
        Assert.InRange(MyPlace(world).X, 3.4f, 3.65f);
        Assert.Equal(0, Me(world).Velocity.X);

        Run(world, 240, buttons: PlayerButtons.Crouch);
        Assert.InRange(MyPlace(world).Y, HalfHeight - 0.02f, HalfHeight + 0.1f);
        Assert.Equal(0, Me(world).Velocity.Y);

        // It is still flying, and goes up again when asked.
        Run(world, 60, buttons: PlayerButtons.Jump);
        Assert.True(MyPlace(world).Y > 2, $"It is at {MyPlace(world)}.");
    }

    [Fact]
    public void ADeadFlyer_Falls_IfItHasAClipToFallBy_AndIsGoneIfNot()
    {
        _level.AddSquad("sky", "one", "bird.actor_variant", [(new Vector3(0, 8, 0), 0f)]);
        _level.AddSquad("sky", "two", "idle.actor_variant", [(new Vector3(4, 8, 0), 0f)]);
        _level.SetEncounter("sky", "flags", EncounterFlags.ThreeDFiringPositions);
        _level.SetPlayer("walker.biped", new Vector3(-20, 0, -20));
        World world = _level.Start();
        DatumHandle drone = Drone(world);
        Run(world, 60);
        Assert.True(MathF.Abs(world.Objects.Get(drone).Position.Y - 8) < 0.01f, $"It is at {world.Objects.Get(drone).Position}.");

        world.Bipeds.Hurt(drone, new DamageHit { Amount = 60 });
        Assert.True(world.Bipeds.Get(drone).IsDead);
        Run(world, 180);
        Assert.True(world.Objects.Get(drone).Position.Y < 1, $"It is at {world.Objects.Get(drone).Position}.");

        // As with anyone, one with no clip to die by leaves no body.
        DatumHandle plain = Drone(world, "sky/two");
        world.Bipeds.Hurt(plain, new DamageHit { Amount = 60 });
        Assert.False(world.Objects.Exists(plain));
    }

    [Fact]
    public void AWalker_IsNoFlyer()
    {
        // The same controls on someone without the flag: the up axis does nothing, and it has its weight.
        _level.SetPlayer("walker.biped", new Vector3(0, 0, 0));
        World world = _level.Start();
        Run(world, 60, up: 1);
        Assert.True(MyPlace(world).Y < 1.1f, $"It is at {MyPlace(world)}.");
        Assert.NotEqual(0, Me(world).IsOnGround);
        Assert.Equal((0, 0), (Me(world).FlyBank, Me(world).FlyLean));
    }

    // ---- Flown by an actor ----

    private static DatumHandle Drone(World world, string squad = "sky/one") =>
        world.Evaluate($"(list_get (ai_actors {squad}) 0)").Value.AsHandle;

    private static Vector3 Feet(World world, DatumHandle drone) => world.Objects.Get(drone).Position - new Vector3(0, HalfHeight, 0);

    /// <summary>Starts with one drone that sees and hears nothing, its feet at a place, and the player far away on foot.</summary>
    private (World World, DatumHandle Drone) StartWithDrone(Vector3 feet, bool bakes = false)
    {
        _level.AddSquad("sky", "one", "idle.actor_variant", [(feet + new Vector3(0, HalfHeight, 0), 0f)]);
        _level.SetEncounter("sky", "flags", EncounterFlags.ThreeDFiringPositions);
        _level.SetPlayer("walker.biped", new Vector3(-30, 0, -30));
        if (bakes)
        {
            _level.GeneratePathfinding();
        }

        World world = _level.Start();
        Run(world, 10);
        return (world, Drone(world));
    }

    /// <summary>Runs until a biped stops going somewhere, and returns how long that took.</summary>
    private static int RunUntilDone(World world, DatumHandle biped, int limit, Action? eachTick = null)
    {
        for (int i = 0; i < limit; i++)
        {
            world.Update();
            eachTick?.Invoke();
            if (world.Navigation.Get(biped).State != WalkState.Walking)
            {
                return i;
            }
        }

        return limit;
    }

    [Fact]
    public void SentSomewhereInTheAir_ItFliesStraightThere_WithNoNavmesh()
    {
        (World world, DatumHandle drone) = StartWithDrone(new Vector3(0, 3, 0));
        var goal = new Vector3(12, 9, -9);
        Assert.Null(world.Navigation.Mesh);
        Assert.True(world.Navigation.WalkTo(drone, goal));
        float furthestOff = 0;
        Vector3 start = Feet(world, drone);
        Vector3 line = Vector3.Normalize(goal - start);
        int ticks = RunUntilDone(world, drone, 900, () =>
        {
            Vector3 gone = Feet(world, drone) - start;
            furthestOff = Math.Max(furthestOff, (gone - line * Vector3.Dot(gone, line)).Length());
        });
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(drone).State);
        Assert.True(Vector3.Distance(Feet(world, drone), goal) < 0.4f, $"It is at {Feet(world, drone)}.");

        // Sixteen meters, six of them upwards at 3 m/s at most: between three and eight seconds, and never far off the line.
        Assert.InRange(ticks, 150, 480);
        Assert.True(furthestOff < 1.5f, $"It strayed {furthestOff} m from the straight line.");

        // There it stays, level and still.
        Run(world, 120);
        Assert.True(Vector3.Distance(Feet(world, drone), goal) < 0.6f, $"It is at {Feet(world, drone)}.");
        Assert.Equal(Vector3.Zero, world.Bipeds.Get(drone).Velocity);
    }

    [Fact]
    public void SomeoneOnFoot_StillNeedsGroundToStandOn()
    {
        _level.AddSquad("ground", "one", "walker.actor_variant", [(new Vector3(0, 0.95f, 0), 0f)]);
        _level.SetPlayer("walker.biped", new Vector3(-30, 0, -30));
        _level.GeneratePathfinding();
        World world = _level.Start();
        Run(world, 10);
        DatumHandle walker = Drone(world, "ground/one");
        Assert.False(world.Navigation.WalkTo(walker, new Vector3(5, 9, 0)));
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5, 0, 0)));
    }

    [Fact]
    public void SomethingLooseInItsWay_ItGoesRound()
    {
        _level.Place("crates", "box.crate", new Vector3(0, 0.5f, 0), "box");
        (World world, DatumHandle drone) = StartWithDrone(new Vector3(-6, 0.2f, 0));
        Vector3 box = _level.Find(world, "box").Position;
        Assert.True(world.Navigation.WalkTo(drone, new Vector3(6, 0.2f, 0)));
        RunUntilDone(world, drone, 600);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(drone).State);

        // It went over or round, and did not shove its way through.
        Assert.True(Vector3.Distance(box, _level.Find(world, "box").Position) < 0.3f, $"The box went from {box} to {_level.Find(world, "box").Position}.");
    }

    [Fact]
    public void WithAWallInTheWay_ItWillNotSetOff()
    {
        _level.Place("scenery", "slab.scenery", new Vector3(0, 14, 0), "wall");
        (World world, DatumHandle drone) = StartWithDrone(new Vector3(-6, 2, 0));
        Vector3 before = Feet(world, drone);
        Assert.False(world.Navigation.WalkTo(drone, new Vector3(6, 2, 0)));
        Run(world, 120);
        Assert.True(Vector3.Distance(before, Feet(world, drone)) < 0.01f);

        // Somewhere on its own side is fine.
        Assert.True(world.Navigation.WalkTo(drone, new Vector3(-6, 6, 4)));
    }

    [Fact]
    public void AFlightHint_TakesItRoundTheWall_OntoItAndOffItWhereThatIsShortest()
    {
        // The wall runs from Z -5 to 5. The hint goes round its far end, with a point at each end that serves nobody here.
        _level.Place("scenery", "slab.scenery", new Vector3(0, 14, 0), "wall");
        _level.AddFlightHint(
            new Vector3(-20, 2, -7), new Vector3(-3, 2, -7), new Vector3(0, 2, -8), new Vector3(3, 2, -7), new Vector3(20, 2, -7));
        (World world, DatumHandle drone) = StartWithDrone(new Vector3(-6, 2, 0));
        var goal = new Vector3(6, 2, 0);
        Assert.True(world.Navigation.WalkTo(drone, goal));
        float furthestBack = 0;
        float widest = 0;
        int ticks = RunUntilDone(world, drone, 900, () =>
        {
            furthestBack = Math.Min(furthestBack, Feet(world, drone).Z);
            widest = Math.Max(widest, MathF.Abs(Feet(world, drone).X));
        });
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(drone).State);
        Assert.True(Vector3.Distance(Feet(world, drone), goal) < 0.4f, $"It is at {Feet(world, drone)}.");

        // Round the end of the wall, but not out to the ends of the hint.
        Assert.InRange(furthestBack, -8.5f, -6.5f);
        Assert.True(widest < 7, $"It went out to {widest} m.");
        Assert.InRange(ticks, 180, 480);

        // And back the other way: a hint is flown in either direction.
        Assert.True(world.Navigation.WalkTo(drone, new Vector3(-6, 2, 0)));
        RunUntilDone(world, drone, 900);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(drone).State);
        Assert.True(Vector3.Distance(Feet(world, drone), new Vector3(-6, 2, 0)) < 0.4f, $"It is at {Feet(world, drone)}.");
    }

    [Fact]
    public void AHintThatDoesNotServe_ChangesNothing()
    {
        // Both its points are on the flyer's side of the wall.
        _level.Place("scenery", "slab.scenery", new Vector3(0, 14, 0), "wall");
        _level.AddFlightHint(new Vector3(-8, 2, -7), new Vector3(-3, 2, -7));
        (World world, DatumHandle drone) = StartWithDrone(new Vector3(-6, 2, 0));
        Assert.False(world.Navigation.WalkTo(drone, new Vector3(6, 2, 0)));
    }

    // ---- Firing positions ----

    /// <summary>A drone that fights, at a place, and a player on foot for it to fight, with firing positions in the air.</summary>
    private World StartAFight(bool isThreeD, Vector3 drone, params Vector3[] positions)
    {
        _level.AddSquad("sky", "one", "drone.actor_variant", [(drone + new Vector3(0, HalfHeight, 0), 0f)], ("attacking", PositionGroups.A));
        foreach (Vector3 position in positions)
        {
            _level.AddFiringPosition("sky", position);
        }

        if (isThreeD)
        {
            _level.SetEncounter("sky", "flags", EncounterFlags.ThreeDFiringPositions);
        }

        _level.SetPlayer("walker.biped", new Vector3(drone.X, 0, -12));
        _level.GeneratePathfinding();

        // Without the flag the level has a warning, which is tested further down, so it is loaded without the usual check.
        return _level.Start(isThreeD ? null : Level.Load(_level.FindTag("level.scenario")));
    }

    /// <summary>A drone with nobody to fight, whose squad guards from firing positions in the air.</summary>
    private World StartOnGuard(Vector3 drone, params Vector3[] positions)
    {
        _level.AddSquad(
            "sky", "one", "idle.actor_variant", [(drone + new Vector3(0, HalfHeight, 0), 0f)],
            ("initial_state", SquadState.Guarding), ("attacking_guard", PositionGroups.A), ("defending_guard", PositionGroups.A));
        foreach (Vector3 position in positions)
        {
            _level.AddFiringPosition("sky", position);
        }

        _level.SetEncounter("sky", "flags", EncounterFlags.ThreeDFiringPositions);
        _level.SetPlayer("walker.biped", new Vector3(-30, 0, -30));
        _level.GeneratePathfinding();
        return _level.Start();
    }

    private static ActorData Actor(World world, DatumHandle drone) => world.State.Actors.Items[world.Objects.Get(drone).Details.Index];

    [Fact]
    public void InAnEncounterWithThreeDFiringPositions_AFlyerFightsFromOneInTheAir()
    {
        var position = new Vector3(4, 7, -2);
        World world = StartAFight(isThreeD: true, new Vector3(0, 3, 6), position);
        DatumHandle drone = Drone(world);
        for (int i = 0; i < 900 && !(Actor(world, drone).Position == 1 && world.Navigation.Get(drone).State == WalkState.Arrived); i++)
        {
            world.Update();
        }

        Assert.Equal(1, Actor(world, drone).Position);
        Assert.True(Vector3.Distance(Feet(world, drone), position) < 0.5f, $"It is at {Feet(world, drone)}.");
    }

    [Fact]
    public void WithoutTheFlag_APositionInTheAirIsNoPosition()
    {
        World world = StartAFight(isThreeD: false, new Vector3(0, 3, 6), new Vector3(4, 7, -2));
        DatumHandle drone = Drone(world);
        Run(world, 600);
        Assert.Equal(0, Actor(world, drone).Position);
        Assert.True(Feet(world, drone).Y < 4, $"It is at {Feet(world, drone)}.");
    }

    [Fact]
    public void AFlyer_ChoosesOnlyPositionsItHasAClearWayTo()
    {
        // A wall too wide to get round in one turn. What is beyond it cannot be flown to, and what is on its own side can.
        _level.Write("barrier.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 30, 80] }""");
        _level.Place("scenery", "barrier.scenery", new Vector3(0, 14, 0), "wall", new Vector3(90, 0, 0));
        (World world, DatumHandle drone) = StartWithDrone(new Vector3(8, 4, 8));
        Assert.False(world.Navigation.CanFlyTo(drone, new Vector3(0, 4, -4), (-1, -1)));
        Assert.True(world.Navigation.CanFlyTo(drone, new Vector3(10, 4, 14), (-1, -1)));

        // Told to go there all the same, it is refused, and stays where it is.
        Assert.False(world.Navigation.Walk(drone, new Vector3(0, 4, -4)));
    }

    [Fact]
    public void AFlyer_GoesRoundTheEndOfAWall_WhenOneTurnWillDoIt_WithNoHint()
    {
        // The wall is ten meters across and the flyer starts beyond its end, so there is room to go round.
        _level.Place("scenery", "slab.scenery", new Vector3(0, 14, 0), "wall", new Vector3(90, 0, 0));
        World world = StartAFight(isThreeD: true, new Vector3(8, 4, 8), new Vector3(0, 4, -4));
        DatumHandle drone = Drone(world);
        Assert.True(world.Navigation.CanFlyTo(drone, new Vector3(0, 4, -4), (-1, -1)));
        for (int i = 0; i < 1200 && !(Actor(world, drone).Position == 1 && world.Navigation.Get(drone).State == WalkState.Arrived); i++)
        {
            world.Update();
        }

        Assert.Equal(1, Actor(world, drone).Position);
        Assert.True(Vector3.Distance(Feet(world, drone), new Vector3(0, 4, -4)) < 0.5f, $"It is at {Feet(world, drone)}.");
    }

    [Fact]
    public void WithAHintRoundTheWall_ThePositionBeyondItCanBeChosen()
    {
        _level.Place("scenery", "slab.scenery", new Vector3(0, 14, 0), "wall", new Vector3(90, 0, 0));
        _level.AddFlightHint(new Vector3(7, 4, 3), new Vector3(8, 4, 0), new Vector3(7, 4, -3));
        World world = StartAFight(isThreeD: true, new Vector3(8, 4, 8), new Vector3(0, 4, -4));
        DatumHandle drone = Drone(world);
        for (int i = 0; i < 1200 && !(Actor(world, drone).Position == 1 && world.Navigation.Get(drone).State == WalkState.Arrived); i++)
        {
            world.Update();
        }

        Assert.Equal(1, Actor(world, drone).Position);
        Assert.True(Vector3.Distance(Feet(world, drone), new Vector3(0, 4, -4)) < 0.5f, $"It is at {Feet(world, drone)}.");
    }

    [Theory]
    [InlineData(-1, -1, false)]
    [InlineData(1, -1, true)]
    [InlineData(1, 2, true)]
    public void AGroupThatNamesAHint_IsReachedByThatHint_AndNoOther(int hint, int point, bool goesTheLongWay)
    {
        // Two hints lead round the wall, one round each end. The drone is at the near end of the first.
        _level.Place("scenery", "slab.scenery", new Vector3(0, 14, 0), "wall", new Vector3(90, 0, 0));
        _level.AddFlightHint(new Vector3(7, 4, 3), new Vector3(8, 4, 0), new Vector3(7, 4, -3));
        _level.AddFlightHint(new Vector3(-7, 4, 3), new Vector3(-8, 4, 0), new Vector3(-7, 4, -3));
        if (hint >= 0)
        {
            _level.AddFlightEntry("sky", PositionGroup.A, hint, point);
        }

        World world = StartOnGuard(new Vector3(8, 4, 8), new Vector3(0, 4, -4));
        DatumHandle drone = Drone(world);
        float furthestLeft = 0;
        for (int i = 0; i < 1500 && !(Actor(world, drone).Position == 1 && world.Navigation.Get(drone).State == WalkState.Arrived); i++)
        {
            world.Update();
            furthestLeft = Math.Min(furthestLeft, Feet(world, drone).X);

        }

        Assert.Equal(1, Actor(world, drone).Position);
        Assert.True(Vector3.Distance(Feet(world, drone), new Vector3(0, 4, -4)) < 0.5f, $"It is at {Feet(world, drone)}.");
        Assert.True(goesTheLongWay ? furthestLeft < -6.5f : furthestLeft > -1, $"It went as far left as {furthestLeft}.");
    }

    [Fact]
    public void AGroupWhoseHintDoesNotServe_CannotBeReached()
    {
        // The hint that is named stops short of the wall, and the one that would serve is not the one named.
        _level.Place("scenery", "slab.scenery", new Vector3(0, 14, 0), "wall", new Vector3(90, 0, 0));
        _level.AddFlightHint(new Vector3(7, 4, 3), new Vector3(8, 4, 0), new Vector3(7, 4, -3));
        _level.AddFlightHint(new Vector3(-7, 4, 6), new Vector3(-8, 4, 3));
        _level.AddFlightEntry("sky", PositionGroup.A, 1);
        World world = StartOnGuard(new Vector3(8, 4, 8), new Vector3(0, 4, -4));
        DatumHandle drone = Drone(world);
        Run(world, 600);
        Assert.Equal(0, Actor(world, drone).Position);
        Assert.True(Feet(world, drone).Z > 6, $"It is at {Feet(world, drone)}.");
    }

    // ---- Wandering ----

    [Fact]
    public void AnIdleFlyerThatWanders_DriftsAboutItsPost_AndNoFurtherThanItsTagSays()
    {
        _level.Write("blind.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0,
              "flight_wander_distance": 4, "flight_wander_time": [1, 2]
            }
            """);
        _level.ReloadTags();
        (World world, DatumHandle drone) = StartWithDrone(new Vector3(0, 6, 0));
        Vector3 post = world.At(Actor(world, drone).Post);
        float furthest = 0;
        float lowest = float.MaxValue, highest = float.MinValue;
        int places = 0;
        Vector3 last = Feet(world, drone);
        for (int i = 0; i < 1800; i++)
        {
            world.Update();
            Vector3 feet = Feet(world, drone);
            furthest = Math.Max(furthest, new Vector2(feet.X - post.X, feet.Z - post.Z).Length());
            (lowest, highest) = (Math.Min(lowest, feet.Y), Math.Max(highest, feet.Y));
            if (world.Navigation.Get(drone).State == WalkState.Arrived && Vector3.Distance(feet, last) > 1)
            {
                (places, last) = (places + 1, feet);
            }
        }

        // Thirty seconds, a second or two at each place: it has been to several, all within 4 m, a third as far up or down.
        Assert.True(places >= 5, $"It went to {places} places.");
        Assert.InRange(furthest, 1.5f, 4.4f);
        Assert.InRange(lowest, 6 - 1.8f, 6);
        Assert.InRange(highest, 6, 6 + 1.8f);

        // Its post is where it always was.
        Assert.True(Vector3.Distance(post, world.At(Actor(world, drone).Post)) < 0.01f);
    }

    [Fact]
    public void AWanderingFlyer_GoesNowhereItHasNoClearWayTo()
    {
        // Boxed in by four walls, a meter and a half from the nearest, with 8 m to wander in.
        _level.Write("blind.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0,
              "flight_wander_distance": 8, "flight_wander_time": [0.5, 0.5]
            }
            """);
        _level.ReloadTags();
        _level.AddWalls();
        (World world, DatumHandle drone) = StartWithDrone(new Vector3(2, 6, 2));
        for (int i = 0; i < 1200; i++)
        {
            world.Update();
            Vector3 feet = Feet(world, drone);
            Assert.True(MathF.Abs(feet.X) < 3.7f && MathF.Abs(feet.Z) < 3.7f, $"It got to {feet}.");
        }
    }

    [Fact]
    public void TheLevel_WarnsOfFlyers_InAnEncounterNotMarkedForThem()
    {
        _level.AddSquad("sky", "one", "drone.actor_variant", [(new Vector3(0, 4, 0), 0f)]);
        _level.AddSquad("ground", "two", "walker.actor_variant", [(new Vector3(4, 0.95f, 0), 0f)]);
        var scenario = (ScenarioTag)_level.FindTag("level.scenario").Tag;
        (string field, string message) = Assert.Single(scenario.FindWarnings());
        Assert.Equal("encounters[0].flags", field);
        Assert.Contains("three_d_firing_positions", message);

        _level.SetEncounter("sky", "flags", EncounterFlags.ThreeDFiringPositions);
        Assert.Empty(((ScenarioTag)_level.FindTag("level.scenario").Tag).FindWarnings());
    }

    // ---- Saving ----

    [Fact]
    public void AFlight_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        _level.Place("scenery", "slab.scenery", new Vector3(0, 14, 0), "wall");
        _level.Place("crates", "box.crate", new Vector3(-4, 0.5f, -3), "box");
        _level.AddFlightHint(new Vector3(-3, 2, -7), new Vector3(0, 2, -8), new Vector3(3, 2, -7));
        (World world, DatumHandle drone) = StartWithDrone(new Vector3(-6, 0.3f, 0));
        Assert.True(world.Navigation.WalkTo(drone, new Vector3(6, 5, 0)));
        Run(world, 45);
        Assert.Equal(WalkState.Walking, world.Navigation.Get(drone).State);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 400);
        ulong after = world.Checksum();
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(drone).State);
        Assert.True(world.TryRestore(snapshot));
        Run(world, 400);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 120));
    }
}
