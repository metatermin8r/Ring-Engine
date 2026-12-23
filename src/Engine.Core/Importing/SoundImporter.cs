using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Importing;

public sealed partial class Importer
{
    /// <summary>The text file that may sit beside sounds, saying what is said in each: one "name: words" on each line.</summary>
    public const string LinesFile = "lines.txt";

    /// <summary>
    /// Imports a sound from WAV files. Files called <c>flee_1.wav</c>, <c>flee_2.wav</c>
    /// and so on, or plain <c>flee.wav</c>, become the versions of one sound.
    /// </summary>
    /// <param name="file">Any one of those files.</param>
    /// <inheritdoc cref="ImportBitmap"/>
    public static ImportResult ImportSound(TagLibrary library, string file, string tagName, string sourceName, bool fresh = false)
    {
        var importer = new Importer(library, fresh);
        importer.WriteSound(file, tagName + ".sound", sourceName);
        return new ImportResult(importer._written, importer._warnings);
    }

    /// <summary>
    /// Imports every sound in a folder, and a dialogue tag named after the folder
    /// that uses each sound for the line it is named after, such as <c>flee</c>.
    /// A folder with no sound named after such a line holds the lines of
    /// conversations, and gets no dialogue tag.
    /// </summary>
    /// <param name="tagFolder">Where the tags go, such as <c>sound/dialog/trooper</c>.</param>
    /// <param name="sourceFolder">How the tags should record where they came from.</param>
    /// <inheritdoc cref="ImportBitmap"/>
    public static ImportResult ImportDialogue(TagLibrary library, string folder, string tagFolder, string sourceFolder, bool fresh = false)
    {
        var importer = new Importer(library, fresh);
        string[] names;
        try
        {
            names = [.. Directory.GetFiles(folder, "*.wav").Select(file => FindSoundName(Path.GetFileNameWithoutExtension(file)))
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ImportException($"The folder could not be read. {exception.Message}");
        }

        if (names.Length == 0)
        {
            throw new ImportException("There are no WAV files in that folder.");
        }

        TagDefinition definition = library.Types.All.First(type => type.Name == "dialogue");
        if (!names.Any(name => definition.Struct.Fields.Any(field => field.Name == CleanName(name))))
        {
            foreach (string name in names)
            {
                string first = Directory.GetFiles(folder, "*.wav").Order(StringComparer.Ordinal)
                    .First(file => FindSoundName(Path.GetFileNameWithoutExtension(file)).Equals(name, StringComparison.OrdinalIgnoreCase));
                importer.WriteSound(first, $"{tagFolder}/{CleanName(name)}.sound", $"{sourceFolder}/{Path.GetFileName(first)}");
            }

            importer._warnings.Add("None of these is a line that a dialogue has, so no dialogue was made. A conversation's lines can use them.");
            return new ImportResult(importer._written, importer._warnings);
        }

        string path = $"{tagFolder}/{tagFolder.Split('/')[^1]}.dialogue";
        TagDocument document = importer.OpenOrCreate(path);
        TagStruct dialogue = fresh ? definition.CreateTag() : document.Slot.Tag;
        foreach (string name in names)
        {
            string sound = $"{tagFolder}/{CleanName(name)}.sound";
            string first = Directory.GetFiles(folder, "*.wav").Order(StringComparer.Ordinal)
                .First(file => FindSoundName(Path.GetFileNameWithoutExtension(file)).Equals(name, StringComparison.OrdinalIgnoreCase));
            importer.WriteSound(first, sound, $"{sourceFolder}/{Path.GetFileName(first)}");
            if (definition.Struct.Fields.FirstOrDefault(field => field.Name == CleanName(name)) is TagField line)
            {
                dialogue = definition.Struct.With(dialogue, line, line.MakeReference(library.Load(sound)));
            }
            else
            {
                importer._warnings.Add($"'{name}' is not a line that a dialogue has, so nobody will say it.");
            }
        }

        importer.Save(document, (Tag)dialogue);
        return new ImportResult(importer._written, importer._warnings);
    }

    /// <summary>The name of the sound a file is a version of: <c>flee_2</c> is a version of <c>flee</c>.</summary>
    public static string FindSoundName(string fileName) => VersionSuffix().Replace(fileName, "");

    private void WriteSound(string file, string path, string sourceName)
    {
        if (!file.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
        {
            throw new ImportException($"{sourceName} is not a WAV file.");
        }

        string folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        string name = FindSoundName(Path.GetFileNameWithoutExtension(file));
        List<string> files;
        try
        {
            // In the order of their numbers, with an unnumbered one first.
            files = [.. Directory.GetFiles(folder, "*.wav")
                .Where(other => FindSoundName(Path.GetFileNameWithoutExtension(other)).Equals(name, StringComparison.OrdinalIgnoreCase))
                .OrderBy(other => FindVersion(Path.GetFileNameWithoutExtension(other)))
                .ThenBy(other => other, StringComparer.Ordinal)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ImportException($"The folder could not be read. {exception.Message}");
        }

        if (files.Count == 0)
        {
            throw new ImportException($"{sourceName} could not be found.");
        }

        TagDocument document = OpenOrCreate(path);
        TagDefinition definition = document.Slot.Definition;
        Tag tag = _fresh ? definition.CreateTag() : document.Slot.Tag;
        TagField field = definition.Struct.Fields.First(field => field.Name == "permutations");
        var before = (ITagBlock)field.Get(tag);
        if (files.Count > field.MaxCount)
        {
            throw new ImportException($"{name} has {files.Count} versions. The most allowed is {field.MaxCount}.");
        }

        List<string> words = FindWords(folder, name);
        var versions = new List<TagStruct>();
        using var samples = new MemoryStream();
        (int rate, int channels) = (0, 0);
        for (int i = 0; i < files.Count; i++)
        {
            string version = Path.GetFileName(files[i]);
            (int thisRate, int thisChannels, byte[] data) = ReadWave(ReadFile(files[i]), version);
            if (i > 0 && (thisRate, thisChannels) != (rate, channels))
            {
                throw new ImportException(
                    $"{version} is {thisRate} Hz with {thisChannels} channels, but {Path.GetFileName(files[0])} is {rate} Hz with {channels}. "
                    + "Every version of a sound has to be the same.");
            }

            (rate, channels) = (thisRate, thisChannels);

            // Keep a volume that was set by hand for this version.
            TagStruct element = i < before.Count ? before[i] : field.Element!.Create();
            versions.Add(Set(field.Element!, element,
                ("name", i < words.Count ? words[i] : Path.GetFileNameWithoutExtension(version)),
                ("start", (int)samples.Length),
                ("length", data.Length)));
            samples.Write(data);
        }

        // Whichever version was asked for, the first is recorded, so that importing again changes nothing.
        string source = sourceName[..(sourceName.LastIndexOf('/') + 1)] + Path.GetFileName(files[0]);
        Save(document, (Tag)Set(definition.Struct, tag,
            ("source", source),
            ("sample_rate", rate),
            ("channels", channels),
            ("permutations", before.With(versions)),
            ("samples", new TagData(samples.GetBuffer().AsSpan(0, (int)samples.Length)))));
    }

    private static int FindVersion(string fileName) =>
        VersionSuffix().Match(fileName) is { Success: true } match && int.TryParse(match.ValueSpan[1..], out int number) ? number : 0;

    /// <summary>What is said in each version of a sound, if a lines file beside it says.</summary>
    private static List<string> FindWords(string folder, string name)
    {
        string file = Path.Combine(folder, LinesFile);
        if (!File.Exists(file))
        {
            return [];
        }

        List<string> words = [];
        foreach (string line in Encoding.UTF8.GetString(ReadFile(file)).Split('\n'))
        {
            int colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon > 0 && !line.TrimStart().StartsWith('#') && line[..colon].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                words.Add(line[(colon + 1)..].Trim());
            }
        }

        return words;
    }

    /// <summary>Reads a WAV file of plain 16-bit samples.</summary>
    private static (int Rate, int Channels, byte[] Samples) ReadWave(byte[] file, string name)
    {
        ReadOnlySpan<byte> bytes = file;
        if (bytes.Length < 12 || !bytes[..4].SequenceEqual("RIFF"u8) || !bytes[8..12].SequenceEqual("WAVE"u8))
        {
            throw new ImportException($"{name} is not a WAV file.");
        }

        (int rate, int channels) = (0, 0);
        ReadOnlySpan<byte> rest = bytes[12..];
        while (rest.Length >= 8)
        {
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(rest[4..]);
            if (size > rest.Length - 8)
            {
                // Some programs leave the length of the last part unset. Take what is there.
                size = (uint)(rest.Length - 8);
            }

            ReadOnlySpan<byte> part = rest.Slice(8, (int)size);
            if (rest[..4].SequenceEqual("fmt "u8))
            {
                if (part.Length < 16)
                {
                    throw new ImportException($"{name} is damaged.");
                }

                // A newer kind of header says "see further on" here, and gives the real format later.
                int format = BinaryPrimitives.ReadUInt16LittleEndian(part);
                format = format == 0xFFFE && part.Length >= 26 ? BinaryPrimitives.ReadUInt16LittleEndian(part[24..]) : format;
                channels = BinaryPrimitives.ReadUInt16LittleEndian(part[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(part[4..]);
                int bits = BinaryPrimitives.ReadUInt16LittleEndian(part[14..]);
                if (format != 1 || bits != 16)
                {
                    throw new ImportException($"{name} is not stored as plain 16-bit samples. Save it as 16-bit PCM.");
                }

                if (channels is < 1 or > 2 || rate < SoundTag.LowestRate || rate > SoundTag.HighestRate)
                {
                    throw new ImportException(
                        $"{name} is {rate} Hz with {channels} channels. Use mono or stereo, from {SoundTag.LowestRate} to {SoundTag.HighestRate} Hz.");
                }
            }
            else if (rest[..4].SequenceEqual("data"u8))
            {
                if (channels == 0)
                {
                    throw new ImportException($"{name} is damaged: its samples come before anything says what they are.");
                }

                int frame = sizeof(short) * channels;
                return (rate, channels, part[..(part.Length / frame * frame)].ToArray());
            }

            // Parts are padded to an even length.
            rest = rest[Math.Min(8 + (int)size + (int)(size % 2), rest.Length)..];
        }

        throw new ImportException($"{name} has no sound in it.");
    }

    [GeneratedRegex(@"_\d+\z")]
    private static partial Regex VersionSuffix();
}
