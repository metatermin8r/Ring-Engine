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

/// <summary>One of the script system's lists of objects. Its objects are in a row of their own.</summary>
internal struct ObjectList
{
    public int IsUsed;
    public int Count;
}

/// <summary>The script system's share of the state block (Law 2).</summary>
internal sealed class ScriptState
{
    /// <summary>The slot after the real scripts, used by the console and by global starting values.</summary>
    public const int ImmediateThread = ScriptLimits.RunningScripts;

    private const int ThreadCount = ScriptLimits.RunningScripts + 1;

    private readonly StateArray<ScriptThread> _threads = new(ThreadCount);
    private readonly StateArray<ScriptFrame> _frames = new(ThreadCount * ScriptLimits.Frames);
    private readonly StateArray<ScriptValue> _values = new(ThreadCount * ScriptLimits.Values);
    private readonly StateArray<ScriptValue> _globals = new(ScriptLimits.Globals);

    private readonly StateArray<ObjectList> _lists = new(ScriptLimits.ObjectLists);
    private readonly StateArray<DatumHandle> _listItems = new(ScriptLimits.ObjectLists * ScriptLimits.ObjectListItems);

    public IEnumerable<IStateSection> Sections => [_threads, _frames, _values, _globals, _lists, _listItems];

    public Span<ObjectList> Lists => _lists.Items;

    /// <summary>Room for every object a list could hold, whatever its count says.</summary>
    public Span<DatumHandle> ItemsOf(int list) =>
        _listItems.Items.Slice(list * ScriptLimits.ObjectListItems, ScriptLimits.ObjectListItems);

    public Span<ScriptThread> Threads => _threads.Items;

    public Span<ScriptValue> Globals => _globals.Items;

    public Span<ScriptFrame> FramesOf(int thread) =>
        _frames.Items.Slice(thread * ScriptLimits.Frames, ScriptLimits.Frames);

    public Span<ScriptValue> ValuesOf(int thread) =>
        _values.Items.Slice(thread * ScriptLimits.Values, ScriptLimits.Values);

    public void Clear()
    {
        foreach (IStateSection section in Sections)
        {
            section.Clear();
        }
    }

    /// <summary>Every value that a paused script is holding on to.</summary>
    public Span<ScriptValue> AllValues => _values.Items;

    /// <summary>Leaves no trace of immediate expressions, so they cannot affect checksums.</summary>
    public void ClearImmediate()
    {
        Threads[ImmediateThread] = default;
        FramesOf(ImmediateThread).Clear();
        ValuesOf(ImmediateThread).Clear();
    }
}
