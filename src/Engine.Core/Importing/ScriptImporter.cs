using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>What a file of messages for the screen ends in. It sits beside the script, with the same name.</summary>
    public const string MessagesExtension = ".messages";

    /// <summary>
    /// Puts a RingScript file into a level that already exists, after checking it for
    /// mistakes. If a file of the same name ending in <see cref="MessagesExtension"/> is
    /// beside it, the level's messages for the screen become what that file holds:
    /// one <c>name = text</c> to a line. Without one, the level's messages are left alone.
    /// </summary>
    /// <param name="tagName">The level, without its type, such as <c>levels/demo</c>.</param>
    /// <inheritdoc cref="ImportBitmap"/>
    public static ImportResult ImportScript(TagLibrary library, string file, string tagName, string sourceName)
    {
        var importer = new Importer(library, fresh: false);
        string messages = Path.ChangeExtension(file, MessagesExtension);
        importer.WriteScript(ReadFile(file), File.Exists(messages) ? ReadFile(messages) : null, tagName + ".scenario", sourceName);
        return new ImportResult(importer._written, importer._warnings);
    }

    private void WriteScript(byte[] content, byte[]? messages, string path, string sourceName)
    {
        using var reader = new StreamReader(new MemoryStream(content));
        string source = reader.ReadToEnd().ReplaceLineEndings("\n");
        if (_workspace.Open(path, out string? error) is not TagDocument document)
        {
            throw new ImportException($"The level must exist before it can have a script. {error}");
        }

        // The messages go in first, because the script names them.
        TagStructDefinition definition = document.Slot.Definition.Struct;
        TagStruct scenario = document.Slot.Tag;
        if (messages is not null)
        {
            scenario = TagEdits.Set(definition, scenario, "hud_messages", ReadMessages(definition, messages));
        }

        // Read once to learn which sounds it names, so that the level can refer to them and they load with it.
        ScriptCompileResult result = Level.Compile(source, (ScenarioTag)scenario, collectsSounds: true);
        if (result.Program is not null)
        {
            scenario = TagEdits.Set(definition, scenario, "references", ReadSounds(definition, result.Program));
            result = Level.Compile(source, (ScenarioTag)scenario);
        }

        if (result.Errors.Length > 0)
        {
            throw new ImportException($"The script has mistakes, so the level was not changed.\n{string.Join('\n', result.Errors)}");
        }

        Save(document, (Tag)Set(definition, scenario,
            ("script_source", sourceName),
            ("script", source)));
    }

    /// <summary>Makes the list of sounds a script names, in the order it numbered them, after checking that each one exists.</summary>
    private ITagBlock ReadSounds(TagStructDefinition scenario, ScriptProgram program)
    {
        TagField field = scenario.Fields.First(field => field.Name == "references");
        TagField sound = field.Element!.Fields.First(part => part.Name == "sound");
        var block = (ITagBlock)field.Get(scenario.Create());
        foreach (string name in program.SoundNames.OrderBy(pair => pair.Value).Select(pair => pair.Key))
        {
            if (block.Count >= field.MaxCount)
            {
                throw new ImportException($"The script names more than {field.MaxCount} sounds, which is the most a level can refer to.");
            }

            if (_workspace.Library.Load(name + ScenarioReference.SoundType) is not { State: TagState.Loaded, Tag: SoundTag } slot)
            {
                throw new ImportException(
                    $"The script names the sound \"{name}\", and there is no sound tag at {name}{ScenarioReference.SoundType}. The level was not changed.");
            }

            block = TagEdits.Insert(field, block, block.Count, field.Element.With(field.Element.Create(), sound, sound.MakeReference(slot)));
        }

        return block;
    }

    /// <summary>Reads lines of <c>name = text</c>. Empty lines, and lines that start with a semicolon, are skipped.</summary>
    private static ITagBlock ReadMessages(TagStructDefinition scenario, byte[] content)
    {
        TagField field = scenario.Fields.First(field => field.Name == "hud_messages");
        var block = (ITagBlock)field.Get(scenario.Create());
        using var reader = new StreamReader(new MemoryStream(content));
        int number = 0;
        while (reader.ReadLine() is string line)
        {
            number++;
            line = line.Trim();
            if (line.Length == 0 || line[0] == ';')
            {
                continue;
            }

            int equals = line.IndexOf('=');
            if (equals <= 0)
            {
                throw new ImportException($"Line {number} of the messages file is not a name, an equals sign and some text.");
            }

            if (block.Count >= field.MaxCount)
            {
                throw new ImportException($"The messages file has more than {field.MaxCount} messages, which is the most a level can hold.");
            }

            TagStruct message = Set(field.Element!, field.Element!.Create(),
                ("name", line[..equals].Trim()),
                ("text", line[(equals + 1)..].Trim()));
            block = TagEdits.Insert(field, block, block.Count, message);
        }

        return block;
    }
}
