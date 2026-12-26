using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>Something moving that can hurt whoever it runs into: a vehicle or a loose object, as a box.</summary>
/// <param name="Object">What it is.</param>
/// <param name="Half">Half its width, height and length.</param>
/// <param name="Spin">How fast it is turning: about which direction, and by how many radians a second.</param>
/// <param name="Blamed">Whoever is to blame for what it hits, or none.</param>
/// <param name="Side">The side they are on.</param>
/// <param name="Strength">How many times as much its hits hurt because of who is to blame.</param>
/// <param name="Reach">How far beyond touching it counts as a hit, for something that will be there within the tick.</param>
internal readonly record struct Hitter(
    DatumHandle Object, Vector3 Position, Quaternion Rotation, Vector3 Half, Vector3 Velocity, Vector3 Spin, float Mass,
    DatumHandle Blamed, Team Side, float Strength, float Reach);

/// <summary>
/// What being run into does. Whoever is touched by something that is coming at
/// them takes up some of its speed: nearly all of it from something far heavier,
/// little from something lighter. How much they take up decides how much it
/// hurts, as the collision damage tag says. The rules are in one place so that a
/// vehicle and a thrown crate hurt by the same ones.
/// </summary>
internal static class Collisions
{
    /// <summary>How near something's box someone has to be to count as touching it. Their body is kept just clear of it.</summary>
    private const float Touching = 0.15f;

    /// <summary>Someone whose feet are no lower than this below its top is standing on it, and is not in its way.</summary>
    private const float StandingOnIt = 0.3f;

    /// <summary>
    /// How much of the throw is upwards. After Halo: Combat Evolved, which adds 0.8. Being off the ground is what
    /// keeps whoever was hit ahead of what hit them: on their feet they would slow down and be hit again.
    /// </summary>
    private const float Lift = 0.5f;

    /// <summary>How long a vehicle cannot hurt someone who has just got out of it. Halo: Combat Evolved's 90 ticks.</summary>
    private const float SecondsSparedAfterLeaving = 3;

    /// <summary>
    /// Hurts and throws every biped that something has run into. As in Halo,
    /// someone who has just got out of it is spared, and so is anyone standing on
    /// it. Riders and bodies are never hit.
    /// </summary>
    /// <returns>What it lost by it: the push it gave away, to take off its own speed.</returns>
    public static Vector3 HitBipeds(World world, in Hitter hitter, CollisionDamageTag rules, DamageEffectTag damage)
    {
        Vector3 given = Vector3.Zero;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            BipedData biped = world.State.Bipeds.Get(details);
            if (biped.IsDead || biped.IsSeated || biped.Object == hitter.Object
                || (biped.LeftVehicle == hitter.Object && world.Tick - biped.LeftVehicleAt < EngineInfo.ToTicks(SecondsSparedAfterLeaving)))
            {
                continue;
            }

            // Where they are as it sees them, to compare with its box.
            var tag = (BipedTag)world.Objects.GetDefinition(biped.Object);
            Vector3 place = world.Objects.Get(biped.Object).Position;
            Vector3 local = Vector3.Transform(place - hitter.Position, Quaternion.Conjugate(hitter.Rotation));
            Vector3 half = hitter.Half;
            float halfHeight = tag.Size.Y / 2;
            if (local.Y - halfHeight > half.Y - StandingOnIt || local.Y + halfHeight < -half.Y)
            {
                continue;
            }

            var gap = new Vector2(local.X - Math.Clamp(local.X, -half.X, half.X), local.Z - Math.Clamp(local.Z, -half.Z, half.Z));
            float distance = gap.Length();
            if (distance > tag.Radius + Touching + hitter.Reach)
            {
                continue;
            }

            // Which way they are from it: straight out from the side they are against, or from its middle if they are somehow inside.
            Vector3 away = distance > 0.001f ? new Vector3(gap.X, 0, gap.Y) / distance : new Vector3(local.X, 0, local.Z);
            away = away.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Transform(away, hitter.Rotation)) : Vector3.UnitY;

            // How fast that part of it is coming at them, and how much of that speed they take up.
            float closing = Vector3.Dot(hitter.Velocity + Vector3.Cross(hitter.Spin, place - hitter.Position) - biped.Velocity, away);
            float taken = closing * hitter.Mass / (hitter.Mass + tag.Mass);
            float scale = rules.FindScale(taken) * hitter.Strength;
            if (!hitter.Blamed.IsNone && !world.Actors.Allegiances.AreEnemies(hitter.Side, biped.Team))
            {
                scale *= rules.FriendlyScale;
            }

            if (scale <= 0)
            {
                continue;
            }

            Vector3 thrown = (away + Vector3.UnitY * Lift) * (taken * rules.PushScale);
            given += away * (taken * tag.Mass);
            world.Effects.Create(rules.Effect.Slot, place, away);
            world.Bipeds.Hurt(biped.Object, new DamageHit
            {
                Effect = damage,
                Amount = Damage.Pick(world, damage, 1) * scale,
                Push = thrown * tag.Mass,
                Point = place,
                Attacker = hitter.Blamed,
                Team = hitter.Side,
            });
        }

        return given;
    }

    /// <summary>
    /// Hurts every biped that something is about to land on. The rules are the same as for being run into,
    /// turned on end: whoever is under it takes up some of its speed downwards, and that decides how much
    /// it hurts. Nobody is thrown, since there is nowhere to go but the ground. In Halo 2 a loose object
    /// hurts by how hard it hits, whichever way it was going.
    /// </summary>
    /// <returns>What it lost by it, to take off its own speed, so that it lands on them once.</returns>
    public static Vector3 HitBipedsBelow(World world, in Hitter hitter, CollisionDamageTag rules, DamageEffectTag damage)
    {
        // The box it fills as the level sees it, however it has turned over on the way down.
        Matrix4x4 turned = Matrix4x4.CreateFromQuaternion(hitter.Rotation);
        Vector3 half = hitter.Half;
        var box = new Vector3(
            MathF.Abs(turned.M11) * half.X + MathF.Abs(turned.M21) * half.Y + MathF.Abs(turned.M31) * half.Z,
            MathF.Abs(turned.M12) * half.X + MathF.Abs(turned.M22) * half.Y + MathF.Abs(turned.M32) * half.Z,
            MathF.Abs(turned.M13) * half.X + MathF.Abs(turned.M23) * half.Y + MathF.Abs(turned.M33) * half.Z);
        Vector3 given = Vector3.Zero;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            BipedData biped = world.State.Bipeds.Get(details);
            if (biped.IsDead || biped.IsSeated || biped.Object == hitter.Object)
            {
                continue;
            }

            var tag = (BipedTag)world.Objects.GetDefinition(biped.Object);
            Vector3 to = world.Objects.Get(biped.Object).Position - hitter.Position;
            float gap = -box.Y - (to.Y + tag.Size.Y / 2);
            var aside = new Vector2(to.X - Math.Clamp(to.X, -box.X, box.X), to.Z - Math.Clamp(to.Z, -box.Z, box.Z));
            if (gap < -StandingOnIt || gap > Touching + hitter.Reach || aside.Length() > tag.Radius)
            {
                // Not under it, or not yet reached, or already beside it and so in its way and not under it.
                continue;
            }

            float closing = biped.Velocity.Y - hitter.Velocity.Y;
            float taken = closing * hitter.Mass / (hitter.Mass + tag.Mass);
            float scale = rules.FindScale(taken) * hitter.Strength;
            if (scale <= 0)
            {
                continue;
            }

            Vector3 place = world.Objects.Get(biped.Object).Position + new Vector3(0, tag.Size.Y / 2, 0);
            given -= Vector3.UnitY * (taken * tag.Mass);
            world.Effects.Create(rules.Effect.Slot, place, Vector3.UnitY);
            world.Bipeds.Hurt(biped.Object, new DamageHit
            {
                Effect = damage,
                Amount = Damage.Pick(world, damage, 1) * scale,
                Point = place,
                Attacker = hitter.Blamed,
                Team = hitter.Side,
            });
        }

        return given;
    }

    /// <summary>
    /// Has every crate that is going fast enough hurt whoever it is about to run
    /// into: one thrown by an explosion, or shoved by a vehicle. Call just before
    /// the physics library moves them, while they still have the speed they will
    /// hit with. The crate loses what it gives away, so it hits once.
    /// </summary>
    public static void RunCrates(World world)
    {
        if (world.Level.Globals.VehicleKilledUnitDamage.Tag is not DamageEffectTag damage)
        {
            return;
        }

        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData body = world.Objects.Get(handle);
            if (body.Type != ObjectType.Crate || world.Objects.GetDefinition(handle) is not CrateTag { CausesCollisionDamage: true } tag
                || (tag.CollisionDamage.Tag ?? world.Level.Globals.CollisionDamage.Tag) is not CollisionDamageTag rules)
            {
                continue;
            }

            (Vector3 velocity, Vector3 spin) = world.Physics.GetVelocity(handle);
            float speed = velocity.Length();
            if (speed < rules.MinimumVelocity || speed <= 0)
            {
                continue;
            }

            var hitter = new Hitter(
                handle, body.Position, body.Rotation, tag.Size / 2, velocity, spin, tag.Mass,
                DatumHandle.None, Team.None, Strength: 1, Reach: speed * EngineInfo.SecondsPerTick);
            Vector3 given = HitBipeds(world, hitter, rules, damage);
            if (-velocity.Y >= rules.MinimumVelocity)
            {
                // Coming down fast enough, it also hurts whoever it lands on.
                given += HitBipedsBelow(world, hitter, rules, damage);
            }

            if (given != Vector3.Zero)
            {
                world.Physics.Push(handle, -given, body.Position);
            }
        }
    }
}
