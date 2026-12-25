using Engine.Core;
using Tool;

switch (args)
{
    case ["script"] or ["script", _]:
        return ScriptConsole.Run(args.Length > 1 ? args[1] : null);
    case ["import-model", ..]:
        return ImportCommand.Run(ImportKind.Model, args.Skip(1));
    case ["import-weapon", ..]:
        return ImportCommand.Run(ImportKind.Weapon, args.Skip(1));
    case ["import-level", ..]:
        return ImportCommand.Run(ImportKind.Level, args.Skip(1));
    case ["import-bitmap", ..]:
        return ImportCommand.Run(ImportKind.Bitmap, args.Skip(1));
    case ["import-script", ..]:
        return ImportCommand.Run(ImportKind.Script, args.Skip(1));
    case ["import-animations", ..]:
        return ImportCommand.Run(ImportKind.Animations, args.Skip(1));
    case ["import-sound", ..]:
        return ImportCommand.Run(ImportKind.Sound, args.Skip(1));
    case ["import-dialogue", ..]:
        return ImportCommand.Run(ImportKind.Dialogue, args.Skip(1));
    case ["generate-pathfinding", ..]:
        return ImportCommand.GeneratePathfinding(args[1..]);
    case ["generate-lighting", ..]:
        return ImportCommand.GenerateLighting(args[1..]);
    case ["generate-crate-markers", ..]:
        return ImportCommand.GenerateCrateMarkers(args[1..]);
    case ["generate-jumps", ..]:
        return ImportCommand.GenerateJumps(args[1..]);
    case ["check-determinism", ..]:
        return DeterminismCommand.Check(args[1..]);
    case ["check-recordings", ..]:
        return DeterminismCommand.CheckRecordings(args[1..]);
    case ["run-level", ..]:
        return DeterminismCommand.RunOnce(args[1..]);
}

Console.WriteLine($"""
    {EngineInfo.Name} - Tool
    Usage:
      Tool script [file or level]         open a RingScript console, optionally with a script or level loaded
      Tool import-model <file> [tag]      turn a glTF or GLB model into tags, along with its images and its skeleton
      Tool import-weapon <file> [tag] [--like <weapon>]
                                          import a weapon's model and set up the rest: its grip, a weapon tag copied
                                          from the rifle or the weapon named, and first_person.glb's arm clips if it is beside it
      Tool import-level <file> [level]    turn a glTF or GLB level, exported from a level editor, into its walls and floors,
                                          and make the level if there is none
      Tool import-animations <file or folder> [tag]
                                          turn the clips in glTF or GLB files into an animation graph, slotted by name
      Tool import-bitmap <file> [tag]     turn a PNG or TGA image into a tag
      Tool import-script <file> [level]   put a RingScript file into a level
      Tool import-sound <file> [tag]      turn WAV files into a sound tag: flee_1.wav, flee_2.wav... are versions of flee
      Tool import-dialogue <folder> [tag folder]
                                          turn a folder of WAV files into sounds, and a dialogue that uses them
      Tool generate-pathfinding <level>   work out where characters can walk in a level
      Tool generate-lighting <level> [draft|final]
                                          bake the light on a level's walls and floors, from its sky
      Tool generate-crate-markers <level> mark where each kind of crate in a level can be vaulted, climbed and hidden behind
      Tool generate-jumps <level>         put jumps at a level's ledges and gaps, and work out its pathfinding again
      Tool check-determinism <level> [runs] [ticks]
                                          check that a level always plays out the same way
      Tool check-recordings <level>       play each of a level's recordings again, and say which no longer end where they did

    Files inside the data folder keep their place: data/objects/crate.glb becomes objects/crate.model.
    Importing again keeps settings you changed by hand. Add --fresh to replace them.
    Add --turn to a model and its clips if they face +Z, as most programs make them. Forward here is -Z.
    A file with clips and no skeleton is taken as rigid parts on pivots, and its parts are its bones.
    """);
return args.Length == 0 ? 0 : 1;
