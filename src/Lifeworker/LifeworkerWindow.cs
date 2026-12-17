using Engine.Core;
using Engine.Core.Editor;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;

namespace Lifeworker;

internal sealed class LifeworkerWindow(TagLibrary library) : EditorWindow($"{EngineInfo.Name} - Lifeworker")
{
    private readonly LifeworkerInterface _interface = new(library);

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
