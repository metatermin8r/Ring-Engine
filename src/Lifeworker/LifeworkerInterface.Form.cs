using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;

namespace Lifeworker;

/// <summary>The Form panel: the open tags, and the fields of the one in front, a group at a time.</summary>
public sealed partial class LifeworkerInterface
{
    /// <summary>What has been typed to find a field, and whether only changed ones are shown. Both are for the tag in front.</summary>
    private string _search = "";
    private bool _onlyChanged;
    private bool _focusSearch;
    private TagDocument? _searched;

    /// <summary>The group last looked at in each type of tag, so that going from one weapon to another stays on Heat.</summary>
    private readonly Dictionary<string, string> _groups = [];

    /// <summary>A field to show once its tag is in front.</summary>
    private (TagDocument Document, string Field)? _showField;

    private void DrawTabs()
    {
        _current = null;
        if (_select is not null && !_workspace.Documents.Contains(_select))
        {
            _select = null;
        }

        if (_workspace.Documents.Count == 0)
        {
            ImGui.TextDisabled("Pick a tag on the left, press Ctrl+P to find one by name, or press New.");
            return;
        }

        if (!ImGui.BeginTabBar("tabs", ImGuiTabBarFlags.Reorderable | ImGuiTabBarFlags.FittingPolicyScroll | ImGuiTabBarFlags.AutoSelectNewTabs))
        {
            return;
        }

        foreach (TagDocument document in _workspace.Documents.ToList())
        {
            // A tab asked for comes to the front a frame later, so it is asked for until it has.
            ImGuiTabItemFlags flags = (document.IsDirty ? ImGuiTabItemFlags.UnsavedDocument : ImGuiTabItemFlags.None)
                | (_select == document ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None);
            bool open = true;
            bool isInFront = ImGui.BeginTabItem($"{TagLabel.FindName(document.Path)}###{document.Path}", ref open, flags);
            ImGui.SetItemTooltip(document.Path);
            if (isInFront)
            {
                _current = document;
                DrawDocument(document);
                ImGui.EndTabItem();
            }

            if (!open)
            {
                RequestClose(document);
            }
        }

        ImGui.EndTabBar();
        if (_select == _current)
        {
            _select = null;
        }

        if (_select is null && _current is not null)
        {
            _history.Visit(_current.Slot);
        }
    }

    private void DrawDocument(TagDocument document)
    {
        string type = document.Slot.Definition.Name;
        TagStructDefinition definition = document.Slot.Definition.Struct;
        if (_searched != document)
        {
            (_searched, _search, _onlyChanged) = (document, "", false);
        }

        if (_showField is var (target, wanted) && target == document)
        {
            // Problems and uses name a field in full, such as crates[3].palette. The form can go to the list it is in.
            string name = wanted.Split('.', '[')[0];
            if (definition.Fields.FirstOrDefault(field => field.Name == name) is TagField field)
            {
                (_search, _onlyChanged, _groups[type]) = ("", false, field.Group);
                _grid.ScrollTo = name;
            }

            _showField = null;
        }

        DrawHeading(document);
        if (!_groups.TryGetValue(type, out string? group) || !definition.Groups.Contains(group))
        {
            group = definition.Groups[0];
        }

        float helpHeight = ImGui.GetTextLineHeightWithSpacing() * 3 + ImGui.GetStyle().WindowPadding.Y;
        ImGui.BeginChild("groups and fields", new Vector2(0, -helpHeight));
        if (definition.Groups.Length > 1)
        {
            ImGui.BeginChild("groups", Ui.Size(170, 0), ImGuiChildFlags.ResizeX);
            DrawGroups(document, group);
            ImGui.EndChild();
            ImGui.SameLine();
        }

        // Each group has its own place to be scrolled to.
        var filter = new FieldFilter(_groups.GetValueOrDefault(type, group), _search, _onlyChanged);
        ImGui.BeginChild(filter.Finds ? $"found in {document.Path}" : $"{filter.Group} of {document.Path}");
        if (_grid.DrawForm(document, filter) is string path)
        {
            Open(path);
        }

        if (filter.Finds && !definition.Fields.Any(field => filter.Shows(definition, document.Slot.Tag, field)))
        {
            ImGui.TextDisabled(string.IsNullOrWhiteSpace(_search) ? "Everything here is at its default."
                : _onlyChanged ? "No changed field matches that." : "No field matches that.");
        }

        ImGui.EndChild();
        ImGui.EndChild();
        DrawHelp();
    }

    /// <summary>What the tag is, the box to find a field in, and what can be done with this type of tag.</summary>
    private void DrawHeading(TagDocument document)
    {
        Theme.Title(TagLabel.Nice(TagLabel.FindName(document.Path)));
        ImGui.TextDisabled(DescribePlace(document.Path));
        if (_focusSearch)
        {
            ImGui.SetKeyboardFocusHere();
            _focusSearch = false;
        }

        ImGui.SetNextItemWidth(MathF.Min(Ui.Size(260), ImGui.GetContentRegionAvail().X * 0.5f));
        ImGui.InputTextWithHint("##search", "Search fields (Ctrl+F)", ref _search, 256);
        ImGui.SameLine();
        if (Theme.Toggle("Changed", _onlyChanged))
        {
            _onlyChanged = !_onlyChanged;
        }

        ImGui.SetItemTooltip("Show only the fields that are not at their default.");
        DrawActions(document);
        ImGui.Spacing();
    }

    /// <summary>Buttons that only some types of tag have, on the line that was just drawn.</summary>
    private void DrawActions(TagDocument document)
    {
        if (document.Slot.Tag is ModelTag or AnimationGraphTag)
        {
            ImGui.SameLine();

            // What Tool's import does, from the source the tag remembers.
            bool hasSource = Engine.Core.Importing.Importer.FindSource(_workspace.Library, document.Slot.Tag) is not null;
            ImGui.BeginDisabled(!hasSource || document.IsDirty);
            if (ImGui.Button("Import again"))
            {
                Report(_follower.ImportAgain(document.Path));
            }

            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            {
                ImGui.SetTooltip(!hasSource ? "Its source file is not in the data folder."
                    : document.IsDirty ? "Save it or undo your changes first."
                    : "Reads its source file again. What you set by hand is kept.\nThis also happens by itself when the source file changes.");
            }

        }

        if (document.Slot.Tag is CrateTag crate)
        {
            ImGui.SameLine();

            // What Builder's Generate Crate Markers does for every crate in a level, for this one.
            TagDocument? model = _workspace.Documents.FirstOrDefault(open => open.Slot == crate.Model.Slot);
            string? why = crate.Model.Slot is not { State: TagState.Loaded } ? "It has no model to put markers on."
                : document.IsDirty ? "Save it or undo your changes first."
                : model is { IsDirty: true } ? "Its model is open with unsaved changes. Save or undo those first."
                : null;
            ImGui.BeginDisabled(why is not null);
            if (ImGui.Button("Generate markers"))
            {
                GenerateMarkers(document.Path);
            }

            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            {
                ImGui.SetTooltip(why ?? "Puts markers on its model for where it can be vaulted, climbed and hidden behind,\nworked out from its size. Markers of those kinds made before are replaced.");
            }

        }
    }

    /// <summary>The list of groups. Each has how many of its fields are changed, or while finding, how many were found.</summary>
    private void DrawGroups(TagDocument document, string chosen)
    {
        TagStructDefinition definition = document.Slot.Definition.Struct;
        var filter = new FieldFilter(chosen, _search, _onlyChanged);
        foreach (string group in definition.Groups)
        {
            List<TagField> fields = [.. definition.Fields.Where(field => field.Group == group)];
            int changed = fields.Count(field => FieldFilter.IsChanged(definition, document.Slot.Tag, field));

            // A list that has something in it makes its group bright, but is not counted: "Crates 1" would look like one crate.
            int count = filter.Finds
                ? fields.Count(field => filter.Shows(definition, document.Slot.Tag, field))
                : fields.Count(field => field.Kind != TagFieldKind.Block && FieldFilter.IsChanged(definition, document.Slot.Tag, field));
            bool isUsed = filter.Finds ? count > 0 : changed > 0;
            bool isWrong = _grid.Issues.Exists(issue => issue.IsError && fields.Exists(field => issue.Field.Split('.', '[')[0] == field.Name));

            // One where nothing is changed is most likely one this tag does not use.
            Vector4 color = isWrong ? Theme.Error : ImGui.GetStyle().Colors[(int)(isUsed ? ImGuiCol.Text : ImGuiCol.TextDisabled)];
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            bool isClicked = ImGui.Selectable(group, !filter.Finds && group == chosen);
            ImGui.PopStyleColor();
            ImGui.SetItemTooltip(changed == 0 ? $"All {fields.Count} are at their defaults." : $"{changed} of {fields.Count} changed.");
            if (count > 0)
            {
                WriteCount(count);
            }

            if (isClicked)
            {
                (_groups[document.Slot.Definition.Name], _search, _onlyChanged) = (group, "", false);
            }
        }
    }

    /// <summary>Under the form: what the field under the mouse does, and what is wrong with it.</summary>
    private void DrawHelp()
    {
        ImGui.Separator();
        ImGui.BeginChild("help");
        if (_grid.Pointed is var (field, problem))
        {
            ImGui.PushTextWrapPos();
            if (problem is not null)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Error);
                ImGui.TextUnformatted(problem);
                ImGui.PopStyleColor();
            }

            ImGui.TextUnformatted($"{field.Label}. {field.Help}");
            ImGui.PopTextWrapPos();
        }
        else
        {
            ImGui.TextDisabled("Rest the mouse on a field to read what it does.");
        }

        ImGui.EndChild();
    }
}
