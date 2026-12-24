using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Switches and device groups: a machine a player can use, and the values that
/// machines share so that a switch works a door. The level is a floor, a door
/// that does not open by itself, and a switch beside the player.
/// </summary>
public sealed class DeviceGroupTests : IDisposable
{
    private readonly TestLevel _level = new();

    public DeviceGroupTests()
    {
        _level.Write("door.device_machine", """{ "tag": "device_machine", "version": 1, "position_transition_time": 0.5 }""");
        _level.Write("switch.device_machine", """
            { "tag": "device_machine", "version": 1, "size": [0.3, 1, 0.3], "control_type": "toggle_switch", "position_transition_time": 0.1 }
            """);
        _level.Write("on.device_machine", """
            { "tag": "device_machine", "version": 1, "size": [0.3, 1, 0.3], "control_type": "on_button", "position_transition_time": 0.1 }
            """);
        _level.Write("off.device_machine", """
            { "tag": "device_machine", "version": 1, "size": [0.3, 1, 0.3], "control_type": "off_button", "position_transition_time": 0.1 }
            """);
        _level.Write("call.device_machine", """
            { "tag": "device_machine", "version": 1, "size": [0.3, 1, 0.3], "control_type": "call_button", "call_value": 0.5, "position_transition_time": 0.1 }
            """);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1 }""");
        _level.AddFloor();
        _level.AddElement("device_groups", ("name", "gate"), ("initial_value", 0f));
        _level.AddElement("device_groups", ("name", "mains"), ("initial_value", 1f));
        _level.AddElement("device_groups", ("name", "once"), ("initial_value", 0f), ("flags", DeviceGroupFlags.CanChangeOnlyOnce));
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Places a machine and joins it to device groups by their places in the level's list. -1 for none.</summary>
    private void PlaceMachine(string kind, string name, Vector3 position, int positionGroup = -1, int powerGroup = -1)
    {
        int index = _level.Place("machines", kind + ".device_machine", position, name);
        _level.SetElement("machines", index, "flags", MachinePlacementFlags.DoesNotOperateAutomatically);
        _level.SetElement("machines", index, "position_group", positionGroup);
        _level.SetElement("machines", index, "power_group", powerGroup);
    }

    private World Start()
    {
        _level.SetPlayer("player.biped", new Vector3(0, 0, 1.5f));
        World world = _level.Start();
        Run(world, 30);
        return world;
    }

    private static void Run(World world, int ticks, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, buttons));
        }
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    private static float Ask(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsReal;
    }

    private float Position(World world, string name) => world.Devices.Get(_level.FindHandle(world, name)).Position;

    /// <summary>Presses the use button once.</summary>
    private static void Use(World world)
    {
        Run(world, 1, PlayerButtons.PickUp);
        Run(world, 1);
    }

    // ---- A switch ----

    [Fact]
    public void APlayerBesideASwitch_IsOfferedIt_AndUsingItWorksTheDoorItSharesAGroupWith()
    {
        PlaceMachine("switch", "lever", new Vector3(0, 0.5f, 0), positionGroup: 0);
        PlaceMachine("door", "gate", new Vector3(8, 1.3f, 0), positionGroup: 0);
        PlaceMachine("door", "other", new Vector3(-8, 1.3f, 0));
        World world = Start();
        Assert.Equal(_level.FindHandle(world, "lever"), world.Hud.ActionDevice);
        Assert.Equal(0, Position(world, "gate"));

        // One use opens the door, at the door's own speed. A door in no group takes no notice.
        Use(world);
        Assert.Equal(1, Ask(world, "(device_group_get gate)"));
        Run(world, 15);
        Assert.InRange(Position(world, "gate"), 0.2f, 0.8f);
        Run(world, 40);
        Assert.Equal(1, Position(world, "gate"));
        Assert.Equal(1, Position(world, "lever"));
        Assert.Equal(0, Position(world, "other"));

        // The switch is still there to use, though it is now open. Another use shuts the door.
        Assert.Equal(_level.FindHandle(world, "lever"), world.Hud.ActionDevice);
        Use(world);
        Run(world, 60);
        Assert.Equal(0, Position(world, "gate"));
    }

    [Fact]
    public void FarFromIt_OrWithNoPower_ASwitchIsNotOffered()
    {
        PlaceMachine("switch", "lever", new Vector3(0, 0.5f, 0), positionGroup: 0, powerGroup: 1);
        World world = Start();
        Assert.False(world.Hud.ActionDevice.IsNone);
        Tell(world, "(device_group_set mains 0)");
        Run(world, 2);
        Assert.True(world.Hud.ActionDevice.IsNone);
        Use(world);
        Assert.Equal(0, Ask(world, "(device_group_get gate)"));

        // With power back it is offered again, but not from across the room.
        Tell(world, "(device_group_set mains 1)");
        Run(world, 2);
        Assert.False(world.Hud.ActionDevice.IsNone);
        world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 1, 9), Quaternion.Identity);
        Run(world, 2);
        Assert.True(world.Hud.ActionDevice.IsNone);
    }

    [Theory]
    [InlineData("on", 0f, 1f)]
    [InlineData("on", 1f, 1f)]
    [InlineData("off", 1f, 0f)]
    [InlineData("call", 0f, 0.5f)]
    public void EachKindOfControl_SendsItsGroupWhereItsKindSays(string kind, float from, float to)
    {
        PlaceMachine(kind, "button", new Vector3(0, 0.5f, 0), positionGroup: 0);
        World world = Start();
        Tell(world, $"(device_group_set_immediate gate {from})");
        Use(world);
        Assert.Equal(to, Ask(world, "(device_group_get gate)"));
    }

    // ---- Groups ----

    [Fact]
    public void AScript_ChangesAGroup_AndEveryMachineInItFollows()
    {
        PlaceMachine("door", "a", new Vector3(6, 1.3f, 0), positionGroup: 0);
        PlaceMachine("door", "b", new Vector3(-6, 1.3f, 0), positionGroup: 0);
        World world = Start();
        Assert.Equal(1, Ask(world, "(device_group_get mains)"));
        Assert.True(world.Evaluate("(device_group_set gate 1)").Value.AsBoolean);
        Run(world, 60);
        Assert.Equal((1f, 1f), (Position(world, "a"), Position(world, "b")));

        // At once, and part way.
        Tell(world, "(device_group_set_immediate gate 0.25)");
        Assert.Equal((0.25f, 0.25f), (Position(world, "a"), Position(world, "b")));

        // Telling one machine of a group where to be tells the group.
        Tell(world, "(device_set_position a 1)");
        Assert.Equal(1, Ask(world, "(device_group_get gate)"));
        Run(world, 60);
        Assert.Equal(1, Position(world, "b"));
    }

    [Fact]
    public void AMachine_TakesItsPowerFromItsPowerGroup()
    {
        PlaceMachine("door", "gate", new Vector3(6, 1.3f, 0), positionGroup: 0, powerGroup: 1);
        World world = Start();
        Tell(world, "(device_group_set mains 0)");
        Tell(world, "(device_group_set gate 1)");
        Run(world, 60);

        // With no power it stays where it is, and goes once it has some.
        Assert.Equal(0, Position(world, "gate"));
        Tell(world, "(device_group_set mains 1)");
        Run(world, 60);
        Assert.Equal(1, Position(world, "gate"));
    }

    [Fact]
    public void AGroupThatChangesOnlyOnce_StaysAsItIsAfterThat()
    {
        PlaceMachine("door", "gate", new Vector3(6, 1.3f, 0), positionGroup: 2);
        World world = Start();
        Assert.True(world.Evaluate("(device_group_set once 1)").Value.AsBoolean);
        Assert.False(world.Evaluate("(device_group_set once 0)").Value.AsBoolean);
        Assert.Equal(1, Ask(world, "(device_group_get once)"));

        // A script can let it change once more.
        Tell(world, "(device_group_change_only_once_more_set once true)");
        Assert.True(world.Evaluate("(device_group_set once 0)").Value.AsBoolean);
        Assert.False(world.Evaluate("(device_group_set once 1)").Value.AsBoolean);

        // Or as often as it likes.
        Tell(world, "(device_group_change_only_once_more_set once false)");
        Assert.True(world.Evaluate("(device_group_set once 1)").Value.AsBoolean);
        Assert.True(world.Evaluate("(device_group_set once 0)").Value.AsBoolean);
    }

    [Fact]
    public void Groups_GoBackToHowTheLevelStartsThem_AndComeBackFromASnapshot()
    {
        PlaceMachine("door", "gate", new Vector3(6, 1.3f, 0), positionGroup: 0);
        World world = Start();
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Tell(world, "(device_group_set gate 1)");
        Run(world, 60);
        ulong open = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(0, Ask(world, "(device_group_get gate)"));
        Tell(world, "(device_group_set gate 1)");
        Run(world, 60);
        Assert.Equal(open, world.Checksum());
        world.Reset(0);
        Assert.Equal(0, Ask(world, "(device_group_get gate)"));
        Assert.Equal(1, Ask(world, "(device_group_get mains)"));
    }

    [Fact]
    public void AGroupTheLevelDoesNotHave_IsAMistakeInTheScript()
    {
        World world = Start();
        Assert.Contains("device group", world.Evaluate("(device_group_get nowhere)").Error!, StringComparison.Ordinal);
    }
}
