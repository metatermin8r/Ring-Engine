using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// A vehicle that flies: Halo's human_plane type. The level is a floor, a ship
/// on four legs with a ramp at the back, and a player beside it.
/// </summary>
public sealed class DropshipTests : IDisposable
{
    /// <summary>How high the ship's middle sits when it rests on its legs: their middles are 1.5 below it, and they rest 0.55 above the ground.</summary>
    private const float RestHeight = 2.05f;

    internal const string Ship = """
        {
          "tag": "vehicle", "version": 1, "vehicle_type": "human_plane", "size": [6, 3, 10], "mass": 8000, "center_of_mass": [0, 0, 0],
          "maximum_forward_speed": 30, "maximum_reverse_speed": 10, "speed_acceleration": 10, "speed_deceleration": 8, "turn_rate": 60,
          "maximum_left_slide": 8, "maximum_right_slide": 8, "slide_acceleration": 6, "slide_deceleration": 6,
          "bank_angle": 12, "bank_apply_time": 0.5, "bank_decay_time": 0.5, "pitch_ratio": 0.5,
          "landing_height": 6, "landing_time": 1, "hatch_hinge": [0, -1.5, 5], "hatch_open_angle": 110, "hatch_time": 1,
          "mass_points": [
            { "name": "front left", "position": [-2, -1.5, -3], "radius": 0.4, "friction_type": "point" },
            { "name": "front right", "position": [2, -1.5, -3], "radius": 0.4, "friction_type": "point" },
            { "name": "rear left", "position": [-2, -1.5, 3], "radius": 0.4, "friction_type": "point" },
            { "name": "rear right", "position": [2, -1.5, 3], "radius": 0.4, "friction_type": "point" }],
          "seats": [{ "label": "pilot", "type": "driver", "position": [0, 0.3, -3.5], "entry_distance": 8 }]
        }
        """;

    /// <summary>
    /// The same ship with a bay to stand in: a floor 0.95 m above the ground when it is landed, two walls, a roof, a
    /// wall across the front, and across the back a ramp that hinges at the floor.
    /// </summary>
    private static readonly string Hull = Ship.Replace("\"mass_points\":", """
        "flags": ["early_mover"],
          "collision_boxes": [
            { "name": "floor", "position": [0, -1.3, 0], "size": [6, 0.4, 10] },
            { "name": "left wall", "position": [-2.8, 0, 0], "size": [0.4, 2.2, 10] },
            { "name": "right wall", "position": [2.8, 0, 0], "size": [0.4, 2.2, 10] },
            { "name": "roof", "position": [0, 1.3, 0], "size": [6, 0.4, 10] },
            { "name": "front", "position": [0, 0, -4.8], "size": [5.2, 2.2, 0.4] },
            { "name": "ramp", "position": [0, 0, 4.9], "size": [5.2, 2.2, 0.2], "flags": ["on_hatch"] }],
          "mass_points":
        """, StringComparison.Ordinal).Replace("\"hatch_hinge\": [0, -1.5, 5]", "\"hatch_hinge\": [0, -1.1, 4.9]", StringComparison.Ordinal);

    private readonly TestLevel _level = new();

    public DropshipTests()
    {
        _level.Write("ship.vehicle", Ship);
        _level.Write("hull.vehicle", Hull);
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");
        _level.Write("drop.vehicle", Hull.Replace("\"seats\": [", """
            "ai_destination_radius": 1, "ai_sideslip_distance": 15,
              "seats": [
                { "label": "passenger", "position": [-2, -0.4, 1], "exit_position": [-1.5, -1.5, 8.5] },
                { "label": "passenger", "position": [2, -0.4, 1], "exit_position": [1.5, -1.5, 8.5] },
                { "label": "passenger", "position": [-2, -0.4, 3], "exit_position": [0, -1.5, 10] },
            """, StringComparison.Ordinal));
        _level.Write("mind.actor", """{ "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0 }""");
        _level.Write("soldier.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0 }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Starts with the ship just above where it rests, facing along negative Z, and the player beside its nose.</summary>
    /// <param name="isFlown">True to put the player in the pilot's seat once the ship has settled.</param>
    private (World World, DatumHandle Ship) Start(bool isFlown = true)
    {
        _level.Place("vehicles", "ship.vehicle", new Vector3(0, RestHeight + 0.2f, 0), "ship");
        _level.SetPlayer("player.biped", new Vector3(-5, 0, -3));
        World world = _level.Start();
        DatumHandle ship = _level.FindHandle(world, "ship");
        Run(world, 120);
        if (isFlown)
        {
            Assert.True(world.Vehicles.Enter(world.Player.Biped, ship, 0));
        }

        return (world, ship);
    }

    private static void Run(World world, int ticks, float forward = 0, float right = 0, float yaw = 0, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(new Vector2(right, forward), yaw, 0, buttons));
        }
    }

    private static Vector3 Place(World world, DatumHandle ship) => world.Objects.Get(ship).Position;

    // ---- On the ground ----

    [Fact]
    public void WithNobodyFlyingIt_AFlyerRestsOnItsLegs_WithThemDown()
    {
        (World world, DatumHandle ship) = Start(isFlown: false);
        VehicleData data = world.Vehicles.Get(ship);
        Assert.InRange(Place(world, ship).Y, RestHeight - 0.05f, RestHeight + 0.05f);
        Assert.Equal((4, 1f, 0f), (data.Grounded, data.Landing, data.Hatch));
        Assert.True(data.Velocity.Length() < 0.05f);

        // It stays where it is, level, however long it is left.
        Vector3 before = Place(world, ship);
        Run(world, 600);
        Assert.True(Vector3.Distance(before, Place(world, ship)) < 0.02f);
        Assert.True(Vector3.Transform(Vector3.UnitY, world.Objects.Get(ship).Rotation).Y > 0.9999f);
    }

    // ---- In the air ----

    [Fact]
    public void ItsPilot_TakesItUp_HoldsItThere_AndBringsItDown()
    {
        (World world, DatumHandle ship) = Start();

        // Jump is up. It gains speed at its slide acceleration, up to its slide speed.
        Run(world, 60, buttons: PlayerButtons.Jump);
        Assert.InRange(world.Vehicles.Get(ship).Velocity.Y, 5.5f, 6.5f);
        Run(world, 120, buttons: PlayerButtons.Jump);
        Assert.Equal(8, world.Vehicles.Get(ship).Velocity.Y, 1);
        float height = Place(world, ship).Y;
        Assert.True(height > 15, $"It is {height} m up.");

        // Let go, and it stops and stays. Its legs have gone up, since the ground is a long way down.
        Run(world, 240);
        Assert.True(world.Vehicles.Get(ship).Velocity.Length() < 0.01f);
        float held = Place(world, ship).Y;
        Run(world, 300);
        Assert.Equal(held, Place(world, ship).Y, 3);
        Assert.Equal((0, 0f), (world.Vehicles.Get(ship).Grounded, world.Vehicles.Get(ship).Landing));

        // Crouch is down. The legs come down again as the ground gets near, and it lands on them.
        Run(world, 600, buttons: PlayerButtons.Crouch);
        Assert.InRange(Place(world, ship).Y, RestHeight - 0.05f, RestHeight + 0.2f);
        Assert.Equal((4, 1f), (world.Vehicles.Get(ship).Grounded, world.Vehicles.Get(ship).Landing));

        // Let go, and it sits a little higher than when nobody flies it, since its engines still carry its weight.
        Run(world, 120);
        Assert.InRange(Place(world, ship).Y, RestHeight + 0.05f, RestHeight + 0.2f);
        Assert.True(world.Vehicles.Get(ship).Velocity.Length() < 0.05f);
    }

    [Fact]
    public void ItGoesForwards_Sideways_AndRound_WithinItsLimits_TippingIntoEach()
    {
        (World world, DatumHandle ship) = Start();
        Run(world, 180, buttons: PlayerButtons.Jump);
        Run(world, 120);

        // Forwards is along negative Z, up to its top speed, nose down.
        Run(world, 300, forward: 1);
        VehicleData data = world.Vehicles.Get(ship);
        Assert.Equal(-30, data.Velocity.Z, 1);
        Assert.True(MathF.Abs(data.Velocity.X) < 0.01f && MathF.Abs(data.Velocity.Y) < 0.01f);
        Assert.Equal(6 * MathF.PI / 180, data.Lean, 2);
        Assert.True(Vector3.Transform(-Vector3.UnitZ, world.Objects.Get(ship).Rotation).Y < -0.09f);

        // It slows at its deceleration: from 30 m/s that takes nearly four seconds.
        Run(world, 120);
        Assert.InRange(world.Vehicles.Get(ship).Velocity.Z, -15, -13);
        Run(world, 180);
        Assert.True(world.Vehicles.Get(ship).Velocity.Length() < 0.01f);

        // Sideways to the right, tipped over that way: its right side is lower.
        Run(world, 240, right: 1);
        data = world.Vehicles.Get(ship);
        Assert.Equal(8, data.Velocity.X, 1);
        Assert.Equal(-12 * MathF.PI / 180, data.Bank, 2);
        Assert.True(Vector3.Transform(Vector3.UnitX, world.Objects.Get(ship).Rotation).Y < -0.19f);
        Run(world, 240);

        // And round to where its pilot looks, at its turn rate: 60 degrees a second.
        Run(world, 60, yaw: MathF.PI);
        Vector3 nose = Vector3.Transform(-Vector3.UnitZ, world.Objects.Get(ship).Rotation);
        Assert.Equal(60, MathF.Atan2(-nose.X, -nose.Z) * 180 / MathF.PI, 0);
        Run(world, 180, yaw: MathF.PI);
        nose = Vector3.Transform(-Vector3.UnitZ, world.Objects.Get(ship).Rotation);
        Assert.True(nose.Z > 0.999f, $"Its nose points along {nose}.");
    }

    [Fact]
    public void WithItsPilotGone_ItFalls_AndComesToRestOnItsLegs()
    {
        (World world, DatumHandle ship) = Start();
        Run(world, 240, buttons: PlayerButtons.Jump);
        Run(world, 120);
        float height = Place(world, ship).Y;
        Assert.True(height > 20);

        // Out goes the pilot, in mid-air, and down they both come.
        Assert.True(world.Vehicles.Exit(world.Player.Biped));
        Assert.False(world.Bipeds.Get(world.Player.Biped).IsSeated);
        Run(world, 30);
        Assert.True(world.Vehicles.Get(ship).Velocity.Y < -3);
        Run(world, 600);
        Assert.InRange(Place(world, ship).Y, RestHeight - 0.05f, RestHeight + 0.05f);
        Assert.Equal((4, 1f), (world.Vehicles.Get(ship).Grounded, world.Vehicles.Get(ship).Landing));
        Assert.True(Vector3.Transform(Vector3.UnitY, world.Objects.Get(ship).Rotation).Y > 0.9999f);
    }

    // ---- The simple way to fly, and the hatch ----

    [Fact]
    public void Hovering_ItHasNoWeight_AndTheGroundDoesNothingToIt()
    {
        (World world, DatumHandle ship) = Start();
        Assert.Null(world.Evaluate("(vehicle_hover ship true)").Error);
        Run(world, 60, buttons: PlayerButtons.Crouch);

        // Told to go down while on the ground, it is stopped by the ground and nothing else: no spring pushes it back up.
        Assert.Equal(0, world.Vehicles.Get(ship).Grounded);
        Assert.True(Place(world, ship).Y < RestHeight);
        Run(world, 120, forward: 1, buttons: PlayerButtons.Jump);
        Assert.InRange(world.Vehicles.Get(ship).Velocity.Z, -20.5f, -19.5f);

        // It only holds while someone is flying it.
        Assert.True(world.Vehicles.Exit(world.Player.Biped));
        Run(world, 2);
        Assert.Equal(0, world.Vehicles.Get(ship).IsHovering);
        Assert.False(world.Vehicles.SetHovering(world.Player.Biped, true));
    }

    [Fact]
    public void ItsHatch_OpensAndShuts_ForAScript_AndForItsPilotsReloadButton()
    {
        (World world, DatumHandle ship) = Start();
        Assert.Null(world.Evaluate("(unit_open ship)").Error);
        Run(world, 30);
        Assert.Equal(0.5f, world.Vehicles.Get(ship).Hatch, 2);
        Run(world, 40);
        Assert.Equal(1, world.Vehicles.Get(ship).Hatch);
        Assert.Null(world.Evaluate("(unit_close ship)").Error);
        Run(world, 70);
        Assert.Equal(0, world.Vehicles.Get(ship).Hatch);

        // One press opens it and the next shuts it. Holding the button down is one press.
        Run(world, 90, buttons: PlayerButtons.Reload);
        Assert.Equal(1, world.Vehicles.Get(ship).Hatch);
        Run(world, 5);
        Run(world, 90, buttons: PlayerButtons.Reload);
        Assert.Equal(0, world.Vehicles.Get(ship).Hatch);
    }

    [Fact]
    public void AFlight_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        (World world, DatumHandle _) = Start();
        Run(world, 120, forward: 1, right: 0.5f, yaw: 1, buttons: PlayerButtons.Jump);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 300, forward: 1, yaw: 2.5f, buttons: PlayerButtons.Crouch);
        ulong after = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Run(world, 300, forward: 1, yaw: 2.5f, buttons: PlayerButtons.Crouch);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 60, forward: 1, yaw: 2.5f));
    }

    // ---- A hull to stand in ----

    private const float HalfHeight = 0.95f;

    /// <summary>
    /// How high the bay's floor is above the ground when the ship is landed with nobody at its controls. With a pilot
    /// its engines carry its weight, and it sits up to 0.15 m higher, with its legs only just touching.
    /// </summary>
    private const float FloorHeight = RestHeight - 1.1f;

    private static void AssertOnTheFloor(World world) => Assert.InRange(Feet(world).Y, FloorHeight - 0.05f, FloorHeight + 0.2f);

    /// <summary>Starts with the hollow ship landed, a friend in its pilot's seat, and the player standing in the middle of its bay.</summary>
    /// <param name="add">Places anything else the level needs, before it starts.</param>
    private (World World, DatumHandle Ship, DatumHandle Pilot) StartInBay(Action? add = null)
    {
        _level.Place("vehicles", "hull.vehicle", new Vector3(0, RestHeight + 0.2f, 0), "ship");
        _level.Place("bipeds", "friend.biped", new Vector3(-8, HalfHeight, -3), "pilot");
        _level.SetPlayer("player.biped", new Vector3(0, FloorHeight + 0.3f, 0));
        add?.Invoke();
        World world = _level.Start();
        DatumHandle ship = _level.FindHandle(world, "ship");
        DatumHandle pilot = _level.FindHandle(world, "pilot");
        Run(world, 120);
        Assert.True(world.Vehicles.Enter(pilot, ship, 0));
        return (world, ship, pilot);
    }

    /// <summary>Runs with the pilot's controls held, since nothing else works a biped that is not the player's.</summary>
    private static void Fly(World world, DatumHandle pilot, int ticks, float up = 0, float right = 0, float forward = 0)
    {
        for (int i = 0; i < ticks; i++)
        {
            ref BipedData controls = ref world.State.Bipeds.Get(world.Objects.Get(pilot).Details);
            (controls.MoveUp, controls.Move) = (up, new Vector2(right, forward));
            world.Update();
        }
    }

    private static Vector3 Feet(World world) => world.Objects.Get(world.Player.Biped).Position - new Vector3(0, HalfHeight, 0);

    [Fact]
    public void AShipThatIsSolidAsBoxes_HasAFloorToStandOn_AndWallsThatKeepOneIn()
    {
        (World world, _, _) = StartInBay();
        AssertOnTheFloor(world);

        // Walking sideways, the wall stops them. Walking back, the ramp does, since it is shut.
        Run(world, 180, right: 1);
        Assert.InRange(Feet(world).X, 1.8f, 2.4f);
        Run(world, 240, forward: -1);
        Assert.InRange(Feet(world).Z, 4, 4.6f);
        AssertOnTheFloor(world);
    }

    [Fact]
    public void WithItsHatchOpen_TheRampIsAWayDownToTheGround()
    {
        (World world, DatumHandle ship, _) = StartInBay();
        Assert.Null(world.Evaluate("(unit_open ship)").Error);
        Run(world, 90);
        Assert.Equal(1, world.Vehicles.Get(ship).Hatch);

        // Out of the back and down the ramp, which ends a step above the ground.
        Run(world, 300, forward: -1);
        Assert.True(Feet(world).Z > 7.5f, $"The player is at {Feet(world)}.");
        Assert.Equal(0, Feet(world).Y, 1);

        // And back up it into the bay.
        Run(world, 400, forward: 1);
        Assert.True(Feet(world).Z < 3, $"The player is at {Feet(world)}.");
        AssertOnTheFloor(world);
    }

    [Fact]
    public void WhoeverStandsInIt_IsCarriedWhereItFlies_AndPlacesKeptInItGoToo()
    {
        (World world, DatumHandle ship, DatumHandle pilot) = StartInBay();
        Vector3 before = Feet(world) - Place(world, ship);
        FramedPosition kept = world.Keep(Feet(world));
        Assert.Equal(ship, kept.Frame);
        Assert.True(world.Keep(new Vector3(8, 0, 0)).Frame.IsNone);

        // Up, across, and to a stop.
        Fly(world, pilot, 240, up: 1);
        Fly(world, pilot, 240, right: 1);
        Fly(world, pilot, 180);
        Assert.True(Place(world, ship).Y > 20 && Place(world, ship).X > 20, $"The ship is at {Place(world, ship)}.");
        Vector3 after = Feet(world) - Place(world, ship);
        Assert.True(Vector3.Distance(before, after) < 0.6f, $"The rider was {before} from the ship's middle and is now {after}.");
        Assert.True(Vector3.Distance(world.At(kept), Feet(world)) < 0.6f);
    }

    /// <summary>
    /// Two actors of one encounter, one standing in the bay and one on the ground, and
    /// a firing position for each. The ship is placed a little above where it rests,
    /// so what is placed in it is placed that much above its floor.
    /// </summary>
    private void AddCrew()
    {
        (string, object)[] guards = [("initial_state", SquadState.Guarding), ("attacking_guard", PositionGroups.A)];
        _level.AddSquad("crew", "deck", "soldier.actor_variant", [(new Vector3(1.5f, FloorHeight + 0.2f + HalfHeight + 0.05f, 2), 0f)], guards);
        _level.AddSquad("crew", "ground", "soldier.actor_variant", [(new Vector3(15, HalfHeight, 15), 0f)], guards);
        _level.AddFiringPosition("crew", new Vector3(-1.5f, FloorHeight + 0.2f, 3));
        _level.AddFiringPosition("crew", new Vector3(15, 0, 10));
        _level.AddFiringPosition("crew", new Vector3(1.5f, FloorHeight + 0.2f, -3));
        _level.Place("bipeds", "friend.biped", new Vector3(-1.5f, FloorHeight + 0.2f + HalfHeight + 0.05f, -2), "walker");
        _level.GeneratePathfinding();
    }

    [Fact]
    public void TheGroundUnderAShip_IsNotOnIt_ButItsFloorAndItsRoofAre()
    {
        (World world, DatumHandle ship, _) = StartInBay(() =>
        {
            _level.AddSquad("under", "one", "soldier.actor_variant", [(new Vector3(15, HalfHeight, 15), 0f)]);
            _level.AddFiringPosition("under", new Vector3(1, 0, 1));
            _level.AddFiringPosition("under", new Vector3(1, FloorHeight + 0.2f, 1));
        });
        TagBlock<FiringPosition> positions = world.Level.Encounters[0].Source.FiringPositions;
        Assert.Equal(-1, world.Level.FindShip(positions[0]));
        Assert.True(world.Level.FindShip(positions[1]) >= 0);

        // The same goes for a place that is kept: under the hull it stays where it is when the ship leaves.
        Assert.True(world.Keep(new Vector3(1, 0.05f, 1)).Frame.IsNone);
        Assert.Equal(ship, world.Keep(new Vector3(1, FloorHeight + 0.05f, 1)).Frame);
        Assert.Equal(ship, world.Keep(new Vector3(1, RestHeight + 1.55f, 1)).Frame);

        // And not for the ramp, which swings by itself.
        Assert.True(world.Keep(new Vector3(0, RestHeight + 1.2f, 4.9f)).Frame.IsNone);
    }

    [Fact]
    public void AFiringPositionPlacedInTheBay_GoesWhereTheShipGoes_AndOneOnTheGroundStaysPut()
    {
        (World world, DatumHandle ship, DatumHandle pilot) = StartInBay(AddCrew);
        TagBlock<FiringPosition> positions = world.Level.Encounters[0].Source.FiringPositions;
        Assert.True(world.Level.HasShips);
        Assert.True(world.Level.FindShip(positions[0]) >= 0);
        Assert.Equal(-1, world.Level.FindShip(positions[1]));
        Vector3 before = world.At(positions[0]) - Place(world, ship);
        Vector3 ground = world.At(positions[1]);

        // Up, across, and to a stop.
        Fly(world, pilot, 240, up: 1);
        Fly(world, pilot, 240, right: 1);
        Fly(world, pilot, 180);
        Assert.True(Place(world, ship).Y > 20 && Place(world, ship).X > 20, $"The ship is at {Place(world, ship)}.");
        Vector3 after = world.At(positions[0]) - Place(world, ship);
        Assert.True(Vector3.Distance(before, after) < 0.3f, $"It was {before} from the ship's middle and is now {after}.");
        Assert.Equal(ground, world.At(positions[1]));
        Assert.Equal(new Vector3(15, 0, 10), ground);
    }

    [Fact]
    public void WhoeverStandsInTheBay_UsesOnlyTheFiringPositionsThatRideInIt_AndNobodyElseUsesThose()
    {
        (World world, DatumHandle ship, DatumHandle pilot) = StartInBay(AddCrew);
        TagBlock<FiringPosition> positions = world.Level.Encounters[0].Source.FiringPositions;
        DatumHandle deck = _level.FindHandle(world, "deck");
        var scores = new float[4];
        foreach (bool isFlying in new[] { false, true })
        {
            // The first and third ride in the bay, and the second is on the ground.
            Assert.Equal(3, world.Actors.ScorePositions(deck, scores, out _));
            Assert.True(float.IsNaN(scores[1]), $"Aboard, the scores are {string.Join(", ", scores)}.");
            Assert.Equal(3, world.Actors.ScorePositions(_level.FindHandle(world, "ground"), scores, out _));
            Assert.True(float.IsNaN(scores[0]) && float.IsNaN(scores[2]), $"On the ground, the scores are {string.Join(", ", scores)}.");
            if (!isFlying)
            {
                Fly(world, pilot, 240, up: 1);
                Fly(world, pilot, 120);
            }
        }

        // Each has gone to one it may use by itself: the one aboard to one in the bay, which is far off the ground
        // by now, and the other to the one on the ground.
        Assert.True(Place(world, ship).Y > 20);
        Vector3 feet = Place(world, deck) - new Vector3(0, HalfHeight, 0);
        float nearest = Math.Min(Vector3.Distance(feet, world.At(positions[0])), Vector3.Distance(feet, world.At(positions[2])));
        Assert.True(nearest < 0.8f, $"The one aboard is {nearest} m from the nearer of its two firing positions.");
        Vector3 other = Place(world, _level.FindHandle(world, "ground")) - new Vector3(0, HalfHeight, 0);
        Assert.True(Vector3.Distance(other, world.At(positions[1])) < 0.8f, $"The one on the ground is at {other}.");
    }

    [Fact]
    public void SomeoneStandingInTheBay_WalksStraightToAPlaceInIt_WhileTheShipIsInTheAir()
    {
        (World world, DatumHandle ship, DatumHandle pilot) = StartInBay(AddCrew);
        DatumHandle walker = _level.FindHandle(world, "walker");
        Fly(world, pilot, 240, up: 1);
        Fly(world, pilot, 60, right: 1);
        Assert.True(Place(world, ship).Y > 20);
        Vector3 Aboard(Vector3 local) => Place(world, ship) + local;
        Vector3 WalkerFeet() => Place(world, walker) - new Vector3(0, HalfHeight, 0);

        // From the front of the bay to the back, on the other side, while the ship goes sideways. There is no
        // navmesh up here, and none is needed.
        var corner = new Vector3(1.5f, -1.1f, 3);
        Assert.True(world.Navigation.Walk(walker, Aboard(corner)));
        Assert.Equal(ship, world.Navigation.Get(walker).Goal.Frame);
        Fly(world, pilot, 240, right: 1);
        Assert.Equal(Engine.Core.Navigation.WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.True(Vector3.Distance(WalkerFeet(), Aboard(corner)) < 0.6f, $"The walker is {WalkerFeet() - Place(world, ship)} from the ship's middle.");

        // Told to go somewhere on the ground, it waits for the ship to stop, and stays where it is in the bay.
        Vector3 before = WalkerFeet() - Place(world, ship);
        Assert.True(world.Navigation.Walk(walker, new Vector3(15, 0, 10)));
        Fly(world, pilot, 120, right: 1);
        Assert.Equal(Engine.Core.Navigation.WalkState.Walking, world.Navigation.Get(walker).State);
        Assert.True(Vector3.Distance(before, WalkerFeet() - Place(world, ship)) < 0.6f);

        // And walking about in it costs no memory.
        var back = new Vector3(-1.5f, -1.1f, -2);
        bool isGoingBack = true;
        SteadyState.AssertNoAllocation(() =>
        {
            world.Navigation.Walk(walker, Aboard(isGoingBack ? back : corner));
            isGoingBack = !isGoingBack;
            Fly(world, pilot, 60, right: 0.2f);
        });
    }

    [Fact]
    public void AShot_HitsWhicheverBoxIsInItsWay_AndGoesInThroughAnOpenHatch()
    {
        (World world, DatumHandle ship, _) = StartInBay();
        Vector3 middle = Place(world, ship);
        DatumHandle player = world.Player.Biped;

        // From the side, the wall. Its outer face is 3 m from the middle.
        RayHit side = RayCaster.Cast(world, middle + new Vector3(10, 0, 0), -Vector3.UnitX, 20, RayTarget.Solid, ignore: player)!.Value;
        Assert.Equal((ship, 7f), (side.Handle, MathF.Round(side.Distance, 2)));
        Assert.Equal(Vector3.UnitX, side.Normal);

        // From behind, the ramp. Once it has swung open, the shot goes the length of the bay to the wall across the
        // front. It is fired to one side of the middle, where the pilot sits.
        var behind = middle + new Vector3(1.5f, 0.5f, 12);
        Assert.Equal(7, RayCaster.Cast(world, behind, -Vector3.UnitZ, 30, RayTarget.Solid, ignore: player)!.Value.Distance, 1);
        Assert.Null(world.Evaluate("(unit_open ship)").Error);
        Run(world, 90);
        Assert.Equal(16.6f, RayCaster.Cast(world, behind, -Vector3.UnitZ, 30, RayTarget.Solid, ignore: player)!.Value.Distance, 1);

        // And a shot from inside the bay goes out through the back.
        Assert.Null(RayCaster.Cast(world, middle + new Vector3(1.5f, 0.5f, 0), Vector3.UnitZ, 30, RayTarget.Solid, ignore: player));
    }

    [Fact]
    public void ARideInTheBay_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        (World world, _, DatumHandle pilot) = StartInBay();
        Assert.Null(world.Evaluate("(unit_open ship)").Error);
        Fly(world, pilot, 60, up: 1);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Assert.Null(world.Evaluate("(unit_close ship)").Error);
        Fly(world, pilot, 240, up: 0.5f, right: 1, forward: 1);
        ulong after = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Assert.Null(world.Evaluate("(unit_close ship)").Error);
        Fly(world, pilot, 240, up: 0.5f, right: 1, forward: 1);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Fly(world, pilot, 60, right: 1));
    }

    // ---- A pilot, its orders, and a drop ----

    /// <summary>Starts with the ship landed, a pilot actor in its seat and three troopers in its bay, and flags to fly by and to.</summary>
    private (World World, DatumHandle Ship) StartADrop()
    {
        _level.Place("vehicles", "drop.vehicle", new Vector3(0, RestHeight + 0.2f, 0), "ship");
        _level.AddSquad("pilots", "one", "soldier.actor_variant", [(new Vector3(-8, HalfHeight, -3), 0f)]);
        _level.AddSquad("troops", "three", "soldier.actor_variant",
            [(new Vector3(-10, HalfHeight, 0), 0f), (new Vector3(-12, HalfHeight, 0), 0f), (new Vector3(-14, HalfHeight, 0), 0f)]);
        _level.AddElement("cutscene_flags", ("name", "way"), ("position", new Vector3(0, 25, -40)));
        _level.AddElement("cutscene_flags", ("name", "zone"), ("position", new Vector3(30, RestHeight + 0.15f, -30)), ("rotation", new Vector3(90, 0, 0)));
        _level.AddElement("cutscene_flags", ("name", "away"), ("position", new Vector3(30, 40, 30)));
        _level.SetPlayer("player.biped", new Vector3(-30, 0, 30));
        World world = _level.Start();
        Run(world, 120);
        Tell(world, "(vehicle_load_magic ship \"pilot\" (ai_actors pilots))");
        Tell(world, "(vehicle_load_magic ship \"passenger\" (ai_actors troops))");
        return (world, _level.FindHandle(world, "ship"));
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    private static bool Ask(World world, string script)
    {
        Engine.Core.Scripting.ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsBoolean;
    }

    /// <summary>Runs until the pilots have nothing left to do, and returns how long that took.</summary>
    private static int RunUntilDone(World world, int limit)
    {
        for (int i = 0; i < limit; i++)
        {
            world.Update();
            if (!Ask(world, "(cs_running pilots)"))
            {
                return i;
            }
        }

        return limit;
    }

    [Fact]
    public void APilotGivenPlaces_FliesByOneAndToTheNext_AndStopsThereFacingAsItsFlagDoes()
    {
        (World world, DatumHandle ship) = StartADrop();
        Assert.Equal(4, world.Evaluate("(list_count (vehicle_riders ship))").Value.AsInteger);
        Assert.False(Ask(world, "(cs_running pilots)"));
        Tell(world, "(cs_fly_by pilots way 6)");
        Tell(world, "(cs_fly_to pilots zone 0)");
        Assert.True(Ask(world, "(cs_running pilots)"));

        // It passes the first place without stopping, on its way up and out.
        float nearest = float.MaxValue;
        float speedThere = 0;
        for (int i = 0; i < 1200 && world.Actors.Get(world.Vehicles.FindDriver(ship)).OrderCount == 2; i++)
        {
            world.Update();
            float away = Vector3.Distance(Place(world, ship), new Vector3(0, 25, -40));
            (nearest, speedThere) = away < nearest ? (away, world.Vehicles.Get(ship).Velocity.Length()) : (nearest, speedThere);
        }

        Assert.True(nearest <= 6 && speedThere > 5, $"It came within {nearest} m of the first place, going {speedThere} m/s.");
        Assert.Equal(1, world.Vehicles.Get(ship).IsHovering);

        // And comes to rest at the second, turned to face the way the flag does: a quarter turn to the left.
        int ticks = RunUntilDone(world, 2400);
        Assert.InRange(ticks, 60, 2399);
        Assert.True(Vector3.Distance(Place(world, ship), new Vector3(30, RestHeight + 0.15f, -30)) <= 1, $"The ship is at {Place(world, ship)}.");
        Assert.True(world.Vehicles.Get(ship).Velocity.Length() < 1);
        Vector3 nose = Vector3.Transform(-Vector3.UnitZ, world.Objects.Get(ship).Rotation);
        Assert.True(nose.X < -0.99f, $"Its nose points along {nose}.");
        Assert.False(Ask(world, "(cs_aborted pilots)"));

        // With nothing more to do it stays where it is.
        Vector3 held = Place(world, ship);
        Run(world, 300);
        Assert.True(Vector3.Distance(held, Place(world, ship)) < 0.3f);
    }

    [Fact]
    public void ADrop_LandsOpensLetsItsTroopsOutBehindIt_ShutsAndLeaves()
    {
        (World world, DatumHandle ship) = StartADrop();
        Tell(world, "(cs_fly_to pilots zone 0)");
        Assert.InRange(RunUntilDone(world, 2400), 60, 2399);
        Tell(world, "(unit_open ship)");
        Run(world, 90);
        Assert.Equal(3, world.Evaluate("(vehicle_unload ship \"passenger\")").Value.AsInteger);
        Run(world, 30);

        // Each is on the ground behind the ship, where its seat says, and not in the bay. The ship faces negative X, so behind is positive X.
        Vector3 middle = Place(world, ship);
        for (int i = 0; i < 3; i++)
        {
            DatumHandle trooper = world.Evaluate($"(list_get (ai_actors troops) {i})").Value.AsHandle;
            Vector3 place = world.Objects.Get(trooper).Position;
            Assert.False(world.Bipeds.Get(trooper).IsSeated);
            Assert.True(place.X - middle.X > 6 && place.Y < HalfHeight + 0.2f, $"A trooper is at {place}, and the ship at {middle}.");
        }

        // Its pilot stayed, shuts up and flies away.
        Assert.Equal(1, world.Evaluate("(list_count (vehicle_riders ship))").Value.AsInteger);
        Tell(world, "(unit_close ship)");
        Tell(world, "(cs_fly_to pilots away 5)");
        RunUntilDone(world, 2400);
        Assert.True(Place(world, ship).Y > 35 && world.Vehicles.Get(ship).Hatch == 0);
    }

    [Fact]
    public void AnOrder_EndsAsAborted_WhenItsPilotIsNoLongerFlyingAnything()
    {
        (World world, DatumHandle ship) = StartADrop();
        Tell(world, "(cs_fly_to pilots zone 0)");
        Tell(world, "(cs_fly_to pilots away 0)");
        Run(world, 120);
        Assert.True(Ask(world, "(cs_running pilots)"));

        // Out of its seat, it has nothing to fly. Both orders go, and the script is told why.
        Assert.True(world.Vehicles.Exit(world.Vehicles.FindDriver(ship)));
        Run(world, 2);
        Assert.False(Ask(world, "(cs_running pilots)"));
        Assert.True(Ask(world, "(cs_aborted pilots)"));

        // Taking orders away by hand ends them as replaced, which is not the same thing.
        Tell(world, "(vehicle_load_magic ship \"pilot\" (ai_actors pilots))");
        Tell(world, "(cs_fly_to pilots zone 0)");
        Assert.False(Ask(world, "(cs_aborted pilots)"));
        Tell(world, "(cs_stop pilots)");
        Assert.False(Ask(world, "(cs_running pilots)") || Ask(world, "(cs_aborted pilots)"));
    }

    [Fact]
    public void ADropInProgress_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        (World world, _) = StartADrop();
        Tell(world, "(cs_fly_by pilots way 6)");
        Tell(world, "(cs_fly_to pilots zone 0)");
        Run(world, 200);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 600);
        ulong after = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Run(world, 600);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 60));
    }

    // ---- Its gun ----

    /// <summary>Writes a ship with a gun under its nose, worked from a seat inside that does not go round with it, and people who can see.</summary>
    private void WriteGunship()
    {
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 5 }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("eyes.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 80, "central_vision_angle": 360, "max_vision_angle": 360,
              "peripheral_vision_angle": 360, "hearing_distance": 60, "combat_perception_time": 0.1, "guard_perception_time": 0.1,
              "non_combat_perception_time": 0.1, "idle_facing_range": 0
            }
            """);
        _level.Write("gunner.actor_variant", """
            {
              "tag": "actor_variant", "version": 1, "actor_definition": "eyes.actor", "unit": "friend.biped",
              "maximum_firing_distance": 80, "burst_duration": [2, 2], "burst_separation": [0.2, 0.2], "first_burst_delay_time": [0.1, 0.1]
            }
            """);
        _level.Write("lookout.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "eyes.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("gun.weapon", """
            {
              "tag": "weapon", "version": 1, "projectile": "slug.projectile", "size": [0.2, 0.2, 1.4], "error_angle": [0, 0],
              "magazine": 0, "spare_ammo": 0, "shots_per_second": 10, "actor_firing_parameters": "gunner.actor_variant"
            }
            """);
        _level.Write("target.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100000, "shield": 0 }""");
        _level.Write("gunship.vehicle", Ship.Replace("\"seats\": [", """
            "weapons": [{ "weapon": "gun.weapon", "position": [0, -1, -5.5] }],
              "seats": [
                {
                  "label": "gunner", "type": "gunner", "position": [1.5, 0.3, -3.5], "flags": ["fixed_in_place"],
                  "yaw_rate": 180, "pitch_rate": 120, "pitch_range": [-70, 10], "yaw_minimum": -110, "yaw_maximum": 110
                },
            """, StringComparison.Ordinal));
        _level.Write("turret.vehicle", Ship.Replace("\"seats\": [", """
            "weapons": [{ "weapon": "gun.weapon", "position": [0, -1, -5.5] }],
              "seats": [{ "label": "gunner", "type": "gunner", "position": [1.5, 0.3, -3.5], "yaw_rate": 180 },
            """, StringComparison.Ordinal));
    }

    private static WeaponData Mounted(World world, DatumHandle ship) =>
        world.State.Weapons.Get(world.Objects.Get(world.Vehicles.Get(ship).Weapon).Details);

    [Fact]
    public void AGunnerWhoSitsInside_StaysPut_WhileTheGunTurnsUnderTheNose()
    {
        WriteGunship();
        _level.Place("vehicles", "gunship.vehicle", new Vector3(0, RestHeight + 0.2f, 0), "ship");
        _level.Place("vehicles", "turret.vehicle", new Vector3(30, RestHeight + 0.2f, 0), "other");
        _level.SetPlayer("player.biped", new Vector3(5, 0, -3));
        World world = _level.Start();
        DatumHandle ship = _level.FindHandle(world, "ship");
        DatumHandle other = _level.FindHandle(world, "other");
        Run(world, 120);
        int seat = ((VehicleTag)world.Objects.GetDefinition(ship)).FindSeat(VehicleSeatType.Gunner);
        Assert.True(world.Vehicles.Enter(world.Player.Biped, ship, seat));
        Vector3 before = world.Vehicles.FindSeat(ship, seat).Position;

        // The gun follows the gunner's eyes round to the left. The seat is where it was.
        Run(world, 90, yaw: 1);
        Assert.InRange(world.Vehicles.Get(ship).WeaponYaw, 0.95f, 1.05f);
        Assert.True(Vector3.Distance(before, world.Vehicles.FindSeat(ship, seat).Position) < 0.05f);

        // It stops at the end of its travel, 110 degrees round, and fires from under the nose.
        Run(world, 90, yaw: 3, buttons: PlayerButtons.Fire);
        Assert.InRange(world.Vehicles.Get(ship).WeaponYaw, 1.9f, 1.93f);
        Assert.True(Mounted(world, ship).NextShot > 0);
        Vector3 gun = world.Objects.Get(world.Vehicles.Get(ship).Weapon).Position - Place(world, ship);
        Assert.True(Vector3.Distance(gun, new Vector3(0, -1, -5.5f)) < 0.1f, $"The gun is at {gun} from the ship's middle.");

        // A gunner's seat without the flag goes round with its gun, as a turret's does.
        world.Vehicles.Exit(world.Player.Biped);
        Run(world, 5);
        Assert.True(world.Vehicles.Enter(world.Player.Biped, other, seat));
        before = world.Vehicles.FindSeat(other, seat).Position;
        Run(world, 90, yaw: 1);
        Assert.True(Vector3.Distance(before, world.Vehicles.FindSeat(other, seat).Position) > 1);
    }

    [Fact]
    public void AnActorAtTheGun_ShootsDownFromAShipInTheAir()
    {
        WriteGunship();
        _level.Place("vehicles", "gunship.vehicle", new Vector3(0, RestHeight + 0.2f, 0), "ship");
        _level.Place("bipeds", "target.biped", new Vector3(0, HalfHeight, -22), "target");
        _level.AddSquad("crew", "one", "gunner.actor_variant", [(new Vector3(-8, HalfHeight, 4), 0f)]);
        _level.SetPlayer("player.biped", new Vector3(-5, 0, -3));
        World world = _level.Start();
        DatumHandle ship = _level.FindHandle(world, "ship");
        Run(world, 120);
        Assert.True(world.Vehicles.Enter(world.Player.Biped, ship, 1));
        Tell(world, "(vehicle_load_magic ship \"gunner\" (ai_actors crew))");
        Assert.False(world.Vehicles.FindRider(ship, VehicleSeatType.Gunner).IsNone);

        // Up to a height where the target is well below the nose, and held there.
        Run(world, 200, buttons: PlayerButtons.Jump);
        Assert.True(Place(world, ship).Y > 8, $"The ship is at {Place(world, ship)}.");
        float health = world.Bipeds.Get(_level.FindHandle(world, "target")).Health;
        Run(world, 300);
        Assert.True(world.Bipeds.Get(_level.FindHandle(world, "target")).Health < health, "The gunner never hit its target.");
        Assert.True(world.Vehicles.Get(ship).WeaponPitch < -0.2f, $"The gun points {world.Vehicles.Get(ship).WeaponPitch} radians up.");
    }

    // ---- Keeping clear, and giving up ----

    [Fact]
    public void APilot_GoesRoundAnotherShipInItsWay()
    {
        // Another ship stands on the straight line from where this one starts to where it is told to go.
        _level.Place("vehicles", "ship.vehicle", new Vector3(15, RestHeight + 0.2f, -15), "parked");
        (World world, DatumHandle ship) = StartADrop();
        DatumHandle parked = _level.FindHandle(world, "parked");
        Vector3 stood = Place(world, parked);
        Tell(world, "(cs_fly_to pilots zone 0)");
        float nearest = float.MaxValue;
        int ticks = 0;
        for (; ticks < 2400 && Ask(world, "(cs_running pilots)"); ticks++)
        {
            world.Update();
            nearest = Math.Min(nearest, Vector3.Distance(Place(world, ship), Place(world, parked)));
        }

        Assert.InRange(ticks, 60, 2399);
        Assert.True(Vector3.Distance(Place(world, ship), new Vector3(30, RestHeight + 0.15f, -30)) <= 1, $"The ship is at {Place(world, ship)}.");

        // The ships are 6 m wide and 3 high. It never came near enough to touch, and the other was not shoved.
        Assert.True(nearest > 7, $"It came within {nearest} m of the other ship.");
        Assert.True(Vector3.Distance(stood, Place(world, parked)) < 0.2f);
    }

    [Fact]
    public void AHit_EndsAPilotsOrders_OnlyIfAScriptHasSaidSo()
    {
        (World world, DatumHandle ship) = StartADrop();
        Tell(world, "(cs_fly_to pilots zone 0)");
        Run(world, 120);

        // To begin with a hit changes nothing.
        world.Vehicles.Hurt(ship, new DamageHit { Amount = 5 });
        Run(world, 5);
        Assert.True(Ask(world, "(cs_running pilots)"));

        // Nor does that old hit count once a script says hits matter. The next one does: every order goes.
        Tell(world, "(cs_abort_on_damage pilots true)");
        Tell(world, "(cs_fly_to pilots away 0)");
        Run(world, 5);
        Assert.True(Ask(world, "(cs_running pilots)"));
        world.Vehicles.Hurt(ship, new DamageHit { Amount = 5 });
        Run(world, 2);
        Assert.False(Ask(world, "(cs_running pilots)"));
        Assert.True(Ask(world, "(cs_aborted pilots)"));

        // Its pilot keeps the ship, and holds it where it is.
        Run(world, 120);
        Vector3 held = Place(world, ship);
        Run(world, 240);
        Assert.False(world.Vehicles.FindDriver(ship).IsNone);
        Assert.True(world.Vehicles.Get(ship).Velocity.Length() < 0.5f && Vector3.Distance(held, Place(world, ship)) < 0.5f, $"The ship went from {held} to {Place(world, ship)}.");
        Assert.True(Vector3.Distance(held, new Vector3(30, RestHeight, -30)) > 3, $"The ship is at {held}.");

        // It takes new orders, and the hit that ended the old ones does not end these.
        Tell(world, "(cs_fly_to pilots zone 0)");
        Run(world, 60);
        Assert.True(Ask(world, "(cs_running pilots)"));
        Assert.False(Ask(world, "(cs_aborted pilots)"));
        Tell(world, "(cs_abort_on_damage pilots false)");
        world.Vehicles.Hurt(ship, new DamageHit { Amount = 5 });
        Run(world, 5);
        Assert.True(Ask(world, "(cs_running pilots)"));
    }

    [Fact]
    public void FindingSomeoneToFight_EndsAPilotsOrders_OnlyIfAScriptHasSaidSo()
    {
        WriteGunship();
        _level.Place("vehicles", "ship.vehicle", new Vector3(0, RestHeight + 0.2f, 0), "ship");
        _level.Place("bipeds", "target.biped", new Vector3(12, HalfHeight, -12), "target");
        _level.AddSquad("pilots", "one", "lookout.actor_variant", [(new Vector3(-8, HalfHeight, -3), 0f)]);
        _level.AddElement("cutscene_flags", ("name", "away"), ("position", new Vector3(30, 40, 30)));
        _level.SetPlayer("player.biped", new Vector3(-30, 0, 30));
        World world = _level.Start();
        Run(world, 120);
        Tell(world, "(vehicle_load_magic ship \"pilot\" (ai_actors pilots))");
        Tell(world, "(cs_fly_to pilots away 0)");
        Run(world, 120);
        Assert.True(Ask(world, "(cs_running pilots)"));

        Tell(world, "(cs_abort_on_alert pilots true)");
        Run(world, 2);
        Assert.False(Ask(world, "(cs_running pilots)"));
        Assert.True(Ask(world, "(cs_aborted pilots)"));
    }

    [Fact]
    public void AGunnerFiringFromAShipUnderOrders_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        WriteGunship();
        _level.Place("vehicles", "gunship.vehicle", new Vector3(0, RestHeight + 0.2f, 0), "ship");
        _level.Place("vehicles", "ship.vehicle", new Vector3(12, RestHeight + 0.2f, -14), "parked");
        _level.Place("bipeds", "target.biped", new Vector3(0, HalfHeight, -22), "target");
        _level.AddSquad("crew", "one", "gunner.actor_variant", [(new Vector3(-8, HalfHeight, 4), 0f)]);
        _level.AddSquad("pilots", "one", "soldier.actor_variant", [(new Vector3(-8, HalfHeight, -3), 0f)]);
        _level.AddElement("cutscene_flags", ("name", "up"), ("position", new Vector3(0, 12, -4)));
        _level.AddElement("cutscene_flags", ("name", "zone"), ("position", new Vector3(30, 12, -30)));
        _level.SetPlayer("player.biped", new Vector3(-30, 0, 30));
        World world = _level.Start();
        Run(world, 120);
        Tell(world, "(vehicle_load_magic ship \"pilot\" (ai_actors pilots))");
        Tell(world, "(vehicle_load_magic ship \"gunner\" (ai_actors crew))");
        Tell(world, "(cs_abort_on_damage pilots true)");
        Tell(world, "(cs_fly_by pilots up 3)");
        Tell(world, "(cs_fly_to pilots zone 0)");
        Run(world, 200);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 400);
        ulong after = world.Checksum();
        Assert.True(Mounted(world, _level.FindHandle(world, "ship")).NextShot > 0);
        Assert.True(world.TryRestore(snapshot));
        Run(world, 400);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 120));
    }
}
