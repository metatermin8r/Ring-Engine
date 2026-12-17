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
}

/// <summary>
/// Everything a player does in one tick. This and the console are the only ways in
/// to the simulation, so recording them is enough to replay a whole game. Values
/// are whole numbers, so what is recorded is exactly what was used.
/// </summary>
/// <param name="MoveRight">From -127, full speed left, to 127, full speed right.</param>
/// <param name="MoveForward">From -127, full speed back, to 127, full speed forward.</param>
/// <param name="Yaw">Which way they look: 65,536 steps to a full turn to the left. 0 faces along negative Z.</param>
/// <param name="Pitch">How far up they look, in the same steps.</param>
public readonly record struct PlayerInput(sbyte MoveRight, sbyte MoveForward, ushort Yaw, short Pitch, PlayerButtons Buttons)
{
    private const float StepsPerRadian = 65536 / MathF.Tau;

    /// <param name="move">Right and forward, each from -1 to 1.</param>
    /// <param name="yaw">In radians.</param>
    /// <param name="pitch">In radians. Straight up or down is as far as it goes.</param>
    public static PlayerInput From(Vector2 move, float yaw, float pitch, PlayerButtons buttons) => new(
        (sbyte)MathF.Round(Math.Clamp(move.X, -1, 1) * 127),
        (sbyte)MathF.Round(Math.Clamp(move.Y, -1, 1) * 127),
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

    internal float YawRadians => Yaw / StepsPerRadian;

    internal float PitchRadians => Pitch / StepsPerRadian;
}
