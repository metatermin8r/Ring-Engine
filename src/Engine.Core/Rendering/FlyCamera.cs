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

    /// <summary>How much is seen from top to bottom, in radians. The game and its editors all see this much.</summary>
    public const float FieldOfView = Objects.CameraView.UsualFieldOfView;

    /// <param name="fieldOfView">How much is seen from top to bottom, in radians.</param>
    public static Matrix GetProjection(float aspectRatio, float fieldOfView = FieldOfView) =>
        Matrix.CreatePerspectiveFieldOfView(Math.Clamp(fieldOfView, 0.05f, 3), aspectRatio, 0.05f, 2000);

    public void LookAt(Vector3 target)
    {
        Vector3 direction = Vector3.Normalize(target - Position);
        Yaw = MathF.Atan2(-direction.X, -direction.Z);
        Pitch = MathHelper.Clamp(MathF.Asin(direction.Y), -SteepestPitch, SteepestPitch);
    }

    /// <param name="look">How far the mouse moved, in pixels.</param>
    /// <param name="move">Which way to go: right, up and forward, each from -1 to 1.</param>
    /// <param name="seconds">Time since the last frame.</param>
    public void Update(Vector2 look, Vector3 move, bool isFast, float seconds)
    {
        Yaw = MathHelper.WrapAngle(Yaw - look.X * LookSpeed);
        Pitch = MathHelper.Clamp(Pitch - look.Y * LookSpeed, -SteepestPitch, SteepestPitch);
        Vector3 right = Vector3.Normalize(Vector3.Cross(Forward, Vector3.Up));
        Vector3 direction = right * move.X + Vector3.Up * move.Y + Forward * move.Z;
        if (direction.LengthSquared() > 0)
        {
            Position += Vector3.Normalize(direction) * MoveSpeed * (isFast ? 4 : 1) * seconds;
        }
    }

    /// <param name="seconds">Time since the last frame.</param>
    public void Update(KeyboardState keyboard, MouseState mouse, float seconds)
    {
        // Only turn while the button stays down, so that pressing it never makes the view jump.
        bool isLooking = mouse.RightButton == ButtonState.Pressed && _lastMouse.RightButton == ButtonState.Pressed;
        Vector2 look = isLooking ? new Vector2(mouse.X - _lastMouse.X, mouse.Y - _lastMouse.Y) : Vector2.Zero;
        _lastMouse = mouse;
        var move = new Vector3(Axis(Keys.D, Keys.A), Axis(Keys.E, Keys.Q), Axis(Keys.W, Keys.S));
        Update(look, move, keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift), seconds);

        float Axis(Keys positive, Keys negative) =>
            (keyboard.IsKeyDown(positive) ? 1 : 0) - (keyboard.IsKeyDown(negative) ? 1 : 0);
    }
}
