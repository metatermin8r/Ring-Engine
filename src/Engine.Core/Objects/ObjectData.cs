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

/// <summary>The rest of a biped. All times are ticks.</summary>
public struct BipedData
{
    public DatumHandle Object;

    /// <summary>The weapon in its hands, or none.</summary>
    public DatumHandle Weapon;

    /// <summary>The weapon on its back, or none.</summary>
    public DatumHandle SpareWeapon;

    public Vector3 Velocity;

    /// <summary>Which way it is looking, in radians. See <see cref="PlayerInput"/>.</summary>
    public float Yaw;
    public float Pitch;

    public float Health;
    public float Shield;
    public Team Team;

    /// <summary>What it is trying to do: right and forward, at most 1 long.</summary>
    public Vector2 Move;
    public PlayerButtons Buttons;

    /// <summary>Last tick's buttons, to notice when one is first pressed.</summary>
    public PlayerButtons LastButtons;

    public int Grenades;
    public int NextGrenade;
    public int LastHurt;

    /// <summary>1 when standing on something.</summary>
    public int IsOnGround;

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

    public int NextShot;

    /// <summary>When it will finish reloading, or 0 if it is not.</summary>
    public int ReloadDone;

    /// <summary>How inaccurate firing has made it: 0 is settled, and 1 is as bad as it gets.</summary>
    public float Error;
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
}

/// <summary>The rest of an effect. Where each particle is follows from these, so particles are never stored.</summary>
public struct EffectData
{
    public DatumHandle Object;
    public int Start;
    public int End;
    public uint Seed;
}

/// <summary>The player, whether or not they are alive right now.</summary>
public struct PlayerData
{
    /// <summary>The biped they control, which may be gone.</summary>
    public DatumHandle Biped;

    /// <summary>When they will come back, or 0 if that has not been decided.</summary>
    public int Return;
}
