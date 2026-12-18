using System.Globalization;
using System.Numerics;

namespace Engine.Core.Tags;

/// <summary>Checks that a tag's values make sense. Works on any tag, including one being edited.</summary>
public static class TagValidator
{
    public static List<TagIssue> Validate(TagSlot slot)
    {
        var issues = new List<TagIssue>();
        Check(slot.Definition.Struct, slot.Tag, "");
        if (slot.Tag.FindDataProblem() is string problem)
        {
            Add(slot.Definition.Data?.Name ?? "", problem);
        }

        foreach ((string field, string message) in slot.Tag.FindProblems())
        {
            Add(field, message);
        }

        issues.AddRange(slot.Tag.FindWarnings().Select(warning => new TagIssue(slot.Path, warning.Field, warning.Message, IsError: false)));
        return issues;

        void Check(TagStructDefinition definition, TagStruct instance, string prefix)
        {
            foreach (TagField field in definition.Fields)
            {
                string where = prefix + field.Name;
                object value = field.Get(instance);
                switch (field.Kind)
                {
                    case TagFieldKind.Integer:
                        CheckRange(field, where, (int)value);
                        break;
                    case TagFieldKind.Real:
                        CheckRange(field, where, (float)value);
                        break;
                    case TagFieldKind.Bounds:
                        var bounds = (TagBounds)value;
                        CheckRange(field, where, bounds.Min, bounds.Max);
                        if (bounds.Min > bounds.Max)
                        {
                            Add(where, "The least cannot be more than the most.");
                        }

                        break;
                    case TagFieldKind.Vector:
                        var vector = (Vector3)value;
                        CheckRange(field, where, vector.X, vector.Y, vector.Z);
                        break;
                    case TagFieldKind.Color:
                        var color = (TagColor)value;
                        if (Math.Min(color.Red, Math.Min(color.Green, color.Blue)) < 0
                            || Math.Max(color.Red, Math.Max(color.Green, color.Blue)) > 1)
                        {
                            Add(where, "Each part of a color must be from 0 to 1.");
                        }

                        break;
                    case TagFieldKind.Reference:
                        TagSlot? target = ((ITagReference)value).Slot;
                        if (target?.State == TagState.Missing && field.IsMadeLocally)
                        {
                            issues.Add(new TagIssue(
                                slot.Path, where, $"There is no tag called {target.Path}. It has to be made on this computer.", IsError: false));
                        }
                        else if (target?.State == TagState.Missing)
                        {
                            Add(where, $"There is no tag called {target.Path}.");
                        }
                        else if (target?.State == TagState.Invalid)
                        {
                            Add(where, $"{target.Path} could not be loaded.");
                        }

                        break;
                    case TagFieldKind.BlockIndex:
                        TagField list = slot.Definition.Struct.Fields.First(block => block.Name == field.IndexOf);
                        int count = ((ITagBlock)list.Get(slot.Tag)).Count;
                        if ((int)value < -1 || (int)value >= count)
                        {
                            Add(where, $"{value} is not an entry in {list.Name}, which has {count}.");
                        }

                        break;
                    case TagFieldKind.Block:
                        var block = (ITagBlock)value;
                        if (block.Count > field.MaxCount)
                        {
                            Add(where, $"There are {block.Count} elements, and the most allowed is {field.MaxCount}.");
                        }

                        for (int i = 0; i < block.Count; i++)
                        {
                            Check(field.Element!, block[i], $"{where}[{i}].");
                        }

                        break;
                }
            }
        }

        void CheckRange(TagField field, string where, params ReadOnlySpan<float> values)
        {
            foreach (float value in values)
            {
                // Written this way round so that "not a number" also fails.
                if (!(value >= field.Min && value <= field.Max))
                {
                    Add(where, string.Create(CultureInfo.InvariantCulture,
                        $"{value} is outside the allowed range of {field.Min} to {field.Max}."));
                    return;
                }
            }
        }

        void Add(string field, string message) => issues.Add(new TagIssue(slot.Path, field, message));
    }
}
