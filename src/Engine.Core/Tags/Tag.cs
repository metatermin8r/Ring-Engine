using System.Collections;
using System.Numerics;
using System.Text.Json;
using Engine.Core.Simulation;

namespace Engine.Core.Tags;

/// <summary>
/// A group of tag fields: either a whole tag or one element of a block. Fields
/// are properties marked <see cref="TagFieldAttribute"/> with private setters,
/// so nothing can change one after loading (Law 1). Edits make a new copy.
/// </summary>
public abstract class TagStruct;

/// <summary>A piece of immutable definition data, stored as one file.</summary>
public abstract class Tag : TagStruct
{
    /// <summary>
    /// Checks that this tag's bulk data matches its other fields. Returns what is
    /// wrong, or null. Anything that reads the data must check this first.
    /// </summary>
    public virtual string? FindDataProblem() => null;

    /// <summary>Checks anything that involves more than one field. Gives the field to blame and what is wrong.</summary>
    public virtual IEnumerable<(string Field, string Message)> FindProblems() => [];

    /// <summary>Like <see cref="FindProblems"/>, for things worth knowing that do not stop the tag from being used.</summary>
    public virtual IEnumerable<(string Field, string Message)> FindWarnings() => [];

    /// <summary>
    /// Called while loading a file from an older version, for each field that no
    /// longer exists. Returns true if the tag made use of it in some other way.
    /// Only ever called before anything else can see the tag.
    /// </summary>
    internal virtual bool TryReadOldField(string name, JsonElement value) => false;
}

/// <param name="name">The tag type's name, which is also its file extension.</param>
/// <param name="version">Raise this when fields are renamed or removed.</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class TagAttribute(string name, int version) : Attribute
{
    public string Name { get; } = name;

    public int Version { get; } = version;

    /// <summary>True if this only affects how things look, so changing it cannot affect the simulation.</summary>
    public bool IsArt { get; init; }
}

/// <summary>Marks a property as part of the tag, and says how to check and edit it.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class TagFieldAttribute(string help) : Attribute
{
    public string Help { get; } = help;

    /// <summary>
    /// Which part of the tag's form it is in, such as "Heat". Editors show one group at a time. Either every field
    /// directly on a tag has one or none does. It only affects editors, and is not in the tag's file.
    /// </summary>
    public string Group { get; init; } = "";

    public string Unit { get; init; } = "";

    public float Min { get; init; } = float.MinValue;

    public float Max { get; init; } = float.MaxValue;

    /// <summary>The most elements a block can hold. Required for blocks.</summary>
    public int MaxCount { get; init; }

    /// <summary>For whole numbers that pick an element of a block: that block's property on the tag. -1 means none.</summary>
    public string? IndexOf { get; init; }

    /// <summary>True for values that come from importing a source file. Editors show them but do not change them.</summary>
    public bool IsImported { get; init; }

    /// <summary>
    /// True for a reference to a tag that each computer makes for itself and that is not
    /// kept with the others, such as speech. If that tag is missing it is worth a warning, not an error.
    /// </summary>
    public bool IsMadeLocally { get; init; }

    /// <summary>What this field was called in earlier versions, so old files still load.</summary>
    public string[] OldNames { get; init; } = [];
}

/// <summary>Lets code that only knows a field's type at runtime handle any block.</summary>
public interface ITagBlock
{
    int Count { get; }

    TagStruct this[int index] { get; }

    /// <summary>Makes a block of the same type holding different elements.</summary>
    ITagBlock With(IEnumerable<TagStruct> elements);
}

/// <summary>An unchanging list of elements inside a tag.</summary>
public sealed class TagBlock<T> : ITagBlock, IReadOnlyList<T> where T : TagStruct
{
    private readonly T[] _elements;

    private TagBlock(T[] elements) => _elements = elements;

    public static TagBlock<T> Empty { get; } = new([]);

    internal static TagBlock<T> Of(IEnumerable<T> elements) => new([.. elements]);

    public int Count => _elements.Length;

    public T this[int index] => _elements[index];

    TagStruct ITagBlock.this[int index] => _elements[index];

    ITagBlock ITagBlock.With(IEnumerable<TagStruct> elements) => new TagBlock<T>([.. elements.Cast<T>()]);

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_elements).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// Bulk data belonging to a tag, such as pixels. It is kept in its own file beside
/// the tag, and the tag remembers its hash so that a mismatched pair is noticed.
/// </summary>
public sealed class TagData
{
    /// <summary>Far more than any sensible asset, but small enough that a damaged file cannot use up all memory.</summary>
    public const int MaxLength = 256 * 1024 * 1024;

    private readonly byte[] _bytes;

    /// <param name="bytes">Copied, so later changes to the original have no effect.</param>
    public TagData(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaxLength)
        {
            throw new ArgumentException($"Tag data cannot be larger than {MaxLength} bytes.", nameof(bytes));
        }

        _bytes = bytes.ToArray();
        Hash = StateHash.Compute(_bytes);
    }

    public static TagData Empty { get; } = new([]);

    public ReadOnlySpan<byte> Bytes => _bytes;

    public ulong Hash { get; }
}

/// <summary>Lets code that only knows a field's type at runtime handle any reference.</summary>
public interface ITagReference
{
    TagSlot? Slot { get; }
}

/// <summary>
/// A link to another tag. It points to the tag's slot and not the tag itself,
/// so reloading or editing the target is seen by everything that refers to it.
/// </summary>
public readonly record struct TagReference<T> : ITagReference where T : Tag
{
    internal TagReference(TagSlot? slot) => Slot = slot;

    public TagSlot? Slot { get; }

    public bool IsNone => Slot is null;

    /// <summary>The target, or a placeholder with default values if it could not be loaded. Null if nothing is referenced.</summary>
    public T? Tag => Slot?.Tag as T;
}

public enum TagState
{
    /// <summary>There is no such file. The slot holds a placeholder.</summary>
    Missing,
    /// <summary>The file could not be read. The slot holds a placeholder.</summary>
    Invalid,
    Loaded,
}

/// <summary>The one place a given tag lives in memory. See <see cref="TagReference{T}"/>.</summary>
public sealed class TagSlot
{
    internal TagSlot(string path, TagDefinition definition)
    {
        Path = path;
        Definition = definition;
        Tag = definition.CreateTag();
    }

    /// <summary>
    /// For example <c>objects/crate.scenery</c>. Only an editor moving the tag's file changes
    /// this (Law 1). Everything that refers to the tag holds this slot, so it follows.
    /// </summary>
    public string Path { get; internal set; }

    public TagDefinition Definition { get; }

    public Tag Tag { get; internal set; }

    public TagState State { get; internal set; }

    /// <summary>The bulk data last read from or written to disk, to avoid writing it again needlessly.</summary>
    internal TagData? DataOnDisk { get; set; }

    /// <summary>When its file and its data file were last written, as of the last time it was read or saved here.</summary>
    internal (long Tag, long Data) Stamp { get; set; }

    /// <summary>Problems found while reading the file.</summary>
    public IReadOnlyList<TagIssue> LoadIssues { get; internal set; } = [];
}

/// <param name="Path">The tag with the problem.</param>
/// <param name="Field">Where in the tag, such as <c>scenery[3].position</c>. Empty for the whole file.</param>
/// <param name="IsError">False for things worth knowing that do not stop the tag from being used.</param>
public sealed record TagIssue(string Path, string Field, string Message, bool IsError = true)
{
    public override string ToString() =>
        $"{(IsError ? "error" : "warning")}: {Path}{(Field.Length > 0 ? $" ({Field})" : "")}: {Message}";
}

/// <summary>What anything drawn as an object has in common.</summary>
public interface IAppearance
{
    TagReference<ModelTag> Model { get; }

    ObjectShape Shape { get; }

    Vector3 Size { get; }

    TagColor Color { get; }
}

/// <summary>A range to pick from, such as how long to wait.</summary>
public readonly record struct TagBounds(float Min, float Max);

/// <summary>A color with each part from 0 to 1.</summary>
public readonly record struct TagColor(float Red, float Green, float Blue);
