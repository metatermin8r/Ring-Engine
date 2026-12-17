using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using SharpGLTF.Schema2;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    private void WriteModel(string file, string tagName, string sourceName)
    {
        ModelRoot root;
        try
        {
            root = ModelRoot.Load(file);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The library reports bad files with many kinds of exception.
            throw new ImportException($"The model could not be read. {exception.Message}");
        }

        Scene scene = root.DefaultScene ?? root.LogicalScenes.FirstOrDefault()
            ?? throw new ImportException("The file has no scene in it.");
        Geometry geometry = ReadGeometry(scene);
        if (geometry.Indices.Count == 0)
        {
            throw new ImportException("The file has no triangles in it.");
        }

        TagDocument document = OpenOrCreate(tagName + ".model");
        TagStructDefinition definition = document.Slot.Definition.Struct;
        var existing = (ModelTag)(_fresh ? document.Slot.Definition.CreateTag() : document.Slot.Tag);

        Vector3 low = geometry.Vertices[0].Position;
        Vector3 high = low;
        foreach (ModelVertex vertex in geometry.Vertices)
        {
            low = Vector3.Min(low, vertex.Position);
            high = Vector3.Max(high, vertex.Position);
        }

        byte[] data =
        [
            .. MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(geometry.Vertices)),
            .. MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(geometry.Indices)),
        ];
        string folder = tagName[..(tagName.LastIndexOf('/') + 1)];
        Save(document, (Tag)Set(definition, existing,
            ("source", sourceName),
            ("materials", MakeMaterials(definition, geometry.Materials, existing, folder, sourceName)),
            ("parts", MakeParts(definition, geometry.Parts)),
            ("size", high - low),
            ("vertex_count", geometry.Vertices.Count),
            ("triangle_count", geometry.Indices.Count / 3),
            ("geometry", new TagData(data))));
    }

    /// <summary>Everything in the scene, joined into one mesh and grouped by material.</summary>
    private sealed record Geometry(
        List<ModelVertex> Vertices, List<int> Indices, List<Material?> Materials, List<(int FirstTriangle, int Count)> Parts);

    private Geometry ReadGeometry(Scene scene)
    {
        var pieces = new List<(Material? Material, MeshPrimitive Primitive, Matrix4x4 Transform)>();
        foreach (Node node in Node.Flatten(scene))
        {
            if (node.Skin is not null)
            {
                Warn("Skeletons are not supported yet, so the model was imported in its resting pose.");
            }

            foreach (MeshPrimitive primitive in node.Mesh?.Primitives ?? [])
            {
                pieces.Add((primitive.Material, primitive, node.Skin is null ? node.WorldMatrix : Matrix4x4.Identity));
            }
        }

        var geometry = new Geometry([], [], [], []);
        foreach (var group in pieces.GroupBy(piece => piece.Material?.LogicalIndex ?? -1).OrderBy(group => group.Key))
        {
            int firstIndex = geometry.Indices.Count;
            foreach ((_, MeshPrimitive primitive, Matrix4x4 transform) in group)
            {
                ReadPrimitive(primitive, transform, geometry);
            }

            if (geometry.Indices.Count > firstIndex)
            {
                geometry.Materials.Add(group.First().Material);
                geometry.Parts.Add((firstIndex / 3, (geometry.Indices.Count - firstIndex) / 3));
            }
        }

        return geometry;
    }

    private void ReadPrimitive(MeshPrimitive primitive, Matrix4x4 transform, Geometry geometry)
    {
        IList<Vector3>? positions = primitive.GetVertexAccessor("POSITION")?.AsVector3Array();
        List<(int A, int B, int C)> triangles = [.. primitive.GetTriangleIndices()];
        if (positions is null || triangles.Count == 0)
        {
            Warn("Points and lines were left out. Only triangles are supported.");
            return;
        }

        IList<Vector3>? normals = primitive.GetVertexAccessor("NORMAL")?.AsVector3Array();
        int coordinateSet = primitive.Material?.FindChannel("BaseColor")?.TextureCoordinate ?? 0;
        IList<Vector2>? coordinates = primitive.GetVertexAccessor($"TEXCOORD_{coordinateSet}")?.AsVector2Array();

        // Normals need a different transform, or stretched models are lit wrongly.
        Matrix4x4 normalTransform = Matrix4x4.Invert(transform, out Matrix4x4 inverse)
            ? Matrix4x4.Transpose(inverse)
            : Matrix4x4.Identity;

        // Mirroring a model turns its triangles inside out, so turn them back.
        bool mirrored = transform.GetDeterminant() < 0;
        int firstVertex = geometry.Vertices.Count;
        if (normals is not null)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                geometry.Vertices.Add(MakeVertex(i, Vector3.TransformNormal(normals[i], normalTransform)));
            }
        }

        foreach ((int a, int b, int c) in triangles)
        {
            (int second, int third) = mirrored ? (c, b) : (b, c);
            if (normals is not null)
            {
                geometry.Indices.AddRange([firstVertex + a, firstVertex + second, firstVertex + third]);
                continue;
            }

            // With no normals, glTF says each triangle is flat, so none can share vertices.
            Vector3 corner = Place(a);
            Vector3 flat = Vector3.Cross(Place(second) - corner, Place(third) - corner);
            foreach (int index in (ReadOnlySpan<int>)[a, second, third])
            {
                geometry.Indices.Add(geometry.Vertices.Count);
                geometry.Vertices.Add(MakeVertex(index, flat));
            }
        }

        Vector3 Place(int index) => Vector3.Transform(positions[index], transform);

        ModelVertex MakeVertex(int index, Vector3 normal) => new(
            Place(index),
            normal.LengthSquared() > 0 ? Vector3.Normalize(normal) : Vector3.UnitY,
            coordinates?[index] ?? Vector2.Zero);
    }

    private ITagBlock MakeMaterials(
        TagStructDefinition definition, List<Material?> materials, ModelTag existing, string folder, string sourceName)
    {
        TagField field = definition.Fields.First(field => field.Name == "materials");
        TagStructDefinition element = field.Element!;
        TagField bitmap = element.Fields.First(part => part.Name == "bitmap");
        var bitmaps = new Dictionary<int, string>();
        var names = new HashSet<string>();
        var result = new List<TagStruct>();
        foreach (Material? material in materials)
        {
            // Names decide which settings to keep next time, so each must be different.
            string baseName = string.IsNullOrWhiteSpace(material?.Name) ? "default" : material.Name;
            string name = baseName;
            for (int i = 2; !names.Add(name); i++)
            {
                name = $"{baseName} {i}";
            }

            MaterialChannel? channel = material?.FindChannel("BaseColor");
            string? bitmapPath = null;
            if (channel?.Texture?.PrimaryImage is Image image)
            {
                if (!bitmaps.TryGetValue(image.LogicalIndex, out bitmapPath))
                {
                    bitmapPath = NameBitmap(image, folder, bitmaps.Values);
                    bitmaps.Add(image.LogicalIndex, bitmapPath);
                    WriteBitmap(image.Content.Content.ToArray(), bitmapPath, sourceName);
                }
            }

            if (existing.Materials.FirstOrDefault(old => old.Name == name) is ModelMaterial kept)
            {
                result.Add(kept);
                continue;
            }

            if (material is not null && material.Alpha != AlphaMode.OPAQUE)
            {
                Warn($"The material '{name}' is see-through, which is not supported yet. It will look solid.");
            }

            Vector4 color = channel?.Color ?? Vector4.One;
            result.Add(Set(element, element.Create(),
                ("name", name),
                ("color", new TagColor(ToScreen(color.X), ToScreen(color.Y), ToScreen(color.Z))),
                ("bitmap", bitmap.MakeReference(bitmapPath is null ? null : _workspace.Library.Load(bitmapPath)))));
        }

        return field.EmptyBlock!.With(result);

        // glTF stores material colors in linear light, but everything here uses screen colors.
        static float ToScreen(float linear)
        {
            float screen = linear <= 0.0031308f ? linear * 12.92f : 1.055f * MathF.Pow(linear, 1 / 2.4f) - 0.055f;
            return Math.Clamp(MathF.Round(screen, 3), 0, 1);
        }
    }

    private static string NameBitmap(Image image, string folder, IEnumerable<string> taken)
    {
        string name = CleanName(string.IsNullOrWhiteSpace(image.Name)
            ? Path.GetFileNameWithoutExtension(image.Content.SourcePath ?? "")
            : image.Name);
        name = folder + (name.Length == 0 ? "image" : name);
        string path = name + ".bitmap";
        for (int i = 2; taken.Contains(path); i++)
        {
            path = $"{name}_{i}.bitmap";
        }

        return path;
    }

    private static ITagBlock MakeParts(TagStructDefinition definition, List<(int FirstTriangle, int Count)> parts)
    {
        TagField field = definition.Fields.First(field => field.Name == "parts");
        TagStructDefinition element = field.Element!;
        return field.EmptyBlock!.With(parts.Select((part, index) => Set(element, element.Create(),
            ("material", index),
            ("first_triangle", part.FirstTriangle),
            ("triangle_count", part.Count))));
    }

    private void Warn(string message)
    {
        if (!_warnings.Contains(message))
        {
            _warnings.Add(message);
        }
    }
}
