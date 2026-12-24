using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Objects;
using Engine.Core.Simulation;

namespace Tests;

/// <summary>
/// Choosing who the player is: taking over whoever they walk into, as Halo's
/// <c>cheat_bump_possession</c> does, and the editor putting them in control of the
/// biped or vehicle that is selected. The level is a floor, the player and a ship.
/// </summary>
public sealed class PossessionTests : IDisposable
{
    private const float HalfHeight = 0.95f;

    private readonly TestLevel _level = new();
    private readonly StringWriter _said = new();

    public PossessionTests()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");
        _level.Write("ship.vehicle", DropshipTests.Ship);
        _level.AddFloor();
        _level.SetPlayer("player.biped", Vector3.Zero);
    }

    public void Dispose() => _level.Dispose();

    private static PlayerInput Walk(float right = 0, float forward = 0) => PlayerInput.From(new Vector2(right, forward), 0, 0, PlayerButtons.None);

    private static void Run(World world, int ticks, PlayerInput input)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    /// <summary>Starts the level with everyone settled on the floor.</summary>
    private World Start(bool isBumping)
    {
        World world = _level.Start();
        Run(world, 30, Walk());
        if (isBumping)
        {
            world.Evaluate("(cheat_bump_possession true)");
        }

        return world;
    }

    // ---- Walking into someone ----

    [Fact]
    public void WalkingIntoSomeone_TakesThemOver_OnlyWhileItIsTurnedOn()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(0, HalfHeight, -3), "ahead");

        // Turned off, as it is when a level starts, they are only in the way.
        World world = Start(isBumping: false);
        DatumHandle first = world.Player.Biped;
        Assert.False(world.Player.IsBumpPossessionOn);
        Run(world, 120, Walk(forward: 1));
        Assert.Equal(first, world.Player.Biped);

        // Turned on, the player becomes them, and their old body stops where it was left.
        world = Start(isBumping: true);
        first = world.Player.Biped;
        DatumHandle ahead = _level.FindHandle(world, "ahead");
        Assert.True(world.Player.IsBumpPossessionOn);
        Run(world, 120, Walk(forward: 1));
        Assert.Equal(ahead, world.Player.Biped);
        Vector3 left = world.Objects.Get(first).Position;
        Run(world, 60, Walk(forward: 1));
        Assert.True(Vector3.Distance(left, world.Objects.Get(first).Position) < 0.05f);
        Assert.True(world.Objects.Get(ahead).Position.Z < -6, $"The one taken over only got to {world.Objects.Get(ahead).Position}.");

        // Turning it off again leaves the player as whoever they are now.
        world.Evaluate("(cheat_bump_possession false)");
        Assert.False(world.Player.IsBumpPossessionOn);
        Assert.Equal(ahead, world.Player.Biped);
    }

    [Fact]
    public void StandingBesideSomeone_TakesNobody_UntilThePlayerPushesTheirWay()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(0.8f, HalfHeight, 0), "beside");
        World world = Start(isBumping: true);
        DatumHandle first = world.Player.Biped;

        // Standing still, and walking past, are not walking into them.
        Run(world, 30, Walk());
        Assert.Equal(first, world.Player.Biped);
        Run(world, 2, Walk(forward: 1));
        Assert.Equal(first, world.Player.Biped);

        // Backing away from them is not either.
        Run(world, 2, Walk(right: -1));
        Assert.Equal(first, world.Player.Biped);

        Run(world, 30, Walk(right: 1));
        Assert.Equal(_level.FindHandle(world, "beside"), world.Player.Biped);
    }

    [Fact]
    public void ARowOfPeople_IsTakenOneAtATime_WithAPauseBetween()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(0, HalfHeight, -0.8f), "second");
        _level.Place("bipeds", "friend.biped", new Vector3(0, HalfHeight, -1.6f), "third");
        World world = Start(isBumping: true);
        Run(world, 2, Walk(forward: 1));
        Assert.Equal(_level.FindHandle(world, "second"), world.Player.Biped);
        Run(world, 10, Walk(forward: 1));
        Assert.Equal(_level.FindHandle(world, "second"), world.Player.Biped);
        Run(world, 40, Walk(forward: 1));
        Assert.Equal(_level.FindHandle(world, "third"), world.Player.Biped);
    }

    [Fact]
    public void WhetherItIsOn_IsKeptInASnapshot_AndCostsNoMemory()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(0, HalfHeight, -3), "ahead");
        World world = Start(isBumping: true);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 120, Walk(forward: 1));
        ulong after = world.Checksum();
        world.Evaluate("(cheat_bump_possession false)");

        Assert.True(world.TryRestore(snapshot));
        Assert.True(world.Player.IsBumpPossessionOn);
        Run(world, 120, Walk(forward: 1));
        Assert.Equal(after, world.Checksum());
        Assert.Equal(_level.FindHandle(world, "ahead"), world.Player.Biped);

        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 120, Walk(forward: 1)));
    }

    // ---- Choosing in the editor ----

    /// <summary>Opens the level for editing, running, with nobody at the controls yet.</summary>
    private LevelEditor OpenEditor() =>
        new(_level.Document, new Engine.Core.Scripting.TextScriptOutput(_said)) { IsRunning = true };

    [Fact]
    public void ASelectedVehicle_IsTakenFromItsDriversSeat_OrByWhoeverIsDrivingIt()
    {
        _level.Place("vehicles", "ship.vehicle", new Vector3(10, 2.25f, 0), "ship");
        _level.Place("bipeds", "friend.biped", new Vector3(-4, HalfHeight, 0), "extra");
        LevelEditor editor = OpenEditor();
        World world = editor.World;
        DatumHandle own = world.Player.Biped;
        DatumHandle ship = editor.FindLive(new PlacedObject("vehicles", 0));
        DatumHandle extra = editor.FindLive(new PlacedObject("bipeds", 0));
        Assert.Equal("as the player", editor.DescribeWhoIsPlayed());

        // With nobody driving, the player's own biped is put straight in the driver's seat.
        editor.Selection = new PlacedObject("vehicles", 0);
        Assert.Equal("in the driver's seat of 'ship'", editor.DescribeWhoIsPlayed());
        Assert.Null(editor.Possess(Vector3.Zero, Quaternion.Identity));
        Assert.Equal(own, world.Player.Biped);
        Assert.Equal(own, world.Vehicles.FindDriver(ship));

        // Someone else is chosen by selecting them.
        editor.Selection = new PlacedObject("bipeds", 0);
        Assert.Equal("as 'extra'", editor.DescribeWhoIsPlayed());
        Assert.Null(editor.Possess(Vector3.Zero, Quaternion.Identity));
        Assert.Equal(extra, world.Player.Biped);
        Assert.Equal("as 'extra', who you were", editor.DescribeWhoIsPlayed());

        // A vehicle that has a driver is taken by its driver, and nobody is moved.
        editor.Selection = new PlacedObject("vehicles", 0);
        Assert.Equal("as the driver of 'ship'", editor.DescribeWhoIsPlayed());
        Assert.Null(editor.Possess(Vector3.Zero, Quaternion.Identity));
        Assert.Equal(own, world.Player.Biped);
        Assert.False(world.Bipeds.Get(extra).IsSeated);

        // From the driver's seat, what is recorded is the ship.
        Assert.Null(editor.StartRecording());
        editor.Update(1 / 60f, () => Walk());
        Assert.Null(editor.StopRecording("hop", out _));
        Assert.Equal("ship", ((Engine.Core.Tags.ScenarioTag)editor.Document.Slot.Tag).Recordings[0].UnitName);
    }

    [Fact]
    public void AVehicleWithNoPlayerInTheLevel_GetsOneMadeForItsSeat()
    {
        _level.Set("player", _level.Field("player").MakeReference(null));
        _level.Place("vehicles", "ship.vehicle", new Vector3(10, 2.25f, 0), "ship");
        LevelEditor editor = OpenEditor();
        editor.Selection = new PlacedObject("vehicles", 0);
        Assert.Contains("choose the level's player", editor.Possess(Vector3.Zero, Quaternion.Identity));

        _level.SetPlayer("player.biped", Vector3.Zero);
        editor = OpenEditor();
        editor.World.Objects.Destroy(editor.World.Player.Biped);
        editor.Selection = new PlacedObject("vehicles", 0);
        Assert.Null(editor.Possess(new Vector3(3, 1, 3), Quaternion.Identity));
        Assert.False(editor.World.Player.Biped.IsNone);
        Assert.Equal(editor.World.Player.Biped, editor.World.Vehicles.FindDriver(editor.FindLive(new PlacedObject("vehicles", 0))));
    }

    [Fact]
    public void LookingAtSomeone_TakesThemOver_WithoutLeavingTheLevel()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(0, HalfHeight, -6), "ahead");
        _level.Place("vehicles", "ship.vehicle", new Vector3(14, 2.25f, 0), "ship");
        LevelEditor editor = OpenEditor();
        World world = editor.World;
        DatumHandle own = world.Player.Biped;
        DatumHandle ahead = editor.FindLive(new PlacedObject("bipeds", 0));
        var eye = new Vector3(0, 1.7f, 0);

        // Looking at nothing, or at the floor, takes nobody.
        Assert.Contains("Nobody", editor.PossessSeen(eye, Vector3.UnitZ, out _));
        Assert.Contains("Nobody", editor.PossessSeen(eye, -Vector3.UnitY, out _));
        Assert.Equal(own, world.Player.Biped);

        Assert.Null(editor.PossessSeen(eye, -Vector3.UnitZ, out string who));
        Assert.Equal("'ahead'", who);
        Assert.Equal(ahead, world.Player.Biped);

        // Their own body is not in the way of what is behind it: from the new one, back at the old.
        Assert.Null(editor.PossessSeen(new Vector3(0, 1.7f, -6), Vector3.UnitZ, out who));
        Assert.Equal("an unnamed one", who);
        Assert.Equal(own, world.Player.Biped);

        // A vehicle is taken as it is with Tab: through its driver's seat.
        Assert.Null(editor.PossessSeen(eye, Vector3.UnitX, out who));
        Assert.Equal("the driver of 'ship'", who);
        Assert.Equal(own, world.Vehicles.FindDriver(editor.FindLive(new PlacedObject("vehicles", 0))));

        // A take is of one unit.
        Assert.Null(editor.StartRecording());
        Assert.Contains("one unit", editor.PossessSeen(new Vector3(14, 3, 0), -Vector3.UnitX, out _));
    }

    [Fact]
    public void TheCamera_GoesBehindThePlayer_ThenStaysPutAndWatches_AndChangesNothingInTheLevel()
    {
        World world = Start(isBumping: false);
        var clock = new Engine.Core.Rendering.WorldClock(world);
        var view = new Engine.Core.Rendering.PlayerView(clock);
        Assert.True(view.Enter());
        ulong before = world.Checksum();
        Assert.False(view.IsSeenFromOutside);
        Vector3 eye = view.FindEye();
        Assert.True(Matrix4x4.Invert(view.FindViewMatrix(), out Matrix4x4 first));
        Assert.True(Vector3.Distance(first.Translation, eye) < 0.001f);

        // Third person: behind and a little above, since they face along -Z.
        view.CycleCamera();
        Assert.Equal(Engine.Core.Rendering.PlayerCamera.ThirdPerson, view.Camera);
        Assert.True(view.IsSeenFromOutside);
        Assert.True(Matrix4x4.Invert(view.FindViewMatrix(), out Matrix4x4 third));
        Assert.True(third.Translation.Z > eye.Z + 3 && third.Translation.Y > eye.Y, $"The third-person camera was at {third.Translation}.");

        // Watching: where that camera was, however far the player then walks.
        view.CycleCamera();
        Assert.Equal(Engine.Core.Rendering.PlayerCamera.Watching, view.Camera);
        Run(world, 120, Walk(forward: 1));
        clock.Jump();
        Assert.True(view.FindEye().Z < eye.Z - 4);
        Assert.True(Matrix4x4.Invert(view.FindViewMatrix(), out Matrix4x4 watching));
        Assert.True(Vector3.Distance(watching.Translation, third.Translation) < 0.001f);
        Vector3 looking = Vector3.Normalize(Vector3.TransformNormal(-Vector3.UnitZ, watching));
        Assert.True(Vector3.Dot(looking, Vector3.Normalize(view.FindEye() - watching.Translation)) > 0.99f);

        view.CycleCamera();
        Assert.Equal(Engine.Core.Rendering.PlayerCamera.FirstPerson, view.Camera);

        // None of it is the level's business: the same walk with no camera at all ends the same.
        World plain = Start(isBumping: false);
        Assert.Equal(before, plain.Checksum());
        Run(plain, 120, Walk(forward: 1));
        Assert.Equal(plain.Checksum(), world.Checksum());
    }

    [Fact]
    public void WalkingIntoPeople_StaysOnThroughAReset_AndIsOffWhileATakeIsRecorded()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(0, HalfHeight, -0.8f), "ahead");
        LevelEditor editor = OpenEditor();
        Assert.Null(editor.Possess(Vector3.Zero, Quaternion.Identity));
        editor.World.Player.SetBumpPossession(true);
        editor.Reset();
        Assert.True(editor.World.Player.IsBumpPossessionOn);

        // A take is of one unit, so walking into someone during it changes nothing.
        DatumHandle own = editor.World.Player.Biped;
        Assert.Null(editor.StartRecording());
        Assert.False(editor.World.Player.IsBumpPossessionOn);
        for (int i = 0; i < 30; i++)
        {
            editor.Update(1 / 60f, () => Walk(forward: 1));
        }

        Assert.Equal(own, editor.World.Player.Biped);
        editor.DiscardRecording();
        Assert.True(editor.World.Player.IsBumpPossessionOn);

        Assert.Null(editor.StartRecording());
        editor.Update(1 / 60f, () => Walk());
        Assert.Null(editor.StopRecording("still", out _));
        Assert.True(editor.World.Player.IsBumpPossessionOn);
    }
}
