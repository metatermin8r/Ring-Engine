using System.Diagnostics;
using System.Security.Cryptography;

// Phase 0.5 physics determinism spike. With no arguments it runs every check,
// launching itself as a fresh process for each simulation.
const int Half = 5_000, End = 10_000;

if (args.Length > 0) return RunOne(args);

string snapshot = Path.Combine(Path.GetTempPath(), $"ring-spike-{Environment.ProcessId}.bin");
int failures = 0;
try
{
    Result a = Launch("plain", 4);
    Console.WriteLine($"Scene: {a.Info}");
    Console.WriteLine($"Run A: state {a.State[..16]}  motion {a.Motion[..16]}");
    Check("B: snapshot at 5,000 and keep going", Launch("save", 4, snapshot) == a, true);
    Check("C: fresh process, restore, run to 10,000", Launch("restore", 4, snapshot) == a, true);
    Check("D: run to 10,000, rewind in place, run again", Launch("rewind", 4) == a, true);

    int same = 1;
    for (int i = 1; i < 20; i++) if (Launch("plain", 4) == a) same++;
    Check($"A repeated: {same}/20 launches identical", same == 20, true);

    foreach (int threads in new[] { 0, 1, 8 })
        Check($"A with {(threads == 0 ? "no" : threads)} worker thread(s)", Launch("plain", threads) == a, true);
    Check("C with no worker threads, snapshot taken with 4", Launch("restore", 0, snapshot) == a, true);

    Console.WriteLine("Controls (these must NOT match):");
    Check("restore, then nudge one crate by 0.00001 m/s", Launch("nudge", 4, snapshot) == a, false);
    Launch("saveposes", 4, snapshot);
    Check("restore positions and velocities only", Launch("restore", 4, snapshot) == a, false);
}
finally { File.Delete(snapshot); }
Console.WriteLine(failures == 0 ? "PASS" : $"FAIL ({failures})");
return failures == 0 ? 0 : 1;

void Check(string name, bool matched, bool expected)
{
    if (matched != expected) failures++;
    Console.WriteLine($"  {(matched == expected ? "ok  " : "FAIL")} {name}: {(matched ? "match" : "differs")}");
}

static Result Launch(string mode, int threads, string path = "-")
{
    var start = new ProcessStartInfo(Environment.ProcessPath!, [mode, threads.ToString(), path])
    { RedirectStandardOutput = true };
    using Process p = Process.Start(start)!;
    string[] parts = p.StandardOutput.ReadToEnd().Trim().Split('|');
    p.WaitForExit();
    if (p.ExitCode != 0 || parts.Length != 3) throw new InvalidOperationException($"{mode} run crashed ({p.ExitCode}).");
    return new Result(parts[0], parts[1], parts[2]);
}

static int RunOne(string[] args)
{
    (string mode, int threads, string path) = (args[0], int.Parse(args[1]), args[2]);
    var world = new World(threads);
    int activeAtHalf = -1;
    double saveMs = 0, restoreMs = 0;
    int bytes = 0;
    var clock = Stopwatch.StartNew();

    if (mode is "restore" or "nudge")
    {
        world.Restore(File.ReadAllBytes(path), Half);
        if (mode == "nudge") world.Nudge();
    }
    else
    {
        while (world.Tick < Half) world.Step();
        activeAtHalf = world.ActiveBodies;
        if (mode == "save") File.WriteAllBytes(path, world.Save());
        if (mode == "saveposes") File.WriteAllBytes(path, world.Save(World.StatePosesAndVelocities));
        if (mode == "rewind")
        {
            byte[] mid = world.Save();
            while (world.Tick < End) world.Step();
            world.Restore(mid, Half);
        }
    }

    // Hash the motion of every crate on every tick of the second half.
    using var motion = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    while (world.Tick < End) { world.Step(); world.HashMotion(motion); }
    double perTick = clock.Elapsed.TotalMilliseconds / End;
    string state = Convert.ToHexString(SHA256.HashData(world.Save()));

    if (mode == "plain")
    {
        world.Save(); // warm up before timing
        clock.Restart(); byte[] s = world.Save(); saveMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart(); world.Restore(s, End); restoreMs = clock.Elapsed.TotalMilliseconds;
        bytes = s.Length;
    }
    if (world.UpdateErrors != 0) { Console.Error.WriteLine($"Jolt update errors: {world.UpdateErrors}"); return 2; }

    (int inside, int moving) = world.Census();
    Console.WriteLine($"{state}|{Convert.ToHexString(motion.GetHashAndReset())}|" +
        $"{world.Bodies} bodies, {world.Constraints} joints; awake at 5,000: {activeAtHalf}, at 10,000: {world.ActiveBodies} ({inside}/{World.CrateCount} crates in the arena, {moving} moving); " +
        $"{perTick:F3} ms/tick, snapshot {bytes / 1024.0:F0} KB, save {saveMs:F2} ms, restore {restoreMs:F2} ms");
    return 0;
}

/// <summary>Two runs match when the hashes do; Info is only for display.</summary>
internal sealed record Result(string State, string Motion, string Info)
{
    public bool Equals(Result? o) => o is not null && o.State == State && o.Motion == Motion;
    public override int GetHashCode() => State.GetHashCode();
}
