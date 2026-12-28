using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Navigation;

/// <summary>
/// Walks bipeds to places. It works their controls just as a player would, so they
/// can do nothing that a player could not.
/// </summary>
public sealed partial class NavigationSystem
{
    /// <summary>How near counts as being there.</summary>
    private const float CloseEnough = 0.3f;

    /// <summary>Close enough if something else is already standing there.</summary>
    private const float CloseEnoughIfBlocked = 1.5f;

    private const float SecondsBetweenSearches = 1;
    private const float SecondsToGiveUp = 8;
    private const float SecondsBetweenChecks = 0.5f;

    /// <summary>Having this much further to go, such as after falling off something, earns it a fresh start a few times.</summary>
    private const float Setback = 5;
    private const int MaxSetbacks = 3;

    /// <summary>Once searches have looked at this many pieces in one tick, the rest wait for the next.</summary>
    private const int SearchLimit = 4096;

    /// <summary>How far ahead it looks for things in its way, in seconds and in meters.</summary>
    private const float LookAhead = 1.2f;
    private const float LookAround = 4;

    /// <summary>How much wider than itself a shut door counts as when planning, which is more than anyone's radius.</summary>
    private const float BlockMargin = 0.5f;

    private const float Tick = EngineInfo.SecondsPerTick;

    /// <summary>How long anyone spends on taking one lift, waiting included, before giving up.</summary>
    private const float SecondsToRide = 45;

    /// <summary>How near the middle of a lift someone gets before sending it.</summary>
    private const float AboardWithin = 0.6f;

    /// <summary>How far someone will go from a lift to press its switch. Beyond that, the lift is sent for without one.</summary>
    internal const float SwitchSearch = 5;

    /// <summary>How far in from a lift's edge someone stands to reach a switch beside it.</summary>
    private const float DeckEdge = 0.45f;

    /// <summary>How long someone who has used a switch waits for the door to open before thinking again.</summary>
    private const float SecondsToOpen = 10;

    /// <summary>What using a switch costs, in meters of walking: stopping at it and waiting for the door.</summary>
    private const float SwitchCost = 8;

    /// <summary>A way this many times longer than a straight line, and more, makes it worth asking whether a switch would give a shorter one.</summary>
    private const float LongWayRound = 1.5f;

    private readonly World _world;

    // Working space, filled in again every time it is used. None of it is game state.
    private readonly PathCorner[] _found = new PathCorner[WalkCorners.Count];
    private readonly Obstacle[] _obstacles = new Obstacle[GameState.MaxObjects];
    private readonly int[] _near = new int[64];
    private readonly PathBlock[] _blocks = new PathBlock[GameState.MaxDevices + MostKeepOuts];
    private readonly PathBlock[] _otherBlocks = new PathBlock[GameState.MaxDevices];
    private readonly DatumHandle[] _blockOwners = new DatumHandle[GameState.MaxDevices + MostKeepOuts];

    /// <summary>How many of a level's trigger volumes can keep actors out. Any more are not counted.</summary>
    internal const int MostKeepOuts = 16;
    private int _blockCount;
    private readonly DatumHandle[] _doors = new DatumHandle[GameState.MaxDevices];
    private readonly DatumHandle[] _switches = new DatumHandle[GameState.MaxDevices];
    private PathFinder? _finder;
    private System.Collections.Immutable.ImmutableArray<(int Machine, Vector3 Shut, Vector3 Open)> _lifts = [];
    private readonly int[] _closedLifts = new int[GameState.MaxDevices];
    private int _obstacleCount;

    /// <summary>Half the width of whoever the level's navmesh was made to fit. Anyone wider is too big for it.</summary>
    private float _meshRadius;

    /// <summary>The height of whoever it was made to fit. Anyone taller may not fit under everything it leads under.</summary>
    private float _meshHeight;

    /// <summary>
    /// Where each kind of crate in the level can be vaulted, mounted and hoisted onto: the
    /// markers for that on its model. Worked out from the tags when the level is taken up,
    /// and only looked up after.
    /// </summary>
    private readonly Dictionary<Tag, CrateHints> _crateHints = [];

    /// <summary>The markers on a crate's model that say what someone on foot can do there, each measured from the crate's middle.</summary>
    /// <param name="Cover">The places to hide at: Halo 2's bunker and corner markers.</param>
    internal sealed record CrateHints(Vector3[] Vault, Vector3[] Mount, Vector3[] HoistCrouch, Vector3[] HoistStand, CoverHint[] Cover);

    /// <summary>A marker on a crate that says someone can hide behind it there.</summary>
    /// <param name="Position">Where on the crate it is, measured from the crate's middle.</param>
    /// <param name="Outward">The way out of the crate from there, to where they stand.</param>
    /// <param name="Side">0 for a bunker, which is crouched at. For a corner, which is stood at: 1 if the open ground is to the left of someone facing the crate there, and -1 if it is to their right.</param>
    internal readonly record struct CoverHint(Vector3 Position, Vector3 Outward, int Side)
    {
        public bool IsBunker => Side == 0;
    }

    /// <summary>What can be done at a kind of crate, or null if its model has no markers for any of it. Only kinds in the level's crate palette have any.</summary>
    internal CrateHints? FindCrateHints(Tag crate) => _crateHints.GetValueOrDefault(crate);

    internal NavigationSystem(World world) => _world = world;

    /// <summary>The level's navmesh, or null if it has none.</summary>
    public Navmesh? Mesh => _finder?.Navmesh;

    private Span<WalkData> Walks => _world.State.Walks.Items;

    /// <summary>Where a biped is going. Only valid until the next tick.</summary>
    public ref readonly WalkData Get(DatumHandle biped) => ref Find(biped);

    /// <summary>
    /// Sends a biped somewhere. It sets off on the next tick, unless it is an actor
    /// that is busy with an enemy, which goes there afterwards. Returns false,
    /// changing nothing, if nobody can stand near there or the level has no navmesh.
    /// </summary>
    /// <param name="place">A place on the ground.</param>
    public bool WalkTo(DatumHandle biped, Vector3 place)
    {
        // A flyer goes to the place itself, wherever it is. Anyone else goes to the nearest place they can stand,
        // which may be the top of a crate.
        Vector3 goal = place;
        return (Flies(biped) || TryFindGoal(biped, place, out goal)) && (!_world.Actors.TrySend(biped, goal) || Walk(biped, goal));
    }

    private bool Flies(DatumHandle biped) =>
        _world.Objects.Exists(biped) && _world.Objects.GetDefinition(biped) is BipedTag { Flies: true }
        && !_world.Bipeds.Get(biped).IsSeated;

    /// <summary>Stops a biped where it is. Does nothing if it was not walking.</summary>
    public void Stop(DatumHandle biped)
    {
        if (Find(biped).State == WalkState.Walking)
        {
            Halt(biped);
            _world.Actors.MovePost(biped);
        }
    }

    /// <summary>Walks a biped somewhere, whatever it was doing. For whoever decides that, such as its actor.</summary>
    /// <returns>False if nobody can stand near there.</returns>
    internal bool Walk(DatumHandle biped, Vector3 place)
    {
        if (!_world.Bipeds.IsAlive(biped))
        {
            return false;
        }

        ref WalkData walk = ref Find(biped);
        Vector3 goal = place;
        bool flies = Flies(biped);
        if (flies && walk.State == WalkState.Walking && _world.At(walk.Goal) == goal)
        {
            return true;
        }

        // A flyer goes only where it can fly straight to, or get to along a flight hint: the swept test of the design.
        // Someone standing in a vehicle that carries people walks straight to anywhere else in it.
        if (flies ? !CanFlyTo(biped, goal, FindEntry(biped, goal)) : !IsAboardWith(biped, place) && !TryFindGoal(biped, place, out goal))
        {
            return false;
        }

        if (walk.State == WalkState.Walking && _world.At(walk.Goal) == goal)
        {
            // Already on the way. Scripts often ask again and again.
            return true;
        }

        // Nobody can change their mind in the middle of a jump or a ride on a lift, so that part is kept.
        int now = _world.Tick;
        if (walk.Ride == RideStage.Waiting)
        {
            // Someone only waiting for a lift is free to go elsewhere.
            walk.Ride = RideStage.None;
        }

        walk.State = WalkState.Walking;
        walk.Goal = _world.Keep(goal);
        walk.NextSearch = now;
        walk.Remaining = float.MaxValue;
        walk.Setbacks = 0;
        walk.LastProgress = now;
        walk.LastPlace = _world.Keep(_world.Objects.Get(biped).Position);
        walk.NextCheck = now + EngineInfo.ToTicks(SecondsBetweenChecks);
        walk.IsStuck = 0;
        walk.KeepsFacing = 0;
        if (walk.Jump == JumpStage.None && walk.Ride == RideStage.None)
        {
            walk.CornerCount = walk.NextCorner = 0;
        }

        return true;
    }

    /// <summary>True if a place is inside a vehicle that carries people, and a biped is standing in the same one.</summary>
    private bool IsAboardWith(DatumHandle biped, Vector3 place)
    {
        if (!_world.Level.HasShips || _world.Bipeds.Get(biped).IsSeated)
        {
            return false;
        }

        DatumHandle ship = Frames.FindShip(_world, place);
        return !ship.IsNone && Frames.FindShip(_world, _world.Objects.Get(biped).Position) == ship;
    }

    /// <summary>
    /// Walks someone across the floor of the vehicle they are standing in, to a place
    /// that was kept in it. There is no navmesh there: as in a flyer's case they go
    /// straight at it, and what is in the way stops them.
    /// </summary>
    /// <returns>False if that is not where they are and where they are going, so they walk as anyone else does.</returns>
    private bool WalkAboard(ref WalkData walk, ref BipedData biped, BipedTag tag)
    {
        DatumHandle ship = walk.Goal.Frame;
        if (!_world.Level.HasShips || biped.IsSeated || walk.Jump != JumpStage.None || walk.Ride != RideStage.None
            || !_world.Objects.Exists(ship) || _world.Objects.Get(ship).Type is not (ObjectType.Vehicle or ObjectType.DeviceMachine))
        {
            return false;
        }

        Vector3 feet = _world.Objects.Get(biped.Object).Position - new Vector3(0, tag.Size.Y / 2, 0);
        if (Frames.FindShip(_world, feet) != ship)
        {
            return false;
        }

        Vector3 to = Flat(_world.At(walk.Goal) - feet);
        float distance = to.Length();
        if (distance < CloseEnough)
        {
            Finish(ref walk, ref biped, WalkState.Arrived);
            return true;
        }

        CheckProgress(ref walk, feet);
        if (_world.Tick >= walk.LastProgress + EngineInfo.ToTicks(SecondsToGiveUp))
        {
            Finish(ref walk, ref biped, WalkState.GaveUp);
            return true;
        }

        Steer(ref biped, tag, to / distance, tag.RunSpeed * Math.Clamp(distance / 0.8f, 0.25f, 1), walk.KeepsFacing != 0);
        return true;
    }

    /// <summary>Like <see cref="Stop"/>, but an actor still belongs wherever it did before.</summary>
    /// <summary>Where a biped is walking to, or null if it is not walking anywhere.</summary>
    internal Vector3? FindGoal(DatumHandle biped) =>
        _world.Bipeds.IsAlive(biped) && Find(biped) is { State: WalkState.Walking } walk ? _world.At(walk.Goal) : null;

    internal void Halt(DatumHandle biped)
    {
        if (Find(biped).State == WalkState.Walking)
        {
            Finish(ref Find(biped), ref _world.State.Bipeds.Get(_world.Objects.Get(biped).Details), WalkState.None);
        }
    }

    /// <summary>Call when the world switches to a different level, or a new version of the same one.</summary>
    internal void UseLevel()
    {
        FindCrateHints();
        Navmesh? mesh = _world.Level.Scenario.Navmesh.Tag?.Mesh;
        if (mesh == _finder?.Navmesh)
        {
            return;
        }

        _finder = mesh is null ? null : new PathFinder(mesh);
        _lifts = mesh is null ? [] : mesh.FindLifts();
        _meshRadius = mesh is null ? 0 : _world.Level.Scenario.Navmesh.Tag!.Radius;
        _meshHeight = mesh is null ? 0 : _world.Level.Scenario.Navmesh.Tag!.Height;
        foreach (ref WalkData walk in Walks)
        {
            // Paths on the old mesh may lead through something that was not there before.
            walk.NextSearch = _world.Tick;
        }
    }

    internal void Update()
    {
        bool hasLooked = false;
        int visited = 0;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref WalkData walk = ref Walks[details.Index];
            if (walk.State != WalkState.Walking)
            {
                continue;
            }

            if (!hasLooked)
            {
                FindObstacles();
                _blockCount = _world.Devices.ListPathBlocks(_blocks, BlockMargin, _blockOwners);
                _finder?.SetBlocks(_blocks.AsSpan(0, _blockCount));
                hasLooked = true;
            }

            ref BipedData biped = ref _world.State.Bipeds.Get(details);
            biped.Buttons &= ~PlayerButtons.Jump;
            biped.Move = Vector2.Zero;
            if (!biped.IsSeated && _world.Objects.GetDefinition(biped.Object) is BipedTag { Flies: true } flyer)
            {
                // A flyer needs no navmesh: it flies straight at where it is going.
                Fly(ref walk, ref biped, flyer);
                continue;
            }

            if (!walk.Goal.Frame.IsNone && WalkAboard(ref walk, ref biped, (BipedTag)_world.Objects.GetDefinition(biped.Object)))
            {
                continue;
            }

            if (_finder is null)
            {
                Finish(ref walk, ref biped, WalkState.GaveUp);
                continue;
            }

            Walk(_finder, ref walk, ref biped, ref visited);
        }
    }

    /// <summary>Lets a walking biped look some way other than where it is going, or stops that again.</summary>
    internal void SetKeepsFacing(DatumHandle biped, bool keepsFacing) => Find(biped).KeepsFacing = keepsFacing ? 1 : 0;

    /// <summary>Somewhere a biped could go near a place: the place itself for a flyer, and the nearest ground for anyone else.</summary>
    internal bool TryFindPlace(DatumHandle biped, Vector3 near, out Vector3 place)
    {
        place = near;
        return Flies(biped) || TryFindPlace(near, out place);
    }

    internal bool TryFindPlace(Vector3 near, out Vector3 place)
    {
        place = default;
        return _finder is not null && _finder.TryFindNearest(near, new Vector3(1, 2, 1), out _, out place);
    }

    private ref WalkData Find(DatumHandle biped)
    {
        ObjectData data = _world.Objects.Get(biped);
        if (data.Type != ObjectType.Biped)
        {
            throw new ArgumentException("Only a biped can walk.", nameof(biped));
        }

        return ref Walks[data.Details.Index];
    }

    private static void Finish(ref WalkData walk, ref BipedData biped, WalkState state)
    {
        walk = new WalkData { State = state, Goal = walk.Goal };
        biped.Buttons &= ~PlayerButtons.Jump;
        biped.Move = Vector2.Zero;
        biped.MoveUp = 0;
    }

    /// <summary>A vehicle going slower than this has stopped, as far as someone waiting to walk off it is concerned.</summary>
    private const float StillEnough = 0.5f;

    /// <summary>How near a corner on the way a vehicle has to pass to count as having turned it.</summary>
    private const float CloseEnoughDriving = 2.5f;

    /// <summary>Further off its line than this, a driver slows right down to bring the vehicle round.</summary>
    private const float SharpTurn = MathF.PI / 3;

    /// <summary>
    /// Takes a seated biped where it was told to walk. A driver finds its way as it
    /// would on foot, from where the vehicle is, and works the vehicle along it: it
    /// looks at the next corner, which is what a vehicle steers by, and opens the
    /// throttle, less on a sharp turn and as it nears the end. The way was made for
    /// someone on foot, so a vehicle cuts corners and may scrape what it passes.
    /// Anyone else in a vehicle cannot go anywhere, and gives up.
    /// </summary>
    private void Drive(PathFinder finder, ref WalkData walk, ref BipedData biped, ref int visited)
    {
        DatumHandle vehicle = biped.Vehicle;
        if (!_world.Objects.Exists(vehicle) || _world.Vehicles.FindDriver(vehicle) != biped.Object)
        {
            Finish(ref walk, ref biped, WalkState.GaveUp);
            return;
        }

        var tag = (VehicleTag)_world.Objects.GetDefinition(vehicle);
        ObjectData body = _world.Objects.Get(vehicle);
        Vector3 feet = body.Position - new Vector3(0, tag.Size.Y / 2 + 0.5f, 0);
        CheckProgress(ref walk, feet);
        if (_world.Tick >= walk.LastProgress + EngineInfo.ToTicks(SecondsToGiveUp))
        {
            Finish(ref walk, ref biped, WalkState.GaveUp);
            return;
        }

        if (_world.Tick >= walk.NextSearch && visited < SearchLimit)
        {
            if (!Search(finder, ref walk, feet, isDriver: true))
            {
                Finish(ref walk, ref biped, WalkState.GaveUp);
                return;
            }

            visited += finder.Visited;
        }

        if (walk.CornerCount == 0)
        {
            return;
        }

        // Corners it has passed, and the end of the way, which it only has to come near.
        Vector3 to = Flat(_world.At(walk.Corners[walk.NextCorner].Position) - feet);
        bool isLast = walk.NextCorner == walk.CornerCount - 1 && walk.End != PathEnd.More;
        while (to.Length() < (isLast ? tag.AiDestinationRadius : CloseEnoughDriving))
        {
            if (walk.Corners[walk.NextCorner].IsJump != 0 || walk.Corners[walk.NextCorner].Lift != 0)
            {
                // A vehicle cannot take a jump or a lift made for someone on foot.
                Finish(ref walk, ref biped, WalkState.GaveUp);
                return;
            }

            if (walk.NextCorner == walk.CornerCount - 1)
            {
                if (walk.End == PathEnd.More)
                {
                    (walk.CornerCount, walk.NextCorner, walk.NextSearch) = (0, 0, _world.Tick);
                    return;
                }

                Finish(ref walk, ref biped, walk.End == PathEnd.Goal ? WalkState.Arrived : WalkState.GaveUp);
                return;
            }

            walk.NextCorner++;
            to = Flat(_world.At(walk.Corners[walk.NextCorner].Position) - feet);
            isLast = walk.NextCorner == walk.CornerCount - 1 && walk.End != PathEnd.More;
        }

        float distance = to.Length();
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, body.Rotation);
        float wanted = MathF.Atan2(-to.X, -to.Z);
        float off = MathF.Abs(MathF.IEEERemainder(wanted - MathF.Atan2(-forward.X, -forward.Z), MathF.Tau));
        TagBounds throttle = tag.AiThrottle;
        float open = off > SharpTurn ? throttle.Min
            : isLast && tag.AiDecelerationDistance > 0 ? Math.Clamp(distance / tag.AiDecelerationDistance, throttle.Min, throttle.Max)
            : throttle.Max;
        // Round whoever and whatever is on the line to where it is going, slowly: it heads for a line that
        // passes beside them, and holds that until they are behind it.
        float speed = _world.Vehicles.Get(vehicle).Velocity.Length();
        float reach = tag.Size.Z / 2 + Math.Max(speed * SecondsAhead, LeastAhead);
        if (distance > 0.01f && FindInTheWay(
            biped, vehicle, body.Position, to / distance, reach, tag.Size.X / 2 + Clearance, out float ahead, out float side, out float size, out _))
        {
            float swerve = MathF.Atan2(tag.Size.X / 2 + size + Clearance - MathF.Abs(side), Math.Max(ahead, 1));
            wanted += Math.Clamp(swerve, 0, MostSwerve) * (side >= 0 ? 1 : -1);
            open = throttle.Min;
        }

        // For a person it would rather not hit who is right in front of its nose all the same, it stops.
        float stopping = tag.Size.Z / 2 + Clearance + speed * speed / (2 * Math.Max(tag.SpeedDeceleration * BrakeStrength, 0.1f));
        if (FindInTheWay(biped, vehicle, body.Position, Flat(forward), stopping, tag.Size.X / 2 + NoseRoom, out _, out _, out _, out bool isPerson)
            && isPerson)
        {
            open = 0;
            biped.Buttons |= PlayerButtons.Jump;
        }

        (biped.Yaw, biped.Pitch) = (wanted, 0);
        biped.Move = new Vector2(0, open);
    }

    /// <summary>How far ahead a driver looks for something in its way, as time, and at least this far. And how much room it leaves beside it.</summary>
    private const float SecondsAhead = 1.5f;
    private const float LeastAhead = 6;
    private const float Clearance = 0.6f;

    /// <summary>How much wider than itself the space in front of its nose is that a driver stops for someone in.</summary>
    private const float NoseRoom = 0.15f;

    /// <summary>The most a driver turns off its line to go round something.</summary>
    private const float MostSwerve = 0.7f;

    /// <summary>Braking slows a vehicle this many times as fast as coasting does. The same as the vehicle's own.</summary>
    private const float BrakeStrength = 3;

    /// <summary>
    /// The nearest thing ahead of a vehicle that its driver would rather not hit:
    /// someone on foot who is not its enemy, or another vehicle. An enemy on foot
    /// is not in the way. It is run down, as Halo's drivers do.
    /// </summary>
    /// <param name="middle">Where the vehicle is.</param>
    /// <param name="forward">The line to look along, flat on the ground.</param>
    /// <param name="reach">How far along it to look.</param>
    /// <param name="width">How far either side of it to look, besides the size of whatever is there.</param>
    /// <param name="ahead">How far along the line it is.</param>
    /// <param name="side">How far to the right of the line it is. Negative is to the left.</param>
    /// <param name="size">About how far it reaches from its own middle.</param>
    private bool FindInTheWay(
        in BipedData driver, DatumHandle vehicle, Vector3 middle, Vector3 forward, float reach, float width,
        out float ahead, out float side, out float size, out bool isPerson)
    {
        (ahead, side, size, isPerson) = (float.MaxValue, 0, 0, false);
        if (forward.LengthSquared() < 1e-6f)
        {
            return false;
        }

        forward = Vector3.Normalize(forward);
        var right = new Vector3(-forward.Z, 0, forward.X);
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
            if (other.Object == driver.Object || other.IsDead || other.IsSeated || _world.Actors.Allegiances.AreEnemies(driver.Team, other.Team))
            {
                continue;
            }

            Consider(_world.Objects.Get(other.Object).Position, ((BipedTag)_world.Objects.GetDefinition(other.Object)).Radius, true, ref ahead, ref side, ref size, ref isPerson);
        }

        foreach (DatumHandle details in _world.State.Vehicles)
        {
            DatumHandle other = _world.State.Vehicles.Get(details).Object;
            if (other != vehicle)
            {
                Vector3 extent = ((VehicleTag)_world.Objects.GetDefinition(other)).Size;
                Consider(_world.Objects.Get(other).Position, Math.Max(extent.X, extent.Z) / 2, false, ref ahead, ref side, ref size, ref isPerson);
            }
        }

        return ahead < float.MaxValue;

        void Consider(Vector3 place, float radius, bool person, ref float nearest, ref float aside, ref float extent, ref bool isOne)
        {
            Vector3 to = Flat(place - middle);
            float along = Vector3.Dot(to, forward);
            float across = Vector3.Dot(to, right);
            if (along > 0 && along < reach + radius && MathF.Abs(across) < width + radius && along < nearest)
            {
                (nearest, aside, extent, isOne) = (along, across, radius, person);
            }
        }
    }

    private void Walk(PathFinder finder, ref WalkData walk, ref BipedData biped, ref int visited)
    {
        if (biped.IsSeated)
        {
            Drive(finder, ref walk, ref biped, ref visited);
            return;
        }

        var tag = (BipedTag)_world.Objects.GetDefinition(biped.Object);
        Vector3 feet = _world.Objects.Get(biped.Object).Position - new Vector3(0, tag.Size.Y / 2, 0);
        if (walk.Jump != JumpStage.None)
        {
            UpdateJump(ref walk, ref biped, tag, feet);
            return;
        }

        if (walk.Ride != RideStage.None)
        {
            UpdateRide(ref walk, ref biped, tag, feet);
            return;
        }

        // Someone who has used a switch waits for the door to open far enough to walk through.
        if (walk.Errand.IsNone && !walk.ErrandDoor.IsNone)
        {
            bool isOpening = _world.Devices.IsDevice(walk.ErrandDoor) && _world.Devices.Get(walk.ErrandDoor) is { IsSolid: not 0, DesiredPosition: >= 0.5f }
                && _world.Tick < walk.ErrandStart + EngineInfo.ToTicks(SecondsToOpen);
            if (isOpening)
            {
                walk.LastProgress = _world.Tick;
                return;
            }

            (walk.ErrandDoor, walk.NextSearch) = (DatumHandle.None, _world.Tick);
        }

        // Someone told to go somewhere while a lift or a vehicle is carrying them waits for it to stop.
        DatumHandle under = biped.IsOnGround != 0 ? Frames.FindUnder(_world, feet) : DatumHandle.None;
        bool isInShip = !under.IsNone && _world.Objects.Get(under).Type == ObjectType.Vehicle;
        if (isInShip ? _world.Vehicles.Get(under).Velocity.LengthSquared() > StillEnough * StillEnough
            : !under.IsNone && !IsAtRest(_world.Devices.Get(under)))
        {
            walk.LastProgress = _world.Tick;
            return;
        }

        // From a vehicle that has stopped, the way starts from where they stand, as it does from the ground.
        under = isInShip ? DatumHandle.None : under;

        CheckProgress(ref walk, feet);
        if (_world.Tick >= walk.LastProgress + EngineInfo.ToTicks(SecondsToGiveUp))
        {
            Finish(ref walk, ref biped, WalkState.GaveUp);
            return;
        }

        Habits habits = FindHabits(biped, tag);
        if (_world.Tick >= walk.NextSearch && biped.IsOnGround != 0 && visited < SearchLimit)
        {
            if (!Search(
                finder, ref walk, feet, under, (tag.Flags & BipedFlags.CannotUseSwitches) == 0 ? tag.Size.Y / 2 : 0, habits: habits,
                walker: biped.Object, body: tag))
            {
                Finish(ref walk, ref biped, WalkState.GaveUp);
                return;
            }

            visited += finder.Visited + _triedPieces;
        }

        if (walk.CornerCount == 0)
        {
            return;
        }

        // On its way to a switch, it uses it as soon as it can reach it, and then waits for the door.
        if (!walk.Errand.IsNone && _world.Devices.IsDevice(walk.Errand)
            && Vector3.Distance(feet + new Vector3(0, tag.Size.Y / 2, 0), _world.Objects.Get(walk.Errand).Position) < DeviceSystem.UseReach)
        {
            if (_world.Devices.FindUseResult(walk.Errand) is >= 0.5f)
            {
                _world.Devices.Use(walk.Errand);
            }

            (walk.Errand, walk.ErrandStart, walk.CornerCount, walk.NextCorner) = (DatumHandle.None, _world.Tick, 0, 0);
            return;
        }

        if (walk.Corners[walk.NextCorner].IsJump != 0 && GiveWayAtJump(finder, ref walk, ref biped, tag, feet))
        {
            return;
        }

        Vector3 to = _world.At(walk.Corners[walk.NextCorner].Position) - feet;
        while (Flat(to).Length() < FindReach(ref walk, habits.Extra) && MathF.Abs(to.Y) < tag.Size.Y / 2)
        {
            if (walk.Corners[walk.NextCorner].IsJump != 0)
            {
                (walk.Jump, walk.JumpStart) = (JumpStage.RunUp, _world.Tick);
                UpdateJump(ref walk, ref biped, tag, feet);
                return;
            }

            if (walk.Corners[walk.NextCorner].Lift != 0)
            {
                if (!StartRide(ref walk, feet))
                {
                    Finish(ref walk, ref biped, WalkState.GaveUp);
                    return;
                }

                UpdateRide(ref walk, ref biped, tag, feet);
                return;
            }

            if (walk.NextCorner == walk.CornerCount - 1)
            {
                if (walk.End == PathEnd.More)
                {
                    (walk.CornerCount, walk.NextCorner, walk.NextSearch) = (0, 0, _world.Tick);
                    return;
                }

                Finish(ref walk, ref biped, walk.End == PathEnd.Goal ? WalkState.Arrived : WalkState.GaveUp);
                return;
            }

            walk.NextCorner++;
            to = _world.At(walk.Corners[walk.NextCorner].Position) - feet;
        }

        float distance = Flat(to).Length();
        bool isLast = walk.NextCorner == walk.CornerCount - 1 && walk.End != PathEnd.More;
        if (walk.IsStuck != 0 && isLast && distance < CloseEnoughIfBlocked + habits.Extra)
        {
            Finish(ref walk, ref biped, walk.End == PathEnd.Goal ? WalkState.Arrived : WalkState.GaveUp);
            return;
        }

        if (distance < 0.001f)
        {
            return;
        }

        // Slow down for a stop, a jump or a lift, so as not to run past it.
        bool stops = isLast || walk.Corners[walk.NextCorner].IsJump != 0 || walk.Corners[walk.NextCorner].Lift != 0;
        float speed = tag.RunSpeed * (stops ? Math.Clamp(distance / 0.8f, 0.25f, 1) : 1);
        if (habits.Smash != AiSize.Default)
        {
            Smash(biped.Object, tag, feet, Flat(to) / distance, speed, habits.Smash, habits.Trample);
        }

        if (habits.Vaults && biped.IsOnGround != 0)
        {
            Vault(ref biped, tag, feet, Flat(to) / distance);
        }

        // Where it stops, or gets up onto a crate, may be right beside the crate, which is not then steered round.
        bool isClimb = walk.Corners[walk.NextCorner].IsJump > (int)JumpKind.Jump;
        Vector3 direction = Avoid(
            finder, biped, tag, feet, Flat(to) / distance, speed, distance, habits, out bool isCrateAhead,
            isLast || isClimb ? _world.At(walk.Corners[walk.NextCorner].Position) : null);
        Steer(ref biped, tag, direction, speed, walk.KeepsFacing != 0);
        if (walk.IsStuck != 0 && biped.IsOnGround != 0)
        {
            // With nowhere else to go: up onto a crate that is marked for it, and failing that onto any it can jump.
            if (Climb(ref biped, tag, feet, Flat(to) / distance, habits.Flags))
            {
                walk.IsStuck = 0;
            }
            else if (isCrateAhead)
            {
                biped.Buttons |= PlayerButtons.Jump;
                walk.IsStuck = 0;
            }
            else if (Knock(ref biped, tag, feet, Flat(to) / distance, habits.Flags))
            {
                walk.IsStuck = 0;
            }
            else if (Strike(ref biped, tag, feet, Flat(to) / distance, habits))
            {
                // Getting nowhere is no reason to give up while it is breaking its way through. That only holds for
                // a blow that does something from standing still, or it would stand there striking for ever.
                walk.IsStuck = 0;
                walk.LastProgress = _world.Bipeds.FindLeastMeleeDamage(biped, tag) > 0 ? _world.Tick : walk.LastProgress;
            }
        }

        if ((habits.Flags & ActorFlags.DestroyObstacle) != 0 && FindCrateToDestroy(tag, feet, Flat(to) / distance, out Vector3 crate, out DatumHandle breaking))
        {
            if (FindGun(biped, habits) is WeaponTag gun && _world.State.CrateDamage.Items[breaking.Index] > 0)
            {
                // It has started on this crate, so it stands and shoots until the crate is gone. That is getting
                // somewhere, so it does not give up. One that has taken nothing yet is left until it is stuck.
                Shoot(ref biped, tag, feet, crate, gun);
                (biped.Move, walk.LastProgress) = (Vector2.Zero, _world.Tick);
            }
            else if (_world.Tick < biped.MeleeEnd)
            {
                // A blow at a crate lands a moment after it starts, so it keeps looking at the crate until then.
                Actors.ActorSystem.Face(ref biped, tag, feet + new Vector3(0, Math.Min(tag.EyeHeight, tag.Size.Y), 0), crate);
            }
        }
    }

    /// <summary>Finds a path to the goal from where a biped is now. Returns false if there can never be one.</summary>
    /// <param name="under">The lift it is standing on, if it is on one.</param>
    /// <param name="halfHeight">Half the height of someone on foot, who may go and use a switch. 0 for a driver, who may not.</param>
    /// <param name="isDriver">True for a vehicle's driver, who takes no lifts.</param>
    /// <param name="habits">What is particular to whoever this is for, if they are on foot.</param>
    /// <param name="walker">Whoever this is for, if they are on foot.</param>
    /// <param name="body">Their tag, if they are on foot. Only someone on foot gets onto crates.</param>
    private bool Search(
        PathFinder finder, ref WalkData walk, Vector3 feet, DatumHandle under = default, float halfHeight = 0, bool isDriver = false,
        Habits habits = default, DatumHandle walker = default, BipedTag? body = null)
    {
        float extra = habits.Extra;
        (walk.Errand, walk.ErrandDoor) = (DatumHandle.None, DatumHandle.None);
        CloseLifts(finder, canUse: halfHeight > 0, isDriver);

        // The mesh may stop up to one square of its grid further from a wall than it was asked to, so a gap
        // that only just fits can look that much too narrow. It is let through.
        finder.SetNarrowest(extra > 0 ? 2 * extra - NavmeshSource.FindCellSize(_meshRadius) : 0);
        walk.NextSearch = _world.Tick + EngineInfo.ToTicks(SecondsBetweenSearches);
        Array.Clear(_kinds);
        _triedPieces = 0;

        // Someone on foot may be going to the top of a crate, or be standing on one.
        Vector3 wanted = _world.At(walk.Goal);
        CrateTop goalTop = default;
        CrateTop startTop = default;
        Vector3 onTop = default;
        bool hasGoalTop = body is not null && TryFindTopAt(wanted, body.Radius, OnTop, out goalTop, out onTop);
        bool hasStartTop = body is not null && under.IsNone && TryFindTopAt(feet, body.Radius, OnTop, out startTop, out _);
        if (hasGoalTop && hasStartTop && goalTop.Crate == startTop.Crate)
        {
            // Across the top it is standing on, there is nothing to find: it walks straight there.
            _found[0] = new PathCorner(onTop, false);
            return TakeWay(ref walk, new FoundPath(1, PathEnd.Goal, Flat(onTop - feet).Length(), true));
        }

        // For a place on a crate, the way ends on the ground beside it, at whichever side it can get up by that is
        // nearest to where it stands.
        Span<TopWay> ways = stackalloc TopWay[4];
        int wayCount = hasGoalTop ? ListWays(finder, goalTop, body!, habits, onTop, ways, WayUp) : 0;
        for (int i = 1; i < wayCount; i++)
        {
            for (int j = i; j > 0 && Flat(ways[j].Ground - feet).LengthSquared() < Flat(ways[j - 1].Ground - feet).LengthSquared(); j--)
            {
                (ways[j], ways[j - 1]) = (ways[j - 1], ways[j]);
            }
        }

        hasGoalTop = wayCount > 0;
        TopWay onto = hasGoalTop ? ways[0] : default;
        (long goalPiece, Vector3 goal) = (onto.Piece, onto.Ground);
        if (!hasGoalTop && !finder.TryFindNearest(wanted, new Vector3(0.5f, 1, 0.5f), out goalPiece, out goal)
            && !(body is not null && finder.TryFindNearest(wanted, new Vector3(1, 3, 1), out goalPiece, out goal)))
        {
            // The level was edited, and the goal is not there any more. For a place that was on a crate which has
            // since gone, the ground under it does.
            return false;
        }

        // From a lift, the way starts where the lift lets people off at the end it is at. From the top of a crate,
        // it starts on the ground beside it, at the side that leaves the shortest way.
        bool isOnLift = !under.IsNone;
        Vector3 from = isOnLift && TryFindStep(under, out Vector3 step) ? step : feet;
        isOnLift &= from != feet;
        int first = isOnLift ? 1 : 0;
        long piece;
        Vector3 start;
        if (hasStartTop && TryFindWayOff(finder, startTop, body!, habits, goalPiece, goal, out TopWay off))
        {
            (piece, start) = (off.Piece, off.Ground);
            if (off.Down != 0)
            {
                // Up to a ledge: from the edge of the top, by a jump. Down to the ground it only has to walk off.
                (_found[first], _kinds[first]) = (new PathCorner(off.Edge, true), off.Down);
                first++;
            }

            _found[first++] = new PathCorner(off.Ground, false);
        }
        else if (!finder.TryFindNearest(from, isOnLift ? new Vector3(0.5f, 1, 0.5f) : new Vector3(1.5f, 3, 1.5f), out piece, out start))
        {
            // It is standing somewhere odd. Something may yet push it off.
            walk.CornerCount = walk.NextCorner = 0;
            return true;
        }
        else if (isOnLift)
        {
            _found[0] = new PathCorner(start, false);
        }

        FoundPath path = FindUnderRoom(finder, piece, start, goalPiece, goal, first, habits, walker);
        for (int i = 1; i < wayCount && !path.Reaches; i++)
        {
            // No way to that side of the crate. Another side may do.
            FoundPath other = FindUnderRoom(finder, piece, start, ways[i].Piece, ways[i].Ground, first, habits, walker);
            _triedPieces += finder.Visited;
            if (other.Reaches || i == wayCount - 1)
            {
                (path, onto) = other.Reaches ? (other, ways[i]) : (FindUnderRoom(finder, piece, start, goalPiece, goal, first, habits, walker), onto);
                (goalPiece, goal) = (onto.Piece, onto.Ground);
            }
        }

        path = path with { CornerCount = path.CornerCount + first };

        // With no way through, or only a long way round, a shut door that a switch would open may be the better
        // way: then the switch is where to go first.
        float direct = path.Reaches ? path.Length : float.MaxValue;
        bool isRoundabout = direct > Vector3.Distance(start, goal) * LongWayRound + SwitchCost;
        bool isCrossing = false;
        if (isRoundabout && halfHeight > 0 && first == 0 && _world.Devices.ListSwitchedDoors(_doors) > 0)
        {
            if (TryFindErrand(
                finder, piece, start, goalPiece, goal, halfHeight, direct, out DatumHandle control, out DatumHandle door, out FoundPath errand))
            {
                (path, walk.Errand, walk.ErrandDoor) = (errand, control, door);
            }
            else
            {
                // Looking for a switch used the list of corners, so the way it had is found again.
                path = finder.Find(piece, start, goalPiece, goal, _found);
            }
        }

        // Or a crate that stands between two heights may be a way over: then the side of it to get up by is
        // where to go first, and the way on is found from its top.
        if ((isRoundabout || !path.Reaches) && body is not null && first == 0 && walk.Errand.IsNone && !hasGoalTop && !hasStartTop
            && TryFindWayOver(finder, body, habits, piece, start, goalPiece, goal, direct, out TopWay over))
        {
            path = FindUnderRoom(finder, piece, start, over.Piece, over.Ground, 0, habits, walker);
            (hasGoalTop, isCrossing, onto) = (true, true, over);
        }

        // Where the way still leads under something too low, after trying to go round, it stops short of it.
        if (habits.Tall > 0 && walk.Errand.IsNone && FindLowPlace(start, path.CornerCount, habits.Tall, walker, out int leg, out Vector3 low))
        {
            Vector3 legStart = leg == 0 ? start : _found[leg - 1].Position;
            Vector3 back = low - legStart;
            float room = Math.Max(back.Length() - _meshRadius - extra - StopShort, 0);
            _found[leg] = new PathCorner(back.LengthSquared() > 1e-6f ? legStart + Vector3.Normalize(back) * room : legStart, false);
            path = new FoundPath(leg + 1, PathEnd.Nearest, path.Length);
        }

        finder.SetBlocks(_blocks.AsSpan(0, _blockCount));
        if (extra > 0)
        {
            Widen(finder, start, path.CornerCount, extra);
        }

        // Once the whole way to the side of a crate is in hand, getting up onto it is added: up from the ground,
        // onto the top just in from its edge, and across the top to the place itself.
        if (hasGoalTop && walk.Errand.IsNone && path is { Reaches: true, End: PathEnd.Goal })
        {
            int count = path.CornerCount;
            if (count == 0)
            {
                _found[count++] = new PathCorner(onto.Ground, false);
            }

            if (count + (isCrossing ? 1 : 2) > WalkCorners.Count)
            {
                // No room for it yet. It is added once the way there is shorter.
                path = path with { End = PathEnd.More };
            }
            else
            {
                (_found[count - 1], _kinds[count - 1]) = (_found[count - 1] with { IsJump = onto.Up != 0 }, onto.Up);
                _found[count++] = new PathCorner(onto.Edge, false);
                float length = path.Length + Vector3.Distance(onto.Ground, onto.Edge);
                if (!isCrossing)
                {
                    _found[count++] = new PathCorner(onTop, false);
                    length += Vector3.Distance(onto.Edge, onTop);
                }

                // From a crate that is only a way over, the rest is found once it is up there.
                path = new FoundPath(count, isCrossing ? PathEnd.More : PathEnd.Goal, length, true);
            }
        }

        return TakeWay(ref walk, path);
    }

    /// <summary>Has someone take the way that was just found, which is in the list of corners.</summary>
    private bool TakeWay(ref WalkData walk, FoundPath path)
    {
        for (int i = 0; i < path.CornerCount; i++)
        {
            walk.Corners[i] = new WalkCorner
            {
                Position = _world.Keep(_found[i].Position),
                IsJump = _kinds[i] != 0 ? _kinds[i] : _found[i].IsJump ? 1 : 0,
                Lift = _found[i].Lift + 1,
            };
        }

        for (int i = path.CornerCount; i < WalkCorners.Count; i++)
        {
            walk.Corners[i] = default;
        }

        (walk.CornerCount, walk.NextCorner, walk.End) = (path.CornerCount, 0, path.End);
        bool hasSlipped = path.Length > walk.Remaining + Setback && walk.Setbacks < MaxSetbacks;
        walk.Setbacks += hasSlipped ? 1 : 0;
        if (hasSlipped || path.Length < walk.Remaining - 0.5f)
        {
            (walk.Remaining, walk.LastProgress) = (path.Length, _world.Tick);
        }

        return true;
    }

    // ---- Someone too big for the navmesh ----

    /// <summary>Wider than the navmesh was made for by less than this, on each side, is not worth doing anything about.</summary>
    private const float LeastExtra = 0.05f;

    /// <summary>
    /// What is particular to whoever is walking: how much wider than the navmesh was made
    /// for it is, on each side, and the sizes of thing its actor ignores, knocks aside and jumps.
    /// </summary>
    /// <param name="Tall">How tall it is, if that is taller than the navmesh was made for. Otherwise 0.</param>
    /// <param name="Flags">Its actor's habits, for the ones about crates that are marked.</param>
    /// <param name="CanShoot">True if its rank may use the weapon it holds.</param>
    private readonly record struct Habits(
        float Extra, AiSize Ignore, AiSize Smash, AiSize LeapMin, AiSize LeapMax, float Tall = 0, ActorFlags Flags = ActorFlags.None,
        bool CanShoot = false, DamageEffectTag? Trample = null)
    {
        /// <summary>True if it jumps over crates that have a vault marker.</summary>
        public bool Vaults => (Flags & ActorFlags.VaultCrouch) != 0;

        /// <summary>True for someone the navmesh was not made to fit, who may have no way to a place that others do.</summary>
        public bool IsBig => Extra > 0 || Tall > 0;

        /// <summary>True if it jumps onto a crate of this size that is in its way. With neither size set, it jumps onto any.</summary>
        public bool Leaps(AiSize size) =>
            (LeapMin == AiSize.Default && LeapMax == AiSize.Default)
            || (size != AiSize.Immobile && AiSizes.Of(size) >= (LeapMin == AiSize.Default ? AiSize.Tiny : LeapMin)
                && AiSizes.Of(size) <= (LeapMax == AiSize.Default ? AiSize.Huge : LeapMax));
    }

    /// <summary>A biped with no actor has no rules, and is as wide as its body.</summary>
    private Habits FindHabits(in BipedData biped, BipedTag tag)
    {
        ref readonly Actors.ActorData actor = ref _world.Actors.Get(biped.Object);
        ActorTag? mind = actor.IsActive ? _world.Actors.GetTags(actor).Actor : null;
        float radius = mind is { PathfindingRadius: > 0 } ? mind.PathfindingRadius : tag.Radius;
        float extra = _meshRadius > 0 ? radius - _meshRadius : 0;
        return new Habits(
            extra > LeastExtra ? extra : 0,
            mind?.ObstacleIgnoreSize ?? AiSize.Default,
            mind?.ObstacleSmashableSize ?? AiSize.Default,
            mind?.ObstacleLeapMinSize ?? AiSize.Default,
            mind?.ObstacleLeapMaxSize ?? AiSize.Default,
            _meshHeight > 0 && tag.Size.Y > _meshHeight + LeastExtra ? tag.Size.Y : 0,
            mind?.Flags ?? ActorFlags.None,
            mind is not null && (_world.Actors.GetTags(actor).Variant.Flags & ActorVariantFlags.CannotUseRangedWeapons) == 0,
            mind?.TrampleDamage.Tag);
    }

    // ---- Room overhead ----

    /// <summary>How many times a way is found again, going round a place too low for whoever it is for, before it stops short there.</summary>
    private const int LowTries = 3;

    /// <summary>How far either side of a place found too low the next try keeps away from.</summary>
    private const float LowWidth = 2;

    /// <summary>How far short of a place too low for it someone stops, besides their own half-width.</summary>
    private const float StopShort = 0.3f;

    /// <summary>
    /// Finds a way for someone on foot, into the list of corners from a given place in
    /// it. For someone taller than the navmesh was made for, the way is then checked
    /// for room overhead. Where there is not enough, that place is shut to the search,
    /// as a door is, and the way is found again, a few times.
    /// </summary>
    /// <remarks>
    /// This is ours. Halo 2 keeps no room for size in its walkable area, overhead or
    /// to the sides. Nothing is kept from one search to the next, so the answer depends
    /// only on the level and the state block.
    /// </remarks>
    private FoundPath FindUnderRoom(
        PathFinder finder, long piece, Vector3 start, long goalPiece, Vector3 goal, int first, in Habits habits, DatumHandle walker)
    {
        int shut = 0;
        while (true)
        {
            FoundPath path = finder.Find(piece, start, goalPiece, goal, _found.AsSpan(first));
            if (habits.Tall <= 0 || shut == LowTries || _blockCount + shut == _blocks.Length
                || !FindLowPlace(start, path.CornerCount + first, habits.Tall, walker, out int leg, out Vector3 low, first))
            {
                return path;
            }

            // The list of what no way may cross has room past its end for these. They last until this search is over.
            Vector3 along = Flat(_found[leg].Position - (leg == first ? start : _found[leg - 1].Position));
            along = along.LengthSquared() > 1e-6f ? Vector3.Normalize(along) : Vector3.UnitX;
            _blocks[_blockCount + shut++] = new PathBlock(
                new Vector2(low.X, low.Z), new Vector2(-along.Z, along.X), LowWidth, StopShort, low.Y - 1, low.Y + 1);
            finder.SetBlocks(_blocks.AsSpan(0, _blockCount + shut));
        }
    }

    /// <summary>
    /// Looks along the corners of a way just found for somewhere too low for someone
    /// this tall. Balls as wide as the navmesh's walker are swept along each straight
    /// stretch, in the space between that walker's height and this one's. Only what
    /// never moves counts: scenery and the level's own walls.
    /// </summary>
    /// <param name="from">Where the way starts.</param>
    /// <param name="count">How many corners it has.</param>
    /// <param name="leg">The corner that the stretch with the low place leads to.</param>
    /// <param name="low">Where on the ground along that stretch it gets too low.</param>
    /// <param name="first">The first corner to look from. The ones before it are not part of this way.</param>
    private bool FindLowPlace(Vector3 from, int count, float tall, DatumHandle walker, out int leg, out Vector3 low, int first = 0)
    {
        // The highest ball just reaches the top of their head, and the lowest sits on the height the navmesh was made for.
        float radius = Math.Min(_meshRadius, tall / 4) * 0.9f;
        float highest = tall - radius;
        float lowest = Math.Min(highest, _meshHeight + radius);
        int balls = Math.Clamp((int)MathF.Ceiling((tall - _meshHeight) / (2 * radius)), 1, 3);
        Vector3 before = from;
        for (leg = first; leg < count; leg++)
        {
            Vector3 to = _found[leg].Position;
            Vector3 step = to - before;
            float distance = step.Length();
            bool isLanding = leg > first && (_found[leg - 1].IsJump || _found[leg - 1].Lift >= 0);
            if (!isLanding && distance > 0.01f)
            {
                float nearest = float.MaxValue;
                for (int i = 0; i < balls; i++)
                {
                    float height = balls == 1 ? highest : highest - (highest - lowest) * i / (balls - 1);
                    if (RayCaster.Cast(_world, before + new Vector3(0, height, 0), step / distance, distance, RayTarget.Scenery, radius, ignore: walker)
                        is RayHit hit)
                    {
                        nearest = Math.Min(nearest, hit.Distance);
                    }
                }

                if (nearest < float.MaxValue)
                {
                    low = before + step / distance * nearest;
                    return true;
                }
            }

            before = to;
        }

        low = default;
        return false;
    }

    /// <summary>
    /// True if someone could walk to a place from where they stand. Anyone the navmesh
    /// was made to fit can, as far as this knows, and it costs nothing to ask. For
    /// someone too wide or too tall for it, the way is found, and it has to get there.
    /// </summary>
    internal bool CanWalkTo(DatumHandle biped, Vector3 place)
    {
        if (_finder is null || !_world.Objects.Exists(biped) || _world.Objects.GetDefinition(biped) is not BipedTag tag)
        {
            return true;
        }

        BipedData body = _world.Bipeds.Get(biped);
        Habits habits = FindHabits(body, tag);
        Vector3 feet = _world.Objects.Get(biped).Position - new Vector3(0, tag.Size.Y / 2, 0);
        if (!habits.IsBig || body.IsSeated || tag.Flies
            || !_finder.TryFindNearest(place, new Vector3(0.5f, 1, 0.5f), out long goalPiece, out Vector3 goal)
            || !_finder.TryFindNearest(feet, new Vector3(1.5f, 3, 1.5f), out long piece, out Vector3 start))
        {
            return true;
        }

        _blockCount = _world.Devices.ListPathBlocks(_blocks, BlockMargin, _blockOwners);
        _finder.SetBlocks(_blocks.AsSpan(0, _blockCount));
        CloseLifts(_finder, canUse: (tag.Flags & BipedFlags.CannotUseSwitches) == 0, isDriver: false);
        _finder.SetNarrowest(habits.Extra > 0 ? 2 * habits.Extra - NavmeshSource.FindCellSize(_meshRadius) : 0);
        FoundPath path = FindUnderRoom(_finder, piece, start, goalPiece, goal, 0, habits, biped);
        bool isLow = habits.Tall > 0 && FindLowPlace(start, path.CornerCount, habits.Tall, biped, out _, out _);
        _finder.SetBlocks(_blocks.AsSpan(0, _blockCount));
        return path.Reaches && !isLow;
    }

    // ---- Vaulting ----

    /// <summary>How far to one side of a vault marker the line someone is walking may pass and still be a vault there.</summary>
    private const float VaultAside = 0.5f;

    /// <summary>How much higher than the crate a vault has to be able to go.</summary>
    private const float VaultClearance = 0.15f;

    /// <summary>
    /// Gives a crate that has no model the markers that Generate Crate Markers would put
    /// on one of its shape, worked out when the level is taken up. Nothing is saved.
    /// </summary>
    private void AddPlannedHints(CrateTag crate)
    {
        IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> planned =
            Importing.Importer.PlanCrateMarkers(crate, _world.Level.Globals, ModelTag.MaxMarkers);
        if (planned.Count == 0)
        {
            return;
        }

        Vector3[] Find(string name) => [.. planned.Where(marker => marker.Name == name).Select(marker => marker.Position)];
        _crateHints.Add(crate, new CrateHints(
            Find(ModelTag.VaultMarker), Find(ModelTag.MountMarker), Find(ModelTag.HoistCrouchMarker), Find(ModelTag.HoistStandMarker),
            [.. planned.Where(marker => marker.Name is ModelTag.BunkerMarker or ModelTag.CornerLeftMarker or ModelTag.CornerRightMarker)
                .Select(marker => new CoverHint(
                    marker.Position, Vector3.Transform(Vector3.UnitZ, Angles.ToQuaternion(marker.Rotation)),
                    marker.Name switch { ModelTag.BunkerMarker => 0, ModelTag.CornerLeftMarker => 1, _ => -1 }))]));
    }

    /// <summary>Lists what can be done at each kind of crate in the level, from the markers on its model.</summary>
    private void FindCrateHints()
    {
        _crateHints.Clear();
        foreach (CratePaletteEntry entry in _world.Level.Scenario.CratePalette)
        {
            if (entry.Crate.Tag is not CrateTag crate || _crateHints.ContainsKey(crate))
            {
                continue;
            }

            if (crate.Model.Slot is null)
            {
                // A crate with no model has nowhere to keep markers, so it has the ones its shape would be given.
                AddPlannedHints(crate);
                continue;
            }

            if (crate.Model.Tag is not ModelTag model || model.FindDataProblem() is not null)
            {
                continue;
            }

            var cover = new List<CoverHint>();
            for (int i = 0; i < model.Markers.Count; i++)
            {
                if (model.Markers[i].Name is ModelTag.BunkerMarker or ModelTag.CornerLeftMarker or ModelTag.CornerRightMarker)
                {
                    Matrix4x4 place = Rendering.Poser.FindRestMarker(model, i);
                    cover.Add(new CoverHint(
                        place.Translation, Vector3.TransformNormal(Vector3.UnitZ, place),
                        model.Markers[i].Name switch { ModelTag.BunkerMarker => 0, ModelTag.CornerLeftMarker => 1, _ => -1 }));
                }
            }

            var hints = new CrateHints(
                Find(ModelTag.VaultMarker), Find(ModelTag.MountMarker), Find(ModelTag.HoistCrouchMarker), Find(ModelTag.HoistStandMarker),
                [.. cover]);
            if (hints.Vault.Length + hints.Mount.Length + hints.HoistCrouch.Length + hints.HoistStand.Length + hints.Cover.Length > 0)
            {
                _crateHints.Add(crate, hints);
            }

            Vector3[] Find(string name) =>
                [.. Enumerable.Range(0, model.Markers.Count).Where(i => model.Markers[i].Name == name)
                    .Select(i => Rendering.Poser.FindRestMarker(model, i).Translation)];
        }
    }

    /// <summary>
    /// True if a crate ahead can be vaulted by someone walking a line: it has a vault
    /// marker that the line passes, and its top is higher than a step and lower than
    /// they can jump.
    /// </summary>
    /// <param name="wanted">The way they are walking, level and 1 long.</param>
    /// <param name="gap">How far it is from their front to the crate's near side, along the line.</param>
    /// <param name="top">How far above their feet the crate's top is.</param>
    private bool CanVault(in Obstacle other, BipedTag tag, Vector3 feet, Vector3 wanted, out float gap, out float top)
    {
        (gap, top) = (0, 0);
        return other.Hints is { Vault.Length: > 0 } hints && FindCrateAhead(other, tag, feet, wanted, out gap, out top)
            && top > tag.StepHeight && top <= tag.JumpHeight - VaultClearance && PassesMarker(other, hints.Vault, feet, wanted);
    }

    /// <summary>Measures a crate that is ahead of someone walking a line. False if it is behind them, or too far off to matter.</summary>
    /// <param name="gap">How far it is from their front to the crate's near side, along the line.</param>
    /// <param name="top">How far above their feet the crate's top is.</param>
    private bool FindCrateAhead(in Obstacle other, BipedTag tag, Vector3 feet, Vector3 wanted, out float gap, out float top)
    {
        float along = Vector3.Dot(Flat(other.Position - feet), wanted);
        top = other.Position.Y + other.HalfHeight - feet.Y;
        gap = 0;
        if (along <= 0 || along > LookAround + other.Radius)
        {
            return false;
        }

        // How far the crate reaches towards them from its middle, turned as it is.
        Vector3 size = ((IAppearance)_world.Objects.GetDefinition(other.Handle)).Size / 2;
        float reach = MathF.Abs(Vector3.Dot(Vector3.Transform(Vector3.UnitX, other.Rotation), wanted)) * size.X
            + MathF.Abs(Vector3.Dot(Vector3.Transform(Vector3.UnitY, other.Rotation), wanted)) * size.Y
            + MathF.Abs(Vector3.Dot(Vector3.Transform(Vector3.UnitZ, other.Rotation), wanted)) * size.Z;
        gap = along - reach - tag.Radius;
        return true;
    }

    /// <summary>True if the line someone is walking passes one of a crate's markers, ahead of them.</summary>
    private static bool PassesMarker(in Obstacle other, Vector3[] markers, Vector3 feet, Vector3 wanted) =>
        PassesMarker(other.Position, other.Rotation, markers, feet, wanted);

    /// <summary>The same, for a crate that is where and turned as given.</summary>
    private static bool PassesMarker(Vector3 position, Quaternion rotation, Vector3[] markers, Vector3 feet, Vector3 wanted)
    {
        var right = new Vector3(-wanted.Z, 0, wanted.X);
        foreach (Vector3 marker in markers)
        {
            Vector3 to = Flat(position + Vector3.Transform(marker, rotation) - feet);
            if (Vector3.Dot(to, wanted) > 0 && MathF.Abs(Vector3.Dot(to, right)) <= VaultAside)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>How near a crate someone has to be, front to side, to get up onto it.</summary>
    private const float ClimbReach = 0.3f;

    /// <summary>How fast a shove would send something as heavy as whoever gives it. A heavier crate goes slower, and one heavy enough hardly moves.</summary>
    private const float KnockSpeed = 3;

    /// <summary>
    /// Shoves over the crate that someone is stuck against, if their actor does that.
    /// This is Halo 2's knock, a last resort that takes more effort than smashing: it
    /// comes only after half a second of getting nowhere, and again each half second.
    /// The shove is at the top of the crate, so it tips, and is as hard as their own
    /// weight makes it. How hard is ours.
    /// </summary>
    /// <returns>True if something was shoved.</returns>
    private bool Knock(ref BipedData biped, BipedTag tag, Vector3 feet, Vector3 wanted, ActorFlags flags)
    {
        if ((flags & ActorFlags.KnockObstacle) == 0)
        {
            return false;
        }

        for (int i = 0; i < _obstacleCount; i++)
        {
            ref readonly Obstacle other = ref _obstacles[i];
            if (other.IsCrate && other.Size != AiSize.Immobile && FindCrateAhead(other, tag, feet, wanted, out float gap, out float top)
                && gap <= ClimbReach && top > tag.StepHeight && MathF.Abs(Vector3.Dot(Flat(other.Position - feet), new Vector3(-wanted.Z, 0, wanted.X))) < other.Radius + tag.Radius)
            {
                Vector3 high = other.Position + new Vector3(0, other.HalfHeight * 0.8f, 0);
                _world.Physics.Push(other.Handle, wanted * (tag.Mass * KnockSpeed), high);
                _world.Bipeds.PlayOver(biped.Object, AnimationAction.Knock);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Sets about the crate that someone is stuck against, if it can be destroyed and
    /// their actor does that: Halo's "destroy obstacle", its very last resort. With a
    /// weapon its rank may fire, it shoots the crate. Without, it strikes it with an
    /// ordinary melee. Both work the same buttons a player would.
    /// </summary>
    /// <returns>True if a shot was fired or a blow was started.</returns>
    private bool Strike(ref BipedData biped, BipedTag tag, Vector3 feet, Vector3 wanted, in Habits habits)
    {
        if ((habits.Flags & ActorFlags.DestroyObstacle) == 0 || _world.Tick < biped.MeleeEnd || !FindCrateToDestroy(tag, feet, wanted, out Vector3 crate, out _))
        {
            return false;
        }

        if (FindGun(biped, habits) is WeaponTag gun)
        {
            Shoot(ref biped, tag, feet, crate, gun, isFirst: true);
            return true;
        }

        Actors.ActorSystem.Face(ref biped, tag, feet + new Vector3(0, Math.Min(tag.EyeHeight, tag.Size.Y), 0), crate);
        biped.Buttons |= PlayerButtons.Melee;
        return true;
    }

    /// <summary>The weapon someone would shoot a crate with: the one in their hands, if it fires something and their rank may use it.</summary>
    private WeaponTag? FindGun(in BipedData biped, in Habits habits) =>
        habits.CanShoot && !biped.IsSeated && !biped.Weapon.IsNone && _world.Objects.GetDefinition(biped.Weapon) is WeaponTag { Projectile.Tag: not null } gun
            ? gun : null;

    /// <summary>Aims at a crate and pulls the trigger: held down for a weapon that fires that way, and tapped for one that does not.</summary>
    /// <param name="isFirst">True for the shot that starts it, which is fired whatever tick it is.</param>
    private void Shoot(ref BipedData biped, BipedTag tag, Vector3 feet, Vector3 crate, WeaponTag gun, bool isFirst = false)
    {
        Actors.ActorSystem.Face(ref biped, tag, feet + new Vector3(0, Math.Min(tag.EyeHeight, tag.Size.Y), 0), crate);
        int between = Math.Max(EngineInfo.ToTicks(1 / Math.Max(gun.ShotsPerSecond, 0.01f)), 2);
        if (gun.IsAutomatic || isFirst || _world.Tick % between == 0)
        {
            biped.Buttons |= PlayerButtons.Fire;
        }
    }

    /// <summary>Finds a crate right in front of someone that can be destroyed.</summary>
    /// <param name="crate">Its middle.</param>
    private bool FindCrateToDestroy(BipedTag tag, Vector3 feet, Vector3 wanted, out Vector3 crate, out DatumHandle handle)
    {
        for (int i = 0; i < _obstacleCount; i++)
        {
            ref readonly Obstacle other = ref _obstacles[i];
            if (other.IsCrate && _world.Objects.Exists(other.Handle) && _world.Objects.GetDefinition(other.Handle) is CrateTag { Health: > 0 }
                && FindCrateAhead(other, tag, feet, wanted, out float gap, out _) && gap <= ClimbReach
                && MathF.Abs(Vector3.Dot(Flat(other.Position - feet), new Vector3(-wanted.Z, 0, wanted.X))) < other.Radius + tag.Radius)
            {
                (crate, handle) = (other.Position, other.Handle);
                return true;
            }
        }

        (crate, handle) = (default, default);
        return false;
    }

    /// <summary>How much higher than the crate's top a hoist throws them, and how fast it carries them onto it.</summary>
    private const float HoistClearance = 0.25f;
    private const float HoistSpeed = 1.5f;

    /// <summary>
    /// Gets someone who is stuck up onto the crate in front of them, if the crate is
    /// marked for it and their actor does it. These are Halo 2's last resorts: mount,
    /// which is a jump onto a crate low enough to jump onto, and hoist, which is for
    /// one too tall for that. Which hoist marker serves goes by the crate's height,
    /// against the two ranges in the globals. A hoist throws them just high enough,
    /// since nobody can climb: how is ours.
    /// </summary>
    /// <returns>True if they went.</returns>
    private bool Climb(ref BipedData biped, BipedTag tag, Vector3 feet, Vector3 wanted, ActorFlags flags)
    {
        if ((flags & (ActorFlags.MountCrouch | ActorFlags.HoistCrouch | ActorFlags.HoistStand)) == 0)
        {
            return false;
        }

        GlobalsTag globals = _world.Level.Globals;
        for (int i = 0; i < _obstacleCount; i++)
        {
            ref readonly Obstacle other = ref _obstacles[i];
            if (other.Hints is not CrateHints hints || !FindCrateAhead(other, tag, feet, wanted, out float gap, out float top) || gap > ClimbReach)
            {
                continue;
            }

            if ((flags & ActorFlags.MountCrouch) != 0 && top > tag.StepHeight && top <= tag.JumpHeight - VaultClearance
                && PassesMarker(other, hints.Mount, feet, wanted))
            {
                biped.Buttons |= PlayerButtons.Jump;
                _world.Bipeds.PlayOver(biped.Object, AnimationAction.Mount);
                return true;
            }

            bool isCrouch = (flags & ActorFlags.HoistCrouch) != 0 && top >= globals.HoistCrouch.Min && top < globals.HoistCrouch.Max
                && PassesMarker(other, hints.HoistCrouch, feet, wanted);
            bool isStand = (flags & ActorFlags.HoistStand) != 0 && top >= globals.HoistStand.Min && top < globals.HoistStand.Max
                && PassesMarker(other, hints.HoistStand, feet, wanted);
            if (isCrouch || isStand)
            {
                float up = MathF.Sqrt(2 * _world.Level.Physics.Gravity * (top + HoistClearance));
                _world.Bipeds.Launch(biped.Object, wanted * HoistSpeed + new Vector3(0, up, 0));
                _world.Bipeds.PlayOver(biped.Object, isCrouch ? AnimationAction.HoistCrouch : AnimationAction.HoistStand);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Jumps over a crate ahead that has a vault marker, as in Halo 2: nothing is
    /// planned for it, and whoever does it did not steer round. It jumps as late as
    /// still clears the crate's near side, and plays its vault clip if its character
    /// has one. It works the jump button, so it does nothing a player could not.
    /// </summary>
    private void Vault(ref BipedData biped, BipedTag tag, Vector3 feet, Vector3 wanted)
    {
        float gravity = _world.Level.Physics.Gravity;
        float fast = Flat(biped.Velocity).Length();
        for (int i = 0; i < _obstacleCount; i++)
        {
            if (!CanVault(_obstacles[i], tag, feet, wanted, out float gap, out float top))
            {
                continue;
            }

            // How long after leaving the ground it is as high as the crate, with a little to spare.
            float up = MathF.Sqrt(2 * gravity * tag.JumpHeight);
            float rise = (up - MathF.Sqrt(Math.Max(up * up - 2 * gravity * (top + VaultClearance), 0))) / Math.Max(gravity, 0.01f);
            if (gap <= fast * (rise + Tick) || gap <= 0.05f)
            {
                biped.Buttons |= PlayerButtons.Jump;
                _world.Bipeds.PlayOver(biped.Object, AnimationAction.Vault);
                return;
            }
        }
    }

    /// <summary>
    /// How near the corner it is walking to counts as having turned it. A corner of the
    /// way is as near a wall as the navmesh goes, which someone wider cannot get to, so
    /// they turn it from that much further off. Where it stops, jumps or takes a lift
    /// is a place to stand, and is as exact for them as for anyone.
    /// </summary>
    private static float FindReach(ref WalkData walk, float extra)
    {
        ref WalkCorner corner = ref walk.Corners[walk.NextCorner];
        bool isTurn = walk.NextCorner < walk.CornerCount - 1 && corner.IsJump == 0 && corner.Lift == 0;
        return CloseEnough + (isTurn ? extra : 0);
    }

    /// <summary>
    /// Moves the corners of a way just found out from the walls they go round, by how
    /// much wider than the navmesh was made for whoever will walk it is. A corner is
    /// where the way bends round something, so out is away from the inside of the bend.
    /// It moves only as far as there is ground. This is ours: Halo 2 does not say how
    /// its big characters keep off walls.
    /// </summary>
    /// <param name="from">Where the way starts.</param>
    /// <param name="count">How many corners it has. The last is where it ends, and stays put.</param>
    private void Widen(PathFinder finder, Vector3 from, int count, float extra)
    {
        const float Nudge = 0.05f;
        Vector3 before = from;
        for (int i = 0; i < count - 1; i++)
        {
            PathCorner corner = _found[i];
            Vector3 place = corner.Position;
            bool isLanding = i > 0 && (_found[i - 1].IsJump || _found[i - 1].Lift >= 0);
            Vector3 back = Flat(before - place);
            Vector3 on = Flat(_found[i + 1].Position - place);
            before = place;
            if (corner.IsJump || corner.Lift >= 0 || isLanding || back.LengthSquared() < 1e-4f || on.LengthSquared() < 1e-4f)
            {
                // Where a jump or a ride starts and lands is a place to stand, not a bend.
                continue;
            }

            Vector3 away = -(Vector3.Normalize(back) + Vector3.Normalize(on));
            if (away.LengthSquared() < 0.01f)
            {
                // Hardly a bend at all.
                continue;
            }

            // A corner is on the very edge of the navmesh, where a hair either way is off it, so it starts a little way in.
            away = Vector3.Normalize(away);
            if (finder.TryFindNearest(place + away * Nudge, new Vector3(0.5f, 1, 0.5f), out long piece, out Vector3 start))
            {
                Vector3 step = away * Math.Max(extra - Nudge, 0);
                _found[i] = corner with { Position = start + step * finder.FindClearPart(piece, start, step) };
            }
        }
    }

    /// <summary>How near a crate has to be to be knocked aside, between its side and the side of whoever walks into it.</summary>
    private const float SmashReach = 0.15f;

    /// <summary>How fast a crate that is knocked aside goes, as a multiple of how fast whoever hit it was walking, and at least.</summary>
    private const float SmashSpeed = 1.5f;
    private const float LeastSmashSpeed = 4;

    /// <summary>How fast it goes upwards as well, which gets it off the ground and out of the way.</summary>
    private const float SmashLift = 2;

    /// <summary>True for what can be knocked aside: a crate, or someone on foot.</summary>
    private static bool Smashes(in Obstacle other) => other.IsCrate || other.IsBiped;

    /// <summary>
    /// Knocks aside the crates someone walks into that their actor says they smash, as
    /// a Hunter does in Halo 2: nothing is planned or steered for them, and it happens
    /// on contact. The crate is sent ahead and to whichever side of them it is on.
    /// Anyone on foot of such a size goes the same way, friend or enemy, thrown off
    /// their feet as a jump would throw them. That, and how hard, is ours. If the
    /// actor has a trample damage they are hurt by it as they are thrown, once each
    /// time, since nobody on the way up is thrown again.
    /// </summary>
    /// <param name="wanted">The way they are walking, level and 1 long.</param>
    /// <param name="trample">Done to anyone on foot who is knocked aside, or null for nothing.</param>
    private void Smash(DatumHandle walker, BipedTag tag, Vector3 feet, Vector3 wanted, float speed, AiSize smash, DamageEffectTag? trample)
    {
        var right = new Vector3(-wanted.Z, 0, wanted.X);
        for (int i = 0; i < _obstacleCount; i++)
        {
            ref readonly Obstacle other = ref _obstacles[i];
            Vector3 to = other.Position - feet;
            Vector3 flat = Flat(to);
            if (!Smashes(other) || other.Handle == walker || !AiSizes.IsAtMost(other.Size, smash)
                || flat.Length() - tag.Radius - other.Radius > SmashReach || Vector3.Dot(flat, wanted) <= 0
                || to.Y - other.HalfHeight > tag.Size.Y || to.Y + other.HalfHeight < 0)
            {
                continue;
            }

            Vector3 away = Vector3.Normalize(wanted + right * (Vector3.Dot(flat, right) >= 0 ? 0.7f : -0.7f));
            float fast = Math.Max(speed * SmashSpeed, LeastSmashSpeed);
            Vector3 knock = away * fast + new Vector3(0, SmashLift, 0);
            if (other.IsBiped)
            {
                BipedData body = _world.Bipeds.Get(other.Handle);
                if (body.IsOnGround != 0 && !body.IsSeated && Vector3.Dot(body.Velocity, away) < fast / 2)
                {
                    _world.Bipeds.Launch(other.Handle, knock);
                    if (trample is not null)
                    {
                        Damage.Apply(_world, other.Handle, new DamageHit
                        {
                            Effect = trample,
                            Amount = Damage.Pick(_world, trample, 1),
                            Push = away * trample.Push,
                            Point = other.Position,
                            Attacker = walker,
                            Team = _world.Bipeds.FindTeam(walker),
                        });
                    }
                }

                continue;
            }

            (Vector3 velocity, Vector3 spin) = _world.Physics.GetVelocity(other.Handle);
            if (Vector3.Dot(velocity, away) < fast / 2)
            {
                // Not on its way already: one that was just hit is left to fly.
                _world.Physics.SetVelocity(other.Handle, knock, spin);
            }
        }
    }

    private void CheckProgress(ref WalkData walk, Vector3 feet)
    {
        if (_world.Tick >= walk.NextCheck)
        {
            walk.IsStuck = Flat(feet - _world.At(walk.LastPlace)).Length() < 0.3f ? 1 : 0;
            walk.LastPlace = _world.Keep(feet);
            walk.NextCheck = _world.Tick + EngineInfo.ToTicks(SecondsBetweenChecks);
        }
    }

    // ---- Flying ----

    /// <summary>How near a place a flyer's feet have to come to count as there.</summary>
    private const float CloseEnoughFlying = 0.35f;

    /// <summary>How many seconds of flying ahead a flyer looks for something in its way.</summary>
    private const float FlightLookAhead = 0.6f;

    /// <summary>
    /// The ways a flyer tries to go round something, as pairs: how far up, then how far to
    /// the right, to lean off its line, as a share of going straight on. Made with the
    /// system and never changed: a static table would be made in the middle of a tick, the
    /// first time it is needed, and a span of constants costs memory at every read in a debug build.
    /// </summary>
    private readonly float[] _waysRound =
        [0.7f, 0, 0, 0.7f, 0, -0.7f, -0.7f, 0, 2.7f, 0, 0, 2.7f, 0, -2.7f, -2.7f, 0];

    /// <summary>
    /// True if nothing is in the way of a flyer between two places for its feet. Balls
    /// as wide as it is are swept along the line, one above another to its height.
    /// </summary>
    /// <param name="target">Scenery for what never moves out of the way, Solid for everything.</param>
    private bool IsClearFlight(DatumHandle biped, BipedTag tag, Vector3 from, Vector3 to, RayTarget target = RayTarget.Scenery)
    {
        Vector3 step = to - from;
        float distance = step.Length();
        if (distance < 0.01f)
        {
            return true;
        }

        // A little narrower than it is, so that skimming a floor or a wall is not hitting it.
        float radius = Math.Min(tag.Radius, tag.Size.Y / 2);
        int balls = Math.Clamp((int)MathF.Ceiling(tag.Size.Y / (2 * radius)), 1, 3);
        for (int i = 0; i < balls; i++)
        {
            float height = balls == 1 ? tag.Size.Y / 2 : radius + (tag.Size.Y - 2 * radius) * i / (balls - 1);
            if (RayCaster.Cast(_world, from + new Vector3(0, height, 0), step / distance, distance, target, radius * 0.9f, ignore: biped) is not null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// True if a flyer could get somewhere from where it is: straight there, or by one
    /// of the level's flight hints. This is the test that keeps flyers from choosing
    /// firing positions they would only fly into a wall on the way to.
    /// </summary>
    /// <param name="entry">The flight hint named as the way in to there, and the point to leave it at, each -1 for any.</param>
    internal bool CanFlyTo(DatumHandle biped, Vector3 goal, (int Hint, int Point) entry)
    {
        var tag = (BipedTag)_world.Objects.GetDefinition(biped);
        Vector3 feet = _world.Objects.Get(biped).Position - new Vector3(0, tag.Size.Y / 2, 0);
        Span<Vector3> route = stackalloc Vector3[WalkCorners.Count];
        // Where a level names the hint to come in by, that is the way in, and nothing else will do.
        return IsClearFlight(biped, tag, feet, goal) || FindHintRoute(biped, tag, feet, goal, entry, route, out _) > 0
            || (entry.Hint < 0 && TryFindWayPast(biped, tag, feet, goal, out _));
    }

    /// <summary>The ways a flyer looks for a place to go round something: above first, then to each side, then below, and the diagonals.</summary>
    private readonly float[] _sidesToPass = [1, 0, 0, 1, 0, -1, -1, 0, 0.7f, 0.7f, 0.7f, -0.7f, -0.7f, 0.7f, -0.7f, -0.7f];

    /// <summary>How far out from what is in the way a flyer looks for a place to go round it, in its own widths, nearest first.</summary>
    private readonly float[] _widthsToPass = [1.5f, 3, 5];

    /// <summary>
    /// Finds one place to fly by so as to get past something that is in the straight
    /// line: a pillar, a corner, a beam. It looks around where the line is first
    /// blocked, a little way out and then further, for a place with a clear line to it
    /// and a clear line on from it. That is one turn and no more, so it squeezes past
    /// what stands alone and does not find a way through a maze: for that a level has
    /// flight hints, which are tried first. This is ours. Halo's flyers have hints and
    /// avoidance, and this is avoidance that looks a little further.
    /// </summary>
    /// <param name="from">Where its feet are.</param>
    /// <param name="by">Where its feet should pass.</param>
    private bool TryFindWayPast(DatumHandle biped, BipedTag tag, Vector3 from, Vector3 goal, out Vector3 by)
    {
        by = default;
        Vector3 step = goal - from;
        float distance = step.Length();
        Vector3 middle = new(0, tag.Size.Y / 2, 0);
        if (distance < 0.5f
            || RayCaster.Cast(_world, from + middle, step / distance, distance, RayTarget.Scenery, tag.Radius * 0.9f, ignore: biped) is not RayHit blocked)
        {
            return false;
        }

        Vector3 direction = step / distance;
        Vector3 right = Vector3.Cross(direction, Vector3.UnitY);
        right = right.LengthSquared() < 0.01f ? Vector3.UnitX : Vector3.Normalize(right);
        Vector3 up = Vector3.Cross(right, direction);
        float width = Math.Max(tag.Radius * 2, tag.Size.Y);
        Vector3 at = from + direction * blocked.Distance;
        for (int far = 0; far < _widthsToPass.Length; far++)
        {
            for (int side = 0; side < _sidesToPass.Length; side += 2)
            {
                Vector3 place = at + (up * _sidesToPass[side] + right * _sidesToPass[side + 1]) * (width * _widthsToPass[far]);
                if (IsClearFlight(biped, tag, from, place) && IsClearFlight(biped, tag, place, goal))
                {
                    by = place;
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// The flight hint a flyer has to come in by to get somewhere, if that is the firing
    /// position its actor is headed for and the position's group names one.
    /// </summary>
    private (int Hint, int Point) FindEntry(DatumHandle biped, Vector3 goal)
    {
        ref readonly Actors.ActorData actor = ref _world.State.Actors.Items[_world.Objects.Get(biped).Details.Index];
        if (!actor.IsActive || actor.Encounter == 0 || actor.Position == 0)
        {
            return (-1, -1);
        }

        Encounter encounter = _world.Level.Encounters[actor.Encounter - 1].Source;
        return actor.Position <= encounter.FiringPositions.Count
            && Vector3.Distance(_world.At(encounter.FiringPositions[actor.Position - 1]), goal) < 0.01f
            ? encounter.FindFlightEntry(encounter.FiringPositions[actor.Position - 1].GroupIndex)
            : (-1, -1);
    }

    /// <summary>
    /// Finds a way along one of the level's flight hints, as in Halo 2 and 3: onto it at
    /// a point the flyer can fly straight to, along the list, and off at a point with a
    /// clear line to where it is going. Nothing is searched: each hint is tried by
    /// itself, and the shortest way wins. Returns how many places the way has, the goal
    /// last, or 0 if no hint serves.
    /// </summary>
    /// <param name="entry">The one hint to use and the point to leave it at, each -1 for any.</param>
    /// <param name="isWhole">False if the way has more places than fit, and has to be found again further along.</param>
    private int FindHintRoute(
        DatumHandle biped, BipedTag tag, Vector3 from, Vector3 goal, (int Hint, int Point) entry, Span<Vector3> route, out bool isWhole)
    {
        TagBlock<FlightHint> hints = _world.Level.Scenario.FlightHints;
        Span<float> on = stackalloc float[ScenarioTag.MaxFlightHintPoints];
        Span<float> off = stackalloc float[ScenarioTag.MaxFlightHintPoints];
        Span<float> along = stackalloc float[ScenarioTag.MaxFlightHintPoints];
        (int best, int bestOn, int bestOff, float bestLength) = (-1, 0, 0, float.MaxValue);
        for (int h = 0; h < hints.Count; h++)
        {
            if (entry.Hint >= 0 && entry.Hint < hints.Count && h != entry.Hint)
            {
                continue;
            }

            // How far it is to each point it can get onto, from each point it can get off at, and along the list to each.
            TagBlock<FlightPoint> points = hints[h].Points;
            int count = Math.Min(points.Count, ScenarioTag.MaxFlightHintPoints);
            for (int i = 0; i < count; i++)
            {
                Vector3 point = points[i].Position;
                on[i] = IsClearFlight(biped, tag, from, point) ? Vector3.Distance(from, point) : float.NaN;
                bool mayLeave = entry.Hint != h || entry.Point < 0 || entry.Point >= count || entry.Point == i;
                off[i] = mayLeave && IsClearFlight(biped, tag, point, goal) ? Vector3.Distance(point, goal) : float.NaN;
                along[i] = i == 0 ? 0 : along[i - 1] + Vector3.Distance(points[i - 1].Position, point);
            }

            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count && !float.IsNaN(on[i]); j++)
                {
                    float length = on[i] + MathF.Abs(along[j] - along[i]) + off[j];
                    if (length < bestLength)
                    {
                        (best, bestOn, bestOff, bestLength) = (h, i, j, length);
                    }
                }
            }
        }

        isWhole = true;
        if (best < 0)
        {
            return 0;
        }

        int places = 0;
        int way = bestOff >= bestOn ? 1 : -1;
        for (int i = bestOn; i != bestOff + way; i += way)
        {
            if (places == route.Length - 1)
            {
                isWhole = false;
                return places;
            }

            route[places++] = hints[best].Points[i].Position;
        }

        route[places++] = goal;
        return places;
    }

    /// <summary>
    /// Flies a biped to where it was told to go, as decided: straight at it, with no
    /// navmesh and no search. If the straight line is blocked it goes by a flight hint,
    /// or failing that round whatever is in the way, if one turn will do it.
    /// On the way it looks a little ahead, and at eight ways round if something is
    /// there. The controls do all of it, so a flyer can do nothing a
    /// player flying one could not.
    /// </summary>
    private void Fly(ref WalkData walk, ref BipedData biped, BipedTag tag)
    {
        Vector3 feet = _world.Objects.Get(biped.Object).Position - new Vector3(0, tag.Size.Y / 2, 0);
        CheckProgress(ref walk, feet);
        if (_world.Tick >= walk.LastProgress + EngineInfo.ToTicks(SecondsToGiveUp))
        {
            Finish(ref walk, ref biped, WalkState.GaveUp);
            return;
        }

        if (_world.Tick >= walk.NextSearch || walk.CornerCount == 0)
        {
            // The way is found afresh once a second, in case something has moved into it or out of it.
            walk.NextSearch = _world.Tick + EngineInfo.ToTicks(SecondsBetweenSearches);
            Vector3 goal = _world.At(walk.Goal);
            Span<Vector3> route = stackalloc Vector3[WalkCorners.Count];
            int count = 0;
            bool isWhole = true;
            if (!IsClearFlight(biped.Object, tag, feet, goal))
            {
                (int Hint, int Point) entry = FindEntry(biped.Object, goal);
                count = FindHintRoute(biped.Object, tag, feet, goal, entry, route, out isWhole);
                if (count == 0 && entry.Hint < 0 && TryFindWayPast(biped.Object, tag, feet, goal, out Vector3 by))
                {
                    // No hint serves, but there is room to go round whatever is in the way.
                    (route[0], route[1], count, isWhole) = (by, goal, 2, true);
                }
            }

            if (count == 0)
            {
                // Straight at it. If that is blocked and no hint serves, it tries all the same, and gives up if it gets nowhere.
                (route[0], count) = (goal, 1);
            }

            for (int i = 0; i < WalkCorners.Count; i++)
            {
                walk.Corners[i] = i < count ? new WalkCorner { Position = _world.Keep(route[i]) } : default;
            }

            // A different way is a different length, so how far it has got is counted afresh.
            walk.Remaining = count == walk.CornerCount ? walk.Remaining : float.MaxValue;
            (walk.CornerCount, walk.NextCorner, walk.End) = (count, 0, isWhole ? PathEnd.Goal : PathEnd.More);
        }

        Vector3 to = _world.At(walk.Corners[walk.NextCorner].Position) - feet;
        while (to.Length() < CloseEnoughFlying)
        {
            if (walk.NextCorner == walk.CornerCount - 1)
            {
                if (walk.End == PathEnd.More)
                {
                    (walk.CornerCount, walk.NextCorner, walk.NextSearch) = (0, 0, _world.Tick);
                    return;
                }

                biped.MoveUp = 0;
                Finish(ref walk, ref biped, WalkState.Arrived);
                return;
            }

            walk.NextCorner++;
            to = _world.At(walk.Corners[walk.NextCorner].Position) - feet;
        }

        // It is getting somewhere as long as it gets nearer.
        float distance = to.Length();
        float left = distance;
        for (int i = walk.NextCorner; i < walk.CornerCount - 1; i++)
        {
            left += Vector3.Distance(_world.At(walk.Corners[i].Position), _world.At(walk.Corners[i + 1].Position));
        }

        if (left < walk.Remaining - 0.5f)
        {
            (walk.Remaining, walk.LastProgress) = (left, _world.Tick);
        }

        // Slower into the last place, so as not to fly past it.
        bool isLast = walk.NextCorner == walk.CornerCount - 1 && walk.End != PathEnd.More;
        float speed = tag.FlyingMaxVelocity * (isLast ? Math.Clamp(distance / 1.5f, 0.2f, 1) : 1);
        Vector3 direction = FindWayRound(biped, tag, feet, to / distance, Math.Min(distance, Math.Max(speed * FlightLookAhead, 1.5f)));
        Vector3 wanted = direction * speed;
        var flat = new Vector3(direction.X, 0, direction.Z);
        if (walk.KeepsFacing == 0 && flat.LengthSquared() > 0.01f)
        {
            BipedSystem.Turn(ref biped, tag, MathF.Atan2(-flat.X, -flat.Z), 0);
        }

        // The stick is relative to where it is facing, which may not be where it is going.
        (float sin, float cos) = MathF.SinCos(biped.Yaw);
        float sideways = Math.Max(tag.FlyingMaxSidestepVelocity, 0.01f);
        biped.Move = new Vector2(
            Math.Clamp((wanted.X * cos - wanted.Z * sin) / sideways, -1, 1),
            Math.Clamp((-wanted.X * sin - wanted.Z * cos) / Math.Max(tag.FlyingMaxVelocity, 0.01f), -1, 1));
        biped.MoveUp = Math.Clamp(wanted.Y / sideways, -1, 1);
    }

    /// <summary>
    /// Which way a flyer should head to go the way it wants without flying into
    /// something: the way it wants, if that is clear as far as it looks, and otherwise
    /// the first clear one of eight ways round, over the top first.
    /// </summary>
    private Vector3 FindWayRound(in BipedData biped, BipedTag tag, Vector3 feet, Vector3 direction, float look)
    {
        if (IsClearFlight(biped.Object, tag, feet, feet + direction * look, RayTarget.Solid))
        {
            return direction;
        }

        Vector3 right = Vector3.Cross(direction, Vector3.UnitY);
        right = right.LengthSquared() < 0.01f ? Vector3.UnitX : Vector3.Normalize(right);
        Vector3 up = Vector3.Cross(right, direction);
        for (int pair = 0; pair < _waysRound.Length; pair += 2)
        {
            (float upward, float rightward) = (_waysRound[pair], _waysRound[pair + 1]);
            Vector3 way = Vector3.Normalize(direction + up * upward + right * rightward);
            if (IsClearFlight(biped.Object, tag, feet, feet + way * look, RayTarget.Solid))
            {
                return way;
            }
        }

        return direction;
    }

    // ---- Taking a lift ----

    private static bool IsAtRest(in DeviceData device) => device.Speed == 0 && device.Position == device.DesiredPosition;

    /// <summary>The middle of the top of a platform, where it is now.</summary>
    private Vector3 FindDeck(DatumHandle lift)
    {
        ObjectData body = _world.Objects.Get(lift);
        var tag = (DeviceMachineTag)_world.Objects.GetDefinition(lift);
        return body.Position + Vector3.Transform(new Vector3(0, tag.Size.Y / 2, 0), body.Rotation);
    }

    /// <summary>Where a lift lets people off at the end it is nearest to, if the navmesh has it as one that people take.</summary>
    private bool TryFindStep(DatumHandle lift, out Vector3 step)
    {
        step = default;
        int placement = _world.Objects.Get(lift).Placement;
        foreach ((int machine, Vector3 shut, Vector3 open) in _lifts)
        {
            if (placement >= 0 && _world.Level.FindMachinePlacement(machine) == placement)
            {
                step = _world.Devices.Get(lift).Position < 0.5f ? shut : open;
                return true;
            }
        }

        return false;
    }

    private bool IsAnyoneOn(DatumHandle lift)
    {
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
            if (!other.IsDead && !other.IsSeated && Frames.FindUnder(_world, _world.Objects.Get(other.Object).Position) == lift)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Begins taking the lift that the corner just reached leads onto. False if the lift is not there.</summary>
    private bool StartRide(ref WalkData walk, Vector3 feet)
    {
        int placement = _world.Level.FindMachinePlacement(walk.Corners[walk.NextCorner].Lift - 1);
        DatumHandle lift = placement < 0 ? DatumHandle.None : _world.Objects.FindPlaced(placement);
        if (lift.IsNone || !_world.Devices.IsDevice(lift) || walk.NextCorner + 1 >= walk.CornerCount)
        {
            return false;
        }

        // Whichever end of its travel is nearer is the end this is, and the other is where it is going.
        DeviceData device = _world.Devices.Get(lift);
        var tag = (DeviceMachineTag)_world.Objects.GetDefinition(lift);
        Vector3 open = device.Home + Vector3.Transform(DeviceSystem.FindOffset(tag, 1), device.HomeRotation);
        bool isAtShutEnd = Vector3.DistanceSquared(feet, device.Home) <= Vector3.DistanceSquared(feet, open);
        (walk.Ride, walk.RideLift, walk.RideStart, walk.RideTo) = (RideStage.Waiting, lift, _world.Tick, isAtShutEnd ? 1 : 0);
        return true;
    }

    /// <summary>
    /// Takes a lift, by the steps Halo 2's design gives a lift link. It waits beside the
    /// lift, sending for it if it is at the other end with nobody on it, which stands in
    /// for pressing a button. When the lift is here and still, it walks to the middle and
    /// sends it. It stands there until the lift stops at the far end, and walks off to
    /// the next corner. Anyone else who is aboard when it sets off rides too.
    /// </summary>
    private void UpdateRide(ref WalkData walk, ref BipedData biped, BipedTag tag, Vector3 feet)
    {
        DatumHandle lift = walk.RideLift;
        if (!_world.Devices.IsDevice(lift) || _world.Tick > walk.RideStart + EngineInfo.ToTicks(SecondsToRide))
        {
            Finish(ref walk, ref biped, WalkState.GaveUp);
            return;
        }

        DeviceData device = _world.Devices.Get(lift);
        float here = 1 - walk.RideTo;
        bool isAtRest = IsAtRest(device);
        bool isOnIt = biped.IsOnGround != 0 && Frames.FindUnder(_world, feet) == lift;
        Vector3 toDeck = Flat(FindDeck(lift) - feet);
        Vector3 middle = feet + new Vector3(0, tag.Size.Y / 2, 0);
        bool canUse = (tag.Flags & BipedFlags.CannotUseSwitches) == 0;
        walk.LastProgress = _world.Tick;
        switch (walk.Ride)
        {
            case RideStage.Waiting:
                if (isAtRest && device.Position == here)
                {
                    walk.Ride = RideStage.Boarding;
                }
                else if (isAtRest && device.Power > 0 && !IsAnyoneOn(lift))
                {
                    // Press the button for it, going over to the switch if that is a few steps away. A lift
                    // that has no switches is sent for just by standing here. One that has them comes only
                    // for a switch, so with none that would bring it, there is nothing to do but wait.
                    DatumHandle control = canUse ? _world.Devices.FindSwitch(lift, here, middle, SwitchSearch) : DatumHandle.None;
                    Vector3 toSwitch = control.IsNone ? Vector3.Zero : _world.Objects.Get(control).Position - middle;
                    if (control.IsNone)
                    {
                        if (!_world.Devices.HasSwitch(lift))
                        {
                            _world.Devices.SetPosition(lift, here, isImmediate: false);
                        }
                    }
                    else if (toSwitch.Length() < DeviceSystem.UseReach)
                    {
                        _world.Devices.Use(control);
                    }
                    else if (Flat(toSwitch).Length() > 0.01f)
                    {
                        Steer(ref biped, tag, Vector3.Normalize(Flat(toSwitch)), tag.RunSpeed * 0.6f, walk.KeepsFacing != 0);
                        break;
                    }
                }

                // It waits where the path brought it, and goes back there if it left to use a switch.
                Vector3 back = Flat(_world.At(walk.Corners[walk.NextCorner].Position) - feet);
                if (back.Length() > CloseEnough)
                {
                    Steer(ref biped, tag, back / back.Length(), tag.RunSpeed * Math.Clamp(back.Length() / 0.8f, 0.3f, 0.6f), walk.KeepsFacing != 0);
                }
                else
                {
                    Face(ref biped, tag, toDeck, walk.KeepsFacing != 0);
                }

                break;

            case RideStage.Boarding:
                if (isOnIt && device.DesiredPosition == walk.RideTo && device.Position != walk.RideTo)
                {
                    // Someone else sent it, and this one is aboard.
                    walk.Ride = RideStage.Riding;
                }
                else if (!isAtRest || device.Position != here)
                {
                    // It left without this one, which goes back to waiting unless it is being carried off.
                    walk.Ride = isOnIt ? RideStage.Riding : RideStage.Waiting;
                }
                else
                {
                    // It stands in the middle, or if a switch beside the lift would send it, where it can reach that.
                    Vector3 toStand = Flat((canUse ? FindStand(lift, walk.RideTo, tag.Size.Y / 2) : FindDeck(lift)) - feet);
                    if (isOnIt && toStand.Length() < AboardWithin)
                    {
                        // If it cannot send the lift, it stays aboard in case someone else does.
                        walk.Ride = Send(lift, walk.RideTo, middle, canUse) ? RideStage.Riding : RideStage.Boarding;
                    }
                    else if (toStand.Length() > 0.001f)
                    {
                        Steer(ref biped, tag, toStand / toStand.Length(), tag.RunSpeed * Math.Clamp(toStand.Length() / 0.8f, 0.3f, 1), walk.KeepsFacing != 0);
                    }
                }

                break;

            case RideStage.Riding:
                if (!isOnIt && biped.IsOnGround != 0)
                {
                    // It has been knocked off, and starts again from wherever it is.
                    walk.Ride = RideStage.None;
                    (walk.CornerCount, walk.NextCorner, walk.NextSearch) = (0, 0, _world.Tick);
                }
                else if (isAtRest && device.Position == walk.RideTo)
                {
                    walk.Ride = RideStage.Leaving;
                }
                else if (isAtRest && isOnIt && device.Power > 0)
                {
                    // It turned back from someone in its way, or went back by itself. Send it again.
                    Send(lift, walk.RideTo, middle, canUse);
                }

                break;

            case RideStage.Leaving:
                Vector3 to = _world.At(walk.Corners[walk.NextCorner + 1].Position) - feet;
                if (isOnIt && device.Position != walk.RideTo)
                {
                    // It set off again before this one was off it.
                    walk.Ride = RideStage.Riding;
                }
                else if (Flat(to).Length() < CloseEnough || (!isOnIt && biped.IsOnGround != 0))
                {
                    // Off it. The rest of the way is found afresh from here.
                    walk.Ride = RideStage.None;
                    (walk.CornerCount, walk.NextCorner, walk.NextSearch) = (0, 0, _world.Tick);
                }
                else
                {
                    Steer(ref biped, tag, Flat(to) / Flat(to).Length(), tag.RunSpeed * Math.Clamp(Flat(to).Length() / 0.8f, 0.3f, 1), walk.KeepsFacing != 0);
                }

                break;
        }
    }

    /// <summary>
    /// Sends a lift to one of its ends as someone standing on it would. A lift with no
    /// switches goes just for their being there. One that has switches goes only for
    /// a switch that would send it, within their reach. False if it could not be sent.
    /// </summary>
    /// <param name="canUse">False for someone who never works a switch.</param>
    private bool Send(DatumHandle lift, float wanted, Vector3 middle, bool canUse)
    {
        if (!_world.Devices.HasSwitch(lift))
        {
            return _world.Devices.SetPosition(lift, wanted, isImmediate: false);
        }

        DatumHandle control = canUse ? _world.Devices.FindSwitch(lift, wanted, middle, DeviceSystem.UseReach) : DatumHandle.None;
        return !control.IsNone && _world.Devices.Use(control);
    }

    /// <summary>
    /// Tells the path search which lifts someone cannot take, so that no way is planned
    /// by them: one that is gone or has no power, and one worked by switches if they
    /// never work a switch or none of its switches has power. A driver takes none.
    /// </summary>
    private void CloseLifts(PathFinder finder, bool canUse, bool isDriver)
    {
        int count = 0;
        foreach ((int machine, _, _) in _lifts)
        {
            int placement = _world.Level.FindMachinePlacement(machine);
            DatumHandle lift = placement < 0 ? DatumHandle.None : _world.Devices.FindPlaced(placement);
            bool isClosed = isDriver || lift.IsNone || _world.Devices.Get(lift).Power <= 0
                || (_world.Devices.HasSwitch(lift) && (!canUse || !_world.Devices.HasSwitch(lift, mustWork: true)));
            if (isClosed && count < _closedLifts.Length)
            {
                _closedLifts[count++] = machine;
            }
        }

        finder.SetClosedLifts(_closedLifts.AsSpan(0, count));
    }

    /// <summary>
    /// Where on a lift someone stands to send it: the place on its top nearest a switch
    /// that would send it and can be reached from there, or with no such switch, its middle.
    /// </summary>
    /// <param name="halfHeight">Half the height of whoever it is, since a switch is reached from their middle.</param>
    private Vector3 FindStand(DatumHandle lift, float wanted, float halfHeight)
    {
        Vector3 deck = FindDeck(lift);
        ObjectData body = _world.Objects.Get(lift);
        var tag = (DeviceMachineTag)_world.Objects.GetDefinition(lift);
        DatumHandle control = _world.Devices.FindSwitch(lift, wanted, deck + new Vector3(0, halfHeight, 0), SwitchSearch);
        if (control.IsNone)
        {
            return deck;
        }

        return TryFindStand(body.Position, body.Rotation, tag.Size, _world.Objects.Get(control).Position, halfHeight, out Vector3 stand) ? stand : deck;
    }

    /// <summary>
    /// The place on a platform's top nearest a switch, a little in from the edge, if
    /// someone standing there could reach the switch. The bake asks this too, to say
    /// when a lift has switches that nobody on it could use.
    /// </summary>
    /// <param name="middle">The middle of the platform.</param>
    /// <param name="halfHeight">Half the height of whoever it is, since a switch is reached from their middle.</param>
    internal static bool TryFindStand(Vector3 middle, Quaternion rotation, Vector3 size, Vector3 control, float halfHeight, out Vector3 stand)
    {
        Vector3 local = Vector3.Transform(control - middle, Quaternion.Conjugate(rotation));
        float alongX = Math.Max(size.X / 2 - DeckEdge, 0);
        float alongZ = Math.Max(size.Z / 2 - DeckEdge, 0);
        var onDeck = new Vector3(Math.Clamp(local.X, -alongX, alongX), size.Y / 2, Math.Clamp(local.Z, -alongZ, alongZ));
        stand = middle + Vector3.Transform(onDeck, rotation);
        return Vector3.Distance(stand + new Vector3(0, halfHeight, 0), control) < DeviceSystem.UseReach - 0.2f;
    }

    // ---- Opening a door that is in the way ----

    /// <summary>
    /// Looks for a switch that would open a shut door and so give a shorter way than
    /// the one there is, and a path to where the switch can be reached. Each is judged
    /// by the walk to the switch, the walk on from there with that door open, and
    /// what using a switch costs. Of several, the shortest. This is our own: in Halo
    /// only a player works a switch. Leaves the path's corners in the list of found ones.
    /// </summary>
    /// <param name="direct">How long the way is without any switch, or the largest number if there is none.</param>
    private bool TryFindErrand(
        PathFinder finder, long piece, Vector3 start, long goalPiece, Vector3 goal, float halfHeight, float direct,
        out DatumHandle control, out DatumHandle door, out FoundPath path)
    {
        (control, door, path) = (DatumHandle.None, DatumHandle.None, default);
        (long bestPiece, Vector3 bestStand, float bestLength) = (0, default, direct);
        int doorCount = _world.Devices.ListSwitchedDoors(_doors);
        for (int i = 0; i < doorCount; i++)
        {
            int switchCount = _world.Devices.ListSwitches(_doors[i], 1, _switches);
            for (int j = 0; j < switchCount; j++)
            {
                // Somewhere to stand by the switch, near enough to use it.
                Vector3 at = _world.Objects.Get(_switches[j]).Position;
                if (!finder.TryFindNearest(at, new Vector3(1.2f, 2, 1.2f), out long standPiece, out Vector3 stand)
                    || Vector3.Distance(stand + new Vector3(0, halfHeight, 0), at) >= DeviceSystem.UseReach)
                {
                    continue;
                }

                FoundPath there = finder.Find(piece, start, standPiece, stand, _found);
                if (!there.Reaches || there.Length + SwitchCost >= bestLength)
                {
                    continue;
                }

                // The way on from the switch, as it will be once this door is out of the way.
                int others = 0;
                for (int k = 0; k < _blockCount; k++)
                {
                    if (_blockOwners[k] != _doors[i])
                    {
                        _otherBlocks[others++] = _blocks[k];
                    }
                }

                finder.SetBlocks(_otherBlocks.AsSpan(0, others));
                FoundPath onward = finder.Find(standPiece, stand, goalPiece, goal, _found);
                finder.SetBlocks(_blocks.AsSpan(0, _blockCount));
                if (onward.Reaches && there.Length + onward.Length + SwitchCost < bestLength)
                {
                    (control, door, bestPiece, bestStand, bestLength) = (_switches[j], _doors[i], standPiece, stand, there.Length + onward.Length + SwitchCost);
                }
            }
        }

        if (control.IsNone)
        {
            return false;
        }

        path = finder.Find(piece, start, bestPiece, bestStand, _found);
        return true;
    }

    /// <summary>Turns to face a direction without going anywhere.</summary>
    private static void Face(ref BipedData biped, BipedTag tag, Vector3 direction, bool keepsFacing)
    {
        if (!keepsFacing && direction.LengthSquared() > 0.0001f)
        {
            BipedSystem.Turn(ref biped, tag, MathF.Atan2(-direction.X, -direction.Z), 0);
        }
    }

    // ---- Jumping ----

    /// <summary>
    /// Makes room at a jump for someone coming the other way. Two that met at the same jump used to jump
    /// into each other, or stand where the other meant to land, until both gave up. Now whoever is about
    /// to take off where someone else is about to land steps to one side and waits for them to come down
    /// and move on. Whoever started first goes first, and of two that start on the same tick, the one
    /// earlier among the bipeds. This is this engine's own rule.
    /// </summary>
    /// <returns>True if it is waiting, and must not go on to the jump this tick.</returns>
    private bool GiveWayAtJump(PathFinder finder, ref WalkData walk, ref BipedData biped, BipedTag tag, Vector3 feet)
    {
        const float Near = 3;
        const float SameSpot = 1.2f;
        const float Aside = 1.4f;
        Vector3 start = _world.At(walk.Corners[walk.NextCorner].Position);
        if (Flat(start - feet).Length() > Near)
        {
            return false;
        }

        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly WalkData other = ref Walks[details.Index];
            ref readonly BipedData jumper = ref _world.State.Bipeds.Get(details);
            if (jumper.Object == biped.Object || other.State != WalkState.Walking || other.Jump == JumpStage.None
                || other.NextCorner + 1 >= other.CornerCount)
            {
                continue;
            }

            Vector3 landing = _world.At(other.Corners[other.NextCorner + 1].Position);
            if (Flat(landing - start).Length() > SameSpot || MathF.Abs(landing.Y - start.Y) > tag.Size.Y / 2)
            {
                continue;
            }

            // Step off their line, to whichever side it is already on, if there is ground there.
            Vector3 line = Flat(start - _world.Objects.Get(jumper.Object).Position);
            line = line.LengthSquared() < 1e-4f ? Vector3.UnitX : Vector3.Normalize(line);
            var side = new Vector3(-line.Z, 0, line.X);
            side *= Vector3.Dot(feet - start, side) >= 0 ? 1 : -1;
            var reach = new Vector3(0.3f, 1, 0.3f);
            if (finder.TryFindNearest(start + side * Aside, reach, out _, out Vector3 place)
                || finder.TryFindNearest(start - side * Aside, reach, out _, out place))
            {
                Vector3 to = Flat(place - feet);
                if (to.Length() > 0.25f)
                {
                    Steer(ref biped, tag, Vector3.Normalize(to), tag.RunSpeed * 0.6f, walk.KeepsFacing != 0);
                }
            }

            // Waiting for someone is not being stuck.
            walk.LastProgress = _world.Tick;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Runs up to a jump, takes off at just the right speed to land on the next
    /// corner, and keeps correcting on the way. The controls do all of it.
    /// </summary>
    private void UpdateJump(ref WalkData walk, ref BipedData biped, BipedTag tag, Vector3 feet)
    {
        const int LongestRunUp = 20;
        const int LongestScramble = 120;
        float gravity = _world.Level.Physics.Gravity;
        Vector3 to = _world.At(walk.Corners[walk.NextCorner + 1].Position) - feet;
        float distance = Flat(to).Length();
        Vector3 direction = distance < 0.001f ? Vector3.Zero : Flat(to) / distance;
        bool isOnGround = biped.IsOnGround != 0;
        bool isLow = to.Y > tag.StepHeight;
        bool isLate = _world.Tick > walk.JumpStart + LongestScramble;
        if (walk.Jump == JumpStage.InAir && isOnGround && _world.Tick > walk.JumpStart + 1
            && (distance < CloseEnough || isLow || isLate))
        {
            // Landed, though not always where it meant to. Catching the edge of a ledge also counts as being
            // on the ground, so unless it fell short, it keeps going until it is safely over.
            walk.Jump = JumpStage.None;
            (walk.CornerCount, walk.NextCorner, walk.NextSearch) = (0, 0, _world.Tick);
            return;
        }

        // A hoist throws it just high enough to land on the crate, since nobody can climb. Anything else is a jump.
        var kind = (JumpKind)walk.Corners[walk.NextCorner].IsJump;
        bool isHoist = kind is JumpKind.HoistCrouch or JumpKind.HoistStand;
        float up = walk.Jump != JumpStage.RunUp ? biped.Velocity.Y : MathF.Sqrt(2 * gravity * (isHoist ? to.Y + HoistClearance : tag.JumpHeight));
        float time = Math.Max(Jumping.FindAirTime(up, to.Y, gravity), Tick);
        float speed = Math.Min(distance / time, tag.RunSpeed);
        Steer(ref biped, tag, direction, speed, walk.KeepsFacing != 0);
        if (walk.Jump == JumpStage.InAir)
        {
            return;
        }

        float along = Vector3.Dot(biped.Velocity, direction);
        float sideways = Flat(biped.Velocity - direction * along).Length();
        bool isReady = along >= speed * 0.9f && sideways < 0.5f;
        if (!isOnGround || isReady || _world.Tick >= walk.JumpStart + LongestRunUp)
        {
            if (isHoist)
            {
                _world.Bipeds.Launch(biped.Object, direction * HoistSpeed + new Vector3(0, up, 0));
                _world.Bipeds.PlayOver(biped.Object, kind == JumpKind.HoistCrouch ? AnimationAction.HoistCrouch : AnimationAction.HoistStand);
            }
            else
            {
                biped.Buttons |= PlayerButtons.Jump;
                if (kind == JumpKind.Mount)
                {
                    _world.Bipeds.PlayOver(biped.Object, AnimationAction.Mount);
                }
            }

            (walk.Jump, walk.JumpStart) = (JumpStage.InAir, _world.Tick);
        }
    }

    // ---- Working the controls ----

    private static Vector3 Flat(Vector3 value) => value with { Y = 0 };

    /// <summary>Holds the stick towards a direction, and turns to face it.</summary>
    private static void Steer(ref BipedData biped, BipedTag tag, Vector3 direction, float speed, bool keepsFacing)
    {
        if (direction == Vector3.Zero || tag.RunSpeed <= 0)
        {
            return;
        }

        if (!keepsFacing)
        {
            BipedSystem.Turn(ref biped, tag, MathF.Atan2(-direction.X, -direction.Z), 0);
        }

        // The stick is relative to where it is facing, which may not be where it is going yet.
        (float sin, float cos) = MathF.SinCos(biped.Yaw);
        var move = new Vector2(
            direction.X * cos - direction.Z * sin,
            -direction.X * sin - direction.Z * cos);
        biped.Move = move * Math.Clamp(speed / tag.RunSpeed, 0, 1);
    }

    // ---- Not walking into things ----

    /// <summary>Lists everything that moves and is worth walking around. The navmesh already knows about the rest.</summary>
    private void FindObstacles()
    {
        _obstacleCount = 0;
        AddKeepOuts();
        foreach (DatumHandle handle in _world.Objects)
        {
            ObjectData data = _world.Objects.Get(handle);
            if (data.Type == ObjectType.Vehicle)
            {
                AddVehicle(handle, data);
                continue;
            }

            if (data.Type == ObjectType.DeviceMachine && _world.Objects.GetDefinition(handle) is DeviceMachineTag { CollisionBoxes.Count: > 0 } legged)
            {
                AddLegs(handle, data, legged);
                continue;
            }

            // A switch is a post standing in the open, which the navmesh knows nothing of, so it is walked round as a crate is.
            bool isSwitch = data.Type == ObjectType.DeviceMachine
                && ((DeviceMachineTag)_world.Objects.GetDefinition(handle)).ControlType != ControlType.None;
            if ((data.Type is not (ObjectType.Crate or ObjectType.Biped) && !isSwitch)
                || (data.Type == ObjectType.Biped && _world.State.Bipeds.Get(data.Details).IsDead))
            {
                // A body is walked straight over.
                continue;
            }

            // The height of a shape that has been tipped over, and the widest circle around it.
            Vector3 size = ((IAppearance)_world.Objects.GetDefinition(handle)).Size;
            bool isBiped = data.Type == ObjectType.Biped;
            Vector3 x = Vector3.Transform(new Vector3(size.X, 0, 0), data.Rotation);
            Vector3 y = Vector3.Transform(new Vector3(0, size.Y, 0), data.Rotation);
            Vector3 z = Vector3.Transform(new Vector3(0, 0, size.Z), data.Rotation);
            float width = MathF.Abs(x.X) + MathF.Abs(y.X) + MathF.Abs(z.X);
            float depth = MathF.Abs(x.Z) + MathF.Abs(y.Z) + MathF.Abs(z.Z);
            if (_obstacleCount == _obstacles.Length)
            {
                break;
            }

            Tag definition = _world.Objects.GetDefinition(handle);
            _obstacles[_obstacleCount++] = new Obstacle(
                handle,
                data.Position,
                isBiped ? Flat(_world.State.Bipeds.Get(data.Details).Velocity) : Vector3.Zero,
                isBiped ? size.X / 2 : Math.Max(width, depth) / 2,
                (MathF.Abs(x.Y) + MathF.Abs(y.Y) + MathF.Abs(z.Y)) / 2,
                isBiped,
                Size: definition is BipedTag body ? body.AiSize : definition is CrateTag crate ? crate.AiSize : AiSize.Immobile,
                IsCrate: data.Type == ObjectType.Crate,
                Rotation: data.Rotation,
                Hints: data.Type == ObjectType.Crate && _crateHints.TryGetValue(definition, out CrateHints? hints) ? hints : null);
        }
    }

    /// <summary>
    /// A trigger volume that keeps actors out is walked round as a parked vehicle is: a row of cylinders as
    /// wide as it is, set along its length. The way is never planned through it either, but on open ground a
    /// plan is one straight line, so this is what turns someone aside. Someone inside is pushed out the
    /// nearest way, like anyone standing where a vehicle is.
    /// </summary>
    private void AddKeepOuts()
    {
        TagBlock<TriggerVolume> volumes = _world.Level.Scenario.TriggerVolumes;
        int kept = 0;
        for (int i = 0; i < volumes.Count && kept < MostKeepOuts; i++)
        {
            TriggerVolume volume = volumes[i];
            if (!volume.KeepsActorsOut)
            {
                continue;
            }

            kept++;
            Quaternion turn = Angles.ToQuaternion(volume.Rotation);
            Vector3 middle = volume.Position + Vector3.Transform(volume.Size / 2, turn);
            bool isLong = volume.Size.Z >= volume.Size.X;
            (float length, float width) = isLong ? (volume.Size.Z, volume.Size.X) : (volume.Size.X, volume.Size.Z);
            int count = Math.Clamp((int)MathF.Ceiling(length / Math.Max(width, 0.1f)), 1, 6);
            Vector3 along = Vector3.Transform(isLong ? Vector3.UnitZ : Vector3.UnitX, turn);
            for (int at = 0; at < count && _obstacleCount < _obstacles.Length; at++)
            {
                // A little wider than the box, so that its corners are covered too.
                float place = count == 1 ? 0 : (length - width) * (at / (float)(count - 1) - 0.5f);
                _obstacles[_obstacleCount++] = new Obstacle(
                    DatumHandle.None, middle + along * place, Vector3.Zero, width / 2 * KeepOutWidth, volume.Size.Y / 2, IsBiped: false, IsVehicle: true);
            }
        }
    }

    /// <summary>How much wider than itself a volume that keeps actors out is walked round as.</summary>
    private const float KeepOutWidth = 1.2f;

    /// <summary>
    /// The boxes a platform is solid as besides its own, such as a walking machine's
    /// legs, are each walked round as a vehicle is: a cylinder that moves as the machine
    /// moves, so that someone on foot keeps out of the way of a leg that is coming.
    /// Its own box is left out: it is a deck overhead, or a lift, which the navmesh or
    /// the lift's own rules deal with.
    /// </summary>
    private void AddLegs(DatumHandle handle, in ObjectData data, DeviceMachineTag tag)
    {
        DeviceData device = _world.Devices.Get(handle);
        if (device.IsSolid == 0)
        {
            return;
        }

        Vector3 velocity = Flat(_world.Devices.FindVelocity(device, tag));
        for (int i = 0; i < tag.CollisionBoxes.Count && _obstacleCount < _obstacles.Length; i++)
        {
            MachineCollisionBox box = tag.CollisionBoxes[i];
            _obstacles[_obstacleCount++] = new Obstacle(
                handle, data.Position + Vector3.Transform(box.Position, data.Rotation), velocity,
                new Vector2(box.Size.X, box.Size.Z).Length() / 2, box.Size.Y / 2, IsBiped: false, IsVehicle: true);
        }
    }

    /// <summary>
    /// A vehicle is longer than it is wide, so it is walked round as a row of cylinders
    /// as wide as it is, set along its length. They move as it does, so someone on foot
    /// keeps out of the way of one that is rolling as well as one that is parked.
    /// </summary>
    private void AddVehicle(DatumHandle handle, in ObjectData data)
    {
        Vector3 size = ((VehicleTag)_world.Objects.GetDefinition(handle)).Size;
        bool isLong = size.Z >= size.X;
        (float length, float width) = isLong ? (size.Z, size.X) : (size.X, size.Z);
        int count = Math.Clamp((int)MathF.Ceiling(length / Math.Max(width, 0.1f)), 1, 6);
        Vector3 along = Vector3.Transform(isLong ? Vector3.UnitZ : Vector3.UnitX, data.Rotation);
        Vector3 velocity = Flat(_world.Vehicles.Get(handle).Velocity);
        for (int i = 0; i < count && _obstacleCount < _obstacles.Length; i++)
        {
            // Spread so that the end ones reach just to its ends.
            float place = count == 1 ? 0 : (length - width) * (i / (float)(count - 1) - 0.5f);
            _obstacles[_obstacleCount++] = new Obstacle(handle, data.Position + along * place, velocity, width / 2, size.Y / 2, IsBiped: false, IsVehicle: true);
        }
    }

    /// <summary>
    /// Picks a way to go that does not bump into anything soon, as near as possible
    /// to the way it wants to go. Everyone prefers to pass on the same side, so two
    /// that meet head-on do not dodge into each other.
    /// </summary>
    /// <param name="wanted">A level direction, 1 long.</param>
    /// <param name="distance">How far it wants to go that way. Nothing beyond matters.</param>
    private Vector3 Avoid(
        PathFinder finder, in BipedData biped, BipedTag tag, Vector3 feet, Vector3 wanted, float speed, float distance,
        in Habits habits, out bool isCrateAhead, Vector3? stop = null)
    {
        isCrateAhead = false;
        int count = 0;
        for (int i = 0; i < _obstacleCount && count < _near.Length; i++)
        {
            ref readonly Obstacle other = ref _obstacles[i];
            Vector3 to = other.Position - feet;

            // Low things can be stepped onto, and high ones walked under. What its actor ignores or knocks aside
            // is walked straight into, as in Halo 2: the first is shoved along, and the second sent flying.
            if (other.Handle != biped.Object && Flat(to).Length() < LookAround + other.Radius
                && to.Y + other.HalfHeight > tag.StepHeight && to.Y - other.HalfHeight < tag.Size.Y
                && !AiSizes.IsAtMost(other.Size, habits.Ignore) && !(Smashes(other) && AiSizes.IsAtMost(other.Size, habits.Smash))
                && !(habits.Vaults && other.Hints is { Vault.Length: > 0 }
                    && (biped.IsOnGround == 0 || CanVault(other, tag, feet, wanted, out _, out _)))
                && !(stop is Vector3 place && IsBeside(other, place, tag.Radius)))
            {
                _near[count++] = i;
            }
        }

        if (count == 0)
        {
            return wanted;
        }

        float horizon = Math.Min(LookAhead, distance / speed);
        float straight = FindTimeToHit(feet, wanted * speed, tag.Radius, count, horizon, out int first);
        if (first >= 0)
        {
            ref readonly Obstacle crate = ref _obstacles[first];
            isCrateAhead = !crate.IsBiped && !crate.IsVehicle && straight < 0.2f && habits.Leaps(crate.Size)
                && crate.Position.Y + crate.HalfHeight - feet.Y < tag.JumpHeight - 0.1f;
        }

        if (straight >= horizon || !finder.TryFindNearest(feet, new Vector3(1, 2, 1), out long piece, out Vector3 start))
        {
            return wanted;
        }

        Vector3 best = wanted;
        float bestCost = FindCost(straight, horizon);
        for (int step = 1; step <= 6; step++)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                const float StepAngle = MathF.PI / 9;
                (float sin, float cos) = MathF.SinCos(step * side * StepAngle);
                var direction = new Vector3(wanted.X * cos + wanted.Z * sin, 0, wanted.Z * cos - wanted.X * sin);
                float cost = step * 0.12f + (side > 0 ? 0.03f : 0);
                cost += FindCost(FindTimeToHit(feet, direction * speed, tag.Radius, count, horizon, out _), horizon);
                if (cost < bestCost)
                {
                    // Only now check for walls and drops, because that takes longer. Someone too wide for the navmesh looks that much further.
                    cost += 3 * (1 - finder.FindClearPart(piece, start, direction * (1 + habits.Extra)));
                }

                if (cost < bestCost)
                {
                    (best, bestCost) = (direction, cost);
                }
            }
        }

        return best;

        static float FindCost(float time, float horizon) => time >= horizon ? 0 : 2 * (1 - time / horizon) + 0.2f;
    }

    /// <summary>
    /// True if somewhere to stand is beside a crate, inside the circle the crate is
    /// walked round as but outside the crate itself. A long crate's circle is as wide
    /// as the crate is long, and takes in ground along its sides that is free to stand
    /// on, such as the place to hide behind it. For a crate as wide as it is deep there
    /// is no such ground, so nothing changes.
    /// </summary>
    /// <param name="radius">Half the width of whoever is to stand there.</param>
    private bool IsBeside(in Obstacle other, Vector3 place, float radius)
    {
        Vector3 from = place - other.Position;
        if (!other.IsCrate || Flat(from).Length() >= other.Radius + radius + 0.1f)
        {
            return false;
        }

        Vector3 size = ((IAppearance)_world.Objects.GetDefinition(other.Handle)).Size / 2;
        Vector3 local = Vector3.Transform(from, Quaternion.Conjugate(other.Rotation));
        float room = radius * 0.9f;
        return MathF.Abs(local.X) > size.X + room || MathF.Abs(local.Z) > size.Z + room;
    }

    /// <summary>How soon something moving in a straight line touches one of the things nearby, if it does.</summary>
    private float FindTimeToHit(Vector3 from, Vector3 velocity, float radius, int count, float horizon, out int first)
    {
        float soonest = horizon;
        first = -1;
        for (int i = 0; i < count; i++)
        {
            ref readonly Obstacle other = ref _obstacles[_near[i]];
            Vector3 gap = Flat(from - other.Position);
            Vector3 closing = velocity - other.Velocity;
            float reach = radius + other.Radius + 0.1f;
            float a = closing.LengthSquared();
            float b = Vector3.Dot(gap, closing);
            float c = gap.LengthSquared() - reach * reach;
            float inside = b * b - a * c;
            if (b >= 0 || inside < 0 || a < 1e-6f)
            {
                // Moving apart, or going past.
                continue;
            }

            float time = Math.Max((-b - MathF.Sqrt(inside)) / a, 0);
            if (time < soonest)
            {
                (soonest, first) = (time, _near[i]);
            }
        }

        return soonest;
    }

    /// <summary>Something to walk around, treated as an upright cylinder.</summary>
    private readonly record struct Obstacle(
        DatumHandle Handle, Vector3 Position, Vector3 Velocity, float Radius, float HalfHeight, bool IsBiped, bool IsVehicle = false,
        AiSize Size = AiSize.Immobile, bool IsCrate = false, Quaternion Rotation = default, CrateHints? Hints = null);
}
