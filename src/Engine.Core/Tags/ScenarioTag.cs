using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Engine.Core.Navigation;
using Engine.Core.Physics;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Engine.Core.Tags;

/// <summary>The root tag of a level. Everything a level needs is reached through it.</summary>
[Tag("scenario", 2)]
public sealed partial class ScenarioTag : Tag
{
    [TagField("Notes about the level. The game does not use them.", Group = "Level")]
    public string Description { get; private set; } = "";

    [TagField("How physics behaves in this level. With none, normal values are used.", Group = "Level")]
    public TagReference<PhysicsSettingsTag> Physics { get; private set; }

    [TagField("Values for the whole game, such as what each difficulty changes. With none, no difficulty changes anything.", Group = "Level")]
    public TagReference<GlobalsTag> Globals { get; private set; }

    [TagField("The level's walls and floors, brought in from a level editor with Tool's import-level. With none, the level is only what is placed in it.", Group = "Level")]
    public TagReference<StructureTag> Structure { get; private set; }

    [TagField("The sun and the light of the sky. Tool's generate-lighting bakes the level's light from it. With none, a plain daylight is used.", Group = "Sky and weather")]
    public TagReference<SkyTag> Sky { get; private set; }

    [TagField("The weather over the whole level: rain, snow and the like. It is only drawn. With none, the air is clear.", Group = "Sky and weather")]
    public TagReference<WeatherParticleSystemTag> Weather { get; private set; }

    [TagField("A wind that gusts and veers. With none, the wind is steady.", Group = "Sky and weather")]
    public TagReference<WindTag> Wind { get; private set; }

    [TagField("Which way the wind carries the weather: 0 is north, and more turns it to the left as seen from above.", Unit = "°", Min = -360, Max = 360, Group = "Sky and weather")]
    public float WindDirection { get; private set; }

    [TagField("With no wind tag: how fast the wind carries the weather sideways, in meters a second. With one: what its speed is multiplied by, as in Halo, where 0 is taken as 1.", Min = 0, Max = 100, Group = "Sky and weather")]
    public float WindMagnitude { get; private set; }

    [TagField("Who the player is. With none, there is only a camera.", Group = "Player")]
    public TagReference<BipedTag> Player { get; private set; }

    [TagField("Where the player can start. One is picked each time they come back.", MaxCount = 32, Group = "Player")]
    public TagBlock<PlayerStart> PlayerStarts { get; private set; } = TagBlock<PlayerStart>.Empty;

    [TagField("The kinds of scenery this level can use.", MaxCount = 256, Group = "Scenery and decals")]
    public TagBlock<SceneryPaletteEntry> SceneryPalette { get; private set; } = TagBlock<SceneryPaletteEntry>.Empty;

    [TagField("Scenery placed in the level.", MaxCount = 2048, Group = "Scenery and decals")]
    public TagBlock<SceneryPlacement> Scenery { get; private set; } = TagBlock<SceneryPlacement>.Empty;

    [TagField("The kinds of decal placed in this level by hand.", MaxCount = 128, Group = "Scenery and decals")]
    public TagBlock<DecalPaletteEntry> DecalPalette { get; private set; } = TagBlock<DecalPaletteEntry>.Empty;

    [TagField("Decals placed in the level by hand, such as a painted sign or an old stain. They are there from the start and never fade.", MaxCount = 2048, Group = "Scenery and decals")]
    public TagBlock<DecalPlacement> Decals { get; private set; } = TagBlock<DecalPlacement>.Empty;

    [TagField("The kinds of crate this level can use.", MaxCount = 256, Group = "Crates")]
    public TagBlock<CratePaletteEntry> CratePalette { get; private set; } = TagBlock<CratePaletteEntry>.Empty;

    [TagField("Crates placed in the level.", MaxCount = 1024, Group = "Crates")]
    public TagBlock<CratePlacement> Crates { get; private set; } = TagBlock<CratePlacement>.Empty;

    [TagField("The kinds of biped this level can use.", MaxCount = 64, Group = "Characters")]
    public TagBlock<BipedPaletteEntry> BipedPalette { get; private set; } = TagBlock<BipedPaletteEntry>.Empty;

    [TagField("Bipeds placed in the level.", MaxCount = GameState.MaxBipeds, Group = "Characters")]
    public TagBlock<BipedPlacement> Bipeds { get; private set; } = TagBlock<BipedPlacement>.Empty;

    [TagField("The kinds of actor this level can use.", MaxCount = 64, Group = "Characters")]
    public TagBlock<ActorPaletteEntry> ActorPalette { get; private set; } = TagBlock<ActorPaletteEntry>.Empty;

    [TagField("Fights. Each is a group of squads in one place. Nobody who thinks for themselves is placed outside one.",
        MaxCount = GameState.MaxEncounters, Group = "Characters")]
    public TagBlock<Encounter> Encounters { get; private set; } = TagBlock<Encounter>.Empty;

    [TagField("The kinds of weapon this level can use.", MaxCount = 64, Group = "Weapons")]
    public TagBlock<WeaponPaletteEntry> WeaponPalette { get; private set; } = TagBlock<WeaponPaletteEntry>.Empty;

    [TagField("Weapons lying around in the level.", MaxCount = GameState.MaxWeapons, Group = "Weapons")]
    public TagBlock<WeaponPlacement> Weapons { get; private set; } = TagBlock<WeaponPlacement>.Empty;

    [TagField("The kinds of machine this level can use.", MaxCount = 64, Group = "Machines")]
    public TagBlock<MachinePaletteEntry> MachinePalette { get; private set; } = TagBlock<MachinePaletteEntry>.Empty;

    [TagField("Doors and other machines placed in the level.", MaxCount = GameState.MaxDevices, Group = "Machines")]
    public TagBlock<MachinePlacement> Machines { get; private set; } = TagBlock<MachinePlacement>.Empty;

    [TagField("The kinds of vehicle this level can use.", MaxCount = 64, Group = "Vehicles")]
    public TagBlock<VehiclePaletteEntry> VehiclePalette { get; private set; } = TagBlock<VehiclePaletteEntry>.Empty;

    [TagField("Vehicles placed in the level.", MaxCount = GameState.MaxVehicles, Group = "Vehicles")]
    public TagBlock<VehiclePlacement> Vehicles { get; private set; } = TagBlock<VehiclePlacement>.Empty;

    [TagField("Where characters can walk. Made with Generate Pathfinding in Builder or Tool.", Group = "Pathfinding")]
    public TagReference<NavmeshTag> Navmesh { get; private set; }

    [TagField("Places where characters can jump across a gap or up onto something.", MaxCount = 512, Group = "Pathfinding")]
    public TagBlock<JumpHint> JumpHints { get; private set; } = TagBlock<JumpHint>.Empty;

    [TagField("Ways for flyers through places they cannot fly straight across, each a list of points to fly along.", MaxCount = MaxFlightHints, Group = "Pathfinding")]
    public TagBlock<FlightHint> FlightHints { get; private set; } = TagBlock<FlightHint>.Empty;

    [TagField("Movements made in Builder with someone at the controls, for a script to play back on a biped or a vehicle.", MaxCount = MaxRecordings, Group = "Volumes, flags and cameras")]
    public TagBlock<Recording> Recordings { get; private set; } = TagBlock<Recording>.Empty;

    [TagField("What was at the controls on each tick of every recording, one recording after another.", IsImported = true, Group = "Volumes, flags and cameras")]
    public TagData RecordingData { get; private set; } = TagData.Empty;

    /// <summary>The most recordings a level has. Halo's has 1,024.</summary>
    public const int MaxRecordings = 128;

    /// <summary>What one recording holds, or nothing if it says it is somewhere the data does not reach.</summary>
    public ReadOnlySpan<byte> FindRecordingData(int index)
    {
        Recording recording = Recordings[index];
        return recording.DataOffset >= 0 && recording.DataLength >= 0 && (long)recording.DataOffset + recording.DataLength <= RecordingData.Bytes.Length
            ? RecordingData.Bytes.Slice(recording.DataOffset, recording.DataLength)
            : default;
    }

    /// <summary>The most flight hints a level has, and the most points in one.</summary>
    public const int MaxFlightHints = 16;
    public const int MaxFlightHintPoints = 16;

    [TagField("Level planes with fog under them, such as mist in a hollow. They are only drawn.", MaxCount = 32, Group = "Sky and weather")]
    public TagBlock<FogPlane> FogPlanes { get; private set; } = TagBlock<FogPlane>.Empty;

    [TagField("Boxes that scripts can test, to learn whether someone is inside.", MaxCount = 256, Group = "Volumes, flags and cameras")]
    public TagBlock<TriggerVolume> TriggerVolumes { get; private set; } = TagBlock<TriggerVolume>.Empty;

    [TagField("Named places that scripts can move things to and turn them towards.", MaxCount = 512, Group = "Volumes, flags and cameras")]
    public TagBlock<CutsceneFlag> CutsceneFlags { get; private set; } = TagBlock<CutsceneFlag>.Empty;

    [TagField("Places that scripts can put the camera, for cutscenes.", MaxCount = 512, Group = "Volumes, flags and cameras")]
    public TagBlock<CameraPoint> CameraPoints { get; private set; } = TagBlock<CameraPoint>.Empty;

    [TagField("Lines that scripts can show across the screen in a cutscene, such as the name of a chapter.", MaxCount = 64, Group = "Titles and messages")]
    public TagBlock<CutsceneTitle> CutsceneTitles { get; private set; } = TagBlock<CutsceneTitle>.Empty;

    [TagField("Lines that scripts can put on the screen, as help or as the objective. Importing a script replaces them with the messages file beside it, if there is one.", MaxCount = 256, Group = "Titles and messages")]
    public TagBlock<HudMessage> HudMessages { get; private set; } = TagBlock<HudMessage>.Empty;

    [TagField("Values that machines share, as in Halo. A machine can take its power or its position from one, so that a switch works a door.",
        MaxCount = GameState.MaxDeviceGroups, Group = "Machines")]
    public TagBlock<DeviceGroup> DeviceGroups { get; private set; } = TagBlock<DeviceGroup>.Empty;

    [TagField("The level that is started when this one is won, as a tag path such as levels/yard.scenario. Empty for none. It is a path, not a reference, so that opening a level does not load every level after it.", Group = "Level")]
    public string NextLevel { get; private set; } = "";

    [TagField("Names that are given to something while the level runs, such as whoever a conversation picks. A script uses one as it does the name of anything placed. Halo keeps every object's name in a list like this.",
        MaxCount = GameState.MaxFreeNames, Group = "Script")]
    public TagBlock<ObjectName> ObjectNames { get; private set; } = TagBlock<ObjectName>.Empty;

    [TagField("Talk between characters that a script starts by name, as in Halo: who takes part, and what each says in turn.",
        MaxCount = GameState.MaxConversations, Group = "Characters")]
    public TagBlock<Conversation> AiConversations { get; private set; } = TagBlock<Conversation>.Empty;

    [TagField("The tags its script names, as in Halo: sounds and animation graphs. Importing a script fills this in.", MaxCount = 256, IsImported = true, Group = "Script")]
    public TagBlock<ScenarioReference> References { get; private set; } = TagBlock<ScenarioReference>.Empty;

    [TagField("The script file it was imported from.", IsImported = true, Group = "Script")]
    public string ScriptSource { get; private set; } = "";

    [TagField("The level's RingScript. Change the source file, then import it again.", IsImported = true, Group = "Script")]
    public string Script { get; private set; } = "";

    public override IEnumerable<(string Field, string Message)> FindProblems()
    {
        // Encounters that are placed later only need room when that happens.
        int actors = Encounters.Where(encounter => (encounter.Flags & EncounterFlags.NotInitiallyCreated) == 0)
            .Sum(encounter => encounter.Squads.Sum(squad => squad.FindMostSize()));
        int total = Scenery.Count + Crates.Count + Bipeds.Count + actors + Weapons.Count + Machines.Count + Vehicles.Count;
        if (total > GameState.MaxObjects)
        {
            yield return ("", $"{total} objects are placed, and the most a level can hold is {GameState.MaxObjects}.");
        }

        if (Crates.Count + Weapons.Count > PhysicsSystem.MaxMoving)
        {
            yield return ("", $"{Crates.Count + Weapons.Count} crates and weapons are placed, "
                + $"and the most that can move at once is {PhysicsSystem.MaxMoving}.");
        }

        if (Bipeds.Count + actors > GameState.MaxBipeds)
        {
            yield return ("", $"{Bipeds.Count + actors} bipeds and actors are placed, and the most there can be is {GameState.MaxBipeds}.");
        }

        if (!Player.IsNone && PlayerStarts.Count == 0)
        {
            yield return ("player_starts", "The level has a player, but nowhere for them to start.");
        }

        for (int i = 0; i < ObjectNames.Count; i++)
        {
            if (ObjectNames[i].Name.Length == 0)
            {
                yield return ($"object_names[{i}].name", "It needs a name.");
            }
        }

        var names = new HashSet<string>();
        foreach ((string field, string name) in Names().Where(item => item.Name.Length > 0))
        {
            if (!NamePattern().IsMatch(name) || ScriptLanguage.IsReserved(name))
            {
                yield return (field, "Use lower case letters, digits and underscores, starting with a letter.");
            }
            else if (!names.Add(name))
            {
                yield return (field, $"Another object is already called '{name}'.");
            }
        }

        // Volumes and flags are only ever written where one is expected, so each kind has names of its own.
        foreach ((string field, string message) in FindNameProblems(
            "trigger_volumes", "trigger volume", TriggerVolumes.Select(volume => volume.Name)))
        {
            yield return (field, message);
        }

        foreach ((string field, string message) in FindNameProblems(
            "cutscene_flags", "cutscene flag", CutsceneFlags.Select(flag => flag.Name)))
        {
            yield return (field, message);
        }

        foreach ((string field, string message) in FindNameProblems(
            "hud_messages", "message", HudMessages.Select(line => line.Name)))
        {
            yield return (field, message);
        }

        foreach ((string field, string message) in FindNameProblems(
            "camera_points", "camera point", CameraPoints.Select(point => point.Name)))
        {
            yield return (field, message);
        }

        foreach ((string field, string message) in FindNameProblems(
            "cutscene_titles", "title", CutsceneTitles.Select(title => title.Name)))
        {
            yield return (field, message);
        }

        foreach ((string field, string message) in FindNameProblems(
            "ai_conversations", "conversation", AiConversations.Select(conversation => conversation.Name)))
        {
            yield return (field, message);
        }

        for (int i = 0; i < AiConversations.Count; i++)
        {
            Conversation conversation = AiConversations[i];
            for (int j = 0; j < conversation.Participants.Count; j++)
            {
                ConversationParticipant participant = conversation.Participants[j];
                string field = $"ai_conversations[{i}].participants[{j}]";
                if (participant.UseThisObject.Length > 0 && !Names().Any(item => item.Name == participant.UseThisObject))
                {
                    yield return ($"{field}.use_this_object", $"Nothing placed in this level is called '{participant.UseThisObject}'.");
                }

                if (participant.SetNewName.Length > 0 && !ObjectNames.Any(item => item.Name == participant.SetNewName))
                {
                    yield return ($"{field}.set_new_name", $"The level's object names have no '{participant.SetNewName}'. A name given while the level runs must be listed there.");
                }

                if (participant.EncounterName.Length > 0 && !Encounters.Any(encounter => encounter.Name == participant.EncounterName))
                {
                    yield return ($"{field}.encounter_name", $"This level has no encounter called '{participant.EncounterName}'.");
                }
            }

            for (int j = 0; j < conversation.Lines.Count; j++)
            {
                ConversationLine line = conversation.Lines[j];
                string field = $"ai_conversations[{i}].lines[{j}]";
                if (line.Participant >= conversation.Participants.Count)
                {
                    yield return ($"{field}.participant", $"This conversation only has {conversation.Participants.Count} participants.");
                }

                if (line.Addressee == ConversationAddressee.Participant && line.AddresseeParticipant >= conversation.Participants.Count)
                {
                    yield return ($"{field}.addressee_participant", $"This conversation only has {conversation.Participants.Count} participants.");
                }
            }
        }

        // Scripts write "yard" for an encounter and "yard/gate" for a squad, so those need names of their own.
        var encounters = new HashSet<string>();
        for (int i = 0; i < Encounters.Count; i++)
        {
            Encounter encounter = Encounters[i];
            if (!NamePattern().IsMatch(encounter.Name) || ScriptLanguage.IsReserved(encounter.Name))
            {
                yield return ($"encounters[{i}].name", "Use lower case letters, digits and underscores, starting with a letter.");
            }
            else if (!encounters.Add(encounter.Name))
            {
                yield return ($"encounters[{i}].name", $"Another encounter is already called '{encounter.Name}'.");
            }

            // Squads and platoons are written the same way, so they share their names.
            var squads = new HashSet<string>();
            for (int j = 0; j < encounter.Squads.Count + encounter.Platoons.Count; j++)
            {
                bool isSquad = j < encounter.Squads.Count;
                string name = isSquad ? encounter.Squads[j].Name : encounter.Platoons[j - encounter.Squads.Count].Name;
                string field = isSquad ? $"encounters[{i}].squads[{j}].name" : $"encounters[{i}].platoons[{j - encounter.Squads.Count}].name";
                if (name.Length > 0 && !NamePattern().IsMatch(name))
                {
                    yield return (field, "Use lower case letters, digits and underscores, starting with a letter.");
                }
                else if (name.Length > 0 && !squads.Add(name))
                {
                    yield return (field, $"Another squad or platoon in this encounter is already called '{name}'.");
                }
            }

            for (int j = 0; j < encounter.Squads.Count; j++)
            {
                Squad squad = encounter.Squads[j];
                if (squad.Platoon >= encounter.Platoons.Count)
                {
                    yield return ($"encounters[{i}].squads[{j}].platoon", $"This encounter only has {encounter.Platoons.Count} platoons.");
                }

                if (squad.ManeuverToSquad >= encounter.Squads.Count || squad.ManeuverToSquad == j)
                {
                    yield return ($"encounters[{i}].squads[{j}].maneuver_to_squad", "Pick another squad of this encounter, or -1.");
                }
            }

            for (int j = 0; j < encounter.Platoons.Count; j++)
            {
                Platoon platoon = encounter.Platoons[j];
                if (platoon.HappensTo >= encounter.Platoons.Count)
                {
                    yield return ($"encounters[{i}].platoons[{j}].happens_to", $"This encounter only has {encounter.Platoons.Count} platoons.");
                }

                if (platoon.ManeuverHappensTo >= encounter.Platoons.Count)
                {
                    yield return ($"encounters[{i}].platoons[{j}].maneuver_happens_to", $"This encounter only has {encounter.Platoons.Count} platoons.");
                }
            }
        }

        foreach (ScriptError error in Level.CompileScript(this).Errors)
        {
            yield return ("script", error.ToString());
        }
    }

    public override IEnumerable<(string Field, string Message)> FindWarnings()
    {
        for (int i = 0; i < Recordings.Count; i++)
        {
            if (RecordingStream.Count(FindRecordingData(i)) != Recordings[i].Length)
            {
                yield return ($"recordings[{i}]", $"The recording '{Recordings[i].Name}' is damaged, and will not play. Record it again.");
            }
            else if (Recordings[i].ControlVersion != RecordingStream.ControlVersion)
            {
                yield return ($"recordings[{i}].control_version", $"The recording '{Recordings[i].Name}' was made when the controls were different, and will not play. Record it again.");
            }
        }

        if (Navmesh.Tag is NavmeshTag navmesh && navmesh.BakedFrom != NavmeshSource.FindHash(this))
        {
            yield return ("navmesh", "The level has changed since pathfinding was generated. Generate it again.");
        }

        for (int i = 0; i < Encounters.Count; i++)
        {
            for (int j = 0; j < Encounters[i].Squads.Count; j++)
            {
                Squad squad = Encounters[i].Squads[j];
                if (squad.Count > 0 && squad.StartingLocations.Count == 0)
                {
                    yield return ($"encounters[{i}].squads[{j}].count", "Nobody will be placed, because the squad has no starting locations.");
                }

                // As Halo's editor warns: flyers want firing positions in the air, which only an encounter marked for them keeps there.
                bool flies = (uint)squad.ActorType < (uint)ActorPalette.Count && ActorPalette[squad.ActorType].Actor.Tag?.Unit.Tag?.Flies == true;
                if (flies && (Encounters[i].Flags & EncounterFlags.ThreeDFiringPositions) == 0)
                {
                    yield return ($"encounters[{i}].flags", $"The squad '{squad.Name}' flies, but the encounter is not marked three_d_firing_positions, so its firing positions are looked for on the ground.");
                }
            }
        }
    }

    /// <summary>
    /// Levels from before encounters placed each actor on its own. Each becomes a
    /// squad of one, in an encounter called "actors". Scripts that used their names
    /// need changing by hand.
    /// </summary>
    internal override bool TryReadOldField(string name, JsonElement value)
    {
        if (name != "actors" || value.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var squads = new List<Squad>();
        foreach (JsonElement actor in value.EnumerateArray())
        {
            if (actor.ValueKind != JsonValueKind.Object || squads.Count == GameState.MaxSquads)
            {
                return false;
            }

            string squad = actor.TryGetProperty("name", out JsonElement text) && text.ValueKind == JsonValueKind.String ? text.GetString()! : "";
            int palette = actor.TryGetProperty("palette", out JsonElement number) && number.TryGetInt32(out int entry) ? entry : -1;
            float[] position = ReadNumbers(actor, "position");
            float[] rotation = ReadNumbers(actor, "rotation");
            squads.Add(new Squad(squad, palette, new Vector3(position[0], position[1], position[2]), rotation[0]));
        }

        if (squads.Count > 0)
        {
            Encounters = TagBlock<Encounter>.Of([.. Encounters, new Encounter("actors", squads)]);
        }

        return true;

        static float[] ReadNumbers(JsonElement actor, string field)
        {
            var numbers = new float[3];
            if (actor.TryGetProperty(field, out JsonElement list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() == 3)
            {
                for (int i = 0; i < 3; i++)
                {
                    numbers[i] = list[i].ValueKind == JsonValueKind.Number && list[i].TryGetSingle(out float one) && float.IsFinite(one) ? one : 0;
                }
            }

            return numbers;
        }
    }

    private static IEnumerable<(string Field, string Message)> FindNameProblems(string block, string kind, IEnumerable<string> names)
    {
        var taken = new HashSet<string>();
        int i = 0;
        foreach (string name in names)
        {
            string field = $"{block}[{i++}].name";
            if (!NamePattern().IsMatch(name) || ScriptLanguage.IsReserved(name))
            {
                yield return (field, "Use lower case letters, digits and underscores, starting with a letter.");
            }
            else if (!taken.Add(name))
            {
                yield return (field, $"Another {kind} is already called '{name}'.");
            }
        }
    }

    private IEnumerable<(string Field, string Name)> Names() =>
        Scenery.Select((item, i) => ($"scenery[{i}].name", item.Name))
            .Concat(Crates.Select((item, i) => ($"crates[{i}].name", item.Name)))
            .Concat(Bipeds.Select((item, i) => ($"bipeds[{i}].name", item.Name)))
            .Concat(Weapons.Select((item, i) => ($"weapons[{i}].name", item.Name)))
            .Concat(Machines.Select((item, i) => ($"machines[{i}].name", item.Name)))
            .Concat(Vehicles.Select((item, i) => ($"vehicles[{i}].name", item.Name)))
            .Concat(ObjectNames.Select((item, i) => ($"object_names[{i}].name", item.Name)));

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*\z")]
    private static partial Regex NamePattern();
}

/// <summary>What everything placed in a level has in common.</summary>
public interface IPlacement
{
    string Name { get; }

    /// <summary>Which palette entry it is, or -1 for none.</summary>
    int Palette { get; }

    Vector3 Position { get; }

    /// <summary>Yaw, pitch and roll, in degrees.</summary>
    Vector3 Rotation { get; }
}

/// <summary>When a placed object is left out. The name is Halo's.</summary>
[Flags]
public enum NotPlaced
{
    None = 0,
    /// <summary>It only appears once a script creates it.</summary>
    Automatically = 1 << 0,
}

/// <summary>What placed objects have in common, as opposed to things that only mark a place.</summary>
public interface IObjectPlacement : IPlacement
{
    NotPlaced NotPlaced { get; }
}

/// <summary>
/// A box that scripts can test. As in Halo it is a corner, how far the box reaches
/// from there, and which way it is turned.
/// </summary>
public sealed class TriggerVolume : TagStruct, IPlacement
{
    [TagField("What scripts call it.")]
    public string Name { get; private set; } = "";

    [TagField("One corner of the box.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("How far the box reaches from that corner: to its right, up and back.", Unit = "m", Min = 0.01f, Max = 10_000)]
    public Vector3 Size { get; private set; } = new(4, 3, 4);

    [TagField("Yaw, pitch and roll. The box turns about its corner.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    [TagField("Nobody on foot plans a way through it, as through a shut door. For ground that a script makes hurt. Someone already inside can still walk out.")]
    public bool KeepsActorsOut { get; private set; }

    int IPlacement.Palette => -1;
}

/// <summary>
/// A level rectangle with fog under it, however far down. In Halo a fog plane is a
/// face of the level itself, marked as one, and the editor gives it a fog. Faces
/// cannot be marked here yet, so ours is placed like a trigger volume.
/// </summary>
public sealed class FogPlane : TagStruct, IPlacement
{
    [TagField("The fog under it.")]
    public TagReference<FogTag> Fog { get; private set; }

    [TagField("The middle of the plane, at the height of the fog's top.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("How far it reaches from side to side.", Unit = "m", Min = 0.1f, Max = 10_000)]
    public float Width { get; private set; } = 20;

    [TagField("How far it reaches from front to back.", Unit = "m", Min = 0.1f, Max = 10_000)]
    public float Length { get; private set; } = 20;

    [TagField("Yaw turns it. It always lies level, so pitch and roll are not used.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    string IPlacement.Name => "";

    int IPlacement.Palette => -1;

    /// <summary>One corner of the plane, in the level: 0 to 3, going round.</summary>
    public Vector3 FindCorner(int corner)
    {
        (float sin, float cos) = MathF.SinCos(Rotation.X * (MathF.PI / 180));
        float x = (corner is 0 or 3 ? -Width : Width) / 2;
        float z = (corner is 0 or 1 ? -Length : Length) / 2;
        return Position + new Vector3(x * cos + z * sin, 0, z * cos - x * sin);
    }

    /// <summary>
    /// How much of a place the fog under this plane hides, seen from somewhere: from 0 to the fog's maximum
    /// density. It goes by how far the line of sight runs through the fog: the fog's opaque distance hides
    /// all it can along the level, its opaque depth straight down, and something between the two on a slant.
    /// The engine's shaders work out the same for every pixel.
    /// </summary>
    public float FindHidden(FogTag fog, Vector3 eye, Vector3 place)
    {
        (float sin, float cos) = MathF.SinCos(Rotation.X * (MathF.PI / 180));
        var side = new Vector3(cos, 0, -sin) / (Width / 2);
        var rise = new Vector3(sin, 0, cos) / (Length / 2);

        // Where along the line of sight, from 0 at the eye to 1 at the place, it is inside the plane's edges.
        (float first, float last) = (0, 1);
        Narrow(Vector3.Dot(eye - Position, side), Vector3.Dot(place - Position, side), ref first, ref last);
        Narrow(Vector3.Dot(eye - Position, rise), Vector3.Dot(place - Position, rise), ref first, ref last);

        // And where it is under the plane.
        float eyeDepth = Position.Y - eye.Y;
        float placeDepth = Position.Y - place.Y;
        float step = Apart(placeDepth - eyeDepth);
        float crosses = -eyeDepth / step;
        (first, last) = step > 0 ? (MathF.Max(first, crosses), last) : (first, MathF.Min(last, crosses));

        // The part of the line of sight that is in the fog: how far it runs along the level, measured in
        // opaque distances, and how far down or up, measured in opaque depths.
        Vector3 run = (place - eye) * MathF.Max(last - first, 0);
        float along = new Vector2(run.X, run.Z).Length() / MathF.Max(fog.OpaqueDistance, 0.01f);
        float down = MathF.Abs(run.Y) / MathF.Max(fog.OpaqueDepth, 0.01f);
        return Math.Clamp(fog.MaximumDensity, 0, 1) * Math.Clamp(MathF.Sqrt(along * along + down * down), 0, 1);

        // Keeps the part of the line that is between -1 and 1, measured across the plane.
        static void Narrow(float from, float to, ref float first, ref float last)
        {
            float step = Apart(to - from);
            (float one, float other) = ((-1 - from) / step, (1 - from) / step);
            (first, last) = (MathF.Max(first, MathF.Min(one, other)), MathF.Min(last, MathF.Max(one, other)));
        }

        // A number that is never too near nothing to divide by, and keeps its sign.
        static float Apart(float value) => MathF.Abs(value) < 0.000001f ? 0.000001f : value;
    }

    /// <summary>How far a place is from the nearest part of the fog under this plane: nothing for a place inside it.</summary>
    public float FindDistance(FogTag fog, Vector3 place)
    {
        (float sin, float cos) = MathF.SinCos(Rotation.X * (MathF.PI / 180));
        Vector3 from = place - Position;
        float x = MathF.Max(MathF.Abs(from.X * cos - from.Z * sin) - Width / 2, 0);
        float z = MathF.Max(MathF.Abs(from.X * sin + from.Z * cos) - Length / 2, 0);
        return new Vector3(x, MathF.Max(from.Y, 0), z).Length();
    }
}

/// <summary>A tag that the level's script names. Being listed here is what loads it with the level.</summary>
public sealed class ScenarioReference : TagStruct
{
    /// <summary>What a sound tag's path ends in.</summary>
    public const string SoundType = ".sound";

    [TagField("A sound the script plays.", IsImported = true)]
    public TagReference<SoundTag> Sound { get; private set; }

    /// <summary>What an animation graph's path ends in.</summary>
    public const string GraphType = ".animation_graph";

    [TagField("An animation graph the script plays clips from.", IsImported = true)]
    public TagReference<AnimationGraphTag> AnimationGraph { get; private set; }

    /// <summary>What a looping sound tag's path ends in.</summary>
    public const string LoopingType = ".sound_looping";

    [TagField("A looping sound the script starts and stops, such as music.", IsImported = true)]
    public TagReference<SoundLoopingTag> SoundLooping { get; private set; }

    /// <summary>What a damage effect tag's path ends in.</summary>
    public const string DamageType = ".damage_effect";

    [TagField("A damage effect the script does to something.", IsImported = true)]
    public TagReference<DamageEffectTag> DamageEffect { get; private set; }

    /// <summary>What an effect tag's path ends in.</summary>
    public const string EffectType = ".effect";

    [TagField("An effect the script makes somewhere.", IsImported = true)]
    public TagReference<EffectTag> Effect { get; private set; }

    /// <summary>What the script calls the effect, in the same way as a sound. Empty if there is none.</summary>
    public string EffectName => Effect.Slot?.Path is string path && path.EndsWith(EffectType, StringComparison.Ordinal)
        ? path[..^EffectType.Length]
        : "";

    /// <summary>What the script calls the damage effect, in the same way as a sound. Empty if there is none.</summary>
    public string DamageName => DamageEffect.Slot?.Path is string path && path.EndsWith(DamageType, StringComparison.Ordinal)
        ? path[..^DamageType.Length]
        : "";

    /// <summary>What the script calls the looping sound, in the same way as a sound. Empty if there is none.</summary>
    public string LoopingName => SoundLooping.Slot?.Path is string path && path.EndsWith(LoopingType, StringComparison.Ordinal)
        ? path[..^LoopingType.Length]
        : "";

    /// <summary>What the script calls the sound: its path without the type. Empty if there is none.</summary>
    public string SoundName => Sound.Slot?.Path is string path && path.EndsWith(SoundType, StringComparison.Ordinal)
        ? path[..^SoundType.Length]
        : "";

    /// <summary>What the script calls the animation graph, in the same way. Empty if there is none.</summary>
    public string GraphName => AnimationGraph.Slot?.Path is string path && path.EndsWith(GraphType, StringComparison.Ordinal)
        ? path[..^GraphType.Length]
        : "";
}

/// <summary>When a conversation gives up, and what it needs to begin. The names are Halo's.</summary>
[Flags]
public enum ConversationFlags
{
    None = 0,
    /// <summary>It stops if anyone taking part dies.</summary>
    StopIfDeath = 1 << 0,
    /// <summary>It stops if anyone taking part is hurt.</summary>
    StopIfDamaged = 1 << 1,
    /// <summary>It stops if anyone taking part can see an enemy.</summary>
    StopIfVisibleEnemy = 1 << 2,
    /// <summary>It stops if anyone taking part knows of an enemy, seen or not.</summary>
    StopIfAlertedToEnemy = 1 << 3,
    /// <summary>It does not begin until someone taking part has a clear view of a player.</summary>
    PlayerMustBeVisible = 1 << 4,
    /// <summary>Those taking part stand still for it, and do not patrol or follow anyone.</summary>
    StopOtherActions = 1 << 5,
    /// <summary>If it cannot begin when a script asks, it goes on trying until it can or a script stops it.</summary>
    KeepTryingToPlay = 1 << 6,
    /// <summary>It does not begin until a player is looking towards someone taking part.</summary>
    PlayerMustBeLooking = 1 << 7,
}

/// <summary>The names are Halo's.</summary>
[Flags]
public enum ConversationParticipantFlags
{
    None = 0,
    /// <summary>The conversation goes ahead without this one, and leaves out its lines.</summary>
    Optional = 1 << 0,
    /// <summary>If nobody can be found for this one, the next participant takes its place.</summary>
    HasAlternate = 1 << 1,
    /// <summary>It only takes part when nobody could be found for the participant before it.</summary>
    IsAlternate = 1 << 2,
}

/// <summary>
/// Who may fill a participant's place. The names are Halo's. A sergeant here is an actor of a kind that some
/// other kind in the level names as its leader, since Halo's sergeants are two of its own characters.
/// </summary>
public enum ConversationSelection
{
    /// <summary>An actor near a player who is not the player's enemy.</summary>
    FriendlyActor,
    /// <summary>Nobody: a voice from nowhere, heard as if beside whoever listens.</summary>
    Disembodied,
    /// <summary>An actor near a player, on any side.</summary>
    AnyActor,
    /// <summary>A friendly actor anywhere in the level, heard as if beside whoever listens.</summary>
    RadioUnit,
    /// <summary>A friendly actor riding in the vehicle the player is in.</summary>
    InPlayersVehicle,
    /// <summary>A friendly actor near a player who is on foot.</summary>
    NotInAVehicle,
    /// <summary>A friendly actor near a player: a sergeant if there is one, and otherwise anyone.</summary>
    PreferSergeant,
    /// <summary>A friendly sergeant anywhere in the level, heard as if beside whoever listens.</summary>
    RadioSergeant,
}

/// <summary>Someone who takes part in a conversation. The fields are Halo's.</summary>
public sealed class ConversationParticipant : TagStruct
{
    [TagField("What happens if nobody can be found for it.")]
    public ConversationParticipantFlags Flags { get; private set; }

    [TagField("Who may fill it, when no object is named below.")]
    public ConversationSelection SelectionType { get; private set; }

    [TagField("Only this kind of actor may fill it. -1 for any.", IndexOf = nameof(ScenarioTag.ActorPalette))]
    public int ActorType { get; private set; } = -1;

    [TagField("The name of a biped placed in the level, or one of the level's object names, which fills it whoever else is about. Empty to pick someone.")]
    public string UseThisObject { get; private set; } = "";

    [TagField("One of the level's object names. Whoever fills this is called that from then on, so that scripts can find them. The name is Halo's.")]
    public string SetNewName { get; private set; } = "";

    [TagField("Only an actor of this encounter may fill it. Empty for any.")]
    public string EncounterName { get; private set; } = "";
}

/// <summary>Who looks at whom during a line, and what it waits for. The names are Halo's.</summary>
[Flags]
public enum ConversationLineFlags
{
    None = 0,
    AddresseeLookAtSpeaker = 1 << 0,
    EveryoneLookAtSpeaker = 1 << 1,
    EveryoneLookAtAddressee = 1 << 2,
    /// <summary>After this line the conversation waits for a script to call ai_conversation_advance.</summary>
    WaitAfterUntilToldToAdvance = 1 << 3,
    /// <summary>The speaker first comes within the conversation's run-to-player distance of a player.</summary>
    WaitUntilSpeakerNearby = 1 << 4,
    /// <summary>Everyone taking part first comes that near.</summary>
    WaitUntilEveryoneNearby = 1 << 5,
}

/// <summary>Whom a line is said to. The names are Halo's.</summary>
public enum ConversationAddressee
{
    None,
    Player,
    Participant,
}

/// <summary>One voice's recording of a line.</summary>
public sealed class ConversationVariant : TagStruct
{
    [TagField("The voice it is in: the dialogue variant number of the bipeds that speak it.", Min = 0, Max = 999)]
    public int VariantNumber { get; private set; }

    [TagField("The sound. How long the line lasts is read from it.", IsMadeLocally = true)]
    public TagReference<SoundTag> Sound { get; private set; }
}

/// <summary>One thing said in a conversation. The fields are Halo's, except that each variant says which voice it is in.</summary>
public sealed class ConversationLine : TagStruct
{
    [TagField("Who looks at whom while it is said, and what it waits for.")]
    public ConversationLineFlags Flags { get; private set; }

    [TagField("Who says it, counting this conversation's participants from 0.", Min = 0, Max = GameState.MaxConversationParticipants - 1)]
    public int Participant { get; private set; }

    [TagField("Whom it is said to.")]
    public ConversationAddressee Addressee { get; private set; }

    [TagField("Which participant that is, when it is said to one.", Min = 0, Max = GameState.MaxConversationParticipants - 1)]
    public int AddresseeParticipant { get; private set; }

    [TagField("How long to wait before saying it, after the line before.", Unit = "s", Min = 0, Max = 600)]
    public float LineDelayTime { get; private set; }

    [TagField("The line as each voice says it. The speaker gets the one for its biped's dialogue variant number, or else the first.", MaxCount = 6)]
    public TagBlock<ConversationVariant> Variants { get; private set; } = TagBlock<ConversationVariant>.Empty;
}

/// <summary>Talk between characters, which a script starts by name. The fields are Halo's.</summary>
public sealed class Conversation : TagStruct
{
    [TagField("What scripts call it.")]
    public string Name { get; private set; } = "";

    [TagField("When it gives up, and what it needs to begin.")]
    public ConversationFlags Flags { get; private set; }

    [TagField("It only begins while those taking part are this near a player. 0 for any distance. Voices from nowhere and radio units do not count.", Unit = "m", Min = 0, Max = 1_000)]
    public float TriggerDistance { get; private set; }

    [TagField("How near a player speakers come for a line that waits for them to be nearby. They run there. 0 for wherever they are.", Unit = "m", Min = 0, Max = 1_000)]
    public float RunToPlayerDist { get; private set; }

    [TagField("Who takes part.", MaxCount = GameState.MaxConversationParticipants)]
    public TagBlock<ConversationParticipant> Participants { get; private set; } = TagBlock<ConversationParticipant>.Empty;

    [TagField("What is said, in order.", MaxCount = 32)]
    public TagBlock<ConversationLine> Lines { get; private set; } = TagBlock<ConversationLine>.Empty;
}

/// <summary>A line of text that scripts can show by name.</summary>
public sealed class HudMessage : TagStruct
{
    [TagField("What scripts call it.")]
    public string Name { get; private set; } = "";

    [TagField("What the player reads.")]
    public string Text { get; private set; } = "";
}

/// <summary>A name that belongs to nothing placed, and is given to something while the level runs.</summary>
public sealed class ObjectName : TagStruct
{
    [TagField("What scripts call whatever has it.")]
    public string Name { get; private set; } = "";
}

/// <summary>A named place and direction, for scripts.</summary>
public sealed class CutsceneFlag : TagStruct, IPlacement
{
    [TagField("What scripts call it.")]
    public string Name { get; private set; } = "";

    [TagField("Where it is. Something moved here has its center put here.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Which way it faces: yaw, pitch and roll. Roll is not used.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    int IPlacement.Palette => -1;
}

/// <summary>A named place to see the level from, for scripts. The fields are Halo's.</summary>
public sealed class CameraPoint : TagStruct, IPlacement
{
    [TagField("What scripts call it.")]
    public string Name { get; private set; } = "";

    [TagField("Where the camera is.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Which way it looks: yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    [TagField("How much it sees from top to bottom. 0 for as much as the game usually shows.", Unit = "°", Min = 0, Max = 150)]
    public float FieldOfView { get; private set; }

    int IPlacement.Palette => -1;
}

/// <summary>Which side of its place a title's text starts from. The names are Halo's.</summary>
public enum TitleJustification
{
    Left,
    Right,
    Center,
}

/// <summary>A line shown across the screen during a cutscene, which fades in, stays and fades out. The fields are Halo's.</summary>
public sealed class CutsceneTitle : TagStruct
{
    [TagField("What scripts call it.")]
    public string Name { get; private set; } = "";

    [TagField("What the player reads.")]
    public string Text { get; private set; } = "";

    [TagField("How far across the screen it goes, from 0 at the left to 1 at the right.", Min = 0, Max = 1)]
    public float Across { get; private set; } = 0.5f;

    [TagField("How far down the screen it goes, from 0 at the top to 1 at the bottom.", Min = 0, Max = 1)]
    public float Down { get; private set; } = 0.8f;

    [TagField("Whether the text starts at that place, ends at it or is centered on it.")]
    public TitleJustification Justification { get; private set; } = TitleJustification.Center;

    [TagField("How big the text is, against ordinary text.", Min = 0.5f, Max = 8)]
    public float TextScale { get; private set; } = 2;

    [TagField("The color of the text.")]
    public TagColor TextColor { get; private set; } = new(1, 1, 1);

    [TagField("The color of the shadow behind it.")]
    public TagColor ShadowColor { get; private set; } = new(0, 0, 0);

    [TagField("How long it takes to appear.", Unit = "s", Min = 0, Max = 60)]
    public float FadeInTime { get; private set; } = 1;

    [TagField("How long it stays.", Unit = "s", Min = 0, Max = 600)]
    public float UpTime { get; private set; } = 3;

    [TagField("How long it takes to go.", Unit = "s", Min = 0, Max = 60)]
    public float FadeOutTime { get; private set; } = 1;

    /// <summary>How long it is on the screen in all, in ticks.</summary>
    public int FindTicks() => EngineInfo.ToTicks(FadeInTime) + EngineInfo.ToTicks(UpTime) + EngineInfo.ToTicks(FadeOutTime);
}

public sealed class PlayerStart : TagStruct, IPlacement
{
    [TagField("Where the middle of the player starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Which way they face: yaw, pitch and roll. Roll is not used.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    string IPlacement.Name => "";

    int IPlacement.Palette => -1;
}

public sealed class DecalPaletteEntry : TagStruct
{
    [TagField("The decal this entry stands for.")]
    public TagReference<DecalTag> Decal { get; private set; }
}

/// <summary>
/// A decal put in a level by hand, as Halo's editor does. It is part of the level and
/// not of the game as it runs: it is only drawn, it never fades, and nothing takes
/// its place. Halo keeps a yaw and a pitch for each. Ours has a roll as well, which
/// turns it on its surface.
/// </summary>
public sealed class DecalPlacement : TagStruct, IPlacement
{
    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.DecalPalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its middle is, on the surface it marks.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw and pitch say which way it faces, which is out of its surface: a pitch of 90 for a floor. Roll turns it on the surface.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    string IPlacement.Name => "";
}

public sealed class SceneryPaletteEntry : TagStruct
{
    [TagField("The scenery this entry stands for.")]
    public TagReference<SceneryTag> Scenery { get; private set; }
}

public sealed class SceneryPlacement : TagStruct, IObjectPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.SceneryPalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center is.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    [TagField("When it is left out of the level.")]
    public NotPlaced NotPlaced { get; private set; }
}

public sealed class MachinePaletteEntry : TagStruct
{
    [TagField("The machine this entry stands for.")]
    public TagReference<DeviceMachineTag> Machine { get; private set; }
}

[Flags]
public enum DeviceGroupFlags
{
    None = 0,
    /// <summary>Once it has changed, it stays as it is, whatever asks.</summary>
    CanChangeOnlyOnce = 1 << 0,
}

/// <summary>A value from 0 to 1 that machines share. The fields are Halo's.</summary>
public sealed class DeviceGroup : TagStruct
{
    [TagField("What scripts and machines call it.")]
    public string Name { get; private set; } = "";

    [TagField("What it starts at, from 0 to 1.", Min = 0, Max = 1)]
    public float InitialValue { get; private set; }

    [TagField("Things to turn on.")]
    public DeviceGroupFlags Flags { get; private set; }
}

/// <summary>How a machine starts out in a level. The names are Halo's.</summary>
[Flags]
public enum MachinePlacementFlags
{
    None = 0,
    InitiallyOpen = 1 << 0,
    /// <summary>It has no power until a script gives it some, so it does not move.</summary>
    InitiallyOff = 1 << 1,
    /// <summary>A door that only opens when a script tells it to.</summary>
    DoesNotOperateAutomatically = 1 << 2,
}

public sealed class MachinePlacement : TagStruct, IObjectPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.MachinePalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center is.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    [TagField("How it starts out.")]
    public MachinePlacementFlags Flags { get; private set; }

    [TagField("The device group it takes its power from, or -1 for none.", IndexOf = nameof(ScenarioTag.DeviceGroups))]
    public int PowerGroup { get; private set; } = -1;

    [TagField("The device group it takes its position from and gives it to, or -1 for none. A switch and a door that share one move together.", IndexOf = nameof(ScenarioTag.DeviceGroups))]
    public int PositionGroup { get; private set; } = -1;

    [TagField("When it is left out of the level.")]
    public NotPlaced NotPlaced { get; private set; }
}

public sealed class VehiclePaletteEntry : TagStruct
{
    [TagField("The vehicle this entry stands for.")]
    public TagReference<VehicleTag> Vehicle { get; private set; }
}

public sealed class VehiclePlacement : TagStruct, IObjectPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.VehiclePalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its middle starts. Leave its wheels a little above the ground.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    [TagField("When it is left out of the level.")]
    public NotPlaced NotPlaced { get; private set; }
}

public sealed class CratePaletteEntry : TagStruct
{
    [TagField("The crate this entry stands for.")]
    public TagReference<CrateTag> Crate { get; private set; }
}

public sealed class CratePlacement : TagStruct, IObjectPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.CratePalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    [TagField("When it is left out of the level.")]
    public NotPlaced NotPlaced { get; private set; }
}

public sealed class BipedPaletteEntry : TagStruct
{
    [TagField("The biped this entry stands for.")]
    public TagReference<BipedTag> Biped { get; private set; }
}

public sealed class BipedPlacement : TagStruct, IObjectPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.BipedPalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Which way it faces: yaw, pitch and roll. Roll is not used.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    [TagField("When it is left out of the level.")]
    public NotPlaced NotPlaced { get; private set; }
}

public sealed class ActorPaletteEntry : TagStruct
{
    [TagField("The actor variant this entry stands for.")]
    public TagReference<ActorVariantTag> Actor { get; private set; }
}

[Flags]
public enum EncounterFlags
{
    None = 0,
    /// <summary>Nobody appears until a script places the encounter.</summary>
    NotInitiallyCreated = 1 << 0,
    InitiallyBlind = 1 << 1,
    InitiallyDeaf = 1 << 2,
    /// <summary>They stand still and do nothing until a script wakes them.</summary>
    InitiallyBraindead = 1 << 3,
    /// <summary>Squads that say how are topped up as their actors die.</summary>
    RespawnEnabled = 1 << 4,
    /// <summary>
    /// Its firing positions are where they were put, in the air if need be, and are not looked for on the ground.
    /// An encounter of flyers wants this. The name is Halo's: "3D firing positions".
    /// </summary>
    ThreeDFiringPositions = 1 << 5,
}

[Flags]
public enum PlatoonFlags
{
    None = 0,
    /// <summary>When its squads maneuver, their actors run to the new squad without stopping to fight.</summary>
    FleeWhenManeuvering = 1 << 0,
    StartInDefendingState = 1 << 1,
}

/// <summary>What has to have happened to a platoon for something to follow.</summary>
public enum PlatoonCondition
{
    Never,
    /// <summary>Three quarters or less of its health is left, counting the dead as having none.</summary>
    Strength75,
    Strength50,
    Strength25,
    AnybodyDead,
    /// <summary>A quarter or more of those placed are dead.</summary>
    Dead25,
    Dead50,
    Dead75,
    AllButOneDead,
    AllDead,
}

public enum SearchBehavior
{
    Normal,
    /// <summary>They watch where they lost someone, but never go to look.</summary>
    Never,
    /// <summary>They go on looking for three times as long.</summary>
    Tenacious,
}

/// <summary>The group a firing position is in. Squads say which groups they may use.</summary>
public enum PositionGroup
{
    A,
    B,
    C,
    D,
    E,
    F,
    G,
    H,
    I,
    J,
    K,
    L,
    M,
    N,
    O,
    P,
    Q,
    R,
    S,
    T,
    U,
    V,
    W,
    X,
    Y,
    Z,
}

/// <summary>Any number of groups of firing positions.</summary>
[Flags]
public enum PositionGroups
{
    None = 0,
    A = 1 << 0,
    B = 1 << 1,
    C = 1 << 2,
    D = 1 << 3,
    E = 1 << 4,
    F = 1 << 5,
    G = 1 << 6,
    H = 1 << 7,
    I = 1 << 8,
    J = 1 << 9,
    K = 1 << 10,
    L = 1 << 11,
    M = 1 << 12,
    N = 1 << 13,
    O = 1 << 14,
    P = 1 << 15,
    Q = 1 << 16,
    R = 1 << 17,
    S = 1 << 18,
    T = 1 << 19,
    U = 1 << 20,
    V = 1 << 21,
    W = 1 << 22,
    X = 1 << 23,
    Y = 1 << 24,
    Z = 1 << 25,
}

/// <summary>What the actors of a squad do when they have nobody to fight.</summary>
public enum SquadState
{
    /// <summary>Stand where they are, looking around now and then.</summary>
    None,
    /// <summary>Asleep where they are. They see nothing, and only a sound or a touch wakes them, as in Halo.</summary>
    Sleeping,
    /// <summary>Stand where they are, on guard and facing forward.</summary>
    Alert,
    /// <summary>Walk the move positions in order, then start again from the first.</summary>
    MovingLoop,
    /// <summary>Walk the move positions in order, then back the way they came.</summary>
    MovingLoopBackAndForth,
    /// <summary>Walk to any move position but the one they are at.</summary>
    MovingLoopRandomly,
    /// <summary>Walk to any move position, which may be the one they are at.</summary>
    MovingRandomly,
    /// <summary>Pick one move position, and go back to it whenever they have left.</summary>
    MovingRepeatSamePosition,
    /// <summary>Pick one of the squad's guard positions, and stay there.</summary>
    Guarding,
    /// <summary>Move from one guard position to another.</summary>
    GuardingAtGuardPosition,
    /// <summary>Move from one search position to another, looking around at each.</summary>
    Searching,
    /// <summary>Run from one firing position to another, of any group the squad names.</summary>
    Fleeing,
}

/// <summary>How many of a squad are placed as the next rank up, where their rank has one. The names are Halo's.</summary>
public enum MajorUpgrade
{
    /// <summary>As many as the difficulty's usual share.</summary>
    Normal,
    /// <summary>The difficulty's smaller share.</summary>
    Few,
    /// <summary>The difficulty's larger share.</summary>
    Many,
    None,
    All,
}

[Flags]
public enum SquadFlags
{
    None = 0,
    /// <summary>They watch where they lost someone, but never go to look.</summary>
    NeverSearch = 1 << 0,
    /// <summary>Their delay starts counting as soon as they are placed, without waiting for a script.</summary>
    StartTimerImmediately = 1 << 1,
    /// <summary>They are held until a script releases them, however long the delay is.</summary>
    NoTimerDelayForever = 1 << 2,
    /// <summary>When they are released, they know where every player is.</summary>
    MagicSightAfterTimer = 1 << 3,
    /// <summary>Actors of an encounter that is following someone move into this squad when its firing positions are the ones near whoever they follow.</summary>
    AutomaticMigration = 1 << 4,
}

/// <summary>One fight in one place: the squads that take part in it.</summary>
public sealed class Encounter : TagStruct
{
    public Encounter()
    {
    }

    internal Encounter(string name, IEnumerable<Squad> squads)
    {
        Name = name;
        Squads = TagBlock<Squad>.Of(squads);
    }

    [TagField("What scripts call it.")]
    public string Name { get; private set; } = "";

    [TagField("Whose side everyone in it is on. 'None' leaves each on the side their biped comes with.")]
    public Team TeamIndex { get; private set; }

    [TagField("How it starts out.")]
    public EncounterFlags Flags { get; private set; }

    [TagField("Whether they go looking for an enemy they have lost.")]
    public SearchBehavior SearchBehavior { get; private set; }

    [TagField("The groups of actors that make it up.", MaxCount = GameState.MaxSquads)]
    public TagBlock<Squad> Squads { get; private set; } = TagBlock<Squad>.Empty;

    [TagField("Groups of squads that fall back or change what they do as the fight goes.", MaxCount = GameState.MaxPlatoons)]
    public TagBlock<Platoon> Platoons { get; private set; } = TagBlock<Platoon>.Empty;

    [TagField("Places to stand in a fight. Each squad says which groups of them it may use.", MaxCount = GameState.MaxFiringPositions)]
    public TagBlock<FiringPosition> FiringPositions { get; private set; } = TagBlock<FiringPosition>.Empty;

    [TagField("For flyers: the flight hint that is the way in to a group of firing positions. A group with none is reached by whichever hint is shortest.", MaxCount = 26)]
    public TagBlock<FlightEntry> FlightEntries { get; private set; } = TagBlock<FlightEntry>.Empty;

    /// <summary>The flight hint named as the way in to a group, and the point to leave it at, each -1 if none is named.</summary>
    public (int Hint, int Point) FindFlightEntry(PositionGroup group)
    {
        foreach (FlightEntry entry in FlightEntries)
        {
            if (entry.GroupIndex == group && entry.FlightHint >= 0)
            {
                return (entry.FlightHint, entry.Point);
            }
        }

        return (-1, -1);
    }
}

/// <summary>
/// Somewhere for an actor to stand: a place to go to, not a point on the way. One
/// that an enemy cannot see also serves as cover.
/// </summary>
public sealed class FiringPosition : TagStruct, IPlacement
{
    [TagField("Where to stand, on the ground.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("The group it is in.")]
    public PositionGroup GroupIndex { get; private set; }

    string IPlacement.Name => "";

    int IPlacement.Palette => -1;

    Vector3 IPlacement.Rotation => Vector3.Zero;
}

/// <summary>
/// Squads that change together. When one of its two conditions comes true, which
/// each can only do once, something happens to it or to another platoon.
/// </summary>
public sealed class Platoon : TagStruct
{
    [TagField("An optional name. Scripts then write the encounter's name, a slash, and this.")]
    public string Name { get; private set; } = "";

    [TagField("How it starts out, and how it maneuvers.")]
    public PlatoonFlags Flags { get; private set; }

    [TagField("When this comes true, a platoon's squads switch between the firing positions they attack from and the ones they defend from.")]
    public PlatoonCondition ChangeAttackingDefendingStateWhen { get; private set; }

    [TagField("The platoon that then switches, counting this encounter's platoons from 0. -1 for this one.", Min = -1, Max = GameState.MaxPlatoons - 1)]
    public int HappensTo { get; private set; } = -1;

    [TagField("When this comes true, the actors of a platoon's squads move into the squads those name to maneuver to.")]
    public PlatoonCondition ManeuverWhen { get; private set; }

    [TagField("The platoon that then maneuvers, counting from 0. -1 for this one.", Min = -1, Max = GameState.MaxPlatoons - 1)]
    public int ManeuverHappensTo { get; private set; } = -1;
}

/// <summary>Actors that are placed together and do the same thing.</summary>
public sealed class Squad : TagStruct
{
    public Squad()
    {
    }

    /// <summary>A squad of one.</summary>
    internal Squad(string name, int actorType, Vector3 position, float facing)
    {
        Name = name;
        ActorType = actorType;
        Count = 1;
        StartingLocations = TagBlock<StartingLocation>.Of([new StartingLocation(position, facing)]);
    }

    [TagField("An optional name. Scripts then write the encounter's name, a slash, and this.")]
    public string Name { get; private set; } = "";

    [TagField("Which entry in the actor palette they are.", IndexOf = nameof(ScenarioTag.ActorPalette))]
    public int ActorType { get; private set; } = -1;

    [TagField("How many to place. They take the starting locations in order, and share them if there are too few.", Min = 0, Max = GameState.MaxSquadSize)]
    public int Count { get; private set; }

    [TagField("How many to place on impossible, as in Halo. Hard places halfway between this and the count above. -1 for the same at every difficulty.", Min = -1, Max = GameState.MaxSquadSize)]
    public int InsaneCount { get; private set; } = -1;

    [TagField("How many of them are placed as the next rank up, if their rank names one. The share for each setting is in the globals, by difficulty.")]
    public MajorUpgrade MajorUpgrade { get; private set; }

    [TagField("What they do when they are placed.")]
    public SquadState InitialState { get; private set; }

    [TagField("What they do once they have lost track of every enemy.")]
    public SquadState ReturnState { get; private set; }

    [TagField("Things they never do, and how they are held back and moved on. The names are Halo's.")]
    public SquadFlags Flags { get; private set; }

    [TagField("How long they are held out of the fight once their timer starts: they neither see nor hear. 0 for not at all. A script starts the timer, unless a flag does.", Unit = "s", Min = 0, Max = 3600)]
    public float SquadDelayTime { get; private set; }

    [TagField("The platoon it is in, counting this encounter's platoons from 0. -1 for none.", Min = -1, Max = GameState.MaxPlatoons - 1)]
    public int Platoon { get; private set; } = -1;

    [TagField("The squad its actors move into when its platoon maneuvers, counting this encounter's squads from 0. -1 for none.", Min = -1, Max = GameState.MaxSquads - 1)]
    public int ManeuverToSquad { get; private set; } = -1;

    [TagField("While the encounter has respawning on, more are placed whenever fewer than this are alive. 0 for never.", Min = 0, Max = GameState.MaxSquadSize)]
    public int RespawnMinActors { get; private set; }

    [TagField("How many it is then brought back up to.", Min = 0, Max = GameState.MaxSquadSize)]
    public int RespawnMaxActors { get; private set; }

    [TagField("The most that are ever placed this way. 0 for no limit.", Min = 0, Max = 10_000)]
    public int RespawnTotal { get; private set; }

    [TagField("How long it waits before placing more.", Unit = "s", Min = 0, Max = 600)]
    public TagBounds RespawnDelay { get; private set; }

    [TagField("The groups of firing positions to fight from. With none, they fight from wherever they are.")]
    public PositionGroups Attacking { get; private set; }

    [TagField("The groups to look from for an enemy they have lost. With none, they go to where they last knew the enemy was.")]
    public PositionGroups AttackingSearch { get; private set; }

    [TagField("The groups to stand guard at, in the guarding states.")]
    public PositionGroups AttackingGuard { get; private set; }

    [TagField("The groups to fight from once a script has told them to defend.")]
    public PositionGroups Defending { get; private set; }

    [TagField("The groups to look from while defending.")]
    public PositionGroups DefendingSearch { get; private set; }

    [TagField("The groups to stand guard at while defending.")]
    public PositionGroups DefendingGuard { get; private set; }

    [TagField("Where each one appears.", MaxCount = GameState.MaxSquadSize)]
    public TagBlock<StartingLocation> StartingLocations { get; private set; } = TagBlock<StartingLocation>.Empty;

    [TagField("Places to walk between while their state is one of the moving ones.", MaxCount = 32)]
    public TagBlock<MovePosition> MovePositions { get; private set; } = TagBlock<MovePosition>.Empty;

    /// <summary>How many are placed at a difficulty. With nowhere to put them, that is nobody.</summary>
    public int FindSize(Difficulty difficulty)
    {
        int insane = InsaneCount < 0 ? Count : InsaneCount;
        int count = difficulty switch
        {
            Difficulty.Impossible => insane,

            // Halfway, and up to the next whole one.
            Difficulty.Hard => (Count + insane + 1) / 2,
            _ => Count,
        };
        return StartingLocations.Count == 0 ? 0 : Math.Clamp(count, 0, GameState.MaxSquadSize);
    }

    /// <summary>The most that are placed at any difficulty.</summary>
    public int FindMostSize() => Math.Max(FindSize(Difficulty.Normal), FindSize(Difficulty.Impossible));
}

/// <summary>What an actor has for grenades when a starting location says. Other kinds of grenade can join this list when there are any.</summary>
public enum StartingGrenades
{
    /// <summary>What its actor comes with.</summary>
    Default,

    /// <summary>None at all.</summary>
    None,
}

public sealed class StartingLocation : TagStruct, IPlacement
{
    public StartingLocation()
    {
    }

    internal StartingLocation(Vector3 position, float facing)
    {
        Position = position;
        Facing = facing;
    }

    [TagField("Where the middle of the actor starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Which way it faces.", Unit = "°", Min = -360, Max = 360)]
    public float Facing { get; private set; }

    [TagField("Makes this one a different actor from the rest of its squad. -1 for the same.", IndexOf = nameof(ScenarioTag.ActorPalette))]
    public int ActorType { get; private set; } = -1;

    [TagField("Gives whoever starts here this weapon instead of its own, as in Halo 2. -1 for its own.", IndexOf = nameof(ScenarioTag.WeaponPalette))]
    public int InitialWeapon { get; private set; } = -1;

    [TagField("What whoever starts here has for grenades, as in Halo 2.")]
    public StartingGrenades GrenadeType { get; private set; }

    string IPlacement.Name => "";

    int IPlacement.Palette => ActorType;

    Vector3 IPlacement.Rotation => new(Facing, 0, 0);
}

public sealed class MovePosition : TagStruct, IPlacement
{
    [TagField("Where to stand, on the ground.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Which way to face there.", Unit = "°", Min = -360, Max = 360)]
    public float Facing { get; private set; }

    [TagField("How likely it is to be picked, compared with the others. Only matters when picking at random.", Min = 0, Max = 100)]
    public float Weight { get; private set; } = 1;

    [TagField("How long to stay before moving on.", Unit = "s", Min = 0, Max = 600)]
    public TagBounds Time { get; private set; }

    string IPlacement.Name => "";

    int IPlacement.Palette => -1;

    Vector3 IPlacement.Rotation => new(Facing, 0, 0);
}

public sealed class WeaponPaletteEntry : TagStruct
{
    [TagField("The weapon this entry stands for.")]
    public TagReference<WeaponTag> Weapon { get; private set; }
}

public sealed class WeaponPlacement : TagStruct, IObjectPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.WeaponPalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    [TagField("When it is left out of the level.")]
    public NotPlaced NotPlaced { get; private set; }
}

/// <summary>
/// What someone did at the controls of a biped or a vehicle, tick by tick, as Halo's
/// recorded animations are. Played back on a unit, it works the unit's controls and
/// the simulation does the rest, so it holds no places along the way. It does keep
/// where it started and where it ended, which Halo's does not: the start so that a
/// script can put a unit there first, and the end so that Tool can say when a change
/// to a tag has made it end somewhere else.
/// </summary>
public sealed class Recording : TagStruct
{
    [TagField("What scripts call it.")]
    public string Name { get; private set; } = "";

    [TagField("The placed biped or vehicle it was recorded on. Empty for the player. It can be played on anything.", IsImported = true)]
    public string UnitName { get; private set; } = "";

    [TagField("True if that unit had no name, so that Tool cannot play the recording again to check where it ends.", IsImported = true)]
    public bool Unchecked { get; private set; }

    [TagField("Script lines that were run just before it was recorded, one to a line, as Halo's editor asks for. They are run again before it is played to check where it ends, and at no other time.")]
    public string Setup { get; private set; } = "";

    [TagField("Which layout of the controls it holds.", IsImported = true)]
    public int ControlVersion { get; private set; } = RecordingStream.ControlVersion;

    [TagField("How long it is.", Unit = "ticks", Min = 0, Max = RecordingStream.MaxTicks, IsImported = true)]
    public int Length { get; private set; }

    [TagField("Where the middle of the unit was when it began.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 StartPosition { get; private set; }

    [TagField("And which way it faced: yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 StartRotation { get; private set; }

    [TagField("Where it ends when it is played from its start in a level that has just begun.", Unit = "m", Min = -100_000, Max = 100_000, IsImported = true)]
    public Vector3 EndPosition { get; private set; }

    [TagField("And which way it faces then.", Unit = "°", Min = -360, Max = 360, IsImported = true)]
    public Vector3 EndRotation { get; private set; }

    [TagField("Where its controls begin in the level's recording data.", Min = 0, Max = int.MaxValue, IsImported = true)]
    public int DataOffset { get; private set; }

    [TagField("And how many bytes of it they are.", Min = 0, Max = int.MaxValue, IsImported = true)]
    public int DataLength { get; private set; }
}

/// <summary>
/// Names a flight hint as the way in to a group of firing positions, as Halo 2's areas
/// name a hint and a point on it. A flyer whose straight line to a position of the
/// group is blocked goes by this hint and no other.
/// </summary>
public sealed class FlightEntry : TagStruct
{
    [TagField("Which group of firing positions this is the way in to.")]
    public PositionGroup GroupIndex { get; private set; }

    [TagField("The flight hint to come in by.", IndexOf = nameof(ScenarioTag.FlightHints))]
    public int FlightHint { get; private set; } = -1;

    [TagField("Which of its points to leave it at, counted from 0. -1 for whichever is best.", Min = -1, Max = ScenarioTag.MaxFlightHintPoints - 1)]
    public int Point { get; private set; } = -1;
}

/// <summary>
/// A way for flyers through somewhere they cannot fly straight across: a doorway, a
/// shaft, round a corner. As in Halo 2 and 3 it is a list of points drawn by hand, and
/// nothing searches it. A flyer whose way is blocked flies to the nearest point of a
/// hint that it can reach, along the list, and off it at the point nearest where it is
/// going that has a clear line there.
/// </summary>
public sealed class FlightHint : TagStruct
{
    [TagField("An optional name, to tell them apart.")]
    public string Name { get; private set; } = "";

    [TagField("The points, in order. It is flown either way.", MaxCount = ScenarioTag.MaxFlightHintPoints)]
    public TagBlock<FlightPoint> Points { get; private set; } = TagBlock<FlightPoint>.Empty;
}

public sealed class FlightPoint : TagStruct
{
    [TagField("Where it is. A flyer's feet pass through here.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }
}

/// <summary>Tells characters that they can jump from one place to another.</summary>
public sealed class JumpHint : TagStruct
{
    [TagField("Where they jump from, on the ground.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Start { get; private set; }

    [TagField("Where they land, on the ground.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 End { get; private set; }

    [TagField("Only jump from start to end. Otherwise they also jump back, wherever they are able to.")]
    public bool IsOneWay { get; private set; }

    [TagField("On for a jump that Generate Jumps made, which it replaces when it is run again. Turn it off to keep one as it is.")]
    public bool IsGenerated { get; private set; }
}
