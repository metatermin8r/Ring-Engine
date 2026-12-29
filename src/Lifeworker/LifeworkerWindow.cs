using System.Collections.Concurrent;
using Engine.Core;
using Engine.Core.Editor;
using Engine.Core.Rendering;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;

namespace Lifeworker;

public class LifeworkerWindow(TagLibrary library, string? layoutFile = null) : EditorWindow($"{EngineInfo.Name} - Lifeworker")
{
    private readonly LifeworkerInterface _interface = new(library, layoutFile);
    private LevelRenderer? _renderer;
    private ConcurrentQueue<string>? _sent;

    /// <summary>Opens tags, and shows the last of them.</summary>
    public void Open(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            _interface.Open(path);
        }
    }

    /// <summary>Opens whatever another program puts here, for as long as this is open.</summary>
    public void Follow(ConcurrentQueue<string> sent) => _sent = sent;

    protected override void Initialize()
    {
        base.Initialize();
        PanelLayout.Prepare();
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
        while (_sent?.TryDequeue(out string? path) == true)
        {
            _interface.Open(path);
        }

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
