using System.Reflection;
using Engine.Core;

namespace Tests;

/// <summary>Automated checks for the Laws in PROJECT_CONSTITUTION.md.</summary>
public class LawTests
{
    [Fact]
    public void Law3_TickRateIsLockedAt60()
    {
        Assert.Equal(60, EngineInfo.TicksPerSecond);
    }

    [Fact]
    public void Law2_EngineCoreHasNoMutableStaticFields()
    {
        Assert.Empty(FindMutableStatics(typeof(EngineInfo).Assembly.GetTypes()));
    }

    [Fact]
    public void MutableStaticCheck_CatchesFieldsAndAutoProperties()
    {
        Assert.Equal(2, FindMutableStatics([typeof(Offender)]).Count);
    }

    /// <summary>
    /// Finds static fields that can be reassigned. It cannot see a readonly
    /// field whose contents change (such as a static List), so reviews still
    /// need to look for those.
    /// </summary>
    private static List<string> FindMutableStatics(IEnumerable<Type> types)
    {
        const BindingFlags AllStatics = BindingFlags.Static | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        return types
            // Compiler-made types (named like "<>c") cache lambdas in static fields.
            .Where(type => !type.Name.StartsWith('<'))
            .SelectMany(type => type.GetFields(AllStatics))
            .Where(field => !field.IsLiteral && !field.IsInitOnly)
            .Select(field => $"{field.DeclaringType}.{field.Name}")
            .ToList();
    }

    private static class Offender
    {
        public const int AllowedConst = 1;
        public static readonly int AllowedReadonly = 2;
        public static int MutableField = 3;
        public static int MutableProperty { get; set; } = 4;
    }
}
