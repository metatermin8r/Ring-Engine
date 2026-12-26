using System.Numerics;
using Engine.Core.Rendering;

namespace Tests;

/// <summary>
/// How a level's triangles are sorted into pieces by where they are, so that a piece
/// out of view can be left out. Sorting must never change which triangles there are.
/// </summary>
public sealed class LevelChunkTests
{
    /// <summary>A strip of floor 100 m long and 2 m wide along X, as a triangle pair every 2 m, in a jumbled order.</summary>
    private static (Vector3[] Positions, int[] Indices) MakeStrip()
    {
        var positions = new List<Vector3>();
        var indices = new List<int>();
        foreach (int step in Enumerable.Range(0, 50).OrderBy(step => step * 37 % 50))
        {
            int first = positions.Count;
            positions.AddRange([new(step * 2, 0, 0), new(step * 2 + 2, 0, 0), new(step * 2 + 2, 0, 2), new(step * 2, 0, 2)]);
            indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }

        return ([.. positions], [.. indices]);
    }

    private static HashSet<(int, int, int)> Triangles(int[] indices, int first, int count) =>
        [.. Enumerable.Range(first, count).Select(t => (indices[t * 3], indices[t * 3 + 1], indices[t * 3 + 2]))];

    [Fact]
    public void Sorting_KeepsEveryTriangle_AndPutsEachInOnePiece()
    {
        (Vector3[] positions, int[] indices) = MakeStrip();
        HashSet<(int, int, int)> before = Triangles(indices, 0, 100);
        var chunks = new List<LevelChunk>();
        LevelChunks.Split(positions, indices, 0, 100, chunks);
        Assert.Equal(before, Triangles(indices, 0, 100));

        // 100 m in cells of 16 m is seven pieces, one after another with nothing between or left over.
        Assert.Equal(7, chunks.Count);
        Assert.Equal(0, chunks[0].FirstTriangle);
        for (int i = 1; i < chunks.Count; i++)
        {
            Assert.Equal(chunks[i - 1].FirstTriangle + chunks[i - 1].TriangleCount, chunks[i].FirstTriangle);
        }

        Assert.Equal(100, chunks[^1].FirstTriangle + chunks[^1].TriangleCount);
    }

    [Fact]
    public void APiecesBox_HoldsAllOfItsTriangles_AndIsNoBiggerThanACellAndATriangle()
    {
        (Vector3[] positions, int[] indices) = MakeStrip();
        var chunks = new List<LevelChunk>();
        LevelChunks.Split(positions, indices, 0, 100, chunks);
        foreach (LevelChunk chunk in chunks)
        {
            for (int i = chunk.FirstTriangle * 3; i < (chunk.FirstTriangle + chunk.TriangleCount) * 3; i++)
            {
                Vector3 corner = positions[indices[i]];
                Assert.True(Vector3.Min(corner, chunk.Low) == chunk.Low && Vector3.Max(corner, chunk.High) == chunk.High);
            }

            Assert.InRange(chunk.High.X - chunk.Low.X, 2, LevelChunks.CellSize + 2);
        }
    }

    [Fact]
    public void OnlyTheRunThatWasAsked_IsSorted()
    {
        (Vector3[] positions, int[] indices) = MakeStrip();
        int[] before = [.. indices];
        var chunks = new List<LevelChunk>();
        LevelChunks.Split(positions, indices, 20, 40, chunks);
        Assert.Equal(before[..60], indices[..60]);
        Assert.Equal(before[180..], indices[180..]);
        Assert.Equal(Triangles(before, 20, 40), Triangles(indices, 20, 40));
        Assert.All(chunks, chunk => Assert.InRange(chunk.FirstTriangle, 20, 59));
        Assert.Equal(40, chunks.Sum(chunk => chunk.TriangleCount));
    }

    [Fact]
    public void TheSameLevel_AlwaysSortsTheSameWay_AndNothingIsNoPieces()
    {
        (Vector3[] positions, int[] first) = MakeStrip();
        int[] second = [.. first];
        var chunks = new List<LevelChunk>();
        var again = new List<LevelChunk>();
        LevelChunks.Split(positions, first, 0, 100, chunks);
        LevelChunks.Split(positions, second, 0, 100, again);
        Assert.Equal(first, second);
        Assert.Equal(chunks, again);

        again.Clear();
        LevelChunks.Split(positions, second, 0, 0, again);
        Assert.Empty(again);
    }
}
