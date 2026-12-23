using System.Collections.Immutable;
using Engine.Core.Scripting;

namespace Engine.Core.Actors;

/// <summary>What scripts can do with the level's conversations. The names and meanings are Halo's.</summary>
internal static class ConversationVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("ai_conversation", ScriptType.Boolean, [ScriptType.Conversation],
            "Starts a conversation. False if nobody could be found to take part, or a player is too far away, unless it keeps trying.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Actors.Conversations.Start(arguments[0].Bits))),
        new("ai_conversation_stop", ScriptType.Void, [ScriptType.Conversation], "Stops a conversation that is going, or trying to begin.",
            (context, arguments) =>
            {
                context.World.Actors.Conversations.Stop(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("ai_conversation_advance", ScriptType.Void, [ScriptType.Conversation],
            "Lets a conversation go on past a line that waits to be told.",
            (context, arguments) =>
            {
                context.World.Actors.Conversations.Advance(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("ai_conversation_line", ScriptType.Short, [ScriptType.Conversation],
            "The line a conversation is on, counting from 0, or 999 if it is not going.",
            (context, arguments) => new ScriptValue(context.World.Actors.Conversations.FindLine(arguments[0].Bits), ScriptType.Short)),
        new("ai_conversation_status", ScriptType.Short, [ScriptType.Conversation],
            "How far a conversation has got: 0 not asked for, 1 trying to begin, 2 waiting for someone to come near, 3 playing, "
            + "4 waiting to be told to go on, 5 could not begin, 6 finished, 7 stopped part way.",
            (context, arguments) => new ScriptValue((int)context.World.Actors.Conversations.FindStatus(arguments[0].Bits), ScriptType.Short)),
    ];
}
