using System.Numerics;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Recast;
using Engine.Core.Navigation;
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

        // Fine enough for the gap between the grid and the walls to stay small, next to a person.
        float cell = MathF.Round(Math.Clamp(walker.Radius / 1.75f, 0.1f, 0.5f), 2);
        List<Solid> solids = [.. NavmeshSource.FindSolids(scenario).Select(item => new Solid(item.Tag, item.Placement))];
        if (solids.Count == 0)
        {
            throw new ImportException("The level has no solid scenery to walk on.");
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
        if (scenario.JumpHints.Count > 0)
        {
            data = MakeData(FindJumps(Navmesh.Read(data)!, scenario, walker, tileSize, problems));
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

        // The library would treat scenery as hollow shells, and let people stand inside. These shapes all
        // bulge outwards, so whatever is between the bottom and top of one in any grid square is solid.
        var context = new RcContext();
        var columns = new List<(int Bottom, int Top, int Area)>?[width * width];
        foreach (Solid solid in solids)
        {
            int[] areas = RcRecast.MarkWalkableTriangles(
                context, steepest, solid.Points, solid.Triangles, solid.Triangles.Length / 3, config.WalkableAreaMod);
            var shell = new RcHeightfield(width, width, low, high, cell, cellHeight, config.BorderSize);
            RcRasterizations.RasterizeTriangles(
                context, solid.Points, solid.Triangles, areas, areas.Length, shell, config.WalkableClimb);
            for (int i = 0; i < shell.spans.Length; i++)
            {
                if (shell.spans[i] is RcSpan first)
                {
                    RcSpan last = first;
                    while (last.next is not null)
                    {
                        last = last.next;
                    }

                    (columns[i] ??= []).Add((first.smin, last.smax, last.area));
                }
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
            offMeshConFlags = [.. jumps.Select(_ => Navmesh.JumpFlag)],
            offMeshConAreas = [.. jumps.Select(_ => 1)],
            offMeshConDir = [.. jumps.Select(jump => jump.IsOneWay ? 0 : DtDetour.DT_OFFMESH_CON_BIDIR)],
            offMeshConUserID = [.. jumps.Select((_, i) => i)],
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

        bool CanJump(Vector3 from, Vector3 to)
        {
            float up = MathF.Sqrt(2 * gravity * walker.JumpHeight);
            float time = Jumping.FindAirTime(up, to.Y + SpareHeight - from.Y, gravity);
            float distance = new Vector2(to.X - from.X, to.Z - from.Z).Length();

            // The library only joins neighboring tiles.
            return distance <= tileSize && distance <= time * walker.RunSpeed * UsableSpeed;
        }
    }

    private readonly record struct Jump(Vector3 Start, Vector3 End, bool IsOneWay);

    /// <summary>A piece of scenery as triangles, where it is placed.</summary>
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
        }

        public float[] Points { get; }

        public int[] Triangles { get; }

        public Vector3 Low { get; }

        public Vector3 High { get; }
    }
}
