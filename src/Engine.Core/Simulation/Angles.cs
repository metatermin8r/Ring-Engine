using System.Numerics;

namespace Engine.Core.Simulation;

/// <summary>
/// Converts between the yaw, pitch and roll that people edit, in degrees, and the
/// quaternions that the engine uses.
/// </summary>
public static class Angles
{
    private const float DegreesPerRadian = 180 / MathF.PI;

    /// <param name="angles">Yaw, pitch and roll, in degrees.</param>
    public static Quaternion ToQuaternion(Vector3 angles)
    {
        Vector3 turn = angles * (MathF.PI / 180);
        return Quaternion.CreateFromYawPitchRoll(turn.X, turn.Y, turn.Z);
    }

    /// <summary>Returns yaw, pitch and roll in degrees. They may not be the ones it was made from, but turn the same way.</summary>
    public static Vector3 FromQuaternion(Quaternion rotation)
    {
        Matrix4x4 m = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(rotation));
        float pitch = MathF.Asin(Math.Clamp(-m.M32, -1, 1));

        // Looking straight up or down, yaw and roll turn the same way, so call it all yaw.
        return DegreesPerRadian * (MathF.Abs(m.M32) > 0.99999f
            ? new Vector3(MathF.Atan2(-m.M13, m.M11), pitch, 0)
            : new Vector3(MathF.Atan2(m.M31, m.M33), pitch, MathF.Atan2(m.M12, m.M22)));
    }
}
