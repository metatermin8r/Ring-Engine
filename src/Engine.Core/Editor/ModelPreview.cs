using System.Numerics;
using Engine.Core.Rendering;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;
using Hexa.NET.ImGuizmo;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Editor;

/// <summary>
/// A 3D view of a model, an animation graph or a biped beside its fields: the
/// character in any clip, held on any frame, with a weapon in its hand. Markers can
/// be dragged, and whatever changes a tag is seen here at once, saved or not.
/// </summary>
/// <remarks>
/// Nothing here runs a level. It asks the same <see cref="Poser"/> the game does where
/// the bones are, so what it shows is what the game shows. Tags are only changed
/// through their documents, as any editor must (Law 1).
/// </remarks>
public sealed class ModelPreview(TagWorkspace workspace) : IDisposable
{
    private const uint BoneColor = 0xFFFFD080;
    private const uint LabelColor = 0xFFE0E0E0;
    private const uint ChosenColor = 0xFF40E0FF;
    private const uint LeftFootColor = 0xFFFFC070;
    private const uint RightFootColor = 0xFF70C0FF;
    private const int GridCells = 8;

    /// <summary>How long a machine takes to open in the view, which is not how long its tag says.</summary>
    private const float SecondsToOpen = 1.5f;

    private static readonly Microsoft.Xna.Framework.Color Backdrop = new(44, 46, 52);
    private static readonly uint[] AxisColors = [0xFF5050F0, 0xFF50D050, 0xFFF09050];

    private readonly Dictionary<string, ViewState> _states = [];
    private readonly Poser _poser = new();
    private readonly Poser _heldPoser = new();
    private readonly Matrix4x4[] _bones = new Matrix4x4[ModelTag.MaxNodes];
    private readonly Matrix4x4[] _heldBones = new Matrix4x4[ModelTag.MaxNodes];
    private readonly Matrix4x4[] _stowedBones = new Matrix4x4[ModelTag.MaxNodes];
    private readonly VertexPositionColor[] _grid = new VertexPositionColor[(GridCells * 2 + 1) * 4 + 2];

    private Matrix4x4? _heldPlace;
    private Matrix4x4? _stowedPlace;
    private Matrix4x4 _camera;
    private BasicEffect? _lines;

    private TagDocument? _shown;
    private ViewState? _shownState;

    private bool _showGrid = true;
    private bool _showBones;
    private bool _showMarkers = true;

    /// <summary>True to have limbs reach the weapon in hand, as in the game. False to see the clip as it was made.</summary>
    private bool _reaches = true;
    private bool _useOwnAxes = true;
    private ImGuizmoOperation _tool = ImGuizmoOperation.Translate;
    private Matrix4x4 _dragged;
    private bool _isDragging;
    private bool _dragHasMoved;

    private List<string> _files = [];
    private double _filesReadAt = double.MinValue;

    private string? _blender;
    private bool _hasLookedForBlender;

    private enum Drag
    {
        None,
        Turn,
        Slide,
    }

    /// <summary>Things to tell the user, such as that Blender was started. Whoever owns the view shows them and clears the list.</summary>
    public List<EditorMessage> Messages { get; } = [];

    /// <summary>Where on the window the 3D is drawn this frame, or null if no preview is showing.</summary>
    public (Vector2 Position, Vector2 Size)? View { get; private set; }

    /// <summary>Call at the start of every frame, before any <see cref="Draw"/>.</summary>
    public void StartFrame()
    {
        View = null;
        _shown = null;
        _shownState = null;
    }

    /// <summary>Draws the controls and lays out the view. Call inside the panel it should fill.</summary>
    public void Draw(TagDocument document)
    {
        if (!_states.TryGetValue(document.Path, out ViewState? state))
        {
            state = new ViewState();
            (state.Holder, state.Weapon) = PreviewScene.FindHolder(workspace.Library, document.Slot);
            _states.Add(document.Path, state);
        }

        ImGui.PushID(document.Path);
        PreviewScene scene = PreviewScene.Make(workspace.Library, document.Slot, state.Holder, state.Weapon, state.Stowed);
        Advance(scene, state, ImGui.GetIO().DeltaTime);
        if (scene.IsDevice)
        {
            DrawDevice(scene, state);
        }
        else
        {
            DrawPickers(document.Slot.Tag, state);
            DrawClips(document, scene, state);
        }

        DrawOptions(document.Slot.Tag, scene, state);
        DrawView(document, scene, state);
        ImGui.PopID();
    }

    /// <summary>Draws the 3D for whatever <see cref="Draw"/> laid out this frame. Call once the interface has been laid out.</summary>
    public void DrawScene(GraphicsDevice device, LevelRenderer renderer)
    {
        if (_shown is null || _shownState is null || View is not var (position, size))
        {
            return;
        }

        Viewport whole = device.Viewport;
        var area = Microsoft.Xna.Framework.Rectangle.Intersect(
            new Microsoft.Xna.Framework.Rectangle((int)position.X, (int)position.Y, (int)size.X, (int)size.Y), whole.Bounds);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        // Worked out again, because dragging a handle may have changed the tag since the interface was laid out.
        PreviewScene scene = PreviewScene.Make(workspace.Library, _shown.Slot, _shownState.Holder, _shownState.Weapon, _shownState.Stowed);
        if (scene.Model is not ModelTag model)
        {
            return;
        }

        Solve(scene, _shownState);
        device.Viewport = new Viewport(area);
        device.Clear(Backdrop);
        (Matrix4x4 view, Matrix4x4 projection) = FindCamera(scene, _shownState, size.X / size.Y);
        if (_showGrid && !IsThroughEye(scene, _shownState))
        {
            DrawGrid(device, view, projection, _shownState.CellSize);
        }

        renderer.Begin(view, projection);
        renderer.DrawModel(model, _bones, Microsoft.Xna.Framework.Matrix.Identity);
        if (scene.Held is ModelTag held && _heldPlace is Matrix4x4 place)
        {
            renderer.DrawModel(held, _heldBones, place);
        }

        if (scene.Stowed is ModelTag stowed && _stowedPlace is Matrix4x4 onBody)
        {
            renderer.DrawModel(stowed, _stowedBones, onBody);
        }

        renderer.End();
        device.Viewport = whole;
    }

    public void Dispose() => _lines?.Dispose();

    // ---- What is playing ----

    /// <summary>Moves the clips on, and picks one to start with.</summary>
    private static void Advance(PreviewScene scene, ViewState state, float seconds)
    {
        if (scene.IsDevice)
        {
            // A machine has nothing to play, so it is opened and shut again, over and over.
            if (state.IsPlaying)
            {
                state.Position += seconds * state.Speed * (state.IsClosing ? -1 : 1) / SecondsToOpen;
                state.IsClosing = state.Position >= 1 || (state.IsClosing && state.Position > 0);
                state.Position = Math.Clamp(state.Position, 0, 1);
            }

            return;
        }

        AnimationGraphTag? graph = scene.Graph;
        if (!ReferenceEquals(state.ClipsFor, graph))
        {
            // The graph was edited, imported again, or another character was picked. Importing
            // can put the clips in another order, so the ones showing are found again by name.
            state.Clip = FindAgain(state.ClipsFor, graph, state.Clip);
            state.Overlay = FindAgain(state.ClipsFor, graph, state.Overlay);
            state.ClipsFor = graph;
            state.Clips = scene.ListClips();
            int count = graph?.Animations.Count ?? 0;
            if ((uint)state.Clip >= (uint)count)
            {
                state.Clip = scene.IdleClip;
                state.Seconds = 0;
            }

            if (state.Overlay >= count)
            {
                state.Overlay = -1;
            }
        }

        if (graph is null || !state.IsPlaying)
        {
            return;
        }

        if ((uint)state.Clip < (uint)graph.Animations.Count)
        {
            state.Seconds = Wrap(state.Seconds + seconds * state.Speed, graph.GetDuration(state.Clip));
        }

        if ((uint)state.Overlay < (uint)graph.Animations.Count)
        {
            state.OverlaySeconds = Wrap(state.OverlaySeconds + seconds * state.Speed, graph.GetDuration(state.Overlay));
        }

        static float Wrap(float at, float length) => length <= 0 ? 0 : at % length;
    }

    /// <summary>Works out where every bone is, and where anything held or stowed goes.</summary>
    /// <summary>Which clip of a graph has the name that a clip of the graph before it had. The same number if there is none.</summary>
    private static int FindAgain(AnimationGraphTag? before, AnimationGraphTag? after, int clip)
    {
        if (before is null || after is null || (uint)clip >= (uint)before.Animations.Count)
        {
            return clip;
        }

        string name = before.Animations[clip].Name;
        for (int i = 0; i < after.Animations.Count; i++)
        {
            if (after.Animations[i].Name == name)
            {
                return i;
            }
        }

        return clip;
    }

    private void Solve(PreviewScene scene, ViewState state)
    {
        (_heldPlace, _stowedPlace) = (null, null);
        if (scene.Model is not ModelTag model)
        {
            return;
        }

        // A model with no bones has nothing to work out, and no data about bones to read.
        if (model.HasSkeleton)
        {
            Playing playing = scene.IsDevice
                ? scene.GetDevicePlaying(state.Position)
                : scene.GetPlaying(state.Clip, state.Seconds, state.Overlay, state.OverlaySeconds, state.Aim * MathF.PI / 180);
            _poser.FindBones(model, playing, _bones);
        }

        if (scene.Held is ModelTag held)
        {
            _heldPlace = _poser.FindHeld(model, scene.Hand, held, scene.Grip);
            if (_reaches && _heldPlace is Matrix4x4 place && model.HasSkeleton && held.FindDataProblem() is null)
            {
                _poser.ReachFor(model, scene.IkPoints, held, place, _bones);
            }

            if (held.HasSkeleton)
            {
                _heldPoser.FindBones(held, default, _heldBones);
            }
        }

        if (scene.Stowed is ModelTag stowed)
        {
            _stowedPlace = _poser.FindHeld(model, scene.StowAt, stowed, ModelTag.StowMarker);
            if (stowed.HasSkeleton)
            {
                _heldPoser.FindBones(stowed, default, _stowedBones);
            }
        }
    }

    // ---- Controls ----

    private void DrawPickers(Tag tag, ViewState state)
    {
        // A weapon is shown in somebody's hands, so only who holds it is asked.
        bool isRigid = tag is ModelTag { HasSkeleton: false } or WeaponTag;
        float width = ImGui.GetContentRegionAvail().X;
        if (tag is not BipedTag)
        {
            string? holder = state.Holder;
            if (DrawPicker(isRigid ? "Carried by" : "Shown with", ".biped", ref holder, "(nobody)", canBeNone: false, width))
            {
                state.Holder = holder;
            }
        }

        if (isRigid)
        {
            return;
        }

        // The two weapons side by side, to leave more room for the view.
        width = (width - ImGui.GetStyle().ItemSpacing.X) / 2;
        string? weapon = state.Weapon;
        if (DrawPicker("In hand", ".weapon", ref weapon, "(its own weapon)", canBeNone: true, width))
        {
            state.Weapon = weapon;
        }

        ImGui.SameLine();
        string? stowed = state.Stowed;
        if (DrawPicker("Stowed", ".weapon", ref stowed, "(its second weapon)", canBeNone: true, width))
        {
            state.Stowed = stowed;
        }
    }

    /// <summary>A list of every tag of one kind. Returns true if another was picked.</summary>
    /// <param name="path">The tag picked, or null for whatever <paramref name="whenNull"/> says.</param>
    /// <param name="width">How much room it has, with its label.</param>
    private bool DrawPicker(string label, string ending, ref string? path, string whenNull, bool canBeNone, float width)
    {
        // Only the name is shown, because the folders rarely fit. The list has the whole path.
        bool changed = false;
        string shown = path is null ? whenNull : path.Length == 0 ? "(nothing)" : path[(path.LastIndexOf('/') + 1)..];
        ImGui.SetNextItemWidth(width - ImGui.CalcTextSize(label).X - ImGui.GetStyle().ItemInnerSpacing.X);
        if (!ImGui.BeginCombo(label, shown))
        {
            return false;
        }

        if (ImGui.GetTime() - _filesReadAt > 1)
        {
            _files = workspace.ListPaths();
            _filesReadAt = ImGui.GetTime();
        }

        if (ImGui.Selectable(whenNull, path is null))
        {
            (path, changed) = (null, true);
        }

        if (canBeNone && ImGui.Selectable("(nothing)", path == PreviewScene.NoWeapon))
        {
            (path, changed) = (PreviewScene.NoWeapon, true);
        }

        foreach (string file in _files)
        {
            if (file.EndsWith(ending, StringComparison.Ordinal) && ImGui.Selectable(file, file == path))
            {
                (path, changed) = (file, true);
            }
        }

        ImGui.EndCombo();
        return changed;
    }

    /// <summary>A machine's one control: how open it is.</summary>
    private static void DrawDevice(PreviewScene scene, ViewState state)
    {
        if (scene.GetDevicePlaying(0).Graph is null)
        {
            ImGui.TextDisabled("Its clips have none named device position, so it does not move.");
            return;
        }

        if (ImGui.Button(state.IsPlaying ? "Pause" : "Play", Ui.Size(64, 0)))
        {
            state.IsPlaying = !state.IsPlaying;
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(-Ui.Size(110));
        float position = state.Position;
        if (ImGui.SliderFloat("Position", ref position, 0, 1, "%.2f"))
        {
            (state.Position, state.IsPlaying) = (position, false);
        }
    }

    private static void DrawClips(TagDocument document, PreviewScene scene, ViewState state)
    {
        if (scene.Graph is not AnimationGraphTag graph || scene.Model is not { HasSkeleton: true })
        {
            return;
        }

        if (ImGui.Button(state.IsPlaying ? "Pause" : "Play", Ui.Size(64, 0)))
        {
            state.IsPlaying = !state.IsPlaying;
        }

        ImGui.SameLine();
        int clip = state.Clip;
        float speedWidth = Ui.Size(80) + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize("Speed").X;
        if (DrawClipPicker("Clip", state, ref clip, whenNone: null, speedWidth + ImGui.GetStyle().ItemSpacing.X))
        {
            (state.Clip, state.Seconds) = (clip, 0);
        }

        Ui.SameLineIfRoom(speedWidth);
        ImGui.SetNextItemWidth(Ui.Size(80));
        float speed = state.Speed;
        if (ImGui.SliderFloat("Speed", ref speed, 0.1f, 1, "%.1fx"))
        {
            state.Speed = speed;
        }

        if ((uint)state.Clip < (uint)graph.Animations.Count)
        {
            float seconds = state.Seconds;
            if (DrawBar("clip", graph, state.Clip, ref seconds, showsFeet: true))
            {
                (state.Seconds, state.IsPlaying) = (seconds, false);
            }

            // Only the open tag can be changed, because that is the tag these changes go to.
            if (ReferenceEquals(document.Slot.Tag, graph))
            {
                DrawFeet(document, graph, state);
            }
        }

        // A dummy the width of the Play button keeps the two lists lined up.
        ImGui.Dummy(Ui.Size(64, 0));
        ImGui.SameLine();
        int overlay = state.Overlay;
        if (DrawClipPicker("Laid over it", state, ref overlay, whenNone: "(nothing)"))
        {
            (state.Overlay, state.OverlaySeconds) = (overlay, 0);
        }

        if (scene.AimClip >= 0)
        {
            DrawAim(state);
        }

        if ((uint)state.Overlay < (uint)graph.Animations.Count)
        {
            float seconds = state.OverlaySeconds;
            if (DrawBar("overlay", graph, state.Overlay, ref seconds))
            {
                (state.OverlaySeconds, state.IsPlaying) = (seconds, false);
            }
        }

    }

    /// <summary>The slider for how far up or down the character aims. It goes at the end of a row.</summary>
    private static void DrawAim(ViewState state)
    {
        Ui.SameLineIfRoom(Ui.Size(100));
        ImGui.SetNextItemWidth(Math.Max(ImGui.GetContentRegionAvail().X - Ui.Size(40), Ui.Size(60)));
        float aim = state.Aim;
        if (ImGui.SliderFloat("Aim", ref aim, -90, 90, "%.0f°"))
        {
            state.Aim = aim;
        }
    }

    /// <summary>A list of the clips. Returns true if another was picked.</summary>
    /// <param name="whenNone">What to call having no clip, or null if there must be one.</param>
    /// <param name="spare">How much room to leave after it, if that does not make it too small to read.</param>
    private static bool DrawClipPicker(string label, ViewState state, ref int clip, string? whenNone, float spare = 0)
    {
        int now = clip;
        string shown = state.Clips.Find(entry => entry.Animation == now)?.Name ?? whenNone ?? "(none)";
        float room = ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemInnerSpacing.X - ImGui.CalcTextSize(label).X;
        ImGui.SetNextItemWidth(MathF.Min(Ui.Size(250), MathF.Max(room - spare, MathF.Min(Ui.Size(110), room))));
        if (!ImGui.BeginCombo(label, shown))
        {
            return false;
        }

        bool changed = false;
        if (whenNone is not null && ImGui.Selectable(whenNone, clip < 0))
        {
            (clip, changed) = (-1, true);
        }

        for (int i = 0; i < state.Clips.Count; i++)
        {
            ImGui.PushID(i);
            if (ImGui.Selectable(state.Clips[i].Name, state.Clips[i].Animation == now))
            {
                (clip, changed) = (state.Clips[i].Animation, true);
            }

            ImGui.PopID();
        }

        ImGui.EndCombo();
        return changed;
    }

    /// <summary>
    /// Buttons that mark the frame being shown as the one a foot comes down on, which is
    /// where a step is heard. As in Halo, these are set by hand on each clip.
    /// </summary>
    private static void DrawFeet(TagDocument document, AnimationGraphTag graph, ViewState state)
    {
        AnimationClip clip = graph.Animations[state.Clip];
        int last = clip.FrameCount - 1;
        int frame = last <= 0 ? 0 : (int)MathF.Round(state.Seconds * clip.FramesPerSecond) % last;
        (int left, int right) = (clip.LeftFootFrameIndex, clip.RightFootFrameIndex);
        ImGui.BeginDisabled(last <= 0);
        if (ImGui.Button("Left foot lands here"))
        {
            left = frame;
        }

        Ui.SameLineIfRoom(Ui.FindButtonWidth("Right foot lands here"));
        if (ImGui.Button("Right foot lands here"))
        {
            right = frame;
        }

        ImGui.EndDisabled();
        Ui.SameLineIfRoom(Ui.FindButtonWidth("Neither"));
        ImGui.BeginDisabled(left < 0 && right < 0);
        if (ImGui.Button("Neither"))
        {
            (left, right) = (-1, -1);
        }

        ImGui.EndDisabled();
        if ((left, right) != (clip.LeftFootFrameIndex, clip.RightFootFrameIndex))
        {
            document.Edit(PreviewScene.SetFootFrames(document.Slot.Definition, graph, state.Clip, left, right));
        }
    }

    /// <summary>A bar to drag through a clip's frames, with a step back and forward. Returns true if it was moved.</summary>
    /// <param name="showsFeet">True to mark the frames on which a foot comes down.</param>
    private static bool DrawBar(string id, AnimationGraphTag graph, int clip, ref float seconds, bool showsFeet = false)
    {
        AnimationClip playing = graph.Animations[clip];
        int last = playing.FrameCount - 1;
        float frame = seconds * playing.FramesPerSecond;
        bool changed = false;
        ImGui.PushID(id);
        ImGui.BeginDisabled(last == 0);
        if (ImGui.Button("<"))
        {
            (frame, changed) = (MathF.Ceiling(frame - 0.001f) - 1, true);
        }

        ImGui.SameLine();
        if (ImGui.Button(">"))
        {
            (frame, changed) = (MathF.Floor(frame + 0.001f) + 1, true);
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(-Ui.Size(110));
        changed |= ImGui.SliderFloat("##bar", ref frame, 0, Math.Max(last, 1), $"frame %.1f of {last}");
        if (showsFeet && last > 0)
        {
            DrawFootMark(playing.LeftFootFrameIndex, last, "L", LeftFootColor);
            DrawFootMark(playing.RightFootFrameIndex, last, "R", RightFootColor);
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.TextDisabled($"{seconds:0.00} s");
        ImGui.PopID();
        if (changed && last > 0)
        {
            // Stepping past either end goes round. Just short of the end, so that a clip laid over is still showing there.
            frame = frame < 0 ? last - 1 : frame > last ? 1 : frame;
            seconds = Math.Min(frame / playing.FramesPerSecond, graph.GetDuration(clip) - 0.0001f);
        }

        return changed && last > 0;
    }

    /// <summary>Marks a frame on the bar that was just drawn, with a letter for which foot.</summary>
    private static void DrawFootMark(int frame, int last, string letter, uint color)
    {
        if (frame < 0 || frame >= last)
        {
            return;
        }

        // The bar's handle stops half its own width short of each end.
        Vector2 start = ImGui.GetItemRectMin();
        Vector2 end = ImGui.GetItemRectMax();
        float handle = ImGui.GetStyle().GrabMinSize;
        float x = start.X + handle / 2 + (end.X - start.X - handle) * frame / last;
        ImDrawListPtr lines = ImGui.GetWindowDrawList();
        lines.AddLine(new Vector2(x, start.Y), new Vector2(x, end.Y), color, Ui.Size(2));
        lines.AddText(new Vector2(x + Ui.Size(3), start.Y), color, letter);
    }

    private void DrawOptions(Tag tag, PreviewScene scene, ViewState state)
    {
        ImGui.Checkbox("Grid", ref _showGrid);
        Ui.SameLineIfRoom(Ui.FindCheckboxWidth("Bones"));
        ImGui.Checkbox("Bones", ref _showBones);
        Ui.SameLineIfRoom(Ui.FindCheckboxWidth("Markers"));
        ImGui.Checkbox("Markers", ref _showMarkers);
        if (scene.IkPoints.Count > 0)
        {
            // Off shows the clip bare, with the limbs wherever it left them.
            Ui.SameLineIfRoom(Ui.FindCheckboxWidth("Reach"));
            ImGui.Checkbox("Reach", ref _reaches);
        }

        Ui.SameLineIfRoom(Ui.FindButtonWidth("Frame it"));
        if (ImGui.Button("Frame it"))
        {
            state.IsFramed = false;
        }

        Ui.SameLineIfRoom(Ui.FindButtonWidth("Open in Blender"));
        DrawOpenInBlender(scene, state);
        if (scene.IsFirstPerson)
        {
            Ui.SameLineIfRoom(Ui.FindCheckboxWidth("Through the eye"));
            bool throughEye = state.IsThroughEye;
            if (ImGui.Checkbox("Through the eye", ref throughEye))
            {
                state.IsThroughEye = throughEye;
            }
        }

        if (FindOwn(tag, scene) is not ModelTag own || own.Markers.Count == 0)
        {
            return;
        }

        // Only the open tag's own markers can be moved, because that is the tag these changes go to.
        ImGui.SetNextItemWidth(Ui.Size(170));
        if (ImGui.BeginCombo("Move marker", own.FindMarker(state.Marker) >= 0 ? state.Marker : "(none)"))
        {
            if (ImGui.Selectable("(none)", own.FindMarker(state.Marker) < 0))
            {
                state.Marker = "";
            }

            for (int i = 0; i < own.Markers.Count; i++)
            {
                ImGui.PushID(i);
                if (ImGui.Selectable(own.Markers[i].Name, own.Markers[i].Name == state.Marker))
                {
                    state.Marker = own.Markers[i].Name;
                }

                ImGui.PopID();
            }

            ImGui.EndCombo();
        }

        Ui.SameLineIfRoom(Ui.FindCheckboxWidth("Move"));
        if (ImGui.RadioButton("Move", _tool == ImGuizmoOperation.Translate))
        {
            _tool = ImGuizmoOperation.Translate;
        }

        Ui.SameLineIfRoom(Ui.FindCheckboxWidth("Turn"));
        if (ImGui.RadioButton("Turn", _tool == ImGuizmoOperation.Rotate))
        {
            _tool = ImGuizmoOperation.Rotate;
        }

        Ui.SameLineIfRoom(Ui.FindCheckboxWidth("Its own axes"));
        ImGui.Checkbox("Its own axes", ref _useOwnAxes);
    }

    /// <summary>
    /// The button that opens the character in Blender as it is shown here: this clip, this
    /// frame, with its weapons where the engine draws them. Saving there sends it back.
    /// </summary>
    private void DrawOpenInBlender(PreviewScene scene, ViewState state)
    {
        if (!_hasLookedForBlender)
        {
            (_blender, _hasLookedForBlender) = (BlenderJob.FindBlender(), true);
        }

        string? script = BlenderJob.FindScript(workspace.Library);
        string? missing = _blender is null ? $"Blender was not found. Install it, or set {BlenderJob.BlenderVariable} to its program and start again."
            : script is null ? "scripts/open-in-blender.py is missing."
            : scene.Model is not { Source.Length: > 0 } ? "This model was not imported from a file."
            : null;
        ImGui.BeginDisabled(missing is not null);
        bool pressed = ImGui.Button("Open in Blender");
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip(missing ?? "Opens this character in Blender on this clip and frame, holding its weapons.\nSaving there brings your changes back here.");
        }

        if (!pressed)
        {
            return;
        }

        if (BlenderJob.Make(workspace.Library, scene, state.Clip, state.Seconds, out string? problem) is not BlenderJob job)
        {
            Messages.Add(new EditorMessage($"Blender was not started. {problem}", IsError: true));
            return;
        }

        if (job.Start(_blender!, script!) is string failure)
        {
            Messages.Add(new EditorMessage(failure, IsError: true));
            return;
        }

        string name = Path.GetFileName(job.WorkingFile);
        Messages.Add(new EditorMessage(job.MakesWorkingFile
            ? $"Starting Blender, which will make {name} beside the source file. Save there to bring your changes back."
            : $"Starting Blender on {name}. Save there to bring your changes back."));
        if (job.Note is not null)
        {
            Messages.Add(new EditorMessage(job.Note, IsError: true));
        }
    }

    /// <summary>The open tag, if it is a model that is in the view and so can have its markers moved there.</summary>
    private static ModelTag? FindOwn(Tag tag, PreviewScene scene) =>
        tag is ModelTag own && (ReferenceEquals(own, scene.Model) || ReferenceEquals(own, scene.Held) || ReferenceEquals(own, scene.Stowed))
            ? own : null;

    /// <summary>
    /// A weapon's model that is open is shown twice: in the hand and stowed. This says which
    /// of the two a marker's handles go on, where that one is, and which marker of the
    /// carrier's the marker is pinned to, if it is the one that is.
    /// </summary>
    /// <param name="own">The open tag, which is not the character's own model.</param>
    private (Matrix4x4 Place, string? PinnedTo)? FindCopy(ModelTag own, PreviewScene scene, string marker)
    {
        bool isHeld = ReferenceEquals(own, scene.Held) && _heldPlace is not null;
        if (ReferenceEquals(own, scene.Stowed) && _stowedPlace is Matrix4x4 stowed && (marker == ModelTag.StowMarker || !isHeld))
        {
            return (stowed, marker == ModelTag.StowMarker ? scene.StowAt : null);
        }

        return isHeld ? (_heldPlace!.Value, marker == scene.Grip ? scene.Hand : null) : null;
    }

    // ---- The view ----

    private void DrawView(TagDocument document, PreviewScene scene, ViewState state)
    {
        Vector2 position = ImGui.GetCursorScreenPos();
        Vector2 size = ImGui.GetContentRegionAvail();
        if (size.X < 16 || size.Y < 16)
        {
            return;
        }

        ImGui.Dummy(size);
        if (scene.Model is not ModelTag model)
        {
            ImGui.SetCursorScreenPos(position + Ui.Size(12, 12));
            ImGui.PushTextWrapPos(position.X + size.X - Ui.Size(12));
            ImGui.TextDisabled(scene.Problem ?? "There is nothing to show.");
            ImGui.PopTextWrapPos();
            return;
        }

        if (!state.IsFramed)
        {
            Frame(model, state);
        }

        (View, _shown, _shownState) = ((position, size), document, state);
        Solve(scene, state);
        (Matrix4x4 view, Matrix4x4 projection) = FindCamera(scene, state, size.X / size.Y);
        _camera = view * projection;

        ImDrawListPtr lines = ImGui.GetWindowDrawList();
        lines.PushClipRect(position, position + size, true);
        if (_showBones)
        {
            DrawBones(lines, model);
        }

        ModelTag? own = FindOwn(document.Slot.Tag, scene);
        if (_showMarkers)
        {
            DrawMarkers(lines, model, Matrix4x4.Identity, isPosed: true, ReferenceEquals(own, model) ? state.Marker : "", state);
            // What is carried shows only the marker it is carried by, unless it is the open tag.
            // An open weapon is shown twice, and has its other markers named in the hand.
            if (scene.Held is ModelTag held && _heldPlace is Matrix4x4 place)
            {
                bool isOwn = ReferenceEquals(own, held);
                DrawMarkers(lines, held, place, isPosed: false, isOwn ? state.Marker : "", state, isOwn ? null : scene.Grip);
            }

            if (scene.Stowed is ModelTag stowed && _stowedPlace is Matrix4x4 onBody)
            {
                bool isOnlyHere = ReferenceEquals(own, stowed) && _heldPlace is null;
                DrawMarkers(
                    lines, stowed, onBody, isPosed: false, ReferenceEquals(own, stowed) ? state.Marker : "", state, isOnlyHere ? null : ModelTag.StowMarker);
            }
        }

        bool isOverHandles = own is not null && DrawHandles(lines, document, scene, state, own, view, projection);
        lines.PopClipRect();
        if (IsThroughEye(scene, state))
        {
            // The eye stays where the player's is. Markers can still be picked.
            if (own is not null && !isOverHandles && ImGui.IsWindowHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            {
                PickMarker(state, own, scene, ImGui.GetMousePos());
            }
        }
        else
        {
            MoveCamera(state, own, scene, isOverHandles);
        }

        // Along the bottom, where it is least often in the way of a head.
        ImGui.SetCursorScreenPos(position + new Vector2(Ui.Size(10), size.Y - ImGui.GetTextLineHeight() - Ui.Size(8)));
        ImGui.TextDisabled(scene.Problem ?? (IsThroughEye(scene, state)
            ? "What the player sees. Untick Through the eye to look from outside."
            : "Drag to turn. Middle button slides. Wheel zooms. Click a marker to pick it."));
    }

    private static bool IsThroughEye(PreviewScene scene, ViewState state) => scene.IsFirstPerson && state.IsThroughEye;

    /// <summary>
    /// Where the view is seen from: the camera that is dragged about, or for a player's
    /// arms the player's own eye. The arms have the eye at their origin, looking along -Z,
    /// and the game sees them with the same field of view and from as near.
    /// </summary>
    private static (Matrix4x4 View, Matrix4x4 Projection) FindCamera(PreviewScene scene, ViewState state, float aspectRatio) =>
        IsThroughEye(scene, state)
            ? (Matrix4x4.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
                Matrix4x4.CreatePerspectiveFieldOfView(FlyCamera.FieldOfView, aspectRatio, 0.01f, 100))
            : (state.Camera.View, state.Camera.GetProjection(aspectRatio));

    /// <summary>Stands the camera back far enough to see all of a model.</summary>
    private static void Frame(ModelTag model, ViewState state)
    {
        var low = new Vector3(float.MaxValue);
        var high = new Vector3(float.MinValue);
        foreach (ModelVertex vertex in model.Vertices)
        {
            low = Vector3.Min(low, vertex.Position);
            high = Vector3.Max(high, vertex.Position);
        }

        if (model.VertexCount == 0)
        {
            (low, high) = (-Vector3.One, Vector3.One);
        }

        float radius = (high - low).Length() / 2;
        state.Camera.Frame((low + high) / 2, radius);
        state.CellSize = radius > 0.6f ? 0.5f : radius > 0.12f ? 0.1f : 0.02f;
        state.IsFramed = true;
    }

    private void DrawBones(ImDrawListPtr lines, ModelTag model)
    {
        for (int i = 0; i < model.Nodes.Count; i++)
        {
            Vector3 at = _poser.FindNode(i).Translation;
            int parent = model.Nodes[i].Parent;
            if (parent >= 0)
            {
                DrawLine(lines, _poser.FindNode(parent).Translation, at, BoneColor, 1.5f);
            }

            if (TryProject(at, out Vector2 dot))
            {
                lines.AddCircleFilled(dot, Ui.Size(2.5f), BoneColor);
            }
        }
    }

    /// <summary>Draws each marker as three short lines, one along each of its axes, with its name.</summary>
    /// <param name="place">Where the model's origin is.</param>
    /// <param name="isPosed">True for the model whose bones the poser last worked out. False for one at rest.</param>
    /// <param name="chosen">The name of the marker that is being moved, or "".</param>
    /// <param name="only">The name of the only marker to draw, or null for all of them.</param>
    private void DrawMarkers(
        ImDrawListPtr lines, ModelTag model, Matrix4x4 place, bool isPosed, string chosen, ViewState state, string? only = null)
    {
        float length = state.Camera.Distance * 0.035f;
        for (int i = 0; i < model.Markers.Count; i++)
        {
            if (only is not null && model.Markers[i].Name != only)
            {
                continue;
            }

            Matrix4x4 marker = (isPosed ? _poser.FindMarker(model, i) : Poser.FindRestMarker(model, i)) * place;
            Vector3 at = marker.Translation;
            bool isChosen = model.Markers[i].Name == chosen;
            for (int axis = 0; axis < 3; axis++)
            {
                var along = new Vector3(axis == 0 ? 1 : 0, axis == 1 ? 1 : 0, axis == 2 ? 1 : 0);
                DrawLine(lines, at, at + Vector3.Normalize(Vector3.TransformNormal(along, marker)) * length, AxisColors[axis], isChosen ? 3 : 2);
            }

            if (TryProject(at, out Vector2 dot))
            {
                // On a dark patch and a little way off, so that the lines do not run through the name. What is
                // held has its names above, because its grip is in the same place as the hand that holds it.
                string name = model.Markers[i].Name;
                Vector2 corner = dot + (isPosed ? Ui.Size(14, 8) : Ui.Size(14, -30));
                lines.AddRectFilled(corner - Ui.Size(4, 1), corner + ImGui.CalcTextSize(name) + Ui.Size(4, 1), 0xB0101014, Ui.Size(3));
                lines.AddText(corner, isChosen ? ChosenColor : LabelColor, name);
            }
        }
    }

    /// <summary>
    /// Draws the move or turn handles on the chosen marker and changes the tag as they
    /// are dragged. Returns true while the mouse is on them.
    /// </summary>
    /// <param name="own">The open tag, which is one of the models in the view.</param>
    private bool DrawHandles(
        ImDrawListPtr lines, TagDocument document, PreviewScene scene, ViewState state, ModelTag own, Matrix4x4 view, Matrix4x4 projection)
    {
        bool isCarried = !ReferenceEquals(own, scene.Model);
        (Matrix4x4 Place, string? PinnedTo)? copy = isCarried ? FindCopy(own, scene, state.Marker) : null;
        if (own.FindMarker(state.Marker) is not (>= 0 and int index) || (isCarried && copy is null) || View is not var (position, size))
        {
            _isDragging = false;
            return false;
        }

        // Moving a weapon's grip would leave the weapon where it is, because the grip is what
        // is pinned to the hand. So the handles go on the weapon, and the grip is worked out
        // from that. The same goes for its stow marker and where it is stowed.
        ModelMarker marker = own.Markers[index];
        string? pinnedTo = copy?.PinnedTo;
        bool movesWeapon = pinnedTo is not null;
        Matrix4x4 place = copy?.Place ?? Matrix4x4.Identity;
        Matrix4x4 node = isCarried ? PreviewScene.FindRestNode(own, marker.Node) * place
            : (uint)marker.Node < (uint)own.Nodes.Count ? _poser.FindNode(marker.Node) : Matrix4x4.Identity;
        if (!_isDragging)
        {
            // While dragging, keep working on the same exact numbers. The tag's are rounded, and would make it creep.
            _dragged = movesWeapon ? place : isCarried ? Poser.FindRestMarker(own, index) * place : _poser.FindMarker(own, index);
        }

        ImGuizmo.SetDrawlist(lines);
        ImGuizmo.SetRect(position.X, position.Y, size.X, size.Y);
        ImGuizmo.SetGizmoSizeClipSpace(0.16f);
        ImGuizmo.Enable(true);
        Vector3 snap = default;
        bool hasMoved = ImGuizmo.Manipulate(
            ref view, ref projection, _tool, _useOwnAxes ? ImGuizmoMode.Local : ImGuizmoMode.World, ref _dragged, ref snap.X);
        bool wasDragging = _isDragging;
        _isDragging = ImGuizmo.IsUsing();
        _dragHasMoved &= wasDragging;
        if (hasMoved && FindMoved() is var (newPosition, newRotation))
        {
            if (!movesWeapon)
            {
                // Keep the part this tool does not change exactly as it was.
                (newPosition, newRotation) = _tool == ImGuizmoOperation.Translate
                    ? (newPosition, marker.Rotation) : (marker.Position, newRotation);
            }

            document.Edit(PreviewScene.MoveMarker(document.Slot.Definition, own, index, newPosition, newRotation), continues: _dragHasMoved);
            _dragHasMoved = true;
        }

        return _isDragging || ImGuizmo.IsOver();

        (Vector3 Position, Vector3 Rotation)? FindMoved()
        {
            if (!movesWeapon)
            {
                return PreviewScene.ToMarker(_dragged, node);
            }

            Matrix4x4 hand = _poser.FindMarker(scene.Model!, scene.Model!.FindMarker(pinnedTo!));
            return PreviewScene.FindGrip(hand, _dragged) is Matrix4x4 grip
                ? PreviewScene.ToMarker(grip, PreviewScene.FindRestNode(own, marker.Node))
                : null;
        }
    }

    /// <summary>Turns, slides and zooms the camera with the mouse, and picks a marker with a click.</summary>
    private void MoveCamera(ViewState state, ModelTag? own, PreviewScene scene, bool isOverHandles)
    {
        if (View is not var (position, size))
        {
            return;
        }

        ImGuiIOPtr io = ImGui.GetIO();
        bool isInView = ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(position, position + size);
        bool left = ImGui.IsMouseDown(ImGuiMouseButton.Left);
        bool right = ImGui.IsMouseDown(ImGuiMouseButton.Right);
        bool middle = ImGui.IsMouseDown(ImGuiMouseButton.Middle);
        if (state.Drag == Drag.None && isInView && !isOverHandles)
        {
            // A drag starts in the view, but may carry on outside it until the button is let go.
            state.Drag = ImGui.IsMouseClicked(ImGuiMouseButton.Middle) ? Drag.Slide
                : ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right) ? Drag.Turn
                : Drag.None;
            state.PressedAt = io.MousePos;
        }
        else if (state.Drag == Drag.Turn && (left || right))
        {
            state.Camera.Turn(io.MouseDelta / Ui.Scale);
        }
        else if (state.Drag == Drag.Slide && middle)
        {
            state.Camera.Slide(io.MouseDelta, size.Y);
        }
        else if (state.Drag != Drag.None)
        {
            // A press and release in one place is a click, which picks the nearest marker.
            if (state.Drag == Drag.Turn && own is not null && Vector2.Distance(io.MousePos, state.PressedAt) < Ui.Size(4))
            {
                PickMarker(state, own, scene, io.MousePos);
            }

            state.Drag = Drag.None;
        }

        if (isInView && io.MouseWheel != 0)
        {
            state.Camera.Zoom(io.MouseWheel);
        }
    }

    private void PickMarker(ViewState state, ModelTag own, PreviewScene scene, Vector2 mouse)
    {
        float nearest = Ui.Size(18);
        for (int i = 0; i < own.Markers.Count; i++)
        {
            Matrix4x4 marker;
            if (ReferenceEquals(own, scene.Model))
            {
                marker = _poser.FindMarker(own, i);
            }
            else if (FindCopy(own, scene, own.Markers[i].Name) is var (place, _))
            {
                marker = Poser.FindRestMarker(own, i) * place;
            }
            else
            {
                continue;
            }

            if (TryProject(marker.Translation, out Vector2 at) && Vector2.Distance(at, mouse) < nearest)
            {
                nearest = Vector2.Distance(at, mouse);
                state.Marker = own.Markers[i].Name;
            }
        }
    }

    /// <summary>The floor, in squares, with a brighter line for which way is forward.</summary>
    private void DrawGrid(GraphicsDevice device, Matrix4x4 view, Matrix4x4 projection, float cell)
    {
        var faint = new Microsoft.Xna.Framework.Color(78, 80, 88);
        var bright = new Microsoft.Xna.Framework.Color(150, 190, 235);
        float edge = GridCells * cell;
        int count = 0;
        for (int i = -GridCells; i <= GridCells; i++)
        {
            _grid[count++] = new VertexPositionColor(new Microsoft.Xna.Framework.Vector3(i * cell, 0, -edge), faint);
            _grid[count++] = new VertexPositionColor(new Microsoft.Xna.Framework.Vector3(i * cell, 0, edge), faint);
            _grid[count++] = new VertexPositionColor(new Microsoft.Xna.Framework.Vector3(-edge, 0, i * cell), faint);
            _grid[count++] = new VertexPositionColor(new Microsoft.Xna.Framework.Vector3(edge, 0, i * cell), faint);
        }

        // Forward is negative Z.
        _grid[count++] = new VertexPositionColor(Microsoft.Xna.Framework.Vector3.Zero, bright);
        _grid[count++] = new VertexPositionColor(new Microsoft.Xna.Framework.Vector3(0, 0, -edge), bright);

        _lines ??= new BasicEffect(device) { VertexColorEnabled = true };
        _lines.View = view;
        _lines.Projection = projection;
        _lines.World = Microsoft.Xna.Framework.Matrix.Identity;
        device.BlendState = BlendState.Opaque;
        device.DepthStencilState = DepthStencilState.Default;
        device.RasterizerState = RasterizerState.CullNone;
        _lines.CurrentTechnique.Passes[0].Apply();
        device.DrawUserPrimitives(PrimitiveType.LineList, _grid, 0, count / 2);
    }

    private void DrawLine(ImDrawListPtr lines, Vector3 from, Vector3 to, uint color, float width)
    {
        if (TryProject(from, out Vector2 a) && TryProject(to, out Vector2 b))
        {
            lines.AddLine(a, b, color, Ui.Size(width));
        }
    }

    /// <summary>Where a point in the scene is on the window. False if it is behind the camera.</summary>
    private bool TryProject(Vector3 point, out Vector2 screen)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1), _camera);
        screen = default;
        if (clip.W < 0.001f || View is not var (position, size))
        {
            return false;
        }

        screen = position + new Vector2(clip.X / clip.W + 1, 1 - clip.Y / clip.W) / 2 * size;
        return true;
    }

    /// <summary>What one open tag's view remembers while the program is open. None of it is ever written to a tag.</summary>
    private sealed class ViewState
    {
        public OrbitCamera Camera { get; } = new();

        public bool IsFramed { get; set; }

        /// <summary>For a player's arms: true to see them as the player does, false to look from outside.</summary>
        public bool IsThroughEye { get; set; } = true;

        /// <summary>How big a square of the floor grid is, which suits the size of the model.</summary>
        public float CellSize { get; set; } = 0.5f;

        /// <summary>The biped it is shown with, or null.</summary>
        public string? Holder { get; set; }

        /// <summary>The weapon in hand: a path, <see cref="PreviewScene.NoWeapon"/>, or null for the biped's own.</summary>
        public string? Weapon { get; set; }

        /// <summary>The weapon shown stowed: a path, <see cref="PreviewScene.NoWeapon"/>, or null for the biped's second.</summary>
        public string? Stowed { get; set; }

        public AnimationGraphTag? ClipsFor { get; set; }

        public List<PreviewClip> Clips { get; set; } = [];

        public int Clip { get; set; } = -1;

        public float Seconds { get; set; }

        public int Overlay { get; set; } = -1;

        public float OverlaySeconds { get; set; }

        public bool IsPlaying { get; set; } = true;

        public float Speed { get; set; } = 1;

        /// <summary>How far up it aims, in degrees.</summary>
        public float Aim { get; set; }

        /// <summary>How open a machine is, from 0 to 1, and which way it is going while it plays.</summary>
        public float Position { get; set; }

        public bool IsClosing { get; set; }

        /// <summary>The name of the marker with the handles on it, or "".</summary>
        public string Marker { get; set; } = "";

        public Drag Drag { get; set; }

        public Vector2 PressedAt { get; set; }
    }
}
