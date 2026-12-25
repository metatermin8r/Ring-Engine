using System.Diagnostics;
using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Physics;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// What happens when a pool in the state block is full. As in Halo: Combat Evolved,
/// each has its own rule, and none of them fails quietly in a way that matters.
/// The rules for bipeds, script lists, recordings and titles are tested beside
/// what they belong to.
/// </summary>
public sealed class FullPoolTests(ITestOutputHelper report) : IDisposable
{
    private const string NoRoom = "There is no room for another object";

    private readonly TestLevel _level = new();

    public void Dispose() => _level.Dispose();

    private static int Count(World world, ObjectType type)
    {
        int count = 0;
        foreach (DatumHandle handle in world.Objects)
        {
            count += world.Objects.Get(handle).Type == type ? 1 : 0;
        }

        return count;
    }

    private static bool IsLoose(World world, DatumHandle weapon) =>
        world.State.Weapons.Get(world.Objects.Get(weapon).Details).Owner.IsNone;

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    /// <summary>A level with a rifle lying far from where the player starts, and everything a rifle needs.</summary>
    private World StartWithRifle(bool hasPlayer = true, Action? add = null)
    {
        _level.Write("sparks.effect", """{ "tag": "effect", "version": 1, "bursts": [{ "lifetime": 10 }] }""");
        _level.Write("blast.effect", """
            { "tag": "effect", "version": 1, "flags": ["required_for_gameplay"], "bursts": [{ "lifetime": 10 }] }
            """);
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 25 }""");
        _level.Write("bullet.projectile", """
            {
              "tag": "projectile", "version": 1, "speed": 0, "lifetime": 60, "impact_damage": "slug.damage_effect",
              "impact_effect": "sparks.effect", "detonation_effect": "blast.effect"
            }
            """);
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 1, "projectile": "bullet.projectile" }""");
        _level.Write("soldier.biped", """{ "tag": "biped", "version": 1, "weapon": "rifle.weapon" }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1 }""");
        _level.AddFloor();
        _level.Place("weapons", "rifle.weapon", new Vector3(60, 0.3f, 0), "cache");
        _level.Place("crates", "box.crate", new Vector3(80, 0.5f, 80), "spare");
        if (hasPlayer)
        {
            _level.SetPlayer("player.biped", Vector3.Zero);
        }

        add?.Invoke();
        return _level.Start();
    }

    private int Definition(World world, string path) => world.Level.FindDefinition(_level.FindTag(path));

    // ---- Effects ----

    [Fact]
    public void AnEffectTheGameNeeds_TakesThePlaceOfOneItDoesNot_LowestPlaceFirst()
    {
        World world = StartWithRifle();
        (int sparks, int blast) = (Definition(world, "sparks.effect"), Definition(world, "blast.effect"));
        var made = new List<DatumHandle>();
        for (int i = 0; i < GameState.MaxEffects; i++)
        {
            made.Add(world.Objects.Create(sparks, new Vector3(i, 1, 0), Quaternion.Identity));
        }

        Assert.DoesNotContain(DatumHandle.None, made);

        // One more that nothing depends on is left out, and nobody is told: that is ordinary.
        Assert.True(world.Objects.Create(sparks, Vector3.UnitY, Quaternion.Identity).IsNone);
        Assert.DoesNotContain(NoRoom, _level.Log.ToString(), StringComparison.Ordinal);

        // One the game needs takes the place of the first of them, and then of the second.
        Assert.False(world.Objects.Create(blast, Vector3.UnitY, Quaternion.Identity).IsNone);
        Assert.False(world.Objects.Exists(made[0]));
        Assert.True(world.Objects.Exists(made[1]));
        Assert.False(world.Objects.Create(blast, Vector3.UnitY, Quaternion.Identity).IsNone);
        Assert.False(world.Objects.Exists(made[1]));
        Assert.Equal(GameState.MaxEffects, Count(world, ObjectType.EffectInstance));

        // When every one of them is needed, the new one is refused, and that is said.
        for (int i = 2; i < GameState.MaxEffects; i++)
        {
            Assert.False(world.Objects.Create(blast, Vector3.UnitY, Quaternion.Identity).IsNone);
        }

        Assert.DoesNotContain(NoRoom, _level.Log.ToString(), StringComparison.Ordinal);
        Assert.True(world.Objects.Create(blast, Vector3.UnitY, Quaternion.Identity).IsNone);
        Assert.Contains(NoRoom, _level.Log.ToString(), StringComparison.Ordinal);
        Assert.Equal(GameState.MaxEffects, Count(world, ObjectType.EffectInstance));
    }

    [Fact]
    public void AProjectileWithNoRoom_IsRefused_AndThatIsSaid()
    {
        World world = StartWithRifle();
        int bullet = Definition(world, "bullet.projectile");
        for (int i = 0; i < GameState.MaxProjectiles; i++)
        {
            Assert.False(world.Objects.Create(bullet, new Vector3(i, 50, 40), Quaternion.Identity).IsNone);
        }

        Assert.True(world.Objects.Create(bullet, new Vector3(0, 50, 40), Quaternion.Identity).IsNone);
        Assert.Contains(NoRoom, _level.Log.ToString(), StringComparison.Ordinal);
    }

    // ---- Loose things ----

    [Fact]
    public void ANewCrate_TakesThePlaceOfSomethingLoose_ADroppedWeaponFirst()
    {
        World world = StartWithRifle(add: () => _level.Place("bipeds", "soldier.biped", new Vector3(60, 1, 6), "soldier"));
        DatumHandle soldier = _level.FindHandle(world, "soldier");
        DatumHandle dropped = world.Bipeds.Get(soldier).Weapon;
        DatumHandle cache = _level.FindHandle(world, "cache");
        Run(world, 5);
        world.Bipeds.Kill(soldier);
        Run(world, 5);
        Assert.True(world.Objects.Exists(dropped) && IsLoose(world, dropped));

        // Two loose rifles, the crate the level placed, and crates for every other place. A few are near the player.
        int crate = Definition(world, "box.crate");
        var near = new List<DatumHandle>();
        var far = new List<DatumHandle> { _level.FindHandle(world, "spare") };
        for (int i = 0; i < PhysicsSystem.MaxMoving - 3; i++)
        {
            bool isNear = i is >= 3 and < 8;
            Vector3 place = isNear ? new Vector3(3 + i * 1.5f, 0.5f, 5) : new Vector3(40 + i % 30 * 1.5f, 0.5f, -40 + i / 30 * 1.5f);
            (isNear ? near : far).Add(world.Objects.Create(crate, place, Quaternion.Identity));
        }

        Assert.DoesNotContain(DatumHandle.None, near.Concat(far));
        Assert.False(world.Physics.HasRoomFor(ObjectType.Crate));

        // The rifle that was dropped goes first, then the one nobody has held, then the crates in their order.
        Assert.False(world.Objects.Create(crate, new Vector3(0, 0.5f, 60), Quaternion.Identity).IsNone);
        Assert.False(world.Objects.Exists(dropped));
        Assert.True(world.Objects.Exists(cache));
        Assert.False(world.Objects.Create(crate, new Vector3(2, 0.5f, 60), Quaternion.Identity).IsNone);
        Assert.False(world.Objects.Exists(cache));
        Assert.True(world.Objects.Exists(far[0]));
        Assert.False(world.Objects.Create(crate, new Vector3(4, 0.5f, 60), Quaternion.Identity).IsNone);
        Assert.False(world.Objects.Exists(far[0]));
        Assert.True(world.Objects.Exists(far[1]));

        // What the player is near stays, however many more are made.
        for (int i = 0; i < 20; i++)
        {
            Assert.False(world.Objects.Create(crate, new Vector3(6 + i * 1.5f, 0.5f, 60), Quaternion.Identity).IsNone);
        }

        Assert.All(near, handle => Assert.True(world.Objects.Exists(handle)));
        Assert.DoesNotContain(NoRoom, _level.Log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void AWeaponDroppedWithNoRoom_TakesThePlaceOfSomethingLoose()
    {
        World world = StartWithRifle(add: () => _level.Place("bipeds", "soldier.biped", new Vector3(60, 1, 6), "soldier"));
        DatumHandle soldier = _level.FindHandle(world, "soldier");
        DatumHandle rifle = world.Bipeds.Get(soldier).Weapon;
        DatumHandle cache = _level.FindHandle(world, "cache");
        int crate = Definition(world, "box.crate");
        for (int i = 0; i < PhysicsSystem.MaxMoving - 2; i++)
        {
            Assert.False(world.Objects.Create(crate, new Vector3(40 + i % 30 * 1.5f, 0.5f, -40 + i / 30 * 1.5f), Quaternion.Identity).IsNone);
        }

        Assert.False(world.Physics.HasRoomFor(ObjectType.Weapon));
        world.Bipeds.Kill(soldier);
        Run(world, 5);

        // The rifle it was holding is on the ground, and the one that lay there before has made way for it.
        Assert.True(world.Objects.Exists(rifle) && IsLoose(world, rifle));
        Assert.False(world.Objects.Exists(cache));
    }

    [Fact]
    public void AFullPoolOfWeapons_GivesUpOneThatLiesLoose_UnlessAPlayerIsNearIt()
    {
        World world = StartWithRifle();
        int rifle = Definition(world, "rifle.weapon");
        DatumHandle cache = _level.FindHandle(world, "cache");
        var made = new List<DatumHandle>();
        for (int i = 0; i < GameState.MaxWeapons - 1; i++)
        {
            made.Add(world.Objects.Create(rifle, new Vector3(-8 + i % 16, 0.3f, -8 + i / 16), Quaternion.Identity));
        }

        Assert.DoesNotContain(DatumHandle.None, made);

        // The one far from the player makes way. After that every one left is near the player, so the new one is refused.
        Assert.False(world.Objects.Create(rifle, new Vector3(0, 0.3f, 10), Quaternion.Identity).IsNone);
        Assert.False(world.Objects.Exists(cache));
        Assert.DoesNotContain(NoRoom, _level.Log.ToString(), StringComparison.Ordinal);
        Assert.True(world.Objects.Create(rifle, new Vector3(1, 0.3f, 10), Quaternion.Identity).IsNone);
        Assert.Contains(NoRoom, _level.Log.ToString(), StringComparison.Ordinal);
        Assert.All(made, handle => Assert.True(world.Objects.Exists(handle)));
    }

    // ---- Physics ----

    [Fact]
    public void WhenThePhysicsStateIsNearlyTooBigToSave_LooseThingsAreClearedAway_UntilItIsNot()
    {
        World world = StartWithRifle();
        int crate = Definition(world, "box.crate");
        for (int i = 0; i < 120; i++)
        {
            bool isNear = i < 10;
            Vector3 place = isNear ? new Vector3(3 + i * 1.5f, 0.5f, 5) : new Vector3(40 + i % 30 * 1.5f, 0.5f, -40 + i / 30 * 1.5f);
            Assert.False(world.Objects.Create(crate, place, Quaternion.Identity).IsNone);
        }

        Run(world, 30);
        Assert.False(world.Physics.IsNearlyFull);

        // With this little in the level it is not even measured.
        Assert.Equal(0, world.Physics.LastSize);
        int crates = Count(world, ObjectType.Crate);

        // A level this small comes nowhere near the real limit, so pretend the limit is just below what this one takes.
        world.Physics.NearlyFullAt = 0;
        world.Physics.Measure();
        int limit = world.Physics.LastSize - 2048;
        world.Physics.NearlyFullAt = limit;
        world.Physics.Measure();
        Assert.True(world.Physics.IsNearlyFull);
        Assert.True(world.Objects.Create(crate, new Vector3(0, 0.5f, 60), Quaternion.Identity).IsNone);

        // A few go each tick, those far from the player first, and it stops as soon as there is room again.
        var save = new byte[world.SnapshotSize];
        int ticks = 0;
        for (; world.Physics.IsNearlyFull && ticks < 100; ticks++)
        {
            world.Update();
            world.Save(save);
        }

        report.WriteLine($"Cleared {crates - Count(world, ObjectType.Crate)} crates and {1 - Count(world, ObjectType.Weapon)} rifles in {ticks} ticks.");
        Assert.InRange(ticks, 1, 99);
        Assert.InRange(world.Physics.LastSize, 1, limit);
        Assert.InRange(Count(world, ObjectType.Crate), 90, crates - 1);
        Assert.Equal(0, Count(world, ObjectType.Weapon));
        int after = Count(world, ObjectType.Crate);
        Run(world, 30);
        Assert.Equal(after, Count(world, ObjectType.Crate));
        Assert.False(world.Objects.Create(crate, new Vector3(0, 0.5f, 60), Quaternion.Identity).IsNone);
    }

    [Fact]
    public void GoingBackToASnapshot_FindsThePhysicsStateAsNearlyFullAsItWas()
    {
        World world = StartWithRifle();
        int crate = Definition(world, "box.crate");
        for (int i = 0; i < 60; i++)
        {
            world.Objects.Create(crate, new Vector3(40 + i % 30 * 1.5f, 0.5f, -40 + i / 30 * 1.5f), Quaternion.Identity);
        }

        Run(world, 20);
        world.Physics.NearlyFullAt = 0;
        world.Physics.Measure();
        int size = world.Physics.LastSize;
        var full = new byte[world.SnapshotSize];
        world.Save(full);

        // Pretend the limit is just below that. With most of them gone it is under the limit. Going back finds
        // it over the limit again, without a tick having to run.
        world.Physics.NearlyFullAt = size - 1024;
        for (int i = 0; i < 40; i++)
        {
            world.Objects.RemoveLoose(onlyWeapons: false, evenNearPlayers: true);
        }

        world.Physics.Measure();
        Assert.InRange(world.Physics.LastSize, 0, size - 1025);
        Assert.False(world.Physics.IsNearlyFull);
        Assert.True(world.TryRestore(full));
        Assert.Equal(size, world.Physics.LastSize);
        Assert.True(world.Physics.IsNearlyFull);
    }

    [Fact]
    public void MeasuringThePhysicsState_IsQuick()
    {
        World world = StartWithRifle();
        int crate = Definition(world, "box.crate");
        for (int i = 0; i < PhysicsSystem.MaxMoving - 2; i++)
        {
            world.Objects.Create(crate, new Vector3(i % 8 - 3.5f, 0.5f + i / 64 * 1.02f, 20 + i / 8 % 8), Quaternion.Identity);
        }

        Run(world, 60);
        Assert.InRange(world.Physics.LastSize, 1, int.MaxValue);
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++)
        {
            world.Physics.Measure();
        }

        double each = watch.Elapsed.TotalMilliseconds / 200;
        report.WriteLine($"Measuring {world.Physics.LastSize / 1024} KB of physics state took {each * 1000:F0} microseconds.");

        // Report only: how long it takes depends on the machine. A tick has 16.7 ms.
        Assert.True(each < 5, $"Measuring took {each:F2} ms.");
    }

    // ---- Scripts ----

    [Fact]
    public void AnExpressionThatHoldsTooManyValues_StopsOnlyTheScriptItIsIn()
    {
        // Seventeen sums, each holding four numbers while the next is worked out: more than a script has room for.
        string deep = string.Concat(Enumerable.Repeat("(+ 1 1 1 1 ", 17)) + "1" + new string(')', 17);
        _level.AddFloor();
        _level.Set("script", $"(script startup greedy (sleep {deep}))\n(script startup other (sleep 2) (print \"still running\"))");
        World world = _level.Start();
        Run(world, 5);
        string log = _level.Log.ToString();
        Assert.Contains("too complicated", log, StringComparison.Ordinal);
        Assert.Contains("still running", log, StringComparison.Ordinal);
        Assert.Equal(ScriptStatus.Faulted, world.Scripts.GetStatus(0, out _));
    }
}
