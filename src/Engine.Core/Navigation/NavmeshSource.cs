using System.Globalization;
using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Navigation;

/// <summary>
/// Who a level's navmesh has to suit. It has room for the biggest biped of the
/// usual size in the level, and only asks for what the least able one of any size
/// can do. A biped whose AI size is large or huge is not counted for room.
/// </summary>
internal readonly record struct NavmeshWalker(
    float Height, float Radius, float StepHeight, float SteepestSlope, float JumpHeight, float RunSpeed);

/// <summary>Everything in a level that decides what its navmesh should be.</summary>
internal static class NavmeshSource
{
    /// <summary>Raise this whenever the baker would give a different answer for the same level.</summary>
    private const int BakerVersion = 1;

    public static NavmeshWalker FindWalker(ScenarioTag scenario)
    {
        List<BipedTag> bipeds = [.. scenario.BipedPalette.Select(entry => entry.Biped.Tag)
            .Concat(scenario.ActorPalette.Select(entry => entry.Actor.Tag?.Unit.Tag))
            .Append(scenario.Player.Tag).OfType<BipedTag>()

            // A flyer never walks, so the navmesh is not made to fit it.
            .Where(biped => !biped.Flies)];
        if (bipeds.Count == 0)
        {
            bipeds.Add(new BipedTag());
        }

        // One walkable area, made for those of the usual size, as in Halo 2. A big biped finds its way on the
        // same one, so it does not shut the rest out of narrow places. A level of nothing but big ones is made for them.
        List<BipedTag> usual = [.. bipeds.Where(biped => !AiSizes.IsBig(biped.AiSize))];
        usual = usual.Count == 0 ? bipeds : usual;
        return new NavmeshWalker(
            usual.Max(biped => biped.Size.Y),
            usual.Max(biped => biped.Radius),
            bipeds.Min(biped => biped.StepHeight),
            bipeds.Min(biped => biped.SteepestSlope),
            bipeds.Min(biped => biped.JumpHeight),
            bipeds.Min(biped => biped.RunSpeed));
    }

    /// <summary>
    /// How fine the grid is that a navmesh for a walker this wide is made on. Fine enough for
    /// the gap between the grid and the walls to stay small, next to a person.
    /// </summary>
    public static float FindCellSize(float radius) => MathF.Round(Math.Clamp(radius / 1.75f, 0.1f, 0.5f), 2);

    public static float FindGravity(ScenarioTag scenario) => (scenario.Physics.Tag ?? new PhysicsSettingsTag()).Gravity;

    /// <summary>The scenery that can be stood on or walked into. Everything that can move is left out.</summary>
    public static IEnumerable<(SceneryTag Tag, SceneryPlacement Placement)> FindSolids(ScenarioTag scenario)
    {
        foreach (SceneryPlacement item in scenario.Scenery)
        {
            if (item.Palette >= 0 && item.Palette < scenario.SceneryPalette.Count
                && scenario.SceneryPalette[item.Palette].Scenery.Tag is { IsSolid: true } tag)
            {
                yield return (tag, item);
            }
        }
    }

    /// <summary>The level's walls and floors, if it has any that can be used.</summary>
    public static StructureTag? FindStructure(ScenarioTag scenario) =>
        scenario.Structure is { Slot.State: TagState.Loaded, Tag: StructureTag structure }
            && structure.TriangleCount > 0 && structure.FindDataProblem() is null ? structure : null;

    /// <summary>The placed machines that carry riders from one place to another, each with its number among the level's machines.</summary>
    public static IEnumerable<(int Index, MachinePlacement Placed, DeviceMachineTag Tag)> FindLifts(ScenarioTag scenario)
    {
        for (int i = 0; i < scenario.Machines.Count; i++)
        {
            MachinePlacement placed = scenario.Machines[i];
            if ((uint)placed.Palette < (uint)scenario.MachinePalette.Count
                && scenario.MachinePalette[placed.Palette].Machine.Tag is DeviceMachineTag { MachineType: MachineType.Platform } tag
                && (tag.MachineFlags & MachineFlags.EarlyMover) != 0 && placed.NotPlaced == NotPlaced.None)
            {
                yield return (i, placed, tag);
            }
        }
    }

    /// <summary>Changes whenever the navmesh would need to be made again.</summary>
    public static string FindHash(ScenarioTag scenario)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(BakerVersion);
        NavmeshWalker walker = FindWalker(scenario);
        foreach (float value in (ReadOnlySpan<float>)
            [walker.Height, walker.Radius, walker.StepHeight, walker.SteepestSlope, walker.JumpHeight, walker.RunSpeed, FindGravity(scenario)])
        {
            writer.Write(value);
        }

        // Only values straight from the tags: anything calculated could differ slightly on another PC.
        foreach ((SceneryTag tag, SceneryPlacement placement) in FindSolids(scenario))
        {
            writer.Write((int)tag.Shape);
            Write(tag.Size);
            Write(placement.Position);
            Write(placement.Rotation);
        }

        foreach (JumpHint jump in scenario.JumpHints)
        {
            writer.Write(jump.IsOneWay);
            Write(jump.Start);
            Write(jump.End);
        }

        // Lifts that characters ride. A level with none adds nothing, so its hash is what it always was.
        foreach ((_, MachinePlacement placed, DeviceMachineTag lift) in FindLifts(scenario))
        {
            Write(lift.Size);
            Write(Objects.DeviceSystem.FindOffset(lift, 1));
            Write(placed.Position);
            Write(placed.Rotation);
        }

        // The level's walls and floors, exactly as they are stored. A level with none adds nothing,
        // so the hash of one that never had any is what it always was.
        if (FindStructure(scenario) is StructureTag structure)
        {
            writer.Write(structure.PieceCount);
            writer.Write(structure.TriangleCount);
            writer.Write(structure.Collision.Bytes);
        }

        return StateHash.Compute(stream.ToArray()).ToString("x16", CultureInfo.InvariantCulture);

        void Write(Vector3 value)
        {
            writer.Write(value.X);
            writer.Write(value.Y);
            writer.Write(value.Z);
        }
    }
}
