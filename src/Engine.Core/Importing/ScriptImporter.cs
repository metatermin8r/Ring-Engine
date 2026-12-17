using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>Puts a RingScript file into a level that already exists, after checking it for mistakes.</summary>
    /// <param name="tagName">The level, without its type, such as <c>levels/demo</c>.</param>
    /// <inheritdoc cref="ImportBitmap"/>
    public static ImportResult ImportScript(TagLibrary library, string file, string tagName, string sourceName)
    {
        var importer = new Importer(library, fresh: false);
        importer.WriteScript(ReadFile(file), tagName + ".scenario", sourceName);
        return new ImportResult(importer._written, importer._warnings);
    }

    private void WriteScript(byte[] content, string path, string sourceName)
    {
        using var reader = new StreamReader(new MemoryStream(content));
        string source = reader.ReadToEnd().ReplaceLineEndings("\n");
        if (_workspace.Open(path, out string? error) is not TagDocument document)
        {
            throw new ImportException($"The level must exist before it can have a script. {error}");
        }

        ScriptCompileResult result = Level.Compile(source, (ScenarioTag)document.Slot.Tag);
        if (result.Errors.Length > 0)
        {
            throw new ImportException($"The script has mistakes, so the level was not changed.\n{string.Join('\n', result.Errors)}");
        }

        Save(document, (Tag)Set(document.Slot.Definition.Struct, document.Slot.Tag,
            ("script_source", sourceName),
            ("script", source)));
    }
}
