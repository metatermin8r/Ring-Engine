using System.Numerics;

namespace Engine.Core.Tags;

public enum ObjectShape
{
    Box,
    Sphere,
    Capsule,
}

[Flags]
public enum SceneryFlags
{
    None = 0,
    NoCollision = 1 << 0,
    NoShadow = 1 << 1,
}

/// <summary>Something that is part of the level and never moves.</summary>
[Tag("scenery", 1)]
public sealed class SceneryTag : Tag, IAppearance
{
    [TagField("What it looks like. With no model, it is drawn as its simple shape.")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("What it is made of, which picks the footsteps on it, the mark a shot leaves and what a melee sounds like.")]
    public MaterialType MaterialType { get; private set; } = MaterialType.Stone;

    [TagField("The simple shape used for collision.")]
    public ObjectShape Shape { get; private set; }

    [TagField("Width, height and depth.", Unit = "m", Min = 0.01f, Max = 1_000)]
    public Vector3 Size { get; private set; } = Vector3.One;

    [TagField("The color it is drawn in. Not used with a model.")]
    public TagColor Color { get; private set; } = new(0.6f, 0.6f, 0.6f);

    [TagField("Things to turn off.")]
    public SceneryFlags Flags { get; private set; }

    [TagField("Lights fixed to it, which is what makes a lamp.", MaxCount = 8)]
    public TagBlock<ObjectAttachment> Attachments { get; private set; } = TagBlock<ObjectAttachment>.Empty;

    public bool IsSolid => (Flags & SceneryFlags.NoCollision) == 0;
}

/// <summary>
/// How big something is to whoever has to get past it on foot, from smallest to
/// biggest. The idea and the names are Halo 2's, where every object has one and
/// every character says which sizes it ignores, knocks aside and jumps.
/// </summary>
public enum AiSize
{
    /// <summary>On an object: medium. On a character's rule: no size at all.</summary>
    Default,
    Tiny,
    Small,
    Medium,
    Large,
    Huge,
    /// <summary>Never ignored, knocked aside or jumped, whatever a character's rules say.</summary>
    Immobile,
}

/// <summary>Comparing one <see cref="AiSize"/> with another.</summary>
public static class AiSizes
{
    /// <summary>The size an object counts as: its own, or medium if it does not say.</summary>
    public static AiSize Of(AiSize size) => size == AiSize.Default ? AiSize.Medium : size;

    /// <summary>True if an object is no bigger than the size a character's rule names. A rule that names none covers nothing.</summary>
    public static bool IsAtMost(AiSize size, AiSize rule) =>
        rule != AiSize.Default && size != AiSize.Immobile && Of(size) <= rule;

    /// <summary>True for a biped too big to count when a level's walkable area is sized: large and up.</summary>
    public static bool IsBig(AiSize size) => Of(size) >= AiSize.Large;
}

/// <summary>A loose object that can be moved around.</summary>
[Tag("crate", 1)]
public sealed class CrateTag : Tag, IAppearance
{
    [TagField("What it looks like. With no model, it is drawn as its simple shape.", Group = "Looks")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("What it is made of, which picks the footsteps on it, the mark a shot leaves and what a melee sounds like.", Group = "Looks")]
    public MaterialType MaterialType { get; private set; } = MaterialType.Stone;

    [TagField("The simple shape used for collision.", Group = "Weight and size")]
    public ObjectShape Shape { get; private set; }

    [TagField("Width, height and depth.", Unit = "m", Min = 0.01f, Max = 100, Group = "Weight and size")]
    public Vector3 Size { get; private set; } = Vector3.One;

    [TagField("The color it is drawn in. Not used with a model.", Group = "Looks")]
    public TagColor Color { get; private set; } = new(0.6f, 0.6f, 0.6f);

    [TagField("How heavy it is.", Unit = "kg", Min = 0.01f, Max = 100_000, Group = "Weight and size")]
    public float Mass { get; private set; } = 50;

    [TagField("How big it is to anyone on foot who finds it in their way. Their actor says which sizes they ignore, knock aside and jump. The name is Halo 2's.", Group = "Weight and size")]
    public AiSize AiSize { get; private set; }

    [TagField("How much damage destroys it. 0 for one that cannot be destroyed.", Min = 0, Max = 1_000_000, Group = "Breaking")]
    public float Health { get; private set; }

    [TagField("Made where it was when it is destroyed.", Group = "Breaking")]
    public TagReference<EffectTag> DestroyedEffect { get; private set; }

    [TagField("A crate it leaves pieces of when it is destroyed, thrown outwards from where it was. With none, it leaves nothing.", Group = "Breaking")]
    public TagReference<CrateTag> Debris { get; private set; }

    [TagField("How many of those pieces it leaves.", Min = 0, Max = MaxDebris, Group = "Breaking")]
    public int DebrisCount { get; private set; }

    /// <summary>The most pieces one crate can leave.</summary>
    public const int MaxDebris = 8;

    [TagField("Whether it hurts whoever it runs into when it is thrown or shoved fast enough.", Group = "Hitting things")]
    public bool CausesCollisionDamage { get; private set; } = true;

    [TagField("How hard it has to hit someone to hurt them, and how much. With none, the one the globals name.", Group = "Hitting things")]
    public TagReference<CollisionDamageTag> CollisionDamage { get; private set; }
}

/// <summary>Physics values for a whole level.</summary>
[Tag("physics_settings", 1)]
public sealed class PhysicsSettingsTag : Tag
{
    [TagField("How fast things speed up as they fall.", Unit = "m/s²", Min = 0, Max = 100)]
    public float Gravity { get; private set; } = 9.81f;

    [TagField("How much surfaces grip. 0 is ice.", Min = 0, Max = 2)]
    public float Friction { get; private set; } = 0.5f;

    [TagField("How much speed is kept after a bounce. 0 is none, 1 is all of it.", Min = 0, Max = 1)]
    public float Bounciness { get; private set; } = 0.1f;

    [TagField("Nothing can move faster than this.", Unit = "m/s", Min = 1, Max = 2_000)]
    public float MaxSpeed { get; private set; } = 500;

    [TagField("Passes made to settle contacts each tick. More is steadier but slower.", Min = 2, Max = 50)]
    public int SolverSteps { get; private set; } = 10;
}
