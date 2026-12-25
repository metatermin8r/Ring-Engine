using System.Numerics;
using System.Runtime.InteropServices;

namespace Engine.Core.Tags;

/// <summary>Where one corner of the lit level is on its lightmap, and which of the model's corners it is.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct LightmapVertex(int Vertex, Vector2 Coordinate)
{
    public const int SizeInBytes = 12;
}

/// <summary>
/// The baked light on a level's walls and floors: an image, and where each corner of
/// the level is on it. Made by Tool's generate-lighting, never by hand. In Halo the
/// image is a bitmap and the rest is part of the level's structure.
/// </summary>
/// <remarks>
/// The image holds half the light, as a screen shows brightness, so drawing a surface
/// is its own colors times the image times two.
/// </remarks>
[Tag("lightmap", 1, IsArt = true)]
public sealed class LightmapTag : Tag
{
    /// <summary>How brightness is stored for a screen.</summary>
    public const float Gamma = 2.2f;

    /// <summary>Turns an amount of light into what is stored: half of it, as a screen shows brightness.</summary>
    public static byte Store(float light) =>
        (byte)Math.Clamp(MathF.Round(MathF.Pow(MathF.Max(light, 0), 1 / Gamma) * 0.5f * 255), 0, 255);

    /// <summary>The other way: the amount of light a stored value stands for.</summary>
    public static float Read(byte stored) => MathF.Pow(stored / 255f * 2, Gamma);

    [TagField("Width of the image.", Unit = "pixels", Min = 0, Max = BitmapTag.MaxSize, IsImported = true)]
    public int Width { get; private set; }

    [TagField("Height of the image.", Unit = "pixels", Min = 0, Max = BitmapTag.MaxSize, IsImported = true)]
    public int Height { get; private set; }

    [TagField("How fine the light is.", Unit = "pixels a meter", Min = 0, Max = 1024, IsImported = true)]
    public float Density { get; private set; }

    [TagField("How many corners the lit level has. A corner of the model is one for each flat face it is part of.", Min = 0, Max = 6_000_000, IsImported = true)]
    public int VertexCount { get; private set; }

    [TagField("How many triangles the light was baked for. If the level's model has a different number, the light is out of date and is not used.", Min = 0, Max = 2_000_000, IsImported = true)]
    public int TriangleCount { get; private set; }

    [TagField("Red, green, blue and alpha for each pixel, from the top left. Then where each corner is on the image, then three whole numbers per triangle, in the model's order.", IsImported = true)]
    public TagData Data { get; private set; } = TagData.Empty;

    private int PixelLength => Width * Height * 4;

    private int IndexStart => PixelLength + VertexCount * LightmapVertex.SizeInBytes;

    /// <summary>Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<byte> Pixels => Data.Bytes[..PixelLength];

    /// <summary>Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<LightmapVertex> Vertices => MemoryMarshal.Cast<byte, LightmapVertex>(Data.Bytes[PixelLength..IndexStart]);

    /// <summary>Three corners of <see cref="Vertices"/> for each triangle. Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<int> Indices => MemoryMarshal.Cast<byte, int>(Data.Bytes[IndexStart..]);

    /// <summary>
    /// True if this was baked for a model as it is now. A level imported again has new
    /// triangles, and its old light would be laid over the wrong ones.
    /// </summary>
    public bool Fits(ModelTag model)
    {
        if (FindDataProblem() is not null || Width == 0 || TriangleCount == 0 || TriangleCount != model.TriangleCount)
        {
            return false;
        }

        foreach (LightmapVertex vertex in Vertices)
        {
            if ((uint)vertex.Vertex >= (uint)model.VertexCount)
            {
                return false;
            }
        }

        return true;
    }

    public override string? FindDataProblem()
    {
        if (Width < 0 || Height < 0 || VertexCount < 0 || TriangleCount < 0
            || Data.Bytes.Length != (long)Width * Height * 4 + (long)VertexCount * LightmapVertex.SizeInBytes + (long)TriangleCount * 3 * sizeof(int))
        {
            return "The data does not match the size of the image and the number of corners and triangles. Run Tool's generate-lighting again.";
        }

        foreach (int index in Indices)
        {
            if ((uint)index >= (uint)VertexCount)
            {
                return "A triangle uses a corner that is not there. Run Tool's generate-lighting again.";
            }
        }

        return null;
    }
}
