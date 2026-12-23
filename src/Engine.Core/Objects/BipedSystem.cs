using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// Walks, aims and fires for every biped. Each does whatever its controls say, and
/// it makes no difference who set them: the player now, AI later.
/// </summary>
public sealed class BipedSystem
{
    private const float PickUpReach = 2.2f;
    private const float ThrowStrength = 4;

    /// <summary>Where a held weapon sits, seen from the eyes: right, up and back.</summary>
    internal static readonly Vector3 HandPosition = new(0.2f, -0.24f, -0.6f);

    /// <summary>How soon after one grenade the next can be thrown.</summary>
    internal const float SecondsBetweenGrenades = 0.8f;

    /// <summary>Slower than this, in meters a second, a biped counts as standing still when its clip is picked.</summary>
    private const float SlowestMove = 0.5f;

    /// <summary>The weapon label a biped with nothing in hand looks for among its clips.</summary>
    private const string Unarmed = "unarmed";

    /// <summary>How far to each side of its middle a biped's feet come down, as a share of its radius.</summary>
    private const float FootSpread = 0.4f;

    private readonly World _world;

    internal BipedSystem(World world) => _world = world;

    private DatumPool<BipedData> Pool => _world.State.Bipeds;

    /// <summary>The rest of a biped's state.</summary>
    public BipedData Get(DatumHandle biped) => Pool.Get(_world.Objects.Get(biped).Details);

    /// <summary>The weapon in a biped's hands, with its tag, or null if it has none.</summary>
    public (WeaponData Data, WeaponTag Tag)? GetWeapon(DatumHandle biped)
    {
        DatumHandle weapon = Get(biped).Weapon;
        return weapon.IsNone
            ? null
            : (_world.State.Weapons.Get(_world.Objects.Get(weapon).Details), (WeaponTag)_world.Objects.GetDefinition(weapon));
    }

    /// <summary>How far a biped's eyes are above its middle.</summary>
    public static float EyeOffset(BipedTag tag) => Math.Min(tag.EyeHeight, tag.Size.Y) - tag.Size.Y / 2;

    /// <summary>Which way something looks, in radians.</summary>
    internal static (float Yaw, float Pitch) FindLook(Quaternion rotation)
    {
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        return (MathF.Atan2(-forward.X, -forward.Z), MathF.Asin(Math.Clamp(forward.Y, -1, 1)));
    }

    internal static Quaternion AimRotation(in BipedData biped) => Quaternion.CreateFromYawPitchRoll(biped.Yaw, biped.Pitch, 0);

    /// <summary>Where the end of a held weapon's barrel is, seen from the eyes.</summary>
    internal static Vector3 FindBarrel(WeaponTag weapon) => HandPosition - new Vector3(0, 0, weapon.Size.Z / 2);

    /// <summary>The most health and shield a biped can have. Its rank can change what its tag says.</summary>
    public (float Health, float Shield) FindVitality(DatumHandle handle)
    {
        var tag = (BipedTag)_world.Objects.GetDefinition(handle);
        ref readonly ActorData actor = ref _world.Actors.Get(handle);
        ActorVariantTag? variant = actor.IsActive ? _world.Actors.GetTags(actor).Variant : null;
        float health = variant?.BodyVitality > 0 ? variant.BodyVitality : tag.Health;
        float shield = variant?.ShieldVitality > 0 ? variant.ShieldVitality : tag.Shield;
        if (IsScaled(handle, out bool isFriend))
        {
            health *= _world.Level.Globals.FindVitality(_world.Difficulty, isFriend);
            shield *= _world.Level.Globals.FindShield(_world.Difficulty, isFriend);
        }

        return (health, shield);
    }

    /// <summary>
    /// True for a biped that the difficulty changes: only actors, never a player
    /// and never a biped placed by itself, as in Halo.
    /// </summary>
    /// <param name="isFriend">True if it is on the player's side.</param>
    private bool IsScaled(DatumHandle handle, out bool isFriend)
    {
        isFriend = false;
        if (!_world.Objects.Exists(handle) || _world.Objects.Get(handle).Type != ObjectType.Biped || !_world.Actors.Get(handle).IsActive)
        {
            return false;
        }

        isFriend = !Senses.AreEnemies(Get(handle).Team, Team.Player);
        return true;
    }

    /// <summary>How many times as much a biped's shots hurt because of the difficulty.</summary>
    internal float FindDamageScale(DatumHandle handle) =>
        IsScaled(handle, out bool isFriend) ? _world.Level.Globals.FindDamage(_world.Difficulty, isFriend) : 1;

    /// <summary>The side a biped is on, or none if it is gone or is not a biped.</summary>
    internal Team FindTeam(DatumHandle handle) =>
        _world.Objects.Exists(handle) && _world.Objects.Get(handle).Type == ObjectType.Biped ? Get(handle).Team : Team.None;

    /// <summary>Gives a new biped the weapons its tag says it starts with.</summary>
    /// <param name="instead">A weapon to have in its hands instead of that one, or null.</param>
    internal void Equip(DatumHandle handle, TagSlot? instead)
    {
        var tag = (BipedTag)_world.Objects.GetDefinition(handle);
        DatumHandle weapon = Make(instead ?? tag.Weapon.Slot);
        DatumHandle spare = Make(tag.SecondWeapon.Slot);
        ref BipedData biped = ref Pool.Get(_world.Objects.Get(handle).Details);
        (biped.Weapon, biped.SpareWeapon) = weapon.IsNone ? (spare, weapon) : (weapon, spare);

        DatumHandle Make(TagSlot? slot)
        {
            if (slot is null)
            {
                return DatumHandle.None;
            }

            DatumHandle made = _world.Objects.Create(
                _world.Level.FindDefinition(slot), _world.Objects.Get(handle).Position, Quaternion.Identity);
            if (!made.IsNone)
            {
                Hold(made, handle);
            }

            return made;
        }
    }

    internal void Update()
    {
        foreach (DatumHandle details in Pool)
        {
            ref BipedData biped = ref Pool.Get(details);
            var tag = (BipedTag)_world.Objects.GetDefinition(biped.Object);
            ForgetLostWeapons(ref biped);
            Recharge(ref biped, tag);
            Move(ref biped, tag);
            MakeRunningNoise(biped, tag, details.Index);
            UseWeapons(ref biped, tag);
            CarryWeapons(biped, tag);
            Animate(ref biped, tag);
            StepFeet(biped, tag);
            biped.LastButtons = biped.Buttons;
        }
    }

    /// <summary>
    /// Picks the clip for what a biped is doing. Which clip and since when is all that
    /// is kept: where its bones are is worked out when it is drawn, and never here.
    /// </summary>
    private void Animate(ref BipedData biped, BipedTag tag)
    {
        if (tag.AnimationGraph.Tag is not AnimationGraphTag graph)
        {
            return;
        }

        // Which way it is going compared with the way it faces.
        var forward = new Vector2(-MathF.Sin(biped.Yaw), -MathF.Cos(biped.Yaw));
        var going = new Vector2(biped.Velocity.X, biped.Velocity.Z);
        float along = Vector2.Dot(going, forward);
        float across = Vector2.Dot(going, new Vector2(-forward.Y, forward.X));
        AnimationAction action = biped.IsOnGround == 0 ? AnimationAction.Airborne
            : going.Length() < SlowestMove ? AnimationAction.Idle
            : MathF.Abs(along) >= MathF.Abs(across) ? along > 0 ? AnimationAction.MoveFront : AnimationAction.MoveBack
            : across > 0 ? AnimationAction.MoveRight : AnimationAction.MoveLeft;
        int clip = graph.Find(AnimationGraphTag.Standing, FindLabel(biped), action) + 1;
        if (clip != biped.Animation)
        {
            (biped.LastAnimation, biped.LastAnimationStart) = (biped.Animation, biped.AnimationStart);
            (biped.Animation, biped.AnimationStart) = (clip, _world.Tick);
        }
    }

    /// <summary>
    /// Makes the biped's footstep effect each time its clip brings a foot down, as Halo
    /// does from the foot frames of an animation. Only which frame the clip is on is
    /// asked. Where the foot really is belongs to drawing, so the effect goes under
    /// that side of the body.
    /// </summary>
    private void StepFeet(in BipedData biped, BipedTag tag)
    {
        if (tag.Footsteps.Slot is not TagSlot effect || biped.IsOnGround == 0 || biped.Animation <= 0
            || tag.AnimationGraph.Tag is not AnimationGraphTag graph || biped.Animation > graph.Animations.Count)
        {
            return;
        }

        int ticks = _world.Tick - biped.AnimationStart;
        AnimationClip clip = graph.Animations[biped.Animation - 1];
        bool left = graph.Passes(biped.Animation - 1, clip.LeftFootFrameIndex, ticks);
        bool right = graph.Passes(biped.Animation - 1, clip.RightFootFrameIndex, ticks);
        if (!left && !right)
        {
            return;
        }

        Vector3 ground = _world.Objects.Get(biped.Object).Position - new Vector3(0, tag.Height / 2, 0);
        Vector3 side = new Vector3(MathF.Cos(biped.Yaw), 0, -MathF.Sin(biped.Yaw)) * (tag.Radius * FootSpread);
        if (left)
        {
            _world.Effects.Create(effect, ground - side, Vector3.UnitY);
        }

        if (right)
        {
            _world.Effects.Create(effect, ground + side, Vector3.UnitY);
        }
    }

    /// <summary>Lays a clip over whatever a biped is playing, if its character has one for that. It plays once.</summary>
    internal void PlayOver(DatumHandle biped, AnimationAction action)
    {
        if (_world.Objects.Exists(biped) && _world.Objects.Get(biped).Type == ObjectType.Biped)
        {
            PlayOver(ref Pool.Get(_world.Objects.Get(biped).Details), (BipedTag)_world.Objects.GetDefinition(biped), action);
        }
    }

    private void PlayOver(ref BipedData biped, BipedTag tag, AnimationAction action)
    {
        if (tag.AnimationGraph.Tag is AnimationGraphTag graph)
        {
            // Unlike the clip underneath, nothing else will do in its place.
            int clip = graph.FindExactly(AnimationGraphTag.Standing, FindLabel(biped), action);
            (biped.Overlay, biped.OverlayStart) = clip < 0 ? (biped.Overlay, biped.OverlayStart) : (clip + 1, _world.Tick);
        }
    }

    /// <summary>Which of a character's sets of clips goes with what a biped has in hand.</summary>
    private string FindLabel(in BipedData biped) =>
        biped.Weapon.IsNone ? Unarmed : ((WeaponTag)_world.Objects.GetDefinition(biped.Weapon)).Label;

    /// <summary>Turns a biped to look some way, no faster than it is able to.</summary>
    /// <param name="yaw">In radians, like <paramref name="pitch"/>.</param>
    internal static void Turn(ref BipedData biped, BipedTag tag, float yaw, float pitch)
    {
        float most = tag.TurnSpeed * (MathF.PI / 180) * EngineInfo.SecondsPerTick;
        float turn = MathF.IEEERemainder(yaw - biped.Yaw, MathF.Tau);
        biped.Yaw = MathF.IEEERemainder(biped.Yaw + Math.Clamp(turn, -most, most), MathF.Tau);
        biped.Pitch += Math.Clamp(pitch - biped.Pitch, -most, most);
    }

    /// <summary>Hurts a biped by a plain amount, with nothing known about what did it.</summary>
    /// <param name="attacker">Whoever did it, or none if that is not clear.</param>
    internal void Hurt(DatumHandle handle, float damage, Vector3 push, DatumHandle attacker) =>
        Hurt(handle, new DamageHit { Amount = damage, Push = push, Attacker = attacker, Team = FindTeam(attacker) });

    /// <summary>
    /// Hurts a biped, and removes it if that was too much. The steps and their
    /// order are Halo: Combat Evolved's: the part that was hit, then the shield,
    /// then the body. Two things differ from it. What breaks through a shield is
    /// counted as it was before the shield's own multipliers, so those are not
    /// applied to the body as well. And a biped dies when its health reaches 0,
    /// not only when it goes below.
    /// </summary>
    internal void Hurt(DatumHandle handle, in DamageHit hit)
    {
        ref BipedData biped = ref Pool.Get(_world.Objects.Get(handle).Details);
        var tag = (BipedTag)_world.Objects.GetDefinition(handle);
        biped.Velocity += hit.Push / tag.Mass;
        if (hit.Amount <= 0)
        {
            return;
        }

        // The part that was hit. An explosion, or anything else that lands nowhere in particular, has a part of its own.
        float feet = _world.Objects.Get(handle).Position.Y - tag.Size.Y / 2;
        BipedMaterial? part = hit.IsDirect ? tag.FindMaterial(hit.Point.Y - feet) : tag.FindIndirectMaterial();
        DamageEffectTag? effect = hit.Effect;
        bool isFriendly = hit.Team != Team.None && !Senses.AreEnemies(hit.Team, biped.Team);
        (float mostHealth, float mostShield) = FindVitality(handle);

        // The shield. A part can let some of a hit past it, but not a hit from a friend.
        float shieldBefore = biped.Shield;
        float left = hit.Amount;
        if (mostShield > 0 && effect?.Has(DamageFlags.SkipsShields) != true)
        {
            float atShield = isFriendly ? hit.Amount : (1 - (part?.ShieldLeak ?? 0)) * hit.Amount;
            if (biped.Shield > 0)
            {
                float scale = (part?.ShieldDamageMultiplier ?? 1) * (effect?.FindModifier(tag.ShieldMaterial) ?? 1);
                float points = atShield * scale;
                left -= atShield;
                if (points <= biped.Shield)
                {
                    biped.Shield -= points;
                }
                else
                {
                    // The shield is gone, and what it could not take goes on to the body.
                    left += (points - biped.Shield) / scale;
                    biped.Shield = 0;
                }
            }

            if (atShield >= tag.MinimumStunDamage || biped.Shield <= 0)
            {
                biped.LastShieldHit = _world.Tick;
            }
        }

        // The body.
        float hurt = 0;
        if (effect?.Has(DamageFlags.OnlyHurtsShields) != true)
        {
            hurt = (part?.BodyDamageMultiplier ?? 1) * left * (effect?.FindModifier(part?.MaterialType ?? MaterialType.Flesh) ?? 1);
            hurt *= isFriendly ? 1 - tag.FriendlyDamageResistance : 1;

            // A headshot kills if anything at all got through. Never a player, as in Halo's campaign.
            if (hurt > 0 && part is { IsHead: true } && effect?.Has(DamageFlags.CanCauseHeadshots) == true
                && handle != _world.State.Player.Biped)
            {
                hurt = Math.Max(hurt, biped.Health);
            }

            biped.Health -= hurt;
        }

        bool wasFelt = biped.Shield < shieldBefore || hurt > 0;
        biped.LastHurt = wasFelt ? _world.Tick : biped.LastHurt;
        if (biped.Health > 0)
        {
            if (wasFelt)
            {
                // A hit that takes a quarter of its health at once is a bad one.
                _world.Actors.Speech.Say(handle, hurt <= 0 ? DialogueSlot.PainShield
                    : hurt >= mostHealth / 4 ? DialogueSlot.PainBodyMajor : DialogueSlot.PainBodyMinor);
            }

            _world.Actors.NoticePain(handle, hit.Attacker);
            return;
        }

        // One blow that takes half its health by itself makes for a louder end than the last of many small ones.
        Die(handle, hit.Attacker, isViolent: hurt >= mostHealth / 2);
    }

    /// <summary>Removes a biped as if it had died, whatever it is made of.</summary>
    internal void Kill(DatumHandle handle) => Die(handle, DatumHandle.None, isViolent: true);

    private void Die(DatumHandle handle, DatumHandle attacker, bool isViolent)
    {
        ref BipedData biped = ref Pool.Get(_world.Objects.Get(handle).Details);
        var tag = (BipedTag)_world.Objects.GetDefinition(handle);
        biped.Health = 0;
        _world.Actors.Speech.Say(handle, isViolent ? DialogueSlot.DeathViolent : DialogueSlot.DeathQuiet);
        if (attacker != handle && _world.Objects.Exists(attacker) && _world.Objects.Get(attacker).Type == ObjectType.Biped
            && Senses.AreEnemies(biped.Team, Get(attacker).Team))
        {
            _world.Actors.Speech.Say(attacker, DialogueSlot.KilledEnemy);
        }

        Vector3 position = _world.Objects.Get(handle).Position;
        Drop(ref biped, biped.Weapon, Vector3.Zero);
        Drop(ref biped, biped.SpareWeapon, Vector3.Zero);
        _world.Effects.Create(tag.DeathEffect.Slot, position, Vector3.UnitY);
        _world.Actors.NoticeDeath(handle);
        _world.Objects.Destroy(handle);
    }

    /// <summary>A script or an edit can remove a weapon that someone is holding.</summary>
    private void ForgetLostWeapons(ref BipedData biped)
    {
        biped.Weapon = _world.Objects.Exists(biped.Weapon) ? biped.Weapon : DatumHandle.None;
        biped.SpareWeapon = _world.Objects.Exists(biped.SpareWeapon) ? biped.SpareWeapon : DatumHandle.None;
    }

    private void Recharge(ref BipedData biped, BipedTag tag)
    {
        float most = FindVitality(biped.Object).Shield;
        if (biped.Shield < most && _world.Tick >= biped.LastShieldHit + EngineInfo.ToTicks(tag.ShieldDelay))
        {
            float rate = tag.ShieldRecharge
                * (IsScaled(biped.Object, out bool isFriend) ? _world.Level.Globals.FindRecharge(_world.Difficulty, isFriend) : 1);
            biped.Shield = Math.Min(biped.Shield + rate * EngineInfo.SecondsPerTick, most);
        }
    }

    private void Move(ref BipedData biped, BipedTag tag)
    {
        const float Tick = EngineInfo.SecondsPerTick;
        float gravity = _world.Level.Physics.Gravity;
        Vector3 ground = biped.IsOnGround != 0 ? _world.Physics.GetGroundVelocity(biped.Object) : Vector3.Zero;

        // Speed up, slow down or turn towards where it wants to go.
        Vector2 move = biped.Move * tag.RunSpeed;
        Vector3 wanted = Vector3.Transform(
            new Vector3(move.X, 0, -move.Y), Quaternion.CreateFromYawPitchRoll(biped.Yaw, 0, 0));
        Vector3 walking = biped.Velocity - ground;
        walking.Y = 0;
        Vector3 change = wanted - walking;
        float most = (biped.IsOnGround != 0 ? tag.Acceleration : tag.AirAcceleration) * Tick;
        if (biped.IsOnGround == 0 && biped.Move == Vector2.Zero)
        {
            // Letting go in the air keeps you flying the way you were.
            change = Vector3.Zero;
        }

        if (change.Length() > most)
        {
            change = Vector3.Normalize(change) * most;
        }

        walking += change;
        bool jumps = biped.IsOnGround != 0 && IsPressed(biped, PlayerButtons.Jump);
        bool isRising = biped.Velocity.Y - ground.Y > 0.1f;
        float up = jumps ? ground.Y + MathF.Sqrt(2 * gravity * tag.JumpHeight)
            : biped.IsOnGround != 0 && !isRising ? ground.Y
            : biped.Velocity.Y;
        Vector3 velocity = new(walking.X + ground.X, up - gravity * Tick, walking.Z + ground.Z);
        if (velocity.Length() > _world.Level.Physics.MaxSpeed)
        {
            velocity = Vector3.Normalize(velocity) * _world.Level.Physics.MaxSpeed;
        }

        ref ObjectData data = ref _world.State.Objects.Get(biped.Object);
        Vector3 before = data.Position;
        (data.Position, bool isOnGround) = _world.Physics.Walk(
            biped.Object, velocity, sticksToGround: biped.IsOnGround != 0 && !jumps && !isRising);
        data.Rotation = Quaternion.CreateFromYawPitchRoll(biped.Yaw, 0, 0);

        // Walking into something stops it, so the speed it keeps is the speed it really went. On the
        // ground its height follows the floor, and climbing a step must not count as flying upwards.
        Vector3 moved = (data.Position - before) / Tick;
        biped.Velocity = new Vector3(
            Slowest(velocity.X, moved.X),
            isOnGround && !jumps && !isRising ? ground.Y : Slowest(velocity.Y, moved.Y),
            Slowest(velocity.Z, moved.Z));
        biped.IsOnGround = isOnGround && !jumps ? 1 : 0;

        // Never faster than it meant to go, or being nudged out of a wall would fling it.
        static float Slowest(float meant, float went) =>
            meant * went <= 0 ? 0 : MathF.Abs(went) < MathF.Abs(meant) ? went : meant;
    }

    /// <summary>
    /// Running can be heard by actors. Stopping, or being in the air, cannot. This is
    /// what they hear, at a steady beat whatever the character looks like. The steps a
    /// person hears come from the clips. See <see cref="StepFeet"/>.
    /// </summary>
    private void MakeRunningNoise(in BipedData biped, BipedTag tag, int slot)
    {
        const int TicksPerStep = 20;
        var pace = new Vector2(biped.Velocity.X, biped.Velocity.Z);
        if ((_world.Tick + slot) % TicksPerStep == 0 && biped.IsOnGround != 0 && pace.Length() > tag.RunSpeed / 2)
        {
            _world.Actors.MakeNoise(
                tag.ConstantSoundVolume, _world.Objects.Get(biped.Object).Position, biped.Object, isAtSource: true);
        }
    }

    // ---- Weapons ----

    private void UseWeapons(ref BipedData biped, BipedTag tag)
    {
        if (IsPressed(biped, PlayerButtons.SwapWeapon) && !biped.SpareWeapon.IsNone)
        {
            StopReloading(biped.Weapon);
            (biped.Weapon, biped.SpareWeapon) = (biped.SpareWeapon, biped.Weapon);
            MakeWeaponEffect(biped, tag, ((WeaponTag)_world.Objects.GetDefinition(biped.Weapon)).ReadyEffect);
        }

        // The player is shown what the button would do, so that is worked out whether it is pressed or not.
        bool isPlayer = biped.Object == _world.State.Player.Biped;
        if (isPlayer || IsPressed(biped, PlayerButtons.PickUp))
        {
            DatumHandle inReach = FindWeaponInReach(biped);
            if (IsPressed(biped, PlayerButtons.PickUp))
            {
                PickUp(ref biped, tag, inReach);
                inReach = DatumHandle.None;
            }

            if (isPlayer)
            {
                _world.State.Hud.ActionWeapon = inReach;
            }
        }

        ActorVariantTag? mind = _world.Actors.FindMind(biped.Object);
        if ((biped.Buttons & PlayerButtons.Grenade) != 0 && biped.Grenades > 0 && _world.Tick >= biped.NextGrenade
            && (mind?.GrenadeType.Slot ?? tag.Grenade.Slot) is TagSlot grenade)
        {
            biped.Grenades -= mind is not null && (mind.Flags & ActorVariantFlags.HasUnlimitedGrenades) != 0 ? 0 : 1;
            biped.NextGrenade = _world.Tick + EngineInfo.ToTicks(SecondsBetweenGrenades);
            PlayOver(ref biped, tag, AnimationAction.ThrowGrenade);
            if (mind is not null)
            {
                // Actors work out exactly how to throw it.
                Vector3 thrown = _world.Actors.Get(biped.Object).Attack.Throw;
                float speed = thrown.Length();
                _world.Projectiles.Fire(grenade, biped.Object, FindEye(biped, tag), thrown / speed, speed);
            }
            else
            {
                // Thrown a little upwards, as people do.
                Quaternion aim = Quaternion.CreateFromYawPitchRoll(
                    biped.Yaw, Math.Min(biped.Pitch + 0.15f, MathF.PI / 2), 0);
                _world.Projectiles.Fire(grenade, biped.Object, FindEye(biped, tag), Vector3.Transform(-Vector3.UnitZ, aim));
            }
        }

        if (!biped.Weapon.IsNone)
        {
            UseHeldWeapon(biped, tag, mind);
        }
    }

    /// <param name="mind">The rank of the actor using it, or null for a player.</param>
    private void UseHeldWeapon(in BipedData biped, BipedTag tag, ActorVariantTag? mind)
    {
        ref WeaponData weapon = ref _world.State.Weapons.Get(_world.Objects.Get(biped.Weapon).Details);
        var weaponTag = (WeaponTag)_world.Objects.GetDefinition(biped.Weapon);

        // It gets less accurate for as long as it keeps firing, and settles between shots that are far apart.
        // The tick it is ready again still counts, because that is when the next shot of a burst comes.
        bool isFiring = _world.Tick <= weapon.NextShot && weapon.NextShot > 0 && weapon.ReloadDone == 0;
        float change = isFiring ? weaponTag.ErrorAccelerationTime : weaponTag.ErrorDecelerationTime;
        change = change > 0 ? EngineInfo.SecondsPerTick / change : 1;
        weapon.Error = Math.Clamp(weapon.Error + (isFiring ? change : -change), 0, 1);
        if (weapon.ReloadDone != 0)
        {
            if (_world.Tick < weapon.ReloadDone)
            {
                return;
            }

            // Actors never run out, or a long fight would end with everyone standing around.
            int missing = weaponTag.Magazine - weapon.Rounds;
            int loaded = mind is null ? Math.Min(missing, weapon.SpareRounds) : missing;
            weapon.Rounds += loaded;
            weapon.SpareRounds -= mind is null ? loaded : 0;
            weapon.ReloadDone = 0;
        }

        bool pullsTrigger = weaponTag.IsAutomatic
            ? (biped.Buttons & PlayerButtons.Fire) != 0
            : IsPressed(biped, PlayerButtons.Fire);
        bool wantsReload = IsPressed(biped, PlayerButtons.Reload) || (pullsTrigger && weapon.Rounds == 0);
        if (wantsReload && weapon.Rounds < weaponTag.Magazine && (weapon.SpareRounds > 0 || mind is not null))
        {
            weapon.ReloadDone = _world.Tick + Math.Max(EngineInfo.ToTicks(weaponTag.ReloadTime), 1);
            MakeWeaponEffect(biped, tag, weaponTag.ReloadingEffect);
            _world.Bipeds.PlayOver(biped.Object, AnimationAction.Reload1);
            return;
        }

        // A click for each pull of the trigger, however long it is held.
        if (weapon.Rounds == 0 && IsPressed(biped, PlayerButtons.Fire))
        {
            MakeWeaponEffect(biped, tag, weaponTag.EmptyEffect);
        }

        if (!pullsTrigger || weapon.Rounds == 0 || _world.Tick < weapon.NextShot
            || weaponTag.Projectile.Slot is not TagSlot projectile)
        {
            return;
        }

        weapon.Rounds--;
        weapon.NextShot = _world.Tick + Math.Max(EngineInfo.ToTicks(1 / weaponTag.ShotsPerSecond), 1);
        Vector3 eye = FindEye(biped, tag);
        Quaternion aim = AimRotation(biped);
        TagBounds error = weaponTag.ErrorAngle;
        float spread = mind?.ProjectileError > 0
            ? _world.Actors.Get(biped.Object).Attack.Error
            : Math.Max(error.Min + (error.Max - error.Min) * weapon.Error, weaponTag.MinimumError);
        float scale = mind?.WeaponDamageModifier > 0 ? mind.WeaponDamageModifier : 1;
        for (int i = 0; i < weaponTag.ProjectilesPerShot; i++)
        {
            _world.Projectiles.Fire(projectile, biped.Object, eye, Vector3.Transform(Scatter(spread), aim), damageScale: scale);
        }

        _world.Actors.MakeNoise(weaponTag.FiringNoise, eye, biped.Object, isAtSource: true);
        _world.Bipeds.PlayOver(biped.Object, AnimationAction.Fire1);
        _world.Effects.Create(
            weaponTag.FiringEffect.Slot,
            eye + Vector3.Transform(FindBarrel(weaponTag), aim),
            Vector3.Transform(-Vector3.UnitZ, aim));
    }

    /// <summary>Makes one of a weapon's effects where the biped holds it.</summary>
    private void MakeWeaponEffect(in BipedData biped, BipedTag tag, TagReference<EffectTag> effect)
    {
        if (effect.Slot is TagSlot slot)
        {
            Quaternion aim = AimRotation(biped);
            _world.Effects.Create(slot, FindEye(biped, tag) + Vector3.Transform(HandPosition, aim), Vector3.Transform(-Vector3.UnitZ, aim));
        }
    }

    /// <summary>A direction near straight ahead, evenly spread over a circle.</summary>
    private Vector3 Scatter(float degrees)
    {
        if (degrees <= 0)
        {
            return -Vector3.UnitZ;
        }

        ref SimulationRandom random = ref _world.State.Random;
        float off = MathF.Tan(degrees * (MathF.PI / 180)) * MathF.Sqrt(random.NextUnit());
        float around = MathF.Tau * random.NextUnit();
        return Vector3.Normalize(new Vector3(MathF.Cos(around) * off, MathF.Sin(around) * off, -1));
    }

    /// <summary>Takes the nearest weapon lying around, dropping the one in hand if both places are full.</summary>
    /// <summary>The nearest loose weapon a biped could pick up from where it stands, or none.</summary>
    private DatumHandle FindWeaponInReach(in BipedData biped)
    {
        Vector3 position = _world.Objects.Get(biped.Object).Position;
        DatumHandle nearest = DatumHandle.None;
        float nearestDistance = PickUpReach;
        foreach (DatumHandle details in _world.State.Weapons)
        {
            WeaponData weapon = _world.State.Weapons.Get(details);
            float distance = Vector3.Distance(position, _world.Objects.Get(weapon.Object).Position);
            if (weapon.Owner.IsNone && distance < nearestDistance)
            {
                (nearest, nearestDistance) = (weapon.Object, distance);
            }
        }

        return nearest;
    }

    /// <param name="nearest">What <see cref="FindWeaponInReach"/> found.</param>
    private void PickUp(ref BipedData biped, BipedTag tag, DatumHandle nearest)
    {
        if (nearest.IsNone)
        {
            return;
        }

        if (!biped.Weapon.IsNone && !biped.SpareWeapon.IsNone)
        {
            Vector3 forward = Vector3.Transform(-Vector3.UnitZ, AimRotation(biped));
            CarryWeapons(biped, tag);
            Drop(ref biped, biped.Weapon, forward * ThrowStrength + Vector3.UnitY);
        }
        else if (!biped.Weapon.IsNone)
        {
            StopReloading(biped.Weapon);
            biped.SpareWeapon = biped.Weapon;
        }

        Hold(nearest, biped.Object);
        biped.Weapon = nearest;
        MakeWeaponEffect(biped, tag, ((WeaponTag)_world.Objects.GetDefinition(nearest)).ReadyEffect);
    }

    /// <summary>Makes a weapon belong to a biped. It stops being a loose object until it is dropped.</summary>
    private void Hold(DatumHandle weapon, DatumHandle owner)
    {
        _world.Physics.Remove(weapon);
        _world.State.Weapons.Get(_world.Objects.Get(weapon).Details).Owner = owner;
    }

    private void Drop(ref BipedData biped, DatumHandle weapon, Vector3 velocity)
    {
        if (!_world.Objects.Exists(weapon))
        {
            return;
        }

        StopReloading(weapon);
        biped.Weapon = biped.Weapon == weapon ? DatumHandle.None : biped.Weapon;
        biped.SpareWeapon = biped.SpareWeapon == weapon ? DatumHandle.None : biped.SpareWeapon;
        if (!_world.Physics.HasRoomFor(ObjectType.Weapon))
        {
            _world.Objects.Destroy(weapon);
            return;
        }

        _world.State.Weapons.Get(_world.Objects.Get(weapon).Details).Owner = DatumHandle.None;
        _world.Physics.Add(weapon);
        _world.Physics.SetVelocity(weapon, biped.Velocity + velocity, Vector3.Zero);
    }

    private void StopReloading(DatumHandle weapon)
    {
        if (!weapon.IsNone)
        {
            _world.State.Weapons.Get(_world.Objects.Get(weapon).Details).ReloadDone = 0;
        }
    }

    /// <summary>Keeps carried weapons with whoever is carrying them.</summary>
    private void CarryWeapons(in BipedData biped, BipedTag tag)
    {
        ref readonly ObjectData body = ref _world.State.Objects.Get(biped.Object);
        if (!biped.Weapon.IsNone)
        {
            Quaternion aim = AimRotation(biped);
            ref ObjectData weapon = ref _world.State.Objects.Get(biped.Weapon);
            weapon.Position = FindEye(biped, tag) + Vector3.Transform(HandPosition, aim);
            weapon.Rotation = aim;
        }

        if (!biped.SpareWeapon.IsNone)
        {
            ref ObjectData spare = ref _world.State.Objects.Get(biped.SpareWeapon);
            spare.Position = body.Position + Vector3.Transform(new Vector3(0, 0.2f, tag.Radius), body.Rotation);
            spare.Rotation = body.Rotation * Quaternion.CreateFromYawPitchRoll(MathF.PI / 2, 0, 0.9f);
        }
    }

    private Vector3 FindEye(in BipedData biped, BipedTag tag) =>
        _world.Objects.Get(biped.Object).Position + new Vector3(0, EyeOffset(tag), 0);

    /// <summary>True only on the tick a button goes down.</summary>
    private static bool IsPressed(in BipedData biped, PlayerButtons button) =>
        (biped.Buttons & ~biped.LastButtons & button) != 0;
}
