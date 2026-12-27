using System.Numerics;
using Engine.Core.Tags;

namespace Engine.Core.Rendering;

/// <summary>The baked light on the ground at a place.</summary>
/// <param name="Ground">All the light on the ground there.</param>
/// <param name="Shade">The part of it that came from every side.</param>
/// <param name="Lamp">The part that came from one side, as bright as it falls on something that faces it squarely.</param>
/// <param name="Toward">A line toward where that part came from.</param>
internal readonly record struct GroundLight(Vector3 Ground, Vector3 Shade, Vector3 Lamp, Vector3 Toward);

/// <summary>
/// Reads a level's baked light at a place, so that what moves can be lit by the light
/// of the ground it is over, from the side that light came from. Halo lights its
/// objects the same way. It is only for drawing: nothing in the simulation knows how
/// bright anywhere is.
/// </summary>
internal sealed class LightProbe
{
    /// <summary>Light that only grazes the ground is not taken to be stronger than this many times what lands there.</summary>
    private const float LeastSquareness = 0.3f;

    /// <summary>How far below something the ground can be and still light it.</summary>
    private const float Reach = 40;

    /// <summary>The light is read here and at four places this far out, so that walking into a shadow darkens someone over a step and not at once.</summary>
    private const float Spread = 0.35f;

    private static readonly float[] Light = MakeTable();

    private readonly TriangleTree _tree;
    private readonly Vector2[] _places;
    private readonly Vector3[] _normals;
    private readonly int[] _pages;
    private readonly LightmapTag _light;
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
        _normals = new Vector3[count];
        _pages = new int[count];
        for (int i = 0; i < count * 3; i++)
        {
            corners[i] = vertices[indices[i]].Position;

            // In pixels, counted from the middle of the first one.
            _places[i] = lit[litIndices[i]].Coordinate * new Vector2(light.Width, light.Height) - new Vector2(0.5f);
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 cross = Vector3.Cross(corners[i * 3 + 1] - corners[i * 3], corners[i * 3 + 2] - corners[i * 3]);
            _normals[i] = cross.LengthSquared() > 1e-12f ? Vector3.Normalize(cross) : Vector3.UnitY;
            _pages[i] = lit[litIndices[i * 3]].Page;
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
        (_light, _width, _height) = (light, light.Width, light.Height);
    }

    /// <summary>All the light on the ground under a place, or null if there is no ground under it.</summary>
    public Vector3? FindLightUnder(Vector3 position) => Find(position)?.Ground;

    /// <summary>
    /// Where on the images of baked light a place on the level's own surface is. False if the level has no surface there.
    /// </summary>
    /// <param name="normal">The way the surface faces.</param>
    /// <param name="coordinate">Across and down the image, each from 0 to 1.</param>
    /// <param name="page">Which image.</param>
    public bool TryFindPlace(Vector3 position, Vector3 normal, out Vector2 coordinate, out int page)
    {
        (coordinate, page) = (default, -1);
        if (!_tree.TryFindFirst(position + normal * 0.1f, -normal, 0.3f, out TreeHit hit))
        {
            return false;
        }

        Vector2 place = _places[hit.Triangle * 3] * (1 - hit.Second - hit.Third) + _places[hit.Triangle * 3 + 1] * hit.Second
            + _places[hit.Triangle * 3 + 2] * hit.Third;

        // The places are kept in pixels, counted from the middle of the first one.
        coordinate = (place + new Vector2(0.5f)) / new Vector2(_width, _height);
        page = _pages[hit.Triangle];
        return true;
    }

    /// <summary>The baked light on the level's own surface at a place on it, or null if the level has no surface there.</summary>
    /// <param name="normal">The way the surface faces.</param>
    public Vector3? FindAt(Vector3 position, Vector3 normal)
    {
        if (!_tree.TryFindFirst(position + normal * 0.1f, -normal, 0.3f, out TreeHit hit))
        {
            return null;
        }

        Vector2 place = _places[hit.Triangle * 3] * (1 - hit.Second - hit.Third) + _places[hit.Triangle * 3 + 1] * hit.Second
            + _places[hit.Triangle * 3 + 2] * hit.Third;
        Read(_pages[hit.Triangle], place, out Vector3 light, out _);
        return light;
    }

    /// <summary>The light on the ground under a place and which way it came from, or null if there is no ground under it.</summary>
    public GroundLight? Find(Vector3 position)
    {
        (Vector3 ground, Vector3 shade, Vector3 lamp, Vector3 toward) = (Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero);
        int found = 0;
        for (int i = 0; i < 5; i++)
        {
            Vector3 from = position + new Vector3(i == 1 ? Spread : i == 2 ? -Spread : 0, 0.5f, i == 3 ? Spread : i == 4 ? -Spread : 0);
            if (!_tree.TryFindFirst(from, -Vector3.UnitY, Reach, out TreeHit hit) || hit.IsBack)
            {
                continue;
            }

            Vector2 place = _places[hit.Triangle * 3] * (1 - hit.Second - hit.Third) + _places[hit.Triangle * 3 + 1] * hit.Second
                + _places[hit.Triangle * 3 + 2] * hit.Third;
            Read(_pages[hit.Triangle], place, out Vector3 light, out Vector3 incident);
            found++;
            ground += light;

            // The stored line is as long as the share of the light that came along it.
            float share = MathF.Min(incident.Length(), 1);
            shade += light * (1 - share);
            if (share > 1e-3f)
            {
                // What lands on the ground is less than what left the lamp, by how squarely it lands.
                Vector3 way = Vector3.Normalize(incident);
                Vector3 one = light * (share / MathF.Max(Vector3.Dot(way, _normals[hit.Triangle]), LeastSquareness));
                lamp += one;
                toward += way * (one.X * 0.3f + one.Y * 0.6f + one.Z * 0.1f);
            }
        }

        if (found == 0)
        {
            return null;
        }

        return new GroundLight(
            ground / found, shade / found, lamp / found, toward.LengthSquared() > 1e-12f ? Vector3.Normalize(toward) : Vector3.UnitY);
    }

    /// <summary>The light at a place on an image and where it came from, blended from the four pixels round it.</summary>
    private void Read(int page, Vector2 place, out Vector3 light, out Vector3 incident)
    {
        ReadOnlySpan<byte> pixels = _light.GetPixels(page);
        ReadOnlySpan<byte> directions = _light.GetDirections(page);
        int x = Math.Clamp((int)MathF.Floor(place.X), 0, _width - 1);
        int y = Math.Clamp((int)MathF.Floor(place.Y), 0, _height - 1);
        int nextX = Math.Min(x + 1, _width - 1);
        int nextY = Math.Min(y + 1, _height - 1);
        float shareX = Math.Clamp(place.X - x, 0, 1);
        float shareY = Math.Clamp(place.Y - y, 0, 1);
        light = Vector3.Lerp(
            Vector3.Lerp(ReadPixel(pixels, x, y), ReadPixel(pixels, nextX, y), shareX),
            Vector3.Lerp(ReadPixel(pixels, x, nextY), ReadPixel(pixels, nextX, nextY), shareX), shareY);
        incident = Vector3.Lerp(
            Vector3.Lerp(ReadDirection(directions, x, y), ReadDirection(directions, nextX, y), shareX),
            Vector3.Lerp(ReadDirection(directions, x, nextY), ReadDirection(directions, nextX, nextY), shareX), shareY);
    }

    private Vector3 ReadPixel(ReadOnlySpan<byte> pixels, int x, int y)
    {
        int at = (y * _width + x) * 4;
        return new Vector3(Light[pixels[at]], Light[pixels[at + 1]], Light[pixels[at + 2]]);
    }

    private Vector3 ReadDirection(ReadOnlySpan<byte> directions, int x, int y)
    {
        int at = (y * _width + x) * 4;
        return LightmapTag.ReadDirection(directions[at], directions[at + 1], directions[at + 2], directions[at + 3]);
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
