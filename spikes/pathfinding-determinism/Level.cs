using System.Numerics;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Detour.Io;
using DotRecast.Recast;
using DotRecast.Recast.Geom;

/// <summary>A solid block: centre of its base, half width and depth, height, and turn around Y.</summary>
record struct Block(Vector3 Base, float HalfX, float HalfZ, float Height, float Turn)
{
    public readonly Vector3 ToWorld(float x, float y, float z)
    {
        (float sin, float cos) = MathF.SinCos(Turn);
        return Base + new Vector3(x * cos + z * sin, y, z * cos - x * sin);
    }

    /// <summary>How far a point is from the sides, seen from above. 0 inside.</summary>
    public readonly float DistanceFrom(Vector3 point)
    {
        (float sin, float cos) = MathF.SinCos(Turn);
        Vector3 d = point - Base;
        float x = MathF.Max(MathF.Abs(d.X * cos - d.Z * sin) - HalfX, 0), z = MathF.Max(MathF.Abs(d.X * sin + d.Z * cos) - HalfZ, 0);
        return MathF.Sqrt(x * x + z * z);
    }
}

/// <summary>A made-up level: a floor, blocks to walk around, low blocks to jump on, and platforms with ramps.</summary>
sealed class Level
{
    // The trooper's numbers from tags/objects/characters/trooper/trooper.biped.
    public const float Radius = 0.35f, Height = 1.9f, Step = 0.4f, Slope = 45, Speed = 5.5f;
    const float Cell = 0.2f, CellHeight = 0.1f;
    const int TileCells = 64, MaxVerts = 6;

    public readonly float Half;
    public readonly List<Block> Blocks = [];
    readonly List<float> _points = [];
    readonly List<int> _triangles = [];
    readonly List<(Vector3 From, Vector3 To)> _jumps = [];
    public int JumpCount => _jumps.Count;

    public Level(float half, int blocks)
    {
        Half = half;
        ulong random = 42;
        Quad(new(-half, 0, -half), new(-half, 0, half), new(half, 0, half), new(half, 0, -half));
        for (int i = 0; i < blocks; i++)
        {
            var at = new Vector3(Roll(ref random, -half + 5, half - 5), 0, Roll(ref random, -half + 5, half - 5));
            bool low = i % 4 == 0;
            var block = new Block(at, Roll(ref random, 1, 3), Roll(ref random, 1, 3), low ? 1.2f : 3, Roll(ref random, 0, 3));
            Add(block);
            if (low) _jumps.Add((block.ToWorld(block.HalfX + 0.8f, 0, 0), block.ToWorld(block.HalfX - 0.7f, 1.2f, 0)));
        }

        for (int i = 0; i < Math.Max(2, blocks / 30); i++)
        {
            var block = new Block(new(Roll(ref random, -half + 14, half - 14), 0, Roll(ref random, -half + 14, half - 14)), 4, 4, 3, Roll(ref random, 0, 3));
            Add(block);
            Vector3 a = block.ToWorld(4, 3, -1.5f), b = block.ToWorld(4, 3, 1.5f), c = block.ToWorld(10, 0, 1.5f), d = block.ToWorld(10, 0, -1.5f);
            Quad(a, b, c, d);
        }
    }

    public static float Roll(ref ulong state, float from, float to)
    {
        ulong z = state += 0x9E3779B97F4A7C15;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return from + (to - from) * ((z ^ (z >> 31)) >> 40) / (1 << 24);
    }

    void Add(Block b)
    {
        Blocks.Add(b);
        (float x, float z, float h) = (b.HalfX, b.HalfZ, b.Height);
        Quad(b.ToWorld(-x, h, -z), b.ToWorld(-x, h, z), b.ToWorld(x, h, z), b.ToWorld(x, h, -z));
        Quad(b.ToWorld(-x, 0, -z), b.ToWorld(-x, 0, z), b.ToWorld(-x, h, z), b.ToWorld(-x, h, -z));
        Quad(b.ToWorld(x, 0, z), b.ToWorld(x, 0, -z), b.ToWorld(x, h, -z), b.ToWorld(x, h, z));
        Quad(b.ToWorld(-x, 0, z), b.ToWorld(x, 0, z), b.ToWorld(x, h, z), b.ToWorld(-x, h, z));
        Quad(b.ToWorld(x, 0, -z), b.ToWorld(-x, 0, -z), b.ToWorld(-x, h, -z), b.ToWorld(x, h, -z));
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int first = _points.Count / 3;
        foreach (Vector3 p in new[] { a, b, c, d }) _points.AddRange([p.X, p.Y, p.Z]);
        _triangles.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
    }

    /// <summary>Bakes the level into tiles, in the order the library returned them.</summary>
    public List<(int X, int Z, byte[] Data)> Bake(int threads)
    {
        var geometry = new RcSampleInputGeomProvider(_points.ToArray(), _triangles.ToArray());
        foreach (Block b in Blocks)
        {
            // Blocks are hollow to the library, which would otherwise let people stand inside them.
            float[] corners = [.. new[] { b.ToWorld(-b.HalfX, 0, -b.HalfZ), b.ToWorld(-b.HalfX, 0, b.HalfZ), b.ToWorld(b.HalfX, 0, b.HalfZ), b.ToWorld(b.HalfX, 0, -b.HalfZ) }
                .SelectMany(p => new[] { p.X, p.Y, p.Z })];
            geometry.AddConvexVolume(corners, -1, b.Height - 0.5f, new RcAreaModification(0));
        }

        var config = new RcConfig(true, TileCells, TileCells, RcConfig.CalcBorder(Radius, Cell), RcPartition.WATERSHED, Cell, CellHeight,
            Slope, Height, Radius, Step, 1, 16, 12, 1.3f, MaxVerts, 6, 1, true, true, true, new RcAreaModification(1), true);
        var tiles = new List<(int, int, byte[])>();
        foreach (RcBuilderResult result in new RcBuilder().BuildTiles(geometry, config, false, true, threads))
        {
            if (MakeTile(result) is { } data)
            {
                using var stream = new MemoryStream();
                using var writer = new BinaryWriter(stream);
                new DtMeshDataWriter().Write(writer, data, RcByteOrder.LITTLE_ENDIAN, false);
                tiles.Add((result.TileX, result.TileZ, stream.ToArray()));
            }
        }

        return tiles;
    }

    DtMeshData? MakeTile(RcBuilderResult result)
    {
        RcPolyMesh mesh = result.Mesh;
        for (int i = 0; i < mesh.npolys; i++) mesh.flags[i] = 1;
        RcPolyMeshDetail detail = result.MeshDetail;
        return DtNavMeshBuilder.CreateNavMeshData(new DtNavMeshCreateParams
        {
            verts = mesh.verts, vertCount = mesh.nverts, polys = mesh.polys, polyFlags = mesh.flags, polyAreas = mesh.areas,
            polyCount = mesh.npolys, nvp = mesh.nvp, detailMeshes = detail.meshes, detailVerts = detail.verts,
            detailVertsCount = detail.nverts, detailTris = detail.tris, detailTriCount = detail.ntris,
            offMeshConVerts = [.. _jumps.SelectMany(j => new[] { j.From.X, j.From.Y, j.From.Z, j.To.X, j.To.Y, j.To.Z })],
            offMeshConRad = [.. _jumps.Select(_ => 0.5f)], offMeshConFlags = [.. _jumps.Select(_ => 2)],
            offMeshConAreas = [.. _jumps.Select(_ => 2)], offMeshConDir = [.. _jumps.Select(_ => 1)],
            offMeshConUserID = [.. _jumps.Select((_, i) => i)], offMeshConCount = _jumps.Count,
            tileX = result.TileX, tileZ = result.TileZ, bmin = mesh.bmin, bmax = mesh.bmax,
            walkableHeight = Height, walkableRadius = Radius, walkableClimb = Step, cs = Cell, ch = CellHeight, buildBvTree = true,
        });
    }

    /// <summary>Puts baked tiles together into something that can be searched.</summary>
    public DtNavMesh Assemble(List<(int X, int Z, byte[] Data)> tiles)
    {
        var mesh = new DtNavMesh();
        mesh.Init(new DtNavMeshParams
        {
            orig = new RcVec3f(-Half, 0, -Half), tileWidth = TileCells * Cell, tileHeight = TileCells * Cell, maxTiles = tiles.Count, maxPolys = 1 << 14,
        }, MaxVerts);
        foreach ((int x, int z, byte[] data) in tiles)
        {
            DtStatus status = mesh.AddTile(new DtMeshDataReader().Read(new RcByteBuffer(data), MaxVerts), 0, 0, out _);
            if (status.Failed()) throw new InvalidOperationException($"Tile {x}, {z} was refused.");
        }

        return mesh;
    }

    public static void Save(string path, List<(int X, int Z, byte[] Data)> tiles)
    {
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write(tiles.Count);
        foreach ((int x, int z, byte[] data) in tiles) { writer.Write(x); writer.Write(z); writer.Write(data.Length); writer.Write(data); }
    }

    public static List<(int X, int Z, byte[] Data)> Load(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        var tiles = new List<(int, int, byte[])>();
        for (int count = reader.ReadInt32(); count > 0; count--) tiles.Add((reader.ReadInt32(), reader.ReadInt32(), reader.ReadBytes(reader.ReadInt32())));
        return tiles;
    }
}
