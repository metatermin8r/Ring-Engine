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
        [ModelTag.VaultMarker, ModelTag.MountMarker, ModelTag.HoistCrouchMarker, ModelTag.HoistStandMarker];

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
    public static IReadOnlyList<(string Name, Vector3 Position)> PlanCrateMarkers(CrateTag crate, GlobalsTag globals, int room)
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

        if (kinds.Count == 0 || kinds.Count > room)
        {
            return [];
        }

        // A row each way across the top, a meter apart. A big crate gets fewer, further apart, if there is not room for that many.
        int across = Math.Max(1, (int)MathF.Round(size.X / MarkerSpacing));
        int along = Math.Max(1, (int)MathF.Round(size.Z / MarkerSpacing));
        while (across * along * kinds.Count > room)
        {
            (across, along) = across >= along ? (across - 1, along) : (across, along - 1);
        }

        var markers = new List<(string, Vector3)>();
        foreach (string kind in kinds)
        {
            for (int x = 0; x < across; x++)
            {
                for (int z = 0; z < along; z++)
                {
                    // To the millimeter, so that the tag file reads cleanly.
                    markers.Add((kind, new Vector3(
                        MathF.Round(((x + 0.5f) / across - 0.5f) * size.X, 3), height / 2, MathF.Round(((z + 0.5f) / along - 0.5f) * size.Z, 3))));
                }
            }
        }

        return markers;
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

            if (crate.Model.Slot is not { State: TagState.Loaded, Tag: ModelTag model } modelSlot)
            {
                importer._warnings.Add($"{slot.Path} has no model to put markers on.");
                continue;
            }

            if (model.Markers.Any(marker => marker.FromSource && CrateMarkerNames.Contains(marker.Name)))
            {
                importer._warnings.Add($"{modelSlot.Path} has markers of these kinds from its source file, so it was left alone.");
                continue;
            }

            if (!done.Add(modelSlot.Path))
            {
                // Two crates with one model: the first one's shape decided.
                continue;
            }

            TagField field = modelSlot.Definition.Struct.Fields.First(field => field.Name == "markers");
            ITagBlock kept = model.Markers;
            for (int i = model.Markers.Count - 1; i >= 0; i--)
            {
                kept = CrateMarkerNames.Contains(model.Markers[i].Name) ? TagEdits.Remove(kept, i) : kept;
            }

            IReadOnlyList<(string Name, Vector3 Position)> planned = PlanCrateMarkers(crate, globals, field.MaxCount - kept.Count);
            ITagBlock markers = kept;
            foreach ((string name, Vector3 position) in planned)
            {
                TagStruct marker = TagEdits.Set(field.Element!, field.Element!.Create(), "name", name);
                marker = TagEdits.Set(field.Element, marker, "position", position);
                markers = TagEdits.Insert(field, markers, markers.Count, marker);
            }

            if (planned.Count == 0 && kept.Count == model.Markers.Count)
            {
                importer._warnings.Add($"{slot.Path} is not a box of a height for any of these, so it has none.");
                continue;
            }

            if (planned.SequenceEqual(model.Markers.Where(marker => CrateMarkerNames.Contains(marker.Name))
                .Select(marker => (marker.Name, marker.Position))))
            {
                // It has exactly these already.
                continue;
            }

            TagDocument document = importer.OpenOrCreate(modelSlot.Path);
            importer.Save(document, (Tag)modelSlot.Definition.Struct.With(model, field, markers));
        }

        return new ImportResult(importer._written, importer._warnings);
    }
}
