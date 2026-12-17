namespace Engine.Core;

/// <summary>Engine-wide constants shared by every front-end.</summary>
public static class EngineInfo
{
    public const string Name = "Ring Engine";

    /// <summary>
    /// Fixed simulation rate. Locked by Law 3: change it only by amending
    /// PROJECT_CONSTITUTION.md, and only before Phase 4 completes.
    /// </summary>
    public const int TicksPerSecond = 60;

    public const float SecondsPerTick = 1f / TicksPerSecond;

    /// <summary>Tags give times in seconds. The simulation counts in whole ticks.</summary>
    public static int ToTicks(float seconds) => (int)MathF.Round(Math.Min(seconds * TicksPerSecond, int.MaxValue / 2));
}
