using System.Runtime.InteropServices;
using Engine.Core.Simulation;

namespace Engine.Core.Scripting;

public enum ScriptStatus
{
    /// <summary>A dormant script that nothing has woken yet.</summary>
    Dormant,
    /// <summary>Running, or asleep partway through.</summary>
    Running,
    Finished,
    /// <summary>Stopped because of an error.</summary>
    Faulted,
}

/// <summary>Where one script is up to. All fields are plain integers (Law 6).</summary>
internal struct ScriptThread
{
    /// <summary>A wake tick that never arrives.</summary>
    public const int Forever = int.MaxValue;

    public ScriptStatus Status;
    public int WakeTick;
    public int FrameCount;
    public int ValueCount;

    /// <summary>What the last finished expression returned. Its type is None once used.</summary>
    public ScriptValue Result;
}

/// <summary>One expression that is partway through running.</summary>
internal struct ScriptFrame
{
    public int Node;

    /// <summary>The next child to run, or -1.</summary>
    public int Next;

    /// <summary>Progress, for expressions that need more than <see cref="Next"/>.</summary>
    public int Step;

    /// <summary>Where this expression's arguments start on the value stack.</summary>
    public int ValueBase;
}

internal struct ScriptHeader
{
    public ulong Fingerprint;
    public SimulationRandom Random;
    public int Tick;
    public int Version;
}

/// <summary>
/// Everything that changes while scripts run: the script system's share of the
/// state block (Law 2). All of it is allocated once and copied as raw bytes, so
/// none of these structs may contain padding or references.
/// </summary>
internal sealed class ScriptState
{
    /// <summary>The slot after the real scripts, used by the console and by global starting values.</summary>
    public const int ImmediateThread = ScriptLimits.RunningScripts;

    private const int CurrentVersion = 1;
    private const int ThreadCount = ScriptLimits.RunningScripts + 1;

    private readonly ScriptHeader[] _header = new ScriptHeader[1];
    private readonly ScriptThread[] _threads = new ScriptThread[ThreadCount];
    private readonly ScriptFrame[] _frames = new ScriptFrame[ThreadCount * ScriptLimits.Frames];
    private readonly ScriptValue[] _values = new ScriptValue[ThreadCount * ScriptLimits.Values];
    private readonly ScriptValue[] _globals = new ScriptValue[ScriptLimits.Globals];

    /// <summary>Size of a snapshot. Always the same, whatever the scripts are doing.</summary>
    public int SizeInBytes => ContentSize + sizeof(ulong);

    private int ContentSize => Bytes(_header).Length + Bytes(_threads).Length + Bytes(_frames).Length
        + Bytes(_values).Length + Bytes(_globals).Length;

    public ref ScriptHeader Header => ref _header[0];

    public Span<ScriptThread> Threads => _threads;

    public Span<ScriptValue> Globals => _globals;

    public Span<ScriptFrame> FramesOf(int thread) =>
        _frames.AsSpan(thread * ScriptLimits.Frames, ScriptLimits.Frames);

    public Span<ScriptValue> ValuesOf(int thread) =>
        _values.AsSpan(thread * ScriptLimits.Values, ScriptLimits.Values);

    public void Clear(ulong fingerprint, ulong seed)
    {
        Array.Clear(_threads);
        Array.Clear(_frames);
        Array.Clear(_values);
        Array.Clear(_globals);
        Header = new ScriptHeader
        {
            Fingerprint = fingerprint,
            Random = new SimulationRandom(seed),
            Version = CurrentVersion,
        };
    }

    /// <summary>Leaves no trace of immediate expressions, so they cannot affect checksums.</summary>
    public void ClearImmediate()
    {
        _threads[ImmediateThread] = default;
        FramesOf(ImmediateThread).Clear();
        ValuesOf(ImmediateThread).Clear();
    }

    /// <summary>Writes the whole state, followed by its checksum.</summary>
    public void Serialize(Span<byte> destination)
    {
        if (destination.Length != SizeInBytes)
        {
            throw new ArgumentException($"The buffer must be exactly {SizeInBytes} bytes.", nameof(destination));
        }

        Span<byte> rest = destination;
        Write(Bytes(_header), ref rest);
        Write(Bytes(_threads), ref rest);
        Write(Bytes(_frames), ref rest);
        Write(Bytes(_values), ref rest);
        Write(Bytes(_globals), ref rest);
        MemoryMarshal.Write(rest, StateHash.Compute(destination[..ContentSize]));

        static void Write(ReadOnlySpan<byte> section, ref Span<byte> rest)
        {
            section.CopyTo(rest);
            rest = rest[section.Length..];
        }
    }

    /// <summary>
    /// Replaces the whole state. Returns false, changing nothing, if the data is
    /// damaged or came from a different program.
    /// </summary>
    public bool TryDeserialize(ReadOnlySpan<byte> source, ulong fingerprint)
    {
        if (source.Length != SizeInBytes
            || MemoryMarshal.Read<ulong>(source[ContentSize..]) != StateHash.Compute(source[..ContentSize]))
        {
            return false;
        }

        ScriptHeader header = MemoryMarshal.Read<ScriptHeader>(source);
        if (header.Version != CurrentVersion || header.Fingerprint != fingerprint)
        {
            return false;
        }

        Read(ref source, Bytes(_header));
        Read(ref source, Bytes(_threads));
        Read(ref source, Bytes(_frames));
        Read(ref source, Bytes(_values));
        Read(ref source, Bytes(_globals));
        return true;

        static void Read(ref ReadOnlySpan<byte> source, Span<byte> section)
        {
            source[..section.Length].CopyTo(section);
            source = source[section.Length..];
        }
    }

    /// <summary>Combines the checksums of every section, without copying them.</summary>
    public ulong Checksum()
    {
        Span<ulong> parts =
        [
            StateHash.Compute(Bytes(_header)),
            StateHash.Compute(Bytes(_threads)),
            StateHash.Compute(Bytes(_frames)),
            StateHash.Compute(Bytes(_values)),
            StateHash.Compute(Bytes(_globals)),
        ];
        return StateHash.Compute(MemoryMarshal.AsBytes(parts));
    }

    private static Span<byte> Bytes<T>(T[] array) where T : unmanaged => MemoryMarshal.AsBytes(array.AsSpan());
}
