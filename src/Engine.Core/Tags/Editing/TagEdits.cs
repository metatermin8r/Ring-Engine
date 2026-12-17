namespace Engine.Core.Tags.Editing;

/// <summary>
/// Changes to tags and blocks. Each returns a new copy. Other fields can pick
/// elements of a block by number, so see <see cref="Renumber"/> after moving any.
/// </summary>
public static class TagEdits
{
    /// <summary>Changes one field, found by the name it has in files.</summary>
    public static TagStruct Set(TagStructDefinition definition, TagStruct instance, string name, object value) =>
        definition.With(instance, definition.Fields.First(field => field.Name == name), value);

    /// <param name="element">The element to insert, or null for one with default values.</param>
    public static ITagBlock Insert(TagField field, ITagBlock block, int index, TagStruct? element = null)
    {
        List<TagStruct> elements = ToList(block);
        elements.Insert(index, element ?? field.Element!.Create());
        return block.With(elements);
    }

    public static ITagBlock Replace(ITagBlock block, int index, TagStruct element)
    {
        List<TagStruct> elements = ToList(block);
        elements[index] = element;
        return block.With(elements);
    }

    public static ITagBlock Remove(ITagBlock block, int index)
    {
        List<TagStruct> elements = ToList(block);
        elements.RemoveAt(index);
        return block.With(elements);
    }

    public static ITagBlock Swap(ITagBlock block, int a, int b)
    {
        List<TagStruct> elements = ToList(block);
        (elements[a], elements[b]) = (elements[b], elements[a]);
        return block.With(elements);
    }

    /// <summary>Renumbers every field that picks from a block.</summary>
    /// <param name="blockName">The block that changed, which must be directly on the tag.</param>
    /// <param name="newIndex">Gives the new number for an old one. -1 means none.</param>
    public static Tag Renumber(TagDefinition definition, Tag tag, string blockName, Func<int, int> newIndex)
    {
        return (Tag)Visit(definition.Struct, tag);

        TagStruct Visit(TagStructDefinition structure, TagStruct instance)
        {
            foreach (TagField field in structure.Fields)
            {
                object value = field.Get(instance);
                if (field.IndexOf == blockName && (int)value >= 0)
                {
                    instance = structure.With(instance, field, newIndex((int)value));
                }
                else if (value is ITagBlock block)
                {
                    instance = structure.With(instance, field,
                        block.With(ToList(block).Select(element => Visit(field.Element!, element))));
                }
            }

            return instance;
        }
    }

    private static List<TagStruct> ToList(ITagBlock block) =>
        [.. Enumerable.Range(0, block.Count).Select(index => block[index])];
}
