namespace Engine.Core.Tags.Editing;

/// <summary>
/// Taking tags out of the tags folder. Nothing is destroyed: each file goes to a
/// folder beside the tags folder, from where it can be put back by hand. A tag that
/// another tag still refers to stays, so that nothing is left pointing at nothing.
/// Only an editor does this, and never while a level runs (Law 1).
/// </summary>
public sealed partial class TagWorkspace
{
    /// <summary>The folder, beside the tags folder, that deleted tags are moved to.</summary>
    public const string DeletedFolder = "deleted_tags";

    /// <summary>
    /// Works out what giving a tag, or a folder, another name means for each tag. A tag keeps its kind and its
    /// folder, and a folder keeps its place and everything in it. The result goes to <see cref="Move"/>.
    /// </summary>
    /// <param name="from">A tag such as <c>objects/crate/crate.model</c>, or a folder such as <c>objects/crate</c>.</param>
    /// <param name="name">The new name alone, such as <c>box</c>: no folder and no kind.</param>
    /// <param name="error">Why it cannot have that name, or null.</param>
    public List<TagMove>? PlanRename(string from, string name, out string? error)
    {
        error = null;
        name = name.Trim();
        if (name.Length == 0 || name.IndexOfAny(['/', '\\', '.']) >= 0)
        {
            error = "A name is one word or several joined by underscores: no folders, and no dot.";
            return null;
        }

        string folder = from.Contains('/') ? from[..(from.LastIndexOf('/') + 1)] : "";
        List<TagMove> moves;
        if (Library.Exists(from))
        {
            // A tag: the same folder and kind, with the new name between.
            moves = [new TagMove(from, folder + name + from[from.IndexOf('.', folder.Length)..])];
        }
        else
        {
            string inside = from + "/";
            moves = [.. ListPaths().Where(path => path.StartsWith(inside, StringComparison.Ordinal)).Select(path => new TagMove(path, folder + name + "/" + path[inside.Length..]))];
        }

        moves.RemoveAll(move => move.From == move.To);
        if (moves.Count == 0)
        {
            error = Library.Exists(from) ? "That is the name it has." : $"There are no tags in {from}, or that is the name it has.";
            return null;
        }

        return moves;
    }

    /// <summary>Works out what moving several tags and folders into one folder means for each tag. Anything already there is left out.</summary>
    /// <param name="error">Why one of them cannot be moved there, or null.</param>
    public List<TagMove>? PlanMoves(IEnumerable<string> froms, string toFolder, out string? error)
    {
        error = null;
        var moves = new List<TagMove>();
        foreach (string from in froms.Order(StringComparer.Ordinal))
        {
            if (PlanMove(from, toFolder, out string? problem) is not List<TagMove> some)
            {
                // One that is already in that folder is no reason to stop the rest.
                if (from.Contains('/') ? from[..from.LastIndexOf('/')] == toFolder : toFolder.Length == 0)
                {
                    continue;
                }

                error = problem;
                return null;
            }

            moves.AddRange(some.Where(move => !moves.Exists(had => had.From == move.From)));
        }

        if (moves.Count == 0)
        {
            error = "They are all there already.";
            return null;
        }

        return moves;
    }

    /// <summary>The tags, other than these, that refer to any of these. They are what stops a delete.</summary>
    public List<string> FindReferrers(IReadOnlyList<string> paths)
    {
        Library.LoadAll();
        HashSet<TagSlot> going = [.. paths.Select(Library.FindInMemory).OfType<TagSlot>()];
        return [.. Library.Slots.Where(slot => !going.Contains(slot) && TagLibrary.Refers(slot, going)).Select(slot => slot.Path).Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Deletes tags: each file, with its data file, is moved out of the tags folder
    /// into <see cref="DeletedFolder"/>, under the path it had. One that is open is
    /// closed, whatever was typed in it. Nothing is done if any other tag refers to one
    /// of them, or if a file cannot be moved.
    /// </summary>
    /// <param name="error">Why nothing was deleted, or null.</param>
    /// <returns>What was done, or null if nothing was.</returns>
    public TagMoveResult? Delete(IReadOnlyList<string> paths, out string? error)
    {
        // Take in what other programs have saved first, so that what refers to what is as it is on disk.
        ReloadChanged();
        Library.LoadAll();
        error = null;
        var slots = new List<TagSlot>();
        foreach (string path in paths.Distinct(StringComparer.Ordinal))
        {
            if (Library.FindInMemory(path) is not TagSlot slot || !Library.Exists(path))
            {
                error = $"There is no tag at {path}.";
                return null;
            }

            slots.Add(slot);
        }

        List<string> referrers = FindReferrers([.. slots.Select(slot => slot.Path)]);
        if (referrers.Count > 0)
        {
            error = $"{(slots.Count == 1 ? slots[0].Path + " is" : "Some of these are")} still used by {string.Join(", ", referrers.Take(5))}"
                + $"{(referrers.Count > 5 ? $" and {referrers.Count - 5} more" : "")}. Change {(referrers.Count == 1 ? "that" : "those")} first.";
            return null;
        }

        string bin = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Library.Folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))!, DeletedFolder);
        var done = new List<TagSlot>();
        try
        {
            foreach (TagSlot slot in slots)
            {
                Library.MoveFilesOut(slot.Path, Path.Combine(bin, slot.Path));
                done.Add(slot);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Put back what had gone, so that it is all or nothing.
            string failed = slots[done.Count].Path;
            foreach (TagSlot slot in done)
            {
                try
                {
                    Library.MoveFilesIn(Path.Combine(bin, slot.Path), slot.Path);
                }
                catch (Exception undo) when (undo is IOException or UnauthorizedAccessException)
                {
                    error = $"{slot.Path} could not be put back: it is in {DeletedFolder}. ";
                }
            }

            error = $"{error}{failed} could not be deleted, so nothing was. {exception.Message}";
            return null;
        }

        var result = new TagMoveResult();
        foreach (TagSlot slot in slots)
        {
            if (_documents.Find(open => open.Slot == slot) is TagDocument document)
            {
                _documents.Remove(document);
            }

            Library.Reload(slot);
            Library.RemoveEmptyFolders(slot.Path);
            result.Notes.Add($"{slot.Path} was moved to {DeletedFolder}.");
        }

        // What is on disk now is what this program made it, not something to follow.
        _files = null;
        return result;
    }
}
