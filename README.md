# Ring Engine

A solo, open-source hobby game engine in C#, inspired by the architecture of
Bungie's Blam engine (*Halo: Combat Evolved* through *Halo: Reach*). The goal
is not to clone Halo. It is to rebuild the structure that made that kind of
sandbox possible.

**Status:** early days. The mission scripting language
([RingScript](docs/ringscript.md)), the [tag system](docs/tags.md) with its
editor, model importing and a simple renderer all work. Levels
[run](docs/simulation.md) exactly the same way every time, with scripts, instant
reset and checkpoints, and can be [edited](docs/builder.md) while they run. The
physics engine (Jolt) is chosen but not connected, so there is nothing to play yet.

## Vision

- **Tags.** All game content is schema-defined, cross-referencing data that
  tools can browse and edit.
- **The editor is the engine.** Place an encounter, press Tab to play it, reset,
  repeat, all inside one live simulation.
- **Deterministic core.** A fixed 60 Hz simulation makes checkpoints, saved
  films and rewind possible.
- **Sandbox from data.** Weapons, projectiles, vehicles and AI are engine
  primitives composed entirely from tags.

## Anti-goals

Permanently out of scope:

- Modern AAA rendering
- General-purpose engine features
- Plugin architectures and user-extensible type systems
- Cross-platform determinism
- Competitive replicated-state multiplayer
- Mobile and console targets

## Building

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then run:

```
dotnet build src/RingEngine.slnx
dotnet test src/RingEngine.slnx
```

To run the demo mission script, start the console and type `:play 20`:

```
dotnet run --project src/Tool -- script data/scripts/demo.rsc
```

To run the demo level (hold the right mouse button to look, WASD to move, F5 and
F9 to save and restore a checkpoint):

```
dotnet run --project src/Game
```

To open the level editor:

```
dotnet run --project src/Builder
```

To open the tag editor:

```
dotnet run --project src/Lifeworker
```

## Layout

| Path | Contents |
|---|---|
| `src/Engine.Core` | All engine and simulation code |
| `src/Game` | Game front-end |
| `src/Builder` | Level editor: the engine with editing UI attached |
| `src/Lifeworker` | Tag editor |
| `src/Tool` | Command-line importer and baker |
| `src/Tests` | Test suite |
| `data` | Source assets |
| `tags` | Loose tag files |
| `docs` | [Knowledge base](docs/knowledge-base.md), [open questions](docs/open-questions.md) and design notes |
| `scripts` | Blender exporters and build scripts |
| `spikes` | Throwaway experiments, not part of the engine |

The design rules and roadmap are in
[PROJECT_CONSTITUTION.md](PROJECT_CONSTITUTION.md).

## License

Code is under the [MIT license](LICENSE). Ring Engine is not affiliated with or
endorsed by Bungie, Halo Studios or Microsoft, and contains none of their code
or assets.
