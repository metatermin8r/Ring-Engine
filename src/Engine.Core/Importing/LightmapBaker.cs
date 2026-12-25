using System.Numerics;
using Engine.Core.Rendering;
using Engine.Core.Tags;

namespace Engine.Core.Importing;

/// <summary>How much work a bake does. Halo's Tool takes the same choice.</summary>
public enum LightmapQuality
{
    /// <summary>Quick and coarse, for looking at a level while it is being built.</summary>
    Draft,

    /// <summary>Finer, with softer shadows and more light bounced between surfaces.</summary>
    Final,
}

/// <summary>What a bake makes: the image, and where each corner of the level is on it.</summary>
/// <param name="Pixels">Red, green, blue and alpha for each pixel, from the top left.</param>
/// <param name="Density">Pixels a meter. Less than was asked for if the level was too big for the image.</param>
public sealed record BakedLightmap(
    int Width, int Height, byte[] Pixels, LightmapVertex[] Vertices, int[] Indices, float Density, int FaceCount);

/// <summary>
/// Works out the light on a level's walls and floors and writes it to an image, as
/// Halo's Tool does with its lightmaps verb. Each flat face of the level gets a patch
/// of the image. For each pixel of a patch it asks how much of each light in the sky
/// can be seen from there, how much of the sky itself, and how much light arrives
/// from glowing surfaces and from other lit surfaces.
/// </summary>
/// <remarks>
/// <para>The image holds half the light, so that a surface can be up to twice as bright
/// as its own colors, and it is stored the way screens show brightness, so that the
/// drawing code can simply multiply.</para>
/// <para>The same level and sky always give the same image, on any number of threads:
/// nothing here is random, and no pixel depends on another of the same pass.</para>
/// </remarks>
public static class LightmapBaker
{
    /// <summary>The pixels at the corner of the image that anything with no patch of its own is given: plain full light.</summary>
    private const int PlainSize = 4;

    /// <summary>Kept clear between patches, so that one never blurs into the next.</summary>
    private const int Gap = 2;

    /// <summary>How far a spot is lifted off its surface before lines are cast from it, so that it does not shade itself.</summary>
    private const float Lift = 0.005f;

    private const float Far = 100_000;

    private sealed record Settings(float Density, int MostSize, int SunLines, int SkyLines, int Bounces, int GlowPoints);

    private static Settings FindSettings(LightmapQuality quality) => quality == LightmapQuality.Final
        ? new Settings(Density: 16, MostSize: 2048, SunLines: 16, SkyLines: 64, Bounces: 2, GlowPoints: 128)
        : new Settings(Density: 8, MostSize: 1024, SunLines: 4, SkyLines: 16, Bounces: 1, GlowPoints: 32);

    /// <summary>One flat face of the level, and where its patch is on the image.</summary>
    private sealed class Face
    {
        public readonly List<int> Triangles = [];
        public Vector3 Origin;
        public Vector3 Across;
        public Vector3 Up;
        public float Low1;
        public float Low2;
        public float Size1;
        public float Size2;
        public int X;
        public int Y;
        public int Width;
        public int Height;
    }

    private readonly record struct GlowPoint(Vector3 Position, Vector3 Normal, Vector3 Light);

    /// <param name="blockers">
    /// Three corners for each triangle of whatever else stands in the light and never moves, such as scenery.
    /// It casts shadows and is not lit itself.
    /// </param>
    /// <exception cref="ImportException">The level is too big to light, or has nothing to light.</exception>
    public static BakedLightmap Bake(ModelTag model, SkyTag? sky, LightmapQuality quality, ReadOnlySpan<Vector3> blockers = default)
    {
        if (model.FindDataProblem() is string problem)
        {
            throw new ImportException($"The level's model is damaged. {problem}");
        }

        Settings settings = FindSettings(quality);
        ReadOnlySpan<ModelVertex> vertices = model.Vertices;
        ReadOnlySpan<int> indices = model.Indices;
        int count = model.TriangleCount;

        // ---- What each triangle is made of ----
        int all = count + blockers.Length / 3;
        var materialOf = new int[all];
        Array.Fill(materialOf, -1);
        foreach (ModelPart part in model.Parts)
        {
            for (int i = part.FirstTriangle; i < part.FirstTriangle + part.TriangleCount; i++)
            {
                materialOf[i] = (uint)part.Material < (uint)model.Materials.Count ? part.Material : -1;
            }
        }

        var corners = new Vector3[all * 3];
        var normals = new Vector3[all];
        var through = new float[all];
        var isLit = new bool[all];
        blockers[..((all - count) * 3)].CopyTo(corners.AsSpan(count * 3));
        for (int i = count; i < all; i++)
        {
            Vector3 cross = Vector3.Cross(corners[i * 3 + 1] - corners[i * 3], corners[i * 3 + 2] - corners[i * 3]);
            normals[i] = cross.LengthSquared() > 1e-12f ? Vector3.Normalize(cross) : Vector3.UnitY;
            through[i] = cross.LengthSquared() > 1e-12f ? 0 : 1;
        }

        for (int i = 0; i < count; i++)
        {
            (Vector3 a, Vector3 b, Vector3 c) = (vertices[indices[i * 3]].Position, vertices[indices[i * 3 + 1]].Position, vertices[indices[i * 3 + 2]].Position);
            (corners[i * 3], corners[i * 3 + 1], corners[i * 3 + 2]) = (a, b, c);
            Vector3 cross = Vector3.Cross(b - a, c - a);
            ModelMaterial? material = materialOf[i] < 0 ? null : model.Materials[materialOf[i]];

            // Glass lets light through. A piece that can break is drawn by itself, without baked light.
            bool letsLightThrough = material is not null && (material.SeeThrough || material.Breakable) && material.Opacity < 1;
            through[i] = letsLightThrough ? Math.Clamp(1 - material!.Opacity, 0, 1) : 0;
            if (cross.LengthSquared() > 1e-12f)
            {
                normals[i] = Vector3.Normalize(cross);
                isLit[i] = material is not { Breakable: true };
            }
            else
            {
                // No area: nothing to light, and nothing for a line to meet.
                through[i] = 1;
            }
        }

        var tree = new TriangleTree(corners, through);

        // ---- Faces, and a patch of the image for each ----
        List<Face> faces = FindFaces(corners, normals, isLit);
        if (faces.Count == 0)
        {
            throw new ImportException("The level has no surfaces to light.");
        }

        float density = settings.Density;
        int size;
        int height;
        while (!TryLayOut(faces, density, settings.MostSize, out size, out height))
        {
            density *= 0.8f;
            if (density < 0.05f)
            {
                throw new ImportException("The level is too big to light.");
            }
        }

        // ---- Where each corner of the level is on the image ----
        var faceOf = new int[all];
        Array.Fill(faceOf, -1);
        for (int i = 0; i < faces.Count; i++)
        {
            foreach (int triangle in faces[i].Triangles)
            {
                faceOf[triangle] = i;
            }
        }

        // In pixels, for looking up the light at a place on a triangle.
        var places = new Vector2[all * 3];
        var lit = new List<LightmapVertex>();
        var litIndices = new int[count * 3];
        var joined = new Dictionary<(int Vertex, int Face), int>();
        for (int i = 0; i < count; i++)
        {
            for (int corner = 0; corner < 3; corner++)
            {
                int vertex = indices[i * 3 + corner];
                var place = new Vector2(PlainSize * 0.5f);
                if (faceOf[i] >= 0)
                {
                    Face face = faces[faceOf[i]];
                    Vector3 offset = corners[i * 3 + corner] - face.Origin;
                    place = new Vector2(
                        face.X + 0.5f + (Vector3.Dot(offset, face.Across) - face.Low1) * density,
                        face.Y + 0.5f + (Vector3.Dot(offset, face.Up) - face.Low2) * density);
                }

                places[i * 3 + corner] = place;
                if (!joined.TryGetValue((vertex, faceOf[i]), out int index))
                {
                    index = lit.Count;
                    lit.Add(new LightmapVertex(vertex, new Vector2(place.X / size, place.Y / height)));
                    joined.Add((vertex, faceOf[i]), index);
                }

                litIndices[i * 3 + corner] = index;
            }
        }

        // ---- The spot in the level that each pixel stands for ----
        var spots = new Vector3[size * height];
        var facings = new Vector3[size * height];
        var hasSpot = new bool[size * height];
        FindSpots(faces, corners, normals, vertices, indices, density, size, height, tree, spots, facings, hasSpot);

        // ---- Light ----
        SkySettings lights = SkySettings.From(sky);
        Vector3[] albedo = FindAlbedo(model);
        GlowPoint[] glows = FindGlowPoints(model, materialOf, corners, normals, settings.GlowPoints);
        Vector2[] disc = MakeDisc(settings.SunLines);
        Vector3[] dome = MakeDome(settings.SkyLines);

        var total = new Vector3[size * height];
        var last = new Vector3[size * height];
        Parallel.For(0, height, y =>
        {
            for (int x = 0; x < size; x++)
            {
                int at = y * size + x;
                if (hasSpot[at])
                {
                    last[at] = FindDirectLight(tree, lights, glows, disc, dome, spots[at], facings[at]);
                    total[at] = last[at];
                }
            }
        });

        // Light that has landed on one surface lights the others, a little less each time round.
        for (int bounce = 0; bounce < settings.Bounces; bounce++)
        {
            var next = new Vector3[size * height];
            Vector3[] from = last;
            Parallel.For(0, height, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    int at = y * size + x;
                    if (hasSpot[at])
                    {
                        next[at] = FindBouncedLight(tree, dome, spots[at], facings[at], from, size, places, faceOf, faces, materialOf, albedo);
                        total[at] += next[at];
                    }
                }
            });
            last = next;
        }

        // The corner that anything with no patch of its own uses.
        for (int y = 0; y < PlainSize; y++)
        {
            for (int x = 0; x < PlainSize; x++)
            {
                (total[y * size + x], hasSpot[y * size + x]) = (Vector3.One, true);
            }
        }

        Spread(total, hasSpot, size, height);
        var pixels = new byte[size * height * 4];
        for (int i = 0; i < size * height; i++)
        {
            Vector3 light = hasSpot[i] ? total[i] : Vector3.One;
            pixels[i * 4] = Store(light.X);
            pixels[i * 4 + 1] = Store(light.Y);
            pixels[i * 4 + 2] = Store(light.Z);
            pixels[i * 4 + 3] = 255;
        }

        return new BakedLightmap(size, height, pixels, [.. lit], litIndices, density, faces.Count);
    }

    private static byte Store(float light) => LightmapTag.Store(light);

    // ---- Faces ----

    /// <summary>Groups triangles that lie in one plane and touch along an edge.</summary>
    private static List<Face> FindFaces(Vector3[] corners, Vector3[] normals, bool[] isLit)
    {
        int count = normals.Length;
        var byEdge = new Dictionary<(long, long, long, long, long, long), List<int>>();
        for (int i = 0; i < count; i++)
        {
            if (!isLit[i])
            {
                continue;
            }

            for (int edge = 0; edge < 3; edge++)
            {
                var key = MakeEdgeKey(corners[i * 3 + edge], corners[i * 3 + (edge + 1) % 3]);
                if (!byEdge.TryGetValue(key, out List<int>? list))
                {
                    byEdge.Add(key, list = []);
                }

                list.Add(i);
            }
        }

        var faces = new List<Face>();
        var taken = new bool[count];
        var waiting = new Queue<int>();
        for (int seed = 0; seed < count; seed++)
        {
            if (!isLit[seed] || taken[seed])
            {
                continue;
            }

            var face = new Face();
            taken[seed] = true;
            waiting.Enqueue(seed);
            while (waiting.TryDequeue(out int triangle))
            {
                face.Triangles.Add(triangle);
                for (int edge = 0; edge < 3; edge++)
                {
                    foreach (int other in byEdge[MakeEdgeKey(corners[triangle * 3 + edge], corners[triangle * 3 + (edge + 1) % 3])])
                    {
                        // The same way up as the first triangle, and in its plane to within a couple of millimeters.
                        if (!taken[other] && Vector3.Dot(normals[other], normals[seed]) > 0.9999f
                            && MathF.Abs(Vector3.Dot(normals[seed], corners[other * 3] - corners[seed * 3])) < 0.002f
                            && MathF.Abs(Vector3.Dot(normals[seed], corners[other * 3 + 1] - corners[seed * 3])) < 0.002f
                            && MathF.Abs(Vector3.Dot(normals[seed], corners[other * 3 + 2] - corners[seed * 3])) < 0.002f)
                        {
                            taken[other] = true;
                            waiting.Enqueue(other);
                        }
                    }
                }
            }

            face.Triangles.Sort();
            SetAxes(face, corners, normals[seed]);
            faces.Add(face);
        }

        return faces;
    }

    private static (long, long, long, long, long, long) MakeEdgeKey(Vector3 one, Vector3 other)
    {
        // To a tenth of a millimeter, which is how close an import joins corners.
        (long X, long Y, long Z) a = ((long)MathF.Round(one.X * 10000), (long)MathF.Round(one.Y * 10000), (long)MathF.Round(one.Z * 10000));
        (long X, long Y, long Z) b = ((long)MathF.Round(other.X * 10000), (long)MathF.Round(other.Y * 10000), (long)MathF.Round(other.Z * 10000));
        return a.CompareTo(b) <= 0 ? (a.X, a.Y, a.Z, b.X, b.Y, b.Z) : (b.X, b.Y, b.Z, a.X, a.Y, a.Z);
    }

    /// <summary>Picks the two directions a face is measured along, so that its patch wastes as little of the image as it can.</summary>
    private static void SetAxes(Face face, Vector3[] corners, Vector3 normal)
    {
        // Level across and straight up for a wall, and east and south for a floor, which fits whatever was built square.
        Vector3 across = MathF.Abs(normal.Y) < 0.99f ? Vector3.Normalize(Vector3.Cross(Vector3.UnitY, normal)) : Vector3.UnitX;
        Vector3 origin = corners[face.Triangles[0] * 3];
        float best = Measure(face, corners, origin, across, Vector3.Cross(normal, across), out _, out _, out _, out _);

        // Anything built at an angle fits better measured along one of its own edges.
        if (face.Triangles.Count <= 64)
        {
            foreach (int triangle in face.Triangles)
            {
                for (int edge = 0; edge < 3; edge++)
                {
                    Vector3 along = corners[triangle * 3 + (edge + 1) % 3] - corners[triangle * 3 + edge];
                    if (along.LengthSquared() < 1e-8f)
                    {
                        continue;
                    }

                    along = Vector3.Normalize(along);
                    float area = Measure(face, corners, origin, along, Vector3.Cross(normal, along), out _, out _, out _, out _);
                    if (area < best * 0.99f)
                    {
                        (best, across) = (area, along);
                    }
                }
            }
        }

        Vector3 up = Vector3.Cross(normal, across);
        Measure(face, corners, origin, across, up, out float low1, out float low2, out float size1, out float size2);
        if (size2 > size1)
        {
            // Wider than tall, so that patches of a height sit in rows.
            (across, up) = (up, across);
            (low1, low2, size1, size2) = (low2, low1, size2, size1);
        }

        (face.Origin, face.Across, face.Up) = (origin, across, up);
        (face.Low1, face.Low2, face.Size1, face.Size2) = (low1, low2, size1, size2);
    }

    private static float Measure(
        Face face, Vector3[] corners, Vector3 origin, Vector3 across, Vector3 up, out float low1, out float low2, out float size1, out float size2)
    {
        (low1, low2) = (float.MaxValue, float.MaxValue);
        (float high1, float high2) = (float.MinValue, float.MinValue);
        foreach (int triangle in face.Triangles)
        {
            for (int corner = 0; corner < 3; corner++)
            {
                Vector3 offset = corners[triangle * 3 + corner] - origin;
                (float first, float second) = (Vector3.Dot(offset, across), Vector3.Dot(offset, up));
                (low1, low2) = (MathF.Min(low1, first), MathF.Min(low2, second));
                (high1, high2) = (MathF.Max(high1, first), MathF.Max(high2, second));
            }
        }

        (size1, size2) = (high1 - low1, high2 - low2);
        return size1 * size2;
    }

    /// <summary>Gives every face a patch on the smallest square image that holds them all. False if none allowed is big enough.</summary>
    private static bool TryLayOut(List<Face> faces, float density, int mostSize, out int size, out int height)
    {
        height = 0;
        foreach (Face face in faces)
        {
            // A pixel at each end, so that the whole face lies between the middles of pixels that are its own.
            face.Width = Math.Max((int)MathF.Ceiling(face.Size1 * density) + 1, 2);
            face.Height = Math.Max((int)MathF.Ceiling(face.Size2 * density) + 1, 2);
        }

        // Tallest first, in rows. The order never depends on anything but the level.
        var order = new int[faces.Count];
        for (int i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        Array.Sort(order, (a, b) =>
        {
            int byHeight = faces[b].Height.CompareTo(faces[a].Height);
            int byWidth = byHeight != 0 ? byHeight : faces[b].Width.CompareTo(faces[a].Width);
            return byWidth != 0 ? byWidth : a.CompareTo(b);
        });

        for (size = 32; size <= mostSize; size *= 2)
        {
            (int x, int y, int rowHeight) = (PlainSize + Gap, 0, PlainSize);
            bool fits = true;
            foreach (int index in order)
            {
                Face face = faces[index];
                if (x + face.Width > size)
                {
                    (x, y, rowHeight) = (0, y + rowHeight + Gap, 0);
                }

                if (face.Width > size || y + face.Height > size)
                {
                    fits = false;
                    break;
                }

                (face.X, face.Y) = (x, y);
                x += face.Width + Gap;
                rowHeight = Math.Max(rowHeight, face.Height);
            }

            if (fits)
            {
                // Only as tall as its rows need, in halves.
                for (height = size; height / 2 >= y + rowHeight && height > 32; height /= 2)
                {
                }

                return true;
            }
        }

        size = 0;
        return false;
    }

    // ---- Spots ----

    /// <summary>
    /// Finds the place in the level that each pixel of each patch stands for, and which way
    /// the surface faces there. A pixel just off the edge of its face stands for the nearest
    /// place on it, so that the edge of a face is never lit by what is past it.
    /// </summary>
    private static void FindSpots(
        List<Face> faces, Vector3[] corners, Vector3[] normals, ReadOnlySpan<ModelVertex> vertices, ReadOnlySpan<int> indices,
        float density, int size, int height, TriangleTree tree, Vector3[] spots, Vector3[] facings, bool[] hasSpot)
    {
        var nearest = new float[size * height];
        Array.Fill(nearest, float.MaxValue);
        var ownerAcross = new Vector3[size * height];
        var ownerUp = new Vector3[size * height];
        Span<Vector2> flat = stackalloc Vector2[3];
        foreach (Face face in faces)
        {
            foreach (int triangle in face.Triangles)
            {
                (float lowX, float lowY, float highX, float highY) = (float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
                for (int corner = 0; corner < 3; corner++)
                {
                    Vector3 offset = corners[triangle * 3 + corner] - face.Origin;
                    flat[corner] = new Vector2((Vector3.Dot(offset, face.Across) - face.Low1) * density, (Vector3.Dot(offset, face.Up) - face.Low2) * density);
                    (lowX, lowY) = (MathF.Min(lowX, flat[corner].X), MathF.Min(lowY, flat[corner].Y));
                    (highX, highY) = (MathF.Max(highX, flat[corner].X), MathF.Max(highY, flat[corner].Y));
                }

                Vector3 middle = (corners[triangle * 3] + corners[triangle * 3 + 1] + corners[triangle * 3 + 2]) / 3;
                int firstX = Math.Max((int)MathF.Floor(lowX) - 1, 0);
                int firstY = Math.Max((int)MathF.Floor(lowY) - 1, 0);
                int lastX = Math.Min((int)MathF.Ceiling(highX) + 1, face.Width - 1);
                int lastY = Math.Min((int)MathF.Ceiling(highY) + 1, face.Height - 1);
                for (int y = firstY; y <= lastY; y++)
                {
                    for (int x = firstX; x <= lastX; x++)
                    {
                        var pixel = new Vector2(x, y);
                        Vector3 shares = FindNearestOn(flat, pixel, out float away);
                        int at = (face.Y + y) * size + face.X + x;

                        // Within three quarters of a pixel of the face, which covers every pixel its edge touches.
                        if (away > 0.75f || away >= nearest[at])
                        {
                            continue;
                        }

                        Vector3 spot = corners[triangle * 3] * shares.X + corners[triangle * 3 + 1] * shares.Y + corners[triangle * 3 + 2] * shares.Z;

                        // A little toward the middle of its triangle, so that a spot on an edge is not exactly in the wall that stands there.
                        Vector3 inward = middle - spot;
                        float room = inward.Length();
                        spot += room > 1e-6f ? inward / room * MathF.Min(0.002f, room * 0.5f) : Vector3.Zero;
                        Vector3 smooth = vertices[indices[triangle * 3]].Normal * shares.X + vertices[indices[triangle * 3 + 1]].Normal * shares.Y
                            + vertices[indices[triangle * 3 + 2]].Normal * shares.Z;
                        bool isUsable = smooth.LengthSquared() > 1e-6f && Vector3.Dot(Vector3.Normalize(smooth), normals[triangle]) > 0.1f;
                        (nearest[at], spots[at], hasSpot[at]) = (away, spot, true);
                        facings[at] = isUsable ? Vector3.Normalize(smooth) : normals[triangle];
                        (ownerAcross[at], ownerUp[at]) = (face.Across, face.Up);
                    }
                }
            }
        }

        // A floor often runs on under a wall that stands on it. A spot just inside the wall would be black, and would
        // darken the floor beside it. Such a spot is moved out through the wall's face to the open side.
        float reach = 1 / density;
        Parallel.For(0, height, y =>
        {
            Span<Vector3> ways = stackalloc Vector3[4];
            for (int x = 0; x < size; x++)
            {
                int at = y * size + x;
                if (!hasSpot[at])
                {
                    continue;
                }

                (ways[0], ways[1], ways[2], ways[3]) = (ownerAcross[at], -ownerAcross[at], ownerUp[at], -ownerUp[at]);
                Vector3 from = spots[at] + facings[at] * Lift;
                float least = reach;
                Vector3 moved = spots[at];
                foreach (Vector3 way in ways)
                {
                    if (tree.TryFindFirst(from, way, least, out TreeHit hit) && hit.IsBack)
                    {
                        (least, moved) = (hit.Distance, spots[at] + way * (hit.Distance + 0.002f));
                    }
                }

                spots[at] = moved;
            }
        });
    }

    /// <summary>The place on a flat triangle nearest a point, as a share of each corner, and how far away it is. Nothing away if the point is on it.</summary>
    private static Vector3 FindNearestOn(ReadOnlySpan<Vector2> triangle, Vector2 point, out float away)
    {
        (Vector2 a, Vector2 b, Vector2 c) = (triangle[0], triangle[1], triangle[2]);
        float area = Cross(b - a, c - a);
        if (MathF.Abs(area) > 1e-9f)
        {
            float second = Cross(point - a, c - a) / area;
            float third = Cross(b - a, point - a) / area;
            if (second >= 0 && third >= 0 && second + third <= 1)
            {
                away = 0;
                return new Vector3(1 - second - third, second, third);
            }
        }

        // Outside: the nearest place on one of its three edges.
        away = float.MaxValue;
        Vector3 best = new(1, 0, 0);
        for (int edge = 0; edge < 3; edge++)
        {
            Vector2 from = triangle[edge];
            Vector2 to = triangle[(edge + 1) % 3];
            Vector2 along = to - from;
            float length = along.LengthSquared();
            float share = length > 1e-12f ? Math.Clamp(Vector2.Dot(point - from, along) / length, 0, 1) : 0;
            float distance = Vector2.Distance(point, from + along * share);
            if (distance < away)
            {
                away = distance;
                best = Vector3.Zero;
                best[edge] = 1 - share;
                best[(edge + 1) % 3] = share;
            }
        }

        return best;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    // ---- Light ----

    private static Vector3 FindDirectLight(
        TriangleTree tree, SkySettings sky, GlowPoint[] glows, Vector2[] disc, Vector3[] dome, Vector3 spot, Vector3 facing)
    {
        Vector3 from = spot + facing * Lift;
        Vector3 light = sky.Indoor;

        // Each light in the sky, from several places across its width, so that the edge of a shadow is soft.
        for (int i = 0; i < sky.Directions.Length; i++)
        {
            MakeAxes(sky.Directions[i], out Vector3 side, out Vector3 other);
            float spread = MathF.Tan(sky.Diameters[i] * 0.5f * (MathF.PI / 180));
            float seen = 0;
            foreach (Vector2 offset in disc)
            {
                Vector3 toward = Vector3.Normalize(sky.Directions[i] + (side * offset.X + other * offset.Y) * spread);
                float square = Vector3.Dot(facing, toward);
                if (square > 0)
                {
                    seen += square * tree.FindLightAlong(from, toward, Far);
                }
            }

            light += sky.Colors[i] * (seen / disc.Length);
        }

        // The sky itself: how much of it can be seen from here.
        if (sky.Outdoor != Vector3.Zero)
        {
            MakeAxes(facing, out Vector3 side, out Vector3 other);
            float seen = 0;
            foreach (Vector3 way in dome)
            {
                Vector3 toward = side * way.X + other * way.Y + facing * way.Z;
                if (toward.Y > 0)
                {
                    seen += tree.FindLightAlong(from, toward, Far);
                }
            }

            light += sky.Outdoor * (seen / dome.Length);
        }

        // Surfaces that glow.
        foreach (GlowPoint glow in glows)
        {
            Vector3 toward = glow.Position - from;
            float distance = toward.Length();
            if (distance < 0.02f)
            {
                continue;
            }

            toward /= distance;
            float here = Vector3.Dot(facing, toward);
            float there = -Vector3.Dot(glow.Normal, toward);
            if (here > 0 && there > 0)
            {
                // Never nearer than a hand's width, or one spot beside a lamp would be given all its light.
                float falloff = here * there / (MathF.PI * MathF.Max(distance * distance, 0.05f));
                light += glow.Light * (falloff * tree.FindLightAlong(from, toward, distance - 0.01f));
            }
        }

        return light;
    }

    private static Vector3 FindBouncedLight(
        TriangleTree tree, Vector3[] dome, Vector3 spot, Vector3 facing, Vector3[] light, int size,
        Vector2[] places, int[] faceOf, List<Face> faces, int[] materialOf, Vector3[] albedo)
    {
        Vector3 from = spot + facing * Lift;
        MakeAxes(facing, out Vector3 side, out Vector3 other);
        Vector3 sum = Vector3.Zero;
        foreach (Vector3 way in dome)
        {
            Vector3 toward = side * way.X + other * way.Y + facing * way.Z;
            if (!tree.TryFindFirst(from, toward, Far, out TreeHit hit) || hit.IsBack || faceOf[hit.Triangle] < 0)
            {
                continue;
            }

            // The light on the surface that was met, and how much of it that surface sends back.
            Face face = faces[faceOf[hit.Triangle]];
            Vector2 place = places[hit.Triangle * 3] * (1 - hit.Second - hit.Third) + places[hit.Triangle * 3 + 1] * hit.Second + places[hit.Triangle * 3 + 2] * hit.Third;
            int x = Math.Clamp((int)place.X, face.X, face.X + face.Width - 1);
            int y = Math.Clamp((int)place.Y, face.Y, face.Y + face.Height - 1);
            Vector3 color = materialOf[hit.Triangle] < 0 ? new Vector3(0.5f) : albedo[materialOf[hit.Triangle]];
            sum += light[y * size + x] * color;
        }

        return sum / dome.Length;
    }

    /// <summary>How much of the light that lands on each material it sends back, by color: its tint times the average of its image.</summary>
    private static Vector3[] FindAlbedo(ModelTag model)
    {
        var albedo = new Vector3[model.Materials.Count];
        for (int i = 0; i < albedo.Length; i++)
        {
            ModelMaterial material = model.Materials[i];
            var image = Vector3.One;
            if (material.Bitmap is { Slot.State: TagState.Loaded, Tag: BitmapTag { Width: > 0, Height: > 0 } bitmap } && bitmap.FindDataProblem() is null)
            {
                ReadOnlySpan<byte> pixels = bitmap.Pixels.Bytes;
                int step = Math.Max(pixels.Length / 4 / 4096, 1);
                Vector3 sum = Vector3.Zero;
                int counted = 0;
                for (int pixel = 0; pixel < pixels.Length / 4; pixel += step, counted++)
                {
                    sum += new Vector3(ToLight(pixels[pixel * 4]), ToLight(pixels[pixel * 4 + 1]), ToLight(pixels[pixel * 4 + 2]));
                }

                image = sum / counted;
            }

            var tint = new Vector3(
                MathF.Pow(Math.Clamp(material.Color.Red, 0, 1), LightmapTag.Gamma), MathF.Pow(Math.Clamp(material.Color.Green, 0, 1), LightmapTag.Gamma),
                MathF.Pow(Math.Clamp(material.Color.Blue, 0, 1), LightmapTag.Gamma));

            // Nothing sends back all the light that lands on it.
            albedo[i] = Vector3.Min(tint * image, new Vector3(0.9f));
        }

        return albedo;

        static float ToLight(byte stored) => MathF.Pow(stored / 255f, LightmapTag.Gamma);
    }

    /// <summary>Scatters points over the surfaces that give off light, more of them on the bigger and brighter ones.</summary>
    private static GlowPoint[] FindGlowPoints(ModelTag model, int[] materialOf, Vector3[] corners, Vector3[] normals, int wanted)
    {
        var glowing = new List<(int Triangle, float Area, Vector3 Light)>();
        float sum = 0;
        for (int i = 0; i < materialOf.Length; i++)
        {
            if (materialOf[i] < 0 || model.Materials[materialOf[i]] is not { Glows: true, EmittedLightPower: > 0 } material)
            {
                continue;
            }

            float area = Vector3.Cross(corners[i * 3 + 1] - corners[i * 3], corners[i * 3 + 2] - corners[i * 3]).Length() * 0.5f;
            if (area > 1e-6f)
            {
                var light = new Vector3(material.EmissionColor.Red, material.EmissionColor.Green, material.EmissionColor.Blue) * material.EmittedLightPower;
                glowing.Add((i, area, light));
                sum += area * material.EmittedLightPower;
            }
        }

        var points = new List<GlowPoint>();
        foreach ((int triangle, float area, Vector3 light) in glowing)
        {
            float power = model.Materials[materialOf[triangle]].EmittedLightPower;
            int share = Math.Clamp((int)MathF.Round(wanted * area * power / sum), 1, wanted);
            for (int i = 0; i < share; i++)
            {
                // Spread evenly over the triangle, the same way every time.
                float root = MathF.Sqrt(FindEvenFraction(i, 2));
                float second = FindEvenFraction(i, 3);
                Vector3 position = corners[triangle * 3] * (1 - root) + corners[triangle * 3 + 1] * (root * (1 - second)) + corners[triangle * 3 + 2] * (root * second);
                points.Add(new GlowPoint(position, normals[triangle], light * (area / share)));
            }
        }

        return [.. points];
    }

    /// <summary>The numbers 0, 1, 2... turned into fractions that fill the space from 0 to 1 evenly, in a fixed order.</summary>
    private static float FindEvenFraction(int index, int by)
    {
        float result = 0;
        float step = 1f / by;
        for (int left = index + 1; left > 0; left /= by, step /= by)
        {
            result += left % by * step;
        }

        return result;
    }

    /// <summary>Places across a round light, from -1 to 1, spread evenly.</summary>
    private static Vector2[] MakeDisc(int count)
    {
        var disc = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float radius = MathF.Sqrt((i + 0.5f) / count);
            float angle = i * 2.39996323f;
            disc[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }

        return disc;
    }

    /// <summary>
    /// Directions over a dome, more of them near the top, where light falls more squarely. Z is straight out
    /// of the surface. Every spot uses the same ones, so that what they miss is missed evenly and does not
    /// show as speckle.
    /// </summary>
    private static Vector3[] MakeDome(int count)
    {
        var dome = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float radius = MathF.Sqrt((i + 0.5f) / count);
            float angle = i * 2.39996323f;
            dome[i] = new Vector3(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius, MathF.Sqrt(MathF.Max(1 - radius * radius, 0)));
        }

        return dome;
    }

    /// <summary>Two directions square to a third and to each other. The same third always gives the same two.</summary>
    private static void MakeAxes(Vector3 forward, out Vector3 side, out Vector3 other)
    {
        Vector3 helper = MathF.Abs(forward.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX;
        side = Vector3.Normalize(Vector3.Cross(helper, forward));
        other = Vector3.Cross(forward, side);
    }

    /// <summary>Copies light outward into the pixels round each patch, so that the blur a graphics card puts on an image finds no black.</summary>
    private static void Spread(Vector3[] light, bool[] hasSpot, int size, int height)
    {
        for (int pass = 0; pass < Gap; pass++)
        {
            var found = new List<(int At, Vector3 Light)>();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (hasSpot[y * size + x])
                    {
                        continue;
                    }

                    Vector3 sum = Vector3.Zero;
                    int count = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            (int nx, int ny) = (x + dx, y + dy);
                            if (nx >= 0 && ny >= 0 && nx < size && ny < height && hasSpot[ny * size + nx])
                            {
                                sum += light[ny * size + nx];
                                count++;
                            }
                        }
                    }

                    if (count > 0)
                    {
                        found.Add((y * size + x, sum / count));
                    }
                }
            }

            foreach ((int at, Vector3 value) in found)
            {
                (light[at], hasSpot[at]) = (value, true);
            }
        }
    }
}
