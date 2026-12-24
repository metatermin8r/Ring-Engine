using System.Numerics;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Editor;

/// <summary>
/// Changes to a level's recordings. Each gives back a changed copy of the level and
/// leaves the one it was given alone, like every other edit (Law 1).
/// </summary>
public static class RecordingEdits
{
    /// <summary>Why a recording cannot be called something, or null if it can. Scripts write the name as a bare word.</summary>
    public static string? FindNameProblem(ScenarioTag scenario, string name)
    {
        if (name.Length == 0)
        {
            return "Give the recording a name.";
        }

        if (!name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '_'))
        {
            return "A recording's name can have letters, digits and underscores only, because scripts write it as a bare word.";
        }

        return scenario.Recordings.Any(recording => recording.Name == name) ? $"The level already has a recording called '{name}'."
            : scenario.Recordings.Count == ScenarioTag.MaxRecordings ? $"A level can have {ScenarioTag.MaxRecordings} recordings at most."
            : null;
    }

    /// <summary>A copy of the level with a recording added at the end. The name must have no problem.</summary>
    /// <param name="definition">The scenario tag's fields.</param>
    /// <param name="unitName">The placed unit it was recorded on, or empty for the player.</param>
    /// <param name="isUnchecked">True if the unit had no name, so Tool cannot play the recording again to check it.</param>
    /// <param name="setup">The script lines that were run just before it was recorded, one to a line.</param>
    public static ScenarioTag Add(
        TagStructDefinition definition, ScenarioTag scenario, string name, string unitName, bool isUnchecked, ReadOnlySpan<PlayerInput> ticks,
        (Vector3 Position, Quaternion Rotation) start, (Vector3 Position, Quaternion Rotation) end, string setup = "")
    {
        byte[] stream = RecordingStream.Write(ticks);
        var data = new byte[scenario.RecordingData.Bytes.Length + stream.Length];
        scenario.RecordingData.Bytes.CopyTo(data);
        stream.CopyTo(data.AsSpan(scenario.RecordingData.Bytes.Length));

        TagField field = definition.Fields.First(field => field.Name == "recordings");
        TagStruct recording = field.Element!.Create();
        foreach ((string part, object value) in new (string, object)[]
        {
            ("name", name), ("unit_name", unitName), ("unchecked", isUnchecked), ("setup", setup), ("length", ticks.Length),
            ("start_position", Round(start.Position, 3)), ("start_rotation", Round(Angles.FromQuaternion(start.Rotation), 2)),
            ("end_position", Round(end.Position, 3)), ("end_rotation", Round(Angles.FromQuaternion(end.Rotation), 2)),
            ("data_offset", scenario.RecordingData.Bytes.Length), ("data_length", stream.Length),
        })
        {
            recording = TagEdits.Set(field.Element, recording, part, value);
        }

        TagStruct changed = definition.With(scenario, field, TagEdits.Insert(field, scenario.Recordings, scenario.Recordings.Count, recording));
        return (ScenarioTag)TagEdits.Set(definition, changed, "recording_data", new TagData(data));
    }

    /// <summary>A copy of the level with where one recording ends changed.</summary>
    public static ScenarioTag SetEnd(TagStructDefinition definition, ScenarioTag scenario, int index, (Vector3 Position, Quaternion Rotation) end)
    {
        TagField field = definition.Fields.First(field => field.Name == "recordings");
        TagStruct recording = TagEdits.Set(field.Element!, scenario.Recordings[index], "end_position", Round(end.Position, 3));
        recording = TagEdits.Set(field.Element!, recording, "end_rotation", Round(Angles.FromQuaternion(end.Rotation), 2));
        return (ScenarioTag)definition.With(scenario, field, TagEdits.Replace(scenario.Recordings, index, recording));
    }

    /// <summary>A copy of the level without one recording. Its controls are taken out of the data, and the rest close up.</summary>
    public static ScenarioTag Remove(TagStructDefinition definition, ScenarioTag scenario, int index)
    {
        TagField field = definition.Fields.First(field => field.Name == "recordings");
        var data = new List<byte>();
        ITagBlock recordings = field.EmptyBlock!;
        for (int i = 0; i < scenario.Recordings.Count; i++)
        {
            if (i == index)
            {
                continue;
            }

            ReadOnlySpan<byte> stream = scenario.FindRecordingData(i);
            TagStruct kept = TagEdits.Set(field.Element!, scenario.Recordings[i], "data_offset", data.Count);
            kept = TagEdits.Set(field.Element!, kept, "data_length", stream.Length);
            data.AddRange(stream);
            recordings = TagEdits.Insert(field, recordings, recordings.Count, kept);
        }

        TagStruct changed = definition.With(scenario, field, recordings);
        return (ScenarioTag)TagEdits.Set(definition, changed, "recording_data", data.Count == 0 ? TagData.Empty : new TagData([.. data]));
    }

    private static Vector3 Round(Vector3 value, int digits) =>
        new(MathF.Round(value.X, digits), MathF.Round(value.Y, digits), MathF.Round(value.Z, digits));
}

/// <summary>How one recording did when it was played again to check it.</summary>
/// <param name="Problem">Why it could not be played, or null.</param>
/// <param name="Distance">How far from where it used to end it ended this time, in meters.</param>
/// <param name="Angle">And how far round from the way it used to face, in degrees.</param>
public readonly record struct RecordingResult(string Name, string? Problem, float Distance, float Angle)
{
    /// <summary>True if it ends where it did when it was recorded.</summary>
    public bool IsGood => Problem is null && Distance <= RecordingCheck.Slack && Angle <= RecordingCheck.SlackAngle;
}

/// <summary>
/// Plays recordings again to see that they still end where they did. A recording
/// holds what was at the controls and not where anything went, so a change to the
/// unit's tag, or to what is in its way, changes where it ends up. Halo kept old
/// copies of its vehicles' tags for this reason. Here Tool says which recordings
/// have drifted, as decided.
/// </summary>
public static class RecordingCheck
{
    /// <summary>How far off counts as the same place, in meters. Where a recording ends is written down to the millimeter.</summary>
    public const float Slack = 0.02f;

    /// <summary>And how far round counts as facing the same way, in degrees.</summary>
    public const float SlackAngle = 0.5f;

    /// <summary>
    /// Plays one recording from its start in a level that has just begun, on the unit it
    /// was recorded on, and says where the unit ends up. This is the same every time for
    /// the same tags, whatever was going on when the recording was made.
    /// </summary>
    /// <param name="problem">Why it could not be played, or null.</param>
    public static (Vector3 Position, Quaternion Rotation)? Replay(Level level, int index, out string? problem)
    {
        Recording recording = level.Scenario.Recordings[index];
        if (recording.Unchecked)
        {
            problem = "It was recorded on a unit with no name, so there is nothing to play it on.";
            return null;
        }

        using var world = new World(level, new TextScriptOutput(TextWriter.Null));
        DatumHandle unit = world.Player.Biped;
        if (recording.UnitName.Length > 0)
        {
            unit = DatumHandle.None;
            for (int i = 0; i < level.Placements.Length && unit.IsNone; i++)
            {
                unit = level.Placements[i].Name == recording.UnitName ? world.Objects.FindPlaced(i) : unit;
            }
        }

        if (unit.IsNone)
        {
            problem = recording.UnitName.Length > 0
                ? $"Nothing called '{recording.UnitName}' is in the level when it starts."
                : "The level has no player to play it on.";
            return null;
        }

        if (!world.Recordings.Place(unit, index))
        {
            problem = "It cannot be played. Its unit is neither a biped nor a vehicle.";
            return null;
        }

        // Whatever was set going before the take is set going again, so that what it was recorded alongside is there.
        problem = RunSetup(world, recording.Setup);
        if (problem is not null)
        {
            return null;
        }

        if (!world.Recordings.Play(unit, index, PlaybackEnd.Hover))
        {
            problem = "It cannot be played. It may be damaged.";
            return null;
        }

        for (int i = 0; i < recording.Length; i++)
        {
            world.Update();
        }

        problem = world.Objects.Exists(unit) ? null : "Its unit was gone before it ended.";
        return problem is null ? FindTransform(world, unit) : null;
    }

    /// <summary>The lines of a recording's set-up that do something: not the empty ones, and not the comments.</summary>
    public static IEnumerable<string> ListSetupLines(string setup) =>
        setup.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(line => !line.StartsWith(';'));

    /// <summary>
    /// Runs a recording's set-up lines, as the console would run each of them. Halo's
    /// editor asks for these before it records: they put units where they should be,
    /// load them into vehicles, or start other recordings to record alongside.
    /// </summary>
    /// <returns>What went wrong with the first line that failed, or null.</returns>
    public static string? RunSetup(World world, string setup)
    {
        foreach (string line in ListSetupLines(setup))
        {
            if (world.Evaluate(line).Error is string error)
            {
                return $"The set-up line {line} did not run. {error}";
            }
        }

        return null;
    }

    /// <summary>Where a unit is and which way it faces. A biped faces the way it looks.</summary>
    internal static (Vector3 Position, Quaternion Rotation) FindTransform(World world, DatumHandle unit)
    {
        Objects.ObjectData data = world.Objects.Get(unit);
        return (data.Position, data.Type == Objects.ObjectType.Biped ? Objects.BipedSystem.AimRotation(world.Bipeds.Get(unit)) : data.Rotation);
    }

    /// <summary>Plays every recording of a level again, and says how each did.</summary>
    public static IReadOnlyList<RecordingResult> CheckAll(Level level)
    {
        var results = new List<RecordingResult>();
        for (int i = 0; i < level.Scenario.Recordings.Count; i++)
        {
            Recording recording = level.Scenario.Recordings[i];
            if (Replay(level, i, out string? problem) is not var (position, rotation))
            {
                results.Add(new RecordingResult(recording.Name, problem, 0, 0));
                continue;
            }

            float turned = MathF.Abs(Quaternion.Dot(Quaternion.Normalize(rotation), Angles.ToQuaternion(recording.EndRotation)));
            results.Add(new RecordingResult(
                recording.Name, null, Vector3.Distance(position, recording.EndPosition),
                2 * MathF.Acos(Math.Clamp(turned, 0, 1)) * (180 / MathF.PI)));
        }

        return results;
    }
}
