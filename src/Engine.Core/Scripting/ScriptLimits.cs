using Engine.Core.Simulation;

namespace Engine.Core.Scripting;

/// <summary>
/// Fixed sizes of the script system's share of the state block. Every snapshot
/// contains all of it, used or not.
/// </summary>
public static class ScriptLimits
{
    /// <summary>Startup, dormant and continuous scripts. Static scripts are not counted.</summary>
    public const int RunningScripts = 128;

    public const int Globals = 256;

    /// <summary>How deeply expressions and static script calls can nest while running.</summary>
    public const int Frames = 64;

    /// <summary>Arguments waiting to be used, across all nested calls in one script.</summary>
    public const int Values = 64;

    public const int Arguments = 16;

    /// <summary>One bit per branch has to fit in a frame.</summary>
    public const int RandomBranches = 31;

    /// <summary>Lists of objects that can be in use at once: in globals, or partway through an expression.</summary>
    public const int ObjectLists = 48;

    /// <summary>Objects in one list. Every list a verb makes is of bipeds, and this is how many of those there can be.</summary>
    public const int ObjectListItems = GameState.MaxBipeds;

    /// <summary>A script that does more than this in one tick is stuck, and is stopped.</summary>
    public const int StepsPerTick = 10_000;

    /// <summary>How deeply parentheses can nest in source text.</summary>
    public const int SourceNesting = 64;
}
