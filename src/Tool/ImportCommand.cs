using Engine.Core.Importing;
using Engine.Core.Tags;

namespace Tool;

internal enum ImportKind
{
    Model,
    Bitmap,
    Script,
    Sound,
    Dialogue,
    Animations,
    Weapon,
    Level,
}

/// <summary>Runs the import commands.</summary>
internal static class ImportCommand
{
    /// <param name="arguments">The source file, or a folder for a dialogue, then optionally a tag name and --fresh.</param>
    public static int Run(ImportKind kind, IEnumerable<string> arguments)
    {
        List<string> rest = [.. arguments];
        bool fresh = rest.Remove("--fresh");

        // Which way a model or its clips face is remembered in the tag, so this is only needed the first time.
        bool? turn = rest.Remove("--turn") ? true : rest.Remove("--no-turn") ? false : null;

        // A new weapon copies its settings from this one.
        string like = Importer.WeaponTemplate;
        int likeAt = rest.IndexOf("--like");
        if (likeAt >= 0)
        {
            if (kind != ImportKind.Weapon || likeAt + 1 >= rest.Count)
            {
                Console.Error.WriteLine("--like goes with import-weapon, followed by a weapon, such as objects/weapons/pistol/pistol.weapon.");
                return 1;
            }

            like = rest[likeAt + 1];
            like = like.EndsWith(".weapon", StringComparison.Ordinal) ? like : like + ".weapon";
            rest.RemoveRange(likeAt, 2);
        }

        if (rest.Count is 0 or > 2)
        {
            Console.Error.WriteLine(rest.Count > 2
                ? "Expected a source file, and optionally a tag name. A path with spaces in it needs quotes around it."
                : "Expected a source file, and optionally a tag name.");
            return 1;
        }

        if (TagLibrary.FindDefaultFolder() is not string tags)
        {
            Console.Error.WriteLine("No tags folder found.");
            return 1;
        }

        // Files inside /data keep their place: data/objects/crate.glb becomes objects/crate.
        string file = Path.GetFullPath(rest[0]);
        string inData = Path.GetRelativePath(Path.Combine(Path.GetDirectoryName(tags)!, "data"), file).Replace('\\', '/');
        bool isInData = !inData.StartsWith("../", StringComparison.Ordinal) && !Path.IsPathRooted(inData);
        if (rest.Count == 1 && !isInData)
        {
            Console.Error.WriteLine("This file is not in the data folder, so say what to call the tag, such as objects/crate.");
            return 1;
        }

        // The versions of a sound share one tag: flee_1.wav and flee_2.wav both make flee.
        string[] parts = Path.ChangeExtension(inData, null).Split('/');
        parts[^1] = kind == ImportKind.Sound ? Importer.FindSoundName(parts[^1]) : parts[^1];
        if (kind == ImportKind.Animations && Directory.Exists(file))
        {
            // As in Halo: the clips in characters/trooper/animations make characters/trooper/trooper.
            parts = parts.Length > 1 && parts[^1].Equals("animations", StringComparison.OrdinalIgnoreCase) ? parts[..^1] : parts;
            parts = [.. parts, parts[^1]];
        }

        string tagName = rest.Count == 2 ? rest[1] : string.Join('/', parts.Select(Importer.CleanName));

        // A level's second word is the scenario to give it to. Its own tags keep the file's place, as every import's do.
        string? level = null;
        if (kind == ImportKind.Level && rest.Count == 2)
        {
            level = rest[1].EndsWith(".scenario", StringComparison.Ordinal) ? rest[1] : rest[1] + ".scenario";
            tagName = isInData ? string.Join('/', parts.Select(Importer.CleanName)) : Path.ChangeExtension(level, null);
        }

        // Never record a full path: it would differ on every computer and show the user's name.
        string sourceName = isInData ? inData : Path.GetFileName(file);
        try
        {
            var library = new TagLibrary(tags, TagTypes.Engine);
            ImportResult result = kind switch
            {
                ImportKind.Model => Importer.ImportModel(library, file, tagName, sourceName, fresh, turn),
                ImportKind.Weapon => Importer.ImportWeapon(library, file, tagName, sourceName, like, fresh, turn),
                ImportKind.Level => Importer.ImportLevel(library, file, tagName, sourceName, level, fresh),
                ImportKind.Animations => Importer.ImportAnimations(library, file, tagName, sourceName, fresh, turn),
                ImportKind.Bitmap => Importer.ImportBitmap(library, file, tagName, sourceName, fresh),
                ImportKind.Sound => Importer.ImportSound(library, file, tagName, sourceName, fresh),
                ImportKind.Dialogue => Importer.ImportDialogue(library, file, tagName, sourceName, fresh),
                _ => Importer.ImportScript(library, file, tagName, sourceName),
            };
            Report(result);
            return 0;
        }
        catch (ImportException exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    /// <param name="arguments">The level, such as levels/demo.scenario.</param>
    public static int GeneratePathfinding(string[] arguments)
    {
        if (arguments is not [string path] || !path.EndsWith(".scenario", StringComparison.Ordinal)
            || TagLibrary.FindDefaultFolder() is not string tags)
        {
            Console.Error.WriteLine("Expected a level, such as levels/demo.scenario.");
            return 1;
        }

        try
        {
            Report(Importer.GeneratePathfinding(new TagLibrary(tags, TagTypes.Engine), Path.ChangeExtension(path, null)));
            return 0;
        }
        catch (ImportException exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    public static int GenerateLighting(string[] arguments)
    {
        string quality = arguments.Length > 1 ? arguments[1] : "draft";
        if (arguments.Length is < 1 or > 2 || !arguments[0].EndsWith(".scenario", StringComparison.Ordinal)
            || quality is not ("draft" or "final") || TagLibrary.FindDefaultFolder() is not string tags)
        {
            Console.Error.WriteLine("Expected a level, such as levels/room/room.scenario, and then draft or final if you like.");
            return 1;
        }

        try
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Report(Importer.GenerateLighting(
                new TagLibrary(tags, TagTypes.Engine), Path.ChangeExtension(arguments[0], null),
                quality == "final" ? LightmapQuality.Final : LightmapQuality.Draft, out string summary));
            Console.WriteLine($"{summary} It took {watch.Elapsed.TotalSeconds:0.0} seconds.");
            return 0;
        }
        catch (ImportException exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    public static int GenerateJumps(string[] arguments)
    {
        if (arguments is not [string path] || !path.EndsWith(".scenario", StringComparison.Ordinal)
            || TagLibrary.FindDefaultFolder() is not string tags)
        {
            Console.Error.WriteLine("Expected a level, such as levels/demo.scenario.");
            return 1;
        }

        try
        {
            Report(Importer.GenerateJumps(new TagLibrary(tags, TagTypes.Engine), Path.ChangeExtension(path, null), out int count));
            Console.WriteLine($"Made {count} jumps.");
            return 0;
        }
        catch (ImportException exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    public static int GenerateCrateMarkers(string[] arguments)
    {
        if (arguments is not [string path] || !path.EndsWith(".scenario", StringComparison.Ordinal)
            || TagLibrary.FindDefaultFolder() is not string tags)
        {
            Console.Error.WriteLine("Expected a level, such as levels/demo.scenario.");
            return 1;
        }

        try
        {
            ImportResult result = Importer.GenerateCrateMarkers(new TagLibrary(tags, TagTypes.Engine), Path.ChangeExtension(path, null));
            Report(result);
            if (result.Tags.Count == 0)
            {
                Console.WriteLine("Nothing changed.");
            }

            return 0;
        }
        catch (ImportException exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    private static void Report(ImportResult result)
    {
        foreach (string warning in result.Warnings)
        {
            Console.WriteLine($"warning: {warning}");
        }

        foreach (string tag in result.Tags)
        {
            Console.WriteLine($"wrote {tag}");
        }
    }
}
