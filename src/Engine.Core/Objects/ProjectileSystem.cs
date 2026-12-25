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
    /// <param name="target">Who it was fired at, for a shot that homes. A shot whose tag cannot turn takes no notice.</param>
    internal void Fire(
        TagSlot what, DatumHandle owner, Vector3 from, Vector3 direction, float speed = 0, float damageScale = 1, DatumHandle target = default)
    {
        DatumHandle handle = _world.Objects.Create(_world.Level.FindDefinition(what), from, Pointing(direction));
        if (!handle.IsNone)
        {
            ref ProjectileData projectile = ref Pool.Get(_world.Objects.Get(handle).Details);
            projectile.Owner = owner;
            projectile.Velocity = direction * (speed > 0 ? speed : ((ProjectileTag)what.Tag).Speed);

            // Who fired it may be gone by the time it lands, so what matters about them is kept with it.
            projectile.DamageScale = damageScale * _world.Bipeds.FindDamageScale(owner);
            projectile.Team = _world.Bipeds.FindTeam(owner);
            projectile.Target = ((ProjectileTag)what.Tag).GuidedAngularVelocity > 0 ? target : DatumHandle.None;
        }
    }

    /// <summary>
    /// Turns a homing shot towards its target, as Halo: Combat Evolved's needles turn:
    /// by no more than its tag's rate each tick, and only while the target is ahead of
    /// it. One that has gone past is not chased. A target is followed for as long as it
    /// is there at all, dead or alive, as in Halo. Against a player the rate is scaled
    /// by the difficulty's guidance row.
    /// </summary>
    private void Steer(ref ProjectileData projectile, ProjectileTag tag)
    {
        if (projectile.Target.IsNone || tag.GuidedAngularVelocity <= 0)
        {
            return;
        }

        if (!_world.Objects.Exists(projectile.Target))
        {
            projectile.Target = DatumHandle.None;
            return;
        }

        Vector3 to = _world.Objects.Get(projectile.Target).Position - _world.Objects.Get(projectile.Object).Position;
        float speed = projectile.Velocity.Length();
        if (speed < 0.001f || to.LengthSquared() < 1e-6f)
        {
            return;
        }

        Vector3 heading = projectile.Velocity / speed;
        Vector3 wanted = Vector3.Normalize(to);
        float along = Vector3.Dot(heading, wanted);
        if (along <= 0)
        {
            return;
        }

        float most = tag.GuidedAngularVelocity * (MathF.PI / 180) * EngineInfo.SecondsPerTick;
        if (projectile.Target == _world.State.Player.Biped)
        {
            most *= _world.Level.Globals.FindGuidanceVsPlayer(_world.Difficulty);
        }

        // Halo always turns the whole amount, and so wobbles past. Here a shot that can face its target does.
        Vector3 across = wanted - heading * along;
        float angle = MathF.Acos(Math.Clamp(along, -1, 1));
        if (angle <= most || across.LengthSquared() < 1e-12f)
        {
            heading = wanted;
        }
        else
        {
            heading = Vector3.Normalize(heading * MathF.Cos(most) + Vector3.Normalize(across) * MathF.Sin(most));
        }

        projectile.Velocity = heading * speed;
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
        Steer(ref projectile, tag);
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
            // Until it bounces it cannot hit whoever fired it, nor the vehicle they fired it from, nor anyone else in that vehicle.
            bool isFresh = projectile.HasBounced == 0;
            RayHit? hit = RayCaster.Cast(
                _world, position, direction, speed * left, RayTarget.Solid, tag.Radius,
                isFresh ? projectile.Owner : DatumHandle.None,
                isFresh ? _world.Bipeds.FindVehicle(projectile.Owner) : DatumHandle.None);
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
        // What it leaves behind depends on what it hit: found before the damage, which may take a shield down.
        Vector3 point = surface.Point - surface.Normal * tag.Radius;
        MaterialType material = MaterialFinder.Find(_world, surface);
        _world.Effects.Create(tag.FindImpactEffect(material), point, surface.Normal);
        if (tag.ImpactDamage.Tag is DamageEffectTag damage)
        {
            float amount = Damage.Pick(_world, damage, 1) * projectile.DamageScale;
            _world.Breakables.Hurt(surface.Surface, amount);
            Damage.Apply(_world, surface.Handle, new DamageHit
            {
                Effect = damage,
                Amount = amount,
                Push = direction * damage.Push,
                Point = point,
                IsDirect = true,
                Attacker = projectile.Owner,
                Team = projectile.Team,
            });
        }

        _world.Actors.MakeNoise(tag.ImpactNoise, point, projectile.Owner, isAtSource: false);
        Detonate(projectile, tag, surface.Normal, material);
        _world.Objects.Destroy(projectile.Object);
    }

    private void Bounce(ref ProjectileData projectile, ProjectileTag tag, RayHit surface)
    {
        float into = Vector3.Dot(projectile.Velocity, surface.Normal);
        Vector3 along = projectile.Velocity - surface.Normal * into;
        if (into < -1.5f)
        {
            _world.Effects.Create(
                tag.FindImpactEffect(MaterialFinder.Find(_world, surface)), surface.Point - surface.Normal * tag.Radius, surface.Normal);
            _world.Actors.MakeNoise(tag.ImpactNoise, surface.Point, projectile.Owner, isAtSource: false);
        }

        // A bounce too small to see is no bounce, so things come to rest.
        float back = -into * tag.Bounciness;
        projectile.Velocity = along * (1 - tag.Grip) + surface.Normal * (back < 0.3f ? 0 : back);
        projectile.HasBounced = 1;
    }

    /// <param name="material">What it went off against, or null if it went off in the open.</param>
    private void Detonate(in ProjectileData projectile, ProjectileTag tag, Vector3 normal, MaterialType? material = null)
    {
        Vector3 center = _world.Objects.Get(projectile.Object).Position;
        if (!tag.DetonationDamage.IsNone || !tag.DetonationEffect.IsNone)
        {
            _world.Actors.MakeNoise(tag.DetonationNoise, center, projectile.Owner, isAtSource: false);
        }

        _world.Effects.Create(material is MaterialType against ? tag.FindDetonationEffect(against) : tag.DetonationEffect.Slot, center, normal);
        if (tag.DetonationDamage.Tag is DamageEffectTag damage)
        {
            Damage.Explode(_world, damage, center + normal * 0.05f, projectile.DamageScale, projectile.Owner, projectile.Team);
        }
    }

    private static Quaternion Pointing(Vector3 direction)
    {
        float yaw = MathF.Atan2(-direction.X, -direction.Z);
        return Quaternion.CreateFromYawPitchRoll(yaw, MathF.Asin(Math.Clamp(direction.Y, -1, 1)), 0);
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

    /// <summary>
    /// Removes the effect in the lowest place that the game does not need, to make
    /// room for one it does. This is the rule for a full pool of effects, and Halo:
    /// Combat Evolved's reason for the flag. Returns false if every one is needed.
    /// </summary>
    internal bool RemoveOneNotNeeded()
    {
        foreach (DatumHandle details in _world.State.Effects)
        {
            DatumHandle effect = _world.State.Effects.Get(details).Object;
            if (_world.Objects.GetDefinition(effect) is EffectTag { IsRequired: false })
            {
                return _world.Objects.Destroy(effect);
            }
        }

        return false;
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
