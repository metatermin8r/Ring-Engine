using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;
using Hexa.NET.ImGuizmo;

namespace Lifeworker;

/// <summary>
/// Lifeworker's panels: tags on the left, the form of the open one in the middle, and problems,
/// uses and output below. A tag that can be looked at has a 3D view beside its form.
/// </summary>
public sealed partial class LifeworkerInterface
{
    private const string TagsPanel = "Tags";
    private const string FormPanel = "Form";
    private const string PreviewPanel = "Preview";
    private const string ProblemsPanel = "Problems";
    private const string UsesPanel = "Used by";
    private const string OutputPanel = "Output";

    private const string NewTagPopup = "New tag";
    private const string UnsavedPopup = "Unsaved changes";
    private const string FailedPopup = "Something went wrong";
    private const string MovePopup = "Move tags";
    private const string RenamePopup = "Rename";
    private const string DeletePopup = "Delete tags";
    private const string GoToPopup = "Go to";
    private const int MaxOutput = 200;

    private readonly TagWorkspace _workspace;
    private readonly TagPropertyGrid _grid;
    private readonly TagFollower _follower;
    private readonly PanelLayout _layout;
    private readonly VisitHistory<TagSlot> _history = new();
    private readonly List<EditorMessage> _output = [];
    private double _followedAt;

    /// <summary>Where the Preview panel is, or null while the open tag has nothing to show in it.</summary>
    private (Vector2 Position, Vector2 Size)? _previewPanel;

    private List<string> _paths = [];
    private double _pathsReadAt = double.MinValue;
    private string _filter = "";

    private TagDocument? _current;

    /// <summary>The document whose tab is on its way to the front.</summary>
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

    private string _goToText = "";
    private int _goToChoice;

    /// <param name="layoutFile">Where to remember how the panels are arranged, or null not to.</param>
    public LifeworkerInterface(TagLibrary library, string? layoutFile = null)
    {
        _workspace = new TagWorkspace(library);
        _grid = new TagPropertyGrid(_workspace);
        _follower = new TagFollower(_workspace);
        _layout = new PanelLayout(
            layoutFile, (TagsPanel, PanelSide.Left), (FormPanel, PanelSide.Middle), (PreviewPanel, PanelSide.Right),
            (ProblemsPanel, PanelSide.Bottom), (UsesPanel, PanelSide.Bottom), (OutputPanel, PanelSide.Bottom))
        {
            Shares = new PanelShares(Left: 0.18f, Right: 0.38f, Bottom: 0.2f, IsLeftTall: true),
        };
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
        if (ImGui.GetTime() - _pathsReadAt > 1)
        {
            // Files can also be added outside the editor, so look again every second.
            _paths = _workspace.ListPaths();
            _pathsReadAt = ImGui.GetTime();
        }

        DrawMenu();

        // The toolbar sits under the menu and the status bar along the bottom. The panels share what is between.
        ImGuiViewportPtr viewport = ImGui.GetMainViewport();
        ImGuiStylePtr style = ImGui.GetStyle();
        float toolbarHeight = ImGui.GetFrameHeight() + style.WindowPadding.Y * 2;
        float statusHeight = ImGui.GetTextLineHeight() + style.WindowPadding.Y;
        Vector2 top = viewport.Pos + new Vector2(0, ImGui.GetFrameHeight());
        Vector2 bottom = viewport.Pos + new Vector2(0, viewport.Size.Y - statusHeight);
        PanelLayout.BeginBar("toolbar", top, new Vector2(viewport.Size.X, toolbarHeight));
        DrawToolbar();
        DrawPopups();
        ImGui.End();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, style.WindowPadding * new Vector2(1, 0.5f));
        PanelLayout.BeginBar("status", bottom, new Vector2(viewport.Size.X, statusHeight));
        ImGui.PopStyleVar();
        DrawStatus();
        ImGui.End();
        top.Y += toolbarHeight;
        _layout.SetRoom(top, new Vector2(viewport.Size.X, bottom.Y - top.Y));

        // The form first, since it settles which tag the others are about.
        DrawPanel(FormPanel, DrawTabs);
        DrawPanel(TagsPanel, DrawBrowser);
        DrawPreview();
        int problems = FindShownIssues().Count;
        DrawPanel(ProblemsPanel, DrawProblems, problems > 0 ? $"Problems ({problems})" : null);
        DrawPanel(UsesPanel, DrawUses);
        DrawPanel(OutputPanel, DrawOutput);
        DrawBackground(viewport.Pos, viewport.Pos + viewport.Size);
    }

    private void DrawPanel(string name, Action draw, string? title = null)
    {
        if (_layout.Begin(name, title))
        {
            draw();
        }

        ImGui.End();
    }

    /// <summary>With no panel here for it, the form takes the room instead.</summary>
    private void DrawPreview()
    {
        _previewPanel = null;
        if (_current is null || !PreviewScene.Supports(_current.Slot.Tag))
        {
            return;
        }

        // The 3D is drawn behind everything, so this panel has nothing of its own to hide it with. See DrawBackground.
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
        if (_layout.Begin(PreviewPanel, flags: ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse))
        {
            _previewPanel = (ImGui.GetWindowPos(), ImGui.GetWindowSize());
            Preview.Draw(_current);
        }

        ImGui.End();
        ImGui.PopStyleColor();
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
        _usesFoundFor = null;
        if (messages.Exists(message => message.IsError))
        {
            _layout.Show(OutputPanel);
        }
    }

    /// <summary>Paints what shows between the panels, and behind the Preview panel everywhere except where its 3D is.</summary>
    private void DrawBackground(Vector2 start, Vector2 end)
    {
        if (Preview.View is not var (view, viewSize) || _previewPanel is not var (panel, panelSize))
        {
            ImGui.GetBackgroundDrawList().AddRectFilled(start, end, ImGui.GetColorU32(Theme.Gap));
            return;
        }

        PaintAround(start, end, panel, panel + panelSize, ImGui.GetColorU32(Theme.Gap));
        PaintAround(panel, panel + panelSize, view, view + viewSize, ImGui.GetColorU32(ImGuiCol.WindowBg));

        static void PaintAround(Vector2 start, Vector2 end, Vector2 holeStart, Vector2 holeEnd, uint color)
        {
            ImDrawListPtr background = ImGui.GetBackgroundDrawList();
            background.AddRectFilled(start, new Vector2(end.X, holeStart.Y), color);
            background.AddRectFilled(new Vector2(start.X, holeEnd.Y), end, color);
            background.AddRectFilled(new Vector2(start.X, holeStart.Y), new Vector2(holeStart.X, holeEnd.Y), color);
            background.AddRectFilled(new Vector2(holeEnd.X, holeStart.Y), new Vector2(end.X, holeEnd.Y), color);
        }
    }

    // ---- Menu, toolbar and status ----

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

        if (ImGui.Shortcut(Ctrl | (int)ImGuiKey.P, ImGuiInputFlags.RouteGlobal))
        {
            StartGoTo();
        }

        if (ImGui.Shortcut(Ctrl | (int)ImGuiKey.F, ImGuiInputFlags.RouteGlobal))
        {
            _focusSearch = true;
        }

        if (ImGui.Shortcut((int)ImGuiKey.ModAlt | (int)ImGuiKey.LeftArrow, ImGuiInputFlags.RouteGlobal))
        {
            Go(_history.GoBack());
        }

        if (ImGui.Shortcut((int)ImGuiKey.ModAlt | (int)ImGuiKey.RightArrow, ImGuiInputFlags.RouteGlobal))
        {
            Go(_history.GoForward());
        }

        if (!ImGui.BeginMainMenuBar())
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

        if (ImGui.BeginMenu("View"))
        {
            if (ImGui.MenuItem("Reset layout"))
            {
                _layout.Reset();
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Tags"))
        {
            if (ImGui.MenuItem("Go to any tag...", "Ctrl+P"))
            {
                StartGoTo();
            }

            if (ImGui.MenuItem("Check all tags"))
            {
                CheckAll();
            }

            if (ImGui.MenuItem("What uses this tag?", "", false, _current is not null))
            {
                ShowUses(_current!.Path);
            }

            ImGui.EndMenu();
        }

        ImGui.EndMainMenuBar();
    }

    private void DrawToolbar()
    {
        ImGui.BeginDisabled(!_history.CanGoBack);
        if (ImGui.Button(Theme.WithIcon(Icons.Back, "Back")))
        {
            Go(_history.GoBack());
        }

        ImGui.EndDisabled();
        ImGui.SetItemTooltip("Alt+Left");
        ImGui.SameLine();
        ImGui.BeginDisabled(!_history.CanGoForward);
        if (ImGui.Button(Theme.WithIcon(Icons.Forward, "Forward")))
        {
            Go(_history.GoForward());
        }

        ImGui.EndDisabled();
        ImGui.SetItemTooltip("Alt+Right");
        ImGui.SameLine(0, Ui.Size(24));
        ImGui.BeginDisabled(_current?.IsDirty != true);
        if (ImGui.Button(Theme.WithIcon(Icons.Save, "Save")))
        {
            Save(_current!);
        }

        ImGui.EndDisabled();
        ImGui.SetItemTooltip("Ctrl+S");
        ImGui.SameLine();
        ImGui.BeginDisabled(_current?.CanUndo != true);
        if (ImGui.Button("Undo"))
        {
            _current!.Undo();
        }

        ImGui.EndDisabled();
        ImGui.SetItemTooltip("Ctrl+Z");
        ImGui.SameLine();
        ImGui.BeginDisabled(_current?.CanRedo != true);
        if (ImGui.Button("Redo"))
        {
            _current!.Redo();
        }

        ImGui.EndDisabled();
        ImGui.SetItemTooltip("Ctrl+Y");
        ImGui.SameLine(0, Ui.Size(24));
        if (ImGui.Button($"{Theme.WithIcon(Icons.Search, "Go to any tag...")}   Ctrl+P"))
        {
            StartGoTo();
        }

        ImGui.SameLine();
        ImGui.BeginDisabled(_current is null);
        if (ImGui.Button("What uses this?"))
        {
            ShowUses(_current!.Path);
        }

        ImGui.EndDisabled();
    }

    private void DrawStatus()
    {
        if (_current is not null)
        {
            ImGui.TextUnformatted($"{_current.Path}{(_current.IsDirty ? " (not saved)" : "")}");
            ImGui.SameLine(0, Ui.Size(24));
        }

        if (_workspace.Documents.Count(document => document.IsDirty && document != _current) is > 0 and int others)
        {
            ImGui.TextDisabled(others == 1 ? "1 other tag is not saved" : $"{others} other tags are not saved");
            ImGui.SameLine(0, Ui.Size(24));
        }

        if (_output.Count > 0)
        {
            // Output may be behind another panel, so its last line is always here too.
            ImGui.PushStyleColor(ImGuiCol.Text, _output[^1].IsError ? Theme.Error : ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
            ImGui.TextUnformatted(_output[^1].Text.Split('\n')[0]);
            ImGui.PopStyleColor();
        }
    }

    // ---- Actions ----

    public void Open(string path)
    {
        TagDocument? document = _workspace.Open(path, out string? error);
        if (document is null)
        {
            Fail(error!);
        }

        _select = document;
    }

    /// <summary>Opens a tag with one of its fields in view.</summary>
    /// <param name="field">As a problem names it, such as <c>crates[3].palette</c>. Empty for none.</param>
    private void OpenAt(string path, string field)
    {
        Open(path);
        _showField = _select is null || field.Length == 0 ? null : (_select, field);
    }

    /// <summary>Opens a tag that was looked at before, if it is still there.</summary>
    private void Go(TagSlot? slot)
    {
        if (slot is null)
        {
            return;
        }

        if (_workspace.Open(slot.Path, out string? error) is TagDocument document)
        {
            _select = document;
        }
        else
        {
            _history.Forget(slot);
            Report([new EditorMessage(error!)]);
        }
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
            _usesFoundFor = null;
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

    private void Fail(string message)
    {
        _failure = message;
        _popup = FailedPopup;
    }
}
