using System.Collections.Immutable;

namespace Engine.Core.Scripting;

public sealed record ScriptReferenceEntry(string Name, string Usage, string Help);

/// <summary>The words built into the language itself, as opposed to verbs.</summary>
public static class ScriptLanguage
{
    public static ImmutableArray<ScriptReferenceEntry> Forms { get; } =
    [
        new("global", "(global <type> <name> <value>)", "Top level only. Declares a variable every script can use."),
        new("script", "(script <kind> [type] <name> <body...>)",
            "Top level only. The kind is startup, dormant, continuous or static; only static scripts have a type."),
        new("begin", "(begin <expression...>)", "Runs each expression in order and returns the last one's value."),
        new("begin_random", "(begin_random <expression...>)", "Runs every expression once, in random order."),
        new("if", "(if <condition> <then> [else])", "Runs one of two expressions."),
        new("cond", "(cond (<condition> <body...>)...)",
            "Runs the body of the first true condition. Use true as the last condition for an 'otherwise'."),
        new("set", "(set <global> <value>)", "Changes a global."),
        new("and", "(and <boolean...>)", "True if all are true. Stops at the first false one."),
        new("or", "(or <boolean...>)", "True if any is true. Stops at the first true one."),
        new("not", "(not <boolean>)", "Swaps true and false."),
        new("+", "(+ <number...>)", "Adds."),
        new("-", "(- <number> [number])", "Subtracts, or negates a single number."),
        new("*", "(* <number...>)", "Multiplies."),
        new("/", "(/ <number> <number>)", "Divides. The result is always a real."),
        new("min", "(min <number...>)", "The smallest."),
        new("max", "(max <number...>)", "The largest."),
        new("=", "(= <a> <b>)", "True if equal."),
        new("!=", "(!= <a> <b>)", "True if not equal."),
        new("<", "(< <number> <number>)", "True if the first is smaller."),
        new(">", "(> <number> <number>)", "True if the first is larger."),
        new("<=", "(<= <number> <number>)", "True if the first is smaller or equal."),
        new(">=", "(>= <number> <number>)", "True if the first is larger or equal."),
        new("sleep", "(sleep <ticks> [script])", "Pauses this script, or another one. A negative time means forever."),
        new("sleep_forever", "(sleep_forever [script])", "Pauses this script, or another one, until something wakes it."),
        new("sleep_until", "(sleep_until <condition> [interval] [timeout])",
            "Pauses until the condition is true, testing every interval ticks (default: one second). Returns false if it timed out."),
        new("wake", "(wake <script>)", "Starts a dormant script, or wakes a sleeping one, on the next tick."),
    ];

    private static readonly ImmutableHashSet<string> Reserved = [.. Forms.Select(form => form.Name), "true", "false", "none"];

    public static bool IsReserved(string name) => Reserved.Contains(name);

    /// <summary>Everything a script can use, generated from the tables the compiler reads.</summary>
    public static IEnumerable<ScriptReferenceEntry> Reference(ScriptVerbs verbs) =>
        Forms.Concat(verbs.All.OrderBy(verb => verb.Name, StringComparer.Ordinal)
            .Select(verb => new ScriptReferenceEntry(verb.Name, verb.Usage, verb.Help)));
}
