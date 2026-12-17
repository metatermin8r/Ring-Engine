using System.Numerics;
using System.Text.RegularExpressions;
using Engine.Core.Navigation;
using Engine.Core.Physics;
using Engine.Core.Scripting;
using Engine.Core.Simulation;

namespace Engine.Core.Tags;

/// <summary>The root tag of a level. Everything a level needs is reached through it.</summary>
[Tag("scenario", 1)]
public sealed partial class ScenarioTag : Tag
{
    [TagField("Notes about the level. The game does not use them.")]
    public string Description { get; private set; } = "";

    [TagField("How physics behaves in this level. With none, normal values are used.")]
    public TagReference<PhysicsSettingsTag> Physics { get; private set; }

    [TagField("Who the player is. With none, there is only a camera.")]
    public TagReference<BipedTag> Player { get; private set; }

    [TagField("Where the player can start. One is picked each time they come back.", MaxCount = 32)]
    public TagBlock<PlayerStart> PlayerStarts { get; private set; } = TagBlock<PlayerStart>.Empty;

    [TagField("The kinds of scenery this level can use.", MaxCount = 256)]
    public TagBlock<SceneryPaletteEntry> SceneryPalette { get; private set; } = TagBlock<SceneryPaletteEntry>.Empty;

    [TagField("Scenery placed in the level.", MaxCount = 2048)]
    public TagBlock<SceneryPlacement> Scenery { get; private set; } = TagBlock<SceneryPlacement>.Empty;

    [TagField("The kinds of crate this level can use.", MaxCount = 256)]
    public TagBlock<CratePaletteEntry> CratePalette { get; private set; } = TagBlock<CratePaletteEntry>.Empty;

    [TagField("Crates placed in the level.", MaxCount = 1024)]
    public TagBlock<CratePlacement> Crates { get; private set; } = TagBlock<CratePlacement>.Empty;

    [TagField("The kinds of biped this level can use.", MaxCount = 64)]
    public TagBlock<BipedPaletteEntry> BipedPalette { get; private set; } = TagBlock<BipedPaletteEntry>.Empty;

    [TagField("Bipeds placed in the level.", MaxCount = GameState.MaxBipeds)]
    public TagBlock<BipedPlacement> Bipeds { get; private set; } = TagBlock<BipedPlacement>.Empty;

    [TagField("The kinds of actor this level can use.", MaxCount = 64)]
    public TagBlock<ActorPaletteEntry> ActorPalette { get; private set; } = TagBlock<ActorPaletteEntry>.Empty;

    [TagField("Actors placed in the level: bipeds that think for themselves.", MaxCount = GameState.MaxBipeds)]
    public TagBlock<ActorPlacement> Actors { get; private set; } = TagBlock<ActorPlacement>.Empty;

    [TagField("The kinds of weapon this level can use.", MaxCount = 64)]
    public TagBlock<WeaponPaletteEntry> WeaponPalette { get; private set; } = TagBlock<WeaponPaletteEntry>.Empty;

    [TagField("Weapons lying around in the level.", MaxCount = GameState.MaxWeapons)]
    public TagBlock<WeaponPlacement> Weapons { get; private set; } = TagBlock<WeaponPlacement>.Empty;

    [TagField("Where characters can walk. Made with Generate Pathfinding in Builder or Tool.")]
    public TagReference<NavmeshTag> Navmesh { get; private set; }

    [TagField("Places where characters can jump across a gap or up onto something.", MaxCount = 512)]
    public TagBlock<JumpHint> JumpHints { get; private set; } = TagBlock<JumpHint>.Empty;

    [TagField("The script file it was imported from.", IsImported = true)]
    public string ScriptSource { get; private set; } = "";

    [TagField("The level's RingScript. Change the source file, then import it again.", IsImported = true)]
    public string Script { get; private set; } = "";

    public override IEnumerable<(string Field, string Message)> FindProblems()
    {
        int total = Scenery.Count + Crates.Count + Bipeds.Count + Actors.Count + Weapons.Count;
        if (total > GameState.MaxObjects)
        {
            yield return ("", $"{total} objects are placed, and the most a level can hold is {GameState.MaxObjects}.");
        }

        if (Crates.Count + Weapons.Count > PhysicsSystem.MaxMoving)
        {
            yield return ("", $"{Crates.Count + Weapons.Count} crates and weapons are placed, "
                + $"and the most that can move at once is {PhysicsSystem.MaxMoving}.");
        }

        if (Bipeds.Count + Actors.Count > GameState.MaxBipeds)
        {
            yield return ("", $"{Bipeds.Count + Actors.Count} bipeds and actors are placed, and the most there can be is {GameState.MaxBipeds}.");
        }

        if (!Player.IsNone && PlayerStarts.Count == 0)
        {
            yield return ("player_starts", "The level has a player, but nowhere for them to start.");
        }

        var names = new HashSet<string>();
        foreach ((string field, string name) in Names().Where(item => item.Name.Length > 0))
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

    public override IEnumerable<(string Field, string Message)> FindWarnings()
    {
        if (Navmesh.Tag is NavmeshTag navmesh && navmesh.BakedFrom != NavmeshSource.FindHash(this))
        {
            yield return ("navmesh", "The level has changed since pathfinding was generated. Generate it again.");
        }
    }

    private IEnumerable<(string Field, string Name)> Names() =>
        Scenery.Select((item, i) => ($"scenery[{i}].name", item.Name))
            .Concat(Crates.Select((item, i) => ($"crates[{i}].name", item.Name)))
            .Concat(Bipeds.Select((item, i) => ($"bipeds[{i}].name", item.Name)))
            .Concat(Actors.Select((item, i) => ($"actors[{i}].name", item.Name)))
            .Concat(Weapons.Select((item, i) => ($"weapons[{i}].name", item.Name)));

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*\z")]
    private static partial Regex NamePattern();
}

/// <summary>What everything placed in a level has in common.</summary>
public interface IPlacement
{
    string Name { get; }

    /// <summary>Which palette entry it is, or -1 for none.</summary>
    int Palette { get; }

    Vector3 Position { get; }

    /// <summary>Yaw, pitch and roll, in degrees.</summary>
    Vector3 Rotation { get; }
}

public sealed class PlayerStart : TagStruct, IPlacement
{
    [TagField("Where the middle of the player starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Which way they face: yaw, pitch and roll. Roll is not used.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }

    string IPlacement.Name => "";

    int IPlacement.Palette => -1;
}

public sealed class SceneryPaletteEntry : TagStruct
{
    [TagField("The scenery this entry stands for.")]
    public TagReference<SceneryTag> Scenery { get; private set; }
}

public sealed class SceneryPlacement : TagStruct, IPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.SceneryPalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center is.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }
}

public sealed class CratePaletteEntry : TagStruct
{
    [TagField("The crate this entry stands for.")]
    public TagReference<CrateTag> Crate { get; private set; }
}

public sealed class CratePlacement : TagStruct, IPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.CratePalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }
}

public sealed class BipedPaletteEntry : TagStruct
{
    [TagField("The biped this entry stands for.")]
    public TagReference<BipedTag> Biped { get; private set; }
}

public sealed class BipedPlacement : TagStruct, IPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.BipedPalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Which way it faces: yaw, pitch and roll. Roll is not used.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }
}

public sealed class ActorPaletteEntry : TagStruct
{
    [TagField("The actor variant this entry stands for.")]
    public TagReference<ActorVariantTag> Actor { get; private set; }
}

public sealed class ActorPlacement : TagStruct, IPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.ActorPalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center starts. It comes back here when there is nothing else to do.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Which way it faces: yaw, pitch and roll. Roll is not used.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }
}

public sealed class WeaponPaletteEntry : TagStruct
{
    [TagField("The weapon this entry stands for.")]
    public TagReference<WeaponTag> Weapon { get; private set; }
}

public sealed class WeaponPlacement : TagStruct, IPlacement
{
    [TagField("An optional name, for scripts to refer to.")]
    public string Name { get; private set; } = "";

    [TagField("Which palette entry to place.", IndexOf = nameof(ScenarioTag.WeaponPalette))]
    public int Palette { get; private set; } = -1;

    [TagField("Where its center starts.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Position { get; private set; }

    [TagField("Yaw, pitch and roll.", Unit = "°", Min = -360, Max = 360)]
    public Vector3 Rotation { get; private set; }
}

/// <summary>Tells characters that they can jump from one place to another.</summary>
public sealed class JumpHint : TagStruct
{
    [TagField("Where they jump from, on the ground.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 Start { get; private set; }

    [TagField("Where they land, on the ground.", Unit = "m", Min = -10_000, Max = 10_000)]
    public Vector3 End { get; private set; }

    [TagField("Only jump from start to end. Otherwise they also jump back, wherever they are able to.")]
    public bool IsOneWay { get; private set; }
}
