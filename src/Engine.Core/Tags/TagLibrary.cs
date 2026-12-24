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
