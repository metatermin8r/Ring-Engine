using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>
/// How actors shoot, throw grenades and get away from them. As in Halo, a burst
/// starts beside its target and is dragged back towards it, so that being shot at
/// looks dangerous a moment before it is.
/// </summary>
internal sealed class Combat
{
    /// <summary>How nearly it must be facing someone before it starts a burst, in radians.</summary>
    private const float Aligned = 0.12f;

    /// <summary>How near the line of fire a friend can be, on top of how wide they are.</summary>
    private const float FriendMargin = 0.35f;

    /// <summary>Danger is looked out for 10 times a second, like everything else.</summary>
    private const int TicksPerLook = 6;

    private const float RadiansPerDegree = MathF.PI / 180;

    private readonly World _world;
    private readonly ActorSystem _actors;

    public Combat(World world, ActorSystem actors)
    {
        _world = world;
        _actors = actors;
    }

    // ---- Shooting ----

    /// <summary>Faces an enemy and shoots at it, if it can.</summary>
    /// <param name="isMoving">True if it is on its way somewhere at the same time.</param>
    /// <param name="isBlind">True if it cannot see them, and shoots where they were.</param>
    public void Attack(
        ref ActorData actor, ref BipedData biped, BipedTag body, ActorVariantTag variant, ActorTag tag,
        Vector3 eye, in Prop prop, bool isMoving, bool isBlind)
    {
        ref AttackData attack = ref actor.Attack;

        // The weapon it would fire. In a vehicle that may be the vehicle's, which fires from where it is
        // mounted and can say how an actor fires it, as in Halo. Or there may be none it can use from its seat.
        DatumHandle inUse = _world.Bipeds.FindWeaponInUse(biped);
        WeaponTag? weaponTag = inUse.IsNone ? null : (WeaponTag)_world.Objects.GetDefinition(inUse);
        if (!inUse.IsNone && inUse != biped.Weapon)
        {
            eye = _world.Objects.Get(inUse).Position;
            variant = weaponTag!.ActorFiringParameters.Tag ?? variant;
        }

        Hardness hardness = FindHardness(biped);
        if (attack.Target != prop.Unit)
        {
            attack = new AttackData
            {
                Target = prop.Unit,
                NewTargetEnd = _world.Tick + EngineInfo.ToTicks(variant.NewTargetFiringPatternTime),
                NextBurst = _world.Tick + Scale(_actors.Pick(variant.FirstBurstDelayTime), hardness.NewTargetDelay),
                NextGrenadeCheck = attack.NextGrenadeCheck,
                NextSpecial = attack.NextSpecial,
                Danger = attack.Danger,
                IsRunning = attack.IsRunning,
            };
        }

        Pattern pattern = FindPattern(attack, variant, isMoving);
        attack.Error = variant.ProjectileError * pattern.Error * hardness.ProjectileError;
        if (!isBlind && !biped.IsSeated && TryThrow(ref actor, ref biped, body, variant, eye, prop, hardness))
        {
            return;
        }

        if (weaponTag?.Projectile.Tag is not ProjectileTag shot || (variant.Flags & ActorVariantFlags.CannotUseRangedWeapons) != 0)
        {
            ActorSystem.Face(ref biped, body, eye, _world.At(prop.Position));
            return;
        }

        WeaponData weapon = _world.State.Weapons.Get(_world.Objects.Get(inUse).Details);

        bool isInBurst = _world.Tick < attack.BurstEnd;
        Vector3 aim = isInBurst ? FindAim(attack, variant, shot, eye, prop, hardness) : _world.At(prop.Position);
        ActorSystem.Face(ref biped, body, eye, aim);
        bool canShoot = weapon.ReloadDone == 0
            && Vector3.Distance(eye, _world.At(prop.Position)) <= variant.MaximumFiringDistance
            && (biped.IsOnGround != 0 || (variant.Flags & ActorVariantFlags.CanShootWhileFlying) != 0)
            && ((tag.Flags & ActorFlags.AvoidFriendsLineOfFire) == 0 || !IsFriendInTheWay(biped, eye, aim));
        if (isInBurst)
        {
            if (canShoot && attack.IsSpecial != 0)
            {
                PullSpecial(ref attack, ref biped, weaponTag, variant);
            }
            else if (canShoot)
            {
                PullTrigger(ref attack, ref biped, weaponTag, variant.RateOfFire * pattern.Rate * hardness.RateOfFire);
            }

            return;
        }

        if (weapon.Rounds * 4 < weaponTag.Magazine)
        {
            // Nearly empty, and nothing better to do until the next burst.
            biped.Buttons |= PlayerButtons.Reload;
        }
        else if (canShoot && _world.Tick >= attack.NextBurst && IsFacing(biped, eye, _world.At(prop.Position)))
        {
            StartBurst(ref attack, variant, pattern, _world.At(prop.Position), hardness);
            ChooseSpecial(ref attack, biped, weaponTag, variant, isMoving, isBlind);
            attack.BlindBursts -= isBlind ? 1 : 0;
        }
    }

    /// <summary>How near where it thinks its enemy is a crate has to be hit, for the crate to be what they are behind.</summary>
    private const float CoverNear = 3;

    /// <summary>
    /// Finds the crate an enemy has gone behind, if it is one that can be destroyed:
    /// the first thing in the way of a shot at where they are thought to be, or a
    /// little beyond, struck near there. Where they are thought to be is where they
    /// were last seen, which is often just short of what they went behind.
    /// </summary>
    /// <param name="crate">Its middle, which is where to shoot.</param>
    internal bool TryFindCoverToDestroy(Vector3 eye, Vector3 enemy, DatumHandle self, out Vector3 crate)
    {
        crate = default;
        Vector3 to = enemy - eye;
        float distance = to.Length();
        if (distance < 0.5f || RayCaster.Cast(_world, eye, to / distance, distance + CoverNear, RayTarget.Solid, 0, self) is not RayHit hit
            || hit.Handle.IsNone || _world.Objects.GetDefinition(hit.Handle) is not CrateTag { Health: > 0 }
            || Vector3.Distance(hit.Point, enemy) > CoverNear)
        {
            return false;
        }

        crate = _world.Objects.Get(hit.Handle).Position;
        return true;
    }

    /// <summary>How near a crate has to be to be shoved at someone, how near they have to be, and how long before the next shove.</summary>
    private const float ShoveReach = 1.2f;
    private const float ShoveRange = 8;
    private const float SecondsBetweenShoves = 2;

    /// <summary>How fast a shove would send something as heavy as whoever gives it, and how fast upwards as well.</summary>
    private const float ShoveSpeed = 6;
    private const float ShoveLift = 1.5f;

    /// <summary>
    /// Shoves a loose crate at an enemy an actor can see, if there is one at arm's
    /// length on the line between them and the actor does that. A crate that hits
    /// someone hard enough hurts them, as any crate does. It is as hard as the actor's
    /// own weight makes it, so one too heavy goes nowhere. This is ours: Halo 2's
    /// design names knocking an object onto a target and says no more.
    /// </summary>
    internal void KnockOntoTarget(ref ActorData actor, in BipedData biped, BipedTag body, ActorTag tag, Vector3 enemy)
    {
        if ((tag.Flags & ActorFlags.KnockOntoTarget) == 0 || _world.Tick < actor.NextMelee || biped.IsSeated || biped.IsOnGround == 0)
        {
            return;
        }

        Vector3 middle = _world.Objects.Get(biped.Object).Position;
        Vector3 to = enemy - middle;
        to.Y = 0;
        float distance = to.Length();
        if (distance < ShoveReach || distance > ShoveRange)
        {
            return;
        }

        to /= distance;
        foreach (DatumHandle handle in _world.Objects)
        {
            ObjectData crate = _world.Objects.Get(handle);
            Vector3 toCrate = crate.Position - middle;
            float height = toCrate.Y;
            toCrate.Y = 0;
            float along = Vector3.Dot(toCrate, to);
            if (crate.Type != ObjectType.Crate || along <= 0 || toCrate.Length() > ShoveReach + body.Radius || along < toCrate.Length() * 0.8f
                || MathF.Abs(height) > body.Size.Y / 2 || _world.Objects.GetDefinition(handle) is not CrateTag { AiSize: not AiSize.Immobile })
            {
                continue;
            }

            _world.Physics.Push(handle, (to * ShoveSpeed + new Vector3(0, ShoveLift, 0)) * body.Mass, crate.Position);
            _world.Bipeds.PlayOver(biped.Object, AnimationAction.Knock);
            actor.NextMelee = _world.Tick + EngineInfo.ToTicks(SecondsBetweenShoves);
            return;
        }
    }

    /// <summary>
    /// Holds the trigger down, or taps it if that is how this weapon or this actor fires. One that holds a
    /// trigger that must be charged lets go when its burst ends, as in Halo, and it fires then.
    /// </summary>
    private void PullTrigger(ref AttackData attack, ref BipedData biped, WeaponTag weapon, float rate)
    {
        if (rate <= 0 && (weapon.IsAutomatic || weapon.ChargingTime > 0))
        {
            biped.Buttons |= PlayerButtons.Fire;
        }
        else if (_world.Tick >= attack.NextTap)
        {
            // It has to let go between one tap and the next.
            biped.Buttons |= PlayerButtons.Fire;
            attack.NextTap = _world.Tick + Math.Max(EngineInfo.ToTicks(1 / (rate > 0 ? rate : weapon.ShotsPerSecond)), 2);
        }
    }

    /// <summary>
    /// Decides whether the burst that has just started is the actor's special fire, as in Halo: a charged
    /// shot or its weapon's second trigger, in the situation its rank names, as often as its rank says.
    /// </summary>
    private void ChooseSpecial(ref AttackData attack, in BipedData biped, WeaponTag weapon, ActorVariantTag variant, bool isMoving, bool isBlind)
    {
        attack.IsSpecial = 0;

        // Against the player, how hard the game is scales how often a charged shot comes and how long before the next special fire.
        bool isHard = _world.Actors.Allegiances.AreEnemies(biped.Team, Team.Player);
        float chance = variant.SpecialFireChance
            * (isHard && variant.SpecialFireMode == SpecialFireMode.Overcharge ? _world.Level.Globals.FindOverchargeChance(_world.Difficulty) : 1);
        float delay = variant.SpecialFireDelay * (isHard ? _world.Level.Globals.FindSpecialFireDelay(_world.Difficulty) : 1);
        bool isTime = variant.SpecialFireSituation switch
        {
            SpecialFireSituation.EnemyVisible => !isBlind,
            SpecialFireSituation.EnemyOutOfSight => isBlind,
            SpecialFireSituation.Strafing => isMoving,
            _ => false,
        };
        bool can = variant.SpecialFireMode switch
        {
            SpecialFireMode.Overcharge => weapon.ChargingTime > 0
                || (weapon.HasSecondaryTrigger && weapon.SecondaryTriggerMode == SecondaryTriggerMode.SlavedToPrimary && weapon.SecondaryTrigger[0].ChargingTime > 0),
            SpecialFireMode.SecondaryTrigger => weapon.HasSecondaryTrigger && weapon.SecondaryTriggerMode != SecondaryTriggerMode.SlavedToPrimary,
            _ => false,
        };
        if (!isTime || !can || chance <= 0 || _world.Tick < attack.NextSpecial || _world.State.Random.NextUnit() >= chance)
        {
            return;
        }

        attack.IsSpecial = 1;
        attack.NextSpecial = attack.BurstEnd + EngineInfo.ToTicks(delay);
    }

    /// <summary>
    /// Fires a burst the special way. To overcharge, it holds the first trigger for the whole burst and lets
    /// go when the burst ends, as Halo's actors do, so a burst shorter than the weapon takes to charge fires
    /// nothing charged. Otherwise it works the second trigger: held if that charges or is automatic, and
    /// tapped as fast as it fires if not.
    /// </summary>
    private void PullSpecial(ref AttackData attack, ref BipedData biped, WeaponTag weapon, ActorVariantTag variant)
    {
        if (variant.SpecialFireMode == SpecialFireMode.Overcharge)
        {
            biped.Buttons |= PlayerButtons.Fire;
            return;
        }

        WeaponTrigger second = weapon.SecondaryTrigger[0];
        if (second.IsAutomatic || second.ChargingTime > 0)
        {
            biped.Buttons |= PlayerButtons.SecondaryTrigger;
        }
        else if (_world.Tick >= attack.NextTap)
        {
            // It has to let go between one tap and the next.
            biped.Buttons |= PlayerButtons.SecondaryTrigger;
            attack.NextTap = _world.Tick + Math.Max(EngineInfo.ToTicks(1 / second.ShotsPerSecond), 2);
        }
    }

    private void StartBurst(ref AttackData attack, ActorVariantTag variant, Pattern pattern, Vector3 target, in Hardness hardness)
    {
        ref SimulationRandom random = ref _world.State.Random;
        float side = random.NextUnit() < 0.5f ? -1 : 1;
        float angle = (random.NextUnit() * 2 - 1) * variant.BurstOriginAngle * RadiansPerDegree;
        attack.Origin = new Vector2(MathF.Cos(angle) * side, MathF.Sin(angle)) * (variant.BurstOriginRadius * hardness.BurstError);

        // Straight back to the target, unless that would be steeper than it is allowed to go.
        float steepest = variant.BurstReturnAngle * RadiansPerDegree;
        float back = Math.Clamp(-angle, -steepest, steepest);
        TagBounds length = variant.BurstReturnLength;
        attack.Return = new Vector2(MathF.Cos(back) * -side, MathF.Sin(back))
            * (length.Min + (length.Max - length.Min) * random.NextUnit());

        attack.Place = _world.Keep(target);
        attack.BurstStart = _world.Tick;
        attack.BurstEnd = _world.Tick + Scale(_actors.Pick(variant.BurstDuration), pattern.Duration);
        attack.NextBurst = attack.BurstEnd + Scale(_actors.Pick(variant.BurstSeparation), pattern.Separation * hardness.BurstSeparation);
    }

    private static int Scale(int ticks, float by) => Math.Max((int)Math.Min(ticks * (double)by, int.MaxValue / 4), 1);

    /// <summary>
    /// What the difficulty does to how an actor shoots and throws. Only the
    /// player's enemies are changed: for anyone else every value changes nothing.
    /// </summary>
    private readonly record struct Hardness(
        float RateOfFire, float ProjectileError, float NewTargetDelay, float BurstSeparation, float TargetTracking,
        float TargetLeading, float GrenadeChance, float GrenadeTimer, float BurstError = 1);

    private Hardness FindHardness(in BipedData biped)
    {
        if (!_world.Actors.Allegiances.AreEnemies(biped.Team, Team.Player))
        {
            return new Hardness(1, 1, 1, 1, 0, 0, 1, 1);
        }

        GlobalsTag globals = _world.Level.Globals;
        Difficulty difficulty = _world.Difficulty;
        return new Hardness(
            globals.FindRateOfFire(difficulty), globals.FindProjectileError(difficulty), globals.FindNewTargetDelay(difficulty),
            globals.FindBurstSeparation(difficulty), globals.FindTargetTracking(difficulty), globals.FindTargetLeading(difficulty),
            globals.FindGrenadeChanceScale(difficulty), globals.FindGrenadeTimerScale(difficulty), globals.FindBurstError(difficulty));
    }

    /// <summary>Where a burst is pointing now.</summary>
    private Vector3 FindAim(
        in AttackData attack, ActorVariantTag variant, ProjectileTag shot, Vector3 eye, in Prop prop, in Hardness hardness)
    {
        // Follows the target only as well as it is able to, then aims ahead of it and above it.
        Vector3 aim = _world.At(attack.Place) + (_world.At(prop.Position) - _world.At(attack.Place)) * Math.Clamp(variant.TargetTracking + hardness.TargetTracking, 0, 1);
        Vector3 lead = prop.Velocity * Math.Clamp(variant.TargetLeading + hardness.TargetLeading, 0, 1);
        float distance = Vector3.Distance(eye, aim);
        float time = distance / shot.Speed;
        for (int i = 0; i < 2; i++)
        {
            // Aiming ahead changes how far the shot has to go, so work that out again.
            time = Vector3.Distance(eye, aim + lead * time) / shot.Speed;
        }

        aim += lead * time;
        aim.Y += 0.5f * _world.Level.Physics.Gravity * shot.Gravity * time * time;

        float elapsed = _world.Tick - attack.BurstStart;
        float moved = elapsed / (attack.BurstEnd - attack.BurstStart);
        float length = attack.Return.Length();
        if (variant.BurstAngularVelocity > 0 && length > 0)
        {
            float most = variant.BurstAngularVelocity * RadiansPerDegree * elapsed * EngineInfo.SecondsPerTick * distance;
            moved = Math.Min(moved, most / length);
        }

        // Sideways and upwards, as seen from where it is standing.
        Vector2 offset = attack.Origin + attack.Return * moved;
        Vector3 to = aim - eye;
        float flat = new Vector2(to.X, to.Z).Length();
        Vector3 right = flat < 0.01f ? Vector3.UnitX : new Vector3(-to.Z, 0, to.X) / flat;
        return aim + right * offset.X + Vector3.UnitY * offset.Y;
    }

    private static bool IsFacing(in BipedData biped, Vector3 eye, Vector3 place)
    {
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, BipedSystem.AimRotation(biped));
        Vector3 to = place - eye;
        return Vector3.Dot(forward, to) >= MathF.Cos(Aligned) * to.Length();
    }

    private bool IsFriendInTheWay(in BipedData biped, Vector3 eye, Vector3 aim)
    {
        Vector3 to = aim - eye;
        float distance = to.Length();
        if (distance < 0.01f)
        {
            return false;
        }

        Vector3 direction = to / distance;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
            if (other.Object == biped.Object || other.IsDead || _world.Actors.Allegiances.AreEnemies(biped.Team, other.Team)
                || (biped.IsSeated && other.Vehicle == biped.Vehicle))
            {
                // Shots from a seat pass through whoever else is in the same vehicle, so they are not in the way.
                continue;
            }

            // How near the line passes to them, treated as an upright post.
            Vector3 size = ((BipedTag)_world.Objects.GetDefinition(other.Object)).Size;
            Vector3 center = _world.Objects.Get(other.Object).Position;
            float along = Vector3.Dot(center - eye, direction);
            if (along <= 0 || along >= distance)
            {
                continue;
            }

            Vector3 gap = eye + direction * along - center;
            if (new Vector2(gap.X, gap.Z).Length() < size.X / 2 + FriendMargin && MathF.Abs(gap.Y) < size.Y / 2 + FriendMargin)
            {
                return true;
            }
        }

        return false;
    }

    private Pattern FindPattern(in AttackData attack, ActorVariantTag variant, bool isMoving)
    {
        // Someone new matters more than being on the move.
        return _world.Tick < attack.NewTargetEnd
            ? new Pattern(
                Or1(variant.NewTargetBurstDuration), Or1(variant.NewTargetBurstSeparation),
                Or1(variant.NewTargetRateOfFire), Or1(variant.NewTargetProjectileError))
            : isMoving
                ? new Pattern(
                    Or1(variant.MovingBurstDuration), Or1(variant.MovingBurstSeparation),
                    Or1(variant.MovingRateOfFire), Or1(variant.MovingProjectileError))
                : new Pattern(1, 1, 1, 1);

        static float Or1(float value) => value > 0 ? value : 1;
    }

    // ---- Throwing grenades ----

    /// <summary>Now and then, throws a grenade at an enemy if that looks worth it.</summary>
    private bool TryThrow(
        ref ActorData actor, ref BipedData biped, BipedTag body, ActorVariantTag variant, Vector3 eye, in Prop prop, in Hardness hardness)
    {
        ref AttackData attack = ref actor.Attack;
        if (variant.GrenadeStimulus == GrenadeStimulus.Never || biped.Grenades <= 0 || _world.State.AreGrenadesOff != 0
            || (variant.GrenadeType.Tag ?? body.Grenade.Tag) is not ProjectileTag grenade || _world.Bipeds.GrenadeButtonFires(biped))
        {
            return false;
        }

        if (attack.NextGrenadeCheck == 0)
        {
            attack.NextGrenadeCheck = _world.Tick + Math.Max(EngineInfo.ToTicks(variant.GrenadeCheckTime), 1);
        }

        if (_world.Tick < attack.NextGrenadeCheck || _world.Tick < biped.NextGrenade)
        {
            return false;
        }

        // They take turns: nobody throws just after someone else in the same encounter has.
        int thrown = actor.Encounter == 0 ? 0 : _world.State.Encounters.Items[actor.Encounter - 1].GrenadeThrown;
        if (thrown != 0 && _world.Tick < thrown - 1 + EngineInfo.ToTicks(variant.EncounterGrenadeTimeout * hardness.GrenadeTimer))
        {
            return false;
        }

        attack.NextGrenadeCheck = _world.Tick + Math.Max(EngineInfo.ToTicks(variant.GrenadeCheckTime), 1);
        float distance = Vector3.Distance(eye, _world.At(prop.Position));
        if (_world.State.Random.NextUnit() >= variant.GrenadeChance * hardness.GrenadeChance
            || distance < variant.GrenadeRanges.Min || distance > variant.GrenadeRanges.Max
            || CountEnemies(actor, eye, _world.At(prop.Position), grenade, variant) < variant.MinimumEnemyCount
            || IsFriendNear(biped, _world.At(prop.Position), variant.CollateralDamageRadius))
        {
            return false;
        }

        // At their feet, as far as it knows.
        Vector3 to = _world.At(prop.Position) - new Vector3(0, body.Size.Y / 2, 0) - eye;
        float gravity = _world.Level.Physics.Gravity * grenade.Gravity;
        if (FindThrow(to, variant.GrenadeVelocity, gravity, variant.TrajectoryType) is not var (velocity, time)
            || time > grenade.Lifetime)
        {
            return false;
        }

        if (actor.Encounter != 0)
        {
            _world.State.Encounters.Items[actor.Encounter - 1].GrenadeThrown = _world.Tick + 1;
        }

        _actors.Speech.Say(biped.Object, DialogueSlot.GrenadeThrowing);
        attack.Throw = velocity;
        attack.BurstEnd = _world.Tick;
        attack.NextBurst = _world.Tick + _actors.Pick(variant.BurstSeparation);
        biped.Buttons |= PlayerButtons.Grenade;
        ActorSystem.Face(ref biped, body, eye, _world.At(prop.Position));
        return true;
    }

    /// <summary>How to throw something so that it lands somewhere. Null if that is too far.</summary>
    /// <returns>The speed and direction, and how long it will take.</returns>
    public static (Vector3 Velocity, float Time)? FindThrow(Vector3 to, float speed, float gravity, GrenadeTrajectory trajectory)
    {
        var flat = new Vector3(to.X, 0, to.Z);
        float across = flat.Length();
        if (across < 0.01f)
        {
            return null;
        }

        if (gravity < 0.01f)
        {
            return (Vector3.Normalize(to) * speed, to.Length() / speed);
        }

        // Two throws of the same speed land in the same place: a low one and a high one.
        float square = speed * speed;
        float inside = square * square - gravity * (gravity * across * across + 2 * to.Y * square);
        if (inside < 0)
        {
            return null;
        }

        float root = MathF.Sqrt(inside);
        float steepness = (trajectory == GrenadeTrajectory.Lob ? square + root : square - root) / (gravity * across);
        float forward = speed / MathF.Sqrt(1 + steepness * steepness);
        return (flat / across * forward + new Vector3(0, forward * steepness, 0), across / forward);
    }

    /// <summary>How many enemies it can see that an explosion would reach.</summary>
    private int CountEnemies(in ActorData actor, Vector3 eye, Vector3 place, ProjectileTag grenade, ActorVariantTag variant)
    {
        float radius = grenade.DetonationDamage.Tag?.Radius ?? 0;
        int count = 0;
        for (int i = 0; i < Props.Count; i++)
        {
            ref readonly Prop prop = ref actor.Props[i];
            count += !prop.Unit.IsNone && prop.IsVisible != 0 && Vector3.Distance(_world.At(prop.Position), eye) <= variant.EnemyRadius
                && Vector3.Distance(_world.At(prop.Position), place) <= radius ? 1 : 0;
        }

        return count;
    }

    private bool IsFriendNear(in BipedData biped, Vector3 place, float radius)
    {
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
            if (other.Object != biped.Object && !other.IsDead && !_world.Actors.Allegiances.AreEnemies(biped.Team, other.Team)
                && Vector3.Distance(_world.Objects.Get(other.Object).Position, place) < radius)
            {
                return true;
            }
        }

        return false;
    }

    // ---- Crouching ----

    /// <summary>How long after being hurt an actor that crouches from danger stays down, and how recently a friend must have fired to count as shooting.</summary>
    private const float SecondsOfDanger = 3;
    private const float SecondsSinceShot = 1;

    /// <summary>How far along a friend's aim an actor in the way crouches.</summary>
    private const float LineOfFireReach = 25;

    /// <summary>
    /// True if an actor should be crouched now, as its tag says: to be a smaller
    /// target, while it guards, or because a friend is shooting past it. It only
    /// crouches standing still, and stands to go anywhere.
    /// </summary>
    public bool ShouldCrouch(in ActorData actor, in BipedData biped, ActorTag tag)
    {
        if (biped.IsSeated || biped.IsDead || _world.Navigation.Get(biped.Object).State == Navigation.WalkState.Walking
            || actor.Action is ActorAction.Flee or ActorAction.Avoid or ActorAction.Charge)
        {
            return false;
        }

        bool seesEnemy = !actor.Attack.Target.IsNone && actor.Action == ActorAction.Fight;
        bool isDefensive = tag.DefensiveCrouchType switch
        {
            DefensiveCrouchType.Danger => biped.LastHurt > 0 && _world.Tick - biped.LastHurt < EngineInfo.ToTicks(SecondsOfDanger),
            DefensiveCrouchType.LowShields => biped.Shield < _world.Bipeds.FindVitality(biped.Object).Shield * 0.5f,
            DefensiveCrouchType.AnyTarget => seesEnemy,
            _ => false,
        };
        return isDefensive
            || ((tag.Flags & ActorFlags.CrouchWhenGuarding) != 0 && actor.Alertness == Alertness.Guard && actor.Action is ActorAction.Wait or ActorAction.Alert)
            || ((tag.Flags & ActorFlags.CrouchWhenInLineOfFire) != 0 && IsInAFriendsLineOfFire(biped));
    }

    /// <summary>True if a friend who has just been shooting is aiming past where a biped stands. The player counts as a friend to their own side.</summary>
    private bool IsInAFriendsLineOfFire(in BipedData biped)
    {
        var tag = (BipedTag)_world.Objects.GetDefinition(biped.Object);
        Vector3 place = _world.Objects.Get(biped.Object).Position;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
            if (other.Object == biped.Object || other.IsDead || _world.Actors.Allegiances.AreEnemies(biped.Team, other.Team)
                || _world.Bipeds.GetWeaponInUse(other.Object) is not var (weapon, _, _)
                || weapon.NextShot == 0 || _world.Tick - weapon.NextShot > EngineInfo.ToTicks(SecondsSinceShot))
            {
                continue;
            }

            var otherTag = (BipedTag)_world.Objects.GetDefinition(other.Object);
            Vector3 eye = _world.Objects.Get(other.Object).Position + new Vector3(0, BipedSystem.FindEyeOffset(other, otherTag), 0);
            Vector3 aim = Vector3.Transform(-Vector3.UnitZ, BipedSystem.AimRotation(other));
            float along = Vector3.Dot(place - eye, aim);
            if (along <= 0 || along > LineOfFireReach)
            {
                continue;
            }

            // How near the line passes to it, standing, treated as an upright post.
            Vector3 gap = eye + aim * along - place;
            if (new Vector2(gap.X, gap.Z).Length() < tag.Size.X / 2 + FriendMargin && MathF.Abs(gap.Y) < tag.Size.Y / 2 + FriendMargin)
            {
                return true;
            }
        }

        return false;
    }

    // ---- Melee ----

    /// <summary>How much of its melee's reach an actor closes to before it swings, and how far its enemy may move before it finds a new way to them.</summary>
    private const float MeleeShare = 0.8f;
    private const float MeleeSlack = 1;

    /// <summary>
    /// Has an actor run at an enemy that has come within its rank's melee range and
    /// strike them, as in Halo: Combat Evolved. It gives up if they get beyond the
    /// abort range or it has chased for too long, and then waits before trying again.
    /// The blow itself is the biped's, the same as a player's.
    /// </summary>
    /// <returns>True while it is running in or swinging, and should do nothing else.</returns>
    public bool Melee(ref ActorData actor, ref BipedData biped, BipedTag body, ActorVariantTag variant, ActorTag tag, Vector3 eye, in Prop prop)
    {
        float starts = actor.IsEnraged && variant.BerserkMeleeRange > 0 ? variant.BerserkMeleeRange : variant.MeleeRange;
        float aborts = actor.IsEnraged && variant.BerserkMeleeAbortRange > 0 ? variant.BerserkMeleeAbortRange : variant.MeleeAbortRange;
        float reach = starts > 0 ? _world.Bipeds.FindMeleeReach(biped.Object) : 0;
        if (reach <= 0)
        {
            (actor.MeleeEnd, actor.MeleeLeap) = (0, MeleeLeap.None);
            return false;
        }

        Vector3 place = _world.Objects.Get(biped.Object).Position;
        Vector3 enemy = _world.At(prop.Position);
        float distance = Vector3.Distance(place, enemy);
        if (actor.MeleeEnd == 0)
        {
            if (distance > starts || _world.Tick < actor.NextMelee)
            {
                return false;
            }

            // Whether it leaps is decided once, as it sets off. One that cannot leap does not roll for it.
            actor.MeleeEnd = _world.Tick + Math.Max(EngineInfo.ToTicks(tag.MeleeChargeTime), 1);
            actor.MeleeLeap = tag.MeleeLeapVelocity > 0 && tag.MeleeLeapRange.Max > 0 && !body.Flies
                && _world.State.Random.NextUnit() < tag.MeleeLeapChance ? MeleeLeap.Wanted : MeleeLeap.None;
        }
        else if (distance > Math.Max(aborts, starts) || _world.Tick >= actor.MeleeEnd)
        {
            EndMelee(ref actor, biped, tag);
            return false;
        }

        // It has no use for a firing position while it does this, so someone else can have it.
        (actor.Action, actor.Position) = (ActorAction.Charge, 0);
        ActorSystem.Face(ref biped, body, eye, enemy);
        float theirRadius = _world.Objects.Exists(prop.Unit) && _world.Objects.GetDefinition(prop.Unit) is BipedTag theirs ? theirs.Radius : body.Radius;
        if (distance <= (tag.MeleeFudgeFactor > 0 ? Math.Min(body.Radius + theirRadius + tag.MeleeFudgeFactor, reach) : reach * MeleeShare))
        {
            // It swings on the run, since a blow is harder the faster whoever throws it is going.
            biped.Buttons |= PlayerButtons.Melee;
            EndMelee(ref actor, biped, tag);
            return true;
        }

        if (actor.MeleeLeap == MeleeLeap.InAir)
        {
            if (biped.IsOnGround == 0)
            {
                // In the air there is nothing to do but wait to come within reach.
                return true;
            }

            // It came down short, and runs the rest of the way.
            actor.MeleeLeap = MeleeLeap.None;
        }

        float across = new Vector2(enemy.X - place.X, enemy.Z - place.Z).Length();
        if (actor.MeleeLeap == MeleeLeap.Wanted && biped.IsOnGround != 0 && across > 0.1f
            && distance >= tag.MeleeLeapRange.Min && distance <= tag.MeleeLeapRange.Max)
        {
            // Off the ground at its leaping speed, and as high as lands it on its enemy, or less for a flatter leap.
            float time = across / tag.MeleeLeapVelocity;
            float up = (enemy.Y - place.Y) / time + tag.MeleeLeapBallistic * _world.Level.Physics.Gravity * time / 2;
            Vector3 along = new Vector3(enemy.X - place.X, 0, enemy.Z - place.Z) / across;
            _world.Navigation.Halt(biped.Object);
            _world.Bipeds.Launch(biped.Object, along * tag.MeleeLeapVelocity + new Vector3(0, Math.Max(up, 0), 0));
            _world.Bipeds.PlayOver(biped.Object, AnimationAction.Leap);
            actor.MeleeLeap = MeleeLeap.InAir;
            return true;
        }

        ref readonly Navigation.WalkData walk = ref _world.Navigation.Get(biped.Object);
        if ((walk.State != Navigation.WalkState.Walking || Vector3.Distance(_world.At(walk.Goal), _world.At(prop.Position)) > MeleeSlack)
            && _world.Navigation.Walk(biped.Object, _world.At(prop.Position)))
        {
            _world.Navigation.SetKeepsFacing(biped.Object, true);
        }

        return true;
    }

    /// <summary>
    /// Ends an actor's run at an enemy, and sets when it may next try. For the
    /// player's enemies the wait is changed by the difficulty, as in Halo: Combat Evolved.
    /// </summary>
    public void EndMelee(ref ActorData actor, in BipedData biped, ActorTag tag)
    {
        float delay = _world.Actors.Allegiances.AreEnemies(biped.Team, Team.Player)
            ? _world.Level.Globals.FindMeleeDelay(_world.Difficulty, tag.MeleeAttackDelay) : tag.MeleeAttackDelay;
        (actor.MeleeEnd, actor.MeleeLeap, actor.NextMelee) = (0, MeleeLeap.None, _world.Tick + EngineInfo.ToTicks(delay));
    }

    // ---- Getting away from grenades and vehicles ----

    /// <summary>
    /// Looks out for grenades, and runs if one is too close. Failing that, looks out
    /// for a vehicle that is about to run it over, and steps out of its way. Returns
    /// true while it is running.
    /// </summary>
    public bool Avoid(ref ActorData actor, in BipedData biped, ActorTag tag, Vector3 place, int slot)
    {
        ref AttackData attack = ref actor.Attack;
        float radius = ((BipedTag)_world.Objects.GetDefinition(biped.Object)).Radius;

        // A grenade stops being a danger when it has gone off. A vehicle does when it is no longer coming.
        if (!_world.Objects.Exists(attack.Danger)
            || (_world.Objects.Get(attack.Danger).Type == ObjectType.Vehicle
                && !_world.Vehicles.IsBearingDownOn(attack.Danger, place, radius, out _)))
        {
            (attack.Danger, attack.IsRunning) = (DatumHandle.None, 0);
        }

        if (attack.Danger.IsNone && (_world.Tick + slot) % TicksPerLook == 0)
        {
            attack.Danger = FindDanger(biped, place);

            // It only decides once about each, so brave ones stay brave.
            attack.IsRunning = !attack.Danger.IsNone && _world.State.Random.NextUnit() < tag.DiveFromGrenadeChance
                && TryRun(biped, place, attack.Danger) ? 1 : 0;
            if (attack.IsRunning != 0)
            {
                _actors.Speech.Say(biped.Object, DialogueSlot.GrenadeSighted);

                // It throws itself the way it is going, which is wherever it found to run to.
                Dive(
                    biped, _world.Navigation.FindGoal(biped.Object) ?? place + (place - _world.Objects.Get(attack.Danger).Position),
                    (tag.Flags & ActorFlags.DiveOffLedges) != 0);
            }
            else if (attack.Danger.IsNone && !biped.IsSeated)
            {
                attack.Danger = FindVehicle(place, radius, out Vector3 aside);
                attack.IsRunning = !attack.Danger.IsNone && _world.State.Random.NextUnit() < tag.NoticeVehicleChance
                    && _world.Navigation.TryFindPlace(biped.Object, aside, out Vector3 found) && _world.Navigation.Walk(biped.Object, found) ? 1 : 0;
            }
        }

        return attack.IsRunning != 0;
    }

    /// <summary>How fast an actor throws itself when it dives, as a share of its running speed, and how fast upwards, in meters a second.</summary>
    private const float DiveSpeed = 1.3f;
    private const float DiveLift = 2.2f;

    /// <summary>Nearer than this to where it is going, an actor just steps there.</summary>
    private const float ShortestDive = 1.5f;

    /// <summary>
    /// Throws an actor towards somewhere: off the ground and through the air for a
    /// couple of meters, with its dive clip for that way, if it has one. It then runs
    /// the rest. Halo's actors dive from grenades and into cover, and have a clip for
    /// ahead and for each side. How far and how fast is ours.
    ///
    /// It only dives where it will come down on ground it could have walked to, so
    /// nobody dives off a ledge, unless it has Halo's flag for those who may. A flyer,
    /// someone in a seat and someone already in the air do not dive.
    /// </summary>
    /// <param name="mayLeaveGround">True for one that dives off ledges.</param>
    internal void Dive(in BipedData biped, Vector3 toward, bool mayLeaveGround = false)
    {
        var body = (BipedTag)_world.Objects.GetDefinition(biped.Object);
        Vector3 place = _world.Objects.Get(biped.Object).Position;
        Vector3 to = new(toward.X - place.X, 0, toward.Z - place.Z);
        float distance = to.Length();
        if (body.Flies || biped.IsSeated || biped.IsOnGround == 0 || biped.IsDead || distance < ShortestDive)
        {
            return;
        }

        to /= distance;
        float speed = body.RunSpeed * DiveSpeed;
        float inAir = 2 * DiveLift / Math.Max(_world.Level.Physics.Gravity, 0.1f);
        // Where its feet would come down, which has to be ground it could walk on, at about the height it is at now.
        float reach = Math.Min(speed * inAir, distance);
        Vector3 landing = place + to * reach - new Vector3(0, body.Size.Y / 2, 0);
        bool landsOnGround = _world.Navigation.TryFindPlace(biped.Object, landing, out Vector3 found)
            && new Vector2(found.X - landing.X, found.Z - landing.Z).Length() <= 0.75f && MathF.Abs(found.Y - landing.Y) <= 0.6f;
        if ((!landsOnGround && !mayLeaveGround)
            || RayCaster.Cast(_world, place, to, reach + body.Radius, RayTarget.Solid, body.Radius * 0.5f, biped.Object) is not null)
        {
            // Nowhere to come down, or something in the way. It runs.
            return;
        }

        // Which clip depends on which way it goes, against the way it faces.
        Vector3 ahead = new(-MathF.Sin(biped.Yaw), 0, -MathF.Cos(biped.Yaw));
        Vector3 right = new(MathF.Cos(biped.Yaw), 0, -MathF.Sin(biped.Yaw));
        (float forward, float across) = (Vector3.Dot(to, ahead), Vector3.Dot(to, right));
        AnimationAction clip = forward >= MathF.Abs(across) ? AnimationAction.DiveFront : across < 0 ? AnimationAction.DiveLeft : AnimationAction.DiveRight;
        _world.Bipeds.Launch(biped.Object, to * speed + new Vector3(0, DiveLift, 0));
        _world.Bipeds.PlayOver(biped.Object, clip);
    }

    /// <summary>The first vehicle that is about to run over someone standing at a place, or none.</summary>
    /// <param name="aside">Where to go to be out of its way.</param>
    private DatumHandle FindVehicle(Vector3 place, float radius, out Vector3 aside)
    {
        aside = Vector3.Zero;
        foreach (DatumHandle details in _world.State.Vehicles)
        {
            DatumHandle vehicle = _world.State.Vehicles.Get(details).Object;
            if (_world.Vehicles.IsBearingDownOn(vehicle, place, radius, out aside))
            {
                return vehicle;
            }
        }

        return DatumHandle.None;
    }

    private DatumHandle FindDanger(in BipedData biped, Vector3 place)
    {
        DatumHandle nearest = DatumHandle.None;
        float nearestDistance = float.MaxValue;
        foreach (DatumHandle details in _world.State.Projectiles)
        {
            ref readonly ProjectileData projectile = ref _world.State.Projectiles.Get(details);
            float radius = ((ProjectileTag)_world.Objects.GetDefinition(projectile.Object)).DangerRadius;
            float distance = Vector3.Distance(_world.Objects.Get(projectile.Object).Position, place);

            // One that has just left its own hand is on its way somewhere else.
            bool isOwn = projectile.Owner == biped.Object && projectile.HasBounced == 0;
            if (!isOwn && distance < radius && distance < nearestDistance)
            {
                (nearest, nearestDistance) = (projectile.Object, distance);
            }
        }

        return nearest;
    }

    /// <summary>Sets off for somewhere out of reach: straight away from it if possible, or else off to one side.</summary>
    private bool TryRun(in BipedData biped, Vector3 place, DatumHandle danger)
    {
        Vector3 center = _world.Objects.Get(danger).Position;
        float reach = ((ProjectileTag)_world.Objects.GetDefinition(danger)).DangerRadius + 1;
        Vector3 away = place - center;
        float angle = new Vector2(away.X, away.Z).Length() < 0.1f ? biped.Yaw : MathF.Atan2(away.X, away.Z);
        for (int step = 0; step < 7; step++)
        {
            float turned = angle + (step % 2 == 0 ? -1 : 1) * ((step + 1) / 2) * (MathF.PI / 4);
            Vector3 spot = center + new Vector3(MathF.Sin(turned), 0, MathF.Cos(turned)) * reach;
            spot.Y = place.Y;
            if (_world.Navigation.TryFindPlace(biped.Object, spot, out Vector3 found) && Vector3.Distance(found, center) >= reach - 1
                && _world.Navigation.Walk(biped.Object, found))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What to multiply an actor's usual way of shooting by.</summary>
    private readonly record struct Pattern(float Duration, float Separation, float Rate, float Error);
}
