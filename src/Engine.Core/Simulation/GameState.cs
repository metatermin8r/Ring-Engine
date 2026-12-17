using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Physics;
using Engine.Core.Scripting;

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
    public const int MaxWeapons = 256;
    internal const int MaxProjectiles = 256;
    internal const int MaxEffects = 256;

    /// <summary>Raise this whenever the layout or the order of updates changes, so old saves are refused.</summary>
    private const int CurrentVersion = 3;

    private readonly StateArray<Identity> _identity = new(1);
    private readonly StateArray<Header> _header = new(1);
    private readonly StateArray<PlayerData> _player = new(1);
    private readonly ImmutableArray<IStateSection> _sections;
    private readonly int _contentSize;

    internal GameState(PhysicsSystem physics)
    {
        // Physics comes last, because restoring it needs every object to be back already.
        _sections =
        [
            _identity, _header, _player,
            .. Objects.Sections, .. Bipeds.Sections, Walks, .. Weapons.Sections, .. Projectiles.Sections, .. Effects.Sections,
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
        get => (int)_header.Items[0].Tick;
        internal set => _header.Items[0].Tick = value;
    }

    internal ref SimulationRandom Random => ref _header.Items[0].Random;

    internal ref PlayerData Player => ref _player.Items[0];

    internal DatumPool<ObjectData> Objects { get; } = new(MaxObjects);

    internal DatumPool<BipedData> Bipeds { get; } = new(MaxBipeds);

    /// <summary>Where each biped is going. The same slots as <see cref="Bipeds"/>.</summary>
    internal StateArray<WalkData> Walks { get; } = new(MaxBipeds);

    internal DatumPool<WeaponData> Weapons { get; } = new(MaxWeapons);

    internal DatumPool<ProjectileData> Projectiles { get; } = new(MaxProjectiles);

    internal DatumPool<EffectData> Effects { get; } = new(MaxEffects);

    internal ScriptState Scripts { get; } = new();

    internal void Clear(ulong fingerprint, ulong seed)
    {
        foreach (IStateSection section in _sections)
        {
            section.Clear();
        }

        _identity.Items[0] = new Identity { Fingerprint = fingerprint, Version = CurrentVersion };
        _header.Items[0] = new Header { Random = new SimulationRandom(seed) };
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

        /// <summary>A long only to leave no gap after it. See <see cref="StateArray{T}"/>.</summary>
        public long Tick;
    }
}
