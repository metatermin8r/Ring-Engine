using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>
/// Decides what every actor does. Like a player, it can only work the controls of
/// its biped, and only knows what it has seen and heard. See <see cref="Senses"/>.
/// </summary>
public sealed class ActorSystem
{
    /// <summary>How near its post counts as being there.</summary>
    private const float PostReach = 1;

    /// <summary>How far from where it lost someone it goes on to look.</summary>
    private const float SearchReach = 9;

    private const float SecondsOfInterest = 4;
    private const float SecondsPerLook = 0.9f;

    private const float RadiansPerDegree = MathF.PI / 180;

    /// <summary>The most actors that may pick a firing position in one tick. The rest wait their turn.</summary>
    private const int TurnsPerTick = 3;

    private readonly World _world;
    private readonly Senses _senses;
    private readonly Combat _combat;

    /// <summary>How actors fight. For tests.</summary>
    internal Combat Fighting => _combat;

    /// <summary>How many more may pick a firing position this tick. Not game state: it starts afresh every tick.</summary>
    private int _turns;

    internal ActorSystem(World world)
    {
        _world = world;
        _senses = new Senses(world, this);
        _combat = new Combat(world, this);
        Squads = new Squads(world, this, _senses);
        Positions = new Positions(world, this, _senses, Squads, _combat);
        Morale = new Morale(world, this, _senses, Squads, Positions);
        Speech = new Speech(world);
        Allegiances = new Allegiances(world);
        Conversations = new Conversations(world, _senses);
        Riding = new Riding(world, Squads);
        Orders = new Orders(world, Squads);
    }

    /// <summary>Gets actors into vehicles.</summary>
    internal Riding Riding { get; }

    internal Orders Orders { get; }

    /// <summary>The level's conversations, and how each is going.</summary>
    public Conversations Conversations { get; }

    /// <summary>Which sides have agreed not to fight.</summary>
    public Allegiances Allegiances { get; }

    /// <summary>What scripts can ask of encounters and squads.</summary>
    internal Squads Squads { get; }

    internal Positions Positions { get; }

    internal Morale Morale { get; }

    internal Speech Speech { get; }

    /// <summary>What was said during the last tick, for a front-end to play. Only valid until the next tick.</summary>
    public ReadOnlySpan<SpeechData> Spoken => Speech.Spoken;

    /// <summary>Gets ready for a tick. Call before anything else in it.</summary>
    internal void StartTick() => Speech.StartTick();

    /// <summary>Sets up what encounters start out doing. Call when a level starts, before anyone is placed.</summary>
    internal void StartLevel()
    {
        Allegiances.StartLevel();
        Squads.StartLevel();
    }

    /// <summary>Tells whoever could see a biped that it has died. Call just before it is removed.</summary>
    internal void NoticeDeath(DatumHandle biped) => Morale.NoticeDeath(biped);

    /// <summary>
    /// Picking a firing position means checking the view from every one of them, so
    /// only a few actors do it in any one tick. Returns false if this one has to wait.
    /// </summary>
    internal bool TakeTurn()
    {
        if (_turns == 0)
        {
            return false;
        }

        _turns--;
        return true;
    }

    /// <summary>
    /// For editors: how much an actor likes each firing position of its encounter
    /// right now. Higher is better, and one it may not use is not a number at all.
    /// </summary>
    /// <param name="chosen">The one it has picked, or -1.</param>
    /// <returns>How many positions were scored. 0 if the biped is no actor, or has no use for any.</returns>
    public int ScorePositions(DatumHandle biped, Span<float> scores, out int chosen)
    {
        ObjectData body = _world.Objects.Get(biped);
        ref readonly ActorData actor = ref Actors[body.Details.Index];
        chosen = actor.Position - 1;
        if (!actor.IsActive || actor.Encounter == 0)
        {
            return 0;
        }

        int target = FindTarget(actor, _world.State.Bipeds.Get(body.Details), body.Position);
        Vector3 feet = FindFeet(body, (BipedTag)_world.Objects.GetDefinition(biped));
        return Positions.Score(
            actor, _world.State.Bipeds.Get(body.Details), feet, target < 0 ? null : _world.At(actor.Props[target].Position), scores);
    }

    private Span<ActorData> Actors => _world.State.Actors.Items;

    /// <summary>The mind of a biped. Not active if it has none. Only valid until the next tick.</summary>
    public ref readonly ActorData Get(DatumHandle biped) => ref Actors[_world.Objects.Get(biped).Details.Index];

    /// <summary>The tags of an active actor.</summary>
    public (ActorVariantTag Variant, ActorTag Actor) GetTags(in ActorData actor)
    {
        var variant = (ActorVariantTag)_world.Level.Actors[actor.Variant - 1].Tag;
        return (variant, variant.ActorDefinition.Tag ?? _world.Level.DefaultActor);
    }

    /// <summary>How far from straight at its target an actor may fire and still have a homing shot follow them: 30 degrees, as a cosine.</summary>
    private const float HomingCone = 0.866f;

    /// <summary>
    /// Who a homing shot that an actor fires now should follow: the enemy it is
    /// attacking, if it can see them at this moment and is firing their way. A burst
    /// at where someone was last seen follows nobody, and neither does a shot at a
    /// crate that is in the way, so a shot never finds someone its actor has lost.
    /// Halo's rule for an actor's homing shots is not known to us. This is ours.
    /// </summary>
    /// <param name="from">Where the shot starts.</param>
    /// <param name="direction">Which way it is fired. Must have a length of 1.</param>
    internal DatumHandle FindHomingTarget(DatumHandle biped, Vector3 from, Vector3 direction)
    {
        ref readonly ActorData actor = ref Get(biped);
        DatumHandle target = actor.Attack.Target;
        int known = target.IsNone ? -1 : Senses.FindProp(actor, target);
        if (known < 0 || actor.Props[known].IsVisible == 0 || !_world.Objects.Exists(target))
        {
            return DatumHandle.None;
        }

        Vector3 to = _world.Objects.Get(target).Position - from;
        return to.LengthSquared() > 1e-6f && Vector3.Dot(Vector3.Normalize(to), direction) >= HomingCone ? target : DatumHandle.None;
    }

    /// <summary>The rank of the actor that decides what a biped does, or null if a player does, or nobody.</summary>
    internal ActorVariantTag? FindMind(DatumHandle biped)
    {
        ref readonly ActorData actor = ref Get(biped);
        return actor.IsActive && actor.IsThinking != 0 ? GetTags(actor).Variant : null;
    }

    /// <summary>The furthest an actor can see.</summary>
    public static float FindVisionRange(ActorVariantTag variant, ActorTag actor) =>
        variant.ModifiedVisionRange > 0 ? variant.ModifiedVisionRange : actor.MaxVisionDistance;

    // ---- What the rest of the simulation tells it ----

    /// <summary>Gives a new biped a mind of its own, and puts it in its squad.</summary>
    /// <param name="placement">The starting location it was made from.</param>
    internal void Start(DatumHandle biped, in Placement placement)
    {
        ObjectData body = _world.Objects.Get(biped);
        ref ActorData actor = ref Actors[body.Details.Index];
        actor = new ActorData
        {
            Variant = placement.Actor + 1,
            Vitality = 1,
            HasNoGrenades = placement.Source is StartingLocation { GrenadeType: StartingGrenades.None } ? 1 : 0,
        };
        MovePost(biped);
        ref BipedData data = ref _world.State.Bipeds.Get(body.Details);
        Renew(actor, ref data);
        Squads.Join(ref actor, ref data, placement.Encounter, placement.Squad);
        if ((GetTags(actor).Variant.Flags & ActorVariantFlags.ActiveCamouflage) != 0)
        {
            // Fully hidden from the first tick, not fading in while everyone watches.
            (data.IsCamoWanted, data.Camo) = (1, 1);
        }
    }

    /// <summary>Makes an actor as good as new: full health and shield, and its grenades back.</summary>
    internal void Renew(in ActorData actor, ref BipedData biped)
    {
        TagBounds grenades = GetTags(actor).Variant.GrenadeCount;
        (biped.Health, biped.Shield) = _world.Bipeds.FindVitality(biped.Object);

        // Every whole number in the range is equally likely.
        // The number is drawn even for one that starts with none, so that who has none never changes anyone else's luck.
        int count = (int)(grenades.Min + (grenades.Max - grenades.Min + 1) * _world.State.Random.NextUnit());
        biped.Grenades = actor.HasNoGrenades != 0 ? 0 : count;
    }

    /// <summary>Makes wherever a biped is now the place it belongs.</summary>
    internal void MovePost(DatumHandle biped)
    {
        ObjectData body = _world.Objects.Get(biped);
        ref ActorData actor = ref Actors[body.Details.Index];
        if (actor.IsActive)
        {
            actor.Post = _world.Keep(FindFeet(body, (BipedTag)_world.Objects.GetDefinition(biped)));
            actor.PostYaw = actor.LookYaw = _world.State.Bipeds.Get(body.Details).Yaw;
            actor.IsNewPost = 0;
        }
    }

    /// <summary>
    /// Sends an actor somewhere, which is where it belongs from now on. Returns
    /// false if it is busy with an enemy. It then goes there afterwards.
    /// </summary>
    internal bool TrySend(DatumHandle biped, Vector3 place)
    {
        ref ActorData actor = ref Actors[_world.Objects.Get(biped).Details.Index];
        if (!actor.IsActive)
        {
            return true;
        }

        (actor.Post, actor.IsNewPost) = (_world.Keep(place), 1);
        if (FindTarget(actor, _world.Bipeds.Get(biped), place) >= 0)
        {
            return false;
        }

        actor.Action = ActorAction.Return;
        return true;
    }

    /// <summary>Makes a sound that actors can hear.</summary>
    /// <param name="source">Whoever caused it, or none.</param>
    /// <param name="isAtSource">False if it came from something they threw or shot.</param>
    internal void MakeNoise(NoiseVolume volume, Vector3 position, DatumHandle source, bool isAtSource) =>
        _senses.Add(volume, position, source, isAtSource);

    /// <summary>Lets actors notice a projectile that has just flown from one place to another.</summary>
    internal void NoticeProjectile(DatumHandle owner, Vector3 from, Vector3 to, float radius) =>
        _senses.NoticeProjectile(owner, from, to, radius);

    /// <summary>Tells an actor that it was hurt.</summary>
    /// <param name="attacker">Whoever shot it, or none if that is not clear, as with an explosion.</param>
    internal void NoticePain(DatumHandle biped, DatumHandle attacker)
    {
        ref ActorData actor = ref Actors[_world.Objects.Get(biped).Details.Index];
        if (actor.IsActive)
        {
            // Being hurt lets a squad that is held back go.
            Squads.Rouse(actor);
            _senses.NoticePain(ref actor, biped, attacker);
        }
    }

    /// <summary>Call after an edit, because each version of a level numbers its actors and squads separately.</summary>
    internal void Renumber(Level old)
    {
        foreach (ref ActorData actor in Actors)
        {
            if (actor.IsActive)
            {
                actor.Variant = _world.Level.Actors.IndexOf(old.Actors[actor.Variant - 1]) + 1;
            }
        }

        Squads.Renumber(old);
        Conversations.Renumber(old);
    }

    /// <param name="isPlayed">True if someone is at the player's controls, and so thinking for that biped.</param>
    internal void Update(bool isPlayed)
    {
        _turns = TurnsPerTick;
        Allegiances.Update();
        Conversations.Update();
        Squads.Review();
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            ref BipedData biped = ref _world.State.Bipeds.Get(details);
            // One that a recording is working does what the recording says, and does not think meanwhile.
            actor.IsThinking =
                actor.IsActive && actor.IsBraindead == 0 && !(isPlayed && biped.Object == _world.Player.Biped)
                && !_world.Recordings.IsPlaying(biped.Object) ? 1 : 0;
            if (actor.IsThinking != 0)
            {
                (ActorVariantTag variant, ActorTag tag) = GetTags(actor);
                _senses.Update(ref actor, biped, variant, tag);

                // Let go of the controls. Whatever it does now presses them again, and so does walking.
                biped.Move = Vector2.Zero;
                biped.MoveUp = 0;
                biped.Buttons = PlayerButtons.None;

                // One that a script has given orders does those and nothing else.
                if (Orders.Follow(ref actor, ref biped))
                {
                    continue;
                }

                if (actor.State == SquadState.Sleeping && Sleep(ref actor, ref biped))
                {
                    continue;
                }

                // A vehicle steers towards where its driver looks, so a driver's eyes stay on the road
                // whatever else it would have turned to look at. Navigation points them where it is going.
                bool isDriving = biped.IsSeated && _world.Vehicles.FindDriver(biped.Vehicle) == biped.Object;
                (float yaw, float pitch) = (biped.Yaw, biped.Pitch);
                Act(ref actor, ref biped, variant, tag, details.Index);
                if (isDriving && biped.IsSeated)
                {
                    (biped.Yaw, biped.Pitch) = (yaw, pitch);
                    HoldFireUnlessGunBears(actor, ref biped);
                }
                else if (!actor.LookAt.IsNone)
                {
                    LookWhereTold(ref actor, ref biped, yaw, pitch);
                }

                // For a flyer the crouch button is the way down, so it never crouches.
                if (actor.IsActive && variant.Unit.Tag?.Flies != true)
                {
                    // One that is fighting from behind a crate is up or down as that says, whatever else it would do.
                    bool? peeks = variant.Unit.Tag is BipedTag body ? Positions.PeekFromCover(actor, biped, body, variant, tag) : null;
                    if (peeks ?? (_combat.ShouldCrouch(actor, biped, tag)
                        || (variant.Unit.Tag is BipedTag hides && Positions.IsHidingAtBunker(actor, biped, hides))))
                    {
                        biped.Buttons |= PlayerButtons.Crouch;
                    }
                }

                Speech.Idle(ref actor, biped, tag, details.Index);
            }
        }

        Morale.Spread();
        _senses.ForgetNoises();
    }

    /// <summary>How far off its target a driver's gun may point and still be fired, in degrees.</summary>
    private const float GunBearsAngle = 6;

    /// <summary>
    /// A driver whose seat works the vehicle's weapon keeps its eyes on the road, so the weapon points
    /// where it is going and not at whoever it would shoot. It only fires while the weapon happens to
    /// bear on them. This is this engine's own rule: nothing published says how Halo's drivers aim.
    /// </summary>
    private void HoldFireUnlessGunBears(in ActorData actor, ref BipedData biped)
    {
        const PlayerButtons Triggers = PlayerButtons.Fire | PlayerButtons.SecondaryTrigger;
        DatumHandle mounted = _world.Vehicles.FindWeapon(biped);
        if (mounted.IsNone || (biped.Buttons & Triggers) == 0)
        {
            return;
        }

        ObjectData mount = _world.Objects.Get(mounted);
        DatumHandle target = actor.Attack.Target;
        Vector3 to = _world.Objects.Exists(target) ? _world.Objects.Get(target).Position - mount.Position : Vector3.Zero;
        float along = to.LengthSquared() < 1e-6f ? -1 : Vector3.Dot(Vector3.Normalize(to), Vector3.Transform(-Vector3.UnitZ, mount.Rotation));
        if (along < MathF.Cos(GunBearsAngle * RadiansPerDegree))
        {
            biped.Buttons &= ~Triggers;
        }
    }

    // ---- What it senses changes what it does ----

    /// <summary>How near someone's side must come to a sleeper's for it to count as a touch, in meters.</summary>
    private const float TouchGap = 0.15f;

    /// <summary>True if a biped is an actor that is asleep.</summary>
    internal bool IsAsleep(DatumHandle biped) => Get(biped) is { IsActive: true, State: SquadState.Sleeping };

    /// <summary>
    /// Keeps a sleeping actor asleep for a tick, as Halo: Combat Evolved's sleeping state has it: it sees
    /// nothing, and only a sound or a touch wakes it. A sound has woken it already by the time this is
    /// called, since hearing comes first. Here it stays down and still, unless someone who is awake has
    /// walked into it. An enemy who does is known to it at once.
    /// </summary>
    /// <returns>True if it is still asleep.</returns>
    private bool Sleep(ref ActorData actor, ref BipedData biped)
    {
        Vector3 place = _world.Objects.Get(biped.Object).Position;
        Vector3 size = ((BipedTag)_world.Objects.GetDefinition(biped.Object)).Size;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
            if (other.Object == biped.Object || other.IsDead || other.IsSeated || Actors[details.Index] is { IsActive: true, State: SquadState.Sleeping })
            {
                continue;
            }

            Vector3 to = _world.Objects.Get(other.Object).Position - place;
            Vector3 theirs = ((BipedTag)_world.Objects.GetDefinition(other.Object)).Size;
            if (MathF.Abs(to.Y) < (size.Y + theirs.Y) / 2 && new Vector2(to.X, to.Z).Length() < (size.X + theirs.X) / 2 + TouchGap)
            {
                _senses.Reveal(ref actor, biped, other.Object);
                Alarm(ref actor, Alertness.Guard);
                return false;
            }
        }

        // It lies low. The body is as it is in a crouch, and a character with clips for sleeping plays those.
        biped.Buttons |= PlayerButtons.Crouch;
        return true;
    }

    /// <summary>
    /// Makes an actor at least this wary. It never goes back to suspecting nothing. One that was asleep
    /// is awake from now on, and on guard, until its squad's return state puts it back to sleep.
    /// </summary>
    internal static void Alarm(ref ActorData actor, Alertness least)
    {
        if (actor.State == SquadState.Sleeping && least > Alertness.NonCombat)
        {
            Squads.SetState(ref actor, SquadState.Alert);
        }

        if (actor.Alertness < least)
        {
            actor.Alertness = least;

            // Look around again soon, at the new pace.
            actor.NextLook = 0;
        }
    }

    /// <summary>Makes an actor look at a place for a while, if it has nothing better to do.</summary>
    internal void Interest(ref ActorData actor, Vector3 place)
    {
        Alarm(ref actor, Alertness.Guard);
        actor.Interest = _world.Keep(place);
        actor.InterestEnd = _world.Tick + EngineInfo.ToTicks(SecondsOfInterest);
    }

    private void Act(ref ActorData actor, ref BipedData biped, ActorVariantTag variant, ActorTag tag, int slot)
    {
        ObjectData body = _world.Objects.Get(biped.Object);
        var bodyTag = (BipedTag)_world.Objects.GetDefinition(biped.Object);
        Vector3 feet = FindFeet(body, bodyTag);
        Vector3 eye = body.Position + new Vector3(0, BipedSystem.FindEyeOffset(biped, bodyTag), 0);

        // Out of a vehicle that is about to be destroyed. On its way to one, it does nothing else until it is in.
        Riding.Abandon(ref actor, biped);
        if (Riding.Board(ref actor, ref biped))
        {
            return;
        }

        int target = FindTarget(actor, biped, body.Position);
        Vector3? threat = target < 0 ? null : _world.At(actor.Props[target].Position);
        Morale.React(ref actor, biped.Object, tag, Positions.Feel(ref actor, biped), threat ?? body.Position);

        // One that is berserk does not care about grenades.
        if (actor.IsBerserk == 0 && _world.Tick >= actor.SurpriseEnd && _combat.Avoid(ref actor, biped, tag, body.Position, slot))
        {
            actor.Action = ActorAction.Avoid;
            bool canFight = target >= 0 && actor.Props[target].IsVisible != 0;
            _world.Navigation.SetKeepsFacing(biped.Object, canFight);
            if (canFight)
            {
                // It can shoot over its shoulder while it runs.
                bool isMoving = _world.Navigation.Get(biped.Object).State == WalkState.Walking;
                _combat.Attack(ref actor, ref biped, bodyTag, variant, tag, eye, actor.Props[target], isMoving, isBlind: false);
            }

            return;
        }

        // Someone riding in a vehicle that another is driving goes where it goes. It cannot run away,
        // take cover or go looking for anyone, so it does none of those, and fights from where it sits.
        bool ridesAlong = biped.IsSeated && _world.Vehicles.FindDriver(biped.Vehicle) != biped.Object;
        if (!ridesAlong && Morale.Flee(ref actor, ref biped, bodyTag, variant, tag, feet, threat))
        {
            return;
        }

        if (target < 0)
        {
            if (actor.Alertness == Alertness.Combat)
            {
                actor.Alertness = Alertness.Guard;
                actor.NextLook = 0;
            }

            if (actor.HadTarget != 0)
            {
                // With nobody left to be angry at, it calms down, unless a script made it berserk.
                actor.HadTarget = 0;
                (actor.CoverEnd, actor.HasDecidedOnCover) = (0, 0);
                actor.IsBerserk = actor.IsBerserk == 1 ? 0 : actor.IsBerserk;
                Squads.Settle(ref actor, biped, feet);
            }

            if ((_world.Tick + slot) % Riding.TicksBetweenLooks == 0)
            {
                Riding.LookForRide(ref actor, biped);
            }

            StandGuard(ref actor, ref biped, bodyTag, tag, feet, eye, slot);
            return;
        }

        actor.HadTarget = 1;
        ref Prop prop = ref actor.Props[target];
        if (prop.IsVisible != 0)
        {
            Morale.Provoke(ref actor, biped.Object, tag, body.Position, _world.At(prop.Position));
        }

        // An enemy that has come close enough is run at and struck, before anything else is thought of.
        if (prop.IsVisible != 0 && _world.Tick >= actor.SurpriseEnd && _combat.Melee(ref actor, ref biped, bodyTag, variant, tag, eye, prop))
        {
            return;
        }

        if (prop.IsVisible == 0 && actor.MeleeEnd != 0)
        {
            // It has lost sight of whoever it was running at, so that is over.
            _combat.EndMelee(ref actor, biped, tag);
        }

        if (actor.IsBerserk == 0 && !ridesAlong && Positions.TakeCover(ref actor, ref biped, bodyTag, variant, tag, feet, eye, prop))
        {
            return;
        }

        if (prop.IsVisible != 0 && Morale.IsCharging(actor, tag))
        {
            if (_world.Tick >= actor.SurpriseEnd)
            {
                bool isRunning = Morale.Charge(ref actor, biped, feet, _world.At(prop.Position));
                _combat.Attack(ref actor, ref biped, bodyTag, variant, tag, eye, prop, isRunning, isBlind: false);
            }

            return;
        }

        if (prop.IsVisible != 0)
        {
            if (actor.Action != ActorAction.Fight)
            {
                // Whatever it was on its way to do can wait. It picks a place to fight from right away.
                actor.Action = ActorAction.Fight;
                _world.Navigation.Halt(biped.Object);
                actor.PositionEnd = Math.Min(actor.PositionEnd, _world.Tick);
            }

            if (_world.Tick >= actor.SurpriseEnd)
            {
                bool isMoving = Positions.Reposition(ref actor, biped, bodyTag, variant, tag, feet, _world.At(prop.Position));
                _combat.Attack(ref actor, ref biped, bodyTag, variant, tag, eye, prop, isMoving, isBlind: false);
                _combat.KnockOntoTarget(ref actor, biped, bodyTag, tag, _world.At(prop.Position));
            }

            return;
        }

        // One that is fighting from behind a crate has only ducked, or stepped back. It takes it that they are still
        // there until it has been up and not seen them.
        if (actor.Action == ActorAction.Fight && _world.Tick - Math.Max(prop.LastSensed, actor.CoverEnd) < Positions.FindPeekPatience(variant)
            && Positions.IsFightingFromCover(actor, biped, bodyTag, tag))
        {
            return;
        }

        // It has lost them, or has only heard them.
        if (actor.Action is not (ActorAction.Alert or ActorAction.Search) || (ridesAlong && actor.Action == ActorAction.Search))
        {
            if (actor.Action is ActorAction.Fight or ActorAction.Charge)
            {
                Speech.Say(biped.Object, DialogueSlot.LostContact);
            }

            Watch(ref actor, biped, tag);
            actor.Attack.BlindBursts =
                prop.Knowledge == Knowledge.Known && (tag.Flags & ActorFlags.ShootAtTargetsLastLocation) != 0 ? 1 : 0;
        }

        if (actor.Action == ActorAction.Alert)
        {
            if ((tag.Flags & ActorFlags.DestroyCover) != 0 && prop.Knowledge == Knowledge.Known
                && (variant.Flags & ActorVariantFlags.CannotUseRangedWeapons) == 0
                && _world.Tick - prop.LastSensed < EngineInfo.ToTicks(SecondsOnCover)
                && _combat.TryFindCoverToDestroy(eye, _world.At(prop.Position), biped.Object, out Vector3 cover))
            {
                // They went behind a crate that can be destroyed, so it shoots the crate, burst after burst, and does
                // not go looking while it has that to do. This is Halo 3's "destroy cover". For how long is ours.
                Prop behind = prop;
                behind.Position = _world.Keep(cover);
                actor.Attack.BlindBursts = Math.Max(actor.Attack.BlindBursts, 1);
                _combat.Attack(ref actor, ref biped, bodyTag, variant, tag, eye, behind, isMoving: false, isBlind: true);
                actor.WatchEnd = Math.Max(actor.WatchEnd, _world.Tick + 1);
            }
            else if ((tag.Flags & ActorFlags.DestroyCover) != 0 && prop.Knowledge == Knowledge.Known
                && (variant.Flags & ActorVariantFlags.CannotUseRangedWeapons) == 0
                && _world.Tick - prop.LastSensed < EngineInfo.ToTicks(SecondsOnCover)
                && Frames.FindShip(_world, _world.At(prop.Position)) is { IsNone: false } ship && Frames.FindShip(_world, eye) != ship
                && _world.Devices.TryFindLeg(ship, eye, out Vector3 leg))
            {
                // They are out of sight up on a machine that can be brought to its knees, so it shoots the nearest leg, in
                // the same way and for as long. This one is ours: nothing we know of says Halo's actors do it.
                Prop above = prop;
                above.Position = _world.Keep(leg);
                actor.Attack.BlindBursts = Math.Max(actor.Attack.BlindBursts, 1);
                _combat.Attack(ref actor, ref biped, bodyTag, variant, tag, eye, above, isMoving: false, isBlind: true);
                actor.WatchEnd = Math.Max(actor.WatchEnd, _world.Tick + 1);
            }
            else if (actor.Attack.BlindBursts > 0 || _world.Tick < actor.Attack.BurstEnd)
            {
                _combat.Attack(ref actor, ref biped, bodyTag, variant, tag, eye, prop, isMoving: false, isBlind: true);
            }
            else
            {
                Face(ref biped, bodyTag, eye, _world.At(prop.Position));
            }

            if (_world.Tick >= actor.WatchEnd && !Squads.MaySearch(actor))
            {
                // It is not allowed to go and look, so that is that.
                prop = default;
            }
            else if (_world.Tick >= actor.WatchEnd && (ridesAlong || (actor.IsBerserk == 0 && !Positions.CanPursue(biped, tag))))
            {
                // It is in no state to go after anyone yet, so it keeps watching.
                actor.WatchEnd = _world.Tick + EngineInfo.ToTicks(0.5f);
            }
            else if (_world.Tick >= actor.WatchEnd)
            {
                actor.SearchEnd = _world.Tick + PickSearchTime(actor, tag);
                StartSearch(ref actor, biped, bodyTag, variant, tag, feet, prop);
                Speech.Say(biped.Object, DialogueSlot.SearchStart);
            }

            return;
        }

        Search(ref actor, ref biped, ref prop, bodyTag, variant, tag, feet);
    }

    /// <summary>
    /// Keeps an actor looking at what a script told it to, as Halo's does until told
    /// otherwise. Fighting, or getting out of the way of something, comes first. It
    /// stops by itself if what it was looking at is gone.
    /// </summary>
    /// <param name="yaw">Which way it was looking before it did whatever else it does this tick, which may have turned it elsewhere.</param>
    private void LookWhereTold(ref ActorData actor, ref BipedData biped, float yaw, float pitch)
    {
        if (!_world.Objects.Exists(actor.LookAt))
        {
            actor.LookAt = DatumHandle.None;
            return;
        }

        if (actor.Action is ActorAction.Fight or ActorAction.Charge or ActorAction.Avoid)
        {
            return;
        }

        // From where it was looking, so that this is not undone a little each tick by its turning back to its post.
        var body = (BipedTag)_world.Objects.GetDefinition(biped.Object);
        Vector3 eye = _world.Objects.Get(biped.Object).Position + new Vector3(0, BipedSystem.FindEyeOffset(biped, body), 0);
        (biped.Yaw, biped.Pitch) = (yaw, pitch);
        Face(ref biped, body, eye, _world.Objects.Get(actor.LookAt).Position);
    }

    /// <summary>Has one actor look at something until told otherwise, or stop. Does nothing for anything that is not an actor.</summary>
    internal void SetLookAt(DatumHandle biped, DatumHandle what)
    {
        if (_world.Objects.Exists(biped) && _world.Objects.Get(biped).Type == ObjectType.Biped && Actors[_world.Objects.Get(biped).Details.Index].IsActive)
        {
            Actors[_world.Objects.Get(biped).Details.Index].LookAt = what;
        }
    }

    /// <summary>How much nearer than it is someone counts as, when a script has said to go for them first.</summary>
    private const float PreferredNearness = 0.0001f;

    /// <summary>
    /// How near where a player at the wheel is looking an enemy has to be for their riders to go for it first, as
    /// the cosine of the angle, and how many times nearer than it is it then counts as.
    /// </summary>
    private const float LeadCosine = 0.966f;
    private const float LeadNearness = 0.01f;

    /// <summary>The enemy it cares about most: the nearest it can see, or else the one it sensed last. -1 for none.</summary>
    private int FindTarget(in ActorData actor, in BipedData biped, Vector3 from)
    {
        int best = -1;
        float nearest = float.MaxValue;

        // Riding with a player at the wheel, it goes first for whoever the player is looking at, as Halo 3's gunners do.
        DatumHandle player = _world.State.Player.Biped;
        bool hasLead = biped.IsSeated && biped.Object != player && _world.Bipeds.IsAlive(player)
            && _world.Vehicles.FindDriver(biped.Vehicle) == player;
        Vector3 lead = hasLead ? Vector3.Transform(-Vector3.UnitZ, BipedSystem.AimRotation(_world.Bipeds.Get(player))) : Vector3.Zero;
        for (int i = 0; i < Props.Count; i++)
        {
            ref readonly Prop prop = ref actor.Props[i];
            if (prop.Unit.IsNone || prop.Knowledge == Knowledge.Glimpsed)
            {
                continue;
            }

            if (prop.IsVisible != 0)
            {
                // One that a script has said to go for first counts as far nearer than it is.
                float distance = Vector3.DistanceSquared(from, _world.At(prop.Position)) * (Squads.Prefers(actor, prop.Unit) ? PreferredNearness : 1);
                Vector3 to = _world.At(prop.Position) - from;
                if (hasLead && Vector3.Dot(to, lead) >= LeadCosine * to.Length())
                {
                    distance *= LeadNearness;
                }

                if (distance < nearest)
                {
                    (best, nearest) = (i, distance);
                }
            }
            else if (nearest == float.MaxValue && (best < 0 || prop.LastSensed > actor.Props[best].LastSensed))
            {
                best = i;
            }
        }

        return best;
    }

    /// <summary>How long after it last saw or heard its enemy an actor goes on shooting at the crate they went behind.</summary>
    private const float SecondsOnCover = 12;

    // ---- Looking for someone ----

    private void Watch(ref ActorData actor, in BipedData biped, ActorTag tag)
    {
        actor.Action = ActorAction.Alert;
        actor.WatchEnd = _world.Tick + Pick(tag.UncoverDelayTime);
        _world.Navigation.Halt(biped.Object);
    }

    /// <summary>Goes to where it thinks they are, or to one of its squad's places to look from.</summary>
    private void StartSearch(
        ref ActorData actor, in BipedData biped, BipedTag bodyTag, ActorVariantTag variant, ActorTag tag, Vector3 feet, in Prop prop)
    {
        actor.Action = ActorAction.Search;
        actor.SearchStart = _world.Tick;
        actor.SpotEnd = 0;

        // If it cannot get there, it looks around from where it is.
        if (!Positions.TrySearch(ref actor, biped, bodyTag, variant, tag, feet, _world.At(prop.Position)))
        {
            _world.Navigation.Walk(biped.Object, _world.At(prop.Position));
        }
    }

    private void Search(
        ref ActorData actor, ref BipedData biped, ref Prop prop, BipedTag bodyTag, ActorVariantTag variant, ActorTag tag, Vector3 feet)
    {
        // Picking a place to look from takes some working out, so it changes its mind once a second at most.
        bool isReady = !Positions.Has(actor, PositionUse.Search) || _world.Tick >= actor.SearchStart + EngineInfo.TicksPerSecond;
        if (prop.LastSensed > actor.SearchStart && isReady)
        {
            // A new clue is worth more than an old plan.
            actor.SearchEnd = Math.Max(actor.SearchEnd, _world.Tick + PickSearchTime(actor, tag));
            StartSearch(ref actor, biped, bodyTag, variant, tag, feet, prop);
            return;
        }

        if (_world.Tick >= actor.SearchEnd)
        {
            // They could be anywhere by now.
            Speech.Say(biped.Object, DialogueSlot.SearchAbandon);
            prop = default;
            _world.Navigation.Halt(biped.Object);
            return;
        }

        if (_world.Navigation.Get(biped.Object).State == WalkState.Walking)
        {
            return;
        }

        if (actor.SpotEnd == 0)
        {
            actor.SpotEnd = _world.Tick + Pick(tag.PursuitPositionTime);
            (actor.LookYaw, actor.NextLook) = (biped.Yaw, _world.Tick + EngineInfo.ToTicks(SecondsPerLook));
        }

        if (_world.Tick < actor.SpotEnd)
        {
            if (_world.Tick >= actor.NextLook)
            {
                // Look behind things, not just ahead.
                actor.LookYaw = biped.Yaw + (_world.State.Random.NextUnit() - 0.5f) * MathF.Tau;
                actor.NextLook = _world.Tick + EngineInfo.ToTicks(SecondsPerLook);
            }

            BipedSystem.Turn(ref biped, bodyTag, actor.LookYaw, 0);
            return;
        }

        if (Positions.Has(actor, PositionUse.Search))
        {
            // Its squad says where to look from. If none of those is free, it waits a little longer.
            bool isOff = Positions.TrySearch(ref actor, biped, bodyTag, variant, tag, feet, _world.At(prop.Position));
            actor.SpotEnd = isOff ? 0 : _world.Tick + EngineInfo.ToTicks(0.25f);
            return;
        }

        // Try somewhere else nearby. Not every try finds a place to stand, and then it waits a little longer.
        float around = _world.State.Random.NextUnit() * MathF.Tau;
        float away = SearchReach * MathF.Sqrt(_world.State.Random.NextUnit());
        Vector3 spot = _world.At(prop.Position) + new Vector3(MathF.Cos(around), 0, MathF.Sin(around)) * away;
        actor.SpotEnd = _world.Navigation.Walk(biped.Object, spot) ? 0 : _world.Tick + EngineInfo.ToTicks(0.25f);
    }

    // ---- Nothing to look for ----

    private void StandGuard(
        ref ActorData actor, ref BipedData biped, BipedTag bodyTag, ActorTag tag, Vector3 feet, Vector3 eye, int slot)
    {
        WalkState walk = _world.Navigation.Get(biped.Object).State;
        if (_world.Tick < actor.InterestEnd)
        {
            actor.Action = ActorAction.Alert;
            if (walk == WalkState.Walking)
            {
                _world.Navigation.Halt(biped.Object);
            }

            Face(ref biped, bodyTag, eye, _world.At(actor.Interest));
            return;
        }

        // A conversation may have it come nearer, stand still, or look at whoever is speaking.
        if (Conversations.Direct(ref actor, ref biped, bodyTag, eye, slot))
        {
            return;
        }

        // A flyer that wanders belongs wherever near its post it has drifted to.
        Vector3 home = _world.At(actor.Post) + actor.Wander;
        if (actor.Action == ActorAction.Return)
        {
            if (walk == WalkState.Walking)
            {
                return;
            }

            // It is there, or as near as it can get. Do not keep trying.
            if (actor.Wander == Vector3.Zero)
            {
                actor.Post = _world.Keep(feet);
            }
            else if (Vector3.Distance(feet, home) > PostReach)
            {
                // It could not get to where it was drifting to, so it forgets that.
                actor.Wander = Vector3.Zero;
            }

            actor.Action = ActorAction.Wait;
            if (actor.IsNewPost != 0)
            {
                (actor.PostYaw, actor.IsNewPost) = (biped.Yaw, 0);
            }

            (actor.LookYaw, actor.NextLook) = (actor.PostYaw, _world.Tick + PickLook(actor, tag));
            Squads.Arrive(ref actor, tag);
        }
        else if (Vector3.Distance(feet, home) > PostReach)
        {
            actor.Action = ActorAction.Return;
            _world.Navigation.Walk(biped.Object, home);
            return;
        }
        else if (actor.Action != ActorAction.Wait)
        {
            actor.Action = ActorAction.Wait;
            (actor.LookYaw, actor.NextLook) = (actor.PostYaw, _world.Tick + PickLook(actor, tag));
        }

        if (Squads.Patrol(ref actor, biped, tag, feet))
        {
            return;
        }

        Wander(ref actor, biped, bodyTag, tag);

        if (actor.State == SquadState.Alert)
        {
            // On guard, it keeps its eyes forward.
            actor.LookYaw = actor.PostYaw;
        }
        else if (_world.Tick >= actor.NextLook)
        {
            float aside = (_world.State.Random.NextUnit() * 2 - 1) * tag.IdleFacingRange * RadiansPerDegree;
            actor.LookYaw = actor.PostYaw + aside;
            actor.NextLook = _world.Tick + PickLook(actor, tag);
        }

        BipedSystem.Turn(ref biped, bodyTag, actor.LookYaw, 0);
    }

    /// <summary>
    /// Has a flyer with nothing to do drift about its post, as Halo 2's idle flyers
    /// wander. Every so often it picks somewhere within its wander distance, a third as
    /// far up or down as along, that it has a clear way to. Its post stays where it was.
    /// </summary>
    private void Wander(ref ActorData actor, in BipedData biped, BipedTag bodyTag, ActorTag tag)
    {
        if (!bodyTag.Flies || biped.IsSeated || tag.FlightWanderDistance <= 0 || _world.Tick < actor.NextWander)
        {
            return;
        }

        actor.NextWander = _world.Tick + Pick(tag.FlightWanderTime);
        float turn = _world.State.Random.NextUnit() * MathF.Tau;
        float far = MathF.Sqrt(_world.State.Random.NextUnit()) * tag.FlightWanderDistance;
        float up = (_world.State.Random.NextUnit() * 2 - 1) * tag.FlightWanderDistance / 3;
        var offset = new Vector3(MathF.Cos(turn) * far, up, MathF.Sin(turn) * far);
        if (_world.Navigation.CanFlyTo(biped.Object, _world.At(actor.Post) + offset, (-1, -1)))
        {
            actor.Wander = offset;
        }
    }

    private int PickSearchTime(in ActorData actor, ActorTag tag) =>
        Pick(tag.TargetSearchTime) * (Squads.IsTenacious(actor) ? 3 : 1);

    private int PickLook(in ActorData actor, ActorTag tag) =>
        Pick(actor.Alertness == Alertness.NonCombat ? tag.NonCombatIdleFacing : tag.GuardIdleFacing);

    /// <summary>Picks a number of ticks from a range of seconds. Never 0, which often stands for "not decided".</summary>
    internal int Pick(TagBounds seconds) => Math.Max(
        EngineInfo.ToTicks(seconds.Min + (seconds.Max - seconds.Min) * _world.State.Random.NextUnit()), 1);

    internal static void Face(ref BipedData biped, BipedTag tag, Vector3 eye, Vector3 place)
    {
        Vector3 to = place - eye;
        float flat = new Vector2(to.X, to.Z).Length();
        if (flat > 0.01f)
        {
            BipedSystem.Turn(ref biped, tag, MathF.Atan2(-to.X, -to.Z), MathF.Atan2(to.Y, flat));
        }
    }

    internal static Vector3 FindFeet(in ObjectData body, BipedTag tag) => body.Position - new Vector3(0, tag.Size.Y / 2, 0);
}
