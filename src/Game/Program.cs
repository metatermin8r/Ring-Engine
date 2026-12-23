using Engine.Core.Rendering;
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
    Console.Error.WriteLine($"Cannot open the level '{path}'. Usage: Game [levels/name.scenario] [easy, normal, hard or impossible]");
    return 1;
}

Difficulty difficulty = Difficulty.Normal;
if (args.Length > 1 && !(Enum.TryParse(args[1], ignoreCase: true, out difficulty) && Enum.IsDefined(difficulty)))
{
    Console.Error.WriteLine($"'{args[1]}' is not a difficulty. Use easy, normal, hard or impossible.");
    return 1;
}

LevelWindow.Report(library);
Console.WriteLine(PlayerView.Help);
Console.WriteLine(LevelWindow.Help);
using var window = new LevelWindow(library, scenario, difficulty);
window.Run();
return 0;
