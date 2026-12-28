using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Engine.Core.Simulation;
using Hexa.NET.ImGui;

namespace Engine.Core.Rendering;

/// <summary>The buttons of a controller, by where they are on one. A trigger counts as a button once it is pulled half way.</summary>
[Flags]
public enum PadControls
{
    None = 0,
    A = 1 << 0,
    B = 1 << 1,
    X = 1 << 2,
    Y = 1 << 3,
    LeftStick = 1 << 4,
    RightStick = 1 << 5,
    LeftShoulder = 1 << 6,
    RightShoulder = 1 << 7,
    LeftTrigger = 1 << 8,
    RightTrigger = 1 << 9,
    DpadUp = 1 << 10,
    DpadDown = 1 << 11,
    DpadLeft = 1 << 12,
    DpadRight = 1 << 13,
    Start = 1 << 14,
    Back = 1 << 15,
}

/// <summary>What a controller is doing right now, read by whichever program has the window.</summary>
/// <param name="LeftStick">Right and up, each from -1 to 1.</param>
/// <param name="Down">The buttons held, and the triggers pulled.</param>
public readonly record struct PadState(bool IsConnected, Vector2 LeftStick, Vector2 RightStick, PadControls Down);

/// <summary>What a button or a key can be made to do.</summary>
public enum ControlAction
{
    None,
    Fire,
    Grenade,
    Jump,
    Melee,

    /// <summary>Pick up, get in or use if there is something to. Otherwise reload. This is what X does on Halo's controller.</summary>
    Action,
    Reload,
    PickUp,
    SwapWeapon,
    Crouch,
    Flashlight,
    Zoom,
    MoveForward,
    MoveBack,
    MoveLeft,
    MoveRight,
}

/// <summary>
/// Which button does what, as a named set. These are Halo 2's four. Each is the default with a few buttons
/// changed.
/// </summary>
public enum ButtonLayout
{
    /// <summary>The right trigger fires, the left throws a grenade, B is a melee, and clicking the right stick zooms.</summary>
    Default,
    /// <summary>The triggers the other way round.</summary>
    Southpaw,
    /// <summary>The left trigger is a melee, and B throws a grenade.</summary>
    Boxer,
    /// <summary>Clicking the right stick is a melee, and B zooms.</summary>
    GreenThumb,
}

/// <summary>Which stick does what. These are the four that Halo: Combat Evolved offers on a controller.</summary>
public enum StickLayout
{
    /// <summary>The left stick moves and the right one looks.</summary>
    Default,
    /// <summary>The right stick moves and the left one looks.</summary>
    Southpaw,
    /// <summary>The left stick walks forward and back and turns. The right one looks up and down and steps sideways.</summary>
    Legacy,
    /// <summary>Legacy with the sticks the other way round.</summary>
    LegacySouthpaw,
}

/// <summary>The actions whose buttons are held right now.</summary>
public struct ActionSet
{
    private int _held;

    public void Add(ControlAction action) => _held |= 1 << (int)action;

    public readonly bool Has(ControlAction action) => (_held & (1 << (int)action)) != 0;

    /// <summary>Turns the actions into what the player's biped is told.</summary>
    /// <param name="hasAction">True if there is something here to pick up, get in or use.</param>
    /// <returns>Moving, right and forward, from keys held, and the buttons.</returns>
    public readonly (Vector2 Move, PlayerButtons Buttons) ToInput(bool hasAction)
    {
        PlayerButtons buttons = PlayerButtons.None;
        buttons |= Has(ControlAction.Fire) ? PlayerButtons.Fire : PlayerButtons.None;
        buttons |= Has(ControlAction.Grenade) ? PlayerButtons.Grenade : PlayerButtons.None;
        buttons |= Has(ControlAction.Jump) ? PlayerButtons.Jump : PlayerButtons.None;
        buttons |= Has(ControlAction.Melee) ? PlayerButtons.Melee : PlayerButtons.None;
        buttons |= Has(ControlAction.Action) ? hasAction ? PlayerButtons.PickUp : PlayerButtons.Reload : PlayerButtons.None;
        buttons |= Has(ControlAction.Reload) ? PlayerButtons.Reload : PlayerButtons.None;
        buttons |= Has(ControlAction.PickUp) ? PlayerButtons.PickUp : PlayerButtons.None;
        buttons |= Has(ControlAction.SwapWeapon) ? PlayerButtons.SwapWeapon : PlayerButtons.None;
        buttons |= Has(ControlAction.Crouch) ? PlayerButtons.Crouch : PlayerButtons.None;
        buttons |= Has(ControlAction.Flashlight) ? PlayerButtons.Flashlight : PlayerButtons.None;
        buttons |= Has(ControlAction.Zoom) ? PlayerButtons.Zoom : PlayerButtons.None;
        var move = new Vector2(
            (Has(ControlAction.MoveRight) ? 1 : 0) - (Has(ControlAction.MoveLeft) ? 1 : 0),
            (Has(ControlAction.MoveForward) ? 1 : 0) - (Has(ControlAction.MoveBack) ? 1 : 0));
        return (move, buttons);
    }
}

/// <summary>
/// How the player likes their controls: how fast the mouse and the stick turn the
/// view, whether up is down, and which button, key and mouse button does what. It is
/// kept in a file of the player's own, not in a tag, since it is theirs and not the
/// game's. Halo keeps the same things in a player's profile.
///
/// None of it is in the simulation. Everything here only changes the input that is
/// made, and that input is what a replay plays. The stick's sensitivity is the one
/// thing the simulation needs, so it travels with each tick's input.
/// </summary>
public sealed class ControlSettings
{
    /// <summary>Sensitivity goes from 1 to 10, as Halo's does, and starts at 3, as Halo's does.</summary>
    public const float LeastSensitivity = 1;
    public const float MostSensitivity = 10;
    public const float UsualSensitivity = 3;

    private const int FileVersion = 1;

    private static readonly string[] PadNames =
    [
        "a", "b", "x", "y", "left_stick", "right_stick", "left_shoulder", "right_shoulder",
        "left_trigger", "right_trigger", "dpad_up", "dpad_down", "dpad_left", "dpad_right", "start", "back",
    ];

    private static readonly string[] MouseNames = ["left", "right", "middle", "wheel"];

    private readonly ControlAction[] _pad = new ControlAction[PadNames.Length];
    private readonly ControlAction[] _mouse = new ControlAction[MouseNames.Length];
    private readonly List<(ImGuiKey Key, ControlAction Action)> _keys = [];
    private string? _path;
    private DateTime _fileTime;
    private long _checkedAt;

    /// <summary>How often the file is looked at for changes, in milliseconds.</summary>
    internal int CheckEvery { get; set; } = 1000;

    public ControlSettings() => Reset();

    /// <summary>How sensitive the mouse is to either side, and up and down, each from 1 to 10.</summary>
    public Vector2 MouseSensitivity { get; private set; }

    /// <summary>The same for a controller's stick.</summary>
    public Vector2 StickSensitivity { get; private set; }

    /// <summary>True if pushing the mouse away looks down.</summary>
    public bool IsMouseInverted { get; private set; }

    /// <summary>True if pushing the stick up looks down.</summary>
    public bool IsStickInverted { get; private set; }

    /// <summary>Which stick moves and which looks.</summary>
    public StickLayout Sticks { get; private set; }

    /// <summary>
    /// How far a stick has to be pushed before it does anything, from 0 to 0.9 of the way. Past that it works up
    /// smoothly from nothing, so there is no jump. A worn stick that drifts needs more. As in Halo it is taken
    /// from each of the stick's two directions by itself, so a push that is nearly straight comes out exactly
    /// straight: that steadies an aim along a wall.
    /// </summary>
    public float DeadZone { get; private set; }

    /// <summary>Halo's own: 9,000 of the 32,767 a stick reads at full tilt. The player can set another.</summary>
    public const float UsualDeadZone = 0.27f;

    /// <summary>How near the diagonal the stick that walks and turns must be, on a legacy layout, for the weaker of its two directions to count in full. Halo's, in degrees.</summary>
    public const float LegacyWalkFade = 35;

    /// <summary>The same for the legacy layouts' other stick, which looks up and down and steps sideways.</summary>
    public const float LegacyLookFade = 10;
    public const float MostDeadZone = 0.9f;

    /// <summary>True if something has changed that the file does not have yet.</summary>
    public bool IsUnsaved { get; private set; }

    /// <summary>The keys that do something.</summary>
    public IReadOnlyList<(ImGuiKey Key, ControlAction Action)> Keys => _keys;

    /// <summary>The names of a controller's buttons, in the order <see cref="FindPad"/> counts them.</summary>
    public static IReadOnlyList<string> PadButtonNames => PadNames;

    /// <summary>The names of a mouse's buttons, in the order <see cref="FindMouse"/> counts them.</summary>
    public static IReadOnlyList<string> MouseButtonNames => MouseNames;

    /// <summary>What a controller's button does, by its place in <see cref="PadButtonNames"/>.</summary>
    public ControlAction FindPad(int button) => _pad[button];

    /// <summary>What a mouse button does: 0 is the left, 1 the right, 2 the middle and 3 the wheel.</summary>
    public ControlAction FindMouse(int button) => _mouse[button];

    /// <summary>
    /// How many times as fast a sensitivity turns the view with the mouse: 3 leaves it as it is, 1 is
    /// half as fast and 10 is nearly three times as fast. The steps are Ring's own.
    /// </summary>
    public static float ToSpeed(float sensitivity) =>
        0.25f + 0.25f * Math.Clamp(sensitivity, LeastSensitivity, MostSensitivity);

    /// <summary>
    /// The same for a controller's stick, by Halo's table: each step is a sixth of the usual speed, so 1 is
    /// two thirds as fast as 3 and 10 is a little over twice as fast. In Halo that is 80° a second to 260°.
    /// </summary>
    public static float ToStickSpeed(float sensitivity) =>
        (3 + Math.Clamp(sensitivity, LeastSensitivity, MostSensitivity)) / 6;

    /// <summary>How many times as fast the mouse turns the view, to either side and up and down.</summary>
    public Vector2 MouseSpeed => new(ToSpeed(MouseSensitivity.X), ToSpeed(MouseSensitivity.Y));

    /// <summary>The same for the stick. This goes into each tick's input, for the simulation to turn the view by.</summary>
    public Vector2 StickSpeed => new(ToStickSpeed(StickSensitivity.X), ToStickSpeed(StickSensitivity.Y));

    /// <summary>Puts everything back as it starts: a layout close to Halo: Combat Evolved's.</summary>
    public void Reset()
    {
        (MouseSensitivity, StickSensitivity) = (new Vector2(UsualSensitivity), new Vector2(UsualSensitivity));
        (IsMouseInverted, IsStickInverted, Sticks, DeadZone) = (false, false, StickLayout.Default, UsualDeadZone);
        FillPad(_pad, ButtonLayout.Default);
        Array.Clear(_mouse);
        _keys.Clear();
        (_mouse[0], _mouse[1], _mouse[3]) = (ControlAction.Fire, ControlAction.Grenade, ControlAction.SwapWeapon);
        _keys.AddRange(
        [
            (ImGuiKey.W, ControlAction.MoveForward), (ImGuiKey.S, ControlAction.MoveBack),
            (ImGuiKey.A, ControlAction.MoveLeft), (ImGuiKey.D, ControlAction.MoveRight),
            (ImGuiKey.Space, ControlAction.Jump), (ImGuiKey.R, ControlAction.Reload),
            (ImGuiKey.G, ControlAction.Grenade), (ImGuiKey.Q, ControlAction.SwapWeapon),
            (ImGuiKey.E, ControlAction.PickUp), (ImGuiKey.F, ControlAction.Melee),
            (ImGuiKey.LeftCtrl, ControlAction.Crouch), (ImGuiKey.C, ControlAction.Crouch),
            (ImGuiKey.V, ControlAction.Flashlight), (ImGuiKey.Z, ControlAction.Zoom),
        ]);
        IsUnsaved = true;
    }

    // ---- Changing them ----

    /// <summary>
    /// Makes a button or a key do something, in place of whatever it did. The same
    /// thing may be on several buttons. This is Halo's <c>bind</c>.
    /// </summary>
    /// <param name="device"><c>controller</c>, <c>keyboard</c> or <c>mouse</c>.</param>
    /// <param name="button">Such as <c>a</c>, <c>left_trigger</c>, <c>Space</c> or <c>wheel</c>.</param>
    /// <param name="action">Such as <c>jump</c>. <c>none</c> makes it do nothing.</param>
    /// <returns>What is wrong with it, or null if it is done.</returns>
    public string? Bind(string device, string button, string action)
    {
        if (!TryFindAction(action, out ControlAction what))
        {
            return $"There is no control called '{action}'. They are: {string.Join(", ", ActionNames())}.";
        }

        switch (Simplify(device))
        {
            case "controller":
                int pad = Find(PadNames, button);
                if (pad < 0)
                {
                    return $"A controller has no '{button}'. It has: {string.Join(", ", PadNames)}.";
                }

                _pad[pad] = what;
                break;
            case "mouse":
                int mouse = Find(MouseNames, button);
                if (mouse < 0)
                {
                    return $"A mouse has no '{button}'. It has: {string.Join(", ", MouseNames)}.";
                }

                if (what is >= ControlAction.MoveForward && mouse == 3)
                {
                    return "The wheel cannot be held, so it cannot move you.";
                }

                _mouse[mouse] = what;
                break;
            case "keyboard":
                if (!TryFindKey(button, out ImGuiKey key))
                {
                    return $"There is no key called '{button}'. Keys are named as in W, Space, LeftCtrl, F1, Keypad0 and UpArrow.";
                }

                _keys.RemoveAll(bound => bound.Key == key);
                if (what != ControlAction.None)
                {
                    _keys.Add((key, what));
                }

                break;
            default:
                return $"There is no device called '{device}'. They are: controller, keyboard, mouse.";
        }

        IsUnsaved = true;
        return null;
    }

    /// <summary>Makes a button or a key do nothing. This is Halo's <c>unbind</c>.</summary>
    public string? Unbind(string device, string button) => Bind(device, button, "none");

    /// <summary>Sets how sensitive the mouse or the stick is, each way from 1 to 10.</summary>
    /// <param name="device"><c>controller</c> or <c>mouse</c>.</param>
    public string? SetSensitivity(string device, float horizontal, float vertical)
    {
        var both = new Vector2(
            Math.Clamp(horizontal, LeastSensitivity, MostSensitivity), Math.Clamp(vertical, LeastSensitivity, MostSensitivity));
        if (!float.IsFinite(horizontal) || !float.IsFinite(vertical))
        {
            return "A sensitivity is a number from 1 to 10.";
        }

        switch (Simplify(device))
        {
            case "controller":
                StickSensitivity = both;
                break;
            case "mouse":
                MouseSensitivity = both;
                break;
            default:
                return $"'{device}' has no sensitivity. Give controller or mouse.";
        }

        IsUnsaved = true;
        return null;
    }

    /// <summary>Sets how far a stick has to be pushed before it does anything, from 0 to 0.9.</summary>
    public string? SetDeadZone(float deadZone)
    {
        if (!float.IsFinite(deadZone))
        {
            return "A dead zone is a number from 0 to 0.9.";
        }

        (DeadZone, IsUnsaved) = (Math.Clamp(deadZone, 0, MostDeadZone), true);
        return null;
    }

    /// <summary>Sets which stick does what, by name: <c>default</c>, <c>southpaw</c>, <c>legacy</c> or <c>legacy_southpaw</c>.</summary>
    public string? SetSticks(string layout)
    {
        string simple = Simplify(layout);
        foreach (StickLayout candidate in Enum.GetValues<StickLayout>())
        {
            if (Simplify(candidate.ToString()) == simple)
            {
                (Sticks, IsUnsaved) = (candidate, true);
                return null;
            }
        }

        return $"There is no stick layout called '{layout}'. They are: {string.Join(", ", Enum.GetValues<StickLayout>().Select(ToName))}.";
    }

    /// <summary>
    /// Sets what every button of a controller does, by the name of one of Halo 2's layouts: <c>default</c>,
    /// <c>southpaw</c>, <c>boxer</c> or <c>green_thumb</c>. Keys and the mouse are left as they are.
    /// </summary>
    public string? SetButtons(string layout)
    {
        string simple = Simplify(layout);
        foreach (ButtonLayout candidate in Enum.GetValues<ButtonLayout>())
        {
            if (Simplify(candidate.ToString()) == simple)
            {
                FillPad(_pad, candidate);
                IsUnsaved = true;
                return null;
            }
        }

        return $"There is no button layout called '{layout}'. They are: {string.Join(", ", Enum.GetValues<ButtonLayout>().Select(ToName))}.";
    }

    /// <summary>Which of Halo 2's layouts the controller's buttons are set to now, or null if they have been changed one by one into something else.</summary>
    public ButtonLayout? FindButtons()
    {
        Span<ControlAction> named = stackalloc ControlAction[_pad.Length];
        foreach (ButtonLayout candidate in Enum.GetValues<ButtonLayout>())
        {
            FillPad(named, candidate);
            if (named.SequenceEqual(_pad))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Writes out what each button does in one of Halo 2's layouts.</summary>
    private static void FillPad(Span<ControlAction> pad, ButtonLayout layout)
    {
        pad.Clear();
        Set(pad, PadControls.A, ControlAction.Jump);
        Set(pad, PadControls.B, layout switch { ButtonLayout.Boxer => ControlAction.Grenade, ButtonLayout.GreenThumb => ControlAction.Zoom, _ => ControlAction.Melee });
        Set(pad, PadControls.X, ControlAction.Action);
        Set(pad, PadControls.Y, ControlAction.SwapWeapon);
        Set(pad, PadControls.LeftStick, ControlAction.Crouch);
        Set(pad, PadControls.RightStick, layout == ButtonLayout.GreenThumb ? ControlAction.Melee : ControlAction.Zoom);
        Set(pad, PadControls.RightShoulder, ControlAction.Flashlight);

        // The directional pad walks, as a stick pushed all the way would. In Halo: Combat Evolved it stands in for the left stick.
        Set(pad, PadControls.DpadUp, ControlAction.MoveForward);
        Set(pad, PadControls.DpadDown, ControlAction.MoveBack);
        Set(pad, PadControls.DpadLeft, ControlAction.MoveLeft);
        Set(pad, PadControls.DpadRight, ControlAction.MoveRight);
        Set(pad, PadControls.RightTrigger, layout == ButtonLayout.Southpaw ? ControlAction.Grenade : ControlAction.Fire);
        Set(pad, PadControls.LeftTrigger, layout switch { ButtonLayout.Southpaw => ControlAction.Fire, ButtonLayout.Boxer => ControlAction.Melee, _ => ControlAction.Grenade });

        static void Set(Span<ControlAction> pad, PadControls control, ControlAction action) => pad[BitOperations.TrailingZeroCount((int)control)] = action;
    }

    /// <summary>Makes up look down, or not, for the mouse and the stick alike, as Halo's one setting does.</summary>
    public void SetInverted(bool isInverted)
    {
        (IsMouseInverted, IsStickInverted, IsUnsaved) = (isInverted, isInverted, true);
    }

    /// <summary>One line for each thing a button or key does, and the rest of the settings: what Halo's <c>print_binds</c> shows.</summary>
    public IEnumerable<string> Describe()
    {
        yield return string.Create(CultureInfo.InvariantCulture, $"mouse: sensitivity {MouseSensitivity.X:0.##} across and {MouseSensitivity.Y:0.##} up and down{(IsMouseInverted ? ", inverted" : "")}");
        yield return string.Create(CultureInfo.InvariantCulture, $"controller: sensitivity {StickSensitivity.X:0.##} across and {StickSensitivity.Y:0.##} up and down{(IsStickInverted ? ", inverted" : "")}, sticks {ToName(Sticks)}, dead zone {DeadZone:0.##}");
        for (int i = 0; i < _pad.Length; i++)
        {
            if (_pad[i] != ControlAction.None)
            {
                yield return $"controller {PadNames[i]}: {ToName(_pad[i])}";
            }
        }

        for (int i = 0; i < _mouse.Length; i++)
        {
            if (_mouse[i] != ControlAction.None)
            {
                yield return $"mouse {MouseNames[i]}: {ToName(_mouse[i])}";
            }
        }

        foreach ((ImGuiKey key, ControlAction action) in _keys)
        {
            yield return $"keyboard {key}: {ToName(action)}";
        }
    }

    // ---- Reading a controller ----

    /// <summary>Turns what a controller is doing into what the player is doing, by these settings.</summary>
    /// <param name="hasAction">True if there is something here to pick up, get in or use.</param>
    /// <returns>Moving and looking, each right and up from -1 to 1, the buttons, and whether the controller is in use at all.</returns>
    public (Vector2 Move, Vector2 Look, PlayerButtons Buttons, bool IsUsed) ReadPad(in PadState pad, bool hasAction)
    {
        if (!pad.IsConnected)
        {
            return (Vector2.Zero, Vector2.Zero, PlayerButtons.None, false);
        }

        ActionSet held = default;
        for (int i = 0; i < _pad.Length; i++)
        {
            if (((int)pad.Down & (1 << i)) != 0)
            {
                held.Add(_pad[i]);
            }
        }

        // In Halo's order: the dead zone, then the round reach of the stick made square. On the usual layouts
        // the stick that looks is made square a second time. On the legacy ones each stick does a little of
        // both jobs, so the weaker of its two directions fades away from the diagonal.
        (Vector2 pressed, PlayerButtons buttons) = held.ToInput(hasAction);
        (Vector2 left, Vector2 right) = (Square(Deaden(pad.LeftStick)), Square(Deaden(pad.RightStick)));
        (Vector2 move, Vector2 look) = Sticks switch
        {
            StickLayout.Southpaw => (right, Boost(left)),
            StickLayout.Legacy => Split(Fade(left, LegacyWalkFade), Fade(right, LegacyLookFade)),
            StickLayout.LegacySouthpaw => Split(Fade(right, LegacyWalkFade), Fade(left, LegacyLookFade)),
            _ => (left, Boost(right)),
        };
        look = IsStickInverted ? look with { Y = -look.Y } : look;
        bool isUsed = left != Vector2.Zero || right != Vector2.Zero || pad.Down != PadControls.None;

        // Walking is never faster than full speed, whichever way. Looking goes each way by itself.
        move += pressed;
        return (move.LengthSquared() > 1 ? Vector2.Normalize(move) : move, look, buttons, isUsed);

        // On a legacy layout one stick walks forward and back and turns, and the other looks up and down and steps sideways.
        static (Vector2 Move, Vector2 Look) Split(Vector2 walks, Vector2 looks) => (new Vector2(looks.X, walks.Y), new Vector2(walks.X, looks.Y));
    }

    /// <summary>
    /// A stick with the dead zone taken out of each of its two directions by itself: nothing inside the zone,
    /// and from nothing up to full over the rest.
    /// </summary>
    internal Vector2 Deaden(Vector2 stick)
    {
        return new Vector2(Axis(stick.X), Axis(stick.Y));

        float Axis(float value) =>
            MathF.Abs(value) <= DeadZone ? 0 : MathF.Sign(value) * Math.Min((MathF.Abs(value) - DeadZone) / (1 - DeadZone), 1);
    }

    /// <summary>
    /// Stretches the round reach of a stick to a square, as Halo does, so that pushed all the way into a corner
    /// it reads full both ways. A push straight along one direction is left as it is.
    /// </summary>
    internal static Vector2 Square(Vector2 stick)
    {
        float most = Math.Max(MathF.Abs(stick.X), MathF.Abs(stick.Y));
        return most <= 0 ? stick : Vector2.Clamp(stick * (stick.Length() / most), -Vector2.One, Vector2.One);
    }

    /// <summary>The second stretch Halo gives the stick that looks, once it is off both of its directions by a tenth.</summary>
    internal static Vector2 Boost(Vector2 stick) => MathF.Abs(stick.X) > 0.1f && MathF.Abs(stick.Y) > 0.1f ? Square(stick) : stick;

    /// <summary>
    /// Fades the weaker of a stick's two directions as the push turns away from the diagonal: all of it on the
    /// diagonal, and none once the push is so many degrees from it.
    /// </summary>
    internal static Vector2 Fade(Vector2 stick, float degrees)
    {
        (float across, float up) = (MathF.Abs(stick.X), MathF.Abs(stick.Y));
        if (across <= 0 || up <= 0)
        {
            return stick;
        }

        float fromDiagonal = 45 - MathF.Atan2(Math.Min(across, up), Math.Max(across, up)) * (180 / MathF.PI);
        float kept = Math.Clamp(1 - fromDiagonal / degrees, 0, 1);
        return across < up ? stick with { X = stick.X * kept } : stick with { Y = stick.Y * kept };
    }

    // ---- The file ----

    /// <summary>The file the player's controls are kept in, or null if there is nowhere to keep one. Game and Builder share it.</summary>
    public static string? FindFile()
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return folder.Length == 0 ? null : Path.Combine(folder, EngineInfo.Name, "controls.json");
    }

    /// <summary>
    /// Reads the player's controls from a file, and remembers the file so that
    /// <see cref="Keep"/> can write changes back and pick up edits. A file that is not
    /// there is made, with the usual controls, so that there is something to edit.
    /// </summary>
    /// <param name="path">The file, or null to keep nothing.</param>
    /// <param name="report">Told about anything in the file that made no sense.</param>
    public static ControlSettings Open(string? path, Action<string>? report = null)
    {
        var settings = new ControlSettings { _path = path };
        settings.IsUnsaved = !settings.Load(report);
        settings.Keep(report);
        return settings;
    }

    /// <summary>
    /// Call once a frame. Writes the file if something has changed here, and reads it
    /// again if it has changed on disk, which it looks for once a second. So the file
    /// can be edited while the game runs.
    /// </summary>
    public void Keep(Action<string>? report = null)
    {
        if (_path is null)
        {
            IsUnsaved = false;
            return;
        }

        try
        {
            if (IsUnsaved)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                File.WriteAllText(_path, Write());
                (_fileTime, IsUnsaved) = (File.GetLastWriteTimeUtc(_path), false);
            }
            else if (Environment.TickCount64 - _checkedAt >= CheckEvery)
            {
                _checkedAt = Environment.TickCount64;
                if (File.Exists(_path) && File.GetLastWriteTimeUtc(_path) != _fileTime && Load(report))
                {
                    report?.Invoke("Read the controls again from " + _path);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Nowhere to keep them. They still work until the program closes.
            IsUnsaved = false;
        }
    }

    /// <returns>True if the file was there and was read.</returns>
    private bool Load(Action<string>? report)
    {
        try
        {
            if (_path is null || !File.Exists(_path))
            {
                return false;
            }

            _fileTime = File.GetLastWriteTimeUtc(_path);
            foreach (string problem in Read(File.ReadAllText(_path)))
            {
                report?.Invoke($"{_path}: {problem}");
            }

            IsUnsaved = false;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Takes settings as <see cref="Write"/> writes them. What a file leaves out stays
    /// as it starts, except that a device's list of buttons is taken whole: a button
    /// left out of it does nothing. Whatever makes no sense is skipped and reported,
    /// and a file that cannot be read at all changes nothing.
    /// </summary>
    /// <returns>What was wrong with it, if anything.</returns>
    public IReadOnlyList<string> Read(string json)
    {
        var problems = new List<string>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException exception)
        {
            return [$"It is not a file of settings, so the controls stay as they were. {exception.Message}"];
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return ["It is not a file of settings, so the controls stay as they were."];
            }

            Reset();
            if (Section(root, "mouse") is JsonElement mouse)
            {
                MouseSensitivity = new Vector2(Number(mouse, "horizontal_sensitivity"), Number(mouse, "vertical_sensitivity"));
                IsMouseInverted = Flag(mouse, "invert_look");
                Buttons(mouse, "buttons", "mouse", () => Array.Clear(_mouse));
            }

            if (Section(root, "controller") is JsonElement controller)
            {
                StickSensitivity = new Vector2(Number(controller, "horizontal_sensitivity"), Number(controller, "vertical_sensitivity"));
                IsStickInverted = Flag(controller, "invert_look");
                DeadZone = controller.TryGetProperty("dead_zone", out JsonElement zone)
                    ? zone.ValueKind == JsonValueKind.Number && zone.TryGetSingle(out float deadZone) && deadZone is >= 0 and <= MostDeadZone
                        ? deadZone
                        : Complain($"'dead_zone' should be a number from 0 to {MostDeadZone}. It is left at {UsualDeadZone}.", UsualDeadZone)
                    : UsualDeadZone;

                // A file from before the layouts had names says only whether the sticks are swapped.
                Sticks = Flag(controller, "swap_sticks") ? StickLayout.Southpaw : StickLayout.Default;
                if (controller.TryGetProperty("stick_layout", out JsonElement layout))
                {
                    string? problem = layout.ValueKind == JsonValueKind.String ? SetSticks(layout.GetString()!) : "'stick_layout' should be a name in quotes.";
                    if (problem is not null)
                    {
                        problems.Add(problem);
                    }
                }

                Buttons(controller, "buttons", "controller", () => Array.Clear(_pad));
            }

            Buttons(root, "keyboard", "keyboard", _keys.Clear);
        }

        return problems;

        float Complain(string problem, float value)
        {
            problems.Add(problem);
            return value;
        }

        JsonElement? Section(JsonElement parent, string name) =>
            parent.TryGetProperty(name, out JsonElement found) && found.ValueKind == JsonValueKind.Object ? found : null;

        float Number(JsonElement parent, string name)
        {
            if (!parent.TryGetProperty(name, out JsonElement found))
            {
                return UsualSensitivity;
            }

            if (found.ValueKind == JsonValueKind.Number && found.TryGetSingle(out float value) && value is >= LeastSensitivity and <= MostSensitivity)
            {
                return value;
            }

            problems.Add($"'{name}' should be a number from 1 to 10. It is left at {UsualSensitivity}.");
            return UsualSensitivity;
        }

        bool Flag(JsonElement parent, string name)
        {
            if (!parent.TryGetProperty(name, out JsonElement found) || found.ValueKind == JsonValueKind.False)
            {
                return false;
            }

            if (found.ValueKind != JsonValueKind.True)
            {
                problems.Add($"'{name}' should be true or false. It is left at false.");
            }

            return found.ValueKind == JsonValueKind.True;
        }

        void Buttons(JsonElement parent, string name, string device, Action clear)
        {
            if (Section(parent, name) is not JsonElement list)
            {
                return;
            }

            clear();
            foreach (JsonProperty button in list.EnumerateObject())
            {
                string? problem = button.Value.ValueKind == JsonValueKind.String
                    ? Bind(device, button.Name, button.Value.GetString()!)
                    : $"What '{button.Name}' does should be a name in quotes.";
                if (problem is not null)
                {
                    problems.Add(problem);
                }
            }
        }
    }

    /// <summary>Writes the settings as a file for <see cref="Read"/>.</summary>
    public string Write()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", FileVersion);
            writer.WriteStartObject("mouse");
            writer.WriteNumber("horizontal_sensitivity", MouseSensitivity.X);
            writer.WriteNumber("vertical_sensitivity", MouseSensitivity.Y);
            writer.WriteBoolean("invert_look", IsMouseInverted);
            writer.WriteStartObject("buttons");
            for (int i = 0; i < _mouse.Length; i++)
            {
                if (_mouse[i] != ControlAction.None)
                {
                    writer.WriteString(MouseNames[i], ToName(_mouse[i]));
                }
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteStartObject("controller");
            writer.WriteNumber("horizontal_sensitivity", StickSensitivity.X);
            writer.WriteNumber("vertical_sensitivity", StickSensitivity.Y);
            writer.WriteBoolean("invert_look", IsStickInverted);
            writer.WriteString("stick_layout", ToName(Sticks));
            writer.WriteNumber("dead_zone", MathF.Round(DeadZone, 3));
            writer.WriteStartObject("buttons");
            for (int i = 0; i < _pad.Length; i++)
            {
                if (_pad[i] != ControlAction.None)
                {
                    writer.WriteString(PadNames[i], ToName(_pad[i]));
                }
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.WriteStartObject("keyboard");
            foreach ((ImGuiKey key, ControlAction action) in _keys)
            {
                writer.WriteString(key.ToString(), ToName(action));
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + Environment.NewLine;
    }

    // ---- Names ----

    /// <summary>Lower case with nothing between the words, so that <c>left_ctrl</c>, <c>LeftCtrl</c> and <c>leftctrl</c> are one name.</summary>
    private static string Simplify(string name) => name.Replace("_", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).ToLowerInvariant();

    private static int Find(string[] names, string name)
    {
        string simple = Simplify(name);
        return Array.FindIndex(names, candidate => Simplify(candidate) == simple);
    }

    private static IEnumerable<string> ActionNames() => Enum.GetValues<ControlAction>().Select(ToName);

    /// <summary>An action's name as it is written: <c>swap_weapon</c>.</summary>
    public static string ToName(ControlAction action) => ToName(action.ToString());

    /// <summary>A stick layout's name as it is written: <c>legacy_southpaw</c>.</summary>
    public static string ToName(StickLayout layout) => ToName(layout.ToString());

    public static string ToName(ButtonLayout layout) => ToName(layout.ToString());

    private static string ToName(string words)
    {
        var name = new StringBuilder();
        foreach (char letter in words)
        {
            name.Append(char.IsUpper(letter) && name.Length > 0 ? "_" : "").Append(char.ToLowerInvariant(letter));
        }

        return name.ToString();
    }

    private static bool TryFindAction(string name, out ControlAction action)
    {
        string simple = Simplify(name);
        foreach (ControlAction candidate in Enum.GetValues<ControlAction>())
        {
            if (Simplify(candidate.ToString()) == simple)
            {
                action = candidate;
                return true;
            }
        }

        action = ControlAction.None;
        return false;
    }

    /// <summary>A key by its name. Only real keys count: the same list also names mouse buttons and a controller's, which have their own devices here.</summary>
    private static bool TryFindKey(string name, out ImGuiKey key)
    {
        string simple = Simplify(name);
        foreach (ImGuiKey candidate in Enum.GetValues<ImGuiKey>())
        {
            string known = candidate.ToString();
            if (candidate is >= ImGuiKey.Tab and <= ImGuiKey.KeypadEqual && Simplify(known) == simple)
            {
                key = candidate;
                return true;
            }
        }

        key = ImGuiKey.None;
        return false;
    }
}
