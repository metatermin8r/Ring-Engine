using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Engine.Core.Importing;
using Engine.Core.Rendering;
using Engine.Core.Tags;

namespace Engine.Core.Editor;

/// <summary>Something to put in Blender's scene where the engine has it while the character stands at rest.</summary>
/// <param name="Bone">The bone it moves with, or "" for none.</param>
/// <param name="Position">In Blender's axes, which have Z up.</param>
public record BlenderPlace(string Name, string Bone, Vector3 Position, Quaternion Rotation, Vector3 Scale);

/// <summary>A weapon to show in Blender. It is never sent back.</summary>
/// <param name="File">Its glTF file.</param>
public sealed record BlenderHelper(string Name, string File, string Bone, Vector3 Position, Quaternion Rotation, Vector3 Scale)
    : BlenderPlace(Name, Bone, Position, Rotation, Scale);

/// <summary>A marker to show in Blender, where it can be moved.</summary>
/// <param name="FromSource">True if it follows the source file, so that Blender's own idea of where it is stands.</param>
/// <param name="ShownPosition">Where the tag has it, as the tag stores it.</param>
public sealed record BlenderMarker(
    string Name, string Bone, Vector3 Position, Quaternion Rotation, bool FromSource, Vector3 ShownPosition, Vector3 ShownRotation)
    : BlenderPlace(Name, Bone, Position, Rotation, Vector3.One);

/// <summary>
/// What "Open in Blender" hands to Blender: which file to open, which clip and frame
/// to show, the weapons the character carries and where its markers are. It is
/// written as a small file that <c>scripts/open-in-blender.py</c> reads.
/// </summary>
/// <remarks>
/// An editor's tool. Nothing here is used by a level, and Blender is not something the
/// engine needs: without it, only this button does nothing.
/// </remarks>
public sealed class BlenderJob
{
    /// <summary>The name under which a marker in Blender remembers where the tag had it.</summary>
    public const string ShownName = "ring_engine_shown";

    /// <summary>Set this to Blender's program to use one that is not in the usual place.</summary>
    public const string BlenderVariable = "RING_BLENDER";

    private static readonly Matrix4x4 Turn = Matrix4x4.CreateRotationY(MathF.PI);

    private BlenderJob()
    {
    }

    /// <summary>The character's .blend. It sits beside the source file and has the same name.</summary>
    public string WorkingFile { get; private init; } = "";

    /// <summary>The glTF file that saving in Blender writes, which is the one the model was imported from.</summary>
    public string Source { get; private init; } = "";

    /// <summary>True if there is no .blend yet, so that one is made from the source file.</summary>
    public bool MakesWorkingFile { get; private init; }

    public float FramesPerSecond { get; private init; } = 30;

    /// <summary>The clip to show, by its name in the source file. "" for none.</summary>
    public string Clip { get; private init; } = "";

    public int Frame { get; private init; }

    public IReadOnlyList<BlenderHelper> Helpers { get; private init; } = [];

    public IReadOnlyList<BlenderMarker> Markers { get; private init; } = [];

    /// <summary>Something the user should know before starting, or null.</summary>
    public string? Note { get; private init; }

    /// <summary>
    /// For a player's arms: true to put a camera where the player's eye is, seeing as much
    /// as the game does, so that looking through it in Blender is what the game shows.
    /// </summary>
    public bool HasEye { get; private init; }

    /// <summary>True if the file faces +Z, as most programs make them, and so is turned round when it is imported.</summary>
    public bool IsTurned { get; private init; }

    /// <summary>Works out the job for what a preview is showing.</summary>
    /// <param name="clip">Which of the graph's clips is showing, or -1.</param>
    /// <param name="seconds">How far into it.</param>
    /// <param name="problem">Why there is nothing Blender can open, or null.</param>
    public static BlenderJob? Make(TagLibrary library, PreviewScene scene, int clip, float seconds, out string? problem)
    {
        problem = null;
        if (scene.Model is not ModelTag model)
        {
            problem = "There is no model to open.";
            return null;
        }

        // The file to work on is the one the clips come from, if that is a file of its own:
        // a weapon's first-person clips are, and hold the arms again. Otherwise the model's.
        string data = Importer.FindDataFolder(library);
        string clipsFile = scene.Graph is { Source.Length: > 0 } clips ? Path.GetFullPath(Path.Combine(data, clips.Source)) : "";
        bool isClipsFile = clipsFile.Length > 0 && scene.Graph!.Source != model.Source && IsGltf(clipsFile) && File.Exists(clipsFile);
        string source = isClipsFile ? clipsFile : Path.GetFullPath(Path.Combine(data, model.Source));
        if (!isClipsFile && (model.Source.Length == 0 || !IsGltf(source) || !File.Exists(source)))
        {
            problem = model.Source.Length == 0 ? "This model was not imported from a file."
                : $"Its source file, {model.Source}, is not in the data folder.";
            return null;
        }

        AnimationClip? showing = scene.Graph is not null && (uint)clip < (uint)scene.Graph.Animations.Count ? scene.Graph.Animations[clip] : null;
        float rate = showing?.FramesPerSecond ?? scene.Graph?.Animations.FirstOrDefault()?.FramesPerSecond ?? 30;
        string workingFile = Path.ChangeExtension(source, ".blend");
        Matrix4x4 unturn = model.TurnAround ? Turn : Matrix4x4.Identity;

        var helpers = new List<BlenderHelper>();
        AddHelper(helpers, data, model, unturn, "weapon in hand", scene.Held, scene.Hand, scene.Grip);
        AddHelper(helpers, data, model, unturn, "weapon stowed", scene.Stowed, scene.StowAt, ModelTag.StowMarker);

        // Markers belong to the model's own file. In a file of clips they would be moved to no effect, so they are left out.
        var markers = new List<BlenderMarker>();
        for (int i = 0; i < model.Markers.Count && !isClipsFile; i++)
        {
            ModelMarker marker = model.Markers[i];
            if (ToBlender(Poser.FindRestMarker(model, i) * unturn) is var (position, rotation, _))
            {
                markers.Add(new BlenderMarker(
                    marker.Name, FindBone(model, marker.Node), position, rotation, marker.FromSource, marker.Position, marker.Rotation));
            }
        }

        return new BlenderJob
        {
            WorkingFile = workingFile,
            Source = source,
            MakesWorkingFile = !File.Exists(workingFile),
            FramesPerSecond = rate,
            Clip = showing?.Name ?? "",
            Frame = showing is null ? 0 : Math.Clamp((int)MathF.Round(seconds * rate), 0, showing.FrameCount - 1),
            Helpers = helpers,
            Markers = markers,
            Note = !isClipsFile && scene.Graph is { Source.Length: > 0 } graph && graph.Source != model.Source
                ? $"Its clips come from {graph.Source}, which is another file, so they are not in the scene and saving will not change them."
                : null,
            HasEye = scene.IsFirstPerson,
            IsTurned = model.TurnAround,
        };
    }

    /// <summary>The job as the text of the file the script reads.</summary>
    /// <param name="report">A file for the script to write what it has to say to, or null.</param>
    public string ToJson(string? report = null)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("working_file", WorkingFile);
            writer.WriteString("source", Source);
            writer.WriteString("make_from", MakesWorkingFile ? Source : "");
            writer.WriteNumber("frames_per_second", (int)MathF.Round(FramesPerSecond));
            writer.WriteString("clip", Clip);
            writer.WriteNumber("frame", Frame);
            if (report is not null)
            {
                writer.WriteString("report", report);
            }

            if (HasEye)
            {
                writer.WriteStartObject("camera");
                writer.WriteNumber("field_of_view", MathF.Round(Rendering.FlyCamera.FieldOfView * 180 / MathF.PI, 3));
                writer.WriteBoolean("turned", IsTurned);
                writer.WriteEndObject();
            }

            writer.WriteStartArray("helpers");
            foreach (BlenderHelper helper in Helpers)
            {
                writer.WriteStartObject();
                writer.WriteString("file", helper.File);
                WritePlace(writer, helper);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("markers");
            foreach (BlenderMarker marker in Markers)
            {
                writer.WriteStartObject();
                writer.WriteBoolean("from_source", marker.FromSource);
                WriteNumbers(writer, "shown", [
                    marker.ShownPosition.X, marker.ShownPosition.Y, marker.ShownPosition.Z,
                    marker.ShownRotation.X, marker.ShownRotation.Y, marker.ShownRotation.Z]);
                WritePlace(writer, marker);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Where Blender is on this computer, or null if it cannot be found.</summary>
    public static string? FindBlender()
    {
        if (Environment.GetEnvironmentVariable(BlenderVariable) is { Length: > 0 } named)
        {
            return File.Exists(named) ? named : null;
        }

        // Windows: the newest of the versions in the usual place.
        string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Blender Foundation");
        if (home.Length > "Blender Foundation".Length + 1 && Directory.Exists(home))
        {
            string? newest = Directory.GetDirectories(home)
                .Where(folder => File.Exists(Path.Combine(folder, "blender.exe")))
                .OrderByDescending(folder => FindVersion(Path.GetFileName(folder)))
                .FirstOrDefault();
            if (newest is not null)
            {
                return Path.Combine(newest, "blender.exe");
            }
        }

        // Anywhere else: wherever the system would find it.
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (string name in (string[])["blender", "blender.exe"])
            {
                if (File.Exists(Path.Combine(folder, name)))
                {
                    return Path.Combine(folder, name);
                }
            }
        }

        return null;
    }

    /// <summary>The script Blender runs, which is in the repository's scripts folder. Null if it is not there.</summary>
    public static string? FindScript(TagLibrary library)
    {
        string script = Path.Combine(Path.GetDirectoryName(library.Folder)!, "scripts", "open-in-blender.py");
        return File.Exists(script) ? script : null;
    }

    /// <summary>What to start Blender with: the .blend if there is one, then the script and the job.</summary>
    public List<string> ListArguments(string script, string jobFile)
    {
        List<string> arguments = MakesWorkingFile ? [] : [WorkingFile];
        arguments.AddRange(["--python", script, "--", jobFile]);
        return arguments;
    }

    /// <summary>Writes the job where Blender can read it and starts Blender, which then carries on by itself.</summary>
    /// <returns>Why it could not be started, or null.</returns>
    public string? Start(string blender, string script)
    {
        try
        {
            string folder = Path.Combine(Path.GetTempPath(), "ring-engine");
            Directory.CreateDirectory(folder);
            string jobFile = Path.Combine(folder, $"open-in-blender-{Path.GetFileNameWithoutExtension(WorkingFile)}.json");
            File.WriteAllText(jobFile, ToJson());
            var start = new ProcessStartInfo(blender) { UseShellExecute = false };
            foreach (string argument in ListArguments(script, jobFile))
            {
                start.ArgumentList.Add(argument);
            }

            using Process? process = Process.Start(start);
            return process is null ? "Blender did not start." : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return $"Blender could not be started. {exception.Message}";
        }
    }

    /// <summary>Adds a carried model, placed where the engine draws it: its marker on the carrier's marker.</summary>
    private static void AddHelper(
        List<BlenderHelper> helpers, string data, ModelTag model, Matrix4x4 unturn, string name, ModelTag? carried, string at, string by)
    {
        if (carried is null || model.FindMarker(at) is not (>= 0 and int marker))
        {
            return;
        }

        string file = Path.GetFullPath(Path.Combine(data, carried.Source));
        if (carried.Source.Length == 0 || !IsGltf(file) || !File.Exists(file))
        {
            return;
        }

        Matrix4x4 place = Poser.FindRestMarker(model, marker);
        if (carried.FindMarker(by) is >= 0 and int grip && Matrix4x4.Invert(Poser.FindRestMarker(carried, grip), out Matrix4x4 toGrip))
        {
            place = toGrip * place;
        }

        // Both tags may have been turned round when they were imported. Blender has them as their files do.
        Matrix4x4 world = (carried.TurnAround ? Turn : Matrix4x4.Identity) * place * unturn;
        if (ToBlender(world) is var (position, rotation, scale))
        {
            helpers.Add(new BlenderHelper(name, file, FindBone(model, model.Markers[marker].Node), position, rotation, scale));
        }
    }

    /// <summary>Turns a place in a glTF file, which has Y up, into Blender's, which has Z up. Null if it cannot be taken apart.</summary>
    private static (Vector3 Position, Quaternion Rotation, Vector3 Scale)? ToBlender(Matrix4x4 place) =>
        Matrix4x4.Decompose(place, out Vector3 scale, out Quaternion rotation, out Vector3 position)
            ? (new Vector3(position.X, -position.Z, position.Y), new Quaternion(rotation.X, -rotation.Z, rotation.Y, rotation.W),
                new Vector3(scale.X, scale.Z, scale.Y))
            : null;

    private static string FindBone(ModelTag model, int node) => (uint)node < (uint)model.Nodes.Count ? model.Nodes[node].Name : "";

    private static bool IsGltf(string file) => Path.GetExtension(file).ToLowerInvariant() is ".glb" or ".gltf";

    /// <summary>The version in a folder's name, such as "Blender 4.1", so that the newest can be found.</summary>
    private static Version FindVersion(string name)
    {
        string digits = new([.. name.Where(c => char.IsAsciiDigit(c) || c == '.')]);
        return Version.TryParse(digits.Contains('.', StringComparison.Ordinal) ? digits : digits + ".0", out Version? version) ? version : new Version(0, 0);
    }

    private static void WritePlace(Utf8JsonWriter writer, BlenderPlace place)
    {
        writer.WriteString("name", place.Name);
        writer.WriteString("bone", place.Bone);
        WriteNumbers(writer, "position", [place.Position.X, place.Position.Y, place.Position.Z]);

        // Blender writes a rotation with W first.
        WriteNumbers(writer, "rotation", [place.Rotation.W, place.Rotation.X, place.Rotation.Y, place.Rotation.Z]);
        WriteNumbers(writer, "scale", [place.Scale.X, place.Scale.Y, place.Scale.Z]);
    }

    private static void WriteNumbers(Utf8JsonWriter writer, string name, ReadOnlySpan<float> numbers)
    {
        writer.WriteStartArray(name);
        foreach (float number in numbers)
        {
            writer.WriteRawValue(number.ToString("R", CultureInfo.InvariantCulture));
        }

        writer.WriteEndArray();
    }
}
