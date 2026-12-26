using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>
/// What actors see and hear. This is the only thing that may tell an actor where
/// someone is, which is what lets people sneak up on them, hide and lead them astray.
/// </summary>
public sealed class Senses
{
    /// <summary>Looking is slow, so each actor does it 10 times a second, spread out so that they take turns.</summary>
    private const int TicksPerLook = 6;

    private const float SecondsPerLook = TicksPerLook * EngineInfo.SecondsPerTick;

    /// <summary>How much slower things are noticed outside the central vision angle.</summary>
    private const float SideClarity = 0.5f;

    /// <summary>A shot shows which way it came from, but not how far. Actors guess no further than this.</summary>
    private const float FurthestGuess = 15;

    /// <summary>Something an enemy shot or threw says little about where they are, if they were sensed this recently.</summary>
    private const float SecondsToTrust = 5;

    private readonly World _world;
    private readonly ActorSystem _actors;

    // Working space, filled in again every time it is used. None of it is game state.
    private readonly Blocker[] _blockers = new Blocker[GameState.MaxObjects];
    private int _blockerCount;

    internal Senses(World world, ActorSystem actors)
    {
        _world = world;
        _actors = actors;
    }

    private Span<Noise> Noises => _world.State.Noises.Items;

    private ref int NoiseCount => ref _world.State.NoiseCount;

    /// <summary>Whether two sides would fight right now.</summary>
    private bool AreEnemies(Team a, Team b) => _actors.Allegiances.AreEnemies(a, b);

    /// <summary>
    /// How well a place could be seen, if nothing were in the way: 0 for not at all,
    /// up to 1 for straight ahead.
    /// </summary>
    /// <param name="yaw">Which way the actor is facing, in radians.</param>
    public static float FindClarity(ActorTag tag, float range, Vector3 eye, float yaw, Vector3 place)
    {
        Vector3 to = place - eye;
        float turn = MathF.IEEERemainder(MathF.Atan2(-to.X, -to.Z) - yaw, MathF.Tau);
        float aside = MathF.Abs(turn) * (180 / MathF.PI);
        return to.Length() > FindSight(tag, range, aside) ? 0 : aside * 2 <= tag.CentralVisionAngle ? 1 : SideClarity;
    }

    /// <summary>How far an actor can see in some direction.</summary>
    /// <param name="aside">How far that is from straight ahead, in degrees.</param>
    public static float FindSight(ActorTag tag, float range, float aside)
    {
        // The angles in the tag run from side to side.
        float angle = aside * 2;
        if (angle <= tag.CentralVisionAngle)
        {
            return range;
        }

        // Between the two angles, sight falls away evenly to what the corner of the eye can see.
        float near = Math.Min(tag.PeripheralDistance, range);
        float corner = angle <= tag.PeripheralVisionAngle ? near : 0;
        float part = (angle - tag.CentralVisionAngle) / Math.Max(tag.MaxVisionAngle - tag.CentralVisionAngle, 0.001f);
        return part <= 1 ? Math.Max(range + (near - range) * part, corner) : corner;
    }

    /// <summary>How far a noise carries to an actor.</summary>
    public static float FindReach(NoiseVolume volume, float hearingDistance) => volume switch
    {
        NoiseVolume.Quiet => hearingDistance * 0.25f,
        NoiseVolume.Medium => hearingDistance * 0.6f,
        NoiseVolume.Loud => hearingDistance,
        NoiseVolume.Shout => hearingDistance > 0 ? float.MaxValue : 0,
        _ => 0,
    };

    internal void Update(ref ActorData actor, in BipedData biped, ActorVariantTag variant, ActorTag tag)
    {
        // A squad that is held back neither sees nor hears, until its timer or a script lets it go.
        bool isHeld = _actors.Squads.IsHeld(actor);
        if (actor.IsDeaf == 0 && !isHeld)
        {
            Hear(ref actor, biped, tag);
        }

        // Asleep, its eyes are shut.
        if (actor.IsBlind != 0 || isHeld || actor.State == SquadState.Sleeping)
        {
            foreach (ref Prop prop in (Span<Prop>)actor.Props)
            {
                prop.IsVisible = 0;
            }

            return;
        }

        KeepTrack(ref actor, biped);
        if ((_world.Tick + _world.Objects.Get(biped.Object).Details.Index) % TicksPerLook == 0)
        {
            Look(ref actor, biped, variant, tag);
        }
    }

    /// <summary>Gets ready to check lines of sight that all end at one place, from no further away than a distance.</summary>
    internal void WatchPlace(Vector3 place, float range) => FindBlockers(place, range);

    /// <summary>True if nothing solid is between two places. Only valid after <see cref="WatchPlace"/>, for lines that it covers.</summary>
    internal bool CanSeePlace(Vector3 from, Vector3 to) => IsClear(from, to);

    /// <summary>Tells an actor where someone is, as if by magic. Does nothing if they are not its enemy.</summary>
    internal void Reveal(ref ActorData actor, in BipedData biped, DatumHandle unit)
    {
        if (unit != biped.Object && IsEnemy(biped, unit))
        {
            Suspect(ref actor, unit, _world.Objects.Get(unit).Position, isCertain: true);
        }
    }

    // ---- Hearing ----

    internal void Add(NoiseVolume volume, Vector3 position, DatumHandle source, bool isAtSource)
    {
        // In the middle of a battle, a few noises more or less make no difference.
        if (volume != NoiseVolume.Silent && NoiseCount < Noises.Length)
        {
            Noises[NoiseCount++] = new Noise
            {
                Position = position,
                Volume = volume,
                Source = source,
                IsAtSource = isAtSource ? 1 : 0,
            };
        }
    }

    internal void ForgetNoises()
    {
        Noises[..NoiseCount].Clear();
        NoiseCount = 0;
    }

    private void Hear(ref ActorData actor, in BipedData biped, ActorTag tag)
    {
        Vector3 place = _world.Objects.Get(biped.Object).Position;
        foreach (ref readonly Noise noise in Noises[..NoiseCount])
        {
            float reach = FindReach(noise.Volume, tag.HearingDistance);
            if (noise.Source == biped.Object || Vector3.Distance(noise.Position, place) > reach)
            {
                continue;
            }

            if (IsEnemy(biped, noise.Source))
            {
                Suspect(ref actor, noise.Source, noise.Position, isCertain: noise.IsAtSource != 0);
            }
            else if (noise.Volume > NoiseVolume.Quiet)
            {
                // A friend is shooting, or something went off. Footsteps of friends are nothing special.
                _actors.Interest(ref actor, noise.Position);
            }
        }
    }

    // ---- Being shot at ----

    internal void NoticeProjectile(DatumHandle owner, Vector3 from, Vector3 to, float radius)
    {
        Vector3 flown = to - from;
        float length = flown.LengthSquared();
        if (radius <= 0 || length < 1e-6f || !_world.Objects.Exists(owner))
        {
            return;
        }

        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref ActorData actor = ref _world.State.Actors.Items[details.Index];
            ref readonly BipedData biped = ref _world.State.Bipeds.Get(details);
            if (!actor.IsActive || !IsEnemy(biped, owner))
            {
                continue;
            }

            // It passes each actor only once, so this is true on a single tick of its flight.
            Vector3 place = _world.Objects.Get(biped.Object).Position;
            float along = Vector3.Dot(place - from, flown) / length;
            if (along >= 0 && along < 1 && Vector3.Distance(from + flown * along, place) <= radius
                && _world.State.Random.NextUnit() < _actors.GetTags(actor).Actor.NoticeProjectileChance)
            {
                Suspect(ref actor, owner, Guess(place, owner), isCertain: true);
            }
        }
    }

    internal void NoticePain(ref ActorData actor, DatumHandle biped, DatumHandle attacker)
    {
        Vector3 place = _world.Objects.Get(biped).Position;
        if (_world.Objects.Exists(attacker) && IsEnemy(_world.Bipeds.Get(biped), attacker))
        {
            Suspect(ref actor, attacker, Guess(place, attacker), isCertain: true);
        }
        else
        {
            ActorSystem.Alarm(ref actor, Alertness.Guard);
        }
    }

    /// <summary>Where a shot seems to have come from.</summary>
    private Vector3 Guess(Vector3 place, DatumHandle shooter)
    {
        Vector3 to = _world.Objects.Get(shooter).Position - place;
        float distance = to.Length();
        return distance <= FurthestGuess ? place + to : place + to / distance * FurthestGuess;
    }

    // ---- Seeing ----

    /// <summary>Follows whoever it can see between one look and the next, and notices when they die.</summary>
    private void KeepTrack(ref ActorData actor, in BipedData biped)
    {
        foreach (ref Prop prop in (Span<Prop>)actor.Props)
        {
            // A body is no more there to be kept track of than one that has gone altogether.
            bool isThere = _world.Bipeds.IsAlive(prop.Unit);
            if (!prop.Unit.IsNone && isThere && !IsEnemy(biped, prop.Unit))
            {
                // They have made peace, or a script has said to leave this one alone.
                prop = default;
            }

            if (prop.Unit.IsNone || prop.IsVisible == 0)
            {
                continue;
            }

            if (isThere)
            {
                prop.Position = _world.Keep(_world.At(prop.Position) + prop.Velocity * EngineInfo.SecondsPerTick);
                prop.LastSensed = _world.Tick;
            }
            else
            {
                // It saw them die. Anyone it could not see at the time, it goes on looking for.
                prop = default;
            }
        }
    }

    private void Look(ref ActorData actor, in BipedData biped, ActorVariantTag variant, ActorTag tag)
    {
        var bodyTag = (BipedTag)_world.Objects.GetDefinition(biped.Object);
        Vector3 eye = _world.Objects.Get(biped.Object).Position + new Vector3(0, BipedSystem.FindEyeOffset(biped, bodyTag), 0);
        float range = ActorSystem.FindVisionRange(variant, tag);
        float time = actor.Alertness switch
        {
            Alertness.NonCombat => tag.NonCombatPerceptionTime,
            Alertness.Guard => tag.GuardPerceptionTime,
            _ => tag.CombatPerceptionTime,
        };
        bool hasLooked = false;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
            if (other.Object == biped.Object || !IsEnemy(biped, other))
            {
                continue;
            }

            int index = FindProp(actor, other.Object);
            Vector3 place = _world.Objects.Get(other.Object).Position;
            // Someone camouflaged is that much harder to make out, and fully camouflaged cannot be seen at all.
            float clarity = FindClarity(tag, range, eye, biped.Yaw, place) * BipedSystem.FindVisibility(other);
            if (clarity > 0 && !hasLooked)
            {
                FindBlockers(eye, range);
                hasLooked = true;
            }

            if (clarity > 0 && !CanSee(eye, place, other, (BipedTag)_world.Objects.GetDefinition(other.Object)))
            {
                clarity = 0;
            }

            if (clarity > 0)
            {
                Notice(ref actor, biped.Object, index, other.Object, place, Vector3.Distance(eye, place),
                    time > 0 ? clarity * SecondsPerLook / time : 1, variant, tag);
            }
            else if (index >= 0)
            {
                ref Prop prop = ref actor.Props[index];
                prop.IsVisible = 0;
                prop.Notice = time > 0 ? Math.Max(prop.Notice - SecondsPerLook / time, 0) : 0;
                if (prop.Notice <= 0 && prop.Knowledge == Knowledge.Glimpsed)
                {
                    prop = default;
                }
            }
        }
    }

    /// <summary>Adds to how close an actor is to noticing someone that it has in view.</summary>
    private void Notice(
        ref ActorData actor, DatumHandle self, int index, DatumHandle unit, Vector3 place, float distance, float amount,
        ActorVariantTag variant, ActorTag tag)
    {
        index = index >= 0 ? index : TakeProp(ref actor, unit);
        if (index < 0)
        {
            return;
        }

        ref Prop prop = ref actor.Props[index];
        prop.Notice = Math.Min(prop.Notice + amount, 1);
        if (prop.Notice < 1)
        {
            return;
        }

        prop.Position = _world.Keep(place);
        prop.Velocity = _world.Bipeds.Get(unit).Velocity;
        if (prop.IsVisible != 0)
        {
            return;
        }

        if (prop.Knowledge != Knowledge.Known && actor.Alertness != Alertness.Combat && distance < tag.SurpriseDistance)
        {
            actor.SurpriseEnd = _world.Tick + EngineInfo.ToTicks(variant.SurpriseDelayTime);
            _actors.Speech.Say(self, DialogueSlot.Surprise);
            _world.Bipeds.PlayOver(self, AnimationAction.SurpriseFront);
            if ((tag.Flags & ActorFlags.PanicWhenSurprised) != 0)
            {
                _actors.Morale.Panic(ref actor, self, tag, place, DialogueSlot.Flee);
            }
        }
        else if (prop.Knowledge != Knowledge.Known && actor.Alertness != Alertness.Combat)
        {
            _actors.Speech.Say(self, DialogueSlot.NewCombatAlone);
        }
        else if (prop.Knowledge == Knowledge.Known && _world.Tick > prop.LastSensed + EngineInfo.ToTicks(Speech.SecondsToForget))
        {
            _actors.Speech.Say(self, DialogueSlot.OldEnemySighted);
        }

        prop.Knowledge = Knowledge.Known;
        prop.IsVisible = 1;
        prop.LastSensed = _world.Tick;
        ActorSystem.Alarm(ref actor, Alertness.Combat);
    }

    /// <summary>
    /// True if the middle or the eyes of someone can be seen. Other people do not get in
    /// the way. Someone crouching is lower, so they can be hidden by what they could
    /// be seen over standing.
    /// </summary>
    private bool CanSee(Vector3 eye, Vector3 place, in BipedData other, BipedTag tag)
    {
        float share = BipedSystem.FindHeightShare(other, tag);
        Vector3 middle = place - new Vector3(0, tag.Size.Y * (1 - share) / 2, 0);
        return IsClear(eye, middle) || IsClear(eye, place + new Vector3(0, BipedSystem.FindEyeOffset(other, tag), 0));
    }

    private bool IsClear(Vector3 from, Vector3 to)
    {
        Vector3 step = to - from;
        float distance = step.Length();
        if (distance < 0.001f)
        {
            return true;
        }

        Vector3 direction = step / distance;
        if (_world.Level.Structure?.Cast(from, direction, distance, 0, _world.Breakables.Broken, isSight: true) is not null)
        {
            // A wall of the level is in the way.
            return false;
        }

        foreach (ref readonly Blocker blocker in _blockers.AsSpan(0, _blockerCount))
        {
            // The quickest test there is: most things are nowhere near the line.
            Vector3 toCenter = blocker.Center - from;
            float along = Vector3.Dot(toCenter, direction);
            if (toCenter.LengthSquared() - along * along > blocker.Reach * blocker.Reach)
            {
                continue;
            }

            if (RayCaster.CastAt(
                _world.State.Objects.Get(blocker.Handle), (IAppearance)_world.Objects.GetDefinition(blocker.Handle),
                from, direction, distance, 0) is not null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Lists what could get in the way of seeing anyone in range. Looking at several people then costs little more than one.</summary>
    private void FindBlockers(Vector3 eye, float range)
    {
        _blockerCount = 0;
        foreach (DatumHandle handle in _world.Objects)
        {
            ref readonly ObjectData data = ref _world.State.Objects.Get(handle);
            if (data.Type is not (ObjectType.Scenery or ObjectType.Crate))
            {
                continue;
            }

            var look = (IAppearance)_world.Level.Definitions[data.Definition].Tag;
            float reach = look.Size.Length() / 2;
            if (Vector3.DistanceSquared(data.Position, eye) < (range + reach) * (range + reach)
                && RayCaster.IsTarget(_world, data, look, RayTarget.Sight))
            {
                _blockers[_blockerCount++] = new Blocker(handle, data.Position, reach);
            }
        }
    }

    // ---- What it remembers ----

    /// <summary>True for someone to fight: on a side that its own would fight, and not someone a script has said to take no notice of.</summary>
    private bool IsEnemy(in BipedData biped, DatumHandle other) =>
        _world.Objects.Exists(other) && _world.Objects.Get(other).Type == ObjectType.Biped
        && IsEnemy(biped, _world.Bipeds.Get(other));

    private bool IsEnemy(in BipedData biped, in BipedData other) =>
        !other.IsDead && AreEnemies(biped.Team, other.Team) && (other.Orders & BipedOrders.Disregarded) == 0;

    /// <summary>Makes an actor think that an enemy is somewhere, without having seen them.</summary>
    /// <param name="isCertain">False if this is only something they caused, and they may be elsewhere.</param>
    private void Suspect(ref ActorData actor, DatumHandle unit, Vector3 place, bool isCertain)
    {
        int index = FindProp(actor, unit);
        index = index >= 0 ? index : TakeProp(ref actor, unit);
        if (index < 0)
        {
            return;
        }

        ref Prop prop = ref actor.Props[index];
        bool knowsBetter = prop.IsVisible != 0 || (!isCertain && prop.Knowledge != Knowledge.Glimpsed
            && _world.Tick < prop.LastSensed + EngineInfo.ToTicks(SecondsToTrust));
        if (!knowsBetter)
        {
            prop.Knowledge = prop.Knowledge == Knowledge.Known ? Knowledge.Known : Knowledge.Suspected;
            prop.Position = _world.Keep(place);
            prop.LastSensed = _world.Tick;
        }

        ActorSystem.Alarm(ref actor, Alertness.Guard);
    }

    internal static int FindProp(in ActorData actor, DatumHandle unit)
    {
        for (int i = 0; i < Props.Count; i++)
        {
            if (actor.Props[i].Unit == unit)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Starts keeping track of someone new, if need be by forgetting whoever it sensed longest ago. -1 if it can see all of them.</summary>
    private int TakeProp(ref ActorData actor, DatumHandle unit)
    {
        int oldest = -1;
        for (int i = 0; i < Props.Count; i++)
        {
            ref readonly Prop prop = ref actor.Props[i];
            if (prop.Unit.IsNone)
            {
                oldest = i;
                break;
            }

            if (prop.IsVisible == 0 && (oldest < 0 || prop.LastSensed < actor.Props[oldest].LastSensed))
            {
                oldest = i;
            }
        }

        if (oldest >= 0)
        {
            actor.Props[oldest] = new Prop { Unit = unit, LastSensed = _world.Tick };
        }

        return oldest;
    }

    /// <summary>Something that can hide people, with a ball around it.</summary>
    private readonly record struct Blocker(DatumHandle Handle, Vector3 Center, float Reach);
}
