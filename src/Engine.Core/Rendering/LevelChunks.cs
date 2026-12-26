using System.Numerics;

namespace Engine.Core.Rendering;

/// <summary>A piece of a level: triangles that are near each other, and the box they all fit in.</summary>
/// <param name="FirstTriangle">Where its triangles start, in the order they were sorted into.</param>
internal readonly record struct LevelChunk(Vector3 Low, Vector3 High, int FirstTriangle, int TriangleCount);

/// <summary>
/// Sorts a level's triangles into pieces by where they are, so that a piece nobody is
/// looking at need not be drawn. Halo divides a cluster into subclusters, each a box
/// and a list of surfaces, for the same reason. Ours are the cells of a grid. It is
/// only for drawing, and changes nothing about which triangles there are.
/// </summary>
internal static class LevelChunks
{
    /// <summary>How big a cell is each way, in meters. This number is ours.</summary>
    public const float CellSize = 16;

    /// <summary>
    /// Puts a run of triangles in order of the cell each has its middle in, and adds a
    /// piece for each cell that has any. Triangles outside the run are left as they were,
    /// so anything that draws the whole run draws the same triangles as before.
    /// </summary>
    /// <param name="positions">Where each corner is, by its number.</param>
    /// <param name="indices">Three corner numbers for each triangle. The run's are put in their new order.</param>
    public static void Split(ReadOnlySpan<Vector3> positions, int[] indices, int firstTriangle, int count, List<LevelChunk> chunks)
    {
        if (count <= 0)
        {
            return;
        }

        var cells = new (long Cell, int Triangle)[count];
        for (int i = 0; i < count; i++)
        {
            int at = (firstTriangle + i) * 3;
            Vector3 middle = (positions[indices[at]] + positions[indices[at + 1]] + positions[indices[at + 2]]) / 3;
            cells[i] = (FindCell(middle), firstTriangle + i);
        }

        // By cell, and within a cell in the order they came, so that the same level always sorts the same way.
        Array.Sort(cells, (a, b) => a.Cell != b.Cell ? a.Cell.CompareTo(b.Cell) : a.Triangle.CompareTo(b.Triangle));
        int[] sorted = new int[count * 3];
        for (int i = 0; i < count; i++)
        {
            Array.Copy(indices, cells[i].Triangle * 3, sorted, i * 3, 3);
        }

        Array.Copy(sorted, 0, indices, firstTriangle * 3, sorted.Length);
        for (int start = 0; start < count;)
        {
            int end = start;
            var low = new Vector3(float.MaxValue);
            var high = new Vector3(float.MinValue);
            while (end < count && cells[end].Cell == cells[start].Cell)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    Vector3 place = positions[sorted[end * 3 + corner]];
                    (low, high) = (Vector3.Min(low, place), Vector3.Max(high, place));
                }

                end++;
            }

            chunks.Add(new LevelChunk(low, high, firstTriangle + start, end - start));
            start = end;
        }
    }

    /// <summary>One number for the cell a place is in.</summary>
    private static long FindCell(Vector3 place)
    {
        long x = (long)MathF.Floor(place.X / CellSize) + (1 << 20);
        long y = (long)MathF.Floor(place.Y / CellSize) + (1 << 20);
        long z = (long)MathF.Floor(place.Z / CellSize) + (1 << 20);
        return (x << 42) | (y << 21) | z;
    }
}
