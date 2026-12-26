using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using SharpGLTF.Schema2;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>Corners closer together than this are one corner. A tenth of a millimeter.</summary>
    private const float WeldDistance = 0.0001f;

    /// <summary>
    /// Imports a level's walls and floors from a glTF file that a level editor exported,
    /// as Halo's Tool does with its structure verb. It makes a <c>structure</c> tag, the
    /// model that is drawn, and the scenario if there is none.
    /// </summary>
    /// <param name="tagName">The structure to write, without its type, such as <c>levels/yard/yard</c>.</param>
    /// <param name="level">The scenario to give it to, or null for the one of the same name.</param>
    /// <inheritdoc cref="ImportModel"/>
    public static ImportResult ImportLevel(
        TagLibrary library, string file, string tagName, string sourceName, string? level = null, bool fresh = false)
    {
        var importer = new Importer(library, fresh);
        importer.WriteLevel(file, tagName, sourceName, level ?? tagName + ".scenario");
        return new ImportResult([.. importer._written.Distinct()], importer._warnings);
    }

    private void WriteLevel(string file, string tagName, string sourceName, string level)
    {
        ModelRoot root = LoadGltf(file, "level");
        Scene scene = root.DefaultScene ?? root.LogicalScenes.FirstOrDefault()
            ?? throw new ImportException("The file has no scene in it.");
        if (root.LogicalSkins.Count > 0)
        {
            throw new ImportException("The file has a skeleton in it. A level is only what never moves: import characters as models.");
        }

        // A group that moves, such as a door or a lift, says so. It is no part of the level's walls: it is made a machine further down.
        var leftOut = new HashSet<int>();
        var moving = new List<Node>();
        foreach (Node node in Node.Flatten(scene))
        {
            bool isUnderOne = node.VisualParent is Node parent && leftOut.Contains(parent.LogicalIndex);
            if (isUnderOne || IsMarkedMoving(node))
            {
                leftOut.Add(node.LogicalIndex);
                if (!isUnderOne)
                {
                    moving.Add(node);
                }
            }
        }

        // What is drawn is an ordinary model, read by the same code, so a level looks as it would imported as one.
        List<int> materials = WriteModel(file, tagName, sourceName, turn: false, leftOut);
        TagDocument model = OpenOrCreate(tagName + ".model");

        var vertices = new List<Vector3>();
        var triangles = new List<StructureTriangle>();
        var starts = new List<int>();
        var joined = new Dictionary<(int X, int Y, int Z), int>();
        int flat = 0;
        foreach (Node node in Node.Flatten(scene))
        {
            if (node.Mesh is null || leftOut.Contains(node.LogicalIndex))
            {
                continue;
            }

            // Each mesh is one piece: in a level editor, one brush, or one part of a brush that was cut.
            int pieceStart = triangles.Count;
            Matrix4x4 place = node.WorldMatrix;
            bool isMirrored = place.GetDeterminant() < 0;
            foreach (MeshPrimitive primitive in node.Mesh.Primitives)
            {
                IList<Vector3>? positions = primitive.GetVertexAccessor("POSITION")?.AsVector3Array();
                if (positions is null)
                {
                    continue;
                }

                int material = Math.Max(materials.IndexOf(primitive.Material?.LogicalIndex ?? -1), 0);
                foreach ((int a, int b, int c) in primitive.GetTriangleIndices())
                {
                    Vector3 cornerA = Vector3.Transform(positions[a], place);
                    Vector3 cornerB = Vector3.Transform(positions[isMirrored ? c : b], place);
                    Vector3 cornerC = Vector3.Transform(positions[isMirrored ? b : c], place);

                    // Corners in the same place are joined, so that physics knows which triangles meet.
                    (int first, int second, int third) = (Join(cornerA), Join(cornerB), Join(cornerC));
                    if (first == second || second == third || first == third
                        || Vector3.Cross(vertices[second] - vertices[first], vertices[third] - vertices[first]).LengthSquared() < 1e-12f)
                    {
                        flat++;
                        continue;
                    }

                    triangles.Add(new StructureTriangle(first, second, third, material));
                }
            }

            if (triangles.Count > pieceStart)
            {
                starts.Add(pieceStart);
            }
        }

        if (triangles.Count == 0)
        {
            throw new ImportException("Nothing in the file is part of the level that never moves.");
        }

        if (triangles.Count > StructureTag.MaxTriangles)
        {
            throw new ImportException($"The level has {triangles.Count:N0} triangles. The most its collision can have is {StructureTag.MaxTriangles:N0}.");
        }

        if (flat > 0)
        {
            Warn($"{flat} triangles with no area were left out of the collision.");
        }

        Vector3 low = vertices.Aggregate(Vector3.Min);
        Vector3 high = vertices.Aggregate(Vector3.Max);
        byte[] data =
        [
            .. MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(vertices)),
            .. MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(triangles)),
            .. MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(starts)),
        ];
        TagDocument structure = OpenOrCreate(tagName + ".structure");
        bool hadLight = structure.Slot.Tag is StructureTag { Lightmap.IsNone: false };
        TagStructDefinition definition = structure.Slot.Definition.Struct;
        Save(structure, (Tag)Set(definition, structure.Slot.Tag,
            ("source", sourceName),
            ("model", definition.Fields.First(field => field.Name == "model").MakeReference(model.Slot)),
            ("piece_count", starts.Count),
            ("triangle_count", triangles.Count),
            ("size", high - low),
            ("collision", new TagData(data))));

        // As Halo's Tool does, make the level if there is none. One that has geometry already keeps it.
        TagDocument scenario = OpenOrCreate(level);
        if (scenario.Slot.Tag is not ScenarioTag tag)
        {
            throw new ImportException($"{level} is not a scenario.");
        }

        if (tag.Structure.IsNone)
        {
            TagField field = scenario.Slot.Definition.Struct.Fields.First(field => field.Name == "structure");
            Save(scenario, (Tag)scenario.Slot.Definition.Struct.With(tag, field, field.MakeReference(structure.Slot)));
        }
        else if (tag.Structure.Slot != structure.Slot)
        {
            Warn($"{level} already uses {tag.Structure.Slot?.Path}, and was left as it is.");
            return;
        }

        // Each group that moves becomes a machine of its own, placed where the group was.
        foreach (Node group in moving)
        {
            WriteMovingGroup(file, tagName, sourceName, scenario, scene, group);
        }

        // As in Halo, importing a level works out where its characters can walk as well, so the
        // two never disagree. A level with nowhere to stand yet is still a level.
        try
        {
            (TagDocument navmesh, IReadOnlyList<string> problems) = GeneratePathfinding(_workspace, scenario);
            _warnings.AddRange(problems);
            Save(navmesh, navmesh.Slot.Tag);
            Save(scenario, scenario.Slot.Tag);
        }
        catch (ImportException exception)
        {
            Warn($"Pathfinding was not generated. {exception.Message}");
        }

        // Light that was baked for the old walls would be laid over the wrong ones, so it is baked again. Quickly:
        // the finished light is asked for by name.
        if (hadLight)
        {
            try
            {
                WriteLighting((ScenarioTag)scenario.Slot.Tag, LightmapQuality.Draft);
                Warn($"The level's light was baked again, at draft quality. For the finished light: Tool generate-lighting {level} final");
            }
            catch (ImportException exception)
            {
                Warn($"The level's light was not baked again. {exception.Message}");
            }
        }

        int Join(Vector3 corner)
        {
            var key = ((int)MathF.Round(corner.X / WeldDistance), (int)MathF.Round(corner.Y / WeldDistance), (int)MathF.Round(corner.Z / WeldDistance));
            if (!joined.TryGetValue(key, out int index))
            {
                index = vertices.Count;
                vertices.Add(corner);
                joined.Add(key, index);
            }

            return index;
        }
    }

    /// <summary>
    /// Makes a machine of a group that moves, such as a door or a lift. In Halo a door is never part of a level's
    /// own file: it is a model of its own, placed in the level. So the group is cut out and made one. It gets a
    /// model made about its middle, a <c>device_machine</c> tag that is solid as a box its size, and a place in
    /// the scenario under the group's name. The file says nothing about how a group moves, so a new one is a
    /// door that slides up by its own height. Importing again brings in its shape again, and keeps whatever
    /// else was set by hand: how it moves, and where it was put.
    /// </summary>
    private void WriteMovingGroup(string file, string tagName, string sourceName, TagDocument scenario, Scene scene, Node group)
    {
        var inside = new HashSet<int>();
        var low = new Vector3(float.MaxValue);
        var high = new Vector3(float.MinValue);
        foreach (Node node in Node.Flatten(scene))
        {
            if (node != group && (node.VisualParent is not Node parent || !inside.Contains(parent.LogicalIndex)))
            {
                continue;
            }

            inside.Add(node.LogicalIndex);
            foreach (MeshPrimitive primitive in node.Mesh?.Primitives ?? [])
            {
                if (primitive.GetVertexAccessor("POSITION")?.AsVector3Array() is not IList<Vector3> corners)
                {
                    continue;
                }

                foreach (Vector3 corner in corners)
                {
                    Vector3 place = Vector3.Transform(corner, node.WorldMatrix);
                    (low, high) = (Vector3.Min(low, place), Vector3.Max(high, place));
                }
            }
        }

        string name = MakeName(group.Name ?? "");
        if (low.X > high.X || name.Length == 0)
        {
            Warn($"'{group.Name}' is marked as moving but has {(name.Length == 0 ? "no name to call it by" : "nothing in it")}, so it was left out.");
            return;
        }

        // Its model is everything in the file but what is outside the group, measured from the group's middle.
        string path = tagName[..(tagName.LastIndexOf('/') + 1)] + name;
        Vector3 middle = (low + high) / 2;
        Vector3 size = Round(Vector3.Max(high - low, new Vector3(0.01f)));
        var others = new HashSet<int>(Node.Flatten(scene).Select(node => node.LogicalIndex).Where(index => !inside.Contains(index)));
        WriteModel(file, path, sourceName, turn: false, others, middle);

        bool isNew = _workspace.Open(path + ".device_machine", out _) is null;
        TagDocument machine = OpenOrCreate(path + ".device_machine");
        TagStructDefinition definition = machine.Slot.Definition.Struct;
        TagStruct tag = Set(definition, machine.Slot.Tag,
            ("model", definition.Fields.First(field => field.Name == "model").MakeReference(OpenOrCreate(path + ".model").Slot)),
            ("size", size));
        if (isNew)
        {
            tag = Set(definition, tag, ("shape", ObjectShape.Box), ("machine_type", MachineType.Door), ("travel", new Vector3(0, size.Y, 0)));
        }

        Save(machine, (Tag)tag);

        // Placed once, under the group's name. One that is there already stays where it was put.
        var level = (ScenarioTag)scenario.Slot.Tag;
        TagStructDefinition levelDefinition = scenario.Slot.Definition.Struct;
        if (level.Machines.Any(placed => placed.Name == name))
        {
            Warn($"'{group.Name}' moves, so it is the machine {path}.device_machine. Its shape was brought in again, and '{name}' was left where it is in the level.");
            return;
        }

        TagField paletteField = levelDefinition.Fields.First(field => field.Name == "machine_palette");
        var palette = (ITagBlock)paletteField.Get(level);
        TagField reference = paletteField.Element!.Fields.Single();
        int entry = 0;
        while (entry < palette.Count && ((ITagReference)reference.Get(palette[entry])).Slot != machine.Slot)
        {
            entry++;
        }

        TagField machines = levelDefinition.Fields.First(field => field.Name == "machines");
        var placements = (ITagBlock)machines.Get(level);
        if ((entry == palette.Count && palette.Count >= paletteField.MaxCount) || placements.Count >= machines.MaxCount)
        {
            Warn($"'{group.Name}' moves, so it is the machine {path}.device_machine, but the level has no room to place another.");
            return;
        }

        Tag changed = level;
        if (entry == palette.Count)
        {
            TagStruct added = paletteField.Element.With(paletteField.Element.Create(), reference, reference.MakeReference(machine.Slot));
            changed = (Tag)levelDefinition.With(changed, paletteField, TagEdits.Insert(paletteField, palette, entry, added));
        }

        TagStruct placement = Set(machines.Element!, machines.Element!.Create(),
            ("name", name), ("palette", entry), ("position", Round(middle)));
        Save(scenario, (Tag)levelDefinition.With(changed, machines, TagEdits.Insert(machines, placements, placements.Count, placement)));
        Warn($"'{group.Name}' moves, so it was made the machine {path}.device_machine and placed in the level as '{name}'. "
            + (isNew ? "It is a door that slides up to open. Change how it moves in Lifeworker." : "How it moves was left as it is."));

        static Vector3 Round(Vector3 value) => Vector3.Zero + new Vector3(MathF.Round(value.X, 3), MathF.Round(value.Y, 3), MathF.Round(value.Z, 3));
    }

    /// <summary>A group's name as a tag and a script can use it: small letters and digits, with anything else made an underscore.</summary>
    private static string MakeName(string from)
    {
        var name = new System.Text.StringBuilder();
        foreach (char letter in from.Trim().ToLowerInvariant())
        {
            name.Append(letter is (>= 'a' and <= 'z') or (>= '0' and <= '9') ? letter : '_');
        }

        return name.ToString().Trim('_');
    }

    /// <summary>True for a node whose extra properties say <c>"static": false</c>, which is how a level editor marks a group that moves.</summary>
    private static bool IsMarkedMoving(Node node) =>
        node.Extras is JsonObject extras && extras.TryGetPropertyValue("static", out JsonNode? value)
        && value is JsonValue flag && flag.TryGetValue(out bool isStatic) && !isStatic;
}
