using Engine.Core.Importing;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Editor;

/// <summary>Something an editor has to tell its user, for a list of such things.</summary>
public sealed record EditorMessage(string Text, bool IsError = false);

/// <summary>
/// Keeps an editor's tags in step with what other programs do. A tag file that was
/// moved, renamed or deleted is followed. A tag that another program saved is read
/// again. A model or an animation graph whose source file changed, as when Blender
/// writes it, is imported again. Call <see cref="Follow"/> about once a second.
/// </summary>
/// <remarks>
/// Tags are only changed between frames of an editor that runs no level, or between
/// ticks of one that does (Law 1). A tag with unsaved changes is never touched.
/// </remarks>
public sealed class TagFollower(TagWorkspace workspace)
{
    /// <summary>A source written this recently may still be being written, so it is left for the next look.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(500);

    private readonly Dictionary<string, long> _sources = [];

    /// <summary>Looks for changes and takes them in.</summary>
    /// <returns>What was done, and what could not be.</returns>
    public List<EditorMessage> Follow()
    {
        // Files that moved come first, so that a tag whose file is elsewhere is not taken for one that was deleted.
        List<EditorMessage> messages = Describe(workspace.FollowFiles(), "on disk");
        foreach (TagSlot slot in workspace.ReloadChanged())
        {
            messages.Add(slot.State == TagState.Loaded
                ? new EditorMessage($"Reloaded {slot.Path}.")
                : new EditorMessage($"{slot.Path} changed and could not be read. {slot.LoadIssues.FirstOrDefault()}", IsError: true));
        }

        long settled = DateTime.UtcNow.Ticks - Settle.Ticks;
        foreach (TagSlot slot in workspace.Library.ListLoaded())
        {
            if (Importer.FindSource(workspace.Library, slot.Tag) is not string source)
            {
                continue;
            }

            long stamp = FindStamp(source);
            if (!_sources.TryGetValue(slot.Path, out long seen))
            {
                // The first sight of it. Only a change from now on counts.
                _sources.Add(slot.Path, stamp);
            }
            else if (stamp != seen && stamp < settled)
            {
                messages.AddRange(ImportAgain(slot.Path));
            }
        }

        return messages;
    }

    /// <summary>Puts what moving tags did into words.</summary>
    /// <param name="where">Said after "moved", such as <c>on disk</c> for a move another program made. Empty for one made here.</param>
    public static List<EditorMessage> Describe(TagMoveResult result, string where = "")
    {
        var messages = new List<EditorMessage>();
        string moved = where.Length == 0 ? "Moved" : $"Moved {where}:";
        if (result.Moved.Count is > 0 and <= 5)
        {
            messages.AddRange(result.Moved.Select(move => new EditorMessage($"{moved} {move.From} to {move.To}.")));
        }
        else if (result.Moved.Count > 5)
        {
            messages.Add(new EditorMessage($"{moved} {result.Moved.Count} tags, {result.Moved[0].From} to {result.Moved[0].To} and so on."));
        }

        if (result.Rewritten.Count > 0)
        {
            string names = string.Join(", ", result.Rewritten.Take(5)) + (result.Rewritten.Count > 5 ? " and more" : "");
            messages.Add(new EditorMessage($"Saved {result.Rewritten.Count} {(result.Rewritten.Count == 1 ? "tag" : "tags")} with the new {(result.Moved.Count == 1 ? "path" : "paths")}: {names}."));
        }

        messages.AddRange(result.Notes.Select(note => new EditorMessage(note)));
        messages.AddRange(result.Problems.Select(problem => new EditorMessage(problem, IsError: true)));
        return messages;
    }

    /// <summary>Imports a model or an animation graph again from its source, unless it has unsaved changes.</summary>
    /// <returns>What happened, with anything the importer left out or changed.</returns>
    public List<EditorMessage> ImportAgain(string path)
    {
        TagLibrary library = workspace.Library;
        if (library.Load(path) is { State: TagState.Loaded } slot && Importer.FindSource(library, slot.Tag) is string source)
        {
            // Whatever happens next, this version of the source has been dealt with.
            _sources[path] = FindStamp(source);
        }

        if (workspace.Documents.FirstOrDefault(document => document.Path == path) is { IsDirty: true })
        {
            return [new EditorMessage(
                $"{path} has unsaved changes, so its source was not imported. Save it or undo them, then press Import again.", IsError: true)];
        }

        try
        {
            ImportResult result = Importer.ImportAgain(library, path);
            workspace.Accept(result.Tags);
            return
            [
                new EditorMessage($"Imported {path} again from its source."),
                .. result.Warnings.Select(warning => new EditorMessage($"{path}: {warning}")),
            ];
        }
        catch (ImportException exception)
        {
            return [new EditorMessage($"{path} was not imported. {exception.Message}", IsError: true)];
        }
    }

    /// <summary>When a source was last written: a file, or the newest file in a folder. The rename file beside it counts too.</summary>
    private static long FindStamp(string source)
    {
        try
        {
            if (Directory.Exists(source))
            {
                return Directory.GetFiles(source).Select(file => File.GetLastWriteTimeUtc(file).Ticks).DefaultIfEmpty(0).Max();
            }

            string renames = Path.Combine(Path.GetDirectoryName(source)!, Importer.RenameFile);
            return Math.Max(File.GetLastWriteTimeUtc(source).Ticks, File.Exists(renames) ? File.GetLastWriteTimeUtc(renames).Ticks : 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
