namespace Engine.Core.Tags.Editing;

/// <summary>
/// A tag open for editing. This is the only way to change a tag (Law 1): each
/// edit swaps in a new copy, so undo only has to remember the old ones.
/// Only editors and importers may use this namespace, never simulation code.
/// </summary>
public sealed class TagDocument
{
    private readonly TagLibrary _library;
    private readonly Stack<Tag> _undo = [];
    private readonly Stack<Tag> _redo = [];
    private Tag? _saved;

    internal TagDocument(TagLibrary library, TagSlot slot, bool isNew)
    {
        _library = library;
        Slot = slot;
        _saved = isNew ? null : slot.Tag;
    }

    public TagSlot Slot { get; }

    internal TagLibrary Library => _library;

    public string Path => Slot.Path;

    public bool IsDirty => Slot.Tag != _saved;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <param name="continues">True to undo this together with the previous edit, as when dragging a slider.</param>
    public void Edit(Tag tag, bool continues = false)
    {
        if (tag.GetType() != Slot.Tag.GetType())
        {
            throw new ArgumentException($"{Path} cannot hold a {tag.GetType().Name}.", nameof(tag));
        }

        if (!continues || _undo.Count == 0)
        {
            _undo.Push(Slot.Tag);
        }

        _redo.Clear();
        TagLibrary.Replace(Slot, tag);
    }

    public void Undo() => Step(_undo, _redo);

    public void Redo() => Step(_redo, _undo);

    public void Save()
    {
        _library.Save(Slot);
        _saved = Slot.Tag;
    }

    /// <summary>Makes it count as not saved, because its file is gone or could not be written.</summary>
    internal void MarkUnsaved() => _saved = null;

    /// <summary>Throws away unsaved changes by going back to the file.</summary>
    internal void Discard() => _library.Reload(Slot);

    /// <summary>Reads the file again after another program changed it. There must be no unsaved changes, and nothing is left to undo.</summary>
    internal void ReadAgain()
    {
        _library.Reload(Slot);
        _saved = Slot.State == TagState.Missing ? null : Slot.Tag;
        _undo.Clear();
        _redo.Clear();
    }

    private void Step(Stack<Tag> from, Stack<Tag> to)
    {
        if (from.TryPop(out Tag? tag))
        {
            to.Push(Slot.Tag);
            TagLibrary.Replace(Slot, tag);
        }
    }
}

/// <summary>The tags that are open for editing.</summary>
public sealed partial class TagWorkspace(TagLibrary library)
{
    private readonly List<TagDocument> _documents = [];

    public TagLibrary Library { get; } = library;

    public IReadOnlyList<TagDocument> Documents => _documents;

    /// <summary>Opens a tag, or returns the document if it is already open.</summary>
    /// <param name="error">Why it could not be opened, or null.</param>
    public TagDocument? Open(string path, out string? error)
    {
        error = null;
        if (_documents.Find(document => document.Path == path) is TagDocument open)
        {
            return open;
        }

        if (Library.Load(path) is not TagSlot slot)
        {
            error = $"'{path}' is not a tag name.";
            return null;
        }

        if (slot.State != TagState.Loaded)
        {
            // It may have been fixed or created outside the editor since it was first loaded.
            Library.Reload(slot);
        }

        if (slot.State != TagState.Loaded)
        {
            error = slot.LoadIssues[0].ToString();
            return null;
        }

        return Add(new TagDocument(Library, slot, isNew: false));
    }

    /// <summary>Starts a new tag with default values. It is not on disk until it is saved.</summary>
    /// <param name="error">Why it could not be created, or null.</param>
    public TagDocument? Create(string path, out string? error)
    {
        error = !Library.IsValidPath(path) ? "Use lower case letters, digits and underscores, with / between folders."
            : Library.Exists(path) || _documents.Exists(document => document.Path == path) ? $"{path} already exists."
            : null;
        if (error is not null)
        {
            return null;
        }

        TagSlot slot = Library.Load(path)!;
        TagLibrary.Replace(slot, slot.Definition.CreateTag());
        return Add(new TagDocument(Library, slot, isNew: true));
    }

    /// <summary>Every tag on disk, plus new ones that have not been saved yet.</summary>
    public List<string> ListPaths() =>
        [.. Library.ListFiles().Union(_documents.Select(document => document.Path)).Order(StringComparer.Ordinal)];

    /// <summary>Checks every tag, reading again from disk any that are not open.</summary>
    public List<TagIssue> CheckAll()
    {
        Library.ReloadAll(except: [.. _documents.Select(document => document.Slot)]);
        return Library.ValidateAll();
    }

    /// <summary>
    /// Reads again every loaded tag that another program has changed on disk, such as
    /// one saved in Lifeworker or imported by Tool. An open tag with unsaved changes is
    /// left alone, so nothing typed here is lost. Only between ticks (Law 1).
    /// </summary>
    /// <returns>The tags that were read again.</returns>
    public List<TagSlot> ReloadChanged()
    {
        var reloaded = new List<TagSlot>();
        foreach (TagSlot slot in Library.FindChanged())
        {
            TagDocument? document = _documents.Find(open => open.Slot == slot);
            if (document is { IsDirty: true })
            {
                continue;
            }

            if (document is not null)
            {
                document.ReadAgain();
            }
            else
            {
                Library.Reload(slot);
            }

            reloaded.Add(slot);
        }

        return reloaded;
    }

    /// <summary>
    /// Takes in tags that an importer in this program has just written, so that an open
    /// one shows what is now on disk and is not taken for unsaved work. Nothing is left to
    /// undo in them. Only for tags with no unsaved changes.
    /// </summary>
    public void Accept(IEnumerable<string> written)
    {
        foreach (string path in written)
        {
            _documents.Find(document => document.Path == path)?.ReadAgain();
        }
    }

    /// <summary>Closes a document. Unsaved changes are lost.</summary>
    public void Close(TagDocument document)
    {
        if (document.IsDirty)
        {
            document.Discard();
        }

        _documents.Remove(document);
    }

    private TagDocument Add(TagDocument document)
    {
        _documents.Add(document);
        return document;
    }
}
