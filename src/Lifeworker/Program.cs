using Engine.Core.Editor;
using Engine.Core.Tags;
using Lifeworker;

string? folder = args.Length > 0 ? args[0] : TagLibrary.FindDefaultFolder();
if (folder is null || !Directory.Exists(folder))
{
    Console.Error.WriteLine("No tags folder found. Usage: Lifeworker [tags folder] [tag to open]...");
    return 1;
}

using var window = new LifeworkerWindow(new TagLibrary(folder, TagTypes.Engine), PanelLayout.FindFile("lifeworker"));
window.Open(args.Skip(1));
if (Console.IsInputRedirected)
{
    // Builder started this, and sends more tags as they are asked for.
    window.Follow(LifeworkerLink.Listen(Console.In));
}

window.Run();
return 0;
