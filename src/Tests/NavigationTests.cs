using System.Diagnostics;
using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>Working out where characters can walk, finding the way, and walking it.</summary>
public sealed class NavigationTests : IDisposable
{
    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public NavigationTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1 }""");
        _level.Write("block.scenery", """{ "tag": "scenery", "version": 1, "size": [4, 1.2, 4] }""");
        _level.Write("tall.scenery", """{ "tag": "scenery", "version": 1, "size": [4, 3, 4] }""");
        _level.Write("ramp.scenery", """{ "tag": "scenery", "version": 1, "size": [3, 0.3, 8] }""");
        _level.Write("step.scenery", """{ "tag": "scenery", "version": 1, "size": [3, 0.3, 0.8] }""");
        _level.Write("island.scenery", """{ "tag": "scenery", "version": 1, "size": [8, 1, 8] }""");
        _level.Write("ball.scenery", """{ "tag": "scenery", "version": 1, "shape": "sphere", "size": [3, 3, 3] }""");
        _level.Write("pillar.scenery", """{ "tag": "scenery", "version": 1, "shape": "capsule", "size": [1, 4, 1] }""");
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Places a trooper with its feet at a point.</summary>
    private void AddTrooper(Vector3 feet, string name = "walker") =>
        _level.Place("bipeds", "trooper.biped", feet + new Vector3(0, 0.97f, 0), name);

    private Vector3 Feet(World world, string name = "walker") =>
        _level.Find(world, name).Position - new Vector3(0, 0.95f, 0);

    private WalkState State(World world, string name = "walker") =>
        world.Navigation.Get(_level.FindHandle(world, name)).State;

    private int WalkUntilDone(World world, int limit, string name = "walker")
    {
        int start = world.Tick;
        do
        {
            world.Update();
        }
        while (State(world, name) == WalkState.Walking && world.Tick < start + limit);

        _report.WriteLine($"{name}: {State(world, name)} at {Feet(world, name)} after {world.Tick - start} ticks");
        return world.Tick - start;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, float reach = 0.5f) =>
        Assert.True(Vector3.Distance(expected, actual) < reach, $"Expected {expected}, but was at {actual}.");

    /// <summary>Sends one trooper across the level, and checks that it gets there.</summary>
    /// <returns>How many ticks it took.</returns>
    private int Go(Vector3 from, Vector3 to, int limit = 1200)
    {
        AddTrooper(from);
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "walker"), to));
        int ticks = WalkUntilDone(world, limit);
        Assert.Equal(WalkState.Arrived, State(world));
        AssertNear(to, Feet(world));
        return ticks;
    }

    // ---- Doors ----

    /// <summary>
    /// A wall along Z with a doorway in the middle and a door in it, which no script or
    /// biped has opened. The wall stops 11 meters either way, so there is a long way round.
    /// </summary>
    /// <param name="flags">What the door's tag says pathfinding should make of it.</param>
    private World StartAtDoor(string flags)
    {
        _level.Write("door.device_machine", $$"""
            { "tag": "device_machine", "version": 1, "size": [2.4, 2.6, 0.2], "position_transition_time": 0.5, "machine_flags": [{{flags}}] }
            """);
        _level.AddFloor();
        _level.Place("scenery", "wall.scenery", new Vector3(0, 1.5f, -6.4f));
        _level.Place("scenery", "wall.scenery", new Vector3(0, 1.5f, 6.4f));
        int index = _level.Place("machines", "door.device_machine", new Vector3(0, 1.3f, 0), "gate", new Vector3(90, 0, 0));
        Engine.Core.Tags.TagField machines = _level.Field("machines");
        var block = (Engine.Core.Tags.ITagBlock)machines.Get(_level.FindTag("level.scenario").Tag);
        _level.Set("machines", Engine.Core.Tags.Editing.TagEdits.Replace(
            block, index, Engine.Core.Tags.Editing.TagEdits.Set(machines.Element!, block[index], "flags", MachinePlacementFlags.DoesNotOperateAutomatically)));
        AddTrooper(new Vector3(-4, 0, 0));
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        return world;
    }

    /// <summary>Sends the trooper to the far side of the wall, straight across from where it starts.</summary>
    private int CrossTheWall(World world, int limit = 900)
    {
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "walker"), new Vector3(4, 0, 0)));
        return WalkUntilDone(world, limit);
    }

    [Fact]
    public void AShutDoorThatIsAnObstacle_IsGoneRound_AndWalkedThroughOnceItIsOpen()
    {
        World world = StartAtDoor("\"pathfinding_obstacle\", \"but_not_when_open\"");
        int round = CrossTheWall(world);
        Assert.Equal(WalkState.Arrived, State(world));
        AssertNear(new Vector3(4, 0, 0), Feet(world));
        Assert.Equal(0, world.Devices.Get(_level.FindHandle(world, "gate")).Position);

        // Open, it is the short way back.
        Assert.Null(world.Evaluate("(device_set_position gate 1)").Error);
        for (int i = 0; i < 40; i++)
        {
            world.Update();
        }

        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "walker"), new Vector3(-4, 0, 0)));
        int through = WalkUntilDone(world, 900);
        Assert.Equal(WalkState.Arrived, State(world));
        AssertNear(new Vector3(-4, 0, 0), Feet(world));
        Assert.True(through < 200 && round > through * 2, $"round {round}, through {through}");
    }

    [Fact]
    public void ADoorThatIsAlwaysAnObstacle_IsGoneRoundEvenWhenOpen()
    {
        World world = StartAtDoor("\"pathfinding_obstacle\"");
        Assert.Null(world.Evaluate("(device_set_position_immediate gate 1)").Error);
        int round = CrossTheWall(world);
        Assert.Equal(WalkState.Arrived, State(world));
        Assert.True(round > 250, $"round {round}");
    }

    [Fact]
    public void ADoorThatIsNotAnObstacle_IsWalkedInto_AsBefore()
    {
        // Pathfinding takes no notice of it, which is right for a door that opens for whoever comes. This one never does.
        World world = StartAtDoor("");
        CrossTheWall(world, 400);
        Assert.True(Feet(world).X < 0, $"{Feet(world)}");
        Assert.InRange(MathF.Abs(Feet(world).Z), 0, 1.5f);
    }

    [Fact]
    public void WhoeverIsStandingInADoorway_CanStillPlanAWayOut()
    {
        World world = StartAtDoor("\"pathfinding_obstacle\", \"but_not_when_open\"");
        Assert.Null(world.Evaluate("(device_set_position_immediate gate 1)").Error);
        Assert.Null(world.Evaluate("(object_set_position walker 0 1 0)").Error);
        for (int i = 0; i < 30; i++)
        {
            world.Update();
        }

        // The door tries to shut and waits for them. To pathfinding it is shut, and they are inside it.
        Assert.Null(world.Evaluate("(device_set_position_immediate gate 0)").Error);
        int ticks = CrossTheWall(world);
        Assert.Equal(WalkState.Arrived, State(world));
        Assert.True(ticks < 150, $"{ticks}");
    }

    [Fact]
    public void Trooper_WalksStraight_AtFullSpeed()
    {
        _level.AddFloor();
        int ticks = Go(Vector3.Zero, new Vector3(11, 0, 0));
        Assert.InRange(ticks, 115, 150);
    }

    [Fact]
    public void Trooper_GoesAroundAWall()
    {
        _level.AddFloor();
        _level.Place("scenery", "wall.scenery", new Vector3(0, 10, 0));
        Go(new Vector3(-5, 0, 0), new Vector3(5, 0, 0));
    }

    [Fact]
    public void Trooper_ClimbsARamp()
    {
        _level.AddFloor();
        _level.Place("scenery", "tall.scenery", new Vector3(0, 1.5f, 0));
        _level.Place("scenery", "ramp.scenery", new Vector3(5.7f, 1.34f, 0), "", new Vector3(90, 22, 0));
        Go(new Vector3(-5, 0, 0), new Vector3(0, 3, 0));
    }

    [Fact]
    public void Trooper_ClimbsSteps()
    {
        _level.AddFloor();
        for (int i = 0; i < 4; i++)
        {
            _level.Place("scenery", "step.scenery", new Vector3(0, 0.15f + i * 0.3f, i * 0.8f));
        }

        _level.Place("scenery", "block.scenery", new Vector3(0, 0.6f, 4.8f));
        Go(new Vector3(5, 0, 5), new Vector3(0, 1.2f, 5));
    }

    /// <summary>At every angle, because catching on the edge of a ledge depends on exactly how they meet.</summary>
    [Fact]
    public void Troopers_JumpOntoBlocks_FromAnyAngle()
    {
        const int Count = 24;
        _level.AddFloor();
        for (int i = 0; i < Count; i++)
        {
            float yaw = i * 4;
            Quaternion turn = Angles.ToQuaternion(new Vector3(yaw, 0, 0));
            _level.Place("scenery", "block.scenery", Center(i) + new Vector3(0, 0.6f, 0), "", new Vector3(yaw, 0, 0));
            _level.AddJump(
                Center(i) + Vector3.Transform(new Vector3(2.8f, 0, 0), turn),
                Center(i) + Vector3.Transform(new Vector3(1.3f, 1.2f, 0), turn));
            AddTrooper(Center(i) + new Vector3(4, 0, 5), $"t{i}");
        }

        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        for (int i = 0; i < Count; i++)
        {
            Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, $"t{i}"), Center(i) + new Vector3(0, 1.2f, 0)));
        }

        for (int tick = 0; tick < 300; tick++)
        {
            world.Update();
        }

        for (int i = 0; i < Count; i++)
        {
            Assert.Equal(WalkState.Arrived, State(world, $"t{i}"));
            AssertNear(Center(i) + new Vector3(0, 1.2f, 0), Feet(world, $"t{i}"));
        }

        static Vector3 Center(int i) => new(i % 6 * 14 - 35, 0, i / 6 * 14 - 21);
    }

    [Fact]
    public void Trooper_JumpsAGap()
    {
        _level.Place("scenery", "island.scenery", new Vector3(0, -0.5f, 0));
        _level.Place("scenery", "island.scenery", new Vector3(11, -0.5f, 0));
        _level.AddJump(new Vector3(3.5f, 0, 0), new Vector3(7.5f, 0, 0));
        Go(new Vector3(-2, 0, 2), new Vector3(12, 0, -2));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(45)]
    public void TwoTroopers_MeetingAtAJump_BothGetAcross(int headStart)
    {
        // One on each island, each wanting to be where the other is. There is one jump between them.
        _level.Place("scenery", "island.scenery", new Vector3(0, -0.5f, 0));
        _level.Place("scenery", "island.scenery", new Vector3(11, -0.5f, 0));
        _level.AddJump(new Vector3(3.5f, 0, 0), new Vector3(7.5f, 0, 0));
        AddTrooper(new Vector3(1, 0, 0), "left");
        AddTrooper(new Vector3(10, 0, 0), "right");
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "left"), new Vector3(12, 0, 2)));
        for (int i = 0; i < headStart; i++)
        {
            world.Update();
        }

        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "right"), new Vector3(-2, 0, -2)));
        WalkUntilDone(world, 900, "left");
        WalkUntilDone(world, 900, "right");
        Assert.Equal((WalkState.Arrived, WalkState.Arrived), (State(world, "left"), State(world, "right")));
        AssertNear(new Vector3(12, 0, 2), Feet(world, "left"));
        AssertNear(new Vector3(-2, 0, -2), Feet(world, "right"));
    }

    [Fact]
    public void Trooper_DropsDown_ButOnlyTheWayItCan()
    {
        _level.AddFloor();
        _level.Place("scenery", "tall.scenery", new Vector3(0, 1.5f, 0));
        _level.AddJump(new Vector3(1.5f, 3, 0), new Vector3(3.5f, 0, 0));
        AddTrooper(new Vector3(0, 3, 0), "above");
        AddTrooper(new Vector3(6, 0, 0), "below");
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();

        // The jump works both ways where it can, but nobody can jump 3 meters up.
        Assert.True(Assert.Single(world.Navigation.Mesh!.FindJumps()).IsOneWay);
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "above"), new Vector3(8, 0, 4)));
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "below"), new Vector3(0, 3, 0)));
        WalkUntilDone(world, 600, "above");
        Assert.Equal(WalkState.Arrived, State(world, "above"));
        WalkUntilDone(world, 600, "below");
        Assert.Equal(WalkState.GaveUp, State(world, "below"));
        Assert.True(Vector3.Distance(Feet(world, "below"), Vector3.Zero) < 4, "It should still get as near as it can.");
    }

    [Fact]
    public void ImpossibleJumps_AreLeftOut_AndExplained()
    {
        _level.AddFloor();
        _level.Place("scenery", "tall.scenery", new Vector3(0, 1.5f, 0));
        _level.AddJump(new Vector3(3, 0, 0), new Vector3(1.3f, 3, 0), isOneWay: true);
        _level.AddJump(new Vector3(-20, 0, 0), new Vector3(-30, 0, 0));
        _level.AddJump(new Vector3(0, 1, 0), new Vector3(10, 0, 0));
        _level.AddJump(new Vector3(10, 0, 0), new Vector3(10, 8, 0));
        Assert.Equal(
            [
                "Jump 1 was left out, because it is too high or too far.",
                "Jump 2 was left out, because it is too high or too far.",
                "Jump 3 was left out, because it starts somewhere nobody can stand.",
                "Jump 4 was left out, because it ends somewhere nobody can stand.",
            ],
            _level.GeneratePathfinding());
        Assert.Empty(_level.Start().Navigation.Mesh!.FindJumps());
    }

    // ---- The navmesh itself ----

    [Fact]
    public void NobodyCanStandInsideThings_OrAgainstThem()
    {
        MakeYard(1);
        _level.GeneratePathfinding();
        World world = _level.Start();
        var finder = new PathFinder(world.Navigation.Mesh!);
        var random = new SimulationRandom(5);
        int found = 0;
        for (int i = 0; i < 20_000; i++)
        {
            var point = new Vector3(Roll(ref random, -48, 48), Roll(ref random, -1, 4), Roll(ref random, -48, 48));
            if (!finder.TryFindNearest(point, new Vector3(0.1f), out _, out Vector3 place))
            {
                continue;
            }

            found++;
            for (int side = 0; side < 8; side++)
            {
                (float sin, float cos) = MathF.SinCos(side * MathF.PI / 4);
                RayHit? hit = RayCaster.Cast(
                    world, place + new Vector3(0, 1, 0), new Vector3(cos, 0, sin), 0.1f, RayTarget.Scenery);
                Assert.True(hit is null, $"Something is in the way at {place}.");
            }

            RayHit? ground = RayCaster.Cast(world, place + new Vector3(0, 1, 0), -Vector3.UnitY, 1.35f, RayTarget.Scenery);
            Assert.True(ground is { Distance: > 0.8f }, $"The ground is not where it should be at {place}.");
        }

        Assert.True(found > 200, $"Only {found} places were checked.");
    }

    [Fact]
    public void Paths_NeverGoThroughThings_AndAgreeWithTheLibraryOnWhatCanBeReached()
    {
        MakeYard(1);
        _level.GeneratePathfinding();
        World world = _level.Start();
        var finder = new PathFinder(world.Navigation.Mesh!);
        var filter = new DotRecast.Detour.DtQueryDefaultFilter();
        var random = new SimulationRandom(6);
        var corners = new PathCorner[256];
        var pieces = new long[2048];
        int reached = 0;
        int jumps = 0;
        for (int i = 0; i < 3000; i++)
        {
            if (!TryPick(out long from, out Vector3 start) || !TryPick(out long to, out Vector3 goal))
            {
                continue;
            }

            FoundPath path = finder.Find(from, start, to, goal, corners);
            finder.FindPath(from, to, Navmesh.ToRecast(start), Navmesh.ToRecast(goal), filter, pieces, out int count, pieces.Length);
            Assert.Equal(pieces[count - 1] == to, path.End == PathEnd.Goal);
            reached += path.End == PathEnd.Goal ? 1 : 0;
            Vector3 last = start;
            bool isJump = false;
            foreach (PathCorner corner in corners[..path.CornerCount])
            {
                Vector3 leg = corner.Position - last;
                jumps += isJump ? 1 : 0;

                // On a slope, the middle of a leg is not where a straight line would put it.
                if (!isJump && MathF.Abs(leg.Y) < 0.05f && leg.Length() > 0.1f)
                {
                    RayHit? hit = RayCaster.Cast(
                        world, last + new Vector3(0, 0.8f, 0), Vector3.Normalize(leg), leg.Length(), RayTarget.Scenery, radius: 0.1f);
                    Assert.True(hit is null, $"The way from {last} to {corner.Position} goes through something at {hit?.Point}.");
                }

                (last, isJump) = (corner.Position, corner.IsJump);
            }

            if (path.End == PathEnd.Goal)
            {
                Assert.Equal(goal, last);
            }
        }

        _report.WriteLine($"{reached} paths found, with {jumps} jumps");
        Assert.True(reached > 1000 && jumps > 20);

        bool TryPick(out long piece, out Vector3 place) => finder.TryFindNearest(
            new Vector3(Roll(ref random, -45, 45), Roll(ref random, 0, 3), Roll(ref random, -45, 45)), new Vector3(1, 2, 1), out piece, out place);
    }

    [Fact]
    public void Searches_DoNotDependOnEarlierOnes()
    {
        MakeYard(3);
        _level.GeneratePathfinding();
        Navmesh mesh = _level.Start().Navigation.Mesh!;
        var used = new PathFinder(mesh);
        var random = new SimulationRandom(7);
        for (int i = 0; i < 300; i++)
        {
            var from = new Vector3(Roll(ref random, -45, 45), 0, Roll(ref random, -45, 45));
            var to = new Vector3(Roll(ref random, -45, 45), 0, Roll(ref random, -45, 45));
            Assert.Equal(Find(new PathFinder(mesh), from, to), Find(used, from, to));
        }

        static (FoundPath, string) Find(PathFinder finder, Vector3 from, Vector3 to)
        {
            var corners = new PathCorner[WalkCorners.Count];
            Assert.True(finder.TryFindNearest(from, new Vector3(5), out long start, out from));
            Assert.True(finder.TryFindNearest(to, new Vector3(5), out long end, out to));
            return (finder.Find(start, from, end, to, corners), string.Join(", ", corners));
        }
    }

    [Fact]
    public void Generating_GivesTheSameResultEveryTime()
    {
        MakeYard(4);
        _level.GeneratePathfinding();
        NavmeshTag first = _level.Start().Level.Scenario.Navmesh.Tag!;
        _level.GeneratePathfinding();
        NavmeshTag second = _level.Start().Level.Scenario.Navmesh.Tag!;
        Assert.NotSame(first, second);
        Assert.Equal(first.Data.Hash, second.Data.Hash);
        Assert.Equal(first.BakedFrom, second.BakedFrom);
    }

    [Fact]
    public void Navmesh_IsMadeForTheBiggestBiped()
    {
        _level.Write("giant.biped", """{ "tag": "biped", "version": 1, "height": 4, "radius": 1.2 }""");
        _level.Write("wide.scenery", """{ "tag": "scenery", "version": 1, "size": [40, 3, 1] }""");
        _level.AddFloor();

        // Two walls across the floor, with a gap that is 2 meters wide.
        _level.Place("scenery", "wide.scenery", new Vector3(-21, 1.5f, 0));
        _level.Place("scenery", "wide.scenery", new Vector3(21, 1.5f, 0));
        AddTrooper(new Vector3(0, 0, 5));
        Assert.Empty(_level.GeneratePathfinding());
        Assert.True(CanCross());

        // Actors count too, through whichever body they have.
        _level.Write("giant.actor", """{ "tag": "actor", "version": 1 }""");
        _level.Write("giant.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "giant.actor", "unit": "giant.biped" }""");
        _level.Place("actors", "giant.actor_variant", new Vector3(10, 2.1f, 10));
        Assert.Empty(_level.GeneratePathfinding());
        Assert.False(CanCross());

        bool CanCross()
        {
            var finder = new PathFinder(_level.Start().Navigation.Mesh!);
            Assert.True(finder.TryFindNearest(new Vector3(0, 0, 5), Vector3.One, out long from, out Vector3 start));
            Assert.True(finder.TryFindNearest(new Vector3(0, 0, -5), Vector3.One, out long to, out Vector3 goal));
            FoundPath path = finder.Find(from, start, to, goal, new PathCorner[64]);
            return path.End == PathEnd.Goal && path.Length < 12;
        }
    }

    [Fact]
    public void ChangingTheLevel_WarnsThatPathfindingIsOutOfDate()
    {
        _level.AddFloor();
        _level.GeneratePathfinding();
        Assert.Empty(TagValidator.Validate(_level.Document.Slot));

        // Crates are not part of it. Scenery is.
        _level.Place("crates", "box.crate", new Vector3(3, 1, 0));
        Assert.Empty(TagValidator.Validate(_level.Document.Slot));
        _level.Place("scenery", "block.scenery", new Vector3(0, 0.6f, 0));
        TagIssue issue = Assert.Single(TagValidator.Validate(_level.Document.Slot));
        Assert.Equal(("navmesh", false), (issue.Field, issue.IsError));
    }

    /// <summary>Every value here is one that the tags allow.</summary>
    [Theory]
    [InlineData("\"height\": 0.5, \"radius\": 0.1, \"step_height\": 0, \"steepest_slope\": 0, \"run_speed\": 0", 9.81f)]
    [InlineData("\"height\": 10, \"radius\": 3, \"step_height\": 2, \"steepest_slope\": 89, \"run_speed\": 30, \"jump_height\": 20", 9.81f)]
    [InlineData("\"height\": 0.5, \"radius\": 3, \"step_height\": 0.01, \"jump_height\": 0", 100)]
    [InlineData("\"steepest_slope\": 45", 0)]
    public void ExtremeButValidLevels_NeverBreakIt(string biped, float gravity)
    {
        _level.Write("odd.biped", $$"""{ "tag": "biped", "version": 1, {{biped}} }""");
        _level.Write("speck.scenery", """{ "tag": "scenery", "version": 1, "size": [0.01, 0.01, 0.01] }""");
        _level.Write("odd.physics_settings", FormattableString.Invariant(
            $$"""{ "tag": "physics_settings", "version": 1, "gravity": {{gravity}} }"""));
        _level.Set("physics", _level.Field("physics").MakeReference(_level.FindTag("odd.physics_settings")));
        _level.AddFloor();
        _level.Place("scenery", "floor.scenery", new Vector3(10_000));
        _level.Place("scenery", "floor.scenery", new Vector3(-10_000));
        _level.Place("scenery", "speck.scenery", new Vector3(3, 0.2f, 3));
        _level.AddJump(new Vector3(1, 0, 1), new Vector3(4, 0, 1));
        _level.Place("bipeds", "odd.biped", new Vector3(0, 6, 0), "walker");
        _level.GeneratePathfinding();
        World world = _level.Start();
        DatumHandle walker = _level.FindHandle(world, "walker");
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(8, 0, 1)));
        for (int i = 0; i < 900; i++)
        {
            world.Update();
            Assert.True(float.IsFinite(world.Objects.Get(walker).Position.LengthSquared()));
        }

        // Those that cannot move, or cannot come down, have to notice that and stop trying.
        Assert.NotEqual(WalkState.Walking, State(world));
    }

    /// <summary>The library trusts its input completely, so nothing damaged may get that far.</summary>
    [Fact]
    public void DamagedNavmesh_IsRefused_AndNeverCrashes()
    {
        MakeYard(5);
        _level.GeneratePathfinding();
        byte[] good = _level.Start().Level.Scenario.Navmesh.Tag!.Data.Bytes.ToArray();
        Assert.NotNull(Navmesh.Read(good));
        Assert.Null(Navmesh.Read([]));
        var random = new SimulationRandom(8);
        for (int i = 0; i < 2000; i++)
        {
            byte[] bad = [.. good];
            if (i % 4 == 0)
            {
                bad = bad[..(int)random.Below((uint)bad.Length)];
                Assert.Null(Navmesh.Read(bad));
                continue;
            }

            for (int changes = 0; changes <= i % 5; changes++)
            {
                // Mostly near the start, where the counts are.
                uint range = i % 2 == 0 ? 200 : (uint)bad.Length;
                bad[random.Below(range)] = (byte)random.Below(256);
            }

            // Some changes do no harm, such as moving a corner slightly. The rest must be caught.
            if (Navmesh.Read(bad) is Navmesh mesh)
            {
                mesh.FindTriangles();
                mesh.FindBorders();
                var finder = new PathFinder(mesh);
                if (finder.TryFindNearest(Vector3.Zero, new Vector3(20), out long from, out Vector3 start)
                    && finder.TryFindNearest(new Vector3(30, 0, 30), new Vector3(20), out long to, out Vector3 goal))
                {
                    finder.Find(from, start, to, goal, new PathCorner[8]);
                }
            }
        }
    }

    // ---- Getting along with everything else ----

    [Fact]
    public void Trooper_WalksAroundCrates()
    {
        _level.AddFloor();
        for (int i = -1; i <= 1; i++)
        {
            _level.Place("crates", "box.crate", new Vector3(0, 0.5f, i * 1.1f));
        }

        int ticks = Go(new Vector3(-5, 0, 0), new Vector3(5, 0, 0));
        Assert.InRange(ticks, 100, 220);
    }

    [Fact]
    public void Troopers_PassEachOther()
    {
        _level.AddFloor();
        AddTrooper(new Vector3(-6, 0, 0), "left");
        AddTrooper(new Vector3(6, 0, 0), "right");
        _level.GeneratePathfinding();
        World world = _level.Start();
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "left"), new Vector3(6, 0, 0)));
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "right"), new Vector3(-6, 0, 0)));
        float nearest = float.MaxValue;
        for (int i = 0; i < 180; i++)
        {
            world.Update();
            nearest = Math.Min(nearest, Vector3.Distance(Feet(world, "left"), Feet(world, "right")));
        }

        _report.WriteLine($"They came within {nearest:F2} m of each other.");
        Assert.True(nearest > 0.7f, "They should not have touched.");
        Assert.Equal((WalkState.Arrived, WalkState.Arrived), (State(world, "left"), State(world, "right")));
    }

    [Fact]
    public void Trooper_GivesUp_WhenSomethingStaysInTheWay()
    {
        _level.Write("boulder.crate", """{ "tag": "crate", "version": 1, "size": [3, 3, 3], "mass": 90000 }""");
        _level.Write("wide.scenery", """{ "tag": "scenery", "version": 1, "size": [60, 3, 1] }""");
        _level.AddFloor();
        _level.Place("scenery", "wide.scenery", new Vector3(-31, 1.5f, 0));
        _level.Place("scenery", "wide.scenery", new Vector3(31, 1.5f, 0));
        _level.Place("crates", "boulder.crate", new Vector3(0, 1.5f, 2.1f));
        AddTrooper(new Vector3(0, 0, 8));
        _level.GeneratePathfinding();
        World world = _level.Start();
        Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, "walker"), new Vector3(0, 0, -5)));
        WalkUntilDone(world, 2000);
        Assert.Equal(WalkState.GaveUp, State(world));
        Assert.Equal(Vector2.Zero, world.Bipeds.Get(_level.FindHandle(world, "walker")).Move);
    }

    /// <summary>The whole system at once, with far more going on than a real level would have.</summary>
    [Theory]
    [InlineData(1, 60, 0)]
    [InlineData(2, 60, 120)]
    public void BusyYard_NearlyEveryoneGetsWhereTheyAreGoing(int seed, int troopers, int crates)
    {
        const int Ticks = 4000;
        World world = StartYard(seed, troopers, crates);
        int arrived = 0;
        int gaveUp = 0;
        var watch = new Stopwatch();
        var random = new SimulationRandom(99);
        for (int tick = 0; tick < Ticks; tick++)
        {
            (int there, int not) = SendEveryoneSomewhere(world, ref random, troopers);
            arrived += there;
            gaveUp += not;
            watch.Start();
            world.Update();
            watch.Stop();
        }

        _report.WriteLine($"{arrived} arrived, {gaveUp} gave up, {watch.Elapsed.TotalMilliseconds / Ticks:F3} ms a tick");
        Assert.True(arrived > 250, $"Only {arrived} arrived.");

        // Two that meet head-on at a jump can block each other, and a crate can land where one ends.
        Assert.True(gaveUp <= arrived / 25, $"{gaveUp} gave up, and {arrived} arrived.");
    }

    // ---- Keeping it repeatable (Laws 2 and 3) ----

    [Fact]
    public void BusyYard_RestoresExactly_FromAnyMoment()
    {
        const int Troopers = 40;
        const int Ticks = 1200;
        World whole = StartYard(3, Troopers, 40);
        World other = _level.Start(whole.Level, 77);
        var random = new SimulationRandom(1);
        var checksums = new ulong[Ticks + 1];
        var saves = new List<(int Tick, byte[] Data, SimulationRandom Random)>();
        int jumping = 0;
        for (int tick = 0; tick < Ticks; tick++)
        {
            checksums[tick] = whole.Checksum();
            if (tick % 41 == 0)
            {
                saves.Add((tick, new byte[whole.SnapshotSize], random));
                whole.Save(saves[^1].Data);
                foreach (WalkData walk in whole.State.Walks.Items)
                {
                    jumping += walk.Jump == JumpStage.InAir ? 1 : 0;
                }
            }

            SendEveryoneSomewhere(whole, ref random, Troopers);
            whole.Update();
        }

        Assert.True(jumping > 5, $"The snapshots only caught {jumping} troopers in the middle of a jump.");
        foreach ((int start, byte[] save, SimulationRandom then) in saves)
        {
            random = then;
            Assert.True(other.TryRestore(save));
            for (int tick = start; tick < Math.Min(start + 120, Ticks); tick++)
            {
                Assert.True(checksums[tick] == other.Checksum(), $"From {start}, tick {tick} is different.");
                SendEveryoneSomewhere(other, ref random, Troopers);
                other.Update();
            }
        }
    }

    [Fact]
    public void Walking_DoesNotAllocate()
    {
        World world = StartYard(4, 40, 40);
        DatumHandle[] troopers = [.. Enumerable.Range(0, 40).Select(i => _level.FindHandle(world, $"t{i}"))];
        var random = new SimulationRandom(2);
        SteadyState.AssertNoAllocation(() =>
        {
            for (int tick = 0; tick < 400; tick++)
            {
                foreach (DatumHandle trooper in troopers)
                {
                    if (world.Navigation.Get(trooper).State != WalkState.Walking)
                    {
                        world.Navigation.WalkTo(trooper, new Vector3(Roll(ref random, -45, 45), 0, Roll(ref random, -45, 45)));
                    }
                }

                world.Update();
            }
        });
    }

    // ---- Who is in charge ----

    [Fact]
    public void Scripts_SendBipedsPlaces()
    {
        _level.AddFloor();
        AddTrooper(Vector3.Zero);
        _level.Place("crates", "box.crate", new Vector3(10, 0.5f, 10), "box");
        _level.Set("script", """
            (global boolean there false)
            (script startup main
              (biped_walk_to walker 6 0 0)
              (biped_walk_to box 6 0 0)
              (sleep_until (not (biped_is_walking walker)) 1)
              (set there true))
            """);
        World without = _level.Start();
        without.Update();
        Assert.Contains("Generate it in Builder", _level.Log.ToString());

        _level.GeneratePathfinding();
        World world = _level.Start();
        world.Update();
        Assert.True(world.Evaluate("(biped_is_walking walker)").Value.AsBoolean);
        WalkUntilDone(world, 300);
        AssertNear(new Vector3(6, 0, 0), Feet(world));
        world.Update();
        Assert.True(world.Evaluate("there").Value.AsBoolean);

        world.Evaluate("(biped_walk_to walker 200 0 0)");
        Assert.Contains("nobody can stand there", _level.Log.ToString());
        world.Evaluate("(biped_walk_to walker -6 0 0)");
        world.Update();
        Assert.Equal(WalkState.Walking, State(world));
        world.Evaluate("(biped_stop walker)");
        Assert.Equal(WalkState.None, State(world));
    }

    [Fact]
    public void Player_TakesOverFromWalking()
    {
        _level.AddFloor();
        AddTrooper(Vector3.Zero);
        _level.GeneratePathfinding();
        World world = _level.Start();
        DatumHandle walker = _level.FindHandle(world, "walker");
        world.Player.Possess(walker);

        // With nobody at the controls, it can still be sent places.
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(0, 0, 10)));
        world.Update();
        Assert.Equal(WalkState.Walking, State(world));
        world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None));
        Assert.Equal(WalkState.None, State(world));
    }

    [Fact]
    public void DeadBipeds_LeaveNothingBehind()
    {
        _level.AddFloor();
        AddTrooper(Vector3.Zero);
        _level.GeneratePathfinding();
        World world = _level.Start();
        world.Navigation.WalkTo(_level.FindHandle(world, "walker"), new Vector3(0, 0, 10));
        world.Update();
        world.Evaluate("(object_damage walker 100000)");
        world.Evaluate("(object_create walker)");
        Assert.Equal(WalkState.None, State(world));
        Assert.Equal(0, world.Navigation.Get(_level.FindHandle(world, "walker")).CornerCount);
    }

    // ---- The yard ----

    private static float Roll(ref SimulationRandom random, float low, float high) => low + (high - low) * random.NextUnit();

    /// <summary>A yard full of blocks, pillars and balls, with ramps and jumps up onto some of them.</summary>
    private void MakeYard(int seed)
    {
        var random = new SimulationRandom((ulong)seed);
        _level.AddFloor();
        for (int i = 0; i < 60; i++)
        {
            var at = new Vector3(Roll(ref random, -44, 44), 0, Roll(ref random, -44, 44));
            float yaw = Roll(ref random, 0, 90);
            Quaternion turn = Angles.ToQuaternion(new Vector3(yaw, 0, 0));
            (string kind, float middle) = (i % 6) switch
            {
                0 or 1 => ("block.scenery", 0.6f),
                2 or 3 => ("tall.scenery", 1.5f),
                4 => ("pillar.scenery", 1.9f),
                _ => ("ball.scenery", 1.2f),
            };
            _level.Place("scenery", kind, at + new Vector3(0, middle, 0), "", new Vector3(yaw, 0, 0));
            if (kind == "tall.scenery" && i % 4 == 2)
            {
                _level.Place(
                    "scenery", "ramp.scenery", at + Vector3.Transform(new Vector3(5.7f, 1.34f, 0), turn), "", new Vector3(yaw + 90, 22, 0));
            }
            else if (kind == "block.scenery")
            {
                _level.AddJump(
                    at + Vector3.Transform(new Vector3(2.8f, 0, 0), turn), at + Vector3.Transform(new Vector3(1.3f, 1.2f, 0), turn));
            }
        }
    }

    /// <summary>Starts a yard with troopers lined up along two sides, and crates dropped all over it.</summary>
    private World StartYard(int seed, int troopers, int crates)
    {
        MakeYard(seed);
        for (int i = 0; i < troopers; i++)
        {
            AddTrooper(new Vector3(i % 30 * 3 - 44, 0, i < 30 ? -48 : 48), $"t{i}");
        }

        var random = new SimulationRandom((ulong)seed + 100);
        for (int i = 0; i < crates; i++)
        {
            _level.Place("crates", "box.crate", new Vector3(Roll(ref random, -40, 40), 4, Roll(ref random, -40, 40)));
        }

        _level.GeneratePathfinding();
        World world = _level.Start();
        for (int i = 0; i < 120; i++)
        {
            world.Update();
        }

        return world;
    }

    /// <summary>Gives everyone who is not walking a new place to go, choosing only places they can reach.</summary>
    /// <returns>How many had arrived at their last one, and how many had given up on it.</returns>
    private (int Arrived, int GaveUp) SendEveryoneSomewhere(World world, ref SimulationRandom random, int troopers)
    {
        PathFinder? finder = null;
        int arrived = 0;
        int gaveUp = 0;
        for (int i = 0; i < troopers; i++)
        {
            string name = $"t{i}";
            WalkState state = State(world, name);
            if (state == WalkState.Walking)
            {
                continue;
            }

            arrived += state == WalkState.Arrived ? 1 : 0;
            gaveUp += state == WalkState.GaveUp ? 1 : 0;
            finder ??= new PathFinder(world.Navigation.Mesh!);
            for (int tries = 0; tries < 50; tries++)
            {
                var place = new Vector3(Roll(ref random, -45, 45), Roll(ref random, 0, 4), Roll(ref random, -45, 45));
                if (finder.TryFindNearest(place, new Vector3(1, 2, 1), out long to, out Vector3 goal)
                    && finder.TryFindNearest(Feet(world, name), new Vector3(1.5f, 3, 1.5f), out long from, out Vector3 start)
                    && finder.Find(from, start, to, goal, new PathCorner[1024]).End == PathEnd.Goal)
                {
                    Assert.True(world.Navigation.WalkTo(_level.FindHandle(world, name), goal));
                    break;
                }
            }
        }

        return (arrived, gaveUp);
    }
}
