using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Editor;

/// <summary>An object placed in the level, whether or not it exists right now.</summary>
/// <param name="Block">The block of the scenario it is in, such as <c>crates</c>.</param>
public readonly record struct PlacedObject(string Block, int Index);

/// <summary>
/// A level that is open for editing and running at the same time. Everything here
/// changes the scenario tag; the running world then catches up. Knows nothing
/// about windows or the mouse.
/// </summary>
public sealed class LevelEditor
{
    /// <summary>Player starts are placed like objects, but nothing is ever made from them.</summary>
    private const string StartBlock = "player_starts";

    /// <summary>In the same order as the running level's placements.</summary>
    private static readonly (string Type, string Block, string Palette)[] Kinds =
    [
        ("scenery", "scenery", "scenery_palette"),
        ("crate", "crates", "crate_palette"),
        ("biped", "bipeds", "biped_palette"),
        ("weapon", "weapons", "weapon_palette"),
    ];

    private readonly IScriptOutput _output;
    private readonly Dictionary<PlacedObject, int> _placements = [];
    private PlacedObject[] _placed = [];
    private string _scriptErrors = "";
    private Tag _applied;

    /// <param name="document">A scenario tag that is open in a workspace.</param>
    public LevelEditor(TagDocument document, IScriptOutput output)
    {
        Document = document;
        _output = output;
        _applied = document.Slot.Tag;
        World = new World(LoadLevel(), output);
        Clock = new WorldClock(World);
    }

    public TagDocument Document { get; }

    public World World { get; }

    public WorldClock Clock { get; }

    /// <summary>Levels open paused, so that nothing moves before you have looked at it.</summary>
    public bool IsRunning { get; set; }

    public PlacedObject? Selection { get; set; }

    /// <summary>The tag types that can be placed in a level.</summary>
    public static IEnumerable<string> PlaceableTypes => Kinds.Select(kind => kind.Type);

    private TagStructDefinition Definition => Document.Slot.Definition.Struct;

    /// <summary>Applies any edits to the running world, then lets time pass if it is running.</summary>
    /// <param name="readInput">Called once per tick for what the player is doing. Null if nobody is playing.</param>
    public void Update(float seconds, Func<PlayerInput>? readInput = null)
    {
        ApplyEdits();
        if (IsRunning)
        {
            Clock.Advance(seconds, readInput);
        }
    }

    /// <summary>
    /// Puts the player in control of the selected biped, or failing that, their own.
    /// With neither, makes one for them, so that any level can be tried out anywhere.
    /// </summary>
    /// <param name="where">Where to make one, if it comes to that.</param>
    /// <returns>Why nobody could be possessed, or null.</returns>
    public string? Possess(Vector3 where, Quaternion facing)
    {
        ApplyEdits();
        if (Selection is PlacedObject placed && FindLive(placed) is { IsNone: false } selected
            && World.Objects.Get(selected).Type == ObjectType.Biped)
        {
            World.Player.Possess(selected);
            return null;
        }

        if (!World.Player.Biped.IsNone)
        {
            return null;
        }

        if (World.Level.Scenario.Player.Slot is not TagSlot player)
        {
            return "Select a biped to possess, or choose the level's player in Lifeworker.";
        }

        DatumHandle made = World.Objects.Create(World.Level.FindDefinition(player), where, facing);
        if (made.IsNone)
        {
            return "There is no room for another biped.";
        }

        World.Player.Possess(made);
        return null;
    }

    /// <summary>Runs a single tick.</summary>
    public void Step()
    {
        ApplyEdits();
        World.Update();
        Clock.Jump();
    }

    /// <summary>Starts the level again, with every object back in its starting place.</summary>
    public void Reset()
    {
        _applied = Document.Slot.Tag;
        World.Reset(LoadLevel(), 0);
        Clock.Jump();
    }

    /// <summary>Everything placed in the level, with a description of each.</summary>
    public IEnumerable<(PlacedObject Placed, string Name)> ListObjects()
    {
        foreach ((_, string blockName, string paletteName) in Kinds)
        {
            ITagBlock block = GetBlock(blockName);
            for (int i = 0; i < block.Count; i++)
            {
                var item = (IPlacement)block[i];
                string type = GetPaletteSlot(paletteName, item.Palette)?.Path ?? "(nothing chosen)";
                yield return (new PlacedObject(blockName, i), item.Name.Length > 0 ? $"{item.Name} - {type}" : type);
            }
        }

        for (int i = 0; i < GetBlock(StartBlock).Count; i++)
        {
            yield return (new PlacedObject(StartBlock, i), $"player start {i + 1}");
        }
    }

    /// <summary>True for things that only mark a place, and never exist in the running level.</summary>
    public static bool IsMarker(PlacedObject placed) => placed.Block == StartBlock;

    /// <summary>The live object made from a placement, or none if it has been removed or has nothing chosen.</summary>
    public DatumHandle FindLive(PlacedObject placed) => _placements.TryGetValue(placed, out int placement)
        ? World.Objects.FindPlaced(placement)
        : DatumHandle.None;

    /// <summary>The placement a live object came from, or null if a script made it.</summary>
    public PlacedObject? FindPlaced(DatumHandle handle)
    {
        int placement = World.Objects.Get(handle).Placement;
        return placement < 0 ? null : _placed[placement];
    }

    /// <summary>Where the selected object is now, and its size. If it does not exist, where it will start.</summary>
    public (Vector3 Position, Quaternion Rotation, Vector3 Size)? GetSelected()
    {
        if (Selection is not PlacedObject placed || GetElement(placed) is not TagStruct element)
        {
            return null;
        }

        DatumHandle handle = FindLive(placed);
        if (!handle.IsNone)
        {
            (Vector3 position, Quaternion rotation) = Clock.GetTransform(handle);
            return (position, rotation, ((IAppearance)World.Objects.GetDefinition(handle)).Size);
        }

        var item = (IPlacement)element;
        TagSlot? what = IsMarker(placed)
            ? World.Level.Scenario.Player.Slot
            : GetPaletteSlot(Kinds.First(kind => kind.Block == placed.Block).Palette, item.Palette);
        return (item.Position, Angles.ToQuaternion(item.Rotation), (what?.Tag as IAppearance)?.Size ?? Vector3.One);
    }

    /// <summary>Gives the selected object a new starting place. If it exists, it goes there now as well.</summary>
    /// <param name="continues">True to undo this together with the last move, as when dragging.</param>
    public void MoveSelected(Vector3 position, Quaternion rotation, bool continues)
    {
        if (Selection is not PlacedObject placed || GetElement(placed) is not TagStruct element)
        {
            return;
        }

        // Keep angles that already mean the same thing, so that moving an object never rewrites its rotation.
        Vector3 angles = ((IPlacement)element).Rotation;
        if (MathF.Abs(Quaternion.Dot(Angles.ToQuaternion(angles), Quaternion.Normalize(rotation))) < 0.9999999f)
        {
            angles = Round(Angles.FromQuaternion(rotation), 2);
        }

        TagField field = GetField(placed.Block);
        TagStructDefinition structure = field.Element!;
        element = TagEdits.Set(structure, element, "position", Round(position, 3));
        element = TagEdits.Set(structure, element, "rotation", angles);
        ITagBlock block = TagEdits.Replace(GetBlock(placed.Block), placed.Index, element);
        Document.Edit((Tag)Definition.With(Document.Slot.Tag, field, block), continues);
    }

    /// <summary>Places a new object and selects it. Adds its tag to the level's palette if needed.</summary>
    /// <returns>Why it could not be placed, or null.</returns>
    public string? Place(TagSlot what, Vector3 position)
    {
        (_, string blockName, string paletteName) = Kinds.First(kind => kind.Type == what.Definition.Name);
        Tag tag = Document.Slot.Tag;
        TagField paletteField = GetField(paletteName);
        var palette = (ITagBlock)paletteField.Get(tag);
        int entry = 0;
        while (entry < palette.Count && GetPaletteSlot(paletteName, entry) != what)
        {
            entry++;
        }

        if (entry == palette.Count)
        {
            if (palette.Count == paletteField.MaxCount)
            {
                return $"The level already uses {palette.Count} kinds of {what.Definition.Name}, which is the most allowed.";
            }

            TagField reference = paletteField.Element!.Fields.Single();
            TagStruct added = paletteField.Element.With(paletteField.Element.Create(), reference, reference.MakeReference(what));
            tag = (Tag)Definition.With(tag, paletteField, TagEdits.Insert(paletteField, palette, entry, added));
        }

        TagField field = GetField(blockName);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "palette", entry);
        element = TagEdits.Set(field.Element!, element, "position", Round(position, 3));
        return Add(tag, field, GetBlock(blockName).Count, element);
    }

    /// <summary>Adds a place for the player to start, and selects it.</summary>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceStart(Vector3 position, float yaw)
    {
        TagField field = GetField(StartBlock);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "position", Round(position, 3));
        element = TagEdits.Set(field.Element!, element, "rotation", Round(new Vector3(yaw, 0, 0), 1));
        return Add(Document.Slot.Tag, field, GetBlock(StartBlock).Count, element);
    }

    /// <summary>Copies the selected object and selects the copy.</summary>
    /// <returns>Why it could not be copied, or null.</returns>
    public string? DuplicateSelected()
    {
        if (Selection is not PlacedObject placed || GetElement(placed) is not TagStruct element)
        {
            return null;
        }

        // Names must be different, so the copy starts without one.
        TagField field = GetField(placed.Block);
        Vector3 position = ((IPlacement)element).Position;
        if (!IsMarker(placed))
        {
            element = TagEdits.Set(field.Element!, element, "name", "");
        }

        element = TagEdits.Set(field.Element!, element, "position", position + new Vector3(0.5f, 0, 0.5f));
        return Add(Document.Slot.Tag, field, placed.Index + 1, element);
    }

    public void DeleteSelected()
    {
        if (Selection is PlacedObject placed && GetElement(placed) is not null)
        {
            TagField field = GetField(placed.Block);
            Document.Edit((Tag)Definition.With(
                Document.Slot.Tag, field, TagEdits.Remove(GetBlock(placed.Block), placed.Index)));
            Selection = null;
        }
    }

    /// <summary>The scenario element for a placement, or null if it no longer exists, such as after an undo.</summary>
    public TagStruct? GetElement(PlacedObject placed)
    {
        ITagBlock block = GetBlock(placed.Block);
        return placed.Index < block.Count ? block[placed.Index] : null;
    }

    private string? Add(Tag tag, TagField field, int index, TagStruct element)
    {
        int total = Kinds.Sum(kind => GetBlock(kind.Block).Count);
        var block = (ITagBlock)field.Get(tag);
        if (block.Count == field.MaxCount || (field.Name != StartBlock && total == GameState.MaxObjects))
        {
            return $"The level is full. It can hold {field.MaxCount} {field.Label.ToLowerInvariant()}, "
                + $"and {GameState.MaxObjects} objects in all.";
        }

        Document.Edit((Tag)Definition.With(tag, field, TagEdits.Insert(field, block, index, element)));
        Selection = new PlacedObject(field.Name, index);
        return null;
    }

    private void ApplyEdits()
    {
        if (_applied == Document.Slot.Tag)
        {
            return;
        }

        _applied = Document.Slot.Tag;
        Level next = LoadLevel();
        if (World.Tick == 0)
        {
            // Nothing has happened yet, so this is the same as having opened the edited level.
            World.Reset(next, 0);
        }
        else if (!World.Edit(next))
        {
            _output.Print(next.ScriptErrors.IsEmpty
                ? "The scripts started again, because of that edit."
                : "The scripts have stopped until that is fixed.");
        }

        Clock.Jump();
    }

    private Level LoadLevel()
    {
        Level level = Level.Load(Document.Slot);

        // Levels are loaded again on every step of a drag, so only mention what is new.
        string errors = string.Join('\n', level.ScriptErrors);
        if (errors != _scriptErrors)
        {
            _scriptErrors = errors;
            foreach (ScriptError error in level.ScriptErrors)
            {
                _output.Error("the level's script", error.Line, error.Message);
            }
        }

        FindPlacements(level);
        return level;
    }

    /// <summary>
    /// Lines up the running level's placements with the scenario's. They are in the
    /// same order, but the level leaves out any that have nothing chosen.
    /// </summary>
    private void FindPlacements(Level level)
    {
        _placed = new PlacedObject[level.Placements.Length];
        _placements.Clear();
        int next = 0;
        foreach ((_, string blockName, _) in Kinds)
        {
            ITagBlock block = GetBlock(blockName);
            for (int i = 0; i < block.Count && next < _placed.Length; i++)
            {
                if (level.Placements[next].Source == block[i])
                {
                    _placed[next] = new PlacedObject(blockName, i);
                    _placements.Add(_placed[next], next);
                    next++;
                }
            }
        }
    }

    private TagField GetField(string name) => Definition.Fields.First(field => field.Name == name);

    private ITagBlock GetBlock(string name) => (ITagBlock)GetField(name).Get(Document.Slot.Tag);

    private TagSlot? GetPaletteSlot(string paletteName, int entry)
    {
        TagField field = GetField(paletteName);
        var palette = (ITagBlock)field.Get(Document.Slot.Tag);
        return entry >= 0 && entry < palette.Count
            ? ((ITagReference)field.Element!.Fields.Single().Get(palette[entry])).Slot
            : null;
    }

    /// <summary>Keeps saved numbers short. Adding zero turns "-0" into "0".</summary>
    private static Vector3 Round(Vector3 value, int digits) => Vector3.Zero
        + new Vector3(MathF.Round(value.X, digits), MathF.Round(value.Y, digits), MathF.Round(value.Z, digits));
}
