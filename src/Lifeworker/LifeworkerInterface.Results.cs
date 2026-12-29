using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;

namespace Lifeworker;

/// <summary>The panels along the bottom: problems, what uses a tag, and what Lifeworker has done.</summary>
public sealed partial class LifeworkerInterface
{
    /// <summary>What the last full check found, or null before the first one.</summary>
    private List<TagIssue>? _issues;

    /// <summary>The tag whose uses are listed. Null to follow the open one.</summary>
    private string? _usesOf;

    /// <summary>What <see cref="_uses"/> was found for. Null once it may be out of date.</summary>
    private string? _usesFoundFor;
    private List<TagUse> _uses = [];

    private void DrawProblems()
    {
        if (ImGui.Button("Check all tags"))
        {
            CheckAll();
        }

        // The open tag is checked as you type. Other tags show what the last full check found.
        List<TagIssue> shown = FindShownIssues();
        ImGui.BeginChild("problems");
        if (shown.Count == 0)
        {
            ImGui.TextDisabled(_issues is not null ? "No problems found."
                : _current is not null ? "Nothing is wrong with this tag."
                : "Press 'Check all tags' to look for problems.");
        }

        for (int i = 0; i < shown.Count; i++)
        {
            ImGui.PushID(i);
            ImGui.PushStyleColor(ImGuiCol.Text, shown[i].IsError ? Theme.Error : Theme.Warning);
            bool isClicked = ImGui.Selectable(shown[i].ToString());
            ImGui.PopStyleColor();
            if (isClicked)
            {
                OpenAt(shown[i].Path, shown[i].Field);
            }

            ImGui.PopID();
        }

        ImGui.EndChild();
    }

    private List<TagIssue> FindShownIssues() =>
    [
        .. _current is null ? [] : _grid.Issues,
        .. (_issues ?? []).Where(issue => issue.Path != _current?.Path),
    ];

    /// <summary>Every tag that uses the open one, or one that was asked about.</summary>
    private void DrawUses()
    {
        if ((_usesOf ?? _current?.Path) is not string target)
        {
            ImGui.TextDisabled("Shows every tag that uses the open one.");
            return;
        }

        // This reads every tag the first time, so it waits until someone looks.
        if (_usesFoundFor != target)
        {
            _uses = _workspace.Library.FindReferences(target);
            _usesFoundFor = target;
        }

        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(_uses.Count == 0 ? $"Nothing uses {target}." : $"{target} is used by:");
        if (_usesOf is not null)
        {
            ImGui.SameLine();
            if (ImGui.Button("Show the open tag's"))
            {
                _usesOf = null;
            }
        }

        ImGui.BeginChild("uses");
        for (int i = 0; i < _uses.Count; i++)
        {
            ImGui.PushID(i);
            if (TagLabel.Selectable(_uses[i].Path, false, $"{TagLabel.FindFolder(_uses[i].Path)}   as {_uses[i].Field}"))
            {
                OpenAt(_uses[i].Path, _uses[i].Field);
            }

            ImGui.PopID();
        }

        ImGui.EndChild();
    }

    private void ShowUses(string path)
    {
        _usesOf = path == _current?.Path ? null : path;
        _usesFoundFor = null;
        _layout.Show(UsesPanel);
    }

    private void CheckAll()
    {
        _issues = _workspace.CheckAll();
        _layout.Show(ProblemsPanel);
    }

    /// <summary>What has been reloaded, imported or sent to Blender, newest last.</summary>
    private void DrawOutput()
    {
        if (_output.Count == 0)
        {
            ImGui.TextDisabled("Shows tags that were reloaded or imported again, and anything that went wrong with either.");
            return;
        }

        foreach (EditorMessage message in _output)
        {
            if (message.IsError)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Error);
            }

            ImGui.PushTextWrapPos();
            ImGui.TextUnformatted(message.Text);
            ImGui.PopTextWrapPos();
            if (message.IsError)
            {
                ImGui.PopStyleColor();
            }
        }

        // Stay at the newest line unless the user has scrolled up to read.
        if (ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 1)
        {
            ImGui.SetScrollHereY(1);
        }
    }
}
