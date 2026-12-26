using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// Getting onto crates on purpose: being sent to a place on one, getting down again,
/// and going over one that stands beside a ledge. The walkable area knows nothing of
/// crates, so all of it is worked out from where the crates are lying.
/// </summary>
public sealed class CrateTopTests : IDisposable
{
    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public CrateTopTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("climbs.animation_graph", """
            {
              "tag": "animation_graph", "version": 1,
              "animations": [{ "name": "idle" }, { "name": "mount" }, { "name": "hoist crouch" }, { "name": "hoist stand" }],
              "units": [{ "label": "stand", "weapons": [{ "label": "unarmed", "animations": [{ "action": "idle", "animation": 0 },
                { "action": "mount", "animation": 1 }, { "action": "hoist_crouch", "animation": 2 }, { "action": "hoist_stand", "animation": 3 }] }] }]
            }
            """);
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1, "animation_graph": "climbs.animation_graph" }""");
        _level.Write("ledge.scenery", """{ "tag": "scenery", "version": 1, "size": [8, 1.9, 8] }""");
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Writes an actor that never jumps onto a crate for being in its way, with the flags given, and places one.</summary>
    private void AddActor(string flags, Vector3 feet)
    {
        _level.Write("climber.actor", $$"""
            {
              "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0,
              "obstacle_leap_max_size": "tiny", "flags": [{{flags}}]
            }
            """);
        _level.Write("climber.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "climber.actor", "unit": "trooper.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Place("actors", "climber.actor_variant", feet + new Vector3(0, 0.97f, 0), "walker");
    }

    /// <summary>Writes a crate too heavy to shove, with a marker in its middle if one is named, and places it standing on the floor.</summary>
    private void AddCrate(Vector3 size, Vector3 at, string marker = "")
    {
        string markers = marker.Length == 0 ? "" : $$"""{ "name": "{{marker}}", "node": -1, "position": [0, 0, 0] }""";
        _level.Write("box.model", $$"""{ "tag": "model", "version": 1, "markers": [{{markers}}] }""");
        _level.Write("box.crate", $$"""{ "tag": "crate", "version": 1, "model": "box.model", "size": [{{size.X}}, {{size.Y}}, {{size.Z}}], "mass": 90000 }""");
        _level.Place("crates", "box.crate", at with { Y = size.Y / 2 }, "box");
    }

    private World Start()
    {
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        return world;
    }

    private Vector3 Feet(World world) => _level.Find(world, "walker").Position - new Vector3(0, 0.95f, 0);

    /// <summary>Lets someone walk until they stop.</summary>
    /// <returns>How it ended, how high their feet got, and the last clip that was laid over them, counted from 1, or 0.</returns>
    private (WalkState State, float Highest, int Clip) Walk(World world, int limit = 1500)
    {
        DatumHandle walker = _level.FindHandle(world, "walker");
        (float highest, int clip) = (0, 0);
        int start = world.Tick;
        do
        {
            world.Update();
            highest = Math.Max(highest, Feet(world).Y);
            clip = Math.Max(clip, world.Bipeds.Get(walker).Overlay);
        }
        while (world.Navigation.Get(walker).State == WalkState.Walking && world.Tick < start + limit);

        _report.WriteLine($"{world.Navigation.Get(walker).State} at {Feet(world)} after {world.Tick - start} ticks, got {highest:F2} m up, clip {clip}");
        return (world.Navigation.Get(walker).State, highest, clip);
    }

    private void AssertOnTheCrate(World world, Vector3 place, float height)
    {
        Vector3 feet = Feet(world);
        Assert.True(MathF.Abs(feet.Y - height) < 0.1f, $"Its feet are at {feet.Y} m, and the crate's top is at {height}.");
        Assert.True(Vector3.Distance(feet with { Y = 0 }, place with { Y = 0 }) < 0.45f, $"It is at {feet}, and was sent to {place}.");
    }

    [Fact]
    public void SentToAPlaceOnACrate_SomeoneJumpsUpOntoIt_AndStopsThere()
    {
        _level.AddFloor();
        AddCrate(new Vector3(2, 1, 2), Vector3.Zero);
        _level.Place("bipeds", "trooper.biped", new Vector3(-6, 0.97f, 0.5f), "walker");
        World world = Start();
        DatumHandle walker = _level.FindHandle(world, "walker");
        Vector3 box = _level.Find(world, "box").Position;

        // Asked for where its middle would be, standing there, it is given the top itself.
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(0.3f, 1.9f, -0.2f)));
        Assert.Equal(1, world.At(world.Navigation.Get(walker).Goal).Y, 0.01f);
        Assert.Equal(WalkState.Arrived, Walk(world).State);
        AssertOnTheCrate(world, new Vector3(0.3f, 1, -0.2f), 1);
        Assert.True(Vector3.Distance(box, _level.Find(world, "box").Position) < 0.05f, "The crate should not have moved.");

        // And across the top, it walks straight.
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(-0.5f, 1, 0.5f)));
        (WalkState state, float highest, _) = Walk(world);
        Assert.Equal(WalkState.Arrived, state);
        AssertOnTheCrate(world, new Vector3(-0.5f, 1, 0.5f), 1);
        Assert.True(highest < 1.1f, $"It jumped to {highest} m on the way across.");
    }

    [Fact]
    public void FromTheTopOfACrate_SomeoneGetsDown_AndGoesOn()
    {
        _level.AddFloor();
        AddCrate(new Vector3(2, 1, 2), Vector3.Zero);
        _level.Place("bipeds", "trooper.biped", new Vector3(-6, 0.97f, 0), "walker");
        World world = Start();
        DatumHandle walker = _level.FindHandle(world, "walker");
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(0, 1, 0)));
        Assert.Equal(WalkState.Arrived, Walk(world).State);
        AssertOnTheCrate(world, new Vector3(0, 1, 0), 1);

        Assert.True(world.Navigation.WalkTo(walker, new Vector3(7, 0, 3)));
        Assert.Equal(WalkState.Arrived, Walk(world).State);
        Assert.True(Vector3.Distance(Feet(world), new Vector3(7, 0, 3)) < 0.5f, $"It is at {Feet(world)}.");
    }

    [Fact]
    public void AnActorThatNeverJumpsOntoCrates_IsSentToTheGroundBesideIt()
    {
        _level.AddFloor();
        AddCrate(new Vector3(2, 1, 2), Vector3.Zero, "hint_mount_crouch");
        AddActor("", new Vector3(-6, 0, 0));
        World world = Start();
        DatumHandle walker = _level.FindHandle(world, "walker");
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(0, 1.9f, 0)));
        Assert.Equal(0, world.At(world.Navigation.Get(walker).Goal).Y, 0.05f);
        Assert.True(Walk(world).Highest < 0.3f);
    }

    [Theory]
    [InlineData("mount_crouch", 1, 2)]
    [InlineData("hoist_crouch", 1.35f, 3)]
    [InlineData("hoist_stand", 1.9f, 4)]
    public void AnActorThatMountsOrHoists_GetsUpThatWay_AtACrateMarkedForIt(string kind, float height, int clip)
    {
        _level.AddFloor();
        AddCrate(new Vector3(2, height, 2), Vector3.Zero, $"hint_{kind}");
        AddActor($"\"{kind}\"", new Vector3(-6, 0, 0));
        World world = Start();
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "walker"), new Vector3(0, height, 0)));
        (WalkState state, _, int played) = Walk(world);
        Assert.Equal(WalkState.Arrived, state);
        AssertOnTheCrate(world, new Vector3(0, height, 0), height);
        Assert.Equal(clip, played);
    }

    [Theory]
    [InlineData("mount_crouch", "hint_hoist_stand", 1)]
    [InlineData("hoist_stand", "hint_hoist_stand", 1.35f)]
    [InlineData("hoist_crouch", "", 1.35f)]
    public void WithoutTheMarker_OrAtTheWrongHeight_ItStaysOnTheGround(string kind, string marker, float height)
    {
        _level.AddFloor();
        AddCrate(new Vector3(2, height, 2), Vector3.Zero, marker);
        AddActor($"\"{kind}\"", new Vector3(-6, 0, 0));
        World world = Start();
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "walker"), new Vector3(0, height, 0)));
        Assert.True(Walk(world).Highest < 0.3f);
    }

    [Fact]
    public void ACrateBesideALedge_IsAWayUpOntoTheLedge()
    {
        // A ledge too high to jump onto, with a crate half its height standing against it.
        _level.AddFloor();
        _level.Place("scenery", "ledge.scenery", new Vector3(7, 0.95f, 0));
        AddCrate(new Vector3(1.5f, 1, 1.5f), new Vector3(2.25f, 0, 0));
        _level.Place("bipeds", "trooper.biped", new Vector3(-6, 0.97f, 0), "walker");
        World world = Start();
        DatumHandle walker = _level.FindHandle(world, "walker");
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(7, 1.9f, 2)));
        Assert.Equal(1.9f, world.At(world.Navigation.Get(walker).Goal).Y, 0.1f);
        Assert.Equal(WalkState.Arrived, Walk(world).State);
        Assert.True(Vector3.Distance(Feet(world), new Vector3(7, 1.9f, 2)) < 0.5f, $"It is at {Feet(world)}.");

        // And it is a way back down, though here walking off the ledge would do as well.
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(-6, 0, 0)));
        Assert.Equal(WalkState.Arrived, Walk(world).State);
        Assert.True(Vector3.Distance(Feet(world), new Vector3(-6, 0, 0)) < 0.5f, $"It is at {Feet(world)}.");
    }

    [Fact]
    public void WithNoCrateBesideIt_TheLedgeIsNotReached()
    {
        _level.AddFloor();
        _level.Place("scenery", "ledge.scenery", new Vector3(7, 0.95f, 0));
        AddCrate(new Vector3(1.5f, 1, 1.5f), new Vector3(-2, 0, 5));
        _level.Place("bipeds", "trooper.biped", new Vector3(-6, 0.97f, 0), "walker");
        World world = Start();
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "walker"), new Vector3(7, 1.9f, 2)));
        (WalkState state, float highest, _) = Walk(world);
        Assert.Equal(WalkState.GaveUp, state);
        Assert.True(highest < 0.3f, $"Its feet got {highest} m up.");
    }

    [Fact]
    public void ACrateThatHasBeenTippedOntoItsCorner_IsNotSomewhereToStand()
    {
        _level.AddFloor();
        _level.Write("box.crate", """{ "tag": "crate", "version": 1, "size": [2, 1, 2], "mass": 90000 }""");
        _level.Place("crates", "box.crate", new Vector3(0, 1.2f, 0), "box", new Vector3(0, 0, 35));
        _level.Place("bipeds", "trooper.biped", new Vector3(-6, 0.97f, 0), "walker");
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        DatumHandle walker = _level.FindHandle(world, "walker");

        // Still falling, and leaning: the place asked for is the ground under it.
        world.Update();
        Assert.True(world.Navigation.TryFindGoal(walker, new Vector3(0, 1.5f, 0), out Vector3 goal));
        Assert.Equal(0, goal.Y, 0.05f);
    }
}
