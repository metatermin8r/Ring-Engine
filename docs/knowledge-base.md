# Blam-style engine knowledge base

Dec 17, 2026 · @Colton Covert

> **Reference, not rules.** [PROJECT_CONSTITUTION.md](../PROJECT_CONSTITUTION.md) governs Ring Engine. Where a recommendation here (label D, or the build-agent rules below) differs from it, the constitution wins.

## How to use this document

This is the fact base for building an original engine in the style of Bungie’s blam engine. It records what is publicly documented about blam’s design, which game each fact applies to, and where the fact comes from.

**Scope.** Design-level facts from Bungie talks, papers and interviews, Microsoft’s official modding documentation, and community documentation. Nothing here comes from disassembly or decompiled code.

**Confidence labels.** Every fact carries one label.

| Label | Meaning | How to treat it |
| --- | --- | --- |
| P | Primary: a Bungie engineer’s own talk, paper or interview | Reliable for the game it names |
| O | Official: Microsoft’s modding documentation | Reliable for tool behaviour and authoring rules |
| C | Community documentation | Usually right; check against a second source for anything load-bearing |
| S | Secondary summary of a primary talk | Good for orientation; go to the talk before relying on a detail |
| U | Unverified recollection, no source opened | A hypothesis only; verify before use |
| D | Design recommendation for the new engine | Not a claim about blam |

**Rules for the build agent.**

1. Use blam facts as a reference for architecture and behaviour. Write all code fresh.
2. Design original schemas, file formats, type names and assets. Do not reproduce blam’s tag layouts, tag names, file formats or content, and give the engine its own name.
3. Each fact names its game. Halo 2 on the original Xbox is the best-documented generation; do not assume a Halo 2 fact holds for another game.
4. Numbers are sizing guidance from 2004-era hardware, not targets.
5. When a needed fact is missing, add it to the open questions in the last section. Do not guess.
6. When a design decision relies on a fact here, cite the section and the source link in the design note or commit message.

## Source index

These are the sources opened for this document. Later sections cite them by the short key in the first column.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| TECH2 | [The Technology of Halo 2 (slides)](https://www.jmeiners.com/shamans/papers/engine/the_tech_of_halo_2.pdf) | Chris Butcher, Bungie | Resource model, memory layout, game state, determinism | P |
| NOTES2 | [Halo engine notes](https://www.jmeiners.com/shamans/papers/engine/haloengine.pdf) | Unsigned; content matches TECH2 in more detail | Same topics, plus import pipeline, cache building, datum arrays, save games | P |
| TAGS | [Bungie content management paper](https://www.jmeiners.com/shamans/papers/engine/bungie_content_management.pdf) | Matthew Noguchi, Bungie | Tag system, reload, cache files, drawbacks | P |
| AI2 | [Handling Complexity in the Halo 2 AI](https://gamedeveloper.com/programming/gdc-2005-proceeding-handling-complexity-in-the-i-halo-2-i-ai) | Damian Isla, GDC 2005 | Per-character behaviour graph, memory model, designer control | P |
| AI3 | [Building a Better Battle: the Halo 3 AI objectives system (slides)](https://web.cs.wpi.edu/~rich/courses/imgd4000-d09/lectures/halo3.pdf) | Damian Isla, Bungie | Encounter-level task assignment | P |
| AIRETRO | [Bungie on eight years of Halo AI](https://gamedeveloper.com/game-platforms/in-depth-bungie-on-eight-years-of-i-halo-i-ai) | Game Developer report on an Isla talk, 2008 | AI design goals across Halo 1 to 3 | S |
| FILMS | [Saved films and AI behaviour interview](https://halo.bungie.org/misc/kamikazegrunts.html) | Max Dyckhoff, Bungie, interviewed by halo.bungie.org | Replays, determinism, AI randomness | P |
| NET12 | [Halo networking interview](https://electronics.howstuffworks.com/halo-network.htm) | Chris Butcher, interviewed by HowStuffWorks | Halo 1 lockstep, Halo 2 client-server | P |
| NETR-A | [GDC session summary: Halo networking](https://wolfire-blog.appspot.com/2011/03/GDC-Session-Summary-Halo-networking) | Wolfire blog, on David Aldridge’s GDC 2011 talk | Reach netcode overview | S |
| NETR-B | [Halo: Reach netcode deep dive](https://edgegap.com/blog/game-backend-deep-dive-halo-reach-netcode-host-migration) | Edgegap, on the same Aldridge talk | Reach protocols, bandwidth, latency hiding | S |
| PUBS | [Bungie publications archive (mirror)](https://bnetarchive.elaztek.com/Inside/publications.html) | Bungie, mirrored by Elaztek | Index of 24 Bungie talks, including lighting, animation, audio and effects | P |
| H2PATH | [Halo 2 AI pathfinding design note](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/ai/aipathfinding) | Microsoft Learn, MCC modding docs | Sectors, links, hints | O |
| H2AI | [Halo 2 AI overview](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/ai/aioverview) | Microsoft Learn | Hints, obstacle handling, formations, flocks | O |
| HS3 | [HaloScript overview (Halo 3)](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/individual/haloscriptoverview) | Microsoft Learn | Script language, script types, threading | O |
| H3QS | [Halo 3 modding quick start](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/quickstart/quickstartoverview) | Microsoft Learn | Tool roles, tag-loading game build | O |
| TOOLS | [Tools overview for MCC](https://learn.microsoft.com/en-us/halo-master-chief-collection/general/overview-tools) | Microsoft Learn | Which kits exist and how to get them | O |
| C20 | [Reclaimers Library](https://c20.reclaimers.net) ([scenario tag page](https://c20.reclaimers.net/h1/tags/scenario/), [repo](https://github.com/Sigmmma/c20)) | Halo modding community | Halo CE engine and tag documentation | C |
| MAPCE | [Halo: Combat Evolved map structure](https://gist.github.com/SnowyMouse/39168bddd597549038a35d78aee39513) | Snowy Mouse | Halo CE cache file layout | C |
| RECAST | [Recast Navigation](https://github.com/recastnavigation/recastnavigation) | Open source, zlib licence | Navigation mesh generation and pathfinding | D |
| EULA | [Mod tools licence terms](https://store.steampowered.com//eula/1695794_eula_0) | Microsoft | What the official kits may be used for | O |
| BLAMITE | [Blamite FAQ](https://elaztek.com/projects/blamite/faq/) | Elaztek Studios | A prior from-scratch engine in this style | C |

Talks listed in PUBS but not opened for this document: Hao Chen on Halo 3 lighting and materials, Yaohua Hu on lightmap compression, Mat Noguchi on running Halo 3 without a hard drive and on ten years of the tag system, Max Dyckhoff’s two Halo 3 AI talks, and the Reach animation and effects talks. Read each before building the matching subsystem.

## Lineage and engine generations

Blam is one continuously evolved codebase, so its architecture is older than Halo and its details differ by game.

- The Halo 2 engine descends directly from Bungie’s 1992 Pathways into Darkness engine, through Marathon and Myth. Little code survived beyond maths routines and the overall architecture. \[P, NOTES2\]
- Over that time the engine’s centre moved from a player-driven renderer to a world simulation. \[P, NOTES2\]
- Halo 2 was about 1.5 million lines in 3,624 files, mostly C with some C++ and very little assembly. \[P, TECH2, NOTES2\]
- The name “blam” is the community’s name for the engine, taken from the first game’s codename. \[C, BLAMITE\]

| Game | Architectural change worth knowing | Label |
| --- | --- | --- |
| Halo: Combat Evolved (2001) | Deterministic lockstep networking over LAN; pathfinding directly on collision surfaces; cache file built for one fixed address | P (NET12), O (H2PATH), C (MAPCE) |
| Halo 2 (2004) | Havok physics; client-server networking with prediction; sector-based navigation; behaviour graph AI; zoned cache files with shared resources | P (TECH2, NOTES2, AI2, NET12), O (H2PATH) |
| Halo 3 (2007) | Encounter objectives system; saved films built on determinism; campaign co-op on the same mechanism | P (AI3, FILMS) |
| Halo: Reach (2010) | Netcode reworked for bandwidth; replay-based network profiler | S (NETR-A, NETR-B) |
| Halo 4 and the Master Chief Collection | 343 Industries continues the codebase; official mod tools ship for the MCC games | O (TOOLS), U for details |
| Halo 5 and later | Script layer moved off HaloScript; later titles use a different engine | U |

**Guidance.** Model the new engine on the Halo 2 to Halo 3 design, since that is where primary documentation is densest. Use Halo CE as the reference for minimum viable scope. \[D\]

## Core architecture principles

Ten rules explain most of blam’s structure. All are stated for Halo 2 in TECH2 and NOTES2 unless marked otherwise.

| # | Principle | What it buys | Label |
| --- | --- | --- | --- |
| 1 | One content model. Nearly all data is a tag; in Halo 2 the exceptions were loading screens and fonts. | One load path, so tools and processes are uniform | P |
| 2 | Tag definitions are declared once in code and are introspectable. | Serialisation, editor UI and analysis tools come for free | P (also TAGS) |
| 3 | Runtime data falls into three classes: global application state, deterministic game state, and a non-deterministic world view. | A clear line between simulation and presentation | P |
| 4 | The world view reads game state and never feeds back into it. Game state does not depend on rendering, file I/O, frame rate or cache contents. | Replays, lockstep co-op, reproducible bugs | P |
| 5 | Memory is bounded. Systems reserve fixed pools at startup or level load, and gameplay does no general heap allocation. | Failures are isolated to one system and are testable | P |
| 6 | Code holds handles, not pointers, both to tags and to simulation objects. | Tags can be reloaded live; stale references are caught | P |
| 7 | The saved-game layout is the in-memory layout. | Saving and loading are close to a single block copy | P |
| 8 | Content is edited while running on the target hardware. About 75% of Halo 2 content was authored that way. | Short iteration loop for designers and artists | P |
| 9 | Two content forms: loose tags for development, one compiled cache per level for profiling and shipping. | Fast edits in development, fast loads when shipped | P |
| 10 | Debug and shipping builds share data layouts. | Fewer bugs that only appear in shipping builds | P |

**Costs Bungie reported.** Weak versioning of tag layouts, tag files that are unreadable without the exact matching definition, tag definitions written by hand, and a physics middleware that did not fit the memory or determinism model. \[P, NOTES2, TAGS\]

**Guidance.** Adopt rules 1 to 7 from the first commit, because they are hard to retrofit. Fix the reported costs in the new design: version every schema, generate definitions from one source, and choose or write physics that can live inside game state. \[D\]

## Content system: tags

A tag is one typed asset: a binary file on disk that maps to one struct in memory, described by a schema the engine can inspect at runtime.

**Structure.**

- A tag is addressed by a path plus a type, in one rooted hierarchy. \[P, TECH2\]
- A tag’s body is a tree of variable-length arrays of fixed-size elements. Elements are built from atomic fields: integers, reals, strings, string identifiers, flags, vectors and quaternions. \[P, TECH2, TAGS\]
- An array (“block”) is resizable, has a declared maximum count, and can nest. \[P, TAGS\]
- A reference field is a typed persistent pointer to another tag. It may accept one type or several, is resolved at load, and falls back to a placeholder asset when the target is missing. \[P, TAGS\]
- Raw binary payloads such as sample data can live inside a tag. \[P, NOTES2\]
- The schema for a tag type is called a tag group. Halo 2 had about 130 types and about 39,000 tags totalling 11.6 GB; one level pulled in about 8,000. \[P, TECH2\]

**How the schema is used.**

- Definitions were written with macros that describe a C struct field by field. That gives introspection for serialisation, byte swapping and editor forms, but is not general runtime type information. \[P, TECH2\]
- The tag editor builds its forms by walking the field list, so new tag types need no editor work. \[P, TAGS\]
- Generic code can load, save and analyse any tag with no per-type code. \[P, TAGS\]
- A dependency database built from all references finds dangling references and supports moving or cloning whole tag hierarchies. \[P, TAGS\]

**Loading a level.**

- Only two tags are loaded explicitly: a global settings tag and the level’s root tag. Everything else arrives by following references. \[P, TAGS, NOTES2\]
- Each tag loads once. Fields are bounds-checked so that a corrupt tag cannot crash the game. \[P, NOTES2\]
- There are two load modes. The editing mode keeps the on-disk layout. The gameplay mode also initialises runtime-only fields and converts name strings to 32-bit identifiers. \[P, NOTES2\]
- After its dependencies load, a tag runs type-specific post-processing. This may restructure the tag and may read its dependencies, for example to compute a bounding radius. \[P, NOTES2\]

**Problems Bungie reported.**

- Hand-written definitions are error-prone, and a file cannot be read without the exactly matching definition. \[P, NOTES2, TAGS\]
- Versioning meant keeping copies of old structs and writing conversions by hand. \[P, NOTES2\]
- Programmers generated the editor UI, so designers could not annotate fields. \[P, NOTES2\]
- Hidden dependencies between tags at runtime caused far more reloading than needed. \[P, TAGS\]
- A tag does not record which source file it was imported from, so batch re-export is impossible. \[P, NOTES2\]

**Guidance.** Generate struct, serialiser and editor metadata from one schema file per type. Store a schema version and a hash in every file, and make upgrades declarative. Record the source file path and import settings inside each tag. Keep units, ranges and help text in the schema so the editor can show them. \[D\]

## Build pipeline, cache files and reload

Content flows from authoring tools to loose tags, and from loose tags to one compiled cache per level. Development runs on the first form and shipping on the second.

**Import (source to tag).**

- Exporter plugins in the art packages only walk the scene and write plain intermediate files. All real processing lives in the engine codebase’s importers. \[P, NOTES2\]
- Intermediate files map to tag paths one-to-one by name and directory. \[P, NOTES2\]
- Importers do heavy work such as building spatial partitions and triangle strips, but keep the result platform-independent. \[P, NOTES2\]
- Re-importing over an existing tag keeps hand-edited settings stored in that tag. \[P, NOTES2\]
- A command-line tool does imports and builds, a forms-based editor edits tags, and a 3D editor places level content. A special game build loads loose tags directly. \[O, H3QS\]

**Live reload.**

- Any tag can be reloaded while the game runs. The engine builds a new copy, frees the old one and repoints the handle. \[P, NOTES2\]
- Systems get a callback and must revalidate anything they cached from the old copy. \[P, NOTES2\]
- Changing the level geometry or the root level tag restarts the level but keeps the camera and player position. \[P, NOTES2\]
- On PC the engine watches the tag folder. For the console, a sync tool copied only changed tags; an edit appeared in about 3 to 5 seconds. \[P, TECH2, TAGS\]
- Level geometry, lightmaps and animation were the exceptions to live editing. \[P, NOTES2\]

**Compiled cache (Halo 2).**

- A command-line build loads the level exactly as the game would, strips debug data, and drops unused sounds, animations and variants. \[P, NOTES2\]
- The output has four parts: global tag data at a fixed virtual address; one buffer per loading zone, placed after the globals with only one resident at a time; a paged store for textures, sounds, geometry and animation; and debug data that shipping builds never load. \[P, NOTES2\]
- Because the buffers load at known addresses, no pointer fix-up is needed. Level load is two reads, 6 to 8 MB of globals and 2 to 5 MB for the first zone. \[P, NOTES2\]
- Uncompressed size was 180 to 270 MB for a campaign level and 50 to 80 MB for multiplayer. \[P, TECH2\]
- Caches can depend on shared caches. Identical resource blocks are detected by checksum and replaced with references, which cut one campaign level from over 700 MB to about 250 MB. \[P, NOTES2\]
- Building one cache needed about 1 GB of memory and several minutes, so a build farm produced them. \[P, NOTES2\]

**Compiled cache (Halo CE).**

- The file is a fixed-size header, then level geometry and model data, then the tag data with a tag table. \[C, MAPCE\]
- Pointers inside the tag data are absolute addresses, valid once the data is loaded at the platform’s base address. \[C, MAPCE\]
- Only one level-geometry chunk is loaded at a time. \[C, MAPCE\]
- The PC ports added shared resource files for textures, sounds and strings. \[C, MAPCE\]

**Streaming and paging (Halo 2).**

- The next level’s cache was copied from disc to the hard drive in the background during play. \[P, NOTES2\]
- Paged resources had fixed memory budgets on a 64 MB console: animation 3 to 4 MB, sound 3 MB, geometry about 7 MB, and textures whatever remained, typically 17 to 21 MB. \[P, TECH2\]
- Game state may block waiting for animation data, because animation affects simulation. All other paged data is treated as non-deterministic presentation. \[P, NOTES2\]

**Guidance.** Build the loose-tag path and hot reload first, and add the cache compiler once the schema has settled. Use relative offsets or a relocation table instead of fixed load addresses, since modern operating systems randomise address space. Keep the rule that the cache build runs the real loader. \[D\]

## Memory model and game state

All simulation data lives in one fixed buffer made of fixed-capacity pools, and everything in it is addressed by a checked handle. All facts here are for Halo 2 from TECH2 and NOTES2. \[P\]

**Allocation rules.**

- Each system reserves its memory at startup or at level load, in a fixed order. There are no global constructors.
- Gameplay performs no general heap allocation. Every allocation comes from a fixed-capacity array or a pool allocator, so every failure case is bounded.
- Systems have separate memory compartments, so one system running out cannot corrupt another.

**Fixed-capacity arrays (“datum arrays”).**

- An array has a constant number of slots. Each slot carries a small header holding a generation value (“salt”).
- Allocation takes the first free slot, which keeps live data packed together. New slots are zero-filled.
- Debug builds fill freed slots with a known pattern and check it on the next allocation. Unused slots can be write-protected.
- A handle is 32 bits: a 16-bit slot index and a 16-bit salt. One reserved value means “none”.
- A strong lookup asserts that the index is in range and the salt matches, and otherwise compiles down to an array offset. A weak lookup returns nothing if the slot was freed or reused. An unchecked lookup exists only for data arriving from disk or network.
- Arrays can be iterated. Raw pointers to elements are only short-lived local caches.
- This design catches use-after-free, uninitialised references, corrupted references and overruns.

**Game state buffer.**

- Game state was about 4 MB, allocated sequentially from one buffer that always sits at the same virtual address on a given platform.
- It holds players, objects, physics state, AI, scripting and the state that tracks playing sounds.
- Some presentation-side state that must survive a save, such as camera and HUD state, is stored alongside it.

**Saving and loading.**

- A save writes the buffer as one chunk, in under a second even synchronously.
- A load checks a checksum, version and level identity, reads the chunk over live memory, then runs fix-up steps that reconnect players to controllers and reset sound, I/O and networking.
- A save stays loadable across debug and release builds, and across versions, as long as structures, load order and content are unchanged. That makes saves a debugging tool.
- The engine kept rolling snapshots of game state at short and long intervals to reproduce crashes.

**Physics middleware exception.**

- Havok could allocate unpredictably within a step, so it had a fixed reserve with overflow tiers borrowed from rendering and then from the texture cache.
- Most Havok state was kept out of game state and rebuilt from it on every load. Because saving also rebuilt it, saving could change later world events.

**Guidance.**

- Use 64-bit handles or 32-bit index plus 32-bit generation if pool sizes may exceed 65,536. \[D\]
- Do not rely on a fixed base address. Store handles and offsets only, never raw pointers, inside game state so the buffer is position-independent. \[D\]
- Keep the physics state inside game state so that saving has no side effects. \[D\]
- Keep rolling snapshots from day one; they make determinism bugs reproducible. \[D\]

## Main loop, fixed tick and determinism

The simulation advances in fixed steps and its result depends only on the previous game state plus player input.

**Tick.**

- Halo 1 ran 30 simulation ticks per second, one tick for every two screen refreshes. \[P, NET12\]
- Script timing in Halo 3 is still counted in ticks at 30 per second. \[O, HS3\]
- Halo 2’s AI was built to update at 30 Hz or better. \[P, AI2\]
- The order in which systems update inside a tick is not described in any source opened here. \[open question\]

**What determinism means in blam.**

- The same starting state and the same player inputs give the same game state, run after run. \[P, NOTES2\]
- Everything in the simulation is covered: every enemy, projectile and physics object. \[P, FILMS\]
- A random seed is fixed at game start. Code runs in a fixed order and draws random numbers in the same sequence, so outcomes repeat. \[P, FILMS\]
- It holds largely across builds and platforms, with small floating-point differences from optimisation. \[P, NOTES2\]

**Rules that keep it true.**

- No debug-only branches or fields inside game state. Debug data goes in separate non-deterministic arrays. \[P, NOTES2\]
- Level-of-detail choices that affect simulation, such as animation detail, must ignore the local camera and consider every player. \[P, NOTES2\]
- Interface state and simulation state are fully separate. \[P, NOTES2\]
- Game state never depends on whether presentation data has been paged in. \[P, NOTES2\]
- The usual sources of divergence are data shared across threads, stray memory writes and uninitialised data. \[P, FILMS\]

**What it is used for.**

- Halo 1 multiplayer over LAN. \[P, NET12\]
- Networked co-op for Halo 2, which was unfinished when the notes were written. \[P, NOTES2\]
- Halo 3 saved films and campaign co-op, which share one mechanism. \[P, FILMS\]
- Loading a save from a shipping build into a debug build to chase release-only bugs. \[P, NOTES2\]

**Guidance.**

- Structure the frame as: gather input, run zero or more fixed ticks, then render an interpolated view. Never let render timing reach the tick. \[D\]
- Pick the tick rate up front and express all tuning in seconds, converting at load, so the rate can change later. \[D\]
- For cross-platform determinism, avoid fast-math compiler flags and platform maths library calls inside the tick, or use fixed-point for simulation maths. \[D\]
- Hash game state every tick in test builds and compare against a recorded run. \[D\]

## Object system

The object system is the least documented part of blam in primary sources. Treat most of this section as hypotheses to confirm against C20 before relying on it.

**Sourced facts.**

- Objects are game state, alongside players, physics, AI and scripting. \[P, TECH2\]
- A Halo CE level places objects by category: scenery, characters, vehicles, equipment, weapons, machines, controls, light fixtures and sound emitters. \[C, C20\]
- Each category has a palette of definition tags in the level’s root tag. A placed instance stores a palette index, a position, a rotation and flags. \[C, C20\]
- Scenery is static. Machines such as lifts and moving platforms move, and AI can path across them. \[O, H2AI\]
- Loose props were static in Halo 1 and physically simulated from Halo 2 on, which created new pathfinding problems. \[S, AIRETRO\]
- A Halo 2 object definition is split across separate tags for the visual model, the collision model, the physics model and the animation set. \[P, TECH2, by tag type names\]
- Script commands create and destroy named objects, read their health, and test which objects are inside a named volume. \[O, HS3\]

**Unverified recollections.**

- Object types form a shallow inheritance tree: a base object; units (characters and vehicles); items (weapons and equipment); devices (machines, controls, lights); scenery; projectiles. \[U\]
- A runtime object is a small record holding a handle to its definition tag, its transform, parent and child attachment links, and per-type state. \[U\]
- Named attachment points on models (“markers”) locate effects, seats and held weapons. \[U; marker-based hints are confirmed in H2AI\]
- Definitions expose a few numeric outputs per object, driven by state such as health or speed, that shaders, sounds and effects can read. \[U\]
- Damage is described by its own definition tags and resolved against per-material modifiers. \[U\]

**Guidance.**

- Keep the split between an immutable definition (a tag) and a small mutable instance (in a game-state pool). \[D\]
- Prefer composition over the inheritance tree: an instance owns optional components such as health, seat set, weapon state and device state, each in its own pool. \[D\]
- Keep the palette-and-index placement scheme; it makes level files small and swaps easy. \[D\]
- Route every cross-system reference through handles so that deleting an object can never leave a dangling pointer. \[D\]

## Level structure, collision and navigation

A level is one root tag that references static world geometry in chunks, places everything else on top, and carries the navigation data AI needs.

**Level root.**

- The root tag defines placed objects, AI encounters, spawn points, scripts, cinematics and named trigger volumes, and references one or more static-geometry tags. \[C, C20\]
- Building a level pulls in most other tags through the root’s references. \[C, C20\]
- Halo CE levels can be split into child levels that are merged into the parent at build time. \[C, C20\]

**Static geometry.**

- Static geometry is preprocessed at import into a binary space partition, which is slow: 15 to 30 minutes per level in Halo 2’s debug importer. \[P, NOTES2\]
- Halo CE keeps only one geometry chunk loaded at a time. The level root lists the chunks, and switches are usually hidden in connecting corridors. \[C, MAPCE\]
- Halo 2 groups content into loading zones with one zone’s buffer resident at a time. Zone switches were near-instant. \[P, NOTES2\]
- Lighting for static geometry is precomputed, and was too slow to be part of live editing. \[P, NOTES2\]
- How visibility is computed (portals, clusters or otherwise) is not covered by any source opened here. \[open question\]

**Navigation data.**

- Halo 1 pathfinds directly on the walkable surfaces of the collision geometry. \[O, H2PATH\]
- Halo 2 merges those surfaces into sectors: convex walkable regions inside which simple steering is enough to get between any two points. Sectors may include uneven ground. \[O, H2PATH\]
- Sectors are produced by greedily merging neighbouring collision surfaces until no merge remains. Walkable and unwalkable surfaces never merge, and neither do breakable and unbreakable ones. \[O, H2PATH\]
- Walkable objects placed in the level produce sectors by the same rules. \[O, H2PATH\]
- Sectors join through links along shared edges. Special links carry a behaviour, for example lifts, ladders, jumps, climbs, vaults and crawls. \[O, H2PATH\]
- A special link stores a short scripted sequence of primitive actions, such as walk to a point, face a direction, play an animation and wait. \[O, H2PATH\]
- The path search is A\*. \[O, H2PATH\]
- Flying units use a separate waypoint network. \[U, from a slide deck that could not be opened\]

**Designer hints.**

- A jump hint is a pair of parallel rails; a point on the take-off rail maps to the matching point on the landing rail. \[O, H2AI\]
- A climb hint is point-to-point and needs a vertical wall between two floor levels. \[O, H2AI\]
- Hints can be authored on an object’s model as named markers, so that every placed copy brings its hints with it. \[O, H2AI\]
- Vehicles create temporary links in vehicle-relative space, which become invalid if the vehicle overturns. \[O, H2PATH\]
- AI handles obstacles in two tiers. Cheap responses such as vaulting or smashing through are used freely; expensive ones such as destroying or climbing an obstacle are a last resort. \[O, H2AI\]

**Guidance.**

- Generate navigation with Recast: rasterise level triangles into a voxel heightfield, filter out spans a character cannot stand on, partition the remainder into regions, and extract polygons. Use Detour for path queries and tiled meshes. \[D, RECAST\]
- Represent jumps, climbs and lifts as off-mesh links that carry a small action sequence, following the Halo 2 design. \[D\]
- Let dynamic props cut temporary holes in the mesh, since moving props were the hard case Bungie reported. \[D\]
- Use a modern bounding-volume hierarchy for collision in place of a binary space partition, unless import-time convex decomposition is needed for another reason. \[D\]

## Scripting

Blam’s mission scripting is a small Lisp-style language with cooperative threads, stored in the level root and evaluated inside game state.

**Language.**

- Every statement is a parenthesised prefix expression. \[O, HS3\]
- Value types include booleans, 16-bit and 32-bit integers, reals, strings and handles to game objects. \[O, HS3; C, C20\]
- Variables are global only. There are no locals. \[O, HS3\]
- Control flow is a conditional, a sequence form, and a form that runs its branches in random order. \[O, HS3\]
- The developer console evaluates the same expressions, and engine settings are exposed as script globals. \[O, HS3\]
- A console command writes out the full reference of available script functions. \[O, HS3, H3QS\]

**Script kinds.**

| Kind | Behaviour | Label |
| --- | --- | --- |
| Startup | Runs once when the mission starts; usually wakes others | O (HS3) |
| Dormant | Idle until woken; then runs once as its own thread | O (HS3) |
| Continuous | Runs its body repeatedly | O (HS3) |
| Static | A callable function with arguments and a return value; blocks the caller | O (HS3) |
| Command script | Runs on an individual AI character and can direct its movement and actions | O (HS3) |
| Stub | A placeholder declaration that another script file can fill in | C (C20) for the kind; U for the purpose |

**Threads and time.**

- A script pauses for a number of ticks, at 30 ticks per second. \[O, HS3\]
- A script can wait for a condition, re-tested every 30 ticks by default, with an optional test interval and timeout. \[O, HS3\]
- Waking a dormant script does not block the caller. \[O, HS3\]
- A command script ends when it finishes, when another replaces it, or when a registered abort condition fires, such as the character entering combat or taking damage. \[O, HS3\]

**Storage (Halo CE).**

- The level root keeps the original source text and the compiled form. \[C, C20\]
- The compiled form is a flat array of syntax nodes, a string table, a table of globals, a table of tag references and a table of scripts. Each script entry holds a name, kind, return type and root node index. \[C, C20\]
- Limits in the original kit were in the hundreds for scripts and globals and about 19,000 syntax nodes. The remastered kit raised them. \[C, C20\]

**Ties to other systems.**

- Script state is part of game state, so scripts save, load and replay with everything else. \[P, TECH2\]
- Halo 3 encounter tasks use script fragments as their activation conditions. \[P, AI3\]
- Scripts can start AI formations and cancel them when the squad notices an enemy. \[O, H2AI\]
- Isla reported that the objectives system and the script system interacted awkwardly. \[P, AI3\]

**Guidance.**

- Compile scripts to a flat node or bytecode array stored with the level, and keep all interpreter state in a game-state pool. \[D\]
- Keep cooperative threads with sleep and wait-until; they match how mission logic is written. \[D\]
- Add local variables and typed handles, which the original lacked. \[D\]
- Register engine functions in one table that drives the compiler, the console and the generated reference. \[D\]
- Forbid script access to anything outside game state, or scripts will break determinism. \[D\]

## AI

Halo’s AI has three layers: a per-character decision graph, a per-character model of what it believes about the world, and an encounter layer that assigns squads to territory.

**Design goals.**

- Encounters are built around a short repeatable loop in which the player enters a space, plans and executes. \[S, AIRETRO\]
- Three principles drive the AI: enemies hold territory, enemies have limited and fallible knowledge, and enemies are satisfying to fight. \[S, AIRETRO\]
- Territory supports the recharging-shield design, because the player needs places that are predictably safe. \[S, AIRETRO\]
- Randomness is used sparingly, mainly for large state changes, so that enemies react predictably to what the player does. \[P, FILMS\]

**Layer 1: per-character decisions (Halo 2).** \[P, AI2\]

- Behaviours form a directed acyclic graph, a hierarchical state machine in which one behaviour may appear in several places. The core graph had about 50 behaviours.
- Inner nodes choose among children; leaves do the work.
- Children usually compete on a yes-or-no relevance test in priority order, and a higher-priority sibling can interrupt. Other schemes are sequential, looping sequential, random among relevant children, and run-once.
- Numeric scoring was tried and dropped, because tuning weights did not scale.
- An impulse is a lightweight trigger placed in the graph that redirects to a full behaviour when it wins.
- Each behaviour carries a bit mask of the conditions it applies to, such as vehicle role or alertness. A mismatch skips it before any relevance test, which prunes whole branches cheaply.
- An event can insert a temporary behaviour into a character’s graph for a second or two, so reactions still respect higher priorities.
- Character types add custom behaviours at load time, which gives each type its personality.
- Tuning values live in per-character definition files grouped into blocks. A missing block is inherited from a parent definition, up to a generic root.
- Per-character working memory is pooled by graph depth instead of allocated per behaviour, cutting it from roughly 192 KB to about 25 KB.

**Layer 2: knowledge.**

- Each character keeps its own record of every target it knows of, updated only through perception. The record can be wrong, so characters can be fooled. \[P, AI2\]
- The most useful error is assuming a target is still where it was last seen. \[S, AIRETRO\]
- Halo 3 attached interaction knowledge to objects and places, so that a character thrown from a vehicle stays to recover it. \[S, AIRETRO\]
- Perception ray casts and pathfinding stayed the dominant AI costs across all three games. \[S, AIRETRO\]

**Layer 3: encounters.**

- Halo CE groups characters into encounters containing squads, firing positions and scripted command lists. \[C, C20\]
- Firing positions are discrete authored points that spatial behaviours choose among. \[P, AI2\]
- In Halo 2, designers gave squads orders: a set of firing positions, flags such as rules of engagement, and explicit triggers to move to the next order. \[P, AI2\]
- That approach scaled badly, since transitions grow roughly with the square of the number of states. \[P, AI3\]
- Halo 3 replaced it with a tree of prioritised tasks. Each task has a priority, an activation condition and a capacity. Squads enter at the root and are distributed to the most important active tasks, moving as tasks switch on and off. \[P, AI3\]
- Assignment is greedy: repeatedly give the cheapest feasible squad-and-task pair, where cost weighs travel distance, coordination, balance and closeness to the player. \[P, AI3\]
- Tasks can be filtered by unit kind, latched on or off, or exhausted by casualties. \[P, AI3\]
- Reported weaknesses: designers needed training, a squad was sometimes the wrong unit to assign, and a poor cost function made the AI look foolish. \[P, AI3\]

**Other behaviours.**

- Styles are approved lists of allowed and disallowed behaviours that a designer can apply to a squad. \[P, AI2\]
- Formations are scripted and usually break when the group notices an enemy. \[O, H2AI\]
- Ambient creatures are simple flocks confined to a designer-placed volume, with no perception. \[O, H2AI\]

**Guidance.**

- Build layer 1 as a priority-ordered behaviour tree with yes-or-no relevance, condition masks and temporary event-driven insertions. \[D\]
- Build layer 2 before tuning combat, because fallible knowledge is what makes stealth and flanking work. \[D\]
- Use the Halo 3 task tree for layer 3 from the start, and skip the Halo 2 orders model. \[D\]
- Keep all AI state in game-state pools and draw randomness only from the simulation’s seeded generator. \[D\]
- Read the two Dyckhoff talks listed in PUBS before finalising layers 1 and 2. \[D\]

## Networking, replays and co-op

Blam uses two unrelated networking models: input-only lockstep where every machine runs the full simulation, and host-authoritative replication with client prediction for competitive play.

**Model A: synchronous lockstep.**

- Halo 1 LAN play sent only player inputs each tick, and every console ran the same deterministic simulation. \[P, NET12\]
- Any non-deterministic code, or any local-only effect leaking into the simulation, makes the machines diverge. \[P, NET12\]
- It suited a LAN but not the internet, because every action waits on the round trip. \[P, NET12\]
- Networked co-op for Halo 2 was being built the same way but was unfinished when the notes were written. \[P, NOTES2\]
- Halo 3 saved films record a starting random seed plus the stream of player inputs, and playback re-runs the simulation. \[P, FILMS\]
- Co-op and saved films have the same requirements, so getting one working largely delivers the other. \[P, FILMS\]

**Model B: host authority with prediction (Halo 2).** \[P, NET12\]

- One machine is the sole authority. Only it creates objects that affect the world and resolves damage and kills.
- Clients simulate the world locally so that their own movement and firing respond at once, then accept the host’s result a little later.
- Clients send higher-level state and events, not raw button presses.
- Lasting object state is always delivered eventually, in priority order based on distance, relevance and activity. One-off events may be dropped under load.
- Every client holds full world state, so when the host leaves, play pauses, a new host is chosen and the game continues.

**Model B refined (Halo: Reach).** \[S, NETR-A, NETR-B\]

- The transport is custom, on UDP, following the Tribes networking model.
- There are three kinds of traffic. State data is eventually consistent, and only the newest value matters. Events are sent without a delivery guarantee and explain why something happened. Control data is compressed player input relayed through the host and used for prediction.
- Each object gets a per-client priority from distance, on-screen presence, threat and recent interaction. Packets fill in priority order, so low-priority objects simply update less often.
- Shots are reported relative to the target, and the host checks for a clear line of fire.
- For a thrown grenade, the client plays the throw animation at once, and the grenade itself appears only after the host confirms.
- Several large bandwidth savings came from design changes, such as no longer synchronising ragdolls after death.
- Reported figures: 16-player games at about 250 kbps of host upload, a 10 Hz minimum packet rate, and tolerable latency of roughly 100 to 200 ms at close range.
- A network profiler was built into the replay system, recording per-tick packets and priority decisions for later inspection. Testers could mark the moment they felt lag.

**Guidance.**

- Build Model A first. It needs only input capture and a deterministic tick, and it gives replays, co-op and a regression harness at once. \[D\]
- Treat Model B as a separate project layered on the same simulation. Decide early whether hosts are players or dedicated servers, since host migration is costly. \[D\]
- Put the replay recorder and a state-hash comparison in every test build, so a divergence is reported on the tick it happens. \[D\]
- Read the original Aldridge talk before designing Model B; this section relies on two second-hand summaries. \[D\]

## Rendering, lighting, animation, audio and effects

These systems sit in the non-deterministic world view: they read game state and never write it. The sources opened for this document say little about their internals, so this section mostly points to the talks to read.

**Sourced facts.**

- Rendering, sound playback and their caches are classed as world view, outside game state. \[P, NOTES2\]
- Animation is the exception among paged data. It affects simulation, so game state waits for it to load. \[P, NOTES2\]
- Halo 2 content by tag count: about 12,000 sounds, 6,400 textures, 3,900 shaders, 2,000 render models, 1,100 effects and 900 animation sets. \[P, NOTES2\]
- Importers keep art platform-independent, and GPU buffers are created at runtime. \[P, NOTES2\]
- A sound asset holds several alternative recordings, and combat dialogue was large enough to dominate load times in development. \[P, NOTES2, TAGS\]
- Ragdolls in Reach are synchronised only at the moment of death and then simulated locally. \[S, NETR-B\]
- Isla named animation technology as a major limit on what the AI could express. \[S, AIRETRO\]

**Talks to read before building each system.** All are listed in PUBS; none was opened for this document.

| System | Talk | Author |
| --- | --- | --- |
| Lighting and materials | Lighting and Material of Halo 3 | Hao Chen |
| Lightmaps | Lightmap Compression in Halo 3 | Yaohua Hu |
| Lighting research | Lighting Research at Bungie | Hao Chen and Natalya Tatarchuk |
| Effects | Blowing S#!t Up the Bungie Way | Steve Scott |
| Animation | The Animation of Halo: Reach | Joe Spataro and Tam Armstrong |
| Rigging | Modular Procedural Rigging | David Hunt |
| Audio | Audio Post-Mortem: Halo 3 | C. Paul Johnson, Marty O’Donnell, Jay Weinland |
| Streaming | Running Halo 3 Without a Hard Drive | Mat Noguchi |

**Unverified recollections.**

- Halo 3 used high-dynamic-range rendering with precomputed lighting stored in a spherical-harmonic form. \[U\]
- Shaders are authored by choosing options on a small set of templates, not written per material. \[U\]
- An animation set is organised as a lookup by posture, weapon class and action, with fallbacks when a specific entry is missing, plus additive overlays for aiming. \[U\]
- Effects are definition tags that spawn particles, decals, lights and sounds at named attachment points. \[U\]
- Surface material pairs select impact effects and sounds through a lookup table. \[U\]

**Guidance.**

- Use a current rendering approach. Blam’s renderers were built for their hardware and are the least useful part to imitate. \[D\]
- Keep the invariant: presentation reads an interpolated snapshot of game state and has no write path back. \[D\]
- Put the parts of animation that gameplay depends on, such as root motion and hit timing, inside the tick. Keep cosmetic layers outside it. \[D\]
- Keep the animation lookup-with-fallback idea once verified; it lets content ship incomplete without breaking. \[D\]

## Known gaps and how to fill them

Public material covers how each system is designed. It does not cover the tuning and edge-case logic behind the feel of movement and combat, and several structural details are simply undocumented.

| Area | What is public | What is missing | How to fill it |
| --- | --- | --- | --- |
| Update order inside a tick | Nothing found | The whole ordering | Design it, write it down, and treat it as part of the save format |
| Visibility | Nothing found | Method and data layout | Use a current culling approach; no need to match |
| Object type model | Level placement categories (C20) | Runtime layout, attachment, per-type state | Read C20’s object pages; otherwise design with components |
| Movement, aim assist, weapon handling | Tuning values exist as named fields that the official tag editor displays (H3QS); specifics unverified | The code that consumes those values | Design original curves, then tune by play-testing |
| Animation selection and blending | One Reach talk, unopened | Lookup and fallback rules | Read the talk; verify the recollections in the previous section |
| Network prediction for vehicles and physics | Second-hand summaries of one talk | Correction and smoothing detail | Read the talk; use general netcode literature |
| Navigation generation | A design note for Halo 2 (H2PATH) | Implementation | Use Recast and Detour |
| Physics | Halo 2 onward used Havok middleware (TECH2) | Not applicable | Choose or write a deterministic solver that can live in game state |
| AI perception and tuning | Design described (AI2, AIRETRO) | Timings, ranges, cost weights | Read the Dyckhoff talks; tune by play-testing |

**Constraints from the mod tools licence.** \[O, EULA\]

- The official kits may be used only with the listed Master Chief Collection games.
- Reverse engineering, decompiling and disassembling the tools is prohibited, except where applicable law grants more rights.
- Commercial or revenue-generating use and redistribution are prohibited.

**Working rules that follow.**

1. No material derived from disassembling or decompiling the kits enters this project.
2. No content, tag files or tag layouts from the kits are copied into the new engine or its sample content.
3. Running the kits to learn how the tools behave is ordinary use. Whether using them as a benchmark for another engine fits the licence is a question for the project owner to settle with a lawyer.
4. Where a gap cannot be filled from a public source, the new engine gets an original design, recorded as such.

**Precedent.** Blamite is a from-scratch engine in this style, started in 2016, whose developer describes it as written from the ground up. It was still in development when checked, which suggests the limiting factor is the amount of work and not missing knowledge. \[C, BLAMITE\]

## Acceptance tests for comparable functionality

“Comparable” here means the new engine has the same capabilities as a blam-generation engine, proven by tests on the new engine itself. It does not mean loading original content or matching original behaviour. Every item is a design recommendation. \[D\]

> **Ring Engine scope.** Part VII of the constitution says which of these tests are kept, deferred, report-only or dropped. The host-authoritative multiplayer tests are out of scope.

**Content.**

- [ ] Every asset type saves and reloads with no loss, and a file from an older schema version upgrades automatically.
- [ ] Editing any asset while the game runs shows the change within a few seconds, and 1,000 random reloads cause no crash.
- [ ] A level run from loose assets and the same level run from its compiled cache reach the same game-state hash after a fixed number of ticks.
- [ ] A missing reference loads a visible placeholder instead of failing.

**Memory and state.**

- [ ] An instrumented allocator records zero general heap allocations during ticks.
- [ ] Using a stale handle is detected and reported, never a crash or silent corruption.
- [ ] Filling any one pool to capacity degrades only that system.
- [ ] Save at tick T, reload, run N ticks: the hash equals an uninterrupted run at T plus N.

**Determinism.**

- [ ] A ten-minute recorded input stream replays with a matching hash on every tick.
- [ ] The same replay matches between debug and release builds.
- [ ] Running with rendering and audio disabled gives the same hashes.
- [ ] Two linked instances in lockstep stay in sync for thirty minutes with injected latency and packet loss.

**Scripting.**

- [ ] A script that is sleeping or waiting on a condition survives save and reload and resumes on the correct tick.
- [ ] The script function reference is generated from the same table the compiler uses.

**AI.**

- [ ] A character that loses sight of a target searches the last known position, not the true one.
- [ ] When a higher-priority task activates, squads reassign within a bounded number of ticks.
- [ ] A character crosses a jump link and a lift link, and reroutes when a movable prop blocks its path.
- [ ] Replaying an encounter gives identical AI decisions.

**Host-authoritative multiplayer.**

- [ ] Sixteen simulated clients stay within the chosen host upload budget.
- [ ] A client’s own movement and firing respond with no perceptible delay at 150 ms of latency.
- [ ] Dropping 10% of packets never stalls the simulation; low-priority objects just update less often.
- [ ] The network profiler can replay a session and show what was sent to each client on each tick.

## Glossary and claims still to verify

**Glossary.** Terms as this document uses them. Where the new engine needs a name for the same idea, choose an original one.

| Term | Meaning |
| --- | --- |
| Tag | One typed asset with an introspectable schema |
| Tag group | The schema for one tag type |
| Block | A resizable array of fixed-size elements inside a tag |
| Reference | A typed, load-resolved link from one tag to another |
| Cache file | One level’s tags and resources compiled into a fast-loading file |
| Zone | A part of a level whose data is resident together |
| Game state | The deterministic, saveable simulation data |
| World view | Presentation-side data that reads game state |
| Datum array | A fixed-capacity pool whose slots carry a generation value |
| Handle | An index plus generation value used in place of a pointer |
| Tick | One fixed simulation step |
| Lockstep | Networking that sends only inputs to identical simulations |
| Saved film | A replay stored as a seed plus recorded inputs |
| Sector | A convex walkable region used for pathfinding |
| Link | A connection between sectors, optionally carrying a behaviour |
| Hint | Designer-authored navigation data such as a jump or climb |
| Firing position | An authored point that AI may choose to stand at |
| Squad | A group of characters assigned and moved together |
| Order | Halo 2’s unit of squad direction: positions, flags and transition triggers |
| Task | Halo 3’s unit of squad direction: a prioritised, capacity-limited job |
| Prop | A character’s own, fallible record of another object |
| Impulse | A lightweight trigger in the behaviour graph that redirects to a behaviour |
| Command script | A script that runs on, and directs, one AI character |
| Palette | A level’s list of definition tags that placed instances index into |

**Open questions.** No source opened for this document answers these.

- [ ] What order do systems update in within one tick?
- [ ] How is visibility computed for static geometry?
- [ ] What is the threading model, and which work runs off the simulation thread?
- [ ] How do the memory and game-state rules change in Halo 3 and later, given much larger memory?
- [ ] Who wrote the unsigned notes keyed NOTES2?

**Claims to verify before relying on them.**

- [ ] Every item labelled U in the object system section, against C20.
- [ ] Every item labelled U in the rendering section, against the talks listed in PUBS.
- [ ] The Reach networking facts, against Aldridge’s original talk, since both sources here are summaries.
- [ ] The Halo 2 navigation facts. H2PATH is a design note written before implementation, so the shipped game may differ.
- [ ] The separate waypoint network for flying units.
- [ ] The purpose of stub scripts.
- [ ] The engine history after Halo 4 in the lineage table.

**Maintenance.** When a claim is verified, change its label and add the source to the source index. When a new fact is added, give it a label, a game and a link.
