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
public readonly record struct PlayerInput(sbyte MoveRight, sbyte MoveForward, sbyte MoveUp, ushort Yaw, short Pitch, PlayerButtons Buttons)
{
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
