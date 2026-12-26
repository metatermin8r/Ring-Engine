using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Tags;

namespace Engine.Core.Simulation;

/// <param name="Source">The element of the scenario that describes it.</param>
/// <param name="Definition">What to create: an index into <see cref="Level.Definitions"/>.</param>
/// <param name="Actor">Who controls it: an index into <see cref="Level.Actors"/>, or -1 for nobody.</param>
/// <param name="Encounter">The encounter it is placed by: an index into <see cref="Level.Encounters"/>, or -1.</param>
/// <param name="Squad">Its squad: an index into the encounter's squads.</param>
/// <param name="Member">Which of its squad it is, counting from 0. Easier difficulties place only the first few.</param>
/// <param name="MajorDefinition">What to create if it is placed as the next rank up, or -1 if its rank has none.</param>
/// <param name="MajorActor">Who controls it then.</param>
public readonly record struct Placement(
    TagStruct Source, int Definition, string Name, Vector3 Position, Quaternion Rotation, int Actor = -1,
    int Encounter = -1, int Squad = 0, int Member = 0, int MajorDefinition = -1, int MajorActor = -1);

/// <param name="Members">The placements of its actors, in the order of their starting locations: as many as the hardest difficulty places.</param>
public sealed record SquadInfo(Squad Source, ImmutableArray<int> Members);

/// <summary>A trigger volume, ready to be tested.</summary>
/// <param name="Corner">The corner it is measured from.</param>
/// <param name="Unturn">Turns the world's directions into the box's own.</param>
/// <param name="Size">How far it reaches from the corner along each of its own directions.</param>
public readonly record struct VolumeInfo(Vector3 Corner, Quaternion Unturn, Vector3 Size)
{
    /// <summary>True for a point inside the box or on its surface.</summary>
    public bool Contains(Vector3 point)
    {
        Vector3 local = Vector3.Transform(point - Corner, Unturn);
        return local.X >= 0 && local.Y >= 0 && local.Z >= 0 && local.X <= Size.X && local.Y <= Size.Y && local.Z <= Size.Z;
    }
}

public sealed record EncounterInfo(Encounter Source, ImmutableArray<SquadInfo> Squads);

/// <summary>A conversation's participant, with what it names looked up.</summary>
/// <param name="Placement">The placed object that fills it: an index into <see cref="Level.Placements"/>, <see cref="Unnamed"/> if it names none, or <see cref="Missing"/> if nothing has that name.</param>
/// <param name="Encounter">The encounter its actor must be in: an index into <see cref="Level.Encounters"/>, <see cref="Any"/>, or <see cref="Missing"/>.</param>
/// <param name="Actor">The kind of actor it must be: an index into <see cref="Level.Actors"/>, <see cref="Any"/>, or <see cref="Missing"/> for a kind nobody in the level is.</param>
/// <param name="NewName">The free object name whoever fills it is given: an index into the scenario's object names, or -1.</param>
public readonly record struct ParticipantInfo(ConversationParticipant Source, int Placement, int Encounter, int Actor, int NewName)
{
    public const int Unnamed = -1;
    public const int Any = -1;
    public const int Missing = -2;
}

/// <param name="Index">Its place in the scenario's conversations.</param>
public sealed record ConversationInfo(int Index, Conversation Source, ImmutableArray<ParticipantInfo> Participants);

/// <summary>
/// A scenario tag made ready to run: names looked up, rotations worked out, the
/// script compiled. Like a tag it never changes, so a world can be reset from it
/// instantly. After editing tags, make a new one.
/// </summary>
public sealed class Level
{
    /// <summary>How far apart actors start when they share a starting location.</summary>
    public const float StepAside = 0.9f;

    private readonly Dictionary<TagSlot, int> _numbers = [];
    private readonly Dictionary<IPlacement, (int Placement, Vector3 Point)> _frames = new(ReferenceEqualityComparer.Instance);

    private Level(ScenarioTag scenario)
    {
        Scenario = scenario;
        Physics = scenario.Physics.Tag ?? new PhysicsSettingsTag();
        Globals = scenario.Globals.Tag ?? new GlobalsTag();
        Structure = scenario.Structure is { Slot.State: TagState.Loaded, Tag: StructureTag structure } ? structure.Grid : null;
        var definitions = new List<TagSlot>();
        var placements = new List<Placement>();
        var actors = new List<TagSlot>();
        PlaceAll(scenario.Scenery, [.. scenario.SceneryPalette.Select(entry => entry.Scenery.Slot)]);
        PlaceAll(scenario.Crates, [.. scenario.CratePalette.Select(entry => entry.Crate.Slot)]);
        PlaceAll(scenario.Bipeds, [.. scenario.BipedPalette.Select(entry => entry.Biped.Slot)]);
        PlaceAll(scenario.Weapons, [.. scenario.WeaponPalette.Select(entry => entry.Weapon.Slot)]);
        PlaceAll(scenario.Machines, [.. scenario.MachinePalette.Select(entry => entry.Machine.Slot)]);
        PlaceAll(scenario.Vehicles, [.. scenario.VehiclePalette.Select(entry => entry.Vehicle.Slot)]);
        Encounters = [.. scenario.Encounters.Select((encounter, number) => new EncounterInfo(
            encounter, [.. encounter.Squads.Select((squad, squadNumber) => PlaceSquad(squad, number, squadNumber))]))];
        Placements = [.. placements];
        Actors = [.. actors];

        // A kind of actor that another kind names as its leader, for conversations that ask for a sergeant.
        var leads = new bool[actors.Count];
        foreach (TagSlot follower in actors)
        {
            ActorTag? leader = (follower.Tag as ActorVariantTag)?.ActorDefinition.Tag?.LeaderType.Tag;
            for (int i = 0; leader is not null && i < actors.Count; i++)
            {
                leads[i] |= (actors[i].Tag as ActorVariantTag)?.ActorDefinition.Tag == leader;
            }
        }

        Leaders = [.. leads];
        FrameAll(scenario);
        Bottom = scenario.Scenery.Select(item => item.Position.Y).DefaultIfEmpty(0).Min() - 60;
        PlayerStarts = [.. scenario.PlayerStarts.Select(start => (start.Position, Angles.ToQuaternion(start.Rotation)))];
        Volumes = [.. scenario.TriggerVolumes.Select(volume => new VolumeInfo(
            volume.Position, Quaternion.Conjugate(Angles.ToQuaternion(volume.Rotation)), volume.Size))];
        Flags = [.. scenario.CutsceneFlags.Select(flag => (flag.Position, Angles.ToQuaternion(flag.Rotation)))];
        Navpoints = [new NavpointType().Color, .. Globals.Navpoints.Select(kind => kind.Color)];
        CameraPoints = [.. scenario.CameraPoints.Select(point => new CameraView(
            point.Position, Angles.ToQuaternion(point.Rotation),
            point.FieldOfView > 0 ? point.FieldOfView * (MathF.PI / 180) : CameraView.UsualFieldOfView))];
        ScriptSounds = [.. scenario.References.Select(reference => reference.Sound.Tag)];
        ScriptLoops = [.. scenario.References.Select(reference => reference.SoundLooping.Tag)];
        ScriptDamage = [.. scenario.References.Select(reference => reference.DamageEffect.Tag)];
        ScriptEffects = [.. scenario.References.Select(reference => reference.Effect.Tag is null ? null : reference.Effect.Slot)];
        Conversations = [.. scenario.AiConversations.Select((conversation, number) => new ConversationInfo(
            number, conversation, [.. conversation.Participants.Select(FindParticipant)]))];
        ScriptGraphs = [.. scenario.References.Select(reference => reference.AnimationGraph.Tag)];

        // A fall from a height is judged by how fast it ends, which follows from the level's gravity.
        HarmfulFallSpeed = new TagBounds(
            FindFallSpeed(Globals.HarmfulFallingDistance.Min), FindFallSpeed(Globals.HarmfulFallingDistance.Max));
        MaximumFallSpeed = FindFallSpeed(Globals.MaximumFallingDistance);

        // Things in the level can make other things: bipeds have weapons, which have projectiles, and so on.
        Define(scenario.Player.Slot);
        Define(Globals.MeleeHitEffect.Slot);
        foreach (GlobalsMaterial material in Globals.Materials)
        {
            Define(material.MeleeHitEffect.Slot);
        }

        Define(Globals.BreakableSurfaceEffect.Slot);
        foreach (TagSlot? named in ScriptEffects)
        {
            // What a script makes by name has to be something the level can make.
            Define(named);
        }

        Define(Globals.CollisionDamage.Tag?.Effect.Slot);
        for (int i = 0; i < definitions.Count; i++)
        {
            foreach (TagSlot made in definitions[i].Definition.Struct.FindReferences(definitions[i].Tag))
            {
                Define(made);
                if (made.Tag is MaterialEffectsTag)
                {
                    // A table of effects is not itself made, but what it names is: a biped's footsteps on each surface.
                    foreach (TagSlot effect in made.Definition.Struct.FindReferences(made.Tag))
                    {
                        Define(effect);
                    }
                }

                // A vehicle's or a crate's own rules for what it runs into are not something that can be made, but their effect is.
                Define((made.Tag as CollisionDamageTag)?.Effect.Slot);
            }
        }

        Definitions = [.. definitions];

        // Which clip each character answers a hit with is worked out here, once, and not while the level runs.
        foreach (TagSlot slot in definitions)
        {
            if (slot.Tag is BipedTag { AnimationGraph.Tag: AnimationGraphTag graph })
            {
                graph.FindDamage(AnimationGraphTag.Standing, DamageKind.SoftPing, DamageDirection.Front, DamageRegion.Gut);
            }
        }

        void PlaceAll(IReadOnlyList<IPlacement> items, TagSlot?[] palette)
        {
            foreach (IPlacement item in items)
            {
                // With nothing chosen yet, there is nothing to create.
                if (item.Palette < 0 || item.Palette >= palette.Length || palette[item.Palette] is not TagSlot slot)
                {
                    continue;
                }

                placements.Add(new Placement(
                    (TagStruct)item, Define(slot), item.Name, item.Position, Angles.ToQuaternion(item.Rotation)));
            }
        }

        SquadInfo PlaceSquad(Squad squad, int encounter, int number)
        {
            var members = new List<int>();
            for (int i = 0; i < squad.FindMostSize(); i++)
            {
                // What an actor puts in the level is its body. With nothing chosen yet, there is nothing to create.
                StartingLocation start = squad.StartingLocations[i % squad.StartingLocations.Count];
                if ((uint)start.InitialWeapon < (uint)scenario.WeaponPalette.Count)
                {
                    // A weapon given by a starting location may be one nobody else in the level has.
                    Define(scenario.WeaponPalette[start.InitialWeapon].Weapon.Slot);
                }

                int entry = start.ActorType >= 0 ? start.ActorType : squad.ActorType;
                if (entry >= 0 && entry < scenario.ActorPalette.Count && scenario.ActorPalette[entry].Actor.Slot is TagSlot slot
                    && ((ActorVariantTag)slot.Tag).Unit.Slot is TagSlot body)
                {
                    // Once every location has someone on it, they are used again, a step further to the side each time.
                    Quaternion facing = Angles.ToQuaternion(new Vector3(start.Facing, 0, 0));
                    Vector3 aside = Vector3.Transform(Vector3.UnitX, facing) * (StepAside * (i / squad.StartingLocations.Count));
                    // Its rank may name the next one up, which some of the squad may be placed as.
                    (int majorBody, int major) = ((ActorVariantTag)slot.Tag).MajorVariant.Slot is { State: TagState.Loaded, Tag: ActorVariantTag { Unit.Slot: TagSlot upgraded } } next
                        ? (Define(upgraded), FindActor(next))
                        : (-1, -1);
                    members.Add(placements.Count);
                    placements.Add(new Placement(
                        start, Define(body), "", start.Position + aside, facing, FindActor(slot), encounter, number, i, majorBody, major));
                }
            }

            return new SquadInfo(squad, [.. members]);
        }

        ParticipantInfo FindParticipant(ConversationParticipant participant)
        {
            int placed = participant.UseThisObject.Length == 0 ? ParticipantInfo.Unnamed
                : placements.FindIndex(placement => placement.Name == participant.UseThisObject);
            if (placed < 0 && FindFreeName(scenario, participant.UseThisObject) is >= 0 and int free)
            {
                // One of the names that are given out while the level runs: whoever has it then.
                placed = FirstFreeName + free;
            }

            int encounter = participant.EncounterName.Length == 0 ? ParticipantInfo.Any
                : scenario.Encounters.ToList().FindIndex(item => item.Name == participant.EncounterName);
            int actor = participant.ActorType < 0 ? ParticipantInfo.Any
                : participant.ActorType < scenario.ActorPalette.Count && scenario.ActorPalette[participant.ActorType].Actor.Slot is TagSlot slot
                    ? actors.IndexOf(slot)
                    : ParticipantInfo.Missing;
            return new ParticipantInfo(
                participant, placed < 0 && participant.UseThisObject.Length > 0 ? ParticipantInfo.Missing : placed,
                encounter < 0 && participant.EncounterName.Length > 0 ? ParticipantInfo.Missing : encounter,
                actor < 0 && participant.ActorType >= 0 ? ParticipantInfo.Missing : actor, FindFreeName(scenario, participant.SetNewName));
        }

        int FindActor(TagSlot slot)
        {
            if (!actors.Contains(slot))
            {
                actors.Add(slot);

                // What it carries may be different from what its body comes with.
                var variant = (ActorVariantTag)slot.Tag;
                Define(variant.Weapon.Slot);
                Define(variant.GrenadeType.Slot);
            }

            return actors.IndexOf(slot);
        }

        int Define(TagSlot? slot)
        {
            if (slot is null || ObjectTypes.Of(slot.Tag) == ObjectType.None)
            {
                return -1;
            }

            if (!_numbers.TryGetValue(slot, out int number))
            {
                number = definitions.Count;
                _numbers.Add(slot, number);
                definitions.Add(slot);
            }

            return number;
        }
    }

    public ScenarioTag Scenario { get; }

    public PhysicsSettingsTag Physics { get; }

    /// <summary>Values for the whole game. A scenario that names none gets one that changes nothing.</summary>
    public GlobalsTag Globals { get; }

    /// <summary>The level's walls and floors, ready for lines to be tested against. Null if it has none.</summary>
    public Engine.Core.Objects.StructureGrid? Structure { get; }

    /// <summary>How actors think if their variant does not say.</summary>
    internal ActorTag DefaultActor { get; } = new();

    /// <summary>Anything that falls past this height has left the level and is removed. Well below the lowest scenery.</summary>
    public float Bottom { get; }

    /// <summary>Where the player can start, and which way they face.</summary>
    public ImmutableArray<(Vector3 Position, Quaternion Rotation)> PlayerStarts { get; }

    /// <summary>The level's trigger volumes, in the scenario's order.</summary>
    public ImmutableArray<VolumeInfo> Volumes { get; }

    /// <summary>The level's cutscene flags, in the scenario's order.</summary>
    public ImmutableArray<(Vector3 Position, Quaternion Rotation)> Flags { get; }

    /// <summary>The level's camera points, in the scenario's order: where each is, which way it looks and how much it sees.</summary>
    public ImmutableArray<CameraView> CameraPoints { get; }

    /// <summary>How fast a landing must be to start to hurt, and to hurt as much as it can, in meters a second. 0 and 0 for never.</summary>
    public TagBounds HarmfulFallSpeed { get; }

    /// <summary>Falling faster than this hurts every tick, in meters a second. 0 for never.</summary>
    public float MaximumFallSpeed { get; }

    private float FindFallSpeed(float height) => MathF.Sqrt(2 * Physics.Gravity * Math.Max(height, 0));

    /// <summary>The sounds the script names, in the scenario's order. Null for one whose tag could not be read.</summary>
    public ImmutableArray<SoundTag?> ScriptSounds { get; }

    /// <summary>The looping sounds the script names, in the same order as <see cref="ScriptSounds"/>. Null where the scenario names something else.</summary>
    public ImmutableArray<SoundLoopingTag?> ScriptLoops { get; }

    /// <summary>The damage effects the script names, in the same order as <see cref="ScriptSounds"/>. Null where the scenario names something else.</summary>
    public ImmutableArray<DamageEffectTag?> ScriptDamage { get; }

    /// <summary>The effects the script names, in the same order as <see cref="ScriptSounds"/>. Null where the scenario names something else.</summary>
    public ImmutableArray<TagSlot?> ScriptEffects { get; }

    /// <summary>The level's conversations, in the scenario's order, with what their participants name looked up.</summary>
    public ImmutableArray<ConversationInfo> Conversations { get; }

    /// <summary>The animation graphs the script names, in the same order as <see cref="ScriptSounds"/>. Null where the scenario names a sound, or a tag that could not be read.</summary>
    public ImmutableArray<AnimationGraphTag?> ScriptGraphs { get; }

    /// <summary>The color of each kind of navpoint: the one called default, then those in the level's globals.</summary>
    public ImmutableArray<TagColor> Navpoints { get; }

    /// <summary>Every tag that objects in this level can be made from.</summary>
    public ImmutableArray<TagSlot> Definitions { get; }

    /// <summary>The actor variants placed in this level.</summary>
    public ImmutableArray<TagSlot> Actors { get; }

    /// <summary>For each of <see cref="Actors"/>: true if some kind of actor in the level names its kind as its leader.</summary>
    public ImmutableArray<bool> Leaders { get; }

    public ImmutableArray<EncounterInfo> Encounters { get; }

    /// <summary>Everything placed in the level, in the order it is created.</summary>
    public ImmutableArray<Placement> Placements { get; }

    /// <summary>
    /// The number scripts use for the first of the scenario's free object names. The rest follow. Far above
    /// any placement's number, so that adding a placement does not change them.
    /// </summary>
    public const int FirstFreeName = 1 << 20;

    /// <summary>Which of a scenario's free object names this is, or -1.</summary>
    internal static int FindFreeName(ScenarioTag scenario, string name)
    {
        for (int i = 0; i < scenario.ObjectNames.Count && name.Length > 0; i++)
        {
            if (scenario.ObjectNames[i].Name == name)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// The lift that a firing position or a move position was placed on, or the vehicle
    /// that carries people that it was placed in, as one of <see cref="Placements"/>,
    /// and where on it, in that object's own space. Nobody marks these: as in Halo 2,
    /// one placed on a lift takes the lift as its frame. False for one that is on the
    /// ground, which is nearly all of them.
    /// </summary>
    public bool TryFindFrame(IPlacement position, out int placement, out Vector3 point)
    {
        (placement, point) = (-1, default);
        if (_frames.Count == 0 || !_frames.TryGetValue(position, out (int Placement, Vector3 Point) found))
        {
            return false;
        }

        (placement, point) = found;
        return true;
    }

    /// <summary>Notes which firing positions and move positions sit on a lift where it is placed.</summary>
    private void FrameAll(ScenarioTag scenario)
    {
        foreach ((int machine, MachinePlacement placed, DeviceMachineTag tag) in Navigation.NavmeshSource.FindLifts(scenario))
        {
            int placement = FindMachinePlacement(machine);
            Quaternion undo = Quaternion.Conjugate(Angles.ToQuaternion(placed.Rotation));
            foreach (Encounter encounter in scenario.Encounters)
            {
                foreach (IPlacement position in encounter.FiringPositions.Concat<IPlacement>(encounter.Squads.SelectMany(squad => squad.MovePositions)))
                {
                    Vector3 local = Vector3.Transform(position.Position - placed.Position, undo);
                    if (placement >= 0 && Frames.IsOn(local, tag.Size))
                    {
                        _frames.TryAdd(position, (placement, local));
                    }
                }
            }

            // One that is a deck is fought from as the floor of a vehicle is.
            HasShips |= placement >= 0 && Frames.IsDeck(tag);
        }

        // And those inside a vehicle that carries what is in it, where that is placed.
        for (int i = 0; i < Placements.Length; i++)
        {
            if (Placements[i].Source is not VehiclePlacement placed
                || scenario.VehiclePalette[placed.Palette].Vehicle.Tag is not { } tag || (tag.Flags & VehicleFlags.EarlyMover) == 0)
            {
                continue;
            }

            HasShips = true;
            Quaternion undo = Quaternion.Conjugate(Placements[i].Rotation);
            foreach (Encounter encounter in scenario.Encounters)
            {
                foreach (IPlacement position in encounter.FiringPositions.Concat<IPlacement>(encounter.Squads.SelectMany(squad => squad.MovePositions)))
                {
                    Vector3 local = Vector3.Transform(position.Position - Placements[i].Position, undo);
                    if (Frames.IsOn(local, tag))
                    {
                        _frames.TryAdd(position, (i, local));
                    }
                }
            }
        }
    }

    /// <summary>True if the level places a vehicle that carries whoever stands in it, or a machine with a deck to fight from. Most do not, which saves looking.</summary>
    public bool HasShips { get; private set; }

    /// <summary>
    /// Which of <see cref="Placements"/> is the vehicle that a firing position or a move
    /// position rides in, or -1 for one that is on the ground or on a lift.
    /// </summary>
    public int FindShip(IPlacement position) =>
        TryFindFrame(position, out int placement, out _)
        && (Placements[placement].Source is VehiclePlacement
            || (Placements[placement].Source is MachinePlacement && Definitions[Placements[placement].Definition].Tag is DeviceMachineTag machine && Frames.IsDeck(machine)))
            ? placement
            : -1;

    /// <summary>Which of <see cref="Placements"/> one of the scenario's machines is, by its place in the scenario's list. -1 if it is not placed.</summary>
    public int FindMachinePlacement(int machine)
    {
        if ((uint)machine >= (uint)Scenario.Machines.Count)
        {
            return -1;
        }

        for (int i = 0; i < Placements.Length; i++)
        {
            if (ReferenceEquals(Placements[i].Source, Scenario.Machines[machine]))
            {
                return i;
            }
        }

        return -1;
    }

    public ScriptProgram Program { get; private init; } = null!;

    /// <summary>Marks a number that scripts use as standing for a platoon, not a squad.</summary>
    internal const int PlatoonBit = 0x8000;

    /// <summary>Where a squad's state is kept in <see cref="GameState.Squads"/>.</summary>
    internal static int FindSquadNumber(int encounter, int squad) => encounter * GameState.MaxSquads + squad;

    /// <summary>
    /// What scripts can call each encounter, squad and platoon, and the number that
    /// stands for it: the encounter's in the high half, and in the low half the
    /// squad's plus 1, or the platoon's plus 1 with <see cref="PlatoonBit"/> set. A
    /// low half of 0 means every squad.
    /// </summary>
    internal static Dictionary<string, int> FindAiNames(ScenarioTag scenario)
    {
        var names = new Dictionary<string, int>();
        for (int i = 0; i < scenario.Encounters.Count; i++)
        {
            Encounter encounter = scenario.Encounters[i];
            if (encounter.Name.Length == 0 || !names.TryAdd(encounter.Name, i << 16))
            {
                continue;
            }

            for (int j = 0; j < encounter.Squads.Count; j++)
            {
                if (encounter.Squads[j].Name.Length > 0)
                {
                    names.TryAdd($"{encounter.Name}/{encounter.Squads[j].Name}", i << 16 | (j + 1));
                }
            }

            for (int j = 0; j < encounter.Platoons.Count; j++)
            {
                if (encounter.Platoons[j].Name.Length > 0)
                {
                    names.TryAdd($"{encounter.Name}/{encounter.Platoons[j].Name}", i << 16 | PlatoonBit | (j + 1));
                }
            }
        }

        return names;
    }

    /// <summary>The number of a tag in <see cref="Definitions"/>.</summary>
    internal int FindDefinition(TagSlot slot) => _numbers[slot];

    /// <summary>True if the level can make one of these.</summary>
    internal bool HasDefinition(TagSlot slot) => _numbers.ContainsKey(slot);

    private string ScriptText { get; init; } = "";

    /// <summary>Mistakes in the level's script. If there are any, the level runs without a script.</summary>
    public ImmutableArray<ScriptError> ScriptErrors { get; private init; } = [];

    /// <summary>Identifies everything in the level that can affect the simulation, so saves only load into the same level.</summary>
    public ulong Fingerprint { get; private init; }

    /// <param name="scenario">A scenario tag, which may hold unsaved edits.</param>
    /// <summary>
    /// Every damage response the level can show, in the order the scenario's tags
    /// lead to them. The state block notes the last one by its place here.
    /// </summary>
    public ImmutableArray<DamageResponseTag> DamageResponses { get; private init; } = [];

    /// <summary>The place of a damage response in <see cref="DamageResponses"/>, or -1.</summary>
    internal int FindDamageResponse(DamageResponseTag? response) => response is null ? -1 : DamageResponses.IndexOf(response);

    private static ImmutableArray<DamageResponseTag> FindDamageResponses(TagSlot scenario)
    {
        // Every tag the scenario leads to is looked at once, in the order of its fields.
        var found = new List<DamageResponseTag>();
        var seen = new HashSet<TagSlot> { scenario };
        var left = new Queue<TagSlot>([scenario]);
        while (left.TryDequeue(out TagSlot? slot))
        {
            if (slot.State != TagState.Loaded)
            {
                continue;
            }

            if (slot.Tag is DamageResponseTag response)
            {
                found.Add(response);
            }

            foreach (TagSlot next in slot.Definition.Struct.FindReferences(slot.Tag))
            {
                if (seen.Add(next))
                {
                    left.Enqueue(next);
                }
            }
        }

        return [.. found];
    }

    public static Level Load(TagSlot scenario)
    {
        if (scenario.Tag is not ScenarioTag tag)
        {
            throw new ArgumentException($"{scenario.Path} is not a scenario.", nameof(scenario));
        }

        ScriptCompileResult script = CompileScript(tag);
        return new Level(tag)
        {
            Program = script.Program ?? Compile("", tag).Program!,
            ScriptText = tag.Script,
            ScriptErrors = script.Errors,
            DamageResponses = FindDamageResponses(scenario),
            Fingerprint = FindFingerprint(scenario),
        };
    }

    /// <summary>Makes an empty level that only runs a script.</summary>
    public static Level FromScript(ScriptProgram program) =>
        new(new ScenarioTag()) { Program = program, Fingerprint = program.Fingerprint };

    /// <summary>
    /// Works out which placement in an edited level each of this one's became, or
    /// -1 if it was removed. An edit leaves every element it did not touch as the
    /// very same instance, so those are certain. What is left over must be what
    /// changed, and is matched up in order.
    /// </summary>
    internal int[] Match(Level next)
    {
        var map = new int[Placements.Length];
        Array.Fill(map, -1);
        var added = new List<int>();
        var unclaimed = new Dictionary<TagStruct, Queue<int>>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < Placements.Length; i++)
        {
            if (!unclaimed.TryGetValue(Placements[i].Source, out Queue<int>? queue))
            {
                unclaimed.Add(Placements[i].Source, queue = []);
            }

            queue.Enqueue(i);
        }

        for (int i = 0; i < next.Placements.Length; i++)
        {
            if (unclaimed.TryGetValue(next.Placements[i].Source, out Queue<int>? queue) && queue.TryDequeue(out int old))
            {
                map[old] = i;
            }
            else
            {
                added.Add(i);
            }
        }

        // Scenery can only have become scenery, and crates crates.
        foreach (Type type in added.Select(i => next.Placements[i].Source.GetType()).Distinct().ToList())
        {
            List<int> gone = [.. Enumerable.Range(0, map.Length).Where(i => map[i] < 0 && Placements[i].Source.GetType() == type)];
            List<int> here = [.. added.Where(i => next.Placements[i].Source.GetType() == type)];
            if (gone.Count == here.Count)
            {
                for (int i = 0; i < gone.Count; i++)
                {
                    map[gone[i]] = here[i];
                }
            }
        }

        return map;
    }

    /// <summary>
    /// True if an edited level's script can carry on from where this one's is. Even
    /// with the same text, an edit can break or mend it by removing or adding an object.
    /// </summary>
    internal bool HasSameScript(Level next) =>
        ScriptText == next.ScriptText && ScriptErrors.IsEmpty == next.ScriptErrors.IsEmpty
        && AreSame(Program.AiNames, next.Program.AiNames) && AreSame(Program.VolumeNames, next.Program.VolumeNames)
        && AreSame(Program.FlagNames, next.Program.FlagNames) && AreSame(Program.MessageNames, next.Program.MessageNames)
        && AreSame(Program.NavpointNames, next.Program.NavpointNames) && AreSame(Program.SoundNames, next.Program.SoundNames)
        && AreSame(Program.CameraNames, next.Program.CameraNames) && AreSame(Program.TitleNames, next.Program.TitleNames)
        && AreSame(Program.GraphNames, next.Program.GraphNames)
        && AreSame(Program.ConversationNames, next.Program.ConversationNames)
        && AreSame(Program.DeviceGroupNames, next.Program.DeviceGroupNames)
        && AreSame(Program.LoopingNames, next.Program.LoopingNames)
        && AreSame(Program.DamageNames, next.Program.DamageNames)
        && AreSame(Program.EffectNames, next.Program.EffectNames)
        && Extends(Program.RecordingNames, next.Program.RecordingNames);

    /// <summary>True if every name still stands for what it did, whatever has been added. A new recording changes nothing for a script that is running.</summary>
    private static bool Extends(ImmutableDictionary<string, int> names, ImmutableDictionary<string, int> others) =>
        names.All(name => others.TryGetValue(name.Key, out int number) && number == name.Value);

    private static bool AreSame(ImmutableDictionary<string, int> names, ImmutableDictionary<string, int> others) =>
        names.Count == others.Count
        && names.All(name => others.TryGetValue(name.Key, out int number) && number == name.Value);

    /// <summary>Compiles the script stored in a scenario.</summary>
    internal static ScriptCompileResult CompileScript(ScenarioTag scenario) => Compile(scenario.Script, scenario);

    /// <summary>Compiles a script against the object names in a scenario.</summary>
    /// <param name="collectsReferences">
    /// True to let the script name any sound or animation graph, whether or not the
    /// scenario refers to it yet. The program's names for them then say which it wants.
    /// </param>
    internal static ScriptCompileResult Compile(string source, ScenarioTag scenario, bool collectsReferences = false)
    {
        var names = new Dictionary<string, int>();
        ImmutableArray<Placement> placements = new Level(scenario).Placements;
        for (int i = 0; i < placements.Length; i++)
        {
            if (placements[i].Name.Length > 0)
            {
                names.TryAdd(placements[i].Name, i);
            }
        }

        for (int i = 0; i < scenario.ObjectNames.Count; i++)
        {
            names.TryAdd(scenario.ObjectNames[i].Name, FirstFreeName + i);
        }

        return ScriptCompiler.Compile(
            source, ScriptVerbs.Engine, names, FindAiNames(scenario), Number(scenario.TriggerVolumes.Select(volume => volume.Name)),
            Number(scenario.CutsceneFlags.Select(flag => flag.Name)), Number(scenario.HudMessages.Select(line => line.Name)),
            Number((scenario.Globals.Tag ?? new GlobalsTag()).Navpoints.Select(kind => kind.Name).Prepend(NavpointType.Default)),
            collectsReferences ? null : Number(scenario.References.Select(reference => reference.SoundName)), collectsReferences,
            Number(scenario.CameraPoints.Select(point => point.Name)), Number(scenario.CutsceneTitles.Select(title => title.Name)),
            collectsReferences ? null : Number(scenario.References.Select(reference => reference.GraphName)),
            Number(scenario.AiConversations.Select(conversation => conversation.Name)),
            Number(scenario.DeviceGroups.Select(group => group.Name)),
            collectsReferences ? null : Number(scenario.References.Select(reference => reference.LoopingName)),
            Number(scenario.Recordings.Select(recording => recording.Name)),
            collectsReferences ? null : Number(scenario.References.Select(reference => reference.DamageName)),
            collectsReferences ? null : Number(scenario.References.Select(reference => reference.EffectName)));
    }

    /// <summary>Each name with its place in its block. Of two with one name, the first is the one scripts get.</summary>
    private static Dictionary<string, int> Number(IEnumerable<string> names)
    {
        var numbers = new Dictionary<string, int>();
        int i = 0;
        foreach (string name in names)
        {
            if (name.Length > 0)
            {
                numbers.TryAdd(name, i);
            }

            i++;
        }

        return numbers;
    }

    /// <summary>Combines the contents of every tag the simulation can read. What things look like is left out.</summary>
    private static ulong FindFingerprint(TagSlot scenario)
    {
        var found = new SortedDictionary<string, TagSlot>(StringComparer.Ordinal);
        Visit(scenario);
        ulong total = 0;
        foreach (TagSlot slot in found.Values)
        {
            total = StateHash.Combine(total, StateHash.Compute(TagSerializer.Write(slot.Definition, slot.Tag)));
        }

        return total;

        void Visit(TagSlot slot)
        {
            if (!slot.Definition.IsArt && found.TryAdd(slot.Path, slot))
            {
                foreach (TagSlot target in slot.Definition.Struct.FindReferences(slot.Tag))
                {
                    Visit(target);
                }
            }
        }
    }
}
