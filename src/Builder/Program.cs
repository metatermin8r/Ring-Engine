using Builder;
using Engine.Core.Editor;
using Engine.Core.Tags;

if (TagLibrary.FindDefaultFolder() is not string folder)
{
    Console.Error.WriteLine("No tags folder found.");
    return 1;
}

string level = args.Length > 0 ? args[0] : "levels/demo.scenario";
using var window = new BuilderWindow(new TagLibrary(folder, TagTypes.Engine), level, PanelLayout.FindFile("builder"));
window.Run();
return 0;
