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
    /// <summary>Verb parameters only: accepts any type except void.</summary>
    Any,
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

    public bool AsBoolean => Bits != 0;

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

    internal static int Truncate(float value) => value switch
    {
        float.NaN => 0,
        >= int.MaxValue => int.MaxValue,
        <= int.MinValue => int.MinValue,
        _ => (int)value,
    };
}
