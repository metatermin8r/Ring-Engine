# Open questions

Decisions that are parked or still unmade. When one is settled, amend the
constitution if it needs it, then delete the entry here.

- **Tag edits during a recording.** A saved film only replays correctly against
  the tags it was recorded with. Decide what a live tag edit does to a recording
  in progress. Builder now reloads changed tags by itself while a level runs, which makes
  this more pressing. Settled for rewind, which cannot go back past the edit (see
  `docs/decisions.md`). Settle for saved films before they are built.
- **Console commands and saved films.** A console command can change the
  simulation, so a film has to record it as an input or stop there. The same goes
  for possessing a biped and editing in Builder. Settled for rewind in the same way.
  Settle for saved films before they are built.
- **Review of Phase 6 choices.** These were made without the developer: pool sizes
  (64 bipeds, 256 weapons, projectiles and effects, 512 moving objects), the fields
  of the five new tag types, the controls, and shields that recharge.
- **The demo's voices.** They are Windows' built-in speech. The sound is kept out of the
  repo and made on each computer, so a clone is silent until its owner makes it. Check
  Microsoft's terms before the voices are heard in a video, or record over them.
- **Review of weapon sounds.** They are made from noise and tones by recipe, and nobody
  has listened to them. How far each carries, the limit of 32 at once, and one sound for
  each effect are ours. Footsteps wait for animation in Phase 8.
- **Review of animation so far.** Made without the developer: the fields of the
  `animation_graph` tag, the six things a biped can be doing, how an empty slot is filled,
  the 72 bones, and the fifth of a second one clip takes to give way to the next.
- **The basic trooper.** The demo's character is made by `scripts/make-trooper.cs` and is
  deliberately crude. The developer's own Sentinel character is used to try animation and
  stays out of the repository: it is not meant to ship with the engine for now.
- **The second character.** The developer's Raider is the second character, with its own
  skeleton, clips and carbine, and it is on the developer's computer only, like the
  Sentinel. So the repository proves "swapping characters requires zero code" with a
  test that brings two small characters in from files, not with a second character to
  look at. The developer decided on 2026-12-18 that the Raider stays out of the
  repository.
- **Review of clips laid over, aiming and markers.** Made without the developer: that a
  laid-over clip always takes bones over, that aiming looks up pitch only, the marker
  names `right hand` and `grip`, and where the grips are on the rifle and the pistol.
  Nobody has watched a character fire, reload or aim.
- **Review of Lifeworker's 3D view.** Made without the developer: how the view is laid
  out, which biped a model is first shown with (the first that uses it, by name), that
  only the open tag's markers can be moved, that a weapon's `grip` is moved by dragging
  the weapon, and that marker numbers are rounded to a tenth of a millimeter and a
  hundredth of a degree. The handles were tried by a script, not by hand.
- **Marker names in the animation graph.** Each kind of weapon now names its
  `hand_marker` and `grip_marker`, as Halo does. Nothing uses any but the defaults yet.
- **Review of stowed weapons.** Made without the developer: the field's name
  `stow_marker`, the weapon's own marker being called `stow`, the marker names `back` and
  `hip` and where they are on the trooper, and the rifle on the back with the pistol on
  the hip. How Halo names these in its own models is not something I have found.
- **Review of footsteps.** Made without the developer: that a biped's `footsteps` is one
  effect and not chosen by surface, that the effect goes a fixed way to each side of the
  body and not under the drawn foot, that what actors hear is left as it was, and the
  footstep sound, its volume and its dust. Nobody has listened to it.
- **Review of doors.** Made without the developer beyond the six choices in the
  proposal: that a door only shuts by itself when it operates automatically, that the
  whole way takes exactly the transition time with the acceleration time inside it,
  that a door put shut at once on top of someone is drawn shut but lets them out, the
  numbers on the demo's door, and its sounds. The demo's door is in a new south wall,
  out of the fight's way on purpose, so no actor needs it. Nobody has watched actors
  use one.
- **Review of doors in pathfinding.** A machine's tag has Halo's two flags,
  `pathfinding_obstacle` and `but_not_when_open`, and the path search will not lead
  across one that is in the way. Made without the developer: that a door with neither
  flag is ignored as before, that a shut door counts as half a meter wider than itself,
  and that the navmesh is not cut, so a door standing in the open with no walls beside
  it is judged less exactly. Not done: a door that opens by itself is not treated as
  passable when it is also marked as an obstacle, so one tag should not be used both
  ways. And an actor on a firing position in a doorway still holds the door open.
- **The no-allocation test was touchy.** `Update_DoesNotAllocate` allows one of its ten
  measurements to be off, for a charge .NET makes once. Four times that charge landed
  across the first two measurements and failed the test, never twice running. The test
  now does its work three times before it measures, and is as strict as before on what
  it measures. If it fails that way again, the cause is something else.
- **Review of tags reloading in Builder.** Builder looks once a second for tags that
  another program has saved, reads them again and carries on, as the constitution
  describes and Halo's later tools do. Made without the developer: that it is always
  on, that an open tag with unsaved changes is left alone without a word, and that a
  crate or biped whose tag changed is put back at rest where it is. Lifeworker now does
  the same. The game still uses F8.
- **Review of Open in Blender.** Built as the developer asked: one button to Blender,
  and saving there to come back. Made without the developer: that the working file is a
  `.blend` of the same name beside the source; that saving writes everything that would
  be rendered, and so leaves out whatever is hidden from rendering; that the source as it
  was is kept once with `.bak` on the end; that Lifeworker imports a changed source by
  itself, but only for tags that are loaded and only while it is open; that a marker
  Blender was shown and then moved counts as moved by Blender even if it had been lined
  up by hand; that existing markers start with `from_source` off; and that Blender is
  found in its usual place or through `RING_BLENDER`. Not done: a character whose clips
  come from a folder of files, as the Sentinel's do, opens without its clips. The
  trooper's source is made by `scripts/make-trooper.cs`, so a `trooper.blend` and that
  script would disagree: decide which one the trooper comes from before editing it in
  Blender. Whether a character's `.blend` belongs in the repository is also open. Nobody
  has pressed Ctrl+S in Blender by hand yet: saving was driven by a script.
- **Review of first person.** Built as proposed, with the nine choices the developer
  approved. Made without the developer beyond those: that `moving` is mixed in by speed
  over the ground only; that reloading comes before the other clips and of the rest the
  latest wins; that readying plays whenever a weapon comes to hand, including on taking
  control; that a weapon whose clips move none of the arms' bones is drawn by itself;
  that arms are drawn with a near edge of 1 cm; that each weapon's clips live in a file
  of their own; and every number in the box arms' clips. Shown by building it: one set
  of clips per weapon means a second kind of arms cannot use the same weapon tag. The
  developer's own arms have a copy of the rifle's tag for that reason, and with the
  pistol they fall back to no arms. Halo's third game answers this with a pair for each
  kind of biped. Also open: the muzzle flash is not tied to the weapon's barrel, and the
  code that kicks and dips a weapon with no clips is still there. Nobody has played it.
- **First-person clips for each kind of arms.** Parked by the developer on 2026-12-18,
  to be decided after some time using first person as it is. Today a weapon has one
  first-person model and one set of clips, as in Halo's first game, so two kinds of
  arms cannot share a weapon tag. Halo's third game gives each weapon a pair for each
  kind of biped. Doing the same would change the weapon tag's shape. Until it is
  decided, a second kind of arms needs its own copy of the weapon's tag, and a weapon
  whose clips do not fit the arms is drawn by itself.
- **Review of level geometry.** Steps 1 to 4 of `docs/proposals/ptah-levels.md` are
  built: seen, stood on, shot at, and walked by actors. Made without the developer beyond
  the proposal's choices: that corners within a tenth of a millimeter are one corner,
  across pieces as well as within them; the limit of a million triangles; that the grid's
  boxes are 1.5 m or a forty-eighth of the level, whichever is more; that a line may land
  a hair outside a triangle's edge and still hit it; that a ball already touching a wall
  is stopped only while it is still going in; that a piece counts as bulging outwards
  when none of its corners is more than a millimeter in front of any of its faces; that
  a level with nowhere to stand still imports, with a warning; and the test room, which
  is made by `scripts/make-room.cs` since Ptah's export does not exist yet. Builder
  starts the level again when its structure tag changes, as the constitution says, but
  does not watch the `.glb` file. Nobody has walked the room by hand, and nothing has
  been tried with a file from Ptah or Blender.
- **Review of trigger volumes, flags and lists.** The first group of
  [what RingScript adds next](decisions.md) is built. Made without the developer: 48
  lists of up to 64 objects each, where Halo: Combat Evolved has 48 lists sharing 128
  references; 256 volumes and 512 flags a level, as there; that lists are cleared out
  by looking for who still holds each one, after every tick and when room runs out,
  not by counting references; that a script which cannot get a list is stopped, not
  warned; that an object is inside a volume when its center is; that a flag stores yaw,
  pitch and roll like a player start, with roll unused; that a teleported object has
  its center put on the flag, so Builder places flags at the height of a person's
  middle; that `object_set_facing` takes the flag's direction and does not turn the
  object towards the flag, which is how Halo's levels use it but is not spelled out in
  what was read; that `none` is now a word of the language; that the object and biped
  verbs take an object where they took a name, while the device verbs still take a
  name; and the *not placed* field, which has only Halo's *automatically* and not its
  three difficulty choices, since difficulty is not built. Not built: the player's
  look comes from the mouse every tick, so `object_set_facing` on the player does not
  last. That belongs with the scripted camera. `list_count_not_dead` equalled `list_count`
  until bodies stayed in the level, which they now do. Nobody has placed a volume by hand.
- **Review of checkpoints.** Built to the design in [decisions](decisions.md), with the
  save and game verbs. Made without the developer: that the two copies are kept by the
  world beside the state block, and that a snapshot holds all three, which makes it
  3.3 MB; 8 seconds before the ordinary save gives up, which is what Halo's own help
  says; 3 seconds since the player was hurt, and 3 since an enemy saw or heard them,
  before it is safe; that a glimpse does not count as knowing; that a jump is not safe,
  as in Halo; that no save at all is made of a dead player; 15 seconds for a quick
  revert and the fifth in a row to go back further, after what players saw in Halo 3;
  that the newer checkpoint is dropped when that happens; that `game_lost` and
  `game_revert` act at the end of the tick, with no wait or fade; that a level which
  has never saved keeps the old way of coming back at a start, where Halo saves at the
  start of every level by itself; that `game_won` only sets a mark; that an edit in
  Builder drops the checkpoints; and that the determinism check and replays now count
  ticks played, so a level that keeps going back still ends. Not built: the view is not
  put back, nothing shows on screen, and Halo's projectiles-in-the-air test and
  `game_all_quiet` are left out. Nobody has died in the room by hand.
- **Checkpoints beside Halo 2's.** The stricter safety test is agreed (see
  [decisions](decisions.md)). Reading Halo 2's rules turned up other differences, which
  the developer has not decided:
  - Halo 2's test has no rule about being hurt lately. Ring waits 3 seconds. Keep it as
    well, or drop it?
  - An enemy that noticed the player in the last 3 seconds stops a save in Ring however
    far away it is. Halo 2 stops at set distances. Keep Ring's as well, or drop it?
  - Halo 2 refills health, but not shields, just before it saves. Ring does not.
  - Halo 2 counts going back as quick within 8 seconds of the save. Ring uses 15.
  - Halo 2 goes back 5 seconds after the player dies. Ring waits 3.
  - In Halo 2 a request replaces a waiting one only if it is stronger, and otherwise
    changes nothing, not even the wait. In Ring the new one always replaces it.
- **A grenade can be used up without being thrown.** Not fixed, and found by reading, not
  by a test. `BipedSystem` takes the grenade from the count, then asks
  `ProjectileSystem.Fire` for it. `Fire` does nothing, and says nothing, if there is no
  room to create the projectile, so the grenade is lost. Halo 2 shipped with a fault like
  it. A fix would have `Fire` say whether it worked and take the grenade only then. The
  rest of Halo 2's own faults are listed in the [knowledge base](knowledge-base.md), and
  are worth a test each.
- **Review of the damage model.** Built to the design in [decisions](decisions.md), with
  a first `globals` tag. Made without the developer: the six materials and their names,
  since Halo's are named after its own creatures; that a part of a biped is a band of
  its height, since there are no collision models; that modifiers are a list of
  material and scale, not a field for every material; the categories, which are Halo's
  without needle and with plasma called energy; which five of Halo's flags were taken,
  and that none of its side effects were; that a headshot never kills a player
  outright, which is Halo's campaign rule; that `shield_recharge` stays a rate, where
  Halo stores a time from empty; that health and shield are kept as points, where Halo
  keeps fractions; that a rank's health and shield each replace the biped's alone,
  where Halo replaces both when either is set; that a death is loud by what reached the
  body, not by the size of the hit; that the scenario names its `globals`, where Halo
  loads one by a fixed name; the four difficulty names, which are the ones Halo's
  scripts use; that `game_difficulty_set` waits for the next start, as in Halo, and is
  kept in the state block until then; that the difficulty's damage is worked out when
  a shot is fired, and the shooter's side is kept with the shot; the numbers in the
  `globals` tag, which leave friends alone; and the trooper's head above 1.55 m with
  headshots on the pistol. Not built: failing shields, stun, regions, the damage
  response tag, the other difficulty rows, squad counts by difficulty, and any way to
  choose a difficulty but the console. `Replay.Run` always runs at normal. Nobody has
  shot a trooper in the head by hand.
- **Review of the HUD.** A crosshair, bars and counts were drawn already; this added what
  scripts control, with 27 of Halo's verbs. Made without the developer: that messages
  are a list in the scenario, filled from a `.messages` file beside the script, where
  Halo compiles a separate tag from its own text file; at most 256 messages and 16
  markers; that `default` is a kind of marker every level has, with more in `globals`;
  that a marker is only shown for a unit that is the player, since there is one player;
  that `hud_get_timer_ticks` gives a long, where Halo gives a short, because ten
  minutes of 60 ticks a second do not fit in one; that `show_hud` gives back what it
  was told, since Halo documents a result but not what it is; that looking counts after
  a turn of 0.1 radians from where the tests were cleared, and moving after half
  strength; that the objective shows for 7 seconds and a new checkpoint for 3, each
  fading over its last second; where everything is drawn, and that it is all drawn in
  code with no HUD tags; and that the prompt names a weapon by its tag's file name.
  Not built: blinking, the motion sensor, damage arrows, team navpoints, moving the
  timer, flashing help text, pick-up messages, the training checks for accept, back
  and zoom, and editing messages in Builder. Nobody has played the room with it by hand.
- **Review of melee and falls.** Built to the designs in [decisions](decisions.md). Made
  without the developer: F as the key; that holding it swings again, as in Halo; the
  times for a weapon with no melee clip, 0.15 s to land and 0.75 s in all, and that the
  arms are swung in code for one; a key frame of a third of the way through when a clip
  gives none; the pyramid as two angles and a depth, 40° by 30° by 2 m unless a weapon
  says otherwise, searched with 25 lines as Halo: Combat Evolved's melee is; a lunge of
  3.5 m within 20° of the aim, at enemies only, that ends 0.6 of the reach away;
  half a second in the air for the hardest blow, which is Halo's 15 ticks; that a
  melee makes a medium noise and one effect from `globals` wherever it lands; that the
  kill from behind is done by the melee and not by damage in general; that a biped
  with nothing in hand reaches as far as an unchanged weapon; that starting a melee
  always loses a reload; four landing fields on the biped with Halo's names, at 4 and
  12 m/s, 0.3 and 0.75 s; that a hard landing always lasts its whole time; that falling
  too fast is judged by downward speed alone; that a scenario with no `globals` has no
  fall damage; and the game's own numbers: 6, 14 and 40 m, 15 to 160 for a landing, 100
  a tick past the limit, and a melee of 45 standing and 70 to 80 running. Not built:
  actors' melee, the swinger's own view shake, sounds by material, kill credit for a
  fall, and a clip for any of it, since no character has melee or landing clips yet.
  The Sentinel and Raider, kept out of git, have no melee damage set. Nobody has swung
  or fallen by hand.
- **Review of the rest of difficulty.** Eight more of Halo's rows, a second count on
  squads, and two ways to choose a difficulty. Made without the developer: that the
  shooting and grenade rows change only the player's enemies, where Halo does not say
  who they change; that tracking and leading are added and the rest multiplied, after
  Microsoft's notes on Halo 3; that burst error is left out, because what was read
  does not say clearly what it does; that the grenade timer row scales the wait after
  another actor of the encounter throws; that a squad keeps `count` and gains
  `insane_count`, with -1 for no change, where Halo has a normal and an insane count;
  that hard rounds the halfway number up; that the extra actors share the starting
  locations; that a level always holds placements for the most any difficulty places;
  that Game takes the difficulty as a second word on its command line and Builder from
  its Scenario menu; the first-guess numbers in the game's `globals`; and that the
  room's `inside` squad goes from 3 to 5 on impossible and `door` from 2 to 3. Not
  built: the upgrade mixes, since ranks have no higher rank to become, and the rows
  for things actors cannot do yet. Nobody has played a level above normal by hand.
- **Review of sound verbs and line lengths.** Three of Halo's verbs, and speech that
  lasts as long as its sound. Made without the developer: that a sound's length is
  worked out from the sample count and rate already in its tag, with no new field;
  that it is the length at the recorded pitch, though playback varies it by a few
  percent; that the level and the player of sounds pick a version by the same rule, and
  the pick for speech is kept in the state block; that `sound` and `dialogue` stop
  being art, so changing any sound, an effect's included, makes old checkpoints
  unusable; that scripts name a sound by its path in quotes without the type; that the
  scenario's list is called `references`, as Halo's is, and holds only sounds so far;
  that `sound_impulse_time` gives ticks; sixteen sounds at once, with one more refused;
  that a sound from an actor keeps it quiet, short of dying; that a sound is heard
  where its object was when it started and does not follow it; and that a sound part
  way through at a checkpoint is not heard again after going back. One consequence
  to weigh: the voices are kept out of git, so a level whose characters speak now plays
  out differently on the developer's machine than in CI. Not built: looping sounds and
  music, `sound_class_set_gain`, and a line's own pitch in its length. Nobody has
  listened to any of it.
- **Review of cameras and cutscenes.** Fourteen of Halo's verbs, camera points and
  titles in the scenario, and skipping. Made without the developer: that a camera
  point's field of view is top to bottom in degrees, as the game's own is, where
  Halo's is side to side, and 0 means the usual; that moves ease in and out on a
  smoothstep curve, and one that interrupts another starts from rest where that one
  had got to, so the camera slows there; that the first move starts from the player's
  eyes, and a camera taken but sent nowhere sees what the player sees; that
  `cinematic_start` does only two things, hiding the display and making the cutscene
  skippable, and stops neither saving nor anyone being hurt; that any cutscene can be
  skipped, with Enter, and a skip gives up after ten minutes of ticks; that a title
  holds its own text, a place as two fractions of the screen and a text size, where
  Halo's has an index into a string list, a rectangle in pixels and a style; that
  titles come from a `.titles` file beside the script, which keeps a title's other
  settings when it is read again; four titles at once, the oldest making way; bars
  that each cover 12% of the height and slide over half a second; that with input off
  the player's biped is left to whatever else moves it; and that the room now opens
  with a five-second cutscene, which puts its first checkpoint just after it. Not
  built: `camera_set_dead`;
  `camera_set_animation`; screen effects; `cinematic_abort`; and Halo 2's field of
  view and constant-speed moves. Seen in Builder through the test harness, and not by
  a person.
- **Review of scripted animations.** Five of Halo: Combat Evolved's verbs, one from
  Halo 2 and one from Halo 3, on bipeds. Made without the developer: that a clip
  plays on the spot, where Halo moves the unit by what the clip does; that while one
  plays the biped does not walk, fire or use anything, but still turns, is pushed and
  is hurt; that `unit_get_custom_animation_time` gives the true ticks left, where
  Halo's gives two fewer so that a script can act just before the end; that a clip
  always eases out, holding its last frame, and eases in only if asked; that it takes
  over only the bones it has keys on; that the scenario's `references` now holds
  animation graphs as well as sounds, each entry being one or the other; that a clip
  is found by the name it was imported under, whatever its case; that importing still
  notes a clip named for no slot, so the trooper's `wave` is noted every time; and
  that the trooper gained that clip, and the room's opening a third camera point and
  two waving friends, moving its first checkpoint to tick 310. Not built: clips on
  scenery, clips measured from another object, `unit_set_emotion`, and holding the
  last frame for good. Seen in Builder through the test harness, and not by a person.
- **Review of allies and the AI verbs.** Allegiances, betrayal, following, held squads,
  target preference and who can be hurt: 24 verbs. Made without the developer: that a
  level starts with players and allies joined, so a level with no script plays as
  before; that every kill of a friend counts the same, and only a player's; that a
  kill short of the limit is forgotten after the same wait; forgiveness of 40, 60,
  150 and 300 s a kill, rounded from the player's measurements the decision named, and
  a limit of 2 kills, both in `globals`; that a script's break lasts as long as the
  limit's kills would; that followers go by the group of the firing position nearest
  their target, move squad only into one flagged for it that uses that group, and
  only when they have nobody to fight; a follow distance of 6 m and a margin of 2 m;
  that of several actors followed, the first is the one meant; that a held squad
  neither sees nor hears, and being hurt lets it go; that a preferred target counts
  as far nearer than it is, among enemies in sight, and is never chased out of
  sight; that sides are written `player`, `ally`, `enemy`, `outsider` and
  `guardian`; that `ai_set_team` moves the whole encounter; that
  `object_cannot_take_damage` and the cannot-die verbs act on bipeds only, and one
  that cannot die is left with a hundredth of its health; and that the room's friends
  now follow the player, with two more squads and eight more firing positions. Not
  built: conversations, `ai_kill_silent`, `ai_look_at_object`, `ai_playfight`,
  `ai_attach` and its relatives, anything for vehicles, crouching out of a line of
  fire, and lines for betrayal and forgiveness. Nobody has played it by hand.
- **Review of conversations.** Halo: Combat Evolved's `ai_conversations` block and its
  five functions. Made without the developer: three new pieces of tag schema, which are
  the block itself, a `dialogue_variant_number` on `biped`, and a `variant_number`
  beside each of a line's sounds, standing in for the tables Halo builds from its own
  characters' names; a pool of 128 conversations of 8 participants, Halo's limits,
  which adds 10 KB to the state block; that of several who suit a participant, the
  nearest to the player is taken, and never the player's own biped; that
  `use_this_object` may name anything placed, not only a biped; that the trigger
  distance is measured from everyone taking part with a body; that "nearby" means the
  run-to-player distance, that those who ran up stay until it is over, and that they
  then go back to their posts; that a dead speaker is cut off and its later lines
  left out, unless the conversation stops on a death; that one which would stop at
  once does not begin; that asking for one that is going changes nothing, and that it
  can be played again once over; that `ai_conversation_advance` said during a line is
  remembered until the line ends; that stopping one which is only trying to begin puts
  it back to "not asked for"; that a line with no sound lasts no time; that a player
  counts as looking within 30° of someone; that actors only look, come nearer or stand
  still while they have nobody to fight; that an alternate is the participant after
  the one it stands in for; that a radio unit is a friendly actor anywhere, heard
  beside the listener; that a skipped cutscene's last tick is now heard, so a line
  that starts as it ends is not lost; and the room's two conversations and their
  words. Not built: the vehicle and sergeant selection types, `set_new_name`, and any
  Builder editing. Seen in Builder through the test harness, and not by a person.
- **Review of death clips and bodies.** The developer chose that a dead biped stays a
  biped, Halo's way. Made without the developer: four new pieces of tag schema, which
  are a `damage` block of slots on each stance of an `animation_graph`,
  `hard_death_threshold` on `biped` (Halo's name, 0.5 so that what counted as a violent
  death before still does), `damage_part` on a biped's material, and
  `body_garbage_time` and `body_garbage_distance` in `globals` (30 s and 20 m); that
  clips are named `stand s-kill front gut`, after the pattern of Halo's names; that
  after Halo 2's order the other kind of death is tried, and then any clip at all, so
  one clip is enough; that a character with no clip for dying is still removed at
  once, which keeps the capsule figures and the two local characters as they were;
  that a body stops no shot, blow or line of sight, takes no more harm, and loses its
  physics body once at rest, so it does not ride a lift; that an actor which saw
  someone die forgets them, and one which did not goes on looking, as before; that a
  door ignores a body; that a body is cleared away by time and distance to players,
  with a dead player counting as where their body lies; that `garbage_collect_now`
  spares bodies near a player, where Halo's spares what a player can see; that when
  the 64 places for bipeds are full the oldest body goes, and bodies otherwise share
  those places with the living; that a script's kill is a hard death; that a back
  kill by melee is a hard death from behind; and that the trooper's head counts as
  the head and the rest of it as the gut. Not built: clips for dying in
  the air and landing dead, Halo's limp bodies, ragdolls, `ai_kill_silent`, and any
  cleanup of dropped weapons. Bodies were seen lying in Builder through the test
  harness. A death was not caught part way through its clip, and nobody has played it.
- **Review of flinching.** Halo's soft and hard pings, in the slots that death clips
  use. Made without the developer: four fields and a flag on `biped` with Halo's
  names, which are `soft_ping_threshold` (0), `soft_ping_interrupt_time` (0.2 s),
  `hard_ping_threshold` (0.25, which is what already counted as a major pain),
  `hard_ping_interrupt_time` (0.6 s) and `resists_pings`; two damage flags with
  Halo's names, `pings_resistant_units` and `does_not_ping_units`; that a threshold
  is a share of the biped's health taken from its body by one hit, so a hit a shield
  takes whole is not felt; that the soft interrupt time is how long before it can
  flinch again, and the hard one how long it is stopped, which Halo does not explain;
  that a staggered biped can still turn; that a player is never stopped; that both are
  laid over what is playing, and the clip decides which bones it takes; that a stagger
  with no clip makes do with a flinch and never the other way about; that a character
  with no such clip is never stopped either; and that a script's clip is not
  interrupted. Not built: Halo's flag that stops a unit turning during a ping, a
  flinch for the player's own view, and resetting an actor's aim after a stagger, as
  Halo 3 does. Not seen in Builder: a still picture did not catch one.
- **Review of IK.** Part 3 of the IK and Blender proposal, which the developer asked to
  have built as drafted. Made without the developer: two new pieces of tag schema with
  Halo's names, `ik_points` on each kind of weapon in an animation graph and
  `first_person_ik_points` on a weapon's first-person graph, since the proposal did not
  say where first person's would live; that the hand is always turned to match the
  weapon's marker; that a limb dead straight in its clip bends downwards; that the
  arm lets go by exactly as much as a laid-over clip or a script's clip has of it;
  that a marker with fewer than two bones above it is left alone; the markers added
  by hand to the trooper, its arms, the rifle and the pistol; that the rifle's marker
  is just ahead of the trigger, because the trooper cannot reach the barrel; and
  that the repository's first-person graphs name no points, because their clips were
  made against their weapons. Not built: Halo's marked frames that switch IK on and
  off, IK for anything but a held weapon, such as feet on slopes, and more than two
  bones. Seen in Builder through the test harness from across the room, not close
  up, and not in Lifeworker. Nobody has tried it with the developer's own characters.
- **Review of vehicles, first part.** A buggy the player gets into and drives. Made
  without the developer: the `vehicle` tag and everything in it, with Halo's names
  where it has them and the mass points kept in the vehicle tag, not one of their
  own; that a seat's place and the mass points come from the tag and never from the
  model, since models are art; pools of 16 vehicles, 8 seats and 16 mass points,
  which add 1 KB to the state block; every force formula, which Halo's public
  sources do not give: the spring that carries its share of the weight half way
  into the ground depth, the damping, a cap of three times that weight, grip as a
  quarter of what would stop a slide in one tick up to the ground's limit, and the
  engine as a pull towards the asked speed; that braking is three times the
  deceleration; that a line straight down finds the ground, whichever way up the
  vehicle is; that a wall is found by sweeping half of each mass point's size, three
  tries a tick; that reversing steers the other way; an entry distance on the seat,
  which is Halo 2's, and its bias to the driver's seat; that a weapon in reach
  comes before a seat; that getting in and out are instant; the six places tried
  for getting out, and out over the top if all are blocked; that riders are thrown
  out below 0.2 upright and the flip is offered below about 45°, after the first
  game; that a rider cannot fire, throw or strike; the chase camera; that vehicles
  now move between machines and bipeds each tick; and the buggy, its numbers and
  the yard level. Not built: everything in the "not here yet" table of
  [vehicles](vehicles.md), above all actors in vehicles, guns, clips for seats,
  and running anyone over. Driven in Builder through the test harness, and not by a
  person, so how it feels is unknown.
- **Review of actors in vehicles.** Sixteen of Halo: Combat Evolved's script functions,
  actors that walk to a seat, and a driver that goes where it would have walked. Made
  without the developer: three driving settings on the `vehicle` tag, the destination
  radius and the slowing distance under Halo 2's names and the least and most
  throttle as one pair; that a driver takes its way from the navmesh made for people
  on foot, counts a corner as turned within 2.5 m, and slows right down when more
  than 60° off its line; that a driver does not turn to look at anything; that an
  actor on its way to a vehicle does nothing else, fight included, and gives up if
  there is no way; that an actor on the player's side never takes the driver's seat
  by itself and only gets in once there is a driver, and anyone else takes the wheel
  first; that the three ways of opening a vehicle add up, with 12 m when no distance
  is given; that passengers leave half a second after the driver; that
  `vehicle_load_magic` and `vehicle_unload` give how many were moved, which Halo
  leaves unsaid; that seat names match by any part, whatever the case; and the yard's
  crew, patrol, second buggy and script. Not built: `ai_vehicle_encounter`,
  `ai_vehicle_enterable_actor_type`, drivers that get out when danger nears, and
  Builder's views of seats. Seen in Builder through the test harness: a friend in
  the passenger's seat and the patrol driving. Nobody has played it.
- **Review of firing from seats and the vehicle's gun.** Made without the developer.
  On the `vehicle` tag: a `weapons` list that holds one weapon and where it is
  mounted, where Halo has up to four and takes their places from model markers; on a
  seat, the `allows_weapons` flag and Halo: Combat Evolved's `yaw_rate`,
  `pitch_rate`, `pitch_range`, `yaw_minimum` and `yaw_maximum`, with our own
  defaults. On the `weapon` tag: a `magazine` of 0 now means it needs no ammunition,
  and `actor_firing_parameters` names the rank an actor fires it as. In the state
  block: the vehicle's weapon handle and its two angles, 12 bytes a vehicle. Rules
  chosen here: the gun is a real weapon object owned by its vehicle; only the first
  gunner's seat works it, and a seat cannot both drive and fire; shots start at the
  mount and go the way the gun points, not where the gunner looks; the gunner's seat
  goes round with the gun; a shot from a seat passes through its own vehicle until
  it bounces but can hit fellow riders; nobody throws or strikes from a seat; an
  actor that takes a vehicle by itself prefers the gunner's seat; an actor reaches a
  seat on the vehicle's middle line from its end; and a rider that is not driving
  never flees, takes cover or searches, and keeps watching where an enemy was. The
  buggy's gun reuses the rifle's bullet and is drawn as a plain box. The player's
  view at the gun is 4.5 m behind it and 0.65 m above. Not built: Halo 3's gunner
  favouring what a player driver looks at, drivers leaving when danger nears, a gun
  that spins up or overheats, and putting the gunner's own weapon away. Seen in
  Builder through the test harness: a friend at the gun, the patrol's gunner, and the
  player's view at the gun. Nobody has played it.
- **Review of collision damage.** Made without the developer. A new tag type,
  `collision_damage`, which was decided, with these fields: `minimum_velocity` and
  `friendly_scale` after Reach, `impact_speed` and `damage_scale` as Halo 3's range
  mapped to a scale, and `push_scale`, which is ours. A hit is measured as the speed
  the two close at, where Halo uses an acceleration. On `globals`:
  `vehicle_killed_unit_damage`, Halo: Combat Evolved's name, and `collision_damage`.
  On `vehicle`: `collision_damage`. On `actor`: `notice_vehicle_chance`, Halo: Combat
  Evolved's, at 0.8. In the state block: the vehicle a biped last left and when, 8
  bytes a biped. Rules chosen here: a hit needs the biped within 0.15 m of the
  vehicle's box; the throw is half upwards and leaves them at the vehicle's speed,
  which is what stops a second hit; three seconds' grace after getting out, which is
  Halo: Combat Evolved's 90 ticks; anyone standing on the vehicle, riders and bodies
  are never hit; the driver is blamed and the driver's difficulty scale applies; a
  driverless vehicle hurts in full; actors look a second and a half ahead of a
  vehicle and step a meter clear of its side; and they run where Halo's dive. The
  game's numbers: 200 damage at 13 m/s or more, a tenth of it at 4 m/s, a quarter
  for friends. Not built: the per-object mark for none, vehicles hitting each other,
  crates that hurt, damage to a vehicle or its riders from a crash, drivers steering
  round people, and a sound or effect for a hit. Not seen in Builder: it was played
  through in tests only, where raiders in the yard dodged the buggy and one that was
  chased was run down. Nobody has played it.
- **Review of crashes, vehicle health and the rest of collision damage.** Made without
  the developer. Tag fields: on `collision_damage`, `effect`; on `vehicle`,
  `causes_collision_damage`, `health`, `material`, `rider_damage_fraction` at 0.2 and
  `destroyed_effect`; on `crate`, `causes_collision_damage` and `collision_damage`; on
  `globals`, `vehicle_collision_damage` and `vehicle_environment_collision_damage`,
  Halo: Combat Evolved's names. In the state block: the damage a vehicle has taken, 4
  bytes a vehicle. Rules chosen here: a hit is now measured as the speed whoever is
  hit takes up, by the two weights, which changed the buggy's own hits by about 6%;
  whatever hits someone loses the speed it gave; crates throw upwards as vehicles
  do; a crate only hits sideways, and nobody is blamed for one; vehicles stop each
  other outright and share speed in a straight line, with no spin; a vehicle already
  inside another is let out; a crash is the speed lost to a wall or another vehicle,
  hard landings included; shots and explosions hurt vehicles too, and explosions
  throw them; a share of a direct hit goes to the driver and to player riders; a
  destroyed vehicle is removed, with its riders put out unhurt; a driver steers by
  the line to its next corner, 0.6 m clear, at its lowest throttle, and stops only
  for a person within its stopping distance dead ahead; and enemies are run down.
  Content: the buggy has 1,500 health and is heavy armor; rifle and pistol bullets
  now do a quarter to heavy armor, which nothing else uses; a crash does up to 100;
  one new stand-in sound and effect; three crates in the yard; a third HUD bar for
  the vehicle. Not built: a wreck, a blast on destruction, spin from a crash, crates
  that hurt from above, Halo's pass-through penalty, and actors on foot walking
  round a parked vehicle. Not seen in Builder: played through in tests only, where
  the yard's patrol went round the player standing in its way. Nobody has played it.
- **Review of wrecks, seat clips and the rest of the vehicle work.** Made without the
  developer. Tag fields: `destroyed_damage` on `vehicle`. Two new animation actions,
  `enter` and `exit`, and a seat's label as the name of a set of clips, which is
  Halo's way. In the state block: the tick a vehicle was destroyed, and the tick a
  biped will be out of its seat, 4 bytes each. Rules chosen here: a destroyed vehicle
  stays as a wreck, drawn at a quarter brightness, loses its weapon, cannot be got
  into or hurt, and is cleared away by the body garbage time and distance; its blast
  is an ordinary explosion blamed on whoever destroyed it, and reaches the riders it
  has just put out; a rider now leans with the vehicle, and the driver faces forward
  wherever they look; getting out by the button waits for the exit clip, with the
  controls kept, while scripts and being thrown out do not wait; a weapon is drawn
  put away whenever its owner cannot use it from their seat; shots from a seat now
  pass through fellow riders as well as the vehicle, because a rider's hit volume
  still stands while they are drawn sitting; people on foot treat a vehicle as a row
  of cylinders; riders with a player driving count anyone within 15 degrees of the
  player's aim as a hundred times nearer; and actors leave, and will not enter, a
  vehicle under a quarter of its health, which is our reading of Halo 2's "when
  danger comes near". Content: nine seat clips for the trooper by recipe, the
  gunner's seat moved back to 2.0 m, and a blast of up to 140 within 6 m. Not built:
  entering from outside by a clip, a sitting hit volume, a wreck model. Seen in
  Builder through the test harness: the crew sitting and the gunner at the gun, and
  the States view of both buggies. A wreck was not seen. Nobody has played it.
- **Review of the sandbox and AI batch.** Eight pieces, all made without the developer.
  - *Script functions.* `ai_kill_silent` removes actors at once with no clip, line,
    effect or notice to their friends, dropping what they carried. `ai_playfight` is
    our reading, since Halo does not say what it does: nothing a playfighting
    encounter's actors do hurts, though it still pushes. `ai_look_at_object` gives
    way to fighting and to getting out of the way, and `ai_stop_looking` ends it.
  - *Lines.* Four situations on `dialogue`: `hurt_friend_player`,
    `friend_killed_by_friendly_player` and `friend_betrayed` are Halo's names, and
    `forgiven` is ours. A witness is the nearest living actor of the side within 30 m
    with a clear view. A forgiveness line waits for one who can see the player.
  - *Dying in the air.* Two animation actions, `airborne-dead` and `landing-dead`,
    Halo's names, looked up in a character's first set of standing clips.
  - *The trooper's hold.* The rifle is held in at the middle of the chest so that the
    left hand reaches a marker on the fore-end. Seen from across the yard only.
  - *Actor melee.* Halo: Combat Evolved's `melee_range`, `melee_abort_range` and the
    berserk pair on the rank, and `melee_attack_delay` and `melee_charge_time` on the
    actor. Not built: the leap, and Halo's fudge factor. An actor swings at 0.8 of its
    weapon's reach, on the run. The troopers melee within 2.5 m.
  - *Crouching.* On `biped`: `crouching_height`, `crouching_eye_height`,
    `crouch_speed`, `crouch_transition_time`, with our own numbers. A new button, on
    Left Ctrl and C. Crouching lowers the eyes and what can be hit and seen, and
    slows. It does not change what a biped bumps into, so nobody gets under anything
    by it, and nothing is lifted in the air as Halo's crouch jump does. On `actor`:
    Halo's `defensive_crouch_type` without its shield and Flood kinds, and the flags
    `crouch_when_guarding` and `crouch_when_in_line_of_fire`. "Danger" is read as hurt
    in the last three seconds. Actors never move crouched.
  - *Switches and device groups.* A `device_groups` list on the scenario, up to 64, and
    `power_group` and `position_group` on a placed machine, all Halo's. On the machine
    tag one `control_type` field stands for both the "player can use" flag and the
    kind that were decided, with `call_value`. A machine in a position group never
    works itself. A switch stays solid and drawn at every position. Reach is 2.2 m.
    A new script type, `device_group`, and Halo's four functions.
  - *Looping sounds.* A `sound_looping` tag with start, loop, end, one alternate loop
    and end, and gain: no detail sounds and no weighted loop pieces. A new sound class,
    `music`. A new script type and Halo's four functions, with the tag listed in the
    scenario's references by `import-script`. Up to 8 at once. A looping sound from an
    object keeps the loudness and side it started with as the listener moves. The
    yard's music is on by default at half loudness.
  In the state block for all of it: about 2 KB more. Nobody has played any of it.
- **Review of lifts.** Made without the developer.
  - *Tag fields.* On `device_machine`: a third `machine_type`, `platform`; `travel`,
    where its open end is; `collision_response`, with Halo 2's two names; `crush_damage`;
    and a third `machine_flags` value, `early_mover`. Halo moves a platform by its
    model's animation. Ours has no model yet, so `travel` is a straight line: is that
    enough, or should a platform follow a clip once it has a model?
  - *What counts as caught.* A biped more than 0.2 m inside the platform's box that the
    next tick would push deeper. Only living bipeds on foot: crates are pushed and
    vehicles are passed through. A platform that turns back sends its device group
    back too. Are these right?
  - *Crush damage in the yard.* 1.5 a tick, so a full-health trooper lasts about a
    second and a half under the lift.
  - *Framed positions.* Every place kept in the state block changed to a point with an
    object handle, in one change: the actor's post, interest, flee-from, aim place,
    last firing position and each enemy's believed place; the walker's goal, last place
    and path corners; and the camera's blend start. A place is kept on an object only
    if it is within 0.25 m below and 2.2 m above the top of an early-mover platform.
    Left as world places: an object's own position, a machine's home, a noise and a
    spoken line, which last one tick. The state block grew by 6 KB to 1,134 KB, and its
    version is 33.
  - *Not done, against the recorded decisions.* Firing positions and areas cannot yet be
    tied to an object. Vehicles have no early-mover flag and frame nothing. Both wait
    for the first thing that needs them: actors using lifts, and dropships.
  - *Actors and lifts.* An actor rides a lift it is standing on and keeps its post
    there, but no actor walks onto one or works a switch. The yard's lift is a
    pathfinding obstacle through its whole height so that nobody walks under it.
  - *The yard's lift comes back by script* after four seconds at the top, since nobody
    up there can reach the switch. Should a platform's tag have a time to wait and
    return by itself, as a door has `door_open_time`?

- **Review of lifts that characters use.** Made without the developer.
  - *Tag fields.* `return_time` on `device_machine`: Ring's own, since Halo's
    `door_open_time` is for doors only and its default would send every platform back.
    `device_path` on `animation_graph`, written by the importer: where the first bone
    goes over the `device position` clip, up to 256 points. Halo names an
    `elevator_node`. Ours is always the first bone: is that enough?
  - *A platform follows its clip when it has one,* and its `travel` is then ignored.
    Only where the bone goes is followed, not how it turns, and the solid shape is
    still one box.
  - *Lift links are made by the bake, not placed.* Every early-mover platform is
    linked from beside its shut end to beside its open end, on the first of its four
    sides that has somewhere to stand. Halo's designers place hints. Should a level be
    able to say which side, or turn a lift's link off?
  - *Sending for a lift needs no switch.* An actor that finds it away sends for it, if
    it is at rest with nobody on it. A ride costs 12 m of walking in the search, and an
    actor gives up after 45 seconds.
  - *Firing positions take a lift's frame by where they are placed,* as in Halo 2, with
    no field. Move positions do too. Starting locations are kept on a lift only by the
    actor's post. Ring has lettered groups, not areas, so nothing was done for areas.
  - *Not done.* Nobody fights from a lift's deck by choice. A vehicle's driver does not
    take one. The vehicle early-mover flag still waits for dropships.
  - *The state block* was 1,137 KB at version 34.

- **Review of switches for characters, and two fixes.** Made without the developer.
  - *Characters use switches,* which Halo's never do, so the rules are ours. For a
    lift: a switch that would do it, within 5 m, is used in place of sending the lift
    directly, and with none the lift is still sent directly. For a gate: only one
    marked `pathfinding_obstacle`, only when there is no other way at all, and by
    anyone on foot, friend or enemy. Is "anyone" right, or should a tag say who may?
  - *A switch with no power stops a gate being opened, but not a lift being sent for.*
    Changed since: see the review of lifts worked by their switches, below.
  - *Friends follow up a lift.* No code was needed: following goes by firing positions,
    and the yard's friends had none. They now have four on the ground and three on the
    lookout, and the yard's script tells them to follow.
  - *The navmesh seam fix.* A goal up to 2 mm outside the view from the last corner is
    walked straight to. Before, a goal on the line between two pieces could add a
    corner past it. No other test changed. Whether paths in the three levels changed was
    not compared.
  - *The state block* is 1,138 KB and its version is 35.

- **Review of who works switches, and the long way round.** Made without the developer.
  - *Two biped flags.* `cannot_open_doors_automatically` is Halo's unit flag: automatic
    doors do not open for such a biped. `cannot_use_switches` is ours: such a biped
    never goes to a switch for a gate, and as a player is not offered a switch. At
    first it sent a lift directly instead of by its switch. Changed since: see the
    review of lifts worked by their switches, below.
  - *A switch is weighed against the way round.* Its cost is the walk to it, the walk
    on with that door open, and 8 m. The question is only asked when the way there is
    exceeds 1.5 times a straight line plus 8 m, to keep the extra searches rare.
  - *Only doors that are out of the way once open are opened:* `pathfinding_obstacle`
    with `but_not_when_open`.
  - *Walkers steer round switch posts,* as round crates. Before, one could walk into
    the post it had just used and stay there.
  - *The yard* has a walled pen behind its gate, a new gate tag with the two flags, a
    switch on each side, two firing positions inside, and `(pen)` and `(follow)` in its
    script. `(up)`, `(down)` and `(pen)` now stop the friends following first.

- **Review of lifts worked by their switches.** Made without the developer. It answers
  the two questions the reviews before it left open, with one rule.
  - *A lift that has switches goes only for a switch.* Before, a character with no
    switch near sent the lift directly. Now that only happens for a lift whose device
    group has no switch in it at all. So a switch with no power locks its lift, and a
    biped with `cannot_use_switches` takes no lift that has switches. Is that the rule
    you want, or was the easier one better for building levels?
  - *What this asks of a level.* A lift with switches needs one within reach at each
    end: within 5 m of where characters wait, and reachable from on the lift. The bake
    says so when an end has none. A lift with one switch at the bottom, which used to
    work from both ends, now only works from the bottom.
  - *Lifts nobody can take are left out of the path search:* no power on the lift, no
    power on any of its switches, a biped that never works a switch, and any lift for a
    driver. They used to walk to the lift and wait 45 seconds.
  - *A lift whose switch is missing at one end only is still linked.* Someone who
    tries it from that end waits and gives up. Closing a lift one way only would need
    one-way lift links.

- **Review of rigid-part models, the first piece of dropships.** Made without the
  developer.
  - *A file with clips and no skeleton has its parts as its bones.* No option turns
    this on or off: it goes by what is in the file. A file with no clips still comes
    in with no bones. Is that the right test, or should Tool have an option to say so?
  - *Turning a model that faces along X is a script,* `scripts/turn-gltf.cs`, not an
    import setting. The model and animation graph tags have `turn_around`, which is a
    half turn only. Should they take an angle instead?
  - *The stand-in dropship* is 8 parts and 20 boxes, with one clip, `landing`. That name
    is not a slot yet, so importing it warns. The slots a vehicle's clips fill come
    with the piece that works its legs, engines and ramp.
  - *The Kestrel* is brought into the working folder and ignored by git, as the
    Sentinel, the Raider and the assault rifle are. Its emission map, its box
    collision file and its cabin lights file are not used yet.
  - *The order of the pieces still to build* is in `docs/decisions.md` under Dropships.

- **Review of dropships.** Five pieces, all made without the developer.
  - *Flying is ours.* Halo's `human_plane` type and its speed, slide and turn fields,
    with Halo: Combat Evolved's biped bank fields borrowed for tipping, since vehicles
    have none. A flyer never tumbles: its attitude is worked, not solved. Its pilot's
    engines carry its weight, so "real physics" is its weight with nobody flying, its
    legs on their springs, and its mass points stopping it. Is that enough, or should
    it be able to roll over and crash?
  - *Up and down are jump and crouch,* as on Halo 3's flyer, and the ramp is the reload
    button. Rising and sinking use the slide speeds, as Halo's flying bipeds do.
  - *Tag fields on `vehicle`:* `animation_graph`, `flags` with `early_mover`, the four
    slide fields, the four bank fields, `landing_height`, `landing_time`,
    `landing_frames`, `hatch_hinge`, `hatch_open_angle`, `hatch_time`, `hatch_frames`,
    `collision_boxes`, `ai_sideslip_distance`, and `exit_position` on a seat. On
    `animation_graph`: `vehicle_landing`. A vehicle now has up to 16 seats, not 8.
  - *A hollow hull is boxes typed into the tag,* with one hinge. Halo's follows its
    model bone by bone. The Kestrel's 19 boxes were typed in from its collision file
    by hand: should Tool read such a file?
  - *One clip serves the legs and the hatch,* by frame ranges on the vehicle tag. A
    bone belongs to the hatch if it moves within the hatch's frames.
  - *The legs come down by height above the ground,* and whenever nobody is flying.
    The engines turn with them, since the Kestrel's clip moves both together.
  - *Orders take a cutscene flag,* not a point from a named set as Halo's do, and each
    flying function takes a tolerance, since a function has one form here. Each actor
    holds up to eight orders. Only "no longer flying anything" aborts an order: being
    hurt or alerted does not yet.
  - *A pilot does not think.* With no orders it holds its ship still. It will not get
    out by itself, fight, or flee a failing ship.
  - *Getting out in the air* is allowed, for the player and for scripts.
  - *Nothing stops a script unloading with the hatch shut.* The seat's exit place is
    used whatever the hatch is doing.
  - *Not built:* recordings, the dropship's gun, its emission map and cabin lights, a
    pilot avoiding things in its way, and riders' own clips for the bay's seats beyond
    the passenger clips they already have.
  - *The state block* is 1,154 KB and its version is 36. The actors' part grew by 16 KB
    for orders.

- **Review of flying characters.** Made without the developer. The design was decided
  on 2026-12-20; these are the choices made in building it.
  - *The tag fields are Halo: Combat Evolved's,* with `flying_` in front, on the biped:
    bank angle, apply and decay times, pitch ratio, top speed, sidestep speed,
    acceleration and deceleration. The numbers are ours. Left out: its turn rate and turn
    acceleration, since the biped's own `turn_speed` serves, and its crouch speed
    modifier, since for a flyer the crouch button is the way down. Should crouch slow a
    flyer as in Halo, with another control for down?
  - *"3D firing positions" is on the encounter,* as in Halo: Combat Evolved, not on the
    squad as in Halo 2. It is written `three_d_firing_positions`.
  - *Flight hints* are a block on the scenario: 16 hints of 16 points. A flyer picks the
    hint and the points to join and leave it by itself, by the shortest way. Halo 2's
    areas name a hint and a point; ours do not, since firing position groups have no
    settings of their own. A flyer uses one hint at a time: nothing joins two.
  - *The swept test is three balls,* stacked to the flyer's height, against scenery,
    shut machines and the level's walls only. Crates, vehicles and people are steered
    round instead, by eight tries: up, right, left, down, then each again more steeply.
  - *A firing position is where the feet go,* for flyers as for walkers.
  - *A flyer never touches down.* It has no landing, perching or walking, which Halo 2
    has. It never melees.
  - *Flyers are left out of the navmesh's sizing,* so adding one to a level does not
    mean generating pathfinding again.
  - *A flying player* can be saved at a checkpoint in the air, since it is never on the
    ground.
  - *The drone* is a stand-in made by recipe, with the pistol, 45 health and no shield.
    It has no clips, so it leaves no body.
  - *Not built:* flying clips; a flyer's own sounds.
  - *The state block* is still 1,154 KB and its version is 37. Each biped grew by 8
    bytes for how far it is tipped.

- **Review of the flyer and dropship leftovers.** Made without the developer.
  - *A way in for a group* is a `flight_entries` block on the encounter: a group
    letter, a flight hint and a point, as Halo 2's areas pair a hint with a point. It
    is edited in Lifeworker, not Builder.
  - *Wandering* is two fields on the actor tag, `flight_wander_distance` and
    `flight_wander_time`. Halo 2 names the behaviour and gives no settings, so the
    fields and the rule are ours: a place within the distance, a third as far up or
    down. The drone wanders 2.5 m.
  - *Flight hint points in Builder* go in 2 m above the click. A click with a point
    selected goes on from it; with anything else selected it starts a new hint.
  - *A gunner's seat that stays put* is a seat flag, `fixed_in_place`. Halo needs
    none, since its seats hang on bones. Without the flag a gunner's seat still goes
    round with the gun.
  - *The dropship's gun* is the buggy's gun, longer and a little slower, with the
    buggy gunner's firing settings. The gunner in the yard's drop is a squad of its
    own, loaded by the script. Halo's built-in gunner on a seat is not built.
  - *A pilot keeps clear of vehicles only,* each taken as a ball as wide as it is
    long. Walls and ground are left to whoever places the flags.
  - *Giving up orders* is Halo's two functions, with the actor named first as all our
    order functions have it. A hit on the ship counts as well as one on the pilot, since
    a pilot in a ship that passes nothing on is never hurt. Only hits from when the
    script turns it on count. Halo's third, `cs_abort_on_combat_status`, is not built.
  - *Vehicles remember when they were last hit,* whether or not they can be destroyed.
  - *Cabin lights are surfaces that glow, not lights.* A model's material has an
    `emission` image and an `emission_color`, from glTF's emissive image and color, drawn
    as a second pass with no shader of our own. The Kestrel's lights image is used this
    way. Its `CabinLights.json` asks for real lamps that light what is near them. That
    needs a shader of our own, and so a shader compiler, which is a dependency for the
    developer to sanction. Halo does this with light tags attached to objects.
  - *Importing a model again does not add a glow* to a material that was imported
    before, since settings changed by hand are kept. Choose the new bitmap in
    Lifeworker, or import with `--fresh`.
  - *The state block* is 1,156 KB and its version is 38. The actors' part grew by 2 KB.

- **Review of recordings.** Made without the developer. The design was decided on
  2026-12-19 and 2026-12-20; these are the choices made in building it.
  - *What is recorded is the per-tick control record,* `PlayerInput`, as decided. The
    stream stores only what changes, as Halo's does, in a format of our own: one byte
    of flags and the changed values, or one byte for up to 128 ticks of no change.
    Thirteen seconds of flying is 57 bytes.
  - *A recording keeps more than Halo's:* the name of the unit it was made on, where it
    began and where it ends. Halo's has none of these.
  - *Where it ends is from a fresh level,* not from the take itself: when it is named,
    Builder plays it again from its start in a level that has just begun and keeps that.
    Tool compares against the same replay. So a recording made mid-fight still checks
    clean, and Builder says at once if a script will get something other than the take.
  - *The check is a Tool command,* `check-recordings`, with 2 cm and half a degree of
    slack. The yard's own recording is also held to it by a test, in Release only, as
    the replay baseline is. Tuning the dropship's tag will fail that test until the
    fly-in is recorded again. Should the test go, and the check stay with Tool?
  - *`recording_place`* is ours. Halo's scripts teleport the unit to a flag first.
  - *A vehicle is played on directly,* with nobody in its seat, and a driver's controls
    are ignored meanwhile. A recording made while driving is of the vehicle.
  - *`recording_play_and_hover` holds the ship* by going on working its controls with
    nothing asked of them, until the recording is killed or another is played.
  - *Sixteen play at once.* Halo's table has 64. A level holds 128, and Halo's 1,024.
    A recording can be 32,767 ticks, as Halo's length field allows: nine minutes here.
  - *The level now has a data file,* `.scenario.data`, for the controls. A level with
    no recordings has none.
  - *Adding a recording does not restart a level's scripts.* Deleting one does.
  - *F9* starts and stops recording in Builder. Halo's editor also offers set-up
    script lines before recording; ours has the console for that.
  - *Not built:* recordings in AI command lists, since there are no command lists;
    Reach's animation capture; recording more than one unit in a take.
  - *The state block* is 1,157 KB and its version is 39.
- **Review of choosing who to play.** Made without the developer, on 2026-12-24.
  - *Halo's editor* has the designer click a unit in the game view and press a key to
    take it over. Builder already did that for a biped with Tab. What is new: a
    selected vehicle is taken too, and the words beside Play say who Tab will make you.
  - *A vehicle is taken through its driver's seat,* because here the player is always a
    biped. With a driver, you become the driver. With none, the player's own biped is
    moved into the seat from wherever it was. Would you rather a fresh biped were made
    for the seat, leaving the player where they stood?
  - *`cheat_bump_possession`* is Halo's, under its name, as a function and not a
    global, since RingScript has no globals of the engine's. It is off when a level
    starts.
  - *Whether it is on lives in the state block,* so a checkpoint keeps it and a replay
    repeats it. Builder carries it across a reset, as it does an overlay. Game does not.
  - *What counts as walking into someone* is ours, Halo's being unknown: within 15 cm
    of touching, and within about 60 degrees of the way the player is pushing. Only
    living bipeds on foot are taken, never a vehicle or someone seated.
  - *Half a second* must pass before the next one, so a crowd is not run through in a
    blink.
  - *A recording turns it off* for as long as the take lasts.
  - *Not built:* Halo's third-person and fly cameras for whoever is taken over, and
    taking over the unit under the crosshair while playing.
  - *The state block* is still 1,157 KB. Its version is 40.
- **Review of the recording and possession leftovers.** Made without the developer, on
  2026-12-24. None of it changes the state block.
  - *Set-up lines* are Halo's, asked for before a take. Here F9 while editing asks,
    and F9 while playing starts at once with none. Halo's editor always asks.
  - *The lines are kept in the recording,* in a new `setup` field, which Halo's does
    not have. The check runs them again in its fresh level before it plays the
    recording, so a take made alongside others still checks clean. They run at no
    other time: a script that plays the recording sets the scene itself.
  - *Several units in one scene* is a take each, with the earlier ones playing, started
    by set-up lines. That Halo's designers worked this way is an inference. The
    *Record alongside* buttons write the lines. Recording two units in one take is
    not built, since only one can be at the controls.
  - *F8 takes over whoever is in the middle of the view,* up to 300 m off. It is ours.
    A vehicle is taken through its driver's seat, as with Tab.
  - *Backspace cycles the camera,* Halo's key in its editor, and Builder's only: in
    Game, Backspace starts the level again. Third person is 3.5 m behind the head.
  - *Halo's third camera is a fly camera.* Ours stays where the third-person camera
    was and turns to watch, because the keys that would fly it are driving the unit.
    Is that the camera you wanted for watching a take, or should it follow?
- **Review of the motion tracker, damage arrows and flashing.** Made without the
  developer, on 2026-12-24. The split was decided on 2026-12-20: these three are drawn
  from the state block and never kept.
  - *The tracker's rules are Halo: Combat Evolved's:* living units that move, fire or
    throw, sixteen at most in object order, height ignored, a crewed vehicle on its
    rider's side and an empty one a friend, a look twice a second, ten looks of fading
    echoes, near dots pushed outward by the same power of 0.7, and a sweep every 2.1 s.
  - *Its two numbers are in `globals`,* as Halo's are in its HUD globals:
    `motion_sensor_range`, 25 m, and `motion_sensor_speed`, 1.5 m/s. Halo stores the
    speed squared and per tick. Crouch-walking shows, as Halo's numbers say it should.
  - *How long a shot or a throw shows* is ours: half a second.
  - *A vehicle's dot is larger by a fixed amount.* Halo has a blip size on each unit.
  - *Colors are ours:* the shield's blue for friends and red for enemies. Halo has
    yellow friends and an orange self.
  - *What the tracker remembers is the display's own,* so after a revert the echoes
    are missing for a few seconds. That was accepted when the split was decided.
  - *Arrows are Halo's four edge counters,* kept in the state block as the tick each
    was last set. Halo's reported behavior is odd: front hits show no arrow and rear
    hits go left or right. Ours is the plain one: front is top, behind is bottom.
  - *The side comes from the way the hit pushed,* or failing that from where whoever
    did it stands. A hit with neither, such as a fall, has no arrow and keeps the red
    top and bottom that every hit used to have. Should that red go altogether? Halo
    has no such thing.
  - *`indicator_points_down`* is Halo's damage flag, added to ours.
  - *An arrow fades over its last quarter second.* Halo's snaps off.
  - *The flash is Halo's:* half-sine pulses of 0.45 s, three in every 3 s, starting
    when the part begins to flash. When each began is the display's own memory.
  - *Low ammunition is a quarter of a magazine,* for every weapon. Halo's weapon HUD
    sets its own cutoff, and there are no HUD tags here yet.
  - *`hud_show_motion_sensor`, `hud_blink_health`, `hud_blink_shield` and
    `hud_blink_motion_sensor`* are Halo's.
  - *Not built:* the flashlight and its meter, camouflage, warning sounds, the shake
    and screen flash of a damage effect, and Halo's aim kick from a big hit. A
    flashlight's beam needs real lights, which wait on the shader decision.
  - *The state block* is still 1,157 KB. Its version is 41.
- **Review of AI weapon handling.** Made without the developer, on 2026-12-24. The
  three things decided on 2026-12-21 are in; trading and picking up weapons still wait.
  - *Never running out* was built already.
  - *Heat is new for every weapon,* players' included, since heat stopping at the
    overheat point means nothing without it. The fields are Halo: Combat Evolved's:
    `heat_generated_per_round`, `overheated_threshold`, `heat_recovery_threshold` and
    `heat_loss_per_second`, with Halo 3's `overheated_heat_loss_per_second` and an
    `overheated_effect`. Not built: Halo's heat detonation, battery age and misfires.
  - *An actor's weapon stops a thousandth short of overheating,* so it never waits.
  - *Heat is written down only when a shot is fired,* with the tick, and worked out
    from that. So a weapon on the ground cools with nothing looking at it.
  - *The dropship's gun now heats up,* to have one weapon that does: 0.06 a shot,
    cooling 0.15 a second. Is that the weapon you would have chosen?
  - *A starting location gets `initial_weapon`,* an entry of the level's weapon
    palette, as in Halo 2. Halo 2 also has a second weapon; ours does not.
  - *`grenade_type` is `default` or `none`.* Halo 2's is a list of its kinds of
    grenade. Here a body or a rank names one grenade, so there are no kinds to list
    yet. `none` survives `ai_renew`.
- **Review of damage responses.** Made without the developer, on 2026-12-24.
  - *The tag is Halo 3's idea with fewer parts:* a list of responses, each for
    shielded hits, unshielded hits or all, with a screen flash and a camera shake.
    Left out: rumble, since there are no controllers; Halo's flash types (lighten,
    darken, invert and so on), since the display can only lay a color over the
    picture; the fade curve; the directional flash; and the camera impulse.
  - *The level notes one response at a time,* in the state block: which, when, and
    whether it landed on a shield. The flash and shake are drawn from that note.
  - *Which wins is Halo: Combat Evolved's rule:* a new one takes over unless the one
    showing has a higher priority and longer left than the new one lasts.
  - *The shake is not random.* It is three wobbles that never line up, so the same
    moment always looks the same. Halo draws it from a generator of its own.
  - *Default tags:* `globals/hit`, `globals/blast` for the grenade and a vehicle
    blowing up, and `globals/friendly_fire`. The numbers are a first guess.
  - *The red at the top and bottom* for a hit with no direction is still there, on
    top of the flash. With responses in, should it go?
  - *Not built:* the jolt to aim from a big hit. The view owns where the player
    looks, so it needs the level to keep an offset that the view adds.
- **Review of breakable glass.** Made without the developer, on 2026-12-24. The design
  was decided on 2026-12-20.
  - *What is breakable is a flag on the level model's material,* set in Lifeworker and
    kept by an import. How a face is marked in Ptah is still parked, and nothing here
    reads a name. `see_through` is the flag decided on 2026-12-20, added with it.
  - *A piece is one mesh of the level,* or as much of it as is in a breakable material.
  - *One number for every breakable piece:* `breakable_surface_vitality` in `globals`,
    8, which a rifle shot of 9 breaks. The decision says health comes from the
    material through `globals`; with one kind of breakable material there is one
    number. It becomes a list when surfaces have kinds.
  - *Damage is not added up.* One hit must do it all, as the one bit a piece has
    allows. Damage modifiers do not apply: glass is not one of the six materials.
  - *A blast is measured to the box around the piece,* and counts its least damage
    at that distance, so no random number is spent on glass.
  - *Glass is drawn in its material's color, see-through by `opacity`,* from the
    level's collision and not its model, because that is what knows which piece is
    which. So glass has no image on it.
  - *Physics:* each piece is its own body, numbered after the level's. A broken one
    moves to a layer that touches nothing. Jolt's saved state does not say which
    layer, so it is set again from the bits after every restore.
  - *The physics part of the state block grew from 640 to 672 KB* to have room for
    256 more bodies, so the block is now 1,192 KB. Its version is 43.
  - *The test room has a window* on its low wall, so that there is glass to try.
  - *Not built:* glass on objects.
- **Review of the HUD, damage, glass and weapon leftovers.** Made without the
  developer, on 2026-12-24.
  - *Battery age* is Halo: Combat Evolved's: a shot adds to it, it never comes back,
    and it slows firing and cooling and brings misfires. A drained battery will not
    fire at all. The five fields keep Halo's names. An actor's never wears, as decided.
  - *Heat detonation* is Halo's threshold and fraction. The weapon is destroyed and
    its `detonation_damage_effect` goes off at the holder's hands, sparing nobody.
    Only a weapon in someone's hands can, never a vehicle's.
  - *The random numbers* are drawn in Halo's order, misfire then detonation, and only
    by a weapon that has those fields set, so nothing else's luck changes.
  - *The coil gun* is new content to try these on: a plain box by the yard's start,
    with its own sounds by recipe. Is it wanted, and is its name?
  - *Stun* is Halo's: hits add up to a cap, time adds up to the globals' cap, and it
    ends at once. It slows running by the movement penalty and an actor's turning by
    the turning penalty. Halo scales jumps by the turning penalty and never reads the
    jumping one; here jumps use the jumping penalty. A player's turning is not
    slowed: where they look is theirs. Flyers are not slowed.
  - *Whether stun applies to actors in Halo's campaign is not known.* Here it applies
    to everyone. All three penalties are 0.7 and the cap is 1.2 s.
  - *The lines chosen by category* are Halo's: `pain_falling`, `death_falling`,
    `death_agonizing`, `death_flying` and ten `killed_enemy_` lines. A character
    without one says its plain line. Halo's `hurt_enemy_` lines are not in.
  - *"Thrown" means a push of 4 m/s or more.* Halo's test is an acceleration of 2.
  - *The jolt to aim* is kept by the level as an offset that is added to where the
    controls point, and the view adds the same. Its direction is ours: half to all of
    the angle upwards, and up to half sideways. Halo's is not published.
  - *Camouflage:* Halo's value from 0 to 1, with a three-second fade where Halo's is
    four. A shot's ding is on the weapon, 0.3 unless set, and never takes the last
    0.05, as in Halo. How Halo's sight reads the value is unknown: here seeing is
    multiplied by what is left to see. The tracker hides whoever is more hidden than
    not. A lit flashlight cancels it, as Halopedia says of Halo.
  - *Who is camouflaged:* a rank's flag, as in Halo; `unit_set_active_camo`, Halo 3's;
    and `cheat_active_camouflage`, Halo's cheat, as a function. No pickup yet.
  - *Someone camouflaged is drawn a tenth solid.* Their own arms are not faded.
  - *The flashlight* has a time and a recharge time on the biped, 60 s and 20 s on the
    trooper. Halo's unit has power-on, power-off and lifespan. V turns it on. It is a
    new button in the recorded controls, which does not change old recordings.
  - *Warning sounds* are the five Halo's player has, named in `globals` and made by
    recipe. They are played by the display from the level, and nothing about them is
    kept. Halo latches eight states; the three it does not use for the player are out.
  - *Glass* now throws shards and makes a sound, through `breakable_surface_effect`.
    Builder boxes each breakable piece while editing.
  - *The state block* is 1,195 KB, 3 KB more for what each biped and weapon now keeps.
    Its version is 44.
- **Review of the allocation checker.** On 2026-12-24 the build machine twice failed a
  test that checks a level allocates nothing as it runs. The cause was chased down, and
  it was two things.
  - *The count itself jumps.* A thread allocates from a chunk of about 8 KB. While a
    background collection is under way the collector takes every thread's chunk back,
    and `GC.GetAllocatedBytesForCurrentThread` then reports the unused part as
    allocated. Making a world allocates buffers big enough to start one. With
    background collection turned off the jumps never happened; with it on they
    happened in every run, in whichever system was running at that moment. The 4,640
    bytes the build machine reported is one of the values seen here.
  - *The checker now collects before each window,* which hands the chunk back first.
    Measured both ways: 12 of 960 windows jumped without it, and none of 960 with it.
    Its rule is as it was before that day: at most one of ten windows may be off.
  - *Two static tables were made in the middle of a tick.* `WaysRound`, in the pilot's
    and the flyer's steering, was a table that .NET creates the first time its class's
    statics are touched: 72 real bytes, once in a process, on the first tick a pilot
    steered round something. They are now plain numbers read from the program.
  - *What is left* is a few dozen bytes on the very first tick of the first level in a
    process, in the vehicle, biped and physics steps. It was not pinned down. It may be
    the first call into each function of the physics library. Should it be chased?
  - *Three older tests* measured one long stretch by hand. They use the checker now.
- **Review of full pools, the melee leap, and positions in vehicles.** Asked for on
  2026-12-24 as three pieces. Two of them turned out to be partly built already, and the
  docs that said otherwise were out of date: actors have meleed since 2026-12-23, and
  places kept in a dropship's bay have ridden with it since dropships. What was built is
  what was truly left of each. Made without asking:
  - *One new tag field for full pools:* `flags` on `effect`, with
    `required_for_gameplay`, Halo: Combat Evolved's name. Its other two effect flags
    were not taken. `explosion` and `glass_break` have it.
  - *What goes when room is short* is ours, since Halo does not say: loose weapons before
    crates; of the weapons, the one dropped longest ago first and one nobody has held
    last; crates in pool order; and nothing a player is within `body_garbage_distance`
    of. No new field was added for the distance. A full pool of weapons goes by the same
    rule. A weapon now keeps the tick it was dropped.
  - *A projectile that is refused is now said on the console.* Before, it was not.
  - *The physics state was closer to its limit than anyone knew.* A test that drops 512
    crates in one heap got to 682 KB of the 688 KB set aside: 6 KB from a save that
    fails. Nothing guarded against it. Now the state is measured after every tick, and
    within 96 KB of the limit loose things are cleared away: at least 8 a tick, and one
    more for each KB it is over. In that test 55 of the 512 go and the state stops at
    593 KB. Raising the room by 96 KB instead, so that all 512 stay, was put to the
    developer on 2026-12-24: it stays as it is for now. The test that asked for all 512 was changed to ask
    that saving never fails and at least three quarters stay.
  - *Measuring costs about a millisecond* with 512 crates moving, which is too much to
    pay every tick. So it is skipped while the level holds too few bodies to be near the
    limit, by a count that allows 2 KB for each loose thing, 4 KB for each biped and
    vehicle and 192 bytes for each thing that does not move. Those are guesses with
    room to spare, from one measured heap.
  - *Already built, and only tested or written down here:* a script's stacks and lists,
    bipeds, and every small table. The decision said sounds are dropped by priority.
    What is built drops the quietest and never cuts speech. Decals do not exist.
  - *The melee leap:* `melee_leap_range`, `melee_leap_velocity`, `melee_leap_chance` and
    `melee_leap_ballistic` on `actor`, Halo: Combat Evolved's names. The velocity is in
    meters a second, where Halo's is in world units a tick. Halo gives the ballistic
    value no meaning, so ours is how much of a true arc the leap is. Whether to leap is
    decided once as it sets off, it leaps once, and it leaps without a clip, where Halo
    refuses to. No character in the game leaps: every default is 0.
  - *`melee_fudge_factor`* on `actor`: the gap between the two bodies at which it
    swings, capped at its reach, with 0 for the old four fifths of its reach. Halo's is
    where a clip starts, which we have no clip for.
  - *The difficulty's two melee rows,* `melee_delay_base` and `melee_delay_scale`:
    the actor's own delay times the scale, plus the base. Halo names them and no more.
    At their defaults nothing changes.
  - *Firing positions and move positions in a vehicle* take it as their frame if they
    are placed on its floor where it is placed, with no new field, as on a lift.
  - *Whoever stands in such a vehicle uses only the firing positions that ride in it,*
    and nobody outside uses those. That is strict on purpose: nobody finds a way on foot
    between a vehicle's floor and the ground, which is Phase 11's "walking level". They
    walk straight across the floor, with no navmesh, and wait to leave until it is
    slower than half a meter a second.
  - *"On a vehicle" was too loose, and is fixed.* It meant anywhere inside the box of
    the vehicle's size, which took in the ground under a parked dropship. A patrol
    point in the yard sits there, and would have flown away with the ship. It now means
    over the top of one of the vehicle's solid boxes, not counting its hatch. This also
    changes which kept places ride, which was built with dropships.
  - *A fault found on the way:* someone standing in a carrying vehicle and told to walk
    was looked up as if the vehicle were a lift. Fixed.
  - *The state block* is 1,197 KB and its version is 45. Every level's checksum changed,
    and the recorded baseline was made again.
  - *Not built:* a clip for the leap, Halo's `suicidal_melee_attack` flag, walking on
    and off a vehicle, positions on a vehicle that a script made, and decals.
- **Review of big characters.** Asked for on 2026-12-24, for things the size of a Hunter
  on foot and an Enforcer in the air. The design was decided on 2026-12-20: one walkable
  area for the usual size, as in Halo 2. Made without asking:
  - *Three new kinds of tag field.* `ai_size` on `biped` and `crate`, Halo 2's name and
    values. Four obstacle sizes on `actor`, Halo 2's names: `obstacle_ignore_size`,
    `obstacle_smashable_size`, `obstacle_leap_min_size` and `obstacle_leap_max_size`.
    And `pathfinding_radius` on `actor`, Halo: Combat Evolved's name. The Halo 2 names
    come from community reverse engineering. Vehicles, machines and scenery have no
    `ai_size`: vehicles and switches are always gone round.
  - *`default` means medium on an object and "none" on an actor's rule.* Halo does not
    say what its default means.
  - *A biped is big, for the bake, if its `ai_size` is `large` or `huge`.* Nothing is
    worked out from its radius, so a wide biped that does not say so still sizes the
    walkable area, as before. No level in the game has a big biped, so no navmesh is out
    of date.
  - *How a big one stays out of gaps is ours,* because Halo 2's way is not known. It
    will not cross an edge of the walkable area narrower than the room it still needs,
    less one square of the bake's grid. That is a guess at the gap's width from the
    edge's length. It errs towards trying: a gap crossed at a slant can still be tried.
    The other way to do it is to ask the library how far the nearest wall is at each
    edge, which is truer and slower. Say if big characters wedge in play.
  - *Corners are moved out* by the room still needed, and turned from that much further
    off. Without it a big character stopped dead at the end of every wall.
  - *Ignore and trample are one thing here.* What is ignored is walked into and shoved
    by the biped's `push_force`. Halo 2's trample may also hurt what is stepped on.
  - *How hard a smash knocks a crate* is ours: ahead and to one side at one and a half
    times the walker's speed, at least 4 m/s, and 2 m/s upwards. Should the actor or
    the crate set it?
  - *The leap sizes change nothing unless set.* With neither, a stuck walker jumps onto
    any crate it can, as before.
  - *Only actors have these rules.* A biped walked by a script with no actor goes round
    everything.
  - *Big flyers needed no change.* The sweep was already as wide as the flyer. Tests
    were added for one 5 m across. A biped's `radius` stops at 3 m: is 6 m across
    enough for the biggest flyer you have in mind?
  - *Not built:* bipeds being knocked aside.
  - *No state was added.* The state block and every level's checksum are unchanged.
- **Review of vaulting, room overhead and firing positions for big characters.** Asked
  for on 2026-12-24 as "everything not built" from the big characters. Made without
  asking:
  - *Vaulting follows Halo 2:* a `hint_vault_crouch` marker on the crate's model, and a
    `vault_crouch` flag on `actor`. The marker's name is from c20; that characters have
    such a flag is from community reverse engineering.
  - *A vault is an ordinary jump,* made with the jump button, with a `vault` clip laid
    over it. Halo's is a clip that carries the character across. This way it needs no
    new state and a player could do the same, but a crate too deep is landed on.
  - *Halo's crouch and stand heights in `globals` are not used.* The biped's
    `jump_height` decides what can be vaulted.
  - *The marker's direction is not used,* only where it is. The actor vaults when its
    line passes within half a meter of one.
  - *Model tags now reach the simulation,* for a crate's vault markers only. They are
    read when a level starts. Sound tags were the first to cross over, for their length.
  - *`vault` is a new clip action,* added after `aim_still` so that no other changes its
    number.
  - *Room overhead is checked along the way found, not kept in the walkable area.* Balls
    are swept between corners above the height the area was made for. A low place is
    shut to the search 2 m either side and the way found again, three times at most.
    Two things this gets wrong are in [navigation](navigation.md#big-characters). The
    other way is to store headroom in the navmesh when it is baked, which means baking
    every level again. Say if tall characters get stuck in play.
  - *A big actor finds the way to a firing position before choosing it,* for the best
    three at most. That is up to three path searches at once, each time such an actor
    picks a position. Nobody of the usual size pays for it.
  - *Not built:* nothing of this is left.
  - *No state was added.* The state block and every level's checksum are unchanged.
- **Review of mounting, hoisting and knocking people aside.** Asked for on 2026-12-24
  as the rest of what was not built. Made without asking:
  - *Mounting and hoisting follow Halo 2's markers:* `hint_mount_crouch`,
    `hint_hoist_crouch` and `hint_hoist_stand`, with a flag of the same name on `actor`
    for each. The marker names are from c20. That characters have such flags is from
    community reverse engineering.
  - *"Last resort" is read as "stuck":* not having moved 30 cm in half a second. That
    is the rule a stuck walker already jumped onto crates by, and it still does.
  - *A hoist throws the biped* just high enough to land on the crate, at 1.5 m/s
    forwards. Halo's is a clip that pulls it up. This is the first thing a walker does
    that a player could not. It adds no state: the biped is simply in the air.
  - *Two new fields in `globals`:* `hoist_crouch` and `hoist_stand`, each a range of
    heights, 0.9 to 1.5 m and 1.5 to 2.4 m. Halo 2 keeps such ranges in its globals; the
    numbers are ours. Mounting and vaulting go by `jump_height` and have none.
  - *Three new clip actions:* `mount`, `hoist_crouch` and `hoist_stand`, after `vault`.
  - *Knocking people aside is ours.* Halo 2 says smashing only of objects. Anyone on
    foot whose `ai_size` is within an actor's `obstacle_smashable_size` is thrown as a
    crate is, friend or enemy, the player included, and is not hurt. Should it hurt,
    as Halo 2's trample may? Should it spare friends?
  - *Builder draws the markers* with Halo 2's letters and colors while *Paths* is
    shown. There is no test for it: it is drawing only.
  - *Not built:* destroying and knocking over what is in the way, and the bunker and
    corner markers.
  - *The state block is unchanged.* `globals` gained two fields, which no level in the
    game acts on, so every level's checksum is unchanged.
- **Review of generating crate markers.** Asked for on 2026-12-24: a way to make the
  points for vaulting and getting onto objects, not place them by hand. Halo has none:
  its artists place object markers, and its designers draw the hints on a level. Made
  without asking:
  - *It works from the crate's box, not its model.* Width, height and depth decide
    which markers it gets, and they go across its top a meter apart. A crate with a
    model of an odd shape inside a box gets markers for the box.
  - *The numbers are ours:* 0.3 m is too low to need any, 0.6 m each way is room to
    stand, 1.2 m is the deepest crate that gets a vault marker. The heights for hoists
    are the globals' two ranges.
  - *It is run by hand,* from Builder's Scenario menu or Tool, for one level at a time.
    It could run whenever a crate's model is imported. Would that be better?
  - *It replaces hint markers placed in Lifeworker,* and leaves alone a model whose
    source file has any. So markers placed by hand are only safe in the source file.
    Should it leave hand-placed ones alone too?
  - *The models are saved at once,* not with the level, since a model belongs to every
    level that uses it.
  - *The game's own crate now has markers:* one each of vault, mount and hoist crouch,
    in the middle of its top. No actor in the game has a flag for them, so nothing
    behaves differently, and every level's checksum is unchanged.
  - *Not built:* markers for crates with no model. Lifeworker's button came later.
- **Review of generated jumps and cover at crates.** Asked for on 2026-12-24. Made
  without asking:
  - *Generating jumps is ours.* In Halo a designer draws each one. The rules are in
    [navigation](navigation.md#generating-the-jumps). The numbers are ours: a try every
    3 m along an edge, a landing up to 4 m out, and a jump only where walking is at
    least three times as far and more than 6 m.
  - *One new field on a jump:* `is_generated`, so that running it again replaces what
    it made and keeps what was placed by hand.
  - *A drop is allowed down to where falls start to hurt,* or 5 m with no fall damage.
    Halo 2 keeps a deepest drop for each class of jump in its globals.
  - *No level in the game has had jumps generated.* It would change where everyone
    goes, and with it every checksum. Say the word and I will run it on them.
  - *Cover at crates follows Halo 2's markers:* `hint_bunker`, `hint_corner_left` and
    `hint_corner_right`. What an actor does with them is ours, because nothing
    published says: the nearest hidden place wins, crate or firing position; it
    crouches at a bunker and stands at a corner; it comes out as it does from any cover.
  - *A cover marker's +Z points out of the crate.* The actor stands that way from it.
    Halo's convention is not known.
  - *Nothing about crate cover is kept in the state block.* Whether an actor is at a
    bunker is worked out each tick from where it stands. So no state was added.
  - *The generator's numbers for cover are ours:* a bunker on a box 0.8 to 1.6 m tall,
    corners on one taller.
  - *Walking up to a long crate changed.* A crate is walked round as a circle, which
    kept everyone 1.5 m from the side of a 3 m crate. Someone whose way ends beside a
    crate, outside the crate itself, now walks up to it. A crate as wide as it is deep
    is unaffected.
  - *The game's own crate has four bunker markers now, and troopers use them.* It is
    1 m tall and a crouched trooper's eyes are at 1.15 m, so alone on level ground it
    hides nobody from far off. But in the demo and the room, troopers in trouble do
    find places behind crates where their enemy cannot see them, and hide there. So
    those two levels play out differently, and their checksums changed. The yard's did
    not, and nor did the recorded replay that the tests check. Taking the four
    `hint_bunker` markers off `objects/crate/crate.model` puts both levels back.
  - *Not built:* knocking a crate over to make cover, and destroying cover.
- **Review of fighting from cover, knocking over and destroying.** Asked for on
  2026-12-24. Made without asking:
  - *`cover_peek` is Halo 3's name for a behaviour its notes describe in one line:*
    cover stances that let an actor peek round cover to fire. Everything about how is
    ours: it stays at the crate for its `combat_position_time`, and is up or out for a
    burst and down or back for the gap between bursts.
  - *No clips were needed after all.* I had said leaning and popping up needed clips.
    Standing up, crouching and stepping sideways are things a biped already does.
  - *No state was added for it.* While an actor fights from a crate, its timer for
    hiding holds the tick it came out, which the ups and downs are counted from.
  - *A ducked actor stays in the fight* until it has been up and down once, and a
    second more, without seeing its enemy. Before, losing sight for a moment sent it
    looking.
  - *Knocking over is Halo 2's word and our rule.* `knock_obstacle` on `actor`. The
    shove is the actor's mass times 3 m/s, at the top of the crate. In the test a 90 kg
    trooper sends a 40 kg crate ten meters. Too hard?
  - *Crates can now be destroyed,* which destroying an obstacle needs. Two new fields
    on `crate`: `health`, with 0 for cannot be destroyed, and `destroyed_effect`. Halo
    2's crates have health. Damage to a crate has no modifiers and no material.
  - *One new piece of state:* how much damage each crate has taken, 8 KB. The state
    block is 1,205 KB and its version is 46. Every level's checksum changed, and the
    recorded replay was recorded again.
  - *A destroyed crate goes at the end of the tick,* not in the middle of whatever hit
    it, and leaves nothing but its effect. No pieces, and nothing is thrown.
  - *`destroy_obstacle` strikes with a melee,* not a weapon. Halo's actors may shoot.
    A melee from standing still does its `damage_lower_bound`, so an actor whose melee
    has none of that never breaks through, and gives up.
  - *The order of last resorts is ours:* mount or hoist, jump on, knock over, destroy.
  - *Not built:* nothing of this is left.
- **Review of the rest of the crate behaviours.** Asked for on 2026-12-24: pieces from
  a destroyed crate, shooting an obstacle, destroying cover, and knocking a crate over
  to make cover. Made without asking:
  - *Pieces are crates.* Two new fields on `crate`: `debris`, another crate, and
    `debris_count`, 8 at most. There is no garbage type as Halo has, since the list of
    object types is closed (Law 4). They are thrown by rule, the same way every time.
  - *An actor that destroys an obstacle now shoots it if it can,* and melees it only
    if its rank may not fire or it has no weapon. It stands still to shoot. A rocket
    fired at a crate at arm's length will hurt whoever fired it: that is for whoever
    gives a rocket to an actor with this flag to mind.
  - *Once a crate has taken damage, any actor with the flag that finds it right in
    front of it keeps shooting,* stuck or not. That stands in for remembering that it
    had started, with no state.
  - *`destroy_cover` is Halo 3's name.* How is ours: while it watches where it lost its
    enemy, for up to 12 seconds, at a crate within 3 m of where it last saw them.
  - *Making cover is a new flag,* `knock_to_make_cover`, from one line in Halo 2's
    design. Our reading is a table turned on its side: a slab that lies flat is stood
    on its long edge.
  - *The slab is set on its edge, not shoved.* I tried to think of a shove that would
    land it there and could not make one that is reliable. This is the one place where
    an actor moves something by decree. Say if that is not acceptable.
  - *The generator marks the top and underside of a flat crate* with `hint_bunker`,
    which only count once it stands on its edge. A crate 0.2 m thick that used to get
    no markers now gets these.
  - *No state was added.* The block is still 1,205 KB at version 46.
  - *Not built:* mounting cover.
- **Review of the small leftovers.** Asked for on 2026-12-24. Made without asking:
  - *`player_melee_response` on `weapon`* is Halo's name. Halo's is a damage effect.
    Ours is a damage response, since that is where a shake of the view is kept here.
  - *A reload more than half done finishes when a melee starts.* This was decided. A
    reload exactly half done is lost.
  - *A fall is blamed on whoever hurt the biped in the five seconds before.* That an
    attacker gets the kill is Halo's and was decided. Five seconds is ours.
  - *`unit_falling_damage_disable`* is Halo 3's verb, and sets a flag on the biped.
  - *`burst_error` scales how far to one side a burst starts.* Halo names the row and
    says nothing of what it does, so this is a reading. The other three rows that were
    left, overcharge chance, special fire delay and guidance, still have nothing here
    to act on and were not added.
  - *Ranks follow Halo: Combat Evolved:* `major_variant` on `actor_variant`,
    `major_upgrade` on a squad, and twelve rows in `globals`. Luck decides when an
    actor is placed, and only when the chance is between none and all. In Builder, an
    actor placed as the next rank is made again from its own rank when its placement
    is edited.
  - *The `hurt_enemy` lines* are Halo's, less `hurt_enemy_re` and `hurt_enemy_cm`,
    whose meanings are not known. The ten kinds are the ten the `killed_enemy` lines
    already had, so Halo's `needler` and `plasma` are one line here, `energy`.
  - *A `leap` clip* is laid over an actor's leap, if its character has one.
  - *`knock_onto_target`* is a new flag from one line of Halo 2's design. Everything
    about when and how hard is ours: a loose crate within 1.2 m, on the line to an
    enemy within 8 m, shoved at twice the speed of an ordinary knock, every two seconds
    at most.
  - *Four HUD verbs from Halo: Combat Evolved,* and the team versions of the navpoint
    verbs. A marker for a side other than the player's does nothing, since there is
    one player. `hud_clear_messages` clears the objective, the only thing here that is
    shown for a while. A new kind of script value, a corner of the screen, was added
    for `hud_set_timer_position`.
  - *The docs were wrong about the HUD.* They said blinking and the motion sensor verbs
    were left out. Both were already built.
  - *A crate with no model is given the markers for its shape when a level starts.*
    This is the one place where markers are not data: there is nowhere to keep them.
    It means such a crate can be hidden behind, vaulted and climbed with no setting
    up. The recorded replay uses such crates, so what happens in it may have changed.
  - *The state block grew.* A biped keeps who last hurt it and when, and the display
    keeps where the timer is and whether the help text is flashing. Its version is 47.
    Every level's checksum changed and the recorded replay was recorded again.
  - *Not done, on purpose:*
    - *Jumps onto crates and across a level's moving parts.* A jump is a fixed link in
      the walkable area, and those move. Mount and hoist markers already get actors
      onto crates.
    - *Mounting cover.* An actor looking for an enemy behind a marked crate already
      climbs onto it when it is stuck against it. Choosing to do that, and not go
      round, needs a way to send someone to a place that is not on the walkable area.
    - *Halo's tests for accept, back and zoom.* There are no such buttons.

- **Review of controller support, aim assist and rumble.** Made without the developer,
  on 2026-12-24. Nothing here has been tried with a controller in the hand.
  - *The layout to start with is close to Halo: Combat Evolved's.*
    See [sandbox](sandbox.md#controllers). The flashlight is on the right shoulder
    button, since Halo's white button has no match. The d-pad, the left shoulder, Start
    and Back do nothing until they are bound. Only the first controller is read.
  - *The player's own controls are in a file, not a tag and not the state block:*
    `%LOCALAPPDATA%\Ring Engine\controls.json`, beside Builder's window layout, shared
    by Game and Builder. It holds sensitivity, inverted look, swapped sticks, and what
    each button, key and mouse button does. See
    [sandbox](sandbox.md#your-own-controls). There is no menu for it.
  - *It is changed by editing the file or from the console.* `bind`, `unbind` and
    `print_binds` are Halo's console commands and `player0_look_invert_pitch` is its
    script function. `look_sensitivity` is Ring's own: Halo has no such command. These
    reach the settings the way the sound verbs reach the sound. A mission script could
    call them too, and would change the player's own file.
  - *Halo's `player0_look_pitch_is_inverted` and `player0_joystick_set_is_normal` are
    not built.* They would have a script read something outside the state block.
  - *Sensitivity is 1 to 10 starting at 3, as Halo's.* What each step does is ours: 3
    is the speeds in the globals, 1 is half and 10 is 2.75 times. The same steps scale
    the mouse.
  - *The stick's sensitivity is part of each tick's input,* two bytes, because the
    simulation turns the view by the stick. Everything else in the settings only
    changes what input is made.
  - *One setting inverts both mouse and stick from the console,* as Halo's one
    function does. The file can set them apart.
  - *Not built:* Halo 2's named button layouts, a trigger threshold, and remapping
    Builder's own keys (Tab, F5, F9). The stick layouts and a dead zone came later: see
    the second lot of small leftovers.
  - *Whichever of mouse and controller was touched last is in use.* There is no setting.
  - *Aim assist follows a community specification of Halo: Combat Evolved* that we
    have not checked against the game. The field names are Halo's. Every number is
    Ring's own, and a guess: the rifle bends shots within 3 degrees and 60 m, the
    pistol 2 and 90, the coil 3.5 and 45. Each holds the view at about twice its angle.
  - *Full strength ends at half of each angle and range,* the weapon field
    `aim_assist_full_strength`. Halo's own figure is disputed. Play should settle it.
  - *The target's aim point is on the upper part of the body's middle line,* not from
    pelvis to head as in Halo. A biped's shape is known here and its bones may not be.
  - *The view follows a target only while the player moves or turns.* Standing still
    with the sticks let go, it stays put. This is how we read Halo. It may be wrong.
  - *The fastest a target is followed across the view is our own figure:* 160 degrees
    a second to the side and 80 up or down.
  - *No help while riding in a vehicle.* Vehicle guns have no aim assist fields set.
  - *The look speeds are in `globals` under Halo's names,* with our numbers: 140 and 70
    degrees a second, 2.5 times that after a second at full tilt.
  - *With a controller the view turns 60 times a second,* in step with the simulation,
    since the simulation owns where it points. On a faster display that may look less
    smooth than a mouse does. Smoothing it in the view would be presentation only.
  - *Rumble uses Halo: Combat Evolved's four fields, on the damage response* and not
    the damage effect, since that is where Ring keeps what the player is shown. Halo's
    fade function is left out: each motor fades in a straight line.
  - *Firing has its own response,* `player_firing_response` on the weapon, which is
    Halo's firing damage. Its flash and shake are shown as well as its rumble, and it
    does not wipe the flash of being hit. The three shipped weapons each have one with
    rumble only.
  - *Halo's `player_effect` script functions came later:* see the second lot of small
    leftovers.
  - *A recording made with a controller is stored as mouse input.* It keeps where the
    view ended each tick, not the stick. The format's version did not change: old
    recordings read as before.
  - *The state block grew a little.* The player keeps where the controls have the view,
    the device, and the aim target with its two strengths. The display keeps the last
    shot's response. Its version is 48. Every level's checksum changed and the recorded
    replay was recorded again. Choosing an aim target costs one ray a tick.

- **Review of moving tags in Lifeworker.** Made without the developer, on 2026-12-25.
  The dragging itself has not been seen on screen. Neither part is Halo's.
  - *A tag's path can now change while an editor is open.* Everything that refers to
    a tag holds its slot, so the slot keeps its place in memory and only its path
    changes. That is why open tags stay open and undo still works. Only
    `Engine.Core.Tags.Editing` does it (Law 1). Nothing in the simulation can.
  - *Dragging asks before it moves.* A move writes to every tag that refers to what
    moved, so a slip of the mouse could change many files.
  - *Tags with unsaved changes are saved first,* after the question lists them. The
    design allowed that or refusing.
  - *A move made outside is known by type, size and time of writing,* not by reading
    the files. A file moved and changed in one step is taken for one deleted and one
    added. Two files alike in all three are told apart by name, and if that fails
    neither is followed.
  - *Following a move made outside writes files without asking:* the tags that refer
    to what moved. A tag that another program is writing at that moment is left alone,
    and so is one with unsaved changes here. Changing branches in git with Lifeworker
    open may leave it saving tags. They are saved as the branch has them, unless the
    branch itself has references that point nowhere.
  - *A deleted tag that is open and unchanged is closed.* The other choice was to keep
    it open as unsaved.
  - *Moving a sound, looping sound or animation graph also changes the script source
    under `/data`,* since the level would not load otherwise and the next import would
    undo it. It is the only place Lifeworker writes a source file of that kind.
  - *Only Lifeworker follows moves.* Builder still only reads changed tags again. A
    level that is running holds tags by path in places, so it was left alone.
  - *Not built:* renaming from inside Lifeworker, deleting from inside it, and moving
    several picked tags at once. Renaming a file outside is followed.

- **Review of materials and surface kinds.** Made without the developer, on
  2026-12-25. Nobody has heard or seen any of it.
  - *One list of materials, as in Halo: Combat Evolved.* Fourteen were added for what
    the world is made of. The names are plain words, and Halo's list has much the same.
    Left out are the ones Halo has for each kind of its own characters.
  - *Anything that does not say is stone.* Halo's first material, and so its default,
    is dirt. A machine starts as thick metal.
  - *A new tag type, `material_effects`,* which is Halo's. A biped's `footsteps` now
    names one, as in Halo, where it named a single effect. A biped tag written before
    this names an effect there, which no longer loads: the shipped bipeds and the
    developer's two local ones were changed.
  - *Four ways of meeting a surface:* walk, run, jump and jump land. Halo has thirteen.
    The rest need things that are not here: sliding, a vehicle's tires and engine, and
    objects that bounce.
  - *The table lists only what differs, with a default,* where Halo's has a place for
    every material in every row. A run falls back to a walk. Both are ours.
  - *An entry names an effect and no sound.* Halo's has both. An effect here already
    brings a sound, and the simulation has no other way to play one at a place.
  - *A walk becomes a run at six tenths of the biped's run speed.* Halo's rule is not
    known to us.
  - *Landing makes its effect only when coming down faster than 2 m a second,* so that
    stepping off a kerb is not a landing.
  - *What is underfoot is found by a line straight down from the biped's middle,* each
    time a foot lands, not from the foot. A biped half on a plate may get either.
  - *A projectile's `material_responses` have Halo's effect and detonation effect.*
    Halo's also say whether it bounces, sticks or goes through, by material and by
    angle. Here those stay on the projectile as a whole.
  - *A melee's effect by material is in `globals`,* as Halo's sound is.
  - *Scenery, crates and machines are one material each,* on their tags, because they
    collide as one simple shape. Halo marks each surface of a collision model. A
    weapon lying on the ground is stone, having no field for it.
  - *A level's surface takes its material from the level model's material,* which is
    where Halo's shaders have it. Importing guesses it from a word in the material's
    name, once, when the material is new: a naming convention filling a slot (Law 9).
    The list of words is ours and is in the importer.
  - *A biped's shield is its material while it is up.* So shots flare on a shield and
    then mark the body, if a projectile has entries for both.
  - *The shipped content is two stand-in sounds:* a step and a shot on metal. Wood,
    glass and the rest still get the default effects. The crate is marked as wood for
    when something does.
  - *Not built:* vehicles' material effects, a dropped weapon's, a broken surface's
    effect by material, and surfaces that change friction or hurt.
  - *Every level's checksum may have changed,* since a level now also lists the
    effects its footsteps name, and troopers make different effects on metal.

- **Review of homing shots.** Made without the developer, on 2026-12-25. Nobody has
  seen one fly.
  - *One field, Halo: Combat Evolved's `guided_angular_velocity`,* on the projectile.
    Halo 2's lower and upper rates and Halo 3's rate at rest are left out.
  - *A player's shot follows whoever their aim was on when it was fired,* as a
    community specification of Halo says, unchecked against the game. That is the aim
    target while it is inside the weapon's autoaim angle and range at any strength,
    not only when the crosshair is red. A weapon with no autoaim angle gives its
    shots nobody to follow.
  - *It is the same for a mouse and a controller,* as was decided with aim assist.
  - *An actor's shot follows the enemy it is attacking, only while it can see them and
    is firing within 30 degrees of them.* Halo's rule for this is not described in
    what we have read, so it is ours. It keeps a shot from finding someone the actor
    has lost, and from leaving a crate it was fired at. A crate in line with the enemy
    may still lose the shot to them.
  - *It never turns further than it needs to.* The same specification says Halo always
    turns the whole amount and so wobbles past its target. That is left out, as the
    two quirks of Halo's damage were.
  - *It aims at the middle of its target.* Halo adds a wander that shrinks as it
    closes, which is left out.
  - *A dead target is still followed, and one that is gone is forgotten,* as in Halo.
    A body lasts a long time here, so a shot may curve into one.
  - *The difficulty row `guidance_vs_player` is Halo's.* It scales any homing shot
    that is after a player, whoever fired it. Our values are 0.4, 0.6, 0.8 and 1.
  - *Halo's weapon flag `tracks_fired_projectile` is not built.* What it does is not
    described in what we have read.
  - *The seeker is new content to try this on:* a copy of the coil gun whose bolt is
    slow, at 28 m a second, and turns 110 degrees a second. It lies beside the coil
    gun in the yard. One of the yard's three raiders is given one, through its starting
    location's `initial_weapon`, so there is no new kind of character.
  - *Actors aim a homing shot as they would any other,* leading and all, and nobody
    runs from one. We know of nothing in Halo that says they should.
  - *The state block grew a little:* a projectile keeps who it follows. Its version is
    49, every level's checksum changed, and the recorded replay was recorded again.
  - *A test that fills tags with extreme values now accepts being told a level is too
    big for pathfinding.* The new field moved its dice, and scenery a kilometer wide
    is a refusal, not a crash.

- **Review of the small leftovers, second lot.** Made without the developer, on
  2026-12-25. None of it has been seen on screen or felt on a controller.
  - *Diving.* An actor that decides to run from a grenade, or to hide, throws itself
    the first couple of meters: 1.3 times its running speed and 2.2 m a second upwards,
    which are ours. It plays `dive-front`, `dive-left` or `dive-right`, Halo's names, by
    which way it goes against the way it faces. No shipped character has those clips,
    so for now it is a hop. It dives only where it would land on ground it could walk
    to, with nothing in the way, so nobody dives off a ledge. Halo's `dive_off_ledges`
    flag is not built. One long battle in the tests now ends with one fewer dead.
  - *Trampling.* `trample_damage` on the actor tag, done to anyone on foot it knocks
    aside, friend or enemy alike. An earlier review asked whether friends should be
    spared: they are not, and the usual rules for hurting a friend apply.
  - *A flyer goes round what stands alone,* with one turn, when no flight hint serves.
    It looks at eight sides and three distances out from where its line is blocked.
    This is ours. It makes a flyer's check of whether it can get somewhere dearer when
    the way is blocked: up to 48 more swept lines each time. A firing position whose
    group names its flight hint is still only reached by that hint.
  - *The dead zone is the player's setting now,* 0.15 to start, and the simulation no
    longer has one of its own. The controller is read raw, without the dead zone that
    MonoGame applies by itself.
  - *Stick layouts are Halo: Combat Evolved's four.* A file that says only
    `swap_sticks` still works. Whether southpaw also swaps the triggers in Halo is not
    known to us, and here it does not. Halo 2's named button layouts are not built:
    `bind` does all they do.
  - *The scripted shake is all five of Halo's functions,* since one alone is no use.
    What each number means is our reading: meters, degrees, and a strength from 0 to
    1 that rises in a straight line and falls in one. Halo's deprecated
    `player_effect_set_max_rumble` is left out. The state block is version 50.
  - *Lifeworker's Generate markers button* uses the heights in
    `globals/globals.globals` if that tag can be read, since it has no level to ask.
  - *Not built, because they are not small:* jumps onto crates and across a level's
    moving parts, and choosing to climb onto cover. Both need somewhere to walk to that
    is not on the baked walkable area. The two difficulty rows left, overcharge and
    special fire, need charged shots or a second way to fire first.

- **Review of giants.** Made without the developer, on 2026-12-25. Nobody has seen
  the walker walk.
  - *A giant is a platform, as decided:* a `device_machine` whose clip walks it along a
    path. No new kind of object, and no pilot.
  - *The path turns it.* Each point of an animation graph's `device_path` now keeps how
    far the first bone has turned as well as how far it has gone. The importer reads
    both from the clip. Halo 2's Scarab is said to have been moved by positions and
    not by a clip: a clip is what our platforms already went by.
  - *A machine keeps how it was turned when it was placed,* so that it can be turned
    from that. The state block is version 51.
  - *A new machine flag, `deck`,* for a platform that is fought from. Halo 2 does it
    with walkable sectors that move with a machine. Here those aboard walk straight
    between the positions on it, with no navmesh, as on a dropship's floor.
  - *A deck is not a lift.* Pathfinding makes no link for it, and nobody rides it to
    get somewhere.
  - *Nothing walks between a deck and the ground.* The crew is placed aboard. This is
    the walking level of Phase 11.
  - *At first one box was solid:* the hull. Legs came next: see the review below.
  - *`device_animate_position` is Halo 2's and Halo 3's.* What its time means is our
    reading: the time for this move, from wherever the machine is. Its last value is
    taken and not used, since what Halo does with it is not known to us. Halo's
    two overlay functions are not built. `device_set_position_track` came next.
  - *A script-set pace on a machine that shares a device group moves that machine
    alone* and leaves the group as it was.
  - *Riders are carried round a turn by the platform's own movement,* as on any early
    mover. Their view does not turn with it.
  - *Pathfinding takes no notice of a giant.* Ground actors do not keep out from
    under it. Once its legs were solid they began to steer round those: see below.
  - *The walker and its level are new content:* made by `scripts/make-walker.cs`, with
    a crew of two aboard and six enemies on the ground. The level has a determinism
    check in CI, which is a new line in the workflow file.
  - *The lift's animation graph was saved again,* with no turn at any point.

- **Review of more for giants.** Made without the developer, on 2026-12-25, after
  their first look at the walker.
  - *The friends who ran at the deck's edge were standing still.* A biped's speed
    included the speed of what it stood on, and the walker carries its crew at 0.8 m a
    second, which is faster than the speed at which someone counts as moving. So they
    played their run clip on the spot, facing outward at the enemy. We could not see
    the screen: this is what the numbers showed, and the developer should say whether
    it was what they saw.
  - *A biped now keeps how fast it goes over what it stands on,* apart from how fast
    it goes through the level. Its clip, its footsteps, the noise of running and the
    bob of a player's arms go by that. What characters aim ahead by, and the pull of
    aim assist, still go by speed through the level, which is right for them.
  - *A body on something that carries people is never put to rest,* so that it goes on
    being carried. Before, a body that had come to rest on a deck would have been left
    in the air when the deck moved on.
  - *Legs are more boxes on the machine's tag,* `collision_boxes`, fixed to it. A
    vehicle's boxes are the same idea. They do not follow the model's bones, so the
    walker's legs were changed to lift straight up and down and not to swing.
  - *A leg cannot be shot off.* Machines have no health. Halo 3's Scarab kneels when
    its legs are hurt, which belongs to the vehicle version that was left for later.
  - *A leg shoves whoever it meets and catches whoever it pins,* by the platform's own
    rule. It does not step on anyone in the open.
  - *People on foot steer round each leg* as round a vehicle. They take no notice of
    the hull overhead.
  - *Tracks are Halo 2's and Halo 3's `device_set_position_track`.* Every other clip
    on a machine's animation graph that moves its first bone becomes one at import.
    Choosing a track takes where the machine stands as its new start, which is ours:
    it lets walks be chained in any order. Halo's time to ease onto a track is taken
    and not used.
  - *A machine that takes its position from a device group should not be given
    tracks,* since the group goes on saying where it should be.
  - *The walker has a second clip, `walk on`,* and its level walks it ten meters
    further after a rest.
  - *The state block is version 53:* a biped's speed over what it stands on, and a
    machine's track. Every level's checksum changed and the recorded replay was
    recorded again.
  - *Not looked at:* the motion tracker still shows everyone aboard a moving machine
    as moving, since it goes by speed through the level.

- **Review of baked light.** Made on 2026-12-25. The developer chose lightmaps over
  light at each corner, with Tool making its own lightmap coordinates. Everything else
  here was chosen without them.
  - *A new tag type, `sky`,* with the fields of Halo's sky tag that light a level: its
    lights, each with color, power, direction and diameter, and an indoor and an outdoor
    ambient light. Halo's flags for which clusters a light reaches, its test distance,
    its fog, its model and its lens flares are left out.
  - *A scenario names one sky.* Halo's lists several and picks by cluster.
  - *Indoor and outdoor ambient light mean something a little different here.* Halo
    gives one to clusters that see the sky and the other to those that do not. With no
    clusters, each spot gets the outdoor light by how much of the sky it can see, and
    the indoor light on top, everywhere.
  - *A new tag type, `lightmap`,* holds the image and where each corner of the level is
    on it. In Halo the image is a bitmap and the rest is in the structure. Ours is one
    tag because a tag here can hold only one block of data, and the structure's is its
    collision.
  - *The bake traces lines and is not radiosity.* From each pixel it looks toward each
    light, over the sky, and at the surfaces round it. Halo's is progressive radiosity
    with a threshold to stop at. The result is the same kind of thing: sun, soft
    shadows, sky light and light bounced between surfaces.
  - *Two qualities, as Halo's Tool has:* draft is 8 pixels a meter with one bounce, and
    final is 16 with two and softer shadows. The numbers are ours, in code. Halo sets
    the detail by material; ours is the same everywhere.
  - *One image, 2,048 pixels square at most.* A level too big for that is baked
    coarser. Halo uses several pages.
  - *Each flat face gets its own patch of the image.* So a curved surface, or ground
    that rolls, gets a patch for every triangle, which is wasteful. Fine for levels
    built of brushes.
  - *Scenery casts shadows and is not lit by the bake.* Scenery with no model casts as
    a box of its size. Crates, machines and vehicles cast none.
  - *A material gained one field, `emitted_light_power`,* which is Halo's shader field
    for the same thing. The light's color is the material's emission color. Halo has a
    separate color for it, and a tint for light passing through glass: ours lets
    through whatever the glass's opacity leaves, untinted.
  - *The image is stored for the screen and holds half the light,* so a surface can be
    drawn up to twice as bright as its colors. MonoGame's own effect for two images
    does the multiplying, so no shader had to be compiled.
  - *What moves is lit by the sky's first light and the baked light under it.* Halo
    stores which way each spot's light came from. Ours does not, so an object under a
    lamp is lit as if from the sun's side.
  - *A level with no sky and no baked light looks exactly as before.* Only the room has
    either, so only the room looks different.
  - *Nothing in the simulation changed.* The sky and the lightmap are marked as art, so
    they are left out of a level's fingerprint. The state block is still version 53.
    Baking adds a reference to the room's structure, and every scenario gained a `sky`
    field, so levels' fingerprints changed once.
  - *Importing a level again bakes its light again, at draft quality,* if it had any.
    This is ours: Halo leaves it to the person to run `lightmaps` again.
  - *Builder's menu items bake from the level as it is and write to disk at once,* and
    Builder stops while they work.
  - *The verb is `generate-lighting`,* to match `generate-pathfinding`. Halo's is
    `lightmaps`.
  - *We could look at this one.* A small program outside the repository draws a frame
    of a level to a picture file. The room was checked that way: its shadows fall the
    right way and people standing in them go dark. It has not been seen moving.
  - *Phase 10's exit has a test now:* a drive round the yard, played again from its
    recorded inputs, gives the same checksum at every hundredth tick.
  - *Still owed by Phase 10:* sound environments, and portals, which nothing needs yet.
    On 2026-12-25 the developer chose to wait for portals and give each cluster its
    sound environment, as Halo does, over boxes drawn in Builder. So sound
    environments, and the ambience that goes with them, wait for Ptah to mark portals.

- **Review of more for baked light.** Made on 2026-12-25, after the developer chose to
  wait for portals before sound environments. Nobody asked for these by name: they are
  the list under "More for light" in `docs/levels.md`, less shadows cast by things that
  move. Each was chosen without the developer.
  - *The bake stores which way light came from,* as Halo's does, and what moves is lit
    from that side. Halo stores it at each corner of the level. Ours stores it at each
    pixel, in a second image the size of the first, because a floor here is two
    triangles with corners many meters apart. That doubles the data: the room's is
    213 KB on disk, from 83 KB.
  - *How the direction is used is ours.* Of the light on the ground, the share that
    came from one side is turned into a light from that side, and the rest lights
    evenly. Light that only grazes the ground is taken to be at most about three
    times as strong as what lands there.
  - *A material gained `lightmap_detail`,* Halo's shader field: high, medium, low, and
    lowest where Halo says turd. The scales are ours: all, a half, a quarter and an
    eighth of the bake's pixels a meter. Every model tag gained the field.
  - *Triangles that are nearly in a plane share a patch.* One may lean 20° from the one
    it touches and 35° from the first of its patch, and must not land on another when
    the patch is laid flat. The angles are ours. Flat faces are grouped exactly as
    before, so the room still has 63.
  - *Up to four images.* A final bake's are 2,048 pixels square, so 16 million pixels
    at most, and a bake that size needs a couple of gigabytes of memory while it
    runs. Halo uses many small pages. Four is ours, in `LightmapTag.MaxPages`.
  - *The `lightmap` tag is version 2.* It gained `pages`, and each corner says which
    image it is on. A lightmap from before fails its check and is not used until the
    light is generated again. The room's was.
  - *Shadows cast by things that move are not built.* Halo projects them along the
    stored direction. Doing that well needs drawing each shadow to an image first,
    which is a piece of work of its own.
  - *Nothing in the simulation changed.* Models and lightmaps are art, so no level's
    fingerprint changed, and the state block is still version 53.

- **Review of shadows cast by things that move.** Made on 2026-12-25, at the developer's
  word. How it was done was chosen without them.
  - *Halo's way, as far as it is published:* the object's own model, seen from the
    light, along the direction the lightmap stored under it. Ours does that.
  - *No depths are compared.* MonoGame's own effects cannot, and a shader of our own
    needs a compiler that is not a sanctioned dependency. So each outline is laid on
    every surface in a box that starts just before the caster's middle and runs away
    from the light. It can show on a wall between the caster and the light, and on
    the far side of a thin floor. With a shader compiler this would be done properly.
  - *How dark, how far and how many are ours:* as dark as the share of light from one
    side, never more than four fifths of it. Full to two radii past the middle and
    gone by five. The nearest 32, each in a square 256 pixels wide, fading from 40 m
    to 60 m from the eye. Light is never taken to come from lower than 17°.
  - *Halo has a flag, "does not cast shadow", on every object.* Not added: it would be
    a new field on five tag types, which is the developer's to decide. Everything
    casts but projectiles, effects and weapons in hand.
  - *Scenery casts a moving-thing shadow only in a level with no baked light,* and not
    if it is wider than 24 m. Halo's remaster has a flag that does the like. The
    `no_shadow` flag on scenery, which did nothing before, now stops both kinds.
  - *The player casts a shadow in first person,* though their body is not drawn.
  - *Nothing that moves takes a shadow.* Someone on a lift, or on the deck of a giant,
    has none under them. Since built: see the review of shadows on things that move.
  - *Game and Builder call `Prepare` before they clear the screen.* The outlines are
    drawn to an image first, and going back to the screen wipes it.
  - *Nothing in the simulation changed,* and no tag gained a field.

- **Review of the trooper's new clips and who carries the seeker.** Made on 2026-12-25,
  when the developer asked for the content left on the list. The choices were made
  without them.
  - *The trooper gained nine clips,* not only the three dives that were listed: the
    engine also played nothing for a vault, a mount, either hoist, a shove or a leap,
    since the trooper had no clip for any. All are stand-ins made by recipe.
  - *It still has no clip for a melee or for landing.* Those were left alone because a
    melee's timing comes from its clip, so adding one changes how fights go.
  - *Two enemies in the test room and two in the walker level carry the seeker,* by
    their starting locations' `initial_weapon`, as one of the yard's raiders does. The
    demo level was left as it is.
  - *The room's and the walker level's checksums changed,* since different weapons are
    carried from the first tick and clips now play where none did. The demo's and the
    yard's did not. No code changed, and the state block is still version 53.

- **Review of shadows on things that move.** Made on 2026-12-25, at the developer's
  word. How it was done was chosen without them.
  - *Halo's first game lays object shadows on the level only:* its published limit
    counts the level's surfaces under each shadow. Later Halo games shade everything
    with shadow maps. Ours now shades machines, vehicles and crates too, but by its
    own means, since it still cannot compare depths.
  - *How:* each model's surfaces are kept as the model was made, sorted by the bone
    that carries them. Each frame the shadow's box is taken back to where a bone's
    surfaces were made, the ones inside it are found, and they are put where the
    bone now is and cut as the level's are. So a deck that walks and turns, a hatch
    that opens and a wheel all take shadows where they are drawn.
  - *A triangle shared between bones goes with the bone that has most of it.* That
    suits machines and vehicles, which are made of stiff parts. It is why characters
    take no shadows: they bend.
  - *Nothing takes its own shadow.* A walker's legs do not shade its deck, and a
    ship's wing does not shade its hull. Without comparing depths, a thing's own
    outline would darken every face of it that is turned to the light.
  - *A rider's shadow shows twice:* on the deck, and on the ground under the deck,
    inside the deck's own shadow. The same fault as a shadow showing on a wall in
    front of its caster, and mended the same way, by a shader that compares depths.
    Not hidden by a rule of our own, because any such rule cuts off a shadow that
    should run past the deck's edge.
  - *Parts of a model marked see-through take none,* as the level's glass takes none.
  - *The 24 moving things nearest a shadow take one in a frame.* Ours.
  - *Seen only as still frames:* riders on the walker's deck at rest and while it
    walks, and a gunner on a buggy that is driving. Not seen on a lift or a door,
    in a ship's cabin, in first person, or in Builder's window.
  - *Nothing in the simulation changed,* and no tag gained a field.

- **Review of charged shots and the second trigger.** Made on 2026-12-25, at the
  developer's word. The tag fields, the state and every rule below were chosen
  without them.
  - *Halo keeps a weapon's triggers in one list of two. Ours does not.* The weapon
    tag's own fields were already its first trigger, so the second is a block of one,
    `secondary_trigger`, with only what a second trigger needs. Moving the first
    trigger into a list would have touched every weapon tag and everything that
    reads one. This is a schema choice and the developer's to overturn.
  - *New fields, all with Halo's names:* on the weapon, `charging_time`,
    `charged_time`, `overcharged_action`, `charging_effect`,
    `secondary_trigger_mode` and `secondary_trigger_overrides_grenades`. On the
    second trigger, its shot, rate, error, `rounds_per_shot`, heat and battery use,
    the same four charging fields, a firing effect and noise. On the actor variant,
    `special_fire_mode`, `special_fire_situation`, `special_fire_chance`,
    `special_fire_delay`, `special_damage_modifier` and `special_projectile_error`.
  - *What a charge fires follows the knowledge base's account of Halo's plasma
    pistol,* which is others' published reverse engineering and marked unreviewed
    there: only the first trigger is on the fire button, letting go early fires its
    own bolt as it is let go, and a full charge fires the second trigger's bolt.
  - *Ours, where Halo is silent:* a charging trigger with no second behind it fires
    nothing if it is let go early. A second trigger that charges does the same. One
    that has discharged by itself must be let go before it charges again, unless it
    is automatic. Only what was held a tick ago counts, so a reload, a melee, a swap
    or a dive loses the charge. A vehicle's weapon set to explode lets fly instead.
  - *A shot from the second trigger makes the first wait its usual time.* Ours. The
    view and the motion tracker tell that a weapon has just fired from that wait.
  - *The grenade button is the second trigger's button,* by Halo's weapon flag. A
    player has no other. Actors have a button of their own for it that no key sets.
  - *Left out of Halo's:* the two secondary modes that load ammunition, the trigger
    flags, `spew_time` and `charged_illumination`, a charged weapon not cooling, and
    the difficulty table's overcharge chance and special fire delay.
  - *"Strafing" is read as "while it is on the move".* Halo's page names the
    situation and says no more.
  - *The charge bar and the word "Charged" are ours.* Halo's HUD has a charge
    crosshair.
  - *Content, all stand-ins:* the coil pistol and its charged bolt, the grenadier
    and its launcher round, a charging effect that reuses the ready sound, and the
    skirmisher. Both weapons lie by the start of the yard and the test room, and one
    of the room's second wave is a skirmisher. Every number is a first guess.
  - *The state block grew:* five numbers on each weapon and two on each actor.
    Version 54.

- **Review of ground that slides, slows and hurts.** Made on 2026-12-25, at the
  developer's word. How it was done was chosen without them.
  - *Asked for as "surfaces that hurt, slow or slide". Built as Halo does each,* which
    is two different things, and neither is a property of the surface for walking.
  - *Sliding and slowing are for vehicles only.* Halo's globals give each material
    five ground scales and nothing for anyone on foot. The five are now on the
    `materials` entries of our globals, with Halo's names, and act on a vehicle's
    ground friction, ground depth, ground damp fraction and ground normal limits.
    **Walking on ice or sand is unchanged.** A rule for that would be ours alone, and
    the developer's to ask for.
  - *Which normal limit k1 and k0 scale is our reading:* k1 the upper, where the
    engine pushes with all it has, and k0 the lower, where it stops. Halo's page
    names the fields and says no more.
  - *The depth scale softens the spring, and is held between 0.25 and 1.9.* In our
    vehicle model a spring reaches below its mass point, so a softer one lets the
    vehicle sit lower. At 2 the wheel would rest on the ground itself.
  - *Hurting is by script,* as Halo's lava is: `damage_new` and `damage_object` from
    Halo: Combat Evolved, and `damage_objects`, `damage_players` and
    `volume_return_objects` from Halo 2. A script names a damage effect by path, and
    the level lists it beside the sounds it names. That list gained a field.
  - *`volume_return_objects` gives characters, vehicles and crates only.* Halo 2's
    gives every object and has a second verb to pick a kind.
  - *`damage_object` does the whole of the effect, from nowhere in particular and by
    nobody,* so nobody is blamed and no part of a body is singled out. Ours.
  - *Actors do not avoid ground that hurts.* The pathfinding knows nothing of it. A
    friend who follows the player across the yard's lava is burnt.
  - *The slabs are marked `no_shadow`.* A slab 4 cm thick cast its shadow on the
    floor under it, and that showed through the slab from far off: the shadow is
    drawn a hair nearer than the floor, and from 30 m that is more than 4 cm. Anything
    thin laid on the ground needs the flag until shadows compare depths.
  - *Content, all stand-ins:* slabs of ice, sand and lava in the yard, a lava damage
    effect, and scales for ice, snow and sand in the globals. The yard's pathfinding
    was baked again for the slabs. Every number is a first guess.
  - *Nothing was added to the state block.*

- **Review of what a vehicle makes besides its way.** Made on 2026-12-25, at the
  developer's word. The fields and every rule were chosen without them.
  - *Halo's vehicle names a suspension sound, a crash sound, material effects and an
    effect for thrusters.* Ours gained `suspension_effect`, `crash_effect`,
    `material_effects` and `engine_sound`. The first two are effects where Halo has
    sounds, as everywhere else here. The thruster effect is not built.
  - *One new way of meeting a surface: `tire_slip`.* Halo's material effects have
    thirteen ways in a fixed order, and its page names only walking, impacts and
    vehicle tire slip. The rest of Halo's for vehicles are not known to us by name.
  - *When a wheel slips is ours:* sliding sideways at 2.5 m/s or more, locked by the
    brakes at that speed, or spun by the engine with the ground's grip as the limit.
    Each wheel throws something up every eight ticks, two ticks after the wheel
    before it. No state is kept for it: the tick says whose turn it is.
  - *A landing is "off the ground a tick ago, and coming down at 2.5 m/s or more".*
    Ours. It uses the count of grounded mass points the vehicle already kept. A bump
    taken with a wheel still down makes nothing.
  - *The engine is Halo's in outline and ours in detail.* Halo attaches a looping
    sound to the vehicle and scales it by a function of one of the vehicle's own
    numbers. Ours has no functions and no attachments: one field, always scaled by
    speed as a share of top speed, which is Halo's "speed absolute". So an engine
    does not rev when its wheels spin on ice.
  - *The sound tag gained Halo's four scale modifiers,* zero and one for gain and for
    pitch. Only a vehicle's engine uses them. A script's `sound_looping_set_scale`
    still scales the volume by itself, as it did.
  - *The engine is not in the state block.* It is worked out from the vehicle each
    tick by whatever is listening, as shadows are by whatever is drawing.
  - *Two sound classes were added, with Halo's names:* vehicle collision and vehicle
    engine.
  - *New sound recipes go at the end of `make-sounds.ps1`,* or every sound after them
    comes out different. The script now says so.
  - *Content, all stand-ins:* an engine loop, a slip and a thump made by recipe, four
    effects, a material effects table for the buggy. The dropship has none.
  - *Nothing was added to the state block.*

- **Review of a giant that kneels, and riders that turn with it.** Made on
  2026-12-25, at the developer's word. The fields and every rule were chosen without
  them.
  - *Asked for as "handle the giant". Three things were on the list, and two were
    built.* Legs with health and a rider's view that turns are in. **Walking between
    a deck and the ground is not,** for actors: the constitution puts pathfinding
    across moving frames in Phase 11, and the developer said the same of vehicles. A
    player gets aboard Halo 3's way, by bringing it to its knees.
  - *Kneeling is Halo 3's, on a machine that is Halo 2's.* Halo 3's giant is its own
    kind of object, with damage sections that buckle it, lower and raise times with
    ease curves, a pause time for each difficulty, and a search that fits its body to
    the ground. Ours is still a platform machine: `health` on a collision box, and
    on the machine `buckle_depth`, three times and an effect. One pause time, no
    fitting to the ground, and no difficulty row.
  - *Ours, where Halo is silent or does more:* any one leg brings it down. Down, it
    cannot be hurt. Its legs are whole again when it gets up. It stops along its
    path and goes on afterwards. A hit counts for a leg within 30 cm of it, and an
    explosion by how near the leg is. Its legs do not fold: they sink into the ground.
  - *`device_get_buckle` and `device_buckle` are our names.* Halo 3 lets scripts read
    the buckle amount and has a debug switch to force one, but what it calls them is
    not in our sources.
  - *Nobody on the ground aims at a leg.* Actors shoot at people. A leg gives way to
    them only by stray shots and grenades.
  - *A rider turned with what carries it is ours.* Our sources say Halo 2 carries
    riders on early movers and nothing about their view. It applies to platforms and
    to vehicles that carry people, such as the dropship.
  - *The turn is kept with the jolts to a player's aim,* which the view already adds
    to where the controls point. So no state was added for it, and a mouse's own idea
    of where it points is left alone.
  - *Two script gaps are closed by the same means.* A player turned by
    `object_set_facing` stays turned. And the view goes back with a checkpoint: the
    view itself notices the revert and takes up where the controls pointed then.
    That last is in the view, not the simulation, and has no test.
  - *The state block grew:* three numbers on each machine and sixteen for its boxes'
    damage. Version 55.

- **Review of the smaller pieces cleaned up together.** Made on 2026-12-25, at the
  developer's word: "clean up all the smaller pieces". Every choice below was made
  without them. Eight groups, in the order they were done.
  - *Weapons.* Three of Halo's trigger flags, as `trigger_flags` on the weapon and
    `flags` on its second trigger: `can_fire_with_partial_ammo`,
    `projectiles_have_identical_error` and `discharging_spews`. Halo's others have
    nothing here to act on, or need a zoom. `spew_time`, on both triggers. A charged
    weapon does not cool. The difficulty rows `overcharge_chance` and
    `special_fire_delay`. *Ours:* the overcharge row scales only a rank whose special
    fire is overcharge, and what spews is the charged shot.
  - *The motion tracker* goes by how fast someone moves over what they stand on, so
    riders standing still on a moving deck do not show. Halo's rule is speed, and
    says nothing of decks.
  - *A giant's pause by difficulty.* Three more times on the machine, 0 for "as
    normal". Halo 3 has one for each.
  - *Actors shoot a leg.* An actor with `destroy_cover` whose enemy is out of sight
    up on a machine that can buckle shoots its nearest leg. **Ours alone,** and no
    actor in the repository has that flag, so nothing does it yet. It has no test of
    its own beyond finding the leg.
  - *One test was changed to let this through.* It says every effect in the
    repository has a sound. The thruster's glow has none, on purpose: it appears
    several times a second, and the engine's sound goes with it. It is now named
    beside the one effect already excepted.
  - *The dropship* has an engine sound and a `thruster_effect` at two `thrusters`.
    Halo puts the effect at markers on the model. The simulation may not read a
    model, which is art, so ours are positions typed into the vehicle tag.
  - *Diving off ledges.* The actor flag `dive_off_ledges`, Halo's name. With it a
    dive needs only a clear way, not ground to land on that it could have walked to.
  - *Keeping out of ground that hurts.* A trigger volume's `keeps_actors_out`.
    **Ours alone.** Nobody plans a way through it, as through a shut door, and
    people steer round it as round a parked vehicle, by a row of circles a fifth
    wider than the box. The second is what works on open ground, where a plan is one
    straight line. The yard's lava has it. A player is not stopped.
  - *The trooper's melee and landing clips.* Three more stand-ins. When a melee
    lands comes from the weapon's first-person clip, so these change only what is
    seen. An earlier note here said adding a melee clip would change fights: that
    was wrong.
  - *Halo 2's button layouts,* from Halopedia's table: default, southpaw, boxer and
    green thumb. Green thumb's B is zoom in Halo 2, and does nothing here. A layout
    is not kept by name: it is kept as what each button does.
  - *A controls window.* F1 in Game, and under View in Builder. Ours in every
    detail. Keys are bound by pressing them, and mouse and controller buttons are
    picked from lists. **Nobody has seen it on screen.**
  - *Lifeworker: rename, delete and picking several.* A rename is a move. **Delete
    moves files to `deleted_tags` beside the tags folder** and never destroys them,
    and is refused while anything still refers to the tag. Ours: Halo's tag editor
    has no delete that we know of. The window's part of it has no test.
  - *Builder follows the level's `.glb`.* It imports the walls and floors again
    when the file is written over, and starts the level again with the player where
    they were. Not while the level has unsaved changes. Pathfinding and baked light
    are left out of date, and say so.
  - *Not done, and why:* jumps onto crates, walking between a deck and the ground,
    and legs that fold. The first is not small and the others belong to Phase 11
    and to foot placement.
  - *The state block grew:* two numbers on each weapon. Version 56.

- **Review of weapon zoom and the rest of the weapons work.** Made on 2026-12-25, at
  the developer's word: "work on weapon zoom and the other weapons work". Every choice
  below was made without them.
  - *Zoom, from Halo: Combat Evolved.* `zoom_levels` and `zoom_magnification_range`
    on the weapon, with Halo's names. Each press steps on and from the last back to
    none. It ends on a reload, swap, pick-up, throw, any damage and a seat, and the
    button does nothing during a reload. A melee cannot start zoomed: the knowledge
    base marks that as still to check in play. Zoom divides the field of view, the
    look speed and the aim-assist angles by the magnification, and multiplies the
    aim-assist ranges by it. `aim_assists_only_when_zoomed`. The script verbs
    `players_unzoom_all` and `player_action_test_zoom`. The step is on the biped, in
    the state block.
  - *Zoom, ours.* Steps between the first and last are spread evenly: Halo's rule is
    not published. `zoom_in_effect` and `zoom_out_effect` are effects, where Halo has
    sounds. The view slides to each step over about a tenth of a second, which is
    drawn only and not in the state. The scope is a ring and a number, not Halo's
    mask and blur. The weapon is hidden while zoomed. Actors never zoom. Nothing
    zooms from a seat, so a vehicle's gun cannot. Night vision is not built.
  - *Buttons.* Zoom is Z, clicking the right stick in three of Halo 2's layouts, and
    B in green thumb, as in Halo 2. Until now those buttons did nothing.
  - *Movement penalties*, Halo's `movement_penalized` with `always` and
    `when_zoomed`, and the two penalties. Halo's third choice, which its own tools
    call bugged, is left out.
  - *Trigger flags.* Three more of Halo's: `use_error_when_unzoomed`,
    `locks_in_on_off_state` and `projectiles_use_weapon_origin`. *Ours:* a switch
    that is on goes off when the weapon is dropped, where Halo's goes on firing.
    The barrel is the same point the firing effect uses, not a marker on a model,
    since the simulation may not read models.
  - *Halo's trigger flags still not built, and why.* `tracks_fired_projectile`:
    nothing published says what it does. `random_firing_effects`: a trigger has one
    firing effect here. `sticks_when_dropped`: a weapon fires only in someone's
    hands. `ejects_during_chamber`: there are no casings. `analog_rate_of_fire`: a
    trigger is pulled or not. `projectile_vector_cannot_be_adjusted`: a mounted gun
    already fires the way it points. The two for network play.
  - *A rate of fire that spins up*, Halo's pair of rates with its acceleration and
    deceleration times. *Ours:* written as `shots_per_second` and
    `final_shots_per_second`, not one pair, so that old tags keep their one rate.
    The rate moves in a straight line between the two. Only the first trigger has
    it: a second would need its own state.
  - *The two second-trigger modes that load ammunition.* The names and
    `maximum_alternate_shots_loaded` are Halo's. **What they do is this engine's
    reading of the names**: Halo's own documentation lists both as unknown. The
    reading is in the sandbox doc. Nothing in the repository uses either, and they
    are covered only by tests. If either is wrong, or not wanted, they come out
    cleanly: one branch in `BipedSystem.Use` and one field of state.
  - *Content.* A marksman rifle with a round of its own, placed in the yard and the
    room. The pistol has one step of zoom. The buggy's gun spins up from 5 to 11
    shots a second, where it fired 9: its gunner's fights are a little different.
    Two stand-in zoom sounds.
  - *State.* `Zoom` on a biped. `Spin`, `LastShot`, `Latched` and `Loaded` on a
    weapon. The state version is 57 and the replay baseline was recorded again.
    `LastShot` replaces working the last shot out from the next one, in the motion
    tracker and the first-person view, which was wrong for a worn battery.
  - *Not checked by anyone.* How zoom looks and feels. Playtest section 78.

- **Review of the small buildable pieces.** Made on 2026-12-25, at the developer's
  word: "do all the small buildable pieces". Every choice below was made without them.
  - *Sleeping squads.* Halo: Combat Evolved's `sleeping` state, for a squad's first
    and return states: woken only by a sound or a touch. Asleep, an actor is
    unsuspecting from any side, as Halo's asleep units are. *Ours:* being hurt and a
    shot passing close wake it too. A touch is anyone awake coming within 15 cm of its
    side, and an enemy who does is known to it at once. Woken, its state becomes
    `alert`, and a return state of `sleeping` puts it back. It lies low by crouching,
    since there is no clip for sleeping. `ai_status` counts a sleeper as suspecting
    nothing. A sleeper's hearing is as good as anyone's.
  - *Two at a jump.* Ours entirely: whoever would take off where someone else is
    about to land steps 1.4 m to one side and waits. Tested on one gap at three
    timings, and nowhere else.
  - *`set_new_name`, and names given while a level runs.* Halo's participant field.
    To have somewhere to put the name, the scenario has an `object_names` block of up
    to 32 names that belong to nothing placed, and the state block keeps who has each.
    Halo keeps every object's name in such a list. Here placed things still carry
    their own names, so this is a second place for a name to be. `use_this_object`
    accepts one of these names too. Nothing in the repository uses either yet.
  - *After `game_won`.* In Halo it ends the level and moves to the next. *Ours:* the
    next level is a `next_level` tag path on the scenario, which Halo: Combat Evolved
    does not have. It is a path and not a tag reference, so that opening a level does
    not load every level after it: the tag browser's find-references and renames do
    not follow it. Game stops the level, waits three seconds and starts the next one
    in the same world. Nothing is carried over. Builder does not move on. Halo's
    `map_name` and `map_reset` are not built.
  - *The room now ends.* Reaching the crate on the porch calls `game_won`, and the
    room names the yard as next. Playing the room in Game therefore leads into the
    yard.
  - *The controls window* takes a controller button, the right or middle mouse button
    or the wheel when *Add* is waiting. The left mouse button is left out, since it
    works the window. Nobody has seen this window.
  - *Weapons.* `sticks_when_dropped`, Halo's flag: *ours* is that it fires the way it
    lies, at its first rate, with its widest error, and that nobody is blamed for what
    it hits. No weapon in the repository has it. A second trigger can spin up. The
    scope is Halo's half-bright mask without its blur, which needs a shader. The
    volley rifle uses `loads_multiple_primary_ammunition`, which is still this
    engine's reading of the name.
  - *Vehicles.* A driver's seat flagged `gunner` works the vehicle's weapon: Halo's
    seats have a driver flag and a gunner flag, where ours have one type and now this
    flag. An actor that drives does not fire it. `ai_vehicle_encounter`, Halo's verb:
    those already in the vehicle join at once, and joining gives them the squad's
    side and first state, as joining any squad does. The buggy's gun gets hot. A
    crate now hurts whoever it lands on, by the same collision damage rules turned on
    end: nobody is thrown, and the crate loses what it gives.
  - *State.* `SquadState` gained a value, `VehicleData` an encounter, `WeaponData` a
    second spin, and the block a table of 32 name holders. Version 58. The replay
    baseline was recorded again.
  - *Not checked by anyone.* How any of it looks or plays. Playtest section 79.

- **Review of the second round of small pieces.** Made on 2026-12-25, at the
  developer's word: "do all the small buildable pieces". Every choice below was made
  without them.
  - *Two that were listed and not built.* Dropped weapons that hurt whoever they land
    on, and drivers that get out for dangers other than a failing vehicle. On reading,
    nothing found says Halo does either, so there was nothing to follow. Halo 2's
    "leaves a driverless vehicle when danger comes" is passengers, which is built.
    Both rows in the vehicles doc now say so.
  - *`map_reset` and `map_name`,* Halo: Combat Evolved's. `map_reset` is done by the
    level itself at the end of the tick, with the seed it started with, so that a
    replay goes through it. For that the state block now keeps the seed. `map_name`
    cannot be done by a level, so it is a request to the program: Game starts the
    level, and anything else says it cannot. Builder does not act on it.
  - *`ai_vehicle_enterable_actor_type`.* Halo's takes one of its 13 fixed kinds of
    actor, which are its own characters. Ours takes an entry of the level's actor
    palette, as a conversation's participant does.
  - *Halo's other four ways of picking a speaker:* in the player's vehicle, not in a
    vehicle, prefer a sergeant, and a sergeant on the radio. *Ours:* a sergeant.
    Halo's are two named characters. Here it is any actor of a kind that some other
    kind in the level names as its `leader_type`. The trooper's sergeant is one.
  - *The pass-through penalty,* Halo's field on a damage effect: the share of a
    direct hit on a vehicle kept from its riders. It is applied before the vehicle's
    own `rider_damage_fraction`. Every damage effect has 0, so nothing changes.
  - *An actor at the wheel* fires a weapon its seat works only while the weapon
    points within 6 degrees of its enemy. Ours: nothing found says how Halo's
    drivers aim. It does not steer to bring the weapon to bear.
  - *A sleeping set of clips.* Halo's units have an `asleep` set. An actor whose
    squad is sleeping plays it if its character has one, and its body is still as
    low as a crouch. The trooper's is one clip, slumped on bent knees: this was
    looked at in a rendered frame, and nothing else here was.
  - *Content.* In the yard: a scout, which is the buggy with no gunner's seat and a
    driver who works the gun, and a jammed rifle whose trigger sticks when dropped.
    The yard's `(sleepers)` now takes everyone else away first, because the yard's
    own fight is within a sleeper's hearing and woke them within seconds. In the
    room: the friend who speaks first is named `spokesman`.
  - *State.* The header gained the seed, and `VehicleData` the kind of actor it is
    open to. Version 59. The replay baseline was recorded again.
  - *Not checked by anyone.* How any of it plays. Playtest section 80.

- **Review of the third round of small pieces.** Made on 2026-12-25, at the
  developer's word: "do all the small buildable pieces". Every choice below was made
  without them.
  - *Builder moves on.* When a level is won while someone is playing it, Builder opens
    the level it names as next after the same three seconds, for editing, and asks
    about anything unsaved first. A level won while nobody is at the controls stays
    open, so that a running level cannot take the document away from someone editing
    it. `map_name` typed in Builder's console opens the level it names.
  - *Sleeping clips for other weapons* needed nothing. All the trooper's clips carry
    one weapon label, and a label that is not there is answered with that set, so
    every sleeper already plays the asleep clip.
  - *Content.* The yard has a conversation, `ride`, for someone in the player's
    vehicle: once the player drives the buggy, the script waits up to ten seconds for
    a friend to be in it and has them speak. Its line is one of the room's, which is
    one of the developer's own recordings and is not in the repository. The coil's
    bolt keeps half of a hit on a vehicle from its riders: the number is ours.
  - *Not checked by anyone.* Builder opening the next level has not been seen, and
    there is no test of the window itself. Playtest section 81.

- **Review of jumps onto crates, and legs that fold.** Made on 2026-12-26, at the
  developer's word: "jumps onto crates, and legs that fold as a giant kneels next".
  Every choice below was made without them.
  - *Onto crates is Halo 3's idea, made smaller.* Halo 3 gives a crate a pathfinding
    policy, and its usual one adds the crate's surfaces to the walkable area. Ours is
    the top of a box, and only while the crate is still. It is worked out at each
    search and never kept, so the baked walkable area is never changed, as the
    constitution asks. **There is no setting for it:** every box crate does it. Halo's
    policy field was not added. Say if a crate should be able to refuse.
  - *Three uses.* Someone sent to a place on a crate gets up onto it. Someone on a
    crate gets down by the side that leaves the shortest way. And a crate between two
    heights is a way over when there is no way on foot, or only a long one.
  - *How they get up is the rule for being stuck, now planned.* A mount or a hoist
    where the crate is marked and the actor has the flag, as in Halo 2, and failing
    that a plain jump onto a crate the actor's leap sizes allow. Halo 2 keeps mount
    and hoist for a last resort. Planning them, and the plain jump, are ours.
  - *Numbers that are ours:* 15 m for how far off a crate is looked at as a way over,
    4 m of walking for what going over one costs, 0.2 m between someone and the
    crate's side before they jump, and a top at least three quarters of their width.
    The deepest drop is the one generated jumps use.
  - *What changes in play.* An actor going after an enemy on a crate now goes to the
    crate's side and jumps, where it used to walk into the crate until it was stuck.
    A place asked for over a crate now means the top of it, for anyone who can get
    up. On all four levels the old and new builds end with every object in the same
    place after 1,500 ticks, so nothing in them steps onto a crate in that time.
  - *Not done.* Actors do not choose to fight from a crate's top, or climb onto cover
    to look over it: firing positions and hiding places are still on the walkable
    area. Jumps are still not generated across a level's moving parts. Crates on
    other crates are not looked for, and nor is another crate in the way.
  - *No state was added.* A corner of someone's way already kept whether it was left
    by a jump. That number now also says which kind: mount, hoist or plain. The state
    block's version and size are unchanged.
  - *Legs that fold is drawing only.* A marker on a machine's model whose name starts
    with `foot` is kept where it was while the machine is down, and the two bones
    above it bend, by the same means an arm reaches a weapon. **The name is ours,** and
    so is choosing feet by a marker's name: nothing found says which bones Halo 3's
    walking machine treats as legs. Halo 3 places its feet on the ground wherever it
    walks. Ours only keeps them still while it kneels.
  - *What is solid did not change.* A machine's boxes are part of its physics shape,
    which is built once from its tag, so they still go down into the ground with it.
    The walker's knees fold in under its hull so that what is drawn but not solid is
    where nobody can stand. Determinism impact: none.
  - *The walker's model was made again:* three bones a leg, a knee bent 0.4 m towards
    the middle of the hull, and four foot markers. Its walk is the same clip as
    before, so it goes where it went.
  - *One fix on the way.* A limb that reached used to work out every later bone
    again, which undid a limb that had reached before it if their bones were not in
    order. It now touches only what hangs from it. The trooper's one reaching hand
    is unaffected.
  - *Checked:* the walker standing, half down and down was looked at in rendered
    frames, and so was a trooper sent onto one of the yard's crates, standing on it.
    Nobody has watched either happen. Playtest section 82.

- **Review of decals, and crouching under things.** Made on 2026-12-26, at the
  developer's word: "Do decals and crouching under things next". Every choice below
  was made without them.
  - *A new tag, `decal`, and a `decal` field on `effect`.* The tag has nine of Halo:
    Combat Evolved's fields under its names: `flags`, `next_decal_in_chain`, `radius`,
    `intensity`, the two color bounds, `lifetime`, `decay_time`,
    `framebuffer_blend_function` and `map`. Left out: `type` and `layer`, the fields
    for an image that plays as a film, every flag but `no_random_rotation`, and five
    of its eight blend functions. Halo lists decals among an effect's parts. Ours is
    one field, since our effect has no parts.
  - *Decals are in the state block,* as Halo: Combat Evolved's are. 2,048 places, which
    is Halo's number, at 40 bytes each: 80 KB. The block goes from 1,224 KB to 1,304 KB
    and its version from 59 to 60. Halving the number is one constant. Where a decal
    is, which effect left it, when, and a seed are stored. Its size, turn, tint and
    lifetime follow from the seed and are never stored.
  - *Not a new kind of object.* A decal is a row in a list, as Halo's is. Nothing can
    find one or be changed by one, and only `ObjectSystem` makes them, as it makes the
    effect. Laws 2, 4 and 5 were read with this in mind.
  - *Scenery takes decals. Halo's does not.* Halo marks only the level itself. Three of
    our four levels have no walls of their own and are built from scenery, so a rule
    like Halo's would show nothing in them. Nothing that moves takes one, and nor does
    glass that can break, as in Halo.
  - *Ours, where Halo says nothing or we chose otherwise.* A mark is left on a surface
    within half a meter behind the effect. A chain stops after four. "Least recently
    used" is read as "made longest ago", and a place whose decal has gone is used
    before any other. Halo's random locking of one decal in ten is left out. A decal
    bends over surfaces within half its radius of where it was put, between 2 and
    15 cm, and not onto one turned more than 60 degrees from it. One with no image is
    a round soft mark. One that paints over the surface is not lit. Decals are drawn
    under shadows and not in the order they were made, which only shows for those
    that paint over.
  - *The three decals in the game,* and every number in them, are ours.
  - *Crouching uses the one height.* `crouching_height` was how tall a crouched biped
    is to shots. It is now how tall it is to what it bumps into as well. Halo's
    crouching collision height is a field of its own.
  - *Its shape changes only when it is fully down,* and back the moment it starts up.
    It may stand where the top of its standing shape would be up to 3 cm inside
    something. Only what is above it keeps it down. All ours.
  - *No state was added for crouching.* Which shape a biped has follows from how far
    down it is, which was already kept. The physics library does not save a shape, so
    it is set again after a restore.
  - *Actors do not crouch to get under things.* The walkable area is baked for someone
    standing. Nothing found says Halo's actors do.
  - *Determinism impact: re-baseline required.* The block is bigger, so
    `src/Tests/Replays/busy.txt` was recorded again. Play changes too: with the same
    tags, the demo level, the room and the walker level end 1,500 ticks with things
    in other places than before, and the yard does not. The cause is that a crouched
    actor is now shorter to what it touches. All four levels match themselves at 100
    runs of 1,000 ticks and 10 of 6,000, half from a snapshot.
  - *Not done.* Tyre marks. Decals placed in a level by hand and `effect_new` were not
    done here: see the next review.
  - *Not checked by anyone.* Frames were rendered of bullet holes and a scorch on the
    yard's floor. Nobody has seen them fade, or lie on a wall or a step, and no level
    has anything to crouch under. Playtest section 83.

- **Review of decals placed by hand, `effect_new`, and conversations in Builder.** Made
  on 2026-12-26, at the developer's word: "Lets do by hand decal placement and the
  small pieces". Every choice below was made without them.
  - *Two new scenario fields,* `decal_palette` and `decals`, which are Halo: Combat
    Evolved's blocks under its names. Halo allows 128 kinds and 65,536 decals. Ours
    allows 128 and 2,048. A placed decal has `palette`, `position` and `rotation`, as
    every other placement here has. Halo calls the first `decal_type` and keeps a
    `yaw` and a `pitch` in a byte each. **The roll is ours:** Halo says nothing about
    which way round a placed decal lies.
  - *Placed decals are not in the state block.* They are part of the level, like
    scenery placements, and the game never changes one. They are drawn straight from
    the scenario. So they cost no room, a checkpoint has nothing to keep, and they do
    not count toward the 2,048. Laws 1 and 2.
  - *Ours.* A placed decal never fades, whatever its tag's lifetime says. Its size and
    tint are picked by its number in the level. It reaches as far as its radius for a
    surface, between 10 and 50 cm, which is further than one left by a shot.
  - *In Builder a decal is found in the list, not by clicking it,* as a cutscene flag
    is. It is put exactly where the click lands, and the grid does not move it.
  - *`effect_new` is Halo: Combat Evolved's verb.* Effects join sounds, animation
    graphs, looping sounds and damage effects as tags a script names by path: the
    `references` block has an `effect` field, which importing a script fills in.
    The effect's particles fly the way the flag's top points. Halo does not say which
    way its effect faces at a flag. Its sibling `effect_new_on_object_marker` is not
    built: the game does not know where a marker is on a body that is moving.
  - *Conversations in Builder* are a folder under AI. Halo's editor has nothing like
    the *Start it* and *Stop it* buttons, which run the two script verbs.
  - *Content.* `effects/paint_mark.decal`, two decals placed by the yard's start, a
    flag called `blast`, and `(bang)` in the yard's script. The numbers are ours.
  - *Determinism impact: none beyond the yard.* Nothing new is in the state block.
    The yard's scenario and script changed, so its checksums did. The scenario gained
    two fields and its references one, so the four level tags were saved again.
  - *Not checked by anyone.* A frame was rendered of the yard's two placed decals and
    the scorch that `(bang)` leaves. Nothing in Builder's window has been seen: the
    two folders, placing a decal by clicking, and the conversation buttons are covered
    only by tests of the editor underneath. Playtest section 84.

- **Review of the sky and fog.** Made on 2026-12-26, at the developer's word: "Sky and
  fog". Every choice below was made without them.
  - *Nine new fields on the `sky` tag,* all Halo: Combat Evolved's under its names:
    `model`, and for outdoors and indoors each a fog color, maximum density, start
    distance and opaque distance. Distances are in meters. Halo's `animation_graph`,
    its lens flare on each light and its indoor fog screen are left out.
  - *Indoors goes by what is over the camera.* Halo picks its fog by the cluster the
    camera is in. We have no clusters, so the indoor fog is used while anything solid is
    within 200 m above the camera. **The change is eased over 10 m of camera movement.**
    Halo eases between skies over about 20 world units, which is some 60 m. Both
    numbers here are ours.
  - *Past the opaque distance the fog goes on thickening.* Halo's stays at its maximum
    density. Ours uses the fog that MonoGame's own effects have, which is a straight
    line from none to all. A density under 1 is kept right at the opaque distance and
    is thicker than Halo's beyond it. Doing as Halo does needs a shader of our own,
    which needs the shader compiler that is not sanctioned.
  - *The fog is by depth into the picture, not by distance from the eye.* That too is
    what MonoGame's effects do. Things at the edge of the view are a little less fogged
    than Halo would have them.
  - *Glass that breaks is a little dark in fog.* It is drawn see-through in a way the
    built-in fog does not allow for. It shows only on a far window in thick fog.
  - *The sky's model is drawn unlit and unfogged, round the camera.* Halo does not
    draw it from an indoor cluster. Ours is always drawn, and whatever is over the
    camera hides it.
  - *Content.* `scripts/make-sky.cs` makes a ball with a sun on it, and
    `tags/sky/afternoon.sky` names it and has fog. **The yard now names that sky,**
    where it had none. So what moves in the yard is lit by that sky's sun and its
    shadows fall another way. Every number is ours.
  - *Determinism impact: none.* Nothing new is read by the game, and nothing is in
    the state block. With the same tags, the old and new builds end 1,500 ticks with
    everything in the same place on all four levels.
  - *Not checked by anyone.* Frames were rendered of the yard and the room: the sky,
    the sun, and the yard's floor fading at a distance. No level has a roof, so the
    indoor fog and the change between the two have only been tested as numbers.
    Playtest section 85.

- **Review of the moving sky, the sun's flare and fog under a plane.** Made on
  2026-12-26, at the developer's word: "Build what isn't done", of the four things the
  sky review left out. Every choice below was made without them.
  - *More than one sky in a level was not built.* Halo picks a sky by cluster. A level
    has no clusters until it has portals, and the developer chose on 2026-12-25 to wait
    for portals for what goes by cluster. A rule of our own for which sky is where
    would be thrown away when clusters come.
  - *Two new tags,* `lens_flare` and `fog`, both Halo: Combat Evolved's, each with
    some of its fields under its names. The flare has the occlusion radius, the
    bitmap, the two scales, one flag and its reflections, each with a position, a
    radius and a brightness with what scales them, and a tint. Left out: the angles
    and fade distances for a flare on a light in the level, rotation, animation, and
    three of the four things a range can be scaled by. The fog has its maximum density,
    opaque distance, opaque depth and color. Left out: its water flag, its screen
    layers, wind, and the sounds it swaps in.
  - *New fields on `sky`:* `animation_graph` and `animations`, which are Halo's, and
    `lens_flare` on each light, which is Halo's too. **Only the first animation plays.**
    Halo's must be an overlay. Ours is any clip, played whole.
  - *A new scenario field,* `fog_planes`. **This is ours.** In Halo a fog plane is a
    face of the level with a symbol on its material, and how a face is marked here is
    still parked. So a plane is placed in the scenario, as a trigger volume is, and
    always lies level. When faces can be marked, the importer can fill this list.
  - *Fog under a plane is sixteen sheets.* Halo thickens it by how far the line of
    sight runs through the fog. That needs a shader of our own, and so the shader
    compiler. Sheets give Halo's answer looking down, less than it from the side, and
    a faint line where one cuts a slope.
  - *A flare's sizes are shares of the picture, and its occlusion radius is an angle.*
    Halo uses world units for both, measured at the light, and a sky's light is at no
    distance. How much of a flare shows is found with five lines from the camera,
    where Halo counts hidden pixels. With `distance_from_center`, the first number of
    a range is for the middle of the picture and the second for its edge: Halo does
    not say which is which.
  - *Ours.* A flare eases in and out over a few frames and fades over a quarter of the
    picture as its light leaves it. A new fog plane is 20 m square and 1.5 m up.
  - *Content.* The sky's model has clouds on a bone of their own and a clip that
    turns them, the afternoon sun has a flare, and the yard has a low mist in one
    corner. Every number is ours.
  - *Determinism impact: none.* Nothing here is read by the game or kept in the state
    block. The yard ends 1,000 ticks with the same checksum as before it had a mist.
    The level tags were saved again for the new field.
  - *Not checked by anyone.* Frames were rendered of the clouds at two times, the
    flare, and the mist from outside and from inside. Nobody has watched the clouds
    move or the flare fade behind something, and Builder's Fog planes folder is
    covered only by tests of the editor underneath. Playtest section 86.

- **Review of view culling.** Made on 2026-12-26, at the developer's word: "View
  culling". Every choice below was made without them.
  - *It is drawing only.* Nothing in the game reads what was drawn, so a level plays
    the same with it on or off. Determinism impact: none.
  - *Objects, the level's own triangles and decals are left out when out of view.*
    Particles, fog planes, the sky and shadows are not judged. Something left out still
    casts its shadow.
  - *The level is cut into pieces by a grid of 16 m cells,* when its mesh is made. Halo
    cuts a cluster into subclusters. The cell size is ours, and so is the half meter
    added to the ball round each object.
  - *What a thing is drawn with is kept while it is out of view.* The renderer throws
    away meshes and images that were not used in a frame. Without this, turning round
    would make them again every time.
  - *It can be turned off in code,* by `LevelRenderer.CullsOutOfView`, and the renderer
    counts what it left out. Neither is on the console.
  - *Checked.* Ten views of the four levels were rendered with it on and with it off,
    and each pair of pictures is the same byte for byte. Up to 45 of the yard's 57
    objects were left out, and 16 of the room's 140 triangles.
  - *Not measured.* The levels in the repository are too small for it to show in how
    fast they draw. Nobody has watched for anything vanishing at the edge of the
    picture while moving. Playtest section 87.

- **Review of weather.** Made on 2026-12-26, at the developer's word: "Weather". Every
  choice below was made without them.
  - *I listed this as needing nothing first, and that was not quite right.* In Halo
    each cluster picks its weather. What is built is one weather for a whole level,
    which needs no clusters. Choosing by cluster waits for the portal system, and is
    listed with the rest that does.
  - *A new tag,* `weather_particle_system`, Halo: Combat Evolved's, with a block of
    particle types under Halo's field names: the eight fades, `particle_count`,
    `particle_radius`, the two color bounds, `sprite_bitmap`, `render_mode` with two of
    Halo's modes, and `framebuffer_blend_function`.
  - *Two fields of ours on a particle type.* `fall_speed` stands in for Halo's
    `point_physics` tag, which gives a particle a weight and a drag. `opacity` stands
    in for the alpha of Halo's two colors, since our colors have none.
  - *Three new scenario fields:* `weather`, `wind_direction` and `wind_magnitude`. Halo
    keeps these in the level's weather palette, an entry for each kind of weather.
    Ours has the one. Halo's `wind` tag is left out, so the wind is steady.
  - *Weather stops under whatever is over it.* Halo masks it with convex volumes that
    the level's maker draws. Ours looks down once over each square meter for the level
    or solid scenery, and keeps the answer. A vehicle or a lift does not shelter anyone.
  - *Room for 2,048 particles, where Halo has 512.* It is one constant. Rain looked
    thin at 512.
  - *A streak is as long as it travels in a sixtieth of a second each way from its
    middle.* Halo sizes a sprite by fields of its own. Ours.
  - *Content.* Snow and rain tags, and snow with a light wind in the walker level.
    Every number is ours.
  - *Determinism impact: none.* It is drawing only. Where a particle is follows from
    the level's clock and its own number, so nothing is stored.
  - *Not checked by anyone.* Frames were rendered of snow in the walker level and of
    rain in a copy of the yard. Nobody has watched either fall, and no level has a
    roof to see it stop at. Playtest section 88.

- **Review of groups that move in a level file.** Made on 2026-12-26, at the
  developer's word: "Moving groups". Every choice below was made without them.
  - *A group marked as moving becomes a `device_machine`,* with a model made from the
    group and a place in the scenario. That follows the levels proposal, which says
    doors and lifts are devices, and Halo, where a door is never part of a level's own
    geometry. No new tag or field: Law 4 is not touched.
  - *A new one is a door that slides up by its own height.* The file says nothing of
    how a group moves, so something had to be chosen for it to work at once. Ours.
  - *A door with no clip is drawn slid aside by its `travel`.* Halo's doors open by a
    clip, and an imported group has none. This is drawing only: such a door blocks the
    way or does not, as every door here does. `travel` was a platform's field alone.
  - *Importing again keeps what was set by hand,* but for the machine's `model` and
    `size`, which are measured from the file. A machine that is already in the level
    under the group's name is left where it is. So moving the group in the file does
    not move the machine: delete it in Builder and import again.
  - *The model is made about the middle of the group's box,* and the machine is solid
    as that box. A group that is not a box, such as a lift with rails, is solid as
    more than it should be until someone gives it collision boxes.
  - *The group's pivot is not read.* Ptah does not write one yet, by its own notes. A
    door that swings would need it, and a way to turn that a door here does not have.
  - *The room has its door now.* `scripts/make-room.cs` always made one, and the import
    left it out. It is in the doorway, and opens for whoever comes to it, friend or
    enemy.
  - *Determinism impact: none to the engine, and the room plays differently.* The
    room has one more object, so its fights do not play out as they did. Its tests
    still pass. The other three levels are as they were.
  - *Not checked by anyone.* Frames were rendered of the door shut and half open.
    Nobody has walked through it. Playtest section 89.

- **Review of `effect_new_on_object_marker` and the smaller world-systems gaps.** Made
  on 2026-12-26, at the developer's word: "get to work on the
  effect_new_on_object_marker and the smaller gaps". Every choice below was made
  without them.
  - *`effect_new_on_object_marker` uses the marker's place at rest.* It is Halo:
    Combat Evolved's verb. The game never knows a pose (Law 3), so a marker on a limb
    is where the limb hangs. The effect is not fixed to the object: it stays where it
    was made. An empty name means the object's middle, and a name the model does not
    have makes nothing. The last two are ours.
  - *A `no_shadow` flag on bipeds, vehicles and machines.* Halo has one such flag on
    every object. Scenery had ours already. **Crates and weapons do not get one,**
    because neither tag has any flags, and a flags field for one flag seemed a choice
    for the developer.
  - *A sky can play several clips at once.* Each takes over the bones it moves, and
    what hangs from them. Halo's are overlays laid on one another. No sky in the
    repository has a second clip, so this is not exercised by anything but reading.
  - *`lens_flare_marker_name` on a sky's light,* which is Halo's. The marker is taken
    as the model's first clip has posed it. The afternoon sky's model has a `sun`
    marker and its light names it.
  - *The `sun` flag on a lens flare draws beams.* Halo's flag, for its "ray of Buddha".
    Halo smears the light itself outward across the picture, so its beams stop
    behind a hill. That needs a shader of our own. Ours are fourteen wedges that turn
    slowly and fade with the flare. Their number, length and speed are ours.
  - *A new tag, `wind`,* Halo's, with its `velocity`, its variation area as two fields
    since we have no field of two angles, and `local_variation_weight`. Left out:
    `local_variation_rate` and `damping`. Gusts take 7 seconds and the wind swings
    every 11, which are ours. The scenario names it, and `wind_magnitude` then
    multiplies its speed as in Halo. **With no wind tag `wind_magnitude` is still
    meters a second,** so the one field means two things.
  - *Two more fields on a weather particle type:* `acceleration_magnitude`, which is
    Halo's, and `acceleration_turning_rate`, which is Halo's name with our meaning:
    turns a second. Halo's is a share of a turn each frame, and so goes by how fast
    the picture is drawn.
  - *Effects, weather and fog planes are now left out when out of view.* Eight views
    were rendered with this on and off, and each pair of pictures is the same byte for
    byte. In the walker level 98 weather particles were drawn where 683 had been.
  - *A swinging door was not built.* It needs the group's pivot, which Ptah does not
    write yet.
  - *Content.* `sky/breeze.wind`, which the walker level now names.
  - *Determinism impact: none.* One script verb is new and nothing calls it. The rest
    is drawing. The old and new builds end 1,500 ticks the same on all four levels.
  - *Not checked by anyone.* A frame was rendered of the sun's beams. Nobody has
    watched the wind gust, and nothing in a level uses the marker verb, a second sky
    clip, a wandering particle or a `no_shadow` flag. Playtest section 90.

- **Review of lights that move.** Made on 2026-12-26, at the developer's word: "Build
  lights", after they sanctioned the shader compiler that day. Every choice below was
  made without them.
  - *A new tag, `light`,* Halo: Combat Evolved's, with its radius, its two angles, a
    color, an intensity, a duration and one flag. Left out: its other flags, its color
    range, its gel maps and their animation, its lens flare, and its falloff
    function, in place of which a light an effect makes fades evenly.
  - *Three ways to have one, each from Halo.* A `light` on `effect`, where Halo lists
    lights among an effect's parts. A `flashlight` on `biped`, where Halo fixes the
    light to the unit's model as an attachment and ours shines it from the eyes.
    And `attachments` on scenery, vehicles and machines, which is Halo's block of
    that name with only lights in it. **No new kind of object:** Halo's light
    fixture is a device type of its own, and Law 4 keeps our list closed, so a lamp
    here is scenery or a machine with a light attached.
  - *A machine's lights follow its power.* That is how a script or a switch turns a
    light on and off. Ours.
  - *Lights are added in a second drawing of whatever they reach.* MonoGame's own
    effects still draw everything first. So nothing changed for a level with no
    lights, and the old drawing did not have to be rewritten as shaders. The cost is
    drawing lit things twice.
  - *The first shader of our own.* `src/Engine.Core/Shaders/Lights.fx`, and the
    compiled `Lights.mgfxo` beside it, which is built into the engine. Compiling it
    twice gives the same bytes. `scripts/make-shaders.ps1` does it.
  - *Ours.* 24 lights in a picture, 4 on any one thing, none whose reach ends more
    than 150 m away. A light is full at its middle and falls away as the square of
    what is left of its radius.
  - *A light casts no shadow and passes through walls.* Halo's dynamic lights mostly
    do the same. A lamp behind a thin wall lights the floor on the other side.
  - *The player's own arms are not lit,* and nor is breakable glass.
  - *Content.* A flash on the rifle's, the pistol's and the coil's firing effects, a
    glow on the explosion, the trooper's flashlight, and a red lamp in the dropship.
    Every number is ours.
  - *Determinism impact: none.* Nothing in the game reads a light. The fields are new
    on tags the game does read, so every such tag was saved again.
  - *Not checked by anyone.* Frames were rendered of the flashlight's beam and of a
    shot's flash on the yard's floor. No frame was made of the explosion, the
    dropship's lamp or a machine's light going off with its power. Playtest
    section 91.

- **Review of the rest of lights.** Made on 2026-12-26, at the developer's word:
  "Finish the lights". Every choice below was made without them.
  - *Two more fields on `light`, both Halo's.* `lens_flare` is Halo's. `gel_map` is
    Halo: Combat Evolved's `primary_cube_map` under the name later games give it.
    **Ours is a flat image and not a cube,** because a bitmap here is flat: so only a
    spot of 85° or less can have one, and a light that shines every way has none.
    Left out: the second image, and the functions that turn and animate them.
  - *A flare on a light.* It uses the sky's flare tag as it is, whose occlusion
    radius is an angle. Ours: a spot's shows only from inside its beam; it shrinks
    past the light's radius; it does not ease in and out as the sun's does, since a
    light has no place in a list from one picture to the next. Halo has near and far
    fade distances on the flare for this. We have neither field.
  - *The player's arms.* Lit by lights within 1.5 m of the eyes. A shot's flash is
    where the weapon seen from outside has its muzzle, which is ahead of the arms,
    so it lights little of them. Halo aims the flashlight by a marker on the
    first-person weapon (`first_person_flashlight`). We do not.
  - *Glass* is lit from both sides, scaled by its opacity. Ours.
  - *Decals.* One that paints over a surface is now tinted by the baked light at
    its middle, read once when its surfaces are found, and never brighter than its
    own colors. On scenery it takes the ground's light under it. **This changes how
    every such decal looks in a baked level:** dimmer in shade than before. The
    whole decal has one tint, so a big one across a shadow's edge is wrong on one
    side. Halo lights decals by the lightmap under each pixel.
  - *Decals under more than four lights.* Each is given its nearest four, for up to
    256 decals. With four lights or fewer in view, all get all of them.
  - *The shader* grew: a technique for corners with a tint each, a switch for
    two-sided things, and four more images. It still compiles to the same bytes
    each time.
  - *Content.* `scripts/make-gel.cs` makes the flashlight's pattern. Two flare tags:
    the flashlight's and the explosion's. Every number is ours.
  - *Determinism impact: none.* All of it is drawing.
  - *Checked in rendered frames:* the pattern in the beam, a flashlight's flare
    seen from in front, the explosion's light and flare, glass under a beam, a
    paint mark dim in shade and bright in sun, a paint mark under the flashlight,
    and that the yard with lights off is the same picture as before. The arms
    changed only slightly under a shot's flash. Playtest section 92.

- **Review of shadows that compare depths.** Made on 2026-12-26, at the developer's
  word: "Depth shadows". Every choice below was made without them.
  - *The old way is gone.* Shadows were outlines laid over surfaces that the engine
    cut to fit, one triangle at a time. Now each caster's square keeps depths, and
    whatever a shadow might reach is drawn again with a second shader,
    `Shadows.fx`, which darkens what is behind the caster. The cutting code is
    kept only for decals, and is renamed `SurfaceCatcher`. Its shadow tests were
    replaced with tests of how a place is measured against a caster.
  - *What this buys:* shadows on characters, a thing's shadow on itself, no shadow
    on a wall between a caster and its light, and crossing shadows that are as
    dark as the darkest and no darker. The last is what keeps a rider's shadow off
    the ground under a deck.
  - *What it does not:* the level and scenery are in no caster's picture. A shadow
    still passes through a wall behind its caster, and through a bridge that is
    part of the level. Halo: Combat Evolved has the same fault.
  - *It costs more.* Measured on the developer's machine at 1280 by 720, drawing
    the yard took 3.8 ms a frame before and 4.4 ms now, of which shadows are about
    2.2 ms. The room went from 3.4 ms to 3.8 ms. Those figures include the lights.
    Most of the cost is the engine's own work readying each drawing, not the
    graphics card's.
  - *Ours, all of it:* eight casters to a drawing; the ground drawn a sixteenth of
    the picture at a time when more than eight reach it; depths kept in two colors
    of an ordinary image, so that no special kind of image is needed; four samples
    blended for a soft edge; a place measured from a pixel and a half off its
    surface, so that a surface does not shade itself.
  - *How dark a shadow is on a surface turned from the light* is worked out so that
    a surface facing the light loses the caster's share and one turned right away
    loses nothing. This replaces the old rule that a surface turned less than a
    hair toward the light took none.
  - *The squares are still 256 pixels,* and Halo's are 128. A big thing's shadow has
    steps along its edge up close. Bigger squares for big things would cure it.
  - *Scenery no longer needs a rule to keep it out of its own shadow,* in a level
    with no baked light. Depths do it.
  - *A camouflaged character takes no shadow or light,* which also mends a fault in
    the lights built earlier the same day: a light on someone camouflaged drew
    every part of them after the first as solid.
  - *Determinism impact: none.* All of it is drawing.
  - *Checked in rendered frames:* soldiers' and the buggy's shadows on the yard's
    ground, the roll bar's on the bonnet, riders' shadows on the walker's deck with
    only the deck's on the ground under it, shadows in the baked room, and a paint
    mark darkened where a shadow crosses it. Not seen: one soldier standing in
    another's shadow, close up. Playtest section 93.

- **Review of Halo's fog and the engine's own surface shader.** Made on 2026-12-26, at
  the developer's word: "Build them", for fog that stops at its maximum density, fog
  under a plane by line of sight, and sun beams that stop behind a hill. Every choice
  below was made without them.
  - *Not built the way it was offered.* The offer was to draw the scene a second time
    to get its depth as an image. That would have cost a second drawing of everything
    and left ragged edges where the picture is smoothed. Instead **the engine now
    draws every surface with a shader of its own, `Surface.fx`,** in place of
    MonoGame's `BasicEffect`, `SkinnedEffect` and `DualTextureEffect`, and that shader
    works out the fog at each pixel. Nothing is drawn twice for fog.
  - *This is the biggest change to drawing since the renderer was written.* A class,
    `SurfaceEffect`, stands where the three effects stood and is set up the same way.
    Its lighting was written to match theirs. **Checked:** ten views were rendered
    before and after. The room, the demo level and the walker came out the same to
    within one pixel in ten thousand. The yard differs, and with the old fog rule put
    back for a moment it still differed: MonoGame's effects worked fog out at each
    corner and spread it across a triangle, which is wrong on a floor 60 m across.
    Ours is right there, so the yard's ground is fogged a little differently.
  - *The fog of the air* now stops at its maximum density, as Halo's does, and goes
    by straight distance from the camera. `SkyFog.End` is gone. **A level whose sky
    has a density under 1 looks different far off:** it used to go on thickening.
  - *Fog under a plane* is worked out along the line of sight. **The rule for a slant
    is ours:** the run of the line through the fog is measured in opaque distances
    along the level and opaque depths up and down, and its length taken. Halo's
    fields are honoured at both ends. The sixteen sheets, the veil over the sky and
    the rule that the camera under a plane saw by that fog alone are gone, and so
    are `FogTag.Layers`, `FindLayerAlpha`, `Inside` and `FogPlane.IsOver`.
  - *Two planes at once,* the nearest. Ours. Halo lets a place see one.
  - *One file of fog rules, `Fog.fxh`,* shared by the three shaders, so that a surface,
    the light added to it and the shadow on it fade alike. Lights and shadows now
    fade under a fog plane too.
  - *Decals* are drawn with the same shader, so they are fogged as their surface is.
  - *Particles and weather* take the new fog of the air and not the fog under a
    plane: each works its fog out on the processor, a particle at a time.
  - *Sun beams* are drawn as far away as anything can be, after the level and before
    the player's arms, so whatever is in front of the sky hides them. They no longer
    fade when the sun's own disc is hidden, so a sun behind a ridge sends beams over
    it. With `no_occlusion_test` they are drawn over everything, as before.
  - *Stale and now corrected in passing:* the levels doc said there were no lights
    for a flare to go on.
  - *Determinism impact: none.* All of it is drawing. `SkyFog` is read only by
    drawing code.
  - *Checked in rendered frames:* the mist from above, from inside and from the side,
    with the sky hazed behind it; the sun's beams stopping at a wall with the sun
    behind it. Not seen: a level whose sky has a maximum density under 1, since no
    level here has one. Playtest section 94.

- **Review of shadows that stop at walls.** Made on 2026-12-26, at the developer's
  word: "Shadows at walls", which was offered together with sharper shadows for big
  things. Every choice below was made without them.
  - *A second image, the same size as the first.* For each caster it keeps how far
    along the light's path the first surface behind it is that never moves. A place
    further along than that takes no shadow. The surfaces are the level's and its
    scenery's, found by the box the shadow is cast through, from the same store of
    triangles that decals are laid on.
  - *Only still surfaces stop a shadow.* A crate does not stop a soldier's. Ours:
    doing that too would mean drawing every caster into every other's square.
  - *Scenery that casts a shadow leaves itself out,* in a level with no baked light,
    or it would stop its own shadow. So the list of which thing each triangle
    belongs to, taken out earlier the same day, is back.
  - *A shadow reaches a little past the wall's face,* 2% of the depth a caster's
    square keeps, which is about 5 cm for a soldier and more for a big thing. That
    is what lets the wall itself take the shadow. A thinner wall can leak a sliver.
  - *Squares of two sizes.* Something that reaches 2 m or more gets four times the
    room, up to four such things, along the top of the image. With four there is
    room for 20 casters where there was room for 32. Halo gives every object the
    same 128 pixels.
  - *It costs more.* On the developer's machine at 1280 by 720 the yard went from
    4.5 ms a frame to 5.1 ms, the room from 3.76 to 3.83, the walker level from 4.2
    to 4.4.
  - *Determinism impact: none.* All of it is drawing.
  - *Checked in rendered frames:* with a wall that casts no shadow of its own and a
    soldier just sunward of it, the old drawing put a patch of the soldier's shadow
    on the ground beyond the wall and the new one does not. The walker's shadow has
    clean edges where it had steps. The ten usual views differ from before only in
    the yard's shadows, by about 1% of pixels. Not seen: someone on a bridge that
    is part of a level, since no level here has one. Playtest section 95.

- **Review of shadows cast by moving lights.** Made on 2026-12-26, at the developer's
  word: "Do shadows cast by moving lights next". Every choice below was made without
  them.
  - *A new flag on `light`, `shadow_casting`.* The name and the rule are Halo 3's:
    there a light casts shadows only if flagged, and only a light with a frustum
    can be. Halo 3 also has an `expensive_light` flag that the first needs. Ours has
    the one flag. Halo 3's own notes say its shadows from dynamic lights did not
    work when written.
  - *Spots only, of 85° or less.* A light that shines every way would need what it
    sees drawn six times over. So an explosion's light and a shot's flash still
    shine through things.
  - *What stops such a light:* the level and scenery, and whatever casts a shadow
    from the sun. Not what the light is on, if it does not light that. Not glass.
    Halo 3's notes say the environment blocks such a light and say nothing of
    objects. Ours has both.
  - *Four at once,* the nearest the camera, each with a square 512 pixels across in
    one image. Ours. A fifth shines through things.
  - *Which lights are found before the picture is begun,* since what each sees is
    drawn to an image of its own. That finding cannot tell what is in view, so a
    flagged light behind the camera is drawn for nothing.
  - *The trooper's flashlight is flagged.* That is the only content change.
  - *It costs* about 0.4 ms a frame of the engine's own time for one flashlight in
    the yard, on the developer's machine.
  - *Determinism impact: none.* All of it is drawing.
  - *Checked in rendered frames:* by flashlight in the room, the crates throw a
    shadow on the far wall. In the yard, soldiers behind the buggy are no longer lit
    through it. Comparing a view with and without, 2% of pixels are darker and none
    is brighter. Not seen: someone else's flashlight, or a lamp. Playtest section 96.

- **Review of three shader pieces: decals, fog on particles, and the sun's beams.** Made
  on 2026-12-26, at the developer's word: "Do the small things, then the sun beams."
  Every choice below was made without them.
  - *Decals lit pixel by pixel.* A decal that paints over the level's own surface now
    carries, at each corner, where that corner is on the image of the level's baked
    light, and is drawn times that light as the surface is. Decals are batched by
    which image they lie in as well. One on scenery, or across two images, keeps the
    old single reading. The shadow of a moving thing darkens such a decal by the
    same baked light.
  - *Fog under a plane over particles and weather.* The planes can now be worked out
    on the processor from the numbers the shaders are sent, and particles and weather
    do so, one at a time. A test checks that it agrees with the rule in the tags.
  - *The sun's beams are Halo's "ray of Buddha"* and no longer fourteen wedges. A
    fourth shader, `Beams.fx`, smears the sun's light outward from where the sun is.
    **This changes how a clear sun looks:** an even glow, where it had a turning star
    of rays. Rays now show only where something breaks up the sun's light, which no
    level here has. The developer chose the glow alone on 2026-12-26: "Glow only".
  - *How much of the sun shows is found with lines cast from the camera,* a grid of
    ten by ten round the sun, half each frame, eased. Halo reads the picture. Ours
    costs about 0.8 ms of the engine's own time a frame while the sun is in view,
    and misses a thing thinner than the gap between two lines.
  - *Halo's occlusion radius is the size of the sun's light,* as its notes say. Ours
    is an angle, so the beams are a little bigger at the edge of the picture.
  - *Determinism impact: none.* All of it is drawing. The lines cast for the sun
    read the world and change nothing, as the flare's already did.
  - *Checked in rendered frames:* a paint mark across a baked shadow's edge, bright on
    one side and dim on the other. The sun in a clear sky, at the edge of something,
    and hidden. An explosion set off inside the mist: its smoke is pale there, where
    the drawing before left it full brown. The ten usual views are unchanged. Not
    seen: weather inside mist, and shafts between things. Playtest section 97.

- **Review of controller handling brought into line with Halo.** Made on 2026-12-26,
  at the developer's word, after they added controller notes to the knowledge base:
  "we have some improvements to our controller support that can be made to bring it
  more in line." Every choice below was made without them. The facts are from the
  knowledge base's sections on sticks, buttons and rumble, which rest on others'
  published reverse engineering.
  - *Built, each as the knowledge base gives it:* the dead zone taken from each
    direction of a stick by itself, starting at 27%; the round reach of a stick made
    square, twice over for the stick that looks; the legacy layouts' fade away from
    the diagonal; the sensitivity table for the stick; each way of the stick
    speeding up by itself, as in Halo 2, which is what the knowledge base's guidance
    asks for; the view stopping at 85.5°; a trigger
    counting by how far it has moved; a crouch dropped with the stick 98% over;
    zoom steps by equal ratios; rumble added together and stopped at full; the
    directional pad walking; and being stunned slowing the stick's turn. Magnetism's
    fastest follow went from 160° and 80° a second to Halo's 180° and 90°.
  - *A new field on `globals`, `look_function`,* as Halo keeps one: samples from the
    stick at rest to full tilt. **The six numbers in the game's globals are ours,**
    not the ones read from Halo's disc, which are tag data. Ours give a third of
    the speed two thirds over. The knowledge base's guidance asks for samples of
    our own.
  - *Two more fields on `globals`,* `look_pitch_acceleration_scale` and
    `look_pitch_acceleration_time`, since in Halo 2 looking up and down has a time
    and a top speed of its own. Both start as the sideways ones do, 2.5 times in a
    second. The timer for it is new in the state block, so the block's version went
    from 60 to 61 and the baseline replay was recorded again.
  - *The stick now feels different.* A half push turns the view much slower than it
    did, and the last of the stick's travel much faster. A file of the player's own
    that names a dead zone keeps it. One that does not goes from 0.15 to 0.27.
  - *The fade on a legacy layout is read as a straight line* from all of the weaker
    direction on the diagonal to none at 35° or 10° from it. The knowledge base
    gives the angles and not the shape.
  - *The directional pad always walks.* In Halo: Combat Evolved it stands in for the
    left stick whatever that stick does in the chosen layout.
  - *The 85.5° limit is for a mouse too,* so the view no longer goes quite straight
    up or down. One thing follows: a grenade can no longer be dropped at one's own
    feet. A test that killed the player that way now kills them directly.
  - *Crouch is dropped only for a controller.* Keys are full over whenever they are
    down, so with them a crouched walk would be impossible.
  - *Not built, and the developer's to decide:*
    - **The view turning every drawn frame. Decided on 2026-12-26: "Leave it,
      but note somewhere that its not exactly the same as Halo."** In Halo the
      view turns each frame and the simulation is given the angles. Ours turns by
      the stick inside the simulation, 60 times a second, so that magnetism is
      there, and the view is not blended between ticks. On a screen that draws
      faster, Halo's way is smoother. The difference is noted in the sandbox doc
      under Controllers, and in the knowledge base's guidance.
    - **The names of the button layouts.** The knowledge base says Halo: Combat
      Evolved has Southpaw, Jumpy (jump and grenade swapped), Bumper Jumper (melee
      and grenade swapped) and Boxer (melee and zoom swapped), and Halo 2 the same
      without Jumpy. Ours are called Halo 2's Southpaw, Boxer (melee and grenade
      swapped) and Green Thumb (melee and zoom swapped). The swaps agree and two
      names do not, and Jumpy is missing. Renaming would change what a saved file
      that says "boxer" means.
    - **Auto-levelling,** a player option in Halo: Combat Evolved that eases the
      view back to level while walking. The knowledge base does not give the rule
      in full.
    - **Halo 2's other ways:** a zoom held for more than a quarter of a second
      lasting only while held; no crouch starting with the stick more than half
      over.
    - **Looking inverted only when flying,** and a seat's own turn speeds. Both
      are vehicle work, which is set aside.
    - **Holding the use button to swap weapons,** which goes with pickups.
    - **Halo's eight rumble slots.** Ours has three sources and no slots.
  - *Determinism impact: re-baseline required, and done.* The state block has one
    more number in it. Before that was added, with every other change in, the
    baseline replay still matched: turning by a stick, the crouch rule and the stun
    rule change what a tick does only for a controller's input, and a recording is
    kept as a mouse would have made it. No weapon in the game has more than two
    zoom steps, so the ratios change nothing yet.
  - *Not tried on a real controller,* as none of the controller support has been by
    the developer since it was built. Playtest section 98.

- **v1.0 ratification date.** The constitution's footer still says `[DATE]`.
- **How a Ptah face is marked drawn but not solid, see-through, invisible or player
  clip.** Parked by the developer on 2026-12-19, and waiting since 2026-12-22 on their
  research into Ptah's side. The choices: symbols at the end of material names in Ptah,
  as in Halo, a flag on each material set in Lifeworker, or both. Halo's `!`, `@` and `*`
  mean drawn but not solid, invisible and player clip. None of the three means
  see-through, so that needs a mark of its own. Until then every static brush is drawn
  and collides. See `docs/proposals/ptah-levels.md`, decision 8, and "What blocks what" in
  `docs/decisions.md`.
