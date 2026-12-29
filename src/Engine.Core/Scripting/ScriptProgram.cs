using System.Collections.Immutable;

namespace Engine.Core.Scripting;

public enum ScriptKind
{
    Startup,
    Dormant,
    Continuous,
    Static,
}

/// <param name="Thread">The script's slot in the state block, or -1 for static scripts.</param>
/// <param name="Root">The node that runs the script's body.</param>
public sealed record ScriptInfo(string Name, ScriptKind Kind, ScriptType ReturnType, int Thread, int Root, int Line);

/// <param name="Initializer">The node that computes the starting value.</param>
public sealed record ScriptGlobal(string Name, ScriptType Type, int Initializer, int Line);

/// <summary>One place where a script names something in the level.</summary>
/// <param name="Index">The number the name stands for, among things of its type.</param>
public sealed record ScriptUse(int Line, ScriptType Type, string Name, int Index);

/// <summary>
/// A compiled script file. This is definition data (Law 1): it never changes
/// after compiling, and holds nothing about what is currently running.
/// </summary>
public sealed class ScriptProgram
{
    internal ScriptProgram(
        ImmutableArray<ScriptNode> nodes,
        ImmutableArray<string> strings,
        ImmutableArray<ScriptGlobal> globals,
        ImmutableArray<ScriptInfo> scripts,
        ScriptVerbs verbs,
        ImmutableDictionary<string, int> objectNames,
        ImmutableDictionary<string, int> aiNames,
        ImmutableDictionary<string, int> volumeNames,
        ImmutableDictionary<string, int> flagNames,
        ImmutableDictionary<string, int> messageNames,
        ImmutableDictionary<string, int> navpointNames,
        ImmutableDictionary<string, int> soundNames,
        ImmutableDictionary<string, int> cameraNames,
        ImmutableDictionary<string, int> titleNames,
        ImmutableDictionary<string, int> graphNames,
        ImmutableDictionary<string, int> conversationNames,
        ImmutableDictionary<string, int> deviceGroupNames,
        ImmutableDictionary<string, int> loopingNames,
        ImmutableDictionary<string, int> recordingNames,
        ImmutableDictionary<string, int> damageNames,
        ImmutableDictionary<string, int> effectNames,
        ulong fingerprint)
    {
        EffectNames = effectNames;
        DamageNames = damageNames;
        RecordingNames = recordingNames;
        Nodes = nodes;
        Strings = strings;
        Globals = globals;
        Scripts = scripts;
        Verbs = verbs;
        ObjectNames = objectNames;
        AiNames = aiNames;
        VolumeNames = volumeNames;
        FlagNames = flagNames;
        MessageNames = messageNames;
        NavpointNames = navpointNames;
        SoundNames = soundNames;
        CameraNames = cameraNames;
        TitleNames = titleNames;
        GraphNames = graphNames;
        ConversationNames = conversationNames;
        DeviceGroupNames = deviceGroupNames;
        LoopingNames = loopingNames;
        Fingerprint = fingerprint;
        Threads = [.. scripts.Where(script => script.Thread >= 0).OrderBy(script => script.Thread)];
    }

    internal ImmutableArray<ScriptNode> Nodes { get; }

    public ImmutableArray<string> Strings { get; }

    public ImmutableArray<ScriptGlobal> Globals { get; }

    public ImmutableArray<ScriptInfo> Scripts { get; }

    /// <summary>Scripts that run on their own, in the order they run each tick.</summary>
    public ImmutableArray<ScriptInfo> Threads { get; }

    /// <summary>The verbs it was compiled with. Nodes refer to them by number.</summary>
    public ScriptVerbs Verbs { get; }

    /// <summary>The level's object names, and which placement each one means.</summary>
    public ImmutableDictionary<string, int> ObjectNames { get; }

    /// <summary>The level's encounters and squads, and the number each one means. See <see cref="Simulation.Level.FindAiNames"/>.</summary>
    public ImmutableDictionary<string, int> AiNames { get; }

    /// <summary>The level's trigger volumes, and the number of each.</summary>
    public ImmutableDictionary<string, int> VolumeNames { get; }

    /// <summary>The level's cutscene flags, and the number of each.</summary>
    public ImmutableDictionary<string, int> FlagNames { get; }

    /// <summary>The level's lines of text for the screen, and the number of each.</summary>
    public ImmutableDictionary<string, int> MessageNames { get; }

    /// <summary>The kinds of marker scripts can point to a place with, and the number of each. See <see cref="Simulation.Level.Navpoints"/>.</summary>
    public ImmutableDictionary<string, int> NavpointNames { get; }

    /// <summary>The sounds it names, by their tags' paths without the type, and the number of each. See <see cref="Simulation.Level.ScriptSounds"/>.</summary>
    public ImmutableDictionary<string, int> SoundNames { get; }

    /// <summary>The level's camera points, and the number of each.</summary>
    public ImmutableDictionary<string, int> CameraNames { get; }

    /// <summary>The level's cutscene titles, and the number of each.</summary>
    public ImmutableDictionary<string, int> TitleNames { get; }

    /// <summary>The animation graphs it names, by their tags' paths without the type, and the number of each. See <see cref="Simulation.Level.ScriptGraphs"/>.</summary>
    public ImmutableDictionary<string, int> GraphNames { get; }

    /// <summary>The level's conversations, and the number of each.</summary>
    public ImmutableDictionary<string, int> ConversationNames { get; }

    /// <summary>Names scripts can use for device groups, and the number each stands for.</summary>
    public ImmutableDictionary<string, int> DeviceGroupNames { get; }

    /// <summary>The looping sounds the script names, by path without the type, and the number each stands for.</summary>
    public ImmutableDictionary<string, int> LoopingNames { get; }

    /// <summary>The damage effects the script names, by path without the type, and the number each stands for. See <see cref="Simulation.Level.ScriptDamage"/>.</summary>
    public ImmutableDictionary<string, int> DamageNames { get; }

    /// <summary>The effects the script names, by path without the type, and the number each stands for. See <see cref="Simulation.Level.ScriptEffects"/>.</summary>
    public ImmutableDictionary<string, int> EffectNames { get; }

    /// <summary>The level's recordings, and the number of each.</summary>
    public ImmutableDictionary<string, int> RecordingNames { get; }

    /// <summary>Identifies the source, verbs and names.</summary>
    public ulong Fingerprint { get; }

    /// <summary>Everywhere it names something that is placed or listed in the level, for an editor to show. In no useful order.</summary>
    public IEnumerable<ScriptUse> FindUses()
    {
        foreach (ScriptNode node in Nodes.Where(node => node.Kind == NodeKind.Literal))
        {
            ImmutableDictionary<string, int>? names = node.Type switch
            {
                ScriptType.ObjectName => ObjectNames,
                ScriptType.Ai => AiNames,
                ScriptType.TriggerVolume => VolumeNames,
                ScriptType.CutsceneFlag => FlagNames,
                ScriptType.CameraPoint => CameraNames,
                ScriptType.Conversation => ConversationNames,
                _ => null,
            };
            if (names?.FirstOrDefault(name => name.Value == node.Value).Key is string found)
            {
                yield return new ScriptUse(node.Line, node.Type, found, node.Value);
            }
        }
    }
}

internal enum NodeKind
{
    Literal,
    Global,
    CallScript,
    CallVerb,
    Operator,
    Convert,
    Begin,
    BeginRandom,
    If,
    And,
    Or,
    Set,
    Sleep,
    SleepForever,
    SleepUntil,
    Wake,
}

/// <summary>Arithmetic first, then everything that returns a boolean.</summary>
internal enum ScriptOperator
{
    Add,
    Subtract,
    Multiply,
    Divide,
    Min,
    Max,
    Equal,
    NotEqual,
    Less,
    Greater,
    LessOrEqual,
    GreaterOrEqual,
    Not,
}

/// <summary>One step of a compiled expression. Children are a linked list of siblings.</summary>
/// <param name="Value">Depends on the kind: literal bits, or an index of a global, script, verb or operator.</param>
/// <param name="FirstChild">-1 when there are none.</param>
/// <param name="Next">The next sibling, or -1.</param>
internal readonly record struct ScriptNode(NodeKind Kind, ScriptType Type, int Value, int FirstChild, int Next, int Line);
