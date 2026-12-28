using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// The closed set of object types (Law 4). The rest of the list in the
/// constitution joins as each is built; anything beyond it needs an amendment.
/// </summary>
public enum ObjectType
{
    None,
    Scenery,
    Crate,
    Biped,
    Weapon,
    Projectile,
    EffectInstance,
    DeviceMachine,
    Vehicle,
}

internal static class ObjectTypes
{
    /// <summary>The type of object a tag makes, or none if it does not make objects.</summary>
    public static ObjectType Of(Tag tag) => tag switch
    {
        SceneryTag => ObjectType.Scenery,
        CrateTag => ObjectType.Crate,
        BipedTag => ObjectType.Biped,
        WeaponTag => ObjectType.Weapon,
        ProjectileTag => ObjectType.Projectile,
        EffectTag => ObjectType.EffectInstance,
        DeviceMachineTag => ObjectType.DeviceMachine,
        VehicleTag => ObjectType.Vehicle,
        _ => ObjectType.None,
    };
}

/// <summary>What every live object has. What never changes about it stays in its tag (Law 1).</summary>
public struct ObjectData
{
    public ObjectType Type;

    /// <summary>Which tag it was made from: an index into <see cref="Level.Definitions"/>.</summary>
    public int Definition;

    /// <summary>Which placement in the level it came from, or -1. An index into <see cref="Level.Placements"/>.</summary>
    public int Placement;

    /// <summary>The rest of its state, in the pool for its type. None for types that need no more.</summary>
    internal DatumHandle Details;

    public Vector3 Position;
    public Quaternion Rotation;
}

/// <summary>How hard a biped came down, as in Halo.</summary>
public enum Landing
{
    None,
    /// <summary>Enough to show in its clips, and nothing more.</summary>
    Soft,
    /// <summary>It stops where it lands and cannot jump until it has recovered.</summary>
    Hard,
}

/// <summary>The rest of a biped. All times are ticks.</summary>
public struct BipedData
{
    public DatumHandle Object;

    /// <summary>The weapon in its hands, or none.</summary>
    public DatumHandle Weapon;

    /// <summary>The weapon on its back, or none.</summary>
    public DatumHandle SpareWeapon;

    public Vector3 Velocity;

    /// <summary>
    /// How fast it is going over whatever it stands on. On the ground the two are the
    /// same. On the deck of something that moves, this is nothing while it stands
    /// still, though the deck is carrying it along. Which clip it plays, the sound of
    /// its steps and the noise it makes running all go by this.
    /// </summary>
    public Vector3 Walking;

    /// <summary>Which way it is looking, in radians. See <see cref="PlayerInput"/>.</summary>
    public float Yaw;
    public float Pitch;

    public float Health;
    public float Shield;
    public Team Team;

    /// <summary>What it is trying to do: right and forward, at most 1 long.</summary>
    public Vector2 Move;

    /// <summary>How hard it pushes up or down, from -1 to 1. Only a flyer, or a flyer's pilot, has a use for it.</summary>
    public float MoveUp;

    /// <summary>For a biped that flies: how far it is tipped over to one side and how far its nose is down, in radians.</summary>
    public float FlyBank;
    public float FlyLean;
    public PlayerButtons Buttons;

    /// <summary>Last tick's buttons, to notice when one is first pressed.</summary>
    public PlayerButtons LastButtons;

    public int Grenades;
    public int NextGrenade;

    /// <summary>Which step of its weapon's zoom it is at: 0 for none, then 1 for the first.</summary>
    public int Zoom;

    /// <summary>The last tick it lost any shield or health.</summary>
    public int LastHurt;

    /// <summary>
    /// Whoever last hurt it, the side they were on, and the tick they did, or none and 0. A fall soon after is
    /// theirs, as in Halo.
    /// </summary>
    public DatumHandle LastAttacker;
    public Team LastAttackerTeam;
    public int LastAttack;

    /// <summary>The last tick a hit held up its shield's return.</summary>
    public int LastShieldHit;

    /// <summary>How stunned it is, from 0 to 1, and the tick that ends. Past that tick it is not stunned at all, whatever this says.</summary>
    public float Stun;
    public int StunEnd;

    /// <summary>How much slower it turns just now for being stunned, from 0 to 1.</summary>
    public float TurnPenalty;

    /// <summary>1 while its flashlight is on, and how much of its charge is used, from 0 to 1.</summary>
    public int IsLightOn;
    public float LightUsed;

    /// <summary>
    /// How camouflaged it is, from 0 for plain to see to 1 for all but invisible. Then 1
    /// while it is meant to be camouflaged, the tick that ends or 0 for no end, and how
    /// many seconds a full fade takes, or 0 for the usual.
    /// </summary>
    public float Camo;
    public int IsCamoWanted;
    public int CamoEnd;
    public float CamoSeconds;

    /// <summary>1 when standing on something.</summary>
    public int IsOnGround;

    /// <summary>The tick it last left the ground.</summary>
    public int AirStart;

    /// <summary>How it last landed, and the tick it has got over it.</summary>
    public Landing Landing;
    public int LandingEnd;

    /// <summary>
    /// A melee: the tick the swing began, the tick the blow lands, or 0 once it has,
    /// and the tick its hands are free again. And whoever it runs at meanwhile, or none.
    /// </summary>
    public int MeleeStart;
    public int MeleeHit;
    public int MeleeEnd;
    public DatumHandle MeleeTarget;

    /// <summary>The clip its model is playing: one more than its place in the animation graph, or 0 for none.</summary>
    public int Animation;

    /// <summary>The tick that clip started.</summary>
    public int AnimationStart;

    /// <summary>What it was playing before, and when that started, so that one can ease into the other.</summary>
    public int LastAnimation;

    public int LastAnimationStart;

    /// <summary>
    /// The clip laid over the others, such as firing or reloading, numbered like
    /// <see cref="Animation"/>, and the tick it started. It plays once. Whether it has
    /// finished is for whoever draws it to work out, so it is left here afterwards.
    /// </summary>
    public int Overlay;

    public int OverlayStart;

    /// <summary>
    /// A clip that a script is having it play in place of all of those, numbered like
    /// <see cref="Animation"/>, or 0 for none. Like the one laid over, it is left
    /// here once it has finished, so that drawing can ease out of it.
    /// </summary>
    public int Custom;

    /// <summary>Which of the animation graphs the level's script names that clip is in: one more than its place in <see cref="Simulation.Level.ScriptGraphs"/>.</summary>
    public int CustomGraph;

    /// <summary>The tick its first frame was, or would have been if it began part way in, and the tick it ends.</summary>
    public int CustomStart;
    public int CustomEnd;

    public CustomAnimationFlags CustomFlags;

    /// <summary>What scripts have said about it.</summary>
    public BipedOrders Orders;

    /// <summary>The vehicle it is sitting in, or none, and which seat: one more than its place among the vehicle's seats.</summary>
    public DatumHandle Vehicle;
    public int Seat;

    /// <summary>How far down it is crouched, from 0 for standing to 1 for all the way.</summary>
    public float Crouch;

    /// <summary>The tick it will be out of its seat, while its clip for getting out plays. 0 when it is not getting out.</summary>
    public int SeatExit;

    /// <summary>The vehicle it last got out of, or none, and the tick it did. That vehicle cannot run it over straight away.</summary>
    public DatumHandle LeftVehicle;
    public int LeftVehicleAt;

    /// <summary>Until when a hit does not make it flinch again, and until when a stagger stops it doing anything.</summary>
    public int PingEnd;
    public int StaggerEnd;

    /// <summary>One more than the tick it died, or 0 while it is alive. A dead biped is a body: it lies where it fell until it is cleared away.</summary>
    public int Died;

    /// <summary>1 once a body has come to rest. Nothing moves it or runs into it after that.</summary>
    public int IsAtRest;

    public readonly bool IsDead => Died != 0;

    public readonly bool IsSeated => Seat != 0;
}

/// <summary>What scripts have said about one biped.</summary>
[Flags]
public enum BipedOrders
{
    None = 0,

    /// <summary>No actor takes any notice of it.</summary>
    Disregarded = 1 << 0,

    /// <summary>Every enemy that can see it goes for it first.</summary>
    PreferredTarget = 1 << 1,

    /// <summary>Nothing hurts it.</summary>
    CannotTakeDamage = 1 << 2,

    /// <summary>It can be hurt, but only a script can kill it.</summary>
    CannotDie = 1 << 3,

    /// <summary>However far it falls, landing does it no harm. The same as its tag's flag, but set by a script.</summary>
    NoFallingDamage = 1 << 4,
}

/// <summary>How a clip that a script started is played.</summary>
[Flags]
public enum CustomAnimationFlags
{
    None = 0,

    /// <summary>It eases in from whatever was playing, and does not cut to it.</summary>
    EasesIn = 1 << 0,

    /// <summary>It goes round until it is stopped.</summary>
    Loops = 1 << 1,
}

/// <summary>The rest of a weapon.</summary>
public struct WeaponData
{
    public DatumHandle Object;

    /// <summary>The biped carrying it, or none if it is lying around.</summary>
    public DatumHandle Owner;

    /// <summary>Shots left in the magazine, and besides.</summary>
    public int Rounds;
    public int SpareRounds;

    /// <summary>How hot it was the last time it fired, from 0 to 1, the tick that was, and 1 if it overheated then and has not been seen to recover.</summary>
    public float Heat;
    public int HeatTick;
    public int IsOverheated;

    /// <summary>How much of its battery is used, from 0 to 1. Halo calls this its age. It never comes back.</summary>
    public float Age;

    public int NextShot;

    /// <summary>When its second trigger may fire again.</summary>
    public int NextShot2;

    /// <summary>
    /// For each trigger that has to be charged: how many ticks it has been held, and the last tick that
    /// grew on. Held on a later tick than the one after, it starts again from nothing. -1 ticks means it
    /// has gone off by itself and waits to be let go.
    /// </summary>
    public int Charge;
    public int ChargeTick;
    public int Charge2;
    public int ChargeTick2;

    /// <summary>For each trigger: the tick until which it goes on firing by itself, after discharging. Halo calls this spewing.</summary>
    public int Spew;
    public int Spew2;

    /// <summary>How far each trigger has spun up towards its final rate of fire, from 0 to 1.</summary>
    public float Spin;
    public float Spin2;

    /// <summary>The tick either trigger last fired on, or 0 if neither ever has.</summary>
    public int LastShot;

    /// <summary>Which triggers that work as switches are on: 1 for the first, 2 for the second.</summary>
    public int Latched;

    /// <summary>How many shots its second trigger has loaded for the first to fire.</summary>
    public int Loaded;

    /// <summary>When it will finish reloading, or 0 if it is not.</summary>
    public int ReloadDone;

    /// <summary>How inaccurate firing has made it: 0 is settled, and 1 is as bad as it gets.</summary>
    public float Error;

    /// <summary>The tick after the one it was last dropped on, or 0 if nobody has ever held it. When room is short, the one dropped longest ago goes first.</summary>
    public int Dropped;
}

/// <summary>The rest of a projectile.</summary>
public struct ProjectileData
{
    public DatumHandle Object;

    /// <summary>The biped that fired it, which may be gone by now.</summary>
    public DatumHandle Owner;

    public Vector3 Velocity;
    public int End;

    /// <summary>1 once it has bounced. Until then it cannot hit whoever fired it.</summary>
    public int HasBounced;

    /// <summary>How many times as much it hurts, because of who fired it.</summary>
    public float DamageScale;

    /// <summary>The side of whoever fired it. None if nobody did.</summary>
    public Team Team;

    /// <summary>Who it turns towards as it flies, if its tag lets it turn at all. None for a shot that flies straight.</summary>
    public DatumHandle Target;
}

/// <summary>The rest of an effect. Where each particle is follows from these, so particles are never stored.</summary>
public struct EffectData
{
    public DatumHandle Object;
    public int Start;
    public int End;
    public uint Seed;
}

/// <summary>
/// A mark left on a surface. What it looks like follows from its seed and its
/// effect's decal tag, so none of that is stored. A place in the list is free once
/// the tick has reached <see cref="End"/>, which is so for one that was never used.
/// </summary>
public struct DecalData
{
    /// <summary>Where it is, on the surface.</summary>
    public Vector3 Position;

    /// <summary>Which way the surface faces there.</summary>
    public Vector3 Normal;

    /// <summary>The effect that left it: an index into the level's definitions. Its tag names the decal.</summary>
    public int Definition;

    /// <summary>The tick it was made.</summary>
    public int Start;

    /// <summary>The tick the last of it is gone, or the largest number there is for one that stays.</summary>
    public int End;

    public uint Seed;
}

/// <summary>The rest of a device: a door, for now. Position and power each run from 0 to 1, as in Halo.</summary>
public struct DeviceData
{
    public DatumHandle Object;

    /// <summary>How open it is: 0 is shut and 1 is open.</summary>
    public float Position;

    /// <summary>The position it is heading for.</summary>
    public float DesiredPosition;

    /// <summary>How fast its position is changing, each second. Negative while it closes.</summary>
    public float Speed;

    /// <summary>With no power it stays where it is and does not open by itself.</summary>
    public float Power;

    /// <summary>How many ticks a door has been fully open. It starts to close when this reaches its open time.</summary>
    public int OpenTicks;

    /// <summary>Which way it was last going: 1 opening, -1 closing, 0 at rest. Its effects are made when this changes.</summary>
    public int Motion;

    /// <summary>1 while it opens and closes by itself.</summary>
    public int IsAutomatic;

    /// <summary>1 while it blocks the way. It has a body in the physics world only then.</summary>
    public int IsSolid;

    /// <summary>Where a platform is when it is shut. It travels from here.</summary>
    public Vector3 Home;

    /// <summary>How it is turned when it is shut. One whose path turns it is turned from this.</summary>
    public Quaternion HomeRotation;

    /// <summary>
    /// The pace a script has set for where it is heading now, in place of its tag's: the
    /// fastest its position changes, each second, and how many seconds it takes to get
    /// up to that and to stop from it. A top speed of 0 means its tag decides. It is
    /// forgotten once it arrives, or is sent somewhere in the ordinary way.
    /// </summary>
    public float PaceTop;
    public float PaceIn;
    public float PaceOut;

    /// <summary>
    /// Which of its clips a platform goes by: 0 for its device position clip, or one
    /// more than the place of another track on its animation graph. A script chooses.
    /// </summary>
    public int Track;

    /// <summary>
    /// How far a machine whose leg has given way has sunk, from 0 for standing to 1 for all the way down, as
    /// Halo 3's Scarab kneels. Its phase is 0 for standing, 1 while it sinks, 2 while it stays down and 3
    /// while it gets back up, and its ticks count how long it has been down.
    /// </summary>
    public float Buckle;
    public int BucklePhase;
    public int BuckleTicks;
}

/// <summary>What one of the level's device groups is at.</summary>
public struct DeviceGroupData
{
    /// <summary>From 0 to 1.</summary>
    public float Value;

    /// <summary>1 if it may change only once more, and then never again. 2 once it has.</summary>
    public int ChangesOnce;
}

/// <summary>The player, whether or not they are alive right now.</summary>
public struct PlayerData
{
    /// <summary>The biped they control, which may be gone.</summary>
    public DatumHandle Biped;

    /// <summary>When they will come back, or 0 if that has not been decided.</summary>
    public int Return;

    /// <summary>How far big hits have jolted their aim in all, in radians. It is added to where their controls point.</summary>
    public float KickYaw;
    public float KickPitch;

    /// <summary>1 while walking into another biped takes it over.</summary>
    public int BumpPossession;

    /// <summary>The first tick on which walking into someone may take them over again.</summary>
    public int BumpAgain;

    /// <summary>
    /// Where the controls have the view pointing, in radians, before any jolt is added. A mouse sets it outright.
    /// A controller's stick turns it, which is why it is kept here and not in the view.
    /// </summary>
    public float LookYaw;
    public float LookPitch;

    /// <summary>How many ticks running a controller's stick has been held over to one side, which is what speeds its turning up.</summary>
    public int LookPegged;

    /// <summary>The same for up and down. Each way has a timer of its own, as in Halo 2.</summary>
    public int LookPeggedPitch;

    /// <summary>What this tick's input was made with: 0 for a mouse, 1 for a controller.</summary>
    public int Device;

    /// <summary>
    /// The enemy that the player's aim is being helped towards, or none. Then how strongly shots bend towards
    /// it, and how strongly the view is held by it, each from 0 to 1. Chosen afresh every tick.
    /// </summary>
    public DatumHandle AimTarget;
    public float AutoaimStrength;
    public float MagnetismStrength;
}

/// <summary>The rest of a vehicle. All times are ticks.</summary>
public struct VehicleData
{
    public DatumHandle Object;

    /// <summary>How fast it is going, and how fast it is turning: about which direction, and by how many radians a second.</summary>
    public Vector3 Velocity;
    public Vector3 Spin;

    /// <summary>How far its wheels are turned, in radians. Positive is to the left.</summary>
    public float Steering;

    /// <summary>How many of its mass points were on the ground last tick.</summary>
    public int Grounded;

    /// <summary>Until when it is being turned back onto its wheels. 0 for not at all.</summary>
    public int RightingEnd;

    /// <summary>
    /// Whether actors may get in by themselves, and which: 1 if a script has said so,
    /// how near they must be or 0 for the usual, their side or none for any, and one
    /// more than their encounter or squad as scripts number them, or 0 for any.
    /// </summary>
    public int IsEnterable;
    public float EnterableDistance;
    public Team EnterableTeam;
    public int EnterableAi;

    /// <summary>The one kind of actor that may get in by itself: an index into the level's actors, plus 1. 0 for any.</summary>
    public int EnterableActor;

    /// <summary>One more than the encounter or squad it belongs to, as scripts number them, or 0. Actors who get in join it.</summary>
    public int Encounter;

    /// <summary>How much damage it has taken. One with health is destroyed when this reaches it.</summary>
    public float Damage;

    /// <summary>When something last hurt it, whether or not it can be destroyed. 0 for never.</summary>
    public int LastHurt;

    /// <summary>The tick it was destroyed, or 0 if it has not been. A destroyed vehicle is a wreck: it lies where it is and nobody can use it.</summary>
    public int DestroyedAt;

    /// <summary>1 once someone has driven it, until it is empty. And the tick its driver left, or 0 while it has one.</summary>
    public int HadDriver;
    public int DriverGone;

    /// <summary>
    /// The weapon that is part of it, or none, and which way that points from
    /// straight ahead of the vehicle, in radians: to the left, and upwards.
    /// </summary>
    public DatumHandle Weapon;
    public float WeaponYaw;
    public float WeaponPitch;

    /// <summary>For a flyer: how far it is tipped over to one side and how far its nose is down, in radians.</summary>
    public float Bank;
    public float Lean;

    /// <summary>For a flyer: how far its legs are down, from 0 for flying to 1 for landed.</summary>
    public float Landing;

    /// <summary>How far its hatch is open, from 0 to 1, and 1 if it has been told to open.</summary>
    public float Hatch;
    public int HatchWanted;

    /// <summary>
    /// 1 while it flies the simple way, as Halo's scripts can switch a vehicle to: it has
    /// no weight, nothing on the ground holds or pushes it, and its speed goes straight to
    /// what its pilot asks for, within its limits. A pilot following points flies like this.
    /// </summary>
    public int IsHovering;

    /// <summary>Who is in each seat, in the order of its tag's seats. None for an empty one.</summary>
    public VehicleRiders Riders;
}

[System.Runtime.CompilerServices.InlineArray(GameState.MaxSeats)]
public struct VehicleRiders
{
    private DatumHandle _first;
}
