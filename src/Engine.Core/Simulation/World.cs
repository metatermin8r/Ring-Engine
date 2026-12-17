using Engine.Core.Objects;
using Engine.Core.Scripting;

namespace Engine.Core.Simulation;

/// <summary>
/// A running level. The same level, seed and console commands always give exactly
/// the same result, tick for tick, with or without a window attached (Law 3).
/// </summary>
public sealed class World
{
    public World(Level level, IScriptOutput output, ulong seed = 0)
    {
        Level = level;
        Output = output;
        Objects = new ObjectSystem(this);
        Scripts = new ScriptSystem(this);
        Reset(seed);
    }

    /// <summary>What the state was built from.</summary>
    public Level Level { get; private set; }

    public GameState State { get; } = new();

    public ObjectSystem Objects { get; }

    public ScriptSystem Scripts { get; }

    public int Tick => State.Tick;

    /// <summary>Where messages go. Nothing in the simulation can read it back.</summary>
    internal IScriptOutput Output { get; }

    /// <summary>Starts the level again from the beginning.</summary>
    public void Reset(ulong seed)
    {
        State.Clear(Level.Fingerprint, seed);
        Objects.CreateLevel();
        Scripts.Start();
    }

    /// <summary>Switches to another level, or a newer version of the same one, and starts it.</summary>
    public void Reset(Level level, ulong seed)
    {
        Level = level;
        Reset(seed);
    }

    /// <summary>
    /// Switches to an edited version of the level without starting again. Placed
    /// objects that were changed jump to their new place, new ones appear, removed
    /// ones go, and everything else carries on. For editors only: the result no
    /// longer follows from the level and the seed, so it cannot be replayed.
    /// </summary>
    /// <returns>False if the scripts had to start again, because what they were running has changed.</returns>
    public bool Edit(Level next)
    {
        Level old = Level;
        int[] placements = old.Match(next);
        Level = next;
        State.Adopt(next.Fingerprint);
        Objects.ApplyEdit(old, placements);
        if (old.HasSameScript(next) && Scripts.TryRenumber(placements))
        {
            return true;
        }

        Scripts.Restart();
        return false;
    }

    /// <summary>
    /// Advances the simulation by one tick. The order of systems here affects the
    /// result, so changing it means raising the version in <see cref="GameState"/>.
    /// </summary>
    public void Update()
    {
        Scripts.Update();
        State.Tick++;
    }

    /// <summary>Runs one console expression, between ticks.</summary>
    public ScriptEvaluation Evaluate(string source) => Scripts.Evaluate(source);

    /// <summary>Writes a snapshot into a buffer of <see cref="GameState.SizeInBytes"/> bytes.</summary>
    public void Save(Span<byte> destination) => State.Serialize(destination);

    /// <summary>
    /// Goes back to a snapshot. Returns false, changing nothing, if the data is
    /// damaged or came from a different level.
    /// </summary>
    public bool TryRestore(ReadOnlySpan<byte> source) => State.TryDeserialize(source, Level.Fingerprint);

    public ulong Checksum() => State.Checksum();
}
