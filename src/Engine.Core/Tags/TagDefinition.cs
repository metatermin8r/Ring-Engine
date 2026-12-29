using System.Collections.Immutable;
using System.Numerics;
using System.Reflection;
using System.Text;

namespace Engine.Core.Tags;

public enum TagFieldKind
{
    Boolean,
    Integer,
    Real,
    /// <summary>Two reals: the least and the most of something.</summary>
    Bounds,
    Text,
    Choice,
    Flags,
    Vector,
    Color,
    Reference,
    Block,
    /// <summary>A whole number that picks an element of a block on the same tag.</summary>
    BlockIndex,
    /// <summary>Bulk data, kept in a separate file.</summary>
    Data,
}

/// <summary>
/// Everything known about one field. The serializer, validator and property grid
/// are all driven by this, so a new field needs no code in any of them.
/// </summary>
public sealed class TagField
{
    private readonly PropertyInfo _property;

    internal TagField(PropertyInfo property, TagFieldAttribute attribute)
    {
        _property = property;
        Type type = property.PropertyType;
        Name = SnakeCase(property.Name);
        Label = char.ToUpperInvariant(Name[0]) + Name[1..].Replace('_', ' ');
        Help = attribute.Help;
        Group = attribute.Group;
        Unit = attribute.Unit;
        Min = attribute.Min;
        Max = attribute.Max;
        MaxCount = attribute.MaxCount;
        IsImported = attribute.IsImported;
        IsMadeLocally = attribute.IsMadeLocally;
        OldNames = [.. attribute.OldNames];
        IndexOf = attribute.IndexOf is null ? null : SnakeCase(attribute.IndexOf);

        Type? generic = type.IsGenericType ? type.GetGenericTypeDefinition() : null;
        if (generic == typeof(TagBlock<>))
        {
            Kind = TagFieldKind.Block;
            Element = new TagStructDefinition(type.GetGenericArguments()[0]);
            EmptyBlock = (ITagBlock)type.GetProperty(nameof(TagBlock<TagStruct>.Empty))!.GetValue(null)!;
            Require(MaxCount > 0, "a block needs a MaxCount");
        }
        else if (generic == typeof(TagReference<>))
        {
            Kind = TagFieldKind.Reference;
            TagAttribute? target = type.GetGenericArguments()[0].GetCustomAttribute<TagAttribute>();
            Require(target is not null, "a reference must be to a type marked [Tag]");
            ReferenceType = target!.Name;
        }
        else if (type.IsEnum)
        {
            Kind = type.IsDefined(typeof(FlagsAttribute)) ? TagFieldKind.Flags : TagFieldKind.Choice;
            Choices = [.. Enum.GetValuesAsUnderlyingType(type).Cast<int>()
                .Where(value => Kind == TagFieldKind.Choice || value != 0)
                .Select(value => (SnakeCase(Enum.GetName(type, value)!), value))];
        }
        else
        {
            Kind = type == typeof(bool) ? TagFieldKind.Boolean
                : type == typeof(int) ? IndexOf is null ? TagFieldKind.Integer : TagFieldKind.BlockIndex
                : type == typeof(float) ? TagFieldKind.Real
                : type == typeof(TagBounds) ? TagFieldKind.Bounds
                : type == typeof(string) ? TagFieldKind.Text
                : type == typeof(Vector3) ? TagFieldKind.Vector
                : type == typeof(TagColor) ? TagFieldKind.Color
                : type == typeof(TagData) ? TagFieldKind.Data
                : throw new ArgumentException($"{Describe()}: tags cannot hold a {type.Name}.");
        }

        Require(property.SetMethod is { IsPrivate: true }, "the setter must be private (Law 1)");

        void Require(bool valid, string message)
        {
            if (!valid)
            {
                throw new ArgumentException($"{Describe()}: {message}.");
            }
        }

        string Describe() => $"{property.DeclaringType?.Name}.{property.Name}";
    }

    /// <summary>The name used in files, such as <c>max_speed</c>.</summary>
    public string Name { get; }

    /// <summary>The name shown to people, such as "Max speed".</summary>
    public string Label { get; }

    public string Help { get; }

    /// <inheritdoc cref="TagFieldAttribute.Group"/>
    public string Group { get; }

    public TagFieldKind Kind { get; }

    public string Unit { get; }

    public float Min { get; }

    public float Max { get; }

    public int MaxCount { get; }

    /// <inheritdoc cref="TagFieldAttribute.IsImported"/>
    public bool IsImported { get; }

    /// <inheritdoc cref="TagFieldAttribute.IsMadeLocally"/>
    public bool IsMadeLocally { get; }

    public ImmutableArray<string> OldNames { get; }

    /// <summary>The block a <see cref="TagFieldKind.BlockIndex"/> picks from.</summary>
    public string? IndexOf { get; }

    /// <summary>The names and values of a choice or a set of flags.</summary>
    public ImmutableArray<(string Name, int Value)> Choices { get; } = [];

    /// <summary>What a block is made of.</summary>
    public TagStructDefinition? Element { get; }

    /// <summary>A block of the right type to build from.</summary>
    public ITagBlock? EmptyBlock { get; }

    /// <summary>The tag type a reference must point to.</summary>
    public string? ReferenceType { get; }

    public object Get(TagStruct instance) => _property.GetValue(instance)!;

    internal void Set(TagStruct instance, object value) => _property.SetValue(instance, value);

    /// <summary>Makes a value for a choice or flags field from its number.</summary>
    public object MakeChoice(int value) => Enum.ToObject(_property.PropertyType, value);

    /// <summary>Makes a value for a reference field. Null means no reference.</summary>
    public object MakeReference(TagSlot? slot)
    {
        if (slot is not null && slot.Definition.Name != ReferenceType)
        {
            throw new ArgumentException($"{Name} needs a {ReferenceType}, not {slot.Path}.", nameof(slot));
        }

        return Activator.CreateInstance(
            _property.PropertyType, BindingFlags.Instance | BindingFlags.NonPublic, null, [slot], null)!;
    }

    private static string SnakeCase(string name)
    {
        var result = new StringBuilder();
        foreach (char c in name)
        {
            if (char.IsUpper(c) && result.Length > 0)
            {
                result.Append('_');
            }

            result.Append(char.ToLowerInvariant(c));
        }

        return result.ToString();
    }
}

/// <summary>The fields of a tag or block element, in the order they are declared.</summary>
public sealed class TagStructDefinition
{
    private readonly Type _type;

    internal TagStructDefinition(Type type)
    {
        _type = type;
        Fields = [.. type.GetProperties()
            .Select(property => (property, attribute: property.GetCustomAttribute<TagFieldAttribute>()))
            .Where(pair => pair.attribute is not null)
            .OrderBy(pair => pair.property.MetadataToken)
            .Select(pair => new TagField(pair.property, pair.attribute!))];

        // Two spellings of the same name would make files ambiguous.
        var names = new HashSet<string>();
        foreach (string name in Fields.SelectMany(field => field.OldNames.Prepend(field.Name)))
        {
            if (!names.Add(name) || name is "tag" or "version")
            {
                throw new ArgumentException($"{type.Name}: the field name '{name}' is already taken.");
            }
        }

        // Editors show one group at a time, so a field left out of them would never be seen.
        Groups = [.. Fields.Select(field => field.Group).Distinct()];
        if (Groups.Length > 1 && Groups.Contains(""))
        {
            throw new ArgumentException($"{type.Name}: {Fields.First(field => field.Group.Length == 0).Name} has no group, and other fields do.");
        }

        Defaults = Create();
    }

    public ImmutableArray<TagField> Fields { get; }

    /// <summary>The groups its fields are in, in order. Just an empty name if it has none.</summary>
    public ImmutableArray<string> Groups { get; }

    /// <summary>One with every field at its default, to compare others with.</summary>
    public TagStruct Defaults { get; }

    public TagStruct Create() => (TagStruct)Activator.CreateInstance(_type)!;

    /// <summary>Every tag that a struct refers to directly, including from inside its blocks.</summary>
    public IEnumerable<TagSlot> FindReferences(TagStruct instance)
    {
        foreach (TagField field in Fields)
        {
            if (field.Kind == TagFieldKind.Reference && ((ITagReference)field.Get(instance)).Slot is TagSlot slot)
            {
                yield return slot;
            }
            else if (field.Kind == TagFieldKind.Block)
            {
                var block = (ITagBlock)field.Get(instance);
                for (int i = 0; i < block.Count; i++)
                {
                    foreach (TagSlot inner in field.Element!.FindReferences(block[i]))
                    {
                        yield return inner;
                    }
                }
            }
        }
    }

    /// <summary>Copies a struct, changing one field. The original is left alone.</summary>
    public TagStruct With(TagStruct instance, TagField field, object value)
    {
        TagStruct copy = Create();
        foreach (TagField other in Fields)
        {
            other.Set(copy, other == field ? value : other.Get(instance));
        }

        return copy;
    }
}

/// <summary>One type of tag.</summary>
public sealed class TagDefinition
{
    internal TagDefinition(Type type)
    {
        TagAttribute attribute = type.GetCustomAttribute<TagAttribute>()
            ?? throw new ArgumentException($"{type.Name} is not marked [Tag].");
        Name = attribute.Name;
        Version = attribute.Version;
        IsArt = attribute.IsArt;
        Struct = new TagStructDefinition(type);
        Data = Struct.Fields.SingleOrDefault(field => field.Kind == TagFieldKind.Data);
        if (AllFields(Struct).Count(field => field.Kind == TagFieldKind.Data) > (Data is null ? 0 : 1))
        {
            throw new ArgumentException($"{Name}: bulk data must be directly on the tag, not inside a block.");
        }

        foreach (TagField field in AllFields(Struct).Where(field => field.IndexOf is not null))
        {
            if (!Struct.Fields.Any(block => block.Name == field.IndexOf && block.Kind == TagFieldKind.Block))
            {
                throw new ArgumentException($"{Name}: {field.Name} picks from '{field.IndexOf}', which is not a block on the tag.");
            }
        }
    }

    /// <summary>For example <c>scenery</c>.</summary>
    public string Name { get; }

    public int Version { get; }

    /// <inheritdoc cref="TagAttribute.IsArt"/>
    public bool IsArt { get; }

    public TagStructDefinition Struct { get; }

    /// <summary>The field holding bulk data, if this type has any.</summary>
    public TagField? Data { get; }

    /// <summary>Makes a tag with every field at its default.</summary>
    public Tag CreateTag() => (Tag)Struct.Create();

    private static IEnumerable<TagField> AllFields(TagStructDefinition definition) =>
        definition.Fields.SelectMany(field =>
            field.Element is null ? [field] : AllFields(field.Element).Prepend(field));
}

/// <summary>The fixed set of tag types the engine knows (Law 4).</summary>
public sealed class TagTypes
{
    private readonly ImmutableDictionary<string, TagDefinition> _byName;

    public TagTypes(params IEnumerable<Type> types)
    {
        All = [.. types.Select(type => new TagDefinition(type))];
        _byName = All.ToImmutableDictionary(definition => definition.Name);
    }

    /// <summary>Every tag type in the engine. New ones are added here.</summary>
    public static TagTypes Engine { get; } = new(
        typeof(ScenarioTag),
        typeof(NavmeshTag),
        typeof(StructureTag),
        typeof(SkyTag),
        typeof(LightmapTag),
        typeof(SceneryTag),
        typeof(CrateTag),
        typeof(DeviceMachineTag),
        typeof(VehicleTag),
        typeof(BipedTag),
        typeof(ActorTag),
        typeof(ActorVariantTag),
        typeof(WeaponTag),
        typeof(ProjectileTag),
        typeof(DamageEffectTag),
        typeof(EffectTag),
        typeof(DecalTag),
        typeof(LensFlareTag),
        typeof(FogTag),
        typeof(WeatherParticleSystemTag),
        typeof(WindTag),
        typeof(LightTag),
        typeof(MaterialEffectsTag),
        typeof(ModelTag),
        typeof(AnimationGraphTag),
        typeof(BitmapTag),
        typeof(SoundTag),
        typeof(SoundLoopingTag),
        typeof(DialogueTag),
        typeof(PhysicsSettingsTag),
        typeof(GlobalsTag),
        typeof(CollisionDamageTag),
        typeof(DamageResponseTag));

    public ImmutableArray<TagDefinition> All { get; }

    public TagDefinition? Find(string name) => _byName.GetValueOrDefault(name);
}
