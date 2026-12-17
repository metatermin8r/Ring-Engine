using System.Numerics;
using System.Text.RegularExpressions;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Engine.Core.Tags;

/// <summary>The root tag of a level. Everything a level needs is reached through it.</summary>
[Tag("scenario", 1)]
public sealed partial class ScenarioTag : Tag
{
    [TagField("Notes about the level. The game does not use them.")]
    public string Description { get; private set; } = "";

    [TagField("How physics behaves in this level.")]
    public TagReference<PhysicsSettingsTag> Physics { get; private set; }

    [TagField("The kinds of scenery this level can use.", MaxCount = 256)]
    public TagBlock<SceneryPaletteEntry> SceneryPalette { get; private set; } = TagBlock<SceneryPaletteEntry>.Empty;

    [TagField("Scenery placed in the level.", MaxCount = 2048)]
    public TagBlock<SceneryPlacement> Scenery { get; private set; } = TagBlock<SceneryPlacement>.Empty;

    [TagField("The kinds of crate this level can use.", MaxCount = 256)]
    public TagBlock<CratePaletteEntry> CratePalette { get; private set; } = TagBlock<CratePaletteEntry>.Empty;

    [TagField("Crates placed in the level.", MaxCount = 1024)]
    public TagBlock<CratePlacement> Crates { get; private set; } = TagBlock<CratePlacement>.Empty;

    [TagField("The script file it was imported from.", IsImported = true)]
    public string ScriptSource { get; private set; } = "";

    [TagField("The level's RingScript. Change the source file, then import it again.", IsImported = true)]
    public string Script { get; private set; } = "";

    public override IEnumerable<(string Field, string Message)> FindProblems()
    {
        int total = Scenery.Count + Crates.Count;
        if (total > GameState.MaxObjects)
        {
            yield return ("", $"{total} objects are placed, and the most a level can hold is {GameState.MaxObjects}.");
        }

        var names = new HashSet<string>();
        IEnumerable<(string Field, string Name)> placed = Scenery.Select((item, i) => ($"scenery[{i}].name", item.Name))
            .Concat(Crates.Select((item, i) => ($"crates[{i}].name", item.Name)));
        foreach ((string field, string name) in placed.Where(item => item.Name.Length > 0))
        {
            if (!NamePattern().IsMatch(name) || ScriptLanguage.IsReserved(name))
            {
                yield return (field, "Use lower case letters, digits and underscores, starting with a letter.");
            }
            else if (!names.Add(name))
            {
                yield return (field, $"Another object is already called '{name}'.");
            }
        }

        foreach (ScriptError error in Level.CompileScript(this).Errors)
        {
            yield return ("script", error.ToString());
        }
    }

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*\z")]
    private static partial Regex NamePattern();
}

public sealed class SceneryPaletteEntry : TagStruct
{
    [TagField("The scenery this entry stands for.")]
    public TagReference<SceneryTag> Scenery { get; private set; }
}

public sealed class SceneryPlacement : TagStruct
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.SceneryPalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center is.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "degrees", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }
}

public sealed class CratePaletteEntry : TagStruct
{
    [TagField("The crate this entry stands for.")]
    public TagReference<CrateTag> Crate { get; private set; }
}

public sealed class CratePlacement : TagStruct
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.CratePalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "degrees", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }
}

public enum ObjectShape
{
    Box,
    Sphere,
    Capsule,
}

[Flags]
public enum SceneryFlags
{
    None = 0,
    NoCollision = 1 << 0,
    NoShadow = 1 << 1,
}

/// <summary>Something that is part of the level and never moves.</summary>
[Tag("scenery", 1)]
public sealed class SceneryTag : Tag, IAppearance
{
    [TagField("What it looks like. With no model, it is drawn as its simple shape.")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("The simple shape used for collision.")]
    public ObjectShape Shape { get; private set; }

    [TagField("Width, height and depth.", Unit = "m", Min = 0.01f, Max = 1_000)]
    public Vector3 Size { get; private set; } = Vector3.One;

    [TagField("The color it is drawn in. Not used with a model.")]
    public TagColor Color { get; private set; } = new(0.6f, 0.6f, 0.6f);

    [TagField("Things to turn off.")]
    public SceneryFlags Flags { get; private set; }
}

/// <summary>A loose object that can be moved around.</summary>
[Tag("crate", 1)]
public sealed class CrateTag : Tag, IAppearance
{
    [TagField("What it looks like. With no model, it is drawn as its simple shape.")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("The simple shape used for collision.")]
    public ObjectShape Shape { get; private set; }

    [TagField("Width, height and depth.", Unit = "m", Min = 0.01f, Max = 100)]
    public Vector3 Size { get; private set; } = Vector3.One;

    [TagField("The color it is drawn in. Not used with a model.")]
    public TagColor Color { get; private set; } = new(0.6f, 0.6f, 0.6f);

    [TagField("How heavy it is.", Unit = "kg", Min = 0.01f, Max = 100_000)]
    public float Mass { get; private set; } = 50;
}

/// <summary>Physics values for a whole level.</summary>
[Tag("physics_settings", 1)]
public sealed class PhysicsSettingsTag : Tag
{
    [TagField("How fast things speed up as they fall.", Unit = "m/s²", Min = 0, Max = 100)]
    public float Gravity { get; private set; } = 9.81f;

    [TagField("How much surfaces grip. 0 is ice.", Min = 0, Max = 2)]
    public float Friction { get; private set; } = 0.5f;

    [TagField("How much speed is kept after a bounce. 0 is none, 1 is all of it.", Min = 0, Max = 1)]
    public float Bounciness { get; private set; } = 0.1f;

    [TagField("Nothing can move faster than this.", Unit = "m/s", Min = 1, Max = 2_000)]
    public float MaxSpeed { get; private set; } = 500;

    [TagField("Passes made to settle contacts each tick. More is steadier but slower.", Min = 2, Max = 50)]
    public int SolverSteps { get; private set; } = 10;
}
