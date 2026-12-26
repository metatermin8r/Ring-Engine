using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>
/// What makes an actor lose its nerve or its temper. One that panics runs away
/// for a while, then cowers, then is itself again. One that goes berserk forgets
/// about cover and distance, and runs straight at its enemy.
/// </summary>
internal sealed class Morale
{
    /// <summary>How near its enemy a charging actor stops.</summary>
    private const float ChargeReach = 2.5f;

    /// <summary>How far its enemy has to move before a charging actor works out a new way there.</summary>
    private const float ChargeSlack = 1.5f;

    /// <summary>How far it runs each time when it has no firing positions to run between.</summary>
    private const float RunDistance = 12;

    /// <summary>How near the place it was sent counts as having got there.</summary>
    private const float Reach = 1.5f;

    /// <summary>Further than anyone can see, so that one look covers every witness to a death.</summary>
    private const float WatchRange = 1_000;

    /// <summary>How long to wait before trying again when there was nowhere to run.</summary>
    private const float SecondsToRetry = 0.5f;

    private readonly World _world;
    private readonly ActorSystem _system;
    private readonly Senses _senses;
    private readonly Squads _squads;
    private readonly Positions _positions;

    /// <summary>True if someone has started running since anyone last looked. Not game state: it is dealt with before the tick ends.</summary>
    private bool _hasNewPanic;

    internal Morale(World world, ActorSystem system, Senses senses, Squads squads, Positions positions)
    {
        _world = world;
        _system = system;
        _senses = senses;
        _squads = squads;
        _positions = positions;
    }

    private Span<ActorData> Actors => _world.State.Actors.Items;

    // ---- What sets it off ----

    /// <summary>Makes an actor run away for a while. Does nothing if it is berserk, or is running or cowering already.</summary>
    /// <param name="from">What it runs from.</param>
    /// <param name="says">What it says as it goes.</param>
    internal void Panic(ref ActorData actor, DatumHandle biped, ActorTag tag, Vector3 from, DialogueSlot says)
    {
        if (actor.IsBerserk != 0 || actor.IsBraindead != 0 || actor.FleeEnd != 0 || actor.CowerEnd != 0)
        {
            return;
        }

        _system.Speech.Say(biped, says);
        _world.Bipeds.PlayOver(biped, AnimationAction.Panic);
        actor.FleeEnd = _world.Tick + _system.Pick(tag.RetreatTime);
        (actor.FleeFrom, actor.IsFleeingToPost) = (_world.Keep(from), 0);
        _hasNewPanic = true;
    }

    /// <summary>Makes an actor berserk, or calms it down.</summary>
    /// <param name="level">0 for calm, 1 for berserk until it has nobody left to fight, 2 for berserk until a script says otherwise.</param>
    internal void SetBerserk(ref ActorData actor, DatumHandle biped, int level)
    {
        if (level != 0 && actor.IsBerserk == 0)
        {
            _system.Speech.Say(biped, DialogueSlot.Berserk);
            _world.Bipeds.PlayOver(biped, AnimationAction.Berserk);
        }

        if (level != 0 && actor.IsBerserk < level)
        {
            // Whatever it was hiding or running from no longer matters to it.
            (actor.IsBerserk, actor.FleeEnd, actor.CowerEnd, actor.CoverEnd, actor.IsFleeingToPost) = (level, 0, 0, 0, 0);
            actor.Action = actor.Action is ActorAction.Cover or ActorAction.Flee or ActorAction.Cower ? ActorAction.Wait : actor.Action;
        }
        else if (level == 0)
        {
            actor.IsBerserk = 0;
        }
    }

    /// <summary>Lets being hurt change an actor's mood. Call once per tick.</summary>
    /// <param name="lost">How much of its health and shield it lost this tick, from 0 to 1.</param>
    /// <param name="threat">Where whatever is hurting it seems to be.</param>
    internal void React(ref ActorData actor, DatumHandle biped, ActorTag tag, float lost, Vector3 threat)
    {
        if (tag.BerserkDamageThreshold > 0 && lost > 0 && lost >= tag.BerserkDamageAmount && actor.Vitality <= tag.BerserkDamageThreshold)
        {
            SetBerserk(ref actor, biped, 1);
        }

        if (tag.PanicDamageThreshold <= 0)
        {
            return;
        }

        // It panics once for each beating, not again on every tick of it.
        if (actor.RecentDamage >= tag.PanicDamageThreshold && actor.IsShaken == 0)
        {
            actor.IsShaken = 1;
            Panic(ref actor, biped, tag, threat, DialogueSlot.Flee);
        }
        else if (actor.RecentDamage < tag.PanicDamageThreshold / 2)
        {
            actor.IsShaken = 0;
        }
    }

    /// <summary>Lets an enemy that it can see send an actor berserk, if it is that kind.</summary>
    internal void Provoke(ref ActorData actor, DatumHandle biped, ActorTag tag, Vector3 place, Vector3 enemy)
    {
        bool isClose = tag.BerserkProximity > 0 && Vector3.Distance(place, enemy) <= tag.BerserkProximity;
        if (isClose || ((tag.Flags & ActorFlags.AlwaysBerserkInAttackingMode) != 0 && !_squads.IsDefending(actor)))
        {
            SetBerserk(ref actor, biped, 1);
        }
    }

    /// <summary>
    /// Tells everyone in an actor's encounter who could see it that it has died.
    /// Call just before it is removed.
    /// </summary>
    internal void NoticeDeath(DatumHandle dead)
    {
        ObjectData body = _world.Objects.Get(dead);
        if (body.Type != ObjectType.Biped)
        {
            return;
        }

        ref readonly ActorData gone = ref Actors[body.Details.Index];
        if (!gone.IsActive || gone.Encounter == 0)
        {
            return;
        }

        ActorTag goneTag = _system.GetTags(gone).Actor;
        bool hasLooked = false;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (details.Index == body.Details.Index || !actor.IsActive || actor.Encounter != gone.Encounter
                || actor.IsBlind != 0 || actor.IsBraindead != 0 || actor.State == SquadState.Sleeping)
            {
                continue;
            }

            (ActorVariantTag variant, ActorTag tag) = _system.GetTags(actor);
            ref readonly BipedData biped = ref _world.State.Bipeds.Get(details);
            Vector3 eye = FindEye(biped);
            float range = ActorSystem.FindVisionRange(variant, tag);
            if (Vector3.Distance(eye, body.Position) > range)
            {
                continue;
            }

            if (!hasLooked)
            {
                // Everyone looks at the same place, so what could hide it only has to be found once.
                _senses.WatchPlace(body.Position, WatchRange);
                hasLooked = true;
            }

            if (!_senses.CanSeePlace(eye, body.Position))
            {
                continue;
            }

            actor.FriendsKilled++;
            bool isLeader = tag.LeaderType.Tag == goneTag;
            bool isEnough = tag.FriendsKilledTrigger > 0 && actor.FriendsKilled >= tag.FriendsKilledTrigger;
            if ((isLeader && _world.State.Random.NextUnit() < tag.LeaderKilledPanicChance)
                || (!isLeader && isEnough && _world.State.Random.NextUnit() < tag.FriendKilledPanicChance))
            {
                Panic(ref actor, biped.Object, tag, FindThreat(actor) ?? body.Position,
                    isLeader ? DialogueSlot.FleeLeaderDied : DialogueSlot.Flee);
            }
            else
            {
                _system.Speech.Say(biped.Object, DialogueSlot.FriendDied);
            }
        }
    }

    /// <summary>
    /// Lets panic spread to actors that run when enough of the friends they can see
    /// are running. Call once per tick, after everyone has acted.
    /// </summary>
    internal void Spread()
    {
        // One actor running can set off the next, so go round until nobody new starts.
        for (int round = 0; _hasNewPanic && round < 4; round++)
        {
            _hasNewPanic = false;
            foreach (DatumHandle details in _world.State.Bipeds)
            {
                ref ActorData actor = ref Actors[details.Index];
                if (!actor.IsActive || actor.Encounter == 0 || actor.FleeEnd != 0 || actor.CowerEnd != 0 || actor.IsBlind != 0
                    || actor.State == SquadState.Sleeping)
                {
                    continue;
                }

                (ActorVariantTag variant, ActorTag tag) = _system.GetTags(actor);
                if ((tag.Flags & ActorFlags.PanicInGroups) == 0 || tag.FriendsRetreatingTrigger <= 0)
                {
                    continue;
                }

                ref readonly BipedData biped = ref _world.State.Bipeds.Get(details);
                Vector3 eye = FindEye(biped);
                float range = ActorSystem.FindVisionRange(variant, tag);
                if (CountRunning(actor, details.Index, eye, range, out Vector3 from) >= tag.FriendsRetreatingTrigger)
                {
                    Panic(ref actor, biped.Object, tag, FindThreat(actor) ?? from, DialogueSlot.Flee);
                }
            }
        }

        _hasNewPanic = false;
    }

    /// <summary>How many friends an actor can see running away, and what one of them is running from.</summary>
    private int CountRunning(in ActorData actor, int slot, Vector3 eye, float range, out Vector3 from)
    {
        int count = 0;
        from = eye;
        bool hasLooked = false;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly ActorData other = ref Actors[details.Index];
            if (details.Index == slot || !other.IsActive || other.Encounter != actor.Encounter
                || other.FleeEnd == 0 || other.IsFleeingToPost != 0)
            {
                continue;
            }

            Vector3 place = _world.Objects.Get(_world.State.Bipeds.Get(details).Object).Position;
            if (Vector3.Distance(eye, place) > range)
            {
                continue;
            }

            if (!hasLooked)
            {
                _senses.WatchPlace(eye, range);
                hasLooked = true;
            }

            if (_senses.CanSeePlace(eye, place))
            {
                count++;
                from = _world.At(other.FleeFrom);
            }
        }

        return count;
    }

    private Vector3 FindEye(in BipedData biped) => _world.Objects.Get(biped.Object).Position
        + new Vector3(0, BipedSystem.EyeOffset((BipedTag)_world.Objects.GetDefinition(biped.Object)), 0);

    /// <summary>Where an actor thinks an enemy is, if it knows of one.</summary>
    private Vector3? FindThreat(in ActorData actor)
    {
        foreach (ref readonly Prop prop in (ReadOnlySpan<Prop>)actor.Props)
        {
            if (!prop.Unit.IsNone && prop.Knowledge != Knowledge.Glimpsed)
            {
                return _world.At(prop.Position);
            }
        }

        return null;
    }

    // ---- Running away ----

    /// <summary>
    /// Keeps an actor that has panicked running, and then cowering. Returns true
    /// while it does either, which is then all it does.
    /// </summary>
    /// <param name="enemy">Where it thinks its enemy is, or null if it knows of none.</param>
    internal bool Flee(
        ref ActorData actor, ref BipedData biped, BipedTag body, ActorVariantTag variant, ActorTag tag, Vector3 feet, Vector3? enemy)
    {
        if (actor.FleeEnd == 0 && actor.CowerEnd == 0)
        {
            return false;
        }

        int tick = _world.Tick;
        bool isWalking = _world.Navigation.Get(biped.Object).State == WalkState.Walking;
        if (actor.FleeEnd != 0 && tick < actor.FleeEnd)
        {
            if (actor.Action != ActorAction.Flee)
            {
                // Whatever it was on its way to do, it drops.
                _world.Navigation.Halt(biped.Object);
                (actor.Action, actor.CoverEnd, actor.PositionEnd, isWalking) = (ActorAction.Flee, 0, 0, false);
            }

            if (actor.IsFleeingToPost != 0)
            {
                // Its platoon is falling back, and it has somewhere to be.
                if (Vector3.Distance(feet, _world.At(actor.Post)) > Reach && (isWalking || _world.Navigation.Walk(biped.Object, _world.At(actor.Post))))
                {
                    return true;
                }

                (actor.FleeEnd, actor.IsFleeingToPost, actor.Action) = (0, 0, ActorAction.Wait);
                return false;
            }

            actor.FleeFrom = enemy is Vector3 seen ? _world.Keep(seen) : actor.FleeFrom;
            if (!isWalking && tick >= actor.PositionEnd
                && !_positions.TryFlee(ref actor, biped, body, variant, tag, feet, _world.At(actor.FleeFrom)) && !TryRun(biped, feet, _world.At(actor.FleeFrom)))
            {
                actor.PositionEnd = tick + EngineInfo.ToTicks(SecondsToRetry);
            }

            return true;
        }

        if (actor.FleeEnd != 0)
        {
            // It has run far enough. One that was only falling back took too long, and stops where it is.
            _world.Navigation.Halt(biped.Object);
            actor.CowerEnd = actor.IsFleeingToPost == 0 ? tick + _system.Pick(tag.CoweringTime) : 0;
            (actor.FleeEnd, actor.IsFleeingToPost) = (0, 0);
        }

        if (actor.CowerEnd != 0 && tick < actor.CowerEnd)
        {
            actor.Action = ActorAction.Cower;
            return true;
        }

        // It is itself again, and picks somewhere to fight from straight away. It does not march back to where it ran from.
        (actor.CowerEnd, actor.Action, actor.PositionEnd) = (0, ActorAction.Wait, tick);
        if (actor.IsNewPost == 0)
        {
            (actor.Post, actor.PostYaw) = (_world.Keep(feet), biped.Yaw);
        }

        return false;
    }

    /// <summary>Sets off for somewhere further from what it fears: straight away from it if possible, or else off to one side.</summary>
    private bool TryRun(in BipedData biped, Vector3 feet, Vector3 from)
    {
        Vector3 away = feet - from;
        float angle = new Vector2(away.X, away.Z).Length() < 0.1f ? biped.Yaw : MathF.Atan2(away.X, away.Z);
        for (int step = 0; step < 5; step++)
        {
            float turned = angle + (step % 2 == 0 ? -1 : 1) * ((step + 1) / 2) * (MathF.PI / 4);
            Vector3 spot = feet + new Vector3(MathF.Sin(turned), 0, MathF.Cos(turned)) * RunDistance;
            if (_world.Navigation.TryFindPlace(biped.Object, spot, out Vector3 found) && Vector3.Distance(found, feet) > RunDistance / 2
                && _world.Navigation.Walk(biped.Object, found))
            {
                return true;
            }
        }

        return false;
    }

    // ---- Running at them ----

    /// <summary>True if an actor runs straight at an enemy it can see, and not to a firing position.</summary>
    internal bool IsCharging(in ActorData actor, ActorTag tag) => actor.IsBerserk != 0
        || (actor.IsChargeOff == 0 && ((tag.Flags & ActorFlags.AlwaysChargeAtEnemies) != 0
            || ((tag.Flags & ActorFlags.AlwaysChargeInAttackingMode) != 0 && !_squads.IsDefending(actor))));

    /// <summary>Runs an actor at its enemy, still facing them. Returns true while it is on the move.</summary>
    /// <param name="enemy">Where it thinks the middle of its enemy is.</param>
    internal bool Charge(ref ActorData actor, in BipedData biped, Vector3 feet, Vector3 enemy)
    {
        // It has no use for a firing position, so someone else can have it.
        (actor.Action, actor.Position) = (ActorAction.Charge, 0);
        ref readonly WalkData walk = ref _world.Navigation.Get(biped.Object);
        bool isWalking = walk.State == WalkState.Walking;
        if (Vector3.Distance(feet, enemy) <= ChargeReach)
        {
            _world.Navigation.Halt(biped.Object);
            return false;
        }

        // Finding a new way there on every tick would be a waste. They have to move a little first.
        if (isWalking && Vector3.Distance(_world.At(walk.Goal), enemy) <= ChargeSlack + 1)
        {
            return true;
        }

        if (!_world.Navigation.Walk(biped.Object, enemy))
        {
            return false;
        }

        _world.Navigation.SetKeepsFacing(biped.Object, true);
        return true;
    }
}
