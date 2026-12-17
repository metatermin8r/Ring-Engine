using Engine.Core.Scripting;

namespace Engine.Core.Simulation;

/// <summary>Something done to a running level from outside, and when. Until there is a player, that means console commands.</summary>
public sealed record ReplayCommand(int Tick, string Text);

/// <summary>Runs a level from the start, repeating recorded commands at the same ticks.</summary>
public static class Replay
{
    /// <summary>Returns the checksum at the start and after every <paramref name="interval"/> ticks.</summary>
    /// <param name="commands">In order of tick.</param>
    public static ulong[] Run(
        Level level, ulong seed, int ticks, IReadOnlyList<ReplayCommand> commands, IScriptOutput output, int interval = 100)
    {
        var world = new World(level, output, seed);
        var checksums = new List<ulong> { world.Checksum() };
        int next = 0;
        while (world.Tick < ticks)
        {
            for (; next < commands.Count && commands[next].Tick == world.Tick; next++)
            {
                world.Evaluate(commands[next].Text);
            }

            world.Update();
            if (world.Tick % interval == 0 || world.Tick == ticks)
            {
                checksums.Add(world.Checksum());
            }
        }

        return [.. checksums];
    }
}
