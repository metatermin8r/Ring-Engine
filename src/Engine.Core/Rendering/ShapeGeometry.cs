using System.Numerics;
using Engine.Core.Tags;

namespace Engine.Core.Rendering;

/// <summary>Triangles for the simple shapes, for scenery with no model.</summary>
public static class ShapeGeometry
{
    private const int Segments = 24;

    /// <summary>Makes a shape centered on the origin that fills the given size.</summary>
    public static (ModelVertex[] Vertices, int[] Indices) Create(SceneryShape shape, Vector3 size) => shape switch
    {
        SceneryShape.Box => CreateBox(size),
        SceneryShape.Sphere => CreateRound(size, 0),
        SceneryShape.Capsule => CreateRound(size, Math.Max(size.Y - Math.Max(size.X, size.Z), 0)),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private static (ModelVertex[] Vertices, int[] Indices) CreateBox(Vector3 size)
    {
        var vertices = new List<ModelVertex>();
        var indices = new List<int>();
        foreach (Vector3 normal in (ReadOnlySpan<Vector3>)
            [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ])
        {
            // Two directions along the face, at right angles to each other and the normal.
            Vector3 up = Math.Abs(normal.Y) > 0.5f ? Vector3.UnitZ : Vector3.UnitY;
            Vector3 right = Vector3.Cross(up, normal);
            int first = vertices.Count;
            foreach ((float x, float y) in (ReadOnlySpan<(float, float)>)[(-1, -1), (1, -1), (1, 1), (-1, 1)])
            {
                Vector3 corner = (normal + right * x + up * y) * size / 2;
                vertices.Add(new ModelVertex(corner, normal, new Vector2((x + 1) / 2, (1 - y) / 2)));
            }

            indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }

        return ([.. vertices], [.. indices]);
    }

    /// <summary>A sphere, or a capsule when there is a straight section in the middle.</summary>
    private static (ModelVertex[] Vertices, int[] Indices) CreateRound(Vector3 size, float straight)
    {
        const int Rings = Segments / 2;
        Vector3 radius = new Vector3(size.X, size.Y - straight, size.Z) / 2;
        var vertices = new List<ModelVertex>();
        var indices = new List<int>();

        // The middle ring appears twice, once for each half, with the straight section between.
        for (int row = 0; row <= Rings + 1; row++)
        {
            bool isTop = row <= Rings / 2;
            float down = MathF.PI * (isTop ? row : row - 1) / Rings;
            for (int column = 0; column <= Segments; column++)
            {
                float around = MathF.Tau * column / Segments;
                var direction = new Vector3(
                    MathF.Sin(down) * MathF.Sin(around), MathF.Cos(down), MathF.Sin(down) * MathF.Cos(around));
                Vector3 position = direction * radius + new Vector3(0, isTop ? straight / 2 : -straight / 2, 0);
                vertices.Add(new ModelVertex(
                    position,
                    Vector3.Normalize(direction / radius),
                    new Vector2((float)column / Segments, (float)row / (Rings + 1))));
                if (row <= Rings && column < Segments)
                {
                    int here = row * (Segments + 1) + column;
                    int below = here + Segments + 1;
                    indices.AddRange([here, below, below + 1, here, below + 1, here + 1]);
                }
            }
        }

        return ([.. vertices], [.. indices]);
    }
}
