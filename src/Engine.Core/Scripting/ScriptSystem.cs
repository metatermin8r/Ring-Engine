using System.Numerics;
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

    private readonly World _world;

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
                int number = value.Bits >= 0 && value.Bits < placements.Length ? placements[value.Bits] : -1;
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
        if (error is not null || program.Nodes[root].Type == ScriptType.Void)
        {
            return new ScriptEvaluation(ScriptValue.Void, null, error);
        }

        return new ScriptEvaluation(value, value.Type == ScriptType.String ? program.Strings[value.Bits] : null, null);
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
                return hasResult
                    ? Finish(ref thread, index, result.ConvertTo(node.Type))
                    : BeginNext(ref thread, ref frame, index, program);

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
                    return Finish(ref thread, index, program.Verbs.All[node.Value].Body(context, arguments));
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
