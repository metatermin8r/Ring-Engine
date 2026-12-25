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
    /// <summary>Running away, without a thought for shooting back.</summary>
    Flee,
    /// <summary>Doing nothing for a while after running away.</summary>
    Cower,
    /// <summary>Running straight at its enemy, shooting.</summary>
    Charge,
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

/// <summary>How far an actor's leap into a melee has got.</summary>
internal enum MeleeLeap
{
    /// <summary>It runs all the way.</summary>
    None,
    /// <summary>It will leap as soon as its enemy is at a distance it leaps from.</summary>
    Wanted,
    InAir,
}

/// <summary>An actor: the mind of one biped, in the same slot. All times are ticks.</summary>
public struct ActorData
{
    /// <summary>Which actor variant it is: an index into <see cref="Level.Actors"/>, plus 1. 0 if this biped has no mind of its own.</summary>
    internal int Variant;

    /// <summary>1 for one whose starting location gave it no grenades, so that being renewed gives it none either.</summary>
    internal int HasNoGrenades;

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
    internal FramedPosition OldPosition;

    /// <summary>How much of its health and shield it has left, from 0 to 1, and how much it has lost lately.</summary>
    internal float Vitality;
    internal float RecentDamage;

    /// <summary>1 once it has made up its mind about taking cover, until it is no longer in trouble.</summary>
    internal int HasDecidedOnCover;

    /// <summary>When it may come out of cover, or 0 while it is on its way there.</summary>
    /// <remarks>While it fights from behind the crate it hid at, this is when it came out of hiding.</remarks>
    internal int CoverEnd;

    /// <summary>How many friends it has seen die.</summary>
    internal int FriendsKilled;

    /// <summary>Until when it runs away, and then until when it cowers. 0 for not at all.</summary>
    internal int FleeEnd;
    internal int CowerEnd;

    /// <summary>What it is running from.</summary>
    internal FramedPosition FleeFrom;

    /// <summary>1 if it is running to where its new squad starts, and not just away.</summary>
    internal int IsFleeingToPost;

    /// <summary>1 once a big hit has made it panic, until it has got over the hit.</summary>
    internal int IsShaken;

    /// <summary>1 while it is berserk: no cover, no fear, straight at its enemy.</summary>
    internal int IsBerserk;

    /// <summary>1 while a script has told it not to charge.</summary>
    internal int IsChargeOff;

    /// <summary>Until when it counts as speaking, and how urgent what it is saying is. Only something more urgent cuts in.</summary>
    internal int NextSpeech;
    internal int SpeechPriority;

    /// <summary>When it next says something for no particular reason, and the last time it spoke that this took into account.</summary>
    internal int NextIdleSpeech;
    internal int LastSpeechSeen;

    /// <summary>Until when a small hit is not worth another grunt.</summary>
    internal int NextGrunt;

    /// <summary>Each is 1 while a script has turned that off.</summary>
    internal int IsBlind;
    internal int IsDeaf;
    internal int IsBraindead;

    /// <summary>Where it belongs when there is nothing else to do, on the ground, and which way it faces there.</summary>
    public FramedPosition Post;
    internal float PostYaw;

    /// <summary>1 if it was sent to its post, and so has yet to face any way there.</summary>
    internal int IsNewPost;

    /// <summary>For a flyer that wanders: how far from its post it has drifted to, and when it drifts somewhere else.</summary>
    internal Vector3 Wander;
    internal int NextWander;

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
    internal FramedPosition Interest;
    internal int InterestEnd;

    /// <summary>1 while it decides what its biped does. 0 while a player does.</summary>
    internal int IsThinking;

    /// <summary>
    /// Whom a script has told it to go for first: 0 for nobody in particular, -1 for
    /// players, or one more than an encounter, squad or platoon as scripts number them.
    /// </summary>
    internal int Prefers;

    /// <summary>The firing position it has gone to, to keep up with whoever its encounter follows: an index into its encounter's, plus 1. 0 for none.</summary>
    internal int FollowPosition;

    /// <summary>Until when it is running at an enemy to strike them, or 0 if it is not. And the tick it may next try.</summary>
    internal int MeleeEnd;
    internal int NextMelee;

    /// <summary>Whether it leaps at whoever it is running at: decided as it sets off, and then how far that has got.</summary>
    internal MeleeLeap MeleeLeap;

    /// <summary>What a script has told it to look at until told otherwise, or none.</summary>
    internal DatumHandle LookAt;

    /// <summary>
    /// What scripts have told it to do, first to last, and how many of them there are. Then how the
    /// last one ended, and how fast it flies under orders: a share of its vehicle's speeds, or 0 for all of them.
    /// </summary>
    internal ActorOrders Orders;
    internal int OrderCount;
    internal OrderEnd LastOrderEnd;
    internal float OrderSpeed;

    /// <summary>
    /// What makes it give up its orders, as Halo's cs_abort_on_damage and cs_abort_on_alert set. Then when
    /// it last had no orders: only a hit since then counts against them.
    /// </summary>
    internal OrderAborts OrderAborts;
    internal int OrderUnhurt;

    /// <summary>The vehicle it is on its way to get into, or none, and which seat: one more than its place among the vehicle's seats.</summary>
    internal DatumHandle VehicleGoal;
    internal int SeatGoal;

    internal AttackData Attack;

    /// <summary>Everyone it is keeping track of.</summary>
    public Props Props;

    public readonly bool IsActive => Variant != 0;

    /// <summary>True while it has lost its temper, and runs straight at its enemy.</summary>
    public readonly bool IsEnraged => IsBerserk != 0;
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

    /// <summary>1 if the burst it is firing is its special fire, and when it may next fire one.</summary>
    public int IsSpecial;
    public int NextSpecial;

    /// <summary>Where the target was when the burst started.</summary>
    public FramedPosition Place;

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
    public FramedPosition Position;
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

    /// <summary>1 while it is defending and not attacking, which changes the firing positions it uses.</summary>
    public int IsDefending;

    /// <summary>How many actors have been placed to make up for ones that died, and when the next lot is due. 0 for not yet.</summary>
    public int Respawned;
    public int NextRespawn;

    /// <summary>1 while actors that follow someone may be moved into it.</summary>
    public int IsMigrationTarget;

    /// <summary>
    /// Until when its actors are held out of the fight, neither seeing nor hearing.
    /// 0 for not held, and <see cref="Held"/> for until a script starts its timer or lets it go.
    /// </summary>
    public int HeldUntil;

    public const int Held = int.MaxValue;
}

/// <summary>How one platoon is doing.</summary>
internal struct PlatoonData
{
    /// <summary>Each is 1 once that condition has come true, which it only does once.</summary>
    public int HasChanged;
    public int HasManeuvered;

    /// <summary>1 while a script has told it not to maneuver.</summary>
    public int IsManeuverOff;
}

/// <summary>How one encounter is doing.</summary>
internal struct EncounterData
{
    /// <summary>The tick after one of its actors last threw a grenade, or 0 if none has.</summary>
    public int GrenadeThrown;

    /// <summary>1 while its squads are topped up as their actors die.</summary>
    public int IsRespawning;

    /// <summary>Until when the rest of it keeps quiet, because one of its actors has just spoken.</summary>
    public int NextSpeech;

    /// <summary>Whom its actors follow from one firing position to another.</summary>
    public FollowKind Follow;

    /// <summary>The unit they follow, or the encounter, squad or platoon, numbered as scripts number them.</summary>
    public DatumHandle FollowUnit;
    public int FollowAi;

    /// <summary>How far from whoever they follow they may be before they move up, in meters. 0 for the usual.</summary>
    public float FollowDistance;

    /// <summary>The side a script has put it on, or none for the side its tag gives.</summary>
    public Team Team;

    /// <summary>1 while a script has it playfighting: its actors fight as ever, and nothing they do hurts anyone.</summary>
    public int IsPlayfighting;
}

/// <summary>Whom an encounter follows.</summary>
internal enum FollowKind
{
    Nobody,

    /// <summary>Whichever player is nearest.</summary>
    Players,
    Unit,

    /// <summary>The nearest living actor of an encounter, squad or platoon.</summary>
    Actors,
}

/// <summary>
/// An agreement between two sides not to fight, and how a player has strained it.
/// The sides are friends while it is here and not broken. All times are ticks.
/// </summary>
public struct AllegianceData
{
    /// <summary>1 once it has mended after being broken, until someone on the side that forgave has said so to the player.</summary>
    public int OwesWord;

    public int IsUsed;
    public Team First;
    public Team Second;

    /// <summary>1 while enough friends have been killed that the two sides fight.</summary>
    public int IsBroken;

    /// <summary>How many friends players have killed since they were last forgiven.</summary>
    public int Kills;

    /// <summary>When a broken one mends.</summary>
    public int ForgivenAt;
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
