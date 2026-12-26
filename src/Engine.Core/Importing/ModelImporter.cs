using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Core.Objects;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using SharpGLTF.Schema2;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>Half a turn about the upright axis.</summary>
    private static readonly Matrix4x4 Turn = Matrix4x4.CreateRotationY(MathF.PI);

    /// <param name="turn">True or false to say which way it faces, or null to keep what the tag already says.</param>
    /// <param name="leftOut">Nodes of the file to leave out, by their numbers in it, or null for none.</param>
    /// <returns>For each of the model's materials, its number in the file, or -1 for the one that has none.</returns>
    /// <param name="middle">Where in the file the model's origin goes. For a part of a level that is to be something of its own, made about its middle.</param>
    private List<int> WriteModel(string file, string tagName, string sourceName, bool? turn, HashSet<int>? leftOut = null, Vector3 middle = default)
    {
        ModelRoot root = LoadGltf(file, "model");
        Scene scene = root.DefaultScene ?? root.LogicalScenes.FirstOrDefault()
            ?? throw new ImportException("The file has no scene in it.");
        TagDocument document = OpenOrCreate(tagName + ".model");
        TagStructDefinition definition = document.Slot.Definition.Struct;
        var existing = (ModelTag)(_fresh ? document.Slot.Definition.CreateTag() : document.Slot.Tag);
        bool turns = turn ?? existing.TurnAround;
        Skeleton? skeleton = ReadSkeleton(root, turns);
        Geometry geometry = ReadGeometry(scene, skeleton, turns, leftOut, middle);
        if (geometry.Indices.Count == 0)
        {
            throw new ImportException("The file has no triangles in it.");
        }

        // A model with bones is measured as it stands at rest, which is where its vertices end up.
        Matrix4x4[] bones = skeleton?.FindRestBones() ?? [];
        Vector3 low = new(float.MaxValue);
        Vector3 high = new(float.MinValue);
        for (int i = 0; i < geometry.Vertices.Count; i++)
        {
            Vector3 position = geometry.Vertices[i].Position;
            if (skeleton is not null)
            {
                ModelSkin skin = geometry.Skin[i];
                position = (Vector3.Transform(position, bones[skin.Bone0]) * skin.Weight0 + Vector3.Transform(position, bones[skin.Bone1]) * skin.Weight1
                    + Vector3.Transform(position, bones[skin.Bone2]) * skin.Weight2 + Vector3.Transform(position, bones[skin.Bone3]) * skin.Weight3) / 255;
            }

            (low, high) = (Vector3.Min(low, position), Vector3.Max(high, position));
        }

        byte[] data =
        [
            .. MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(geometry.Vertices)),
            .. MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(geometry.Indices)),
            .. MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(geometry.Skin)),
            .. MemoryMarshal.AsBytes<ModelNodeData>(skeleton?.MakeNodeData() ?? []),
        ];
        string folder = tagName[..(tagName.LastIndexOf('/') + 1)];
        TagField nodes = definition.Fields.First(field => field.Name == "nodes");
        Save(document, (Tag)Set(definition, existing,
            ("source", sourceName),
            ("materials", MakeMaterials(definition, geometry.Materials, existing, folder, sourceName)),
            ("parts", MakeParts(definition, geometry.Parts)),
            ("size", high - low),
            ("vertex_count", geometry.Vertices.Count),
            ("triangle_count", geometry.Indices.Count / 3),
            ("nodes", MakeNodes(nodes, skeleton)),
            ("turn_around", turns),
            ("markers", MakeMarkers(definition.Fields.First(field => field.Name == "markers"), existing, scene, skeleton, turns)),
            ("geometry", new TagData(data))));
        return [.. geometry.Materials.Select(material => material?.LogicalIndex ?? -1)];
    }

    private static ModelRoot LoadGltf(string file, string what)
    {
        try
        {
            return ModelRoot.Load(file);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The library reports bad files with many kinds of exception.
            throw new ImportException($"The {what} could not be read. {exception.Message}");
        }
    }

    /// <summary>Makes the block of bone names and parents, which is the same for a model and for clips.</summary>
    private static ITagBlock MakeNodes(TagField field, Skeleton? skeleton) => field.EmptyBlock!.With(
        (skeleton?.Joints ?? []).Select((joint, index) => Set(field.Element!, field.Element!.Create(),
            ("name", joint.Name ?? $"bone {index}"),
            ("parent", skeleton!.Parents[index]))));

    /// <summary>Everything in the scene, joined into one mesh and grouped by material.</summary>
    /// <param name="Skin">What moves each vertex. Empty for a model with no bones.</param>
    private sealed record Geometry(
        List<ModelVertex> Vertices, List<int> Indices, List<ModelSkin> Skin, List<Material?> Materials, List<(int FirstTriangle, int Count)> Parts);

    private Geometry ReadGeometry(Scene scene, Skeleton? skeleton, bool turns, HashSet<int>? leftOut = null, Vector3 middle = default)
    {
        Matrix4x4 back = Matrix4x4.CreateTranslation(-middle);
        var pieces = new List<(Material? Material, MeshPrimitive Primitive, Matrix4x4 Transform, int Bone)>();
        foreach (Node node in Node.Flatten(scene))
        {
            if (leftOut?.Contains(node.LogicalIndex) == true)
            {
                continue;
            }

            foreach (MeshPrimitive primitive in node.Mesh?.Primitives ?? [])
            {
                if (skeleton is null)
                {
                    pieces.Add((primitive.Material, primitive, (turns ? node.WorldMatrix * Turn : node.WorldMatrix) * back, -1));
                }
                else if (node.Skin is not null)
                {
                    // A skinned mesh says where its vertices are through its bones, not through where it is placed.
                    pieces.Add((primitive.Material, primitive, Matrix4x4.Identity, -1));
                }
                else
                {
                    // Something rigid in a model with bones follows the bone it hangs from.
                    pieces.Add((primitive.Material, primitive, node.WorldMatrix, skeleton.FindBoneAbove(node)));
                }
            }
        }

        var geometry = new Geometry([], [], [], [], []);
        foreach (var group in pieces.GroupBy(piece => piece.Material?.LogicalIndex ?? -1).OrderBy(group => group.Key))
        {
            int firstIndex = geometry.Indices.Count;
            foreach ((_, MeshPrimitive primitive, Matrix4x4 transform, int bone) in group)
            {
                ReadPrimitive(primitive, transform, geometry, skeleton, bone);
            }

            if (geometry.Indices.Count > firstIndex)
            {
                geometry.Materials.Add(group.First().Material);
                geometry.Parts.Add((firstIndex / 3, (geometry.Indices.Count - firstIndex) / 3));
            }
        }

        return geometry;
    }

    /// <param name="bone">The one bone that moves all of it, or -1 to read that for each vertex.</param>
    private void ReadPrimitive(MeshPrimitive primitive, Matrix4x4 transform, Geometry geometry, Skeleton? skeleton, int bone)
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
        ModelSkin[]? skins = skeleton is null ? null
            : bone >= 0 ? null
            : ReadSkin(primitive, skeleton, positions.Count);
        var whole = new ModelSkin((byte)Math.Max(bone, 0), 0, 0, 0, 255, 0, 0, 0);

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
                Add(i, Vector3.TransformNormal(normals[i], normalTransform));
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
                Add(index, flat);
            }
        }

        Vector3 Place(int index) => Vector3.Transform(positions[index], transform);

        void Add(int index, Vector3 normal)
        {
            geometry.Vertices.Add(new ModelVertex(
                Place(index),
                normal.LengthSquared() > 0 ? Vector3.Normalize(normal) : Vector3.UnitY,
                coordinates?[index] ?? Vector2.Zero));
            if (skeleton is not null)
            {
                geometry.Skin.Add(skins?[index] ?? whole);
            }
        }
    }

    /// <summary>
    /// What a material is made of, going by a word in its name: a naming convention in
    /// the source file fills the slot, as Halo's importers do (Law 9). It is only a first
    /// guess, made when the material is new. Whatever is set by hand afterwards is kept.
    /// </summary>
    internal static MaterialType GuessMaterialType(string name)
    {
        (string Word, MaterialType Type)[] words =
        [
            ("grate", MaterialType.ThinMetal), ("grating", MaterialType.ThinMetal), ("sheet", MaterialType.ThinMetal),
            ("panel", MaterialType.ThinMetal), ("rail", MaterialType.ThinMetal),
            ("hollow", MaterialType.HollowMetal), ("duct", MaterialType.HollowMetal), ("drum", MaterialType.HollowMetal),
            ("pipe", MaterialType.HollowMetal),
            ("metal", MaterialType.ThickMetal), ("steel", MaterialType.ThickMetal), ("iron", MaterialType.ThickMetal),
            ("wood", MaterialType.Wood), ("plank", MaterialType.Wood), ("timber", MaterialType.Wood),
            ("dirt", MaterialType.Dirt), ("mud", MaterialType.Dirt), ("soil", MaterialType.Dirt), ("grass", MaterialType.Dirt),
            ("ground", MaterialType.Dirt),
            ("sand", MaterialType.Sand), ("snow", MaterialType.Snow), ("ice", MaterialType.Ice),
            ("glass", MaterialType.Glass), ("window", MaterialType.Glass),
            ("rubber", MaterialType.Rubber), ("plastic", MaterialType.Plastic), ("water", MaterialType.Water),
            ("leaf", MaterialType.Leaves), ("leaves", MaterialType.Leaves), ("foliage", MaterialType.Leaves),
            ("bush", MaterialType.Leaves),
            ("stone", MaterialType.Stone), ("rock", MaterialType.Stone), ("concrete", MaterialType.Stone),
            ("brick", MaterialType.Stone), ("tile", MaterialType.Stone),
        ];
        foreach ((string word, MaterialType type) in words)
        {
            if (name.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return type;
            }
        }

        return MaterialFinder.Default;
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

            // What glows: glTF's emissive image and color. An image with no color given glows as it is.
            MaterialChannel? glow = material?.FindChannel("Emissive");
            string? glowPath = null;
            if (glow?.Texture?.PrimaryImage is Image glowImage)
            {
                if (!bitmaps.TryGetValue(glowImage.LogicalIndex, out glowPath))
                {
                    glowPath = NameBitmap(glowImage, folder, bitmaps.Values);
                    bitmaps.Add(glowImage.LogicalIndex, glowPath);
                    WriteBitmap(glowImage.Content.Content.ToArray(), glowPath, sourceName);
                }
            }

            Vector4 glowColor = glow?.Color ?? Vector4.Zero;
            var emissionColor = new TagColor(ToScreen(glowColor.X), ToScreen(glowColor.Y), ToScreen(glowColor.Z));
            if (glowPath is not null && glowColor.X + glowColor.Y + glowColor.Z <= 0)
            {
                emissionColor = new TagColor(1, 1, 1);
            }

            if (existing.Materials.FirstOrDefault(old => old.Name == name) is ModelMaterial kept)
            {
                // Its settings are kept as they are, a glow turned off by hand included. The file's emission image is
                // still made into a bitmap above, ready to be chosen in Lifeworker.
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
                ("bitmap", bitmap.MakeReference(bitmapPath is null ? null : _workspace.Library.Load(bitmapPath))),
                ("emission", bitmap.MakeReference(glowPath is null ? null : _workspace.Library.Load(glowPath))),
                ("emission_color", emissionColor),
                ("material_type", GuessMaterialType(name))));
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
