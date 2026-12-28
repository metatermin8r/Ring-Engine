using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Editor;
using Engine.Core.Importing;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;
using Hexa.NET.ImGuizmo;

namespace Builder;

/// <summary>
/// Builder's windows, arranged like Sapien's: the running level top left with the
/// output under it, and tools, the hierarchy and properties down the right.
/// </summary>
public sealed class BuilderInterface
{
    private const string GamePanel = "Game window";
    private const string ToolPanel = "Tool window";
    private const string HierarchyPanel = "Hierarchy view";
    private const string PropertiesPanel = "Properties palette";
    private const string OutputPanel = "Output window";

    private const string NewLevelPopup = "New level";
    private const string UnsavedPopup = "Unsaved changes";
    private const string RecordingPopup = "Name the recording";
    private const string RecordPopup = "Record";

    /// <summary>These stand in for a tag in the list of things to place.</summary>
    private const string PlayerStart = "player start";
    private const string Jump = "jump";
    private const string FlightPoint = "flight hint point";
    private const string MovePosition = "move position";
    private const string FiringPosition = "firing position";
    private const string TriggerVolume = "trigger volume";
    private const string CutsceneFlag = "cutscene flag";

    /// <summary>What a decal tag's path ends in. A decal is placed on a surface, facing the way the surface does.</summary>
    private const string DecalType = ".decal";

    /// <summary>What a fog tag's path ends in. A fog plane is placed over the ground that is clicked.</summary>
    private const string FogType = ".fog";

    /// <summary>How far above the ground that was clicked a new fog plane's top goes.</summary>
    private const float FogHeight = 1.5f;

    /// <summary>How far above the clicked ground a new cutscene flag goes: about the middle of a person.</summary>
    private const float FlagHeight = 0.95f;

    private const float MoveSnap = 0.25f;
    private const float TurnSnap = 15;

    /// <summary>What can be drawn over the level, with the console function that does the same.</summary>
    private static readonly (string Label, DebugOverlays Overlay, string Function, string Help)[] OverlayChoices =
    [
        ("Paths", DebugOverlays.Paths, "ai_render_paths", "Where characters can walk, and where each one is going."),
        ("Sight", DebugOverlays.VisionCones, "ai_render_vision_cones", "The edge of what each actor can see."),
        ("Props", DebugOverlays.Props, "ai_render_props", "Where each actor thinks its enemies are."),
        ("States", DebugOverlays.States, "ai_render_states", "What each actor is doing."),
        ("Positions", DebugOverlays.FiringPositions, "ai_render_firing_positions", "Every encounter's firing positions, with the letter of their group. Those of the encounter\nyou are working on are always shown."),
        ("Ratings", DebugOverlays.Evaluations, "ai_render_evaluations",
            "How much the selected actor likes each firing position: green is best, and gray is not allowed."),
        ("Speech", DebugOverlays.Speech, "ai_render_speech", "What each character says, written above its head as it says it."),
    ];

    /// <summary>This one has a folder inside for each encounter, and one inside that for each squad.</summary>
    private static readonly Folder Encounters = new(
        "Encounters", LevelEditor.StartingLocationBlock, LevelEditor.MovePositionBlock, LevelEditor.FiringPositionBlock);

    private static readonly Folder Root = new(
        "Level",
        new Folder(
            "Objects",
            new Folder("Scenery", FindBlock("scenery")),
            new Folder("Crates", FindBlock("crate")),
            new Folder("Bipeds", FindBlock("biped")),
            new Folder("Weapons", FindBlock("weapon")),
            new Folder("Machines", FindBlock("device_machine")),
            new Folder("Vehicles", FindBlock("vehicle"))),
        new Folder("Decals", LevelEditor.DecalBlock),
        new Folder("Fog planes", LevelEditor.FogBlock),
        new Folder(
            "AI", Encounters, new Folder("Jumps", LevelEditor.JumpBlock), new Folder("Flight hints", LevelEditor.FlightPointBlock),
            new Folder("Conversations", LevelEditor.ConversationBlock)),
        new Folder(
            "Script",
            new Folder("Trigger volumes", LevelEditor.VolumeBlock),
            new Folder("Cutscene flags", LevelEditor.FlagBlock),
            new Folder("Camera points", LevelEditor.CameraBlock)),
        new Folder("Player starts", LevelEditor.StartBlock));

    private readonly TagWorkspace _workspace;
    private readonly TagPropertyGrid _grid;
    private readonly ConsoleLog _log = new();

    /// <summary>The player's own controls, kept in a file that Game shares. The console can change them.</summary>
    private ControlSettings? _controls;
    private readonly ControlsMenu _controlsMenu = new();
    private readonly LevelEnding _ending = new();
    private readonly PanelLayout _layout;

    private LevelEditor? _editor;
    private PlayerView? _player;
    private List<string> _paths = [];
    private double _pathsReadAt = double.MinValue;
    private Folder _folder = Root;

    /// <summary>Which encounter and squad are open in the Hierarchy view, or -1. Only while the folder is Encounters.</summary>
    private int _encounter = -1;
    private int _squad = -1;
    private PlacedObject? _shownSelection;
    private string? _placing;
    private string _placeFilter = "";
    private Vector3? _jumpStart;

    private ImGuizmoOperation _tool = ImGuizmoOperation.Translate;
    private bool _useLocalAxes;
    private bool _snap = true;

    /// <summary>The group that the next firing position goes in.</summary>
    private PositionGroup _group;

    /// <summary>Somewhere to put how much the selected actor likes each firing position.</summary>
    private readonly float[] _scores = new float[GameState.MaxFiringPositions];
    private bool _isFlying;
    private bool _isDragging;
    private bool _dragHasMoved;
    private Matrix4x4 _dragged;

    private string _command = "";
    private int _linesShown;
    private string? _popup;
    private string _newName = "";
    private string? _newError;
    private string _recordingName = "";

    /// <summary>The set-up lines for the next take. They are kept from one take to the next, since a scene is built up a unit at a time.</summary>
    private string _recordingSetup = "";
    private string? _recordingError;

    /// <summary>What to do once unsaved changes are dealt with.</summary>
    private Action? _afterUnsaved;

    /// <param name="layoutFile">Where to remember how the windows are arranged, or null not to.</param>
    public BuilderInterface(TagLibrary library, string? layoutFile = null)
    {
        _workspace = new TagWorkspace(library);
        _grid = new TagPropertyGrid(_workspace);
        _layout = new PanelLayout(
            layoutFile,
            (GamePanel, new PanelPlace(0, 0, 0.645f, 0.7f)),
            (OutputPanel, new PanelPlace(0, 0.7f, 0.645f, 0.3f)),
            (ToolPanel, new PanelPlace(0.645f, 0, 0.355f, 0.24f)),
            (HierarchyPanel, new PanelPlace(0.645f, 0.24f, 0.355f, 0.34f)),
            (PropertiesPanel, new PanelPlace(0.645f, 0.58f, 0.355f, 0.42f)));
    }

    /// <summary>The running level, for drawing, or null if none is open.</summary>
    public WorldClock? Clock => _editor?.Clock;

    /// <summary>Whoever is playing, or null while editing.</summary>
    public PlayerView? Player => _player is { IsActive: true } ? _player : null;

    public FlyCamera Camera { get; } = new();

    /// <summary>True if the walkable area should be drawn over the level.</summary>
    public bool ShowsNavmesh => _log.Shows(DebugOverlays.Paths) && Player is null;

    /// <summary>What the console and scripts have asked of the sound.</summary>
    public SoundSettings Sound => _log.Sound;

    public bool IsNavmeshOutdated => _editor?.NeedsPathfinding == true;

    /// <summary>The part of the window that shows the level.</summary>
    public (Vector2 Position, Vector2 Size) View { get; private set; }

    /// <summary>True once it is safe to close the window.</summary>
    public bool CanExit { get; private set; }

    /// <summary>Closes the program, asking first if there are unsaved changes.</summary>
    public void RequestExit() => AfterUnsaved(() => CanExit = true);

    public void Open(string path)
    {
        if (_editor is not null)
        {
            CloseLevel();
        }

        TagDocument? document = _workspace.Open(path, out string? error);
        if (document is null)
        {
            _log.Add(error!, isError: true);
            return;
        }

        Show(document);
    }

    /// <param name="look">How far the mouse moved while captured, in pixels.</param>
    public void Draw(float seconds, Vector2 look)
    {
        if (ImGui.IsKeyPressed(ImGuiKey.Tab, false) && _editor is not null && !ImGui.GetIO().WantTextInput)
        {
            SwitchPlaying();
        }

        // Tab means play here, and Space means jump, so neither may also move around the panels.
        ImGui.GetIO().ConfigFlags &= ~ImGuiConfigFlags.NavEnableKeyboard;
        _controls?.Keep(message => _log.Add(message));
        if (_controls is not null)
        {
            _controlsMenu.Draw(_controls, PlayerView.ReadPadButtons());
        }

        Player?.ReadControls(look);
        _editor?.Update(seconds, Player is null ? null : Player.TakeInput);
        FollowLevelEnding(seconds);
        ImGuizmo.BeginFrame();
        if (ImGui.GetTime() - _pathsReadAt > 1)
        {
            // Tags can also be added outside the editor, so look again every second.
            _paths = _workspace.ListPaths();
            _pathsReadAt = ImGui.GetTime();
            ReloadChangedTags();

            // And the file the level's walls and floors came from, which a level editor may have exported over.
            foreach (EditorMessage message in _editor?.FollowStructureSource(_workspace) ?? [])
            {
                _log.Add(message.Text, isError: message.IsError);
            }
        }

        DrawMenu();

        // The toolbar sits under the menu and the status bar along the bottom. The panels share what is between.
        ImGuiViewportPtr viewport = ImGui.GetMainViewport();
        float menuHeight = ImGui.GetFrameHeight();
        float toolbarHeight = ImGui.GetFrameHeight() + ImGui.GetStyle().WindowPadding.Y * 2;
        float statusHeight = ImGui.GetTextLineHeight() + ImGui.GetStyle().WindowPadding.Y;
        Vector2 top = viewport.Pos + new Vector2(0, menuHeight);
        Vector2 bottom = viewport.Pos + new Vector2(0, viewport.Size.Y - statusHeight);
        BeginBar("toolbar", top, new Vector2(viewport.Size.X, toolbarHeight));
        HandleShortcuts();
        DrawToolbar();
        DrawPopups();
        ImGui.End();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, ImGui.GetStyle().WindowPadding * new Vector2(1, 0.5f));
        BeginBar("status", bottom, new Vector2(viewport.Size.X, statusHeight));
        ImGui.PopStyleVar();
        DrawStatus();
        ImGui.End();
        _layout.SetRoom(top + new Vector2(0, toolbarHeight), new Vector2(viewport.Size.X, bottom.Y - top.Y - toolbarHeight));

        // The level is drawn behind everything, so its window has nothing of its own to
        // hide it with, and must stay at the back for the others to cover it properly.
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
        const ImGuiWindowFlags ViewFlags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        if (_layout.Begin(GamePanel, ViewFlags | ImGuiWindowFlags.NoBringToFrontOnFocus))
        {
            ImGui.BeginChild("view", Vector2.Zero, ImGuiChildFlags.None, ViewFlags);
            DrawView(seconds);
            ImGui.EndChild();
        }
        else
        {
            View = default;
        }

        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar();

        DrawPanel(OutputPanel, DrawConsole);
        DrawPanel(ToolPanel, DrawTools);
        DrawPanel(HierarchyPanel, DrawHierarchy);
        DrawPanel(PropertiesPanel, DrawInspector);
        DrawFrame(viewport.Size);
    }

    /// <summary>Starts a strip across the main window that cannot be moved.</summary>
    private static void BeginBar(string name, Vector2 position, Vector2 size)
    {
        ImGui.SetNextWindowPos(position);
        ImGui.SetNextWindowSize(size);
        ImGui.Begin(name, ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoBringToFrontOnFocus);
    }

    private void DrawPanel(string name, Action draw)
    {
        if (_layout.Begin(name))
        {
            draw();
        }

        ImGui.End();
    }

    /// <summary>
    /// Picks up tags that were saved by another program, and says which. The level
    /// carries on as it was, between one tick and the next.
    /// </summary>
    private void ReloadChangedTags()
    {
        if (_editor is null)
        {
            return;
        }

        foreach (TagSlot slot in _editor.ReloadChangedTags(_workspace))
        {
            bool failed = slot.State != TagState.Loaded;
            _log.Add(failed ? $"{slot.Path} changed and could not be read. {slot.LoadIssues[0].Message}" : $"Reloaded {slot.Path}.", isError: failed);
            if (!failed && slot.Tag is StructureTag)
            {
                _log.Add("The level's walls and floors changed, so the level has started again. You are where you were.");
            }
        }
    }

    /// <summary>Covers everything except the view, so the level does not show between the panels.</summary>
    private void DrawFrame(Vector2 size)
    {
        ImDrawListPtr background = ImGui.GetBackgroundDrawList();
        uint color = ImGui.GetColorU32(Theme.Gap);
        Vector2 start = View.Position;
        Vector2 end = start + View.Size;
        background.AddRectFilled(Vector2.Zero, new Vector2(size.X, start.Y), color);
        background.AddRectFilled(new Vector2(0, end.Y), size, color);
        background.AddRectFilled(new Vector2(0, start.Y), new Vector2(start.X, end.Y), color);
        background.AddRectFilled(new Vector2(end.X, start.Y), new Vector2(size.X, end.Y), color);
    }

    // ---- Menu, toolbar and shortcuts ----

    private void HandleShortcuts()
    {
        const int Ctrl = (int)ImGuiKey.ModCtrl;
        if (_editor is null)
        {
            return;
        }

        if (Player is not null)
        {
            // Keys belong to the game while playing, apart from these.
            OnKey((int)ImGuiKey.Escape, SwitchPlaying);
            OnKey((int)ImGuiKey.F7, _editor.Reset);
            OnKey((int)ImGuiKey.F8, PossessSeen);
            OnKey((int)ImGuiKey.Backspace, Player.CycleCamera);
            OnKey((int)ImGuiKey.F9, ToggleRecording);
            return;
        }

        OnKey((int)ImGuiKey.F9, () => _popup = RecordPopup);

        OnKey(Ctrl | (int)ImGuiKey.S, Save);
        OnKey(Ctrl | (int)ImGuiKey.Z, _editor.Document.Undo);
        OnKey(Ctrl | (int)ImGuiKey.Y, _editor.Document.Redo);
        OnKey(Ctrl | (int)ImGuiKey.D, Duplicate);
        OnKey((int)ImGuiKey.F5, () => _editor.IsRunning = !_editor.IsRunning);
        OnKey((int)ImGuiKey.F6, Step);
        OnKey((int)ImGuiKey.F7, _editor.Reset);

        // Plain letters also fly the camera and go into text boxes, so they only count otherwise.
        if (!_isFlying && !ImGui.GetIO().WantTextInput)
        {
            OnKey((int)ImGuiKey.W, () => _tool = ImGuizmoOperation.Translate);
            OnKey((int)ImGuiKey.E, () => _tool = ImGuizmoOperation.Rotate);
            OnKey((int)ImGuiKey.F, LookAtSelected);
            OnKey((int)ImGuiKey.Delete, _editor.DeleteSelected);
            OnKey((int)ImGuiKey.Escape, () => StartPlacing(null));
        }

        static void OnKey(int keys, Action action)
        {
            if (ImGui.Shortcut(keys, ImGuiInputFlags.RouteGlobal))
            {
                action();
            }
        }
    }

    private void DrawMenu()
    {
        if (!ImGui.BeginMainMenuBar())
        {
            return;
        }

        if (ImGui.BeginMenu("File"))
        {
            if (ImGui.MenuItem("New level..."))
            {
                AfterUnsaved(() =>
                {
                    _newName = "";
                    _newError = null;
                    _popup = NewLevelPopup;
                });
            }

            if (ImGui.BeginMenu("Open level"))
            {
                foreach (string path in _paths.Where(path => path.EndsWith(".scenario", StringComparison.Ordinal)))
                {
                    if (ImGui.MenuItem(path, "", path == _editor?.Document.Path))
                    {
                        AfterUnsaved(() => Open(path));
                    }
                }

                ImGui.EndMenu();
            }

            if (ImGui.MenuItem("Open again from disk", "", false, _editor is not null))
            {
                string path = _editor!.Document.Path;
                AfterUnsaved(() => Open(path));
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Save", "Ctrl+S", false, _editor?.IsDirty == true))
            {
                Save();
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
            bool hasSelection = _editor?.GetSelected() is not null;
            if (ImGui.MenuItem("Undo", "Ctrl+Z", false, _editor?.Document.CanUndo == true))
            {
                _editor!.Document.Undo();
            }

            if (ImGui.MenuItem("Redo", "Ctrl+Y", false, _editor?.Document.CanRedo == true))
            {
                _editor!.Document.Redo();
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Duplicate", "Ctrl+D", false, hasSelection))
            {
                Duplicate();
            }

            if (ImGui.MenuItem("Delete", "Delete", false, hasSelection))
            {
                _editor!.DeleteSelected();
            }

            if (ImGui.MenuItem("Look at it", "F", false, hasSelection))
            {
                LookAtSelected();
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("View"))
        {
            // The same as (ai_render false): hides them all, and leaves each as it is set.
            bool isShowing = (_log.Overlays & DebugOverlays.Everything) != 0;
            if (ImGui.MenuItem("Overlays", "", ref isShowing))
            {
                _log.Show(DebugOverlays.Everything, isShowing);
            }

            ImGui.Separator();
            foreach ((string label, DebugOverlays overlay, _, _) in OverlayChoices)
            {
                bool isOn = (_log.Overlays & overlay) != 0;
                if (ImGui.MenuItem(label, "", ref isOn))
                {
                    _log.Show(overlay, isOn);
                }
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Controls..."))
            {
                // The same settings the game uses, from the same file.
                _controls ??= ControlSettings.Open(ControlSettings.FindFile(), problem => _log.Add(problem));
                _controlsMenu.IsOpen = true;
            }

            if (ImGui.MenuItem("Reset layout"))
            {
                _layout.Reset();
            }

            ImGui.EndMenu();
        }

        if (ImGui.BeginMenu("Scenario", _editor is not null))
        {
            if (ImGui.MenuItem(_editor!.IsRunning ? "Pause" : "Run", "F5"))
            {
                _editor.IsRunning = !_editor.IsRunning;
            }

            if (ImGui.MenuItem("Step", "F6"))
            {
                Step();
            }

            if (ImGui.MenuItem("Reset", "F7"))
            {
                _editor.Reset();
            }

            if (ImGui.MenuItem("Play", "Tab"))
            {
                SwitchPlaying();
            }

            if (ImGui.MenuItem("Record...", "F9", false, Player is null && !_editor.IsRecording))
            {
                _popup = RecordPopup;
            }

            // The same switch as (cheat_bump_possession true) in the console. A recording turns it off while it runs.
            if (ImGui.MenuItem("Take over whoever I walk into", "", _editor.World.Player.IsBumpPossessionOn, !_editor.IsRecording))
            {
                _editor.World.Player.SetBumpPossession(!_editor.World.Player.IsBumpPossessionOn);
            }

            if (ImGui.BeginMenu("Difficulty"))
            {
                // Choosing one starts the level again, since a level is one difficulty from start to end.
                foreach (Difficulty difficulty in Enum.GetValues<Difficulty>())
                {
                    if (ImGui.MenuItem(difficulty.ToString(), "", _editor.World.Difficulty == difficulty))
                    {
                        _editor.World.NextDifficulty = difficulty;
                        _editor.Reset();
                    }
                }

                ImGui.EndMenu();
            }

            ImGui.Separator();
            if (ImGui.MenuItem("Generate Pathfinding", _editor.NeedsPathfinding ? "out of date" : ""))
            {
                GeneratePathfinding();
            }

            if (ImGui.MenuItem("Generate Lighting"))
            {
                GenerateLighting(LightmapQuality.Draft);
            }

            if (ImGui.MenuItem("Generate Lighting, Final"))
            {
                GenerateLighting(LightmapQuality.Final);
            }

            if (ImGui.MenuItem("Generate Jumps"))
            {
                GenerateJumps();
            }

            if (ImGui.MenuItem("Generate Crate Markers"))
            {
                GenerateCrateMarkers();
            }

            DrawRecordingsMenu();

            ImGui.EndMenu();
        }

        ImGui.EndMainMenuBar();
    }

    /// <summary>Lists the level's recordings, each with a way to try it on whatever is selected and a way to be rid of it.</summary>
    private void DrawRecordingsMenu()
    {
        TagBlock<Recording> recordings = ((ScenarioTag)_editor!.Document.Slot.Tag).Recordings;
        if (!ImGui.BeginMenu("Recordings", recordings.Count > 0))
        {
            return;
        }

        for (int i = 0; i < recordings.Count; i++)
        {
            string unit = recordings[i].UnitName.Length > 0 ? recordings[i].UnitName : recordings[i].Unchecked ? "something with no name" : "the player";
            if (ImGui.BeginMenu($"{recordings[i].Name}  ({recordings[i].Length * Engine.Core.EngineInfo.SecondsPerTick:0.0} s, made on {unit})"))
            {
                if (ImGui.MenuItem("Play on what is selected, from its start"))
                {
                    Report(_editor.PlayRecording(i, fromStart: true));
                    _editor.IsRunning = true;
                }

                if (ImGui.MenuItem("Play on what is selected, from where it is"))
                {
                    Report(_editor.PlayRecording(i, fromStart: false));
                    _editor.IsRunning = true;
                }

                if (ImGui.MenuItem("Delete"))
                {
                    _editor.DeleteRecording(i);
                }

                ImGui.EndMenu();
            }
        }

        ImGui.EndMenu();
    }

    private void DrawToolbar()
    {
        if (_editor is null)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled("Open a level from the File menu.");
            return;
        }

        if (ImGui.Button(_editor.IsRunning ? Theme.WithIcon(Icons.Pause, "Pause (F5)") : Theme.WithIcon(Icons.Play, "Run (F5)")))
        {
            _editor.IsRunning = !_editor.IsRunning;
        }

        ImGui.SameLine();
        if (ImGui.Button(Theme.WithIcon(Icons.Step, "Step (F6)")))
        {
            Step();
        }

        ImGui.SameLine();
        if (ImGui.Button(Theme.WithIcon(Icons.Reset, "Reset (F7)")))
        {
            _editor.Reset();
        }

        ImGui.SameLine(0, Ui.Size(24));
        if (ImGui.Button(Theme.WithIcon(Icons.Person, "Play (Tab)")))
        {
            SwitchPlaying();
        }

        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(_editor.IsRecording
            ? $"Recording: {_editor.RecordedTicks * Engine.Core.EngineInfo.SecondsPerTick:0.0} s"
            : Player is null ? $"{_editor.DescribeWhoIsPlayed()}. F9 records" : "F9 records");

        ImGui.SameLine(0, Ui.Size(24));
        ImGui.BeginDisabled(!_editor.IsDirty);
        if (ImGui.Button(Theme.WithIcon(Icons.Save, "Save")))
        {
            Save();
        }

        ImGui.EndDisabled();
    }

    private void DrawStatus()
    {
        if (_editor is null)
        {
            return;
        }

        ImGui.TextUnformatted($"{_editor.Document.Path}{(_editor.IsDirty ? " (not saved)" : "")}");
        ImGui.SameLine(0, Ui.Size(24));
        SaveSystem saves = _editor.World.Saves;
        string saved = saves.HasCheckpoint ? $", checkpoint at tick {saves.CheckpointTick}" : "";
        Difficulty difficulty = _editor.World.Difficulty;
        string hardness = difficulty == Difficulty.Normal ? "" : $", {difficulty.ToString().ToLowerInvariant()}";
        ImGui.TextDisabled($"Tick {_editor.World.Tick}, {(_editor.IsRunning ? "running" : "paused")}{hardness}{saved}{(saves.IsWon ? ", won" : "")}");
        ImGui.SameLine(0, Ui.Size(24));
        ImGui.TextDisabled($"Camera {Camera.Position.X:F1}, {Camera.Position.Y:F1}, {Camera.Position.Z:F1}");
        if (_editor.NeedsPathfinding)
        {
            ImGui.SameLine(0, Ui.Size(24));
            ImGui.PushStyleColor(ImGuiCol.TextLink, Theme.Warning);
            bool isClicked = ImGui.TextLink(Theme.WithIcon(Icons.Warning, _editor.World.Navigation.Mesh is null
                ? "Nobody can walk on their own yet. Generate pathfinding"
                : "Pathfinding is out of date. Generate it again"));
            ImGui.PopStyleColor();
            ImGui.SetItemTooltip("Works out where characters can walk, as Scenario > Generate Pathfinding does.\nSave the level afterwards to keep it.");
            if (isClicked)
            {
                GeneratePathfinding();
            }
        }
    }

    // ---- Tool window ----

    private void DrawTools()
    {
        if (!ImGui.BeginTable("tools", 4))
        {
            return;
        }

        // Widths are shares of the window. They are written as fractions on purpose: a whole number would be taken for an ID.
        ImGui.TableSetupColumn("move", ImGuiTableColumnFlags.WidthStretch, 2.2f);
        ImGui.TableSetupColumn("show", ImGuiTableColumnFlags.WidthStretch, 1.0f);
        ImGui.TableSetupColumn("more", ImGuiTableColumnFlags.WidthStretch, 1.0f);
        ImGui.TableSetupColumn("yet more", ImGuiTableColumnFlags.WidthStretch, 1.0f);
        ImGui.TableNextColumn();
        ImGui.SeparatorText("Moving objects");
        if (ImGui.RadioButton("Move (W)", _tool == ImGuizmoOperation.Translate))
        {
            _tool = ImGuizmoOperation.Translate;
        }

        ImGui.SameLine();
        if (ImGui.RadioButton("Rotate (E)", _tool == ImGuizmoOperation.Rotate))
        {
            _tool = ImGuizmoOperation.Rotate;
        }

        ImGui.Checkbox("Snap", ref _snap);
        ImGui.Checkbox("Object's own axes", ref _useLocalAxes);

        // The same switches as the console's ai_render functions, three to a column.
        for (int i = 0; i < OverlayChoices.Length; i++)
        {
            if (i % 3 == 0)
            {
                ImGui.TableNextColumn();
                ImGui.SeparatorText(i == 0 ? "Show" : "##more");
            }

            (string label, DebugOverlays overlay, string function, string help) = OverlayChoices[i];
            bool isOn = (_log.Overlays & overlay) != 0;
            if (ImGui.Checkbox(label, ref isOn))
            {
                _log.Show(overlay, isOn);
            }

            ImGui.SetItemTooltip($"{help}\nIn the console: ({function} true)");
        }

        ImGui.EndTable();
    }

    // ---- Hierarchy view: folders on the left, what is in the chosen one on the right ----

    private void DrawHierarchy()
    {
        if (_editor is null)
        {
            return;
        }

        List<(PlacedObject Placed, string Name, string Tag)> objects = [.. _editor.ListObjects()];
        ForgetMissingGroup();
        bool isNewSelection = _editor.Selection != _shownSelection;
        if (isNewSelection)
        {
            // Clicking something in the level opens the folder it is in.
            _shownSelection = _editor.Selection;
            if (_shownSelection is PlacedObject selected && !IsShown(selected))
            {
                ShowFolder(Root.Find(selected.Block) ?? Root, selected.Encounter, selected.Squad);
            }
        }

        ImGui.BeginChild("folders", Ui.Size(170, 0), ImGuiChildFlags.Borders | ImGuiChildFlags.ResizeX);
        ImGui.PushStyleVar(ImGuiStyleVar.IndentSpacing, Ui.Size(12));
        DrawFolder(Root, objects);
        ImGui.PopStyleVar();
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginGroup();
        DrawChoices();
        ImGui.BeginChild("objects");
        HashSet<PlacedObject> live = [];
        foreach (DatumHandle handle in _editor.World.Objects)
        {
            if (_editor.FindPlaced(handle) is PlacedObject placed)
            {
                live.Add(placed);
            }
        }

        foreach ((PlacedObject placed, string name, string tag) in objects)
        {
            if (!IsShown(placed))
            {
                continue;
            }

            // Objects that a script has removed are still part of the level, so show them dimmed.
            bool isGone = !live.Contains(placed) && !LevelEditor.IsMarker(placed);
            ImGui.PushID(placed.GetHashCode());
            if (isGone)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Gone);
            }

            if (ImGui.Selectable(name, placed == _editor.Selection, ImGuiSelectableFlags.AllowDoubleClick))
            {
                _editor.Selection = _shownSelection = placed;
                if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
                {
                    LookAtSelected();
                }
            }

            if (tag.Length > 0)
            {
                ImGui.SetItemTooltip(tag);
            }

            if (isNewSelection && placed == _editor.Selection)
            {
                ImGui.SetScrollHereY();
            }

            if (isGone)
            {
                ImGui.PopStyleColor();
            }

            ImGui.PopID();
        }

        ImGui.EndChild();
        ImGui.EndGroup();
    }

    /// <summary>True if something belongs in the folder that is open.</summary>
    private bool IsShown(PlacedObject placed) => _folder.Blocks.Contains(placed.Block)
        && (_encounter < 0 || placed.Encounter == _encounter) && (_squad < 0 || placed.Squad == _squad);

    /// <summary>An undo can take away the encounter or squad whose folder is open.</summary>
    private void ForgetMissingGroup()
    {
        TagBlock<Encounter> encounters = ((ScenarioTag)_editor!.Document.Slot.Tag).Encounters;
        if (_encounter >= encounters.Count)
        {
            ShowFolder(Encounters);
        }
        else if (_encounter >= 0 && _squad >= encounters[_encounter].Squads.Count)
        {
            ShowFolder(Encounters, _encounter);
        }
    }

    private void DrawFolder(Folder folder, List<(PlacedObject Placed, string Name, string Tag)> objects)
    {
        TagBlock<Encounter> encounters = ((ScenarioTag)_editor!.Document.Slot.Tag).Encounters;
        bool hasInside = folder.Inside.Length > 0 || (folder == Encounters && encounters.Count > 0);
        bool isOpen = DrawFolderName(
            folder.Name, folder.Name, Count(objects, folder, -1, -1), hasInside, folder == _folder && _encounter < 0,
            out bool isClicked);
        if (isClicked)
        {
            ShowFolder(folder);
        }

        if (!isOpen)
        {
            return;
        }

        foreach (Folder inside in folder.Inside)
        {
            DrawFolder(inside, objects);
        }

        for (int i = 0; folder == Encounters && i < encounters.Count; i++)
        {
            Encounter encounter = encounters[i];
            bool isChosen = _folder == Encounters && _encounter == i;
            if (!DrawFolderName(
                encounter.Name.Length > 0 ? encounter.Name : $"encounter {i + 1}", $"encounter{i}", Count(objects, folder, i, -1),
                encounter.Squads.Count > 0, isChosen && _squad < 0, out isClicked))
            {
                ClickGroup(isClicked, i, -1);
                continue;
            }

            ClickGroup(isClicked, i, -1);
            for (int j = 0; j < encounter.Squads.Count; j++)
            {
                DrawFolderName(
                    LevelEditor.DescribeSquad(encounter.Squads[j], j), $"squad{j}", Count(objects, folder, i, j), false,
                    isChosen && _squad == j, out isClicked);
                ClickGroup(isClicked, i, j);
            }

            ImGui.TreePop();
        }

        ImGui.TreePop();

        void ClickGroup(bool isClicked, int encounter, int squad)
        {
            if (isClicked)
            {
                // With nothing selected, the Properties palette shows the encounter or squad itself.
                _editor.Selection = _shownSelection = null;
                ShowFolder(Encounters, encounter, squad);
            }
        }

        // A jump has two ends in the list, but is one thing. Move and firing positions are not things at all.
        static int Count(List<(PlacedObject Placed, string Name, string Tag)> objects, Folder folder, int encounter, int squad) =>
            objects.Count(item => item.Placed.Part == 0 && folder.Blocks.Contains(item.Placed.Block)
                && item.Placed.Block is not (LevelEditor.MovePositionBlock or LevelEditor.FiringPositionBlock)
                && (encounter < 0 || item.Placed.Encounter == encounter) && (squad < 0 || item.Placed.Squad == squad));
    }

    /// <summary>Draws one line of the folder tree. Returns true if it is open, and so needs closing with TreePop.</summary>
    private static bool DrawFolderName(string name, string id, int count, bool hasInside, bool isChosen, out bool isClicked)
    {
        ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.SpanAvailWidth | ImGuiTreeNodeFlags.OpenOnArrow
            | ImGuiTreeNodeFlags.OpenOnDoubleClick | ImGuiTreeNodeFlags.DefaultOpen;
        flags |= hasInside ? ImGuiTreeNodeFlags.None : ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen;
        flags |= isChosen ? ImGuiTreeNodeFlags.Selected : ImGuiTreeNodeFlags.None;
        bool isOpen = ImGui.TreeNodeEx($"{name} ({count})###{id}", flags);
        isClicked = ImGui.IsItemClicked() && !ImGui.IsItemToggledOpen();
        return isOpen && hasInside;
    }

    private void ShowFolder(Folder folder, int encounter = -1, int squad = -1)
    {
        (_folder, _encounter, _squad) = (folder, folder == Encounters ? encounter : -1, folder == Encounters ? squad : -1);
        if (_placing is not null && !FindChoices().Contains(_placing))
        {
            StartPlacing(null);
        }
    }

    /// <summary>Draws the list of things that can be placed from this folder, or a button to make room for some.</summary>
    private void DrawChoices()
    {
        if (_folder == Encounters && _squad < 0)
        {
            // Actors go in squads, and squads in encounters, so those come first.
            if (ImGui.Button(_encounter < 0 ? "New encounter" : "New squad", new Vector2(-1, 0)))
            {
                int added = _encounter < 0 ? _editor!.AddEncounter() : _editor!.AddSquad(_encounter);
                if (added < 0)
                {
                    _log.Add("There is no room for another.", isError: true);
                }
                else
                {
                    _editor.Selection = _shownSelection = null;
                    ShowFolder(Encounters, _encounter < 0 ? added : _encounter, _encounter < 0 ? -1 : added);
                }

                return;
            }

            if (_encounter < 0)
            {
                return;
            }
        }

        if (_placing == FiringPosition)
        {
            // Which group the next ones go in. A squad uses the groups it names.
            ImGui.SetNextItemWidth(Ui.Size(60));
            if (ImGui.BeginCombo("##group", _group.ToString()))
            {
                foreach (PositionGroup group in Enum.GetValues<PositionGroup>())
                {
                    if (ImGui.Selectable(group.ToString(), group == _group))
                    {
                        _group = group;
                    }
                }

                ImGui.EndCombo();
            }

            ImGui.SameLine();
        }

        if (_folder.Blocks is [LevelEditor.ConversationBlock])
        {
            // A conversation is not put anywhere. It is made empty, and filled in beside the list.
            if (ImGui.Button("New conversation", new Vector2(-1, 0)))
            {
                Report(_editor!.AddConversation());
                _shownSelection = _editor.Selection;
            }

            return;
        }

        ImGui.SetNextItemWidth(-1);

        // The list gives whole paths. Once one is picked, its name is enough.
        if (ImGui.BeginCombo("##place", _placing is null ? "Place something..." : $"Placing {Path.GetFileName(_placing)}", ImGuiComboFlags.HeightLarge))
        {
            if (ImGui.IsWindowAppearing())
            {
                _placeFilter = "";
                ImGui.SetKeyboardFocusHere();
            }

            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##filter", "Filter", ref _placeFilter, 256);
            foreach (string choice in FindChoices().Where(choice => choice.Contains(_placeFilter, StringComparison.OrdinalIgnoreCase)))
            {
                if (ImGui.Selectable(choice, choice == _placing))
                {
                    StartPlacing(choice == _placing ? null : choice);
                }
            }

            ImGui.EndCombo();
        }

        if (_folder != Root && _folder.Blocks.Contains(LevelEditor.CameraBlock))
        {
            // A camera point is made from the view, as in Halo's editor, and not by clicking in the level.
            if (ImGui.Button("Add a camera point from this view", new Vector2(-1, 0)))
            {
                Report(_editor!.PlaceCamera(
                    Camera.Position.ToNumerics(), Camera.Yaw * (180 / MathF.PI), Camera.Pitch * (180 / MathF.PI)));
            }
        }

        if (_placing is not null)
        {
            ImGui.TextDisabled(_placing == FlightPoint ? "Click one place after another. Each point goes in 2 m up."
                : _placing != Jump ? "Click in the level. Esc stops."
                : _jumpStart is null ? "Click where they jump from." : "Click where they land.");
        }
    }

    /// <summary>The tags that go in the chosen folder, and anything else that is placed like one.</summary>
    private List<string> FindChoices()
    {
        List<string> choices = [];
        if (_folder == Encounters)
        {
            // Firing positions belong to an encounter. Everything else goes in one of its squads.
            if (_encounter >= 0)
            {
                choices.Add(FiringPosition);
            }

            if (_squad >= 0)
            {
                choices.Add(MovePosition);
                choices.AddRange(_paths.Where(path => path.EndsWith(".actor_variant", StringComparison.Ordinal)));
            }

            return choices;
        }

        if (_folder.Blocks.Contains(LevelEditor.StartBlock))
        {
            choices.Add(PlayerStart);
        }

        if (_folder.Blocks.Contains(LevelEditor.JumpBlock))
        {
            choices.Add(Jump);
        }

        if (_folder.Blocks.Contains(LevelEditor.FlightPointBlock))
        {
            choices.Add(FlightPoint);
        }

        if (_folder.Blocks.Contains(LevelEditor.VolumeBlock))
        {
            choices.Add(TriggerVolume);
        }

        if (_folder.Blocks.Contains(LevelEditor.FlagBlock))
        {
            choices.Add(CutsceneFlag);
        }

        if (_folder.Blocks.Contains(LevelEditor.DecalBlock))
        {
            choices.AddRange(_paths.Where(path => path.EndsWith(DecalType, StringComparison.Ordinal)));
        }

        if (_folder.Blocks.Contains(LevelEditor.FogBlock))
        {
            choices.AddRange(_paths.Where(path => path.EndsWith(FogType, StringComparison.Ordinal)));
        }

        foreach (string path in _paths)
        {
            if (LevelEditor.FindBlock(Path.GetExtension(path).TrimStart('.')) is string block && _folder.Blocks.Contains(block))
            {
                choices.Add(path);
            }
        }

        return choices;
    }

    // ---- Game window: the level ----

    private void DrawView(float seconds)
    {
        View = (ImGui.GetWindowPos(), ImGui.GetWindowSize());
        if (_editor is null)
        {
            return;
        }

        if (Player is not null)
        {
            Player.DrawDisplay(ImGui.GetWindowDrawList(), View.Position, View.Size);
            ImGui.SetCursorPos(new Vector2(Ui.Size(12), View.Size.Y - Ui.Size(30)));
            ImGui.TextUnformatted(_editor!.IsRecording
                ? $"Recording: {_editor.RecordedTicks * Engine.Core.EngineInfo.SecondsPerTick:0.0} s. F9, Tab or Esc: stop and name it"
                : _editor.World.Player.IsBumpPossessionOn
                    ? "Tab or Esc: back to editing. F9: record. F8: become who you look at, or walk into them. Backspace: camera"
                    : "Tab or Esc: back to editing. F9: record. F8: become who you look at. Backspace: camera");
            return;
        }

        Matrix4x4 view = Camera.View.ToNumerics();
        Matrix4x4 projection = FlyCamera.GetProjection(View.Size.X / View.Size.Y).ToNumerics();
        ImDrawListPtr lines = ImGui.GetWindowDrawList();
        if (_editor.GetSelected() is var (position, rotation, size))
        {
            DrawOutline(lines, view * projection, position, rotation, size);
            DrawHandles(lines, view, projection, position, rotation);
        }
        else
        {
            _isDragging = false;
        }

        DrawStarts(lines, view * projection);
        DrawVolumes(lines, view * projection);
        DrawFlags(lines, view * projection);
        DrawDecalMarks(lines, view * projection);
        DrawFogPlanes(lines, view * projection);
        DrawCameraPoints(lines, view * projection);
        DrawSquads(lines, view * projection);
        DrawPositions(lines, view * projection);
        DrawJumps(lines, view * projection);
        DrawFlightHints(lines, view * projection);
        DrawBreakables(lines, view * projection);
        DrawCrateHints(lines, view * projection);
        DrawWalks(lines, view * projection);
        DrawSenses(lines, view * projection);
        DrawSpeech(lines, view * projection);
        if (_editor.World.Objects.Count == 0)
        {
            ImGui.SetCursorPos(Ui.Size(16, 16));
            ImGui.TextUnformatted("This level is empty. Pick something to place in the Hierarchy view, then click here.");
        }

        bool isHovered = ImGui.IsWindowHovered();
        Fly(isHovered, seconds);
        if (isHovered && !_isFlying && !_isDragging && !IsOverHandles() && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            Click(view * projection, sendsSelected: ImGui.GetIO().KeyCtrl);
        }

        if (_placing is not null && isHovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        }
    }

    private bool IsOverHandles() => _editor!.GetSelected() is not null && ImGuizmo.IsOver();

    private void Fly(bool isHovered, float seconds)
    {
        // Flying starts in the view, but may carry on outside it until the button is let go.
        _isFlying = ImGui.IsMouseDown(ImGuiMouseButton.Right)
            && (_isFlying || (isHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Right)));
        if (_isFlying)
        {
            var move = new Vector3(
                Axis(ImGuiKey.D, ImGuiKey.A), Axis(ImGuiKey.E, ImGuiKey.Q), Axis(ImGuiKey.W, ImGuiKey.S));
            Camera.Update(ImGui.GetIO().MouseDelta / Ui.Scale, move, ImGui.GetIO().KeyShift, seconds);
        }

        static float Axis(ImGuiKey positive, ImGuiKey negative) =>
            (ImGui.IsKeyDown(positive) ? 1 : 0) - (ImGui.IsKeyDown(negative) ? 1 : 0);
    }

    private void DrawHandles(ImDrawListPtr lines, Matrix4x4 view, Matrix4x4 projection, Vector3 position, Quaternion rotation)
    {
        // While dragging, keep working on the same exact numbers. The tag's are rounded, and would make it creep.
        if (!_isDragging)
        {
            _dragged = Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(position);
        }

        ImGuizmo.SetDrawlist(lines);
        ImGuizmo.SetRect(View.Position.X, View.Position.Y, View.Size.X, View.Size.Y);
        ImGuizmo.SetGizmoSizeClipSpace(0.18f);
        ImGuizmo.Enable(!_isFlying && _placing is null);
        bool isMove = _tool == ImGuizmoOperation.Translate;
        var snap = new Vector3(_snap ? isMove ? MoveSnap : TurnSnap : 0);
        bool hasMoved = ImGuizmo.Manipulate(
            ref view, ref projection, _tool, _useLocalAxes ? ImGuizmoMode.Local : ImGuizmoMode.World, ref _dragged, ref snap.X);
        bool wasDragging = _isDragging;
        _isDragging = ImGuizmo.IsUsing();
        _dragHasMoved &= wasDragging;
        if (hasMoved && Matrix4x4.Decompose(_dragged, out _, out Quaternion newRotation, out Vector3 newPosition))
        {
            // Keep the part this tool does not change exactly as it was.
            _editor!.MoveSelected(isMove ? newPosition : position, isMove ? rotation : newRotation, continues: _dragHasMoved);
            _dragHasMoved = true;
        }
    }

    /// <summary>Draws a box around the selected object.</summary>
    private void DrawOutline(ImDrawListPtr lines, Matrix4x4 camera, Vector3 position, Quaternion rotation, Vector3 size)
    {
        Span<Vector4> corners = stackalloc Vector4[8];
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2 & 1) - 0.5f) * size * 1.02f;
            corners[i] = Vector4.Transform(new Vector4(position + Vector3.Transform(corner, rotation), 1), camera);
        }

        for (int i = 0; i < 8; i++)
        {
            foreach (int axis in (ReadOnlySpan<int>)[1, 2, 4])
            {
                // Each edge joins two corners that differ in one direction. Skip any that pass behind the camera.
                if ((i & axis) == 0 && corners[i].W > 0.05f && corners[i | axis].W > 0.05f)
                {
                    lines.AddLine(ToScreen(corners[i]), ToScreen(corners[i | axis]), 0xFF30C0FF, Ui.Size(2));
                }
            }
        }
    }

    /// <summary>Marks where the player can start, with a line showing which way they face.</summary>
    private void DrawStarts(ImDrawListPtr lines, Matrix4x4 camera)
    {
        var scenario = (ScenarioTag)_editor!.Document.Slot.Tag;
        for (int i = 0; i < scenario.PlayerStarts.Count; i++)
        {
            Vector3 start = scenario.PlayerStarts[i].Position;
            Vector3 forward = Vector3.Transform(-Vector3.UnitZ, Angles.ToQuaternion(scenario.PlayerStarts[i].Rotation));
            Vector4 from = Vector4.Transform(new Vector4(start, 1), camera);
            Vector4 to = Vector4.Transform(new Vector4(start + forward, 1), camera);
            if (from.W > 0.05f && to.W > 0.05f)
            {
                const uint Color = 0xFF60E060;
                lines.AddLine(ToScreen(from), ToScreen(to), Color, Ui.Size(3));
                lines.AddCircleFilled(ToScreen(from), Ui.Size(7), Color);
                lines.AddText(ToScreen(from) + Ui.Size(10, -9), Color, $"start {i + 1}");
            }
        }
    }

    /// <summary>Draws every trigger volume as a box with its name. One with the player inside is brighter.</summary>
    private void DrawVolumes(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Empty = 0xFF40A0E0;
        const uint Entered = 0xFF40FFFF;
        World world = _editor!.World;
        DatumHandle player = world.Objects.Exists(world.Player.Biped) ? world.Player.Biped : DatumHandle.None;
        var scenario = (ScenarioTag)_editor.Document.Slot.Tag;
        Span<Vector3> corners = stackalloc Vector3[8];
        for (int i = 0; i < scenario.TriggerVolumes.Count; i++)
        {
            TriggerVolume volume = scenario.TriggerVolumes[i];
            Quaternion turned = Angles.ToQuaternion(volume.Rotation);
            var box = new VolumeInfo(volume.Position, Quaternion.Conjugate(turned), volume.Size);
            uint color = !player.IsNone && box.Contains(world.Objects.Get(player).Position) ? Entered : Empty;
            for (int j = 0; j < 8; j++)
            {
                corners[j] = volume.Position + Vector3.Transform(new Vector3(j & 1, j >> 1 & 1, j >> 2 & 1) * volume.Size, turned);
            }

            for (int j = 0; j < 8; j++)
            {
                foreach (int axis in (ReadOnlySpan<int>)[1, 2, 4])
                {
                    if ((j & axis) == 0)
                    {
                        DrawLine(lines, camera, corners[j], corners[j | axis], color, 1.5f);
                    }
                }
            }

            DrawText(lines, camera, volume.Position + Vector3.Transform(volume.Size / 2, turned), color, volume.Name);
        }
    }

    /// <summary>Marks every camera point with its name, and the corners of what it sees.</summary>
    private void DrawCameraPoints(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Color = 0xFF60E0FF;
        Span<Vector3> corners = stackalloc Vector3[4];
        foreach (CameraPoint point in ((ScenarioTag)_editor!.Document.Slot.Tag).CameraPoints)
        {
            Quaternion turned = Angles.ToQuaternion(point.Rotation);
            float tall = MathF.Tan((point.FieldOfView > 0 ? point.FieldOfView * (MathF.PI / 180) : FlyCamera.FieldOfView) / 2) * 0.6f;
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector3((i is 0 or 3 ? -1 : 1) * tall * 16 / 9, (i < 2 ? 1 : -1) * tall, -0.6f);
                corners[i] = point.Position + Vector3.Transform(corner, turned);
            }

            for (int i = 0; i < 4; i++)
            {
                DrawLine(lines, camera, point.Position, corners[i], Color, 2);
                DrawLine(lines, camera, corners[i], corners[(i + 1) % 4], Color, 2);
            }

            DrawDot(lines, camera, point.Position, Color);
            Vector4 clip = Vector4.Transform(new Vector4(point.Position, 1), camera);
            if (clip.W > 0.05f)
            {
                lines.AddText(ToScreen(clip) + Ui.Size(8, 8), Color, point.Name);
            }
        }
    }

    /// <summary>
    /// Marks every decal that was placed by hand with a dot and a line out of its surface, while the Decals folder
    /// is open or one is selected. A decal that has been moved off every surface shows nothing else to find it by.
    /// </summary>
    private void DrawDecalMarks(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Color = 0xFF60D0FF;
        if (!_folder.Blocks.Contains(LevelEditor.DecalBlock) && _editor!.Selection?.Block != LevelEditor.DecalBlock)
        {
            return;
        }

        foreach (DecalPlacement decal in ((ScenarioTag)_editor!.Document.Slot.Tag).Decals)
        {
            Vector3 forward = Vector3.Transform(-Vector3.UnitZ, Angles.ToQuaternion(decal.Rotation));
            DrawLine(lines, camera, decal.Position, decal.Position + forward * 0.3f, Color, 2);
            DrawDot(lines, camera, decal.Position, Color);
        }
    }

    /// <summary>Outlines the top of every fog plane, while the Fog planes folder is open or one is selected.</summary>
    private void DrawFogPlanes(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Color = 0xFFE0E0C0;
        if (!_folder.Blocks.Contains(LevelEditor.FogBlock) && _editor!.Selection?.Block != LevelEditor.FogBlock)
        {
            return;
        }

        foreach (FogPlane plane in ((ScenarioTag)_editor!.Document.Slot.Tag).FogPlanes)
        {
            for (int corner = 0; corner < 4; corner++)
            {
                DrawLine(lines, camera, plane.FindCorner(corner), plane.FindCorner((corner + 1) % 4), Color, 1.5f);
            }
        }
    }

    /// <summary>Marks every cutscene flag with its name, and a line showing which way it faces.</summary>
    private void DrawFlags(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Color = 0xFFFFA060;
        foreach (CutsceneFlag flag in ((ScenarioTag)_editor!.Document.Slot.Tag).CutsceneFlags)
        {
            Vector3 forward = Vector3.Transform(-Vector3.UnitZ, Angles.ToQuaternion(flag.Rotation));
            DrawLine(lines, camera, flag.Position, flag.Position + forward * 0.7f, Color, 3);
            DrawDot(lines, camera, flag.Position, Color);

            // Under the dot, because a flag is often put where a player start is, and that is labelled beside it.
            Vector4 clip = Vector4.Transform(new Vector4(flag.Position, 1), camera);
            if (clip.W > 0.05f)
            {
                lines.AddText(ToScreen(clip) + Ui.Size(8, 8), Color, flag.Name);
            }
        }
    }

    /// <summary>
    /// Marks the firing positions of the encounter being worked on, or of every encounter,
    /// each with its letter. If asked to, colors those of the selected actor's encounter by how much it likes each: green for the best,
    /// through to red, and gray for ones it may not use. A ring is the one it picked.
    /// </summary>
    private void DrawPositions(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Plain = 0xFFE0D0B0;
        const uint Unusable = 0xFF808080;
        World world = _editor!.World;
        TagBlock<Encounter> encounters = ((ScenarioTag)_editor.Document.Slot.Tag).Encounters;
        (int scored, int count, int chosen) = (-1, 0, -1);
        bool showsAll = _log.Shows(DebugOverlays.FiringPositions);

        // The one that something is selected in, and otherwise the one whose folder is open.
        int current = !_log.Shows(DebugOverlays.Everything) ? -1
            : _editor.Selection is PlacedObject { Encounter: >= 0 } inside ? inside.Encounter : _encounter;
        if (_log.Shows(DebugOverlays.Evaluations) && _editor.Selection is PlacedObject selected && _editor.FindLive(selected) is { IsNone: false } handle
            && world.Objects.Get(handle).Type == ObjectType.Biped)
        {
            count = world.Actors.ScorePositions(handle, _scores, out chosen);
            scored = count > 0 ? selected.Encounter : -1;
        }

        ReadOnlySpan<float> scores = _scores.AsSpan(0, count);
        (float worst, float best) = (float.MaxValue, float.MinValue);
        foreach (float score in scores)
        {
            (worst, best) = float.IsNaN(score) ? (worst, best) : (Math.Min(worst, score), Math.Max(best, score));
        }

        for (int i = 0; i < encounters.Count; i++)
        {
            for (int j = 0; j < encounters[i].FiringPositions.Count; j++)
            {
                // With the markers turned off, there are still the ones being rated, and the one being edited.
                bool isSelected = _editor.Selection == new PlacedObject(LevelEditor.FiringPositionBlock, j, 0, i);
                if (!showsAll && i != current && i != scored && !isSelected)
                {
                    continue;
                }

                FiringPosition position = encounters[i].FiringPositions[j];
                string label = position.GroupIndex.ToString();
                uint color = Plain;
                if (i == scored && j < count)
                {
                    // From red for the worst to green for the best.
                    float share = float.IsNaN(scores[j]) ? 0 : best > worst ? (scores[j] - worst) / (best - worst) : 1;
                    color = float.IsNaN(scores[j]) ? Unusable
                        : 0xFF400000 | (uint)(60 + 195 * share) << 8 | (uint)(60 + 195 * (1 - share));
                    label = float.IsNaN(scores[j]) ? label : $"{label} {scores[j]:F1}";
                    if (j == chosen)
                    {
                        Vector4 clip = Vector4.Transform(new Vector4(world.At(position), 1), camera);
                        if (clip.W > 0.05f)
                        {
                            lines.AddCircle(ToScreen(clip), Ui.Size(10), 0xFFFFFFFF, 0, Ui.Size(2));
                        }
                    }
                }

                DrawDot(lines, camera, world.At(position), color);
                DrawText(lines, camera, world.At(position), color, label);
            }
        }
    }

    /// <summary>Marks where squads patrol, and any starting location that has nobody standing on it right now.</summary>
    private void DrawSquads(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Color = 0xFFFFC850;
        TagBlock<Encounter> encounters = ((ScenarioTag)_editor!.Document.Slot.Tag).Encounters;
        for (int i = 0; i < encounters.Count; i++)
        {
            for (int j = 0; j < encounters[i].Squads.Count; j++)
            {
                Squad squad = encounters[i].Squads[j];
                string name = LevelEditor.DescribeSquad(squad, j);
                for (int k = 0; k < squad.StartingLocations.Count; k++)
                {
                    StartingLocation start = squad.StartingLocations[k];
                    if (_editor.FindLive(new PlacedObject(LevelEditor.StartingLocationBlock, k, 0, i, j)).IsNone)
                    {
                        DrawMarker(start.Position, start.Facing, $"{name} {k + 1}");
                    }
                }

                for (int k = 0; k < squad.MovePositions.Count; k++)
                {
                    MovePosition move = squad.MovePositions[k];
                    DrawMarker(_editor.World.At(move), move.Facing, $"{name} move {k + 1}");
                    if (k > 0)
                    {
                        DrawLine(lines, camera, _editor.World.At(squad.MovePositions[k - 1]), _editor.World.At(move), Color & 0x80FFFFFF, 1.5f);
                    }
                }
            }
        }

        void DrawMarker(Vector3 position, float facing, string label)
        {
            Vector3 forward = Vector3.Transform(-Vector3.UnitZ, Angles.ToQuaternion(new Vector3(facing, 0, 0)));
            DrawLine(lines, camera, position, position + forward * 0.7f, Color, 3);
            DrawDot(lines, camera, position, Color);
            DrawText(lines, camera, position, Color, label);
        }
    }

    /// <summary>How far above where the mouse clicked a new point of a flight hint goes.</summary>
    private const float FlightPointHeight = 2;

    /// <summary>Draws each flight hint as the line a flyer follows along it, with a dot at each of its points.</summary>
    /// <summary>Draws a box round each piece of the level that can break: pale for one that is whole, red for one that has broken.</summary>
    private void DrawBreakables(ImDrawListPtr lines, Matrix4x4 camera)
    {
        ReadOnlySpan<BreakableSurface> surfaces = _editor!.World.Breakables.Surfaces;
        for (int i = 0; i < surfaces.Length; i++)
        {
            (Vector3 low, Vector3 high) = (surfaces[i].Low, surfaces[i].High);
            uint color = _editor.World.Breakables.IsBroken(i) ? 0xC04040FF : 0xC0FFE0A0;
            for (int corner = 0; corner < 8; corner++)
            {
                // From each corner, the edges that lead to the corner one step further along each axis.
                var from = new Vector3((corner & 1) != 0 ? high.X : low.X, (corner & 2) != 0 ? high.Y : low.Y, (corner & 4) != 0 ? high.Z : low.Z);
                for (int axis = 0; axis < 3; axis++)
                {
                    if ((corner & (1 << axis)) == 0)
                    {
                        Vector3 to = from;
                        to[axis] = high[axis];
                        DrawLine(lines, camera, from, to, color, 1.5f);
                    }
                }
            }

            DrawText(lines, camera, surfaces[i].Middle, color, _editor.World.Breakables.IsBroken(i) ? "broken" : "breakable");
        }
    }

    /// <summary>
    /// While paths are shown, marks where each crate can be vaulted, mounted and hoisted
    /// onto, with Halo 2's letters and colors: a green V, an orange M and a blue H.
    /// </summary>
    private void DrawCrateHints(ImDrawListPtr lines, Matrix4x4 camera)
    {
        if (!_log.Shows(DebugOverlays.Paths))
        {
            return;
        }

        World world = _editor!.World;
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            if (data.Type != ObjectType.Crate || world.Objects.GetDefinition(handle) is not CrateTag { Model.Tag: ModelTag model }
                || model.FindDataProblem() is not null)
            {
                continue;
            }

            for (int i = 0; i < model.Markers.Count; i++)
            {
                (uint color, string letter) = model.Markers[i].Name switch
                {
                    // Often all at one place, so each letter is written a little further along than the last.
                    ModelTag.VaultMarker => (0xFF40E040, "V"),
                    ModelTag.MountMarker => (0xFF30A0FF, "   M"),
                    ModelTag.HoistCrouchMarker or ModelTag.HoistStandMarker => (0xFFFF8040, "      H"),

                    // Halo's letters for places to hide are not known. These are ours: B for a bunker, and C for a corner.
                    ModelTag.BunkerMarker => (0xFFE0E0E0, "B"),
                    ModelTag.CornerLeftMarker or ModelTag.CornerRightMarker => (0xFFE0E0E0, "C"),
                    _ => (0u, ""),
                };
                if (letter.Length > 0)
                {
                    Vector3 place = data.Position + Vector3.Transform(Poser.FindRestMarker(model, i).Translation, data.Rotation);
                    DrawDot(lines, camera, place, color);
                    DrawText(lines, camera, place, color, letter);
                }
            }
        }
    }

    private void DrawFlightHints(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Color = 0xFFE0C040;
        foreach (FlightHint hint in ((ScenarioTag)_editor!.Document.Slot.Tag).FlightHints)
        {
            for (int i = 0; i < hint.Points.Count; i++)
            {
                if (i > 0)
                {
                    DrawLine(lines, camera, hint.Points[i - 1].Position, hint.Points[i].Position, Color, 3);
                }

                DrawDot(lines, camera, hint.Points[i].Position, Color);
            }

            if (hint.Points.Count > 0 && hint.Name.Length > 0)
            {
                DrawText(lines, camera, hint.Points[0].Position, Color, hint.Name);
            }
        }
    }

    /// <summary>Draws each jump as an arc, with a dot at each end that can be jumped from.</summary>
    private void DrawJumps(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Color = 0xFFE060E0;
        foreach (JumpHint jump in ((ScenarioTag)_editor!.Document.Slot.Tag).JumpHints)
        {
            const int Steps = 12;
            float height = 0.6f + Math.Max(jump.Start.Y, jump.End.Y);
            Vector3 last = jump.Start;
            for (int i = 1; i <= Steps; i++)
            {
                float part = (float)i / Steps;
                Vector3 next = Vector3.Lerp(jump.Start, jump.End, part);
                next.Y += 4 * part * (1 - part) * (height - (jump.Start.Y + jump.End.Y) / 2);
                DrawLine(lines, camera, last, next, Color, 3);
                last = next;
            }

            DrawDot(lines, camera, jump.Start, Color);
            if (!jump.IsOneWay)
            {
                DrawDot(lines, camera, jump.End, Color);
            }
        }

        if (_placing == Jump && _jumpStart is Vector3 start)
        {
            DrawDot(lines, camera, start, Color);
        }
    }

    /// <summary>Draws where bipeds are going: the selected one, or all of them while the navmesh is shown.</summary>
    private void DrawWalks(ImDrawListPtr lines, Matrix4x4 camera)
    {
        const uint Color = 0xFF40FFFF;
        World world = _editor!.World;
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            if (data.Type != ObjectType.Biped || (!_log.Shows(DebugOverlays.Paths) && _editor.FindPlaced(handle) != _editor.Selection))
            {
                continue;
            }

            WalkData walk = world.Navigation.Get(handle);
            if (walk.State != WalkState.Walking)
            {
                continue;
            }

            var lift = new Vector3(0, 0.1f, 0);
            float half = ((BipedTag)world.Objects.GetDefinition(handle)).Size.Y / 2;
            Vector3 from = _editor.Clock.GetTransform(handle).Position - new Vector3(0, half, 0) + lift;
            for (int i = walk.NextCorner; i < walk.CornerCount; i++)
            {
                Vector3 to = world.At(walk.Corners[i].Position) + lift;
                DrawLine(lines, camera, from, to, Color, 2);
                from = to;
            }

            DrawDot(lines, camera, world.At(walk.Goal) + lift, Color);
        }
    }

    /// <summary>
    /// Draws what actors can see, where they think their enemies are, and what they
    /// are doing: the selected one, or all of them if asked to.
    /// </summary>
    private void DrawSenses(ImDrawListPtr lines, Matrix4x4 camera)
    {
        World world = _editor!.World;
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            // The selected actor shows everything. The others show whatever is turned on.
            // Something that no placement made, such as a body the player was given, is never the selection.
            bool isSelected = _editor.Selection is not null && _editor.FindPlaced(handle) == _editor.Selection;
            bool showsSight = isSelected || _log.Shows(DebugOverlays.VisionCones);
            bool showsProps = isSelected || _log.Shows(DebugOverlays.Props);
            bool showsState = isSelected || _log.Shows(DebugOverlays.States);
            if (data.Type == ObjectType.Vehicle && showsState)
            {
                // Who may get into it, and who is in each seat or has claimed it.
                float above = ((VehicleTag)world.Objects.GetDefinition(handle)).Size.Y / 2 + 1.6f;
                DrawText(lines, camera, _editor.Clock.GetTransform(handle).Position + new Vector3(0, above, 0), 0xFFE0E0E0, LevelEditor.DescribeVehicle(world, handle));
            }

            if (data.Type != ObjectType.Biped || !(showsSight || showsProps || showsState))
            {
                continue;
            }

            if (!world.Actors.Get(handle).IsActive)
            {
                // Nobody is thinking for it, as with the player's own biped, but it still has clips to show.
                if (showsState)
                {
                    float top = ((BipedTag)world.Objects.GetDefinition(handle)).Size.Y / 2 + 0.25f;
                    DrawText(lines, camera, _editor.Clock.GetTransform(handle).Position + new Vector3(0, top, 0), 0xFFC0C0C0, LevelEditor.DescribeClips(world, handle));
                }

                continue;
            }

            ActorData actor = world.Actors.Get(handle);
            (ActorVariantTag variant, ActorTag tag) = world.Actors.GetTags(actor);
            uint color = actor.Alertness switch
            {
                Alertness.NonCombat => 0xFF70E070,
                Alertness.Guard => 0xFF40C0FF,
                _ => 0xFF5050FF,
            };
            float half = ((BipedTag)world.Objects.GetDefinition(handle)).Size.Y / 2;
            Vector3 position = _editor.Clock.GetTransform(handle).Position;
            Vector3 feet = position - new Vector3(0, half - 0.1f, 0);
            if (showsSight)
            {
                DrawSight(lines, camera, feet, world.Bipeds.Get(handle).Yaw, tag, ActorSystem.FindVisionRange(variant, tag), color);
            }

            string label = DescribeAction(actor.Action) + (actor.IsEnraged ? ", berserk" : "");
            foreach (Prop prop in actor.Props)
            {
                if (prop.Unit.IsNone)
                {
                    continue;
                }

                if (prop.Knowledge == Knowledge.Glimpsed)
                {
                    label += $", noticing someone ({prop.Notice * 100:F0}%)";
                    continue;
                }

                if (!showsProps)
                {
                    continue;
                }

                // A solid line means it can see them. Otherwise, this is only where it thinks they are.
                DrawLine(lines, camera, position + new Vector3(0, half * 0.8f, 0), world.At(prop.Position), color, prop.IsVisible != 0 ? 3 : 1);
                DrawDot(lines, camera, world.At(prop.Position), color);
                if (prop.IsVisible == 0)
                {
                    DrawText(lines, camera, world.At(prop.Position), color, "?");
                }
            }

            if (showsState)
            {
                // What it is doing, and under that the clip it is playing and the frame it is on.
                string clips = LevelEditor.DescribeClips(world, handle);
                string ride = LevelEditor.DescribeRide(world, handle);
                label = ride.Length > 0 ? $"{label}, {ride}" : label;
                DrawText(lines, camera, position + new Vector3(0, half + 0.25f, 0), color, clips.Length > 0 ? $"{label}\n{clips}" : label);
            }
        }
    }

    /// <summary>Draws the edge of what an actor can see, flat on the ground.</summary>
    private void DrawSight(
        ImDrawListPtr lines, Matrix4x4 camera, Vector3 feet, float yaw, ActorTag tag, float range, uint color)
    {
        const int Step = 3;
        Vector3 last = Edge(-180);
        for (int degrees = -180 + Step; degrees <= 180; degrees += Step)
        {
            Vector3 next = Edge(degrees);
            DrawLine(lines, camera, last, next, color, 1.5f);
            last = next;
        }

        Vector3 Edge(int degrees)
        {
            float angle = yaw + degrees * (MathF.PI / 180);
            return feet - new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle)) * Senses.FindSight(tag, range, Math.Abs(degrees));
        }
    }

    private static string DescribeAction(ActorAction action) => action switch
    {
        ActorAction.Wait => "Waiting",
        ActorAction.Return => "Going to its post",
        ActorAction.Alert => "Watching",
        ActorAction.Search => "Searching",
        ActorAction.Avoid => "Running from a grenade",
        ActorAction.Cover => "Taking cover",
        ActorAction.Flee => "Running away",
        ActorAction.Cower => "Cowering",
        ActorAction.Charge => "Charging",
        _ => "Fighting",
    };

    /// <summary>Writes what was just said above whoever said it, or where they were if they are gone.</summary>
    private void DrawSpeech(ImDrawListPtr lines, Matrix4x4 camera)
    {
        if (!_log.Shows(DebugOverlays.Speech))
        {
            return;
        }

        World world = _editor!.World;
        foreach (SpokenLine line in _editor.Clock.Speech.Recent)
        {
            bool isHere = world.Objects.Exists(line.Speaker);
            Vector3 position = isHere ? _editor.Clock.GetTransform(line.Speaker).Position : line.Position;
            float half = isHere && world.Objects.GetDefinition(line.Speaker) is BipedTag tag ? tag.Size.Y / 2 : 0.9f;
            DrawText(lines, camera, position + new Vector3(0, half + 0.55f, 0), 0xFFFFFFFF, line.Text);
        }
    }

    private void DrawText(ImDrawListPtr lines, Matrix4x4 camera, Vector3 point, uint color, string text)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1), camera);
        if (clip.W > 0.05f)
        {
            lines.AddText(ToScreen(clip) + Ui.Size(8, -8), color, text);
        }
    }

    private void DrawLine(ImDrawListPtr lines, Matrix4x4 camera, Vector3 from, Vector3 to, uint color, float width)
    {
        const float Nearest = 0.05f;
        Vector4 a = Vector4.Transform(new Vector4(from, 1), camera);
        Vector4 b = Vector4.Transform(new Vector4(to, 1), camera);
        if (a.W < Nearest && b.W < Nearest)
        {
            return;
        }

        // Long lines often start behind the camera, so cut off just that part.
        if (a.W < Nearest)
        {
            a = Vector4.Lerp(a, b, (Nearest - a.W) / (b.W - a.W));
        }
        else if (b.W < Nearest)
        {
            b = Vector4.Lerp(b, a, (Nearest - b.W) / (a.W - b.W));
        }

        lines.AddLine(ToScreen(a), ToScreen(b), color, Ui.Size(width));
    }

    private void DrawDot(ImDrawListPtr lines, Matrix4x4 camera, Vector3 point, uint color)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1), camera);
        if (clip.W > 0.05f)
        {
            lines.AddCircleFilled(ToScreen(clip), Ui.Size(5), color);
        }
    }

    private Vector2 ToScreen(Vector4 clip) =>
        View.Position + new Vector2(clip.X / clip.W + 1, 1 - clip.Y / clip.W) / 2 * View.Size;

    /// <param name="sendsSelected">True to send the selected biped there, and not select or place anything.</param>
    private void Click(Matrix4x4 camera, bool sendsSelected)
    {
        Vector2 mouse = (ImGui.GetMousePos() - View.Position) / View.Size;
        if (!Matrix4x4.Invert(camera, out Matrix4x4 toWorld))
        {
            return;
        }

        Vector4 far = Vector4.Transform(new Vector4(mouse.X * 2 - 1, 1 - mouse.Y * 2, 1, 1), toWorld);
        Vector3 origin = Camera.Position.ToNumerics();
        Vector3 direction = Vector3.Normalize(new Vector3(far.X, far.Y, far.Z) / far.W - origin);
        RayHit? hit = RayCaster.Cast(_editor!.World, origin, direction);
        if (sendsSelected || _placing is Jump or FlightPoint or MovePosition or FiringPosition or TriggerVolume or CutsceneFlag)
        {
            if (hit is not RayHit ground)
            {
                return;
            }

            if (sendsSelected)
            {
                Report(_editor.WalkSelected(ground.Point));
            }
            else if (_placing == FiringPosition)
            {
                Report(_editor.PlaceFiringPosition(_encounter, Snap(ground.Point, ground.Normal), _group));
            }
            else if (_placing == TriggerVolume)
            {
                Report(_editor.PlaceVolume(Snap(ground.Point, ground.Normal)));
            }
            else if (_placing == FlightPoint)
            {
                // A click lands on something, and a flyer wants room under it. The move handle takes it the rest of the way.
                Report(_editor.PlaceFlightPoint(Snap(ground.Point, ground.Normal) + new Vector3(0, FlightPointHeight, 0)));
            }
            else if (_placing == CutsceneFlag)
            {
                // Something moved to a flag has its middle put there, so the flag goes where a person's middle would be.
                Report(_editor.PlaceFlag(
                    Snap(ground.Point, ground.Normal) + new Vector3(0, FlagHeight, 0), Camera.Yaw * (180 / MathF.PI)));
            }
            else if (_placing == MovePosition)
            {
                Report(_editor.PlaceMovePosition(
                    _encounter, _squad, Snap(ground.Point, ground.Normal), Camera.Yaw * (180 / MathF.PI)));
            }
            else if (_jumpStart is not Vector3 start)
            {
                _jumpStart = Snap(ground.Point, ground.Normal);
            }
            else
            {
                Report(_editor.PlaceJump(start, Snap(ground.Point, ground.Normal)));
                _jumpStart = null;
            }

            return;
        }

        if (_placing is not null && _placing.EndsWith(DecalType, StringComparison.Ordinal))
        {
            // It goes on what was clicked, and nowhere else. The grid would only pull it off the spot that was picked.
            if (hit is RayHit wall && _workspace.Library.Load(_placing) is { State: TagState.Loaded } decal)
            {
                bool neverMoves = wall.IsStructure || _editor.World.Objects.Get(wall.Handle).Type == ObjectType.Scenery;
                Report(neverMoves ? _editor.PlaceDecal(decal, wall.Point, wall.Normal)
                    : "A decal goes on the level's walls and floors or on scenery. Anything else can move, and would leave it behind.");
            }

            return;
        }

        if (_placing is not null && _placing.EndsWith(FogType, StringComparison.Ordinal))
        {
            // Its top goes a little above the ground that was clicked, so that there is fog to see at once.
            if (hit is RayHit floor && _workspace.Library.Load(_placing) is { State: TagState.Loaded } fog)
            {
                Report(_editor.PlaceFogPlane(fog, Snap(floor.Point, floor.Normal) + new Vector3(0, FogHeight, 0)));
            }

            return;
        }

        if (_placing is null)
        {
            // The level's own walls and floors are not an object, so clicking one selects nothing.
            _editor.Selection = hit is not { IsStructure: false } picked ? null : _editor.FindPlaced(picked.Handle);
            return;
        }

        bool isStart = _placing == PlayerStart;
        TagSlot? what = isStart ? _editor.World.Level.Scenario.Player.Slot : _workspace.Library.Load(_placing);
        if (!isStart && what is not { State: TagState.Loaded })
        {
            _log.Add($"{_placing} could not be loaded, so it cannot be placed.", isError: true);
            return;
        }

        // Rest it on whatever was clicked, or on the ground, or failing that, put it in front of the camera.
        Vector3 half = (LevelEditor.FindAppearance(what)?.Size ?? new Vector3(0.7f, 1.9f, 0.7f)) / 2;
        Vector3 position;
        if (hit is RayHit surface)
        {
            position = Snap(surface.Point, surface.Normal) + surface.Normal * Vector3.Dot(Vector3.Abs(surface.Normal), half);
        }
        else if (direction.Y < -0.01f && -origin.Y / direction.Y is > 0 and < 500 and float distance)
        {
            position = Snap(origin + direction * distance, Vector3.UnitY) + new Vector3(0, half.Y, 0);
        }
        else
        {
            position = origin + direction * 5;
        }

        float yaw = Camera.Yaw * (180 / MathF.PI);
        Report(isStart ? _editor.PlaceStart(position, yaw)
            : what!.Tag is ActorVariantTag ? _editor.PlaceActor(what, _encounter, _squad, position, yaw)
            : _editor.Place(what, position));
    }

    /// <summary>Lines a point up with the grid, without lifting it off a level surface or pushing it through one.</summary>
    private Vector3 Snap(Vector3 point, Vector3 normal)
    {
        if (!_snap)
        {
            return point;
        }

        for (int axis = 0; axis < 3; axis++)
        {
            if (MathF.Abs(normal[axis]) < 0.5f)
            {
                point[axis] = MathF.Round(point[axis] / MoveSnap) * MoveSnap;
            }
        }

        return point;
    }

    // ---- Output window: the console ----

    private void DrawConsole()
    {
        ImGui.BeginChild("lines", new Vector2(0, -ImGui.GetFrameHeightWithSpacing()));
        foreach ((string text, bool isError) in _log.Lines)
        {
            if (isError)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Error);
            }

            ImGui.TextUnformatted(text);
            if (isError)
            {
                ImGui.PopStyleColor();
            }
        }

        if (_linesShown != _log.Total)
        {
            ImGui.SetScrollHereY(1);
            _linesShown = _log.Total;
        }

        ImGui.EndChild();
        ImGui.BeginDisabled(_editor is null);
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextWithHint(
            "##command", "Type a RingScript command, such as (object_count)", ref _command, 1024, ImGuiInputTextFlags.EnterReturnsTrue)
            && _command.Length > 0)
        {
            _log.Add($"> {_command}");
            ScriptEvaluation result = _editor!.World.Evaluate(_command);
            if (result.Error is not null)
            {
                _log.Add(result.Error, isError: true);
            }
            else if (result.Value.Type != ScriptType.Void)
            {
                _log.Add(TextScriptOutput.Format(result.Value, result.Text));
            }

            _command = "";
            ImGui.SetKeyboardFocusHere(-1);
        }

        ImGui.EndDisabled();
    }

    // ---- Properties palette: details ----

    private void DrawInspector()
    {
        if (_editor?.Selection is not PlacedObject placed || _editor.GetElement(placed) is null)
        {
            if (_editor is not null && _encounter >= 0)
            {
                DrawGroup();
            }
            else
            {
                ImGui.TextDisabled(_editor is null ? "" : "Click an object to see its details.");
            }

            return;
        }

        bool isTalk = placed.Block == LevelEditor.ConversationBlock;
        DrawSelectedName(placed);
        ImGui.SeparatorText(isTalk ? "Conversation" : "Starting place");
        string? open = _grid.DrawElement(_editor.Document, LevelEditor.FindPath(placed));
        if (open is not null)
        {
            _log.Add($"Use Lifeworker to edit {open}.");
        }

        ImGui.Spacing();
        if (ImGui.Button("Duplicate"))
        {
            Duplicate();
        }

        ImGui.SameLine();
        if (ImGui.Button("Delete"))
        {
            _editor.DeleteSelected();
            return;
        }

        if (isTalk)
        {
            DrawConversationButtons(placed);
            return;
        }

        ImGui.SameLine();
        if (ImGui.Button("Look at it"))
        {
            LookAtSelected();
        }

        if (placed.Block == LevelEditor.CameraBlock && placed.Index < ((ScenarioTag)_editor.Document.Slot.Tag).CameraPoints.Count)
        {
            CameraPoint point = ((ScenarioTag)_editor.Document.Slot.Tag).CameraPoints[placed.Index];
            ImGui.SameLine();
            if (ImGui.Button("Look through it"))
            {
                // The editor's own view has no roll, and always sees the same amount.
                Vector3 ahead = point.Position + Vector3.Transform(-Vector3.UnitZ, Angles.ToQuaternion(point.Rotation));
                Camera.Position = new(point.Position.X, point.Position.Y, point.Position.Z);
                Camera.LookAt(new(ahead.X, ahead.Y, ahead.Z));
            }

            ImGui.SameLine();
            if (ImGui.Button("Move it to this view"))
            {
                _editor.MoveSelected(
                    Camera.Position.ToNumerics(), Quaternion.CreateFromYawPitchRoll(Camera.Yaw, Camera.Pitch, 0), continues: false);
            }
        }

        ImGui.SeparatorText("Right now");
        if (LevelEditor.IsMarker(placed))
        {
            ImGui.TextDisabled("This only marks a place.");
            return;
        }

        DatumHandle handle = _editor.FindLive(placed);
        if (handle.IsNone)
        {
            ImGui.TextDisabled("It does not exist at the moment.");
            return;
        }

        Vector3 now = _editor.World.Objects.Get(handle).Position;
        ImGui.TextUnformatted($"At {now.X:F2}, {now.Y:F2}, {now.Z:F2} m");
        if (_editor.World.Objects.Get(handle).Type == ObjectType.Biped)
        {
            DrawWalking(handle);
        }
    }

    /// <summary>Says what is selected, and what kind of thing it is.</summary>
    private void DrawSelectedName(PlacedObject selected)
    {
        (_, string name, string tag) = _editor!.ListObjects().FirstOrDefault(item => item.Placed == selected);
        Theme.Title(name ?? "");
        ImGui.PushTextWrapPos();
        ImGui.TextDisabled(string.IsNullOrEmpty(tag) ? Root.Find(selected.Block)?.Name ?? "" : tag);
        ImGui.PopTextWrapPos();
    }

    /// <summary>Shows the settings of the encounter or squad whose folder is open.</summary>
    private void DrawGroup()
    {
        Encounter encounter = ((ScenarioTag)_editor!.Document.Slot.Tag).Encounters[_encounter];
        Theme.Title(_squad >= 0 ? LevelEditor.DescribeSquad(encounter.Squads[_squad], _squad)
            : encounter.Name.Length > 0 ? encounter.Name : $"encounter {_encounter + 1}");
        ImGui.SeparatorText(_squad < 0 ? "Encounter" : "Squad");
        if (ImGui.Button(_squad < 0 ? "Delete encounter" : "Delete squad"))
        {
            _editor!.DeleteGroup(_encounter, _squad);
            ShowFolder(Encounters, _squad < 0 ? -1 : _encounter);
            return;
        }

        string? open = _grid.DrawElement(_editor!.Document, LevelEditor.FindPath(new PlacedObject("", 0, 0, _encounter, _squad)));
        if (open is not null)
        {
            _log.Add($"Use Lifeworker to edit {open}.");
        }
    }

    private void DrawWalking(DatumHandle biped)
    {
        NavigationSystem navigation = _editor!.World.Navigation;
        WalkState state = navigation.Get(biped).State;
        ActorData actor = _editor.World.Actors.Get(biped);
        ImGui.TextUnformatted(actor.IsActive ? DescribeAction(actor.Action) : state switch
        {
            WalkState.Walking => "Walking somewhere",
            WalkState.Arrived => "Got where it was going",
            WalkState.GaveUp => "Could not get all the way there",
            _ => "Standing around",
        });
        if (actor.IsActive)
        {
            ImGui.TextUnformatted(actor.Alertness switch
            {
                Alertness.NonCombat => "Suspects nothing",
                Alertness.Guard => "On guard",
                _ => "In combat",
            });
        }

        ImGui.TextDisabled("Ctrl+click in the level to send it there.");
        if (state == WalkState.Walking && ImGui.Button("Stop"))
        {
            navigation.Stop(biped);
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

        if (ImGui.BeginPopupModal(NewLevelPopup, ImGuiWindowFlags.AlwaysAutoResize))
        {
            DrawNewLevel();
            ImGui.EndPopup();
        }

        if (ImGui.BeginPopupModal(UnsavedPopup, ImGuiWindowFlags.AlwaysAutoResize))
        {
            DrawUnsaved();
            ImGui.EndPopup();
        }

        if (ImGui.BeginPopupModal(RecordingPopup, ImGuiWindowFlags.AlwaysAutoResize))
        {
            DrawRecordingName();
            ImGui.EndPopup();
        }

        if (ImGui.BeginPopupModal(RecordPopup, ImGuiWindowFlags.AlwaysAutoResize))
        {
            DrawRecord();
            ImGui.EndPopup();
        }
    }

    /// <summary>
    /// Asks for script lines to run before a recording begins, as Halo's editor does,
    /// and then starts playing and recording at once. The lines are how a take is made
    /// alongside earlier ones: each recording in the level has a button that adds the
    /// lines to play it.
    /// </summary>
    private void DrawRecord()
    {
        ImGui.TextUnformatted($"You will play {_editor!.DescribeWhoIsPlayed()}, and be recorded from the first tick.");
        ImGui.TextDisabled("To record someone else, cancel, click them, and press F9 again.");
        ImGui.Spacing();
        ImGui.TextUnformatted("Run these first, one to a line:");
        ImGui.InputTextMultiline("##setup", ref _recordingSetup, 4096, new Vector2(Ui.Size(560), Ui.Size(120)));
        IReadOnlyList<Recording> recordings = ((ScenarioTag)_editor.Document.Slot.Tag).Recordings;
        if (recordings.Count > 0)
        {
            ImGui.TextDisabled("Record alongside:");
            for (int i = 0; i < recordings.Count; i++)
            {
                ImGui.SameLine();
                if (ImGui.SmallButton($"{recordings[i].Name}##alongside{i}"))
                {
                    _recordingSetup = (_recordingSetup.Length > 0 && !_recordingSetup.EndsWith('\n') ? _recordingSetup + "\n" : _recordingSetup)
                        + _editor.MakeAlongsideLines(i);
                }
            }
        }

        ImGui.Spacing();
        if (ImGui.Button("Record"))
        {
            ImGui.CloseCurrentPopup();
            SwitchPlaying();
            if (Player is not null)
            {
                StartRecording(_recordingSetup);
            }
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel"))
        {
            ImGui.CloseCurrentPopup();
        }

        ImGui.SameLine();
        if (ImGui.Button("Clear the lines"))
        {
            _recordingSetup = "";
        }
    }

    /// <summary>Makes the player whoever is in the middle of their view, without leaving the level.</summary>
    private void PossessSeen()
    {
        Vector3 direction = Vector3.Transform(-Vector3.UnitZ, Player!.Aim);
        string? problem = _editor!.PossessSeen(Player.FindEye(), direction, out string who);
        Report(problem);
        if (problem is null)
        {
            _log.Add($"Playing as {who}.");
        }
    }

    private void StartRecording(string setup)
    {
        string? problem = _editor!.StartRecording(setup);
        Report(problem);
        if (problem is null)
        {
            _log.Add("Recording. Press F9, Tab or Esc to stop.");
        }
    }

    /// <summary>Starts recording what the player does, or with one under way, stops it and asks what to call it.</summary>
    private void ToggleRecording()
    {
        if (_editor!.IsRecording)
        {
            SwitchPlaying();
            return;
        }

        StartRecording("");
    }

    /// <summary>Asks what to call a recording that has just ended, as Halo's editor does. The level waits meanwhile.</summary>
    private void DrawRecordingName()
    {
        if (ImGui.IsWindowAppearing())
        {
            ImGui.SetKeyboardFocusHere();
        }

        ImGui.TextUnformatted($"{_editor!.RecordedTicks} ticks, {_editor.RecordedTicks * Engine.Core.EngineInfo.SecondsPerTick:0.0} s.");
        bool enter = ImGui.InputTextWithHint("Name", "fly_in", ref _recordingName, 64, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.TextDisabled(_recordingError ?? "Scripts play it by this name: (recording_play_and_hover transport fly_in)");
        if (ImGui.Button("Keep") || enter)
        {
            _recordingError = _editor.StopRecording(_recordingName, out string summary);
            if (_recordingError is null || !_editor.IsRecording)
            {
                _log.Add(_recordingError ?? summary, isError: _recordingError is not null);
                (_recordingName, _recordingError) = ("", null);
                ImGui.CloseCurrentPopup();
            }
        }

        ImGui.SameLine();
        if (ImGui.Button("Throw away"))
        {
            _editor.DiscardRecording();
            (_recordingName, _recordingError) = ("", null);
            ImGui.CloseCurrentPopup();
        }
    }

    private void DrawNewLevel()
    {
        if (ImGui.IsWindowAppearing())
        {
            ImGui.SetKeyboardFocusHere();
        }

        bool enter = ImGui.InputTextWithHint("Name", "levels/arena", ref _newName, 256, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.TextDisabled(_newError ?? $"Creates {_newName}.scenario");
        if (ImGui.Button("Create") || enter)
        {
            TagDocument? document = _workspace.Create(_newName + ".scenario", out _newError);
            if (document is not null)
            {
                if (_editor is not null)
                {
                    CloseLevel();
                }

                Show(document);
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
        ImGui.TextUnformatted($"{_editor?.Document.Path} has changes that are not saved.");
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
        Action? next = _afterUnsaved;
        _afterUnsaved = null;
        if (save)
        {
            Save();
        }

        if (discard || (save && _editor?.IsDirty == false))
        {
            next?.Invoke();
        }
    }

    // ---- Actions ----

    private static string FindBlock(string type) =>
        LevelEditor.FindBlock(type) ?? throw new InvalidOperationException($"Nothing of type {type} can be placed.");

    /// <param name="what">A tag, one of the stand-ins for one, or null to stop placing things.</param>
    private void StartPlacing(string? what)
    {
        _placing = what;
        _jumpStart = null;
    }

    /// <summary>
    /// Marks where each kind of crate in the level can be vaulted, mounted and hoisted
    /// onto. The markers go on the crates' models, which are saved at once: they are
    /// not part of the level. The level picks them up as it does any tag that changes.
    /// </summary>
    private void GenerateCrateMarkers()
    {
        try
        {
            ImportResult result = Importer.GenerateCrateMarkers(_workspace.Library, Path.ChangeExtension(_editor!.Document.Path, null));
            foreach (string warning in result.Warnings)
            {
                _log.Add(warning);
            }

            _log.Add(result.Tags.Count == 0 ? "No crate's markers changed." : $"Put markers on {string.Join(", ", result.Tags)}, and saved them.");
            _editor.UseChangedTags();
            _log.Show(DebugOverlays.Paths, true);
        }
        catch (ImportException exception)
        {
            _log.Add(exception.Message, isError: true);
        }
    }

    private void GenerateJumps()
    {
        try
        {
            (int count, IReadOnlyList<string> warnings) = _editor!.GenerateJumps(_workspace);
            _log.Add($"Made {count} jumps, and generated pathfinding. Save the level to keep them.");
            foreach (string warning in warnings)
            {
                _log.Add(warning, isError: true);
            }

            _log.Show(DebugOverlays.Paths, true);
        }
        catch (ImportException exception)
        {
            _log.Add(exception.Message, isError: true);
        }
    }

    /// <summary>
    /// Bakes the light on the level's walls and floors, from the level as it is now, and writes it to disk
    /// at once. The level itself is not changed, so there is nothing to save afterwards.
    /// </summary>
    private void GenerateLighting(LightmapQuality quality)
    {
        try
        {
            ImportResult result = Importer.GenerateLighting(
                _workspace.Library, Path.ChangeExtension(_editor!.Document.Path, null), quality, out string summary);
            _log.Add((quality == LightmapQuality.Final ? "Baked the level's light. " : "Baked the level's light, at draft quality. ") + summary);
            foreach (string note in result.Warnings)
            {
                _log.Add(note);
            }
        }
        catch (ImportException exception)
        {
            _log.Add(exception.Message, isError: true);
        }
    }

    private void GeneratePathfinding()
    {
        try
        {
            IReadOnlyList<string> warnings = _editor!.GeneratePathfinding(_workspace);
            _log.Add("Generated pathfinding. Save the level to keep it.");
            foreach (string warning in warnings)
            {
                _log.Add(warning, isError: true);
            }

            _log.Show(DebugOverlays.Paths, true);
        }
        catch (ImportException exception)
        {
            _log.Add(exception.Message, isError: true);
        }
    }

    private void Show(TagDocument document)
    {
        StartPlacing(null);
        _isDragging = false;
        Camera.Position = new(6, 4, 9);
        Camera.LookAt(new(0, 1, 0));
        _editor = new LevelEditor(document, _log);
        _controls ??= ControlSettings.Open(ControlSettings.FindFile(), problem => _log.Add(problem));
        _log.Controls = _controls;
        _player = new PlayerView(_editor.Clock) { Controls = _controls };
        _log.World = _editor.World;
        _log.Add($"Opened {document.Path}. Press F5 to run it.");
    }

    private void CloseLevel()
    {
        _player?.Leave();
        foreach (TagDocument document in _editor!.Documents.ToList())
        {
            _workspace.Close(document);
        }

        _editor.World.Dispose();
        _editor = null;
    }

    /// <summary>Starts playing as a biped in the running level, or goes back to editing from where they were.</summary>
    private void SwitchPlaying()
    {
        if (Player is not null)
        {
            // Step back a little, to see who was being played.
            Vector3 forward = Vector3.Transform(-Vector3.UnitZ, Player.Aim);
            Camera.Position = Player.FindEye() - forward * 3 + new Vector3(0, 0.6f, 0);
            Camera.LookAt(Player.FindEye() + forward * 2);
            Player.Leave();
            if (_editor!.IsRecording)
            {
                // The take is over. The level waits where it ended while it is given a name.
                _editor.IsRunning = false;
                _popup = RecordingPopup;
            }

            return;
        }

        StartPlacing(null);
        string who = _editor!.DescribeWhoIsPlayed();
        string? problem = _editor.Possess(
            Camera.Position.ToNumerics(), Quaternion.CreateFromYawPitchRoll(Camera.Yaw, Camera.Pitch, 0));
        if (problem is null && _player!.Enter())
        {
            _editor.IsRunning = true;
            _log.Add($"Playing {who}.");
        }

        Report(problem);
    }

    /// <summary>Does something that would lose unsaved changes, asking about them first.</summary>
    /// <summary>
    /// Opens the level that follows the one being run, once it has been won, and any level a script asks for
    /// by name, as Game does. Here it is opened for editing, and anything unsaved is asked about first.
    /// </summary>
    private void FollowLevelEnding(float seconds)
    {
        // A level that is won while nobody is playing it is left open: only someone at the controls is moved on.
        string? asked = _log.TakeAskedLevel();
        if (_editor is null || (Player is null && asked is null))
        {
            return;
        }

        if (_ending.Step(_editor.World, _workspace.Library, seconds, message => _log.Add(message, isError: true), asked) is TagSlot next)
        {
            string path = next.Path;
            _log.Add($"Opening {path}.");
            AfterUnsaved(() => Open(path));
        }
    }

    private void AfterUnsaved(Action action)
    {
        if (_editor?.IsDirty == true)
        {
            _afterUnsaved = action;
            _popup = UnsavedPopup;
        }
        else
        {
            action();
        }
    }

    private void Save()
    {
        if (_editor is null)
        {
            return;
        }

        try
        {
            _editor.Save();
            _log.Add($"Saved {_editor.Document.Path}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log.Add($"{_editor.Document.Path} was not saved. {exception.Message}", isError: true);
        }
    }

    private void Step()
    {
        _editor!.IsRunning = false;
        _editor.Step();
    }

    private void Duplicate() => Report(_editor?.DuplicateSelected());

    /// <summary>Buttons to try a conversation in the running level, as a script would start and stop it.</summary>
    private void DrawConversationButtons(PlacedObject placed)
    {
        TagBlock<Conversation> talks = ((ScenarioTag)_editor!.Document.Slot.Tag).AiConversations;
        if (placed.Index >= talks.Count)
        {
            return;
        }

        string name = talks[placed.Index].Name;
        ImGui.SameLine();
        ImGui.BeginDisabled(name.Length == 0);
        if (ImGui.Button("Start it"))
        {
            RunForConversation($"(ai_conversation {name})", "It started.", "It could not start: see what each line needs.");
        }

        ImGui.SameLine();
        if (ImGui.Button("Stop it"))
        {
            RunForConversation($"(ai_conversation_stop {name})", "", "");
        }

        ImGui.EndDisabled();
        if (name.Length == 0)
        {
            ImGui.TextDisabled("Give it a name, and scripts can start it.");
        }
    }

    private void RunForConversation(string command, string yes, string no)
    {
        var result = _editor!.World.Evaluate(command);
        if (result.Error is not null)
        {
            _log.Add(result.Error, isError: true);
        }
        else if (result.Value.Type == ScriptType.Boolean)
        {
            _log.Add(result.Value.AsBoolean ? yes : no);
        }
    }

    private void LookAtSelected()
    {
        if (_editor?.GetSelected() is var (position, _, size))
        {
            Camera.Position = position - Camera.Forward.ToNumerics() * (size.Length() * 1.5f + 1);
        }
    }

    private void Report(string? problem)
    {
        if (problem is not null)
        {
            _log.Add(problem, isError: true);
        }
    }

    /// <summary>A folder in the Hierarchy view. It holds whatever is in the scenario blocks it names.</summary>
    private sealed class Folder
    {
        /// <param name="blocks">The scenario blocks this folder shows, such as <c>crates</c>.</param>
        public Folder(string name, params string[] blocks)
        {
            Name = name;
            Blocks = blocks;
            Inside = [];
        }

        public Folder(string name, params Folder[] inside)
        {
            Name = name;
            Blocks = [.. inside.SelectMany(folder => folder.Blocks)];
            Inside = inside;
        }

        public string Name { get; }

        /// <summary>Its own block, or those of every folder inside it.</summary>
        public string[] Blocks { get; }

        public Folder[] Inside { get; }

        /// <summary>The innermost folder for a block, or null.</summary>
        public Folder? Find(string block)
        {
            if (Inside.Length == 0)
            {
                return Blocks.Contains(block) ? this : null;
            }

            foreach (Folder inside in Inside)
            {
                if (inside.Find(block) is Folder found)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
