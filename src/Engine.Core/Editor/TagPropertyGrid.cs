using System.Numerics;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;

namespace Engine.Core.Editor;

/// <summary>
/// Edits any tag, building the form from its definition. New tag types and
/// fields appear here without any new code.
/// </summary>
public sealed class TagPropertyGrid(TagWorkspace workspace)
{

    private TagDocument _document = null!;
    private bool _isDragging;
    private string _filter = "";
    private List<string> _choices = [];
    private (string Block, Func<int, int> NewIndex)? _renumber;
    private string? _openNext;

    private Tag? _checkedTag;
    private double _checkedAt;

    /// <summary>What is wrong with the tag being shown.</summary>
    public List<TagIssue> Issues { get; private set; } = [];

    /// <summary>Draws the form and applies any change to the document.</summary>
    /// <returns>The path of a tag the user asked to open, or null.</returns>
    public string? Draw(TagDocument document) => Draw(document, (TagStruct tag, ref string? open) =>
        DrawFields(document.Slot.Definition.Struct, document.Slot.Definition.Struct.Fields, tag, "", ref open));

    /// <summary>Draws only the tag's own simple settings: no blocks, and nothing that an import fills in.</summary>
    /// <returns>The path of a tag the user asked to open, or null.</returns>
    public string? DrawSettings(TagDocument document) => Draw(document, (TagStruct tag, ref string? open) =>
    {
        TagStructDefinition definition = document.Slot.Definition.Struct;
        return DrawFields(definition, [.. definition.Fields.Where(field => field.Kind != TagFieldKind.Block && !field.IsImported)], tag, "", ref open);
    });

    /// <summary>Draws the form for one element of a block.</summary>
    /// <param name="path">Each block to go into, starting from the tag, and which of its elements.</param>
    /// <returns>The path of a tag the user asked to open, or null.</returns>
    public string? DrawElement(TagDocument document, IReadOnlyList<(string Block, int Index)> path) =>
        Draw(document, (TagStruct tag, ref string? open) => DrawElement(document.Slot.Definition.Struct, tag, path, 0, "", ref open));

    private TagStruct DrawElement(
        TagStructDefinition definition, TagStruct holder, IReadOnlyList<(string Block, int Index)> path, int depth,
        string prefix, ref string? open)
    {
        (string blockName, int index) = path[depth];
        TagField field = definition.Fields.First(field => field.Name == blockName);
        var block = (ITagBlock)field.Get(holder);
        string where = $"{prefix}{blockName}[{index}].";
        TagStruct element = depth == path.Count - 1
            ? DrawFields(field.Element!, field.Element!.Fields, block[index], where, ref open)
            : DrawElement(field.Element!, block[index], path, depth + 1, where, ref open);
        return element == block[index] ? holder : definition.With(holder, field, TagEdits.Replace(block, index, element));
    }

    private delegate TagStruct DrawForm(TagStruct tag, ref string? open);

    private string? Draw(TagDocument document, DrawForm drawForm)
    {
        _document = document;
        _renumber = null;
        _isDragging &= ImGui.IsAnyItemActive();
        CheckTag();

        string? open = null;
        ImGui.PushID(document.Path);
        var tag = (Tag)drawForm(document.Slot.Tag, ref open);
        ImGui.PopID();

        if (tag != document.Slot.Tag)
        {
            if (_renumber is var (block, newIndex))
            {
                tag = TagEdits.Renumber(document.Slot.Definition, tag, block, newIndex);
            }

            // Everything from pressing the mouse to letting go is one undo step.
            document.Edit(tag, continues: _isDragging);
            _isDragging = ImGui.IsAnyItemActive();
        }

        return open;
    }

    /// <summary>Checks the tag when it changes, and now and then in case a tag it refers to has changed.</summary>
    private void CheckTag()
    {
        if (_checkedTag != _document.Slot.Tag || ImGui.GetTime() - _checkedAt > 0.5)
        {
            Issues = TagValidator.Validate(_document.Slot);
            _checkedTag = _document.Slot.Tag;
            _checkedAt = ImGui.GetTime();
        }
    }

    /// <summary>Returns the same instance if nothing changed, or a changed copy.</summary>
    private TagStruct DrawFields(
        TagStructDefinition definition, IReadOnlyList<TagField> fields, TagStruct instance, string prefix, ref string? open)
    {
        bool inTable = false;
        foreach (TagField field in fields)
        {
            // Blocks take the full width, so the table of simple fields stops before one.
            bool isBlock = field.Kind == TagFieldKind.Block;
            if (inTable && isBlock)
            {
                ImGui.EndTable();
                inTable = false;
            }
            else if (!inTable && !isBlock)
            {
                inTable = BeginFieldTable();
            }

            object value = field.Get(instance);
            string where = prefix + field.Name;
            object? changed = null;
            ImGui.PushID(field.Name);
            if (isBlock)
            {
                changed = DrawBlock(field, (ITagBlock)value, where, prefix.Length == 0, ref open);
            }
            else if (inTable)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                DrawLabel(field, where);
                ImGui.TableNextColumn();
                ImGui.SetNextItemWidth(-1);
                ImGui.BeginDisabled(field.IsImported && value is not string);
                changed = DrawValue(field, value, ref open);
                ImGui.EndDisabled();
            }

            ImGui.PopID();
            if (changed is not null)
            {
                instance = definition.With(instance, field, changed);
            }
        }

        if (inTable)
        {
            ImGui.EndTable();
        }

        return instance;
    }

    /// <summary>Returns false if there is no room to draw it.</summary>
    private static bool BeginFieldTable()
    {
        float width = ImGui.GetContentRegionAvail().X;
        if (!ImGui.BeginTable("fields", 2))
        {
            return false;
        }

        ImGui.TableSetupColumn("name", ImGuiTableColumnFlags.WidthFixed, MathF.Min(Ui.Size(150), width * 0.35f));
        ImGui.TableSetupColumn("value", ImGuiTableColumnFlags.WidthStretch);
        return true;
    }

    private void DrawLabel(TagField field, string where)
    {
        TagIssue? issue = Issues.Find(issue => issue.Field == where);
        ImGui.AlignTextToFramePadding();
        if (issue is null)
        {
            ImGui.TextUnformatted(field.Label);
        }
        else
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Error);
            ImGui.TextUnformatted(field.Label);
            ImGui.PopStyleColor();
        }

        ShowHelp(issue is null ? field.Help : $"{field.Help}\n\n{issue.Message}");
    }

    private static void ShowHelp(string text)
    {
        if (ImGui.IsItemHovered() && ImGui.BeginTooltip())
        {
            ImGui.TextUnformatted(text);
            ImGui.EndTooltip();
        }
    }

    /// <summary>Returns the new value, or null if it was not changed.</summary>
    private object? DrawValue(TagField field, object value, ref string? open)
    {
        const ImGuiSliderFlags Clamp = ImGuiSliderFlags.AlwaysClamp;
        string unit = field.Unit.Length > 0 ? " " + field.Unit : "";
        float speed = field.Max - field.Min <= 10 ? 0.01f : 0.05f;
        switch (field.Kind)
        {
            case TagFieldKind.Boolean:
                bool on = (bool)value;
                return ImGui.Checkbox("##value", ref on) ? on : null;

            case TagFieldKind.Integer:
                int integer = (int)value;
                int least = ToInteger(field.Min);
                int most = ToInteger(field.Max);
                return ImGui.DragInt("##value", ref integer, 0.1f, least, most, "%d" + unit, Clamp) ? integer : null;

            case TagFieldKind.Real:
                float real = (float)value;
                return ImGui.DragFloat("##value", ref real, speed, field.Min, field.Max, "%.3f" + unit, Clamp) ? real : null;

            case TagFieldKind.Bounds:
                var bounds = (TagBounds)value;
                var pair = new Vector2(bounds.Min, bounds.Max);
                if (!ImGui.DragFloat2("##value", ref pair, speed, field.Min, field.Max, "%.2f" + unit, Clamp))
                {
                    return null;
                }

                // Pushing one end past the other takes the other along with it.
                return pair.X != bounds.Min
                    ? new TagBounds(pair.X, Math.Max(pair.X, pair.Y))
                    : new TagBounds(Math.Min(pair.X, pair.Y), pair.Y);

            case TagFieldKind.Vector:
                var vector = (Vector3)value;
                return ImGui.DragFloat3("##value", ref vector, speed, field.Min, field.Max, "%.2f" + unit, Clamp) ? vector : null;

            case TagFieldKind.Color:
                var color = (TagColor)value;
                var rgb = new Vector3(color.Red, color.Green, color.Blue);
                return ImGui.ColorEdit3("##value", ref rgb, ImGuiColorEditFlags.Float) ? new TagColor(rgb.X, rgb.Y, rgb.Z) : null;

            case TagFieldKind.Text:
                string text = (string)value;
                if (field.IsImported && text.Contains('\n'))
                {
                    ImGui.InputTextMultiline("##value", ref text, (nuint)(text.Length * 4 + 1), new Vector2(-1, Ui.Size(200)), ImGuiInputTextFlags.ReadOnly);
                    return null;
                }

                nuint size = (nuint)Math.Max(4096, text.Length * 4);
                ImGuiInputTextFlags flags = field.IsImported ? ImGuiInputTextFlags.ReadOnly : ImGuiInputTextFlags.None;
                return ImGui.InputText("##value", ref text, size, flags) ? text : null;

            case TagFieldKind.Choice:
                return DrawChoice(field, (int)value);

            case TagFieldKind.Flags:
                return DrawFlags(field, (int)value);

            case TagFieldKind.Reference:
                return DrawReference(field, ((ITagReference)value).Slot, ref open);

            case TagFieldKind.Data:
                ImGui.TextDisabled($"{((TagData)value).Bytes.Length:N0} bytes");
                return null;

            case TagFieldKind.BlockIndex:
                return DrawBlockIndex(field, (int)value);

            default:
                throw new InvalidOperationException($"Unhandled field kind {field.Kind}.");
        }

        static int ToInteger(float value) => (int)Math.Clamp((double)value, int.MinValue, int.MaxValue);
    }

    private static object? DrawChoice(TagField field, int value)
    {
        object? changed = null;
        if (ImGui.BeginCombo("##value", NiceName(field.Choices.First(choice => choice.Value == value).Name)))
        {
            foreach ((string name, int number) in field.Choices)
            {
                if (ImGui.Selectable(NiceName(name), number == value))
                {
                    changed = field.MakeChoice(number);
                }
            }

            ImGui.EndCombo();
        }

        return changed;
    }

    private static object? DrawFlags(TagField field, int value)
    {
        bool changed = false;
        float right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
        bool isFirst = true;
        foreach ((string name, int flag) in field.Choices)
        {
            // Carry on along the line while there is room, then start another.
            string label = NiceName(name);
            float width = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(label).X;
            if (!isFirst)
            {
                ImGui.SameLine();
                if (ImGui.GetCursorPosX() + width > right)
                {
                    ImGui.NewLine();
                }
            }

            changed |= ImGui.CheckboxFlags(label, ref value, flag);
            isFirst = false;
        }

        return changed ? field.MakeChoice(value) : null;
    }

    private object? DrawReference(TagField field, TagSlot? slot, ref string? open)
    {
        object? changed = null;
        float buttons = slot is null ? 0 : Ui.Size(70);
        ImGui.SetNextItemWidth(-buttons - 1);
        if (ImGui.BeginCombo("##value", slot?.Path ?? "(none)", ImGuiComboFlags.HeightLarge))
        {
            if (ImGui.IsWindowAppearing())
            {
                _filter = "";
                _choices = [.. workspace.ListPaths().Where(path => path.EndsWith("." + field.ReferenceType, StringComparison.Ordinal))];
                ImGui.SetKeyboardFocusHere();
            }

            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##filter", "Filter", ref _filter, 256);
            if (ImGui.Selectable("(none)", slot is null))
            {
                changed = field.MakeReference(null);
            }

            foreach (string path in _choices.Where(path => path.Contains(_filter, StringComparison.OrdinalIgnoreCase)))
            {
                if (ImGui.Selectable(path, path == slot?.Path))
                {
                    changed = field.MakeReference(workspace.Library.Load(path));
                }
            }

            ImGui.EndCombo();
        }

        if (slot is not null)
        {
            ImGui.SameLine();
            if (ImGui.Button("Open", new Vector2(-1, 0)))
            {
                open = slot.Path;
            }
        }

        return changed;
    }

    private object? DrawBlockIndex(TagField field, int value)
    {
        TagField list = _document.Slot.Definition.Struct.Fields.First(block => block.Name == field.IndexOf);
        var block = (ITagBlock)list.Get(_document.Slot.Tag);
        object? changed = null;
        if (ImGui.BeginCombo("##value", Name(value)))
        {
            for (int i = -1; i < block.Count; i++)
            {
                if (ImGui.Selectable(Name(i), i == value))
                {
                    changed = i;
                }
            }

            ImGui.EndCombo();
        }

        return changed;

        string Name(int index) => index < 0 ? "(none)"
            : index < block.Count ? ElementName(list, block[index], index)
            : $"{index}: (does not exist)";
    }

    private ITagBlock? DrawBlock(TagField field, ITagBlock block, string where, bool isOnTag, ref string? open)
    {
        ITagBlock original = block;
        Theme.PushSection();
        bool isOpen = ImGui.TreeNodeEx(
            $"{field.Label} ({block.Count})###block", ImGuiTreeNodeFlags.Framed | ImGuiTreeNodeFlags.DefaultOpen);
        Theme.PopSection();
        ShowHelp(field.Help);
        if (!isOpen)
        {
            return null;
        }

        for (int i = 0; i < block.Count; i++)
        {
            ImGui.PushID(i);
            if (_openNext == $"{where}[{i}]")
            {
                ImGui.SetNextItemOpen(true);
                _openNext = null;
            }

            if (ImGui.TreeNodeEx($"{ElementName(field, block[i], i)}###element", ImGuiTreeNodeFlags.SpanAvailWidth))
            {
                TagStruct element = DrawFields(field.Element!, field.Element!.Fields, block[i], $"{where}[{i}].", ref open);
                if (element != block[i])
                {
                    block = TagEdits.Replace(block, i, element);
                }

                ITagBlock? rearranged = field.IsImported ? null : DrawElementButtons(field, block, i, isOnTag);
                ImGui.TreePop();
                if (rearranged is not null)
                {
                    // The numbering just changed, so leave the rest for the next frame.
                    block = rearranged;
                    ImGui.PopID();
                    break;
                }
            }

            ImGui.PopID();
        }

        if (!field.IsImported)
        {
            ImGui.BeginDisabled(block.Count >= field.MaxCount);
            if (ImGui.Button(Theme.WithIcon(Icons.Add, "Add")))
            {
                _openNext = $"{where}[{block.Count}]";
                block = TagEdits.Insert(field, block, block.Count);
            }

            ImGui.EndDisabled();
        }

        ImGui.TreePop();
        return block == original ? null : block;
    }

    /// <summary>Returns the block with an element moved, copied or removed, or null if no button was pressed.</summary>
    private ITagBlock? DrawElementButtons(TagField field, ITagBlock block, int index, bool isOnTag)
    {
        ITagBlock? result = null;
        Func<int, int>? newIndex = null;
        ImGui.BeginDisabled(index == 0);
        if (ImGui.SmallButton("Move up"))
        {
            result = TagEdits.Swap(block, index, index - 1);
            newIndex = old => old == index ? index - 1 : old == index - 1 ? index : old;
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(index == block.Count - 1);
        if (ImGui.SmallButton("Move down"))
        {
            result = TagEdits.Swap(block, index, index + 1);
            newIndex = old => old == index ? index + 1 : old == index + 1 ? index : old;
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(block.Count >= field.MaxCount);
        if (ImGui.SmallButton("Duplicate"))
        {
            result = TagEdits.Insert(field, block, index + 1, block[index]);
            newIndex = old => old > index ? old + 1 : old;
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.SmallButton("Remove"))
        {
            result = TagEdits.Remove(block, index);
            newIndex = old => old == index ? -1 : old > index ? old - 1 : old;
        }

        if (newIndex is not null && isOnTag)
        {
            _renumber = (field.Name, newIndex);
        }

        return result;
    }

    /// <summary>Describes an element by the first thing in it that identifies it.</summary>
    private string ElementName(TagField field, TagStruct element, int index)
    {
        foreach (TagField part in field.Element!.Fields)
        {
            object value = part.Get(element);
            string? name = value switch
            {
                string { Length: > 0 } text => text,
                ITagReference { Slot: TagSlot slot } => slot.Path,
                _ => null,
            };
            if (name is null && part.Kind == TagFieldKind.BlockIndex)
            {
                TagField list = _document.Slot.Definition.Struct.Fields.First(block => block.Name == part.IndexOf);
                var block = (ITagBlock)list.Get(_document.Slot.Tag);
                name = (int)value >= 0 && (int)value < block.Count
                    ? ElementName(list, block[(int)value], (int)value).Split(": ", 2)[^1]
                    : null;
            }

            if (name is not null)
            {
                return $"{index}: {name}";
            }
        }

        return $"{index}: (empty)";
    }

    private static string NiceName(string name) => char.ToUpperInvariant(name[0]) + name[1..].Replace('_', ' ');
}
