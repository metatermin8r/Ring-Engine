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
        ["weapons"] = "weapon_palette",
        ["machines"] = "machine_palette",
        ["vehicles"] = "vehicle_palette",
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

    /// <summary>Where its tag files are.</summary>
    public string Folder => _folder;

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

    /// <summary>
    /// Places an object, adding its tag to the palette. Returns its index in its block.
    /// "actors" places an actor in a squad of its own, in an encounter called "test",
    /// or "test2" and so on once that is full.
    /// </summary>
    public int Place(string blockName, string path, Vector3 position, string name = "", Vector3 rotation = default)
    {
        if (blockName == "actors")
        {
            TagBlock<Encounter> encounters = ((ScenarioTag)_document.Slot.Tag).Encounters;
            int full = encounters.Count(encounter => encounter.Squads.Count == GameState.MaxSquads);
            AddSquad(full == 0 ? "test" : $"test{full + 1}", name, path, [(position, rotation.X)]);
            return ((ScenarioTag)_document.Slot.Tag).Encounters[full].Squads.Count - 1;
        }

        int entry = FindPaletteEntry(Palettes[blockName], path);
        TagField field = Field(blockName);
        TagStruct element = field.Element!.Create();
        foreach ((string part, object value) in new (string, object)[]
            { ("name", name), ("palette", entry), ("position", position), ("rotation", rotation) })
        {
            element = TagEdits.Set(field.Element, element, part, value);
        }

        return Add(blockName, element);
    }

    /// <summary>Adds an element to one of the scenario's blocks, with some of its fields set by the names they have in files. Returns its place.</summary>
    public int AddElement(string blockName, params (string Field, object Value)[] values)
    {
        TagField field = Field(blockName);
        TagStruct element = field.Element!.Create();
        foreach ((string part, object value) in values)
        {
            element = TagEdits.Set(field.Element, element, part, value);
        }

        return Add(blockName, element);
    }

    /// <summary>Changes a field of something already in one of the scenario's blocks.</summary>
    public void SetElement(string blockName, int index, string part, object value)
    {
        TagField field = Field(blockName);
        var block = (ITagBlock)field.Get(_document.Slot.Tag);
        Set(blockName, TagEdits.Replace(block, index, TagEdits.Set(field.Element!, block[index], part, value)));
    }

    /// <summary>Adds a squad, and its encounter if this is the first squad in it.</summary>
    /// <param name="path">The actor variant it is made of.</param>
    /// <param name="starts">Where the middle of each actor starts, and which way it faces. One actor is placed for each.</param>
    /// <param name="settings">Other fields of the squad, by the names they have in files.</param>
    public void AddSquad(
        string encounter, string name, string path, IEnumerable<(Vector3 Position, float Facing)> starts,
        params (string Field, object Value)[] settings)
    {
        int entry = FindPaletteEntry("actor_palette", path);
        TagField encounters = Field("encounters");
        TagField squads = encounters.Element!.Fields.First(field => field.Name == "squads");
        TagField locations = squads.Element!.Fields.First(field => field.Name == "starting_locations");
        ITagBlock places = (ITagBlock)locations.Get(squads.Element.Create());
        foreach ((Vector3 position, float facing) in starts)
        {
            TagStruct start = TagEdits.Set(locations.Element!, locations.Element!.Create(), "position", position);
            places = TagEdits.Insert(locations, places, places.Count, TagEdits.Set(locations.Element, start, "facing", facing));
        }

        TagStruct squad = squads.Element.Create();
        foreach ((string part, object value) in ((string, object)[])
            [("name", name), ("actor_type", entry), ("count", places.Count), ("starting_locations", places), .. settings])
        {
            squad = TagEdits.Set(squads.Element, squad, part, value);
        }

        ChangeEncounter(encounter, element =>
        {
            var block = (ITagBlock)squads.Get(element);
            return TagEdits.Set(encounters.Element, element, "squads", TagEdits.Insert(squads, block, block.Count, squad));
        });
    }

    /// <summary>Adds a place for a squad to walk to.</summary>
    public void AddMovePosition(string encounter, string squad, Vector3 position, float facing = 0, float seconds = 0)
    {
        TagField encounters = Field("encounters");
        TagField squads = encounters.Element!.Fields.First(field => field.Name == "squads");
        TagField moves = squads.Element!.Fields.First(field => field.Name == "move_positions");
        TagStruct move = moves.Element!.Create();
        foreach ((string part, object value) in new (string, object)[]
            { ("position", position), ("facing", facing), ("time", new TagBounds(seconds, seconds)) })
        {
            move = TagEdits.Set(moves.Element, move, part, value);
        }

        ChangeEncounter(encounter, element =>
        {
            var block = (ITagBlock)squads.Get(element);
            int index = Enumerable.Range(0, block.Count).First(i => ((Squad)block[i]).Name == squad);
            var positions = (ITagBlock)moves.Get(block[index]);
            TagStruct changed = TagEdits.Set(squads.Element, block[index], "move_positions",
                TagEdits.Insert(moves, positions, positions.Count, move));
            return TagEdits.Set(encounters.Element, element, "squads", TagEdits.Replace(block, index, changed));
        });
    }

    /// <summary>Adds a place for the actors of an encounter to stand. Returns its number.</summary>
    /// <param name="position">On the ground.</param>
    public int AddFiringPosition(string encounter, Vector3 position, PositionGroup group = PositionGroup.A)
    {
        TagField encounters = Field("encounters");
        TagField positions = encounters.Element!.Fields.First(field => field.Name == "firing_positions");
        TagStruct added = TagEdits.Set(positions.Element!, positions.Element!.Create(), "position", position);
        added = TagEdits.Set(positions.Element, added, "group_index", group);
        int index = 0;
        ChangeEncounter(encounter, element =>
        {
            var block = (ITagBlock)positions.Get(element);
            index = block.Count;
            return TagEdits.Set(encounters.Element, element, "firing_positions", TagEdits.Insert(positions, block, index, added));
        });
        return index;
    }

    /// <summary>Adds a recording to the level, as if it had been made in Builder. Where it ends is left as given, unchecked.</summary>
    /// <param name="unitName">The placed unit it was recorded on, or empty for the player.</param>
    public void AddRecording(
        string name, string unitName, ReadOnlySpan<PlayerInput> ticks, Vector3 start = default, Vector3 end = default, float yaw = 0)
    {
        Assert.Null(Engine.Core.Editor.RecordingEdits.FindNameProblem((ScenarioTag)_document.Slot.Tag, name));
        Quaternion facing = Quaternion.CreateFromYawPitchRoll(yaw, 0, 0);
        _document.Edit(Engine.Core.Editor.RecordingEdits.Add(
            _document.Slot.Definition.Struct, (ScenarioTag)_document.Slot.Tag, name, unitName, false, ticks, (start, facing), (end, facing)));
    }

    /// <summary>Adds a list of points for flyers to fly along.</summary>
    public void AddFlightHint(params Vector3[] points)
    {
        TagField hints = Field("flight_hints");
        TagField field = hints.Element!.Fields.First(part => part.Name == "points");
        var block = (ITagBlock)field.Get(hints.Element.Create());
        foreach (Vector3 point in points)
        {
            block = TagEdits.Insert(field, block, block.Count, TagEdits.Set(field.Element!, field.Element!.Create(), "position", point));
        }

        AddElement("flight_hints", ("points", block));
    }

    /// <summary>Names a flight hint as the way in to a group of an encounter's firing positions.</summary>
    /// <param name="point">Which of the hint's points to leave it at, or -1 for any.</param>
    public void AddFlightEntry(string encounter, PositionGroup group, int hint, int point = -1)
    {
        TagField encounters = Field("encounters");
        TagField entries = encounters.Element!.Fields.First(field => field.Name == "flight_entries");
        TagStruct added = entries.Element!.Create();
        foreach ((string part, object value) in new (string, object)[] { ("group_index", group), ("flight_hint", hint), ("point", point) })
        {
            added = TagEdits.Set(entries.Element, added, part, value);
        }

        ChangeEncounter(encounter, element =>
        {
            var block = (ITagBlock)entries.Get(element);
            return TagEdits.Set(encounters.Element, element, "flight_entries", TagEdits.Insert(entries, block, block.Count, added));
        });
    }

    /// <summary>Changes one field of a squad, by the name it has in files.</summary>
    public void SetSquad(string encounter, string squad, string field, object value)
    {
        TagField encounters = Field("encounters");
        TagField squads = encounters.Element!.Fields.First(field => field.Name == "squads");
        ChangeEncounter(encounter, element =>
        {
            var block = (ITagBlock)squads.Get(element);
            int index = Enumerable.Range(0, block.Count).First(i => ((Squad)block[i]).Name == squad);
            TagStruct changed = TagEdits.Set(squads.Element!, block[index], field, value);
            return TagEdits.Set(encounters.Element!, element, "squads", TagEdits.Replace(block, index, changed));
        });
    }

    /// <summary>Changes one field of one of a squad's starting locations, by the name it has in files.</summary>
    public void SetStartingLocation(string encounter, string squad, int location, string field, object value)
    {
        TagField squads = Field("encounters").Element!.Fields.First(field => field.Name == "squads");
        TagField locations = squads.Element!.Fields.First(field => field.Name == "starting_locations");
        var block = (ITagBlock)locations.Get(
            ((ScenarioTag)_document.Slot.Tag).Encounters.First(element => element.Name == encounter).Squads.First(element => element.Name == squad));
        SetSquad(encounter, squad, "starting_locations", TagEdits.Replace(block, location, TagEdits.Set(locations.Element!, block[location], field, value)));
    }

    /// <summary>The place of a weapon in the level's weapon palette, adding it if need be.</summary>
    public int FindWeaponPaletteEntry(string path) => FindPaletteEntry("weapon_palette", path);

    /// <summary>Changes one field of an encounter, by the name it has in files. Adds the encounter if need be.</summary>
    public void SetEncounter(string encounter, string field, object value) =>
        ChangeEncounter(encounter, element => TagEdits.Set(Field("encounters").Element!, element, field, value));

    private void ChangeEncounter(string name, Func<TagStruct, TagStruct> change)
    {
        TagField field = Field("encounters");
        var block = (ITagBlock)field.Get(_document.Slot.Tag);
        int index = Enumerable.Range(0, block.Count).FirstOrDefault(i => ((Encounter)block[i]).Name == name, block.Count);
        if (index == block.Count)
        {
            block = TagEdits.Insert(field, block, index, TagEdits.Set(field.Element!, field.Element!.Create(), "name", name));
        }

        Set("encounters", TagEdits.Replace(block, index, change(block[index])));
    }

    private int FindPaletteEntry(string paletteName, string path)
    {
        TagField paletteField = Field(paletteName);
        TagField reference = paletteField.Element!.Fields.Single();
        var palette = (ITagBlock)paletteField.Get(_document.Slot.Tag);
        object target = reference.MakeReference(_workspace.Library.Load(path));
        int entry = Enumerable.Range(0, palette.Count).FirstOrDefault(i => reference.Get(palette[i]).Equals(target), palette.Count);
        if (entry == palette.Count)
        {
            Set(paletteField.Name, TagEdits.Insert(
                paletteField, palette, entry, paletteField.Element.With(paletteField.Element.Create(), reference, target)));
        }

        return entry;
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

    /// <summary>Puts jumps at the level's ledges and gaps, and works out where characters can walk with them.</summary>
    /// <returns>How many jumps were made.</returns>
    public int GenerateJumps()
    {
        (TagDocument navmesh, int count, _) = Importer.GenerateJumps(_workspace, _document);
        navmesh.Save();
        return count;
    }

    /// <summary>Marks where each kind of crate in the level can be vaulted, mounted and hoisted onto, on its model.</summary>
    public ImportResult GenerateCrateMarkers() => Importer.GenerateCrateMarkers(_workspace.Library, "level");

    /// <summary>The scenario as it has been built so far.</summary>
    public ScenarioTag Scenario => (ScenarioTag)_document.Slot.Tag;

    /// <summary>Makes the level ready to run, after checking that nothing is wrong with it.</summary>
    public Level Load()
    {
        Assert.Empty(_workspace.Library.ValidateAll());
        return Level.Load(_document.Slot);
    }

    /// <summary>Starts the level. The world lasts as long as this does.</summary>
    public World Start(Level? level = null, ulong seed = 0, Difficulty difficulty = Difficulty.Normal)
    {
        var output = new TextScriptOutput(Log);
        var world = new World(level ?? Load(), output, seed, difficulty);
        output.World = world;
        _worlds.Add(world);
        return world;
    }

    /// <summary>The live object made from a named placement, or the first actor of a named squad.</summary>
    public ObjectData Find(World world, string name) => world.Objects.Get(FindHandle(world, name));

    public DatumHandle FindHandle(World world, string name)
    {
        SquadInfo? squad = world.Level.Encounters.SelectMany(encounter => encounter.Squads)
            .FirstOrDefault(squad => squad.Source.Name == name);
        int placement = squad is not null
            ? squad.Members[0]
            : Enumerable.Range(0, world.Level.Placements.Length).First(i => world.Level.Placements[i].Name == name);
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
