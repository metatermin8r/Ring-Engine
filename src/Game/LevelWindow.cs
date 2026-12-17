using Engine.Core;
using Engine.Core.Rendering;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace RingGame;

/// <summary>Runs a level, with a free-flying camera to watch it from.</summary>
public class LevelWindow : Game
{
    private readonly TagLibrary _library;
    private readonly TagSlot _scenario;
    private readonly World _world;
    private readonly WorldClock _clock;
    private readonly byte[] _checkpoint;
    private readonly FlyCamera _camera = new() { Position = new Vector3(6, 4, 9) };
    private LevelRenderer? _renderer;
    private KeyboardState _lastKeyboard;
    private bool _hasCheckpoint;
    private bool _isPaused;

    public LevelWindow(TagLibrary library, TagSlot scenario)
    {
        _library = library;
        _scenario = scenario;
        var output = new TextScriptOutput(Console.Out);
        _world = new World(Level.Load(scenario), output);
        output.World = _world;
        _clock = new WorldClock(_world);
        _checkpoint = new byte[_world.State.SizeInBytes];
        _ = new GraphicsDeviceManager(this)
        {
            GraphicsProfile = GraphicsProfile.HiDef,
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 800,
            PreferMultiSampling = true,
        };
        Window.Title = $"{EngineInfo.Name} - {scenario.Path}";
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
        IsFixedTimeStep = false;
        _camera.LookAt(new Vector3(0, 1, 0));
    }

    protected override void LoadContent() => _renderer = new LevelRenderer(GraphicsDevice);

    protected override void UnloadContent() => _renderer?.Dispose();

    protected override void Update(GameTime gameTime)
    {
        float seconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (IsActive)
        {
            KeyboardState keyboard = Keyboard.GetState();
            HandleKeys(keyboard);
            _lastKeyboard = keyboard;
            _camera.Update(keyboard, Mouse.GetState(), seconds);
        }

        if (!_isPaused)
        {
            _clock.Advance(seconds);
        }

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(120, 160, 200));
        _renderer!.Draw(_clock, _camera.View, FlyCamera.GetProjection(GraphicsDevice.Viewport.AspectRatio));
        base.Draw(gameTime);
    }

    private void HandleKeys(KeyboardState keyboard)
    {
        if (WasPressed(Keys.Escape))
        {
            Exit();
        }

        if (WasPressed(Keys.P))
        {
            _isPaused = !_isPaused;
        }

        if (WasPressed(Keys.Back))
        {
            _world.Reset(0);
            _clock.Jump();
        }

        if (WasPressed(Keys.R))
        {
            _library.ReloadAll();
            Report(_library);
            _world.Reset(Level.Load(_scenario), 0);
            _clock.Jump();
        }

        if (WasPressed(Keys.F5))
        {
            _world.Save(_checkpoint);
            _hasCheckpoint = true;
            Console.WriteLine($"Checkpoint saved at tick {_world.Tick}.");
        }

        if (WasPressed(Keys.F9) && _hasCheckpoint)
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

        bool WasPressed(Keys key) => keyboard.IsKeyDown(key) && _lastKeyboard.IsKeyUp(key);
    }

    /// <summary>Lists problems in the console. The level still runs, with placeholders for anything missing.</summary>
    internal static void Report(TagLibrary library)
    {
        foreach (TagIssue issue in library.ValidateAll())
        {
            Console.WriteLine(issue);
        }
    }
}
