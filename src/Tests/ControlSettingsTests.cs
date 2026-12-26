using System.Numerics;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Hexa.NET.ImGui;

namespace Tests;

/// <summary>
/// The player's own controls: how sensitive looking is, whether up is down, and
/// which button and key does what. They are kept in a file, changed from the console
/// with Halo's <c>bind</c>, and never part of a level.
/// </summary>
public sealed class ControlSettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ring-controls-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static PadState Pad(PadControls down, Vector2 left = default, Vector2 right = default) => new(true, left, right, down);

    // ---- The layout it starts with ----

    [Fact]
    public void ToStartWith_TheControllersButtons_DoWhatTheKeysDo()
    {
        var controls = new ControlSettings();
        controls.SetDeadZone(0);
        PadState pad = Pad(PadControls.RightTrigger | PadControls.A | PadControls.X | PadControls.LeftStick, new Vector2(0.6f, -0.8f), new Vector2(-0.3f, 0.2f));
        (Vector2 move, Vector2 look, PlayerButtons buttons, bool isUsed) = controls.ReadPad(pad, hasAction: false);
        Assert.Equal((new Vector2(0.6f, -0.8f), new Vector2(-0.3f, 0.2f), true), (move, look, isUsed));
        Assert.Equal(PlayerButtons.Fire | PlayerButtons.Jump | PlayerButtons.Reload | PlayerButtons.Crouch, buttons);

        // X picks up or uses when there is something to, and reloads when there is not.
        Assert.Equal(PlayerButtons.PickUp, controls.ReadPad(Pad(PadControls.X), hasAction: true).Buttons);
        Assert.Equal(
            PlayerButtons.Grenade | PlayerButtons.Melee | PlayerButtons.SwapWeapon | PlayerButtons.Flashlight,
            controls.ReadPad(Pad(PadControls.LeftTrigger | PadControls.B | PadControls.Y | PadControls.RightShoulder), false).Buttons);

        // One that is let go, or not plugged in, is not in use, so the keyboard and mouse keep the controls.
        controls.SetDeadZone(ControlSettings.UsualDeadZone);
        Assert.False(controls.ReadPad(Pad(PadControls.None, new Vector2(0.1f, 0)), false).IsUsed);
        Assert.False(controls.ReadPad(default, false).IsUsed);

        // The keys are the ones there have always been.
        Assert.Contains((ImGuiKey.W, ControlAction.MoveForward), controls.Keys);
        Assert.Contains((ImGuiKey.Space, ControlAction.Jump), controls.Keys);
        Assert.Equal((ControlAction.Fire, ControlAction.Grenade, ControlAction.SwapWeapon), (controls.FindMouse(0), controls.FindMouse(1), controls.FindMouse(3)));
    }

    [Fact]
    public void KeysHeld_BecomeMovingAndButtons()
    {
        ActionSet held = default;
        held.Add(ControlAction.MoveForward);
        held.Add(ControlAction.MoveLeft);
        held.Add(ControlAction.Jump);
        held.Add(ControlAction.None);
        Assert.Equal((new Vector2(-1, 1), PlayerButtons.Jump), held.ToInput(hasAction: false));

        // Forward and back together cancel.
        held.Add(ControlAction.MoveBack);
        Assert.Equal(new Vector2(-1, 0), held.ToInput(false).Move);
    }

    // ---- Changing what a button does ----

    [Fact]
    public void AButton_CanBeMadeToDoSomethingElse_OrNothing()
    {
        var controls = new ControlSettings();
        Assert.Null(controls.Bind("controller", "b", "jump"));
        Assert.Null(controls.Bind("controller", "dpad_up", "flashlight"));
        Assert.Null(controls.Unbind("controller", "a"));
        Assert.Equal(PlayerButtons.Jump, controls.ReadPad(Pad(PadControls.B), false).Buttons);
        Assert.Equal(PlayerButtons.Flashlight, controls.ReadPad(Pad(PadControls.DpadUp), false).Buttons);
        Assert.Equal(PlayerButtons.None, controls.ReadPad(Pad(PadControls.A), false).Buttons);

        // A button that moves you adds to the stick.
        Assert.Null(controls.Bind("Controller", "Left Shoulder", "move_forward"));
        Assert.Equal(new Vector2(0, 1), controls.ReadPad(Pad(PadControls.LeftShoulder), false).Move);

        // A key does one thing, the last it was given. Names do not mind capitals or underscores.
        Assert.Null(controls.Bind("keyboard", "left_ctrl", "melee"));
        Assert.Null(controls.Bind("keyboard", "space", "none"));
        Assert.Contains((ImGuiKey.LeftCtrl, ControlAction.Melee), controls.Keys);
        Assert.DoesNotContain(controls.Keys, bound => bound.Key == ImGuiKey.LeftCtrl && bound.Action == ControlAction.Crouch);
        Assert.DoesNotContain(controls.Keys, bound => bound.Key == ImGuiKey.Space);
        Assert.Null(controls.Bind("mouse", "middle", "melee"));
        Assert.Equal(ControlAction.Melee, controls.FindMouse(2));
    }

    [Theory]
    [InlineData("joystick", "a", "jump", "no device")]
    [InlineData("controller", "z", "jump", "has no 'z'")]
    [InlineData("controller", "a", "fly", "no control called 'fly'")]
    [InlineData("keyboard", "MouseLeft", "fire", "no key")]
    [InlineData("keyboard", "GamepadStart", "fire", "no key")]
    [InlineData("keyboard", "17", "fire", "no key")]
    [InlineData("mouse", "wheel", "move_forward", "cannot be held")]
    public void ANameThatMeansNothing_IsRefusedWithAReason_AndChangesNothing(string device, string button, string action, string reason)
    {
        var controls = new ControlSettings();
        string before = controls.Write();
        Assert.Contains(reason, controls.Bind(device, button, action));
        Assert.Equal(before, controls.Write());
    }

    // ---- Looking ----

    [Fact]
    public void Sensitivity_GoesFromOneToTen_AndThreeLeavesTheSpeedAsItIs()
    {
        var controls = new ControlSettings();
        Assert.Equal((Vector2.One, Vector2.One), (controls.MouseSpeed, controls.StickSpeed));
        Assert.Null(controls.SetSensitivity("controller", 1, 10));
        Assert.Equal(new Vector2(0.5f, 2.75f), controls.StickSpeed);
        Assert.Null(controls.SetSensitivity("mouse", 7, 99));
        Assert.Equal(new Vector2(7, 10), controls.MouseSensitivity);
        Assert.Contains("no sensitivity", controls.SetSensitivity("keyboard", 3, 3));
        Assert.Contains("number", controls.SetSensitivity("mouse", float.NaN, 3));

        // The stick's goes out with each tick's input, for the level to turn the view by.
        PlayerInput tick = PlayerInput.FromController(Vector2.Zero, Vector2.One, PlayerButtons.None, 0, controls.StickSpeed.X, controls.StickSpeed.Y);
        Assert.Equal(new Vector2(0.5f, 2.75f), tick.LookSpeed);
    }

    [Fact]
    public void UpCanBeDown_AndTheSticksCanBeSwapped()
    {
        var controls = new ControlSettings();
        controls.SetInverted(true);
        controls.SetDeadZone(0);
        Assert.True(controls.IsMouseInverted);
        PadState pad = Pad(PadControls.None, new Vector2(1, 0), new Vector2(0.25f, 0.5f));
        Assert.Equal(new Vector2(0.25f, -0.5f), controls.ReadPad(pad, false).Look);

        // A file from before the layouts had names says only this, and still means it.
        Assert.Empty(controls.Read("""{ "controller": { "swap_sticks": true, "dead_zone": 0 } }"""));
        Assert.Equal(StickLayout.Southpaw, controls.Sticks);
        (Vector2 move, Vector2 look, _, _) = controls.ReadPad(pad, false);
        Assert.Equal((new Vector2(0.25f, 0.5f), new Vector2(1, 0)), (move, look));
    }

    [Fact]
    public void AControllerButtonThatWasPressed_HasAName_ThatItCanBeGivenAControlBy()
    {
        // The controls window gives the control that is waiting to whichever button was just pressed.
        Assert.Null(Engine.Core.Editor.ControlsMenu.FindPressed(PadControls.None));
        foreach (PadControls button in Enum.GetValues<PadControls>().Where(button => button != PadControls.None))
        {
            var controls = new ControlSettings();
            string name = Engine.Core.Editor.ControlsMenu.FindPressed(button)!;
            Assert.Null(controls.Bind("controller", name, "zoom"));
            Assert.Equal(PlayerButtons.Zoom, controls.ReadPad(Pad(button), false).Buttons);
        }

        // Of two pressed on the same frame, the first in the list is taken.
        Assert.Equal("a", Engine.Core.Editor.ControlsMenu.FindPressed(PadControls.A | PadControls.Y));
    }

    [Theory]
    [InlineData("default", PlayerButtons.Fire, PlayerButtons.Grenade, PlayerButtons.Melee, PlayerButtons.Zoom)]
    [InlineData("southpaw", PlayerButtons.Grenade, PlayerButtons.Fire, PlayerButtons.Melee, PlayerButtons.Zoom)]
    [InlineData("boxer", PlayerButtons.Fire, PlayerButtons.Melee, PlayerButtons.Grenade, PlayerButtons.Zoom)]
    [InlineData("Green Thumb", PlayerButtons.Fire, PlayerButtons.Grenade, PlayerButtons.Zoom, PlayerButtons.Melee)]
    public void TheButtons_CanBeAnyOfHalo2sFourLayouts(
        string layout, PlayerButtons rightTrigger, PlayerButtons leftTrigger, PlayerButtons b, PlayerButtons rightStick)
    {
        var controls = new ControlSettings();
        Assert.Null(controls.SetButtons(layout));
        PlayerButtons Press(PadControls button) => controls.ReadPad(Pad(button), false).Buttons;
        Assert.Equal((rightTrigger, leftTrigger, b, rightStick), (Press(PadControls.RightTrigger), Press(PadControls.LeftTrigger), Press(PadControls.B), Press(PadControls.RightStick)));

        // The rest are the same in all four, and so are the keys.
        Assert.Equal((PlayerButtons.Jump, PlayerButtons.SwapWeapon, PlayerButtons.Crouch), (Press(PadControls.A), Press(PadControls.Y), Press(PadControls.LeftStick)));
        Assert.Contains(controls.Keys, key => key is { Key: Hexa.NET.ImGui.ImGuiKey.F, Action: ControlAction.Melee });
        Assert.Contains(controls.Keys, key => key is { Key: Hexa.NET.ImGui.ImGuiKey.Z, Action: ControlAction.Zoom });
        Assert.Contains("no button layout", controls.SetButtons("goofy"));

        // It is kept in the file as what each button does, and read back it is still that layout by name.
        var read = new ControlSettings();
        Assert.Empty(read.Read(controls.Write()));
        Assert.Equal(controls.FindButtons(), read.FindButtons());
        Assert.NotNull(read.FindButtons());

        // One button changed by hand, and it is none of the four.
        Assert.Null(read.Bind("controller", "dpad_up", "jump"));
        Assert.Null(read.FindButtons());
    }

    [Theory]
    [InlineData("default", 0.5f, 0.6f, -0.2f, 0.3f)]
    [InlineData("southpaw", -0.2f, 0.3f, 0.5f, 0.6f)]
    [InlineData("legacy", -0.2f, 0.6f, 0.5f, 0.3f)]
    [InlineData("Legacy Southpaw", 0.5f, 0.3f, -0.2f, 0.6f)]
    public void TheSticks_CanBeAnyOfHalosFourLayouts(string layout, float moveX, float moveY, float lookX, float lookY)
    {
        // The left stick is at (0.5, 0.6) and the right at (-0.2, 0.3).
        var controls = new ControlSettings();
        controls.SetDeadZone(0);
        Assert.Null(controls.SetSticks(layout));
        (Vector2 move, Vector2 look, _, _) = controls.ReadPad(Pad(PadControls.None, new Vector2(0.5f, 0.6f), new Vector2(-0.2f, 0.3f)), false);
        Assert.Equal((new Vector2(moveX, moveY), new Vector2(lookX, lookY)), (move, look));
        Assert.Contains("no stick layout", controls.SetSticks("goofy"));

        // It is kept in the file by name.
        var read = new ControlSettings();
        Assert.Empty(read.Read(controls.Write()));
        Assert.Equal(controls.Sticks, read.Sticks);
    }

    [Fact]
    public void ADeadZone_SwallowsASmallPush_AndWorksUpFromNothingPastIt()
    {
        var controls = new ControlSettings();
        Assert.Equal(ControlSettings.UsualDeadZone, controls.DeadZone);
        Assert.Null(controls.SetDeadZone(0.2f));
        Vector2 Look(float x, float y) => controls.ReadPad(Pad(PadControls.None, default, new Vector2(x, y)), false).Look;
        Assert.Equal(Vector2.Zero, Look(0.15f, 0.1f));
        Assert.Equal(0, Look(0.2f, 0).X, 0.0001f);
        Assert.Equal(0.5f, Look(0.6f, 0).X, 0.0001f);
        Assert.Equal(1, Look(1, 0).X, 0.0001f);

        // It is measured from the middle whichever way the stick goes, so a diagonal is not swallowed sooner.
        Assert.Equal(0.5f, Look(0.6f * 0.6f, 0.6f * 0.8f).Length(), 0.0001f);

        // It is kept in the file, and a number that makes no sense is refused.
        Assert.Null(controls.SetDeadZone(5));
        Assert.Equal(ControlSettings.MostDeadZone, controls.DeadZone);
        Assert.Contains("number", controls.SetDeadZone(float.NaN));
        var read = new ControlSettings();
        Assert.Single(read.Read("""{ "controller": { "dead_zone": 3 } }"""));
        Assert.Equal(ControlSettings.UsualDeadZone, read.DeadZone);
        Assert.Empty(read.Read("""{ "controller": { "dead_zone": 0.3 } }"""));
        Assert.Equal(0.3f, read.DeadZone);
    }

    // ---- The file ----

    [Fact]
    public void WhatIsWritten_ReadsBackTheSame()
    {
        var controls = new ControlSettings();
        controls.SetSensitivity("controller", 6, 4.5f);
        controls.SetSensitivity("mouse", 2, 8);
        controls.SetInverted(true);
        controls.Bind("controller", "back", "swap_weapon");
        controls.Unbind("controller", "y");
        controls.Bind("keyboard", "UpArrow", "move_forward");
        controls.Unbind("mouse", "right");
        string written = controls.Write();

        var read = new ControlSettings();
        Assert.Empty(read.Read(written));
        Assert.Equal(written, read.Write());
        Assert.Equal(PlayerButtons.None, read.ReadPad(Pad(PadControls.Y), false).Buttons);
        Assert.Equal(PlayerButtons.SwapWeapon, read.ReadPad(Pad(PadControls.Back), false).Buttons);
    }

    [Fact]
    public void WhatAFileLeavesOut_StaysAsItStarts_ButAListOfButtonsIsTakenWhole()
    {
        var controls = new ControlSettings();
        Assert.Empty(controls.Read("""
            {
              // Comments and a comma too many are allowed, since this is edited by hand.
              "controller": { "horizontal_sensitivity": 5, "buttons": { "a": "fire", } },
            }
            """));
        Assert.Equal(new Vector2(5, 3), controls.StickSensitivity);
        Assert.Equal(new Vector2(3, 3), controls.MouseSensitivity);
        Assert.Equal(PlayerButtons.Fire, controls.ReadPad(Pad(PadControls.A), false).Buttons);

        // The list said nothing of the triggers, so they do nothing now. The keys were not listed at all, so they are as ever.
        Assert.Equal(PlayerButtons.None, controls.ReadPad(Pad(PadControls.RightTrigger | PadControls.B), false).Buttons);
        Assert.Contains((ImGuiKey.W, ControlAction.MoveForward), controls.Keys);
    }

    [Fact]
    public void WhatMakesNoSense_IsSkippedAndReported_AndABrokenFileChangesNothing()
    {
        var controls = new ControlSettings();
        controls.Bind("controller", "b", "jump");
        string before = controls.Write();
        Assert.Single(controls.Read("{ this is not a file of settings"));
        Assert.Single(controls.Read("[1, 2]"));
        Assert.Equal(before, controls.Write());

        IReadOnlyList<string> problems = controls.Read("""
            {
              "mouse": { "horizontal_sensitivity": 40, "invert_look": "yes" },
              "controller": { "buttons": { "a": "jump", "q": "fire", "b": 3, "x": "dance" } },
              "keyboard": { "W": "move_forward", "Nowhere": "jump" }
            }
            """);
        Assert.Equal(6, problems.Count);
        Assert.Equal((new Vector2(3, 3), false), (controls.MouseSensitivity, controls.IsMouseInverted));
        Assert.Equal(PlayerButtons.Jump, controls.ReadPad(Pad(PadControls.A), false).Buttons);
        Assert.Equal([(ImGuiKey.W, ControlAction.MoveForward)], controls.Keys);
    }

    [Fact]
    public void TheFile_IsMadeWhenThereIsNone_WrittenWhenSomethingChanges_AndReadAgainWhenItIsEdited()
    {
        string path = Path.Combine(_folder, "controls.json");
        var said = new List<string>();
        ControlSettings controls = ControlSettings.Open(path, said.Add);
        controls.CheckEvery = 0;
        Assert.True(File.Exists(path));
        Assert.Equal(new ControlSettings().Write(), File.ReadAllText(path));

        // A change from the console is written at the next frame.
        controls.Bind("controller", "b", "jump");
        Assert.True(controls.IsUnsaved);
        controls.Keep(said.Add);
        Assert.False(controls.IsUnsaved);
        Assert.Contains("\"b\": \"jump\"", File.ReadAllText(path));

        // Another program, or the same one next time, starts from the file.
        Assert.Equal(PlayerButtons.Jump, ControlSettings.Open(path).ReadPad(Pad(PadControls.B), false).Buttons);

        // Edited by hand while the game runs, it is read again.
        File.WriteAllText(path, """{ "controller": { "vertical_sensitivity": 9 } }""");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(5));
        controls.Keep(said.Add);
        Assert.Equal(new Vector2(3, 9), controls.StickSensitivity);
        Assert.Contains(said, line => line.StartsWith("Read the controls again", StringComparison.Ordinal));

        // With nowhere to keep them, they still work.
        ControlSettings loose = ControlSettings.Open(null);
        loose.Bind("controller", "b", "jump");
        loose.Keep();
        Assert.False(loose.IsUnsaved);
    }

    // ---- The console ----

    [Fact]
    public void TheConsole_ChangesTheControls_AndNothingInTheLevel()
    {
        using var level = new TestLevel();
        level.AddFloor();
        World world = level.Start();
        var output = (TextScriptOutput)world.Output;
        var controls = new ControlSettings();
        output.Controls = controls;
        ulong before = world.Checksum();
        Assert.Null(world.Evaluate("""(bind "controller" "b" "jump")""").Error);
        Assert.Null(world.Evaluate("""(unbind "controller" "a")""").Error);
        Assert.Null(world.Evaluate("""(look_sensitivity "controller" 6 4)""").Error);
        Assert.Null(world.Evaluate("(player0_look_invert_pitch true)").Error);
        Assert.Null(world.Evaluate("(controller_dead_zone 0.25)").Error);
        Assert.Null(world.Evaluate("""(controller_stick_layout "legacy")""").Error);
        Assert.Equal((0.25f, StickLayout.Legacy), (controls.DeadZone, controls.Sticks));
        Assert.Equal(PlayerButtons.Jump, controls.ReadPad(Pad(PadControls.B), false).Buttons);
        Assert.Equal(PlayerButtons.None, controls.ReadPad(Pad(PadControls.A), false).Buttons);
        Assert.Equal((new Vector2(6, 4), true, true), (controls.StickSensitivity, controls.IsStickInverted, controls.IsMouseInverted));
        Assert.Equal(before, world.Checksum());

        // What is wrong with a name is said, and the script carries on.
        Assert.Null(world.Evaluate("""(bind "controller" "z" "jump")""").Error);
        Assert.Contains("has no 'z'", level.Log.ToString());
        Assert.Null(world.Evaluate("(print_binds)").Error);
        Assert.Contains("controller b: jump", level.Log.ToString());
        Assert.Contains("controller: sensitivity 6 across and 4 up and down, inverted, sticks legacy, dead zone 0.25", level.Log.ToString());

        // Where nobody is at the controls, such as in Tool, there is nothing to change.
        output.Controls = null;
        Assert.Null(world.Evaluate("""(bind "controller" "b" "melee")""").Error);
        Assert.Contains("Nobody is at the controls here.", level.Log.ToString());
    }
}
