using System.Globalization;
using System.Numerics;
using Engine.Core;
using Engine.Core.Objects;
using Engine.Core.Physics;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>Loose objects, and saving and restoring them.</summary>
public sealed class PhysicsTests(ITestOutputHelper report) : IDisposable
{
    private readonly TestLevel _level = new();

    public void Dispose() => _level.Dispose();

    private static void RunTo(World world, int tick)
    {
        while (world.Tick < tick)
        {
            world.Update();
        }
    }

    [Fact]
    public void Crates_FallAndComeToRest()
    {
        _level.AddFloor();
        _level.Place("crates", "box.crate", new Vector3(0, 5, 0), "a");
        _level.Place("crates", "box.crate", new Vector3(0.2f, 7, 0), "b");
        World world = _level.Start();
        RunTo(world, 300);
        Assert.Equal(0.5f, _level.Find(world, "a").Position.Y, 0.03f);
        Assert.Equal(1.5f, _level.Find(world, "b").Position.Y, 0.05f);
        ObjectData before = _level.Find(world, "b");
        RunTo(world, 400);
        Assert.Equal(before.Position, _level.Find(world, "b").Position);
    }

    [Fact]
    public void TakingAwayWhatSomethingRestsOn_MakesItFall()
    {
        _level.AddFloor();
        _level.Place("crates", "box.crate", new Vector3(0, 0.5f, 0), "lower");
        _level.Place("crates", "box.crate", new Vector3(0, 1.5f, 0), "upper");
        World world = _level.Start();
        RunTo(world, 300);
        Assert.Equal(1.5f, _level.Find(world, "upper").Position.Y, 0.03f);
        Assert.Null(world.Evaluate("(object_destroy lower)").Error);
        RunTo(world, 400);
        Assert.Equal(0.5f, _level.Find(world, "upper").Position.Y, 0.03f);
    }

    [Theory]
    [InlineData("sphere", "1 1 1")]
    [InlineData("sphere", "1 2 1")]
    [InlineData("capsule", "0.6 2 0.6")]
    [InlineData("capsule", "0.6 2 1.2")]
    [InlineData("box", "0.1 0.1 3")]
    public void EveryShape_RestsOnTheFloor(string shape, string size)
    {
        _level.Write("odd.crate", $$"""{ "tag": "crate", "version": 1, "shape": "{{shape}}", "size": [{{size.Replace(" ", ", ")}}] }""");
        _level.AddFloor();
        _level.Place("crates", "odd.crate", new Vector3(0, 3, 0), "a", new Vector3(20, 30, 10));
        World world = _level.Start();
        RunTo(world, 900);
        float smallest = size.Split(' ').Min(part => float.Parse(part, CultureInfo.InvariantCulture)) / 2;
        Assert.InRange(_level.Find(world, "a").Position.Y, smallest - 0.05f, 1.1f);
    }

    [Fact]
    public void FastThings_DoNotSkipThroughThinFloors()
    {
        _level.Write("thin.scenery", """{ "tag": "scenery", "version": 1, "size": [20, 0.02, 20] }""");
        _level.Write("coin.crate", """{ "tag": "crate", "version": 1, "size": [0.1, 0.02, 0.1], "mass": 0.1 }""");
        _level.Place("scenery", "thin.scenery", Vector3.Zero);
        _level.Place("crates", "coin.crate", new Vector3(0, 40, 0), "a");
        World world = _level.Start();
        world.Evaluate("(object_push a 0 -10 0)");
        RunTo(world, 300);
        Assert.Equal(0.02f, _level.Find(world, "a").Position.Y, 0.03f);
    }

    /// <summary>Jolt keeps the top bit of a body's ID for itself, and using it crashes.</summary>
    [Fact]
    public void OneSlot_CanBeReusedHundredsOfTimes()
    {
        _level.AddFloor();
        _level.Place("crates", "box.crate", new Vector3(0, 0.5f, 0), "a");
        World world = _level.Start();
        for (int i = 0; i < 600; i++)
        {
            Assert.Null(world.Evaluate("(object_create_anew a)").Error);
            world.Update();
        }

        Assert.Equal(2, world.Objects.Count);
    }

    [Fact]
    public void HeavierThings_AreHarderToPush()
    {
        _level.Write("heavy.crate", """{ "tag": "crate", "version": 1, "mass": 500 }""");
        _level.AddFloor();
        _level.Place("crates", "box.crate", new Vector3(-5, 0.5f, 0), "light");
        _level.Place("crates", "heavy.crate", new Vector3(5, 0.5f, 0), "heavy");
        World world = _level.Start();
        RunTo(world, 60);
        world.Evaluate("(object_push light 0 0 200)");
        world.Evaluate("(object_push heavy 0 0 200)");
        RunTo(world, 300);
        Assert.True(_level.Find(world, "light").Position.Z > 0.3f);
        Assert.InRange(_level.Find(world, "heavy").Position.Z, 0.0001f, 0.2f);
    }

    /// <summary>
    /// The question Phase 0.5 left open. Crates pile up, sleep, wake, and are
    /// created and destroyed at random, so the bodies at the snapshot are never the
    /// ones that exist when it is restored.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Restore_IsExact_HoweverMuchHasComeAndGone(int seed)
    {
        _level.AddFloor();
        _level.AddWalls();
        _level.Place("crates", "box.crate", new Vector3(0, 1, 0), "a");
        _level.Place("crates", "ball.crate", new Vector3(0, 1, 2), "b");
        Level level = _level.Load();
        const int Ticks = 900;
        using World whole = _level.Start(level);
        var saves = new Dictionary<int, byte[]>();
        var checksums = new ulong[Ticks + 1];
        for (int tick = 0; tick < Ticks; tick++)
        {
            checksums[tick] = whole.Checksum();
            if (tick % 60 == 0)
            {
                saves[tick] = new byte[whole.SnapshotSize];
                whole.Save(saves[tick]);
            }

            Churn(whole, seed);
            whole.Update();
        }

        checksums[Ticks] = whole.Checksum();
        report.WriteLine($"{whole.Objects.Count} objects at the end.");
        Assert.True(whole.Objects.Count > 40);
        Assert.Equal(checksums.Length, checksums.Distinct().Count());

        foreach ((int start, byte[] save) in saves)
        {
            // Into a new world, into one that has been somewhere else, and back in the same one.
            using World fresh = _level.Start(level, 5);
            using World used = _level.Start(level, 6);
            for (int i = 0; i < 100; i++)
            {
                Churn(used, seed + 100);
                used.Update();
            }

            foreach (World world in new[] { fresh, used, whole })
            {
                Assert.True(world.TryRestore(save));
                for (int tick = start; tick < Math.Min(start + 200, Ticks); tick++)
                {
                    Assert.True(checksums[tick] == world.Checksum(), $"From {start}, tick {tick} is different.");
                    Churn(world, seed);
                    world.Update();
                }
            }
        }

        // Depends only on the tick and what exists, so it does the same after a restore.
        static void Churn(World world, int seed)
        {
            var random = new Random(world.Tick * 7919 + seed);
            if (random.Next(5) == 0)
            {
                var position = new Vector3(random.NextSingle() * 6 - 3, 4 + random.NextSingle() * 4, random.NextSingle() * 6 - 3);
                int crate = world.Level.Placements[^(1 + random.Next(2))].Definition;
                world.Objects.Create(crate, position, Quaternion.CreateFromYawPitchRoll(random.NextSingle(), random.NextSingle(), 0));
            }

            if (random.Next(9) == 0)
            {
                var crates = new List<DatumHandle>();
                foreach (DatumHandle handle in world.Objects)
                {
                    if (world.Objects.Get(handle).Type == ObjectType.Crate)
                    {
                        crates.Add(handle);
                    }
                }

                if (crates.Count > 0)
                {
                    DatumHandle chosen = crates[random.Next(crates.Count)];
                    if (random.Next(3) == 0)
                    {
                        world.Objects.SetTransform(chosen, new Vector3(0, 6, 0), Quaternion.Identity);
                    }
                    else
                    {
                        world.Objects.Destroy(chosen);
                    }
                }
            }
        }
    }

    [Fact]
    public void TooManyMovingObjects_AreRefused_AndAPileOfTheRestCanAlwaysBeSaved()
    {
        _level.AddFloor();
        _level.AddWalls();
        _level.Place("crates", "box.crate", new Vector3(0, 1, 0), "a");

        // With a player this near, nothing loose is cleared away to make room for more: see FullPoolTests.
        _level.Write("player.biped", """{ "tag": "biped", "version": 1 }""");
        _level.SetPlayer("player.biped", new Vector3(8, 0, 0));
        World world = _level.Start();
        int crate = world.Level.FindDefinition(_level.FindTag("box.crate"));
        for (int i = 0; i < PhysicsSystem.MaxMoving + 20; i++)
        {
            world.Objects.Create(crate, new Vector3(i % 6 - 2.5f, 1 + i / 36 * 1.05f, i / 6 % 6 - 2.5f), Quaternion.Identity);
        }

        Assert.Equal(PhysicsSystem.MaxMoving, CountCrates());
        Assert.Contains("There is no room for another object", _level.Log.ToString(), StringComparison.Ordinal);

        // They all come down at once, which is as big as the physics state gets. Saving never fails, because some
        // are cleared away while it is nearly too big to save.
        var save = new byte[world.SnapshotSize];
        int biggest = 0;
        for (int i = 0; i < 300; i++)
        {
            world.Update();
            world.Save(save);
            biggest = Math.Max(biggest, world.Physics.LastSize);
        }

        int left = CountCrates();
        report.WriteLine($"The physics state got to {biggest / 1024} KB, and {PhysicsSystem.MaxMoving - left} crates were cleared away.");
        Assert.InRange(left, PhysicsSystem.MaxMoving * 3 / 4, PhysicsSystem.MaxMoving);
        Assert.False(world.Physics.IsNearlyFull);

        // Once it has settled there is room again, up to the same number as before.
        for (int i = left; i < PhysicsSystem.MaxMoving; i++)
        {
            Assert.False(world.Objects.Create(crate, new Vector3(i % 6 - 2.5f, 10, i / 6 % 6 - 2.5f), Quaternion.Identity).IsNone);
        }

        DatumHandle last = world.Objects.Create(crate, new Vector3(0, 12, 0), Quaternion.Identity);
        Assert.True(last.IsNone);
        Assert.Equal(PhysicsSystem.MaxMoving, CountCrates());

        int CountCrates()
        {
            int count = 0;
            foreach (DatumHandle handle in world.Objects)
            {
                count += world.Objects.Get(handle).Type == ObjectType.Crate ? 1 : 0;
            }

            return count;
        }
    }
}
