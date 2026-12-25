using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>
    /// Bakes the light on a level's walls and floors, from the level's sky, and writes it
    /// beside them. Halo's Tool does this with its lightmaps verb, after a level is imported.
    /// </summary>
    /// <param name="levelName">The level, without its type, such as <c>levels/room/room</c>.</param>
    /// <param name="summary">What was made, in a sentence.</param>
    /// <exception cref="ImportException">It could not be done.</exception>
    public static ImportResult GenerateLighting(TagLibrary library, string levelName, LightmapQuality quality, out string summary)
    {
        var importer = new Importer(library, fresh: false);
        if (importer._workspace.Open(levelName + ".scenario", out string? error) is not TagDocument level)
        {
            throw new ImportException(error!);
        }

        summary = importer.WriteLighting((ScenarioTag)level.Slot.Tag, quality);
        return new ImportResult([.. importer._written.Distinct()], importer._warnings);
    }

    private string WriteLighting(ScenarioTag scenario, LightmapQuality quality)
    {
        if (scenario.Structure is not { Slot: { State: TagState.Loaded } slot, Tag: StructureTag structure })
        {
            throw new ImportException("The level has no walls or floors to light. Bring some in with import-level first.");
        }

        if (structure.Model is not { Slot.State: TagState.Loaded, Tag: ModelTag model })
        {
            throw new ImportException($"{slot.Path} has no model. Import the level again.");
        }

        SkyTag? sky = scenario.Sky is { Slot.State: TagState.Loaded, Tag: SkyTag found } ? found : null;
        if (sky is null)
        {
            Warn(scenario.Sky.IsNone
                ? "The level has no sky, so a plain daylight was used. Give it one in Lifeworker to choose its sun."
                : $"The level's sky, {scenario.Sky.Slot?.Path}, could not be read, so a plain daylight was used.");
        }
        else if (sky.Lights.Count == 0)
        {
            Warn("The level's sky has no lights in it, so only its ambient light was used.");
        }

        BakedLightmap baked = LightmapBaker.Bake(model, sky, quality, FindBlockers(scenario));

        // It goes beside the walls it lights, as their model does.
        TagDocument light = OpenOrCreate(Path.ChangeExtension(slot.Path, "lightmap"));
        byte[] data = [.. baked.Pixels, .. baked.Directions, .. MemoryMarshal.AsBytes<LightmapVertex>(baked.Vertices), .. MemoryMarshal.AsBytes<int>(baked.Indices)];
        Save(light, (Tag)Set(light.Slot.Definition.Struct, light.Slot.Tag,
            ("width", baked.Width),
            ("height", baked.Height),
            ("pages", baked.Pages),
            ("density", baked.Density),
            ("vertex_count", baked.Vertices.Length),
            ("triangle_count", baked.Indices.Length / 3),
            ("data", new TagData(data))));

        if (structure.Lightmap.Slot != light.Slot)
        {
            TagDocument document = OpenOrCreate(slot.Path);
            TagField field = document.Slot.Definition.Struct.Fields.First(field => field.Name == "lightmap");
            Save(document, (Tag)document.Slot.Definition.Struct.With(document.Slot.Tag, field, field.MakeReference(light.Slot)));
        }

        string images = baked.Pages == 1 ? "an image" : $"{baked.Pages} images";
        return $"Lit {baked.FaceCount:N0} faces on {images} {baked.Width} by {baked.Height} pixels, at {baked.Density:0.##} pixels a meter.";
    }

    /// <summary>
    /// The triangles of a level's scenery, where it is placed. Scenery never moves, so it casts shadows
    /// in the bake, as it does in Halo. Crates, machines and everything else that can move do not.
    /// </summary>
    private static Vector3[] FindBlockers(ScenarioTag scenario)
    {
        var corners = new List<Vector3>();
        foreach (SceneryPlacement placement in scenario.Scenery)
        {
            if ((uint)placement.Palette >= (uint)scenario.SceneryPalette.Count
                || scenario.SceneryPalette[placement.Palette].Scenery is not { Slot.State: TagState.Loaded, Tag: SceneryTag scenery }
                || (scenery.Flags & SceneryFlags.NoShadow) != 0)
            {
                continue;
            }

            Matrix4x4 place = Matrix4x4.CreateFromQuaternion(Angles.ToQuaternion(placement.Rotation)) * Matrix4x4.CreateTranslation(placement.Position);
            if (scenery.Model is { Slot.State: TagState.Loaded, Tag: ModelTag shape } && shape.FindDataProblem() is null && !shape.HasSkeleton)
            {
                ReadOnlySpan<ModelVertex> vertices = shape.Vertices;
                foreach (int index in shape.Indices)
                {
                    corners.Add(Vector3.Transform(vertices[index].Position, place));
                }

                continue;
            }

            // With no model it is drawn as a plain shape, and a box of its size is near enough for a shadow.
            Vector3 half = scenery.Size * 0.5f;
            ReadOnlySpan<int> faces = [0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3];
            foreach (int corner in faces)
            {
                var offset = new Vector3((corner & 1) == 0 ? -half.X : half.X, (corner & 2) == 0 ? -half.Y : half.Y, (corner & 4) == 0 ? -half.Z : half.Z);
                corners.Add(Vector3.Transform(offset, place));
            }
        }

        return [.. corners];
    }
}
