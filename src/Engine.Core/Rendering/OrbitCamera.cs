using System.Numerics;

namespace Engine.Core.Rendering;

/// <summary>A camera that goes round one point, for looking at a model from every side.</summary>
public sealed class OrbitCamera
{
    private const float TurnSpeed = 0.008f;
    private const float SteepestPitch = MathF.PI / 2 - 0.02f;

    /// <summary>The point it looks at and goes round.</summary>
    public Vector3 Target { get; private set; }

    /// <summary>How far round it is, in radians. At 0 it looks along negative Z, at the model's back.</summary>
    public float Yaw { get; private set; }

    /// <summary>How far above the point it is, in radians.</summary>
    public float Pitch { get; private set; }

    /// <summary>How far it is from the point.</summary>
    public float Distance { get; private set; } = 3;

    public Vector3 Position => Target + Distance * new Vector3(
        MathF.Sin(Yaw) * MathF.Cos(Pitch), MathF.Sin(Pitch), MathF.Cos(Yaw) * MathF.Cos(Pitch));

    public Matrix4x4 View => Matrix4x4.CreateLookAt(Position, Target, Vector3.UnitY);

    public Matrix4x4 GetProjection(float aspectRatio) => Matrix4x4.CreatePerspectiveFieldOfView(
        40 * MathF.PI / 180, aspectRatio, Math.Max(Distance * 0.02f, 0.005f), Distance * 50 + 50);

    /// <summary>Stands back far enough to see a ball of this size, from in front and a little to one side and above.</summary>
    public void Frame(Vector3 middle, float radius)
    {
        Target = middle;
        Distance = Math.Max(radius, 0.05f) * 3.2f;

        // Forward is negative Z, so this is from in front of a character, off its right shoulder.
        Yaw = MathF.PI + 0.6f;
        Pitch = 0.2f;
    }

    /// <param name="pixels">How far the mouse was dragged.</param>
    public void Turn(Vector2 pixels)
    {
        Yaw -= pixels.X * TurnSpeed;
        Pitch = Math.Clamp(Pitch + pixels.Y * TurnSpeed, -SteepestPitch, SteepestPitch);
    }

    /// <summary>Moves the point it looks at, so that what is under the mouse stays under it.</summary>
    /// <param name="pixels">How far the mouse was dragged.</param>
    /// <param name="viewHeight">How tall the view is, in the same pixels.</param>
    public void Slide(Vector2 pixels, float viewHeight)
    {
        Vector3 forward = Vector3.Normalize(Target - Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        Vector3 up = Vector3.Cross(right, forward);

        // At the point it looks at, the view is this many meters tall.
        float metersPerPixel = 2 * Distance * MathF.Tan(20 * MathF.PI / 180) / Math.Max(viewHeight, 1);
        Target += (up * pixels.Y - right * pixels.X) * metersPerPixel;
    }

    /// <param name="steps">Clicks of the wheel. Forward comes closer.</param>
    public void Zoom(float steps) => Distance = Math.Clamp(Distance * MathF.Pow(0.88f, steps), 0.02f, 500);
}
