using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>What an actor wants a firing position for, which decides the groups it may pick from.</summary>
internal enum PositionUse
{
    Fight,
    Search,
    Guard,
    /// <summary>Running away, which any group will do for.</summary>
    Flee,
}

/// <summary>
/// Firing positions: places a level says actors may stand. This picks between them,
/// walks actors there during a fight, and sends them to one their enemy cannot see
/// when they are in trouble. A squad that names no groups never comes here, and
/// fights from wherever it is.
/// </summary>
internal sealed class Positions
{
    /// <summary>How near a firing position counts as being there.</summary>
    private const float Reach = 1;

    /// <summary>Nobody stops exactly on a firing position, so cover has to hide this much to either side as well.</summary>
    private const float Slack = 0.5f;

    /// <summary>A hidden firing position this close makes one a better place to fight from.</summary>
    private const float CoverNearby = 4;

    /// <summary>How long an actor that has reached cover may still be seen before it counts as having failed to hide.</summary>
    private const float SecondsToSettle = 1;

    /// <summary>How long to wait before trying again when there was nowhere to go.</summary>
    private const float SecondsToRetry = 1;

    /// <summary>The share of what it lost lately that an actor gets over each tick. It takes about two seconds.</summary>
    private const float Recovery = EngineInfo.SecondsPerTick / 2;

    private readonly World _world;
    private readonly ActorSystem _system;
    private readonly Senses _senses;
    private readonly Squads _squads;
    private readonly Combat _combat;

    // Working space, filled in again every time it is used. None of it is game state.
    private readonly float[] _scores = new float[GameState.MaxFiringPositions];
    private readonly bool[] _isHidden = new bool[GameState.MaxFiringPositions];
    private readonly bool[] _isTaken = new bool[GameState.MaxFiringPositions];
    private readonly int[] _cover = new int[GameState.MaxFiringPositions];
    private readonly Vector3[] _friends = new Vector3[GameState.MaxBipeds * 2];
    private readonly (Vector3 Place, float Radius)[] _dangers = new (Vector3, float)[8];

    /// <summary>Which firing positions someone can stand at. It follows from the level alone, so it is worked out once.</summary>
    private readonly bool[] _isStandable = new bool[GameState.MaxEncounters * GameState.MaxFiringPositions];

    /// <summary>The vehicle each firing position rides in, as one of the level's placements, or -1. Follows from the level, like the above.</summary>
    private readonly int[] _ships = new int[GameState.MaxEncounters * GameState.MaxFiringPositions];
    private Level? _checkedLevel;
    private Navmesh? _checkedMesh;

    internal Positions(World world, ActorSystem system, Senses senses, Squads squads, Combat combat)
    {
        _world = world;
        _system = system;
        _senses = senses;
        _squads = squads;
        _combat = combat;
    }

    private TagBlock<FiringPosition> FindPositions(in ActorData actor) =>
        _world.Level.Encounters[actor.Encounter - 1].Source.FiringPositions;

    /// <summary>True if an actor's squad gives it firing positions for something.</summary>
    internal bool Has(in ActorData actor, PositionUse use) =>
        actor.Encounter != 0 && _squads.FindGroups(actor, use) != PositionGroups.None && FindPositions(actor).Count > 0;

    // ---- Being hurt ----

    /// <summary>Keeps track of how much an actor has been hurt lately. Call once per tick.</summary>
    /// <returns>How much of its health and shield it lost since the last tick, from 0 to 1.</returns>
    internal float Feel(ref ActorData actor, in BipedData biped)
    {
        (float health, float shield) = _world.Bipeds.FindVitality(biped.Object);
        float now = Math.Clamp((biped.Health + biped.Shield) / (health + shield), 0, 1);
        float lost = Math.Max(actor.Vitality - now, 0);
        actor.RecentDamage += lost;
        actor.RecentDamage -= actor.RecentDamage * Recovery;
        actor.Vitality = now;
        return lost;
    }

    /// <summary>How full an actor's shield is, from 0 to 1. Null if it has none.</summary>
    private float? FindShield(in BipedData biped)
    {
        float most = _world.Bipeds.FindVitality(biped.Object).Shield;
        return most > 0 ? biped.Shield / most : null;
    }

    /// <summary>True if an actor is well enough to go looking for someone.</summary>
    internal bool CanPursue(in BipedData biped, ActorTag tag) => FindShield(biped) is not float shield || shield >= tag.PursueShieldFraction;

    // ---- During a fight ----

    /// <summary>
    /// Keeps an actor at a firing position that suits the fight, picking another when
    /// its time there is up. Returns true while it is on its way to one.
    /// </summary>
    /// <param name="enemy">Where it thinks the middle of its enemy is.</param>
    internal bool Reposition(
        ref ActorData actor, in BipedData biped, BipedTag body, ActorVariantTag variant, ActorTag tag, Vector3 feet, Vector3 enemy)
    {
        if (!Has(actor, PositionUse.Fight))
        {
            return false;
        }

        TagBlock<FiringPosition> positions = FindPositions(actor);
        bool isWalking = _world.Navigation.Get(biped.Object).State == WalkState.Walking;
        if (actor.Position == 0 && _world.Tick < actor.PositionEnd)
        {
            // There was nowhere to go a moment ago.
            return isWalking;
        }

        // One it went to for another reason, such as to look from, may be no place to fight from.
        PositionGroups groups = _squads.FindGroups(actor, PositionUse.Fight);
        if (actor.Position != 0 && actor.Position <= positions.Count
            && ((int)groups & 1 << (int)positions[actor.Position - 1].GroupIndex) == 0)
        {
            (actor.Position, actor.PositionEnd) = (0, 0);
            _world.Navigation.Halt(biped.Object);
            isWalking = false;
        }

        if (actor.Position != 0 && actor.Position <= positions.Count)
        {
            if (isWalking)
            {
                return true;
            }

            if (actor.PositionEnd == 0)
            {
                // It has arrived, or got as near as it can.
                actor.PositionEnd = _world.Tick + _system.Pick(tag.CombatPositionTime);
            }

            if (_world.Tick < actor.PositionEnd)
            {
                // Something may have moved it, such as running from a grenade.
                Vector3 place = _world.At(positions[actor.Position - 1]);
                return Vector3.Distance(feet, place) > Reach * 2 && Go(ref actor, biped, feet, place);
            }
        }

        if (!_system.TakeTurn())
        {
            return isWalking;
        }

        int best = FindBest(actor, biped, body, variant, tag, feet, PositionUse.Fight, enemy, wantsCover: false, 0.3f);
        if (best < 0)
        {
            actor.PositionEnd = _world.Tick + EngineInfo.ToTicks(SecondsToRetry);
            return isWalking;
        }

        Claim(ref actor, positions, best);
        if (Go(ref actor, biped, feet, _world.At(positions[best])))
        {
            return true;
        }

        actor.PositionEnd = _world.Tick + _system.Pick(tag.CombatPositionTime);
        return false;
    }

    /// <summary>
    /// Sends an actor to a firing position to look for its enemy from. Returns false
    /// if its squad has none for that, or none is free.
    /// </summary>
    internal bool TrySearch(
        ref ActorData actor, in BipedData biped, BipedTag body, ActorVariantTag variant, ActorTag tag, Vector3 feet, Vector3 enemy)
    {
        if (!Has(actor, PositionUse.Search) || !_system.TakeTurn())
        {
            return false;
        }

        int best = FindBest(actor, biped, body, variant, tag, feet, PositionUse.Search, enemy, wantsCover: false, 0.3f);
        if (best < 0)
        {
            return false;
        }

        TagBlock<FiringPosition> positions = FindPositions(actor);
        Claim(ref actor, positions, best);
        return _world.Navigation.Walk(biped.Object, _world.At(positions[best]));
    }

    /// <summary>
    /// Sends an actor that is running away to a firing position further from what it
    /// fears. Returns false if its squad has none, or none will do.
    /// </summary>
    internal bool TryFlee(
        ref ActorData actor, in BipedData biped, BipedTag body, ActorVariantTag variant, ActorTag tag, Vector3 feet, Vector3 from)
    {
        if (!Has(actor, PositionUse.Flee) || !_system.TakeTurn())
        {
            return false;
        }

        int best = FindBest(actor, biped, body, variant, tag, feet, PositionUse.Flee, from, wantsCover: false, 1);
        if (best < 0)
        {
            return false;
        }

        TagBlock<FiringPosition> positions = FindPositions(actor);
        Claim(ref actor, positions, best);
        return _world.Navigation.Walk(biped.Object, _world.At(positions[best]));
    }

    /// <summary>
    /// Sends an actor that is in trouble to a firing position its enemy cannot see,
    /// keeps it there for a while, and lets it out again. Returns true while it is
    /// taking cover, which is then all it does.
    /// </summary>
    internal bool TakeCover(
        ref ActorData actor, ref BipedData biped, BipedTag body, ActorVariantTag variant, ActorTag tag,
        Vector3 feet, Vector3 eye, in Prop prop)
    {
        float? shield = FindShield(biped);
        bool isInTrouble = (shield is float left && left < tag.HideShieldFraction)
            || (tag.CoverDamageThreshold > 0 && actor.RecentDamage >= tag.CoverDamageThreshold);
        if (actor.Action == ActorAction.Cover)
        {
            if (_world.Navigation.Get(biped.Object).State == WalkState.Walking)
            {
                // It can shoot over its shoulder on the way.
                if (prop.IsVisible != 0)
                {
                    _combat.Attack(ref actor, ref biped, body, variant, tag, eye, prop, isMoving: true, isBlind: false);
                }

                return true;
            }

            if (actor.CoverEnd == 0)
            {
                // It has just got there, and may still be seen for a moment while it settles in.
                actor.CoverEnd = _world.Tick + _system.Pick(tag.HideBehindCoverTime);
                actor.PositionEnd = _world.Tick + EngineInfo.ToTicks(SecondsToSettle);
                if ((tag.Flags & ActorFlags.KnockToMakeCover) != 0 && StandCrateUp(biped, body, feet, _world.At(prop.Position)))
                {
                    // What it came to was a crate to stand on its edge, and it has. It gets a moment more to step in behind it.
                    actor.PositionEnd += EngineInfo.ToTicks(SecondsToSettle);
                    return true;
                }
            }

            if (prop.IsVisible != 0 && _world.Tick < actor.PositionEnd)
            {
                _combat.Attack(ref actor, ref biped, body, variant, tag, eye, prop, isMoving: false, isBlind: false);
                return true;
            }

            // If they can still see it after that, hiding has failed. Otherwise it waits out its time, and for its shield.
            bool isWaiting = _world.Tick < actor.CoverEnd || (shield is float now && now < tag.AttackShieldFraction);
            if (prop.IsVisible == 0 && !isWaiting && _world.State.Random.NextUnit() >= tag.EmergeFromCoverChance)
            {
                actor.CoverEnd = _world.Tick + _system.Pick(tag.HideBehindCoverTime);
                isWaiting = true;
            }

            if (prop.IsVisible == 0 && isWaiting)
            {
                ActorSystem.Face(ref biped, body, eye, _world.At(prop.Position));
                return true;
            }

            // Out it comes. It picks somewhere to fight from straight away, unless it fights from behind the
            // crate it hid at, which it then does for as long as it would stay at a firing position.
            bool stays = (tag.Flags & ActorFlags.CoverPeek) != 0 && actor.Position == 0 && TryFindCoverAt(feet, body, out _, out _, out _);
            // While it fights from there, the timer for hiding holds when it came out, which its ups and downs are counted from.
            (actor.Action, actor.CoverEnd, actor.PositionEnd) = stays
                ? (ActorAction.Fight, _world.Tick, _world.Tick + _system.Pick(tag.CombatPositionTime))
                : (ActorAction.Wait, 0, _world.Tick);
            _system.Speech.Say(biped.Object, DialogueSlot.HidingFinished);
            return false;
        }

        if (!isInTrouble)
        {
            actor.HasDecidedOnCover = 0;
            return false;
        }

        if (actor.HasDecidedOnCover != 0 || _world.Tick < actor.SurpriseEnd || !Has(actor, PositionUse.Fight) || !_system.TakeTurn())
        {
            return false;
        }

        // It makes up its mind once each time it gets into trouble, so brave ones stay brave.
        actor.HasDecidedOnCover = 1;
        if (_world.State.Random.NextUnit() >= tag.DiveIntoCoverChance)
        {
            return false;
        }

        int best = FindBest(actor, biped, body, variant, tag, feet, PositionUse.Fight, _world.At(prop.Position), wantsCover: true, 0);
        TagBlock<FiringPosition> positions = FindPositions(actor);

        // A crate that is marked for hiding behind will do as well as a firing position, if it is nearer.
        float toBest = best < 0 ? float.MaxValue : Vector3.Distance(feet, _world.At(positions[best]));
        if (!body.Flies && FindCrateCover(biped, body, tag, feet, _world.At(prop.Position), toBest, out Vector3 behind))
        {
            if (actor.Position != 0 && actor.Position <= positions.Count)
            {
                actor.OldPosition = _world.Keep(_world.At(positions[actor.Position - 1]));
            }

            (actor.Position, actor.Action, actor.CoverEnd) = (0, ActorAction.Cover, 0);
            _system.Speech.Say(biped.Object, DialogueSlot.Cover);
            Go(ref actor, biped, feet, behind);
            _combat.Dive(biped, behind, (tag.Flags & ActorFlags.DiveOffLedges) != 0);
            return true;
        }

        if (best < 0 && (tag.Flags & ActorFlags.KnockToMakeCover) != 0 && !body.Flies
            && FindCrateToStandUp(biped, body, tag, feet, _world.At(prop.Position), out Vector3 beside))
        {
            // Nowhere to hide, but there is something to make somewhere out of. It goes to it as it would to cover.
            (actor.Position, actor.Action, actor.CoverEnd) = (0, ActorAction.Cover, 0);
            _system.Speech.Say(biped.Object, DialogueSlot.Cover);
            Go(ref actor, biped, feet, beside);
            return true;
        }

        if (best < 0)
        {
            return false;
        }

        Claim(ref actor, positions, best);
        (actor.Action, actor.CoverEnd) = (ActorAction.Cover, 0);
        _system.Speech.Say(biped.Object, DialogueSlot.Cover);
        Go(ref actor, biped, feet, _world.At(positions[best]));
        _combat.Dive(biped, _world.At(positions[best]), (tag.Flags & ActorFlags.DiveOffLedges) != 0);
        return true;
    }

    // ---- Making somewhere to hide ----

    /// <summary>Someone will not try to stand up a crate more than this many times their own weight.</summary>
    private const float MostCrateWeight = 3;

    /// <summary>
    /// Works out how a crate that lies flat could be stood up on its long edge to hide
    /// behind, and where someone stands to do it: beside its long side, on the side
    /// away from their enemy. Only a crate whose model marks its top or its underside
    /// as a place to hide can be, since those are the sides that end up facing them.
    /// </summary>
    /// <param name="spot">Where they stand.</param>
    /// <param name="pose">Where the crate's middle goes, and how it is turned, once it is up.</param>
    private bool TryPlanStandingUp(
        DatumHandle handle, in ObjectData crate, BipedTag body, Vector3 enemy, out Vector3 spot, out (Vector3 Position, Quaternion Rotation) pose)
    {
        (spot, pose) = (default, default);
        if (_world.Objects.GetDefinition(handle) is not CrateTag tag || tag.AiSize == AiSize.Immobile || tag.Mass > body.Mass * MostCrateWeight
            || Vector3.Transform(Vector3.UnitY, crate.Rotation).Y < 0.95f
            || _world.Navigation.FindCrateHints(tag) is not { Cover.Length: > 0 } hints)
        {
            return false;
        }

        bool isMarked = false;
        foreach (NavigationSystem.CoverHint hint in hints.Cover)
        {
            isMarked |= MathF.Abs(hint.Outward.Y) > 0.9f;
        }

        // It turns about its long side, so its short side becomes its height.
        bool isLongX = tag.Size.X >= tag.Size.Z;
        float tall = isLongX ? tag.Size.Z : tag.Size.X;
        Vector3 across = Vector3.Transform(isLongX ? Vector3.UnitZ : Vector3.UnitX, crate.Rotation);
        across.Y = 0;
        Vector3 toEnemy = enemy - crate.Position;
        toEnemy.Y = 0;
        if (!isMarked || across.LengthSquared() < 0.25f || toEnemy.LengthSquared() < 0.25f)
        {
            return false;
        }

        across = Vector3.Normalize(across);
        across = Vector3.Dot(across, toEnemy) >= 0 ? across : -across;
        if (Vector3.Dot(across, Vector3.Normalize(toEnemy)) < 0.5f)
        {
            // Stood up, it would be end on to them, and hide nobody.
            return false;
        }

        float bottom = crate.Position.Y - tag.Size.Y / 2;
        spot = new Vector3(crate.Position.X, bottom, crate.Position.Z) - across * (tall / 2 + body.Radius + CoverStandOff);
        pose = (
            new Vector3(crate.Position.X, bottom + tall / 2, crate.Position.Z),
            crate.Rotation * Quaternion.CreateFromAxisAngle(isLongX ? Vector3.UnitX : Vector3.UnitZ, MathF.PI / 2));
        return true;
    }

    /// <summary>
    /// Finds the nearest crate that an actor with nowhere to hide could stand up on
    /// its edge and hide behind, as Halo 2's design has actors knock things over to
    /// create cover. Where it has to stand to do that must be ground, with no friend
    /// there or headed there.
    /// </summary>
    private bool FindCrateToStandUp(in BipedData biped, BipedTag body, ActorTag tag, Vector3 feet, Vector3 enemy, out Vector3 place)
    {
        place = default;
        float nearest = tag.MaxSeekCoverDistance;
        foreach (DatumHandle handle in _world.Objects)
        {
            ObjectData crate = _world.Objects.Get(handle);
            if (crate.Type == ObjectType.Crate && Vector3.Distance(crate.Position, feet) <= nearest + CrateReach
                && TryPlanStandingUp(handle, crate, body, enemy, out Vector3 spot, out _)
                && _world.Navigation.TryFindPlace(spot, out Vector3 stand)
                && new Vector2(stand.X - spot.X, stand.Z - spot.Z).Length() <= CoverSlack && Vector3.Distance(feet, stand) < nearest
                && !IsAFriendNear(biped, stand, tag.FriendAvoidDist))
            {
                (place, nearest) = (stand, Vector3.Distance(feet, stand));
            }
        }

        return nearest < tag.MaxSeekCoverDistance;
    }

    /// <summary>
    /// Stands up the crate an actor has come to, if it is beside one it could: the
    /// crate is put on its long edge, where it lay, between the actor and its enemy.
    /// The crate is set there, not shoved: a shove does not land a slab on its edge.
    /// That is ours. Halo's would be a clip. Then it steps in behind the crate.
    /// </summary>
    /// <returns>True if a crate was stood up.</returns>
    private bool StandCrateUp(in BipedData biped, BipedTag body, Vector3 feet, Vector3 enemy)
    {
        foreach (DatumHandle handle in _world.Objects)
        {
            ObjectData crate = _world.Objects.Get(handle);
            if (crate.Type == ObjectType.Crate && Vector3.Distance(crate.Position, feet) <= CrateReach
                && TryPlanStandingUp(handle, crate, body, enemy, out Vector3 spot, out (Vector3 Position, Quaternion Rotation) pose)
                && new Vector2(spot.X - feet.X, spot.Z - feet.Z).Length() <= AtCover)
            {
                _world.Objects.SetTransform(handle, pose.Position, pose.Rotation);
                _world.Physics.SetVelocity(handle, Vector3.Zero, Vector3.Zero);
                _world.Bipeds.PlayOver(biped.Object, AnimationAction.Knock);

                // The nearest place to hide at it, now that it is up.
                crate = _world.Objects.Get(handle);
                (Vector3 place, float nearest) = (default, float.MaxValue);
                foreach (NavigationSystem.CoverHint hint in _world.Navigation.FindCrateHints(_world.Objects.GetDefinition(handle))!.Cover)
                {
                    if (TryFindCoverSpot(crate, hint, body, out Vector3 hide) && Vector3.Distance(hide, feet) < nearest
                        && _world.Navigation.TryFindPlace(hide, out Vector3 stand))
                    {
                        (place, nearest) = (stand, Vector3.Distance(hide, feet));
                    }
                }

                if (nearest < float.MaxValue && _world.Navigation.Walk(biped.Object, place))
                {
                    _world.Navigation.SetKeepsFacing(biped.Object, true);
                }

                return true;
            }
        }

        return false;
    }

    // ---- Hiding behind crates ----

    /// <summary>How far out from a crate's side someone stands to hide behind it, besides half their own width.</summary>
    private const float CoverStandOff = 0.15f;

    /// <summary>How near the place to stand at a crate someone has to be to count as hiding there.</summary>
    private const float AtCover = 0.8f;

    /// <summary>How far off the place to stand the nearest ground may be, and still be the place.</summary>
    private const float CoverSlack = 0.4f;

    /// <summary>
    /// Where someone stands to use one of a crate's cover markers: out from the side
    /// it is on, by half their width and a little. False if the crate is lying so
    /// that the marker points at the sky or the ground.
    /// </summary>
    private static bool TryFindCoverSpot(in ObjectData crate, in NavigationSystem.CoverHint hint, BipedTag body, out Vector3 spot) =>
        TryFindCoverSpot(crate, hint, body, out spot, out _);

    /// <param name="peek">For a corner: where they step out to, past the end of the crate's side, to see round it. For a bunker, the spot itself.</param>
    private static bool TryFindCoverSpot(in ObjectData crate, in NavigationSystem.CoverHint hint, BipedTag body, out Vector3 spot, out Vector3 peek)
    {
        Vector3 outward = Vector3.Transform(hint.Outward, crate.Rotation);
        outward.Y = 0;
        spot = peek = crate.Position + Vector3.Transform(hint.Position, crate.Rotation);
        if (outward.LengthSquared() < 0.25f)
        {
            return false;
        }

        outward = Vector3.Normalize(outward);
        spot += outward * (body.Radius + CoverStandOff);

        // To the left of someone facing the crate, which is looking back along the way out of it.
        var left = new Vector3(-outward.Z, 0, outward.X);
        peek = spot + left * (hint.Side * (PeekStep + body.Radius));
        return true;
    }

    /// <summary>How far past where it hides at a corner someone steps out to see round it, besides half their own width.</summary>
    private const float PeekStep = 0.65f;

    /// <summary>How near where it means to be at a corner counts as there.</summary>
    private const float PeekSlack = 0.3f;

    /// <summary>How long it stays up or out at the least, besides the length of a burst, and how long it stays down or back at the least.</summary>
    private const float SecondsUp = 0.75f;
    private const float SecondsDown = 1;

    /// <summary>
    /// Finds the crate cover that a place is at: where someone hides there, or where
    /// they step out to at a corner. Worked out afresh from where the crates are now.
    /// </summary>
    private bool TryFindCoverAt(Vector3 where, BipedTag body, out Vector3 hide, out Vector3 peek, out bool isBunker)
    {
        foreach (DatumHandle handle in _world.Objects)
        {
            ObjectData crate = _world.Objects.Get(handle);
            if (crate.Type != ObjectType.Crate || Vector3.Distance(crate.Position, where) > CrateReach
                || _world.Navigation.FindCrateHints(_world.Objects.GetDefinition(handle)) is not { Cover.Length: > 0 } hints)
            {
                continue;
            }

            foreach (NavigationSystem.CoverHint hint in hints.Cover)
            {
                if (TryFindCoverSpot(crate, hint, body, out hide, out peek) && MathF.Abs(hide.Y - where.Y) < body.Size.Y
                    && (IsWithin(hide, hint.IsBunker ? AtCover : PeekSlack * 2) || (!hint.IsBunker && IsWithin(peek, PeekSlack * 2))))
                {
                    isBunker = hint.IsBunker;
                    return true;
                }
            }
        }

        (hide, peek, isBunker) = (default, default, false);
        return false;

        bool IsWithin(Vector3 spot, float reach) => new Vector2(spot.X - where.X, spot.Z - where.Z).Length() <= reach;
    }

    /// <summary>How long an actor that fights from behind a crate stays up or out, and how long down or back, by its rank's bursts.</summary>
    private static (int Up, int Down) FindPeekTimes(ActorVariantTag variant) =>
        (EngineInfo.ToTicks(variant.BurstDuration.Max + SecondsUp), EngineInfo.ToTicks(Math.Max(variant.BurstSeparation.Max, SecondsDown)));

    /// <summary>
    /// How long an actor that fights from behind a crate can go without seeing its
    /// enemy and still take it that they are there: once up and down, and a second.
    /// </summary>
    internal static int FindPeekPatience(ActorVariantTag variant)
    {
        (int up, int down) = FindPeekTimes(variant);
        return up + down + EngineInfo.TicksPerSecond;
    }

    /// <summary>
    /// True for an actor that came out of hiding behind a crate and is fighting from
    /// there: it has the habit, its time there is not up, and it stands at the crate's
    /// cover or is on its way between the two places at a corner.
    /// </summary>
    internal bool IsFightingFromCover(in ActorData actor, in BipedData biped, BipedTag body, ActorTag tag) =>
        IsFightingFromCover(actor, biped, body, tag, out _, out _, out _);

    private bool IsFightingFromCover(
        in ActorData actor, in BipedData biped, BipedTag body, ActorTag tag, out Vector3 hide, out Vector3 peek, out bool isBunker)
    {
        (hide, peek, isBunker) = (default, default, false);
        if ((tag.Flags & ActorFlags.CoverPeek) == 0 || actor.Action != ActorAction.Fight || actor.Position != 0
            || biped.IsSeated || biped.IsDead || body.Flies || _world.Tick >= actor.PositionEnd)
        {
            return false;
        }

        ref readonly WalkData walk = ref _world.Navigation.Get(biped.Object);
        Vector3 feet = _world.Objects.Get(biped.Object).Position - new Vector3(0, body.Size.Y / 2, 0);
        return TryFindCoverAt(walk.State == WalkState.Walking ? _world.At(walk.Goal) : feet, body, out hide, out peek, out isBunker);
    }

    /// <summary>
    /// Fights from behind the crate an actor hid at, as Halo 3's "cover peek" lets
    /// one: at a bunker it stands to fire and ducks again, and at a corner it steps out
    /// past the end of the crate and back. Its rank's burst times set the pace, counted
    /// from when it came out of hiding, so it comes up at once. Where it stands says
    /// what it is doing, and it only ever stands up or walks, so no clip is needed.
    /// </summary>
    /// <returns>True if it should be crouched now, false if it should be standing, and null if it is not fighting from behind a crate.</returns>
    internal bool? PeekFromCover(in ActorData actor, in BipedData biped, BipedTag body, ActorVariantTag variant, ActorTag tag)
    {
        if (!IsFightingFromCover(actor, biped, body, tag, out Vector3 hide, out Vector3 peek, out bool isBunker))
        {
            return null;
        }

        bool isWalking = _world.Navigation.Get(biped.Object).State == WalkState.Walking;
        Vector3 feet = _world.Objects.Get(biped.Object).Position - new Vector3(0, body.Size.Y / 2, 0);
        (int up, int down) = FindPeekTimes(variant);
        bool isUp = (_world.Tick - actor.CoverEnd) % (up + down) < up;
        if (isBunker)
        {
            return !isUp && !isWalking && body.CrouchingHeight > 0;
        }

        // Walking stops a little short of where it is sent, so it is sent a little past where it should stop.
        Vector3 wanted = isUp ? peek : hide;
        Vector3 past = Vector3.Normalize(isUp ? peek - hide : hide - peek) * PeekSlack;
        if (!isWalking && new Vector2(wanted.X - feet.X, wanted.Z - feet.Z).Length() > PeekSlack
            && _world.Navigation.TryFindPlace(wanted + past, out Vector3 place) && _world.Navigation.Walk(biped.Object, place))
        {
            _world.Navigation.SetKeepsFacing(biped.Object, true);
        }

        return false;
    }

    /// <summary>
    /// Finds the nearest place behind a crate where an actor's enemy could not see it,
    /// as in Halo 2: the crate's model says where with bunker markers, to crouch at, and
    /// corner markers, to stand at. The place has to be ground it can stand on, out of
    /// danger, with no friend there or headed there. A crate that is knocked away takes
    /// its places with it: nothing is kept.
    /// </summary>
    /// <param name="enemy">Where it thinks the middle of its enemy is.</param>
    /// <param name="within">Only a place nearer than this will do.</param>
    private bool FindCrateCover(
        in BipedData biped, BipedTag body, ActorTag tag, Vector3 feet, Vector3 enemy, float within, out Vector3 place)
    {
        place = default;
        float nearest = Math.Min(within, tag.MaxSeekCoverDistance);
        bool isWatching = false;
        int dangerCount = 0;
        var toHead = new Vector3(0, BipedSystem.EyeOffset(body), 0);
        foreach (DatumHandle handle in _world.Objects)
        {
            ObjectData crate = _world.Objects.Get(handle);
            if (crate.Type != ObjectType.Crate || Vector3.Distance(crate.Position, feet) > nearest + CrateReach
                || _world.Navigation.FindCrateHints(_world.Objects.GetDefinition(handle)) is not { Cover.Length: > 0 } hints)
            {
                continue;
            }

            foreach (NavigationSystem.CoverHint hint in hints.Cover)
            {
                bool crouches = hint.IsBunker && body.CrouchingHeight > 0;
                if (!TryFindCoverSpot(crate, hint, body, out Vector3 spot) || !_world.Navigation.TryFindPlace(spot, out Vector3 stand)
                    || new Vector2(stand.X - spot.X, stand.Z - spot.Z).Length() > CoverSlack || Vector3.Distance(feet, stand) >= nearest)
                {
                    continue;
                }

                if (!isWatching)
                {
                    // Only once there is somewhere worth looking from, since this is the slow part.
                    _senses.WatchPlace(enemy, Vector3.Distance(feet, enemy) + tag.MaxSeekCoverDistance + body.Size.Y + Slack);
                    dangerCount = FindDangers(biped);
                    isWatching = true;
                }

                Vector3 eye = stand + new Vector3(0, crouches ? body.CrouchingEyeHeight : Math.Min(body.EyeHeight, body.Size.Y), 0);
                if (_senses.CanSeePlace(eye, enemy) || _senses.CanSeePlace(eye, enemy + toHead) || IsInDanger(dangerCount, stand)
                    || IsAFriendNear(biped, stand, tag.FriendAvoidDist))
                {
                    continue;
                }

                (place, nearest) = (stand, Vector3.Distance(feet, stand));
            }
        }

        return nearest < Math.Min(within, tag.MaxSeekCoverDistance);
    }

    /// <summary>A crate further off than this, beyond how far someone will go for cover, has no place near enough.</summary>
    private const float CrateReach = 4;

    /// <summary>True if anyone on an actor's side is within a distance of a place, or is walking to somewhere that is.</summary>
    private bool IsAFriendNear(in BipedData biped, Vector3 place, float distance)
    {
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
            if (other.Object == biped.Object || other.IsDead || _world.Actors.Allegiances.AreEnemies(biped.Team, other.Team))
            {
                continue;
            }

            ref readonly WalkData walk = ref _world.Navigation.Get(other.Object);
            Vector3 feet = _world.Objects.Get(other.Object).Position - new Vector3(0, ((BipedTag)_world.Objects.GetDefinition(other.Object)).Size.Y / 2, 0);
            if (Vector3.Distance(feet, place) < distance || (walk.State == WalkState.Walking && Vector3.Distance(_world.At(walk.Goal), place) < distance))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True if an actor that is taking cover has got to a bunker marker on a crate,
    /// which is a place to crouch. Worked out afresh each time, so one whose crate has
    /// been knocked away stands up.
    /// </summary>
    internal bool IsHidingAtBunker(in ActorData actor, in BipedData biped, BipedTag body)
    {
        if (actor.Action != ActorAction.Cover || biped.IsSeated || biped.IsDead || body.CrouchingHeight <= 0
            || _world.Navigation.Get(biped.Object).State == WalkState.Walking)
        {
            return false;
        }

        Vector3 feet = _world.Objects.Get(biped.Object).Position - new Vector3(0, body.Size.Y / 2, 0);
        foreach (DatumHandle handle in _world.Objects)
        {
            ObjectData crate = _world.Objects.Get(handle);
            if (crate.Type != ObjectType.Crate || Vector3.Distance(crate.Position, feet) > CrateReach
                || _world.Navigation.FindCrateHints(_world.Objects.GetDefinition(handle)) is not { Cover.Length: > 0 } hints)
            {
                continue;
            }

            foreach (NavigationSystem.CoverHint hint in hints.Cover)
            {
                if (hint.IsBunker && TryFindCoverSpot(crate, hint, body, out Vector3 spot)
                    && new Vector2(spot.X - feet.X, spot.Z - feet.Z).Length() <= AtCover && MathF.Abs(spot.Y - feet.Y) < body.Size.Y)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // ---- Nobody to fight ----

    /// <summary>
    /// Sends an actor whose state is one of the guarding ones, or searching, to a
    /// firing position. Returns true if it set off.
    /// </summary>
    internal bool Guard(ref ActorData actor, in BipedData biped, ActorTag tag, Vector3 feet)
    {
        PositionUse use = actor.State switch
        {
            SquadState.Searching => PositionUse.Search,
            SquadState.Fleeing => PositionUse.Flee,
            _ => PositionUse.Guard,
        };
        if (!Has(actor, use) || _world.Tick < actor.MoveEnd)
        {
            return false;
        }

        // One that only guards stays at the first place it picks.
        TagBlock<FiringPosition> positions = FindPositions(actor);
        bool hasOne = actor.Position != 0 && actor.Position <= positions.Count;
        if ((actor.State == SquadState.Guarding && hasOne) || !_system.TakeTurn())
        {
            return false;
        }

        var body = (BipedTag)_world.Objects.GetDefinition(biped.Object);
        (ActorVariantTag variant, _) = _system.GetTags(actor);
        int best = FindBest(
            actor, biped, body, variant, tag, feet, use, enemy: null, wantsCover: false, actor.State == SquadState.Guarding ? 0 : 2);
        if (best < 0)
        {
            actor.MoveEnd = _world.Tick + EngineInfo.ToTicks(SecondsToRetry);
            return false;
        }

        Claim(ref actor, positions, best);

        // It faces whichever way it arrives.
        (actor.Post, actor.IsNewPost) = (_world.Keep(_world.At(positions[best])), 1);
        if (Vector3.Distance(feet, _world.At(actor.Post)) <= Reach)
        {
            actor.MoveEnd = _world.Tick + PickStay(actor, tag);
            return false;
        }

        actor.Action = ActorAction.Return;
        _world.Navigation.Walk(biped.Object, _world.At(actor.Post));
        return true;
    }

    /// <summary>How long an actor in a guarding or searching state stays at each position.</summary>
    internal int PickStay(in ActorData actor, ActorTag tag) => actor.State switch
    {
        SquadState.Searching => _system.Pick(tag.PursuitPositionTime),

        // One that is fleeing never stops.
        SquadState.Fleeing => 1,
        _ => _system.Pick(tag.GuardPositionTime),
    };

    // ---- Picking one ----

    private void Claim(ref ActorData actor, TagBlock<FiringPosition> positions, int position)
    {
        if (actor.Position != 0 && actor.Position <= positions.Count)
        {
            actor.OldPosition = _world.Keep(_world.At(positions[actor.Position - 1]));
        }

        (actor.Position, actor.PositionEnd) = (position + 1, 0);
    }

    /// <summary>Walks an actor to its firing position, still facing its enemy. Returns false if it is there, or cannot go.</summary>
    private bool Go(ref ActorData actor, in BipedData biped, Vector3 feet, Vector3 place)
    {
        if (Vector3.Distance(feet, place) <= Reach || !_world.Navigation.Walk(biped.Object, place))
        {
            return false;
        }

        _world.Navigation.SetKeepsFacing(biped.Object, true);
        actor.PositionEnd = 0;
        return true;
    }

    /// <summary>
    /// For editors: how much an actor likes each firing position of its encounter
    /// right now. The best has the highest number, and one it may not use has none.
    /// Changes nothing.
    /// </summary>
    /// <returns>How many positions there are, or 0 if the actor has no use for any.</returns>
    internal int Score(in ActorData actor, in BipedData biped, Vector3 feet, Vector3? enemy, Span<float> scores)
    {
        PositionUse use = actor.Action == ActorAction.Flee || (enemy is null && actor.State == SquadState.Fleeing) ? PositionUse.Flee
            : enemy is null ? actor.State == SquadState.Searching ? PositionUse.Search : PositionUse.Guard
            : actor.Action == ActorAction.Search ? PositionUse.Search : PositionUse.Fight;
        if (!Has(actor, use))
        {
            return 0;
        }

        var body = (BipedTag)_world.Objects.GetDefinition(biped.Object);
        (ActorVariantTag variant, ActorTag tag) = _system.GetTags(actor);
        FindBest(actor, biped, body, variant, tag, feet, use, enemy, actor.Action == ActorAction.Cover, 0);
        int count = Math.Min(FindPositions(actor).Count, scores.Length);
        _scores.AsSpan(0, count).CopyTo(scores);
        return count;
    }

    /// <summary>
    /// Scores every firing position an actor may use, and returns the best, or -1 if
    /// none will do. What counts, as documented for Halo: a clear line of sight to
    /// where it thinks its enemy is, being at the distance it likes to fight from,
    /// cover nearby, room between it and its friends, not standing where it just
    /// was, and staying away from grenades.
    /// </summary>
    /// <param name="enemy">Where it thinks the middle of its enemy is, or null if it has none.</param>
    /// <param name="wantsCover">True to look for the nearest position that the enemy cannot see.</param>
    /// <param name="chance">How much luck there is in it. 0 always gives the same answer, and uses no random numbers.</param>
    private int FindBest(
        in ActorData actor, in BipedData biped, BipedTag body, ActorVariantTag variant, ActorTag tag, Vector3 feet,
        PositionUse use, Vector3? enemy, bool wantsCover, float chance)
    {
        TagBlock<FiringPosition> positions = FindPositions(actor);
        PositionGroups groups = _squads.FindGroups(actor, use);
        int encounter = actor.Encounter - 1;
        int count = positions.Count;
        CheckLevel();
        Span<float> scores = _scores.AsSpan(0, count);
        Span<bool> isHidden = _isHidden.AsSpan(0, count);
        Span<bool> isTaken = _isTaken.AsSpan(0, count);
        isHidden.Clear();
        isTaken.Clear();

        // First, which may be used at all, and which of those the enemy could see. Someone standing in a vehicle
        // that carries people uses the ones that ride in it and no others, and nobody else uses those: there is
        // no walking between a ship and the ground.
        int aboard = biped.IsSeated ? -1 : FindShip(feet);
        float furthest = 0;
        for (int i = 0; i < count; i++)
        {
            bool isUsable = ((int)groups & 1 << (int)positions[i].GroupIndex) != 0
                && _isStandable[encounter * GameState.MaxFiringPositions + i]
                && _ships[encounter * GameState.MaxFiringPositions + i] == aboard;
            scores[i] = isUsable ? 0 : float.NaN;
            if (isUsable && enemy is Vector3 place)
            {
                furthest = Math.Max(furthest, Vector3.Distance(_world.At(positions[i]), place));
            }
        }

        var up = new Vector3(0, body.Size.Y / 2, 0);
        var toEye = new Vector3(0, BipedSystem.EyeOffset(body), 0);
        if (enemy is Vector3 middle)
        {
            _senses.WatchPlace(middle, furthest + body.Size.Y + Slack);
            for (int i = 0; i < count; i++)
            {
                if (!float.IsNaN(scores[i]))
                {
                    // Standing there, could it see their middle or their head?
                    Vector3 eye = _world.At(positions[i]) + up + toEye;
                    isHidden[i] = !_senses.CanSeePlace(eye, middle) && !_senses.CanSeePlace(eye, middle + toEye);
                }
            }
        }

        // Then, who is in the way.
        int friendCount = 0;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
            if (other.Object == biped.Object || other.IsDead || _world.Actors.Allegiances.AreEnemies(biped.Team, other.Team))
            {
                continue;
            }

            _friends[friendCount++] = _world.Objects.Get(other.Object).Position - up;
            ref readonly ActorData friend = ref _world.State.Actors.Items[details.Index];
            if (friend.IsActive && friend.Encounter == actor.Encounter && friend.Position != 0 && friend.Position <= count)
            {
                // Where a friend is headed is as good as taken, and counts as where it is.
                isTaken[friend.Position - 1] = true;
                _friends[friendCount++] = _world.At(positions[friend.Position - 1]);
            }
        }

        // Which of the ones it may use are hidden, to save looking through all of them for each one.
        int coverCount = 0;
        for (int i = 0; i < count; i++)
        {
            if (isHidden[i])
            {
                _cover[coverCount++] = i;
            }
        }

        int dangerCount = FindDangers(biped);
        bool isLeaving = actor.Position != 0 && actor.Position <= count;
        Vector3 leaving = isLeaving ? _world.At(positions[actor.Position - 1]) : default;
        int best = -1;
        for (int i = 0; i < count; i++)
        {
            Vector3 place = _world.At(positions[i]);
            // A flyer goes straight to where it is going, so it wants only the ones it has a clear way to.
            if (float.IsNaN(scores[i]) || isTaken[i] || IsNear(_friends.AsSpan(0, friendCount), place, tag.FriendAvoidDist)
                || IsInDanger(dangerCount, place)
                || (body.Flies && !biped.IsSeated && Vector3.Distance(feet, place) > Reach && !_world.Navigation.CanFlyTo(
                    biped.Object, place, _world.Level.Encounters[encounter].Source.FindFlightEntry(positions[i].GroupIndex))))
            {
                scores[i] = float.NaN;
                continue;
            }

            float walk = Vector3.Distance(feet, place);
            if (wantsCover)
            {
                // The nearest place they cannot see, however good or bad it is otherwise.
                bool isCover = isHidden[i] && walk <= tag.MaxSeekCoverDistance && enemy is Vector3 seenFrom
                    && IsHiddenAround(place + up + toEye, seenFrom, toEye);
                scores[i] = isCover ? -walk : float.NaN;
            }
            else if (isLeaving && Vector3.Distance(place, leaving) < tag.OldPositionAvoidDist)
            {
                scores[i] = float.NaN;
            }
            else
            {
                scores[i] = Rate(variant, use, enemy, positions, i, isHidden[i], _cover.AsSpan(0, coverCount)) - walk / 30
                    + (chance > 0 ? chance * _world.State.Random.NextUnit() : 0);
            }

            if (!float.IsNaN(scores[i]) && (best < 0 || scores[i] > scores[best]))
            {
                best = i;
            }
        }

        // Someone too big for the level's walkable area may have no way to the place it likes best, so the way
        // is found before it is chosen, and the next best tried. Finding a way is slow, so only a few are tried.
        // For anyone the walkable area was made to fit, asking costs nothing and the answer is yes.
        for (int tries = 1; best >= 0 && !body.Flies && !_world.Navigation.CanWalkTo(biped.Object, _world.At(positions[best])); tries++)
        {
            scores[best] = float.NaN;
            best = -1;
            for (int i = 0; i < count && tries < WaysTried; i++)
            {
                if (!float.IsNaN(scores[i]) && (best < 0 || scores[i] > scores[best]))
                {
                    best = i;
                }
            }
        }

        return best;
    }

    /// <summary>How many firing positions someone too big for the walkable area finds the way to, best first, before settling for none.</summary>
    private const int WaysTried = 3;

    /// <summary>How good a firing position is in itself, before the walk there is counted.</summary>
    /// <param name="cover">The positions it may use that its enemy cannot see.</param>
    private float Rate(
        ActorVariantTag variant, PositionUse use, Vector3? enemy, TagBlock<FiringPosition> positions, int position,
        bool isHidden, ReadOnlySpan<int> cover)
    {
        if (enemy is not Vector3 middle)
        {
            return 0;
        }

        Vector3 place = _world.At(positions[position]);
        float distance = Vector3.Distance(place, middle);
        if (use == PositionUse.Search)
        {
            // Near where they were, and able to see it.
            return (isHidden ? 0 : 1) - distance / 10;
        }

        if (use == PositionUse.Flee)
        {
            // Far from them, and better still out of their sight.
            return (isHidden ? 1 : 0) + distance / 10;
        }

        TagBounds range = variant.DesiredCombatRange;
        float outside = Math.Max(Math.Max(range.Min - distance, distance - range.Max), 0);
        float score = (isHidden ? 0 : 2) + Math.Max(1 - outside / 5, -1);
        foreach (int other in cover)
        {
            // Somewhere to duck back to makes a place better.
            if (other != position && Vector3.DistanceSquared(_world.At(positions[other]), place) <= CoverNearby * CoverNearby)
            {
                return score + 0.5f;
            }
        }

        return score;
    }

    /// <summary>True if someone standing a little to any side of a place still could not see, or be seen from, another.</summary>
    private bool IsHiddenAround(Vector3 eye, Vector3 middle, Vector3 toEye)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector3 aside = eye + new Vector3(i == 0 ? Slack : i == 1 ? -Slack : 0, 0, i == 2 ? Slack : i == 3 ? -Slack : 0);
            if (_senses.CanSeePlace(aside, middle) || _senses.CanSeePlace(aside, middle + toEye))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsNear(Span<Vector3> places, Vector3 place, float distance)
    {
        foreach (Vector3 other in places)
        {
            if (Vector3.DistanceSquared(other, place) < distance * distance)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lists the grenades that are lying about, other than one this actor has just thrown.</summary>
    private int FindDangers(in BipedData biped)
    {
        int count = 0;
        foreach (DatumHandle details in _world.State.Projectiles)
        {
            ref readonly ProjectileData projectile = ref _world.State.Projectiles.Get(details);
            float radius = ((ProjectileTag)_world.Objects.GetDefinition(projectile.Object)).DangerRadius;
            bool isOwn = projectile.Owner == biped.Object && projectile.HasBounced == 0;
            if (radius > 0 && !isOwn && count < _dangers.Length)
            {
                _dangers[count++] = (_world.Objects.Get(projectile.Object).Position, radius);
            }
        }

        return count;
    }

    private bool IsInDanger(int dangerCount, Vector3 place)
    {
        for (int i = 0; i < dangerCount; i++)
        {
            if (Vector3.Distance(_dangers[i].Place, place) < _dangers[i].Radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The vehicle that carries people which someone is standing in, as one of the
    /// level's placements. -1 for someone on the ground, and -2 in one the level did not
    /// place, which no firing position can ride in.
    /// </summary>
    private int FindShip(Vector3 feet)
    {
        DatumHandle ship = _world.Level.HasShips ? Frames.FindShip(_world, feet) : DatumHandle.None;
        return ship.IsNone ? -1 : _world.Objects.Get(ship).Placement is >= 0 and int placement ? placement : -2;
    }

    /// <summary>Finds out again which firing positions can be stood at, if the level or its navmesh has changed.</summary>
    private void CheckLevel()
    {
        Level level = _world.Level;
        if (level == _checkedLevel && _world.Navigation.Mesh == _checkedMesh)
        {
            return;
        }

        (_checkedLevel, _checkedMesh) = (level, _world.Navigation.Mesh);
        for (int i = 0; i < level.Encounters.Length; i++)
        {
            TagBlock<FiringPosition> positions = level.Encounters[i].Source.FiringPositions;
            for (int j = 0; j < positions.Count; j++)
            {
                // As in Halo, an encounter marked for 3D firing positions has them where they were put, in the air or
                // not. One that rides in a vehicle is on its floor, wherever that is.
                int ship = level.FindShip(positions[j]);
                _ships[i * GameState.MaxFiringPositions + j] = ship;
                _isStandable[i * GameState.MaxFiringPositions + j] =
                    ship >= 0 || (level.Encounters[i].Source.Flags & EncounterFlags.ThreeDFiringPositions) != 0
                    || (_world.Navigation.TryFindPlace(_world.At(positions[j]), out Vector3 found)
                        && Vector3.Distance(found, _world.At(positions[j])) <= Reach);
            }
        }
    }
}
