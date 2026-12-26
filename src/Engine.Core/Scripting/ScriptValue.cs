using Engine.Core.Simulation;

namespace Engine.Core.Scripting;

public enum ScriptType
{
    /// <summary>No value at all. Used internally for "no result yet".</summary>
    None,
    Void,
    Boolean,
    Short,
    Long,
    Real,
    String,
    /// <summary>An object placed in the level, as an index into its placements. Written as a bare name.</summary>
    ObjectName,
    /// <summary>An encounter, or one squad of one. Written as a bare name: <c>yard</c> or <c>yard/gate</c>.</summary>
    Ai,
    /// <summary>An object that exists, or did: a handle. An object name becomes one wherever one is expected.</summary>
    Object,
    /// <summary>A list of objects, as a handle to one of the script system's lists. An object becomes a list of one.</summary>
    ObjectList,
    /// <summary>A trigger volume of the level, as an index. Written as a bare name.</summary>
    TriggerVolume,
    /// <summary>A cutscene flag of the level, as an index. Written as a bare name.</summary>
    CutsceneFlag,
    /// <summary>How hard the game is: easy, normal, hard or impossible, written as a bare word.</summary>
    Difficulty,
    /// <summary>One of the level's lines of text for the screen, as an index. Written as a bare name.</summary>
    HudMessage,
    /// <summary>A kind of marker that points to a place: 0 for <c>default</c>, then the ones in the level's globals. Written as a bare name.</summary>
    Navpoint,
    /// <summary>One of the sounds the level's script names, as an index into them. Written as its tag's path, in quotes.</summary>
    Sound,
    /// <summary>One of the level's camera points, as an index. Written as a bare name.</summary>
    CameraPoint,
    /// <summary>One of the level's cutscene titles, as an index. Written as a bare name.</summary>
    CutsceneTitle,
    /// <summary>One of the animation graphs the level's script names, as an index into them. Written as its tag's path, in quotes.</summary>
    AnimationGraph,
    /// <summary>A side: player, ally, enemy, outsider or guardian, written as a bare word.</summary>
    Team,
    /// <summary>One of the level's conversations, as an index. Written as a bare name.</summary>
    Conversation,
    /// <summary>One of the level's device groups, as an index. Written as a bare name.</summary>
    DeviceGroup,
    /// <summary>One of the looping sounds the level's script names, as an index. Written as its path in quotes.</summary>
    LoopingSound,
    /// <summary>One of the level's recordings, as an index. Written as a bare name.</summary>
    Recording,
    /// <summary>One of the damage effects the level's script names, as an index. Written as its path in quotes.</summary>
    DamageEffect,
    /// <summary>Verb parameters only: accepts any type except void.</summary>
    Any,
    /// <summary>A corner of the screen: top_left, top_right, bottom_left, bottom_right or center, written as a bare word. Halo's hud_corner.</summary>
    HudCorner,
    /// <summary>One of the effects the level's script names, as an index. Written as its path in quotes.</summary>
    Effect,
}

/// <summary>
/// One script value: 32 bits of data plus its type. Strings are stored as an
/// index into the program's string table, so every value is plain data.
/// </summary>
public readonly record struct ScriptValue(int Bits, ScriptType Type)
{
    public static ScriptValue Void => new(0, ScriptType.Void);

    public static ScriptValue FromBoolean(bool value) => new(value ? 1 : 0, ScriptType.Boolean);

    public static ScriptValue FromLong(int value) => new(value, ScriptType.Long);

    public static ScriptValue FromReal(float value) => new(BitConverter.SingleToInt32Bits(value), ScriptType.Real);

    /// <summary>An object, or with no handle, the object that is nothing.</summary>
    public static ScriptValue FromObject(DatumHandle handle) => new(Pack(handle), ScriptType.Object);

    /// <summary>A list, or with no handle, the empty list.</summary>
    internal static ScriptValue FromList(DatumHandle list) => new(Pack(list), ScriptType.ObjectList);

    public bool AsBoolean => Bits != 0;

    /// <summary>The handle in an object or a list. It may be stale.</summary>
    public DatumHandle AsHandle => new((ushort)Bits, (ushort)(Bits >>> 16));

    /// <summary>The value of a short or long.</summary>
    public int AsInteger => Bits;

    public float AsReal => BitConverter.Int32BitsToSingle(Bits);

    /// <summary>
    /// Converts between number types. Reals drop their fraction, and values that
    /// do not fit become the nearest one that does.
    /// </summary>
    public ScriptValue ConvertTo(ScriptType type)
    {
        if (type == Type)
        {
            return this;
        }

        if (type == ScriptType.Real)
        {
            return FromReal(Bits);
        }

        int integer = Type == ScriptType.Real ? Truncate(AsReal) : Bits;
        return type == ScriptType.Short
            ? new ScriptValue(Math.Clamp(integer, short.MinValue, short.MaxValue), ScriptType.Short)
            : new ScriptValue(integer, type);
    }

    private static int Pack(DatumHandle handle) => handle.Index | handle.Salt << 16;

    internal static int Truncate(float value) => value switch
    {
        float.NaN => 0,
        >= int.MaxValue => int.MaxValue,
        <= int.MinValue => int.MinValue,
        _ => (int)value,
    };
}
