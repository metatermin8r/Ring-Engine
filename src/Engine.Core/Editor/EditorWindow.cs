using Hexa.NET.ImGui;
using Hexa.NET.ImGuizmo;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Engine.Core.Editor;

/// <summary>A window with an ImGui interface. Each editor front-end supplies what goes in it.</summary>
public abstract class EditorWindow : Game
{
    private static readonly (Keys Key, ImGuiKey ImGuiKey)[] KeyMap = BuildKeyMap();

    private readonly GraphicsDeviceManager _graphics;
    private ImGuiContextPtr _context;
    private ImGuiRenderer? _renderer;
    private int _lastWheel;
    private bool _hadMouse;

    /// <summary>Runs before the first window exists, which is the only time Windows can be told about scaling.</summary>
    static EditorWindow() => Display.HandleScaling();

    /// <summary>What shows behind the panels, where nothing else is drawn.</summary>
    protected static readonly Color Background = new(24, 24, 27);

    protected EditorWindow(string title)
    {
        // The window is 1280 by 800 on a display at 100%, and looks the same size on any other.
        Scale = Display.FindScale();
        DisplayMode display = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        _graphics = new GraphicsDeviceManager(this)
        {
            GraphicsProfile = GraphicsProfile.HiDef,
            PreferredBackBufferWidth = Math.Min((int)(1280 * Scale), display.Width * 9 / 10),
            PreferredBackBufferHeight = Math.Min((int)(800 * Scale), display.Height * 9 / 10),
            PreferMultiSampling = true,
        };
        Window.Title = title;
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
        IsFixedTimeStep = false;
    }

    /// <summary>
    /// Set this to hide the mouse and keep it, as for looking around in a game. ImGui
    /// then sees the buttons but not the pointer.
    /// </summary>
    protected bool CapturesMouse { get; set; }

    /// <summary>How far the mouse moved this frame while captured, in pixels of a display at 100%.</summary>
    protected Vector2 MouseLook { get; set; }

    /// <summary>How much bigger than usual everything is drawn: 1.5 on a display set to 150%.</summary>
    protected float Scale { get; }

    /// <summary>Called once per frame to describe the interface.</summary>
    protected abstract void DrawInterface();

    /// <summary>Draws anything that goes behind the interface, after the interface has been laid out.</summary>
    protected virtual void DrawScene()
    {
    }

    protected override void Initialize()
    {
        _context = ImGui.CreateContext();
        ImGuiIOPtr io = ImGui.GetIO();
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;

        // Dragging inside a window is for whatever is in it, such as the level.
        io.ConfigWindowsMoveFromTitleBarOnly = true;
        unsafe
        {
            // Do not leave an imgui.ini file wherever the program is started from.
            io.IniFilename = null;
        }

        string font = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");
        if (File.Exists(font))
        {
            unsafe
            {
                io.Fonts.AddFontFromFileTTF(font, 18);
            }
        }

        ImGuiStylePtr style = ImGui.GetStyle();
        style.FrameRounding = 3;
        style.ChildRounding = 3;
        style.PopupRounding = 3;
        style.TabRounding = 3;
        style.ScaleAllSizes(Scale);
        style.FontScaleDpi = Scale;

        // The move and turn handles are drawn through ImGui by another library, and are sized in pixels too.
        ImGuizmo.SetImGuiContext(_context);
        Hexa.NET.ImGuizmo.StylePtr handles = ImGuizmo.GetStyle();
        handles.TranslationLineThickness *= Scale;
        handles.TranslationLineArrowSize *= Scale;
        handles.RotationLineThickness *= Scale;
        handles.RotationOuterLineThickness *= Scale;
        handles.CenterCircleSize *= Scale;

        _renderer = new ImGuiRenderer(GraphicsDevice);
        Window.TextInput += (_, input) =>
        {
            if (!char.IsControl(input.Character))
            {
                ImGui.GetIO().AddInputCharacter(input.Character);
            }
        };
        base.Initialize();
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Background);
        ImGuiIOPtr io = ImGui.GetIO();
        io.DisplaySize = new System.Numerics.Vector2(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);
        io.DeltaTime = Math.Max((float)gameTime.ElapsedGameTime.TotalSeconds, 0.0001f);
        ReadInput(io);
        ImGui.NewFrame();
        DrawInterface();
        ImGui.Render();
        DrawScene();
        _renderer!.Draw(ImGui.GetDrawData());
        base.Draw(gameTime);
    }

    /// <summary>Passes the mouse and keyboard to ImGui.</summary>
    protected virtual void ReadInput(ImGuiIOPtr io)
    {
        io.AddFocusEvent(IsActive);
        MouseLook = Vector2.Zero;
        bool captures = CapturesMouse && IsActive;
        IsMouseVisible = !captures;
        if (!IsActive)
        {
            _hadMouse = false;
            return;
        }

        MouseState mouse = Mouse.GetState();
        if (captures)
        {
            // Measure from the middle of the window and put the mouse back there, so it never runs out of room.
            Point middle = new(GraphicsDevice.Viewport.Width / 2, GraphicsDevice.Viewport.Height / 2);
            MouseLook = _hadMouse ? new Vector2(mouse.X - middle.X, mouse.Y - middle.Y) / Scale : Vector2.Zero;
            Mouse.SetPosition(middle.X, middle.Y);
            io.AddMousePosEvent(-float.MaxValue, -float.MaxValue);
        }
        else
        {
            io.AddMousePosEvent(mouse.X, mouse.Y);
        }

        _hadMouse = captures;
        io.AddMouseButtonEvent(0, mouse.LeftButton == ButtonState.Pressed);
        io.AddMouseButtonEvent(1, mouse.RightButton == ButtonState.Pressed);
        io.AddMouseButtonEvent(2, mouse.MiddleButton == ButtonState.Pressed);
        if (mouse.ScrollWheelValue != _lastWheel)
        {
            io.AddMouseWheelEvent(0, (mouse.ScrollWheelValue - _lastWheel) / 120f);
            _lastWheel = mouse.ScrollWheelValue;
        }

        KeyboardState keyboard = Keyboard.GetState();
        io.AddKeyEvent(ImGuiKey.ModCtrl, keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl));
        io.AddKeyEvent(ImGuiKey.ModShift, keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift));
        io.AddKeyEvent(ImGuiKey.ModAlt, keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt));
        foreach ((Keys key, ImGuiKey imGuiKey) in KeyMap)
        {
            io.AddKeyEvent(imGuiKey, keyboard.IsKeyDown(key));
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _renderer is not null)
        {
            _renderer.Dispose();
            _renderer = null;

            // The handles' library keeps its own note of the context. Left pointing at one that is gone, the
            // program sometimes ended with an access violation after its window had closed, once handles had been used.
            ImGuizmo.SetImGuiContext(default);
            ImGui.DestroyContext(_context);
        }

        base.Dispose(disposing);
    }

    private static (Keys Key, ImGuiKey ImGuiKey)[] BuildKeyMap()
    {
        var map = new List<(Keys, ImGuiKey)>
        {
            (Keys.Tab, ImGuiKey.Tab),
            (Keys.Left, ImGuiKey.LeftArrow),
            (Keys.Right, ImGuiKey.RightArrow),
            (Keys.Up, ImGuiKey.UpArrow),
            (Keys.Down, ImGuiKey.DownArrow),
            (Keys.PageUp, ImGuiKey.PageUp),
            (Keys.PageDown, ImGuiKey.PageDown),
            (Keys.Home, ImGuiKey.Home),
            (Keys.End, ImGuiKey.End),
            (Keys.Insert, ImGuiKey.Insert),
            (Keys.Delete, ImGuiKey.Delete),
            (Keys.Back, ImGuiKey.Backspace),
            (Keys.Space, ImGuiKey.Space),
            (Keys.Enter, ImGuiKey.Enter),
            (Keys.Escape, ImGuiKey.Escape),
            (Keys.LeftControl, ImGuiKey.LeftCtrl),
            (Keys.RightControl, ImGuiKey.RightCtrl),
            (Keys.LeftShift, ImGuiKey.LeftShift),
            (Keys.RightShift, ImGuiKey.RightShift),
        };
        for (int i = 0; i < 12; i++)
        {
            map.Add((Keys.F1 + i, ImGuiKey.F1 + i));
        }

        for (int i = 0; i < 26; i++)
        {
            map.Add((Keys.A + i, ImGuiKey.A + i));
        }

        return [.. map];
    }
}
