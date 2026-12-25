using System.Numerics;
using System.Runtime.InteropServices;

namespace Engine.Core.Tags;

/// <summary>Where one corner of the lit level is on its lightmap, on which of its images, and which of the model's corners it is.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct LightmapVertex(int Vertex, int Page, Vector2 Coordinate)
{
    public const int SizeInBytes = 16;
}

/// <summary>
/// The baked light on a level's walls and floors: one image or more, and where each
/// corner of the level is on them. Made by Tool's generate-lighting, never by hand. In
/// Halo the images are a bitmap's pages and the rest is part of the level's structure.
/// </summary>
/// <remarks>
/// <para>An image holds half the light, as a screen shows brightness, so drawing a surface
/// is its own colors times the image times two.</para>
/// <para>Beside each image is another of the same size that says which way the light at
/// each pixel came from, so that what moves can be lit from the right side. Halo keeps
/// that at each corner of the level. Ours is at each pixel, because our levels have
/// floors made of a few big triangles.</para>
/// </remarks>
[Tag("lightmap", 2, IsArt = true)]
public sealed class LightmapTag : Tag
{
    /// <summary>How brightness is stored for a screen.</summary>
    public const float Gamma = 2.2f;

    /// <summary>The most images one level's light can be spread over.</summary>
    public const int MaxPages = 4;

    /// <summary>Turns an amount of light into what is stored: half of it, as a screen shows brightness.</summary>
    public static byte Store(float light) =>
        (byte)Math.Clamp(MathF.Round(MathF.Pow(MathF.Max(light, 0), 1 / Gamma) * 0.5f * 255), 0, 255);

    /// <summary>The other way: the amount of light a stored value stands for.</summary>
    public static float Read(byte stored) => MathF.Pow(stored / 255f * 2, Gamma);

    /// <summary>Turns the way light came from, and how much of the light came that way, into what is stored.</summary>
    /// <param name="incident">A line toward the light, as long as the share of the light that came along it: 0 to 1.</param>
    public static (byte X, byte Y, byte Z, byte Share) StoreDirection(Vector3 incident)
    {
        float share = incident.Length();
        if (share < 1e-4f)
        {
            return (128, 128, 128, 0);
        }

        Vector3 toward = incident / share;
        return (ToByte(toward.X), ToByte(toward.Y), ToByte(toward.Z), (byte)Math.Clamp(MathF.Round(share * 255), 0, 255));

        static byte ToByte(float part) => (byte)Math.Clamp(MathF.Round(part * 127) + 128, 1, 255);
    }

    /// <summary>The other way: a line toward the light, as long as the share of the light that came along it.</summary>
    public static Vector3 ReadDirection(byte x, byte y, byte z, byte share) =>
        share == 0 ? Vector3.Zero : new Vector3(x - 128, y - 128, z - 128) * (share / (255f * 127f));

    [TagField("Width of each image.", Unit = "pixels", Min = 0, Max = BitmapTag.MaxSize, IsImported = true)]
    public int Width { get; private set; }

    [TagField("Height of each image.", Unit = "pixels", Min = 0, Max = BitmapTag.MaxSize, IsImported = true)]
    public int Height { get; private set; }

    [TagField("How many images the light is spread over. A big level needs more than one.", Min = 0, Max = MaxPages, IsImported = true)]
    public int Pages { get; private set; }

    [TagField("How fine the light is, where a material does not ask for less.", Unit = "pixels a meter", Min = 0, Max = 1024, IsImported = true)]
    public float Density { get; private set; }

    [TagField("How many corners the lit level has. A corner of the model is one for each flat face it is part of.", Min = 0, Max = 6_000_000, IsImported = true)]
    public int VertexCount { get; private set; }

    [TagField("How many triangles the light was baked for. If the level's model has a different number, the light is out of date and is not used.", Min = 0, Max = 2_000_000, IsImported = true)]
    public int TriangleCount { get; private set; }

    [TagField("Red, green, blue and alpha for each pixel of each image, from the top left. Then, for each pixel again, which way its light came from. Then where each corner is on its image, then three whole numbers per triangle, in the model's order.", IsImported = true)]
    public TagData Data { get; private set; } = TagData.Empty;

    /// <summary>The bytes of one image.</summary>
    private int PageLength => Width * Height * 4;

    private int PixelLength => PageLength * Pages;

    private int VertexStart => PixelLength * 2;

    private int IndexStart => VertexStart + VertexCount * LightmapVertex.SizeInBytes;

    /// <summary>The light on one image. Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<byte> GetPixels(int page) => Data.Bytes.Slice(PageLength * page, PageLength);

    /// <summary>
    /// Which way the light at each pixel of one image came from: see <see cref="ReadDirection"/>.
    /// Only valid when <see cref="FindDataProblem"/> returns null.
    /// </summary>
    public ReadOnlySpan<byte> GetDirections(int page) => Data.Bytes.Slice(PixelLength + PageLength * page, PageLength);

    /// <summary>Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<LightmapVertex> Vertices => MemoryMarshal.Cast<byte, LightmapVertex>(Data.Bytes[VertexStart..IndexStart]);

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
            if ((uint)vertex.Vertex >= (uint)model.VertexCount || (uint)vertex.Page >= (uint)Pages)
            {
                return false;
            }
        }

        return true;
    }

    public override string? FindDataProblem()
    {
        if (Width < 0 || Height < 0 || Pages < 0 || Pages > MaxPages || VertexCount < 0 || TriangleCount < 0
            || Data.Bytes.Length != (long)Width * Height * 4 * Pages * 2 + (long)VertexCount * LightmapVertex.SizeInBytes + (long)TriangleCount * 3 * sizeof(int))
        {
            return "The data does not match the size of the images and the number of corners and triangles. Run Tool's generate-lighting again.";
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
