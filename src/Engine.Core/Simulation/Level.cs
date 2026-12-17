using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Tags;

namespace Engine.Core.Simulation;

/// <param name="Source">The element of the scenario that describes it.</param>
/// <param name="Definition">What to create: an index into <see cref="Level.Definitions"/>.</param>
/// <param name="Actor">Who controls it: an index into <see cref="Level.Actors"/>, or -1 for nobody.</param>
public readonly record struct Placement(
    TagStruct Source, int Definition, string Name, Vector3 Position, Quaternion Rotation, int Actor = -1);

/// <summary>
/// A scenario tag made ready to run: names looked up, rotations worked out, the
/// script compiled. Like a tag it never changes, so a world can be reset from it
/// instantly. After editing tags, make a new one.
/// </summary>
public sealed class Level
{
    private readonly Dictionary<TagSlot, int> _numbers = [];

    private Level(ScenarioTag scenario)
    {
        Scenario = scenario;
        Physics = scenario.Physics.Tag ?? new PhysicsSettingsTag();
        var definitions = new List<TagSlot>();
        var placements = new List<Placement>();
        var actors = new List<TagSlot>();
        PlaceAll(scenario.Scenery, [.. scenario.SceneryPalette.Select(entry => entry.Scenery.Slot)]);
        PlaceAll(scenario.Crates, [.. scenario.CratePalette.Select(entry => entry.Crate.Slot)]);
        PlaceAll(scenario.Bipeds, [.. scenario.BipedPalette.Select(entry => entry.Biped.Slot)]);
        PlaceAll(scenario.Actors, [.. scenario.ActorPalette.Select(entry => entry.Actor.Slot)]);
        PlaceAll(scenario.Weapons, [.. scenario.WeaponPalette.Select(entry => entry.Weapon.Slot)]);
        Placements = [.. placements];
        Actors = [.. actors];
        Bottom = scenario.Scenery.Select(item => item.Position.Y).DefaultIfEmpty(0).Min() - 60;
        PlayerStarts = [.. scenario.PlayerStarts.Select(start => (start.Position, Angles.ToQuaternion(start.Rotation)))];

        // Things in the level can make other things: bipeds have weapons, which have projectiles, and so on.
        Define(scenario.Player.Slot);
        for (int i = 0; i < definitions.Count; i++)
        {
            foreach (TagSlot made in definitions[i].Definition.Struct.FindReferences(definitions[i].Tag))
            {
                Define(made);
            }
        }

        Definitions = [.. definitions];

        void PlaceAll(IReadOnlyList<IPlacement> items, TagSlot?[] palette)
        {
            foreach (IPlacement item in items)
            {
                // With nothing chosen yet, there is nothing to create.
                if (item.Palette < 0 || item.Palette >= palette.Length || palette[item.Palette] is not TagSlot slot)
                {
                    continue;
                }

                // What an actor puts in the level is its body.
                var variant = slot.Tag as ActorVariantTag;
                if ((variant is null ? slot : variant.Unit.Slot) is TagSlot body)
                {
                    placements.Add(new Placement(
                        (TagStruct)item, Define(body), item.Name, item.Position, Angles.ToQuaternion(item.Rotation),
                        variant is null ? -1 : FindActor(slot)));
                }
            }
        }

        int FindActor(TagSlot slot)
        {
            if (!actors.Contains(slot))
            {
                actors.Add(slot);

                // What it carries may be different from what its body comes with.
                var variant = (ActorVariantTag)slot.Tag;
                Define(variant.Weapon.Slot);
                Define(variant.GrenadeType.Slot);
            }

            return actors.IndexOf(slot);
        }

        int Define(TagSlot? slot)
        {
            if (slot is null || ObjectTypes.Of(slot.Tag) == ObjectType.None)
            {
                return -1;
            }

            if (!_numbers.TryGetValue(slot, out int number))
            {
                number = definitions.Count;
                _numbers.Add(slot, number);
                definitions.Add(slot);
            }

            return number;
        }
    }

    public ScenarioTag Scenario { get; }

    public PhysicsSettingsTag Physics { get; }

    /// <summary>How actors think if their variant does not say.</summary>
    internal ActorTag DefaultActor { get; } = new();

    /// <summary>Anything that falls past this height has left the level and is removed. Well below the lowest scenery.</summary>
    public float Bottom { get; }

    /// <summary>Where the player can start, and which way they face.</summary>
    public ImmutableArray<(Vector3 Position, Quaternion Rotation)> PlayerStarts { get; }

    /// <summary>Every tag that objects in this level can be made from.</summary>
    public ImmutableArray<TagSlot> Definitions { get; }

    /// <summary>The actor variants placed in this level.</summary>
    public ImmutableArray<TagSlot> Actors { get; }

    /// <summary>Everything placed in the level, in the order it is created.</summary>
    public ImmutableArray<Placement> Placements { get; }

    public ScriptProgram Program { get; private init; } = null!;

    /// <summary>The number of a tag in <see cref="Definitions"/>.</summary>
    internal int FindDefinition(TagSlot slot) => _numbers[slot];

    private string ScriptText { get; init; } = "";

    /// <summary>Mistakes in the level's script. If there are any, the level runs without a script.</summary>
    public ImmutableArray<ScriptError> ScriptErrors { get; private init; } = [];

    /// <summary>Identifies everything in the level that can affect the simulation, so saves only load into the same level.</summary>
    public ulong Fingerprint { get; private init; }

    /// <param name="scenario">A scenario tag, which may hold unsaved edits.</param>
    public static Level Load(TagSlot scenario)
    {
        if (scenario.Tag is not ScenarioTag tag)
        {
            throw new ArgumentException($"{scenario.Path} is not a scenario.", nameof(scenario));
        }

        ScriptCompileResult script = CompileScript(tag);
        return new Level(tag)
        {
            Program = script.Program ?? Compile("", tag).Program!,
            ScriptText = tag.Script,
            ScriptErrors = script.Errors,
            Fingerprint = FindFingerprint(scenario),
        };
    }

    /// <summary>Makes an empty level that only runs a script.</summary>
    public static Level FromScript(ScriptProgram program) =>
        new(new ScenarioTag()) { Program = program, Fingerprint = program.Fingerprint };

    /// <summary>
    /// Works out which placement in an edited level each of this one's became, or
    /// -1 if it was removed. An edit leaves every element it did not touch as the
    /// very same instance, so those are certain. What is left over must be what
    /// changed, and is matched up in order.
    /// </summary>
    internal int[] Match(Level next)
    {
        var map = new int[Placements.Length];
        Array.Fill(map, -1);
        var added = new List<int>();
        var unclaimed = new Dictionary<TagStruct, Queue<int>>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < Placements.Length; i++)
        {
            if (!unclaimed.TryGetValue(Placements[i].Source, out Queue<int>? queue))
            {
                unclaimed.Add(Placements[i].Source, queue = []);
            }

            queue.Enqueue(i);
        }

        for (int i = 0; i < next.Placements.Length; i++)
        {
            if (unclaimed.TryGetValue(next.Placements[i].Source, out Queue<int>? queue) && queue.TryDequeue(out int old))
            {
                map[old] = i;
            }
            else
            {
                added.Add(i);
            }
        }

        // Scenery can only have become scenery, and crates crates.
        foreach (Type type in added.Select(i => next.Placements[i].Source.GetType()).Distinct().ToList())
        {
            List<int> gone = [.. Enumerable.Range(0, map.Length).Where(i => map[i] < 0 && Placements[i].Source.GetType() == type)];
            List<int> here = [.. added.Where(i => next.Placements[i].Source.GetType() == type)];
            if (gone.Count == here.Count)
            {
                for (int i = 0; i < gone.Count; i++)
                {
                    map[gone[i]] = here[i];
                }
            }
        }

        return map;
    }

    /// <summary>
    /// True if an edited level's script can carry on from where this one's is. Even
    /// with the same text, an edit can break or mend it by removing or adding an object.
    /// </summary>
    internal bool HasSameScript(Level next) =>
        ScriptText == next.ScriptText && ScriptErrors.IsEmpty == next.ScriptErrors.IsEmpty;

    /// <summary>Compiles the script stored in a scenario.</summary>
    internal static ScriptCompileResult CompileScript(ScenarioTag scenario) => Compile(scenario.Script, scenario);

    /// <summary>Compiles a script against the object names in a scenario.</summary>
    internal static ScriptCompileResult Compile(string source, ScenarioTag scenario)
    {
        var names = new Dictionary<string, int>();
        ImmutableArray<Placement> placements = new Level(scenario).Placements;
        for (int i = 0; i < placements.Length; i++)
        {
            if (placements[i].Name.Length > 0)
            {
                names.TryAdd(placements[i].Name, i);
            }
        }

        return ScriptCompiler.Compile(source, ScriptVerbs.Engine, names);
    }

    /// <summary>Combines the contents of every tag the simulation can read. What things look like is left out.</summary>
    private static ulong FindFingerprint(TagSlot scenario)
    {
        var found = new SortedDictionary<string, TagSlot>(StringComparer.Ordinal);
        Visit(scenario);
        ulong total = 0;
        foreach (TagSlot slot in found.Values)
        {
            total = StateHash.Combine(total, StateHash.Compute(TagSerializer.Write(slot.Definition, slot.Tag)));
        }

        return total;

        void Visit(TagSlot slot)
        {
            if (!slot.Definition.IsArt && found.TryAdd(slot.Path, slot))
            {
                foreach (TagSlot target in slot.Definition.Struct.FindReferences(slot.Tag))
                {
                    Visit(target);
                }
            }
        }
    }
}
