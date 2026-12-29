namespace Engine.Core.Tags;

/// <summary>
/// What something is made of. One list serves for everything, as in Halo: Combat
/// Evolved: a damage effect has a modifier for each, a level's surfaces and its
/// objects each name one, and footsteps, the mark a shot leaves and the sound of a
/// melee are chosen by it. The list is fixed here. A new kind of character with its
/// own weaknesses needs a new entry.
/// </summary>
public enum MaterialType
{
    /// <summary>A living body with nothing over it. What a biped is made of if it does not say.</summary>
    Flesh,
    /// <summary>A body in armor.</summary>
    Armor,
    /// <summary>Armor that most weapons can hardly mark.</summary>
    HeavyArmor,
    /// <summary>A robot or other machine.</summary>
    Machine,
    /// <summary>The shield around a whole body. What a biped's shield is made of if it does not say.</summary>
    EnergyShield,
    /// <summary>A shield that is carried and only covers what is behind it.</summary>
    HandShield,

    // What the world is made of. Halo's list has much the same.
    Dirt,
    Sand,
    /// <summary>Rock and concrete. What a surface or an object is made of if it does not say.</summary>
    Stone,
    Snow,
    Wood,
    /// <summary>Metal with nothing behind it, such as a drum or a duct, which rings.</summary>
    HollowMetal,
    /// <summary>Sheet metal: a panel, a locker, a railing.</summary>
    ThinMetal,
    /// <summary>Plate and girder, which hardly sounds at all.</summary>
    ThickMetal,
    Rubber,
    Glass,
    Plastic,
    Water,
    Leaves,
    Ice,
}

/// <summary>The kind of thing that did the damage. Nothing reads it yet: it is for what characters say.</summary>
public enum DamageCategory
{
    None,
    Falling,
    Bullet,
    Grenade,
    HighExplosive,
    Sniper,
    Melee,
    Flame,
    MountedWeapon,
    Vehicle,
    Energy,
    Shotgun,
}

public enum DamageSideEffect
{
    None,
    /// <summary>As a melee, kills outright anyone it reaches from behind, whatever their shield.</summary>
    LethalToTheUnsuspecting,
}

[Flags]
public enum DamageFlags
{
    None = 0,
    /// <summary>An explosion leaves whoever set it off alone.</summary>
    DoesNotHurtOwner = 1 << 0,
    /// <summary>A hit on the head kills at once, if any of it gets past the shield. Never works on a player.</summary>
    CanCauseHeadshots = 1 << 1,
    /// <summary>An explosion leaves alone everyone who is not an enemy of whoever set it off.</summary>
    DoesNotHurtFriends = 1 << 2,
    /// <summary>Whatever the shield does not take is lost.</summary>
    OnlyHurtsShields = 1 << 3,
    /// <summary>Goes straight to the body, and does not hold up the shield's return.</summary>
    SkipsShields = 1 << 4,
    /// <summary>A player who hurts or kills a friend with it is not blamed. For accidents, as in Halo 3.</summary>
    CannotCauseBetrayals = 1 << 5,
    /// <summary>It makes even a biped that resists pings flinch or stagger. The name is Halo's.</summary>
    PingsResistantUnits = 1 << 6,
    /// <summary>Nobody flinches or staggers at it, however much it hurts. The name is Halo's.</summary>
    DoesNotPingUnits = 1 << 7,

    /// <summary>The arrow that shows the player where they were hit from points down, wherever it came from, as in Halo.</summary>
    IndicatorPointsDown = 1 << 8,
}

/// <summary>How much more or less a damage effect does to one material.</summary>
public sealed class DamageModifier : TagStruct
{
    [TagField("The material.")]
    public MaterialType Material { get; private set; }

    [TagField("Damage to it is multiplied by this. 0 does nothing at all to it.", Min = 0, Max = 1_000)]
    public float Scale { get; private set; } = 1;
}

[Flags]
public enum BipedMaterialFlags
{
    None = 0,
    /// <summary>A hit here can be a headshot.</summary>
    Head = 1 << 0,
}

/// <summary>One part of a biped, and how it takes damage.</summary>
public sealed class BipedMaterial : TagStruct
{
    [TagField("What to call it, such as head or legs.")]
    public string Name { get; private set; } = "";

    [TagField("Things to turn on.")]
    public BipedMaterialFlags Flags { get; private set; }

    [TagField("What it is made of, which picks the damage effect's modifier.")]
    public MaterialType MaterialType { get; private set; }

    [TagField("The part of the biped it covers: from this far above its feet, to this far.", Unit = "m", Min = 0, Max = 10)]
    public TagBounds Heights { get; private set; } = new(0, 10);

    [TagField("Which part of the body it counts as, when a clip is picked for a hit here: Halo's damage part.")]
    public DamageRegion DamagePart { get; private set; }

    [TagField("How much of a hit here goes past the shield to the body. 1 means the shield does not cover it.", Min = 0, Max = 1)]
    public float ShieldLeak { get; private set; }

    [TagField("Damage to the shield from a hit here is multiplied by this.", Min = 0, Max = 1_000)]
    public float ShieldDamageMultiplier { get; private set; } = 1;

    [TagField("Damage to the body from a hit here is multiplied by this.", Min = 0, Max = 1_000)]
    public float BodyDamageMultiplier { get; private set; } = 1;

    public bool IsHead => (Flags & BipedMaterialFlags.Head) != 0;
}

/// <summary>How hard the game is. Chosen when a level starts, and the same until it ends.</summary>
public enum Difficulty
{
    Easy,
    Normal,
    Hard,
    Impossible,
}

/// <summary>
/// Values for the whole game, as in Halo: Combat Evolved. A scenario names the one
/// it uses. Each row of its difficulty table has a value for every difficulty.
/// For most rows 1 changes nothing; for the two that are added, 0 does.
/// </summary>
/// <summary>
/// How hard something has to be run into before it is hurt, and how much. The idea
/// is Halo 3's: a tag of its own, with a default named by the globals, that maps
/// how hard a hit is to a scale on the damage. The lowest speed and the smaller
/// scale for friends are Reach's. Halo measures the hit as an acceleration. Here it
/// is how much speed whoever is hit takes up: nearly all of the speed the two came
/// together at if what hit them is far heavier, as a vehicle is, and little of it
/// if it is lighter, as a small crate is.
/// </summary>
/// <summary>Which hits one part of a damage response is for.</summary>
public enum DamageResponseType
{
    /// <summary>Hits that land on a shield.</summary>
    Shielded,

    /// <summary>Hits that land on the body.</summary>
    Unshielded,

    /// <summary>Either.</summary>
    All,
}

/// <summary>Which of two screen flashes wins. A new one takes over unless the one showing matters more and has longer to go, as in Halo.</summary>
public enum ScreenFlashPriority
{
    Low,
    Medium,
    High,
}

/// <summary>What the player sees and feels for one kind of hit.</summary>
public sealed class DamageResponse : TagStruct
{
    [TagField("Which hits this is for. The first part in the list that fits a hit is the one used.")]
    public DamageResponseType ResponseType { get; private set; } = DamageResponseType.All;

    [TagField("Laid over the whole picture when the hit lands, fading away.")]
    public TagColor ScreenFlashColor { get; private set; } = new(1, 1, 1);

    [TagField("How strong the flash is at its start, where 1 hides the picture. 0 for no flash.", Min = 0, Max = 1)]
    public float ScreenFlashMaximumIntensity { get; private set; }

    [TagField("How long the flash takes to fade away.", Unit = "s", Min = 0, Max = 30)]
    public float ScreenFlashDuration { get; private set; } = 0.3f;

    [TagField("How much this flash matters against one that is already showing.")]
    public ScreenFlashPriority ScreenFlashPriority { get; private set; }

    [TagField("How long the view shakes, dying away. 0 for no shake.", Unit = "s", Min = 0, Max = 30)]
    public float CameraShakeDuration { get; private set; }

    [TagField("How far the shake moves the view at its start.", Unit = "m", Min = 0, Max = 5)]
    public float CameraShakeRandomTranslation { get; private set; }

    [TagField("How far the shake turns the view at its start.", Unit = "°", Min = 0, Max = 90)]
    public float CameraShakeRandomRotation { get; private set; }

    [TagField("How hard a controller's heavy motor shakes at the start, from 0 to 1, fading away. The names of these four are Halo's, which keeps them on its damage effect.", Min = 0, Max = 1)]
    public float LowFrequencyVibrateFrequency { get; private set; }

    [TagField("How long the heavy motor shakes.", Unit = "s", Min = 0, Max = 10)]
    public float LowFrequencyVibrateDuration { get; private set; }

    [TagField("The same for its light motor.", Min = 0, Max = 1)]
    public float HighFrequencyVibrateFrequency { get; private set; }

    [TagField("How long the light motor shakes.", Unit = "s", Min = 0, Max = 10)]
    public float HighFrequencyVibrateDuration { get; private set; }

    /// <summary>How long any of it lasts.</summary>
    public float Duration => Math.Max(
        Math.Max(ScreenFlashMaximumIntensity > 0 ? ScreenFlashDuration : 0, CameraShakeDuration),
        Math.Max(
            LowFrequencyVibrateFrequency > 0 ? LowFrequencyVibrateDuration : 0,
            HighFrequencyVibrateFrequency > 0 ? HighFrequencyVibrateDuration : 0));

    /// <summary>How hard each of a controller's motors shakes this long after it began: the heavy one and the light one, each from 0 to 1.</summary>
    public (float Low, float High) FindVibration(float seconds) => seconds < 0 ? (0, 0) : (
        LowFrequencyVibrateDuration > 0 ? LowFrequencyVibrateFrequency * Math.Max(1 - seconds / LowFrequencyVibrateDuration, 0) : 0,
        HighFrequencyVibrateDuration > 0 ? HighFrequencyVibrateFrequency * Math.Max(1 - seconds / HighFrequencyVibrateDuration, 0) : 0);
}

/// <summary>
/// What the player sees and feels when they are hit: a flash over the picture and a
/// shake of the view. It is a tag of its own, as in Halo 3, so that many damage
/// effects can share one. None of it changes the level: it is drawn from the note
/// the level keeps of the last hit.
/// </summary>
[Tag("damage_response", 1)]
public sealed class DamageResponseTag : Tag
{
    [TagField("One part for hits on a shield and one for hits on the body, or one for both.", MaxCount = 4)]
    public TagBlock<DamageResponse> Responses { get; private set; } = TagBlock<DamageResponse>.Empty;

    /// <summary>The part for a hit that did or did not land on a shield, or null if there is none.</summary>
    public DamageResponse? Find(bool isShielded)
    {
        for (int i = 0; i < Responses.Count; i++)
        {
            DamageResponseType type = Responses[i].ResponseType;
            if (type == DamageResponseType.All || (type == DamageResponseType.Shielded) == isShielded)
            {
                return Responses[i];
            }
        }

        return null;
    }
}

[Tag("collision_damage", 1)]
public sealed class CollisionDamageTag : Tag
{
    [TagField("Whatever does the hitting must be going at least this fast, or nothing is hurt. So nobody is hurt by walking into something parked.", Unit = "m/s", Min = 0, Max = 1_000)]
    public float MinimumVelocity { get; private set; } = 3;

    [TagField("How much speed whoever is hit takes up: at the first of these a hit starts to hurt, and at the second it hurts as much as it can. Something far heavier than them gives them nearly all the speed the two came together at, and something lighter gives them less.", Unit = "m/s", Min = 0, Max = 1_000)]
    public TagBounds ImpactSpeed { get; private set; } = new(4, 14);

    [TagField("How much of the damage is done: this many times it at the first speed, and this many at the second.", Min = 0, Max = 1_000)]
    public TagBounds DamageScale { get; private set; } = new(0.2f, 1);

    [TagField("Multiplies the damage when whoever is hit is on the driver's side. 0 for none.", Min = 0, Max = 10)]
    public float FriendlyScale { get; private set; } = 0.25f;

    [TagField("How hard whoever is hit is thrown, compared with the speed they would take up anyway.", Min = 0, Max = 10)]
    public float PushScale { get; private set; } = 1.1f;

    [TagField("Appears where a hit that hurts lands, which is how it is heard.")]
    public TagReference<EffectTag> Effect { get; private set; }

    /// <summary>How many times the damage a hit at some speed does. 0 below the lowest speed that hurts.</summary>
    public float FindScale(float speed)
    {
        if (speed < ImpactSpeed.Min || speed <= 0)
        {
            return 0;
        }

        float share = ImpactSpeed.Max > ImpactSpeed.Min ? Math.Clamp((speed - ImpactSpeed.Min) / (ImpactSpeed.Max - ImpactSpeed.Min), 0, 1) : 1;
        return DamageScale.Min + (DamageScale.Max - DamageScale.Min) * share;
    }

    public override IEnumerable<(string Field, string Message)> FindWarnings()
    {
        if (ImpactSpeed.Max < ImpactSpeed.Min)
        {
            yield return ("impact_speed", "The second speed is lower than the first, so every hit that hurts at all hurts as much as it can.");
        }
    }
}

[Tag("globals", 1)]
public sealed class GlobalsTag : Tag
{
    private const float Most = 100;

    [TagField("Damage done by actors who are the player's enemies is multiplied by this on easy.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float EasyEnemyDamage { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float NormalEnemyDamage { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float HardEnemyDamage { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float ImpossibleEnemyDamage { get; private set; } = 1;

    [TagField("The most health an enemy actor can have is multiplied by this on easy.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float EasyEnemyVitality { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float NormalEnemyVitality { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float HardEnemyVitality { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float ImpossibleEnemyVitality { get; private set; } = 1;

    [TagField("The most shield an enemy actor can have is multiplied by this on easy.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float EasyEnemyShield { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float NormalEnemyShield { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float HardEnemyShield { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float ImpossibleEnemyShield { get; private set; } = 1;

    [TagField("How fast an enemy actor's shield comes back is multiplied by this on easy.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float EasyEnemyRecharge { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float NormalEnemyRecharge { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float HardEnemyRecharge { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float ImpossibleEnemyRecharge { get; private set; } = 1;

    [TagField("Damage done by actors who are on the player's side is multiplied by this on easy.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float EasyFriendDamage { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float NormalFriendDamage { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float HardFriendDamage { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float ImpossibleFriendDamage { get; private set; } = 1;

    [TagField("The most health a friendly actor can have is multiplied by this on easy.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float EasyFriendVitality { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float NormalFriendVitality { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float HardFriendVitality { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float ImpossibleFriendVitality { get; private set; } = 1;

    [TagField("The most shield a friendly actor can have is multiplied by this on easy.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float EasyFriendShield { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float NormalFriendShield { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float HardFriendShield { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0.01f, Max = Most, Group = "Enemies and friends")]
    public float ImpossibleFriendShield { get; private set; } = 1;

    [TagField("How fast a friendly actor's shield comes back is multiplied by this on easy.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float EasyFriendRecharge { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float NormalFriendRecharge { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float HardFriendRecharge { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "Enemies and friends")]
    public float ImpossibleFriendRecharge { get; private set; } = 1;

    [TagField("How often an enemy actor taps the trigger is multiplied by this on easy.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyRateOfFire { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalRateOfFire { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardRateOfFire { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleRateOfFire { get; private set; } = 1;

    [TagField("How far an enemy actor's shots stray is multiplied by this on easy.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyProjectileError { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalProjectileError { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardProjectileError { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleProjectileError { get; private set; } = 1;

    [TagField("How far to one side of its target an enemy actor's burst starts is multiplied by this on easy. The name is Halo's, which does not say what it scales: this is our reading.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyBurstError { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalBurstError { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardBurstError { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleBurstError { get; private set; } = 1;

    [TagField("How fast a shot that homes can turn is multiplied by this on easy, when it is a player it is after. The name is Halo's.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyGuidanceVsPlayer { get; private set; } = 0.4f;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalGuidanceVsPlayer { get; private set; } = 0.6f;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardGuidanceVsPlayer { get; private set; } = 0.8f;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleGuidanceVsPlayer { get; private set; } = 1;

    [TagField("How long an enemy actor waits before its first burst at someone new is multiplied by this on easy.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyNewTargetDelay { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalNewTargetDelay { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardNewTargetDelay { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleNewTargetDelay { get; private set; } = 1;

    [TagField("How long an enemy actor waits between bursts is multiplied by this on easy.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyBurstSeparation { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalBurstSeparation { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardBurstSeparation { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleBurstSeparation { get; private set; } = 1;

    [TagField("How likely an enemy actor is to fire a charged shot, when its rank lets it, is multiplied by this on easy. The names of this row and the next are Halo's.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyOverchargeChance { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalOverchargeChance { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardOverchargeChance { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleOverchargeChance { get; private set; } = 1;

    [TagField("How long an enemy actor waits after its special fire before it may use it again is multiplied by this on easy.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasySpecialFireDelay { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalSpecialFireDelay { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardSpecialFireDelay { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleSpecialFireDelay { get; private set; } = 1;

    [TagField("This is added to how closely an enemy actor's bursts follow someone who moves, which runs from 0 to 1 on easy.", Min = -1, Max = 1, Group = "How enemies fight")]
    public float EasyTargetTracking { get; private set; }

    [TagField("The same on normal.", Min = -1, Max = 1, Group = "How enemies fight")]
    public float NormalTargetTracking { get; private set; }

    [TagField("The same on hard.", Min = -1, Max = 1, Group = "How enemies fight")]
    public float HardTargetTracking { get; private set; }

    [TagField("The same on impossible.", Min = -1, Max = 1, Group = "How enemies fight")]
    public float ImpossibleTargetTracking { get; private set; }

    [TagField("This is added to how well an enemy actor aims ahead of someone who moves, which runs from 0 to 1 on easy.", Min = -1, Max = 1, Group = "How enemies fight")]
    public float EasyTargetLeading { get; private set; }

    [TagField("The same on normal.", Min = -1, Max = 1, Group = "How enemies fight")]
    public float NormalTargetLeading { get; private set; }

    [TagField("The same on hard.", Min = -1, Max = 1, Group = "How enemies fight")]
    public float HardTargetLeading { get; private set; }

    [TagField("The same on impossible.", Min = -1, Max = 1, Group = "How enemies fight")]
    public float ImpossibleTargetLeading { get; private set; }

    [TagField("This is added to how long an enemy actor waits between one try at a melee and the next, on easy.", Unit = "s", Min = 0, Max = 600, Group = "How enemies fight")]
    public float EasyMeleeDelayBase { get; private set; }

    [TagField("The same on normal.", Unit = "s", Min = 0, Max = 600, Group = "How enemies fight")]
    public float NormalMeleeDelayBase { get; private set; }

    [TagField("The same on hard.", Unit = "s", Min = 0, Max = 600, Group = "How enemies fight")]
    public float HardMeleeDelayBase { get; private set; }

    [TagField("The same on impossible.", Unit = "s", Min = 0, Max = 600, Group = "How enemies fight")]
    public float ImpossibleMeleeDelayBase { get; private set; }

    [TagField("How long an enemy actor's own tag has it wait between one try at a melee and the next is multiplied by this on easy.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyMeleeDelayScale { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalMeleeDelayScale { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardMeleeDelayScale { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleMeleeDelayScale { get; private set; } = 1;

    [TagField("An enemy actor's chance of throwing a grenade is multiplied by this on easy.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyGrenadeChanceScale { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalGrenadeChanceScale { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardGrenadeChanceScale { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleGrenadeChanceScale { get; private set; } = 1;

    [TagField("How long an encounter's enemy actors wait after one of them throws a grenade is multiplied by this on easy.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float EasyGrenadeTimerScale { get; private set; } = 1;

    [TagField("The same on normal.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float NormalGrenadeTimerScale { get; private set; } = 1;

    [TagField("The same on hard.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float HardGrenadeTimerScale { get; private set; } = 1;

    [TagField("The same on impossible.", Min = 0, Max = Most, Group = "How enemies fight")]
    public float ImpossibleGrenadeTimerScale { get; private set; } = 1;

    [TagField("The chance that an actor is placed as the next rank up, where its rank has one: a squad's usual share, on easy. The names of these twelve are Halo's.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float EasyMajorUpgrade { get; private set; }

    [TagField("The same on normal.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float NormalMajorUpgrade { get; private set; }

    [TagField("The same on hard.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float HardMajorUpgrade { get; private set; }

    [TagField("The same on impossible.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float ImpossibleMajorUpgrade { get; private set; }

    [TagField("The chance that an actor is placed as the next rank up, where its rank has one: the share of a squad set to few, on easy. The names of these twelve are Halo's.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float EasyMajorUpgrade1 { get; private set; }

    [TagField("The same on normal.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float NormalMajorUpgrade1 { get; private set; }

    [TagField("The same on hard.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float HardMajorUpgrade1 { get; private set; }

    [TagField("The same on impossible.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float ImpossibleMajorUpgrade1 { get; private set; }

    [TagField("The chance that an actor is placed as the next rank up, where its rank has one: the share of a squad set to many, on easy. The names of these twelve are Halo's.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float EasyMajorUpgrade2 { get; private set; }

    [TagField("The same on normal.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float NormalMajorUpgrade2 { get; private set; }

    [TagField("The same on hard.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float HardMajorUpgrade2 { get; private set; }

    [TagField("The same on impossible.", Min = 0, Max = 1, Group = "How enemies fight")]
    public float ImpossibleMajorUpgrade2 { get; private set; }

    [TagField("How long friends take to forgive a player for each friend that player has killed, on easy.", Unit = "s", Min = 0, Max = 3600, Group = "Betrayal")]
    public float EasyForgivenessTime { get; private set; } = 40;

    [TagField("The same on normal.", Unit = "s", Min = 0, Max = 3600, Group = "Betrayal")]
    public float NormalForgivenessTime { get; private set; } = 60;

    [TagField("The same on hard.", Unit = "s", Min = 0, Max = 3600, Group = "Betrayal")]
    public float HardForgivenessTime { get; private set; } = 150;

    [TagField("The same on impossible.", Unit = "s", Min = 0, Max = 3600, Group = "Betrayal")]
    public float ImpossibleForgivenessTime { get; private set; } = 300;

    [TagField("How many friends a player can kill before the rest turn on them. 0 for never.", Min = 0, Max = 100, Group = "Betrayal")]
    public int BetrayalKills { get; private set; } = 2;

    [TagField("How long a dead body lies before it may be cleared away.", Unit = "s", Min = 0, Max = 36_000, Group = "Bodies")]
    public float BodyGarbageTime { get; private set; } = 30;

    [TagField("A body is only cleared away while every player is further from it than this. 0 for however near they are.", Unit = "m", Min = 0, Max = 10_000, Group = "Bodies")]
    public float BodyGarbageDistance { get; private set; } = 20;

    [TagField("How far above someone's feet the top of a crate is that they pull themselves up onto as a crate of middling height: at least the first, and less than the second. Halo 2 keeps such a range for each class of height.", Unit = "m", Min = 0, Max = 100, Group = "Climbing")]
    public TagBounds HoistCrouch { get; private set; } = new(0.9f, 1.5f);

    [TagField("The same, for a tall crate.", Unit = "m", Min = 0, Max = 100, Group = "Climbing")]
    public TagBounds HoistStand { get; private set; } = new(1.5f, 2.4f);

    [TagField("How fast a controller's stick turns the view to either side at full tilt. Halo keeps these five in its globals too.", Unit = "°/s", Min = 0, Max = 1_000, Group = "Controller")]
    public float LookYawRate { get; private set; } = 140;

    [TagField("And up or down.", Unit = "°/s", Min = 0, Max = 1_000, Group = "Controller")]
    public float LookPitchRate { get; private set; } = 70;

    [TagField("Held at full tilt to one side, the stick turns the view faster and faster, up to this many times as fast.", Min = 1, Max = 10, Group = "Controller")]
    public float LookAccelerationScale { get; private set; } = 2.5f;

    [TagField("How long it takes to get that fast.", Unit = "s", Min = 0, Max = 10, Group = "Controller")]
    public float LookAccelerationTime { get; private set; } = 1;

    [TagField("The same for looking up and down, which speeds up by itself, as in Halo 2. 1 for not at all, as in Halo: Combat Evolved.", Min = 1, Max = 10, Group = "Controller")]
    public float LookPitchAccelerationScale { get; private set; } = 2.5f;

    [TagField("How long that takes.", Unit = "s", Min = 0, Max = 10, Group = "Controller")]
    public float LookPitchAccelerationTime { get; private set; } = 1;

    [TagField("How far over one way the stick has to be, from 0 to 1, to count as full tilt.", Min = 0, Max = 1, Group = "Controller")]
    public float LookPegThreshold { get; private set; } = 0.95f;

    [TagField("How much of its full turning speed the stick gives as it is pushed over, as Halo keeps it: evenly spaced samples from the stick at rest to full tilt, joined by straight lines. With fewer than two, it is as much as the stick is over.", MaxCount = MaxLookSamples, Group = "Controller")]
    public TagBlock<LookSample> LookFunction { get; private set; } = TagBlock<LookSample>.Empty;

    /// <summary>The most samples a look function has.</summary>
    public const int MaxLookSamples = 16;

    /// <summary>
    /// How much of its full turning speed a stick gives when it is so far over, from 0 to 1, by the look
    /// function: most of the stick's travel is for fine aim, and the last of it for turning round.
    /// </summary>
    public float FindLook(float tilt)
    {
        float over = Math.Clamp(MathF.Abs(tilt), 0, 1);
        if (LookFunction.Count < 2)
        {
            return over * MathF.Sign(tilt);
        }

        float place = over * (LookFunction.Count - 1);
        int before = Math.Min((int)place, LookFunction.Count - 2);
        float between = LookFunction[before].Value + (LookFunction[before + 1].Value - LookFunction[before].Value) * (place - before);
        return between * MathF.Sign(tilt);
    }

    [TagField("With a controller, how much a target near the crosshair slows the stick's turning, at most. 0 for not at all. The names of these two are Halo's.", Min = 0, Max = 1, Group = "Controller")]
    public float MagnetismFriction { get; private set; } = 0.5f;

    [TagField("And how much of that target's movement across the view the view follows by itself, at most.", Min = 0, Max = 1, Group = "Controller")]
    public float MagnetismAdhesion { get; private set; } = 0.6f;

    [TagField("A fall onto the ground from the first of these heights starts to hurt, and from the second hurts as much as it can. 0 and 0 for falls that never hurt.", Unit = "m", Min = 0, Max = 10_000, Group = "Falling")]
    public TagBounds HarmfulFallingDistance { get; private set; }

    [TagField("Done to whoever lands that hard: its lower bound at the first height, its upper at the second.", Group = "Falling")]
    public TagReference<DamageEffectTag> FallingDamage { get; private set; }

    [TagField("Anyone falling as fast as a fall from this height takes the damage below every tick, so they die in the air. 0 for never.", Unit = "m", Min = 0, Max = 100_000, Group = "Falling")]
    public float MaximumFallingDistance { get; private set; }

    [TagField("Done every tick to whoever is falling that fast.", Group = "Falling")]
    public TagReference<DamageEffectTag> DistanceDamage { get; private set; }

    [TagField("Done to whoever a vehicle or a loose object runs into, as in Halo. How much of it depends on how hard they are hit, which the collision damage below says. With none, being run into never hurts.", Group = "Collisions")]
    public TagReference<DamageEffectTag> VehicleKilledUnitDamage { get; private set; }

    [TagField("Done to a vehicle that runs into another, and to the other, by how hard. With none, vehicles do not hurt each other.", Group = "Collisions")]
    public TagReference<DamageEffectTag> VehicleCollisionDamage { get; private set; }

    [TagField("Done to a vehicle that runs into a wall or anything else that does not move, by how hard. With none, that never hurts.", Group = "Collisions")]
    public TagReference<DamageEffectTag> VehicleEnvironmentCollisionDamage { get; private set; }

    [TagField("How hard a hit has to be to hurt, and how much. A vehicle or a crate can name its own. With none, being run into never hurts.", Group = "Collisions")]
    public TagReference<CollisionDamageTag> CollisionDamage { get; private set; }

    [TagField("Appears where a melee lands on something.", Group = "Materials")]
    public TagReference<EffectTag> MeleeHitEffect { get; private set; }

    [TagField("What is different about some materials, as in Halo's globals. One entry for each that needs one.", MaxCount = 32, Group = "Materials")]
    public TagBlock<GlobalsMaterial> Materials { get; private set; } = TagBlock<GlobalsMaterial>.Empty;

    /// <summary>What is different about a material, or null if the globals say nothing of it.</summary>
    public GlobalsMaterial? FindMaterial(MaterialType material)
    {
        for (int i = 0; i < Materials.Count; i++)
        {
            if (Materials[i].Material == material)
            {
                return Materials[i];
            }
        }

        return null;
    }

    /// <summary>What appears where a melee lands on a material: its own effect if the globals name one, and the usual one if not.</summary>
    public TagSlot? FindMeleeHitEffect(MaterialType material)
    {
        for (int i = 0; i < Materials.Count; i++)
        {
            if (Materials[i].Material == material && Materials[i].MeleeHitEffect.Slot is TagSlot effect)
            {
                return effect;
            }
        }

        return MeleeHitEffect.Slot;
    }

    [TagField("Played once to a player whose shield is hit. These five are the warning sounds Halo's player has. None of them comes from a place.", Group = "Shield and health sounds")]
    public TagReference<SoundTag> ShieldHitSound { get; private set; }

    [TagField("Goes round while their shield is coming back.", Group = "Shield and health sounds")]
    public TagReference<SoundTag> ShieldChargingSound { get; private set; }

    [TagField("Goes round while their shield is below a quarter, and not gone.", Group = "Shield and health sounds")]
    public TagReference<SoundTag> ShieldLowSound { get; private set; }

    [TagField("Goes round while their shield is gone.", Group = "Shield and health sounds")]
    public TagReference<SoundTag> ShieldEmptySound { get; private set; }

    [TagField("Goes round while their health is below a quarter.", Group = "Shield and health sounds")]
    public TagReference<SoundTag> HealthLowSound { get; private set; }

    [TagField("Someone fully stunned moves this much slower: 1 stops them. Halo's stun penalties.", Min = 0, Max = 1, Group = "Stun")]
    public float StunMovementPenalty { get; private set; } = 0.7f;

    [TagField("And an actor fully stunned turns this much slower. A player's aim is their own.", Min = 0, Max = 1, Group = "Stun")]
    public float StunTurningPenalty { get; private set; } = 0.7f;

    [TagField("And jumps this much less high.", Min = 0, Max = 1, Group = "Stun")]
    public float StunJumpingPenalty { get; private set; } = 0.7f;

    [TagField("Nobody stays stunned longer than this, however often they are hit.", Unit = "s", Min = 0, Max = 30, Group = "Stun")]
    public float MaximumStunTime { get; private set; } = 1.2f;

    [TagField("A breakable piece of a level breaks when one hit does it at least this much damage. It never cracks first, as in Halo.", Min = 0, Max = 100_000, Group = "Glass")]
    public float BreakableSurfaceVitality { get; private set; } = 8;

    [TagField("Appears in the middle of a piece that breaks.", Group = "Glass")]
    public TagReference<EffectTag> BreakableSurfaceEffect { get; private set; }

    [TagField("What the player sees and feels when hit by a damage effect that names no response of its own.", Group = "Damage responses")]
    public TagReference<DamageResponseTag> DefaultDamageResponse { get; private set; }

    [TagField("The same when it was a friend who hit them, whatever the damage effect names, as in Halo: Reach. With none, a friend's hit is like any other.", Group = "Damage responses")]
    public TagReference<DamageResponseTag> FriendlyFireDamageResponse { get; private set; }

    [TagField("How far the motion tracker reaches, measured along the ground.", Unit = "m", Min = 1, Max = 1_000, Group = "Motion sensor and navpoints")]
    public float MotionSensorRange { get; private set; } = 25;

    [TagField("Anyone moving at least this fast shows on the motion tracker. Firing and throwing show at any speed.", Unit = "m/s", Min = 0, Max = 100, Group = "Motion sensor and navpoints")]
    public float MotionSensorSpeed { get; private set; } = 1.5f;

    [TagField("Kinds of marker that scripts can point the player to a place with, besides the one called default that is always there.", MaxCount = 16, Group = "Motion sensor and navpoints")]
    public TagBlock<NavpointType> Navpoints { get; private set; } = TagBlock<NavpointType>.Empty;

    public override IEnumerable<(string Field, string Message)> FindProblems()
    {
        for (int i = 0; i < Navpoints.Count; i++)
        {
            string name = Navpoints[i].Name;
            if (name == NavpointType.Default || name.Length == 0 || name.Any(letter => letter is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '_')))
            {
                yield return ($"navpoints[{i}].name", name == NavpointType.Default
                    ? "The marker called default is always there. Give this one another name."
                    : "Use lower case letters, digits and underscores.");
            }
            else if (Navpoints.Take(i).Any(other => other.Name == name))
            {
                yield return ($"navpoints[{i}].name", $"Another marker is already called '{name}'.");
            }
        }
    }

    /// <param name="isFriend">True for an actor on the player's side, false for one of the player's enemies.</param>
    public float FindDamage(Difficulty difficulty, bool isFriend) => isFriend
        ? Pick(difficulty, EasyFriendDamage, NormalFriendDamage, HardFriendDamage, ImpossibleFriendDamage)
        : Pick(difficulty, EasyEnemyDamage, NormalEnemyDamage, HardEnemyDamage, ImpossibleEnemyDamage);

    /// <inheritdoc cref="FindDamage"/>
    public float FindVitality(Difficulty difficulty, bool isFriend) => isFriend
        ? Pick(difficulty, EasyFriendVitality, NormalFriendVitality, HardFriendVitality, ImpossibleFriendVitality)
        : Pick(difficulty, EasyEnemyVitality, NormalEnemyVitality, HardEnemyVitality, ImpossibleEnemyVitality);

    /// <inheritdoc cref="FindDamage"/>
    public float FindShield(Difficulty difficulty, bool isFriend) => isFriend
        ? Pick(difficulty, EasyFriendShield, NormalFriendShield, HardFriendShield, ImpossibleFriendShield)
        : Pick(difficulty, EasyEnemyShield, NormalEnemyShield, HardEnemyShield, ImpossibleEnemyShield);

    /// <inheritdoc cref="FindDamage"/>
    public float FindRecharge(Difficulty difficulty, bool isFriend) => isFriend
        ? Pick(difficulty, EasyFriendRecharge, NormalFriendRecharge, HardFriendRecharge, ImpossibleFriendRecharge)
        : Pick(difficulty, EasyEnemyRecharge, NormalEnemyRecharge, HardEnemyRecharge, ImpossibleEnemyRecharge);

    public float FindRateOfFire(Difficulty difficulty) =>
        Pick(difficulty, EasyRateOfFire, NormalRateOfFire, HardRateOfFire, ImpossibleRateOfFire);

    public float FindProjectileError(Difficulty difficulty) =>
        Pick(difficulty, EasyProjectileError, NormalProjectileError, HardProjectileError, ImpossibleProjectileError);

    public float FindNewTargetDelay(Difficulty difficulty) =>
        Pick(difficulty, EasyNewTargetDelay, NormalNewTargetDelay, HardNewTargetDelay, ImpossibleNewTargetDelay);

    public float FindBurstError(Difficulty difficulty) =>
        Pick(difficulty, EasyBurstError, NormalBurstError, HardBurstError, ImpossibleBurstError);

    public float FindGuidanceVsPlayer(Difficulty difficulty) =>
        Pick(difficulty, EasyGuidanceVsPlayer, NormalGuidanceVsPlayer, HardGuidanceVsPlayer, ImpossibleGuidanceVsPlayer);

    public float FindOverchargeChance(Difficulty difficulty) =>
        Pick(difficulty, EasyOverchargeChance, NormalOverchargeChance, HardOverchargeChance, ImpossibleOverchargeChance);

    public float FindSpecialFireDelay(Difficulty difficulty) =>
        Pick(difficulty, EasySpecialFireDelay, NormalSpecialFireDelay, HardSpecialFireDelay, ImpossibleSpecialFireDelay);

    public float FindBurstSeparation(Difficulty difficulty) =>
        Pick(difficulty, EasyBurstSeparation, NormalBurstSeparation, HardBurstSeparation, ImpossibleBurstSeparation);

    public float FindTargetTracking(Difficulty difficulty) =>
        Pick(difficulty, EasyTargetTracking, NormalTargetTracking, HardTargetTracking, ImpossibleTargetTracking);

    public float FindTargetLeading(Difficulty difficulty) =>
        Pick(difficulty, EasyTargetLeading, NormalTargetLeading, HardTargetLeading, ImpossibleTargetLeading);

    /// <summary>How long an enemy actor waits between melees, given how long its own tag says, in seconds. Halo names the two rows and no more, so how they combine is ours.</summary>
    public float FindMeleeDelay(Difficulty difficulty, float delay) =>
        Pick(difficulty, EasyMeleeDelayBase, NormalMeleeDelayBase, HardMeleeDelayBase, ImpossibleMeleeDelayBase)
        + delay * Pick(difficulty, EasyMeleeDelayScale, NormalMeleeDelayScale, HardMeleeDelayScale, ImpossibleMeleeDelayScale);

    public float FindGrenadeChanceScale(Difficulty difficulty) =>
        Pick(difficulty, EasyGrenadeChanceScale, NormalGrenadeChanceScale, HardGrenadeChanceScale, ImpossibleGrenadeChanceScale);

    /// <summary>The chance that an actor of a squad is placed as the next rank up.</summary>
    public float FindMajorUpgrade(Difficulty difficulty, MajorUpgrade setting) => setting switch
    {
        MajorUpgrade.None => 0,
        MajorUpgrade.All => 1,
        MajorUpgrade.Few => Pick(difficulty, EasyMajorUpgrade1, NormalMajorUpgrade1, HardMajorUpgrade1, ImpossibleMajorUpgrade1),
        MajorUpgrade.Many => Pick(difficulty, EasyMajorUpgrade2, NormalMajorUpgrade2, HardMajorUpgrade2, ImpossibleMajorUpgrade2),
        _ => Pick(difficulty, EasyMajorUpgrade, NormalMajorUpgrade, HardMajorUpgrade, ImpossibleMajorUpgrade),
    };

    public float FindGrenadeTimerScale(Difficulty difficulty) =>
        Pick(difficulty, EasyGrenadeTimerScale, NormalGrenadeTimerScale, HardGrenadeTimerScale, ImpossibleGrenadeTimerScale);

    /// <summary>How long friends take to forgive a player for each friend killed, in seconds.</summary>
    public float FindForgivenessTime(Difficulty difficulty) =>
        Pick(difficulty, EasyForgivenessTime, NormalForgivenessTime, HardForgivenessTime, ImpossibleForgivenessTime);

    private static float Pick(Difficulty difficulty, float easy, float normal, float hard, float impossible) => difficulty switch
    {
        Difficulty.Easy => easy,
        Difficulty.Hard => hard,
        Difficulty.Impossible => impossible,
        _ => normal,
    };
}

/// <summary>A kind of marker that points the player to a place, as Halo's waypoint arrows do.</summary>
/// <summary>One sample of the globals' look function: how much of its full turning speed a stick gives at one place along its travel.</summary>
public sealed class LookSample : TagStruct
{
    [TagField("From 0 for none to 1 for all of it.", Min = 0, Max = 1)]
    public float Value { get; private set; }
}

public sealed class NavpointType : TagStruct
{
    /// <summary>The marker every level has, whatever its globals say.</summary>
    public const string Default = "default";

    [TagField("What scripts call it.")]
    public string Name { get; private set; } = "";

    [TagField("The color it is drawn in.")]
    public TagColor Color { get; private set; } = new(1, 0.75f, 0.2f);
}
