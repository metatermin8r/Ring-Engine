using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Engine.Core.Actors;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Physics;
using Engine.Core.Scripting;
using Engine.Core.Tags;

namespace Engine.Core.Simulation;

/// <summary>
/// The state block: everything that changes while a level runs (Law 2). It is
/// allocated once, at a fixed size, and can be cleared, saved, restored or
/// checksummed in one call.
/// </summary>
public sealed class GameState
{
    /// <summary>The most objects that can exist at once, scenery included.</summary>
    public const int MaxObjects = 2048;

    public const int MaxBipeds = 64;

    /// <summary>The most encounters in a level, squads in an encounter, and actors placed by one squad.</summary>
    public const int MaxEncounters = 64;
    public const int MaxSquads = 32;
    public const int MaxSquadSize = 32;
    public const int MaxPlatoons = 32;

    /// <summary>The most firing positions in one encounter.</summary>
    public const int MaxFiringPositions = 256;

    public const int MaxWeapons = 256;

    /// <summary>The most doors and other machines in a level.</summary>
    public const int MaxDevices = 32;

    /// <summary>The most vehicles in a level, seats in one, and mass points it rests on.</summary>
    public const int MaxVehicles = 16;
    public const int MaxSeats = 16;
    public const int MaxMassPoints = 16;

    /// <summary>The most markers that can point the player to places at once.</summary>
    public const int MaxNavpoints = 16;

    /// <summary>The most pieces of a level that can break, as in Halo. Any more are solid for good.</summary>
    public const int MaxBreakableSurfaces = 256;

    /// <summary>The most sounds started by scripts that can be playing at once.</summary>
    public const int MaxScriptSounds = 16;

    /// <summary>How many looping sounds scripts can have going at once.</summary>
    public const int MaxLoopingSounds = 8;

    /// <summary>The most recordings that can be playing at once. Halo's table holds 64.</summary>
    public const int MaxPlaybacks = 16;

    /// <summary>The most cutscene titles that can be on the screen at once.</summary>
    public const int MaxTitles = 4;

    /// <summary>The most agreements between sides at once, as in Halo.</summary>
    public const int MaxAllegiances = 8;

    /// <summary>The most conversations in a level, and participants in one, as in Halo.</summary>
    public const int MaxConversations = 128;

    /// <summary>How many device groups a level can have.</summary>
    public const int MaxDeviceGroups = 64;
    public const int MaxConversationParticipants = 8;
    internal const int MaxProjectiles = 256;
    internal const int MaxEffects = 256;

    /// <summary>The most marks on surfaces at once, as in Halo. When they are all taken, a new one takes the place of the oldest.</summary>
    public const int MaxDecals = 2048;

    /// <summary>The most noises that can be heard in one tick.</summary>
    private const int MaxNoises = 64;

    /// <summary>The most lines that can be said in one tick.</summary>
    private const int MaxSpeech = 16;

    /// <summary>Raise this whenever the layout or the order of updates changes, so old saves are refused.</summary>
    private const int CurrentVersion = 60;

    private readonly StateArray<Identity> _identity = new(1);
    private readonly StateArray<Header> _header = new(1);
    private readonly StateArray<PlayerData> _player = new(1);
    private readonly StateArray<SaveRequest> _saveRequest = new(1);
    private readonly StateArray<SaveData> _saves = new(1);
    private readonly StateArray<HudData> _hud = new(1);
    private readonly StateArray<CinematicData> _cinematic = new(1);
    private readonly ImmutableArray<IStateSection> _sections;
    private readonly int _contentSize;

    internal GameState(PhysicsSystem physics)
    {
        // Physics comes last, because restoring it needs every object to be back already.
        _sections =
        [
            _identity, _header, _player, _saveRequest, _saves, _hud, Navpoints, BrokenSurfaces, FreeNames, ScriptSounds, LoopingSounds, Playbacks, _cinematic, Titles,
            .. Objects.Sections, CrateDamage, .. Bipeds.Sections, Walks, Actors, Encounters, Squads, Platoons, Allegiances, Conversations, DeviceGroups, Noises, Speech, .. Weapons.Sections, .. Projectiles.Sections, .. Effects.Sections, Decals,
            .. Devices.Sections, MachineDamage, .. Vehicles.Sections,
            .. Scripts.Sections,
            physics,
        ];
        _contentSize = _sections.Sum(section => section.SizeInBytes);
    }

    /// <summary>Size of a snapshot. Always the same, whatever is happening in the level.</summary>
    public int SizeInBytes => _contentSize + sizeof(ulong);

    /// <summary>How many ticks have run.</summary>
    public int Tick
    {
        get => _header.Items[0].Tick;
        internal set => _header.Items[0].Tick = value;
    }

    /// <summary>How hard the level is. The same from its start to its end.</summary>
    public Difficulty Difficulty => (Difficulty)_header.Items[0].Difficulty;

    /// <summary>What a script has asked for the next time the level starts. Until one asks, the same as now.</summary>
    internal ref int WantedDifficulty => ref _header.Items[0].WantedDifficulty;

    /// <summary>The seed the level was started with.</summary>
    public ulong Seed => _header.Items[0].Seed;

    internal ref SimulationRandom Random => ref _header.Items[0].Random;

    internal ref PlayerData Player => ref _player.Items[0];

    /// <summary>A save or a revert that has been asked for.</summary>
    internal ref SaveRequest SaveRequest => ref _saveRequest.Items[0];

    /// <summary>What is known about the checkpoints. Going back to one leaves this alone: see <see cref="SaveSystem"/>.</summary>
    internal ref SaveData Saves => ref _saves.Items[0];

    /// <summary>The part of the display that scripts control.</summary>
    internal ref HudData Hud => ref _hud.Items[0];

    /// <summary>What scripts have asked of the camera and the screen for a cutscene.</summary>
    internal ref CinematicData Cinematic => ref _cinematic.Items[0];

    /// <summary>Titles that scripts have put on the screen.</summary>
    internal StateArray<TitleData> Titles { get; } = new(MaxTitles);

    /// <summary>Markers that point the player to places.</summary>
    internal StateArray<NavpointData> Navpoints { get; } = new(MaxNavpoints);

    /// <summary>One bit for each breakable piece of the level: set once it has broken.</summary>
    internal StateArray<int> BrokenSurfaces { get; } = new(MaxBreakableSurfaces / 32);

    /// <summary>The most names a level can give out while it runs.</summary>
    public const int MaxFreeNames = 32;

    /// <summary>Who has each of the level's free object names now, or none.</summary>
    internal StateArray<DatumHandle> FreeNames { get; } = new(MaxFreeNames);

    /// <summary>Sounds that scripts have started.</summary>
    internal StateArray<ScriptSoundData> ScriptSounds { get; } = new(MaxScriptSounds);

    /// <summary>The looping sounds scripts have asked for and not yet stopped.</summary>
    internal StateArray<LoopingSoundData> LoopingSounds { get; } = new(MaxLoopingSounds);

    /// <summary>The recordings being played back, each on one unit.</summary>
    internal StateArray<PlaybackData> Playbacks { get; } = new(MaxPlaybacks);

    internal DatumPool<ObjectData> Objects { get; } = new(MaxObjects);

    internal DatumPool<BipedData> Bipeds { get; } = new(MaxBipeds);

    /// <summary>Where each biped is going. The same slots as <see cref="Bipeds"/>.</summary>
    internal StateArray<WalkData> Walks { get; } = new(MaxBipeds);

    /// <summary>How much damage each crate has taken, by its place among the objects. Only a crate that can be destroyed takes any.</summary>
    internal StateArray<float> CrateDamage { get; } = new(MaxObjects);

    /// <summary>How much damage each of a machine's extra solid boxes has taken: a row of them for each machine, by its place among the machines.</summary>
    internal StateArray<float> MachineDamage { get; } = new(MaxDevices * Tags.DeviceMachineTag.MaxCollisionBoxes);

    /// <summary>The mind of each biped that has one. The same slots as <see cref="Bipeds"/>.</summary>
    internal StateArray<ActorData> Actors { get; } = new(MaxBipeds);

    /// <summary>How each encounter is doing. The same order as <see cref="Level.Encounters"/>.</summary>
    internal StateArray<EncounterData> Encounters { get; } = new(MaxEncounters);

    /// <summary>How each squad is doing. Squads are numbered through the whole level: see <see cref="Level.FindSquadNumber"/>.</summary>
    internal StateArray<SquadData> Squads { get; } = new(MaxEncounters * MaxSquads);

    /// <summary>How each platoon is doing. Numbered like squads.</summary>
    internal StateArray<PlatoonData> Platoons { get; } = new(MaxEncounters * MaxPlatoons);

    /// <summary>Which sides have agreed not to fight.</summary>
    internal StateArray<AllegianceData> Allegiances { get; } = new(MaxAllegiances);

    /// <summary>How each conversation is going. The same order as the scenario's.</summary>
    internal StateArray<ConversationData> Conversations { get; } = new(MaxConversations);

    /// <summary>What each of the level's device groups is at, in the order the level lists them.</summary>
    internal StateArray<Objects.DeviceGroupData> DeviceGroups { get; } = new(MaxDeviceGroups);

    /// <summary>What there is to hear this tick.</summary>
    internal StateArray<Noise> Noises { get; } = new(MaxNoises);

    internal ref int NoiseCount => ref _header.Items[0].NoiseCount;

    /// <summary>What was said during the last tick, for a front-end to play.</summary>
    internal StateArray<SpeechData> Speech { get; } = new(MaxSpeech);

    internal ref int SpeechCount => ref _header.Items[0].SpeechCount;

    /// <summary>1 while a script has told everyone to keep quiet.</summary>
    internal ref int IsSpeechOff => ref _header.Items[0].IsSpeechOff;

    /// <summary>1 while a script has told every actor not to throw grenades.</summary>
    internal ref int AreGrenadesOff => ref _header.Items[0].AreGrenadesOff;

    internal DatumPool<WeaponData> Weapons { get; } = new(MaxWeapons);

    internal DatumPool<ProjectileData> Projectiles { get; } = new(MaxProjectiles);

    internal DatumPool<EffectData> Effects { get; } = new(MaxEffects);

    /// <summary>Marks left on surfaces. Not objects: nothing in the game can find one or is changed by one.</summary>
    internal StateArray<DecalData> Decals { get; } = new(MaxDecals);

    internal DatumPool<DeviceData> Devices { get; } = new(MaxDevices);

    internal DatumPool<VehicleData> Vehicles { get; } = new(MaxVehicles);

    internal ScriptState Scripts { get; } = new();

    internal void Clear(ulong fingerprint, ulong seed, Difficulty difficulty)
    {
        foreach (IStateSection section in _sections)
        {
            section.Clear();
        }

        _identity.Items[0] = new Identity { Fingerprint = fingerprint, Version = CurrentVersion };
        _header.Items[0] = new Header
        {
            Random = new SimulationRandom(seed),
            Seed = seed,
            Difficulty = (int)difficulty,
            WantedDifficulty = (int)difficulty,
            Spare = 0,
        };
    }

    /// <summary>Makes the state belong to an edited version of its level. Earlier saves no longer load.</summary>
    internal void Adopt(ulong fingerprint) => _identity.Items[0].Fingerprint = fingerprint;

    /// <summary>Writes the whole state, followed by its checksum.</summary>
    internal void Serialize(Span<byte> destination)
    {
        if (destination.Length != SizeInBytes)
        {
            throw new ArgumentException($"The buffer must be exactly {SizeInBytes} bytes.", nameof(destination));
        }

        Span<byte> rest = destination;
        foreach (IStateSection section in _sections)
        {
            section.Write(rest);
            rest = rest[section.SizeInBytes..];
        }

        MemoryMarshal.Write(rest, StateHash.Compute(destination[.._contentSize]));
    }

    /// <summary>
    /// Replaces the whole state. Returns false, changing nothing, if the data is
    /// damaged or came from a different level.
    /// </summary>
    internal bool TryDeserialize(ReadOnlySpan<byte> source, ulong fingerprint)
    {
        if (source.Length != SizeInBytes
            || MemoryMarshal.Read<ulong>(source[_contentSize..]) != StateHash.Compute(source[.._contentSize]))
        {
            return false;
        }

        Identity identity = MemoryMarshal.Read<Identity>(source);
        if (identity.Version != CurrentVersion || identity.Fingerprint != fingerprint)
        {
            return false;
        }

        foreach (IStateSection section in _sections)
        {
            section.Read(source[..section.SizeInBytes]);
            source = source[section.SizeInBytes..];
        }

        return true;
    }

    /// <summary>
    /// Covers what is happening, but not which level or version it belongs to.
    /// Otherwise changing a level's description would look like broken determinism.
    /// </summary>
    internal ulong Checksum()
    {
        ulong total = 0;
        foreach (IStateSection section in _sections)
        {
            if (section != _identity)
            {
                total = StateHash.Combine(total, section.Checksum());
            }
        }

        return total;
    }

    /// <summary>Says which level and engine version a save belongs to.</summary>
    private struct Identity
    {
        public ulong Fingerprint;
        public long Version;
    }

    private struct Header
    {
        public SimulationRandom Random;

        /// <summary>What the random numbers were started from, so that the level can start itself again the same way.</summary>
        public ulong Seed;

        public int Tick;

        /// <summary>How many of <see cref="Noises"/> are in use.</summary>
        public int NoiseCount;

        public int AreGrenadesOff;

        /// <summary>How many of <see cref="Speech"/> are in use.</summary>
        public int SpeechCount;

        public int IsSpeechOff;

        public int Difficulty;

        public int WantedDifficulty;

        /// <summary>Fills the gap that would otherwise be left at the end.</summary>
        public int Spare;
    }
}
