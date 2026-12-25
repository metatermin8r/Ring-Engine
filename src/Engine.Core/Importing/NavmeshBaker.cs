using System.Numerics;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Recast;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

/// <summary>
/// Works out where characters can walk in a level. Cuts the scenery into a grid of
/// small upright blocks, keeps the tops that someone could stand on, then draws as
/// few flat pieces over them as it can. Everything runs on one thread: on several,
/// the pieces would come out in a different order each time, and so would paths.
/// </summary>
public static class NavmeshBaker
{
    /// <summary>Grid squares along each side of a tile. Tiles only keep the work in manageable pieces.</summary>
    private const int TileCells = 64;

    /// <summary>Heights are measured this many times more finely than distances along the ground.</summary>
    private const int HeightSteps = 4;

    /// <summary>Enough for a square 1.6 km across, at the usual size of character.</summary>
    private const int MaxTiles = 1 << 14;

    /// <summary>
    /// Corner cutting allowed when simplifying edges, in grid squares. More makes
    /// fewer pieces, but lets people brush against walls.
    /// </summary>
    private const float MaxEdgeError = 1;

    /// <summary>Jumps have to leave a little to spare, or landing them would be down to luck.</summary>
    private const float SpareHeight = 0.1f;
    private const float UsableSpeed = 0.9f;

    /// <summary>Makes a new navmesh tag for a level.</summary>
    /// <param name="definition">The definition of the navmesh tag type.</param>
    /// <param name="warnings">Anything in the level that had to be left out.</param>
    /// <exception cref="ImportException">There is nothing to walk on, or the level is too big.</exception>
    public static NavmeshTag Bake(ScenarioTag scenario, TagDefinition definition, out IReadOnlyList<string> warnings)
    {
        NavmeshWalker walker = NavmeshSource.FindWalker(scenario);

        float cell = NavmeshSource.FindCellSize(walker.Radius);
        List<Solid> solids = [.. NavmeshSource.FindSolids(scenario).Select(item => new Solid(item.Tag, item.Placement))];
        if (NavmeshSource.FindStructure(scenario) is StructureTag structure)
        {
            // Each piece of the level's walls and floors is taken by itself, as each piece of scenery is.
            ReadOnlySpan<int> starts = structure.PieceStarts;
            for (int i = 0; i < starts.Length; i++)
            {
                solids.Add(new Solid(structure, starts[i], i + 1 < starts.Length ? starts[i + 1] : structure.TriangleCount));
            }
        }

        if (solids.Count == 0)
        {
            throw new ImportException("The level has no walls and floors, and no solid scenery, to walk on.");
        }

        float tileSize = cell * TileCells;
        var corner = new Vector2(
            MathF.Floor(solids.Min(solid => solid.Low.X) / tileSize) * tileSize,
            MathF.Floor(solids.Min(solid => solid.Low.Z) / tileSize) * tileSize);
        var surfaces = new List<RcBuilderResult>();
        foreach (((int z, int x), List<Solid> inside) in GroupByTile(solids, corner, tileSize, RcConfig.CalcBorder(walker.Radius, cell) * cell))
        {
            RcBuilderResult surface = FindSurface(inside, walker, cell, corner, x, z);
            if (surface.Mesh.npolys > 0)
            {
                surfaces.Add(surface);
            }
        }

        if (surfaces.Count == 0)
        {
            throw new ImportException("There is nowhere in the level that its characters could stand.");
        }

        var problems = new List<string>();
        byte[] data = MakeData([]);
        if (scenario.JumpHints.Count > 0 || NavmeshSource.FindLifts(scenario).Any())
        {
            Navmesh plain = Navmesh.Read(data)!;
            data = MakeData([.. FindJumps(plain, scenario, walker, tileSize, problems), .. FindLifts(plain, scenario, walker, tileSize, problems)]);
        }

        warnings = problems;
        Navmesh mesh = Navmesh.Read(data) ?? throw new InvalidOperationException("The baker made a navmesh that it cannot read.");
        TagStruct tag = definition.CreateTag();
        foreach ((string name, object value) in new (string, object)[]
        {
            ("baked_from", NavmeshSource.FindHash(scenario)),
            ("height", walker.Height),
            ("radius", walker.Radius),
            ("polygon_count", Enumerable.Range(0, mesh.Mesh.GetMaxTiles()).Sum(i => mesh.Mesh.GetTile(i).data.header.offMeshBase)),
            ("data", new TagData(data)),
        })
        {
            tag = TagEdits.Set(definition.Struct, tag, name, value);
        }

        return (NavmeshTag)tag;

        byte[] MakeData(IReadOnlyList<Jump> jumps) =>
            Navmesh.Write(corner, tileSize, [.. surfaces.Select(surface => MakeTile(surface, walker, cell, jumps))]);
    }

    // ---- Where there is something to stand on ----

    /// <summary>Lists what is in or near each tile, in order. Tiles with nothing in them are left out.</summary>
    /// <param name="border">How far outside a tile things still matter. They keep people away from that edge.</param>
    private static SortedDictionary<(int Z, int X), List<Solid>> GroupByTile(
        List<Solid> solids, Vector2 corner, float tileSize, float border)
    {
        var tiles = new SortedDictionary<(int, int), List<Solid>>();
        foreach (Solid solid in solids)
        {
            // Tiles are counted from 0, so anything before the first one belongs to it.
            int firstX = Math.Max((int)((solid.Low.X - border - corner.X) / tileSize), 0);
            int firstZ = Math.Max((int)((solid.Low.Z - border - corner.Y) / tileSize), 0);
            int lastX = (int)((solid.High.X + border - corner.X) / tileSize);
            int lastZ = (int)((solid.High.Z + border - corner.Y) / tileSize);
            for (int z = firstZ; z <= lastZ; z++)
            {
                for (int x = firstX; x <= lastX; x++)
                {
                    if (!tiles.TryGetValue((z, x), out List<Solid>? inside))
                    {
                        tiles.Add((z, x), inside = []);
                        if (tiles.Count > MaxTiles)
                        {
                            throw new ImportException("The level is too big to generate pathfinding for.");
                        }
                    }

                    inside.Add(solid);
                }
            }
        }

        return tiles;
    }

    private static RcBuilderResult FindSurface(
        List<Solid> solids, NavmeshWalker walker, float cell, Vector2 corner, int tileX, int tileZ)
    {
        float cellHeight = cell / HeightSteps;

        // At exactly 0, rounding would rule out floors that are perfectly flat.
        float steepest = Math.Max(walker.SteepestSlope, 1);
        var config = new RcConfig(
            useTiles: true, TileCells, TileCells, RcConfig.CalcBorder(walker.Radius, cell), RcPartition.WATERSHED,
            cell, cellHeight,
            steepest, walker.Height, walker.Radius,
            // A hair more, so that rounding does not lose a whole unit of height.
            walker.StepHeight + cellHeight * 0.01f,
            minRegionArea: 1, mergeRegionArea: 16,
            edgeMaxLen: 12, MaxEdgeError, Navmesh.MaxCorners,
            detailSampleDist: 6, detailSampleMaxError: 1,
            filterLowHangingObstacles: true, filterLedgeSpans: true, filterWalkableLowHeightSpans: true,
            new RcAreaModification(RcRecast.RC_WALKABLE_AREA), buildMeshDetail: true);

        // A little of the neighboring tiles is included, so that the edges between them line up.
        float border = config.BorderSize * cell;
        float tileSize = TileCells * cell;

        // Heights are rounded up. Starting half a step down keeps round numbers, such as a floor at 0,
        // away from the point where the tiniest error would push them up by a whole step.
        float bottom = (MathF.Floor(solids.Min(solid => solid.Low.Y) / cellHeight) - 1.5f) * cellHeight;
        var low = new RcVec3f(corner.X + tileX * tileSize - border, bottom, corner.Y + tileZ * tileSize - border);
        var high = new RcVec3f(
            corner.X + (tileX + 1) * tileSize + border, solids.Max(solid => solid.High.Y) + 1, corner.Y + (tileZ + 1) * tileSize + border);
        int width = TileCells + config.BorderSize * 2;

        // The library would treat everything as hollow shells, and let people stand inside. A shape
        // that bulges outwards everywhere is solid between its bottom and its top in any grid square.
        var context = new RcContext();
        var columns = new List<(int Bottom, int Top, int Area)>?[width * width];
        foreach (Solid solid in solids)
        {
            RcHeightfield shell = Rasterize(solid.Triangles);
            for (int i = 0; i < shell.spans.Length; i++)
            {
                if (solid.BulgesOutwards && shell.spans[i] is RcSpan first)
                {
                    RcSpan last = first;
                    while (last.next is not null)
                    {
                        last = last.next;
                    }

                    (columns[i] ??= []).Add((first.smin, last.smax, last.area));
                }
                else
                {
                    // Any other shape keeps its surfaces as they are, to begin with.
                    for (RcSpan? span = shell.spans[i]; span is not null; span = span.next)
                    {
                        (columns[i] ??= []).Add((span.smin, span.smax, span.area));
                    }
                }
            }

            if (solid.BulgesOutwards)
            {
                continue;
            }

            // Then it is filled between each face that looks down and the next above it that looks
            // up, which is the inside of a closed shape. A floor with nothing under it stays a surface.
            RcHeightfield undersides = Rasterize(solid.FacingDown);
            RcHeightfield tops = Rasterize(solid.FacingUp);
            for (int i = 0; i < undersides.spans.Length; i++)
            {
                for (RcSpan? under = undersides.spans[i]; under is not null; under = under.next)
                {
                    RcSpan? top = tops.spans[i];
                    while (top is not null && top.smax < under.smin)
                    {
                        top = top.next;
                    }

                    if (top is not null)
                    {
                        (columns[i] ??= []).Add((under.smin, top.smax, top.area));
                    }
                }
            }

            RcHeightfield Rasterize(int[] triangles)
            {
                int[] areas = RcRecast.MarkWalkableTriangles(
                    context, steepest, solid.Points, triangles, triangles.Length / 3, config.WalkableAreaMod);
                var made = new RcHeightfield(width, width, low, high, cell, cellHeight, config.BorderSize);
                RcRasterizations.RasterizeTriangles(context, solid.Points, triangles, areas, areas.Length, made, config.WalkableClimb);
                return made;
            }
        }

        var field = new RcHeightfield(width, width, low, high, cell, cellHeight, config.BorderSize);
        for (int i = 0; i < columns.Length; i++)
        {
            foreach ((int from, int to, int area) in Merge(columns[i]))
            {
                RcRasterizations.AddSpan(field, i % width, i / width, from, to, area, 0);
            }
        }

        return new RcBuilder().Build(context, tileX, tileZ, null, config, field, keepInterResults: false);
    }

    /// <summary>Joins solid stretches that overlap. Whichever reaches highest decides if the top can be walked on.</summary>
    private static List<(int Bottom, int Top, int Area)> Merge(List<(int Bottom, int Top, int Area)>? column)
    {
        var merged = new List<(int Bottom, int Top, int Area)>();
        foreach ((int bottom, int top, int area) in column?.Order() ?? Enumerable.Empty<(int, int, int)>())
        {
            if (merged.Count == 0 || bottom > merged[^1].Top)
            {
                merged.Add((bottom, top, area));
                continue;
            }

            (int lowest, int highest, int under) = merged[^1];
            merged[^1] = (lowest, Math.Max(highest, top), top > highest ? area : top == highest ? Math.Max(area, under) : under);
        }

        return merged;
    }

    private static DtMeshData MakeTile(RcBuilderResult surface, NavmeshWalker walker, float cell, IReadOnlyList<Jump> jumps)
    {
        RcPolyMesh mesh = surface.Mesh;
        RcPolyMeshDetail detail = surface.MeshDetail;
        Array.Fill(mesh.flags, Navmesh.GroundFlag);
        return DtNavMeshBuilder.CreateNavMeshData(new DtNavMeshCreateParams
        {
            verts = mesh.verts,
            vertCount = mesh.nverts,
            polys = mesh.polys,
            polyFlags = mesh.flags,
            polyAreas = mesh.areas,
            polyCount = mesh.npolys,
            nvp = mesh.nvp,
            detailMeshes = detail.meshes,
            detailVerts = detail.verts,
            detailVertsCount = detail.nverts,
            detailTris = detail.tris,
            detailTriCount = detail.ntris,
            // Every tile is told about every jump, and keeps the ones that start inside it.
            offMeshConVerts = [.. jumps.SelectMany(jump => new[] { jump.Start, jump.End }).SelectMany(end => new[] { end.X, end.Y, end.Z })],
            offMeshConRad = [.. jumps.Select(_ => walker.Radius)],
            offMeshConFlags = [.. jumps.Select(jump => jump.Lift >= 0 ? Navmesh.LiftFlag : Navmesh.JumpFlag)],
            offMeshConAreas = [.. jumps.Select(_ => 1)],
            offMeshConDir = [.. jumps.Select(jump => jump.IsOneWay ? 0 : DtDetour.DT_OFFMESH_CON_BIDIR)],
            offMeshConUserID = [.. jumps.Select((jump, i) => jump.Lift >= 0 ? jump.Lift : i)],
            offMeshConCount = jumps.Count,
            tileX = surface.TileX,
            tileZ = surface.TileZ,
            bmin = mesh.bmin,
            bmax = mesh.bmax,
            walkableHeight = walker.Height,
            walkableRadius = walker.Radius,
            walkableClimb = walker.StepHeight,
            cs = cell,
            ch = cell / HeightSteps,
            buildBvTree = true,
        });
    }

    // ---- Jumps ----

    /// <summary>Keeps the jumps that characters can really make, moving their ends onto the mesh.</summary>
    private static List<Jump> FindJumps(
        Navmesh mesh, ScenarioTag scenario, NavmeshWalker walker, float tileSize, List<string> problems)
    {
        var finder = new PathFinder(mesh);
        float gravity = NavmeshSource.FindGravity(scenario);
        var jumps = new List<Jump>();
        for (int i = 0; i < scenario.JumpHints.Count; i++)
        {
            JumpHint hint = scenario.JumpHints[i];
            if (!TrySnap(hint.Start, out Vector3 start) || !TrySnap(hint.End, out Vector3 end))
            {
                string which = TrySnap(hint.Start, out _) ? "ends" : "starts";
                problems.Add($"Jump {i + 1} was left out, because it {which} somewhere nobody can stand.");
                continue;
            }

            bool there = CanJump(start, end);
            bool back = !hint.IsOneWay && CanJump(end, start);
            if (!there && !back)
            {
                problems.Add($"Jump {i + 1} was left out, because it is too high or too far.");
                continue;
            }

            jumps.Add(there ? new Jump(start, end, !back) : new Jump(end, start, true));
        }

        return jumps;

        // Nobody can stand right against an edge, so a jump placed there starts a little way back from it.
        bool TrySnap(Vector3 point, out Vector3 place) =>
            finder.TryFindNearest(point, new Vector3(walker.Radius * 2 + 0.3f, 0.5f, walker.Radius * 2 + 0.3f), out _, out place);

        // The library only joins neighboring tiles.
        bool CanJump(Vector3 from, Vector3 to) =>
            new Vector2(to.X - from.X, to.Z - from.Z).Length() <= tileSize && NavmeshBaker.CanJump(walker, gravity, from, to);
    }

    /// <summary>True if the least able walker in a level could jump from one place on the ground to another.</summary>
    internal static bool CanJump(NavmeshWalker walker, float gravity, Vector3 from, Vector3 to)
    {
        float up = MathF.Sqrt(2 * gravity * walker.JumpHeight);
        float time = Jumping.FindAirTime(up, to.Y + SpareHeight - from.Y, gravity);
        float distance = new Vector2(to.X - from.X, to.Z - from.Z).Length();
        return distance <= time * walker.RunSpeed * UsableSpeed;
    }

    /// <param name="Lift">For a link that is a ride on a lift: the lift's place among the level's machines. -1 for a jump.</param>
    private readonly record struct Jump(Vector3 Start, Vector3 End, bool IsOneWay, int Lift = -1);

    // ---- Lifts ----

    /// <summary>
    /// Links the two ends of every lift that carries riders, so that characters plan
    /// to ride it. Nobody places these: a lift is linked from the ground beside
    /// where it is shut to the ground beside where it is open, on whichever side has
    /// somewhere to stand.
    /// </summary>
    private static List<Jump> FindLifts(
        Navmesh mesh, ScenarioTag scenario, NavmeshWalker walker, float tileSize, List<string> problems)
    {
        var finder = new PathFinder(mesh);
        var lifts = new List<Jump>();
        foreach ((int index, MachinePlacement placed, DeviceMachineTag tag) in NavmeshSource.FindLifts(scenario))
        {
            Quaternion rotation = Angles.ToQuaternion(placed.Rotation);
            Vector3 gone = Vector3.Transform(DeviceSystem.FindOffset(tag, 1), rotation);
            string name = placed.Name.Length > 0 ? $"The lift '{placed.Name}'" : $"Lift {index + 1}";
            if (gone.Length() < 0.01f || (tag.MachineFlags & MachineFlags.Deck) != 0)
            {
                // It goes nowhere, or it is something to fight on and not a way from one floor to another.
                continue;
            }

            if (!TryFindStep(Vector3.Zero, out Vector3 shut) || !TryFindStep(gone, out Vector3 open))
            {
                string which = TryFindStep(Vector3.Zero, out _) ? "open" : "shut";
                problems.Add($"{name} will not be used, because there is nowhere to stand beside its {which} end.");
                continue;
            }

            // The library only joins neighboring tiles.
            if (new Vector2(open.X - shut.X, open.Z - shut.Z).Length() > tileSize)
            {
                problems.Add($"{name} will not be used, because it goes too far sideways.");
                continue;
            }

            lifts.Add(new Jump(shut, open, false, index));

            // A lift with switches goes only for a switch. If nobody could reach one at an end, to send for
            // the lift from beside it and to send it from on it, the lift is no use from that end.
            List<Vector3> switches = [.. scenario.Machines
                .Where(other => placed.PositionGroup >= 0 && other.PositionGroup == placed.PositionGroup
                    && (uint)other.Palette < (uint)scenario.MachinePalette.Count
                    && scenario.MachinePalette[other.Palette].Machine.Tag is DeviceMachineTag { ControlType: not ControlType.None })
                .Select(other => other.Position)];
            foreach ((string which, Vector3 offset, Vector3 beside) in ((string, Vector3, Vector3)[])[("shut", Vector3.Zero, shut), ("open", gone, open)])
            {
                Vector3 reach = new(0, walker.Height / 2, 0);
                if (switches.Count > 0 && !switches.Exists(control =>
                    Vector3.Distance(beside + reach, control) < NavigationSystem.SwitchSearch
                    && NavigationSystem.TryFindStand(placed.Position + offset, rotation, tag.Size, control, walker.Height / 2, out _)))
                {
                    problems.Add($"{name} has switches, but none that can be reached from it at its {which} end, so nobody will take it from there.");
                }
            }

            // Somewhere on the mesh just beyond one of its four sides, about level with its top.
            bool TryFindStep(Vector3 offset, out Vector3 place)
            {
                Vector3 top = placed.Position + offset + Vector3.Transform(new Vector3(0, tag.Size.Y / 2, 0), rotation);
                float beyond = walker.Radius + 0.2f;
                foreach (Vector3 side in (ReadOnlySpan<Vector3>)[
                    new(tag.Size.X / 2 + beyond, 0, 0), new(-tag.Size.X / 2 - beyond, 0, 0), new(0, 0, tag.Size.Z / 2 + beyond), new(0, 0, -tag.Size.Z / 2 - beyond)])
                {
                    Vector3 beside = top + Vector3.Transform(side, rotation);
                    if (finder.TryFindNearest(beside, new Vector3(0.25f, walker.StepHeight + 0.1f, 0.25f), out _, out place))
                    {
                        return true;
                    }
                }

                place = default;
                return false;
            }
        }

        return lifts;
    }

    /// <summary>A piece of scenery, or of the level's walls and floors, as triangles, where it is.</summary>
    private sealed class Solid
    {
        public Solid(SceneryTag tag, SceneryPlacement placement)
        {
            Quaternion rotation = Angles.ToQuaternion(placement.Rotation);
            (ModelVertex[] vertices, Triangles) = ShapeGeometry.Create(tag.Shape, tag.Size);
            Vector3[] placed = [.. vertices.Select(vertex => placement.Position + Vector3.Transform(vertex.Position, rotation))];
            Points = [.. placed.SelectMany(point => new[] { point.X, point.Y, point.Z })];
            Low = placed.Aggregate(Vector3.Min);
            High = placed.Aggregate(Vector3.Max);
            BulgesOutwards = true;
            FacingDown = FacingUp = [];
        }

        /// <summary>One piece of a structure: the triangles from one number up to another.</summary>
        public Solid(StructureTag structure, int first, int end)
        {
            // Only the corners this piece uses, numbered from 0 in the order they are met.
            ReadOnlySpan<Vector3> vertices = structure.Vertices;
            ReadOnlySpan<StructureTriangle> triangles = structure.Triangles[first..end];
            var numbers = new Dictionary<int, int>();
            var placed = new List<Vector3>();
            var corners = new List<int>();
            var down = new List<int>();
            var up = new List<int>();
            foreach (StructureTriangle triangle in triangles)
            {
                int a = Number(triangle.A, vertices);
                int b = Number(triangle.B, vertices);
                int c = Number(triangle.C, vertices);
                corners.AddRange([a, b, c]);
                float lean = Vector3.Normalize(Vector3.Cross(placed[b] - placed[a], placed[c] - placed[a])).Y;
                if (lean < -0.01f)
                {
                    down.AddRange([a, b, c]);
                }
                else if (lean > 0.01f)
                {
                    up.AddRange([a, b, c]);
                }
            }

            // It bulges outwards everywhere if none of its corners is in front of any of its faces.
            // Every brush is like that, and every piece left when one is cut. A sculpted one is not.
            bool bulges = true;
            foreach (StructureTriangle triangle in triangles)
            {
                Vector3 a = vertices[triangle.A];
                Vector3 normal = Vector3.Normalize(Vector3.Cross(vertices[triangle.B] - a, vertices[triangle.C] - a));
                foreach (Vector3 point in placed)
                {
                    bulges &= Vector3.Dot(point - a, normal) <= 0.001f;
                }
            }

            Points = [.. placed.SelectMany(point => new[] { point.X, point.Y, point.Z })];
            Triangles = [.. corners];
            (FacingDown, FacingUp) = ([.. down], [.. up]);
            Low = placed.Aggregate(Vector3.Min);
            High = placed.Aggregate(Vector3.Max);
            BulgesOutwards = bulges;

            int Number(int corner, ReadOnlySpan<Vector3> all)
            {
                if (!numbers.TryGetValue(corner, out int number))
                {
                    number = placed.Count;
                    placed.Add(all[corner]);
                    numbers.Add(corner, number);
                }

                return number;
            }
        }

        public float[] Points { get; }

        public int[] Triangles { get; }

        /// <summary>True for a shape with no dents, which is solid from its bottom to its top wherever it is.</summary>
        public bool BulgesOutwards { get; }

        /// <summary>The triangles that look down, and the ones that look up. Only used for a shape with dents.</summary>
        public int[] FacingDown { get; }

        public int[] FacingUp { get; }

        public Vector3 Low { get; }

        public Vector3 High { get; }
    }
}
