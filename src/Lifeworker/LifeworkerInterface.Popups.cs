using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;

namespace Lifeworker;

/// <summary>The questions Lifeworker asks: a new tag's name, whether to move or delete, what to do with unsaved changes, and where to go.</summary>
public sealed partial class LifeworkerInterface
{
    private void DrawPopups()
    {
        if (_popup is not null)
        {
            ImGui.OpenPopup(_popup);
            _popup = null;
        }

        DrawGoTo();
        const ImGuiWindowFlags Flags = ImGuiWindowFlags.AlwaysAutoResize;
        if (ImGui.BeginPopupModal(NewTagPopup, Flags))
        {
            DrawNewTag();
            ImGui.EndPopup();
        }

        if (ImGui.BeginPopupModal(UnsavedPopup, Flags))
        {
            DrawUnsaved();
            ImGui.EndPopup();
        }

        if (ImGui.BeginPopupModal(MovePopup, Flags))
        {
            DrawMove();
            ImGui.EndPopup();
        }

        if (ImGui.BeginPopupModal(RenamePopup, Flags))
        {
            DrawRename();
            ImGui.EndPopup();
        }

        if (ImGui.BeginPopupModal(DeletePopup, Flags))
        {
            DrawDelete();
            ImGui.EndPopup();
        }

        if (ImGui.BeginPopupModal(FailedPopup, Flags))
        {
            ImGui.TextUnformatted(_failure);
            if (ImGui.Button("OK"))
            {
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }
    }

    /// <summary>Asks before moving, since a move changes files: the tags moved, and every tag that refers to them.</summary>
    private void StartMove(string from, string toFolder)
    {
        if (_workspace.PlanMove(from, toFolder, out string? error) is not List<TagMove> moves)
        {
            Fail(error!);
            return;
        }

        (_moving, _movingFrom, _movingTo) = (moves, from, toFolder.Length == 0 ? "the top folder" : toFolder);
        (_movingReferrers, _movingUnsaved) = (_workspace.CountReferrers(moves), _workspace.FindUnsaved(moves));
        _popup = MovePopup;
    }

    /// <summary>The same, for several tags and folders at once.</summary>
    private void StartMoves(List<string> from, string toFolder)
    {
        if (_workspace.PlanMoves(from, toFolder, out string? error) is not List<TagMove> moves)
        {
            Fail(error!);
            return;
        }

        (_moving, _movingFrom, _movingTo) = (moves, $"{from.Count} things", toFolder.Length == 0 ? "the top folder" : toFolder);
        (_movingReferrers, _movingUnsaved) = (_workspace.CountReferrers(moves), _workspace.FindUnsaved(moves));
        _popup = MovePopup;
    }

    // ---- Renaming and deleting ----

    private void StartRename(string path)
    {
        // Its name alone: the last part, without its kind if it is a tag.
        string name = path[(path.LastIndexOf('/') + 1)..];
        (_renaming, _renameTo, _renameError) = (path, name.Contains('.') ? name[..name.IndexOf('.')] : name, null);
        _popup = RenamePopup;
    }

    private void DrawRename()
    {
        ImGui.TextUnformatted($"A new name for {_renaming}:");
        bool isEntered = ImGui.InputText("##name", ref _renameTo, 128, ImGuiInputTextFlags.EnterReturnsTrue);
        if (_renameError is not null)
        {
            ImGui.TextUnformatted(_renameError);
        }

        bool rename = ImGui.Button("Rename") || isEntered;
        ImGui.SameLine();
        if (!rename && !ImGui.Button("Cancel"))
        {
            return;
        }

        if (rename)
        {
            if (_workspace.PlanRename(_renaming, _renameTo, out _renameError) is not List<TagMove> moves)
            {
                return;
            }

            // A rename is a move, and is asked about as one: it changes the same files.
            ImGui.CloseCurrentPopup();
            (_moving, _movingFrom, _movingTo) = (moves, _renaming, moves.Count == 1 ? moves[0].To : _renaming[..(_renaming.LastIndexOf('/') + 1)] + _renameTo.Trim());
            (_movingReferrers, _movingUnsaved) = (_workspace.CountReferrers(moves), _workspace.FindUnsaved(moves));
            _popup = MovePopup;
            return;
        }

        ImGui.CloseCurrentPopup();
    }

    private void StartDelete(List<string> paths)
    {
        (_deleting, _deletingUsers) = (paths, _workspace.FindReferrers(paths));
        _popup = DeletePopup;
    }

    private void DrawDelete()
    {
        ImGui.TextUnformatted(_deleting.Count == 1 ? $"Delete {_deleting[0]}?" : $"Delete these {_deleting.Count} tags?");
        if (_deleting.Count > 1)
        {
            foreach (string path in _deleting.Take(12))
            {
                ImGui.BulletText(path);
            }

            if (_deleting.Count > 12)
            {
                ImGui.TextDisabled($"and {_deleting.Count - 12} more");
            }
        }

        ImGui.Spacing();
        if (_deletingUsers.Count > 0)
        {
            // Nothing can go while something still names it.
            ImGui.TextUnformatted(_deleting.Count == 1 ? "It cannot be deleted, because these still use it:" : "They cannot be deleted, because these still use them:");
            foreach (string user in _deletingUsers.Take(12))
            {
                ImGui.BulletText(user);
            }

            if (ImGui.Button("OK"))
            {
                ImGui.CloseCurrentPopup();
            }

            return;
        }

        ImGui.TextUnformatted($"Nothing is destroyed: the files go to the {TagWorkspace.DeletedFolder} folder beside the tags.");
        bool delete = ImGui.Button("Delete");
        ImGui.SameLine();
        if (!delete && !ImGui.Button("Cancel"))
        {
            return;
        }

        ImGui.CloseCurrentPopup();
        if (!delete)
        {
            return;
        }

        if (_workspace.Delete(_deleting, out string? error) is not TagMoveResult result)
        {
            Fail(error!);
            return;
        }

        _selected.ExceptWith(_deleting);
        Report(TagFollower.Describe(result));
        (_pathsReadAt, _select) = (double.MinValue, _current);
    }

    private void DrawMove()
    {
        if (_moving is not List<TagMove> moves)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        ImGui.TextUnformatted(moves.Count == 1 && moves[0].From == _movingFrom
            ? $"Move {_movingFrom} to {_movingTo}?"
            : $"Move {_movingFrom}, with the {moves.Count} {(moves.Count == 1 ? "tag" : "tags")} in it, to {_movingTo}?");
        if (_movingReferrers > 0)
        {
            ImGui.TextUnformatted(_movingReferrers == 1
                ? "One other tag refers to it, and will be saved with the new path."
                : $"{_movingReferrers} other tags refer to {(moves.Count == 1 ? "it" : "them")}, and will be saved with the new {(moves.Count == 1 ? "path" : "paths")}.");
        }

        List<TagDocument> unsaved = _movingUnsaved;
        if (unsaved.Count > 0)
        {
            ImGui.Spacing();
            ImGui.TextUnformatted("These have changes that are not saved, and will be saved first:");
            foreach (TagDocument document in unsaved)
            {
                ImGui.BulletText(document.Path);
            }
        }

        ImGui.Spacing();
        bool move = ImGui.Button(unsaved.Count > 0 ? "Save and move" : "Move");
        ImGui.SameLine();
        if (!move && !ImGui.Button("Cancel"))
        {
            return;
        }

        ImGui.CloseCurrentPopup();
        _moving = null;
        if (!move || !unsaved.All(Save))
        {
            return;
        }

        if (_workspace.Move(moves, out string? error) is not TagMoveResult result)
        {
            Fail(error!);
            return;
        }

        Report(TagFollower.Describe(result));
        (_pathsReadAt, _select) = (double.MinValue, _current);
    }

    private void StartNewTag()
    {
        _newPath = "";
        _newError = null;
        _popup = NewTagPopup;
    }

    private void DrawNewTag()
    {
        var types = _workspace.Library.Types.All;
        if (ImGui.BeginCombo("Type", types[_newType].Name))
        {
            for (int i = 0; i < types.Length; i++)
            {
                if (ImGui.Selectable(types[i].Name, i == _newType))
                {
                    _newType = i;
                }
            }

            ImGui.EndCombo();
        }

        if (ImGui.IsWindowAppearing())
        {
            ImGui.SetKeyboardFocusHere();
        }

        bool enter = ImGui.InputTextWithHint(
            "Name", "objects/crate", ref _newPath, 256, ImGuiInputTextFlags.EnterReturnsTrue);
        string path = $"{_newPath}.{types[_newType].Name}";
        ImGui.TextDisabled(_newError ?? $"Creates {path}");
        if (ImGui.Button("Create") || enter)
        {
            if (_workspace.Create(path, out _newError) is TagDocument document)
            {
                _select = document;
                _pathsReadAt = double.MinValue;
                ImGui.CloseCurrentPopup();
            }
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel"))
        {
            ImGui.CloseCurrentPopup();
        }
    }

    private void DrawUnsaved()
    {
        List<TagDocument> unsaved = _exitRequested
            ? [.. _workspace.Documents.Where(document => document.IsDirty)]
            : _closing is null ? [] : [_closing];
        ImGui.TextUnformatted("These tags have changes that are not saved:");
        foreach (TagDocument document in unsaved)
        {
            ImGui.BulletText(document.Path);
        }

        bool save = ImGui.Button("Save");
        ImGui.SameLine();
        bool discard = ImGui.Button("Don't save");
        ImGui.SameLine();
        bool cancel = ImGui.Button("Cancel");
        if (!save && !discard && !cancel)
        {
            return;
        }

        ImGui.CloseCurrentPopup();
        if (discard || (save && unsaved.All(Save)))
        {
            if (_closing is not null)
            {
                _workspace.Close(_closing);
            }

            CanExit = _exitRequested;
        }

        _closing = null;
        _exitRequested = false;
        _pathsReadAt = double.MinValue;
    }

    // ---- Going to a tag ----

    /// <summary>Asks which tag to open. The name can be typed in part, and picked with the arrow keys and Enter.</summary>
    private void StartGoTo()
    {
        (_goToText, _goToChoice) = ("", 0);
        _popup = GoToPopup;
    }

    private void DrawGoTo()
    {
        // The arrow keys move through the list while typing in the box, so ImGui must not use them to leave it.
        ImGuiViewportPtr viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos + new Vector2(viewport.Size.X / 2, Ui.Size(80)), ImGuiCond.Always, new Vector2(0.5f, 0));
        ImGui.SetNextWindowSize(Ui.Size(640, 420));
        if (!ImGui.BeginPopup(GoToPopup, ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoNavInputs))
        {
            return;
        }

        bool isTyped = false;
        if (ImGui.IsWindowAppearing())
        {
            ImGui.SetKeyboardFocusHere();
        }

        ImGui.SetNextItemWidth(-1);
        isTyped |= ImGui.InputTextWithHint("##tag", "Type part of a name, folder or type", ref _goToText, 256);
        if (isTyped)
        {
            _goToChoice = 0;
        }

        List<string> found = [.. TagLabel.Search(_paths, _goToText)];
        int step = (ImGui.IsKeyPressed(ImGuiKey.DownArrow) ? 1 : 0) - (ImGui.IsKeyPressed(ImGuiKey.UpArrow) ? 1 : 0);
        _goToChoice = Math.Clamp(_goToChoice + step, 0, Math.Max(found.Count - 1, 0));
        string? chosen = found.Count > 0 && ImGui.IsKeyPressed(ImGuiKey.Enter) ? found[_goToChoice] : null;

        ImGui.BeginChild("found");
        for (int i = 0; i < found.Count; i++)
        {
            if (TagLabel.Selectable(found[i], i == _goToChoice, DescribePlace(found[i])))
            {
                chosen = found[i];
            }

            if (i == _goToChoice && (step != 0 || isTyped))
            {
                ImGui.SetScrollHereY(0.5f);
            }
        }

        if (found.Count == 0)
        {
            ImGui.TextDisabled("No tag is called that.");
        }

        ImGui.EndChild();
        if (chosen is not null)
        {
            Open(chosen);
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndPopup();
    }
}
