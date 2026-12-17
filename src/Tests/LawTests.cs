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

    [Fact]
    public void Law3_SimulationCodeNeverUsesClocksOrOtherSourcesOfChance()
    {
        string[] banned =
        [
            "DateTime", "Stopwatch", "Environment.Tick", "Random.Shared", "new Random(", "Guid.NewGuid", "GetHashCode",
            "Parallel.", "Task.Run", "Microsoft.Xna",
        ];
        string source = Path.Combine(Repository.Root, "src", "Engine.Core");
        foreach (string file in new[] { "Actors", "Simulation", "Objects", "Navigation", "Physics", "Scripting" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(source, folder), "*.cs")))
        {
            string text = File.ReadAllText(file);
            Assert.All(banned, word => Assert.False(text.Contains(word, StringComparison.Ordinal), $"{file} uses {word}"));
        }
    }

    /// <summary>The binding has traps that PhysicsSystem knows how to avoid. See Part II of the constitution.</summary>
    [Fact]
    public void OnlyPhysicsSystem_UsesJolt()
    {
        IEnumerable<string> users = Directory
            .EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => Path.GetFileName(file) != "LawTests.cs" && File.ReadAllText(file).Contains("Evergine", StringComparison.Ordinal))
            .Select(file => Path.GetFileName(file));
        Assert.Equal(["PhysicsSystem.cs"], users);
    }

    /// <summary>Only its baking and simple queries are sanctioned. The rest allocates, or hides state (Law 2).</summary>
    [Fact]
    public void DotRecast_IsOnlyUsedForWhatIsSanctioned()
    {
        string source = Path.Combine(Repository.Root, "src", "Engine.Core");
        Dictionary<string, string> users = Directory
            .EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.StartsWith(Path.Combine(Repository.Root, "src", "Tests"), StringComparison.Ordinal))
            .Where(file => File.ReadAllText(file).Contains("DotRecast", StringComparison.Ordinal))
            .ToDictionary(file => Path.GetRelativePath(source, file).Replace('\\', '/'), File.ReadAllText);
        Assert.Equal(
            ["Importing/NavmeshBaker.cs", "Navigation/Navmesh.cs", "Navigation/PathFinder.cs"],
            users.Keys.Order(StringComparer.Ordinal));
        string[] banned = ["FindPath(", "FindStraightPath(", "MoveAlongSurface(", "SlicedFindPath", "DtCrowd"];
        Assert.All(users, file => Assert.DoesNotContain(banned, word => file.Value.Contains(word, StringComparison.Ordinal)));
    }

    [Fact]
    public void Law5_OnlyTheObjectSystemCreatesObjects()
    {
        IEnumerable<string> creators = Directory
            .EnumerateFiles(Path.Combine(Repository.Root, "src", "Engine.Core"), "*.cs", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains(".Allocate(", StringComparison.Ordinal))
            .Select(file => Path.GetFileName(file));
        Assert.Equal(["ObjectSystem.cs"], creators);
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
