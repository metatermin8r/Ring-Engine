using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Weapons that heat up, and what a starting location gives whoever starts there.
/// The level is a floor, a player with a weapon that heats, and guards.
/// </summary>
public sealed class AiWeaponTests : IDisposable
{
    private readonly TestLevel _level = new();

    public AiWeaponTests()
    {
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_upper_bound": [1, 1] }""");
        _level.Write("slug.projectile", """{ "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect" }""");
        _level.Write("frag.projectile", """{ "tag": "projectile", "version": 1, "speed": 14, "gravity": 1, "fuse": "timer", "lifetime": 2.5 }""");

        // Ten shots a second, each a fifth of the way to overheating, cooling by a tenth a second: five shots overheat it.
        _level.Write("hot.weapon", """
            {
              "tag": "weapon", "version": 3, "projectile": "slug.projectile", "error_angle": [0, 0], "magazine": 0, "shots_per_second": 10,
              "heat_generated_per_round": 0.2, "overheated_threshold": 1, "heat_recovery_threshold": 0.5,
              "heat_loss_per_second": 0.1, "overheated_heat_loss_per_second": 0.5
            }
            """);
        _level.Write("rifle.weapon", """{ "tag": "weapon", "version": 3, "projectile": "slug.projectile", "magazine": 30, "spare_ammo": 30 }""");
        _level.Write("pistol.weapon", """{ "tag": "weapon", "version": 3, "projectile": "slug.projectile", "magazine": 8, "spare_ammo": 8 }""");
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100000, "shield": 0, "weapon": "hot.weapon" }""");
        _level.Write("guard.biped", """
            { "tag": "biped", "version": 1, "default_team": "enemy", "health": 100000, "shield": 0, "weapon": "rifle.weapon", "grenade": "frag.projectile" }
            """);
        _level.Write("guard.actor", """
            { "tag": "actor", "version": 1, "non_combat_perception_time": 0.1, "surprise_distance": 0, "idle_facing_range": 0, "central_vision_angle": 180, "max_vision_angle": 180 }
            """);
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "grenade_count": [2, 2] }
            """);
        _level.Write("hot_guard.actor_variant", """
            {
              "tag": "actor_variant", "version": 1, "actor_definition": "guard.actor", "unit": "guard.biped", "weapon": "hot.weapon",
              "burst_duration": [30, 30], "first_burst_delay_time": [0, 0], "maximum_firing_distance": 100
            }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private static readonly PlayerInput Fire = PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.Fire);

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private static (float Heat, bool IsOverheated) FindHeat(World world, DatumHandle biped)
    {
        (WeaponData weapon, WeaponTag tag, _) = world.Bipeds.GetWeaponInUse(biped)!.Value;
        return world.Bipeds.FindHeat(weapon, tag);
    }

    private static int CountShots(World world)
    {
        int count = 0;
        foreach (DatumHandle handle in world.Objects)
        {
            count += world.Objects.Get(handle).Type == ObjectType.Projectile ? 1 : 0;
        }

        return count;
    }

    // ---- Heat ----

    [Fact]
    public void AWeaponThatHeatsUp_Overheats_AndWillNotFireUntilItHasCooled()
    {
        _level.SetPlayer("player.biped", Vector3.Zero);
        World world = _level.Start();
        Run(world, 30);
        DatumHandle player = world.Player.Biped;
        Assert.Equal((0, false), FindHeat(world, player));

        // One shot, then a rest: it is hotter, and cools at its usual rate.
        Run(world, 1, Fire);
        Assert.Equal(0.2f, FindHeat(world, player).Heat, 2);
        Run(world, 60);
        Assert.Equal(0.1f, FindHeat(world, player).Heat, 2);
        Run(world, 120);
        Assert.Equal(0, FindHeat(world, player).Heat, 3);

        // Held down, the fifth shot overheats it, and it fires no more.
        Run(world, 60, Fire);
        (float heat, bool isOverheated) = FindHeat(world, player);
        Assert.True(isOverheated);
        Assert.True(heat is > 0.7f and <= 1, $"Half a second after overheating it was at {heat}.");
        int fired = CountShots(world);
        Run(world, 20, Fire);
        Assert.True(CountShots(world) <= fired);

        // It cools from 1 to a half at its overheated rate, which takes a second, and then fires again.
        Run(world, 40);
        Assert.False(FindHeat(world, player).IsOverheated);
        Run(world, 2, Fire);
        Assert.True(FindHeat(world, player).Heat > 0.5f);
        Assert.True(CountShots(world) > 0);
    }

    [Fact]
    public void HeatIsWorkedOutFromTheLastShot_SoALevelSavedMidwayCoolsTheSame()
    {
        _level.SetPlayer("player.biped", Vector3.Zero);
        World world = _level.Start();
        Run(world, 30);
        Run(world, 45, Fire);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 90, Fire);
        ulong after = world.Checksum();
        (float heat, bool isOverheated) = FindHeat(world, world.Player.Biped);
        Assert.True(world.TryRestore(snapshot));
        Run(world, 90, Fire);
        Assert.Equal(after, world.Checksum());
        Assert.Equal((heat, isOverheated), FindHeat(world, world.Player.Biped));
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 90, Fire));
    }

    [Fact]
    public void AnActorsWeapon_StopsJustShortOfOverheating()
    {
        _level.Write("target.biped", """{ "tag": "biped", "version": 1, "health": 100000, "shield": 0 }""");
        _level.SetPlayer("target.biped", new Vector3(0, 0, -8));
        _level.Place("actors", "hot_guard.actor_variant", new Vector3(0, 0.97f, 0), "guard");
        World world = _level.Start();
        DatumHandle guard = _level.FindHandle(world, "guard");
        float hottest = 0;
        int overheated = 0;
        for (int i = 0; i < 600; i++)
        {
            world.Update();
            (float heat, bool isOverheated) = FindHeat(world, guard);
            hottest = Math.Max(hottest, heat);
            overheated += isOverheated ? 1 : 0;
        }

        Assert.True(hottest > 0.9f, $"The guard's weapon only got to {hottest}: did it fire?");
        Assert.True(hottest < 1);
        Assert.Equal(0, overheated);
    }

    // ---- What a starting location gives ----

    [Fact]
    public void AStartingLocation_CanGiveAnotherWeapon_AndNoGrenades()
    {
        _level.AddSquad("yard", "guards", "guard.actor_variant", [(new Vector3(0, 0.97f, 0), 0), (new Vector3(3, 0.97f, 0), 0), (new Vector3(6, 0.97f, 0), 0)]);
        _level.SetStartingLocation("yard", "guards", 1, "initial_weapon", _level.FindWeaponPaletteEntry("pistol.weapon"));
        _level.SetStartingLocation("yard", "guards", 2, "grenade_type", StartingGrenades.None);
        World world = _level.Start();
        Run(world, 2);
        var held = new List<(float X, string Weapon, int Grenades)>();
        foreach (DatumHandle handle in world.Objects)
        {
            if (world.Objects.Get(handle).Type == ObjectType.Biped)
            {
                BipedData biped = world.Bipeds.Get(handle);
                held.Add((MathF.Round(world.Objects.Get(handle).Position.X), world.Level.Definitions[world.Objects.Get(biped.Weapon).Definition].Path, biped.Grenades));
            }
        }

        held.Sort();
        Assert.Equal([(0, "rifle.weapon", 2), (3, "pistol.weapon", 2), (6, "rifle.weapon", 0)], held);

        // Being made as good as new gives back what each started with: the last one still has none.
        Assert.Null(world.Evaluate("(ai_renew yard)").Error);
        foreach (DatumHandle handle in world.Objects)
        {
            if (world.Objects.Get(handle).Type == ObjectType.Biped)
            {
                Assert.Equal(MathF.Round(world.Objects.Get(handle).Position.X) == 6 ? 0 : 2, world.Bipeds.Get(handle).Grenades);
            }
        }
    }
}
