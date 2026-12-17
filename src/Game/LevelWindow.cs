using Engine.Core;
using Engine.Core.Rendering;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace RingGame;

/// <summary>Shows a level with a free-flying camera.</summary>
public class LevelWindow : Game
{
    private readonly TagLibrary _library;
    private readonly TagSlot _level;
    private readonly FlyCamera _camera = new() { Position = new Vector3(6, 4, 9) };
    private LevelRenderer? _renderer;
    private KeyboardState _lastKeyboard;

    public LevelWindow(TagLibrary library, TagSlot level)
    {
        _library = library;
        _level = level;
        _ = new GraphicsDeviceManager(this)
        {
            GraphicsProfile = GraphicsProfile.HiDef,
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 800,
            PreferMultiSampling = true,
        };
        Window.Title = $"{EngineInfo.Name} - {level.Path}";
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
        IsFixedTimeStep = false;
        _camera.LookAt(new Vector3(0, 1, 0));
    }

    protected override void LoadContent() => _renderer = new LevelRenderer(GraphicsDevice);

    protected override void UnloadContent() => _renderer?.Dispose();

    protected override void Update(GameTime gameTime)
    {
        if (IsActive)
        {
            KeyboardState keyboard = Keyboard.GetState();
            if (keyboard.IsKeyDown(Keys.Escape))
            {
                Exit();
            }

            if (keyboard.IsKeyDown(Keys.R) && _lastKeyboard.IsKeyUp(Keys.R))
            {
                _library.ReloadAll();
                Report(_library);
            }

            _lastKeyboard = keyboard;
            _camera.Update(keyboard, Mouse.GetState(), (float)gameTime.ElapsedGameTime.TotalSeconds);
        }

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(120, 160, 200));
        _renderer!.Draw(
            (ScenarioTag)_level.Tag, _camera.View, FlyCamera.GetProjection(GraphicsDevice.Viewport.AspectRatio));
        base.Draw(gameTime);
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
