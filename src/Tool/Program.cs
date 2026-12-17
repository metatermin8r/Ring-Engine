using Engine.Core;
using Tool;

switch (args)
{
    case ["script"] or ["script", _]:
        return ScriptConsole.Run(args.Length > 1 ? args[1] : null);
    case ["import-model", ..]:
        return ImportCommand.Run(isModel: true, args.Skip(1));
    case ["import-bitmap", ..]:
        return ImportCommand.Run(isModel: false, args.Skip(1));
}

Console.WriteLine($"""
    {EngineInfo.Name} - Tool
    Usage:
      Tool script [file]                  open a RingScript console, optionally with a script file loaded
      Tool import-model <file> [tag]      turn a glTF or GLB model into tags, along with its images
      Tool import-bitmap <file> [tag]     turn a PNG or TGA image into a tag

    Files inside the data folder keep their place: data/objects/crate.glb becomes objects/crate.model.
    Importing again keeps settings you changed by hand. Add --fresh to replace them.
    """);
return args.Length == 0 ? 0 : 1;
