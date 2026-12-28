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

    /// <summary>When a melee's blow lands and when the hands are free again, for a weapon with no clip to say.</summary>
    private const float MeleeHitSeconds = 0.15f;
    private const float MeleeBusySeconds = 0.75f;

    /// <summary>After this long in the air a melee is as hard as it gets: this many times a running one's share of the damage.</summary>
    private const float MeleeJumpSeconds = 0.5f;
    private const float MeleeJumpStrength = 1.5f;

    /// <summary>A lunge stops pulling once the target is within this share of the weapon's reach.</summary>
    private const float LungeStopsAt = 0.6f;

    /// <summary>How far a melee reaches with nothing in hand: what a weapon's tag says when nobody has changed it.</summary>
    private static readonly WeaponTag BareHands = new();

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

    /// <summary>
    /// The weapon a biped would fire now, or none. On foot that is the one in its
    /// hands. In a gunner's seat it is the vehicle's, and in any other seat it is
    /// the one in its hands only if the seat allows that.
    /// </summary>
    internal DatumHandle FindWeaponInUse(in BipedData biped)
    {
        if (!biped.IsSeated)
        {
            return biped.Weapon;
        }

        DatumHandle mounted = _world.Vehicles.FindWeapon(biped);
        return !mounted.IsNone ? mounted : _world.Vehicles.AllowsWeapons(biped) ? biped.Weapon : DatumHandle.None;
    }

    /// <summary>The same, with its tag, and whether it is a vehicle's. Null if there is none.</summary>
    public (WeaponData Data, WeaponTag Tag, bool IsMounted)? GetWeaponInUse(DatumHandle biped)
    {
        BipedData data = Get(biped);
        DatumHandle weapon = FindWeaponInUse(data);
        return weapon.IsNone
            ? null
            : (_world.State.Weapons.Get(_world.Objects.Get(weapon).Details), (WeaponTag)_world.Objects.GetDefinition(weapon), weapon != data.Weapon);
    }

    /// <summary>How many times nearer a biped sees things through its weapon's zoom. 1 when it is not zoomed.</summary>
    public float FindMagnification(DatumHandle biped)
    {
        BipedData data = Get(biped);
        return data.Zoom == 0 || data.Weapon.IsNone || !_world.Objects.Exists(data.Weapon)
            ? 1
            : ((WeaponTag)_world.Objects.GetDefinition(data.Weapon)).FindMagnification(data.Zoom);
    }

    /// <summary>The vehicle a living biped is riding in, or none.</summary>
    internal DatumHandle FindVehicle(DatumHandle handle) =>
        _world.Objects.Exists(handle) && _world.Objects.Get(handle).Type == ObjectType.Biped && Get(handle) is { IsSeated: true } rider
            ? rider.Vehicle
            : DatumHandle.None;

    /// <summary>How far a biped's eyes are above its middle when it stands.</summary>
    public static float EyeOffset(BipedTag tag) => Math.Min(tag.EyeHeight, tag.Size.Y) - tag.Size.Y / 2;

    /// <summary>How far a biped's eyes are above its middle now, which is lower the further it is crouched.</summary>
    public static float FindEyeOffset(in BipedData biped, BipedTag tag) =>
        EyeOffset(tag) + (Math.Min(tag.CrouchingEyeHeight, tag.EyeHeight) - tag.EyeHeight) * biped.Crouch;

    /// <summary>How much of its standing height a biped is now, for what shots and blows land on: 1 standing, and less crouched.</summary>
    public static float FindHeightShare(in BipedData biped, BipedTag tag) =>
        tag.CrouchingHeight <= 0 || tag.Size.Y <= 0 ? 1 : 1 + (Math.Min(tag.CrouchingHeight / tag.Size.Y, 1) - 1) * biped.Crouch;

    /// <summary>True for a biped that is crouched far enough to count as crouching, for its clips and for anyone asking.</summary>
    public static bool IsCrouching(in BipedData biped) => biped.Crouch > 0.5f;

    /// <summary>
    /// Takes a biped down while its crouch button is held and back up when it is let
    /// go, over its tag's transition time, as in Halo. Crouched, it is slower, its
    /// eyes are lower and it is a smaller thing to hit. Once it is all the way down it
    /// is as short as its crouching height to whatever it bumps into, so it fits under
    /// what it could not walk under. And as in Halo it stays down, whatever its
    /// button says, for as long as there is no room above it to stand.
    /// </summary>
    /// <summary>How far over the stick is, from 0 to 1, when a crouch is dropped. Halo's.</summary>
    internal const float RunningTilt = 0.98f;

    private void UpdateCrouch(ref BipedData biped, BipedTag tag)
    {
        bool wants = (biped.Buttons & PlayerButtons.Crouch) != 0 && tag.CrouchingHeight > 0 && !biped.IsSeated;

        // With a controller, pushing the stick nearly all the way over on the ground stands the player up, as in
        // Halo: Combat Evolved. Keys are either down or not, so a crouched walk with them is left alone.
        wants &= !(biped.IsOnGround != 0 && biped.Move.Length() >= RunningTilt && biped.Object == _world.State.Player.Biped
            && _world.Player.Device == PlayerDevice.Controller);
        float step = tag.CrouchTransitionTime > 0 ? EngineInfo.SecondsPerTick / tag.CrouchTransitionTime : 1;
        bool isKeptDown = !wants && biped.Crouch >= 1 && !_world.Physics.SetCrouched(biped.Object, false, onlyIfItFits: true);
        if (!isKeptDown)
        {
            biped.Crouch = Math.Clamp(biped.Crouch + (wants ? step : -step), 0, 1);
        }

        // Its shape goes by how far down it is and nothing else, so that it is the same after a restore.
        _world.Physics.SetCrouched(biped.Object, biped.Crouch >= 1);
    }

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

        isFriend = !_world.Actors.Allegiances.AreEnemies(Get(handle).Team, Team.Player);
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
            if (biped.IsDead)
            {
                UpdateBody(ref biped, tag);
                continue;
            }

            if (biped.IsSeated)
            {
                Ride(ref biped, tag);
                continue;
            }

            ForgetLostWeapons(ref biped);
            Recharge(ref biped, tag);
            if (IsPlayingCustom(biped) || (_world.Tick < biped.StaggerEnd && biped.Object != _world.State.Player.Biped))
            {
                // It is busy doing what a script told it to, or reeling from a hit. It can still look, be pushed and be hurt.
                (biped.Move, biped.Buttons) = (Vector2.Zero, PlayerButtons.None);
            }

            if (!Move(ref biped, tag))
            {
                // The fall was the end of it.
                continue;
            }

            MakeRunningNoise(biped, tag, details.Index);
            UseWeapons(ref biped, tag);
            CarryWeapons(biped, tag);
            Animate(ref biped, tag);
            StepFeet(biped, tag);
            biped.LastButtons = biped.Buttons;
        }

        FireDropped();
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

        // Which way it is going compared with the way it faces. Someone standing still on a deck that moves is
        // standing still, however fast the deck carries them.
        var forward = new Vector2(-MathF.Sin(biped.Yaw), -MathF.Cos(biped.Yaw));
        var going = new Vector2(biped.Walking.X, biped.Walking.Z);
        float along = Vector2.Dot(going, forward);
        float across = Vector2.Dot(going, new Vector2(-forward.Y, forward.X));
        AnimationAction action = biped.IsOnGround == 0 ? AnimationAction.Airborne
            : going.Length() < SlowestMove ? AnimationAction.Idle
            : MathF.Abs(along) >= MathF.Abs(across) ? along > 0 ? AnimationAction.MoveFront : AnimationAction.MoveBack
            : across > 0 ? AnimationAction.MoveRight : AnimationAction.MoveLeft;
        int clip = graph.Find(FindUnit(biped), FindLabel(biped), action) + 1;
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
        if (tag.Footsteps.Tag is not MaterialEffectsTag feet || biped.IsOnGround == 0 || biped.Animation <= 0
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

        // Which effect depends on what is underfoot, and on whether this is a walk or a run.
        bool runs = new Vector2(biped.Walking.X, biped.Walking.Z).Length() > tag.RunSpeed * RunShare;
        TagSlot? effect = feet.Find(runs ? MaterialEffectType.Run : MaterialEffectType.Walk, FindUnderfoot(biped, tag));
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

    /// <summary>Faster than this share of its running speed, a biped's steps are a run's and not a walk's. Our own: Halo's rule is not known.</summary>
    private const float RunShare = 0.6f;

    /// <summary>How far below its feet a biped looks for what it is standing on.</summary>
    private const float FootReach = 0.4f;

    /// <summary>Coming down slower than this makes nothing, so that stepping off a kerb is not a landing.</summary>
    private const float QuietLanding = 2;

    /// <summary>What a biped is standing on, or just over: a line straight down from its middle says.</summary>
    private MaterialType FindUnderfoot(in BipedData biped, BipedTag tag) =>
        RayCaster.Cast(
            _world, _world.Objects.Get(biped.Object).Position, -Vector3.UnitY, tag.Height / 2 + FootReach, RayTarget.Solid, 0, biped.Object)
            is RayHit ground
            ? MaterialFinder.Find(_world, ground)
            : MaterialFinder.Default;

    /// <summary>Makes what a biped's footsteps tag has for jumping off a surface, or for landing on one.</summary>
    private void MakeFootEffect(in BipedData biped, BipedTag tag, MaterialEffectType type)
    {
        if (tag.Footsteps.Tag is MaterialEffectsTag feet && feet.Find(type, FindUnderfoot(biped, tag)) is TagSlot effect)
        {
            _world.Effects.Create(effect, _world.Objects.Get(biped.Object).Position - new Vector3(0, tag.Height / 2, 0), Vector3.UnitY);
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
        if (!biped.IsDead && tag.AnimationGraph.Tag is AnimationGraphTag graph)
        {
            // Unlike the clip underneath, nothing else will do in its place.
            int clip = graph.FindExactly(FindUnit(biped), FindLabel(biped), action);
            (biped.Overlay, biped.OverlayStart) = clip < 0 ? (biped.Overlay, biped.OverlayStart) : (clip + 1, _world.Tick);
        }
    }

    // ---- Clips that scripts play ----

    private bool IsPlayingCustom(in BipedData biped) =>
        biped.Custom != 0 && ((biped.CustomFlags & CustomAnimationFlags.Loops) != 0 || _world.Tick < biped.CustomEnd);

    /// <summary>True while a biped is playing a clip that a script started.</summary>
    public bool IsPlayingCustom(DatumHandle biped) => IsBiped(biped) && IsPlayingCustom(Pool.Get(_world.Objects.Get(biped).Details));

    /// <summary>Ticks until the clip a script started on a biped ends. 0 if there is none, or it goes round until stopped.</summary>
    public int FindCustomTimeLeft(DatumHandle biped)
    {
        if (!IsBiped(biped))
        {
            return 0;
        }

        ref readonly BipedData data = ref Pool.Get(_world.Objects.Get(biped).Details);
        return IsPlayingCustom(data) && (data.CustomFlags & CustomAnimationFlags.Loops) == 0 ? data.CustomEnd - _world.Tick : 0;
    }

    /// <summary>
    /// Has a biped play one clip of an animation graph by name, in place of what it
    /// would be playing. Until it ends the biped does not walk, fire or use anything.
    /// As everywhere, only which clip and since when is kept.
    /// </summary>
    /// <param name="graph">Which of the graphs the level's script names: a place in <see cref="Level.ScriptGraphs"/>.</param>
    /// <param name="frame">The frame of the clip to start on.</param>
    /// <returns>False if that is not a biped, or the graph has no clip of that name.</returns>
    internal bool PlayCustom(DatumHandle biped, int graph, string name, CustomAnimationFlags flags, int frame = 0)
    {
        if (!IsAlive(biped) || (uint)graph >= (uint)_world.Level.ScriptGraphs.Length || _world.Level.ScriptGraphs[graph] is not AnimationGraphTag tag)
        {
            return false;
        }

        int clip = tag.FindNamed(name);
        if (clip < 0)
        {
            return false;
        }

        // Clips are made at their own rate, and ticks are what is counted here.
        AnimationClip animation = tag.Animations[clip];
        int length = Math.Max(EngineInfo.ToTicks(tag.GetDuration(clip)), 1);
        int skipped = Math.Clamp(EngineInfo.ToTicks(Math.Max(frame, 0) / animation.FramesPerSecond), 0, length - 1);
        ref BipedData data = ref Pool.Get(_world.Objects.Get(biped).Details);
        (data.Custom, data.CustomGraph, data.CustomFlags) = (clip + 1, graph + 1, flags);
        (data.CustomStart, data.CustomEnd) = (_world.Tick - skipped, _world.Tick - skipped + length);
        _world.Navigation.Halt(biped);
        return true;
    }

    /// <summary>Stops the clip a script started on a biped. It goes back to what it would be playing.</summary>
    internal void StopCustom(DatumHandle biped)
    {
        if (IsBiped(biped))
        {
            ref BipedData data = ref Pool.Get(_world.Objects.Get(biped).Details);
            if (IsPlayingCustom(data))
            {
                // Ending it now lets drawing ease out of it from where it had got to.
                data.CustomEnd = _world.Tick;
                data.CustomFlags &= ~CustomAnimationFlags.Loops;
            }
        }
    }

    /// <summary>Gives a biped one of the things scripts can say about it, or takes it back. Anything but a biped is left alone.</summary>
    internal void SetOrder(DatumHandle biped, BipedOrders order, bool isOn)
    {
        if (IsBiped(biped))
        {
            ref BipedData data = ref Pool.Get(_world.Objects.Get(biped).Details);
            data.Orders = isOn ? data.Orders | order : data.Orders & ~order;
        }
    }

    private bool IsBiped(DatumHandle handle) => _world.Objects.Exists(handle) && _world.Objects.Get(handle).Type == ObjectType.Biped;

    /// <summary>True for a biped that is there and alive. A dead one may still be there, as a body.</summary>
    public bool IsAlive(DatumHandle handle) => IsBiped(handle) && !Pool.Get(_world.Objects.Get(handle).Details).IsDead;

    /// <summary>Which of a character's sets of clips goes with what a biped has in hand.</summary>
    /// <summary>
    /// Which set of a character's clips it is using: the one named for its seat while
    /// it is in one, as in Halo, and the one for standing otherwise. A character
    /// with no clips for a seat uses its first set there, which is how it stands.
    /// </summary>
    private string FindUnit(in BipedData biped) =>
        biped.IsSeated && _world.Objects.Exists(biped.Vehicle) && _world.Objects.GetDefinition(biped.Vehicle) is VehicleTag vehicle
        && (uint)(biped.Seat - 1) < (uint)vehicle.Seats.Count
            ? vehicle.Seats[biped.Seat - 1].Label
            : IsAsleep(biped) ? AnimationGraphTag.Asleep
            : IsCrouching(biped) ? AnimationGraphTag.Crouching : AnimationGraphTag.Standing;

    /// <summary>True for an actor that is asleep and has clips for it. One without them is only crouched.</summary>
    private bool IsAsleep(in BipedData biped) =>
        _world.Actors.IsAsleep(biped.Object)
        && ((BipedTag)_world.Objects.GetDefinition(biped.Object)).AnimationGraph.Tag?.HasUnit(AnimationGraphTag.Asleep) == true;

    private string FindLabel(in BipedData biped) =>
        biped.Weapon.IsNone ? Unarmed : ((WeaponTag)_world.Objects.GetDefinition(biped.Weapon)).Label;

    /// <summary>
    /// Turns everyone standing on something that has just turned by as much as it turned, so that what was
    /// in front of them still is. A player's view goes with them. Call it before the thing is moved: riders
    /// are found by where it was.
    /// </summary>
    /// <param name="position">Where its middle was before it turned, and <paramref name="rotation"/> how it was turned then.</param>
    /// <param name="swing">How far it has turned about the upright, in radians.</param>
    /// <param name="vehicle">The vehicle it is, or null for a platform of this <paramref name="size"/>.</param>
    internal void TurnRiders(Vector3 position, Quaternion rotation, Vector3 size, VehicleTag? vehicle, float swing)
    {
        Quaternion undo = Quaternion.Conjugate(rotation);
        foreach (DatumHandle details in Pool)
        {
            ref BipedData biped = ref Pool.Get(details);
            if (biped.IsDead || biped.IsSeated || biped.IsOnGround == 0)
            {
                continue;
            }

            var tag = (BipedTag)_world.Objects.GetDefinition(biped.Object);
            Vector3 feet = _world.Objects.Get(biped.Object).Position - new Vector3(0, tag.Size.Y / 2, 0);
            Vector3 local = Vector3.Transform(feet - position, undo);
            if (vehicle is null ? Frames.IsOn(local, size) : Frames.IsOn(local, vehicle))
            {
                biped.Yaw = MathF.IEEERemainder(biped.Yaw + swing, MathF.Tau);
                _world.Player.TurnView(biped.Object, swing);
            }
        }
    }

    /// <summary>Which way something faces, as an angle about the upright, in radians.</summary>
    internal static float FindYaw(Quaternion rotation)
    {
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        return MathF.Atan2(-forward.X, -forward.Z);
    }

    /// <summary>Turns a biped to look some way, no faster than it is able to.</summary>
    /// <param name="yaw">In radians, like <paramref name="pitch"/>.</param>
    internal static void Turn(ref BipedData biped, BipedTag tag, float yaw, float pitch)
    {
        float most = tag.TurnSpeed * (MathF.PI / 180) * EngineInfo.SecondsPerTick * (1 - biped.TurnPenalty);
        float turn = MathF.IEEERemainder(yaw - biped.Yaw, MathF.Tau);
        biped.Yaw = MathF.IEEERemainder(biped.Yaw + Math.Clamp(turn, -most, most), MathF.Tau);
        biped.Pitch += Math.Clamp(pitch - biped.Pitch, -most, most);
    }

    /// <summary>How long camouflage takes to come or go, in seconds, unless a script says otherwise. Halo's takes four.</summary>
    private const float SecondsToCamouflage = 3;

    /// <summary>The least camouflage a shot leaves, so that firing never quite gives the shooter away for nothing.</summary>
    private const float LeastCamouflageAfterAShot = 0.05f;

    /// <summary>
    /// The flashlight, as in Halo: Combat Evolved: its button turns it on and off, it
    /// runs down while it is on, goes out when it is empty, and charges while it is off.
    /// </summary>
    private void UpdateLight(ref BipedData biped, BipedTag tag)
    {
        if (tag.FlashlightTime <= 0)
        {
            (biped.IsLightOn, biped.LightUsed) = (0, 0);
            return;
        }

        if (IsPressed(biped, PlayerButtons.Flashlight))
        {
            biped.IsLightOn = biped.IsLightOn == 0 && biped.LightUsed < 1 ? 1 : 0;
        }

        biped.LightUsed = Math.Clamp(
            biped.LightUsed + (biped.IsLightOn != 0 ? 1 / tag.FlashlightTime : -1 / tag.FlashlightRechargeTime) * EngineInfo.SecondsPerTick, 0, 1);
        biped.IsLightOn = biped.LightUsed >= 1 ? 0 : biped.IsLightOn;
    }

    /// <summary>Turns a biped's flashlight on or off, as a script does. One with no flashlight, or an empty one, stays dark.</summary>
    internal void SetLight(DatumHandle handle, bool isOn)
    {
        ref BipedData biped = ref Pool.Get(_world.Objects.Get(handle).Details);
        biped.IsLightOn = isOn && ((BipedTag)_world.Objects.GetDefinition(handle)).FlashlightTime > 0 && biped.LightUsed < 1 ? 1 : 0;
    }

    /// <summary>Camouflage comes and goes a little each tick, towards what is wanted, and wears off when its time is up.</summary>
    private void UpdateCamouflage(ref BipedData biped)
    {
        if (biped.CamoEnd != 0 && _world.Tick >= biped.CamoEnd)
        {
            (biped.IsCamoWanted, biped.CamoEnd) = (0, 0);
        }

        float step = EngineInfo.SecondsPerTick / (biped.CamoSeconds > 0 ? biped.CamoSeconds : SecondsToCamouflage);
        biped.Camo = biped.IsCamoWanted != 0 ? Math.Min(biped.Camo + step, 1) : Math.Max(biped.Camo - step, 0);
    }

    /// <summary>Camouflages a biped, or uncovers it, as Halo's active camouflage does.</summary>
    /// <param name="seconds">How long it lasts, or 0 for until it is turned off.</param>
    /// <param name="fadeSeconds">How long it takes to come or go, or 0 for the usual.</param>
    internal void SetCamouflage(DatumHandle handle, bool isOn, float seconds = 0, float fadeSeconds = 0)
    {
        ref BipedData biped = ref Pool.Get(_world.Objects.Get(handle).Details);
        (biped.IsCamoWanted, biped.CamoSeconds) = (isOn ? 1 : 0, Math.Max(fadeSeconds, 0));
        biped.CamoEnd = isOn && seconds > 0 ? _world.Tick + EngineInfo.ToTicks(seconds) : 0;
    }

    /// <summary>
    /// How much of a biped there is to see, from 1 for all of it down to 0 for none.
    /// Camouflage hides it, and its own flashlight gives it away, as in Halo.
    /// </summary>
    public static float FindVisibility(in BipedData biped) => biped.IsLightOn != 0 ? 1 : 1 - biped.Camo;

    /// <summary>How stunned a biped is right now, from 0 to 1. It does not fade: when its time is up it is over.</summary>
    public float FindStun(in BipedData biped) => _world.Tick < biped.StunEnd ? biped.Stun : 0;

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
        if (biped.IsDead)
        {
            // Nothing more can be done to a body.
            return;
        }

        biped.Velocity += hit.Push / tag.Mass;
        if (hit.Amount <= 0 || (biped.Orders & BipedOrders.CannotTakeDamage) != 0 || _world.Actors.Squads.IsPlayfighting(hit.Attacker))
        {
            // Nothing done by someone who is only playfighting hurts.
            return;
        }

        // The part that was hit. An explosion, or anything else that lands nowhere in particular, has a part of its own.
        float feet = _world.Objects.Get(handle).Position.Y - tag.Size.Y / 2;
        // Crouched, its parts are as they are standing, only closer together.
        BipedMaterial? part = hit.IsDirect ? tag.FindMaterial((hit.Point.Y - feet) / FindHeightShare(biped, tag)) : tag.FindIndirectMaterial();
        DamageEffectTag? effect = hit.Effect;

        // Any damage drops someone out of their weapon's zoom, as in Halo.
        biped.Zoom = hit.Amount > 0 ? 0 : biped.Zoom;
        bool isFriendly = hit.Team != Team.None && !_world.Actors.Allegiances.AreEnemies(hit.Team, biped.Team);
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
            if (biped.Health <= 0 && (biped.Orders & BipedOrders.CannotDie) != 0)
            {
                // It is brought as low as it can go, and no lower. Only a script can finish it.
                biped.Health = mostHealth * LeastHealthOfTheUndying;
            }
        }

        bool wasFelt = biped.Shield < shieldBefore || hurt > 0;
        biped.LastHurt = wasFelt ? _world.Tick : biped.LastHurt;
        if (wasFelt && !hit.Attacker.IsNone)
        {
            (biped.LastAttacker, biped.LastAttackerTeam, biped.LastAttack) = (hit.Attacker, hit.Team, _world.Tick);
        }

        if (wasFelt && biped.Health > 0 && hit.Attacker != handle && _world.Objects.Exists(hit.Attacker)
            && _world.Objects.GetDefinition(hit.Attacker) is BipedTag { Dialogue.Tag.HurtEnemy.Tag: not null }
            && _world.Actors.Allegiances.AreEnemies(biped.Team, Get(hit.Attacker).Team))
        {
            // Whoever did it may say so, with the line for what they did it with if their character has one. One
            // with no plain line for it says nothing, and is not kept from saying anything else.
            _world.Actors.Speech.Say(hit.Attacker, (effect?.Category ?? DamageCategory.None) switch
            {
                DamageCategory.Bullet => DialogueSlot.HurtEnemyBullet,
                DamageCategory.Energy => DialogueSlot.HurtEnemyEnergy,
                DamageCategory.Sniper => DialogueSlot.HurtEnemySniper,
                DamageCategory.Grenade => DialogueSlot.HurtEnemyGrenade,
                DamageCategory.HighExplosive => DialogueSlot.HurtEnemyExplosion,
                DamageCategory.Melee => DialogueSlot.HurtEnemyMelee,
                DamageCategory.Flame => DialogueSlot.HurtEnemyFlame,
                DamageCategory.Shotgun => DialogueSlot.HurtEnemyShotgun,
                DamageCategory.Vehicle => DialogueSlot.HurtEnemyVehicle,
                DamageCategory.MountedWeapon => DialogueSlot.HurtEnemyMountedWeapon,
                _ => DialogueSlot.HurtEnemy,
            }, DialogueSlot.HurtEnemy);
        }

        if (wasFelt && effect is not null)
        {
            // Being hit shows up someone who is camouflaged, by as much as this kind of hit does.
            biped.Camo = Math.Max(biped.Camo - effect.ActiveCamouflageDamage, 0);
            if (effect.PermanentCameraImpulseAngle > 0 && handle == _world.State.Player.Biped)
            {
                _world.Player.Kick(effect.PermanentCameraImpulseAngle * (MathF.PI / 180));
            }
        }

        if (wasFelt && effect is { Stun: > 0, StunTime: > 0 })
        {
            // Each hit adds to how stunned it is, up to what this kind of hit can do, and to how long, up to what the globals allow.
            float before = FindStun(biped);
            biped.Stun = Math.Max(before, Math.Min(before + effect.Stun, effect.MaximumStun));
            biped.StunEnd = Math.Min(
                Math.Max(biped.StunEnd, _world.Tick) + EngineInfo.ToTicks(effect.StunTime),
                _world.Tick + EngineInfo.ToTicks(_world.Level.Globals.MaximumStunTime));
        }

        if (wasFelt && handle == _world.State.Player.Biped)
        {
            _world.Hud.NoteHurt(_world.Objects.Get(handle).Position, biped, hit, biped.Shield < shieldBefore, isFriendly);
        }

        if (wasFelt)
        {
            _world.Actors.Allegiances.NoticeHarm(hit.Attacker, handle, biped.Team, biped.Health <= 0, effect);
        }

        if (biped.Health > 0)
        {
            if (wasFelt)
            {
                // A hit that takes enough of its health at once to stagger it is a bad one.
                DialogueSlot pain = hurt <= 0 ? DialogueSlot.PainShield
                    : hurt >= mostHealth * tag.HardPingThreshold ? DialogueSlot.PainBodyMajor : DialogueSlot.PainBodyMinor;
                _world.Actors.Speech.Say(
                    handle, hurt > 0 && effect?.Category == DamageCategory.Falling ? DialogueSlot.PainFalling : pain, pain);
            }

            if (hurt > 0)
            {
                Flinch(ref biped, tag, hit, hurt / mostHealth);
            }

            _world.Actors.NoticePain(handle, hit.Attacker);
            return;
        }

        // One blow that takes that much of its health by itself makes for a harder end than the last of many small ones.
        Die(handle, hit, isHard: hurt >= mostHealth * tag.HardDeathThreshold);
    }

    /// <summary>How much of its health is left to one that cannot die, however hard it is hit.</summary>
    private const float LeastHealthOfTheUndying = 0.01f;

    /// <summary>A hit that would send someone off at least this fast has thrown them, for what they shout as they die.</summary>
    private const float ThrownSpeed = 4;

    /// <summary>Kills a biped, whatever it is made of. Does nothing to one that is dead already.</summary>
    /// <param name="isSilent">True for no sound, no clip and nobody taking notice: it is simply gone.</param>
    internal void Kill(DatumHandle handle, bool isSilent = false) => Die(handle, default, isHard: true, isSilent);

    /// <summary>
    /// Ends a biped. As in Halo it stays in the level as a body, playing the clip
    /// its character has for dying that way, and lies there until it is cleared
    /// away. One whose character has no such clip is removed at once.
    /// </summary>
    /// <param name="hit">What did it, which picks the clip: where it landed, and from which side.</param>
    /// <param name="isHard">True for a blow that would throw it, and not just drop it.</param>
    private void Die(DatumHandle handle, in DamageHit hit, bool isHard, bool isSilent = false)
    {
        DatumHandle details = _world.Objects.Get(handle).Details;
        ref BipedData biped = ref Pool.Get(details);
        if (biped.IsDead)
        {
            return;
        }

        if (biped.IsSeated)
        {
            // It falls out of its seat, as it would off anything else.
            _world.Vehicles.Exit(handle);
        }

        var tag = (BipedTag)_world.Objects.GetDefinition(handle);
        DatumHandle attacker = hit.Attacker;
        biped.Health = 0;
        if (isSilent)
        {
            // Nothing is said or shown, and nobody is told. What it carried is left where it stood.
            Drop(ref biped, biped.Weapon, Vector3.Zero);
            Drop(ref biped, biped.SpareWeapon, Vector3.Zero);
            _world.Objects.Destroy(handle);
            return;
        }

        // What did it chooses what is said, as in Halo: by the one who dies, and by whoever killed them.
        // A character with no line for that says what it always did.
        DamageCategory category = hit.Effect?.Category ?? DamageCategory.None;
        DialogueSlot death = isHard ? DialogueSlot.DeathViolent : DialogueSlot.DeathQuiet;
        _world.Actors.Speech.Say(handle, category switch
        {
            DamageCategory.Falling => DialogueSlot.DeathFalling,
            DamageCategory.Flame => DialogueSlot.DeathAgonizing,
            _ => hit.Push.Length() / tag.Mass >= ThrownSpeed ? DialogueSlot.DeathFlying : death,
        }, death);
        if (attacker != handle && _world.Objects.Exists(attacker) && _world.Objects.Get(attacker).Type == ObjectType.Biped
            && _world.Actors.Allegiances.AreEnemies(biped.Team, Get(attacker).Team))
        {
            _world.Actors.Speech.Say(attacker, category switch
            {
                DamageCategory.Bullet => DialogueSlot.KilledEnemyBullet,
                DamageCategory.Energy => DialogueSlot.KilledEnemyEnergy,
                DamageCategory.Sniper => DialogueSlot.KilledEnemySniper,
                DamageCategory.Grenade => DialogueSlot.KilledEnemyGrenade,
                DamageCategory.HighExplosive => DialogueSlot.KilledEnemyExplosion,
                DamageCategory.Melee => DialogueSlot.KilledEnemyMelee,
                DamageCategory.Flame => DialogueSlot.KilledEnemyFlame,
                DamageCategory.Shotgun => DialogueSlot.KilledEnemyShotgun,
                DamageCategory.Vehicle => DialogueSlot.KilledEnemyVehicle,
                DamageCategory.MountedWeapon => DialogueSlot.KilledEnemyMountedWeapon,
                _ => DialogueSlot.KilledEnemy,
            }, DialogueSlot.KilledEnemy);
        }

        Vector3 position = _world.Objects.Get(handle).Position;
        Drop(ref biped, biped.Weapon, Vector3.Zero);
        Drop(ref biped, biped.SpareWeapon, Vector3.Zero);
        _world.Effects.Create(tag.DeathEffect.Slot, position, Vector3.UnitY);
        _world.Actors.NoticeDeath(handle);

        // Killed in the air, it falls as a body does, if its character has a clip for that, and lies down when it lands.
        int clip = biped.IsOnGround == 0 && !biped.IsSeated ? FindBodyClip(tag, AnimationAction.AirborneDead) : -1;
        clip = clip >= 0 ? clip : FindDeathClip(biped, tag, hit, isHard);
        if (clip < 0)
        {
            // With nothing to lie down by, it would be left standing.
            _world.Objects.Destroy(handle);
            return;
        }

        // It lets go of everything, and only its clip goes on. Its mind goes with it.
        biped.Died = _world.Tick + 1;
        biped.Shield = 0;
        (biped.Move, biped.Buttons, biped.LastButtons, biped.Orders) = (Vector2.Zero, PlayerButtons.None, PlayerButtons.None, BipedOrders.None);
        (biped.MeleeHit, biped.MeleeEnd, biped.MeleeTarget) = (0, 0, DatumHandle.None);
        (biped.PingEnd, biped.StaggerEnd) = (0, 0);
        (biped.Overlay, biped.Custom, biped.CustomGraph, biped.CustomFlags) = (0, 0, 0, CustomAnimationFlags.None);
        (biped.LastAnimation, biped.LastAnimationStart) = (biped.Animation, biped.AnimationStart);
        (biped.Animation, biped.AnimationStart) = (clip + 1, _world.Tick);
        _world.State.Walks.Items[details.Index] = default;
        _world.State.Actors.Items[details.Index] = default;
    }

    /// <summary>
    /// Has a biped flinch or stagger at a hit that got through to its body, as in
    /// Halo, if its character has a clip for that. A flinch is laid over whatever
    /// it is doing. A stagger also stops it for a while, unless a player has the
    /// controls.
    /// </summary>
    /// <param name="share">How much of its health the hit took, from 0 to 1.</param>
    private void Flinch(ref BipedData biped, BipedTag tag, in DamageHit hit, float share)
    {
        DamageEffectTag? effect = hit.Effect;
        bool isHard = share >= tag.HardPingThreshold;
        if (effect?.Has(DamageFlags.DoesNotPingUnits) == true || IsPlayingCustom(biped)
            || ((tag.Flags & BipedFlags.ResistsPings) != 0 && effect?.Has(DamageFlags.PingsResistantUnits) != true)
            || (!isHard && (share < tag.SoftPingThreshold || _world.Tick < biped.PingEnd)))
        {
            return;
        }

        int clip = FindDamageClip(biped, tag, hit, isHard ? DamageKind.HardPing : DamageKind.SoftPing);
        if (clip < 0)
        {
            return;
        }

        (biped.Overlay, biped.OverlayStart) = (clip + 1, _world.Tick);
        biped.PingEnd = _world.Tick + EngineInfo.ToTicks(isHard ? tag.HardPingInterruptTime : tag.SoftPingInterruptTime);
        biped.StaggerEnd = isHard ? biped.PingEnd : biped.StaggerEnd;
    }

    /// <summary>The clip a biped dies with, or -1 if its character has none.</summary>
    /// <summary>A clip of a character's for a body, from its first set of clips for standing, since a body holds nothing. -1 if it has none.</summary>
    private static int FindBodyClip(BipedTag tag, AnimationAction action) =>
        tag.AnimationGraph.Tag is AnimationGraphTag graph ? graph.FindExactly(AnimationGraphTag.Standing, "", action) : -1;

    private int FindDeathClip(in BipedData biped, BipedTag tag, in DamageHit hit, bool isHard) =>
        FindDamageClip(biped, tag, hit, isHard ? DamageKind.HardKill : DamageKind.SoftKill);

    /// <summary>
    /// The clip a biped answers a hit with, or -1 if its character has none. It goes
    /// by the part that was hit and by the side the hit came from, as in Halo.
    /// </summary>
    private int FindDamageClip(in BipedData biped, BipedTag tag, in DamageHit hit, DamageKind kind)
    {
        if (tag.AnimationGraph.Tag is not AnimationGraphTag graph)
        {
            return -1;
        }

        Vector3 place = _world.Objects.Get(biped.Object).Position;
        BipedMaterial? part = hit.IsDirect ? tag.FindMaterial(hit.Point.Y - (place.Y - tag.Size.Y / 2)) : tag.FindIndirectMaterial();

        // Where it came from: against the way it pushes, or else from whoever did it.
        Vector3 from = hit.Push.LengthSquared() > 1e-6f ? -hit.Push
            : IsBiped(hit.Attacker) && hit.Attacker != biped.Object ? _world.Objects.Get(hit.Attacker).Position - place
            : hit.IsDirect ? hit.Point - place
            : Vector3.Zero;
        float along = Vector3.Dot(from, new Vector3(-MathF.Sin(biped.Yaw), 0, -MathF.Cos(biped.Yaw)));
        float across = Vector3.Dot(from, new Vector3(MathF.Cos(biped.Yaw), 0, -MathF.Sin(biped.Yaw)));
        DamageDirection direction = MathF.Abs(along) >= MathF.Abs(across)
            ? along >= 0 ? DamageDirection.Front : DamageDirection.Back
            : across > 0 ? DamageDirection.Right : DamageDirection.Left;
        return graph.FindDamage(AnimationGraphTag.Standing, kind, direction, part?.DamagePart ?? DamageRegion.Gut);
    }

    // ---- Riding ----

    /// <summary>How near an overturned vehicle someone has to stand to turn it back over.</summary>
    private const float RightingReach = 4;

    /// <summary>The nearest vehicle within reach that is tipped over and empty, or none.</summary>
    private DatumHandle FindVehicleToRight(in BipedData biped)
    {
        Vector3 place = _world.Objects.Get(biped.Object).Position;
        DatumHandle nearest = DatumHandle.None;
        float nearestDistance = RightingReach;
        foreach (DatumHandle details in _world.State.Vehicles)
        {
            DatumHandle vehicle = _world.State.Vehicles.Get(details).Object;
            float distance = Vector3.Distance(place, _world.Objects.Get(vehicle).Position);
            if (distance < nearestDistance && _world.Vehicles.CanBeRighted(vehicle))
            {
                (nearest, nearestDistance) = (vehicle, distance);
            }
        }

        return nearest;
    }

    /// <summary>Puts a biped in a seat of a vehicle. Its own body is taken out of the way until it gets out. For <see cref="VehicleSystem"/>.</summary>
    internal void Seat(DatumHandle handle, DatumHandle vehicle, int seat)
    {
        ref BipedData biped = ref Pool.Get(_world.Objects.Get(handle).Details);
        (biped.Vehicle, biped.Seat, biped.Crouch) = (vehicle, seat + 1, 0);
        (biped.MeleeHit, biped.MeleeEnd, biped.MeleeTarget) = (0, 0, DatumHandle.None);
        if (!biped.Weapon.IsNone)
        {
            StopReloading(biped.Weapon);
        }

        _world.Navigation.Halt(handle);
        _world.Physics.Remove(handle);
        biped.SeatExit = 0;
        PlayOver(ref biped, (BipedTag)_world.Objects.GetDefinition(handle), AnimationAction.Enter);
    }

    /// <summary>
    /// Has a biped get out of its seat as someone would: with its clip for getting
    /// out of that seat, leaving the seat when the clip ends, as in Halo. Until then
    /// it is still in the seat and still has the controls. With no such clip it is
    /// out at once. A script, or being thrown out, never waits.
    /// </summary>
    internal void LeaveSeat(DatumHandle handle)
    {
        ref BipedData biped = ref Pool.Get(_world.Objects.Get(handle).Details);
        if (!biped.IsSeated || biped.SeatExit != 0)
        {
            return;
        }

        var tag = (BipedTag)_world.Objects.GetDefinition(handle);
        string unit = FindUnit(biped);
        if (unit == AnimationGraphTag.Standing || tag.AnimationGraph.Tag is not AnimationGraphTag graph
            || graph.FindExactly(unit, FindLabel(biped), AnimationAction.Exit) is not (>= 0 and int clip))
        {
            _world.Vehicles.Exit(handle);
            return;
        }

        AnimationClip leaving = graph.Animations[clip];
        (biped.Overlay, biped.OverlayStart) = (clip + 1, _world.Tick);
        biped.SeatExit = _world.Tick + Math.Max((int)MathF.Round(leaving.FrameCount * EngineInfo.TicksPerSecond / leaving.FramesPerSecond), 1);
    }

    /// <summary>
    /// Throws a biped that is on its feet into the air at a speed, as a leap into a
    /// melee does. From there it flies and comes down as it would from a jump.
    /// </summary>
    internal void Launch(DatumHandle handle, Vector3 velocity)
    {
        ref BipedData biped = ref Pool.Get(_world.State.Objects.Get(handle).Details);
        if (!biped.IsDead && !biped.IsSeated)
        {
            (biped.Velocity, biped.IsOnGround, biped.AirStart) = (velocity, 0, _world.Tick);
        }
    }

    /// <summary>Takes a biped out of its seat and puts it somewhere, moving as fast as the vehicle was. For <see cref="VehicleSystem"/>.</summary>
    internal void Unseat(DatumHandle handle, Vector3 place, Vector3 velocity)
    {
        ref ObjectData body = ref _world.State.Objects.Get(handle);
        ref BipedData biped = ref Pool.Get(body.Details);
        if (!biped.IsSeated)
        {
            return;
        }

        (biped.LeftVehicle, biped.LeftVehicleAt) = (biped.Vehicle, _world.Tick);
        (biped.Vehicle, biped.Seat, biped.SeatExit) = (DatumHandle.None, 0, 0);
        (biped.Velocity, biped.IsOnGround, biped.AirStart) = (velocity, 0, _world.Tick);
        body.Position = place;
        body.Rotation = Quaternion.CreateFromYawPitchRoll(biped.Yaw, 0, 0);
        _world.Physics.Add(handle);
    }

    /// <summary>
    /// What a biped does while it sits in a vehicle: it goes where its seat goes,
    /// and can look about and get out. Its controls are still its own, and if it
    /// is in the driver's seat the vehicle reads them. A gunner fires the vehicle's
    /// weapon, and anyone in a seat that allows it fires their own. As in Halo,
    /// nobody throws or strikes from a seat.
    /// </summary>
    private void Ride(ref BipedData biped, BipedTag tag)
    {
        DatumHandle handle = biped.Object;
        bool isPlayer = handle == _world.State.Player.Biped;
        if (!_world.Objects.Exists(biped.Vehicle) || _world.Objects.Get(biped.Vehicle).Type != ObjectType.Vehicle)
        {
            Unseat(handle, _world.Objects.Get(handle).Position, Vector3.Zero);
            return;
        }

        ForgetLostWeapons(ref biped);
        Recharge(ref biped, tag);
        if (isPlayer)
        {
            ref HudData hud = ref _world.State.Hud;
            (hud.ActionWeapon, hud.ActionVehicle, hud.ActionSeat, hud.ActionDevice) = (DatumHandle.None, biped.Vehicle, HudData.GetOut, DatumHandle.None);
        }

        if (IsPressed(biped, PlayerButtons.PickUp))
        {
            LeaveSeat(handle);
        }

        if (!biped.IsSeated || (biped.SeatExit != 0 && _world.Tick >= biped.SeatExit && _world.Vehicles.Exit(handle)))
        {
            // Out, either at once or because its clip for getting out has finished.
            biped.LastButtons = biped.Buttons;
            return;
        }

        // It leans as the vehicle does. The driver faces the way it faces, a gunner the way the weapon points,
        // and anyone else the way they are looking.
        ref ObjectData body = ref _world.State.Objects.Get(handle);
        (Vector3 place, Quaternion facing) = _world.Vehicles.FindSeat(biped.Vehicle, biped.Seat - 1);
        float turned = _world.Vehicles.FindDriver(biped.Vehicle) == handle ? 0
            : !_world.Vehicles.FindWeapon(biped).IsNone ? _world.Vehicles.Get(biped.Vehicle).WeaponYaw
            : biped.Yaw - FindLook(facing).Yaw;
        body.Position = place;
        body.Rotation = Quaternion.Normalize(facing * Quaternion.CreateFromYawPitchRoll(turned, 0, 0));
        CarryWeapons(biped, tag);
        FireFromSeat(ref biped, tag);

        // It sits still as far as its clips know, and goes as fast as the vehicle as far as anything it drops does.
        (biped.Velocity, biped.IsOnGround) = (Vector3.Zero, 1);
        Animate(ref biped, tag);
        biped.Velocity = _world.Vehicles.Get(biped.Vehicle).Velocity;
        biped.LastButtons = biped.Buttons;
    }

    private void FireFromSeat(ref BipedData biped, BipedTag tag)
    {
        // Getting into a vehicle ends a weapon's zoom, as in Halo, and there is none from a seat.
        biped.Zoom = 0;
        ActorVariantTag? mind = _world.Actors.FindMind(biped.Object);
        DatumHandle mounted = _world.Vehicles.FindWeapon(biped);
        if (!mounted.IsNone)
        {
            // It fires from where it is mounted, the way it points, which is not quite where its gunner looks until it has caught up.
            ObjectData mount = _world.Objects.Get(mounted);
            var mountedTag = (WeaponTag)_world.Objects.GetDefinition(mounted);
            Use(biped, tag, mind is null ? null : mountedTag.ActorFiringParameters.Tag ?? mind, mounted, mount.Position, mount.Rotation, isHeld: false);
        }
        else if (!biped.Weapon.IsNone && _world.Vehicles.AllowsWeapons(biped))
        {
            SwapWeapons(ref biped, tag);
            UseHeldWeapon(biped, tag, mind);
        }
    }

    // ---- Bodies ----

    /// <summary>
    /// A body falls and slides to a stop like anyone who has let go of the controls,
    /// and then lies still. Once it has lain long enough with no player near, it is
    /// cleared away. That goes by where players are and never by what anyone can
    /// see, so that it is the same however the level is watched (Law 3).
    /// </summary>
    private void UpdateBody(ref BipedData biped, BipedTag tag)
    {
        if (biped.IsAtRest == 0)
        {
            Move(ref biped, tag);
            if (biped.IsOnGround != 0 && biped.Animation > 0 && biped.Animation - 1 == FindBodyClip(tag, AnimationAction.AirborneDead)
                && FindBodyClip(tag, AnimationAction.LandingDead) is >= 0 and int landing)
            {
                // One that died in the air has come down.
                (biped.LastAnimation, biped.LastAnimationStart) = (biped.Animation, biped.AnimationStart);
                (biped.Animation, biped.AnimationStart) = (landing + 1, _world.Tick);
            }

            // A body lying on something that carries people stays as it is, so that it goes on being carried.
            if (biped.IsOnGround != 0 && new Vector2(biped.Walking.X, biped.Walking.Z).Length() < SlowestMove
                && Frames.FindUnder(_world, _world.Objects.Get(biped.Object).Position - new Vector3(0, tag.Size.Y / 2, 0)).IsNone)
            {
                // Nothing runs into it from now on, and nothing moves it.
                (biped.IsAtRest, biped.Velocity, biped.Walking) = (1, Vector3.Zero, Vector3.Zero);
                _world.Physics.Remove(biped.Object);
            }

            return;
        }

        GlobalsTag globals = _world.Level.Globals;
        if (_world.Tick - (biped.Died - 1) >= EngineInfo.ToTicks(globals.BodyGarbageTime) && IsFarFromPlayers(biped))
        {
            _world.Objects.Destroy(biped.Object);
        }
    }

    /// <summary>
    /// True if no player is within the distance that keeps a body from being cleared
    /// away. A player who has died counts as being where their own body lies, until
    /// they come back.
    /// </summary>
    private bool IsFarFromPlayers(in BipedData body)
    {
        float distance = _world.Level.Globals.BodyGarbageDistance;
        DatumHandle player = _world.State.Player.Biped;
        return distance <= 0 || !_world.Objects.Exists(player)
            || Vector3.DistanceSquared(_world.Objects.Get(player).Position, _world.Objects.Get(body.Object).Position) > distance * distance;
    }

    /// <summary>Clears away every body that no player is near, however long it has lain. Returns how many.</summary>
    internal int CollectGarbage()
    {
        int removed = 0;
        foreach (DatumHandle details in Pool)
        {
            ref readonly BipedData biped = ref Pool.Get(details);
            if (biped.IsDead && IsFarFromPlayers(biped))
            {
                _world.Objects.Destroy(biped.Object);
                removed++;
            }
        }

        return removed;
    }

    /// <summary>
    /// Clears away the body that has lain longest, to make room for someone living.
    /// This is the rule for a full pool of bipeds. Returns false if there is no body.
    /// </summary>
    internal bool RemoveOldestBody()
    {
        DatumHandle oldest = DatumHandle.None;
        int died = int.MaxValue;
        foreach (DatumHandle details in Pool)
        {
            ref readonly BipedData biped = ref Pool.Get(details);
            if (biped.IsDead && biped.Died < died)
            {
                (oldest, died) = (biped.Object, biped.Died);
            }
        }

        return !oldest.IsNone && _world.Objects.Destroy(oldest);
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

    /// <summary>
    /// Moves a biped that flies, by Halo: Combat Evolved's flying settings. It has no
    /// weight. Its controls ask for a speed forwards, sideways and upwards, and it gets
    /// there at its acceleration, losing speed at its deceleration. It slides along
    /// whatever it meets, as someone on foot does along a wall, and tips into a slide
    /// and noses down into speed. A dead one is not moved here: it falls like anyone else.
    /// </summary>
    private void Fly(ref BipedData biped, BipedTag tag)
    {
        const float Tick = EngineInfo.SecondsPerTick;
        const float Radians = MathF.PI / 180;
        (float sin, float cos) = MathF.SinCos(biped.Yaw);
        var ahead = new Vector3(-sin, 0, -cos);
        var right = new Vector3(cos, 0, -sin);

        // Up and down are the jump and crouch buttons, as for a flying vehicle, or the up axis for whoever has one.
        float rise = Math.Clamp(
            biped.MoveUp + ((biped.Buttons & PlayerButtons.Jump) != 0 ? 1 : 0) - ((biped.Buttons & PlayerButtons.Crouch) != 0 ? 1 : 0), -1, 1);
        var wanted = new Vector3(
            Math.Clamp(biped.Move.X, -1, 1) * tag.FlyingMaxSidestepVelocity,
            rise * tag.FlyingMaxSidestepVelocity,
            Math.Clamp(biped.Move.Y, -1, 1) * tag.FlyingMaxVelocity);
        var speed = new Vector3(Vector3.Dot(biped.Velocity, right), biped.Velocity.Y, Vector3.Dot(biped.Velocity, ahead));
        speed = new Vector3(Approach(speed.X, wanted.X), Approach(speed.Y, wanted.Y), Approach(speed.Z, wanted.Z));
        Vector3 velocity = right * speed.X + Vector3.UnitY * speed.Y + ahead * speed.Z;

        // Tipped into a slide, nose down into speed, and level again when it stops.
        float bank = tag.FlyingBankAngle * Radians;
        biped.FlyBank = Tip(biped.FlyBank, tag.FlyingMaxSidestepVelocity > 0 ? -speed.X / tag.FlyingMaxSidestepVelocity * bank : 0);
        biped.FlyLean = Tip(biped.FlyLean, tag.FlyingMaxVelocity > 0 ? speed.Z / tag.FlyingMaxVelocity * bank * tag.FlyingPitchRatio : 0);

        ref ObjectData data = ref _world.State.Objects.Get(biped.Object);
        Vector3 before = data.Position;
        (data.Position, _) = _world.Physics.Walk(biped.Object, velocity, sticksToGround: false);
        data.Rotation = Quaternion.CreateFromYawPitchRoll(biped.Yaw, -biped.FlyLean, biped.FlyBank);

        // Flying into something stops it, so the speed it keeps is the speed it really went.
        Vector3 moved = (data.Position - before) / Tick;
        biped.Velocity = new Vector3(Slowest(velocity.X, moved.X), Slowest(velocity.Y, moved.Y), Slowest(velocity.Z, moved.Z));
        (biped.IsOnGround, biped.AirStart) = (0, _world.Tick);

        float Approach(float now, float aim)
        {
            bool isSlowing = MathF.Abs(aim) < MathF.Abs(now) || aim * now < 0;
            float most = (isSlowing ? tag.FlyingDeceleration : tag.FlyingAcceleration) * Tick;
            return now + Math.Clamp(aim - now, -most, most);
        }

        float Tip(float now, float aim)
        {
            float time = MathF.Abs(aim) > MathF.Abs(now) ? tag.FlyingBankApplyTime : tag.FlyingBankDecayTime;
            float step = time > 0 ? bank / time * Tick : float.MaxValue;
            return now + Math.Clamp(aim - now, -step, step);
        }

        static float Slowest(float meant, float went) =>
            meant * went <= 0 ? 0 : MathF.Abs(went) < MathF.Abs(meant) ? went : meant;
    }

    /// <returns>False if it died of a fall.</returns>
    private bool Move(ref BipedData biped, BipedTag tag)
    {
        if (tag.Flies && !biped.IsDead)
        {
            Fly(ref biped, tag);
            return true;
        }

        const float Tick = EngineInfo.SecondsPerTick;
        float gravity = _world.Level.Physics.Gravity;
        bool wasOnGround = biped.IsOnGround != 0;
        Vector3 ground = wasOnGround ? _world.Physics.GetGroundVelocity(biped.Object) : Vector3.Zero;

        // After a hard landing it stays put until it has recovered.
        bool isRecovering = biped.Landing == Landing.Hard && _world.Tick < biped.LandingEnd;

        // Stunned, it is slower in every way until the time is up, and then at once it is not, as in Halo.
        GlobalsTag globals = _world.Level.Globals;
        float stun = FindStun(biped);
        biped.TurnPenalty = stun * globals.StunTurningPenalty;
        UpdateLight(ref biped, tag);
        UpdateCamouflage(ref biped);

        // Speed up, slow down or turn towards where it wants to go. A melee can pull it towards someone.
        UpdateCrouch(ref biped, tag);
        (float ahead, float aside) = FindWeaponSpeed(biped);
        Vector2 move = (isRecovering ? Vector2.Zero : biped.Move * new Vector2(aside, ahead))
            * (tag.RunSpeed + (Math.Min(tag.CrouchSpeed, tag.RunSpeed) - tag.RunSpeed) * biped.Crouch)
            * (1 - stun * globals.StunMovementPenalty);
        Vector3 wanted = isRecovering ? Vector3.Zero : FindLunge(biped, tag) ?? Vector3.Transform(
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
        bool jumps = biped.IsOnGround != 0 && !isRecovering && IsPressed(biped, PlayerButtons.Jump);
        bool isRising = biped.Velocity.Y - ground.Y > 0.1f;
        float up = jumps ? ground.Y + MathF.Sqrt(2 * gravity * tag.JumpHeight * (1 - stun * globals.StunJumpingPenalty))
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

        // What it stands on may be moving too. How fast it is walking is what is left without that.
        biped.Walking = biped.IsOnGround != 0 ? biped.Velocity - ground : biped.Velocity;
        if (jumps && wasOnGround)
        {
            MakeFootEffect(biped, tag, MaterialEffectType.Jump);
        }

        if (biped.IsOnGround != 0)
        {
            return wasOnGround || Land(ref biped, tag, velocity);
        }

        biped.AirStart = wasOnGround ? _world.Tick : biped.AirStart;
        return FallTooFast(ref biped, tag);

        // Never faster than it meant to go, or being nudged out of a wall would fling it.
        static float Slowest(float meant, float went) =>
            meant * went <= 0 ? 0 : MathF.Abs(went) < MathF.Abs(meant) ? went : meant;
    }

    /// <summary>
    /// What coming down does to a biped, as in Halo: Combat Evolved. It is judged
    /// by how fast it met the ground head on, so a glancing landing on a slope is
    /// gentler than one on the flat. Ground too steep to stand on is not ground,
    /// so nothing lands on it.
    /// </summary>
    /// <param name="velocity">How fast it was going as it landed.</param>
    /// <returns>False if the landing killed it.</returns>
    private bool Land(ref BipedData biped, BipedTag tag, Vector3 velocity)
    {
        if (biped.IsDead)
        {
            // A body lands without a thought.
            biped.Landing = Landing.None;
            return true;
        }

        Vector3 ground = _world.Physics.GetGroundVelocity(biped.Object);
        float impact = -Vector3.Dot(velocity - ground, _world.Physics.GetGroundNormal(biped.Object));
        if (impact >= QuietLanding)
        {
            MakeFootEffect(biped, tag, MaterialEffectType.JumpLand);
        }

        if (tag.MinimumHardLandingVelocity > 0 && impact >= tag.MinimumHardLandingVelocity)
        {
            (biped.Landing, biped.LandingEnd) = (Landing.Hard, _world.Tick + EngineInfo.ToTicks(tag.MaximumHardLandingTime));
            PlayOver(ref biped, tag, AnimationAction.LandHard);
        }
        else if (tag.MinimumSoftLandingVelocity > 0 && impact >= tag.MinimumSoftLandingVelocity)
        {
            // The nearer to a hard landing, the longer it lasts.
            float range = tag.MinimumHardLandingVelocity - tag.MinimumSoftLandingVelocity;
            float share = range > 0 ? Math.Clamp((impact - tag.MinimumSoftLandingVelocity) / range, 0, 1) : 1;
            (biped.Landing, biped.LandingEnd) = (Landing.Soft, _world.Tick + EngineInfo.ToTicks(tag.MaximumSoftLandingTime * share));
            PlayOver(ref biped, tag, AnimationAction.LandSoft);
        }
        else
        {
            biped.Landing = Landing.None;
        }

        TagBounds harmful = _world.Level.HarmfulFallSpeed;
        if (harmful.Max <= 0 || impact <= harmful.Min || IsImmuneToFalls(biped, tag)
            || _world.Level.Globals.FallingDamage.Tag is not DamageEffectTag damage)
        {
            return true;
        }

        // The shield takes it first, like any other hit. Whoever hurt it a moment ago is blamed, and otherwise nobody.
        float strength = harmful.Max > harmful.Min ? Math.Clamp((impact - harmful.Min) / (harmful.Max - harmful.Min), 0, 1) : 1;
        DatumHandle handle = biped.Object;
        (DatumHandle attacker, Team team) = FindWhoToBlame(biped);
        Hurt(handle, new DamageHit { Effect = damage, Amount = Damage.Pick(_world, damage, strength), Attacker = attacker, Team = team });
        return IsAlive(handle);
    }

    /// <summary>How long after someone hurt a biped a fall still counts as their doing. Halo's time is not known.</summary>
    private const float SecondsToBlame = 5;

    /// <summary>True if falls do a biped no harm: its tag says so, or a script has.</summary>
    private static bool IsImmuneToFalls(in BipedData biped, BipedTag tag) =>
        (tag.Flags & BipedFlags.ImmuneToFallingDamage) != 0 || (biped.Orders & BipedOrders.NoFallingDamage) != 0;

    /// <summary>Whoever hurt a biped recently enough for a fall to be theirs, with their side, or nobody.</summary>
    private (DatumHandle Attacker, Team Team) FindWhoToBlame(in BipedData biped) =>
        !biped.LastAttacker.IsNone && biped.LastAttacker != biped.Object && _world.Tick - biped.LastAttack <= EngineInfo.ToTicks(SecondsToBlame)
            ? (biped.LastAttacker, biped.LastAttackerTeam)
            : (DatumHandle.None, Team.None);

    /// <summary>Hurts a biped every tick that it falls faster than anything should, so that it dies before it lands.</summary>
    /// <returns>False if that killed it.</returns>
    private bool FallTooFast(ref BipedData biped, BipedTag tag)
    {
        float most = _world.Level.MaximumFallSpeed;
        if (biped.IsDead || most <= 0 || -biped.Velocity.Y <= most || IsImmuneToFalls(biped, tag)
            || _world.Level.Globals.DistanceDamage.Tag is not DamageEffectTag damage)
        {
            return true;
        }

        DatumHandle handle = biped.Object;
        (DatumHandle attacker, Team team) = FindWhoToBlame(biped);
        Hurt(handle, new DamageHit { Effect = damage, Amount = Damage.Pick(_world, damage, 1), Attacker = attacker, Team = team });
        return IsAlive(handle);
    }

    /// <summary>
    /// Running can be heard by actors. Stopping, or being in the air, cannot. This is
    /// what they hear, at a steady beat whatever the character looks like. The steps a
    /// person hears come from the clips. See <see cref="StepFeet"/>.
    /// </summary>
    private void MakeRunningNoise(in BipedData biped, BipedTag tag, int slot)
    {
        const int TicksPerStep = 20;
        var pace = new Vector2(biped.Walking.X, biped.Walking.Z);
        if ((_world.Tick + slot) % TicksPerStep == 0 && biped.IsOnGround != 0 && pace.Length() > tag.RunSpeed / 2)
        {
            _world.Actors.MakeNoise(
                tag.ConstantSoundVolume, _world.Objects.Get(biped.Object).Position, biped.Object, isAtSource: true);
        }
    }

    // ---- Weapons ----

    private void UseWeapons(ref BipedData biped, BipedTag tag)
    {
        if (Melee(ref biped, tag))
        {
            // Its hands are busy, so nothing else can be done with them, and there is nothing to offer the player.
            if (biped.Object == _world.State.Player.Biped)
            {
                _world.State.Hud.ActionWeapon = DatumHandle.None;
            }

            return;
        }

        SwapWeapons(ref biped, tag);
        StepZoom(ref biped, tag);

        // The player is shown what the button would do, so that is worked out whether it is pressed or not.
        bool isPlayer = biped.Object == _world.State.Player.Biped;
        if (isPlayer || IsPressed(biped, PlayerButtons.PickUp))
        {
            // A weapon within reach comes first. Failing that, a seat to get into, or a vehicle to turn back over.
            DatumHandle inReach = FindWeaponInReach(biped);
            int seat = _world.Vehicles.FindSeatInReach(biped.Object, out DatumHandle vehicle);
            DatumHandle overturned = inReach.IsNone && seat < 0 ? FindVehicleToRight(biped) : DatumHandle.None;

            // And failing all of those, a switch. Only a player works one, as in Halo.
            DatumHandle control = isPlayer && inReach.IsNone && seat < 0 && overturned.IsNone
                ? _world.Devices.FindControlInReach(biped.Object) : DatumHandle.None;
            if (isPlayer)
            {
                ref HudData hud = ref _world.State.Hud;
                hud.ActionWeapon = inReach;
                hud.ActionDevice = control;
                (hud.ActionVehicle, hud.ActionSeat) = !inReach.IsNone ? (DatumHandle.None, 0)
                    : seat >= 0 ? (vehicle, seat + 1)
                    : (overturned, overturned.IsNone ? 0 : HudData.TurnOver);
            }

            if (IsPressed(biped, PlayerButtons.PickUp))
            {
                if (!inReach.IsNone)
                {
                    PickUp(ref biped, tag, inReach);
                    _world.State.Hud.ActionWeapon = isPlayer ? DatumHandle.None : _world.State.Hud.ActionWeapon;
                }
                else if (seat >= 0)
                {
                    _world.Vehicles.Enter(biped.Object, vehicle, seat);
                    return;
                }
                else if (!overturned.IsNone)
                {
                    _world.Vehicles.StartRighting(overturned);
                }
                else if (!control.IsNone)
                {
                    _world.Devices.Use(control);
                }
            }
        }

        ActorVariantTag? mind = _world.Actors.FindMind(biped.Object);
        if ((biped.Buttons & PlayerButtons.Grenade) != 0 && biped.Grenades > 0 && _world.Tick >= biped.NextGrenade
            && !GrenadeButtonFires(biped) && (mind?.GrenadeType.Slot ?? tag.Grenade.Slot) is TagSlot grenade)
        {
            biped.Grenades -= mind is not null && (mind.Flags & ActorVariantFlags.HasUnlimitedGrenades) != 0 ? 0 : 1;
            biped.NextGrenade = _world.Tick + EngineInfo.ToTicks(SecondsBetweenGrenades);
            biped.Zoom = 0;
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

    /// <summary>
    /// Steps a weapon's zoom, as in Halo: Combat Evolved. Each press of the button goes to the next step, and
    /// from the last back to none. Nothing happens while the weapon reloads. Zoom ends by itself when the
    /// weapon is reloaded, swapped or put down, when a grenade is thrown, on any damage, and in a seat.
    /// </summary>
    private void StepZoom(ref BipedData biped, BipedTag tag)
    {
        WeaponTag? weapon = biped.IsSeated || biped.Weapon.IsNone ? null : (WeaponTag)_world.Objects.GetDefinition(biped.Weapon);
        if (weapon is not { ZoomLevels: > 0 })
        {
            biped.Zoom = 0;
            return;
        }

        if (!IsPressed(biped, PlayerButtons.Zoom) || _world.State.Weapons.Get(_world.Objects.Get(biped.Weapon).Details).ReloadDone != 0)
        {
            return;
        }

        biped.Zoom = biped.Zoom >= weapon.ZoomLevels ? 0 : biped.Zoom + 1;
        MakeWeaponEffect(biped, tag, biped.Zoom == 0 ? weapon.ZoomOutEffect : weapon.ZoomInEffect);
    }

    /// <summary>Takes someone out of their weapon's zoom, if they are in it.</summary>
    internal void EndZoom(DatumHandle handle)
    {
        if (IsBiped(handle))
        {
            Pool.Get(_world.Objects.Get(handle).Details).Zoom = 0;
        }
    }

    /// <summary>
    /// How much of its speed someone keeps with the weapon they hold: forward and back, and from side to side.
    /// Halo's weapons can slow whoever carries them, all the time or only while zoomed.
    /// </summary>
    private (float Ahead, float Aside) FindWeaponSpeed(in BipedData biped)
    {
        if (biped.Weapon.IsNone || biped.IsSeated || !_world.Objects.Exists(biped.Weapon)
            || _world.Objects.GetDefinition(biped.Weapon) is not WeaponTag weapon
            || (weapon.MovementPenalized == MovementPenalized.WhenZoomed && biped.Zoom == 0))
        {
            return (1, 1);
        }

        return (1 - weapon.ForwardMovementPenalty, 1 - weapon.SidewaysMovementPenalty);
    }

    private void SwapWeapons(ref BipedData biped, BipedTag tag)
    {
        if (IsPressed(biped, PlayerButtons.SwapWeapon) && !biped.SpareWeapon.IsNone)
        {
            biped.Zoom = 0;
            StopReloading(biped.Weapon);
            (biped.Weapon, biped.SpareWeapon) = (biped.SpareWeapon, biped.Weapon);
            MakeWeaponEffect(biped, tag, ((WeaponTag)_world.Objects.GetDefinition(biped.Weapon)).ReadyEffect);
        }
    }

    /// <summary>
    /// True if the weapon someone is using takes the grenade button for its second trigger, as a weapon can in
    /// Halo. They throw no grenades while they use it.
    /// </summary>
    public bool GrenadeButtonFires(in BipedData biped) =>
        FindWeaponInUse(biped) is { IsNone: false } weapon && _world.Objects.GetDefinition(weapon) is WeaponTag { HasSecondaryTrigger: true, SecondaryTriggerOverridesGrenades: true };

    /// <param name="mind">The rank of the actor using it, or null for a player.</param>
    private void UseHeldWeapon(in BipedData biped, BipedTag tag, ActorVariantTag? mind) =>
        Use(biped, tag, mind, biped.Weapon, FindEye(biped, tag), AimRotation(biped), isHeld: true);

    /// <summary>
    /// Reloads and fires a weapon as its user's buttons say. One in the hands fires
    /// from the eyes, so that shots go where it is aimed. A vehicle's fires from
    /// where it is mounted.
    /// </summary>
    /// <param name="mind">The rank of the actor using it, or null for a player.</param>
    /// <param name="from">Where its shots start, and which way they go.</param>
    /// <param name="isHeld">False for a vehicle's weapon, which moves nobody's arms.</param>
    private void Use(
        in BipedData biped, BipedTag tag, ActorVariantTag? mind, DatumHandle handle, Vector3 from, Quaternion aim, bool isHeld)
    {
        ref WeaponData weapon = ref _world.State.Weapons.Get(_world.Objects.Get(handle).Details);
        var weaponTag = (WeaponTag)_world.Objects.GetDefinition(handle);

        // One with no magazine needs no ammunition, so it is never empty and never reloads.
        bool isEmpty = weaponTag.Magazine > 0 && weapon.Rounds == 0;
        Vector3 barrel = isHeld ? FindBarrel(weaponTag) : new Vector3(0, 0, -weaponTag.Size.Z / 2);
        var use = new TriggerUse(biped.Object, mind, handle, from, aim, isHeld, barrel);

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
                Spin(ref weapon.Spin, weaponTag.GetTrigger(0), isHeld: false);
                if (weaponTag.HasSecondaryTrigger)
                {
                    Spin(ref weapon.Spin2, weaponTag.GetTrigger(1), isHeld: false);
                }

                return;
            }

            FinishReload(ref weapon, weaponTag, isActor: mind is not null);
        }

        // Which triggers are held, and which were pulled this tick. The second goes by the first's button if it is
        // slaved to it, as in Halo, and otherwise by its own: the grenade button, for a weapon that takes that over.
        bool hasSecond = weaponTag.HasSecondaryTrigger;
        PlayerButtons second = !hasSecond ? PlayerButtons.None
            : weaponTag.SecondaryTriggerMode == SecondaryTriggerMode.SlavedToPrimary ? PlayerButtons.Fire
            : PlayerButtons.SecondaryTrigger | (weaponTag.SecondaryTriggerOverridesGrenades ? PlayerButtons.Grenade : PlayerButtons.None);
        bool holdsSecond = (biped.Buttons & second) != 0;
        bool pressesSecond = holdsSecond && (biped.LastButtons & second) == 0;
        bool holdsFirst = (biped.Buttons & PlayerButtons.Fire) != 0;
        bool pressesFirst = IsPressed(biped, PlayerButtons.Fire);
        if (holdsSecond && weaponTag.SecondaryTriggerMode == SecondaryTriggerMode.InhibitsPrimary)
        {
            (holdsFirst, pressesFirst) = (false, false);
        }

        // A trigger that works as a switch is on from one pull to the next, and counts as held while it is on.
        if ((weaponTag.TriggerFlags & TriggerFlags.LocksInOnOffState) != 0)
        {
            weapon.Latched ^= pressesFirst ? 1 : 0;
            holdsFirst = (weapon.Latched & 1) != 0;
        }

        if (hasSecond && (weaponTag.SecondaryTrigger[0].Flags & TriggerFlags.LocksInOnOffState) != 0)
        {
            weapon.Latched ^= pressesSecond ? 2 : 0;
            holdsSecond = (weapon.Latched & 2) != 0;
        }

        Spin(ref weapon.Spin, weaponTag.GetTrigger(0), holdsFirst && !isEmpty);
        if (hasSecond)
        {
            Spin(ref weapon.Spin2, weaponTag.GetTrigger(1), holdsSecond && !isEmpty);
        }

        bool pullsTrigger = weaponTag.IsAutomatic || weaponTag.ChargingTime > 0 ? holdsFirst : pressesFirst;
        bool wantsReload = IsPressed(biped, PlayerButtons.Reload) || (pullsTrigger && isEmpty);
        if (wantsReload && weapon.Rounds < weaponTag.Magazine && (weapon.SpareRounds > 0 || mind is not null))
        {
            weapon.ReloadDone = _world.Tick + Math.Max(EngineInfo.ToTicks(weaponTag.ReloadTime), 1);
            EndZoom(use.Biped);
            MakeEffect(weaponTag.ReloadingEffect.Slot);
            if (isHeld)
            {
                _world.Bipeds.PlayOver(biped.Object, AnimationAction.Reload1);
            }

            return;
        }

        // A click for each pull of the trigger, however long it is held. A battery that is used up is as good as empty.
        bool isDrained = weaponTag.HasBattery && weapon.Age >= 1;
        if ((isEmpty || isDrained) && pressesFirst)
        {
            MakeEffect(weaponTag.EmptyEffect.Slot);
        }

        if (weaponTag.LoadsShots)
        {
            // The second trigger only loads, and the first fires what it loaded before anything of its own.
            Load(use, ref weapon, weaponTag, pressesSecond);
            if (weapon.Loaded == 0)
            {
                Pull(use, ref weapon, weaponTag, 0, holdsFirst, pressesFirst);
            }
            else if (FindLoadedShot(weapon, weaponTag) is var loaded && (loaded.IsAutomatic ? holdsFirst : pressesFirst)
                && CanFire(weapon, weaponTag, 0, loaded))
            {
                bool isAlternate = weaponTag.SecondaryTriggerMode == SecondaryTriggerMode.LoadsAlternateAmmunition;
                weapon.Loaded = isAlternate ? weapon.Loaded - 1 : 0;
                Shoot(use, ref weapon, weaponTag, 0, loaded, isCharged: isAlternate);
            }

            return;
        }

        // The first trigger, then the second. Either may blow the weapon up, and then there is nothing left to fire.
        if (!Pull(use, ref weapon, weaponTag, 0, holdsFirst, pressesFirst) || !hasSecond)
        {
            return;
        }

        Pull(use, ref weapon, weaponTag, 1, holdsSecond, pressesSecond);

        // One of the weapon's effects, where the weapon is.
        void MakeEffect(TagSlot? effect) => MakeTriggerEffect(use, effect);
    }

    /// <summary>
    /// Spins a trigger up while it is held and down while it is not, for one whose rate of fire changes as it
    /// fires. The fields are Halo's: a first and a final rate, and a time to get from each to the other.
    /// </summary>
    private static void Spin(ref float spin, in TriggerSpec trigger, bool isHeld)
    {
        if (trigger.FinalShotsPerSecond <= 0)
        {
            return;
        }

        float time = isHeld ? trigger.AccelerationTime : trigger.DecelerationTime;
        float change = time > 0 ? EngineInfo.SecondsPerTick / time : 1;
        spin = Math.Clamp(spin + (isHeld ? change : -change), 0, 1);
    }

    /// <summary>
    /// A weapon whose trigger sticks when it is dropped goes on firing where it lies, as in Halo: it uses
    /// up its rounds, but its battery does not wear. It fires the way it points, from its barrel, at its
    /// first rate of fire, and whoever dropped it is not blamed for what it hits.
    /// </summary>
    private void FireDropped()
    {
        foreach (DatumHandle details in _world.State.Weapons)
        {
            ref WeaponData weapon = ref _world.State.Weapons.Get(details);
            if (!weapon.Owner.IsNone || weapon.Dropped == 0 || _world.Tick < weapon.Dropped
                || _world.Objects.GetDefinition(weapon.Object) is not WeaponTag tag || (tag.TriggerFlags & TriggerFlags.SticksWhenDropped) == 0)
            {
                continue;
            }

            TriggerSpec trigger = tag.GetTrigger(0);
            if (!CanFire(weapon, tag, 0, trigger))
            {
                continue;
            }

            (float heat, _) = FindHeat(weapon, tag);
            if (trigger.HeatGeneratedPerRound > 0)
            {
                heat = Math.Min(heat + trigger.HeatGeneratedPerRound, 1);
                (weapon.Heat, weapon.HeatTick, weapon.IsOverheated) = (heat, _world.Tick, heat >= tag.OverheatedThreshold ? 1 : 0);
            }

            weapon.Rounds -= tag.Magazine > 0 ? Math.Min(trigger.RoundsPerShot, weapon.Rounds) : 0;
            (weapon.NextShot, weapon.LastShot) = (_world.Tick + Math.Max(EngineInfo.ToTicks(1 / trigger.ShotsPerSecond), 1), _world.Tick);
            ObjectData body = _world.Objects.Get(weapon.Object);
            Vector3 barrel = body.Position + Vector3.Transform(new Vector3(0, 0, -tag.Size.Z / 2), body.Rotation);
            float spread = Math.Max(trigger.ErrorAngle.Max, tag.MinimumError);
            for (int i = 0; i < trigger.ProjectilesPerShot; i++)
            {
                _world.Projectiles.Fire(trigger.Projectile!, DatumHandle.None, barrel, Vector3.Transform(Scatter(spread), body.Rotation));
            }

            _world.Actors.MakeNoise(trigger.FiringNoise, barrel, DatumHandle.None, isAtSource: true);
            _world.Effects.Create(trigger.FiringEffect, barrel, Vector3.Transform(-Vector3.UnitZ, body.Rotation));
        }
    }

    /// <summary>
    /// Loads one more shot with a pull of a second trigger that loads. It takes the second trigger's time
    /// between pulls, shows its charging effect, and stops at the most the weapon holds or the magazine can pay for.
    /// This is this engine's own rule: Halo names the two modes and nothing published says what they did.
    /// </summary>
    private void Load(in TriggerUse use, ref WeaponData weapon, WeaponTag tag, bool isPressed)
    {
        if (!isPressed || weapon.Loaded >= tag.MaximumAlternateShotsLoaded || _world.Tick < weapon.NextShot2)
        {
            return;
        }

        weapon.Loaded++;
        if (tag.Magazine > 0 && FindLoadedShot(weapon, tag).RoundsPerShot > weapon.Rounds)
        {
            // There are not the rounds for one more.
            weapon.Loaded--;
            return;
        }

        TriggerSpec second = tag.GetTrigger(1);
        weapon.NextShot2 = _world.Tick + Math.Max(EngineInfo.ToTicks(1 / second.ShotsPerSecond), 1);
        MakeTriggerEffect(use, second.ChargingEffect);
    }

    /// <summary>
    /// What the first trigger fires while shots are loaded: one of the second trigger's, or its own shot as
    /// many times over as there are shots loaded, and one more.
    /// </summary>
    private static TriggerSpec FindLoadedShot(in WeaponData weapon, WeaponTag tag)
    {
        TriggerSpec own = tag.GetTrigger(0);
        return tag.SecondaryTriggerMode == SecondaryTriggerMode.LoadsAlternateAmmunition
            ? tag.GetTrigger(1) with { IsAutomatic = own.IsAutomatic, ChargingTime = 0 }
            : own with { ProjectilesPerShot = own.ProjectilesPerShot * (weapon.Loaded + 1), RoundsPerShot = own.RoundsPerShot * (weapon.Loaded + 1), ChargingTime = 0 };
    }

    /// <summary>Who is using a weapon this tick, and from where.</summary>
    private readonly record struct TriggerUse(
        DatumHandle Biped, ActorVariantTag? Mind, DatumHandle Weapon, Vector3 From, Quaternion Aim, bool IsHeld, Vector3 Barrel);

    private void MakeTriggerEffect(in TriggerUse use, TagSlot? effect)
    {
        if (effect is not null)
        {
            _world.Effects.Create(
                effect, use.From + Vector3.Transform(use.IsHeld ? HandPosition : Vector3.Zero, use.Aim), Vector3.Transform(-Vector3.UnitZ, use.Aim));
        }
    }

    /// <summary>
    /// Works one trigger of a weapon for a tick. One that fires at once fires when it is pulled, or for as
    /// long as it is held if it is automatic. One that must be charged charges while it is held and fires
    /// when it is let go. Held too long, it does what its overcharged action says.
    /// <para>
    /// What a charged trigger fires is Halo's plasma pistol's way, as others have worked it out: a first
    /// trigger with a second behind it fires its own shot if it is let go early, and the second trigger's
    /// shot once it is charged. Any other fires nothing if it is let go early, and its own shot once charged.
    /// </para>
    /// </summary>
    /// <param name="index">0 for the first trigger, 1 for the second.</param>
    /// <returns>False if the weapon blew up, and is gone.</returns>
    private bool Pull(in TriggerUse use, ref WeaponData weapon, WeaponTag tag, int index, bool isHeld, bool isPressed)
    {
        TriggerSpec trigger = tag.GetTrigger(index);
        bool canFire = CanFire(weapon, tag, index, trigger);
        if (!trigger.Charges)
        {
            return !((trigger.IsAutomatic ? isHeld : isPressed) && canFire) || Shoot(use, ref weapon, tag, index, trigger, isCharged: false);
        }

        ref int charge = ref (index == 0 ? ref weapon.Charge : ref weapon.Charge2);
        ref int chargeTick = ref (index == 0 ? ref weapon.ChargeTick : ref weapon.ChargeTick2);
        ref int spew = ref (index == 0 ? ref weapon.Spew : ref weapon.Spew2);
        bool firesSecond = index == 0 && tag.HasSecondaryTrigger && tag.SecondaryTriggerMode == SecondaryTriggerMode.Normal;
        if (_world.Tick < spew)
        {
            // It discharged by itself and is spewing, as Halo has it: it goes on firing whether or not it is held,
            // at its rate of fire, or every tick if its flag says so. It still counts as having gone off.
            (charge, chargeTick) = (-1, _world.Tick);
            int from = firesSecond ? 1 : index;
            TriggerSpec spewed = tag.GetTrigger(from);
            return !CanFire(weapon, tag, from, spewed, ignoresRate: trigger.Has(TriggerFlags.DischargingSpews))
                || Shoot(use, ref weapon, tag, from, spewed, isCharged: true);
        }

        // Only what it had a tick ago counts. A weapon put away while it charged starts again from nothing.
        int had = chargeTick == _world.Tick - 1 ? charge : 0;
        if (!isHeld)
        {
            // Let go. Nothing more comes of one that had already gone off by itself.
            (charge, chargeTick) = (0, 0);
            return had >= trigger.ChargingTicks ? ShootCharged(use, ref weapon, tag, index, firesSecond)
                : !(had > 0 && firesSecond && canFire) || Shoot(use, ref weapon, tag, index, trigger, isCharged: false);
        }

        if (had < 0 && !trigger.IsAutomatic)
        {
            // It went off by itself. It must be let go before it will charge again.
            (charge, chargeTick) = (had, _world.Tick);
            return true;
        }

        if (!canFire)
        {
            (charge, chargeTick) = (0, 0);
            return true;
        }

        had = Math.Max(had, 0);
        if (had == 0)
        {
            MakeTriggerEffect(use, trigger.ChargingEffect);
        }

        (charge, chargeTick) = (had + 1, _world.Tick);
        if (charge >= trigger.ChargingTicks && weapon.HeatTick < _world.Tick)
        {
            // A charged weapon does not cool, as in Halo: the time it is held charged does not count.
            weapon.HeatTick++;
        }

        if (trigger.OverchargedAction == OverchargedAction.None || charge < trigger.ChargingTicks + EngineInfo.ToTicks(trigger.ChargedTime))
        {
            return true;
        }

        // Held charged for as long as it can be. Only a weapon in someone's hands blows up: a vehicle's lets fly.
        charge = -1;
        if (trigger.OverchargedAction == OverchargedAction.Explode && use.IsHeld)
        {
            BlowUp(use, tag);
            return false;
        }

        spew = trigger.SpewTime > 0 ? _world.Tick + 1 + EngineInfo.ToTicks(trigger.SpewTime) : 0;
        return ShootCharged(use, ref weapon, tag, index, firesSecond);
    }

    /// <summary>True if a trigger could fire this tick: it has the rounds, the battery and the time, and the weapon is not too hot.</summary>
    /// <param name="ignoresRate">True to leave out the wait since its last shot.</param>
    private bool CanFire(in WeaponData weapon, WeaponTag tag, int index, in TriggerSpec trigger, bool ignoresRate = false) =>
        !(tag.Magazine > 0 && weapon.Rounds < (trigger.Has(TriggerFlags.CanFireWithPartialAmmo) ? 1 : trigger.RoundsPerShot))
        && !(tag.HasBattery && weapon.Age >= 1) && !FindHeat(weapon, tag).IsOverheated
        && (ignoresRate || _world.Tick >= (index == 0 ? weapon.NextShot : weapon.NextShot2)) && trigger.Projectile is not null;

    /// <summary>Fires what a charged trigger fires: the second trigger's shot, or its own.</summary>
    /// <returns>False if the weapon blew up, and is gone.</returns>
    private bool ShootCharged(in TriggerUse use, ref WeaponData weapon, WeaponTag tag, int index, bool firesSecond)
    {
        int from = firesSecond ? 1 : index;
        TriggerSpec trigger = tag.GetTrigger(from);
        return !(firesSecond ? CanFire(weapon, tag, 1, trigger) : trigger.Projectile is not null) || Shoot(use, ref weapon, tag, from, trigger, isCharged: true);
    }

    /// <summary>How far a weapon's trigger is towards being charged, from 0 to 1, or null if it is not charging.</summary>
    /// <param name="index">0 for the first trigger, 1 for the second.</param>
    public float? FindCharge(in WeaponData weapon, WeaponTag tag, int index)
    {
        if (index == 1 && !tag.HasSecondaryTrigger)
        {
            return null;
        }

        TriggerSpec trigger = tag.GetTrigger(index);
        (int charge, int tick) = index == 0 ? (weapon.Charge, weapon.ChargeTick) : (weapon.Charge2, weapon.ChargeTick2);
        return trigger.Charges && charge > 0 && tick >= _world.Tick - 1 ? Math.Min(charge / (float)trigger.ChargingTicks, 1) : null;
    }

    /// <summary>Fires one shot from a trigger that is ready to.</summary>
    /// <returns>False if the weapon blew up, and is gone.</returns>
    /// <param name="isCharged">True for the shot a full charge lets go.</param>
    private bool Shoot(in TriggerUse use, ref WeaponData weapon, WeaponTag weaponTag, int index, in TriggerSpec trigger, bool isCharged)
    {
        ActorVariantTag? mind = use.Mind;
        (float heat, _) = FindHeat(weapon, weaponTag);
        if (trigger.HeatGeneratedPerRound > 0)
        {
            // An actor's weapon stops just short of overheating, as in Halo, so it never has to wait for it.
            heat += trigger.HeatGeneratedPerRound;
            bool overheats = mind is null && heat >= weaponTag.OverheatedThreshold;
            heat = Math.Min(heat, overheats ? 1 : Math.Max(weaponTag.OverheatedThreshold - 0.001f, 0));
            (weapon.Heat, weapon.HeatTick, weapon.IsOverheated) = (heat, _world.Tick, overheats ? 1 : 0);
            if (overheats)
            {
                MakeTriggerEffect(use, weaponTag.OverheatedEffect.Slot);
            }
        }

        // The battery wears with each shot, and a worn one fires more slowly. An actor's never wears, as its ammunition never runs out.
        weapon.Rounds -= weaponTag.Magazine > 0 ? Math.Min(trigger.RoundsPerShot, weapon.Rounds) : 0;
        weapon.Age = mind is null ? Math.Min(weapon.Age + trigger.AgeGeneratedPerRound, 1) : weapon.Age;
        float slowed = 1 + weaponTag.AgeRateOfFirePenalty * weapon.Age;
        int wait = _world.Tick + Math.Max(EngineInfo.ToTicks(1 / weaponTag.FindShotsPerSecond(weapon.Spin) * slowed), 1);
        weapon.LastShot = _world.Tick;
        if (index == 0)
        {
            weapon.NextShot = wait;
        }
        else
        {
            // A shot from the second trigger makes the first wait its usual time too.
            weapon.NextShot = Math.Max(weapon.NextShot, wait);
            weapon.NextShot2 = _world.Tick + Math.Max(EngineInfo.ToTicks(1 / trigger.FindShotsPerSecond(weapon.Spin2) * slowed), 1);
        }

        if (weaponTag.AgeMisfireChance > 0 && weapon.Age > weaponTag.AgeMisfireStart)
        {
            // A misfire has cost its heat and battery already, and nothing comes out.
            float worn = (weapon.Age - weaponTag.AgeMisfireStart) / Math.Max(1 - weaponTag.AgeMisfireStart, 0.0001f);
            if (_world.State.Random.NextUnit() < weaponTag.AgeMisfireChance * worn)
            {
                MakeTriggerEffect(use, weaponTag.EmptyEffect.Slot);
                return true;
            }
        }

        // Firing shows up someone who is camouflaged, though never quite all the way.
        ref BipedData shooter = ref Pool.Get(_world.Objects.Get(use.Biped).Details);
        shooter.Camo = Math.Max(shooter.Camo - weaponTag.ActiveCamoDing, Math.Min(shooter.Camo, LeastCamouflageAfterAShot));

        // A player with a controller is helped towards whoever they are aiming at.
        Vector3 eye = use.From;
        Quaternion aim = use.IsHeld && mind is null ? _world.Player.BendShot(use.Biped, weaponTag, eye, use.Aim) : use.Aim;
        TagBounds error = trigger.ErrorAngle;
        float spread = mind?.ProjectileError > 0
            ? _world.Actors.Get(use.Biped).Attack.Error
            : Math.Max(error.Min + (error.Max - error.Min) * weapon.Error, weaponTag.MinimumError);
        if (trigger.Has(TriggerFlags.UseErrorWhenUnzoomed) && shooter.Zoom != 0)
        {
            // Zoomed, it goes exactly where it is aimed.
            spread = 0;
        }

        // Shots start at the eyes, so that they go where the crosshair is, unless the trigger says the barrel.
        Vector3 start = trigger.Has(TriggerFlags.ProjectilesUseWeaponOrigin) ? eye + Vector3.Transform(use.Barrel, aim) : eye;
        float scale = mind?.WeaponDamageModifier > 0 ? mind.WeaponDamageModifier : 1;
        if (mind is not null && (index == 1 || isCharged))
        {
            // An actor's charged shots and second trigger are its special fire, with a scale and an error of their own, as in Halo.
            scale *= mind.SpecialDamageModifier > 0 ? mind.SpecialDamageModifier : 1;
            spread += mind.SpecialProjectileError;
        }

        // A shot that homes follows whoever it was fired at: an actor's target while it can see them, or whoever
        // the player's aim was on.
        DatumHandle target = mind is not null
            ? _world.Actors.FindHomingTarget(use.Biped, eye, Vector3.Transform(-Vector3.UnitZ, aim))
            : _world.Player.FindHomingTarget(use.Biped);
        Vector3 together = trigger.Has(TriggerFlags.ProjectilesHaveIdenticalError) ? Scatter(spread) : default;
        for (int i = 0; i < trigger.ProjectilesPerShot; i++)
        {
            Vector3 strayed = trigger.Has(TriggerFlags.ProjectilesHaveIdenticalError) ? together : Scatter(spread);
            _world.Projectiles.Fire(trigger.Projectile!, use.Biped, start, Vector3.Transform(strayed, aim), damageScale: scale, target: target);
        }

        if (use.Biped == _world.State.Player.Biped)
        {
            _world.Hud.NoteFiring(weaponTag);
        }

        _world.Actors.MakeNoise(trigger.FiringNoise, eye, use.Biped, isAtSource: true);
        if (use.IsHeld)
        {
            _world.Bipeds.PlayOver(use.Biped, AnimationAction.Fire1);
        }

        _world.Effects.Create(trigger.FiringEffect, eye + Vector3.Transform(use.Barrel, aim), Vector3.Transform(-Vector3.UnitZ, aim));

        // Too hot, a weapon in someone's hands may blow up, as in Halo. An actor's never gets that hot.
        if (use.IsHeld && weaponTag.HeatDetonationThreshold > 0 && heat >= weaponTag.HeatDetonationThreshold
            && _world.State.Random.NextUnit() < weaponTag.HeatDetonationFraction)
        {
            BlowUp(use, weaponTag);
            return false;
        }

        return true;
    }

    /// <summary>Blows a weapon up in its holder's hands. It is gone, and they hold their other one if they have one.</summary>
    private void BlowUp(in TriggerUse use, WeaponTag weaponTag)
    {
        Vector3 where = use.From + Vector3.Transform(HandPosition, use.Aim);
        ref BipedData holder = ref Pool.Get(_world.Objects.Get(use.Biped).Details);
        (holder.Weapon, holder.SpareWeapon) = holder.Weapon == use.Weapon ? (holder.SpareWeapon, DatumHandle.None) : (holder.Weapon, holder.SpareWeapon);
        _world.Objects.Destroy(use.Weapon);
        _world.Effects.Create(weaponTag.DetonationEffect.Slot, where, Vector3.UnitY);
        if (weaponTag.DetonationDamageEffect.Tag is DamageEffectTag blast)
        {
            // Nobody is spared, least of all whoever was holding it.
            Damage.Explode(_world, blast, where, 1, DatumHandle.None, Team.None);
        }
    }

    // ---- Melee ----

    /// <summary>
    /// Starts a melee when the button is held and the last one is over, and lands
    /// its blow when the time comes. The times come from the first-person clip of
    /// the weapon in hand, as in Halo: Combat Evolved.
    /// </summary>
    /// <returns>True while its hands are busy with one.</returns>
    private bool Melee(ref BipedData biped, BipedTag tag)
    {
        int tick = _world.Tick;
        if (biped.MeleeHit != 0 && tick >= biped.MeleeHit)
        {
            biped.MeleeHit = 0;
            Strike(ref biped, tag);
        }

        if (tick < biped.MeleeEnd)
        {
            return true;
        }

        // A melee cannot start while zoomed, as Halo: Combat Evolved is said to have it.
        if ((biped.Buttons & PlayerButtons.Melee) == 0 || biped.Zoom != 0 || FindMeleeDamage(biped, tag) is null)
        {
            return false;
        }

        WeaponTag weapon = FindWeaponTag(biped) ?? BareHands;
        (int hit, int busy) = FindMeleeTimes(weapon);
        (biped.MeleeStart, biped.MeleeHit, biped.MeleeEnd) = (tick, tick + hit, tick + busy);
        biped.MeleeTarget = FindLungeTarget(biped, tag, weapon);
        if (!biped.Weapon.IsNone)
        {
            // A reload that is more than half done goes through. One that is not is lost.
            ref WeaponData held = ref _world.State.Weapons.Get(_world.Objects.Get(biped.Weapon).Details);
            if (held.ReloadDone != 0 && 2 * (held.ReloadDone - tick) < Math.Max(EngineInfo.ToTicks(weapon.ReloadTime), 1))
            {
                FinishReload(ref held, weapon, isActor: _world.Actors.FindMind(biped.Object) is not null);
            }

            held.ReloadDone = 0;
        }

        if (biped.Object == _world.State.Player.Biped)
        {
            _world.Hud.NoteMelee(weapon);
        }

        PlayOver(ref biped, tag, AnimationAction.Melee);
        return true;
    }

    /// <summary>Puts the rounds of a finished reload in the magazine. Actors never run out, or a long fight would end with everyone standing around.</summary>
    private static void FinishReload(ref WeaponData weapon, WeaponTag tag, bool isActor)
    {
        int missing = tag.Magazine - weapon.Rounds;
        int loaded = isActor ? missing : Math.Min(missing, weapon.SpareRounds);
        weapon.Rounds += loaded;
        weapon.SpareRounds -= isActor ? 0 : loaded;
        weapon.ReloadDone = 0;
    }

    /// <summary>
    /// How far in front of it a biped's melee reaches, or 0 if it cannot melee now:
    /// it has nothing to strike with, it is in a seat, or its hands are busy with one.
    /// </summary>
    internal float FindMeleeReach(DatumHandle handle)
    {
        BipedData biped = Get(handle);
        var tag = (BipedTag)_world.Objects.GetDefinition(handle);
        return biped.IsDead || biped.IsSeated || _world.Tick < biped.MeleeEnd || FindMeleeDamage(biped, tag) is null
            ? 0
            : (FindWeaponTag(biped) ?? BareHands).DamagePyramidDepth;
    }

    private WeaponTag? FindWeaponTag(in BipedData biped) =>
        biped.Weapon.IsNone ? null : (WeaponTag)_world.Objects.GetDefinition(biped.Weapon);

    /// <summary>What a biped's melee does: its weapon's, or its own if it has no weapon or the weapon has none.</summary>
    /// <summary>The least a biped's melee does, which is what a blow from standing still does. 0 for one that has none.</summary>
    internal float FindLeastMeleeDamage(in BipedData biped, BipedTag tag) => FindMeleeDamage(biped, tag)?.DamageLowerBound ?? 0;

    private DamageEffectTag? FindMeleeDamage(in BipedData biped, BipedTag tag) =>
        FindWeaponTag(biped)?.MeleeDamage.Tag ?? tag.MeleeDamage.Tag;

    /// <summary>
    /// How many ticks after the button a melee's blow lands, and how many until the
    /// hands are free: the clip's key frame and one more, and three quarters of its
    /// length, as in Halo: Combat Evolved. A weapon with no such clip gets fixed times.
    /// </summary>
    private static (int Hit, int Busy) FindMeleeTimes(WeaponTag weapon)
    {
        if (weapon.FirstPersonAnimations.Tag is not AnimationGraphTag graph
            || graph.FindFirstPerson(FirstPersonAction.Melee) is not (>= 0 and int index))
        {
            return (EngineInfo.ToTicks(MeleeHitSeconds), EngineInfo.ToTicks(MeleeBusySeconds));
        }

        AnimationClip clip = graph.Animations[index];
        float ticksPerFrame = EngineInfo.TicksPerSecond / clip.FramesPerSecond;
        int key = clip.KeyFrameIndex >= 0 ? Math.Min(clip.KeyFrameIndex, clip.FrameCount - 1) : clip.FrameCount / 3;
        int hit = Math.Max((int)MathF.Round((key + 1) * ticksPerFrame), 1);
        return (hit, Math.Max((int)MathF.Round((clip.FrameCount - clip.FrameCount / 4) * ticksPerFrame), hit + 1));
    }

    /// <summary>
    /// The nearest enemy within the weapon's lunge range that is close to where the
    /// biped is aiming and not behind a wall, or none. This is Halo 2's addition.
    /// </summary>
    private DatumHandle FindLungeTarget(in BipedData biped, BipedTag tag, WeaponTag weapon)
    {
        Vector3 eye = FindEye(biped, tag);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, AimRotation(biped));
        float cosine = MathF.Cos(weapon.MeleeLungeAngle * (MathF.PI / 180));
        DatumHandle nearest = DatumHandle.None;
        float nearestDistance = weapon.MeleeLungeRange;
        foreach (DatumHandle details in Pool)
        {
            ref readonly BipedData other = ref Pool.Get(details);
            if (other.Object == biped.Object || other.IsDead || !_world.Actors.Allegiances.AreEnemies(biped.Team, other.Team))
            {
                continue;
            }

            // Measured to the part of them nearest the height of the eyes, so that a level aim counts close up.
            Vector3 place = _world.Objects.Get(other.Object).Position;
            float half = ((BipedTag)_world.Objects.GetDefinition(other.Object)).Size.Y / 2;
            Vector3 to = place with { Y = Math.Clamp(eye.Y, place.Y - half, place.Y + half) } - eye;
            float distance = to.Length();
            if (distance > 0.01f && distance < nearestDistance && Vector3.Dot(to / distance, forward) >= cosine
                && RayCaster.Cast(_world, eye, to / distance, distance, RayTarget.Scenery) is null)
            {
                (nearest, nearestDistance) = (other.Object, distance);
            }
        }

        return nearest;
    }

    /// <summary>
    /// Which way a biped is pulled while its melee swings at someone, at a run, or
    /// null if it is not. It is steered like any other movement and never jumps
    /// there. It stops once it is near enough for the blow to reach.
    /// </summary>
    private Vector3? FindLunge(in BipedData biped, BipedTag tag)
    {
        if (biped.MeleeHit == 0 || !IsAlive(biped.MeleeTarget))
        {
            return null;
        }

        Vector3 to = _world.Objects.Get(biped.MeleeTarget).Position - _world.Objects.Get(biped.Object).Position;
        to.Y = 0;
        float distance = to.Length();
        float reach = (FindWeaponTag(biped) ?? BareHands).DamagePyramidDepth * LungeStopsAt;
        return distance > reach ? to / distance * tag.RunSpeed : null;
    }

    /// <summary>
    /// Lands a melee. Lines fan out from the eyes across the space the weapon can
    /// reach, as Halo: Combat Evolved's do, shaped by Halo 2's pyramid. The nearest
    /// biped any of them meets takes it. Failing that the nearest other thing is
    /// shoved, and a wall is only struck.
    /// </summary>
    private void Strike(ref BipedData biped, BipedTag tag)
    {
        if (FindMeleeDamage(biped, tag) is not DamageEffectTag damage)
        {
            return;
        }

        const int Lines = 5;
        WeaponTag weapon = FindWeaponTag(biped) ?? BareHands;
        Vector3 eye = FindEye(biped, tag);
        Quaternion aim = AimRotation(biped);
        float width = weapon.DamagePyramidWidth * (MathF.PI / 180);
        float height = weapon.DamagePyramidHeight * (MathF.PI / 180);
        RayHit? nearest = null;
        bool isBiped = false;
        for (int i = 0; i < Lines * Lines; i++)
        {
            float yaw = (i % Lines / (Lines - 1f) - 0.5f) * width;
            float pitch = (i / Lines / (Lines - 1f) - 0.5f) * height;
            Vector3 direction = Vector3.Transform(-Vector3.UnitZ, aim * Quaternion.CreateFromYawPitchRoll(yaw, pitch, 0));
            if (RayCaster.Cast(_world, eye, direction, weapon.DamagePyramidDepth, RayTarget.Solid, 0, biped.Object) is not RayHit hit)
            {
                continue;
            }

            bool hitBiped = !hit.Handle.IsNone && _world.Objects.Get(hit.Handle).Type == ObjectType.Biped;
            if (nearest is null || (hitBiped && !isBiped) || (hitBiped == isBiped && hit.Distance < nearest.Value.Distance))
            {
                (nearest, isBiped) = (hit, hitBiped);
            }
        }

        if (nearest is not RayHit struck)
        {
            return;
        }

        // What it sounds like depends on what was struck.
        _world.Effects.Create(_world.Level.Globals.FindMeleeHitEffect(MaterialFinder.Find(_world, struck)), struck.Point, struck.Normal);
        _world.Actors.MakeNoise(NoiseVolume.Medium, struck.Point, biped.Object, isAtSource: false);
        if (struck.Handle.IsNone)
        {
            // A wall of the level, or a piece of it that a blow can break.
            _world.Breakables.Hurt(struck.Surface, damage.DamageUpperBound.Min);
            return;
        }

        Vector3 position = _world.Objects.Get(biped.Object).Position;
        if (isBiped && damage.SideEffect == DamageSideEffect.LethalToTheUnsuspecting && IsUnsuspecting(struck.Handle, position))
        {
            // It is thrown forward, away from whoever was behind it.
            Die(struck.Handle, new DamageHit { Attacker = biped.Object, Team = biped.Team, Point = struck.Point }, isHard: true);
            return;
        }

        // Harder the faster it is going forward, and hardest after a while in the air.
        var forward = new Vector3(-MathF.Sin(biped.Yaw), 0, -MathF.Cos(biped.Yaw));
        float strength = Math.Clamp(Vector3.Dot(biped.Velocity, forward) / Math.Max(tag.RunSpeed, 0.01f), 0, 1);
        if (biped.IsOnGround == 0 && _world.Tick - biped.AirStart > EngineInfo.ToTicks(MeleeJumpSeconds))
        {
            strength = MeleeJumpStrength;
        }

        // It lands on no part in particular, as an explosion does, so it is never a headshot.
        Damage.Apply(_world, struck.Handle, new DamageHit
        {
            Effect = damage,
            Amount = Damage.Pick(_world, damage, strength),
            Push = Vector3.Transform(-Vector3.UnitZ, aim) * damage.Push,
            Point = struck.Point,
            Attacker = biped.Object,
            Team = biped.Team,
        });
    }

    /// <summary>
    /// True for someone a melee kills outright: the attacker is behind them, going
    /// by which way they are looking, up or down included, and they are not of a
    /// kind that this never happens to.
    /// </summary>
    private bool IsUnsuspecting(DatumHandle victim, Vector3 attacker)
    {
        if ((((BipedTag)_world.Objects.GetDefinition(victim)).Flags & BipedFlags.NotInstantlyKilledByMelee) != 0)
        {
            return false;
        }

        // Someone asleep is unsuspecting from any side, as in Halo.
        Vector3 looking = Vector3.Transform(-Vector3.UnitZ, AimRotation(Get(victim)));
        return _world.Actors.IsAsleep(victim) || Vector3.Dot(attacker - _world.Objects.Get(victim).Position, looking) < 0;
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

        biped.Zoom = 0;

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

    /// <summary>How hot a weapon is right now, from 0 to 1, and whether it is overheated and so will not fire.</summary>
    public (float Heat, bool IsOverheated) FindHeat(in WeaponData weapon, WeaponTag tag) =>
        !tag.HeatsUp
            ? (0, false)
            : tag.FindHeat(weapon.Heat, weapon.IsOverheated != 0, (_world.Tick - weapon.HeatTick) * EngineInfo.SecondsPerTick, weapon.Age);

    private void Drop(ref BipedData biped, DatumHandle weapon, Vector3 velocity)
    {
        if (!_world.Objects.Exists(weapon))
        {
            return;
        }

        StopReloading(weapon);
        // A switch that was on is off again, and one that had spun up has stopped. This is not Halo's way with
        // the switch: there, a weapon dropped while it was on goes on firing.
        ref WeaponData dropped = ref _world.State.Weapons.Get(_world.Objects.Get(weapon).Details);
        (dropped.Latched, dropped.Spin, dropped.Spin2) = (0, 0, 0);
        biped.Zoom = biped.Weapon == weapon ? 0 : biped.Zoom;
        biped.Weapon = biped.Weapon == weapon ? DatumHandle.None : biped.Weapon;
        biped.SpareWeapon = biped.SpareWeapon == weapon ? DatumHandle.None : biped.SpareWeapon;
        // With no room for one more loose thing, something loose that no player is near goes. Failing that, this does.
        if (!_world.Physics.HasRoomFor(ObjectType.Weapon)
            && !(_world.Objects.RemoveLoose(onlyWeapons: false, evenNearPlayers: false) && _world.Physics.HasRoomFor(ObjectType.Weapon)))
        {
            _world.Objects.Destroy(weapon);
            return;
        }

        (dropped.Owner, dropped.Dropped) = (DatumHandle.None, _world.Tick + 1);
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

    internal Vector3 FindEye(in BipedData biped, BipedTag tag) =>
        _world.Objects.Get(biped.Object).Position + new Vector3(0, FindEyeOffset(biped, tag), 0);

    /// <summary>True only on the tick a button goes down.</summary>
    private static bool IsPressed(in BipedData biped, PlayerButtons button) =>
        (biped.Buttons & ~biped.LastButtons & button) != 0;
}
