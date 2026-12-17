using System.Numerics;
using System.Runtime.InteropServices;

namespace Engine.Core.Tags;

/// <summary>One corner of a triangle, exactly as it is stored and sent to the graphics card.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct ModelVertex(Vector3 Position, Vector3 Normal, Vector2 TextureCoordinate)
{
    public const int SizeInBytes = 32;
}

/// <summary>A 3D shape, made by Tool from a glTF file.</summary>
[Tag("model", 1, IsArt = true)]
public sealed class ModelTag : Tag
{
    [TagField("The file it was imported from.", IsImported = true)]
    public string Source { get; private set; } = "";

    [TagField("How each kind of surface looks. Importing again keeps what you change here.", MaxCount = 64, IsImported = true)]
    public TagBlock<ModelMaterial> Materials { get; private set; } = TagBlock<ModelMaterial>.Empty;

    [TagField("Which triangles use which material.", MaxCount = 64, IsImported = true)]
    public TagBlock<ModelPart> Parts { get; private set; } = TagBlock<ModelPart>.Empty;

    [TagField("Width, height and depth.", Unit = "m", IsImported = true)]
    public Vector3 Size { get; private set; }

    [TagField("Corners in the model.", Min = 0, Max = 2_000_000, IsImported = true)]
    public int VertexCount { get; private set; }

    [TagField("Triangles in the model.", Min = 0, Max = 2_000_000, IsImported = true)]
    public int TriangleCount { get; private set; }

    [TagField("The vertices, then three whole numbers per triangle.", IsImported = true)]
    public TagData Geometry { get; private set; } = TagData.Empty;

    /// <summary>Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<ModelVertex> Vertices =>
        MemoryMarshal.Cast<byte, ModelVertex>(Geometry.Bytes[..(VertexCount * ModelVertex.SizeInBytes)]);

    /// <summary>Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<int> Indices => MemoryMarshal.Cast<byte, int>(Geometry.Bytes[(VertexCount * ModelVertex.SizeInBytes)..]);

    public override string? FindDataProblem()
    {
        if (VertexCount < 0 || TriangleCount < 0
            || Geometry.Bytes.Length != (long)VertexCount * ModelVertex.SizeInBytes + (long)TriangleCount * 3 * sizeof(int))
        {
            return "The geometry does not match the number of vertices and triangles.";
        }

        foreach (int index in Indices)
        {
            if ((uint)index >= (uint)VertexCount)
            {
                return "A triangle uses a vertex that does not exist.";
            }
        }

        return Parts.Any(part => part.FirstTriangle < 0 || part.TriangleCount < 0
            || (long)part.FirstTriangle + part.TriangleCount > TriangleCount)
            ? "A part uses triangles that do not exist."
            : null;
    }
}

public sealed class ModelMaterial : TagStruct
{
    [TagField("The material's name in the source file.", IsImported = true)]
    public string Name { get; private set; } = "";

    [TagField("Tints the bitmap, or is used alone if there is none.")]
    public TagColor Color { get; private set; } = new(1, 1, 1);

    [TagField("The image on the surface.")]
    public TagReference<BitmapTag> Bitmap { get; private set; }
}

public sealed class ModelPart : TagStruct
{
    [TagField("Which material covers this part.", IndexOf = nameof(ModelTag.Materials), IsImported = true)]
    public int Material { get; private set; } = -1;

    [TagField("The first triangle in the part.", IsImported = true)]
    public int FirstTriangle { get; private set; }

    [TagField("How many triangles are in the part.", IsImported = true)]
    public int TriangleCount { get; private set; }
}

public enum BitmapFilter
{
    Smooth,
    Pixelated,
}

/// <summary>An image, made by Tool from a PNG or TGA file or an image inside a model.</summary>
[Tag("bitmap", 1, IsArt = true)]
public sealed class BitmapTag : Tag
{
    /// <summary>The widest and tallest image that every supported graphics card can draw.</summary>
    public const int MaxSize = 4096;

    [TagField("The file it was imported from.", IsImported = true)]
    public string Source { get; private set; } = "";

    [TagField("How it looks up close. Importing again keeps what you choose.")]
    public BitmapFilter Filter { get; private set; }

    [TagField("Width.", Unit = "pixels", Min = 0, Max = MaxSize, IsImported = true)]
    public int Width { get; private set; }

    [TagField("Height.", Unit = "pixels", Min = 0, Max = MaxSize, IsImported = true)]
    public int Height { get; private set; }

    [TagField("Red, green, blue and alpha for each pixel, from the top left.", IsImported = true)]
    public TagData Pixels { get; private set; } = TagData.Empty;

    public override string? FindDataProblem() =>
        Width < 0 || Height < 0 || Pixels.Bytes.Length != (long)Width * Height * 4
            ? "The pixels do not match the width and height."
            : null;
}
