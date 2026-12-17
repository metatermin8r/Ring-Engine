using Engine.Core.Tags;
using RingGame;

string path = args.Length > 0 ? args[0] : "levels/demo.scenario";
if (TagLibrary.FindDefaultFolder() is not string folder)
{
    Console.Error.WriteLine("No tags folder found.");
    return 1;
}

var library = new TagLibrary(folder, TagTypes.Engine);
if (library.Load(path) is not { State: TagState.Loaded, Tag: ScenarioTag } scenario)
{
    Console.Error.WriteLine($"Cannot open the level '{path}'. Usage: Game [levels/name.scenario]");
    return 1;
}

LevelWindow.Report(library);
Console.WriteLine("Hold the right mouse button to look. W A S D move, E and Q go up and down, Shift is faster.");
Console.WriteLine("P pauses. F5 saves a checkpoint and F9 goes back to it. Backspace starts the level again.");
Console.WriteLine("R reloads every tag from disk and starts again. Esc quits.");
using var window = new LevelWindow(library, scenario);
window.Run();
return 0;
