using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Detour.Crowd;

// Phase 7 pathfinding determinism spike. With no arguments it runs every check,
// launching itself as a fresh process for each simulation.
const int Half = 5_000, End = 10_000, Walkers = 64, Queries = 20_000;
if (args.Length > 0) return RunOne(args);

string folder = Directory.CreateTempSubdirectory("ring-nav-").FullName;
string snapshot = Path.Combine(folder, "state.bin"), baked = Path.Combine(folder, "mesh.bin");
int failures = 0;
try
{
    Console.WriteLine("Fresh processes:");
    Result a = Launch("plain");
    Console.WriteLine($"  Run A: mesh {a.Mesh[..16]}  searches {a.Searches[..16]}  state {a.State[..16]}  motion {a.Motion[..16]}");
    Console.WriteLine($"  {a.Info}");
    Check("B: snapshot at 5,000 and keep going", Launch("save") == a, true);
    Check("C: load the baked file, restore, run to 10,000", Launch("restore") == a, true);
    Check("D: run to 10,000, rewind in place, run again", Launch("rewind") == a, true);
    int same = 1;
    for (int i = 1; i < 20; i++) if (Launch("plain") == a) same++;
    Check($"A repeated: {same}/20 launches identical", same == 20, true);
    Check("A with the fully optimised compiler from the start", Launch("plain", ("DOTNET_TieredCompilation", "0")) == a, true);
    Console.WriteLine("Control (must NOT match):");
    Check("restore, then nudge one walker by 0.00001 m", Launch("nudge") == a, false);
    Console.WriteLine("For information only:");
    foreach (string feature in new[] { "EnableAVX2", "EnableHWIntrinsic" })
        Console.WriteLine($"  A with {feature} off: {(Launch("plain", ($"DOTNET_{feature}", "0")) == a ? "match" : "differs")}");
}
finally { Directory.Delete(folder, true); }

var small = new Level(40, 60);
List<(int X, int Z, byte[] Data)> tiles = small.Bake(1);
DtNavMesh mesh = small.Assemble(tiles);

Console.WriteLine("Does a search depend on the ones before it?");
string[] inOrder = Search(small, mesh, () => null, Enumerable.Range(0, Queries));
Check("each search on a brand new query object", Same(inOrder, Search(small, mesh, () => new DtNavMeshQuery(mesh), Enumerable.Range(0, Queries))), true);
Check("the same searches in reverse order", Same(inOrder, Search(small, mesh, () => null, Enumerable.Range(0, Queries).Reverse())), true);

Console.WriteLine("Baking with 8 threads:");
int moved = 0, changed = 0, odd = 0;
string expected = string.Join(' ', tiles.Select(t => $"{t.X},{t.Z}"));
var contents = tiles.ToDictionary(t => (t.X, t.Z), t => t.Data);
for (int i = 0; i < 10; i++)
{
    List<(int X, int Z, byte[] Data)> threaded = small.Bake(8);
    if (string.Join(' ', threaded.Select(t => $"{t.X},{t.Z}")) != expected) moved++;
    if (threaded.Count != tiles.Count || threaded.Any(t => !contents[(t.X, t.Z)].AsSpan().SequenceEqual(t.Data))) changed++;
    if (!Same(inOrder, Search(small, small.Assemble(threaded), () => null, Enumerable.Range(0, Queries)))) odd++;
}

Console.WriteLine($"  tiles came back in a different order in {moved}/10 bakes; their contents differed in {changed}/10; searches differed in {odd}/10");

Console.WriteLine("Memory allocated by each call once warmed up, in bytes:");
PerCall(mesh);
foreach ((string name, Level level) in new[] { ("80 m level", small), ("400 m level", new Level(200, 1500)) })
{
    var clock = Stopwatch.StartNew();
    List<(int X, int Z, byte[] Data)> data = level.Bake(1);
    double bake = clock.Elapsed.TotalSeconds;
    DtNavMesh big = level.Assemble(data);
    Console.WriteLine($"{name}: {level.Blocks.Count} blocks, {level.JumpCount} jumps, {data.Count} tiles, {Polygons(big):N0} polygons, {data.Sum(t => t.Data.Length) / 1024:N0} KB, baked in {bake:F2} s");
    Measure(level, big);
}

Crowd(small, mesh);
Console.WriteLine(failures == 0 ? "PASS" : $"FAIL ({failures})");
return failures == 0 ? 0 : 1;

void Check(string name, bool matched, bool wanted)
{
    if (matched != wanted) failures++;
    Console.WriteLine($"  {(matched == wanted ? "ok  " : "FAIL")} {name}: {(matched ? "match" : "differs")}");
}

Result Launch(string mode, params (string Name, string Value)[] settings)
{
    var start = new ProcessStartInfo(Environment.ProcessPath!, [mode, snapshot, baked]) { RedirectStandardOutput = true };
    foreach ((string name, string value) in settings) start.Environment[name] = value;
    using Process p = Process.Start(start)!;
    string[] parts = p.StandardOutput.ReadToEnd().Trim().Split('|');
    p.WaitForExit();
    if (p.ExitCode != 0 || parts.Length != 5) throw new InvalidOperationException($"{mode} run crashed ({p.ExitCode}).");
    return new Result(parts[0], parts[1], parts[2], parts[3], parts[4]);
}

static int RunOne(string[] args)
{
    (string mode, string snapshot, string baked) = (args[0], args[1], args[2]);
    bool restoring = mode is "restore" or "nudge";
    var level = new Level(40, 60);
    List<(int X, int Z, byte[] Data)> tiles = restoring ? Level.Load(baked) : level.Bake(1);
    DtNavMesh mesh = level.Assemble(tiles);
    using var meshHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    foreach ((int x, int z, byte[] data) in tiles) { meshHash.AppendData([(byte)x, (byte)z]); meshHash.AppendData(data); }
    string searches = Hash(string.Concat(Search(level, mesh, () => null, Enumerable.Range(0, Queries))));

    var world = new World(level, mesh, Walkers);
    if (restoring)
    {
        Read(world, File.ReadAllBytes(snapshot));
        if (mode == "nudge") world.Walkers[0].Position.X += 0.00001f;
    }
    else
    {
        Ticks(world, Half);
        if (mode == "save") { File.WriteAllBytes(snapshot, Write(world)); Level.Save(baked, tiles); }
        if (mode == "rewind")
        {
            byte[] state = Write(world);
            Ticks(world, Half);
            Read(world, state);
        }
    }

    using var motion = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    while (world.Tick < End) { world.Update(); motion.AppendData(world.State); }
    Console.WriteLine(string.Join('|', Convert.ToHexString(meshHash.GetHashAndReset()), searches, Convert.ToHexString(SHA256.HashData(world.State)),
        Convert.ToHexString(motion.GetHashAndReset()),
        $"{Walkers} walkers, {world.Walkers.Sum(w => w.Arrivals):N0} arrivals, {world.Walkers.Sum(w => w.Hops):N0} jumps, {world.State.Length:N0} bytes of state"));
    return 0;
}

static void Ticks(World world, int count) { for (int i = 0; i < count; i++) world.Update(); }
static byte[] Write(World world) => [.. BitConverter.GetBytes(world.Tick), .. world.State];
static void Read(World world, byte[] state) { world.Tick = BitConverter.ToInt32(state); state.AsSpan(4).CopyTo(world.State); }
static string Hash(string text) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));
static bool Same(string[] a, string[] b) => a.AsSpan().SequenceEqual(b);
static int Polygons(DtNavMesh mesh) => Enumerable.Range(0, mesh.GetMaxTiles()).Sum(i => mesh.GetTile(i).data?.header.polyCount ?? 0);
static long Allocated(Action action) { long before = GC.GetAllocatedBytesForCurrentThread(); action(); return GC.GetAllocatedBytesForCurrentThread() - before; }

/// Runs one of every kind of search between random places, and describes each result exactly.
static string[] Search(Level level, DtNavMesh mesh, Func<DtNavMeshQuery?> makeQuery, IEnumerable<int> order)
{
    var results = new string[Queries];
    var shared = new DtNavMeshQuery(mesh);
    var filter = new DtQueryDefaultFilter();
    var path = new long[256];
    var corners = new DtStraightPath[64];
    foreach (int i in order)
    {
        DtNavMeshQuery query = makeQuery() ?? shared;
        ulong random = (ulong)i * 31 + 7;
        var near = new RcVec3f(2, 4, 2);
        query.FindNearestPoly(Place(ref random), near, filter, out long from, out RcVec3f start, out bool over);
        query.FindNearestPoly(Place(ref random), near, filter, out long to, out RcVec3f goal, out _);
        var hash = new HashOf();
        hash.Add(from); hash.Add(to); hash.Add(start); hash.Add(goal); hash.Add(over ? 1 : 0);
        hash.Add(query.FindPath(from, to, start, goal, filter, path, out int length, path.Length).Value);
        foreach (long step in path.AsSpan(0, length)) hash.Add(step);
        hash.Add(query.FindStraightPath(start, goal, path, length, corners, out int count, corners.Length, 0).Value);
        foreach (DtStraightPath corner in corners.AsSpan(0, count)) { hash.Add(corner.pos); hash.Add(corner.refs); hash.Add(corner.flags); }
        query.Raycast(from, start, goal, filter, out float t, out RcVec3f normal, path, out length, path.Length);
        hash.Add(BitConverter.SingleToUInt32Bits(t)); hash.Add(normal); hash.Add(length);
        query.MoveAlongSurface(from, start, new RcVec3f(start.X + 1, start.Y, start.Z - 1), filter, out RcVec3f moved, path, out length, path.Length);
        hash.Add(moved); hash.Add(length);
        query.FindDistanceToWall(from, start, 5, filter, out float distance, out RcVec3f hit, out _);
        hash.Add(BitConverter.SingleToUInt32Bits(distance)); hash.Add(hit);
        results[i] = hash.Value.ToString("x16");
    }

    return results;

    RcVec3f Place(ref ulong random) => new(Level.Roll(ref random, -level.Half, level.Half), Level.Roll(ref random, 0, 3), Level.Roll(ref random, -level.Half, level.Half));
}

/// Compares the library's search with ours, and checks every route against the blocks themselves.
void Measure(Level level, DtNavMesh mesh)
{
    var query = new OwnSearch(mesh);
    var filter = new DtQueryDefaultFilter(1, 0, []); // No jumps, so both answer the same question.
    var path = new long[4096];
    var corners = new DtStraightPath[512];
    var points = new Vector3[512];
    var times = new List<double>[] { [], [], [], [] };
    int[] routes = new int[2], through = new int[2];
    double[] lengths = new double[2];
    long[] memory = new long[2];
    int disagree = 0;
    for (int i = 0; i < 10_000; i++)
    {
        ulong random = (ulong)i * 131 + 3;
        var near = new RcVec3f(2, 4, 2);
        query.FindNearestPoly(Place(ref random), near, filter, out long from, out RcVec3f start, out _);
        query.FindNearestPoly(Place(ref random), near, filter, out long to, out RcVec3f goal, out _);
        if (from == 0 || to == 0) continue;
        var blocked = new bool[2];
        var length = new double[2];
        var partial = new bool[2];
        for (int which = 0; which < 2; which++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread(), clock = Stopwatch.GetTimestamp();
            int steps, count;
            if (which == 0) partial[0] = query.FindPath(from, to, start, goal, filter, path, out steps, path.Length).IsPartial();
            else steps = query.FindWalking(from, to, start, goal, path, int.MaxValue, out partial[1]);
            double ms = Stopwatch.GetElapsedTime(clock).TotalMilliseconds;
            if (which == 0)
            {
                query.FindStraightPath(start, goal, path, steps, corners, out count, corners.Length, 0);
                for (int c = 0; c < count; c++) points[c] = World.From(corners[c].pos);
            }
            else count = query.Straighten(start, goal, path.AsSpan(0, steps), points);
            memory[which] += GC.GetAllocatedBytesForCurrentThread() - before;
            if (i >= 1_000) times[which * 2 + (partial[which] ? 1 : 0)].Add(ms);
            if (partial[which]) continue;
            routes[which]++;
            blocked[which] = GoesThroughABlock(points.AsSpan(0, count));
            if (blocked[which]) through[which]++;
            for (int c = 1; c < count; c++) length[which] += Vector3.Distance(points[c - 1], points[c]);
        }

        if (partial[0] != partial[1]) disagree++;
        else if (!blocked[0]) { lengths[0] += length[0]; lengths[1] += length[1]; }
    }

    for (int which = 0; which < 2; which++)
    {
        Console.WriteLine($"  {(which == 0 ? "library" : "ours   ")}: found a way {Spread(times[which * 2])}; no way there {Spread(times[which * 2 + 1])}; "
            + $"{memory[which] / 1024:N0} KB allocated; {through[which]} of {routes[which]:N0} routes go through a block");
    }

    Console.WriteLine($"  they disagreed on whether there is a way {disagree} times; our routes are {(lengths[1] / lengths[0] - 1) * 100:+0.00;-0.00}% longer");
    if (disagree > 0 || through[1] > 0 || memory[1] > 0) failures++;

    string Spread(List<double> list)
    {
        double[] sorted = [.. list.Order()];
        return sorted.Length == 0 ? "never" : $"{sorted[sorted.Length / 2]:F3} ms typical, {sorted[(int)(sorted.Length * 0.99)]:F2} slowest 1%, {sorted[^1]:F2} worst";
    }

    bool GoesThroughABlock(Span<Vector3> route)
    {
        for (int c = 1; c < route.Length; c++)
        {
            (Vector3 a, Vector3 b) = (route[c - 1], route[c]);
            if (a.Y > 0.3f || b.Y > 0.3f) continue; // On a platform or its ramp.
            float step = 0.2f / MathF.Max(Vector3.Distance(a, b), 0.2f);
            foreach (Block block in level.Blocks)
            {
                if (MathF.Min(a.X, b.X) > block.Base.X + 6 || MathF.Max(a.X, b.X) < block.Base.X - 6 || MathF.Min(a.Z, b.Z) > block.Base.Z + 6 || MathF.Max(a.Z, b.Z) < block.Base.Z - 6) continue;
                for (float t = 0; t <= 1; t += step) if (block.DistanceFrom(a + (b - a) * t) == 0) return true;
            }
        }

        return false;
    }

    RcVec3f Place(ref ulong random) => new(Level.Roll(ref random, -level.Half, level.Half), Level.Roll(ref random, 0, 3), Level.Roll(ref random, -level.Half, level.Half));
}

/// Which single calls allocate every time, once warmed up.
static void PerCall(DtNavMesh mesh)
{
    var query = new DtNavMeshQuery(mesh);
    var filter = new DtQueryDefaultFilter();
    var path = new long[256];
    var corners = new DtStraightPath[64];
    var near = new RcVec3f(2, 4, 2);
    query.FindNearestPoly(new RcVec3f(5, 0, 5), near, filter, out long from, out RcVec3f start, out _);
    query.FindNearestPoly(new RcVec3f(-30, 0, -20), near, filter, out long to, out RcVec3f goal, out _);
    int length = 0;
    (string, Action)[] calls =
    [
        ("FindNearestPoly", () => query.FindNearestPoly(goal, near, filter, out _, out _, out _)),
        ("FindPath", () => query.FindPath(from, to, start, goal, filter, path, out length, 256)),
        ("FindStraightPath", () => query.FindStraightPath(start, goal, path, length, corners, out _, 64, 0)),
        ("Raycast", () => query.Raycast(from, start, goal, filter, out _, out _, default, out _, 0)),
        ("GetPolyHeight", () => query.GetPolyHeight(from, start, out _)),
        ("FindDistanceToWall", () => query.FindDistanceToWall(from, start, 5, filter, out _, out _, out _)),
        ("MoveAlongSurface", () => query.MoveAlongSurface(from, start, goal, filter, out _, path, out _, 256)),
    ];
    foreach ((string name, Action call) in calls)
    {
        for (int i = 0; i < 5_000; i++) call();
        Console.WriteLine($"  {name}: {Allocated(() => { for (int i = 0; i < 10_000; i++) call(); }) / 10_000} per call");
    }
}

/// What happens if the library's own crowd is restored from only what it makes easy to read.
static void Crowd(Level level, DtNavMesh mesh)
{
    Console.WriteLine("The library's own crowd:");
    var goals = new (long, RcVec3f)[32];
    DtCrowd original = Make(), twin = Make();
    for (int i = 0; i < 300; i++) { original.Update(1f / 60, null); twin.Update(1f / 60, null); }
    Console.WriteLine($"  two crowds started the same way: {(Read(original) == Read(twin) ? "match" : "differs")}");
    DtCrowd restored = Make();
    for (int i = 0; i < goals.Length; i++)
    {
        DtCrowdAgent from = original.GetAgent(i), to = restored.GetAgent(i);
        new DtNavMeshQuery(mesh).FindNearestPoly(from.npos, new RcVec3f(1, 1, 1), new DtQueryDefaultFilter(), out long polygon, out _, out _);
        to.corridor.Reset(polygon, from.npos);
        (to.npos, to.vel, to.nvel, to.dvel, to.desiredSpeed) = (from.npos, from.vel, from.nvel, from.dvel, from.desiredSpeed);
    }

    long bytes = Allocated(() => { for (int i = 0; i < 600; i++) original.Update(1f / 60, null); });
    for (int i = 0; i < 600; i++) restored.Update(1f / 60, null);
    Console.WriteLine($"  restored from positions, speeds and goals: {(Read(original) == Read(restored) ? "match" : "differs")}");
    Console.WriteLine($"  allocates {bytes / 600:N0} bytes per tick");

    DtCrowd Make()
    {
        var crowd = new DtCrowd(new DtCrowdConfig(0.6f), mesh);
        ulong random = 99;
        for (int i = 0; i < goals.Length; i++)
        {
            var start = new RcVec3f(Level.Roll(ref random, -30, 30), 0, Level.Roll(ref random, -30, 30));
            DtCrowdAgent agent = crowd.AddAgent(start, new DtCrowdAgentParams
            {
                radius = Level.Radius, height = Level.Height, maxAcceleration = 45, maxSpeed = Level.Speed, collisionQueryRange = 4,
                pathOptimizationRange = 10, separationWeight = 2, updateFlags = 0x1f,
            });
            crowd.GetNavMeshQuery().FindNearestPoly(new RcVec3f(Level.Roll(ref random, -30, 30), 0, Level.Roll(ref random, -30, 30)), new RcVec3f(2, 4, 2), crowd.GetFilter(0), out long polygon, out RcVec3f goal, out _);
            crowd.RequestMoveTarget(agent, polygon, goal);
        }

        return crowd;
    }

    string Read(DtCrowd crowd)
    {
        var hash = new HashOf();
        for (int i = 0; i < goals.Length; i++) { hash.Add(crowd.GetAgent(i).npos); hash.Add(crowd.GetAgent(i).vel); }
        return hash.Value.ToString("x16");
    }
}

record Result(string Mesh, string Searches, string State, string Motion, string Info);

/// <summary>A running hash of exact bits (FNV-1a).</summary>
struct HashOf()
{
    public ulong Value = 14695981039346656037;
    public void Add(long number) { foreach (byte b in MemoryMarshal.AsBytes(new ReadOnlySpan<long>(in number))) Value = (Value ^ b) * 1099511628211; }
    public void Add(RcVec3f v) { Add(BitConverter.SingleToUInt32Bits(v.X)); Add(BitConverter.SingleToUInt32Bits(v.Y)); Add(BitConverter.SingleToUInt32Bits(v.Z)); }
}
