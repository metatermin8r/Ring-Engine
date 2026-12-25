using System.Numerics;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

/// <summary>
/// Works out where the crates in a level can be vaulted, mounted and hoisted onto,
/// and puts the markers that say so on their models. In Halo 2 an artist places
/// these by hand. They still can be here: this only saves doing it for plain boxes.
/// </summary>
public sealed partial class Importer
{
    /// <summary>The names of the markers this makes, and replaces when it is run again.</summary>
    private static readonly string[] CrateMarkerNames =
    [
        ModelTag.VaultMarker, ModelTag.MountMarker, ModelTag.HoistCrouchMarker, ModelTag.HoistStandMarker,
        ModelTag.BunkerMarker, ModelTag.CornerLeftMarker, ModelTag.CornerRightMarker,
    ];

    /// <summary>A crate at least this tall is worth crouching behind, and one shorter than the next can be shot over standing up.</summary>
    private const float LowestBunker = 0.8f;

    /// <summary>A crate at least this tall hides someone standing, so its corners are where to hide.</summary>
    private const float LowestCorner = 1.6f;

    /// <summary>How far in from the end of a side a corner marker goes.</summary>
    private const float InFromCorner = 0.3f;

    /// <summary>A crate lower than this is stepped onto or kicked aside, and needs no marker.</summary>
    private const float LowestCrate = 0.3f;

    /// <summary>A top at least this wide and deep is room to stand on.</summary>
    private const float RoomToStand = 0.6f;

    /// <summary>A crate no deeper than this, the short way across, can be jumped clean over.</summary>
    private const float DeepestVault = 1.2f;

    /// <summary>Markers are put this far apart, so that any line across the crate passes within reach of one.</summary>
    private const float MarkerSpacing = 1;

    /// <summary>
    /// Works out the markers for one crate from its shape, measured from its middle.
    /// Only a box gets any: nothing else has a flat top.
    /// </summary>
    /// <param name="globals">For the two ranges of height that say which kind of hoist a crate is for.</param>
    /// <param name="room">How many markers there is room for. With too little for one of each kind that applies, there are none.</param>
    /// <returns>Each marker's name, where it goes, and how it is turned, as yaw, pitch and roll.</returns>
    public static IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> PlanCrateMarkers(CrateTag crate, GlobalsTag globals, int room)
    {
        Vector3 size = crate.Size;
        float height = size.Y;
        bool canStand = Math.Min(size.X, size.Z) >= RoomToStand;
        var kinds = new List<string>();
        if (crate.Shape == ObjectShape.Box && height >= LowestCrate)
        {
            if (height < globals.HoistCrouch.Max && Math.Min(size.X, size.Z) <= DeepestVault)
            {
                kinds.Add(ModelTag.VaultMarker);
            }

            if (height < globals.HoistCrouch.Max && canStand)
            {
                kinds.Add(ModelTag.MountMarker);
            }

            if (height >= globals.HoistCrouch.Min && height < globals.HoistCrouch.Max && canStand)
            {
                kinds.Add(ModelTag.HoistCrouchMarker);
            }

            if (height >= globals.HoistStand.Min && height < globals.HoistStand.Max && canStand)
            {
                kinds.Add(ModelTag.HoistStandMarker);
            }
        }

        // Places to hide go round its sides, at its foot. They are given room first, and never more than half of it.
        List<(string, Vector3, Vector3)> cover = crate.Shape == ObjectShape.Box ? PlanCoverMarkers(size, room / 2) : [];
        room -= cover.Count;
        if (kinds.Count > room)
        {
            kinds.Clear();
        }

        // A row each way across the top, a meter apart. A big crate gets fewer, further apart, if there is not room for that many.
        int across = Math.Max(1, (int)MathF.Round(size.X / MarkerSpacing));
        int along = Math.Max(1, (int)MathF.Round(size.Z / MarkerSpacing));
        while (across * along * kinds.Count > room)
        {
            (across, along) = across >= along ? (across - 1, along) : (across, along - 1);
        }

        var markers = new List<(string, Vector3, Vector3)>();
        foreach (string kind in kinds)
        {
            for (int x = 0; x < across; x++)
            {
                for (int z = 0; z < along; z++)
                {
                    // To the millimeter, so that the tag file reads cleanly.
                    markers.Add((kind, new Vector3(
                        MathF.Round(((x + 0.5f) / across - 0.5f) * size.X, 3), height / 2, MathF.Round(((z + 0.5f) / along - 0.5f) * size.Z, 3)), Vector3.Zero));
                }
            }
        }

        markers.AddRange(cover);
        return markers;
    }

    /// <summary>
    /// Works out where someone can hide behind a box: crouched anywhere along a side of
    /// one low enough to shoot over, or standing at the corners of one tall enough to
    /// hide them. Each marker is at the foot of a side, turned so that its +Z points out.
    /// </summary>
    /// <param name="room">The most markers to make. A long side gets them further apart to fit.</param>
    private static List<(string Name, Vector3 Position, Vector3 Rotation)> PlanCoverMarkers(Vector3 size, int room)
    {
        var markers = new List<(string, Vector3, Vector3)>();
        bool isBunker = size.Y >= LowestBunker && size.Y < LowestCorner;
        if (size.Y < LowestBunker)
        {
            // Too low to hide behind as it lies. Stood up on its long edge it may not be: then its top and its
            // underside are marked, which only count once it has been knocked up onto that edge and they face sideways.
            bool isLongX = size.X >= size.Z;
            (float length, float tall) = isLongX ? (size.X, size.Z) : (size.Z, size.X);
            int count = Math.Clamp((int)MathF.Round(length / MarkerSpacing), 1, Math.Max(room / 2, 1));
            for (int i = 0; i < count && tall >= LowestBunker && room >= 2; i++)
            {
                float along = MathF.Round(((i + 0.5f) / count - 0.5f) * length, 3);
                Vector3 place = isLongX ? new Vector3(along, 0, 0) : new Vector3(0, 0, along);
                markers.Add((ModelTag.BunkerMarker, place + new Vector3(0, size.Y / 2, 0), new Vector3(0, -90, 0)));
                markers.Add((ModelTag.BunkerMarker, place - new Vector3(0, size.Y / 2, 0), new Vector3(0, 90, 0)));
            }

            return markers;
        }

        for (float spacing = MarkerSpacing; markers.Count == 0 || markers.Count > room; spacing *= 2)
        {
            markers.Clear();
            for (int side = 0; side < 4; side++)
            {
                // The four sides in turn: +X, +Z, -X, -Z. Out is the way the side faces, and along runs to the left of someone facing the crate there.
                bool isAlongZ = side % 2 == 0;
                float sign = side < 2 ? 1 : -1;
                Vector3 outward = isAlongZ ? new Vector3(sign, 0, 0) : new Vector3(0, 0, sign);
                var left = new Vector3(-outward.Z, 0, outward.X);
                (float length, float depth) = isAlongZ ? (size.Z, size.X) : (size.X, size.Z);
                var turn = new Vector3(MathF.Round(MathF.Atan2(outward.X, outward.Z) * (180 / MathF.PI)), 0, 0);
                Vector3 foot = outward * (depth / 2) - new Vector3(0, size.Y / 2, 0);
                if (isBunker)
                {
                    int count = Math.Max(1, (int)MathF.Round(length / spacing));
                    for (int i = 0; i < count; i++)
                    {
                        markers.Add((ModelTag.BunkerMarker, Tidy(foot + left * (((i + 0.5f) / count - 0.5f) * length)), turn));
                    }
                }
                else if (length >= 2 * InFromCorner)
                {
                    // At each end of the side. Whoever hides at the left end has the open ground to their left.
                    markers.Add((ModelTag.CornerLeftMarker, Tidy(foot + left * (length / 2 - InFromCorner)), turn));
                    markers.Add((ModelTag.CornerRightMarker, Tidy(foot - left * (length / 2 - InFromCorner)), turn));
                }
            }

            if (!isBunker || spacing > 64)
            {
                break;
            }
        }

        return markers.Count > room ? [] : markers;

        static Vector3 Tidy(Vector3 place) => new(MathF.Round(place.X, 3), MathF.Round(place.Y, 3), MathF.Round(place.Z, 3));
    }

    /// <summary>
    /// Puts markers on the model of every kind of crate in a level, and saves the models
    /// that changed. Markers of these kinds that were made before, or placed by hand in
    /// an editor, are replaced. A model whose source file has such markers is left alone.
    /// </summary>
    /// <param name="levelName">The level, without its type, such as <c>levels/demo</c>.</param>
    /// <exception cref="ImportException">It could not be done.</exception>
    public static ImportResult GenerateCrateMarkers(TagLibrary library, string levelName)
    {
        var importer = new Importer(library, fresh: false);
        if (importer._workspace.Open(levelName + ".scenario", out string? error) is not TagDocument level)
        {
            throw new ImportException(error!);
        }

        var scenario = (ScenarioTag)level.Slot.Tag;
        GlobalsTag globals = scenario.Globals.Tag ?? new GlobalsTag();
        var done = new HashSet<string>();
        foreach (CratePaletteEntry entry in scenario.CratePalette)
        {
            if (entry.Crate.Tag is not CrateTag crate || entry.Crate.Slot is not TagSlot slot || !done.Add(slot.Path))
            {
                continue;
            }

            importer.MarkCrate(slot, crate, globals, done);
        }

        return new ImportResult(importer._written, importer._warnings);
    }

    /// <summary>
    /// Puts markers on the model of one kind of crate, and saves the model if that
    /// changed it: what <see cref="GenerateCrateMarkers"/> does for every crate in a
    /// level, for an editor that has a crate open and no level.
    /// </summary>
    /// <param name="cratePath">The crate, such as <c>objects/crate/crate.crate</c>.</param>
    /// <param name="globals">Where the heights that can be climbed come from. With none, the usual ones.</param>
    /// <exception cref="ImportException">It could not be done.</exception>
    public static ImportResult GenerateCrateMarkersFor(TagLibrary library, string cratePath, GlobalsTag? globals = null)
    {
        var importer = new Importer(library, fresh: false);
        if (library.Load(cratePath) is not { State: TagState.Loaded, Tag: CrateTag crate } slot)
        {
            throw new ImportException($"{cratePath} is not a crate that can be read.");
        }

        importer.MarkCrate(slot, crate, globals ?? new GlobalsTag(), [slot.Path]);
        return new ImportResult(importer._written, importer._warnings);
    }

    /// <summary>Puts markers on one kind of crate's model, and saves the model if that changed it.</summary>
    /// <param name="done">The crates and models dealt with so far, so that a model two crates share is done once.</param>
    private void MarkCrate(TagSlot slot, CrateTag crate, GlobalsTag globals, HashSet<string> done)
    {
        if (crate.Model.Slot is not { State: TagState.Loaded, Tag: ModelTag model } modelSlot)
        {
            _warnings.Add($"{slot.Path} has no model to put markers on.");
            return;
        }

        if (model.Markers.Any(marker => marker.FromSource && CrateMarkerNames.Contains(marker.Name)))
        {
            _warnings.Add($"{modelSlot.Path} has markers of these kinds from its source file, so it was left alone.");
            return;
        }

        if (!done.Add(modelSlot.Path))
        {
            // Two crates with one model: the first one's shape decided.
            return;
        }

        TagField field = modelSlot.Definition.Struct.Fields.First(field => field.Name == "markers");
        ITagBlock kept = model.Markers;
        for (int i = model.Markers.Count - 1; i >= 0; i--)
        {
            kept = CrateMarkerNames.Contains(model.Markers[i].Name) ? TagEdits.Remove(kept, i) : kept;
        }

        IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> planned = PlanCrateMarkers(crate, globals, field.MaxCount - kept.Count);
        ITagBlock markers = kept;
        foreach ((string name, Vector3 position, Vector3 rotation) in planned)
        {
            TagStruct marker = Set(field.Element!, field.Element!.Create(), ("name", name), ("position", position), ("rotation", rotation));
            markers = TagEdits.Insert(field, markers, markers.Count, marker);
        }

        if (planned.Count == 0 && kept.Count == model.Markers.Count)
        {
            _warnings.Add($"{slot.Path} is not a box of a height for any of these, so it has none.");
            return;
        }

        if (planned.SequenceEqual(model.Markers.Where(marker => CrateMarkerNames.Contains(marker.Name))
            .Select(marker => (marker.Name, marker.Position, marker.Rotation))))
        {
            // It has exactly these already.
            return;
        }

        TagDocument document = OpenOrCreate(modelSlot.Path);
        Save(document, (Tag)modelSlot.Definition.Struct.With(model, field, markers));
    }
}
