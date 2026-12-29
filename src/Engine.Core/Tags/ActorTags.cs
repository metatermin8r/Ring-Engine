namespace Engine.Core.Tags;

/// <summary>How far a noise carries to actors. See <see cref="ActorTag.HearingDistance"/>.</summary>
public enum NoiseVolume
{
    Silent,
    /// <summary>A quarter of the distance that a loud noise carries.</summary>
    Quiet,
    /// <summary>Just over half of the distance.</summary>
    Medium,
    Loud,
    /// <summary>Everyone in the level hears it.</summary>
    Shout,
}

/// <summary>Whose side someone is on. Everyone is against every other side, except that players and allies are friends.</summary>
public enum Team
{
    /// <summary>Nobody's enemy.</summary>
    None,
    Player,
    Ally,
    Enemy,
    Outsider,
    Guardian,
}

[Flags]
public enum ActorFlags
{
    None = 0,
    /// <summary>Fires briefly at the place where it lost sight of someone.</summary>
    ShootAtTargetsLastLocation = 1 << 0,
    /// <summary>Holds its fire while a friend is in the way.</summary>
    AvoidFriendsLineOfFire = 1 << 1,
    /// <summary>An enemy that turns up inside its surprise distance makes it run, not just freeze.</summary>
    PanicWhenSurprised = 1 << 2,
    /// <summary>It runs when enough of the friends it can see are running.</summary>
    PanicInGroups = 1 << 3,
    /// <summary>It runs straight at its enemy, whatever distance it likes to fight from.</summary>
    AlwaysChargeAtEnemies = 1 << 4,
    /// <summary>The same, but only while its squad is attacking and not defending.</summary>
    AlwaysChargeInAttackingMode = 1 << 5,
    /// <summary>It goes berserk whenever it has an enemy and its squad is attacking.</summary>
    AlwaysBerserkInAttackingMode = 1 << 6,

    /// <summary>It crouches while a friend is shooting past it.</summary>
    CrouchWhenInLineOfFire = 1 << 7,

    /// <summary>It crouches while it stands on guard with nobody to fight.</summary>
    CrouchWhenGuarding = 1 << 8,

    /// <summary>It jumps over a crate in its way that has a vault marker, where others go round. The name is Halo 2's.</summary>
    VaultCrouch = 1 << 9,

    /// <summary>With nowhere else to go, it jumps onto a crate in its way that has a mount marker. Halo 2's name, as the next two are.</summary>
    MountCrouch = 1 << 10,

    /// <summary>With nowhere else to go, it pulls itself up onto a crate of middling height that has a marker for that.</summary>
    HoistCrouch = 1 << 11,

    /// <summary>The same, onto a tall crate.</summary>
    HoistStand = 1 << 12,

    /// <summary>
    /// After hiding behind a crate it stays and fights from there: up from a bunker to fire and down again, and out
    /// from a corner and back. The name is Halo 3's.
    /// </summary>
    CoverPeek = 1 << 13,

    /// <summary>
    /// With nowhere else to go, it shoves over a crate that is in its way. Halo 2's design calls this a knock, and
    /// says it takes far more effort than smashing.
    /// </summary>
    KnockObstacle = 1 << 14,

    /// <summary>With nowhere else to go, it strikes a crate in its way that can be destroyed, until it is gone. The name is Halo's.</summary>
    DestroyObstacle = 1 << 15,

    /// <summary>When its enemy goes behind a crate that can be destroyed, it shoots the crate until it is gone. The name is Halo 3's.</summary>
    DestroyCover = 1 << 16,

    /// <summary>
    /// With nowhere to hide, it pushes over a tall crate and hides behind that. Halo 2's design calls this knocking
    /// something over to create cover.
    /// </summary>
    KnockToMakeCover = 1 << 17,

    /// <summary>
    /// With a loose crate at arm's length between it and an enemy it can see, it shoves the crate at them. Halo 2's
    /// design calls this knocking an object onto a target.
    /// </summary>
    KnockOntoTarget = 1 << 18,

    /// <summary>
    /// It dives from a grenade or into cover even where that takes it over an edge, and comes down wherever it
    /// comes down. Halo calls this dive off ledges.
    /// </summary>
    DiveOffLedges = 1 << 19,
}

[Flags]
public enum ActorVariantFlags
{
    None = 0,
    CanShootWhileFlying = 1 << 0,
    HasUnlimitedGrenades = 1 << 1,
    CannotUseRangedWeapons = 1 << 2,

    /// <summary>It is camouflaged from the start, as a rank can be in Halo.</summary>
    ActiveCamouflage = 1 << 3,
}

/// <summary>Another way an actor can fire its weapon now and then. The names of this and the next are Halo's.</summary>
public enum SpecialFireMode
{
    None,

    /// <summary>It holds the first trigger down for a whole burst, so a weapon that charges fires charged.</summary>
    Overcharge,

    /// <summary>It fires the weapon's second trigger.</summary>
    SecondaryTrigger,
}

/// <summary>When an actor may use its special fire.</summary>
public enum SpecialFireSituation
{
    Never,

    /// <summary>Only at an enemy it can see.</summary>
    EnemyVisible,

    /// <summary>Only at an enemy it cannot see: where they went behind something.</summary>
    EnemyOutOfSight,

    /// <summary>Only while it is on the move.</summary>
    Strafing,
}

/// <summary>When an actor crouches to make itself a smaller target. The names are Halo's.</summary>
public enum DefensiveCrouchType
{
    Never,
    /// <summary>While it has been hurt in the last few seconds.</summary>
    Danger,
    /// <summary>While its shield is under half.</summary>
    LowShields,
    /// <summary>Whenever it can see an enemy.</summary>
    AnyTarget,
}

public enum GrenadeStimulus
{
    Never,
    VisibleTarget,
}

public enum GrenadeTrajectory
{
    /// <summary>Low and quick.</summary>
    Toss,
    /// <summary>High, to come down from above.</summary>
    Lob,
}

/// <summary>
/// How a kind of character thinks: what it notices, how quickly, and how long it
/// keeps looking. Its body is a biped, and its rank is an actor variant.
/// </summary>
[Tag("actor", 1)]
public sealed class ActorTag : Tag
{
    [TagField("Habits to turn on.", Group = "General")]
    public ActorFlags Flags { get; private set; } = ActorFlags.ShootAtTargetsLastLocation | ActorFlags.AvoidFriendsLineOfFire;

    [TagField("The furthest it can see.", Unit = "m", Min = 0, Max = 1_000, Group = "Seeing and hearing")]
    public float MaxVisionDistance { get; private set; } = 35;

    [TagField("Straight ahead, it sees the whole way and notices things quickest. Measured from side to side.", Unit = "°", Min = 0, Max = 360, Group = "Seeing and hearing")]
    public float CentralVisionAngle { get; private set; } = 80;

    [TagField("Out to here it sees less and less far, and takes twice as long to notice things.", Unit = "°", Min = 0, Max = 360, Group = "Seeing and hearing")]
    public float MaxVisionAngle { get; private set; } = 130;

    [TagField("What it can see out of the corner of its eye.", Unit = "°", Min = 0, Max = 360, Group = "Seeing and hearing")]
    public float PeripheralVisionAngle { get; private set; } = 200;

    [TagField("How far it can see out of the corner of its eye.", Unit = "m", Min = 0, Max = 1_000, Group = "Seeing and hearing")]
    public float PeripheralDistance { get; private set; } = 5;

    [TagField("How far away it can hear a loud noise, such as a rifle. Quieter ones have to be closer.", Unit = "m", Min = 0, Max = 1_000, Group = "Seeing and hearing")]
    public float HearingDistance { get; private set; } = 40;

    [TagField("The chance of noticing a shot that flies past, and where it came from.", Min = 0, Max = 1, Group = "Noticing")]
    public float NoticeProjectileChance { get; private set; } = 0.8f;

    [TagField("How long an enemy must be in view to be noticed during a fight.", Unit = "s", Min = 0, Max = 60, Group = "Noticing")]
    public float CombatPerceptionTime { get; private set; } = 0.1f;

    [TagField("The same, when it knows that something is going on.", Unit = "s", Min = 0, Max = 60, Group = "Noticing")]
    public float GuardPerceptionTime { get; private set; } = 0.4f;

    [TagField("The same, when it suspects nothing.", Unit = "s", Min = 0, Max = 60, Group = "Noticing")]
    public float NonCombatPerceptionTime { get; private set; } = 1;

    [TagField("An enemy first noticed this close startles it.", Unit = "m", Min = 0, Max = 100, Group = "Noticing")]
    public float SurpriseDistance { get; private set; } = 4;

    [TagField("The chance of running from a grenade.", Min = 0, Max = 1, Group = "Dodging")]
    public float DiveFromGrenadeChance { get; private set; } = 0.8f;

    [TagField("The chance of noticing a vehicle that is about to run it over, and getting out of the way.", Min = 0, Max = 1, Group = "Dodging")]
    public float NoticeVehicleChance { get; private set; } = 0.8f;

    [TagField("When it crouches to make itself a smaller target. It always stands to move.", Group = "Dodging")]
    public DefensiveCrouchType DefensiveCrouchType { get; private set; }

    [TagField("The least time between one try at a melee and the next.", Unit = "s", Min = 0, Max = 600, Group = "Melee")]
    public float MeleeAttackDelay { get; private set; } = 1.5f;

    [TagField("The gap between itself and its enemy at which it starts its swing, never more than its reach. 0 for the usual, which is four fifths of its reach between their middles.", Unit = "m", Min = 0, Max = 100, Group = "Melee")]
    public float MeleeFudgeFactor { get; private set; }

    [TagField("How long it runs at an enemy to get a melee in before giving up.", Unit = "s", Min = 0, Max = 600, Group = "Melee")]
    public float MeleeChargeTime { get; private set; } = 3;

    [TagField("An enemy it is running at that is between these distances away may be leapt at. 0 and 0 for one that never leaps.", Unit = "m", Min = 0, Max = 100, Group = "Melee")]
    public TagBounds MeleeLeapRange { get; private set; }

    [TagField("How fast a leap carries it over the ground. 0 for one that never leaps.", Unit = "m/s", Min = 0, Max = 100, Group = "Melee")]
    public float MeleeLeapVelocity { get; private set; }

    [TagField("The chance that it leaps, decided once each time it sets off at an enemy.", Min = 0, Max = 1, Group = "Melee")]
    public float MeleeLeapChance { get; private set; }

    [TagField("How much of an arc a leap is. At 1 it comes down where its enemy was. Less is flatter, and comes down short of them.", Min = 0, Max = 1, Group = "Melee")]
    public float MeleeLeapBallistic { get; private set; }

    [TagField("How long it watches the place where it lost an enemy before going to look.", Unit = "s", Min = 0, Max = 600, Group = "Searching")]
    public TagBounds UncoverDelayTime { get; private set; } = new(1, 2.5f);

    [TagField("How long it searches before giving up.", Unit = "s", Min = 0, Max = 600, Group = "Searching")]
    public TagBounds TargetSearchTime { get; private set; } = new(15, 25);

    [TagField("How long it looks around at each place it searches.", Unit = "s", Min = 0, Max = 600, Group = "Searching")]
    public TagBounds PursuitPositionTime { get; private set; } = new(1.5f, 3);

    [TagField("How often it turns to look another way when it suspects nothing.", Unit = "s", Min = 0, Max = 600, Group = "Idling")]
    public TagBounds NonCombatIdleFacing { get; private set; } = new(4, 9);

    [TagField("The same, once it knows that something is going on.", Unit = "s", Min = 0, Max = 600, Group = "Idling")]
    public TagBounds GuardIdleFacing { get; private set; } = new(1.5f, 4);

    [TagField("How far it turns either way while standing around.", Unit = "°", Min = 0, Max = 180, Group = "Idling")]
    public float IdleFacingRange { get; private set; } = 40;

    [TagField("How much room it leaves between its middle and a wall as it finds its way. 0 for half as wide as its body. Only matters when that is more than the level's walkable area was made for. The name is Halo's.", Unit = "m", Min = 0, Max = 10, Group = "Getting about")]
    public float PathfindingRadius { get; private set; }

    [TagField("It walks straight into loose things and bipeds of this size and smaller, as if they were not there. The names of these four are Halo 2's.", Group = "Getting about")]
    public AiSize ObstacleIgnoreSize { get; private set; }

    [TagField("It knocks aside crates of this size and smaller that it walks into.", Group = "Getting about")]
    public AiSize ObstacleSmashableSize { get; private set; }

    [TagField("Done to anyone on foot that it knocks aside as it walks through them, friend or enemy: trampling, as in Halo 2. With none, being knocked aside does not hurt.", Group = "Getting about")]
    public TagReference<DamageEffectTag> TrampleDamage { get; private set; }

    [TagField("The smallest crate it jumps onto when one is in its way. With neither size set, it jumps onto any it can.", Group = "Getting about")]
    public AiSize ObstacleLeapMinSize { get; private set; }

    [TagField("The biggest crate it jumps onto when one is in its way.", Group = "Getting about")]
    public AiSize ObstacleLeapMaxSize { get; private set; }

    [TagField("For a flyer with nothing to do: how far from its post it drifts about. 0 to hang still.", Unit = "m", Min = 0, Max = 100, Group = "Getting about")]
    public float FlightWanderDistance { get; private set; }

    [TagField("And how long it stays at each place before drifting to another.", Unit = "s", Min = 0, Max = 600, Group = "Getting about")]
    public TagBounds FlightWanderTime { get; private set; } = new(3, 7);

    [TagField("How often it says something while it suspects nothing.", Unit = "s", Min = 0, Max = 600, Group = "Talking")]
    public TagBounds NoncombatIdleSpeechTime { get; private set; } = new(20, 45);

    [TagField("How often it says something during a fight, when nothing new has happened.", Unit = "s", Min = 0, Max = 600, Group = "Talking")]
    public TagBounds CombatIdleSpeechTime { get; private set; } = new(7, 15);

    [TagField("How long it stays at one firing position during a fight.", Unit = "s", Min = 0, Max = 600, Group = "Choosing positions")]
    public TagBounds CombatPositionTime { get; private set; } = new(4, 9);

    [TagField("How long it stays at one position while guarding.", Unit = "s", Min = 0, Max = 600, Group = "Choosing positions")]
    public TagBounds GuardPositionTime { get; private set; } = new(6, 14);

    [TagField("Its next firing position is at least this far from the one it is leaving.", Unit = "m", Min = 0, Max = 100, Group = "Choosing positions")]
    public float OldPositionAvoidDist { get; private set; } = 3;

    [TagField("It does not pick a firing position this close to a friend.", Unit = "m", Min = 0, Max = 100, Group = "Choosing positions")]
    public float FriendAvoidDist { get; private set; } = 2.5f;

    [TagField("It thinks about taking cover when its shield falls below this much of a full one.", Min = 0, Max = 1, Group = "Taking cover")]
    public float HideShieldFraction { get; private set; } = 0.3f;

    [TagField("It comes out of cover once its shield is back above this.", Min = 0, Max = 1, Group = "Taking cover")]
    public float AttackShieldFraction { get; private set; } = 0.8f;

    [TagField("It only goes looking for a lost enemy while its shield is above this.", Min = 0, Max = 1, Group = "Taking cover")]
    public float PursueShieldFraction { get; private set; } = 0.5f;

    [TagField("Losing this much of its health and shield within two seconds also makes it think about cover. 0 for never.", Min = 0, Max = 1, Group = "Taking cover")]
    public float CoverDamageThreshold { get; private set; } = 0.4f;

    [TagField("How long it stays in cover.", Unit = "s", Min = 0, Max = 600, Group = "Taking cover")]
    public TagBounds HideBehindCoverTime { get; private set; } = new(3, 6);

    [TagField("The furthest it goes for cover.", Unit = "m", Min = 0, Max = 1_000, Group = "Taking cover")]
    public float MaxSeekCoverDistance { get; private set; } = 12;

    [TagField("The chance that it takes cover when it thinks about it.", Min = 0, Max = 1, Group = "Taking cover")]
    public float DiveIntoCoverChance { get; private set; } = 0.8f;

    [TagField("The chance that it comes out when its time in cover is up. Otherwise it stays as long again.", Min = 0, Max = 1, Group = "Taking cover")]
    public float EmergeFromCoverChance { get; private set; } = 0.6f;

    [TagField("Actors with this mind are its leaders. Seeing one die may make it panic.", Group = "Panicking")]
    public TagReference<ActorTag> LeaderType { get; private set; }

    [TagField("The chance that it panics when it sees a leader die.", Min = 0, Max = 1, Group = "Panicking")]
    public float LeaderKilledPanicChance { get; private set; }

    [TagField("Once it has seen this many friends die, each one more may make it panic. 0 for never.", Min = 0, Max = 64, Group = "Panicking")]
    public int FriendsKilledTrigger { get; private set; }

    [TagField("The chance that it then panics.", Min = 0, Max = 1, Group = "Panicking")]
    public float FriendKilledPanicChance { get; private set; }

    [TagField("With 'panic in groups', it runs when it can see this many friends running.", Min = 0, Max = 64, Group = "Panicking")]
    public int FriendsRetreatingTrigger { get; private set; }

    [TagField("Losing about this much of its health and shield within two seconds makes it panic. 0 for never.", Min = 0, Max = 1, Group = "Panicking")]
    public float PanicDamageThreshold { get; private set; }

    [TagField("How long it runs when it panics.", Unit = "s", Min = 0, Max = 600, Group = "Panicking")]
    public TagBounds RetreatTime { get; private set; } = new(4, 7);

    [TagField("How long it cowers after running, before it is itself again.", Unit = "s", Min = 0, Max = 600, Group = "Panicking")]
    public TagBounds CoweringTime { get; private set; } = new(2, 4);

    [TagField("With this much of its health and shield left or less, a big enough hit sends it berserk. 0 for never.", Min = 0, Max = 1, Group = "Going berserk")]
    public float BerserkDamageThreshold { get; private set; }

    [TagField("How much of its health and shield one hit has to take for that.", Min = 0, Max = 1, Group = "Going berserk")]
    public float BerserkDamageAmount { get; private set; }

    [TagField("An enemy it can see this close sends it berserk. 0 for never.", Unit = "m", Min = 0, Max = 1_000, Group = "Going berserk")]
    public float BerserkProximity { get; private set; }

    public override IEnumerable<(string Field, string Message)> FindProblems()
    {
        if (CentralVisionAngle > MaxVisionAngle)
        {
            yield return ("central_vision_angle", "This has to fit inside the maximum vision angle.");
        }
    }
}

/// <summary>One rank of an actor: whose body it has, and what sets it apart from the others. This is what gets placed in a level.</summary>
[Tag("actor_variant", 1)]
public sealed class ActorVariantTag : Tag
{
    [TagField("How it thinks.", Group = "Who it is")]
    public TagReference<ActorTag> ActorDefinition { get; private set; }

    [TagField("The next rank up. A squad may place some of its actors as this instead, by its own setting and the difficulty. The name is Halo's.", Group = "Who it is")]
    public TagReference<ActorVariantTag> MajorVariant { get; private set; }

    [TagField("Its body, with the weapons and health that come with it.", Group = "Who it is")]
    public TagReference<BipedTag> Unit { get; private set; }

    [TagField("Things to turn on.", Group = "Who it is")]
    public ActorVariantFlags Flags { get; private set; }

    [TagField("The weapon it starts with. With none, it has whatever its unit comes with.", Group = "Who it is")]
    public TagReference<WeaponTag> Weapon { get; private set; }

    [TagField("Makes its shots hurt this many times as much. 0 for no change.", Min = 0, Max = 100, Group = "Who it is")]
    public float WeaponDamageModifier { get; private set; }

    [TagField("Its health, instead of its unit's. 0 for no change.", Min = 0, Max = 100_000, Group = "Health")]
    public float BodyVitality { get; private set; }

    [TagField("Its shield, instead of its unit's. 0 for no change.", Min = 0, Max = 100_000, Group = "Health")]
    public float ShieldVitality { get; private set; }

    [TagField("Sees this far instead of what its actor says. 0 for no change.", Unit = "m", Min = 0, Max = 1_000, Group = "Seeing and range")]
    public float ModifiedVisionRange { get; private set; }

    [TagField("How long it freezes when it is startled.", Unit = "s", Min = 0, Max = 60, Group = "Seeing and range")]
    public float SurpriseDelayTime { get; private set; } = 0.6f;

    [TagField("Does not shoot at anyone further away than this.", Unit = "m", Min = 0, Max = 1_000, Group = "Seeing and range")]
    public float MaximumFiringDistance { get; private set; } = 35;

    [TagField("An enemy that comes this near is run at and struck. 0 for one that never melees.", Unit = "m", Min = 0, Max = 100, Group = "Seeing and range")]
    public float MeleeRange { get; private set; }

    [TagField("It gives up running at an enemy that gets further away than this.", Unit = "m", Min = 0, Max = 100, Group = "Seeing and range")]
    public float MeleeAbortRange { get; private set; }

    [TagField("The same as the melee range, while it is berserk. 0 for the usual one.", Unit = "m", Min = 0, Max = 100, Group = "Seeing and range")]
    public float BerserkMeleeRange { get; private set; }

    [TagField("The same as the melee abort range, while it is berserk. 0 for the usual one.", Unit = "m", Min = 0, Max = 100, Group = "Seeing and range")]
    public float BerserkMeleeAbortRange { get; private set; }

    [TagField("How far from its enemy it likes to stand. It picks firing positions to suit.", Unit = "m", Min = 0, Max = 1_000, Group = "Seeing and range")]
    public TagBounds DesiredCombatRange { get; private set; } = new(8, 20);

    [TagField("Taps the trigger this often during a burst. 0 holds it down.", Unit = "per s", Min = 0, Max = 60, Group = "Firing")]
    public float RateOfFire { get; private set; }

    [TagField("How far its shots can stray. 0 for the same as anyone else with its weapon.", Unit = "°", Min = 0, Max = 45, Group = "Firing")]
    public float ProjectileError { get; private set; }

    [TagField("Another way it fires now and then: a charged shot, or its weapon's second trigger. The names of these six are Halo's.", Group = "Special fire")]
    public SpecialFireMode SpecialFireMode { get; private set; }

    [TagField("When it may.", Group = "Special fire")]
    public SpecialFireSituation SpecialFireSituation { get; private set; }

    [TagField("How likely each burst is to be fired that way, when it may be.", Min = 0, Max = 1, Group = "Special fire")]
    public float SpecialFireChance { get; private set; }

    [TagField("How long it waits after one before it may fire another.", Unit = "s", Min = 0, Max = 600, Group = "Special fire")]
    public float SpecialFireDelay { get; private set; }

    [TagField("Makes its special fire hurt this many times as much, on top of its weapon damage modifier. 0 for no change.", Min = 0, Max = 100, Group = "Special fire")]
    public float SpecialDamageModifier { get; private set; }

    [TagField("How much further its special fire can stray.", Unit = "°", Min = 0, Max = 45, Group = "Special fire")]
    public float SpecialProjectileError { get; private set; }

    [TagField("How long it waits before its first burst at someone new.", Unit = "s", Min = 0, Max = 60, Group = "Bursts")]
    public TagBounds FirstBurstDelayTime { get; private set; } = new(0.3f, 0.7f);

    [TagField("How long each burst lasts.", Unit = "s", Min = 0, Max = 60, Group = "Bursts")]
    public TagBounds BurstDuration { get; private set; } = new(0.6f, 1.2f);

    [TagField("How long it waits between bursts.", Unit = "s", Min = 0, Max = 60, Group = "Bursts")]
    public TagBounds BurstSeparation { get; private set; } = new(0.6f, 1.2f);

    [TagField("How far to one side of its target each burst starts.", Unit = "m", Min = 0, Max = 100, Group = "Bursts")]
    public float BurstOriginRadius { get; private set; } = 0.8f;

    [TagField("How far above or below its target a burst may start. 0 is level, and 90 is anywhere around it.", Unit = "°", Min = 0, Max = 90, Group = "Bursts")]
    public float BurstOriginAngle { get; private set; } = 15;

    [TagField("How far a burst moves back towards its target. Negative moves away.", Unit = "m", Min = -100, Max = 100, Group = "Bursts")]
    public TagBounds BurstReturnLength { get; private set; } = new(0.8f, 1.2f);

    [TagField("How steeply a burst may move back. 0 is level.", Unit = "°", Min = 0, Max = 90, Group = "Bursts")]
    public float BurstReturnAngle { get; private set; } = 15;

    [TagField("The fastest a burst can sweep across. 0 for no limit.", Unit = "°/s", Min = 0, Max = 10_000, Group = "Bursts")]
    public float BurstAngularVelocity { get; private set; }

    [TagField("How closely a burst follows someone who moves. 0 stays where it started, and 1 follows them exactly.", Min = 0, Max = 1, Group = "Bursts")]
    public float TargetTracking { get; private set; } = 0.85f;

    [TagField("How well it aims ahead of someone who moves. 0 shoots right at them, and 1 at where they will be.", Min = 0, Max = 1, Group = "Bursts")]
    public float TargetLeading { get; private set; } = 0.8f;

    [TagField("How long someone counts as a new target.", Unit = "s", Min = 0, Max = 60, Group = "A new target")]
    public float NewTargetFiringPatternTime { get; private set; } = 2;

    [TagField("Multiplies how long bursts last against a new target. 0 for no change.", Min = 0, Max = 100, Group = "A new target")]
    public float NewTargetBurstDuration { get; private set; }

    [TagField("Multiplies the wait between bursts against a new target. 0 for no change.", Min = 0, Max = 100, Group = "A new target")]
    public float NewTargetBurstSeparation { get; private set; }

    [TagField("Multiplies how often it taps the trigger against a new target. 0 for no change.", Min = 0, Max = 100, Group = "A new target")]
    public float NewTargetRateOfFire { get; private set; }

    [TagField("Multiplies how far its shots stray against a new target. 0 for no change.", Min = 0, Max = 100, Group = "A new target")]
    public float NewTargetProjectileError { get; private set; }

    [TagField("Multiplies how long bursts last while it moves. 0 for no change.", Min = 0, Max = 100, Group = "On the move")]
    public float MovingBurstDuration { get; private set; }

    [TagField("Multiplies the wait between bursts while it moves. 0 for no change.", Min = 0, Max = 100, Group = "On the move")]
    public float MovingBurstSeparation { get; private set; }

    [TagField("Multiplies how often it taps the trigger while it moves. 0 for no change.", Min = 0, Max = 100, Group = "On the move")]
    public float MovingRateOfFire { get; private set; }

    [TagField("Multiplies how far its shots stray while it moves. 0 for no change.", Min = 0, Max = 100, Group = "On the move")]
    public float MovingProjectileError { get; private set; }

    [TagField("What it throws. With none, whatever its unit comes with.", Group = "Grenades")]
    public TagReference<ProjectileTag> GrenadeType { get; private set; }

    [TagField("How many grenades it starts with.", Min = 0, Max = 99, Group = "Grenades")]
    public TagBounds GrenadeCount { get; private set; } = new(1, 2);

    [TagField("What makes it think about throwing one.", Group = "Grenades")]
    public GrenadeStimulus GrenadeStimulus { get; private set; }

    [TagField("The chance of throwing one each time it thinks about it.", Min = 0, Max = 1, Group = "Grenades")]
    public float GrenadeChance { get; private set; } = 0.25f;

    [TagField("How often it thinks about it.", Unit = "s", Min = 0, Max = 600, Group = "Grenades")]
    public float GrenadeCheckTime { get; private set; } = 3;

    [TagField("It does not throw if someone else in its encounter threw this recently.", Unit = "s", Min = 0, Max = 600, Group = "Grenades")]
    public float EncounterGrenadeTimeout { get; private set; } = 4;

    [TagField("The nearest and furthest it will throw.", Unit = "m", Min = 0, Max = 1_000, Group = "Grenades")]
    public TagBounds GrenadeRanges { get; private set; } = new(7, 22);

    [TagField("How many enemies the explosion must reach to be worth it.", Min = 1, Max = 64, Group = "Grenades")]
    public int MinimumEnemyCount { get; private set; } = 1;

    [TagField("Only counts enemies this close to it.", Unit = "m", Min = 0, Max = 1_000, Group = "Grenades")]
    public float EnemyRadius { get; private set; } = 30;

    [TagField("Does not throw if a friend is this close to the target.", Unit = "m", Min = 0, Max = 100, Group = "Grenades")]
    public float CollateralDamageRadius { get; private set; } = 7;

    [TagField("How fast it throws.", Unit = "m/s", Min = 1, Max = 1_000, Group = "Grenades")]
    public float GrenadeVelocity { get; private set; } = 15;

    [TagField("How high it throws.", Group = "Grenades")]
    public GrenadeTrajectory TrajectoryType { get; private set; }

    public override IEnumerable<(string Field, string Message)> FindProblems()
    {
        if (ActorDefinition.IsNone)
        {
            yield return ("actor_definition", "Without an actor, it only stands there.");
        }

        if (Unit.IsNone)
        {
            yield return ("unit", "Without a unit, it has no body.");
        }
    }
}
