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
    /// <summary>What the names of the four fields that are one setting at each difficulty start with, in order.</summary>
    private static readonly string[] Difficulties = ["easy_", "normal_", "hard_", "impossible_"];

    /// <summary>How wide a form's column of names is.</summary>
    private const float NameWidth = 195;

    private TagDocument _document = null!;
    private bool _isDragging;
    private string _filter = "";
    private List<string> _choices = [];
    private (string Block, Func<int, int> NewIndex)? _renumber;
    private string? _openNext;

    /// <summary>True while drawing a whole tag's form, which marks what has been changed and leaves showing help to its owner.</summary>
    private bool _isForm;

    private Tag? _checkedTag;
    private double _checkedAt;

    /// <summary>What is wrong with the tag being shown.</summary>
    public List<TagIssue> Issues { get; private set; } = [];

    /// <summary>The field the mouse was on in the last form drawn, and what is wrong with it if anything is.</summary>
    public (TagField Field, string? Problem)? Pointed { get; private set; }

    /// <summary>A field on the tag to bring into view, by the name it has in files. Cleared once it has been.</summary>
    public string? ScrollTo { get; set; }

    /// <summary>Draws a tag's form and applies any change to the document.</summary>
    /// <param name="filter">Which fields to show. What a search finds is under a heading for each group.</param>
    /// <returns>The path of a tag the user asked to open, or null.</returns>
    public string? DrawForm(TagDocument document, FieldFilter filter)
    {
        TagStructDefinition definition = document.Slot.Definition.Struct;
        _isForm = true;
        Pointed = null;
        string? opened = Draw(document, (TagStruct tag, ref string? open) =>
        {
            TagStruct shown = tag;
            foreach (string group in definition.Groups)
            {
                List<TagField> fields = [.. definition.Fields.Where(field => field.Group == group && filter.Shows(definition, shown, field))];
                if (fields.Count > 0)
                {
                    if (filter.Finds && group.Length > 0)
                    {
                        ImGui.SeparatorText(group);
                    }

                    tag = DrawFields(definition, fields, tag, "", ref open);
                }
            }

            return tag;
        });
        _isForm = false;
        return opened;
    }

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

    private delegate TagStruct Form(TagStruct tag, ref string? open);

    private string? Draw(TagDocument document, Form form)
    {
        _document = document;
        _renumber = null;
        _isDragging &= ImGui.IsAnyItemActive();
        CheckTag();

        string? open = null;
        ImGui.PushID(document.Path);
        var tag = (Tag)form(document.Slot.Tag, ref open);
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
        bool isMarked = _isForm && prefix.Length == 0;
        bool inTable = false;
        for (int i = 0; i < fields.Count; i++)
        {
            TagField field = fields[i];
            if (IsForEachDifficulty(fields, i))
            {
                if (inTable)
                {
                    ImGui.EndTable();
                    inTable = false;
                }

                int first = i;
                while (IsForEachDifficulty(fields, i))
                {
                    i += Difficulties.Length;
                }

                instance = DrawDifficulties(definition, [.. fields.Skip(first).Take(i - first)], instance, prefix);
                i--;
                continue;
            }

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
            bool isChanged = isMarked && FieldFilter.IsChanged(definition, instance, field);
            ImGui.PushID(field.Name);
            if (isBlock)
            {
                BringIntoView(field, prefix);
                changed = DrawBlock(field, (ITagBlock)value, where, prefix.Length == 0, ref open);
            }
            else if (inTable)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                Vector2 start = ImGui.GetCursorScreenPos();
                BringIntoView(field, prefix);
                if (isMarked)
                {
                    DrawMark(isChanged);
                }

                DrawLabel(field, where);
                ImGui.TableNextColumn();
                ImGui.BeginGroup();
                ImGui.SetNextItemWidth(-1);
                ImGui.BeginDisabled(field.IsImported && value is not string);
                changed = DrawValue(field, value, ref open);
                ImGui.EndDisabled();
                ImGui.EndGroup();
                float bottom = ImGui.GetItemRectMax().Y;
                if (_isForm)
                {
                    ImGui.TableNextColumn();
                    if (isChanged && DrawReset())
                    {
                        changed = field.Get(definition.Defaults);
                    }

                    NotePointed(field, where, start.Y, bottom);
                }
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

    /// <summary>True if four fields from here on are one setting, at each of the four difficulties.</summary>
    private static bool IsForEachDifficulty(IReadOnlyList<TagField> fields, int index)
    {
        if (index + Difficulties.Length > fields.Count || !fields[index].Name.StartsWith(Difficulties[0], StringComparison.Ordinal))
        {
            return false;
        }

        string setting = fields[index].Name[Difficulties[0].Length..];
        for (int i = 0; i < Difficulties.Length; i++)
        {
            if (fields[index + i].Kind != TagFieldKind.Real || fields[index + i].Name != Difficulties[i] + setting)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Draws settings that each difficulty has its own value for: a row for each, with a column for every difficulty.</summary>
    /// <param name="fields">Four for each row.</param>
    private TagStruct DrawDifficulties(TagStructDefinition definition, List<TagField> fields, TagStruct instance, string prefix)
    {
        float width = ImGui.GetContentRegionAvail().X;
        if (!ImGui.BeginTable("difficulties", Difficulties.Length + 2))
        {
            return instance;
        }

        float name = MathF.Min(Ui.Size(NameWidth), width * 0.35f);
        float reset = ImGui.GetFrameHeight();
        float value = MathF.Min(Ui.Size(105), (width - name - reset) / Difficulties.Length - ImGui.GetStyle().CellPadding.X * 2);
        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, name);
        foreach (string difficulty in Difficulties)
        {
            ImGui.TableSetupColumn(TagLabel.Nice(difficulty).Trim(), ImGuiTableColumnFlags.WidthFixed, value);
        }

        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, reset);
        ImGui.TableNextRow();
        for (int i = 0; i < Difficulties.Length; i++)
        {
            ImGui.TableSetColumnIndex(i + 1);
            ImGui.TextDisabled(TagLabel.Nice(Difficulties[i]).Trim());
        }

        for (int first = 0; first < fields.Count; first += Difficulties.Length)
        {
            List<TagField> row = fields.GetRange(first, Difficulties.Length);
            TagStruct before = instance;
            bool isChanged = row.Any(field => FieldFilter.IsChanged(definition, before, field));
            ImGui.PushID(row[0].Name);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            float top = ImGui.GetCursorScreenPos().Y;
            DrawMark(isChanged);
            ImGui.AlignTextToFramePadding();
            bool isWrong = row.Any(field => Issues.Exists(issue => issue.Field == prefix + field.Name));
            ImGui.TextColored(isWrong ? Theme.Error : ImGui.GetStyle().Colors[(int)ImGuiCol.Text], TagLabel.Nice(row[0].Name[Difficulties[0].Length..]));
            foreach (TagField field in row)
            {
                BringIntoView(field, prefix);
                ImGui.TableNextColumn();
                ImGui.PushID(field.Name);
                ImGui.SetNextItemWidth(-1);
                string? open = null;
                if (DrawValue(field, field.Get(instance), ref open) is object changed)
                {
                    instance = definition.With(instance, field, changed);
                }

                ImGui.PopID();
                if (ImGui.IsItemHovered())
                {
                    NotePointed(field, prefix + field.Name, top, ImGui.GetItemRectMax().Y);
                }
            }

            if (Pointed is not var (pointed, _) || !row.Contains(pointed))
            {
                NotePointed(row[0], prefix + row[0].Name, top, ImGui.GetItemRectMax().Y);
            }

            ImGui.TableNextColumn();
            if (isChanged && DrawReset())
            {
                foreach (TagField field in row)
                {
                    instance = definition.With(instance, field, field.Get(definition.Defaults));
                }
            }

            ImGui.PopID();
        }

        ImGui.EndTable();
        return instance;
    }

    /// <summary>Leaves room before a label, with a dot in it if the field has been changed.</summary>
    private static void DrawMark(bool isChanged)
    {
        float room = Ui.Size(14);
        if (isChanged)
        {
            Vector2 middle = ImGui.GetCursorScreenPos() + new Vector2(room * 0.35f, ImGui.GetFrameHeight() / 2);
            ImGui.GetWindowDrawList().AddCircleFilled(middle, Ui.Size(3.5f), ImGui.GetColorU32(Theme.Accent));
        }

        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + room);
    }

    /// <summary>Returns true when pressed.</summary>
    private static bool DrawReset()
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
        bool isPressed = ImGui.Button($"{Theme.IconOr(Icons.Undo, "x")}###reset", new Vector2(ImGui.GetFrameHeight()));
        ImGui.PopStyleColor(3);
        ImGui.SetItemTooltip("Back to the default");
        return isPressed;
    }

    private void BringIntoView(TagField field, string prefix)
    {
        if (_isForm && prefix.Length == 0 && field.Name == ScrollTo)
        {
            ImGui.SetScrollHereY(0.3f);
            ScrollTo = null;
        }
    }

    /// <summary>Remembers a field if the mouse is anywhere on its row.</summary>
    private void NotePointed(TagField field, string where, float top, float bottom)
    {
        // Rows meet halfway across the gap between them, so that the help does not flicker on the way from one to the next.
        float y = ImGui.GetIO().MousePos.Y;
        float gap = ImGui.GetStyle().CellPadding.Y;
        if (_isForm && y >= top - gap && y < bottom + gap && ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem))
        {
            Pointed = (field, Issues.Find(issue => issue.Field == where)?.Message);
        }
    }

    /// <summary>Returns false if there is no room to draw it.</summary>
    private bool BeginFieldTable()
    {
        float width = ImGui.GetContentRegionAvail().X;
        if (_isForm)
        {
            // The values keep to a width that is easy to read across, however wide the panel is.
            float name = MathF.Min(Ui.Size(NameWidth), width * 0.4f);
            float reset = ImGui.GetFrameHeight();
            if (!ImGui.BeginTable("fields", 3))
            {
                return false;
            }

            float room = width - name - reset - ImGui.GetStyle().CellPadding.X * 6;
            ImGui.TableSetupColumn("name", ImGuiTableColumnFlags.WidthFixed, name);
            ImGui.TableSetupColumn("value", ImGuiTableColumnFlags.WidthFixed, Math.Clamp(room, 1, Ui.Size(470)));
            ImGui.TableSetupColumn("reset", ImGuiTableColumnFlags.WidthFixed, reset);
            return true;
        }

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

        if (_isForm)
        {
            // A long name is cut off by its column, so it can be read here. The rest of the help is below the form.
            if (ImGui.CalcTextSize(field.Label).X > ImGui.GetContentRegionAvail().X)
            {
                ImGui.SetItemTooltip(field.Label);
            }

            return;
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
        // Numbers are written with only the decimals they need, so dragging must not round to what is written.
        const ImGuiSliderFlags Clamp = ImGuiSliderFlags.AlwaysClamp | ImGuiSliderFlags.NoRoundToFormat;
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
                return ImGui.DragFloat("##value", ref real, speed, field.Min, field.Max, FindFormat(real) + unit, Clamp) ? Tidy(real) : null;

            case TagFieldKind.Bounds:
                var bounds = (TagBounds)value;
                var pair = new Vector2(bounds.Min, bounds.Max);
                if (!ImGui.DragFloat2("##value", ref pair, speed, field.Min, field.Max, FindFormat(pair.X, pair.Y) + unit, Clamp))
                {
                    return null;
                }

                pair = new Vector2(Tidy(pair.X), Tidy(pair.Y));

                // Pushing one end past the other takes the other along with it.
                return pair.X != bounds.Min
                    ? new TagBounds(pair.X, Math.Max(pair.X, pair.Y))
                    : new TagBounds(Math.Min(pair.X, pair.Y), pair.Y);

            case TagFieldKind.Vector:
                var vector = (Vector3)value;
                return ImGui.DragFloat3("##value", ref vector, speed, field.Min, field.Max, FindFormat(vector.X, vector.Y, vector.Z) + unit, Clamp)
                    ? new Vector3(Tidy(vector.X), Tidy(vector.Y), Tidy(vector.Z)) : null;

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

        // Dragging gives long numbers that nobody chose. What is typed is left as it is.
        static float Tidy(float value) => ImGui.IsMouseDown(ImGuiMouseButton.Left) ? MathF.Round(value, 3) : value;

        static string FindFormat(params ReadOnlySpan<float> values)
        {
            int decimals = 0;
            foreach (float value in values)
            {
                while (decimals < 4 && MathF.Abs(value - (float)Math.Round(value, decimals)) > 0.00001f)
                {
                    decimals++;
                }
            }

            return $"%.{decimals}f";
        }
    }

    private static object? DrawChoice(TagField field, int value)
    {
        object? changed = null;
        if (ImGui.BeginCombo("##value", TagLabel.Nice(field.Choices.First(choice => choice.Value == value).Name)))
        {
            foreach ((string name, int number) in field.Choices)
            {
                if (ImGui.Selectable(TagLabel.Nice(name), number == value))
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
        bool isFirst = true;
        foreach ((string name, int flag) in field.Choices)
        {
            // Carry on along the line while there is room, then start another.
            string label = TagLabel.Nice(name);
            if (!isFirst)
            {
                Ui.SameLineIfRoom(Ui.FindCheckboxWidth(label));
            }

            changed |= ImGui.CheckboxFlags(label, ref value, flag);
            isFirst = false;
        }

        return changed ? field.MakeChoice(value) : null;
    }

    private object? DrawReference(TagField field, TagSlot? slot, ref string? open)
    {
        object? changed = null;
        float buttons = slot is null ? 0 : Ui.Size(60);
        ImGui.SetNextItemWidth(-buttons - 1);

        // What is chosen is written over the box here, since the box itself can only show plain words.
        ImDrawListPtr lines = ImGui.GetWindowDrawList();
        Vector2 start = ImGui.GetCursorScreenPos();
        float right = start.X + ImGui.CalcItemWidth() - ImGui.GetFrameHeight();
        ImGui.SetNextWindowSizeConstraints(Ui.Size(340, 0), new Vector2(float.MaxValue, Ui.Size(420)));
        bool isOpen = ImGui.BeginCombo("##value", slot is null ? "(none)" : "", ImGuiComboFlags.HeightLarge);
        if (slot is not null)
        {
            TagLabel.Draw(lines, start + ImGui.GetStyle().FramePadding, right, slot.Path, TagLabel.FindFolder(slot.Path));
        }

        if (isOpen)
        {
            if (ImGui.IsWindowAppearing())
            {
                _filter = "";
                _choices = [.. workspace.ListPaths().Where(path => path.EndsWith("." + field.ReferenceType, StringComparison.Ordinal))];
                ImGui.SetKeyboardFocusHere();
            }

            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##filter", "Search", ref _filter, 256);
            if (ImGui.Selectable("(none)", slot is null))
            {
                changed = field.MakeReference(null);
            }

            foreach (string path in _choices.Where(path => TagLabel.IsFound(path, _filter)))
            {
                if (TagLabel.Selectable(path, path == slot?.Path))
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
        if (_isForm)
        {
            NotePointed(field, where, ImGui.GetItemRectMin().Y, ImGui.GetItemRectMax().Y);
        }
        else
        {
            ShowHelp(field.Help);
        }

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

    /// <summary>
    /// Describes an element by the first thing in it that identifies it, and where it is if it is somewhere.
    /// One with nothing to identify it is described by the first few values that were changed in it.
    /// </summary>
    private string ElementName(TagField field, TagStruct element, int index)
    {
        if (FindName(field, element) is string name)
        {
            TagField? place = field.Element!.Fields.FirstOrDefault(part => part.Name == "position" && part.Kind == TagFieldKind.Vector);
            return place?.Get(element) is Vector3 position
                ? $"{index}: {name}, at {position.X:0.##}, {position.Y:0.##}, {position.Z:0.##}"
                : $"{index}: {name}";
        }

        string values = string.Join(", ", field.Element!.Fields
            .Where(part => FieldFilter.IsChanged(field.Element, element, part))
            .Select(part => DescribeValue(part, part.Get(element)))
            .Where(text => text is not null)
            .Take(3));
        return $"{index}: {(values.Length > 0 ? values : "(nothing set)")}";
    }

    /// <summary>Such as "Count 8". Null for what cannot be said in a few words.</summary>
    private static string? DescribeValue(TagField field, object value) => value switch
    {
        true => field.Label,
        false => $"Not {field.Label.ToLowerInvariant()}",
        int number when field.Kind is TagFieldKind.Integer => $"{field.Label} {number}",
        float number => $"{field.Label} {number:0.###}",
        TagBounds bounds => $"{field.Label} {bounds.Min:0.###} to {bounds.Max:0.###}",
        Vector3 vector => $"{field.Label} {vector.X:0.##}, {vector.Y:0.##}, {vector.Z:0.##}",
        ITagBlock block => $"{field.Label} ({block.Count})",
        Enum when field.Kind == TagFieldKind.Choice => $"{field.Label} {TagLabel.Nice(field.Choices.First(choice => choice.Value == (int)value).Name).ToLowerInvariant()}",
        _ => null,
    };

    /// <summary>What an element is known by: its name, or the tag it is about. Null if it has neither.</summary>
    private string? FindName(TagField field, TagStruct element)
    {
        foreach (TagField part in field.Element!.Fields)
        {
            object value = part.Get(element);
            string? name = value switch
            {
                string { Length: > 0 } text => text,
                ITagReference { Slot: TagSlot slot } => TagLabel.FindName(slot.Path),
                _ => null,
            };
            if (name is null && part.Kind == TagFieldKind.BlockIndex)
            {
                TagField list = _document.Slot.Definition.Struct.Fields.First(block => block.Name == part.IndexOf);
                var block = (ITagBlock)list.Get(_document.Slot.Tag);
                name = (int)value >= 0 && (int)value < block.Count
                    ? FindName(list, block[(int)value])
                    : null;
            }

            if (name is not null)
            {
                return name;
            }
        }

        return null;
    }
}
