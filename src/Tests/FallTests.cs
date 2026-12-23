using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Landing: how hard, what it costs, and falling too far to live. Falls from 5 m
/// start to hurt and from 10 m hurt most, and nobody outlives one of 30 m.
/// </summary>
public sealed class FallTests : IDisposable
{
    private readonly TestLevel _level = new();

    public FallTests()
    {
        _level.Write("fall.damage_effect", """
            { "tag": "damage_effect", "version": 2, "damage_lower_bound": 10, "damage_upper_bound": [100, 100], "push": 0 }
            """);
        _level.Write("far.damage_effect", """
            { "tag": "damage_effect", "version": 2, "damage_lower_bound": 50, "damage_upper_bound": [50, 50], "push": 0 }
            """);
        _level.Write("game.globals", """
            {
              "tag": "globals", "version": 1, "harmful_falling_distance": [5, 10], "falling_damage": "fall.damage_effect",
              "maximum_falling_distance": 30, "distance_damage": "far.damage_effect"
            }
            """);
        _level.Write("body.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 50 }""");
        _level.Write("light.biped", """
            { "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 50, "flags": ["immune_to_falling_damage"] }
            """);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private void UseGlobals() => _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));

    /// <summary>Places a biped with its feet this far above the floor.</summary>
    private void Drop(string name, float height, float x, string tag = "body.biped") =>
        _level.Place("bipeds", tag, new Vector3(x, height + 0.95f, 0), name);

    private static void Run(World world, int ticks, PlayerInput? input = null)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private (float Health, float Shield) Read(World world, string name)
    {
        BipedData biped = world.Bipeds.Get(_level.FindHandle(world, name));
        return (biped.Health, biped.Shield);
    }

    [Fact]
    public void AFall_HurtsByHowFastItEnds_ShieldFirst()
    {
        UseGlobals();
        Drop("low", 3, 0);
        Drop("middle", 7.5f, 5);
        Drop("high", 12, 10);
        Drop("immune", 12, 15, "light.biped");
        World world = _level.Start();
        Run(world, 200);

        // Too short a fall to matter.
        Assert.Equal((100, 50), Read(world, "low"));

        // Halfway between the two heights is a little over halfway between the two speeds: about 59 of the 10 to 100.
        (float health, float shield) = Read(world, "middle");
        Assert.Equal(0, shield);
        Assert.InRange(health, 86, 96);

        // Past the second height it hurts no more than it would from there.
        Assert.Equal((50, 0), Read(world, "high"));
        Assert.Equal((100, 50), Read(world, "immune"));
    }

    [Fact]
    public void WithNothingSaidAboutFalls_NoneHurts()
    {
        Drop("high", 40, 0);
        World world = _level.Start();
        Run(world, 300);
        Assert.Equal((100, 50), Read(world, "high"));
        Assert.Equal(new TagBounds(0, 0), world.Level.HarmfulFallSpeed);
    }

    [Fact]
    public void FallingTooFar_KillsBeforeTheGround()
    {
        UseGlobals();
        Drop("doomed", 60, 0);
        Drop("immune", 60, 5, "light.biped");
        World world = _level.Start();
        DatumHandle doomed = _level.FindHandle(world, "doomed");
        float last = 0;
        for (int i = 0; i < 400 && world.Objects.Exists(doomed); i++)
        {
            last = world.Objects.Get(doomed).Position.Y;
            world.Update();
        }

        // A 30 m fall is as fast as anyone may go. It had come that far, and was still well off the ground.
        Assert.False(world.Objects.Exists(doomed));
        Assert.InRange(last, 15, 32);
        Run(world, 200);
        Assert.Equal((100, 50), Read(world, "immune"));
    }

    [Fact]
    public void AHardLanding_StopsItForAMoment_AndASoftOneDoesNot()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 50 }""");
        _level.SetPlayer("player.biped", new Vector3(0, 9, 0));
        World world = _level.Start();
        PlayerInput forward = PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None);
        for (int i = 0; i < 300 && world.Bipeds.Get(world.Player.Biped).IsOnGround == 0; i++)
        {
            world.Update(forward);
        }

        // 9 m is past the 12 m/s a body can take in its stride.
        BipedData biped = world.Bipeds.Get(world.Player.Biped);
        Assert.Equal(Landing.Hard, biped.Landing);
        Assert.Equal(45, biped.LandingEnd - world.Tick + 1);

        // Until it has recovered it slides to a stop, and jumping does nothing.
        Run(world, 20, forward);
        Vector3 stopped = world.Objects.Get(world.Player.Biped).Position;
        Run(world, 20, PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.Jump));
        Assert.Equal(stopped.Z, world.Objects.Get(world.Player.Biped).Position.Z, 0.02f);
        Assert.Equal(1, world.Bipeds.Get(world.Player.Biped).IsOnGround);
        Run(world, 30, forward);
        Assert.True(world.Objects.Get(world.Player.Biped).Position.Z < stopped.Z - 1);

        // Its own jump brings it down softly, and it keeps moving.
        world.Update(PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.Jump));
        Run(world, 5, forward);
        Assert.Equal(0, world.Bipeds.Get(world.Player.Biped).IsOnGround);
        for (int i = 0; i < 200 && world.Bipeds.Get(world.Player.Biped).IsOnGround == 0; i++)
        {
            world.Update(forward);
        }

        Assert.Equal(Landing.Soft, world.Bipeds.Get(world.Player.Biped).Landing);
        float landed = world.Objects.Get(world.Player.Biped).Position.Z;
        Run(world, 10, forward);
        Assert.True(world.Objects.Get(world.Player.Biped).Position.Z < landed - 0.5f);
    }

    [Fact]
    public void Falling_PlaysOutTheSameTwice_AndDoesNotAllocate()
    {
        UseGlobals();
        _level.Write("tough.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100000, "shield": 50 }""");
        Drop("middle", 7.5f, 5);
        Drop("high", 12, 10);
        Drop("tough", 12, 15, "tough.biped");
        World world = _level.Start();
        Run(world, 150);
        ulong checksum = world.Checksum();
        world.Reset(0);
        Run(world, 150);
        Assert.Equal(checksum, world.Checksum());

        // Lifted back up and dropped again, over and over: a hard landing that hurts each time.
        DatumHandle tough = _level.FindHandle(world, "tough");
        Vector3 top = world.Objects.Get(tough).Position + new Vector3(0, 12, 0);
        SteadyState.AssertNoAllocation(() =>
        {
            world.Objects.SetTransform(tough, top, Quaternion.Identity);
            Run(world, 120);
        });
        Assert.InRange(world.Bipeds.Get(tough).Health, 90000, 99000);
    }
}
