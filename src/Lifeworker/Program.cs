using Engine.Core.Tags;
using Lifeworker;

string? folder = args.Length > 0 ? args[0] : TagLibrary.FindDefaultFolder();
if (folder is null || !Directory.Exists(folder))
{
    Console.Error.WriteLine("No tags folder found. Usage: Lifeworker [tags folder]");
    return 1;
}

using var window = new LifeworkerWindow(new TagLibrary(folder, TagTypes.Engine));
window.Run();
return 0;
