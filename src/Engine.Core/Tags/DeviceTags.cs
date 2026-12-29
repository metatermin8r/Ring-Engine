using System.Numerics;

namespace Engine.Core.Tags;

/// <summary>What a machine is for. The names are Halo's. Platforms and gears come later.</summary>
public enum MachineType
{
    /// <summary>It can open by itself when someone comes near, and close again.</summary>
    Door,

    /// <summary>
    /// It travels from where it is placed to somewhere else and back, and is solid all the way: a lift,
    /// or a moving floor. Its position is how far along it is.
    /// </summary>
    Platform,
}

/// <summary>What a player's use of a machine does, as Halo's controls have it. None for one a player cannot use.</summary>
public enum ControlType
{
    None,
    /// <summary>Each use sends it to the other end: open if it is shut, shut if it is open.</summary>
    ToggleSwitch,
    /// <summary>A use opens it.</summary>
    OnButton,
    /// <summary>A use shuts it.</summary>
    OffButton,
    /// <summary>A use sends it to its call value.</summary>
    CallButton,
}

/// <summary>What a platform does when something is caught in its way. The names are Halo 2's.</summary>
public enum CollisionResponse
{
    /// <summary>It holds still, hurting whoever is caught each tick, and carries on once the way is clear.</summary>
    PauseUntilCrushed,

    /// <summary>It stops and heads back for the end it came from.</summary>
    ReverseDirections,
}

/// <summary>What pathfinding makes of a machine, and whether it carries riders. The names are Halo's.</summary>
[Flags]
public enum MachineFlags
{
    None = 0,

    /// <summary>Nobody plans a way through it. Without this, pathfinding takes no notice of it, which suits a door that opens for whoever comes.</summary>
    PathfindingObstacle = 1 << 0,

    /// <summary>With the one above: it is only in the way while it is shut.</summary>
    ButNotWhenOpen = 1 << 1,

    /// <summary>
    /// A platform with this carries whoever and whatever stands on it, as Halo 2's early movers do.
    /// Without it the platform moves out from under them.
    /// </summary>
    EarlyMover = 1 << 2,

    /// <summary>
    /// With the one above: a platform big enough to fight on, such as a walking machine. Whoever stands on it
    /// fights from the firing positions placed on it and walks straight between them, as on the floor of a vehicle
    /// that carries people. Nobody takes it as a lift. Halo 2 does this with sectors that move with a machine.
    /// </summary>
    Deck = 1 << 3,

    /// <summary>It casts no shadow. Halo has the same flag on every object.</summary>
    NoShadow = 1 << 4,
}

/// <summary>One more box that a platform is solid as, fixed to it. A vehicle's boxes are the same idea.</summary>
public sealed class MachineCollisionBox : TagStruct
{
    [TagField("What to call it, such as front left leg.")]
    public string Name { get; private set; } = "";

    [TagField("Where its middle is, from the middle of the machine: to the right, up and back.", Unit = "m", Min = -1_000, Max = 1_000)]
    public Vector3 Position { get; private set; }

    [TagField("Its width, height and depth.", Unit = "m", Min = 0.01f, Max = 100)]
    public Vector3 Size { get; private set; } = Vector3.One;

    [TagField("How much damage it takes before it gives way, and the machine buckles. 0 for one that cannot be hurt.", Min = 0, Max = 1_000_000)]
    public float Health { get; private set; }
}

/// <summary>
/// Something in a level that opens and closes: a door, for now. Halo calls these
/// devices. It has a position, from 0 for shut to 1 for open, and its clip is not
/// played but looked up by that position.
/// </summary>
[Tag("device_machine", 1)]
public sealed class DeviceMachineTag : Tag, IAppearance
{
    [TagField("What it looks like. With no model, it is drawn as its simple shape while it is shut.", Group = "Looks and size")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("What it is made of, which picks the footsteps on it, the mark a shot leaves and what a melee sounds like.", Group = "Looks and size")]
    public MaterialType MaterialType { get; private set; } = MaterialType.ThickMetal;

    [TagField("The simple shape that blocks the way while it is shut.", Group = "Looks and size")]
    public ObjectShape Shape { get; private set; }

    [TagField("Width, height and depth of that shape.", Unit = "m", Min = 0.01f, Max = 1_000, Group = "Looks and size")]
    public Vector3 Size { get; private set; } = new(2.4f, 2.6f, 0.2f);

    [TagField("The color it is drawn in. Not used with a model.", Group = "Looks and size")]
    public TagColor Color { get; private set; } = new(0.45f, 0.5f, 0.56f);

    [TagField("Its clips. The one named device position is looked up by how open it is: its first frame is shut and its last is open.", Group = "Looks and size")]
    public TagReference<AnimationGraphTag> AnimationGraph { get; private set; }

    [TagField("What kind of machine it is.", Group = "What it does")]
    public MachineType MachineType { get; private set; }

    [TagField("For a platform: how far it has gone when it is fully open, in its own directions: to the right, up and back. Not used if its device position clip moves its first bone: then it follows that. For a door with no clips: how far it is drawn slid out of the way when it is open.", Unit = "m", Min = -1_000, Max = 1_000, Group = "What it does")]
    public Vector3 Travel { get; private set; }

    [TagField("For a platform: what it does when someone is caught in its way.", Group = "What it does")]
    public CollisionResponse CollisionResponse { get; private set; }

    [TagField("Done every tick to whoever a platform that pauses has caught. With none, it only waits for them to get out.", Group = "What it does")]
    public TagReference<DamageEffectTag> CrushDamage { get; private set; }

    [TagField("What pathfinding makes of it, and whether it carries riders. A door that may stay shut should be an obstacle, but not when open.", Group = "What it does")]
    public MachineFlags MachineFlags { get; private set; }

    [TagField("Lights fixed to it. They are lit while it has power, which is how a script or a switch turns a light on and off.", MaxCount = 8, Group = "Looks and size")]
    public TagBlock<ObjectAttachment> Attachments { get; private set; } = TagBlock<ObjectAttachment>.Empty;

    [TagField("What a player's use of it does. With anything but none, a player standing by it is offered it, which is what makes a machine a switch.", Group = "Switch")]
    public ControlType ControlType { get; private set; }

    [TagField("Where a call button sends it, from 0 to 1.", Min = 0, Max = 1, Group = "Switch")]
    public float CallValue { get; private set; } = 1;

    [TagField("How long it takes to go from shut to open, or back.", Unit = "s", Min = 0, Max = 600, Group = "Moving")]
    public float PositionTransitionTime { get; private set; } = 1;

    [TagField("How much of that it spends getting up to speed, and as much again slowing down.", Unit = "s", Min = 0, Max = 300, Group = "Moving")]
    public float PositionAccelerationTime { get; private set; } = 0.25f;

    [TagField("More boxes a platform is solid as, besides its own size: each fixed to it, going where it goes and turning as it turns. For the legs of a walking machine. Nobody fights from them as from its deck.", MaxCount = MaxCollisionBoxes, Group = "Looks and size")]
    public TagBlock<MachineCollisionBox> CollisionBoxes { get; private set; } = TagBlock<MachineCollisionBox>.Empty;

    [TagField("How far it sinks when one of its legs gives way, as Halo 3's Scarab kneels. 0 for a machine that never buckles.", Unit = "m", Min = 0, Max = 100, Group = "Buckling")]
    public float BuckleDepth { get; private set; }

    [TagField("How long it takes to sink that far.", Unit = "s", Min = 0, Max = 600, Group = "Buckling")]
    public float BuckleLowerTime { get; private set; } = 1.5f;

    [TagField("How long it stays down.", Unit = "s", Min = 0, Max = 3_600, Group = "Buckling")]
    public float BucklePauseTime { get; private set; } = 10;

    [TagField("How long it stays down on easy, as Halo 3's giant has a pause for each difficulty. 0 for the same as above.", Unit = "s", Min = 0, Max = 3_600, Group = "Buckling")]
    public float EasyBucklePauseTime { get; private set; }

    [TagField("The same on hard.", Unit = "s", Min = 0, Max = 3_600, Group = "Buckling")]
    public float HardBucklePauseTime { get; private set; }

    [TagField("The same on impossible.", Unit = "s", Min = 0, Max = 3_600, Group = "Buckling")]
    public float ImpossibleBucklePauseTime { get; private set; }

    [TagField("How long it takes to get back up. Its legs are whole again once it has.", Unit = "s", Min = 0, Max = 600, Group = "Buckling")]
    public float BuckleRaiseTime { get; private set; } = 3;

    [TagField("Appears at the leg that gave way.", Group = "Buckling")]
    public TagReference<EffectTag> BuckleEffect { get; private set; }

    /// <summary>How long it stays down once it has buckled, for how hard the game is.</summary>
    public float FindBucklePause(Difficulty difficulty)
    {
        float own = difficulty switch
        {
            Difficulty.Easy => EasyBucklePauseTime,
            Difficulty.Hard => HardBucklePauseTime,
            Difficulty.Impossible => ImpossibleBucklePauseTime,
            _ => 0,
        };
        return own > 0 ? own : BucklePauseTime;
    }

    /// <summary>The most boxes a platform can be solid as, besides its own.</summary>
    public const int MaxCollisionBoxes = 16;

    [TagField("How near a biped must come for a door to open by itself. 0 uses its size.", Unit = "m", Min = 0, Max = 1_000, Group = "Moving")]
    public float AutomaticActivationRadius { get; private set; }

    [TagField("How long a door stays fully open before it starts to close.", Unit = "s", Min = 0, Max = 600, Group = "Moving")]
    public float DoorOpenTime { get; private set; } = 2;

    [TagField("How long a platform stays fully open before it heads back by itself. 0 for never.", Unit = "s", Min = 0, Max = 600, Group = "Moving")]
    public float ReturnTime { get; private set; }

    [TagField("Appears as it starts to open.", Group = "Effects")]
    public TagReference<EffectTag> Open { get; private set; }

    [TagField("Appears as it starts to close.", Group = "Effects")]
    public TagReference<EffectTag> Close { get; private set; }

    [TagField("Appears when it has finished opening.", Group = "Effects")]
    public TagReference<EffectTag> Opened { get; private set; }

    [TagField("Appears when it has finished closing.", Group = "Effects")]
    public TagReference<EffectTag> Closed { get; private set; }

    /// <summary>How near a biped must come for a door to open by itself.</summary>
    public float ActivationRadius => AutomaticActivationRadius > 0 ? AutomaticActivationRadius : Size.Length() / 2;
}
