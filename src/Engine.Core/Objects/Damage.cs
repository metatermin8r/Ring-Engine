using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>One hit, before anything has been taken off it for shields or materials.</summary>
internal readonly struct DamageHit
{
    /// <summary>What did it, or null for a plain amount, such as one a script asks for.</summary>
    public DamageEffectTag? Effect { get; init; }

    /// <summary>How much it hurts, already chosen between the effect's bounds.</summary>
    public float Amount { get; init; }

    public Vector3 Push { get; init; }

    /// <summary>Where it landed.</summary>
    public Vector3 Point { get; init; }

    /// <summary>True if it landed in one place, so that the part that was hit matters. False for an explosion.</summary>
    public bool IsDirect { get; init; }

    /// <summary>Whoever the victim will blame, or none if it could not tell.</summary>
    public DatumHandle Attacker { get; init; }

    /// <summary>The side of whoever did it. None if nobody did, and then it never counts as coming from a friend.</summary>
    public Team Team { get; init; }
}

/// <summary>Works out who gets hurt and what gets pushed.</summary>
internal static class Damage
{
    /// <summary>Hurts and pushes one object.</summary>
    public static void Apply(World world, DatumHandle target, in DamageHit hit)
    {
        if (!world.Objects.Exists(target))
        {
            return;
        }

        if (world.Objects.Get(target).Type == ObjectType.Biped)
        {
            world.Bipeds.Hurt(target, hit);
        }
        else if (world.Objects.Get(target).Type == ObjectType.Vehicle)
        {
            world.Vehicles.Hurt(target, hit);
        }
        else
        {
            if (world.Objects.Get(target).Type == ObjectType.DeviceMachine)
            {
                // Only the legs of one that walks take any harm.
                world.Devices.Hurt(target, hit);
            }

            world.Physics.Push(target, hit.Push, hit.Point);
            if (world.Objects.GetDefinition(target) is CrateTag { Health: > 0 })
            {
                // A crate that can be destroyed. It is taken away at the end of the tick, not in the middle of whatever hit it.
                world.State.CrateDamage.Items[target.Index] += Math.Max(hit.Amount, 0);
            }
        }
    }

    /// <summary>Works out how much something hurts this time.</summary>
    /// <param name="strength">1 for a direct hit, down to 0 at the edge of an explosion.</param>
    public static float Pick(World world, DamageEffectTag damage, float strength)
    {
        TagBounds most = damage.DamageUpperBound;

        // With nothing to choose between, leave the random numbers alone.
        float upper = most.Min == most.Max ? most.Min : most.Min + (most.Max - most.Min) * world.State.Random.NextUnit();
        return damage.DamageLowerBound + (upper - damage.DamageLowerBound) * strength;
    }

    /// <summary>Hurts and pushes everything in reach that is not behind a wall.</summary>
    /// <param name="scale">How many times as much it hurts.</param>
    /// <param name="owner">Whoever set it off, who may be gone by now.</param>
    /// <param name="team">The side they were on.</param>
    public static void Explode(World world, DamageEffectTag damage, Vector3 center, float scale, DatumHandle owner, Team team)
    {
        if (damage.Radius <= 0)
        {
            return;
        }

        // A grenade thrown by someone who is only playfighting throws things about and hurts nobody.
        scale = world.Actors.Squads.IsPlayfighting(owner) ? 0 : scale;
        world.Breakables.Blast(damage, center, scale);
        world.Devices.Blast(damage, center, scale);

        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            bool canBeHit = data.Type is ObjectType.Crate or ObjectType.Biped or ObjectType.Vehicle
                || (data.Type == ObjectType.Weapon && world.State.Weapons.Get(data.Details).Owner.IsNone);
            if (!canBeHit || IsSpared(world, damage, data, handle, owner, team))
            {
                continue;
            }

            // Measure to its nearest side, roughly, so that big things are not hard to hit.
            Vector3 size = ((IAppearance)world.Objects.GetDefinition(handle)).Size;
            Vector3 away = data.Position - center;
            float toCenter = away.Length();
            float distance = Math.Max(toCenter - Math.Min(size.X, Math.Min(size.Y, size.Z)) / 2, 0);
            if (distance >= damage.Radius)
            {
                continue;
            }

            Vector3 direction = toCenter > 0.01f ? away / toCenter : Vector3.UnitY;
            if (RayCaster.Cast(world, center, direction, toCenter, RayTarget.Scenery) is not null)
            {
                continue;
            }

            // Lift things a little, which looks better than sliding them along the ground.
            float strength = 1 - distance / damage.Radius;
            Apply(world, handle, new DamageHit
            {
                Effect = damage,
                Amount = Pick(world, damage, strength) * scale,
                Push = Vector3.Normalize(direction + new Vector3(0, 0.4f, 0)) * damage.Push * strength,
                Point = data.Position - direction * 0.1f,
                Team = team,
            });
        }
    }

    /// <summary>True for someone an explosion is told to leave alone: whoever set it off, or their friends.</summary>
    private static bool IsSpared(
        World world, DamageEffectTag damage, in ObjectData data, DatumHandle handle, DatumHandle owner, Team team)
    {
        if (data.Type != ObjectType.Biped)
        {
            return false;
        }

        return (damage.Has(DamageFlags.DoesNotHurtOwner) && handle == owner)
            || (damage.Has(DamageFlags.DoesNotHurtFriends) && team != Team.None
                && !world.Actors.Allegiances.AreEnemies(team, world.State.Bipeds.Get(data.Details).Team));
    }
}
