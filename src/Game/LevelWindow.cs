using Engine.Core;
using Engine.Core.Audio;
using Engine.Core.Editor;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Hexa.NET.ImGui;
using Microsoft.Xna.Framework;

namespace RingGame;

/// <summary>Plays a level.</summary>
public class LevelWindow : EditorWindow
{
    public const string Help = """
        Tab switches between playing and flying. Esc lets go of the mouse, then quits.
        Flying: hold the right mouse button to look. W A S D move, E and Q go up and down, Shift is faster.
        P pauses. F5 saves a checkpoint and F9 goes back to it. Backspace starts the level again.
        F1 opens the controls: how fast looking is, and what each key and button does.
        F8 reloads every tag from disk and starts again.
        """;

    private readonly TagLibrary _library;
    private TagSlot _scenario;
    private readonly LevelEnding _ending = new();
    private readonly TextScriptOutput _output;
    private readonly World _world;
    private readonly WorldClock _clock;
    private readonly byte[] _checkpoint;
    private LevelRenderer? _renderer;
    private readonly SoundSettings _sound;
    private SoundPlayer? _sounds;
    private bool _hasCheckpoint;
    private bool _isPaused;
    private bool _wantsMouse = true;
    private readonly ControlsMenu _menu = new();
    private float _seconds;

    /// <param name="difficulty">How hard the level is. Starting it again keeps this.</param>
    public LevelWindow(TagLibrary library, TagSlot scenario, Difficulty difficulty = Difficulty.Normal)
        : base($"{EngineInfo.Name} - {scenario.Path}")
    {
        _library = library;
        _scenario = scenario;
        var output = new TextScriptOutput(Console.Out) { ChangesLevel = true };
        _output = output;
        _sound = output.Sound;
        _world = new World(Level.Load(scenario), output, difficulty: difficulty);
        output.World = _world;
        _clock = new WorldClock(_world);
        _checkpoint = new byte[_world.SnapshotSize];
        // The player's own controls, kept in a file that Builder shares. The console can change them.
        _controls = ControlSettings.Open(ControlSettings.FindFile(), Console.Out.WriteLine);
        output.Controls = _controls;
        Player = new PlayerView(_clock) { Controls = _controls };
        Camera.LookAt(new Vector3(0, 1, 0));

        // Levels with no player can still be flown around.
        Player.Enter();
    }

    private readonly ControlSettings _controls;

    protected PlayerView Player { get; }

    protected FlyCamera Camera { get; } = new() { Position = new Vector3(6, 4, 9) };

    protected World World => _world;

    protected override void Initialize()
    {
        base.Initialize();
        _renderer = new LevelRenderer(GraphicsDevice);
        _sounds = SoundPlayer.TryCreate();
        _sounds?.Settings = _sound;
        _clock.Listener.Sounds = _sounds;
    }

    protected override void Draw(GameTime gameTime)
    {
        _seconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        CapturesMouse = Player.IsActive && _wantsMouse && !_isPaused && !_menu.IsOpen;
        base.Draw(gameTime);
    }

    protected override void DrawInterface()
    {
        HandleKeys();
        _controls.Keep(Console.Out.WriteLine);
        if (!Player.IsActive)
        {
            Fly();
        }
        else if (CapturesMouse)
        {
            Player.ReadControls(MouseLook.ToNumerics());
        }

        // The game waits while the controls are being changed.
        _menu.Draw(_controls, PlayerView.ReadPadButtons());
        // A level that has been won is over. It waits a moment, and then the next one starts, if there is one.
        bool isOver = LevelEnding.IsOver(_world);
        if (!_isPaused && !_menu.IsOpen && !isOver)
        {
            _clock.Advance(_seconds, Player.IsActive ? Player.TakeInput : null);
        }

        if (_ending.Step(_world, _library, _seconds, Console.WriteLine, _output.TakeAskedLevel()) is TagSlot next)
        {
            _scenario = next;
            _world.Reset(Level.Load(next), 0);
            _clock.Jump();
            Player.Enter();
            Console.WriteLine($"Started {next.Path}.");
            isOver = false;
        }

        ImDrawListPtr lines = ImGui.GetBackgroundDrawList();
        System.Numerics.Vector2 size = ImGui.GetIO().DisplaySize;
        Player.DrawDisplay(lines, System.Numerics.Vector2.Zero, size);
        if (isOver || _isPaused || (Player.IsActive && !_wantsMouse))
        {
            string text = isOver ? LevelEnding.Describe(_world) : _isPaused ? "Paused" : "Click to play";
            ImGui.PushFont(ImGui.GetFont(), Theme.GameTextSize);
            lines.AddText((size - ImGui.CalcTextSize(text)) / 2 + Ui.Size(0, 40), 0xFFFFFFFF, text);
            ImGui.PopFont();
        }
    }

    protected override void DrawScene()
    {
        // Shadows first: getting them ready wipes the screen.
        _renderer!.Prepare(_clock, Player.IsActive ? Player.FindViewMatrix() : Camera.View, Player.IsActive ? Player : null);
        GraphicsDevice.Clear(LevelRenderer.SkyColor);
        Matrix projection = FlyCamera.GetProjection(
            GraphicsDevice.Viewport.AspectRatio, Player.IsActive ? Player.FieldOfView : FlyCamera.FieldOfView);
        _clock.Listener.Listen(Player.IsActive ? Player.FindViewMatrix() : Camera.View.ToNumerics());
        if (Player.IsActive)
        {
            _renderer!.Draw(_clock, Player.FindViewMatrix(), projection, Player);
        }
        else
        {
            _renderer!.Draw(_clock, Camera.View, projection);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _renderer?.Dispose();
            _sounds?.Dispose();
            _world.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>Lists problems in the console. The level still runs, with placeholders for anything missing.</summary>
    internal static void Report(TagLibrary library)
    {
        foreach (TagIssue issue in library.ValidateAll())
        {
            Console.WriteLine(issue);
        }
    }

    private void Fly()
    {
        // Skip the frame the button goes down on, so that pressing it never makes the view jump.
        bool isLooking = ImGui.IsMouseDown(ImGuiMouseButton.Right) && !ImGui.IsMouseClicked(ImGuiMouseButton.Right);
        var move = new Vector3(Axis(ImGuiKey.D, ImGuiKey.A), Axis(ImGuiKey.E, ImGuiKey.Q), Axis(ImGuiKey.W, ImGuiKey.S));
        Camera.Update(isLooking ? ImGui.GetIO().MouseDelta / Scale : Vector2.Zero, move, ImGui.GetIO().KeyShift, _seconds);

        static float Axis(ImGuiKey positive, ImGuiKey negative) =>
            (ImGui.IsKeyDown(positive) ? 1 : 0) - (ImGui.IsKeyDown(negative) ? 1 : 0);
    }

    private void HandleKeys()
    {
        if (WasPressed(ImGuiKey.F1))
        {
            _menu.IsOpen = !_menu.IsOpen;
        }

        if (_menu.IsOpen)
        {
            // Every other key is the menu's while it is open: it may be waiting for one to bind.
            return;
        }

        if (WasPressed(ImGuiKey.Escape))
        {
            if (!CapturesMouse)
            {
                Exit();
            }

            _wantsMouse = false;
        }

        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            _wantsMouse = true;
        }

        if (WasPressed(ImGuiKey.Tab))
        {
            SwitchView();
        }

        if (WasPressed(ImGuiKey.P))
        {
            _isPaused = !_isPaused;
        }

        if (WasPressed(ImGuiKey.Backspace))
        {
            _world.Reset(0);
            _clock.Jump();
        }

        if (WasPressed(ImGuiKey.F8))
        {
            _library.ReloadAll();
            Report(_library);
            _world.Reset(Level.Load(_scenario), 0);
            _clock.Jump();
        }

        if (WasPressed(ImGuiKey.F5))
        {
            _world.Save(_checkpoint);
            _hasCheckpoint = true;
            Console.WriteLine($"Checkpoint saved at tick {_world.Tick}.");
        }

        if (WasPressed(ImGuiKey.F9) && _hasCheckpoint)
        {
            if (_world.TryRestore(_checkpoint))
            {
                _clock.Jump();
                Console.WriteLine($"Back to tick {_world.Tick}.");
            }
            else
            {
                Console.WriteLine("The level has changed since that checkpoint, so it cannot be used.");
            }
        }

        static bool WasPressed(ImGuiKey key) => ImGui.IsKeyPressed(key, false);
    }

    private void SwitchView()
    {
        _wantsMouse = true;
        if (Player.IsActive)
        {
            // Carry on from the same place, looking the same way.
            Camera.Position = Player.FindEye();
            Camera.LookAt(Player.FindEye() + System.Numerics.Vector3.Transform(-System.Numerics.Vector3.UnitZ, Player.Aim));
            Player.Leave();
        }
        else if (!Player.Enter())
        {
            Console.WriteLine("This level has no player, or they are waiting to come back.");
        }
    }
}
