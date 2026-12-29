using Engine.Core.Tags;

namespace Engine.Core.Editor;

/// <summary>Which of a tag's fields its form shows: one group's, or whatever a search finds in all of them.</summary>
/// <param name="Group">The group to show while nothing is being looked for.</param>
/// <param name="Search">What has been typed in the search box.</param>
/// <param name="OnlyChanged">True to find only fields that are not at their default.</param>
public readonly record struct FieldFilter(string Group, string Search = "", bool OnlyChanged = false)
{
    /// <summary>True if it finds fields, wherever they are, and does not show a group.</summary>
    public bool Finds => OnlyChanged || !string.IsNullOrWhiteSpace(Search);

    public bool Shows(TagStructDefinition definition, TagStruct tag, TagField field) =>
        Finds ? IsFound(definition, tag, field) : field.Group == Group;

    /// <summary>True if a field is one that is being looked for. Its label, group and help all count, and so do the fields inside a list.</summary>
    public bool IsFound(TagStructDefinition definition, TagStruct tag, TagField field) =>
        (!OnlyChanged || IsChanged(definition, tag, field)) && (string.IsNullOrWhiteSpace(Search) || SearchText.Matches(Describe(field), Search));

    /// <summary>True if someone has set a field: it is not at its default, and no import filled it in.</summary>
    public static bool IsChanged(TagStructDefinition definition, TagStruct tag, TagField field) =>
        !field.IsImported && field.Get(tag) switch
        {
            ITagBlock block => block.Count > 0,
            TagData => false,
            object value => !value.Equals(field.Get(definition.Defaults)),
        };

    private static string Describe(TagField field)
    {
        string text = $"{field.Label} {field.Name} {field.Group} {field.Help}";
        return field.Element is null ? text : $"{text} {string.Join(' ', field.Element.Fields.Select(Describe))}";
    }
}
