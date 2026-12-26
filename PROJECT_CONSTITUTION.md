# PROJECT CONSTITUTION — Ring Engine

> **Purpose of this document.** This is the permanent context file for the project.
> It is written for two readers: the developer, and any AI assistant generating code.
> Every design decision, code review, and AI-generated change must be checked against
> Part I (The Laws). When in doubt, the Laws win over convenience, performance,
> generality, and cleverness — in that order and in every other order.

---

## Part 0 — Vision

A solo, open-source, hobby game engine inspired by Bungie's Blam engine
(Halo: Combat Evolved through Halo: Reach). The goal is **not** to clone Halo.
The goal is to recreate the *architecture* that made Halo's development culture
possible, and to demonstrate it publicly (YouTube devlogs):

- A **tag system**: all game content is schema-defined, introspectable,
  cross-referencing data assets. Content is browsable like a filesystem.
- A **Builder loop**: the editor IS the engine. Encounters are placed, simulated,
  and played (Tab-to-possess) inside a live, resettable simulation.
- A **deterministic core**: fixed-tick simulation enabling saved films, rewind,
  checkpoints mid-script, and (stretch) lockstep co-op.
- A **sandbox object model**: weapons, projectiles, vehicles, and AI as engine
  primitives composed entirely from data.

Success = a CE-class sandbox (capsule-grade art is fine) with a live scenario
editor, Halo-style encounter AI, and saved-film rewind, shipped as a series of
demoable milestones.

**Anti-goals (permanently out of scope unless amended here):**
modern AAA rendering, general-purpose engine features, plugin architectures,
user-extensible type systems, cross-platform determinism, competitive
replicated-state multiplayer, mobile/console targets.

---

## Part I — The Laws (inviolable)

These are the ten architectural laws. AI assistants: if a requested change or a
generated implementation would violate a Law, STOP and flag it instead of
complying. "It would be easier to..." is never a justification.

### Law 1 — Tags and game state never mix
- **Tags** are immutable definition data loaded from disk (weapon stats, squad
  definitions, animation graphs, scenarios). **Game state** is the live
  simulation (object instances, AI actors, script execution, physics).
- The simulation may READ tags. It may never WRITE to one. Ever.
- **Editor exception.** Builder and Lifeworker may change tags, but only between
  ticks, never during one. Scenario edits happen in memory and saving writes
  them to disk. When a changed tag file is hot-reloaded, it loads as a fresh
  copy and is swapped in behind its existing references; a changed scenario or
  level geometry restarts the level but keeps camera and player position.
- Live state referencing a definition holds a *tag reference*, never a copy of
  tag fields and never a mutable view of them.
- Enforcement: tag classes live in their own assembly/namespace with no setters
  that simulation code can reach after load. A `WeaponInstance` (state) references a
  `WeaponDefinition` (tag); ammo lives on the instance, damage lives on the tag.

### Law 2 — All game state lives in the state block
- All simulation state lives in preallocated, fixed-capacity pools owned by a
  single `GameState` root. No gameplay object is allocated on the general heap
  during steady-state play.
- The entire game state must be: (a) resettable in one call, (b) serializable
  to a byte buffer in one call, (c) restorable from that buffer in one call,
  (d) checksummable in one call.
- If a new feature needs state, that state gets a pool in the block. There is
  no "just this once" static field, singleton, or loose object. Script
  execution state, AI memory, and physics state are all inside the block.
- Third-party libraries that hold simulation state (physics above all) are
  allowed only if their FULL internal state can be saved into the block's
  buffer and restored bit-exactly, proven by the Phase 0.5 test. Restoring
  poses and velocities alone does not count.

### Law 3 — Fixed tick, deterministic simulation
- The simulation advances at exactly **60 ticks/second** (LOCKED — change only
  by amending this document, and only before Phase 4 completes).
- Rendering interpolates between ticks; it never influences simulation.
- Forbidden inside simulation code: wall-clock time, `Random` without a
  state-block-owned seeded RNG, iteration over unordered collections where
  order affects outcomes, uninitialized memory reads, any dependency on frame
  rate, any dependency on whether a renderer/editor is attached.
- Determinism bar: same build + same platform + same inputs = bit-identical
  state checksums. Cross-platform determinism is a NON-goal.
- The CI determinism harness (Phase 4) is a permanent gate. A change that
  breaks it does not merge until fixed or the replay corpus is deliberately
  and explicitly re-baselined in the same commit.

### Law 4 — The object type set is closed
- Engine object types are a fixed vocabulary defined in code (initially:
  `scenery`, `crate`, `biped`, `weapon`, `projectile`, `device_machine`,
  `vehicle`, `effect_instance`; grows only via this document).
- Infinite variety comes from tags, never from new runtime type machinery.
  No plugin systems, no user-defined components, no reflection-driven behavior
  dispatch at runtime.
- New gameplay mechanic → first ask "which existing type + which new tag
  fields express this?" Adding a type is a constitutional amendment.

### Law 5 — One spawn authority
- Exactly one system (`ObjectSystem`) creates and destroys live objects. All
  spawning goes through it; it reads definitions, allocates from pools, and
  registers the result. Nothing else news-up gameplay objects.
- Consequences this must always support: instant world reset, full object
  enumeration/queries, save/load, deterministic creation order.

### Law 6 — Handles, not pointers
- Cross-object references in game state are **datum handles**: pool index +
  generation salt (Blam's datum index pattern). Dereferencing a stale handle
  fails safely and loudly in debug builds, returns null-equivalent in release.
- Raw object references may exist only within a single tick's stack scope.
  Anything stored across ticks is a handle. Handles serialize as plain
  integers — this is what makes Law 2's serialization trivial. Do not break it.

### Law 7 — One codebase, thin front-ends
- `Engine.Core` is a library containing ALL engine and simulation code.
  `Game`, `Builder`, `Lifeworker`, and `Tool` are thin executables over it.
- The editor is not a separate program that understands the game; the editor
  IS the game with editing UI attached. Any capability added to the engine is
  automatically available to all front-ends.
- Loose tag files are the dev format (all front-ends load them); compiled
  cache files are a Tool output for shipping builds (later phase, same code path).

### Law 8 — Scripts are content; the interpreter lives in the state block
- Mission logic is RingScript (the project's Lisp-style script language), compiled
  into the scenario tag. Script *source and compiled nodes* are tag data;
  script *execution state* (per-script instruction pointer, sleep timers,
  stacks) lives in the game state block.
- Therefore: checkpoints capture running scripts, resets kill them, replays
  replay them. Any scripting feature that cannot be serialized this way
  (native async/await, OS threads, callbacks into engine internals) is
  forbidden in the script runtime.
- The debug console and `editor_init` automation are the same interpreter.
  There is one script language in this project.

### Law 9 — Data contracts over authored graphs
- Where a modern engine offers a per-asset authored graph (animation
  controllers, behavior trees, material graphs), this engine offers a fixed
  engine-defined structure whose slots are filled by data:
  - Animation: one hard-coded layered model (base action + additive overlays +
    pose overlays scrubbed by simulation values). Characters supply clips into
    a fixed mode/class/slot vocabulary. No per-character state machines.
  - AI: engine-defined behavior set toggled/tuned by character-style tag data.
  - Naming conventions in source assets drive automatic slotting at import
    (Tool), Halo-JMx style.

### Law 10 — Every phase ends demoable
- A phase is not done until it produces a tagged release and something
  showable (video-shaped). When a phase drags: cut the phase's scope, never
  the demo. Determinism tests and "load every tag in the repo" tests run in CI
  from the moment they exist, forever.

---

## Part II — Locked technical decisions

| Decision | Choice | Notes |
|---|---|---|
| Language | **C#** (.NET, latest LTS) | Single language for engine + all tools. Currently .NET 10. |
| Framework | **MonoGame**, via `MonoGame.Framework.DesktopGL` (or FNA if issues) | Window, input, graphics device and sound output only. Engine code stays framework-agnostic where practical. |
| Physics | **Jolt**, via `Evergine.Bindings.JoltPhysics` pinned to `2026.12.13.42` | Passed the Phase 0.5 spike (`/spikes/physics-determinism`). Used only behind a thin wrapper in `Engine.Core`; nothing else calls the binding directly. Later versions need .NET 11. Changing the binding or its version means rerunning the spike. Vehicles: hand-rolled CE-style point-mass/spring model. |
| Shaders | **MonoGame's effect compiler**, `dotnet-mgfxc`, pinned to `3.8.6.1` in `dotnet-tools.json` | A build tool only: the engine loads the effects it compiles and never the tool. Compiled effects are committed beside their source, so neither CI nor a player needs it. For what MonoGame's built-in effects cannot draw. Its version follows MonoGame's, and changing it means compiling every effect again. |
| Editor UI | **Dear ImGui**, via `Hexa.NET.ImGui`, with `Hexa.NET.ImGuizmo` for move and rotate handles | Reflection-driven property grids = Lifeworker. |
| Pathfinding | **DotRecast**, via `DotRecast.Core`, `DotRecast.Recast` and `DotRecast.Detour` pinned to `2026.3.1` | Passed the Phase 7 spike (`/spikes/pathfinding-determinism`). Used only to bake the navmesh, on one thread, and for simple queries (nearest point, height, ray cast, distance to wall). Path search, corner finding and crowd avoidance are our own; `DotRecast.Detour.Crowd` is not sanctioned. Changing the version means rerunning the spike. Halo *semantics* (baked generation, hints as off-mesh links, obstacle thresholds) layered on top. Not sector-coalescing (see Part IV). |
| Test framework | **xUnit** | `Tests` project only: `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`. |
| Asset interchange | glTF (models/clips/levels), PNG/TGA (textures), read with `SharpGLTF.Core` and `StbImageSharp`; WAV (sounds), read by our own code | Importers only; the game never opens source files. Blender exporters in Python are the only sanctioned Python. |
| Tick rate | 60 Hz fixed | Law 3. |
| Serialization | Custom reflection-driven tag serializer; state block is manual/binary | Tag files: versioned JSON text, read and written with .NET's built-in JSON support. Bulk data (vertices, pixels) goes in a compressed `.data` file beside the tag. State block: raw and fast. |
| Repo | Single repo, single solution | `Engine.Core`, `Game`, `Builder`, `Lifeworker`, `Tool`, `Tests`. |
| License | **MIT** | |

**Sanctioned dependencies list is closed.** Adding a NuGet package or a built DLL = amend this table.

---

## Part III — IP guardrails (non-negotiable)

- Reimplement **ideas, formats-as-concepts, and behaviors** freely. They come
  from public docs, published talks (GDC/SIGGRAPH), and the Reclaimers
  Library / MCC modding documentation.
- **Never** copy code from leaked Bungie/343 source, decompiled binaries, or
  the released mod tools.
- **Never** ship, demo, or commit Bungie/343 assets (models, textures, audio,
  animations, tag data extracted from game files) — including in YouTube
  videos. Capsules, CC0 packs (Kenney/Quaternius), Mixamo, and original work only.
- Naming: do not brand the project "Halo" or "Blam". Inspired-by phrasing only.
- Do not name front-ends or languages after Bungie's own tools. Internal
  vocabulary such as `biped` and `device_machine` is fine: a cheeky homage.

---

## Part IV — Architecture reference (summary of intent)

*Concise reference so AI assistants converge on the same mental model. The
authoritative background is the design conversation that produced this file.*

- **Tag system.** Tags are attributed C# classes (`[Tag("weapon")]`,
  `[TagField]`). Reflection drives: serialization, Lifeworker property grids,
  validation, find-all-references. Tags reference tags, forming a dependency
  tree rooted at the **scenario** tag (object placements, squads, firing
  positions, script source, per-level config).
- **Game state.** One `GameState` class owning fixed pools: objects, script
  contexts, AI actors, effects, physics mirror data, seeded RNG. Supports
  `Reset()`, `Serialize(Span<byte>)`, `Deserialize(...)`, `Checksum()`.
- **RingScript.** S-expression language. Script kinds: `startup`, `dormant`,
  `continuous`, `static`. Verbs registered by engine systems
  (`ai_place`, `object_create`, `sleep`, `sleep_until`, ...). Tree-walking
  interpreter; one interpreter serves missions, console, and automation.
- **Builder loop.** Builder = Engine.Core + ImGui panels (scenario hierarchy,
  placement gizmos, console) + spawn/reset controls + **Tab-to-possess** a
  player biped. Edits mutate the scenario tag in memory; "reset" rebuilds the
  world from it; Ctrl+S writes loose tags to disk.
- **Animation.** Fixed layered runtime (Law 9): base locomotion/action clip +
  additive overlays (fire/reload) + pose overlays sampled by live values
  (aim yaw/pitch, device position 0–1, suspension). Clip import auto-slots by
  filename convention. Frame events for sounds/effects/footsteps.
- **AI.** Individual perception (vision cone, sound events, imperfect
  knowledge/last-known-position), squads + encounters authored in the
  scenario, **firing positions as destinations (not path nodes)** weighted at
  runtime, behavior core: engage-from-cover, advance, flee-on-leader-death.
  Debug overlays are a first-class deliverable.
  Encounters are CE-style: each squad belongs to an encounter, the AI fights
  within that space, and RingScript handles larger moves such as a fallback.
  Firing positions sit in named areas that squads point to, so prioritized
  Halo 3-style tasks can be added later (by amendment) without redoing levels.
- **Pathfinding.** Recast navmesh baked by Tool/Builder ("Generate
  Pathfinding" button). Jump/climb hints as off-mesh connections (rail-style
  links are a desirable extension). The baked mesh is never cut or rebuilt at
  runtime: dynamic clutter is handled via avoidance + obstacle strategies
  (ignore/vault/smash/trample thresholds). Walkable placed objects, such as
  lifts, carry their own navigation surfaces.
- **Determinism dividends (build in this order).** Instant reset →
  checkpoints (state snapshot) → saved films (input recording + replay) →
  rewind (snapshot ring + re-sim) → (stretch) lockstep co-op → (research)
  rollback. Checkpoints and rewind depend on bit-exact snapshot/restore of
  ALL state, physics included (Law 2, Phase 0.5). Saved films replayed from
  tick 0 do not.

---

## Part V — Phase roadmap

Effort assumes solo evenings/weekends with AI writing most of the code and the
developer reviewing it. Each phase lists an **exit criterion** — the phase is
done when it's true, not before, not after.

**Planning figure:** 3–4 years of calendar time to the end of Phase 9. The
per-phase ranges below are working time only; they leave out gaps between
phases, video production, and rework.

### Phase 0 — Bootstrap *(1 weekend)*
Repo, solution, CI skeleton, this document committed at root.
**Exit:** `dotnet test` runs in CI; README states vision + anti-goals.

### Phase 0.5 — Physics determinism spike *(1–2 wks; gate)*
No Phase 4 work starts before this passes. Phases 1–3 may run alongside it.
Throwaway console project. Try each candidate in the Part II Physics row, in
order, and stop at the first that passes:
1. Confirm the library exposes full-state save/restore from C#. For Jolt,
   check that JoltPhysicsSharp surfaces `SaveState`/`RestoreState`; if it
   does not, a small native shim is needed, so count that cost first.
2. Build a fixed scene from code, in a fixed order: 200 dynamic crates, a few
   constraints, one moving kinematic body.
3. Run A: 10,000 ticks uninterrupted → checksum of the full state.
4. Run B: same, but take a snapshot at tick 5,000 and keep going → must
   equal A.
5. Run C: in a fresh process, rebuild the scene, restore the tick-5,000
   snapshot, run to 10,000 → must equal A.
6. Repeat run A across 20 process launches → all identical.

Note: Jolt's snapshot covers simulation state only. Body settings (shapes,
friction, restitution) must be rebuilt from tags in the same order before a
restore, which Law 5 already requires.
**Exit:** one candidate passes steps 3–6 and the Physics row is filled in by
amendment. If only candidate (3) qualifies, Phase 9 is re-scoped in that same
amendment.
**Outcome (2026-12-17):** passed by candidate 1, Jolt, using Evergine's binding
because JoltPhysicsSharp does not expose save/restore. The candidates were: (1)
Jolt via JoltPhysicsSharp; (2) hand-rolled rigid bodies; (3) BepuPhysics v2.

### Phase 1 — RingScript interpreter *(3–6 wks)*
Parser, four script kinds, tick-based sleep scheduler, verb registry, REPL,
serialization of execution state, unit tests incl. "save mid-script, restore,
resumes correctly."
**Exit:** REPL demo; save/restore test green. *(Video 1)*

### Phase 2 — Tag system + Lifeworker *(6–10 wks)*
Basic MonoGame window with ImGui. Tag attributes, reflection serializer, tag
references, validation pass, ImGui property grid, tag browser, find-all-references. Starter tags:
`scenario`, `scenery`, `physics_settings`.
**Exit:** create/edit/save/load a tag graph entirely in Lifeworker; corrupt tag
produces a validation error, not a crash. *(Video 2)*

### Phase 3 — Renderer, Tool v1 *(6–8 wks)*
Game front-end, fly camera, flat-lit forward renderer. Tool verbs:
`import-model`, `import-bitmap` (glTF/PNG → tags).
**Exit:** a glTF imported by Tool renders in the Game front-end.

### Phase 4 — Game state + object system *(8–12 wks)*
`GameState` block, pools, datum handles, closed starter types
(`scenery`, `crate`), `ObjectSystem` spawn/despawn, scenario-driven world
build, instant reset. **CI determinism harness:** replay recorded inputs N
ticks, compare checksums; "load every tag in repo" test.
**Exit:** 1,000-tick replay is checksum-identical across 100 runs; a snapshot
taken at tick 500 and restored reaches the same tick-1,000 checksum as an
uninterrupted run; world resets from scenario data in <1 frame.

### Phase 5 — Proto-Builder *(6–8 wks)*
Builder front-end: hierarchy panel, click-place, move/rotate gizmos, RingScript
console, spawn/reset buttons, save-scenario-to-disk.
**Exit:** place crates in Builder, save, reload, reset — all without restarting
the process. *(Video 3: "the editor IS the engine" — physics crates + reset)*

### Phase 6 — Player, weapons, sandbox chain *(10–16 wks)*
Physics integration (engine chosen in Phase 0.5) with its state saved and
restored through the state block, capsule biped controller,
Tab-to-possess in Builder, tag chain `weapon → projectile → damage_effect →
effect`, grenades (deterministic bounces).
**Exit:** possess a biped in Builder, shoot a crate defined 100% in tags;
determinism harness still green with physics on. *(Video 4)*

### Phase 7 — AI *(5–8 months — flagship)*
Recast bake ("Generate Pathfinding" in Builder), perception, squads/encounters/
firing positions in scenario + Builder authoring UI, behavior core, RingScript verbs
(`ai_place` etc.), debug overlays (position weights, behavior labels,
perception cones), TTS/recorded barks.
**Exit:** two placed squads fight believably (cover, advance, flee) with zero
scripting; overlays toggleable from console. *(Video 5 — the big one)*

### Phase 8 — Animation *(10–16 wks)*
`animation_graph` tag (mode/class/slot vocabulary), layered runtime per Law 9,
pose overlays wired to aim + devices, frame events, Tool clip import with
filename auto-slotting. Mixamo + CC0 character replaces capsules (optional).
**Exit:** one character set drives biped + a `device_machine` door scrubbed by
position; swapping characters requires zero code.

### Phase 9 — Determinism party tricks *(8–12 wks)*
Checkpoints (incl. mid-script, mid-firefight), saved films (record/replay),
rewind UI (snapshot ring + re-sim), recorded-animation puppetry.
Phase 0.5 proved bit-exact physics restore, so the full scope stands.
**Exit:** record a firefight, scrub it backwards on camera. *(Video 6 — the
rewind video)*

### Phase 10 — Vehicles & world systems *(12–20 wks)*
Point-mass/spring vehicle physics, seats/enter-exit (animation modes), AI
drivers (brave), portal/cluster visibility if needed, simple baked lighting,
per-cluster sound environments.
**Exit:** drive a Warthog-alike deterministically; replay of a driving session
is identical.

### Phase 11 — Stretch horizon *(unscheduled; never promised)*
Splitscreen co-op (do this one — ~1–2 wks) → lockstep online co-op →
rollback research → in-game Forge mode → Megalo-style gametype layer →
moveable-reference-frame pathfinding ("I built a walking level") →
cache-file compilation → Blender pipeline maturity.

Lockstep co-op needs identical results on two different machines, which is a
harder bar than Law 3 sets (same build, same platform). It requires its own
spike on two different CPUs and an amendment to Law 3 before any work starts.

---

## Part VI — Working agreement with AI assistants

**The developer owns (AI advises, never decides):**
- Anything in Parts I–III; tick rate, memory layout, pool sizes, tag schema
  shape, the type vocabulary, dependency additions, phase scope changes.

**AI owns the volume (with review):**
- Serialization/reflection boilerplate, ImGui panels, importers, debug
  visualizers, unit tests, math utilities, documentation, refactors that
  preserve Laws.

**Standing instructions for AI-generated code:**
1. Before generating, check the change against the Laws; name any Law it
   touches in your summary.
2. Never introduce: static mutable state, tag writes from simulation code, heap
   allocation in per-tick paths, wall-clock reads in simulation, unordered
   iteration in simulation, new dependencies, new object types.
3. Prefer boring, explicit code over clever abstractions. This codebase
   optimizes for a solo maintainer reading it in two years.
4. Every simulation-affecting change must state: "determinism impact: none /
   re-baseline required" and why.
5. When a requirement seems to demand violating a Law, propose the
   Law-compliant alternative or escalate — do not silently comply, and do not
   silently "improve" the architecture.

---

## Part VII — Conventions

- **Naming:** tags = `snake_case` types and paths (`objects/characters/
  grunt/grunt.biped`-style); C# = standard .NET conventions; RingScript verbs =
  `snake_case` (`ai_place`, `device_set_position`).
- **Repo layout:** this file at the root, `/src` (solution), `/data` (source
  assets), `/tags` (loose tags), `/docs` (knowledge base, design notes,
  per-phase retros), `/scripts` (Blender exporters, build scripts), `/spikes`
  (throwaway experiments, outside the solution and CI; their packages are not
  sanctioned engine dependencies).
- **Acceptance tests:** the knowledge base lists candidates, scoped as follows.
  - *Keep:* save/restore, replay, running without rendering, stale handles,
    full pools, no heap allocation during ticks, sleeping scripts, AI memory.
  - *Defer until the feature exists:* lockstep, compiled cache files.
  - *Report only, never a gate:* debug vs. release checksums (Law 3 requires a
    match only within the same build).
  - *Dropped:* all host-authoritative multiplayer tests.
- **Definition-of-done per PR:** builds, tests green, determinism harness
  green (Phase 4+), no Law violations, updated docs if behavior changed.
- **Amendments to this document:** allowed, but each amendment gets a dated
  entry below with one sentence of rationale. Silence is not an amendment.

### Amendment log
- *v1.0 — initial ratification.*
- **2026-12-16 (v1.1):** Physics choice un-locked and gated behind a new
  Phase 0.5 spike, with a matching clause in Law 2. BepuPhysics v2 has no
  full-state snapshot, which conflicts with checkpoints and rewind.
- **2026-12-16 (v1.1):** Phase estimates roughly doubled (the AI phase more)
  and a 3–4 year planning figure added. The v1.0 ranges were optimistic.
- **2026-12-16 (v1.1):** Snapshot/restore check added to the Phase 4 exit, and
  Phase 9 scope made conditional on the Phase 0.5 result.
- **2026-12-16 (v1.1):** Lockstep co-op flagged as needing cross-machine
  determinism, beyond Law 3's bar.
- **2026-12-16 (v1.1):** Editor UI binding left open between ImGui.NET and
  Hexa.NET.ImGui until Phase 2.
- **2026-12-17 (v1.2):** Project named Ring Engine. Sapien, Guerilla and HSC
  became Builder, Lifeworker and RingScript, so no front-end or language
  carries the name of one of Bungie's tools.
- **2026-12-17 (v1.2):** Law 1 given an editor exception, because live editing
  needs to change tags and the v1.0 wording forbade it.
- **2026-12-17 (v1.2):** AI encounters set to CE-style with firing positions in
  named areas: the smallest model that meets the Phase 7 exit.
- **2026-12-17 (v1.2):** Runtime navmesh tile rebuilds removed and walkable
  objects given their own surfaces, to stay closer to documented Blam behavior.
- **2026-12-17 (v1.2):** Acceptance tests scoped in Part VII to match the
  anti-goals and Law 3.
- **2026-12-17 (v1.2):** MIT license chosen, and xUnit sanctioned because
  Phase 0 requires a test suite.
- **2026-12-17 (v1.2):** Repo layout corrected: this file lives at the root, as
  Phase 0 already said.
- **2026-12-17 (v1.3):** Physics locked to Jolt via Evergine's binding, which
  passed Phase 0.5; JoltPhysicsSharp does not expose state save/restore.
- **2026-12-17 (v1.3):** Phase 9 keeps its full scope, because physics state can
  be restored bit-exactly.
- **2026-12-17 (v1.3):** `/spikes` added to the repo layout, so throwaway tests
  have a home outside the engine.
- **2026-12-17 (v1.4):** Basic window setup moved from Phase 3 to Phase 2,
  because Lifeworker needs a window.
- **2026-12-17 (v1.4):** Hexa.NET.ImGui chosen over ImGui.NET, which has had no
  package release since January 2025.
- **2026-12-17 (v1.4):** Tag files set to JSON text, so git shows readable
  changes without a parser of our own.
- **2026-12-17 (v1.5):** SharpGLTF.Core and StbImageSharp sanctioned for
  importers, because reading every variation of these formats is solved work.
- **2026-12-17 (v1.5):** Bulk tag data stored in a `.data` file beside its tag,
  so tags stay readable.
- **2026-12-17 (v1.6):** Hexa.NET.ImGuizmo sanctioned for Builder's move and
  rotate handles, because good handles are fiddly and already solved.
- **2026-12-17 (v1.7):** DotRecast sanctioned for baking and simple queries,
  because it passed a determinism spike and baking is the hard part.
- **2026-12-17 (v1.7):** Path search, corner finding and crowd avoidance kept in
  our own code: DotRecast's allocate, can route through walls, or hide state.
- **2026-12-17 (v1.8):** MonoGame may also play sound, because barks need it and
  it is already there. Sound never feeds back into the simulation (Law 3).
- **2026-12-17 (v1.8):** WAV added as a source format, read by our own code, so
  that sounds need no new package.
- **2026-12-19 (v1.9):** Ptah.Core sanctioned as a built DLL for importing levels, so
  Ptah's carving and sculpting are not written a second time here.
- **2026-12-19 (v1.9):** `.ptah` added as a source format, read through Ptah.Core.
- **2026-12-19 (v1.9):** `/lib` added to the repo layout, as the home of built DLLs
  that are sanctioned dependencies.
- **2026-12-22 (v1.10):** Ptah.Core, `.ptah` and `/lib` removed: levels come in as glTF,
  which we already read, so no outside library is needed.
- **2026-12-26 (v1.11):** MonoGame's effect compiler, `dotnet-mgfxc`, sanctioned as a build
  tool, because real lights, proper shadows and Halo's fog cannot be drawn with MonoGame's
  built-in effects.

---

## Part VIII — Glossary

| Term | Meaning |
|---|---|
| **Tag** | Immutable, schema-defined content asset; the unit of all game data. |
| **Scenario** | Root tag of a level: placements, squads, firing positions, scripts. |
| **Game state** | The single resettable/serializable block holding all live simulation data. |
| **Datum handle** | Pool index + generation salt; the only legal persistent object reference. |
| **RingScript** | The project's Lisp-style mission/console scripting language. |
| **Builder** | Editor front-end: the engine with editing UI; live simulation + Tab-to-possess. |
| **Lifeworker** | Tag editor front-end: reflection-generated property UI over loose tags. |
| **Tool** | CLI importer/baker: source assets → tags; navmesh + (later) cache builds. |
| **Firing position** | Designer-placed *destination* the AI weighs for spatial behavior; not a path node. |
| **Hint** | Authored discontinuous-movement link (jump/climb) baked into pathfinding. |
| **Overlay / pose overlay** | Additive animation layer; pose overlays are scrubbed by live values, not time. |
| **Saved film** | Input recording replayed through the deterministic sim. |

---

*v1.11 — amended 2026-12-26 (v1.0 ratified [DATE]). Read Part I again before
every phase kickoff.*
