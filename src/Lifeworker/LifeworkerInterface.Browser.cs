using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;

namespace Lifeworker;

/// <summary>The Tags panel: every tag, by its type or by its folder.</summary>
public sealed partial class LifeworkerInterface
{
    private bool _isByFolder;

    private void DrawBrowser()
    {
        if (ImGui.Button(Theme.WithIcon(Icons.Add, "New")))
        {
            StartNewTag();
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##filter", "Search tags", ref _filter, 256);
        if (Theme.Toggle("By type", !_isByFolder))
        {
            _isByFolder = false;
        }

        ImGui.SameLine();
        if (Theme.Toggle("By folder", _isByFolder))
        {
            _isByFolder = true;
        }

        List<string> found = [.. _paths.Where(path => TagLabel.IsFound(path, _filter))];
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(_filter.Length > 0 ? $"{found.Count} found" : $"{found.Count} tags");
        ImGui.BeginChild("tags");
        if (_filter.Length == 0)
        {
            DrawRecent();
        }

        if (_isByFolder)
        {
            DrawFolders(found);
        }
        else
        {
            DrawTypes(found);
        }

        if (found.Count == 0)
        {
            ImGui.TextDisabled("No tag is called that.");
        }

        ImGui.EndChild();
    }

    /// <summary>The last few tags looked at, once there is more than one.</summary>
    private void DrawRecent()
    {
        List<TagSlot> recent = [.. _history.FindRecent(6)];
        if (recent.Count < 2 || !ImGui.TreeNodeEx("Recent", ImGuiTreeNodeFlags.SpanAvailWidth | ImGuiTreeNodeFlags.DefaultOpen))
        {
            return;
        }

        foreach (TagSlot slot in recent)
        {
            DrawTag(slot.Path, DescribePlace(slot.Path));
        }

        ImGui.TreePop();
    }

    private void DrawTypes(List<string> paths)
    {
        if (_filter.Length > 0)
        {
            // Few enough to see at once, so the best come first and nothing has to be opened.
            foreach (string path in TagLabel.Search(paths, _filter))
            {
                DrawTag(path, DescribePlace(path));
            }

            return;
        }

        foreach (IGrouping<string, string> type in paths.GroupBy(TagLabel.FindType).OrderBy(type => type.Key, StringComparer.Ordinal))
        {
            Vector2 start = ImGui.GetCursorScreenPos();
            bool isOpen = ImGui.TreeNodeEx($"###{type.Key}", ImGuiTreeNodeFlags.SpanAvailWidth);
            WriteCount(type.Count());
            (char icon, uint color) = TagLabel.FindIcon(type.Key);
            ImDrawListPtr lines = ImGui.GetWindowDrawList();
            start.X += ImGui.GetTreeNodeToLabelSpacing();
            lines.AddText(start, color, Theme.IconOr(icon, ""));
            lines.AddText(start + Ui.Size(22, 0), ImGui.GetColorU32(ImGuiCol.Text), TagLabel.Nice(type.Key));
            if (isOpen)
            {
                foreach (string path in type.OrderBy(TagLabel.FindName, StringComparer.Ordinal))
                {
                    DrawTag(path, TagLabel.FindFolder(path));
                }

                ImGui.TreePop();
            }
        }
    }

    /// <summary>For a list of tags of many types, where one name can be several: a sergeant is an actor, an actor variant and a biped.</summary>
    private static string DescribePlace(string path)
    {
        string type = TagLabel.Nice(TagLabel.FindType(path));
        string folder = TagLabel.FindFolder(path);
        return folder.Length > 0 ? $"{type} in {folder}" : type;
    }

    /// <summary>Writes how many are inside, at the end of the row that was just drawn.</summary>
    private static void WriteCount(int count)
    {
        string text = count.ToString();
        var place = new Vector2(ImGui.GetItemRectMax().X - ImGui.CalcTextSize(text).X - Ui.Size(6), (ImGui.GetItemRectMin().Y + ImGui.GetItemRectMax().Y - ImGui.GetTextLineHeight()) / 2);
        ImGui.GetWindowDrawList().AddText(place, ImGui.GetColorU32(ImGuiCol.TextDisabled), text);
    }

    private void DrawFolders(List<string> paths)
    {
        // A tag or a folder can be dragged onto a folder to move it there.
        _dropFolder = null;
        if (_dragged is not null)
        {
            ImGui.Selectable("(the top folder)");
            NoteDropTarget("");
        }

        DrawFolder(paths, "");
        if (_dragged is null)
        {
            return;
        }

        ImGui.SetTooltip(_dropFolder is null ? $"Move {_dragged}: drop it on a folder" : $"Move {_dragged} to {(_dropFolder.Length == 0 ? "the top folder" : _dropFolder)}");
        if (ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            return;
        }

        if (_dropFolder is not null)
        {
            // Dragging one of several picked tags takes them all.
            if (_selected.Count > 1 && _selected.Contains(_dragged))
            {
                StartMoves([.. _selected], _dropFolder);
            }
            else
            {
                StartMove(_dragged, _dropFolder);
            }
        }

        _dragged = null;
    }

    /// <summary>Call after drawing a row. Dragging from it starts a move of what it stands for.</summary>
    private void NoteDragSource(string path)
    {
        if (_dragged is null && ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
        {
            _dragged = path;
        }
    }

    /// <summary>Call after drawing a folder's row. While something is dragged over it, it is where a drop would go.</summary>
    private void NoteDropTarget(string folder)
    {
        if (_dragged is not null && _dragged != folder
            && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem | ImGuiHoveredFlags.AllowWhenOverlappedByItem))
        {
            _dropFolder = folder;
            ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), ImGui.GetColorU32(ImGuiCol.DragDropTarget));
        }
    }

    /// <param name="paths">Every tag somewhere inside the folder, in order.</param>
    private void DrawFolder(List<string> paths, string folder)
    {
        foreach (IGrouping<string, string> child in paths
            .Where(path => path.IndexOf('/', folder.Length) >= 0)
            .GroupBy(path => path[folder.Length..path.IndexOf('/', folder.Length)]))
        {
            if (_filter.Length > 0)
            {
                // What was searched for is in here, so show it.
                ImGui.SetNextItemOpen(true);
            }

            bool isOpen = ImGui.TreeNodeEx($"{child.Key}###{child.Key}", ImGuiTreeNodeFlags.SpanAvailWidth);
            WriteCount(child.Count());
            NoteDragSource(folder + child.Key);
            NoteDropTarget(folder + child.Key);
            if (ImGui.BeginPopupContextItem())
            {
                if (ImGui.MenuItem("Rename..."))
                {
                    StartRename(folder + child.Key);
                }

                ImGui.EndPopup();
            }

            if (isOpen)
            {
                DrawFolder([.. child], $"{folder}{child.Key}/");
                ImGui.TreePop();
            }
        }

        foreach (string path in paths.Where(path => path.IndexOf('/', folder.Length) < 0))
        {
            DrawTag(path, TagLabel.Nice(TagLabel.FindType(path)));
            NoteDragSource(path);
        }
    }

    /// <summary>A tag's row, with everything that can be done to it from the list.</summary>
    /// <param name="note">What to write dimly after its name.</param>
    private void DrawTag(string path, string note)
    {
        if (TagLabel.Selectable(path, path == _current?.Path || _selected.Contains(path), IsUnsaved(path) ? $"{note}  (not saved)" : note) && _dragged is null)
        {
            if (ImGui.GetIO().KeyCtrl)
            {
                // With Ctrl held, a click picks a tag or lets it go, and opens nothing.
                if (!_selected.Remove(path))
                {
                    _selected.Add(path);
                }
            }
            else
            {
                _selected.Clear();
                _selected.Add(path);
                Open(path);
            }
        }

        if (ImGui.BeginPopupContextItem())
        {
            // What it is done to: every picked tag if this is one of several, and otherwise this one.
            bool isMany = _selected.Count > 1 && _selected.Contains(path);
            if (ImGui.MenuItem("What uses this?"))
            {
                ShowUses(path);
            }

            if (ImGui.MenuItem("Copy its path"))
            {
                ImGui.SetClipboardText(path);
            }

            if (ImGui.MenuItem("Rename...", "", false, !isMany))
            {
                StartRename(path);
            }

            if (ImGui.MenuItem(isMany ? $"Delete these {_selected.Count} tags..." : "Delete..."))
            {
                StartDelete(isMany ? [.. _selected.Order(StringComparer.Ordinal)] : [path]);
            }

            ImGui.EndPopup();
        }
    }

    private bool IsUnsaved(string path) => _workspace.Documents.Any(document => document.IsDirty && document.Path == path);
}
