using System.Numerics;
using Engine.Core.Rendering;
using Hexa.NET.ImGui;

namespace Engine.Core.Editor;

/// <summary>
/// A window for the player's controls: how fast looking is, which stick and which
/// button does what, and what each key does. It changes the same settings the console's
/// verbs do, and they are written to the same file. Nothing here is part of a level.
/// </summary>
public sealed class ControlsMenu
{
    private static readonly ControlAction[] Actions = [.. Enum.GetValues<ControlAction>().Where(action => action != ControlAction.None)];

    // The control that is waiting for a key or a button to be pressed for it, or none.
    private ControlAction _waitingFor;
    private string? _problem;

    // The controller buttons that were down on the last frame, so that only a new press counts.
    private PadControls _padWasDown;

    /// <summary>True while the window is showing. Whoever owns the window lets go of the mouse and stops the game while it is.</summary>
    public bool IsOpen { get; set; }

    /// <summary>Draws the window, if it is open, and acts on whatever was changed in it.</summary>
    /// <param name="padDown">Which of the controller's buttons are down now, so that one can be given a control by pressing it.</param>
    public void Draw(ControlSettings controls, PadControls padDown = PadControls.None)
    {
        PadControls pressed = padDown & ~_padWasDown;
        _padWasDown = padDown;
        if (!IsOpen)
        {
            _waitingFor = ControlAction.None;
            return;
        }

        if (_waitingFor != ControlAction.None && FindPressed(pressed) is string button)
        {
            // The first controller button pressed since it was asked for. It does only this from now on.
            _problem = controls.Bind("controller", button, ControlSettings.ToName(_waitingFor));
            _waitingFor = ControlAction.None;
        }

        bool isOpen = true;
        ImGui.SetNextWindowSize(Ui.Size(560, 680), ImGuiCond.FirstUseEver);
        if (ImGui.Begin("Controls", ref isOpen))
        {
            DrawLooking(controls);
            ImGui.Separator();
            DrawLayouts(controls);
            ImGui.Separator();
            DrawKeys(controls);
            ImGui.Separator();
            DrawButtons(controls, "Mouse", "mouse", ControlSettings.MouseButtonNames, controls.FindMouse);
            DrawButtons(controls, "Controller buttons", "controller", ControlSettings.PadButtonNames, controls.FindPad);
            ImGui.Separator();
            if (ImGui.Button("Put everything back as it started"))
            {
                controls.Reset();
                _problem = null;
            }

            if (_problem is not null)
            {
                ImGui.TextWrapped(_problem);
            }
        }

        ImGui.End();
        IsOpen = isOpen;
    }

    private void DrawLooking(ControlSettings controls)
    {
        ImGui.Text("Looking");
        Vector2 mouse = controls.MouseSensitivity;
        Vector2 stick = controls.StickSensitivity;
        bool changed = ImGui.SliderFloat("Mouse, across", ref mouse.X, ControlSettings.LeastSensitivity, ControlSettings.MostSensitivity, "%.1f");
        changed |= ImGui.SliderFloat("Mouse, up and down", ref mouse.Y, ControlSettings.LeastSensitivity, ControlSettings.MostSensitivity, "%.1f");
        if (changed)
        {
            _problem = controls.SetSensitivity("mouse", mouse.X, mouse.Y);
        }

        changed = ImGui.SliderFloat("Controller, across", ref stick.X, ControlSettings.LeastSensitivity, ControlSettings.MostSensitivity, "%.1f");
        changed |= ImGui.SliderFloat("Controller, up and down", ref stick.Y, ControlSettings.LeastSensitivity, ControlSettings.MostSensitivity, "%.1f");
        if (changed)
        {
            _problem = controls.SetSensitivity("controller", stick.X, stick.Y);
        }

        bool isInverted = controls.IsMouseInverted;
        if (ImGui.Checkbox("Pushing up looks down", ref isInverted))
        {
            controls.SetInverted(isInverted);
        }

        float deadZone = controls.DeadZone;
        if (ImGui.SliderFloat("Stick dead zone", ref deadZone, 0, ControlSettings.MostDeadZone, "%.2f"))
        {
            _problem = controls.SetDeadZone(deadZone);
        }
    }

    private void DrawLayouts(ControlSettings controls)
    {
        ImGui.Text("Controller layouts");
        if (ImGui.BeginCombo("Sticks", ControlSettings.ToName(controls.Sticks)))
        {
            foreach (StickLayout layout in Enum.GetValues<StickLayout>())
            {
                if (ImGui.Selectable(ControlSettings.ToName(layout), layout == controls.Sticks))
                {
                    _problem = controls.SetSticks(layout.ToString());
                }
            }

            ImGui.EndCombo();
        }

        // One changed by hand, button by button, is none of the named ones.
        ButtonLayout? buttons = controls.FindButtons();
        if (ImGui.BeginCombo("Buttons", buttons is ButtonLayout named ? ControlSettings.ToName(named) : "your own"))
        {
            foreach (ButtonLayout layout in Enum.GetValues<ButtonLayout>())
            {
                if (ImGui.Selectable(ControlSettings.ToName(layout), layout == buttons))
                {
                    _problem = controls.SetButtons(layout.ToString());
                }
            }

            ImGui.EndCombo();
        }
    }

    private void DrawKeys(ControlSettings controls)
    {
        ImGui.Text("Keys and buttons");
        ImGui.TextDisabled("Click one to take it off. Add puts on the next key, mouse button or controller button you press.");
        foreach (ControlAction action in Actions)
        {
            ImGui.PushID((int)action);
            ImGui.Text(ControlSettings.ToName(action));
            ImGui.SameLine(Ui.Size(140));
            foreach ((ImGuiKey key, ControlAction does) in controls.Keys.ToArray())
            {
                if (does == action)
                {
                    if (ImGui.SmallButton(key.ToString()))
                    {
                        _problem = controls.Unbind("keyboard", key.ToString());
                    }

                    ImGui.SameLine();
                }
            }

            DrawHeld(controls, action, "mouse", ControlSettings.MouseButtonNames, controls.FindMouse);
            DrawHeld(controls, action, "controller", ControlSettings.PadButtonNames, controls.FindPad);
            if (_waitingFor == action)
            {
                ImGui.TextDisabled("press a key or a button, or Escape to leave it");
                TakeKey(controls);
            }
            else if (ImGui.SmallButton("Add"))
            {
                _waitingFor = action;
            }

            ImGui.PopID();
        }
    }

    /// <summary>The name of the lowest controller button among those just pressed, or null.</summary>
    internal static string? FindPressed(PadControls pressed) =>
        pressed == PadControls.None ? null : ControlSettings.PadButtonNames[System.Numerics.BitOperations.TrailingZeroCount((int)pressed)];

    /// <summary>The buttons of a mouse or a controller that do a control, each of which a click takes off.</summary>
    private void DrawHeld(ControlSettings controls, ControlAction action, string device, IReadOnlyList<string> names, Func<int, ControlAction> find)
    {
        for (int i = 0; i < names.Count; i++)
        {
            if (find(i) == action)
            {
                if (ImGui.SmallButton($"{device} {names[i]}"))
                {
                    _problem = controls.Unbind(device, names[i]);
                }

                ImGui.SameLine();
            }
        }
    }

    /// <summary>
    /// Gives the control that is waiting the first key or mouse button pressed since it was asked for.
    /// Escape gives it nothing. A controller's button is taken where the window is drawn.
    /// </summary>
    private void TakeKey(ControlSettings controls)
    {
        if (ImGui.IsKeyPressed(ImGuiKey.Escape, false))
        {
            _waitingFor = ControlAction.None;
            return;
        }

        // The right and middle buttons and the wheel. The left one is how this window is worked, so it is
        // only given a control from the mouse's own list below.
        (ImGuiKey Key, string Name)[] mouse = [(ImGuiKey.MouseRight, "right"), (ImGuiKey.MouseMiddle, "middle"), (ImGuiKey.MouseWheelY, "wheel")];
        foreach ((ImGuiKey key, string name) in mouse)
        {
            if (ImGui.IsKeyPressed(key, false))
            {
                _problem = controls.Bind("mouse", name, ControlSettings.ToName(_waitingFor));
                _waitingFor = ControlAction.None;
                return;
            }
        }

        for (ImGuiKey key = ImGuiKey.NamedKeyBegin; key < ImGuiKey.NamedKeyEnd; key++)
        {
            // Only the keyboard: the mouse and the controller have lists of their own below.
            if (key is >= ImGuiKey.GamepadStart and <= ImGuiKey.GamepadRStickDown or >= ImGuiKey.MouseLeft and <= ImGuiKey.MouseWheelY
                || !ImGui.IsKeyPressed(key, false))
            {
                continue;
            }

            string? problem = controls.Bind("keyboard", key.ToString(), ControlSettings.ToName(_waitingFor));
            if (problem is null)
            {
                (_waitingFor, _problem) = (ControlAction.None, null);
                return;
            }

            // A key it has no name for, such as a modifier seen twice. It keeps waiting.
            _problem = problem;
        }
    }

    private void DrawButtons(ControlSettings controls, string title, string device, IReadOnlyList<string> names, Func<int, ControlAction> find)
    {
        Theme.PushSection();
        bool isOpen = ImGui.CollapsingHeader(title);
        Theme.PopSection();
        if (!isOpen)
        {
            return;
        }

        for (int i = 0; i < names.Count; i++)
        {
            ControlAction now = find(i);
            ImGui.SetNextItemWidth(Ui.Size(180));
            if (!ImGui.BeginCombo($"{names[i]}##{device}", now == ControlAction.None ? "nothing" : ControlSettings.ToName(now)))
            {
                continue;
            }

            if (ImGui.Selectable("nothing", now == ControlAction.None))
            {
                _problem = controls.Unbind(device, names[i]);
            }

            foreach (ControlAction action in Actions)
            {
                if (ImGui.Selectable(ControlSettings.ToName(action), action == now))
                {
                    _problem = controls.Bind(device, names[i], ControlSettings.ToName(action));
                }
            }

            ImGui.EndCombo();
        }
    }
}
