using Engine.Core;
using Engine.Core.Audio;
using Engine.Core.Editor;
using Engine.Core.Navigation;
using Engine.Core.Rendering;
using Engine.Core.Tags;
using Hexa.NET.ImGuizmo;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Builder;

public class BuilderWindow : EditorWindow
{
    private LevelRenderer? _renderer;
    private NavmeshRenderer? _navmeshRenderer;
    private SoundPlayer? _sounds;
    private float _seconds;

    /// <param name="level">The level to open, or null for none.</param>
    /// <param name="layoutFile">Where to remember how the windows are arranged, or null not to.</param>
    public BuilderWindow(TagLibrary library, string? level, string? layoutFile = null) : base($"{EngineInfo.Name} - Builder")
    {
        Interface = new BuilderInterface(library, layoutFile);
        if (level is not null)
        {
            Interface.Open(level);
        }
    }

    protected BuilderInterface Interface { get; }

    protected override void Initialize()
    {
        base.Initialize();
        ImGuizmo.SetImGuiContext(Hexa.NET.ImGui.ImGui.GetCurrentContext());

        // The handles are sized in pixels too.
        StylePtr handles = ImGuizmo.GetStyle();
        handles.TranslationLineThickness *= Scale;
        handles.TranslationLineArrowSize *= Scale;
        handles.RotationLineThickness *= Scale;
        handles.RotationOuterLineThickness *= Scale;
        handles.CenterCircleSize *= Scale;
        _renderer = new LevelRenderer(GraphicsDevice);
        _navmeshRenderer = new NavmeshRenderer(GraphicsDevice);
        _sounds = SoundPlayer.TryCreate();
        _sounds?.Settings = Interface.Sound;
    }

    protected override void Draw(GameTime gameTime)
    {
        _seconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        CapturesMouse = Interface.Player is not null;
        base.Draw(gameTime);
    }

    protected override void DrawInterface()
    {
        Interface.Draw(_seconds, MouseLook.ToNumerics());
        if (Interface.CanExit)
        {
            Exit();
        }
    }

    protected override void DrawScene()
    {
        if (Interface.Clock is not WorldClock clock)
        {
            return;
        }

        (System.Numerics.Vector2 position, System.Numerics.Vector2 size) = Interface.View;
        Viewport whole = GraphicsDevice.Viewport;
        var area = Rectangle.Intersect(
            new Rectangle((int)position.X, (int)position.Y, (int)size.X, (int)size.Y), whole.Bounds);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        GraphicsDevice.Viewport = new Viewport(area);
        GraphicsDevice.Clear(LevelRenderer.SkyColor);
        PlayerView? player = Interface.Player;
        Matrix view = player?.FindViewMatrix() ?? Interface.Camera.View;
        Matrix projection = FlyCamera.GetProjection(size.X / size.Y);

        // What is said is heard from wherever the level is being looked at from.
        clock.Listener.Sounds = _sounds;
        clock.Listener.Listen(view.ToNumerics());
        _renderer!.Draw(clock, view, projection, player);
        if (Interface.ShowsNavmesh && clock.World.Navigation.Mesh is Navmesh mesh)
        {
            _navmeshRenderer!.Draw(mesh, Interface.IsNavmeshOutdated, view, projection);
        }

        GraphicsDevice.Viewport = whole;
    }

    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        if (!Interface.CanExit)
        {
            Interface.RequestExit();
            args.Cancel = !Interface.CanExit;
        }

        base.OnExiting(sender, args);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _renderer?.Dispose();
            _navmeshRenderer?.Dispose();
            _sounds?.Dispose();
        }

        base.Dispose(disposing);
    }
}
