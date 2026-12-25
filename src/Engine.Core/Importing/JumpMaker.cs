using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

/// <summary>
/// Finds the places in a level where characters could jump down from a ledge, up
/// onto one, or across a gap, and puts a jump there. In Halo a designer draws every
/// one of these by hand. They still can here: this saves doing the obvious ones.
/// </summary>
public sealed partial class Importer
{
    /// <summary>Jumps are tried this far apart along an edge, and no two are kept with both ends nearer each other than this.</summary>
    private const float JumpSpacing = 3;

    /// <summary>How far out from an edge a landing is looked for, at the most, and in steps of what.</summary>
    private const float FurthestJump = 4;
    private const float JumpStep = 0.25f;

    /// <summary>A landing has to be within this of straight out from the edge.</summary>
    private const float LandingSlack = 0.25f;

    /// <summary>How far in from the edge a jump starts and lands.</summary>
    private const float BackFromEdge = 0.15f;

    /// <summary>With no fall damage in the level, nobody is sent down a drop deeper than this.</summary>
    private const float DeepestDrop = 5;

    /// <summary>A jump is only worth having if walking there is this many times as far, and at least this far.</summary>
    private const float WorthJumping = 3;
    private const float LeastDetour = 6;

    /// <summary>The height above the higher end that has to be clear, and the size of the ball that is swept to find out.</summary>
    private const float ChestHeight = 1;
    private const float SweepRadius = 0.3f;

    /// <summary>
    /// Works out a level's jumps again and bakes its pathfinding with them, for a level
    /// that is open in an editor. Jumps placed by hand are kept. Nothing is saved.
    /// </summary>
    /// <returns>The navmesh tag, how many jumps were made, and anything worth saying.</returns>
    /// <exception cref="ImportException">It could not be done. Nothing was changed.</exception>
    public static (TagDocument Navmesh, int Count, IReadOnlyList<string> Notes) GenerateJumps(TagWorkspace workspace, TagDocument level)
    {
        var scenario = (ScenarioTag)level.Slot.Tag;
        TagStructDefinition definition = level.Slot.Definition.Struct;
        TagField field = definition.Fields.First(field => field.Name == "jump_hints");

        // The ones placed by hand stay. The walkable area is worked out with only those, and looked over for more.
        ITagBlock kept = scenario.JumpHints;
        for (int i = scenario.JumpHints.Count - 1; i >= 0; i--)
        {
            kept = scenario.JumpHints[i].IsGenerated ? TagEdits.Remove(kept, i) : kept;
        }

        var plain = (ScenarioTag)definition.With(scenario, field, kept);
        NavmeshTag baked = NavmeshBaker.Bake(plain, workspace.Library.Types.Find("navmesh")!, out _);
        if (baked.Mesh is not Navmesh mesh)
        {
            throw new ImportException("The level has nowhere to walk, so there is nowhere to jump.");
        }

        List<(Vector3 Start, Vector3 End)> found;
        Level loaded;
        try
        {
            loaded = Level.Load(level.Slot);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            throw new ImportException($"The level could not be started to look for jumps. {exception.Message}");
        }

        using (var world = new World(loaded, new TextScriptOutput(TextWriter.Null)))
        {
            found = FindJumps(world, mesh, plain, field.MaxCount - kept.Count);
        }

        ITagBlock hints = kept;
        foreach ((Vector3 start, Vector3 end) in found)
        {
            TagStruct hint = Set(field.Element!, field.Element!.Create(), ("start", start), ("end", end), ("is_generated", true));
            hints = TagEdits.Insert(field, hints, hints.Count, hint);
        }

        level.Edit((Tag)definition.With(scenario, field, hints));
        (TagDocument navmesh, IReadOnlyList<string> warnings) = GeneratePathfinding(workspace, level);
        return (navmesh, found.Count, warnings);
    }

    /// <summary>Does the same for a level by name, and saves it and its navmesh.</summary>
    /// <param name="levelName">The level, without its type, such as <c>levels/demo</c>.</param>
    /// <exception cref="ImportException">It could not be done.</exception>
    public static ImportResult GenerateJumps(TagLibrary library, string levelName, out int count)
    {
        var importer = new Importer(library, fresh: false);
        if (importer._workspace.Open(levelName + ".scenario", out string? error) is not TagDocument level)
        {
            throw new ImportException(error!);
        }

        (TagDocument navmesh, count, IReadOnlyList<string> notes) = GenerateJumps(importer._workspace, level);
        importer.Save(navmesh, navmesh.Slot.Tag);
        importer.Save(level, level.Slot.Tag);
        return new ImportResult(importer._written, notes);
    }

    /// <summary>
    /// Looks out from every edge of the walkable area for somewhere to land, and keeps
    /// the jumps that the least able walker could make, that nothing solid is in the
    /// way of, and that save a long walk.
    /// </summary>
    /// <param name="world">The level, started, for finding what is in the way. Only what never moves counts.</param>
    /// <param name="scenario">The level without the jumps that were made before.</param>
    /// <param name="room">The most jumps to make.</param>
    private static List<(Vector3 Start, Vector3 End)> FindJumps(World world, Navmesh mesh, ScenarioTag scenario, int room)
    {
        NavmeshWalker walker = NavmeshSource.FindWalker(scenario);
        float gravity = NavmeshSource.FindGravity(scenario);
        GlobalsTag globals = scenario.Globals.Tag ?? new GlobalsTag();
        float deepest = globals.HarmfulFallingDistance.Min > 0 ? globals.HarmfulFallingDistance.Min : DeepestDrop;
        float nearest = 2 * walker.Radius + NavmeshSource.FindCellSize(walker.Radius);
        var finder = new PathFinder(mesh);
        var corners = new PathCorner[WalkCorners.Count];
        var jumps = new List<(Vector3 Start, Vector3 End)>();
        foreach ((Vector3 from, Vector3 to, Vector3 outward) in mesh.FindLedges())
        {
            float length = Vector3.Distance(from, to);
            int tries = Math.Max(1, (int)(length / JumpSpacing));
            for (int i = 0; i < tries && length >= 0.4f && jumps.Count < room; i++)
            {
                Vector3 edge = Vector3.Lerp(from, to, (i + 0.5f) / tries);
                if (!TryFindLanding(edge, out Vector3 landing)
                    || !finder.TryFindNearest(edge - outward * BackFromEdge, new Vector3(0.3f, 0.5f, 0.3f), out long startPiece, out Vector3 start)
                    || !finder.TryFindNearest(landing + outward * BackFromEdge, new Vector3(0.3f, 0.5f, 0.3f), out long endPiece, out Vector3 end))
                {
                    continue;
                }

                // Down no further than is safe, and one way or the other within what the least able walker can jump.
                bool there = NavmeshBaker.CanJump(walker, gravity, start, end);
                bool back = NavmeshBaker.CanJump(walker, gravity, end, start);
                if (MathF.Abs(end.Y - start.Y) > deepest || (!there && !back) || !IsClear(start, end))
                {
                    continue;
                }

                // How far it is to walk there, corner to corner. A way with more corners than fit is a long one.
                FoundPath walk = finder.Find(startPiece, start, endPiece, end, corners);
                float walked = 0;
                for (int corner = 0; corner < walk.CornerCount; corner++)
                {
                    walked += Vector3.Distance(corner == 0 ? start : corners[corner - 1].Position, corners[corner].Position);
                }

                if (walk.End == PathEnd.Goal && walked <= Math.Max(Vector3.Distance(start, end) * WorthJumping, LeastDetour))
                {
                    // It is hardly further to walk.
                    continue;
                }

                (Vector3 Start, Vector3 End) jump = there ? (start, end) : (end, start);
                if (!jumps.Concat(scenario.JumpHints.Select(hint => (hint.Start, hint.End))).Any(other => IsSame(jump, other)))
                {
                    jumps.Add(jump);
                }
            }

            bool TryFindLanding(Vector3 edge, out Vector3 landing)
            {
                for (float far = nearest; far <= FurthestJump; far += JumpStep)
                {
                    // About level with the edge first, then lower down.
                    Vector3 over = edge + outward * far;
                    float low = (deepest - walker.JumpHeight) / 2;
                    if ((finder.TryFindNearest(over, new Vector3(0.2f, walker.JumpHeight, 0.2f), out _, out landing)
                        || (low > 0 && finder.TryFindNearest(
                            over - new Vector3(0, walker.JumpHeight + low, 0), new Vector3(0.2f, low, 0.2f), out _, out landing)))
                        && new Vector2(landing.X - over.X, landing.Z - over.Z).Length() <= LandingSlack)
                    {
                        return true;
                    }
                }

                landing = default;
                return false;
            }
        }

        return jumps;

        static bool IsSame((Vector3 Start, Vector3 End) a, (Vector3 Start, Vector3 End) b) =>
            (Vector3.Distance(a.Start, b.Start) < JumpSpacing && Vector3.Distance(a.End, b.End) < JumpSpacing)
            || (Vector3.Distance(a.Start, b.End) < JumpSpacing && Vector3.Distance(a.End, b.Start) < JumpSpacing);

        // Straight across at the height of the higher end, at the chest and at the head, then straight down onto the lower end.
        bool IsClear(Vector3 start, Vector3 end)
        {
            (Vector3 high, Vector3 low) = start.Y >= end.Y ? (start, end) : (end, start);
            Vector3 across = new Vector3(low.X, high.Y, low.Z) - high;
            float distance = across.Length();
            foreach (float height in (ReadOnlySpan<float>)[ChestHeight, Math.Max(walker.Height - SweepRadius, ChestHeight)])
            {
                Vector3 from = high + new Vector3(0, height, 0);
                if (distance > 0.01f && RayCaster.Cast(world, from, across / distance, distance, RayTarget.Scenery, SweepRadius) is not null)
                {
                    return false;
                }
            }

            float drop = high.Y + ChestHeight - (low.Y + SweepRadius + 0.1f);
            return drop <= 0.01f
                || RayCaster.Cast(world, new Vector3(low.X, high.Y + ChestHeight, low.Z), -Vector3.UnitY, drop, RayTarget.Scenery, SweepRadius) is null;
        }
    }
}
