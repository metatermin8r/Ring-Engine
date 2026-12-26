using System.Numerics;
using System.Runtime.InteropServices;

namespace Engine.Core.Tags;

/// <summary>One corner of a triangle, exactly as it is stored and sent to the graphics card.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct ModelVertex(Vector3 Position, Vector3 Normal, Vector2 TextureCoordinate)
{
    public const int SizeInBytes = 32;
}

/// <summary>Which bones move one corner, and how much each. The weights add up to 255.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct ModelSkin(
    byte Bone0, byte Bone1, byte Bone2, byte Bone3, byte Weight0, byte Weight1, byte Weight2, byte Weight3)
{
    public const int SizeInBytes = 8;
}

/// <summary>Where a bone is compared with its parent: moved, turned and scaled.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct NodePose(Vector3 Translation, Quaternion Rotation, Vector3 Scale)
{
    public const int SizeInBytes = 40;

    public static NodePose Identity => new(Vector3.Zero, Quaternion.Identity, Vector3.One);

    public Matrix4x4 ToMatrix() =>
        Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateFromQuaternion(Rotation) * Matrix4x4.CreateTranslation(Translation);

    /// <summary>A pose part of the way from one to another.</summary>
    /// <param name="share">0 for all of the first, 1 for all of the second.</param>
    public static NodePose Blend(in NodePose from, in NodePose to, float share) => new(
        Vector3.Lerp(from.Translation, to.Translation, share),
        Quaternion.Slerp(from.Rotation, to.Rotation, share),
        Vector3.Lerp(from.Scale, to.Scale, share));
}

/// <summary>What is stored for each bone of a model besides its name.</summary>
/// <param name="Rest">Where it is when nothing is moving it.</param>
/// <param name="InverseBind">Takes a corner from where the model was made to where it is compared with this bone.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct ModelNodeData(NodePose Rest, Matrix4x4 InverseBind)
{
    public const int SizeInBytes = NodePose.SizeInBytes + 64;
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

    [TagField("The bones, each after its parent. A model with none is rigid.", MaxCount = MaxNodes, IsImported = true)]
    public TagBlock<ModelNode> Nodes { get; private set; } = TagBlock<ModelNode>.Empty;

    [TagField("Turns it to face the other way when it is imported. Most programs make characters facing +Z, and here forward is -Z.")]
    public bool TurnAround { get; private set; }

    [TagField("Named places on it, such as the hand that holds a weapon. Importing again keeps the ones here, and adds any new ones.", MaxCount = MaxMarkers)]
    public TagBlock<ModelMarker> Markers { get; private set; } = TagBlock<ModelMarker>.Empty;

    /// <summary>The most markers a model can have.</summary>
    public const int MaxMarkers = 32;

    /// <summary>The marker on a character that a weapon is held at, unless its animation graph names another. The name is Halo's.</summary>
    public const string HandMarker = "right hand";

    /// <summary>The marker on a weapon that goes in the hand, unless the holder's animation graph names another.</summary>
    public const string GripMarker = "grip";

    /// <summary>The marker on a weapon that goes where it is stowed. With none, its origin goes there.</summary>
    public const string StowMarker = "stow";

    /// <summary>The marker on a crate that says someone on foot can jump over it there. The name is Halo 2's.</summary>
    public const string VaultMarker = "hint_vault_crouch";

    /// <summary>The marker on a crate that says someone on foot can jump onto it there. Halo 2's name, as the next two are.</summary>
    public const string MountMarker = "hint_mount_crouch";

    /// <summary>The marker on a crate too tall to jump onto that says someone can pull themselves up it there: for a crate of middling height.</summary>
    public const string HoistCrouchMarker = "hint_hoist_crouch";

    /// <summary>The same, for a tall crate.</summary>
    public const string HoistStandMarker = "hint_hoist_stand";

    /// <summary>
    /// The marker on the side of a crate that says someone can crouch there to hide behind it. Halo 2's name, as the
    /// next two are. A cover marker's +Z points out of the crate, to where they stand.
    /// </summary>
    public const string BunkerMarker = "hint_bunker";

    /// <summary>The marker by a corner of a tall crate that says someone can stand there to hide: with open ground to their left as they face the crate.</summary>
    public const string CornerLeftMarker = "hint_corner_left";

    /// <summary>The same, with open ground to their right.</summary>
    public const string CornerRightMarker = "hint_corner_right";

    /// <summary>
    /// What the name of a marker under a machine's foot starts with, where the foot meets the ground. When the machine
    /// kneels, each of these stays at the height it had and the two bones above its bone bend. The name is ours.
    /// </summary>
    public const string FootMarker = "foot";

    /// <summary>The marker with a name, or -1.</summary>
    public int FindMarker(string name)
    {
        for (int i = 0; i < Markers.Count; i++)
        {
            if (Markers[i].Name == name)
            {
                return i;
            }
        }

        return -1;
    }

    [TagField("The vertices, then three whole numbers per triangle. With bones: then what moves each vertex, then each bone.", IsImported = true)]
    public TagData Geometry { get; private set; } = TagData.Empty;

    /// <summary>The most bones a model can have, which is as many as the graphics card is given at once.</summary>
    public const int MaxNodes = 72;

    public bool HasSkeleton => Nodes.Count > 0;

    private int IndexStart => VertexCount * ModelVertex.SizeInBytes;

    private int SkinStart => IndexStart + TriangleCount * 3 * sizeof(int);

    private int NodeStart => SkinStart + VertexCount * ModelSkin.SizeInBytes;

    /// <summary>Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<ModelVertex> Vertices => MemoryMarshal.Cast<byte, ModelVertex>(Geometry.Bytes[..IndexStart]);

    /// <summary>Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<int> Indices => MemoryMarshal.Cast<byte, int>(Geometry.Bytes[IndexStart..SkinStart]);

    /// <summary>What moves each vertex. Only for a model with bones, and only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<ModelSkin> Skin => MemoryMarshal.Cast<byte, ModelSkin>(Geometry.Bytes[SkinStart..NodeStart]);

    /// <summary>The rest of each bone. Only for a model with bones, and only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<ModelNodeData> NodeData => MemoryMarshal.Cast<byte, ModelNodeData>(Geometry.Bytes[NodeStart..]);

    public override string? FindDataProblem()
    {
        long plain = (long)VertexCount * ModelVertex.SizeInBytes + (long)TriangleCount * 3 * sizeof(int);
        long bones = HasSkeleton ? (long)VertexCount * ModelSkin.SizeInBytes + (long)Nodes.Count * ModelNodeData.SizeInBytes : 0;
        if (VertexCount < 0 || TriangleCount < 0 || Geometry.Bytes.Length != plain + bones)
        {
            return "The geometry does not match the number of vertices, triangles and bones.";
        }

        for (int i = 0; i < Nodes.Count; i++)
        {
            if (Nodes[i].Parent >= i)
            {
                return "A bone comes before its parent.";
            }
        }

        if (HasSkeleton)
        {
            foreach (ModelSkin skin in Skin)
            {
                if (Math.Max(Math.Max(skin.Bone0, skin.Bone1), Math.Max(skin.Bone2, skin.Bone3)) >= Nodes.Count)
                {
                    return "A vertex is moved by a bone that does not exist.";
                }
            }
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

public sealed class ModelNode : TagStruct
{
    [TagField("The bone's name in the source file. Clips find their bones by name.", IsImported = true)]
    public string Name { get; private set; } = "";

    [TagField("The bone it hangs from, or -1 if it hangs from nothing.", IndexOf = nameof(ModelTag.Nodes), IsImported = true)]
    public int Parent { get; private set; } = -1;
}

/// <summary>
/// A named place on a model. Something attached there is lined up with it: moved to
/// where it is, and turned the way it is turned. In a source file it is a node whose
/// name starts with #, as in Halo.
/// </summary>
/// <remarks>
/// A marker belongs to whoever moved it last. One that came from the source file follows
/// that file. One lined up by hand in an editor is kept when the file is imported again.
/// </remarks>
public sealed class ModelMarker : TagStruct
{
    [TagField("Its name, such as right hand or grip.")]
    public string Name { get; private set; } = "";

    [TagField("The bone it moves with, or -1 for the model itself.", IndexOf = nameof(ModelTag.Nodes))]
    public int Node { get; private set; } = -1;

    [TagField("Where it is, measured from that bone.", Unit = "m")]
    public Vector3 Position { get; private set; }

    [TagField("How it is turned compared with that bone: yaw, pitch and roll.", Unit = "°")]
    public Vector3 Rotation { get; private set; }

    [TagField("On while it is where the source file has it, so that importing again moves it. Turn it off to keep it where you put it.")]
    public bool FromSource { get; private set; }
}

/// <summary>How fine the baked light on a surface is. Halo's shaders have the same choice of four.</summary>
public enum LightmapDetail
{
    /// <summary>As fine as the bake goes. What a material gets if it does not say.</summary>
    High,

    /// <summary>Half as fine.</summary>
    Medium,

    /// <summary>A quarter as fine.</summary>
    Low,

    /// <summary>An eighth as fine: for what is far off, or never looked at.</summary>
    Lowest,
}

public sealed class ModelMaterial : TagStruct
{
    [TagField("The material's name in the source file.", IsImported = true)]
    public string Name { get; private set; } = "";

    [TagField("Tints the bitmap, or is used alone if there is none.")]
    public TagColor Color { get; private set; } = new(1, 1, 1);

    [TagField("The image on the surface.")]
    public TagReference<BitmapTag> Bitmap { get; private set; }

    [TagField("An image of what glows on the surface, such as lamps and screens. It is added after the light is worked out, so it shows in the dark.")]
    public TagReference<BitmapTag> Emission { get; private set; }

    [TagField("Tints the emission image, or with no image makes the whole surface glow this color. Black for no glow.")]
    public TagColor EmissionColor { get; private set; } = new(0, 0, 0);

    [TagField("In a level's walls: a piece covered in this breaks when it is hit hard enough, as Halo's glass does, and is gone until the level starts again. Each mesh of the level is one piece.")]
    public bool Breakable { get; private set; }

    [TagField("In a level's walls: characters can see through this, though it stops them and their shots.")]
    public bool SeeThrough { get; private set; }

    [TagField("In a level's walls and floors: what the surface is made of, which picks the footsteps on it, the mark a shot leaves and what a melee sounds like. Halo's shaders have the same field. Importing guesses it from the material's name the first time.")]
    public MaterialType MaterialType { get; private set; } = MaterialType.Stone;

    [TagField("How solid a breakable piece looks, where 1 hides what is behind it. It is drawn in the material's color alone.", Min = 0, Max = 1)]
    public float Opacity { get; private set; } = 1;

    [TagField("In a level's walls: how much light the surface gives off when the level's light is baked, in its emission color. 0 for a glow that lights nothing. Halo's shaders have the same field.", Min = 0, Max = 1000)]
    public float EmittedLightPower { get; private set; }

    [TagField("In a level's walls: how fine the baked light on the surface is. Lower it where nobody looks closely, to leave room for where they do. Halo's shaders have the same field.")]
    public LightmapDetail LightmapDetail { get; private set; } = LightmapDetail.High;

    /// <summary>True if the surface glows at all.</summary>
    public bool Glows => EmissionColor.Red > 0 || EmissionColor.Green > 0 || EmissionColor.Blue > 0;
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
