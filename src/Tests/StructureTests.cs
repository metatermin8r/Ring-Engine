using System.Numerics;
using Engine.Core;
using Engine.Core.Actors;
using Engine.Core.Importing;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// A level's walls and floors: bringing them in from a glTF file, and what then stands
/// on them, is stopped by them and sees past them. These use the test room from the
/// repository, made by scripts/make-room.cs: a room 16 m square and 4 m high with a
/// doorway to the north, a pillar, a low wall, a platform and a ramp up to it.
/// </summary>
public sealed class StructureTests : IDisposable
{
    private const string Room = "levels/room/room";
    private const string Source = "levels/room/room.glb";

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-structure-").FullName;
    private readonly TagLibrary _library;

    public StructureTests()
    {
        Copy("tags", name => !name.Contains("sentinel", StringComparison.Ordinal) && !name.Contains("raider", StringComparison.Ordinal)
            && !name.Contains("carbine", StringComparison.Ordinal) && !name.Contains("animation_test", StringComparison.Ordinal)
            && !name.Contains("assault_rifle", StringComparison.Ordinal));
        Copy("data", name => name.StartsWith("levels/room/", StringComparison.Ordinal));

        // The room with nobody in it but the player, for tests that are about the walls and not the fight.
        File.WriteAllText(Path.Combine(_folder, "tags", "levels", "room", "quiet.scenario"), """
            {
              "tag": "scenario", "version": 2,
              "physics": "globals/default.physics_settings",
              "structure": "levels/room/room.structure",
              "player": "objects/characters/trooper/trooper.biped",
              "player_starts": [ { "position": [0, 0.95, 6], "rotation": [0, 0, 0] } ]
            }
            """);
        _library = new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string File_ => Path.Combine(_folder, "data", "levels", "room", "room.glb");

    private StructureTag Structure => (StructureTag)_library.Load(Room + ".structure")!.Tag;

    private StructureGrid Grid => Structure.Grid!;

    private void Copy(string top, Func<string, bool> wanted)
    {
        string source = Path.Combine(Repository.Root, top);
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string name = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (wanted(name))
            {
                string copy = Path.Combine(_folder, top, name);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy);
            }
        }
    }

    private World Start(string level = "levels/room/quiet.scenario") => new(Level.Load(_library.Load(level)!), new ScriptLog());

    /// <summary>
    /// Writes a small glTF file of plain triangles, as a level modelled in Blender might be: each
    /// mesh a list of boxes. A box given inside out has its faces looking inwards, as a room's are.
    /// </summary>
    private string WriteLevelFile(string name, params (string Name, (Vector3 Low, Vector3 High, bool IsInsideOut)[] Boxes)[] meshes)
    {
        var bytes = new List<byte>();
        var views = new List<string>();
        var accessors = new List<string>();
        var nodes = new List<string>();
        var shapes = new List<string>();
        bool hasGlass = meshes.Any(mesh => mesh.Name.StartsWith("glass", StringComparison.Ordinal));
        foreach ((string meshName, var boxes) in meshes)
        {
            var corners = new List<float>();
            foreach ((Vector3 low, Vector3 high, bool isInsideOut) in boxes)
            {
                Vector3 P(int x, int y, int z) => new(x == 0 ? low.X : high.X, y == 0 ? low.Y : high.Y, z == 0 ? low.Z : high.Z);
                Vector3[][] faces =
                [
                    [P(1, 0, 1), P(1, 0, 0), P(1, 1, 0), P(1, 1, 1)], [P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), P(0, 1, 0)],
                    [P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), P(1, 1, 0)], [P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1)],
                    [P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1)], [P(1, 0, 0), P(0, 0, 0), P(0, 1, 0), P(1, 1, 0)],
                ];
                foreach (Vector3[] face in faces)
                {
                    Vector3[] order = isInsideOut ? [face[0], face[2], face[1], face[0], face[3], face[2]] : [face[0], face[1], face[2], face[0], face[2], face[3]];
                    corners.AddRange(order.SelectMany(corner => (float[])[corner.X, corner.Y, corner.Z]));
                }
            }

            views.Add($"{{\"buffer\":0,\"byteOffset\":{bytes.Count},\"byteLength\":{corners.Count * 4}}}");
            bytes.AddRange(System.Runtime.InteropServices.MemoryMarshal.AsBytes<float>(corners.ToArray()).ToArray());
            float[] lows = [.. Enumerable.Range(0, 3).Select(axis => Enumerable.Range(0, corners.Count / 3).Min(i => corners[i * 3 + axis]))];
            float[] highs = [.. Enumerable.Range(0, 3).Select(axis => Enumerable.Range(0, corners.Count / 3).Max(i => corners[i * 3 + axis]))];
            string Numbers(float[] values) => string.Join(',', values.Select(value => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
            accessors.Add($"{{\"bufferView\":{views.Count - 1},\"componentType\":5126,\"count\":{corners.Count / 3},\"type\":\"VEC3\",\"min\":[{Numbers(lows)}],\"max\":[{Numbers(highs)}]}}");
            // A level with glass in it has two materials, and every mesh whose name starts with "glass" is covered in the second.
            string material = hasGlass ? $",\"material\":{(meshName.StartsWith("glass", StringComparison.Ordinal) ? 1 : 0)}" : "";
            shapes.Add($"{{\"name\":\"{meshName}\",\"primitives\":[{{\"attributes\":{{\"POSITION\":{accessors.Count - 1}}}{material}}}]}}");
            nodes.Add($"{{\"name\":\"{meshName}\",\"mesh\":{shapes.Count - 1}}}");
        }

        string file = Path.Combine(_folder, "data", "levels", name + ".gltf");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, $"{{\"asset\":{{\"version\":\"2.0\"}},\"scene\":0,\"scenes\":[{{\"nodes\":[{string.Join(',', Enumerable.Range(0, nodes.Count))}]}}],"
            + $"\"nodes\":[{string.Join(',', nodes)}],\"meshes\":[{string.Join(',', shapes)}],"
            + (hasGlass ? "\"materials\":[{\"name\":\"wall\"},{\"name\":\"glass\"}]," : "")
            + $"\"buffers\":[{{\"byteLength\":{bytes.Count},\"uri\":\"data:application/octet-stream;base64,{Convert.ToBase64String([.. bytes])}\"}}],"
            + $"\"bufferViews\":[{string.Join(',', views)}],\"accessors\":[{string.Join(',', accessors)}]}}");
        return file;
    }

    /// <summary>True if characters can stand at a place: the pathfinding has a floor there, give or take a little.</summary>
    private bool CanStand(string level, Vector3 place)
    {
        var scenario = (ScenarioTag)_library.Load(level)!.Tag;

        // The search can answer with a place on a big piece of floor that only reaches near, so the answer is checked.
        return new PathFinder(scenario.Navmesh.Tag!.Mesh!).TryFindNearest(place, new Vector3(0.15f, 0.3f, 0.15f), out _, out Vector3 found)
            && MathF.Abs(found.Y - place.Y) <= 0.3f && Vector2.Distance(new Vector2(found.X, found.Z), new Vector2(place.X, place.Z)) <= 0.15f;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, float within = 0.001f) =>
        Assert.True(Vector3.Distance(expected, actual) <= within, $"Expected {expected}, got {actual}.");

    // ---- Importing ----

    [Fact]
    public void ALevelFile_BecomesAStructure_AModel_AndALevel()
    {
        // Into a folder with no tags for it yet, as the first import of a new level is.
        string empty = Path.Combine(_folder, "empty");
        Directory.CreateDirectory(empty);
        var library = new TagLibrary(empty, TagTypes.Engine);
        ImportResult result = Importer.ImportLevel(library, File_, Room, Source);
        Assert.Equal(
            ["levels/room/floor_concrete.bitmap", "levels/room/wall_plaster.bitmap", "levels/room/metal_plate.bitmap", "levels/room/glass.bitmap",
                Room + ".model", Room + ".structure", Room + ".scenario", "levels/room/door.model", "levels/room/door.device_machine", Room + ".navmesh"],
            result.Tags.Distinct());

        // Thirteen brushes of the fourteen: twelve boxes of twelve triangles and a ramp of eight.
        var structure = (StructureTag)library.Load(Room + ".structure")!.Tag;
        Assert.Null(structure.FindDataProblem());
        Assert.Equal((13, 152, Source), (structure.PieceCount, structure.TriangleCount, structure.Source));
        AssertNear(new Vector3(17, 4.5f, 21.5f), structure.Size);
        Assert.Equal(0, structure.PieceStarts[0]);
        Assert.Equal(12, structure.PieceStarts[1]);

        // Corners in the same place are one corner. A box has eight however its faces were written,
        // and where two brushes touch at a corner they share it. Written out a face at a time there are 572.
        Assert.Equal(86, structure.VertexCount);

        // The group that moves is no part of the walls. It was made a machine, and the import says so.
        string warning = Assert.Single(result.Warnings);
        Assert.Contains("'Door' moves, so it was made the machine levels/room/door.device_machine and placed in the level as 'door'", warning, StringComparison.Ordinal);

        // What is drawn is an ordinary model, with the materials' names exactly as the file has them.
        var model = (ModelTag)library.Load(Room + ".model")!.Tag;
        Assert.Same(model, structure.Model.Tag);
        Assert.Equal(["floor_concrete", "wall_plaster", "metal_plate", "glass"], model.Materials.Select(material => material.Name));
        Assert.Equal(152, model.TriangleCount);
        Assert.All(structure.Triangles.ToArray(), triangle => Assert.InRange(triangle.Material, 0, 3));

        // Nothing breaks until someone marks a material as breakable in the level's model.
        Assert.Empty(structure.Grid!.Surfaces);
        Assert.Equal(1, structure.Triangles[12 * 2].Material);

        // And the level was made, since there was none, as Halo's Tool makes one.
        var scenario = (ScenarioTag)library.Load(Room + ".scenario")!.Tag;
        Assert.Same(structure, scenario.Structure.Tag);

        // As in Halo, the same import works out where characters can walk, and the two agree.
        Assert.Equal(NavmeshSource.FindHash(scenario), scenario.Navmesh.Tag!.BakedFrom);
        Assert.Empty(library.ValidateAll());
    }

    [Fact]
    public void AGroupThatMoves_BecomesAMachine_WithAModelOfItsOwn_PlacedWhereItWas()
    {
        string empty = Path.Combine(_folder, "empty");
        Directory.CreateDirectory(empty);
        var library = new TagLibrary(empty, TagTypes.Engine);
        Importer.ImportLevel(library, File_, Room, Source);

        // The door leaf is a box 2 m wide, 2.6 high and 0.3 thick. Its model is made about its middle.
        var model = (ModelTag)library.Load("levels/room/door.model")!.Tag;
        Assert.Equal(12, model.TriangleCount);
        AssertNear(new Vector3(2, 2.6f, 0.3f), model.Size);
        Vector3 low = model.Vertices.ToArray().Select(vertex => vertex.Position).Aggregate(Vector3.Min);
        Vector3 high = model.Vertices.ToArray().Select(vertex => vertex.Position).Aggregate(Vector3.Max);
        AssertNear(Vector3.Zero, low + high);
        Assert.Equal(["metal_plate"], model.Materials.Select(material => material.Name));
        Assert.Equal("levels/room/metal_plate.bitmap", model.Materials[0].Bitmap.Slot!.Path);

        // The machine is solid as a box that size. The file says nothing of how it moves, so it is a door that slides up.
        var machine = (DeviceMachineTag)library.Load("levels/room/door.device_machine")!.Tag;
        Assert.Same(model, machine.Model.Tag);
        Assert.Equal((ObjectShape.Box, new Vector3(2, 2.6f, 0.3f), MachineType.Door, new Vector3(0, 2.6f, 0)),
            (machine.Shape, machine.Size, machine.MachineType, machine.Travel));

        // It is placed in the doorway, under the group's name, and the level's walls do not have it.
        var scenario = (ScenarioTag)library.Load(Room + ".scenario")!.Tag;
        MachinePlacement placed = Assert.Single(scenario.Machines);
        Assert.Equal(("door", new Vector3(0, 1.3f, -8.25f)), (placed.Name, placed.Position));
        Assert.Same(machine, scenario.MachinePalette[placed.Palette].Machine.Tag);
        Assert.Equal(152, ((StructureTag)library.Load(Room + ".structure")!.Tag).TriangleCount);
    }

    [Fact]
    public void ImportingAgain_KeepsHowAMachineMoves_AndWhereItWasPut()
    {
        string empty = Path.Combine(_folder, "empty");
        Directory.CreateDirectory(empty);
        var library = new TagLibrary(empty, TagTypes.Engine);
        Importer.ImportLevel(library, File_, Room, Source);

        // Someone makes it slide sideways, and moves it in the level.
        string machineFile = Path.Combine(empty, "levels", "room", "door.device_machine");
        File.WriteAllText(machineFile, File.ReadAllText(machineFile).Replace("\"travel\": [0, 2.6, 0]", "\"travel\": [2, 0, 0]", StringComparison.Ordinal));
        string levelFile = Path.Combine(empty, "levels", "room", "room.scenario");
        File.WriteAllText(levelFile, File.ReadAllText(levelFile).Replace("\"position\": [0, 1.3, -8.25]", "\"position\": [0, 1.3, -8.3]", StringComparison.Ordinal));

        library = new TagLibrary(empty, TagTypes.Engine);
        ImportResult again = Importer.ImportLevel(library, File_, Room, Source);
        Assert.Contains(again.Warnings, warning => warning.Contains("'door' was left where it is", StringComparison.Ordinal));
        var machine = (DeviceMachineTag)library.Load("levels/room/door.device_machine")!.Tag;
        Assert.Equal(new Vector3(2, 0, 0), machine.Travel);
        var scenario = (ScenarioTag)library.Load(Room + ".scenario")!.Tag;
        Assert.Equal(new Vector3(0, 1.3f, -8.3f), Assert.Single(scenario.Machines).Position);
        Assert.Single(scenario.MachinePalette);
    }

    [Fact]
    public void TheRoomsDoor_BlocksTheDoorway_AndOpensForWhoeverComesToIt()
    {
        // The room with nobody in it but the player, and its door where the import put it.
        File.WriteAllText(Path.Combine(_folder, "tags", "levels", "room", "doorway.scenario"), """
            {
              "tag": "scenario", "version": 2,
              "physics": "globals/default.physics_settings",
              "structure": "levels/room/room.structure",
              "player": "objects/characters/trooper/trooper.biped",
              "player_starts": [ { "position": [0, 0.95, 6], "rotation": [0, 0, 0] } ],
              "machine_palette": [ { "machine": "levels/room/door.device_machine" } ],
              "machines": [ { "name": "door", "palette": 0, "position": [0, 1.3, -8.25], "rotation": [0, 0, 0] } ]
            }
            """);
        using World world = Start("levels/room/doorway.scenario");
        DatumHandle door = default;
        foreach (DatumHandle handle in world.Objects)
        {
            door = world.Objects.Get(handle).Type == ObjectType.DeviceMachine ? handle : door;
        }

        Assert.False(door.IsNone);

        // Shut, a line through the doorway stops at it.
        var eye = new Vector3(0, 1.5f, 0);
        RayHit shot = RayCaster.Cast(world, eye, -Vector3.UnitZ, 30, RayTarget.Solid)!.Value;
        Assert.Equal(door, shot.Handle);
        Assert.Equal(8.1f, shot.Distance, 2);

        // The player walks up to it, it opens, and they go through.
        PlayerInput forward = PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None);
        for (int i = 0; i < 400; i++)
        {
            world.Update(forward);
        }

        Assert.True(world.Objects.Get(world.Player.Biped).Position.Z < -9, $"The player got to {world.Objects.Get(world.Player.Biped).Position.Z}.");
    }

    [Fact]
    public void ImportingAgain_KeepsTheLevel_AndWhatWasSetByHand()
    {
        var before = (ScenarioTag)_library.Load(Room + ".scenario")!.Tag;
        Assert.False(before.Player.IsNone);
        ImportResult result = Importer.ImportLevel(_library, File_, Room, Source);

        // The level keeps its player, its squads and everything else that was put in it by hand.
        var after = (ScenarioTag)_library.Load(Room + ".scenario")!.Tag;
        Assert.Equal(before.Player.Slot, after.Player.Slot);
        Assert.Equal((before.Encounters.Count, before.Crates.Count), (after.Encounters.Count, after.Crates.Count));
        Assert.Contains(Room + ".navmesh", result.Tags);
        Assert.Equal(152, Structure.TriangleCount);

        // A level can be named, and one that has other geometry keeps it.
        File.Copy(Path.Combine(_folder, "tags", "levels", "demo.scenario"), Path.Combine(_folder, "tags", "levels", "other.scenario"));
        Importer.ImportLevel(_library, File_, Room, Source, "levels/other.scenario");
        Assert.Same(Structure, ((ScenarioTag)_library.Load("levels/other.scenario")!.Tag).Structure.Tag);
        ImportResult elsewhere = Importer.ImportLevel(_library, File_, "levels/room/second", Source, "levels/other.scenario");
        Assert.Contains(elsewhere.Warnings, warning => warning.Contains("already uses levels/room/room.structure", StringComparison.Ordinal));
    }

    [Fact]
    public void AFileWithNothingThatStaysStill_OrWithASkeleton_IsRefused()
    {
        string trooper = Path.Combine(Repository.Root, "data", "objects", "characters", "trooper", "trooper.glb");
        ImportException skeleton = Assert.Throws<ImportException>(() => Importer.ImportLevel(_library, trooper, "levels/bad/bad", "bad.glb"));
        Assert.Contains("skeleton", skeleton.Message, StringComparison.Ordinal);
        Assert.False(_library.Exists("levels/bad/bad.structure"));
    }

    // ---- Where characters can walk ----

    [Fact]
    public void Pathfinding_HasAFloorInTheRoom_AndNoneInsideItsWalls()
    {
        const string Level = Room + ".scenario";

        // In the room, on the porch, in the doorway between them, on the platform and part of the way up the ramp.
        Assert.True(CanStand(Level, new Vector3(0, 0, 0)));
        Assert.True(CanStand(Level, new Vector3(0, 0, -11)));
        Assert.True(CanStand(Level, new Vector3(0, 0, -8.25f)));
        Assert.True(CanStand(Level, new Vector3(5, 1.5f, 4.5f)));
        Assert.True(CanStand(Level, new Vector3(1, 0.75f, 4.5f)));

        // Not inside the pillar, a wall, the low wall or the platform, and not in the wall beside the doorway.
        Assert.False(CanStand(Level, new Vector3(-4, 0, -3)));
        Assert.False(CanStand(Level, new Vector3(8.25f, 0, 0)));
        Assert.False(CanStand(Level, new Vector3(-2, 0, 1.8f)));
        Assert.False(CanStand(Level, new Vector3(5, 0, 4.5f)));
        Assert.False(CanStand(Level, new Vector3(-3, 0, -8.25f)));

        // The walls are 4 m high and nobody is asked to walk along the top of them: there is no way up.
        // But a wall keeps people their own width away from it.
        Assert.False(CanStand(Level, new Vector3(7.85f, 0, 0)));
        Assert.True(CanStand(Level, new Vector3(7.4f, 0, 0)));
    }

    [Fact]
    public void ShapesWithDents_AndARoomMadeAsOneMesh_AreSolidOnlyWhereTheyAreSolid()
    {
        // A wide floor, an L-shaped block standing on it, made as one mesh of two boxes, and a hollow
        // hut made as one mesh: a box, with a smaller box inside it turned inside out.
        var floor = (new Vector3(-12, -0.5f, -12), new Vector3(12, 0, 12), false);
        string file = WriteLevelFile(
            "shapes",
            ("floor", [floor]),
            ("block", [(new Vector3(-8, 0, -8), new Vector3(-4, 1, -6), false), (new Vector3(-8, 0, -6), new Vector3(-6, 1, -2), false)]),
            ("hut", [(new Vector3(2, 0, 2), new Vector3(10, 3.4f, 10), false), (new Vector3(2.4f, 0.2f, 2.4f), new Vector3(9.6f, 3, 9.6f), true)]));
        ImportResult result = Importer.ImportLevel(_library, file, "levels/shapes/shapes", "levels/shapes.gltf");
        Assert.DoesNotContain(result.Warnings, warning => warning.Contains("Pathfinding", StringComparison.Ordinal));
        const string Level = "levels/shapes/shapes.scenario";
        var structure = (StructureTag)_library.Load("levels/shapes/shapes.structure")!.Tag;
        Assert.Equal(3, structure.PieceCount);

        // The open floor, and the top of the block, which is low enough to count as part of the world.
        Assert.True(CanStand(Level, new Vector3(0, 0, -10)));
        Assert.True(CanStand(Level, new Vector3(-7, 1, -4)));
        Assert.True(CanStand(Level, new Vector3(-5, 1, -7)));

        // Nowhere inside the block, in either arm of the L. The notch it leaves is open floor.
        Assert.False(CanStand(Level, new Vector3(-7, 0, -4)));
        Assert.False(CanStand(Level, new Vector3(-5, 0, -7)));
        Assert.True(CanStand(Level, new Vector3(-4.6f, 0, -3.5f)));

        // Inside the hut there is a floor, which is its own and a little above the ground. In its walls there is none.
        Assert.True(CanStand(Level, new Vector3(6, 0.2f, 6)));
        Assert.False(CanStand(Level, new Vector3(2.2f, 0.2f, 6)));
        Assert.False(CanStand(Level, new Vector3(6, 0, 2.2f)));

        // Lines agree: the hut's inside faces stop what is in it, and its outside faces what is not.
        StructureGrid grid = structure.Grid!;
        Assert.Equal(3.6f, grid.Cast(new Vector3(6, 1.5f, 6), Vector3.UnitX, 100)!.Value.Distance, 3);
        Assert.Equal(2, grid.Cast(new Vector3(0, 1.5f, 6), Vector3.UnitX, 100)!.Value.Distance, 3);
    }

    // ---- Baked light ----

    private (ModelTag Model, LightmapTag Light) FindLight(string level)
    {
        var structure = (StructureTag)_library.Load(level + ".structure")!.Tag;
        var model = (ModelTag)structure.Model.Tag!;
        LightmapTag? light = structure.FindLightmap(model);
        Assert.NotNull(light);
        return (model, light);
    }

    private static float Brightness(Vector3 light) => light.X * 0.3f + light.Y * 0.6f + light.Z * 0.1f;

    [Fact]
    public void TheRoomsLight_IsBakedFromItsSky_WithShadowsWhereTheSunIsHidden()
    {
        ImportResult result = Importer.GenerateLighting(_library, Room, LightmapQuality.Draft, out _);
        Assert.Contains("levels/room/room.lightmap", result.Tags);
        (ModelTag model, LightmapTag light) = FindLight(Room);
        Assert.Null(light.FindDataProblem());
        Assert.Equal(model.TriangleCount, light.TriangleCount);
        Assert.All(light.Vertices.ToArray(), corner => Assert.True(
            corner.Coordinate.X is >= 0 and <= 1 && corner.Coordinate.Y is >= 0 and <= 1, $"A corner is off the image, at {corner.Coordinate}."));

        // The room's sun is in the south-east, 50 degrees up. The middle of the floor is in it. The floor at
        // the foot of the south wall is in that wall's shadow, and has only the light of the sky.
        var probe = new Engine.Core.Rendering.LightProbe(model, light);
        float open = Brightness(probe.FindLightUnder(new Vector3(0, 0.05f, 0))!.Value);
        float shaded = Brightness(probe.FindLightUnder(new Vector3(0, 0.05f, 7.3f))!.Value);
        Assert.True(open > 0.8f, $"The open floor is only {open} bright.");
        Assert.True(shaded > 0.03f && shaded < open * 0.5f, $"In the wall's shadow it is {shaded}, and in the open {open}.");

        // So is the floor behind the pillar, on the side away from the sun. Off the edge of the level there is no light to read.
        Assert.True(Brightness(probe.FindLightUnder(new Vector3(-5.2f, 0.05f, -3.9f))!.Value) < open * 0.6f);
        Assert.Null(probe.FindLightUnder(new Vector3(40, 0.05f, 0)));

        // The bake keeps which way each spot's light came from, so that what moves is lit from the right side.
        // On the open floor that is the sun's, and most of the light is from there. In the wall's shadow far less comes from any one side.
        var sky = (SkyTag)_library.Load("sky/afternoon.sky")!.Tag;
        Engine.Core.Rendering.GroundLight inSun = probe.Find(new Vector3(0, 0.05f, 0))!.Value;
        Engine.Core.Rendering.GroundLight inShade = probe.Find(new Vector3(0, 0.05f, 7.3f))!.Value;
        Assert.True(Vector3.Dot(inSun.Toward, sky.Lights[0].Direction) > 0.9f, $"The open floor is lit from {inSun.Toward}, and the sun is at {sky.Lights[0].Direction}.");
        Assert.True(Brightness(inSun.Lamp) > Brightness(inSun.Shade) * 2, $"In the sun, {inSun.Lamp} comes from one side and {inSun.Shade} from all round.");
        Assert.True(Brightness(inShade.Lamp) < Brightness(inSun.Lamp) * 0.4f, $"In the shade {inShade.Lamp} comes from one side, and in the sun {inSun.Lamp}.");

        // The same level and sky bake to the same image, every time, though the work is shared between threads.
        ulong first = light.Data.Hash;
        Importer.GenerateLighting(_library, Room, LightmapQuality.Draft, out _);
        Assert.Equal(first, FindLight(Room).Light.Data.Hash);

        // It was baked for these walls, and would not be laid over any others.
        Assert.False(light.Fits((ModelTag)_library.Load("objects/characters/trooper/trooper.model")!.Tag));
    }

    [Fact]
    public void BakedLight_IsBakedAgain_WhenTheLevelIsImportedAgain_AndNeverChangesHowTheLevelPlays()
    {
        Importer.GenerateLighting(_library, Room, LightmapQuality.Draft, out _);
        ulong played = Level.Load(_library.Load("levels/room/quiet.scenario")!).Fingerprint;

        ImportResult again = Importer.ImportLevel(_library, File_, Room, Source);
        Assert.Contains("levels/room/room.lightmap", again.Tags);
        Assert.Contains(again.Warnings, warning => warning.Contains("baked again", StringComparison.Ordinal));
        FindLight(Room);

        // A different sky changes the image, and nothing that the simulation reads.
        ulong before = FindLight(Room).Light.Data.Hash;
        string sky = Path.Combine(_folder, "tags", "sky", "afternoon.sky");
        File.WriteAllText(sky, File.ReadAllText(sky).Replace("\"pitch\": 50", "\"pitch\": 20", StringComparison.Ordinal));
        var library = new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine);
        Importer.GenerateLighting(library, Room, LightmapQuality.Draft, out _);
        var structure = (StructureTag)library.Load(Room + ".structure")!.Tag;
        Assert.NotEqual(before, structure.FindLightmap((ModelTag)structure.Model.Tag!)!.Data.Hash);
        Assert.Equal(played, Level.Load(library.Load("levels/room/quiet.scenario")!).Fingerprint);
    }

    [Fact]
    public void AGlowingSurface_LightsARoomWithNoSky_AndScenery_CastsAShadow()
    {
        // A hut with no windows, and a panel under its ceiling.
        string file = WriteLevelFile(
            "lamp",
            ("floor", [(new Vector3(-12, -0.5f, -12), new Vector3(12, 0, 12), false)]),
            ("hut", [(new Vector3(2, 0, 2), new Vector3(10, 3.4f, 10), false), (new Vector3(2.4f, 0.2f, 2.4f), new Vector3(9.6f, 3, 9.6f), true)]),
            ("glass_lamp", [(new Vector3(5, 2.8f, 5), new Vector3(7, 2.9f, 7), false)]));
        Importer.ImportLevel(_library, file, "levels/lamp/lamp", "levels/lamp.gltf");
        var inside = new Vector3(6, 0.3f, 6);

        Engine.Core.Rendering.GroundLight Bake(float power)
        {
            string path = Path.Combine(_folder, "tags", "levels", "lamp", "lamp.model");
            var tag = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            System.Text.Json.Nodes.JsonNode lamp = tag["materials"]!.AsArray().Single(material => (string?)material!["name"] == "glass")!;
            lamp["emission_color"] = new System.Text.Json.Nodes.JsonArray(1, 0.9, 0.7);
            lamp["emitted_light_power"] = power;
            File.WriteAllText(path, tag.ToJsonString());
            var library = new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine);
            Importer.GenerateLighting(library, "levels/lamp/lamp", LightmapQuality.Draft, out _);
            var structure = (StructureTag)library.Load("levels/lamp/lamp.structure")!.Tag;
            var model = (ModelTag)structure.Model.Tag!;
            return new Engine.Core.Rendering.LightProbe(model, structure.FindLightmap(model)!).Find(inside)!.Value;
        }

        // A glow that gives off no light lights nothing: the hut is as dark as anywhere gets. Given some power, it lights the floor under it.
        float dark = Brightness(Bake(0).Ground);
        Engine.Core.Rendering.GroundLight under = Bake(30);
        float lit = Brightness(under.Ground);
        Assert.True(dark < 0.05f, $"With no lamp the hut's floor is {dark} bright.");
        Assert.True(lit > dark * 4 && lit > 0.2f, $"With the lamp the hut's floor is {lit} bright, and without it {dark}.");

        // Someone standing under the lamp is lit from above, where it is, and not from where the sun would be.
        Assert.True(under.Toward.Y > 0.9f && Brightness(under.Lamp) > Brightness(under.Shade), $"Under the lamp the light comes from {under.Toward}.");

        // Scenery never moves, so its shadow is baked. A block on the open floor darkens the floor beside it, away from the sun.
        File.WriteAllText(Path.Combine(_folder, "tags", "levels", "room", "block.scenery"), """
            { "tag": "scenery", "version": 1, "shape": "box", "size": [1, 1, 1] }
            """);
        var spot = new Vector3(-0.75f, 0.05f, -4.6f);

        float BakeRoom(string scenery)
        {
            File.WriteAllText(Path.Combine(_folder, "tags", "levels", "room", "shade.scenario"), $$"""
                {
                  "tag": "scenario", "version": 2,
                  "structure": "levels/room/room.structure",
                  "sky": "sky/afternoon.sky",
                  "scenery_palette": [ { "scenery": "levels/room/block.scenery" } ],
                  "scenery": [ {{scenery}} ]
                }
                """);
            var library = new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine);
            Importer.GenerateLighting(library, "levels/room/shade", LightmapQuality.Draft, out _);
            var structure = (StructureTag)library.Load(Room + ".structure")!.Tag;
            var model = (ModelTag)structure.Model.Tag!;
            return Brightness(new Engine.Core.Rendering.LightProbe(model, structure.FindLightmap(model)!).FindLightUnder(spot)!.Value);
        }

        float bare = BakeRoom("");
        float behind = BakeRoom("{ \"palette\": 0, \"position\": [0, 0.5, -4], \"rotation\": [0, 0, 0] }");
        Assert.True(behind < bare * 0.6f, $"Beside the block the floor is {behind} bright, and with no block {bare}.");
    }

    [Fact]
    public void AMaterialThatAsksForLessDetail_GetsLessOfTheImage()
    {
        Importer.GenerateLighting(_library, Room, LightmapQuality.Draft, out _);
        LightmapTag fine = FindLight(Room).Light;

        // Every material in the room asks for the least, as Halo's shaders can.
        string path = Path.Combine(_folder, "tags", "levels", "room", "room.model");
        var tag = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
        foreach (System.Text.Json.Nodes.JsonNode? material in tag["materials"]!.AsArray())
        {
            material!["lightmap_detail"] = "lowest";
        }

        File.WriteAllText(path, tag.ToJsonString());
        var library = new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine);
        Importer.GenerateLighting(library, Room, LightmapQuality.Draft, out _);
        var structure = (StructureTag)library.Load(Room + ".structure")!.Tag;
        var model = (ModelTag)structure.Model.Tag!;
        LightmapTag coarse = structure.FindLightmap(model)!;

        // The bake is as fine as it was. These surfaces just get an eighth of it, so the image is far smaller.
        Assert.Equal(fine.Density, coarse.Density);
        Assert.True(coarse.Width * coarse.Height * 8 <= fine.Width * fine.Height, $"The image was {fine.Width} by {fine.Height}, and is {coarse.Width} by {coarse.Height}.");
        float open = Brightness(new Engine.Core.Rendering.LightProbe(model, coarse).FindLightUnder(new Vector3(0, 0.05f, 0))!.Value);
        Assert.True(open > 0.8f, $"The open floor is only {open} bright.");
    }

    // ---- Pieces that break ----

    /// <summary>
    /// Imports a level with a floor, a pane of glass standing across it and a small glass
    /// platform in the air with a crate on it, and marks the glass as breakable and
    /// see-through, as someone would in Lifeworker.
    /// </summary>
    private World StartWithGlass(out TagLibrary library)
    {
        string file = WriteLevelFile(
            "glass",
            ("floor", [(new Vector3(-10, -0.5f, -10), new Vector3(10, 0, 10), false)]),
            ("glass_pane", [(new Vector3(-10, 0, -0.1f), new Vector3(10, 3, 0.1f), false)]),
            ("glass_platform", [(new Vector3(4, 2, 4), new Vector3(6, 2.2f, 6), false)]));
        Importer.ImportLevel(_library, file, "levels/glass/glass", "levels/glass.gltf");
        string model = Path.Combine(_folder, "tags", "levels", "glass", "glass.model");
        var tag = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(model))!;
        System.Text.Json.Nodes.JsonNode glass = tag["materials"]!.AsArray().Single(material => (string?)material!["name"] == "glass")!;
        (glass["breakable"], glass["see_through"], glass["opacity"]) = (true, true, 0.3);
        File.WriteAllText(model, tag.ToJsonString());
        File.WriteAllText(Path.Combine(_folder, "tags", "levels", "glass", "play.scenario"), """
            {
              "tag": "scenario", "version": 2,
              "physics": "globals/default.physics_settings",
              "structure": "levels/glass/glass.structure",
              "player": "objects/characters/trooper/trooper.biped",
              "player_starts": [ { "position": [0, 0.95, 5], "rotation": [0, 0, 0] } ],
              "crate_palette": [ { "crate": "objects/crate/crate.crate" } ],
              "crates": [ { "name": "box", "palette": 0, "position": [5, 2.7, 5], "rotation": [0, 0, 0] } ]
            }
            """);
        library = new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine);
        return new World(Level.Load(library.Load("levels/glass/play.scenario")!), new ScriptLog());
    }

    private static DatumHandle FindCrate(World world)
    {
        foreach (DatumHandle handle in world.Objects)
        {
            if (world.Objects.Get(handle).Type == ObjectType.Crate)
            {
                return handle;
            }
        }

        return DatumHandle.None;
    }

    [Fact]
    public void Glass_StopsShotsAndPeopleButNotSight_UntilAShotBreaksIt()
    {
        using World world = StartWithGlass(out _);
        Assert.Equal(2, world.Breakables.Surfaces.Length);
        Assert.Equal(new Vector3(0, 1.5f, 0), world.Breakables.Surfaces[0].Middle);
        var eye = new Vector3(0, 1.5f, 5);

        // A shot stops at the pane, and so would a blow. Someone looking sees straight through it.
        RayHit shot = RayCaster.Cast(world, eye, -Vector3.UnitZ, 20, RayTarget.Solid)!.Value;
        Assert.Equal((4.9f, 0, true), (MathF.Round(shot.Distance, 3), shot.Surface, shot.IsStructure));
        Assert.Null(RayCaster.Cast(world, eye, -Vector3.UnitZ, 20, RayTarget.Sight));
        Assert.Equal(-1, RayCaster.Cast(world, eye, -Vector3.UnitY, 20, RayTarget.Solid)!.Value.Surface);

        // It stops whoever walks into it.
        PlayerInput forward = PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None);
        for (int i = 0; i < 150; i++)
        {
            world.Update(forward);
        }

        Assert.True(world.Objects.Get(world.Player.Biped).Position.Z > 0.3f);
        Assert.False(world.Breakables.IsBroken(0));

        // Less than it takes does nothing, however often. A rifle shot is enough, and then it is not there.
        Assert.False(world.Breakables.Hurt(0, world.Level.Globals.BreakableSurfaceVitality - 1));
        for (int i = 0; i < 20 && !world.Breakables.IsBroken(0); i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.Fire));
        }

        Assert.True(world.Breakables.IsBroken(0));
        Assert.False(world.Breakables.IsBroken(1));
        Assert.Null(RayCaster.Cast(world, eye + new Vector3(3, 0, 0), -Vector3.UnitZ, 20, RayTarget.Solid));
        for (int i = 0; i < 150; i++)
        {
            world.Update(forward);
        }

        Assert.True(world.Objects.Get(world.Player.Biped).Position.Z < -2);

        // Starting the level again mends it.
        world.Reset(0);
        Assert.False(world.Breakables.IsBroken(0));
        Assert.NotNull(RayCaster.Cast(world, eye + new Vector3(3, 0, 0), -Vector3.UnitZ, 20, RayTarget.Solid));
    }

    [Fact]
    public void AShotMarksTheLevelsFloor_ButNeverItsGlass()
    {
        using World world = StartWithGlass(out TagLibrary library);
        TagSlot impact = library.Load("effects/bullet_impact.effect")!;
        world.Effects.Create(impact, new Vector3(3, 0, 5), Vector3.UnitY);
        Assert.Equal(1, world.Decals.Count);

        // The pane's near face is at 0.1. As in Halo, what can break takes no decal.
        world.Effects.Create(impact, new Vector3(3, 1.5f, 0.1f), Vector3.UnitZ);
        Assert.Equal(1, world.Decals.Count);
    }

    [Fact]
    public void WhatRestsOnGlass_FallsWhenItBreaks_AndASnapshotPutsBothBack()
    {
        using World world = StartWithGlass(out TagLibrary library);
        DatumHandle crate = FindCrate(world);
        for (int i = 0; i < 180; i++)
        {
            world.Update();
        }

        // The crate lies on the platform, asleep.
        Assert.Equal(2.7f, world.Objects.Get(crate).Position.Y, 1);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);

        // A grenade's blast near the platform breaks it and not the pane, which is too far off.
        var blast = (DamageEffectTag)library.Load("objects/weapons/grenade/frag.damage_effect")!.Tag;
        Damage.Explode(world, blast, new Vector3(5, 0.5f, 8), 1, DatumHandle.None, Team.None);
        Assert.True(world.Breakables.IsBroken(1));
        Assert.False(world.Breakables.IsBroken(0));
        for (int i = 0; i < 180; i++)
        {
            world.Update();
        }

        Assert.True(world.Objects.Get(crate).Position.Y < 1.2f, $"The crate is still at {world.Objects.Get(crate).Position}.");
        ulong fallen = world.Checksum();

        // Back at the snapshot the platform is whole and the crate is on it, and stays there.
        Assert.True(world.TryRestore(snapshot));
        Assert.False(world.Breakables.IsBroken(1));
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Assert.Equal(2.7f, world.Objects.Get(crate).Position.Y, 1);

        // And the same thing done again from there ends the same.
        Assert.True(world.TryRestore(snapshot));
        Damage.Explode(world, blast, new Vector3(5, 0.5f, 8), 1, DatumHandle.None, Team.None);
        for (int i = 0; i < 180; i++)
        {
            world.Update();
        }

        Assert.Equal(fallen, world.Checksum());
    }

    [Fact]
    public void PathfindingIsOutOfDate_WhenTheLevelsWallsChange_AndNotOtherwise()
    {
        var floor = (new Vector3(-6, -0.5f, -6), new Vector3(6, 0, 6), false);
        string file = WriteLevelFile("yard", ("floor", [floor]));
        Importer.ImportLevel(_library, file, "levels/yard/yard", "levels/yard.gltf");
        var scenario = (ScenarioTag)_library.Load("levels/yard/yard.scenario")!.Tag;
        string hash = scenario.Navmesh.Tag!.BakedFrom;
        Assert.Equal(hash, NavmeshSource.FindHash(scenario));

        // The same file again changes nothing.
        Importer.ImportLevel(_library, file, "levels/yard/yard", "levels/yard.gltf");
        Assert.Equal(hash, NavmeshSource.FindHash((ScenarioTag)_library.Load("levels/yard/yard.scenario")!.Tag));

        // A wall added to it does, and the import has already made the pathfinding again.
        WriteLevelFile("yard", ("floor", [floor]), ("wall", [(new Vector3(-1, 0, -0.2f), new Vector3(1, 2, 0.2f), false)]));
        Importer.ImportLevel(_library, file, "levels/yard/yard", "levels/yard.gltf");
        scenario = (ScenarioTag)_library.Load("levels/yard/yard.scenario")!.Tag;
        Assert.NotEqual(hash, scenario.Navmesh.Tag!.BakedFrom);
        Assert.Equal(scenario.Navmesh.Tag.BakedFrom, NavmeshSource.FindHash(scenario));
        Assert.False(CanStand("levels/yard/yard.scenario", Vector3.Zero));

        // The demo has no structure, and its pathfinding is still the one it was made with.
        var demo = (ScenarioTag)_library.Load("levels/demo.scenario")!.Tag;
        Assert.Null(NavmeshSource.FindStructure(demo));
    }

    [Fact]
    public void TheRoomsFriends_FollowThePlayer_FromSquadToSquad()
    {
        using var world = new World(Level.Load(_library.Load(Room + ".scenario")!), new ScriptLog());
        for (int i = 0; i < 330; i++)
        {
            world.Update();
        }

        // With nobody left to fight, they are free to keep up.
        Assert.Equal(2, world.Evaluate("(ai_living_count friends/team)").Value.AsInteger);
        Assert.Null(world.Evaluate("(ai_erase room)").Error);
        world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 0.95f, -4), Quaternion.Identity);
        for (int i = 0; i < 900 && world.Evaluate("(ai_living_count friends/forward)").Value.AsInteger < 2; i++)
        {
            world.Update();
        }

        Assert.Equal(2, world.Evaluate("(ai_living_count friends/forward)").Value.AsInteger);

        // Out on the porch, they come through the door after the player.
        world.Objects.SetTransform(world.Player.Biped, new Vector3(0, 0.95f, -11.5f), Quaternion.Identity);
        Assert.Null(world.Evaluate("(ai_disregard (players) true)").Error);
        Assert.Null(world.Evaluate("(ai_erase backup)").Error);
        for (int i = 0; i < 1500 && !world.Evaluate("(volume_test_objects_all porch (ai_actors friends))").Value.AsBoolean; i++)
        {
            world.Update();
            world.Evaluate("(ai_erase backup)");
        }

        Assert.Equal(2, world.Evaluate("(ai_living_count friends/outside)").Value.AsInteger);
        Assert.True(world.Evaluate("(volume_test_objects_all porch (ai_actors friends))").Value.AsBoolean);
    }

    [Fact]
    public void TheRoomsFriends_SayAWord_OnceTheLookAroundIsOver()
    {
        using var world = new World(Level.Load(_library.Load(Room + ".scenario")!), new ScriptLog());
        Assert.Equal(0, world.Evaluate("(ai_conversation_status ready)").Value.AsInteger);
        for (int i = 0; i < 311; i++)
        {
            world.Update();
        }

        // Both friends take part. With no voices on this computer the lines last no time, and it is soon over.
        ConversationData talk = world.Actors.Conversations.States[0];
        Assert.Equal(0b11, talk.Present);
        Assert.NotEqual(ConversationStatus.CouldNotBegin, talk.Status);
        for (int i = 0; i < 600 && world.Evaluate("(ai_conversation_status ready)").Value.AsInteger != 6; i++)
        {
            world.Update();
        }

        Assert.Equal(6, world.Evaluate("(ai_conversation_status ready)").Value.AsInteger);

        // The voice on the radio needs nobody, so it can always be played.
        Assert.True(world.Evaluate("(ai_conversation well_done)").Value.AsBoolean);
        Assert.True(world.Actors.Conversations.FindSpeaker(1).IsNone);
    }

    [Fact]
    public void TheRoomsScript_PlacesMoreOfThem_WhenThePlayerCrossesTheMiddle()
    {
        var log = new ScriptLog();
        using var world = new World(Level.Load(_library.Load(Room + ".scenario")!), log);
        Assert.Empty(world.Level.ScriptErrors);
        for (int i = 0; i < 120; i++)
        {
            world.Update();
        }

        // It opens with a look around the room, during which everyone stands still and nothing is saved.
        Assert.True(world.Cinematics.IsInProgress && world.Cinematics.IsCameraScripted && !world.Cinematics.IsInputOn);
        Assert.True(world.Cinematics.Letterbox.IsShown);
        Assert.NotNull(world.Cinematics.FindCamera(world.Tick));
        Assert.False(world.Saves.HasCheckpoint);
        for (int i = 0; i < 80; i++)
        {
            world.Update();
        }

        // The player's two friends are waving by now, with a clip that only a script plays.
        Assert.True(world.Evaluate("(unit_is_playing_custom_animation (list_get (ai_actors friends) 0))").Value.AsBoolean);
        Assert.True(world.Evaluate("(unit_is_playing_custom_animation (list_get (ai_actors friends) 1))").Value.AsBoolean);
        Assert.False(world.Evaluate("(unit_is_playing_custom_animation (list_get (players) 0))").Value.AsBoolean);
        for (int i = 0; i < 130; i++)
        {
            world.Update();
        }

        // Once that is over the player has the camera and the controls back, and the level has saved itself.
        Assert.False(world.Cinematics.IsInProgress || world.Cinematics.IsCameraScripted || world.Cinematics.Letterbox.IsShown);
        Assert.True(world.Cinematics.IsInputOn);
        Assert.Equal(310, world.Saves.CheckpointTick);
        Assert.True(world.Saves.HasCheckpoint);

        // Standing at the start, nothing has happened: nobody extra, and no crate on the porch.
        Assert.Equal(0, world.Evaluate("(ai_living_count backup)").Value.AsInteger);
        Assert.False(world.Evaluate("(object_exists reward)").Value.AsBoolean);
        Assert.DoesNotContain(log.Lines, line => line.Contains("They heard you", StringComparison.Ordinal));

        // The middle of the room is five meters ahead.
        for (int i = 0; i < 400 && world.Evaluate("(ai_living_count backup)").Value.AsInteger == 0; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None));
        }

        Assert.Contains(log.Lines, line => line.Contains("They heard you", StringComparison.Ordinal));
        Assert.Equal(2, world.Evaluate("(list_count (ai_actors backup))").Value.AsInteger);
        Assert.True(world.Evaluate("(volume_test_objects_all porch (ai_actors backup))").Value.AsBoolean);

        // The script's own way back puts the player on the flag at the start, if they lived.
        if (world.Objects.Exists(world.Player.Biped))
        {
            Assert.Null(world.Evaluate("(back_to_start)").Error);
            AssertNear(new Vector3(0, 0.95f, 6), world.Objects.Get(world.Player.Biped).Position);
        }

        // Dying goes back to just after the look around: the extra ones are gone again, and the script waits again.
        Assert.Null(world.Evaluate("(object_damage (list_get (players) 0) 100000)").Error);
        for (int i = 0; i < 200 && world.Saves.Reverts == 0; i++)
        {
            world.Update();
        }

        Assert.Equal(1, world.Saves.Reverts);
        Assert.Equal(310, world.Tick);
        Assert.Equal(0, world.Evaluate("(ai_living_count backup)").Value.AsInteger);
        Assert.Equal(5, world.Evaluate("(ai_living_count room)").Value.AsInteger);
        AssertNear(new Vector3(0, 0.95f, 6), world.Objects.Get(world.Player.Biped).Position, 0.05f);
    }

    [Fact]
    public void AFightInTheRoom_GoesThroughTheDoorway_AndPlaysOutTheSameEveryTime()
    {
        ulong Play(out bool cameIn, out int shots)
        {
            using World world = Start(Room + ".scenario");
            world.Update();
            var outside = new List<DatumHandle>();
            foreach (DatumHandle handle in world.Objects)
            {
                if (world.Objects.Get(handle).Type == ObjectType.Biped && world.Objects.Get(handle).Position.Z < -8.5f)
                {
                    outside.Add(handle);
                }
            }

            Assert.Equal(2, outside.Count);
            (cameIn, shots) = (false, 0);
            for (int i = 0; i < 900; i++)
            {
                world.Update();
                cameIn |= outside.Exists(handle => world.Objects.Exists(handle) && world.Objects.Get(handle).Position.Z > -7.5f);
                shots = Math.Max(shots, world.State.Projectiles.Count);

                // Nobody is ever inside the pillar, the platform or a wall, or has fallen out of the level.
                foreach (DatumHandle handle in world.Objects)
                {
                    ObjectData data = world.Objects.Get(handle);
                    if (data.Type == ObjectType.Biped)
                    {
                        Vector3 at = data.Position;
                        Assert.True(at.Y > 0.5f, $"Someone is at {at}.");
                        Assert.False(MathF.Abs(at.X + 4) < 0.3f && MathF.Abs(at.Z + 3) < 0.3f, $"Someone is in the pillar at {at}.");
                        Assert.False(MathF.Abs(at.X) > 8.1f && at.Z > -8, $"Someone is in a wall at {at}.");
                    }
                }
            }

            return world.Checksum();
        }

        ulong first = Play(out bool cameIn, out int shots);
        Assert.True(cameIn, "Nobody came in from the porch.");
        Assert.True(shots > 0, "Nobody fired.");
        Assert.Equal(first, Play(out _, out _));
    }

    // ---- Lines against the level ----

    [Fact]
    public void ALine_StopsAtTheFrontOfAWall_AndPassesThroughADoorway()
    {
        // North from the middle of the room, 1.5 m up. To one side is the wall, 8 m away.
        (float distance, Vector3 normal, _) = Grid.Cast(new Vector3(3, 1.5f, 0), -Vector3.UnitZ, 100)!.Value;
        Assert.Equal(8, distance, 4);
        AssertNear(Vector3.UnitZ, normal);

        // Straight ahead is the doorway that was cut out of it, and nothing beyond.
        Assert.Null(Grid.Cast(new Vector3(0, 1.5f, 0), -Vector3.UnitZ, 100));

        // Above the doorway is the piece that was left over it.
        Assert.Equal(8, Grid.Cast(new Vector3(0, 3, 0), -Vector3.UnitZ, 100)!.Value.Distance, 4);

        // A line that stops short of the wall hits nothing, and one that reaches it exactly does.
        Assert.Null(Grid.Cast(new Vector3(3, 1.5f, 0), -Vector3.UnitZ, 7.99f));
        Assert.NotNull(Grid.Cast(new Vector3(3, 1.5f, 0), -Vector3.UnitZ, 8));

        // From outside the room, the same wall is met on its other face.
        (distance, normal, _) = Grid.Cast(new Vector3(3, 1.5f, -20), Vector3.UnitZ, 100)!.Value;
        Assert.Equal(11.5f, distance, 4);
        AssertNear(-Vector3.UnitZ, normal);
    }

    [Fact]
    public void OnlyTheFrontOfATriangleCounts_SoWhatIsInsideAWallCanLeave()
    {
        // From inside the pillar, a line leaves through its side and goes on to the west wall.
        var inside = new Vector3(-4, 2, -3);
        Assert.Equal(4, Grid.Cast(inside, -Vector3.UnitX, 100)!.Value.Distance, 4);

        // A line along a floor, in its plane or a hair above it, does not hit that floor.
        Assert.Equal(7.5f, Grid.Cast(new Vector3(0.5f, 0, -7), Vector3.UnitX, 100)!.Value.Distance, 4);
        Assert.Equal(7.5f, Grid.Cast(new Vector3(0.5f, 0.0001f, -7), Vector3.UnitX, 100)!.Value.Distance, 4);

        // Straight down onto it does, wherever it lands: in a triangle, on the line where two meet, or on a corner.
        foreach (Vector3 from in (Vector3[])[new(2.25f, 3, -1.5f), new(1, 3, 1), new(0, 3, 0), new(-8, 3, -8), new(7.999f, 3, 7.999f)])
        {
            (float distance, Vector3 normal, _) = Grid.Cast(from, -Vector3.UnitY, 100)!.Value;
            Assert.Equal(3, distance, 4);
            AssertNear(Vector3.UnitY, normal);
        }

        // Down the seam between two pieces of the north wall, from above: one of them is always hit.
        Assert.Equal(1, Grid.Cast(new Vector3(-1, 5, -8.25f), -Vector3.UnitY, 100)!.Value.Distance, 4);
    }

    [Fact]
    public void ABall_StopsWhenItsSideTouches_AFace_AnEdge_OrACorner()
    {
        const float Radius = 0.25f;

        // Against a flat wall, it stops its own radius short.
        (float distance, Vector3 normal, _) = Grid.Cast(new Vector3(3, 1.5f, 0), -Vector3.UnitZ, 100, Radius)!.Value;
        Assert.Equal(8 - Radius, distance, 4);
        AssertNear(Vector3.UnitZ, normal);

        // It no longer fits a gap it is wider than: the doorway is 2 m across.
        Assert.Null(Grid.Cast(new Vector3(0, 1.5f, 0), -Vector3.UnitZ, 100, 0.9f));
        Assert.InRange(Grid.Cast(new Vector3(0, 1.5f, 0), -Vector3.UnitZ, 100, 1.2f)!.Value.Distance, 7, 8);

        // Coming down past the top edge of the low wall, a little to one side of it, it catches the edge.
        // The low wall's top is at 1 m and its north face at z = 1.5.
        var from = new Vector3(-2, 3, 1.4f);
        (distance, normal, _) = Grid.Cast(from, -Vector3.UnitY, 100, Radius)!.Value;
        Vector3 center = from - Vector3.UnitY * distance;
        var edge = new Vector3(-2, 1, 1.5f);
        Assert.Equal(Radius, Vector3.Distance(center, edge), 4);
        AssertNear(Vector3.Normalize(center - edge), normal);
        Assert.True(normal.Y > 0.5f && normal.Z < -0.1f);

        // And past its corner, the corner.
        from = new Vector3(-3.1f, 3, 1.4f);
        (distance, normal, _) = Grid.Cast(from, -Vector3.UnitY, 100, Radius)!.Value;
        center = from - Vector3.UnitY * distance;
        Assert.Equal(Radius, Vector3.Distance(center, new Vector3(-3, 1, 1.5f)), 4);

        // One that starts touching a wall is stopped at once if it is still going in, and not if it is leaving.
        var touching = new Vector3(3, 1.5f, -8 + Radius - 0.01f);
        Assert.Equal(0, Grid.Cast(touching, -Vector3.UnitZ, 100, Radius)!.Value.Distance);
        Assert.True(Grid.Cast(touching, Vector3.UnitZ, 100, Radius)!.Value.Distance > 10);
    }

    [Fact]
    public void ALineUpTheRamp_MeetsItsSlope()
    {
        // The ramp rises 1.5 m over 4 m, from x = -1 to x = 3, between z = 3.5 and z = 5.5.
        (float distance, Vector3 normal, _) = Grid.Cast(new Vector3(1, 5, 4.5f), -Vector3.UnitY, 100)!.Value;
        Assert.Equal(5 - 0.75f, distance, 4);
        AssertNear(Vector3.Normalize(new Vector3(-1.5f, 4, 0)), normal);

        // Level with the floor, it is met part of the way up.
        Assert.Equal(1 + 0.5f / 1.5f * 4, Grid.Cast(new Vector3(-2, 0.5f, 4.5f), Vector3.UnitX, 100)!.Value.Distance, 3);
    }

    // ---- In a running level ----

    [Fact]
    public void AnyoneLooking_OrShooting_IsStoppedByTheLevel_BeforeAnythingBehindIt()
    {
        using World world = Start();
        world.Update();
        var eye = new Vector3(0, 1.6f, 6);

        // The level is not an object, so a hit on it names none, and says so.
        foreach (RayTarget target in Enum.GetValues<RayTarget>())
        {
            RayHit wall = RayCaster.Cast(world, eye, Vector3.UnitX, 100, target)!.Value;
            Assert.True(wall.IsStructure);
            Assert.True(wall.Handle.IsNone);
            Assert.Equal(8, wall.Distance, 4);
            AssertNear(new Vector3(8, 1.6f, 6), wall.Point);
        }

        // The player is an object in front of the wall, and is found first from the other side of them.
        RayHit player = RayCaster.Cast(world, new Vector3(-5, 1, 6), Vector3.UnitX, 100, RayTarget.Solid)!.Value;
        Assert.False(player.IsStructure);
        Assert.Equal(world.Player.Biped, player.Handle);

        // Hidden behind the pillar, they are not.
        Assert.True(RayCaster.Cast(world, new Vector3(-4, 1, -6), Vector3.UnitZ, 100, RayTarget.Solid)!.Value.IsStructure);

        // A hit on the level does no harm to anything and stops the shot: nothing here can be damaged by it.
        Damage.Apply(world, DatumHandle.None, new DamageHit { Amount = 100, Point = eye, Attacker = world.Player.Biped });
        Assert.True(world.Objects.Exists(world.Player.Biped));
    }

    [Fact]
    public void ABiped_StandsOnTheFloor_ClimbsTheRamp_AndIsStoppedByWalls_TheSameEveryTime()
    {
        ulong Play(out Vector3 onPlatform, out Vector3 atWall)
        {
            using World world = Start();
            Vector3 Feet() => world.Objects.Get(world.Player.Biped).Position - new Vector3(0, 0.95f, 0);

            // Walks straight at a place on the floor until it is there, or for so many ticks.
            void WalkTo(float x, float z, int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    Vector3 feet = Feet();
                    bool isThere = MathF.Abs(feet.X - x) < 0.2f && MathF.Abs(feet.Z - z) < 0.2f;
                    float yaw = MathF.Atan2(feet.X - x, feet.Z - z);
                    world.Update(PlayerInput.From(new Vector2(0, isThere ? 0 : 1), yaw, 0, PlayerButtons.None));
                }
            }

            // It starts at (0, 6), settles on the floor, and does not sink into it.
            WalkTo(0, 6, 60);
            Assert.InRange(Feet().Y, -0.02f, 0.05f);

            // Round to the foot of the ramp, which is at x = -1, then up it onto the platform.
            WalkTo(-2.5f, 6, 90);
            WalkTo(-2.5f, 4.5f, 60);
            Assert.InRange(Feet().Y, -0.02f, 0.05f);
            WalkTo(5, 4.5f, 240);
            onPlatform = Feet();

            // Then off the far side of it and on, until the east wall stops it.
            WalkTo(20, 4.5f, 240);
            atWall = Feet();
            for (int i = world.Tick; i < 1000; i++)
            {
                world.Update();
            }

            return world.Checksum();
        }

        ulong first = Play(out Vector3 top, out Vector3 wall);
        Assert.InRange(top.Y, 1.45f, 1.6f);
        Assert.InRange(top.X, 3, 7);
        Assert.InRange(wall.X, 7.2f, 7.7f);
        Assert.InRange(wall.Y, -0.02f, 0.05f);
        Assert.Equal(first, Play(out _, out _));
    }

    [Fact]
    public void ASnapshot_PutsTheLevelsBodyBack_AndALevelWithoutOneHasNone()
    {
        using World world = Start();
        // East, jumping, towards the platform, whose side is too high to step or jump onto.
        const float East = -MathF.PI / 2;
        for (int i = 0; i < 90; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, 1), East, 0, PlayerButtons.Jump));
        }

        var saved = new byte[world.SnapshotSize];
        world.Save(saved);
        using World other = Start();
        Assert.True(other.TryRestore(saved));
        Assert.Equal(world.Checksum(), other.Checksum());
        for (int i = 0; i < 200; i++)
        {
            var input = PlayerInput.From(new Vector2(0, 1), East, 0, PlayerButtons.None);
            world.Update(input);
            other.Update(input);
        }

        // Both are standing on the floor against the side of the platform, which is at x = 3.
        Assert.Equal(world.Checksum(), other.Checksum());
        Vector3 place = world.Objects.Get(world.Player.Biped).Position;
        Assert.InRange(place.Y, 0.9f, 1.05f);
        Assert.InRange(place.X, 2.5f, 2.75f);

        // Starting the level again is quick, because the shape made for physics is kept.
        world.Reset(0);
        other.Reset(0);
        Assert.Equal(world.Checksum(), other.Checksum());

        // The demo has no structure, and nothing of this is in its way.
        using var demo = new World(Level.Load(_library.Load("levels/demo.scenario")!), new ScriptLog());
        Assert.Null(demo.Level.Structure);
    }

    [Fact]
    public void ADamagedStructure_IsReported_AndTheLevelStillLoads()
    {
        string file = Path.Combine(_folder, "tags", "levels", "room", "room.structure");
        File.WriteAllText(file, File.ReadAllText(file).Replace("\"triangle_count\": 152", "\"triangle_count\": 153", StringComparison.Ordinal));
        var library = new TagLibrary(Path.Combine(_folder, "tags"), TagTypes.Engine);
        var structure = (StructureTag)library.Load(Room + ".structure")!.Tag;
        Assert.Contains("Import the level again", structure.FindDataProblem(), StringComparison.Ordinal);
        Assert.Null(structure.Grid);
        using var world = new World(Level.Load(library.Load(Room + ".scenario")!), new ScriptLog());
        world.Update();
        Assert.Null(world.Level.Structure);
    }

    // ---- What its surfaces are made of ----

    [Fact]
    public void TheRoomsSurfaces_AreMadeOfWhatTheirMaterialsSay()
    {
        var model = (ModelTag)Structure.Model.Tag!;
        ReadOnlySpan<StructureTriangle> triangles = Structure.Triangles;
        var found = new HashSet<MaterialType>();
        for (int i = 0; i < triangles.Length; i++)
        {
            Assert.Equal(model.Materials[triangles[i].Material].MaterialType, Grid.FindMaterial(i));
            found.Add(Grid.FindMaterial(i));
        }

        Assert.Equal([MaterialType.Stone, MaterialType.ThickMetal, MaterialType.Glass], found.Order());
        Assert.Equal(MaterialFinder.Default, Grid.FindMaterial(-1));

        // A line that hits the level says which triangle, and so what it is made of: the floor is concrete.
        World world = Start();
        RayHit floor = RayCaster.Cast(world, new Vector3(0, 2, 6), -Vector3.UnitY, 10, RayTarget.Solid, 0, world.Player.Biped)!.Value;
        Assert.True(floor.IsStructure && floor.Triangle >= 0);
        Assert.Equal(MaterialType.Stone, MaterialFinder.Find(world, floor));
    }

    // ---- An editor that follows the level's file ----

    [Fact]
    public void AnEditor_ImportsTheLevelsWallsAgain_WhenTheFileTheyCameFromIsWrittenOver()
    {
        var workspace = new Engine.Core.Tags.Editing.TagWorkspace(_library);
        var editor = new Engine.Core.Editor.LevelEditor(
            workspace.Open("levels/room/quiet.scenario", out _)!, new Engine.Core.Scripting.TextScriptOutput(TextWriter.Null));
        for (int i = 0; i < 30; i++)
        {
            editor.World.Update();
        }

        // The first look only notes when the file was written. Nothing new, nothing done.
        Assert.Empty(editor.FollowStructureSource(workspace));
        Assert.Empty(editor.FollowStructureSource(workspace));
        Assert.Equal(30, editor.World.Tick);

        // Written this instant, it may still be being written, so it is left for the next look.
        File.SetLastWriteTimeUtc(File_, DateTime.UtcNow);
        Assert.Empty(editor.FollowStructureSource(workspace));
        Assert.Equal(30, editor.World.Tick);

        // Written a moment ago: it is imported, and the level starts again.
        File.SetLastWriteTimeUtc(File_, DateTime.UtcNow.AddSeconds(-5));
        List<Engine.Core.Editor.EditorMessage> said = editor.FollowStructureSource(workspace);
        Assert.Contains(said, message => message.Text.StartsWith("Imported the level's walls and floors again", StringComparison.Ordinal) && !message.IsError);
        Assert.Equal(0, editor.World.Tick);
        Assert.NotNull(editor.World.Level.Structure);

        // And only once for each time it is written.
        Assert.Empty(editor.FollowStructureSource(workspace));

        // A file that cannot be read is reported, and the level is left as it is.
        File.WriteAllText(File_, "not a level");
        File.SetLastWriteTimeUtc(File_, DateTime.UtcNow.AddSeconds(-3));
        said = editor.FollowStructureSource(workspace);
        Assert.Contains(said, message => message.IsError && message.Text.Contains("could not be imported", StringComparison.Ordinal));
        Assert.NotNull(editor.World.Level.Structure);
    }
}
