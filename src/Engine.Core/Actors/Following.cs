using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>
/// The parts of an encounter that scripts steer from outside a fight: whom its
/// actors follow, which side it is on, whom they go for first, and squads that
/// are held back until a timer lets them go. The names and meanings are Halo's.
/// </summary>
internal sealed partial class Squads
{
    /// <summary>How far from whoever they follow actors may be, in meters, until a script says otherwise.</summary>
    internal const float UsualFollowDistance = 6;

    /// <summary>How much further than that one who has already moved up may be before it moves up again. It stops them going back and forth.</summary>
    internal const float FollowMargin = 2;

    private readonly bool[] _claimed = new bool[GameState.MaxFiringPositions];

    private ref SquadData FindData(int encounter, int squad) => ref world.State.Squads.Items[Level.FindSquadNumber(encounter, squad)];

    // ---- Held back ----

    /// <summary>True while an actor's squad is held out of the fight. It then neither sees nor hears.</summary>
    internal bool IsHeld(in ActorData actor) =>
        actor.Encounter != 0 && FindData(actor.Encounter - 1, actor.Squad).HeldUntil is not 0 and int until && world.Tick < until;

    /// <summary>Sets a squad's delay as its tag has it. Call when its actors are placed, and once for each squad as the level starts.</summary>
    /// <param name="isPlaced">True if actors have just been placed, which is what starts a timer that starts by itself.</param>
    private void HoldBack(int encounter, int index, bool isPlaced)
    {
        Squad squad = world.Level.Encounters[encounter].Squads[index].Source;
        bool isForever = (squad.Flags & SquadFlags.NoTimerDelayForever) != 0;
        if (!isForever && squad.SquadDelayTime <= 0)
        {
            return;
        }

        ref SquadData data = ref FindData(encounter, index);
        if (!isPlaced)
        {
            data.HeldUntil = SquadData.Held;
        }
        else if (!isForever && (squad.Flags & SquadFlags.StartTimerImmediately) != 0 && data.HeldUntil == SquadData.Held)
        {
            data.HeldUntil = world.Tick + Math.Max(EngineInfo.ToTicks(squad.SquadDelayTime), 1);
        }
    }

    /// <summary>Starts the delay of every squad that is waiting for it. One with no delay, only a hold, stays held.</summary>
    internal void StartTimer(int ai)
    {
        int encounter = ai >> 16;
        for (int i = 0; i < world.Level.Encounters[encounter].Squads.Length; i++)
        {
            Squad squad = world.Level.Encounters[encounter].Squads[i].Source;
            ref SquadData data = ref FindData(encounter, i);
            if (Covers(ai, encounter, i) && data.HeldUntil == SquadData.Held && (squad.Flags & SquadFlags.NoTimerDelayForever) == 0)
            {
                data.HeldUntil = world.Tick + Math.Max(EngineInfo.ToTicks(squad.SquadDelayTime), 1);
            }
        }
    }

    /// <summary>Lets held squads go at once.</summary>
    internal void ExpireTimer(int ai)
    {
        int encounter = ai >> 16;
        for (int i = 0; i < world.Level.Encounters[encounter].Squads.Length; i++)
        {
            if (Covers(ai, encounter, i) && FindData(encounter, i).HeldUntil != 0)
            {
                Release(encounter, i);
            }
        }
    }

    /// <summary>Lets an actor's squad go, because one of them has been hurt.</summary>
    internal void Rouse(in ActorData actor)
    {
        if (IsHeld(actor))
        {
            Release(actor.Encounter - 1, actor.Squad);
        }
    }

    private void Release(int encounter, int squad)
    {
        FindData(encounter, squad).HeldUntil = 0;
        if ((world.Level.Encounters[encounter].Squads[squad].Source.Flags & SquadFlags.MagicSightAfterTimer) != 0)
        {
            Reveal(ToAi(encounter, squad), -1);
        }
    }

    /// <summary>Lets go the squads of an encounter whose delay has run out.</summary>
    private void ReviewTimers(int encounter)
    {
        for (int i = 0; i < world.Level.Encounters[encounter].Squads.Length; i++)
        {
            int until = FindData(encounter, i).HeldUntil;
            if (until != 0 && world.Tick >= until)
            {
                Release(encounter, i);
            }
        }
    }

    // ---- Sides and targets ----

    /// <summary>Puts an encounter on a side: everyone in it now, and everyone placed in it later.</summary>
    internal void SetTeam(int ai, Team team)
    {
        world.State.Encounters.Items[ai >> 16].Team = team;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (IsIn(Actors[details.Index], ai >> 16 << 16))
            {
                world.State.Bipeds.Get(details).Team = team;
            }
        }
    }

    /// <summary>Tells actors whom to go for first, of those they can see.</summary>
    /// <param name="target">0 for nobody in particular, -1 for players, or one more than an encounter, squad or platoon.</param>
    internal void SetPreference(int ai, int target)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (IsIn(actor, ai))
            {
                actor.Prefers = target;
            }
        }
    }

    /// <summary>True if an actor would sooner fight this unit than another it can see.</summary>
    internal bool Prefers(in ActorData actor, DatumHandle unit)
    {
        if (!world.Objects.Exists(unit) || world.Objects.Get(unit).Type != ObjectType.Biped)
        {
            return false;
        }

        return (world.Bipeds.Get(unit).Orders & BipedOrders.PreferredTarget) != 0
            || (actor.Prefers < 0 && unit == world.Player.Biped)
            || (actor.Prefers > 0 && IsIn(Actors[world.Objects.Get(unit).Details.Index], actor.Prefers - 1));
    }

    /// <summary>True if any squad that a script names is attacking, and not defending.</summary>
    internal bool IsAttacking(int ai)
    {
        int encounter = ai >> 16;
        for (int i = 0; i < world.Level.Encounters[encounter].Squads.Length; i++)
        {
            if (Covers(ai, encounter, i) && FindData(encounter, i).IsDefending == 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tells actors where one unit is. Only those who are its enemies take any notice.</summary>
    internal void RevealUnit(int ai, DatumHandle unit)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (IsIn(actor, ai) && world.Objects.Exists(unit))
            {
                senses.Reveal(ref actor, world.State.Bipeds.Get(details), unit);
            }
        }
    }

    // ---- Following ----

    /// <summary>Has an encounter follow someone, or stop.</summary>
    /// <param name="target">For actors: the encounter, squad or platoon to follow.</param>
    internal void SetFollow(int ai, FollowKind kind, DatumHandle unit = default, int target = 0)
    {
        ref EncounterData data = ref world.State.Encounters.Items[ai >> 16];
        (data.Follow, data.FollowUnit, data.FollowAi) = (kind, unit, target);
        if (kind == FollowKind.Nobody)
        {
            // They stay where following left them.
            foreach (DatumHandle details in world.State.Bipeds)
            {
                ref ActorData actor = ref Actors[details.Index];
                actor.FollowPosition = actor.IsActive && actor.Encounter == (ai >> 16) + 1 ? 0 : actor.FollowPosition;
            }
        }
    }

    internal void SetFollowDistance(int ai, float meters) =>
        world.State.Encounters.Items[ai >> 16].FollowDistance = Math.Max(meters, 0);

    internal void SetMigrationTarget(int ai, bool isTarget)
    {
        int encounter = ai >> 16;
        for (int i = 0; i < world.Level.Encounters[encounter].Squads.Length; i++)
        {
            if (Covers(ai, encounter, i))
            {
                FindData(encounter, i).IsMigrationTarget = isTarget ? 1 : 0;
            }
        }
    }

    /// <summary>True if an actor has gone somewhere to keep up with whoever its encounter follows, and so should not wander off.</summary>
    internal bool IsFollowing(in ActorData actor) =>
        actor.FollowPosition != 0 && actor.Encounter != 0 && world.State.Encounters.Items[actor.Encounter - 1].Follow != FollowKind.Nobody;

    /// <summary>Where whoever an encounter follows is, or null if there is nobody.</summary>
    private Vector3? FindFollowed(in EncounterData data)
    {
        switch (data.Follow)
        {
            case FollowKind.Players:
                return world.Player.Biped is { IsNone: false } player ? world.Objects.Get(player).Position : null;
            case FollowKind.Unit:
                return world.Objects.Exists(data.FollowUnit) && !IsBody(data.FollowUnit) ? world.Objects.Get(data.FollowUnit).Position : null;
            case FollowKind.Actors:
                // The first of them, so that everyone following agrees whom they mean.
                foreach (DatumHandle details in world.State.Bipeds)
                {
                    if (IsIn(Actors[details.Index], data.FollowAi))
                    {
                        return world.Objects.Get(world.State.Bipeds.Get(details).Object).Position;
                    }
                }

                return null;
            default:
                return null;
        }
    }

    /// <summary>True for a biped that has died and is still lying there. Nobody follows one.</summary>
    private bool IsBody(DatumHandle unit) =>
        world.Objects.Get(unit) is { Type: ObjectType.Biped } body && world.State.Bipeds.Get(body.Details).IsDead;

    /// <summary>Every group of firing positions a squad uses for anything.</summary>
    private static PositionGroups FindAllGroups(Squad squad) =>
        squad.Attacking | squad.AttackingSearch | squad.AttackingGuard | squad.Defending | squad.DefendingSearch | squad.DefendingGuard;

    /// <summary>
    /// Moves up the actors of an encounter that have fallen behind whoever it
    /// follows, as in Halo. The firing position nearest that someone says which
    /// group of positions is near them. An actor with nobody to fight, further
    /// away than the follow distance, goes to the nearest free position of that
    /// group. If its own squad does not use the group, it first moves into a
    /// squad that does and that takes such actors.
    /// </summary>
    private void Follow(int number)
    {
        ref readonly EncounterData data = ref world.State.Encounters.Items[number];
        EncounterInfo info = world.Level.Encounters[number];
        TagBlock<FiringPosition> positions = info.Source.FiringPositions;
        if (data.Follow == FollowKind.Nobody || positions.Count == 0 || FindFollowed(data) is not Vector3 target)
        {
            return;
        }

        int nearest = 0;
        for (int i = 1; i < positions.Count; i++)
        {
            nearest = Vector3.DistanceSquared(world.At(positions[i]), target) < Vector3.DistanceSquared(world.At(positions[nearest]), target) ? i : nearest;
        }

        var near = (PositionGroups)(1 << (int)positions[nearest].GroupIndex);
        float distance = data.FollowDistance > 0 ? data.FollowDistance : UsualFollowDistance;

        // Positions that someone in the encounter has already, whether to fight from or to follow to.
        Array.Clear(_claimed);
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref readonly ActorData actor = ref Actors[details.Index];
            if (actor.IsActive && actor.Encounter == number + 1)
            {
                Mark(actor.Position);
                Mark(actor.FollowPosition);
            }
        }

        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (!actor.IsActive || actor.Encounter != number + 1 || actor.IsThinking == 0
                || actor.Action is not (ActorAction.Wait or ActorAction.Return))
            {
                continue;
            }

            // A conversation that has it stand still, or come up to the player, comes first.
            ref BipedData biped = ref world.State.Bipeds.Get(details);
            if (system.Conversations.Holds(biped.Object))
            {
                continue;
            }

            // Judged by where it is going, so that it is not sent again on the way.
            bool hasMovedUp = actor.FollowPosition != 0 && actor.FollowPosition <= positions.Count;
            Vector3 place = hasMovedUp
                ? world.At(positions[actor.FollowPosition - 1])
                : ActorSystem.FindFeet(world.Objects.Get(biped.Object), (BipedTag)world.Objects.GetDefinition(biped.Object));
            float away = Vector3.Distance(place, target);
            if (away <= distance + (hasMovedUp ? FollowMargin : 0))
            {
                continue;
            }

            PositionGroups own = FindAllGroups(info.Squads[actor.Squad].Source);
            for (int i = 0; (own & near) == 0 && i < info.Squads.Length; i++)
            {
                if (FindData(number, i).IsMigrationTarget != 0 && (FindAllGroups(info.Squads[i].Source) & near) != 0)
                {
                    FindData(number, actor.Squad).Placed--;
                    Enlist(ref actor, ref biped, number, i);
                    own = FindAllGroups(info.Squads[i].Source);
                }
            }

            PositionGroups wanted = (own & near) != 0 ? near : own;
            int best = -1;
            for (int i = 0; i < positions.Count; i++)
            {
                if (((PositionGroups)(1 << (int)positions[i].GroupIndex) & wanted) != 0 && (!_claimed[i] || i == actor.FollowPosition - 1)
                    && (best < 0 || Vector3.DistanceSquared(world.At(positions[i]), target) < Vector3.DistanceSquared(world.At(positions[best]), target)))
                {
                    best = i;
                }
            }

            // Only worth the walk if it ends up nearer than it is.
            if (best < 0 || best == actor.FollowPosition - 1 || Vector3.Distance(world.At(positions[best]), target) >= away - Reach)
            {
                continue;
            }

            if (!world.Navigation.Walk(biped.Object, world.At(positions[best])))
            {
                // There is no way there from here.
                continue;
            }

            Mark(best + 1);
            actor.FollowPosition = best + 1;
            (actor.Post, actor.IsNewPost, actor.Action) = (world.Keep(world.At(positions[best])), 1, ActorAction.Return);
        }

        void Mark(int position)
        {
            if (position > 0 && position <= positions.Count)
            {
                _claimed[position - 1] = true;
            }
        }
    }
}
