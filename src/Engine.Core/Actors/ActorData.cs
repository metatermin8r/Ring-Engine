using System.Numerics;
using System.Runtime.CompilerServices;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>How much an actor thinks is going on. It notices things quicker when it is more alert.</summary>
public enum Alertness
{
    /// <summary>Suspects nothing.</summary>
    NonCombat,
    /// <summary>Something happened, but there is nobody to fight right now. It never quite relaxes again.</summary>
    Guard,
    Combat,
}

/// <summary>What an actor is doing. It only ever does one thing at a time.</summary>
public enum ActorAction
{
    /// <summary>Standing at its post, looking around now and then.</summary>
    Wait,
    /// <summary>On its way to its post, which is wherever it was placed or last sent.</summary>
    Return,
    /// <summary>Watching the place where it thinks something is.</summary>
    Alert,
    /// <summary>Going to look for someone it has lost, or only heard.</summary>
    Search,
    /// <summary>Facing an enemy that it can see.</summary>
    Fight,
}

public enum Knowledge
{
    /// <summary>Something caught its eye, but not for long enough to notice.</summary>
    Glimpsed,
    /// <summary>It has heard them, or been shot at by them.</summary>
    Suspected,
    /// <summary>It has seen them.</summary>
    Known,
}

/// <summary>An actor: the mind of one biped, in the same slot. All times are ticks.</summary>
public struct ActorData
{
    /// <summary>Which actor variant it is: an index into <see cref="Level.Actors"/>, plus 1. 0 if this biped has no mind of its own.</summary>
    internal int Variant;

    public Alertness Alertness;
    public ActorAction Action;

    /// <summary>Where it belongs when there is nothing else to do, on the ground, and which way it faces there.</summary>
    public Vector3 Post;
    internal float PostYaw;

    /// <summary>1 if it was sent to its post, and so has yet to face any way there.</summary>
    internal int IsNewPost;

    /// <summary>Which way it has turned to look around.</summary>
    internal float LookYaw;
    internal int NextLook;

    /// <summary>When it will have got over being startled.</summary>
    internal int SurpriseEnd;

    /// <summary>When to stop watching and go to look, and when to stop looking altogether.</summary>
    internal int WatchEnd;
    internal int SearchEnd;

    /// <summary>When it last set off to look somewhere because of something new.</summary>
    internal int SearchStart;

    /// <summary>When to leave the place it is searching now, or 0 while it is still on the way there.</summary>
    internal int SpotEnd;

    /// <summary>Somewhere worth looking at that has nothing to do with a particular enemy, and until when.</summary>
    internal Vector3 Interest;
    internal int InterestEnd;

    /// <summary>Everyone it is keeping track of.</summary>
    public Props Props;

    public readonly bool IsActive => Variant != 0;
}

/// <summary>
/// What one actor believes about one enemy. It only changes through what the actor
/// sees and hears, so it can be wrong, and the actor can be fooled.
/// </summary>
public struct Prop
{
    /// <summary>Who it is, or none if this is free. They may be gone without the actor knowing.</summary>
    public DatumHandle Unit;

    /// <summary>Where the actor thinks their middle is, and how fast it was moving when last seen.</summary>
    public Vector3 Position;
    internal Vector3 Velocity;

    /// <summary>How close the actor is to noticing them, from 0 to 1.</summary>
    public float Notice;

    public Knowledge Knowledge;

    /// <summary>1 if the actor can see them right now, and has noticed.</summary>
    public int IsVisible;

    /// <summary>When the actor last saw or heard them.</summary>
    public int LastSensed;
}

[InlineArray(Count)]
public struct Props
{
    public const int Count = 8;

    private Prop _first;
}

/// <summary>A sound that actors will hear on the next tick.</summary>
internal struct Noise
{
    public Vector3 Position;
    public NoiseVolume Volume;

    /// <summary>Whoever caused it, or none.</summary>
    public DatumHandle Source;

    /// <summary>1 if it came from where they are, and not from something they threw or shot.</summary>
    public int IsAtSource;
}
