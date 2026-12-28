# Blam-style engine knowledge base

Dec 19, 2026 · @Colton Covert

> **Reference, not rules.** [PROJECT_CONSTITUTION.md](../PROJECT_CONSTITUTION.md) governs Ring Engine. Where a recommendation here (label D, or the build-agent rules below) differs from it, the constitution wins.

## How to use this document

This is the fact base for building an original engine in the style of Bungie’s blam engine. It records what is publicly documented about blam’s design, which game each fact applies to, and where the fact comes from.

**Scope.** Design-level facts from Bungie talks, papers and interviews, Microsoft’s official modding documentation, and community documentation. Some community documentation rests on other people’s published reverse engineering; those facts are allowed and marked “community reverse engineering”. This project does no reverse engineering of its own, and copies no code or text from any source.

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
| NETR-A | [GDC session summary: Halo networking](https://www.wolfire.com/blog/2011/03/GDC-Session-Summary-Halo-networking) | Wolfire blog, on David Aldridge’s GDC 2011 talk | Reach netcode overview | S |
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
| INVADER | [Invader tag definitions](https://github.com/SnowyMouse/invader/tree/master/src/tag/hek/definition) (enums in `enum.json`) | Snowy Mouse and contributors, open-source Halo CE tag compiler | Every Halo CE tag’s fields and enums | C |
| BLAMITE | [Blamite FAQ](https://elaztek.com/projects/blamite/faq/) | Elaztek Studios | A prior from-scratch engine in this style | C |

**Rendering sources.**

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| H3LIGHT | [Lighting and Material of Halo 3 (course notes)](https://www.advances.realtimerendering.com/s2008/SIGGRAPH-Lighting%20of%20Halo%203.pdf) | Hao Chen, Bungie, and Xinguo Liu; SIGGRAPH 2008 | Baked lighting, spherical-harmonic lightmaps, material model | P |
| RTRBLOG | [Digital Foundry interview with Halo: Reach developers (summary)](https://realtimerendering.com/blog/?p=1833) | Real-Time Rendering blog | Halo 3 and Reach frame structure, HDR, anti-aliasing, particles | S |
| REACHFX | [Reach transparency rendering](https://beyond3d.com/content/articles/116/4) | Beyond3D, on Chris Tchou’s GDC 2011 talk | Low-resolution transparency | S |
| POLYSOUP | [Making Game Worlds from Polygon Soup (course page)](https://advances.realtimerendering.com/s2011) | Hao Chen, Ari Silvennoinen, Natalya Tatarchuk; SIGGRAPH 2011 | Reach world pipeline and visibility; abstract only | P |
| HEKMAT | [Halo Editing Kit: materials overview](https://nikon.bungie.org/misc/hek_tutorial/references/general/materials_overview.html) | Original editing kit tutorial, mirrored | Halo CE material types and face markup | O |
| HEKRAD | [Halo Editing Kit: radiosity](https://nikon.bungie.org/misc/hek_tutorial/references/level_design/mp_level_design/mp_ld_level_radiosity.html) | Original editing kit tutorial, mirrored | Halo CE lightmap baking | O |
| H3PORTAL | [Using portals (Halo 3)](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/guides/usingportals) | Microsoft Learn | Clusters, portals, visibility sets | O |
| H3RES | [Halo 3 running in 640p?](https://www.gamespot.com/articles/halo-3-running-in-640p/1100-6180100/) | GameSpot, reporting a Bungie weekly update | Halo 3 frame buffer size | S |
| CGW2 | [The Halo Effect](https://www.cgw.com/Publications/CGW/2005/Volume-28-Issue-1-Jan-2005-/The-Halo-Effect.aspx) | Computer Graphics World, January 2005 | Halo 2 normal mapping, material templates, detail levels, rigs | S |
| CHIMERA | [Chimera visual enhancements](https://www.mintlify.com/SnowyMouse/chimera/features/visual-enhancements) | Documentation for the Chimera mod | Halo CE features lost in the PC port, engine limits | C |
| PSTENCIL | [pstencil](https://www.halopedia.org/Pstencil) | Halopedia | Halo 2’s abandoned stencil shadow renderer | C |

**Build, gameplay and physics sources.**

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| FARM | [Session notes: Life on the Bungie Farm](https://learn.microsoft.com/nl-nl/archive/blogs/danielfe/session-notes-life-on-the-bungie-farm-fun-things-to-do-with-180-servers-and-350-processors) | Attendee notes on a talk by Luis Villegas and Sean Shypula, Bungie | Build, bake and test farm | S |
| MODKIT | [Halo 2 and Halo 3 mod tools release](https://www.halowaypoint.com/news/halo-2-and-halo-3-mod-tools-release) | Halo Waypoint | Kit contents, tag-loading game build | O |
| CEKIT | [Halo CE Mod Tools](https://www.halopedia.org/Halo_CE_Mod_Tools) | Halopedia | Play and test builds, logging, tool changes | C |
| BLAMBUILD | [Blamite build configurations](https://hub.elaztek.com/guides/latest/introduction/build_configs/) | Elaztek Studios | A two-axis build naming scheme | C |
| C20TOOL | [H1A Tool](https://c20.reclaimers.net/h1/h1-ek/h1-tool) | Reclaimers Library | Tool commands, asserts, reports | C |
| C20ARGS | [Startup arguments and init file](https://c20.reclaimers.net/h1/engine/arguments) | Reclaimers Library | Startup commands and arguments | C |
| C20STATE | [Game state](https://c20.reclaimers.net/h1/engine/game-state) | Reclaimers Library | Halo CE simulation limits, saves. The table limits are community reverse engineering | C |
| C20MODES | [Game modes](https://c20.reclaimers.net/h1/engine/game-modes) | Reclaimers Library | Halo CE multiplayer rule sets | C |
| C20BIPED | [Biped](https://c20.reclaimers.net/h1/tags/object/unit/biped) | Reclaimers Library | Character movement and aim-assist volume | C |
| C20VEH | [Vehicle](https://c20.reclaimers.net/h1/tags/object/unit/vehicle) | Reclaimers Library | Vehicle types and handling | C |
| C20WEAP | [Weapon](https://c20.reclaimers.net/h1/tags/object/item/weapon) | Reclaimers Library | Triggers, magazines, heat, aim assist | C |
| C20DMG | [Damage effect](https://c20.reclaimers.net/h1/tags/damage_effect) | Reclaimers Library | Damage, shields, headshots | C |
| C20COLL | [Model collision geometry](https://c20.reclaimers.net/h1/tags/model_collision_geometry) | Reclaimers Library | Collision models, health, damage regions | C |
| C20PHYS | [Physics](https://c20.reclaimers.net/h1/tags/physics) | Reclaimers Library | Vehicle mass points | C |
| C20PHYSENG | [Physics engine](https://c20.reclaimers.net/h1/engine/physics-engine) | Reclaimers Library | Halo CE physics overview | C |
| AIMASSIST | [Aim assist](https://www.halopedia.org/Aim_assist) | Halopedia | Auto-aim and magnetism | C |
| CHECKPT | [Checkpoint delaying](https://badcyborg.bungie.org/Halo/EngineeringTips/CheckpointDelaying.html) | Bad Cyborg, halo.bungie.org | Checkpoint conditions observed in play | C |
| GDCV | [Design in Detail (session page)](https://gdcvault.com/play/1012211) | Jaime Griesemer, Bungie, GDC 2010 | Sandbox scale; abstract only | P |
| SNIPER | [Notes on Design in Detail](http://doublebuffered.com/2010/03/14/gdc-2010-design-in-detail-changing-the-time-between-shots-for-the-sniper-rifle-from-0-5-to-0-7-seconds-for-halo-3/) | Double Buffered blog | Weapon tuning process | S |
| H2CRATE | [Crates (Halo 2)](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/crates/crateshome) | Microsoft Learn | Simulated props, collision damage | O |
| PHMO | [About physics models](https://xboxchaos.haloman30.com/topic/4389-about-physics-models-info-forge-20-making-things-solid/index.html) | Forum post, Xbox Chaos archive | Halo 3 and Reach physics model structure | C |
| HPHYS | [Game physics](https://halopedia.org/Game_physics) | Halopedia | Which games use which physics engine | C |
| BSPEXP | [Halo BSP experiments](https://github.com/csauve/halo-bsp-experiments) | csauve | World extent, phantom collision research | C |

**Halo CE AI sources.**

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| AIGDC02 | [The Illusion of Intelligence: The Integration of AI and Level Design in Halo (slides)](https://www.jmeiners.com/shamans/papers/ai/the_illusion_of_intelligence.pdf) | Chris Butcher and Jaime Griesemer, Bungie, GDC 2002 | Halo CE AI goals, actor structure, firing points, playtests | P |
| AIGDC02N | [Speaker notes for the same talk](https://halo.bungie.org/misc/gdc.2002.haloai/talk.html?page=2) (pages 2 to 25) | Butcher and Griesemer, mirrored by halo.bungie.org from the GDC PowerPoint | The same, in detail | P |
| HALF | [Half-Minute Halo: an interview with Jaime Griesemer](https://www.engadget.com/2011-07-14-half-minute-halo-an-interview-with-jaime-griesemer.html) | Engadget, 2011 | The talk’s title; the 30-second and three-minute layers | P |
| H2ENG | [Halo 2 AI engineering outline](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/ai/aiengineeringoutline) | Microsoft Learn | Halo 2 zones and squads, compared with CE encounters | O |
| H2BEH | [Halo 2 AI behavior list](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/ai/aibehaviorlist) | Microsoft Learn | Halo 2 search, cover, berserk and retreat behaviours | O |
| H1COMM | [Halo CE developer commentary (transcript)](https://halopedia.org/Halo:_Combat_Evolved_developer_commentary) | Jason Jones, Joseph Staten, Martin O’Donnell; transcribed by Halopedia | Cinematics and recorded playbacks | C |
| STATEN | [Joe Staten on game state](https://halo.bungie.org/news.html?item=3753) | Joseph Staten, Bungie, 2001 | Bodies and garbage around cinematics | P |

**Halo CE scripting, saves and cleanup sources.** The c20 keys point at the Reclaimers Library pages; their field lists and function lists live in [its repository](https://github.com/Sigmmma/c20) under `src/data/`.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| C20HSC | [Halo CE script functions](https://github.com/Sigmmma/c20/blob/master/src/data/hsc/h1/functions.yml) and [globals](https://github.com/Sigmmma/c20/blob/master/src/data/hsc/h1/globals.yml) | Reclaimers Library | Save, revert, garbage, AI and vehicle functions; debug views | C |
| C20HSDOC | [Halo CE script help text](https://github.com/Sigmmma/c20/tree/master/src/data/hs_docs/h1) | The game’s and Sapien’s own function help, kept by the Reclaimers | One-line description of each function | C |
| C20HSC3 | [Halo 3 script functions](https://github.com/Sigmmma/c20/blob/master/src/data/hsc/h3/functions.yml) | Reclaimers Library | Halo 3 save, revert, respawn and activation functions | C |
| C20H2HSC | [Halo 2 scripting](https://c20.reclaimers.net/h2/scripting/) | Reclaimers Library | Halo 2 garbage and activation functions | C |
| H2HS | [Halo 2 HaloScript home](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/haloscript/haloscripthome) | Microsoft Learn | Halo 2 function list | O |
| C20LIMITS | [Scripting gotchas and limits](https://c20.reclaimers.net/h1/scripting/limits/) | Reclaimers Library | Script object lists | C |
| C20HSG | [Scripting (general)](https://c20.reclaimers.net/general/scripting) | Reclaimers Library | Globals saved in checkpoints | C |
| C20BLAM | [Blam intro](https://c20.reclaimers.net/general/blam) | Reclaimers Library | What a checkpoint saves | C |
| C20FILES | [Files](https://c20.reclaimers.net/h1/engine/files) | Reclaimers Library | `savegame.bin`, `blam.sav` | C |
| C20HUDG | [hud_globals fields](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/hud_globals.yml) | Reclaimers Library | Checkpoint text and sound | C |
| COOP | [Cooperative play](https://www.halopedia.org/Cooperative_play) | Halopedia | Co-op respawn and revert rules | C |
| H3REVERT | [Suicide reversion](https://badcyborg.bungie.org/Halo3/SuicideReversion.html) | Rockslider, Bad Cyborg | Halo 3 falling back to an earlier checkpoint | C |
| C20GLOB | [globals](https://c20.reclaimers.net/h1/tags/globals) | Reclaimers Library | Player speeds, grenades, falling damage, difficulty, vehicle damage | C |
| C20OBJ | [object](https://c20.reclaimers.net/h1/tags/object/) | Reclaimers Library | Object flags, lighting, shadows, bounding radius | C |
| C20UNIT | [unit](https://c20.reclaimers.net/h1/tags/object/unit) | Reclaimers Library | Seats, camera, grenade speed, melee, feign death | C |
| C20ITEM | [item](https://c20.reclaimers.net/h1/tags/object/item/) | Reclaimers Library | Item physics, the garbage type | C |
| C20AV | [actor_variant](https://c20.reclaimers.net/h1/tags/actor_variant) | Reclaimers Library | AI grenades, drops, health overrides | C |
| C20ACTOR | [actor fields](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/actor.yml) | Reclaimers Library | AI vehicle preferences | C |
| C20AI | [AI](https://github.com/Sigmmma/c20/blob/master/src/content/h1/engine/ai/readme.md) | Reclaimers Library | Action states, firing positions | C |
| C20DECAL | [decal](https://c20.reclaimers.net/h1/tags/decal/) | Reclaimers Library | Decal lifetime and pools | C |
| C20SAPIEN | [Sapien](https://c20.reclaimers.net/h1/h1-ek/h1-sapien/) | Reclaimers Library | Editor object limits, AI views | C |
| C20H1A | [H1A editing kit](https://c20.reclaimers.net/h1/h1-ek/) | Reclaimers Library | Garbage collection change in Sapien | C |
| C20NET | [Netcode](https://c20.reclaimers.net/h1/engine/netcode/) | Reclaimers Library | PC netcode limits | C |
| NOWEP | [No weapon glitch](https://www.halopedia.org/No_Weapon_Glitch) | Halopedia | Object overload in Halo CE | C |

**Halo CE vehicle sources.**

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| C20ANIM | [model_animations fields](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/model_animations.yml) | Reclaimers Library | Seat animations, IK points, suspension | C |
| C20ANIMDATA | [Animation data](https://github.com/Sigmmma/c20/blob/master/src/content/general/source-data/animation-data/readme.md) | Reclaimers Library | Overlay types, passenger acceleration | C |
| C20MARK | [gbxmodel](https://github.com/Sigmmma/c20/blob/master/src/content/h1/tags/gbxmodel/readme.md) | Reclaimers Library | Special marker and permutation names | C |
| C20VEHG | [Vehicles guide](https://github.com/Sigmmma/c20/blob/master/src/content/h1/guides/vehicles/readme.md) | Reclaimers Library | Wall-climbing tuning | C |
| INVPHYS | [Invader physics compile step](https://github.com/SnowyMouse/invader/blob/master/src/tag/parser/compile/physics.cpp) | Snowy Mouse | Derived mass, centre of mass, inertia | C |
| HEKVEH | [Vehicles and stationary guns](https://nikon.bungie.org/misc/hek_tutorial/references/general/vehicles_and_turrets.html) | Original editing kit tutorial, mirrored | Turrets as vehicles | O |
| HPBOARD | [Boarding](https://www.halopedia.org/Boarding_(gameplay_mechanic)) | Halopedia | Boarding from Halo 2 on | C |
| HMFORUM | [Exit position thread](https://halomaps.haloman30.com/index.cfm%3Fpage=topic&topicID=49025) | Halo Maps forum | Exit animation sets exit position | C |

**Halo CE level lighting and sound sources.**

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| C20BSP | [scenario_structure_bsp](https://c20.reclaimers.net/h1/tags/scenario_structure_bsp/) | Reclaimers Library | Lightmap data, clusters, visibility sets, fog planes, weather masks, vehicle floor and ceiling | C |
| C20LMAP | [Lightmaps](https://c20.reclaimers.net/h1/tags/scenario_structure_bsp/lightmaps/) | Reclaimers Library | Bake inputs, object lighting, shadow rules | C |
| C20RENDER | [Renderer](https://c20.reclaimers.net/h1/engine/renderer/) | Reclaimers Library | Shadow maps, light and triangle limits | C |
| C20PORTAL | [Portals and clusters](https://c20.reclaimers.net/h1/guides/levels/portals-and-clusters/) | Reclaimers Library | Portal rules, subcluster culling | C |
| C20TROUBLE | [BSP troubleshooting](https://c20.reclaimers.net/h1/guides/levels/bsp-troubleshooting/) | Reclaimers Library | Portal, fog and radiosity errors | C |
| C20MATS | [Materials](https://c20.reclaimers.net/h1/source-data/h1-materials/) | Reclaimers Library | Special material names and symbols | C |
| C20SHADER | [shader](https://c20.reclaimers.net/h1/tags/shader/) | Reclaimers Library | Radiosity fields of shaders | C |
| C20LIGHT | [light](https://c20.reclaimers.net/h1/tags/light/) | Reclaimers Library | Dynamic lights | C |
| C20LIFI | [device_light_fixture](https://c20.reclaimers.net/h1/tags/object/device/device_light_fixture/) | Reclaimers Library | Switchable fixtures | C |
| C20SKY | [sky](https://c20.reclaimers.net/h1/tags/sky/) | Reclaimers Library | Sky lights, ambient, atmospheric fog | C |
| C20FOG | [fog](https://c20.reclaimers.net/h1/tags/fog/) | Reclaimers Library | Planar fog | C |
| C20WEATHER | [weather_particle_system](https://c20.reclaimers.net/h1/tags/weather_particle_system/) | Reclaimers Library | Weather limits | C |
| C20WIND | [wind](https://c20.reclaimers.net/h1/tags/wind/) | Reclaimers Library | Wind | C |
| C20SOUNDSYS | [Sound system](https://c20.reclaimers.net/h1/engine/sound-system/) | Reclaimers Library | Obstruction, channels, cache | C |
| C20SND | [sound](https://c20.reclaimers.net/h1/tags/sound/) | Reclaimers Library | Classes, pitch ranges, permutations | C |
| C20LSND | [sound_looping](https://c20.reclaimers.net/h1/tags/sound_looping/) | Reclaimers Library | Tracks and detail sounds | C |
| C20SNDE | [sound_environment](https://c20.reclaimers.net/h1/tags/sound_environment/) | Reclaimers Library | Reverb | C |
| C20SSCEN | [sound_scenery](https://c20.reclaimers.net/h1/tags/object/sound_scenery/) | Reclaimers Library | Placed ambient sound objects | C |
| HEKPOP | [Population](https://nikon.bungie.org/misc/hek_tutorial/references/level_design/mp_level_design/mp_ld_level_population.html) | Original editing kit tutorial, mirrored | Assigning cluster palettes in Sapien | O |
| HEKLC2 | [Level creation, part 2](https://nikon.bungie.org/misc/hek_tutorial/references/level_design/mp_level_design/mp_ld_level_creation_part_02.html) | Original editing kit tutorial, mirrored | Portals, emissive light faces, fog planes | O |

**Projectile, dropship and other Halo CE sources.**

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| C20PROJ | [projectile](https://c20.reclaimers.net/h1/tags/object/projectile/) ([fields](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/projectile.yml)) | Reclaimers Library | Projectile fields, flags, material responses | C |
| C20H3PROJ | [projectile (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/tags/object/projectile/readme.md) | Reclaimers Library | Halo 3 projectile behaviour, from community testing | C |
| C20H3WEAP | [weapon (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/tags/object/item/weapon/readme.md) | Reclaimers Library | Halo 3 triggers, barrels, tracking | C |
| C20H3DMG | [damage_effect (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/tags/damage_effect/readme.md) | Reclaimers Library | Halo 3 damage types | C |
| C20EFF | [effect](https://c20.reclaimers.net/h1/tags/effect/) ([fields](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/effect.yml)) | Reclaimers Library | Events and parts | C |
| C20MATFX | [material_effects fields](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/material_effects.yml) | Reclaimers Library | Blocks ordered by material | C |
| C20CONTRAIL | [contrail](https://c20.reclaimers.net/h1/tags/contrail/) | Reclaimers Library | Projectile trails | C |
| C20PPHYS | [point_physics](https://c20.reclaimers.net/h1/tags/point_physics/), [antenna](https://c20.reclaimers.net/h1/tags/antenna/), [flag](https://c20.reclaimers.net/h1/tags/flag/), [particle](https://c20.reclaimers.net/h1/tags/particle/) | Reclaimers Library | Cosmetic point simulation | C |
| INVOBJ | [Invader object compile step](https://github.com/SnowyMouse/invader/blob/master/src/tag/parser/compile/object.cpp) | Snowy Mouse | Per-tick conversion, Bungie balance changes at build | C |
| H3DIFF | [Halo 3 AI difficulty levels](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/ai/difficultylevels) | Microsoft Learn | Difficulty scales, including guidance and AI projectile speed | O |
| HPPLASMA | [Plasma grenade](https://www.halopedia.org/Type-1_antipersonnel_grenade) | Halopedia | Sticking, as players see it | C |
| C20REC | [Recorded animations](https://github.com/Sigmmma/c20/blob/master/src/content/h1/h1-ek/h1-sapien/recorded-animations/readme.md) | Reclaimers Library | What a recording stores, making one in Sapien | C |
| C20H2DROP | [Creating a drop off via dropship (Halo 2)](https://github.com/Sigmmma/c20/blob/master/src/content/h2/guides/encounters/dropship/readme.md) | Reclaimers Library | Halo 2 AI-piloted drops | C |
| C20HSC2 | [Halo 2 script functions](https://github.com/Sigmmma/c20/blob/master/src/data/hsc/h2/functions.yml) | Reclaimers Library | Halo 2 vehicle, flying and recording functions | C |
| HSPIRIT | [Type-25 Troop Carrier](https://www.halopedia.org/Type-25_Troop_Carrier) | Halopedia | The CE Spirit, as players see it | C |
| C20SCNRF | [scenario fields](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/scenario.yml) | Reclaimers Library | Volumes, flags, camera points, devices, profiles, conversations, command lists, squad counts | C |
| C20DEV | [device](https://c20.reclaimers.net/h1/tags/object/device/), [device_machine](https://c20.reclaimers.net/h1/tags/object/device/device_machine/), [device_control](https://c20.reclaimers.net/h1/tags/object/device/device_control/) | Reclaimers Library | Power, position, machine types, controls | C |
| C20EQUIP | [equipment](https://c20.reclaimers.net/h1/tags/object/item/equipment/) | Reclaimers Library | Powerup types | C |
| C20HUD | [hud_globals](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/hud_globals.yml), [unit](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/unit_hud_interface.yml) and [weapon](https://github.com/Sigmmma/c20/blob/master/src/data/structs/h1/tags/weapon_hud_interface.yml) HUD fields | Reclaimers Library | HUD layout and what it shows | C |
| C20CAMT | [camera_track](https://c20.reclaimers.net/h1/tags/camera_track/) | Reclaimers Library | Camera constraint points | C |
| HPCAMO | [Active camouflage](https://www.halopedia.org/Active_camouflage) | Halopedia | Camouflage, as players see it | C |
| HPOS | [Overshield](https://www.halopedia.org/Overshield) | Halopedia | Overshield, as players see it | C |

**Level, combat, enemy and vehicle-in-play sources.** Halopedia stat pages take their values from the shipped tags without citing each one. Facts from CHIMVEH and ASMCHAR are marked as community reverse engineering.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| CHIMVEH | [Halo CE vehicles spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/vehicles.md) | r0pi0x/Chimera | Halo CE mass-point step, driving, entering, exiting, flipping, splatter, turrets. Prose written by AI agents from someone else’s decompilation; an unreviewed draft whose simulation was never checked against the game | C |
| DYCK07 | [Evolving Halo’s behaviour tree AI (GDC 2007)](https://web.archive.org/web/2010id_/http://www.bungie.net/images/Inside/publications/presentations/publicationsdes/engineering/gdc07.pdf) | Max Dyckhoff, Bungie | Halo 2 to Halo 3 behaviour tree changes; the vehicle concept | P |
| DYCK08 | [Decision making and knowledge representation in Halo 3](https://web.archive.org/web/2010id_/http://www.bungie.net/images/Inside/publications/presentations/publicationsdes/engineering/nips07.pdf) | Max Dyckhoff, Bungie | Props, clumps, shared perception | P |
| AIRETROP | [Halo AI retrospective slides](https://web.archive.org/web/2010id_/http://www.bungie.net/images/Inside/publications/presentations/publicationsdes/engineering/haloairetrospective.zip) | Damián Isla, Bungie | The slides behind AIRETRO: vehicles, the bubble shield, dialogue counts | P |
| H2SPACE | [Halo 2 spatial reasoning (course lecture)](https://web.eecs.umich.edu/~sugih/courses/eecs494/fall06/lectures/lecture18-halo2.pdf) | University of Michigan course, adapted from a talk by Damián Isla | Halo 2 navigation for ground and air, body states | S |
| H3LEAD | [Halo 3 AI leadership](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/ai/leadership) | Microsoft Learn | Leaders, breaking, rank and scariness values | O |
| H3BRUTE | [Halo 3 Brute variations](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/ai/brutevariations) | Microsoft Learn | Ranger and Tracker behaviours | O |
| H3BSPO | [Halo 3 BSPs](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/bsp/bsphome) | Microsoft Learn | Several BSPs per level, seams | O |
| H3SOFT | [Halo 3 soft ceilings](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/guides/softceilings) | Microsoft Learn | Soft ceilings | O |
| H3SLIP | [Halo 3 slip surfaces](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/guides/slipsurfaces) | Microsoft Learn | Slip and soft-kill surfaces | O |
| H3WATER | [Halo 3 water physics](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/guides/waterphysics) | Microsoft Learn | Water volumes and flow | O |
| H3LIFT | [Halo 3 gravity lifts](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/misc/gravitylifts) | Microsoft Learn | Gravity lifts as physics phantoms | O |
| H3MACH | [Halo 3 device machines](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/individual/devicemachines) | Microsoft Learn | Halo 3 machines | O |
| H2MACH | [Halo 2 device machines](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/devices/devicemachines) | Microsoft Learn | Halo 2 machines and elevators | O |
| H2TELE | [Halo 2 multiplayer teleporters](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/guides/guidempteleporters) | Microsoft Learn | Teleporter flags | O |
| H2RESET | [Halo 2 object reset heights](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/guides/guideobjectresetheights) | Microsoft Learn | Objective reset height | O |
| H2SPLIT | [Halo 2 scenario resources](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/guides/guidescenarioresources) | Microsoft Learn | Splitting a scenario into resource tags | O |
| H3MPSET | [Halo 3 multiplayer map setup](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/guides/mpmapsetup) | Microsoft Learn | Kill, safe and garbage volumes | O |
| H3PRUNE | [Halo 3 pruning scenarios](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/guides/prunescenarios) | Microsoft Learn | Loading only the first BSP | O |
| H3VANIM | [Halo 3 vehicle animation](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/art/animation/vehicleanimation) | Microsoft Learn | Seats, boarding seats, opening and closing | O |
| H3DMGSEC | [Halo 3 setting damage](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/objects/settingdamage) | Microsoft Learn | Damage sections and states | O |
| C20MAPS | [Maps (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/maps/readme.md) | Reclaimers Library | Map loading, tag space, BSP loading | C |
| C20KILL | [Kill volumes (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/guides/multiplayer/kill-volumes/readme.md) | Reclaimers Library | Scripted kill volumes | C |
| C20H3BSP | [scenario_structure_bsp (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/tags/scenario_structure_bsp/readme.md) | Reclaimers Library | Zone sets, Halo 3 BSP limits | C |
| C20H3LVL | [Halo 3 level creation, additional info](https://github.com/Sigmmma/c20/blob/master/src/content/h3/guides/map-making/level-creation/blender-level-modeling/blender-level-creation-additional-info/readme.md) | Reclaimers Library | Seams, zone sets, water, design surfaces | C |
| C20H2LVL | [Halo 2 level creation, additional info](https://github.com/Sigmmma/c20/blob/master/src/content/h2/guides/map-making/level-creation/blender-level-modeling/blender-level-creation-additional-info/readme.md) | Reclaimers Library | Conveyors, the infinite water plane | C |
| C20H3MAT | [Halo 3 materials](https://github.com/Sigmmma/c20/blob/master/src/content/h3/source-data/h3-materials/readme.md) | Reclaimers Library | Special surface materials | C |
| C20ODST | [ODST level progression](https://github.com/Sigmmma/c20/blob/master/src/content/h3odst/guides/campaign/level-progression/readme.md) | Reclaimers Library | Advancing between levels | C |
| C20H3AI | [AI (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/engine/ai/readme.md) | Reclaimers Library | Halo 3 perception, hearing, props, leaders, limits on melee and grenades; from community testing | C |
| C20H3PATH | [Pathfinding (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/engine/pathfinding/readme.md) | Reclaimers Library | Flight, flood and well hints; vehicle-only areas | C |
| C20H3STYLE | [style (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/tags/style/readme.md) | Reclaimers Library | Halo 3 behaviour toggles | C |
| C20H3OBJ | [Objectives (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/h3-ek/h3-sapien/objectives/readme.md) | Reclaimers Library | Task area types, core areas | C |
| C20ATD | [Actor type definitions (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/tags/actor/actor_type_definitions.yml) | Reclaimers Library | The 13 hard-coded actor types | C |
| C20H2 | [Halo 2](https://github.com/Sigmmma/c20/blob/master/src/content/h2/readme.md) | Reclaimers Library | Multiplayer tag patches applied at runtime | C |
| ASMCHAR | [Character tag plugins (Halo 2 and 3)](https://github.com/XboxChaos/Assembly/tree/dev/src/Assembly/Plugins) | Assembly editor | Halo 2 and 3 character fields with help text | C |
| H2MAN | [Halo 2 manual (summary)](https://www.halopedia.org/Halo_2_Manual) | Halopedia, summarising the game manual | Dual wield controls, sword, venting, zoom | C |
| HPMELEE | [Melee](https://www.halopedia.org/Melee) | Halopedia | Melee in each game | C |
| HPDUAL | [Dual wielding](https://www.halopedia.org/Dual_wielding) | Halopedia | Dual wielding in Halo 2 and 3 | C |
| HPCEPP | [CE plasma pistol](https://www.halopedia.org/CE:Plasma_Pistol) | Halopedia | Values taken from tags, not cited one by one | C |
| HPCEPG | [CE plasma grenade](https://www.halopedia.org/CE:Plasma_Grenade) | Halopedia | Values taken from tags | C |
| HPH2PG | [H2 plasma grenade](https://www.halopedia.org/H2:Plasma_Grenade) | Halopedia | Values taken from tags | C |
| HPSNIPE | [Sniper rifle gameplay](https://www.halopedia.org/Sniper_Rifle_(gameplay)) | Halopedia | Zoom steps per game | C |
| HPHEAD | [Headshot](https://www.halopedia.org/Headshot) | Halopedia | Headshots in Halo 3 | C |
| HPBETRAY | [Betrayal](https://www.halopedia.org/Betrayal) | Halopedia | Betrayal in campaign and multiplayer | C |
| BCFORGIVE | [Forgiven Cyborg](https://badcyborg.bungie.org/Halo/Fun/MultiLevel/ForgivenCyborg.html) | Bad Cyborg | How long Halo CE marines take to forgive | C |
| BCMARINE | [Marines](https://badcyborg.bungie.org/Halo/CombatTips/Marines.html) | Bad Cyborg | Halo CE marines turning hostile | C |
| BCPP | [Plasma pistol](https://badcyborg.bungie.org/Halo/CombatTips/PlasmaPistol.html) | Bad Cyborg | Halo CE plasma pistol in play | C |
| HPJACKAL | [Kig-Yar gameplay](https://www.halopedia.org/Kig-Yar/Gameplay) | Halopedia | Jackal shields and snipers | C |
| HPPOD | [Pod infector](https://www.halopedia.org/Pod_infector) | Halopedia | Infection forms | C |
| HPTELE | [Teleporter](https://www.halopedia.org/Teleporter) | Halopedia | Teleporters | C |
| HPMANC | [Man cannon](https://www.halopedia.org/Man_cannon) | Halopedia | Man cannons | C |
| HPSTOP | [Stopping time](https://www.halopedia.org/Stopping_time) | Halopedia | Areas freezing after a BSP switch | C |
| HPWALL | [Invisible wall](https://www.halopedia.org/Invisible_wall) | Halopedia | Kill barriers | C |
| HPAQUA | [Aqua Chief](https://www.halopedia.org/Aqua_Chief) | Halopedia | Walking and driving under water | C |
| HPSWORD | [Unlimited Energy Sword](https://www.halopedia.org/Unlimited_Energy_Sword) | Halopedia | Weapons carried between levels | C |
| HPVEH | [Vehicles](https://www.halopedia.org/Vehicles) | Halopedia | Splatter and destruction across games | C |
| HPHOG | [Warthog gameplay](https://www.halopedia.org/M12_Warthog/Gameplay) | Halopedia | Warthog destructible from Halo 2 | C |
| HPBANSHEE | [Banshee gameplay](https://www.halopedia.org/Type-26_Banshee/Gameplay) | Halopedia | Banshee across games | C |
| HPFLIP | [Flipping a Phantom](https://halopedia.org/Flipping_a_Phantom) | Halopedia | Flip prompts in Halo 2 and 3 | C |
| WPHOG | [Warthog (Halo)](https://en.wikipedia.org/wiki/Warthog_(Halo)) | Wikipedia, citing the Halo 2 manual | Halo 2 power slide | S |

**Flying, large unit, scripting, dialogue and movement sources.** Facts from CHIMCE, ASMTAGS and ASMCHAR are marked as community reverse engineering.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| CHIMCE | [Halo CE movement, weapons, globals and HUD specs](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/movement.md) | r0pi0x/Chimera | Movement, jumping, falls, crouch, look, aim assist, zoom, tracker (movement.md, weapons.md, globals.md, hud.md). Same origin and caveats as CHIMVEH; tag values checked against the Xbox disc | C |
| HCEDEC | [Halo CE decompilation](https://github.com/punpckhdq/halo) | punpckhdq and contributors | Look, sticks, aim assist, shot aiming, crosshair, rumble. Work in progress, from a debug build of the Xbox game rather than the retail disc, with names helped by later games’ debug symbols. Read for facts only, never for code | C |
| H2DEC | [Halo 2 decompilation](https://github.com/kirklandsig/halo2-decompiled) | kirklandsig, andrewnakas and contributors | The same for the retail 2004 Xbox disc; the project says every function compiles to the disc’s exact bytes. Holds no tag values. Its `docs/notes` folder explains AI behaviours, gaze, damage and shields, checkpoints, impacts, devices and the original’s bugs, read here on 2026-12-26, with doubtful points checked in its code. GPL: read for facts only, never for code | C |
| TAGTOOL | [TagTool tag definitions](https://github.com/TheGuardians/TagTool/tree/master/TagTool/Tags/Definitions) | TheGuardians and contributors | Halo 3 to Reach globals and weapon fields, by game version | C |
| ASMTAGS | [Assembly tag plugins other than character](https://github.com/XboxChaos/Assembly/tree/dev/src/Assembly/Plugins) | Assembly editor | Halo 2, 3 and Reach field names and help text: scenario, BSP, vehicle, biped, creature, giant, machine, collision, globals, flock, style, dialogue, model, physics model, animation graph, effect, decal, particle, cinematic, camera track, sound | C |
| C20HSDOCX | [Script help (Halo 2 to Reach)](https://github.com/Sigmmma/c20/tree/master/src/data/hs_docs) | Reclaimers Library, from the games’ own help dumps | Functions, debug globals and enums for Halo 2, 3, ODST and Reach | C |
| C20HSCR | [Reach script functions](https://github.com/Sigmmma/c20/blob/master/src/data/hsc/hr/functions.yml) | Reclaimers Library | Reach functions with help text | C |
| C20H2SCR | [Scripting (Halo 2)](https://github.com/Sigmmma/c20/blob/master/src/content/h2/engine/scripting/readme.md) | Reclaimers Library | Driving a Phantom’s gunners from command scripts | C |
| C20H2PATH | [Pathfinding (Halo 2)](https://github.com/Sigmmma/c20/blob/master/src/content/h2/engine/pathfinding/readme.md) | Reclaimers Library | Mesh generation, policies, object hints | C |
| C20SCARAB | [Scarab setup (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/guides/units/scarab/readme.md) | Reclaimers Library | Giant tag, giants zone, giant hints | C |
| C20H2ENC | [Basic encounter (Halo 2)](https://github.com/Sigmmma/c20/blob/master/src/content/h2/guides/encounters/basic_encounter/readme.md) | Reclaimers Library | Firing positions on machines | C |
| C20DLG | [dialogue (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/tags/dialogue/readme.md) | Reclaimers Library | The 166 dialogue fields, voices | C |
| H2PFPOL | [Halo 2 pathfinding policy](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/guides/guidepathfindingpolicy) | Microsoft Learn | Instanced-geometry policies | O |
| H3PFPOL | [Halo 3 pathfinding policy](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/art/instanceobjects/pathfindingpolicy) | Microsoft Learn | Instanced-geometry policies | O |
| H2AUDIO | [Halo 2 audio](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/audio/audiohome) | Microsoft Learn | Scripted and conditional dialogue | O |
| HEKSTATS | [Halo player stats](https://nikon.bungie.org/misc/hek_tutorial/references/general/halo_player_stats.html) | Original Halo CE editing kit tutorial, mirrored | Player size, speeds, steps, jumps, falls, field of view | O |
| INVCONST | [Invader constants](https://github.com/SnowyMouse/invader/blob/master/include/invader/hek/constants.hpp) | Snowy Mouse | Gravity, fall-speed and crouch conversions | C |
| CHIMREAD | [Chimera (Halo PC mod)](https://github.com/SnowyMouse/chimera) | Snowy Mouse | Halo PC input and field-of-view quirks; the visible object, polygon and draw distance limits it raises | C |
| BNG08 | [Bungie in 2008: reflecting on Halo 3](https://www.gamedeveloper.com/design/bungie-in-2008-reflecting-on-halo-3-moving-beyond) | Game Developer, interviewing Mike Zak and Chris Butcher | Halo 2 versus Halo 3 Scarab | P |
| BPOD07 | [Bungie Podcast, 16 August 2007](https://web.archive.org/web/2008id_/http://www.bungie.net/News/content.aspx?cid=12705) | Bungie, with Damián Isla | Audio only, not yet heard: Halo 3 Scarab AI and encounter setup | P |
| VICEHIST | [The complete, untold history of Halo](https://www.vice.com/en/article/the-complete-untold-history-of-halo-an-oral-history) | Waypoint, 2017, interviews | Griesemer and Moulder on controller assistance | P |
| AUDIO02 | [Producing audio for Halo](https://www.gamedeveloper.com/audio/producing-audio-for-halo) | Marty O’Donnell, 2002 | Halo CE dialogue matrix, voices, repetition | P |
| H3AUDIO | [Halo 3 audio post-mortem (GDC 2008)](https://web.archive.org/web/2010id_/http://www.bungie.net/images/Inside/publications/presentations/halo3audio.zip) | C Paul Johnson, Marty O’Donnell, Jay Weinland | Halo 2 and 3 dialogue sizes, voices, lessons | P |
| HEDGE03 | [Marty O’Donnell interview](https://halo.bungie.org/misc/hedge_martyinterview.html) | halo.bungie.org, 2003 | Getting key lines heard | P |
| AUDIO05 | [GDC 2005: audio production for Halo 2](https://www.gamedeveloper.com/audio/gdc-2005-report-audio-production-for-i-halo-2-i-) | Game Developer report | Halo 2 AI dialogue states, skip fractions | S |
| HBO3090 | [Griesemer interview, relayed](https://halo.bungie.org/news.html?item=3090) | halo.bungie.org | What a Halo CE line depends on | S |
| HBO5650 | [Weinland’s dialogue figures, relayed](https://halo.bungie.org/news.html?item=5650) | halo.bungie.org | Halo CE category and file counts | S |
| HBO20971 | [Bungie audio figures, relayed](https://halo.bungie.org/news.html?item=20971) | halo.bungie.org | Dialogue files per game | S |
| RAMP04 | [Bungie weekly update, 6 February 2004](https://rampancy.net/node/6751) | Rampancy | Halo 2 fix for lost lines | S |
| PODREACH | [Halo: Reach info from the Bungie Podcast](https://gameranx.com/updates/id/315/article/halo-reach-new-info-via-bungie-podcast) | Gameranx, on the Bungie Podcast of 29 March 2010 | Halo 3 and Reach field of view, jumping, falls | S |
| H2COMM | [Halo 2 developer commentary](https://www.halopedia.org/Halo_2_developer_commentary) | Halopedia transcript | Halo 2 set pieces and cinematics | C |
| HPDRONE | [Yanme’e gameplay](https://www.halopedia.org/Yanme%27e/Gameplay) | Halopedia | Drones | C |
| HPENF | [Enforcer](https://www.halopedia.org/Enforcer) | Halopedia | Enforcers | C |
| HPSCARAB | [Scarab](https://www.halopedia.org/Deutoros-pattern_Scarab) | Halopedia | Scarabs in each game | C |
| HPHUNTER | [Mgalekgolo gameplay](https://www.halopedia.org/Mgalekgolo/Gameplay) | Halopedia | Hunters in each game | C |
| HPMC | [Master Chief gameplay](https://www.halopedia.org/Master_Chief_(gameplay)) | Halopedia, from the kits’ biped tags | Run and jump speeds per game | C |
| HPMOTION | [Motion tracker](https://www.halopedia.org/Motion_tracker) | Halopedia | Tracker rules per game | C |
| HPCJUMP | [Crouch jumping](https://www.halopedia.org/Crouch_jumping) | Halopedia | Crouch jumping | C |
| HPAUTO | [Auto aim](https://www.halopedia.org/Auto_aim) | Halopedia | Auto aim, magnetism, spread | C |
| BCLOOK | [Look sensitivity](https://badcyborg.bungie.org/Halo/CombatTips/LookSensitivity.html) | Bad Cyborg | Halo CE look sensitivity | C |
| HPMARINE | [Marine gameplay](https://www.halopedia.org/UNSC_Marine_Corps/Gameplay) | Halopedia | Marine reactions by game | C |

**Tick, checkpoint, world, camera, vehicle and effect sources.** Facts from the CHIM keys and ASMTAGS are marked as community reverse engineering; the CHIM keys are also unreviewed.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| TAT15 | [Destiny’s multithreaded rendering architecture (GDC 2015, slides with notes)](https://advances.realtimerendering.com/destiny/gdc_2015/Tatarchuk_GDC_2015__Destiny_Renderer_web.pdf) | Natalya Tatarchuk, Bungie | Halo and Reach threads, the game-state copy for rendering, serial visibility | P |
| HSMCC24 | [MCC update, February 2024 (developer notes)](https://support.halowaypoint.com/hc/en-us/articles/23707515298324-Halo-The-Master-Chief-Collection-MCC-Update-February-2024) | 343 Industries | Halo 2 tick length, first-tick projectile travel, Battle Rifle ranges per game | O |
| PCG20 | [Halo’s developers explain what can go wrong with unlocked framerates](https://www.pcgamer.com/halos-developers-explain-what-can-go-wrong-with-unlocked-framerates-in-old-game-ports/) | PC Gamer, 2020, interviewing 343’s Andrew Schnickel | Seconds and ticks mixed in old Halo code | S |
| KOT19 | [Halo: The Master Chief Collection now has a 60 Hz tick](https://kotaku.com/halo-the-master-chief-collection-now-has-a-60-hz-tick-1833787526) | Kotaku, April 2019 (GameRevolution reported the same update) | Which MCC games moved to 60 Hz | S |
| BSLB | [BSL Bible](http://www.modacity.net/docs/bslbible/) | Kornman00, read through the Wayback Machine | Halo CE script notes; wake on the next tick | C |
| CHIMOBJ | [Halo CE objects and characters specs](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/objects.md) | r0pi0x/Chimera | Per-object update steps, parent before child, item rest, unit camera fields, eye heights (objects.md, characters.md). Same origin and caveats as CHIMVEH | C |
| CHIMANIM | [Halo CE animation graphs spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/animations.md) | r0pi0x/Chimera | Animation selection, slots, blends, cinematic animations. Same origin and caveats as CHIMVEH | C |
| CHIMFX | [Halo CE effects spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/effects.md) | r0pi0x/Chimera | Effects in the tick, per-frame particles, visibility gates, gameplay effects, full pools. Same origin and caveats as CHIMVEH | C |
| CHIMMP | [Halo CE multiplayer rules spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/multiplayer_rules.md) | r0pi0x/Chimera | One multiplayer tick’s order, the 900-tick purge. Same origin and caveats as CHIMVEH | C |
| CHIMHS | [Halo CE health and shields spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/health_shields.md) | r0pi0x/Chimera | Damage in the tick order. Same origin and caveats as CHIMVEH | C |
| CHIMPROJ | [Halo CE projectiles spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/projectiles.md) | r0pi0x/Chimera | First update of new objects, stuck projectiles. Same origin and caveats as CHIMVEH | C |
| CHIMSCN | [Halo CE scenario spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/scenario.md) | r0pi0x/Chimera | Order of object creation at load. Same origin and caveats as CHIMVEH | C |
| HCEHD | [Issue 260: player at the target frame rate](https://github.com/dust08-create/HaloCeHD/issues/260) | HaloCeHD, a Halo CE mod built on others’ reverse engineering | Partial tick order, input per frame; marked provisional by its authors | C |
| OPENCE | [Scripts: room for a tick’s object lists (pull request 120)](https://github.com/OpenCommunityEdition/OpenCE/pull/120) | OpenCommunityEdition | When a tick’s script object lists are reclaimed | C |
| H2HACKS | [Hack 31: revert to multiple checkpoints](https://flylib.com/books/en/2.66.1.56/1/) | Stephen Cawood, Halo 2 Hacks, O’Reilly, 2004 | Halo 2 falling back past the last checkpoint | C |
| HPKEYES | [Keyes (Halo CE level)](https://www.halopedia.org/CE:Keyes) | Halopedia | Revert removed from the menu during a cutscene | C |
| HPH3SKULL | [Halo 3 skulls](https://www.halopedia.org/H3:Skulls) | Halopedia | Iron skull in solo and co-op | C |
| HPIRON | [Iron Skull](https://www.halopedia.org/Iron_Skull) | Halopedia | Halo 2 Iron skull in co-op | C |
| HPSCORE | [Campaign scoring](https://www.halopedia.org/Campaign_scoring) | Halopedia | Score across reverts and Save and Quit | C |
| HPFILM | [Film](https://www.halopedia.org/Film) | Halopedia | Which games rewind campaign films | C |
| H3VIDOC | [Halo 3 ViDoc: Cinema Paradiso (transcript)](https://www.halopedia.org/Halo_3_ViDoc:_Cinema_Paradiso) | Bungie staff, transcribed by Halopedia | Film controls; rewinding described as complex | P |
| MCCREVERT | [Any way to revert to previous checkpoint?](https://steamcommunity.com/app/976730/discussions/0/1744513943990120242) | Steam forum users, 2019 to 2023 | Player reports on falling back in MCC | U |
| C20H2MAT | [Halo 2 materials](https://github.com/Sigmmma/c20/blob/master/src/content/h2/source-data/h2-materials/readme.md) | Reclaimers Library | Portal symbols: one-way, door, vis blocker, sound blocker, AI deafening | C |
| C20HSGX | [Script globals (Halo 2 to Reach)](https://github.com/Sigmmma/c20/tree/master/src/data/hsc) | Reclaimers Library | Debug global names for visibility, audibility, obstruction and reverb | C |
| POLYSOUPT | [Game worlds from polygon soup (slide transcript)](https://slidetodoc.com/advances-in-realtime-rendering-in-games-game-worlds/) | Third-party transcript of the talk keyed POLYSOUP | Halo cells and portals, Reach threads, automatic portals | S |
| ENG08H3 | [Halo 3 outtakes (GDC 2008 audio post-mortem report)](https://www.engadget.com/2008-02-27-halo-3-outtakes-full-metal-jacket-and-ranting-lesbian-space-marin.html) | Engadget | Halo 3 audio threads and voices | S |
| MIXH3 | [Locked and loaded](https://www.mixonline.com/recording/locked-and-loaded-365798) | Mix magazine | Halo 3 environment tool, sound points, ducking | S |
| I3DL2 | [DSFXI3DL2Reverb structure](https://learn.microsoft.com/en-us/previous-versions/windows/desktop/ee416838%28v=vs.85%29) | Microsoft DirectSound reference, not Halo documentation | The twelve I3DL2 reverb parameters, ranges and defaults | O |
| C20H2CINE | [Halo 2 cinematics guides](https://github.com/Sigmmma/c20/tree/master/src/content/h2/guides/cinematics) | Reclaimers Library | Camera points, anchors, relative animations, camera animations | C |
| HPCUT | [Cutscene](https://www.halopedia.org/Cutscene) | Halopedia | Real-time cutscenes, skipping, carried weapons | C |
| HPCUTG | [Cutscene glitches](https://halopedia.org/Cutscene_glitches) | Halopedia | Halo CE cutscenes disturbed by live AI and objects | C |
| HPTHEATER | [Theater](https://www.halopedia.org/Theater) | Halopedia | Film camera limits, rewind by game | C |
| CGW07 | [Making Halo 3 shine](https://www.cgw.com/Publications/CGW/2007/Volume-30-Issue-12-Dec-2007-/Making-Halo-3-Shine.aspx) | Computer Graphics World, December 2007 | Halo 3 cutscenes use the game renderer | S |
| VFXW07 | [Videogame cinematics getting more cinematic](https://www.awn.com/vfxworld/videogame-cinematics-getting-more-cinematic) | VFXWorld, 2007; not opened (HTTP 403), seen in search excerpts only | Halo 3 cinematic pipeline | S |
| H3SAPGW | [Halo 3 Sapien game window](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/tools/sapien/gamewindow) | Microsoft Learn | Editor fly camera | O |
| H3ANAME | [Halo 3 animation naming conventions](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/art/animation/namingconvention) | Microsoft Learn | Mode, class, type and state names, “any”, death and damage names, file types | O |
| C20H3ANIM | [Halo 3 scenery animation import](https://github.com/Sigmmma/c20/blob/master/src/content/h3/guides/object-importing/blender-object-importing/blender-object-creation-animation/readme.md) | Reclaimers Library | “any idle”, graphs rebuilt on import | C |
| C20RANIM | [Reach animation data](https://github.com/Sigmmma/c20/blob/master/src/content/hr/engine/animation-data/readme.md) | Reclaimers Library | Reach animation types and root motion | C |
| BWU100604 | [Bungie Weekly Update, 4 June 2010](https://halo.bungie.org/bwu/index.html?item=280) | Bungie, mirrored by halo.bungie.org | Reach vehicle toughness and damage to riders | P |
| HPHIJACK | [Hijacking](https://www.halopedia.org/Hijacking) | Halopedia | Boarding in each game | C |
| HPELEFLIP | [Elephant flipping](https://www.halopedia.org/Elephant_flipping) | Halopedia; seen only through a search summary | Halo 3 flip prompt | C |
| C20GLOW | [glow (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/tags/glow/readme.md) | Reclaimers Library | Glow paths and particle limits | C |
| C20PSYS | [particle_system (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/tags/particle_system/readme.md) | Reclaimers Library | Particle types and states, jet mode, scale flags | C |
| C20LVOL | [light_volume (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/tags/light_volume/readme.md) | Reclaimers Library | Light volume uses | C |
| H2DMGANIM | [Damage animations (Halo 2)](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/art/animation/animationdamageanims) | Microsoft Learn | Ping and kill animations, directions, regions, fallback order | O |
| H2DECAL | [Halo 2 decals overview](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/art/decals/decalshome) | Microsoft Learn | Four kinds of decal, fading, layers | O |
| H3DECAL | [Decal system (Halo 3)](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/art/decals/decalsystem) | Microsoft Learn | Placing decals, angles, limits | O |
| H2DLIGHT | [Dynamic lights guide (Halo 2)](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/guides/guidedynamiclights) | Microsoft Learn | Dynamic light budget | O |
| H3DLIGHT | [Dynamic lights (Halo 3)](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/individual/dynamiclights) | Microsoft Learn | Cheap and expensive lights, lifetime, attaching by marker | O |
| H2MATFX | [Material effects guide (Halo 2)](https://learn.microsoft.com/en-us/halo-master-chief-collection/h2/guides/guidematerialeffects) | Microsoft Learn | Global and per-object material effects | O |
| H3DMGTAG | [Tagging damage (Halo 3)](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/objects/taggingdamage) | Microsoft Learn | Damage sections, instant responses, breaking constraints | O |
| H3SPARKS | [How Halo 3’s “lots and lots of sparks” got made](https://www.gamedeveloper.com/pc/gamefest-how-i-halo-3-i-s-lots-and-lots-of-sparks-got-made) | Gamasutra, on Steve Scott’s GameFest 2008 talk | Halo 3 effects team, tools and limits | S |
| HPFLOODCF | [Flood combat form](https://www.halopedia.org/Flood_combat_form) | Halopedia | Reanimating and dismembering combat forms | C |
| WIKIRAG | [Ragdoll physics](https://en.wikipedia.org/wiki/Ragdoll_physics) | Wikipedia, uncited on Halo | How each Halo game handled bodies | U |

**Checkpoint, machine, body, difficulty and melee sources.** Facts from HCMCP, OSREC and ASMCHARR are marked as community reverse engineering.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| HCMCP | [HaloCheckpointManager](https://github.com/Burnt-o/HaloCheckpointManager) | Burnt-o, an MCC practice tool | Checkpoint buffers per game, the double-revert flag, checkpoint sizes and headers in MCC on PC | C |
| OSREC | [OpenSauce Halo CE cutscene and unit control headers](https://github.com/MirisWisdom/OpenSauce/tree/master/OpenSauce/shared/Include/blamlib/Halo1/cutscene) | Kornman00 and OpenSauce contributors | Halo CE unit control record, recording events and their encoding, playback entries | C |
| BCH3SAVE | [Creating multiple saves](https://badcyborg.bungie.org/Halo3/CreatingMultipleSaves.html) | Bad Cyborg, halo.bungie.org | Halo 3 profile save; jumping cancels a pending checkpoint | C |
| OCRECDUMP | [Recorded animations research dump](https://opencarnage.net/index.php?/topic/7865-recorded-animations-research-dump/) | Open Carnage forum user; not opened (HTTP 403), seen in a search excerpt only | Halo CE recording event codes | C |
| HPMETRO | [Metropolis (level)](https://www.halopedia.org/Metropolis_%28level%29) | Halopedia | Halo 2 Scarab boarding and foot kills | C |
| HPPROTOS | [Protos-pattern Scarab](https://www.halopedia.org/Protos-pattern_Scarab) | Halopedia | Halo 2 Scarab: scripted, almost invulnerable | C |
| C20H2POD | [Using insertion pods (Halo 2)](https://github.com/Sigmmma/c20/blob/master/src/content/h2/guides/encounters/insertion_pod/readme.md) | Reclaimers Library | Pods carried by a falling machine, doors opened by damage | C |
| ASMCHARR | [Reach character plugin](https://github.com/XboxChaos/Assembly/blob/dev/src/Assembly/Plugins/Reach/char.xml) | Assembly editor | Reach character fields: vitality, upgrades, camouflage perception by difficulty | C |
| HPDIFF | [Difficulty](https://www.halopedia.org/Difficulty) | Halopedia | Difficulty rows by game, Reach co-op scaling, a Butcher quote from the Sybex guide | C |
| HPLEG | [Legendary](https://www.halopedia.org/Legendary) | Halopedia, mostly uncited | What players see change on Legendary | C |
| HPH2SKULL | [Halo 2 skulls](https://www.halopedia.org/H2:Skulls) | Halopedia | Halo 2 skull effects and duration | C |
| HPRSKULL | [Reach skulls](https://www.halopedia.org/Reach:Skulls) | Halopedia | Reach skull effects | C |
| HPCEPR | [Plasma rifle (Halo CE)](https://www.halopedia.org/CE:Plasma_Rifle) | Halopedia, summarising Griesemer’s GDC 2011 talk | Plasma bolt design and Legendary | S |
| GDMAGH3 | [How Halo 3 got Legendary](https://www.gamedeveloper.com/game-platforms/gdmag-q-a-how-i-halo-3-i-got-legendary) | Game Developer, interviewing Francois Boucher-Genesse and Boutros of Bungie | Per-mission difficulty tuning, playtests | P |
| GDC11PR | [Why Bungie spent so long fine-tuning Halo’s plasma rifle](https://www.gamedeveloper.com/design/video-why-bungie-spent-so-long-fine-tuning-i-halo-i-s-plasma-rifle) | Jaime Griesemer, Bungie, GDC 2011; listing read, talk not watched | Plasma bolt speed as the main Legendary tool | P |
| VGC21 | [Halo Infinite was designed for Normal difficulty for the first time](https://www.videogameschronicle.com/news/halo-infinite-was-designed-for-normal-difficulty-for-the-first-time-says-343) | VGC, quoting Stephen Dyck of 343 Industries, 2021 | Earlier games tuned on Heroic | S |
| HPASSN | [Assassination](https://www.halopedia.org/Assassination) | Halopedia | Reach assassinations | C |
| HPHEALTH | [Health](https://www.halopedia.org/Health) | Halopedia | Fall damage by game | C |
| HPAVOID | [Avoid fall damage](https://www.halopedia.org/Avoid_fall_damage) | Halopedia | Fall-damage tricks in Halo CE and 2 | C |
| HPRTU | [Halo: Reach Title Update](https://www.halopedia.org/Halo:_Reach_Title_Update) | Halopedia | Melee bleed-through and sword blocking | C |

**Encounter, aim, flight, command and HUD sources.** Facts from CHIMLOW are marked as community reverse engineering, unreviewed. CANDHUD is a pre-release spec, so what shipped may differ.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| BCFLOOD | [Flood combat tips](https://badcyborg.bungie.org/Halo/CombatTips/Flood.html) | Bad Cyborg, halo.bungie.org | Halo CE combat forms getting up, infection forms and carriers in play | C |
| HMACTV | [How do you create .actor_variants?](https://halomaps.haloman30.com/index.cfm%3Fpage=topic&topicID=37937) | Halo Maps forum user, 2011 | Halo CE actor and variant field meanings as one modder understood them | C |
| HMRESP | [Squad respawn threads](https://halomaps.haloman30.com/index.cfm%3Fpage=topic&topicID=42853) | Halo Maps forum users; not opened, seen in search excerpts only (also topics 8681, 50072 and 50626) | Halo CE squad respawn counts as modders used them | C |
| HPELITE | [Sangheili gameplay](https://www.halopedia.org/Sangheili/Gameplay) | Halopedia | Elite charging, raging and stealth by game | C |
| HBOCAMO | [Keyes’ Corner: unlimited camo](https://halo.bungie.org/tipsntricks/kc/?sec=uc) | halo.bungie.org | Halo CE AI near a permanently camouflaged player | C |
| HB0811 | [The Halo Bulletin: 8/31/11 (archived copy)](https://halo.bungie.org/halobulletins/13) | 343 Industries, 31 August 2011 | Reach bloom as the error cone, 85% and 0% bloom, shield bleed-through | O |
| HPSHIELD | [Energy shielding](https://www.halopedia.org/Energy_shielding) | Halopedia | Shield recharge delay and refill time per game | C |
| C20ADVSCR | [Advanced techniques (Halo CE scripting)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/scripting/advanced-scripting/readme.md) | Reclaimers Library | The while-loop idiom credited to Halo 2 command scripts | C |
| C20HUDX | [grenade_hud_interface, hud_number and shared HUD type fields](https://github.com/Sigmmma/c20/tree/master/src/data/structs/h1/tags) | Reclaimers Library (grenade_hud_interface.yml, hud_number.yml, hud_interface_types.yml) | Halo CE grenade HUD, digits, anchors, flashing, meters, overlay effectors | C |
| C20HMT | [hud_message_text](https://github.com/Sigmmma/c20/blob/master/src/content/h1/tags/hud_message_text/readme.md) | Reclaimers Library | Halo CE HUD message tag, button tokens, scripted help text | C |
| C20H3CHUD | [chud_definition (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/tags/chud_definition/readme.md) | Reclaimers Library, from Assembly notes | Halo 3 widget collections, state, placement, animation and render data | C |
| CHIMLOW | [Halo CE low-shield, low-health and damage cues spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/low_health.md) | r0pi0x/Chimera | Warning sounds, plate flashes, damage arrows, missing effects. Same origin and caveats as CHIMVEH | C |
| CANDHUD | [Halo 3 HUD specification (portfolio page)](https://david-candland.squarespace.com/halohud) | David Candland, UI/UX director; a pre-release design spec on his personal portfolio page, which does not name the employer | Halo 3 HUD goals: damage gradients and arrows, messages, tracker, waypoints, warnings, sphere mapping. What shipped may differ | P |
| HPHUD | [Heads-up display](https://www.halopedia.org/Heads-up_display) | Halopedia | HUD per game, tracker ranges, Reach shield warning | C |
| HPNAV | [Navigation point](https://www.halopedia.org/Navigation_point) | Halopedia | Waypoint colours per game | C |
| HPFLASH | [Flashlight](https://www.halopedia.org/Flashlight) | Halopedia | Flashlight battery and auto-off, replacement by VISR and night vision | C |

**Flight, command, music, sound and verification sources.** Facts from CHIMSND are marked as community reverse engineering, unreviewed. The Halopedia Halo CE weapon and melee pages take their values from the editing kit’s tags, so they confirm tag values but not how the engine uses them. POPMECHU is an unofficial copy whose original was not found. The halo.bungie.org transcript of O’Donnell’s GDC 2002 talk is cited as AUDIO02, the same talk.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| HMSENT | [Sentinel “flying but was placed in a non-3d-firing-position encounter”](https://halomaps.haloman30.com/index.cfm%3Fpage=topic&topicID=18337) | Halo Maps forum, June 2008 | Sapien’s warning for flyers outside 3D encounters, and the flag that fixes it | C |
| ISLAWART | [Dude, where’s my Warthog? From Pathfinding to General Spatial Competence (slides)](https://www.slideserve.com/jerrod/dude-where-s-my-warthog) | Damián Isla, Bungie; a third-party upload whose venue and year are not shown | The talk H2SPACE adapts: ground mesh, airborne waypoint network, hints, reference frames | S |
| BWU070323 | [Bungie Weekly Update, 23 March 2007](https://www.halo.bungie.org/bwu/index.html?item=119) | Bungie, mirrored by halo.bungie.org | Halo 3 distant air battles by flocking, real craft, birds | P |
| HSWAI | [The artificial intelligence of Halo 2 (archived)](https://web.archive.org/web/2008id_/http://electronics.howstuffworks.com/halo2-ai.htm) | Chris Butcher, Bungie, interviewed by HowStuffWorks, November 2004 | Firing points as designer-placed destinations, pathfinding by object size; nothing on flight | P |
| DYCK10 | [Seven questions with Bungie’s Max Dyckhoff](http://www.rampancy.net/comment/26909) | Max Dyckhoff, Bungie, on Rampancy, August 2010 | Firing points filtered by vehicle or infantry; Reach flyers off firing points | P |
| HMCMDL | Command list threads: [AI problems](https://halomaps.haloman30.com/index.cfm%3Fpage=topic&topicID=20051), [AIs stopping part way through command list](https://halomaps.haloman30.com/index.cfm%3Fpage=topic&topicID=35133) and [AI command list problem](https://halomaps.haloman30.com/index.cfm%3Fpage=topic&topicID=44536) | Halo Maps forum users, 2008 to 2013 | Halo CE command lists in practice: initiative, waits, advancing, BSP index | C |
| CHIMSND | [Halo CE sounds spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/sounds.md) | r0pi0x/Chimera | Looping-sound playback, chunk chains, class table, ducking, background sound; marked as a draft. Same origin and caveats as CHIMVEH | C |
| EVANS19 | [Analyzing and designing dynamic music systems for games](https://etheses.whiterose.ac.uk/27365/) | Richard Evans, PhD thesis, University of York, 2019, with a Halo CE data table | Observed music in play on The Pillar of Autumn: segments, triggers, fade-outs, deaths | S |
| POPMECHU | [Halo: Reach audio (unofficial copy of a 2010 Popular Mechanics article)](https://plasticvariety.pages.dev/posts/halo-reach-audio-sound-mixing-in-halo-reach276134) | Unknown mirror; the original was not found | Claimed music layer counts | U |
| INVSND | [Invader sound compile step](https://github.com/SnowyMouse/invader/blob/master/src/tag/parser/compile/sound.cpp) | Snowy Mouse | Halo CE default distances and scale modifiers by sound class | C |
| HPCEPIS | [Pistol (Halo CE)](https://www.halopedia.org/CE:Pistol) | Halopedia, from the kit’s tags | Autoaim, magnetism, speed, range, rate of fire | C |
| HPCEAR | [Assault rifle (Halo CE)](https://www.halopedia.org/CE:Assault_Rifle) | Halopedia, from the kit’s tags | Autoaim, magnetism, speed, range | C |
| HPCESG | [Shotgun (Halo CE)](https://www.halopedia.org/CE:Shotgun) | Halopedia, from the kit’s tags | Autoaim, magnetism, pellet speeds | C |
| HPCESR | [Sniper rifle (Halo CE)](https://www.halopedia.org/CE:Sniper_Rifle) | Halopedia, from the kit’s tags | Zoom-only aim assist, speed, range | C |
| HPCENDL | [Needler (Halo CE)](https://www.halopedia.org/CE:Needler) | Halopedia, from the kit’s tags | Campaign and multiplayer needle speed, tracking and range | C |
| HPCERL | [Rocket launcher (Halo CE)](https://www.halopedia.org/CE:Rocket_Launcher) | Halopedia, from the kit’s tags | Aim assist, rocket speed, a note that the autoaim angle is the full-strength limit | C |
| HPCEFT | [Flamethrower (Halo CE)](https://www.halopedia.org/CE:Flamethrower) | Halopedia, values as of MCC’s June 2021 patch | Aim assist, heat, rate of fire | C |
| HPCEMEL | [Melee (Halo CE)](https://www.halopedia.org/CE:Melee) | Halopedia, from the kit’s melee damage effects | Melee damage, speed floor, radius, material modifiers | C |
| HPFDR | [Fall damage reduction](https://www.halopedia.org/Fall_damage_reduction) | Halopedia | Steep landings, Banshee entry, crouching | C |
| BCSHIELD | [Shield and health](https://badcyborg.bungie.org/Halo/CombatTips/ShieldAndHealth.html) | Bad Cyborg; player timings on a PAL Xbox | Halo CE shield delay and recharge by difficulty | C |
| HRUNSCE | [Halo: Combat Evolved](https://wiki2.haloruns.com/Halo_Combat_Evolved) | HaloRuns speedrunning wiki | Strafe and diagonal speed, PAL speed, PC aim assist | C |
| INVGLOBC | [Invader globals compile step](https://github.com/SnowyMouse/invader/blob/master/src/tag/parser/compile/globals.cpp) | Snowy Mouse | Falling speeds worked out from distances | C |
| INVMCGC | [Invader collision compile step](https://github.com/SnowyMouse/invader/blob/master/src/tag/parser/compile/model_collision_geometry.cpp) | Snowy Mouse | Shield recharge rate per tick | C |
| XBOX0315 | [3.3.15: Halo: The Master Chief Collection content update notes](https://news.xbox.com/en-us/?p=8440) | Xbox Wire, 343 Industries, March 2015 | Aim assist fix in the original Halo | O |

**Collision and level structure sources.** Facts from CHIMCOLL and CHIMBSP are marked as community reverse engineering, unreviewed. The Halopedia glitch and ride pages (HPFLOAT, HPBUMP, HPELEV, HPPHRIDE, HPPELRIDE, HPPELICAN, HPSUPERB) report player observations. BWU040423 is a mirror whose original was not found. Halopedia’s invisible wall page is cited as HPWALL.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| CHIMCOLL | [Halo CE collision spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/collision.md) | r0pi0x/Chimera | Point test and line trace through the collision tree, surface flags honoured by each query, the keep-location step, the pill mover, the broken-surface bits, flag counts on the disc and the sealed multiplayer shells. Same origin and caveats as CHIMVEH | C |
| CHIMBSP | [Halo CE structure BSP spec](https://github.com/r0pi0x/Chimera/blob/main/specs/halo_ce/structure_bsp.md) | r0pi0x/Chimera | Leaves and clusters, the camera’s cluster, the visibility table, the sound cluster data, breakable surfaces and materials drawn only while intact. Same origin and caveats as CHIMVEH | C |
| HRGR2 | [FBX to GR2 (Halo Reach)](https://learn.microsoft.com/en-us/halo-master-chief-collection/hr/art/fbxtogr2) | Microsoft Learn | Reach mesh types, face modes and sides, flags on instanced meshes, portal flags | O |
| H3REGPERM | [Halo 3 objects: setting up regions and permutations in 3ds Max](https://learn.microsoft.com/en-us/halo-master-chief-collection/h3/objects/settingregionpermutations) | Microsoft Learn | Collision and physics models per permutation; permutations per damage state | O |
| C20SAPCR | [Sapien crashes (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/h1-ek/h1-sapien/crashes.yml) | Reclaimers Library | Firing positions outside the BSP | C |
| C20H4AIR | [Vehicle airprobe usage (Halo 4)](https://github.com/Sigmmma/c20/blob/master/src/content/h4/guides/vehicle-airprobe-usage/readme.md) | Reclaimers Library | The early mover flag needed for vehicle air probes | C |
| C20H3PHYS | [H3 object importing guide: physics](https://github.com/Sigmmma/c20/blob/master/src/content/h3/guides/object-importing/blender-object-importing/blender-object-creation-physics/readme.md) | Reclaimers Library (PepperMan) | Physics model against collision model, convex shapes, crates | C |
| FRBOUND | [Safe zones and kill zones](https://forgingreach.blogspot.com/2011/06/safe-zones-and-kill-zones.html) | Forging Reach blog, June 2011 | Reach Forge hard and soft safe and kill boundaries, the 10 s warning, which wins where they overlap | C |
| BWU010706 | [Bungie Weekly Update, 6 July 2001](https://www.halopedia.org/Bungie_Weekly_Update/07-06-01) | Matt Soell, Bungie; transcript on Halopedia | Vehicles fall when the glass under them breaks | P |
| BWU010316 | [Bungie Weekly Update, 16 March 2001](https://www.halopedia.org/Bungie_Weekly_Update/03-16-01) | Matt Soell, Bungie; transcript on Halopedia | Projectiles collide with two-sided surfaces such as glass | P |
| BWU040423 | [Bungie Weekly Update, 23 April 2004 (French mirror)](https://wiki.halo.fr/Chronique:BWU_23/04/2004) | Bungie, mirrored by WikiHalo; the original was not found | Breakable glass made to work over the network for Halo 2 | P |
| MCVHAVOK | [Halo 3 developed using Havok Physics](https://mcvuk.com/development-news/halo-3-developed-using-havok-physics-2/) | MCV, 3 October 2007, quoting Bungie’s Eamon McKenzie | Havok in Halo 3, a vendor announcement with no technical detail | P |
| HPH3ENG | [Halo 3 Engine](https://halopedia.org/Halo_3_Engine) | Halopedia | Resting objects skip physics until disturbed; quotes a Bungie Forge guide | C |
| HPFLOAT | [Floating vehicles/player glitch](https://www.halopedia.org/Floating_vehicles/player_glitch) | Halopedia | Halo 3 physics sleep: floating players and Brutes | C |
| HPBUMP | [The Bump](https://halopedia.org/The_Bump) | Halopedia | Halo 3 objects jolting near players | C |
| HPELEV | [Elevator glitch](https://www.halopedia.org/Elevator_glitch) | Halopedia | A Halo 3 and ODST player standing on another’s head | C |
| HPPHRIDE | [Phantom riding glitch](https://www.halopedia.org/Phantom_riding_glitch) | Halopedia | Riding Phantoms in Halo 2 and 3 | C |
| HPPELRIDE | [Riding a Pelican](https://www.halopedia.org/Riding_a_Pelican) | Halopedia | Riding Pelicans, Halo CE to Reach | C |
| HPPELICAN | [Ride in Pelican](https://halopedia.org/Ride_in_pelican) | Halopedia | Pelican rides by level, Halo CE to Reach | C |
| HPSUPERB | [Super bouncing](https://www.halopedia.org/Super_bouncing) | Halopedia | Halo 2 push-out from seams, and its dependence on frame rate | C |
| MCCBOUNCE | [MCCBounceEnable readme](https://github.com/Daylonz/MCCBounceEnable) | Daylonz, a community tool for MCC | Halo 2 Classic’s tick rate and super bounces; its author calls the explanation unconfirmed | C |

**Limits, damage, allies, AI use and scripting sources.** Facts from the CHIM keys, CHIMOBJ’s characters page included, are marked as community reverse engineering, unreviewed. HPDMGTYPE copies the editing kits’ damage tables and has no second source. TTH3AI was read only through search summaries, and VGREACH relays Game Informer. Griesemer’s plasma rifle talk keeps its key GDC11PR.

| Key | Source | Author | Covers | Label |
| --- | --- | --- | --- | --- |
| RVIDOC | [Halo: Reach ViDoc: Once More Unto the Breach (transcript)](https://www.halopedia.org/Halo:_Reach_ViDoc:_Once_More_Unto_the_Breach) | Bungie staff, transcribed by Halopedia | Reach AI and vehicle counts; colliding particles in Halo 3 against Reach | P |
| VGREACH | [Halo: Reach built on overhauled game engine](https://www.videogamer.com/news/halo-reach-built-on-overhauled-game-engine) | James Orry, VideoGamer, 12 January 2010, relaying Game Informer | Reach’s 40 AI and 20 vehicles | S |
| TTH3AI | [Halo 3 modder bypasses AI limit with 100 dynamically spawned enemies](https://www.tweaktown.com/news/82369/halo-3-modder-bypasses-ai-limit-with-100-dynamically-spawned-enemies/) | TweakTown; seen only through search summaries | A Halo 3 limit of about 40 AI | S |
| HPFORGE3 | [Forge/Halo 3](https://www.halopedia.org/Forge/Halo_3) | Halopedia | Forge item limit, budget, run-time minimum and maximum | C |
| HPDMGTYPE | [Damage types](https://www.halopedia.org/Damage_types), with its table pages for [Halo 2](https://www.halopedia.org/Damage_table/H2), [Halo 3](https://www.halopedia.org/Damage_table/H3), [Halo 3 Tilt](https://www.halopedia.org/Damage_table/H3_tilt) and [Reach](https://www.halopedia.org/Damage_table/HR) | Halopedia, copying the editing kits’ damage tables | Damage tables by game, general and specific damage, the Tilt table | C |
| C20CDMG | [continuous_damage_effect (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/tags/continuous_damage_effect/readme.md) | Reclaimers Library | An unused tag that shakes players near a sound | C |
| BWU070316 | [Bungie Weekly Update, 16 March 2007](https://www.halo.bungie.org/bwu/index.html?item=118) | Bungie, mirrored by halo.bungie.org | Halo 3 gunners aim where the driver looks; Marines judge vehicles before diving | P |
| C20H2ADV | [Advanced encounter (Halo 2)](https://github.com/Sigmmma/c20/blob/master/src/content/h2/guides/encounters/advanced_encounter/readme.md) | Reclaimers Library | Allies following the player within and across zones | C |
| HPINVMAR | [Invincible Marines](https://www.halopedia.org/Invincible_Marines) | Halopedia | Scripted invincible Marines; Johnson and the Arbiter knocked down | C |
| HPNPC | [Non-playable character](https://www.halopedia.org/Non-playable_character) | Halopedia | Weapon swapping with allies; NPC ammunition and reloads | C |
| HPEQUIP | [Equipment](https://www.halopedia.org/Equipment) | Halopedia | Halo 3 and ODST equipment used by Brutes | C |
| HPUNARM | [Unarmed Marines](https://www.halopedia.org/Unarmed_Marines) | Halopedia | Halo 2 Marines refusing offered weapons | C |
| HPARMAB | [Armor ability](https://www.halopedia.org/Armor_ability) | Halopedia | Reach AI using armour abilities | C |
| C20H3SPAWN | [AI spawning guide (Halo 3)](https://github.com/Sigmmma/c20/blob/master/src/content/h3/guides/units/spawning/readme.md) | Reclaimers Library | Squads, fire teams, initial weapon, starting points | C |
| C20H1SCR | [Scripting (Halo CE)](https://github.com/Sigmmma/c20/blob/master/src/content/h1/scripting/readme.md) | Reclaimers Library | How Bungie’s levels split their script files; music requested through flag globals | C |
| C20HSVT | [Halo CE script value types](https://github.com/Sigmmma/c20/blob/master/src/content/h1/scripting/value_types.yml) | Reclaimers Library | Every Halo CE value type, enum values, object list behaviour | C |
| C20SPG | [Singleplayer design tutorials](https://github.com/Sigmmma/c20/blob/master/src/content/h1/guides/singleplayer/tutorials.yml) | Reclaimers Library, listing community tutorials | Tutorials on AI that follow the player and on dropships | C |

Talks listed in PUBS but not opened for this document: Yaohua Hu on lightmap compression, Mat Noguchi on running Halo 3 without a hard drive and on ten years of the tag system, Max Dyckhoff’s two Halo 3 AI talks, and the Reach animation and effects talks. Read each before building the matching subsystem.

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

## Build flavours and engineering infrastructure

Blam is built along two independent axes, where content comes from and how much checking is compiled in, and Bungie backed it with a farm that automated builds, bakes and tests.

**Build flavours.**

- Content source is one axis: a build either loads loose tags or loads compiled cache files. \[P, NOTES2\]
- The official mod kits include a development build of the game that runs from tags. It has fewer features than the shipping game and cannot play networked multiplayer. \[O, MODKIT\]
- The community names the kit builds by both axes. The original Halo CE kit shipped “tag test” builds, and the remastered kit ships “tag play” builds. \[C, C20TOOL\]
- Play builds are optimised compiles and are noticeably faster than the test builds they replaced. \[C, CEKIT\]
- Tool builds carry asserts. A command-line flag turns them off for speed, which is advised only once the data is known to be clean. \[C, C20TOOL, CEKIT\]
- Debug and shipping builds share data layouts, so a save from one loads in the other. \[P, NOTES2\]
- Blamite, a from-scratch engine in this style, uses a two-keyword scheme: tag or cache, then debug, test or release, with release available only for cache. That is Blamite’s design; the page does not claim it is Bungie’s. \[C, BLAMBUILD\]
- Bungie’s full internal matrix of build flavours is not documented in any source opened. \[open question\]

**Diagnostics built into the tools.**

- A text file of console commands runs at startup, and a second file can be named on the command line. Dedicated servers are configured this way. \[C, C20ARGS\]
- Command-line arguments cover windowing, networking, enabling the developer console and enabling developer-only commands. \[C, C20ARGS\]
- The cache build writes a report folder per level, including a log and a dump of every tag included. An option logs every tag loaded. \[C, C20TOOL\]
- Geometry import errors are written out as 3D files that can be opened to see where the problem is. \[C, C20TOOL\]
- Invalid input is logged as an error where the older tools threw an exception. \[C, CEKIT\]
- The tool can check a built map, check shaders, export tags to readable formats and generate the script function reference. \[C, C20TOOL\]
- The tag-loading game build shows errors and warnings while loading and offers debug visualisation in the level. \[O, H3QS\]
- The engine keeps rolling game-state snapshots for reproducing crashes. \[P, NOTES2\]
- Reach built its network profiler into the replay system. \[S, NETR-A\]

**The build and bake farm (Halo 3).** From FARM, session notes on a Bungie talk. \[S\]

- About 180 rack machines ran roughly 300 processes. It was the third generation: manual on Halo 1, automated but split into separate systems on Halo 2, and unified on Halo 3.
- Jobs: game and tool binaries, lightmaps, level content builds into shippable files, cube maps (which needed console dev kits in the farm), shader compilation, automated tests and machine maintenance.
- It is one system with plug-in workflows. Each workflow is a separately loaded module with a client part and a server part, so a crash stays inside its job.
- One central server owns job state and persists it. Workers talk only to that server, through database tables that senders write and recipients poll. A web front end sits on top.
- Binary builds are incremental by default, run on demand for developers and nightly on a schedule.
- Every build keeps a snapshot of its source and symbols. Symbols go to a symbol server and binaries are stamped so a debugger fetches the matching source automatically.
- A status page shows each build configuration, turns red on failure and links the log and the list of changed files.
- A farm build took about 15 minutes.
- Lightmaps were the heaviest job. The lightmapper was written to run on the farm: work is split into chunks, sent to machines and merged. Designers start a bake from their tools and see which parts of a level are up to date.
- Totals reported: 50,000 jobs, of which 11,000 were binary builds and 9,000 lightmap jobs. Lightmap time fell from days to a few hours.
- Lessons reported: automation removed human error and bought iteration time; database messaging was reliable but hard to scale and a single point of failure; start small with simple, widely used jobs; one person ran the farm.

**Related facts elsewhere in this document.** Level geometry import took 15 to 30 minutes and a cache build needed about 1 GB and several minutes, which is why both moved to the farm (build pipeline section). The mod kit runs the Halo 3 lightmapper through a local farm script. \[O, H3QS\]

**Guidance.**

- Define both axes on day one: content source (loose or packed) and check level (debug, optimised with checks, shipping). Keep data layouts identical across check levels. \[D\]
- Validate content at import so the runtime can trust it, and keep runtime asserts in every build except shipping. \[D\]
- Make every long job (lighting, navigation, cache build) chunked and resumable from the start, even while it runs on one machine. \[D\]
- On every commit, build all configurations and run the replay and state-hash tests headless. \[D\]
- Keep a source and symbol snapshot per build, and make a crash report include the last game-state snapshot and the input recording. \[D\]
- Provide a startup command file, a console, and a generated reference for console and script functions. \[D\]
- Write import errors as files a person can open and look at, not only as log lines. \[D\]

## Memory model and game state

All simulation data lives in one fixed buffer made of fixed-capacity pools, and everything in it is addressed by a checked handle. The first five subsections are Halo 2, from TECH2 and NOTES2; the two limits subsections cite their own sources. \[P\]

**Allocation rules.**

- Each system reserves its memory at startup or at level load, in a fixed order. There are no global constructors.
- Gameplay performs no general heap allocation. Every allocation comes from a fixed-capacity array or a pool allocator, so every failure case is bounded.
- Systems have separate memory compartments, so one system running out cannot corrupt another. Bungie said this makes each failure testable on its own and keeps the game deterministic when memory runs short. \[P, NOTES2\]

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
- Halo 2’s budget on the 64 MB Xbox: 13.9 MB of static globals (kernel, executable, globals, heap and libraries), 4 MB of game state, 3 MB of networking in multiplayer only, and 12 MB or less of tag resources, the global buffer plus the largest zone. The other 36 to 40 MB were dynamic caches. \[P, TECH2, NOTES2\]
- It holds players, objects, physics state, AI, scripting and the state that tracks playing sounds.
- It also holds presentation state known not to be deterministic that must survive a save: the camera, which controller drives which player, particle systems and the HUD.

**Saving and loading.**

- A save writes the buffer as one chunk, in under a second even synchronously; it can also be written asynchronously.
- A load checks a checksum, version and level identity, reads the chunk over live memory, then runs fix-up steps that reconnect players to controllers and reset sound, I/O and networking.
- A save stays loadable across debug and release builds, and across versions, as long as structures, load order and content are unchanged. That makes saves a debugging tool.
- The engine kept copies of game state taken every second and every 30 seconds to reproduce crashes.

**Physics middleware exception.**

- Havok could allocate unpredictably within a step, so it had a fixed reserve with overflow tiers borrowed from rendering and then from the texture cache.
- The first overflow tier borrows a temporary buffer from rendering and shows nothing; the second evicts textures from the runtime cache, which shows. More than 10 MB allocated inside one step crashes the game, though Bungie never saw it happen. The usual causes are overlapping objects, complex collisions between many bodies and large simulation islands. \[P, NOTES2\]
- Most Havok state was kept out of game state and rebuilt from it on every load. Because saving also rebuilt it, saving could change later world events.

**Limits and full pools (Halo CE).** Facts from the CHIM keys are community reverse engineering, unreviewed, and C20STATE’s table sizes are community reverse engineering.

- Besides the tables listed under Death and cleanup, game state holds 256 cached object render states, 256 swarm components beside the 32 swarms, 256 AI pursuits and 8 mounted-weapon units. The remastered build changed only one runtime table, antennas from 12 to 24. \[C, C20STATE; community reverse engineering\]
- The 256 render states match the original PC engine’s limit of 256 visible objects, while the simulation holds 2,048 (see Halo CE rendering). AI paths cannot run further than 3,276.7 world units. \[C, CHIMREAD, C20STATE, C20AI\]
- Each pool has its own rule when full. Effects (256): a new effect is not made, except that one flagged “required for gameplay” frees the first effect without the flag and takes its slot. \[C, CHIMFX; community reverse engineering, unreviewed\]
- Effect locations (512): the effect’s extra locations are dropped. Particles (1,024), particle systems (64), contrails, contrail points and lights fail to be made, with no message, and system particles (512) stop emitting. At most 128 lights and 512 particle groups are drawn a frame, and the rest are skipped. \[C, CHIMFX; community reverse engineering, unreviewed\]
- Decals: a random draw locks about 10% of new decals against recycling. A new decal takes geometry pages from the least recently used unlocked decals, which vanish; the cache holds 2,560 pages of 64 bytes, one quad a page, against c20’s rough 16 × 2,048 vertices. Past 512 locked decals, locks are released at random, about 41% each plus any decal outside the level, until 256 remain. \[C, CHIMFX; community reverse engineering, unreviewed\]
- With more than one local player, particle counts above 6 per entry and particle lifespans above 0.7 s are divided by the number of local players. \[C, CHIMFX; community reverse engineering, unreviewed\]
- Sound voices are fixed pools: 51 positional mono, 10 flat mono, 10 stereo at 22,050 Hz and 10 stereo at 44,100 Hz. c20 gives 26 positional channels instead (see Halo CE sound). \[C, CHIMSND, C20SOUNDSYS; community reverse engineering, unreviewed for CHIMSND\]
- Each sound class caps copies per sound tag and per owning object, usually 4 and 1, and 6 and 4 for projectile impacts. At a cap, a new sound takes the oldest voice of the same sound if that voice is older than the class’s preemption time and not more than about 1 world unit closer; otherwise the new sound is dropped. \[C, CHIMSND; community reverse engineering, unreviewed\]
- With no cap reached and no free voice, a new sound takes the voice of a lower class priority, or of equal priority and further away, or is dropped. Priorities run from 6, scripted dialogue to the player, down to 1, ambience and machinery. A speaker’s new line cuts off its earlier one. \[C, CHIMSND; community reverse engineering, unreviewed\]
- An object makes at most 8 attachments and 4 object functions; any more are ignored. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- Script limits, original kit then remastered kit: 19,001 then 32,767 syntax nodes; 512 then 1,024 scripts; 128 then 512 globals; 256 then 512 tag references; 256 KB then 800 KB of script strings; source files of 256 KB then 1 MB each; 8 then 16 source files. \[C, C20LIMITS, C20SCNRF\]
- The node limit counts the merged scenario, children included, so a parent that compiles alone can fail once its children’s scripts are added. Over the file limit, Sapien silently loads only the first 8 or 16 files, with no error unless compiling then fails. \[C, C20LIMITS\]
- Each script thread’s stack is 1,280 bytes, about 10 to 16 levels of nesting. Release builds do not check for overflow, so a deep script writes into other threads’ stacks, and a victim can wake early, switch BSP, make objects flicker or crash the game. Lower-optimisation builds stop with a corrupted-stack error. Console commands share script memory, so one can rarely overflow into a mission script. \[C, C20LIMITS\]
- Script globals and the engine’s external globals share the 1,024-slot global table. \[C, C20LIMITS, C20STATE\]
- Placements in the original kit: 2,000 scenery, 128 bipeds, 128 weapons, 256 equipment, 400 machines, 100 controls, 500 light fixtures and 256 sound scenery. Vehicles are 80 by c20, 256 in the remaster; Invader’s definitions give 256 for vehicles and every palette, which look like the remaster’s figures. \[C, C20SCNRF, INVADER\]
- Each object palette holds 100 entries, 256 in the remaster, and named objects 512, 640 in the remaster. Unmodified Sapien places at most 128 bipeds, and c20 says AI should come from encounters, which scale by difficulty. \[C, C20SCNRF\]
- AI blocks: 128 encounters, 64 actor palette entries, 128 conversations of up to 8 participants and 32 lines, and 128 each of AI animation, script and recording references. A squad has up to 64 move positions by c20 and 32 by Invader. \[C, C20SCNRF, INVADER\]
- Other scenario blocks: 256 trigger volumes, 256 BSP switch volumes, 512 cutscene flags, 512 camera points, 64 cutscene titles, 128 device groups, 16 child scenarios, 200 netgame flags and 256 player starting locations and profiles. The BSP block allows 32, but the game takes 16. \[C, C20SCNRF\]
- Sapien runs with five times the game’s object count and object memory (2,048 × 5), because objects that scripts create later all exist at once in the editor. Even so, the first campaign level’s merged scenario overflows Sapien and fills the log with garbage collection errors. \[C, C20SAPIEN, C20H1A\]
- Tag space is 22 MiB on Xbox, 23 MiB on PC and Custom Edition and 64 MiB in the remaster. It holds every tag that is not streamed plus the largest BSP, since one BSP is loaded at a time, and a map holds at most 65,535 tags. Tool refuses a map over the limit, and a map near it can fail to load in another language, whose resources are larger. \[C, C20MAPS\]
- The remastered tools log an error when swarm actors use firing-position combat, which crashes the game unless “always charge” is set. \[C, C20H1A\]

**Limits from Halo 2 to Reach.**

- No published source gives Halo 2’s, Halo 3’s or Reach’s runtime table sizes. Microsoft’s Halo 3 script overview says only that the engine manages a fixed number of objects. \[O, HS3\]
- Halo 3 allowed 256 effects at once. A magazine demo hit the limit and a Scarab’s effects did not draw, which made the effects team take the budget seriously. \[S, H3SPARKS\]
- Steve Scott said Halo 3 could collide at most about 100 particles, against thousands in Reach. \[P, RVIDOC\]
- Halo 3 already has throttles keyed by player count: `set_performance_throttle` and `get_performance_throttle` take a name and a player count, and ODST and Reach keep them. \[C, C20HSDOCX\]
- Halo 3’s throttle tag has a row for each of 1 to 4 split-screen players. A row sets effect and water level of detail, decorator, object and decal fade distances, the most CPU and GPU dynamic lights, extras fading quickly, and the most shadow-casting objects. Reach adds rows for 1 to 3 extra players on other machines, and its note says split-screen rows should be harsher. \[C, ASMTAGS; community reverse engineering\]
- Each Halo 3 multiplayer weapon, vehicle and placed crate has a quota, the most of that type on the map at once, and every instance of a type must carry the same quota. Bungie suggests 2 or 3 for power weapons, 6 for a Mauler, 32 for grenades, 2 for equipment that respawns in 60 to 90 s, and for crates the number placed, or they respawn oddly. \[O, H3MPSET\]
- Each Halo 3 map has a fixed memory allowance. Weapons, vehicles and other objects were cut case by case to fit, and Microsoft says every map lost something. \[O, H3MPSET\]
- Halo 3 Forge caps a map variant at 640 items, and default items count even after deletion, so players moved them aside instead. A map also has a spending budget, up to 10,000 on Sandtrap, and per-item run-time minimums and maximums; going over a run-time maximum was a known budget exploit. \[C, HPFORGE3\]
- A news report says Halo 3 capped AI at about 40 enemies on screen, and that a modder got past it by streaming actors in and out by script. \[S, TTH3AI\]
- Reach’s ViDoc: Marcus Lehto said the team wanted twice as many characters, vehicles and weapons, which took big changes to AI handling, and Chris Opdahl described four Spartans, the player and eight Marines against about thirty Covenant. Game Informer, through VideoGamer, reported enemies per fight doubled from 20 to 40, with up to 20 vehicles at once. \[P, RVIDOC; S, VGREACH\]

**Guidance.**

- Use 64-bit handles or 32-bit index plus 32-bit generation if pool sizes may exceed 65,536. \[D\]
- Do not rely on a fixed base address. Store handles and offsets only, never raw pointers, inside game state so the buffer is position-independent. \[D\]
- Keep the physics state inside game state so that saving has no side effects. \[D\]
- Keep rolling snapshots from day one; they make determinism bugs reproducible. \[D\]
- Give each pool its own full-pool rule, written in its tag or doc, as Halo did: refuse and log for simulation objects, as Ring does now; let gameplay-critical effects evict cosmetic ones; recycle the least recently used decal; take sound voices by priority. Every simulation rule depends only on block state, such as evicting the lowest-index effect not marked required for gameplay, never on what is drawn. \[D\]
- Add Halo CE’s “required for gameplay” flag to Ring’s effect tag, so an explosion’s damage never silently fails to spawn when the 256 slots are full; a flagged effect evicts an unflagged one in a fixed order. Determinism impact: a re-baseline only when a level first fills the pool. \[D\]
- Ring’s 2,048 objects match Halo CE. Its 64 bipeds sit below Halo CE’s 256 actors but fit Bungie’s 20 to 25 actors a fight in Halo CE and about 40 in Reach, so keep 64 for now and give Flood-style swarms their own small pool, as Halo CE did, so infection forms never use biped slots. Pool sizes stay the developer’s call. \[D\]
- Keep scenario limits as tag block maximum counts that Builder refuses past with a clear message. Do not copy Sapien’s fivefold editor allowance: Builder is the game, and a bigger editor pool would hide real overflows. Keep the check that placements plus the pool stay under the object maximum. \[D\]
- Before Jolt’s 672 KB snapshot buffer overflows, collect garbage deterministically, the oldest loose dropped weapons and crates first in slot order and only those far from every player, judged from block state; then refuse new moving bodies rather than throw mid-save. \[D\]
- Keep per-player-count throttles, like Halo 3’s and Reach’s throttle tag, wholly outside the block, since they change only what is drawn. \[D\]

## Main loop, fixed tick and determinism

The simulation advances in fixed steps and its result depends only on the previous game state plus player input.

**Tick.**

- Halo 1 ran 30 simulation ticks per second, one tick for every two screen refreshes. \[P, NET12\]
- Script timing in Halo 3 is still counted in ticks at 30 per second. \[O, HS3\]
- Halo 2’s AI was built to update at 30 Hz or better. \[P, AI2\]
- Output waits for the tick. Each major system in the Halo engines had its own thread; in Reach the simulation, rendering and audio had one each. While tick N simulates, the renderer draws the previous frame. No output starts until the tick ends and the whole game state has been copied to a mirror, about 10 MB a frame in Reach, physics and animation state included. Visibility then runs serially on that copy. Bungie called the copy costly but simple to code for. \[P, TAT15; S, POLYSOUPT\]
- Reach’s simulation ran at 30 Hz and kept its thread 75 to 100% busy. \[S, POLYSOUPT\]
- Original Halo 2 ticked every 1/30 s. MCC runs it at 1/60 s, and scripts can read the tick rate and an “authored” rate of 30 Hz. Press reports say Halo 3, Halo 4 and Halo 2 Anniversary moved to 60 Hz too, but not Reach or Halo CE Anniversary. \[O, HSMCC24; C, C20HSC2; S, KOT19\]
- 343 says old Halo code measured some durations in seconds and some in ticks, which agreed only at 30 Hz. At 60 Hz weapon fire broke, effects played too fast, and campaign scripts, largely tick-based, broke. \[S, PCG20\]
- No Bungie or 343 source gives the order of systems inside a tick. Community specs for Halo CE give the working order below. They partly disagree, and nobody has checked it against the game. \[C, CHIMMP, CHIMFX, CHIMHS, HCEHD; community reverse engineering, unreviewed\]
  1. Remove players who left, and update team alliances.
  2. Player input and the AI write unit controls.
  3. The players’ “before” step, which respawns dead players. The specs disagree on whether item pickups happen here or after the objects.
  4. Effects, in pool order, then first-person weapons.
  5. The game-type update: multiplayer cleanup, item respawns, scoring.
  6. Scripts and recorded animations.
  7. Objects.
  8. The players’ “after” step: powerup timers, then the HUD.
  9. Game time advances by one.
- In the same specs, particles, contrails, particle systems, decals and lights update once per rendered frame after the tick, not inside it (once per tick on the Xbox). Pads are read every frame, and the tick uses only the latest input. \[C, CHIMFX, HCEHD; community reverse engineering, unreviewed\]
- Halo 2’s order in one tick: players’ spawns and actions; the random seed is stirred by the input; AI; recorded animations; game rules; scripts; which clusters are active; objects before physics; the physics step; objects after physics; objects held back to the end; impacts; effects; lights; the late player update; alliances; the revert countdown; the checkpoint; then the cutscene, first person, camera effects and the HUD. So scripts run after AI and before objects, and a checkpoint is taken after everything has moved. \[C, H2DEC; community reverse engineering\]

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

- Object types form a shallow inheritance tree: a base object; units (characters and vehicles); items (weapons and equipment); devices (machines, controls, lights); scenery; projectiles. \[C for units and items, from C20’s page hierarchy; U for the rest\]
- A runtime object is a small record holding a handle to its definition tag, its transform, parent and child attachment links, and per-type state. \[U\]
- Named attachment points on models (“markers”) locate effects, seats, held weapons, object attachments and contrails. Halo 3 models attach a child object by naming a parent marker and a child marker. \[C, C20EFF, C20OBJ, C20CONTRAIL, ASMTAGS; marker-based hints are confirmed in H2AI\]
- Definitions expose a few numeric outputs per object, driven by state such as health or speed, that shaders, sounds and effects can read. \[C, C20OBJ; see Functions below\]
- Damage is described by its own definition tags and resolved against per-material modifiers. \[C, C20DMG\]

**How objects update (Halo CE).** All from community specs that are unreviewed and partly disagree; treat them as a working model to test. \[C, CHIMOBJ, CHIMPROJ, CHIMHS, CHIMSCN, CHIMFX; community reverse engineering, unreviewed\]

- Objects update in pool order, parents before their children. A vehicle runs before its riders, whose controls were written earlier in the tick, and a held weapon after its holder. A projectile stuck in an object updates right after it.
- Objects created during the object pass, including every projectile fired that tick, get their first update after the pass, in the same tick.
- One object’s update runs: its type’s own update (physics, movement, animation); damage, for objects with a collision model (scripted kills, shield recharge, fading recent damage); function inputs; node matrices; functions; change colours; and reattaching lights if it moved. A new object runs its function steps once at creation, so its first frame has values.
- A projectile deals damage during its own update, so whether a victim’s damage timers start this tick or next depends on which of the two comes first in the pool.
- An object’s function time is offset by its pool slot (57 × slot + tick), so two identical objects animate out of phase, depending on the slots they got.
- At level load, placed objects are created by type in a fixed order: bipeds, vehicles, weapons, equipment, machines, controls and sound scenery, each in block order, then scenery and light fixtures.
- An effect attached to a deleted object is deleted at its own next update.

**Objects, platforms and cleanup in Halo 2.**

- Moving platforms update first. Each claims the units, items and projectiles touching it, up to 1,024, and wakes them; the first platform to find a rider keeps it for that tick. Only the outermost object of an attachment chain is moved with the platform. \[C, H2DEC; community reverse engineering\]
- Riders turn with a platform only if its object tag says so. A biped is attached after about 0.15 s of repeated contact, and a dead body that comes off keeps the platform’s velocity. \[C, H2DEC; community reverse engineering\]
- New objects, and items and projectiles on a moving platform, wait until the end of the tick, so they use the platform’s new motion. Shots fired that tick leave after the shooter has moved. \[C, H2DEC; community reverse engineering\]
- The object table holds 2,048 objects over 1 MB of data. Debris gets a random 10 to 20 s of life, and debris still moving keeps its deadline at least 15 s away. \[C, H2DEC; community reverse engineering\]
- Collection starts at 50 garbage objects and stops at 30, or starts when object memory or free slots run short. The oldest go first, and only once their time is up and no player can see them. A forced collection ignores who can see them. \[C, H2DEC; community reverse engineering\]
- The saved game state includes decals (1,024), contrails (256), effects (256), particles, lights, impacts, cloth, antennas, flocks, the speech queue and recorded animations. \[C, H2DEC; community reverse engineering\]

**Death and cleanup (Halo CE).**

- Dead bipeds stay in the world as objects. Halo CE has no ragdolls: a “limp body” option, switched on per biped, eases a dead body’s nodes toward the ground once it comes to rest, without following the surface’s shape. \[C, C20HSC, C20BIPED\]
- A normal death plays a death animation and sound; script functions can kill a unit silently instead. \[C, C20HSDOC\]
- Units drop their weapons and grenades on death unless a script says not to. An AI rank sets extra equipment to drop, a chance to drop no grenades, and ranges for the dropped weapon’s ammunition and charge. It also sets a chance to fire wildly while dying. \[C, C20HSDOC, C20AV\]
- A weapon flag makes a weapon explode when dropped; it is how the AI’s fuel rod gun and energy sword are kept from the player. \[C, C20WEAP\]
- Units can fake death, with a threshold, time and chances; damage above a hard-death threshold rules it out. A placed unit can start the level dead. \[C, C20UNIT, C20\]
- Dead bipeds and objects of the `garbage` item type are garbage, removed by a timed collection. A script function collects all garbage at once, except objects a player can see. \[C, C20HSC, C20HSDOC\]
- Script object lists keep dead units until they leave the world, by script or by garbage collection. \[C, C20HSC, C20LIMITS\]
- Bungie removed bodies and other garbage before about 5% of the cinematics, for performance; elsewhere they carry into cutscenes. \[P, STATEN\]
- The remastered editor needed garbage collection changed for its larger object limits. Collection weighs both the object count and the object memory pool, and has a “critical” state that reports errors. \[C, C20H1A\]
- Halo 2 adds a collection that also removes visible garbage, marked dangerous, and a per-object flag to delete an object when it deactivates. \[C, C20H2HSC\]
- Halo CE multiplayer: each tick, an unheld item is deleted once it was last held more than 900 ticks ago, so about 30 s after being dropped; flag and ball weapons never are. A weapon dropped with no ammunition goes at once, and a dead biped that has lain still for more than 900 ticks is deleted. \[C, CHIMMP; community reverse engineering, unreviewed\]
- Halo CE: when pools fill, particles not drawn for 15 frames are deleted, and a new decal evicts the least recently used unlocked one. \[C, CHIMFX; community reverse engineering, unreviewed\]
- Halo 3: the engine manages a fixed number of objects. When many enemies die in a small space it removes weapons and corpses that are not in the same section as the players. `garbage_collect_now` runs that collection at once, sparing what players can see; `garbage_collect_unsafe` also deletes garbage in view, for when designers control where the player is. \[O, HS3\]
- Halo 3 recycling volumes remove garbage inside a trigger volume down to a maximum count over a set time. Bungie’s multiplayer maps put a volume named garbage in pits and drops, purged by a continuous script every 300 ticks. Reach adds a version filtered by object type, Halo 4 an off-screen-only one. \[O, H3MPSET; C, C20HSC3, C20HSCR, C20HSG\]
- Halo 2 lets scripts make a squad’s actors disposable or not, and Halo 3 adds a per-object switch that protects an object from collection. Halo 2, 3 and Reach each have a separate multiplayer collection. Reach adds calls to erase inactive actors and to kill isolated survival-mode AI. \[C, C20HSDOCX\]
- Reach’s globals hold garbage times: how long before a dropped item, a player’s dropped item, a multiplayer drop, broken constraints, a dead unit and a dead player count as garbage. Only the names are known, and Halo 2, 3 and ODST have no such block. \[C, ASMTAGS; community reverse engineering\]
- Halo 3’s globals name an effect played when objects are removed to free physics memory. Its multiplayer weapons and vehicles carry a quota maximum and a respawn time; grenades default to 15 s. \[C, ASMTAGS; community reverse engineering; O, H3MPSET\]
- In Halo 2, Havok’s memory is checked after every physics step, and garbage is collected, more aggressively as needed, until it is back under its limit. \[P, NOTES2\]
- Further Halo CE limits: 256 effects (with 512 effect locations), 1,024 particles, 64 particle systems (with 512 particles of their own), 2,048 decals, 512 contrails (a community spec gives 256) with 1,024 contrail points, 896 lights, 256 light volumes, 256 lightnings, 128 encounters, 768 AI props, 768 AI knowledge entries, 32 swarms, 1,024 object looping sounds, 64 recorded animations playing at once, 1,024 device groups, 1,024 script globals, 16 players, 16 teams, and 48 script object lists sharing 128 references. See Limits and full pools for what happens when one fills. \[C, C20STATE, CHIMFX; community reverse engineering, unreviewed for CHIMFX\]
- The limits table has no projectile entry; projectiles are objects and count against the 2,048. \[C, C20STATE, C20PROJ; community reverse engineering\]
- Script object lists are reference-counted and collected periodically. Cosmetic widgets have tiny pools: 12 widgets, 2 cloth flags, 12 antennas (24 in the remaster), and 8 glows sharing 512 glow particles. \[C, C20STATE, C20PPHYS, C20GLOW; community reverse engineering\]
- Dynamic decals expire after a lifetime set on their tag, and their shared vertex pool, about 16 × 2,048 vertices by rough testing, can run out before their slots do. Halo CE decals go only on level geometry, never on objects. \[C, C20DECAL\]
- Flooding a Halo CE campaign level with objects makes them behave erratically and can remove weapons, even held ones. \[C, NOWEP\]
- Halo CE campaign deletes a biped that falls below z = −2000 outside the level, and a dropped item that ends outside the level; see Object location and the edges of the world. Debris thrown from a destroyed object uses the garbage item type, and two such tags exist on the first campaign level. \[C, CHIMCE, CHIMOBJ; community reverse engineering, unreviewed\]

**Death and bodies (Halo CE to Reach).**

- Halo CE: a unit has soft and hard flinch (“ping”) thresholds with interrupt times and a hard-death threshold. Flags let it resist pings, not turn during them, die from any melee, be removed instead of leaving a body, and run around while burning. A biped can skip its airborne dying animation, and a death landing speed sets how hard it can hit the ground and live. \[C, C20UNIT, C20BIPED\]
- Halo CE: the limp-body pass starts only once an eligible dead biped rests on the level. The animation graph stores a node radius for it. \[C, C20HSC, C20ANIM\]
- Halo 2 and 3 choose a damage animation by kind, direction and body region. Kinds are soft ping (an overlay for light hits), hard ping (a full-body stagger), soft kill and hard kill; soft is a pistol-like hit and hard a rocket-like one. Directions are front, back, left and right. Regions are gut, chest, head, and left and right arm, hand, leg and foot, which gives Halo CE’s 176 damage slots. \[O, H2DMGANIM, H3ANAME; C, C20ANIM\]
- When the exact damage animation is missing, Halo 2 tries the other directions first, then other regions in a fixed order toward the torso: foot to leg, leg to gut, hand to arm, arm to chest. A working minimum is one gut, chest or head animation per kind. \[O, H2DMGANIM\]
- Reach: a biped moving faster than a threshold falls in its movement direction, not the hit’s. \[C, ASMTAGS; community reverse engineering\]
- From Halo 2, a script turns ragdoll on for a dead biped. Bipeds carry flags to always ragdoll when dead, to use dead physics when stunned, and to spawn death children when destroyed, plus separate death collision: a dead material, dead spheres with mass, friction and restitution, and a dead collision group. A head-shot scale sets how hard a body is thrown. \[C, C20HSDOCX, ASMTAGS; community reverse engineering\]
- Halo 3 ragdoll joints have twist, cone and plane limits, a friction torque and optional motors. Joints can start rigid and be loosened or broken by damage: a response breaks one joint, a random one from a group, or a group. Bodies have deactivation scales that make them sleep sooner or later. \[C, ASMTAGS; O, H3DMGTAG; community reverse engineering\]
- Reach adds a death program selector and a ragdoll region that switches to its destroyed state when the body becomes a ragdoll. Halo 2 and 3 have debug switches to freeze ragdolls. \[C, ASMTAGS, C20HSDOCX; community reverse engineering\]
- Reach networking treats ragdolls as low-priority state, sent much less often than targets being shot, and the talk advises designing so ragdolls need no networking. \[S, NETR-A\]
- What crawls out of a dead body is data: Halo CE’s unit names a spawned actor, count and velocity; Halo 2 to Reach bipeds a death spawn character and count. Halo 3 bipeds name what the Flood turns them into and an effect to hide the change. \[C, C20UNIT, ASMTAGS; community reverse engineering\]
- Halo 3: a combat form killed by shooting its infection form can be raised again by another infection form as long as its body is intact; it must be dismembered to stay dead. \[C, HPFLOODCF\]
- Halo 3’s globals set when a mission-critical ally may get back up: a minimum time dead, no projectile within one distance, no enemy group within a second and no alerted enemy group within a third. It is the only safety test found with named distances; the values are unknown. \[C, ASMTAGS; community reverse engineering\]
- A model flag marks a target as inconsequential, for aim magnetism and campaign saving. \[C, ASMTAGS; community reverse engineering\]

**Ragdolls (Halo 2 to Reach).**

- Reach’s death program selector is a table keyed by death kind (standard weapon, headshot, melee, vehicle, assassination), then by damage type (one per weapon or vehicle, plus falling, collision, explosion and others), then by case. A case has an animated length, a program, an acceleration and a name. \[C, ASMTAGS; community reverse engineering\]
- The four programs are animate then ragdoll, default ragdoll, headshot ragdoll and melee ragdoll. So how long a death animation plays before the ragdoll takes over is data, chosen by how and with what the unit died. \[C, ASMTAGS; community reverse engineering\]
- Reach has a debug switch that ragdolls bodies at the moment of death, which suggests the normal path waits. \[C, C20HSDOCX\]
- Reach frame events include a ragdoll keyframe and a drop-weapon keyframe, both absent from Halo 3; what the ragdoll keyframe does is undocumented. Reach bipeds have flags for a physical ragdoll, physical rigid bodies while alive, and not resizing dead spheres. \[C, ASMTAGS; community reverse engineering\]
- Reach’s Havok collision filter has separate groups for bipeds, dead bipeds, ragdolls and “super collidable” ragdolls, and lists which groups collide with which. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 bipeds keep Halo CE’s limp-body flag beside “always ragdoll when dead”; in Halo 3 that bit is unnamed. That flag, and a script call that ragdolls a dead biped, suggest a Halo 2 or 3 body does not always become a ragdoll. No source says what it does instead. \[C, ASMTAGS, C20HSDOCX; community reverse engineering\]
- Halo 2 to Reach objects can stop dead bipeds localising physics, and can make pathfinding ignore them when dead; Halo 2 and 3 physics phantoms can ignore dead bipeds. A “non-violent corpses” effects switch exists. \[C, ASMTAGS, C20HSDOCX; community reverse engineering\]
- Halo 3 and Reach command scripts can play a custom death animation on an actor, optionally blended and relative to a point. \[C, C20HSDOCX\]
- Halo 3 physics model joints are hinge, limited hinge, ragdoll, stiff spring, ball and socket, prismatic and powered chain. A powered chain gives each constraint a motor per axis, either a damped spring or a position motor. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 rigid bodies move as sphere, stabilised sphere, box, stabilised box, keyframed or fixed. Sleep has low- and high-frequency deactivation scales, and a penetration-depth scale helps objects that fall through the world. \[C, ASMTAGS; community reverse engineering\]
- A Halo 2 body does not go limp at once. It first falls as a simple moving shape playing its death animation. It becomes a ragdoll once it is slow and on ground that is not moving, the animation has passed its marked frame (a headshot skips that wait), and there is room. If not, it tries again later. \[C, H2DEC; community reverse engineering\]
- At most three ragdolls are active, the third kept for headshots, and none at all with more than eight players. Joint limits widen over 1.25 s so the body does not snap, and a hit in the last tenth of a second pushes it. \[C, H2DEC; community reverse engineering\]
- Once at rest a ragdoll is frozen in its pose and gives its place up; being disturbed wakes it. \[C, H2DEC; community reverse engineering\]

**Activation (Halo CE).**

- An encounter freezes when no player is near. Scripts can keep one active, tie one encounter’s activation to another’s, or switch automatic dormancy off. \[C, C20HSDOC\]
- Objects can be inactive too, and debug views show inactive objects and actors and each encounter’s active region. \[C, C20HSC, C20SAPIEN\]
- Scripts can set a special point, an object or the camera, that activates everything it sees, and must clear it before switching level chunks. That ties activation to the per-cluster visibility sets. \[C, C20HSDOC, C20HSC\]
- Objects in an unloaded geometry chunk are not simulated. \[C, C20BSP\]
- Community specs give the clearest activation rule found: a cluster is active while any player’s cluster sees it in its visibility set, and a projectile is deleted, not deactivated, when its cluster stops being active. A projectile otherwise ends only by detonating, disappearing or being deleted with its parent. \[C, CHIMPROJ; community reverse engineering, unreviewed\] BSP switches do not make fixed objects sample their lighting again. \[C, C20OBJ\]
- Cosmetic antennas and flags are not simulated while off screen, judged by the bounding sphere of the object carrying them; they visibly settle when they come back. \[C, C20PPHYS\]
- Halo 3 adds a per-object flag to ignore visibility-set changes, so an object stays active. \[C, C20HSC3\]
- Halo CE firing positions, actor starting locations and move positions store a cluster index computed at build time, and an encounter stores a precomputed level-chunk index. \[C, C20SCNRF; community reverse engineering\]
- Halo CE physics sleep: a loose item runs point physics every tick and a held one none; an item at rest stays still until pushed. A vehicle sleeps after a 15-tick slow stop once its velocity and acceleration are small with at least 3 mass points on the ground, and throttle, steering or seat power wake it. The function flag named “always active” has nothing to do with activation. \[C, CHIMOBJ, CHIMVEH; community reverse engineering, unreviewed\]
- Halo 2’s AI outline planned activation by zone: zones touching no cluster in a viewer’s visible set switch off with their squads, squads travelling to an active zone may stay on, and an order can keep its squad always active. It is a design outline, not confirmed as shipped. Scripts can set and clear the activating object. \[O, H2ENG; C, C20HSC2\]
- Halo 2 already has the object flags “early mover”, “early mover localized physics” and “attach to clusters by dynamic sphere”, and Halo 3 keeps them. The last one’s help names the MAC gun on the space station, a huge moving object, which suggests ordinary objects are linked to clusters by a cheaper test (inferred). The physics model’s “best early mover body” is the body everything is made local to when an early-mover flag is set, and Halo 4 needs the flag on a vehicle for its air probes to light objects inside, which suggests early movers update before what rides them (inferred). Halo 2 also adds “use static massive lightmap sample”, many rays cast once and stored. \[C, ASMTAGS, C20H4AIR; community reverse engineering for ASMTAGS\] Placements can be not placed automatically, never placed, created at rest, bound to the visible set, or startup, with a level-chunk policy and an optional parent object. Bungie told map makers to clear “create at rest” on vehicles so they react from the start. \[C, ASMTAGS; community reverse engineering; O, H3MPSET\]
- Halo 3 can reset visibility activation to empty and back, and `ai_force_active` revives AI made braindead. Halo 3 and Reach group objects into designer zones; deactivating a zone deletes its objects. From Halo 2, a script can make one object’s physics fixed. \[C, C20HSC2, C20HSC3, C20HSCR\]
- Reach adds AI level of detail, a cap on how many AI run at full detail, and fields that cap physics proxies, ragdolls and impacts and set how often vehicle suspension updates. Halo 3 already had a performance throttle tag keyed by split-screen player count, and Reach adds rows for players on other machines; Assembly lists only rendering fields in Reach’s throttle, so where the physics caps live is unconfirmed (see Limits from Halo 2 to Reach). Physics sleep there uses a reference distance. \[C, C20HSCR, C20HSDOCX, ASMTAGS; community reverse engineering\]

**Functions, colours, regions and permutations (Halo CE).**

- An object exports up to four engine inputs, such as health, recent damage, region state, a random constant or whether it is alive. Units add seat power, aim change, mouth movement and light power; devices add power and position. \[C, C20OBJ, C20UNIT, C20DEV\]
- Up to four functions shape those inputs into values, usually 0 to 1, with wave, wobble, step and bounds settings. The values drive attachments, widgets, colours and shader parameters. \[C, C20OBJ\]
- Up to four change colours each pick a colour between bounds or from weighted choices. Randomly chosen permutations are not synchronised over the network. \[C, C20OBJ, C20MARK\]
- A collision model has up to 8 regions, each with up to 33 permutations, a damage threshold and a destroyed effect. Region flags make the object die, drop its weapon, stop melee, firing or walking, or disappear when shields are down. \[C, C20COLL\]
- A `~damaged` permutation shows once damage passes the threshold. Scripts and placements can pick permutations. \[C, C20MARK\]

**Attachments and widgets (Halo CE unless named).**

- An object definition has up to 8 attachments. Each names a light, light volume, contrail, particle system, effect or looping sound, a marker, primary and secondary scales taken from the object’s function outputs, and optionally a change colour. Halo 3 keeps the same shape, and attaches its dynamic lights this way. \[C, C20OBJ, ASMTAGS; O, H3DLIGHT\]
- Bungie’s examples: Jackal shields changing colour with damage, Warthog headlights coming on when someone enters, Banshee wingtip contrails while banking, and the assault rifle’s compass pointing north. \[C, C20OBJ\]
- An object also has up to 4 widgets, cosmetic simulations bound to markers: antenna, glow, light volume, lightning or flag. \[C, C20OBJ\]
- An antenna is a chain of up to 20 springy segments of point physics, bent by gravity and wind; only the Warthog and Scorpion use one. A cloth flag is a grid of point-physics vertices held at 2 to 4 points along one edge. Only 2 flags can be drawn in the whole game. \[C, C20PPHYS\]
- A glow is a spline through up to 5 same-named markers, with particles running along it and trailing from it; the energy sword uses 2. Its marker order is worked out once and kept in game state, and running out of trailing particles crashes the game. \[C, C20GLOW; community reverse engineering\]
- A light volume draws dense lines of glow sprites, used on plasma bolts, rocket exhaust and the Marine’s flashlight. An effect’s dynamic light has its own duration and fall-off. \[C, C20LVOL, C20LIGHT\]

**Devices (Halo CE).**

- Devices are machines, controls and light fixtures. Every device has a power and a position, each changed over its own transition and acceleration times, with separate times while unpowered. \[C, C20DEV\]
- Each placed device names a power group and a position group: level-wide values from 0 to 1 that scripts read and set. Devices are tied together through shared groups, not linked to each other. \[C, C20SCNRF, C20HSDOC\]
- A machine is a door, a platform or a gear; only a door opens by itself. When a machine hits something it either pauses until the obstruction is crushed or reverses. Machines carry bipeds standing on them. \[C, C20DEV\] A community spec limits carrying to elevator-flagged machines. \[C, CHIMCE; community reverse engineering, unreviewed\]
- A control is a toggle switch, on button, off button or call button. It is used by a player touching it, or by destroying it, and has on, off and deny effects. Its reach is its bounding radius. \[C, C20DEV\]
- Placement flags include usable from both sides, one-sided doors, opened by melee and position reversed. \[C, C20SCNRF\]
- Halo CE’s network code does not synchronise machine states, except automatic doors, which depend only on who is near. \[C, C20DEV\]
- Device flags are “position loops” and “position animation not interpolated”. Halo 2 and 3 drop the second and add “allow interpolation” on a later bit, so the default flips between games. \[C, C20DEV, CHIMOBJ, ASMTAGS; community reverse engineering\]
- A device exports its state to object functions through four slots: power, change in power, position, change in position, locked or delay. \[C, C20DEV\]
- The map build stores inverse transition and acceleration times, the delay in ticks and the door open time in ticks, so the tick needs no division. \[C, C20DEV, CHIMOBJ; community reverse engineering\]
- An automatic door ignores vehicles. A biped opens it only if alive, not flagged against opening doors, and not an ally of the player on the forward side of a closed one-sided door. Door tests are staggered across ticks, a triggered door starts its open-time count at −3 ticks, and an activation radius of 0 or less means the bounding radius. \[C, C20DEV; community reverse engineering\]
- An elevator-flagged machine moves a biped by its elevator node’s displacement each tick it moves, without changing the biped’s velocity. To the biped mover, other moving objects, vehicles included, are only obstacles at their current pose. \[C, CHIMCE; community reverse engineering, unreviewed\]
- An item at rest on an object stores its contact point in that object’s root-node frame and is put back there every tick, so it rides moving machines. If the object is deleted, the item gets a downward push and falls. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- Any object’s collision model can hold pathfinding spheres, marked `#pathfinder` at import, which AI avoid walking inside; the bounding sphere plays no part. \[C, C20COLL\]

**Guidance.**

- Keep the split between an immutable definition (a tag) and a small mutable instance (in a game-state pool). \[D\]
- Prefer composition over the inheritance tree: an instance owns optional components such as health, seat set, weapon state and device state, each in its own pool. \[D\]
- Keep the palette-and-index placement scheme; it makes level files small and swaps easy. \[D\]
- Route every cross-system reference through handles so that deleting an object can never leave a dangling pointer. \[D\]
- Cap ragdolls with a fixed pool sized in a tag, and pick a deterministic outcome when it is full, such as freezing the oldest body’s pose. \[D\]

## Gameplay layer

Gameplay in blam is almost entirely data: a small amount of code reads a large number of tuning fields on character, weapon, vehicle and damage definitions. Most detail here is community documentation of Halo CE, so it describes the first game unless marked.

**Scale.**

- Halo 3 multiplayer was balanced across more than 1,000 objects, including over 40 distinct weapons. One weapon definition had over 200 tunable fields. \[P, GDCV\]
- Halo CE’s simulation limits include 2,048 objects, 256 AI characters, 16 players and 256 script threads. \[C, C20STATE\]

**Characters.** \[C, C20BIPED\]

- A character body does nothing by itself. It needs a controller, either a player or an AI definition.
- For movement, a character collides with the world as a vertical capsule. A player-style character changes capsule height between standing and crouching; other characters use a sphere.
- Projectiles ignore the capsule and are ray-tested against the character’s detailed collision model.
- Movement tuning includes jump velocity, soft and hard landing thresholds, a lethal landing speed, uphill and downhill slope thresholds, a maximum walkable slope, a crouch speed scale and a crouch transition time. The Halo CE Spartan’s lethal landing speed is 0, so unused, and Reach drops the field. \[C, CHIMCE, ASMTAGS; community reverse engineering, CHIMCE unreviewed\]
- Camera heights for standing and crouching are separate values.
- Player movement speeds live in a global settings definition, not on the character.
- Jump velocity is stored per tick, and the simulation was tied to the display rate. The 25 Hz PAL console version therefore ran slower and was compensated by raising speeds.

**Aim assist.**

- There are two separate mechanisms. Auto-aim bends a fired projectile toward a target that lies within an angle and range set on the weapon. \[C, C20WEAP, AIMASSIST\] In Halo CE and Halo 2 it is at full strength out to half that angle and half that range, then fades to nothing at the full values. \[C, HCEDEC, H2DEC; community reverse engineering\] Halo CE’s reticle is red only at full strength, so shots also bend a little outside the red. \[C, HCEDEC; community reverse engineering\] c20 and Halopedia read the angle as the edge of full strength, which the code contradicts. \[C, C20WEAP, HPCERL\] See Aim assist in more detail.
- Magnetism applies only to controller input. It slows turning while a target is near the reticle and nudges the view to follow a moving target. \[C, AIMASSIST\]
- The auto-aim target is its own volume on the character, a capsule between the head and pelvis bones, separate from the movement capsule. Its width is set on the character. \[C, C20BIPED\]
- A weapon can restrict aim assist to zoomed use, and has a deviation angle that limits how far shots may bend toward the player’s view. \[C, C20WEAP\] In Halo CE the limit is the larger of the deviation and autoaim angles, so the deviation matters mainly on vehicle guns. \[C, HCEDEC, CHIMCE; community reverse engineering\] Halo 2 applies the limit only to a player in a seat. \[C, H2DEC; community reverse engineering\]

**Aim assist in more detail (Halo CE).** From community specs, whose rules the Halo CE decompilation (HCEDEC) bears out; ticks are 30 Hz.

- Only living bipeds of an enemy team qualify as targets, and not when fully camouflaged or flagged “ignored by autoaim”. Vehicles and other objects never qualify. \[C, CHIMCE; community reverse engineering, unreviewed\] The tags agree in part: only bipeds have an autoaim width and pill, and units have the “ignored by autoaiming” flag. \[C, C20BIPED, INVADER\]
- A candidate’s bounding sphere must touch a cone around the camera ray, using the larger of the autoaim and magnetism angles and of their ranges. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Candidates are sorted by autoaim strength, magnetism strength, distance, angle and object index, and the first with a clear line of sight from the camera wins. The search runs separately for the view, every frame, and for each shot, when it is fired. At most 64 candidates are kept. \[C, HCEDEC; community reverse engineering\]
- The aim point is the point on the pelvis-to-head segment nearest the camera ray, clamped to its ends, then moved toward the ray by the autoaim width or the distance to the ray, whichever is smaller. The cyborg’s width is 0.08 world units. \[C, CHIMCE; community reverse engineering, unreviewed\]
- A biped flagged spherical uses the midpoint of that segment, and one lacking either node a vertical segment inside its physics capsule. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Strength is full up to half a field’s value, falls linearly to zero at the full value, and is zero beyond. Autoaim strength is the distance factor times the angle factor, and so is magnetism strength, which is scaled by the globals’ inconsequential target field for units marked so. \[C, HCEDEC, H2DEC, CHIMCE; community reverse engineering\] CHIMCE reads that field as 0.5 from the disc. \[C, CHIMCE; community reverse engineering, unreviewed\] c20, Halopedia’s rocket launcher page and Halo 2’s own help text call the angle and range the edge of full strength, but none of them tested it. \[C, C20WEAP, HPCERL, ASMTAGS\]
- A weapon flagged “aim assists only when zoomed”, the sniper rifle, has no aim assist unzoomed. \[C, CHIMCE; community reverse engineering, unreviewed\] Halopedia agrees that the sniper rifle’s angles apply only zoomed, and that the pistol’s and sniper rifle’s angles scale with zoom. \[C, HPCESR, HPCEPIS\]
- Every player shot first turns toward the point where a 128-unit trace from the camera stops (see The aiming camera and the view). With a target, the shot is then blended toward its aim point by autoaim strength and clamped into a cone around the original direction whose half-angle is the larger of the deviation and autoaim angles, divided by the magnification. Random spread is added after that. \[C, HCEDEC, CHIMCE; community reverse engineering\]
- The rocket launcher’s autoaim angle and deviation are both 0. \[C, CHIMCE, HPCERL; community reverse engineering, unreviewed for CHIMCE\] A field of 0 gives no strength, so a rocket is never bent, though its magnetism still holds the view. \[C, HCEDEC, CHIMCE; community reverse engineering\] It leaves 0.1 world units right of the camera line and flies parallel to it. \[C, CHIMCE; community reverse engineering, unreviewed\] Halopedia’s claim that even a 0° rocket gets some help does not fit the code. \[C, HPCERL\]
- The crosshair turns red only while autoaim strength is exactly 1, and never on friends, so red means inside half the autoaim range and half its angle: 1.5° for the pistol, not 3°. \[C, HCEDEC, CHIMCE; community reverse engineering\] The HUD never reads the weapon’s three reticle range fields. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Autoaim bending and homing targets apply to every player shot whatever the input device. The PC port only makes magnetism optional for a mouse, off by default, and MCC’s Hardcore game types remove both. \[C, CHIMCE; community reverse engineering, unreviewed\] On Halo PC, `player_magnetism 1` turns magnetism on for a controller. \[C, C20WEAP\] Chimera’s notes say aim assist was broken in the PC release and that their fix works only for analog sticks; the fix removes one check and makes aim assist depend on whether analog movement is in use. Speedrunners find aim assist much weaker on PC. \[C, CHIMREAD, HRUNSCE; community reverse engineering for CHIMREAD\] MCC’s March 2015 update fixed aim assist in the original Halo pushing the reticle away from enemies. \[O, XBOX0315\]
- While its strength is above 0 and either stick is off centre, magnetism makes each tick’s look change the target’s angular velocity times strength times adhesion, plus the player’s own turn times (1 − strength × friction). Friction therefore slows the look stick, and adhesion carries the view along with the target. The target’s angular velocity comes from its velocity relative to the player’s, so strafing past a still enemy also draws the view. It is clamped to 180° a second in yaw and 90° in pitch (6° and 3° a tick). \[C, HCEDEC, H2DEC, CHIMCE; community reverse engineering\] CHIMCE reads friction 0.6 and adhesion 0.7 from the disc’s globals: at full strength the stick turns the view at 40% speed and the view follows 70% of the target’s motion (our arithmetic). \[C, CHIMCE; community reverse engineering, unreviewed\]
- Multiplayer values, as autoaim angle and range, magnetism angle and range, and deviation in world units (WU). Halopedia’s Halo CE weapon pages, read from the kit’s tags, give the same values for the eight infantry weapons from the assault rifle to the rocket launcher, and c20 the Warthog and Ghost deviations; the Scorpion row has no second source. \[C, CHIMCE, HPCEAR, HPCEPIS, HPCESG, HPCEPR, HPCESR, HPCEPP, HPCENDL, HPCERL, C20WEAP; community reverse engineering, unreviewed for CHIMCE\]

| Weapon | Autoaim | Magnetism | Deviation |
| --- | --- | --- | --- |
| Assault rifle | 6°, 25 WU | 12°, 25 WU | 0 |
| Pistol | 3°, 30 WU | 6°, 30 WU | 0 |
| Shotgun | 6°, 15 WU | 12°, 15 WU | 0 |
| Plasma rifle | 5°, 25 WU | 12°, 25 WU | 0 |
| Sniper rifle | 1°, 35 WU | 2°, 35 WU | 0 |
| Plasma pistol | 5°, 20 WU | 12°, 20 WU | 0 |
| Needler | 6°, 25 WU | 12°, 25 WU | 0 |
| Rocket launcher | 0, 35 WU | 12°, 35 WU | 0 |
| Flamethrower | none (Halopedia: 1.5°, 16 WU) | none (Halopedia: 4°, 20 WU) | 0 |
| Warthog gun | 6°, 25 WU | 12°, 25 WU | 10° |
| Ghost gun | 5°, 25 WU | 12°, 25 WU | 45° |
| Scorpion cannon | 6°, 35 WU | 12°, 35 WU | 20° |

- So the pistol bends at most 3° unzoomed, and the sniper rifle 0.5° at 2× zoom and 0.125° at 8×. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halopedia’s flamethrower page gives autoaim 1.5° to 16 WU and magnetism 4° to 20 WU, as of MCC’s June 2021 patch, against CHIMCE’s none; the two may describe different builds. c20 adds that the Ghost’s 45° and the Warthog gun’s 10° deviation let a driver fire where they look before the vehicle turns. \[C, HPCEFT, C20WEAP\]

**Aim assist from Halo 2 to Reach.**

- Halo 2 keeps Halo CE’s whole method: the same half-value falloff, zoom scaling, sort order, 64-candidate limit, magnetism formula and 180° and 90° clamps. \[C, H2DEC; community reverse engineering\]
- Halo 2 adds aim targets on the model beside the biped’s head-to-pelvis capsule. Each is a marker with a radius, or a capsule between two markers, and can have its own magnetism scale, a facing limit and a range for tracking. That gives vehicles, and single parts of a character, a place to aim at. \[C, H2DEC; community reverse engineering\] Whether Halo 2 favours the head this way depends on its tags, which were not read.
- Halo 2 rates each of two held weapons separately. The second weapon’s shots always use its unzoomed angle and range, while magnetism takes the larger of the two weapons’ values. \[C, H2DEC; community reverse engineering\]
- Halo 2’s magnetism drops the part of a walking biped’s velocity that points along the ground’s normal, and stops following a target directly above or below. \[C, H2DEC; community reverse engineering\]
- When a Halo 2 weapon is ready to lock on, or is homing, targets it cannot track lose 0.5 in the ranking, and a lock needs full autoaim strength. \[C, H2DEC; community reverse engineering\]
- Halo 2 keeps an empty vehicle from being a target unless its tag allows it, and reports a friend only where aim strength would be full, giving no help towards them. \[C, H2DEC; community reverse engineering\]
- Halo 2 weapons keep the same five fields, and the help calls each angle and range the limit “at full strength”. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 adds autoaim and magnetism falloff ranges; c20 says the autoaim falloff range also sets the farthest distance at which the reticle turns red. Reach adds near falloff ranges, at which each reaches full power, so strength can also rise from zero close in. \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]
- Halo 3 adds a “magnetizes only when zoomed” flag and a “strict deviation angle” flag that lets the deviation be smaller than the autoaim angle, naming the rocket launcher. Without it, c20 says, deviation is ignored on non-vehicle weapons. \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]
- Reach’s deviation help says it also limits bending from network lead-vector reconstruction. Reach barrels can refuse to fire when every barrel marker points further from the wanted aim than the deviation angle, and weapons gain “uses ghost reticle” and “notifies target units” for lock-on. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 to Reach globals keep magnetism friction, magnetism adhesion and an inconsequential target scale, for targets such as infection forms, and bipeds keep the ignored-by-autoaim flag and autoaim width. \[C, ASMTAGS; community reverse engineering\]
- From Halo 2, projectiles carry a targeted leading fraction, how far a tracking projectile leads a moving target; Halo 3 adds a maximum lead time for autoaim leading. \[C, ASMTAGS; community reverse engineering\]

**Controller sticks and turning (Halo CE and Halo 2).** The two games share almost all of this. The order below is the order the games work in.

- Dead zone: each stick axis is treated on its own, not the stick as a whole. A reading within 9,000 of 32,767, about 27% of the way, counts as nothing, and the rest is rescaled so that it starts from zero with no jump. \[C, HCEDEC, H2DEC; community reverse engineering\] A near-straight push therefore comes out exactly straight, which steadies aim along a wall or a horizon (our inference).
- Square mapping: the round reach of the stick is stretched to a square, by dividing by the larger of the direction’s sine and cosine, so that a full diagonal gives full deflection on both axes. The look stick gets a second diagonal boost of the same kind when both axes are above 0.1, clamped to 1. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Response curve: each look axis then goes through a curve in the globals, a list of evenly spaced samples joined by straight lines. \[C, HCEDEC, H2DEC; community reverse engineering\] CHIMCE reads Halo CE’s from the disc as 0, 0.05, 0.1, 0.25, 0.58 and 1. \[C, CHIMCE; community reverse engineering, unreviewed\] Halo 2’s samples were not found.
- What that comes to at the default sensitivity in Halo CE: a stick physically half over turns the view about 9° a second, 70% over about 29°, 80% over about 55° and fully over 120° (our arithmetic). Most of the stick’s travel is for fine aim.
- Sensitivity: settings 1 to 10 turn the view 80° to 260° a second sideways in steps of 20°, and half as fast up and down. The default is 3, which gives 120° and 60°. Both games use the same table. \[C, HCEDEC, H2DEC; community reverse engineering\] \[C, BCLOOK\]
- Acceleration: while a stick axis stays at or past a threshold, a timer runs and the turn speeds up in a straight line to a multiple of itself; letting the axis back resets the timer at once. Halo CE does this for turning sideways only. Halo 2 does it for both axes, each with its own timer, time and multiple. \[C, HCEDEC, H2DEC; community reverse engineering\] CHIMCE reads Halo CE’s threshold as 0.85, the time as 1 second and the multiple as 3, so a held stick reaches 360° a second. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Zoom divides the turn speed by the magnification. Being stunned by damage slows it further, by a share set in the globals. \[C, HCEDEC, H2DEC; community reverse engineering\]
- A vehicle seat can replace the turn speeds with its own. Halo 2’s seats blend between slow and fast turn speeds by the vehicle’s speed. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Magnetism comes last, and the result is added to the view. \[C, HCEDEC, H2DEC; community reverse engineering\] Halo 2’s player also turns with whatever moving object they stand on. \[C, H2DEC; community reverse engineering\]
- Pitch stops at ±85.5°. A seat’s camera can narrow that and tilts its limits with the vehicle, and the limits slide to new values rather than jumping. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Auto-levelling pulls the pitch back to level while the player walks, by an amount that grows with speed and with how far off level they look. In Halo CE it is a player option and starts only after a set number of ticks pushing forward or back more than halfway, with magnetism off; CHIMCE reads 15 ticks and a scale of 0.5. \[C, HCEDEC, CHIMCE; community reverse engineering\]
- The two legacy stick layouts put turning and walking on the same stick, so they fade the weaker axis away from the diagonal: within 35° of it on the left stick, and 10° on the right. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Buttons and triggers are analog on the Xbox pad and use a moving threshold: a press counts after a rise of 64 of 255 from the lowest recent reading, and a release after a fall of 32 from the highest. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Crouch is dropped on the ground while the stick is nearly full over, 98% in Halo CE. In Halo 2 a crouch cannot start with the stick more than half over. Halo 2 also ignores a zoom click while a trigger is past halfway, and, with a weapon that cannot zoom, while the look stick is more than 80% over. \[C, HCEDEC, H2DEC; community reverse engineering\]
- The view turns every drawn frame in both games, and the simulation is given the resulting angles rather than the stick. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Halo 3 and ODST keep the response curve, the threshold and separate sideways and up-and-down acceleration, along with friction, adhesion and the inconsequential scale. Reach keeps the last three and the default turn rates, but its layout no longer has the curve, threshold or acceleration fields; blocks of functions whose names are unknown sit in their place. \[C, TAGTOOL; community reverse engineering\] How Reach turns a stick into a turn was not found.

**Buttons, zoom presses and rumble (Halo CE and Halo 2).**

- The default pad: right trigger fires, left trigger throws a grenade, A jumps, B melees, X uses or reloads, Y switches weapon, black switches grenade, white is the flashlight, left stick click crouches and right stick click zooms. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Halo CE has four other button layouts, each swapping two actions: Southpaw swaps the triggers, Jumpy swaps jump and grenade, Bumper Jumper swaps melee and grenade, and Boxer swaps melee and zoom. \[C, HCEDEC; community reverse engineering\] Halo 2 has the same ones without Jumpy. \[C, H2DEC; community reverse engineering\]
- In Halo CE the directional pad stands in for the left stick at full deflection, whatever that stick does in the chosen layout. \[C, HCEDEC; community reverse engineering\]
- Pitch can be inverted always, or only when piloting an aircraft; the second option never cancels the first. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Holding the use button for a set time swaps weapons in Halo CE. Halo 2 counts that hold in real seconds and applies it to the use and weapon buttons, and switches weapon when the button is let go. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Zoom levels are spaced by equal ratios, not equal steps, between the weapon’s smallest and largest magnification. \[C, HCEDEC, H2DEC; community reverse engineering\]
- In Halo 2, holding the zoom button for more than 15 frames makes the zoom last only while it is held; letting go returns to the level before. A quick click stays zoomed. \[C, H2DEC; community reverse engineering\]
- Rumble: each player has eight slots for timed effects, and a new one replaces the one started longest ago. Each effect drives two motors, with its own strength, length and fade curve for each. Everything playing is added together, with a constant level and a level scripts set, and clamped to full. \[C, HCEDEC, H2DEC; community reverse engineering\] Halo 2 plays its shared camera-shake rumble through that last level. \[C, H2DEC; community reverse engineering\] Halo CE advances the timers by the tick; Halo 2 advances them by real frame time, and stops the motors while paused. \[C, HCEDEC, H2DEC; community reverse engineering\]
- Rumble strength scales with the damage effect’s scale, from a floor the effect sets, so a weak hit can still be felt. \[C, HCEDEC; community reverse engineering\]

**Player movement and look (Halo CE unless named).** Facts marked unreviewed come from CHIMCE; confirm them by play.

- Run speeds are 2.25 world units a second forward and 2.0 back and sideways; Halo 2 and 3 keep 2.25. Crouched speeds are 0.9, 0.65 and 0.6. \[O, HEKSTATS; C, HPMC, CHIMCE; community reverse engineering, unreviewed\]
- Velocity moves toward the wanted velocity by a fixed step each tick, reaching full speed or stopping in 8 ticks; there is no separate friction. Diagonals are normalised, and the stick has a 0.1 dead zone in the simulation, on top of the controller’s own. \[C, HCEDEC, CHIMCE; community reverse engineering, unreviewed for CHIMCE\] The 8 ticks fit c20’s run acceleration of 0.32 if that much speed, in world units a second, is added each tick (2.25 ÷ 0.32 ≈ 7, our arithmetic), and speedrunners measure strafing and backpedalling about 12% slower than forward and diagonals about 5% slower, as normalising onto 2.25 forward and 2.0 sideways predicts. \[C, C20BIPED, HRUNSCE\] The PC port turns analog movement into digital input because its netcode carries no analog movement. \[C, CHIMREAD; community reverse engineering\]
- In the air the stick steers at about a ninth of the ground rate. Walls clip velocity against up to three contact planes, with no bounce. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Gravity is 9.78 m/s², with no per-biped scale. A jump sets vertical speed to 2.1 world units a second rather than adding to it, and the next is allowed 6 grounded ticks after landing. Halo 2 and 3 jump at 3.08 and add gravity scales. \[C, INVCONST, CHIMCE, HPMC, ASMCHAR; community reverse engineering, unreviewed\]
- Jump height disagrees between sources: about 0.8 world units by the editing kit’s figures, 0.65 by CHIMCE. Crouching in the air lifts the feet 0.2, so a crouch jump clears more without going higher. \[O, HEKSTATS; C, CHIMCE, HPCJUMP; community reverse engineering, unreviewed\] The kit’s standing and crouch-jump heights, 0.80 and 0.99, both sit about 0.14 above CHIMCE’s 0.65 and 0.85, so the kit probably measured the ledge a player can clear rather than how high the feet rise (our inference). CHIMCE’s peak is what a 30 Hz step gives from a 2.1 jump speed and 9.78 m/s² gravity (our arithmetic). \[O, HEKSTATS; C, INVCONST, HPMC\]
- Falls are judged by impact speed along the surface normal, converted from tag distances; Invader’s build step turns each distance into a speed per tick of √(2 × gravity × distance), so 3, 6 and 16.5 units land at about 4.39, 6.21 and 10.29 world units a second. Falls from 3 to 6 world units deal 10 to 155 points, shields first, so a full-shield Spartan dies from about 6.1. Past the speed of a 16.5-unit fall, 105 points are dealt every tick in the air, so the player dies before landing. A hard landing stops input for 30 ticks. \[O, HEKSTATS; C, CHIMCE, CHIMHS, HPCJUMP, INVGLOBC, INVCONST; community reverse engineering, unreviewed for the CHIM keys\] Players report no fall damage in Halo 2 or 3; ODST and Reach have it again. \[C, HPCJUMP, HPHEALTH\]
- The player capsule is 0.2 world units in radius, 0.7 tall standing and 0.5 crouched, with the eye at 0.62 and 0.35. Crouching takes 0.2 s, and the camera moves with it. \[C, CHIMCE; checked against the disc\]
- The steepest walkable slope is 45°, and steeper ground counts as air, so the player slides. Uphill speed falls toward 0.65 of full at 45°. Step height is 0.12 world units running; there is no step-up code, and the kit advises invisible ramps under stairs. \[O, HEKSTATS; C, CHIMCE\]
- An elevator machine carries a player for 60 ticks after they last touch it; a moving vehicle does not carry one standing on it. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Look rates are 60 pitch and 120 yaw at the default sensitivity, 3; see Controller sticks and turning. \[C, HCEDEC, CHIMCE, BCLOOK; community reverse engineering\] Halo 3 ties sensitivity settings to turn rates, and weapon error can cap turning. \[C, ASMCHAR; community reverse engineering\]
- Griesemer says aim assist reads intent: slowing near an enemy means trying to aim, and the help was deliberately hidden. \[P, VICEHIST\]
- Magnetism blends the target’s angular motion with the player’s input, only while the player turns or moves, and is off by default for the mouse on PC. Autoaim bends shots toward the target within the larger of the deviation and autoaim angles; zoom divides angles by magnification and multiplies ranges. Spread comes after autoaim. See Aim assist in more detail. \[C, CHIMCE, C20WEAP, HPAUTO; community reverse engineering, unreviewed\]
- The nominal field of view is 70°. Zoom cancels on reload, switching, pickup, a throw, any damage or entering a vehicle. There is no head bob or landing dip, and recoil is camera shake only. \[O, HEKSTATS; C, CHIMCE; community reverse engineering, unreviewed\] Invader’s tag definitions give a unit camera’s field of view the same default, 1.22173 radians. \[C, INVADER; community reverse engineering\]
- c20: the “old NTSC player physics” biped flag forces walking 0.512, running 2.25 forward and 2.0 back and sideways, and run acceleration 0.32, the same as the non-PAL globals. Speedrunners find PAL walking about 17.5% slower. \[C, C20BIPED, HRUNSCE\] The kit gives a crouched step height of 0.08 world units beside the 0.12 standing, and jump distances of 1.36 crouched, 3.12 running and 3.30 for a crouch jump. \[O, HEKSTATS\]
- The motion tracker reaches 20 world units, measured horizontally in multiplayer, and shows units that fire, throw or move faster than 0.424 world units a second. Crouched walking, at 0.03 world units a tick, is well above that, yet players say it never shows (see Motion tracker). \[C, C20HUDG, CHIMCE, HPMOTION; community reverse engineering, unreviewed\]
- Halo 2 and 3 bipeds tune how the first-person camera follows the body, and Halo 3’s globals tune the death, orbiting, flying, saved-film and vehicle-transition cameras (see Camera and cinematics). \[C, ASMCHAR, ASMTAGS; community reverse engineering\]

**Crouching, jumping and landing in more detail (Halo CE).** From community specs; ticks are 30 Hz. \[C, CHIMCE, CHIMHS; community reverse engineering, unreviewed\]

- Jump and crouch are read as held each tick, not as presses. On a controller, crouch on the ground counts only while the stick is below 0.98 of full, because crouch was the stick click; in the air it always counts. Chimera’s notes agree in effect: on the ground the game turned crouching off while the player ran at full speed. \[C, CHIMREAD; community reverse engineering\]
- The stance is decided at the end of a tick, so crouching starts one tick after the press. Crouched acceleration is 0.0053 world units per tick².
- A crouched player letting go of crouch tests a point 0.5 world units above the bottom sphere’s centre. Any hit keeps them crouched that tick and blocks jumping. Only players run this test.
- A body crouches only if its crouch animations cover the held weapon. The Hunter’s and Flood combat Elite’s crouched capsules are as tall as their standing ones, so crouching only slows them.
- Weapon error depends only on the trigger and zoom, with no crouch or movement term. A “prevents crouching” weapon flag is an unused backport from Halo 3. \[C, CHIMCE, C20WEAP\]
- Gravity acts only in the air or while sliding, with no terminal velocity. Letting go of the stick in the air brakes at the air rate, so a full-speed jump lands at 0.0295 instead of 0.075 world units per tick.
- A jump keeps a higher vertical speed already present, from a lift or an explosion, and moves the biped on the next tick. Stun scales it by the globals’ turning penalty; the jumping penalty is unused.
- A flat jump peaks at 0.6526 world units after 19 ticks and lands on tick 39; at full run it covers 2.925. Crouching on the jump tick lifts the feet to 0.8526 and lands on tick 42. Crouching and standing over and over in the air extends airtime. \[C, CHIMCE, HPCJUMP\]
- The jump timer resets only on a jump, so walking off a ledge does not delay the next jump.
- Landing speed is the swept velocity into the ground’s normal, crouch lift included. Below 1.5 world units a second nothing happens; up to 5 is a soft landing of up to 18 ticks with movement unchanged; above 5 is a hard landing of 30 ticks, sliding to a stop in about 15 with jumping blocked.
- Falling damage has no instigator: a recent enemy attacker gets the kill, otherwise nobody, and no suicide is counted. It ignores difficulty in multiplayer, and Halopedia says in the campaign too. \[C, HPHEALTH\]
- Ground steeper than 45° is not ground, so a player falling onto it never lands; that may be why players survive falls onto steep rock or a Wraith (inferred). The kit gives the same 45° as the steepest walkable slope, and Halopedia says such slopes have no friction, so landing on one avoids fall damage up to a height limit. Players also avoid fall damage by entering a Banshee as they land on it, or by crouching just before impact, which can raise the damage if badly timed. \[O, HEKSTATS; C, CHIMCE, HPAVOID, HPFDR\]
- The globals’ maximum and harmful falling speeds are worked out at build time from the distances. Bipeds can be immune by tag flag, and units by a script flag. \[C, C20GLOB, C20BIPED, CHIMCE\]
- Invader refuses to build a map whose globals lack exactly one falling damage block, for the map types that need it. \[C, INVGLOBC; community reverse engineering\]

**Falling and crouching from Halo 2 to Reach.**

- Halo 2 keeps the Halo CE falling block and adds a damage velocity range. Halo 3 drops its vehicle and flaming-death effects and adds jumping, soft-landing, hard-landing and script damage effects. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 and 3 bipeds keep the death landing speed, described as the fastest a character can hit the ground and live. Halo 3 bipeds add a gravity scale and a scale on how long they take to notice they are airborne. \[C, ASMTAGS; community reverse engineering\]
- Reach names falling, jumping, landing and script damage effects, and a campaign-only terminal velocity past which a falling unit dies, with its own effect. \[C, ASMTAGS; community reverse engineering\]
- Reach bipeds add jump and land aim offsets and the point in the airborne animation where the falling overlay stops. Reach globals carry double- and triple-jump settings, unused as far as known, and player traits scale gravity from 50% to 600% and jump height up to 400%. \[C, ASMTAGS; community reverse engineering\]
- Halopedia: Halo 2 and 3 players die from kill barriers or unsurvivable fall speeds, not fall damage. ODST and Reach restore fall damage set by distance and independent of difficulty. \[C, HPHEALTH\]
- Halo 2 and 3: “prevents crouching” works for players, not AI, and a flying biped has a speed scale for flying while crouched. \[C, C20H3WEAP, ASMTAGS; community reverse engineering\]
- Halo 2 and 3 AI crouch past a danger threshold, and Halo 3 adds a threshold to stand again. Flags forbid combat crouching or crouch-shooting, and one makes AI crouch while searching. \[C, ASMCHAR; community reverse engineering\]
- Reach weapon barrels have separate firing penalties for standing and crouched, single and dual wield, so crouching changes how fast spread grows. They also have fixed penalties for reloading, switching, zooming and jumping. \[C, ASMTAGS; community reverse engineering\]
- Reach bipeds set standing, running, crouching and crouch-walking camera heights, heights per weapon class, and camera bob by speed. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 AI notice the player through sight, weapon fire, detonations and damage; c20 lists no footstep or movement sound. \[C, C20H3AI\]

**Weapons.** \[C, C20WEAP\]

- A weapon is a wieldable item. The same type also serves as objective items such as flags, and as vehicle-mounted guns.
- A weapon fires projectile objects, and may fire any object type.
- It has up to two triggers. Each sets a fire rate that can ramp up and down, projectiles and rounds per shot, a link to a magazine, optional charge-up behaviour, and how far AI can hear it.
- It has up to two magazines, each with loaded and reserve capacity and reload and chamber times.
- Energy weapons use heat, which builds per shot, recovers over time and forces an overheat above a threshold. A separate ageing value degrades a battery weapon as it is used.
- Spread grows between a minimum and maximum under sustained fire.
- Zoom levels, melee damage and first-person feedback such as camera shake are set on the weapon.
- Grenades are not weapons. They are projectiles referenced from the global settings.
- How an AI fires a weapon is tuned on the AI definition, not on the weapon.

**Projectiles (Halo CE).**

- A projectile is an object type. It sets initial and final velocity, a guided turning rate, air and water gravity scales, air and water damage ranges, a minimum velocity, a maximum range, a timer and when it starts, an arming time, a collision radius, AI perception and danger radii, flyby sound, impact and detonation noise, and effects for detonation starting and super-detonation. \[C, C20PROJ, INVADER\]
- Explosion damage is not a projectile field. It comes from the detonation effect, whose parts can include a damage effect. Impact damage and damage while attached are fields. \[C, C20PROJ, C20EFF\]
- Velocities are written per second and converted to per tick when the map is built. \[C, INVOBJ\]
- A flag adds the shooter’s full velocity to the projectile; without it, only the part along the line of fire is added. Another makes AI use arcing shots. \[C, C20PROJ\]
- The timer starts at once, after the first bounce or at rest; the game treats the last two alike. \[C, C20PROJ\]
- c20 says passing the far end of the air damage range removes a projectile without detonating, reaching maximum range detonates it, and impact damage falls from the upper to the lower bound between the near and far ends. \[C, C20PROJ\] Community specs narrow this: only a projectile with no maximum range and no timer is removed, once slowed to its final velocity, and the fade follows impact speed (see Projectile flight in more detail). \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- The documented impact damage formula: pick a random value between the damage effect’s two upper bounds; apply it in full up to the near end of the air damage range; fade it linearly to the lower bound by the far end; then multiply by the struck material’s modifier. With no damage range set, the random upper value always applies. \[C, C20DMG; community reverse engineering\] Community specs find the fade follows impact speed between initial and final velocity instead, so constant-speed bullets do full random damage at any range. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Four function inputs (range left, time left, tracer) drive attachments such as contrails and lights. A contrail draws a texture at intervals behind the projectile. \[C, C20PROJ, C20CONTRAIL\]
- Noise is silent, quiet, medium, loud or shout; shout reaches every AI in the level chunk. \[C, C20OBJ\]
- Each tick the next position is worked out from velocity and gravity scale, and a ray from the old position to the new one is tested against objects’ bounding radii and against object and level collision. With no hit, the projectile moves to the end of the ray. \[C, C20PROJ; community reverse engineering\]
- A collision radius adds two offset rays that test only objects, not the level. \[C, C20PROJ; community reverse engineering\]
- There is no hitscan: a projectile fast enough to cross the play space in one tick (at 30 ticks a second) acts like one, and slower ones must be led. \[C, C20PROJ; community reverse engineering\]
- Halo 2: a projectile moves its whole first tick in the tick it is fired, so a target closer than speed ÷ tick rate is hit at once; 343 calls that the hitscan range. 343’s ranges for the Battle Rifle class: Halo 2 13.333 WU, Halo 3 6, Halo 2 Anniversary 100, Reach’s DMR and Halo 4’s rifle 50. MCC’s 60 Hz halved Halo 2’s range and its projectile travel until a 2024 fix. \[O, HSMCC24\]
- Halo CE matches: projectiles fired during the object pass first update later in the same tick. \[C, CHIMPROJ; community reverse engineering, unreviewed\] Halopedia’s Halo CE weapon pages list a “hitscan range” of one tick of travel, speed ÷ 30, though it reads as worked out rather than measured. \[C, HPCEPIS, HPCEAR\]

**How projectiles meet surfaces (Halo CE).**

- A projectile has one response entry per material type. A response is disappear, detonate, reflect, overpenetrate or attach. \[C, C20PROJ, INVADER\]
- Each entry has a default response and a potential response. The potential one applies only within an angle range and a speed range, with a skip chance and flags for only or never against units; otherwise the default applies. \[C, INVADER, C20H3PROJ\]
- An entry also sets angle and speed noise, friction along and across the surface, and effects scaled by damage or angle. \[C, C20PROJ\]
- In Halo 3, bounce speed loss blends from along-surface friction for glancing hits to across-surface friction for head-on ones, and overpenetration works only through objects. \[C, C20H3PROJ\]
- Seven projectiles with the super-combine flag stuck in one biped set off its super-detonation. The number is fixed. \[C, C20PROJ\]
- Halo CE’s manual says plasma grenades stick to infantry; players report vehicles too, and not walls. \[C, HPPLASMA\]

**Projectile flight in more detail (Halo CE).** From community specs; speeds are world units (WU) per 30 Hz tick.

- The detonation timer is drawn between its bounds unless a flag fixes it at the lower one. A projectile that starts wholly inside water is marked under water. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- There is no acceleration range. Deceleration comes from the air or water damage range: a = (v0² − vf²) ÷ (2 × (upper − lower)). \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Slowing was meant to start after the range’s lower bound, but the engine waits lower ÷ v0 updates, a distance divided by a speed. So every stock projectile but the shotgun pellet slows from its first update; the pellet keeps full speed for three. \[C, CHIMPROJ; community reverse engineering, unreviewed\] Halopedia notes that in play the plasma rifle bolt slows straight away, although the tags suggest it should hold speed first. \[C, HPCEPR\]
- A projectile with no maximum range and no timer disappears once slowed to its final velocity: a plasma rifle bolt at about 30.8 WU, a Warthog bullet at about 100. \[C, CHIMPROJ; community reverse engineering, unreviewed\] Halopedia says the plasma rifle bolt lasts to 50 WU, the upper bound of its air damage range, which repeats c20’s rule rather than a measurement, so the distance is disputed. \[C, HPCEPR\]
- Each update spends one tick of movement in up to 10 segments, each ending at the tick’s end or at a surface; reaching the 10-surface limit requests a detonation. Gravity uses the air or water scale per segment, and gravity for the unspent part is given back at a hit. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Maximum range is measured with the average speed, and reaching it detonates the projectile, so rockets explode in mid-air at 128 WU. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Direct-hit damage depends on speed, not distance. With s = (impact speed − vf) ÷ (v0 − vf), clamped to 0 to 1, damage is (1 − s) times the lower bound plus s times a random value between the upper bounds. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Entering water is an overpenetrate response against the water surface: it switches the gravity scale and deceleration window and moves the projectile 0.001 WU through. A weapon refuses to start firing under water. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Every projectile, a player’s included, is deleted when its part of the level stops being active, meaning no player’s visible set reaches it. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Flight values, with gravity scales for air and water. Halopedia’s Halo CE weapon pages, from the kit’s tags, give the same speeds (times 30) and ranges; the needle row is the campaign needle. \[C, CHIMPROJ, HPCEAR, HPCEPIS, HPCESR, HPCESG, HPCEPR, HPCEPP, HPCERL, HPCENDL; community reverse engineering, unreviewed for CHIMPROJ\]

| Projectile | Initial to final speed | Range | Gravity | Guidance |
| --- | --- | --- | --- | --- |
| Sniper bullet | 33.33 | 1,000 | 0 and 0 | |
| Assault rifle bullet | 10.8 | 40 | 1 and 0.4 | |
| Pistol bullet | 10.0 | 40 | 1 and 0.4 | |
| Shotgun pellet | 4.67 to 3.33 | 40 | 1 and 0.4 | |
| Tank shell | 3.33 | 1,000 | 0 | |
| Plasma rifle bolt | 1.67 to 0.83 | ends when slowed | 0 | |
| Plasma pistol bolt | 0.83 to 0.5 | 50 | 0.1 and 0 | |
| Charged plasma bolt | 0.5 to 0.3 | 40 | 0 | 29°/s |
| Rocket | 0.4 to 0.333 | 128 | 0 | |
| Needle | 0.133 | 20 | 0 | 90°/s |
| Grenades | thrown at 0.333 | | 1 and 1 | |

- The multiplayer needler fires a separate needle, 5 WU a second (0.167 a tick) with 100°/s tracking and a 25 WU range, against the campaign needle’s 4, 90 and 20. Needles detonate 0.75 s after coming to rest. \[C, HPCENDL\]
- At 10 m (3.28 WU), pistol and rifle bullets hit on their first update; the plasma rifle bolt takes 3 updates, the plasma pistol bolt 5 and the needle 25. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- At a hit, impact speed is the speed into the surface less random velocity noise, and the impact angle runs from 0 for a grazing hit to 90° head-on, plus random angular noise. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- The potential response is used when it is set, the angle and speed lie in its ranges (an upper bound of 0 always passes), the unit-only rule is met and a fresh roll beats the skip chance; otherwise the default applies. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Reflect keeps (1 − perpendicular friction) of the sliding part and reverses the normal part, keeping (1 − parallel friction) of it; on stone a frag keeps 30% of its normal speed and 20% of its sliding speed. The axes are unchecked. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- After a response the velocity is turned by up to the angular noise and its length perturbed by up to the velocity noise. Below the minimum velocity it detonates; near zero it stops, and comes to rest on a surface facing up (normal z above 0.3). \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Overpenetrating an object multiplies velocity by (1 − initial friction) and ignores that object for the rest of the flight. Against the level, overpenetrate becomes attach for a projectile with a timer and detonate for one without. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- A detonation waits for arming, so an unarmed frag that reaches the 10-surface limit explodes the moment it arms. A projectile stuck in an object moves with the node it hit, and detonates on its next update if the object is destroyed, not merely killed. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Each needle that sticks resets the timers of every needle already in the target, so all detonate 0.75 s after the last. Seven or more set off a super-detonation at the target’s feet of 60 points with EMP plus 10 per needle, so exactly seven do not kill a full multiplayer Spartan. The player’s own biped has no supercombine in the campaign. \[C, CHIMPROJ; community reverse engineering, unreviewed\]

**Guidance (Halo CE).**

- Guidance is one turning rate on the projectile plus a trigger flag that makes the weapon track. \[C, C20PROJ, C20WEAP\] A player’s projectile follows the autoaim target picked when the shot was fired, and flies straight without one; how an AI’s shot picks a target is not described. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- A per-difficulty scale on guidance against the player exists in the globals. \[C, C20GLOB; O, H3DIFF for Halo 3\] It multiplies a homing projectile’s turn rate only when the target is a player’s unit, and is read on every update; Halo CE’s values are 0.5, 0.5, 0.75 and 1.0. \[C, CHIMCE, CHIMPROJ; community reverse engineering, unreviewed\] Reach also scales AI homing by difficulty on the projectile. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 weapons choose human or plasma tracking, and targets need matching flags. The plasma pistol’s charged shot tracks only shielded targets. \[C, C20H3WEAP\]
- Halo CE: with magnetism switched off, a needle still tracks. Each segment, a target ahead turns the velocity toward it by exactly the guided rate ÷ 30 radians, always the full amount, so it overshoots and wobbles; a target behind is not chased. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Halo CE: the target point is the target’s body marker plus a periodic wander offset of 1 world unit beyond 10 units’ separation, shrinking to 0 at 2. Guidance stops only when the target object is deleted, so a dead target is still followed. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Halo CE: the guidance-versus-player scale reads the game’s difficulty even in multiplayer, normally Normal, so a needle turning 90°/s turns 1.5° an update. \[C, CHIMPROJ; community reverse engineering, unreviewed\] The multiplayer needle turns 100°/s, which gives about 1.67°. \[C, HPCENDL\]

**Projectile flight from Halo 2 to Reach.**

- Halo 2 adds an acceleration range, the distance over which a projectile goes from initial to final velocity, separate from the damage ranges; the help calls them the speeds at maximum and minimum damage. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 splits guided turning into a lower and an upper rate, and Halo 3 adds a rate “at rest”. c20 reads the at-rest rate as applying before the acceleration range, after which a rate is picked between lower and upper, and marks this as needing research. \[C, ASMTAGS, C20H3PROJ; community reverse engineering\]
- Halo 2 flags include travels instantaneously, faster when owned by player, can track behind itself, robotron steering, don’t noise up steering, steering adjusts orientation and damage scales based on distance. \[C, ASMTAGS; community reverse engineering\]
- c20’s Halo 3 testing finds “travels instantaneously” quadruples the first tick’s velocity, every projectile gains about 0.2 world units of reach on its spawn tick, and robotron steering makes a homing projectile corkscrew. \[C, C20H3PROJ\]
- c20 also finds AI speed scales below 1 do not slow the projectile, yet the AI leads as if they did and so overleads; projectiles faster than 1,499 world units a second cannot attach; impact damage applies before detonation damage; and a plane up to about 61° counts as a floor. \[C, C20H3PROJ\]
- Halo 3 adds a guided outer-range error radius, inside which a tracking projectile aims near its target rather than at it, a bounce maximum range reset by each bounce, a super-detonation time, airborne and ground detonation effects, a flyby damage response and boarding detonation fields. \[C, ASMTAGS, C20H3PROJ; community reverse engineering\]
- Halo 2’s responses are detonate, fizzle, overpenetrate, attach, bounce, a dud bounce with no impact damage after it, and a ricochet fizzle. Penetration gains a maximum distance through each material, and responses are keyed by global material name. Halo 3 adds “turn physical” and flags exempting giants and “wuss players”; Reach adds an airstrike response. \[C, ASMTAGS; community reverse engineering\]
- Reach flags disable the instantaneous first tick, constrain gravity to the velocity bounds, allow deceleration below the final velocity so bouncers can rest, collide with physics-only surfaces for smooth stair bounces, detonate when attached to objects, and resist detachment by equipment. \[C, ASMTAGS; community reverse engineering\]
- Reach “supports tethering” waits for the trigger’s release and then detonates, with maximum latch times. Reach also adds an indirect-fire velocity for ballistic aim, ballistic arcing bounds on weapons, and danger-group burst counts that decide when shots count as dangerous to AI. \[C, ASMTAGS; community reverse engineering\]

**Triggers in more detail (Halo CE).** \[C, C20WEAP\]

- A trigger’s second mode can be normal, slaved to the first, blocking the first, loading other ammunition, or loading several rounds.
- Rate of fire ramps between bounds over acceleration and deceleration times. A weapon fires at most once per tick.
- Each projectile of a shot gets its own error unless a flag makes them share one. Distribution is a point or a fan.
- Error ramps from a first to a second angle under sustained fire and back, with a minimum error.
- Projectiles leave from an offset from the camera, or from the weapon’s trigger marker; a flag fires along the barrel instead of the view.
- A trigger may fire any object.
- Flags cover single shots, zoomed shots being perfect, and sticking when dropped.
- Charging runs through a charging time and a charged time to an overcharge action: none, explode or discharge. A discharging trigger can spew a shot every tick.
- Each round adds heat and age. Heat recovers, overheats and can detonate the weapon; age adds misfires.
- Firing effects cycle with shot count and can apply a damage effect to the wielder, such as camera shake.
- Bungie changed some single-player values at map build: the pistol’s and plasma rifle’s error, and the pistol bullet against elite shields. \[C, C20TOOL, INVOBJ\] The pistol bullet’s value is 0.8 there, against multiplayer’s 1.0. \[C, C20TOOL\]
- Halo 2 already splits triggers, an input and a behaviour, from barrels, which hold rate, error, projectile, heat and recoil; Halo 3 keeps the split. \[C, C20H3WEAP, ASMTAGS; community reverse engineering\]

**Weapon error and rate of fire in more detail (Halo CE).** From community specs; ticks are 30 Hz.

- Each trigger keeps an error value from 0 to 1. While held or spewing it rises by 1 ÷ (30 × error acceleration time) a tick, and when released falls by 1 ÷ (30 × deceleration time); a time of 0 means at once. \[C, CHIMCE; community reverse engineering, unreviewed\]
- The error keeps rising while the trigger is held even when nothing fires: empty, reloading, overheated, or between pistol shots. \[C, CHIMCE; community reverse engineering, unreviewed\]
- The widest angle is a blend from the lower to the upper error angle by the previous tick’s error value, so the first shot from rest uses the lower angle. The tilt is drawn uniformly between the minimum error and that widest angle, and its direction around the aim comes from a fixed table of 1,026 nearly uniform directions built from an octahedron. \[C, CHIMCE; community reverse engineering, unreviewed\]
- A tilt angle that is uniform, rather than uniform over area, clusters shots toward the centre. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Each projectile of a shot draws its own direction; “projectiles have identical error” copies the first, but the draws still happen. Each shot draws from the game-state generator in a fixed order: firing-effect choice, misfire roll, each projectile’s direction, then the heat detonation roll. \[C, CHIMCE; community reverse engineering, unreviewed\]
- The engine ignores the initial and final error, movement penalties, ready time, reload time and light power times. Reload length comes from the first-person reload-empty animation, even for a partial reload. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Only “use error when unzoomed” removes error while zoomed, and only the sniper rifle has it, so the pistol is as accurate zoomed as not. \[C, CHIMCE; community reverse engineering, unreviewed\]
- A held trigger fires every max(1, ceil(30 ÷ rate)) ticks, the rate blended between the trigger’s bounds with its own per-tick ramp. An idle counter caps at 127 ticks, so, c20 notes, MCC allows no rate below about 0.47 rounds a second. \[C, CHIMCE, C20H3WEAP; community reverse engineering, unreviewed\] Halopedia’s pages show the same rounding: the plasma rifle starts at 6 rounds a second rather than 7, the pistol fires about 3.33 rather than 3.5, and the flamethrower 10 rather than 12. \[C, HPCEPR, HPCEPIS, HPCEFT\]
- Multiplayer error values: \[C, CHIMCE; community reverse engineering, unreviewed\]

| Weapon | Error | Grows over | Recovers over |
| --- | --- | --- | --- |
| Assault rifle | 2° to 6.5°, +0.5° a shot, widest from the 10th | 0.6 s | 1 s |
| Pistol | 0.2° to 2°; shots 1 to 3 at 0.2°, 1.28°, 2° | 0.5 s | 0.2 s (6 ticks) |
| Plasma rifle | 0.5° to 5° | 2.5 s | at once on release |
| Needler | 4°, minimum 2° | 0.5 s | at once |
| Shotgun | fixed 10° for each of 15 pellets | | |
| Sniper rifle | 0.5° unzoomed, 0 zoomed | | |
| Warthog gun | 1° to 2° | 3 s | 1 s |
| Ghost gun | 0.5° to 3° | 2 s | 0.5 s |

**Weapon error from Halo 2 to Reach.**

- Halo 2 barrels have one error set for single and one for dual wielding, each with acceleration and deceleration times, a minimum error and an angle range. With the “old dual fire error code” flag the dual set applies whenever the weapon is dual wielded; without it, only while both weapons fire. \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]
- From Halo 2, a damaged weapon can skew its fire: when its damage state is flagged to damage a trigger, an angle picked once from a range is added to every later shot. \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]
- Halo 2 adds real recoil, an angle change per shot ramping between bounds with its own times and a curve (linear, early, very early, late, very late, cosine, one or zero). Halo CE’s recoil was camera shake only. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 barrels add shots per fire, a fire recovery time after a burst, and a soft recovery fraction during which a press is queued. In MCC’s Halo 3, community testing finds recovery adds a fixed delay, so a barrel fires at most once every 4 ticks, 12 times a second. \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]
- Halo 2 barrels choose a network prediction type. c20 explains Halo 3’s: with none, the host creates the projectile (rocket launcher); with continuous, every machine fires the barrel (automatic weapons); with instant, every machine makes a copy but the host’s does the damage (burst weapons). \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]
- Halo 3 barrels cap turning by error: one turn rate at minimum error and one at full, blended by a power curve, given as a pitch rate with yaw allowed double. The help gives look sensitivities 1, 3 and 9 as 40, 60 and 130 degrees a second. \[C, ASMTAGS; community reverse engineering\]
- Reach barrels drop the error acceleration time and grow error by penalty curves of the form error + curve(error), for firing standing or crouched, moving and turning (up to a maximum rotation), each for single and dual wield. \[C, ASMTAGS; community reverse engineering\]
- Reach’s deceleration time is how long an error of 1.0 takes to fall to the minimum, usually 0, which sprinting can raise through a global minimum weapon error. An “error ignores zoom” flag suggests error otherwise shrinks with zoom, and barrels can skip network sync of projectiles above an error threshold. \[C, ASMTAGS; community reverse engineering\]
- 343 described Reach’s bloom as the widest radius of the error cone, which grows while firing; the reticle only shows it. They called it the same mechanic as Halo CE’s pistol and Halo 3’s battle rifle spread. \[O, HB0811\]
- Bloom was put on the medium-range headshot weapons to make players pace shots. 343’s stated problem was that pacing paid only at range, while spamming was more reliable up close, so the DMR felt unreliable at its own range. \[O, HB0811\]
- The Title Update lets a game type scale the widest cone of every headshot weapon but the sniper rifles, from 0% (the DMR, Needle Rifle and Magnum fire exactly where aimed, said 343) to 300%, with 85% the standard. Halopedia adds that the Needle Rifle plays the same at 85% and 0%, since its reticle shrinks as fast as it grows. \[O, HB0811; C, HPRTU\]

**AI and projectiles (Halo CE).**

- An AI rank tunes its own firing: tracking, leading by projectile speed, bursts, special fire (a charged shot or the second trigger) and an error that falls back to the weapon’s. \[C, C20AV\]
- Actors inside a projectile’s danger radius may dive away; actor fields set chances to notice projectiles and to dive from grenades. \[C, C20PROJ, C20ACTOR\]
- Halo 2 adds avoiding grenade and mortar danger zones, dive and evasion reactions, and stun from a nearby blast. \[O, H2BEH\]

**Damage, shields and health.**

- One damage definition type covers projectile impacts, explosions, melee, falling and vehicle collisions. \[C, C20DMG\]
- An explosion deals full damage inside a minimum radius, then fades linearly to a lower bound at the maximum radius. \[C, C20DMG\]
- Projectile damage can fall off with distance travelled. \[C, C20DMG\]
- Raw damage is multiplied by a modifier for the material that was hit. \[C, C20DMG\]
- Damage goes to shields first, and any overflow carries into health. Flags allow shield-only damage and damage that skips shields. \[C, C20DMG\]
- A headshot flag makes a hit on the head region of an unshielded target an instant kill. \[C, C20DMG\] A community spec adds that it needs body damage left after the shield, that in the campaign it works only on targets that are not players, and that the test reads the collision material’s head flag, which is why a Hunter’s back skin counts as its head; c20’s field note says the `head` region, so the two disagree. \[C, CHIMHS, CHIMOBJ; community reverse engineering, unreviewed\]
- A damage definition also carries stun, knockback, camera shake, screen flash and controller vibration. \[C, C20DMG\]
- Maximum health and shields, the delay before shields recharge and the recharge time are set on the object’s collision definition. \[C, C20COLL\]
- An object is divided into up to eight damage regions. A region has its own damage threshold and can trigger effects when destroyed, such as forcing a weapon drop or disabling melee. \[C, C20COLL\]
- In Halo 2, physically simulated props apply and receive collision damage between minimum and maximum acceleration thresholds, with defaults in the global settings. \[O, H2CRATE\] Collision damage has two parts, each with acceleration and scale bounds: “game” damage is applied and received, “absolute” damage only received. Microsoft gives game damage as the speed of the object run into over the larger of the two objects’ speeds, a sentence that may be garbled. \[O, H2CRATE\]
- Damage has a category: none, falling, bullet, grenade, high explosive, sniper, melee, flame, mounted weapon, vehicle, plasma, needle or shotgun. Mostly it chooses what AI say. \[C, C20DMG\] Known engine uses: flame skips the target’s area damage effect, and falling and flame pick death lines; Reach adds an “assassinated” category and a death vocalization field (see Damage effects and materials in more detail). \[C, CHIMHS, CHIMSND, ASMTAGS; community reverse engineering, unreviewed for the CHIM keys\]
- Side effects are harmless, lethal to the unaware, and EMP, which empties shields. \[C, C20DMG\]
- Shields take the modifier of the shield’s own material type, so “plasma beats shields” is a high modifier against energy-shield materials. Overflow into health keeps the shield modifier. \[C, C20DMG, C20COLL\] A community spec adds that the shield step first removes the material’s bleed-through fraction, and that the overflow is then multiplied again by the hit material’s body multiplier and the effect’s body modifier, so both sets apply to it. \[C, CHIMHS; community reverse engineering, unreviewed\]
- c20: inside an explosion’s core radius, damage passes through level geometry; outside it, line of sight is needed. \[C, C20DMG\] This is disputed. The community spec reads the core radius only as how far apart four probe rays start around the line to a unit, none of which ignores the level, and Halo 3’s field help says a core radius above 0 only makes the obstruction test more precise (see What each test hits). \[C, CHIMPROJ, ASMTAGS; community reverse engineering, unreviewed for CHIMPROJ\] A play test settles it: a wall between a grenade and a target standing inside its core radius. A flag sets off dropped grenades. \[C, C20DMG\]
- Other flags: does not hurt the owner or friends, only hurts shields, skips shields. \[C, C20DMG\]
- c20’s Halo 3 page describes named damage types in the globals, a general one with a specific one on top. \[C, C20H3DMG\] Assembly’s Halo 2 field lists and Halopedia’s Halo 2 table show the move already happened in Halo 2; Halo 3 adds the Tilt table and custom response labels (see Damage types from Halo 2 to Reach). \[C, ASMTAGS, HPDMGTYPE; community reverse engineering for ASMTAGS\]

**Damage effects and materials in more detail (Halo CE).** Facts from the CHIM keys are community reverse engineering, unreviewed.

- A damage effect has 40 material modifier slots: 0 to 32 are the 33 material types, and 33 to 39 are zero and unused. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- It also has a “do not scale damage by distance” flag, a cutoff scale, a flat sound played to a damaged local player, and “breaking effect” forward and outward velocity, radius and exponent, which push the shards of a broken surface. \[C, C20DMG, CHIMPROJ; community reverse engineering, unreviewed for CHIMPROJ\]
- The vehicle pass-through penalty is the share of a direct hit on a vehicle kept from its riders. Camouflage damage on the disc adds shotgun pellet 0.18, plasma bolts 0.12 and rocket 1 to the values under Active camouflage, and the firing effects remove 0.01 a shot on the assault rifle and 1.0 on the plasma pistol. \[C, CHIMPROJ, CHIMHS; community reverse engineering, unreviewed\]
- Category values: 0 none, 1 falling, 2 bullet, 3 grenade, 4 high explosive, 5 sniper, 6 melee, 7 flame, 8 mounted weapon, 9 vehicle, 10 plasma, 11 needle, 12 shotgun. Needles count as bullet, and the needler’s supercombine explosion as grenade. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- c20 says the category mostly drives AI dialogue, with side effects for falling, flame and vehicle. Two are documented: flame area hits never play the target’s area damage effect, such as blood; and at death, falling picks the “death falling” line and flame “death agonizing”, while any effect with instantaneous acceleration of 2 or more picks “death flying”. \[C, C20DMG, CHIMHS, CHIMSND; community reverse engineering, unreviewed for the CHIM keys\]
- AI kill and “hurt enemy” lines come in nine weapon kinds: bullet, needler, plasma, sniper, grenade, explosion, melee, flame and shotgun. No source maps the 13 categories onto them. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- Damage flags by bit: 0 does not hurt the owner, which area damage skips; 1 can cause headshots; 2 pings resistant units and 4 does not ping units, both animation only; 3 does not hurt friends, so area damage skips anyone not an enemy of the owner’s team; 5 detonates explosives, which doubles the push on vehicles, sets off dropped grenades outside multiplayer and is the only way to hurt objects that only explosives can damage; 6 only hurts shields; 7 causes flaming death; 8 makes damage arrows point down; 9 skips shields; 11 can cause multiplayer headshots; 12 is infection form pop, which works in the campaign only. \[C, CHIMPROJ, C20DMG; community reverse engineering, unreviewed for CHIMPROJ\]
- Bit 10 is “only hurts one infection form” to c20 and to Assembly’s Halo 2 and 3 lists, and “does not hurt infection forms” to the community spec. \[C, C20DMG, ASMTAGS, CHIMPROJ; community reverse engineering, unreviewed for CHIMPROJ\]
- Disc multiplayer flag values: melee 0x5; pistol and sniper bullets 0x2; plasma rifle bolt 0x804; plasma pistol and Ghost bolts 0x4; grenade, rocket, tank shell and supercombine explosions 0x20; flame 0x80; everything else 0. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- The “elite energy shield” slot is the modifier for material type 30, the shield material Elites and Sentinels name. Tool patches only the campaign pistol bullet’s value there, the only multiplayer damage effect found to differ between Blood Gulch and the campaign maps. \[C, C20DMG, C20TOOL, CHIMOBJ; community reverse engineering, unreviewed for CHIMOBJ\]
- Instantaneous acceleration on the disc: frag, plasma and stuck plasma grenades 4; rocket and tank shell 6; supercombine 2; the Spartan’s unarmed melee 1.5; every bullet, bolt, needle, pellet, weapon melee, flame, fall and vehicle effect 0. A killing hit of 2 or more drops the victim’s weapon at once; otherwise it falls at a random point between a quarter and three quarters of the death animation. \[C, CHIMHS, CHIMPROJ; community reverse engineering, unreviewed\]
- The globals’ flaming-death effect is category flame and deals 5,000. Falling and fatal-distance effects are category falling, and vehicle collision is category vehicle at 1,000. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- `continuous_damage_effect` is an unused tag that shakes and rumbles players near a looping sound; its damage and modifier fields are never read. \[C, C20CDMG\]
- Sample disc modifiers, with types 12 hunter armour, 13 hunter skin, 14 elite body, 16 jackal shield, 19 and 20 Flood combat and carrier, 21 cyborg, 22 cyborg shield, 25 sentinel and 30 elite shield: \[C, CHIMPROJ; community reverse engineering, unreviewed\]
  - Assault rifle: 1 on flesh, 0.5 on Hunter, 0.65 on Flood, 0.7 on elite shield, 0 on jackal shield, 0.25 on metal (types 5 to 7). Halopedia’s copy of the kit’s table agrees and adds 0.6 on engineer and 0 on every terrain type. \[C, HPDMGTYPE\]
  - Pistol: 1.5 on cyborg body and Flood, 0.2 on Hunter armour, 4 on glass.
  - Plasma rifle: 2 on cyborg shield, elite shield, sentinel and force field; 0.5 on cyborg body and Hunter. Charged plasma bolt: 4 on force field and sentinel, 1.5 on elite shield, 0.2 on human flesh.
  - Sniper: 2 on elite shield, 0.05 on Flood. Plasma grenade: 4 on elite shield, carrier and sentinel; 1.5 on jackal shield.
  - Flame: 4 on glass and carrier, 2 on combat form, 0.4 on Elite body and sentinel. Weapon melee: 1.4 on cyborg body and shield; 0.2 on Flood, sentinel and Monitor.
  - Explosions do 0 to the engineer’s force field, the Monitor and the hunter shield. The fuel rod does 0 to both Hunter materials, so Hunters are immune to it, and ice (31) and hunter shield (32) read 0 on every disc effect.
- The collision model’s vitality fields: flags and an indirect damage material; maximum body vitality, friendly damage resistance, a localized damage effect and an area damage effect with its threshold; body damaged, depleted and destroyed effects with their thresholds; maximum shield vitality and the shield’s material type; a shield failure function, threshold and failing bleed-through fraction; minimum stun damage, stun time and recharge time; shield damaged, depleted and recharging effects; and body system shock, which the damage code never reads. \[C, C20COLL, CHIMHS; community reverse engineering, unreviewed for CHIMHS\]
- The indirect material is used for a hit with no material: area damage, melee, falls and the share passed to riders. \[C, CHIMHS; community reverse engineering, unreviewed\]
- Collision model flags: takes shield or body damage for children, the chain stopping at the first body that takes it; always shields friendly damage, skipping the bleed-through and failing rules; passes area damage to children; parent never takes body damage for us; only damaged by explosives; only damaged while occupied. \[C, C20COLL, CHIMHS; community reverse engineering, unreviewed for CHIMHS\]
- A model has up to 32 materials, each with a name, a head flag, a material type, a shield bleed-through fraction from 0 to 1 that the field calls a percentage, and shield and body multipliers. The multiplayer Spartan has four, all type 21 with no bleed-through; only the legs (calves and feet) differ, at body multiplier 0.8, so only the head flag and the legs depend on where a Spartan is hit. \[C, C20COLL, CHIMHS; community reverse engineering, unreviewed for CHIMHS\]
- Each collision node has a damage part that picks flinch and death animations: gut, chest, head, left or right arm, hand or foot. The leg parts are unused, and a hit with no node counts as gut. \[C, CHIMHS; community reverse engineering, unreviewed\]
- Region flags “inhibits melee”, “inhibits weapon attack”, “inhibits walking”, “forces drop weapon” and “causes head-maimed scream” act when the region is destroyed, and the unit then screams its maimed-limb or maimed-head line. \[C, C20COLL, CHIMHS, CHIMOBJ; community reverse engineering, unreviewed for the CHIM keys\]

**How a hit becomes damage (Halo CE).** From community specs, in the order the game runs them. \[C, CHIMHS, CHIMPROJ; community reverse engineering, unreviewed\]

- Amount: ((1 − s) × the minimum + s × a random value between the effect’s bounds) × a multiplier × a game multiplier. Here s is the speed, distance or melee scale, the multiplier is 1 except for riders, and the game multiplier comes from multiplayer health options and traits. In single player an AI attacker’s damage is then scaled by its actor, and an enemy’s by the difficulty table’s enemy damage row. An amount of 0 or less does nothing: no shield-delay reset, no flinch, no unzoom.
- Chain: a direct hit goes to the hit object and up its parents, outermost first, as the children flags allow. An area hit or a player’s melee goes to the target alone. A hit is friendly when the attacker’s team is not an enemy of the target’s.
- Instant kills: “lethal to the unsuspecting” kills here, before any shield, unless the unit is flagged “never unsuspecting”; the later steps still run on the body.
- Material: the hit material if this object was the one hit, otherwise the indirect material. It gives the head flag, the bleed-through λ, the shield multiplier k_s, the body multiplier k_b and a type; μ_s is the effect’s modifier for the shield’s material type and μ_b its modifier for the hit material’s type.
- Shield: unless the effect skips shields, the event bypasses them (AI riders) or there is no shield, a shield that is not empty takes D_s = (1 − λ) × T, or all of T for a friendly hit, times the failing factor where failing applies, and loses k_s × D_s × μ_s points. If that is more than is left, or the side effect is EMP, the shield drops to 0 and the excess points go back into T.
- Shield delay: any hit that ran the shield step restarts it if D_s is at least the minimum stun damage or the shield is now 0. A hit that skips shields never restarts it.
- Body: unless the effect only hurts shields, a = k_b × T, cut by the friendly damage resistance for a friendly hit, divided by maximum body and multiplied by μ_b. The headshot test follows, setting body to 0 before the subtraction and forcing a hard flinch (see Shields and headshots in more detail), then region damage and the thresholds: destroyed, death below 0, damaged.
- Overflow is multiplied twice: it already carries k_s × μ_s and then takes k_b × μ_b, so a melee’s 1.4 applies twice to its overflow.
- Aftermath, in order: the push, statistics, then the unit’s reactions: AI memory of the damage, camouflage loss, the flinch or death animation, the attacker list, damage sounds and unzoom, since any shield or body damage drops a scoped player out of zoom.
- Body never regrows; only a health pack restores it, to full at once. A unit dies only strictly below 0.
- Points are stored as a fraction of maximum × the difficulty value, so the vitality, shield and recharge rows act through the maxima, while the enemy and friend damage rows act on the amount. Multiplayer reads Normal, where every value is 1.

**Campaign characters against these rules (Halo CE).** From a community spec. \[C, CHIMOBJ; community reverse engineering, unreviewed\]

- Elite: 100 body and 100 shield of type 30, a 12 s delay and a 10 s recharge; a special Elite has an 8 s delay. Jackal: 60 body, and a 100-point arm shield of type 16 that returns all at once 15 s after its last damage. Hunter: 200 body, no shield. Grunt 40. Flood combat forms 80, carrier 40. Sentinel: 80 and 80 of type 30. The Monitor has a shield of 10 billion points.
- Marine: 50 body and 50 shield of type 23, always failing: threshold 1, failing bleed-through 0.2, an 8 s delay and a 1 s recharge. The failing shield multiplies shield damage by 0.8σ + 0.2 after the bleed-through, σ being the shield fraction left, and the bled-through share always reaches the body, so a pistol head shot kills a Marine at full shield.
- An actor variant’s maxima, when above 0, replace both maxima; delay and recharge still come from the model.
- Jackal: every material but the shield bleeds through 1.0 with shield multiplier 0, so body hits ignore the shield, and the shield material has body multiplier 0. Explosions use the indirect “unarmored” material and ignore the shield. Bullets have modifier 0 for type 16, the plasma weapons 1 and the plasma grenade 1.5.
- Hunter: its head material is the orange skin on its back and belly, so a pistol or sniper hit there kills outright. Its armour takes 0.2 to 0.5 from most weapons, and the shield arm and spikes have body multiplier 0. The Flood forms have no head material, so they never take headshots.
- Hunters, Flood combat forms and carriers are “never unsuspecting”, so a melee from behind does not kill them outright.
- Hard-ping thresholds: Elite 0.3, Grunt 0.25, Jackal 0.2, Hunter 0.25, Flood combat 0.13, or 0.03 with “resists pings”. Hard-death thresholds: Elite 0.3, Grunt and Jackal 0.4, Hunter 0.2, Marine 0.4, Flood 0.26.
- The campaign Spartan adds the unit flags “runs around flaming” and “shields fry infection forms” to the multiplayer Spartan’s.

**Damage types from Halo 2 to Reach.** Assembly facts are community reverse engineering. Every table value comes from Halopedia’s copies of the kits’ tables and needs a second source.

- Halo 2 keeps Halo CE’s category list and side effects but drops the per-material modifier list. Its damage effect names a general and a specific damage type instead. \[C, ASMTAGS; community reverse engineering\]
- Halo 2’s globals hold a damage table of named damage groups, each listing armour modifiers by name with a multiplier. Each global material names a general and a specific armour and a parent material, and keeps its Halo CE material type. \[C, ASMTAGS; community reverse engineering\]
- Halopedia’s Halo 2 example: the sniper rifle’s general damage is `bullet_fast`, ×0.5 against Brute health, and its specific damage `sniper` adds ×2 against Spartan and Elite shields. A blank cell means ×1. Types are shared: the SMG and magnum both use `bullet_slow`. \[C, HPDMGTYPE\]
- Halo 2’s columns: all, bullet slow and fast, plasma slow and fast, bullet and plasma vehicle, explosion small, attached and large, collision, melee, cutting, burning, emp, sniper, anti flood, kill flood, sentinel melee and no damage. The last five are filled in only a few rows, which suggests they are specific types. Its rows are families with sub-materials: liquid, soft, tough, hard, brittle, energy, energy shield (thin, thick, invincible), energy holo, sentinel and sentinel enforcer. \[C, HPDMGTYPE\]
- Halo 2 values: thin energy shields take 1.5 from slow plasma, 2 from burning, 500 from EMP and 2 from sniper; thick ones take 0 from slow and fast bullets and 0.5 from fast plasma. Tough floodflesh takes 1.25 from slow bullets, 0.5 from plasma, 4 from cutting, 6 from anti flood, 2 from kill flood and 6 from sentinel melee. The Hunter’s soft flesh takes ×2 from bullets and plasma and 4 from sniper, thick metal 0.25 from slow bullets and 0.1 from slow plasma, and liquid and “no damage” are 0 throughout. \[C, HPDMGTYPE\]
- Halo 2 materials gain “flammable” and “biomass” flags that no source explains; Reach adds “rad xfer interior” and a material to report when rained on. A model material names a global material and a damage section, the shield names its own global material, and the indirect material absorbs area and child damage. Halo CE’s per-material bleed-through and shield and body multipliers are gone from the model. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 marks the multiplayer headshot bit obsolete. New flags ignore seat scale for direct damage, force a hard ping and spare players; “does not hurt friends” is help-texted as area damage only; effect flags add “area damage players only”. New fields: inner and outer cone angles, rider direct and transfer scales replacing the pass-through penalty, an AI stun radius and bounds, a shake radius and an EMP radius. The core-radius help says it only makes the obstruction test more precise. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 player feedback moves into a “player responses” block keyed shielded, unshielded or all, each with a screen flash, two rumble motors and a sound, so a hit can feel different while the shield holds. \[C, ASMTAGS; community reverse engineering\]
- Weapons and barrels gain a damage reporting type: a list of weapons and vehicles plus Guardians (value 0), falling, generic collision, generic melee and generic explosion. c20 calls its use unknown. \[C, ASMTAGS, C20H3WEAP; community reverse engineering for ASMTAGS\]
- Halo 2’s globals give AI danger values for shield, extended shield, body and extended body damage, and characters set the thresholds at which damage counts as extended. Characters also have soft and hard ping thresholds with and without shields, a stun threshold that starts the stunned behaviour and stun time bounds, fed by the damage effect’s AI stun bounds scaled by distance; c20’s example is Grunts holding their heads. \[C, ASMTAGS, ASMCHAR, C20H3DMG; community reverse engineering for the Assembly keys\]
- Halo 3 keeps general and specific damage and adds a custom response label. A model’s instant response can fire always, only when labels match, only when they differ, or on a match or an empty label; c20’s example is the flamethrower and firebomb carrying “fire”, which sets a target alight at a health threshold. The specific type multiplies after the general, so ×2 and ×2 give ×4, and Halo 3 supports no negative damage or modifiers. \[C, C20H3DMG, ASMTAGS; community reverse engineering for ASMTAGS\]
- Halo 3 adds a second damage table, used while the Tilt skull is on. Its columns add infection, laser and explosion carrier and drop kill flood and sentinel melee; its rows add soft floodflesh, invulnerable metal, brittle flood, solid energy shields, the Monitor’s invincible shield and infection. \[C, HPDMGTYPE\]
- Halo 3 normal-table values: thin shields take 1.5 from slow plasma, 1 from bullets, 2 from burning and 1 from EMP; thick shields 0 from slow and fast bullets and 0.5 from vehicle bullets and fast plasma; tough organic 0.5 from slow bullets and slow plasma; tough floodflesh 0.25 from fast bullets and fast plasma, and 2 from anti flood and burning. \[C, HPDMGTYPE\]
- The Tilt table against the normal one: bullets against thin shields fall from 1 to 0.25 while slow plasma stays 1.5; slow plasma against soft organic falls from 1 to 0.5, and against tough organic from 0.5 to 0.1; thick metal takes 0 from all slow and fast bullets and plasma; and two player-only rows appear, a thin player shield taking ×4 from bullets and thin player metal ×3 from plasma. \[C, HPDMGTYPE\]
- ODST’s tables cut bullet types against personal energy shields, and vehicle plasma too but not vehicle bullets. MCC added `bullet_fast_h3` for ODST’s battle rifle. \[C, HPDMGTYPE\]
- New Halo 3 damage flags: transfer damage always uses minimum, forces hard ping if body damage, does not overcombine, enables special death (c20: a Ghost that explodes at once only when a rocket kills it), cannot cause betrayals, uses old EMP behaviour, ignores damage resistance, forces a special kill on death and causes magic deceleration. New fields add an area spike radius and damage bump, extra damage near the centre. \[C, ASMTAGS, C20H3DMG; community reverse engineering for ASMTAGS\]
- Halo 3 moves player feedback into a separate `damage_response_definition` tag, with classes keyed shielded, unshielded or all and an “ignore on no damage” flag. A class has a screen flash with seven blend types, motion blur, a directional flash with size, scales and colour, rumble, a camera impulse and camera shake. \[C, ASMTAGS, C20H3DMG; community reverse engineering for ASMTAGS\]
- Halo 3 models name collision and response damage reporting types. Characters can take cover when the shield falls below a fraction and leave it when the shield recovers, and use shield equipment below a vitality fraction once recent body damage is low enough. \[C, ASMTAGS, ASMCHAR; community reverse engineering\]
- Reach adds category 13, “assassinated”, and a death vocalization field whose default lets the code choose the line, the others naming lines such as fall, major, headshot, silent, thrown, space and assassination. \[C, ASMTAGS; community reverse engineering\]
- New Reach flags: “affects model targets” spreads direct damage over model targets as area damage already is, plus “forces hard ping always”, “area of effect skip obstruction test” and “does not hurt boarders”. New fields: a falloff function; a damage stun, how long recovery of current body damage is held off; a soft-ping pain-screen scale; custom response labels; a shield render scale; and damage sounds split by lethal-instantaneous (headshots and assassinations), lethal and non-lethal, and by object type. The rider damage scales are marked deprecated. \[C, ASMTAGS; community reverse engineering\]
- Reach globals name a default damage response and a friendly-fire response for any time a teammate shoots the player, a player shield spillover value (the shield needed to block spillover from damage that does not spill over), and current and recent damage decay delays, times and rates for players, AI and shield impacts. Help text caps each delay at 4.1 s because the timer is a byte of 127 ticks. \[C, ASMTAGS; community reverse engineering\]
- Reach’s damage response adds flags that suppress directional flashes or arrows or apply only when zoomed, centre and offscreen flash sizes and alphas, an arrow colour, a ping duration and scale, references for rumble, camera shake and “simulated input”, and an area control with falloff by distance, angle and object function from the head or the camera. \[C, ASMTAGS; community reverse engineering\]
- Reach characters gain a player damage scale, applied when the player hurts them (0 means 1), and their ping thresholds become absolute damage, no longer fractions. \[C, ASMCHARR; community reverse engineering\]
- Halopedia: Reach’s table drops anti flood, the Hunter’s soft flesh and sentinel. Its columns are all, bullet slow, fast and turret, sniper, needle, plasma slow, fast and turret, laser, explosion small and large, collision, melee, cutting, burning, emp and no damage. Thin shields take 2 from needles and 1.6 from slow plasma; thick shields 0.125 from slow bullets, 0.75 from sniper and 1 from slow plasma; tough organic 0.5 from slow bullets, needles and slow plasma. In practice Reach dropped specific types: the sniper has one `sniper` type. \[C, HPDMGTYPE\]
- No Bungie talk or post found explains why plasma beats shields and bullets beat flesh. Halopedia says damage types were never formally described to players, apart from plasma stripping shields, and Griesemer’s plasma rifle talk is, by its listing, about bolt speed and Legendary balance. \[C, HPDMGTYPE; P, GDC11PR\]

**Damage from scripts (Halo CE to Reach).**

- Halo CE: `damage_new` applies a damage effect at a cutscene flag, lava being the example, and `damage_object` applies one to an object. Scripts set current and maximum body and shield vitality by unit or list. \[C, C20HSC, C20HSDOC\]
- Halo 2 adds `damage_objects` and `damage_players`; `object_cannot_die`, which pins vitality at a minimum, tested by `object_vitality_pinned`; `unit_only_takes_damage_from_players_team`, whose help says it was made for the Tartarus fight; `cs_abort_on_damage`; and `damage_control_get` and `damage_control_set` by string. \[C, C20HSC2, C20HSDOCX\]
- Halo 3 changes `damage_object` to take an object, a damage section name and an amount, with `damage_object_effect` taking the effect tag. `object_set_collision_damage_armor_scale` sets how well an object resists collision damage, 0 meaning 1 and above 1 protecting more. \[C, C20HSC3, C20HSDOCX\]
- Reach adds `object_ignores_emp`, whose help names vehicle disabling as an EMP side effect, `object_immune_to_friendly_damage`, and getters for recent body and shield damage. \[C, C20HSCR, C20HSDOCX\]
- No function in c20’s lists from Halo CE to Reach asks what damage type or category hurt or killed a unit. \[C, C20HSC, C20HSC2, C20HSC3, C20HSCR\]

**Melee.**

- Halo CE: a back melee normally kills at once; a unit flag opts out, and the Flood use it. Other unit flags make melee always fatal or stop it at shields. \[C, C20UNIT\] The kill is a side effect of the melee damage effect, not of the unit (see Melee in more detail). \[C, CHIMHS; community reverse engineering, unreviewed\]
- Halo CE: the player’s melee uses two damage effects on the held weapon, one for the target and one for the attacker. Weapon flags can block melee or grenades. \[C, C20WEAP\]
- Halo CE: AI melee is tuned on the actor: a minimum gap between attempts, where the swing starts relative to the target, how long to chase, and a leap range, speed and chance. The rank sets the distances that start and abort a charge, with a separate pair while berserk. \[C, C20ACTOR, C20AV\]
- Halo CE: there is no lunge toward the target. A standing melee takes about three quarters of a player’s shields and a running one all of them. \[C, HPMELEE; player observation\] Damage scales with forward speed, and a melee after a long time airborne scales higher still. \[C, CHIMCE, CHIMHS; community reverse engineering, unreviewed\] Halopedia adds that a jumping melee takes the shield plus one health bar, which fits the community spec’s 77 to 98 points (see Melee in more detail). \[C, HPMELEE\]
- Halo 2: melee gains a lunge and scales with movement, and the energy sword lunges once the reticle turns red. AI sneak up on a target whose back is turned and charge when cornered. \[C, HPMELEE, H2MAN; O, H2BEH\]
- Halo 3: melee hurts only on animation frames marked as key frames, and one swing hits a target at most once. A melee weapon such as the sword lunges up to its auto-aim range, effectively about 5.2 world units; an ordinary melee searches the damage pyramid, 0.8 world units deep by default. \[C, C20H3DMG, C20H3WEAP, ASMTAGS\]
- Halo 3: weapons have separate damage for a normal melee, a lunge, an empty weapon and two swords meeting. A side effect kills at once from behind unless the character opts out. \[C, C20H3WEAP, C20H3DMG\]
- Halo 3: AI cannot melee while moving or jumping, and use the character’s melee damage unless a flag says otherwise. \[C, C20H3AI\]

**Melee in more detail (Halo CE).** From community specs; ticks are 30 Hz. \[C, CHIMCE, CHIMHS, CHIMPROJ; community reverse engineering, unreviewed\]

- The player’s melee has no target search and no movement. It casts 25 probe segments 0.8 world units long along the aim from the head marker, on a 5 × 5 grid 0.1 world units apart, against everything a projectile can hit except the attacker. Halopedia ranks melee reach by weapon instead, the rocket launcher longest and the pistol shortest, without a source, so a single probe length is disputed; Halo 3 and Reach default the damage pyramid’s depth to the same 0.8. \[C, HPMELEE, C20H3WEAP, ASMTAGS\]
- The nearest biped hit wins, and any biped beats any other object; then the first other object; then the level, which may be a breakable surface. A hit on a child object other than a weapon counts on its parent.
- Only a biped takes the damage. A struck vehicle is pushed along the aim by 0.035 times its acceleration scale, in world units per tick.
- Melee damage is area damage on the target alone, with no node, region or material, so a melee is never a headshot.
- Timing comes from the weapon’s first-person melee animation of F frames with key frame K: the hit lands K + 1 ticks after the press, and the weapon is busy for F − floor(F/4) ticks.
- Hit and free ticks by weapon: assault rifle 4 and 29, pistol 5 and 35, shotgun 5 and 28, plasma rifle and sniper rifle 7 and 28, plasma pistol 5 and 26, needler 7 and 37, rocket launcher 5 and 40, flamethrower 9 and 40.
- Holding the button repeats the melee. It cannot start while zoomed (still to check in play), while a plasma pistol charges, or with a weapon that prevents melee. On the tick a melee starts, the weapon can still fire.
- A melee, a throw or a weapon switch settles a reload in progress: past half the reload animation it completes at once, otherwise it is lost.
- A hit on anything with a material applies the weapon’s melee response effect to the attacker and plays the globals’ melee sound for that material. \[C, CHIMCE, C20GLOB\]
- The damage scale s is forward speed over the 2.25 world units a second run speed, clamped to 0 to 1; after more than 15 airborne ticks it is 1.5, which the spec calls a lunge. Damage is (1 − s) × the minimum plus s × a random value between the effect’s bounds.
- Every multiplayer gun’s melee has a minimum of 40, bounds of 50 to 60 and a 1.4 modifier against the Spartan’s body and shield. That gives 56 shield points standing, 70 to 84 running and 77 to 98 jumping, against 75 shield points, which fits players’ reports. Halopedia’s Halo CE melee page, from the kit’s damage effect, gives the same values, names the 40 as the floor by speed, and adds a 0.5 world unit radius, ×0.2 against Flood combat and carrier forms and Sentinels, and 0 against level materials. \[C, CHIMHS, CHIMPROJ, HPMELEE, HPCEMEL; community reverse engineering, unreviewed for the CHIM keys\]
- The flamethrower’s melee is 70 to 80 at random with a floor of 60 by speed, ×1 against cyborgs rather than 1.4. \[C, HPCEMEL\] The flag’s and ball’s melee is a flat 80 with no modifier, and the Spartan’s own melee, used only with no weapon, 1,000.
- The back kill is the melee effect’s “lethal to the unsuspecting” side effect. A target is unsuspecting when the attacker is anywhere behind a plane through its centre at right angles to its 3D look direction, pitch included. Halopedia confirms that a melee in the back kills a Marine at once; no second source defines “behind”. \[C, HPMELEE\]
- That kill goes through any shield, even an overshield still charging, and a unit in an asleep seat counts as unsuspecting. A unit flag opts out. \[C, CHIMHS, C20UNIT\]
- When two players kill each other with melee at the same moment, one death is credited to “The Guardians”. \[C, HPMELEE\]

**Melee from Halo 2 to Reach.**

- Halo 2 weapons gain melee aim assist: a magnetism angle and range, and extra throttle toward the target while meleeing, beyond a minimum distance and within an angle of the player’s own stick direction. So the lunge is extra steering input, not a teleport. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 finds melee targets in a “damage pyramid”, a frustum from the camera set by two angles and a depth. Halo 3 and Reach default the depth to 0.8 world units, Halo CE’s probe reach, and c20 notes it can exceed the lunge range. \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]
- Halo 2 weapons gain first-, second- and third-hit combo damage, a lunge damage for the energy sword, and melee-only and primary-trigger-melee flags. Halo 3 leaves the combo fields unused and adds empty-weapon and clang damage, with a clang effect between the two players. \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]
- In Halo 3 only an energy sword is understood to clang, against another sword when both lunge. \[C, C20H3WEAP\]
- Halo 3 flags allow an unaimed lunge and disable the small physics dash ordinary melees otherwise get. A sword-charge trigger lunges when the reticle is red on a target within lunge range and melees normally otherwise. Units gain a melee sound that overrides the material’s. \[C, C20H3WEAP, ASMTAGS; community reverse engineering\]
- Halo 2 and 3 characters have a charge block: a melee consider range, a chance per second to start a melee, attack and abort ranges, a give-up timeout, a retry delay, and a leap range, chance, ballistic fraction and delay. \[C, ASMCHAR; community reverse engineering\]
- Halo 3 adds ideal and maximum leap velocities, how far a charge may leave its firing positions (5 world units by default, 9 when the target is within 3), and how long the AI takes damage before covering or berserking (3 s by default). A proximity melee distance makes a self-preserving AI melee anyone closer. \[C, ASMCHAR; community reverse engineering\]
- Reach moves melee into a block on the weapon. Lunge range defaults to 1.22 world units, fields place explosive effects along the pyramid, and a clang damage lets an ordinary weapon hurt a sword user. Triggers gain a melee recovery time after firing, part of which can queue a melee. \[C, ASMTAGS; community reverse engineering\]
- Reach bipeds gain a melee damage class, an off-hand native melee override, obstacle-smash damage, and assassination fields: the damage, a knife weapon with its markers, a start response and the prompt. Player traits scale melee from 0 to 300% or make it an instant kill. \[C, ASMTAGS; community reverse engineering\]
- Halo 2: a standing melee did least, some weapons needing six to kill a shielded Spartan; running took about half the shields and jumping nearly all; a patch raised most weapons. Halo 3: two melees kill a shielded player, and an update made two unshielded players who melee each other both die. ODST’s melee was much weaker except from behind. \[C, HPMELEE\]
- Reach: holding melee behind a target plays a paired kill in third person, chosen by where it lands and by height (both grounded, attacker airborne, both airborne, attacker above), from over 40 animations. A tap is a first-person beatdown. With too little room, another animation is picked or the kill is cut short. \[C, HPASSN\]
- Reach: the attacker can be hurt mid-assassination, and killing them first saves the victim. An assassination cancels fall damage; a beatdown does not. Brutes can be assassinated only if they never noticed that player, and Hunters, Drones and Engineers not at all. \[C, HPASSN\]
- Reach: two melees that connect bounce both players with no damage. At launch, damage beyond a target’s remaining shield was discarded for every non-ordnance weapon, melee included; the Title Update restored bleed-through and removed blocking a sword by timing a melee. \[C, HPMELEE, HPRTU; O, HB0811\]

**Grenades in play.**

- Halo CE: the player’s throw starts from an offset point set in the globals. \[C, C20GLOB\]
- Halo CE: AI throw by toss, lob or bounce, prompted by a visible target or by seeking cover, then a chance decides. A rank sets a minimum count of enemies near the landing point, the radius for counting them, a range, a check interval, and no throw with friends near the target. \[C, C20AV\]
- Halo CE: after one member of an encounter throws, the rest wait out a timeout, so a whole squad never throws at once. \[C, C20AV\]
- Halo CE: projectile flags set the fuse to its maximum or a random value when it sticks, and set a minimum fuse when it does not. \[C, C20PROJ\]
- Halo CE: the plasma grenade sticks to units only and bounces off the level; Grunts stuck with one run to their friends. \[C, HPCEPG; player observation\]
- Halo 2: the plasma grenade’s fuse ends 1.5 s after it comes to rest in campaign. \[C, HPH2PG, C20H2\]
- Halo 3: a projectile flag sets off AI reactions such as berserk when it sticks. AI cannot move while throwing. \[C, C20H3PROJ, C20H3STYLE, C20H3AI\]
- Halo CE: a throw needs a grenade of the current type, a free animation and a weapon that allows it. It settles a reload, cancels a melee, ends zoom and plays the throw animation. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo CE: the multiplayer Spartan’s throw animation is 38 frames with key frame 8 for every weapon. The unit is busy for the whole animation, so its length is the throw cooldown. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo CE: the grenade leaves the count and appears in the left hand on frame 2. It is released at the key frame 0.05 world units left of the camera, at the unit’s grenade speed along the aim, without the thrower’s velocity. There is no cooking, and a throw cut short by a damage animation or death releases at reduced power. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Halo 2 and 3 AI have a per-character delay between throws, besides the encounter-wide timer. \[C, ASMCHAR; community reverse engineering\]
- Reach: the player’s grenade start point follows camera pitch, and bipeds set a minimum and maximum throw elevation and a preferred grenade marker. \[C, ASMTAGS; community reverse engineering\]

**Weapons in hand.**

- Halo CE: two held weapons is a soft limit. Items that do not count toward it, such as the flag and ball, are picked up by walking over them. A “must be readied” flag forces a weapon into the hands. \[C, C20WEAP\]
- Halo CE: dead actors drop their weapon with a random fill fraction and reserve. Plasma weapons drop at full charge when a forced-drop region is destroyed. \[C, C20AV\]
- Halo CE: plasma weapons have no ammo pickups; the player swaps for a fuller one. \[C, HPCEPP\]
- Halo 3: AI never spend ammo, but can overheat and drain a battery, and c20 adds that they therefore never reload; Halopedia instead says NPCs have unlimited ammunition but must reload. \[C, C20H3AI, HPNPC\] Halo CE AI do reload, but their reserve and battery are never drawn down (see AI weapons, ammunition and equipment). \[C, CHIMCE; community reverse engineering, unreviewed\]

**Plasma weapons.**

- Halo CE: heat stops firing at an overheat threshold and allows it again below a recovery threshold; above a detonation threshold a shot can destroy the weapon. Age, the battery, slows recovery and rate of fire and causes misfires. \[C, C20WEAP, C20H3WEAP\]
- Halo CE: HUD meters bind to total or loaded ammo, heat, age, a second magazine, or distance or elevation to the target, and the crosshair has 19 types, among them charge, zoom, heat and an empty battery (see HUD in more detail). \[C, C20HUD\]
- Halo CE plasma pistol: a normal shot costs 0.2% battery and adds 16% heat; a charged shot takes 0.6 s, costs 11% battery, adds full heat, tracks at 29°/s and drains shields. Heat falls 65% per second, and each normal hit stuns for 0.15 s. \[C, HPCEPP\]
- Halo CE: a rank flag makes Jackals hold the trigger for a charged shot, and players report Elites dodge it beyond short range. \[C, C20AV, BCPP; player observation\]
- Halo 2 and 3: the plasma pistol vents after a charged shot and cannot fire meanwhile. In Halo 3 the charged shot tracks only shielded targets. \[C, H2MAN, C20H3WEAP\]

**Charging, heat and the battery in more detail (Halo CE).** From community specs; ticks are 30 Hz.

- The plasma pistol has two triggers, and only the first is on the fire button. A press starts an 18-tick charge; releasing before it completes fires a normal bolt on the release, so the fastest tapping fires every 2 ticks. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Holding through the 18 ticks charges the weapon, and releasing fires the second trigger’s charged bolt with heat 1.0. It overheats on the next tick and can fire again 35 ticks after the release. \[C, CHIMCE; community reverse engineering, unreviewed\]
- The charge can be held for ever: the overcharge action after the 45 s charged time is none, and a charged weapon does not cool. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Each tick with heat above 0, a weapon at or above its overheat threshold becomes overheated; unless charged it then loses the per-second heat loss ÷ 30, reduced by age where it has an age heat penalty; below the recovery threshold the overheat ends. No shot starts while overheated. \[C, CHIMCE; community reverse engineering, unreviewed\]
- A player’s heat is clamped to 1, an AI’s to its overheat threshold, so heat detonation can never happen in multiplayer. \[C, CHIMCE; community reverse engineering, unreviewed\]
- The plasma rifle adds 0.08 heat a shot, loses 0.3 a second and recovers at 0.25, so 76 to 77 ticks pass from full heat to firing again. The flamethrower adds 0.04125 a round, loses 0.475 a second and recovers below 0.9. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Age, the battery, runs from 0 full to 1 empty. A shot adds 0.005 on the plasma rifle (200 shots), 0.002 for a plasma pistol bolt and 0.11 for a charged one. \[C, CHIMCE; community reverse engineering, unreviewed\]
- On the plasma rifle only, age stretches the time between shots by (1 + 0.2 × age) and cuts cooling by (1 − 0.2 × age), so it never reaches its listed 10 rounds a second and fires every 4 ticks, 7.5 a second. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Above age 0.9 misfires become possible, reaching a 0.5 chance at age 1, doubled while spewing. A misfire spends heat and battery but makes no projectile. \[C, CHIMCE; community reverse engineering, unreviewed\]

**Charging, heat and lock-on from Halo 2 to Reach.**

- Halo 2 adds a separate heat loss rate while overheated, so a weapon can vent faster or slower than it cools while merely warm. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 trigger behaviours are spew, latch, latch-autofire, charge, latch-zoom and latch-rocketlauncher, each naming a primary and a secondary barrel with an autofire time. Halo 3 adds spew-charge and sword-charge, and Reach latch-tether. \[C, ASMTAGS; community reverse engineering\]
- c20 on Halo 3: latch-autofire fires once on a quick tap and otherwise charges the second barrel, and latch-rocketlauncher locks onto human-tracked targets while the trigger is held on them. \[C, C20H3WEAP\]
- Halo 3 triggers add a continuous damage response while charging or charged, scaled by the charge, a discharge effect, and a charged drain rate, the battery spent each second while held charged, which ends Halo CE’s free endless hold. \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]
- Halo 3 triggers add lock-on hold, acquire and grace times, grace keeping progress after the target leaves the red reticle, and a “cancelled trigger throw” whose help says 96 had been a constant in code for the plasma pistol. \[C, ASMTAGS; community reverse engineering\]
- Reach moves lock-on into a target-tracking block, on bipeds as well as weapons, with target types, acquire, grace and decay times and sounds. Reach heat adds a venting time and exit heat, a HUD warning threshold, a “never overheats” flag and function-driven heat loss. Charging can fire from a partial charge and fire extra shots at listed charge fractions. \[C, ASMTAGS; community reverse engineering\]

**Dual wielding (Halo 2 and 3).**

- Halo 2: each trigger fires one weapon, and the grenade button doubles as the left trigger. Weapons have a dual-wield damage scale. \[C, H2MAN, C20H2\]
- Halo 2 and 3: a melee drops the left weapon, and throwing a grenade means dropping it first. Halo 2 reloads both together; Halo 3 one at a time. \[C, HPDUAL\]
- Halo 3: flags allow dual wielding, or only dual wielding. \[C, C20H3WEAP\]

**Headshots and body regions.**

- Halo CE: the headshot area is the model region named `head`, and a collision material has a head flag. The `head` marker is also where AI look from. \[C, C20MARK, C20COLL\]
- Halo CE: each collision material sets a shield bleed-through fraction and separate shield and body damage multipliers. A multiplayer headshot flag doubles damage on top of them. \[C, C20COLL, C20DMG\]
- Halo 3: the region must be flagged for headshots and be unshielded. The headshot flag also makes tracking projectiles aim for the head. \[C, C20H3DMG\]

**Shields and headshots in more detail (Halo CE).** From community specs; ticks are 30 Hz.

- The shield’s recharge delay is the collision model’s shield stun time, 6.0 s (180 ticks) on the Spartan. Halopedia’s Master Chief page gives the same 6 s from the kit’s cyborg biped, and a player timed about 7.2 s on a PAL Xbox, which is 180 ticks at 25 Hz, since the PAL build kept the tool’s 30 Hz conversions; Halopedia’s energy shielding page says 5 s, which the tag and the timing contradict. Recharge is linear and takes 4.0 s from empty (121 ticks), read as a precomputed rate per tick, which Invader’s build step stores as 1 ÷ (30 × recharge time), or 1 when the time is 0. \[C, CHIMHS, HPMC, BCSHIELD, INVCONST, INVMCGC, HPSHIELD; community reverse engineering, unreviewed for CHIMHS\]
- The delay restarts on every hit that reaches the shield step with at least the minimum stun damage, 0 on the Spartan, including hits the shield fully absorbs and hits on an empty shield. Damage that skips shields never resets it, and a hit during recharge stops it where it is. \[C, CHIMHS; community reverse engineering, unreviewed\]
- A headshot needs body damage left after the shield: a head hit the shield fully absorbs does nothing special, while any leftover kills. \[C, CHIMHS; community reverse engineering, unreviewed\]
- “Can cause headshots” (pistol, sniper rifle) kills outright, in the campaign only against targets that are not players. “Can cause multiplayer headshots” (plasma rifle) doubles body damage, in multiplayer only. \[C, CHIMHS; community reverse engineering, unreviewed\]
- The pistol’s three-shot kill rests on 32-bit rounding: 25 ÷ 75 leaves a positive excess on the third shot. \[C, CHIMHS; community reverse engineering, unreviewed\]
- The sniper bullet’s 0.5 pass-through penalty cuts the share a vehicle passes to its riders to 0.09, and AI riders take that share bypassing their shields. The charged plasma bolt deals 70 points with EMP, which empties any shield. \[C, CHIMHS; community reverse engineering, unreviewed\]

**How a hit becomes damage in Halo 2.**

- The order is: a random amount between the two bounds, less for distance or flight, the falloff of the cone, the factor for shots by AI, then player or difficulty factors, then the damage table. \[C, H2DEC; community reverse engineering\]
- In the table each damage definition has one or two groups and each material one or two armours. Every matching pair multiplies, and a missing pair counts as 1. \[C, H2DEC; community reverse engineering\]
- The shield takes damage first. What is left over is turned back into plain damage before the body’s own factor applies, so the shield’s factor is not counted twice as in Halo CE. \[C, H2DEC; community reverse engineering\]
- A direct hit on a rider visits the vehicles carrying them first, from the outside in. A hit on a vehicle also hurts its riders by seat and distance, without weakening the hit on the vehicle. Blasts and melee treat each object by itself. \[C, H2DEC; community reverse engineering\]
- The shield’s wait starts over when a hit takes more than a threshold, reaches the body through an empty shield, or is a draining blast close by. Waits do not add up. \[C, H2DEC; community reverse engineering\]
- A headshot needs a lethal region and a damage flag, and never applies to campaign players. A shot that breaks the shield with something left over can still count. \[C, H2DEC; community reverse engineering\]
- A vehicle with riders is not destroyed until the last one dies. A blast tests up to 64 objects, and cover saves a unit only if it blocks all four rays. \[C, H2DEC; community reverse engineering\]
- Falls do no partial damage in Halo 2: past a limit they kill, and only in the campaign. \[C, H2DEC; community reverse engineering\]

**Shields and headshots from Halo 2 to Reach.**

- From Halo 2, a model’s body has its own minimum stun damage, stun time, recharge time and a recharge fraction, the level health may regrow to; shields keep their own stun and recharge fields. Damage sections can be “headshotable” or ignore shields. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 adds a section flag that takes full damage once the shield is depleted, and model flags making shield depletion permanent or playing the recharge only from empty. Reach adds a shield overcharge fraction and time. \[C, ASMTAGS; community reverse engineering\]
- Reach damage effects add “ignores headshot obstructions”, whose help names arms, held weapons and attachments as what normally blocks a headshot, and “does not spill over”. \[C, ASMTAGS; community reverse engineering\]
- Halopedia’s recharge figures: Halo CE a 5 s delay and about 4 s to refill, Halo 2 4.25 s and 1.75 s, Halo 3 5 s and 2 s. \[C, HPSHIELD\] Its own Master Chief page gives Halo CE 6 s, as the tags do (see Shields and headshots in more detail). \[C, HPMC\]

**Homing shots and leaving a seat in Halo 2.**

- A homing shot follows the object, and the marker on it, that the weapon was aimed at. Locking on takes half a second at full aim-assist strength. A target can be marked trackable always or only while its shield is up. \[C, H2DEC; community reverse engineering\]
- The shot leads its target by at most 2 s and 2 units. It also wanders around the aim point, by up to 0.8 units from 10 units away down to nothing at 2, so shots fired together spread out. A flag makes it spiral instead. \[C, H2DEC; community reverse engineering\]
- Someone leaving a seat is moved to the nearest clear spot, searched first around themself out to twice their radius, then around the vehicle out to its own radius. The vehicle is ignored on the first try and counted on the next. \[C, H2DEC; community reverse engineering\]

**Zoom.**

- Halo CE: a weapon has a number of zoom levels and a magnification range from first to last. A script unzooms all players. \[C, C20WEAP, C20HSDOC\]
- The sniper rifle zooms 2× then 10× in Halo CE on Xbox (8× on PC), 5× then 10× in Halo 2, and 4× then 9× in Halo 3. \[C, HPSNIPE\]
- Halo 3: zoom widens aim assist, and a weapon can slow movement when zoomed. \[C, C20H3WEAP\]
- Halo CE: leaving zoom turns night vision off. Each press steps through the zoom levels, and does nothing while the magazine reloads. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo 3 and Reach globals set a zoomed field of view, a zoomed look speed and a transition time, and weapons have a zoom time. Reach barrels add an accuracy penalty for zooming in or out. \[C, ASMTAGS, C20H3WEAP; community reverse engineering\]

**Friendly fire.**

- Halo CE: teams are joined by script allegiances, at most 8 at once, and a query reports one broken by betrayal. \[C, C20HSC, C20HSDOC\]
- Halo CE: actor flags avoid a friend’s line of fire, and collision has a friendly-damage resistance. \[C, C20ACTOR, C20COLL\]
- Halo CE: killing two or three marines turns the rest hostile; they forgive after a wait that grows with kills and difficulty. \[C, BCFORGIVE, BCMARINE; player observation\] One player’s timings, and the effect of Covenant nearby, are under Betrayal and forgiveness.
- Halo 3: a damage flag can prevent betrayals. \[C, C20H3DMG\]

**Knockback and stun.**

- Halo CE: knockback is a damage effect’s acceleration, scaled per object; a scale of 0 ignores pushes. \[C, C20DMG, C20OBJ\] Only moveable types use the scale; Halo 2’s help gives Marine 1.0, Grunt 1.4, Elite 0.9 and Hunter 0.5. See Pushes and loose objects for the formula. \[C, C20OBJ, ASMTAGS; O, H2CRATE; community reverse engineering for ASMTAGS\]
- Halo CE: units set soft and hard flinch thresholds and a stun threshold. The globals set stun penalties to movement, turning and jumping, with a minimum and maximum stun time. \[C, C20UNIT, C20GLOB\] A community spec gives the disc values: 0.8 to movement and to turning, 1.0 to jumping, which is never read, and a maximum stun time of 1.25 s. \[C, CHIMHS; community reverse engineering, unreviewed\]
- Halo CE stun, as a community spec describes it for players in multiplayer: each hit raises stun by its stun value × s, capped at its maximum × s, and adds trunc(stun time × 30) ticks to a counter capped at 1.25 s (37 ticks). At 0 the stun ends at once, with no decay. Only the plasma rifle, pistol and Ghost bolts stun: stun 1, maximum 1, 0.15 s, which truncates to 4 ticks. \[C, CHIMHS; community reverse engineering, unreviewed\]
- Halo 3: a stun, a dodge, a hard flinch or a movement hint resets both an AI’s accuracy bounds and its firing pattern to their starting values. \[C, C20H3AI\]
- From Halo 2, a biped’s stun duration applies when a vehicle hits it, and to some bipeds on EMP damage; 0 means the default. A stunned-movement threshold plays stunned movement animations after enough damage in a short time. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 and 3 globals keep the stun penalties to movement, turning and jumping, where 1 means none of it is possible, and the minimum and maximum stun time. Reach moves these five fields onto each biped. \[C, ASMTAGS; community reverse engineering\]

**Vehicles.** \[C, C20VEH\]

- A vehicle is a kind of unit that characters occupy and drive. Halo CE defines human tank, jeep, boat and plane types and alien scout, fighter and turret types.
- Handling is tuned by maximum forward and reverse speed, acceleration and deceleration, turn limits and rate, and sideways slide values.
- A separate block tunes how AI drives: stopping radius, avoidance distances, and steering and throttle limits.
- Vehicle dynamics come from a separate physics definition, covered in the physics section.

**Vehicles in more detail (Halo CE).**

- A vehicle tag sets maximum forward and reverse speed, acceleration and deceleration, turn limits and rate, slide limits and rates, and wheel circumference. Flags choose which inputs wake its physics, whether it damages what it hits, and whether riders die at terminal velocity. \[C, C20VEH\]
- Vehicle physics comes to rest. A flying vehicle is held between the level’s soft vehicle floor and ceiling only while occupied and awake. \[C, C20VEH, C20BSP\]
- The editing kit describes a turret as a vehicle without the usual movement. \[O, HEKVEH\]
- Vehicles cannot open doors automatically. \[C, C20UNIT\]
- The globals tag holds three vehicle damage effects: against the level, killing a unit, and collision. \[C, C20GLOB\]
- The AI driving block sets a destination radius, avoidance distance, distance kept from pathfinding spheres, steering and throttle limits, an oversteer band and strafing ranges, with flags for flying, hovering and sidestepping. \[C, C20VEH\] This block is Halo CE’s; from Halo 2 the driving numbers live on the character, per vehicle (see AI driving and gunning). \[C, ASMCHAR, ASMTAGS; community reverse engineering\]
- Mass points count as pathfinding spheres that AI on foot avoid. \[C, C20COLL\]
- Actors do not enter newly placed vehicles on their own; scripts open vehicles to them by distance, team, type or group. A vehicle can belong to an encounter, and those who board join it. AI will not go to a flipped vehicle. \[C, C20HSDOC, C20HSC\]
- Actor fields set whether an actor rides with the player, a chance to notice vehicles, and when a vehicle counts as dangerous; an AI rank can prefer passenger seats. \[C, C20ACTOR\]

**Seats (Halo CE).** \[C, C20UNIT\]

- A unit has up to 16 seats. Each has flags (driver, gunner, invisible, locked, third-person camera, allows weapons, and others), a label and marker, an acceleration scale, yaw and pitch rates and limits, camera markers and tracks, HUD interfaces, and an optional built-in gunner that aims and fires by itself.
- Seats have no entry-radius, boarding or ejection fields. Entry radius, cone and facing angles first appear in Halo 2, with boarding seats. \[C, C20UNIT, INVADER, HPBOARD, ASMTAGS\]
- At most 8 built-in gunners run at once. \[C, C20STATE\]
- The animation tag has one seat block per seat label, with aim frames, up to about 30 animations, up to 4 inverse-kinematics points and per-weapon sets. Passengers shifting under acceleration is an overlay. \[C, C20ANIM, C20ANIMDATA\]
- Modders report that where a unit regains control after exiting depends on the end of its exit animation. \[C, HMFORUM; a forum observation\]

**Vehicles in play.** Facts marked unreviewed come from CHIMVEH; confirm them by play before building on them.

- Halo CE: the player is offered a seat within 1 world unit of its marker or of the start of its enter animation, free seats first, then the nearest, with a bias to the driver. The model’s enter markers guide AI only. \[C, CHIMVEH; community reverse engineering, unreviewed\]
- Halo CE: a seat cannot be entered while an enemy rides in the vehicle. The driver controls it from the tick they are seated. \[C, CHIMVEH; community reverse engineering, unreviewed\]
- Halo CE: exiting plays the seat’s exit animation, and the rider leaves where its root ends up, with the vehicle’s velocity. If that spot is blocked, a fixed list of nearby spots is tried. \[C, CHIMVEH; community reverse engineering, unreviewed\]
- Halo CE: scripts can stop players entering a vehicle, and a debug view draws each seat and entry point. \[C, C20HSC\]
- Halo CE: a vehicle has a minimum and maximum flipping angular velocity, and a debug global throws riders out of overturned vehicles. \[C, C20VEH, C20HSC\]
- Halo CE: the flip prompt appears on a driverless vehicle tilted 45° or more. Pressing it spins the vehicle for up to 30 ticks until nearly upright. Riders are thrown out, with no animation, when a vehicle on the ground is on its side or roof. \[C, CHIMVEH; community reverse engineering, unreviewed\]
- Halo 2: an AI flips a Ghost-sized vehicle alone and gets two allies for a Warthog-sized one. Halo 3 makes the prompt a held button. \[O, H2BEH; C, HPFLIP\]
- Halo 3: boarding uses extra seats with their own names and animations, four on the Warthog and two on the Wraith, and vehicles reuse each other’s boarding seats. \[O, H3VANIM\]
- Halo CE: a flagged vehicle kills any biped it touches with the globals’ collision damage, unless it is slow and moving with the biped, or the biped left it within 90 ticks. Vehicles push each other only through their mass-point springs. \[C, C20VEH, CHIMVEH; community reverse engineering, unreviewed\] c20 agrees that mass points handle vehicle against vehicle, level, machines and scenery, and the collision model bipeds, items and projectiles. \[C, C20PHYS, C20PHYSENG\]
- From Halo 2, speed and mass matter for splatter; Halo 3 adds ramming damage between vehicles. \[C, HPVEH; player observation\]
- Halo CE: a vehicle passes a fraction of direct hits, not explosions, to riders who are players and to its driver, scaled by the damage effect’s pass-through penalty. The fraction is 18% on most vehicles and 0 on the campaign Ghost and Banshee; passed damage has no body region. A rider whose own collision is hit takes the full hit. Only the Ghost and Banshee can be destroyed. \[C, C20UNIT, CHIMVEH, HPVEH; community reverse engineering, unreviewed\]
- From Halo 2, health splits into damage sections whose responses switch model regions to damaged states, and Halo 2 makes the Warthog destructible. \[C, HPHOG, ASMTAGS; O, H3DMGSEC; community reverse engineering\]
- Halo CE: each grounded mass point gets a spring force from how deep it sinks, damping, and friction that grows with slide speed. Powered points pull toward a wheel speed. All is integrated once per 30 Hz tick, with no constraint solver. \[C, CHIMVEH; community reverse engineering, unreviewed\] c20 confirms the parts (per-point friction types with parallel and perpendicular scales, powered points, anti-gravity strength, height, damping and normal limits, ground friction and depth), but the force formulas have no second source. \[C, C20PHYS\]
- Halo CE: the Warthog steers all four wheels, with the rears opposite, and its jump button brakes. The Scorpion turns by tread speed, so not while stopped. Three anti-gravity springs hold the Ghost up. The Banshee is turned toward a point 15° above the camera, with thrust along its nose. \[C, CHIMVEH; community reverse engineering, unreviewed\]
- Halo CE: the camera direction is the steering input for every vehicle, and seat turn rates set how fast it turns. Turrets follow the gunner’s aim at a limited rate; the Warthog’s takes about 1 s to turn round. \[C, CHIMVEH; community reverse engineering, unreviewed\]
- Halo 2: the Warthog’s turn rate depends on its speed, and it gains a power slide. The Banshee gains boost and hover and loses flying backwards. \[P, HALF; S, WPHOG; C, HPBANSHEE\]
- AI find directional vehicles such as the Warthog hardest, since they must turn before moving sideways; vehicles that move in any direction are driven much like infantry. \[P, FILMS\]

**Entering, exiting and flipping (Halo CE).** From CHIMVEH and CHIMANIM; community reverse engineering, unreviewed.

- A seat is offered only while the player is nearly still, the vehicle is not spinning and is within 45° of upright, and the player’s animation graph has a block for that seat’s label. Distance is the nearer of the seat marker and the start of the enter animation, so a player standing on the vehicle is offered it too.
- A free seat beats an occupied one, then the nearer wins, but once a driver seat is the best so far a non-driver seat’s distance counts 1.5 times. A seat held by an AI willing to give it up shows an evict prompt. The action button acts on any tick it is held with a prompt shown; with none it reloads.
- The unit attaches to the seat at once, the enter animation blends in over 6 ticks, and control starts that tick. The end of the animation only hides the rider if the seat says so, closes the vehicle (16 ticks on the Scorpion) and ends the entry camera. AI controls reach the vehicle only after their animation. The first occupant of a driver seat drives.
- Enter and exit lengths, in 30 Hz ticks: Warthog driver 50 and 26, gunner 46 and 24; Ghost driver 35 and 24; Scorpion driver 65 and 55.
- Seated riders have no firing, reload, melee or throw animations in any multiplayer seat, and a missing melee or throw animation refuses the action, so no seated rider can melee or throw. Three 3-frame lean overlays follow the vehicle’s acceleration in the seat’s axes.
- Leaving keeps control until the exit animation’s last frame; a seat without one cannot be left with the button. The rider leaves with the animation’s last root motion plus the vehicle’s velocity. If that spot is blocked, 27 offsets around the biped are tried in a fixed order, then 18 around the vehicle, then the rider stays where the animation ended. Leaving grants 90 ticks of immunity to being run over by that vehicle.
- Riders are thrown out with no animation once the vehicle’s up vector drops below 0.2 vertical. Flipping sets (not adds) angular velocity for at most 30 ticks until nearly upright, from one of four approach types chosen by the vehicle’s pitch and the player’s side; it needs no rider. A Warthog on its roof rights in about 28 ticks. A rider killed in a seat stays there as a body.

**Seats and boarding (Halo 2 to Reach).**

- Each seat has an entry radius, a cone angle from the entry marker, a facing angle from the unit, a maximum relative velocity, one or more entry markers, a seat animation, prompt strings, a turnover time for evicting riders from a flipped vehicle, and an AI seat type: passenger, gunner, small cargo, large cargo or driver. From Halo 2, a vehicle’s size, small or large, decides which cargo seats it fits. \[C, ASMTAGS; community reverse engineering\]
- Seat flags added over time include boarding seat, boarding enters seat, invalid for player or non-player, invisible under major damage, not valid without driver, allow AI non-combatants, AI firing disabled by maximum acceleration, boarding needs any passenger, controls open and close, and gunner for players only (Halo 2); melee instant killable, leader preference, blocks headshots, exits to ground, allows exit and detach, forward from attachment, disallow AI shooting, prevents weapon stowing, and three open-and-close timing pairs (Halo 3); disallow exit, takes area damage, invalid for hero and local aiming (Reach). The “locked” flag is in Halo 2 marked unused; Halo 3’s help says an occupied locked seat keeps enemies out. \[C, ASMTAGS; community reverse engineering\]
- Boarding seats point at the seat they take, and name a grenade marker and grenade and melee prompts. Units carry boarding, landing and flurry melee damage, and Halo 3 adds eviction melee damage. Reach seats list extra seats whose riders are ejected along with the boarded one. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 boarding seat counts: Banshee 4, Ghost 4, Scorpion 3, Spectre 3, Warthog 4, Wraith 2. Rider hand markers follow the pattern seat, marker, then an optional biped name, and a vehicle opens when empty and closes around a driver. \[O, H3VANIM\]
- Halo 2: boarding is a held action button. Boarding a Ghost from the front kicks the driver out; from behind, a melee kills them. Tanks need the hatch meleed off before a grenade goes in. \[C, HPBOARD, HPHIJACK\]
- Halo 3: boarding a Warthog, Spectre or Prowler ejects the occupant without taking the seat; a boarded player cannot get out; tank boarding pushes the grenade through the hatch; the Mongoose cannot be boarded; the boarder is briefly stunned. Reach boards into Warthog seats, ejects all occupants when another enemy holds a seat, and lets Elites board. \[C, HPBOARD, HPHIJACK\]
- Script verbs from Halo 2 make a unit board a named seat, test whether a vehicle is overturned, and flip it. The minimum flipping angle lives in the globals. \[C, C20HSC2, C20HSC3, ASMTAGS\]

**Seats in more detail (Halo 2 to Reach).**

- From Halo 2, a vehicle scales the downward push a biped gives its seat on getting in and out, so it dips as riders board. \[C, ASMTAGS; community reverse engineering\]
- Each seat has a ping scale and an AI scariness value. \[C, ASMTAGS; community reverse engineering\]
- Reach seats each have an open time and a close time, and export open, opening and closing values to object functions. Units also have a whole-unit opening and closing time, driven by script. \[C, ASMTAGS; community reverse engineering\]
- A unit can name a spawned turret character, an actor created when the unit is driven; Reach’s AI auto-turret flag uses it to man turrets. \[C, ASMTAGS; community reverse engineering\] Halo 3’s vehicle field list already has the auto-turret flag; whether it is an MCC addition is unchecked. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 to Reach vehicles carry a flip message, and Reach adds a flip window in seconds. Halo 3 and Reach name a rider boost damage. \[C, ASMTAGS; community reverse engineering\]
- Halo 3’s Pelican has a driver, a gunner, a large cargo seat, an entry seat and ten passenger seats, five a side. The Phantom has nine passenger seats in three groups of three, two small cargo seats, a large cargo seat and a creep seat. \[O, H3VANIM\]
- Seat names run vehicle, role, then side and number, so a label substring picks a group. Some vehicles reuse another’s seat names, such as the Chopper using the Ghost’s. \[O, H3VANIM\]

**Boarding in more detail (Halo 2 to Reach).**

- Halo 3 characters have a board time, the longest they spend melee-boarding; an airborne boarding flag exists from Halo 2. Halo 3 and Reach units name boarding and eviction melee responses. \[C, ASMCHAR, ASMTAGS; community reverse engineering\]
- Halo 2: once a tank’s hatch is meleed off, the occupant can jump out. Halo 3 traps them until they are killed or ejected or the hijacker dies, and its ejection melee badly hurts the driver, killing one whose shields are down. \[C, HPHIJACK, HPBOARD\]
- ODST’s boarding distance seems larger than Halo 3’s, and its Wraith explodes when its driver dies or leaves. \[C, HPBOARD, HPHIJACK\]
- Reach: the Mongoose can be boarded, and with two riders the boarding melees both. A Hunter can be boarded once its back armour is off, but only since MCC updates of 2022 and 2023. \[C, HPBOARD, HPHIJACK\]
- Halo 2 lets Flood combat forms board; Halo 3 limits them, and Drones, to melee. Debug switches force enemy boarding, and Reach can allow boarding from vehicle to vehicle. \[C, HPHIJACK, HPBOARD, C20HSDOCX\]

**Seat script verbs (Halo 2 to Reach).** \[C, C20HSDOCX\]

- `unit_enter_vehicle` seats a unit in a named seat; Halo 3’s network note says clients see it without animation. Reach adds an immediate form.
- Halo CE already stops or allows a player entering a vehicle, with the same help text, and Halo 2 keeps it. Reach makes it per seat, with one switch for players entering and one for riders leaving. \[C, C20HSDOC, C20HSDOCX\]
- `vehicle_load_magic` puts units straight into seats matched by label substring, an empty string matching every seat, and `vehicle_unload` empties them. Both return a number whose meaning is undocumented.
- `unit_exit_vehicle` takes a mode: 0 a normal exit into the air, 1 ejection, 2 ejection and death, 3 exit to the ground.
- Scripts test a named seat, or every seat, for a unit or any unit in a list, and get the riders, driver and gunner. Reach adds testing whether a seat is occupied and getting a unit’s vehicle.
- `ai_vehicle_enter` sends actors to a vehicle, optionally to matching seats, without interrupting those already heading to one; an immediate form snaps them in. Other calls send a squad to all its vehicles, take actors out by seat, reserve a vehicle or seat from AI, and spawn one squad into another’s vehicles.
- Halo 3 asks whether a player needs a vehicle and whether any player is in one. Reach teleports all players into a vehicle, reporting whether all fit, and can respawn players into a friendly vehicle. Debug views draw seats and AI reservations.

**Vehicle damage (Halo 2 to Reach).**

- A model’s damage sections each own a share of health. Instant responses fire past thresholds and can switch a region, and a second one, to minor, medium or major damage or destroyed; kill, destroy or detonate the object; eject a seat; destroy child objects at a marker; break physics joints; or slow the engine or steering. Each region state can loop an effect, and a response can wait with its own effect. \[C, ASMTAGS; O, H3DMGTAG; community reverse engineering\]
- Sections can absorb damage without counting against total health, refuse to die with riders aboard, or be restored on resurrection. Damage-info flags pass attached damage to riders and area damage to children. \[C, ASMTAGS; community reverse engineering\]
- A damage-seats block, keyed by seat label, sets direct damage to riders and distance-scaled transfer; Halo 3 adds scales per damage state. Halo 3 wheels can be blown off at a damage state. \[C, ASMTAGS; community reverse engineering\]
- Reach before release: vehicles became much tougher than in the beta, stopped exploding on their own after damage, and pass damage to riders by where the hit lands, a grenade under a Warthog hurting less than one through the windshield. \[P, BWU100604\]
- Halo 2 and 3 damage responses eject one seat by label. Reach responses list seats to eject and transfer damage to seats by label, a Reach model flag makes it die with its riders, and a debug switch makes responses ignore seat ejection. \[C, ASMTAGS, C20HSDOCX; community reverse engineering\]

**Dropships (Halo CE).**

- A dropship is an ordinary vehicle with mass points; so are cinematic-only craft. The human plane type is described as like the Pelican. \[C, C20VEH\]
- The Covenant dropship’s belly turret is the documented example of a built-in gunner. Invisible bipeds were used to pilot dropships. \[C, C20UNIT, C20BIPED\]
- Dropships fly by replaying recorded animations of a player’s controls; in Halo 2 they are flown by AI. \[C, C20H2DROP\]
- Players report the CE Spirit and its turret cannot be destroyed, and that troops are covered by its bay doors until they open. \[C, HSPIRIT\]
- Scripts put units straight into seats whose labels contain a given text, with no animation, and make riders in matching seats get out. CE drops use one seat label per passenger, so scripts can unload them one by one with pauses. \[C, C20HSC\]
- Scripts attach one object to another at markers and detach it; a Pelican carrying a Warthog is the standard use. \[C, C20HSC, C20MARK\]
- Scripts can switch a vehicle from real physics to a simple hover. \[C, C20HSC\]
- In Halo 2, a pilot squad flies a Pelican through scripted points, lands, unloads, flies out and is erased. A Phantom unloads three seat groups in turn. A gravity-lift effect lets troops land safely. \[C, C20H2DROP\]
- Halo 2 and 3 add placing a squad straight into vehicles, reserving vehicles and seats from AI, a vehicle speed scale for scripted flight, and exit modes: normal, ejection, ejection with death, and to the ground. \[C, C20HSC2, C20HSC3\]

**Difficulty (Halo CE).**

- Halo CE and Halo 2: each squad has one count for Easy and Normal and one for Legendary; Heroic uses their average. Halo 3 replaces the second count with difficulty flags on fire teams and starting locations. \[C, C20SCNRF, ASMTAGS\]
- A rank can name an upgraded rank. A squad setting and per-difficulty globals decide how many spawn upgraded. \[C, C20SCNRF, C20AV\]
- The globals also scale AI rate of fire, error, bursts, target tracking and leading, charged-shot chance, melee delays, grenade chance and an infection-form value per difficulty. \[C, C20GLOB\] In Halo CE that value scales a random speed boost on flagged bipeds. \[C, CHIMOBJ; community reverse engineering, unreviewed\] Microsoft’s Halo 3 page calls it the toughness of infection forms, not a count. \[O, H3DIFF\]
- The ordinary script query reports Easy as Normal; a second query gives the true setting. \[C, C20HSDOC\]

**Difficulty values (Halo CE).**

- The globals table has four columns, easy, normal, hard and impossible, which players see as Easy, Normal, Heroic and Legendary. \[C, C20GLOB, ASMTAGS\]
- Its rows: enemy damage, vitality, shield and recharge; the same four for friends; infection forms; rate of fire, projectile error, burst error, new-target delay, burst separation, tracking, leading, overcharge chance, special-fire delay, guidance against the player, and melee delay base and scale; grenade chance and timer scales; and upgrades for the normal, few and many squad mixes. \[C, C20GLOB\]
- Microsoft’s meanings: projectile error is a fraction of the character’s base error; burst error shortens the gap between shots in a burst; tracking and leading are added fractions; special fire covers overcharged shots and Banshee bombs; the melee base is added to every melee, berserk ones included, and the scale multiplies only non-berserk delays; a lower grenade timer lets an encounter throw more often. \[O, H3DIFF; C, ASMTAGS\]
- Shipped values: the damage, vitality, shield and recharge rows are 1.0 on Normal. Enemies get 0.3, 0.6, 0.6 and 0.5 on Easy; 1.4, 1.2, 1.2 and 1.5 on Heroic; and 1.8, 1.4, 1.4 and 2.0 on Legendary. Friends get 0.4, 0.8, 0.8 and 0.5 on Easy and the enemy values above it. \[C, CHIMCE; community reverse engineering, unreviewed\] A player’s timings of a full recharge on PAL, about 9.3, 4.6, 3.1 and 2.3 s from Easy to Legendary, are 2, 1, ⅔ and ½ times Normal, which confirms the recharge values (the same for enemies and friends) and shows they apply to the player’s shields. \[C, BCSHIELD\]
- Multiplayer reads the Normal column, so every damage and vitality scale is 1.0 there. \[C, CHIMHS; community reverse engineering, unreviewed\]
- The infection-form speed boost multiplies root motion by 1 + d × (k mod 137) × 0.0073, where d is the difficulty value and k the object’s index. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- A squad’s upgrade setting is normal, few, many, none or all; with the difficulty’s upgrade row it sets how many actors spawn as their upgraded rank. Squads also have respawn minimum, maximum and total counts and a respawn delay range, beside the encounter’s respawn flag and delay range; Halo 2 squads keep only the flag. \[C, C20SCNRF, C20AV, ASMTAGS\]
- Placed objects have on-easy, on-normal and on-hard flags that do nothing, so objects that vary by difficulty must be created by script. Bipeds placed directly are not scaled by difficulty; only actors spawned from encounters are. \[C, C20SCNRF\]
- When a rank sets a body or shield maximum above zero, both replace the collision model’s maxima, and the difficulty rows then scale them. Shield delay and recharge rate always come from the collision model. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- Health and shields are stored as fractions; points are the fraction times the maximum times the difficulty value. \[C, CHIMHS; community reverse engineering, unreviewed\]

**Difficulty from Halo 2 to Reach.**

- Difficulty values sit in the globals (game-wide scales), the character tag (per-character values, from Halo 2) and the scenario (squad counts, upgrade mixes, placement flags). Halo 3 adds a scale on the projectile. \[O, H3DIFF\]
- Microsoft says some globals difficulty fields were never connected in code, and that many ranged-fire rows are flat across difficulties because that tuning moved to the character tag. \[O, H3DIFF\]
- Scripts read the difficulty but cannot change it for the running level. Halo CE’s `game_difficulty_set` affects the next map loaded; from Halo 2 the setter is a debug launch command, as are the skull settings from Halo 3. Both the plain and the “real” difficulty queries exist in every game. \[C, C20HSDOC, C20HSDOCX\]
- Halo 2 adds a vehicle row, the chance to ram a player’s vehicle. \[C, ASMTAGS; O, H3DIFF\]
- The Halo 3 and Reach field lists add grenade detonation-timer, arming-timer and velocity scales, a flying vehicle’s chance to trick-dodge, and a boarding chance; Reach adds a cover group for hiding and bunkering. Halopedia credits some of these to later games. \[C, ASMTAGS, HPDIFF; community reverse engineering\]
- Reach adds co-op multipliers for 2, 4 and 6 or more players, on enemy shield recharge, grenade dives, armour lock, evasion, bursts, shot damage and projectile speed. \[C, ASMTAGS, HPDIFF; community reverse engineering\]
- A character has normal and legendary body and shield vitality, and upgrade chances for each squad mix and difficulty, so Halo CE’s globals rows became per-character values. \[C, ASMCHAR, ASMCHARR; O, H3DIFF\]
- AI accuracy runs from 0 to 1 and interpolates every field between a weapon’s two firing-pattern entries: rate of fire, tracking, leading, burst geometry, duration and separation, a damage modifier, projectile error, sweep rate and a maximum miss angle. \[C, ASMCHAR\]
- Over a series of bursts, accuracy moves from a starting to an ending bound over a set time, with bounds for Normal, Heroic and Legendary but none for Easy. Microsoft calls this blend the most important accuracy setting. \[C, ASMCHAR; O, H3DIFF\]
- Halo 3 characters cap per difficulty how many nearby allies may be kamikaze or berserk at once, and how few should be berserk. Equipment use has a skip fraction for Easy and Normal and one for Legendary; Heroic takes their average. \[C, ASMCHAR, ASMCHARR\]
- Reach characters set normal and legendary distances for noticing a camouflaged enemy, and normal and legendary camouflage amount, vision distance and awareness for partial and full invisibility. \[C, ASMCHARR; community reverse engineering\]
- Halo 2 squads have a Normal and an Insane count, with Hard midway, and keep the five upgrade settings. Halo 2 and Reach placements have not-on-easy, normal and hard flags whose effect is undocumented. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 fire teams and starting locations each have difficulty flags, so harder settings add enemies through extra flagged teams and locations (inferred). Reach squad cells carry difficulty flags, and weighted character, weapon and equipment lists whose entries each have difficulty flags. \[C, ASMTAGS; community reverse engineering\]
- A Halo 3 objective task can inhibit behaviour groups by difficulty: cover, retreat, vehicles, grenades, berserk, equipment and three Flood groups. \[O, H3DIFF; C, ASMTAGS\]
- Halo 3 projectiles scale the starting speed of AI shots on Normal and Legendary, where 0 means 1. Reach adds a Heroic scale, and normal and legendary scales on an AI shot’s homing. \[O, H3DIFF; C, ASMTAGS\]

**Skulls.**

- From Halo 3, campaign scoring holds one multiplier per difficulty and one per skull. Halo 3 splits skulls into a primary and a secondary list; Reach uses one list, with three more for Firefight. \[C, ASMTAGS; community reverse engineering\]
- Score multipliers are 0.25, 1, 2 and 4 by difficulty in Halo 3 and ODST, with skulls from 1.5 to 3, multiplied together. Reach uses 0.75, 1, 1.25 and 1.5, with skulls of 1.1 or 1.2, added. \[C, HPSCORE\]
- Halo 2 skulls are found only on Legendary, apart from two. Picking one up turns it on at once until the console restarts. Scripts turn skulls on and test them by number with `ice_cream_flavor_stock` and `ice_cream_flavor_available`; ODST and Reach have plainly named skull functions. \[C, HPH2SKULL, C20HSDOCX\]
- Halo 2’s Thunderstorm promotes most units to their highest rank, but units spawned before the pickup keep theirs, so rank is decided at spawn. Other Halo 2 skulls raise enemy health and shields by rank, fire rate, hearing, accuracy and grenade throws, stop flinching, or halve dropped ammo. \[C, HPH2SKULL\]
- Halo 3 and ODST: Mythic doubles Covenant health and shields; Tough Luck raises dodging, berserking and kamikaze chances; Catch raises grenade throws, scripted ones included; Tilt doubles weaknesses and resistances; Black Eye recharges shields only through melee. \[C, HPH3SKULL\] Halopedia’s damage-table pages show Tilt as a whole second table rather than a uniform doubling: bullets against thin shields fall from 1 to 0.25, while slow plasma stays at 1.5 (see Damage types from Halo 2 to Reach). \[C, HPDMGTYPE\]
- Reach: Mythic doubles NPC health; Catch doubles grenade rate and speed; Famine halves ammo except in crates and the Spartan Laser; Cowbell triples the push from explosions and melee. \[C, HPRSKULL\]
- Skulls act on the same quantities difficulty scales: vitality, rank, grenade rates and the chances to dodge, berserk and go kamikaze. A skull adds a multiplier or forces a choice; it is not a separate system (inferred). \[C, HPH2SKULL, HPH3SKULL, HPRSKULL\]

**How Bungie tuned difficulty.**

- Butcher: Halo CE was balanced at what became Heroic before difficulty levels existed. Normal was then made as easy as possible while still a challenge, Easy was added for beginners, and Legendary as a challenge for the team. \[C, HPDIFF, quoting the Sybex strategy guide\]
- 343’s Stephen Dyck said earlier Halo games were developed on Heroic, then scaled down to Normal and Easy and up to Legendary. \[S, VGC21\]
- Halo 3’s Legendary was not a flat health increase: each mission got its own changes, such as turrets closing easy exits and a stealth Brute behind cover that is safe on lower settings. The series formula was more enemies, tougher and more accurate enemies, and faster projectiles. Difficulty was tuned late, with more time in Halo 3 than in Halo 2. \[P, GDMAGH3\]
- On Normal a player can recover from a mistake; on Legendary a bad position usually means death. Areas where playtesters died most were sometimes rated the most fun, the Halo 3 Scarab fight among them. \[P, GDMAGH3\]
- Griesemer named the plasma rifle bolt’s speed as the main Legendary balancing tool, because it was the weapon most often fired at the player. \[P, GDC11PR\] Halo CE bolts were meant to be dodged by a quick player; Legendary’s damage made dodging unrewarding, and Halo 2 answered with a faster, weaker bolt. \[S, HPCEPR\]
- Players report Halo CE Legendary roughly doubles Elites and Grunts, makes about a third of Elites Majors, halves grenade fuses and changes some scripted content. Halo 3 Legendary promotes nearly every enemy one rank, doubles or triples the Flood, removes Brute deployable cover and makes enemy vehicles harder to board. \[C, HPLEG; player observation\]

**Equipment and powerups (Halo CE).**

- Equipment is the item type for powerups, health packs, grenades on the ground and ammunition. It sets a powerup (double speed, overshield, active camouflage, full-spectrum vision, health or grenade), a grenade type, a duration and a pickup sound. \[C, C20EQUIP\]
- Items bounce off the level and other objects as points, cannot be controlled and cannot die. Flags keep them upright, let explosions destroy them, or turn off gravity. \[C, C20ITEM\] Community specs add that loose items do not collide with weapons or equipment, so they pass through each other, and come to rest only on the level, scenery or devices; “destroyed by explosions” means set off after a delay, outside multiplayer only (see Pushes and loose objects). \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- An item collection is a weighted list of items with a default respawn time. \[C, C20SCNRF\]
- A starting profile can give up to three layers of overshield. A script can give a player a profile or reset them to it. \[C, C20SCNRF, C20HSDOC\]
- Players report the CE overshield triples shields without decaying, and makes the player nearly invulnerable while it charges. Active camouflage lasts 45 seconds, and players report that firing or taking damage reveals the wearer. \[C, HPOS, HPCAMO\] Community specs say only partly: a shot never takes camouflage below 0.05, and a hit takes off an amount set on the damage effect, a full reveal only for the sniper rifle (see Active camouflage). \[C, CHIMHS; community reverse engineering, unreviewed\]
- An AI rank can be permanently camouflaged. \[C, C20AV\]

**Active camouflage (Halo CE to Reach).**

- Halo CE: a unit’s camouflage is a value from 0 to 1 that fades in or out by 1/120 a tick, so a full fade takes 121 updates, about 4 s at 30 Hz. The powerup lasts 1,350 ticks (45 s), and a second one is refused while camouflaged. \[C, CHIMHS; community reverse engineering, unreviewed\]
- Halo CE: each shot takes off the weapon’s “active camo ding”, 0.1 when that is 0, never below 0.05, then the value regrows at the weapon’s rate. Each hit takes off the damage effect’s camouflage damage: pistol 0.45, assault rifle 0.25, sniper rifle 1.0. \[C, CHIMHS; community reverse engineering, unreviewed\]
- Halopedia: in Halo CE a lit flashlight cancels camouflage’s effect on enemies. \[C, HPFLASH\]
- Halo 2: the Arbiter’s camouflage lasts 7 s on Easy and Normal, 6 s on Heroic and 4 s on Legendary, recharges in 10 s and replaces his flashlight; any attack ends it. \[C, HPCAMO\]
- Reach globals scale camouflage by speed, with biped and vehicle reference speeds, charge camouflage for throwing and meleeing, and keep a minimum “dinged” value. Levels map the value to distortion and third-person transparency and to when a name shows; trait levels are bad, poor, good and invisible. \[C, ASMTAGS; community reverse engineering\]

**Player control and cheats (Halo CE).**

- The globals hold aim-assist friction and adhesion, look acceleration, default turn rates, auto-levelling, the minimum time between weapon swaps, and the minimum angle for flipping a vehicle. \[C, C20GLOB\]
- Script globals set game speed and pause, and cheats include no death, endless ammunition, no fall damage and taking over a character by walking into it. \[C, C20HSC\]

**Where values live (Halo CE).**

- The globals tag holds the player’s default body and movement: walking speed, forward, backward and sideways run speeds with a run acceleration, the same for sneaking, airborne acceleration, and stun penalties. \[C, C20GLOB, INVADER\]
- The globals tag lists exactly two grenade types. Each has a maximum carried count, a multiplayer spawn count, and references to a throwing effect, a HUD, a pickup equipment and the projectile. \[C, C20GLOB, INVADER\]
- Player starting grenades, health, shields and weapons are set per level in the scenario’s starting profiles. An AI’s grenades are a range on its rank. \[C, C20, C20AV\]
- A player’s grenade throw speed comes from the unit and an AI’s from its rank; the grenade projectile’s own initial speed is ignored. \[C, C20UNIT\]
- Maximum health, maximum shields and shield recharge time are on the collision model, and an AI rank can override health and shields. \[C, C20COLL, C20AV\]
- The globals tag sets falling damage by fall distance, and scales enemy and friendly damage, health, shields and recharge for each of four difficulties. \[C, C20GLOB\]
- Player melee damage is set on the held weapon; the unit has its own, and a weapon flag makes AI use the weapon’s. \[C, INVADER, C20WEAP\] Halo CE’s Spartan melee is 1,000 points, used only with no weapon, and Reach adds an off-hand melee override. \[C, CHIMPROJ, ASMTAGS; community reverse engineering, CHIMPROJ unreviewed\]

**Game modes.** \[C, C20MODES\]

- Halo CE has five base rule sets in code: king of the hill, oddball, race, slayer and capture the flag. Every game type players see is a set of options on one of them.
- Choosing a variant switches a level into multiplayer rules.
- Objective positions such as flags and hill boundaries are markers placed in the level.
- Capture the flag disables spawn points nearer the enemy flag when a match starts.

**Checkpoints.** From player experiments on Halo CE, not developer documentation. \[C, CHECKPT\]

- A checkpoint is requested when the player enters a trigger volume or clears a group of enemies. The game then grants it once conditions are safe, usually within a few seconds.
- It is held back while the player is under threat from an enemy, while any explosive is in flight or waiting to detonate, during sustained weapon fire, and while the player is airborne from a jump.
- There are three kinds. Some are granted however much danger the player is in, such as the start of levels 4 and 5. Some wait a few seconds and are then cancelled. Those for clearing a group of enemies wait as long as the danger lasts.
- Ordnance in flight blocks a checkpoint whoever fired it, if the player is near enough. Sustained fire blocks one only while the player’s own projectiles are still in the air. Jumping again by the third footstep after landing keeps it blocked.
- An enemy counts as a threat when it has the player in its sights and in range, or a little out of range. The test differs on some levels: jumping does not block checkpoints on level 7.
- Some trigger volumes repeat: one in a level 5 tunnel, spanning the second to the fourth hump, granted a checkpoint about every 73 seconds while the player stayed inside. That was measured on a PAL Xbox; NTSC and PC may differ.
- A plasma grenade stuck to a frozen character delays checkpoints at any distance, even across loading points.
- Weapons seen to delay one include the needler, pistol, assault rifle, Banshee cannons, Warthog chain gun and Scorpion machine gun; the shotgun is unreliable. Firing into a nearby surface can end a delay, because nothing stays in the air.
- On level 7, enemy threat and weapon fire still delay checkpoints. An armless combat form can keep one delayed, and infection forms count only within several metres.
- A checkpoint that waits briefly survives about four jumps before it is cancelled. Levels 2 and 4 have repeatable ones of this kind at area entrances.
- The author guesses the start-of-level checkpoints on levels 4 and 5 ignore danger because a death during the wait would leave nothing to revert to.
- Scripts can also save and restore the full game state directly. \[C, C20STATE\]

**Saving and reverting from scripts (Halo CE).**

- `game_save` checks whether saving is safe, then saves; it gives up after 8 seconds. `game_save_no_timeout` waits with no limit, `game_save_cancel` drops a pending save, and `game_save_totally_unsafe` saves whatever the situation. The help text keeps the same 8 seconds through Reach; only Halo 3’s documentation gives about 10. Designers cancel saves to avoid saving a situation already lost. \[C, C20HSC, C20HSDOC, C20HSDOCX; O, HS3\]
- Script queries report whether a save is pending, whether it is safe to save, and whether all is quiet: no enemies near and nothing in the air. \[C, C20HSC\]
- `game_lost` sends the player back to their previous saved game, for example when an essential ally dies; from Halo 2 it only marks the game as lost or not. `game_revert` exists for testing. `game_won` ends the level. \[C, C20HSC, C20HSDOC, C20HSDOCX\]
- Debug commands write and read the whole game state to a file, including one that loads it at startup. Halo 2 adds uploading these to a debug server, on demand or at intervals. \[C, C20HSC; O, H2HS\]
- A checkpoint holds the game state, including script threads and script globals. \[C, C20BLAM, C20HSG\]
- On PC the campaign save is one 4.5 MiB file per profile; the profile file ends in a checksum and falls back to defaults when it fails. \[C, C20FILES\]
- Halo 2 and Halo 3 used a save followed by a revert to skip cinematics, with a dedicated skip save. Halo 3 cinematics also carry their own skip script and a stored early-exit state. \[C, C20HSC3, C20HSDOCX, ASMTAGS\]

**Death and co-op.**

- When every player is dead, play restarts at the last checkpoint. In co-op a dead player respawns once one of the surviving players is out of combat and somewhere safe. \[C, COOP\]
- A respawning Halo CE co-op player always gets an assault rifle and a plasma pistol. In Halo 2 each level names its own pair of respawn weapons. \[C, COOP\]
- In Halo 2 co-op on Legendary, one player’s death sends both back. \[C, COOP\] Players say this held on the original Xbox too, before any Iron skull, and stopped a second controller serving as a mobile respawn point. \[C, COOP; player forum posts\]
- Halo 2’s `unit_add_equipment` can mark the weapons it gives as garbage, its help says for respawning equipment; it resets or adds a starting profile’s health, shield, weapons and grenades. Halo CE’s `player_add_equipment` has no such flag. \[C, C20HSDOCX, C20HSDOC\]
- Halo 2, 3 and Reach starting profiles hold starting health and shield damage, a primary and a secondary weapon, each with rounds loaded and total (−1 for the weapon’s default), and four grenade counts; Halo 3 names the third and fourth spike and firebomb, and Reach adds a starting equipment item. \[C, ASMTAGS; community reverse engineering\]
- Reach’s `player_set_profile` sets the starting profile that all players, or one named player, spawn and respawn with, so a Reach co-op loadout is a profile chosen by script. `player_set_respawn_vehicle` makes a player respawn inside a vehicle of a given type until set back to none. \[C, C20HSDOCX\]
- Halo CE’s globals keep a co-op respawn effect and a list of up to 20 weapons; no source says whether that list sets the respawn loadout. \[C, C20GLOB, INVADER\]
- Halo 3 scenarios list a campaign player name for each co-op player, matched to player representations in the globals, and starting locations carry a BSP index and a player type: Master Chief, Dervish, multiplayer Chief or Elite, co-op Elite or Monitor. \[C, ASMTAGS; community reverse engineering\]
- Halopedia: in Halo 3, player two plays the Arbiter and players three and four two Elites absent from cutscenes; player one respawns with human weapons and the Elites with Covenant ones. Players who stray too far apart are teleported together at the next loading zone. \[C, COOP\]
- `volume_teleport_players_not_inside` moves every player outside a trigger volume to a flag, from Halo CE to Reach, so scripts can gather co-op stragglers; c20’s Halo CE example plays a co-op teleport effect at the flag. Its examples also branch on `game_is_cooperative`, placing heavier squads and skipping a tutorial in co-op. \[C, C20HSDOC, C20HSDOCX, C20HSC\]
- Halo 3 keeps a block of safe-zone volumes beside its kill volumes, and ODST has a debug switch for co-op campaign saves, so co-op saving has its own path. \[C, ASMTAGS, C20HSDOCX; community reverse engineering\]
- In Halo 3, five quick deaths usually go back to the checkpoint before the last one, so a bad checkpoint is not a trap. Some checkpoints cannot be gone back past. Halo 2 does the same unreliably, never past a major loading point. \[C, H3REVERT, H2HACKS; player observation\] Halo 2 to Reach keep two checkpoint buffers and Halo CE one, so Halo CE probably cannot fall back like this (see Checkpoint storage). \[C, HCMCP, C20FILES; community reverse engineering\]
- Halopedia: Reach’s Iron skull restarts the mission after a solo death, sends everyone back to the last checkpoint after any death in co-op, and stops a player respawning in Firefight. \[C, HPRSKULL\]
- Reach globals keep a co-op difficulty table. It scales enemy shield recharge delay and timer, grenade-dive, armour-lock and evasion chances and thresholds, burst duration and separation, damage and projectile speed, each with a multiplier for two, four, and six or more players; Halopedia adds that Reach places more enemies with more players. Halo 2 has an undocumented real global, `coop_speed_up`. \[C, ASMTAGS, COOP, C20HSDOCX; community reverse engineering\]

**Checkpoints in Halo 2 and later.**

- Halo 3’s `game_save` first waits for the player to be safe: not in combat, not falling off a cliff, and so on. Halo 2 and Halo 3 trigger conditions can test whether saving is safe and how long since the player last fired, with the same option numbers in both. \[O, HS3; C, ASMTAGS; community reverse engineering\]
- Jumping five or six times without stopping cancels a pending Halo 3 checkpoint, the same pattern as Halo CE. \[C, BCH3SAVE; a player observation\]
- Halo 2 renames the unconditional save `game_save_immediate` and adds `game_save_unsafe`, which saves even in an “immediate-loss state” and must not be used, implying the other forms refuse to save there. It adds `game_save_and_quit`, and `core_load_game`, which loads the level and its saved state together. \[C, C20HSDOCX\]
- Halo 3 can write a debug save for every encounter, and Reach can save on every debug load, as its stress tests did. Halo 3 and later have switches to verify game state on writing and reading, and Halo 2 to Reach can checksum game state as “determinism checkpoints” and compare logs when machines diverge. \[C, C20HSDOCX\]
- From Halo 3, a script sets whether it is safe to respawn a dead co-op player. With Halo 3’s Iron skull a solo death restarts the level and any death in co-op reverts everyone; Halo 2’s Iron skull reverts both players. \[C, C20HSC3, HPH3SKULL, HPIRON\]
- Some state survives a revert. Halo 3 scoring restores the checkpoint’s score less 25 points per revert. Mission start points are unlocked for players apart from the checkpoint. \[C, HPSCORE, C20HSDOCX\]
- Halo CE level 6 removes revert and restart from the menu during one cutscene, which can hold a checkpoint, until it plays through without the player dying. \[C, HPKEYES\]
- Halo 2 game state also holds tracked presentation state: the camera, which controller drives which player, particle systems and the HUD. After a load, a set of functions clears references to presentation data that was not loaded, reattaches players to controllers, and resets sound, I/O and networking. Ambience fades back in after a revert, except across two cinematics during a skip. \[P, NOTES2; C, C20HSDOCX\]
- Halo 3 and ODST campaign films cannot rewind; Reach adds rewinding. A rewind is hidden behind a screen fade set in the globals. Dyckhoff guessed that campaign clips are harder because campaign state is much larger and clips need several copies. \[C, HPFILM, ASMTAGS; P, FILMS\]

**Halo 2’s checkpoint rules in full.** From the notes and code of the Halo 2 decompilation.

- There are four kinds of request: an ordinary one that gives up after 8 s, one that waits until it is safe, one that saves now but not during a cutscene, and one that saves now even then. A stronger request replaces a weaker one. An equal or weaker one changes nothing, not even the start of the wait. \[C, H2DEC; community reverse engineering\]
- Safe means three good checks in a row, about a third of a second apart. One bad check starts the count again. \[C, H2DEC; community reverse engineering\]
- What blocks it, for any player: the last checkpoint was 10 s ago or less; the player is airborne, outside the level or dead; their shield is empty and not yet refilling; a projectile is in flight anywhere; an item’s fuse is burning anywhere; an effect’s danger radius reaches them; any active unit is throwing, striking or falling dead. \[C, H2DEC; community reverse engineering\]
- Also blocking: a vehicle within 10 units of a player on foot and moving at 1 unit a second or more, or a wreck within 10 units about to explode. \[C, H2DEC; community reverse engineering\]
- An awake enemy blocks it within 4 units. Within 15 units it blocks if it sees, or has just lost, the player it is after; some weapons raise that to their own range plus 5. Within 12 units it blocks if it saw the player in the last 3 s, or 5 s if it is after them. Some kinds of enemy count only within 4 units. \[C, H2DEC; community reverse engineering\]
- Before saving, players’ health is refilled, but not their shields. Cutscene saves skip this. \[C, H2DEC; community reverse engineering\]
- A revert less than 8 s after the save counts as quick. The fifth in a row drops the newer copy and goes back to the older one. A slower death or a new checkpoint clears the count, and a new map forgets both copies. \[C, H2DEC; community reverse engineering\]
- When every player is dead, the game reverts after 5 s. On Legendary or with the Iron skull one death is enough. Otherwise a dead partner returns after 3 s beside the teammate who was last on the ground, once no unit is attacking or dying, no enemy threatens and no cutscene plays. \[C, H2DEC; community reverse engineering\]
- The saved block is just under 4 MB. Physics bodies are taken out before the copy and built again after it. After a load, sounds and cameras are rebuilt. \[C, H2DEC; community reverse engineering\]
- Skipping a cutscene is a revert. The script saves at the start and allows the skip, the button reverts, and the script then asks whether this tick is the one just loaded and leaves the scene out. The answer comes from outside the saved block, which is how it survives. \[C, H2DEC; community reverse engineering\]

**Script queries around saving and respawn (Halo CE to Reach).**

- `game_safe_to_speak` exists from Halo CE to Reach. From Halo 2 its help calls it false when mission dialogue would be a bad idea; Halo CE’s help repeats the text of `game_safe_to_save`. \[C, C20HSDOC, C20HSDOCX\]
- `game_reverted` reports whether the game has just reverted, from Halo CE to Reach. Its help tells designers never to use it. \[C, C20HSDOC, C20HSDOCX\]
- Halo 3 adds `game_coop_player_count`, and its help warns against counting co-op players with the player list. \[C, C20HSDOCX\] Reach’s `players` returns only living player units, with Spartan-only and Elite-only forms, and `player_is_in_game` tests whether a player has joined. \[C, C20HSDOCX\]
- Halo 3 and ODST take one argument in `game_safe_to_respawn`. Reach adds a form that takes a player, so a script can allow or block one co-op player’s respawn. Reach can also draw its co-op spawn safety tests. \[C, C20HSDOCX\] Its help text is empty in Halo 3 and Reach. Reach’s debug switches include `player_respawn_check_airborne`, so its respawn test probably checks for being airborne, and others respawn players into a friendly vehicle. \[C, C20HSDOCX\]
- Halo 3 to Reach scripts can read the insertion point a mission started at, and set it afterwards. \[C, C20HSDOCX\]
- MCC’s Halo CE adds `checkpoint_save`, which saves the last solo checkpoint, and `checkpoint_load`, which loads a named one. \[C, C20HSC, C20HSDOC\]
- Halo 3 globals hold a co-op countdown sound, a respawn sound and a respawn effect, so from Halo 3 an audible countdown comes before a co-op respawn. The Reach field list shows only the respawn sound and effect, Halo 2 holds only the effect, and Halo CE’s globals hold a co-op respawn effect too. \[C, ASMTAGS, C20GLOB, INVADER; community reverse engineering\]

**Checkpoint storage (MCC and Halo CE on PC).**

- Halo CE on PC keeps one campaign save file. `game_save` and `game_revert` both use it, and a new one is 4.5 MiB of zeros. \[C, C20FILES\]
- In MCC, a checkpoint tool finds one checkpoint buffer in Halo CE but two in Halo 2, Halo 3, ODST and Reach. A one-byte flag marks the current one, and flipping it before a revert loads the older checkpoint. \[C, HCMCP; community reverse engineering\]
- The Halo 2 PC port keeps its two checkpoints as files, chosen by the same flag; MCC keeps them in memory. \[C, HCMCP; community reverse engineering\]
- MCC checkpoint sizes are fixed per build and grew between patches: Halo CE about 4.7 then 5.75 MiB, Halo 2 about 4.0 MiB, Halo 3 about 7.9 then 8.4 MiB, ODST about 8.9 then 9.4 MiB, Reach about 10.1 then 10.4 MiB. \[C, HCMCP; community reverse engineering\]
- A checkpoint records the level name, the tick count and the difficulty. Halo 2, Halo 3 and ODST also record the loaded BSP. Halo 3, ODST and Reach add a SHA hash over part of the data. \[C, HCMCP; community reverse engineering\]
- Reach’s checkpoint, about 10 MiB, is the same size as the game-state copy Reach makes each frame for rendering (see Tick). This comparison is ours. \[C, HCMCP; P, TAT15\]
- Halo 3 keeps one saved game per profile on disk, which holds that profile’s checkpoint pair. \[C, BCH3SAVE\]

**Tuning process (Halo 3).** From SNIPER, notes on a Bungie talk. \[S\]

- Balance is defined as longevity: a game people still enjoy years later is balanced.
- Tuning runs in ordered passes: role, flow, strength, limitations, then detail. Each pass starts with a paper design, and finished passes are not reopened without need.
- Each role gets one weapon. Anything that does not fill a distinct role is cut.
- The example change lengthened the delay between sniper shots from 0.5 to 0.7 seconds. It weakened the weapon where it was being misused, at close range, without touching its intended role.
- Changes under about 10% go unnoticed, so tune in large steps and come back.
- Limitations should restrict where a weapon succeeds. They should not add randomness.

**Halo 2’s own bugs, worth a test in any engine.** Listed by the decompilation project as faults in the shipped game.

- Finding the nearest player never lowers its best distance, so a squad told to follow a player follows the last one in the list, however far away. \[C, H2DEC; community reverse engineering\]
- The distance to a resting grenade is compared with the square of its radius, so AI misjudge which places near it are safe. \[C, H2DEC; community reverse engineering\]
- A grenade is taken from the count before the throw is known to succeed. \[C, H2DEC; community reverse engineering\]
- A script put to sleep by another can sleep through its first wake call. Waking one can also cut off a part that never waited, because a script’s number is mistaken for a command’s. \[C, H2DEC; community reverse engineering\]
- A timer paused twice jumps, and a door moved by script is smooth one way and jerks on the way back, where its speed is negative. \[C, H2DEC; community reverse engineering\]
- Footstep events fire twice where an animation loops or two are blended. \[C, H2DEC; community reverse engineering\]
- A flyer tries the same unreachable post for ever. \[C, H2DEC; community reverse engineering\]
- A “checkpoint” message appears even when the write failed, and the next death restarts the level. \[C, H2DEC; community reverse engineering\]
- Which of two colliding objects comes first changes the outcome, and cloth and shared effect clocks advance by frame, not by tick. \[C, H2DEC; community reverse engineering\]

**Not sourced.** When some difficulty scales apply, spawn point selection in general, how Halo 2 to Reach pick melee targets, how Halo 3 and Reach pick homing targets, and everything about Halo 3 and Reach systems such as user-scriptable game variants and the in-game map editor.

**Guidance.**

- Create original tuning values. Use the field categories above as a checklist of what needs a value, not as numbers to copy. \[D\]
- Store every rate and speed in seconds and metres and convert at load, so tick rate can change without retuning. \[D\]
- Keep three volumes per character: a movement capsule, a detailed hit model and a separate aim-assist volume. \[D\]
- Put aim assist inside the simulation and feed it only from recorded input, or replays and lockstep will diverge. \[D\]
- Model damage as one pipeline: source definition, distance falloff, material modifier, shields, health, then side effects. \[D\]
- Implement a few rule sets in code and expose variants as data. \[D\]
- Make checkpoints a request that the engine grants when a safety test passes, with a timeout. \[D\]
- Keep two checkpoint slots and a current index, so falling back means flipping the index and reverting, as Halo 2 to Reach do. Put the tick, level, difficulty and a checksum in each slot’s header. \[D\]
- Write the safety test as tag data, a minimum time plus projectile, enemy and alerted-enemy radii as in Halo 3’s resurrection test, and reuse it for co-op respawn. \[D\]
- As of 2026-12-26 Ring’s checkpoint test asks only that the player is alive, on the ground and unhurt for 3 s, with no enemy that sensed them in the last 3 s. Halo 2’s also waits for projectiles, fuses, danger effects, unit attacks, empty shields and passing vehicles, asks for three good checks in a row, and leaves 10 s between saves. Adopting those is the clearest gain found in its notes. \[D\]
- Ring also counts a revert as quick within 15 s where Halo 2 uses 8, reverts 3 s after death where Halo 2 takes 5, does not refill health, and lets a new request replace a waiting one. \[D\]
- For co-op respawn, follow Reach: a per-player respawn-allowed flag and a per-player starting-profile tag reference in the block, both set by script, so the loadout is never copied (Law 1), with an airborne check folded into the safety test. Keep the living player units and the joined player count as separate queries, as Halo 3’s help warns. Make “any death reverts everyone” a difficulty or skull flag, which covers Halo 2 Legendary co-op, Iron and Reach’s solo restart. \[D\]
- Fix difficulty for the life of a level, and make every difficulty-dependent choice, such as counts, ranks and upgrades, at spawn from the seeded generator. \[D\]
- Take melee and throw timing from the first-person clip’s length and key frame, as Halo CE does, so neither needs a cooldown field. \[D\]
- Adopt the pass order for tuning, and build a debug view that draws aim-assist cones and target volumes. \[D\]
- Keep aim assist a pure function of state when the shot is fired, apply magnetism in the tick from recorded raw stick input, and expose full aim-assist strength as a value the HUD reads for the red reticle. Keep each trigger’s error, rate, idle counter, state and charge and each weapon’s heat, age and overheated flag in the weapon’s block slot, and draw spread in a fixed order from the seeded generator. \[D\]
- Give projectiles Halo 2’s separate acceleration range rather than copying Halo CE’s damage-range quirk, scale direct-hit damage by speed, sweep each tick in a bounded number of segments, and hold a guided target as a handle whose staleness ends guidance (Law 6). \[D\]
- Make the shield delay a per-object tick counter set from the shield stun time and restarted by any hit above the minimum stun damage, and allow a headshot kill only when body damage is left after the shield. \[D\]
- Keep the full-strength share of the autoaim and magnetism angles and ranges at Halo’s half. It can stay a weapon tag field for tuning. Keep magnetism friction and adhesion as globals fields. \[D\]
- Give the look stick a response curve in the globals tag, and treat it as the most important part of how a controller feels: Halo CE gives over half of the stick’s travel to turns slower than 20° a second. Accelerate only the axis that is held over. \[D\]
- Ring’s aim assist, checked against this on 2026-12-26, already follows Halo CE: the falloff, target ranking, zoom scaling, magnetism formula, shot cone and red crosshair. Its differences are deliberate or small: a mouse gets no bending, only four candidates are tried for a clear line, the followed motion is clamped to 160° and 80° a second rather than 180° and 90°, and a player in a seat gets no help. \[D\]
- Ring’s stick handling was brought into line later on 2026-12-26, by the steps in the next line; see the sandbox doc’s Controllers section. The table below is how Ring stood before that. Still not in Ring: auto-levelling and turn speeds of a seat’s own. One difference is kept on purpose: Ring’s simulation turns the view by the stick 60 times a second, where Halo turns it every drawn frame, so on a screen faster than 60 Hz the stick turns the view in steps. \[D\]
- When that work starts: put the response curve in the globals tag with samples of our own, take the dead zone off each axis, stretch the stick to a square, accelerate each axis by itself as Halo 2 does, and use even sensitivity steps. The dead zone and square belong with the player’s settings, before the input is recorded; the curve and acceleration belong in the simulation. Replays recorded with a controller will change, so it needs a re-baseline. Try it with a real controller, which had not been done by that date. \[D\]

| Sticks | Halo CE | Ring, 2026-12-26 |
| --- | --- | --- |
| Response | Curve | Straight line |
| Turn at half stick, default sensitivity | About 9° a second | About 58° a second |
| Turn at 70% stick | About 29° a second | About 91° a second |
| Turn at full stick, sideways and up | 120° and 60° a second | 140° and 70° a second |
| Sensitivity 1 to 10, sideways | 80° to 260° a second | 70° to 385° a second |
| Dead zone | 27%, each axis | 15%, round, the player’s setting |
| Full diagonal | Full speed on both axes | About 71% on each |
| Acceleration starts at | 85%, sideways only | 95% of the stick’s length, both axes |
| Accelerates to | 3 times in 1 second | 2.5 times in 1 second |
| Magnetism friction and adhesion | 0.6 and 0.7 | 0.5 and 0.6 |

- Read the analog stick into the per-tick input record, never a digitised direction: Halo PC lost its aim assist when movement became digital, and magnetism needs the player turning or moving. \[D\]
- Convert shield delay and recharge time into ticks and a per-tick rate once at tag load, from the 60 Hz tick rate, and keep only those in the block; Halo CE’s PAL build kept 30 Hz conversions and its 6 s delay grew to 7.2 s. The difficulty table’s recharge row applies to the player’s shields too. \[D\]
- Derive landing speeds from the fall distances in the globals tag at load, as √(2 × gravity × distance). Judging a fall by landing speed needs no fall-height timer in the block. \[D\]
- Reproduce Halo CE’s ramp with a fixed velocity step per tick, 0.16 world units a second added every 60 Hz tick, which reaches full speed as soon as Halo CE’s 0.32 every 30 Hz tick does, and normalise the stick onto the forward and sideways speed ellipse so diagonals are not faster. Put the melee damage pyramid’s depth on the weapon tag, defaulting to 0.8 world units, since Halo CE’s reach per weapon is disputed. \[D\]
- Ring’s `damage_effect` has bounds, push and radius only. The smallest Halo CE-faithful step is a material type list fixed in the engine, a modifier per type on the damage effect (blank means 1), and a category list for dialogue, death lines and the flame rule; all are tag reads during the tick, with no new state. Prefer this per-effect list to Halo 2’s shared named table for now; an optional damage-type reference can add the table later, as Halo 2 kept the category beside it. \[D\]
- Put shield and body behaviour per collision material on the biped, as Halo CE does: material type, head flag, bleed-through fraction, shield and body multipliers, and an indirect material for area damage, melee and falls. That gives the Jackal shield, the Marine’s bleeding shield and Hunter weak spots with no special code. \[D\]
- Run the damage pipeline in Halo CE’s order (amount, chain, friendly test, instant kill, material, shield, shield delay, body, regions, thresholds, aftermath), in single precision and a fixed order, with shield and body fractions, the delay counter, current and recent damage, the stun counter and region counters in the block. Keep, or document dropping, the double-multiplied overflow and death only below zero, since both change hits to kill. \[D\]
- Keep player feedback in a separate damage-response tag keyed shielded, unshielded or all, as Halo 3 did, with a game-wide default and a friendly-fire response as Reach has; the permanent aim impulse stays on the damage effect, as decided. \[D\]
- Model damage script verbs on Halo 2’s: `object_cannot_die` (pinned vitality), `object_cannot_take_damage`, an only-from-the-player’s-team switch, and `damage_object` with an effect. No Halo game told scripts what killed a unit, so Ring need not. A Tilt-style second table, or Reach’s per-character player damage scale, is a cheap later difficulty lever: tag reads chosen by a flag in the block. \[D\]

## Level structure, collision and navigation

A level is one root tag that references static world geometry in chunks, places everything else on top, and carries the navigation data AI needs.

**Level root.**

- The root tag defines placed objects, AI encounters, spawn points, scripts, cinematics and named trigger volumes, and references one or more static-geometry tags. \[C, C20\]
- Building a level pulls in most other tags through the root’s references. \[C, C20\]
- Halo CE levels can be split into child levels that are merged into the parent at build time. \[C, C20\]

**Scenario markers (Halo CE).**

- The scenario keeps trigger volumes, cutscene flags, camera points, titles, starting profiles, device groups, AI conversations and command lists, each in its own block. Placed objects share one list of names. \[C, C20SCNRF\]
- A trigger volume is a named box with a corner, an extent and its own orientation. Scripts test whether one object, any of a list or all of a list are inside, and can teleport players who are not. \[C, C20SCNRF, C20HSDOC\]
- A volume with a name of the form `bsp x,y` switches the loaded chunk when a player in chunk x touches it. \[C, C20SCNRF\]
- A cutscene flag is a named position and facing, used to teleport or face objects, place effects and measure distance. A Halo CE camera point adds a field of view, and is placed from the editor’s view. Halo 2 and 3 camera points have no field of view, which scripts set instead; they add a type (normal, ignore target orientation, dolly, ignore target updates) and can be placed relative to an object. \[C, C20SCNRF, C20SAPIEN, ASMTAGS, C20HSDOCX\]
- A placement flagged “not placed automatically” is made only by script. \[C, C20SCNRF\]

**Static geometry.**

- Static geometry is preprocessed at import into a binary space partition, which is slow: 15 to 30 minutes per level in Halo 2’s debug importer. \[P, NOTES2\]
- Halo CE keeps only one geometry chunk loaded at a time. The level root lists the chunks, and switches are usually hidden in connecting corridors. \[C, MAPCE\]
- Halo 2 groups content into loading zones with one zone’s buffer resident at a time. Zone switches were near-instant. \[P, NOTES2\]
- Lighting for static geometry is precomputed, and was too slow to be part of live editing. \[P, NOTES2\]
- Visibility in Halo 3 comes from authored portals that divide the level into clusters; the rendering section has the detail. \[O, H3PORTAL\]

**Surface materials (Halo CE).**

- Every shader has a material type. Surfaces get their type through their shader: the static-geometry tag keeps a list of collision materials, each one a shader, and every collision surface points at one entry. \[C, INVADER\]
- There are 33 material types, in this order: dirt, sand, stone, snow, wood, metal hollow, metal thin, metal thick, rubber, glass, force field, grunt, hunter armor, hunter skin, elite, jackal, jackal energy shield, engineer skin, engineer force field, flood combat form, flood carrier form, cyborg armor, cyborg energy shield, human armor, human skin, sentinel, monitor, plastic, water, leaves, elite energy shield, ice, hunter shield. \[C, INVADER\]
- A biped’s footsteps field points at a material-effects tag. That tag holds up to 13 effects, and each effect holds up to 33 entries, one per material type, each with an effect and a sound. \[C, INVADER\]
- Animations mark the frames where the left and right foot land, which is when a footstep plays. \[C, INVADER\]
- The globals tag has one entry per material type. Each holds ground scales (friction, two normal-force friction factors named k0 and k1, depth, and damping fraction), a maximum vitality, an effect and sound for hits, up to 8 particle effects for breaking, and a melee hit sound. \[C, INVADER\] The maximum vitality is how much damage a breakable surface of that material takes before it breaks, and 0 means it never breaks. On the disc only glass uses it, at 10, with a medium glass-break sound and one shard particle effect; no material fills the break-effect slot. \[C, C20GLOB, CHIMCE; community reverse engineering, unreviewed for CHIMCE\]
- The list is fixed in the engine; content picks a type but cannot add one. \[C, INVADER, an enum rather than a tag\]
- A level surface may have no material at all, −1, as on `+sky` faces. A hit on such a surface plays no impact effect. \[C, C20COLL, CHIMCOLL; community reverse engineering, unreviewed for CHIMCOLL\]

**Face symbols and surface flags (Halo CE).**

- `%` makes Tool copy the render faces with flipped normals, so the surface draws and collides on both sides, unless `!` is also given. Such faces may have open edges but cannot seal the level. They suit glass and grates seen from both sides. Transparent shaders already have a two-sided render flag, and on water shaders `%` doubles the faces. \[C, C20MATS\]
- `#` draws one side only but collides from both, for grates on unsealed geometry. Both `%` and `#` support tinted shadows, though a face casts a shadow only when its normal points toward the surface being shaded. \[C, C20MATS\]
- `!` faces do not collide at all, so the sealing rules ignore them; they suit cables and billboard trees outside the play space. A face that is only drawn never casts a lightmap shadow, whatever other symbols it has. \[C, C20MATS\]
- `*` faces are invisible and collide only with spheres. Rays such as projectiles pass through them, while biped pills and vehicle mass points do not. They smooth stairs and small snags and keep players in bounds while bullets and grenades still pass, and they cast no shadow. The original kit calls the symbol “large collideable”. \[C, C20MATS; O, HEKMAT\]
- `@` faces are invisible but stop every kind of collision, like an ordinary face that is not drawn. They must follow the sealing rules and cast untinted shadows. Only `@`, not `*`, stops rays. \[C, C20MATS\]
- `$` makes a fog plane with the fog behind the face, written `+unused$` alone or `name!$` on water. The plane draws as if infinite, and no cluster may see two of them. `^` makes a ladder, often as `%^` for a two-sided sheet. \[C, C20MATS, C20BSP\]
- `-` makes a face breakable, but it shatters only if its shader’s material type is glass. On its own it leaves open edges, so it is combined with `%` or `#`. \[C, C20MATS\]
- `&` makes a portal that AI cannot hear through, and `.` turns faces that always seal a space, such as a floor grate, into exact portals. `+sky` and `+seamsealer` faces collide and delete projectiles, and a seam sealer does not make its cluster outdoor. `+unused` with any symbol but `$` does nothing. \[C, C20MATS, C20BSP; O, HEKMAT\]
- No symbol makes a face stop projectiles only. The workaround is a light fixture object: units of every kind pass through light fixtures and sound scenery, while projectiles and falling items hit them. \[C, C20MATS, C20LIFI, C20SSCEN, CHIMOBJ; community reverse engineering, unreviewed for CHIMOBJ\]
- A collision surface stores one byte of flags with four bits: two-sided, invisible, climbable and breakable. A breakable one also stores an 8-bit index into the level’s list of breakable surfaces. A leaf has a flag saying it holds two-sided surfaces. \[C, C20BSP, C20COLL\]
- Debug help says the “ignore invisible surfaces” ray flag covers collision-only player clip, and debug rays skip invisible surfaces by default, so `*` most likely sets the invisible bit (inferred). \[C, C20HSC\]
- On the disc every flagged surface is also two-sided: 9,750 surfaces are two-sided only, 4,248 two-sided and invisible, 168 two-sided and climbable, 1,358 all three (invisible ladders) and 1,488 two-sided and breakable. No multiplayer level has an invisible surface: their boundary walls and lids are collision surfaces with no material, so shots stop there too. Multiplayer ladders are thin two-sided climbable sheets. \[C, CHIMCOLL; community reverse engineering, unreviewed\]

**Face symbols and surface flags from Halo 2 to Reach.**

- Halo 2 adds `?` two-sided transparent (which must not touch one-sided geometry), `=` no real-time shadow, `.` shadow only (an invisible face that casts shadows; in Halo CE `.` meant exact portal), `;` lightmap only, `)` precise (vertices left where they are), `>` conveyor, `[` decal offset, `(` ignored by sky light, and a brace for faces the lightmapper ignores. Portal symbols are `<` one-way, `|` door, `~` vision blocker and a closing brace for sound blocker. `-` becomes two-sided breakable, and `&` does nothing on multiplayer levels. \[C, C20H2MAT\]
- Halo 2’s `+media` combines with `$` for fog volumes, and its seam sealer deletes projectiles as sky does. Halo 3 adds `'` water surface, `0` slip surface and `]` group transparents by plane, marks `>` as no longer working, and adds the names `+seam:name`, `+soft_ceiling`, `+soft_kill` and `+slip_surface`. \[C, C20H2MAT, C20H3MAT\]
- `*` keeps its meaning in Halo 2 and 3: rays pass, spheres collide. Microsoft contrasts it with a soft ceiling: the ceiling bounces a player back, while sphere-only collision stops them dead. \[C, C20H2MAT, C20H3MAT; O, H3SOFT\]
- Collision surface flags grow: Halo 2 has two-sided, invisible, climbable, breakable, invalid and conveyor; Halo 3 adds slip; Reach adds “plane negated”. Halo 3 level collision materials name a global material, a conveyor index and a seam index. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 global materials have no see-through or shoot-through flag. Their flags are flammable, biomass and “rad xfer interior”, beside armour names, friction, restitution, density, water drag, a breakable-surface tag and sweeteners. Reach adds a wet material reported while rained on, and global water and air materials. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 instanced geometry has the flags not in lightprobes, render only, does not block area damage, collidable and decal spacing, a pathfinding policy and a lighting policy. In source files the instance name carries them: `%` instance, `+` static and `-` no pathfinding, `?` per-vertex and `!` per-pixel lighting, `*` render only, `&` cuts portals, `^` does not block area damage, `<` out of lightprobes, `|` decal spacing, and `@` a child mesh that replaces the instance’s collision. \[C, ASMTAGS, C20H3LVL; community reverse engineering for ASMTAGS\]
- Reach replaces symbols with face properties. A face has a mode (normal, render only, collision only, sphere collision only, shadow only, lightmap only or breakable) and sides (one-sided, one-sided transparent, two-sided or two-sided transparent), plus booleans for conveyor, ladder, slip surface, decal offset, no shadow, precise position and grouping transparents. Face types are normal, seam sealer, sky and weather polyhedra. \[O, HRGR2\]
- Reach instanced meshes have booleans for render only, precise geometry, does not block area damage, cuts portals and out of lightprobes. Portals are none, no-way, one-way or two-way, with blocks sound, AI deafening and is door. Mesh types include collision, physics, rain blocker, vertical rain sheet, boundary surface (soft ceiling, soft kill or slip surface), water physics volume, water surface, planar fog, portal, seam, lightmap region and cookie cutter. \[O, HRGR2\]

**Navigation data.**

- Halo 1 pathfinds directly on the walkable surfaces of the collision geometry. \[O, H2PATH\]
- Halo 2 merges those surfaces into sectors: convex walkable regions inside which simple steering is enough to get between any two points. Sectors may include uneven ground. \[O, H2PATH\]
- Sectors are produced by greedily merging neighbouring collision surfaces until no merge remains. Walkable and unwalkable surfaces never merge, and neither do breakable and unbreakable ones. \[O, H2PATH\]
- Walkable objects placed in the level produce sectors by the same rules. \[O, H2PATH\]
- Sectors join through links along shared edges. Special links carry a behaviour, for example lifts, ladders, jumps, climbs, vaults and crawls. \[O, H2PATH\]
- A special link stores a short scripted sequence of primitive actions, such as walk to a point, face a direction, play an animation and wait. \[O, H2PATH\]
- The path search is A\*. \[O, H2PATH\]
- Halo 2: flying units use a separate waypoint network. \[S, H2SPACE\]

**Designer hints.**

- A jump hint is a pair of parallel rails; a point on the take-off rail maps to the matching point on the landing rail. \[O, H2AI\]
- A climb hint is point-to-point and needs a vertical wall between two floor levels. \[O, H2AI\]
- Hints can be authored on an object’s model as named markers, so that every placed copy brings its hints with it. \[O, H2AI\]
- Vehicles create temporary links in vehicle-relative space, which become invalid if the vehicle overturns. \[O, H2PATH\]
- AI handles obstacles in two tiers. Cheap responses such as vaulting or smashing through are used freely; expensive ones such as destroying or climbing an obstacle are a last resort. \[O, H2AI\]

**Several BSPs and zone sets.**

- Halo CE: a scenario lists up to 16 BSPs, but only one is loaded; a switch reads the new one over the old. Switch volumes name a source and destination BSP and fire when a player touches them. \[C, C20SCNRF, C20MAPS\]
- Halo CE: what is left behind freezes and keeps its state until the player returns; projectiles fired into a frozen area still behave normally. In Halo 3, things travelling with the player keep running. \[C, HPSTOP; player observation\] Community specs disagree for the loaded chunk: every projectile is deleted, not frozen, once its cluster leaves every player’s visibility set. The two may describe different cases, an unloaded chunk against an inactive cluster of the loaded one. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Halo CE: a script teleports actors with no ground under them back to their start after a switch. Multiple BSPs are not synchronised in multiplayer. \[C, C20HSDOC, C20BSP\]
- Halo 3: more than one BSP can be loaded at once; Halo 2 still loads one at a time, like Halo CE. A zone set is a named set of BSPs, such as a and b and then b and c, switched by volumes or script. Neighbours join at matching seam surfaces. \[C, C20H3BSP, C20H3LVL, C20HSC3; O, H3BSPO\]
- Halo 2 switches BSPs by index or name and keeps Halo CE-style switch volumes; a switch creates objects automatically unless a script suppresses it during a cutscene. \[C, C20HSDOCX, ASMTAGS; community reverse engineering\]
- A Halo 3 zone-set switch volume pairs a trigger volume with a “begin” and a “commit” zone set and a teleport-vehicles flag. Volumes named `zone_set:` or `begin_zone_set:` become switches, and `:*` takes vehicles along with their players. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 scripts prepare a zone-set switch and then switch, read the current or fully active set, and enable or disable switch volumes by name. A zone set has begin-loading-next-level, debug-only and internal flags, a hint naming the previous set, and visibility and audibility indices; designers keep an `all` set with every BSP for debugging. \[C, C20HSDOCX, ASMTAGS, C20H3LVL; community reverse engineering\]
- Halo 3 limits per BSP include 256 clusters and 512 portals. \[C, C20H3BSP\]
- Halo 3 seams: a seam is a surface named `+seam:<bsp name>`, joining exactly two BSPs. Its partner must have the same triangulation, at the same place with opposite normals, and line up with the BSP’s edge vertices. The Tool verb `structure-seams` compiles all of a level’s seams into one `structure_seams` tag that the scenario references; each BSP import then maps its seams to that tag, and reimporting the seams invalidates them in existing BSPs. \[O, H3BSPO; C, C20H3LVL\]
- A seamed BSP is not closed on its own, so the importer finds its inside by walking surfaces rather than by discarding what lies outside a closed volume; stray edges become open-edge errors. Instanced geometry belongs to one BSP, and where it straddles a seam it may not reach past the second cluster across. \[O, H3BSPO\]
- The BSP stores each seam’s edge and cluster mappings. Pathfinding has a seam link flag, a “seam link” hint type and “jump seams” with a rail length, so the navigation mesh joins across BSPs through links. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 placed objects have a BSP policy: default, always placed, or manual with a set of BSP flags; Halo 3 adds “can attach to BSP” flags. Halo 2 firing positions store a cluster index, and zones can name a BSP by hand. \[C, ASMTAGS; community reverse engineering\]
- Halo 2’s scenario keeps cluster data per BSP: a BSP reference and checksum, cluster centres, and per-cluster background sound, sound environment, weather and fog indices. Keeping cluster assignments in the scenario, checked against a BSP checksum, would avoid Halo CE’s loss of hand-set cluster data on reimport (inferred). \[C, ASMTAGS; community reverse engineering\]
- Reach addresses a cluster as a BSP index plus a cluster index across a zone set, with root, attached and connected cluster lists, and maps portals to door devices per zone set. \[C, ASMTAGS; community reverse engineering\]

**Moving between missions.**

- Halo CE: `game_won` ends the level and moves to the next, `map_name` loads a level, and `map_reset` restarts it. \[C, C20HSC\]
- Halo 2 and 3: a scenario flag, “characters use previous mission weapons”, connects a level to the one before. Both weapons carry over, an empty energy sword’s state included, two empty weapons fall back to the level’s defaults, and carry-over is single player only. ODST advances to a named scenario in an order set by a progression tag. \[C, ASMTAGS, HPSWORD, C20ODST; community reverse engineering\]
- Halo CE’s scenario flags have no such field, so Halo CE probably carries nothing between levels (inferred from the field list). Halo 3 adds a “don’t use campaign sharing” flag, and Halo 2 and 3 scenarios carry a campaign and a map ID, which ODST’s progression tag uses. \[C, C20SCNRF, ASMTAGS, C20ODST; community reverse engineering\]
- `game_won` finishes the level and moves to the next in every game to Reach. Halo 3 adds awarding end-of-level achievements, and ODST `game_level_advance`, which goes to a level named by a string. \[C, C20HSC, C20HSDOCX\]
- Halo CE’s `map_name` loads a map by name in cache builds and by tag path in tag builds; in Halo 2 and Reach it is a debug alias of `game_start`. Debug launches set the next map’s difficulty and co-op player count first. \[C, C20HSC, C20HSDOCX\]
- Halo 3 and Reach add `map_reset_random`, which restarts the map with a new random seed, so plain `map_reset` presumably keeps it. \[C, C20HSDOCX\]

**Teleporters, lifts and man cannons.**

- Halo CE: teleporters move players only. Source and exit flags are paired by a channel number, and the player’s facing turns by the difference between them. \[O, HEKPOP; C, C20SCNRF\]
- Halo CE and 2: a player on the exit flag is killed by an arrival. Halo 3 refuses entry while the exit is occupied and keeps momentum. \[C, HPTELE\]
- Halo 3: a gravity lift is a phantom volume in an object’s physics model with a velocity and acceleration along its axes. A man cannon sets the launched object’s path; heavier objects fly shorter. \[O, H3LIFT; C, HPMANC\]

**Machines and platforms.**

- Halo CE: an automatic door considers up to 16 living bipeds in its radius, testing to open every 4 ticks and to close every tick. Machine flags mark a pathfinding obstacle, “but not when open”, and an elevator. \[C, C20DEV\] The c20 field note and the Halo 2 and 3 tag help say the elevator flag makes the machine take its lighting from around it, not from below; Microsoft’s guides call it the switch for stopping between end points. \[C, C20DEV, ASMTAGS; O, H2MACH, H3MACH\]
- Halo 2 and 3: “pause until crushed” carries on to the end and crushes what is in the way; “reverse directions” stops and goes back. Elevators can stop between closed and open, though the Halo 2 guide says the elevator node seems disabled in code and the Halo 3 guide says to ask whether it works. \[O, H2MACH, H3MACH\]
- Halo 2: machines can be pathfindable surfaces with firing positions on them, joined to the ground by jump hints. Conveyor surfaces move physics objects; Halo 3 drops them. \[O, H2AI, H2MACH; C, C20H2LVL, C20H3MAT\]

**Machines in more detail (Halo 2 and 3).**

- A machine plays one animation, named “device position”. The root node must be animated to move its collision and bounding sphere. Position animations play frame 0 and drop the last frame; overlay animations skip frame 0. \[O, H2MACH, H3MACH\]
- “Position loops” goes to any target the shortest way round, wrapping past 0 and 1. A gear only ever runs forward. \[O, H2MACH\]
- “Allow interpolation” lets script give a series of positions with no authored animation, and the engine animates between them. The visible motion lags the true position, so Bungie advised against it for doors and lifts. The Halo 2 Scarab is the documented example. \[O, H2MACH, H3MACH\]
- A delay time, with its own effect, runs between activation and the start of motion. Door open time is ignored while a biped stands in the activation radius or a control drives the door. Door occlusion bounds map position 0 to 1 onto portal occlusion. \[O, H2MACH; C, ASMTAGS\]
- A one-sided door takes its forward side from the +x axis of a marker named `one_way`, or from the object’s own x axis. “One-sided for player” lets AI use either side. Other placement flags: does not close automatically, opened by melee, never appears locked. \[O, H2MACH\]
- Halo 3 adds the machine flags “is portal blocker” (doors always are), “is NOT pathfinding mobile” and “uses default occlusion bounds”. \[C, ASMTAGS; community reverse engineering\]
- Scripts set a device’s desired position, or set it at once, per device or per group; pick a named position track with an optional blend time, or an overlay track; and animate the position over time with four numbers and a flag. They can switch automatic opening and closing and one-sidedness. Halo 3 adds making a device ignore players. \[C, C20HSC2, C20HSC3, C20HSDOCX\]

**Insertion pods (Halo 2).** \[C, C20H2POD\]

- A pod is a vehicle attached by marker to an invisible device machine whose on position is high in the sky and whose off position is on the ground.
- A script creates the machine, spawns a squad whose starting location names the pod and its rider, attaches the pod and lets the machine fall to position 0.
- After landing it plays an impact effect, opens the door by damaging the pod’s door damage section, orders the AI out, then detaches and destroys the machine. Retail Halo 2 used human pods only in cutscenes.

**Water.**

- Halo CE: under water means behind a fog plane flagged as water, which also decides whether vehicles can cross it. Projectiles have their own water gravity and damage range, and units a camera marker for when submerged. \[C, C20FOG, C20PROJ, C20UNIT\]
- Halo CE: the player can walk and drive a Warthog under the sea without dying. \[C, HPAQUA; player observation\]
- Halo 3: water is a closed volume in the level with an optional flow direction; objects float in it, and bodies sink after a while. \[O, H3WATER; C, C20H3LVL\]

**Trigger, kill and boundary volumes.**

- Halo CE: a volume is a box, axis-aligned or rotated, tested by moving the point into the box’s frame. Halo 2 returns up to 128 objects in a volume, and Halo 3 filters by a mask over 14 object types. \[C, C20SCNRF, C20HSC2, C20HSC3\]
- Halo 3 and Reach trigger volumes get behaviour from their names, among them `kill`, `playerkill`, `safe_zone` and `unsafe_spawn`, and in Reach a `_soft` suffix for soft kill volumes. What `unsafe_spawn` does is undocumented. \[C, ASMTAGS; community reverse engineering\]
- Halo CE has no built-in kill volume; designers script one. Halo 2 already has kill volumes as data: the scenario lists which trigger volumes kill, and scripts switch one on or off with `kill_volume_enable` and `kill_volume_disable`. In Halo 3, any volume named starting with “kill” is one. \[C, C20KILL, ASMTAGS, C20HSDOCX; O, H3MPSET; community reverse engineering for ASMTAGS\]
- Halo 3: by Microsoft’s guide, soft ceilings push players back but not AI or vehicles. Yet each scenario soft-ceiling entry has flags to ignore bipeds, vehicles, huge vehicles and the camera, with a debug view for each, so “players only” may be a default rather than a rule (inferred from names). Soft-kill surfaces kill after about a second. Slip is opt-in: only faces whose material is flagged slippery, or `+slip_surface` planes, slip, and only where steeper than 35°; vehicles cannot drive on them either. Objectives reset when they fall below a set height. \[O, H3SOFT, H3SLIP, H3MPSET, H2RESET; C, ASMTAGS, C20HSDOCX; community reverse engineering for ASMTAGS\]
- Halo 2, 3 and Reach trigger volumes can hang off a named object and node, with their own forward and up vectors, so a volume moves with its object. \[C, ASMTAGS; community reverse engineering\]
- The BSP’s Halo 2 vehicle floor and ceiling push vehicles back with an “unstoppable force”; Microsoft calls a Halo 3 soft ceiling “just like” a Halo 2 vehicle ceiling, but for any geometry and for bipeds too. \[C, ASMTAGS; O, H3SOFT; community reverse engineering for ASMTAGS\]
- Halo 3 design geometry lives in its own `structure_design` tag, from a separate design file per level, so barriers change without rebaking lighting. It holds named soft-ceiling surfaces, each typed acceleration, soft kill or slip, made of triangles with a plane and a bounding sphere, and water groups and instances with a flow direction, made of convex planes. Reach adds water flow speed, fog colour and murkiness, and planar fog. \[O, H3SOFT, H3SLIP; C, ASMTAGS, C20H3LVL; community reverse engineering for ASMTAGS\]
- Barriers are made by material names `+soft_ceiling:<name>`, `+soft_kill:<name>` and `+slip_surface:<name>`, and the name is what `soft_ceiling_enable <name> <boolean>` switches, for all three kinds. A slip face shallower than 35° is a Tool error and is disabled. To be switched, a barrier needs a scenario entry with its name, type and ignore flags. \[O, H3SOFT, H3SLIP; C, C20H3LVL, C20H3MAT, ASMTAGS; community reverse engineering for ASMTAGS\]
- Soft ceilings may be open triangle soup, but every edge must meet another soft-ceiling edge, go into the level or run out through the sky. They are one-sided, so someone who gets behind one is let back in. They are not cut at BSP seams, so each BSP’s part is exported separately, and a duplicate in a neighbouring BSP goes unreported. They make no sound or effect, unlike a collision-only surface. \[O, H3SOFT; C, C20H3LVL\]
- Bungie’s advice: use soft walls rather than overhead ceilings, which throw players about when they jump or are blown into them; run ceilings well below and away from the play space so no one gets behind an edge; put them by steep ground so a player pushed back slides into play. \[O, H3SOFT\]
- Halo 3’s naming comment for trigger volumes lists `kill`, `playerkill` (players only), `safe_zone`, `location_`, `unsafe_spawn`, `zone_set:` and `begin_zone_set:`. Reach adds `kill_soft`, `playerkill_soft` and `safe_zone_soft`, and keeps kill and safe-zone volumes in separate scenario blocks, each a volume index with flags “don’t kill immediately” and “only kill players”, plus runtime flags for whether hard or soft safe volumes exist. \[C, ASMTAGS; community reverse engineering\]
- A Reach trigger volume is a box or a “sector”: a polygon extruded downward by a sink depth and compiled into prisms of five planes, so a kill volume can follow terrain. All trigger volumes are also compiled into a Havok lookup structure. \[C, ASMTAGS; community reverse engineering\]
- Reach Forge: once any safe boundary exists, everything outside all of them is out of bounds, and kill boundaries win where they overlap safe ones. A hard boundary kills at once; a soft one warns on screen and gives 10 s to return; placing both soft and hard safe boundaries makes all of them hard. \[C, FRBOUND; player observation\]
- Reach scripts can make an object unable to die except in kill volumes, read an object’s BSP, and list the scenario’s location names, which ties to the `location_` volumes. \[C, C20HSDOCX\]

**Object location and the edges of the world.** Halo CE facts from the CHIM keys are community reverse engineering, unreviewed; confirm them by play.

- Halo CE: the level’s collision tree has open space at its leaves, and a missing child (−1) is solid space, which includes everything outside the level. A point test walks from the root to a leaf: a leaf means inside, none means inside a wall or outside. Collision leaves match the structure’s leaves one for one, so the leaf gives the cluster. \[C, CHIMCOLL, CHIMBSP, C20BSP; community reverse engineering, unreviewed for the CHIM keys\]
- Halo CE: phantom collision is a dividing plane with a −1 child on a side that is not wholly outside the level, bounded by all of its parent planes. \[C, C20BSP\]
- Halo CE: the camera keeps its current cluster, −1 outside the level, and the last valid one, and the renderer goes on drawing from the last valid one, which is why the level still draws from out of bounds. The MCC editor adds a view that draws collision only while the camera is in solid space, to help find the way back. \[C, C20HSC, CHIMBSP; community reverse engineering, unreviewed for CHIMBSP\]
- Halo CE: a line trace records the leaves it passes, up to 256; the first and last give the start and end locations, and the water check uses the last leaf’s cluster. Objects are then tested only if linked to a cluster of a visited leaf, each once, so the object-to-cluster links in game state are also the ray broadphase. The biped mover gathers objects the same way. \[C, CHIMCOLL; community reverse engineering, unreviewed\]
- Halo CE: a trace that starts in solid space and stays there hits nothing. One that starts in solid space and enters the level hits only if back faces are tested. \[C, CHIMCOLL; community reverse engineering, unreviewed\]
- Halo CE: projectiles trace with “try to keep location valid”. If a hit point’s leaf differs from the trace’s last leaf, the point moves 1/4096 world units along the hit normal and is tested again; if still in no leaf, the trace steps back by 1/4096 ÷ |V·n| (1/32 when V·n is 0) until the point is in a leaf or the start is reached. So a projectile is never stored in solid space. c20 lists the matching debug flag with an unknown purpose. \[C, CHIMCOLL, C20HSC; community reverse engineering, unreviewed for CHIMCOLL\]
- Halo CE: every damage event carries its cluster for the effects it makes. An effect checks each update whether its cluster is potentially visible to a local player, or to any player when required for gameplay; outside the level counts as not visible. A one-shot effect that fails is deleted unmade, a looping one makes nothing but keeps its timing, and a particle is made only inside the level and visible. \[C, CHIMPROJ, CHIMFX; community reverse engineering, unreviewed\]
- Halo CE: the scripted activation point stores a cluster, and failing to clear it before a BSP switch fails an assertion on the new BSP’s cluster count. Firing positions must sit over a BSP surface: one left outside, say after the BSP changed shape, crashes MCC with an assertion, and Sapien marks it with a red X. \[C, C20HSC, C20SAPCR\]
- Halo CE: scenery and light fixture placements carry one “in BSP” bit per BSP, recomputed when a BSP loads: set when the placement’s position, or its rotated bounding offset, lies in an open leaf. Only those two types are removed and made again on a BSP change, and only while the current BSP’s bit is set, so a scenery placement buried in solid never appears; five multiplayer placements are like that. Other types are made without the test. \[C, CHIMSCN; community reverse engineering, unreviewed\]
- Halo CE: Tool requires a sealed level, and an outdoor one needs `+sky` faces roofing the play space. On every multiplayer map every downward line from open space ends on a surface and no random ray escapes; where the shell is not drawn it is collision with no material, invisible, with no impact effect and solid to bipeds. \[C, C20TROUBLE, CHIMCOLL, CHIMMP; community reverse engineering, unreviewed for the CHIM keys\]
- Halo CE: Boarding Action’s shell is a box of 20 surfaces with no material, its floor at z = −296.13, about 225 units below the lowest drawn geometry, so anything falling between the ships lands out of reach. On Blood Gulch, 94 surfaces with no material reach z = 68 against a drawn top of 26. \[C, CHIMCOLL, CHIMMP; community reverse engineering, unreviewed\]
- Halo CE: no stock multiplayer map has a kill volume, script, vehicle floor or ceiling, or other height limit. A player who falls off dies in the air by the fall-speed rule, about 98 ticks into a fall from rest, and the body lands on whatever floor is below. \[C, CHIMMP; community reverse engineering, unreviewed\]
- Halo CE campaign: a biped below z = −2000 while outside the level is deleted, outside multiplayer; this rests on one line of one spec. A dropped weapon or grenade is traced from the unit’s eye to the item and moved to the hit point, so it never passes through a wall the hand reaches past, and outside multiplayer a dropped item that ends outside the level is deleted. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo CE: a super-detonating needle moves to its victim’s origin and is pushed back inside the level if that is outside. A player’s grenade that cannot be pushed inside the level from the camera is deleted. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Halo CE vehicles: a mass point that finds no surface in range measures its depth against a plane at z = −256, a hard floor that matches c20’s “second hard-coded floor at −256” for unoccupied flying vehicles. This conflicts with c20’s physics page, which says vehicles cannot move below about −4,950 (see Mass points in more detail). \[C, CHIMVEH, C20BSP, C20PHYSENG; community reverse engineering, unreviewed for CHIMVEH\]
- Halo CE: plane and fighter vehicles obey the BSP’s vehicle floor and ceiling only while occupied and awake. Below a non-zero floor z_f, each tick adds (z_f − z) ÷ 64 − v_z ÷ 16 to vertical speed; the ceiling mirrors it, with no hard ceiling. Campaign values: ceilings of 175, 190 and 235 in three b40 and c40 BSPs and a floor of −140 in one b40 BSP. A vehicle teleported or spawned below the floor is flung upward when it wakes, by a force that grows with depth. \[C, CHIMVEH, C20BSP; community reverse engineering, unreviewed for CHIMVEH\]
- Halo 2 and 3: `ai_teleport_to_starting_location_if_outside_bsp` returns actors “outside the world”, and Reach renames it to a spawn-point version. Halo 3’s `ai_bring_forward` teleports a mission-critical character to the current encounter when it is beyond a range from a player. \[C, C20HSDOCX\]
- Halo 2: multiplayer objectives return home below a global reset height that a scenario can override, set so they “don’t fall forever”, which implies Halo 2 levels can let things fall with no floor. \[O, H2RESET; C, ASMTAGS\]
- Halo 3 Forge: items pushed past the map boundary are nearly always deleted on release; invisible ceilings over whole maps are common, and some walls block from both sides. \[C, HPWALL; player observation\]

**Size, giants and moving surfaces.**

- Halo 2: one sector mesh per BSP, generated from collision; faces over 45° are dropped. No sector stores clearance per character size. \[C, C20H2PATH, ASMTAGS; community reverse engineering\]
- Halo 2 and 3: each character has a pathfinding radius, and vehicles a separate one, plus a separate destination radius. The vehicle field help gives the destination radius the meaning “distance at which a goal counts as reached” and limits the pathfinding radius to ground vehicles, so the pathfinding radius is probably body clearance and the script help seems to mislabel it (inferred). Halo CE actors already have a pathfinding radius in world units, and Halo CE vehicles one for keeping clear of pathfinding spheres. \[C, ASMCHAR, C20HSDOCX, C20ACTOR, C20VEH; community reverse engineering\]
- Halo 2 and 3: every object has an AI size (default, tiny, small, medium, large, huge or immobile), and each character sets a smallest and largest size it leaps, a size it ignores and a size it smashes. A Hunter ignores a crate because small obstacles are left out of planning and handled on contact. \[C, ASMTAGS; O, H2AI; community reverse engineering\]
- Halo 2 and 3: jump heights are global classes from a step to a tower, and a character names its class; Halo 3 hints can require one. \[C, ASMTAGS, C20H3PATH; community reverse engineering\]
- Halo 2: the Scarab was a machine with no animations, moved by interpolating positions, and not really simulated. Halo 3’s is AI-driven, walks the level, and can be ridden while moving. \[O, H2MACH; P, BNG08\]
- Halo 3: a giant is its own object type, a kind of unit. It walks inside designer-drawn sector polygons joined by rails, not the baked mesh, in a zone flagged for giants. \[C, ASMTAGS, C20SCARAB, C20H3PATH; community reverse engineering\]
- Halo 3: the Scarab keeps to a fighting range, backing up or chasing, and leg damage makes it kneel so it can be boarded. \[C, ASMCHAR, HPSCARAB; community reverse engineering\]
- Halo 2: reference frames let AI run on a moving Scarab. Sectors move with their object, paths are searched and cached in the object’s space, and every stored point carries a frame index. Halo CE cannot path in moving frames. \[S, H2SPACE; C, C20AI\]
- Halo 2 and 3: firing positions, areas and points carry a frame index, so positions on a machine move with it. Machines choose a pathfinding policy of discs, sectors, cut-out or none; scenery chooses cut-out, static, dynamic or none; a placement can override either. \[C, ASMTAGS, C20H2ENC, C20H2PATH; O, H2MACH, H2PFPOL; community reverse engineering\]
- Halo 3: AI drive vehicles almost as they move on foot, checking a planned turn for collisions. Vehicle tuning gives turning radii and a cap on vehicles charging at once. \[P, FILMS; C, ASMCHAR; community reverse engineering\]
- Halo 2: when a Hunter’s partner dies, players report the survivor chasing with melee only. No pairing field was found in the tags, and none exists in Halo CE either. \[C, HPHUNTER, ASMCHAR, C20ACTOR, C20AV; player observation\] Halo 2’s general “last man berserk” rule, which fires when every ally of the actor’s type in its area has died, would explain it (inferred). \[O, H2BEH\]

**Obstacles and big units (Halo 2 and 3).**

- Every object type has an AI properties block: flags for destroyable cover, pathfinding ignored when dead and dynamic cover, an AI type name used for dialogue, an AI size and a leap-jump speed class. Halo 3 adds “non flight-blocking”, “dynamic cover from centre” and “has corner markers”. \[C, ASMTAGS; community reverse engineering\]
- Pathfinding spheres belong to a collision node and carry three flags: remains when open, vehicle only, and with sectors. \[C, ASMTAGS; community reverse engineering\]
- Isla: an object’s volume is approximated by its pathfinding spheres, projected onto the AI’s ground plane as discs at path time, and they only bend the smoothed path. Size, leap speed and destructibility are the object’s own properties, and size decides smashing. \[S, H2SPACE\]
- Low-threshold obstacle strategies are left out of planning and handled on contact: trample, smash (a flagged physics object is knocked aside), vault (needs markers) and leap. High-threshold ones are a last resort: destroy (only with that behaviour on, and only if the obstacle alone blocks the goal), knock, mount and hoist. \[O, H2AI\] Halo 2’s outline says trampling may damage what is stepped on, and a Hunter will not try to avoid a Covenant crate but smashes it aside. \[O, H2AI\]
- Crates and other props carry AI hints as markers on their model: bunker (hide behind and shoot over), left and right corners, and vault, mount and hoist at crouch or stand heights. Debug views draw active hints and all hints. \[C, C20H2PATH, C20H3PATH\]
- Related behaviours use the same objects: destroy cover, mount cover, hoist or knock to uncover, knock to make cover, and knock an object onto a target. \[O, H2AI\]
- Characters enable vault (step, crouch), mount (step, crouch, stand) and hoist (crouch, stand). The globals set height ranges for each, and the deepest drop allowed for each jump class. \[C, ASMCHAR, ASMTAGS; community reverse engineering\]
- Halo 2 debug views show the path pipeline: raw path, smoothed path, then a path avoided around avoidance obstacles. Command scripts can switch obstacle avoidance off for an actor. \[C, C20HSDOCX\]
- No per-size clearance was found. Halo 2 sectors and links carry no clearance value; sector flags cover walkable, breakable, mobile, floor, ceiling, wall, crouchable, step and interior, and links can be threshold, ledge, leanable or wall base. \[C, ASMTAGS; community reverse engineering\]

**Reference frames and machines in pathfinding (Halo 2 and 3).**

- Each BSP’s pathfinding data lists pathfindable objects, each with a mobile flag and a range of sectors. Each node holds a reference-frame index and the axis and sign for its 2D lookup tree. A placed machine stores which BSP and which entry are its own. \[C, ASMTAGS; community reverse engineering\]
- A firing position placed on a machine, such as a gondola or light bridge, takes that machine’s frame automatically. Squad starting locations, script points and placed hints carry a frame too, so squads can start on a machine. \[C, C20H2ENC, ASMTAGS; community reverse engineering\]
- Isla lists what needed a frame: sectors, firing positions, script points, target locations, last-seen locations and burst targets. A\* runs in local space except across frame boundaries, and AI must get off surfaces that cannot be pathfound. \[S, H2SPACE\]
- The Halo 2 design note plans an elevator link as walk to a point, face, press a button, wait for the lift, step on, wait to arrive and walk off. It says moving level pieces would become pathfindable later. \[O, H2PATH, H2AI\]
- Policies: dynamic includes all the object’s surfaces and is used for machines; static stitches it into the mesh; cut-out removes it; none ignores it. In Halo 3, scenery defaults to cut-out and crates to dynamic, and moving vehicles and bipeds are always dynamic. \[C, C20H2PATH, C20H3PATH\]
- Halo 3 firing positions have a mobile flag, and areas a manual reference-frame flag and index. \[C, ASMTAGS, C20H3PATH; community reverse engineering\]

**The Scarab (Halo 2 and 3).**

- Halo 2: its movement was scripted. It was almost immune to damage, with breakable parts limited to turrets that break to melee and a grate underneath, and it is destroyed only in a cutscene. \[C, HPPROTOS\]
- Halo 2: on Metropolis it walks over the player, and standing under a foot as it climbs kills. Players board by jumping from a walkway onto its upper deck. \[C, HPMETRO; player observation\]
- Halo 3: a Scarab that stomps a Warthog turns it physical and blows it up. \[P, BNG08\]
- Halo 3: the giant tag is a unit with seats. It adds acceleration and deceleration times and a minimum speed scale. Foot placement has an elevation change rate and a limit on how far a leg reaches up or down; an ankle IK scale lowers the ankles. \[C, ASMTAGS; community reverse engineering\]
- Halo 3: kneeling (“buckling”) has lower and raise times with ease curves, a pause time per difficulty, and an optional gravity scale in place of the lowering curve. A grid search around a marker fits the body to the ground within pitch and roll limits. Scripts read the buckle amount from 0 to 1. \[C, ASMTAGS, C20HSC3; community reverse engineering\]
- Halo 3: a placed giant has body vitality, unit flags, a pathfinding policy and pathfinding references, like a machine, and a squad starting location can name one. \[C, ASMTAGS; community reverse engineering\]
- Halo 3: the character’s Scarab block adds an anticipated-aim band, inside which it blends toward its predicted facing, and a snap-forward angle, inside which it just walks forward. Debug switches cover hunting the player within a radius band, foot and ankle control, and forcing a buckle, crouch or death. \[C, ASMCHAR, C20HSDOCX; community reverse engineering\]
- Halo 3: a Scarab uses infantry areas plus giant hints. Its side guns are separate turret vehicles; a script loads gunners into each turret’s `turret_g` seat with the magic-load function, getting each turret from the Scarab by index. \[C, C20H3PATH, C20SCARAB\]

**Guidance.**

- Generate navigation with Recast: rasterise level triangles into a voxel heightfield, filter out spans a character cannot stand on, partition the remainder into regions, and extract polygons. Use Detour for path queries and tiled meshes. \[D, RECAST\]
- Represent jumps, climbs and lifts as off-mesh links that carry a small action sequence, following the Halo 2 design. \[D\]
- Handle moving props by avoidance, as Halo 2 did: small ones are left out of planning and steered around, smashed or vaulted on contact, and sit outside the baked sectors. Ring never cuts or rebuilds the baked mesh at runtime (constitution, Part IV), so a resting crate stays a dynamic obstacle and is never stitched in. \[D\]
- Use a modern bounding-volume hierarchy for collision in place of a binary space partition, unless import-time convex decomposition is needed for another reason. \[D\]
- Write down a machine’s crush rule, how long it may be blocked and what damage it deals, since Halo’s is undocumented. \[D\]
- Give every object a location in the block: the level cell it is in and the last valid cell, updated after it moves, as Halo CE’s camera keeps both, so no system is left without a cell when something leaves the level. Ptah brushes are convex solids, so “inside the level” is a point-in-brush test for solid plus a point-in-cell test for open space, and Tool can bake cells, from authored portals or automatically, into the `structure` tag. \[D\]
- Use the cells for more than drawing, as Halo CE did: as the broadphase for `RayCaster` and movement queries (objects linked to the cells a ray visits), for activation (a cell is active while any player’s cell, or the scripted activation point’s, sees it), and for effect culling, which is presentation and must never change simulation state. This joins the rendering guidance on reusing cells for activation from every player’s position. \[D\]
- Ring’s levels are not sealed by construction the way Halo CE’s were, so nothing can rely on a closed shell to catch what falls. Give each level an explicit kill floor in the `structure` or scenario tag: below it players die, other bipeds, items, projectiles and vehicles are deleted, and objectives return home as Halo 2’s reset height does. Keep Halo CE’s in-air fall death as it is. \[D\]
- Copy Halo CE’s small push-out rules, which keep positions valid by construction: the projectile “keep location valid” nudge (1/4096 along the normal, then step back), drops traced from the eye and deleted if outside, vehicles created raised by half their bounding radius, exit and spawn spots that must be inside the level and pass a bounded pill fix-out, and the vehicle penetration freeze as a last resort. Jolt resolves body against body; these rules cover `RayCaster` paths and placements, which Jolt never sees. \[D\]
- Keep design barriers out of the geometry, as Halo 3’s `structure_design` did: named soft walls, soft kill and slip pieces, reimported without touching the level, with their enable flags and per-kind ignore flags in the block and a RingScript verb like `soft_ceiling_enable` to switch them. Prefer soft walls to soft ceilings, as Bungie advised. Reach’s kill and safe volumes, each hard or soft with a players-only flag, are a small and complete vocabulary for scenario volumes. \[D\]
- Let a trigger volume optionally hang off an object and node, as in Halo 2 and 3. It fits Ring’s rule that every stored position carries a reference frame, and costs one frame index on the volume. \[D\]
- When levels come in several chunks, follow Halo 3: seams named in pairs with identical triangulation, a seam list compiled once, and the navmesh joined across seams by explicit seam links, with nothing cut or merged at runtime. \[D\]
- To inform the parked face-marking decision without deciding it: Halo CE used name symbols for every face flag; Halo 3 kept symbols but made barriers named materials (`+soft_ceiling:name`) and slip a per-material flag, checked per face against 35° with too-shallow faces reported by Tool; Reach replaced symbols with per-face modes and sides in the exporter. Whichever route Ring takes, the imported `structure` tag can store flags rather than symbols: see-through (Halo’s two-sided, which its sight traces skip), player clip (Halo’s invisible), climbable, breakable, render-only and collision-only. Breakable can wait. \[D\]
- Player clip falls out of Ring’s split: such faces go into Jolt’s static level body for movement and never into the `RayCaster` mesh, so shots, sight and explosions pass. Decide on purpose whether loose objects in Jolt collide with it: Halo CE let items fall through, while Reach added an “item blocker” group. A fixed, engine-defined list of collision groups mapped to Jolt object layers fits Law 4. \[D\]

## Physics and collision

Halo CE used physics code written by Bungie, and every later game used Havok. Across both, an object carries several collision representations and each kind of test picks the one it needs.

**Halo CE: the in-house engine.**

- Halo CE is the only game in the series on Bungie’s own physics. It simulates characters, items, projectiles and particle systems. \[C, C20PHYSENG, HPHYS\]
- A character moves as a capsule. \[C, C20BIPED\]
- A vehicle is a set of spherical mass points, each with mass, friction and optional powered thrust or anti-gravity. The points are authored as markers on the model’s bones. \[C, C20PHYS\]
- Powered points have slope thresholds that decide how steep a surface can be before they stop pushing. \[C, C20PHYS\]
- A vehicle’s inertia is stored with the physics definition, alongside ground, water and air friction. \[C, C20PHYS\]
- Mass points ignore ordinary animation but follow suspension bones, with travel limits set by the animation data. \[C, C20PHYS\]
- Every solid object also has a detailed collision model. \[C, C20COLL\]

**Mass points in more detail (Halo CE).**

- The physics tag has a radius, moment scale, mass, centre of mass, density, gravity scale, ground, water and air friction, ground depth and damping, two ground-normal thresholds, water depth and density, up to 32 powered mass points and up to 32 mass points. \[C, C20PHYS\]
- Authors give a total mass and density and a relative value for each point. Each point’s mass, the centre of mass and the inertia (each point a solid sphere about the centre, scaled by the moment scale) are derived when the map is built. A moment scale of zero breaks the original tool. \[C, INVADER, INVPHYS\]
- A mass point has a model node, position, forward and up vectors, radius, relative mass and density, a friction type (point, forward, left or up) with parallel and perpendicular friction scales, and an optional powered point. \[C, C20PHYS\]
- A powered mass point has flags for ground, water and air friction, water and air lift, thrust and anti-gravity, plus anti-gravity strength, offset, height and damping. Several mass points can share one. \[C, C20PHYS\]
- The higher ground-normal threshold is the slope beyond which powered points stop pushing; set loosely enough, with high friction, vehicles climb walls. \[C, C20PHYS, C20VEHG\]
- c20 gives the Warthog’s ground friction as about 0.23, and its ground-normal thresholds as about 0.7 (k1, where powered points stop) and 0.5 (k0, a lower bound below which they fade out); values near 1 and −1 allow wall climbing. Vehicles cannot collide with light fixtures; neither can any unit, while projectiles and falling items hit them. \[C, C20PHYS, C20VEHG, C20PHYSENG, C20LIFI, C20SSCEN\] c20’s physics page says vehicles cannot move below about −4,950 world units, but its BSP page and the community vehicle spec put a hard floor at −256, where mass points that find no surface measure their depth; the two are unresolved. \[C, C20PHYSENG, C20BSP, CHIMVEH; community reverse engineering, unreviewed for CHIMVEH\]
- Mass points are built from specially named markers on the model. Up to 8 suspension entries in the animation tag each scrub an animation by one mass point’s ground depth. \[C, C20PHYS, C20ANIM\]
- How these fields become forces is not documented. \[open question\]

**Which test uses which representation (Halo CE).**

| Interaction | Representation used | Label |
| --- | --- | --- |
| Vehicle against level, scenery, machines or another vehicle | Mass points | C (C20PHYS) |
| Character against level, objects or another character | Movement capsule | C (C20BIPED) |
| Projectile, character or particle hitting a vehicle | The vehicle’s detailed collision model | C (C20PHYSENG) |
| Projectile hitting a character | The character’s detailed collision model | C (C20BIPED) |
| AI steering around an object | Spheres that approximate its shape | C (C20COLL) |

- Because vehicles collide through a few spheres, vehicle impacts are bouncy and a vehicle can lodge in thin level geometry. \[C, C20PHYS\]

**What each test hits (Halo CE).** From community specs read from one build and not checked in play; community reverse engineering, unreviewed. \[C, CHIMCOLL, CHIMPROJ, CHIMOBJ, CHIMCE, CHIMFX, CHIMVEH, CHIMSND\]

- A ray test takes a set of flags. The level part honours five: front-facing, back-facing, ignore two-sided, ignore invisible and ignore breakable; others add water, object types, and keeping the end point inside the level. If neither facing is asked for, both are used. Debug builds expose the same set, plus every object type, “skip passthrough bipeds” and a flag that tests a vehicle’s physics spheres in place of its collision model. \[C, C20HSC\]
- A broken breakable surface is skipped by every query, and no caller sets “ignore breakable”. Sphere and pill queries, which move bipeds and vehicles, ignore the two-sided and invisible flags, so every surface blocks movement.
- Per caller (blank where the spec is silent):

| Caller | Level faces | Invisible (`*`) | Two-sided (`%` `#`) | Water | Objects tested |
| --- | --- | --- | --- | --- | --- |
| Projectile, each tick | front only | passes | hits | yes | every type through its collision model; not invisible objects or the shooter’s root parent; dead bipeds still hit |
| Line-of-sight query | front only | passes | passes | | |
| Biped and vehicle movement | all | blocks | blocks | | the level, and objects in the clusters touched |
| Falling item | front only | passes | hits | yes | bipeds, vehicles, garbage, projectiles, scenery, machines, controls, light fixtures; not weapons or equipment |
| Area-damage visibility | front only | | | no | vehicles, scenery and machines |
| Sound obstruction, camera to source | front only | | | yes | the level, scenery, machines and other objects |
| Third-person camera pull-in | front only | | | yes, unless under water | scenery only |
| Ghost hover | the level | | | no | scenery and machines, not vehicles |
| Aim convergence, 128 WU from the camera | front only | passes | hits | yes, fog planes too | every type but the shooter and invisible objects |
| Player melee probes | as for projectiles | | | | as for projectiles, minus the attacker |
| Footstep probe, 0.15 up to 0.3 down from the foot marker | the level | | | by depth | objects |

- So player clip stops players, AI bipeds and vehicles, while bullets, grenades and, by the item trace, dropped weapons pass through it (the last inferred).
- Within one trace the level is tested first, then the water plane in the cluster of the last leaf, then the objects in every cluster visited; the nearest hit wins. A projectile with a radius that hits nothing makes two more traces against objects only, offset sideways by its radius.
- Overpenetrating a level surface becomes attaching or detonating, so a bullet passes glass or leaves only when they are objects; a level window stops it until the window breaks (inferred from the response rules).
- An impact on a breakable level surface sends the impact damage to it, and area damage also hurts breakable surfaces nearby. \[C, CHIMPROJ, CHIMCE; community reverse engineering, unreviewed\]
- Area damage considers up to 64 objects whose bounding sphere meets the cutoff radius, measuring distance to the sphere’s centre (a biped’s pelvis), not the surface. When the damage effect’s core radius is above 0.0001, a unit gets four probes: each runs from the epicentre out by the core radius in one of two directions at right angles to the line to the unit, then to the unit’s centre, and any clear second leg means a hit. Any other object needs one clear ray. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- Those rays test front-facing level faces plus vehicles, scenery and machines, so bipeds and items shield nobody. Hidden objects are never damaged. Area damage carries no node, region or material, so the target’s “indirect” material applies, and a collision model can pass it on to its children. \[C, CHIMPROJ; community reverse engineering, unreviewed\]
- AI sight: by the spec, the line-of-sight query skips two-sided and invisible surfaces, so AI would see through `%` and `#` glass and grates that stop bullets, broken or not; which systems call it is not stated, and the spec asks for a play test. Community testing finds that Halo 3 AI cannot see through glass or shield walls, and no Halo 3 tag field explains the change. \[C, CHIMCOLL, C20H3AI, ASMCHAR; community reverse engineering, unreviewed for CHIMCOLL\]

**Detailed collision models (Halo CE).** \[C, C20COLL\]

- They use the same structure as level collision: a tree of splitting planes, with surfaces grouped at the leaves.
- They are coarser than the render mesh, and are tested only inside the object’s bounding radius.
- Each piece follows one bone rigidly. There is no skinning.
- A surface carries a material and one byte of flags with four bits: two-sided, invisible (player clip), climbable and breakable. Halo 2 adds invalid and conveyor, Halo 3 slip and Reach “plane negated”. Object collision models ignore broken state, so only level surfaces break. \[C, C20COLL, ASMTAGS, CHIMCOLL; community reverse engineering for ASMTAGS; community reverse engineering, unreviewed for CHIMCOLL\]
- Scenery collision models also cast shadows in the lightmap bake.

**Limits and artefacts (Halo CE).**

- The playable world extends about 5,000 units from the origin in each direction, and 32-bit float precision degrades far from it. \[C, BSPEXP\]
- Gravity can be scaled from the console, but the change is not synchronised over the network. \[C, C20PHYSENG\]
- Level import can leave phantom collision: invisible surfaces that affect vehicles and projectiles more than players, because those are tested differently. \[C, C20PHYSENG\]
- The tool has an option that removes phantom collision at the cost of about 23% more collision data, and it can fail on dense levels. \[C, C20TOOL\]
- Debug globals draw the ray and volume tests made against the level and objects. \[C, C20PHYSENG\]

**Push-out and not getting stuck (Halo CE).** From community specs; community reverse engineering, unreviewed, unless marked.

- Vehicles have a “penetration freeze”. After integrating, up to 4 passes sweep each mass point’s centre from its old position to its new one against the level, scenery and machines. On a hit, the velocity into the surface and all angular velocity are scaled by the share of travel allowed, backed off 1/128 unit, and the pose is worked out again; if the fourth pass still hits, the vehicle does not move that tick but keeps the reduced velocities. \[C, CHIMVEH\] The debug global `debug_physics_disable_penetration_freeze` confirms the mechanism exists. \[C, C20HSC\]
- A vehicle is created raised by half its bounding radius, 0.55 units for the Warthog, and falls onto its springs, so it never starts in the ground. \[C, CHIMVEH\]
- Only player bipeds move as pills; others move as one sphere. The mover meets other units through their collision models, so a player can stand on another unit. A living biped collides with every living biped except the infection form, which is flagged to pass through bipeds, and movement skips dead bipeds, so the living walk through corpses and vehicles neither hit nor push them. \[C, CHIMCE, CHIMHS\]
- A vehicle that hits a biped pushes it, then fixes the biped’s pill out of the vehicle’s collision model; if that fails, or the speed test does, the biped takes the splatter damage. Exit spots must be inside the level and “fixable out of the level within twice the pill radius”, so a bounded push-out for pills exists. \[C, CHIMVEH\]
- An item that bounces is placed at the hit point, or 0.05 units out along the normal if that point tests solid. An item resting on an object is placed again each tick in that object’s frame, so it rides machines, and falls again if the object goes or the breakable surface under it breaks. \[C, CHIMOBJ\]
- With biped collision switched off for debugging, a crouched biped is still kept crouched under or inside a collidable surface. \[C, C20HSC\]

**Halo 2 onward: Havok.**

- Havok has been the physics engine from Halo 2 on. \[C, HPHYS; P, TECH2\]
- An object’s physics model is a separate definition from its collision model and its render model. \[P, TECH2\]
- Havok did not fit the engine’s memory or determinism rules. It needed a reserve with overflow tiers, most of its state lived outside game state, and that state was rebuilt on every load and save. The memory section has the detail. \[P, NOTES2\]
- A physics model is a set of rigid bodies, one per bone it drives, each built from one or more simple shapes. Constraints between bodies limit ragdoll joints. \[C, PHMO\]
- Bodies have a motion type. Setting every body to fixed makes an object immovable. \[C, PHMO\]
- Trigger volumes, called phantoms after the Havok term, apply effects to objects inside them and drive lifts and launchers. Flags exclude chosen object types. \[C, PHMO\]
- Halo 2 added a prop type for passive, physically simulated objects that can be pushed around. \[O, H2CRATE\]
- Movable props created new pathfinding problems for AI. \[S, AIRETRO\]
- In Reach multiplayer, ragdolls are synchronised only at death and then run locally. \[S, NETR-B\]
- Reach’s GPU particles collide against the depth buffer. That is presentation only and never feeds the simulation. \[S, RTRBLOG\]
- In Halo 3 the physics model handles collision with the level and most collision with players, and vehicles and crates must have one; the collision model handles projectiles. Scenery may use its collision model in place of a physics model so players still bump into it. Physics shapes must be convex, and a physics model with no material crashes the import. \[C, C20H3PHYS\]
- Rigid-body flags include “only collide with environment”, “does not interact with environment”, “infinite inertia tensor” (never rotates) and “can use MOPPs”, Havok’s mesh structure, described as made for “the behemoth” and dangerous elsewhere, so other bodies are convex shapes. A Halo 2 vehicle’s radius is taken from its Havok convex shape. \[C, ASMTAGS; community reverse engineering\]
- Bungie named what made Havok’s memory within one step unpredictable: objects in the same place, complex collisions of several bodies, and large new simulation islands; more than 10 MB in one step would crash, which they never saw. Halo 2 to Reach have a script call that tears down and rebuilds all Havok memory. \[P, NOTES2; C, C20HSC2, C20HSC3, C20HSCR\]
- Bungie’s physics engineer Eamon McKenzie called Havok a cornerstone tool of Halo 3, in a vendor announcement with no technical detail. \[P, MCVHAVOK\]

**Collision filtering from Halo 2 to Reach.** From Assembly’s field lists; community reverse engineering. \[C, ASMTAGS\]

- A Halo 3 or Reach physics model’s materials carry a collision group that overrides the model’s and body’s default; the “proxy” group field is marked unused. Halo 3 groups named so far: everything, environment default, environment only, small crate, machine and early mover machine; its proxy list adds crate, only collide with environment, expensive plant, small expensive plant and behemoth.
- Reach’s groups are everything, environment default and environment only; small, ordinary and huge crate; item; projectile; machine and early mover machine; creature; biped and dead biped; ragdoll and super-collidable ragdoll; vehicle; decal; Forge dynamic scenery, small expensive plant and tech-art custom. Its proxy list adds item blocker, ignore environment and huge vehicle.
- Reach’s globals reference a `havok_collision_filter` tag listing up to about 27 groups, each with a 32-bit mask of the groups it collides with, compiled into a lookup table, plus runtime hooks for bodies, shape collections and rays. Reach rigid bodies also carry a group mask, and a Reach physics material can force collision with the player whatever its group, or suppress effects.
- Halo 3 objects can be flagged “damage not blocked by obstructions”, so area damage on them skips the obstruction test, and Reach damage effects can skip it too. Halo 3 instanced level geometry can be flagged not to block area damage, so from Halo 3 the level and its instances block explosions by default (inferred). Halo 2’s only crate flag is “does not block area of effect”, so a crate blocks explosions by default.
- Halo 3’s “does not collide with camera” means the flying observer camera. Reach objects can force the camera to collide with them or not, and small “sweetener” objects do not by default.
- Halo 2 and 3 portals keep the flags “AI can’t hear through this” and “no one can hear through this”.
- Debug ray flags in Halo 2, 3 and Reach add filters for crates, creatures, sound scenery and garbage (Halo 3 adds giants, effect scenery and terminals), instanced geometry, and ignoring child objects, non-pathfindable objects, cinematic objects, dead bipeds and passthrough bipeds, plus “allow early out”; Reach adds switches for new and for costlier sound-obstruction collision. \[C, C20HSGX\]
- Halo 2 physics models show no collision-group field, so how Halo 2 filtered Havok collisions is unknown.

**Characters against geometry from Halo 2 to Reach.** From Assembly’s field lists unless marked; community reverse engineering. \[C, ASMTAGS\]

- Each biped keeps one physics block: flags, a standing and a crouching height, a radius, a mass, and a living and a dead global material. Its flags are centred at origin, spherical shape, use player physics, climb any surface, flying, not physical and dead character collision group; Halo 3 adds “suppress ground planes on bipeds”, Reach “physical ragdoll” and “do not resize dead spheres”.
- The block also lists pills, which Halo 2 calls capsules (a radius, a bottom point and a top point), spheres and dead spheres, each with friction, restitution, mass and a collision group. No shipped size was found in a source we may use.
- No step-height field exists on Halo 2, 3 or Reach bipeds or in the globals’ player block; the globals’ step, crouch and stand heights are AI jump and vault classes.
- Ground fields from Halo 2: a maximum slope angle, uphill and downhill falloff and cutoff angles and speed scales, with their sines and cosines stored ahead of time. Halo 3 adds a climb inflection angle, an airborne reaction time scale, a ground adhesion velocity scale (how hard the body is pushed back onto its ground plane; −1 locks it there) and a gravity scale. Reach adds a per-biped airborne acceleration scale on the globals’ maximum; Halo 3’s globals keep Halo CE’s walk, run, sneak and airborne acceleration and add a gravity scale.
- Halo 2 and 3 bipeds list contact points, markers where the body meets the ground. Halo 3’s ground fitting is presentation: root reaction to slope, how far the root may drop, leaning, foot roll and pitch limits and pivoting on a foot. Reach’s ground fitting can also ray-cast vehicles, marked slow, and can allow feet below grade, so feet normally lock to the level only.
- Halo 2 bipeds have a “passes through other bipeds” flag; Halo 3 leaves the bit unnamed and Reach reuses it for “has physical rigid bodies when alive”.
- Halo 2 adds “dead bipeds can’t localize” and Halo 3 an early-mover bounding box per node; Halo 3 phantom volumes can localize physics. Read with the early-mover flags (see Activation), an early mover appears to update first and carry what is on or in it in its own frame (inferred from names and help only).
- Halo 2, 3 and Reach machines keep the elevator flag, but in Halo 2 and 3 its help speaks only of lighting, so riding probably does not depend on it there (inferred).
- Players report riding: in Halo 2, players who jump onto a Phantom or Pelican are carried as it leaves and fall off once it speeds up; in Halo 3, players inside a Phantom ride it and are thrown to the back as it leaves, and Pelican bays carry players; in Reach, a player in armour lock on a Pelican is carried off the map. In Halo 3 and ODST one player can crouch on another’s head and be lifted, so bipeds stand on bipeds. \[C, HPPHRIDE, HPPELRIDE, HPPELICAN, HPELEV; player observation\]
- Halo 3 stops simulating an object that has not moved for a few seconds, players and AI included, until something shoots, touches, damages or destroys it, or it moves itself. So a player standing still on a Forge object that is deleted floats, and Brutes spawned in mid-air on The Covenant stayed there; a Bungie Forge guide counts moving, picking up or destroying as disturbing. Players also report movable objects jolting near a player every few seconds in Halo 3 multiplayer only. \[C, HPFLOAT, HPH3ENG, HPBUMP; player observation\]
- Halo 3 slip is a flag on a material, checked per face: only faces steeper than 35° slip, so a whole slope can be flagged. Bipeds cannot form ground planes on them and vehicles cannot drive them. Slip faces may also come from `+slip_surface:name` planes in the design file, added without rebaking. A player wedged between slip faces can stick, especially in a vehicle, and non-slip rocks among them let players climb, so the guide says to make those render-only, slippery too, or covered by a soft ceiling. A debug view colours flagged edges green when they slip and red when too shallow. The biped’s own maximum slope stays beside it, so slip is a tool for sealing steep terrain, not the walkable limit. \[O, H3SLIP; C, ASMTAGS; community reverse engineering for ASMTAGS\]
- Halo 2 on the original Xbox has “super bounces”: a player stuck crouched under a low barrier jumps onto a seam between level faces, sinks into it, and is pushed out by a very large force that carries on as momentum. Halopedia says which bounces work depends on frame rate, some failing at PAL 50 Hz, and the PC version lost them. An MCC tool brings them back by lowering Halo 2 Classic from 60 to 30 ticks a second; its author’s explanation, unconfirmed, is that at 30 a player sinks far enough between checks. \[C, HPSUPERB, MCCBOUNCE; player observation\]

**Vehicles against geometry from Halo 2 to Reach.** From Assembly’s field lists unless marked; community reverse engineering. \[C, ASMTAGS\]

- Halo 2 vehicles pick one physics type: human tank, jeep, boat or plane, alien scout or fighter, or turret. Halo 3 gives each type its own block and adds mantis, VTOL, chopper and guardian; Reach adds a “wolverine” type and a boat engine for the jeep.
- Ground contact is friction points and anti-gravity points, placed by markers. A friction point has a share of the mass, a radius and a radius once its tyre is gone, a type (point or forward), flags for powered, front and rear turning, handbrake and destroyable, moving and handbrake friction, and a material; Reach adds “AI force rear turning”. Halo 3 and Reach add extra ray casts per side of a tyre, so tyres are ray-cast suspension, and Reach adds “has suspension” and “friction points test only environment”.
- An anti-gravity point has strength, offset, height, damping, the two ground-normal limits k1 and k0 from Halo CE, a radius and per-damage-state errors; Reach splits damping into compression and extension and adds “only active on water”.
- Ground fields: friction, depth, damping and moving friction for friction-based vehicles; two maximum slopes, the second greater; bank lift per world unit for anti-gravity; a gravity scale. Halo 2’s globals scale grip by surface material. Halo 3 adds a maximum normal-force contribution, default 3, which keeps the physics stable when a vehicle is thrown against a surface.
- Halo 3 tanks, jeeps and choppers have an engine with gears and torque curves, and tanks and jeeps a “gravity adjust” that limits sliding down slopes. Halo 3 and Reach add a “huge vehicle physics group” flag and a wheelie hack; Halo 2 keeps Halo CE’s flags for which inputs wake the physics, and Halo 3 drops them.
- Reach vehicles have a physics iteration count per frame, default 1, and update friction points every other tick by default for a local player and every fourth for AI or remote drivers, from 1 to 8; Halo 3 sets the same in seconds, with a distance past which a point must update anyway. A Halo 2 script call swaps a vehicle’s physics for a fake hover. \[C, ASMTAGS; O, H2HS; community reverse engineering for ASMTAGS\]
- Collision damage: Halo 2’s globals hold game and absolute acceleration ranges with scales. Halo 3 moves it into a collision-damage tag, a default named in the globals with a per-object override, holding apply and recoil scales and acceleration ranges mapped to damage scales; objects can be flagged to cause none, and a script sets an object’s armour against it. Reach splits game from absolute damage, each with a minimum speed, a curve over acceleration, a scale and a friendly scale, adds “brittle collision damage” on machines, and Halo 3 and Reach units a boost collision damage. \[C, ASMTAGS, C20HSC3; community reverse engineering for ASMTAGS\]

**Breakable surfaces.** Halo CE facts from the CHIM keys are community reverse engineering, unreviewed.

- Halo CE: a level holds up to 256 breakable surfaces, each a centre, a radius and one collision surface index; the limit comes from the 8-bit index each collision surface stores. Each render material also stores a breakable surface index or −1, and one that has an index draws only while that surface is intact (two on Prisoner). Tool’s `structure-breakable-surfaces` rebuilds only this data. \[C, C20BSP, C20COLL, C20TOOL, CHIMBSP; community reverse engineering, unreviewed for CHIMBSP\]
- Halo CE: 1,488 collision surfaces on the disc are two-sided and breakable. In multiplayer only Prisoner has any, 8, so the campaign has breakable glass even though some wikis list Halo CE as having none. \[C, CHIMCOLL; community reverse engineering, unreviewed\]
- Halo CE: a breakable surface takes its health from its material in the globals (see Surface materials). It starts at 1.0, and each hit takes off the damage roll times the damage effect’s modifier for that material, divided by the material’s maximum vitality. At 0 or below it breaks: it stops colliding, and the material’s sound and particles play. With glass at 10, any hit of 10 or more after the glass modifier breaks a pane at once. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo CE: a projectile’s impact, area damage from a nearby explosion, and a melee that strikes the level with no object hit all damage breakable surfaces. How near an explosion must be is not stated; the stored centre and radius are probably what is tested (inferred). \[C, CHIMPROJ, CHIMCE; community reverse engineering, unreviewed\]
- Halo CE: each damage effect’s “breaking effect” fields throw the shards: shards within a forward radius are pushed along the damage direction at a speed full at the epicentre and falling to 0 at that radius, shaped by an exponent, and a matching outward speed, radius and exponent push them away from the epicentre. The fields exist in Halo CE; the reading comes from Halo 3’s field help. \[C, C20DMG, ASMTAGS; community reverse engineering for ASMTAGS\]
- Halo CE: the broken state is one bit per breakable surface of the loaded level, all set when the level loads and cleared when a surface breaks; every query skips a breakable surface whose bit is cleared. A resting item over a surface that breaks gets one tick of gravity and falls, and touching a breakable surface keeps a biped’s tick or a vehicle’s mass point “volatile”, which stops it sleeping. \[C, CHIMCOLL, CHIMOBJ, CHIMCE, CHIMVEH; community reverse engineering, unreviewed\]
- Halo CE: no source says whether the bits and each surface’s vitality are written into a checkpoint; they sit outside the published game-state limits table, though a checkpoint is a copy of game state (inferred). Decals never wrap onto or past a breakable surface, even after it breaks. \[C, C20STATE, C20DECAL\]
- Halo CE: a debug global turns off the shatter effect so broken surfaces simply vanish. `breakable_surfaces_enable` makes every breakable surface unbreakable or breakable again, and `breakable_surfaces_reset` restores every one; both exist unchanged to Reach, and Halo 3’s network notes mark only the first as network-safe. Debug collision flags in every game include “ignore breakable surfaces”. \[C, C20HSC, C20HSC2, C20HSC3, C20HSCR, C20HSGX\]
- Bungie, March 2001: projectiles and other non-biped objects now collided properly with two-sided surfaces such as glass. July 2001: a vehicle resting on glass now fell when the glass was shot out. April 2004: a programmer was making features such as breakable glass work over the network for Halo 2. \[P, BWU010316, BWU010706, BWU040423\]
- From Halo 2, a breakable surface is its own tag referenced from a global material, so breakability still belongs to the material. Halo 3’s holds a maximum vitality, an effect, a sound, particle effects with a density, and a crack and a hole bitmap, which suggest glass shows cracks and holes (inferred; no source says how). Reach keeps the effect, sound and bitmaps. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 level materials carry an 8-bit breakable surface index, and Halo 3 and Reach collision surfaces a breakable-surface set and an index within it. The level adds 256-bit sets, separate Havok shapes for breakable surfaces, and a key table of instance, set, surface, a “seed surface” and a bounding box, so instanced geometry can break and each breakable piece has its own physics shape to remove. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 pathfinding sectors have a breakable flag and its hint types include “breakable floor”; Halo 2’s sector rules keep breakable and unbreakable surfaces apart. How AI use either is undocumented. Reach objects have a flag that stops them damaging breakable surfaces, which implies objects that strike them can (inferred). \[C, ASMTAGS; O, H2PATH; community reverse engineering for ASMTAGS\]

**Destruction and damage sections.**

- Halo CE: a body hit on a region adds trunc(damage as a share of body health × 255) to that region’s one-byte counter, which wraps above 255. Past threshold × 255 the region is destroyed: its effect plays, it switches to its `~damaged` permutation and its flags apply. Regions 0 to 7 export their counters to object functions. \[C, CHIMHS; community reverse engineering, unreviewed\]
- Halo CE: the damage code reads the region flags “forces object to die”, “dies when object dies”, “disappears when shield is off” (permutation 1 while the shield is down), the three inhibit flags and “forces drop weapon”, but not “lives until object dies” or “dies when object is damaged”. Below a negative “body destroyed threshold” an object dies, plays its destroyed effect and is deleted; 0 means never. When body health first drops below 0, every “dies when object dies” region is destroyed, then the object dies. \[C, CHIMHS; community reverse engineering, unreviewed\]
- Halo CE scenery has no fields of its own, and does not move, though its model and collision can be animated. \[C, C20OBJ, CHIMOBJ; community reverse engineering, unreviewed for CHIMOBJ\]
- From Halo 2, each permutation of each region has its own collision and physics models, and damage states (default, minor, medium, major, destroyed) are permutations named per state, so a section switching a region to destroyed changes its collision and physics as authored. The model maps each permutation to a collision and a physics permutation index, and a permutation can be kept out of random choice. \[O, H3REGPERM; C, ASMTAGS; community reverse engineering for ASMTAGS\]
- A response can listen to all damage, area damage only or local damage only. It can destroy one constraint of a named group, freeing the attached body, or the whole group, or loosen them from rigid to active; a physics-model constraint can start rigid until loosened by damage. \[C, ASMTAGS; community reverse engineering\]
- A variant lists children to create at parent markers. Responses can destroy children made at a named marker, kill variant objects, or destroy every member of an instance group, which picks one or all of up to 128 member instances. Other response flags: destroys object (as against kills object), causes detonation, fires on creation, fires under threshold, special-death triggers, buckles giants and kills giants. A response has a skip fraction and a total-damage threshold, and a delayed response is cut off if another timed response on the same section fires first. \[C, ASMTAGS; community reverse engineering\]
- Damage-info flags include only damaged by explosives, cannot die from damage, health regrows while dead, and “AI do not damage without player”. \[C, ASMTAGS; community reverse engineering\]
- Scripts damage a named section, test whether a model target is destroyed, set a region’s state by name (a Marine’s head to destroyed, say) and set a permutation. Reach adds enabling a section with a starting vitality and disabling one, “mostly for debugging”, and Halo 3 and Reach can spawn an object with chosen permutations. \[C, C20HSC2, C20HSC3, C20HSCR\]

**Pushes and loose objects.** Halo CE facts from the CHIM keys are community reverse engineering, unreviewed.

- Halo CE: a loose weapon, equipment or garbage item is a point. Each tick it applies gravity and traces its path against front-facing level faces, water, and bipeds, vehicles, garbage, projectiles, scenery and devices, but not weapons or equipment, so loose items pass through each other and the model can dip into walls. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- It comes to rest on hitting the level, scenery or a device on a surface within 45° of flat while approaching slower than 0.05 world units a tick (1.5 a second); otherwise it bounces, the normal part of its velocity reversed and scaled by 0.4, the tangential part kept, with no friction. A resting item turns so its “ground point” marker sits on the surface. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- A damage push of 0.01 world units a tick or more lifts a resting item 0.05 and sets it moving; a smaller one is only stored for its next waking, with a random spin. Items with acceleration scale 0, on the disc the flag, double speed and full-spectrum vision, are never pushed. An item flagged “destroyed by explosions”, only grenades and rocket ammunition on the disc, is set off by a blast after 0.4 to 0.8 s at random, outside multiplayer only, and outside multiplayer a resting item nobody owns is marked as garbage. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- A damage push is the hit direction with 0.45 added upward, normalised, times the effect’s instantaneous acceleration times the object’s acceleration scale ÷ 30, in world units a tick, applied when the scale is above 0.0001; a vehicle takes it doubled when the effect detonates explosives. A living biped takes half of any push, becomes airborne and “slipping”, turns to face the push, and keeps slipping on landing while the ground still speeds it. \[C, CHIMHS, CHIMCE; community reverse engineering, unreviewed\]
- A vehicle also takes spin of π × (up × push), which is why explosions tumble vehicles: one rocket adds about 21° of roll or pitch a tick to a Warthog. Acceleration scales are 0.3 for the Warthog, Ghost and Banshee and 0.07 for the Scorpion. \[C, CHIMVEH; community reverse engineering, unreviewed\]
- A vehicle shoves each living biped inside its collision model: the direction from vehicle to biped with 0.8 added upward, scaled by the larger of the vehicle’s speed and 0.1 world units a tick, plus the vehicle’s velocity, all halved; the biped takes half of that like any push, is moved out of the vehicle, and is splattered unless the slow-or-just-exited exemption holds. \[C, CHIMVEH, CHIMHS; community reverse engineering, unreviewed\]
- The biped mover treats objects as fixed at their current pose: standing on a vehicle carries nothing, and a biped never pushes a vehicle or anything else by walking into it. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo 2: the crate type is a passive object that Havok simulates, so it can be moved in play; its only flag is “does not block area of effect”. Halo 3 and Reach add a flag named “camera” of unknown use, and Halo 3 crates a self-destruction timer of unknown units. \[O, H2CRATE; C, ASMTAGS; community reverse engineering for ASMTAGS\]
- From Halo 2 every object references a “crate object” of unknown use and has a sweetener size, small, medium or large (plus default from Halo 3), which picks impact, rolling and grinding sounds and effects from the global material; Halo 3 adds a water density class from super floater to super sinker. Halo 2 global materials hold friction, restitution, density, a breakable surface, and sweeteners for small, medium and large impacts, rolling, grinding and melee, which a child material can blank out. \[C, ASMTAGS; community reverse engineering\]
- Physics models have low- and high-frequency deactivation scales: 0 means 1, below 1 sleeps less readily, above 1 more. Scripts can wake an object’s physics (“it would make an unsupported crate fall”), stop it simulating or colliding, set its velocity, and in Reach ask whether it is at rest. Scenery has a “physically simulates” flag in Halo 2 and Reach, but Assembly names the same bit “not physical” in Halo 3, with help saying the scenery gets no Havok body, so one name is wrong for one game. Reach objects name a network interpolation setting, with defaults for bipeds, vehicles and crates. \[C, ASMTAGS, C20HSC2, C20HSCR; community reverse engineering for ASMTAGS\]

**Not sourced.** How Halo 2 to Reach drive characters under Havok, how friction points become forces, how a wedged vehicle is freed, projectile simulation after Halo CE, the main physics step rate and any sub-stepping, and how determinism was kept with Havok beyond rebuilding its state. Vehicle ground contact (friction points with ray-cast tyres and anti-gravity points), Reach’s per-vehicle iteration count and friction-point update periods, and the fact that Halo 3 objects sleep are now known (see Characters and Vehicles against geometry from Halo 2 to Reach); Halo CE’s mass-point forces are described by an unreviewed spec (Vehicles in play).

**Guidance.**

- Choose or write a solver whose complete state can be stored in game state and which gives identical results every run on the same build and platform. Decide this before writing gameplay code. \[D; Ring Engine does not aim to match across platforms, Law 3\]
- Give each object up to three representations: a simple volume for movement, simple convex shapes for dynamics, and a detailed model for hit tests. \[D\]
- Use a kinematic capsule controller for characters, with its own tuning, outside the rigid-body solver. \[D\]
- Start vehicles with a simple, tunable model such as ray-cast suspension or mass points. Bungie shipped its first game on the latter. \[D\]
- Simulate projectiles as swept ray tests each tick against the detailed models. \[D\]
- Clean level geometry at import: merge nearly coplanar surfaces and reject degenerate ones, and write failures as viewable files. \[D\]
- Fix the world’s extent and unit scale early, and test at the edges for float precision. \[D\]
- Provide trigger volumes that apply forces, with filters by object type. \[D\]
- Build the collision debug view early; every later system depends on it. \[D\]
- Give `RayCaster` one query-filter value modelled on Halo CE’s flags: front-facing, back-facing, ignore see-through, ignore player clip and include water, plus an object-type mask over Ring’s closed type set and one ignored object handle. Keep the presets for projectile, sight, movement, falling item, explosion and sound in one table in code, so what blocks what is written down in one place. \[D\]
- Choose one behaviour for AI sight through see-through faces and record it: Halo CE by its community spec sees through glass and grates that stop bullets, and Halo 3 by testing does not. A per-face or per-material “blocks sight” bit would let a designer build both a window and a one-way mirror. \[D\]
- Make explosion line of sight its own preset: the level plus vehicles, scenery, machines and crates, never bipeds or loose items, in a fixed object order. Add Halo 3’s two opt-outs as tag flags, “damage not blocked by obstructions” on an object definition and “does not block area damage” on placed pieces, and a crate flag for blocking explosions, on by default as in Halo 2. Settle what the core radius means by the play test before building it. \[D\]
- For breakable glass, mark faces with a per-face flag and take health from a material entry in globals, as Halo did; group a pane’s faces under one index at import and cap the count per level, as Halo CE’s 256. Keep an intact bitset and one vitality per pane in the block, so checkpoints, rewind and reset capture broken glass. `RayCaster` skips broken panes as Halo CE’s queries do, and Jolt gets one static body per pane, created at load in a fixed order and removed when broken, so a restore removes the same bodies. Shards, the break sound and any crack look are presentation. \[D\]
- Use one push formula for every type: the damage direction with a fixed upward lift, times the effect’s instantaneous acceleration, times the object’s acceleration scale, per tick. Then add per-type rules: bipeds take a share, vehicles add spin, items have a wake threshold. The acceleration scale belongs on Ring’s object tags. \[D\]
- Ground weapons and equipment can use Halo CE’s point physics in Ring’s own code (a swept point, a 0.4 bounce, a rest test and a small-push threshold), cheap, fully in the block and free of Jolt; keep Jolt for crates, where stacking and toppling matter. \[D\]
- If bodies sleep, waking must be deterministic and explicit: deleting, moving or damaging an object wakes everything resting on it, so nothing floats as in Halo 3, and the wake list lives in the block. Jolt’s own sleep state is covered by the Phase 0.5 bit-exact restore; Halo 2 rebuilt Havok on every save, which Ring avoids. \[D\]
- For destructible crates and scenery, follow Halo 3: damage sections with thresholds switch a region to a damaged or destroyed permutation with its own collision, so collision follows state. Pieces that fly off are new objects through the one spawn authority, as Halo CE’s garbage debris is. Put collision damage in its own tag, referenced from the globals with a per-object override: an acceleration range mapped to a damage scale, a minimum speed and a separate friendly scale, so splatter stays data. \[D\]
- Keep the kinematic capsule and give bipeds the fields Halo 2 to Reach put on each: standing and crouching height, radius, maximum slope, uphill and downhill falloff and cutoff angles with speed scales, ground adhesion (−1 to lock), gravity scale, airborne acceleration scale and an airborne-notice delay, all read by one engine-defined controller (Laws 1 and 9). Halo has no step-height field after Halo CE, so Ring may choose its own step-up rule, with ramps under stairs as the fallback. \[D\]
- For riding, use Halo 2’s early-mover idea beside the reference-frame decision: flag device_machines and vehicles that carry things as early movers, update them first in pool order, and have a biped standing on one hold its handle and move in its frame (Law 6). Falling off when the carrier speeds up can come from ground adhesion rather than special code. \[D\]
- Avoid Halo 2’s super bounce: push a capsule out of geometry by moving its position and removing only the velocity into the surface, never by an impulse that becomes momentum, and test landings on the seams between brushes, which Ptah makes everywhere. Ring’s 60 Hz tick already halves how deep a body sinks between checks. \[D\]
- For Phase 10 vehicles, Halo 2 to Reach’s vocabulary maps onto Ring’s planned model: friction points as ray-cast tyres with radius, powered, steering and handbrake flags; anti-gravity points with strength, height, damping and normal limits; and a clamp on the normal force for stability. If friction points update less often than every tick, as Reach’s do for AI, the schedule must be a fixed function of the tick number. \[D\]

## Scripting

Blam’s mission scripting is a small Lisp-style language with cooperative threads, stored in the level root and evaluated inside game state.

**Language.**

- Every statement is a parenthesised prefix expression. \[O, HS3\]
- Value types include booleans, 16-bit and 32-bit integers, reals, strings and handles to game objects. \[O, HS3; C, C20\] Halo CE also has handles by object kind, a name type per placement kind, object lists, references to scenario blocks and to tags, and enums (see Halo CE script functions by group). \[C, C20HSVT\]
- Variables are global only. There are no locals. \[O, HS3\]
- Control flow is a conditional, a sequence form, and a form that runs its branches in random order. \[O, HS3\] Halo CE also has `cond`, and its `if`, `begin`, `begin_random`, `cond` and static scripts return the value of their last expression. \[C, C20HSDOC, C20HSG\]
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
- A script can wait for a condition, re-tested every 30 ticks by default, with an optional test interval and timeout. \[O, HS3\] That is Halo 3. Every Halo CE help dump, MCC’s included, shows only the interval, while c20’s function page claims a timeout after which the script carries on as if the condition had become true. \[C, C20HSDOC, C20HSC\]
- Waking a dormant script does not block the caller. \[O, HS3\]
- `wake` takes effect on the next tick. \[C, C20HSC, BSLB\]
- The script random number generator is seeded with a fixed value on the tick the startup scripts run, so random choices at startup repeat every run. \[C, C20LIMITS\]
- Halo CE runs at most 256 script threads, each with a 1,280-byte stack; static scripts run on the caller’s thread. Script object lists are counted per tick, and asking for too many in one tick logs a warning. \[C, C20LIMITS, C20STATE; community reverse engineering\]
- A tick’s script object lists are reclaimed only after all of that tick’s scripts have run. \[C, OPENCE; community reverse engineering\]
- Halo 3: a dormant script runs once and cannot be woken again after it finishes. Functions kill one thread or all, read the running thread’s index, and test whether a script has started or finished; the Halo CE remaster backported them. \[O, HS3; C, C20HSC3, C20H1A\] The started and finished tests cover only continuous, dormant and startup scripts. A command script’s state is read per actor, through `cs_command_script_running`, `cs_command_script_queued` (Reach: `cs_command_script_attached`) and `cs_number_queued`. c20 lists continuous, dormant and startup scripts as their own threads and statics on the caller’s, and does not say whether a command script is a thread. \[C, C20HSDOCX, C20HSG\]
- A command script ends when it finishes, when another replaces it, or when a registered abort condition fires, such as the character entering combat or taking damage. \[O, HS3\]

**Command scripts in detail (Halo 2 to Reach).**

- Halo 2: a command script is its own kind of script, run on one actor. Starting one discards that actor’s queue; others can be queued or stacked, and Halo 2 can run one jointly over 2 or 3 actors. Halo 3 drops joint scripts. \[C, C20HSG, C20HSC2, C20HSC3\]
- Halo 2: each verb blocks the script until done, apart from a few start variants. Halo 3 tracks movement, action and dialogue as separate channels. \[C, C20HSC2, C20HSC3\]
- Under a command script an actor will not shoot until the script allows it; verbs switch moving, targeting, looking and dialogue on or off. Facing overrides aiming, which overrides looking. When the script ends the actor returns to what it was doing. \[O, HS3; C, C20HSC2\]
- Scripts abort on alert, on damage, or at a combat status; Halo 3 adds leaving a vehicle. Replacing a script with one that sleeps a tick is Bungie’s way to stop one. \[C, C20HSC2, C20HSC3; O, HS3\]
- By default a move skips a point after a small path failure; a failsafe makes it wait until the path works. \[O, HS3\]
- Halo 2’s verbs by purpose: go to or past a point, approach, jump; fly to, fly by, fly to and face, with vehicle speed, boost and turn sharpness; face, aim and look; shoot, grenade, deploy turret; custom animation and crouch; play a line; teleport. \[C, C20HSC2\]
- Halo 3 calls the same verbs on any actor from ordinary scripts through `vs_` versions, which reserve the actors; Reach folds this into the `cs_` verbs and adds following a spline. \[C, C20HSC3, C20HSCR\] Reach still keeps `vs_cast` and `vs_role`, and a `vs_` reservation discards the actors’ queued command scripts. \[C, C20HSDOCX\]
- Isla says designers were deliberately not given an action-by-action script system; they steer AI through areas, orders and styles. \[P, AI2\]

**Attaching and ending command scripts (Halo 2 to Reach).**

- Halo 2 squads and starting locations have a placement script field, which Halo 3 moves to fire teams and starting locations. Microsoft says naming a command script there attaches it to the spawned actor. \[O, HS3; C, ASMTAGS; community reverse engineering\]
- Halo 3 fire teams and starting locations can carry a patrol: an activity, a point set and a mode (ping-pong, loop or random). Each patrol point has a single-use flag, a pause, a facing range, an activity and its own command script. \[C, ASMTAGS; community reverse engineering\]
- Each Halo 3 objective task names an entry script, a command script and an exhaustion script, the last a static script. \[C, ASMTAGS; community reverse engineering\] c20 says the entry script runs when the task is entered, the command script fires on every unit of a squad when that squad enters the task, and the exhaustion script runs when the task becomes invalid because of a condition, where the field’s help says when it is exhausted. \[C, C20H3OBJ, ASMTAGS\]
- Halo 2 and 3 starting locations set an initial movement mode (default, climbing or flying) and a distance the spawned actor first travels straight ahead. \[C, ASMTAGS; community reverse engineering\]
- Most `cs_` verbs work only inside a command script, where `ai_current_actor` and `ai_current_squad` name the actor running it. \[C, C20HSG; O, HS3\]
- The run, queue and stack calls take an `ai` argument that can be a squad, so each member gets the script. Halo 2 scripts ask whether a script is running or queued and how many are queued; Reach calls queued “attached”. \[O, HS3; C, C20HSDOCX\] Every game’s help says they act on actors, and none says what happens to the queue when the running script aborts or ends. Halo 2, 3 and Reach have a debug switch that draws command scripts on actors. \[C, C20HSDOCX\]
- Halo 2 only: a running script can hand itself to another actor by replacing, pushing or appending, and joint scripts switch control between members by name or index. `ai_scene` starts a named dialogue scene running a command script on 1 to 3 squads, and `cs_play_line` plays one of its lines. \[C, C20HSDOCX\]
- Halo 2’s behaviour tree runs command scripts through an “Obey” behaviour in its general group, beside Root, Null, Guard and Ready. \[O, H2BEH\]
- c20 credits Halo 2 command scripts with a while-loop idiom: a `sleep_until` around a `begin` block whose last value is the exit test. Microsoft’s Halo 3 patrol example loops through its points this way. \[C, C20ADVSCR; O, HS3\]
- After a driving command script ends, an AI driver goes back to choosing its normal firing positions. \[O, HS3\]
- Halo 3 adds abort forms that take an actor, so ordinary scripts can set them. `cs_force_combat_status` overrides combat status, in Halo 2 0 none, 1 asleep, 2 idle, 3 alert and 4 active; Halo 3 drops asleep. \[C, C20HSDOCX\]
- c20’s Halo 3 combat statuses, from community testing, run 0 to 9: asleep, idle, alert, active, uninspected, definite, certain, visible, clear line of sight (also within 12 world units of a target) and dangerous (taking fire, a target that can see the AI is firing, or a target within 2 world units). AI on the player’s team never drop below 3, active; for other teams the floor comes from the task’s style. Microsoft’s patrol example aborts at active. \[C, C20H3AI; O, HS3\]
- Halo 3 can stop an actor ending its own activities, or mute its combat dialogue, for the rest of a script. \[C, C20HSDOCX\]
- In Halo 2 each actor has a queue of command scripts and the first one runs. Its conditions for ending (alert, damage, an alert limit) are tested every update, even while the script sleeps. When one ends, for any reason, the next starts in the same update. \[C, H2DEC; community reverse engineering\]
- Pushing a script puts it first, and the interrupted one starts over afterwards. Replacing clears the queue. An order that cannot start is skipped and the script carries on. \[C, H2DEC; community reverse engineering\]
- Up to 40 command scripts exist at once, in the saved block. A joint script holds up to ten actors, one of whom runs it; when one member’s ends, all are released. \[C, H2DEC; community reverse engineering\]

**Vignette scripts (Halo 3 and Reach).** \[C, C20HSDOCX\]

- `vs_reserve` reserves actors for the calling thread and discards their queued command scripts; `vs_release` frees one and `vs_release_all` every actor attached to the thread.
- `vs_cast` picks 1 to 7 actors for a vignette at a priority, each named by a role, and `vs_role` returns a member of the latest cast. Reach keeps both.
- `vs_set_cleanup_script` names a script that runs when the current thread ends, and `vs_running_atom` tests whether an actor is running a step on any channel or on the movement, action or dialogue channel.
- `vs_` verbs take an actor and an undocumented boolean before the usual arguments, and Reach’s `cs_` verbs take the same optional pair.

**Command script verbs in more detail (Halo 2 to Reach).** \[C, C20HSDOCX\]

- `cs_go_to` takes a point and an optional number, which the help says eases throttle near the goal and Microsoft calls an acceptance radius. `cs_go_by` counts a point reached on crossing a plane set by a second point, `cs_set_pathfinding_radius` sets how close counts as arrived, and `cs_start_to` does not block. \[C, C20HSDOCX; O, HS3\]
- `cs_approach` takes an object, the distance to close to, a range to start at and a range to give up beyond. Fly verbs take a point and an optional tolerance, `cs_vehicle_speed` is a 0 to 1 multiplier, and turn sharpness applies only to non-directional flyers such as dropships. Reach’s `cs_attach_to_spline` makes a flying vehicle follow a named spline.
- `cs_look`, `cs_aim` and `cs_face` last for the rest of the script or until overridden. `cs_shoot` allows the current target or names one, and `cs_grenade` tosses (0), lobs (1) or bounces (2) at a point.
- `cs_jump` takes an angle and a speed and `cs_jump_to_point` horizontal and vertical speeds. `cs_play_sound` blocks until the sound, or a given fraction of it, ends. Halo 2’s `cs_formation` takes types from one column to a wedge, and `cs_set_behavior` runs a named behaviour.
- Halo 3 drops joint scripts, transfers, formations, set-behaviour, custom animation and the non-blocking start verbs. It adds walking, postures, stowing, AI actions, equipment, swarming, moving to an object with an optional melee, and melee in a direction. Reach drops `cs_draw`, `cs_equipment` and `cs_movement_mode`.

**AI overrides around scripted control (Halo 2).**

- Per squad or actor, scripts can turn off sight or hearing, make it aware of a squad or object, switch camouflage or combat suppression, make actors braindead and restore them, make AI unable to die, force berserk or play-fighting, change team, block dormancy, and refill health and grenades. A vehicle given to the by-unit braindead form includes its built-in guns. \[C, C20HSDOCX\]
- Globally, scripts make all actors ignore listed units or prefer attacking them; Microsoft uses the ignore form so enemies do not shoot a Pelican instead of Marines. `ai_vehicle_get_from_starting_location` returns the vehicle a starting location spawned. \[C, C20HSDOCX; O, HS3\]
- An AI driver thrown out of a vehicle by the player will not get back in for a long time, even when ordered to, so sandbox behaviour can override script orders. \[O, HS3\]

**Ending and counting AI from script (Halo CE to Reach).**

- `ai_kill` kills a squad or encounter at once and `ai_kill_silent` without death animation or sound, from Halo CE to Reach; `ai_erase` removes them without a death and `ai_erase_all` removes every actor. Reach adds `ai_kill_no_statistics`, also silent. \[C, C20HSDOC, C20HSDOCX\]
- `ai_cannot_die` stops death from damage, but its help says scripted kills still work. `ai_braindead` with false restores actors “in their initial state”, from Halo CE to Reach. \[C, C20HSDOC, C20HSDOCX\]
- `ai_living_count` and `ai_spawn_count` exist from Halo 2, and Halo 3 adds `ai_body_count`, how many actors died while on a given objective or task. Reach can place a squad or a wave “in limbo” and bring it out with `ai_exit_limbo`, and `ai_reset_objective` resets an objective, a task or a gate task’s children. \[C, C20HSDOCX\]

**Point sets.**

- Designers place named sets of named points, addressed as `set/point`. A point holds a position, facing and reference frame. Scripts count the points and pick the nth or nearest. \[O, HS3; C, ASMTAGS, C20HSC3; community reverse engineering\]

**Scripted dropships in practice.**

- Halo 3’s documented Phantom run: enable the failsafe, set speed, chain fly-bys, then fly to and face to hover; wake a drop thread; wait until the riders are mostly out, with a timeout; fly out and erase the pilot out of sight. \[O, HS3\]
- Halo 3’s documentation calls its dropships all scripted: an AI pilot follows a command script of fly-by and fly-to points, with a speed and a boost switch. The failsafe makes the pilot really reach each point instead of skipping it after a small pathfinding problem. \[O, HS3\]
- The drop thread opens the bay, unloads passenger seats about 15 ticks apart and then the large cargo, and closes it. Riders are snapped in beforehand. \[O, HS3\]
- Halo 2: a Phantom’s turret gunners are found through the turret marker and given their own scripts. \[C, C20H2SCR\]

**Halo CE script functions by group.**

- c20 lists 577 Halo CE functions and 499 external globals, including 38 dedicated-server functions and many for PC, test builds or debugging; the MCC editor’s help lists 503 functions. Of the globals, 146 start `ai_`, 92 `rasterizer_`, 87 `debug_` and 40 `collision_`, and nearly all are debug switches. \[C, C20HSC, C20HSDOC\]
- The groups: objects (create and destroy, teleport and face to a flag, attach and detach, shield, permutation, scale and collision setters, attack inhibitors, invulnerability, can-see tests, object lists, garbage collection, the activation point); units and vehicles (kill, custom animation with its time left, scenery animation, vitality, inventory tests, seats, magic loading and unloading, hover, recordings); players (the player list, input and camera control, unzoom, starting profiles, magic melee and seats, teleporting stragglers, 13 action-test latches with a reset, screen shake and vibration); AI (one-actor spawns, freeing and attaching, delay timers, command lists, conversations, vehicles, following, target preference, states, allegiances, activation, migration, swarm counts, looking); devices (position, power, automatic operation, groups, one-sided doors, never appearing locked); cameras and cinematics (camera points, relative and animated cameras, letterbox, titles, screen effects, fades, skipping ticks); sound (one-shot and looping sounds, class gains); HUD (help and objective text, panels, the timer, navpoints, a numeric countdown); game flow (four save calls and save queries, won, lost, revert, difficulty, BSP switching, time and speed); volumes and flags; effects and damage; maths and logic; and debug. \[C, C20HSC, C20HSDOC\]
- c20 marks as MCC additions, not in the original game: `abs_integer`, `abs_real`, the bitwise functions, the three `objects_distance_to_*` functions, the gravity functions, `print_if`, `log_print`, `local_players`, `list_count_not_dead`, `players_on_multiplayer_team`, `mcc_mission_segment` and parameters on static scripts. So the original levels measured distance with trigger volumes. \[C, C20HSC, C20ADVSCR\]
- No Halo CE function returns an object’s position. c20 works one out from distances to four flags using MCC’s distance functions, and builds modulo and square root from casts and repeated steps, since neither exists. \[C, C20ADVSCR\]
- Enums: difficulty (easy, normal, hard, impossible), team (player, human, covenant, flood, sentinel), AI default state (none, sleeping, alert, moving, guarding, searching, fleeing), HUD corner and actor type. Casts are automatic: a boolean accepts a real, long, short or string, a real any enum, an object list any object or name, and a unit a vehicle. \[C, C20HSVT, C20HSG\]
- An object list is a snapshot made when it is built, so a list from `vehicle_riders` kept in a global still holds the riders of that moment. Dead units stay in a list and count for `list_count` but not for `list_count_not_dead`, and objects removed from the world drop out of every list. \[C, C20HSVT\]
- `sleep` takes a short in every help dump, so one sleep lasts at most 32,767 ticks, about 18 minutes at 30 Hz, and `sleep -1` parks a thread until another wakes it. \[C, C20HSDOC, C20HSC\]
- Bungie’s levels keep their globals in a base script file used by separate mission and cinematic files. They requested music by setting flag globals that a separate script watches. \[C, C20H1SCR\]
- `objects_can_see_object` and `objects_can_see_flag` test only whether a listed unit faces within an angle of the target; scenery and the level do not block them. \[C, C20HSC\]
- With the player’s unit attached to an encounter, `player_enable_input false` hands the unit to the AI; with input off the player can still look around. `sound_impulse_start` with no source object plays a sound not placed in the world. \[C, C20HSC, C20HSDOC\]
- `numeric_countdown_timer_set` takes milliseconds and an auto-start flag, and its getter returns one digit by index. It is separate from the HUD timer, which counts minutes and seconds and reports ticks left. \[C, C20HSDOC\]
- Before MCC, `unit_kill` and `unit_kill_silent` crashed the game on a unit that did not exist. In MCC `game_speed` does nothing, replaced by speed and pause globals, and `game_skip_ticks` skips ticks, for cutscenes only by its help. \[C, C20HSC, C20HSDOC\]
- `cinematic_set_title_delayed` shows a chapter title after some seconds, `cinematic_suppress_bsp_object_creation` stops a BSP switch creating objects during a cutscene, and `object_beautify` keeps an object at full detail for the level’s cutscenes. \[C, C20HSDOC\]
- `objects_attach` takes a marker on each object, either of which may be empty; `object_set_scale` blends to a new scale over a number of ticks; `object_set_collideable false` stops anything colliding with the object. \[C, C20HSDOC\]
- `vehicle_load_magic` returns a short and seats units at once, `vehicle_unload` matches seat names the same way, ignoring case, and `magic_seat_name` puts every player-controlled unit into a pose seat: asleep, alert, stand, crouch or flee. \[C, C20HSDOC, C20HSC\]
- `ai_conversation` returns false if it cannot find its speakers, or if the player is too far and the conversation lacks its delay flag. `ai_conversation_status` runs 0 to 6: none, trying to begin, waiting for speakers to get in position, playing, waiting to advance, could not begin and finished. `ai_conversation_line` returns 999 when nothing plays. \[C, C20HSDOC\]

**Mission scripting practice (Halo 3).** From Microsoft’s overview; no Halo CE equivalent was found. \[O, HS3\]

- A mission has one startup script, which mostly wakes dormant scripts, the commonest kind. Each trigger volume is best tested in a thread of its own that sets a global, latched or following the player in and out, which other scripts read. Marines and enemies are steered from separate dormant scripts, since they wait on different things.
- A switch is wired to a door in script: wait until the switch’s position is above 0, then set the door’s to 1. Scripted dialogue is a one-shot sound on the speaker followed by a sleep for its length, and a custom animation is followed by a sleep for its remaining ticks.
- A one-off effect plays at a flag with `effect_new`; a lasting one is effect scenery placed “not automatically” and made with `object_create_anew`. Objects placed “not automatically” exist only once a script creates them.
- Halo 3’s object type mask runs biped, vehicle, weapon, equipment, terminal, projectile, scenery, machine, control, light fixture, sound scenery, crate, creature and giant, a bit each.

**Storage (Halo CE).**

- The level root keeps the original source text and the compiled form. \[C, C20\]
- The compiled form is a flat array of syntax nodes, a string table, a table of globals, a table of tag references and a table of scripts. Each script entry holds a name, kind, return type and root node index. \[C, C20\]
- The original kit allowed 512 scripts, 128 globals and 19,001 syntax nodes; the remastered kit raised them to 1,024, 512 and 32,767 (see Limits and full pools). \[C, C20LIMITS, C20SCNRF\]

**Recorded animations (Halo CE).**

- A recorded animation is a stream of a unit’s controls (moving, aiming, firing), not positions. Replayed on a unit, it drives the unit through the normal simulation, so the result matches because the simulation is deterministic. \[C, C20REC\]
- Any later change to the unit’s physics or speed changes the path, which is why stock tags keep a vehicle variant with older physics for playback. \[C, C20REC\]
- A recording stores a name, version bytes, a length in ticks and up to 2 MiB of event data. A scenario holds up to 1,024. \[C, C20, INVADER\]
- A recording is made in the editor by possessing a unit, running optional setup script lines, and recording until stopped; a vehicle is recorded by possessing a biped in its seat. \[C, C20REC, C20SAPIEN\]
- In Halo CE’s editor the designer clicks a unit in the game view and takes it over, cycles first-person, third-person and fly cameras, and toggles recording with one key, which first opens the setup-script dialog and at the end asks for a name. The output window counts the ticks. \[C, C20REC\]
- The set-up dialog is described as the place to teleport units to flags or load them into vehicles before a take. No source says how a scene of several units was recorded; playing the earlier recordings from that dialog while recording the next is an inference. \[C, C20REC; D\]
- The unit must be clicked in the game view, not chosen from the hierarchy list; a sphere closes in on it to show it is selected. One key combination then takes it over, and another leaves it. \[C, C20REC, C20SAPIEN\]
- Recording did not work in Gearbox’s PC editor, because the possessed unit could not be controlled; modders used a 2011 community mod until the MCC editor fixed it. Recording after reloading a scenario can be unstable. \[C, C20REC\]
- Scripts play a recording on a unit, play it and delete the unit, play it and leave a vehicle hovering, stop it, and read the ticks left. AI command lists can play one too. \[C, C20HSC, C20, INVADER\]
- The three play functions return a boolean in every game that has them; no source says what false means. \[C, C20HSDOC, C20HSDOCX\]
- An AI command list names a recording through a scenario list of up to 128 recording names, as it does for scripts. Halo 2’s and Halo 3’s scenarios keep that list. \[C, INVADER, ASMTAGS; community reverse engineering\]
- The length is a 16-bit tick count, so a recording lasts at most 32,767 ticks, about 18 minutes at 30 ticks a second. This is inferred from the field type. \[C, INVADER, ASMTAGS\]
- CE’s cinematics were recorded by controlling each character in turn; the Pelican in one level was entirely a recording. \[C, H1COMM\]
- Halo CE’s Xbox PAL edition ran at 25 frames a second with the tick tied to the frame, so many tags were sped up. A biped flag then forced the old NTSC speeds, and only the cinematic Master Chief uses it, presumably so recordings made under the old physics still play true. \[C, C20BIPED\]
- Recordings were made with mouse and keyboard in the PC tool, and mouse lag made the Chief jitter. One recording of him in the lifepod, with the pod and camera recorded together, was reused several times. \[C, H1COMM\]
- A recording entry holds a name, a version, a raw-data flag, a control-data version, a length in ticks and the event stream; Halo 2 keeps it. Recording works in the remastered editor, but needs a controller. \[C, C20SCNRF, ASMTAGS, C20REC\]
- Halo 2’s and Reach’s script help keep the recording functions; Halo 3’s and ODST’s help dumps have none, though the Reclaimers Halo 3 function list has all five. Reach adds animation capture, which records the possessed object’s animation, as keyframes, relative to an origin object. \[C, C20HSDOCX, C20HSC3\]
- Staten says about 99% of Halo 2’s cinematic motion was custom keyframe animation, while Halo CE’s scripted AI and playbacks had been easier to fix late. \[C, H2COMM\]

**What a recording holds (Halo CE).** From OpenSauce’s headers. \[C, OSREC; community reverse engineering\]

- A recording drives the unit’s control record: an animation state (asleep, alert, stand, flee, flaming and two variants), an aiming speed (alert or casual), 16 bits of control flags, weapon, grenade and zoom indexes, a throttle vector, a primary trigger value, and facing, aiming and looking directions.
- The 15 control flags are crouch, jump, two user flags, flashlight, exact facing, action, melee, look without turning, force alert, reload, primary trigger, secondary trigger, grenade and swap weapon.
- The record grew over time, and each recording stores its control-data version: version 2 added the trigger value, 3 the grenade index and 4 the zoom index.
- The event stream stores only changes. Each event begins with one byte holding the format version and the event type. Events set the animation state, aiming speed, control flags, weapon index or throttle, and one ends the recording.
- Each direction is a 16-bit yaw and pitch. Events update any of the three as small differences of one or two bytes, so a steady aim costs almost nothing. Version 1 wrote whole vectors and had events to sync and unsync them.
- A second community dump gives the same opening event codes: 0 for nothing, 4 for end and 8 for setting the animation state, which fits a type stored above two version bits. \[C, OCRECDUMP; seen in a search excerpt only\]
- No event stores a position, so playback starts wherever the unit is. The editor’s setup script lines, such as a teleport to a flag or loading into a vehicle, place the unit before recording, so scripts are expected to place it the same way before playback. This is inferred. \[C, OSREC, C20REC\]
- A playing recording is one entry in a 64-entry game-state table: the unit’s handle, ticks left, flags, a tick counter, the read position, the current control record, the current three angles and the format version. Playback rebuilds the control record each tick and hands it to the unit, as player input or AI would.

**Recordings after Halo CE.**

- Halo 3’s scenario still has a recorded-animations block, marked hidden in the Assembly field list. Reach’s scenario field list has none, though its script help keeps the functions. \[C, ASMTAGS; community reverse engineering\]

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
- Give a recording its start position and a versioned control record, so playback can place the unit itself and old recordings keep playing. \[D\]
- Give each actor a small fixed command-script queue in the block, with run, queue and stack and abort conditions tested each tick. For pilot verbs from ordinary scripts, copy `vs_`’s safety: explicit reserve and release, a cleanup script when the owning thread ends, and separate movement, action and dialogue channels. Halo never documented what death does, so define it: when an actor dies or is erased, end its order and empty its queue in the same tick, so queries then report false and 0 and no thread holds a stale handle (Law 6). \[D\]
- Because pilot orders are verbs called from ordinary scripts, their running state is already a script thread in the block, and checkpoints and reverts capture it with no extra rule. Expand a squad argument to one entry per living member in the squad’s fixed member order, and do not give it to members placed later unless the verb says so. Keep Halo’s three exits (finished, aborted, replaced), store abort conditions as per-actor flags tested in the AI update before the script’s step, and write down whether a running order discards the queue and whether an abort starts the next queued entry. The pilot verbs include Halo 2’s three fly verbs: fly to and stop within a tolerance, fly to and face, and fly by without stopping. \[D\]
- Make weapon carry-over a scenario flag, and record the carried weapons with a saved film as an input to the next level’s build, like the difficulty and the seed. Keep `map_reset` on the same seed and add a separate restart that takes a new one. \[D\]
- RingScript today has 26 forms and 217 verbs over booleans, numbers, strings, object names, objects, object lists, trigger volumes, cutscene flags, AI groups, difficulties, sides, messages, kinds of navpoint, sounds, camera points, cutscene titles, animation graphs and conversations, with no other enum and no tag-reference type, and its scenario has no device groups or recordings. Against Halo CE it lacks most of the player group; attaching and invulnerability; units, seats and recordings; cameras, cinematics and HUD; scripted one-shot and looping sounds; effects and damage effects named by tag; and AI following, allegiances, conversations, timers and vehicles. Since then it has gained all of those but seats, recordings, attaching, looping sounds, effects named by tag and vehicles. \[D\]
- Fill the gaps in the order a first campaign-style level needs them: (1) trigger volumes and cutscene flags in the scenario, a “placed only by script” flag, `players`, `volume_test_object`, `volume_test_objects` and `volume_test_objects_all`, `object_teleport`, `object_set_facing`, `ai_actors`, `list_get`, `list_count` and `list_count_not_dead`, with object handle and object list types; (2) game flow and saving; (3) sound; (4) HUD and text; (5) cameras and cinematics; then seats, attaching and recordings with Phase 10, AI timers, targeting, following, activation, allegiances and conversations with the encounter work, and device groups and one-sided doors. Command lists are not needed, since the decided pilot and actor orders are verbs in ordinary scripts. \[D\]
- Give object lists a fixed pool in the block, as Halo CE’s 48 lists share 128 references. Drop removed objects when a list is read by checking handle salts (Law 6), give each list a stated order (placement order for `ai_actors`, player index for `players`), and decide the empty case of the “all” test; true is the obvious choice. \[D\]
- Map the three decided checkpoint kinds onto `game_save_totally_unsafe` (now), `game_save` (within a time limit) and `game_save_no_timeout` (when safe), with `game_safe_to_save` reporting the planned safety test and `game_lost` reverting to the latest slot. Pick a rule for a second `game_save` while one is pending; the latest call replacing the kind is simplest. Keep Halo’s Easy-reads-as-Normal difficulty query only if wanted. \[D\]
- Write scripted dialogue as `sound_impulse_start` followed by a sleep for `sound_impulse_time`, taken from the length Tool stores in the sound tag, so the simulation never reads audio; the looping-sound verbs fill the decided music request record. State that a script addresses one instance per tag, and that starting a tag again restarts it. Tag-reference arguments need a table of references in the compiled script, as Halo’s scenario keeps, checked at import. \[D\]
- Count timers in ticks, the numeric countdown included, not milliseconds. The 13 `player_action_test_*` latches are the decided training checks. Let a `camera_set` that interrupts a blend start from the current blended view. `game_skip_ticks` is what the decided skip already does. Keep fades and letterbox as drawing state, saved in the block only so a checkpoint mid-cutscene redraws them. \[D\]
- Bounds-check every RingScript thread stack in every build and kill only the offending thread with a console error, since Halo CE’s release builds let one script’s overflow corrupt another’s. Report a full thread or object-list pool at the call site, never as a silent nothing. \[D\]
- Halo’s switch-opens-door pattern needs a control the player can use, and Ring’s closed type list has only `device_machine`. Two options fit: a “player can use” flag on `device_machine` whose position the use sets, or a new `device_control` type, which needs a constitutional amendment (Law 4). The developer decides before the first level with a switch. \[D\]

## AI

Halo’s AI has three layers: a per-character decision graph, a per-character model of what it believes about the world, and an encounter layer that assigns squads to territory.

**Design goals.**

- Encounters are built around a short repeatable loop in which the player enters a space, plans and executes. \[S, AIRETRO\]
- Three principles drive the AI: enemies hold territory, enemies have limited and fallible knowledge, and enemies are satisfying to fight. \[S, AIRETRO\]
- Territory supports the recharging-shield design, because the player needs places that are predictably safe. \[S, AIRETRO\]
- Randomness is used sparingly, mainly for large state changes, so that enemies react predictably to what the player does. \[P, FILMS\]

**Halo CE’s AI, from Bungie’s GDC 2002 talk.** \[P, AIGDC02, AIGDC02N\]

- Designers owned the roughly three-minute scale: each race’s personality, the purpose of a fight, reinforcements and retreats. Code owned the roughly 30-second scale: choosing cover and reacting at once. \[also HALF\]
- A battle was planned for 20 to 25 actors and 2 to 4 vehicles, about 15% of the console’s processor; Flood infection forms could reach about 100.
- An actor tracks only the characters that matter to it, about 3 friends and 5 enemies, and decides only from what it knows, never from the true state of the world. It senses by sight, hearing and touch.
- Knowledge passes through perception, memory, spatial analysis, situational analysis and lasting emotion, spread over several ticks; decisions run every tick.
- An actor runs one action at a time, such as fight, flee or charge. An alert cycle gives see, attack and pursue; everything else comes from behaviours triggered by stimuli.
- Each race has a short block of code switching behaviours on and off: grunts flee easily, elites take cover when hurt, jackals carry shields.
- An early model of fear, anger, defensiveness and surprise was dropped because players could not picture it; one measure of perceived threat remained.
- Designers place firing points in groups and move actors by giving them other groups, mostly through attacking, defending and retreat conditions, with scripts for complicated moves. About 80% of encounters used one attacking and defending pair.
- Firing points are weighed by line of sight, distance to the target, nearby cover, friends, enemies, vehicles and grenades, using ray casts that cost about 60% of all AI time.
- Each action uses firing points its own way: cover looks for a point out of the target’s sight, and searching for one near where the target was last seen. Searchers advance at a steady rate and do not double back, so they can be ambushed.
- A squad that loses enough members retreats to a defensive position and stays in cover longer.
- Grunts flee when enough friends die or an elite is killed. An elite that takes heavy damage charges. Elites rarely hide unless the player does.
- Early builds made actors pause before recognising an enemy. Playtesters took it for a bug, so perception time was removed from every character. The fields stayed in Halo CE to Halo 3 (see Perception, berserk and panic), so the talk probably means the values were set near zero; that is unconfirmed. \[C, C20ACTOR, ASMCHAR; community reverse engineering\]
- Accuracy grows the longer the player stays exposed. Some characters got strong melee because the AI shoots badly at fast targets up close.
- Raising enemy health and damage raised the share of playtesters calling the AI very intelligent from 8% to 43%.
- Every decision gets its own animation and dialogue so the player can see it was made. Combat dialogue had 5,147 lines over 57 events; it is flavour only, since actors coordinate silently.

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
- A Halo CE squad can be held out of combat by a delay timer that scripts start or expire. \[C, C20HSDOC, C20\]
- A Halo CE encounter can follow a target (the nearest player, a unit or other AI); beyond a distance its squads migrate, to squads marked as automatic migration targets. \[C, C20HSDOC\] While following, actors use firing positions with the same letter as those near the target, by community research credited to gbMichelle. \[C, C20AI\] `ai_follow_distance` sets that distance per encounter, with no documented default (see Allies and the player). \[C, C20HSDOC\]
- In Halo CE, an encounter’s strength is the average health of its members, from 0 to 1. \[C, C20HSDOC\]
- A Halo CE command list reports none, finished, waiting for a stimulus or running, and scripts can advance waiting actors. \[C, C20HSDOC\]
- A Halo CE command list is a sequence of steps such as go to, face, look, shoot, throw a grenade, enter a vehicle, jump, animate, play a recording, speak, wait, loop, teleport and run a script. Its flags are allow initiative, allow targeting, disable looking, disable communication, disable falling damage and manual BSP index, so initiative and targeting are off under a command list unless allowed. \[C, C20SCNRF\]
- A Halo CE scenario holds up to 256 command lists, each with up to 64 steps, up to 64 points of its own and a BSP index. A step stores an atom type and an integer modifier, two reals, two point indices, references into scenario lists of up to 128 animation, script and recording names, a step index (presumably for loops) and an object name. \[C, C20SCNRF\]
- The 28 atoms are pause, go to, go to and face, move in direction, look, animation mode, crouch, shoot, grenade, vehicle, running jump, targeted jump, script, animate, recording, action, vocalize, targeting, initiative, wait, loop, die, move immediate, look random, look player, look object, set radius and teleport. \[C, C20SCNRF\]
- A starting location can name a command list, which c20 calls actions taken on spawning; scripts also start one on a group or a named unit, and reconnect AI data to the current BSP after lists are edited. `ai_go_to_vehicle` leaves actors already heading to a vehicle alone, and its override form redirects them. \[C, C20SCNRF, C20HSDOC\]
- `ai_command_list_status` can report 1, finished, so a finished list leaves a state behind rather than returning to none. \[C, C20HSDOC\] Community research credited to Conscars names 14 Halo CE AI actions: none, sleep, alert, fight, flee, uncover, guard, search, wait, vehicle, charge, obey, converse and avoid; “obey” is probably the one that runs a command list (our inference). \[C, C20AI\]
- Modders advise turning “allow initiative” off so actors stay on their list, and back on later with an initiative step; one found actors leaving a list for nearby firing positions until the positions were moved. Another’s list paused at a wait step on a lift, and advancing it did not restart it after a BSP switch; others pointed to the list’s manual BSP index. \[C, HMCMDL; forum posts\]
- A Halo CE AI conversation picks its speakers by rule (a friendly actor, a radio voice, someone in the player’s vehicle) and has lines with up to 6 variants. It stops on death, damage or an enemy, and can wait for the player to be in view. \[C, C20SCNRF\]
- Halo CE encounters belonged to one team, and squads were a flat list in an encounter. Halo 2 replaced them with zones any team can use and squads in a hierarchy. \[O, H2ENG\]
- Firing positions are discrete authored points that spatial behaviours choose among. \[P, AI2\]
- In Halo 2, designers gave squads orders: a set of firing positions, flags such as rules of engagement, and explicit triggers to move to the next order. \[P, AI2\]
- That approach scaled badly, since transitions grow roughly with the square of the number of states. \[P, AI3\]
- Halo 3 replaced it with a tree of prioritised tasks. Each task has a priority, an activation condition and a capacity. Squads enter at the root and are distributed to the most important active tasks, moving as tasks switch on and off. \[P, AI3\]
- Assignment is greedy: repeatedly give the cheapest feasible squad-and-task pair, where cost weighs travel distance, coordination, balance and closeness to the player. \[P, AI3\]
- Tasks can be filtered by unit kind, latched on or off, or exhausted by casualties. \[P, AI3\]
- Halo 3: squads fill tasks whole, never split across tasks, and enter only a task that fits all of them. A task’s active camouflage flag cloaks its AI on entry until they leave the task or die, and its magic player sight, once triggered, stays on. \[C, C20H3OBJ\]
- Reported weaknesses: designers needed training, a squad was sometimes the wrong unit to assign, and a poor cost function made the AI look foolish. \[P, AI3\]

**Encounter states, platoons and respawning (Halo CE).**

- A squad has an initial state, used when placed, and a return state, which alerted actors go back to once they have lost track of every living enemy. Each starting location can override both. \[C, C20SCNRF\]
- The states are none (keep what was set), sleeping (woken only by sound or touch), alert (stand still facing forward), five moving states, guarding, guarding at guard position, searching and fleeing. \[C, C20SCNRF\]
- The five moving states (repeat same position, loop, loop back and forth, loop randomly, randomly) walk casually between the squad’s move positions. A move position holds a point, a facing, a weight, a time range, an animation index and a sequence id, up to 64 a squad; the weight and time range presumably drive the random choice and the dwell (inferred). \[C, C20SCNRF\]
- c20 says guarding picks one guard firing position and stays alert there, guarding at guard position runs between guard positions, searching walks between search positions with searching animations, and fleeing runs between firing positions with fleeing animations. \[C, C20SCNRF\]
- Each squad names firing-position letter sets, a mask over A to Z, for six situations: attacking, attacking-search, attacking-guard, defending, defending-search and defending-guard. A seventh, pursuing, is read by the game for an unknown purpose. Search sets serve hunting a target that broke line of sight, guard sets the guarding states. \[C, C20SCNRF\]
- An encounter holds up to 64 squads, 32 platoons and 512 firing positions. A squad holds up to 32 starting locations, reused when more actors spawn than there are locations. \[C, C20SCNRF\]
- Encounter flags: not initially created, respawn enabled, initially blind, deaf or braindead, 3D firing positions, and manual BSP index. A squad’s unique leader can be normal, none, random or one of two named sergeants. \[C, C20SCNRF\]
- Squad timer flags start the delay timer at once, wait until released with no timer, or make the squad see the player magically when the timer expires. \[C, C20SCNRF, C20HSDOC\]
- Scripts set a group’s return state or force its current state, which the help warns can behave unpredictably in combat. A script reads the worst combat status in a group: 0 inactive, 1 non-combat, 2 guarding, 3 searching or suspicious, 4 definite enemy, 5 visible enemy, 6 engaging. \[C, C20HSDOC\]
- An encounter groups its squads into platoons. A platoon is attacking or defending, and its squads use their attacking or defending letter sets to match. \[C, C20SCNRF, C20HSDOC\]
- A platoon rule says when the state flips: never; strength at 75%, 50% or 25%; anybody dead; 25%, 50% or 75% dead; all but one dead; or all dead. Strength is the fraction of total health across the platoon. \[C, C20SCNRF\]
- A second rule of the same kind triggers a maneuver: each squad of the platoon moves into its named maneuver squad and takes that squad’s firing positions. Platoon flags flee or say the advancing line when maneuvering, or start defending. \[C, C20SCNRF, C20HSDOC\]
- Scripts force attacking or defending, order a retreat or a maneuver (their help text is identical), and switch the maneuver rule off, after which it fires but nobody changes squad. They can ask whether a platoon, or any platoon of an encounter, is attacking. \[C, C20HSDOC\]
- Migration moves all or part of an encounter into another, optionally with the movers saying their advance or retreat line; another form moves named units or a vehicle. \[C, C20HSDOC\]
- Scripts switch an encounter’s respawning on or off, spawn one extra actor into an encounter or squad, and refill a group’s health and grenades. \[C, C20HSDOC\]
- No source defines the respawn fields. Modders treat the minimum and maximum as the squad’s size when it refills and the total as a lifetime cap, and report extra actors when the fields were left at 1; their advice conflicts. \[C, HMRESP; seen only in search excerpts\]
- Halo 2 scripts drop Halo CE’s respawn, spawn-one, attack, defend, retreat, maneuver and follow functions, and add a count of actors spawned so far and setting a squad’s orders. \[C, C20HSC2\]

**Orders and triggers (Halo 2).**

- An order has flags (locked, always active, strict area definition, follow the closest player, follow a squad, active camouflage, suppress combat until engaged, inhibit vehicle use), a forced combat status, an entry script, a follow squad and radius, a primary area set, a secondary set switched on by triggers, and allowed special movement such as jump, climb, vault, mount, hoist and wall jump. \[C, ASMTAGS; community reverse engineering\]
- Each area in an order’s set is typed default, search or goal, so search areas are named per order. \[C, ASMTAGS; community reverse engineering\]
- An order ends through endings, each a next order, an AND or OR of triggers that can be negated, a delay and a dialogue event. \[C, ASMTAGS; community reverse engineering\]
- Triggers combine conditions with AND or OR and can latch on. Conditions test how many are alive or fighting, strength, sighting an enemy or the player, ticks elapsed, being alerted by a squad, a script’s result, players in a volume, combat status, arrival, being in a vehicle, a player’s distance, time since the player last fired, and whether saving is safe. \[C, ASMTAGS; community reverse engineering\]

**Searching (Halo CE to Halo 3).**

- A Halo CE encounter’s search behaviour is normal, never or tenacious, and a squad flag forbids searching. No source says what tenacious changes or how long a search lasts. \[C, C20SCNRF\]
- Each hard-coded Halo CE actor type sets when to search at the target’s position, when to pursue and when to search pursuit positions, each always, not when in a group, or never, and whether it is a pursuit controller. \[C, C20ATD; community reverse engineering\]
- Elites and Hunters search at the target always but pursue only when not in a group. Grunts, Engineers, crew, combat forms and Sentinels always search; Jackals never search at the target but always pursue; Marines, infection forms and mounted weapons never search; carriers search only at the target. Elites, Hunters, combat forms and carriers are pursuit controllers. \[C, C20ATD; community reverse engineering\]
- Halo CE actors set a time range searching at the target’s position, a time range at each pursuit position, pursuit-position counts for normal and coordinated searches, a delay before uncovering, and how long a hidden target must stay unseen before hiding. \[C, C20ACTOR, HMACTV; meanings of the first three from one forum post\]
- Halo CE actor flags make actors sneak while uncovering a target or a pursuit position, briefly shoot where an unseen target was last seen, or not shoot corpses, so corpse shooting already existed. \[C, C20ACTOR\]
- Halo 2’s presearch ends after a maximum time, or after a minimum time once the target is outside a certainty radius; suppressing fire ends the same way. It also has a maximum uncover distance and a chance per second to throw a grenade to flush the target. \[C, ASMCHAR; community reverse engineering\]
- Halo 2 suppressing fire ends quickly if the target moves and lasts long if it does not, to look like pinning it down. Searchers coordinate: one waits for others to finish their points, and one holds still to cover a friend who investigates. \[O, H2BEH\]
- Halo 2’s search has a time range and an uncover distance range, the lower bound hard and the upper soft, with flags to crouch while investigating and walk while pursuing. \[C, ASMCHAR; community reverse engineering\]
- After combat Halo 2 actors kneel by a dead friend, shoot enemy corpses and regroup. Alert means believing enemies are near without knowing where; idle actors wander between firing points, patrol one point per area, or fall asleep. \[O, H2BEH\]
- Halo 3 adds search-forever and search-exclusively flags, a search distance from the actor’s firing positions (3 world units by default), an orphan offset (1.8) and a cap on how many lay suppressing fire at once. \[C, ASMCHAR; community reverse engineering\]
- Halo 3’s “certain” status is usually the first an AI drops to on losing sight, and decays quickly to “uninspected”, the searching status. \[C, C20H3AI\]

**Perception, berserk and panic (Halo CE to Halo 3).**

- Halo CE actors keep three perception times: in combat, guarding and out of combat. Halo 2’s help applies them when fighting or searching for that enemy, once alerted, and when unalerted, and adds a ready time range, a pause before engaging. Halo 3 keeps one, for an enemy at optimal range. \[C, C20ACTOR, ASMCHAR; community reverse engineering\]
- Halo 2 and 3 register surprise when a new enemy is first acknowledged within a set distance; Halo CE has a surprise distance and a panic-when-surprised flag. \[C, ASMCHAR, C20ACTOR; community reverse engineering\]
- A Halo CE actor may berserk when it is below a health fraction and one tick’s damage takes at least a set fraction of its maximum health. It berserks whenever an enemy comes within its berserk proximity, and may berserk with a set chance when a grenade or supercombining needles attach to it. \[C, C20ACTOR\]
- Halo CE flags make an actor always berserk, or always charge, while its platoon attacks, and make berserking use panicked movement; scripts force berserk and allow or forbid charging. A berserk actor uses its rank’s berserk firing pattern, firing ranges and melee ranges. \[C, C20ACTOR, C20AV, C20HSDOC\]
- Halo CE retreat inputs, besides the leader and friend chances: friends killed and friends retreating, retreat and cowering time ranges, a damage threshold for panic, and danger triggers for unreachable enemies, vehicles and players (never, visible, shooting, shooting near us, damaging us) with a time range. Flags panic in groups and panic or crouch to hide from an unopposable enemy. \[C, C20ACTOR\]
- Players report Zealots never rage in Halo CE, and that a high-ranking Elite’s death can make lower Elites charge. \[C, HPELITE; player observation\]
- Halo 2 and 3 characters can carry a separate berserk weapon, and a flag makes every charge a berserk. \[C, ASMCHAR; community reverse engineering\]
- Halo 3 adds a chance that a leader whose followers all died charges, a chance to berserk once shields are down scaled by range, a berserk cooldown after which an actor that lost its target calms, a flag forbidding berserk, and for combat forms a distance that forces berserk with a chance per second. \[C, ASMCHAR; community reverse engineering\]

**AI firing in more detail (Halo CE to Halo 3).**

- Halo CE has no accuracy ramp. For a set time after engaging a new target, a rank multiplies burst duration, burst separation, rate of fire and projectile error by new-target values, 0 meaning unchanged, after a first-burst delay. \[C, C20AV\]
- Halo CE ranks also have moving and berserk sets of the same four multipliers, surprise delay and fire-wildly times, and a chance and time to fire wildly while dying. \[C, C20AV\]
- A Halo CE burst starts at a random point left or right of the target, within an origin radius and an angle from horizontal, then sweeps back toward it by a return length at a return angle, capped by a maximum sweep rate; a negative length sweeps away. \[C, C20AV\]
- When a Halo CE target cannot be seen, a non-zero bombardment range offsets each burst’s aim point at random. \[C, C20AV\]
- Halo 2 characters can list per-weapon firing patterns that override their default pair. \[C, ASMCHAR; community reverse engineering\]
- Halo 3: a projectile fired silently adds no danger even when it passes very close; AI register danger only if they hear the shot. \[C, C20H3AI\]

**Halo 2’s AI taking a shot.** From the notes and code of the Halo 2 decompilation.

- A burst needs the actor to be aiming and the weapon raised. An actor crouching in a vehicle, or stunned, cannot fire, and a grenade attempt comes before gunfire. \[C, H2DEC; community reverse engineering\]
- Tracking and leading are separate corrections to the point saved when the burst began. Tracking adds a share of how far the target has moved since; leading adds the target’s velocity times the flight time times a share. \[C, H2DEC; community reverse engineering\]
- For an explosive shot the actor keeps a safety distance of the blast radius plus one world unit from the aim point, and does not fire with a friend inside it. \[C, H2DEC; community reverse engineering\]
- Before each shot it tests a straight line to the aim point for friends on foot in the way, players included, even when the shot arcs. A blocked line lengthens the burst by a tick rather than using it up. \[C, H2DEC; community reverse engineering\]
- Sight is tested about three times a second when no stored result exists, and a burst already under way skips the sight, range and aim checks. \[C, H2DEC; community reverse engineering\]

**How Halo 2’s AI decides.** From the notes and code of the Halo 2 decompilation.

- The behaviour tree is walked from the root every tick. The behaviour already running speaks first, then the earlier children that may interrupt it. \[C, H2DEC; community reverse engineering\]
- A child that cannot start is barred for that tick and its parent chooses again, so a failed choice costs no time. \[C, H2DEC; community reverse engineering\]
- The root’s order is: reeling from a blast; command script; dive, smash an obstacle, retreat, avoid danger; leave, stop or crouch in a vehicle; cover; enter or flip a vehicle, fetch a gunner; combat; a driver’s evasion; after combat; idle. \[C, H2DEC; community reverse engineering\]
- Cover and retreat never start on their own merit. Each has a list of reasons that start it. Retreat: low shield, pressure, a close target, outmatched, an overheated weapon, surprise, a leader’s death, a comrade’s death. Cover: pressure, a close or stronger target, one that cannot be reached, damage to the vehicle, attack from behind. \[C, H2DEC; community reverse engineering\]
- Pressure is a smoothed measure of threat. Between two thresholds it sets a chance per tick, not a fixed trigger, and a cooldown follows. \[C, H2DEC; community reverse engineering\]
- Group actions, such as a joint search, are invitations. A leader invites candidates for a set time, nobody is forced, and too few takers ends it. \[C, H2DEC; community reverse engineering\]
- A grenade throw needs a target seen or just lost, a cooldown, a chance scaled by difficulty, a point in range and in front, no friend near it, and a clear arc. The last tenth of the flight is not tested. \[C, H2DEC; community reverse engineering\]

**What Halo 2’s AI knows and senses.**

- A target is unnoticed, perceived, just lost, remembered or being noticed again. “Just lost” lasts about a third of a second and ends early if the target moves a unit away. A target is remembered for 30 s, and news of it renews that. \[C, H2DEC; community reverse engineering\]
- Each actor makes only one full sight check a tick. The target that has waited longest goes first, and the current target’s wait counts for more. \[C, H2DEC; community reverse engineering\]
- A player with camouflage above 0.05 cannot be seen by enemies at any distance; other units need 0.8. Hearing still works. Friends see a camouflaged player within 4 units. \[C, H2DEC; community reverse engineering\]
- Two target postures cut sight range to 30% and 70%, unless a character flag ignores posture. Crouching is probably one of them (our inference). \[C, H2DEC; community reverse engineering\]
- The four sound types carry to 20, 45, 70 and 100% of the listener’s hearing range. It is less behind the actor, when less alert, and without a clear line, and a quarter in clusters with poor visibility. Closed doors can block a sound. \[C, H2DEC; community reverse engineering\]
- A clump of actors shares its target records, and a listener takes over another’s report only if it is newer. \[C, H2DEC; community reverse engineering\]

**How Halo 2’s AI scores targets and firing positions.**

- A target’s score is a sum. Range: 10 in the same vehicle or in melee reach, 7 within a unit, 5 in the weapon’s preferred range, 3 in its firing range. Awareness: 6 for a recent attacker, 5 for one in view shooting at the actor, 4 for one in view, 3 for one just lost, 2 or 1 for a memory. \[C, H2DEC; community reverse engineering\]
- Added to that: 5 / (1 + distance / 10); up to 3 for a stronger target; 10 if marked as a priority; 2 for the current target, so an actor does not keep switching; and up to 6 for what a friendly player in the same vehicle is facing. \[C, H2DEC; community reverse engineering\]
- In combat a firing position gets 15 for a clear view of the target and 5 for a partial one. Without a view it is marked unfit. \[C, H2DEC; community reverse engineering\]
- A position also gets up to 8 for a walk of a good length, 4 for a cover edge toward the target, and up to 8 for a route that stays clear of the threat. A route that passes closer than 40% of the present distance to the threat marks it unfit. \[C, H2DEC; community reverse engineering\]
- Positions are sorted fit before unfit, then by score, so a marked one is still used when nothing better exists. \[C, H2DEC; community reverse engineering\]
- Only a teammate’s position can be taken over, and only when that teammate is at least a unit from it and twice as far away as the actor. \[C, H2DEC; community reverse engineering\]
- A flyer gives 15 to a position it can reach in a straight line. Otherwise it follows a linked group of flight points, from the entry to the exit with the shortest total. \[C, H2DEC; community reverse engineering\]

**Who speaks in Halo 2.**

- Every line that fits an event becomes a candidate with a weight. Those under 80% of the best are dropped, and one of the rest is drawn at random by weight. \[C, H2DEC; community reverse engineering\]
- Each side has its own queue, with 15 lines between them, and lines start at least 0.2 s apart. Speakers near a player and in front of them are preferred, and a unit that spoke last counts half. \[C, H2DEC; community reverse engineering\]

**Other behaviours.**

- Styles are approved lists of allowed and disallowed behaviours that a designer can apply to a squad. \[P, AI2\]
- Formations are scripted and usually break when the group notices an enemy. \[O, H2AI\]
- Ambient creatures are simple flocks confined to a designer-placed volume, with no perception. \[O, H2AI\] The design note planned that volume as a squashed sphere (a centre, a horizontal radius and a height) in which members wander and turn back at the edge, for distant birds or ships overhead; the shipped flock is bounded by a trigger volume. \[O, H2AI; C, ASMTAGS; community reverse engineering\]
- In Halo 2, an actor goes berserk when every nearby ally of its kind is dead or it is stuck with a plasma grenade. \[O, H2BEH\]
- In Halo 2, losing a target starts a presearch (uncover, suppress the last-seen spot, or a grenade to flush it out), then a search ending at an open point near where the target was lost. \[O, H2BEH\]
- In Halo CE cinematics, at least 60% of character movement came from AI or from playbacks of a developer’s recorded input. \[C, H1COMM\]

**Flying AI.**

- Halo CE: actors and bipeds have a flying flag, and a rank flag lets an actor shoot while flying. Sentinels and the Monitor share one hard-coded actor type. \[C, C20ACTOR, C20BIPED, C20AV, C20ATD; community reverse engineering\]
- Halo 2: flyers use a waypoint network beside the ground navigation mesh, with flying, landing and perching body states. Isla’s original slides say the same and no more; no Bungie source describes how the network is built or searched. \[S, H2SPACE, ISLAWART\]
- Halo 2 already has flight hints: plain lists of 3D points placed by designers, with areas pointing at single points on them. They are probably the airborne network H2SPACE describes, though no source says so. \[C, ASMTAGS; community reverse engineering\] They sit in the BSP’s user-placed hints with no reference frame and no flags, unlike jump, climb and well hints, and Halo 2’s compiled link types include no flight type, so they are probably not sector links (inferred). Halo 3 moves them into the scenario’s AI hint data. \[C, ASMTAGS; community reverse engineering\]
- Halo 3: flight hints are designer-drawn point paths that flying AI follow without firing positions, and areas can be vehicle-only. Flood and well hints let creatures cling to walls and ceilings. \[C, C20H3PATH\]
- Halo 3: distant flocks are simple rule-driven flyers kept out of the AI budget. \[P, FILMS\] A 2007 update adds that Isla built this flocking for air battles seen in the distance, and that the craft are real: if they shoot each other they explode, and a lucky rocket can hit one. They are for show; when the player is in aerial combat, the regular AI fights, tuned for fun rather than spectacle. Flocking birds are cheap and are removed when hit. \[P, BWU070323\]
- Halo 2: areas and firing positions can be flagged perch; squads can start flying or climbing; sectors are flagged as floor, wall or ceiling. \[C, ASMTAGS; community reverse engineering\]
- From Halo CE, a flying biped has a bank angle with apply and decay times, a pitch ratio, a top speed and a sidestep speed that caps both sideways and vertical motion, acceleration, deceleration, turn rate and turn acceleration, and a crouch speed modifier. Halo 3 adds “use world up”. Idle flyers wander. \[C, C20BIPED, ASMTAGS; O, H2BEH; community reverse engineering\]
- Halo 2’s AI driving fields name their vehicle style. The Banshee has an oversteer angle and look-ahead avoidance. Dropships have a cap on steering change per tick, a sideslip distance inside which they strafe rather than turn, throttle blending, and a throttle scale near the goal. \[C, ASMCHAR; community reverse engineering\] The throttle-blending help names Sentinels beside dropships, which suggests flying characters share the pilot tuning (inferred). \[C, ASMCHAR; community reverse engineering\]
- Halo 2: the dropship pilot is an ordinary squad spawned off-map, its points kept close together, with the last one turning the troop door to the drop. A recording can end by hovering. \[C, C20H2DROP, C20HSC2\]
- Reach gives flyers their own behaviour subtree (approach, cover, evade, tail, strafe) and volume avoidance. \[C, ASMTAGS, ASMCHAR; community reverse engineering\]
- Halo 2 flocks as shipped are bounded by a trigger volume, with sources that release boids and sinks that remove them; Halo 3 adds perching and flocks fighting each other. \[C, ASMTAGS, C20HSDOCX; community reverse engineering\]

**Flying AI in more detail (Halo CE and 2).**

- Halo CE bipeds can export “flying velocity” as a function input, so models and effects can react to flight speed. \[C, C20BIPED\]
- The Halo CE actor has a “free flying sidestep” distance beside its pathfinding radius, unexplained by any source. The rank flag “can shoot while flying” also lets grounded AI shoot while jumping or falling. \[C, C20ACTOR, C20AV\]
- Halo CE encounters have a “3D firing positions” flag. Each firing position stores a position, a group letter, and a cluster and surface index filled in at build. \[C, C20SCNRF\] Modders report that Sapien logs a warning when a flying actor, a Sentinel in their case, is placed in an encounter without the flag, and that ticking it fixes the warning. So the flag is meant for flyers, though what it changes inside the engine is unknown. \[C, HMSENT\]
- Halo CE scripts have no fly-to function; vehicle functions cover loading, unloading, seats and recordings. \[C, C20HSDOC\]
- Halo CE’s vehicle AI help: the destination radius is how close a pilot gets before it searches for another destination, so pilots keep choosing new ones rather than holding a point; the sideslip distance is the largest distance a floating vehicle’s AI may move freely; the avoidance distance is how far it keeps from other units, and the pathfinding radius how far from pathfinding spheres. An “AI driver can sidestep” flag sits beside the flying and hovering flags. \[C, C20VEH\]
- Halo CE command-list steps have no fly action, and each command-list point stores a surface index filled in at build, so command points are tied to ground surfaces. \[C, C20SCNRF\]
- Halo CE’s developer commentary says the Monitor had no custom animations or recordings in his first cutscene and could only be scripted to look at points; in a later one Staten notes him flying to his points and hitting his marks. \[C, H1COMM\]
- Sentinels and the Monitor are flying bipeds on c10, c20, c40 and d40, and Engineers on b30. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- Halo CE plane and fighter vehicle types obey the level’s soft vehicle floor and ceiling. The AI driving help adds a charge repeat timeout, a strafing abort range at which the pilot breaks off a charge, a steering maximum, a throttle maximum where 0 means full speed, and an unexplained “move position time”. \[C, C20VEH\]
- Halo 2 has a “flight wander” idle behaviour, a Sentinel group whose “enforcer weapon control” switches the Enforcer’s weapon by range and whose “grapple” boosts over a target in a vehicle, and “cure isolation”, which tries tricks to get an actor stranded on unwalkable ground back onto walkable sectors. \[O, H2BEH\]
- Halo 2 areas list pairs of flight hint and point index. Area flags are vehicle area, perch and manual reference frame; firing-position flags are open, partial, closed, mobile, wall lean, perch, ground point and dynamic cover point. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 sectors also carry walkable, breakable, mobile, step and interior flags, and the help says an “unstoppable force” pushes vehicles back past the BSP’s vehicle floor and ceiling. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 movement flags include “perch” and “has flying mode”, and engage flags “engage perch” and “flight fight constant movement”. A throttle scale and Perlin noise give swarms random throttle, zeroed below idle or combat thresholds. \[C, ASMCHAR; community reverse engineering\]
- Halo 2 moves the “3D firing positions” flag onto the squad, beside never search, blind, deaf, braindead, respawn and initially placed. Halo 3’s squad flags list only blind, deaf, braindead, initially placed and units not enterable by the player, so the flag is gone (inferred from the field list). \[C, ASMTAGS; community reverse engineering\]
- The Halo 2 creature object, which swarms and flocks are made of, has a flying flag and the biped’s flying block, an impact damage reference and a time after death before it destroys itself. Swarm characters add a scatter radius (how close to the target the swarm scatters), a scatter time and an unexplained “hound distance” range. \[C, ASMTAGS, ASMCHAR; community reverse engineering\]
- Halo 2, Halo 3, ODST and Reach scripts have `cs_abort_on_damage` and `cs_abort_on_alert`, each taking a boolean. \[C, C20HSC2, C20HSDOCX\]
- Halo 2’s `cs_fly_to` flies to a point and stops there within an optional tolerance, `cs_fly_to_and_face` then turns to face a second point, and `cs_fly_by` passes through a point without stopping. Halo 3 adds `vs_` forms of each. \[C, C20HSDOCX\]
- Halo 2’s pilot block also has a deceleration distance, idealised turning radii, a Banshee minimum urgency (the least share of the steering cap a turn may use), throttle floors near the goal, near a turn and when facing away, a per-tick throttle change cap, a theoretical top speed and an error scale on wanted against actual speed. \[C, ASMCHAR; community reverse engineering\]
- Halo 2’s charge fields set a tight-angle distance and angle, a repeat timeout, a look-ahead time to predict contact and abort, and consider and abort distances. The block also sets a ram timeout and a paralysis time after a ram, and vehicle cover after recent damage with flee and boost distances. \[C, ASMCHAR; community reverse engineering\]
- Halo 2 debug switches cover vehicle avoidance, a vector-avoidance family, vehicle turns, flocks and oversteer, and a script cancels AI oversteer to work around one bug. Banshee tricks such as loops, rolls and strafe boost are Halo 2 debug globals that Halo 3 moves into the vehicle tag with a dive speed scale. \[C, C20HSDOCX, ASMTAGS; community reverse engineering\]
- Isla’s retrospective and GDC 2005 paper, Dyckhoff’s 2007 deck, the Halo 3 objectives deck and Butcher’s 2004 interview on Halo 2’s AI, whose pathfinding answer covers only ground obstacles and object size, say nothing about flying AI. Dyckhoff’s 2010 interview speaks only of Reach (see Flying AI in Reach). \[P, AIRETROP, AI2, DYCK07, AI3, HSWAI\]

**Flocks and perching (Halo 2 to Reach).**

- A Halo 2 scenario flock has a BSP, a bounding trigger volume with hard-boundary and start-stopped flags, an ecology margin, sources with a position, direction, radius and weight, sinks with a position and radius, a production frequency, a scale range, a creature, a boid count range, steering weights and a script name. \[C, ASMTAGS; community reverse engineering\]
- Boid steering is a weighted sum of flying forward, flying level, heading for sinks, avoiding neighbours, aligning with neighbours inside a perception angle, staying near the flock centre between two radii, and avoiding danger such as the player. A boid moves only once the summed weight passes a threshold. \[C, ASMTAGS; community reverse engineering\]
- Bungie’s tag notes recommend Sentinel-sized defaults (neighbourhood radius 6, avoidance radius 3, forward and alignment 0.5, avoidance 1, leveling 0.1, perception 120°, throttle 0.75 to 1) and a neighbourhood radius of 0 for large or streaming flocks, which skips the neighbour terms and is much cheaper. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 scripts start and stop a flock producing boids and create and delete it. Halo 3 scripts swap a flock’s definition and make a perched flock take off; Reach destroys flocks, limits one to a targeting group and moves destinations to AI points. \[C, C20HSDOCX\]
- Halo 3 moves the boid settings into a flock tag. Placements add not-initially-created, initially-perched, one-creature-per-source and scared-by-AI flags, ground sources, distances over which creatures grow near sources and shrink near sinks, and an enemy flock. The tag adds a chase weight, a pursuit distance, a lock-on time and a kill chance per second. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 movement flags add “climb”, “prefer wall movement” and “keep moving”; characters gain a throttle damping value and an unexplained “flocking properties” block. \[C, ASMCHAR; community reverse engineering\] That block holds five fields with no help text: a deceleration distance, a normalised speed, a buffer distance, a throttle threshold range and a deceleration stop time; Reach keeps it unchanged. \[C, ASMCHAR; community reverse engineering\]
- Halo 3’s style lists “perch” among general behaviours, “flight wander” among idle ones, and a “buggers” group, probably Drones by their nickname. Its firing-position evaluator has a “perch preferences” term, so a perch is probably scored like any firing position (inferred). \[C, C20H3STYLE, C20HSDOCX\]
- Halo 2’s design notes planned “climbable” and “hang down and shoot from me” hint types, early forms of the wall and ceiling perching Halo 3’s flood hints deliver (inferred). \[O, H2ENG\]
- Halo 3’s `ai_dont_do_avoidance` turns off an AI’s vector avoidance while flying, so flyers steer round obstacles locally; Halo 2 already has vector-avoidance debug views. Halo 3’s firing-position evaluator switches include “3D path available”, “directional driving” and “hint plane” beside “perch preferences”, so a flyer’s candidate point is probably checked for a 3D path (inferred from the name only). \[C, C20HSDOCX\]
- Halo 3 firing positions add a sector index, a facing, posture flags (corner left, corner right, bunker) and a second BSP index; areas add a computed mean point, a standard deviation and 256 bits of cluster occupancy. Halo 2’s area “perch” flag is an unnamed bit in Halo 3’s field list. \[C, ASMTAGS; community reverse engineering\]
- Halo 3’s engage block adds “reposition bounds”, how long an actor stays at a firing position before moving, 6 to 7 s when left at zero. With “flight fight constant movement” it probably sets how often a flyer picks a new point (inferred). \[C, ASMCHAR; community reverse engineering\]
- Halo 3 areas gain a “turret deployment area” flag and a BSP index on flight-hint references, and a debug switch draws each area’s flight hints. Drones and Pure Forms climb and fight from walls through flood hints, which need “climb” and wall-perch animation modes. \[C, ASMTAGS, C20HSDOCX, C20H3PATH; community reverse engineering\]
- Halo 3’s character vehicle block adds snap-facing (Ghosts), throttle-to-target (Hornets), stationary-fight (tanks) and keep-moving flags, a “destination behind angle” past which the vehicle slides round to a point behind it, a skid scale for turning early at speed, and soft and hard caps on chargers of that vehicle per task. \[C, ASMCHAR; community reverse engineering\]
- Players report Drones cannot fly for ever and land on a wall or the ground, where they are weaker, and that ODST Drones sleep hanging from ceilings until shot or touched. \[C, HPDRONE; player observation\]
- Reach scripts can make a stuck flying vehicle kill itself below a velocity, and debug switches draw flying movement vectors, the cone used when tailing a target, flying cover and flying areas. \[C, C20HSDOCX\]

**Flying AI in Reach.**

- Dyckhoff: drivers and infantry choose from the same firing points, filtered by vehicle or infantry; infantry points are denser and lie inside buildings, and with no vehicle points in an area AI cannot drive there. Reach’s flying vehicles use a separate system, new in Reach, unrelated to firing points. \[P, DYCK10\]
- Reach’s flying movement is a weighted sum of vectors, which its help likens to firing-point evaluation: current facing, random perturbation, avoiding the containing volume, perturbation from the volume, attraction to cover points, flocking, the target, and keeping the target in its tail. \[C, ASMCHAR; community reverse engineering\]
- The same block sets how long to stay in an area before picking another, idle and cover reselect times, a cooldown between spline rides, and how far outside its volume a flyer may go before it is pushed back. \[C, ASMCHAR; community reverse engineering\]
- Its combat rules attack when the target nears the volume and break off home when too far outside it, drop to evade when too close, evade after enough recent damage, retreat when an enemy sits behind too long, and strafe from above with minimum, abort and timeout distances, within climb and dive limits, a shooting cone and a missile-dodge chance. \[C, ASMCHAR; community reverse engineering\]
- Reach vehicle flags add “can pathfind with avoidance only” and “use volume avoidance”, and a turn penalty on avoidance-volume paths is suggested at 1,000 world units in space and 5 on the ground, so Reach searches paths through avoidance volumes. \[C, ASMCHAR; community reverse engineering\]
- Reach hovering pilots wander round an anchor point: perturbation periods of 10, 7 and 5 s on the three axes, only below speed 0.4, throttle dropped to minimum when closing on the anchor faster than 0.2, throttle scaled between 0.25 and 2 units from it, and vertical throttle at least 0.2 by default. \[C, ASMCHAR; community reverse engineering\]

**Swarms and the Flood.**

- Halo CE: only infection forms are a swarm, with their own control routines; combat and carrier forms are ordinary actors. \[C, C20ATD; community reverse engineering\]
- Halo 2: swarms run a separate small tree: attack by leaping, support a combat form, infect, and scatter once enough have died. Infect sends an infection form to raise a dead Flood body. \[O, H2BEH\]
- Halo 2 and 3: a swarm character uses a lightweight creature object, with fields for the death count that scatters it and throttle noise. Halo 3 deletes a member that stays stuck too long. \[C, ASMCHAR; community reverse engineering\]
- Halo CE: a unit names an actor variant and count to spawn, and a flag makes its shields destroy infection forms. \[C, C20UNIT\]
- Halo 3: combat forms are raised again and again until dismembered. Scripts can suppress infection for a time. \[C, HPPOD, C20HSC3; player observation\]
- Halo CE: infection forms do not raise bodies. A form stays latched until its host dies, and energy shields pop it on contact. \[C, HPPOD\]
- Halo CE units have feign-death fields: a threshold, a time, a chance and a repeat chance. \[C, C20UNIT\] Community specs say a non-lethal hit after enough recent damage may make a unit feign death for the set time plus a random second, and combat forms have resurrect animations that only AI use. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- Players report a downed Halo CE combat form may get up after a few seconds unless explosives killed it, and that firing into the still body finishes it. So Halo CE’s “resurrection” is probably a feigned death, not a reanimation (inferred). \[C, BCFLOOD; player observation\]
- Halo 2: a combat form that loses both arms releases its infection form and collapses, and bipeds keep the feign-death fields. Halo 3 drops them, and characters gain an auto-resurrect flag and a weapon drawn on resurrection. \[O, H2BEH; C, ASMTAGS, ASMCHAR; community reverse engineering\]
- Halo 3: infection forms attach only to bipeds at or below 40% health unless a flag lifts the limit; a time range sets how long form and victim wrestle before the point of no return, and carriers have a spew chance and rate. \[C, ASMCHAR; community reverse engineering\]

**Leaders and pairs.**

- Halo CE: actors name a leader type and chances to panic when the leader or a friend dies. Grunts flee when their Elite dies. \[C, C20ACTOR, C20ATD; community reverse engineering\]
- Halo 2: the leader-dead and friend-dead chances apply only to deaths within 4 world units. \[O, H2BEH; C, ASMCHAR\]
- Halo 3: the highest rank in a task leads and stays back while followers fan out; the group waits for its order to attack. When the leader dies the group breaks: Brutes scatter or charge, Grunts flee, Jackals huddle. \[O, H3LEAD; C, C20H3OBJ\]
- Halo 3: kamikaze Grunts are a broken-group choice capped per group by difficulty. Scariness is the biped’s value plus its weapon’s. \[P, FILMS; C, ASMCHAR, C20H3AI\]

**Allies and the player.**

- Halo CE sets following per encounter. `ai_follow_target_players` follows the closest player, `ai_follow_target_unit` one named unit and `ai_follow_target_ai` an encounter, squad or platoon; `ai_follow_target_disable` stops it. \[C, C20HSDOC, C20HSC\]
- c20 warns that following only moves actors among the positions their current squad can use, so followers may need scripted migration to keep up across several groups of positions. Squads become automatic migration targets by a squad flag or by script, and c20 lists a community tutorial on making AI follow the player. \[C, C20HSC, C20SCNRF, C20HSDOC, C20SPG\]
- c20 quotes Chris Butcher: Marines have a rule to stand close to other Marines but not too close, which makes them look like a group. \[C, C20AI\]
- Halo 2: Marines follow within a zone through one order with several primary area sets, a follow radius of about 5 to 10 world units and “follow closest player”, and the AI switches among the sets as the player moves. Across zones the designer migrates the survivors into the next zone’s squad, since giving every squad every later order is impractical. \[C, C20H2ADV\]
- Halo 3 tasks have a follow mode (none, player, squad or “lead player”) and a follow radius. c20 says following moves AI between a task’s areas, not its firing points, that “lead player” is unresearched, and that a task following its own squad crashes the editor. \[C, C20H3OBJ, ASMTAGS; community reverse engineering for ASMTAGS\]
- Halo 3’s firing-position evaluators include “combat move near follow unit” and “cover near friends”; Reach adds friendly, friend bunkering, fireteam leader and flee to leader. Halo 2 and 3 characters have a “prefer to combat near friends” flag. \[C, C20HSDOCX, ASMCHAR; community reverse engineering for ASMCHAR\]
- Reach characters have a follow-unit buffer distance, how far outside a task’s follow radius an actor may stand before full avoidance applies, so the radius is a soft edge kept through position scoring. Halo 3 and Reach characters set follower positioning for when they lead (in front, behind or tight), a leader distance for combat range (0 means 4 world units), a hard limit beyond which no position is chosen (0 means 8), and a “leader independent positioning” flag. \[C, ASMCHAR, ASMCHARR; community reverse engineering\]
- Halo 3’s style lists “follow” and “cover friend” behaviours with no description. \[C, C20H3STYLE\]
- Isla named player following as one of a task’s behaviour controls, and tying allied and enemy fronts together as one of the objectives system’s difficulties. His retrospective lists a Marine not following, an AI taking the player’s Warthog and an ally getting into the wrong seat as costly wrong guesses about intent, and concludes the player needs a way to say no to an ally, a design problem rather than an AI one. \[P, AI3, AIRETROP\]
- Halo 3 player pickup: allies drive to fetch a player who needs a vehicle. Isla built it from a dedicated pickup task per encounter with a vehicle filter, a script test of whether the player needs a vehicle, the task’s follow-player option and a driver pickup behaviour. The shipped functions are `ai_player_needs_vehicle` and `ai_player_any_needs_vehicle`, with a debug view; their test is undocumented. \[P, AI3; C, C20HSDOCX\]
- Halo 3 task filters include “player in my vehicle” and “sighted player”, so a task can take only squads riding with the player. A task’s dialogue type makes AI speak on first entering it, with options such as follow player, leave player, enter vehicle and exit vehicle. \[C, ASMTAGS; community reverse engineering\]
- Halo 3, per Bungie: with the player driving, the AI gunner aims where the player’s camera points, so the player picks targets by steering and looking. Marines judge an approaching vehicle’s aim and speed and dive only when truly at risk, where Halo 2 Marines scattered from any fast vehicle, and they get in and out faster. \[P, BWU070316\]
- Halo 3 globals scale the damage AI weapons do to other AI three ways: on foot, in a vehicle, and in a vehicle with the player. Dialogue gains “invite vehicle”, “invite vehicle driver” and “invite vehicle gunner” lines. \[C, ASMTAGS; community reverse engineering\]
- Halo CE actor flags include “crouch when in line of fire” beside avoiding friends’ line of fire. From Halo 2 a debug view draws whether AI stand in the player’s aim, and Halo 3’s evaluators score positions on lines of fire, but what AI do about the player’s aim is undocumented. Halo 3 adds a “player blocking” line. Players report Halo CE Marines seldom take cover and stand in the player’s or each other’s line of fire. \[C, C20ACTOR, C20HSDOCX, ASMTAGS, HPMARINE; community reverse engineering for ASMTAGS; player observation for HPMARINE\]
- From Halo 2 the player can swap weapons with Marines, who refuse an empty weapon and whose weapons never run out; Halo 3 adds swapping ammunition. Weapons carry a message for the swap. Marines cannot take some weapons, the Brute Shot and sword and in Halo 3 the gravity hammer and Sentinel beam, and do not dual wield. Halo 2 dialogue has “weapon trade better” and “worse”; Halo 3 adds “equal” and a character flag “don’t trade weapon”, and Reach a list of weapons a character will not trade. \[C, HPMARINE, ASMTAGS, ASMCHAR, ASMCHARR; community reverse engineering for the Assembly keys\]
- Mission-critical allies: on Halo CE’s first level, harming Keyes or the bridge crew brings five or six invincible Marines who kill the player, a scripted response. Johnson is invincible by design in Halo 2 and 3, and in Halo 3 he and the Arbiter are knocked down and get up after a while; some vehicle Marines are invulnerable for a stretch. Halo 3 and Reach characters have a “hero character” flag, and Halo 3 adds `ai_resurrect`. \[C, HPINVMAR, HPMARINE, ASMCHAR, C20HSDOCX; player observation for the Halopedia keys; community reverse engineering for ASMCHAR\]

**Betrayal and forgiveness.**

- Halo CE teams are default by unit, player, human, covenant, flood, sentinel and four unused, and scripts can change an encounter’s team. `ai_allegiance_broken` takes two teams, so the broken state belongs to the allegiance between teams, not to an actor (inferred from its arguments). \[C, C20SCNRF, C20HSDOC\]
- One player’s Halo CE timings on Easy: 2 kills forgiven after about 74 s, 3 after 110 s, 4 after 150 s and 8 after 5 minutes. Two kills take almost 2 minutes on Normal, 5 on Heroic and 11 on Legendary, so roughly 37, 55, 145 and 325 s per Marine killed. Firing back during the wait lengthens it. \[C, BCFORGIVE; player observation\]
- Halo CE Marines tolerate more kills while Covenant are near, at least 4 on the Silent Cartographer beach. The whole group turns and forgives together, any number of times, even underwater; if the player is out of sight, the forgiveness lines wait until the Marines see or hear the player. \[C, BCFORGIVE; player observation\]
- Halo CE dialogue has lines for the cycle (friend betrayed, alliance broken, alliance reformed, shooting a traitor) and for the player (damaged, hurt or killed a friend, a friend killed by a friendly player, sighting a friendly player, blocked). `ai_dialogue_triggers false` leaves only pain sounds, and scripts can make a group prefer the player or another group as a target. \[C, C20DLG, C20HSC\]
- Halo 2 and 3 dialogue patterns include “betray” and “forgive”, a “traitor” hostility between subject and cause, and conditions on whether the cause is the player or the player’s ally. \[C, ASMTAGS; community reverse engineering\]
- Halopedia: in Halo 2 the kills needed vary with the weapon and how they were shot, with no figure; in Halo 3 two kills turn the Marines in the area, who forgive after a while. \[C, HPMARINE; player observation\]
- Halo 3 and Reach scripts can fake a betrayal between two teams with `ai_allegiance_break`. Reach sets one object’s campaign team, makes listed objects immune to friendly damage, and has a character flag “critical betrayal” with no help text. \[C, C20HSDOCX, ASMCHARR; community reverse engineering for ASMCHARR\]
- Halo 3 and ODST scoring take 50 points per betrayal and 25 per player death, and the globals’ scoring block counts friendly deaths, player deaths and betrayals. Halo 2 and 3 globals keep Halo CE’s per-difficulty friend damage, vitality, shield and recharge scales. \[C, HPSCORE, ASMTAGS; community reverse engineering for ASMTAGS\]
- In Halo 2 only an alliance with the player’s team can break, only that team can break it, and only in the campaign. Acts against the ally add 1 or 3 to a count, and it breaks at 5. Two acts within a fifth of a second count once. \[C, H2DEC; community reverse engineering\]
- One is taken off the count every 10 s on Easy, 15 on Normal, 40 on Heroic and 90 on Legendary. Peace returns only when the count reaches zero, and hurting an ally starts the wait again. \[C, H2DEC; community reverse engineering\]

**Shields, camouflage and hearing.**

- Halo CE: players report the Jackal shield nearly ignores bullets, breaks under plasma or a charged plasma shot, and moves when the hand or feet are hit. \[C, HPJACKAL; player observation\]
- Halo 3: the bubble shield blocks fire but not sight, so AI had to reason about the difference. A character flag gives active camouflage, switched by behaviours. \[P, AIRETROP, DYCK07; C, ASMCHAR\]
- Halo CE: actors have a vision distance, central, peripheral and maximum angles, a hearing distance, and perception times. A unit’s constant sound volume sets how loud AI find it. \[C, C20ACTOR, C20UNIT\]
- Halo 3 tests: how far a sound carries scales with the listener’s hearing distance. Sight, gunfire, explosions, damage and allies under fire update a target’s position, shared only within a squad or task. Each AI tracks up to 20 props and 4 targets. \[C, C20H3AI\]
- Halo 3: nearby allies form clumps that share props, each keeping its own line of sight. \[P, DYCK08\]
- Halo CE: players report AI cannot see a camouflaged player who neither fires nor takes damage, and a fan page that enemies sense one without reacting, some species better. No source says how Halo CE sight reads the camouflage value. \[C, HPCAMO, HBOCAMO, C20ACTOR, C20AV\]
- Halo 2 scripts switch camouflage on for AI groups or units over a number of seconds and test whether any player is camouflaged or has a flashlight on, and an order flag camouflages a squad; no Halo 2 AI field reads camouflage. \[C, C20HSC2, ASMTAGS; community reverse engineering\]
- Halo 2 and 3 model how aware a target is of the actor, from 0 to 1, and an ambush fires when that awareness is below a threshold. \[C, ASMCHAR; community reverse engineering\]
- Halo CE to Halo 3 actors have a “can see in darkness” flag, so lighting affects sight, but no source says how darkness is measured or whether a flashlight counts. \[C, C20ACTOR, ASMCHAR; community reverse engineering\]
- Halo CE actors also have a “glass ignorance chance” from 0 to 1, unexplained. By the community spec Halo CE’s line-of-sight query skips two-sided surfaces, so its AI would see through glass that stops bullets; community testing finds Halo 3 AI cannot see through glass or shield walls, and Halo 3 characters have no glass field. The two readings disagree and neither is confirmed by a second source (see What each test hits). \[C, C20ACTOR, CHIMCOLL, C20H3AI, ASMCHAR; community reverse engineering, unreviewed for CHIMCOLL\]
- Halo 3 perception flags let a character ignore tracking projectiles, or minor ones. \[C, ASMCHAR; community reverse engineering\]

**AI in vehicles.**

- Halo 2: vehicle behaviours include entering with the player, boarding, ramming, cover, fetching a gunner, getting out when there is no driver, and flipping. “Vehicle fight” drifts around the target while shooting, and “vehicle charge” makes a strafing pass at it. Boarding fields set a maximum distance and target speed. \[O, H2BEH; C, ASMCHAR\]
- Halo 3: vehicle use moved out of the behaviour tree into state kept on the actor. The vehicle counts as territory, so AI wait to right it. Seat choice depends on the squad’s weapons. \[P, DYCK07, AIRETROP\]
- Halo 3: difficulty scales the chance to ram the player, and a task caps how many vehicles charge at once. \[O, H3DIFF; C, ASMCHAR\]
- Halo 2 also gets back into a vehicle it was flipped out of, leaves a driverless vehicle when danger comes, takes vehicle cover when shot from behind, strafes from danger, and has a Wraith crouch after enough damage. \[O, H2BEH\]
- Halo 3’s style toggles vehicle behaviours one by one: enter, board, fight, boost, charge, ram, several kinds of cover, avoid, pickup, exit, flip and turtle. A character’s boarding fields set a maximum distance, an abort distance, a maximum target speed and a time limit, and the globals set a boarding chance per difficulty. A per-vehicle block names a style and flags such as stationary fighting for tanks. \[C, C20H3STYLE, ASMCHAR, ASMTAGS; community reverse engineering\]

**AI driving and gunning.**

- Halo CE vehicle AI flags: weapon cannot rotate, does not require driver, driver enable, driver flying, driver can sidestep and driver hovering. Only the names are known; “driver enable” probably marks vehicles AI may drive (inferred). \[C, C20VEH, CHIMVEH; community reverse engineering, unreviewed for CHIMVEH\]
- Halo CE: an AI driver steers through the same inputs as a player. Each tick the vehicle reads its driver’s forward and sideways throttle, wanted facing and buttons, from an AI only once it has finished getting in or out. The vehicle takes its driver’s team, and with no driver throttle is 0. \[C, CHIMVEH; community reverse engineering, unreviewed\]
- Halo CE: a gunner or invisible seat aims the vehicle’s own weapon. Each tick, while the gunner is a player or an AI not getting in or out, the vehicle takes the gunner’s aim and triggers and fires the weapon as the shooter. A vehicle’s weapon is readied and invisible from creation, its effects use the vehicle’s markers, and a unit holds up to 4 weapons. \[C, CHIMVEH, C20UNIT; community reverse engineering, unreviewed for CHIMVEH\]
- Halo CE: a weapon tag names “actor firing parameters”, an actor variant, and only the vehicle guns fill it: the Warthog gun names a Warthog gunner variant, the Ghost’s a Ghost pilot and the Scorpion’s a Scorpion pilot. So an AI on a turret probably fires in the gun’s style, not its own rank’s (inferred). \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo CE weapons have two fields only AI read, a minimum target range and a looking-time modifier: 2 and 3 on the Warthog gun and Scorpion cannon, 2 and 0 on the Ghost gun. A flag makes a non-player’s melee use the weapon’s melee damage, and “attacks automatically on bump” is read only by AI. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo CE units have an AI vehicle radius and an AI danger radius that no source explains; they are presumably how far AI on foot keep from, or dive from, the vehicle (inferred). Seat flags include “not valid without driver” and “allow AI noncombatants”, and a unit flag “causes passenger dialogue” is unexplained. \[C, C20UNIT, CHIMOBJ; community reverse engineering, unreviewed for CHIMOBJ\]
- Halo CE actors have a “disallow vehicle combat” flag, and the rank’s “prefer passenger seat” flag takes a passenger seat over a gunner seat. Squads have no vehicle, seat or weapon fields, so vehicles are reached only through scripts, command lists and the ride-with-player flag. The GDC 2002 talk lists entering a vehicle among the choices each race’s decision code makes, and vehicles among what a firing position is scored against. \[C, C20ACTOR, C20AV, C20SCNRF; P, AIGDC02\]
- Halo CE scripts: `ai_vehicle_enterable_distance`, `_team`, `_actor_type` and `_actors` let actors get into a vehicle on their own, and `ai_vehicle_enterable_disable` stops it. `ai_vehicle_encounter` makes riders join a vehicle’s encounter or squad, and its help warns that a vehicle several teams may drive needs its own encounter. `ai_go_to_vehicle` sends a group to seats matched by name, `ai_going_to_vehicle` counts those still on the way (0 on the same tick if the vehicle is flipped), and `ai_exit_vehicle` takes a group out. `ai_braindead_by_unit` on a vehicle already includes its built-in guns in Halo CE. Debug views show enterable vehicles, vehicle avoidance, grenade decisions and gun positions. \[C, C20HSDOC, C20HSC\]
- Halo 2 behaviours beyond those above: “vehicle entry engage impulse” puts a fighting actor into a nearby free vehicle; “damage vehicle cover” runs after enough recent damage to the vehicle, and vehicle cover drives to a far point that preferably still sees the target; “anti-vehicle grenade” throws at vehicles from on foot. Halo 2’s style also lists “vehicle engage patrol” and “vehicle engage wander”, undescribed. \[O, H2BEH; C, ASMTAGS; community reverse engineering for ASMTAGS\]
- Bungie’s account: in Halo 2 an actor’s vehicle was passing state in the behaviour stack, so an interrupted entry forgot the vehicle and several actors were hard to coordinate, and an AI that tipped its vehicle got distracted and wandered to the nearest fight. Halo 3 keeps a vehicle record on the actor instead (the vehicle, the seat and the entry point, with attach and detach impulses and entry and exit behaviours), which the enter, flip and pickup behaviours share. Bungie found it far more robust, easier for designers and better tied to scripts. \[P, DYCK07, AIRETROP\]
- From Halo 2 the vehicle tag keeps only the AI flags. The driving numbers live on the character, in a block keyed by unit that names a style per vehicle, so handling depends on who drives. The help names the vehicles each field is for: pathfinding radius for ground vehicles; turning radii for the Warthog, Pelican and Ghost; oversteer, look-ahead and minimum urgency for the Banshee; sideslip for the Ghost and dropships; throttle floors for the Warthog and Ghost. \[C, ASMCHAR, ASMTAGS; community reverse engineering\]
- The block also has an allowable aim deviation angle, turtling (a recent-damage threshold, a minimum time and a timeout), cover after vehicle damage, an obstacle size the vehicle ignores, probably ploughing through smaller objects (inferred from matching size names), and a “passengers adopt original squad” flag. Reach adds a reverse-throttle cap, a skid throttle floor, a chance to charge a target in armour lock, a shield threshold for flying cover, and unexplained “target equality”, “don’t face target” and “override aiming limits” flags. \[C, ASMCHAR, ASMCHARR, ASMTAGS; community reverse engineering\]
- Reach’s firing-position evaluators include vehicle move distance, vehicle pickup and vehicle hide cover, so Reach drivers pick destinations by scoring, like infantry. \[C, ASMCHARR; P, DYCK10; community reverse engineering for ASMCHARR\]
- A Halo 2 squad and each starting location can name a vehicle type and variant, initial primary and secondary weapons and a grenade type, and a location picks a seat type: default, passenger, gunner, driver, small or large cargo, no driver or no vehicle. Halo 3 moves these to fire teams, sets character and weapon per fire team in the editor, adds initial equipment, and gives starting locations “vehicle destroyed when no driver” and “vehicle open” flags; ODST’s Wraith exploding when its driver dies or leaves fits the first (inferred). \[C, ASMTAGS, C20H3SPAWN, HPHIJACK; community reverse engineering for ASMTAGS\]
- Halo 2 and 3 scripts place one squad in another’s vehicles, count a squad’s vehicles and riders, and return the squad of the vehicle a player rides; Halo 3 also returns the AI manning the nth turret on an actor or its vehicle. Reach scripts can stop actors in vehicles targeting an object, with help text that reads the reverse of the name, and forbid grenades at an object. \[C, C20HSDOCX\]
- Halo 3 task filters include infantry, vehicle and single vehicle types from the Scorpion to the Mongoose. The style list adds “enter vehicle”, “vehicle enter impulse”, “flip impulse” and “fight at boost”, and Reach adds “switch to friendly vehicle” and “suppressing fire vehicle”. \[C, ASMTAGS, C20H3STYLE; community reverse engineering for ASMTAGS\]
- Players report Halo 3 Marines flip a Mongoose or Ghost alone, a Warthog with three and a Scorpion with five, and shoot more accurately from vehicles than in Halo 2; ODST’s Marines drive and path better. Halo CE Marines cannot drive the Warthog or Scorpion, only ride, and Halopedia says they can pilot a Ghost clumsily. \[C, HPMARINE; player observation\]

**AI weapons, ammunition and equipment.**

- Halo CE: an actor variant names exactly one weapon, so a different weapon means a different variant, and one Elite rank has separate plasma rifle and needler variants. A variant flag, “cannot use ranged weapons”, stops the actor firing even with a weapon in hand. \[C, C20AV, CHIMOBJ; community reverse engineering, unreviewed for CHIMOBJ\]
- Halo CE: a variant’s grenades are a random count at spawn of its one grenade type, used up unless “unlimited grenades” is set. A rate of fire of 0 makes the actor hold the trigger, so the weapon spins up to full rate and a charging weapon holds its charge until the burst ends; any other value taps at that rate, which can be slower than the weapon allows. \[C, C20AV\]
- Halo CE: AI reload but do not use up reserve ammunition. A finished reload draws on the reserve only for a player’s weapon, only a player’s shot drains a plasma battery, and an AI’s heat is clamped at the overheat threshold where a player’s is clamped at 1. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo CE: Marines cannot pick up weapons, health packs or ammunition. A variant can name equipment to drop on death, which no campaign character on the disc uses. \[C, HPMARINE, C20AV, CHIMOBJ; player observation for HPMARINE; community reverse engineering, unreviewed for CHIMOBJ\]
- Halo 2 behaviours: “scary target cover” sends an actor to cover from a target holding a scary weapon such as a rocket launcher; “overheated weapon retreat” runs when its weapon overheats; a berserking actor often throws away everything but melee weapons; “deploy turret” sets up a carried turret at a marked point. \[O, H2BEH\]
- Halo 2’s weapon attitude (default, normal, timid or aggressive) picks one of the character’s three combat ranges. From Halo 2 the character’s weapon block has a minimum firing range beside the range pairs, a “maximum special target distance” inside which it aims at named target regions of a vehicle or unit, and super-ballistic and ballistic-arc settings. \[C, ASMTAGS, ASMCHAR; community reverse engineering\]
- From Halo 2, grenades have an ideal and a maximum throw speed, a chance per second, a delay after each throw, a chance per second to flush a hidden target, a chance to throw at vehicles, a starting count range and a chance to drop none; Halo 3 adds the Brute spike and firebomb grenades. Halo 3 characters have a “don’t stow weapon” flag, and Halo 2 and 3 weapons a “cannot be used by player” flag for AI-only weapons. \[C, ASMCHAR, ASMTAGS; community reverse engineering\]
- Halopedia says downed Halo 3 NPCs pick up the nearest weapon. Apart from that, no source describes AI picking a weapon up or choosing a better one in any game, and Halopedia shows Halo 2 Marines who sometimes refuse an offered weapon and stay unarmed. \[C, HPNPC, HPUNARM; player observation for HPUNARM\]
- Halo 3 and Reach characters list equipment they may use. Each entry has a relative drop chance, an empty entry being the chance of none, and uses, each with a when (combat, cover, shield, health, uncover, berserk, investigate, anti-vehicle), a how (attach to self, throw at enemy, throw at feet, use on self; Reach adds stop using) and skip fractions by difficulty. \[C, ASMCHAR, ASMCHARR; community reverse engineering\]
- Equipment tags tell AI how to react: a danger radius, a “dangerous to AI” flag, a minimum distance to a target for throwing it, an awareness time (how long its user goes unnoticed), and “never dropped by AI”, which deletes it when its actor dies; Reach adds a noise adjustment and a dialogue type. \[C, ASMTAGS; community reverse engineering\]
- In Halo 3 the Brutes are the enemies who use equipment, ODST keeps equipment for Brutes only, and a task can inhibit equipment use. Halopedia reports Reach Brutes using armour lock and evade. \[C, HPEQUIP, HPARMAB; O, H3DIFF\]

**Other behaviours (Halo 2 and 3).**

- Halo 2 also has surprise, stalk, ambush, stun and turret deployment. Halo 3 replaced inserted stimulus behaviours with a static tree whose branches are gated. \[O, H2BEH; P, DYCK07\]
- From Halo CE to Halo 3, combat dialogue grew from 5,147 to 32,353 lines, and encounters from 10–15 to 20–30 characters. \[P, AIRETROP\]

**What characters say.**

- Halo CE: decisions and stimuli raise dialogue events many times a second, filtered by priority, context, uniqueness and relevance. The 57 events map to 166 dialogue types. The rarest triggers rank highest, speakers the player can see are preferred, and nearby characters can reply. \[P, AIGDC02, AIGDC02N\]
- Halo CE: a line depends on who hurt whom, their races, the weapon and how bad the damage was. AI coordination never uses dialogue, but often raises dialogue events. \[S, HBO3090; P, AIGDC02N\]
- Halo CE: the dialogue tag holds only sound references, grouped as idle, involuntary, hurting, killing, comments on the player, friends dying, grenades, replies, exclamations and status; a unit picks one of up to 16 dialogue variants. \[C, C20DLG, C20UNIT\]
- Halo CE: repeat gaps should be random, except for warnings that matter to play. Duplicate marine voices in an encounter are tracked and swapped. \[P, AUDIO02\]
- Halo 2 and 3: every vocalization has a priority on a 16-step scale from recall to death, flags to interrupt or cancel lower ones, queue and repeat delays, and separate skip fractions for normal speakers and the player. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 and 3: patterns map about 110 event types to vocalizations, with conditions on the speaker’s role, hostility, danger and state. Responses name who answers: a friend, an enemy, a listener, a peer or the leader. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 and 3: a vocalization can make speaker and listeners glance, freeze in place, show an emotion or gesture. AI comment when the player looks at them long enough. \[C, ASMTAGS, ASMCHAR; community reverse engineering\]
- Halo 2: about 385 dialogue states with 2 to 10 takes each, every cue tagged with how often it plays, which becomes a skip fraction. Halo 3 had about 290 states and 34,000 lines. \[S, AUDIO05; P, H3AUDIO\]
- Halo 2: scripted dialogue plays once; conditional dialogue repeats and may be interrupted. Scripts can switch combat dialogue off and ask whether it is safe to speak. \[O, H2AUDIO; C, C20HSC2\]
- O’Donnell found ducking alone was not enough; important information should come from more than one source. \[P, HEDGE03\]
- Halo CE conversations have a trigger distance and a “run to player” distance, which c20’s field list labels in seconds, surely a slip, plus lines addressed to the player and flags requiring the player to be visible or looking. \[C, C20SCNRF\]
- Halo 3 adds “praise”, “scold”, “thank” and “player multi kill” lines. Halo 2’s `ai_play_line_at_player` plays a line and turns the speaker’s gaze to the nearest visible player. Reach adds `ai_player_dialogue_enable` for the player character’s own combat lines, and its characters stop speaking when every player is beyond a set distance, 20 world units when left at 0. \[C, ASMTAGS, C20HSDOCX, ASMCHARR; community reverse engineering for the Assembly keys\]

**Guidance.**

- Build layer 1 as a priority-ordered behaviour tree with yes-or-no relevance, condition masks and temporary event-driven insertions. \[D\]
- Build layer 2 before tuning combat, because fallible knowledge is what makes stealth and flanking work. \[D\]
- Use the Halo 3 task tree for layer 3 from the start, and skip the Halo 2 orders model. \[D\]
- Keep all AI state in game-state pools and draw randomness only from the simulation’s seeded generator. \[D\]
- Read the two Dyckhoff talks listed in PUBS before finalising layers 1 and 2. \[D\]
- Keep Halo CE’s squad states as data: an initial and a return state per squad and starting location, move positions with weight and dwell, and named area sets per situation (attacking, defending, and their search and guard forms). A platoon-style rule over a group of squads flips attacking and defending by strength or deaths, summed in a fixed member order. Write respawning as one explicit rule, since Bungie’s is undocumented, with its counters in the block and every spawn through the object system. \[D\]
- Default a Halo CE-style command list to initiative and targeting off, with steps that turn them back on, and keep its status (none, finished, waiting, running) in the actor’s block entry. \[D\]
- Fly characters as ordinary bipeds with a flying flag and Halo CE’s flight block, moved kinematically to firing positions that may be off the ground and along optional designer point lists, with no flying navmesh. Steer AI-flown vehicles and flying characters with one pilot controller tuned by Halo 2-style fields: destination radius, deceleration distance, steering cap, oversteer bounds, sideslip, look-ahead avoidance and throttle blending. Flocks that affect play live in a fixed pool; purely ambient ones may run outside the simulation. \[D\]
- Keep Halo CE’s “3D firing positions” flag on the encounter or squad: Builder warns when an actor whose biped flies is placed without it, as Sapien does, and only 3D encounters skip snapping firing positions to the ground. A flyer picks a firing position by the usual weights and flies straight at it with ray-based vector avoidance using a fixed ray count, after one swept-sphere test rejects points it cannot reach directly. Flight-hint lists need no search: an area may name a hint point as its entry, and a flyer follows the list to it before taking the area’s positions. Reaching the destination radius, or a reposition timer like Halo 3’s 6 to 7 s, makes the flyer pick again; the timer and target point live on the actor in the block, and the draws use the seeded generator. Halo 3’s distant air battles, real craft the player could shoot, are the case for keeping flocks that affect play in the fixed pool. Reach’s volume-based weighted-vector flight is a later model for dogfighting vehicles, with its tuning in a tag block and its timers in the block. \[D\]
- Keep betrayal the Halo CE way: one record per allegiance pair in the block, at most 8, holding a broken flag, a kill counter and a forgiveness timer in ticks. The player’s kills of allies raise the counter, a threshold breaks the allegiance for the whole team, firing at allies while it is broken restarts the timer, and forgiveness time per kill and per difficulty sits with the difficulty scales; BCFORGIVE’s 37, 55, 145 and 325 s and a 2-kill threshold are starting values. Halo 3’s “cannot cause betrayals” flag covers accidents. The verbs are `ai_allegiance`, `ai_allegiance_remove`, `ai_allegiance_broken` and `ai_allegiance_break`. \[D\]
- Fill following the Halo CE way: a follow target per encounter (closest player, a unit or a squad) held as a handle in the block, a follow distance, the automatic migration squad flag, and positions chosen by the letter of those near the target. Add a soft margin past the distance, as Reach’s buffer does, so allies do not migrate back and forth at the edge. \[D\]
- Start vehicles closed to AI. Scripts open each by distance, team, actor or squad, kept in the vehicle’s block entry, and a vehicle can belong to a squad whose riders join it, with the variant flag for riding with the player. Add Halo 2’s two automatic exits, passengers leaving a driverless vehicle and drivers leaving when danger nears, and leave Halo 3’s pickup until tasks exist. \[D\]
- Let AI drivers fill the same control record as players, applied only once fully seated, so Phase 10 needs no separate AI vehicle interface. Keep driving tuning on the vehicle tag, Halo CE way, with Halo 2’s field names, and add a per-actor override only if two drivers of one vehicle must differ. Store an actor’s vehicle as Halo 3’s record from the start, a vehicle handle, seat index and entry point in the actor’s block slot, so an interrupted entry keeps its vehicle and checkpoints keep half-finished entries. \[D\]
- Give a vehicle weapon an optional AI firing block, as Halo CE’s turret guns name their own firing parameters; seat flags decide who aims the vehicle’s weapon. With the player driving, an AI gunner prefers targets near the player’s look direction, read from the recorded control record, not the camera. \[D\]
- Count the player as a friend in line-of-fire scoring, add Halo CE’s crouch-in-line-of-fire flag, and draw the in-the-player’s-aim check as a Builder overlay, along with enterable vehicles, AI seat reservations, each actor’s vehicle record and vehicle avoidance. \[D\]
- Keep `ai_cannot_die` and an `object_cannot_die` equivalent as instance flags in the block, with scripted kills still working; Halo 3’s resurrection reuses the planned safety test. Betrayal and forgiveness raise dialogue events on state changes in the block, while choosing and playing lines stays presentation, and forgiveness lines wait until the speaker sees or hears the player. \[D\]
- Ring’s “reload, never run out” is Halo CE behaviour, not a reading: AI magazines empty and reload, but reserve and battery never fall, and an AI’s heat clamps at the overheat threshold. Keep one weapon per actor variant; a starting-location override for weapon and grenade type, Halo 2’s cheapest addition, saves making variants. \[D\]
- Weapon trading, picking weapons up and Halo 3 equipment wait. Ring has no equipment type, so when equipment comes the developer decides between two options: expressing it on an existing type through tag fields, such as a weapon flag, or a new equipment type by amendment to Law 4. \[D\]

## Networking, replays and co-op

Blam uses two unrelated networking models: input-only lockstep where every machine runs the full simulation, and host-authoritative replication with client prediction for competitive play.

**Model A: synchronous lockstep.**

- Halo 1 LAN play sent only player inputs each tick, and every console ran the same deterministic simulation. \[P, NET12\]
- Any non-deterministic code, or any local-only effect that reaches the simulation, makes the machines diverge. \[P, NET12\]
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

Blam’s renderer was rebuilt for each console generation. Three ideas persist across the games: baked lighting, materials built from templates, and visibility from authored portals. All of it sits in the non-deterministic world view, reading game state and never writing it.

**Rules common to all games.**

- Rendering, sound playback and their caches are classed as world view, outside game state. \[P, NOTES2\]
- Animation is the exception among paged data. It affects simulation, so game state waits for it to load. \[P, NOTES2\]
- Importers keep art platform-independent, and GPU buffers are created at runtime. \[P, NOTES2\]
- Halo 2 content by tag count: about 12,000 sounds, 6,400 textures, 3,900 shaders, 2,000 render models, 1,100 effects and 900 animation sets. \[P, NOTES2\]

**Halo CE rendering.**

- Static lighting is an offline radiosity bake over level geometry, saved as a lightmap texture asset. \[O, HEKRAD\]
- Light enters the bake from the sky, from materials given emissive radiosity properties, and from lights attached to models. Static scenery can be set to block light in the bake. \[O, HEKRAD\]
- Each material has a detail setting that controls how finely its surfaces are subdivided for the lightmap. Higher values give sharper lighting, longer bakes and more memory. \[O, HEKRAD\]
- The bake has a fast draft mode with fewer bounces that ignores occlusion from models, and a full mode for release. \[O, HEKRAD\]
- Moving objects such as characters and vehicles cast dynamic shadows. \[O, HEKRAD\] They are 128 by 128 shadow maps drawn from the render model, sized by the object’s bounding radius. \[C, C20RENDER\]
- The standard opaque level material combines a base map, two detail maps, a micro-detail map, a bump map, texture scrolling, self-illumination, specular and a cube-map reflection. It also carries radiosity, physics and lens-flare properties. \[O, HEKMAT\]
- Transparent materials come in a one-to-two-stage type and a three-to-four-stage type. The larger type includes a two-stage fallback for hardware that cannot run four. \[O, HEKMAT\]
- Reserved material names turn level faces into portals, exact doorway portals, sky, weather volumes, sound volumes and fog planes. \[O, HEKMAT\]
- Suffix symbols on a material name set per-face flags: two-sided, transparent (one-sided render, two-sided collision), render-only, collision-only, large collideable (sphere-only player clip), climbable, breakable, fog plane, AI deafening and exact portal. Collision-only and large collideable differ: only collision-only stops rays. See Face symbols and surface flags (Halo CE). \[O, HEKMAT; C, C20MATS\]
- The PC port lost features that the Xbox version had: one transparent material type, bump attenuation on level surfaces, specular highlights and some fog. \[C, CHIMERA\]
- Reported limits of the original PC engine: 256 objects, a draw distance of about 1,500 world units, and roughly 6,000 to 10,000 polygons. \[C, CHIMERA\] Chimera’s own readme calls the 256 the visible object limit and raises it to 1,024, the level polygon limit to 32,767 and the draw distance to 2,250 world units; maps past the stock limits draw wrongly. The simulation holds 2,048 objects, and the 256 matches game state’s 256 cached render states. \[C, CHIMREAD, C20STATE\]

**Halo CE lightmaps.**

- The static-geometry tag references one lightmap bitmap of several pages. Render materials are grouped by page, each with a shader, a run of triangles and its own vertices. \[C, C20BSP\]
- Every lit vertex has a lightmap vertex holding a lightmap UV and an incident radiosity vector, the main direction of incoming baked light, which drives object shadow direction and bump mapping on the level. \[C, C20BSP\]
- The bake is progressive shooting radiosity that stops when the remaining light falls below a threshold: by default 10/255 for draft quality and 1/255 for final. \[C, C20TOOL; O, HEKRAD\]
- Surfaces are split into patches whose size limits depend on quality and on each shader’s detail level. Shaders also carry emitted power and colour, a tint for light passing through, and a flag to reuse texture UVs for the lightmap. \[C, C20TOOL, C20SHADER\]
- Light comes from sky lights, emissive shaders, scenery with attached lights and light fixtures; moving any of them needs a new bake. Scenery shadows in the bake come from collision models. \[C, C20LMAP\]
- Sky lights are directional, with colour, power, direction, an angular size that softens shadows, and flags for indoor and outdoor clusters. The sky also sets indoor and outdoor ambient light. \[C, C20SKY\]
- A bake may add vertices and reorder surfaces, so surface indices are not stable across bakes. \[C, C20BSP\]

**Halo CE object lighting and shadows.**

- An object is lit by casting a ray straight down, up to 10 world units, to a ground point. The lightmap colour there lights the object, and the incident vectors there give its shadow direction. \[C, C20OBJ, C20LMAP\]
- When the ray misses, as outside the level or over phantom collision, the level’s default lighting is used. \[C, C20OBJ, C20BSP\]
- Lighting is sampled when an object is created and when it moves. Machines can sample nearby surfaces instead, for lifts. \[C, C20OBJ\]
- Each object gets up to two distant lights, an ambient, a reflection tint and a shadow direction and colour. \[C, C20OBJ\]
- A dynamic shadow is drawn only where the ground point is bright enough. Scenery shadows only in the bake. \[C, C20LMAP, C20OBJ\]
- Dynamic lights are light tags on objects or effects: radius, spot angles, colour, a projected cube map, animation, lens flare and intensity over time. The flashlight is a unit’s integrated light, aligned with a marker on the first-person weapon. \[C, C20LIGHT\]
- Each dynamic light redraws the level triangles it touches, up to 4,096 per light; up to 128 lights are drawn. \[C, C20RENDER\]
- A light fixture is a placed object whose dynamic light scripts can switch; its part of the bake cannot be switched. \[C, C20LIFI\]

**Halo CE clusters, sky, fog and weather.**

- Portals come from `+portal` faces, which only need to seal, and `+exactportal` faces, which match a doorway’s edges. A portal separates exactly two spaces and touches the level. \[C, C20PORTAL, C20MATS; O, HEKLC2\]
- Portal planes can become collision splitting planes, so moving a portal can add or remove phantom collision. \[C, C20MATS\]
- Each cluster picks a sky, fog, background sound, sound environment and weather from named palettes, and lists its portals. A palette entry’s tag can be swapped without repainting clusters. Designers assign them in the editor, and the assignments can be lost when the level is imported again. \[C, C20BSP; O, HEKPOP\]
- Each cluster’s visibility set holds the clusters seen through its portals plus one level further, cut where a fully dense indoor fog becomes opaque. At runtime the renderer takes the camera cluster’s set, then culls subclusters and objects through portal frustums. \[C, C20BSP, C20PORTAL\]
- A cluster is outdoor if it has sky faces or can see a cluster that does. \[C, C20BSP\]
- Game state tracks which clusters each object and light is in. \[C, C20STATE\]
- Faces marked with the AI-deafening symbol make portals that sound does not cross for AI; from Halo 2 this does not apply in multiplayer. \[C, C20MATS, C20BSP, C20H2MAT\]
- Up to 8 skies per level. Atmospheric fog lives in the sky, with indoor and outdoor colour, distances and density. Planar fog sits on flat fog faces, one visible per cluster, and can be marked as water. \[C, C20SKY, C20FOG\]
- Weather is chosen by the camera’s cluster and masked from covered areas by convex volumes. It and wind depend on frame rate, so they are presentation only. \[C, C20BSP, C20WEATHER, C20WIND\]

**Cluster and portal data (Halo CE).** Community reverse engineering of the level format.

- A BSP leaf stores the index of its cluster, so the cluster of a point is found by walking the collision BSP to a leaf. \[C, C20BSP\]
- A cluster holds sky (−1 for indoor), fog, background sound, sound environment and weather indices, decals, subclusters (each a bounding box and a list of surfaces), mirrors and up to 128 portals. A level chunk holds up to 8,192 clusters and 512 portals. \[C, C20BSP\] A cluster also has a “transition structure BSP” index, 0 on every multiplayer map, whose use is unknown. \[C, C20BSP, CHIMBSP; community reverse engineering, unreviewed for CHIMBSP\]
- A portal holds a front and back cluster, a plane, a centre, a bounding radius, a flag saying AI cannot hear through it, and up to 128 vertices. \[C, C20BSP\]
- The visibility set is one symmetric bit table, a row per cluster padded to 32 bits: 2,660 bytes for 133 clusters. A second table, the potentially audible set, says which clusters can hear which, so sounds can be skipped before the costlier ray test. The remaster uses it; Custom Edition does not. \[C, C20BSP\] Community specs read it as a triangular table of one byte per cluster pair, not a bit set: a 7-bit distance, 0 to 127 standing for 0 to 256 world units (0 to itself), with the top bit, 255 in all, meaning unreachable. It sets how strongly a sound is occluded, and AI may use it as a sound distance. \[C, CHIMBSP, CHIMSND; community reverse engineering, unreviewed\]
- Game state links objects and clusters both ways, in 2,048-entry pools for collidable and non-collidable objects, plus pools for lights. \[C, C20STATE\]
- Portals must each seal one entrance and must not cross except along shared edges. A floating box of portals makes an empty cluster that breaks visibility. Coplanar portals are cheaper and avoid errors that come and go. A cluster holds at most about 16,000 triangles. \[C, C20PORTAL, C20TROUBLE\]
- A third way to make portals is a symbol on an ordinary material, for faces that always seal, such as floor grates. Faces marked as seam sealers close holes without making a cluster outdoor. Projectiles are removed when they hit sky faces. \[C, C20PORTAL, C20MATS\]
- Moving between clusters with different skies fades the fog colour over about 20 world units of camera movement. Weather volumes are a centre, a radius and up to 16 planes, and only 8 can be visible. \[C, C20BSP\]

**Visibility in Halo 2 to Reach.**

- Halo 2 portals gain flags: one-way, one-way reversed, door, no-way, AI cannot hear, and nobody can hear. Material symbols make one-way, door, vision-blocking, sound-blocking and AI-deafening portals. Portals may cross without being joined. \[C, ASMTAGS, C20H2MAT, C20H2LVL; community reverse engineering\]
- Halo 2 clusters gain a water index, separate fog and sky indices and a “transition structure BSP” field; a background sound can play only while the player is inside its cluster, and fog can spread into neighbouring clusters. Halo 3 clusters store bounds, sky, atmosphere, camera-effect, acoustics, background sound, sound environment and weather indices, a sky flag, and a list of “PVS bound” objects; placements carry a “PVS bound” flag whose runtime use is undocumented. Halo 3 AI areas carry 256 cluster-occupancy bits, matching the 256-cluster limit, and firing positions a cluster, BSP and sector index, the data an area-by-cluster activation test needs, though the test is undocumented. \[C, ASMTAGS; O, H3PORTAL; community reverse engineering for ASMTAGS\]
- Halo 3 merges portal doors that sit close together unless their materials are numbered, deprecates weather volumes in favour of clusters, and lets instanced geometry cut portals. \[O, H3PORTAL; C, C20H3MAT, C20H3LVL\]
- Halo 3 stores a visibility set per zone set, two bit sets per cluster (doors open and doors closed), and maps each door machine to its portals. Each zone set also has audibility data: rooms, room distances, door audible sets and a separate AI-deafening set. Placements can be bound to the visible set. \[C, ASMTAGS; community reverse engineering\] Halo 2 already had a simpler audibility block in each BSP (see Sound environments and audibility from Halo 2 to Reach). \[C, ASMTAGS; community reverse engineering\]
- Bungie’s summary of the Halo method: watertight shell geometry, hand-placed portals, a BSP flood-filled into cells, then cell connectivity. It gives one structure for visibility and connectivity and good indoor results, but hand portals are hard, watertight geometry is painful, design is fixed early, and outdoor scenes suffer. The next engine voxelized polygon soup into cells and portals automatically, handled doors and elevators, and culled more than 100,000 portals by rasterizing into a coverage buffer. \[S, POLYSOUPT\]

**Halo 2 rendering.**

- Normal mapping carries surface detail so that meshes can stay light. \[S, CGW2\]
- Materials come from a template system. The artist chooses a base type such as opaque, transparent or illuminated, then options such as an environment-mapped reflection and whether it follows the bump map. \[S, CGW2\]
- Complex materials draw in several passes. The hero armour used three: diffuse with bump and detail, then reflection, then lighting. \[S, CGW2\]
- Main characters have five levels of detail, the highest about 3,000 polygons with each step roughly halving. Most other models have three. \[S, CGW2\]
- Bloom is used on armour and visors. \[S, CGW2\]
- Slow hard drives on older consoles could cause visible detail popping and blurred textures, a side effect of the paging design. \[S, CGW2\]
- A stencil shadow renderer with self-shadowing was developed from late 2001 and shown in the announcement trailer, then abandoned. It could barely hold 30 frames per second and its shadows failed outdoors. \[C, PSTENCIL\]
- The lighting and shadow method Halo 2 shipped with is not described in any source opened. \[open question\]

**Halo 3 lighting.** From H3LIGHT unless marked. \[P\]

- Global illumination is precomputed offline with distributed photon mapping on a render farm.
- A conventional lightmap stores one outgoing colour per texel. Halo 3 stores incoming light per texel as nine spherical-harmonic coefficients, so normal-mapped surfaces respond correctly to baked light.
- Lightmap data is heavily compressed. The method is in a separate talk by Yaohua Hu that was not opened.
- Small moving objects are lit by interpolating nearby lighting samples held in a spatial grid.
- Shadows from static lighting are part of the bake.
- The strongest single light at a point is recovered by fitting one directional light to the stored coefficients. Its intensity is precomputed into a separate high-dynamic-range texture.

**Halo 3 materials.** From H3LIGHT. \[P\]

- The surface model is Cook-Torrance, with roughness, diffuse and specular weights and a base reflectance, using Schlick’s Fresnel approximation.
- Specular is split into three layers. The first is an analytic highlight for the dominant light, which gives sharp highlights.
- The second is environment cube maps, 128 pixels per face, captured at discrete points with fine detail filtered out. They are normalised against the area term so that reflections dim in shadow.
- The third is an area term: the surface model projected into spherical harmonics and stored as small lookup textures indexed by view angle and roughness, about 3 KB in total.
- Material parameters can vary across a surface by storing them in a texture.
- Stated limits: environment maps at discrete points miss sharp shadow transitions, and low-order spherical harmonics blur glossy highlights, which is why the analytic layer exists.

**Halo 3 frame and visibility.**

- High dynamic range uses two 8-bit frame buffers at different exposures, mainly to drive bloom. \[S, RTRBLOG\]
- Both buffers are 1152 by 640 pixels, and the console scales the result to the output resolution. \[S, H3RES\]
- Decals use a partly deferred scheme. A first geometry pass writes a small buffer, decals blend into it, and geometry is drawn again for lighting. Small props skip the first pass. \[S, RTRBLOG\]
- Authored portals divide a level into clusters. There are four portal types: two-way, one-way, door (open only while the door is open) and closed. The data also has a one-way-reversed flag and two hearing flags. \[O, H3PORTAL; C, ASMTAGS\]
- At runtime the engine tests whether a cluster’s portals overlap other portals in view, without looking at geometry, and draws the clusters reached that way. \[O, H3PORTAL\]
- At import each cluster also gets a potentially visible set, the clusters that can be seen from anywhere inside it. That set drives object activation, mainly switching AI off in inactive clusters. It is stored per zone set, for doors open and doors closed. \[O, H3PORTAL; C, ASMTAGS\]
- A portal must fully separate two spaces. Gaps at its edges are reported as import errors. \[O, H3PORTAL\]

**Halo: Reach rendering.** From RTRBLOG unless marked. \[S\]

- Lighting became partly deferred. Some lights are deferred and some are not, and objects with neither decals nor deferred lights are drawn once.
- Lightmaps use a new representation that Bungie said improved area lights, contrast, memory and speed. No detail is given.
- One compact high-dynamic-range buffer replaced the pair. That freed memory for shadow buffers at the cost of some range in bright bloom.
- Anti-aliasing is temporal. The camera shifts half a pixel on alternate frames and the last two frames are blended, except on pixels that moved a lot.
- Particles are simulated on the GPU and collide against the depth and normal buffers. Tens of thousands of collisions take 0.3 ms, where the earlier CPU system was budgeted seven per frame.
- Low-detail models for distant objects are generated automatically. With better occlusion culling and GPU occlusion queries, this extended draw distance.
- Expensive transparent effects render into a half-resolution buffer while still testing against full-resolution depth, then are scaled up and blended. \[S, REACHFX\]
- Low-resolution and full-resolution transparents draw in one sorted pass. Low-resolution ones are grouped into about three depth buckets, and an effect falls back to full resolution when the saving would be small. \[S, REACHFX\]
- A SIGGRAPH 2011 talk covers Reach’s world pipeline, visibility and automatic portal generation. Only its abstract was opened. \[P, POLYSOUP\]

**Animation, audio and effects.**

- A sound asset holds several alternative recordings, and combat dialogue was large enough to dominate load times in development. \[P, NOTES2, TAGS\]
- Halo 2 skeletons have about 40 bones for simple characters and up to 60 for complex ones. Facial animation combines 24 lip-sync shapes with 14 emotion poses. \[S, CGW2\]
- Ragdolls in Reach are synchronised only at the moment of death and then simulated locally. \[S, NETR-B\]
- Isla named animation technology as a major limit on what the AI could express. \[S, AIRETRO\]

**Animation lookup and fallback.**

- Halo CE: a unit’s animation set is a seat label (stand, crouch, an AI mood or a vehicle seat), a weapon class and a weapon type. The engine scans every matching seat block and takes the last match; class labels are never compared. Slots come from a fixed vocabulary: 30 seat slots, 55 weapon-class slots, 10 weapon-type slots and 176 damage slots. \[C, CHIMANIM, C20ANIM; community reverse engineering, unreviewed\]
- Halo CE fills missing slots at build time with a related animation; the runtime does no name-based fallback. A state whose slot is still empty plays the default pose, except melee, throw and leap, which are refused. State changes blend over 6 ticks. \[C, CHIMANIM; community reverse engineering, unreviewed\]
- Halo 2 to Reach: the graph is a tree of modes, weapon classes and weapon types, each holding actions, overlays, death and damage, and transitions. Names follow mode, class, type and state; “any” in a position means every class or type. A graph can inherit from parent graphs with a node map. Import rebuilds the graph from the animations folder. \[O, H3ANAME; C, ASMTAGS, C20H3ANIM; community reverse engineering\]
- File types decide root motion: none, horizontal, horizontal with yaw, full with yaw, overlay, replacement, or world-relative. \[O, H3ANAME; C, C20RANIM\]

**Halo CE sound.**

- A sound tag has one class from a fixed list (music, ambient, scripted dialogue, weapon and others), minimum and maximum distance, random pitch and gain, a cone, and up to 8 pitch ranges of up to 256 permutations each. \[C, C20SND\]
- The class changes behaviour: weapon sounds can wake sleeping enemies, scripted dialogue turns other sounds down, and only a few sounds of one class play at once. \[C, C20SND, C20LSND\] For music, community specs give 4 at once per object, at priority 2 of 6. \[C, CHIMSND; community reverse engineering, unreviewed\]
- Music and ambience are looping sounds: up to 4 layered tracks, each with start, loop and end parts and alternates, plus up to 32 detail sounds played at random times and places. They play as a cluster’s background sound, from placed sound objects, or from scripts. \[C, C20LSND, C20SSCEN\] These are the tools’ limits; tags on the Xbox disc use 1 or 2 tracks and at most 1 detail sound. \[C, CHIMSND; community reverse engineering, unreviewed\]
- A sound environment is a set of reverb settings assigned per cluster: a priority and twelve values matching the I3DL2 reverb standard in order (room intensity and its high-frequency part, rolloff, decay time and ratio, reflections and reverb intensity and delay, diffusion, density, reference frequency). Reach adds a cutoff frequency and an output gain. \[C, C20SNDE, C20SOUNDSYS, ASMTAGS; O, I3DL2; the I3DL2 match is our observation\] Halo 2 and 3 help text says that when split-screen players stand in different environments, the highest priority is used for everyone. \[C, ASMTAGS; community reverse engineering\]
- A sound is muffled when a ray from it to the camera hits the level or an object’s collision model, by a global ratio of 0.1 by default; 0 means no muffling and about 6 mutes the sound. \[C, C20SOUNDSYS, C20HSC\] A sound scenery object placed inside an ordinary scenery object is not blocked by it, so a hum can sit inside a machine model; Halo 2’s audio requirements ask for the same. \[O, HEKPOP, H2AUDIO\]
- The engine mixes 26 positional channels plus a few flat ones. \[C, C20SOUNDSYS\] A community spec gives 51 positional mono voices instead (see Limits and full pools). \[C, CHIMSND; community reverse engineering, unreviewed\]

**World sound in more detail.**

- Halo CE looping sounds can deafen AI, play once, or stop music. Each track has fade flags, a gain and fade times; the fade-in plays when the camera enters a cluster with that background sound. Detail sounds are placed at random within yaw, pitch and distance ranges. A looping sound can carry continuous damage. At most 4 tracks of one class play at once on the high sound-quality setting, and 2 on low quality or in Sapien. \[C, C20LSND\] Community specs found no engine use of the deafening flag, and no disc tag sets it or the stops-music flag. \[C, CHIMSND; community reverse engineering, unreviewed\] See Music and looping sounds (Halo CE).
- Halo CE sound scenery has no fields of its own: projectiles hit it and units pass through it, and its sound’s distances set how far it carries. \[C, C20SSCEN\]
- Halo 2 background sound gains an inside-only sound, a cutoff distance, an interpolation speed, and interior, portal and exterior scales. Separate “ambience” and “reverb” sound clusters, groups of clusters bounded by portals, make acoustic rooms that differ from visibility clusters. Halo 3 joins sound environment and background sound in one acoustics palette. \[C, ASMTAGS; community reverse engineering\]
- Halo 2’s audio requirements asked for area loops that can be subdivided, shaped sound points with a fade distance, a cap on occlusion, sounds that grow bigger when fired often, and four priority levels. It is a requirements document, not a description of what shipped. \[O, H2AUDIO\]
- Halo 3 sound classes set reverb and direct gain, obstruction and occlusion for air and water, ducking for cutscenes and dialogue, and a Doppler factor; one class flag is named “deterministic”. Debug switches mute occlusion, obstruction, two reverbs, ambience, dry obstruction and wet occlusion separately. \[C, ASMTAGS, C20HSGX; community reverse engineering\] The deterministic flag, and cutscene and scripted-dialogue duckers with sustain times, already exist in Halo 2. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 spent nearly two hardware threads on audio, mixing 32 mono, 32 stereo, 12 quad and 8 surround voices, with distant sounds falling back to plain mono. Ducking is set per sound: Weinland’s example ducks 9 dB over 2 s under dialogue and recovers over 1.5 s after the line ends. \[S, ENG08H3, MIXH3\]

**Sound environments and the listener (Halo CE).**

- A cluster’s background sound, sound environment, weather and fog apply while the camera is inside it; in Sapien the designer moves the camera into a cluster to assign them. \[O, HEKPOP; C, C20PORTAL\]
- Positional sounds move with the camera, but music and ambience stay fixed to the speakers. Bungie called it a flaw that dialogue on a character could jump to the rear speakers when a cutscene cut to a close-up, so in cutscenes the listener is the cinematic camera. Room reverb was one reason dialogue was attached to the speaker’s model. \[P, AUDIO02\]
- Halo CE’s a30_a split its outdoor space into 11 clusters mainly to give each its own background sound, so outdoor portals paint ambience as well as cull. \[C, C20PORTAL\]
- Community specs: obstruction starts at 0.6 and occlusion at 1.0. When the camera’s and the source’s clusters are under 256 world units apart in the cluster sound-distance table and the source’s cluster is in the camera’s visibility set, obstruction drops to 0.45 and a ray is cast from camera to source: clear makes both 0, otherwise occlusion is clamp(1.4 × (1 − d ÷ (cd + d)), 0, 1). Occlusion 1 is inaudible. Obstruction only filters high frequencies, and under water every direct path is scaled to 0.25. All of it is presentation. \[C, CHIMSND; community reverse engineering, unreviewed\]
- A level chunk holds up to 64 background sound and 64 sound environment entries: a background entry has a name, a looping sound and a scale-function name, an environment entry a name and the tag. Its audible-set data may be up to 128 KB. Weather has no sound field, so rain or wind noise comes from the background sound. \[C, INVADER, C20BSP; community reverse engineering\]
- When a sound leaves its distances at zero, the remastered tool fills them by class, as minimum to maximum in world units: weapon fire 4 to 70; projectile detonation 8 to 120; dialogue and game events 3 to 20; footsteps 0.9 to 10; weapon ready, reload, empty, charge, overheat and idle 1 to 9; vehicle engine, vehicle collision and projectile impact 1.4 to 8; scripted effects 2 to 5; ambient, doors, machinery, force fields, nature and music 0.9 to 5; impacts, computers and first-person damage 0.5 to 3. \[C, INVSND; community reverse engineering\]
- Each sound has gain, pitch and skip-fraction modifiers at scale 0 and scale 1, scale being the play strength, such as impact speed or a script’s value. Left unset, the scale-0 gain is 0 for impacts, dialogue, music, ambient and scripted classes, which therefore fade out at low scale, and 1 for the rest. \[C, INVSND, INVADER; community reverse engineering\]
- Scripted dialogue turns all other sounds down to 0.7 of their gain by default, fading over about half a second. Only the three scripted-dialogue classes do this, not AI pain and death lines, and scripted player dialogue does not play while the player is dead. \[C, C20HSC, C20SND\]
- A sound scenery and a background sound that both play a music-class sound crash the game. Halo CE materials include a `+sound` symbol for faces that define sound volumes, whose use no source explains. Scripts can turn the hardware reverb on or off, and the console can show the camera cluster’s environment and every looping sound’s distance spheres. \[C, C20SSCEN, C20MATS, C20HSC\]

**Sound environments and audibility from Halo 2 to Reach.**

- Halo 2 and 3 give the reverb ranges: room rolloff 0 to 10, decay 0.1 to 20 s, decay high-frequency ratio 0.1 to 2, reflections delay 0 to 0.3 s, reverb delay 0 to 0.1 s, reference frequency 20 to 20,000 Hz. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 sound environment entries have a cutoff distance and an interpolation speed, as background sounds do, so reverb blends too rather than switching at the portal. Background entries add scale flags: override the default scale, use the adjacent cluster as the portal or exterior scale, and scale with weather intensity. \[C, ASMTAGS; community reverse engineering\]
- Each Halo 2 BSP holds an audibility block: a door-portal count, a range of cluster distances, encoded audible sets per cluster and door portal, and one byte per cluster pair, probably a distance (our reading). \[C, ASMTAGS; community reverse engineering\]
- Halo 2 sound scenery can be a sphere or a vertical cylinder and can override distance bounds, cone angles and outer cone gain per placement, as the audio requirements asked. \[O, H2AUDIO; C, ASMTAGS; community reverse engineering\]
- Halo 2 sound classes set the most copies per tag and per object, a preemption time, a priority, reverb gain, distance and gain bounds, Doppler, and two duckers, for cutscenes and scripted dialogue, each with an amount and fade-in, sustain and fade-out times; one flag removes object obstruction. \[C, ASMTAGS; community reverse engineering\]
- Halo 2: near objects play in stereo and distant ones in mono; a vehicle driven in third person stays stereo, mixed between its cockpit and outside versions; classes route to group buses so a whole class can be turned up or down. \[S, AUDIO05\] Its design brief treats ambience as pre-mixed, pre-spatialized loops tied to an area rather than an object. \[O, H2AUDIO\]
- From Halo 2, scripts can switch ambience detail sounds off in cinematics and set a global sound environment from six numbers that overrides the cluster’s; debug switches show each listener, the environment and sound transmission. Reach scripts can disable a named acoustics palette entry and play a global sound effect for a set time. \[C, C20HSGX\]
- Halo 3 ambience is several loops in stereo, quad or 5.1 with randomness and one-shot details on top, around sound points placed in the editor, and the engine cross-fades ambient zones by distance. Bungie’s advice: mix neighbouring ambiences into each other, do not design them too literally, and keep ambience from crushing the mix. \[P, H3AUDIO\]
- Every Halo 3 sound has a four-point distance envelope: don’t-play, attack, minimum and maximum. Two sounds on one source with opposite envelopes cross-fade a close version into a distant one, as with the grenade explosion, whose chart holds the close sound full to about 8% of the range and silent by half, while the distant one rises from about 14% to a peak near 40% and fades out at the maximum (illustrative; our reading of the chart). \[P, H3AUDIO; C, ASMTAGS; community reverse engineering\]
- Halo 3 voice priority weighs class and distance; an equaliser plug-in handled radio, occlusion and obstruction filtering, and a commercial reverb plug-in proved too expensive. An in-house database places ambience, reverb and sound points, and a second tool sets volume, pitch variation, EQ, weighting and distance falloff per sound. \[P, H3AUDIO; S, MIXH3\]
- Halo 3 merges reverb and ambience into one acoustics palette of up to 64 entries per BSP or scenario, each with its own cutoff distances, scales and interpolation. The scenario stores per-cluster acoustics, weather, atmosphere and camera-effect indices, and BSP sound clusters name a palette entry, their enclosing portals and their clusters. \[C, ASMTAGS, C20H3BSP; community reverse engineering\]
- Each Halo 3 zone set’s audibility holds a room count and distance range, door audible sets overall and per room, AI-deafening sets, encoded room distances, a map from portals to door occluders and one from clusters to rooms. Debug switches turn off structure audibility, its generation and sound transmission, so the tool builds it and the game uses it. \[C, ASMTAGS, C20HSGX; community reverse engineering\]
- Halo 3 sound classes add base obstruction and occlusion, a ducker for Cortana’s channel, maximum obstruction and occlusion bends and a transmission multiplier, with flags to bypass the default effects, not fade on game over and not raise priority when near. Sound tags can be flagged never to obstruct or occlude, to use large-scale transmission, to play at once without propagation, or to fake spatialization with distance (meanings read from names). One global propagation tag handles being underwater: its own environment, a loop, a gain, ducking of the background sound, and entry and exit sounds. \[C, ASMTAGS; community reverse engineering\]
- A Halo 3 debug switch forces the first-person listener, which suggests the listener can sit elsewhere, such as at a third-person vehicle camera (inferred). \[C, C20HSGX\]
- Reach renames acoustics entries “background sound environment” and gives them transition-in and transition-out sounds. Its classes gain voice caps, a fuller distance envelope (don’t obstruct below, don’t play below, attack, minimum, sustain begin and end with a sustain level, maximum), low-pass amounts for equipment and forced environments, more duckers, a transmission interpolation time of 0.5 s by default, and a flag binding a class to the listener being inside or outside; sound scenery can override the same distances. Debug switches show acoustic sectors and a costlier obstruction test. \[C, ASMTAGS, C20HSGX; community reverse engineering\]

**Music and looping sounds (Halo CE).**

- O’Donnell’s GDC 2002 talk: a soundfile is a raw recording and a soundtag a set of instructions for playing soundfiles, and the engine knows only soundtags. A music soundtag has an “in”, an open-ended “loop” and an “out”; an “alt_loop” replaces the loop when the game asks, and an “alt_out” plays if the piece stops during it. A loop section can hold several looping recordings of any length, each weighted for how often it is chosen. \[P, AUDIO02\]
- Each soundtag sets how the alternate passes to the out: at once, by cross-fade, or at the end of the current loop. Designers call music with three commands, start, start_alt and stop; music also takes real-time volume changes and has an overall duration limit per soundtag. \[P, AUDIO02\]
- O’Donnell “spotted” each level with its designer, as a film composer does with a director. All music was placed by script, and the talk describes no automatic trigger from combat. Music was deliberately rare, just over 80 minutes for a campaign of 20 to 70 hours, written for moods such as combat, tension, sadness and victory, and players should never notice that they influence it. \[P, AUDIO02\]
- Ambience uses the same system: tracks of looping recordings plus weighted one-shot detail sounds with random 3D position, period, volume and pitch, since a regular repeat gives a sound away. The talk’s one stated shortcoming is that ambience should fade by distance, not by time, as the cluster fade-in does. \[P, AUDIO02; C, C20LSND\]
- Music and ambience were 16-bit, 44.1 kHz stereo ADPCM, read into memory in 128 KB pieces so pieces could be long. They are not placed in the world: about half the stereo signal also went to the rear speakers and the subwoofer for a surround feel. \[P, AUDIO02\]
- The looping sound’s flags: deafening to AIs, which the help says applies to a background stereo track and makes nearby AI unable to hear; not a loop, which plays through the permutations once and stops, also when a script starts it; and stops music, which stops all other music loops when this one starts. \[C, C20LSND, ASMTAGS; community reverse engineering\]
- The header has a detail-sound period multiplier at scale 0 and another at scale 1, blended by the loop’s current scale, so changing a loop’s scale changes how often its details play; each has two more reals that nothing uses, and every disc tag has all six at 1.0. A scripting-sound index (−1 on the disc) and a maximum distance, the largest among the loop’s sounds with class defaults filled in, are set by the tools or at runtime. \[C, C20LSND, ASMTAGS, INVADER, CHIMSND; community reverse engineering, unreviewed for CHIMSND\]
- A looping sound’s continuous damage effect is applied again on each frame the loop is audible. \[C, C20LSND, CHIMSND; community reverse engineering, unreviewed for the per-frame part\]
- The tools allow 4 tracks and 32 detail sounds, but disc tags have 1 or 2 tracks and 0 or 1 detail; 10 of a30’s 55 looping sounds are one-shot. \[C, C20LSND, CHIMSND; community reverse engineering, unreviewed for CHIMSND\]
- A track has three flags (fade in at start, fade out at stop, fade in alternate), a gain from 0 to 1, fade-in and fade-out times in seconds, and five sounds: start, loop, end, alternate loop and alternate end. \[C, C20LSND, ASMTAGS\]
- A detail sound has a sound, a random period range in seconds, a gain, flags not to play with or without the alternate, and yaw, pitch and distance ranges that default to the whole sphere. It is placed at random only if its sound is not stereo, and zero bounds allow any value. Disc tags all have a distance range of 0 to 0, which the community spec reads as no offset, against the help. Halo 2 and 3 help measures the distance from the loop’s position when it is placed in the world, or from the listener for a stereo loop such as a background sound. \[C, C20LSND, ASMTAGS, CHIMSND; community reverse engineering, unreviewed for CHIMSND\]
- `sound_looping_start` takes a looping-sound tag, a source object or none, and a scale; `sound_looping_stop` stops it; `sound_looping_set_scale` changes the scale from 0 to 1, which the help says should change the volume; `sound_looping_set_alternate` switches the alternate loop and end; `sound_looping_predict` preloads. The calls name only the tag, so a script addresses one script-started instance per tag (our inference). \[C, C20HSC, C20HSDOC\]
- `sound_class_set_gain` takes part of a class name, a gain and a number of ticks to fade over, and `sound_set_music_gain` sets a global music gain, which c20 says crashes the standalone build outside 0 to 1. Debug functions mute classes by name and show looping sounds. \[C, C20HSC, C20HSDOC\]

**How a looping sound plays (Halo CE).** All from one community spec, marked as a draft, whose constants may differ on the disc. \[C, CHIMSND; community reverse engineering, unreviewed\]

- Every frame the owner refreshes a loop with a state (start, keep looping or stop), a scale and a source; a loop that misses one refresh is deleted.
- Long sounds are cut into chained chunks of 65,520 bytes, about 1.32 s of 44.1 kHz stereo, one chain per recording; the menu’s title music is 154 chunks in 3 chains. When a chain ends, the next is drawn from a shuffled deck that never repeats back to back, and chunks are queued ahead, so there are no gaps.
- A start sound is followed by the loop on the same voice with no gap; with “fade in at start” the loop starts at once and fades in linearly while the start sound plays.
- With “fade in alternate”, switching the alternate cross-fades linearly over the track’s fade-out time; without it, the switch waits for the current chain to end.
- A stopping track fades its loop linearly over the fade-out time when “fade out at stop” is set or it has no end sound; a script may give its own time, and one stop kind always fades over 4 s. With an end sound and the flag, the end starts at once under the fade; without the flag it follows the current chunk.
- A detail’s next play is the scale-blended period multiplier times a random value from its range, plus its longest permutation after each play. Details are checked once a frame, never while the loop stops, and play around the loop if it is positional or relative to the listener if not.
- A loop is created only within its maximum distance; one with no live voices that leaves range is deleted, and created again when it returns.
- The sound manager runs once per rendered frame on real milliseconds; only the class-gain fades that scripts request count ticks, at 30 a second.
- Music is a class with priority 2 of 6, up to 4 at once per object, and no reverb by the spec’s reading. Scripted dialogue ducks music to 0.7 gain, falling 0.03 a tick and recovering 0.007 a tick.
- The game keeps one background loop; when the listener’s cluster changes it stops the old one and starts the new one, unspatialized, at scale 1.0.

**Music in play (Halo CE).** From one researcher’s study of recorded play on The Pillar of Autumn. \[S, EVANS19\]

- The level uses 55 music segments. Cutscenes get linear pieces; gameplay music is a random sequence of short segments, about 3 to 26 s, joined end to end, usually opening with the same segment and closing on a fixed cadence, which match the start and end sounds.
- A later stretch swapped in a second set of segments with brass on top and its own closing cadence, matching an alternate loop and end; the swap began when a checkpoint was reached.
- Pieces start at places and events: a door blowing open, seeing an enemy, a corridor, a room. They faded out after about 5 minutes if the player did not move on, though one ended on its cadence instead, and one faded as the player walked onto the bridge before a cutscene.
- After a piece had faded, dying and respawning did not start it again. The level’s last cadence had to finish before the next cutscene’s music began, so the music could lag the cutscene.

**Music and looping sounds from Halo 2 to Reach.**

- O’Donnell called Halo 2’s system “Quantum Music” rather than dynamic music, so that players would not notice they control it and turn it into a music game. Game events trigger alternate loops; pieces are cut into loops a few measures long with chosen start, transition and end points, and a loop that runs too long without the player moving on fades out. A “glue” piece on a pad loop can bridge any two pieces, with drum loops and hits on top. Music carries into cutscenes, in one example handing over to the score about 5 s in, and plays during loading. \[S, AUDIO05\]
- Halo 2’s audio requirements describe an intro played once, a loop of weighted random sections joined seamlessly, and an outro, with loop tracks switched on and off separately but kept in sync. An “interrupt on stop” box, off by default, chooses between finishing the current loop before the outro and jumping straight to it, and switching pieces follows the same rule. They also ask for outros chosen by game state and a global fade at level end, partial under menus. It is a requirements document, not a description of what shipped. \[O, H2AUDIO\]
- A community cinematics guide says Halo 2 music is started with `sound_looping_start` and the source none, and its middle loops until a script lets it end. \[C, C20H2CINE\]
- Halo 2 looping-sound flags add always spatialize (even in first person), synchronize playback with other loops on the same owner, synchronize tracks, fake spatialization with distance, and combine all 3D playback. The header gains a range named “Marty’s music time” and distance bounds; tracks gain a name, alternate transition-in and transition-out sounds, an alternate cross-fade and fade-out time, flags to cross-fade into the alternate and to mark the master surround track, and an output to the front, rear or centre speakers; details gain a name and a “start immediately with loop” flag. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 adds `sound_looping_stop_immediately`, `sound_class_set_gain_db`, `sound_class_enable_ducker`, `cinematic_enable_ambience_details` and `cinematic_outro_start`, which flags a cutscene as an outro. Sound class flags include plays during pause, stop when object dies, deterministic and linear loop fade-out. \[C, C20HSDOCX, ASMTAGS; community reverse engineering\]
- Halo 2’s deterministic game state includes “sound tracking”, while sound playback belongs to the world view. \[P, NOTES2\]
- Halo 3’s audio post-mortem shows a looping tag as in, loops and out with a parallel alternate path (transition in, loops, transition out, out), driven by four commands (start, start_alt, stop_alt, stop), two transition kinds (cross-fade, or at a marker), a duration of infinite or “bored now”, and a choice of whether the piece stops other music. Cutscene audio was captured from the engine to a 6-channel file that imports straight back, and a tool hooked ambience and music to cutscenes without the director. \[P, H3AUDIO\]
- O’Donnell could “paint” Halo 3 music over play from scripts, highlighting an event or switching to an alternate mix by what the player did. Microsoft’s guide says a started piece loops until a script stops it, so scripts must always stop it. \[S, MIXH3; O, HS3\]
- Halo 3 looping sounds gain a sound class (music, cinematic music, three ambient classes and “huge_ass”), and details gain “inherit scale from loop” and “stop with loop”. Cinematic music has its own class and script calls, `sound_looping_start_with_effect` adds a playback effect, and the help marks every looping-sound function’s network safety as unknown. \[C, ASMTAGS, C20HSDOCX; community reverse engineering\]
- ODST: Paul Bertone tried scripted music that changed when combat began, but it often kept playing after the fight ended, and O’Donnell asked for calm stretches to be left free of enemies. \[P, VICEHIST\]
- Reach adds `sound_looping_resume`, which starts a loop without its intro, `sound_looping_activate_layer` and `sound_looping_deactivate_layer` for layers 1 to 4, and an editor-only start. \[C, C20HSDOCX, C20HSCR\]
- Reach looping sounds gain a master marker track whose markers, flags, gain and fades are copied to the other tracks, and flags for persistent flybys, no random detail placement and marker stitching. Every fade gets a shape (linear, equal power, inverse power or S-curve) and can wait for markers; tracks belong to layers 1 to 4 with their own fades; details count their period from the start or the end of the last play and gain a fade-out time and shape. \[C, ASMTAGS; community reverse engineering\]

**Music and sound around reverts, deaths and cutscenes.**

- No source says, for any game, whether a piece playing at checkpoint time resumes, restarts or stays silent after a revert. Halo 2 saves sound tracking as game state and rebuilds playback after a load (see Checkpoints in Halo 2 and later). \[P, NOTES2\]
- `sound_suppress_ambience_update_on_revert`, from Halo 2 to Reach, keeps ambience from fading in between two cinematics chained during a skip, which implies a skip passes through a revert; Halo 3 and Reach document `game_revert` as only for testing and cinematic skipping. In Halo 3 and Reach, `sound_impulse_mark_as_outro` lets a sound play on past the end of a cinematic that was not skipped. \[C, C20HSDOCX\]
- In Halo CE, dying did not restart a piece that had faded out; in Halo 2, music runs through loading screens and into cutscenes. \[S, EVANS19, AUDIO05\]
- In Halo 2 a cutscene’s start takes control from the player, silences AI speech, deletes every projectile and brings in the letterbox. Nothing in it stops AI or damage. \[C, H2DEC; community reverse engineering\]
- In Halo 2 the revert itself says whether sound may continue. If it may, music plays on, but cutscene music only with a second flag. If not, everything stops, and looping sounds are rebuilt from the save. \[C, H2DEC; community reverse engineering\]

**Effects and point physics (Halo CE).**

- An effect is a list of up to 32 events, each with a skip chance, delay and duration, over a shared list of up to 32 marker locations. An event has two lists of up to 32: parts, which spawn damage effects, objects, particle systems, sounds, decals or lights, and particles, which spawn single particle tags. Entries can be limited to air, water or space, and to violent or non-violent mode. \[C, C20EFF\]
- So an effect can touch the simulation, through its damage and object parts, and through particles whose collision or death effects contain damage. The original game already flagged effects as required for gameplay so they are never optimised out, and the remastered build adds a flag for lockstep determinism. \[C, C20EFF, C20PPHYS\]
- Point physics (density, friction, elasticity, gravity) drives particles, weather, contrails, antennas and cloth flags. \[C, C20PPHYS\]
- Antennas and flags are simulated only while on screen. \[C, C20PPHYS\]

**Effects, particles and decals in more detail (Halo CE).**

- A part has velocity, cone, spin and radius ranges, and two input scales, A and B, can scale each of them. A projectile’s material response can scale its impact effect by damage done or impact angle. An effect can loop a range of events, and can be deleted when what it is attached to deactivates. \[C, C20EFF, C20PROJ\]
- A particle has a lifespan, fades, point physics, and flags to die at rest, on touching the level, or on entering water or air. Particle systems hold up to 4 particle types moving through up to 8 states. Mass grows with the cube of radius and drag with the square, so bigger particles fall faster. \[C, C20PPHYS, C20PSYS\]
- A contrail is a chain of points with a generation rate, inherited velocity and up to 16 states over each point’s life. Only 1,024 contrail points exist at once, and point generation depends on frame rate. \[C, C20CONTRAIL, C20STATE\]
- Decals chain to a next decal at the same place, wrap over geometry or clip at edges, and draw in layers (primary, secondary, light, alpha-tested, water). Each picks radius, intensity, colour, lifetime and fade time from ranges; the fade comes in the last part of the lifetime. A decal draws only while the cluster holding its origin is visible. \[C, C20DECAL\]
- Community specs: a cosmetic effect that no local player could possibly see is deleted at creation. Effects required for gameplay draw timing from the game-state random generator, count as visible if any player could see them, and evict another effect when the pool is full; on the disc, exactly the effects with damage carry the flag. An explosion that no player could see may make nothing, damage included. \[C, CHIMFX; community reverse engineering, unreviewed\]
- Halo CE’s game state holds effects, particles, decals, contrails, lights and widgets, so its checkpoints carry them. \[C, C20STATE; community reverse engineering\]

**Effects in Halo 2 to Reach.**

- Halo 2 effect parts can also create characters, lens flares, light volumes and liquids; events add beams and accelerations that push things in a cone. Halo 3 adds beam, contrail and decal systems, water ripples, screen effects and shield impacts; Reach adds airstrikes. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 effects have a fixed random seed field that makes an effect repeat exactly, a priority (normal, high, essential; six levels in Reach), a danger radius, and flags for running events in parallel and heavy cost. Global budgets per resource reserve shares by priority, so low-priority effects are refused first. Special locations give directions without a marker: gravity, up, the hit surface’s normal, the incoming path, the reflection. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 particle systems fade by distance (30 and 10 WU by default; 20 and 5 in Reach), can freeze off screen, and can attach things that fire on a particle’s birth, collision or death. \[C, ASMTAGS; community reverse engineering\]
- Halo 2 has four kinds of decal: wrapped decals as in Halo CE, decorator quads, projected decorators and hand-made overlays. Only decorators fade with distance. New decals are refused where too many overlap. Halo 3 decal systems add clamp and cull angles, and each map has a decal limit. \[O, H2DECAL, H3DECAL; C, ASMTAGS\]
- Halo 2: no more than 4 dynamic lights in view. Halo 3 lights are cheap (one pass, no shadows) or expensive (three passes, shadows) and can be destroyed after a set time. Material effects come from a global surface table unless an object overrides them. \[O, H2DLIGHT, H3DLIGHT, H2MATFX\]
- Halo 3’s script help marks starting an effect as not network safe and causing damage as safe. Reach sends cosmetic hits once with no guarantee, and plays muzzle flashes on the button press. \[C, C20HSDOCX; S, NETR-A\]
- Halo 3’s effects were made by one engineer and two artists, edited in the general tag editor, and could read any game value. The 256-effect limit was often hit. Colliding 2% of a spark cloud read as all of it colliding. Saved films forced an extra review of effects seen in slow motion. \[S, H3SPARKS\] In a magazine demo the limit stopped a Scarab’s effects drawing (see Limits from Halo 2 to Reach). \[S, H3SPARKS\]

**Camera and cinematics (Halo CE).**

- Scripts take the camera and move it to a camera point over a number of ticks, play a camera animation, follow a unit in first person, or zoom out around a unit as if it were dead. A move does not block the script, which sleeps on the ticks the move has left. A point can be placed relative to an object. Halo 2 and later drop the dead-unit view. \[C, C20HSDOC, C20H2CINE, C20HSDOCX\]
- Cinematic scripts start and stop a cutscene, show letterbox bars and titles, fade the screen, turn off player input and force an object’s best level of detail. \[C, C20HSDOC, C20SCNRF\]
- Halo CE scripts can start a custom animation on units, optionally blending in or at a frame, read the ticks left, stop it, animate scenery, and set a unit’s emotion. They can stop units being knocked around or flinching, turn off a unit’s gravity, attach objects to markers, teleport or face objects to flags, seat units instantly and make AI ignore units. In a custom animation, a biped’s root motion becomes its wanted velocity, so it still collides. \[C, C20HSDOC, CHIMOBJ; community reverse engineering, unreviewed for the last sentence\]
- A unit has a field of view, camera markers, a pitch range, and loose and tight camera tracks; the loose one is the third-person view. A camera track is a list of up to 16 positions and orientations. \[C, C20UNIT, C20CAMT\]

**The aiming camera and the view (Halo CE).** Facts marked unreviewed come from CHIMCE, CHIMVEH and CHIMOBJ; confirm them by play.

- Firing reads the first-person camera: every player shot traces 128 WU from it to find where the view converges and bends the shot toward that point within the weapon’s error cone. A shot is pushed inside the level from the camera position, grenades leave from a fixed offset to it, and a unit flagged “fires from camera” moves the projectile onto the camera ray. \[C, CHIMCE; community reverse engineering, unreviewed\]
- That camera is only the unit’s origin, its eye height and its look angles, all unit state. Seat look limits and auto-levelling change the look angles, which are also the steering input, so they are simulation; pitch limits follow the vehicle’s tilt and move at most π/256 rad a tick. The field-of-view conversion, third-person placement and its collision pull-in are presentation. \[C, CHIMCE, CHIMVEH; community reverse engineering, unreviewed\]
- Reach has one debug command for the camera transform and another for a “deterministic” camera transform used by the reticle, so the aiming camera was kept apart from the view. \[C, C20HSDOCX\]
- Animation choices that affect game state draw from the game’s random sequence; the first-person view uses a separate local one. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- Eye height blends between standing and crouching heights by a crouch fraction that moves 1/6 a tick, so crouching takes 0.2 s. Bipeds leave the camera marker empty and use the two heights: Elite 0.6 and 0.3 WU, Marine 0.62 and 0.44; the Grunt’s 0.28 puts its eye at its chest. \[C, CHIMCE, CHIMOBJ; community reverse engineering, unreviewed\]
- The nominal 70° field of view becomes a vertical one through tan(v/2) = 0.75 × 0.85 × tan(70°/2), giving 48.11° vertical and 61.52° horizontal at 4:3. Zoom divides both the field of view and look input by the magnification. The first-person arms have their own near and far clip, 0.011719 and 1,024. \[C, CHIMCE, C20HSC; community reverse engineering, unreviewed\]
- The engine’s debug names call the camera system the “director” and a free camera an “observer”. The weapon, health and damage parts of the HUD draw only in the player’s own first-person or follow view. \[C, C20HSDOC, C20HSDOCX, CHIMCE\]

**Vehicle cameras.** Halo CE facts come from CHIMVEH unless marked; community reverse engineering, unreviewed.

- Halo CE: a seat shows third person if flagged, and a “third person on enter” seat (the Warthog passenger) also while entering and leaving. The focus is the seat’s camera marker, or the centre of mass if none, never the rider’s head. \[C, C20UNIT, CHIMVEH\]
- Halo CE: the track gives an offset by look pitch. Every stock track has 9 points from −90° to +90°, joined by a cubic through the four nearest. The offset is applied in a level heading frame, ignoring the vehicle’s pitch and roll, and the stored orientations and the tight track are never used. At level pitch the camera sits behind and above by 2.75 and 0.68 WU on the Warthog, 4.61 and 2.16 on the Scorpion.
- Halo CE: collision pull-in casts a centre ray and four side probes, then bisects toward the obstacle; it tests the level, water and scenery only. Nothing smooths the camera in steady play. Transitions ease focus, offset, distance, field of view and orientation separately on quintic curves using frame time: 1 s when switching seat or view, at least 0.5 s when the rider crouches or jumps, and a snap if too fast.
- Halo CE seat rates and limits: Warthog driver 60°/s yaw, 30°/s pitch, pitch −30° to +15°, auto-level to −18°; Ghost driver 80°/s yaw, pitch ±30°, auto-level −5°; Scorpion driver 50°/s yaw, pitch −30° to +35°. In a first-person seat the view pitches and rolls with the vehicle while yaw stays tied to the world.
- Halo 2 and 3: globals hold a default track and change-pause times. Halo 3 seats can put pitch limits in world space with soft springs at the limits, push the camera by the vehicle’s acceleration (gain, scale, power and cap per axis), and scale turn rates by speed. \[C, ASMTAGS; community reverse engineering\]

**Death, flying and editor cameras.**

- Halo 3’s dead camera has a transition time (a separate one for falls), initial and final distance, aim height, a maximum elevation, a delay while turning to the killer, a time before the orbiting camera takes over, and a fall speed that counts as a fall death. The orbiting camera has distances, a response delay, a focus height and elevation limits. The flying camera has boost, zoom, response delay, a collision sphere and vertical speed settings. \[C, ASMTAGS; community reverse engineering\]
- Halo CE’s editor makes camera points from the current view and cycles first person, third person and fly camera while possessing a unit. Halo 2’s editor can take a cutscene camera only from a simulated player. Halo 3’s fly camera moves with W, A, S, D, R and F while the middle button is held. \[C, C20REC, C20H2CINE; O, H3SAPGW\]
- Halo 3 Theater’s free camera is bounded by the level and unavailable in cutscenes. \[C, HPTHEATER\]

**Cutscenes in more detail.**

- Halo CE cutscenes run inside the live simulation and nothing isolates them: a Hunter lured into one kills Keyes, Marines fight a Zealot during another, and a Shade traps a character whose recorded walk carries on. Halo 3’s run live too: skipping one early does not stop its events, and deployed turrets fire on the characters. \[C, HPCUTG, HPCUT\]
- Halo CE: turning off player input leaves free look, and hands a unit attached to an encounter to its AI. Other functions advance a number of ticks (cutscenes only), abort a cinematic, stop a chunk switch creating objects, and mark the camera point as the place that activates what it sees. Two internal functions start and stop a skippable section. \[C, C20HSC, C20HSDOC\]
- Staten: camera moves eased in and out and could not hold a constant speed, the Pillar of Autumn never moves, and shots were framed away from animation pops and spawning characters. \[C, H1COMM\]
- Halo 2: every moving thing in a cinematic is a keyframed animation played relative to an anchor object with no render model, exported without root motion so a unit returns to its spot. The camera is a one-bone skeleton with its own animation. Passengers are animated in step with the vehicle, not seated. Cinematic animations are uncompressed, because compression made them jitter. Every cinematic runs in real time, and white flashes hide loading. \[C, C20H2CINE, H2COMM\]
- Halo 2 scripts add looping and anchor-relative custom animations, holding the last frame, lowering a unit’s weapon, a unit’s animation mode, field-of-view changes over ticks, constant-speed moves, pans with ease-in and ease-out, preloading for a camera point, crossfades, subtitles and depth of field. Objects can skip collision with other cinematic objects and always render in cinematics. \[C, C20HSDOCX\]
- Halo 3’s cinematic tag holds a channel type, easing and fade times, an optional movie, and header, footer and early-exit (skip) scripts around a list of scenes. A scene has an anchor, objects (placed, taken from the game, or effect objects, with per-shot and per-co-op-count flags) and shots. A shot has a camera baked for every frame (position, forward, up, field of view, aperture, focal length, depth of field), plus frame-keyed dialogue, music, effects, object functions and scripts. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 skipping: scripts store and read the early-exit state, test the skip button, and use a dedicated skip save with a revert documented as only for testing and skipping. A sound can be marked as an outro, which the help says plays on past the end of a cinematic that was not skipped. Reach tests skip per player and adds shots with limited, damped player input. \[C, C20HSDOCX, ASMTAGS; community reverse engineering\]
- Halo 3’s cutscenes use exactly the game’s renderer. A report says its cinematic scripts were generated by an export from Maya, where Halo 2’s were written by hand. \[S, CGW07, VFXW07\]

**HUD (Halo CE).**

- Globals set objective and help text, waypoint arrows, motion-sensor range, the damage indicator, timer colours and checkpoint text. A unit HUD has shield, health and motion-sensor panels; a weapon HUD shows ammunition, heat, age and crosshairs. \[C, C20HUD\]
- Scripts show and hide HUD parts, set help and objective text, run a timer, and place navigation points on flags or objects. \[C, C20HSDOC\]

**HUD in more detail (Halo CE).** Facts marked unreviewed come from CHIMCE and CHIMLOW; ticks are 30 Hz.

- The HUD is laid out on a 640 × 480 canvas inside a title-safe frame from x 48 to 592 and y 36 to 444. Each element has one of five anchors (four corners and the centre) and a signed pixel offset, and draws at its native size; the Xbox HUD never scales. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Every element has default, flashing and disabled colours, a flash period, delay, count and length, and a “reverse colours” flag. Multitexture overlays have up to 30 effectors, each mapping pitch, yaw, total or loaded ammo, heat, zoom or a fixed value to a tint, an offset or a fade. \[C, C20HUDX\]
- A flash is a half-sine pulse whose phase starts on the tick the element began flashing. The common block pulses three times in the first 1.35 s of every 3 s. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Weapon HUDs chain to a parent up to 16 levels deep, shared “master” HUDs holding the plates and warning words, and an element can be limited to solo or split-screen views. \[C, C20HUD, CHIMCE\]
- A weapon HUD flashes when reserve or loaded ammo falls below its cutoff, heat rises above it or the battery ages past it. A warning word such as “Reload” has a plain colour of zero, so it shows only during flash pulses. \[C, C20HUD, CHIMCE; community reverse engineering, unreviewed\]
- The 19 crosshair types are aim, zoom level, charge, should reload, heat, total-ammo and battery flashes, reload or overheat, firing with no ammo, throwing with no grenade, low ammo with none to reload, four secondary-trigger versions, primary and secondary trigger ready, and firing on a depleted battery. Items can show only zoomed, never zoomed, or hide the area outside the reticle. \[C, C20HUD\]
- The crosshair never blooms: nothing in the HUD reads weapon error, heat or movement. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Each grenade type has a HUD with a plate, a count and overlays, and warning sounds for a low count, none left and throwing with none; the frag icon turns to its alert colour at one grenade or fewer. A digit tag holds 0 to 9, a point, a colon, a minus, “m” and “Km”, and a 0 without leading zeros prints nothing. \[C, C20HUDX, CHIMCE\]
- A unit picks its HUD by how many players share the screen, the first entry for one and the second, smaller one for split screen, and seats choose the same way. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Draw order is teammate markers, crosshairs, weapon HUD (deepest parent first), grenade HUD, unit HUD, waypoints, damage arrows and messages. Only messages draw without a unit or with the script’s “show HUD” flag off. \[C, CHIMCE; community reverse engineering, unreviewed\]
- The assault rifle’s ammo counter is a numeric shader on the first-person model fed by a weapon function, loaded rounds over magazine size, and the plasma weapons’ gauges are shaders fed by heat or charge. \[C, CHIMCE; community reverse engineering, unreviewed\]
- An overshield draws extra shield layers in colours fixed in the engine, red from 1 to 2 and green from 2 to 3; the tag’s overcharge colours are unused. The part of the bar just lost stays white for 15 ticks, then snaps away, and a recharge only grows the bar under a looping sound. \[C, CHIMCE, CHIMLOW; community reverse engineering, unreviewed\]
- The shield plate flashes while the shield is below 0.25, and the health plate while the shield is empty. Health is eight segments: blue at 0.67 or more and red at 0.33 or less by the tag’s cutoffs; Halopedia puts the changes at half health and two segments left. \[C, CHIMCE, CHIMLOW, HPHEALTH; community reverse engineering, unreviewed\]
- Unit warning sounds latch to eight states: shield recharging, damaged, low and empty, health low and empty, and minor and major body damage (0.1875 or more in one tick). Loops run with their state; a one-shot plays once and re-arms when its state clears. \[C, C20HUD, CHIMCE\]
- The Spartan uses five: a shield-hit one-shot and loops for charging, low shield, empty shield and a heartbeat below a quarter health. There is no red vignette, blur or desaturation for low health. \[C, CHIMCE, CHIMLOW; community reverse engineering, unreviewed\]

**Damage feedback (Halo CE to Halo 3).**

- A damage effect’s screen flash has seven types (none, lighten, darken, max, min, invert, tint) and three priorities; a new flash replaces the current one unless that has higher priority and more time left. \[C, C20DMG, CHIMFX\]
- The same effect carries a temporary camera impulse, a camera shake and two rumble motors, each with its own replacement rule; the shake draws from a local random generator. \[C, CHIMFX; community reverse engineering, unreviewed\]
- A permanent camera impulse changes the player’s wanted aim at once, 0.0698 rad for frag grenades and tank shells, which makes it the one part of damage feedback that changes simulation state. \[C, CHIMFX; community reverse engineering, unreviewed\]
- Every shot applies the weapon’s firing damage effect, shake and rumble only, to the shooter; the overcharged plasma pistol also flashes the screen green. An overshield pickup flashes it white for 2 s at half intensity. \[C, CHIMFX, CHIMLOW; community reverse engineering, unreviewed\]
- Halo CE damage arrows: a hit sets one or more of four edge counters, and an arrow shows while its counter is between 1 and 29 ticks, red at alpha 200, 10 pixels in from the edge, with no fade; a damage flag forces “down”. The reported test leaves front hits without an arrow and sends rear hits left or right, which the spec’s author doubts. \[C, C20DMG, CHIMCE; community reverse engineering, unreviewed\]
- Halopedia says Halo 2’s HUD shows no direction for incoming fire. \[C, HPHUD\]
- The Halo 3 HUD spec says Halo 2 flashed the screen blue for shield damage and red for health, and that Halo 3 replaced this with radial gradients toward the impact. Its threat arrows sit on a plane around the crosshair, last about 1 s a hit and fade over 0.5 s, are larger from behind, and snap away from 6:00 to 4:30 or 7:30. \[P, CANDHUD\]
- Halo 3’s HUD globals reference a damage-arrow bitmap and a directional-damage texture, and Reach player traits can turn the indicator off. \[C, ASMTAGS; community reverse engineering\]

**Motion tracker (Halo CE to Reach).**

- Halo CE: the HUD globals set the range, 20 world units, and a velocity sensitivity given as a squared speed, 0.0002 world units² a tick², which is 0.424 world units a second. \[C, C20HUD, CHIMCE, CHIMMP; community reverse engineering, unreviewed\]
- Halo CE: a living unit shows while firing, throwing or moving at that speed or more, within 20 units horizontally; height is ignored in multiplayer. Each viewer gets at most 16 blips in object order, and camouflage hides a unit in single player but not in multiplayer. \[C, CHIMCE, CHIMMP; community reverse engineering, unreviewed\]
- Crouched forward speed, 0.03 world units a tick, is 4.5 times the threshold, so by this rule crouch-walking shows; Halopedia says crouching hides a multiplayer player even while moving. \[C, CHIMCE, HPMOTION\]
- The tracker’s picture carries a “15m” label and Halopedia gives 15 m, while 20 world units at the HUD’s 3.048 m per unit is 61 m. \[C, CHIMCE, HPMOTION, HPHUD\]
- The blip list is rebuilt every 15 ticks, 10 history entries leave fading echoes, and positions are stored as signed bytes, about 0.157 world units. Blips sit at 42 × (d ÷ 20)^0.7 pixels, pushing near units outward, and a sweep every 63 ticks brightens them. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Blips are orange for self, yellow for friends, red for enemies and a pulsing blue-violet for game objectives. A crewed vehicle takes its rider’s team, an empty one counts as a friend, and a unit field sets blip size. A game variant shows objectives as blips, as navpoints or not at all. \[C, CHIMCE, CHIMMP; community reverse engineering, unreviewed\]
- Halo 2’s HUD globals keep a range, a velocity sensitivity and a scale, and Halopedia says its tracker plane tilts with the look to show height. \[C, ASMTAGS, HPMOTION; community reverse engineering\]
- Halopedia gives 20 m for Halo 2 and 25 m for Halo 3, and two lists of Halo 3 custom-game ranges, 10, 25, 75 and 150 m or 15, 25, 50, 75 and 150 m. Halo 3’s HUD widget states name 10, 25, 75 and 150. \[C, HPMOTION, HPHUD, ASMTAGS\]
- The Halo 3 HUD spec draws the tracker in perspective with a centre ping and trailing dots, vehicles twice infantry size, unoccupied moving vehicles hidden, players 6 to 7 world units above or below ignored, three-ring pings for teammate respawns, and waypoints as white diamonds or edge arrows. \[P, CANDHUD\]
- Halo 3’s HUD globals scale small, medium and large blips and set an age size and size and alpha powers for fading echoes, and its colour table has self, enemy, neutral, friend, ping and custom blips. \[C, ASMTAGS; community reverse engineering\]
- Halopedia: Halo 3 shows unmanned vehicles as large grey dots and Pod infectors as smaller ones, gives a speaking enemy a glow and a bigger blip, and its Fog skull removes the tracker while Blind removes the whole HUD. \[C, HPMOTION\]
- Reach adds above and below thresholds, shown as triangles and faded dots per Halopedia, a separate vehicle range, a sensor angle and a noise flash. Player traits set the mode (off, ally movement, player movement, player locations) and the range from 10 to 150 m, read from the MCC plugin. \[C, ASMTAGS, HPMOTION; community reverse engineering\]

**Crosshair, prompts and messages.**

- Halo CE’s sniper scope shows target distance and elevation in metres, at 3.048 m per world unit, only while a target holds aim assist at full strength, beside a pitch ladder. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo 2 HUD widgets read the unit’s shield, body, autoaim, grenades, time on an empty shield, zoom and camouflage, and the weapon’s clip, heat, battery, total ammo, barrel spin, overheat and lock, with states for autoaim on a friend and on plasma, headshot, vulnerable and invincible targets. \[C, ASMTAGS; community reverse engineering\]
- Halo 3 crosshair states are normal, friendly, enemy, enemy headshot, enemy weak point, invincible, lock available, plasma track and lock unavailable, and lock-on shows standard, lockable, locking and locked. \[C, ASMTAGS; P, CANDHUD\]
- Halo CE chooses the prompt each frame from what the action button would do, in order: respawn failure, pick up, swap powerup, exit vehicle, touch device, swap weapon, add weapon, enter or evict from a seat, flip. Otherwise the game type’s text shows, or “switch weapons” when the held weapon is empty and the other is not. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Walking onto a weapon picks it up at once only with none held, or when it does not count toward the two-weapon limit; otherwise the action button must be held 7 input frames, once a hold, and a short press with nothing to do reloads. A same-tag swap is allowed only from a used weapon to a fresher one. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Pickup messages repeat by replacing their line and adding to its count; up to four lines show (three in split screen), each for 2 s before fading over 2 s. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo CE’s message tag holds objectives and interaction text built by Tool, with tokens for the button bound to an action and for a line break. The documented scripted pattern shows help text, sleeps 120 ticks (4 s) and hides it. \[C, C20HMT\]
- Halo CE’s HUD globals hold 18 button icons, help-text and objective colours, objective up and fade times in ticks, checkpoint and loading text and a “not much time left” timer colour. \[C, C20HUD\]
- Halo CE “player action” tests report whether any player has jumped, fired, thrown, zoomed, pressed action, accept or back, or looked or moved in every direction since the last reset; training is built on them. \[C, C20HSDOC\]
- Halo 2 and 3 HUD globals have player training entries with a display string, a maximum display time, a display count from 0 to 3, disappear, redisplay and display delays and a no-multiplayer flag. Scripts switch engine training on or off, set scripted training text and fire named training events. \[C, ASMTAGS, C20HSDOCX; community reverse engineering\]
- The Halo 3 HUD spec judged Halo CE’s and Halo 2’s messages, up to six lines with little hierarchy, as noise. It held top messages to four lines that linger 1 s and fade over 1.5 s, kept animations to 100 ms, and queued medals four at a time. \[P, CANDHUD\]

**Waypoints and navpoints.**

- Halo CE’s HUD globals list up to 16 named waypoint arrows, each with a colour, an opacity, on-screen, off-screen and occluded sprites and a no-rotate flag. Scripts turn on a navpoint by arrow name, anchored to a flag or object with a vertical offset, for one local player’s unit or a team. \[C, C20HUD, C20HSDOC\]
- MCC adds position-anchored “breadcrumb” navpoints behind an improved-navpoints setting, so they are not original. \[C, C20HSDOC, C20HSDOCX\]
- Halo CE tests occlusion with a ray from the head, pushes off-screen points onto an ellipse inside the safe frame with the arrow turned outward, scales 0.5 beyond 15 world units rising toward 1.5 near, and shows distance in metres. A green triangle floats 0.3 world units above each living teammate. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halopedia: Halo CE waypoints are orange in single player and red or blue in multiplayer; in Halo 2 and 3 they are blue as the Chief and purple as the Arbiter. \[C, HPNAV\]
- Halo 2 adds dashlights and a second waypoint block; Halo 3 scripts keep only flag-anchored team navpoints; ODST navpoints go on objects or AI with text, with a waypoint-button test and a compass; Reach tracks objects or flags per player with a priority and text. \[C, ASMTAGS, C20HSDOCX; community reverse engineering\]
- The Halo 3 HUD spec shows a waypoint’s distance only when aimed near the screen centre, clamps waypoint scale between 50% and 100%, and shows an occluded objective as a diamond. \[P, CANDHUD\]

**HUD scripting and the Halo 3 chud.**

- Halo CE scripts also blink HUD panels, read a timer’s remaining ticks, fade the screen to or from a colour, show a chapter title and open a help dialog. Halo 2 adds separate switches for messages, subtitles and a HUD fade, and turns objectives into a list. \[C, C20HSDOC, C20HSDOCX\]
- Halo 3 scripts show or hide each chud section, add secondary objectives and fade player control. Reach fades each section per player over ticks and can drive a “hud camera”, a render-to-texture view on an object marker. \[C, C20HSDOCX\]
- Halo 3 chud widgets sit in collections with a scripting class, and each has state data, placement, animation (initializing, active, flashing, readying, unreadying, impulse) and render data with up to two inputs such as shield, recent shield damage, ammo, heat, battery, autoaim, charge or lock. State data limits a widget by game mode, skin, window size, zoom, armed state and crosshair and flash states. \[C, C20H3CHUD, ASMTAGS\]
- Halo 3 weapon chuds carry low-ammo and low-battery thresholds, and HUD sounds latch to locking, locked and tracked states. \[C, C20H3CHUD, ASMTAGS\]
- The Halo 3 HUD spec maps the HUD onto the inside of a sphere that moves with parallax on hard landings, rocket hits and melee, drops Halo 2’s dashlights in favour of flashing the meter, and flashes the shield on a hit and red when empty. \[P, CANDHUD\]
- Reach’s HUD globals give shield and health minor, major and critical thresholds with colours and latched sounds; Halopedia says Reach shows “Warning” in an empty shield bar. \[C, ASMTAGS, HPHUD; community reverse engineering\]
- Halopedia on health: Halo 2 and 3 show no health bar; ODST shows health behind stamina, refilled by health packs; Reach regrows health after 4 s to the nearest third, and below two-thirds only a pack restores the rest. \[C, HPHEALTH\]

**Flashlight, night vision and screen effects.**

- Halo CE units set a light power-on time, power-off time and lifespan, with “lasts forever” and “controls weapon directly” flags; the multiplayer Spartan has all three times at 0. \[C, CHIMOBJ; community reverse engineering, unreviewed\]
- Halopedia: the Halo CE flashlight drains while on, recharges while off and turns off after about a minute; Halo 2’s has no limit but switches off in bright light; Halo 3’s has no limit; ODST and Reach replace it with vision modes. \[C, HPFLASH\]
- Halo CE’s unit HUD has a light meter that shows while the light is on and flashes at 25% or less. Night vision is a weapon-HUD screen effect brightening by 1 − (1 − c)^4 and tinting green, scaled by the light’s power and a script value, and the flashlight button drives it while zoomed with the sniper rifle. \[C, C20HUD, CHIMCE, HPFLASH; community reverse engineering, unreviewed\]
- Halo CE scripts set a unit’s wanted flashlight state; Halo 2 and later can forbid player flashlights, and Halo 3 weapons can enable integrated night vision. \[C, C20HSDOC, C20HSDOCX, ASMTAGS\]
- Halo CE’s pistol and rocket launcher scopes draw a mask at half brightness outside the window and a radial blur growing with zoom, after the scene and before the HUD; the blur is off in split screen. \[C, CHIMCE; community reverse engineering, unreviewed\]
- Halo 3’s area screen effect has a range, a lifetime and an angle falloff, and changes exposure, hue, saturation, contrast and gamma with a colour filter and floor, for first or third person only. Reach adds delay, noise, blur, vision mode, HUD fade, field of view and shake. \[C, ASMTAGS; community reverse engineering\]
- Halo CE cinematic scripts drive convolution, a filter, a desaturation tint and video noise, and Reach scripts start and stop cinematic screen effects. \[C, C20HSDOC, C20HSDOCX\]

**Talks to read before building each system.** Only the first has been opened, in its course-notes form.

| System | Talk | Author |
| --- | --- | --- |
| Lighting and materials | Lighting and Material of Halo 3 | Hao Chen and Xinguo Liu |
| Lightmaps | Lightmap Compression in Halo 3 | Yaohua Hu |
| High dynamic range | HDR the Bungie Way | Bungie, Gamefest 2006 and 2007 |
| Lighting research | Lighting Research at Bungie | Hao Chen and Natalya Tatarchuk |
| Particles and atmosphere | Reach effects talk, GDC 2011 | Chris Tchou |
| Level of detail | Reach automatic level-of-detail talk, GDC 2011 | Bungie |
| Visibility | Making Game Worlds from Polygon Soup | Hao Chen, Ari Silvennoinen, Natalya Tatarchuk |
| Effects | Blowing S#!t Up the Bungie Way | Steve Scott |
| Animation | The Animation of Halo: Reach | Joe Spataro and Tam Armstrong |
| Rigging | Modular Procedural Rigging | David Hunt |
| Audio | Audio Post-Mortem: Halo 3 | C. Paul Johnson, Marty O’Donnell, Jay Weinland |
| Streaming | Running Halo 3 Without a Hard Drive | Mat Noguchi |

**Unverified recollections.**

- Surface material pairs select impact effects and sounds through a lookup table. \[U; Halo CE’s single-surface form is confirmed under Surface materials\]

**Not sourced.** Water, sky and atmosphere rendering beyond Halo CE’s fields; the dynamic shadow method after Halo CE; and all rendering from Halo 4 onward.

**Guidance.**

- Use a current rendering architecture. The two-buffer scheme and reduced resolution were answers to Xbox 360 memory limits and are not worth copying. \[D\]
- Build materials from a small set of templates with options, compiled to shader variants, so artists never write shader code. \[D\]
- Bake directional lighting for static geometry and give moving objects interpolated probes from the same bake, so the two match. \[D; beyond the simple baked lighting Phase 10 plans, so a later goal\]
- Divide levels into cells joined by portals and reuse the cells for activation, audio and streaming. Generate portals automatically where possible, as Bungie later did. \[D; Phase 10 adds portals only if needed, so a later goal\]
- If cell visibility switches simulation on and off, compute it from every player’s position and never from the local camera, or it will break determinism. \[D\]
- One option: mark portals, volumes and per-face flags with explicit editor objects instead of naming conventions. \[D; for Ring Engine this is parked, see Ptah decision 8 in docs/open-questions.md\]
- Keep the invariant: presentation reads an interpolated snapshot of game state and has no write path back. \[D\]
- Put the parts of animation that gameplay depends on, such as root motion and hit timing, inside the tick. Keep cosmetic layers outside it. \[D\]
- Keep the animation lookup-with-fallback idea once verified; it lets content ship incomplete without breaking. \[D\]
- Split the HUD into tick state and presentation. Prompts, flashlight, camouflage, script HUD flags, text, navpoints, the timer and training latches live in the block; blip history, flash phases, damage arrows, warning sounds, shake and screen flashes are drawn from it on their own generator and never write back. Take prompts from the function that decides what the action button does, and apply any permanent camera impulse in damage, not in the camera. \[D\]
- Keep Halo’s music shape as data: a looping-sound tag whose tracks have a start, a loop of weighted random segments, an end, an alternate loop and an alternate end, plus detail sounds, driven by RingScript verbs to start, stop, stop at once, set the alternate and set the scale. Music placement stays a designer and script decision, as in every Halo game. Give script-started loops one instance per tag, as Halo’s verbs address loops by tag alone, so the pool stays small and fixed; loops on objects live as long as their object. \[D\]
- Split music state as Halo 2 did. What a script asked for goes in the block: which looping-sound tag plays from which source, its start, loop or stop state, the alternate flag, the scale and the tick it started. Which segment, chunk or fade is playing stays on the audio side and out of the checksum, which rebuilds playback from the request after a restore. Choose revert behaviour on purpose, since no Halo source documents it: a loop still requested restarts from its loop section without the intro, as Reach’s resume does, and ambience fades back in as in Halo 2. \[D\]
- While a cutscene skip fast-forwards the simulation, mute loop transitions, then start whatever is requested and recompute the camera cluster’s ambience once, without a fade, when real-time play resumes. \[D\]
- Nothing in the simulation may depend on audibility or rendered frames. Halo CE applied a looping sound’s damage only while audible, once a frame, and its deafening flag lets a sound affect AI; in Ring a continuous damage zone or an AI-deafening zone is simulation, ticked and in the block, and AI hearing uses simulation positions and portal flags, never the listener or the mix. Detail sounds draw from an audio-side generator. The “bored now” time-out, fade shapes and stop modes are tag fields read only by the audio side. \[D\]
- Keep Halo CE’s model of sound environments: each cluster picks an environment and a background sound from palettes, chosen by the camera’s cluster, with the camera as the listener, cutscenes included; it is presentation and never writes back. Blend by distance, not time, giving palette entries a cutoff distance and an interpolation speed from the start, and give environments a priority for split screen later. \[D\]
- Bake a potentially-audible cluster table beside the visibility table at import, skip sounds with it before any obstruction ray, and cast those rays only as read-only queries outside the tick. Put class behaviour in one tag: default distances per class (Halo CE’s as a starting point, filled by Tool when a sound leaves them at zero), voice caps, reverb amount and a ducker under scripted dialogue. If a background sound’s scale follows a scenario function, that function’s value is simulation state the audio only reads. \[D\] Store it as Halo CE did, one byte per cluster pair holding a distance and an unreachable bit, so AI hearing can read the distance and portal deafening flags from simulation data while the obstruction ray stays presentation. \[D\]

## Known gaps and how to fill them

Public material covers how each system is designed. It does not cover the tuning and edge-case logic behind the feel of movement and combat, and several structural details are simply undocumented.

| Area | What is public | What is missing | How to fill it |
| --- | --- | --- | --- |
| Update order inside a tick | Output waits for the tick (TAT15); an unreviewed Halo CE order (main loop section) | A confirmed ordering for any game | Design it, write it down, and treat it as part of the save format |
| Visibility | Portals and clusters in Halo 3 (H3PORTAL); Halo CE data layout (C20BSP); Halo 2 to Reach flags and door sets (rendering section) | Halo 2 to Reach runtime use of the stored sets | Use cells and portals, or a current culling approach |
| Object type model | Level placement categories (C20); attachments and widgets (object system section) | Runtime layout, per-type state | Read C20’s object pages; otherwise design with components |
| Movement, aim assist, weapon handling | Field categories for Halo CE characters, weapons, vehicles and damage; Halo CE movement, melee, falling, throw, aim-assist, error, projectile, heat and shield rules from unreviewed specs, with most of their tag values now confirmed by Halopedia’s kit-sourced pages, c20 and Invader; Halo CE’s damage order, flags, modifier tables and character materials (unreviewed); Halo 2 to Reach melee, weapon, projectile and damage fields and Halopedia’s copies of their damage tables; Reach bloom (HB0811) (gameplay section) | Confirmation by play of the engine rules: Halo CE’s landing thresholds, melee reach, damage order and headshot test; Halo 2 to Reach melee targeting; Halo 2’s response curve and aim-assist values; Halo 3 and Reach aim-assist falloff; bloom values, how general and specific damage and armour combine, and the code behind their fields | Design original curves, make disputed shapes tag fields, then tune by play-testing |
| Animation selection and blending | Halo CE lookup and Halo 2 to Reach graph structure (rendering section); one Reach talk, unopened | Halo 2 to Reach runtime fallback | Read the talk; verify the recollections in the previous section |
| Network prediction for vehicles and physics | Second-hand summaries of one talk | Correction and smoothing detail | Read the talk; use general netcode literature |
| Navigation generation | A design note for Halo 2 (H2PATH) | Implementation | Use Recast and Detour |
| Level structure and collision | Halo CE face symbols, surface flags, sealed shells and the leaf and cluster point test; Halo 3 design geometry and seams; Reach face properties and volumes (level structure section) | How Halo CE links objects to clusters and what an object in solid space does; the vehicle floor (−256 or about −4,950); later games’ kill heights and push-out | Bake cells and a kill floor into the `structure` tag; keep each object’s cell in the block; write the push-out rules down |
| Physics | Halo CE’s collision representations and per-query surface filters (unreviewed); Havok’s fit problems in Halo 2; Halo 2 to Reach biped, vehicle, collision-group, collision-damage and destruction fields (physics section) | Character control, step-up and push-out under Havok; how friction points become forces; projectiles after Halo CE; the step rate; whether breakable state is saved | Choose or write a deterministic solver that can live in game state; keep filters and breakage in Ring’s own code and block |
| AI perception and tuning | Design described (AI2, AIRETRO); Halo CE structure, factors and playtest results (AIGDC02); Halo CE encounter states, platoons, search, berserk and firing fields; Halo 2 and 3 search, berserk, pilot and fly-verb fields; Reach’s weighted-vector flight; allies, following, betrayal timings and AI use of vehicles, weapons and equipment (AI section); command-script verbs and queries (scripting section) | Ranges, cost weights, side vision, loudness; how camouflage and darkness affect sight; what search, respawn and flight settings do; how Halo CE to Halo 3 flyers move between points; what happens to command scripts on death and revert; what breaks an allegiance and Halo 2 to Reach forgiveness; when AI enter and leave vehicles and how drivers path | Read the Dyckhoff talks; define the undocumented rules; tune by play-testing |
| Vehicles | Halo CE physics, vehicle, seat and AI driving fields, and AI drivers and gunners filling the player’s controls (gameplay, physics and AI sections); Halo 2 to Reach seat fields, script verbs and per-character driving blocks | Confirmation by play of the reverse-engineered force model, entering and flipping (vehicles in play); Halo 2 to Reach seat choice, exit placement and riders’ fate; how AI drivers path and gunners pick targets | Design the force model; tune by play-testing |
| Difficulty | Halo CE globals values from an unreviewed spec; Halo 2 to Reach field lists (H3DIFF, ASMCHAR); designers’ accounts (GDMAGH3) | Later games’ values; when some scales apply; how upgrades are rolled | Make placement choices at spawn; design original values and tune by play-testing |
| Object cleanup and activation | Halo CE functions and multiplayer timers; Halo 3 recycling; Reach garbage-time and ragdoll-cap fields (object system section) | Campaign timers; what makes a Halo CE object active; Reach’s cap values | Design it from game state, for every player |
| Runtime limits and full pools | Halo CE table sizes and script, scenario and tag-space limits (C20STATE, C20LIMITS, C20SCNRF, C20MAPS); unreviewed full-pool rules for effects, decals and sound voices (CHIMFX, CHIMSND); Halo 2’s memory budget and Havok overflow tiers (TECH2, NOTES2); Halo 3 quotas, throttles and the effect limit (memory model section) | Halo 2 to Reach table sizes and scenario maximums; what Halo CE does when its object or actor table is full | Write each pool’s full-pool rule from block state, refuse and log by default, and size pools by Ring’s own levels |
| HUD and player feedback | Halo CE HUD tags and an unreviewed spec of meters, tracker, waypoints and prompts; Halo 2 to Reach HUD fields; a pre-release Halo 3 HUD spec (CANDHUD) (rendering section) | Confirmation by play; tracker rules after Halo CE; what shipped in Halo 3 | Keep HUD inputs in game state, draw the rest as presentation, and design original layouts |
| Music and sound environments | O’Donnell’s talks on Halo CE and 3 music and ambience (AUDIO02, H3AUDIO); Halo CE looping-sound, palette and class fields and an unreviewed playback spec (CHIMSND); Halo 2 to Reach acoustics, audibility and music fields; one study of Halo CE music in play (EVANS19) (rendering section) | What music does after a revert; how reverb and ambience blend across portals; how audibility rooms are built and used | Keep script requests in game state and playback outside it; design blending by distance |

**Constraints from the mod tools licence.** \[O, EULA\]

- The official kits may be used only with the listed Master Chief Collection games.
- Reverse engineering, decompiling and disassembling the tools is prohibited, except where applicable law grants more rights.
- Commercial or revenue-generating use and redistribution are prohibited.

**Working rules that follow.**

1. This project never disassembles or decompiles the kits or the games itself. Facts that others have published from their own reverse engineering may be used, marked as such, and no code or text is copied from them.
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
| Platoon | Halo CE’s group of squads in an encounter that switches between attacking and defending together |
| Order | Halo 2’s unit of squad direction: positions, flags and transition triggers |
| Task | Halo 3’s unit of squad direction: a prioritised, capacity-limited job |
| Prop | A character’s own, fallible record of another object |
| Impulse | A lightweight trigger in the behaviour graph that redirects to a behaviour |
| Command script | A script that runs on, and directs, one AI character |
| Palette | A level’s list of definition tags that placed instances index into |

**Open questions.** No source opened for this document answers these.

- [ ] What order do systems update in within one tick? An unreviewed Halo CE order exists (main loop section); nothing for later games. Answered for Halo 2 (H2DEC, same section).
- [ ] How are dynamic shadows, water, sky and atmosphere rendered in each game?
- [ ] What is the threading model, and which work runs off the simulation thread? Partly answered for Reach by TAT15 and POLYSOUPT.
- [ ] How do the memory and game-state rules change in Halo 3 and later, given much larger memory? No runtime table sizes after Halo CE are published; Halo 3 kept 256 effects (Limits from Halo 2 to Reach).
- [ ] Who wrote the unsigned notes keyed NOTES2?

- [ ] What is Bungie’s full internal matrix of build flavours?
- [ ] How are characters and projectiles simulated under Havok, how do friction points become forces, how is a wedged vehicle freed, and at what step rate? Vehicle ground contact is friction points with ray-cast tyres and anti-gravity points, and Reach sets a physics iteration count per vehicle (ASMTAGS), which suggests one step a tick by default.
- [ ] How does spawn point selection work? Difficulty scaling is now largely described (Difficulty sections).
- [ ] What exactly does Halo CE’s safety test check? It keeps one checkpoint (C20FILES, HCMCP).
- [ ] How long is Halo CE’s garbage timer, what else triggers a collection, and which garbage goes first?
- [ ] What decides that a Halo CE encounter is near a player, and does an inactive object stop physics too? Activation follows the visibility set, and AI positions carry build-time cluster indices; the exact test is unknown. Community specs delete a projectile once its cluster leaves every player’s visibility set (CHIMPROJ, unreviewed), which conflicts with HPSTOP. How is an object linked to clusters, by origin, by bounding sphere or by portals, and when is the link updated? What happens to an object whose centre is in solid space?
- [ ] How do Halo CE’s mass points become forces: contact, friction by type, anti-gravity, thrust and the step? Answered by CHIMVEH (vehicles in play), unreviewed.
- [ ] How are seats chosen and entered, and how do flipping and ejection work in Halo CE? Answered by CHIMVEH (vehicles in play), unreviewed.
- [ ] What does Halo CE’s tenacious search change, how long does a normal search last, and how does topping up work: when does a refill start, what do the respawn minimum and maximum mean, does the total count actors or refills, and how do the encounter and squad delays combine? The moving states are described (encounter states).
- [ ] How do Halo 2 to Reach pick a homing projectile’s target, and does an AI’s homing shot use the actor’s target in any game? Halo CE’s flight and player homing are described (CHIMPROJ, unreviewed). Halo 2’s follows the weapon’s aim target (H2DEC).
- [ ] What does `cinematic_start` change for AI, damage and the player? In Halo CE, AI and physics keep running (HPCUTG); Halo 2 and 3 are unknown. Does `fade_out` change anything beyond the screen? Answered for Halo 2 (H2DEC, music around reverts).
- [ ] When is each difficulty scale applied? Counts, upgrades and rank are set at spawn and guidance is read every update; a community spec stores vitality as a fraction scaled by the difficulty row through the maxima (How a hit becomes damage), which needs confirming.
- [ ] What exactly is an early mover: is it updated earlier in the tick, is everything on it simulated in its frame, and which shipped objects use it? Halo 2 and 3 describe the elevator flag only as a lighting choice, so riding seems tied to early movers (inferred). Does a player on a moving Warthog’s bed ride it? What counts as crushed, is damage dealt and after how long, and how does “reverse directions” pick its new target? Halo 2’s platforms update first and claim their riders (H2DEC); crushing is still open.
- [ ] Does the Halo CE Hunter react to its partner’s death at all, and through which rule? Halo 2’s last-man-berserk rule probably explains Halo 2’s (H2BEH, inferred).
- [ ] How do Halo CE flyers, Sentinels and AI Banshees, move between two points with no air path graph: straight with avoidance, or by the ground below? What does the “3D firing positions” flag change inside the engine (Sapien’s warning ties it to flyers, HMSENT), and what do the actor’s “free flying sidestep” and the vehicle’s “move position time” do? No Bungie or 343 statement on Halo CE or Halo 2 Sentinel AI was found.
- [ ] How do AI perceive a camouflaged target? Halo CE’s camouflage value is described (CHIMHS, unreviewed) and Reach characters set notice distances and awareness by camouflage level; how sight reads the value, how darkness is measured and whether a flashlight counts are unknown. Answered for camouflage in Halo 2 (H2DEC); darkness is still open.
- [ ] How do Halo 2 to Reach turn the damage pyramid into a target pick, what is an ordinary gun’s lunge range, what is their throw cooldown, and does damage end zoom? Halo CE’s rules are in the melee and grenade sections (CHIMCE, unreviewed).
- [ ] Does Halo CE carry anything between levels? Its scenario has no carry-over flag, so probably not; Halo 2 and 3 connect levels with a scenario flag (ASMTAGS).
- [ ] How do Halo 2 and 3 keep Hunters and tanks out of gaps too narrow for them, and what does a character’s pathfinding radius mean? No clearance data was found, and the vehicle field help suggests the radius is ground-vehicle clearance.
- [ ] How do Halo 2 and 3 route between flight-hint points, given they are probably not sector links, and is the airborne network of H2SPACE and ISLAWART the flight hints? How does a flyer get from a hint point to an area’s firing positions and back? How is a perch picked beyond Halo 3’s “perch preferences” term, does Halo 3 still use the area perch flag, what governs landing and take-off, and what limits a Drone’s flight? Halo 2’s routing between flight points is answered (H2DEC).
- [ ] How does a Halo 3 giant follow rails and place its feet? Its foot-placement and kneeling fields are known, not the method.
- [ ] When several Halo 2 or 3 dialogue patterns match, which wins, and is there a cap on speakers at once? Answered for Halo 2 (H2DEC, Who speaks in Halo 2).
- [ ] What happens to a command script and its queue on death, erasure, braindead, dormancy, checkpoint, revert and reset? Does the next queued script start after an abort or a natural end, does an abort condition carry into it, are command scripts threads in the checkpointed pool, does a revert resume one mid-verb, do squad members placed later get a squad’s script, and does a placement script fire again on respawn? No source says. Halo 2’s queue and endings are answered (H2DEC); death, dormancy and respawn are still open.
- [ ] What are Halo 2 and 3 gravity, air control and fall thresholds, what do Halo 3’s landing damage effects do without fall damage, and does crouching affect AI perception in any game? Reach barrels give crouching its own accuracy penalties. The fields are now known (globals airborne acceleration and gravity scale, biped gravity scale, Reach’s airborne acceleration scale); their values are not.
- [ ] How many quick deaths, in what window, trigger falling back to the older checkpoint, what marks a checkpoint as one that cannot be passed back, and what are the safety test’s radii and retry rate? Slot counts are known (HCMCP). Answered for Halo 2 (H2DEC, Halo 2’s checkpoint rules in full).
- [ ] Do co-op checkpoints wait until every player is alive and safe, and can one be taken while a player is dead? What does Halo 2 save on Legendary co-op, where any death reverts? Where and after what delay does a dead co-op player respawn in Halo CE, 2 and 3, and does Halo 3’s countdown sound mean a fixed countdown? What does `game_safe_to_respawn` do by default, and does setting it false hold every respawn? What do `unsafe_spawn` and `location_` volumes and Halo 2’s `coop_speed_up` do, and what is an “immediate-loss state”? Mostly answered for Halo 2 (H2DEC, same place).
- [ ] How does the cinematic-skip save, skip and revert run step by step, and how does the early-exit value survive the revert? Answered for Halo 2 (H2DEC, same place).
- [ ] How does Halo 3 seek backwards in films, and why could Reach rewind campaign films when Halo 3 could not?
- [ ] What do the “PVS bound” flag and per-cluster object list and the “startup” placement flag do, and what is a “section” in Halo 3’s garbage rule? How does Halo 3 decide a zone or squad is active from area cluster bits, and are firing positions in inactive clusters still chosen?
- [ ] What are the campaign garbage timers in Halo CE, 2 and 3, and Reach’s shipped garbage times?
- [ ] Does Halo CE switch reverb at a portal or blend it, and does a leaving background sound fade out as the new one fades in? How does Tool work out the Halo CE cluster sound distances (a byte per pair, CHIMBSP), and what do `+sound` faces do? The listener is the camera, the cinematic camera in cutscenes (AUDIO02).
- [ ] How do Halo 2 to Reach choose among seats in range, place a blocked exit, and fall back when an animation is missing? Halo 2’s blocked exit is answered (H2DEC).
- [ ] What happens to riders when a Halo 2 or 3 vehicle is destroyed with no eject response, and how long do boarding and its stun take? Reach has a “dies with riders” model flag.
- [ ] When does a Halo 2 or 3 body become a ragdoll, and what does an unflagged body do instead? Do Halo 2 and 3 cap ragdolls, what are Reach’s death-program and ragdoll-cap values, and what happens past the cap? Do ragdolls replay identically in films and keep their pose through a checkpoint, given that Havok state is rebuilt on load? Answered for Halo 2 (H2DEC, Ragdolls).
- [ ] Are Halo 2 to Reach decals, particles and live effects saved with checkpoints? Yes for Halo 2 (H2DEC).
- [ ] What happens to a Halo CE recording when its unit dies, is deleted, leaves a vehicle or is pushed off course, what does a false return from playing one mean, and how is time between events encoded? Its record and event types are known (OSREC).
- [ ] What survives a revert in Halo 2 to Reach? A checkpoint tool keeps some short byte ranges from the current checkpoint when it loads another (HCMCP), without saying what they are.
- [ ] Did Halo 2 or Reach ship a level that used recordings?
- [ ] What do the four numbers and the flag of the Halo 2 and 3 “animate position over time” call mean, and what do Halo 3’s “is NOT pathfinding mobile” flag, the “discs” and “sectors” machine policies and the “with sectors” sphere flag do?
- [ ] How was the Halo 2 Scarab’s route authored, and were its guns fired by AI gunners or by script?
- [ ] What do Reach’s ragdoll keyframe and “super collidable” ragdoll group do, and how does the AI pick a seat beyond seat type, rank preference and squad weapons?
- [ ] Is Heroic vitality interpolated between Normal and Legendary, and do Easy vitality and accuracy use Normal’s values?
- [ ] When does the AI accuracy ramp reset on a new target, after losing sight or after a pause in firing? Halo 3 resets it on a stun, dodge, hard flinch or movement hint (C20H3AI). Halo CE has no ramp, only a new-target firing pattern whose restart rule is also unknown.
- [ ] How do Halo CE’s upgrade rows combine with a squad’s mix, are they rolled from the game-state generator, and what are their values and those of the other AI difficulty rows?
- [ ] Do Halo 2 stat skulls affect units already alive, and do Halo 2 and Reach honour their not-on-difficulty placement flags?
- [ ] How do Halo 3 and Reach settle melee against melee on the same tick, and is the Halo 2 and 3 death landing speed ever used?
- [ ] What bolt speeds and reasoning does Griesemer’s GDC 2011 plasma rifle talk give? It has not been watched.
- [ ] What do Halo CE’s actor-type search settings do, what does a pursuit controller control, and what is a squad’s “pursuing” letter set for?
- [ ] Do Halo CE combat forms’ resurrect animations play when they recover from feigned death, and do `ai_retreat` and `ai_maneuver` differ despite identical help text?
- [ ] What did Griesemer’s GDC 2010 sniper talk say about autoaim, magnetism and zoom? Its slides were released, but no copy or detailed summary was found.
- [ ] Do Halo 3 and Reach shape aim-assist strength by their falloff ranges alone, and do they keep the friction and adhesion formula? What are Halo 2’s response curve, acceleration, friction and adhesion values, and when does its reticle turn red?
- [ ] What are Reach’s bloom curves per weapon, does zero bloom leave any spread (343 says no, Halopedia yes), what are the Halo 2 and 3 dual-wield error values, and how much is a damaged weapon’s skew used?
- [ ] How did MCC’s 60 Hz Halo 2 and 3 change per-tick aim-assist and error rates? 343 documented only first-tick travel.
- [ ] What do the five Halo 3 “flocking properties” fields (named in ASMCHAR) and Halo 2’s “animation influenced flight” and “flight noise” globals do, what does Halo 3’s “3D path available” term test, what is a swarm’s “hound distance”, and how do Halo 3 AI fly Hornets and Banshees beyond the tag help?
- [ ] What does the boolean in Halo 3’s `vs_` verbs and Reach’s two-argument `cs_` forms mean?
- [ ] How do Halo 3’s begin and commit zone sets differ, what does “begin loading next level” do, and are players outside a new zone set teleported?
- [ ] Where are Halo 2’s per-level co-op respawn weapons stored, a starting profile the engine picks or a script giving garbage-flagged equipment? Did Halo 3 pick a profile per player representation, and does Halo CE’s globals weapon list set its fixed assault rifle and plasma pistol? What interrupts a Halo CE command list besides script, such as damage, a seen enemy or a conversation, does an interrupted actor return to it, and what happens to a list on death, revert and BSP switch?
- [ ] Does crouch-walking hide a unit from Halo CE’s tracker, and by what rule? Is its true radius the tag’s 20 world units despite the “15m” label, does it use height in the campaign, and do later trackers hide crouching by speed or by stance?
- [ ] Does Halo CE’s damage-arrow test really leave front hits without an arrow, and what are the campaign Spartan’s flashlight times, given the multiplayer ones are 0?
- [ ] Which events fire Halo 2 and 3 training messages, is their display count kept per profile, how do Reach’s above and below blip thresholds work, and did ODST’s campaign have a motion tracker?
- [ ] Do Halo CE’s tag values for magnetism friction and adhesion (0.6 and 0.7), the response curve and look acceleration (0.85, 1 second, 3 times), the soft and hard landing speeds (1.5 and 5 world units a second) and the 30-tick hard landing hold? Only CHIMCE gives them. Is the flamethrower’s aim assist an MCC change, why did the PC port tie aim assist to a check that analog movement never passed, and what are the seat entry distance, flip angle and flip time values?
- [ ] Do abort-on-alert and combat-status aborts fire at once on player-team AI, whose combat status never drops below 3? Does `ai_set_active_camo` last through combat, damage and the end of a command script?
- [ ] After a revert, does music playing at the checkpoint resume, restart from its start sound, or stay silent, in any game? Is a script-started looping sound saved in Halo CE’s game state, given its unused scripting index and the 1,024 object looping sounds in the state tables? Partly answered for Halo 2 (H2DEC, music around reverts).
- [ ] Where does Halo CE’s roughly 5-minute music time-out live, given no tag field for the per-soundtag duration limit is known? Is Halo 2’s “Marty’s music time” Halo 3’s “bored now” (our guess), and what is a transition “at a marker”?
- [ ] Does any game pick or change music from combat or AI state without a script? How did Halo CE’s stops-music flag act on script-started music, and what do start_alt, stop_alt and the alternate transition sounds do step by step in Halo 2 and 3?
- [ ] How do Halo 2 and 3 apply the interior, portal and exterior scales and the cutoff distance, how does Halo 3 build audibility rooms and what do their distances encode, does occlusion come from rooms and closed doors while obstruction comes from rays, and does “instant sound propagation” mean other sounds arrive late with distance?
- [ ] Where is the listener in Halo 2 to Reach third-person vehicles and cutscenes, does the inside-cluster sound use the player or the camera, what do Reach’s inside-or-outside class binding and scale flags do, and what are the six numbers of `set_global_sound_environment`?
- [ ] Which Halo CE systems call the line-of-sight query (AI vision, autoaim’s check, navpoints), and does AI vision test objects? Does AI hearing cast any ray, or use only distance, portal flags and the cluster sound distances? What does the actor’s “glass ignorance chance” do, how does Halo 3 stop AI seeing through glass with no material flag, and do Halo 2 AI see through it?
- [ ] Do Halo CE’s area-damage, sound, camera and footstep traces skip invisible or two-sided surfaces? Does an explosion’s core radius let damage through a wall (c20) or only widen the probes (CHIMPROJ, Halo 3’s help)? A wall between a grenade and a target inside the core radius settles it.
- [ ] In Halo 2 and 3, does sphere-only `*` collision stop Havok crates, dropped weapons and ragdolls, and in which group? Do Halo 3 foliage groups stop bullets or sight? How did Halo 2 filter Havok collisions with no group field, and which Reach groups collide by default?
- [ ] Is the Halo CE vehicle floor at −256 or about −4,950? Is −2000 the only campaign deletion height, and does it apply to vehicles, items and projectiles? What is a cluster’s “transition structure BSP” for? Can Halo 2 objects fall forever, and is there any global floor? Does Halo 3’s “acceleration” soft ceiling push by a fixed amount or by depth?
- [ ] Is Halo 2’s scenario cluster data the source of each BSP’s cluster assignments, and is its checksum used to detect a changed BSP?
- [ ] Is Halo CE’s breakable state (256 bits and each vitality) saved in checkpoints, and does switching BSP away and back restore broken glass? How does area damage pick breakable surfaces? Do vehicles, thrown bodies or items break glass by touch? Do breakable floors matter to pathfinding in any game, and how does Halo 3 use its crack and hole bitmaps, sets and seed surface?
- [ ] Can players and AI push crates by walking into them in Halo 2 to Reach? What do the object’s “crate object” reference, the crate “camera” flag and Halo 3’s crate self-destruction timer do? Is the number of moving objects ever capped beyond Reach’s performance tag, and what do the minimum Havok acceleration debug globals mean?
- [ ] What are the Spartan, Elite, Grunt and Hunter capsule sizes in Halo 2 to Reach, and how do their bipeds step up stairs with no step-height field? What do “use player physics”, “suppress ground planes”, the climb inflection angle and the default ground adhesion do? Do players and AI push each other, can allies block a doorway, and which bipeds pass through others? Which body is “the behemoth” allowed a mesh shape?
- [ ] How do Halo 2 to Reach keep a unit from sticking in another, or push out one spawned in geometry, beyond the outside-BSP teleport scripts and Havok’s own recovery?
- [ ] What does Halo CE do when its 2,048-object or 256-actor table is full: do spawns skip silently, does object creation fail or force a collection, and which runs out first in play, the count or the object memory pool? What are Halo 2 to Reach table sizes and scenario block maximums, and did MCC raise any for Halo 2 or 3? How does Halo 3’s effect priority refuse effects, and what is Reach’s full-detail AI cap? How many Halo CE path requests run at once, and how many one-shot sounds can the game state track?
- [ ] How do Halo 2 to Reach combine general and specific damage with a material’s general and specific armour, and does a blank cell mean ×1 or the parent material’s value? Which global material does each character use, does any game after Halo CE keep the shield bleed-through or failing shields, what reads the damage reporting type and the “flammable” and “biomass” flags, what do “all” and “cutting” mean, which weapons use the Flood types, and how are Halo 3 Tilt’s player rows used? Halo 2 multiplies every matching pair, and a blank is 1 (H2DEC).
- [ ] What applies Halo CE’s 5,000-point flaming-death effect and after how long, does body stun apply in the campaign or to AI, what does vehicle-category damage do beyond the death line, and are Halo CE multiplayer vehicles, with 0 body and 0 shield, truly indestructible?
- [ ] What is Halo CE’s default follow distance, and how are positions near the target picked? What breaks a Halo CE allegiance (kills, damage or a weighted sum), is the threshold per team pair or per witness, and what are Halo 2 to Reach betrayal thresholds and forgiveness times? When does Halo 3’s “player needs vehicle” become true? What do Halo 3’s “lead player” mode, the “follow” and “cover friend” behaviours, Reach’s “critical betrayal” flag and the “player blocking” line do, and what do AI do when standing in the player’s aim? Halo 2’s betrayal limit and times are answered (H2DEC).
- [ ] How do Halo CE and Halo 2 to Reach AI drivers find a path, over the ground mesh with a pathfinding radius or straight at a position, and what does an area with no vehicle points do to a driver already in it? When does an impulsive Halo CE actor get in, which seat does it take, and when do Halo CE AI, Marines included, leave a vehicle? Does a turret AI use the gun’s firing parameters instead of its own or on top of them? How does a Halo 2 or 3 gunner pick a target apart from its driver, and what do the aim deviation angle, “target equality”, the vehicle engage impulses, “move position time”, “AI does not require driver”, “AI weapon cannot rotate” and “passengers adopt original squad” do?
- [ ] Do Halo 2, 3 or Reach AI ever pick up a weapon or swap for a better one on their own, and what does an AI with an empty or drained weapon do besides Halo 2’s overheat retreat?
- [ ] Which Halo CE functions did Bungie’s levels use most? In what order do `players`, `ai_actors` and `vehicle_riders` list objects, and what does `volume_test_objects_all` return on an empty list? What does `game_save` do when a save is pending, where does `camera_set` start when it interrupts a blend, which instance do `sound_impulse_stop` and `sound_impulse_time` mean when a sound plays twice, what do the two cinematic skip functions do, how many conversations wait at once and in what order, what does `ai_set_current_state` do in combat, and what do `device_set_position` and `vehicle_load_magic` return? Did original Halo CE’s `sleep_until` have a timeout?

**Claims to verify before relying on them.**

- [ ] Every item labelled U in the object system section, against C20.
- [ ] Every item labelled U in the rendering section, against the talks listed in PUBS.
- [ ] The Reach networking facts, against Aldridge’s original talk, since both sources here are summaries.
- [ ] The Halo 2 navigation facts. H2PATH is a design note written before implementation, so the shipped game may differ.
- [ ] The Halo 2 flying waypoint network. Isla’s own slides (ISLAWART, a third-party upload of unknown venue and year) say no more than H2SPACE; Halo 2’s flight hints fit it, but no source links them.
- [ ] The purpose of stub scripts.
- [ ] The engine history after Halo 4 in the lineage table.
- [ ] The checkpoint rules, which come from player experiments on Halo CE and not from developers.
- [ ] The build farm and tuning-process facts, against the original talks; both come from attendee notes.
- [ ] The Halo 3 physics model facts, which rest on one forum post.
- [ ] The gameplay field categories, against the Halo 2 and Halo 3 kits, since they describe Halo CE.
- [ ] The exit position and Halo 3 checkpoint fallback facts, which come from a forum and a player observation.
- [ ] Every fact citing CHIMVEH, CHIMCE or another CHIM key. It was written by AI agents from someone else’s decompilation, is unreviewed, and its simulation was never checked against the game. Confirm by play before building on it.
- [ ] BPOD07 (Isla on the Halo 3 Scarab) is audio only and has not been heard.
- [ ] Halopedia’s stat values (HPCEPP, HPCEPG, HPH2PG, HPMC and the HPCE weapon and melee pages), taken from tags without citing each value; some pages disagree with themselves.
- [ ] The Halo CE tick and object update orders, which rest only on unreviewed specs and one mod’s provisional notes that partly disagree.
- [ ] That a Halo CE explosion no player could see makes nothing, damage included (CHIMFX).
- [ ] The Halo 2 zone activation and audio features, which come from pre-production documents (H2ENG, H2AUDIO).
- [ ] Meanings read from Assembly field names, such as audibility “rooms”, door occluders, “physical ragdoll”, “dies with riders” and “flip window”.
- [ ] The Reach thread layout from POLYSOUPT, a third party’s transcript; and VFXW07, read only in search excerpts.
- [ ] MCC falling back two checkpoints after five quick deaths (MCCREVERT, forum reports).
- [ ] Halopedia’s cutscene and film observations (HPCUT, HPCUTG, HPFILM), and HPELEFLIP, seen only in a search summary. HPBOARD and HPHIJACK have since been opened and match the boarding facts, except who is stunned.
- [ ] That Halo 2 and 3 blend a death animation into a ragdoll (WIKIRAG, uncited).
- [ ] The checkpoint buffer counts, flags and sizes (HCMCP), read from MCC on PC, which may differ from the original Xbox games.
- [ ] The recording event codes from OCRECDUMP, seen only in a search excerpt; and that Reach’s scenario has no recordings block, which rests on one field list.
- [ ] One player’s observations: the Halo 3 jump cancel (BCH3SAVE), and the Halo CE level 7, Flood and stuck-grenade checkpoint details (CHECKPT).
- [ ] That only elevator-flagged machines carry bipeds in Halo CE (CHIMCE, against C20DEV); what the elevator flag does, lighting or stopping between end points; and that Halo 3 machines lack a collision-response field, which rests on one field list.
- [ ] That Halo 3 AI prefer targets in their own reference frame, read only from the debug global name `ai_evaluator_attack_same_frame_of_reference` (C20HSDOCX).
- [ ] Players’ reports that vehicles and Marines lodge on the Halo 2 Scarab and that shots pass through it over the hotel (HPMETRO).
- [ ] That the Halo 3 boarding stun falls on the boarded player, as Halopedia’s wording suggests, not on the boarder as the seats section says. HPBOARD also states the Warthog, Spectre and Prowler rule without naming a game.
- [ ] Every fact citing H2DEC. The code is said to match the disc, but its names and explanations are the project’s own reading of it. Confirm feel and timing by play.
- [ ] That ODST’s boarding distance is larger than Halo 3’s (Halopedia says it seems so), and that `unit_enter_vehicle` plays an animation on the host, inferred from a network note.
- [ ] Halopedia’s claims that Halo CE Legendary doubles enemy health, against the globals’ 1.4 vitality (CHIMCE) unless rank upgrades count, and that the “rate of fire” row scales projectile speed (HPLEG, HPDIFF).
- [ ] The Halo 3 grenade, trick-dodge and boarding difficulty fields (ASMTAGS), which Halopedia credits to later games and Microsoft’s Halo 3 page does not list.
- [ ] The Butcher quote, known only through Halopedia’s citation of the Sybex guide; and that Halo 2 skulls last until the console restarts (HPH2SKULL).
- [ ] Halopedia’s ranking of Halo CE melee reach by weapon and its “two thirds” of the shields for a standing melee, against CHIMCE’s single 0.8-unit probe and 75%; and that Halo CE refuses melee while zoomed.
- [ ] That Halo 2 corner riding resets a fall timer (HPAVOID only), and our reading that crouching just before a Halo CE landing cuts fall damage through the crouch lift.
- [ ] c20’s two Halo CE guarding descriptions, which may be swapped given their names; and modders’ meanings of the respawn counts (HMRESP, search excerpts only) and of the search-time and new-target fields (HMACTV).
- [ ] Halopedia’s claims that Halo CE AI cannot see a camouflaged player who neither fires nor is hit (HPCAMO) and that a lit flashlight cancels camouflage (HPFLASH); the Zealot and Elite-charge observations (HPELITE); and the feign-death reading of combat forms getting up (CHIMOBJ, BCFLOOD).
- [ ] Halopedia’s Halo 2 and 3 shield delay and refill figures (HPSHIELD), partly marked as needing citations. The Halo CE delay is settled at 6 s (HPMC, BCSHIELD), though BCSHIELD’s timings are hedged and have no stated method.
- [ ] Halo CE’s reflect friction axes, which CHIMPROJ marks unchecked and Halo 2’s help reads the other way; c20’s finding that “travels instantaneously” quadruples first-tick speed, against 343’s whole first tick; the plasma rifle’s 7.5 rounds a second; and a multiplayer needle reading the campaign difficulty.
- [ ] Inferences about flyers: that flight hints are not sector links, that Sentinels share the vehicle pilot tuning, that “buggers” means Drones, and that Halo 3’s “3D path available” term tests reachability, read from a switch name only. Also the Sapien flyer warning and its fix, from one forum thread (HMSENT); players’ report that Drones must land (HPDRONE); and CHIMOBJ’s list of maps with flying bipeds, whose companion objects page finds none in the set it checked.
- [ ] What `cs_go_to`’s optional number means (eased throttle by the help, an acceptance radius by HS3); that the placement script field holds a command script (HS3 only); and Halopedia’s co-op respawn weapons by species and regrouping at loading zones (COOP).
- [ ] CANDHUD, a pre-release spec on a personal page: its tracker, arrow and Halo 2 flash details may not match what shipped. Also Halopedia’s two lists of Halo 3 tracker ranges, and Reach trait ranges read from the MCC plugin, which may include MCC changes.
- [ ] That “obey” is the Halo CE action that runs command lists (our inference from C20AI); modders’ advice on initiative and the BSP index (HMCMDL), unexplained and partly at odds; c20’s Halo 3 combat statuses, their 12 and 2 world unit distances and the player-team floor, from community testing; c20’s exhaustion-script timing against the field help; a fan wiki’s co-op respawn timer, seen only in search excerpts; and Halopedia’s Reach Iron wording (HPRSKULL).
- [ ] Halopedia’s plasma rifle readings (HPCEPR), which may come from the tags rather than play; the flamethrower values as of MCC’s June 2021 patch (HPCEFT); and that the needler does not home on invisible targets, seen only in a search summary.
- [ ] Every playback detail in CHIMSND, from a decompilation of a different build: its 4 s stop fade and 0.7 duck may differ on the disc. Its end sound following the current 1.32 s chunk may disagree with O’Donnell’s “end of the current loop” option and EVANS19’s cadence waiting for a whole segment.
- [ ] EVANS19’s single observer on one level: the 5-minute fade-out, and the alternate-like switch coinciding with a checkpoint. AUDIO05’s Halo 2 music during loading and through cutscenes, a third-party report of a talk. A claim that Reach ran seven music layers at once against fewer than two in Halo CE, which conflicts with the 1 to 4 layer field. \[U, POPMECHU\]
- [ ] Halo 3 cross-fading ambient zones by distance, which rests on one slide line (H3AUDIO); the grenade envelope percentages, from the chart’s demo data; the class default distances, from Invader’s copy of the remastered tool, where the 2001 tool may have left zeros (INVSND); and the sound-inside-scenery rule, from a Gearbox-era tutorial, which may be a ray starting inside a closed model rather than a deliberate rule (HEKPOP).
- [ ] CHIMCOLL’s per-caller filter table, read from one build and not checked on the disc; its authors suggest shooting through a Boarding Action ladder: if bullets stop, projectiles do not skip two-sided surfaces. Also our inferences that dropped weapons fall through Halo CE player clip and that `*` sets the invisible bit, and that bipeds and items shield nobody from explosions (CHIMPROJ only).
- [ ] That Halo CE AI see through unbroken glass (CHIMCOLL’s query flags only) and that Halo 3 AI do not (C20H3AI, community testing, one source). That Reach’s “item blocker” group blocks only items, read from its name.
- [ ] The −2000 campaign deletion height (one line of CHIMCE), projectile deletion on cluster deactivation (one paragraph of CHIMPROJ, against HPSTOP), and the cluster sound distances as something AI use. That Halo 3 soft ceilings can affect vehicles and the camera, read from flag and debug names; that Halo 3 soft ceilings generalised Halo 2’s vehicle ceiling, one Microsoft sentence; and our reading that “attach to clusters by dynamic sphere” means ordinary objects use a cheaper test.
- [ ] Halopedia’s Forge deletion and invisible-ceiling notes (HPWALL, uncited) and the Reach 10 s soft-boundary timer (FRBOUND, one forger’s blog).
- [ ] That a living Halo CE biped takes half a push and a vehicle takes it doubled when the effect detonates explosives (CHIMCE, CHIMHS); Halo 2 scenery’s “physically simulates” against Halo 3’s “not physical” for the same bit; the April 2004 breakable glass line, found only in a French mirror (BWU040423); and Microsoft’s ratio of speeds for game collision damage, which may be garbled (H2CRATE).
- [ ] Halopedia’s player reports: Halo 3 objects and players sleeping after a few seconds still (HPFLOAT, HPH3ENG, no number), the Bump (HPBUMP, uncited), standing on a player’s head (HPELEV, implied by the method), dropship and Pelican riding (HPPHRIDE, HPPELRIDE, HPPELICAN), and super bounces as a large push-out from seams that depends on frame or tick rate (HPSUPERB, and MCCBOUNCE, whose author calls the explanation unconfirmed).
- [ ] Our readings that early movers make physics local to a moving body and that the Halo 2 and 3 elevator flag is for lighting only, both from Assembly help text alone.
- [ ] Halopedia’s damage tables for Halo 2, 3 and Reach (HPDMGTYPE), copies of the kits’ tables read from wikitext with no second source; the key cells to check are slow plasma ×1.5 against thin shields and bullets ×0 against thick ones. Its Halo 2 sniper example, `bullet_fast` ×0.5 against Brute health, does not match the rows read, where the 0.5 cells are under slow bullets. Halopedia’s Halo 3 skull page calls Tilt a doubling, against the whole second table HPDMGTYPE shows.
- [ ] Halo CE damage flag bit 10, “only hurts one infection form” (c20, Assembly) or “does not hurt infection forms” (CHIMPROJ); the headshot area, the `head` region (c20) or the head-flagged material (CHIMHS, CHIMOBJ); and every damage, character, pool and voice number from the CHIM keys.
- [ ] Halo CE counts that disagree: contrails 512 (C20STATE) or 256 (CHIMFX); vehicle placements 80 (C20SCNRF) or 256 (INVADER); squad move positions 64 or 32; positional voices 26 (C20SOUNDSYS) or 51 (CHIMSND); and decal geometry, 2,560 quads (CHIMFX) or about 16 × 2,048 vertices (C20DECAL).
- [ ] Halo 3’s cap of about 40 AI (TTH3AI, a news report of a modder’s claim seen only in search summaries; another search snippet gave about 20 characters or vehicles for Halo 3 and three times that for Reach); Reach’s 40 AI and 20 vehicles (VGREACH, relaying Game Informer); Halo 3’s 100 colliding particles (one ViDoc line, RVIDOC); and where Reach’s physics proxy, ragdoll and impact caps live, since Assembly’s throttle fields are rendering only.
- [ ] Halopedia’s ally reports: Halo CE Marines staying on the Warthog when the player leaves (a search snippet), betrayed Halo 3 Marines becoming fully accurate (HPMARINE), every Noble Team member but the player being invincible, the Halo 3 deduction table’s 50 and 100 (HPSCORE), and the Sierra 117 invincible Marines marked as needing verification (HPINVMAR).
- [ ] HPNPC’s claims that NPCs must reload and that downed Halo 3 NPCs pick up the nearest weapon, against C20H3AI; HPARMAB’s Reach Brutes using armour lock and evade; HPMARINE’s Marine driving and flip counts; and our readings that “AI driver enable” marks vehicles AI may drive, that the unit’s AI vehicle and danger radii are for AI on foot, that “obstacle ignore size” lets a vehicle plough through, that turret AI fire in the gun’s style, and that the ODST Wraith uses “vehicle destroyed when no driver”. Also that Halo 3’s auto-turret vehicle flag is not an MCC addition.
- [ ] c20’s `sleep_until` timeout for Halo CE, after which a script carries on as if the condition were true, against all four help dumps showing one optional short; that `pin`, the thread functions and the others are MCC additions, since every help dump comes from an MCC build; and the flag-global music pattern, from one excerpt on c20 (C20H1SCR).

**Maintenance.** When a claim is verified, change its label and add the source to the source index. When a new fact is added, give it a label, a game and a link.
