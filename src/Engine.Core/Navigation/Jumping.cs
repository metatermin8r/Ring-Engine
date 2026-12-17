namespace Engine.Core.Navigation;

/// <summary>The sums behind jumping from one place to another.</summary>
internal static class Jumping
{
    /// <summary>How long it takes to come down to a height, or 0 if it never gets that high.</summary>
    /// <param name="speed">How fast it is going up now. Below 0 is down.</param>
    /// <param name="rise">How far above here the height is. Below 0 is lower.</param>
    public static float FindAirTime(float speed, float rise, float gravity)
    {
        float left = speed * speed - 2 * gravity * rise;
        return gravity > 0 && left >= 0 ? Math.Max((speed + MathF.Sqrt(left)) / gravity, 0) : 0;
    }
}
