using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>Flies everything that has been fired or thrown, and sets it off.</summary>
public sealed class ProjectileSystem
{
    /// <summary>A bouncing projectile gives up on the rest of its tick after this many bounces.</summary>
    private const int MostBounces = 4;

    private readonly World _world;

    internal ProjectileSystem(World world) => _world = world;

    private DatumPool<ProjectileData> Pool => _world.State.Projectiles;

    /// <param name="owner">Who fired it. It cannot hit them until it has bounced.</param>
    /// <param name="direction">Must have a length of 1.</param>
    /// <param name="speed">How fast, or 0 for what its tag says.</param>
    /// <param name="damageScale">How many times as much it hurts.</param>
    internal void Fire(TagSlot what, DatumHandle owner, Vector3 from, Vector3 direction, float speed = 0, float damageScale = 1)
    {
        DatumHandle handle = _world.Objects.Create(_world.Level.FindDefinition(what), from, Pointing(direction));
        if (!handle.IsNone)
        {
            ref ProjectileData projectile = ref Pool.Get(_world.Objects.Get(handle).Details);
            projectile.Owner = owner;
            projectile.Velocity = direction * (speed > 0 ? speed : ((ProjectileTag)what.Tag).Speed);
            projectile.DamageScale = damageScale;
        }
    }

    internal void Update()
    {
        foreach (DatumHandle details in Pool)
        {
            ref ProjectileData projectile = ref Pool.Get(details);
            var tag = (ProjectileTag)_world.Objects.GetDefinition(projectile.Object);
            if (_world.Tick >= projectile.End)
            {
                if (tag.Fuse == ProjectileFuse.Timer)
                {
                    Detonate(projectile, tag, Vector3.UnitY);
                }

                _world.Objects.Destroy(projectile.Object);
                continue;
            }

            Fly(ref projectile, tag);
        }
    }

    private void Fly(ref ProjectileData projectile, ProjectileTag tag)
    {
        DatumHandle handle = projectile.Object;
        projectile.Velocity.Y -= tag.Gravity * _world.Level.Physics.Gravity * EngineInfo.SecondsPerTick;
        Vector3 position = _world.Objects.Get(handle).Position;
        Vector3 start = position;
        float left = EngineInfo.SecondsPerTick;
        for (int i = 0; i < MostBounces && left > 0; i++)
        {
            float speed = projectile.Velocity.Length();
            if (speed < 0.001f)
            {
                break;
            }

            Vector3 direction = projectile.Velocity / speed;
            RayHit? hit = RayCaster.Cast(
                _world, position, direction, speed * left, RayTarget.Solid, tag.Radius,
                projectile.HasBounced != 0 ? DatumHandle.None : projectile.Owner);
            if (hit is not RayHit surface)
            {
                position += projectile.Velocity * left;
                break;
            }

            // Stop just short, so it does not start the next step inside what it hit.
            position = surface.Point + surface.Normal * 0.001f;
            left -= surface.Distance / speed;
            if (tag.Fuse == ProjectileFuse.Impact)
            {
                _world.State.Objects.Get(handle).Position = position;
                _world.Actors.NoticeProjectile(projectile.Owner, start, position, tag.AiPerceptionRadius);
                HitAndEnd(projectile, tag, surface, direction);
                return;
            }

            Bounce(ref projectile, tag, surface);
        }

        ref ObjectData data = ref _world.State.Objects.Get(handle);
        data.Position = position;
        _world.Actors.NoticeProjectile(projectile.Owner, start, position, tag.AiPerceptionRadius);
        if (projectile.Velocity.LengthSquared() > 0.01f)
        {
            data.Rotation = Pointing(Vector3.Normalize(projectile.Velocity));
        }
    }

    private void HitAndEnd(ProjectileData projectile, ProjectileTag tag, RayHit surface, Vector3 direction)
    {
        Vector3 point = surface.Point - surface.Normal * tag.Radius;
        _world.Effects.Create(tag.ImpactEffect.Slot, point, surface.Normal);
        if (tag.ImpactDamage.Tag is DamageEffectTag damage)
        {
            Damage.Apply(_world, surface.Handle, Damage.Pick(_world, damage, 1) * projectile.DamageScale, direction * damage.Push, point, projectile.Owner);
        }

        _world.Actors.MakeNoise(tag.ImpactNoise, point, projectile.Owner, isAtSource: false);
        Detonate(projectile, tag, surface.Normal);
        _world.Objects.Destroy(projectile.Object);
    }

    private void Bounce(ref ProjectileData projectile, ProjectileTag tag, RayHit surface)
    {
        float into = Vector3.Dot(projectile.Velocity, surface.Normal);
        Vector3 along = projectile.Velocity - surface.Normal * into;
        if (into < -1.5f)
        {
            _world.Effects.Create(tag.ImpactEffect.Slot, surface.Point - surface.Normal * tag.Radius, surface.Normal);
            _world.Actors.MakeNoise(tag.ImpactNoise, surface.Point, projectile.Owner, isAtSource: false);
        }

        // A bounce too small to see is no bounce, so things come to rest.
        float back = -into * tag.Bounciness;
        projectile.Velocity = along * (1 - tag.Grip) + surface.Normal * (back < 0.3f ? 0 : back);
        projectile.HasBounced = 1;
    }

    private void Detonate(in ProjectileData projectile, ProjectileTag tag, Vector3 normal)
    {
        Vector3 center = _world.Objects.Get(projectile.Object).Position;
        if (!tag.DetonationDamage.IsNone || !tag.DetonationEffect.IsNone)
        {
            _world.Actors.MakeNoise(tag.DetonationNoise, center, projectile.Owner, isAtSource: false);
        }

        _world.Effects.Create(tag.DetonationEffect.Slot, center, normal);
        if (tag.DetonationDamage.Tag is DamageEffectTag damage)
        {
            Damage.Explode(_world, damage, center + normal * 0.05f, projectile.DamageScale);
        }
    }

    private static Quaternion Pointing(Vector3 direction)
    {
        float yaw = MathF.Atan2(-direction.X, -direction.Z);
        return Quaternion.CreateFromYawPitchRoll(yaw, MathF.Asin(Math.Clamp(direction.Y, -1, 1)), 0);
    }
}

/// <summary>Works out who gets hurt and what gets pushed.</summary>
internal static class Damage
{
    /// <summary>Hurts and pushes one object.</summary>
    /// <param name="attacker">Whoever did it, or none if the victim could not tell.</param>
    public static void Apply(World world, DatumHandle target, float damage, Vector3 push, Vector3 point, DatumHandle attacker)
    {
        if (!world.Objects.Exists(target))
        {
            return;
        }

        if (world.Objects.Get(target).Type == ObjectType.Biped)
        {
            world.Bipeds.Hurt(target, damage, push, attacker);
        }
        else
        {
            world.Physics.Push(target, push, point);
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
    public static void Explode(World world, DamageEffectTag damage, Vector3 center, float scale)
    {
        if (damage.Radius <= 0)
        {
            return;
        }

        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            bool canBeHit = data.Type is ObjectType.Crate or ObjectType.Biped
                || (data.Type == ObjectType.Weapon && world.State.Weapons.Get(data.Details).Owner.IsNone);
            if (!canBeHit)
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
            Vector3 push = Vector3.Normalize(direction + new Vector3(0, 0.4f, 0)) * damage.Push * strength;
            Apply(world, handle, Pick(world, damage, strength) * scale, push, data.Position - direction * 0.1f, DatumHandle.None);
        }
    }
}

/// <summary>Keeps bursts of particles around until they have finished. Drawing them is the renderer's job.</summary>
public sealed class EffectSystem
{
    private readonly World _world;

    internal EffectSystem(World world) => _world = world;

    /// <summary>The rest of an effect's state.</summary>
    public EffectData Get(DatumHandle effect) => _world.State.Effects.Get(_world.Objects.Get(effect).Details);

    /// <param name="what">The effect, or null for none.</param>
    /// <param name="direction">The way particles mostly fly. Must have a length of 1.</param>
    internal void Create(TagSlot? what, Vector3 position, Vector3 direction)
    {
        if (what is not null)
        {
            // Particles fly along the effect's own up direction.
            Vector3 axis = Vector3.Cross(Vector3.UnitY, direction);
            Quaternion rotation = axis.LengthSquared() < 1e-6f
                ? direction.Y > 0 ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI)
                : Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(direction.Y, -1, 1)));
            _world.Objects.Create(_world.Level.FindDefinition(what), position, rotation);
        }
    }

    internal void Update()
    {
        foreach (DatumHandle details in _world.State.Effects)
        {
            EffectData effect = _world.State.Effects.Get(details);
            if (_world.Tick >= effect.End)
            {
                _world.Objects.Destroy(effect.Object);
            }
        }
    }
}
