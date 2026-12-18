using Engine.Core;
using Engine.Core.Editor;
using Engine.Core.Rendering;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;

namespace Lifeworker;

internal sealed class LifeworkerWindow(TagLibrary library) : EditorWindow($"{EngineInfo.Name} - Lifeworker")
{
    private readonly LifeworkerInterface _interface = new(library);
    private LevelRenderer? _renderer;

    protected override void Initialize()
    {
        base.Initialize();
        _renderer = new LevelRenderer(GraphicsDevice);
    }

    /// <summary>Draws the model behind the interface, where the preview has left room for it.</summary>
    protected override void DrawScene() => _interface.Preview.DrawScene(GraphicsDevice, _renderer!);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _renderer?.Dispose();
            _renderer = null;
            _interface.Preview.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void DrawInterface()
    {
        _interface.Draw();
        if (_interface.CanExit)
        {
            Exit();
        }
    }

    protected override void OnExiting(object sender, ExitingEventArgs args)
    {
        if (!_interface.CanExit)
        {
            _interface.RequestExit();
            args.Cancel = !_interface.CanExit;
        }

        base.OnExiting(sender, args);
    }
}
