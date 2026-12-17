using System.Numerics;

namespace Engine.Core.Scripting;

/// <summary>The arithmetic and comparison operators. The compiler has already matched up the types.</summary>
internal static class ScriptMath
{
    /// <returns>An error, or null.</returns>
    public static string? Apply(ScriptOperator op, ReadOnlySpan<ScriptValue> arguments, out ScriptValue result)
    {
        result = default;
        ScriptValue first = arguments[0];
        if (op == ScriptOperator.Not)
        {
            result = ScriptValue.FromBoolean(!first.AsBoolean);
        }
        else if (op >= ScriptOperator.Equal)
        {
            result = ScriptValue.FromBoolean(first.Type == ScriptType.Real
                ? Compare(op, first.AsReal, arguments[1].AsReal)
                : Compare(op, first.Bits, arguments[1].Bits));
        }
        else if (first.Type == ScriptType.Real)
        {
            if (op == ScriptOperator.Divide && arguments[1].AsReal == 0)
            {
                return "Cannot divide by zero.";
            }

            result = ScriptValue.FromReal(ApplyReal(op, arguments));
        }
        else
        {
            result = ScriptValue.FromLong(ApplyLong(op, arguments));
        }

        return null;
    }

    private static float ApplyReal(ScriptOperator op, ReadOnlySpan<ScriptValue> arguments)
    {
        float total = arguments[0].AsReal;
        if (op == ScriptOperator.Subtract && arguments.Length == 1)
        {
            return -total;
        }

        foreach (ScriptValue argument in arguments[1..])
        {
            float value = argument.AsReal;
            total = op switch
            {
                ScriptOperator.Add => total + value,
                ScriptOperator.Subtract => total - value,
                ScriptOperator.Multiply => total * value,
                ScriptOperator.Divide => total / value,
                ScriptOperator.Min => MathF.Min(total, value),
                _ => MathF.Max(total, value),
            };
        }

        return total;
    }

    /// <summary>Results too big for a long wrap around, the same way every time.</summary>
    private static int ApplyLong(ScriptOperator op, ReadOnlySpan<ScriptValue> arguments)
    {
        int total = arguments[0].AsInteger;
        if (op == ScriptOperator.Subtract && arguments.Length == 1)
        {
            return unchecked(-total);
        }

        foreach (ScriptValue argument in arguments[1..])
        {
            int value = argument.AsInteger;
            total = op switch
            {
                ScriptOperator.Add => unchecked(total + value),
                ScriptOperator.Subtract => unchecked(total - value),
                ScriptOperator.Multiply => unchecked(total * value),
                ScriptOperator.Min => Math.Min(total, value),
                _ => Math.Max(total, value),
            };
        }

        return total;
    }

    private static bool Compare<T>(ScriptOperator op, T a, T b)
        where T : IComparisonOperators<T, T, bool> => op switch
        {
            ScriptOperator.Equal => a == b,
            ScriptOperator.NotEqual => a != b,
            ScriptOperator.Less => a < b,
            ScriptOperator.Greater => a > b,
            ScriptOperator.LessOrEqual => a <= b,
            _ => a >= b,
        };
}
