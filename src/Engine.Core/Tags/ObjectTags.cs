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

    [TagField("The simple shape used for collision.")]
    public ObjectShape Shape { get; private set; }

    [TagField("Width, height and depth.", Unit = "m", Min = 0.01f, Max = 1_000)]
    public Vector3 Size { get; private set; } = Vector3.One;

    [TagField("The color it is drawn in. Not used with a model.")]
    public TagColor Color { get; private set; } = new(0.6f, 0.6f, 0.6f);

    [TagField("Things to turn off.")]
    public SceneryFlags Flags { get; private set; }

    public bool IsSolid => (Flags & SceneryFlags.NoCollision) == 0;
}

/// <summary>A loose object that can be moved around.</summary>
[Tag("crate", 1)]
public sealed class CrateTag : Tag, IAppearance
{
    [TagField("What it looks like. With no model, it is drawn as its simple shape.")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("The simple shape used for collision.")]
    public ObjectShape Shape { get; private set; }

    [TagField("Width, height and depth.", Unit = "m", Min = 0.01f, Max = 100)]
    public Vector3 Size { get; private set; } = Vector3.One;

    [TagField("The color it is drawn in. Not used with a model.")]
    public TagColor Color { get; private set; } = new(0.6f, 0.6f, 0.6f);

    [TagField("How heavy it is.", Unit = "kg", Min = 0.01f, Max = 100_000)]
    public float Mass { get; private set; } = 50;

    [TagField("Whether it hurts whoever it runs into when it is thrown or shoved fast enough.")]
    public bool CausesCollisionDamage { get; private set; } = true;

    [TagField("How hard it has to hit someone to hurt them, and how much. With none, the one the globals name.")]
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
