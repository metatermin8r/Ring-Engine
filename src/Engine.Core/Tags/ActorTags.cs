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

/// <summary>
/// How a kind of character thinks: what it notices, how quickly, and how long it
/// keeps looking. Its body is a biped, and its rank is an actor variant.
/// </summary>
[Tag("actor", 1)]
public sealed class ActorTag : Tag
{
    [TagField("The furthest it can see.", Unit = "m", Min = 0, Max = 1_000)]
    public float MaxVisionDistance { get; private set; } = 35;

    [TagField("Straight ahead, it sees the whole way and notices things quickest. Measured from side to side.", Unit = "°", Min = 0, Max = 360)]
    public float CentralVisionAngle { get; private set; } = 80;

    [TagField("Out to here it sees less and less far, and takes twice as long to notice things.", Unit = "°", Min = 0, Max = 360)]
    public float MaxVisionAngle { get; private set; } = 130;

    [TagField("What it can see out of the corner of its eye.", Unit = "°", Min = 0, Max = 360)]
    public float PeripheralVisionAngle { get; private set; } = 200;

    [TagField("How far it can see out of the corner of its eye.", Unit = "m", Min = 0, Max = 1_000)]
    public float PeripheralDistance { get; private set; } = 5;

    [TagField("How far away it can hear a loud noise, such as a rifle. Quieter ones have to be closer.", Unit = "m", Min = 0, Max = 1_000)]
    public float HearingDistance { get; private set; } = 40;

    [TagField("The chance of noticing a shot that flies past, and where it came from.", Min = 0, Max = 1)]
    public float NoticeProjectileChance { get; private set; } = 0.8f;

    [TagField("How long an enemy must be in view to be noticed during a fight.", Unit = "s", Min = 0, Max = 60)]
    public float CombatPerceptionTime { get; private set; } = 0.1f;

    [TagField("The same, when it knows that something is going on.", Unit = "s", Min = 0, Max = 60)]
    public float GuardPerceptionTime { get; private set; } = 0.4f;

    [TagField("The same, when it suspects nothing.", Unit = "s", Min = 0, Max = 60)]
    public float NonCombatPerceptionTime { get; private set; } = 1;

    [TagField("An enemy first noticed this close startles it.", Unit = "m", Min = 0, Max = 100)]
    public float SurpriseDistance { get; private set; } = 4;

    [TagField("How long it watches the place where it lost an enemy before going to look.", Unit = "s", Min = 0, Max = 600)]
    public TagBounds UncoverDelayTime { get; private set; } = new(1, 2.5f);

    [TagField("How long it searches before giving up.", Unit = "s", Min = 0, Max = 600)]
    public TagBounds TargetSearchTime { get; private set; } = new(15, 25);

    [TagField("How long it looks around at each place it searches.", Unit = "s", Min = 0, Max = 600)]
    public TagBounds PursuitPositionTime { get; private set; } = new(1.5f, 3);

    [TagField("How often it turns to look another way when it suspects nothing.", Unit = "s", Min = 0, Max = 600)]
    public TagBounds NonCombatIdleFacing { get; private set; } = new(4, 9);

    [TagField("The same, once it knows that something is going on.", Unit = "s", Min = 0, Max = 600)]
    public TagBounds GuardIdleFacing { get; private set; } = new(1.5f, 4);

    [TagField("How far it turns either way while standing around.", Unit = "°", Min = 0, Max = 180)]
    public float IdleFacingRange { get; private set; } = 40;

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
    [TagField("How it thinks.")]
    public TagReference<ActorTag> ActorDefinition { get; private set; }

    [TagField("Its body, with the weapons and health that come with it.")]
    public TagReference<BipedTag> Unit { get; private set; }

    [TagField("Sees this far instead of what its actor says. 0 for no change.", Unit = "m", Min = 0, Max = 1_000)]
    public float ModifiedVisionRange { get; private set; }

    [TagField("How long it freezes when it is startled.", Unit = "s", Min = 0, Max = 60)]
    public float SurpriseDelayTime { get; private set; } = 0.6f;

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
