using System.Numerics;
using System.Runtime.CompilerServices;
using Engine.Core.Simulation;

namespace Engine.Core.Navigation;

public enum WalkState
{
    /// <summary>Not told to go anywhere.</summary>
    None,
    Walking,
    Arrived,
    /// <summary>There was no way there, or something stayed in the way. It stopped as near as it could get.</summary>
    GaveUp,
}

internal enum JumpStage
{
    None,
    RunUp,
    InAir,
}

/// <summary>Where a biped is going and how. One for each biped, in the same slot. All times are ticks.</summary>
public struct WalkData
{
    public WalkState State;

    /// <summary>A place on the navmesh.</summary>
    public FramedPosition Goal;

    /// <summary>The next few corners of its path, and which of them it is heading for.</summary>
    public WalkCorners Corners;
    public int CornerCount;
    public int NextCorner;

    /// <summary>What the last of those corners is.</summary>
    internal PathEnd End;

    /// <summary>When to look for a path again, in case it was pushed away from this one.</summary>
    internal int NextSearch;

    internal JumpStage Jump;
    internal int JumpStart;

    /// <summary>1 if someone else decides which way it faces, such as an actor that is shooting.</summary>
    internal int KeepsFacing;

    /// <summary>The shortest its path has been so far, and when that last got shorter.</summary>
    internal float Remaining;
    internal int LastProgress;

    /// <summary>How many times it has lost a lot of ground.</summary>
    internal int Setbacks;

    /// <summary>Where it was when last checked, when to check again, and 1 if it had not moved.</summary>
    internal FramedPosition LastPlace;
    internal int NextCheck;
    internal int IsStuck;
}

public struct WalkCorner
{
    public FramedPosition Position;

    /// <summary>1 if the next corner is reached by jumping from this one.</summary>
    public int IsJump;
}

[InlineArray(Count)]
public struct WalkCorners
{
    public const int Count = 8;

    private WalkCorner _first;
}
