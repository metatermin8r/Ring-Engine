using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;

namespace Engine.Core.Scripting;

/// <summary>The outcome of a console expression.</summary>
/// <param name="Text">The text, when the value is a string.</param>
/// <param name="Error">Null if it worked.</param>
public sealed record ScriptEvaluation(ScriptValue Value, string? Text, string? Error);

/// <summary>
/// Runs a program's scripts, one tick at a time. It walks the compiled
/// expressions using stacks held in <see cref="ScriptState"/> instead of C#
/// calls, which is what lets a script be saved halfway through (Law 8).
/// </summary>
public sealed class ScriptSystem
{
    private const string CannotSleep = "Only scripts can sleep. The console and global starting values cannot.";
    private const string TooComplicated = "This expression is too complicated. Split it up.";

    private const string TooManyLists = "Too many lists of objects are in use at once. Keep fewer of them in globals.";

    private readonly World _world;

    /// <summary>
    /// Why the verb that is running cannot finish. It is read and cleared as soon
    /// as the verb returns, so it never lasts from one step to the next.
    /// </summary>
    private string? _failure;

    internal ScriptSystem(World world) => _world = world;

    public ScriptProgram Program => _world.Level.Program;

    private ScriptState State => _world.State.Scripts;

    /// <summary>Sets every global and starts the scripts. The state must have just been cleared.</summary>
    internal void Start()
    {
        for (int i = 0; i < Program.Globals.Length; i++)
        {
            // Zero it first, in case working out the starting value fails.
            ScriptGlobal global = Program.Globals[i];
            State.Globals[i] = new ScriptValue(0, global.Type);
            string? error = RunImmediate(Program, global.Initializer, out ScriptValue value, out int line);
            if (error is null)
            {
                State.Globals[i] = value;
            }
            else
            {
                _world.Output.Error(global.Name, line, error);
            }
        }

        foreach (ScriptInfo script in Program.Threads)
        {
            if (script.Kind != ScriptKind.Dormant)
            {
                Start(script, 0);
            }
        }

        CollectLists();
    }

    /// <summary>Starts every script again, leaving the rest of the world as it is.</summary>
    internal void Restart()
    {
        State.Clear();
        Start();
    }

    /// <summary>
    /// Updates object names that paused scripts are holding, after an edit changed
    /// their numbers. Returns false if one of those objects no longer exists.
    /// </summary>
    /// <param name="placements">What each old placement became, or -1 if it was removed.</param>
    internal bool TryRenumber(int[] placements)
    {
        bool allFound = true;
        foreach (ref ScriptValue value in State.AllValues)
        {
            Renumber(ref value);
        }

        foreach (ref ScriptThread thread in State.Threads)
        {
            Renumber(ref thread.Result);
        }

        return allFound;

        void Renumber(ref ScriptValue value)
        {
            if (value.Type == ScriptType.ObjectName)
            {
                // This also covers leftovers from finished expressions. Starting again because of one is rare and safe.
                // A name that is given out while the level runs keeps its number whatever was placed or taken away.
                int number = value.Bits >= Level.FirstFreeName ? value.Bits
                    : value.Bits >= 0 && value.Bits < placements.Length ? placements[value.Bits] : -1;
                allFound &= number >= 0;
                value = value with { Bits = number };
            }
        }
    }

    /// <summary>Runs every script that is awake, in the order they were declared.</summary>
    internal void Update()
    {
        int tick = _world.Tick;
        for (int i = 0; i < Program.Threads.Length; i++)
        {
            ref ScriptThread thread = ref State.Threads[i];
            if (thread.Status != ScriptStatus.Running || thread.WakeTick > tick)
            {
                continue;
            }

            ScriptInfo script = Program.Threads[i];
            string? error = Run(i, Program, out int line);
            if (error is not null)
            {
                thread = new ScriptThread { Status = ScriptStatus.Faulted };
                _world.Output.Error(script.Name, line, error);
            }
            else if (thread.WakeTick <= tick)
            {
                // It reached the end instead of going to sleep.
                if (script.Kind == ScriptKind.Continuous)
                {
                    Start(script, tick + 1);
                }
                else
                {
                    thread = new ScriptThread { Status = ScriptStatus.Finished };
                }
            }
        }

        // Only now, so that a list made this tick is not lost to a script that runs later in it.
        CollectLists();
    }

    /// <summary>Runs one expression right now, between ticks. This is the debug console.</summary>
    internal ScriptEvaluation Evaluate(string source)
    {
        ScriptCompileResult compiled = ScriptCompiler.CompileExpression(source, Program, out int root);
        if (compiled.Program is not ScriptProgram program)
        {
            return new ScriptEvaluation(ScriptValue.Void, null, compiled.Errors[0].Message);
        }

        string? error = RunImmediate(program, root, out ScriptValue value, out _);
        string? text = error is null ? Describe(value, program) : null;

        // A list that no global was given is gone again, so the console leaves no trace.
        CollectLists();
        return error is not null || program.Nodes[root].Type == ScriptType.Void
            ? new ScriptEvaluation(ScriptValue.Void, null, error)
            : new ScriptEvaluation(value, text, null);
    }

    /// <summary>The text of a string, or a few words about an object or a list. Null for other values.</summary>
    public string? Describe(ScriptValue value, ScriptProgram? program = null)
    {
        switch (value.Type)
        {
            case ScriptType.String:
                return (program ?? Program).Strings[value.Bits];
            case ScriptType.Object when _world.Objects.Exists(value.AsHandle):
                ObjectData data = _world.Objects.Get(value.AsHandle);
                string name = data.Placement >= 0 ? _world.Level.Placements[data.Placement].Name : "";
                string kind = data.Type.ToString().ToLowerInvariant();
                return name.Length > 0 ? $"{name} ({kind})" : $"{kind} {value.AsHandle}";
            case ScriptType.Object:
                return "none";
            case ScriptType.Difficulty:
                return ((Tags.Difficulty)value.Bits).ToString().ToLowerInvariant();
            case ScriptType.ObjectList:
                Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
                int count = ReadList(value, items);
                return count == 1 ? "a list of 1 object" : $"a list of {count} objects";
            default:
                return null;
        }
    }

    // ---- Lists of objects ----

    /// <summary>Stops the script whose verb is running. See <see cref="ScriptContext.Fail"/>.</summary>
    internal void Fail(string message) => _failure ??= message;

    /// <summary>
    /// Starts an empty list. If none is free, lists that nothing holds any more
    /// are cleared out first. If that frees none, the script fails. A verb must
    /// return a list it starts before starting another, or the first may be cleared out.
    /// </summary>
    internal ScriptValue NewList()
    {
        if (!TryTakeList(out DatumHandle list))
        {
            CollectLists();
            if (!TryTakeList(out list))
            {
                Fail(TooManyLists);
            }
        }

        return ScriptValue.FromList(list);
    }

    /// <summary>Does nothing to the empty list, or to a list that is full.</summary>
    internal void AddToList(ScriptValue list, DatumHandle item)
    {
        if (TryFindList(list, out int index) && State.Lists[index].Count < ScriptLimits.ObjectListItems)
        {
            State.ItemsOf(index)[State.Lists[index].Count++] = item;
        }
    }

    /// <summary>
    /// Writes out the objects of a list that still exist, in the list's order. An
    /// object that has been removed is not in any list, as far as a script can tell.
    /// </summary>
    /// <param name="into">Room for <see cref="ScriptLimits.ObjectListItems"/> objects.</param>
    internal int ReadList(ScriptValue list, Span<DatumHandle> into)
    {
        int count = 0;
        if (TryFindList(list, out int index))
        {
            foreach (DatumHandle item in State.ItemsOf(index)[..State.Lists[index].Count])
            {
                if (_world.Objects.Exists(item))
                {
                    into[count++] = item;
                }
            }
        }

        return count;
    }

    private bool TryFindList(ScriptValue list, out int index)
    {
        DatumHandle handle = list.AsHandle;
        index = handle.Index;
        return list.Type == ScriptType.ObjectList && !handle.IsNone && index < ScriptLimits.ObjectLists
            && State.Lists[index].IsUsed == 1;
    }

    /// <summary>
    /// Takes the first free list, so the order is always the same. A list is only
    /// freed once nothing holds its handle, so handles need no salt to tell an old
    /// list from a new one in the same place. The 1 only sets it apart from no list.
    /// </summary>
    private bool TryTakeList(out DatumHandle list)
    {
        Span<ObjectList> lists = State.Lists;
        for (int i = 0; i < lists.Length; i++)
        {
            if (lists[i].IsUsed == 0)
            {
                lists[i] = new ObjectList { IsUsed = 1 };
                list = new DatumHandle((ushort)i, 1);
                return true;
            }
        }

        list = DatumHandle.None;
        return false;
    }

    /// <summary>
    /// Frees every list that no global holds and no script is partway through
    /// using. Scripts never free lists themselves.
    /// </summary>
    private void CollectLists()
    {
        Span<ObjectList> lists = State.Lists;
        ulong used = 0;
        for (int i = 0; i < lists.Length; i++)
        {
            used |= (ulong)(uint)lists[i].IsUsed << i;
        }

        if (used == 0)
        {
            return;
        }

        ulong held = 0;
        foreach (ScriptValue value in State.Globals)
        {
            Hold(value);
        }

        Span<ScriptThread> threads = State.Threads;
        for (int i = 0; i < threads.Length; i++)
        {
            Hold(threads[i].Result);
            foreach (ScriptValue value in State.ValuesOf(i)[..threads[i].ValueCount])
            {
                Hold(value);
            }
        }

        for (int i = 0; i < lists.Length; i++)
        {
            if ((used & ~held & 1UL << i) != 0)
            {
                // Wiped clean, so that a list made and dropped leaves the state as it was.
                lists[i] = default;
                State.ItemsOf(i).Clear();
            }
        }

        void Hold(ScriptValue value)
        {
            if (TryFindList(value, out int index))
            {
                held |= 1UL << index;
            }
        }
    }

    /// <summary>Turns an object name into the object it made, or an object into a list of one.</summary>
    private ScriptValue Cast(ScriptValue value, ScriptType type)
    {
        if (value.Type == ScriptType.ObjectName)
        {
            value = ScriptValue.FromObject(_world.Objects.FindPlaced(value.Bits));
        }

        if (type != ScriptType.ObjectList || value.Type != ScriptType.Object)
        {
            return value;
        }

        // Nothing at all makes the empty list, which needs no room.
        if (!_world.Objects.Exists(value.AsHandle))
        {
            return ScriptValue.FromList(DatumHandle.None);
        }

        ScriptValue list = NewList();
        AddToList(list, value.AsHandle);
        return list;
    }

    private string? TakeFailure()
    {
        string? failure = _failure;
        _failure = null;
        return failure;
    }

    /// <param name="index">An index into <see cref="ScriptProgram.Globals"/>.</param>
    public ScriptValue GetGlobal(int index) => State.Globals[index];

    /// <param name="thread">An index into <see cref="ScriptProgram.Threads"/>.</param>
    /// <param name="wakeTick">The next tick it runs on, or null if it won't without being woken.</param>
    public ScriptStatus GetStatus(int thread, out int? wakeTick)
    {
        ScriptThread state = State.Threads[thread];
        bool willRun = state.Status == ScriptStatus.Running && state.WakeTick != ScriptThread.Forever;
        wakeTick = willRun ? state.WakeTick : null;
        return state.Status;
    }

    /// <summary>The line a script has got to, for showing it. 0 if it is not partway through anything.</summary>
    /// <param name="thread">An index into <see cref="ScriptProgram.Threads"/>.</param>
    /// <param name="interval">If it is waiting for something to become true, how many ticks go by between looks. Otherwise 0.</param>
    public int FindLine(int thread, out int interval)
    {
        interval = 0;
        ScriptThread state = State.Threads[thread];
        if (state.Status != ScriptStatus.Running)
        {
            return 0;
        }

        // The last expression of a body has no frame above it, so a script asleep at its very end has none at all.
        int root = Program.Threads[thread].Root;
        ScriptFrame frame = state.FrameCount > 0 ? State.FramesOf(thread)[state.FrameCount - 1] : new ScriptFrame { Node = root, Next = -1 };
        ScriptNode node = Program.Nodes[frame.Node];
        if (node.Kind == NodeKind.SleepUntil)
        {
            interval = frame.Step >= 2 ? State.ValuesOf(thread)[frame.ValueBase].AsInteger : 0;
            return node.Line;
        }

        if (state.FrameCount == 1 && frame.Node == root && frame.Next == node.FirstChild)
        {
            // It has not begun yet.
            return 0;
        }

        while (node.Kind == NodeKind.Begin)
        {
            // The one it is on is the one before the next.
            int child = node.FirstChild;
            while (Program.Nodes[child].Next >= 0 && Program.Nodes[child].Next != frame.Next)
            {
                child = Program.Nodes[child].Next;
            }

            node = Program.Nodes[child];
            frame.Next = -1;
        }

        return node.Line;
    }

    private void Start(ScriptInfo script, int tick)
    {
        ref ScriptThread thread = ref State.Threads[script.Thread];
        thread = new ScriptThread { Status = ScriptStatus.Running, WakeTick = tick };
        Begin(ref thread, script.Thread, Program, script.Root);
    }

    /// <summary>Runs an expression to the end, without letting it sleep. Returns an error, or null.</summary>
    private string? RunImmediate(ScriptProgram program, int root, out ScriptValue value, out int line)
    {
        const int Index = ScriptState.ImmediateThread;
        ref ScriptThread thread = ref State.Threads[Index];
        thread = new ScriptThread { Status = ScriptStatus.Running };
        Begin(ref thread, Index, program, root);
        string? error = Run(Index, program, out line);
        value = thread.Result;
        State.ClearImmediate();
        return error;
    }

    // ---- The interpreter ----

    /// <summary>Runs a script until it ends, goes to sleep or fails. Returns the failure, or null.</summary>
    private string? Run(int index, ScriptProgram program, out int line)
    {
        ref ScriptThread thread = ref State.Threads[index];
        line = 0;
        for (int steps = 0; thread.FrameCount > 0; steps++)
        {
            line = program.Nodes[State.FramesOf(index)[thread.FrameCount - 1].Node].Line;
            if (steps == ScriptLimits.StepsPerTick)
            {
                return "The script did too much in one tick and was stopped. Is it calling itself?";
            }

            string? error = Step(ref thread, index, program, out bool asleep);
            if (error is not null || asleep)
            {
                return error;
            }
        }

        return null;
    }

    /// <summary>
    /// Advances the innermost expression by one step: use the result its last
    /// child returned (if any), then begin the next child or finish.
    /// </summary>
    private string? Step(ref ScriptThread thread, int index, ScriptProgram program, out bool asleep)
    {
        asleep = false;
        int tick = _world.Tick;
        Span<ScriptValue> values = State.ValuesOf(index);
        ref ScriptFrame frame = ref State.FramesOf(index)[thread.FrameCount - 1];
        ScriptNode node = program.Nodes[frame.Node];
        ScriptValue result = thread.Result;
        bool hasResult = result.Type != ScriptType.None;
        thread.Result = default;

        switch (node.Kind)
        {
            case NodeKind.Begin:
            {
                int child = frame.Next;
                frame.Next = program.Nodes[child].Next;
                if (frame.Next < 0)
                {
                    // The last expression's value is this one's value, so this frame is done.
                    thread.FrameCount--;
                }

                return Begin(ref thread, index, program, child);
            }

            case NodeKind.BeginRandom:
            {
                // Step has one bit per branch that has already run.
                int remaining = node.Value - BitOperations.PopCount((uint)frame.Step);
                if (remaining == 0)
                {
                    return Finish(ref thread, index, ScriptValue.Void);
                }

                uint skip = _world.State.Random.Below((uint)remaining);
                int child = node.FirstChild;
                for (int bit = 0; ; bit++, child = program.Nodes[child].Next)
                {
                    if ((frame.Step & (1 << bit)) == 0 && skip-- == 0)
                    {
                        frame.Step |= 1 << bit;
                        return Begin(ref thread, index, program, child);
                    }
                }
            }

            case NodeKind.If:
            {
                if (!hasResult)
                {
                    return BeginNext(ref thread, ref frame, index, program);
                }

                int then = frame.Next;
                int branch = result.AsBoolean ? then : program.Nodes[then].Next;
                Finish(ref thread, index, ScriptValue.Void);
                return branch < 0 ? null : Begin(ref thread, index, program, branch);
            }

            case NodeKind.And or NodeKind.Or:
            {
                bool stopOn = node.Kind == NodeKind.Or;
                return hasResult && (result.AsBoolean == stopOn || frame.Next < 0)
                    ? Finish(ref thread, index, result)
                    : BeginNext(ref thread, ref frame, index, program);
            }

            case NodeKind.Set:
            {
                if (!hasResult)
                {
                    return BeginNext(ref thread, ref frame, index, program);
                }

                if (result.Type == ScriptType.String && result.Bits >= Program.Strings.Length)
                {
                    // Console text is gone after the command, so the state must not refer to it.
                    return "A global can only hold text that appears in the script file.";
                }

                State.Globals[node.Value] = result;
                return Finish(ref thread, index, result);
            }

            case NodeKind.Convert:
            {
                if (!hasResult)
                {
                    return BeginNext(ref thread, ref frame, index, program);
                }

                if (node.Type is not (ScriptType.Object or ScriptType.ObjectList))
                {
                    return Finish(ref thread, index, result.ConvertTo(node.Type));
                }

                ScriptValue made = Cast(result, node.Type);
                return TakeFailure() ?? Finish(ref thread, index, made);
            }

            case NodeKind.Operator or NodeKind.CallVerb:
            {
                if (hasResult)
                {
                    if (thread.ValueCount == ScriptLimits.Values)
                    {
                        return TooComplicated;
                    }

                    values[thread.ValueCount++] = result;
                }

                if (frame.Next >= 0)
                {
                    return BeginNext(ref thread, ref frame, index, program);
                }

                ReadOnlySpan<ScriptValue> arguments = values[frame.ValueBase..thread.ValueCount];
                if (node.Kind == NodeKind.CallVerb)
                {
                    var context = new ScriptContext(_world, program);
                    ScriptValue returned = program.Verbs.All[node.Value].Body(context, arguments);
                    return TakeFailure() ?? Finish(ref thread, index, returned);
                }

                string? error = ScriptMath.Apply((ScriptOperator)node.Value, arguments, out ScriptValue answer);
                return error ?? Finish(ref thread, index, answer);
            }

            case NodeKind.Sleep:
            {
                if (!hasResult)
                {
                    return BeginNext(ref thread, ref frame, index, program);
                }

                Finish(ref thread, index, ScriptValue.Void);
                return result.AsInteger == 0
                    ? null
                    : Sleep(ref thread, index, node.Value, result.AsInteger, out asleep);
            }

            case NodeKind.SleepForever:
                Finish(ref thread, index, ScriptValue.Void);
                return Sleep(ref thread, index, node.Value, -1, out asleep);

            case NodeKind.SleepUntil:
                return StepSleepUntil(ref thread, ref frame, index, program, result, out asleep);

            case NodeKind.Wake:
                Finish(ref thread, index, ScriptValue.Void);
                Wake(node.Value, index == ScriptState.ImmediateThread ? tick : tick + 1);
                return null;

            default:
                throw new InvalidOperationException($"A {node.Kind} node should never have a frame.");
        }
    }

    /// <summary>
    /// The children are interval, timeout and condition. The first two run once
    /// and go on the value stack, as the interval and the tick to give up on.
    /// Step counts the children begun so far.
    /// </summary>
    private string? StepSleepUntil(
        ref ScriptThread thread, ref ScriptFrame frame, int index, ScriptProgram program, ScriptValue result, out bool asleep)
    {
        asleep = false;
        int tick = _world.Tick;
        Span<ScriptValue> values = State.ValuesOf(index);
        bool hasResult = result.Type != ScriptType.None;
        if (hasResult && frame.Step == 3)
        {
            int deadline = values[frame.ValueBase + 1].AsInteger;
            if (result.AsBoolean || tick >= deadline)
            {
                return Finish(ref thread, index, result);
            }

            if (index == ScriptState.ImmediateThread)
            {
                return CannotSleep;
            }

            // Step back, so that waking up begins the condition again.
            frame.Step = 2;
            thread.WakeTick = Math.Min(Later(tick, values[frame.ValueBase].AsInteger), deadline);
            asleep = true;
            return null;
        }

        if (hasResult)
        {
            if (thread.ValueCount == ScriptLimits.Values)
            {
                return TooComplicated;
            }

            int ticks = result.AsInteger;
            values[thread.ValueCount++] = ScriptValue.FromLong(
                frame.Step == 1 ? Math.Max(ticks, 1)
                : ticks < 0 ? ScriptThread.Forever
                : Later(tick, ticks));
        }

        int child = frame.Next;
        frame.Step++;
        if (frame.Step < 3)
        {
            frame.Next = program.Nodes[child].Next;
        }

        return Begin(ref thread, index, program, child);
    }

    private string? BeginNext(ref ScriptThread thread, ref ScriptFrame frame, int index, ScriptProgram program)
    {
        int child = frame.Next;
        frame.Next = program.Nodes[child].Next;
        return Begin(ref thread, index, program, child);
    }

    /// <summary>
    /// Begins an expression. Simple ones give their result straight away; the
    /// rest get a frame and run on later steps.
    /// </summary>
    private string? Begin(ref ScriptThread thread, int index, ScriptProgram program, int nodeIndex)
    {
        ScriptNode node = program.Nodes[nodeIndex];
        if (node.Kind == NodeKind.Literal)
        {
            thread.Result = new ScriptValue(node.Value, node.Type);
            return null;
        }

        if (node.Kind == NodeKind.Global)
        {
            thread.Result = State.Globals[node.Value];
            return null;
        }

        if (node.Kind == NodeKind.CallScript)
        {
            nodeIndex = program.Scripts[node.Value].Root;
            node = program.Nodes[nodeIndex];
        }

        if (thread.FrameCount == ScriptLimits.Frames)
        {
            return "Scripts are nested too deeply. Is a static script calling itself?";
        }

        thread.Result = default;
        State.FramesOf(index)[thread.FrameCount++] = new ScriptFrame
        {
            Node = nodeIndex,
            Next = node.FirstChild,
            ValueBase = thread.ValueCount,
        };
        return null;
    }

    /// <summary>Ends the innermost expression. Always returns null, meaning "no error".</summary>
    private string? Finish(ref ScriptThread thread, int index, ScriptValue result)
    {
        thread.FrameCount--;
        thread.ValueCount = State.FramesOf(index)[thread.FrameCount].ValueBase;
        thread.Result = result;
        return null;
    }

    /// <param name="target">The script to put to sleep, or -1 for the one that is running.</param>
    /// <param name="ticks">Negative means forever.</param>
    private string? Sleep(ref ScriptThread thread, int index, int target, int ticks, out bool asleep)
    {
        int wakeTick = ticks < 0 ? ScriptThread.Forever : Later(_world.Tick, ticks);
        asleep = target < 0 || target == index;
        if (!asleep)
        {
            State.Threads[target].WakeTick = wakeTick;
            return null;
        }

        if (index == ScriptState.ImmediateThread)
        {
            return CannotSleep;
        }

        thread.WakeTick = wakeTick;
        return null;
    }

    private void Wake(int target, int tick)
    {
        ref ScriptThread thread = ref State.Threads[target];
        if (thread.Status == ScriptStatus.Dormant)
        {
            Start(Program.Threads[target], tick);
        }
        else if (thread.Status == ScriptStatus.Running)
        {
            thread.WakeTick = Math.Min(thread.WakeTick, tick);
        }
    }

    /// <summary>Adds ticks without overflowing past "forever".</summary>
    private static int Later(int tick, int ticks) => (int)Math.Min((long)tick + ticks, ScriptThread.Forever);
}
