namespace Engine.Core.Simulation;

/// <summary>
/// The simulation's random number generator (SplitMix64). It is a plain value
/// that lives in the state block, so saving the state saves the sequence (Law 3).
/// </summary>
public struct SimulationRandom(ulong seed)
{
    private ulong _state = seed;

    public uint NextUInt()
    {
        _state += 0x9E3779B97F4A7C15;
        ulong z = _state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return (uint)((z ^ (z >> 31)) >> 32);
    }

    /// <summary>A number from 0 up to, but not including, <paramref name="count"/>.</summary>
    public uint Below(uint count)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        return (uint)((ulong)NextUInt() * count >> 32);
    }

    /// <summary>A number from 0 up to, but not including, 1.</summary>
    public float NextUnit() => (NextUInt() >> 8) * (1f / (1 << 24));
}
