using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Doors: how they move, what they block, when they open by themselves, and what scripts can tell them.</summary>
public sealed class DeviceTests : IDisposable
{
    private readonly TestLevel _level = new();

    public DeviceTests()
    {
        foreach (string name in (string[])["open", "close", "opened", "closed"])
        {
            _level.Write($"{name}.effect", """{ "tag": "effect", "version": 1 }""");
        }

        // A slab across the way at the origin, facing along Z. A second to open, a quarter of it getting up to speed.
        _level.Write("door.device_machine", """
            {
              "tag": "device_machine", "version": 1, "size": [2.4, 2.6, 0.2],
              "position_transition_time": 1, "position_acceleration_time": 0.25,
              "automatic_activation_radius": 3, "door_open_time": 0.5,
              "open": "open.effect", "close": "close.effect", "opened": "opened.effect", "closed": "closed.effect"
            }
            """);
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1 }""");
        _level.Write("box.crate", """{ "tag": "crate", "version": 1 }""");
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Places the door standing on the floor at the origin, and a player if asked for.</summary>
    /// <param name="player">Where the player's feet start, or null for nobody.</param>
    private World Start(MachinePlacementFlags flags = MachinePlacementFlags.DoesNotOperateAutomatically, Vector3? player = null)
    {
        int index = _level.Place("machines", "door.device_machine", new Vector3(0, 1.3f, 0), "gate");
        TagField machines = _level.Field("machines");
        var block = (ITagBlock)machines.Get(_level.FindTag("level.scenario").Tag);
        _level.Set("machines", TagEdits.Replace(block, index, TagEdits.Set(machines.Element!, block[index], "flags", flags)));
        if (player is Vector3 feet)
        {
            _level.SetPlayer("trooper.biped", feet);
        }

        return _level.Start();
    }

    private DeviceData Gate(World world) => world.Devices.Get(_level.FindHandle(world, "gate"));

    private static void Run(World world, int ticks, float forward = 0)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, forward), 0, 0, PlayerButtons.None));
        }
    }

    private static float Ask(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsReal;
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    [Fact]
    public void ADoorGoesWhereItIsTold_InTheTimeItsTagGives_EasingInAndOut()
    {
        World world = Start();
        Assert.Equal((0, 1, 1), (Gate(world).Position, Gate(world).Power, Gate(world).IsSolid));
        Tell(world, "(device_set_position gate 1)");

        var positions = new List<float>();
        while (Gate(world).Position < 1 && positions.Count < 200)
        {
            world.Update();
            positions.Add(Gate(world).Position);
        }

        // One second is sixty ticks. It never goes back, starts and ends gently, and is quickest in the middle.
        Assert.InRange(positions.Count, 58, 64);
        Assert.Equal(positions.Order(), positions);
        float first = positions[1] - positions[0];
        float middle = positions[30] - positions[29];
        float last = positions[^2] - positions[^3];
        Assert.True(first < middle / 3 && last < middle / 2, $"{first} {middle} {last}");
        Assert.Equal(1f, Ask(world, "(device_get_position gate)"));
        Assert.Equal(0, Gate(world).Speed);

        // Told to shut while it is still opening, it slows, turns round, and never leaves 0 to 1.
        Tell(world, "(device_set_position gate 0.2)");
        Run(world, 10);
        Tell(world, "(device_set_position gate 1)");
        Run(world, 5);
        Tell(world, "(device_set_position gate -5)");
        for (int i = 0; i < 200; i++)
        {
            world.Update();
            Assert.InRange(Gate(world).Position, 0, 1);
        }

        Assert.Equal((0, 0), (Gate(world).Position, Gate(world).Speed));
    }

    [Fact]
    public void WithNoPower_ADoorStaysWhereItIs()
    {
        World world = Start(MachinePlacementFlags.DoesNotOperateAutomatically | MachinePlacementFlags.InitiallyOff);
        Assert.Equal(0f, Ask(world, "(device_get_power gate)"));
        Tell(world, "(device_set_position gate 1)");
        Run(world, 120);
        Assert.Equal(0, Gate(world).Position);

        Tell(world, "(device_set_power gate 1)");
        Run(world, 30);
        Assert.InRange(Gate(world).Position, 0.3f, 0.7f);
        Tell(world, "(device_set_power gate 0)");
        float held = Gate(world).Position;
        Run(world, 60);
        Assert.Equal(held, Gate(world).Position);
    }

    [Fact]
    public void ALevelCanStartADoorOpen_AndAScriptCanPutItAnywhereAtOnce()
    {
        World world = Start(MachinePlacementFlags.DoesNotOperateAutomatically | MachinePlacementFlags.InitiallyOpen);
        Assert.Equal((1, 1, 0), (Gate(world).Position, Gate(world).DesiredPosition, Gate(world).IsSolid));
        Tell(world, "(device_set_position_immediate gate 0.25)");
        Assert.Equal((0.25f, 0.25f, 1), (Gate(world).Position, Gate(world).DesiredPosition, Gate(world).IsSolid));
        Run(world, 30);
        Assert.Equal(0.25f, Gate(world).Position);
    }

    [Fact]
    public void WhatIsNotAMachine_IsLeftAlone_AndSaidSo()
    {
        _level.Place("crates", "box.crate", new Vector3(5, 0.5f, 5), "box");
        World world = Start();
        ScriptEvaluation result = world.Evaluate("(device_set_position box 1)");
        Assert.Null(result.Error);
        Assert.False(result.Value.AsBoolean);
        Assert.Contains("device_set_position was ignored, because that is not a machine.", _level.Log.ToString(), StringComparison.Ordinal);
        Assert.Equal(0f, Ask(world, "(device_get_position box)"));
        Assert.Equal(0f, Ask(world, "(device_get_power box)"));
        Tell(world, "(device_set_power box 1)");
        Tell(world, "(device_operates_automatically_set box true)");

        // One that has been removed is passed over quietly.
        Tell(world, "(object_destroy gate)");
        int length = _level.Log.ToString().Length;
        Assert.False(world.Evaluate("(device_set_position gate 1)").Value.AsBoolean);
        Assert.Equal(length, _level.Log.ToString().Length);
        Assert.True(world.Evaluate("(begin (object_create gate) (device_set_position gate 1))").Value.AsBoolean);
    }

    [Fact]
    public void AShutDoor_StopsShotsAndSight_AndAnOpenOneDoesNot()
    {
        World world = Start();
        DatumHandle gate = _level.FindHandle(world, "gate");
        var from = new Vector3(0, 1.3f, 4);
        foreach (RayTarget target in (RayTarget[])[RayTarget.Solid, RayTarget.Sight, RayTarget.Scenery])
        {
            Assert.Equal(gate, RayCaster.Cast(world, from, -Vector3.UnitZ, 8, target)!.Value.Handle);
        }

        // It is in the way until it is half open, and out of it after.
        Tell(world, "(device_set_position gate 1)");
        while (Gate(world).Position < DeviceSystem.SolidBelow)
        {
            Assert.Equal(1, Gate(world).IsSolid);
            world.Update();
        }

        world.Update();
        Assert.Equal(0, Gate(world).IsSolid);
        foreach (RayTarget target in (RayTarget[])[RayTarget.Solid, RayTarget.Sight, RayTarget.Scenery])
        {
            Assert.Null(RayCaster.Cast(world, from, -Vector3.UnitZ, 8, target));
        }

        // It can still be picked with the mouse.
        Assert.Equal(gate, RayCaster.Cast(world, from, -Vector3.UnitZ, 8)!.Value.Handle);
    }

    [Fact]
    public void AShutDoor_StopsABiped_AndAnOpenOneLetsItThrough()
    {
        World world = Start(player: new Vector3(0, 0, 3));
        Run(world, 30);
        Run(world, 120, forward: 1);
        float stopped = world.Objects.Get(world.Player.Biped).Position.Z;
        Assert.InRange(stopped, 0.4f, 0.6f);

        Tell(world, "(device_set_position gate 1)");
        Run(world, 70);
        Run(world, 60, forward: 1);
        Assert.True(world.Objects.Get(world.Player.Biped).Position.Z < -2);
    }

    [Fact]
    public void ADoorDoesNotShutOnSomeone_AndWaitsUntilTheyHaveGone()
    {
        World world = Start(MachinePlacementFlags.DoesNotOperateAutomatically | MachinePlacementFlags.InitiallyOpen, player: Vector3.Zero);
        Run(world, 30);
        Tell(world, "(device_set_position gate 0)");
        Run(world, 120);
        Assert.Equal((DeviceSystem.SolidBelow, 0, 0), (Gate(world).Position, Gate(world).Speed, Gate(world).IsSolid));

        // Put shut at once, it is drawn shut but still lets them out.
        Tell(world, "(device_set_position_immediate gate 0)");
        Run(world, 10);
        Assert.Equal((0, 0), (Gate(world).Position, Gate(world).IsSolid));
        Run(world, 60, forward: 1);
        Assert.Equal(1, Gate(world).IsSolid);
        Assert.True(world.Objects.Get(world.Player.Biped).Position.Z < -0.4f);
    }

    [Fact]
    public void ADoorOpensForWhoeverComesNear_StaysOpenAWhile_AndShuts_MakingItsEffects()
    {
        World world = Start(MachinePlacementFlags.None, player: new Vector3(0, 0, 8));
        var made = new List<string>();
        var seen = new HashSet<DatumHandle>();
        void Watch(int ticks, float forward)
        {
            for (int i = 0; i < ticks; i++)
            {
                world.Update(PlayerInput.From(new Vector2(0, forward), 0, 0, PlayerButtons.None));
                foreach (DatumHandle handle in world.Objects)
                {
                    if (world.Objects.Get(handle).Type == ObjectType.EffectInstance && seen.Add(handle))
                    {
                        made.Add(world.Level.Definitions[world.Objects.Get(handle).Definition].Path);
                    }
                }
            }
        }

        // Too far away, nothing happens.
        Watch(60, 0);
        Assert.Equal((0, 0), (Gate(world).Position, Gate(world).DesiredPosition));

        // Running up to it opens it, and they are through with hardly a pause.
        Watch(150, 1);
        Assert.True(world.Objects.Get(world.Player.Biped).Position.Z < -3.5f, $"{world.Objects.Get(world.Player.Biped).Position}");
        Assert.Equal(["open.effect", "opened.effect"], made.Take(2));

        // It stays open while they are near, then for its half second, then shuts.
        Watch(200, 0);
        Assert.Equal((0, 1), (Gate(world).Position, Gate(world).IsSolid));
        Assert.Equal(["open.effect", "opened.effect", "close.effect", "closed.effect"], made);

        // A script can stop it opening by itself, and start it again.
        Tell(world, "(device_operates_automatically_set gate false)");
        Tell(world, "(object_set_position gate 0 1.3 -20)");
        Run(world, 60);
        Assert.Equal(0, Gate(world).Position);
    }

    [Fact]
    public void ADoorDoesNotOpenByItself_ForSomeoneWhoseTagSaysTheyCannotOpenDoors()
    {
        // Halo's flag on a unit. The door is one that opens for anyone else who comes this near.
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1, "flags": ["cannot_open_doors_automatically"] }""");
        World world = Start(MachinePlacementFlags.None, new Vector3(0, 0, 2));
        Run(world, 120);
        Assert.Equal((0f, 0f), (Gate(world).Position, Gate(world).DesiredPosition));
    }

    [Fact]
    public void ADoorHalfOpen_ComesBackWithACheckpoint_AndCarriesOnTheSame()
    {
        World world = Start(player: new Vector3(0, 0, 6));
        Tell(world, "(device_set_position gate 1)");
        Run(world, 25);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        float half = Gate(world).Position;
        Assert.InRange(half, 0.2f, 0.5f);
        Run(world, 90, forward: 1);
        ulong ended = world.Checksum();
        Assert.Equal(0, Gate(world).IsSolid);

        Assert.True(world.TryRestore(snapshot));
        Assert.Equal((half, 1), (Gate(world).Position, Gate(world).IsSolid));
        Run(world, 90, forward: 1);
        Assert.Equal(ended, world.Checksum());
    }

    [Fact]
    public void RunningDoors_CostsNoMemory_AndAFullPoolRefusesAnotherDoor()
    {
        World world = Start(MachinePlacementFlags.None, player: new Vector3(0, 0, 2));
        Run(world, 30);
        SteadyState.AssertNoAllocation(() => Run(world, 300, forward: 1));

        int definition = world.Level.Definitions.IndexOf(_level.FindTag("door.device_machine"));
        int made = 1;
        while (!world.Objects.Create(definition, new Vector3(made * 4, 1.3f, 30), Quaternion.Identity).IsNone)
        {
            made++;
        }

        Assert.Equal(GameState.MaxDevices, made);
        Assert.Contains("There is no room for another object", _level.Log.ToString(), StringComparison.Ordinal);
        Run(world, 10);
    }

    [Fact]
    public void AMachinesClip_IsLookedUpByHowOpenItIs_AndNeverGoesRound()
    {
        var graph = new AnimationGraphTag();
        Assert.Equal(default, Poser.FindDevicePlaying(graph, 0.5f));
        Assert.Equal(default, Poser.FindDevicePlaying(null, 0.5f));

        _level.Write("moves.animation_graph", """
            {
              "tag": "animation_graph", "version": 1,
              "animations": [{ "name": "idle" }, { "name": "device position", "frame_count": 11, "frames_per_second": 30 }],
              "device_position": 1
            }
            """);
        graph = (AnimationGraphTag)_level.FindTag("moves.animation_graph").Tag;
        float whole = graph.GetDuration(1);
        Assert.Equal(new Playing(graph, 1, 0, Holds: true), Poser.FindDevicePlaying(graph, 0));
        Assert.Equal(new Playing(graph, 1, whole / 4, Holds: true), Poser.FindDevicePlaying(graph, 0.25f));
        Assert.Equal(new Playing(graph, 1, whole, Holds: true), Poser.FindDevicePlaying(graph, 1));
        Assert.Equal(new Playing(graph, 1, whole, Holds: true), Poser.FindDevicePlaying(graph, 7));
        Assert.Equal(new Playing(graph, 1, 0, Holds: true), Poser.FindDevicePlaying(graph, -2));
    }
}
