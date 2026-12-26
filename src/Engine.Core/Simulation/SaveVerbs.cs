using System.Collections.Immutable;
using Engine.Core.Scripting;

namespace Engine.Core.Simulation;

/// <summary>What scripts can do about checkpoints and how the level ends. The names and meanings are Halo's.</summary>
internal static class SaveVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        Ask("game_save", SaveKind.Soon, "Saves a checkpoint as soon as it is safe, and gives up after 8 seconds."),
        Ask("game_save_no_timeout", SaveKind.WhenSafe, "Saves a checkpoint as soon as it is safe, however long that takes."),
        Ask("game_save_totally_unsafe", SaveKind.Now,
            "Saves a checkpoint at the end of this tick, whatever is happening to the player. Does nothing if they are dead."),
        new("game_save_cancel", ScriptType.Void, [], "Drops a save that is still waiting for a safe moment.",
            (context, arguments) =>
            {
                context.World.Saves.Cancel();
                return ScriptValue.Void;
            }),
        new("game_saving", ScriptType.Boolean, [], "True while a save is waiting for a safe moment.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Saves.IsSaving)),
        new("game_safe_to_save", ScriptType.Boolean, [],
            "True if a save would be made now: the player is alive and on the ground, and has not been hurt, seen or heard lately.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Saves.IsSafe())),
        new("game_revert", ScriptType.Void, [], "Goes back to the last checkpoint at the end of this tick. For testing.",
            (context, arguments) =>
            {
                if (!context.World.Saves.AskToRevert())
                {
                    context.Output.Print("game_revert was ignored, because there is no checkpoint to go back to.");
                }

                return ScriptValue.Void;
            }),
        new("game_reverted", ScriptType.Boolean, [], "True during the first tick after going back to a checkpoint.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Saves.HasReverted)),
        new("game_lost", ScriptType.Void, [],
            "The level cannot be finished any more, so it goes back to the last checkpoint at the end of this tick.",
            (context, arguments) =>
            {
                if (!context.World.Saves.AskToRevert())
                {
                    context.Output.Print("game_lost was ignored, because there is no checkpoint to go back to.");
                }

                return ScriptValue.Void;
            }),
        new("game_won", ScriptType.Void, [], "Ends the level as won, as in Halo. The game then starts the level its scenario names as the next one, if it names one.",
            (context, arguments) =>
            {
                context.World.Saves.Win();
                return ScriptValue.Void;
            }),
        new("map_reset", ScriptType.Void, [],
            "Starts the level again from the beginning at the end of this tick, with the same seed, as in Halo.",
            (context, arguments) =>
            {
                context.World.Saves.AskToReset();
                return ScriptValue.Void;
            }),
        new("map_name", ScriptType.Void, [ScriptType.String],
            "Asks for another level to be started, by its tag path, such as \"levels/yard\". As in Halo, it is for testing. "
            + "Game starts it and Builder opens it. Anything else says it cannot and carries on.",
            (context, arguments) =>
            {
                context.Output.LoadLevel(context.GetString(arguments[0]));
                return ScriptValue.Void;
            }),
        new("game_difficulty_get", ScriptType.Difficulty, [], "How hard the level is: easy, normal, hard or impossible.",
            (context, arguments) => new ScriptValue((int)context.World.Difficulty, ScriptType.Difficulty)),
        new("game_difficulty_set", ScriptType.Void, [ScriptType.Difficulty],
            "Sets how hard the level will be the next time it starts. It does not change the level that is running.",
            (context, arguments) =>
            {
                context.World.State.WantedDifficulty = arguments[0].Bits;
                return ScriptValue.Void;
            }),
    ];

    private static ScriptVerb Ask(string name, SaveKind kind, string help) => new(name, ScriptType.Void, [], help,
        (context, arguments) =>
        {
            context.World.Saves.Ask(kind);
            return ScriptValue.Void;
        });
}
