using Engine.Core;
using Tool;

if (args is ["script"] or ["script", _])
{
    return ScriptConsole.Run(args.Length > 1 ? args[1] : null);
}

Console.WriteLine($"""
    {EngineInfo.Name} - Tool
    Usage:
      Tool script [file]   open a RingScript console, optionally with a script file loaded
    """);
return args.Length == 0 ? 0 : 1;
