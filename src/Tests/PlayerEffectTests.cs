using System.Numerics;
using Engine.Core.Simulation;

namespace Tests;

/// <summary>
/// The shake a script can run on the player's view and controller: Halo's player
/// effect. A script sets the most it moves, turns and rumbles, starts it rising to a
/// strength, and later lets it die away. All of it is in the state block, so a
/// checkpoint brings it back as it was.
/// </summary>
public sealed class PlayerEffectTests : IDisposable
{
    private readonly TestLevel _level = new();

    public PlayerEffectTests()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1 }""");
        _level.AddFloor();
        _level.SetPlayer("player.biped", Vector3.Zero);
    }

    public void Dispose() => _level.Dispose();

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None));
        }
    }

    private static void Do(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    [Fact]
    public void NothingShakes_UntilItIsStarted_ThenItRisesHoldsAndDiesAway()
    {
        World world = _level.Start();
        Do(world, "(player_effect_set_max_translation 0.1 0.2 0)");
        Do(world, "(player_effect_set_max_rotation 4 2 1)");
        Do(world, "(player_effect_set_max_vibrate 0.8 0.4)");
        Run(world, 10);
        Assert.Equal(0, world.Hud.FindEffectLevel(0));
        Assert.Equal((0, 0), world.Hud.FindRumble(0));

        // To three quarters over a second.
        Do(world, "(player_effect_start 0.75 1)");
        Run(world, 30);
        Assert.Equal(0.375f, world.Hud.FindEffectLevel(0), 0.001f);
        Run(world, 30);
        Assert.Equal(0.75f, world.Hud.FindEffectLevel(0), 0.001f);

        // There it stays, moving and turning the view and working the controller by that much of what was set.
        Run(world, 200);
        Assert.Equal(0.75f, world.Hud.FindEffectLevel(0), 0.001f);
        (Vector3 move, Vector3 turn) = world.Hud.FindEffectShake(0);
        Assert.Equal((new Vector3(0.075f, 0.15f, 0), new Vector3(3, 1.5f, 0.75f)), (move, turn));
        (float left, float right) = world.Hud.FindRumble(0);
        Assert.Equal((0.6f, 0.3f), (left, right), (a, b) => MathF.Abs(a.Item1 - b.Item1) < 0.001f && MathF.Abs(a.Item2 - b.Item2) < 0.001f);

        // Stopped, it dies away over the time given, from where it was.
        Do(world, "(player_effect_stop 2)");
        Run(world, 60);
        Assert.Equal(0.375f, world.Hud.FindEffectLevel(0), 0.001f);
        Run(world, 70);
        Assert.Equal(0, world.Hud.FindEffectLevel(0));
        Assert.Equal((0, 0), world.Hud.FindRumble(0));

        // And can be started again.
        Do(world, "(player_effect_start 1 0)");
        Assert.Equal(1, world.Hud.FindEffectLevel(0));
    }

    [Fact]
    public void StoppedWhileStillRising_ItFallsFromWhereItHadGot()
    {
        World world = _level.Start();
        Do(world, "(player_effect_set_max_vibrate 1 1)");
        Do(world, "(player_effect_start 1 2)");
        Run(world, 60);
        Assert.Equal(0.5f, world.Hud.FindEffectLevel(0), 0.001f);
        Do(world, "(player_effect_stop 1)");
        Run(world, 30);
        Assert.Equal(0.25f, world.Hud.FindEffectLevel(0), 0.001f);

        // Stopped with no time to die away in, it is gone at once.
        Do(world, "(player_effect_start 1 0)");
        Do(world, "(player_effect_stop 0)");
        Assert.Equal(0, world.Hud.FindEffectLevel(0));
    }

    [Fact]
    public void ACheckpoint_BringsTheShakeBackAsItWas_AndItChangesNothingElse()
    {
        World world = _level.Start();
        Run(world, 5);
        var plain = new byte[world.SnapshotSize];
        world.Save(plain);
        Run(world, 100);
        ulong without = world.Checksum();

        Assert.True(world.TryRestore(plain));
        Do(world, "(player_effect_set_max_rotation 5 5 5)");
        Do(world, "(player_effect_set_max_vibrate 1 0.5)");
        Do(world, "(player_effect_start 1 1)");
        Run(world, 30);
        var shaking = new byte[world.SnapshotSize];
        world.Save(shaking);
        Run(world, 70);

        // The shake is in the state block, so the checksum knows about it. The player is where they would have been.
        Assert.NotEqual(without, world.Checksum());
        Assert.True(world.TryRestore(shaking));
        Assert.Equal(0.5f, world.Hud.FindEffectLevel(0), 0.001f);
        SteadyState.AssertNoAllocation(() => Run(world, 60));
    }
}
