using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Navigation;

/// <summary>
/// Walks bipeds to places. It works their controls just as a player would, so they
/// can do nothing that a player could not.
/// </summary>
public sealed class NavigationSystem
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

    private readonly World _world;

    // Working space, filled in again every time it is used. None of it is game state.
    private readonly PathCorner[] _found = new PathCorner[WalkCorners.Count];
    private readonly Obstacle[] _obstacles = new Obstacle[GameState.MaxObjects];
    private readonly int[] _near = new int[64];
    private readonly PathBlock[] _blocks = new PathBlock[GameState.MaxDevices];
    private PathFinder? _finder;
    private int _obstacleCount;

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
    public bool WalkTo(DatumHandle biped, Vector3 place) =>
        TryFindPlace(place, out Vector3 goal) && (!_world.Actors.TrySend(biped, goal) || Walk(biped, goal));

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
        if (!_world.Bipeds.IsAlive(biped) || !TryFindPlace(place, out Vector3 goal))
        {
            return false;
        }

        ref WalkData walk = ref Find(biped);
        if (walk.State == WalkState.Walking && _world.At(walk.Goal) == goal)
        {
            // Already on the way. Scripts often ask again and again.
            return true;
        }

        // Nobody can change their mind in the middle of a jump, so that part is kept.
        int now = _world.Tick;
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
        if (walk.Jump == JumpStage.None)
        {
            walk.CornerCount = walk.NextCorner = 0;
        }

        return true;
    }

    /// <summary>Like <see cref="Stop"/>, but an actor still belongs wherever it did before.</summary>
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
        Navmesh? mesh = _world.Level.Scenario.Navmesh.Tag?.Mesh;
        if (mesh == _finder?.Navmesh)
        {
            return;
        }

        _finder = mesh is null ? null : new PathFinder(mesh);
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
                _finder?.SetBlocks(_blocks.AsSpan(0, _world.Devices.ListPathBlocks(_blocks, BlockMargin)));
                hasLooked = true;
            }

            ref BipedData biped = ref _world.State.Bipeds.Get(details);
            biped.Buttons &= ~PlayerButtons.Jump;
            biped.Move = Vector2.Zero;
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
    }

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
            if (!Search(finder, ref walk, feet))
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
            if (walk.Corners[walk.NextCorner].IsJump != 0)
            {
                // A vehicle cannot take a jump made for someone on foot.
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

        CheckProgress(ref walk, feet);
        if (_world.Tick >= walk.LastProgress + EngineInfo.ToTicks(SecondsToGiveUp))
        {
            Finish(ref walk, ref biped, WalkState.GaveUp);
            return;
        }

        if (_world.Tick >= walk.NextSearch && biped.IsOnGround != 0 && visited < SearchLimit)
        {
            if (!Search(finder, ref walk, feet))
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

        Vector3 to = _world.At(walk.Corners[walk.NextCorner].Position) - feet;
        while (Flat(to).Length() < CloseEnough && MathF.Abs(to.Y) < tag.Size.Y / 2)
        {
            if (walk.Corners[walk.NextCorner].IsJump != 0)
            {
                (walk.Jump, walk.JumpStart) = (JumpStage.RunUp, _world.Tick);
                UpdateJump(ref walk, ref biped, tag, feet);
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
        if (walk.IsStuck != 0 && isLast && distance < CloseEnoughIfBlocked)
        {
            Finish(ref walk, ref biped, walk.End == PathEnd.Goal ? WalkState.Arrived : WalkState.GaveUp);
            return;
        }

        if (distance < 0.001f)
        {
            return;
        }

        // Slow down for a stop or a jump, so as not to run past it.
        bool stops = isLast || walk.Corners[walk.NextCorner].IsJump != 0;
        float speed = tag.RunSpeed * (stops ? Math.Clamp(distance / 0.8f, 0.25f, 1) : 1);
        Vector3 direction = Avoid(finder, biped, tag, feet, Flat(to) / distance, speed, distance, out bool isCrateAhead);
        Steer(ref biped, tag, direction, speed, walk.KeepsFacing != 0);
        if (walk.IsStuck != 0 && isCrateAhead && biped.IsOnGround != 0)
        {
            biped.Buttons |= PlayerButtons.Jump;
            walk.IsStuck = 0;
        }
    }

    /// <summary>Finds a path to the goal from where a biped is now. Returns false if there can never be one.</summary>
    private bool Search(PathFinder finder, ref WalkData walk, Vector3 feet)
    {
        walk.NextSearch = _world.Tick + EngineInfo.ToTicks(SecondsBetweenSearches);
        if (!finder.TryFindNearest(_world.At(walk.Goal), new Vector3(0.5f, 1, 0.5f), out long goalPiece, out Vector3 goal))
        {
            // The level was edited, and the goal is not there any more.
            return false;
        }

        if (!finder.TryFindNearest(feet, new Vector3(1.5f, 3, 1.5f), out long piece, out Vector3 start))
        {
            // It is standing somewhere odd. Something may yet push it off.
            walk.CornerCount = walk.NextCorner = 0;
            return true;
        }

        FoundPath path = finder.Find(piece, start, goalPiece, goal, _found);
        for (int i = 0; i < path.CornerCount; i++)
        {
            walk.Corners[i] = new WalkCorner { Position = _world.Keep(_found[i].Position), IsJump = _found[i].IsJump ? 1 : 0 };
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

    private void CheckProgress(ref WalkData walk, Vector3 feet)
    {
        if (_world.Tick >= walk.NextCheck)
        {
            walk.IsStuck = Flat(feet - _world.At(walk.LastPlace)).Length() < 0.3f ? 1 : 0;
            walk.LastPlace = _world.Keep(feet);
            walk.NextCheck = _world.Tick + EngineInfo.ToTicks(SecondsBetweenChecks);
        }
    }

    // ---- Jumping ----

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

        float up = walk.Jump == JumpStage.RunUp ? MathF.Sqrt(2 * gravity * tag.JumpHeight) : biped.Velocity.Y;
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
            biped.Buttons |= PlayerButtons.Jump;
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
        foreach (DatumHandle handle in _world.Objects)
        {
            ObjectData data = _world.Objects.Get(handle);
            if (data.Type == ObjectType.Vehicle)
            {
                AddVehicle(handle, data);
                continue;
            }

            if (data.Type is not (ObjectType.Crate or ObjectType.Biped)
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

            _obstacles[_obstacleCount++] = new Obstacle(
                handle,
                data.Position,
                isBiped ? Flat(_world.State.Bipeds.Get(data.Details).Velocity) : Vector3.Zero,
                isBiped ? size.X / 2 : Math.Max(width, depth) / 2,
                (MathF.Abs(x.Y) + MathF.Abs(y.Y) + MathF.Abs(z.Y)) / 2,
                isBiped);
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
        out bool isCrateAhead)
    {
        isCrateAhead = false;
        int count = 0;
        for (int i = 0; i < _obstacleCount && count < _near.Length; i++)
        {
            ref readonly Obstacle other = ref _obstacles[i];
            Vector3 to = other.Position - feet;

            // Low things can be stepped onto, and high ones walked under.
            if (other.Handle != biped.Object && Flat(to).Length() < LookAround + other.Radius
                && to.Y + other.HalfHeight > tag.StepHeight && to.Y - other.HalfHeight < tag.Size.Y)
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
            isCrateAhead = !crate.IsBiped && !crate.IsVehicle && straight < 0.2f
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
                    // Only now check for walls and drops, because that takes longer.
                    cost += 3 * (1 - finder.FindClearPart(piece, start, direction));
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
        DatumHandle Handle, Vector3 Position, Vector3 Velocity, float Radius, float HalfHeight, bool IsBiped, bool IsVehicle = false);
}
