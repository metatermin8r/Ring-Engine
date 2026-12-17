using Engine.Core.Scripting;

namespace Engine.Core.Simulation;

/// <summary>A console command, and when it was given.</summary>
public sealed record ReplayCommand(int Tick, string Text);

/// <summary>Runs a level from the start, repeating recorded input and commands at the same ticks.</summary>
public static class Replay
{
    /// <summary>Returns the checksum at the start and after every <paramref name="interval"/> ticks.</summary>
    /// <param name="commands">In order of tick.</param>
    /// <param name="input">What the player did on each tick. After the end, nobody is at the controls.</param>
    public static ulong[] Run(
        Level level,
        ulong seed,
        int ticks,
        IReadOnlyList<ReplayCommand> commands,
        IReadOnlyList<PlayerInput> input,
        IScriptOutput output,
        int interval = 100)
    {
        using var world = new World(level, output, seed);
        var checksums = new List<ulong> { world.Checksum() };
        int next = 0;
        while (world.Tick < ticks)
        {
            for (; next < commands.Count && commands[next].Tick == world.Tick; next++)
            {
                world.Evaluate(commands[next].Text);
            }

            world.Update(world.Tick < input.Count ? input[world.Tick] : null);
            if (world.Tick % interval == 0 || world.Tick == ticks)
            {
                checksums.Add(world.Checksum());
            }
        }

        return [.. checksums];
    }
}
