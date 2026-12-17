using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Engine.Core.Rendering;

/// <summary>
/// A free-flying camera. Hold the right mouse button to look around; W, A, S and D
/// move, E and Q go up and down, and Shift goes faster.
/// </summary>
public sealed class FlyCamera
{
    private const float LookSpeed = 0.004f;
    private const float MoveSpeed = 6;
    private const float SteepestPitch = MathHelper.PiOver2 - 0.01f;

    private MouseState _lastMouse;

    public Vector3 Position { get; set; }

    /// <summary>Turns left, in radians. 0 faces along negative Z.</summary>
    public float Yaw { get; private set; }

    /// <summary>Tilts up, in radians.</summary>
    public float Pitch { get; private set; }

    public Vector3 Forward => new(
        -MathF.Sin(Yaw) * MathF.Cos(Pitch), MathF.Sin(Pitch), -MathF.Cos(Yaw) * MathF.Cos(Pitch));

    public Matrix View => Matrix.CreateLookAt(Position, Position + Forward, Vector3.Up);

    public static Matrix GetProjection(float aspectRatio) =>
        Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(60), aspectRatio, 0.05f, 2000);

    public void LookAt(Vector3 target)
    {
        Vector3 direction = Vector3.Normalize(target - Position);
        Yaw = MathF.Atan2(-direction.X, -direction.Z);
        Pitch = MathHelper.Clamp(MathF.Asin(direction.Y), -SteepestPitch, SteepestPitch);
    }

    /// <param name="seconds">Time since the last frame.</param>
    public void Update(KeyboardState keyboard, MouseState mouse, float seconds)
    {
        // Only turn while the button stays down, so that pressing it never makes the view jump.
        if (mouse.RightButton == ButtonState.Pressed && _lastMouse.RightButton == ButtonState.Pressed)
        {
            Yaw = MathHelper.WrapAngle(Yaw - (mouse.X - _lastMouse.X) * LookSpeed);
            Pitch = MathHelper.Clamp(Pitch - (mouse.Y - _lastMouse.Y) * LookSpeed, -SteepestPitch, SteepestPitch);
        }

        _lastMouse = mouse;
        Vector3 right = Vector3.Normalize(Vector3.Cross(Forward, Vector3.Up));
        Vector3 move = Forward * Axis(Keys.W, Keys.S) + right * Axis(Keys.D, Keys.A) + Vector3.Up * Axis(Keys.E, Keys.Q);
        if (move.LengthSquared() > 0)
        {
            bool isFast = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
            Position += Vector3.Normalize(move) * MoveSpeed * (isFast ? 4 : 1) * seconds;
        }

        float Axis(Keys positive, Keys negative) =>
            (keyboard.IsKeyDown(positive) ? 1 : 0) - (keyboard.IsKeyDown(negative) ? 1 : 0);
    }
}
