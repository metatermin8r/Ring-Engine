using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;
using Hexa.NET.ImGuizmo;

namespace Lifeworker;

/// <summary>
/// Lifeworker's layout: tags on the left, open tags in tabs, problems, references and
/// output below. A tag that can be looked at has a 3D view beside its fields.
/// </summary>
public sealed class LifeworkerInterface
{
    private const string NewTagPopup = "New tag";
    private const string UnsavedPopup = "Unsaved changes";
    private const string FailedPopup = "Something went wrong";
    private const string MovePopup = "Move tags";
    private const string RenamePopup = "Rename";
    private const string DeletePopup = "Delete tags";
    private const int MaxOutput = 200;

    private readonly TagWorkspace _workspace;
    private readonly TagPropertyGrid _grid;
    private readonly TagFollower _follower;
    private readonly List<EditorMessage> _output = [];
    private double _followedAt;

    private List<string> _paths = [];
    private double _pathsReadAt = double.MinValue;
    private string _filter = "";

    private TagDocument? _current;
    private TagDocument? _select;
    private TagDocument? _closing;
    private bool _exitRequested;

    private string? _popup;
    private string _failure = "";
    private string _newPath = "";
    private int _newType;
    private string? _newError;

    /// <summary>The tag or folder being dragged in the browser, and the folder the mouse is over as it is.</summary>
    private string? _dragged;
    private string? _dropFolder;

    /// <summary>A move that is waiting for its user to say yes: what goes where, into which folder, and how many other tags it changes.</summary>
    private List<TagMove>? _moving;
    private string _movingFrom = "";
    private string _movingTo = "";
    private int _movingReferrers;
    private List<TagDocument> _movingUnsaved = [];

    // The tags picked out in the browser, with Ctrl held: what a move or a delete is done to.
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);

    // What is being given another name, and what has been typed for it. And what is about to be deleted.
    private string _renaming = "";
    private string _renameTo = "";
    private string? _renameError;
    private List<string> _deleting = [];
    private List<string> _deletingUsers = [];

    private List<TagIssue>? _issues;
    private string? _referencesTo;
    private List<TagUse> _references = [];
    private Results _results;

    private enum Results
    {
        Problems,
        References,
        Output,
    }

    public LifeworkerInterface(TagLibrary library)
    {
        _workspace = new TagWorkspace(library);
        _grid = new TagPropertyGrid(_workspace);
        _follower = new TagFollower(_workspace);
        Preview = new ModelPreview(_workspace);
    }

    /// <summary>The 3D view of the open tag. The window draws its 3D once the interface is laid out.</summary>
    public ModelPreview Preview { get; }

    /// <summary>True once it is safe to close the window.</summary>
    public bool CanExit { get; private set; }

    /// <summary>Closes the program, asking first if there are unsaved changes.</summary>
    public void RequestExit()
    {
        if (_workspace.Documents.Any(document => document.IsDirty))
        {
            _exitRequested = true;
            _popup = UnsavedPopup;
        }
        else
        {
            CanExit = true;
        }
    }

    public void Draw()
    {
        ImGuizmo.BeginFrame();
        Preview.StartFrame();
        Follow();
        ImGuiViewportPtr viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos);
        ImGui.SetNextWindowSize(viewport.Size);

        // The window has no background of its own, so that a preview's 3D can show through it. See DrawBackground.
        const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.MenuBar | ImGuiWindowFlags.NoBackground;
        ImGui.Begin("Lifeworker", Flags);
        DrawMenu();

        ImGui.BeginChild("browser", Ui.Size(320, 0), ImGuiChildFlags.Borders | ImGuiChildFlags.ResizeX);
        DrawBrowser();
        ImGui.EndChild();
        ImGui.SameLine();

        ImGui.BeginGroup();
        ImGui.BeginChild("editor", Ui.Size(0, -210));
        DrawTabs();
        ImGui.EndChild();
        ImGui.BeginChild("results", Vector2.Zero, ImGuiChildFlags.Borders);
        DrawResults();
        ImGui.EndChild();
        ImGui.EndGroup();

        DrawPopups();
        ImGui.End();
        DrawBackground(viewport.Pos, viewport.Pos + viewport.Size);
    }

    /// <summary>
    /// Once a second, takes in what other programs have done: tags saved elsewhere, and
    /// source files written again, as Blender does when it saves. Nothing with unsaved
    /// changes here is touched.
    /// </summary>
    private void Follow()
    {
        if (ImGui.GetTime() - _followedAt > 1)
        {
            _followedAt = ImGui.GetTime();
            List<EditorMessage> followed = _follower.Follow();
            if (followed.Count > 0)
            {
                // Something moved, went or changed, so the list on the left may be out of date.
                _pathsReadAt = double.MinValue;
            }

            Report(followed);
        }

        Report(Preview.Messages);
        Preview.Messages.Clear();
    }

    private void Report(List<EditorMessage> messages)
    {
        if (messages.Count == 0)
        {
            return;
        }

        _output.AddRange(messages);
        _output.RemoveRange(0, Math.Max(_output.Count - MaxOutput, 0));
        _results = Results.Output;
    }

    /// <summary>Paints the window's background everywhere except where a preview's 3D is, as Builder does around its level.</summary>
    private void DrawBackground(Vector2 start, Vector2 end)
    {
        ImDrawListPtr background = ImGui.GetBackgroundDrawList();
        uint color = ImGui.GetColorU32(ImGuiCol.WindowBg);
        if (Preview.View is not var (position, size))
        {
            background.AddRectFilled(start, end, color);
            return;
        }

        Vector2 viewEnd = position + size;
        background.AddRectFilled(start, new Vector2(end.X, position.Y), color);
        background.AddRectFilled(new Vector2(start.X, viewEnd.Y), end, color);
        background.AddRectFilled(new Vector2(start.X, position.Y), new Vector2(position.X, viewEnd.Y), color);
        background.AddRectFilled(new Vector2(viewEnd.X, position.Y), new Vector2(end.X, viewEnd.Y), color);
    }

    // ---- Menu ----

    private void DrawMenu()
    {
        const int Ctrl = (int)ImGuiKey.ModCtrl;
        bool canSave = _current?.IsDirty == true;
        if (ImGui.Shortcut(Ctrl | (int)ImGuiKey.N, ImGuiInputFlags.RouteGlobal))
        {
            StartNewTag();
        }

        if (ImGui.Shortcut(Ctrl | (int)ImGuiKey.S, ImGuiInputFlags.RouteGlobal) && canSave)
        {
            Save(_current!);
        }

        if (ImGui.Shortcut(Ctrl | (int)ImGuiKey.Z, ImGuiInputFlags.RouteGlobal))
        {
            _current?.Undo();
        }

        if (ImGui.Shortcut(Ctrl | (int)ImGuiKey.Y, ImGuiInputFlags.RouteGlobal))
        {
            _current?.Redo();
        }

        if (!ImGui.BeginMenuBar())
        {
            return;
        }

        if (ImGui.BeginMenu("File"))
        {
            if (ImGui.MenuItem("New tag...", "Ctrl+N"))
            {
                StartNewTag();
            }

            if (ImGui.MenuItem("Save", "Ctrl+S", false, canSave))
            {
                Save(_current!);
            }

            if (ImGui.MenuItem("Save all", "", false, _workspace.Documents.Any(document => document.IsDirty)))
            {
                SaveAll();
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Exit"))
            {
                RequestExit();
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Edit"))
        {
            if (ImGui.MenuItem("Undo", "Ctrl+Z", false, _current?.CanUndo == true))
            {
                _current!.Undo();
            }

            if (ImGui.MenuItem("Redo", "Ctrl+Y", false, _current?.CanRedo == true))
            {
                _current!.Redo();
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Tags"))
        {
            if (ImGui.MenuItem("Check all tags"))
            {
                CheckAll();
            }

            if (ImGui.MenuItem("Find references to this tag", "", false, _current is not null))
            {
                FindReferences(_current!.Path);
            }

            ImGui.EndMenu();
        }

        ImGui.EndMenuBar();
    }

    // ---- Browser ----

    private void DrawBrowser()
    {
        if (ImGui.GetTime() - _pathsReadAt > 1)
        {
            // Files can also be added outside the editor, so look again every second.
            _paths = _workspace.ListPaths();
            _pathsReadAt = ImGui.GetTime();
        }

        if (ImGui.Button(Theme.WithIcon(Icons.Add, "New")))
        {
            StartNewTag();
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##filter", "Filter", ref _filter, 256);
        ImGui.Separator();

        // A tag or a folder can be dragged onto a folder to move it there.
        _dropFolder = null;
        if (_dragged is not null)
        {
            ImGui.Selectable("(the top folder)");
            NoteDropTarget("");
        }

        DrawFolder([.. _paths.Where(path => path.Contains(_filter, StringComparison.OrdinalIgnoreCase))], "");
        if (_dragged is not null)
        {
            ImGui.SetTooltip(_dropFolder is null ? $"Move {_dragged}: drop it on a folder" : $"Move {_dragged} to {(_dropFolder.Length == 0 ? "the top folder" : _dropFolder)}");
            if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
            {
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
        }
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
            bool isOpen = ImGui.TreeNodeEx(child.Key, ImGuiTreeNodeFlags.DefaultOpen | ImGuiTreeNodeFlags.SpanAvailWidth);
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
            if (ImGui.Selectable(path[folder.Length..], path == _current?.Path || _selected.Contains(path)) && _dragged is null)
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

            NoteDragSource(path);

            if (ImGui.BeginPopupContextItem())
            {
                // What it is done to: every picked tag if this is one of several, and otherwise this one.
                bool isMany = _selected.Count > 1 && _selected.Contains(path);
                if (ImGui.MenuItem("Find references"))
                {
                    FindReferences(path);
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
    }

    // ---- Open tags ----

    private void DrawTabs()
    {
        _current = null;
        if (_workspace.Documents.Count == 0)
        {
            ImGui.TextDisabled("Pick a tag on the left, or press New.");
            return;
        }

        if (!ImGui.BeginTabBar("tabs", ImGuiTabBarFlags.Reorderable | ImGuiTabBarFlags.FittingPolicyScroll))
        {
            return;
        }

        foreach (TagDocument document in _workspace.Documents.ToList())
        {
            ImGuiTabItemFlags flags = document.IsDirty ? ImGuiTabItemFlags.UnsavedDocument : ImGuiTabItemFlags.None;
            if (_select == document)
            {
                flags |= ImGuiTabItemFlags.SetSelected;
                _select = null;
            }

            bool open = true;
            string name = document.Path[(document.Path.LastIndexOf('/') + 1)..];
            if (ImGui.BeginTabItem($"{name}###{document.Path}", ref open, flags))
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
    }

    private void DrawDocument(TagDocument document)
    {
        ImGui.BeginDisabled(!document.IsDirty);
        if (ImGui.Button(Theme.WithIcon(Icons.Save, "Save")))
        {
            Save(document);
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        if (document.Slot.Tag is ModelTag or AnimationGraphTag)
        {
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

            ImGui.SameLine();
        }

        if (document.Slot.Tag is CrateTag crate)
        {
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

            ImGui.SameLine();
        }

        ImGui.TextDisabled(document.Path);
        if (!PreviewScene.Supports(document.Slot.Tag))
        {
            ImGui.BeginChild("fields");
            DrawFields(document);
            ImGui.EndChild();
            return;
        }

        // The fields on the left and the view on the right, with the edge between them to drag.
        ImGui.BeginChild("fields beside view", new Vector2(ImGui.GetContentRegionAvail().X * 0.42f, 0), ImGuiChildFlags.ResizeX);
        DrawFields(document);
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginChild("view", Vector2.Zero, ImGuiChildFlags.Borders, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        Preview.Draw(document);
        ImGui.EndChild();
    }

    private void DrawFields(TagDocument document)
    {
        if (_grid.Draw(document) is string path)
        {
            Open(path);
        }
    }

    // ---- Results ----

    private void DrawResults()
    {
        if (ImGui.RadioButton("Problems", _results == Results.Problems))
        {
            _results = Results.Problems;
        }

        ImGui.SameLine();
        if (ImGui.RadioButton("References", _results == Results.References))
        {
            _results = Results.References;
        }

        ImGui.SameLine();
        if (ImGui.RadioButton("Output", _results == Results.Output))
        {
            _results = Results.Output;
        }

        ImGui.SameLine();
        if (_results == Results.Output)
        {
            ImGui.NewLine();
            ImGui.Separator();
            DrawOutput();
        }
        else if (_results == Results.References)
        {
            ImGui.BeginDisabled(_current is null);
            if (ImGui.Button("Find references to this tag"))
            {
                FindReferences(_current!.Path);
            }

            ImGui.EndDisabled();
            ImGui.Separator();
            DrawReferences();
        }
        else
        {
            if (ImGui.Button("Check all tags"))
            {
                CheckAll();
            }

            ImGui.Separator();
            DrawProblems();
        }
    }

    private void DrawProblems()
    {
        // The open tag is checked as you type. Other tags show what the last full check found.
        List<TagIssue> shown = _current is null ? [] : [.. _grid.Issues];
        shown.AddRange((_issues ?? []).Where(issue => issue.Path != _current?.Path));
        if (shown.Count == 0)
        {
            ImGui.TextDisabled(_issues is not null ? "No problems found."
                : _current is not null ? "No problems in this tag."
                : "Press 'Check all tags' to look for problems.");
        }

        for (int i = 0; i < shown.Count; i++)
        {
            ImGui.PushID(i);
            if (ImGui.Selectable(shown[i].ToString()))
            {
                Open(shown[i].Path);
            }

            ImGui.PopID();
        }
    }

    /// <summary>What has been reloaded, imported or sent to Blender, newest last.</summary>
    private void DrawOutput()
    {
        if (_output.Count == 0)
        {
            ImGui.TextDisabled("Shows tags that were reloaded or imported again, and anything that went wrong with either.");
            return;
        }

        // In a panel of its own, so that the buttons above stay put while this scrolls.
        ImGui.BeginChild("output");
        foreach (EditorMessage message in _output)
        {
            if (message.IsError)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Error);
            }

            ImGui.TextWrapped(message.Text);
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

        ImGui.EndChild();
    }

    private void DrawReferences()
    {
        if (_referencesTo is null)
        {
            ImGui.TextDisabled("Shows every tag that uses the one you pick.");
            return;
        }

        ImGui.TextUnformatted(_references.Count == 0
            ? $"Nothing refers to {_referencesTo}."
            : $"{_referencesTo} is used by:");
        for (int i = 0; i < _references.Count; i++)
        {
            ImGui.PushID(i);
            if (ImGui.Selectable($"{_references[i].Path}   {_references[i].Field}"))
            {
                Open(_references[i].Path);
            }

            ImGui.PopID();
        }
    }

    // ---- Popups ----

    private void DrawPopups()
    {
        if (_popup is not null)
        {
            ImGui.OpenPopup(_popup);
            _popup = null;
        }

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

    // ---- Actions ----

    private void Open(string path)
    {
        TagDocument? document = _workspace.Open(path, out string? error);
        if (document is null)
        {
            Fail(error!);
        }

        _select = document;
    }

    private void RequestClose(TagDocument document)
    {
        if (document.IsDirty)
        {
            _closing = document;
            _popup = UnsavedPopup;
        }
        else
        {
            _workspace.Close(document);
        }
    }

    /// <summary>Returns false, after telling the user, if the file could not be written.</summary>
    private bool Save(TagDocument document)
    {
        try
        {
            document.Save();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Fail($"{document.Path} was not saved. {exception.Message}");
            return false;
        }
    }

    private void SaveAll()
    {
        foreach (TagDocument document in _workspace.Documents.Where(document => document.IsDirty))
        {
            if (!Save(document))
            {
                return;
            }
        }
    }

    /// <summary>Puts markers on a crate's model, by the heights in the game's globals if they can be read, and says what it did.</summary>
    private void GenerateMarkers(string path)
    {
        try
        {
            var globals = _workspace.Library.Load("globals/globals.globals") is { State: TagState.Loaded } found ? found.Tag as GlobalsTag : null;
            Engine.Core.Importing.ImportResult result = Engine.Core.Importing.Importer.GenerateCrateMarkersFor(_workspace.Library, path, globals);
            _workspace.Accept(result.Tags);
            Report(
            [
                new EditorMessage(result.Tags.Count == 0 ? $"{path}: its model's markers did not change." : $"Put markers on {string.Join(", ", result.Tags)}, and saved."),
                .. result.Warnings.Select(warning => new EditorMessage(warning)),
            ]);
        }
        catch (Engine.Core.Importing.ImportException exception)
        {
            Report([new EditorMessage(exception.Message, IsError: true)]);
        }
    }

    private void CheckAll()
    {
        _issues = _workspace.CheckAll();
        _results = Results.Problems;
    }

    private void FindReferences(string path)
    {
        _references = _workspace.Library.FindReferences(path);
        _referencesTo = path;
        _results = Results.References;
    }

    private void Fail(string message)
    {
        _failure = message;
        _popup = FailedPopup;
    }
}
