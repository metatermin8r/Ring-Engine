# Ring Engine

@PROJECT_CONSTITUTION.md

The constitution above governs every change. If a request would break a Law,
stop and flag it.

- Build: `dotnet build src/RingEngine.slnx`
- Test: `dotnet test src/RingEngine.slnx`
- Reference on how Blam worked: `docs/knowledge-base.md` (advice, not rules)
- The scripting language: `docs/ringscript.md`
- The tag system and Lifeworker: `docs/tags.md`
- How levels run, and determinism: `docs/simulation.md`
- Characters, weapons and physics: `docs/sandbox.md`
- How characters think, see and hear: `docs/actors.md`
- Encounters, squads and the `ai_` script functions: `docs/encounters.md`
- Vehicles: `docs/vehicles.md`
- Sound, and what characters say: `docs/sound.md`
- Skeletons, clips and bringing a character in: `docs/animation.md`
- How characters find their way: `docs/navigation.md`
- Builder, the level editor: `docs/builder.md`
- A level's walls and floors, and bringing them in: `docs/levels.md`
- Determinism check: `dotnet run --project src/Tool -- check-determinism levels/demo.scenario`
- Parked decisions: `docs/open-questions.md`
- Designs decided but not built yet: `docs/decisions.md`
- What to check by hand: `docs/playtest.md`
