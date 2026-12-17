using System.Numerics;
using Engine.Core.Actors;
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

/// <summary>Builder's layout: what to place and what is placed on the left, the running level in the middle, details on the right.</summary>
public sealed class BuilderInterface
{
    private const string NewLevelPopup = "New level";
    private const string UnsavedPopup = "Unsaved changes";

    /// <summary>These stand in for a tag in the list of things to place.</summary>
    private const string PlayerStart = "player start";
    private const string Jump = "jump";

    private const float MoveSnap = 0.25f;
    private const float TurnSnap = 15;

    private static readonly Vector4 PanelColor = new(0.094f, 0.094f, 0.106f, 1);
    private static readonly Vector4 ErrorColor = new(1, 0.45f, 0.4f, 1);
    private static readonly Vector4 GoneColor = new(0.5f, 0.5f, 0.5f, 1);
    private static readonly Vector4 OutdatedColor = new(0.65f, 0.36f, 0.05f, 1);

    private readonly TagWorkspace _workspace;
    private readonly TagPropertyGrid _grid;
    private readonly ConsoleLog _log = new();

    private LevelEditor? _editor;
    private PlayerView? _player;
    private List<string> _paths = [];
    private double _pathsReadAt = double.MinValue;
    private string _placeFilter = "";
    private string? _placing;
    private Vector3? _jumpStart;

    private ImGuizmoOperation _tool = ImGuizmoOperation.Translate;
    private bool _useLocalAxes;
    private bool _snap = true;
    private bool _showNavmesh;
    private bool _showSenses;
    private bool _isFlying;
    private bool _isDragging;
    private bool _dragHasMoved;
    private Matrix4x4 _dragged;

    private string _command = "";
    private int _linesShown;
    private string? _popup;
    private string _newName = "";
    private string? _newError;

    /// <summary>What to do once unsaved changes are dealt with.</summary>
    private Action? _afterUnsaved;

    public BuilderInterface(TagLibrary library)
    {
        _workspace = new TagWorkspace(library);
        _grid = new TagPropertyGrid(_workspace);
    }

    /// <summary>The running level, for drawing, or null if none is open.</summary>
    public WorldClock? Clock => _editor?.Clock;

    /// <summary>Whoever is playing, or null while editing.</summary>
    public PlayerView? Player => _player is { IsActive: true } ? _player : null;

    public FlyCamera Camera { get; } = new();

    /// <summary>True if the walkable area should be drawn over the level.</summary>
    public bool ShowsNavmesh => _showNavmesh && Player is null;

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
        Player?.ReadControls(look);
        _editor?.Update(seconds, Player is null ? null : Player.TakeInput);
        ImGuizmo.BeginFrame();
        ImGuiViewportPtr viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos);
        ImGui.SetNextWindowSize(viewport.Size);
        const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoBackground
            | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.MenuBar;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 6));
        ImGui.Begin("Builder", Flags);
        HandleShortcuts();
        DrawMenu();

        ImGui.PushStyleColor(ImGuiCol.ChildBg, PanelColor);
        ImGui.BeginChild("toolbar", new Vector2(0, 40), ImGuiChildFlags.Borders);
        DrawToolbar();
        ImGui.EndChild();

        ImGui.BeginChild("left", new Vector2(290, 0), ImGuiChildFlags.Borders | ImGuiChildFlags.ResizeX);
        DrawLeft();
        ImGui.EndChild();
        ImGui.SameLine();

        // The right panel keeps its width, and the view takes whatever is left.
        const float RightWidth = 340;
        float middle = Math.Max(ImGui.GetContentRegionAvail().X - RightWidth - ImGui.GetStyle().ItemSpacing.X, 100);
        ImGui.BeginGroup();
        const float ConsoleHeight = 170;
        float viewHeight = Math.Max(ImGui.GetContentRegionAvail().Y - ConsoleHeight - ImGui.GetStyle().ItemSpacing.Y, 100);
        ImGui.PopStyleColor();
        ImGui.BeginChild("view", new Vector2(middle, viewHeight), ImGuiChildFlags.None, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        DrawView(seconds);
        ImGui.EndChild();
        ImGui.PushStyleColor(ImGuiCol.ChildBg, PanelColor);
        ImGui.BeginChild("console", new Vector2(middle, 0), ImGuiChildFlags.Borders);
        DrawConsole();
        ImGui.EndChild();
        ImGui.EndGroup();
        ImGui.SameLine();

        ImGui.BeginChild("right", Vector2.Zero, ImGuiChildFlags.Borders);
        DrawInspector();
        ImGui.EndChild();
        ImGui.PopStyleColor();

        DrawFrame(viewport.Size);
        DrawPopups();
        ImGui.End();
        ImGui.PopStyleVar();
    }

    /// <summary>Covers everything except the view, so the level does not show between the panels.</summary>
    private void DrawFrame(Vector2 size)
    {
        ImDrawListPtr background = ImGui.GetBackgroundDrawList();
        uint color = ImGui.GetColorU32(new Vector4(0.06f, 0.06f, 0.07f, 1));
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
            return;
        }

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
        if (!ImGui.BeginMenuBar())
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

        if (_editor is not null)
        {
            ImGui.TextDisabled($"   {_editor.Document.Path}{(_editor.IsDirty ? " (not saved)" : "")}   Tick {_editor.World.Tick}");
        }

        ImGui.EndMenuBar();
    }

    private void DrawToolbar()
    {
        if (_editor is null)
        {
            ImGui.TextDisabled("Open a level from the File menu.");
            return;
        }

        if (ImGui.Button(_editor.IsRunning ? "Pause (F5)" : "Run (F5)"))
        {
            _editor.IsRunning = !_editor.IsRunning;
        }

        ImGui.SameLine();
        if (ImGui.Button("Step (F6)"))
        {
            Step();
        }

        ImGui.SameLine();
        if (ImGui.Button("Reset (F7)"))
        {
            _editor.Reset();
        }

        ImGui.SameLine();
        ImGui.BeginDisabled(!_editor.IsDirty);
        if (ImGui.Button("Save"))
        {
            Save();
        }

        ImGui.EndDisabled();
        ImGui.SameLine(0, 24);
        if (ImGui.RadioButton("Move (W)", _tool == ImGuizmoOperation.Translate))
        {
            _tool = ImGuizmoOperation.Translate;
        }

        ImGui.SameLine();
        if (ImGui.RadioButton("Rotate (E)", _tool == ImGuizmoOperation.Rotate))
        {
            _tool = ImGuizmoOperation.Rotate;
        }

        ImGui.SameLine(0, 24);
        ImGui.Checkbox("Snap", ref _snap);
        ImGui.SameLine();
        ImGui.Checkbox("Object's own axes", ref _useLocalAxes);
        ImGui.SameLine(0, 24);
        if (ImGui.Button("Play (Tab)"))
        {
            SwitchPlaying();
        }

        ImGui.SameLine(0, 24);
        bool isOutdated = _editor.NeedsPathfinding;
        if (isOutdated)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, OutdatedColor);
        }

        if (ImGui.Button("Generate Pathfinding"))
        {
            GeneratePathfinding();
        }

        if (isOutdated)
        {
            ImGui.PopStyleColor();
            ImGui.SetItemTooltip(_editor.World.Navigation.Mesh is null
                ? "Nobody can walk anywhere on their own until this is done."
                : "The level has changed since this was last done.");
        }

        ImGui.SameLine();
        ImGui.Checkbox("Show walkable area", ref _showNavmesh);
        ImGui.SameLine();
        ImGui.Checkbox("Show senses", ref _showSenses);
    }

    // ---- Left: what to place, and what is placed ----

    private void DrawLeft()
    {
        if (ImGui.GetTime() - _pathsReadAt > 1)
        {
            // Tags can also be added outside the editor, so look again every second.
            _paths = _workspace.ListPaths();
            _pathsReadAt = ImGui.GetTime();
        }

        if (_editor is null)
        {
            return;
        }

        ImGui.SeparatorText("Place");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##filter", "Filter", ref _placeFilter, 256);
        ImGui.BeginChild("choices", new Vector2(0, 190));
        IEnumerable<string> tags = _paths.Where(path =>
            LevelEditor.PlaceableTypes.Any(type => path.EndsWith("." + type, StringComparison.Ordinal)));
        foreach (string choice in tags.Prepend(Jump).Prepend(PlayerStart)
            .Where(choice => choice.Contains(_placeFilter, StringComparison.OrdinalIgnoreCase)))
        {
            if (ImGui.Selectable(choice, choice == _placing))
            {
                StartPlacing(choice == _placing ? null : choice);
            }
        }

        ImGui.EndChild();
        ImGui.TextDisabled(_placing switch
        {
            null => "Pick something, then click in the level.",
            Jump => _jumpStart is null ? "Click where they jump from." : "Click where they land.",
            _ => "Click to place. Esc to stop.",
        });

        ImGui.SeparatorText("In the level");
        ImGui.BeginChild("objects");
        HashSet<PlacedObject> live = [];
        foreach (DatumHandle handle in _editor.World.Objects)
        {
            if (_editor.FindPlaced(handle) is PlacedObject placed)
            {
                live.Add(placed);
            }
        }

        foreach ((PlacedObject placed, string name) in _editor.ListObjects())
        {
            // Objects that a script has removed are still part of the level, so show them dimmed.
            bool isGone = !live.Contains(placed) && !LevelEditor.IsMarker(placed);
            ImGui.PushID(placed.GetHashCode());
            if (isGone)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, GoneColor);
            }

            if (ImGui.Selectable(name, placed == _editor.Selection, ImGuiSelectableFlags.AllowDoubleClick))
            {
                _editor.Selection = placed;
                if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
                {
                    LookAtSelected();
                }
            }

            if (isGone)
            {
                ImGui.PopStyleColor();
            }

            ImGui.PopID();
        }

        ImGui.EndChild();
    }

    // ---- Middle: the level ----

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
            ImGui.SetCursorPos(new Vector2(12, View.Size.Y - 30));
            ImGui.TextUnformatted("Tab or Esc: back to editing");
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
        DrawJumps(lines, view * projection);
        DrawWalks(lines, view * projection);
        DrawSenses(lines, view * projection);
        if (_editor.World.Objects.Count == 0)
        {
            ImGui.SetCursorPos(new Vector2(16, 16));
            ImGui.TextUnformatted("This level is empty. Pick something under Place, then click here to put it on the ground.");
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
            Camera.Update(ImGui.GetIO().MouseDelta, move, ImGui.GetIO().KeyShift, seconds);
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
                    lines.AddLine(ToScreen(corners[i]), ToScreen(corners[i | axis]), 0xFF30C0FF, 2);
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
                lines.AddLine(ToScreen(from), ToScreen(to), Color, 3);
                lines.AddCircleFilled(ToScreen(from), 7, Color);
                lines.AddText(ToScreen(from) + new Vector2(10, -9), Color, $"start {i + 1}");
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
            if (data.Type != ObjectType.Biped || (!_showNavmesh && _editor.FindPlaced(handle) != _editor.Selection))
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
                Vector3 to = walk.Corners[i].Position + lift;
                DrawLine(lines, camera, from, to, Color, 2);
                from = to;
            }

            DrawDot(lines, camera, walk.Goal + lift, Color);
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
            if (data.Type != ObjectType.Biped || !world.Actors.Get(handle).IsActive
                || (!_showSenses && _editor.FindPlaced(handle) != _editor.Selection))
            {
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
            DrawSight(lines, camera, feet, world.Bipeds.Get(handle).Yaw, tag, ActorSystem.FindVisionRange(variant, tag), color);

            string label = DescribeAction(actor.Action);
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

                // A solid line means it can see them. Otherwise, this is only where it thinks they are.
                DrawLine(lines, camera, position + new Vector3(0, half * 0.8f, 0), prop.Position, color, prop.IsVisible != 0 ? 3 : 1);
                DrawDot(lines, camera, prop.Position, color);
                if (prop.IsVisible == 0)
                {
                    DrawText(lines, camera, prop.Position, color, "?");
                }
            }

            DrawText(lines, camera, position + new Vector3(0, half + 0.25f, 0), color, label);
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
        _ => "Fighting",
    };

    private void DrawText(ImDrawListPtr lines, Matrix4x4 camera, Vector3 point, uint color, string text)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1), camera);
        if (clip.W > 0.05f)
        {
            lines.AddText(ToScreen(clip) + new Vector2(8, -8), color, text);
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

        lines.AddLine(ToScreen(a), ToScreen(b), color, width);
    }

    private void DrawDot(ImDrawListPtr lines, Matrix4x4 camera, Vector3 point, uint color)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1), camera);
        if (clip.W > 0.05f)
        {
            lines.AddCircleFilled(ToScreen(clip), 5, color);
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
        if (sendsSelected || _placing == Jump)
        {
            if (hit is not RayHit ground)
            {
                return;
            }

            if (sendsSelected)
            {
                Report(_editor.WalkSelected(ground.Point));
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

        if (_placing is null)
        {
            _editor.Selection = hit is null ? null : _editor.FindPlaced(hit.Value.Handle);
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

        Report(isStart
            ? _editor.PlaceStart(position, Camera.Yaw * (180 / MathF.PI))
            : _editor.Place(what!, position));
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

    // ---- Bottom: the console ----

    private void DrawConsole()
    {
        ImGui.BeginChild("lines", new Vector2(0, -ImGui.GetFrameHeightWithSpacing()));
        foreach ((string text, bool isError) in _log.Lines)
        {
            if (isError)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, ErrorColor);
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

    // ---- Right: details ----

    private void DrawInspector()
    {
        if (_editor?.Selection is not PlacedObject placed || _editor.GetElement(placed) is null)
        {
            ImGui.TextDisabled("Click an object to see its details.");
            return;
        }

        ImGui.SeparatorText("Starting place");
        string? open = _grid.DrawElement(_editor.Document, placed.Block, placed.Index);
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

        ImGui.SameLine();
        if (ImGui.Button("Look at it"))
        {
            LookAtSelected();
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

    /// <param name="what">A tag, one of the stand-ins for one, or null to stop placing things.</param>
    private void StartPlacing(string? what)
    {
        _placing = what;
        _jumpStart = null;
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

            _showNavmesh = true;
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
        _player = new PlayerView(_editor.Clock);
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
            return;
        }

        StartPlacing(null);
        string? problem = _editor!.Possess(
            Camera.Position.ToNumerics(), Quaternion.CreateFromYawPitchRoll(Camera.Yaw, Camera.Pitch, 0));
        if (problem is null && _player!.Enter())
        {
            _editor.IsRunning = true;
        }

        Report(problem);
    }

    /// <summary>Does something that would lose unsaved changes, asking about them first.</summary>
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
}
