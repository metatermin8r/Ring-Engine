using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Core.Objects;

namespace Engine.Core.Tags;

/// <summary>One triangle of a level's collision: three of its corners, and which of the model's materials it had.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct StructureTriangle(int A, int B, int C, int Material)
{
    public const int SizeInBytes = 16;
}

/// <summary>
/// A level's walls and floors: the part that never moves. Made by Tool from a glTF
/// file that a level editor exported, never by hand. Halo calls this a
/// scenario_structure_bsp. Ours is plain triangles, so it takes its name from the
/// verb that makes one.
/// </summary>
/// <remarks>
/// What it looks like is an ordinary model. What it collides as is kept apart, here,
/// because the two will come to differ: a face can be drawn and not collide, or the
/// other way round.
/// </remarks>
[Tag("structure", 1)]
public sealed class StructureTag : Tag
{
    /// <summary>The most triangles a level's collision can have.</summary>
    public const int MaxTriangles = 1_000_000;

    private const int VertexSize = 12;

    // Made the first time it is needed, and again if the model's tag has been read again since:
    // which pieces break comes from the model's materials.
    private readonly Lock _gridLock = new();
    private StructureGrid? _grid;
    private Tag? _gridModel;
    private bool _hasGrid;

    [TagField("The file it was imported from.", IsImported = true)]
    public string Source { get; private set; } = "";

    [TagField("What it looks like. Made by the same import.", IsImported = true)]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("How many separate pieces it has. Each mesh in the file is one, as each brush is in a level editor.", IsImported = true)]
    public int PieceCount { get; private set; }

    [TagField("How many triangles it collides as.", Min = 0, Max = MaxTriangles, IsImported = true)]
    public int TriangleCount { get; private set; }

    [TagField("The box around all of it.", Unit = "m", IsImported = true)]
    public Vector3 Size { get; private set; }

    [TagField("Its corners, then its triangles, each with which of the model's materials it had, then where each piece begins.", IsImported = true)]
    public TagData Collision { get; private set; } = TagData.Empty;

    [TagField("The level's baked light. Made by Tool's generate-lighting. With none, the level is lit like anything else.", IsImported = true)]
    public TagReference<LightmapTag> Lightmap { get; private set; }

    /// <summary>The baked light, if there is any and it was baked for the model as it is now.</summary>
    public LightmapTag? FindLightmap(ModelTag model) =>
        Lightmap is { Slot.State: TagState.Loaded, Tag: LightmapTag light } && light.Fits(model) ? light : null;

    /// <summary>How many corners the triangles share between them.</summary>
    public int VertexCount => Math.Max(Collision.Bytes.Length - TriangleCount * StructureTriangle.SizeInBytes - PieceCount * sizeof(int), 0) / VertexSize;

    /// <summary>Where each corner is. Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<Vector3> Vertices => MemoryMarshal.Cast<byte, Vector3>(Collision.Bytes.Slice(0, VertexCount * VertexSize));

    /// <summary>The triangles, piece after piece. Their corners go round counter-clockwise seen from the side that collides.</summary>
    public ReadOnlySpan<StructureTriangle> Triangles =>
        MemoryMarshal.Cast<byte, StructureTriangle>(Collision.Bytes.Slice(VertexCount * VertexSize, TriangleCount * StructureTriangle.SizeInBytes));

    /// <summary>The first triangle of each piece. A piece runs up to where the next begins.</summary>
    public ReadOnlySpan<int> PieceStarts =>
        MemoryMarshal.Cast<byte, int>(Collision.Bytes.Slice(VertexCount * VertexSize + TriangleCount * StructureTriangle.SizeInBytes, PieceCount * sizeof(int)));

    /// <summary>The triangles sorted for quick tests against lines, or null if there are none or they are damaged. Made the first time it is needed.</summary>
    public StructureGrid? Grid
    {
        get
        {
            lock (_gridLock)
            {
                Tag? model = Model.Slot?.Tag;
                if (!_hasGrid || !ReferenceEquals(model, _gridModel))
                {
                    (_grid, _gridModel, _hasGrid) = (StructureGrid.Make(this), model, true);
                }

                return _grid;
            }
        }
    }

    public override string? FindDataProblem()
    {
        int rest = Collision.Bytes.Length - TriangleCount * StructureTriangle.SizeInBytes - PieceCount * sizeof(int);
        if (TriangleCount < 0 || PieceCount < 0 || rest < 0 || rest % VertexSize != 0)
        {
            return "The collision does not match the number of triangles and pieces. Import the level again.";
        }

        int vertices = VertexCount;
        foreach (StructureTriangle triangle in Triangles)
        {
            if ((uint)triangle.A >= (uint)vertices || (uint)triangle.B >= (uint)vertices || (uint)triangle.C >= (uint)vertices)
            {
                return "A triangle of the collision uses a corner that is not there. Import the level again.";
            }
        }

        int last = 0;
        foreach (int start in PieceStarts)
        {
            if (start < last || start > TriangleCount)
            {
                return "The pieces of the collision are out of order. Import the level again.";
            }

            last = start;
        }

        return null;
    }
}
