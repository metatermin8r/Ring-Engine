using System.Collections.Immutable;
using System.Text;
using Engine.Core.Scripting;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

/// <summary>A source file could not be imported. The message is meant for the person importing it.</summary>
public sealed class ImportException(string message) : Exception(message)
{
    /// <summary>The mistakes in a script, with their lines, if that is why.</summary>
    public ImmutableArray<ScriptError> ScriptErrors { get; init; } = [];
}

/// <param name="Tags">The tags that were written.</param>
/// <param name="Warnings">Things in the source file that were left out or changed.</param>
public sealed record ImportResult(IReadOnlyList<string> Tags, IReadOnlyList<string> Warnings);

/// <summary>Turns source files into tags. Source files live in /data and are only ever read.</summary>
public sealed partial class Importer
{
    private readonly TagWorkspace _workspace;
    private readonly bool _fresh;
    private readonly List<string> _written = [];
    private readonly List<string> _warnings = [];

    private Importer(TagLibrary library, bool fresh)
    {
        _workspace = new TagWorkspace(library);
        _fresh = fresh;
    }

    /// <summary>Imports a PNG or TGA image.</summary>
    /// <param name="tagName">The tag to write, without its type, such as <c>objects/crate/wood</c>.</param>
    /// <param name="sourceName">How the tag should record where it came from.</param>
    /// <param name="fresh">True to replace settings that were changed by hand, instead of keeping them.</param>
    /// <exception cref="ImportException">The file could not be used.</exception>
    public static ImportResult ImportBitmap(
        TagLibrary library, string file, string tagName, string sourceName, bool fresh = false)
    {
        var importer = new Importer(library, fresh);
        importer.WriteBitmap(ReadFile(file), tagName + ".bitmap", sourceName);
        return new ImportResult(importer._written, importer._warnings);
    }

    /// <summary>Imports a glTF or GLB model, along with any images it uses and its skeleton if it has one.</summary>
    /// <param name="turn">True to turn it to face the other way, false not to, or null to do as the tag from last time says.</param>
    /// <inheritdoc cref="ImportBitmap"/>
    public static ImportResult ImportModel(
        TagLibrary library, string file, string tagName, string sourceName, bool fresh = false, bool? turn = null)
    {
        var importer = new Importer(library, fresh);
        importer.WriteModel(file, tagName, sourceName, turn);
        return new ImportResult(importer._written, importer._warnings);
    }

    /// <summary>Works out where characters can walk in a level, and puts the result in a tag beside it.</summary>
    /// <param name="levelName">The level, without its type, such as <c>levels/demo</c>.</param>
    /// <exception cref="ImportException">It could not be done.</exception>
    public static ImportResult GeneratePathfinding(TagLibrary library, string levelName)
    {
        var importer = new Importer(library, fresh: false);
        if (importer._workspace.Open(levelName + ".scenario", out string? error) is not TagDocument level)
        {
            throw new ImportException(error!);
        }

        (TagDocument navmesh, IReadOnlyList<string> warnings) = GeneratePathfinding(importer._workspace, level);
        importer.Save(navmesh, navmesh.Slot.Tag);
        importer.Save(level, level.Slot.Tag);
        return new ImportResult(importer._written, warnings);
    }

    /// <summary>Does the same for a level that is open in an editor. Nothing is saved.</summary>
    /// <returns>The tag that holds the result, now open in the workspace, and anything that had to be left out.</returns>
    /// <exception cref="ImportException">It could not be done. Nothing was changed.</exception>
    public static (TagDocument Navmesh, IReadOnlyList<string> Warnings) GeneratePathfinding(TagWorkspace workspace, TagDocument level)
    {
        var scenario = (ScenarioTag)level.Slot.Tag;
        string path = scenario.Navmesh.Slot?.Path ?? Path.ChangeExtension(level.Path, "navmesh");
        NavmeshTag baked = NavmeshBaker.Bake(scenario, workspace.Library.Types.Find("navmesh")!, out IReadOnlyList<string> warnings);
        TagDocument document = OpenOrCreate(workspace, path);
        document.Edit(baked);
        if (scenario.Navmesh.IsNone)
        {
            TagField field = level.Slot.Definition.Struct.Fields.First(field => field.Name == "navmesh");
            level.Edit((Tag)level.Slot.Definition.Struct.With(scenario, field, field.MakeReference(document.Slot)));
        }

        return (document, warnings);
    }

    /// <summary>Makes a valid tag name out of a name from a source file. Returns "" if nothing in it can be used.</summary>
    public static string CleanName(string name)
    {
        var result = new StringBuilder();
        foreach (char c in name.ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                result.Append(c);
            }
            else if (result.Length > 0 && result[^1] != '_')
            {
                result.Append('_');
            }
        }

        return result.ToString().TrimEnd('_');
    }

    private static byte[] ReadFile(string file)
    {
        try
        {
            return File.ReadAllBytes(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ImportException($"The file could not be read. {exception.Message}");
        }
    }

    /// <summary>Opens the tag from an earlier import, or starts a new one.</summary>
    private TagDocument OpenOrCreate(string path) => OpenOrCreate(_workspace, path);

    private static TagDocument OpenOrCreate(TagWorkspace workspace, string path)
    {
        TagDocument? document = workspace.Open(path, out _);
        if (document is not null)
        {
            return document;
        }

        document = workspace.Create(path, out string? error);
        if (document is null && workspace.Library.Load(path) is { State: TagState.Invalid } damaged)
        {
            throw new ImportException($"{damaged.LoadIssues[0]} Fix or delete it, then import again.");
        }

        return document ?? throw new ImportException($"Cannot create the tag '{path}'. {error}");
    }

    private void Save(TagDocument document, Tag tag)
    {
        document.Edit(tag);
        if (TagValidator.Validate(document.Slot).Find(issue => issue.IsError) is TagIssue problem)
        {
            throw new ImportException($"The result would not be a valid tag. {problem}");
        }

        try
        {
            document.Save();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ImportException($"{document.Path} could not be written. {exception.Message}");
        }

        _written.Add(document.Path);
    }

    /// <summary>Changes several fields of a tag or block element at once.</summary>
    private static TagStruct Set(
        TagStructDefinition definition, TagStruct instance, params ReadOnlySpan<(string Name, object Value)> values)
    {
        foreach ((string name, object value) in values)
        {
            instance = TagEdits.Set(definition, instance, name, value);
        }

        return instance;
    }
}
