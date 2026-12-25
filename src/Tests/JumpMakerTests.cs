using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// Working out where a level's jumps go from its shape, so that nobody has to place
/// the obvious ones by hand.
/// </summary>
public sealed class JumpMakerTests : IDisposable
{
    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public JumpMakerTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1 }""");
        _level.AddFloor();
        _level.Place("bipeds", "trooper.biped", new Vector3(-12, 0.97f, 0), "walker");
    }

    public void Dispose() => _level.Dispose();

    private TagBlock<JumpHint> Jumps => ((ScenarioTag)_level.Document.Slot.Tag).JumpHints;

    private void Report()
    {
        foreach (JumpHint jump in Jumps)
        {
            _report.WriteLine($"{jump.Start} -> {jump.End}{(jump.IsGenerated ? "" : " (by hand)")}");
        }
    }

    /// <summary>A platform 8 m square with its top at a height, in the middle of the floor.</summary>
    private void AddPlatform(float height) =>
        _level.Write("island.scenery", $$"""{ "tag": "scenery", "version": 1, "size": [8, {{height}}, 8] }""");

    private WalkState WalkTo(World world, Vector3 place, int limit = 900)
    {
        DatumHandle walker = _level.FindHandle(world, "walker");
        if (!world.Navigation.WalkTo(walker, place))
        {
            return WalkState.None;
        }

        for (int i = 0; i < limit && world.Navigation.Get(walker).State == WalkState.Walking; i++)
        {
            world.Update();
        }

        _report.WriteLine($"{world.Navigation.Get(walker).State} at {world.Objects.Get(walker).Position}");
        return world.Navigation.Get(walker).State;
    }

    [Fact]
    public void APlatformLowEnoughToJumpOnto_GetsJumps_AndWithThemATrooperGetsUp()
    {
        AddPlatform(1);
        _level.Place("scenery", "island.scenery", new Vector3(0, 0.5f, 0));

        // Without any, there is no way up.
        Assert.Empty(_level.GeneratePathfinding());
        World before = _level.Start();
        Assert.NotEqual(WalkState.Arrived, WalkTo(before, new Vector3(0, 1, 0), 300));

        int count = _level.GenerateJumps();
        Report();
        Assert.InRange(count, 4, 16);
        Assert.All(Jumps, jump => Assert.True(jump.IsGenerated));

        // Every one joins the floor and the top, a meter apart in height.
        Assert.All(Jumps, jump => Assert.Equal(1, MathF.Abs(jump.Start.Y - jump.End.Y), 0.15f));
        World world = _level.Start();
        Assert.Equal(WalkState.Arrived, WalkTo(world, new Vector3(0, 1, 0)));
        Assert.True(world.Objects.Get(_level.FindHandle(world, "walker")).Position.Y > 1.5f);
    }

    [Fact]
    public void APlatformTooHighToJumpOnto_ButSafeToDropFrom_GetsJumpsThatOnlyGoDown()
    {
        AddPlatform(2.5f);
        _level.Place("scenery", "island.scenery", new Vector3(0, 1.25f, 0));
        _level.Place("bipeds", "trooper.biped", new Vector3(0, 3.47f, 0), "above");
        int count = _level.GenerateJumps();
        Report();
        Assert.InRange(count, 4, 16);

        // Each starts on top. The bake works out that nobody can jump back.
        Assert.All(Jumps, jump => Assert.True(jump.Start.Y > 2 && jump.End.Y < 0.5f, $"{jump.Start} -> {jump.End}"));
        World world = _level.Start();
        Assert.All(world.Navigation.Mesh!.FindJumps(), jump => Assert.True(jump.IsOneWay));
        DatumHandle above = _level.FindHandle(world, "above");
        Assert.True(world.Navigation.WalkTo(above, new Vector3(-12, 0, 3)));
        for (int i = 0; i < 900 && world.Navigation.Get(above).State == WalkState.Walking; i++)
        {
            world.Update();
        }

        Assert.Equal(WalkState.Arrived, world.Navigation.Get(above).State);
    }

    [Fact]
    public void APlatformTooHighToDropFromSafely_GetsNone()
    {
        AddPlatform(7);
        _level.Place("scenery", "island.scenery", new Vector3(0, 3.5f, 0));
        Assert.Equal(0, _level.GenerateJumps());
    }

    [Fact]
    public void ALowWallAcrossTheWay_CanBeJumped_ButNotOneWithSomethingSolidAboveIt()
    {
        // A wall half a meter tall and too thin to stand on, 40 m long: a long walk round, and a short hop over.
        _level.Write("kerb.scenery", """{ "tag": "scenery", "version": 1, "size": [0.4, 0.5, 40] }""");
        _level.Write("lid.scenery", """{ "tag": "scenery", "version": 1, "size": [3, 6, 40] }""");
        _level.Place("scenery", "kerb.scenery", new Vector3(0, 0.25f, 0));
        int open = _level.GenerateJumps();
        Report();
        Assert.InRange(open, 6, 20);
        Assert.All(Jumps, jump => Assert.True(jump.Start.X * jump.End.X < 0, "Each jump should cross the wall."));

        // With a block over it from knee height up, too tall to drop from, there is nowhere to jump.
        _level.Place("scenery", "lid.scenery", new Vector3(0, 3.7f, 0));
        Assert.Equal(0, _level.GenerateJumps());
        Assert.Empty(Jumps);
    }

    [Fact]
    public void WhereItIsHardlyFurtherToWalk_ThereIsNoJump()
    {
        // The same low wall, but only 3 m long: walking round the end is no trouble.
        _level.Write("stub.scenery", """{ "tag": "scenery", "version": 1, "size": [0.4, 0.5, 3] }""");
        _level.Place("scenery", "stub.scenery", new Vector3(0, 0.25f, 0));
        int count = _level.GenerateJumps();
        Report();
        Assert.Equal(0, count);
    }

    [Fact]
    public void JumpsPlacedByHand_AreKept_AndTheGeneratedOnesAreReplaced_NotAddedTo()
    {
        AddPlatform(1);
        _level.Place("scenery", "island.scenery", new Vector3(0, 0.5f, 0));
        _level.AddJump(new Vector3(-5, 0, 0), new Vector3(-3.5f, 1, 0));
        int first = _level.GenerateJumps();
        Report();
        Assert.Equal(first + 1, Jumps.Count);
        Assert.False(Jumps[0].IsGenerated);
        Assert.Equal(new Vector3(-5, 0, 0), Jumps[0].Start);

        // None was made on top of the one placed by hand.
        Assert.DoesNotContain(Jumps.Skip(1), jump => Vector3.Distance(jump.Start, Jumps[0].Start) < 2.5f && Vector3.Distance(jump.End, Jumps[0].End) < 2.5f);

        // Again gives the same ones, and no more.
        Vector3[] starts = [.. Jumps.Select(jump => jump.Start)];
        Assert.Equal(first, _level.GenerateJumps());
        Assert.Equal(starts, Jumps.Select(jump => jump.Start));
    }
}
