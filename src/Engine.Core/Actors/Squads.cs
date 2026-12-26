using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>
/// Encounters and squads: who belongs to which, what a squad does when it has
/// nobody to fight, and everything a script can ask of them. Scripts name an
/// encounter or a squad with one number: see <see cref="Level.FindAiNames"/>.
/// </summary>
internal sealed partial class Squads(World world, ActorSystem system, Senses senses)
{
    /// <summary>How near a move position counts as being there.</summary>
    private const float Reach = 1;

    private const float RadiansPerDegree = MathF.PI / 180;

    /// <summary>How often each encounter looks at how its platoons and squads are doing, in ticks.</summary>
    private const int TicksPerReview = 10;

    /// <summary>How long actors keep running to a new squad before they give up on getting there.</summary>
    private const float SecondsToManeuver = 15;

    // Working space, filled in again every time it is used. None of it is game state.
    private readonly int[] _living = new int[GameState.MaxSquads];
    private readonly float[] _health = new float[GameState.MaxSquads];

    private Span<ActorData> Actors => world.State.Actors.Items;

    // ---- Belonging ----

    /// <summary>Puts a new actor in a squad, as the squad starts out.</summary>
    internal void Join(ref ActorData actor, ref BipedData biped, int encounter, int squad)
    {
        Encounter source = world.Level.Encounters[encounter].Source;
        Enlist(ref actor, ref biped, encounter, squad);
        actor.IsBlind = (source.Flags & EncounterFlags.InitiallyBlind) != 0 ? 1 : 0;
        actor.IsDeaf = (source.Flags & EncounterFlags.InitiallyDeaf) != 0 ? 1 : 0;
        actor.IsBraindead = (source.Flags & EncounterFlags.InitiallyBraindead) != 0 ? 1 : 0;
    }

    /// <summary>The squad an actor is in, or null if an edit took it away.</summary>
    internal Squad? Find(in ActorData actor) =>
        actor.Encounter == 0 ? null : world.Level.Encounters[actor.Encounter - 1].Squads[actor.Squad].Source;

    /// <summary>The groups of firing positions an actor's squad lets it use for something right now.</summary>
    internal PositionGroups FindGroups(in ActorData actor, PositionUse use)
    {
        if (Find(actor) is not Squad squad)
        {
            return PositionGroups.None;
        }

        bool isDefending = IsDefending(actor);
        return use switch
        {
            // Anywhere will do to run to.
            PositionUse.Flee => squad.Attacking | squad.AttackingSearch | squad.AttackingGuard
                | squad.Defending | squad.DefendingSearch | squad.DefendingGuard,
            PositionUse.Fight => isDefending ? squad.Defending : squad.Attacking,
            PositionUse.Search => isDefending ? squad.DefendingSearch : squad.AttackingSearch,
            _ => isDefending ? squad.DefendingGuard : squad.AttackingGuard,
        };
    }

    /// <summary>True if an actor's squad is defending, and not attacking.</summary>
    internal bool IsDefending(in ActorData actor) => actor.Encounter != 0
        && world.State.Squads.Items[Level.FindSquadNumber(actor.Encounter - 1, actor.Squad)].IsDefending != 0;

    internal bool MaySearch(in ActorData actor) => Find(actor) is not Squad squad
        || ((squad.Flags & SquadFlags.NeverSearch) == 0
            && world.Level.Encounters[actor.Encounter - 1].Source.SearchBehavior != SearchBehavior.Never);

    internal bool IsTenacious(in ActorData actor) =>
        actor.Encounter != 0 && world.Level.Encounters[actor.Encounter - 1].Source.SearchBehavior == SearchBehavior.Tenacious;

    /// <summary>Call after an edit. Squads are matched up by name, or failing that, by where they come in the list.</summary>
    internal void Renumber(Level old)
    {
        Level next = world.Level;
        Span<SquadData> squads = world.State.Squads.Items;

        // This only ever happens in an editor, so it may use memory of its own.
        SquadData[] before = squads.ToArray();
        squads.Clear();
        for (int i = 0; i < old.Encounters.Length; i++)
        {
            for (int j = 0; j < old.Encounters[i].Squads.Length; j++)
            {
                if (FindNew(old, next, i, j) is var (encounter, squad))
                {
                    SquadData was = before[Level.FindSquadNumber(i, j)];
                    ref SquadData now = ref squads[Level.FindSquadNumber(encounter, squad)];
                    now = was with { Placed = now.Placed + was.Placed };
                }
            }
        }

        // When the last grenade was thrown is not worth carrying over, and platoons may do what they did again.
        world.State.Encounters.Clear();
        world.State.Platoons.Clear();
        StartLevel();
        foreach (ref ActorData actor in Actors)
        {
            // Firing positions may have been renumbered too, so everyone picks again.
            (actor.Position, actor.PositionEnd) = (0, 0);
            if (!actor.IsActive || actor.Encounter == 0)
            {
                continue;
            }

            if (FindNew(old, next, actor.Encounter - 1, actor.Squad) is var (encounter, squad))
            {
                (actor.Encounter, actor.Squad) = (encounter + 1, squad);
                if (actor.MovePosition > next.Encounters[encounter].Squads[squad].Source.MovePositions.Count)
                {
                    actor.MovePosition = 0;
                }
            }
            else
            {
                (actor.Encounter, actor.Squad, actor.MovePosition) = (0, 0, 0);
                actor.State = SquadState.None;
            }
        }
    }

    private static (int Encounter, int Squad)? FindNew(Level old, Level next, int encounter, int squad)
    {
        string name = old.Encounters[encounter].Source.Name;
        int found = FindIndex(next.Encounters.Length, i => next.Encounters[i].Source.Name == name);
        if (found < 0)
        {
            // It may only have been renamed.
            found = old.Encounters.Length == next.Encounters.Length ? encounter : -1;
        }

        if (found < 0)
        {
            return null;
        }

        string squadName = old.Encounters[encounter].Squads[squad].Source.Name;
        ImmutableArray<SquadInfo> squads = next.Encounters[found].Squads;
        int foundSquad = squadName.Length == 0 ? -1 : FindIndex(squads.Length, i => squads[i].Source.Name == squadName);
        foundSquad = foundSquad >= 0 ? foundSquad : squad < squads.Length ? squad : -1;
        return foundSquad < 0 ? null : (found, foundSquad);

        static int FindIndex(int count, Func<int, bool> matches)
        {
            for (int i = 0; i < count; i++)
            {
                if (matches(i))
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <summary>Sets up what encounters and platoons start out doing. Call before anyone is placed.</summary>
    internal void StartLevel()
    {
        for (int i = 0; i < world.Level.Encounters.Length; i++)
        {
            Encounter encounter = world.Level.Encounters[i].Source;
            world.State.Encounters.Items[i].IsRespawning = (encounter.Flags & EncounterFlags.RespawnEnabled) != 0 ? 1 : 0;
            for (int j = 0; j < encounter.Squads.Count; j++)
            {
                FindData(i, j).IsMigrationTarget = (encounter.Squads[j].Flags & SquadFlags.AutomaticMigration) != 0 ? 1 : 0;
                HoldBack(i, j, isPlaced: false);
                if ((encounter.Flags & EncounterFlags.NotInitiallyCreated) == 0)
                {
                    // Its actors are about to be placed with the level.
                    HoldBack(i, j, isPlaced: true);
                }

                int platoon = encounter.Squads[j].Platoon;
                if (platoon >= 0 && platoon < encounter.Platoons.Count
                    && (encounter.Platoons[platoon].Flags & PlatoonFlags.StartInDefendingState) != 0)
                {
                    world.State.Squads.Items[Level.FindSquadNumber(i, j)].IsDefending = 1;
                }
            }
        }
    }

    private void Enlist(ref ActorData actor, ref BipedData biped, int encounter, int squad)
    {
        EncounterInfo info = world.Level.Encounters[encounter];
        (actor.Encounter, actor.Squad) = (encounter + 1, squad);

        // A side that a script gave the encounter comes before the one in its tag.
        Team team = world.State.Encounters.Items[encounter].Team is not Team.None and Team given ? given : info.Source.TeamIndex;
        if (team != Team.None)
        {
            biped.Team = team;
        }

        SetState(ref actor, info.Squads[squad].Source.InitialState);
        world.State.Squads.Items[Level.FindSquadNumber(encounter, squad)].Placed++;
    }

    internal static void SetState(ref ActorData actor, SquadState state)
    {
        actor.State = state;
        (actor.MovePosition, actor.MoveStep, actor.MoveEnd) = (0, 1, 0);
        (actor.Position, actor.PositionEnd, actor.FollowPosition) = (0, 0, 0);
        if (state is SquadState.Alert or SquadState.Guarding)
        {
            // Both mean being on guard, and so quicker to notice things.
            ActorSystem.Alarm(ref actor, Alertness.Guard);
        }
    }

    // ---- Nobody to fight ----

    /// <summary>Called when an actor has lost track of its last enemy.</summary>
    internal void Settle(ref ActorData actor, in BipedData biped, Vector3 feet)
    {
        if (Find(actor) is not Squad squad)
        {
            return;
        }

        // With no state to return to, it carries on with whatever it was doing before.
        SetState(ref actor, squad.ReturnState == SquadState.None ? actor.State : squad.ReturnState);

        // It stays wherever the fight left it, unless its state sends it somewhere, or it was sent somewhere meanwhile.
        if (actor.IsNewPost == 0)
        {
            (actor.Post, actor.PostYaw) = (world.Keep(feet), biped.Yaw);
        }
    }

    /// <summary>Called when an actor gets to where it was going.</summary>
    internal void Arrive(ref ActorData actor, ActorTag tag)
    {
        if (actor.State >= SquadState.Guarding)
        {
            actor.MoveEnd = world.Tick + system.Positions.PickStay(actor, tag);
        }
        else if (actor.MovePosition != 0 && Find(actor) is Squad squad && actor.MovePosition <= squad.MovePositions.Count)
        {
            actor.MoveEnd = world.Tick + system.Pick(squad.MovePositions[actor.MovePosition - 1].Time);
        }
    }

    /// <summary>
    /// Sends an actor that is standing around to its next move position, if its
    /// state is one of the moving ones and it has stayed long enough. Returns true
    /// if it set off.
    /// </summary>
    internal bool Patrol(ref ActorData actor, in BipedData biped, ActorTag tag, Vector3 feet)
    {
        if (IsFollowing(actor))
        {
            // It has gone where it is to keep up with someone, and stays until they move on.
            return false;
        }

        if (actor.State >= SquadState.Guarding)
        {
            return system.Positions.Guard(ref actor, biped, tag, feet);
        }

        if (actor.State < SquadState.MovingLoop || world.Tick < actor.MoveEnd
            || Find(actor) is not Squad squad || squad.MovePositions.Count == 0)
        {
            return false;
        }

        int count = squad.MovePositions.Count;
        int current = Math.Min(actor.MovePosition, count) - 1;
        int next;
        switch (actor.State)
        {
            case SquadState.MovingLoop:
                next = current < 0 ? FindNearest(squad, feet) : (current + 1) % count;
                break;
            case SquadState.MovingLoopBackAndForth:
                if (current < 0)
                {
                    (next, actor.MoveStep) = (FindNearest(squad, feet), 1);
                    break;
                }

                if (current + actor.MoveStep < 0 || current + actor.MoveStep >= count)
                {
                    actor.MoveStep = -actor.MoveStep;
                }

                next = Math.Clamp(current + actor.MoveStep, 0, count - 1);
                break;
            case SquadState.MovingLoopRandomly:
                next = PickPosition(squad, except: count > 1 ? current : -1);
                break;
            case SquadState.MovingRandomly:
                next = PickPosition(squad, except: -1);
                break;
            default:
                next = current < 0 ? PickPosition(squad, except: -1) : current;
                break;
        }

        MovePosition position = squad.MovePositions[next];
        actor.MovePosition = next + 1;
        (actor.Post, actor.PostYaw, actor.IsNewPost) = (world.Keep(world.At(position)), position.Facing * RadiansPerDegree, 0);
        if (Vector3.Distance(feet, world.At(actor.Post)) <= Reach)
        {
            // It is there already, so it only has to wait again.
            Arrive(ref actor, tag);
            return false;
        }

        // If it cannot get there, it gives up and tries the next one when its time is up.
        actor.Action = ActorAction.Return;
        world.Navigation.Walk(biped.Object, world.At(actor.Post));
        return true;
    }

    private int FindNearest(Squad squad, Vector3 feet)
    {
        int nearest = 0;
        for (int i = 1; i < squad.MovePositions.Count; i++)
        {
            if (Vector3.DistanceSquared(world.At(squad.MovePositions[i]), feet)
                < Vector3.DistanceSquared(world.At(squad.MovePositions[nearest]), feet))
            {
                nearest = i;
            }
        }

        return nearest;
    }

    /// <summary>Picks a move position at random, by weight.</summary>
    /// <param name="except">One that may not be picked, or -1.</param>
    private int PickPosition(Squad squad, int except)
    {
        float total = 0;
        for (int i = 0; i < squad.MovePositions.Count; i++)
        {
            total += i == except ? 0 : Math.Max(squad.MovePositions[i].Weight, 0);
        }

        // With no weights to go by, every one is as likely as the next.
        bool isEven = total <= 0;
        total = isEven ? squad.MovePositions.Count - (except >= 0 ? 1 : 0) : total;
        float pick = world.State.Random.NextUnit() * total;
        int last = -1;
        for (int i = 0; i < squad.MovePositions.Count; i++)
        {
            float weight = i == except ? 0 : isEven ? 1 : Math.Max(squad.MovePositions[i].Weight, 0);
            if (weight <= 0)
            {
                continue;
            }

            last = i;
            pick -= weight;
            if (pick < 0)
            {
                return i;
            }
        }

        return Math.Max(last, 0);
    }

    // ---- What scripts ask for ----

    internal bool IsIn(in ActorData actor, int ai) =>
        actor.IsActive && actor.Encounter != 0 && Covers(ai, actor.Encounter - 1, actor.Squad);

    /// <summary>True if the number a script gave covers a squad: its encounter, its platoon, or the squad itself.</summary>
    private bool Covers(int ai, int encounter, int squad)
    {
        int part = ai & 0xFFFF;
        if (ai >> 16 != encounter || part == 0)
        {
            return ai >> 16 == encounter;
        }

        return (part & Level.PlatoonBit) != 0
            ? world.Level.Encounters[encounter].Squads[squad].Source.Platoon == (part & ~Level.PlatoonBit) - 1
            : squad == part - 1;
    }

    private static int ToAi(int encounter, int squad) => encounter << 16 | (squad + 1);

    /// <summary>Places every actor of an encounter, platoon or squad again, whether or not the last lot are still there.</summary>
    internal void Place(int ai)
    {
        int encounter = ai >> 16;
        ImmutableArray<SquadInfo> squads = world.Level.Encounters[encounter].Squads;
        for (int i = 0; i < squads.Length; i++)
        {
            if (!Covers(ai, encounter, i))
            {
                continue;
            }

            // Only as many as this difficulty places.
            int count = squads[i].Source.FindSize(world.Difficulty);
            for (int j = 0; j < count; j++)
            {
                world.Objects.CreateAnother(squads[i].Members[j]);
            }

            HoldBack(encounter, i, isPlaced: true);
        }
    }

    /// <summary>Removes actors without a trace.</summary>
    /// <param name="ai">An encounter or squad, or -1 for every actor there is.</param>
    internal void Erase(int ai)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref readonly ActorData actor = ref Actors[details.Index];
            if (ai < 0 ? actor.IsActive : IsIn(actor, ai))
            {
                world.Objects.Destroy(world.State.Bipeds.Get(details).Object);
            }
        }
    }

    /// <param name="isSilent">True to have them gone without a sound, a clip or anyone taking notice, as Halo's silent kill is.</param>
    internal void Kill(int ai, bool isSilent = false)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (IsIn(Actors[details.Index], ai))
            {
                world.Bipeds.Kill(world.State.Bipeds.Get(details).Object, isSilent);
            }
        }
    }

    /// <summary>Has an encounter playfight, or fight in earnest again. A squad's number stands for its whole encounter, as in Halo.</summary>
    internal void SetPlayfighting(int ai, bool isPlayfighting)
    {
        if ((uint)(ai >> 16) < (uint)world.Level.Encounters.Length)
        {
            world.State.Encounters.Items[ai >> 16].IsPlayfighting = isPlayfighting ? 1 : 0;
        }
    }

    /// <summary>True if a biped is an actor of an encounter that is playfighting, so that nothing it does hurts.</summary>
    internal bool IsPlayfighting(DatumHandle biped)
    {
        if (!world.Objects.Exists(biped) || world.Objects.Get(biped).Type != Objects.ObjectType.Biped)
        {
            return false;
        }

        ref readonly ActorData actor = ref Actors[world.Objects.Get(biped).Details.Index];
        return actor.IsActive && actor.Encounter != 0 && world.State.Encounters.Items[actor.Encounter - 1].IsPlayfighting != 0;
    }

    /// <summary>
    /// Adds the bodies of an encounter's or squad's actors to a script's list, in
    /// the order the level places them. Of two made from one placement, the one in
    /// the earlier slot comes first.
    /// </summary>
    internal void AddActors(int ai, Scripting.ScriptValue list)
    {
        // Each pass adds whoever comes next, so nothing is allocated to sort them.
        long last = -1;
        while (true)
        {
            long next = long.MaxValue;
            DatumHandle found = DatumHandle.None;
            foreach (DatumHandle details in world.State.Bipeds)
            {
                if (!IsIn(Actors[details.Index], ai))
                {
                    continue;
                }

                DatumHandle body = world.State.Bipeds.Get(details).Object;
                long order = (long)(world.Objects.Get(body).Placement + 1) << 16 | body.Index;
                if (order > last && order < next)
                {
                    (next, found) = (order, body);
                }
            }

            if (found.IsNone)
            {
                return;
            }

            world.Scripts.AddToList(list, found);
            last = next;
        }
    }

    internal int CountLiving(int ai)
    {
        int living = 0;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            living += IsIn(Actors[details.Index], ai) ? 1 : 0;
        }

        return living;
    }

    /// <summary>How many have been placed since the level started, counting those that have since died.</summary>
    internal int CountPlaced(int ai)
    {
        int encounter = ai >> 16;
        int placed = 0;
        for (int i = 0; i < world.Level.Encounters[encounter].Squads.Length; i++)
        {
            placed += Covers(ai, encounter, i) ? world.State.Squads.Items[Level.FindSquadNumber(encounter, i)].Placed : 0;
        }

        return placed;
    }

    /// <summary>The share of those placed that are still alive, from 0 to 1.</summary>
    internal float FindLivingFraction(int ai)
    {
        int placed = CountPlaced(ai);
        return placed == 0 ? 0 : Math.Min((float)CountLiving(ai) / placed, 1);
    }

    /// <summary>The health left among those placed, from 0 to 1. The dead count as having none.</summary>
    internal float FindStrength(int ai)
    {
        float health = 0;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (IsIn(Actors[details.Index], ai))
            {
                ref readonly BipedData biped = ref world.State.Bipeds.Get(details);
                health += Math.Clamp(biped.Health / world.Bipeds.FindVitality(biped.Object).Health, 0, 1);
            }
        }

        int placed = CountPlaced(ai);
        return placed == 0 ? 0 : Math.Min(health / placed, 1);
    }

    /// <summary>
    /// How far into a fight the most involved actor is. 0: none are alive and awake. 1: they
    /// suspect nothing. 2: on guard. 3: looking for someone. 4: sure someone is
    /// there, without seeing them. 5: can see an enemy. 6: fighting.
    /// </summary>
    internal int FindStatus(int ai)
    {
        int most = 0;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref readonly ActorData actor = ref Actors[details.Index];
            if (!IsIn(actor, ai))
            {
                continue;
            }

            if (actor.IsBraindead != 0)
            {
                // It is alive, but takes no part in anything.
                continue;
            }

            int status = actor.Alertness == Alertness.NonCombat ? 1 : 2;
            if (world.Tick < actor.InterestEnd)
            {
                status = 3;
            }

            foreach (ref readonly Prop prop in (ReadOnlySpan<Prop>)actor.Props)
            {
                if (prop.Unit.IsNone || prop.Knowledge == Knowledge.Glimpsed)
                {
                    continue;
                }

                bool isFighting = actor.Action == ActorAction.Fight && world.Tick >= actor.SurpriseEnd;
                status = Math.Max(status, prop.IsVisible != 0 ? isFighting ? 6 : 5 : actor.Action == ActorAction.Search ? 3 : 4);
            }

            most = Math.Max(most, status);
        }

        return most;
    }

    /// <summary>Moves actors into another squad. They take up its state, and its starting locations if it stands still.</summary>
    /// <param name="to">A squad, or an encounter or platoon to join the first squad of.</param>
    /// <param name="flees">True if they run there without stopping to fight.</param>
    /// <returns>False if there is no squad to move them into.</returns>
    /// <param name="says">Something for the first of them to say, or null.</param>
    internal bool Migrate(int from, int to, bool flees = false, DialogueSlot? says = null)
    {
        int encounter = to >> 16;
        int squad = 0;
        while (squad < world.Level.Encounters[encounter].Squads.Length && !Covers(to, encounter, squad))
        {
            squad++;
        }

        if (squad == world.Level.Encounters[encounter].Squads.Length)
        {
            return false;
        }

        Squad target = world.Level.Encounters[encounter].Squads[squad].Source;
        int moved = 0;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (!IsIn(actor, from) || (actor.Encounter == encounter + 1 && actor.Squad == squad))
            {
                continue;
            }

            ref BipedData biped = ref world.State.Bipeds.Get(details);
            world.State.Squads.Items[Level.FindSquadNumber(actor.Encounter - 1, actor.Squad)].Placed--;
            Enlist(ref actor, ref biped, encounter, squad);
            if (moved == 0 && says is DialogueSlot line)
            {
                system.Speech.Say(biped.Object, line);
            }

            if (target.StartingLocations.Count > 0)
            {
                StartingLocation start = target.StartingLocations[moved % target.StartingLocations.Count];
                var body = (BipedTag)world.Objects.GetDefinition(biped.Object);
                actor.Post = world.Keep(start.Position - new Vector3(0, body.Size.Y / 2, 0));
                (actor.PostYaw, actor.IsNewPost) = (start.Facing * RadiansPerDegree, 0);
                if (flees && actor.IsBerserk == 0)
                {
                    (actor.FleeEnd, actor.CowerEnd, actor.IsFleeingToPost) =
                        (world.Tick + EngineInfo.ToTicks(SecondsToManeuver), 0, 1);
                }
            }

            moved++;
        }

        return true;
    }

    /// <summary>
    /// Moves one actor into an encounter or squad, where it is. Given an encounter, it joins its first
    /// squad. This is how whoever gets into a vehicle that belongs to an encounter comes to be in it.
    /// </summary>
    /// <param name="to">The encounter or squad, as scripts number them.</param>
    internal void Join(DatumHandle unit, int to)
    {
        int encounter = to >> 16;
        if (!world.Bipeds.IsAlive(unit) || (uint)encounter >= (uint)world.Level.Encounters.Length)
        {
            return;
        }

        int squad = 0;
        while (squad < world.Level.Encounters[encounter].Squads.Length && !Covers(to, encounter, squad))
        {
            squad++;
        }

        DatumHandle details = world.Objects.Get(unit).Details;
        ref ActorData actor = ref Actors[details.Index];
        if (squad == world.Level.Encounters[encounter].Squads.Length || !actor.IsActive
            || (actor.Encounter == encounter + 1 && actor.Squad == squad))
        {
            return;
        }

        if (actor.Encounter != 0)
        {
            world.State.Squads.Items[Level.FindSquadNumber(actor.Encounter - 1, actor.Squad)].Placed--;
        }

        Enlist(ref actor, ref world.State.Bipeds.Get(details), encounter, squad);
    }

    /// <summary>Moves the actors of each squad into the squad it names to maneuver to.</summary>
    /// <param name="flees">True if they run there whatever their platoon says.</param>
    internal void Maneuver(int ai, bool flees)
    {
        int encounter = ai >> 16;
        Encounter source = world.Level.Encounters[encounter].Source;
        for (int i = 0; i < source.Squads.Count; i++)
        {
            Squad squad = source.Squads[i];
            if (!Covers(ai, encounter, i) || squad.ManeuverToSquad < 0 || squad.ManeuverToSquad >= source.Squads.Count)
            {
                continue;
            }

            bool isTold = squad.Platoon >= 0 && squad.Platoon < source.Platoons.Count
                && (source.Platoons[squad.Platoon].Flags & PlatoonFlags.FleeWhenManeuvering) != 0;
            Migrate(ToAi(encounter, i), ToAi(encounter, squad.ManeuverToSquad), flees || isTold, DialogueSlot.Retreat);
        }
    }

    /// <summary>Lets platoons maneuver when their condition comes true, or stops them. Their conditions still come true once.</summary>
    internal void SetManeuverEnabled(int ai, bool isEnabled)
    {
        int encounter = ai >> 16;
        Encounter source = world.Level.Encounters[encounter].Source;
        for (int i = 0; i < source.Platoons.Count; i++)
        {
            // A squad stands for the platoon it is in.
            bool isMeant = false;
            for (int j = 0; j < source.Squads.Count; j++)
            {
                isMeant |= source.Squads[j].Platoon == i && Covers(ai, encounter, j);
            }

            if (isMeant || (ai & 0xFFFF) == (Level.PlatoonBit | (i + 1)) || (ai & 0xFFFF) == 0)
            {
                world.State.Platoons.Items[encounter * GameState.MaxPlatoons + i].IsManeuverOff = isEnabled ? 0 : 1;
            }
        }
    }

    internal void SetRespawning(int ai, bool isRespawning) =>
        world.State.Encounters.Items[ai >> 16].IsRespawning = isRespawning ? 1 : 0;

    /// <summary>Makes actors berserk until a script says otherwise, or calms them down.</summary>
    internal void SetBerserk(int ai, bool isBerserk)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (IsIn(actor, ai))
            {
                system.Morale.SetBerserk(ref actor, world.State.Bipeds.Get(details).Object, isBerserk ? 2 : 0);
            }
        }
    }

    internal void SetChargeAllowed(int ai, bool isAllowed)
    {
        foreach (ref ActorData actor in Actors)
        {
            actor.IsChargeOff = IsIn(actor, ai) ? isAllowed ? 0 : 1 : actor.IsChargeOff;
        }
    }

    // ---- Platoons and respawning ----

    /// <summary>
    /// Lets each encounter look, a few times a second, at how its platoons and
    /// squads are doing: whether a platoon's condition has come true, and whether a
    /// squad needs topping up.
    /// </summary>
    internal void Review()
    {
        for (int i = world.Tick % TicksPerReview; i < world.Level.Encounters.Length; i += TicksPerReview)
        {
            Encounter encounter = world.Level.Encounters[i].Source;
            bool isRespawning = world.State.Encounters.Items[i].IsRespawning != 0;
            ReviewTimers(i);
            Follow(i);
            if (encounter.Platoons.Count == 0 && !isRespawning)
            {
                continue;
            }

            Array.Clear(_living);
            Array.Clear(_health);
            foreach (DatumHandle details in world.State.Bipeds)
            {
                ref readonly ActorData actor = ref Actors[details.Index];
                if (actor.IsActive && actor.Encounter == i + 1)
                {
                    ref readonly BipedData biped = ref world.State.Bipeds.Get(details);
                    _living[actor.Squad]++;
                    _health[actor.Squad] += Math.Clamp(biped.Health / world.Bipeds.FindVitality(biped.Object).Health, 0, 1);
                }
            }

            for (int j = 0; j < encounter.Platoons.Count; j++)
            {
                ReviewPlatoon(i, encounter, j);
            }

            for (int j = 0; isRespawning && j < encounter.Squads.Count; j++)
            {
                Respawn(i, encounter.Squads[j], j);
            }
        }
    }

    private void ReviewPlatoon(int number, Encounter encounter, int index)
    {
        Platoon platoon = encounter.Platoons[index];
        ref PlatoonData data = ref world.State.Platoons.Items[number * GameState.MaxPlatoons + index];
        int placed = 0;
        int living = 0;
        float health = 0;
        for (int i = 0; i < encounter.Squads.Count; i++)
        {
            if (encounter.Squads[i].Platoon == index)
            {
                placed += world.State.Squads.Items[Level.FindSquadNumber(number, i)].Placed;
                living += _living[i];
                health += _health[i];
            }
        }

        if (data.HasChanged == 0 && IsTrue(platoon.ChangeAttackingDefendingStateWhen, placed, living, health))
        {
            // Whichever of the two the other platoon was doing, it now does the other.
            data.HasChanged = 1;
            int other = platoon.HappensTo >= 0 ? platoon.HappensTo : index;
            for (int i = 0; i < encounter.Squads.Count; i++)
            {
                if (encounter.Squads[i].Platoon == other)
                {
                    bool isDefending = world.State.Squads.Items[Level.FindSquadNumber(number, i)].IsDefending != 0;
                    SetDefending(ToAi(number, i), !isDefending);
                }
            }
        }

        if (data.HasManeuvered == 0 && IsTrue(platoon.ManeuverWhen, placed, living, health))
        {
            data.HasManeuvered = 1;
            int other = platoon.ManeuverHappensTo >= 0 ? platoon.ManeuverHappensTo : index;
            if (world.State.Platoons.Items[number * GameState.MaxPlatoons + other].IsManeuverOff == 0)
            {
                Maneuver(number << 16 | Level.PlatoonBit | (other + 1), flees: false);
            }
        }
    }

    /// <param name="placed">How many have been placed, counting the dead.</param>
    /// <param name="health">What is left of the health of those alive, each counting from 0 to 1.</param>
    private static bool IsTrue(PlatoonCondition condition, int placed, int living, float health)
    {
        if (placed <= 0)
        {
            return false;
        }

        float strength = health / placed;
        float dead = (float)(placed - living) / placed;
        return condition switch
        {
            PlatoonCondition.Strength75 => strength <= 0.75f,
            PlatoonCondition.Strength50 => strength <= 0.5f,
            PlatoonCondition.Strength25 => strength <= 0.25f,
            PlatoonCondition.AnybodyDead => living < placed,
            PlatoonCondition.Dead25 => dead >= 0.25f,
            PlatoonCondition.Dead50 => dead >= 0.5f,
            PlatoonCondition.Dead75 => dead >= 0.75f,
            PlatoonCondition.AllButOneDead => living <= 1,
            PlatoonCondition.AllDead => living == 0,
            _ => false,
        };
    }

    /// <summary>Tops a squad up once it has been short for long enough.</summary>
    private void Respawn(int encounter, Squad squad, int index)
    {
        ref SquadData data = ref world.State.Squads.Items[Level.FindSquadNumber(encounter, index)];
        ImmutableArray<int> members = world.Level.Encounters[encounter].Squads[index].Members;
        int count = squad.FindSize(world.Difficulty);
        int left = squad.RespawnTotal > 0 ? squad.RespawnTotal - data.Respawned : int.MaxValue;
        if (_living[index] >= squad.RespawnMinActors || left <= 0 || count == 0)
        {
            data.NextRespawn = 0;
            return;
        }

        if (data.NextRespawn == 0)
        {
            data.NextRespawn = world.Tick + system.Pick(squad.RespawnDelay);
            return;
        }

        if (world.Tick < data.NextRespawn)
        {
            return;
        }

        data.NextRespawn = 0;
        int wanted = Math.Min(Math.Max(squad.RespawnMaxActors, squad.RespawnMinActors) - _living[index], left);
        for (int i = 0; i < wanted; i++)
        {
            // A full level places nobody, and then there is no point in going on.
            if (world.Objects.CreateAnother(members[(data.Respawned + i) % count]).IsNone)
            {
                wanted = i;
            }
        }

        data.Respawned += wanted;
    }

    /// <summary>Switches squads between the firing positions they attack from and the ones they defend from.</summary>
    internal void SetDefending(int ai, bool isDefending)
    {
        int encounter = ai >> 16;
        bool hasChanged = false;
        for (int i = 0; i < world.Level.Encounters[encounter].Squads.Length; i++)
        {
            if (Covers(ai, encounter, i))
            {
                ref int was = ref world.State.Squads.Items[Level.FindSquadNumber(encounter, i)].IsDefending;
                hasChanged |= was != (isDefending ? 1 : 0);
                was = isDefending ? 1 : 0;
            }
        }

        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (!IsIn(actor, ai))
            {
                continue;
            }

            // Whoever is standing somewhere picks again at once. Whoever is on the way gets there first.
            actor.PositionEnd = Math.Min(actor.PositionEnd, world.Tick);
            actor.MoveEnd = Math.Min(actor.MoveEnd, world.Tick);
            if (hasChanged && !isDefending)
            {
                // One of them calls the advance. The rest keep quiet, as with anything said for all.
                system.Speech.Say(world.State.Bipeds.Get(details).Object, DialogueSlot.Advance);
            }
        }
    }

    internal void SetBlind(int ai, bool isBlind)
    {
        foreach (ref ActorData actor in Actors)
        {
            actor.IsBlind = IsIn(actor, ai) ? isBlind ? 1 : 0 : actor.IsBlind;
        }
    }

    internal void SetDeaf(int ai, bool isDeaf)
    {
        foreach (ref ActorData actor in Actors)
        {
            actor.IsDeaf = IsIn(actor, ai) ? isDeaf ? 1 : 0 : actor.IsDeaf;
        }
    }

    /// <summary>Stops actors doing anything at all, or starts them again from their squad's first state.</summary>
    internal void SetBraindead(int ai, bool isBraindead)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (!IsIn(actor, ai) || (actor.IsBraindead != 0) == isBraindead)
            {
                continue;
            }

            ref BipedData biped = ref world.State.Bipeds.Get(details);
            actor.IsBraindead = isBraindead ? 1 : 0;
            if (isBraindead)
            {
                // Nobody is at its controls now, so let go of them. It forgets whoever it was fighting.
                (biped.Move, biped.Buttons) = (Vector2.Zero, PlayerButtons.None);
                world.Navigation.Halt(biped.Object);
                actor.Action = ActorAction.Wait;
                ((Span<Prop>)actor.Props).Clear();
            }
            else if (Find(actor) is Squad squad)
            {
                SetState(ref actor, squad.InitialState);
            }
        }
    }

    internal void Renew(int ai)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            if (IsIn(Actors[details.Index], ai))
            {
                system.Renew(Actors[details.Index], ref world.State.Bipeds.Get(details));
            }
        }
    }

    /// <summary>Puts actors back on their squad's starting locations, sharing them out in order.</summary>
    internal void Teleport(int ai)
    {
        Span<int> taken = stackalloc int[GameState.MaxSquads];
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref readonly ActorData actor = ref Actors[details.Index];
            if (IsIn(actor, ai) && Find(actor) is Squad squad && squad.StartingLocations.Count > 0)
            {
                StartingLocation start = squad.StartingLocations[taken[actor.Squad]++ % squad.StartingLocations.Count];
                world.Objects.SetTransform(
                    world.State.Bipeds.Get(details).Object, start.Position, Angles.ToQuaternion(new Vector3(start.Facing, 0, 0)));
            }
        }
    }

    /// <summary>Tells actors where someone is. Only those who are their enemy's take any notice.</summary>
    /// <param name="others">The encounter or squad to tell them about, or -1 for the player.</param>
    internal void Reveal(int ai, int others)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (!IsIn(actor, ai))
            {
                continue;
            }

            ref readonly BipedData biped = ref world.State.Bipeds.Get(details);
            if (others < 0)
            {
                if (world.Objects.Exists(world.Player.Biped))
                {
                    senses.Reveal(ref actor, biped, world.Player.Biped);
                }

                continue;
            }

            foreach (DatumHandle other in world.State.Bipeds)
            {
                if (IsIn(Actors[other.Index], others))
                {
                    senses.Reveal(ref actor, biped, world.State.Bipeds.Get(other).Object);
                }
            }
        }
    }
}
