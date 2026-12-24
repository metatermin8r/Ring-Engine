using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>The yard, the repository's level for driving and fighting from vehicles, played through from the keys.</summary>
public sealed class YardTests
{
    private static World Start() =>
        new(Level.Load(new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine).Load("levels/yard.scenario")!), new ScriptLog());

    private static int Count(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    private static bool IsTrue(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsBoolean;
    }

    [Fact]
    public void TheCrew_GetsIn_AndItsGunnerFightsTheRaiders()
    {
        using World world = Start();
        Assert.Empty(world.Level.ScriptErrors);
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        // The other buggy has its two already, one of them at the gun. Nobody else is about.
        Assert.Equal(0, Count(world, "(ai_living_count raiders)"));

        // The player starts beside the driver's seat. Getting in brings the crew over and the raiders out.
        world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.PickUp));
        DatumHandle buggy = world.Bipeds.Get(world.Player.Biped).Vehicle;
        Assert.Equal(world.Player.Biped, world.Vehicles.FindDriver(buggy));
        for (int i = 0; i < 600 && Count(world, "(list_count (vehicle_riders buggy))") < 3; i++)
        {
            world.Update();
        }

        Assert.Equal(3, Count(world, "(ai_living_count raiders)"));
        Assert.True(IsTrue(world, "(vehicle_test_seat_list buggy \"gunner\" (ai_actors crew))"));
        Assert.True(IsTrue(world, "(vehicle_test_seat_list buggy \"passenger\" (ai_actors crew))"));
        Assert.True(IsTrue(world, "(vehicle_test_seat_list patrol_buggy \"gunner\" (ai_actors patrol))"));

        // Across the yard towards them, a little to the left of the ramps, and stop.
        for (int i = 0; i < 140; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, 1), 0.3f, 0, PlayerButtons.None));
        }

        WeaponData Gun() => world.State.Weapons.Get(world.Objects.Get(world.Vehicles.Get(buggy).Weapon).Details);
        for (int i = 0; i < 1500 && Count(world, "(ai_living_count raiders)") == 3; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0.3f, 0, i < 60 ? PlayerButtons.Jump : PlayerButtons.None));
        }

        // The friend at the gun has been firing it, and somebody has got one of them.
        Assert.True(Gun().NextShot > 0, "The crew's gunner never fired.");
        Assert.True(Count(world, "(ai_living_count raiders)") < 3);
    }
}
