using System.Collections.Immutable;
using Engine.Core.Importing;
using Engine.Core.Scripting;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Editor;

/// <summary>
/// Keeps an open level's script the same as the file it came from, so that saving the
/// file in any text editor is all it takes. It is what Tool's import-script does, except
/// that the level may have unsaved changes: the script then goes in as one more of them,
/// and can name things that have only just been placed. A file with mistakes in it is
/// not taken in, so the script that was running goes on.
/// </summary>
public sealed class ScriptFollower
{
    /// <summary>What a script file ends in.</summary>
    public const string Extension = ".rsc";

    /// <summary>A file written this recently may still be being written, so it is left for the next look.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(500);

    private readonly TagDocument _document;

    /// <summary>Which file was looked at last, and when it had been written. 0 before the first look.</summary>
    private string _source = "";
    private long _written;

    /// <summary>The level as it was when the file could not be used. Once it has changed, the file may be all right.</summary>
    private Tag? _refusedBy;

    internal ScriptFollower(TagDocument document) => _document = document;

    private ScenarioTag Scenario => (ScenarioTag)_document.Slot.Tag;

    /// <summary>The script's file, or null if the level has none or it is not where it was.</summary>
    public string? File { get; private set; }

    /// <summary>What the file held when it was last looked at.</summary>
    public string Text { get; private set; } = "";

    /// <summary>Why the file could not be used, or null if it could.</summary>
    public string? Problem { get; private set; }

    /// <summary>The mistakes in the file, if that is why.</summary>
    public ImmutableArray<ScriptError> Errors { get; private set; } = [];

    /// <summary>True if the file is not what the level has, as when it was changed while the level was not open.</summary>
    public bool Differs => File is not null && Text != Scenario.Script;

    /// <summary>Looks at the file, and takes it in if it has been written since the last look. Call it about once a second, between ticks.</summary>
    /// <returns>What to tell whoever is using the editor. Nothing if nothing happened.</returns>
    public List<EditorMessage> Follow()
    {
        string source = Scenario.ScriptSource;
        if (source != _source)
        {
            (_source, _written, _refusedBy, Problem, Errors) = (source, 0, null, null, []);
        }

        string file = FindFile(source);
        if (source.Length == 0 || !System.IO.File.Exists(file))
        {
            File = null;
            return [];
        }

        File = file;
        long written = FindWritten(file);
        if (_written == 0)
        {
            // The first sight of it. Only a change from now on is taken in without being asked.
            _written = written;
            ReadText();
            return Differs ? [new EditorMessage($"{source} is not the same as this level's script. The Script tab can load it.")] : [];
        }

        if (written == _written)
        {
            if (_refusedBy is null || _refusedBy == _document.Slot.Tag)
            {
                return [];
            }

            // It may have named something that has been placed since. Only worth a word if that made a difference.
            string? before = Problem;
            List<EditorMessage> said = Load();
            return Problem == before ? [] : said;
        }

        return written > DateTime.UtcNow.Ticks - Settle.Ticks ? [] : Load();
    }

    /// <summary>Takes the file in now.</summary>
    /// <returns>What to tell whoever is using the editor.</returns>
    public List<EditorMessage> Load() => Load(Scenario.ScriptSource);

    /// <summary>
    /// Gives a level without a script one of its own: a file named after the level, which
    /// is made if it is not there already.
    /// </summary>
    /// <returns>What to tell whoever is using the editor.</returns>
    public List<EditorMessage> Start()
    {
        string source = Path.ChangeExtension(_document.Path, null) + Extension;
        string file = FindFile(source);
        try
        {
            if (!System.IO.File.Exists(file))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                System.IO.File.WriteAllText(file, $"""
                    ; The script of {_document.Path}. Saving this file while the level is open in Builder loads it there.

                    (script startup start
                      (print "The level has started."))

                    """.ReplaceLineEndings("\n"));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [new EditorMessage($"{source} could not be made. {exception.Message}", IsError: true)];
        }

        return Load(source);
    }

    private List<EditorMessage> Load(string source)
    {
        File = FindFile(source);
        (_source, _written) = (source, FindWritten(File));
        Tag level;
        try
        {
            level = Importer.ReadScript(_document.Library, File, _document.Slot, source);
        }
        catch (ImportException exception)
        {
            (_refusedBy, Problem, Errors) = (_document.Slot.Tag, exception.Message, exception.ScriptErrors);
            ReadText();
            return Errors.IsEmpty
                ? [new EditorMessage($"{source} was not loaded. {exception.Message}", IsError: true)]
                : [.. Errors.Select(error => new EditorMessage($"{source}, {error}", IsError: true))];
        }

        bool wasSaved = !_document.IsDirty;
        _document.Edit(level);
        (_refusedBy, Problem, Errors) = (null, null, []);
        Text = Scenario.Script;
        if (!wasSaved)
        {
            return [new EditorMessage($"Loaded {source}. The level has other unsaved changes, so save it to keep this too.")];
        }

        try
        {
            _document.Save();
            return [new EditorMessage($"Loaded {source}, and saved the level with it.")];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [new EditorMessage($"Loaded {source}, but the level could not be saved. {exception.Message}", IsError: true)];
        }
    }

    private string FindFile(string source) => Path.GetFullPath(Path.Combine(Importer.FindDataFolder(_document.Library), source));

    /// <summary>When the script, or a file of messages or titles that goes with it, was last written.</summary>
    private static long FindWritten(string file) =>
        new[] { file, Path.ChangeExtension(file, Importer.MessagesExtension), Path.ChangeExtension(file, Importer.TitlesExtension) }
            .Where(System.IO.File.Exists).Select(part => System.IO.File.GetLastWriteTimeUtc(part).Ticks).DefaultIfEmpty(0).Max();

    private void ReadText()
    {
        try
        {
            Text = System.IO.File.ReadAllText(File!).ReplaceLineEndings("\n");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Another program has it. What was read before will do until the next look.
        }
    }
}
