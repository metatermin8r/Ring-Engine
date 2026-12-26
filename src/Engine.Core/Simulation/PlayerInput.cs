using System.Numerics;

namespace Engine.Core.Simulation;

[Flags]
public enum PlayerButtons : ushort
{
    None = 0,
    Fire = 1 << 0,
    Reload = 1 << 1,
    Grenade = 1 << 2,
    SwapWeapon = 1 << 3,
    PickUp = 1 << 4,
    Jump = 1 << 5,
    Melee = 1 << 6,

    /// <summary>Held, not pressed: crouched for as long as it is down.</summary>
    Crouch = 1 << 7,

    /// <summary>Turns the flashlight on, or off.</summary>
    Flashlight = 1 << 8,

    /// <summary>
    /// Pulls a weapon's second trigger. Only actors set it. A player pulls the second trigger with the
    /// grenade button, as in Halo, if the weapon says that button is for that.
    /// </summary>
    SecondaryTrigger = 1 << 9,

    /// <summary>Goes to the next step of the weapon's zoom, and from the last back to none.</summary>
    Zoom = 1 << 10,
}

/// <summary>What a tick's input was made with, which decides how looking is read and whether aiming is helped.</summary>
public enum PlayerDevice : byte
{
    /// <summary>A mouse says where to look. Nothing helps it aim.</summary>
    Mouse,

    /// <summary>A stick says how fast to turn, and the level keeps where that leaves the view. Aiming is helped, as in Halo.</summary>
    Controller,
}

/// <summary>
/// Everything a player does in one tick. This and the console are the only ways in
/// to the simulation, so recording them is enough to replay a whole game. Values
/// are whole numbers, so what is recorded is exactly what was used.
/// </summary>
/// <param name="MoveRight">From -127, full speed left, to 127, full speed right.</param>
/// <param name="MoveForward">From -127, full speed back, to 127, full speed forward.</param>
/// <param name="MoveUp">From -127, full speed down, to 127, full speed up. For vehicles that
/// rise and sink straight, such as dropships; a biped ignores it.</param>
/// <param name="Yaw">Which way they look: 65,536 steps to a full turn to the left. 0 faces along negative Z.</param>
/// <param name="Pitch">How far up they look, in the same steps.</param>
/// <param name="LookRight">For a controller: how hard the stick is turning the view, from -127, full speed left, to 127, full speed right.</param>
/// <param name="LookUp">The same from -127, full speed down, to 127, full speed up.</param>
/// <param name="Device">What made it. With a controller the yaw and pitch are not used: the level turns the view by the stick.</param>
/// <param name="YawSpeed">
/// For a controller: the player's own sensitivity to either side, in twentieths of the turning speed in the
/// globals. 20 leaves that speed as it is, and so does 0. It is here, and not kept by the program, so that
/// a replay turns the view just as fast.
/// </param>
/// <param name="PitchSpeed">The same for up and down.</param>
public readonly record struct PlayerInput(
    sbyte MoveRight, sbyte MoveForward, sbyte MoveUp, ushort Yaw, short Pitch, PlayerButtons Buttons,
    sbyte LookRight = 0, sbyte LookUp = 0, PlayerDevice Device = PlayerDevice.Mouse, byte YawSpeed = 0, byte PitchSpeed = 0)
{
    /// <summary>How many steps of <see cref="YawSpeed"/> leave the globals' turning speed as it is.</summary>
    public const int UsualSpeed = 20;

    private const float StepsPerRadian = 65536 / MathF.Tau;

    /// <param name="move">Right and forward, each from -1 to 1.</param>
    /// <param name="yaw">In radians.</param>
    /// <param name="pitch">In radians. Straight up or down is as far as it goes.</param>
    /// <param name="up">Up, from -1 to 1. Only vehicles use it.</param>
    public static PlayerInput From(Vector2 move, float yaw, float pitch, PlayerButtons buttons, float up = 0) => new(
        (sbyte)MathF.Round(Math.Clamp(move.X, -1, 1) * 127),
        (sbyte)MathF.Round(Math.Clamp(move.Y, -1, 1) * 127),
        (sbyte)MathF.Round(Math.Clamp(up, -1, 1) * 127),
        (ushort)((int)MathF.Round(yaw * StepsPerRadian) & 0xFFFF),
        (short)MathF.Round(Math.Clamp(pitch, -MathF.PI / 2, MathF.PI / 2) * StepsPerRadian),
        buttons);

    /// <summary>A tick made with a controller: the stick's turning, and no place to look.</summary>
    /// <param name="look">Right and up, each from -1 to 1.</param>
    /// <param name="yawSpeed">The player's sensitivity to either side: 1 for the turning speed in the globals, 2 for twice it.</param>
    /// <param name="pitchSpeed">The same for up and down.</param>
    public static PlayerInput FromController(
        Vector2 move, Vector2 look, PlayerButtons buttons, float up = 0, float yawSpeed = 1, float pitchSpeed = 1) =>
        From(move, 0, 0, buttons, up) with
        {
            LookRight = (sbyte)MathF.Round(Math.Clamp(look.X, -1, 1) * 127),
            LookUp = (sbyte)MathF.Round(Math.Clamp(look.Y, -1, 1) * 127),
            Device = PlayerDevice.Controller,
            YawSpeed = (byte)Math.Clamp(MathF.Round(yawSpeed * UsualSpeed), 1, 255),
            PitchSpeed = (byte)Math.Clamp(MathF.Round(pitchSpeed * UsualSpeed), 1, 255),
        };

    /// <summary>The same tick as a mouse would have made it, looking a given way: for a recording, which is played back on whoever it is given to.</summary>
    internal PlayerInput AsMouse(float yaw, float pitch) => From(Vector2.Zero, yaw, pitch, Buttons) with
    {
        MoveRight = MoveRight,
        MoveForward = MoveForward,
        MoveUp = MoveUp,
    };

    /// <summary>How hard the stick is turning the view, right and up, each from -1 to 1.</summary>
    internal Vector2 Look => new Vector2(LookRight, LookUp) / 127;

    /// <summary>The player's sensitivity to either side and up and down, where 1 leaves the globals' turning speeds as they are.</summary>
    internal Vector2 LookSpeed => new(
        YawSpeed == 0 ? 1 : (float)YawSpeed / UsualSpeed, PitchSpeed == 0 ? 1 : (float)PitchSpeed / UsualSpeed);

    /// <summary>Right and forward, at most 1 long, so going diagonally is no faster.</summary>
    internal Vector2 Move
    {
        get
        {
            Vector2 move = new Vector2(MoveRight, MoveForward) / 127;
            return move.LengthSquared() > 1 ? Vector2.Normalize(move) : move;
        }
    }

    /// <summary>Up, from -1 to 1. Kept apart from <see cref="Move"/>, so climbing does not slow
    /// a vehicle that is also going forward.</summary>
    internal float Up => MoveUp / 127f;

    internal float YawRadians => Yaw / StepsPerRadian;

    internal float PitchRadians => Pitch / StepsPerRadian;
}
