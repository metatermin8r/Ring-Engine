using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Builds small levels for tests, in a folder of their own.</summary>
internal sealed class TestLevel : IDisposable
{
    private static readonly Dictionary<string, string> Palettes = new()
    {
        ["scenery"] = "scenery_palette",
        ["crates"] = "crate_palette",
        ["bipeds"] = "biped_palette",
        ["actors"] = "actor_palette",
        ["weapons"] = "weapon_palette",
    };

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-level-").FullName;
    private readonly TagWorkspace _workspace;
    private readonly TagDocument _document;
    private readonly List<World> _worlds = [];

    public TestLevel()
    {
        Write("box.crate", """{ "tag": "crate", "version": 1 }""");
        Write("ball.crate", """{ "tag": "crate", "version": 1, "shape": "sphere", "mass": 20 }""");
        Write("floor.scenery", """{ "tag": "scenery", "version": 1, "size": [100, 1, 100] }""");
        Write("wall.scenery", """{ "tag": "scenery", "version": 1, "size": [1, 30, 10] }""");
        _workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
        _document = _workspace.Create("level.scenario", out _)!;
    }

    public StringWriter Log { get; } = new();

    public TagDocument Document => _document;

    public void Dispose()
    {
        foreach (World world in _worlds)
        {
            world.Dispose();
        }

        Directory.Delete(_folder, recursive: true);
    }

    /// <summary>Writes a tag file. Do this before anything refers to it.</summary>
    public void Write(string path, string json) => File.WriteAllText(Path.Combine(_folder, path), json);

    /// <summary>Reads every tag file again, after changing one that is already in use.</summary>
    public void ReloadTags() => _workspace.Library.ReloadAll(except: [_document.Slot]);

    /// <summary>Saves a tag made in code.</summary>
    public void WriteTag(string path, Tag tag)
    {
        TagDocument document = _workspace.Open(path, out _) ?? _workspace.Create(path, out _)!;
        document.Edit(tag);
        document.Save();
    }

    /// <summary>A large floor whose top is at 0.</summary>
    public void AddFloor() => Place("scenery", "floor.scenery", new Vector3(0, -0.5f, 0), "floor");

    /// <summary>Four tall walls around an 8 by 8 meter space.</summary>
    public void AddWalls()
    {
        Place("scenery", "wall.scenery", new Vector3(4.5f, 10, 0));
        Place("scenery", "wall.scenery", new Vector3(-4.5f, 10, 0));
        Place("scenery", "wall.scenery", new Vector3(0, 10, 4.5f), "", new Vector3(90, 0, 0));
        Place("scenery", "wall.scenery", new Vector3(0, 10, -4.5f), "", new Vector3(90, 0, 0));
    }

    /// <summary>Places an object, adding its tag to the palette. Returns its index in its block.</summary>
    public int Place(string blockName, string path, Vector3 position, string name = "", Vector3 rotation = default)
    {
        TagField paletteField = Field(Palettes[blockName]);
        TagField reference = paletteField.Element!.Fields.Single();
        var palette = (ITagBlock)paletteField.Get(_document.Slot.Tag);
        object target = reference.MakeReference(_workspace.Library.Load(path));
        int entry = Enumerable.Range(0, palette.Count).FirstOrDefault(i => reference.Get(palette[i]).Equals(target), palette.Count);
        if (entry == palette.Count)
        {
            Set(paletteField.Name, TagEdits.Insert(
                paletteField, palette, entry, paletteField.Element.With(paletteField.Element.Create(), reference, target)));
        }

        TagField field = Field(blockName);
        TagStruct element = field.Element!.Create();
        foreach ((string part, object value) in new (string, object)[]
            { ("name", name), ("palette", entry), ("position", position), ("rotation", rotation) })
        {
            element = TagEdits.Set(field.Element, element, part, value);
        }

        return Add(blockName, element);
    }

    /// <summary>Gives the level a player, who starts with their feet on the ground at a point.</summary>
    public void SetPlayer(string path, Vector3 feet, float yaw = 0)
    {
        TagSlot slot = _workspace.Library.Load(path)!;
        Set("player", Field("player").MakeReference(slot));
        TagField field = Field("player_starts");
        TagStruct start = TagEdits.Set(field.Element!, field.Element!.Create(), "position",
            feet + new Vector3(0, ((BipedTag)slot.Tag).Size.Y / 2 + 0.02f, 0));
        Add("player_starts", TagEdits.Set(field.Element!, start, "rotation", new Vector3(yaw, 0, 0)));
    }

    public void Set(string name, object value) =>
        _document.Edit((Tag)TagEdits.Set(_document.Slot.Definition.Struct, _document.Slot.Tag, name, value));

    public TagField Field(string name) => _document.Slot.Definition.Struct.Fields.First(field => field.Name == name);

    public TagSlot FindTag(string path) => _workspace.Library.Load(path)!;

    public void AddJump(Vector3 start, Vector3 end, bool isOneWay = false)
    {
        TagField field = Field("jump_hints");
        TagStruct jump = field.Element!.Create();
        foreach ((string part, object value) in new (string, object)[] { ("start", start), ("end", end), ("is_one_way", isOneWay) })
        {
            jump = TagEdits.Set(field.Element, jump, part, value);
        }

        Add("jump_hints", jump);
    }

    /// <summary>Works out where characters can walk. Do this after placing everything.</summary>
    /// <returns>Anything that had to be left out.</returns>
    public IReadOnlyList<string> GeneratePathfinding()
    {
        (TagDocument navmesh, IReadOnlyList<string> warnings) = Importer.GeneratePathfinding(_workspace, _document);
        navmesh.Save();
        return warnings;
    }

    /// <summary>Makes the level ready to run, after checking that nothing is wrong with it.</summary>
    public Level Load()
    {
        Assert.Empty(_workspace.Library.ValidateAll());
        return Level.Load(_document.Slot);
    }

    /// <summary>Starts the level. The world lasts as long as this does.</summary>
    public World Start(Level? level = null, ulong seed = 0)
    {
        var output = new TextScriptOutput(Log);
        var world = new World(level ?? Load(), output, seed);
        output.World = world;
        _worlds.Add(world);
        return world;
    }

    /// <summary>The live object made from a named placement.</summary>
    public ObjectData Find(World world, string name) => world.Objects.Get(FindHandle(world, name));

    public DatumHandle FindHandle(World world, string name)
    {
        int placement = Enumerable.Range(0, world.Level.Placements.Length).First(i => world.Level.Placements[i].Name == name);
        return world.Objects.FindPlaced(placement);
    }

    private int Add(string blockName, TagStruct element)
    {
        TagField field = Field(blockName);
        var block = (ITagBlock)field.Get(_document.Slot.Tag);
        Set(blockName, TagEdits.Insert(field, block, block.Count, element));
        return block.Count;
    }
}
