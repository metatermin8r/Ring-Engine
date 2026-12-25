using System.Text;
using Engine.Core.Importing;

namespace Engine.Core.Tags.Editing;

/// <summary>One tag going from one path to another.</summary>
public sealed record TagMove(string From, string To);

/// <summary>What moving tags did, for an editor to tell its user.</summary>
public sealed class TagMoveResult
{
    /// <summary>The tags that are now somewhere else.</summary>
    public List<TagMove> Moved { get; } = [];

    /// <summary>The tags that were saved again so that they name the new paths.</summary>
    public List<string> Rewritten { get; } = [];

    /// <summary>Other things worth knowing.</summary>
    public List<string> Notes { get; } = [];

    /// <summary>What went wrong, or is now wrong.</summary>
    public List<string> Problems { get; } = [];

    public bool IsEmpty => Moved.Count == 0 && Rewritten.Count == 0 && Notes.Count == 0 && Problems.Count == 0;
}

/// <summary>
/// Moving tags, and keeping up when another program moves or deletes them. A tag
/// refers to another by its path, so when one moves, every tag that refers to it has
/// to be saved again. Only an editor does this, and never while a level runs (Law 1).
/// </summary>
public sealed partial class TagWorkspace
{
    /// <summary>The kinds of tag a level's script names by path, in quotes.</summary>
    private static readonly string[] NamedByScripts = ["sound", "sound_looping", "animation_graph"];

    /// <summary>How big each tag file was, and when it was written, the last time <see cref="FollowFiles"/> looked.</summary>
    private Dictionary<string, (long Length, long Written)>? _files;

    /// <summary>The files that were new the last time it looked. A move that copies first and deletes after takes two looks to finish.</summary>
    private HashSet<string> _newLately = [];

    // ---- Moving them here ----

    /// <summary>Works out what moving a tag, or a folder with everything in it, into a folder means for each tag.</summary>
    /// <param name="from">A tag such as <c>objects/crate/crate.model</c>, or a folder such as <c>objects/crate</c>.</param>
    /// <param name="toFolder">The folder it goes into, such as <c>objects/props</c>. Empty for the tags folder itself.</param>
    /// <param name="error">Why it cannot be moved there, or null.</param>
    public List<TagMove>? PlanMove(string from, string toFolder, out string? error)
    {
        error = null;
        string name = from[(from.LastIndexOf('/') + 1)..];
        string parent = from.Length > name.Length ? from[..^(name.Length + 1)] : "";
        string target = toFolder.Length == 0 ? name : $"{toFolder}/{name}";
        if (parent == toFolder)
        {
            error = $"{from} is already in that folder.";
            return null;
        }

        if (from.Contains('.', StringComparison.Ordinal))
        {
            return [new TagMove(from, target)];
        }

        if (toFolder == from || toFolder.StartsWith(from + "/", StringComparison.Ordinal))
        {
            error = "A folder cannot be moved into itself.";
            return null;
        }

        List<TagMove> moves = [.. ListPaths()
            .Where(path => path.StartsWith(from + "/", StringComparison.Ordinal))
            .Select(path => new TagMove(path, target + path[from.Length..]))];
        error = moves.Count == 0 ? $"There are no tags in {from}." : null;
        return moves.Count == 0 ? null : moves;
    }

    /// <summary>
    /// The open tags with unsaved changes that a move would write to disk: the ones
    /// moving, and the ones that refer to them. They have to be saved before it.
    /// </summary>
    public List<TagDocument> FindUnsaved(IReadOnlyList<TagMove> moves)
    {
        Library.LoadAll();
        HashSet<TagSlot> moving = [.. moves.Select(move => Library.FindInMemory(move.From)).OfType<TagSlot>()];
        return [.. _documents.Where(document => document.IsDirty && (moving.Contains(document.Slot) || TagLibrary.Refers(document.Slot, moving)))];
    }

    /// <summary>How many tags that are not moving refer to ones that are, and so will be saved again.</summary>
    public int CountReferrers(IReadOnlyList<TagMove> moves)
    {
        Library.LoadAll();
        HashSet<TagSlot> moving = [.. moves.Select(move => Library.FindInMemory(move.From)).OfType<TagSlot>()];
        return Library.Slots.Count(slot => !moving.Contains(slot) && TagLibrary.Refers(slot, moving));
    }

    /// <summary>
    /// Moves tags to new paths: their files, their data files, and every reference to
    /// them in every other tag, which are saved again. Open tags stay open. It is all
    /// checked first, and if a file cannot be moved the ones already moved are put
    /// back, so that nothing is left half-moved.
    /// </summary>
    /// <param name="error">Why nothing was moved, or null.</param>
    /// <returns>What was done, or null if nothing was.</returns>
    public TagMoveResult? Move(IReadOnlyList<TagMove> moves, out string? error)
    {
        // Take in what other programs have saved first, so that nothing of theirs is written over.
        ReloadChanged();
        Library.LoadAll();
        error = Check(moves);
        if (error is not null)
        {
            return null;
        }

        List<TagSlot> slots = [.. moves.Select(move => Library.FindInMemory(move.From)!)];
        HashSet<TagSlot> moving = [.. slots];
        List<TagSlot> toSave = [.. Library.Slots.Where(slot => TagLibrary.Refers(slot, moving)).OrderBy(slot => slot.Path, StringComparer.Ordinal)];
        if (_documents.Find(document => document.IsDirty && (moving.Contains(document.Slot) || toSave.Contains(document.Slot))) is TagDocument unsaved)
        {
            error = $"{unsaved.Path} has unsaved changes. Save it first.";
            return null;
        }

        if (toSave.Find(Library.IsChangedOnDisk) is TagSlot busy)
        {
            error = $"{busy.Path} was just changed by another program. Try again in a moment.";
            return null;
        }

        // The files.
        var done = new List<TagMove>();
        try
        {
            foreach (TagMove move in moves)
            {
                Library.MoveFiles(move.From, move.To);
                done.Add(move);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            string failed = moves[done.Count].From;
            for (int i = done.Count - 1; i >= 0; i--)
            {
                try
                {
                    Library.MoveFiles(done[i].To, done[i].From);
                    Library.RemoveEmptyFolders(done[i].To);
                }
                catch (Exception undo) when (undo is IOException or UnauthorizedAccessException)
                {
                    error = $"{done[i].To} could not be put back. ";
                }
            }

            error = $"{error}{failed} could not be moved, so nothing was. {exception.Message}";
            return null;
        }

        // The tags in memory. Whatever refers to them holds their slots, so it follows by itself.
        var result = new TagMoveResult();
        var stale = new HashSet<TagSlot>();
        for (int i = 0; i < moves.Count; i++)
        {
            if (Library.Repath(slots[i], moves[i].To) is TagSlot missing)
            {
                stale.Add(missing);
            }

            Library.RemoveEmptyFolders(moves[i].From);
            result.Moved.Add(moves[i]);
        }

        RenameInScripts(result, toSave);

        // On disk, whatever refers to them still names the old paths. Saving writes the new ones.
        foreach (TagSlot slot in toSave)
        {
            SaveAfterMove(slot, result);
        }

        // Tags that named one of the new paths before anything was there now have something to find.
        if (stale.Count > 0)
        {
            foreach (TagSlot slot in Library.Slots.Where(slot => TagLibrary.Refers(slot, stale)).ToList())
            {
                ReadAgainUnlessUnsaved(slot);
            }
        }

        // What is on disk now is what this program made it, not something to follow.
        _files = null;
        return result;
    }

    private string? Check(IReadOnlyList<TagMove> moves)
    {
        var targets = new HashSet<string>(StringComparer.Ordinal);
        foreach (TagMove move in moves)
        {
            if (!Library.IsValidPath(move.To))
            {
                return $"'{move.To}' is not a tag name. Use lower case letters, digits and underscores, with / between folders.";
            }

            if (Path.GetExtension(move.From) != Path.GetExtension(move.To))
            {
                return $"{move.From} cannot become a different type of tag.";
            }

            if (!Library.Exists(move.From))
            {
                return _documents.Exists(document => document.Path == move.From)
                    ? $"{move.From} has never been saved. Save it first."
                    : $"{move.From} is not there to move.";
            }

            if (!targets.Add(move.To) || Library.Exists(move.To) || File.Exists(Path.Combine(Library.Folder, move.To + ".data"))
                || Library.FindInMemory(move.To) is { State: TagState.Loaded } || _documents.Exists(document => document.Path == move.To))
            {
                return $"{move.To} already exists.";
            }
        }

        return moves.Count == 0 ? "There is nothing to move." : null;
    }

    /// <summary>Writes a tag whose references have new paths. One that cannot be written is opened and left unsaved, so that it can be saved by hand.</summary>
    private void SaveAfterMove(TagSlot slot, TagMoveResult result)
    {
        TagDocument? document = _documents.Find(open => open.Slot == slot);
        try
        {
            if (document is not null)
            {
                document.Save();
            }
            else
            {
                Library.Save(slot);
            }

            result.Rewritten.Add(slot.Path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            document ??= Add(new TagDocument(Library, slot, isNew: false));
            document.MarkUnsaved();
            result.Problems.Add($"{slot.Path} could not be saved, so on disk it still names the old paths. It is open: save it. {exception.Message}");
        }
    }

    private void ReadAgainUnlessUnsaved(TagSlot slot)
    {
        TagDocument? document = _documents.Find(open => open.Slot == slot);
        if (document is { IsDirty: true })
        {
            return;
        }

        if (document is not null)
        {
            document.ReadAgain();
        }
        else
        {
            Library.Reload(slot);
        }
    }

    /// <summary>
    /// A level's script names sounds, looping sounds and animation graphs by path, in
    /// quotes. When one of those moves, the path is changed in the level's copy of the
    /// script and in the script's source file, so that the level still loads and the
    /// next import agrees with it.
    /// </summary>
    private void RenameInScripts(TagMoveResult result, List<TagSlot> toSave)
    {
        foreach (TagMove move in result.Moved)
        {
            string type = Path.GetExtension(move.To).TrimStart('.');
            (string oldName, string newName) = (Path.ChangeExtension(move.From, null), Path.ChangeExtension(move.To, null));
            if (!NamedByScripts.Contains(type) || oldName == newName)
            {
                continue;
            }

            string quoted = $"\"{oldName}\"";
            foreach (TagSlot slot in Library.Slots.Where(slot => slot.State == TagState.Loaded).OrderBy(slot => slot.Path, StringComparer.Ordinal).ToList())
            {
                if (slot.Tag is not ScenarioTag scenario || !scenario.Script.Contains(quoted, StringComparison.Ordinal))
                {
                    continue;
                }

                if (NamedByScripts.Any(other => Library.Exists($"{oldName}.{other}")))
                {
                    // Another tag that a script could mean by the same words is still there.
                    result.Notes.Add($"{slot.Path}'s script names {quoted}, which could also mean a tag that did not move. It was left alone: check it.");
                    continue;
                }

                var changed = (Tag)TagEdits.Set(
                    slot.Definition.Struct, slot.Tag, "script", scenario.Script.Replace(quoted, $"\"{newName}\"", StringComparison.Ordinal));
                if (_documents.Find(open => open.Slot == slot) is TagDocument document)
                {
                    document.Edit(changed);
                }
                else
                {
                    TagLibrary.Replace(slot, changed);
                }

                if (!toSave.Contains(slot))
                {
                    toSave.Add(slot);
                }

                result.Notes.Add(RenameInSource(scenario.ScriptSource, quoted, $"\"{newName}\"") is string source
                    ? $"{slot.Path}'s script named {quoted}. It now names \"{newName}\", there and in {source}."
                    : $"{slot.Path}'s script named {quoted}. It now names \"{newName}\", but its source file was not found: change it there too before importing the script again.");
            }
        }
    }

    /// <returns>The source file, as it is named in the level, if it was found and changed.</returns>
    private string? RenameInSource(string source, string quoted, string replacement)
    {
        try
        {
            string file = Path.GetFullPath(Path.Combine(Importer.FindDataFolder(Library), source));
            if (source.Length == 0 || !File.Exists(file))
            {
                return null;
            }

            // Written back as it was read, with or without the mark some editors put at the start of a file.
            byte[] bytes = File.ReadAllBytes(file);
            bool hasMark = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
            string text = new UTF8Encoding(false).GetString(bytes.AsSpan(hasMark ? Encoding.UTF8.Preamble.Length : 0));
            if (!text.Contains(quoted, StringComparison.Ordinal))
            {
                return null;
            }

            File.WriteAllText(file, text.Replace(quoted, replacement, StringComparison.Ordinal), new UTF8Encoding(hasMark));
            return source;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    // ---- Keeping up with moves made elsewhere ----

    /// <summary>
    /// Takes in tag files that another program has moved, renamed or deleted, such as
    /// a file manager. Call it about once a second, before <see cref="ReloadChanged"/>.
    ///
    /// A file that is gone, with a new file of the same type, size and time of writing
    /// somewhere else, has moved: the tag in memory moves with it, stays open if it
    /// was open, and every tag that refers to it is saved with the new path. A file
    /// that is just gone was deleted: it is closed if it was open with nothing unsaved.
    /// </summary>
    public TagMoveResult FollowFiles()
    {
        var result = new TagMoveResult();
        Dictionary<string, (long Length, long Written)> now = ScanFiles();
        if (_files is null)
        {
            // The first look, or the first since tags were moved here. Only a change from now on counts.
            (_files, _newLately) = (now, []);
            return result;
        }

        List<string> gone = [.. _files.Keys.Where(path => !now.ContainsKey(path)).Order(StringComparer.Ordinal)];
        HashSet<string> appeared = [.. now.Keys.Where(path => !_files.ContainsKey(path))];
        HashSet<string> candidates = [.. appeared, .. _newLately.Where(now.ContainsKey)];
        var moved = new HashSet<TagSlot>();
        foreach (string old in gone)
        {
            (long Length, long Written) was = _files[old];
            List<string> same = [.. candidates
                .Where(path => now[path] == was && Path.GetExtension(path) == Path.GetExtension(old))
                .Order(StringComparer.Ordinal)];
            if (same.Count > 1)
            {
                // Several files like it: the one that kept its name, if only one did.
                same = [.. same.Where(path => Path.GetFileName(path) == Path.GetFileName(old))];
            }

            if (same.Count == 1 && Adopt(old, same[0]) is TagSlot slot)
            {
                candidates.Remove(same[0]);
                moved.Add(slot);
                result.Moved.Add(new TagMove(old, same[0]));
            }
            else
            {
                NoteDeleted(old, result);
            }
        }

        if (moved.Count > 0)
        {
            // Tags that were never read still name the old paths on disk. Reading them now finds the moved tags.
            Library.LoadAll();
            var toSave = Library.Slots.Where(slot => TagLibrary.Refers(slot, moved)).OrderBy(slot => slot.Path, StringComparer.Ordinal).ToList();
            RenameInScripts(result, toSave);
            foreach (TagSlot slot in toSave)
            {
                // One that another program is writing is left to be read again. One with unsaved changes is saved by its user.
                if (!Library.IsChangedOnDisk(slot) && _documents.Find(open => open.Slot == slot) is not { IsDirty: true })
                {
                    SaveAfterMove(slot, result);
                }
            }

            now = ScanFiles();
            appeared.Clear();
        }

        (_files, _newLately) = (now, appeared);
        return result;
    }

    /// <summary>Makes the tag in memory at one path the tag at another, where its file now is.</summary>
    /// <returns>The tag, or null if this cannot be treated as a move.</returns>
    private TagSlot? Adopt(string old, string path)
    {
        TagSlot? slot = Library.FindInMemory(old);
        TagSlot? there = Library.FindInMemory(path);
        if (slot is null)
        {
            // Nothing had read it yet. Whatever names the old path from now on gets the tag at the new one.
            if ((there ?? Library.Load(path)) is TagSlot found)
            {
                Library.NoteMovedFrom(old, found);
            }

            return there ?? Library.FindInMemory(path);
        }

        if (there is not null)
        {
            // Both are in memory, and other tags may hold either. That is too tangled to call a move.
            return null;
        }

        // A file that moved holds what it held, so a tag that was read keeps what it has, and what can be undone.
        Library.Repath(slot, path);
        if (slot.State != TagState.Loaded)
        {
            ReadAgainUnlessUnsaved(slot);
        }

        return slot;
    }

    private void NoteDeleted(string path, TagMoveResult result)
    {
        if (Library.Exists(path) || Library.FindInMemory(path) is not TagSlot slot)
        {
            return;
        }

        TagDocument? document = _documents.Find(open => open.Slot == slot);
        if (document is { IsDirty: true })
        {
            // What was typed here is all that is left of it.
            document.MarkUnsaved();
            Library.NoteStamp(slot);
            result.Notes.Add($"{path} was deleted on disk. It is still open with your changes: save it to put it back.");
        }
        else
        {
            if (document is not null)
            {
                _documents.Remove(document);
            }

            bool wasLoaded = slot.State == TagState.Loaded;
            Library.Reload(slot);
            if (wasLoaded)
            {
                result.Notes.Add(document is null ? $"{path} was deleted on disk." : $"{path} was deleted on disk, so it was closed.");
            }
        }

        List<string> users = [.. Library.Slots.Where(user => TagLibrary.Refers(user, new HashSet<TagSlot> { slot })).Select(user => user.Path).Order(StringComparer.Ordinal)];
        if (users.Count > 0)
        {
            result.Problems.Add($"{path} is gone, and {users.Count} of the tags that are loaded still refer to it: {string.Join(", ", users.Take(5))}{(users.Count > 5 ? " and more" : "")}.");
        }
    }

    private Dictionary<string, (long Length, long Written)> ScanFiles()
    {
        var files = new Dictionary<string, (long, long)>(StringComparer.Ordinal);
        foreach (string path in Library.ListFiles())
        {
            try
            {
                var file = new FileInfo(Path.Combine(Library.Folder, path));
                if (file.Exists)
                {
                    files[path] = (file.Length, file.LastWriteTimeUtc.Ticks);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Gone between being listed and being looked at. The next look sorts it out.
            }
        }

        return files;
    }
}
