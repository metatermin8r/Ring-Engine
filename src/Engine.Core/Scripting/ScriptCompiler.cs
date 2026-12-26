using System.Collections.Immutable;
using System.Text;
using Engine.Core.Simulation;

namespace Engine.Core.Scripting;

/// <summary>Either a program, or the reasons there isn't one.</summary>
public sealed record ScriptCompileResult(ScriptProgram? Program, ImmutableArray<ScriptError> Errors);

/// <summary>Checks script source and turns it into a <see cref="ScriptProgram"/>.</summary>
public sealed class ScriptCompiler
{
    private readonly ScriptVerbs _verbs;
    private readonly ImmutableDictionary<string, int> _objectNames;
    private readonly ImmutableDictionary<string, int> _aiNames;
    private readonly ImmutableDictionary<string, int> _volumeNames;
    private readonly ImmutableDictionary<string, int> _flagNames;
    private readonly ImmutableDictionary<string, int> _messageNames;
    private readonly ImmutableDictionary<string, int> _navpointNames;
    private readonly ImmutableDictionary<string, int> _cameraNames;
    private readonly ImmutableDictionary<string, int> _titleNames;
    private readonly ImmutableDictionary<string, int> _conversationNames;
    private readonly ImmutableDictionary<string, int> _deviceGroupNames;
    private readonly ImmutableDictionary<string, int> _recordingNames;

    // Tags that a script names by path are the one kind of name that can be added to while compiling: see Compile.
    private readonly Dictionary<string, int> _soundNames;
    private readonly Dictionary<string, int> _graphNames;
    private readonly Dictionary<string, int> _loopingNames;
    private readonly Dictionary<string, int> _damageNames;
    private readonly Dictionary<string, int> _effectNames;
    private readonly bool _collectsReferences;
    private readonly List<ScriptNode> _nodes = [];
    private readonly List<string> _strings = [];
    private readonly List<ScriptGlobal> _globals = [];
    private readonly List<ScriptInfo> _scripts = [];
    private readonly Dictionary<string, int> _stringIndex = [];
    private readonly Dictionary<string, int> _globalIndex = [];
    private readonly Dictionary<string, int> _scriptIndex = [];

    private ScriptCompiler(
        ScriptVerbs verbs, ImmutableDictionary<string, int> objectNames, ImmutableDictionary<string, int> aiNames,
        ImmutableDictionary<string, int> volumeNames, ImmutableDictionary<string, int> flagNames,
        ImmutableDictionary<string, int> messageNames, ImmutableDictionary<string, int> navpointNames,
        ImmutableDictionary<string, int> soundNames, bool collectsReferences,
        ImmutableDictionary<string, int> cameraNames, ImmutableDictionary<string, int> titleNames,
        ImmutableDictionary<string, int> graphNames, ImmutableDictionary<string, int> conversationNames,
        ImmutableDictionary<string, int> deviceGroupNames, ImmutableDictionary<string, int> loopingNames,
        ImmutableDictionary<string, int> recordingNames, ImmutableDictionary<string, int> damageNames,
        ImmutableDictionary<string, int> effectNames)
    {
        _effectNames = new Dictionary<string, int>(effectNames);
        _damageNames = new Dictionary<string, int>(damageNames);
        _recordingNames = recordingNames;
        _loopingNames = new Dictionary<string, int>(loopingNames);
        _conversationNames = conversationNames;
        _deviceGroupNames = deviceGroupNames;
        _graphNames = new Dictionary<string, int>(graphNames);
        _cameraNames = cameraNames;
        _titleNames = titleNames;
        _verbs = verbs;
        _objectNames = objectNames;
        _aiNames = aiNames;
        _volumeNames = volumeNames;
        _flagNames = flagNames;
        _messageNames = messageNames;
        _navpointNames = navpointNames;
        _soundNames = new Dictionary<string, int>(soundNames);
        _collectsReferences = collectsReferences;
    }

    /// <param name="objectNames">Names scripts can use for objects, and the number each stands for.</param>
    /// <param name="aiNames">The same, for encounters and squads.</param>
    /// <param name="volumeNames">The same, for trigger volumes.</param>
    /// <param name="flagNames">The same, for cutscene flags.</param>
    /// <param name="messageNames">The same, for lines of text for the screen.</param>
    /// <param name="navpointNames">The same, for kinds of marker. With none given, there is only <c>default</c>.</param>
    /// <param name="soundNames">The same, for the sounds a script may name, by the paths of their tags without the type.</param>
    /// <param name="collectsReferences">
    /// True to let the script name any sound or animation graph at all, numbering each as it comes
    /// up. The program then says which it named. This is how a script is read
    /// before it is put into a level, to find out what the level must refer to.
    /// </param>
    /// <param name="cameraNames">Names scripts can use for camera points, and the number each stands for.</param>
    /// <param name="titleNames">The same, for cutscene titles.</param>
    /// <param name="graphNames">The same, for the animation graphs a script may name, by the paths of their tags without the type.</param>
    /// <param name="conversationNames">Names scripts can use for conversations, and the number each stands for.</param>
    /// <param name="recordingNames">The same, for the level's recordings.</param>
    public static ScriptCompileResult Compile(
        string source, ScriptVerbs verbs, IReadOnlyDictionary<string, int>? objectNames = null,
        IReadOnlyDictionary<string, int>? aiNames = null, IReadOnlyDictionary<string, int>? volumeNames = null,
        IReadOnlyDictionary<string, int>? flagNames = null, IReadOnlyDictionary<string, int>? messageNames = null,
        IReadOnlyDictionary<string, int>? navpointNames = null, IReadOnlyDictionary<string, int>? soundNames = null,
        bool collectsReferences = false, IReadOnlyDictionary<string, int>? cameraNames = null,
        IReadOnlyDictionary<string, int>? titleNames = null, IReadOnlyDictionary<string, int>? graphNames = null,
        IReadOnlyDictionary<string, int>? conversationNames = null, IReadOnlyDictionary<string, int>? deviceGroupNames = null,
        IReadOnlyDictionary<string, int>? loopingNames = null, IReadOnlyDictionary<string, int>? recordingNames = null,
        IReadOnlyDictionary<string, int>? damageNames = null, IReadOnlyDictionary<string, int>? effectNames = null)
    {
        var errors = new List<ScriptError>();
        ScriptProgram? program = null;
        var compiler = new ScriptCompiler(
            verbs, Keep(objectNames), Keep(aiNames), Keep(volumeNames), Keep(flagNames), Keep(messageNames),
            navpointNames is null ? ImmutableDictionary<string, int>.Empty.Add(Tags.NavpointType.Default, 0) : Keep(navpointNames),
            Keep(soundNames), collectsReferences, Keep(cameraNames), Keep(titleNames), Keep(graphNames), Keep(conversationNames),
            Keep(deviceGroupNames), Keep(loopingNames), Keep(recordingNames), Keep(damageNames), Keep(effectNames));
        Collect(errors, () => program = compiler.CompileFile(source, errors));
        return new ScriptCompileResult(
            errors.Count == 0 ? program : null, [.. errors.OrderBy(error => error.Line)]);
    }

    private static ImmutableDictionary<string, int> Keep(IReadOnlyDictionary<string, int>? names) =>
        names?.ToImmutableDictionary() ?? ImmutableDictionary<string, int>.Empty;

    /// <summary>
    /// Compiles one console expression. The result is a copy of the program with
    /// the expression added, so the program itself stays unchanged.
    /// </summary>
    /// <param name="root">The node to run, if there were no errors.</param>
    internal static ScriptCompileResult CompileExpression(string source, ScriptProgram program, out int root)
    {
        root = -1;
        try
        {
            List<Syntax> items = ScriptParser.Parse(source);
            if (items.Count != 1)
            {
                throw new ScriptErrorException(1, "Enter one expression at a time.");
            }

            var compiler = new ScriptCompiler(
                program.Verbs, program.ObjectNames, program.AiNames, program.VolumeNames, program.FlagNames,
                program.MessageNames, program.NavpointNames, program.SoundNames, collectsReferences: false,
                program.CameraNames, program.TitleNames, program.GraphNames, program.ConversationNames, program.DeviceGroupNames,
                program.LoopingNames, program.RecordingNames, program.DamageNames, program.EffectNames);
            compiler.LoadFrom(program);
            root = compiler.Expression(items[0]);
            return new ScriptCompileResult(compiler.Build(program.Fingerprint), []);
        }
        catch (ScriptErrorException exception)
        {
            return new ScriptCompileResult(null, [exception.Error]);
        }
    }

    private ScriptProgram Build(ulong fingerprint) =>
        new([.. _nodes], [.. _strings], [.. _globals], [.. _scripts], _verbs, _objectNames, _aiNames, _volumeNames, _flagNames,
            _messageNames, _navpointNames, _soundNames.ToImmutableDictionary(), _cameraNames, _titleNames,
            _graphNames.ToImmutableDictionary(), _conversationNames, _deviceGroupNames, _loopingNames.ToImmutableDictionary(), _recordingNames,
            _damageNames.ToImmutableDictionary(), _effectNames.ToImmutableDictionary(), fingerprint);

    private void LoadFrom(ScriptProgram program)
    {
        _nodes.AddRange(program.Nodes);
        foreach (string text in program.Strings)
        {
            InternString(text);
        }

        foreach (ScriptGlobal global in program.Globals)
        {
            _globalIndex.Add(global.Name, _globals.Count);
            _globals.Add(global);
        }

        foreach (ScriptInfo script in program.Scripts)
        {
            _scriptIndex.Add(script.Name, _scripts.Count);
            _scripts.Add(script);
        }
    }

    // ---- Declarations ----

    private ScriptProgram CompileFile(string source, List<ScriptError> errors)
    {
        List<Syntax> forms = ScriptParser.Parse(source);

        // Scripts can call each other in any order, so every script name is
        // declared before any body is compiled. Globals compile in file order.
        var bodies = new List<(int Script, ArraySegment<Syntax> Body)>();
        foreach (Syntax form in forms)
        {
            Collect(errors, () =>
            {
                if (IsForm(form, "script"))
                {
                    bodies.Add(DeclareScript(form));
                }
                else if (!IsForm(form, "global"))
                {
                    throw new ScriptErrorException(form.Line, "Only (global ...) and (script ...) can appear here.");
                }
            });
        }

        foreach (Syntax form in forms.Where(form => IsForm(form, "global")))
        {
            Collect(errors, () => DeclareGlobal(form));
        }

        foreach ((int index, ArraySegment<Syntax> body) in bodies)
        {
            Collect(errors, () =>
            {
                ScriptInfo script = _scripts[index];
                _scripts[index] = script with { Root = Body(body, script.ReturnType, script.Line) };
            });
        }

        var identity = new StringBuilder(source);
        foreach (ScriptVerb verb in _verbs.All)
        {
            identity.Append('\0').Append(verb.ReturnType).Append(verb.Usage);
        }

        foreach ((string name, int number) in _objectNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('=').Append(number);
        }

        foreach ((string name, int number) in _aiNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append(':').Append(number);
        }

        foreach ((string name, int number) in _volumeNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('#').Append(number);
        }

        foreach ((string name, int number) in _flagNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('@').Append(number);
        }

        foreach ((string name, int number) in _messageNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('"').Append(number);
        }

        foreach ((string name, int number) in _navpointNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('^').Append(number);
        }

        foreach ((string name, int number) in _soundNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('~').Append(number);
        }

        foreach ((string name, int number) in _cameraNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('%').Append(number);
        }

        foreach ((string name, int number) in _titleNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('&').Append(number);
        }

        foreach ((string name, int number) in _graphNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('$').Append(number);
        }

        foreach ((string name, int number) in _conversationNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('!').Append(number);
        }

        foreach ((string name, int number) in _deviceGroupNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('~').Append(number);
        }

        foreach ((string name, int number) in _recordingNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('%').Append(number);
        }

        foreach ((string name, int number) in _loopingNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('^').Append(number);
        }

        foreach ((string name, int number) in _damageNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('+').Append(number);
        }

        foreach ((string name, int number) in _effectNames.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            identity.Append('\0').Append(name).Append('*').Append(number);
        }

        return Build(StateHash.Compute(Encoding.UTF8.GetBytes(identity.ToString())));
    }

    /// <summary>Records an error and carries on, so one mistake doesn't hide the rest.</summary>
    private static void Collect(List<ScriptError> errors, Action compile)
    {
        try
        {
            compile();
        }
        catch (ScriptErrorException exception)
        {
            errors.Add(exception.Error);
        }
    }

    private static bool IsForm(Syntax syntax, string name) =>
        syntax is { Kind: SyntaxKind.List, Items: [{ Kind: SyntaxKind.Symbol } head, ..] } && head.Text == name;

    private void DeclareGlobal(Syntax form)
    {
        if (form.Items.Count != 4)
        {
            throw Usage(form.Line, "global");
        }

        ScriptType type = TypeName(form.Items[1]);
        if (type == ScriptType.Void)
        {
            throw new ScriptErrorException(form.Line, "A global cannot be void.");
        }

        string name = NewName(form.Items[2]);
        if (_globals.Count == ScriptLimits.Globals)
        {
            throw new ScriptErrorException(form.Line, $"There are more than {ScriptLimits.Globals} globals.");
        }

        int initializer = Expression(form.Items[3], type);
        _globalIndex.Add(name, _globals.Count);
        _globals.Add(new ScriptGlobal(name, type, initializer, form.Line));
    }

    private (int Script, ArraySegment<Syntax> Body) DeclareScript(Syntax form)
    {
        List<Syntax> items = form.Items;
        if (items.Count < 4)
        {
            throw Usage(form.Line, "script");
        }

        ScriptKind kind = items[1].Text switch
        {
            "startup" => ScriptKind.Startup,
            "dormant" => ScriptKind.Dormant,
            "continuous" => ScriptKind.Continuous,
            "static" => ScriptKind.Static,
            _ => throw new ScriptErrorException(
                items[1].Line, "The script kind must be startup, dormant, continuous or static."),
        };

        bool isStatic = kind == ScriptKind.Static;
        int nameAt = isStatic ? 3 : 2;
        if (items.Count <= nameAt + 1)
        {
            throw Usage(form.Line, "script");
        }

        ScriptType type = isStatic ? TypeName(items[2]) : ScriptType.Void;
        string name = NewName(items[nameAt]);
        int thread = isStatic ? -1 : _scripts.Count(script => script.Thread >= 0);
        if (thread == ScriptLimits.RunningScripts)
        {
            throw new ScriptErrorException(
                form.Line, $"There are more than {ScriptLimits.RunningScripts} scripts that run on their own.");
        }

        int index = _scripts.Count;
        _scriptIndex.Add(name, index);
        _scripts.Add(new ScriptInfo(name, kind, type, thread, -1, form.Line));
        return (index, Slice(items, nameAt + 1));
    }

    private string NewName(Syntax syntax)
    {
        if (syntax.Kind != SyntaxKind.Symbol)
        {
            throw new ScriptErrorException(syntax.Line, "Expected a name here.");
        }

        string name = syntax.Text;
        if (ScriptLanguage.IsReserved(name)
            || _verbs.TryFind(name, out _)
            || _globalIndex.ContainsKey(name)
            || _scriptIndex.ContainsKey(name))
        {
            throw new ScriptErrorException(syntax.Line, $"The name '{name}' is already in use.");
        }

        return name;
    }

    private static ScriptType TypeName(Syntax syntax) => syntax.Text switch
    {
        "void" => ScriptType.Void,
        "boolean" => ScriptType.Boolean,
        "short" => ScriptType.Short,
        "long" => ScriptType.Long,
        "real" => ScriptType.Real,
        "string" => ScriptType.String,
        "object" => ScriptType.Object,
        "object_list" => ScriptType.ObjectList,
        _ => throw new ScriptErrorException(
            syntax.Line, "The type must be void, boolean, short, long, real, string, object or object_list."),
    };

    // ---- Expressions ----

    private int Expression(Syntax syntax, ScriptType type) => type switch
    {
        ScriptType.ObjectName => ObjectName(syntax),
        ScriptType.Ai => AiName(syntax),
        ScriptType.TriggerVolume => PlaceName(syntax, _volumeNames, type, "trigger volume"),
        ScriptType.CutsceneFlag => PlaceName(syntax, _flagNames, type, "cutscene flag"),
        ScriptType.HudMessage => PlaceName(syntax, _messageNames, type, "message"),
        ScriptType.Navpoint => PlaceName(syntax, _navpointNames, type, "kind of navpoint"),
        ScriptType.Sound => TagName(syntax, _soundNames, type, "sound", "sound/effects/explosion"),
        ScriptType.AnimationGraph => TagName(syntax, _graphNames, type, "animation graph", "objects/characters/trooper/trooper"),
        ScriptType.LoopingSound => TagName(syntax, _loopingNames, type, "looping sound", "sound/music/yard"),
        ScriptType.DamageEffect => TagName(syntax, _damageNames, type, "damage effect", "objects/weapons/grenade/frag"),
        ScriptType.Effect => TagName(syntax, _effectNames, type, "effect", "effects/explosion"),
        ScriptType.Team => TeamName(syntax),
        ScriptType.CameraPoint => PlaceName(syntax, _cameraNames, type, "camera point"),
        ScriptType.CutsceneTitle => PlaceName(syntax, _titleNames, type, "cutscene title"),
        ScriptType.Conversation => PlaceName(syntax, _conversationNames, type, "conversation"),
        ScriptType.DeviceGroup => PlaceName(syntax, _deviceGroupNames, type, "device group"),
        ScriptType.HudCorner => CornerName(syntax),
        ScriptType.Recording => PlaceName(syntax, _recordingNames, type, "recording"),

        // The empty list needs no list, so it is written straight in.
        ScriptType.ObjectList when IsNone(syntax) => Literal(ScriptValue.FromList(default), syntax.Line),

        ScriptType.Object or ScriptType.ObjectList when syntax.Kind == SyntaxKind.String => ObjectName(syntax),

        // A name where an object is expected means the object made from it. A global of that name comes first.
        ScriptType.Object or ScriptType.ObjectList when syntax.Kind == SyntaxKind.Symbol
            && !_globalIndex.ContainsKey(syntax.Text) && !IsNone(syntax) =>
            Convert(ObjectName(syntax), type, syntax.Line),
        _ => Convert(Expression(syntax), type, syntax.Line),
    };

    /// <summary>A side is only a side where one is expected, so that its words stay free for names everywhere else.</summary>
    private int TeamName(Syntax syntax) =>
        syntax.Kind == SyntaxKind.Symbol && Enum.TryParse(syntax.Text, ignoreCase: true, out Tags.Team team) && team != Tags.Team.None
            && syntax.Text == team.ToString().ToLowerInvariant()
            ? Literal(new ScriptValue((int)team, ScriptType.Team), syntax.Line)
            : throw new ScriptErrorException(syntax.Line, "Expected a side: player, ally, enemy, outsider or guardian.");

    /// <summary>A corner is only a corner where one is expected, like a side.</summary>
    private int CornerName(Syntax syntax) => (syntax.Kind == SyntaxKind.Symbol ? syntax.Text : "") switch
    {
        "top_left" => Literal(new ScriptValue((int)Objects.HudCorner.TopLeft, ScriptType.HudCorner), syntax.Line),
        "top_right" => Literal(new ScriptValue((int)Objects.HudCorner.TopRight, ScriptType.HudCorner), syntax.Line),
        "bottom_left" => Literal(new ScriptValue((int)Objects.HudCorner.BottomLeft, ScriptType.HudCorner), syntax.Line),
        "bottom_right" => Literal(new ScriptValue((int)Objects.HudCorner.BottomRight, ScriptType.HudCorner), syntax.Line),
        "center" => Literal(new ScriptValue((int)Objects.HudCorner.Center, ScriptType.HudCorner), syntax.Line),
        _ => throw new ScriptErrorException(syntax.Line, "Expected a corner of the screen: top_left, top_right, bottom_left, bottom_right or center."),
    };

    private static bool IsNone(Syntax syntax) => syntax is { Kind: SyntaxKind.Symbol, Text: "none" };

    private int PlaceName(Syntax syntax, ImmutableDictionary<string, int> names, ScriptType type, string kind) =>
        syntax.Kind == SyntaxKind.Symbol && names.TryGetValue(syntax.Text, out int number)
            ? Literal(new ScriptValue(number, type), syntax.Line)
            : throw new ScriptErrorException(syntax.Line, syntax.Kind == SyntaxKind.Symbol
                ? $"There is no {kind} called '{syntax.Text}' in this level."
                : $"Expected the name of a {kind}, without quotes.");

    /// <summary>
    /// A tag named by its path in quotes, without its type. Unlike the level's other
    /// names, these can be added to while compiling: see <see cref="Compile"/>.
    /// </summary>
    private int TagName(Syntax syntax, Dictionary<string, int> names, ScriptType type, string kind, string example)
    {
        if (syntax.Kind != SyntaxKind.String)
        {
            throw new ScriptErrorException(syntax.Line, $"Expected the path of {Describe(type)} in quotes, such as \"{example}\".");
        }

        if (!names.TryGetValue(syntax.Text, out int number))
        {
            if (!_collectsReferences)
            {
                throw new ScriptErrorException(
                    syntax.Line, $"'{syntax.Text}' is not one of the {kind}s this level's script names. Import the script again to add it.");
            }

            number = names.Count;
            names.Add(syntax.Text, number);
        }

        return Literal(new ScriptValue(number, type), syntax.Line);
    }

    private int AiName(Syntax syntax) =>
        syntax.Kind == SyntaxKind.Symbol && _aiNames.TryGetValue(syntax.Text, out int number)
            ? Literal(new ScriptValue(number, ScriptType.Ai), syntax.Line)
            : throw new ScriptErrorException(syntax.Line, syntax.Kind == SyntaxKind.Symbol
                ? $"There is no encounter or squad called '{syntax.Text}' in this level. A squad is written like yard/gate."
                : "Expected the name of an encounter or squad, without quotes.");

    private int ObjectName(Syntax syntax) =>
        syntax.Kind == SyntaxKind.Symbol && _objectNames.TryGetValue(syntax.Text, out int number)
            ? Literal(new ScriptValue(number, ScriptType.ObjectName), syntax.Line)
            : throw new ScriptErrorException(syntax.Line, syntax.Kind == SyntaxKind.Symbol
                ? $"There is no object called '{syntax.Text}' in this level."
                : "Expected the name of an object, without quotes.");

    private int Expression(Syntax syntax)
    {
        switch (syntax.Kind)
        {
            case SyntaxKind.Integer:
                return Literal(ScriptValue.FromLong(syntax.Integer), syntax.Line);
            case SyntaxKind.Real:
                return Literal(ScriptValue.FromReal(syntax.Real), syntax.Line);
            case SyntaxKind.String:
                return Literal(new ScriptValue(InternString(syntax.Text), ScriptType.String), syntax.Line);
            case SyntaxKind.Symbol when syntax.Text is "true" or "false":
                return Literal(ScriptValue.FromBoolean(syntax.Text == "true"), syntax.Line);
            case SyntaxKind.Symbol when IsNone(syntax):
                return Literal(ScriptValue.FromObject(default), syntax.Line);
            case SyntaxKind.Symbol when !_globalIndex.ContainsKey(syntax.Text)
                && Enum.TryParse(syntax.Text, ignoreCase: true, out Tags.Difficulty difficulty)
                && syntax.Text == difficulty.ToString().ToLowerInvariant():
                return Literal(new ScriptValue((int)difficulty, ScriptType.Difficulty), syntax.Line);
            case SyntaxKind.Symbol:
                int global = FindGlobal(syntax);
                return Add(NodeKind.Global, _globals[global].Type, global, syntax.Line);
            default:
                return Call(syntax);
        }
    }

    private int[] Expressions(IEnumerable<Syntax> items) => [.. items.Select(item => Expression(item))];

    private int Call(Syntax syntax)
    {
        if (syntax.Items is not [{ Kind: SyntaxKind.Symbol } head, ..])
        {
            throw new ScriptErrorException(syntax.Line, "Expected a name after '('.");
        }

        string name = head.Text;
        int line = syntax.Line;
        ArraySegment<Syntax> arguments = Slice(syntax.Items, 1);
        if (ScriptLanguage.IsReserved(name))
        {
            return Form(name, arguments, line);
        }

        if (_scriptIndex.TryGetValue(name, out int index))
        {
            if (_scripts[index].Kind != ScriptKind.Static)
            {
                throw new ScriptErrorException(
                    line, $"'{name}' is not a static script, so it cannot be called. Use (wake {name}).");
            }

            if (arguments.Count > 0)
            {
                throw new ScriptErrorException(line, $"'{name}' is a script, and scripts do not take arguments.");
            }

            return Add(NodeKind.CallScript, _scripts[index].ReturnType, index, line);
        }

        if (_verbs.TryFind(name, out int verbIndex))
        {
            ScriptVerb verb = _verbs.All[verbIndex];
            if (arguments.Count != verb.Parameters.Length)
            {
                throw new ScriptErrorException(line, $"Wrong number of arguments. Usage: {verb.Usage}");
            }

            var children = new int[arguments.Count];
            for (int i = 0; i < children.Length; i++)
            {
                children[i] = Expression(arguments[i], verb.Parameters[i]);
            }

            return Add(NodeKind.CallVerb, verb.ReturnType, verbIndex, line, children);
        }

        throw new ScriptErrorException(line, _globalIndex.ContainsKey(name)
            ? $"'{name}' is a variable. Write it without parentheses."
            : $"There is no function or static script called '{name}'.");
    }

    private int Form(string name, ArraySegment<Syntax> arguments, int line)
    {
        int count = arguments.Count;
        switch (name)
        {
            case "global" or "script":
                throw new ScriptErrorException(line, $"({name} ...) can only appear at the top level of a script file.");
            case "true" or "false":
                throw new ScriptErrorException(line, $"Write {name} without parentheses.");
            case "begin":
                Require(count >= 1);
                return Body(arguments, null, line);
            case "begin_random":
                Require(count >= 1);
                if (count > ScriptLimits.RandomBranches)
                {
                    throw new ScriptErrorException(
                        line, $"begin_random can hold at most {ScriptLimits.RandomBranches} expressions.");
                }

                return Add(NodeKind.BeginRandom, ScriptType.Void, count, line, Expressions(arguments));
            case "if":
                Require(count is 2 or 3);
                return If(
                    Expression(arguments[0], ScriptType.Boolean),
                    Expression(arguments[1]),
                    count == 3 ? Expression(arguments[2]) : -1,
                    line);
            case "cond":
                Require(count >= 1);
                return Cond(arguments);
            case "set":
                Require(count == 2);
                int global = FindGlobal(arguments[0]);
                ScriptType type = _globals[global].Type;
                return Add(NodeKind.Set, type, global, line, Expression(arguments[1], type));
            case "and" or "or":
                Require(count >= 2);
                int[] tests = [.. arguments.Select(argument => Expression(argument, ScriptType.Boolean))];
                return Add(name == "and" ? NodeKind.And : NodeKind.Or, ScriptType.Boolean, 0, line, tests);
            case "sleep":
                Require(count is 1 or 2);
                return Add(NodeKind.Sleep, ScriptType.Void, count == 2 ? FindThread(arguments[1]) : -1, line,
                    Expression(arguments[0], ScriptType.Long));
            case "sleep_forever":
                Require(count <= 1);
                return Add(NodeKind.SleepForever, ScriptType.Void, count == 1 ? FindThread(arguments[0]) : -1, line);
            case "sleep_until":
                Require(count is >= 1 and <= 3);
                int interval = count >= 2
                    ? Expression(arguments[1], ScriptType.Long)
                    : Literal(ScriptValue.FromLong(EngineInfo.TicksPerSecond), line);
                int timeout = count == 3
                    ? Expression(arguments[2], ScriptType.Long)
                    : Literal(ScriptValue.FromLong(-1), line);
                // The condition goes last, because it is the part that repeats.
                return Add(NodeKind.SleepUntil, ScriptType.Boolean, 0, line,
                    interval, timeout, Expression(arguments[0], ScriptType.Boolean));
            case "wake":
                Require(count == 1);
                return Add(NodeKind.Wake, ScriptType.Void, FindThread(arguments[0]), line);
            default:
                return Operator(name, arguments, line);
        }

        void Require(bool valid)
        {
            if (!valid)
            {
                throw Usage(line, name);
            }
        }
    }

    private int Operator(string name, ArraySegment<Syntax> arguments, int line)
    {
        (ScriptOperator op, int least, int most) = name switch
        {
            "+" => (ScriptOperator.Add, 2, ScriptLimits.Arguments),
            "-" => (ScriptOperator.Subtract, 1, 2),
            "*" => (ScriptOperator.Multiply, 2, ScriptLimits.Arguments),
            "/" => (ScriptOperator.Divide, 2, 2),
            "min" => (ScriptOperator.Min, 2, ScriptLimits.Arguments),
            "max" => (ScriptOperator.Max, 2, ScriptLimits.Arguments),
            "=" => (ScriptOperator.Equal, 2, 2),
            "!=" => (ScriptOperator.NotEqual, 2, 2),
            "<" => (ScriptOperator.Less, 2, 2),
            ">" => (ScriptOperator.Greater, 2, 2),
            "<=" => (ScriptOperator.LessOrEqual, 2, 2),
            ">=" => (ScriptOperator.GreaterOrEqual, 2, 2),
            "not" => (ScriptOperator.Not, 1, 1),
            _ => throw new InvalidOperationException($"The form '{name}' is listed but not implemented."),
        };
        if (arguments.Count < least || arguments.Count > most)
        {
            throw Usage(line, name);
        }

        int[] children = Expressions(arguments);
        ScriptType first = _nodes[children[0]].Type;
        ScriptType operand;
        if (op == ScriptOperator.Not)
        {
            operand = ScriptType.Boolean;
        }
        else if (op is ScriptOperator.Equal or ScriptOperator.NotEqual && !IsNumber(first))
        {
            operand = first != ScriptType.Void
                ? first
                : throw new ScriptErrorException(line, "This has no value to compare.");
        }
        else
        {
            // Whole numbers stay exact. One real makes the whole operation real.
            bool real = op == ScriptOperator.Divide || children.Any(child => _nodes[child].Type == ScriptType.Real);
            operand = real ? ScriptType.Real : ScriptType.Long;
        }

        for (int i = 0; i < children.Length; i++)
        {
            children[i] = Convert(children[i], operand, arguments[i].Line);
        }

        return Add(
            NodeKind.Operator, op >= ScriptOperator.Equal ? ScriptType.Boolean : operand, (int)op, line, children);
    }

    /// <param name="type">The type the last expression must have, or null to keep its own.</param>
    private int Body(ArraySegment<Syntax> expressions, ScriptType? type, int line)
    {
        int[] children = Expressions(expressions);
        if (type is ScriptType required)
        {
            children[^1] = Convert(children[^1], required, expressions[^1].Line);
        }

        return Add(NodeKind.Begin, type ?? _nodes[children[^1]].Type, 0, line, children);
    }

    private int If(int condition, int then, int otherwise, int line)
    {
        if (otherwise < 0)
        {
            return Add(NodeKind.If, ScriptType.Void, 0, line, condition, then);
        }

        ScriptType a = _nodes[then].Type;
        ScriptType b = _nodes[otherwise].Type;
        ScriptType type = a == b ? a
            : !IsNumber(a) || !IsNumber(b) ? ScriptType.Void
            : a == ScriptType.Real || b == ScriptType.Real ? ScriptType.Real
            : ScriptType.Long;
        return Add(NodeKind.If, type, 0, line, condition, Convert(then, type, line), Convert(otherwise, type, line));
    }

    /// <summary>A cond is a chain of ifs, built from the last clause back.</summary>
    private int Cond(ArraySegment<Syntax> clauses)
    {
        int chain = -1;
        for (int i = clauses.Count - 1; i >= 0; i--)
        {
            Syntax clause = clauses[i];
            if (clause.Kind != SyntaxKind.List || clause.Items.Count < 2)
            {
                throw Usage(clause.Line, "cond");
            }

            int body = Body(Slice(clause.Items, 1), null, clause.Line);
            bool isOtherwise = i == clauses.Count - 1
                && clause.Items[0] is { Kind: SyntaxKind.Symbol, Text: "true" };
            chain = isOtherwise
                ? body
                : If(Expression(clause.Items[0], ScriptType.Boolean), body, chain, clause.Line);
        }

        return chain;
    }

    // ---- Helpers ----

    private int FindGlobal(Syntax syntax)
    {
        if (syntax.Kind == SyntaxKind.Symbol && _globalIndex.TryGetValue(syntax.Text, out int index))
        {
            return index;
        }

        throw new ScriptErrorException(syntax.Line, _scriptIndex.ContainsKey(syntax.Text)
            ? $"'{syntax.Text}' is a script, not a variable."
            : $"There is no global called '{syntax.Text}' at this point.");
    }

    /// <summary>Finds a script that runs on its own, and so can sleep or be woken.</summary>
    private int FindThread(Syntax syntax)
    {
        if (syntax.Kind != SyntaxKind.Symbol || !_scriptIndex.TryGetValue(syntax.Text, out int index))
        {
            throw new ScriptErrorException(syntax.Line, $"There is no script called '{syntax.Text}'.");
        }

        int thread = _scripts[index].Thread;
        return thread >= 0
            ? thread
            : throw new ScriptErrorException(
                syntax.Line, $"'{syntax.Text}' is a static script. It cannot sleep or be woken by name.");
    }

    private int Convert(int node, ScriptType type, int line)
    {
        ScriptType from = _nodes[node].Type;
        if (from == type || type == ScriptType.Void || (type == ScriptType.Any && from != ScriptType.Void))
        {
            return node;
        }

        // These need the running level, so they are never worked out here.
        if (type is ScriptType.Object or ScriptType.ObjectList && from is ScriptType.ObjectName or ScriptType.Object)
        {
            return Add(NodeKind.Convert, type, 0, line, node);
        }

        if (!IsNumber(from) || !IsNumber(type))
        {
            string expected = type == ScriptType.Any ? "a value" : Describe(type);
            throw new ScriptErrorException(line, from == ScriptType.Void
                ? $"Expected {expected}, but this has no value."
                : $"Expected {expected}, but this is {Describe(from)}.");
        }

        if (_nodes[node].Kind != NodeKind.Literal)
        {
            return Add(NodeKind.Convert, type, 0, line, node);
        }

        var literal = new ScriptValue(_nodes[node].Value, from);
        if (type == ScriptType.Short && from == ScriptType.Long && literal.AsInteger != (short)literal.AsInteger)
        {
            throw new ScriptErrorException(line, $"{literal.AsInteger} does not fit in a short.");
        }

        return Literal(literal.ConvertTo(type), line);
    }

    /// <summary>What a type is called in a message, with "a" or "an" in front.</summary>
    private static string Describe(ScriptType type) => type switch
    {
        ScriptType.ObjectName => "an object name",
        ScriptType.Ai => "an encounter or squad",
        ScriptType.Object => "an object",
        ScriptType.ObjectList => "a list of objects",
        ScriptType.TriggerVolume => "a trigger volume",
        ScriptType.CutsceneFlag => "a cutscene flag",
        ScriptType.Difficulty => "a difficulty",
        ScriptType.HudMessage => "a message",
        ScriptType.Navpoint => "a kind of navpoint",
        ScriptType.Sound => "a sound",
        ScriptType.AnimationGraph => "an animation graph",
        ScriptType.Team => "a side",
        ScriptType.CameraPoint => "a camera point",
        ScriptType.CutsceneTitle => "a cutscene title",
        ScriptType.Conversation => "a conversation",
        ScriptType.DeviceGroup => "a device group",
        ScriptType.HudCorner => "a corner of the screen",
        ScriptType.Recording => "a recording",
        ScriptType.LoopingSound => "a looping sound",
        ScriptType.DamageEffect => "a damage effect",
        ScriptType.Effect => "an effect",
        _ => $"a {type.ToString().ToLowerInvariant()}",
    };

    private static bool IsNumber(ScriptType type) => type is ScriptType.Short or ScriptType.Long or ScriptType.Real;

    private static ScriptErrorException Usage(int line, string name) =>
        new(line, $"Usage: {ScriptLanguage.Forms.First(form => form.Name == name).Usage}");

    private static ArraySegment<Syntax> Slice(List<Syntax> items, int start) =>
        new ArraySegment<Syntax>([.. items])[start..];

    private int InternString(string text)
    {
        if (!_stringIndex.TryGetValue(text, out int index))
        {
            index = _strings.Count;
            _stringIndex.Add(text, index);
            _strings.Add(text);
        }

        return index;
    }

    private int Literal(ScriptValue value, int line) => Add(NodeKind.Literal, value.Type, value.Bits, line);

    private int Add(NodeKind kind, ScriptType type, int value, int line, params ReadOnlySpan<int> children)
    {
        for (int i = 0; i < children.Length - 1; i++)
        {
            _nodes[children[i]] = _nodes[children[i]] with { Next = children[i + 1] };
        }

        _nodes.Add(new ScriptNode(kind, type, value, children.IsEmpty ? -1 : children[0], -1, line));
        return _nodes.Count - 1;
    }
}
