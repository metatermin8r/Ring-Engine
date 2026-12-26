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

/// <summary>
/// How a corner of someone's way is left, when it is not by walking on. Kept in
/// <see cref="WalkCorner.IsJump"/> as a number.
/// </summary>
internal enum JumpKind
{
    None,

    /// <summary>An ordinary jump, as placed in a level, or from a crate's top to a ledge.</summary>
    Jump,

    /// <summary>A jump up onto a crate at one of its mount markers, with the mount clip laid over.</summary>
    Mount,

    /// <summary>Thrown up onto a crate too tall to jump onto, at a hoist marker for one of middling height.</summary>
    HoistCrouch,

    /// <summary>The same, for a tall crate.</summary>
    HoistStand,

    /// <summary>A plain jump up onto a crate.</summary>
    Leap,
}

/// <summary>
/// Where someone is in taking a lift. The steps are the ones Halo 2's design gives a lift
/// link: walk to a point, press a button, wait for the lift, step on, wait to arrive, walk off.
/// </summary>
internal enum RideStage
{
    None,

    /// <summary>Standing beside where the lift stops, having sent for it if it was away.</summary>
    Waiting,

    /// <summary>Walking onto it.</summary>
    Boarding,

    /// <summary>Standing on it until it gets to the other end.</summary>
    Riding,

    /// <summary>Walking off it.</summary>
    Leaving,
}

/// <summary>Where a biped is going and how. One for each biped, in the same slot. All times are ticks.</summary>
public struct WalkData
{
    public WalkState State;

    /// <summary>A place on the navmesh, or on the top of a crate.</summary>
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

    /// <summary>How far it has got in taking a lift, which lift, when it started, and the position the lift has at the end it is going to: 0 or 1.</summary>
    internal RideStage Ride;
    internal DatumHandle RideLift;
    internal int RideStart;
    internal float RideTo;

    /// <summary>
    /// The switch it is on its way to, to open a door that is in its way, and the door.
    /// Once it has used the switch, only the door is left, and it waits for that to
    /// open, from the tick it used the switch.
    /// </summary>
    internal DatumHandle Errand;
    internal DatumHandle ErrandDoor;
    internal int ErrandStart;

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

    /// <summary>0 if the next corner is walked to. Otherwise how it is reached from this one: 1 for a jump, and more for the ways up onto a crate.</summary>
    public int IsJump;

    /// <summary>If the next corner is reached by riding a lift from this one: 1 more than the lift's place among the level's machines. Otherwise 0.</summary>
    public int Lift;
}

[InlineArray(Count)]
public struct WalkCorners
{
    public const int Count = 8;

    private WalkCorner _first;
}
