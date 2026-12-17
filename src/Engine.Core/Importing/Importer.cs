using System.Text;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

/// <summary>A source file could not be imported. The message is meant for the person importing it.</summary>
public sealed class ImportException(string message) : Exception(message);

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

    /// <summary>Imports a glTF or GLB model, along with any images it uses.</summary>
    /// <inheritdoc cref="ImportBitmap"/>
    public static ImportResult ImportModel(
        TagLibrary library, string file, string tagName, string sourceName, bool fresh = false)
    {
        var importer = new Importer(library, fresh);
        importer.WriteModel(file, tagName, sourceName);
        return new ImportResult(importer._written, importer._warnings);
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
    private TagDocument OpenOrCreate(string path)
    {
        TagDocument? document = _workspace.Open(path, out _);
        if (document is not null)
        {
            return document;
        }

        document = _workspace.Create(path, out string? error);
        if (document is null && _workspace.Library.Load(path) is { State: TagState.Invalid } damaged)
        {
            throw new ImportException($"{damaged.LoadIssues[0]} Fix or delete it, then import again.");
        }

        return document ?? throw new ImportException($"Cannot create the tag '{path}'. {error}");
    }

    private void Save(TagDocument document, Tag tag)
    {
        document.Edit(tag);
        List<TagIssue> issues = TagValidator.Validate(document.Slot);
        if (issues.Count > 0)
        {
            throw new ImportException($"The result would not be a valid tag. {issues[0]}");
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
