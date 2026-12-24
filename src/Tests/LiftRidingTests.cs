using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Characters taking a lift by themselves, a lift that goes back by itself, and a
/// platform that travels where its clip takes it. The level is a floor, a lift
/// three meters square at the middle, and a block beside it as tall as the lift goes.
/// </summary>
public sealed class LiftRidingTests : IDisposable
{
    private const float HalfHeight = 0.95f;
    private const float Top = 4.4f;

    private readonly TestLevel _level = new();

    public LiftRidingTests()
    {
        Write("lift", "\"early_mover\", \"pathfinding_obstacle\"", "");
        Write("homing", "\"early_mover\"", ", \"return_time\": 1");
        Write("shy", "\"early_mover\", \"pathfinding_obstacle\"", ", \"collision_response\": \"reverse_directions\"");
        _level.Write("bent.animation_graph", """
            { "tag": "animation_graph", "version": 1, "device_path": [{ "offset": [0, 0, 0] }, { "offset": [0, 2, 0] }, { "offset": [3, 2, 0] }] }
            """);
        Write("bent", "\"early_mover\"", ", \"animation_graph\": \"bent.animation_graph\"");
        _level.Write("block.scenery", $$"""{ "tag": "scenery", "version": 1, "size": [6, {{Top}}, 6] }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0 }""");
        _level.Write("soldier.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");
        _level.Write("mind.actor", """{ "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0 }""");
        _level.Write("soldier.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "soldier.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("button.device_machine", """
            { "tag": "device_machine", "version": 1, "size": [0.35, 1.1, 0.35], "control_type": "toggle_switch", "position_transition_time": 0.2 }
            """);
        _level.Write("gate.device_machine", """
            {
              "tag": "device_machine", "version": 1, "size": [2.4, 2.6, 0.2], "position_transition_time": 0.5,
              "machine_flags": ["pathfinding_obstacle", "but_not_when_open"]
            }
            """);
        _level.Write("long.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 4, 48] }""");
        _level.Write("clumsy.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "flags": ["cannot_use_switches"] }""");
        _level.Write("clumsy.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "clumsy.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Places a switch that shares the first device group, which the test must have added.</summary>
    private void PlaceSwitch(string name, Vector3 feet)
    {
        int index = _level.Place("machines", "button.device_machine", feet + new Vector3(0, 0.55f, 0), name);
        _level.SetElement("machines", index, "position_group", 0);
    }

    private void Write(string name, string flags, string extra) => _level.Write(name + ".device_machine", $$"""
        {
          "tag": "device_machine", "version": 1, "machine_type": "platform", "size": [3, 0.4, 3], "travel": [0, 4, 0],
          "machine_flags": [{{flags}}], "position_transition_time": 2, "position_acceleration_time": 0.4{{extra}}
        }
        """);

    /// <summary>Places the lift and the block beside it, bakes the navmesh, and starts with the player out of the way.</summary>
    /// <param name="walkers">Where each trooper starts, by its feet.</param>
    /// <param name="who">The walkers' actor variant.</param>
    private (World World, DatumHandle Lift, List<string> Problems) Start(
        string kind, bool startsOpen = false, bool hasBlock = true, string who = "soldier", params Vector3[] walkers)
    {
        int index = _level.Place("machines", kind + ".device_machine", new Vector3(0, 0.2f, 0), "lift");
        _level.SetElement("machines", index, "flags", startsOpen ? MachinePlacementFlags.InitiallyOpen : MachinePlacementFlags.None);
        if (((ScenarioTag)_level.FindTag("level.scenario").Tag).DeviceGroups.Count > 0)
        {
            _level.SetElement("machines", index, "position_group", 0);
        }

        if (hasBlock)
        {
            _level.Place("scenery", "block.scenery", new Vector3(4.5f, Top / 2, 0), "block");
        }

        for (int i = 0; i < walkers.Length; i++)
        {
            _level.AddSquad("friends", $"walker{i}", who + ".actor_variant", [(walkers[i] + new Vector3(0, HalfHeight, 0), 0f)]);
        }

        List<string> problems = [.. _level.GeneratePathfinding()];
        _level.SetPlayer("player.biped", new Vector3(-20, 0, -20));
        World world = _level.Start();
        Run(world, 30);
        return (world, _level.FindHandle(world, "lift"), problems);
    }

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    private static DatumHandle Walker(World world, int number) =>
        world.Evaluate($"(list_get (ai_actors friends/walker{number}) 0)").Value.AsHandle;

    private static Vector3 Feet(World world, DatumHandle handle) => world.Objects.Get(handle).Position - new Vector3(0, HalfHeight, 0);

    /// <summary>Runs until a walker stops walking, and returns how long that took.</summary>
    private static int RunUntilDone(World world, DatumHandle walker, int limit)
    {
        for (int i = 0; i < limit; i++)
        {
            world.Update();
            if (world.Navigation.Get(walker).State != WalkState.Walking)
            {
                return i;
            }
        }

        return limit;
    }

    // ---- The link ----

    [Fact]
    public void ALiftWithSomewhereToStandAtBothEnds_IsLinked_FromBesideOneEndToBesideTheOther()
    {
        (World world, _, List<string> problems) = Start("lift");
        Assert.Empty(problems);
        (int machine, Vector3 shut, Vector3 open) = Assert.Single(world.Navigation.Mesh!.FindLifts());
        Assert.Equal(0, machine);

        // On the ground on the side away from the block, and on the block just past the lift's edge.
        Assert.True(shut.X < -1.5f && MathF.Abs(shut.Y) < 0.3f, $"The shut end is at {shut}.");
        Assert.True(open.X > 1.5f && MathF.Abs(open.Y - Top) < 0.3f, $"The open end is at {open}.");

        // A lift is not a jump, so it is not drawn as one.
        Assert.Empty(world.Navigation.Mesh.FindJumps());
    }

    [Fact]
    public void ALiftThatGoesNowhereAnyoneCanStand_IsLeftOut_AndTheBakeSaysSo()
    {
        (World world, _, List<string> problems) = Start("lift", hasBlock: false);
        Assert.Contains("lift", Assert.Single(problems));
        Assert.Contains("open end", problems[0]);
        Assert.Empty(world.Navigation.Mesh!.FindLifts());
    }

    // ---- Taking it ----

    [Fact]
    public void SomeoneSentUpTop_WalksOntoTheLift_RidesIt_AndWalksOff()
    {
        (World world, DatumHandle lift, _) = Start("lift", walkers: new Vector3(-6, 0, 0.9f));
        DatumHandle walker = Walker(world, 0);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));
        int ticks = RunUntilDone(world, walker, 1200);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.True(Vector3.Distance(Feet(world, walker), new Vector3(5.5f, Top, 1)) < 0.5f, $"It is at {Feet(world, walker)}.");

        // It walked about four meters, waited for nothing, rode for two seconds and walked four more.
        Assert.InRange(ticks, 150, 600);
        Assert.Equal(1, world.Devices.Get(lift).Position);
    }

    [Fact]
    public void SomeoneWhoFindsTheLiftAway_SendsForIt_AndWaits()
    {
        (World world, DatumHandle lift, _) = Start("lift", startsOpen: true, walkers: new Vector3(-6, 0, 0.9f));
        DatumHandle walker = Walker(world, 0);
        Assert.Equal(1, world.Devices.Get(lift).Position);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));

        // It gets to the lift's side, and stays out from under it while it comes down.
        bool wasUnder = false;
        bool cameDown = false;
        for (int i = 0; i < 1500 && world.Navigation.Get(walker).State == WalkState.Walking; i++)
        {
            world.Update();
            cameDown |= world.Devices.Get(lift).Position == 0;
            Vector3 at = Feet(world, walker);
            wasUnder |= !cameDown && MathF.Abs(at.X) < 1.4f && MathF.Abs(at.Z) < 1.4f;
        }

        Assert.True(cameDown);
        Assert.False(wasUnder);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.Equal(Top, Feet(world, walker).Y, 1);
    }

    [Fact]
    public void SomeoneWalkingAlongWhereTwoPiecesOfTheMeshMeet_GoesStraightToTheLift_NotPastItAndBack()
    {
        // The level is square to its floor, so pieces of the mesh meet along the line through its middle, and the
        // walker, the lift and the place beside it are all on that line. The place is a hair to one side of it.
        (World world, _, _) = Start("lift", startsOpen: true, walkers: new Vector3(-6, 0, 0));
        DatumHandle walker = Walker(world, 0);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));
        Run(world, 2);
        WalkData walk = world.Navigation.Get(walker);
        Assert.Equal(3, walk.CornerCount);
        Assert.NotEqual(0, walk.Corners[0].Lift);
        Assert.True(world.At(walk.Corners[0].Position).X < -1.5f, $"The first corner is at {world.At(walk.Corners[0].Position)}.");
    }

    [Fact]
    public void SomeoneUpTop_TakesTheLiftDown()
    {
        (World world, DatumHandle lift, _) = Start("lift", walkers: new Vector3(5.5f, Top, 1));
        DatumHandle walker = Walker(world, 0);
        Assert.Equal(Top, Feet(world, walker).Y, 1);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(-6, 0, 2)));
        RunUntilDone(world, walker, 1500);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.True(Vector3.Distance(Feet(world, walker), new Vector3(-6, 0, 2)) < 0.5f, $"It is at {Feet(world, walker)}.");
        Assert.Equal(0, world.Devices.Get(lift).Position);

        // It rode: nobody who jumped down four meters would have all its health.
        Assert.Equal(100, world.Bipeds.Get(walker).Health);
    }

    [Fact]
    public void TwoGoingUp_BothGetThere()
    {
        (World world, _, _) = Start("lift", walkers: [new Vector3(-6, 0, 0.9f), new Vector3(-8, 0, 1)]);
        DatumHandle first = Walker(world, 0);
        DatumHandle second = Walker(world, 1);
        Assert.True(world.Navigation.WalkTo(first, new Vector3(5.5f, Top, 1)));
        Assert.True(world.Navigation.WalkTo(second, new Vector3(5.5f, Top, -1)));
        for (int i = 0; i < 2400 && (world.Navigation.Get(first).State == WalkState.Walking || world.Navigation.Get(second).State == WalkState.Walking); i++)
        {
            world.Update();
        }

        Assert.Equal((WalkState.Arrived, WalkState.Arrived), (world.Navigation.Get(first).State, world.Navigation.Get(second).State));
        Assert.Equal(Top, Feet(world, first).Y, 1);
        Assert.Equal(Top, Feet(world, second).Y, 1);
    }

    [Fact]
    public void ARideOnALift_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        (World world, DatumHandle lift, _) = Start("lift", walkers: new Vector3(-6, 0, 0.9f));
        DatumHandle walker = Walker(world, 0);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));
        for (int i = 0; i < 600 && world.Devices.Get(lift).Position < 0.3f; i++)
        {
            world.Update();
        }

        // Part way up, with the walker aboard.
        Assert.InRange(world.Devices.Get(lift).Position, 0.3f, 0.9f);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 300);
        ulong after = world.Checksum();
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.True(world.TryRestore(snapshot));
        Run(world, 300);
        Assert.Equal(after, world.Checksum());

        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 20));
    }

    // ---- Switches ----

    [Fact]
    public void SomeoneWhoFindsTheLiftAway_GoesAndPressesItsSwitch_IfOneIsAFewStepsOff()
    {
        // The switch is by the lift's edge: in reach from on the lift, and a step or two from where they wait for it.
        _level.AddElement("device_groups", ("name", "ride"), ("initial_value", 1f));
        PlaceSwitch("call", new Vector3(-0.6f, 0, 1.9f));
        (World world, DatumHandle lift, _) = Start("lift", startsOpen: true, walkers: new Vector3(-6, 0, 0.9f));
        DatumHandle walker = Walker(world, 0);
        DatumHandle call = _level.FindHandle(world, "call");
        Assert.Equal(1, world.Devices.Get(lift).Position);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));

        // The lift stays where it is until the walker is at the switch. Standing by the lift does not bring it.
        float nearestWhenSent = float.MaxValue;
        for (int i = 0; i < 1800 && world.Navigation.Get(walker).State == WalkState.Walking; i++)
        {
            bool wasSent = world.Devices.Get(lift).DesiredPosition == 0;
            world.Update();
            if (!wasSent && world.Devices.Get(lift).DesiredPosition == 0)
            {
                nearestWhenSent = Vector3.Distance(world.Objects.Get(walker).Position, world.Objects.Get(call).Position);
            }
        }

        Assert.InRange(nearestWhenSent, 0, DeviceSystem.UseReach + 0.1f);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.Equal(Top, Feet(world, walker).Y, 1);
    }

    [Fact]
    public void SomeoneOnALiftWithASwitchBesideIt_StandsWhereTheyCanReachIt_ToSendTheLift()
    {
        _level.AddElement("device_groups", ("name", "ride"), ("initial_value", 0f));
        PlaceSwitch("send", new Vector3(-0.6f, 0, 1.9f));
        (World world, DatumHandle lift, _) = Start("lift", walkers: new Vector3(-6, 0, 0.9f));
        DatumHandle walker = Walker(world, 0);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));
        Vector3 whenSent = default;
        for (int i = 0; i < 1500 && world.Navigation.Get(walker).State == WalkState.Walking; i++)
        {
            bool wasSent = world.Devices.Get(lift).DesiredPosition == 1;
            world.Update();
            if (!wasSent && world.Devices.Get(lift).DesiredPosition == 1)
            {
                whenSent = Feet(world, walker);
            }
        }

        // It set off with the walker at the edge nearest the switch, not in the middle.
        Assert.True(Vector3.Distance(whenSent with { Y = 0 }, new Vector3(-0.6f, 0, 1.05f)) < 0.7f, $"It was at {whenSent}.");
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.Equal(Top, Feet(world, walker).Y, 1);
    }

    [Fact]
    public void ALiftThatHasSwitches_GoesOnlyForASwitch_SoWithNoneInReachNobodyRidesIt_AndTheBakeSaysSo()
    {
        // Its only switch is right across the level.
        _level.AddElement("device_groups", ("name", "ride"), ("initial_value", 0f));
        PlaceSwitch("far", new Vector3(-20, 0, 20));
        (World world, DatumHandle lift, List<string> problems) = Start("lift", walkers: new Vector3(-6, 0, 0.9f));
        Assert.Equal(2, problems.Count);
        Assert.All(problems, problem => Assert.Contains("has switches, but none that can be reached", problem));
        DatumHandle walker = Walker(world, 0);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));
        Run(world, 600);

        // It got on, and there it stands: being on the lift sends nothing.
        Assert.Equal(lift, Frames.FindUnder(world, Feet(world, walker)));
        Assert.Equal((0f, 0f), (world.Devices.Get(lift).Position, world.Devices.Get(lift).DesiredPosition));
        RunUntilDone(world, walker, 3000);
        Assert.Equal(WalkState.GaveUp, world.Navigation.Get(walker).State);
    }

    [Fact]
    public void ALiftWhoseSwitchesHaveNoPower_IsLeftOutOfAnyonesWay_UntilTheyHaveItBack()
    {
        _level.AddElement("device_groups", ("name", "ride"), ("initial_value", 0f));
        PlaceSwitch("send", new Vector3(-0.6f, 0, 1.9f));
        (World world, DatumHandle lift, _) = Start("lift", walkers: new Vector3(-6, 0, 0.9f));
        DatumHandle walker = Walker(world, 0);
        Assert.Null(world.Evaluate("(device_set_power send 0)").Error);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));

        // With no way up it goes as near as it can and gives up, long before anyone waiting for a lift would.
        int ticks = RunUntilDone(world, walker, 900);
        Assert.Equal(WalkState.GaveUp, world.Navigation.Get(walker).State);
        Assert.InRange(ticks, 0, 600);
        Assert.Equal(0, world.Devices.Get(lift).DesiredPosition);

        Assert.Null(world.Evaluate("(device_set_power send 1)").Error);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));
        RunUntilDone(world, walker, 1500);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.Equal(Top, Feet(world, walker).Y, 1);
    }

    [Fact]
    public void ALiftWithNoPower_IsLeftOutOfAnyonesWay()
    {
        (World world, DatumHandle lift, _) = Start("lift", walkers: new Vector3(-6, 0, 0.9f));
        DatumHandle walker = Walker(world, 0);
        Assert.Null(world.Evaluate("(device_set_power lift 0)").Error);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));
        Assert.InRange(RunUntilDone(world, walker, 900), 0, 600);
        Assert.Equal(WalkState.GaveUp, world.Navigation.Get(walker).State);
        Assert.Equal(0, world.Devices.Get(lift).Position);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SomeoneWhoNeverWorksASwitch_TakesALiftThatHasNone_AndNotOneThatDoes(bool hasSwitch, bool rides)
    {
        if (hasSwitch)
        {
            _level.AddElement("device_groups", ("name", "ride"), ("initial_value", 0f));
            PlaceSwitch("send", new Vector3(-0.6f, 0, 1.9f));
        }

        (World world, _, _) = Start("lift", who: "clumsy", walkers: new Vector3(-6, 0, 0.9f));
        DatumHandle walker = Walker(world, 0);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(5.5f, Top, 1)));
        RunUntilDone(world, walker, 1500);
        Assert.Equal(rides ? WalkState.Arrived : WalkState.GaveUp, world.Navigation.Get(walker).State);
        Assert.Equal(rides ? Top : 0, Feet(world, walker).Y, 1);
    }

    /// <summary>A wall right across the level with one doorway, a gate in it that only a switch opens, and a walker on the near side.</summary>
    /// <param name="switchAt">Where the switch stands.</param>
    /// <param name="hasWayRound">True if the wall stops 21 meters along one way, which leaves a long way round its end.</param>
    /// <param name="who">The walker's actor variant.</param>
    private (World World, DatumHandle Walker, DatumHandle Gate) StartAtGate(Vector3 switchAt, bool hasWayRound = false, string who = "soldier")
    {
        _level.AddElement("device_groups", ("name", "gate"), ("initial_value", 0f));
        _level.Place("scenery", "long.scenery", new Vector3(0, 2, -25.4f));
        if (hasWayRound)
        {
            _level.Place("scenery", "wall.scenery", new Vector3(0, 1.5f, 6.4f));
            _level.Place("scenery", "wall.scenery", new Vector3(0, 1.5f, 16.4f));
        }
        else
        {
            _level.Place("scenery", "long.scenery", new Vector3(0, 2, 25.4f));
        }

        int index = _level.Place("machines", "gate.device_machine", new Vector3(0, 1.3f, 0), "gate", new Vector3(90, 0, 0));
        _level.SetElement("machines", index, "position_group", 0);
        PlaceSwitch("opener", switchAt);
        _level.AddSquad("friends", "walker0", who + ".actor_variant", [(new Vector3(-6, HalfHeight, 0.9f), 0f)]);
        Assert.Empty(_level.GeneratePathfinding());
        _level.SetPlayer("player.biped", new Vector3(-20, 0, -20));
        World world = _level.Start();
        Run(world, 30);
        return (world, Walker(world, 0), _level.FindHandle(world, "gate"));
    }

    [Fact]
    public void SomeoneWhoseOnlyWayIsThroughAShutGate_GoesToItsSwitch_OpensIt_AndGoesThrough()
    {
        (World world, DatumHandle walker, DatumHandle gate) = StartAtGate(new Vector3(-3, 0, 5));
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(6, 0, 0)));
        bool wentToSwitch = false;
        for (int i = 0; i < 1500 && world.Navigation.Get(walker).State == WalkState.Walking; i++)
        {
            world.Update();
            wentToSwitch |= Vector3.Distance(Feet(world, walker), new Vector3(-3, 0, 5)) < 2;
        }

        Assert.True(wentToSwitch);
        Assert.Equal(1, world.Devices.Get(gate).Position);
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.True(Vector3.Distance(Feet(world, walker), new Vector3(6, 0, 0)) < 0.5f, $"It is at {Feet(world, walker)}.");
    }

    [Fact]
    public void SomeoneWhoCannotGetToTheSwitch_StopsAtTheGate_AndItStaysShut()
    {
        (World world, DatumHandle walker, DatumHandle gate) = StartAtGate(new Vector3(3, 0, 5));
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(6, 0, 0)));
        RunUntilDone(world, walker, 1500);
        Assert.Equal(WalkState.GaveUp, world.Navigation.Get(walker).State);
        Assert.Equal(0, world.Devices.Get(gate).Position);
        Assert.True(Feet(world, walker).X < 0);
    }

    [Fact]
    public void ASwitchWithNoPower_OpensNothing_SoNobodyGoesToIt()
    {
        (World world, DatumHandle walker, DatumHandle gate) = StartAtGate(new Vector3(-3, 0, 5));
        Assert.Null(world.Evaluate("(device_set_power opener 0)").Error);
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(6, 0, 0)));
        bool wentToSwitch = false;
        for (int i = 0; i < 1500 && world.Navigation.Get(walker).State == WalkState.Walking; i++)
        {
            world.Update();
            wentToSwitch |= Vector3.Distance(Feet(world, walker), new Vector3(-3, 0, 5)) < 2;
        }

        Assert.False(wentToSwitch);
        Assert.Equal(0, world.Devices.Get(gate).Position);
    }

    /// <summary>Sends the walker across, and says whether it went by the switch, by the gate, and round the end of the wall.</summary>
    private (bool BySwitch, bool ByGate, bool RoundTheEnd) Cross(World world, DatumHandle walker, Vector3 switchAt)
    {
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(6, 0, 0)));
        (bool bySwitch, bool byGate, bool round) = (false, false, false);
        for (int i = 0; i < 2400 && world.Navigation.Get(walker).State == WalkState.Walking; i++)
        {
            world.Update();
            Vector3 at = Feet(world, walker);
            bySwitch |= Vector3.Distance(at, switchAt) < 2;
            byGate |= MathF.Abs(at.X) < 0.3f && MathF.Abs(at.Z) < 1.4f;
            round |= at.Z > 21;
        }

        return (bySwitch, byGate, round);
    }

    [Fact]
    public void SomeoneWithALongWayRound_OpensTheGate_BecauseThatIsShorter()
    {
        (World world, DatumHandle walker, DatumHandle gate) = StartAtGate(new Vector3(-3, 0, 5), hasWayRound: true);
        Assert.Equal((true, true, false), Cross(world, walker, new Vector3(-3, 0, 5)));
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.Equal(1, world.Devices.Get(gate).Position);
    }

    [Fact]
    public void SomeoneWithALongWayRound_TakesIt_WhenTheSwitchIsFurtherStill()
    {
        (World world, DatumHandle walker, DatumHandle gate) = StartAtGate(new Vector3(-25, 0, -25), hasWayRound: true);
        Assert.Equal((false, false, true), Cross(world, walker, new Vector3(-25, 0, -25)));
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.Equal(0, world.Devices.Get(gate).Position);
    }

    [Fact]
    public void SomeoneWhoseTagSaysTheyNeverWorkASwitch_TakesTheLongWay_OrStopsAtTheGate()
    {
        // The switch is right by the way round, so passing near it says nothing. What tells is that the gate stays shut.
        (World world, DatumHandle walker, DatumHandle gate) = StartAtGate(new Vector3(-3, 0, 5), hasWayRound: true, who: "clumsy");
        (_, bool byGate, bool roundTheEnd) = Cross(world, walker, new Vector3(-3, 0, 5));
        Assert.Equal((false, true), (byGate, roundTheEnd));
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.Equal(0, world.Devices.Get(gate).Position);

        // As the player, the same biped is not offered the switch either.
        world.Objects.SetTransform(walker, new Vector3(-3, HalfHeight, 4), Quaternion.Identity);
        Assert.True(world.Devices.FindControlInReach(walker).IsNone);
    }

    // ---- Following ----

    [Fact]
    public void AFriendFollowingThePlayer_TakesTheLift_ToAPositionUpWhereThePlayerIs()
    {
        _level.AddSquad("friends", "walker0", "soldier.actor_variant", [(new Vector3(-6, HalfHeight, 0.9f), 0f)],
            ("attacking", PositionGroups.A | PositionGroups.B));
        _level.AddFiringPosition("friends", new Vector3(-6, 0, 2), PositionGroup.A);
        _level.AddFiringPosition("friends", new Vector3(-5, 0, -2), PositionGroup.A);
        int up = _level.AddFiringPosition("friends", new Vector3(5, Top, 1.5f), PositionGroup.B);
        (World world, _, _) = Start("lift");
        DatumHandle walker = Walker(world, 0);
        Assert.Null(world.Evaluate("(ai_follow_target_players friends)").Error);
        Run(world, 120);
        Assert.True(Feet(world, walker).Y < 0.5f);

        // The player is up on the block now, and the friend comes up after them.
        Assert.Null(world.Evaluate($"(object_set_position (list_get (players) 0) 6 {Top + HalfHeight} -1)").Error);
        for (int i = 0; i < 1500 && Feet(world, walker).Y < Top - 0.2f; i++)
        {
            world.Update();
        }

        Run(world, 240);
        Vector3 place = world.At(world.Level.Scenario.Encounters[0].FiringPositions[up]);
        Assert.True(Vector3.Distance(Feet(world, walker), place) < 0.8f, $"It is at {Feet(world, walker)}.");
    }

    // ---- Firing positions on a lift ----

    [Fact]
    public void AFiringPositionPlacedOnALift_IsOnTheLift_WhereverTheLiftGoes()
    {
        _level.AddSquad("friends", "walker0", "soldier.actor_variant", [(new Vector3(-6, HalfHeight, 0.9f), 0f)]);
        int onIt = _level.AddFiringPosition("friends", new Vector3(0.5f, 0.4f, -0.5f));
        int beside = _level.AddFiringPosition("friends", new Vector3(-4, 0, 0));
        (World world, _, _) = Start("lift");
        Encounter encounter = world.Level.Scenario.Encounters[0];
        Assert.True(world.Level.TryFindFrame(encounter.FiringPositions[onIt], out _, out Vector3 point));
        Assert.True(Vector3.Distance(point, new Vector3(0.5f, 0.2f, -0.5f)) < 0.001f);
        Assert.False(world.Level.TryFindFrame(encounter.FiringPositions[beside], out _, out _));
        Assert.Equal(new Vector3(0.5f, 0.4f, -0.5f), world.At(encounter.FiringPositions[onIt]));
        Assert.Null(world.Evaluate("(device_set_position lift 1)").Error);
        Run(world, 150);

        // The one on the lift went up with it. Kept as a place, it is a place on the lift.
        Assert.True(Vector3.Distance(world.At(encounter.FiringPositions[onIt]), new Vector3(0.5f, Top, -0.5f)) < 0.001f);
        Assert.Equal(new Vector3(-4, 0, 0), world.At(encounter.FiringPositions[beside]));
        Assert.Equal(_level.FindHandle(world, "lift"), world.Keep(world.At(encounter.FiringPositions[onIt])).Frame);

        // With the lift gone it is where it was placed, and nothing breaks.
        Assert.Null(world.Evaluate("(object_destroy lift)").Error);
        Assert.Equal(new Vector3(0.5f, 0.4f, -0.5f), world.At(encounter.FiringPositions[onIt]));
    }

    // ---- Going back by itself ----

    [Fact]
    public void APlatformWithAReturnTime_GoesBackByItself_AndTakesItsGroupWithIt()
    {
        _level.AddElement("device_groups", ("name", "ride"), ("initial_value", 0f));
        int index = _level.Place("machines", "homing.device_machine", new Vector3(0, 0.2f, 0), "lift");
        _level.SetElement("machines", index, "position_group", 0);
        _level.SetPlayer("player.biped", new Vector3(10, 0, 10));
        World world = _level.Start();
        DatumHandle lift = _level.FindHandle(world, "lift");
        Assert.Null(world.Evaluate("(device_group_set ride 1)").Error);
        Run(world, 125);
        Assert.Equal(1, world.Devices.Get(lift).Position);

        // It has been open for a little while, and not yet for the second its tag gives it.
        Run(world, 50);
        Assert.Equal(1, world.Devices.Get(lift).DesiredPosition);
        Run(world, 30);
        Assert.Equal(0, world.Devices.Get(lift).DesiredPosition);
        Assert.Equal(0f, world.Evaluate("(device_group_get ride)").Value.AsReal);
        Run(world, 130);
        Assert.Equal(0, world.Devices.Get(lift).Position);

        // One told not to work itself stays where it is sent.
        Assert.Null(world.Evaluate("(device_operates_automatically_set lift false)").Error);
        Assert.Null(world.Evaluate("(device_group_set ride 1)").Error);
        Run(world, 400);
        Assert.Equal(1, world.Devices.Get(lift).Position);
    }

    // ---- Following a clip ----

    [Fact]
    public void APlatformWhoseClipMovesItsFirstBone_GoesWhereTheClipGoes_NotInAStraightLine()
    {
        int index = _level.Place("machines", "bent.device_machine", new Vector3(0, 0.2f, 0), "lift");
        _level.SetElement("machines", index, "flags", MachinePlacementFlags.DoesNotOperateAutomatically);
        _level.SetPlayer("player.biped", new Vector3(0, 0.4f, 0));
        World world = _level.Start();
        DatumHandle lift = _level.FindHandle(world, "lift");
        var tag = (DeviceMachineTag)world.Objects.GetDefinition(lift);
        Assert.True(DeviceSystem.FollowsClip(tag));
        Assert.Equal(new Vector3(0, 1, 0), DeviceSystem.FindOffset(tag, 0.25f));
        Assert.Equal(new Vector3(1.5f, 2, 0), DeviceSystem.FindOffset(tag, 0.75f));
        Assert.Null(world.Evaluate("(device_set_position lift 0.5)").Error);
        Run(world, 150);

        // Half way is the bend: two meters up, and not yet any way across. Its tag's own travel would have it four up.
        Assert.True(Vector3.Distance(world.Objects.Get(lift).Position, new Vector3(0, 2.2f, 0)) < 0.001f);
        Assert.Null(world.Evaluate("(device_set_position lift 1)").Error);
        Run(world, 150);
        Assert.True(Vector3.Distance(world.Objects.Get(lift).Position, new Vector3(3, 2.2f, 0)) < 0.001f);

        // And whoever is on it went round the bend with it.
        Vector3 rider = world.Objects.Get(world.Player.Biped).Position;
        Assert.True(Vector3.Distance(rider, new Vector3(3, 2.4f + HalfHeight, 0)) < 0.3f, $"The rider is at {rider}.");
    }

    [Fact]
    public void TheYardsLift_IsImportedWithThePathItsDeckTakes_AndTheDoorWithNone()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        var lift = (AnimationGraphTag)library.Load("objects/machines/lift/lift.animation_graph")!.Tag;
        Assert.Equal(31, lift.DevicePath.Count);
        Assert.Equal(Vector3.Zero, lift.DevicePath[0].Offset);
        Assert.True(Vector3.Distance(lift.DevicePath[^1].Offset, new Vector3(-2, 4, 0)) < 0.001f);
        Assert.True(lift.TryFindDeviceOffset(0.5f, out Vector3 half));
        Assert.True(Vector3.Distance(half, new Vector3(-0.5f, 2, 0)) < 0.001f);

        // A door's leaves move and its frame does not, so it has no path and stays where it is put.
        var door = (AnimationGraphTag)library.Load("objects/machines/door/door.animation_graph")!.Tag;
        Assert.Empty(door.DevicePath);
        Assert.False(door.TryFindDeviceOffset(1, out _));
    }
}
