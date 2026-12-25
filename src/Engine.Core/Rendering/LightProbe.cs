using System.Numerics;
using Engine.Core.Tags;

namespace Engine.Core.Rendering;

/// <summary>
/// Reads a level's baked light at a place, so that what moves can be lit by the light
/// of the ground it is over. Halo lights its objects the same way. It is only for
/// drawing: nothing in the simulation knows how bright anywhere is.
/// </summary>
internal sealed class LightProbe
{
    /// <summary>How far below something the ground can be and still light it.</summary>
    private const float Reach = 40;

    /// <summary>The light is read here and at four places this far out, so that walking into a shadow darkens someone over a step and not at once.</summary>
    private const float Spread = 0.35f;

    private static readonly float[] Light = MakeTable();

    private readonly TriangleTree _tree;
    private readonly Vector2[] _places;
    private readonly byte[] _pixels;
    private readonly int _width;
    private readonly int _height;

    /// <param name="light">Baked for this model: see <see cref="LightmapTag.Fits"/>.</param>
    public LightProbe(ModelTag model, LightmapTag light)
    {
        ReadOnlySpan<ModelVertex> vertices = model.Vertices;
        ReadOnlySpan<int> indices = model.Indices;
        ReadOnlySpan<LightmapVertex> lit = light.Vertices;
        ReadOnlySpan<int> litIndices = light.Indices;
        int count = model.TriangleCount;
        var corners = new Vector3[count * 3];
        var through = new float[count];
        _places = new Vector2[count * 3];
        for (int i = 0; i < count * 3; i++)
        {
            corners[i] = vertices[indices[i]].Position;

            // In pixels, counted from the middle of the first one.
            _places[i] = lit[litIndices[i]].Coordinate * new Vector2(light.Width, light.Height) - new Vector2(0.5f);
        }

        // What breaks has no baked light of its own, so the ground under it is what counts.
        foreach (ModelPart part in model.Parts)
        {
            if ((uint)part.Material < (uint)model.Materials.Count && model.Materials[part.Material].Breakable)
            {
                through.AsSpan(part.FirstTriangle, part.TriangleCount).Fill(1);
            }
        }

        _tree = new TriangleTree(corners, through);
        (_pixels, _width, _height) = (light.Pixels.ToArray(), light.Width, light.Height);
    }

    /// <summary>The light on the ground under a place, or null if there is no ground under it.</summary>
    public Vector3? FindLightUnder(Vector3 position)
    {
        Vector3 sum = Vector3.Zero;
        int found = 0;
        for (int i = 0; i < 5; i++)
        {
            Vector3 from = position + new Vector3(i == 1 ? Spread : i == 2 ? -Spread : 0, 0.5f, i == 3 ? Spread : i == 4 ? -Spread : 0);
            if (_tree.TryFindFirst(from, -Vector3.UnitY, Reach, out TreeHit hit) && !hit.IsBack)
            {
                Vector2 place = _places[hit.Triangle * 3] * (1 - hit.Second - hit.Third) + _places[hit.Triangle * 3 + 1] * hit.Second
                    + _places[hit.Triangle * 3 + 2] * hit.Third;
                sum += Read(place);
                found++;
            }
        }

        return found == 0 ? null : sum / found;
    }

    /// <summary>The light at a place on the image, blended from the four pixels round it.</summary>
    private Vector3 Read(Vector2 place)
    {
        int x = Math.Clamp((int)MathF.Floor(place.X), 0, _width - 1);
        int y = Math.Clamp((int)MathF.Floor(place.Y), 0, _height - 1);
        int nextX = Math.Min(x + 1, _width - 1);
        int nextY = Math.Min(y + 1, _height - 1);
        float shareX = Math.Clamp(place.X - x, 0, 1);
        float shareY = Math.Clamp(place.Y - y, 0, 1);
        return Vector3.Lerp(
            Vector3.Lerp(ReadPixel(x, y), ReadPixel(nextX, y), shareX), Vector3.Lerp(ReadPixel(x, nextY), ReadPixel(nextX, nextY), shareX), shareY);
    }

    private Vector3 ReadPixel(int x, int y)
    {
        int at = (y * _width + x) * 4;
        return new Vector3(Light[_pixels[at]], Light[_pixels[at + 1]], Light[_pixels[at + 2]]);
    }

    private static float[] MakeTable()
    {
        var table = new float[256];
        for (int i = 0; i < table.Length; i++)
        {
            table[i] = LightmapTag.Read((byte)i);
        }

        return table;
    }
}
