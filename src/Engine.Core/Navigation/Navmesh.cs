using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Numerics;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Detour.Io;

namespace Engine.Core.Navigation;

/// <summary>
/// Where characters can walk: flat pieces, the edges they share, and the jumps
/// between them. Never changes, so any number of worlds can use the same one.
/// </summary>
public sealed class Navmesh
{
    internal const int MaxCorners = 6;

    /// <summary>How pieces are marked, so that searches can tell them apart.</summary>
    internal const int GroundFlag = 1;
    internal const int JumpFlag = 2;

    /// <summary>On a link that is crossed by riding a lift. Its number is the lift's place among the level's machines.</summary>
    internal const int LiftFlag = 4;

    /// <summary>Raise this whenever the layout of the data changes.</summary>
    private const int Version = 1;

    private const int MaxPiecesPerTile = 1 << 14;
    private const int HeaderSize = 5 * 4;

    private Navmesh(DtNavMesh mesh) => Mesh = mesh;

    internal DtNavMesh Mesh { get; }

    /// <summary>Puts baked tiles together into one block of data.</summary>
    /// <param name="corner">The corner of the level that tiles are counted from.</param>
    internal static byte[] Write(Vector2 corner, float tileSize, IReadOnlyCollection<DtMeshData> tiles)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Version);
        writer.Write(corner.X);
        writer.Write(corner.Y);
        writer.Write(tileSize);
        writer.Write(tiles.Count);
        foreach (DtMeshData tile in tiles)
        {
            using var content = new MemoryStream();
            using var tileWriter = new BinaryWriter(content);
            new DtMeshDataWriter().Write(tileWriter, tile, RcByteOrder.LITTLE_ENDIAN, false);
            writer.Write((int)content.Length);
            writer.Write(content.GetBuffer(), 0, (int)content.Length);
        }

        return stream.ToArray();
    }

    /// <summary>Returns null if there is no data, or it makes no sense.</summary>
    internal static Navmesh? Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderSize || BinaryPrimitives.ReadInt32LittleEndian(data) != Version)
        {
            return null;
        }

        float x = BinaryPrimitives.ReadSingleLittleEndian(data[4..]);
        float z = BinaryPrimitives.ReadSingleLittleEndian(data[8..]);
        float tileSize = BinaryPrimitives.ReadSingleLittleEndian(data[12..]);
        int count = BinaryPrimitives.ReadInt32LittleEndian(data[16..]);
        data = data[HeaderSize..];
        if (!float.IsFinite(x) || !float.IsFinite(z) || !(tileSize > 0) || !float.IsFinite(tileSize)
            || count <= 0 || count > data.Length / 4)
        {
            return null;
        }

        var mesh = new DtNavMesh();
        mesh.Init(
            new DtNavMeshParams
            {
                orig = new RcVec3f(x, 0, z),
                tileWidth = tileSize,
                tileHeight = tileSize,
                maxTiles = count,
                maxPolys = MaxPiecesPerTile,
            },
            MaxCorners);
        for (int i = 0; i < count; i++)
        {
            if (data.Length < 4)
            {
                return null;
            }

            int length = BinaryPrimitives.ReadInt32LittleEndian(data);
            data = data[4..];
            if (length < 0 || length > data.Length
                || ReadTile(data[..length]) is not DtMeshData tile || mesh.AddTile(tile, 0, 0, out _).Failed())
            {
                return null;
            }

            data = data[length..];
        }

        return data.IsEmpty ? new Navmesh(mesh) : null;
    }

    /// <summary>The walkable surface as triangles, three corners each, for drawing.</summary>
    public ImmutableArray<Vector3> FindTriangles()
    {
        var corners = ImmutableArray.CreateBuilder<Vector3>();
        ForEachPiece((tile, piece, index) =>
        {
            if (piece.GetPolyType() != DtPolyTypes.DT_POLYTYPE_GROUND)
            {
                return;
            }

            // Follows slopes more closely than the pieces themselves do.
            DtPolyDetail detail = tile.detailMeshes[index];
            for (int i = 0; i < detail.triCount; i++)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    int vertex = tile.detailTris[(detail.triBase + i) * 4 + corner];
                    corners.Add(vertex < piece.vertCount
                        ? ReadVertex(tile.verts, piece.verts[vertex])
                        : ReadVertex(tile.detailVerts, detail.vertBase + vertex - piece.vertCount));
                }
            }
        });
        return corners.ToImmutable();
    }

    /// <summary>The edges that nobody can walk across, such as walls and drops, for drawing.</summary>
    public ImmutableArray<(Vector3 From, Vector3 To)> FindBorders()
    {
        var borders = ImmutableArray.CreateBuilder<(Vector3, Vector3)>();
        ForEachPiece((tile, piece, _) =>
        {
            for (int i = 0; i < piece.vertCount && piece.GetPolyType() == DtPolyTypes.DT_POLYTYPE_GROUND; i++)
            {
                if (piece.neis[i] == 0)
                {
                    borders.Add((ReadVertex(tile.verts, piece.verts[i]), ReadVertex(tile.verts, piece.verts[(i + 1) % piece.vertCount])));
                }
            }
        });
        return borders.ToImmutable();
    }

    /// <summary>
    /// The same edges, each with the level direction that leads off the walkable area
    /// across it: away from the middle of the piece it belongs to. In a fixed order.
    /// </summary>
    internal List<(Vector3 From, Vector3 To, Vector3 Outward)> FindLedges()
    {
        var ledges = new List<(Vector3, Vector3, Vector3)>();
        ForEachPiece((tile, piece, _) =>
        {
            if (piece.GetPolyType() != DtPolyTypes.DT_POLYTYPE_GROUND)
            {
                return;
            }

            Vector3 middle = Vector3.Zero;
            for (int i = 0; i < piece.vertCount; i++)
            {
                middle += ReadVertex(tile.verts, piece.verts[i]) / piece.vertCount;
            }

            for (int i = 0; i < piece.vertCount; i++)
            {
                if (piece.neis[i] != 0)
                {
                    continue;
                }

                Vector3 from = ReadVertex(tile.verts, piece.verts[i]);
                Vector3 to = ReadVertex(tile.verts, piece.verts[(i + 1) % piece.vertCount]);
                var across = new Vector3(to.Z - from.Z, 0, from.X - to.X);
                if (across.LengthSquared() > 1e-6f)
                {
                    across = Vector3.Normalize(across);
                    Vector3 toMiddle = middle - (from + to) / 2;
                    ledges.Add((from, to, Vector3.Dot(across, toMiddle) > 0 ? -across : across));
                }
            }
        });
        return ledges;
    }

    /// <summary>The jumps that characters can really make, for drawing.</summary>
    public ImmutableArray<(Vector3 From, Vector3 To, bool IsOneWay)> FindJumps()
    {
        var jumps = ImmutableArray.CreateBuilder<(Vector3, Vector3, bool)>();
        for (int i = 0; i < Mesh.GetMaxTiles(); i++)
        {
            DtMeshData tile = Mesh.GetTile(i).data;
            foreach (DtOffMeshConnection jump in tile.offMeshCons)
            {
                if ((tile.polys[jump.poly].flags & LiftFlag) == 0)
                {
                    jumps.Add((ToNumerics(jump.pos[0]), ToNumerics(jump.pos[1]), (jump.flags & DtDetour.DT_OFFMESH_CON_BIDIR) == 0));
                }
            }
        }

        return jumps.ToImmutable();
    }

    /// <summary>
    /// The lifts that characters can use, by each one's place among the level's
    /// machines: where they stand to get on and off at its shut end, and at its open end.
    /// </summary>
    public ImmutableArray<(int Machine, Vector3 Shut, Vector3 Open)> FindLifts()
    {
        var lifts = ImmutableArray.CreateBuilder<(int, Vector3, Vector3)>();
        for (int i = 0; i < Mesh.GetMaxTiles(); i++)
        {
            DtMeshData tile = Mesh.GetTile(i).data;
            foreach (DtOffMeshConnection link in tile.offMeshCons)
            {
                if ((tile.polys[link.poly].flags & LiftFlag) != 0)
                {
                    lifts.Add((link.userId, ToNumerics(link.pos[0]), ToNumerics(link.pos[1])));
                }
            }
        }

        return lifts.ToImmutable();
    }

    internal static RcVec3f ToRecast(Vector3 value) => new(value.X, value.Y, value.Z);

    internal static Vector3 ToNumerics(RcVec3f value) => new(value.X, value.Y, value.Z);

    private static Vector3 ReadVertex(float[] values, int index) =>
        new(values[index * 3], values[index * 3 + 1], values[index * 3 + 2]);

    private void ForEachPiece(Action<DtMeshData, DtPoly, int> visit)
    {
        for (int i = 0; i < Mesh.GetMaxTiles(); i++)
        {
            DtMeshData tile = Mesh.GetTile(i).data;
            for (int piece = 0; piece < tile.header.polyCount; piece++)
            {
                visit(tile, tile.polys[piece], piece);
            }
        }
    }

    /// <summary>The library trusts whatever it is given, so everything is checked here first.</summary>
    private static DtMeshData? ReadTile(ReadOnlySpan<byte> data)
    {
        // Every count in the header is for something that takes up at least a byte each.
        const int FirstCount = 6 * 4;
        const int LastCount = 14 * 4;
        for (int at = FirstCount; at <= LastCount; at += 4)
        {
            if (data.Length < at + 4 || BinaryPrimitives.ReadInt32LittleEndian(data[at..]) is int count && (count < 0 || count > data.Length))
            {
                return null;
            }
        }

        DtMeshData tile;
        try
        {
            tile = new DtMeshDataReader().Read(new RcByteBuffer(data.ToArray()), MaxCorners);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or IndexOutOfRangeException)
        {
            return null;
        }

        DtMeshHeader header = tile.header;
        bool isSound = header.polyCount is > 0 and <= MaxPiecesPerTile
            && header.maxLinkCount > 0
            && header.offMeshBase + header.offMeshConCount == header.polyCount
            && header.detailMeshCount == header.offMeshBase
            && header.walkableClimb >= 0 && float.IsFinite(header.walkableClimb)
            && header.bvQuantFactor > 0 && float.IsFinite(header.bvQuantFactor)
            && IsOrdered(header.bmin.X, header.bmax.X)
            && IsOrdered(header.bmin.Y, header.bmax.Y)
            && IsOrdered(header.bmin.Z, header.bmax.Z)
            && tile.verts.All(float.IsFinite)
            && tile.detailVerts.All(float.IsFinite)
            && tile.polys.All(IsSoundPiece)
            && tile.detailMeshes.Select((detail, i) => IsSoundDetail(detail, tile.polys[i])).All(sound => sound)
            && tile.bvTree.All(node => node.i < header.polyCount && node.i >= -header.bvNodeCount)
            && tile.offMeshCons.All(jump => jump.poly >= header.offMeshBase && jump.poly < header.polyCount
                && float.IsFinite(jump.rad) && jump.pos.All(end => end.IsFinite()));
        return isSound ? tile : null;

        static bool IsOrdered(float low, float high) => float.IsFinite(low) && float.IsFinite(high) && low <= high;

        bool IsSoundPiece(DtPoly piece) =>
            piece.vertCount is >= 2 and <= MaxCorners
            && piece.verts.Take(piece.vertCount).All(vertex => vertex < header.vertCount)
            && piece.neis.Take(piece.vertCount).All(next => (next & DtDetour.DT_EXT_LINK) != 0 || next <= header.polyCount);

        bool IsSoundDetail(DtPolyDetail detail, DtPoly piece)
        {
            if (detail.triBase < 0 || detail.vertBase < 0
                || (long)detail.triBase + detail.triCount > header.detailTriCount
                || (long)detail.vertBase + detail.vertCount > header.detailVertCount)
            {
                return false;
            }

            for (int i = 0; i < detail.triCount * 4; i++)
            {
                if (i % 4 != 3 && tile.detailTris[detail.triBase * 4 + i] >= piece.vertCount + detail.vertCount)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
