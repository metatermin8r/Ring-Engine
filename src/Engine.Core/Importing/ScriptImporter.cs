using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>What a file of messages for the screen ends in. It sits beside the script, with the same name.</summary>
    public const string MessagesExtension = ".messages";

    /// <summary>What a file of cutscene titles ends in. It sits beside the script too.</summary>
    public const string TitlesExtension = ".titles";

    /// <summary>
    /// Puts a RingScript file into a level that already exists, after checking it for
    /// mistakes. If a file of the same name ending in <see cref="MessagesExtension"/> is
    /// beside it, the level's messages for the screen become what that file holds:
    /// one <c>name = text</c> to a line. Without one, the level's messages are left alone.
    /// A file ending in <see cref="TitlesExtension"/> does the same for cutscene titles,
    /// except that a title the level already has keeps where it goes, its colors and its times.
    /// </summary>
    /// <param name="tagName">The level, without its type, such as <c>levels/demo</c>.</param>
    /// <inheritdoc cref="ImportBitmap"/>
    public static ImportResult ImportScript(TagLibrary library, string file, string tagName, string sourceName)
    {
        var importer = new Importer(library, fresh: false);
        string messages = Path.ChangeExtension(file, MessagesExtension);
        string titles = Path.ChangeExtension(file, TitlesExtension);
        importer.WriteScript(
            ReadFile(file), File.Exists(messages) ? ReadFile(messages) : null, File.Exists(titles) ? ReadFile(titles) : null,
            tagName + ".scenario", sourceName);
        return new ImportResult(importer._written, importer._warnings);
    }

    /// <summary>Does the same for a level that is open in an editor, with whatever has been changed in it. Nothing is saved.</summary>
    /// <param name="level">The level as it is now. It is not changed.</param>
    /// <returns>The level with the script in it, to be made an edit of.</returns>
    /// <exception cref="ImportException">The script has mistakes, or could not be read.</exception>
    public static Tag ReadScript(TagLibrary library, string file, TagSlot level, string sourceName)
    {
        var importer = new Importer(library, fresh: false);
        string messages = Path.ChangeExtension(file, MessagesExtension);
        string titles = Path.ChangeExtension(file, TitlesExtension);
        return importer.PutScript(
            ReadFile(file), File.Exists(messages) ? ReadFile(messages) : null, File.Exists(titles) ? ReadFile(titles) : null, level, sourceName);
    }

    private void WriteScript(byte[] content, byte[]? messages, byte[]? titles, string path, string sourceName)
    {
        if (_workspace.Open(path, out string? error) is not TagDocument document)
        {
            throw new ImportException($"The level must exist before it can have a script. {error}");
        }

        Save(document, PutScript(content, messages, titles, document.Slot, sourceName));
    }

    private Tag PutScript(byte[] content, byte[]? messages, byte[]? titles, TagSlot level, string sourceName)
    {
        using var reader = new StreamReader(new MemoryStream(content));
        string source = reader.ReadToEnd().ReplaceLineEndings("\n");

        // The messages go in first, because the script names them.
        TagStructDefinition definition = level.Definition.Struct;
        TagStruct scenario = level.Tag;
        if (messages is not null)
        {
            scenario = TagEdits.Set(definition, scenario, "hud_messages", ReadLines(definition, "hud_messages", "messages", messages, []));
        }

        if (titles is not null)
        {
            scenario = TagEdits.Set(definition, scenario, "cutscene_titles", ReadLines(
                definition, "cutscene_titles", "titles", titles, [.. ((ScenarioTag)scenario).CutsceneTitles]));
        }

        // Read once to learn which tags it names, so that the level can refer to them and they load with it.
        ScriptCompileResult result = Level.Compile(source, (ScenarioTag)scenario, collectsReferences: true);
        if (result.Program is not null)
        {
            scenario = TagEdits.Set(definition, scenario, "references", ReadReferences(definition, result.Program));
            result = Level.Compile(source, (ScenarioTag)scenario);
        }

        if (result.Errors.Length > 0)
        {
            throw new ImportException($"The script has mistakes, so the level was not changed.\n{string.Join('\n', result.Errors)}")
            {
                ScriptErrors = result.Errors,
            };
        }

        return (Tag)Set(definition, scenario,
            ("script_source", sourceName),
            ("script", source));
    }

    /// <summary>
    /// Makes the list of tags a script names, after checking that each one exists:
    /// its sounds in the order it numbered them, then its animation graphs, its looping sounds, its damage effects and its effects.
    /// </summary>
    private ITagBlock ReadReferences(TagStructDefinition scenario, ScriptProgram program)
    {
        TagField field = scenario.Fields.First(field => field.Name == "references");
        var block = (ITagBlock)field.Get(scenario.Create());
        Add("sound", "sound", ScenarioReference.SoundType, program.SoundNames, slot => slot.Tag is SoundTag);
        Add("animation_graph", "animation graph", ScenarioReference.GraphType, program.GraphNames, slot => slot.Tag is AnimationGraphTag);
        Add("sound_looping", "looping sound", ScenarioReference.LoopingType, program.LoopingNames, slot => slot.Tag is SoundLoopingTag);
        Add("damage_effect", "damage effect", ScenarioReference.DamageType, program.DamageNames, slot => slot.Tag is DamageEffectTag);
        Add("effect", "effect", ScenarioReference.EffectType, program.EffectNames, slot => slot.Tag is EffectTag);
        return block;

        void Add(string fieldName, string kind, string type, IReadOnlyDictionary<string, int> names, Func<TagSlot, bool> isRight)
        {
            TagField reference = field.Element!.Fields.First(part => part.Name == fieldName);
            foreach (string name in names.OrderBy(pair => pair.Value).Select(pair => pair.Key))
            {
                if (block.Count >= field.MaxCount)
                {
                    throw new ImportException($"The script names more than {field.MaxCount} sounds and animation graphs, which is the most a level can refer to.");
                }

                if (_workspace.Library.Load(name + type) is not { State: TagState.Loaded } slot || !isRight(slot))
                {
                    throw new ImportException(
                        $"The script names the {kind} \"{name}\", and there is no {kind} tag at {name}{type}. The level was not changed.");
                }

                block = TagEdits.Insert(field, block, block.Count, field.Element.With(field.Element.Create(), reference, reference.MakeReference(slot)));
            }
        }
    }

    /// <summary>
    /// Reads lines of <c>name = text</c> into a block whose elements have a name and
    /// a text. Empty lines, and lines that start with a semicolon, are skipped.
    /// </summary>
    /// <param name="kind">What the file holds, for messages about it.</param>
    /// <param name="old">What the block held before. One of the same name is kept, with the new text.</param>
    private static ITagBlock ReadLines(TagStructDefinition scenario, string blockName, string kind, byte[] content, IReadOnlyList<CutsceneTitle> old)
    {
        TagField field = scenario.Fields.First(field => field.Name == blockName);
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
                throw new ImportException($"Line {number} of the {kind} file is not a name, an equals sign and some text.");
            }

            if (block.Count >= field.MaxCount)
            {
                throw new ImportException($"The {kind} file has more than {field.MaxCount} {kind}, which is the most a level can hold.");
            }

            string name = line[..equals].Trim();
            TagStruct message = Set(field.Element!, old.FirstOrDefault(title => title.Name == name) ?? field.Element!.Create(),
                ("name", name),
                ("text", line[(equals + 1)..].Trim()));
            block = TagEdits.Insert(field, block, block.Count, message);
        }

        return block;
    }
}
