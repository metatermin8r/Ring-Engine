using Engine.Core.Navigation;

namespace Engine.Core.Tags;

/// <summary>
/// Where characters can walk in one level, worked out from its scenery. Made by
/// Builder or Tool, never by hand.
/// </summary>
[Tag("navmesh", 1)]
public sealed class NavmeshTag : Tag
{
    private readonly Lazy<Navmesh?> _mesh;

    public NavmeshTag() => _mesh = new Lazy<Navmesh?>(() => Navmesh.Read(Data.Bytes));

    [TagField("Identifies the scenery, jumps and bipeds it was made for, to notice when they change.", IsImported = true)]
    public string BakedFrom { get; private set; } = "";

    [TagField("Anyone up to this tall fits everywhere in it.", Unit = "m", IsImported = true)]
    public float Height { get; private set; }

    [TagField("Anyone up to twice this wide fits everywhere in it.", Unit = "m", IsImported = true)]
    public float Radius { get; private set; }

    [TagField("How many flat pieces it is made of.", IsImported = true)]
    public int PolygonCount { get; private set; }

    [TagField("The pieces, and how they join up.", IsImported = true)]
    public TagData Data { get; private set; } = TagData.Empty;

    /// <summary>The mesh, ready to use, or null if there is none or it is damaged. Read the first time it is needed.</summary>
    public Navmesh? Mesh => _mesh.Value;

    public override string? FindDataProblem() =>
        Data.Bytes.Length > 0 && Mesh is null ? "The navmesh is damaged. Generate pathfinding again." : null;
}
