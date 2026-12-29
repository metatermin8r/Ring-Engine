using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Editor;

/// <summary>An object placed in the level, whether or not it exists right now.</summary>
/// <param name="Block">The block of the scenario it is in, such as <c>crates</c>.</param>
/// <param name="Part">For a jump, 0 is where it starts and 1 is where it ends. Otherwise always 0.</param>
/// <param name="Encounter">For something that belongs to a squad, which encounter that is in. Otherwise -1.</param>
/// <param name="Squad">Which squad of that encounter.</param>
/// <param name="Hint">For a point of a flight hint, which hint. Otherwise -1.</param>
public readonly record struct PlacedObject(string Block, int Index, int Part = 0, int Encounter = -1, int Squad = -1, int Hint = -1);

/// <summary>
/// A level that is open for editing and running at the same time. Everything here
/// changes the scenario tag; the running world then catches up. Knows nothing
/// about windows or the mouse.
/// </summary>
public sealed class LevelEditor
{
    /// <summary>Player starts are placed like objects, but nothing is ever made from them.</summary>
    public const string StartBlock = "player_starts";

    /// <summary>So are jumps, except that each has two ends to place.</summary>
    public const string JumpBlock = "jump_hints";

    /// <summary>Flight hints are lists of points, and each point is placed and moved by itself.</summary>
    public const string FlightHintBlock = "flight_hints";
    public const string FlightPointBlock = "points";

    /// <summary>Where each actor of a squad appears. These are inside a squad, which is inside an encounter.</summary>
    public const string StartingLocationBlock = "starting_locations";

    /// <summary>Where a squad patrols. Like player starts, nothing is ever made from them.</summary>
    public const string MovePositionBlock = "move_positions";

    /// <summary>Where the actors of an encounter may stand. These are inside an encounter, beside its squads.</summary>
    public const string FiringPositionBlock = "firing_positions";

    /// <summary>Boxes that scripts test. Nothing is ever made from them either.</summary>
    public const string VolumeBlock = "trigger_volumes";

    /// <summary>Places that scripts move things to.</summary>
    public const string FlagBlock = "cutscene_flags";

    /// <summary>Places that scripts put the camera.</summary>
    public const string CameraBlock = "camera_points";

    /// <summary>Decals put in the level by hand. They are drawn, and nothing is made from them.</summary>
    public const string DecalBlock = "decals";

    /// <summary>Level planes with fog under them. They are drawn, and nothing is made from them.</summary>
    public const string FogBlock = "fog_planes";

    /// <summary>Talk that scripts start by name. A conversation is not anywhere, so it cannot be moved.</summary>
    public const string ConversationBlock = "ai_conversations";

    private const string DecalPalette = "decal_palette";

    private const string EncounterBlock = "encounters";
    private const string SquadBlock = "squads";
    private const string PlatoonBlock = "platoons";
    private const string ActorPalette = "actor_palette";

    private static readonly Vector3 MarkerSize = new(0.3f);

    /// <summary>In the same order as the running level's placements. Squads' actors come after all of these.</summary>
    private static readonly (string Type, string Block, string Palette)[] Kinds =
    [
        ("scenery", "scenery", "scenery_palette"),
        ("crate", "crates", "crate_palette"),
        ("biped", "bipeds", "biped_palette"),
        ("weapon", "weapons", "weapon_palette"),
        ("device_machine", "machines", "machine_palette"),
        ("vehicle", "vehicles", "vehicle_palette"),
    ];

    private readonly IScriptOutput _output;
    private readonly Dictionary<PlacedObject, int> _placements = [];
    private PlacedObject[] _placed = [];
    private string _scriptErrors = "";
    private Tag _applied;
    private Tag? _appliedNavmesh;
    private bool _tagsWereReloaded;
    private TagDocument? _navmesh;

    // Remembers the last answer, because it is asked for on every frame.
    private ScenarioTag? _checked;
    private NavmeshTag? _checkedNavmesh;
    private bool _needsPathfinding;

    /// <param name="document">A scenario tag that is open in a workspace.</param>
    public LevelEditor(TagDocument document, IScriptOutput output)
    {
        Document = document;
        ScriptFile = new ScriptFollower(document);
        Hidden = new HiddenThings(this);
        _output = output;
        (_applied, _appliedNavmesh) = FindTags();
        World = new World(LoadLevel(), output);
        Clock = new WorldClock(World);
    }

    public TagDocument Document { get; }

    /// <summary>The file the level's script is written in.</summary>
    public ScriptFollower ScriptFile { get; }

    /// <summary>What is hidden from view while editing.</summary>
    public HiddenThings Hidden { get; }

    /// <summary>Everything that has been edited: the level, and its navmesh once that has been generated here.</summary>
    public IEnumerable<TagDocument> Documents => _navmesh is null ? [Document] : [_navmesh, Document];

    public bool IsDirty => Documents.Any(document => document.IsDirty);

    public World World { get; }

    public WorldClock Clock { get; }

    /// <summary>Levels open paused, so that nothing moves before you have looked at it.</summary>
    public bool IsRunning { get; set; }

    public PlacedObject? Selection { get; set; }

    /// <summary>True if the level has no navmesh, or has changed since it was generated.</summary>
    public bool NeedsPathfinding
    {
        get
        {
            var scenario = (ScenarioTag)Document.Slot.Tag;
            if (_checked != scenario || _checkedNavmesh != scenario.Navmesh.Tag)
            {
                (_checked, _checkedNavmesh) = (scenario, scenario.Navmesh.Tag);
                _needsPathfinding = _checkedNavmesh?.BakedFrom != NavmeshSource.FindHash(scenario);
            }

            return _needsPathfinding;
        }
    }

    /// <summary>
    /// Starts the level again with the player put back where they were. The walls and floors have changed
    /// under whoever was standing on them, and that is what the constitution says happens then.
    /// </summary>
    private void RestartWhereTheyAre()
    {
        DatumHandle player = World.Player.Biped;
        (Vector3 Position, Quaternion Rotation)? place = World.Objects.Exists(player)
            ? (World.Objects.Get(player).Position, World.Objects.Get(player).Rotation) : null;
        Reset();
        if (place is var (position, rotation) && World.Objects.Exists(World.Player.Biped))
        {
            World.Objects.SetTransform(World.Player.Biped, position, rotation);
        }
    }

    /// <summary>A source written this recently may still be being written, so it is left for the next look.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(500);

    // When the file the level's walls and floors came from was written, the last time it was looked at. 0 before the first look.
    private long _structureWritten;
    private bool _structureIsWaiting;

    /// <summary>
    /// Imports the level's walls and floors again when the file they came from has been written since the
    /// last look, as when a level editor exports over it, and starts the level again with the player where
    /// they were. It is what Tool's import-level does, done here so that nobody has to run it. Call it about
    /// once a second. Nothing is imported while the level has unsaved changes, which an import would write over.
    /// </summary>
    /// <returns>What to tell whoever is using the editor. Nothing if nothing happened.</returns>
    public List<EditorMessage> FollowStructureSource(TagWorkspace workspace)
    {
        if (((ScenarioTag)Document.Slot.Tag).Structure is not { Slot: { State: TagState.Loaded } slot, Tag: StructureTag { Source.Length: > 0 } structure })
        {
            return [];
        }

        string source = Path.GetFullPath(Path.Combine(Importer.FindDataFolder(workspace.Library), structure.Source));
        if (!File.Exists(source))
        {
            return [];
        }

        long written = File.GetLastWriteTimeUtc(source).Ticks;
        if (_structureWritten == 0 || written == _structureWritten)
        {
            // The first sight of it, or nothing new. Only a change from now on counts.
            _structureWritten = written;
            return [];
        }

        if (written > DateTime.UtcNow.Ticks - Settle.Ticks)
        {
            return [];
        }

        if (IsDirty)
        {
            // Said once, and looked at again every time until the level is saved.
            bool wasWaiting = _structureIsWaiting;
            _structureIsWaiting = true;
            return wasWaiting ? [] : [new EditorMessage($"{structure.Source} has changed. Save the level, and its walls and floors will be imported again.", IsError: true)];
        }

        (_structureWritten, _structureIsWaiting) = (written, false);
        try
        {
            ImportResult result = Importer.ImportLevel(workspace.Library, source, Path.ChangeExtension(slot.Path, null), structure.Source, Document.Path);
            workspace.Accept(result.Tags);
            workspace.ReloadChanged();
            RestartWhereTheyAre();
            return
            [
                new EditorMessage($"Imported the level's walls and floors again from {structure.Source}. The level has started again, and you are where you were."),
                .. result.Warnings.Select(warning => new EditorMessage(warning)),
            ];
        }
        catch (ImportException exception)
        {
            return [new EditorMessage($"{structure.Source} changed and could not be imported. {exception.Message}", IsError: true)];
        }
    }

    /// <summary>
    /// Picks up tags that another program has changed on disk, such as a model saved in
    /// Lifeworker, and carries on with the level as it is: nothing starts again. Halo's
    /// later tools do the same. A tag that is open here with unsaved changes is left alone.
    /// </summary>
    /// <param name="workspace">The workspace the level's document is open in.</param>
    /// <returns>The tags that were read again.</returns>
    public List<TagSlot> ReloadChangedTags(TagWorkspace workspace)
    {
        List<TagSlot> reloaded = workspace.ReloadChanged();
        if (reloaded.Exists(slot => slot.Tag is StructureTag) && World.Tick > 0)
        {
            RestartWhereTheyAre();
        }
        else if (reloaded.Count > 0)
        {
            _tagsWereReloaded = true;
            ApplyEdits();
        }

        return reloaded;
    }

    /// <summary>
    /// What a vehicle is to actors, for the States overlay: who it is open to, how much
    /// more it can take, and who is in each seat or on their way to it.
    /// </summary>
    public static string DescribeVehicle(World world, DatumHandle vehicle)
    {
        VehicleData data = world.Vehicles.Get(vehicle);
        var tag = (VehicleTag)world.Objects.GetDefinition(vehicle);
        var text = new System.Text.StringBuilder();
        if (data.DestroyedAt != 0)
        {
            return "wreck";
        }

        if (data.IsEnterable == 0)
        {
            text.Append("closed to actors");
        }
        else
        {
            float reach = data.EnterableDistance > 0 ? data.EnterableDistance : VehicleSystem.UsualEnterableDistance;
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"open to actors within {reach:0.#} m");
            if (data.EnterableTeam != Team.None)
            {
                text.Append(System.Globalization.CultureInfo.InvariantCulture, $", {data.EnterableTeam} only");
            }

            if (data.EnterableAi != 0)
            {
                text.Append(", one encounter or squad only");
            }

            if (data.EnterableActor != 0)
            {
                text.Append(", one kind of actor only");
            }
        }

        if (tag.Health > 0)
        {
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"\nhealth {world.Vehicles.FindHealth(vehicle) * 100:0}%");
        }

        for (int seat = 0; seat < tag.Seats.Count; seat++)
        {
            string who = !world.Objects.Exists(data.Riders[seat]) ? world.Actors.Riding.IsClaimed(vehicle, seat) ? "claimed" : "empty"
                : data.Riders[seat] == world.Player.Biped ? "the player"
                : world.Actors.Get(data.Riders[seat]).IsActive ? "an actor" : "someone";
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"\n{tag.Seats[seat].Label}: {who}");
        }

        return text.ToString();
    }

    /// <summary>
    /// An actor's vehicle record, for the States overlay: the seat it is in, or the
    /// seat it is on its way to. "" if it has neither.
    /// </summary>
    public static string DescribeRide(World world, DatumHandle biped)
    {
        BipedData body = world.Bipeds.Get(biped);
        if (body.IsSeated && world.Objects.Exists(body.Vehicle) && world.Objects.GetDefinition(body.Vehicle) is VehicleTag ridden
            && (uint)(body.Seat - 1) < (uint)ridden.Seats.Count)
        {
            return $"in the {ridden.Seats[body.Seat - 1].Label}'s seat" + (body.SeatExit != 0 ? ", getting out" : "");
        }

        Actors.ActorData actor = world.Actors.Get(biped);
        if (actor.IsActive && world.Objects.Exists(actor.VehicleGoal) && world.Objects.GetDefinition(actor.VehicleGoal) is VehicleTag wanted
            && (uint)(actor.SeatGoal - 1) < (uint)wanted.Seats.Count)
        {
            return $"going to the {wanted.Seats[actor.SeatGoal - 1].Label}'s seat";
        }

        return "";
    }

    /// <summary>
    /// What a biped is playing, for the States overlay: its clip and the frame it is on,
    /// and the clip laid over that while one is. "" if it has no clips.
    /// </summary>
    public static string DescribeClips(World world, DatumHandle biped)
    {
        BipedData body = world.Bipeds.Get(biped);
        if (((BipedTag)world.Objects.GetDefinition(biped)).AnimationGraph.Tag is not AnimationGraphTag graph
            || body.Animation <= 0 || body.Animation > graph.Animations.Count)
        {
            return "";
        }

        if (world.Bipeds.IsPlayingCustom(biped) && body.CustomGraph <= world.Level.ScriptGraphs.Length
            && world.Level.ScriptGraphs[body.CustomGraph - 1] is AnimationGraphTag scripted && body.Custom <= scripted.Animations.Count)
        {
            // A script has it playing this in place of everything else.
            AnimationClip clip = scripted.Animations[body.Custom - 1];
            int last = clip.FrameCount - 1;
            int frame = last <= 0 ? 0 : (int)((world.Tick - body.CustomStart) * clip.FramesPerSecond * EngineInfo.SecondsPerTick);
            return $"script: {clip.Name} {(last <= 0 ? 0 : (body.CustomFlags & CustomAnimationFlags.Loops) != 0 ? frame % last : Math.Min(frame, last))}/{last}";
        }

        string text = Describe(body.Animation - 1, world.Tick - body.AnimationStart, goesRound: true)!;
        return body.Overlay > 0 && body.Overlay <= graph.Animations.Count
            && Describe(body.Overlay - 1, world.Tick - body.OverlayStart, goesRound: false) is string over
            ? $"{text} + {over}"
            : text;

        // Null for a clip that plays once and has finished.
        string? Describe(int animation, int ticks, bool goesRound)
        {
            AnimationClip clip = graph.Animations[animation];
            int last = clip.FrameCount - 1;
            int frame = last <= 0 ? 0 : (int)(ticks * clip.FramesPerSecond * EngineInfo.SecondsPerTick);
            return !goesRound && frame >= last && last > 0 ? null : $"{clip.Name} {(last <= 0 ? 0 : frame % last)}/{last}";
        }
    }

    /// <summary>The tag types that can be placed in a level.</summary>
    public static IEnumerable<string> PlaceableTypes => Kinds.Select(kind => kind.Type);

    private TagStructDefinition Definition => Document.Slot.Definition.Struct;

    /// <summary>The block of the scenario that a type of tag is placed in, such as <c>crates</c> for <c>crate</c>, or null.</summary>
    public static string? FindBlock(string type)
    {
        foreach ((string kind, string block, _) in Kinds)
        {
            if (kind == type)
            {
                return block;
            }
        }

        return null;
    }

    /// <summary>Applies any edits to the running world, then lets time pass if it is running.</summary>
    /// <param name="readInput">Called once per tick for what the player is doing. Null if nobody is playing.</param>
    public void Update(float seconds, Func<PlayerInput>? readInput = null)
    {
        ApplyEdits();
        if (!IsRunning)
        {
            return;
        }

        if (_recorded is null || _recordingEnded)
        {
            Clock.Advance(seconds, readInput);
        }
        else if (readInput is null)
        {
            // Nobody is at the controls any more, so the take is over. It waits to be named or thrown away.
            EndTake();
            Clock.Advance(seconds, readInput);
        }
        else
        {
            Clock.Advance(seconds, () =>
            {
                // A tick made with a controller is kept as a mouse would have made it, looking where that tick
                // left the view, which is only known once the tick has run: so the one before this is put right now.
                KeepLastAsRecorded();
                PlayerInput input = readInput();
                if (_recorded.Count < RecordingStream.MaxTicks)
                {
                    _recorded.Add(input);
                }
                else
                {
                    EndTake();
                }

                return input;
            });
        }
    }

    // ---- Recording ----

    private List<PlayerInput>? _recorded;

    /// <summary>Puts right the last tick of the take, if a controller made it. See where the take is added to.</summary>
    private void KeepLastAsRecorded()
    {
        if (_recorded is { Count: > 0 })
        {
            _recorded[^1] = World.Player.AsRecorded(_recorded[^1]);
        }
    }
    private bool _recordingEnded;
    private DatumHandle _recordedUnit;
    private string _recordedName = "";
    private bool _recordedUnchecked;
    private (Vector3 Position, Quaternion Rotation) _recordedStart;
    private (Vector3 Position, Quaternion Rotation) _recordedEnd;
    private bool _recordingStoppedBumping;
    private string _recordedSetup = "";

    /// <summary>Stops taking anything more into the recording, and notes where its unit is.</summary>
    private void EndTake()
    {
        if (!_recordingEnded)
        {
            KeepLastAsRecorded();
            _recordingEnded = true;
            _recordedEnd = World.Objects.Exists(_recordedUnit) ? RecordingCheck.FindTransform(World, _recordedUnit) : _recordedStart;
            RestoreBumping();
        }
    }

    /// <summary>Turns taking over whoever the player walks into back on, if a recording turned it off.</summary>
    private void RestoreBumping()
    {
        if (_recordingStoppedBumping)
        {
            World.Player.SetBumpPossession(true);
            _recordingStoppedBumping = false;
        }
    }

    /// <summary>True from when a recording is started until it is named or thrown away.</summary>
    public bool IsRecording => _recorded is not null;

    /// <summary>How many ticks have been recorded so far.</summary>
    public int RecordedTicks => _recorded?.Count ?? 0;

    /// <summary>True once a recording has stopped taking anything more: nobody is at the controls, or it is as long as one can be.</summary>
    public bool HasRecordingEnded => _recordingEnded;

    /// <summary>
    /// Starts recording what the player does, as Halo's editor records whoever has been
    /// taken over. What is recorded is the biped being played, or the vehicle it is
    /// driving. Where that is now is kept as where the recording starts.
    /// </summary>
    /// <param name="setup">
    /// Script lines to run first, one to a line, as Halo's editor asks for before it
    /// records. They can put units in place, or start other recordings to record
    /// alongside. They are kept with the recording.
    /// </param>
    /// <returns>Why it could not start, or null.</returns>
    public string? StartRecording(string setup = "")
    {
        if (_recorded is not null)
        {
            return "A recording is already under way.";
        }

        if (World.Player.Biped.IsNone)
        {
            return "Press Tab and take control of someone first.";
        }

        ApplyEdits();
        if (RecordingCheck.RunSetup(World, setup) is string failed)
        {
            return failed;
        }

        // The lines may have moved them, or put them in a seat.
        DatumHandle biped = World.Player.Biped;
        if (biped.IsNone)
        {
            return "The set-up lines left nobody to record.";
        }

        // Driving, it is the vehicle that is recorded: a script can then play it on the vehicle with nobody in it.
        BipedData body = World.Bipeds.Get(biped);
        DatumHandle unit = body.IsSeated && World.Vehicles.FindDriver(body.Vehicle) == biped ? body.Vehicle : biped;
        string name = "";
        bool isUnchecked = false;
        if (FindPlaced(unit) is PlacedObject placed && GetElement(placed) is TagStruct element)
        {
            name = element is IPlacement { Name.Length: > 0 } named && placed.Encounter < 0 ? named.Name : "";
            isUnchecked = name.Length == 0;
        }
        else if (unit != biped || World.Level.Scenario.Player.Slot is null)
        {
            // Something a script made, or a stand-in made for trying a level that has no player.
            isUnchecked = true;
        }

        (_recorded, _recordingEnded, _recordedUnit, _recordedName, _recordedUnchecked) = ([], false, unit, name, isUnchecked);
        _recordedSetup = string.Join('\n', RecordingCheck.ListSetupLines(setup));
        _recordedStart = RecordingCheck.FindTransform(World, unit);

        // A take is of one unit, so brushing against someone must not swap bodies halfway through it.
        _recordingStoppedBumping = World.Player.IsBumpPossessionOn;
        World.Player.SetBumpPossession(false);
        return null;
    }

    /// <summary>Throws away what has been recorded.</summary>
    public void DiscardRecording()
    {
        (_recorded, _recordingEnded) = (null, false);
        RestoreBumping();
    }

    /// <summary>
    /// Ends the recording and adds it to the level under a name. It is then played again
    /// from its start in a level that has just begun, and where that ends is kept: that
    /// is what a script will get, and what Tool checks it against later.
    /// </summary>
    /// <param name="summary">What to tell whoever made it.</param>
    /// <returns>Why it could not be kept, or null. With a problem, the recording is still waiting for a name.</returns>
    public string? StopRecording(string name, out string summary)
    {
        summary = "";
        if (_recorded is null)
        {
            return "Nothing is being recorded.";
        }

        var scenario = (ScenarioTag)Document.Slot.Tag;
        EndTake();
        if (RecordingEdits.FindNameProblem(scenario, name) is string problem)
        {
            return problem;
        }

        if (_recorded.Count == 0)
        {
            DiscardRecording();
            return "Nothing was recorded.";
        }

        (Vector3 Position, Quaternion Rotation) end = _recordedEnd;
        int index = scenario.Recordings.Count;
        int ticks = _recorded.Count;
        Document.Edit(RecordingEdits.Add(
            Definition, scenario, name, _recordedName, _recordedUnchecked, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_recorded), _recordedStart, end,
            _recordedSetup));
        DiscardRecording();
        summary = $"Recorded '{name}': {ticks} ticks, {ticks * EngineInfo.SecondsPerTick:0.0} s.";
        if (RecordingCheck.Replay(Level.Load(Document.Slot), index, out string? whyNot) is var (position, rotation))
        {
            Document.Edit(RecordingEdits.SetEnd(Definition, (ScenarioTag)Document.Slot.Tag, index, (position, rotation)), continues: true);
            float off = Vector3.Distance(position, end.Position);
            summary += off <= 0.25f
                ? " Played from its start in a fresh level, it ends where you did."
                : $" Played from its start in a fresh level, it ends {off:0.0} m from where you did: something was different when you recorded it.";
        }
        else
        {
            summary += $" It could not be played again to check it. {whyNot}";
        }

        return null;
    }

    /// <summary>
    /// The set-up lines that play one of the level's recordings from its start, on the
    /// unit it was made on, so that another can be recorded alongside it. This is how
    /// Halo's designers built up a scene of several units: one take each, with the
    /// earlier ones playing. A vehicle is left hanging where its recording ends.
    /// </summary>
    public string MakeAlongsideLines(int index)
    {
        var scenario = (ScenarioTag)Document.Slot.Tag;
        Recording recording = scenario.Recordings[index];
        string unit = recording.UnitName.Length > 0 ? recording.UnitName : "(list_get (players) 0)";
        string play = scenario.Vehicles.Any(vehicle => vehicle.Name == recording.UnitName) ? "recording_play_and_hover" : "recording_play";
        return $"(recording_place {unit} {recording.Name})\n({play} {unit} {recording.Name})\n";
    }

    /// <summary>Removes one of the level's recordings.</summary>
    public void DeleteRecording(int index)
    {
        var scenario = (ScenarioTag)Document.Slot.Tag;
        if ((uint)index < (uint)scenario.Recordings.Count)
        {
            Document.Edit(RecordingEdits.Remove(Definition, scenario, index));
        }
    }

    /// <summary>Plays one of the level's recordings on the selected biped or vehicle, from where it is or from where the recording began.</summary>
    /// <returns>Why it could not be played, or null.</returns>
    public string? PlayRecording(int index, bool fromStart)
    {
        ApplyEdits();
        DatumHandle unit = Selection is PlacedObject placed ? FindLive(placed) : DatumHandle.None;
        if (unit.IsNone || World.Objects.Get(unit).Type is not (ObjectType.Biped or ObjectType.Vehicle))
        {
            return "Select a biped or a vehicle that exists to play it on.";
        }

        if (fromStart)
        {
            World.Recordings.Place(unit, index);
        }

        return World.Recordings.Play(unit, index, PlaybackEnd.Hover) ? null : "It could not be played: it is damaged, or too many are playing.";
    }

    /// <summary>
    /// Puts the player in control of whoever is selected, as Halo's editor takes over
    /// the unit that was clicked. A selected biped is taken over itself. A selected
    /// vehicle is taken by its driver, or with nobody driving, the player is put
    /// straight into its driver's seat. With neither selected the player keeps their
    /// own biped, and with none, one is made, so that any level can be tried out anywhere.
    /// </summary>
    /// <param name="where">Where to make one, if it comes to that.</param>
    /// <returns>Why nobody could be possessed, or null.</returns>
    public string? Possess(Vector3 where, Quaternion facing)
    {
        ApplyEdits();
        return Possess(Selection is PlacedObject placed ? FindLive(placed) : DatumHandle.None, where, facing);
    }

    /// <summary>
    /// Puts the player in control of whoever is in the middle of their view, without
    /// leaving the level: the first biped or vehicle a line from their eyes meets. It
    /// is the same choice as selecting that unit and pressing Tab.
    /// </summary>
    /// <param name="eye">Where the player sees from.</param>
    /// <param name="direction">The way they are looking. Must have a length of 1.</param>
    /// <param name="who">A few words on who was taken over.</param>
    /// <returns>Why nobody was taken over, or null.</returns>
    public string? PossessSeen(Vector3 eye, Vector3 direction, out string who)
    {
        who = "";
        DatumHandle own = World.Player.Biped;
        if (own.IsNone)
        {
            return "There is nobody to look from.";
        }

        if (IsRecording)
        {
            return "A take is of one unit. Stop recording before taking over someone else.";
        }

        // Their own body, and whatever they are riding in, are not in the way.
        BipedData body = World.Bipeds.Get(own);
        RayHit? hit = RayCaster.Cast(World, eye, direction, SeenDistance, RayTarget.Visible, 0, own, body.IsSeated ? body.Vehicle : DatumHandle.None);
        if (hit is not { IsStructure: false } seen || World.Objects.Get(seen.Handle).Type is not (ObjectType.Biped or ObjectType.Vehicle))
        {
            return "Nobody is in the middle of the view. Look straight at a biped or a vehicle.";
        }

        string? problem = Possess(seen.Handle, Vector3.Zero, Quaternion.Identity);
        if (problem is null)
        {
            string name = FindPlaced(seen.Handle) is PlacedObject placed && GetElement(placed) is IPlacement { Name.Length: > 0 } named
                ? $"'{named.Name}'" : "an unnamed one";
            who = World.Objects.Get(seen.Handle).Type == ObjectType.Vehicle ? $"the driver of {name}" : name;
        }

        return problem;
    }

    /// <summary>How far away someone can be and still be taken over by looking at them.</summary>
    private const float SeenDistance = 300;

    private string? Possess(DatumHandle selected, Vector3 where, Quaternion facing)
    {
        ObjectType? type = selected.IsNone ? null : World.Objects.Get(selected).Type;
        if (type == ObjectType.Biped)
        {
            if (!World.Bipeds.IsAlive(selected))
            {
                return "The selected biped is dead. Select someone else, or nobody.";
            }

            World.Player.Possess(selected);
            return null;
        }

        if (type == ObjectType.Vehicle && World.Vehicles.FindDriver(selected) is { IsNone: false } driver)
        {
            World.Player.Possess(driver);
            return null;
        }

        int seat = type == ObjectType.Vehicle ? World.Vehicles.FindFreeSeat(selected, "", VehicleSeatType.Driver) : -1;
        if (type == ObjectType.Vehicle && seat < 0)
        {
            return "The selected vehicle has no driver's seat to take. Select someone else, or nobody.";
        }

        DatumHandle biped = World.Player.Biped;
        if (biped.IsNone)
        {
            if (World.Level.Scenario.Player.Slot is not TagSlot player)
            {
                return "Select a biped to possess, or choose the level's player in Lifeworker.";
            }

            biped = World.Objects.Create(World.Level.FindDefinition(player), where, facing);
            if (biped.IsNone)
            {
                return "There is no room for another biped.";
            }

            World.Player.Possess(biped);
        }

        if (seat >= 0)
        {
            // Out of whatever they were riding in first, without waiting for them to climb out.
            World.Vehicles.Exit(biped);
            if (!World.Vehicles.Enter(biped, selected, seat))
            {
                return "The driver's seat could not be taken.";
            }
        }

        return null;
    }

    /// <summary>Who <see cref="Possess"/> would put the player in control of right now, in a few words.</summary>
    public string DescribeWhoIsPlayed()
    {
        DatumHandle selected = Selection is PlacedObject placed ? FindLive(placed) : DatumHandle.None;
        ObjectType? type = selected.IsNone ? null : World.Objects.Get(selected).Type;
        string name = Selection is PlacedObject chosen && GetElement(chosen) is IPlacement { Name.Length: > 0 } named
            ? $"'{named.Name}'" : "what is selected";
        if (type == ObjectType.Biped && World.Bipeds.IsAlive(selected))
        {
            return selected == World.Player.Biped ? $"as {name}, who you were" : $"as {name}";
        }

        if (type == ObjectType.Vehicle && !World.Vehicles.FindDriver(selected).IsNone)
        {
            return $"as the driver of {name}";
        }

        if (type == ObjectType.Vehicle && World.Vehicles.FindFreeSeat(selected, "", VehicleSeatType.Driver) >= 0)
        {
            return $"in the driver's seat of {name}";
        }

        return World.Player.Biped.IsNone ? "as a new biped, where the camera is" : "as the player";
    }

    /// <summary>Saves the level, and its navmesh if that has changed.</summary>
    public void Save()
    {
        // The level refers to the navmesh, so the navmesh has to be there first.
        foreach (TagDocument document in Documents.Where(document => document.IsDirty))
        {
            document.Save();
        }
    }

    /// <summary>
    /// Works out again where characters can walk, from the scenery as it is placed
    /// now. Anyone already walking finds a new path.
    /// </summary>
    /// <param name="workspace">The workspace the level is open in.</param>
    /// <returns>Anything that had to be left out.</returns>
    /// <exception cref="ImportException">It could not be done. Nothing was changed.</exception>
    public IReadOnlyList<string> GeneratePathfinding(TagWorkspace workspace)
    {
        (_navmesh, IReadOnlyList<string> warnings) = Importer.GeneratePathfinding(workspace, Document);
        ApplyEdits();
        return warnings;
    }

    /// <summary>
    /// Puts jumps at the level's ledges and gaps, in place of the ones made this way
    /// before, and works out again where characters can walk. Jumps placed by hand stay.
    /// </summary>
    /// <returns>How many jumps were made, and anything that had to be left out.</returns>
    /// <exception cref="ImportException">It could not be done. Nothing was changed.</exception>
    public (int Count, IReadOnlyList<string> Warnings) GenerateJumps(TagWorkspace workspace)
    {
        (_navmesh, int count, IReadOnlyList<string> warnings) = Importer.GenerateJumps(workspace, Document);
        ApplyEdits();
        return (count, warnings);
    }

    /// <summary>Sends the selected biped somewhere, and lets time run so that it can go.</summary>
    /// <returns>Why it could not go, or null.</returns>
    public string? WalkSelected(Vector3 place)
    {
        ApplyEdits();
        if (Selection is not PlacedObject placed || FindLive(placed) is not { IsNone: false } biped
            || World.Objects.Get(biped).Type != ObjectType.Biped)
        {
            return "Select a biped first, then Ctrl+click where it should walk to.";
        }

        if (!World.Navigation.WalkTo(biped, place))
        {
            return World.Navigation.Mesh is null
                ? "The level has no pathfinding yet. Press Generate Pathfinding first."
                : "Nobody can stand there.";
        }

        IsRunning = true;
        return null;
    }

    /// <summary>Runs a single tick.</summary>
    public void Step()
    {
        ApplyEdits();
        World.Update();
        Clock.Jump();
    }

    /// <summary>Starts the level again, with every object back in its starting place.</summary>
    public void Reset()
    {
        (_applied, _appliedNavmesh) = FindTags();

        // Like an overlay, taking over whoever is walked into stays as it was set until it is turned off.
        bool isBumping = World.Player.IsBumpPossessionOn;
        World.Reset(LoadLevel(), 0);
        World.Player.SetBumpPossession(isBumping);
        Clock.Jump();
    }

    /// <summary>Everything placed in the level, with a short description of each.</summary>
    /// <returns>For each, <c>Tag</c> is the path of what it is, or empty if it only marks a place.</returns>
    public IEnumerable<(PlacedObject Placed, string Name, string Tag)> ListObjects()
    {
        foreach ((_, string blockName, string paletteName) in Kinds)
        {
            ITagBlock block = GetBlock(blockName);
            for (int i = 0; i < block.Count; i++)
            {
                var item = (IPlacement)block[i];
                string tag = GetPaletteSlot(paletteName, item.Palette)?.Path ?? "";
                string type = tag.Length > 0 ? Path.GetFileNameWithoutExtension(tag) : "(nothing chosen)";
                yield return (new PlacedObject(blockName, i), item.Name.Length > 0 ? $"{item.Name} - {type}" : type, tag);
            }
        }

        for (int i = 0; i < GetBlock(StartBlock).Count; i++)
        {
            yield return (new PlacedObject(StartBlock, i), $"player start {i + 1}", "");
        }

        for (int i = 0; i < GetBlock(JumpBlock).Count; i++)
        {
            yield return (new PlacedObject(JumpBlock, i, 0), $"jump {i + 1} start", "");
            yield return (new PlacedObject(JumpBlock, i, 1), $"jump {i + 1} end", "");
        }

        TagBlock<FlightHint> hints = ((ScenarioTag)Document.Slot.Tag).FlightHints;
        for (int i = 0; i < hints.Count; i++)
        {
            string hint = hints[i].Name.Length > 0 ? hints[i].Name : $"flight hint {i + 1}";
            for (int k = 0; k < hints[i].Points.Count; k++)
            {
                yield return (new PlacedObject(FlightPointBlock, k, Hint: i), $"{hint} point {k + 1}", "");
            }
        }

        var scenario = (ScenarioTag)Document.Slot.Tag;
        for (int i = 0; i < scenario.TriggerVolumes.Count; i++)
        {
            yield return (new PlacedObject(VolumeBlock, i), DescribeNamed(scenario.TriggerVolumes[i].Name, "trigger volume"), "");
        }

        for (int i = 0; i < scenario.CutsceneFlags.Count; i++)
        {
            yield return (new PlacedObject(FlagBlock, i), DescribeNamed(scenario.CutsceneFlags[i].Name, "cutscene flag"), "");
        }

        for (int i = 0; i < scenario.CameraPoints.Count; i++)
        {
            yield return (new PlacedObject(CameraBlock, i), DescribeNamed(scenario.CameraPoints[i].Name, "camera point"), "");
        }

        for (int i = 0; i < scenario.Decals.Count; i++)
        {
            string tag = GetPaletteSlot(DecalPalette, scenario.Decals[i].Palette)?.Path ?? "";
            yield return (new PlacedObject(DecalBlock, i), $"decal {i + 1} - {(tag.Length > 0 ? Path.GetFileNameWithoutExtension(tag) : "(nothing chosen)")}", tag);
        }

        for (int i = 0; i < scenario.FogPlanes.Count; i++)
        {
            string tag = scenario.FogPlanes[i].Fog.Slot?.Path ?? "";
            yield return (new PlacedObject(FogBlock, i), $"fog plane {i + 1} - {(tag.Length > 0 ? Path.GetFileNameWithoutExtension(tag) : "(nothing chosen)")}", tag);
        }

        for (int i = 0; i < scenario.AiConversations.Count; i++)
        {
            Conversation talk = scenario.AiConversations[i];
            string size = $"{talk.Lines.Count} {(talk.Lines.Count == 1 ? "line" : "lines")}";
            yield return (new PlacedObject(ConversationBlock, i), $"{(talk.Name.Length > 0 ? talk.Name : "(no name)")} - {size}", "");
        }

        for (int i = 0; i < scenario.Encounters.Count; i++)
        {
            TagBlock<FiringPosition> positions = scenario.Encounters[i].FiringPositions;
            for (int k = 0; k < positions.Count; k++)
            {
                string letter = positions[k].GroupIndex.ToString().ToLowerInvariant();
                yield return (new PlacedObject(FiringPositionBlock, k, 0, i), $"{scenario.Encounters[i].Name} position {k + 1} ({letter})", "");
            }

            for (int j = 0; j < scenario.Encounters[i].Squads.Count; j++)
            {
                Squad squad = scenario.Encounters[i].Squads[j];
                string group = $"{scenario.Encounters[i].Name}/{DescribeSquad(squad, j)}";
                for (int k = 0; k < squad.StartingLocations.Count; k++)
                {
                    string tag = FindActor(squad, squad.StartingLocations[k])?.Path ?? "";
                    string type = tag.Length > 0 ? Path.GetFileNameWithoutExtension(tag) : "(nothing chosen)";
                    yield return (new PlacedObject(StartingLocationBlock, k, 0, i, j), $"{group} {k + 1} - {type}", tag);
                }

                for (int k = 0; k < squad.MovePositions.Count; k++)
                {
                    yield return (new PlacedObject(MovePositionBlock, k, 0, i, j), $"{group} move {k + 1}", "");
                }
            }
        }
    }

    private static string DescribeNamed(string name, string kind) => name.Length > 0 ? $"{name} - {kind}" : $"(no name) - {kind}";

    /// <summary>A squad's name, or failing that, its number.</summary>
    public static string DescribeSquad(Squad squad, int index) => squad.Name.Length > 0 ? squad.Name : $"squad {index + 1}";

    /// <summary>True for things that only mark a place, and never exist in the running level.</summary>
    public static bool IsMarker(PlacedObject placed) =>
        placed.Block is StartBlock or JumpBlock or FlightPointBlock or MovePositionBlock or FiringPositionBlock or VolumeBlock or FlagBlock
            or CameraBlock or DecalBlock or FogBlock or ConversationBlock;

    /// <summary>Where a placement, encounter or squad is in the scenario: each block to go into, and which of its elements.</summary>
    /// <param name="placed">For an encounter or squad, anything with its numbers and an empty block name.</param>
    public static IReadOnlyList<(string Block, int Index)> FindPath(PlacedObject placed)
    {
        List<(string, int)> path = [];
        if (placed.Hint >= 0)
        {
            path.Add((FlightHintBlock, placed.Hint));
        }

        if (placed.Encounter >= 0)
        {
            path.Add((EncounterBlock, placed.Encounter));
            if (placed.Squad >= 0)
            {
                path.Add((SquadBlock, placed.Squad));
            }
        }

        if (placed.Block.Length > 0)
        {
            path.Add((placed.Block, placed.Index));
        }

        return path;
    }

    /// <summary>
    /// The other way round: what a field of the scenario belongs to, such as the squad for
    /// <c>encounters[0].squads[1].count</c>. An encounter or squad has an empty block name.
    /// </summary>
    /// <returns>Null if it belongs to nothing that can be selected.</returns>
    public static PlacedObject? FindPlace(string field)
    {
        var place = new PlacedObject("", 0);
        foreach (string step in field.Split('.'))
        {
            int bracket = step.IndexOf('[');
            if (bracket < 0 || !int.TryParse(step[(bracket + 1)..].TrimEnd(']'), out int index))
            {
                break;
            }

            string block = step[..bracket];
            if (block == EncounterBlock)
            {
                place = place with { Encounter = index };
            }
            else if (block == SquadBlock)
            {
                place = place with { Squad = index };
            }
            else if (block == FlightHintBlock)
            {
                place = place with { Hint = index };
            }
            else
            {
                place = place with { Block = block, Index = index };
                break;
            }
        }

        bool isGroup = place.Block.Length == 0 && place.Encounter >= 0;
        return isGroup || place.Block is StartingLocationBlock || IsMarker(place) || Kinds.Any(kind => kind.Block == place.Block) ? place
            : place.Encounter >= 0 ? place with { Block = "", Index = 0 } : null;
    }

    /// <summary>The live object made from a placement, or none if it has been removed or has nothing chosen.</summary>
    public DatumHandle FindLive(PlacedObject placed) => _placements.TryGetValue(placed, out int placement)
        ? World.Objects.FindPlaced(placement)
        : DatumHandle.None;

    /// <summary>The placement a live object came from, or null if a script made it.</summary>
    public PlacedObject? FindPlaced(DatumHandle handle)
    {
        int placement = World.Objects.Get(handle).Placement;
        return placement < 0 ? null : _placed[placement];
    }

    /// <summary>What the running script names in the level that can be selected here, and the lines it does so on.</summary>
    public List<(int Line, string Name, PlacedObject Placed)> FindScriptUses()
    {
        var found = new List<(int, string, PlacedObject)>();
        foreach (ScriptUse use in World.Level.Program.FindUses())
        {
            if (FindUsed(use) is PlacedObject placed)
            {
                found.Add((use.Line, use.Name, placed));
            }
        }

        return found;
    }

    /// <summary>What a script means by a name, or null if that is not something that can be selected here.</summary>
    private PlacedObject? FindUsed(ScriptUse use)
    {
        switch (use.Type)
        {
            // A name that is given out while the level runs stands for nothing placed.
            case ScriptType.ObjectName:
                return use.Index < _placed.Length ? _placed[use.Index] : null;
            case ScriptType.Ai:
                (int encounter, int part) = (use.Index >> 16, use.Index & 0xFFFF);
                return new PlacedObject("", 0, 0, encounter, (part & Level.PlatoonBit) != 0 ? -1 : part - 1);
            case ScriptType.TriggerVolume:
                return new PlacedObject(VolumeBlock, use.Index);
            case ScriptType.CutsceneFlag:
                return new PlacedObject(FlagBlock, use.Index);
            case ScriptType.CameraPoint:
                return new PlacedObject(CameraBlock, use.Index);
            case ScriptType.Conversation:
                return new PlacedObject(ConversationBlock, use.Index);
            default:
                return null;
        }
    }

    /// <summary>What a script would write to mean something in the level. Empty if it has no name, or none that scripts use.</summary>
    /// <param name="placed">Something placed, or an encounter or squad as <see cref="FindPlace"/> gives them.</param>
    public string FindScriptName(PlacedObject placed)
    {
        var scenario = (ScenarioTag)Document.Slot.Tag;
        if (placed.Block.Length == 0)
        {
            Encounter encounter = scenario.Encounters[placed.Encounter];
            string squad = placed.Squad < 0 ? "" : encounter.Squads[placed.Squad].Name;
            return encounter.Name.Length == 0 || (placed.Squad >= 0 && squad.Length == 0) ? ""
                : placed.Squad < 0 ? encounter.Name : $"{encounter.Name}/{squad}";
        }

        return _placements.TryGetValue(placed, out int placement) ? World.Level.Placements[placement].Name : GetElement(placed) switch
        {
            TriggerVolume volume => volume.Name,
            CutsceneFlag flag => flag.Name,
            CameraPoint point => point.Name,
            Conversation conversation => conversation.Name,
            _ => "",
        };
    }

    /// <summary>Where the selected object is now, and its size. If it does not exist, where it will start.</summary>
    public (Vector3 Position, Quaternion Rotation, Vector3 Size)? GetSelected()
    {
        if (Selection is not PlacedObject placed || GetElement(placed) is not TagStruct element)
        {
            return null;
        }

        if (element is JumpHint jump)
        {
            return (placed.Part == 0 ? jump.Start : jump.End, Quaternion.Identity, MarkerSize);
        }

        if (element is MovePosition move)
        {
            return (move.Position, Angles.ToQuaternion(new Vector3(move.Facing, 0, 0)), MarkerSize);
        }

        if (element is FiringPosition firing)
        {
            return (firing.Position, Quaternion.Identity, MarkerSize);
        }

        if (element is FlightPoint point)
        {
            return (point.Position, Quaternion.Identity, MarkerSize);
        }

        if (element is TriggerVolume volume)
        {
            // The level stores a corner, but it is easier to move and turn by its middle.
            Quaternion turned = Angles.ToQuaternion(volume.Rotation);
            return (volume.Position + Vector3.Transform(volume.Size / 2, turned), turned, volume.Size);
        }

        if (element is CutsceneFlag flag)
        {
            return (flag.Position, Angles.ToQuaternion(flag.Rotation), MarkerSize);
        }

        if (element is CameraPoint camera)
        {
            return (camera.Position, Angles.ToQuaternion(camera.Rotation), MarkerSize);
        }

        if (element is DecalPlacement decal)
        {
            return (decal.Position, Angles.ToQuaternion(decal.Rotation), MarkerSize);
        }

        if (element is FogPlane plane)
        {
            // Only its yaw counts, so the handles show it level whatever the rest says.
            return (plane.Position, Angles.ToQuaternion(new Vector3(plane.Rotation.X, 0, 0)), new Vector3(plane.Width, 0.05f, plane.Length));
        }

        if (element is Conversation)
        {
            // It is not anywhere.
            return null;
        }

        DatumHandle handle = FindLive(placed);
        if (!handle.IsNone)
        {
            (Vector3 position, Quaternion rotation) = Clock.GetTransform(handle);
            return (position, rotation, ((IAppearance)World.Objects.GetDefinition(handle)).Size);
        }

        var item = (IPlacement)element;
        TagSlot? what = element is StartingLocation start
            ? FindActor(((ScenarioTag)Document.Slot.Tag).Encounters[placed.Encounter].Squads[placed.Squad], start)
            : IsMarker(placed)
                ? World.Level.Scenario.Player.Slot
                : GetPaletteSlot(Kinds.First(kind => kind.Block == placed.Block).Palette, item.Palette);
        return (item.Position, Angles.ToQuaternion(item.Rotation), FindAppearance(what)?.Size ?? Vector3.One);
    }

    /// <summary>What something looks like once it is placed. For an actor, that is its body.</summary>
    public static IAppearance? FindAppearance(TagSlot? what) =>
        (what?.Tag is ActorVariantTag actor ? actor.Unit.Tag : what?.Tag) as IAppearance;

    /// <summary>Gives the selected object a new starting place. If it exists, it goes there now as well.</summary>
    /// <param name="continues">True to undo this together with the last move, as when dragging.</param>
    public void MoveSelected(Vector3 position, Quaternion rotation, bool continues)
    {
        if (Selection is not PlacedObject placed || GetElement(placed) is not TagStruct element || element is Conversation)
        {
            return;
        }

        (TagField field, ITagBlock block) = FindBlock(Document.Slot.Tag, placed);
        TagStructDefinition structure = field.Element!;
        if (element is JumpHint)
        {
            element = TagEdits.Set(structure, element, placed.Part == 0 ? "start" : "end", Round(position, 3));
        }
        else if (element is FiringPosition or FlightPoint)
        {
            // It faces no way in particular.
            element = TagEdits.Set(structure, element, "position", Round(position, 3));
        }
        else
        {
            // Keep angles that already mean the same thing, so that moving an object never rewrites its rotation.
            Vector3 angles = ((IPlacement)element).Rotation;
            if (MathF.Abs(Quaternion.Dot(Angles.ToQuaternion(angles), Quaternion.Normalize(rotation))) < 0.9999999f)
            {
                angles = Round(Angles.FromQuaternion(rotation), 2);
            }

            if (element is TriggerVolume volume)
            {
                // What comes in is its middle. See GetSelected.
                position -= Vector3.Transform(volume.Size / 2, Angles.ToQuaternion(angles));
            }

            // Things in a squad can only turn to face a different way.
            element = TagEdits.Set(structure, element, "position", Round(position, 3));
            element = placed.Encounter >= 0
                ? TagEdits.Set(structure, element, "facing", angles.X)
                : TagEdits.Set(structure, element, "rotation", angles);
        }

        Document.Edit(WithBlock(Document.Slot.Tag, placed, TagEdits.Replace(block, placed.Index, element)), continues);
    }

    /// <summary>Places a new object and selects it. Adds its tag to the level's palette if needed.</summary>
    /// <returns>Why it could not be placed, or null.</returns>
    public string? Place(TagSlot what, Vector3 position)
    {
        (_, string blockName, string paletteName) = Kinds.First(kind => kind.Type == what.Definition.Name);
        if (AddToPalette(Document.Slot.Tag, paletteName, what, out int entry) is not Tag tag)
        {
            return $"The level already uses {entry} kinds of {what.Definition.Name}, which is the most allowed.";
        }

        TagField field = GetField(blockName);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "palette", entry);
        element = TagEdits.Set(field.Element!, element, "position", Round(position, 3));
        return Add(tag, field, GetBlock(blockName).Count, element);
    }

    /// <summary>Adds a place for the player to start, and selects it.</summary>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceStart(Vector3 position, float yaw)
    {
        TagField field = GetField(StartBlock);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "position", Round(position, 3));
        element = TagEdits.Set(field.Element!, element, "rotation", Round(new Vector3(yaw, 0, 0), 1));
        return Add(Document.Slot.Tag, field, GetBlock(StartBlock).Count, element);
    }

    /// <summary>Adds a trigger volume standing on a point of the ground, and selects it.</summary>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceVolume(Vector3 ground)
    {
        TagField field = GetField(VolumeBlock);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "name", FindFreeName(VolumeBlock, "volume"));
        Vector3 size = ((TriggerVolume)element).Size;
        element = TagEdits.Set(field.Element!, element, "position", Round(ground - new Vector3(size.X / 2, 0, size.Z / 2), 3));
        return Add(Document.Slot.Tag, field, GetBlock(VolumeBlock).Count, element);
    }

    /// <summary>Adds a cutscene flag, and selects it.</summary>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceFlag(Vector3 position, float yaw)
    {
        TagField field = GetField(FlagBlock);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "name", FindFreeName(FlagBlock, "flag"));
        element = TagEdits.Set(field.Element!, element, "position", Round(position, 3));
        element = TagEdits.Set(field.Element!, element, "rotation", Round(new Vector3(yaw, 0, 0), 1));
        return Add(Document.Slot.Tag, field, GetBlock(FlagBlock).Count, element);
    }

    /// <summary>Adds a camera point that sees what a view sees, as Halo's editor does, and selects it.</summary>
    /// <param name="yaw">Which way the view looks, in degrees.</param>
    /// <param name="pitch">How far up it looks, in degrees.</param>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceCamera(Vector3 position, float yaw, float pitch)
    {
        TagField field = GetField(CameraBlock);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "name", FindFreeName(CameraBlock, "camera"));
        element = TagEdits.Set(field.Element!, element, "position", Round(position, 3));
        element = TagEdits.Set(field.Element!, element, "rotation", Round(new Vector3(yaw, pitch, 0), 1));
        return Add(Document.Slot.Tag, field, GetBlock(CameraBlock).Count, element);
    }

    /// <summary>
    /// Puts a decal on a surface, facing the way the surface does, and selects it. Adds
    /// its tag to the level's palette if needed.
    /// </summary>
    /// <param name="position">A point on the surface.</param>
    /// <param name="normal">Which way the surface faces there. Must have a length of 1.</param>
    /// <returns>Why it could not be placed, or null.</returns>
    public string? PlaceDecal(TagSlot what, Vector3 position, Vector3 normal)
    {
        if (what.Tag is not DecalTag)
        {
            return $"{what.Path} is not a decal.";
        }

        if (AddToPalette(Document.Slot.Tag, DecalPalette, what, out int entry) is not Tag tag)
        {
            return $"The level already uses {entry} kinds of decal, which is the most allowed.";
        }

        // A decal faces along its rotation's forward, as a flag or a camera does.
        const float Degrees = 180 / MathF.PI;
        bool isLevel = MathF.Abs(normal.Y) > 0.9999f;
        var angles = new Vector3(isLevel ? 0 : MathF.Atan2(-normal.X, -normal.Z) * Degrees, MathF.Asin(Math.Clamp(normal.Y, -1, 1)) * Degrees, 0);
        TagField field = GetField(DecalBlock);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "palette", entry);
        element = TagEdits.Set(field.Element!, element, "position", Round(position, 3));
        element = TagEdits.Set(field.Element!, element, "rotation", Round(angles, 1));
        return Add(tag, field, GetBlock(DecalBlock).Count, element);
    }

    /// <summary>Adds a fog plane 20 m square with its middle at a place, and selects it.</summary>
    /// <param name="top">Where the middle of the fog's top goes.</param>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceFogPlane(TagSlot what, Vector3 top)
    {
        if (what.Tag is not FogTag)
        {
            return $"{what.Path} is not a fog.";
        }

        TagField field = GetField(FogBlock);
        TagField fog = field.Element!.Fields.First(part => part.Name == "fog");
        TagStruct element = field.Element.With(field.Element.Create(), fog, fog.MakeReference(what));
        element = TagEdits.Set(field.Element, element, "position", Round(top, 3));
        return Add(Document.Slot.Tag, field, GetBlock(FogBlock).Count, element);
    }

    /// <summary>Adds a conversation with a name of its own and nothing in it, and selects it.</summary>
    /// <returns>Why it could not be added, or null.</returns>
    public string? AddConversation()
    {
        TagField field = GetField(ConversationBlock);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "name", FindFreeName(ConversationBlock, "conversation"));
        return Add(Document.Slot.Tag, field, GetBlock(ConversationBlock).Count, element);
    }

    /// <summary>The first of volume_1, volume_2 and so on that nothing in the block is called yet.</summary>
    private string FindFreeName(string blockName, string kind)
    {
        ITagBlock block = GetBlock(blockName);
        TagField name = GetField(blockName).Element!.Fields.First(field => field.Name == "name");
        var taken = new HashSet<string>();
        for (int i = 0; i < block.Count; i++)
        {
            taken.Add((string)name.Get(block[i])!);
        }

        int number = 1;
        while (taken.Contains($"{kind}_{number}"))
        {
            number++;
        }

        return $"{kind}_{number}";
    }

    /// <summary>Adds a place where characters can jump, and selects its end.</summary>
    /// <param name="start">On the ground, like <paramref name="end"/>.</param>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceJump(Vector3 start, Vector3 end)
    {
        TagField field = GetField(JumpBlock);
        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "start", Round(start, 3));
        element = TagEdits.Set(field.Element!, element, "end", Round(end, 3));
        string? problem = Add(Document.Slot.Tag, field, GetBlock(JumpBlock).Count, element);
        Selection = problem is null ? Selection!.Value with { Part = 1 } : Selection;
        return problem;
    }

    /// <summary>
    /// Adds a point for flyers to fly through, and selects it. With a point of a flight
    /// hint selected, the new one goes after it in the same hint, so clicking one place
    /// after another draws the line. With anything else selected, it starts a new hint.
    /// </summary>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceFlightPoint(Vector3 position)
    {
        var scenario = (ScenarioTag)Document.Slot.Tag;
        if (Selection is PlacedObject { Block: FlightPointBlock } after && GetElement(after) is not null)
        {
            (TagField field, ITagBlock block) = FindBlock(scenario, after);
            if (block.Count == field.MaxCount)
            {
                return $"A flight hint can have {field.MaxCount} points at most. Select something else to start another.";
            }

            TagStruct point = TagEdits.Set(field.Element!, field.Element!.Create(), "position", Round(position, 3));
            Document.Edit(WithBlock(scenario, after, TagEdits.Insert(field, block, after.Index + 1, point)));
            Selection = after with { Index = after.Index + 1 };
            return null;
        }

        TagField hints = GetField(FlightHintBlock);
        if (scenario.FlightHints.Count == hints.MaxCount)
        {
            return $"A level can have {hints.MaxCount} flight hints at most.";
        }

        TagField points = hints.Element!.Fields.First(part => part.Name == FlightPointBlock);
        TagStruct first = TagEdits.Set(points.Element!, points.Element!.Create(), "position", Round(position, 3));
        var empty = (ITagBlock)points.Get(hints.Element.Create());
        TagStruct hint = TagEdits.Set(hints.Element, hints.Element.Create(), FlightPointBlock, TagEdits.Insert(points, empty, 0, first));
        int index = scenario.FlightHints.Count;
        Document.Edit((Tag)Definition.With(scenario, hints, TagEdits.Insert(hints, GetBlock(FlightHintBlock), index, hint)));
        Selection = new PlacedObject(FlightPointBlock, 0, Hint: index);
        return null;
    }

    // ---- Encounters and squads ----

    /// <summary>Adds an empty encounter with a name of its own.</summary>
    /// <returns>Its number, or -1 if the level cannot hold another.</returns>
    public int AddEncounter()
    {
        TagField field = GetField(EncounterBlock);
        ITagBlock block = GetBlock(EncounterBlock);
        if (block.Count == field.MaxCount)
        {
            return -1;
        }

        var scenario = (ScenarioTag)Document.Slot.Tag;
        int number = block.Count + 1;
        while (scenario.Encounters.Any(encounter => encounter.Name == $"encounter_{number}"))
        {
            number++;
        }

        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "name", $"encounter_{number}");
        Document.Edit((Tag)Definition.With(Document.Slot.Tag, field, TagEdits.Insert(field, block, block.Count, element)));
        return block.Count;
    }

    /// <summary>Adds an empty squad to an encounter.</summary>
    /// <returns>Its number, or -1 if the encounter cannot hold another.</returns>
    public int AddSquad(int encounter)
    {
        var where = new PlacedObject(SquadBlock, 0, 0, encounter);
        (TagField field, ITagBlock block) = FindBlock(Document.Slot.Tag, where);
        if (block.Count == field.MaxCount)
        {
            return -1;
        }

        // Only a squad with a name can be told what to do by a script.
        var squads = ((ScenarioTag)Document.Slot.Tag).Encounters[encounter].Squads;
        int number = block.Count + 1;
        while (squads.Any(squad => squad.Name == $"squad_{number}"))
        {
            number++;
        }

        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "name", $"squad_{number}");
        Document.Edit(WithBlock(Document.Slot.Tag, where, TagEdits.Insert(field, block, block.Count, element)));
        return block.Count;
    }

    /// <summary>Removes an encounter, or one squad of it, with everything inside.</summary>
    /// <param name="squad">-1 for the whole encounter.</param>
    public void DeleteGroup(int encounter, int squad)
    {
        var where = squad < 0 ? new PlacedObject(EncounterBlock, encounter) : new PlacedObject(SquadBlock, squad, 0, encounter);
        (_, ITagBlock block) = FindBlock(Document.Slot.Tag, where);
        if (where.Index < block.Count)
        {
            Tag tag = WithBlock(Document.Slot.Tag, where, TagEdits.Remove(block, where.Index));
            if (squad >= 0)
            {
                // Squads that fall back to one after it would otherwise fall back to the wrong one.
                tag = ChangeAll(tag, SquadBlock, encounter, (definition, other) => TagEdits.Set(
                    definition, other, "maneuver_to_squad", AfterRemoving(squad, ((Squad)other).ManeuverToSquad)));
            }

            Document.Edit(tag);
            Selection = Selection is { Encounter: >= 0 } ? null : Selection;
        }
    }

    /// <summary>Adds a platoon that does nothing yet to an encounter.</summary>
    /// <returns>Its number, or -1 if the encounter cannot hold another.</returns>
    public int AddPlatoon(int encounter)
    {
        var where = new PlacedObject(PlatoonBlock, 0, 0, encounter);
        (TagField field, ITagBlock block) = FindBlock(Document.Slot.Tag, where);
        if (block.Count == field.MaxCount)
        {
            return -1;
        }

        TagBlock<Platoon> platoons = ((ScenarioTag)Document.Slot.Tag).Encounters[encounter].Platoons;
        int number = block.Count + 1;
        while (platoons.Any(platoon => platoon.Name == $"platoon_{number}"))
        {
            number++;
        }

        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "name", $"platoon_{number}");
        Document.Edit(WithBlock(Document.Slot.Tag, where, TagEdits.Insert(field, block, block.Count, element)));
        return block.Count;
    }

    /// <summary>Removes a platoon. Its squads stay, in no platoon, and nothing that would have happened to it happens any more.</summary>
    public void DeletePlatoon(int encounter, int platoon)
    {
        var where = new PlacedObject(PlatoonBlock, platoon, 0, encounter);
        (_, ITagBlock block) = FindBlock(Document.Slot.Tag, where);
        if (platoon >= block.Count)
        {
            return;
        }

        Tag tag = WithBlock(Document.Slot.Tag, where, TagEdits.Remove(block, platoon));
        tag = ChangeAll(tag, SquadBlock, encounter, (definition, squad) =>
            TagEdits.Set(definition, squad, "platoon", AfterRemoving(platoon, ((Squad)squad).Platoon)));
        tag = ChangeAll(tag, PlatoonBlock, encounter, (definition, element) =>
        {
            // -1 stands for the platoon itself, so one that pointed at the platoon that is gone has to stop altogether.
            var other = (Platoon)element;
            element = other.HappensTo == platoon
                ? TagEdits.Set(definition, element, "change_attacking_defending_state_when", PlatoonCondition.Never) : element;
            element = other.ManeuverHappensTo == platoon
                ? TagEdits.Set(definition, element, "maneuver_when", PlatoonCondition.Never) : element;
            element = TagEdits.Set(definition, element, "happens_to", AfterRemoving(platoon, other.HappensTo));
            return TagEdits.Set(definition, element, "maneuver_happens_to", AfterRemoving(platoon, other.ManeuverHappensTo));
        });
        Document.Edit(tag);
    }

    /// <summary>The number something has once another has been taken out of the same block. -1 if it is the one taken out, or already none.</summary>
    private static int AfterRemoving(int removed, int index) => index == removed ? -1 : index > removed ? index - 1 : index;

    /// <summary>A copy of the level with every squad or platoon of an encounter changed.</summary>
    private Tag ChangeAll(Tag tag, string blockName, int encounter, Func<TagStructDefinition, TagStruct, TagStruct> change)
    {
        var where = new PlacedObject(blockName, 0, 0, encounter);
        (TagField field, ITagBlock block) = FindBlock(tag, where);
        for (int i = 0; i < block.Count; i++)
        {
            block = TagEdits.Replace(block, i, change(field.Element!, block[i]));
        }

        return WithBlock(tag, where, block);
    }

    /// <summary>Changes one setting of an encounter, found by the name it has in files.</summary>
    /// <param name="continues">True to undo this together with the edit before, as while dragging.</param>
    public void SetEncounter(int encounter, string setting, object value, bool continues = false) =>
        Set(new PlacedObject(EncounterBlock, encounter), setting, value, continues);

    /// <summary>Changes one setting of a squad.</summary>
    public void SetSquad(int encounter, int squad, string setting, object value, bool continues = false) =>
        Set(new PlacedObject(SquadBlock, squad, 0, encounter), setting, value, continues);

    /// <summary>Changes one setting of a platoon.</summary>
    public void SetPlatoon(int encounter, int platoon, string setting, object value, bool continues = false) =>
        Set(new PlacedObject(PlatoonBlock, platoon, 0, encounter), setting, value, continues);

    private void Set(PlacedObject where, string setting, object value, bool continues)
    {
        (TagField field, ITagBlock block) = FindBlock(Document.Slot.Tag, where);
        TagStruct element = TagEdits.Set(field.Element!, block[where.Index], setting, value);
        Document.Edit(WithBlock(Document.Slot.Tag, where, TagEdits.Replace(block, where.Index, element)), continues);
    }

    /// <summary>Changes what a squad is made of, adding the actor variant to the level's palette if it is new.</summary>
    /// <returns>Why it could not be changed, or null.</returns>
    public string? SetSquadActor(int encounter, int squad, TagSlot what)
    {
        if (AddToPalette(Document.Slot.Tag, ActorPalette, what, out int entry) is not Tag tag)
        {
            return $"The level already uses {entry} kinds of actor, which is the most allowed.";
        }

        var where = new PlacedObject(SquadBlock, squad, 0, encounter);
        (TagField field, ITagBlock block) = FindBlock(tag, where);
        TagStruct element = TagEdits.Set(field.Element!, block[squad], "actor_type", entry);
        Document.Edit(WithBlock(tag, where, TagEdits.Replace(block, squad, element)));
        return null;
    }

    /// <summary>The actor variant a squad is made of, or null if none has been chosen.</summary>
    public TagSlot? FindSquadActor(Squad squad) => GetPaletteSlot(ActorPalette, squad.ActorType);

    /// <summary>
    /// Things about an encounter's squads that are allowed, but are often not what was meant. What is certainly
    /// wrong is found by checking the tag instead.
    /// </summary>
    public static IEnumerable<(int Squad, string Note)> FindSquadNotes(Encounter encounter)
    {
        PositionGroups placed = PositionGroups.None;
        foreach (FiringPosition position in encounter.FiringPositions)
        {
            placed |= (PositionGroups)(1 << (int)position.GroupIndex);
        }

        for (int i = 0; i < encounter.Squads.Count; i++)
        {
            Squad squad = encounter.Squads[i];
            PositionGroups missing = (squad.Attacking | squad.AttackingSearch | squad.AttackingGuard
                | squad.Defending | squad.DefendingSearch | squad.DefendingGuard) & ~placed;
            if (missing != PositionGroups.None)
            {
                yield return (i, $"uses positions {missing}, but none are placed");
            }

            if (squad.Attacking == PositionGroups.None && placed != PositionGroups.None)
            {
                yield return (i, "has nowhere chosen to fight from, so it fights from wherever it is");
            }

            if (squad.StartingLocations.Count > 0 && squad.Count > squad.StartingLocations.Count)
            {
                yield return (i, $"places {squad.Count} but has {squad.StartingLocations.Count} starting "
                    + $"{(squad.StartingLocations.Count == 1 ? "location" : "locations")}, so they share");
            }

            if (squad.MovePositions.Count == 0 && (IsMoving(squad.InitialState) || IsMoving(squad.ReturnState)))
            {
                yield return (i, "is told to walk a route, but has no move positions");
            }

            if (squad.AttackingGuard == PositionGroups.None && (IsGuarding(squad.InitialState) || IsGuarding(squad.ReturnState)))
            {
                yield return (i, "is told to guard, but has no positions to guard at");
            }
        }

        static bool IsMoving(SquadState state) => state is >= SquadState.MovingLoop and <= SquadState.MovingRepeatSamePosition;
        static bool IsGuarding(SquadState state) => state is SquadState.Guarding or SquadState.GuardingAtGuardPosition;
    }

    /// <summary>
    /// Adds an actor to a squad and selects it. The first one decides what the squad
    /// is made of. After that, one of another kind is marked as the exception.
    /// </summary>
    /// <param name="what">An actor variant, or null for whatever the squad is made of.</param>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceActor(TagSlot? what, int encounter, int squad, Vector3 position, float yaw)
    {
        var where = new PlacedObject(StartingLocationBlock, 0, 0, encounter, squad);
        Tag tag = Document.Slot.Tag;
        int entry = -1;
        if (what is not null)
        {
            if (AddToPalette(tag, ActorPalette, what, out entry) is not Tag added)
            {
                return $"The level already uses {entry} kinds of actor, which is the most allowed.";
            }

            tag = added;
        }

        (TagField field, ITagBlock block) = FindBlock(tag, where);
        if (block.Count == field.MaxCount)
        {
            return $"A squad can have {field.MaxCount} starting locations at most.";
        }

        Squad source = ((ScenarioTag)tag).Encounters[encounter].Squads[squad];
        var group = new PlacedObject(SquadBlock, squad, 0, encounter);
        (TagField squadsField, ITagBlock squads) = FindBlock(tag, group);
        TagStruct changed = source;
        if (entry >= 0 && source.ActorType < 0)
        {
            changed = TagEdits.Set(squadsField.Element!, changed, "actor_type", entry);
        }

        // A squad that places everyone it has room for goes on doing so.
        if (source.Count == block.Count)
        {
            changed = TagEdits.Set(squadsField.Element!, changed, "count", source.Count + 1);
        }

        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "position", Round(position, 3));
        element = TagEdits.Set(field.Element!, element, "facing", MathF.Round(yaw, 1));
        if (entry >= 0 && source.ActorType >= 0 && source.ActorType != entry)
        {
            element = TagEdits.Set(field.Element!, element, "actor_type", entry);
        }

        changed = squadsField.Element!.With(changed, field, TagEdits.Insert(field, block, block.Count, element));
        Document.Edit(WithBlock(tag, group, TagEdits.Replace(squads, squad, changed)));
        Selection = where with { Index = block.Count };
        return null;
    }

    /// <summary>Adds a place for a squad to patrol, and selects it.</summary>
    /// <param name="position">On the ground.</param>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceMovePosition(int encounter, int squad, Vector3 position, float yaw)
    {
        var where = new PlacedObject(MovePositionBlock, 0, 0, encounter, squad);
        (TagField field, ITagBlock block) = FindBlock(Document.Slot.Tag, where);
        if (block.Count == field.MaxCount)
        {
            return $"A squad can have {field.MaxCount} move positions at most.";
        }

        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "position", Round(position, 3));
        element = TagEdits.Set(field.Element!, element, "facing", MathF.Round(yaw, 1));
        Document.Edit(WithBlock(Document.Slot.Tag, where, TagEdits.Insert(field, block, block.Count, element)));
        Selection = where with { Index = block.Count };
        return null;
    }

    /// <summary>Adds a place for the actors of an encounter to stand, and selects it.</summary>
    /// <param name="position">On the ground.</param>
    /// <returns>Why it could not be added, or null.</returns>
    public string? PlaceFiringPosition(int encounter, Vector3 position, PositionGroup group)
    {
        var where = new PlacedObject(FiringPositionBlock, 0, 0, encounter);
        (TagField field, ITagBlock block) = FindBlock(Document.Slot.Tag, where);
        if (block.Count == field.MaxCount)
        {
            return $"An encounter can have {field.MaxCount} firing positions at most.";
        }

        TagStruct element = TagEdits.Set(field.Element!, field.Element!.Create(), "position", Round(position, 3));
        element = TagEdits.Set(field.Element!, element, "group_index", group);
        Document.Edit(WithBlock(Document.Slot.Tag, where, TagEdits.Insert(field, block, block.Count, element)));
        Selection = where with { Index = block.Count };
        return null;
    }

    /// <summary>Copies the selected object and selects the copy.</summary>
    /// <returns>Why it could not be copied, or null.</returns>
    public string? DuplicateSelected()
    {
        if (Selection is not PlacedObject placed || GetElement(placed) is not TagStruct element)
        {
            return null;
        }

        var aside = new Vector3(0.5f, 0, 0.5f);
        if (element is JumpHint jump)
        {
            return PlaceJump(jump.Start + aside, jump.End + aside);
        }

        if (element is StartingLocation start)
        {
            TagSlot? what = start.ActorType < 0 ? null : GetPaletteSlot(ActorPalette, start.ActorType);
            return PlaceActor(what, placed.Encounter, placed.Squad, start.Position + aside, start.Facing);
        }

        if (element is MovePosition move)
        {
            return PlaceMovePosition(placed.Encounter, placed.Squad, move.Position + aside, move.Facing);
        }

        if (element is FiringPosition firing)
        {
            return PlaceFiringPosition(placed.Encounter, firing.Position + aside, firing.GroupIndex);
        }

        if (element is FlightPoint flight)
        {
            return PlaceFlightPoint(flight.Position + aside);
        }

        TagField field = GetField(placed.Block);
        if (element is Conversation)
        {
            return Add(Document.Slot.Tag, field, placed.Index + 1, TagEdits.Set(
                field.Element!, element, "name", FindFreeName(ConversationBlock, "conversation")));
        }

        // Names must be different, so the copy starts without one. Volumes and flags cannot do without, so they get a new one.
        Vector3 position = ((IPlacement)element).Position;
        if (!IsMarker(placed))
        {
            element = TagEdits.Set(field.Element!, element, "name", "");
        }
        else if (placed.Block is VolumeBlock or FlagBlock or CameraBlock)
        {
            element = TagEdits.Set(field.Element!, element, "name", FindFreeName(
                placed.Block, placed.Block == VolumeBlock ? "volume" : placed.Block == FlagBlock ? "flag" : "camera"));
        }

        element = TagEdits.Set(field.Element!, element, "position", position + aside);
        return Add(Document.Slot.Tag, field, placed.Index + 1, element);
    }

    public void DeleteSelected()
    {
        if (Selection is PlacedObject placed && GetElement(placed) is not null)
        {
            (_, ITagBlock block) = FindBlock(Document.Slot.Tag, placed);
            Tag tag = WithBlock(Document.Slot.Tag, placed, TagEdits.Remove(block, placed.Index));
            if (placed.Block == StartingLocationBlock)
            {
                // A squad that placed one actor for each location goes on doing so. Otherwise the last one would share.
                var squad = placed with { Block = SquadBlock, Index = placed.Squad, Squad = -1 };
                (TagField field, ITagBlock squads) = FindBlock(tag, squad);
                int count = ((Squad)squads[squad.Index]).Count;
                count = count == block.Count ? count - 1 : count;
                tag = WithBlock(tag, squad, TagEdits.Replace(
                    squads, squad.Index, TagEdits.Set(field.Element!, squads[squad.Index], "count", count)));
            }

            if (placed.Block == FlightPointBlock && block.Count == 1)
            {
                // A hint with no points left is nothing, so it goes too.
                tag = (Tag)Definition.With(tag, GetField(FlightHintBlock), TagEdits.Remove(GetBlock(FlightHintBlock), placed.Hint));
            }

            Document.Edit(tag);
            Selection = null;
        }
    }

    /// <summary>The scenario element for a placement, or null if it no longer exists, such as after an undo.</summary>
    public TagStruct? GetElement(PlacedObject placed)
    {
        var scenario = (ScenarioTag)Document.Slot.Tag;
        if (placed.Encounter >= scenario.Encounters.Count || placed.Hint >= scenario.FlightHints.Count
            || (placed.Encounter >= 0 && placed.Squad >= scenario.Encounters[placed.Encounter].Squads.Count))
        {
            return null;
        }

        (_, ITagBlock block) = FindBlock(scenario, placed);
        return placed.Index < block.Count ? block[placed.Index] : null;
    }

    /// <summary>The block a placement is in. Inside a squad, that takes going through its encounter first.</summary>
    private (TagField Field, ITagBlock Block) FindBlock(Tag tag, PlacedObject placed)
    {
        TagStructDefinition structure = Definition;
        TagStruct holder = tag;
        IReadOnlyList<(string Block, int Index)> path = FindPath(placed);
        for (int i = 0; i < path.Count - 1; i++)
        {
            TagField step = structure.Fields.First(field => field.Name == path[i].Block);
            holder = ((ITagBlock)step.Get(holder))[path[i].Index];
            structure = step.Element!;
        }

        TagField last = structure.Fields.First(field => field.Name == path[^1].Block);
        return (last, (ITagBlock)last.Get(holder));
    }

    /// <summary>A copy of the level with the block a placement is in swapped for a changed one.</summary>
    private Tag WithBlock(Tag tag, PlacedObject placed, ITagBlock changed)
    {
        IReadOnlyList<(string Block, int Index)> path = FindPath(placed);
        return (Tag)Change(Definition, tag, 0);

        TagStruct Change(TagStructDefinition structure, TagStruct holder, int depth)
        {
            TagField field = structure.Fields.First(field => field.Name == path[depth].Block);
            if (depth == path.Count - 1)
            {
                return structure.With(holder, field, changed);
            }

            var block = (ITagBlock)field.Get(holder);
            TagStruct inner = Change(field.Element!, block[path[depth].Index], depth + 1);
            return structure.With(holder, field, TagEdits.Replace(block, path[depth].Index, inner));
        }
    }

    /// <summary>A copy of the level with a tag in one of its palettes, or null if the palette is full.</summary>
    /// <param name="entry">Which entry the tag is. If the palette is full, how many it holds.</param>
    private Tag? AddToPalette(Tag tag, string paletteName, TagSlot what, out int entry)
    {
        TagField paletteField = GetField(paletteName);
        var palette = (ITagBlock)paletteField.Get(tag);
        TagField reference = paletteField.Element!.Fields.Single();
        entry = 0;
        while (entry < palette.Count && ((ITagReference)reference.Get(palette[entry])).Slot != what)
        {
            entry++;
        }

        if (entry < palette.Count)
        {
            return tag;
        }

        if (palette.Count == paletteField.MaxCount)
        {
            return null;
        }

        TagStruct added = paletteField.Element.With(paletteField.Element.Create(), reference, reference.MakeReference(what));
        return (Tag)Definition.With(tag, paletteField, TagEdits.Insert(paletteField, palette, entry, added));
    }

    /// <summary>What a starting location places: its own actor variant, or its squad's.</summary>
    private TagSlot? FindActor(Squad squad, StartingLocation start) =>
        GetPaletteSlot(ActorPalette, start.ActorType >= 0 ? start.ActorType : squad.ActorType);

    private string? Add(Tag tag, TagField field, int index, TagStruct element)
    {
        int total = Kinds.Sum(kind => GetBlock(kind.Block).Count);
        var block = (ITagBlock)field.Get(tag);
        if (block.Count == field.MaxCount || (Kinds.Any(kind => kind.Block == field.Name) && total == GameState.MaxObjects))
        {
            return $"The level is full. It can hold {field.MaxCount} {field.Label.ToLowerInvariant()}, "
                + $"and {GameState.MaxObjects} objects in all.";
        }

        Document.Edit((Tag)Definition.With(tag, field, TagEdits.Insert(field, block, index, element)));
        Selection = new PlacedObject(field.Name, index);
        return null;
    }

    /// <summary>
    /// Takes in tags that one of the editor's own tools has just changed and saved, as it
    /// does ones that another program saved: between one tick and the next (Law 1).
    /// </summary>
    public void UseChangedTags()
    {
        _tagsWereReloaded = true;
        ApplyEdits();
    }

    private void ApplyEdits()
    {
        if ((_applied, _appliedNavmesh) == FindTags() && !_tagsWereReloaded)
        {
            return;
        }

        _tagsWereReloaded = false;
        (_applied, _appliedNavmesh) = FindTags();
        Level next = LoadLevel();
        if (World.Tick == 0)
        {
            // Nothing has happened yet, so this is the same as having opened the edited level.
            World.Reset(next, 0);
        }
        else if (!World.Edit(next))
        {
            _output.Print(next.ScriptErrors.IsEmpty
                ? "The scripts started again, because of that edit."
                : "The scripts have stopped until that is fixed.");
        }

        Clock.Jump();
    }

    /// <summary>What the running level depends on that can change while it is open.</summary>
    private (Tag Level, Tag? Navmesh) FindTags()
    {
        var scenario = (ScenarioTag)Document.Slot.Tag;
        return (scenario, scenario.Navmesh.Tag);
    }

    private Level LoadLevel()
    {
        Level level = Level.Load(Document.Slot);

        // Levels are loaded again on every step of a drag, so only mention what is new.
        string errors = string.Join('\n', level.ScriptErrors);
        if (errors != _scriptErrors)
        {
            _scriptErrors = errors;
            foreach (ScriptError error in level.ScriptErrors)
            {
                _output.Error("the level's script", error.Line, error.Message);
            }
        }

        FindPlacements(level);
        return level;
    }

    /// <summary>
    /// Lines up the running level's placements with the scenario's. They are in the
    /// same order, but the level leaves out any that have nothing chosen.
    /// </summary>
    private void FindPlacements(Level level)
    {
        _placed = new PlacedObject[level.Placements.Length];
        _placements.Clear();
        int next = 0;
        foreach ((_, string blockName, _) in Kinds)
        {
            ITagBlock block = GetBlock(blockName);
            for (int i = 0; i < block.Count && next < _placed.Length; i++)
            {
                if (level.Placements[next].Source == block[i])
                {
                    _placed[next] = new PlacedObject(blockName, i);
                    _placements.Add(_placed[next], next);
                    next++;
                }
            }
        }

        // The level says which squad each of the rest came from, and they are in the order of its starting locations.
        var scenario = (ScenarioTag)Document.Slot.Tag;
        for (; next < _placed.Length && level.Placements[next].Encounter >= 0; next++)
        {
            Placement placement = level.Placements[next];
            TagBlock<StartingLocation> starts = scenario.Encounters[placement.Encounter].Squads[placement.Squad].StartingLocations;
            for (int i = 0; i < starts.Count; i++)
            {
                if (placement.Source == starts[i])
                {
                    // Several actors can share one starting location. The first of them stands for it.
                    _placed[next] = new PlacedObject(StartingLocationBlock, i, 0, placement.Encounter, placement.Squad);
                    _placements.TryAdd(_placed[next], next);
                }
            }
        }
    }

    private TagField GetField(string name) => Definition.Fields.First(field => field.Name == name);

    private ITagBlock GetBlock(string name) => (ITagBlock)GetField(name).Get(Document.Slot.Tag);

    private TagSlot? GetPaletteSlot(string paletteName, int entry)
    {
        TagField field = GetField(paletteName);
        var palette = (ITagBlock)field.Get(Document.Slot.Tag);
        return entry >= 0 && entry < palette.Count
            ? ((ITagReference)field.Element!.Fields.Single().Get(palette[entry])).Slot
            : null;
    }

    /// <summary>Keeps saved numbers short. Adding zero turns "-0" into "0".</summary>
    private static Vector3 Round(Vector3 value, int digits) => Vector3.Zero
        + new Vector3(MathF.Round(value.X, digits), MathF.Round(value.Y, digits), MathF.Round(value.Z, digits));
}
