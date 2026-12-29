using Engine.Core.Simulation;

namespace Engine.Core.Rendering;

/// <summary>
/// What a picture of a level leaves out, because somebody editing it has hidden it to see past it.
/// It is all still there: this changes only what is drawn, and never the level or the simulation.
/// </summary>
public sealed class HiddenSet
{
    public HashSet<DatumHandle> Objects { get; } = [];

    /// <summary>Which of the scenario's placed decals, by number.</summary>
    public HashSet<int> Decals { get; } = [];

    /// <summary>Which of its fog planes, by number.</summary>
    public HashSet<int> FogPlanes { get; } = [];

    public void Clear()
    {
        Objects.Clear();
        Decals.Clear();
        FogPlanes.Clear();
    }
}
