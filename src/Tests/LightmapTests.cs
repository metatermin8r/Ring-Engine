using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Core.Importing;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// How the bake shares its image out: one patch for ground that rolls, none laid over
/// another, less room for a material that asks for less, and more than one image for a
/// level too big for one. What the light looks like in a real level is in the
/// structure tests.
/// </summary>
public sealed class LightmapTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ring-lightmap-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>Makes a model of loose triangles, three corners each, by way of a glTF file as any model comes in.</summary>
    private ModelTag MakeModel(string name, List<Vector3> corners)
    {
        float[] numbers = [.. corners.SelectMany(corner => (float[])[corner.X, corner.Y, corner.Z])];
        byte[] bytes = MemoryMarshal.AsBytes<float>(numbers).ToArray();
        string Numbers(Func<Vector3, float> part, bool most) => (most ? corners.Max(part) : corners.Min(part)).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        string low = $"{Numbers(c => c.X, false)},{Numbers(c => c.Y, false)},{Numbers(c => c.Z, false)}";
        string high = $"{Numbers(c => c.X, true)},{Numbers(c => c.Y, true)},{Numbers(c => c.Z, true)}";
        string file = Path.Combine(_folder, name + ".gltf");
        File.WriteAllText(file, "{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}],\"nodes\":[{\"name\":\"ground\",\"mesh\":0}],"
            + "\"meshes\":[{\"name\":\"ground\",\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}],"
            + $"\"buffers\":[{{\"byteLength\":{bytes.Length},\"uri\":\"data:application/octet-stream;base64,{Convert.ToBase64String(bytes)}\"}}],"
            + $"\"bufferViews\":[{{\"buffer\":0,\"byteOffset\":0,\"byteLength\":{bytes.Length}}}],"
            + $"\"accessors\":[{{\"bufferView\":0,\"componentType\":5126,\"count\":{corners.Count},\"type\":\"VEC3\",\"min\":[{low}],\"max\":[{high}]}}]}}");
        var library = new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine);
        Importer.ImportModel(library, file, name, name + ".gltf", turn: false);
        return (ModelTag)library.Load(name + ".model")!.Tag;
    }

    /// <summary>Two triangles for a four-cornered piece, facing up if the corners run counter-clockwise seen from above.</summary>
    private static void AddQuad(List<Vector3> corners, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => corners.AddRange([a, b, c, a, c, d]);

    /// <summary>Where each corner of each triangle is on the images, in pixels, with its image.</summary>
    private static (int Page, Vector2[] Corners)[] FindPlaces(BakedLightmap light)
    {
        var places = new (int, Vector2[])[light.Indices.Length / 3];
        for (int i = 0; i < places.Length; i++)
        {
            LightmapVertex[] three = [light.Vertices[light.Indices[i * 3]], light.Vertices[light.Indices[i * 3 + 1]], light.Vertices[light.Indices[i * 3 + 2]]];
            Assert.All(three, corner => Assert.True(
                corner.Page == three[0].Page && corner.Page >= 0 && corner.Page < light.Pages
                && corner.Coordinate.X is >= 0 and <= 1 && corner.Coordinate.Y is >= 0 and <= 1,
                $"A corner is off its image, or a triangle is on two: image {corner.Page} at {corner.Coordinate}."));
            places[i] = (three[0].Page, [.. three.Select(corner => corner.Coordinate * new Vector2(light.Width, light.Height))]);
        }

        return places;
    }

    /// <summary>Fails if the middle of any triangle's patch is inside another triangle's: two places in the level would then share their light.</summary>
    private static void AssertNoneShareAPlace(BakedLightmap light)
    {
        (int Page, Vector2[] Corners)[] places = FindPlaces(light);
        for (int i = 0; i < places.Length; i++)
        {
            Vector2 middle = (places[i].Corners[0] + places[i].Corners[1] + places[i].Corners[2]) / 3;
            for (int other = 0; other < places.Length; other++)
            {
                if (other != i && places[other].Page == places[i].Page && IsInside(places[other].Corners, middle))
                {
                    Assert.Fail($"Triangles {i} and {other} share a place on image {places[i].Page}, at {middle}.");
                }
            }
        }
    }

    private static bool IsInside(Vector2[] triangle, Vector2 point)
    {
        float Side(Vector2 a, Vector2 b) => (b.X - a.X) * (point.Y - a.Y) - (b.Y - a.Y) * (point.X - a.X);
        (float first, float second, float third) = (Side(triangle[0], triangle[1]), Side(triangle[1], triangle[2]), Side(triangle[2], triangle[0]));

        // Well inside: a hundredth of a pixel clear of every edge, whichever way round the corners run.
        return (first > 0.01f && second > 0.01f && third > 0.01f) || (first < -0.01f && second < -0.01f && third < -0.01f);
    }

    /// <summary>How bright the stored light is at the middle of a triangle's patch.</summary>
    private static float ReadBrightness(BakedLightmap light, int triangle)
    {
        (int page, Vector2[] corners) = FindPlaces(light)[triangle];
        Vector2 middle = (corners[0] + corners[1] + corners[2]) / 3;
        int at = ((page * light.Height + Math.Clamp((int)middle.Y, 0, light.Height - 1)) * light.Width + Math.Clamp((int)middle.X, 0, light.Width - 1)) * 4;
        return LightmapTag.Read(light.Pixels[at]) * 0.3f + LightmapTag.Read(light.Pixels[at + 1]) * 0.6f + LightmapTag.Read(light.Pixels[at + 2]) * 0.1f;
    }

    [Fact]
    public void GroundThatRolls_SharesAFewPatches_AndNoTwoTrianglesShareAPlace()
    {
        // Hills 24 m square, a meter to a piece: 1,152 triangles, none in a plane with its neighbor.
        static Vector3 At(int x, int z) => new(x, 0.6f * MathF.Sin(x * 0.5f) * MathF.Cos(z * 0.5f), z);
        var corners = new List<Vector3>();
        for (int z = 0; z < 24; z++)
        {
            for (int x = 0; x < 24; x++)
            {
                AddQuad(corners, At(x, z), At(x, z + 1), At(x + 1, z + 1), At(x + 1, z));
            }
        }

        BakedLightmap light = LightmapBaker.Bake(MakeModel("hills", corners), sky: null, LightmapQuality.Draft);
        Assert.Equal(1152, light.Indices.Length / 3);
        Assert.True(light.FaceCount <= 12, $"The hills were cut into {light.FaceCount} patches.");
        Assert.Equal(8, light.Density);
        Assert.Equal(1, light.Pages);
        AssertNoneShareAPlace(light);

        // Open ground under a plain sky is lit all over.
        Assert.All(Enumerable.Range(0, 1152).Where(i => i % 37 == 0), i => Assert.True(ReadBrightness(light, i) > 0.3f, $"Triangle {i} is dark."));
    }

    [Fact]
    public void ARampThatWindsUpOverItself_IsNotLaidOverItself()
    {
        // Twice round, climbing four meters a turn: every piece of it is nearly level, and the second turn is right above the first.
        static Vector3 At(int step, float radius) => new(MathF.Cos(step * MathF.PI / 12) * radius, step / 6f, -MathF.Sin(step * MathF.PI / 12) * radius);
        var corners = new List<Vector3>();
        for (int step = 0; step < 48; step++)
        {
            AddQuad(corners, At(step, 6), At(step, 10), At(step + 1, 10), At(step + 1, 6));
        }

        BakedLightmap light = LightmapBaker.Bake(MakeModel("ramp", corners), sky: null, LightmapQuality.Draft);
        Assert.True(light.FaceCount is >= 2 and <= 8, $"The ramp was cut into {light.FaceCount} patches.");
        AssertNoneShareAPlace(light);
    }

    [Fact]
    public void ALevelTooBigForOneImage_GetsSeveral_AndKeepsItsFineness()
    {
        // 24 slabs 30 m square. Their tops and undersides alone are more than three images' worth at a draft's eight pixels a meter.
        var corners = new List<Vector3>();
        for (int i = 0; i < 24; i++)
        {
            (float x, float z) = (i % 6 * 40, i / 6 * 40);
            AddQuad(corners, new Vector3(x, 0, z), new Vector3(x, 0, z + 30), new Vector3(x + 30, 0, z + 30), new Vector3(x + 30, 0, z));
            AddQuad(corners, new Vector3(x, -1, z), new Vector3(x + 30, -1, z), new Vector3(x + 30, -1, z + 30), new Vector3(x, -1, z + 30));
        }

        BakedLightmap light = LightmapBaker.Bake(MakeModel("slabs", corners), sky: null, LightmapQuality.Draft);
        Assert.Equal(48, light.FaceCount);
        Assert.Equal(8, light.Density);
        Assert.Equal((1024, 1024, 3), (light.Width, light.Height, light.Pages));
        Assert.Equal(1024 * 1024 * 4 * 3, light.Pixels.Length);
        Assert.Equal(light.Pixels.Length, light.Directions.Length);
        AssertNoneShareAPlace(light);
        (int Page, Vector2[] Corners)[] places = FindPlaces(light);
        Assert.Equal([0, 1, 2], places.Select(place => place.Page).Distinct().Order());

        // Every top is in the open, whichever image it is on, and every underside sees no sky.
        for (int slab = 0; slab < 24; slab++)
        {
            float top = ReadBrightness(light, slab * 4);
            float under = ReadBrightness(light, slab * 4 + 2);
            Assert.True(top > 0.5f && under < top * 0.25f, $"Slab {slab} is {top} bright on top and {under} underneath.");
        }
    }
}
