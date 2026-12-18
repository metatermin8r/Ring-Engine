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
    /// <summary>Facing an enemy that it can see, and shooting at it.</summary>
    Fight,
    /// <summary>Running from a grenade.</summary>
    Avoid,
    /// <summary>Going to, or waiting at, a place its enemy cannot see.</summary>
    Cover,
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

    /// <summary>The encounter it belongs to: an index into <see cref="Level.Encounters"/>, plus 1. 0 if it has lost its encounter to an edit.</summary>
    internal int Encounter;

    /// <summary>Its squad: an index into the encounter's squads.</summary>
    internal int Squad;

    /// <summary>What it does when it has nobody to fight.</summary>
    public SquadState State;

    /// <summary>The move position it is at or on its way to: an index into its squad's, plus 1. 0 if it has not picked one.</summary>
    internal int MovePosition;

    /// <summary>1 or -1: which way along the move positions it is going.</summary>
    internal int MoveStep;

    /// <summary>When to leave for the next move position.</summary>
    internal int MoveEnd;

    /// <summary>1 if it had someone to fight or look for on the last tick.</summary>
    internal int HadTarget;

    /// <summary>The firing position it has picked: an index into its encounter's, plus 1. 0 for none. Nobody else in the encounter picks the same one.</summary>
    internal int Position;

    /// <summary>When to pick another, or 0 while it is still on its way there.</summary>
    internal int PositionEnd;

    /// <summary>Where it stood before, which it keeps away from when it picks again.</summary>
    internal Vector3 OldPosition;

    /// <summary>How much of its health and shield it has left, from 0 to 1, and how much it has lost lately.</summary>
    internal float Vitality;
    internal float RecentDamage;

    /// <summary>1 once it has made up its mind about taking cover, until it is no longer in trouble.</summary>
    internal int HasDecidedOnCover;

    /// <summary>When it may come out of cover, or 0 while it is on its way there.</summary>
    internal int CoverEnd;

    /// <summary>Each is 1 while a script has turned that off.</summary>
    internal int IsBlind;
    internal int IsDeaf;
    internal int IsBraindead;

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

    /// <summary>1 while it decides what its biped does. 0 while a player does.</summary>
    internal int IsThinking;

    internal AttackData Attack;

    /// <summary>Everyone it is keeping track of.</summary>
    public Props Props;

    public readonly bool IsActive => Variant != 0;
}

/// <summary>How an actor's attack on one enemy is going. All times are ticks.</summary>
internal struct AttackData
{
    /// <summary>Who it is attacking, and until when they count as new.</summary>
    public DatumHandle Target;
    public int NewTargetEnd;

    /// <summary>The burst it is firing, or fired last, and when it may start another.</summary>
    public int BurstStart;
    public int BurstEnd;
    public int NextBurst;

    /// <summary>When it may tap the trigger again.</summary>
    public int NextTap;

    /// <summary>Where the target was when the burst started.</summary>
    public Vector3 Place;

    /// <summary>How far beside the target the burst started, and how far it moves from there: to the right and up, in meters.</summary>
    public Vector2 Origin;
    public Vector2 Return;

    /// <summary>How far its shots can stray right now, in degrees.</summary>
    public float Error;

    /// <summary>How many more bursts it will fire at someone it has lost sight of.</summary>
    public int BlindBursts;

    /// <summary>When to think about throwing a grenade, or 0 if it has not started to.</summary>
    public int NextGrenadeCheck;

    /// <summary>The speed and direction of the grenade it is throwing.</summary>
    public Vector3 Throw;

    /// <summary>The grenade it last made up its mind about, and 1 if it decided to run.</summary>
    public DatumHandle Danger;
    public int IsRunning;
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

/// <summary>How one squad is doing.</summary>
internal struct SquadData
{
    /// <summary>How many actors have been placed in it since the level started.</summary>
    public int Placed;

    /// <summary>1 once a script has told it to defend, which changes the firing positions it uses.</summary>
    public int IsDefending;
}

/// <summary>How one encounter is doing.</summary>
internal struct EncounterData
{
    /// <summary>The tick after one of its actors last threw a grenade, or 0 if none has.</summary>
    public int GrenadeThrown;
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
