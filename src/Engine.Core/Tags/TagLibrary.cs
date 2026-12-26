using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Engine.Core.Tags;

/// <param name="Path">The tag that contains the reference.</param>
/// <param name="Field">Which field, such as <c>scenery_palette[0].scenery</c>.</param>
public sealed record TagUse(string Path, string Field);

/// <summary>All the tags under one folder. Loading a tag also loads everything it refers to.</summary>
public sealed partial class TagLibrary
{
    private const string DataSuffix = ".data";

    private readonly TagTypes _types;
    private readonly Dictionary<string, TagSlot> _slots = [];
    private readonly Queue<TagSlot> _toLoad = [];

    /// <summary>
    /// Where tags used to be before their files were moved. A tag read later that still
    /// names the old place gets the moved tag, and is written with the new place when
    /// it is saved. See <see cref="Repath"/>.
    /// </summary>
    private readonly Dictionary<string, TagSlot> _movedFrom = [];

    public TagLibrary(string folder, TagTypes types)
    {
        Folder = System.IO.Path.GetFullPath(folder);
        _types = types;
    }

    public string Folder { get; }

    public TagTypes Types => _types;

    /// <summary>Finds the repository's tags folder by looking upward from the program. Returns null if there isn't one.</summary>
    public static string? FindDefaultFolder()
    {
        for (string? folder = AppContext.BaseDirectory; folder is not null; folder = System.IO.Path.GetDirectoryName(folder))
        {
            if (File.Exists(System.IO.Path.Combine(folder, "PROJECT_CONSTITUTION.md")))
            {
                return System.IO.Path.Combine(folder, "tags");
            }
        }

        return null;
    }

    /// <summary>
    /// Tag paths are lower case with forward slashes, such as
    /// <c>objects/crate.scenery</c>. They cannot lead outside the tags folder.
    /// </summary>
    public bool IsValidPath(string path) => FindType(path) is not null;

    /// <summary>Loads a tag and everything it refers to. Returns null if the path itself is not valid.</summary>
    public TagSlot? Load(string path)
    {
        TagSlot? slot = FindSlot(path);
        LoadWaiting();
        return slot;
    }

    /// <summary>Reads a tag from disk again. Everything that refers to it sees the new version.</summary>
    public void Reload(TagSlot slot)
    {
        _toLoad.Enqueue(slot);
        LoadWaiting();
    }

    /// <summary>Reads every loaded tag from disk again.</summary>
    /// <param name="except">Tags to leave alone, such as ones with unsaved changes.</param>
    public void ReloadAll(params IReadOnlyCollection<TagSlot> except)
    {
        foreach (TagSlot slot in _slots.Values.Except(except))
        {
            _toLoad.Enqueue(slot);
        }

        LoadWaiting();
    }

    /// <summary>
    /// Every loaded tag whose file has been written since it was read or saved here,
    /// by another program such as Lifeworker or Tool. In order of path. Editors use
    /// this to pick up changes without being started again.
    /// </summary>
    public List<TagSlot> FindChanged()
    {
        // A file written a moment ago may be half of a pair, the tag and its data, so it is left for the next look.
        long settled = DateTime.UtcNow.Ticks - TimeSpan.FromMilliseconds(250).Ticks;
        var changed = new List<TagSlot>();
        foreach (TagSlot slot in _slots.Values)
        {
            (long tag, long data) = FindStamp(slot.Path);
            if ((tag, data) != slot.Stamp && Math.Max(tag, data) < settled)
            {
                changed.Add(slot);
            }
        }

        changed.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
        return changed;
    }

    /// <summary>Every tag that has been loaded and could be read, in order of path.</summary>
    public List<TagSlot> ListLoaded() =>
        [.. _slots.Values.Where(slot => slot.State == TagState.Loaded).OrderBy(slot => slot.Path, StringComparer.Ordinal)];

    /// <summary>The path of every tag file, in order. Files whose names are not valid tag paths are left out.</summary>
    public List<string> ListFiles() => [.. AllFiles().Where(IsValidPath)];

    /// <summary>Loads every tag and returns everything that is wrong, including in new tags that are not saved yet.</summary>
    public List<TagIssue> ValidateAll()
    {
        var issues = new List<TagIssue>();
        IEnumerable<string> loaded = _slots.Values.Where(slot => slot.State == TagState.Loaded).Select(slot => slot.Path);
        foreach (string path in AllFiles().Union(loaded).Order(StringComparer.Ordinal).ToList())
        {
            if (path.EndsWith(DataSuffix, StringComparison.Ordinal))
            {
                if (!Exists(path[..^DataSuffix.Length]))
                {
                    issues.Add(new TagIssue(path, "", "This data file has no tag and can be deleted.", IsError: false));
                }

                continue;
            }

            if (Load(path) is not TagSlot slot)
            {
                issues.Add(new TagIssue(path, "",
                    "This is not a tag name. Use lower case letters, digits and underscores, and a known tag type."));
                continue;
            }

            issues.AddRange(slot.LoadIssues);
            if (slot.State == TagState.Loaded)
            {
                issues.AddRange(TagValidator.Validate(slot));
            }
        }

        return issues;
    }

    /// <summary>Finds every field in every tag that refers to the given tag.</summary>
    public List<TagUse> FindReferences(string target)
    {
        foreach (string path in ListFiles())
        {
            FindSlot(path);
        }

        LoadWaiting();
        var uses = new List<TagUse>();
        foreach (TagSlot slot in _slots.Values.OrderBy(slot => slot.Path, StringComparer.Ordinal))
        {
            Search(slot.Definition.Struct, slot.Tag, "", slot);
        }

        return uses;

        void Search(TagStructDefinition definition, TagStruct instance, string prefix, TagSlot slot)
        {
            foreach (TagField field in definition.Fields)
            {
                object value = field.Get(instance);
                if (value is ITagReference { Slot: TagSlot found } && found.Path == target)
                {
                    uses.Add(new TagUse(slot.Path, prefix + field.Name));
                }
                else if (value is ITagBlock block)
                {
                    for (int i = 0; i < block.Count; i++)
                    {
                        Search(field.Element!, block[i], $"{prefix}{field.Name}[{i}].", slot);
                    }
                }
            }
        }
    }

    internal bool Exists(string path) => File.Exists(FileName(path));

    // ---- For editors that move tags (Law 1: never the simulation) ----

    /// <summary>Every tag in memory, whether or not it could be read.</summary>
    internal IReadOnlyCollection<TagSlot> Slots => _slots.Values;

    /// <summary>The tag in memory at a path, or null if nothing has asked for it yet.</summary>
    internal TagSlot? FindInMemory(string path) => _slots.GetValueOrDefault(path);

    /// <summary>Loads every tag file, so that everything that refers to a tag can be found.</summary>
    internal void LoadAll()
    {
        foreach (string path in ListFiles())
        {
            FindSlot(path);
        }

        LoadWaiting();
    }

    /// <summary>True if a tag's file, or its data file, has been written or removed since it was read or saved here.</summary>
    internal bool IsChangedOnDisk(TagSlot slot) => FindStamp(slot.Path) != slot.Stamp;

    /// <summary>Takes the file as it is now for the one a tag was read from, so that it is not read again.</summary>
    internal void NoteStamp(TagSlot slot) => slot.Stamp = FindStamp(slot.Path);

    /// <summary>True if a tag has a field that refers to any of the given tags.</summary>
    internal static bool Refers(TagSlot slot, IReadOnlySet<TagSlot> targets)
    {
        return slot.State == TagState.Loaded && Search(slot.Definition.Struct, slot.Tag);

        bool Search(TagStructDefinition definition, TagStruct instance)
        {
            foreach (TagField field in definition.Fields)
            {
                object value = field.Get(instance);
                if (value is ITagReference { Slot: TagSlot found } && targets.Contains(found))
                {
                    return true;
                }

                if (value is ITagBlock block)
                {
                    for (int i = 0; i < block.Count; i++)
                    {
                        if (Search(field.Element!, block[i]))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Moves a tag's file, and its data file if it has one, making the folder it goes
    /// to. If the data cannot follow, the tag is put back, so the two are never parted.
    /// </summary>
    /// <exception cref="IOException">It could not be moved. Nothing has changed.</exception>
    internal void MoveFiles(string from, string to)
    {
        (string source, string target) = (FileName(from), FileName(to));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
        File.Move(source, target);
        if (File.Exists(source + DataSuffix))
        {
            try
            {
                File.Move(source + DataSuffix, target + DataSuffix);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                File.Move(target, source);
                throw new IOException(exception.Message, exception);
            }
        }
    }

    /// <summary>Moves a tag's file, and its data file, to a file outside the tags folder. One already there is replaced.</summary>
    internal void MoveFilesOut(string from, string target)
    {
        string source = FileName(from);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
        File.Move(source, target, overwrite: true);
        if (File.Exists(source + DataSuffix))
        {
            File.Move(source + DataSuffix, target + DataSuffix, overwrite: true);
        }
        else if (File.Exists(target + DataSuffix))
        {
            // An older copy's data must not be taken for this one's.
            File.Delete(target + DataSuffix);
        }
    }

    /// <summary>Puts back a tag's file, and its data file, from outside the tags folder.</summary>
    internal void MoveFilesIn(string source, string to)
    {
        string target = FileName(to);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
        File.Move(source, target);
        if (File.Exists(source + DataSuffix))
        {
            File.Move(source + DataSuffix, target + DataSuffix);
        }
    }

    /// <summary>Removes the folder a tag was in if nothing is left in it, and the folders above for as long as they are empty.</summary>
    internal void RemoveEmptyFolders(string path)
    {
        try
        {
            for (string? folder = System.IO.Path.GetDirectoryName(FileName(path));
                folder is not null && folder.Length > Folder.Length && Directory.Exists(folder)
                    && !Directory.EnumerateFileSystemEntries(folder).Any();
                folder = System.IO.Path.GetDirectoryName(folder))
            {
                Directory.Delete(folder);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // An empty folder left behind does no harm.
        }
    }

    /// <summary>
    /// Gives a tag in memory a new path, after its file has moved. Everything that
    /// refers to it holds its slot, so nothing else in memory needs changing. What
    /// refers to it on disk still names the old path until it is saved again, and
    /// until then anything read from disk that names the old path gets this tag.
    /// </summary>
    /// <returns>A tag that was in memory at the new path and could not be read, which other tags may still hold. Null if there was none.</returns>
    internal TagSlot? Repath(TagSlot slot, string path)
    {
        string old = slot.Path;
        _slots.Remove(old);
        _slots.Remove(path, out TagSlot? stale);
        _movedFrom.Remove(path);
        slot.Path = path;
        _slots[path] = slot;
        _movedFrom[old] = slot;
        slot.Stamp = FindStamp(path);
        return stale;
    }

    /// <summary>Says that a tag which is already in memory is the one that used to be at another path. See <see cref="Repath"/>.</summary>
    internal void NoteMovedFrom(string old, TagSlot slot) => _movedFrom[old] = slot;

    /// <summary>Puts a new version of a tag in its slot. Only <see cref="Editing.TagDocument"/> may call this (Law 1).</summary>
    internal static void Replace(TagSlot slot, Tag tag)
    {
        slot.Tag = tag;
        slot.State = TagState.Loaded;
        slot.LoadIssues = [];
    }

    /// <summary>Writes a tag to disk. An interrupted save leaves the old file intact.</summary>
    internal void Save(TagSlot slot)
    {
        string file = FileName(slot.Path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);

        // The data goes first. If the tag is then not written, the hashes will not match.
        // A tag with no data needs no file for it: most levels have no recordings.
        if (slot.Definition.Data?.Get(slot.Tag) is TagData { Bytes.Length: > 0 } data
            && (data != slot.DataOnDisk || !File.Exists(file + DataSuffix)))
        {
            WriteSafely(file + DataSuffix, stream =>
            {
                using var packed = new BrotliStream(stream, CompressionLevel.Optimal);
                packed.Write(data.Bytes);
            });
            slot.DataOnDisk = data;
        }

        WriteSafely(file, stream => stream.Write(TagSerializer.Write(slot.Definition, slot.Tag)));
        slot.Stamp = FindStamp(slot.Path);

        static void WriteSafely(string file, Action<Stream> write)
        {
            string temporary = file + ".saving";
            using (FileStream stream = File.Create(temporary))
            {
                write(stream);
            }

            File.Move(temporary, file, overwrite: true);
        }
    }

    private TagSlot? FindSlot(string path)
    {
        if (_slots.TryGetValue(path, out TagSlot? slot))
        {
            return slot;
        }

        if (_movedFrom.TryGetValue(path, out TagSlot? moved))
        {
            // Its file moved while an editor was open. A new file at the old place is a different tag.
            if (!Exists(path) && _slots.GetValueOrDefault(moved.Path) == moved)
            {
                return moved;
            }

            _movedFrom.Remove(path);
        }

        if (FindType(path) is not TagDefinition definition)
        {
            return null;
        }

        slot = new TagSlot(path, definition);
        _slots.Add(path, slot);
        _toLoad.Enqueue(slot);
        return slot;
    }

    /// <summary>
    /// Reading a tag can add the tags it refers to, so this keeps going until
    /// there are none left. Tags that refer to each other in a circle are fine.
    /// </summary>
    private void LoadWaiting()
    {
        while (_toLoad.TryDequeue(out TagSlot? slot))
        {
            var issues = new List<TagIssue>();
            Tag? tag = null;
            slot.State = TagState.Invalid;

            // Taken before reading, so that a file written while it is being read is seen as changed afterwards.
            slot.Stamp = FindStamp(slot.Path);
            try
            {
                string file = FileName(slot.Path);
                tag = TagSerializer.Read(
                    File.ReadAllBytes(file),
                    slot.Definition,
                    slot.Path,
                    FindSlot,
                    () => File.Exists(file + DataSuffix) ? File.OpenRead(file + DataSuffix) : null,
                    issues);
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                slot.State = TagState.Missing;
                issues.Add(new TagIssue(slot.Path, "", "The file does not exist."));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                issues.Add(new TagIssue(slot.Path, "", $"The file could not be read. {exception.Message}"));
            }

            slot.Tag = tag ?? slot.Definition.CreateTag();
            slot.State = tag is null ? slot.State : TagState.Loaded;
            slot.DataOnDisk = tag is null ? null : slot.Definition.Data?.Get(tag) as TagData;
            slot.LoadIssues = issues;
        }
    }

    private TagDefinition? FindType(string path) =>
        PathPattern().IsMatch(path) ? _types.Find(path[(path.IndexOf('.') + 1)..]) : null;

    private string FileName(string path) => System.IO.Path.Combine(Folder, path);

    /// <summary>When a tag's file and its data file were last written. A file that is not there gives the same answer every time.</summary>
    private (long Tag, long Data) FindStamp(string path)
    {
        string file = FileName(path);
        return (File.GetLastWriteTimeUtc(file).Ticks, File.GetLastWriteTimeUtc(file + DataSuffix).Ticks);
    }

    private IEnumerable<string> AllFiles()
    {
        if (!Directory.Exists(Folder))
        {
            return [];
        }

        return Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories)
            .Select(file => System.IO.Path.GetRelativePath(Folder, file).Replace('\\', '/'))
            .Where(path => !System.IO.Path.GetFileName(path).StartsWith('.') && !path.EndsWith(".saving", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
    }

    [GeneratedRegex(@"\A[a-z0-9_]+(/[a-z0-9_]+)*\.[a-z0-9_]+\z")]
    private static partial Regex PathPattern();
}
