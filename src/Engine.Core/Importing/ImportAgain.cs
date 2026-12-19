using Engine.Core.Tags;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>The folder of source files that goes with a folder of tags: <c>data</c> beside <c>tags</c>.</summary>
    public static string FindDataFolder(TagLibrary library) => Path.Combine(Path.GetDirectoryName(library.Folder)!, "data");

    /// <summary>
    /// The file or folder a model or an animation graph was imported from. Null for any
    /// other kind of tag, for one that was not imported, and for one whose source was
    /// outside the data folder, since only its name was kept.
    /// </summary>
    public static string? FindSource(TagLibrary library, Tag tag)
    {
        string name = tag switch
        {
            ModelTag model => model.Source,
            AnimationGraphTag graph => graph.Source,
            _ => "",
        };
        if (name.Length == 0)
        {
            return null;
        }

        string source = Path.GetFullPath(Path.Combine(FindDataFolder(library), name));
        return File.Exists(source) || Directory.Exists(source) ? source : null;
    }

    /// <summary>
    /// Imports a model or an animation graph again from the source it remembers, with the
    /// settings it has, exactly as Tool would. Whatever was set by hand is kept.
    /// </summary>
    /// <param name="path">The tag, such as <c>objects/crate/crate.model</c>.</param>
    /// <exception cref="ImportException">It has no source that can be found, or the source could not be used.</exception>
    public static ImportResult ImportAgain(TagLibrary library, string path)
    {
        if (library.Load(path) is not { State: TagState.Loaded } slot || slot.Tag is not (ModelTag or AnimationGraphTag))
        {
            throw new ImportException($"{path} is not a model or an animation graph that can be imported again.");
        }

        string source = FindSource(library, slot.Tag)
            ?? throw new ImportException($"The source of {path} is not in the data folder, so it cannot be imported again.");
        string tagName = Path.ChangeExtension(path, null);
        string sourceName = slot.Tag is ModelTag model ? model.Source : ((AnimationGraphTag)slot.Tag).Source;
        return slot.Tag is ModelTag
            ? ImportModel(library, source, tagName, sourceName)
            : ImportAnimations(library, source, tagName, sourceName);
    }
}
