using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Vehicles: resting on their mass points, being driven, seats, and being turned
/// back over. The level is a floor, a buggy on four wheels and a player beside it.
/// </summary>
public sealed class VehicleTests : IDisposable
{
    /// <summary>How high the buggy's middle sits when it is at rest: its wheels' middles are 0.45 below it, and they rest 0.55 above the ground.</summary>
    private const float RestHeight = 1.0f;

    private const string Buggy = """
        {
          "tag": "vehicle", "version": 1, "size": [2.2, 1.1, 4.2], "mass": 1400,
          "mass_points": [
            { "name": "front left", "flags": ["powered", "front_turning"], "position": [-1, -0.45, -1.45], "radius": 0.4 },
            { "name": "front right", "flags": ["powered", "front_turning"], "position": [1, -0.45, -1.45], "radius": 0.4 },
            { "name": "rear left", "flags": ["powered", "rear_turning"], "position": [-1, -0.45, 1.45], "radius": 0.4 },
            { "name": "rear right", "flags": ["powered", "rear_turning"], "position": [1, -0.45, 1.45], "radius": 0.4 },
            { "name": "roof front", "position": [0, 0.75, -1], "radius": 0.3, "relative_mass": 0.2, "friction_type": "point", "friction_parallel_scale": 0.6, "friction_perpendicular_scale": 0.6 },
            { "name": "roof back", "position": [0, 0.75, 1], "radius": 0.3, "relative_mass": 0.2, "friction_type": "point", "friction_parallel_scale": 0.6, "friction_perpendicular_scale": 0.6 }],
          "seats": [
            { "label": "driver", "type": "driver", "position": [-0.5, 0.5, 0.2] },
            { "label": "passenger", "type": "passenger", "position": [0.5, 0.5, 0.2] }]
        }
        """;

    private readonly TestLevel _level = new();

    public VehicleTests()
    {
        _level.Write("buggy.vehicle", Buggy);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>
    /// Starts a level with the buggy facing along negative Z, and the player beside its
    /// driver's seat. The floor is a hundred meters square, so it starts near one
    /// edge to have room to drive.
    /// </summary>
    private (World World, DatumHandle Buggy) Start(Vector3? at = null)
    {
        Vector3 place = at ?? new Vector3(30, 0, 40);
        _level.Place("vehicles", "buggy.vehicle", place + new Vector3(0, RestHeight + 0.2f, 0), "buggy");
        _level.SetPlayer("player.biped", place + new Vector3(-2.2f, 0, 0.2f));
        World world = _level.Start();
        return (world, _level.FindHandle(world, "buggy"));
    }

    private static PlayerInput Input(float forward = 0, float yaw = 0, PlayerButtons buttons = PlayerButtons.None) =>
        PlayerInput.From(new Vector2(0, forward), yaw, 0, buttons);

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    /// <summary>Lets everything settle, then has the player get into the seat they are standing by.</summary>
    private static void GetIn(World world)
    {
        Run(world, 60);
        Run(world, 1, Input(buttons: PlayerButtons.PickUp));
        Run(world, 1);
    }

    private static Vector3 Up(World world, DatumHandle vehicle) => Vector3.Transform(Vector3.UnitY, world.Objects.Get(vehicle).Rotation);

    private static float Heading(World world, DatumHandle vehicle)
    {
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, world.Objects.Get(vehicle).Rotation);
        return MathF.Atan2(-forward.X, -forward.Z);
    }

    // ---- Resting ----

    [Fact]
    public void AVehicle_SettlesOnItsSprings_AndStaysPut()
    {
        (World world, DatumHandle buggy) = Start();
        Run(world, 240);
        ObjectData body = world.Objects.Get(buggy);
        VehicleData data = world.Vehicles.Get(buggy);
        Assert.Equal(4, data.Grounded);
        Assert.InRange(body.Position.Y, RestHeight - 0.03f, RestHeight + 0.03f);
        Assert.True(data.Velocity.Length() < 0.02f && data.Spin.Length() < 0.02f, $"It was still moving at {data.Velocity} and turning at {data.Spin}.");
        Assert.True(new Vector2(body.Position.X - 30, body.Position.Z - 40).Length() < 0.05f);
        Assert.True(Up(world, buggy).Y > 0.999f);

        // And it is still there a while later.
        Vector3 place = body.Position;
        Run(world, 600);
        Assert.True(Vector3.Distance(place, world.Objects.Get(buggy).Position) < 0.01f);
    }

    // ---- Seats ----

    [Fact]
    public void ThePlayer_GetsInAndOut_WithTheButton()
    {
        (World world, DatumHandle buggy) = Start();
        Run(world, 60);
        DatumHandle player = world.Player.Biped;
        Assert.Equal((buggy, 1), (world.Hud.ActionVehicle, world.Hud.ActionSeat));
        Run(world, 1, Input(buttons: PlayerButtons.PickUp));
        BipedData rider = world.Bipeds.Get(player);
        Assert.Equal((buggy, 1), (rider.Vehicle, rider.Seat));
        Assert.Equal(player, world.Vehicles.FindDriver(buggy));

        // They go where the seat goes, and the button now gets them out.
        Run(world, 5);
        Assert.Equal(world.Vehicles.FindSeat(buggy, 0).Position, world.Objects.Get(player).Position);
        Assert.Equal((buggy, HudData.GetOut), (world.Hud.ActionVehicle, world.Hud.ActionSeat));
        Run(world, 1, Input(buttons: PlayerButtons.PickUp));
        Assert.False(world.Bipeds.Get(player).IsSeated);
        Assert.True(world.Vehicles.FindDriver(buggy).IsNone);

        // Out on the driver's side, standing on the ground.
        Run(world, 40);
        Vector3 place = world.Objects.Get(player).Position;
        Assert.True(place.X < 30 - 1.3f, $"They got out at {place}.");
        Assert.InRange(place.Y, 0.9f, 1.05f);
        Assert.Equal(1, world.Bipeds.Get(player).IsOnGround);
    }

    // ---- Driving ----

    [Fact]
    public void TheDriver_GoesForwards_UpToTopSpeed_AndStopsWhenTheyBrake()
    {
        (World world, DatumHandle buggy) = Start();
        GetIn(world);
        Run(world, 60, Input(forward: 1));
        float early = world.Vehicles.Get(buggy).Velocity.Length();
        Assert.InRange(early, 5, 10);
        Run(world, 120, Input(forward: 1));
        Vector3 speed = world.Vehicles.Get(buggy).Velocity;
        Assert.InRange(speed.Length(), 13.5f, 15.2f);
        Assert.True(speed.Z < -13 && MathF.Abs(speed.X) < 0.5f, $"It was going {speed}.");
        Assert.True(Up(world, buggy).Y > 0.99f);

        // Letting go, it rolls on and slows. Braking stops it far sooner.
        Run(world, 60);
        float coasting = world.Vehicles.Get(buggy).Velocity.Length();
        Assert.InRange(coasting, 8, 12);
        Run(world, 80, Input(buttons: PlayerButtons.Jump));
        Assert.True(world.Vehicles.Get(buggy).Velocity.Length() < 0.3f);
    }

    [Fact]
    public void ItSteersTowardsWhereTheDriverLooks()
    {
        (World world, DatumHandle buggy) = Start();
        GetIn(world);

        // Looking to the left while going forwards brings it round to the left.
        Run(world, 240, Input(forward: 1, yaw: MathF.PI / 2));
        Assert.InRange(Heading(world, buggy), MathF.PI / 2 - 0.25f, MathF.PI / 2 + 0.25f);
        Assert.True(world.Vehicles.Get(buggy).Velocity.X < -6);
        Assert.True(Up(world, buggy).Y > 0.95f);

        // Backwards, at its slower top speed.
        Run(world, 200, Input(buttons: PlayerButtons.Jump, yaw: MathF.PI / 2));
        Run(world, 300, Input(forward: -1, yaw: MathF.PI / 2));
        Assert.InRange(world.Vehicles.Get(buggy).Velocity.Length(), 5, 6.3f);
    }

    [Fact]
    public void AWall_StopsIt()
    {
        // Twenty meters ahead, right across its way.
        _level.Place("scenery", "wall.scenery", new Vector3(30, 15, 20), "wall", new Vector3(90, 0, 0));
        (World world, DatumHandle buggy) = Start();
        GetIn(world);
        Run(world, 300, Input(forward: 1));
        ObjectData body = world.Objects.Get(buggy);
        Assert.InRange(body.Position.Z, 22, 24);
        Assert.True(world.Vehicles.Get(buggy).Velocity.Length() < 1.5f, $"It was going {world.Vehicles.Get(buggy).Velocity}.");
        Assert.True(Up(world, buggy).Y > 0.9f);

        // It can back away from it.
        Run(world, 120, Input(forward: -1));
        Assert.True(world.Objects.Get(buggy).Position.Z > 26);
    }

    [Fact]
    public void AShot_IsStoppedByIt_AndSoIsSomeoneOnFoot()
    {
        (World world, DatumHandle buggy) = Start();
        Run(world, 60);
        Vector3 place = world.Objects.Get(buggy).Position;
        Assert.Equal(buggy, RayCaster.Cast(world, place + new Vector3(8, 0, 0), -Vector3.UnitX, 20, RayTarget.Solid)?.Handle);
        Assert.Null(RayCaster.Cast(world, place + new Vector3(8, 0, 0), -Vector3.UnitX, 20, RayTarget.Scenery));

        // The player walks at it from the side and gets no further than its side.
        Run(world, 180, PlayerInput.From(new Vector2(0, 1), -MathF.PI / 2, 0, PlayerButtons.None));
        Assert.True(world.Objects.Get(world.Player.Biped).Position.X < place.X - 1.2f);
        Assert.True(Vector3.Distance(place, world.Objects.Get(buggy).Position) < 0.05f);
    }

    // ---- Riders ----

    [Fact]
    public void ThereIsASeatForAPassenger_AndTheDriversIsOfferedFirst()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(32.4f, 0.97f, 40.2f), "friend");
        (World world, DatumHandle buggy) = Start(new Vector3(30, 0, 40));
        Run(world, 60);
        DatumHandle friend = _level.FindHandle(world, "friend");

        // The friend stands by the passenger's seat, and is nearer to it than to the driver's.
        Assert.Equal(1, world.Vehicles.FindSeatInReach(friend, out DatumHandle found));
        Assert.Equal(buggy, found);
        Assert.True(world.Vehicles.Enter(friend, buggy, 1));
        Assert.False(world.Vehicles.Enter(world.Player.Biped, buggy, 1));
        Assert.True(world.Vehicles.FindDriver(buggy).IsNone);

        // With a driver, the passenger goes along.
        GetIn(world);
        Run(world, 120, Input(forward: 1));
        Assert.True(world.Objects.Get(buggy).Position.Z < 34);
        Assert.Equal(world.Vehicles.FindSeat(buggy, 1).Position, world.Objects.Get(friend).Position);
        Assert.True(world.Bipeds.Get(friend).Velocity.Length() > 5);

        // Killed in their seat, they fall out of it, and the seat is free again.
        world.Bipeds.Kill(friend);
        Run(world, 2, Input(forward: 1));
        Assert.True(world.Vehicles.Get(buggy).Riders[1].IsNone);
        Assert.Equal(world.Player.Biped, world.Vehicles.FindDriver(buggy));
    }

    [Fact]
    public void WhenAVehicleIsRemoved_ItsRidersAreLeftStanding()
    {
        (World world, DatumHandle buggy) = Start();
        GetIn(world);
        DatumHandle player = world.Player.Biped;
        Assert.Null(world.Evaluate("(object_destroy buggy)").Error);
        Assert.False(world.Bipeds.Get(player).IsSeated);
        Run(world, 60);
        Assert.Equal(1, world.Bipeds.Get(player).IsOnGround);
        Assert.Equal((DatumHandle.None, 0), (world.Hud.ActionVehicle, world.Hud.ActionSeat));
    }

    [Fact]
    public void OnItsRoof_ItThrowsItsRidersOut_AndCanBeTurnedBackOver()
    {
        (World world, DatumHandle buggy) = Start();
        GetIn(world);
        DatumHandle player = world.Player.Biped;
        Assert.False(world.Vehicles.CanBeRighted(buggy));
        world.Objects.SetTransform(buggy, new Vector3(30, 2.2f, 40), Quaternion.CreateFromYawPitchRoll(0, 0, MathF.PI));
        Run(world, 2);
        Assert.False(world.Bipeds.Get(player).IsSeated);

        // It comes to rest on its roof, and nobody can get in.
        Run(world, 200);
        Assert.True(Up(world, buggy).Y < -0.9f);
        Assert.True(world.Vehicles.Get(buggy).Velocity.Length() < 0.1f);
        Assert.Equal(-1, world.Vehicles.FindSeatInReach(player, out _));
        Assert.True(world.Vehicles.CanBeRighted(buggy));

        // The button turns it back over, for whoever is standing by it.
        world.Objects.SetTransform(player, world.Objects.Get(buggy).Position + new Vector3(-2.6f, 0.4f, 0), Quaternion.Identity);
        Run(world, 30);
        Assert.Equal((buggy, HudData.TurnOver), (world.Hud.ActionVehicle, world.Hud.ActionSeat));
        Run(world, 1, Input(buttons: PlayerButtons.PickUp));
        Run(world, 240);
        Assert.True(Up(world, buggy).Y > 0.98f, $"Its up was {Up(world, buggy)}.");
        Assert.Equal(4, world.Vehicles.Get(buggy).Grounded);
        Assert.InRange(world.Objects.Get(buggy).Position.Y, RestHeight - 0.05f, RestHeight + 0.05f);
    }

    // ---- The laws ----

    [Fact]
    public void ADrive_GoesTheSameWayFromASnapshot()
    {
        (World world, DatumHandle buggy) = Start();
        GetIn(world);
        PlayerInput Drive(int tick) => Input(forward: tick % 200 < 150 ? 1 : -0.5f, yaw: tick * 0.012f, tick % 97 < 8 ? PlayerButtons.Jump : PlayerButtons.None);
        for (int i = 0; i < 150; i++)
        {
            world.Update(Drive(i));
        }

        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        for (int i = 150; i < 500; i++)
        {
            world.Update(Drive(i));
        }

        ulong after = world.Checksum();
        Vector3 place = world.Objects.Get(buggy).Position;
        Assert.True(world.TryRestore(snapshot));
        for (int i = 150; i < 500; i++)
        {
            world.Update(Drive(i));
        }

        Assert.Equal(after, world.Checksum());
        Assert.Equal(place, world.Objects.Get(buggy).Position);
        Assert.True(Vector3.Distance(place, new Vector3(30, RestHeight, 40)) > 5);
    }

    [Fact]
    public void Driving_DoesNotAllocate()
    {
        (World world, DatumHandle _) = Start(new Vector3(0, 0, 0));
        GetIn(world);
        int step = 0;
        SteadyState.AssertNoAllocation(() =>
        {
            // Round in a circle, so that it never reaches the edge of the floor.
            for (int i = 0; i < 120; i++)
            {
                step++;
                world.Update(Input(forward: 0.7f, yaw: step * 0.02f, step % 150 < 6 ? PlayerButtons.Jump : PlayerButtons.None));
            }
        });
        Assert.True(world.Bipeds.Get(world.Player.Biped).IsSeated);
    }

    [Fact]
    public void AVehicleThatCannotBeDriven_IsWorthAWarning()
    {
        _level.Write("hulk.vehicle", """{ "tag": "vehicle", "version": 1 }""");
        _level.Write("cart.vehicle", """
            { "tag": "vehicle", "version": 1, "mass_points": [{ "name": "skid" }], "seats": [{ "label": "bench" }] }
            """);
        Assert.Equal(["mass_points", "seats"], ((VehicleTag)_level.FindTag("hulk.vehicle").Tag).FindWarnings().Select(warning => warning.Field));
        Assert.Equal(["mass_points", "seats"], ((VehicleTag)_level.FindTag("cart.vehicle").Tag).FindWarnings().Select(warning => warning.Field));
        Assert.Empty(((VehicleTag)_level.FindTag("buggy.vehicle").Tag).FindWarnings());
    }
}
